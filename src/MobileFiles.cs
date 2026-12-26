using AfterHours.Arcade;
using AfterHours.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GameFile = Godot.FileAccess;

namespace AfterHours;

public partial class Main
{
    private string _mobileExpansions;
    private bool _importing;

    private void InitializeMobileContent()
    {
        _mobileExpansions = ProjectSettings.GlobalizePath("user://expansions");
        var digest = GameFile.GetFileAsString("res://bootstrap/base.sha256").Trim().Split(' ')[0];
        _root = MobileFiles.PrepareBase(ProjectSettings.GlobalizePath("user://"), digest,
            target => CopyDocument("res://bootstrap/base.zip", target, long.MaxValue));
    }

    // SAF returns content:// URIs. Use Godot to stream them, never System.IO
    // or a guessed public directory. No permission is retained after import.
    private static void CopyDocument(string path, Stream target, long budget)
    {
        using var input = GameFile.Open(path, GameFile.ModeFlags.Read)
            ?? throw new IOException(GameFile.GetOpenError().ToString());
        while (true)
        {
            byte[] block = input.GetBuffer(256 * 1024);
            if (block.Length == 0)
            {
                if (input.GetError() is not (Error.Ok or Error.FileEof))
                    throw new IOException(input.GetError().ToString());
                return;
            }
            if (block.Length > budget) throw new InvalidDataException(nameof(budget));
            target.Write(block);
            budget -= block.Length;
        }
    }

    private void ImportCartridge()
    {
        if (_importing) return;
        var picker = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Title = T("importPicker"),
            Filters = ["*.zip;" + T("importPicker") + ";application/zip,application/x-zip-compressed"]
        };
        _surface.AddChild(picker);
        picker.Canceled += picker.QueueFree;
        picker.FileSelected += path => { picker.QueueFree(); InstallCartridge(path); };
        picker.PopupFileDialog();
    }

    private async void InstallCartridge(string uri)
    {
        if (_importing || _page != Page.Arcade) return;
        _importing = true;
        try
        {
            _mobileExpansions ??= ProjectSettings.GlobalizePath("user://expansions");
            var installed = Scan().Select(c => c.Id).ToArray();
            Message(T("importReading"));
            var cart = await Task.Run(() => {
                using var archive = new MemoryStream();
                CopyDocument(uri, archive, MobileFiles.MaxZipBytes);
                archive.Position = 0;
                return MobileFiles.Import(_mobileExpansions, archive, installed);
            });
            if (!IsInstanceValid(this) || !IsInsideTree() || _page != Page.Arcade) return;
            if (cart == null) { Message(T("importDuplicate")); return; }
            ArcadeMenu(Scan().FindIndex(c => c.Id == cart.Id) / MobileGamesPerPage);
            Message(F("importDone", cart.Title));
        }
        catch (Exception ex)
        {
            GD.PushWarning(ex.Message);
            if (IsInstanceValid(this) && IsInsideTree() && _page == Page.Arcade) Message(T("importError"));
        }
        finally { _importing = false; }
    }

    private bool CanRemoveCartridge(Cartridge cart) => MobileFiles.CanRemove(_mobileExpansions, cart);

    private void RemoveCartridge(Cartridge cart)
    {
        if (_importing || !CanRemoveCartridge(cart)) return;
        Confirm(F("importRemoveConfirm", cart.Title), () => {
            bool removed = false;
            try { MobileFiles.Remove(_mobileExpansions, cart); removed = true; }
            catch (Exception ex) { GD.PushWarning(ex.Message); }
            ArcadeMenu(_bank);
            Message(removed ? T("importRemoved") : T("importRemoveFailed"));
        }, () => ArcadeMenu(_bank));
    }
}
