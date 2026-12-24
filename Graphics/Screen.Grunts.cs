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

internal sealed partial class Screen
{
    // Ten running poses and a planted stance for turns, in both uniforms.
    private readonly Sprite[,,] m_grunts = new Sprite[5, 11, 2];

    private void SetUpLegsAndGrunts()
    {
        for (int view = 0; view < s_directions.Length; view++)
        for (int step = 0; step <= 10; step++)
        {
            int direction = s_directions[view];
            var legs = Art[step switch
            {
                10 => s_stance[view] + "L1",
                9 => $"P1R{direction}L9A",
                _ => s_run[view] + (step + 1)
            }];
            m_legs[view, step] = legs;
            int pose = step == 10 ? 1 : step * 7 / 10 + 1;
            var body = Art[$"gb{direction}w{pose}a"];
            for (int uniform = 0; uniform < 2; uniform++)
                m_grunts[view, step, uniform] = GruntPose(Art.Uniform(body, uniform == 1), legs, direction);
        }
    }

    private static Sprite GruntPose(Sprite body, Sprite legs, int direction)
    {
        // Position the hips behind the jacket. Bake both layers together so they
        // share a contact shadow and fade as one sprite at the gates.
        var (hipX, hipY) = direction switch
        {
            6 => (0, -1), 8 => (1, 0), 9 => (2, 0), 10 => (-1, 1), _ => (-2, 1)
        };
        int dx = hipX - legs.AnchorX;
        int dy = hipY - 41 - legs.AnchorY;
        int w = 2 * Math.Max((body.Width + 1) / 2, Math.Max(1 - dx, dx + legs.Width + 1));
        int h = 2 * Math.Max((body.Height + 1) / 2 + 1, Math.Max(-dy, dy + legs.Height));
        var pixels = new int[w * h];
        for (int y = 0; y < legs.Height; y++)
        for (int x = 0; x < legs.Width; x++)
        {
            int c = legs.Pixels[y * legs.Width + x];
            if (c == 0 || y is 3 or 7) continue;
            // Charcoal fabric and scuffed steel boots.
            int shade = (c & 0xffffff) switch
            {
                0x080818 => 0x121315, 0x101029 => 0x1a1b1e, 0x101839 => 0x222327,
                0x102052 => 0x2c2d31, 0x20396a => 0x393a40, 0x181829 => 0x171719,
                0x313952 => 0x2d2d30, 0x5a6a7b => 0x535459, 0x8b9cac => 0x737579,
                _ => 0xa4a5a8
            };
            // Shorten the thigh and shin from the hip down, leaving the soles
            // at their original height. Add a pixel to the outside of the fabric.
            int row = dy + y + (y < 3 ? 2 : y < 7 ? 1 : 0);
            int index = (h / 2 + row) * w + w / 2 + dx + x;
            pixels[index] = (255 << 24) | shade;
            int edge = index + (x < legs.AnchorX ? -1 : 1);
            if (row < 8 && pixels[edge] == 0) pixels[edge] = unchecked((int)0xff19191b);
        }
        for (int y = 0; y < body.Height; y++)
        for (int x = 0; x < body.Width; x++)
        {
            int c = body.Pixels[y * body.Width + x];
            if (c == 0) continue;
            // Strip the old trousers and boots, keeping the silver glint along the club.
            int ink = c & 0xffffff;
            if (y >= body.Height / 2 - 3)
            {
                if (ink is 0x181818 or 0x202020 or 0x313131 or 0x626262) continue;
                if (ink == 0xb4b4b4 && !BesideClub(body, x, y)) continue;
            }
            pixels[(h / 2 - body.Height / 2 + y + 1) * w + w / 2 - body.Width / 2 + x] = c;
        }
        return new Sprite(w, h, 0, 0, pixels);
    }

    private static bool BesideClub(Sprite body, int x, int y)
    {
        for (int v = Math.Max(0, y - 1); v <= Math.Min(body.Height - 1, y + 1); v++)
        for (int u = Math.Max(0, x - 1); u <= Math.Min(body.Width - 1, x + 1); u++)
            if ((body.Pixels[v * body.Width + u] & 0xffffff) is 0x9c6208 or 0xd59c00)
                return true;
        return false;
    }
}
