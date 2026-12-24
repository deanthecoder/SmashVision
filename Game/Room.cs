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

internal sealed record Room(string Name, int Right, int Up, int Down, int Mines, params Wave[] Waves)
{
    public bool HasExit(int door) => door switch
    {
        1 => Right > 0,
        2 => Up > 0,
        3 => Down > 0,
        _ => false
    };

    public static readonly Room[] Circuit =
    [
        new("ARENA 1", 2, 0, 0, 0,
            new(Kind.Grunt, 100, 12, 30, 6, 4), new(Kind.Tank, 5, 1, 1320, 90)),
        new("COLLECT POWERUPS!", 0, 3, 6, 3,
            new(Kind.Grunt, 195, 11, 1, 1, Level: 1), new(Kind.Heavy, 6, 3, 50, 160),
            new(Kind.Tank, 5, 1, 1420, 140)),
        new("COLLECT KEYS!", 4, 0, 0, 5,
            new(Kind.Grunt, 335, 25, 1, 8, 16, 2), new(Kind.Heavy, 15, 2, 30, 90, 2),
            new(Kind.Wall, 1, 1, 1, 0, 1), new(Kind.Tank, 5, 1, 1720, 90)),
        new("MEET MR. SHRAPNEL", 5, 0, 8, 5,
            new(Kind.Grunt, 25, 32, 410, 1, Level: 3), new(Kind.Heavy, 30, 7, 40, 5, 7),
            new(Kind.Wall, 2, 2, 1, 0, 2), new(Kind.Tank, 5, 1, 1720, 90)),
        new("GOLD RUSH!", 0, 0, 9, 5,
            new(Kind.Grunt, 455, 20, 120, 4, Level: 6), new(Kind.Heavy, 25, 10, 400, 80),
            new(Kind.Tank, 2, 1, 1800, 140)),
        new("EAT MY SHRAPNEL", 7, 0, 0, 2,
            new(Kind.Grunt, 35, 20, 500, 3, 16, 3), new(Kind.Swarm, 1, 1, 1, 190),
            new(Kind.Heavy, 15, 6, 70, 60, 3), new(Kind.Tank, 5, 1, 1220, 240)),
        new("TOTAL CARNAGE", 0, 8, 0, 3,
            new(Kind.Grunt, 395, 25, 1, 1, 16, 3), new(Kind.Swarm, 1, 1, 1300, 250),
            new(Kind.Heavy, 13, 6, 1, 115, 2), new(Kind.Tank, 5, 1, 1620, 140)),
        new("CROWD CONTROL", 9, 0, 0, 5,
            new(Kind.Grunt, 295, 29, 160, 1, Level: 4), new(Kind.Swarm, 1, 1, 1, 500),
            new(Kind.Heavy, 10, 11, 1, 10, 3), new(Kind.Wall, 2, 2, 1, 0, 2),
            new(Kind.Tank, 13, 1, 700, 40)),
        new("TANK TROUBLE", 10, 0, 0, 4,
            new(Kind.Grunt, 325, 24, 1, 1, Level: 4), new(Kind.Wall, 2, 2, 1, 0, 2),
            new(Kind.Tank, 17, 1, 1, 160), new(Kind.Heavy, 8, 8, 300, 1, 3)),
        new("MUTOID MAN!", 11, 0, 0, 2,
            new(Kind.Boss, 1, 1, 224, 0), new(Kind.Swarm, 1, 1, 20, 45),
            new(Kind.Heavy, 35, 5, 1000, 140))
    ];
}
