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

internal sealed partial class ArenaDebris
{
    public readonly List<Fragment> Pieces = new(1024);
    public const int WallFlashTicks = 4;
    public readonly List<(Shot Shot, Vector2 Contact, int Tick)> WallHits = new(16);
    public readonly (int Tick, byte Red)[] Blood = new (int, byte)[Screen.Width * Screen.Height];
    private int m_seed;

    public void Clear()
    {
        Pieces.Clear();
        WallHits.Clear();
        Array.Clear(Damage);
        m_dents.Clear();
        TornPanels = 0;
        Arcs.Clear();
        Array.Clear(Blood);
        m_seed = 0;
    }

    // Keep visual variation independent of the wave and item random sequence.
    private float Noise() => (float)ParticleNoise.RandomUnit(++m_seed);

    public void PoolBlood(Vector2 centre, int start)
    {
        // Schedule the spread once. Each patch starts drying when the blood reaches it.
        int seed = start + (int)centre.X + (int)centre.Y * Screen.Width;
        float phase = (float)ParticleNoise.RandomUnit(seed) * MathF.Tau;
        for (int v = -15; v <= 15; v++)
        for (int u = -28; u <= 28; u++)
        {
            int x = (int)centre.X + u, y = (int)centre.Y + v;
            if (!Screen.IsFloor(x, y)) continue;

            // Foreshorten the pool and let the leading edge advance unevenly.
            float dx = u / 20f, dy = v / 10f;
            float flow = 1 + 0.17f * MathF.Sin(phase + u * 0.24f + v * 0.31f)
                           + 0.12f * MathF.Cos(phase - u * 0.53f + v * 0.22f)
                           + 0.10f * MathF.Sin(u * 0.34f + v * 0.96f - phase);
            int index = y * Screen.Width + x;
            float grain = (float)ParticleNoise.RandomUnit(index + start);
            float distance = (dx * dx + dy * dy) * (flow + 0.14f * (grain - 0.5f));
            if (distance > 1) continue;

            // Squared distance slows the spread as the pool grows. Keep existing spatter visible.
            ref var stain = ref Blood[index];
            int arrival = start + (int)(distance * 210);
            if (stain.Red == 0 || stain.Tick > arrival)
                stain = (arrival, (byte)(68 + 34 * grain + 28 * distance + (grain > 0.93f && v < 0 ? 36 : 0)));
        }
    }

    public void Hit(Enemy enemy, Vector2 incoming, Vector2 contact, bool destroyed, bool smartBomb = false)
    {
        var direction = incoming.LengthSquared() > 0 ? Vector2.Normalize(incoming) : Vector2.Zero;
        bool boss = enemy.Type == Kind.Boss;
        float depth = enemy.Type switch
        {
            Kind.Boss => 56, Kind.Tank or Kind.Heavy => 14, Kind.Mine => 5, _ => 10
        };
        var offset = contact - enemy.Position;
        if (boss && !enemy.ArmAt(offset, 2))
        {
            // The head is narrower than the chassis. A hit near a corner of the
            // collision rectangle should still start on the visible body.
            offset.Y = Math.Clamp(offset.Y, -51, 50);
            float width = offset.Y < -37 ? 10 : 29;
            offset.X = Math.Clamp(offset.X, -width, width);
        }
        else if (!boss && offset.LengthSquared() > depth * depth)
            offset = Vector2.Normalize(offset) * depth;

        var origin = enemy.Position + offset;
        float ground = Math.Min(Screen.Bottom, enemy.Position.Y + depth);
        bool organic = enemy.Type is Kind.Grunt or Kind.Heavy or Kind.Gunner ||
                       boss && (offset.Y < 3 || destroyed);
        bool mechanical = enemy.Type is Kind.Tank or Kind.Mine or Kind.Wall or Kind.Gunner or Kind.Swarm ||
                          boss && (offset.Y > -36 || destroyed);

        if (organic)
        {
            if (smartBomb) BloodSpray(enemy, ground);
            float speed = smartBomb ? 1.85f : 1;
            Scatter(enemy.Type, FragmentType.Blood, origin, ground, direction, smartBomb ? 45 : destroyed ? 27 : 14, speed);
            Scatter(enemy.Type, FragmentType.Flesh, origin, ground, direction, smartBomb ? 8 : destroyed ? 5 : 2, speed);
        }
        if (mechanical)
        {
            bool large = destroyed && enemy.Type != Kind.Swarm;
            Scatter(enemy.Type, FragmentType.Metal, origin, ground, direction, large ? 9 : 4);
            Scatter(enemy.Type, FragmentType.Spark, origin, ground, direction, large ? 18 : 9);
        }
    }

