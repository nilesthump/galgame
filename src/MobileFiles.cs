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
        picker.FileSelected += async path => { picker.QueueFree(); await InstallCartridge(path); };
        picker.PopupFileDialog();
    }

    private string ImportRoot => _mobileExpansions ?? Path.Combine(_root, "expansions");

    private async Task InstallCartridge(string uri)
    {
        if (_importing || _page != Page.Arcade) return;
        if (!IsMobileLayout) uri = Path.GetFullPath(uri);
        _importing = true;
        try
        {
            string target = ImportRoot;
            var installed = Scan().Select(c => c.Id).ToArray();
            bool desktop = !IsMobileLayout;
            Message(T("importReading"));
            var cart = await Task.Run(() => {
                if (desktop)
                {
                    using var file = File.OpenRead(uri);
                    return MobileFiles.Import(target, file, installed);
                }
                using var archive = new MemoryStream();
                CopyDocument(uri, archive, MobileFiles.MaxZipBytes);
                archive.Position = 0;
                return MobileFiles.Import(target, archive, installed);
            });
            _importing = false;
            if (!IsInstanceValid(this) || !IsInsideTree() || _page != Page.Arcade) return;
            _rejectedImports.Remove(uri);
            if (cart == null) { Message(T("importDuplicate")); return; }
            ArcadeMenu(Scan().FindIndex(c => c.Id == cart.Id) / GamesPerPage);
            Message(F("importDone", cart.Localize(_language).Title));
        }
        catch (Exception ex)
        {
            _importing = false;
            GD.PushWarning(ex.Message);
            if (!IsInstanceValid(this) || !IsInsideTree() || _page != Page.Arcade) return;
            if (!IsMobileLayout)
            {
                _rejectedImports.Add(uri);
                ShowArcade(_bank, uri);
            }
            Message(T("importError"));
        }
    }

    private bool CanRemoveCartridge(Cartridge cart) => MobileFiles.CanRemove(ImportRoot, cart);

    private void RemoveCartridge(Cartridge cart)
    {
        if (_importing || !CanRemoveCartridge(cart)) return;
        Confirm(F("importRemoveConfirm", cart.Title), () => {
            bool removed = false;
            try { MobileFiles.Remove(ImportRoot, cart); removed = true; }
            catch (Exception ex) { GD.PushWarning(ex.Message); }
            ArcadeMenu(_bank);
            Message(removed ? T("importRemoved") : T("importRemoveFailed"));
        }, () => ArcadeMenu(_bank));
    }
}
