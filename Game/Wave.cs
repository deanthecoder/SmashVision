// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

namespace SmashTV;

// Both counters in the arcade room table are in passes of the release process.
internal sealed record Wave(Kind Type, int Count, int Limit, int Start, int Rate, int Initial = 0, int Level = 0)
{
    public int FirstTick => (Start - 1) * 3;
    public int Interval => Rate * 3;
}
