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
    private const int UpgradeTop = 62, UpgradeHeight = 24;
    private static readonly PixelFont s_symbols = new(4, 5, "+%", [0x44f44, 0x92489]);

    public static Upgrade? UpgradeButton(Vector2 p)
    {
        if (p.X is < 78 or >= 322 || p.Y < UpgradeTop) return null;
        int row = ((int)p.Y - UpgradeTop) / UpgradeHeight;
        return row < UpgradeStation.Options.Length ? UpgradeStation.Options[row] : null;
    }

    private static string UpgradeName(Upgrade type) => type switch
    {
        Upgrade.Armour => "ARMOUR",
        Upgrade.Speed => "MOVE SPEED",
        Upgrade.FireRate => "FIRE RATE",
        Upgrade.Capacity => "AMMO BOOST",
        Upgrade.Magnet => "MAGNET",
        Upgrade.Drones => "DRONE",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    // Each row uses the same glyph whether lit, selected or fully upgraded.
    private static ReadOnlySpan<byte> UpgradeIcon(Upgrade type) => type switch
    {
        Upgrade.Armour => [0x18,0x7e,0x81,0x91,0x99,0x5a,0x3c,0x18],
        Upgrade.Speed => [0,0x88,0xcc,0x66,0x33,0x66,0xcc,0x88],
        Upgrade.FireRate => [0x01,0x07,0x0e,0x5c,0x38,0x74,0xe0,0x40],
        Upgrade.Capacity => [0x42,0xe7,0xe7,0,0xe7,0xe7,0xe7,0xe7],
        Upgrade.Magnet => [0xc3,0xc3,0,0xc3,0xc3,0xe7,0x7e,0x3c],
        Upgrade.Drones => [0x18,0x3c,0x7e,0xdb,0xdb,0x7e,0xa5,0x18],
        _ => []
    };

    public void DrawStation(Arena game, UpgradeStation station, Vector2? cursor)
    {
        Panel(15, 226, 3);
        var p = m_panel;
        bool installed = station.InstalledTicks > 0;
        Art[Bonus.Chip].Draw(p.Pixels, 83, 27);
        p.Glow(92, 36, 23, 20, Amber, 42);
        p.Text(112, 25, installed ? "CHIP INSTALLED" : "1 CHIP AVAILABLE", 1, Label);
        p.Text(112, 36, "UPGRADE STATION", 2, Amber);
        for (int y = 37; y < 46; y += 2)
        for (int x = 113; x < 261; x += 2)
            p.Pixels[y * Width + x] = Blend(p.Pixels[y * Width + x], 0x160c03, 170);

        int pulse = (int)(140 + 54 * MathF.Sin(station.Ticks * 0.12f));
        foreach (var type in UpgradeStation.Options)
        {
            int y = UpgradeTop + (int)type * UpgradeHeight;
            bool selected = station.Selected == type;
            int rank = game.Rank(type);
            bool full = !game.CanUpgrade(type);
            int accent = selected ? installed ? Ice : Amber : full ? 0x537383 : Label;
            if (selected)
            {
                p.Rect(78, y, 244, 23, Blend(0x09111b, accent, 45));
                p.Rect(78, y, 3, 23, accent);
                p.Glow(82, y + 11, 49, 16, accent, 33);
            }
            else p.Rect(83, y + 22, 234, 1, 0x182331);
            var icon = UpgradeIcon(type);
            for (int v = 0; v < icon.Length; v++)
            for (int u = 0; u < 8; u++)
                if ((icon[v] & (128 >> u)) != 0)
                    p.Rect(86 + 2 * u, y + 3 + 2 * v, 2, 2, selected ? accent : 0x66869b);
            p.Text(110, y + 6, UpgradeName(type), 2, selected ? White : accent);
            string benefit = station.Benefits[(int)type];
            BenefitText(255 - benefit.Length * 5, y + 9, benefit, selected ? accent : 0x839aaa);

            for (int i = 0; i < Arena.MaxRank(type); i++)
            {
                int x = 263 + i * 18;
                bool preview = selected && !installed && i == rank;
                int colour = i < rank ? Ice : preview ? Blend(0x301708, Amber, pulse) : 0x202f3d;
                p.Rect(x - 1, y + 5, 16, 12, 0x020509);
                p.Rect(x, y + 6, 14, 10, colour);
                p.Rect(x, y + 6, 14, 1, Blend(colour, White, 53));
                if (i < rank || preview) p.Glow(x + 6, y + 11, 15, 12, colour, 41);
            }
            if (selected && installed)
                p.Glow(80 + station.InstalledTicks * 10, y + 11, 58, 15, Ice, 120);
        }

        string detail = station.Selected switch
        {
            Upgrade.Armour => "ABSORB HITS / REFILLS EACH ROOM AND LIFE",
            Upgrade.Speed => "MOVE FASTER EVEN WITH SPEED BOOST",
            Upgrade.FireRate => "FIRE ALL WEAPONS FASTER",
            Upgrade.Capacity => "MORE AMMO FROM EACH WEAPON PICKUP",
            Upgrade.Magnet => "COLLECT PICKUPS FROM FURTHER AWAY",
            _ => "PERMANENT DRONE FIRES WHEN YOU DO"
        };
        CentreText(detail, 220, 1, White);
        CentreText(installed ? "UPGRADE ONLINE" : "UP / DOWN     FIRE TO INSTALL", 230, 1, installed ? Ice : Amber);
        p.Pixels.CopyTo(Frame, 0);
        DrawCursor(cursor);
    }

    private void BenefitText(int x, int y, string text, int colour)
    {
        m_panel.Text(x, y, text, 1, colour);
        if (text[0] != '+') return;
        m_panel.Text(x, y, "+", 1, colour, font: s_symbols);
        m_panel.Text(x + (text.Length - 1) * 5, y, "%", 1, colour, font: s_symbols);
    }
}
