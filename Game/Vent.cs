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

// A small version of Disabuse's steam field. XY is the flow in cells per
// tick (positive Y rises), Z is the density of vapour carried with it.
internal sealed class Vent(int x, int y)
{
    public const int Width = 19, Height = 16, Cell = 2;
    public readonly int X = x, Y = y;
    private readonly float m_phase = (x > 200 ? 1.6f : 0) + (y < 150 ? 3.2f : 0);
    private Vector3[] m_field = new Vector3[Width * Height], m_next = new Vector3[Width * Height];
    private readonly float[] m_pressure = new float[Width * Height], m_divergence = new float[Width * Height];

    public float Density(int i) => m_field[i].Z;

    public void Clear()
    {
        Array.Clear(m_field);
        Array.Clear(m_next);
        Array.Clear(m_pressure);
    }

    public void Step(Arena game)
    {
        float time = (float)(game.Tick / Arena.ArcadeHz);
        float drift = 0.05f * MathF.Sin(time * 2 + m_phase);
        var wake = game.State == Phase.Fighting ? game.Walk : Vector2.Zero;
        for (int j = 1; j < Height - 1; j++)
        {
            float curl = 0.035f * MathF.Sin(j * 0.58f - time * 4 + m_phase);
            for (int i = 1; i < Width - 1; i++)
            {
                int k = j * Width + i;
                var velocity = m_field[k];
                float u = Math.Clamp(i - velocity.X, 0, Width - 1.01f);
                float v = Math.Clamp(j - velocity.Y, 0, Height - 1.01f);
                int p = (int)v * Width + (int)u;
                var flow = Vector3.Lerp(Vector3.Lerp(m_field[p], m_field[p + 1], u - (int)u),
                    Vector3.Lerp(m_field[p + Width], m_field[p + Width + 1], u - (int)u), v - (int)v);
                float dx = X + (i - Width / 2) * Cell - game.Player.X;
                float dy = Y - j * Cell - game.Player.Y;
                float push = 0.13f * Math.Max(0, 1 - (dx * dx + dy * dy) / 169);
                flow.X = 0.87f * flow.X + drift + curl + wake.X * push;
                flow.Y = 0.86f * flow.Y + 0.052f + 0.07f * flow.Z - wake.Y * push;
                flow.Z *= 0.974f;
                m_next[k] = flow;
            }
        }

        // Short, staggered breaths with a quiet interval between them.
        float feed = Math.Max(0, MathF.Sin(time * 1.45f + m_phase) - 0.28f);
        for (int i = -2; i <= 2; i++)
            m_next[Width / 2 + i] = new Vector3(0, 0.55f, feed * (1 - 0.14f * i * i));
        Project();
        (m_field, m_next) = (m_next, m_field);
    }

    private void Project()
    {
        // Relax the pressure so displaced steam curls around the passing player.
        for (int j = 1; j < Height - 1; j++)
        for (int k = j * Width + 1; k < j * Width + Width - 1; k++)
            m_divergence[k] = 0.5f * (m_next[k + 1].X - m_next[k - 1].X + m_next[k + Width].Y - m_next[k - Width].Y);

        var p = m_pressure;
        for (int pass = 0; pass < 4; pass++)
        for (int j = 1; j < Height - 1; j++)
        for (int k = j * Width + 1; k < j * Width + Width - 1; k++)
            p[k] = 0.25f * (p[k - 1] + p[k + 1] + p[k - Width] + p[k + Width] - m_divergence[k]);

        for (int j = 1; j < Height - 1; j++)
        for (int k = j * Width + 1; k < j * Width + Width - 1; k++)
        {
            m_next[k].X -= 0.5f * (p[k + 1] - p[k - 1]);
            m_next[k].Y -= 0.5f * (p[k + Width] - p[k - Width]);
        }
    }
}
