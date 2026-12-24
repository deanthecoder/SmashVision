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

internal sealed partial class ArenaDebris
{
    // Surface damage is painted once in room coordinates, before lighting,
    // actors and wall projection. Settled chips cost no more than a dent.
    public readonly int[] Damage = new int[Screen.Width * Screen.Height];
    public int TornPanels { get; private set; }
    private readonly List<Dent> m_dents = new();
    public readonly List<(Vector2 Point, int Start)> Arcs = new();

    private sealed class Dent(Vector2 point, Vector2 normal)
    {
        public readonly Vector2 Point = point, Normal = normal;
        public int Hits, NextFault;
    }

    private void Mark(int x, int y, int colour, int opacity)
    {
        ref int pixel = ref Damage[y * Screen.Width + x];
        if (opacity >= (pixel >>> 24)) pixel = (opacity << 24) | colour;
    }

    public void WallImpact(Vector2 contact, Vector2 normal, int tick, int strength = 1)
    {
        // The close wall is viewed edge-on. The other three have steel
        // faces above the floor, except at the gates and score housings.
        var point = Vector2.Clamp(contact, new(Screen.Left, Screen.Top), new(Screen.Right, Screen.Bottom));
        point -= normal * (normal.X == 0 ? 15 : 7);
        if (normal.Y < 0) point.Y = Screen.Bottom - 1;
        SpraySteel(point, normal, strength > 1 ? 10 : 4, chips: 0);
        if (!Screen.IsWall((int)point.X, (int)point.Y)) return;

        Dent dent = null;
        foreach (var spot in m_dents)
            if (spot.Normal == normal && Vector2.DistanceSquared(spot.Point, point) < 81)
            {
                dent = spot;
                break;
            }
        if (dent == null)
        {
            dent = new Dent(point, normal);
            m_dents.Add(dent);
        }

        int previous = dent.Hits;
        dent.Hits = Math.Min(12, previous + strength);
        if (dent.Hits == previous) return;
        bool torn = dent.Hits >= 5;
        if (torn && previous < 5)
        {
            TornPanels++;
            dent.NextFault = tick + 28 + (int)(Noise() * 28);
        }
        if (dent.Hits >= 3)
            SpraySteel(point, normal, 0, strength > 1 ? 5 : torn ? 2 : 1);

        // Gouge a ragged recess with a torn lower lip. Consecutive hits
        // widen the same opening instead of stacking identical decals.
        int size = 1 + dent.Hits / 2;
        int cx = (int)dent.Point.X, cy = (int)dent.Point.Y;
        for (int v = -size - 2; v <= size + 2; v++)
        for (int u = -size - 2; u <= size + 2; u++)
        {
            int x = cx + u, y = cy + v;
            if (!Screen.IsWall(x, y)) continue;
            float dx = normal.X == 0 ? u : u * 1.35f;
            float dy = normal.X == 0 ? v * 1.25f : v;
            float edge = MathF.Sqrt(dx * dx + dy * dy) - size + (Noise() - 0.5f) * (1 + size * 0.35f);
            if (edge > 1.8f) continue;
            if (edge > 0.55f) Mark(x, y, 0x0d0b0a, 110);
            else if (edge > -0.6f && (v > 0 || u < 0))
                Mark(x, y, Noise() < 0.32f ? 0xbabfc0 : 0x636569, 255);
            else
                Mark(x, y, torn && Noise() < 0.14f ? 0x382b22 : 0x060608, 255);
        }
    }

    private void SpraySteel(Vector2 point, Vector2 normal, int sparks, int chips)
    {
        var tangent = new Vector2(-normal.Y, normal.X);
        for (int i = 0; i < sparks + chips; i++)
        {
            bool chip = i >= sparks;
            var velocity = normal * (0.85f + Noise() * 2.1f) + tangent * (Noise() * 3.5f - 1.75f);
            float height = normal.Y < 0 ? 0 : 9;
            Pieces.Add(new Fragment
            {
                Type = chip ? FragmentType.PanelChip : FragmentType.Spark, Seed = m_seed,
                Floor = point + new Vector2(0, height), Height = height,
                Velocity = velocity * (chip ? 0.72f : 1.2f),
                Lift = (chip ? 0.75f : -0.8f) + Noise() * 2,
                Lifetime = chip ? 100 : 9 + (int)(Noise() * 10)
            });
        }
    }

    public void DamageEffects(int tick, ArenaFire fire)
    {
        // A blast may start late in a tick or be scheduled in advance.
        // At age one both have ignited and each stamps the room exactly once.
        foreach (var blast in fire.Blasts)
        {
            if (tick != blast.Start + 1) continue;
            Scorch(blast.Position, blast.Small ? 6 : 20);
            if (blast.Small) continue;
            var p = blast.Position;
            if (p.X < Screen.Left + 15) WallImpact(p, Vector2.UnitX, tick, 5);
            if (p.X > Screen.Right - 15) WallImpact(p, -Vector2.UnitX, tick, 5);
            if (p.Y < Screen.Top + 15) WallImpact(p, Vector2.UnitY, tick, 5);
            fire.Fumes.Add((p, tick, ++m_seed, 1.12f));
        }

        while (Arcs.Count > 0 && tick - Arcs[0].Start >= 9) Arcs.RemoveAt(0);
        foreach (var dent in m_dents)
        {
            if (dent.NextFault == 0 || tick < dent.NextFault) continue;
            dent.NextFault = tick + 140 + (int)(Noise() * 240);
            if (Arcs.Count >= 2) continue;
            Arcs.Add((dent.Point, tick));
            SpraySteel(dent.Point, dent.Normal, 3, 0);
            if (Noise() < 0.4f) fire.Fumes.Add((dent.Point, tick, ++m_seed, 0.64f));
        }
    }

    private void Scorch(Vector2 centre, int radius)
    {
        for (int v = -radius; v <= radius; v++)
        for (int u = -radius; u <= radius; u++)
        {
            int x = (int)centre.X + u, y = (int)centre.Y + v;
            bool floor = Screen.IsFloor(x, y);
            if (!floor && !Screen.IsWall(x, y)) continue;
            float distance = MathF.Sqrt(u * u + v * v * (floor ? 2 : 1)) / radius;
            float falloff = 1 - distance + (Noise() - 0.5f) * 0.24f;
            if (falloff > 0) Mark(x, y, 0x090707, (int)(Math.Min(1, falloff) * (145 + Noise() * 85)));
        }
    }

    // A bent strip with a bare edge. Use the same shape for the last
    // bounce and the persistent fragment it leaves on the concrete.
    public static void DrawChip(Fragment chip, int[] pixels, bool settled)
    {
        int x = (int)chip.Position.X, y = (int)chip.Position.Y;
        int turn = (chip.Seed + chip.Age / 4) & 3;
        int dx = turn == 0 ? 1 : turn == 2 ? -1 : 0;
        int dy = turn == 1 ? 1 : turn == 3 ? -1 : 0;
        for (int i = -1; i <= 1 + (chip.Seed & 1); i++)
        {
            int u = x + dx * i + (i > 0 ? dy : 0);
            int v = y + dy * i - (i > 0 ? dx : 0);
            if (settled ? !Screen.IsFloor(u, v) : u < 15 || u >= Screen.Width - 15 || v < 16 || v > Screen.Bottom) continue;
            int colour = i == 0 ? 0xb3b9be : i < 0 ? 0x19191a : 0x545964;
            pixels[v * Screen.Width + u] = (255 << 24) | colour;
        }
    }
}
