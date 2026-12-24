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
    // Sample only the emissive rows. Blur the column energies along the sign
    // and fall off with distance onto the surrounding steel and concrete.
    private readonly Vector3[] m_displayColumns = new Vector3[Width];
    private static readonly float[] s_spill = Enumerable.Range(0, Height).Select(y =>
    {
        int d = Math.Abs(y - 60);
        if (d >= 80) return 0f;
        float gain = 0.19f * MathF.Exp(-d * d / 1180f) + 0.105f * MathF.Exp(-d * d / 80f);
        if (y is >= 53 and <= 66) gain *= 0.72f;
        // The lower lip shields the floor from most of the display light.
        if (y > 72) gain *= Math.Max(0.1f, 1 - (y - 72) * 0.09f);
        return gain;
    }).ToArray();

    // Narrow lettering leaves room for RICOCHET and three ammo digits.
    private static ReadOnlySpan<byte> PanelLetter(char c) => c switch
    {
        'A' => [6, 9, 9, 15, 9, 9, 9],
        'C' => [3, 4, 4, 4, 4, 4, 3],
        'D' => [14, 9, 9, 9, 9, 9, 14],
        'E' => [7, 4, 4, 6, 4, 4, 7],
        'G' => [7, 8, 8, 11, 9, 9, 7],
        'H' => [9, 9, 9, 15, 9, 9, 9],
        'I' => [1, 1, 1, 1, 1, 1, 1],
        'K' => [9, 9, 10, 12, 10, 9, 9],
        'N' => [9, 9, 13, 15, 11, 9, 9],
        'O' => [6, 9, 9, 9, 9, 9, 6],
        'P' => [14, 9, 9, 14, 8, 8, 8],
        'R' => [14, 9, 9, 14, 10, 9, 9],
        'S' => [7, 8, 8, 6, 1, 1, 14],
        'T' => [7, 2, 2, 2, 2, 2, 2],
        'U' => [9, 9, 9, 9, 9, 9, 6],
        'Y' => [5, 5, 5, 2, 2, 2, 2],
        _ => []
    };

    private static int LetterWidth(char c) => c switch
    {
        'I' => 1, 'C' or 'E' or 'T' or 'Y' => 3, _ => 4
    };

    private static readonly byte[] s_ammoDots =
    [
        6, 9, 9, 9, 9, 9, 6,
        2, 6, 2, 2, 2, 2, 7,
        6, 9, 1, 2, 4, 8, 15,
        14, 1, 1, 6, 1, 1, 14,
        2, 6, 10, 10, 15, 2, 2,
        15, 8, 8, 14, 1, 1, 14,
        6, 8, 8, 14, 9, 9, 6,
        15, 1, 1, 2, 4, 4, 4,
        6, 9, 9, 6, 9, 9, 6,
        6, 9, 9, 7, 1, 1, 6
    ];

    private void DrawLives(Arena game)
    {
        // Keep the hearts stationary above the score as the walls move.
        var heart = Art["LIFE"];
        for (int i = 0; i < game.DisplayedLives; i++)
        {
            const int y = 13;
            int x = 16 + i * (heart.Width + 3);
            int alpha = Fade((int)((game.DisplayedLives - i) * 256), 256);
            heart.Draw(Frame, x + 1, y + 1, tint: Black, opacity: alpha * 3 / 8);
            heart.Draw(Frame, x, y, opacity: alpha * 3 / 4);
        }
        for (int i = 0; i < game.Rank(Upgrade.Armour); i++)
        {
            int amount = (int)(Math.Clamp(game.DisplayedArmour - i, 0, 1) * 256);
            s_armourPip.Draw(Frame, 16 + i * (heart.Width + 3), 22, opacity: 46 + amount * 3 / 5);
        }
        if (game.ChipFade > 0)
            s_chipPip.Draw(Frame, 16 + 3 * (heart.Width + 3), 22, opacity: Fade(game.ChipFade, Arena.PowerFadeTicks));
    }

    private void DrawStatus(Arena game)
    {
        string label = game.Weapon switch
        {
            Bonus.Spray => "SPRAY", Bonus.Pod => "POD", Bonus.Grenade => "GRENADE",
            Bonus.Nonstop => "NONSTOP", Bonus.Ricochet => "RICOCHET", Bonus.Seeker => "SEEKER",
            _ => game.RushTicks > 0 ? "RUSH" : "CIRCUIT"
        };
        bool showAmmo = game.Ammo > 0;
        int ammoDigits = game.Ammo >= 10000 ? 5 : game.Ammo >= 1000 ? 4 : 3;
        if (ammoDigits > 3)
            label = label switch { "RICOCHET" => "RICO", "GRENADE" => "GREN", "NONSTOP" => "AUTO", _ => label };
        if (ammoDigits == 5 && label == "SEEKER") label = "SEEK";
        int number = game.RushTicks > 0 ? (int)Math.Ceiling(game.RushTicks / Arena.ArcadeHz) : 1;
        int digits = number >= 10 ? 2 : 1;
        int columns = -1;
        foreach (char c in label) columns += LetterWidth(c) + 1;

        // Each extra ammo digit takes five columns away from the weapon name.
        int x = showAmmo ? 271 + (48 - ammoDigits * 5 - columns) / 2 * 2 : 318 - (columns + 3 + digits * 6 - 1);
        foreach (char c in label)
        {
            int width = LetterWidth(c);
            LedFont.Draw(Frame, Width, x, 55, PanelLetter(c), width, LampAmber, s_lampHalo);
            x += (width + 1) * 2;
        }
        if (showAmmo)
            DrawDigits(Frame, 359, 55, game.Ammo, ammoDigits, 0.35f, compact: true);
        else
            DrawDigits(Frame, x + 4 + (digits - 1) * 12, 55, number, digits, 0);
    }

    private const int LampAmber = unchecked((int)0xffff911f);
    private static readonly Vector3 s_lampHalo = new(87, 26, 2);

    private static void DrawDigits(int[] pixels, int rightmost, int y, int value, int digits, float glow, bool compact = false)
    {
        int width = compact ? 4 : 5;
        int bright = Blend(LampAmber, 0xffe899, (int)(256 * glow));
        var halo = s_lampHalo * (1 + glow * 0.55f);
        for (int i = 0; i < digits; i++)
        {
            bool dim = i > 0 && value == 0;
            int colour = dim ? unchecked((int)0xff832f09) : bright;
            var rows = compact ? s_ammoDots.AsSpan(value % 10 * 7, 7) : LedFont.Glyph((char)('0' + value % 10));
            LedFont.Draw(pixels, Width, rightmost - i * (width + 1) * 2, y, rows, width, colour, dim ? halo * 0.23f : halo);
            value /= 10;
        }
    }

    private void Spill(int left, int right, float intensity = 1)
    {
        const int margin = 28;
        int start = Math.Max(0, left - margin), end = Math.Min(Width, right + margin);
        var light = m_displayColumns.AsSpan(start, end - start);
        light.Clear();
        for (int x = left; x < right; x++)
        {
            Vector3 sum = default;
            for (int y = 55; y <= 65; y++)
            {
                int c = Frame[y * Width + x];
                if ((c & 255) > 100 || ((c >> 16) & 255) > 160)
                    sum += new Vector3((c >> 16) & 255, (c >> 8) & 255, c & 255);
            }
            light[x - start] = sum * (intensity / 5);
        }

        Vector3 tail = default;
        for (int i = 0; i < light.Length; i++)
            light[i] = tail = Vector3.Lerp(tail, light[i], 0.11f);
        tail = default;
        for (int i = light.Length - 1; i >= 0; i--)
            light[i] = tail = Vector3.Lerp(tail, light[i], 0.11f);

        // The wall, floor and sprites sample the same columns at different heights.
        for (int y = 0; y < Height && s_spill[y] > 0; y++)
        {
            // The steel above the bezel catches more of the amber light.
            float reflection = s_spill[y] * (1 + 0.55f * Math.Clamp((54 - y) / 8f, 0, 1));
            for (int x = start; x < end; x++)
            {
                if (IsFloor(x, y)) continue;
                int index = y * Width + x;
                Frame[index] = LitPixel(Frame[index], m_displayColumns[x] * reflection);
            }
        }
    }
}