    private void BloodSpray(Enemy enemy, float ground)
    {
        // Keep the original fragments on their own random sequence. Each jet breaks
        // up into a thick splash near the body and finer, faster drops further out.
        int seed = enemy.Seed * 397;
        float RandomUnit() => (float)ParticleNoise.RandomUnit(++seed);
        float phase = RandomUnit() * MathF.Tau;
        for (int jet = 0; jet < 9; jet++)
        {
            float angle = phase + (jet + RandomUnit() * 0.7f) * MathF.Tau / 9;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.76f);
            float speed = 2.4f + RandomUnit() * 2.6f;
            float lift = 0.7f + RandomUnit() * 1.9f;
            const int dropsPerJet = 15;
            for (int i = 0; i < dropsPerJet; i++)
            {
                float reach = (i + RandomUnit()) / dropsPerJet;
                var scatter = new Vector2(RandomUnit() - 0.5f, RandomUnit() - 0.5f);
                Pieces.Add(new Fragment
                {
                    Source = enemy.Type, Type = FragmentType.Blood, Seed = seed, HeavyDrop = i < dropsPerJet * 3 / 5,
                    Floor = new Vector2(enemy.Position.X, ground),
                    Height = Math.Max(0, ground - enemy.Position.Y),
                    Velocity = direction * (reach * speed) + scatter,
                    Lift = lift * (0.6f + 0.6f * reach) + RandomUnit() * 0.65f,
                    Lifetime = 60
                });
            }
        }
    }

    public void Sparks(Vector2 origin) =>
        Scatter(Kind.Boss, FragmentType.Spark, origin, origin.Y + 32, -Vector2.UnitY, 7);

    public void Rupture(Vector2 chassis, bool initial)
    {
        // Start at the neck, then throw smaller clumps in all directions.
        // Their height above the floor is independent of their flight across it.
        int chunks = initial ? 62 : 11;
        int drops = initial ? 275 : 47;
        for (int i = 0; i < chunks + drops; i++)
        {
            float angle = Noise() * MathF.Tau;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            float speed = (initial ? 5.1f : 3.3f) * (0.12f + Noise());
            bool chunk = i < chunks;
            Pieces.Add(new Fragment
            {
                Source = Kind.Boss, Type = chunk ? FragmentType.Flesh : FragmentType.Blood,
                Seed = m_seed, Floor = chassis + new Vector2(0, 16) + direction * (Noise() * 14),
                Height = 42 + Noise() * 16, Lift = Noise() * 4.4f - 1.75f,
                Velocity = direction * new Vector2(1, 0.74f) * speed,
                Lifetime = 125 + (int)(Noise() * 67)
            });
        }
    }

    private void Scatter(Kind source, FragmentType type, Vector2 origin, float ground, Vector2 direction, int count, float speed = 1)
    {
        bool spark = type == FragmentType.Spark;
        bool drop = type == FragmentType.Blood;
        for (int i = 0; i < count; i++)
        {
            // Blood follows the shot. Hot chips mostly ricochet towards the shooter.
            float along = (spark || type == FragmentType.Metal ? -1 : 1) * (0.55f + Noise() * 1.65f);
            if (i % 4 == 0) along *= -0.55f;
            float angle = Noise() * MathF.Tau;
            var velocity = direction * along + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (0.35f + Noise() * 1.35f);
            velocity.Y *= 0.76f;
            // A few fine drops travel beyond the main splash and reach the walls.
            bool mist = drop && i % 5 == 1;
            Pieces.Add(new Fragment
            {
                Source = source, Type = type, Seed = m_seed,
                Floor = new Vector2(origin.X, ground),
                Height = Math.Max(0, ground - origin.Y),
                Velocity = velocity * (spark ? 1.55f : mist ? 2.3f : speed),
                Lift = 0.25f + Noise() * (drop && !mist ? 1.65f : 2.5f),
                Lifetime = spark ? 10 + (int)(Noise() * 13) : 120 + (int)(Noise() * 70)
            });
        }
    }

    public void Step(int tick)
    {
        int expired = 0;
        while (expired < WallHits.Count && tick - WallHits[expired].Tick >= WallFlashTicks) expired++;
        if (expired > 0) WallHits.RemoveRange(0, expired);

        int live = 0;
        for (int i = 0; i < Pieces.Count; i++)
        {
            var piece = Pieces[i];
            if (++piece.Age >= piece.Lifetime) continue;
            if (piece.Height > 0 || piece.Lift > 0)
            {
                piece.Floor += piece.Velocity;
                piece.Velocity *= 0.963f;
                piece.Height += piece.Lift;
                piece.Lift -= 0.19f;
                bool organic = piece.Type is FragmentType.Blood or FragmentType.Flesh;
                if (organic && HitWall(piece, tick))
                    continue;
                if (piece.Height <= 0)
                {
                    if (organic) Stain(piece, tick);
                    if (piece.Type == FragmentType.Blood) continue;
                    piece.Height = 0;
                    piece.Lift = piece.Lift < -1.7f ? -piece.Lift * 0.31f : 0;
                    piece.Velocity *= 0.48f;
                }
            }
            if (piece.Type == FragmentType.PanelChip && piece.Height == 0 && piece.Lift == 0)
            {
                DrawChip(piece, Damage, settled: true);
                continue;
            }
            Pieces[live++] = piece;
        }
        Pieces.RemoveRange(live, Pieces.Count - live);
    }

    private bool HitWall(Fragment piece, int tick)
    {
        // Height projects vertically on the far wall and across the narrow
        // side faces. Work in the unprojected room so the marks move with it.
        int x = (int)piece.Floor.X, y = (int)piece.Position.Y;
        int side = x < Screen.Left ? 1 : x > Screen.Right ? -1 : 0;
        if (side != 0 && piece.Velocity.X * side < 0)
        {
            int rise = Math.Clamp((int)(piece.Height * 0.38f), 0, 14);
            x = side > 0 ? Screen.Left - 1 - rise : Screen.Right + 1 + rise;
        }
        else if (piece.Floor.Y < Screen.Top && piece.Velocity.Y < 0)
        {
            side = 0;
            y = Screen.Top - 1 - Math.Clamp((int)piece.Height, 0, 37);
        }
        else return false;

        int seed = piece.Seed * 397;
        float RandomUnit() => (float)ParticleNoise.RandomUnit(seed++);
        bool large = piece.HeavyDrop || piece.Type == FragmentType.Flesh || RandomUnit() < 0.23f;
        byte red = (byte)(95 + RandomUnit() * 60);
        bool onWall = Screen.IsWall(x, y);
        if (onWall) Blood[y * Screen.Width + x] = (tick, red);
        for (int i = 0; i < (large ? 12 : 3); i++)
        {
            float angle = RandomUnit() * MathF.Tau;
            // The outer droplets can catch the jambs even when the centre misses.
            float radius = 1 + RandomUnit() * (i < 8 ? 2.2f : 7);
            int u = x + (int)MathF.Round(MathF.Cos(angle) * radius * (side == 0 ? 1 : 0.6f));
            int v = y + (int)MathF.Round(MathF.Sin(angle) * radius);
            if (Screen.IsWall(u, v)) Blood[v * Screen.Width + u] = (tick, (byte)(red * 0.8f));
        }

        // Schedule a few short runs towards the foot of the wall. Never
        // replace an existing stain with a drop that hasn't arrived yet.
        if (onWall && large && RandomUnit() < 0.45f)
        {
            int length = 3 + (int)(RandomUnit() * (side == 0 ? 10 : 5));
            for (int i = 1; i <= length; i++)
            {
                int u = x + side * i, v = side == 0 ? y + i : y;
                if (!Screen.IsWall(u, v)) break;
                ref var stain = ref Blood[v * Screen.Width + u];
                if (stain.Red == 0) stain = (tick + 5 * i, red);
            }
        }
        return true;
    }

    private void Stain(Fragment piece, int tick)
    {
        // Drag larger drops along their landing direction.
        // Fine mist doesn't leave a visible spot. Chunks leave a second mark on the bounce.
        if (piece.Type == FragmentType.Blood && !piece.HeavyDrop && piece.Seed % 3 == 0) return;
        int size = piece.HeavyDrop || piece.Type == FragmentType.Flesh ? 2 : piece.Seed % 4 == 0 ? 1 : 0;
        var point = piece.Floor;
        for (int i = 0; i <= size; i++)
        {
            int x = (int)point.X, y = (int)point.Y;
            if (!Screen.IsFloor(x, y)) break;
            int index = y * Screen.Width + x;
            byte red = (byte)((piece.HeavyDrop ? 120 : 75) + piece.Seed % 60);
            Blood[index] = (tick, red);
            if (size > 0 && Screen.IsFloor(x + 1, y)) Blood[index + 1] = (tick, (byte)(red * 3 / 4));
            if (size == 2 && Screen.IsFloor(x, y + 1)) Blood[index + Screen.Width] = (tick, (byte)(red / 2));
            point += piece.Velocity * 1.6f;
        }
    }
}
