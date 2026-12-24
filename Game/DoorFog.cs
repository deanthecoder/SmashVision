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

// Local coordinates run along the sill, then inwards across the floor.
// The whole bank advances together, with the centre leading the softer edges.
internal sealed class DoorFog(int door)
{
    public const int Width = 49, Depth = 53, Cell = 2;
    private float[] m_density = new float[Width * Depth], m_next = new float[Width * Depth];
    private int m_age, m_tail;
    public bool Active => m_tail > 0;
    public float Opacity => Math.Min(1, m_tail / 40f);

    public readonly Vector2 Origin = door switch
    {
        0 => new(17, 136), 1 => new(382, 136), 2 => new(200, 26), _ => new(200, 246)
    };
    public readonly Vector2 Across = door < 2 ? Vector2.UnitY : Vector2.UnitX;
    public readonly Vector2 Inward = door switch
    {
        0 => Vector2.UnitX, 1 => -Vector2.UnitX, 2 => Vector2.UnitY, _ => -Vector2.UnitY
    };

    public void Clear()
    {
        m_age = m_tail = 0;
        Array.Clear(m_density);
        Array.Clear(m_next);
    }

    public float Sample(float x, float y)
    {
        int u = (int)x, v = (int)y;
        int i = v * Width + u;
        float a = float.Lerp(m_density[i], m_density[i + 1], x - u);
        float b = float.Lerp(m_density[i + Width], m_density[i + Width + 1], x - u);
        return float.Lerp(a, b, y - v);
    }

    public void Step(Arena game, int opening)
    {
        float gap = door < 2 ? Math.Max(0, opening - 3) / 5f : opening / 8f;
        if (gap > 0) m_tail = 150;
        else if (!Active || --m_tail == 0) return;

        float t = ++m_age / (float)Arena.ArcadeHz;
        float phase = t * 1.18f + door * 2.4f;
        float radius = door < 2 ? 10 : 14;
        float feed = gap * Math.Min(1, t * 5) * (0.59f + 0.08f * MathF.Cos(phase));
        Span<float> advance = stackalloc float[Width];
        Span<(float Sin, float Cos)> eddy = stackalloc (float, float)[Width];
        for (int x = 1; x < Width - 1; x++)
        {
            float across = (x - Width / 2) / radius;
            float edge = Math.Clamp((gap - Math.Abs(across)) * 2.1f, 0, 1);
            float veil = 1 + 0.13f * MathF.Cos(across * 4.5f + phase * 1.45f)
                           + 0.08f * MathF.Sin(across * 7.1f - phase * 2.2f);
            m_next[x] = feed * veil * edge * edge * (3 - 2 * edge);

            // A shallow bow and a slow ripple along one continuous front.
            float bow = Math.Min(1, across * across);
            advance[x] = 0.34f - 0.14f * bow + 0.044f * MathF.Sin(phase + across * 4);
            eddy[x] = MathF.SinCos(x * 0.29f + phase * 0.72f);
        }

        var boots = game.Player + new Vector2(0, 9) - Origin;
        float side = Vector2.Dot(boots, Across) / Cell + Width / 2;
        float reach = Vector2.Dot(boots, Inward) / Cell;
        var walk = game.State is Phase.Exit or Phase.Travel or Phase.Fighting ? game.Walk : Vector2.Zero;
        float wake = walk.Length();
        float dragX = Vector2.Dot(walk, Across) * 0.24f;
        float dragY = Vector2.Dot(walk, Inward) * 0.24f;
        for (int y = 1; y < Depth - 1; y++)
        {
            // Paired currents roll with the bank, leaving the flow at the sill smooth.
            var (sin, cos) = MathF.SinCos(y * 0.29f - t * 3.1f);
            float roll = 0.115f * Math.Min(1, y / 10f);
            float drift = 0.024f * MathF.Sin(phase - y * 0.16f);
            float expansion = 0.005f + 0.002f * MathF.Sin(y * 0.23f - phase);
            for (int x = 1; x < Width - 1; x++)
            {
                float dx = x - side, dy = y - reach;
                float spread = (x - Width / 2) * expansion;
                float u = x - drift - spread - roll * eddy[x].Sin * cos;
                float v = y - advance[x] + roll * eddy[x].Cos * sin;

                // Part the fog at the boots and carry some along in the walking direction.
                float influence = Math.Max(0, 1 - (dx * dx + dy * dy) / 64);
                float push = wake * influence;
                u = Math.Clamp(u - dx * push * 0.09f - dragX * influence, 0, Width - 1.01f);
                v = Math.Clamp(v - dy * push * 0.09f - dragY * influence, 0, Depth - 1.01f);
                m_next[y * Width + x] = Sample(u, v) * (0.997f - y * 0.00025f - 0.08f * push * influence);
            }
        }
        (m_density, m_next) = (m_next, m_density);
    }
}
