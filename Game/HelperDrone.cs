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

internal sealed class HelperDrone
{
    public Vector2 Position, Aim;
    public int Reload, Deployed, Expires;
    public float Orbit;
    public bool IsPermanent => Expires == int.MaxValue;

    public HelperDrone(Vector2 position, Vector2 aim, int tick)
    {
        Expires = tick + 600;
        Deploy(position, aim, tick);
    }

    public void Deploy(Vector2 position, Vector2 aim, int tick)
    {
        Position = position;
        Aim = aim == Vector2.Zero ? Vector2.UnitX : aim;
        Deployed = tick;
        Reload = Arena.PowerFadeTicks;
    }
}
