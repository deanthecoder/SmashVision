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
using static SmashTV.Kind;

namespace SmashTV;

internal sealed partial class Arena
{
    private Bonus NextBonus()
    {
        int n = m_random.Next(24);
        if (n >= 22) return Bonus.Seeker;
        if (n >= 20) return Bonus.Ricochet;
        if (Number == 1)
            return n switch { < 6 => Bonus.Blade, < 9 => Bonus.Spray, < 12 => Bonus.Ring, < 14 => Bonus.Shoes, _ => Bonus.Smart };
        if (Number == 10 && n < 12) return Bonus.Grenade;
        if (Number == 3 && n < 5) return Bonus.Key;
        return n switch
        {
            < 4 => Bonus.Spray, < 7 => Bonus.Nonstop, < 9 => Bonus.Blade, < 12 => Bonus.Grenade,
            < 14 => Bonus.Ring, 14 => Bonus.Pod,
            15 when !m_helperDropped && !Helpers.Exists(static drone => !drone.IsPermanent) => Bonus.Helper,
            16 => Bonus.Shoes,
            17 when m_extraLives < Difficulty.ExtraLives && !Items.Exists(i => i.Type == Bonus.Player) => Bonus.Player,
            _ => Bonus.Smart
        };
    }

    private void Drop(Bonus type)
    {
        // A missed or expired drone still counts as this room's one drop.
        if (type == Bonus.Helper) m_helperDropped = true;
        // Reuse the old prize selection roll to stagger the glints without
        // changing the seeded sequence of drop positions or enemy waves.
        int phase = type == Bonus.GoldStack ? m_random.Next(9) * 16 : Tick;
        var spot = FreeSpot(54);
        Items.Add(new(spot, type, Tick + Item.Duration(type), phase));
        if (type == Bonus.Chip) Play("tallylock", spot.X);
    }

    private void Collect()
    {
        int radius = Benefit(Upgrade.Magnet, Rank(Upgrade.Magnet));
        for (int i = Items.Count - 1; i >= 0; i--)
        {
            var item = Items[i];
            if (Tick >= item.Expires) { Items.RemoveAt(i); continue; }
            if (Vector2.DistanceSquared(Player, item.Position) > radius * radius) continue;
            Items.RemoveAt(i);
            m_roomStats.Pickups++;
            Pickups.Add(new(item, Tick, Player.X < item.Position.X ? 1 : -1));
            bool money = item.Type is Bonus.Cash or Bonus.Gold or Bonus.GoldStack;
            Play(money ? "kaching" : "pickup", Player.X);
            switch (item.Type)
            {
                case Bonus.Ring: Immunity = Difficulty.RingTicks; break;
                case Bonus.Blade: StartBlades(); break;
                case Bonus.Helper:
                    Helpers.Add(new HelperDrone(Player, Aim, Tick));
                    break;
                case Bonus.Shoes: Speed = 720; break;
                case Bonus.Player: Lives++; m_extraLives++; break;
                case Bonus.Chip:
                    HasChip = true;
                    Play("clear", Player.X);
                    Host?.Announce("host-dollar");
                    break;
                case Bonus.Smart:
                    SmartBomb();
                    break;
                case Bonus.Key:
                    Award(15000);
                    break;
                case Bonus.GoldStack:
                case Bonus.Gold:
                    int value = item.Type == Bonus.GoldStack ? 10000 : 2500;
                    m_roomStats.Gold += value;
                    Award(value);
                    React("applause");
                    if (State == Phase.Fighting) Host?.Comment("host-prizes");
                    break;
                case Bonus.Cash:
                    m_roomStats.Cash += 1000;
                    Award(1000);
                    break;
                default:
                    CollectWeapon(item.Type);
                    break;
            }
        }
    }

    private static Vector2 Rotate(Vector2 v, float angle) =>
        Vector2.Transform(v, Matrix3x2.CreateRotation(angle));

    private void FireFan(Vector2 origin, Vector2 direction, int pairs, float spacing, float speed)
    {
        if (Difficulty == Difficulty.Easy) pairs--;
        for (int j = -pairs; j <= pairs; j++)
            Shots.Add(new(origin, Rotate(direction, j * spacing) * (speed * Difficulty.EnemySpeed), true));
    }

    private void Die()
    {
        if (Immunity > 0 || State != Phase.Fighting || BossDeath > 0) return;
        if (Armour > 0)
        {
            Armour--;
            Immunity = 60;
            Play("clatter1", Player.X);
            return;
        }
        State = Phase.Dying;
        if (Number <= 3) m_easeGrunts = true;
        Pickups.Clear();
        Lives--;
        Delay = 75;
        foreach (var helper in Helpers)
            helper.Expires = Math.Min(helper.Expires, Tick + PowerFadeTicks);
        ClearPower();
        Play("playerdeath", Player.X);
        if (Lives > 0) Host?.Comment("host-showbiz");
        const int frameTicks = 3;
        Impacts.Add(new(Player, Tick, "PDTH", 24, frameTicks, CastsShadow: true));
        // The torso hits the floor on frame 14, just left of the sprite centre.
        Debris.PoolBlood(Player + new Vector2(-3, 2), Tick + 13 * frameTicks);
    }

