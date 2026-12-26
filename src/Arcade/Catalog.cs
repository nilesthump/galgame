#nullable enable
using AfterHours.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AfterHours.Arcade;

public sealed record Cartridge
{
    public int Format { get; init; }
    public string Id { get; init; } = "";
    public string Kind { get; init; } = "";
    public string FreePlay { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string[] Instructions { get; init; } = [];
    public string[] Board { get; init; } = [];
    public string[] Turns { get; init; } = [];
    public string[] Waves { get; init; } = [];
    public int Goal { get; init; }
    public int Lives { get; init; }
    public int IntervalMs { get; init; }
    public string Entry { get; init; } = "";
    public Dictionary<string,string> Strings { get; init; } = new();

    [JsonIgnore] public string Folder { get; internal set; } = "";
    [JsonIgnore] public bool External { get; internal set; }
    [JsonIgnore] internal Dictionary<string,string> Labels { get; set; } = new();

    internal Cartridge Localize(LanguagePack? language)
    {
        // Third-party cartridges retain their own text, even on a localized cabinet.
        if (language == null || !language.Games.TryGetValue(Id, out var text) ||
            (External && !((Id == "relay" && Kind == "cable" && FreePlay == "tide") ||
                (Id == "orbit" && Kind == "gdscript" && text.Strings != null &&
                    Strings.Keys.ToHashSet().SetEquals(text.Strings.Keys)))))
            return this;
        return this with { Title = text.Title, Description = text.Description,
            Instructions = text.Instructions, Strings = text.Strings ?? Strings };
    }

    // Inspect the entry, never load code while listing cartridges. Recheck on each launch.
    internal string CheckedEntryPath()
    {
        if (Kind != "gdscript" || !External || !Path.IsPathFullyQualified(Folder) ||
            string.IsNullOrEmpty(Entry) || !Regex.IsMatch(Entry, @"\A[A-Za-z0-9_-]{1,64}\.gd\z"))
            throw new InvalidDataException(nameof(Entry));

        var path = Path.Combine(Folder, Entry);
        foreach (var item in new[] { Path.GetDirectoryName(Folder)!, Folder,
                                    Path.Combine(Folder, "manifest.json"), path })
            if ((File.GetAttributes(item) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException(item);
        if (new FileInfo(path).Length is < 1 or > 1024 * 1024)
            throw new InvalidDataException(path);
        return path;
    }

    public string ReadScript()
    {
        var path = CheckedEntryPath();
        using var reader = new StreamReader(path, new UTF8Encoding(true, true), detectEncodingFromByteOrderMarks: false);
        return reader.ReadToEnd();
    }

    public string PluginInfoJson(int freeSeed = 0) => JsonSerializer.Serialize(new
    {
        format = Format, id = Id, kind = Kind, free_seed = freeSeed, title = Title, description = Description,
        instructions = Instructions, entry = Entry, strings = Strings,
        folder = Folder.Replace(Path.DirectorySeparatorChar, '/')
    });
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
        ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException
            or NotSupportedException or ArgumentException or OverflowException;

    internal static Cartridge ReadCartridge(string folder, bool external)
    {
        string manifest = Path.Combine(folder, "manifest.json");
        if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0 ||
            (File.GetAttributes(manifest) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException(nameof(manifest));
        var c = Read<Cartridge>(manifest);
        c.External = external;
        c.Folder = Path.GetFullPath(folder);
        if (c.Format != 1 || string.IsNullOrEmpty(c.Id) ||
            !Regex.IsMatch(c.Id, @"\A[a-z][a-z0-9_-]{0,31}\z") ||
            !((c.FreePlay, c.Kind) is ("", _) or ("tide" or "cable", "cable") or ("dash", "dash")) ||
            string.IsNullOrWhiteSpace(c.Title) || c.Title.Length > 12 ||
            string.IsNullOrWhiteSpace(c.Description) || c.Description.Length > 32 ||
            c.Instructions == null || c.Instructions.Length is < 1 or > 5 ||
            c.Instructions.Any(s => string.IsNullOrWhiteSpace(s) || s.Length > 18))
            throw new InvalidDataException(nameof(Cartridge));
        if (c.Kind == "gdscript")
        {
            if (c.Strings == null || c.Strings.Any(kv => string.IsNullOrWhiteSpace(kv.Key) || kv.Value == null))
                throw new InvalidDataException(nameof(Cartridge.Strings));
            c.CheckedEntryPath();
        }
        else if (c.Entry != "" || c.Strings == null || c.Strings.Count != 0 ||
                 !(c.Kind switch { "cable" => Cable.Valid(c), "dash" => Dash.Valid(c), _ => false }))
            throw new InvalidDataException(nameof(Cartridge));
        return c;
    }

    public static List<Cartridge> Scan(string gameRoot, Action<string> onWarning, string? userExpansions = null,
        Action<string>? onUnavailable = null, bool importZips = false, LanguagePack? language = null)
    {
        var carts = new List<Cartridge>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        gameRoot = Path.GetFullPath(gameRoot);
        var builtins = Path.Combine(gameRoot, "content", "arcade");
        var uiPath = Path.Combine(LanguagePack.Folder(gameRoot, LanguagePack.Default), "cabinet.json");
        Dictionary<string,string> labels;
        try
        {
            labels = language?.Cabinet ?? Read<Dictionary<string,string>>(uiPath);
            foreach (var k in new[] { "name", "exit", "pause", "resume", "retry", "start", "continue",
                "won", "lost", "paused", "ready", "help", "moves", "signal", "lives", "caught", "score",
                "enterHint", "keys", "external", "builtin", "in", "out", "newBoard", "sameBoard",
                "toStages", "againFresh", "nextStage", "stageKeys", "lit", "par", "allCleared", "freeStage",
                "tide1", "tide2", "tide3", "tide4", "tide5", "cableRule", "flightRule", "tideRule" })
                if (!labels.TryGetValue(k, out var v) || string.IsNullOrWhiteSpace(v))
                    throw new InvalidDataException(k);
        }
        catch (Exception ex) when (Invalid(ex))
        {
            onWarning?.Invoke(uiPath + " · " + ex.Message);
            return carts;
        }

        void Reject(string source, Exception error)
        {
            onWarning?.Invoke(source + " · " + error.Message);
            onUnavailable?.Invoke(source);
        }

        void Add(Cartridge cart)
        {
            if (!seen.Add(cart.Id)) throw new InvalidDataException(nameof(Cartridge.Id));
            cart.Labels = labels;
            carts.Add(cart.Localize(language));
        }

        var bundled = Path.Combine(gameRoot, "expansions");
        foreach (var dir in new[] { builtins, bundled, userExpansions })
        {
            if (!Directory.Exists(dir)) continue;
            string[] folders;
            try { folders = Directory.GetDirectories(dir); }
            catch (Exception ex) when (Invalid(ex)) { onWarning?.Invoke(ex.Message); continue; }
            Array.Sort(folders, StringComparer.Ordinal);
            var imported = new HashSet<string>(StringComparer.Ordinal);
            foreach (var folder in folders)
            {
                if (MobileFiles.IsStaging(folder)) continue;
                try
                {
                    if (importZips && dir == bundled && MobileFiles.ImportDigest(folder) is string digest) imported.Add(digest);
                    Add(ReadCartridge(folder, dir != builtins));
                }
                catch (Exception ex) when (Invalid(ex)) { Reject(folder, ex); }
            }

            // Only the desktop arcade opts into installing drop-in ZIPs. Story queries,
            // ordinary tests and package checks remain read-only.
            if (!importZips || dir != bundled) continue;
            string[] files;
            try { files = Directory.GetFiles(dir); }
            catch (Exception ex) when (Invalid(ex)) { onWarning?.Invoke(ex.Message); continue; }
            foreach (var file in files.Order(StringComparer.Ordinal))
            {
                if (!file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                        throw new InvalidDataException(nameof(file));
                    using var stream = File.OpenRead(file);
                    string digest = MobileFiles.ZipDigest(stream);
                    if (imported.Contains(digest) || MobileFiles.IsRemoved(dir, digest)) continue;
                    var cart = MobileFiles.Import(dir, stream, seen);
                    if (cart == null) throw new InvalidDataException(nameof(Cartridge.Id));
                    Add(cart);
                    imported.Add(digest);
                }
                catch (Exception ex) when (Invalid(ex)) { Reject(file, ex); }
            }
        }
        return carts;
    }
}
