using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AfterHours.Core;

// Keys are stable save boundaries. Content stays outside the PCK.
public record Option(string Text, string To, string[] Requires = null);
public record Challenge(string Id, string Excellent, string Win, string Lose, string Skip)
{
    public string Result(int? score) => score switch
    {
        null => Skip,
        >= 90 => Excellent,
        >= 60 => Win,
        _ => Lose
    };
}
public record Finale(string Id, string Title);
public record Episode(string Id, string Chapter, string Bg, string[][] Lines, string Next = null,
    Option[] Choices = null, Challenge Arcade = null, Finale Ending = null,
    string[] Memories = null, string Movie = null, string Still = null, bool Signature = false,
    string Bgm = null, bool Important = false)
{
    [JsonIgnore]
    public bool WarnOnSkip => Important || Choices != null || Signature || Arcade != null || Ending != null ||
        Movie != null || Still != null || Bg.StartsWith("cg_", StringComparison.Ordinal);

    public bool ShowingCg(int line) => Bg.StartsWith("cg_", StringComparison.Ordinal) ||
        (Still != null && StageAt(line).Background == Still);

    public IEnumerable<Option> Paths() => Choices ??
        (Next != null ? [new("", Next)] :
        Arcade != null ? [new("", Arcade.Excellent), new("", Arcade.Win), new("", Arcade.Lose), new("", Arcade.Skip)] : Array.Empty<Option>());

    public static IReadOnlyList<string> Poses { get; } = ["base","calm","think","shy","sad","joy","surprise"];
    public static string StandingKey(string actor, string pose) => pose == "base" ? actor : actor + "_" + pose;

    // Read backwards within a session, so loading a save and undoing need no extra state.
    // Any explicit pose ends a still, but only the on-stage actor can change her own pose.
    public (string Background, string Standing) StageAt(int line)
    {
        if (Bg.StartsWith("cg_", StringComparison.Ordinal)) return (Bg, null);
        string actor = null;
        bool showStill = Still != null;
        for (int i = line; i >= 0; i--)
        {
            var row = Lines[i];
            if (row[0] is "" or "hero") continue;
            actor ??= row[0];
            if (row.Length == 2) continue;
            showStill = false;
            if (row[0] == actor) return (Bg, StandingKey(actor, row[2]));
        }
        return showStill ? (Still, null) : (Bg, actor);
    }
}

