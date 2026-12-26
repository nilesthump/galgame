#nullable enable
using Godot;

namespace AfterHours.Arcade;

public partial class Cabinet
{
    private int _pulseMove;
    private float _pulseStart;

    private static float TidePitch(Tide game) =>
        Mathf.Min(174, Mathf.Min((Field.Size.X - 208) / game.Width, (Field.Size.Y - 68) / game.Height));

    private static Vector2 TideOrigin(Tide game) =>
        Field.GetCenter() - new Vector2(game.Width, game.Height) * (TidePitch(game) / 2);

    private int TideCell(Vector2 position)
    {
        if (_tide == null) return -1;
        var p = (position - TideOrigin(_tide)) / TidePitch(_tide);
        return p.X < 0 || p.Y < 0 || p.X >= _tide.Width || p.Y >= _tide.Height
            ? -1 : (int)p.Y * _tide.Width + (int)p.X;
    }

    private void DrawTide(Tide game)
    {
        DrawSea();
        float pitch = TidePitch(game);
        Vector2 start = TideOrigin(game) + Vector2.One * (pitch / 2);
        Vector2 At(int i) => start + new Vector2(i % game.Width, i / game.Width) * pitch;
        int count = game.Width * game.Height;
        int focus = Mathf.Clamp(_cell, 0, count - 1);
        if (_pulseMove != game.Moves)
        {
            _pulseStart = _time;
            _pulseMove = game.Moves;
        }

        // Only the selected switch's reach is highlighted. The short sonar echo
        // stays on the previous tap even when the cursor has already moved.
        for (int i = 0; i < count; i++)
        {
            if (i != focus && game.Affects(focus, i))
                DrawLine(At(focus), At(i), new Color(Gold, .7f), 3, true);
        }
        for (int i = 0; i < count; i++)
        {
            var center = At(i);
            float r = pitch * .317f;
            bool on = game.IsLit(i);
            if (on)
            {
                float beat = Mathf.Sin(_time * 2 + i * .8f);
                DrawCircle(center, r * 1.48f, new Color(Teal, .06f + beat * .02f));
                DrawCircle(center, r * 1.26f, new Color(Teal, .15f));
            }
            DrawCircle(center, r * 1.07f, Deep, true, -1, true);
            DrawCircle(center, r, on ? Teal : Edge, true, -1, true);
            DrawCircle(center, r * .90f, on ? new Color("23bfae") : new Color("10283e"), true, -1, true);
            if (on) DrawCircle(center + Vector2.Up * r * .09f, r * .80f, Teal, true, -1, true);
            DrawArc(center, r * .82f, 3.8f, 4.82f, 15, new Color(Paper, on ? .80f : .25f), 3, true);

            var direction = game.IsDiagonal(i) ? new Vector2(.7071f, .7071f) : Vector2.Right;
            for (int j = 0; j < 2; j++)
            {
                var arm = direction * (r * .48f);
                DrawLine(center - arm, center + arm, on ? Ink : Dim, r * .16f, true);
                direction = direction.Orthogonal();
            }
            if (game.Affects(focus, i))
                DrawCircle(center, r * 1.25f, Gold, false, i == focus ? 5 : 2, true);
            if (i == focus)
                for (int j = 0; j < 4; j++)
                {
                    float a = Mathf.Pi * (j * .5f + .25f);
                    DrawArc(center, r * 1.44f, a - .16f, a + .16f, 6, Gold, 4, true);
                }

            float echo = (_time - _pulseStart) * 2.4f;
            if (game.LastTap >= 0 && echo is >= 0 and < 1 && game.Affects(game.LastTap, i))
                DrawCircle(center, r * (1 + .54f * echo), new Color(Paper, 1 - echo), false, 3, true);
        }
    }

    private void DrawSea()
    {
        Vector2 a = Field.Position + Vector2.One * 2, b = Field.End - Vector2.One * 2;
        Color surface = new("125677"), seabed = new("060f24");
        DrawPolygon(new[] { a, new Vector2(b.X, a.Y), b, new Vector2(a.X, b.Y) },
                    new[] { surface, surface, seabed, seabed });
        for (int i = 0; i < 6; i++)
        {
            Vector2 top = a + Vector2.Right * (152 + i * 133 + 12 * Mathf.Sin(i + _time * .3f));
            Vector2 basePoint = top + new Vector2(-141, 487);
            Color ray = new(Teal, i % 2 == 0 ? .10f : .05f);
            DrawPolygon(new[] { top, top + new Vector2(38, 0), basePoint + new Vector2(95, 0), basePoint },
                        new[] { ray, ray, Colors.Transparent, Colors.Transparent });
        }
        // Small bubbles travel at independent speeds to suggest depth.
        for (int i = 0; i < 65; i++)
        {
            float x = 15 + i * 239 % 894 + 6 * Mathf.Sin(_time + i);
            float y = 10 + (i * 53 + _time * (7 + i % 17)) % 600;
            DrawCircle(new(a.X + x, b.Y - y), 1 + i % 4, new Color(Teal, .34f), i % 4 != 3, i % 4 != 3 ? -1 : 1.2f, true);
        }
        DrawJelly(a + new Vector2(69, 122), new("ac96ff"), 0);
        DrawJelly(b - new Vector2(72, 243), new("63caff"), 2);
        DrawJelly(a + new Vector2(84, 423), new("4cb0ed"), 4);
    }

    private void DrawJelly(Vector2 origin, Color color, float phase)
    {
        float t = _time * 1.5f + phase;
        origin.Y += 11 * Mathf.Sin(t);
        float radius = 31 + 2 * Mathf.Cos(t);
        // Trailing tentacles and glowing bell.
        for (int j = -2; j <= 2; j++)
        {
            Vector2 p = origin + Vector2.Right * (j * 10);
            for (int k = 1; k <= 12; k++)
            {
                float sway = Mathf.Sin(k * .65f - t + j) * k;
                Vector2 next = origin + new Vector2(j * 10 + sway, k * (9 - Mathf.Abs(j)));
                DrawLine(p, next, new Color(color, .64f - k * .045f), 2, true);
                p = next;
            }
        }
        DrawCircle(origin, radius * 1.4f, new Color(color, .07f));
        DrawArc(origin, radius * .5f, Mathf.Pi, Mathf.Tau, 32, new Color(color, .42f), radius, true);
        DrawArc(origin, radius, Mathf.Pi, Mathf.Tau, 32, color, 2, true);
        DrawArc(origin, radius * .8f, 3.72f, 4.60f, 12, new Color(Paper, .72f), 3, true);
        for (int k = -2; k <= 2; k++)
            DrawArc(origin + new Vector2(radius * .4f * k, 0), radius * .20f, 0, Mathf.Pi, 10, color, 2, true);
    }
}
