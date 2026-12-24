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
    public Bonus FiredWeapon { get; private set; }

    private const int MeterFillTicks = 36;
    private static int FireInterval(Bonus weapon) => weapon switch
    {
        Bonus.Pod or Bonus.Seeker => 3, Bonus.Ricochet => 6, Bonus.Nonstop => 9, _ => 8
    };

    private void CollectWeapon(Bonus weapon)
    {
        int ammo = weapon switch
        {
            Bonus.Spray => 36, Bonus.Pod => 60, Bonus.Grenade => 24,
            Bonus.Ricochet => 48, Bonus.Seeker => 96, _ => 42
        };
        // Count the free opening volleys in each pickup's full firing time.
        int interval = FireInterval(weapon);
        int free = (MeterFillTicks + interval - 1) / interval;
        if (Difficulty == Difficulty.Easy) ammo += ammo / 2;
        int multiplier = Difficulty == Difficulty.Easy ? 3 : Difficulty == Difficulty.Normal ? 2 : 1;
        int volleys = (ammo + free) * multiplier;
        volleys += (volleys * Benefit(Upgrade.Capacity, Rank(Upgrade.Capacity)) + 50) / 100;
        if (Weapon == weapon)
        {
            // Bank the entire pickup without restarting the grace period or reload.
            Ammo += volleys;
        }
        else
        {
            Weapon = weapon;
            Ammo = volleys - free;
            AmmoMeter = 0;
            m_ammoStartsAt = Tick + MeterFillTicks;
            Reload = 0;
        }
        m_ammoCapacity = Ammo;
    }

    private void Shoot()
    {
        Play(Weapon switch
        {
            Bonus.Spray => "spray",
            Bonus.Pod => "pod",
            Bonus.Nonstop => "pierce",
            Bonus.Ricochet => "ricochet",
            Bonus.Seeker => "seeker",
            Bonus.Grenade => "grenade",
            _ => "discharge"
        }, Player.X);
        // Carry fractional ticks between shots so even a three-tick weapon benefits.
        int rate = 100 + Benefit(Upgrade.FireRate, Rank(Upgrade.FireRate));
        int interval = FireInterval(Weapon) * 100 + m_reloadRemainder;
        Reload = interval / rate;
        m_reloadRemainder = interval % rate;
        FiredWeapon = Weapon;
        // A barrel can extend through a wall at point-blank range. Start bank shots
        // at the player's centre so they always cross the wall from inside.
        var origin = Weapon == Bonus.Ricochet ? Player :
            Player + Aim * (Weapon == Bonus.Grenade ? 4.5f : 9) - new Vector2(0, 3);
        int first = Shots.Count;
        FireWeapon(origin, Aim, Weapon);

        // Keep collision on the arena plane. All pellets leave the same barrel,
        // including the last volley before the weapon switches back to the rifle.
        var tip = new Vector2(MathF.Round(Player.X), MathF.Round(Player.Y)) + Screen.MuzzleOffset(Aim, Weapon);
        for (int i = first; i < Shots.Count; i++)
            Shots[i].LaunchOffset = tip - origin - Shots[i].Velocity * 0.5f;

        if (Ammo > 0 && Tick >= m_ammoStartsAt && --Ammo == 0) Weapon = Bonus.None;
    }

    // The cabinet uses separate X and Y velocities. Preserve free mouse aim
    // between the eight stick directions, including faster diagonals.
    private static Vector2 Components(Vector2 aim) =>
        aim / Math.Max(Math.Abs(aim.X), Math.Abs(aim.Y));

    private void FireWeapon(Vector2 muzzle, Vector2 aim, Bonus weapon)
    {
        var axis = Components(aim);
        switch (weapon)
        {
            case Bonus.Ricochet:
                Shots.Add(new(muzzle, aim * 6.5f, false, weapon) { Bounces = 3 });
                break;
            case Bonus.Seeker:
                Shots.Add(new(muzzle, aim * 3.5f, false, weapon));
                break;
            case Bonus.Pod:
                // A short-lived stream of green bubbles, each with a different spread.
                var velocity = new Vector2(PodSpeed(aim.X, 3), PodSpeed(aim.Y, 2.5f));
                Shots.Add(new(muzzle, velocity, false, weapon) { Fuse = 2 * m_random.Next(5, 19) });
                break;
            case Bonus.Grenade:
                Shots.Add(new(muzzle, aim * new Vector2(2.6f, 2.2f), false, weapon) { Fuse = Shot.GrenadeFlight });
                break;
            case Bonus.Nonstop:
                Shots.Add(new(muzzle, axis * new Vector2(4, 3.5f), false, weapon));
                break;
            default:
                Shots.Add(new(muzzle, axis * 7.125f, false, weapon));
                if (weapon == Bonus.Spray)
                {
                    float angle = (Heading(aim, 8) & 1) == 0 ? MathF.Atan(0.5f) : MathF.Atan(1f / 3);
                    Shots.Add(new(muzzle, Components(Rotate(aim, angle)) * 7.125f, false, weapon));
                    Shots.Add(new(muzzle, Components(Rotate(aim, -angle)) * 7.125f, false, weapon));
                }
                break;
        }
    }

    private float PodSpeed(float component, float maximum)
    {
        float random = m_random.NextSingle();
        if (Math.Abs(component) < 0.38f) return random * 2 - 1;
        return MathF.CopySign(Math.Abs(component) > 0.924f
            ? 1.5f + random * (maximum - 1.5f) : 0.5f + random * 2, component);
    }

    private void UpdateShots()
    {
        for (int i = Shots.Count - 1; i >= 0; i--)
        {
            var shot = Shots[i];
            shot.Age++;
            if (shot.Weapon == Bonus.Seeker) SteerSeeker(shot);
            shot.Position += shot.Velocity;
            var p = shot.Position;
            bool wallX = p.X < 24 || p.X > 376;
            bool wallY = p.Y < 42 || p.Y > 243;
            bool remove = wallX || wallY;
            if (remove && shot.Weapon is not (Bonus.Ricochet or Bonus.Grenade))
            {
                var normal = wallX ? (p.X < 24 ? Vector2.UnitX : -Vector2.UnitX)
                    : (p.Y < 42 ? Vector2.UnitY : -Vector2.UnitY);
                HitSteel(shot.ProjectedPosition, normal);
            }
            if (shot.Weapon == Bonus.Ricochet)
            {
                remove = FinishRicochet(shot) || Strike(shot);
            }
            else if (shot.Hostile)
            {
                if (remove && shot.Bounces > 0)
                {
                    if (wallX) shot.Velocity.X *= -1;
                    if (wallY) shot.Velocity.Y *= -1;
                    shot.Position = Vector2.Clamp(p, new(24, 42), new(376, 243));
                    shot.LaunchOffset = Vector2.Zero;
                    shot.Bounces--;
                    remove = false;
                }
                if (Vector2.DistanceSquared(p, Player) < 100)
                {
                    Die();
                    remove = true;
                }
            }
            else if (shot.Weapon == Bonus.Grenade)
            {
                // Catch point-blank targets on launch and check again as the arc descends.
                if (wallX) shot.Velocity.X = 0;
                if (wallY) shot.Velocity.Y = 0;
                shot.Position = Vector2.Clamp(p, new(24, 42), new(376, 243));
                bool airborne = shot.Age > 2 && shot.Age < Shot.GrenadeFlight - 7;
                remove = shot.Age >= shot.Fuse || p.Y > 243 || Strike(shot, airborne: airborne);
                if (remove) Detonate(shot.Position);
            }
            else
            {
                remove |= Strike(shot);
                if (shot.Weapon == Bonus.Pod && (remove || shot.Age >= shot.Fuse))
                {
                    if (!remove) Strike(shot, 9);
                    Fire.Burst(p, Tick, small: true);
                    remove = true;
                }
            }
            // Keep the last glint after a fast shot hits steel. Explosive rounds
            // already light the wall for the lifetime of the blast.
            if (remove && (wallX || wallY) && shot.Weapon is not (Bonus.Grenade or Bonus.Pod or Bonus.Ricochet))
                Debris.WallHits.Add((shot, shot.ProjectedPosition, Tick));
            if (remove || shot.Age > 420) Shots.RemoveAt(i);
        }
    }

    private void HitSteel(Vector2 point, Vector2 normal)
    {
        // A shot leaving through the open passage has no steel to strike.
        int door = normal.X > 0 ? 0 : normal.X < 0 ? 1 : normal.Y > 0 ? 2 : 3;
        float offset = normal.X == 0 ? point.X - Doors[door].X : point.Y - Doors[door].Y;
        if (Math.Abs(offset) < Opening(door) * (normal.X == 0 ? 3 : 2)) return;
        Debris.WallImpact(point, normal, Tick);
    }

    private bool FinishRicochet(Shot shot)
    {
        var p = shot.Position;
        var contact = Vector2.Clamp(p, new(Screen.Left, Screen.Top), new(Screen.Right, Screen.Bottom));
        // The upper wall steps back between the scoreboards. Reflect off the face we crossed.
        if (p.Y < Screen.BoardBottom && (p.X < Screen.BoardLeft || p.X > Screen.BoardRight))
        {
            var previous = p - shot.Velocity;
            if (previous.Y >= Screen.BoardBottom)
                contact.Y = Screen.BoardBottom;
            else
                contact.X = Math.Clamp(p.X, Screen.BoardLeft, Screen.BoardRight);
        }
        if (contact == p) return false;

        Debris.WallHits.Add((shot, contact, Tick));
        if (contact.X == Screen.Left || contact.X == Screen.Right)
            HitSteel(contact, contact.X == Screen.Left ? Vector2.UnitX : -Vector2.UnitX);
        else if (contact.Y == Screen.Top || contact.Y == Screen.Bottom)
            HitSteel(contact, contact.Y == Screen.Top ? Vector2.UnitY : -Vector2.UnitY);
        else Debris.Sparks(contact);
        if (shot.Bounces == 0) return true;
        Play("bank", contact.X);
        shot.Bounces--;
        if (contact.X != p.X) shot.Velocity.X *= -1;
        if (contact.Y != p.Y) shot.Velocity.Y *= -1;
        // Preserve the unused travel on the far side of the collision.
        shot.Position = contact + (contact - p);
        shot.LaunchOffset = Vector2.Zero;
        return false;
    }

    private bool Strike(Shot shot, int radius = 2, bool airborne = false)
    {
        for (int j = Enemies.Count - 1; j >= 0; j--)
        {
            var enemy = Enemies[j];
            if (airborne && enemy.Type != Boss) continue;
            if (enemy.Type == Boss && (shot.Deflected || BossDeath > 0)) continue;
            if (enemy.Age < 0 || enemy.Gate >= 0 && enemy.Age < 12 ||
                !enemy.Touches(shot.Position, radius)) continue;
            if (shot.Weapon == Bonus.Grenade) return true;
            if (enemy.Type == Boss)
            {
                // Shots first contact the front lip of the tracks, below the gun sprites.
                var local = shot.Position - enemy.Position;
                var gun = Gunners[local.X < 0 ? 0 : 1];
                if (gun.Health > 0 && local.Y >= 15 && Math.Abs(local.X) is >= 8 and <= 33)
                    enemy = gun;
            }
            if (shot.Weapon == Bonus.Nonstop && !shot.Hits.Add(enemy)) continue;
            int damage = enemy.Type == Tank
                ? shot.Weapon switch { Bonus.Nonstop => 20, Bonus.Pod => 5, _ => enemy.DriverGone ? 3 : 2 }
                : shot.Weapon == Bonus.Nonstop ? 3 : enemy.Type == Boss && shot.Weapon == Bonus.Pod ? 2 : 1;
            Hit(enemy, damage, shot);
            if (enemy.Type is Boss or Gunner)
            {
                if (BossEntry > 0) Debris.Sparks(shot.Position);
                if (enemy.Type == Boss && shot.Weapon == Bonus.None)
                {
                    // A glancing round can still catch a grunt as it flies back out.
                    shot.Deflected = true;
                    shot.LaunchOffset = Vector2.Zero;
                    shot.Velocity = Rotate(-shot.Velocity, (m_random.NextSingle() - 0.5f) * 1.4f);
                    return false;
                }
                if (shot.Weapon == Bonus.Nonstop) Fire.Burst(shot.Position, Tick, small: true);
                return true;
            }
            if (shot.Weapon != Bonus.Nonstop) return true;
        }
        return false;
    }

    private void Detonate(Vector2 position)
    {
        const int damage = 6, tankDamage = 10;
        Explode(position);
        for (int j = Enemies.Count - 1; j >= 0; j--)
        {
            var e = Enemies[j];
            if (e.Type == Boss)
                foreach (var gun in Gunners)
                    if (gun.Health > 0 && gun.Touches(position, 36)) Hit(gun, damage, blast: position);
            if (e.Age >= 0 && e.Touches(position, 36)) Hit(e, e.Type == Tank ? tankDamage : damage, blast: position);
        }
    }
}
