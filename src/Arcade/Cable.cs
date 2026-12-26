#nullable enable
using System;
using System.Linq;

namespace AfterHours.Arcade;

// Bits progress clockwise from north. Each tile has two contacts, so a live
// path cannot fork. The manifest supplies an explicit solution for validation.
public sealed class Cable
{
    private static int Ports(char tile) => tile switch
    {
        '└' => 3, '┌' => 6, '┐' => 12, '┘' => 9, '─' => 10, '│' => 5, _ => 0
    };
    private static int Rotate(int t) => ((t << 1) | (t >> 3)) & 15;
    public int Width { get; }
    public int Height { get; }
    public int[] Tiles { get; }
    public bool[] Live { get; }
    public int Moves { get; private set; }
    public bool Won { get; private set; }
    public int Score => Won ? Math.Clamp(100 - Math.Max(0, Moves - _budget) * 2, 60, 100) : 0;
    private readonly int _budget;

    internal static bool Valid(Cartridge c)
    {
        if (c.Board == null || c.Turns == null || c.Board.Length is < 2 or > 6 ||
            c.Board[0] == null || c.Board[0].Length is < 3 or > 8 || c.Turns.Length != c.Board.Length)
            return false;
        var width = c.Board[0].Length;
        return c.Board.All(s => s != null && s.Length == width && s.All(ch => ch == '.' || Ports(ch) != 0))
            && c.Turns.All(s => s != null && s.Length == width && s.All(ch => ch is >= '0' and <= '3'))
            && new Cable(c, false).Won && !new Cable(c).Won;
    }

    public Cable(Cartridge c, bool scramble = true)
    {
        Height = c.Board.Length;
        Width = c.Board[0].Length;
        Tiles = string.Concat(c.Board).Select(Ports).ToArray();
        Live = new bool[Tiles.Length];
        Trace();
        if (!scramble) return;
        var turns = string.Concat(c.Turns);
        for (int i = 0; i < Tiles.Length; i++)
        {
            int n = turns[i] - '0';
            int period = Tiles[i] is 5 or 10 ? 2 : 4;
            if (Live[i]) _budget += (4 - n) % period;
            for (int j = 0; j < n; j++) Tiles[i] = Rotate(Tiles[i]);
        }
        Trace();
    }

    public void Turn(int i)
    {
        if (Won || (uint)i >= (uint)Tiles.Length || Tiles[i] == 0) return;
        Tiles[i] = Rotate(Tiles[i]);
        Moves++;
        Trace();
    }

    private void Trace()
    {
        Array.Clear(Live);
        Won = false;
        int i = 0, incoming = 8;
        while (!Live[i] && (Tiles[i] & incoming) != 0)
        {
            Live[i] = true;
            int port = Tiles[i] ^ incoming;
            if (i == Tiles.Length - 1 && port == 2) { Won = true; return; }
            if ((port == 8 && i % Width == 0) || (port == 2 && i % Width == Width - 1)) return;
            i += port switch { 1 => -Width, 2 => 1, 4 => Width, _ => -1 };
            if ((uint)i >= (uint)Tiles.Length) return;
            incoming = ((port << 2) | (port >> 2)) & 15;
        }
    }
}
