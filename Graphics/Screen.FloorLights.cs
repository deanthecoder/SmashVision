// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

using System.Numerics;

namespace SmashTV;

internal sealed partial class Screen
{
    // In Arena.Doors order, follow the artwork from each arrowhead across
    // the thin red strip at the start of the ramp to the entrance rails.
    private static readonly (int X, int Y, int StripX, int StripY, int Length, int RailX, int RailY)[] s_indicators =
    [
        (181, 145, 151, 138, 18, 43, 147), (218, 145, 248, 138, 18, 356, 147),
        (200, 127, 188, 106, 24, 200, 63), (200, 162, 189, 183, 25, 201, 227)
    ];

    private void LightFloorFixtures(Arena game)
    {
        float t = (float)(game.Tick / Arena.ArcadeHz);
        foreach (var vent in game.Vents)
        {
            float phase = t * 7 + vent.X;
            float power = 0.92f + 0.05f * MathF.Sin(phase) + 0.03f * MathF.Sin(phase * 3.2f);
            AddLight(new(vent.X, vent.Y), 37, new Vector3(58, 29, 7) * power);
            // Only the dark slits emit light. Preserve the grille's raised lips.
            for (int x = vent.X - 4; x <= vent.X + 4; x += 4)
            for (int y = -5; y <= 5; y++)
                IlluminateSlot(x, vent.Y + y, 0xffad4a, power * (0.78f - 0.019f * y * y));
        }

        float pulse = 0.73f + 0.19f * MathF.Sin(t * 3.1f);
        int elapsed = game.State is Phase.Exit or Phase.Travel or Phase.Won ? game.Tick - game.RoomClearedAt : 0;
        float clear = Math.Min(1, elapsed / 16f);
        for (int door = 0; door < s_indicators.Length; door++)
        {
            bool exit = game.Room.HasExit(door);
            float green = exit ? clear : 0;
            int colour = Blend(0xe02310, 0x55ff8a, (int)(green * 256));
            var spill = Vector3.Lerp(new(42, 4, 1), new(8, 72, 27), green);
            var (x, y, stripX, stripY, length, railX, railY) = s_indicators[door];
            float strength = pulse * (exit ? 1 : 1 - clear);
            var centreLight = spill * strength * (1.85f - 0.85f * green);
            AddLight(new(x, y), 32, centreLight);
            for (int v = y - 10; v < y + 10; v++)
            for (int u = x - 10; u < x + 10; u++)
                if ((Floor[v * Width + u] & 0xffffff) == 0x7b0000)
                    IlluminateSlot(u, v, colour, strength);

            // Space the light samples along the strip so its glow follows
            // the full length of the slot, even across a passing character.
            var along = door < 2 ? Vector2.UnitY : Vector2.UnitX;
            for (int i = 0; i < length; i++)
                IlluminateSlot(stripX + (door < 2 ? 0 : i), stripY + (door < 2 ? i : 0), colour, strength);
            for (int i = 0; i < 3; i++)
                AddLight(new Vector2(stripX, stripY) + along * ((length - 1) * (i + 0.5f) / 3), 21, centreLight * 0.52f);

            // The gate counter starts at 70. Troops wait 12 ticks behind the
            // door, so the first surge comes before they cross the threshold.
            int timer = game.Gates[door];
            float warning = Math.Min(1, timer / 14f) * (0.72f + 0.28f * MathF.Cos((70 - timer) * 0.31f));
            float rail = (1 - clear) * warning;
            if (green > 0) LightExitPath(door, elapsed, green);
            if (rail <= 0) continue;
            for (int side = -1; side <= 1; side += 2)
            {
                int cx = railX + (door < 2 ? 0 : side * 16);
                int cy = railY + (door < 2 ? side * 15 : 0);
                AddLight(new(cx, cy), 32, spill * (rail * 1.7f));
                for (int i = -11; i <= 11; i++)
                {
                    if (Math.Abs(i) == 4) continue;
                    IlluminateSlot(cx + (door < 2 ? i : 0), cy + (door < 2 ? 0 : i), colour, rail);
                }
            }
        }

        void LightExitPath(int door, int age, float green)
        {
            // Follow the two recessed edges of each ramp. The longer east
            // ramp has more lamps, but all open paths sweep out in sync.
            bool horizontal = door == 1;
            int steps = horizontal ? 11 : 6;
            var (_, _, _, _, _, railX, railY) = s_indicators[door];
            for (int n = 0; n <= steps; n++)
            {
                // A short leading edge and a longer tail, with a dim guide
                // between pulses. Keep travelling while the player leaves.
                float delay = 42f * n / steps;
                float phase = (age - delay + 70) % 70;
                float distance = phase < 35 ? phase / 22 : (70 - phase) / 9;
                float wave = Math.Max(0, 1 - distance * distance);
                float power = green * (0.24f + 0.76f * wave * wave);
                for (int side = -1; side <= 1; side += 2)
                {
                    int x = horizontal ? 256 + n * 10 : railX + side * 16;
                    int y = horizontal ? railY + side * 15 : door == 2 ? 97 - n * 7 : 193 + n * 7;
                    AddLight(new(x, y), 22, new Vector3(9, 90, 38) * power);
                    int radius = horizontal ? 3 : 2;
                    for (int i = -radius; i <= radius; i++)
                        IlluminateSlot(x + (horizontal ? i : 0), y + (horizontal ? 0 : i), 0x77ffaf, power);
                }
            }
        }

        void IlluminateSlot(int x, int y, int colour, float power)
        {
            int i = y * Width + x;
            if (game.Debris.Blood[i].Red != 0 && game.Tick >= game.Debris.Blood[i].Tick) power *= 0.35f;
            Frame[i] = Blend(Frame[i], colour, (int)(power * 256));
        }
    }

