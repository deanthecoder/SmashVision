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

internal sealed class Enemy
{
    public readonly Kind Type;
    public readonly int Seed, MaxHealth;
    public Vector2 Position, PreviousPosition, Facing = Vector2.UnitY;
    public int Age, Attack, Health, Gate = -1;
    public int Heading, TargetHeading, Level, MoveTicks, TurnTicks, WalkTicks, Swing;
    public int LevelTicks;
    public int Turret, Burst, SweepStep, ReverseTicks;
    public bool Sweeping, DriverGone, AlternatePalette;
    public int LostGun = -20, LostLeftArm = -20, LostRightArm = -20;
    public int LostChest = -20, LostHead = -20, LostRibs = -20;
    private int m_lastHit = -20;
    private float m_hitStart;

    // Overlapping hits build from the current intensity, even at high rates of fire.
    public void RegisterHit(int tick)
    {
        m_hitStart = HitIntensity(tick);
        m_lastHit = tick;
    }

    public float HitIntensity(int tick)
    {
        int age = tick - m_lastHit;
        if (age < 2) return float.Lerp(m_hitStart, 1, age * 0.5f);
        if (age >= 8) return 0;
        float t = (8 - age) / 6f;
        return t * t * (3 - 2 * t);
    }

    public Enemy(Kind type, Vector2 position, int seed, Difficulty difficulty = null)
    {
        difficulty ??= Difficulty.Default;
        Type = type;
        Seed = seed;
        Position = PreviousPosition = position;
        Attack = 60 + seed % 70;
        LevelTicks = LevelPeriod(seed);
        MaxHealth = Health = type switch
        {
            Kind.Boss => difficulty.BossHealth,
            Kind.Gunner => difficulty.BossGunHealth,
            Kind.Tank => difficulty.TankHealth,
            Kind.Wall => difficulty == Difficulty.Easy ? 10 : 35,
            Kind.Heavy => difficulty.HeavyHealth,
            _ => 1
        };
    }

    private static readonly int[] s_agePeriods = [80, 150, 90, 110, 140, 210, 250, 50, 70, 125, 45];
    public static int LevelPeriod(int seed) => 2 * s_agePeriods[seed % s_agePeriods.Length];

    // Tread art spans x -32..32 and y -23..57. Allow for the player's feet,
    // leaving the projecting head and shoulders clear for walking behind.
    private static readonly Vector2 s_rear = new(35, 26);
    private static readonly Vector2 s_front = new(35, 60);
    private Vector2 RearLeft => Position - s_rear;
    private Vector2 FrontRight => Position + s_front;
    public int ArmPose => Attack switch { <= 5 => 4, <= 14 => 3, <= 23 => 2, _ => 1 };

    public bool TouchesPlayer(Vector2 player) =>
        Type != Kind.Boss ? Touches(player, 3) :
        player.X > RearLeft.X && player.X < FrontRight.X &&
        player.Y > RearLeft.Y && player.Y < FrontRight.Y;

    public Vector2 SlideAlongTracks(Vector2 previous, Vector2 next, Vector2 previousBoss)
    {
        // Resolve against the face we approached. Keep the other component
        // so diagonal movement slides around corners.
        var rear = previousBoss - s_rear;
        var front = previousBoss + s_front;
        if (previous.X <= rear.X) next.X = RearLeft.X;
        else if (previous.X >= front.X) next.X = FrontRight.X;
        else if (previous.Y <= rear.Y) next.Y = RearLeft.Y;
        else if (previous.Y >= front.Y) next.Y = FrontRight.Y;
        else next.X = previous.X < Position.X ? RearLeft.X : FrontRight.X;
        return next;
    }

    public bool ArmAt(Vector2 offset, float extra = 0)
    {
        if ((offset.X < 0 ? LostLeftArm : LostRightArm) >= 0) return false;
        var (outer, top, bottom) = ArmPose switch
        {
            4 => (52, -56, -16), 3 => (64, -44, -13),
            2 => (61, -45, 6), _ => (54, -44, 16)
        };
        float x = Math.Abs(offset.X);
        return x >= 30 && x < outer + extra && offset.Y > top - extra && offset.Y < bottom + extra;
    }

    public bool Touches(Vector2 point, float extra = 0)
    {
        var delta = point - Position;
        if (Type == Kind.Boss)
        {
            // The arms overhang the tracks. Only projectiles can hit that overhang.
            if (ArmAt(delta, extra)) return true;
            float rear = LostRibs >= 0 ? -23 : LostHead >= 0 ? -47 : -56;
            return Math.Abs(delta.X) < 31 + extra && delta.Y > rear - extra && delta.Y < 54 + extra;
        }
        float radius = Type switch
        {
            Kind.Mine => 6, Kind.Tank or Kind.Wall => 13, Kind.Heavy => 11, Kind.Gunner => 10, _ => 8
        };
        return delta.LengthSquared() <= (radius + extra) * (radius + extra);
    }
}
