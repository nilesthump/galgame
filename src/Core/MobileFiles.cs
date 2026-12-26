#nullable enable
using AfterHours.Arcade;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace AfterHours.Core;

// Godot reads APK assets and Android document URIs. From here on, the desktop
// loaders can use ordinary paths in app-private storage on both platforms.
public static class MobileFiles
{
    public const int MaxZipBytes = 16 * 1024 * 1024;
    private const int MaxExtractedBytes = 32 * 1024 * 1024;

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

    // A ZIP contains one cartridge, at its root, in <folder>/, or in the existing
    // Windows release layout expansions/<folder>/. Never extract into a live scan root.
    public static Cartridge? Import(string userExpansions, Stream zip, IEnumerable<string> installedIds)
    {
        if (zip.Length > MaxZipBytes) throw new InvalidDataException(nameof(MaxZipBytes));
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count is < 1 or > 512) throw new InvalidDataException(nameof(archive.Entries));
        var manifests = archive.Entries.Where(e => e.Name == "manifest.json").ToArray();
        if (manifests.Length != 1) throw new InvalidDataException(nameof(manifests));
        var manifestPath = manifests[0].FullName.Split('/');
        if (manifestPath.Length > 3 || (manifestPath.Length == 3 && manifestPath[0] != "expansions"))
            throw new InvalidDataException(nameof(manifestPath));
        var parent = Directory.CreateDirectory(userExpansions).Parent!.FullName;
        string stage = Path.Combine(parent, "import-staging");
        if (Directory.Exists(stage)) Directory.Delete(stage, true);
        Directory.CreateDirectory(stage);
        try
        {
            Extract(archive, stage, manifests[0].FullName[..^"manifest.json".Length]);
            var cart = Catalog.ReadCartridge(stage, external: true);
            string target = Path.Combine(userExpansions, cart.Id);
            if (installedIds.Contains(cart.Id, StringComparer.OrdinalIgnoreCase) || Directory.Exists(target))
                return null;
            Directory.Move(stage, target);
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

    public static bool CanRemove(string? userExpansions, Cartridge cart) =>
        userExpansions != null && cart.External && cart.Folder == Path.Combine(userExpansions, cart.Id)
        && Path.GetDirectoryName(cart.Folder) == userExpansions;

    public static void Remove(string userExpansions, Cartridge cart)
    {
        if (!CanRemove(userExpansions, cart)) throw new InvalidDataException(nameof(cart.Folder));
        Directory.Delete(cart.Folder, recursive: true);
    }
}
