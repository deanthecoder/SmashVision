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

/// <summary>
/// One shared field lets overlapping explosions feed the same plume of smoke.
/// The field advances on game ticks, independently of how often we draw it.
/// </summary>
internal sealed class ArenaFire
{
    public const int Cell = 2;
    private const int Lifetime = 158;
    public readonly FireField Field = new(Screen.Width / Cell + 2, Screen.Height / Cell + 2);
    public readonly List<Blast> Blasts = new(32);
    private int m_remaining;
    public readonly List<(Vector2 Position, int Start, int Seed, float Scale)> Fumes = new(64);
    public const int SmokeTicks = 78;

    public float Opacity => Math.Min(1, m_remaining / 28f);

    public void Clear()
    {
        Blasts.Clear();
        Fumes.Clear();
        Field.Clear();
        m_remaining = 0;
    }

    public void Burst(Vector2 position, int tick, bool small = false, int delay = 0)
    {
        Blasts.Add(new(position, tick + delay, small));
        if (delay == 0) Ignite(position, small);
    }

    public void Step(int tick)
    {
        if (m_remaining > 0)
        {
            Field.Step(-0.065f);
            if (--m_remaining == 0) Field.Clear();
        }

        for (int i = Blasts.Count - 1; i >= 0; i--)
        {
            var blast = Blasts[i];
            int age = tick - blast.Start;
            if (age == 0) Ignite(blast.Position, blast.Small);
            if (age >= blast.Duration) Blasts.RemoveAt(i);
        }
    }

    public void SmokeDamage(List<Enemy> enemies, int tick)
    {
        // Retain each emission point so moving vehicles leave their smoke behind.
        for (int i = Fumes.Count - 1; i >= 0; i--)
            if (tick - Fumes[i].Start >= SmokeTicks) Fumes.RemoveAt(i);

        foreach (var e in enemies)
        {
            if (e.Age < 0 || e.Gate >= 0 && e.Age < 12) continue;
            if (e.Type is not (Kind.Boss or Kind.Tank or Kind.Wall)) continue;
            int max = e.MaxHealth;
            if (e.Health >= max) continue;
            float damage = e.DriverGone ? 1 : 1 - (float)e.Health / max;
            int seed = tick + e.Seed;
            if (seed % (17 - (int)(damage * 13)) != 0) continue;
            float size = 0.56f + damage * 0.46f;
            if (e.Type == Kind.Boss)
            {
                Fumes.Add((e.Position + new Vector2(-28, -23), tick, seed, size * 1.25f));
                if (e.LostRightArm >= 0) Fumes.Add((e.Position + new Vector2(28, -24), tick, seed + 73, size));
            }
            else
                Fumes.Add((e.Position - new Vector2(0, 9), tick, seed, size));
        }
    }

    private void Ignite(Vector2 position, bool small)
    {
        m_remaining = Lifetime;
        float x = 1 + position.X / Cell, y = 1 + position.Y / Cell;
        if (small)
        {
            Field.Ignite(x, y, 3, 0.52f);
            return;
        }

        Field.Ignite(x, y, 7);
        // Break up the outline without disturbing the random sequence used by gameplay.
        int seed = (int)position.X + (int)position.Y * Screen.Width;
        for (int i = 0; i < 4; i++)
        {
            float angle = (i + (float)ParticleNoise.RandomUnit(seed++)) * MathF.PI / 2;
            Field.Ignite(x + 5 * MathF.Cos(angle), y + 4 * MathF.Sin(angle), 3.5f, 0.7f);
        }
    }
}
