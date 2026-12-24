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
using DTC.Core.Gaming;

namespace SmashTV;

internal sealed partial class Screen
{
    // Build the fracture once. Both the steel and the actor mask follow the
    // same torn edge as the camera changes the perspective of the rear wall.
    private readonly int[] m_breach = MakeBreach();
    private bool m_breached;

    private static int[] MakeBreach()
    {
        var pixels = new int[Top * Width];
        static float Noise(int seed) => (float)ParticleNoise.RandomUnit(seed) - 0.5f;
        for (int y = 0; y < Top; y++)
        for (int x = 100; x < 300; x++)
        {
            int u = Math.Abs(x - 200);
            int seed = y * Width + x;
            float grain = Noise(seed);
            float jag = 6 * Noise(y / 3 * 99 + x / 4) + 3 * grain;
            float edge = Math.Min(79 - u - Math.Abs(y - 22) * 0.68f,
                Math.Min(y - 7 - 4 * Noise(x / 9), 53 - y)) + jag;
            if (edge < -13) continue;
            int colour;
            if (edge < 0)
            {
                // Scorch halo, snapped plates and bright exposed metal along the lip.
                float seam = Noise((x + y / 2) / 5 + 71 * (y / 4));
                int steel = Blend(0x131217, 0x93949b, (int)(115 + 155 * seam + 59 * grain));
                colour = edge > -5 && seam > -0.19f ? steel : 0x09090e;
                if (edge > -1.5f && grain > 0.26f) colour = 0xff8c37;
                // Reserve full alpha for the opening, so the jagged lip masks the boss.
                pixels[seed] = (Math.Min(254, (int)((edge + 13) * 24)) << 24) | (colour & 0xffffff);
                continue;
            }
            // Receding, blackened layers of broken wall above the factory floor.
            float recess = Math.Min(edge, Math.Max(0, 70 - u - y * 0.35f + 4 * grain));
            int shade = (int)(Math.Clamp(1 - recess / 12, 0, 1) * (119 + 100 * grain));
            colour = Blend(0x040509, 0x4c4041, shade);
            if (y >= 35)
            {
                int deck = u is >= 15 and <= 32 && y % 4 == 0 ? 0x14151a : 0x26282f;
                colour = Blend(colour, deck, (y - 35) * 15);
            }
            pixels[seed] = colour;
        }
        return pixels;
    }

    private void DrawBreach()
    {
        for (int y = 0; y < Top; y++)
        for (int x = 100; x < 300; x++)
        {
            int i = y * Width + x;
            int steel = m_breach[i];
            if (steel != 0) Frame[i] = Blend(Frame[i], steel, (steel >>> 24) + 1);
        }
    }
    private void EyeBeams(Arena game, bool lighting)
    {
        var boss = game.Enemies.Find(e => e.Type == Kind.Boss);
        bool firing = game.LaserTick >= Arena.LaserCharge;
        float strength = firing ? Fade(Arena.LaserEnd - game.LaserTick, 6) / 256f :
            game.LaserTick / (float)Arena.LaserCharge;
        for (int side = -1; side <= 1; side += 2)
        {
            var eye = Arena.Eye(boss, side);
            if (lighting) AddLight(eye, 32, new Vector3(117, 7, 0) * strength);
            else Particle(eye, firing ? 4 : 3, new Vector3(315, 34, 8) * strength, strength);
            for (int d = 1; d < game.BeamLength[(side + 1) / 2]; d++)
            {
                var point = eye + game.LaserDirection * d;
                if (lighting)
                {
                    if (firing && d % 10 == 0) AddLight(point, 22, new Vector3(58, 5, 2) * strength);
                }
                else if (firing)
                    Particle(point, 1.6f, new Vector3(145, 15, 6) * strength, 0.49f * strength);
                else if ((d + game.LaserTick) % 6 < 3)
                    Particle(point, 0.85f, new Vector3(101, 11, 5) * strength, 0);
            }
        }
    }

    private void DrawSocket(int x, int y, int opacity)
    {
        // Look down through the torn collar into the chassis.
        for (int v = -8; v <= 8; v++)
        for (int u = -13; u <= 13; u++)
        {
            float r = u * u / 169f + v * v / 64f + 0.06f * MathF.Sin(u * 3 + v);
            if (r > 1) continue;
            int colour = r > 0.8f ? (v < 0 ? 0x916b5b : 0x351414) :
                r > 0.59f ? 0x4e0906 : 0x100408;
            int i = (y + v) * Width + x + u;
            Frame[i] = Blend(Frame[i] == 0 ? m_scenery[i] : Frame[i], colour, opacity);
        }
    }
}
