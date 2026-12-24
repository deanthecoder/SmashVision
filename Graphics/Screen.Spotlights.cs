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
    // Project the cone from a fixed overhead rig to the moving pool. The last
    // few rows feather into the elliptical footprint instead of ending on a line.
    private readonly record struct BeamRow(float Centre, float InverseRadius, float Gain)
    {
        public float Light(float x)
        {
            float offset = (x - Centre) * InverseRadius;
            float edge = Math.Max(0, 1 - offset * offset);
            return Gain * edge * edge;
        }
    }

    private void DrawBeam(float rig, Vector2 pool, Span<BeamRow> rows, ReadOnlySpan<BeamRow> previous = default)
    {
        float slope = (pool.X - rig) / (pool.Y + 32);
        float stretch = MathF.Sqrt(1 + slope * slope / 2.1f);
        for (int y = 0; y < Height; y++)
        {
            float centre = rig + slope * (y + 32);
            float depth = (y + 32) / (pool.Y + 32);
            float radius = (6 + 58 * Math.Min(depth, 1)) * stretch;
            float end = Math.Clamp((pool.Y + 37 - y) / 76, 0, 1);
            float gain = Math.Min(1, Math.Min(y / 55f, (Height - y) / 20f)) * end * end * (3 - 2 * end);
            rows[y] = new BeamRow(centre, 1 / radius, gain);
            if (gain == 0) continue;
            // Limit the build-up when both lamps focus on the winner.
            var overlap = previous.IsEmpty ? default : previous[y];
            int left = Math.Max(0, (int)(centre - radius));
            int right = Math.Min(Width - 1, (int)(centre + radius));
            for (int x = left; x <= right; x++)
            {
                float light = rows[y].Light(x) * (1 - 0.65f * overlap.Light(x));
                int index = y * Width + x;
                Frame[index] = LitPixel(Frame[index], new Vector3(10, 16, 23) * light);
            }
        }
    }

    private void DrawSpotlightAir(Arena game)
    {
        Span<BeamRow> left = stackalloc BeamRow[Height], right = stackalloc BeamRow[Height];
        DrawBeam(55, m_leftPool, left);
        DrawBeam(345, m_rightPool, right, left);

        // Dust hangs in the room, independent of the tracking lights. Derive
        // motion from the simulation clock so pausing freezes even the glints.
        float time = (float)(game.Tick / Arena.ArcadeHz);
        for (int i = 0; i < 360; i++)
        {
            float Noise(int k) => (float)ParticleNoise.RandomUnit(i * 5 + k);
            float y = (Noise(0) * Height + time * (2 + 6 * Noise(1))) % Height;
            float x = Noise(2) * Width + 7 * MathF.Sin(i + time * 0.57f) + 3 * MathF.Sin(y * 0.12f + time);
            var origin = new Vector2(x, y);
            var point = origin;
            foreach (var blast in game.Fire.Blasts)
            {
                int age = game.Tick - blast.Start;
                if (blast.Small || age <= 0) continue;
                var delta = origin - blast.Position;
                float push = 1 - delta.LengthSquared() / (64 * 64);
                if (push > 0) point += delta * (push * 0.48f * MathF.Sin(MathF.PI * age / blast.Duration));
            }
            int row = (int)point.Y;
            if ((uint)row >= Height) continue;
            float light = Math.Min(1, left[row].Light(point.X) + right[row].Light(point.X));
            if (light < 0.05f) continue;
            float glint = Math.Max(0, MathF.Sin(time * (1 + Noise(3)) + i));
            float brightness = (42 + 75 * Noise(4) + 75 * glint * glint * glint * glint) * light;
            SoftEllipse.Draw(Width, Height, point.X, point.Y, 1.23, 1.23, brightness, Frame,
                static (pixels, index, alpha) => pixels[index] = Blend(pixels[index], 0xd5edff, alpha));
        }
    }
}
