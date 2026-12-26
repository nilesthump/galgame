using Godot;
using AfterHours.Arcade;
using AfterHours.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AfterHours;

public partial class Main : Control
{
    private const int Width = 1600, Height = 900;
    private static readonly Color Gold = new("ffba62"), Mint = new("58dfca"),
        Ivory = new("fff6e8"), Dim = new("aac7ce"), Navy = new("071324"), Panel = new("102538"),
        Glass = new("0b1925ed"), Edge = new("2e4c60");
    private readonly Dictionary<string, Texture2D> _textures = new();
    private Dictionary<string,string> _words = new();
    private Saves _saves;
    private Profile _profile;
    private Book _book;
    private Session _run;
    private Control _surface;
    private Cabinet _cabinet;
    private bool _smoke;
    private string _root;
    private bool IsMobileLayout { get; set; }
    private string T(string key) => IsMobileLayout && _words.TryGetValue("mobile." + key, out var text)
        ? text : _words.GetValueOrDefault(key, key);
    private string F(string key, params object[] args) => string.Format(T(key), args);
    private enum Page { Home, Stages, Game, Signature, Prompt, Ending, Log, Arcade, Plugin, Saves, Settings, Languages, Gallery, Movie, Screenshot, Confirm, Fatal }
    private Page _page;
    private Action _escape;
    private List<Episode> Endings => _book.Nodes.Values.Where(x => x.Ending != null).ToList();

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _root = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") :
            Path.GetDirectoryName(OS.GetExecutablePath());
        var args = OS.GetCmdlineUserArgs();
        IsMobileLayout = OS.HasFeature("android") || (OS.HasFeature("editor") && args.Contains("--mobile-preview"));
        if (IsMobileLayout)
        {
            GetTree().QuitOnGoBack = false;
            GetWindow().ContentScaleAspect = Window.ContentScaleAspectEnum.Expand;
            GetViewport().SizeChanged += UpdateMobileLayout;
            UpdateMobileLayout();
        }
        bool pluginCheck = args.FirstOrDefault() == "--plugin-check" && DisplayServer.GetName() == "headless";
        _smoke = pluginCheck || args.Contains("--smoke");
        _saves = new Saves(_smoke ? Directory.CreateTempSubdirectory("ah-check-").FullName :
            ProjectSettings.GlobalizePath("user://saves"));
        _profile = _smoke ? new() : _saves.Read<Profile>("profile") ?? new();
        _profile.Endings ??= new();
        _profile.Movies ??= new();
        _profile.Best ??= new();
        _profile.StageBest ??= new();
        _profile.Speed = Math.Clamp(_profile.Speed, 0, 3);
        _profile.Music = Math.Clamp(_profile.Music, 0, 10);
        Theme = new Theme();
        try
        {
            if (OS.HasFeature("android")) InitializeMobileContent();
            else if (IsMobileLayout) _mobileExpansions = ProjectSettings.GlobalizePath("user://expansions");
            InitializeLanguages();
            LoadMusic();
            if (!IsMobileLayout && _profile.Fullscreen) SetScreen();
            Home();
            GetTree().AutoAcceptQuit=false;
            if (pluginCheck) CheckPlugin(args[1], args[2]);
            else if (_smoke) Smoke();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            if (_smoke) { GetTree().Quit(1); return; }
            Screen(Page.Fatal);
            Box(0,0,Width,Height,Navy);
            Text(T("error"),90,160,1400,90,36,Gold);
            Text(ex.Message,90,270,1400,420,25,Ivory,wrap:true);
            Btn(T("quit"),90,730,200,60,Quit);
        }
    }

    private List<Cartridge> Scan(Action<string> warning = null, Action<string> unavailable = null, bool importZips = false)
    {
        var carts = Catalog.Scan(_root, warning ?? (e => GD.PushWarning(e)), _mobileExpansions, unavailable, importZips, _language);
        carts.RemoveAll(cart => {
            if (!_failedPlugins.Contains(cart.Folder)) return false;
            unavailable?.Invoke(cart.Folder);
            return true;
        });
        return carts;
    }

    private void Smoke()
    {
        foreach (var n in _book.Nodes.Values)
        {
            Texture("art/" + n.Bg);
            if (n.Still!=null) Texture("art/" + n.Still);
        }
        foreach (string file in Directory.EnumerateFiles(Path.Combine(_root,"assets","standing"),"*.webp"))
            Texture("standing/" + Path.GetFileNameWithoutExtension(file));
        if (!IsMobileLayout)
        {
            _UnhandledInput(new InputEventKey { Keycode=Key.KpEnter, Pressed=true });
            if (_page!=Page.Game) throw new InvalidDataException("Keypad start");
            ToggleAuto();
            Undo();
            if (!_auto) throw new InvalidDataException("Undo at first line");
            var previous = _surface.GetChildren().OfType<Button>().Single(b => b.Text==T("prev"));
            previous.EmitSignal(Control.SignalName.GuiInput,
                new InputEventMouseButton { ButtonIndex=MouseButton.Right, Pressed=true });
            if (_page!=Page.Settings || _auto) throw new InvalidDataException("Disabled button shortcut");
        }
        SmokeSignature();
        SmokeLanguages();
        // Signing the badge leads to the first greeting. H must hide only the HUD.
        var greeting=Texture("standing/"+_run.Current.StageAt(_run.At.Line).Standing);
        bool OnStage() => _surface.GetChildren().OfType<TextureRect>().Any(r=>r.Texture==greeting);
        if (!OnStage()) throw new InvalidDataException(nameof(ShowLine));
        HideHud();
        if (!OnStage()) throw new InvalidDataException(nameof(HideHud));
        _escape();
        SmokeMusic();
        Slots(true);
        Settings();
        Gallery();
        History();
        ArcadeMenu();
        // A normal smoke test must never run installed scripts.
        foreach (var c in Scan().Where(c => c.Kind != "gdscript"))
        {
            if (c.FreePlay != "")
            {
                OpenStages(c);
                PlayStage(c, 1);
                if (_cabinet == null) throw new InvalidDataException(c.Id);
                CloseCabinet();
            }
            PlayFixed(c, true);
            if (!IsMobileLayout && DisplayServer.GetName()=="headless")
            {
                var cabinet = _cabinet;
                void KeyPress(Key key) => GetViewport().PushInput(new InputEventKey { Keycode=key, Pressed=true });
                KeyPress(Key.Enter);
                KeyPress(Key.F11);
                if (!_profile.Fullscreen || _cabinet!=cabinet) throw new InvalidDataException("F11 during play");
                KeyPress(Key.Escape);
                KeyPress(Key.F11);
                if (_profile.Fullscreen || _cabinet!=cabinet) throw new InvalidDataException("F11 during pause");
            }
            CloseCabinet();
        }
        SmokeMovie();
    }

    private void Screen(Page page, Action back = null)
    {
        if (_surface != null) { _surface.Hide(); _surface.QueueFree(); }
        _page = page;
        _escape = back;
        _surface = new Control { Size = new(Width,Height), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_surface);
        _speech = null;
        if (page != Page.Game) _auto = false;
    }

    private readonly LinkedList<string> _recent = new();
    private long _textureBytes;
    private void TrackTexture(string key, Texture2D texture)
    {
        if (!IsMobileLayout) return;
        if (!_recent.Remove(key)) _textureBytes += 4L * texture.GetWidth() * texture.GetHeight();
        _recent.AddFirst(key);
        while (_textureBytes > 64L * 1024 * 1024 && _recent.Count > 1)
        {
            string oldest = _recent.Last.Value;
            _recent.RemoveLast();
            _textures.Remove(oldest, out var previous);
            _textureBytes -= 4L * previous.GetWidth() * previous.GetHeight();
            // Active scene nodes may still hold this resource.
        }
    }

    private Texture2D Texture(string key)
    {
        if (_textures.TryGetValue(key, out var tex)) { TrackTexture(key,tex); return tex; }
        var path = Path.Combine(_root,"assets", key + ".webp");
        using var image = new Image();
        if (image.LoadWebpFromBuffer(File.ReadAllBytes(path)) != Error.Ok) throw new InvalidDataException(path);
        if (_smoke && key.StartsWith("standing/", StringComparison.Ordinal) &&
            (image.DetectAlpha()==Image.AlphaMode.None || image.IsInvisible()))
            throw new InvalidDataException("Expected a transparent character cutout: " + path);
        _textures[key] = tex = ImageTexture.CreateFromImage(image);
        TrackTexture(key,tex);
        return tex;
    }

    private TextureRect Picture(string key, int x=0,int y=0,int w=Width,int h=Height)
    {
        var pic = new TextureRect { Texture=Texture(key), ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered };
        if (IsMobileLayout && x==0 && y==0 && w==Width && h==Height &&
            (key=="art/title" || key.StartsWith("art/cg_") || key.StartsWith("art/still_")))
            pic.Name="FramedArt";
        return Put(pic,x,y,w,h);
    }

    private U Put<U>(U item,int x,int y,int w,int h) where U:Control
    {
        item.MouseFilter = item is Button ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        _surface.AddChild(item);
        item.Position = new(x,y);
        item.Size = new(w,h);
        if (IsMobileLayout && x==0 && y==0 && w==Width && h==Height && item is Godot.Panel or TextureRect)
            CoverMobileBackground(item);
        return item;
    }

    private static StyleBoxFlat Style(Color fill, Color edge=default, int radius=10)
    {
        var s = new StyleBoxFlat {BgColor=fill, BorderColor=edge};
        s.SetCornerRadiusAll(radius);
        s.SetBorderWidthAll(edge.A > 0 ? 1 : 0);
        return s;
    }

    private void Box(int x,int y,int w,int h,Color fill,Color border=default,int radius=0)
    {
        var panel = Put(new Panel(),x,y,w,h);
        panel.AddThemeStyleboxOverride("panel",Style(fill,border,radius));
    }

    private Label Text(string value, int x,int y,int w,int h,int size,Color color,
        bool center=false, bool wrap=false, bool bold=false)
    {
        var l = new Label { Text=value, VerticalAlignment=VerticalAlignment.Center,
            HorizontalAlignment=center?HorizontalAlignment.Center:HorizontalAlignment.Left,
            AutowrapMode=wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            ClipText=true };
        size = wrap ? size : FitWidth(value, w-4, size);
        l.AddThemeFontSizeOverride("font_size",size);
        l.AddThemeColorOverride("font_color",color);
        l.AddThemeConstantOverride("line_spacing",7);
        if (bold) { l.AddThemeConstantOverride("outline_size",2); l.AddThemeColorOverride("font_outline_color",color); }
        Put(l,x,y,w,h);
        // Use the actual shaped lines, including fallback glyphs and the player's full name.
        if (wrap)
        {
            while (size > 15)
            {
                int count = l.GetLineCount();
                if (count * l.GetLineHeight() + (count-1)*7 <= h) break;
                l.AddThemeFontSizeOverride("font_size", --size);
            }
            l.Size = new(w,h);
        }
        return l;
    }

    private int FitWidth(string value, int width, int size)
    {
        if (string.IsNullOrEmpty(value) || Theme.DefaultFont == null) return size;
        float actual = Theme.DefaultFont.GetStringSize(value, fontSize:size).X;
        return actual <= width ? size : Math.Max(14, (int)(size * width / actual));
    }

    private Button Btn(string title,int x,int y,int w,int h,Action callback,bool main=false,int size=23)
    {
        return Put(MakeButton(title,callback,main,FitWidth(title,w-18,size)),x,y,w,h);
    }

    private Button MakeButton(string title, Action callback, bool main, int size)
    {
        var b = new Button {Text=title,FocusMode=FocusModeEnum.None,Disabled=callback==null,
            MouseDefaultCursorShape=callback==null?CursorShape.Arrow:CursorShape.PointingHand, ClipText=true};
        b.AddThemeFontSizeOverride("font_size",size);
        b.AddThemeStyleboxOverride("normal",Style(main ? Gold : new("102538ef"), main?Gold:Edge));
        b.AddThemeStyleboxOverride("hover",Style(main ? new("ffda94") : new("214957"),Mint));
        b.AddThemeStyleboxOverride("pressed",Style(Mint));
        b.AddThemeStyleboxOverride("disabled",Style(new("0e1c2ace"),Edge));
        b.AddThemeColorOverride("font_color",main?Navy:Ivory);
        b.AddThemeColorOverride("font_hover_color",main?Navy:Mint);
        b.AddThemeColorOverride("font_pressed_color",Navy);
        b.AddThemeColorOverride("font_disabled_color",new("657b8e"));
        // Even disabled buttons stop mouse events before _UnhandledInput.
        b.GuiInput += HandleButtonRightClick;
        if (callback!=null) b.Pressed += callback;
        return b;
    }

    private void Message(string text)
    {
        var msg=Text(text,415,12,770,58,22,Ivory,true);
        msg.AddThemeStyleboxOverride("normal",Style(Navy,Gold));
        var t=msg.CreateTween();
        t.TweenInterval(1.6);
        t.TweenProperty(msg,"modulate:a",0.0,0.3);
        t.TweenCallback(Callable.From(msg.QueueFree));
    }

    private void Home()
    {
        _run=null;
        Cue("loop");
        Screen(Page.Home);
        Picture("art/title");
        var ramp = new Gradient { Colors=[new Color("030c1bf9"),new Color("061627ec"),new Color("05122500")],
            Offsets=[0f,.20f,.42f] };
        Put(new TextureRect {Texture=new GradientTexture2D {Gradient=ramp,Width=Width,Height=2},
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize},0,0,Width,Height);
        Box(78,103,36,6,Mint);
        Text(T("brand"),132,81,440,48,21,Mint);
        Text(T("title"),69,123,510,136,93,Ivory,bold:true);
        Text(T("mark"),80,267,420,46,20,Gold);
        bool have = CanLoad(0);
        Btn(T("new"),78,382,344,72,NewGame,true,28);
        Btn(T("continue"),78,466,166,62,have ? ()=>Load(0) : null);
        Btn(T("load"),256,466,166,62,()=>Slots(false));
        Btn(T("arcade"),78,540,166,62,()=>ArcadeMenu());
        Btn(T("gallery"),256,540,166,62,Gallery);
        Btn(T("options"),78,614,166,62,Settings);
        Btn(T("quit"),256,614,166,62,Quit);
        Text(F("progress",_profile.Endings.Count,Endings.Count),78,766,320,40,20,Dim);
        int i=0;
        foreach(var ep in Endings) Box(78+43*i++,818,35,5,_profile.Endings.Contains(ep.Ending.Id)?Gold:Edge);
    }

    private void NewGame()
    {
        if (CanLoad(0)) Confirm(T("newGame"),StartGame,Home);
        else StartGame();
    }

    private void StartGame()
    {
        _run = new Session(_book,_profile);
        ShowLine();
    }

    private void Return()
    {
        if (_run==null) Home(); else ShowLine(true);
    }

    private void Quit()
    {
        Persist();
        if (_run!=null) Save(0);
        StopMusicAndQuit();
    }

    public override void _Notification(int what)
    {
        if (IsMobileLayout && _surface != null && IsInsideTree())
        {
            if (what==NotificationWMGoBackRequest)
            {
                if (_cabinet != null) _cabinet.Pause();
                else if (_plugin != null) TogglePluginPause();
                else if (_page==Page.Game) Settings();
                else if (_page==Page.Home) Confirm(T("mobileQuit"), Quit, Home);
                else _escape?.Invoke();
                return;
            }
            if (what==NotificationApplicationPaused)
            {
                _cabinet?.Pause();
                if (_plugin != null && !_pauseMask.Visible) TogglePluginPause();
                if (_auto) { _auto=false; ShowLine(true); }
                Save(0);
                Persist();
                GetTree().Paused = true;
            }
            if (what==NotificationApplicationResumed)
            {
                GetTree().Paused = false;
                UpdateMobileLayout();
            }
        }
        if (what==NotificationApplicationFocusOut && _plugin!=null && !_pauseMask.Visible) TogglePluginPause();
        if (what==NotificationWMCloseRequest && !GetTree().AutoAcceptQuit) Quit();
    }
}
