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

internal sealed partial class Screen
{
    // The floor and everything standing on it sample the same coloured light.
    private readonly Vector3[] m_dynamicLight = new Vector3[Width * Height];

    private void LightCombat(Arena game)
    {
        foreach (var helper in game.Helpers)
            AddLight(helper.Position, 19, new Vector3(6, 25, 13) * (HelperOpacity(game, helper) / 256f));
        foreach (var drone in game.Enemies)
        {
            if (drone.Type != Kind.Swarm || drone.Age < 0) continue;
            float fade = drone.Gate < 0 ? 1 : Fade(drone.Age, 12) / 256f;
            AddLight(drone.Position, 14, new Vector3(34, 3, 1) * fade);
        }

        foreach (var shot in game.Shots)
        {
            if (shot.Weapon == Bonus.Grenade) continue;
            var colour = ShotColour(shot);
            AddLight(shot.ProjectedPosition, shot.Hostile ? 34 : 29, colour);
        }

        foreach (var (shot, position, tick) in game.Debris.WallHits)
        {
            var contact = Vector2.Clamp(position, new(Left, Top), new(Right, Bottom));
            float fade = 1 - (game.Tick - tick) / (float)ArenaDebris.WallFlashTicks;
            AddLight(contact, 24, ShotColour(shot) * (0.85f * fade));
        }

        foreach (var arc in game.Debris.Arcs)
            AddLight(arc.Point, 32, new Vector3(88, 174, 255) * ArcPower(game.Tick - arc.Start));

        foreach (var piece in game.Debris.Pieces)
        {
            if (piece.Type != FragmentType.Spark) continue;
            float heat = 1 - (float)piece.Age / piece.Lifetime;
            AddLight(piece.Position, 7, new Vector3(56, 23, 4) * (heat * heat));
        }

        foreach (var blast in game.Fire.Blasts)
        {
            int age = game.Tick - blast.Start;
            if (age < 0) continue;
            float fade = 1 - (float)age / blast.Duration;
            AddLight(blast.Position, blast.Small ? 28 : 62, new Vector3(150, 67, 15) * fade);
        }
    }

    private void AddLight(Vector2 source, int radius, Vector3 colour)
    {
        int left = Math.Max(0, (int)source.X - radius);
        int right = Math.Min(Width - 1, (int)source.X + radius);
        int bottom = Math.Min(Height - 1, (int)source.Y + radius);
        float scale = 1f / (radius * radius);
        for (int y = Math.Max(0, (int)source.Y - radius); y <= bottom; y++)
        {
            float dy = (y - source.Y) * 1.4f;
            for (int x = left; x <= right; x++)
            {
                float dx = x - source.X;
                float distanceSquared = (dx * dx + dy * dy) * scale;
                if (distanceSquared >= 1) continue;

                // Softened inverse-square falloff, reaching zero at the edge.
                float gain = (1 - distanceSquared) / (1 + 12 * distanceSquared);
                m_dynamicLight[y * Width + x] += colour * gain;
            }
        }
    }

    private void LightActorEdges()
    {
        // At this point Frame contains just the figures. Sample their combined
        // silhouettes so a join between the legs and torso never catches a rim.
        int Solid(int i) => Frame[i] == 0 ? 0 : 1;
        int Facing(int i, int step) =>
            2 * (Solid(i - step) - Solid(i + step)) + Solid(i - 2 * step) - Solid(i + 2 * step);

        for (int y = 3; y < Height - 3; y++)
        for (int x = 3; x < Width - 3; x++)
        {
            int i = y * Width + x;
            if (Frame[i] == 0 || m_dynamicLight[i] == Vector3.Zero) continue;
            int nx = Facing(i, 1), ny = Facing(i, Width);
            if (nx == 0 && ny == 0) continue;

            // The light gradient points towards the source. Test each colour
            // separately so opposite sides can catch different coloured lights.
            var dx = m_dynamicLight[i + 3] - m_dynamicLight[i - 3];
            var dy = m_dynamicLight[i + 3 * Width] - m_dynamicLight[i - 3 * Width];
            var rim = Vector3.Max(Vector3.Zero, nx * dx + ny * dy);
            float peak = Math.Max(rim.X, Math.Max(rim.Y, rim.Z));
            float coverage = 1 - m_actorTransparency[i] / 256f;
            Frame[i] = LitPixel(Frame[i], rim * (145 * coverage / (49 + peak)));
        }
    }

    private int LightSteel(int pixel, int x, int y)
    {
        // Project the light at the foot of the wall up its face. The back wall
        // shows more of its height than the side panels. Leave the displays alone.
        if (x < 5 || x >= Width - 5 || y < 2 || y >= 252) return pixel;
        int u = Math.Clamp(x, Left, Right), v = Math.Clamp(y, Top, Bottom);
        if (x == u && y == v) return pixel;
        var light = m_dynamicLight[v * Width + u];
        if (light == Vector3.Zero) return pixel;

        float side = Math.Abs(x - u) / 23f;
        float back = Math.Abs(y - v) / (y < Top ? 48f : 10f);
        float height = Math.Max(side, back);
        // Fade around corners instead of stretching the corner sample into a square.
        light *= 1 - Math.Min(side, back);
        float steel = Math.Min(1, ((pixel >> 8) & 255) / 72f);
        // Broad diffuse spill, with a tighter reflection in the source colour.
        // The painted bevels catch a brighter glint than the recessed panels.
        float diffuse = (1 - height * 0.76f) * (0.18f + 0.72f * steel);
        float peak = Math.Max(light.X, Math.Max(light.Y, light.Z));
        float specular = steel * steel * Math.Min(1, peak / 72f) * 1.15f;
        var reflection = light * diffuse + Vector3.Lerp(light, new Vector3(peak), 0.22f) * specular;
        return LitPixel(pixel, reflection * 220 / (new Vector3(220) + reflection));
    }

    private static int LitPixel(int pixel, Vector3 spill)
    {
        int r = Math.Min(255, ((pixel >> 16) & 255) + (int)spill.X);
        int g = Math.Min(255, ((pixel >> 8) & 255) + (int)spill.Y);
        int b = Math.Min(255, (pixel & 255) + (int)spill.Z);
        return (255 << 24) | (r << 16) | (g << 8) | b;
    }
}
