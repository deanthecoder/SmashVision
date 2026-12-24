// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

using DTC.Core.Gaming;

namespace SmashTV;

internal sealed partial class Screen
{
    private static readonly (int X, int Y)[] s_route =
    [
        (0,0), (0,1), (1,1), (1,0), (2,0), (3,0),
        (1,2), (2,2), (2,1), (3,1), (4,1)
    ];

    private void DrawRoute(Arena game)
    {
        int fade = Fade(game.Tick - game.RoomClearedAt, 14);
        if (game.State == Phase.Travel) fade = fade * Fade(game.Delay, 10) / 256;
        if (fade == 0) return;
        var p = m_panel;
        const int x = 14, y = 188, w = 103, h = 53;
        Frame.CopyTo(p.Pixels, 0);
        DialogShadow(p.Pixels, x, y, w, h);
        p.Rect(x, y, w, h, 0x566573);
        p.Rect(x + 1, y + 1, w - 2, h - 2, 0x09111a);
        int pulse = (int)(160 + 92 * MathF.Sin(game.Tick * 0.14f));
        for (int n = 1; n <= Room.Circuit.Length; n++)
        {
            var room = Room.Circuit[n - 1];
            Link(n, room.Up);
            Link(n, room.Down);
            Link(n, room.Right);
        }
        for (int n = 1; n <= Room.Circuit.Length; n++)
        {
            var (cx, cy) = Centre(n);
            int ink = n == game.Number ? Amber : Available(n) ? Blend(0x337295, Ice, pulse) :
                (game.Visited & (1 << n)) != 0 ? 0x51bb87 : 0x53616f;
            p.Rect(cx - 7, cy - 5, 15, 11, ink);
            p.Rect(cx - 6, cy - 4, 13, 9, n == game.Number ? 0x683911 : 0x0b1721);
            p.Text(cx - (n == 10 ? 5 : 2), cy - 2, n.ToString(), 1, ink);
        }
        for (int v = y; v < y + h + 8; v++)
        for (int u = x; u < x + w + 8; u++)
        {
            int i = v * Width + u;
            Frame[i] = Blend(Frame[i], p.Pixels[i], fade * 225 / 256);
        }

        static (int, int) Centre(int n) => (x + 11 + s_route[n].X * 20, y + 10 + s_route[n].Y * 16);
        bool Available(int n) => game.Destination != 0 ? n == game.Destination :
            n == game.Room.Up || n == game.Room.Down || n == game.Room.Right;
        void Link(int a, int b)
        {
            if (b == 0 || b > Room.Circuit.Length) return;
            var (ax, ay) = Centre(a);
            var (bx, by) = Centre(b);
            p.Line(ax, ay, bx, by, a == game.Number && Available(b) ? Ice : 0x425369, 1);
        }
    }
}
