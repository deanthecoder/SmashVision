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

internal struct Fragment
{
    public Kind Source;
    public FragmentType Type;
    public bool HeavyDrop;
    public Vector2 Floor, Velocity;
    public float Height, Lift;
    public int Seed, Age, Lifetime;

    public readonly Vector2 Position => Floor - new Vector2(0, Height);
}
