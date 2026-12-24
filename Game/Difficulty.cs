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

internal sealed record Difficulty(string Name, int ExtraLives, int GruntModifier,
    int BurstModifier, int SweepDelay, int RingTicks, int HeavyHealth, int TankHealth,
    int BossHealth, int BossGunHealth)
{
    // Normal uses the former Easy waves. SweepDelay includes the tick that fires the shot.
    public static readonly Difficulty Normal = new("NORMAL", 4, -3, -2, 12, 600, 3, 20, 480, 24);
    public static readonly Difficulty Easy = Normal with { Name = "EASY", TankHealth = 12, BossHealth = 360 };
    public static readonly Difficulty Hard = new("HARD", 1, 1, 1, 8, 300, 12, 30, 600, 36);
    public static readonly Difficulty[] Settings = [Easy, Normal, Hard];
    public static Difficulty Default => Easy;

    public bool SpreadWaves => this != Hard;
    public float EnemySpeed => this == Easy ? 0.8f : 1;
    public int MaxGruntLevel => this == Easy ? 4 : 10;
    public int SwarmSize => this == Easy ? 10 : 20;
    public int RespawnImmunity => this == Easy ? 240 : 180;

    // Let the player deal with the opening wall guns before the first tank arrives.
    public int FirstRelease(Wave wave) =>
        this == Easy && wave.Type == Kind.Tank ? Math.Max(180, wave.FirstTick) : wave.FirstTick;

    public int InitialCount(Wave wave)
    {
        if (wave.Type == Kind.Heavy && this == Easy) return Math.Min(2, wave.Initial);
        if (wave.Type != Kind.Grunt || !SpreadWaves) return wave.Initial;
        int initial = Math.Min(WaveLimit(wave), (wave.Initial + 1) / 2);
        return this == Easy ? Math.Min(4, initial) : initial;
    }

    public int WaveLimit(Wave wave)
    {
        if (wave.Type == Kind.Heavy && this == Easy) return Math.Min(3, wave.Limit);
        if (wave.Type != Kind.Grunt) return wave.Limit;
        int limit = wave.Limit + GruntModifier + 1;
        if (SpreadWaves) limit = Math.Max(1, limit * 3 / 5);
        return this == Easy ? Math.Min(9, limit) : limit;
    }

    public int WaveInterval(Wave wave)
    {
        // Give the player time to dodge one bomber's shrapnel before the next arrives.
        if (wave.Type == Kind.Heavy && this == Easy) return Math.Max(90, wave.Interval);
        return wave.Interval + (wave.Type == Kind.Grunt && SpreadWaves ? 12 : 0);
    }
}
