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
using System.Runtime.InteropServices;
using DTC.Core.Gaming;
#if !BROWSER
using SkiaSharp;
#endif

namespace SmashTV;

internal sealed partial class Screen
{
    public const double RackTime = 1.3;
    // The slide locks 400 ms into reload.wav.
    private const float StampTime = (float)(RackTime + 0.4);
    private const int SelectorX = 99, SelectorY = 200, SelectorHalfWidth = 89;
    private int[] m_title;

    private static int[] LoadTitle()
    {
#if BROWSER
        return BrowserGame.Image("title", Width, Height);
#else
        // Leave the menu space on the left intact, cropping the far right shoulder.
        using var source = SKBitmap.Decode(Artwork.PathFor("SmashVision.png"));
        using var scaled = source.Resize(new SKImageInfo(420, Height, SKColorType.Bgra8888, SKAlphaType.Opaque),
            SKFilterQuality.High);
        var pixels = new int[Width * Height];
        for (int y = 0; y < Height; y++)
            Marshal.Copy(scaled.GetPixels() + y * scaled.RowBytes, pixels, y * Width, Width);
        return pixels;
#endif
    }

    public static int DifficultyButton(Vector2 point)
    {
        if (Math.Abs(point.Y - SelectorY) > 15 || Math.Abs(point.X - SelectorX) > SelectorHalfWidth) return 0;
        return point.X < SelectorX ? -1 : 1;
    }

    public void DrawTitle(Difficulty setting, Vector2? cursor, float time)
    {
        var p = m_panel;
        m_title ??= LoadTitle();
        m_title.CopyTo(p.Pixels, 0);
        StudioLights(p, time);
        LogoGlint(p, time);
        DrawTagline(p, time - StampTime);
        const int orange = 0xff9c47;
        p.Text(SelectorX - 24, SelectorY - 24, "DIFFICULTY", 1, Label);
        for (int side = -1; side <= 1; side += 2)
            p.Rect(SelectorX - SelectorHalfWidth, SelectorY + side * 14, SelectorHalfWidth * 2, 1, 0x875135);
        int half = PixelFont.Default.MeasureText(setting.Name, 2).Width / 2;
        p.Text(SelectorX - half + 1, SelectorY - 5, setting.Name, 2, White);
        int hover = cursor.HasValue ? DifficultyButton(cursor.Value) : 0;
        for (int side = -1; side <= 1; side += 2)
            Arrow(SelectorX + side * (SelectorHalfWidth - 10), SelectorY, side, hover == side ? White : orange);
        Arrow(SelectorX - 78, 234, 1, orange);
        p.Text(SelectorX - 65, 227, "START GAME", 3, orange);
        CopyTitle(p.Pixels, time - StampTime);
        DrawCursor(cursor);

        void Arrow(int x, int y, int direction, int color)
        {
            for (int i = 0; i < 4; i++)
                p.Rect(x + direction * (3 - i * 2), y - i * 2, 2, i * 4 + 2, color);
        }
    }

    private static void LogoGlint(PixelSurface p, float time)
    {
        // Reflect a narrow studio light off the warm steel and cyan brush strokes.
        float centre = (time % 5.6f - 0.55f) * 205;
        if (centre < -12 || centre > 260) return;
        for (int y = 0; y < 170; y++)
        {
            float band = centre - y * 0.35f;
            for (int x = Math.Max(0, (int)band - 11); x < Math.Min(222, band + 11); x++)
            {
                ref int pixel = ref p.Pixels[y * Width + x];
                int r = (pixel >> 16) & 255, g = (pixel >> 8) & 255, b = pixel & 255;
                int metal = Math.Max(r - b, Math.Min(g, b) - r);
                if (metal <= 50) continue;
                float coverage = 1 - Math.Abs(x - band) / 12;
                pixel = Blend(pixel, 0xfffbea, (int)((metal - 50) * coverage * coverage));
            }
        }
    }

    private static void StudioLights(PixelSurface p, float time)
    {
        // Stagger the banks of lights and camera flashes in the crowd.
        for (int i = 0; i < 3; i++)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(time * 2.6f - i * 1.9f);
            int x = 293 + 49 * i, y = 22 - 9 * i;
            p.Glow(x, y, 38, 42, 0x52caff, (byte)(16 + pulse * 57));
            // The helmet cuts the middle beam short.
            BeamDust(p, x, y, i == 1 ? 20 : 45, pulse, time);
        }

        ReadOnlySpan<(int X, int Y)> flashes = [(283, 66), (390, 47), (275, 81), (379, 54), (396, 29)];
        for (int i = 0; i < flashes.Length; i++)
        {
            float t = (time + i * 1.37f) % (2.9f + i * 0.53f);
            if (t >= 0.33f) continue;
            float flash = MathF.Sin(t * MathF.PI / 0.33f);
            byte intensity = (byte)(flash * flash * 240);
            var (x, y) = flashes[i];
            p.Glow(x, y, 11, 11, 0x86caff, intensity);
            p.Glow(x, y, 16, 2, 0xc7eeff, intensity);
            p.Glow(x, y, 2, 7, 0xc7eeff, intensity);
        }
    }

    private static void BeamDust(PixelSurface p, int lampX, int lampY, int length, float pulse, float time)
    {
        for (int i = 0; i < length; i++)
        {
            int seed = lampX * 397 + 4 * i;
            float Noise(int k) => (float)ParticleNoise.RandomUnit(seed + k);
            float depth = (Noise(0) + time * (2 + 4 * Noise(1)) / length) % 1;
            float fall = depth * length;
            float across = (Noise(2) - 0.5f) * 32 + 5 * MathF.Sin(i + time * 0.8f);
            float x = lampX - fall * 0.54f + across;
            float y = lampY + fall;
            float light = Math.Clamp((14 + 0.14f * fall - Math.Abs(across)) / 6, 0, 1);
            light *= Math.Clamp((x - 267) / 5, 0, 1) * MathF.Sin(depth * MathF.PI);
            float intensity = (65 + 130 * Noise(3)) * (0.75f + 0.25f * pulse) * light;
            // Subpixel centres share the light between adjacent pixels during slow drift.
            SoftEllipse.Draw(Width, Height, x, y, 1.3, 1.3, intensity, p.Pixels,
                static (pixels, index, alpha) => pixels[index] = Blend(pixels[index], 0xd0efff, alpha));
        }
    }
}
