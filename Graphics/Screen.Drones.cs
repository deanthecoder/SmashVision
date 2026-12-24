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
    // The hover motion is visual only. Keep the shadow beneath the flight path.
    private void DroneShadow(int x, int y, int opacity, (int Height, Sprite Mask)[] slices)
    {
        var (height, sprite) = slices[0];
        y += height;
        if (IsFloor(x, y))
            ProjectSlices(x, y, false, m_lightWeights[y * Width + x], opacity * 3 / 5, slices);

        // At flight height the three lamp shadows separate. Flatten the silhouette
        // onto the floor below the drone to shade the ambient light there too.
        int shade = (opacity * 160 >> 8) << 24;
        for (int v = 0; v < sprite.Height; v++)
        for (int u = 0; u < sprite.Width; u++)
        {
            if (sprite.Pixels[v * sprite.Width + u] == 0) continue;
            int px = x + u - sprite.AnchorX;
            int py = y + ((v - sprite.AnchorY) >> 1);
            if (IsFloor(px, py)) BlockLamp(py * Width + px, AmbientMask, shade);
        }
    }

    private void DrawAttackDrone(int x, int y, int t, int hit, int opacity)
    {
        if (opacity == 0) return;
        DroneShadow(x, y, opacity, s_swarmShadow);
        y += (int)MathF.Round(1.25f * MathF.Sin(t * 0.14f));
        DrawShadedSprite(Frame, s_attackDrone, x, y, tint: 0xffffff, tintAmount: hit, opacity: opacity);
        float fade = opacity / 256f;
        float glow = fade * (0.84f + 0.16f * MathF.Sin(t * 0.21f));
        for (int side = -1; side <= 1; side += 2)
        {
            // Slanted pairs of hot lenses under the armoured brow.
            Particle(new(x + side * 2.05f, y + 0.35f), 1.8f, new Vector3(177, 6, 0) * glow, 0.27f * glow);
            float jet = fade * (0.71f + 0.29f * MathF.Sin(t * 0.49f + side));
            Particle(new(x + side * 7.5f, y + 4.5f), 1.15f + jet * 0.5f, new Vector3(182, 54, 6) * jet, jet * 0.53f);
        }
    }

    private void DrawHelper(Arena game, HelperDrone helper)
    {
        int opacity = HelperOpacity(game, helper);
        if (opacity == 0) return;
        var centre = helper.Position;
        int x = (int)MathF.Round(centre.X), y = (int)MathF.Round(centre.Y);
        DroneShadow(x, y, opacity, s_helperShadow);
        DrawShadedSprite(Frame, s_helperDrone, x, y, opacity: opacity);
        float fade = opacity / 256f;
        var mint = new Vector3(9, 166, 72) * fade;
        Particle(new(x, y), 1.8f, mint, fade * 0.69f);
        Particle(centre + helper.Aim * 5.5f, 1.1f, mint, fade);
        for (int side = -1; side <= 1; side += 2)
        {
            float jet = 0.7f + 0.3f * MathF.Sin(game.Tick * 0.4f + helper.Orbit + side);
            Particle(new(x + side * 5, y + 3.5f), 1.1f + 0.45f * jet, mint * jet, fade * jet * 0.55f);
        }
    }
}
