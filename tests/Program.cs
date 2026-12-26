using System.IO.Compression;
using System.Security.Cryptography;
using AfterHours.Arcade;
using AfterHours.Core;
using System.Text.Json;
using System.Text.RegularExpressions;

string root = Path.GetFullPath(args.Single());
string temp = Directory.CreateTempSubdirectory("afterhours-checks-").FullName;
try
{
    var languages = LanguagePack.Discover(root);
    var chinese = LanguagePack.Load(root, languages.Single(l => l.Code == LanguagePack.Default));
    CheckUpdates();
    CheckSessions();
    var carts = Catalog.Scan(root, error => throw new InvalidDataException(error));
    CheckArcade(carts);
    CheckFreePlay(carts);
    CheckStages();
    CheckPlugins();
    CheckMobileFiles();
    var book = Book.Open(root, chinese, carts.Select(c => c.Id));
    Require(Book.Open(root,chinese).Nodes.Count == book.Nodes.Count, "runtime without installed games");
    bool rejected = false;
    try { Book.Open(root,chinese,Array.Empty<string>()); } catch (InvalidDataException) { rejected = true; }
    Require(rejected, "build must reject missing story cartridges");
    CheckLanguages(languages, chinese, book);
    CheckStanding(book);
    CheckName(book);
    CheckPlayback(book);
    CheckReading(book);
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

static void CheckUpdates()
{
    const string local = "v2026.11.9", next = "v2026.11.10";
    static byte[] Manifest(string version, object builds) =>
        JsonSerializer.SerializeToUtf8Bytes(new { version, builds });
    static void Expect(byte[] json, UpdateStatus expected, string reason, bool android = false,
                       string expectedTag = null, int? expectedBuild = null)
    {
        var status = ReleaseCheck.Evaluate(json, local, 9, android, out var tag, out var build);
        Require(status == expected && (expectedTag == null || tag == expectedTag) &&
            (expectedBuild == null || build == expectedBuild), $"Update {reason}: {status} {tag} #{build}");
    }

    foreach (string tag in new[] { next, "v2026.12.0", "v2027.01.0", "v2026.11.65535" })
    {
        var newer = Manifest(tag, new { windows = 1, android = 2 });
        Expect(newer, UpdateStatus.NewVersion, tag, expectedTag:tag);
        Expect(newer, UpdateStatus.NewVersion, tag, android:true, expectedTag:tag);
    }
    Expect(Manifest("v2026.10.99", new { windows = 90 }), UpdateStatus.Current, "older month");

    var androidRebuild = Manifest(local, new { windows = 9, android = 10 });
    Expect(androidRebuild, UpdateStatus.Current, "same Windows build");
    Expect(androidRebuild, UpdateStatus.NewBuild, "Android rebuild", true, local, 10);
    var windowsRebuild = Manifest(local, new { android = 8, windows = 23 });
    Expect(windowsRebuild, UpdateStatus.Current, "older Android build", android:true);
    Expect(windowsRebuild, UpdateStatus.NewBuild, "Windows rebuild", expectedTag:local, expectedBuild:23);
    Expect(Manifest(next, new { windows = 10 }), UpdateStatus.Unavailable, "no Android package", android:true);
    Expect(Manifest(next, new { android = 10 }), UpdateStatus.Unavailable, "no Windows package");

    foreach (string tag in new[] { "v2026.13.0", "v2027.00.0", "v2027.01.01", "v2027.01.65536",
                                  "v2027.01.0-beta", "v2027.01.0/../../other", "v2027.01.0\n" })
        Expect(Manifest(tag, new { windows = 10 }), UpdateStatus.Invalid, tag);
    foreach (object builds in new object[] {
        null, new { }, new[] { 1 }, new { windows = 0 }, new { windows = -1 },
        new { windows = 2147483648L }, new { windows = 1.5 }, new { windows = "10" },
        new { windows = true }, new { windows = 11, android = 0 }
    }) Expect(Manifest(next, builds), UpdateStatus.Invalid, JsonSerializer.Serialize(builds));
    foreach (string raw in new[] {
        "", "{", "{}", """{"builds":{"windows":1}}""", """{"version":"v2026.12.1"}""",
        """{"version":"\uD800","builds":{"windows":1}}""",
        """{"version":"v2026.12.0","version":"v2026.12.1","builds":{"windows":1}}""",
        """{"version":"v2026.12.1","builds":{"windows":1},"builds":{"android":2}}""",
        """{"version":"v2026.12.1","builds":{"windows":1,"windows":2}}""",
        """{"draft":false,"prerelease":false,"tag_name":"v2026.12.1","assets":[]}"""
    }) Expect(System.Text.Encoding.UTF8.GetBytes(raw), UpdateStatus.Invalid, raw);
    Console.WriteLine("Updates: Pages manifest, numeric versions, platform builds and invalid responses");
}

void CheckText(Dictionary<string,string> ui)
{
    foreach (var (k, v) in ui)
    {
        Require(!string.IsNullOrWhiteSpace(v), k);
        _ = string.Format(v, 1, 2, 3);
    }
    foreach (var k in "new continue load save arcade gallery options quit back reload choice skip run ending speeds who.gpt who.claude who.gemini who.deepseek who.grok who.hero".Split(' '))
        Require(ui.ContainsKey(k), "Missing UI key " + k);
    foreach (var kind in new[] { "cable", "dash", "tide" })
    {
        Require(ui.ContainsKey($"free.{kind}"), "Missing free-play description " + kind);
        for (int stage = 1; stage <= Profile.StageCount; stage++)
            Require(ui.ContainsKey($"stage.{kind}.{stage}"), $"Missing stage title {kind} {stage}");
    }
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

void CheckMusic(Book book, Dictionary<string,string> ui)
{
    var ids=ui.Keys.Where(k=>k.StartsWith("track.",StringComparison.Ordinal)).Select(k=>k[6..]).ToHashSet();
    var used=book.Nodes.Values.Select(n=>n.Bgm).Append("loop").Append("arcade");
    Require(ids.SetEquals(used), "unlisted or unused music");
    foreach (var id in ids)
    {
        using var file=File.OpenRead(Book.MusicPath(root,id));
        var header=new byte[4];
        file.ReadExactly(header);
        Require(header.AsSpan().SequenceEqual("OggS"u8),id+" audio");
    }
    var themes=book.Nodes.Values.Where(n=>n.Movie!=null && n.Movie.EndsWith("_1"))
        .Select(n=>n.Bgm).Distinct().ToArray();
    Require(themes.Length==5,"distinct lead themes");
    Console.WriteLine($"Music: {ids.Count} cues, {themes.Length} character themes");
}

static void CheckStanding(Book book)
{
    // A line viewed in isolation (e.g. after loading a save) must match forward playback.
    foreach (var ep in book.Nodes.Values)
    {
        var poses = new Dictionary<string,string>();
        string still = ep.Still;
        string actor = null;
        for (int i = 0; i < ep.Lines.Length; i++)
        {
            var row = ep.Lines[i];
            Require(ep.ShowingCg(i) == (ep.Bg.StartsWith("cg_", StringComparison.Ordinal) ||
                (still != null && row.Length != 3)), "CG playback guard " + ep.Id);
            if (row[0] is not ("" or "hero")) actor = row[0];
            if (row.Length == 3)
            {
                still = null;
                poses[actor] = row[2] == "base" ? actor : actor + "_" + row[2];
            }
            string sprite = actor == null ? null : poses.GetValueOrDefault(actor, actor);
            var expected = ep.Bg.StartsWith("cg_") ? (ep.Bg, null) :
                still == null ? (ep.Bg, sprite) : (still, null);
            Require(ep.StageAt(i) == expected, $"standing character at {ep.Id}:{i}");
        }
    }

    var scene = new Episode("one","1","hall",[
        ["gpt","wait"], ["gpt","yes","joy"], ["claude","hi"], ["claude","ok","calm"],
        ["gpt","hi"], ["hero","go"], ["","pause"], ["gpt","reset","base"], ["claude","again"]
    ],Next:"two", Still:"opening");
    var next = new Episode("two","2","pier",[["hero","go"], ["claude","first"]]);
    var test = new Book("one", new() { ["one"]=scene, ["two"]=next });
    var s = new Session(test, new());
    (string,string) Stage() => s.Current.StageAt(s.At.Line);
    Require(Stage()==("opening",null) && s.Step() && Stage()==("hall","gpt_joy"), "leave still on first pose");
    Require(s.Undo() && Stage()==("opening",null), "undo restores still");
    Require(s.Step() && s.Step() && Stage()==("hall","claude"), "another actor starts from base");
    Require(s.Step() && s.Step() && s.Step() && s.Step() && Stage()==("hall","gpt_joy"), "per-actor memory");
    var slot = s.Snapshot() with {Past=[]};
    Require(s.Step() && Stage()==("hall","gpt") && s.Step() && Stage()==("hall","claude_calm"), "explicit reset");
    Require(s.Step() && Stage()==("pier",null) && s.Step() && Stage()==("pier","claude"), "session boundary");
    Require(s.Restore(slot) && Stage()==("hall","gpt_joy"), "restore without history");
    Require((scene with {Bg="cg_test"}).StageAt(3)==("cg_test",null), "unobstructed CG");
    Require((scene with {Lines=[["gpt","hello"]]}).StageAt(0)==("opening",null), "still without poses");
}

void CopyCabinet(string destination)
{
    string dir = Directory.CreateDirectory(LanguagePack.Folder(destination, LanguagePack.Default)).FullName;
    File.Copy(Path.Combine(LanguagePack.Folder(root,LanguagePack.Default),"cabinet.json"), Path.Combine(dir,"cabinet.json"));
}

void CheckSessions()
{
    var data = Path.Combine(temp, "sessions");
    var story = Directory.CreateDirectory(Path.Combine(data, "content", "story")).FullName;
    var routes = Directory.CreateDirectory(Path.Combine(story, "01_demo")).FullName;
    var shared = Directory.CreateDirectory(Path.Combine(story, "memory_test")).FullName;
    var art = Directory.CreateDirectory(Path.Combine(data, "assets","art")).FullName;
    File.WriteAllBytes(Path.Combine(art, "hall.webp"), []);
    File.WriteAllText(Path.Combine(story,"index.json"), """{"start":"begin"}""");
    var ui = new Dictionary<string,string> { ["track.day"]="Day", ["track.night"]="Night" };
    var pack = new LanguagePack(new("test","Test"),ui,new(),new(),new());
    void Write(string dir, string file, Episode node)
    {
        pack.Story[node.Id] = new(node.Chapter, node.Lines.Select(row=>row[1]).ToArray(), Ending:node.Ending?.Title);
        var cues = node with { Chapter=null, Lines=node.Lines.Select(row=>row.Where((_,i)=>i!=1).ToArray()).ToArray() };
        File.WriteAllText(Path.Combine(dir,file+".json"), JsonSerializer.Serialize(cues,Book.Format));
    }
    var begin = new Episode("begin","Start","hall",[["","First"]],Next:"end",Memories:["memory_test"],Bgm:"day");
    Write(routes,"01",begin);
    Write(routes,"02",new("end","End","hall",[["","Done"]],Ending:new("a","Title"),Bgm:"day"));
    var part = new Episode("one","Earlier","hall",[["","Original"]],Bgm:"night");
    Write(shared,"02_tail",part with {Id="two"});
    Write(shared,"01_first",part);
    var r = new Session(Book.Open(data, pack),new());
    Require(r.Step() && r.Line[1]=="Original", "memory entry");
    var slot = r.Snapshot();
    File.Delete(Path.Combine(shared,"01_first.json"));
    Write(shared,"01_renamed",part with { Lines=[["","Edited"]] });
    r = new Session(Book.Open(data, pack),new());
    Require(r.Restore(slot) && r.Line[1]=="Edited" && r.Current.Bgm=="night" && r.Step() && r.Line[1]=="Original" &&
        r.Step() && r.At.Node=="end" && r.Current.Bgm=="day", "edit one file, resume inside memory, return");
    void Reject(string reason)
    {
        try { Book.Open(data, pack); }
        catch (InvalidDataException) { return; }
        throw new Exception(reason);
    }
    Write(routes,"01",begin with { Bgm="missing" });
    Reject("unlisted track");
    Write(routes,"01",begin with { Id="two" });
    Reject("duplicate id");
    Write(routes,"01",begin with { Memories=["memory_gone"] });
    Reject("missing memory");
    Write(routes,"01",begin with { Next="missing" });
    Reject("missing target");
    var standing = Directory.CreateDirectory(Path.Combine(data,"assets","standing")).FullName;
    ui["who.hero"]="Hero";
    ui["who.gpt"]="GPT";
    File.WriteAllBytes(Path.Combine(standing,"gpt.webp"), []);
    Write(routes,"01",begin with {Lines=[["gpt","Hi","shy"]]});
    Reject("missing pose file");
    foreach (var pose in new[] { "base", "calm", "think", "shy", "sad", "joy", "surprise" })
    {
        string key = pose == "base" ? "gpt" : "gpt_"+pose;
        File.WriteAllBytes(Path.Combine(standing,key+".webp"), []);
        Write(routes,"01",begin with {Lines=[["gpt","Hi",pose]]});
        Require(Book.Open(data,pack).Nodes["begin"].StageAt(0)==("hall",key),pose);
    }
    foreach (string[] invalid in new string[][] {
        ["gpt","Hi","unknown"], ["hero","Hi","joy"], ["","Hi","base"],
        ["gpt","Hi",""], ["gpt","Hi",null], ["gpt","Hi","shy","joy"] })
    {
        Write(routes,"01",begin with {Lines=[invalid]});
        Reject("invalid pose: "+string.Join(",",invalid));
    }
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

    CopyCabinet(temp);
    void Install(string folder, string id, string title)
    {
        var dir = Directory.CreateDirectory(Path.Combine(temp, folder)).FullName;
        var cart = new { id, title, format=1, kind="cable", description="test", instructions=new[]{"test"},
            board=new[]{"─┐.",".└─"}, turns=new[]{"010","030"} };
        File.WriteAllText(Path.Combine(dir,"manifest.json"), JsonSerializer.Serialize(cart));
    }
    Install("content/arcade/test", "test", "first");
    var warnings = new List<string>();
    Require(Catalog.Scan(temp, warnings.Add).Single() is { Title: "first", FreePlay: "" },
        "legacy cart keeps its fixed layout");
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
    string path = Path.Combine(temp, "expansions", "side", "manifest.json");
    var wrongMode = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path));
    wrongMode["freePlay"] = "dash";
    File.WriteAllText(path, wrongMode.ToJsonString());
    Require(Catalog.Scan(temp, warnings.Add).Single().Id == "test", "flight mode on a cable board");
}

