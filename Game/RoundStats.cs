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

internal struct RoundStats
{
    public int Kills, Pickups, Ticks, Points, Cash, Gold;

    public void Add(RoundStats room)
    {
        Kills += room.Kills;
        Pickups += room.Pickups;
        Ticks += room.Ticks;
        Points += room.Points;
        Cash += room.Cash;
        Gold += room.Gold;
    }
}
