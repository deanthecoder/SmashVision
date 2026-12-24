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
#if !BROWSER
using SkiaSharp;
#endif

namespace SmashTV;

internal sealed partial class Screen
{
    private const int CaptionWidth = 164, CaptionHeight = 56, PunchlineX = 97;
    private int[] m_caption;

    private static int[] MakeTagline()
    {
#if BROWSER
        return BrowserGame.Image("tagline", CaptionWidth, CaptionHeight);
#else
        using var bitmap = new SKBitmap(CaptionWidth, CaptionHeight);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(2, 52);
        canvas.RotateDegrees(-14);
        using var face = SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold);
        using var paint = new SKPaint { IsAntialias = true, Typeface = face, TextSize = 12, SubpixelText = true };
        Draw("YOU'RE LIVE.", 0, 93, new SKColor(224, 238, 255));
        Draw("FOR NOW.", 100, 62, new SKColor(255, 163, 69));
        return Array.ConvertAll(bitmap.Pixels, ink => (int)(uint)ink);

        void Draw(string text, float x, float width, SKColor ink)
        {
            paint.Color = ink;
            float advance = 0;
            foreach (char c in text) advance += paint.MeasureText(c.ToString());
            float spacing = (width - advance) / (text.Length - 1);
            foreach (char c in text)
            {
                canvas.DrawText(c.ToString(), x, 0, paint);
                x += paint.MeasureText(c.ToString()) + spacing;
            }
        }
#endif
    }

    private void DrawTagline(PixelSurface p, float age)
    {
        m_caption ??= MakeTagline();
        float lead = Math.Clamp((age + 1) * 2.5f, 0, 1);
        float punchline = Math.Clamp((age + 0.06f) * 18, 0, 1);
        for (int y = 0; y < CaptionHeight; y++)
        for (int x = 0; x < CaptionWidth; x++)
        {
            var ink = m_caption[y * CaptionWidth + x];
            int alpha = ink >>> 24;
            if (alpha == 0) continue;
            ref int pixel = ref p.Pixels[(122 + y) * Width + 42 + x];
            float opacity = x < PunchlineX ? lead : punchline;
            pixel = Blend(pixel, ink, (int)(opacity * alpha));
        }
    }

    private void CopyTitle(int[] pixels, float age)
    {
        // Short, damped kick. Shift the picture underneath the mouse pointer.
        ReadOnlySpan<(int X, int Y)> kick = [(1, 3), (-1, -2), (0, 1), (1, -1), (0, 1)];
        int step = (int)MathF.Floor(age * 35);
        if ((uint)step >= kick.Length)
        {
            pixels.CopyTo(Frame, 0);
            return;
        }
        var (dx, dy) = kick[step];
        for (int y = 0; y < Height; y++)
        {
            int source = Math.Clamp(y - dy, 0, Height - 1) * Width;
            int target = y * Width;
            Array.Copy(pixels, source + Math.Max(0, -dx), Frame, target + Math.Max(0, dx), Width - Math.Abs(dx));
            if (dx > 0) Frame[target] = pixels[source];
            if (dx < 0) Frame[target + Width - 1] = pixels[source + Width - 1];
        }
    }
}
