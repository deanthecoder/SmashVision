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

internal sealed partial class Arena
{
    public int PlayerSpawned { get; private set; }
    public int BladeFade { get; private set; }
    public int ShieldFade { get; private set; }
    public const int PowerFadeTicks = 9;

    public int DisplayedScore { get; private set; }
    public float DisplayedLives { get; private set; }
    public float DisplayedArmour { get; private set; }
    public int ChipFade { get; private set; }
    public float ScoreGlow { get; private set; }
    public float AmmoMeter { get; private set; }
    public float RoomProgress { get; private set; }

    private int m_nextReaction, m_killCount, m_streakStart;

    private float RoomProgressTarget()
    {
        if (State is Phase.Exit or Phase.Travel) return 1;

        // Count enemies still due as well as those on the floor. A swarm is
        // one release in the room table, but each drone must be cleared.
        int total = 0, remaining = 0;
        foreach (var wave in Room.Waves)
        {
            if (wave.Type is Kind.Wall or Kind.Mine) continue;
            int size = wave.Type == Kind.Swarm ? Difficulty.SwarmSize : 1;
            total += wave.Count * size;
            if (m_time < m_stopSpawning) remaining += m_remaining[(int)wave.Type] * size;
        }
        foreach (var enemy in Enemies)
            if (BlocksExit(enemy)) remaining++;
        foreach (var victim in BombVictims)
            if (BlocksExit(victim.Actor)) remaining++;

        // Finish lighting the last segment when the door actually unlocks.
        return total == 0 ? 0 : 0.95f * (total - remaining) / total;
    }

    private void UpdateDisplay()
    {
        DisplayedLives = Math.Clamp(Lives, DisplayedLives - 1f / 16, DisplayedLives + 1f / 12);
        DisplayedArmour = Math.Clamp(Armour, DisplayedArmour - 0.08f, DisplayedArmour + 0.08f);
        ChipFade = Math.Clamp(ChipFade + (HasChip ? 1 : -1), 0, PowerFadeTicks);
        float ammo = m_ammoCapacity == 0 ? 0 : Ammo / (float)m_ammoCapacity;
        AmmoMeter = Math.Clamp(ammo, AmmoMeter - 0.05f, AmmoMeter + 1f / MeterFillTicks);
        if (!m_demo && Number != 10)
            RoomProgress = Math.Clamp(RoomProgressTarget(), RoomProgress, RoomProgress + 1f / 60);

        // Power timers can be refreshed. Keep their fades continuous on a second pickup.
        static int Approach(int current, int remaining) =>
            Math.Clamp(Math.Min(PowerFadeTicks, remaining), current - 1, current + 1);
        BladeFade = Approach(BladeFade, Blades > 0 ? PowerFadeTicks : 0);
        ShieldFade = Approach(ShieldFade, Immunity);

        int remaining = Score - DisplayedScore;
        ScoreGlow = ScoreGlow < 0.005f ? 0 : ScoreGlow * 0.89f;
        foreach (var transfer in Pickups)
            if (transfer.Item.Type >= Bonus.Key && Tick - transfer.Start == 21) ScoreGlow = 1;
        if (remaining <= 0) return;

        // Catch up quickly even when several awards arrive during the count.
        DisplayedScore += Math.Min(remaining, Math.Max(13, remaining / 5));
        ScoreGlow = Math.Max(ScoreGlow, Math.Min(1, 0.26f + remaining / 1750f));
    }

    private void CountKill()
    {
        if (m_killCount == 0 || Tick - m_streakStart > 55)
        {
            m_killCount = 0;
            m_streakStart = Tick;
        }
        if (++m_killCount < 7) return;
        m_killCount = 0;
        React("roar");
        if (State == Phase.Fighting) Host?.Comment("host-wild");
    }

    private void React(string cue)
    {
        // Leave space between crowd swells, particularly in Gold Rush.
        if (Tick < m_nextReaction || State != Phase.Fighting || m_bossDefeated) return;
        m_nextReaction = Tick + 360;
        Play(cue);
    }
}
