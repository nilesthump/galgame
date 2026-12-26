using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AfterHours.Core;

public record LanguageInfo(string Code, string Name);
public record GameText(string Title, string Description, string[] Instructions, Dictionary<string,string> Strings = null);
public record SceneText(string Chapter, string[] Lines, string[] Choices = null, string Ending = null);

// A pack owns text only. Script order, poses, exits, save IDs and scoring stay in the host.
public sealed record LanguagePack(LanguageInfo Info, Dictionary<string,string> Ui,
    Dictionary<string,string> Cabinet, Dictionary<string,GameText> Games,
    Dictionary<string,SceneText> Story)
{
    public const string Default = "zh-CN";
    private record Metadata(string Name);
    public static string Folder(string root, string code) => Path.Combine(root, "content", "languages", code);

    public static bool Invalid(Exception e) => e is IOException or UnauthorizedAccessException or
        InvalidDataException or JsonException or FormatException or ArgumentException or NotSupportedException;

    // Read only the small descriptors when the list opens, never load every script just to list it.
    public static List<LanguageInfo> Discover(string root, Action<string> warn = null)
    {
        var result = new List<LanguageInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.GetDirectories(Path.Combine(root, "content", "languages"))
                     .OrderBy(p => Path.GetFileName(p) != Default).ThenBy(p => p, StringComparer.Ordinal))
        {
            try
            {
                string code = Path.GetFileName(path);
                if (!Regex.IsMatch(code, @"\A[A-Za-z0-9]+(?:-[A-Za-z0-9]+)*\z") ||
                    File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) continue;
                string name = Book.Read<Metadata>(Path.Combine(path, "language.json")).Name?.Trim();
                if (string.IsNullOrWhiteSpace(name) || name.Length > 48 || name.Any(char.IsControl) ||
                    !seen.Add(code)) throw new InvalidDataException(path);
                result.Add(new(code, name));
            }
            catch (Exception e) when (Invalid(e)) { warn?.Invoke(path + " " + e.Message); }
        }
        return result;
    }

    public static LanguagePack Load(string root, LanguageInfo info, LanguagePack reference = null)
    {
        string path = Folder(root, info.Code);
        Dictionary<string,T> Read<T>(string file) =>
            Book.Read<Dictionary<string,T>>(Path.Combine(path, file + ".json"));
        var story = new Dictionary<string,SceneText>();
        foreach (var file in Directory.GetFiles(Path.Combine(path, "story"), "*.json"))
        {
            foreach (var (id, scene) in Book.Read<Dictionary<string,SceneText>>(file))
                if (scene == null || !story.TryAdd(id, scene)) throw new InvalidDataException(file + "/" + id);
        }
        var pack = new LanguagePack(info, Read<string>("ui"), Read<string>("cabinet"), Read<GameText>("games"), story);
        pack.Validate(reference ?? pack);
        return pack;
    }

    private static void CheckText(string key, string text, string source)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidDataException(key);
        if (text == source) return;
        static IEnumerable<string> Tokens(string value) =>
            Regex.Matches(value, @"\{[^{}]*\}|[{}]|%[a-zA-Z%]").Select(m => m.Value).Order(StringComparer.Ordinal);
        if (!Tokens(text).SequenceEqual(Tokens(source))) throw new InvalidDataException(key + " placeholders");
    }

    private static void CheckKeys<T>(Dictionary<string,T> values, Dictionary<string,T> source)
    {
        if (source.Count != values.Count || source.Keys.Any(k => !values.ContainsKey(k)))
            throw new InvalidDataException("Mismatched language keys: " +
                string.Join(", ", source.Keys.Except(values.Keys).Concat(values.Keys.Except(source.Keys)).Take(3)));
    }

    private static void CheckLabels(Dictionary<string,string> values, Dictionary<string,string> source)
    {
        CheckKeys(values, source);
        foreach (var (key, text) in values)
        {
            CheckText(key, text, source[key]);
            _ = string.Format(text, 1, 2, 3);
        }
    }

    private static void CheckRows(string id, string[] rows, string[] source)
    {
        if (rows == null || rows.Length != source.Length) throw new InvalidDataException(id);
        for (int i = 0; i < rows.Length; i++) CheckText(id, rows[i], source[i]);
    }

    private void Validate(LanguagePack reference)
    {
        CheckLabels(Ui, reference.Ui);
        CheckLabels(Cabinet, reference.Cabinet);
        if (!Ui.TryGetValue("speeds", out var speeds) || speeds.Split('|') is not { Length: 4 } labels ||
            labels.Any(string.IsNullOrWhiteSpace)) throw new InvalidDataException("speeds");
        CheckKeys(Games, reference.Games);
        foreach (var (id, game) in Games)
        {
            var src = reference.Games[id];
            if (game?.Instructions is not { Length: > 0 and <= 5 }) throw new InvalidDataException(id);
            CheckText(id, game.Title, src.Title);
            CheckText(id, game.Description, src.Description);
            CheckRows(id, game.Instructions, src.Instructions);
            CheckLabels(game.Strings ?? new(), src.Strings ?? new());
        }
        CheckKeys(Story, reference.Story);
        foreach (var (id, scene) in Story)
        {
            var src = reference.Story[id];
            if (scene.Lines == null || (scene.Ending == null) != (src.Ending == null))
                throw new InvalidDataException(id);
            CheckText(id, scene.Chapter, src.Chapter);
            CheckRows(id, scene.Lines, src.Lines);
            CheckRows(id, scene.Choices ?? [], src.Choices ?? []);
            if (scene.Ending != null) CheckText(id, scene.Ending, src.Ending);
        }
    }

    // Bind by source ID before Book expands shared memories with their return addresses.
    internal Episode Bind(Episode node)
    {
        if (!Story.TryGetValue(node.Id, out var text) || node.Lines?.Length != text.Lines.Length ||
            node.Choices?.Length != text.Choices?.Length || (node.Ending == null) != (text.Ending == null))
            throw new InvalidDataException(node.Id);
        string[] Row(string[] cue, int i) => cue switch
        {
            [var speaker] => [speaker, text.Lines[i]],
            [var speaker, var pose] => [speaker, text.Lines[i], pose],
            _ => throw new InvalidDataException(node.Id)
        };
        return node with
        {
            Chapter = text.Chapter, Lines = node.Lines.Select(Row).ToArray(),
            Choices = node.Choices?.Select((choice, i) => choice with { Text = text.Choices[i] }).ToArray(),
            Ending = node.Ending == null ? null : node.Ending with { Title = text.Ending }
        };
    }
}
