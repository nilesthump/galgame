using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace AfterHours.Core;

public record Position(string Node, int Line = 0);
public record Slot(Position Current, List<Position> Past, DateTime Saved, string Hero = null);
public sealed class Profile
{
    public HashSet<string> Endings { get; set; } = new();
    public HashSet<string> Movies { get; set; } = new();
    public Dictionary<string, int> Best { get; set; } = new();
    public Dictionary<string, int> StageBest { get; set; } = new();
    // v2026.12.2 wrote this field. Accept it without storing it in new profiles.
    [System.Text.Json.Serialization.JsonIgnore]
    public string InstallerPrompt { get; set; }
    public const int StageCount = 6;

    public int StageScore(string id, int stage) =>
        StageBest.GetValueOrDefault($"{id}:{stage}") is >= 60 and <= 100 and var score ? score : 0;

    public int Cleared(string id)
    {
        int count = 0;
        while (count < StageCount && StageScore(id, count+1) > 0) count++;
        return count;
    }

    public bool RecordStage(string id, int stage, int score)
    {
        if (stage < 1 || stage > StageCount || stage > Cleared(id)+1 ||
            score is < 60 or > 100 || score <= StageScore(id,stage)) return false;
        StageBest[$"{id}:{stage}"] = score;
        return true;
    }

    public string Language { get; set; } = LanguagePack.Default;
    public int Music { get; set; } = 5;
    public int Speed { get; set; } = 2;
    private int _playbackRate = 1;
    public int PlaybackRate
    {
        get => _playbackRate;
        set => _playbackRate = value is 1 or 2 or 4 or 8 or 16 ? value : 1;
    }
    public void CyclePlaybackRate() => PlaybackRate = PlaybackRate == 16 ? 1 : PlaybackRate * 2;
    public bool Fullscreen { get; set; }
}

public sealed class Session(Book book, Profile profile)
{
    public const string Token = "{hero}";
    public const int NameLimit = 12;
    public string Hero { get; private set; }
    public bool AwaitingName => Last && Current.Signature && Hero == null;

    // Keep names already signed in previous versions, including their original spelling.
    private static bool ValidSavedName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.EnumerateRunes().Count() <= NameLimit &&
        !name.Any(char.IsControl) && name != Token;

    public static bool ValidName(string name) =>
        ValidSavedName(name) && new BadgeText().Edit(name, NameLimit).Text == name;

    public bool Sign(string name)
    {
        if (Hero != null || !ValidName(name)) return false;
        Hero = name;
        return true;
    }

    public string Render(string text) => text.Replace(Token,Hero ?? "",StringComparison.Ordinal);
    public Position At { get; private set; } = new(book.Start);
    public Episode Current => book.Nodes[At.Node];
    public string[] Line => Current.Lines[At.Line];
    public bool Last => At.Line == Current.Lines.Length - 1;
    private readonly List<Position> _past = new();
    public IReadOnlyList<Position> Past => _past;
    public IEnumerable<Option> Available => (Current.Choices ?? []).Where(p =>
        p.Requires == null || p.Requires.All(profile.Endings.Contains));

    private void Move(Position dest)
    {
        if (_past.Count >= 512) _past.RemoveAt(0);
        _past.Add(At);
        At = dest;
    }

    public bool Step()
    {
        if (AwaitingName) return false;
        if (!Last) Move(At with { Line = At.Line + 1 });
        else if (Current.Next != null) Move(new(Current.Next));
        else return false;
        return true;
    }

    // One reversible jump. The normal exit still owns choices, signatures and game results.
    public void SkipToBoundary()
    {
        if (!Last && !Current.ShowingCg(At.Line))
            Move(At with { Line = Current.Lines.Length - 1 });
    }

    public void Choose(Option p)
    {
        if (!Last || !Available.Contains(p)) throw new InvalidOperationException();
        Move(new(p.To));
    }

    public void Settle(int? score)
    {
        var game = Current.Arcade;
        if (!Last || game == null) throw new InvalidOperationException();
        Move(new(game.Result(score)));
    }

    public void Unlock()
    {
        if (!Last || Current.Ending == null) throw new InvalidOperationException();
        profile.Endings.Add(Current.Ending.Id);
    }

    public bool Undo()
    {
        if (_past.Count == 0) return false;
        At = _past[^1];
        _past.RemoveAt(_past.Count - 1);
        return true;
    }

    public Slot Snapshot() => new(At, new(_past), DateTime.Now, Hero);
    public bool Restore(Slot data)
    {
        bool Ok(Position p) => p?.Node != null && book.Nodes.TryGetValue(p.Node, out var e)
            && p.Line >= 0 && p.Line < e.Lines.Length;
        if (data?.Past == null || !Ok(data.Current)) return false;
        Hero = ValidSavedName(data.Hero) ? data.Hero.Trim() : null;
        _past.Clear();
        _past.AddRange(data.Past.Where(Ok).TakeLast(512));
        At = data.Current;
        return true;
    }
}

public sealed class Saves(string folder)
{
    public static string Key(int index) => "slot-" + index;
    public bool Exists(string name) => File.Exists(Path.Combine(folder, name + ".json"));
    public T Read<T>(string name) where T : class
    {
        foreach (string suffix in new[]{".json", ".json.bak"})
        {
            try { return Book.Read<T>(Path.Combine(folder, name + suffix)); }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidDataException) {}
        }
        return null;
    }

    public bool Write<T>(string name, T data)
    {
        string path = Path.Combine(folder, name + ".json");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(data, Book.Format));
            if (File.Exists(path)) File.Replace(path + ".tmp", path, path + ".bak");
            else File.Move(path + ".tmp", path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
