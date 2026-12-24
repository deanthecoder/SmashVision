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

namespace SmashTV;

internal sealed partial class Arena
{
    public readonly List<(Enemy Actor, int Start, int Burst)> BombVictims = new(48);

    private void SmartBomb()
    {
        const int damage = 25;
        Shots.RemoveAll(s => s.Hostile);
        Immunity = Math.Max(45, Immunity);

        // Take lethal hits out of play immediately, including targeting and collisions.
        // The boss still uses its own damage stages and destruction sequence.
        int first = BombVictims.Count;
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            var e = Enemies[i];
            if (e.Age < 0) continue;
            if (e.Type == Kind.Boss || e.Health > damage)
            {
                Hit(e, damage);
                continue;
            }
            Enemies.RemoveAt(i);
            BombVictims.Add((e, Tick, 0));
        }

        int count = BombVictims.Count - first;
        if (count == 0) return;
        var centre = Player;
        // Sweep outwards. Compress a large crowd into roughly three quarters of a second.
        BombVictims.Sort(first, count, Comparer<(Enemy Actor, int Start, int Burst)>.Create((a, b) =>
            Vector2.DistanceSquared(a.Actor.Position, centre).CompareTo(Vector2.DistanceSquared(b.Actor.Position, centre))));
        int start = Math.Max(Tick + 10, first == 0 ? 0 : BombVictims[first - 1].Burst + 1);
        float interval = Math.Clamp(40f / count, 1, 3);
        for (int i = 0; i < count; i++)
            BombVictims[first + i] = (BombVictims[first + i].Actor, Tick, start + (int)(i * interval));
    }

    private void UpdateSmartBomb()
    {
        foreach (var (actor, start, burst) in BombVictims)
        {
            int age = Tick - start;
            if (age < 8 && actor.Position != actor.PreviousPosition)
            {
                var velocity = actor.Position - actor.PreviousPosition;
                actor.PreviousPosition = actor.Position;
                var next = actor.Position + velocity * ((8f - age) / (9 - age));
                actor.Position = actor.Gate >= 0 ? next : Confine(next);
            }
            if (Tick == burst - 3) actor.RegisterHit(Tick);
        }
        var nextVictim = BombVictims[0];
        if (Tick < nextVictim.Burst) return;
        BombVictims.RemoveAt(0);
        var e = nextVictim.Actor;
        e.Health = 0;
        Debris.Hit(e, Vector2.Zero, e.Position, destroyed: true, smartBomb: true);
        FinishKill(e);
    }
}
