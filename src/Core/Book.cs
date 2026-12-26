using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AfterHours.Core;

// Keys are stable save boundaries. Content stays outside the PCK.
public record Option(string Text, string To, string[] Requires = null);
public record Challenge(string Id, string Win, string Lose);
public record Finale(string Id, string Title);
public record Episode(string Chapter, string Bg, string[][] Lines, string Next = null,
    Option[] Choices = null, Challenge Arcade = null, Finale Ending = null)
{
    public IEnumerable<Option> Paths() => Choices ??
        (Next != null ? [new("", Next)] :
        Arcade != null ? [new("", Arcade.Win), new("", Arcade.Lose)] : Array.Empty<Option>());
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

    public static Book Open(string root, IReadOnlyDictionary<string, string> ui, IEnumerable<string> catalog = null)
    {
        Book book = Read<Book>(Path.Combine(root, "content", "story.json"));
        if (book.Nodes == null || !book.Nodes.ContainsKey(book.Start)) throw new InvalidDataException(nameof(Start));
        var ends = new HashSet<string>();
        foreach (var (id, node) in book.Nodes)
        {
            void Check(bool ok, string field)
            {
                if (!ok) throw new InvalidDataException(id + "." + field);
            }
            Check(!string.IsNullOrWhiteSpace(id) && node != null && !string.IsNullOrWhiteSpace(node.Chapter), "chapter");
            Check(!string.IsNullOrWhiteSpace(node.Bg) && node.Bg.All(x => char.IsAsciiLetterOrDigit(x) || x == '_')
                && File.Exists(Path.Combine(root, "assets", "art", node.Bg + ".webp")), "bg");
            Check(node.Lines is { Length: > 0 } && node.Lines.All(l => l is { Length: 2 } &&
                l[0] != null && (l[0] == "" || ui.ContainsKey("who." + l[0])) && !string.IsNullOrWhiteSpace(l[1])), "lines");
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
                    (catalog == null || catalog.Contains(node.Arcade.Id)), "arcade");
            foreach (var p in node.Paths()) Check(!string.IsNullOrEmpty(p.To) && book.Nodes.ContainsKey(p.To), "to");
        }
        foreach (var p in book.Nodes.Values.SelectMany(n => n.Paths()))
            if (p.Requires != null && !p.Requires.All(ends.Contains)) throw new InvalidDataException(p.To);
        return book;
    }
}
