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
    private readonly int[] m_scenery = new int[Width * Height];

    internal const int Left = 28, Right = Width - 1 - Left, Top = 50, Bottom = 242;

    // Only the three inward-facing steel panels can receive blood. Leave the
    // white rim, moving doorways and scoreboard housings clear.
    internal static bool IsWall(int x, int y)
    {
        if (x < 13 || x >= Width - 13 || y < 12 || y > Bottom) return false;
        if (x < Left || x > Right) return y is < 97 or >= 167;
        if (y >= Top || (y >= 46 && (x < 140 || x >= 260))) return false;
        return x is < 160 or >= 240 || y < 17;
    }

    private void PrepareScenery()
    {
        // Actors draw into the empty frame while the floor receives the shadows.
        Frame.CopyTo(m_scenery, 0);
        Array.Clear(Frame);
        Array.Clear(m_actorTransparency);
    }

    private void ProjectWalls(Vector2 camera)
    {
        // The floor stays in game coordinates. The raised rim moves opposite the viewer.
        float dx = Math.Clamp((200 - camera.X) * 0.045f, -7, 7);
        float dy = Math.Clamp((145 - camera.Y) * 0.05f, -4, 4);

        for (int y = 0; y < Height; y++)
        {
            float back = Math.Max((Top - y) / (40 - dy), (y - Bottom) / (6 + dy));
            if (back > 0)
                ProjectRow(y, 0, Width, back);
            else
            {
                for (int i = y * Width + Left; i <= y * Width + Right; i++)
                    if (Frame[i] == 0) Frame[i] = m_scenery[i];
                ProjectRow(y, 0, Left, 0);
                ProjectRow(y, Right + 1, Width, 0);
            }
        }

        void ProjectRow(int y, int start, int end, float back)
        {
            for (int x = start; x < end; x++)
            {
                // Inverse projection. Both faces agree on the height along their shared corner.
                float side = Math.Max((Left - x) / (17 - dx), (x - Right) / (17 + dx));
                float height = Math.Min(1, Math.Max(back, side));
                float u = x - dx * height, v = y - dy * height;
                int i = y * Width + x;
                if (Frame[i] == 0 || InFrontOfActors(u, v))
                    Frame[i] = SampleWall(u, v);
            }
        }
    }

    private bool InFrontOfActors(float u, float v)
    {
        // Test in the original artwork's coordinates so the mask moves with the wall.
        int x = (int)MathF.Round(u), y = (int)MathF.Round(v);
        if (m_breached && (uint)y < Top && x is >= 130 and < 270)
            return y < 17 && (m_breach[y * Width + x] >>> 24) != 255;
        if (x < 11 || x >= Width - 11 || y < 10 || y >= 247) return true;
        if (x is >= 153 and < 246 && y >= 243) return true;
        if (x is >= 160 and < 240 && y < 42)
            return y < 17 || Math.Min(x - 162, 237 - x) < m_gatePanels[2].Width;

        if (y is < 84 or >= 167) return false;
        int side = x < Width / 2 ? 0 : 1;
        int column = side == 0 ? x - 15 : 383 - x;
        // The fixed steel jamb overlaps the first two columns of the door.
        if (column < 2) return true;
        var panel = m_gatePanels[side];
        int row = y - 97;
        return column < panel.Width && (uint)row < panel.Height && panel.Pixels[row * panel.Width + column] != 0;
    }

    private int SampleWall(float x, float y)
    {
        // Interpolate between texels so a slow camera move doesn't jump a whole arcade pixel.
        int u = Math.Clamp((int)(x * 256), 0, (Width - 1) * 256 - 1);
        int v = Math.Clamp((int)(y * 256), 0, (Height - 1) * 256 - 1);
        int i = (v >> 8) * Width + (u >> 8);
        int a = Blend(m_scenery[i], m_scenery[i + 1], u & 255);
        int b = Blend(m_scenery[i + Width], m_scenery[i + Width + 1], u & 255);
        return Blend(a, b, v & 255);
    }
}
