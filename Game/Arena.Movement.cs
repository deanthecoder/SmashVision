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
    // Headings start at twelve o'clock and run clockwise.
    private static readonly Vector2[] s_directions =
    [
        new(0,-1), new(1,-1), new(1,0), new(1,1),
        new(0,1), new(-1,1), new(-1,0), new(-1,-1)
    ];
    private static readonly int[] s_seekTimes = [11, 10, 9, 8, 7, 7, 6, 6, 5, 5, 4];

    private static int Heading(Vector2 direction, int steps)
    {
        float turns = MathF.Atan2(direction.X, -direction.Y) / MathF.Tau;
        return ((int)MathF.Round(turns * steps) + steps) % steps;
    }

    private static int Turn(int heading, int target, int steps)
    {
        int difference = (target - heading + steps) % steps;
        if (difference == 0) return heading;
        return (heading + (difference <= steps / 2 ? 1 : -1) + steps) % steps;
    }

    private static Vector2 Drive(int heading, float speed)
    {
        Vector2 velocity = s_directions[heading] * new Vector2(speed, speed - 0.0625f);
        return (heading & 1) == 0 ? velocity : velocity * 0.8f;
    }

    private static int PatrolHeading(Vector2 start, int gate)
    {
        if (gate < 0)
        {
            bool nearSide = Math.Abs(start.X - 200) > 2.4f * Math.Abs(start.Y - 162);
            gate = nearSide ? (start.X < 200 ? 0 : 1) : (start.Y < 162 ? 2 : 3);
        }
        return gate switch { 0 => 0, 2 => 2, 1 => 4, _ => 6 };
    }

    private bool UpdateBomber(Enemy e, Vector2 direction)
    {
        if (e.MoveTicks > 0)
        {
            // Follow the arena rim, turning at corners rather than walking into a wall.
            float speed = 0.95f * Difficulty.EnemySpeed;
            var next = e.Position + s_directions[e.Heading] * speed;
            if (e.Heading == 0 && next.Y < 96 || e.Heading == 2 && next.X > 362 ||
                e.Heading == 4 && next.Y > 229 || e.Heading == 6 && next.X < 38)
                e.Heading = (e.Heading + 2) % 8;
            e.Facing = e.Position.Y < 95 && e.Heading == 2 ? Vector2.UnitY : s_directions[e.Heading];
            e.Position = Confine(e.Position + e.Facing * speed);
            if (--e.MoveTicks == 0)
            {
                e.Facing = direction;
                e.Attack = 0;
            }
            return false;
        }

        // Face the player once, then commit to the fan.
        if (--e.Attack > -60) return false;
        FireFan(e.Position, e.Facing, 2, 0.53f, 1.8f);
        Debris.Hit(e, Vector2.Zero, e.Position, destroyed: true);
        Explode(e.Position);
        FadeEnemy(e);
        return true;
    }

    private void MoveGrunt(Enemy e, Vector2 direction)
    {
        if (e.Level < Difficulty.MaxGruntLevel && --e.LevelTicks == 0)
        {
            e.Level++;
            e.LevelTicks = Enemy.LevelPeriod(e.Seed);
        }

        // Commit to a heading between decisions. Turn one view at a time while stopped.
        if (e.TurnTicks > 0)
        {
            e.TurnTicks--;
            return;
        }
        if (e.MoveTicks == 0 && e.Heading == e.TargetHeading)
        {
            e.TargetHeading = Heading(direction, 8);
            e.MoveTicks = m_random.Next(1, s_seekTimes[e.Level] + 1);
        }
        if (e.Heading != e.TargetHeading)
        {
            e.Heading = Turn(e.Heading, e.TargetHeading, 8);
            e.Facing = s_directions[e.Heading];
            e.TurnTicks = 2;
            return;
        }

        e.MoveTicks--;
        e.WalkTicks++;
        e.Facing = s_directions[e.Heading];
        var step = Drive(e.Heading, 0.5f + e.Level * 0.125f);
        // Keep a little space between neighbours without steering every grunt at the player.
        foreach (var other in Enemies)
        {
            if (other == e || other.Age < 0 || other.Gate >= 0) continue;
            var away = e.Position - other.Position;
            float distance = away.LengthSquared();
            if (distance < 144) step += away * ((144 - distance) * 0.00032f);
        }
        e.Position = Confine(e.Position + step * Difficulty.EnemySpeed);
    }
}
