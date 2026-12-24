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

// Drives the same two sticks as a player. No changes to damage, pickups or spawning.
internal sealed class AttractPlayer
{
    private Vector2 m_move;
    private static readonly Vector2[] s_directions = Enumerable.Range(0, 8)
        .Select(i => Vector2.Transform(Vector2.UnitX, Matrix3x2.CreateRotation(i * MathF.Tau / 8)))
        .ToArray();

    public (Vector2 Move, Vector2 Fire) Controls(Arena game)
    {
        if (game.State == Phase.Exit)
        {
            int door = game.Room.Right != 0 ? 1 : game.Room.Up != 0 ? 2 : 3;
            return (Vector2.Normalize(Arena.Doors[door] - game.Player), Vector2.Zero);
        }
        if (game.State != Phase.Fighting) return default;

        Vector2 aim = default;
        float nearest = float.MaxValue;
        foreach (var enemy in game.Enemies)
        {
            if (enemy.Age < 0 || enemy.Gate >= 0 && enemy.Age < 12) continue;
            if (enemy.Type == Kind.Boss && game.BossEntry > 0) continue;
            var delta = enemy.Position - game.Player;
            float distance = delta.Length();
            float priority = enemy.Type == Kind.Mine || enemy.DriverGone ? distance + 90 : distance;
            if (priority >= nearest) continue;
            nearest = priority;
            // Account for the muzzle being a little higher than the player's centre.
            aim = delta + new Vector2(0, 3);
        }

        if (game.Tick % 5 == 0 || m_move == Vector2.Zero)
            m_move = Steer(game, Goal(game));
        return (m_move, aim == Vector2.Zero ? default : Vector2.Normalize(aim));
    }

    private static Vector2 Goal(Arena game)
    {
        // Sweep the arena between drops. A weapon or shield is worth a longer detour.
        var goal = new Vector2(200 + 100 * MathF.Sin(game.Tick * 0.011f), 153 + 48 * MathF.Sin(game.Tick * 0.022f));
        float best = float.MaxValue;
        foreach (var item in game.Items)
        {
            float distance = Vector2.Distance(game.Player, item.Position);
            if (item.Expires - game.Tick < distance / game.MoveSpeed) continue;
            float cost = item.Type >= Bonus.Cash ? distance + 95 : distance;
            if (item.Type == Bonus.Chip) cost -= 100;
            if (cost >= best) continue;
            best = cost;
            goal = item.Position;
        }
        return goal;
    }

    private Vector2 Steer(Arena game, Vector2 goal)
    {
        float best = float.MaxValue;
        var move = m_move;
        foreach (var direction in s_directions)
        {
            // Prefer a steady course, with room to turn away from the walls.
            var step = direction * game.MoveSpeed;
            var ahead = game.Player + step * 18;
            var end = Arena.Confine(ahead);
            float cost = Vector2.Distance(goal, end) + 3 * Vector2.Distance(ahead, end)
                - 7 * Vector2.Dot(m_move, direction);
            for (int tick = 6; tick <= 18; tick += 6)
            {
                if (game.Immunity > tick + 5) continue;
                var point = Arena.Confine(game.Player + step * tick);
                foreach (var enemy in game.Enemies)
                {
                    if (enemy.Age < 0) continue;
                    float gap = Vector2.Distance(enemy.Position, point);
                    if (enemy.Type is Kind.Tank or Kind.Heavy) gap -= 5;
                    cost += 2 * Math.Max(0, 40 - gap) + 12 * Math.Max(0, 18 - gap);
                }
                foreach (var shot in game.Shots)
                    if (shot.Hostile)
                        cost += 16 * Math.Max(0, 19 - Vector2.Distance(point, shot.Position + shot.Velocity * tick));
            }
            if (cost >= best) continue;
            best = cost;
            move = direction;
        }
        return move;
    }
}
