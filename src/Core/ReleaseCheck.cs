using System;
using System.Globalization;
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
            using var doc = JsonDocument.Parse(json);
            var release = doc.RootElement;
            if (release.ValueKind != JsonValueKind.Object ||
                !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
                !release.TryGetProperty("prerelease", out var preview) || preview.ValueKind != JsonValueKind.False ||
                !release.TryGetProperty("tag_name", out var name) || name.ValueKind != JsonValueKind.String ||
                !ParseTag(name.GetString(), out var latest) ||
                !release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                return UpdateStatus.Invalid;

            tag = name.GetString();
            string suffix = android ? "android-arm64.apk" : "Setup-x64.exe";
            string file = $"AfterHours-{tag}-{suffix}";
            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object ||
                    !asset.TryGetProperty("name", out var filename) || filename.ValueKind != JsonValueKind.String ||
                    filename.GetString() != file || !asset.TryGetProperty("state", out var state) ||
                    state.ValueKind != JsonValueKind.String || state.GetString() != "uploaded" ||
                    !asset.TryGetProperty("size", out var size) || size.ValueKind != JsonValueKind.Number ||
                    !size.TryGetInt64(out var bytes) || bytes <= 0) continue;
                if (latest > local) return UpdateStatus.NewVersion;
                if (latest < local) return UpdateStatus.Current;

                // The APK and Windows packages can be replaced independently at the same tag.
                if (!asset.TryGetProperty("label", out var label) || label.ValueKind == JsonValueKind.Null)
                    return UpdateStatus.Current;
                if (label.ValueKind != JsonValueKind.String) return UpdateStatus.Invalid;
                var text = label.GetString();
                if (text == "") return UpdateStatus.Current;
                var prefix = file + " · build ";
                if (!text.StartsWith(prefix, StringComparison.Ordinal) ||
                    !int.TryParse(text.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out build) ||
                    build <= 0 || text != prefix + build.ToString(CultureInfo.InvariantCulture))
                    return UpdateStatus.Invalid;
                return build > localBuild ? UpdateStatus.NewBuild : UpdateStatus.Current;
            }
            return UpdateStatus.Unavailable;
        }
        catch (JsonException) { return UpdateStatus.Invalid; }
        catch (InvalidOperationException) { return UpdateStatus.Invalid; } // Malformed Unicode escape.
    }
}
