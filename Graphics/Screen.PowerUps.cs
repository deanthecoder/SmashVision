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

    private static int ImmunityPulse(Arena game)
    {
        if (game.Immunity <= 0) return 0;
        // Accelerate the pulse over the last second without a step in brightness.
        float warning = Math.Max(0, 1 - game.Immunity / 60f);
        float phase = game.Tick * 0.17f + warning * warning * MathF.Tau;
        return (int)((82 + 55 * MathF.Sin(phase)) * Fade(game.ShieldFade, Arena.PowerFadeTicks) / 256);
    }

    private static int HelperOpacity(Arena game, HelperDrone helper)
    {
        if (game.State == Phase.Won) return 0;
        int opacity = Fade(Math.Min(game.Tick - helper.Deployed, helper.Expires - game.Tick), Arena.PowerFadeTicks);
        return game.State == Phase.Travel ? opacity * Fade(game.Delay - 20, 12) / 256 : opacity;
    }

    private static float BladePower(Arena game)
    {
        if (game.BladeFade == 0 || game.State == Phase.Won) return 0;
        float fade = Fade(game.BladeFade, Arena.PowerFadeTicks) / 256f;
        // Let the arcs collapse as the player passes through the doorway.
        return game.State == Phase.Travel ? fade * Math.Clamp((game.Delay - 20) / 12f, 0, 1) : fade;
    }

    private static float BladeVisibility(float x, float y)
    {
        // The orbit is on the playing surface. Feather it at the walls,
        // including the two scoreboard recesses beside the top door.
        float side = Math.Min(x - Left, Right - x);
        float end = Math.Min(y - Top, Bottom - y);
        float sign = Math.Max(y - 82, Math.Min(x - 140, 259 - x));
        return Math.Clamp(Math.Min(Math.Min(side, end), sign) / 5f, 0, 1);
    }

    private void LightBlades(Arena game, float power)
    {
        for (int i = 0; i < game.BladeLife.Length; i++)
        {
            if (game.BladeLife[i] <= 0) continue;
            var head = game.BladePosition(i);
            float glow = power * BladeVisibility(head.X, head.Y) * Fade(game.BladeLife[i], Arena.PowerFadeTicks) / 256;
            if (glow > 0) AddLight(head, 24, new Vector3(83, 39, 5) * glow);
        }
    }

    private void DrawBlades(Arena game, float power)
    {
        for (int blade = 0; blade < game.BladeLife.Length; blade++)
        {
            if (game.BladeLife[blade] <= 0) continue;
            var centre = game.BladePosition(blade);
            float strength = power * Fade(game.BladeLife[blade], Arena.PowerFadeTicks);
            for (int v = -7; v <= 7; v++)
            for (int u = -7; u <= 7; u++)
            {
                int x = (int)MathF.Round(centre.X) + u, y = (int)MathF.Round(centre.Y) + v;
                float alpha = strength * BladeVisibility(x, y);
                if (alpha <= 0) continue;
                float r = MathF.Sqrt(u * u + v * v);
                float tooth = MathF.Cos(3 * (MathF.Atan2(v, u) - game.Tick * 0.44f + r * 0.18f));
                float edge = 4.8f + tooth * 2.4f - r;
                if (edge < 0) continue;
                int colour = r < 1.5f ? 0xfff9cd : r < 2.3f ? 0x713718 :
                    edge < 1 ? 0xffec91 : tooth > 0 ? 0xffaa18 : 0xd24b08;
                int i = y * Width + x;
                Frame[i] = Blend(Frame[i] == 0 ? m_scenery[i] : Frame[i], colour, (int)alpha);
            }
        }
    }
}
