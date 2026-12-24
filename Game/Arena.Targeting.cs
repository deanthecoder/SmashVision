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
    // The helper can look all around. Seekers only acquire targets within 27° of their course.
    private Enemy NearestTarget(Vector2 origin, Vector2 course = default)
    {
        float nearest = float.MaxValue;
        Enemy target = null;
        float cone = 0.794f * course.LengthSquared();
        void Consider(Enemy enemy)
        {
            var delta = enemy.Position - origin;
            float distance = delta.LengthSquared();
            if (distance >= nearest) return;
            float forward = Vector2.Dot(delta, course);
            if (forward < 0 || forward * forward < cone * distance) return;
            nearest = distance;
            target = enemy;
        }

        foreach (var enemy in Enemies)
        {
            if (enemy.Type == Kind.Mine || enemy.Age < 0 || enemy.Gate >= 0 && enemy.Age < 12) continue;
            if (enemy.Type == Kind.Boss)
            {
                if (BossEntry > 0) continue;
                foreach (var gun in Gunners)
                    if (gun.Health > 0) Consider(gun);
            }
            Consider(enemy);
        }
        return target;
    }

    private void SteerSeeker(Shot shot)
    {
        var target = shot.Target;
        if (target == null || target.Health <= 0 || target.Type != Kind.Gunner && !Enemies.Contains(target))
            shot.Target = target = NearestTarget(shot.Position, shot.Velocity);
        if (target == null || shot.Age <= 3) return;

        // Leave the barrel straight, then curve gently. A missed round can't turn back.
        var delta = target.Position - shot.Position;
        var v = shot.Velocity;
        float forward = Vector2.Dot(v, delta);
        if (forward <= 0)
        {
            shot.Target = null;
            return;
        }
        float angle = MathF.Atan2(v.X * delta.Y - v.Y * delta.X, forward);
        shot.Velocity = Rotate(v, Math.Clamp(angle, -0.055f, 0.055f));
    }
}
