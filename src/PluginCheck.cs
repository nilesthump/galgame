using AfterHours.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace AfterHours;

public partial class Main
{
    private record Step(string Key, int Frames);
    private record Replay(string Id, int Score, Step[] Steps);

    // Opt-in headless integration test. The game, input sequence and expected result
    // all live outside the host. Use a fresh, disposable installation with isolated saves.
    private async void CheckPlugin(string source, string sequence)
    {
        try
        {
            var replay = Book.Read<Replay>(sequence);
            void Check(bool ok, string stage)
            {
                if (!ok) throw new InvalidDataException(stage);
                GD.Print($"[plugin-check] {stage}");
            }
            async Task Wait(int count)
            {
                for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            async Task Press(Key k, int frames = 3)
            {
                GetViewport().PushInput(new InputEventKey { Keycode=k, Pressed=true });
                await Wait(1);
                GetViewport().PushInput(new InputEventKey { Keycode=k, Pressed=false });
                await Wait(frames);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            void Click(string key)
            {
                _surface.GetChildren().OfType<Button>().Single(b => b.Text == T(key))
                    .EmitSignal(BaseButton.SignalName.Pressed);
            }
            ArcadeMenu();
            await Wait(2);
            var before = Scan();
            Check(before.All(c => c.Id != replay.Id) && before.Count(c => !c.External) >= 2,
                $"Before installation: {string.Join(", ",before.Select(c => c.Id))}");
            var plus = _surface.GetNode<Button>("ImportCartridge");
            Check(plus.Size == _surface.GetNode<Button>("Play_" + before.First().Id).Size, "Equal import tile");
            // Use the same handler as the native picker after selecting a path.
            string bad = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".zip");
            string manual = Path.Combine(_root, "expansions", Path.GetFileName(bad));
            try
            {
                File.WriteAllText(bad, "invalid cartridge");
                await InstallCartridge(bad);
                void CheckUnavailable()
                {
                    var tile = _surface.GetChildren().OfType<Button>().Single(b => b.Name.ToString().StartsWith("Unavailable_"));
                    tile.EmitSignal(BaseButton.SignalName.Pressed);
                    Check(_page == Page.Arcade && _plugin == null && _cabinet == null &&
                        _surface.GetChildren().OfType<Label>().Any(l => l.Text == T("unavailable")) &&
                        Scan().Select(c => c.Id).SequenceEqual(before.Select(c => c.Id)), "Bad ZIP isolated and clickable");
                }
                CheckUnavailable();
                File.Move(bad, manual);
                Click("reload");
                CheckUnavailable();
            }
            finally { File.Delete(bad); File.Delete(manual); }
            Click("reload");
            await InstallCartridge(source);
            await Wait(2);
            var cart = Scan().Single(c => c.Id == replay.Id && c.Kind == "gdscript");
            string installed = cart.Folder;
            Check(_surface.GetChildren().OfType<Label>().Any(l => l.Text == cart.Title) && _plugin == null,
                $"Rescan discovered {cart.Id}, no script started");
            void Launch() => _surface.GetNode<Button>("Play_" + cart.Id).EmitSignal(BaseButton.SignalName.Pressed);
            Launch();
            Check(_page == Page.Confirm && _plugin == null, "Awaiting confirmation");
            Click("cancel");
            Check(_page == Page.Arcade && _plugin == null, "Cancellation without execution");
            Launch();
            Click("confirm");
            await Wait(3);
            Check(_plugin != null && _plugin.IsInsideTree(), "Live plugin mounted");
            await Press(Key.Escape);
            Check(!_plugin.CanProcess(), "Pause");
            await Press(Key.Escape);
            Check(_plugin.CanProcess(), "Resume");
            var previous = _plugin;
            await Press(Key.R);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Check(_plugin != null && !IsInstanceValid(previous), "Restart");
            foreach (var step in replay.Steps)
            {
                GD.Print($"[plugin-check] Key {step.Key}, wait {step.Frames} physics frames");
                await Press(Enum.Parse<Key>(step.Key), step.Frames);
            }

            var saved = _saves.Read<Profile>("profile");
            Check(_plugin == null && _page == Page.Arcade && saved != null &&
                saved.Best.TryGetValue(cart.Id, out var score) && score == replay.Score,
                $"Returned to arcade and persisted {cart.Id} score {replay.Score}");
            Launch();
            Click("confirm");
            await Wait(3);
            Check(_plugin != null && _cue=="arcade", "Second launch with arcade music");
            await Press(Key.Q);
            Check(_page == Page.Arcade && _plugin == null && _profile.Best[cart.Id] == replay.Score,
                "Quit without overwriting best score");
            // The same installed cartridge must also drive a story scene.
            StartGame();
            var scene = _book.Nodes.Values.First(n => n.Arcade != null &&
                _book.Nodes[n.Arcade.Excellent].Movie != null);
            Check(_run.Restore(new Slot(new Position(scene.Id, scene.Lines.Length-1),new(),DateTime.Now,cart.Id)),
                "Story entry");
            ShowLine(true);
            Advance();
            bool Selected() => _surface.GetChildren().OfType<Label>().Any(l => l.Text == cart.Title);
            for (int i = 0; i < Scan().Count && !Selected(); i++) Click("switchGame");
            Check(Selected() && _plugin == null, "Selected plugin in story");
            Click("run");
            Check(_page == Page.Confirm && _plugin == null, "Story authorization");
            Click("confirm");
            await Wait(3);
            Check(_cue=="arcade","Story cartridge music");
            foreach (var step in replay.Steps) await Press(Enum.Parse<Key>(step.Key), step.Frames);
            string result = scene.Arcade.Result(replay.Score);
            string clip = _book.Nodes[result].Movie;
            Check(_plugin == null && _run.At == new Position(result) && _page == Page.Movie &&
                _profile.Movies.Contains(clip) && _cue==_run.Current.Bgm,
                $"Plugin story score {replay.Score} started {clip} with {_cue}");
            await Press(Key.Escape);
            Check(_page == Page.Game && _run.At == new Position(result) &&
                _saves.Read<Slot>(Saves.Key(0)).Current == _run.At && _cue==_run.Current.Bgm,
                "Movie skip, music and autosave on reaction");
            Undo();
            Check(_cue==scene.Bgm, "Rollback restores scene music");
            Advance();
            Click("skip");
            Check(_page == Page.Game && _run.At == new Position(scene.Arcade.Skip) && _cue==_run.Current.Bgm,
                "Separate skip reaction");
            Load(0);
            Check(_cue==_run.Current.Bgm && _run.At==new Position(scene.Arcade.Skip), "Load with music");
            Home();
            ArcadeMenu();
            RemoveCartridge(cart);
            Click("confirm");
            Check(!Directory.Exists(installed), "Removed only the imported card");
            // Drop the untouched ZIP beside other cards, as in File Explorer.
            string dropped = Path.Combine(_root, "expansions", Guid.NewGuid().ToString("N") + ".zip");
            File.Copy(source, dropped);
            try
            {
                Click("reload");
                var fromDisk = Scan().Single(c => c.Id == replay.Id);
                Check(File.Exists(dropped) && _plugin == null, "Dropped ZIP installed without execution");
                Click("reload");
                Check(!_surface.GetChildren().OfType<Button>().Any(b => b.Name.ToString().StartsWith("Unavailable_")),
                    "Rescan did not duplicate a valid ZIP");
                RemoveCartridge(fromDisk);
                Click("confirm");
                Check(File.Exists(dropped) && !Directory.Exists(fromDisk.Folder), "Retained original ZIP after removal");
            }
            finally { File.Delete(dropped); }
            Click("reload");
            Check(Scan().Select(c => c.Id).SequenceEqual(before.Select(c => c.Id)),
                "Removal restored original catalog");
            GD.Print("AFTERHOURS_PLUGIN_OK");
            StopMusicAndQuit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }
}