static void CheckFreePlay(List<Cartridge> carts)
{
    var cable = carts.Single(c => c.Id == "cable");
    var dash = carts.Single(c => c.Id == "dash");
    Require(cable.FreePlay == "cable" && dash.FreePlay == "dash" &&
            carts.Single(c => c.Id == "relay") is { Kind: "cable", FreePlay: "tide" },
        "free modes must preserve fixed story kinds");
    string originals = JsonSerializer.Serialize(carts);
    int[] rates = [10, 24, 30, 60, 120];
    for (int stage = 1; stage <= Profile.StageCount; stage++)
    {
        var circuits = new HashSet<string>();
        var flights = new HashSet<string>();
        var tides = new HashSet<string>();
        for (int seed = 0; seed < 32; seed++)
        {
            string at = $"stage {stage}, seed {seed}";
            var board = FreeBoards.Generate(cable, stage, seed);
            var wire = new Cable(board);
            var solution = new Cable(board, false);
            int[] initial = [..wire.Tiles];
            circuits.Add(string.Join(",", initial));
            int detour = solution.Live.Count(v => v) - (wire.Width + wire.Height - 1);
            Require(Cable.Valid(board) && (stage == 1 ? detour == 0 : detour > 0), "detour " + at);
            for (int i = 0; i < initial.Length && !wire.Won; i++)
                if (solution.Live[i])
                    for (int n = 0; n < 3 && wire.Tiles[i] != solution.Tiles[i]; n++) wire.Turn(i);
            Require(wire.Won && wire.Score == 100 && wire.Moves > 0, "solve cable " + at);
            Require(new Cable(board).Tiles.SequenceEqual(initial) &&
                    new Cable(FreeBoards.Generate(cable, stage, seed)).Tiles.SequenceEqual(initial), "retry cable " + at);

            var run = FreeBoards.Generate(dash, stage, seed);
            flights.Add(string.Concat(run.Waves));
            Require(Dash.Valid(run) && run.Waves.SequenceEqual(FreeBoards.Generate(dash, stage, seed).Waves),
                "flight layout " + at);
            int lane = run.Waves[0].Length / 2;
            foreach (var row in run.Waves)
            {
                int star = row.IndexOf('o');
                Require(row.Count(c => c == 'o') == 1 && Math.Abs(star - lane) <= 1, "reachable stars " + at);
                lane = star;
            }
            Require(Enumerable.Range(0, run.Waves[0].Length).All(i => run.Waves.Count(w => w[i] == 'o') < run.Goal),
                "stationary flight win " + at);
            if (seed < rates.Length)
            {
                var game = new Dash(run);
                int row = 0, fps = rates[seed];
                for (int f = 0; f < fps * 60 && !game.Won && !game.Lost; f++)
                {
                    // Only change lanes after clearing the preceding collision window.
                    if (row + 1 < run.Waves.Length && game.Offset(row) > .42f) row++;
                    game.Target = run.Waves[row].IndexOf('o');
                    game.Step(1f / fps);
                }
                Require(game.Won && game.Lives == run.Lives && game.Score == 100, $"flight {fps} FPS " + at);
                var retry = new Dash(run);
                Require(retry.Caught == 0 && retry.Item(0, retry.Target) == 'o', "retry flight " + at);
            }

            var tide = new Tide(stage, seed);
            var cells = Enumerable.Range(0, tide.Width * tide.Height);
            var lights = cells.Select(tide.IsLit).ToArray();
            tides.Add(string.Join("", cells.Select(i => (tide.IsLit(i), tide.IsDiagonal(i)))));
            Require(!tide.Won && tide.Score == 0 && tide.Solution.Any(tide.IsDiagonal) == (stage >= 3),
                "beacon mix " + at);
            tide.Tap(0);
            Require(cells.All(i => tide.IsLit(i) == (lights[i] ^ tide.Affects(0, i))), "beacon pulse " + at);
            tide.Tap(0);
            Require(cells.Select(tide.IsLit).SequenceEqual(lights), "pulse cancellation " + at);
            var fresh = new Tide(stage, seed);
            Require(fresh.Moves == 0 && cells.Select(fresh.IsLit).SequenceEqual(lights) &&
                    fresh.Solution.SequenceEqual(tide.Solution), "retry beacons " + at);
            foreach (int tap in fresh.Solution) { fresh.Tap(tap); tide.Tap(tap); }
            Require(fresh.Won && fresh.Moves == fresh.Par && fresh.Score == 100 &&
                    tide.Won && tide.Score == 96, "beacon solution and extra turns " + at);
        }
        Require(circuits.Count > 1 && flights.Count > 1 && tides.Count > 1, "new layouts at stage " + stage);
    }
    Require(JsonSerializer.Serialize(carts) == originals, "free play changed a story cartridge");
    Console.WriteLine("Free play: six stages, 32 seeds per game, retries and reachable routes at 10–120 FPS");
}

