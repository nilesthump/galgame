#nullable enable
using Godot;
using System;
using System.Linq;

namespace AfterHours.Arcade;

/// <summary>Transient overlay. Owns input until completion. The caller owns the node.</summary>
public partial class Cabinet : Control
{
    private enum Mode { Ready, Playing, Pause, Win, Fail, Closed }
    private Mode _mode = Mode.Closed;
    private Cartridge _cart = null!;
    private Action<int>? _finished;
    private Dash? _dash;
    private Cable? _cable;
    private int _cell, _axis;
    private float _time, _repeat;
    private Vector2 _mouse = new(-100, -100);
    private string L(string key) => _cart.Labels[key];
    private int Score => _cable?.Score ?? _dash!.Score;

    private static readonly Rect2 Field = new(70, 160, 938, 628);
    private Rect2 ActionBox => new(1060, 578, 470, TouchLayout ? 96 : 74);
    private Rect2 RetryBox => new(1060, TouchLayout ? 694 : 670, 226, TouchLayout ? 94 : 60);
    private Rect2 ExitBox => new(1304, TouchLayout ? 694 : 670, 226, TouchLayout ? 94 : 60);
    private static readonly Color Ink = new("0b1925"), Deep = new("06111d"), Panel = new("102838");
    private static readonly Color Teal = new("58dfca"), Gold = new("ffba62"), Rose = new("fe7571");
    private static readonly Color Paper = new("e8f3f7"), Dim = new("91b3c1"), Edge = new("285062");

    public bool TouchLayout { get; set; }

    public void Start(Cartridge cart, Action<int> completed)
    {
        _cart = cart;
        _finished = completed;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;
        GrabFocus();
        Reset();
    }

    private void Reset()
    {
        _cable = _cart.Kind == "cable" ? new Cable(_cart) : null;
        _dash = _cart.Kind == "dash" ? new Dash(_cart) : null;
        _axis = _cell = 0;
        _time = 0;
        _mode = Mode.Ready;
        QueueRedraw();
    }

    private void Close(int score)
    {
        _mode = Mode.Closed;
        ReleaseFocus();
        var done = _finished;
        _finished = null;
        done?.Invoke(score);
    }

    private void ActionPressed()
    {
        _axis = 0;
        switch (_mode)
        {
            case Mode.Playing: _mode = Mode.Pause; break;
            case Mode.Win: Close(Score); break;
            case Mode.Fail: Close(0); break;
            default: _mode = Mode.Playing; break;
        }
    }

