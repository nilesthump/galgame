#nullable enable
using System;
using System.Linq;

namespace AfterHours.Arcade;

// Distances are in lanes. The pod flies horizontally on y=0. Waves approach
// from y<0. Bound simulation substeps for consistent collision at low FPS.
public sealed class Dash
{
    public const float Runway = 6.8f;
    private const float Flight = 2.4f;
    private const float Speed = Runway / Flight;
    private readonly Cartridge _cart;
    private readonly bool[,] _taken;
    private float _time;
    public int Width { get; }
    public int Target { get; set; }
    public float Player { get; private set; }
    public int Caught { get; private set; }
    public int Lives { get; private set; }
    public float Flash { get; private set; }
    public bool Won => Caught >= _cart.Goal;
    public bool Lost => !Won && (Lives <= 0 || Offset(_cart.Waves.Length - 1) > 0.6f);
    public int Score => Won ? Math.Max(60, 100 - (_cart.Lives - Lives) * 10) : 0;

    internal static bool Valid(Cartridge c)
    {
        if (c.Waves == null || c.Waves.Length is < 4 or > 100 || c.Waves[0] == null ||
            c.Waves[0].Length is < 3 or > 7 || c.Lives is < 1 or > 5 ||
            c.IntervalMs is < 600 or > 2000 || c.Goal < 1) return false;
        return c.Waves.All(w => w != null && w.Length == c.Waves[0].Length &&
            w.All(ch => ch is 'x' or 'o' or '.') && w.Any(ch => ch != 'x'))
            && c.Waves.Count(w => w.Contains('o')) >= c.Goal;
    }

    public Dash(Cartridge c)
    {
        _cart = c;
        Width = c.Waves[0].Length;
        Lives = c.Lives;
        Player = Target = Width / 2;
        _taken = new bool[c.Waves.Length, Width];
    }

    public float Offset(int i) => (_time - i * (_cart.IntervalMs / 1000f)) * Speed - Runway;
    public char Item(int row, int lane) => _taken[row, lane] ? '.' : _cart.Waves[row][lane];

    public void Step(float delta)
    {
        Target = Math.Clamp(Target, 0, Width - 1);
        while (delta > 0 && !Won && !Lost)
        {
            float dt = Math.Min(1f / 120, delta);
            delta -= dt;
            _time += dt;
            Flash = Math.Max(0f, Flash - dt);
            Player += Math.Clamp(Target - Player, -dt * 10, dt * 10);
            int lane = (int)Math.Round(Player);
            if (Math.Abs(lane - Player) > .42f) continue;
            for (int i = 0; i < _cart.Waves.Length; i++)
            {
                if (Math.Abs(Offset(i)) > .39f) continue;
                char ch = Item(i, lane);
                if (ch == '.') continue;
                _taken[i, lane] = true;
                if (ch == 'o') Caught++;
                else { Lives--; Flash = .22f; }
                break;
            }
        }
    }
}
