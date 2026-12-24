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

internal sealed class UpgradeStation
{
    public static readonly Upgrade[] Options = Enum.GetValues<Upgrade>();
    public readonly string[] Benefits = new string[Options.Length];
    public Upgrade Selected { get; private set; }
    public int Ticks { get; private set; }
    public int InstalledTicks { get; private set; }

    public UpgradeStation(Arena game)
    {
        Selected = Options.First(game.CanUpgrade);
        foreach (var type in Options)
        {
            int rank = game.Rank(type);
            int value = Arena.Benefit(type, Math.Min(rank + 1, Arena.MaxRank(type)));
            Benefits[(int)type] = !game.CanUpgrade(type) ? "MAX" : type switch
            {
                Upgrade.Armour => value == 1 ? "1 HIT" : $"{value} HITS",
                Upgrade.Magnet => $"{value} PX",
                Upgrade.Drones => "1 BOT",
                _ => $"+{value}%"
            };
        }
    }

    public void Select(Arena game, Upgrade type)
    {
        if (InstalledTicks > 0 || Selected == type || !game.CanUpgrade(type)) return;
        Selected = type;
        game.Play("tally");
    }

    public void Move(Arena game, int delta)
    {
        int index = (int)Selected;
        do index = (index + delta + Options.Length) % Options.Length;
        while (!game.CanUpgrade(Options[index]));
        Select(game, Options[index]);
    }

    public void Confirm(Arena game)
    {
        if (Ticks >= 10 && game.Install(Selected)) InstalledTicks = 1;
    }

    public bool Advance(Arena game, bool autoplay)
    {
        Ticks++;
        if (autoplay && Ticks == 65) Confirm(game);
        if (InstalledTicks == 0) return false;
        if (++InstalledTicks == 12) game.Play("upgrade");
        return InstalledTicks >= 36;
    }
}
