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
    public void DrawScores(HighScoreTable scores, Arena game, int ticks)
    {
        const int top = 11;
        Panel(top, 234);
        var p = m_panel;
        string heading = game == null ? "SMASHVISION" :
            $"{(game.State == Phase.Won ? "CIRCUIT CLEAR" : "GAME OVER")}   /   SCORE {game.Score}";
        p.Text(85, top + 10, heading, 1, Ice);
        p.Text(84, top + 20, "HIGH SCORES", 3, White);
        p.Text(85, top + 48, "RANK", 1, Label);
        p.Text(143, top + 48, "NAME", 1, Label);
        p.Text(287, top + 48, "SCORE", 1, Label);
        p.Rect(85, top + 56, 226, 1, 0x243342);

        for (int i = 0; i < scores.Count; i++)
        {
            int y = top + 61 + i * 18;
            var row = scores[i];
            bool selected = i == scores.SelectedRow;
            if (selected)
            {
                p.Rect(77, y - 2, 246, 18, 0x39210f);
                p.Rect(77, y - 2, 2, 18, Amber);
                p.Glow(152, y + 6, 47, 12, Amber, 22);
            }
            LedFont.Draw(p.Pixels, Width, 90, y, LedFont.Glyph((char)('1' + i)), 5,
                selected ? Amber : 0xc75a12, s_lampHalo * 0.6f);
            for (int j = 0; j < row.Initials.Length; j++)
            {
                int x = 132 + j * 16;
                int colour = selected ? 0xffcb66 : LampAmber;
                if (selected && scores.Cursor == j)
                {
                    colour = Blend(Amber, White, (int)(155 + 100 * MathF.Cos(ticks * 0.14f)));
                    p.Rect(x - 1, y + 14, 11, 1, colour);
                }
                LedFont.Draw(p.Pixels, Width, x, y, LedFont.Glyph(row.Initials[j]), 5, colour, s_lampHalo);
            }
            DrawDigits(p.Pixels, 302, y, row.Score, 8, selected ? 0.5f : 0);
        }

        if (scores.IsEditing)
        {
            CentreText("ENTER INITIALS", top + 212, 1, Amber);
            CentreText(scores.Cursor == 2 ? "UP/DOWN LETTER   LEFT BACK   FIRE TO SAVE" :
                "UP/DOWN LETTER   LEFT BACK   FIRE NEXT", top + 222, 1, Label);
        }
        else
            CentreText(game == null ? "FIRE TO RETURN TO TITLE" : game.State == Phase.Over ?
                "FIRE TO CONTINUE    ESC FOR MENU" : "FIRE FOR MENU", top + 218, 1, Amber);
        int fade = Fade(ticks, 15);
        for (int i = 0; i < Frame.Length; i++)
            Frame[i] = Blend(Frame[i], p.Pixels[i], fade);
    }
}
