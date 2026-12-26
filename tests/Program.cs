using AfterHours.Arcade;
using AfterHours.Core;
using System.Text.Json;
using System.Text.RegularExpressions;

string root = Path.GetFullPath(args.Single());
string temp = Directory.CreateTempSubdirectory("afterhours-checks-").FullName;
try
{
    var ui = Book.Read<Dictionary<string,string>>(Path.Combine(root,"content","ui.json"));
    CheckText(ui);
    var carts = Catalog.Scan(root, error => throw new InvalidDataException(error));
    CheckArcade(carts);
    var book = Book.Open(root, ui, carts.Select(c => c.Id));
    CheckStory(book);
    CheckSaves(book);
    Console.WriteLine("PASS: external text + cartridges, arcade win/loss, routes, saves, rollback");
}
catch (Exception ex)
{
    Console.Error.WriteLine("FAIL: " + ex.Message);
    Environment.ExitCode = 1;
}
finally { Directory.Delete(temp, true); }

static void Require(bool ok, string message)
{
    if (!ok) throw new Exception(message);
}

void CheckText(Dictionary<string,string> ui)
{
    foreach (var (k, v) in ui)
    {
        Require(!string.IsNullOrWhiteSpace(v), k);
        _ = string.Format(v, 1, 2);
    }
    foreach (var k in "new continue load save arcade gallery options quit back reload choice skip run ending speeds who.gpt who.claude who.gemini who.deepseek who.grok who.hero".Split(' '))
        Require(ui.ContainsKey(k), "Missing UI key " + k);
    foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
    {
        // Preserve quoted text before discarding comments, including URLs inside strings.
        var code = Regex.Replace(File.ReadAllText(file), @"""(?:\\.|[^""\\])*""|//[^\n]*|/\*[\s\S]*?\*/",
            m => m.Value[0] == '/' ? "" : m.Value);
        Require(!Regex.IsMatch(code, @"[\u3400-\u9fff]"), "Inline Chinese copy in " + file);
        const string calls = @"\b(?:T|F)\(\s*(?:[^""()\n]*\?\s*)?""(?<key>[\w.]+)""(?:\s*:\s*""(?<key>[\w.]+)"")?";
        foreach (Match call in Regex.Matches(code, calls))
            foreach (Capture key in call.Groups["key"].Captures)
                Require(ui.ContainsKey(key.Value), $"Missing UI key {key.Value} in {file}");
    }
    var path = Path.Combine(temp, "ui.json");
    var edited = new Dictionary<string,string>(ui) { ["new"] = "reloaded" };
    File.WriteAllText(path, JsonSerializer.Serialize(edited));
    Require(Book.Read<Dictionary<string,string>>(path)["new"] == "reloaded", "UI reload");
}

void CheckArcade(List<Cartridge> carts)
{
    Require(carts.Count(c => !c.External && c.Id is "cable" or "dash") == 2 &&
            carts.Any(c => c.External && c.Id == "relay"), "Missing built-in or sample cartridge");
    foreach (var c in carts.Where(c => c.Kind == "cable"))
    {
        var game = new Cable(c);
        var solution = new Cable(c, false);
        Require(!game.Won && solution.Won, c.Id);
        for (int i = 0; i < game.Tiles.Length && !game.Won; i++)
            if (solution.Live[i])
                for (int j = 0; j < 3 && game.Tiles[i] != solution.Tiles[i]; j++) game.Turn(i);
        Require(game.Won && game.Score == 100, c.Id);
    }
    var dash = carts.Single(c => c.Id == "dash");
    var human = new Dash(dash);
    var idle = new Dash(dash);
    for (int f = 0; f < 60 * 30; f++)
    {
        int row = Math.Clamp((int)Math.Floor((f / 60d - 1.9) * 1000 / dash.IntervalMs), 0, dash.Waves.Length - 1);
        human.Target = dash.Waves[row].IndexOf('o');
        human.Step(1f / 60);
        idle.Step(1f / 60);
    }
    Require(human.Won && human.Score == 100 && idle.Lost && idle.Score == 0, "dash");

    var builtins = Directory.CreateDirectory(Path.Combine(temp, "content","arcade")).FullName;
    File.Copy(Path.Combine(root,"content","arcade","cabinet.json"), Path.Combine(builtins,"cabinet.json"));
    void Install(string folder, string id, string title)
    {
        var dir = Directory.CreateDirectory(Path.Combine(temp, folder)).FullName;
        var cart = new { id, title, format=1, kind="cable", description="test", instructions=new[]{"test"},
            board=new[]{"─┐.",".└─"}, turns=new[]{"010","030"} };
        File.WriteAllText(Path.Combine(dir,"manifest.json"), JsonSerializer.Serialize(cart));
    }
    Install("content/arcade/test", "test", "first");
    var warnings = new List<string>();
    Require(Catalog.Scan(temp, warnings.Add).Single().Title == "first", "base cart");
    Install("expansions/test", "test", "shadow");
    Install("expansions/side", "side", "extra");
    Install("expansions/bad", "?", "broken");
    var malformed = Directory.CreateDirectory(Path.Combine(temp,"expansions","partial"));
    File.WriteAllText(Path.Combine(malformed.FullName, "manifest.json"), "{");
    var scanned = Catalog.Scan(temp, warnings.Add);
    Require(scanned.Count == 2 && warnings.Count == 3 && scanned[0].Title == "first" &&
            scanned[1].External && scanned[1].Id == "side", "extension rescan or duplicate");
    Install("expansions/side", "side", "reloaded");
    Require(Catalog.Scan(temp,warnings.Add)[1].Title == "reloaded", "extension text reload");
}

// Each queue entry is a real playthrough position. Only unlock collected
// endings after a pass, so one branch cannot leak progress into its siblings.
static void CheckStory(Book book)
{
    string[] required = ["gpt", "claude", "gemini", "deepseek", "grok"];
    var all = book.Nodes.Values.Where(n => n.Ending != null).Select(n => n.Ending.Id).ToHashSet();
    Require(all.Count >= 8 && all.IsSupersetOf(required.Append("true")), "missing endings");
    var seen = new HashSet<string>();
    var profile = new Profile();
    List<Slot> Walk(Profile current)
    {
        var session = new Session(book, current);
        var queue = new Queue<Slot>();
        var visited = new HashSet<string>();
        var ends = new List<Slot>();
        queue.Enqueue(session.Snapshot());
        while (queue.TryDequeue(out var s))
        {
            if (!visited.Add(s.Current.Node)) continue;
            seen.Add(s.Current.Node);
            Require(session.Restore(s), "restore");
            while (!session.Last) Require(session.Step(), "advance " + session.At);
            var node = session.Current;
            var before = session.At;
            if (node.Ending != null)
            {
                if (node.Ending.Id == "true") Require(current.Endings.IsSupersetOf(required), "early true");
                ends.Add(session.Snapshot());
            }
            foreach (var option in node.Paths())
            {
                if (node.Choices != null)
                {
                    bool allowed = option.Requires == null || option.Requires.All(current.Endings.Contains);
                    Require(allowed == session.Available.Contains(option), "gate " + option.To);
                    if (!allowed)
                    {
                        bool denied = false;
                        try { session.Choose(option); } catch (InvalidOperationException) { denied = true; }
                        Require(denied && session.At == before, "locked path " + option.To);
                        continue;
                    }
                    session.Choose(option);
                }
                else if (node.Arcade != null) session.Settle(option.To == node.Arcade.Win);
                else Require(session.Step(), option.To);
                Require(session.At == new Position(option.To), "jump " + option.To);
                queue.Enqueue(session.Snapshot());
                Require(session.Undo() && session.At == before, "undo " + option.To);
            }
        }
        return ends;
    }
    int previous;
    do
    {
        previous = profile.Endings.Count;
        var runner = new Session(book, profile);
        foreach (var slot in Walk(profile))
        {
            Require(runner.Restore(slot), "restore ending");
            runner.Unlock();
        }
        Console.WriteLine($"Endings unlocked: {profile.Endings.Count}/{all.Count}");
    } while (profile.Endings.Count > previous && profile.Endings.Count < all.Count);
    Walk(profile);
    Require(profile.Endings.SetEquals(all) && seen.SetEquals(book.Nodes.Keys), "unreachable ending or node");
    Require(Walk(new Profile { Endings = required.ToHashSet() })
        .Any(slot => book.Nodes[slot.Current.Node].Ending.Id == "true"), "true requires more than five routes");
    foreach (var missing in required)
        Walk(new Profile { Endings = all.Except(new[]{ "true", missing }).ToHashSet() });
}

void CheckSaves(Book book)
{
    var s = new Session(book, new Profile());
    var disk = new Saves(temp);
    var profile = new Profile { Endings = { "grok", "gpt" }, Best = { ["dash"] = 90 } };
    Require(disk.Write("profile", profile), "profile write");
    var loaded = disk.Read<Profile>("profile");
    Require(loaded.Endings.SetEquals(profile.Endings) && loaded.Best["dash"] == 90, "profile reload");
    string key = Saves.Key(1);
    var first = s.At;
    Require(!s.Undo() && s.Step(), "start");
    var snap = s.Snapshot();
    Require(disk.Write(key, snap) && s.Undo() && s.At == first, "snapshot");
    Require(s.Restore(disk.Read<Slot>(key)) && s.At == snap.Current && s.Past.SequenceEqual(snap.Past), "roundtrip");
    Require(!s.Restore(snap with { Current = new Position("", -1) }) && s.At == snap.Current, "bad position");
    Require(s.Undo() && s.At == first && disk.Write(key,s.Snapshot()), "loaded rollback");
    var file = Path.Combine(temp,key+".json");
    File.WriteAllText(file,"{");
    Require(disk.Read<Slot>(key)?.Current == snap.Current, "recover backup");
    File.WriteAllText(file+".bak","{");
    Require(disk.Read<Slot>(key) == null && !s.Restore(null), "both files damaged");
}
