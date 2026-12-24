// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

using DTC.Core.Gaming;

namespace SmashTV;

internal sealed partial class Screen
{
    public const int Width = 400, Height = 256;
    public readonly int[] Frame = new int[Width * Height];
    public readonly Artwork Art = new();
    private readonly int[] Floor = new int[Width * Height];

    public Screen()
    {
        SetUpLegsAndGrunts();
        SetUpLighting();
        Art["RIVETED"].Draw(Floor, 0, 0);
        TextureConcrete();
        StampCentrePlate();
    }

    private void TextureConcrete()
    {
        // Bake the wear into the unlit floor once. Broad patches survive the CRT mask
        // without needing high-contrast speckles.
        for (int y = Top; y <= Bottom; y++)
        for (int x = Left; x <= Right; x++)
        {
            if (!IsFloor(x, y)) continue;
            ref int pixel = ref Floor[y * Width + x];
            if ((pixel & 0xffffff) is not (0x313131 or 0x292929 or 0x313129)) continue;

            // The four ramps and octagonal centre plate share the concrete greys.
            int dx = Math.Abs(x - 200), dy = Math.Abs(y - 145);
            if (dx <= 20 && dy >= 42 || dx >= 52 && dy <= 18) continue;
            if (dx <= 31 && dy <= 29 && dx + dy <= 47) continue;

            float wear = 6.5f * Grain(x / 25f, y / 18f) + 5.2f * Grain(x / 9f, y / 7f)
                       + 3.1f * Grain(x / 3.1f, y / 2.4f) + 0.8f * Grain(x, y);
            pixel += (int)MathF.Round(wear) * 0x010101;
        }

        static float Grain(float u, float v)
        {
            static float Sample(int seed) => (float)ParticleNoise.RandomUnit(seed) * 2 - 1;
            int i = (int)u + (int)v * Width;
            u -= (int)u;
            v -= (int)v;
            u *= u * (3 - 2 * u);
            v *= v * (3 - 2 * v);
            return float.Lerp(float.Lerp(Sample(i), Sample(i + 1), u),
                              float.Lerp(Sample(i + Width), Sample(i + Width + 1), u), v);
        }
    }

    private void StampCentrePlate()
    {
        // A shallow impression in the steel, lit and scuffed along with the floor.
        ReadOnlySpan<int> rows = [0x73e7, 0x4888, 0x4888, 0x4888, 0x7087];
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < 15; x++)
        {
            int bit = 1 << (14 - x);
            if ((rows[y] & bit) == 0) continue;
            int i = (142 + y) * Width + 193 + x;
            Floor[i] = Blend(Floor[i], 0, 64);
            if (y == rows.Length - 1 || (rows[y + 1] & bit) == 0)
                Floor[i + Width] = Blend(Floor[i + Width], 0xd9deeb, 10);
        }
    }

    // Smooth arrivals and departures in simulation ticks. Blend uses 256 for opaque.
    private static int Fade(int ticks, int duration)
    {
        float t = Math.Clamp((float)ticks / duration, 0, 1);
        return (int)MathF.Round(256 * t * t * (3 - 2 * t));
    }

    internal static int Blend(int a, int b, int t)
    {
        const int rb = 0xff00ff, g = 0xff00;
        int redBlue = ((a & rb) * (256 - t) + (b & rb) * t) >> 8;
        int green = ((a & g) * (256 - t) + (b & g) * t) >> 8;
        return (255 << 24) | (redBlue & rb) | (green & g);
    }
}