    public void Pause()
    {
        if (_mode == Mode.Playing) ActionPressed();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut) Pause();
    }

    public override void _Input(InputEvent e)
    {
        if (_mode == Mode.Closed || !IsVisibleInTree()) return;
        GetViewport().SetInputAsHandled();
        if (e is InputEventMouse mouse)
        {
            _mouse = GetGlobalTransformWithCanvas().AffineInverse() * mouse.Position;
            bool click = e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left };
            if (click && ExitBox.HasPoint(_mouse)) Close(_mode == Mode.Win ? Score : 0);
            else if (click && RetryBox.HasPoint(_mouse)) Reset();
            else if (click && ActionBox.HasPoint(_mouse)) ActionPressed();
            else if (_mode == Mode.Playing && Field.HasPoint(_mouse))
            {
                if (_cable != null)
                {
                    var p = (_mouse - BoardOrigin) / Tile;
                    if (p.X >= 0 && p.X < _cable.Width && p.Y >= 0 && p.Y < _cable.Height)
                    {
                        _cell = (int)p.Y * _cable.Width + (int)p.X;
                        if (click) Turn();
                    }
                }
                else if (_dash != null)
                {
                    _axis = 0;
                    _dash.Target = Math.Clamp((int)((_mouse.X - LaneLeft) / LaneWidth), 0, _dash.Width - 1);
                }
            }
            return;
        }
        if (e is not InputEventKey k || k.Echo) return;
        int dx = k.Keycode switch { Key.Left or Key.A => -1, Key.Right or Key.D => 1, _ => 0 };
        if (!k.Pressed)
        {
            if (_axis == dx) _axis = 0;
            return;
        }
        switch (k.Keycode)
        {
            case Key.Q: Close(_mode == Mode.Win ? Score : 0); return;
            case Key.R: Reset(); return;
            case Key.Enter: case Key.KpEnter: ActionPressed(); return;
            case Key.Escape:
                if (_mode is Mode.Pause or Mode.Playing) ActionPressed();
                return;
        }
        if (_mode != Mode.Playing) return;
        if (_cable != null)
        {
            int dy = k.Keycode switch { Key.Up or Key.W => -1, Key.Down or Key.S => 1, _ => 0 };
            var w = _cable.Width;
            _cell = Math.Clamp(_cell / w + dy, 0, _cable.Height - 1) * w + Math.Clamp(_cell % w + dx, 0, w-1);
            if (k.Keycode == Key.Space) Turn();
        }
        else if (dx != 0 && _dash != null)
        {
            _axis = dx;
            _repeat = .23f;
            _dash.Target = Math.Clamp(_dash.Target + dx, 0, _dash.Width-1);
        }
    }

    private void Turn()
    {
        _cable!.Turn(_cell);
        if (_cable.Won) _mode = Mode.Win;
    }

    public override void _Process(double delta)
    {
        if (_mode == Mode.Closed) return;
        if (_mode == Mode.Playing)
        {
            float dt = Math.Min((float)delta, .1f);
            _time += dt;
            if (_dash != null)
            {
                if (_axis != 0 && (_repeat -= dt) <= 0)
                {
                    _dash.Target += _axis;
                    _repeat = .135f;
                }
                _dash.Step(dt);
                if (_dash.Won) _mode = Mode.Win;
                else if (_dash.Lost) _mode = Mode.Fail;
            }
        }
        QueueRedraw();
    }

    private void Text(string value, float x, float baseline, int size, Color color, float width = -1)
    {
        var align = width > 0 ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        DrawString(GetThemeDefaultFont(), new(x, baseline), value, align, width, size, color);
    }

    private void ButtonBox(Rect2 area, string key, bool primary = false)
    {
        bool hover = area.HasPoint(_mouse);
        DrawRect(area, primary ? (hover ? Paper : Gold) : (hover ? Edge : Panel));
        if (!primary) DrawRect(area, hover ? Teal : Edge, false, 2f);
        Text(L(key), area.Position.X, area.GetCenter().Y + 9, primary ? 27 : 22,
            primary ? Deep : Paper, area.Size.X);
    }

    public override void _Draw()
    {
        if (_mode == Mode.Closed) return;
        DrawRect(TouchLayout ? GetGlobalTransformWithCanvas().AffineInverse() * GetViewportRect() : new Rect2(0, 0, 1600, 900), Ink);
        DrawRect(new Rect2(70, 49, 7, 72), Teal);
        Text(L("name"), 100, 66, 18, Teal);
        Text(_cart.Title, 98, 118, 39, Paper);
        Text(L(_cart.External ? "external" : "builtin"), 1400, 90, 21, Gold, 130);
        DrawRect(Field, Deep);
        for (int x = 80; x < 1005; x += 24)
            for (int y = 170; y < 785; y += 24)
                DrawRect(new Rect2(x, y, 2, 2), Panel);
        DrawRect(Field, Edge, false, 2);
        if (_cable != null) DrawCircuit(_cable);
        if (_dash != null) DrawFlight(_dash);

        DrawRect(new Rect2(1060, 160, 470, 120), Panel);
        DrawLine(new(1295, 180), new(1295, 260), Edge, 2);
        if (_cable != null)
        {
            Counter(1060, "moves", _cable.Moves.ToString(), Teal);
            Counter(1295, "signal", _cable.Live.Count(v => v).ToString(), Gold);
        }
        else if (_dash != null)
        {
            Counter(1060, "caught", _dash.Caught + " / " + _cart.Goal, Teal);
            Counter(1295, "lives", _dash.Lives + " / " + _cart.Lives, Gold);
        }

        Text(L("help"), 1060, 338, 24, Teal);
        DrawLine(new(1185, 330), new(1530, 330), Edge, 2);
        for (int i = 0; i < _cart.Instructions.Length; i++)
            Text(_cart.Instructions[i], 1060, 384 + i*38, 23, Paper);
        ButtonBox(ActionBox, _mode switch
        {
            Mode.Playing => "pause", Mode.Pause => "resume", Mode.Win => "continue",
            Mode.Fail => "continue", _ => "start"
        }, true);
        ButtonBox(RetryBox, "retry");
        ButtonBox(ExitBox, "exit");
        if (!TouchLayout)
        {
            Text(L("enterHint"), 1060, 778, 19, Dim, 470);
            DrawLine(new(70, 826), new(1530, 826), Edge, 1);
            Text(L("keys"), 70, 870, 20, Dim, 1460);
        }

        if (_mode == Mode.Playing) return;
        DrawRect(Field, new Color(Deep, .60f));
        var banner = new Rect2(222, 400, 634, 148);
        DrawRect(banner, Ink);
        var color = _mode == Mode.Fail ? Rose : Teal;
        DrawRect(banner, color, false, 2);
        var key = _mode switch
        {
            Mode.Pause => "paused", Mode.Win => "won", Mode.Fail => "lost", _ => "ready"
        };
        Text(L(key), 222, 467, 38, color, 634);
        var sub = _mode == Mode.Win ? L("score") + "    " + Score : _cart.Description;
        Text(sub, 222, 511, 19, Paper, 634);
    }

    private void Counter(int left, string label, string value, Color color)
    {
        Text(L(label), left, 202, 19, Dim, 235);
        Text(value, left, 253, 36, color, 235);
    }

    private float Tile => Math.Min(780f / _cable!.Width, 556f / _cable.Height);
    private Vector2 BoardOrigin => Field.GetCenter() - new Vector2(_cable!.Width, _cable.Height) * Tile * .5f;
    private static readonly Vector2[] Directions = { Vector2.Up, Vector2.Right, Vector2.Down, Vector2.Left };

    private void DrawCircuit(Cable game)
    {
        float s = Tile;
        var start = BoardOrigin;
        for (int i = 0; i < game.Tiles.Length; i++)
        {
            var pos = start + new Vector2(i % game.Width, i / game.Width) * s;
            var center = pos + Vector2.One * s * .5f;
            var box = new Rect2(pos + Vector2.One * 3, Vector2.One * (s-6));
            DrawRect(box, game.Live[i] ? new Color("103a40") : Panel);
            if (game.Tiles[i] == 0)
            {
                DrawLine(pos, pos + Vector2.One * s, Edge, 2);
                DrawLine(pos + new Vector2(s,0), pos + new Vector2(0,s), Edge, 2);
            }
            else
            {
                var tint = game.Live[i] ? Teal : Dim;
                for (var d = 0; d < 4; d++)
                {
                    if ((game.Tiles[i] & (1 << d)) == 0) continue;
                    var end = center + Directions[d] * s * .5f;
                    DrawLine(center, end, Deep, s * .17f, true);
                    DrawLine(center, end, tint, s * .085f, true);
                    DrawCircle(end, s * .049f, tint, true, -1, true);
                }
                DrawCircle(center, s*.122f, Deep, true, -1, true);
                DrawCircle(center, s*.09f, tint, true, -1, true);
                DrawCircle(center, s*.054f, game.Live[i] ? Paper : Panel, true, -1, true);
            }
            if (i == _cell) DrawRect(box, Gold, false, 4);
        }
        var src = start + new Vector2(0, s*.5f);
        var dst = start + new Vector2(game.Width, game.Height - .5f) * s;
        DrawLine(src - new Vector2(20,0), src, Teal, 9);
        DrawLine(dst, dst + new Vector2(20,0), Gold, 9);
        Text(L("in"), src.X - 66, src.Y + 7, 20, Teal);
        Text(L("out"), dst.X + 23, dst.Y + 7, 20, Gold);
    }

    private float LaneWidth => 824f / _dash!.Width;
    private float LaneLeft => Field.GetCenter().X - 412;
    private Vector2 Place(float x, float y = 0) => new(LaneLeft + (x+.5f)*LaneWidth, 714 + 73*y);

    private void DrawFlight(Dash game)
    {
        for (int x = 0; x < game.Width; x++)
        {
            var pos = Place(x);
            DrawRect(new Rect2(pos.X - LaneWidth/2 + 2, 162, LaneWidth-4, 624),
                new Color(x == game.Target ? Teal : Dim, x == game.Target ? .10f : .035f));
            for (int n = 0; n < 8; n++)
            {
                float y = 168 + (n * 76 + _time * 208) % 608;
                var dot = new Vector2(pos.X - LaneWidth / 2, y);
                DrawLine(dot, dot + Vector2.Down * 9, Edge, 2);
            }
        }
        for (int i = 0; i < _cart.Waves.Length; i++)
        {
            float y = game.Offset(i);
            if (y < -Dash.Runway || y > .6f) continue;
            for (int lane = 0; lane < game.Width; lane++)
            {
                var p = Place(lane, y);
                if (game.Item(i, lane) == 'o')
                {
                    DrawCircle(p, 33, new Color(Teal, .16f), true, -1, true);
                    DrawCircle(p, 28, Teal, false, 2, true);
                    var star = new Vector2[8];
                    for (int j = 0; j < star.Length; j++)
                        star[j] = p + Vector2.Up.Rotated(j * Mathf.Pi / 4) * (j % 2 == 0 ? 23 : 8);
                    DrawColoredPolygon(star, Teal);
                    DrawCircle(p, 4, Paper);
                }
                else if (game.Item(i, lane) == 'x')
                {
                    var block = new Rect2(p.X - LaneWidth*.32f, p.Y-17, LaneWidth*.64f, 34);
                    DrawRect(block, new Color(Rose, .2f));
                    DrawRect(block, Rose, false, 2);
                    for (int k = -1; k <= 1; k++)
                        DrawLine(p + new Vector2(k*16 - 5,9), p + new Vector2(k*16 + 5,-9), Rose, 6, true);
                }
            }
        }
        var ship = Place(game.Player);
        var nose = ship - new Vector2(0, 33);
        var tail = ship + new Vector2(0, 12);
        DrawLine(ship, ship + new Vector2(0, 63), new Color(Gold,.25f), 16);
        DrawLine(tail, ship + new Vector2(0, 48 + 6*Mathf.Sin(_time * 45)), Gold, 5);
        DrawColoredPolygon(new Vector2[] { nose, ship + new Vector2(-30, 23), tail }, Paper);
        DrawColoredPolygon(new Vector2[] { nose, ship + new Vector2(30, 23), tail }, Gold);
        if (game.Flash > 0) DrawRect(Field, new Color(Rose, game.Flash));
    }
}