void CheckStages()
{
    var disk = new Saves(temp);
    Require(disk.Write("previous-mobile-profile", new {
        InstallerPrompt = "v2026.12.2/5", Endings = new[] { "gpt" }, Music = 4,
        StageBest = new Dictionary<string,int> { ["relay:1"] = 96 }
    }), "write v2026.12.2 profile");
    var previous = disk.Read<Profile>("previous-mobile-profile");
    Require(previous != null && previous.Music == 4 && previous.Endings.Contains("gpt") &&
            previous.StageScore("relay", 1) == 96 && disk.Write("previous-mobile-profile", previous) &&
            !File.ReadAllText(Path.Combine(temp,"previous-mobile-profile.json")).Contains("installerPrompt"),
            "preserve progress and retire the Android cleanup marker");
    Require(disk.Write("arcade-profile", new { Best = new { cable = 100 } }), "legacy arcade score");
    var p = disk.Read<Profile>("arcade-profile");
    Require(p.Best["cable"] == 100 && p.Cleared("cable") == 0 && p.StageBest.Count == 0,
        "old high scores must not unlock stages");
    Require(!p.RecordStage("cable", 0, 100) && !p.RecordStage("cable", 2, 100) &&
            !p.RecordStage("cable", 1, 59) && !p.RecordStage("cable", 1, 101), "locked or invalid stage");
    Require(Profile.StageCount == 6, "free stage count");
    for (int stage = 1; stage <= Profile.StageCount; stage++)
    {
        Require(p.RecordStage("cable", stage, 60) && p.Cleared("cable") == stage, "pass stage " + stage);
        Require(p.RecordStage("cable", stage, 80) && !p.RecordStage("cable", stage, 70) &&
                !p.RecordStage("cable", stage, 80), "keep stage best " + stage);
    }
    Require(!p.RecordStage("cable", 7, 100) && p.Cleared("dash") == 0 &&
            p.RecordStage("dash", 1, 100) && disk.Write("arcade-profile", p), "independent progress");
    var saved = disk.Read<Profile>("arcade-profile");
    Require(saved.Cleared("cable") == 6 && saved.Cleared("dash") == 1 && saved.Cleared("relay") == 0 &&
            saved.StageScore("cable", 1) == 80 && saved.StageScore("dash", 1) == 100 &&
            saved.Best["cable"] == 100, "saved stage scores");
    saved.StageBest["cable:2"] = 101;
    Require(saved.Cleared("cable") == 1, "invalid scores break contiguous progress");
}

