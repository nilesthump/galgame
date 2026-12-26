using AfterHours.Core;
using Godot;

namespace AfterHours;

public partial class Main
{
    private void UpdateRow()
    {
        var version = ProjectSettings.GetSetting("application/config/version").AsString();
        int build = ProjectSettings.GetSetting("application/config/build_number", 0).AsInt32();
        Text(build > 0 ? F("updateBuild", version, build) : F("updateVersion", version),
            240,530,805,46,26,Ivory);
        var status = Text(T("updateHint"),240,576,805,45,22,Dim);
        var page = _surface;
        Button button = null;
        button = Btn(T("updateCheck"),1050,542,289,72,Check);
        button.Name = "CheckUpdates";

        void Check()
        {
            if (button.Disabled) return;
            button.Disabled = true;
            button.Text = T("updateChecking");
            status.Text = "";
            // The request belongs to this settings screen. Leaving it cancels the request.
            var request = new HttpRequest { Timeout = 10, BodySizeLimit = 256 * 1024, MaxRedirects = 0 };
            page.AddChild(request);
            request.RequestCompleted += (result, code, _, body) =>
            {
                if (_surface != page || page.IsQueuedForDeletion() || request.IsQueuedForDeletion()) return;
                if (code is 403 or 429) { Finish(T("updateBusy")); return; }
                if (result != (long)HttpRequest.Result.Success || code != 200)
                {
                    Finish(T("updateFailed"));
                    return;
                }
                var resultType = ReleaseCheck.Evaluate(body, version, build, IsMobileLayout,
                    out var latest, out int revision);
                if (resultType is UpdateStatus.NewVersion or UpdateStatus.NewBuild)
                {
                    var question = resultType == UpdateStatus.NewVersion
                        ? F("updateFound", latest) : F("updateRebuilt", latest, revision);
                    Confirm(question, () =>
                    {
                        Settings();
                        if (OS.ShellOpen("https://github.com/nilesthump/galgame/releases/tag/" + latest) != Error.Ok)
                            Message(T("updateOpenFailed"));
                    }, Settings, T("updateOpen"), T("updateLater"));
                    return;
                }
                Finish(resultType switch
                {
                    UpdateStatus.Current => T("updateCurrent"),
                    UpdateStatus.Unavailable => T("updateUnavailable"),
                    _ => T("updateInvalid")
                }, resultType == UpdateStatus.Current);
            };
            var error = request.Request("https://api.github.com/repos/nilesthump/galgame/releases/latest",
                new[] { "Accept: application/vnd.github+json", "User-Agent: AfterHours" });
            if (error != Error.Ok) Finish(T("updateFailed"));

            void Finish(string message, bool current = false)
            {
                request.QueueFree();
                button.Disabled = false;
                button.Text = T("updateCheck");
                status.Text = message;
                status.AddThemeColorOverride("font_color", current ? Mint : Gold);
            }
        }
    }
}
