// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

namespace SmashTV;

internal sealed record Sprite(int Width, int Height, int AnchorX, int AnchorY, int[] Pixels)
{
    public int Bottom { get; } = Array.FindLastIndex(Pixels, c => c != 0) / Width;
    public int HorizontalAnchor(bool mirror) => mirror ? Width - AnchorX : AnchorX;

    public void Draw(int[] frame, int x, int y, bool mirror = false, bool flip = false, int tint = 0, int opacity = 256, int[] backdrop = null)
    {
        if (opacity == 0) return;
        int left = Math.Max(0, -x), right = Math.Min(Width, Screen.Width - x);
        int bottom = Math.Min(Height, Screen.Height - y);
        for (int v = Math.Max(0, -y); v < bottom; v++)
        {
            int source = (flip ? Height - 1 - v : v) * Width;
            int dest = (y + v) * Screen.Width + x;
            for (int u = left; u < right; u++)
            {
                int pixel = Pixels[source + (mirror ? Width - 1 - u : u)];
                if (pixel == 0) continue;
                if (tint != 0)
                {
                    // Preserve the sprite's shading during hit flashes.
                    pixel = tint > 0
                        ? (255 << 24) | ((pixel & 0xfefefe) >> 1) + ((tint & 0xfefefe) >> 1)
                        : tint;
                }
                ref int target = ref frame[dest + u];
                if (opacity == 256) target = pixel;
                else target = Screen.Blend(target == 0 && backdrop != null ? backdrop[dest + u] : target, pixel, opacity);
            }
        }
    }

    public void At(int[] frame, int x, int y, bool mirror = false, int tint = 0, int opacity = 256) =>
        Draw(frame, x - HorizontalAnchor(mirror), y - AnchorY, mirror, tint: tint, opacity: opacity);

    public void Centre(int[] frame, int x, int y, bool mirror = false, bool flip = false, int tint = 0, int opacity = 256, int[] backdrop = null) =>
        Draw(frame, x - Width / 2, y - Height / 2, mirror, flip, tint, opacity, backdrop);
}
