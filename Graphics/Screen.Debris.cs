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
    private readonly Dictionary<(Kind, FragmentType, int), Sprite> m_fragments = new();

    // Cut irregular pieces from the original colours, before hit flashes or
    // room lighting can bleach the source pixels.
    private Sprite FragmentArt(Fragment piece)
    {
        int variant = piece.Seed % 16;
        var key = (piece.Source, piece.Type, variant);
        if (m_fragments.TryGetValue(key, out var image)) return image;

        bool metal = piece.Type == FragmentType.Metal;
        var source = piece.Source switch
        {
            Kind.Boss when metal => Art[variant % 3 == 0 ? "TRD1" : "MTNK1A"],
            Kind.Gunner => Art["CREW8"],
            Kind.Boss => Art[variant % 2 == 0 ? "MARM1" : "MUG1"],
            Kind.Tank => Art[variant % 2 == 0 ? "TNK6A" : "MTK6"],
            Kind.Wall => Art["MTK6"],
            Kind.Mine => s_mine,
            Kind.Heavy => Art["f6wa"],
            Kind.Swarm => s_attackDrone,
            _ => Art["gb6w1a"]
        };
        int seed = variant * 131;
        float Noise() => (float)ParticleNoise.RandomUnit(seed++);
        int centre = (int)(Noise() * source.Pixels.Length);
        for (int i = 0; i < source.Pixels.Length && source.Pixels[centre] == 0; i++)
            centre = (centre + 1) % source.Pixels.Length;
        int size = 3 + variant % 3 + (piece.Source is Kind.Tank or Kind.Boss ? 1 : 0);
        int[] pixels = new int[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int dx = x - size / 2, dy = y - size / 2;
            if (dx * dx + dy * dy > size * size * (0.1f + Noise() * 0.19f)) continue;
            int u = Math.Clamp(centre % source.Width + dx, 0, source.Width - 1);
            int v = Math.Clamp(centre / source.Width + dy, 0, source.Height - 1);
            int colour = source.Pixels[v * source.Width + u];
            if (colour == 0) colour = source.Pixels[centre];
            if (piece.Source == Kind.Boss && !metal)
                colour = Blend(0x4d0308, 0xcc1309, (colour >> 16) & 255);
            bool edge = y == 0 || pixels[(y - 1) * size + x] == 0;
            if (edge) colour = Blend(colour, metal ? 0xfce3b2 : 0xce1910, metal ? 142 : 183);
            pixels[y * size + x] = colour;
        }
        image = new Sprite(size, size, 0, 0, pixels);
        m_fragments.Add(key, image);
        return image;
    }

    private static float ArcPower(int age) =>
        (1 - age / 9f) * (0.7f + 0.3f * MathF.Cos(age * 2.1f));

    private void DrawArcs(Arena game)
    {
        foreach (var (point, start) in game.Debris.Arcs)
        {
            int age = game.Tick - start;
            float power = ArcPower(age);
            bool side = point.X < Left || point.X > Right;
            for (int i = -5; i <= 5; i++)
            {
                int seed = start * 37 + age / 2 * 11 + i;
                int jitter = (int)(ParticleNoise.RandomUnit(seed) * 3) - 1;
                int x = (int)point.X + (side ? jitter : i);
                int y = (int)point.Y + (side ? i : jitter);
                if (!IsWall(x, y)) continue;
                int index = y * Width + x;
                m_scenery[index] = Blend(m_scenery[index], 0xcefbff, (int)(power * 255));
            }
        }
    }

    private void DrawDebris(ArenaDebris debris)
    {
        foreach (var piece in debris.Pieces)
        {
            var position = piece.Position;
            int x = (int)position.X, y = (int)position.Y;
            if (piece.Type is FragmentType.Blood or FragmentType.Spark)
            {
                DrawDroplet(piece, x, y);
                continue;
            }

            if (piece.Type == FragmentType.PanelChip)
            {
                ArenaDebris.DrawChip(piece, Frame, settled: false);
                continue;
            }
            var image = FragmentArt(piece);
            bool flying = piece.Height > 0;
            int turn = (piece.Seed + (flying ? piece.Age / 3 : 0)) & 3;
            int fade = Math.Min(256, (piece.Lifetime - piece.Age) * 8);
            int size = image.Width;
            int floorY = (int)piece.Floor.Y;
            if (flying && IsFloor(x, floorY))
            {
                ref int shadow = ref m_scenery[floorY * Width + x];
                shadow = Blend(shadow, Black, 75);
            }
            for (int v = 0; v < size; v++)
            for (int u = 0; u < size; u++)
            {
                int colour = image.Pixels[v * size + u];
                if (colour == 0) continue;
                int px = x + (turn switch { 1 => size - 1 - v, 2 => size - 1 - u, 3 => v, _ => u }) - size / 2;
                int py = y + (turn switch { 1 => u, 2 => size - 1 - v, 3 => size - 1 - u, _ => v }) - size / 2;
                if (!InsideArena(px, py, flying)) continue;
                int index = py * Width + px;
                int shade = flying ? 28 : 145;
                colour = LitPixel(Blend(colour, Black, shade), m_dynamicLight[index] * 0.7f);
                if (flying) Frame[index] = colour;
                else m_scenery[index] = Blend(m_scenery[index], colour, fade);
            }
        }
    }

    // Fragments can arc above the floor line, but can only settle on the floor.
    private static bool InsideArena(int x, int y, bool flying) =>
        flying ? x >= 15 && x < Width - 15 && y >= 16 && y <= Bottom : IsFloor(x, y);

    private void DrawDroplet(Fragment piece, int x, int y)
    {
        bool spark = piece.Type == FragmentType.Spark;
        float cooling = spark ? (float)piece.Age / piece.Lifetime : Math.Min(1, piece.Age / 20f);
        int colour = spark
            ? Blend(0xfffddf, 0xff6006, (int)(cooling * 256))
            : Blend(0xf73822, 0x740613, (int)(cooling * 256));
        int alpha = spark ? (int)(255 * (1 - cooling * cooling)) : 240;
        float dx = piece.Velocity.X, dy = piece.Velocity.Y - piece.Lift;
        int length = Math.Clamp((int)MathF.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy))), 1, 5);
        for (int i = 0; i < length; i++)
        {
            int px = x - (int)MathF.Round(dx * i / length), py = y - (int)MathF.Round(dy * i / length);
            if (!InsideArena(px, py, piece.Height > 0)) continue;
            int index = py * Width + px;
            int under = Frame[index] == 0 ? m_scenery[index] : Frame[index];
            Frame[index] = Blend(under, colour, alpha * (length - i) / length);
            if (piece.HeavyDrop && i == 0 && InsideArena(px, py + 1, true))
            {
                int below = index + Width;
                int background = Frame[below] == 0 ? m_scenery[below] : Frame[below];
                Frame[below] = Blend(background, colour, 174);
            }
        }
    }
}