void CheckPlugins()
{
    var host = Path.Combine(temp, "plugin-host");
    CopyCabinet(host);
    var builtins = Directory.CreateDirectory(Path.Combine(host, "content", "arcade")).FullName;
    foreach (var file in new[] { "cable/manifest.json", "dash/manifest.json" })
    {
        var target = Path.Combine(builtins, file);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(Path.Combine(root, "content", "arcade", file), target);
    }

    // No dependency on the sample plug-in. Every rescan must leave both built-ins available.
    List<Cartridge> Scan(int expectedWarnings = 0)
    {
        var warnings = new List<string>();
        var list = Catalog.Scan(host, warnings.Add);
        Require(warnings.Count == expectedWarnings, "plug-in warnings: " + string.Join("; ", warnings));
        Require(list.Where(c => !c.External).Select(c => c.Id).SequenceEqual(new[] { "cable", "dash" }),
            "built-ins changed during plug-in rescan");
        return list.Where(c => c.External).ToList();
    }
    Require(Scan().Count == 0, "host without plug-ins");
    var folder = Directory.CreateDirectory(Path.Combine(host, "expansions", "sample")).FullName;
    string manifest = Path.Combine(folder, "manifest.json");
    string script = Path.Combine(folder, "play.gd");
    void Write(string entry = "play.gd", string id = "probe")
    {
        File.WriteAllText(manifest, JsonSerializer.Serialize(new {
            format = 1, id, kind = "gdscript", entry, title = "mini", description = "demo",
            instructions = new[] { "play" }, strings = new { hint = "hello" }
        }));
    }
    Write();
    Require(Scan(1).Count == 0, "missing script");
    File.WriteAllText(script, "extends Control");
    var cart = Scan().Single();
    Require(cart.Id == "probe" && cart.Kind == "gdscript" && cart.Folder == folder &&
            cart.ReadScript() == "extends Control", "script discovery");
    using var info = JsonDocument.Parse(cart.PluginInfoJson());
    using var free = JsonDocument.Parse(cart.PluginInfoJson(12345));
    var data = info.RootElement;
    Require(data.GetProperty("free_seed").GetInt32() == 0 &&
            free.RootElement.GetProperty("free_seed").GetInt32() == 12345, "story and free plug-in seeds");
    Require(data.GetProperty("entry").GetString() == "play.gd" &&
            data.GetProperty("strings").GetProperty("hint").GetString() == "hello" &&
            data.GetProperty("folder").GetString() == folder.Replace(Path.DirectorySeparatorChar, '/') &&
            !data.TryGetProperty("labels", out _), "plug-in contract");
    File.WriteAllText(script, "not source code");
    Require(Scan().Single().ReadScript() == "not source code", "scan must not parse or run scripts");
    File.Delete(script);
    bool rejected = false;
    try { cart.ReadScript(); } catch (FileNotFoundException) { rejected = true; }
    Require(rejected && Scan(1).Count == 0, "missing entry after scan");
    File.WriteAllBytes(script, []);
    Require(Scan(1).Count == 0, "empty script");
    File.WriteAllBytes(script, new byte[1024 * 1024 + 1]);
    Require(Scan(1).Count == 0, "oversize script");
    File.WriteAllText(script, "extends Control");
    File.Copy(script, Path.Combine(host, "expansions", "outside.gd"));
    foreach (var bad in new[] { "", "../outside.gd", @"..\outside.gd", script, "play.gd\n", "play.cs" })
    {
        Write(bad);
        Require(Scan(1).Count == 0, "entry path accepted: " + bad);
    }
    if (!OperatingSystem.IsWindows()) // Windows symlink creation can require elevated privileges.
    {
        File.CreateSymbolicLink(Path.Combine(folder, "alias.gd"), script);
        Write("alias.gd");
        Require(Scan(1).Count == 0, "linked script");
    }
    Write(id: "dash");
    Require(Scan(1).Count == 0, "plug-in shadowed a built-in");
    Write();
    var misplaced = Directory.CreateDirectory(Path.Combine(builtins, "misplaced")).FullName;
    File.Copy(manifest, Path.Combine(misplaced, "manifest.json"));
    File.Copy(script, Path.Combine(misplaced, "play.gd"));
    var moved = Path.Combine(host, "expansions", "renamed");
    Directory.Move(folder, moved);
    Require(Scan(1).Single().Folder == moved, "folder rename or misplaced plug-in");
    Directory.Delete(moved, true);
    Require(Scan(1).Count == 0, "plug-in removal");
}

