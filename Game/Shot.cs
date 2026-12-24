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

internal sealed class Shot(Vector2 position, Vector2 velocity, bool hostile, Bonus weapon = Bonus.None)
{
    public Vector2 Position = position, Velocity = velocity;
    public readonly bool Hostile = hostile;
    public readonly Bonus Weapon = weapon;
    public const int GrenadeFlight = 22;
    public const float GrenadePeak = 12.5f;
    public int Bounces, Age, Fuse;
    public bool Deflected;
    public Enemy Target;
    public Vector2 LaunchOffset;

    // The first draw is after one tick of movement. Ease the muzzle correction
    // out over the first part of the flight, reaching the normal arc by its peak.
    public Vector2 ProjectedPosition => Position + LaunchOffset *
        Math.Clamp(1 - (Age - 1) / (Weapon == Bonus.Grenade ? GrenadeFlight / 2f - 1 : 12f), 0, 1);

    public float Height => Weapon == Bonus.Grenade ? GrenadePeak * MathF.Sin(MathF.PI * Age / GrenadeFlight) : 0;
    public readonly HashSet<Enemy> Hits = weapon == Bonus.Nonstop ? new() : null;
}
