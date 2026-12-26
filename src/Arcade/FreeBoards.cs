#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace AfterHours.Arcade;

// Generate a fresh, fully resolved cartridge. Retrying it needs no further RNG.
internal static class FreeBoards
{
    internal static Cartridge Generate(Cartridge source, int stage, int seed)
    {
        if (stage is < 1 or > 6) throw new ArgumentOutOfRangeException(nameof(stage));
        var rng = new Random(seed);
        string[] board = [], turns = [], waves = [];
        int goal = 0, lives = 0, interval = 0;
        if (source.Kind == "cable")
            (board, turns) = Circuit(stage, rng);
        else if (source.Kind == "dash")
        {
            waves = Flight(stage, rng);
            goal = new[] { 7, 10, 13, 17, 21, 26 }[stage - 1];
            lives = 4 - (stage - 1) / 2;
            interval = 1250 - (stage - 1) * 110;
        }
        else throw new ArgumentException(nameof(source));

        var result = new Cartridge
        {
            Id = source.Id, Format = source.Format, Kind = source.Kind, Title = source.Title,
            Description = source.Description, Instructions = source.Instructions, Labels = source.Labels,
            External = source.External, Folder = source.Folder,
            Board = board, Turns = turns, Waves = waves, Goal = goal, Lives = lives, IntervalMs = interval
        };
        if (!(result.Kind == "cable" ? Cable.Valid(result) : Dash.Valid(result)))
            throw new InvalidOperationException(nameof(FreeBoards));
        return result;
    }

    private static (string[], string[]) Circuit(int stage, Random rng)
    {
        var (width, height, detour) = new[] {
            (4,3,0), (5,3,1), (5,4,2), (6,4,3), (7,5,4), (8,6,6)
        }[stage - 1];

        // Sweep rows (or columns), crossing into each exactly once. Each step
        // backwards adds two cells to the shortest path and cannot cause a loop.
        bool transpose = rng.Next(2) == 0;
        int span = transpose ? height : width, rows = transpose ? width : height;
        var exits = new int[rows];
        bool Route(int row, int start, int remaining)
        {
            if (row == rows - 1)
            {
                exits[row] = span - 1;
                return remaining == 0;
            }
            Span<int> options = stackalloc int[span];
            for (int i = 0; i < span; i++) options[i] = i;
            rng.Shuffle(options);
            foreach (int end in options)
            {
                int cost = Math.Max(0, start - end);
                if (cost > remaining) continue;
                exits[row] = end;
                if (Route(row + 1, end, remaining - cost)) return true;
            }
            return false;
        }
        if (!Route(0, 0, detour)) throw new InvalidOperationException(nameof(Route));

        var path = new List<int>();
        int x = 0;
        for (int y = 0; y < rows; y++)
        {
            while (true)
            {
                path.Add(transpose ? x * width + y : y * width + x);
                if (x == exits[y]) break;
                x += Math.Sign(exits[y] - x);
            }
        }

        int Port(int offset) => offset == -width ? 1 : offset == 1 ? 2 : offset == width ? 4 : 8;
        var tiles = new char[width * height];
        var turns = new char[tiles.Length];
        for (int i = 0; i < path.Count; i++)
        {
            int cell = path[i];
            int incoming = i == 0 ? 8 : Port(path[i - 1] - cell);
            int outgoing = i == path.Count - 1 ? 2 : Port(path[i + 1] - cell);
            tiles[cell] = (incoming | outgoing) switch
            {
                3 => '└', 6 => '┌', 12 => '┐', 9 => '┘', 10 => '─', 5 => '│',
                _ => throw new InvalidOperationException(nameof(path))
            };
            bool straight = tiles[cell] is '─' or '│';
            // Disconnect the outlet even if the scrambled decoys line up.
            turns[cell] = i == path.Count - 1 ? (straight ? '1' : '2')
                : rng.Next(4) == 0 && i % 2 == 1 ? '0' : straight ? '1' : (char)('1' + rng.Next(3));
        }

        var spare = Enumerable.Range(0, tiles.Length).Where(i => tiles[i] == 0).ToArray();
        rng.Shuffle(spare);
        for (int i = 0; i < spare.Length; i++)
        {
            tiles[spare[i]] = i < stage ? '.' : "└┌┐┘─│"[rng.Next(6)];
            turns[spare[i]] = '0';
        }
        string[] Rows(char[] chars) => Enumerable.Range(0, height).Select(y => new string(chars, y * width, width)).ToArray();
        return (Rows(tiles), Rows(turns));
    }

    private static string[] Flight(int stage, Random rng)
    {
        var waves = new string[8 + stage * 4];
        int lane = 2, direction = rng.Next(2) == 0 ? -1 : 1;
        int target = lane + direction * rng.Next(1, 3);
        int gateEvery = 9 - stage;
        int gateOffset = rng.Next(gateEvery);
        for (int i = 0; i < waves.Length; i++)
        {
            // One lane per wave, leaving time to move even between two solid gates.
            if (lane == target)
            {
                direction = -direction;
                target = 2 + direction * rng.Next(1, 3);
            }
            var row = new char[] { '.', '.', '.', '.' };
            int hazards = Math.Min(3, (stage + 1 + i % 2) / 2);
            if (stage >= 3 && (i + gateOffset) % gateEvery == 0) hazards = 4;
            Array.Fill(row, 'x', 0, hazards);
            rng.Shuffle(row);
            waves[i] = new string(row).Insert(lane, "o");
            lane += direction;
        }
        return waves;
    }
}