void CheckPlayback(Book book)
{
    var disk = new Saves(temp);
    Require(disk.Write("legacy-profile", new { Speed = 1 }), "write old profile");
    var profile = disk.Read<Profile>("legacy-profile");
    Require(profile is { PlaybackRate: 1, Speed: 1 }, "old profile defaults to 1x");
    foreach (int rate in new[] { 2, 4, 8, 16, 1 })
    {
        profile.CyclePlaybackRate();
        Require(profile.PlaybackRate == rate && profile.Speed == 1, "cycle playback " + rate);
        Require(disk.Write("rate", profile) && disk.Read<Profile>("rate")?.PlaybackRate == rate,
            "persist playback " + rate);
    }
    foreach (int invalid in new[] { -1, 0, 3, 32, int.MaxValue })
        Require(disk.Write("rate", new { PlaybackRate = invalid }) && disk.Read<Profile>("rate")?.PlaybackRate == 1,
            "invalid playback " + invalid);

    var run = new Session(book, profile);
    Require(book.Nodes.Values.Any(ep => ep.Important && ep.Next != null && ep.WarnOnSkip) &&
            book.Nodes.Values.Any(ep => !ep.WarnOnSkip), "important and ordinary dialogue");
    foreach (var ep in book.Nodes.Values)
    {
        var start = new Position(ep.Id, (ep.Lines.Length - 1) / 2);
        Require(run.Restore(new Slot(start, [], DateTime.Now, ep.Signature ? null : "QA")), ep.Id);
        bool warn = ep.Important || ep.Signature || ep.Choices != null || ep.Arcade != null ||
            ep.Ending != null || ep.Movie != null || ep.Still != null || ep.Bg.StartsWith("cg_", StringComparison.Ordinal);
        Require(ep.WarnOnSkip == warn, "skip warning " + ep.Id);
        if (ep.ShowingCg(start.Line))
        {
            run.SkipToBoundary();
            Require(run.At == start && !run.Undo(), "cannot skip a CG " + ep.Id);
            continue;
        }
        run.SkipToBoundary();
        run.SkipToBoundary();
        var last = new Position(ep.Id, ep.Lines.Length - 1);
        Require(run.At == last && run.AwaitingName == ep.Signature, "skip boundary " + ep.Id);
        var checkpoint = run.Snapshot();
        if (ep.Next != null && !ep.Signature)
        {
            // This also checks expanded memory sessions and the return to their calling route.
            Require(run.Step() && run.At == new Position(ep.Next), "skip destination " + ep.Id);
        }
        else
        {
            Require(!run.Step() && run.At == last, "skip bypassed interaction " + ep.Id);
            if (ep.Choices != null)
                Require(run.Available.SequenceEqual(ep.Choices.Where(o => !(o.Requires?.Length > 0))),
                    "skip changed choice gates " + ep.Id);
        }
        Require(run.Restore(checkpoint) && run.At == last, "restore skip " + ep.Id);
        Require(run.Undo() == (start != last) && run.At == start && !run.Undo(), "single skip rollback " + ep.Id);
    }
    Require(profile.Endings.Count == 0 && profile.Movies.Count == 0 && profile.Best.Count == 0, "skip rewards");
    Console.WriteLine($"Playback: five rates and {book.Nodes.Count} skip boundaries");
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
            if (session.AwaitingName) Require(session.Sign("QA"), "sign in");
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
                else if (node.Arcade is { } arcade)
                    session.Settle(option.To == arcade.Excellent ? 100 :
                        option.To == arcade.Win ? 60 : option.To == arcade.Lose ? 0 : null);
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

// Count each simple route once. Returning to the previous character menu
// does not extend reading time. No timers for choices, games or movies.
static void CheckReading(Book book)
{
    var totals = new Dictionary<string,List<double>>();
    var path = new HashSet<string>();
    var costs = book.Nodes.ToDictionary(p => p.Key, p => p.Value.Lines.Sum(l => Book.AutoSeconds(l[1].Replace(Session.Token,"QA"))));
    void Visit(string id, double seconds)
    {
        if (!path.Add(id)) return;
        var node = book.Nodes[id];
        seconds += costs[id];
        if (node.Ending is { } end)
        {
            if (!totals.ContainsKey(end.Id)) totals.Add(end.Id, new());
            totals[end.Id].Add(seconds);
        }
        foreach (var option in node.Paths()) Visit(option.To,seconds);
        path.Remove(id);
    }
    Visit(book.Start,0);
    foreach (var (id,times) in totals)
    {
        Console.WriteLine($"{id,-10} {times.Count,4} paths, seconds min/mean/max {times.Min():F1} / {times.Average():F1} / {times.Max():F1}");
    }
    Console.WriteLine($"Equal endings, seconds: first {totals.Where(p=>p.Key!="true").Average(p=>p.Value.Average()):F1}, all {totals.Average(p=>p.Value.Average()):F1}");
    foreach (var (id,times) in totals) Require(times.Min() >= 3600, id + " under one hour");
}

void CheckResults(Book book, Dictionary<string,string> ui, bool original)
{
    var movies = new HashSet<string>();
    foreach (var ep in book.Nodes.Values)
    {
        if (original) Require(ep.Lines.All(l=>l[1].Length<=68), "text exceeds two rows: " + ep.Id);
        if (ep.Movie is string clip)
        {
            Require(ui.ContainsKey("movie."+clip) && ep.Still!=null, clip);
            using var stream = File.OpenRead(Path.Combine(root,"assets","video",clip+".ogv"));
            byte[] buf = new byte[64];
            stream.ReadExactly(buf);
            Require(buf.AsSpan(0,4).SequenceEqual("OggS"u8) && buf.AsSpan().IndexOf("theora"u8)>=0,clip);
            movies.Add(clip);
        }
        if (ep.Arcade is not { } a) continue;
        var run = new Session(book, new());
        var checkpoint = new Position(ep.Id,ep.Lines.Length-1);
        Require(run.Restore(new Slot(checkpoint,new(),DateTime.Now)), "challenge position");
        foreach (var (score,target) in new (int?,string)[] {
            (null,a.Skip),(0,a.Lose),(59,a.Lose),(60,a.Win),(89,a.Win),(90,a.Excellent),(100,a.Excellent) })
        {
            run.Settle(score);
            Require(run.At==new Position(target) && run.Undo() && run.At==checkpoint,"score " + score);
        }
    }
    Require(movies.Count==10, "movie count");
    foreach (string role in new[]{"gpt","claude","gemini","grok","deepseek"})
    {
        var challenge=book.Nodes[role+"_game"].Arcade;
        Require(book.Nodes[challenge.Excellent].Movie==role+"_1" && book.Nodes[challenge.Win].Movie==role+"_1"
            && book.Nodes[challenge.Lose].Movie==role+"_2" && book.Nodes[challenge.Skip].Movie==null, role);
        Require(File.Exists(Path.Combine(root,"assets","faces",role+".webp")),role);
    }
}

void CheckName(Book book)
{
    var play = new Session(book, new Profile());
    Require(play.Current.Signature && play.Hero == null, "unsigned badge on new game");
    while (!play.Last) Require(play.Step(), "intro");
    Require(play.AwaitingName && !play.Step(), "name required");
    Require(!play.Sign("  ") && !play.Sign(new string('x',Session.NameLimit+1)) &&
        !play.Sign("a\nb"), "empty, too long or multiline name");
    foreach (var emoji in new[] { "😀", "🌙🌟", "❤️", "👩🏽‍💻", "🇯🇵", "1️⃣", "#⃣", "🏳️‍🌈", "☀" })
    {
        Require(!play.Sign(emoji) && !play.Sign("A"+emoji), "reject emoji in signatures");
        Require(new BadgeText().Edit("A"+emoji+"B", 1+emoji.EnumerateRunes().Count()) == ("AB",1),
            "drop emoji sequences without moving the caret past the suffix");
    }
    foreach (var text in new[] { "晓雨07！", "ロンイ・A", "𠮷野", "O’Neil-S.", "A#1*，。！？", "Cafe\u0301" })
        Require(Session.ValidName(text) && new BadgeText().Edit(text, 1) == (text,1), "ordinary badge text");
    foreach (string mark in new[] { " ", "\t", "\u00a0", "\u2000", "\u3000", "\u2028", "\u200b",
        "\u200c", "\u200d", "\u200e", "\u202e", "\u2060", "\u2066", "\u00ad", "\ufeff", "\u034f",
        "\u115f", "\u180e", "\u2800", "\u3164", "\uffa0", "\ufe0f", "\U000e007f", "\U000e0100", "\U00013441", "\U00013442", "\U00016fe4" })
    {
        Require(!play.Sign(mark) && !play.Sign("A"+mark+"B"), "no invisible characters");
        Require(new BadgeText().Edit(mark+"A"+mark+"B"+mark, 3) == ("AB",1), "strip invisible characters");
    }
    Require(!play.Sign(" A") && !play.Sign("A ") && !play.Sign("\u0301"), "no blank edges or isolated marks");
    Require(new BadgeText().Edit("luna😀tstarlit", 13) == ("lunatstarlit", 12), "filter before truncation");
    Require(new BadgeText().Edit("1234567abc89XY", 10) == ("1234567a89XY",8), "retain existing suffix");
    var edit = new BadgeText();
    const string full = "abcdefghijk9";
    foreach (var part in new[] { "1", "\ufe0f", "\u20e3" })
        Require(edit.Edit(full+part, 13) == (full,12), "split keycap at limit preserves existing digit");
    Require(!play.Sign(Session.Token) && !play.Sign("👨‍👩‍👧‍👦"), "invalid badge");
    const string alias = "\u30ed\u30f3\u30a4";
    Require(play.Sign(alias) && !play.Sign("two") && play.Step(), "sign once");
    Require(play.Render(play.Line[1]).Contains(alias) && play.Hero==alias, "greeting");
    Require(play.Render("{hero} + {hero}") == alias+" + "+alias, "multiple substitutions");
    var data = play.Snapshot();
    Require(play.Undo() && !play.AwaitingName && play.Step(), "undo without new prompt");
    var saves = new Saves(temp);
    Require(saves.Write("name",data), "write named slot");
    var another = new Session(book, new Profile());
    Require(another.Sign("B") && another.Restore(saves.Read<Slot>("name")) && another.Hero==alias,
        "slot takes precedence");
    Require(another.Restore(data with { Hero="晓雨🌙🌟" }) && another.Hero=="晓雨🌙🌟" &&
        another.At==data.Current, "existing signed saves retain their name and position");
    var old = JsonSerializer.Deserialize<Slot>("""{"Current":{"Node":"start","Line":0},"Past":[]}""");
    Require(another.Restore(old) && another.Hero==null && another.Sign("A") &&
        another.At==old.Current && another.Render("{hero}")=="A", "name legacy save in place");
    foreach (var node in book.Nodes.Values)
        foreach (var line in node.Lines)
            Require(line[1].Replace(Session.Token,new string('x',Session.NameLimit)).Length<=68, node.Id);
}

void CheckSaves(Book book)
{
    var s = new Session(book, new Profile());
    var disk = new Saves(temp);
    var profile = new Profile { Endings = { "grok", "gpt" }, Movies = { "gpt_1" }, Best = { ["dash"] = 90 } };
    Require(disk.Write("profile", profile), "profile write");
    var loaded = disk.Read<Profile>("profile");
    Require(loaded.Endings.SetEquals(profile.Endings) && loaded.Best["dash"] == 90 && loaded.Movies.Contains("gpt_1"), "profile reload");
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

void CheckMobileFiles()
{
    var user = Path.Combine(temp, "phone");
    string expansions = Path.Combine(user, "expansions");
    static MemoryStream Zip(params (string path, string text)[] files)
    {
        var result = new MemoryStream();
        using (var zip = new ZipArchive(result, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, text) in files)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(text);
            }
        result.Position = 0;
        return result;
    }

    using var package = Zip(("content/languages/zh-CN/ui.json", "{}"), ("content/story/index.json", "{}"),
        ("content/languages/zh-CN/cabinet.json", File.ReadAllText(Path.Combine(LanguagePack.Folder(root,LanguagePack.Default),"cabinet.json"))),
        ("content/arcade/cable/manifest.json", File.ReadAllText(Path.Combine(root,"content","arcade","cable","manifest.json"))));
    string digest = Convert.ToHexString(SHA256.HashData(package.ToArray()));
    string dir = MobileFiles.PrepareBase(user, digest, package.CopyTo);
    Require(MobileFiles.PrepareBase(user, digest, _ => throw new Exception("cache missed")) == dir, "mobile cache");
    bool failed = false;
    try { MobileFiles.PrepareBase(user, new string('a', 64), s => s.WriteByte(0)); }
    catch (InvalidDataException) { failed = true; }
    Require(failed && Directory.Exists(dir), "failed update must retain mobile base");

    const string manifest = """{"format":1,"id":"probe","kind":"gdscript","entry":"play.gd","title":"a","description":"b","instructions":["go"]}""";
    List<Cartridge> Scan() => Catalog.Scan(dir, e => throw new Exception(e), expansions);
    Cartridge Install(Stream source) => MobileFiles.Import(expansions, source, Scan().Select(c => c.Id));
    Require(Scan().Count == 1 && !MobileFiles.CanRemove(expansions, Scan().Single()), "protect bundled games");
    foreach (var prefix in new[] { "expansions/sample/", "sample/", "" })
    {
        using var zip = Zip((prefix + "manifest.json", manifest), (prefix + "play.gd", "extends Control"));
        var cart = Install(zip);
        Require(cart.Id == "probe" && Scan().Last().ReadScript() == "extends Control", "import + immediate rescan");
        zip.Position = 0;
        Require(Install(zip) == null && Scan().Count == 2, "duplicate must not replace");
        MobileFiles.Remove(expansions, Scan().Last());
        Require(Scan().Count == 1, "uninstall");
    }
    using var shadow = Zip(("manifest.json",manifest.Replace("probe","cable")),("play.gd","extends Control"));
    Require(Install(shadow) == null, "import must not shadow a bundled game");
    foreach (var bad in new[] {
        Zip(("manifest.json",manifest)),
        Zip(("manifest.json",manifest),("play.gd","a"),("../outside","bad")),
        Zip(("manifest.json",manifest),("play.gd","a"),("PLAY.gd","b")),
        Zip(("manifest.json",manifest),("play.gd","a"),("other/manifest.json",manifest)),
        Zip(("manifest.json",manifest),("play.gd","a"),("..\\outside","bad")),
        Zip(("manifest.json",manifest),("play.gd","a"),("/outside","bad")) })
    {
        failed = false;
        try { Install(bad); }
        catch (Exception ex) when (ex is InvalidDataException or IOException) { failed = true; }
        bad.Dispose();
        Require(failed && Scan().Count == 1 && !File.Exists(Path.Combine(user,"outside")), "invalid ZIP leaked into catalog");
    }
    Console.WriteLine("Mobile: offline cache, failed update, import, duplicate rejection, removal, unsafe ZIP");

    string desktop = Directory.CreateDirectory(Path.Combine(dir, "expansions")).FullName;
    var unavailable = new List<string>();
    List<Cartridge> Arcade(params string[] expected)
    {
        unavailable.Clear();
        var warnings = new List<string>();
        var list = Catalog.Scan(dir, warnings.Add, onUnavailable: unavailable.Add, importZips: true);
        Require(unavailable.Order().SequenceEqual(expected.Order()) && warnings.Count == expected.Length,
            "Unavailable cards: " + string.Join(", ", warnings));
        Require(list[0].Id == "cable" && !list[0].External, "missing built-in");
        return list.Skip(1).ToList();
    }
    string untouched = Directory.CreateDirectory(Path.Combine(dir, "import-staging")).FullName;
    File.WriteAllText(Path.Combine(untouched, "keep"), "user content");
    using var sample = Zip(("expansions/probe/manifest.json",manifest),("expansions/probe/play.gd","extends Control"),
        ("expansions/probe/data/level.json","{}"));
    string dropped = Path.Combine(desktop, "first.ZIP");
    string broken = Path.Combine(desktop, "bad.zip");
    string folder = Directory.CreateDirectory(Path.Combine(desktop, "broken")).FullName;
    File.WriteAllText(broken, "bad");
    File.WriteAllBytes(dropped, sample.ToArray());
    Require(!Catalog.Scan(dir, _=>{}).Any(c=>c.Id == "probe"), "read-only scan installed ZIP");
    var installed = Arcade(folder,broken).Single();
    Require(installed.ReadScript() == "extends Control" && MobileFiles.CanRemove(desktop + "/", installed)
        && File.ReadAllText(Path.Combine(untouched,"keep")) == "user content", "desktop install");
    File.WriteAllText(Path.Combine(folder, "manifest.json"), "{");
    Require(Arcade(folder,broken).Count == 1 && File.ReadAllBytes(dropped).SequenceEqual(sample.ToArray()),
        "rescan must ignore installed ZIP and retain user files");
    using var sameId = Zip(("manifest.json",manifest),("play.gd","different"));
    string other = Path.Combine(desktop, "second.zip");
    File.WriteAllBytes(other, sameId.ToArray());
    Require(Arcade(folder,broken,other).Single().ReadScript() == "extends Control", "duplicate ID replaced original");
    File.Delete(other);
    File.Delete(broken);
    Directory.Delete(folder,true);
    File.WriteAllText(Path.Combine(installed.Folder,"keep"),"user file");
    failed = false;
    try { MobileFiles.Remove(desktop, installed); } catch (InvalidDataException) { failed=true; }
    Require(failed && File.Exists(Path.Combine(installed.Folder,"keep")) && Arcade().Single().Id == installed.Id,
        "remove must reject modified directory");
    File.Delete(Path.Combine(installed.Folder,"keep"));
    string moved = Path.Combine(dir,"preserved");
    Directory.Move(installed.Folder,moved);
    Directory.CreateDirectory(installed.Folder);
    File.Copy(Path.Combine(moved,".afterhours-import"),Path.Combine(installed.Folder,".afterhours-import"));
    File.WriteAllText(Path.Combine(installed.Folder,"save.json"),"external data");
    failed = false;
    try { MobileFiles.Remove(desktop, installed); } catch (InvalidDataException) { failed=true; }
    Require(failed && File.Exists(Path.Combine(installed.Folder,"save.json")), "remove followed a swapped directory");
    Directory.Move(installed.Folder,Path.Combine(dir,"player-data"));
    Directory.Move(moved, installed.Folder);
    MobileFiles.Remove(desktop, installed);
    Require(File.Exists(dropped) && Arcade().Count == 0, "removed card reinstalled from retained ZIP");
    sample.Position = 0;
    Require(MobileFiles.Import(desktop, sample, ["cable"]) != null && Arcade().Count == 1,
        "explicit picker reimport");
    MobileFiles.Remove(desktop,Arcade().Single());
    File.WriteAllBytes(dropped,sameId.ToArray());
    Require(Arcade().Single().ReadScript() == "different", "changed ZIP ignored");
    MobileFiles.Remove(desktop,Arcade().Single());
    string manual = Directory.CreateDirectory(Path.Combine(desktop, "relay")).FullName;
    File.WriteAllText(Path.Combine(manual, "manifest.json"), manifest.Replace("probe","relay"));
    File.WriteAllText(Path.Combine(manual,"play.gd"),"extends Control");
    File.WriteAllText(Path.Combine(manual,".afterhours-import"),Guid.NewGuid().ToString("N"));
    Require(!MobileFiles.CanRemove(desktop, Arcade().Single()), "manual folder with fake marker is removable");
    Console.WriteLine("Windows: drop-in ZIP, rescan, bad cards, duplicate ID, removal, picker reimport, manual folder");
}

void CheckLanguages(List<LanguageInfo> options, LanguagePack chinese, Book original)
{
    var expected = new[] { "zh-CN", "en", "ja" };
    Require(expected.All(code => options.Any(l=>l.Code==code)), "Missing bundled language");

    var play = new Session(original, new());
    play.SkipToBoundary();
    Require(play.Sign("A7") && play.Step(), "signed before switching");
    var saved = play.Snapshot();
    foreach (var info in options.Where(l => expected.Contains(l.Code)))
    {
        var pack = LanguagePack.Load(root, info, chinese);
        CheckText(pack.Ui);
        var carts = Catalog.Scan(root, error=>throw new InvalidDataException(error), language:pack);
        var book = Book.Open(root, pack, carts.Select(c=>c.Id));
        Require(book.Nodes.Keys.SequenceEqual(original.Nodes.Keys), info.Code+" scene order");
        foreach (var (id, source) in original.Nodes)
        {
            var ep = book.Nodes[id];
            Require(source.Paths().Select(p=>p.To).SequenceEqual(ep.Paths().Select(p=>p.To)) &&
                ep.Ending?.Id == source.Ending?.Id && ep.Lines.Length == source.Lines.Length, id);
            for (int i=0; i<ep.Lines.Length; i++)
            {
                Require(source.Lines[i][0]==ep.Lines[i][0] && ep.StageAt(i)==source.StageAt(i), id+" stage");
                Require(ep.Lines[i][1].Split(Session.Token).Length == source.Lines[i][1].Split(Session.Token).Length,
                    id+" name");
            }
        }
        var resumed = new Session(book,new());
        Require(resumed.Restore(saved) && resumed.Hero=="A7" && resumed.At==saved.Current &&
            resumed.Past.SequenceEqual(saved.Past) && resumed.Render(resumed.Line[1]).Contains("A7") &&
            resumed.Undo() && resumed.At==saved.Past[^1], info.Code+" switch and rollback");
        foreach (var cart in carts.Where(c=>pack.Games.ContainsKey(c.Id)))
            Require(cart.Title==pack.Games[cart.Id].Title && cart.Labels["pause"]==pack.Cabinet["pause"] &&
                (cart.Id!="orbit" || cart.Strings["heading"]==pack.Games["orbit"].Strings["heading"]), cart.Id);
        if (info.Code != LanguagePack.Default)
            Require(pack.Ui["new"] != chinese.Ui["new"] && book.Nodes[book.Start].Lines[0][1] !=
                original.Nodes[original.Start].Lines[0][1], info.Code+" untranslated");
        CheckMusic(book,pack.Ui);
        CheckStory(book);
        CheckResults(book,pack.Ui,info.Code == LanguagePack.Default);
    }
    var fixture = Path.Combine(temp, "language-list");
    string Add(string code,string json)
    {
        var folder = Directory.CreateDirectory(LanguagePack.Folder(fixture,code)).FullName;
        File.WriteAllText(Path.Combine(folder,"language.json"),json);
        return folder;
    }
    Add("broken", "{");
    for (int i=1; i<=12; i++) Add("test-"+i, """{"name":"Test"}""");
    var found = LanguagePack.Discover(fixture);
    Require(found.Count == 12 && found.All(p=>p.Code!="broken"),"language folder discovery");
    var src = LanguagePack.Folder(root,LanguagePack.Default);
    var copy = Add("fr", """{"name":"Français"}""");
    void Copy(string file)
    {
        string target = Path.Combine(copy,Path.GetRelativePath(src,file));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file,target,true);
    }
    foreach (string file in Directory.GetFiles(src,"*.json",SearchOption.AllDirectories))
        if (Path.GetFileName(file)!="language.json") Copy(file);
    var extra = LanguagePack.Discover(fixture).Single(p=>p.Code=="fr");
    Require(LanguagePack.Load(fixture,extra,chinese).Info.Name=="Français","new language without code changes");
    void Reject(string file,string before,string after)
    {
        string f = Path.Combine(copy,file);
        string text = File.ReadAllText(f);
        File.WriteAllText(f,text.Replace(before,after));
        try { LanguagePack.Load(fixture,extra,chinese); }
        catch (InvalidDataException) { File.WriteAllText(f,text); return; }
        throw new Exception("Accepted broken translation: " + file);
    }
    Reject("ui.json","{0:00}","{4:00}");
    Reject("cabinet.json","\"pause\"","\"oops\"");
    Reject("story/00_opening.json","{hero}","");
    File.Delete(Path.Combine(copy,"language.json"));
    Require(LanguagePack.Discover(fixture).Count==12,"removed pack on rescan");
    Console.WriteLine($"Languages: {expected.Length} packs, all nodes, names, saves, games and discovery");
}
