using AfterHours.Arcade;
using Godot;
using System;
using System.IO;
using System.Linq;

namespace AfterHours;

public partial class Main
{
    private Control _plugin;
    private Button _pauseMask, _pauseButton;
    private Action _restartPlugin, _exitPlugin;

    // Only called after the trust prompt. Never import the directory as project resources.
    private void OpenPlugin(Cartridge cart, bool fromStory)
    {
        try
        {
            var script = new GDScript { SourceCode = cart.ReadScript() };
            var status = script.Reload();
            if (status != Error.Ok || !script.CanInstantiate() ||
                script.GetInstanceBaseType() != "Control" ||
                !script.GetScriptMethodList().Any(m => Signature(m, "start", Variant.Type.Dictionary)) ||
                !script.GetScriptSignalList().Any(m => Signature(m, "finished", Variant.Type.Int)))
                throw new InvalidDataException($"{cart.Entry}: {status}, expected Control.start(Dictionary), finished(int)");
            LaunchPlugin(cart, fromStory, script, fromStory ? 0 : _smoke ? 1 : Random.Shared.Next(1,int.MaxValue));
        }
        catch (Exception ex) { PluginError(cart, fromStory, ex); }
    }

    private static bool Signature(Godot.Collections.Dictionary member, string name, Variant.Type type)
    {
        if (member["name"].AsString() != name) return false;
        var args = member["args"].AsGodotArray();
        return args.Count == 1 && (Variant.Type)args[0].AsGodotDictionary()["type"].AsInt32() == type;
    }

    private void LaunchPlugin(Cartridge cart, bool fromStory, GDScript script, int seed)
    {
        var game = script.New().AsGodotObject() as Control ?? throw new InvalidDataException(cart.Entry);
        Screen(Page.Plugin);
        _plugin = game;
        void Finish(long score)
        {
            // Discard late or duplicate signals, including from a previous attempt.
            if (_plugin != game) return;
            ClearPlugin();
            ArcadeResult(cart, fromStory, (int)Math.Clamp(score, 0, 100));
        }

        _exitPlugin = () => Finish(0);
        _restartPlugin = () => {
            ClearPlugin();
            try { LaunchPlugin(cart, fromStory, script, seed); }
            catch (Exception ex) { PluginError(cart, fromStory, ex); }
        };

        Box(0, 0, Width, Height, Navy);
        game.Size = new(Width, Height);
        _surface.AddChild(game);
        if (game.Connect("finished", Callable.From<long>(Finish)) != Error.Ok)
            throw new InvalidDataException("finished");
        Box(0, 0, Width, 78, Panel);
        Box(0, 77, Width, 1, Edge);
        Box(50, 23, 6, 32, Mint);
        Text(cart.Title, 76, 10, 450, 58, 30, Ivory, bold:true);
        Text(T("plugin"), 536, 10, 380, 58, 20, Mint);
        _pauseButton = Btn(T("pluginPause"), 978, 12, 184, 54, TogglePluginPause, size:20);
        Btn(T("pluginAgain"), 1174, 12, 184, 54, _restartPlugin, size:20);
        Btn(T("pluginExit"), 1370, 12, 184, 54, _exitPlugin, size:20);
        _pauseMask = Btn(T("pluginPaused"), 0, 78, Width, Height-78, TogglePluginPause, size:36);
        _pauseMask.Hide();
        Cue("arcade");
        game.Call("start", Json.ParseString(cart.PluginInfoJson(seed)));
        GD.Print("AFTERHOURS_PLUGIN_STARTED ", cart.Id);
    }

    private void PluginError(Cartridge cart, bool fromStory, Exception ex)
    {
        GD.PushWarning($"{cart.Id}: {ex.Message}");
        ClearPlugin();
        _failedPlugins.Add(cart.Folder);
        BackToChallenge(fromStory);
        Message(T("pluginError"));
    }

    private void ClearPlugin()
    {
        if (IsInstanceValid(_plugin)) _plugin.ProcessMode = ProcessModeEnum.Disabled;
        _plugin = null;
        _restartPlugin = _exitPlugin = null;
        _pauseMask = _pauseButton = null;
    }

    private void TogglePluginPause()
    {
        if (_plugin == null) return;
        bool pause = !_pauseMask.Visible;
        _plugin.ProcessMode = pause ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        _pauseMask.Visible = pause;
        _pauseButton.Text = T(pause ? "pluginResume" : "pluginPause");
    }

    public override void _Input(InputEvent e)
    {
        if (_plugin == null || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.Keycode)
        {
            case Key.Escape: TogglePluginPause(); break;
            case Key.R: _restartPlugin(); break;
            case Key.Q: _exitPlugin(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }
}
