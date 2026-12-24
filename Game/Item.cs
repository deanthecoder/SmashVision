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

internal sealed record Item(Vector2 Position, Bonus Type, int Expires, int GlintPhase = 0)
{
    public const int Lifetime = 480;
    public static int Duration(Bonus type) => type == Bonus.Chip ? (int)Math.Round(15 * Arena.ArcadeHz) : Lifetime;
}
