using AfterHours.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace AfterHours;

public partial class Main
{
    private const string AllFiles = "android.permission.MANAGE_EXTERNAL_STORAGE";
    private const string LegacyFiles = "android.permission.WRITE_EXTERNAL_STORAGE";
    private string _pendingStorage;
    private bool _cleaningInstaller;

    private void Startup()
    {
        Home();
        if (_smoke || !OS.HasFeature("android")) return;
        var version = ProjectSettings.GetSetting("application/config/version").AsString();
        int build = ProjectSettings.GetSetting("application/config/build_number", 0).AsInt32();
        string installed = $"{version}/{build}";
        GetTree().OnRequestPermissionsResult += PermissionResult;
        if (_profile.InstallerPrompt == installed) return;

        // Record the attempt before leaving the app. A refusal or process
        // restart in system settings must not cause a permission prompt loop.
        _profile.InstallerPrompt = installed;
        Persist();
        Callable.From(RequestCleanup).CallDeferred();
    }

    private static bool CanClean(string permission) => permission == AllFiles
        ? JavaClassWrapper.Wrap("android.os.Environment").Call("isExternalStorageManager").AsBool()
        : OS.GetGrantedPermissions().Contains(LegacyFiles);

    private void RequestCleanup()
    {
        if (_cleaningInstaller || !OS.HasFeature("android")) return;
        try
        {
            string permission = JavaClassWrapper.Wrap("android.os.Environment")
                .HasJavaMethod("isExternalStorageManager") ? AllFiles : LegacyFiles;
            if (CanClean(permission)) { CleanDownload(); return; }

            // Godot opens the app-specific system settings on Android 11+.
            // Android 7–10 uses the runtime storage permission dialog.
            _pendingStorage = permission;
            if (OS.RequestPermission(permission)) ResumeCleanup();
        }
        catch (Exception ex)
        {
            _pendingStorage = null;
            GD.PushWarning(nameof(RequestCleanup) + " " + ex.GetType().Name);
        }
    }

    private void PermissionResult(string permission, bool granted)
    {
        if (permission == _pendingStorage) Callable.From(ResumeCleanup).CallDeferred();
    }

    private void ResumeCleanup()
    {
        string permission = _pendingStorage;
        if (permission == null) return;
        _pendingStorage = null;
        if (CanClean(permission)) CleanDownload();
    }

    private async void CleanDownload()
    {
        if (_cleaningInstaller) return;
        _cleaningInstaller = true;
        bool removed = false;
        try
        {
            var context = Engine.GetSingleton("AndroidRuntime").Call("getApplicationContext").AsGodotObject();
            string path = context.Call("getPackageCodePath").AsString();
            string folder = OS.GetSystemDir(OS.SystemDir.Downloads, true);
            removed = await Task.Run(() => MobileFiles.RemoveInstaller(folder,path));
            GD.Print(removed ? "AFTERHOURS_APK_REMOVED" : "AFTERHOURS_APK_KEPT");
        }
        catch (Exception ex) { GD.PushWarning(nameof(CleanDownload) + " " + ex.GetType().Name); }
        finally { _cleaningInstaller = false; }
        if (IsInstanceValid(this) && IsInsideTree() && _page is Page.Home or Page.Settings)
        {
            if (removed) Message(T("apkRemoved"));
            else if (_page == Page.Settings) Message(T("apkKept"));
        }
    }
}
