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

internal sealed partial class Arena
{
    private const int BladeCount = 5;
    private const int HitsPerBlade = 5;
    public readonly int[] BladeLife = new int[BladeCount];
    private readonly int[] m_bladeHits = new int[BladeCount];
    private readonly float[] m_bladeAngles = new float[BladeCount];

    private void StartBlades()
    {
        Blades = BladeCount;
        Array.Fill(m_bladeHits, HitsPerBlade);
        for (int i = 0; i < BladeLife.Length; i++)
        {
            BladeLife[i] = -i * 6;
            m_bladeAngles[i] = i * MathF.Tau / BladeCount;
        }
    }

    private void UpdateBlades()
    {
        // Keep the surviving blades in order and share the gap on both sides.
        // Angles are offsets from the rotating ring, so they never wrap mid-adjustment.
        float sum = 0;
        for (int i = 0; i < BladeCount; i++)
            if (m_bladeHits[i] > 0) sum += m_bladeAngles[i];

        float spacing = MathF.Tau / Blades;
        float target = sum / Blades - spacing * (Blades - 1) / 2;
        for (int i = 0; i < BladeCount; i++)
        {
            if (m_bladeHits[i] == 0) continue;
            if (BladeLife[i] < PowerFadeTicks) BladeLife[i]++;
            m_bladeAngles[i] = float.Lerp(m_bladeAngles[i], target, 0.1f);
            target += spacing;
        }
    }

    public Vector2 BladePosition(int index)
    {
        float angle = Tick * 0.12f - m_bladeAngles[index];
        return Player + Rotate(Vector2.UnitX, angle) * 40;
    }

    private bool CutWithBlade(Enemy enemy)
    {
        if (enemy.Type is Kind.Boss or Kind.Wall) return false;
        for (int i = 0; i < BladeLife.Length; i++)
        {
            if (BladeLife[i] < 3) continue;
            var point = BladePosition(i);
            if (!Screen.IsFloor((int)point.X, (int)point.Y) || !enemy.Touches(point, 6)) continue;
            Fire.Burst(point, Tick, small: true);
            if (--m_bladeHits[i] == 0)
            {
                BladeLife[i] = 0;
                Blades--;
            }
            return true;
        }
        return false;
    }
}
