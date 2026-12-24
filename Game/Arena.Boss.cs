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
    public const int EntryDuration = 179, LaserCharge = 43, LaserEnd = 72, CollapseDuration = 125;
    public int BossEntry { get; private set; }
    public int BossDeath { get; private set; }
    public int LaserTick { get; private set; }
    public Vector2 LaserDirection { get; private set; }
    public readonly int[] BeamLength = new int[2];
    public bool WallBreached => Number == 10 && (m_bossDefeated || Enemies.Exists(e => e.Type == Kind.Boss));
    public readonly Enemy[] Gunners = new Enemy[2];
    public readonly List<(Vector2 Position, Vector2 Velocity, int Age)> FlyingHeads = new(32);
    private int m_headBurst;

    private void StartBoss()
    {
        var boss = new Enemy(Kind.Boss, new(200, -48), m_random.Next(10000), Difficulty) { Attack = 38 };
        Enemies.Add(boss);
        BossEntry = 1;
        for (int i = 0; i < Gunners.Length; i++)
            Gunners[i] = new Enemy(Kind.Gunner, GunMount(boss, i), i, Difficulty) { Attack = 42 + i * 32, Turret = 8 };
    }

    private static Vector2 GunMount(Enemy boss, int index) =>
        boss.Position + new Vector2(index == 0 ? -19 : 19, 29);

    private void UpdateGunners(Enemy boss)
    {
        for (int i = 0; i < Gunners.Length; i++)
        {
            var gun = Gunners[i];
            gun.Position = GunMount(boss, i);
            if (gun.Health <= 0 || BossEntry > 0) continue;
            int aim = Heading(Player - gun.Position, 16);
            if (boss.Age % 3 == 0) gun.Turret = Turn(gun.Turret, aim, 16);
            if (--gun.Attack > 0 || gun.Turret != aim) continue;

            if (gun.Burst == 0) gun.Burst = Difficulty == Difficulty.Hard ? 5 : 3;
            var velocity = s_cannonVelocity[gun.Turret];
            Shots.Add(new(gun.Position + Vector2.Normalize(velocity) * 12, velocity * Difficulty.EnemySpeed, true));
            Play("turretshot", gun.Position.X);
            gun.Attack = --gun.Burst == 0 ? m_random.Next(100, 146) : Difficulty.SweepDelay;
        }
    }

    private void RollIn()
    {
        var boss = Enemies.Find(e => e.Type == Kind.Boss);
        if (BossEntry == 1) Play("blast");
        if (BossEntry == 35)
        {
            Play("roar");
            Host?.Announce("host-guest");
        }
        if (BossEntry % 3 == 0 && BossEntry < 156)
        {
            int side = BossEntry % 2 == 0 ? 1 : -1;
            int y = 16 + BossEntry * 7 % 31;
            var edge = new Vector2(200 + side * (77 - Math.Abs(y - 22) * 0.68f), y);
            Fire.Fumes.Add((edge, Tick, Tick * 33, 1.25f));
            if (BossEntry < 61 || BossEntry % 15 == 0) Debris.Sparks(edge);
        }
        float t = Math.Clamp((BossEntry - 34) / 115f, 0, 1);
        MoveTracks(boss, new(200, float.Lerp(-48, 145, t * t * (3 - 2 * t))));
        UpdateGunners(boss);
        boss.Age++;
        if (BossEntry++ < EntryDuration) return;
        BossEntry = boss.Age = 0;
    }

    private void MoveTracks(Enemy boss, Vector2 next)
    {
        var previous = boss.Position;
        boss.Position = next;
        if (!boss.TouchesPlayer(Player)) return;
        if (BossEntry == 0) Die();
        else Immunity = Math.Max(Immunity, 80);

        // Resolve the boss's motion in its own coordinate system. If a wall
        // blocks the push, stop the tracks instead of crushing through a shield.
        var pushed = boss.SlideAlongTracks(Player, Player, previous);
        if (Confine(pushed) == pushed) Player = pushed;
        else boss.Position = previous;
    }

    public static Vector2 Eye(Enemy boss, int side) => boss.Position + new Vector2(4 * side, -44);

    private void UpdateBoss(Enemy boss, Vector2 direction)
    {
        // Aiming locks before the shot. The two beams then stay fixed in world space.
        if (boss.LostHead < 0 && boss.Attack <= 0 && LaserTick == 0 && boss.Burst % 3 == 0)
            LaserTick = 1;
        if (LaserTick > 0)
        {
            if (LaserTick == 1) Play("relay", boss.Position.X);
            if (LaserTick <= LaserCharge - 18)
            {
                var aim = Player - Eye(boss, 0);
                LaserDirection = aim.LengthSquared() > 0 ? Vector2.Normalize(aim) : Vector2.UnitY;
                for (int side = -1; side <= 1; side += 2)
                {
                    var eye = Eye(boss, side);
                    int length = 0;
                    var point = eye;
                    while (Screen.IsFloor((int)point.X, (int)point.Y))
                        point = eye + LaserDirection * ++length;
                    BeamLength[(side + 1) / 2] = length;
                }
            }
            if (++LaserTick == LaserCharge) Play("turretshot", boss.Position.X);
            if (LaserTick >= LaserEnd)
            {
                LaserTick = 0;
                boss.Burst++;
                boss.Attack = 35;
            }
            else if (LaserTick >= LaserCharge)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var delta = Player - Eye(boss, side);
                    float along = Math.Clamp(Vector2.Dot(delta, LaserDirection), 0, BeamLength[(side + 1) / 2]);
                    if ((delta - LaserDirection * along).LengthSquared() < 49) Die();
                }
            }
            return;
        }

        // Keep a lane behind the tracks, even below the two scoreboards.
        float speed = (boss.LostHead < 0 ? 0.45f : 0.7f) * Difficulty.EnemySpeed;
        MoveTracks(boss, Vector2.Clamp(boss.Position + direction * speed, new(70,138), new(330,183)));
        if (State == Phase.Dying) return;
        if (boss.Attack > 0) return;
        boss.Burst++;
        boss.Attack = boss.LostHead >= 0 ? 51 : 88;
    }

    private void DamageBoss(Enemy boss, int before)
    {
        if (boss.Health <= 0)
        {
            boss.Health = 0;
            BossDeath = 1;
            m_headBurst = 0;
            LaserTick = 0;
            Play("squelch0", boss.Position.X);
            return;
        }

        // Six equal stages, with a smaller explosion halfway through each one.
        int previous = (boss.MaxHealth - before) * 12 / boss.MaxHealth;
        int step = (boss.MaxHealth - boss.Health) * 12 / boss.MaxHealth;
        if (previous == step) return;

        int stage = step / 2;
        int priorStage = previous / 2;
        if (priorStage < 1 && stage >= 1) boss.LostLeftArm = Tick;
        if (priorStage < 2 && stage >= 2) boss.LostRightArm = Tick;
        if (priorStage < 3 && stage >= 3) boss.LostChest = Tick;
        if (priorStage < 4 && stage >= 4)
        {
            boss.LostHead = Tick;
            LaserTick = 0;
            m_headBurst = 200;
            React("roar");
        }
        if (priorStage < 5 && stage >= 5) boss.LostRibs = Tick;

        bool lostPart = stage != priorStage;
        var offset = lostPart ? stage switch
        {
            5 => new Vector2(0, -10),
            4 => new Vector2(0, -43),
            3 => new Vector2(0, -19),
            2 => new Vector2(35, -25),
            _ => new Vector2(-35, -25)
        } : new Vector2(stage % 2 == 0 ? -22 : 22, before % 59 - 26);
        var centre = boss.Position + offset;
        Explode(centre);
        Debris.Sparks(centre);
        if (!lostPart) return;
        Debris.Hit(boss, offset, centre, destroyed: true);
        for (int i = 1; i <= 4; i++)
            Fire.Burst(centre + Rotate(Vector2.UnitX, i * 2.4f) * 14, Tick, delay: i * 5);
    }

    private void UpdateFlyingHeads()
    {
        // These are pieces of the destruction sequence. The chassis stays vulnerable.
        for (int i = FlyingHeads.Count - 1; i >= 0; i--)
        {
            var (p, velocity, age) = FlyingHeads[i];
            p += velocity;
            if (p.X is < -15 or > 415 || p.Y is < -16 or > 272) FlyingHeads.RemoveAt(i);
            else FlyingHeads[i] = (p, velocity, age + 1);
        }
        if (m_headBurst == 0 || m_headBurst-- % 10 != 0) return;
        var boss = Enemies.Find(e => e.Type == Kind.Boss);
        for (int i = 0; i < 3; i++)
        {
            float angle = (i + m_random.NextSingle()) * MathF.Tau / 3;
            var velocity = Rotate(Vector2.UnitX, angle) * (2.5f + 1.5f * m_random.NextSingle());
            FlyingHeads.Add((Eye(boss, 0), velocity, 0));
        }
    }

    private bool FinishBoss()
    {
        var boss = Enemies.Find(e => e.Type == Kind.Boss);
        if (BossDeath == 1)
        {
            foreach (var e in Enemies)
                if (e != boss) FadeEnemy(e);
            Enemies.RemoveAll(e => e.Type != Kind.Boss);
            Shots.Clear();
        }
        if (BossDeath < 65 && BossDeath % 9 == 1)
        {
            var point = boss.Position + new Vector2(BossDeath % 2 == 0 ? -25 : 25, 45 - BossDeath);
            Explode(point);
        }
        if (BossDeath == 70)
        {
            Play("squelch0", boss.Position.X);
            Play("blast", boss.Position.X);
            Debris.PoolBlood(boss.Position + new Vector2(0, 22), Tick);
        }
        if (BossDeath is >= 70 and <= 88 && BossDeath % 2 == 0)
            Debris.Rupture(boss.Position, BossDeath == 70);
        if (++BossDeath < CollapseDuration) return false;
        BossDeath = 0;
        m_bossDefeated = true;
        m_roomStats.Kills++;
        Award(100000);
        Enemies.Remove(boss);
        Explode(boss.Position);
        return true;
    }
}
