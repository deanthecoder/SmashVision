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
    private readonly SmokeLayer m_fumes = new(Width, Height);
    private readonly int[] m_refracted = new int[Width * Height];

    private void DrawFumes(Arena game)
    {
        if (game.Fire.Fumes.Count == 0) return;
        m_fumes.Clear();
        foreach (var puff in game.Fire.Fumes)
        {
            int age = (game.Tick - puff.Start) * 11 / 10;
            m_fumes.DrawPuff(puff.Position.X, puff.Position.Y - age * 0.29, age, ArenaFire.SmokeTicks * 11 / 10,
                puff.Seed, puff.Scale, 0.9, 0.6 + 0.4 * ParticleNoise.RandomUnit(puff.Seed));
        }
        for (int i = 0; i < Frame.Length; i++)
        {
            var (alpha, soot) = m_fumes[i];
            if (alpha == 0) continue;
            int colour = LitPixel(Blend(0x939295, 0x09080b, soot), m_dynamicLight[i] * 0.36f);
            if (Frame[i] != 0) Frame[i] = Blend(Frame[i], colour, alpha * (256 + m_actorTransparency[i]) / 512);
            else m_scenery[i] = Blend(m_scenery[i], colour, alpha);
        }
    }

    // Refract the scenery above the hot gas. Never distort actors or projectiles.
    private void HeatHaze(ArenaFire fire, int tick)
    {
        var field = fire.Field;
        m_scenery.CopyTo(m_refracted, 0);
        for (int j = 2; j < field.Height - 1; j++)
        for (int i = 2; i < field.Width - 2; i++)
        {
            float heat = field[i,j].Heat;
            if (heat < 0.035f) continue;
            int x = (i - 1) * ArenaFire.Cell, y = (j - 1) * ArenaFire.Cell - 7;
            if (y < 1) continue;
            float ripple = MathF.Sin(y * 0.42f + tick * 0.48f + 1.8f * MathF.Sin(x * 0.24f + tick * 0.2f));
            float offset = ripple * Math.Min(1.85f, heat * 3.2f) * fire.Opacity;
            int shift = (int)MathF.Floor(offset);
            int mix = (int)((offset - shift) * 256);
            for (int v = 0; v < ArenaFire.Cell; v++)
            for (int u = 0; u < ArenaFire.Cell; u++)
            {
                int index = (y + v) * Width + x + u;
                m_scenery[index] = Blend(m_refracted[index + shift], m_refracted[index + shift + 1], mix);
            }
        }
    }

    private void DrawFire(Arena game)
    {
        var fire = game.Fire;
        float fade = fire.Opacity;
        if (fade <= 0) return;
        if (fire.Blasts.Count != 0) HeatHaze(fire, game.Tick);
        var field = fire.Field;
        const int cell = ArenaFire.Cell;
        for (int j = 1; j < field.Height - 1; j++)
        for (int i = 1; i < field.Width - 1; i++)
        {
            var a = field[i, j];
            var b = field[i + 1, j];
            var c = field[i, j + 1];
            var d = field[i + 1, j + 1];
            if (a.Heat + b.Heat + c.Heat + d.Heat + a.Smoke + b.Smoke + c.Smoke + d.Smoke < 0.024f) continue;
            for (int v = 0; v < cell; v++)
            for (int u = 0; u < cell; u++)
            {
                float s = u / (float)cell, t = v / (float)cell;
                float heat = float.Lerp(float.Lerp(a.Heat, b.Heat, s), float.Lerp(c.Heat, d.Heat, s), t);
                float smoke = float.Lerp(float.Lerp(a.Smoke, b.Smoke, s), float.Lerp(c.Smoke, d.Smoke, s), t);
                float flame = Math.Clamp((heat - 0.12f) * 2.7f, 0, 1);
                int alpha = (int)(fade * Math.Max(154 * Math.Min(1, smoke), flame * 236));
                if (alpha < 2) continue;
                int x = (i - 1) * cell + u, y = (j - 1) * cell + v;
                int index = y * Width + x;
                int colour = FireColour(heat, smoke);
                // Let the player and incoming shots show through close-range blasts.
                if (Frame[index] != 0)
                    Frame[index] = Blend(Frame[index], colour, alpha * (256 + m_actorTransparency[index]) / 512);
                else
                    m_scenery[index] = Blend(m_scenery[index], colour, alpha);
            }
        }

        foreach (var blast in fire.Blasts)
            if (game.Tick >= blast.Start) DrawSparks(blast, game.Tick - blast.Start);
    }

    private void DrawSparks(Blast blast, int age)
    {
        // Evaluate the short arcs from their age so repeated draws stay identical.
        int seed = blast.Start * 20 + (int)blast.Position.X * 397 + (int)blast.Position.Y;
        float Noise() => (float)ParticleNoise.RandomUnit(seed++);
        for (int i = 0; i < (blast.Small ? 4 : 14); i++)
        {
            float angle = MathF.Tau * Noise();
            float speed = 1.1f + Noise() * 1.9f;
            float cooling = (float)age / blast.Duration * (1 + 0.8f * Noise());
            if (cooling >= 1) continue;
            float distance = speed * age / (1 + 0.035f * age);
            int x = (int)(blast.Position.X + MathF.Cos(angle) * distance);
            int y = (int)(blast.Position.Y + MathF.Sin(angle) * distance * 0.7f + age * (0.034f * age - 0.8f));
            if (x < Left || x > Right || y < Top || y > Bottom) continue;
            int index = y * Width + x;
            if (Frame[index] != 0) continue;
            int colour = Blend(0xfffbcc, 0xff4806, (int)(cooling * 256));
            m_scenery[index] = Blend(m_scenery[index], colour, (int)(255 * (1 - cooling * cooling)));
        }
    }

    // Disabuse's FloorFire palette, from cooling smoke to the hottest part of the flame.
    private static int FireColour(float heat, float smoke) => heat switch
    {
        < 0.18f => Blend(Blend(0x756b64, 0x18151a, Math.Min(255, (int)(smoke * 221))),
            0x721908, (int)(heat * 1416)),
        < 0.44f => Blend(0x721908, 0xe33406, (int)((heat - 0.18f) * 980)),
        < 0.83f => Blend(0xe33406, 0xff9916, (int)((heat - 0.44f) * 653)),
        _ => Blend(0xff9916, 0xffed84, Math.Min(255, (int)((heat - 0.83f) * 410)))
    };
}
