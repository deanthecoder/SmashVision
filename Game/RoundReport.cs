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

// Freeze the totals at the doorway. Counting uses the simulation clock so
// pausing or drawing the same frame twice cannot retrigger a sound.
internal sealed class RoundReport
{
    public const int Intro = 15;
    private const int Interval = 35, CountTicks = 27, Hold = 88;
    private int m_age;
    private bool m_skip;
    public readonly bool Final;
    public readonly bool UpgradeAvailable;
    public readonly string Heading;
    public readonly (string Label, int Value)[] Rows;
    public int Ticks => m_age;
    public int Age(int row) => m_age - Intro - row * Interval;
    public int Count(int row, int ago = 0) => (int)((long)Rows[row].Value * Math.Clamp(Age(row) - ago, 0, CountTicks) / CountTicks);
    public bool Complete => Age(Rows.Length - 1) >= CountTicks;

    public RoundReport(Arena game)
    {
        Final = game.FinalRoom;
        UpgradeAvailable = game.HasChip;
        Heading = Final ? "CIRCUIT 1" : $"ROOM {game.Number:00}  /  {game.Room.Name}";
        var stats = game.ReportStats();
        bool prizes = game.Number == 5;
        Rows =
        [
            prizes ? ("CASH", stats.Cash) : ("KILLS", stats.Kills),
            prizes ? ("GOLD", stats.Gold) : ("PICKUPS", stats.Pickups),
            ("TIME", (int)(stats.Ticks / Arena.ArcadeHz)),
            ("POINTS", stats.Points)
        ];
    }

    public void Skip()
    {
        if (Complete) m_skip = true;
        else m_age += CountTicks - Age(Rows.Length - 1);
    }

    public bool Advance(Arena game)
    {
        m_age++;
        for (int i = 0; i < Rows.Length; i++)
        {
            int age = Age(i);
            if (age == CountTicks) game.Play("tallylock");
            else if (age > 0 && age < CountTicks && age % 5 == 0 &&
                     Count(i) != Count(i, 5))
                game.Play("tally");
        }
        return m_skip || (!Final && Age(Rows.Length - 1) >= CountTicks + Hold);
    }
}
