using System;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AfterHours.Core;

public enum UpdateStatus { Invalid, Unavailable, Current, NewVersion, NewBuild }

public static class ReleaseCheck
{
    private static bool ParseTag(string tag, out Version version)
    {
        version = null;
        return tag != null && Regex.IsMatch(tag, @"\Av[1-9][0-9]{3}\.(0[1-9]|1[0-2])\.(0|[1-9][0-9]{0,4})\z")
            && Version.TryParse(tag.AsSpan(1), out version) && version.Build <= 65535;
    }

    public static UpdateStatus Evaluate(byte[] json, string localTag, int localBuild, bool android,
        out string tag, out int build)
    {
        tag = null;
        build = 0;
        if (json == null || !ParseTag(localTag, out var local) || localBuild < 0)
            return UpdateStatus.Invalid;
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var manifest = doc.RootElement;
            if (manifest.ValueKind != JsonValueKind.Object ||
                !manifest.TryGetProperty("version", out var name) || name.ValueKind != JsonValueKind.String ||
                !ParseTag(name.GetString(), out var latest) ||
                !manifest.TryGetProperty("builds", out var builds) || builds.ValueKind != JsonValueKind.Object ||
                builds.GetPropertyCount() == 0)
                return UpdateStatus.Invalid;

            foreach (var entry in builds.EnumerateObject())
            {
                if (entry.Value.ValueKind != JsonValueKind.Number ||
                    !entry.Value.TryGetInt32(out int number) || number <= 0)
                    return UpdateStatus.Invalid;
            }
            if (!builds.TryGetProperty(android ? "android" : "windows", out var platform))
                return UpdateStatus.Unavailable;

            tag = name.GetString();
            build = platform.GetInt32();
            if (latest > local) return UpdateStatus.NewVersion;
            return latest == local && build > localBuild ? UpdateStatus.NewBuild : UpdateStatus.Current;
        }
        catch (JsonException) { return UpdateStatus.Invalid; }
        catch (InvalidOperationException) { return UpdateStatus.Invalid; } // Malformed Unicode escape.
    }
}