    private void DrawSteam(Vent vent)
    {
        // Dissipate before reaching the edge of the field or the scoreboard.
        const int halfWidth = Vent.Width / 2 * Vent.Cell;
        int reach = Math.Min(vent.Y - 82, (Vent.Height - 1) * Vent.Cell);
        for (int y = -4; y < reach; y++)
        {
            int row = vent.Y - y;
            int height = Math.Max(0, y);
            float fade = Math.Min(1, (reach - y) / 10f);
            // Feather the source over the depth of the grille. The three
            // streams merge into the simulated plume just above its back lip.
            float rise = Math.Min(1, (y + 5) / 11f);
            rise *= rise * (3 - 2 * rise);
            for (int x = 1; x < 2 * halfWidth; x++)
            {
                int k = height / Vent.Cell * Vent.Width + x / Vent.Cell;
                float u = x % Vent.Cell / (float)Vent.Cell, v = height % Vent.Cell / (float)Vent.Cell;
                float a = float.Lerp(vent.Density(k), vent.Density(k + 1), u);
                float b = float.Lerp(vent.Density(k + Vent.Width), vent.Density(k + Vent.Width + 1), u);
                int dx = x - halfWidth;
                float density = float.Lerp(a, b, v);
                float edge = Math.Min(1, (halfWidth - Math.Abs(dx)) / 9f);
                density *= edge * edge * (3 - 2 * edge);
                if (y < 6)
                {
                    float slot = (Math.Abs(dx) % 4) switch { 0 => 1, 2 => 0.15f, _ => 0.55f };
                    density *= rise * float.Lerp(slot, 1, rise);
                }
                int alpha = (int)(150 * fade * density);
                if (alpha < 2) continue;
                int i = row * Width + vent.X + dx;
                int steam = LitPixel(0x8795a8, m_dynamicLight[i] * 1.6f);
                m_scenery[i] = Blend(m_scenery[i], steam, alpha);
            }
        }
    }
}
