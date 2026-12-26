#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace AfterHours.Arcade;

// Each bit represents a beacon. A pulse toggles a fixed group, so pressing
// a switch twice cancels out and the order of different presses is immaterial.
public sealed class Tide
{
    private readonly uint[] _pulses;
    private readonly bool[] _diagonal;
    private uint _dark;

    public int Width { get; }
    public int Height { get; }
    public int Moves { get; private set; }
    public int Lit => _pulses.Length - BitOperations.PopCount(_dark);
    public int Par => Solution.Count;
    public bool Won => _dark == 0;
    public int Score => Won ? Math.Max(60, 100 - 2 * (Moves - Par)) : 0;
    internal IReadOnlyList<int> Solution { get; }
    internal int LastTap { get; private set; } = -1;

    public Tide(int stage, int seed)
    {
        (Width, Height, int par, int diagonals) = stage switch
        {
            1 => (3, 3, 2, 0),
            2 => (4, 3, 3, 0),
            3 => (4, 3, 4, 2),
            4 => (5, 3, 5, 4),
            5 => (5, 4, 6, 6),
            6 => (5, 5, 8, 9),
            _ => throw new ArgumentOutOfRangeException(nameof(stage))
        };
        var random = new Random(seed);
        var cells = Enumerable.Range(0, Width * Height).ToArray();
        _pulses = new uint[cells.Length];
        _diagonal = new bool[cells.Length];

        // Reject layouts where a combination of taps can cancel another.
        // Every puzzle then has a unique shortest solution, exactly Par taps.
        for (int attempt = 0; ; attempt++)
        {
            if (attempt < 32) random.Shuffle(cells);
            else
            {
                // Bound generation time with known independent layouts. The
                // starting lights still vary through the scramble below.
                Array.Sort(cells);
                if (stage is 3 or 6)
                    (cells[diagonals - 1], cells[diagonals]) = (cells[diagonals], cells[diagonals - 1]);
            }
            Array.Clear(_diagonal);
            for (int i = 0; i < diagonals; i++) _diagonal[cells[i]] = true;
            foreach (int cell in cells) _pulses[cell] = Pulse(cell);
            if (Independent()) break;
            if (attempt == 32) throw new InvalidOperationException(nameof(stage));
        }

        // Start with every light on and work backwards. Mixed boards always
        // teach both kinds of switch. Avoid nearly blank or nearly solved starts.
        if (diagonals > 0) (cells[1], cells[diagonals]) = (cells[diagonals], cells[1]);
        int keep = diagonals > 0 ? 2 : 0;
        for (int attempt = 0; attempt < 16; attempt++)
        {
            random.Shuffle(cells.AsSpan(keep));
            _dark = 0;
            for (int j = 0; j < par; j++) _dark ^= _pulses[cells[j]];
            if (Lit >= cells.Length / 4 && Lit <= cells.Length * 3 / 4) break;
        }
        Solution = cells[..par];
    }

    public bool IsLit(int index) => (_dark & (1u << index)) == 0;
    public bool IsDiagonal(int index) => _diagonal[index];
    public bool Affects(int source, int index) => (_pulses[source] & (1u << index)) != 0;

    public void Tap(int index)
    {
        if (Won || (uint)index >= (uint)_pulses.Length) return;
        _dark ^= _pulses[index];
        LastTap = index;
        Moves++;
    }

    private uint Pulse(int source)
    {
        uint pulse = 1u << source;
        for (int i = 0; i < _pulses.Length; i++)
        {
            int dx = Math.Abs(i % Width - source % Width);
            int dy = Math.Abs(i / Width - source / Width);
            if (_diagonal[source] ? dx == 1 && dy == 1 : dx + dy == 1) pulse |= 1u << i;
        }
        return pulse;
    }

    private bool Independent()
    {
        Span<uint> basis = stackalloc uint[_pulses.Length];
        basis.Clear();
        foreach (uint pulse in _pulses)
        {
            uint mask = pulse;
            while (mask != 0 && basis[BitOperations.Log2(mask)] != 0)
                mask ^= basis[BitOperations.Log2(mask)];
            if (mask == 0) return false;
            basis[BitOperations.Log2(mask)] = mask;
        }
        return true;
    }
}
