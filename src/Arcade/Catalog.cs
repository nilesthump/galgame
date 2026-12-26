#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AfterHours.Arcade;

public sealed class Cartridge
{
    public int Format { get; init; }
    public string Id { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string[] Instructions { get; init; } = [];
    public string[] Board { get; init; } = [];
    public string[] Turns { get; init; } = [];
    public string[] Waves { get; init; } = [];
    public int Goal { get; init; }
    public int Lives { get; init; }
    public int IntervalMs { get; init; }

    [JsonIgnore] public bool External { get; internal set; }
    [JsonIgnore] internal Dictionary<string,string> Labels { get; set; } = new();
}

public static class Catalog
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 6
    };

    // Read as plain data, independently of Godot's resource importer and C# assembly.
    private static T Read<T>(string path) where T : class
    {
        if (new FileInfo(path).Length > 65536) throw new InvalidDataException(nameof(FileInfo.Length));
        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) ?? throw new InvalidDataException(path);
    }

    private static bool Invalid(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException;

    public static List<Cartridge> Scan(string gameRoot, Action<string> onWarning)
    {
        var carts = new List<Cartridge>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var builtins = Path.Combine(gameRoot, "content", "arcade");
        var uiPath = Path.Combine(builtins, "cabinet.json");
        Dictionary<string,string> labels;
        try
        {
            labels = Read<Dictionary<string,string>>(uiPath);
            foreach (var k in new[] { "name", "exit", "pause", "resume", "retry", "start", "continue",
                "won", "lost", "paused", "ready", "help", "moves", "signal", "lives", "caught", "score",
                "enterHint", "keys", "external", "builtin", "in", "out" })
                if (!labels.TryGetValue(k, out var v) || string.IsNullOrWhiteSpace(v))
                    throw new InvalidDataException(k);
        }
        catch (Exception ex) when (Invalid(ex))
        {
            onWarning?.Invoke(uiPath + " · " + ex.Message);
            return carts;
        }

        foreach (var dir in new[] { builtins, Path.Combine(gameRoot, "expansions") })
        {
            if (!Directory.Exists(dir)) continue;
            string[] folders;
            try { folders = Directory.GetDirectories(dir); }
            catch (Exception ex) when (Invalid(ex)) { onWarning?.Invoke(ex.Message); continue; }
            Array.Sort(folders, StringComparer.Ordinal);
            foreach (var folder in folders)
            {
                var path = Path.Combine(folder, "manifest.json");
                if (!File.Exists(path)) continue;
                try
                {
                    var c = Read<Cartridge>(path);
                    if (c.Format != 1 || string.IsNullOrEmpty(c.Id) ||
                        !Regex.IsMatch(c.Id, @"\A[a-z][a-z0-9_-]{0,31}\z") ||
                        string.IsNullOrWhiteSpace(c.Title) || c.Title.Length > 12 ||
                        string.IsNullOrWhiteSpace(c.Description) || c.Description.Length > 32 ||
                        c.Instructions == null || c.Instructions.Length is < 1 or > 5 ||
                        c.Instructions.Any(s => string.IsNullOrWhiteSpace(s) || s.Length > 18) ||
                        !(c.Kind switch { "cable" => Cable.Valid(c), "dash" => Dash.Valid(c), _ => false }))
                        throw new InvalidDataException(nameof(Cartridge));
                    if (!seen.Add(c.Id)) throw new InvalidDataException(nameof(Cartridge.Id));
                    c.Labels = labels;
                    c.External = dir != builtins;
                    carts.Add(c);
                }
                catch (Exception ex) when (Invalid(ex)) { onWarning?.Invoke(path + " · " + ex.Message); }
            }
        }
        return carts;
    }
}
