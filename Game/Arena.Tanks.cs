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
    private bool CrushedByTank(Enemy grunt)
    {
        foreach (var tank in Enemies)
        {
            if (tank.Type != Kind.Tank || tank.Gate >= 0 || !tank.Touches(grunt.Position, 2)) continue;
            // Resolve on the grunt's turn so removing it doesn't skip another actor.
            Debris.Hit(grunt, grunt.Position - tank.Position, grunt.Position, destroyed: true);
            Play("squelch0", grunt.Position.X);
            FadeEnemy(grunt);
            Enemies.Remove(grunt);
            return true;
        }
        return false;
    }

    private static readonly Vector2[] s_cannonVelocity =
    [
        new(0,-1.6f), new(0.7f,-1.6f), new(1.6f,-1.6f), new(1.6f,-0.8f),
        new(1.6f,0), new(1.6f,0.8f), new(1.6f,1.6f), new(0.7f,1.6f),
        new(0,1.6f), new(-0.7f,1.6f), new(-1.6f,1.6f), new(-1.6f,0.8f),
        new(-1.6f,0), new(-1.6f,-0.8f), new(-1.6f,-1.6f), new(-0.7f,-1.6f)
    ];

    private void UpdateTank(Enemy e, Vector2 direction)
    {
        var previous = e.Position;
        DriveTank(e);
        if (e.DriverGone) return;
        if (e.Burst == 0)
        {
            int aim = Heading(direction, 16);
            if (e.Turret != aim)
            {
                if (e.Age % 4 == 0) e.Turret = Turn(e.Turret, aim, 16);
                return;
            }
            if (e.Attack > 0) return;
            // The cabinet decrements before firing.
            e.Sweeping = m_random.Next(2) == 0;
            e.Burst = (e.Sweeping ? m_random.Next(6, 21) : m_random.Next(4, 8)) + Difficulty.BurstModifier - 1;
            if (Difficulty == Difficulty.Easy) e.Burst = Math.Min(6, e.Burst);
            e.SweepStep = 0;
        }
        if (e.Attack > 0) return;

        var shot = s_cannonVelocity[e.Turret];
        var muzzle = e.Position + Vector2.Normalize(shot) * 12 - new Vector2(0, 6);
        // Match the projected muzzle on the sprite without moving the collision point.
        var (sin, cos) = MathF.SinCos(e.Turret * MathF.Tau / 16);
        var tip = e.Position + new Vector2(19 * sin, -14.5f * cos - 8.5f);
        var velocity = (shot + (e.Position - previous)) * Difficulty.EnemySpeed;
        Shots.Add(new(muzzle, velocity, true) { Bounces = 1, LaunchOffset = tip - muzzle });
        Play("turretshot", e.Position.X);
        if (e.Sweeping)
        {
            int turn = e.SweepStep % 8 is 0 or 1 or 6 or 7 ? 1 : -1;
            e.Turret = (e.Turret + turn + 16) % 16;
            e.SweepStep++;
        }
        e.Attack = --e.Burst == 0 ? m_random.Next(45, 96) : e.Sweeping ? Difficulty.SweepDelay : 6;
    }

    // Keep the original straight-line speeds. Equal X/Y components give
    // a true 45-degree path without speeding up on the diagonals.
    private static Vector2 TankDrive(int heading, float speed)
    {
        int direction = heading / 2;
        return (direction & 1) == 0 ? Drive(direction, speed) : Vector2.Normalize(s_directions[direction]) * speed;
    }

    private void DriveTank(Enemy e)
    {
        if (e.TurnTicks > 0)
        {
            e.TurnTicks--;
            return;
        }
        if (e.ReverseTicks > 0)
        {
            e.Position = Confine(e.Position - TankDrive(e.Heading, 0.25f) * Difficulty.EnemySpeed);
            e.ReverseTicks--;
            return;
        }
        if (e.Heading != e.TargetHeading)
        {
            e.Heading = Turn(e.Heading, e.TargetHeading, 16);
            e.TurnTicks = e.Heading == e.TargetHeading ? 20 : 3;
            return;
        }

        var next = e.Position + TankDrive(e.Heading, 1.125f) * Difficulty.EnemySpeed;
        bool blocked = Confine(next) != next ||
            (next.X < 40 && next.X < e.Position.X) || (next.X > 360 && next.X > e.Position.X) ||
            (next.Y < 66 && next.Y < e.Position.Y) || (next.Y > 226 && next.Y > e.Position.Y);
        if (!blocked && e.MoveTicks > 0)
        {
            e.MoveTicks--;
            e.WalkTicks++;
            e.Position = next;
            return;
        }

        e.TurnTicks = 20;
        e.ReverseTicks = blocked ? 15 : 0;
        e.MoveTicks = m_random.Next(25, 51);
        // Odd views are intermediate frames while turning between the eight driving directions.
        if (blocked)
            e.TargetHeading = Heading(new Vector2(200, 145) - e.Position, 8) * 2;
        else
            e.TargetHeading = (e.Heading + m_random.Next(1, 8) * 2) % 16;
    }
}