public record Book(string Start, Dictionary<string, Episode> Nodes)
{
    internal static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static T Read<T>(string path) where T : class =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(path), Format) ?? throw new InvalidDataException(path);

    public static double AutoSeconds(string text, int charactersPerSecond = 35) =>
        1.4 + text.Length / (double)(charactersPerSecond > 0 ? Math.Min(charactersPerSecond, 21) : 21);

    private record Index(string Start);

    // One source session per file. Shared flashbacks get a stable return address
    // in the node key, so old saves still need only a node ID and a line number.
    private static Book LoadSessions(string directory, LanguagePack language)
    {
        var start = Read<Index>(Path.Combine(directory, "index.json")).Start;
        var nodes = new Dictionary<string, Episode>();
        var memories = new Dictionary<string, List<Episode>>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in Directory.GetDirectories(directory).Order(StringComparer.Ordinal))
        {
            string chapter = Path.GetFileName(folder);
            bool shared = chapter.StartsWith("memory_", StringComparison.Ordinal);
            foreach (string file in Directory.GetFiles(folder, "*.json").Order(StringComparer.Ordinal))
            {
                Episode ep;
                try { ep = Read<Episode>(file); }
                catch (JsonException error) { throw new InvalidDataException(file + Environment.NewLine + error.Message,error); }
                if (!Key(ep.Id) || !ids.Add(ep.Id)) throw new InvalidDataException(file);
                ep = language.Bind(ep);
                if (!shared) { nodes.Add(ep.Id, ep); continue; }
                if (ep.Next != null || ep.Choices != null || ep.Ending != null || ep.Arcade != null || ep.Memories != null || ep.Signature)
                    throw new InvalidDataException(file);
                if (!memories.ContainsKey(chapter)) memories.Add(chapter, new());
                memories[chapter].Add(ep);
            }
        }
        if (ids.Count != language.Story.Count) throw new InvalidDataException(nameof(language.Story));
        var used = new HashSet<string>();
        foreach (var entry in nodes.Values.Where(n => n.Memories != null).ToArray())
        {
            if (entry.Next == null || entry.Memories.Length == 0 || entry.Memories.Any(x=>!Key(x))
                || entry.Memories.Distinct().Count()!=entry.Memories.Length)
                throw new InvalidDataException(entry.Id + ".memories");
            string next = entry.Next;
            foreach (string chapter in entry.Memories.Reverse())
            {
                if (!memories.TryGetValue(chapter, out var scenes)) throw new InvalidDataException(entry.Id + "." + chapter);
                used.Add(chapter);
                foreach (var scene in scenes.AsEnumerable().Reverse())
                {
                    var key = entry.Id + "." + scene.Id;
                    nodes.Add(key, scene with { Id = key, Next = next });
                    next = key;
                }
            }
            nodes[entry.Id] = entry with { Next = next };
        }
        if (!used.SetEquals(memories.Keys)) throw new InvalidDataException(string.Join(",", memories.Keys.Except(used)));
        return new(start, nodes);
    }

    private static bool Key(string id) =>
        !string.IsNullOrEmpty(id) && id.All(x => char.IsAsciiLetterOrDigit(x) || x == '_');

    public static string MusicPath(string root, string id)
    {
        if (!Key(id)) throw new InvalidDataException(nameof(id));
        return id == "loop" ? Path.Combine(root,"assets","loop.ogg") :
            Path.Combine(root,"assets","music",id+".ogg");
    }

    public static Book Open(string root, LanguagePack language, IEnumerable<string> catalog = null)
    {
        var ui = language.Ui;
        Book book = LoadSessions(Path.Combine(root, "content", "story"), language);
        if (book.Nodes == null || !book.Nodes.ContainsKey(book.Start)) throw new InvalidDataException(nameof(Start));
        var ends = new HashSet<string>();
        var standing = new HashSet<string>();
        foreach (var (id, node) in book.Nodes)
        {
            void Check(bool ok, string field)
            {
                if (!ok) throw new InvalidDataException(id + "." + field);
            }
            Check(!string.IsNullOrWhiteSpace(id) && node != null && !string.IsNullOrWhiteSpace(node.Chapter), "chapter");
            Check(!string.IsNullOrWhiteSpace(node.Bg) && node.Bg.All(x => char.IsAsciiLetterOrDigit(x) || x == '_')
                && File.Exists(Path.Combine(root, "assets", "art", node.Bg + ".webp")), "bg");
            Check(Key(node.Bgm) && ui.ContainsKey("track."+node.Bgm), "bgm");
            if (node.Movie != null)
                Check(Key(node.Movie) && (catalog == null ||
                    File.Exists(Path.Combine(root, "assets", "video", node.Movie + ".ogv"))), "movie");
            if (node.Still != null)
                Check(Key(node.Still) && File.Exists(Path.Combine(root, "assets", "art", node.Still + ".webp")), "still");
            Check(node.Lines is { Length: > 0 }, "lines");
            for (int i = 0; i < node.Lines.Length; i++)
            {
                var row = node.Lines[i];
                Check(row is { Length: 2 or 3 } && !string.IsNullOrWhiteSpace(row[1]) &&
                    (row[0] == "" || (Key(row[0]) && ui.ContainsKey("who." + row[0]))), $"lines[{i}]");
                if (row.Length == 3)
                    Check(row[0] is not ("" or "hero") && Episode.Poses.Contains(row[2]), $"lines[{i}].pose");
                if (row[0] is "" or "hero") continue;
                string sprite = Episode.StandingKey(row[0], row.Length == 3 ? row[2] : "base");
                if (standing.Add(sprite))
                    Check(File.Exists(Path.Combine(root,"assets","standing",sprite+".webp")), $"lines[{i}].standing/{sprite}");
            }
            if (node.Signature)
                Check(id == book.Start && node.Next != null && node.Memories == null &&
                    node.Lines.All(l=>l[0]!="hero" && !l[1].Contains(Session.Token)), "signature");
            Check(new object[]{node.Ending, node.Next, node.Choices, node.Arcade}.Count(x => x != null) == 1, "exit");
            if (node.Choices != null)
                Check(node.Choices.Length is > 0 and <= 4 && node.Choices.Any(o => !(o.Requires?.Length > 0))
                    && node.Choices.All(o => !string.IsNullOrWhiteSpace(o.Text)), "choices");
            if (node.Ending != null)
                Check(!string.IsNullOrWhiteSpace(node.Ending.Title) && !string.IsNullOrWhiteSpace(node.Ending.Id)
                    && ends.Add(node.Ending.Id), "ending");
            // Validate all dependencies at build time. Players may uninstall a
            // cartridge between sessions, so resolve it at the challenge in-game.
            if (node.Arcade != null)
                Check(!string.IsNullOrWhiteSpace(node.Arcade.Id) &&
                    (catalog == null || catalog.Contains(node.Arcade.Id)) &&
                    node.Paths().Select(p => p.To).Distinct().Count() == 4, "arcade");
            foreach (var p in node.Paths()) Check(!string.IsNullOrEmpty(p.To) && book.Nodes.ContainsKey(p.To), "to");
        }
        foreach (var group in book.Nodes.Values.Where(n => n.Movie != null).GroupBy(n => n.Movie))
            if (group.Select(n => n.Bgm).Distinct().Count() != 1)
                throw new InvalidDataException(group.Key + ".bgm");
        foreach (var p in book.Nodes.Values.SelectMany(n => n.Paths()))
            if (p.Requires != null && !p.Requires.All(ends.Contains)) throw new InvalidDataException(p.To);
        return book;
    }
}