    private void Explode(Vector2 position)
    {
        Fire.Burst(position, Tick);
        Play("blast", position.X);
    }

    private void Hit(Enemy e, int damage, Shot shot = null, Vector2? blast = null)
    {
        if (e.Type is Boss or Gunner && (BossEntry > 0 || BossDeath > 0)) return;
        if (e.Type == Boss && shot?.Weapon == Bonus.None && m_random.Next(1000) >= 15)
        {
            Debris.Sparks(shot.Position);
            Play("armour", shot.Position.X);
            return;
        }
        e.Health -= damage;
        e.RegisterHit(Tick);
        if (e.Type == Boss)
        {
            DamageBoss(e, e.Health + damage);
            if (BossDeath > 0) return;
        }
        var direction = shot?.Velocity ?? (e.Position - (blast ?? Player));
        Debris.Hit(e, direction, shot?.Position ?? blast ?? e.Position, e.Health <= 0);
        if (e.Health > 0)
        {
            Play(e.Type is Tank or Wall or Boss or Gunner ? "armour" : "impact", e.Position.X);
            return;
        }
        if ((shot != null || blast.HasValue) && e.Type == Tank && !e.DriverGone)
        {
            e.DriverGone = true;
            e.LostGun = Tick;
            e.Health = 6;
            Explode(e.Position - new Vector2(0, 7));
            return;
        }
        if (e.Type != Gunner) Enemies.Remove(e);
        FinishKill(e);
    }

    private void FinishKill(Enemy e)
    {
        if (e.Type == Gunner) e.LostGun = Tick;
        else FadeEnemy(e);
        if (e.Type != Mine) CountKill();
        if (e.Type != Mine) m_roomStats.Kills++;
        Award(e.Type switch { Wall => 5000, Tank or Gunner => 1000, Heavy => 500, _ => 100 });
        if (e.Type == Grunt)
        {
            Play("squelch0", e.Position.X);
            Impacts.Add(new(e.Position, Tick, "HIT", 2, 3));
        }
        else if (e.Type == Swarm)
        {
            Fire.Burst(e.Position, Tick, small: true);
            Play("impact", e.Position.X);
        }
        else Explode(e.Position);
    }

    private void UpdateEnemies()
    {
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            var e = Enemies[i];
            e.PreviousPosition = e.Position;
            if (e.Type == Boss && BossEntry > 0) continue;
            if (e.Gate >= 0) Gates[e.Gate] = Math.Max(Gates[e.Gate], 30);
            if (++e.Age <= 0) continue;
            if (e.Gate >= 0)
            {
                if (e.Age < 12) continue;
                e.Position += e.Facing * 1.1f;
                if (e.Age >= 33) e.Gate = -1;
                continue;
            }
            Vector2 delta = Player - e.Position;
            float distance = delta.Length();
            var direction = distance > 0 ? delta / distance : Vector2.UnitX;
            if (e.Type is not (Grunt or Tank or Heavy)) e.Facing = direction;
            if (e.Type is Tank or Wall or Boss) e.Attack--;
            switch (e.Type)
            {
                case Grunt:
                    if (CrushedByTank(e)) continue;
                    MoveGrunt(e, direction);
                    break;
                case Heavy:
                    if (UpdateBomber(e, direction))
                    {
                        Enemies.RemoveAt(i);
                        continue;
                    }
                    break;
                case Tank:
                    UpdateTank(e, direction);
                    break;
                case Wall:
                    if (e.Attack <= 0)
                    {
                        e.Attack = 160 + e.Seed % 60;
                        FireFan(e.Position, direction, 1, 0.21f, 1.7f);
                        Play("turretshot", e.Position.X);
                    }
                    break;
                case Swarm:
                    e.Position = Confine(e.Position + Rotate(direction, MathF.Sin(e.Age * 0.078f) * 1.12f) * (1.25f * Difficulty.EnemySpeed));
                    break;
                case Boss:
                    UpdateBoss(e, direction);
                    UpdateGunners(e);
                    break;
            }
            if (Blades > 0 && CutWithBlade(e)) Hit(e, e.Health);
            else if (e.TouchesPlayer(Player))
            {
                if (Immunity > 0 && e.Type != Boss) Hit(e, e.Type == Tank ? e.Health : 3);
                else
                {
                    if (e.Type == Grunt)
                    {
                        e.Facing = direction;
                        e.Swing = 48;
                    }
                    Die();
                }
            }
            if (State == Phase.Dying) break;
        }
    }
}
