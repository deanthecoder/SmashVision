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
    private void DrawDoorFog(DoorFog fog)
    {
        const int half = DoorFog.Width / 2 * DoorFog.Cell;
        const int length = (DoorFog.Depth - 1) * DoorFog.Cell;
        for (int depth = 0; depth < length; depth++)
        {
            var centre = fog.Origin + fog.Inward * depth;
            // Start inside the dark doorway, feathering both ends of the current.
            float fade = fog.Opacity * Math.Min(1, depth / 10f) * Math.Min(1, (length - depth) / 38f);
            for (int offset = -half; offset < half; offset++)
            {
                float density = fog.Sample((offset + half) / (float)DoorFog.Cell, depth / (float)DoorFog.Cell);
                if (density < 0.006f) continue;
                var point = centre + fog.Across * offset;
                int x = (int)point.X, y = (int)point.Y;
                if (!IsFloor(x, y) && InFrontOfActors(x, y)) continue;

                float edge = Math.Min(1, (half - Math.Abs(offset)) / 17f);
                int alpha = (int)(360 * density / (1 + 0.7f * density) * fade * edge);
                int i = y * Width + x;
                var light = m_dynamicLight[i] * 1.8f + new Vector3(32, 37, 43) * m_spotlight[i];
                int colour = LitPixel(0x91a2b6, light);
                m_scenery[i] = Blend(m_scenery[i], colour, alpha);
                // Keep silhouettes legible as the player crosses the sill.
                if (Frame[i] != 0) Frame[i] = Blend(Frame[i], colour, alpha / 3);
            }
        }
    }
}
