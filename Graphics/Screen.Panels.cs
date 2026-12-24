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
    private const int Ice = 0x70dcff, Amber = 0xffbb46, Label = 0xb1c1cb;
    private readonly PixelSurface m_panel = new(Width, Height);

    private static void DialogShadow(int[] pixels, int x, int y, int width, int height, int corner = 0)
    {
        // Feather the offset silhouette along the bottom, right and clipped corners.
        const int offset = 4;
        for (int row = 0; row < height + 2 * offset; row++)
        {
            int dy = Math.Max(offset - row, row - offset - height + 1);
            int start = row < height - corner ? width - corner : 0;
            for (int col = start; col < width + 2 * offset; col++)
            {
                int dx = Math.Max(offset - col, col - offset - width + 1);
                float distance = Math.Max(Math.Max(dx, dy), (dx + dy + corner) * 0.7071f);
                float t = Math.Clamp((offset - distance) / (2 * offset), 0, 1);
                ref int pixel = ref pixels[(y + row) * Width + x + col];
                pixel = Blend(pixel, 0, (int)(160 * t * t * (3 - 2 * t)));
            }
        }
    }

    private void Panel(int top, int height, int stripes = 4)
    {
        var p = m_panel;
        for (int i = 0; i < Frame.Length; i++)
            p.Pixels[i] = Blend(Frame[i], 0x02050c, 100);
        DialogShadow(p.Pixels, 66, top, Width - 132, height, 9);
        for (int y = 0; y < height; y++)
        {
            int edge = Math.Min(y, height - y - 1);
            int cut = Math.Max(0, 9 - edge);
            int x = 66 + cut, w = Width - x * 2;
            p.Rect(x, top + y, w, 1, y < 2 ? 0xa1b0bd : 0x495764);
            if (edge < 2) continue;
            int steel = Blend(0x25303b, 0x11161f, y * 256 / height);
            p.Rect(x + 2, top + y, w - 4, 1, steel);
            if (y >= 44 && y < height - 27)
                p.Rect(76, top + y, 248, 1, y % 2 == 0 ? 0x070c14 : 0x0a101b);
        }
        for (int i = 0; i < stripes; i++)
            p.Line(309 - i * 11, top + 34, 317 - i * 11, top + 19, Amber, 5);
        p.Rect(76, top + 42, 248, 2, 0x05080e);
        p.Rect(76, top + height - 27, 248, 1, 0x4b5865);
    }

    private void CentreText(string message, int y, int size, int color) =>
        m_panel.Text((Width - PixelFont.Default.MeasureText(message, size).Width + size) / 2, y, message, size, color);

    public static bool? DialogButton(System.Numerics.Vector2 p) =>
        p.Y is < 129 or >= 155 ? null : p.X switch
        {
            >= 85 and < 195 => false,
            >= 205 and < 315 => true,
            _ => null
        };

    public void DrawConfirmation(bool endGame, bool offeringContinue, System.Numerics.Vector2? cursor)
    {
        Panel(75, 112);
        string heading = offeringContinue ? "CONTINUE" : "ABORT GAME";
        m_panel.Text(86, 90, heading, 3, White);
        m_panel.Text(86 + PixelFont.Default.MeasureText(heading, 3).Width, 90, "?", 3, White, font: Punctuation);
        Button(85, offeringContinue ? "YES" : "RESUME", !endGame);
        Button(205, offeringContinue ? "NO" : "QUIT", endGame);
        if (offeringContinue)
        {
            m_panel.Text(93, 170, "3 LIVES / 0 POINTS", 1, Label);
            m_panel.Text(233, 170, "HIGH SCORES", 1, Label);
        }
        else CentreText("Y TO QUIT    ESC TO CANCEL", 170, 1, Label);
        m_panel.Pixels.CopyTo(Frame, 0);
        DrawCursor(cursor);

        void Button(int x, string label, bool active)
        {
            m_panel.Rect(x, 129, 110, 26, active ? Amber : 0x394857);
            m_panel.Rect(x + 1, 130, 108, 24, active ? 0x422b13 : 0x111b27);
            m_panel.Text(x + 56 - PixelFont.Default.MeasureText(label, 2).Width / 2,
                137, label, 2, active ? Amber : Label);
        }
    }

    public void DrawReport(RoundReport report)
    {
        int fade = Fade(report.Ticks, RoundReport.Intro);
        int top = 29 + (256 - fade) / 16;
        Panel(top, 198, report.Final ? 3 : 4);
        var p = m_panel;
        p.Text(85, top + 10, report.Heading, 1, Ice);
        p.Text(84, top + 20, report.Final ? "CIRCUIT CLEAR" : "ROOM CLEAR", 3, White);
        for (int i = 0; i < report.Rows.Length; i++)
        {
            int y = top + 52 + i * 30;
            int age = report.Age(i);
            int count = report.Count(i);
            int color = i == 3 ? Amber : Ice;
            int active = Fade(age, 6);
            string value = i == 2 ? $"{count / 60:00}:{count % 60:00}" : count.ToString();
            int x = 317 - PixelFont.Default.MeasureText(value, 3).Width;
            p.Text(86, y + 3, report.Rows[i].Label, 2, Blend(0x46576b, Label, active));
            p.Text(x, y, value, 3, Blend(0x304253, color, active));
            p.Glow(292, y + 7, 37, 14, color, (byte)(active / 9));
            if (i < 3) p.Rect(85, y + 22, 230, 1, 0x1a2c3b);
        }
        CentreText(!report.Complete ? "FIRE TO SHOW TOTALS" :
            report.Final ? "FIRE FOR HIGH SCORES" : report.UpgradeAvailable ? "FIRE FOR UPGRADE STATION" : "FIRE TO CONTINUE", top + 181, 1, Amber);
        for (int i = 0; i < Frame.Length; i++)
            Frame[i] = Blend(Frame[i], p.Pixels[i], fade);
    }
}
