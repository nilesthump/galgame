#nullable enable
using AfterHours.Arcade;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AfterHours.Core;

// Godot reads APK assets and Android document URIs. From here on, the desktop
// loaders can use ordinary paths in app-private storage on both platforms.
public static class MobileFiles
{
    public const int MaxZipBytes = 16 * 1024 * 1024;
    private const int MaxExtractedBytes = 32 * 1024 * 1024;

    // Names only determine priority. The installed base APK is the sole content reference.
    public static bool RemoveInstaller(string downloads, string installedPath)
    {
        static bool Linked(DirectoryInfo dir) =>
            (dir.Parent is { } parent && Linked(parent)) || (dir.Attributes & FileAttributes.ReparsePoint) != 0;
        static bool Official(FileInfo file) => Regex.IsMatch(file.Name,
            @"\AAfterHours-v[0-9]{4}\.(?:0[1-9]|1[0-2])\.[0-9]+-android-arm64(?: ?\([1-9][0-9]*\))?\.apk\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        try
        {
            if (!Path.IsPathFullyQualified(downloads) || !Path.IsPathFullyQualified(installedPath)) return false;
            var folder = new DirectoryInfo(downloads);
            var installed = new FileInfo(installedPath);
            // Android supplies the read-only base path. Ancestors of the app's
            // own package directory may be inaccessible even when the APK is readable.
            if (folder.Parent == null || Linked(folder) || installed.Directory is not { } source ||
                ((source.Attributes | installed.Attributes) & FileAttributes.ReparsePoint) != 0 ||
                !installed.Extension.Equals(".apk", StringComparison.OrdinalIgnoreCase) ||
                !installed.Exists || installed.Length == 0) return false;

            using var apk = installed.OpenRead();
            var left = new byte[64 * 1024];
            var right = new byte[left.Length];
            var candidates = folder.EnumerateFiles("*", SearchOption.TopDirectoryOnly)
                .Where(f => f.Extension.Equals(".apk", StringComparison.OrdinalIgnoreCase) &&
                    !f.FullName.Equals(installed.FullName, StringComparison.OrdinalIgnoreCase) &&
                    (f.Attributes & FileAttributes.ReparsePoint) == 0 && f.Length == apk.Length)
                .OrderByDescending(Official).ThenByDescending(f => f.LastWriteTimeUtc);
            foreach (var candidate in candidates)
            {
                var written = candidate.LastWriteTimeUtc;
                bool Unchanged()
                {
                    candidate.Refresh();
                    return (candidate.Attributes & FileAttributes.ReparsePoint) == 0 &&
                        candidate.Length == installed.Length && candidate.LastWriteTimeUtc == written;
                }
                if (!Unchanged()) return false;
                using (var copy = candidate.OpenRead())
                {
                    apk.Position = 0;
                    int count;
                    while ((count = apk.Read(left)) != 0)
                    {
                        copy.ReadExactly(right, 0, count);
                        if (!left.AsSpan(0, count).SequenceEqual(right.AsSpan(0, count))) break;
                    }
                    if (count != 0 || apk.Position != installed.Length || copy.ReadByte() != -1) continue;
                }
                if (Linked(new DirectoryInfo(downloads)) || !Unchanged()) return false;
                candidate.Delete();
                return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or System.Security.SecurityException) { return false; }
        return false;
    }

    public static string PrepareBase(string userRoot, string digest, Action<Stream> copyPackage)
    {
        static bool IsDigest(string value) => value.Length == 64 && value.All(char.IsAsciiHexDigit);
        if (!IsDigest(digest)) throw new InvalidDataException(nameof(digest));
        string cache = Directory.CreateDirectory(Path.Combine(userRoot, "base")).FullName;
        string target = Path.Combine(cache, digest);
        if (Directory.Exists(target)) return target;

        // Only the completed directory is visible on the next launch. An interrupted
        // install leaves a disposable staging directory, never a half-installed game.
        string stage = Path.Combine(cache, "staging");
        if (Directory.Exists(stage)) Directory.Delete(stage, true);
        Directory.CreateDirectory(stage);
        try
        {
            string content = Path.Combine(stage, "data");
            using (var zip = File.Create(Path.Combine(stage, "base.zip")))
            {
                copyPackage(zip);
                zip.Position = 0;
                if (!SHA256.HashData(zip).SequenceEqual(Convert.FromHexString(digest)))
                    throw new InvalidDataException(nameof(digest));
                zip.Position = 0;
                ZipFile.ExtractToDirectory(zip, content);
            }
            if (!File.Exists(Path.Combine(content, "content", "ui.json")) ||
                !File.Exists(Path.Combine(content, "content", "story", "index.json")))
                throw new InvalidDataException(nameof(content));
            Directory.Move(content, target);
        }
        finally { Directory.Delete(stage, true); }
        foreach (var old in Directory.GetDirectories(cache))
        {
            if (old == target || !IsDigest(Path.GetFileName(old))) continue;
            try { Directory.Delete(old, true); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        return target;
    }

    private const string Marker = ".afterhours-import";
    private const string StagePrefix = ".afterhours-stage-";
    private record Receipt(string Id, string Digest, Dictionary<string,string> Files);
    private static string ReceiptPath(string root, string token) => Path.Combine(root, $".afterhours-{token}.receipt");
    private static string RemovedPath(string root, string digest) => Path.Combine(root, $".afterhours-removed-{digest}");
    internal static bool IsRemoved(string root, string digest) => File.Exists(RemovedPath(root, digest));
    internal static bool IsStaging(string folder)
    {
        string name = Path.GetFileName(folder);
        return name.StartsWith(StagePrefix, StringComparison.Ordinal) &&
            Guid.TryParseExact(name[StagePrefix.Length..], "N", out _);
    }

    internal static string ZipDigest(Stream zip)
    {
        if (zip.Length > MaxZipBytes) throw new InvalidDataException(nameof(MaxZipBytes));
        zip.Position = 0;
        string digest = Convert.ToHexString(SHA256.HashData(zip));
        zip.Position = 0;
        return digest;
    }

    // A ZIP contains one cartridge, at its root, in <folder>/, or in the existing
    // Windows release layout expansions/<folder>/. Never write directly into a live card.
    public static Cartridge? Import(string userExpansions, Stream zip, IEnumerable<string> installedIds)
    {
        string digest = ZipDigest(zip);
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count is < 1 or > 512) throw new InvalidDataException(nameof(archive.Entries));
        var manifests = archive.Entries.Where(e => e.Name == "manifest.json").ToArray();
        if (manifests.Length != 1) throw new InvalidDataException(nameof(manifests));
        var manifestPath = manifests[0].FullName.Split('/');
        if (manifestPath.Length > 3 || (manifestPath.Length == 3 && manifestPath[0] != "expansions"))
            throw new InvalidDataException(nameof(manifestPath));
        var destination = Directory.CreateDirectory(userExpansions);
        if ((destination.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException(nameof(userExpansions));
        string token = Guid.NewGuid().ToString("N");
        string stage = Path.Combine(destination.FullName, StagePrefix + token);
        if (Path.Exists(stage)) throw new IOException(stage);
        Directory.CreateDirectory(stage);
        try
        {
            Extract(archive, stage, manifests[0].FullName[..^"manifest.json".Length]);
            var cart = Catalog.ReadCartridge(stage, external: true);
            string target = Path.Combine(destination.FullName, cart.Id);
            if (installedIds.Contains(cart.Id, StringComparer.OrdinalIgnoreCase) || Path.Exists(target))
                return null;

            // Only installations with a matching receipt outside the ZIP can be
            // removed in-game. Never infer ownership from a folder name.
            using (var marker = new FileStream(Path.Combine(stage, Marker), FileMode.CreateNew))
                marker.Write(System.Text.Encoding.ASCII.GetBytes(token));
            string receipt = ReceiptPath(destination.FullName, token);
            var data = new Receipt(cart.Id, digest, Fingerprints(stage));
            using (var file = new FileStream(receipt, FileMode.CreateNew))
                JsonSerializer.Serialize(file, data);
            try { Directory.Move(stage, target); }
            catch { File.Delete(receipt); throw; }
            cart.Folder = target;
            return cart;
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, true);
        }
    }

    private static void Extract(ZipArchive archive, string stage, string prefix)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var buffer = new byte[64 * 1024];
        long remaining = MaxExtractedBytes;
        foreach (var item in archive.Entries)
        {
            string name = item.FullName;
            bool directory = name.EndsWith('/');
            int type = (item.ExternalAttributes >> 16) & 0xf000;
            if (name.Length > 256 || name.Contains('\\') || name.Contains(':') ||
                (directory ? name[..^1] : name).Split('/').Any(p => p is "" or "." or ".." || p.Any(char.IsControl)) ||
                type is not (0 or 0x8000 or 0x4000) ||
                (item.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0 ||
                !names.Add(name))
                throw new InvalidDataException(nameof(item.FullName));
            if (directory) continue;
            if (!name.StartsWith(prefix, StringComparison.Ordinal) || item.Length > remaining)
                throw new InvalidDataException(nameof(item.Length));
            string filename = Path.Combine(stage, name[prefix.Length..]);
            Directory.CreateDirectory(Path.GetDirectoryName(filename)!);
            using var input = item.Open();
            using var output = new FileStream(filename, FileMode.CreateNew, FileAccess.Write);
            long left = item.Length;
            while (left > 0)
            {
                int count = input.Read(buffer, 0, (int)Math.Min(left, buffer.Length));
                if (count == 0) throw new EndOfStreamException();
                output.Write(buffer, 0, count);
                left -= count;
            }
            if (input.ReadByte() != -1) throw new InvalidDataException(nameof(item.Length));
            remaining -= item.Length;
        }
    }

    // Return only locally enumerated regular files; paths from a receipt must
    // never be used directly for deleting anything.
    private static Dictionary<string,string> Fingerprints(string root)
    {
        var files = new Dictionary<string,string>(StringComparer.Ordinal);
        var pending = new Stack<string>();
        pending.Push(root);
        long remaining = MaxExtractedBytes + 32;
        while (pending.TryPop(out var folder))
        {
            // Extraction creates only parents of files. New empty directories
            // also represent local edits and must not get removed.
            var entries = Directory.GetFileSystemEntries(folder);
            if (entries.Length == 0) throw new InvalidDataException(folder);
            foreach (var path in entries)
            {
                var flags = File.GetAttributes(path);
                if ((flags & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException(path);
                if ((flags & FileAttributes.Directory) != 0) { pending.Push(path); continue; }
                using var file = File.OpenRead(path);
                if (files.Count >= 513 || (remaining -= file.Length) < 0) throw new InvalidDataException(path);
                files.Add(Path.GetRelativePath(root, path), Convert.ToHexString(SHA256.HashData(file)));
            }
        }
        return files;
    }

    private static Receipt? ReadReceipt(string folder, out string receipt)
    {
        receipt = "";
        try
        {
            string root = Path.GetDirectoryName(folder)!;
            var marker = new FileInfo(Path.Combine(folder, Marker));
            if (!marker.Exists || marker.Length != 32 || marker.LinkTarget != null ||
                (File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 ||
                (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) return null;
            string token = File.ReadAllText(marker.FullName);
            if (!Guid.TryParseExact(token, "N", out _)) return null;
            receipt = ReceiptPath(root, token);
            var info = new FileInfo(receipt);
            if (!info.Exists || info.Length > 1024 * 1024 || info.LinkTarget != null) return null;
            var record = JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(receipt));
            return record != null && record.Id == Path.GetFileName(folder) &&
                record.Digest is { Length: 64 } && record.Digest.All(char.IsAsciiHexDigit) &&
                record.Files != null && record.Files.ContainsKey(Marker) ? record : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    internal static string? ImportDigest(string folder) => ReadReceipt(folder, out _)?.Digest;

    public static bool CanRemove(string? userExpansions, Cartridge cart)
    {
        if (userExpansions == null || !cart.External) return false;
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(userExpansions));
        return cart.Folder == Path.Combine(root, cart.Id) &&
            Path.GetDirectoryName(cart.Folder) == root && ImportDigest(cart.Folder) != null;
    }

    private static bool HasSourceZip(string root, string digest)
    {
        foreach (var file in Directory.EnumerateFiles(root))
        {
            if (!file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) continue;
                using var zip = File.OpenRead(file);
                if (zip.Length <= MaxZipBytes && ZipDigest(zip) == digest) return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return false;
    }

    public static void Remove(string userExpansions, Cartridge cart)
    {
        if (!CanRemove(userExpansions, cart) || ReadReceipt(cart.Folder, out var receipt) is not { } data)
            throw new InvalidDataException(nameof(cart.Folder));
        var files = Fingerprints(cart.Folder);
        if (files.Count != data.Files.Count || files.Any(f => data.Files.GetValueOrDefault(f.Key) != f.Value))
            throw new InvalidDataException(nameof(data.Files));
        string removed = RemovedPath(userExpansions, data.Digest);
        if (!File.Exists(removed) && HasSourceZip(userExpansions, data.Digest))
            File.Open(removed, FileMode.CreateNew).Dispose();
        var parents = new HashSet<string>();
        foreach (var name in files.Keys)
        {
            var path = Path.Combine(cart.Folder, name);
            File.Delete(path);
            for (var parent = Path.GetDirectoryName(path)!; parent != cart.Folder; parent = Path.GetDirectoryName(parent)!)
                parents.Add(parent);
        }
        foreach (var parent in parents.OrderByDescending(d => d.Length)) Directory.Delete(parent);
        Directory.Delete(cart.Folder);
        File.Delete(receipt);
    }
}
