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
    public readonly List<HelperDrone> Helpers = new();

    private int m_supportFireUntil;
    private bool m_helperDropped;

    private void UpdateHelpers(bool firing)
    {
        if (firing) m_supportFireUntil = Tick + (int)(ArcadeHz / 2);

        // Anchor the formation to the oldest surviving drone, so the last one
        // doesn't fly through the player to reclaim an expired drone's slot.
        float first = Helpers[0].Orbit;
        float spacing = MathF.Tau / Helpers.Count;
        for (int i = 0; i < Helpers.Count; i++)
        {
            var helper = Helpers[i];
            helper.Orbit = (first + i * spacing) % MathF.Tau;
            float phase = Tick * 0.029f + helper.Orbit;
            var offset = new Vector2(31 * MathF.Cos(phase), 22 * MathF.Sin(phase) - 6 + 3 * MathF.Sin(phase * 3));
            helper.Position = Vector2.Lerp(helper.Position, Confine(Player + offset), 0.12f);
            if (helper.Reload > 0) helper.Reload--;
            if (State == Phase.Fighting && BossDeath == 0) AimHelper(helper);
        }
    }

    private void AimHelper(HelperDrone helper)
    {
        var target = NearestTarget(helper.Position);
        if (target == null) return;
        var aim = target.Position - helper.Position;

        const float turn = 0.34f;
        float angle = MathF.Atan2(helper.Aim.X * aim.Y - helper.Aim.Y * aim.X, Vector2.Dot(helper.Aim, aim));
        if (Math.Abs(angle) > turn)
        {
            helper.Aim = Rotate(helper.Aim, MathF.CopySign(turn, angle));
            return;
        }
        if (aim != Vector2.Zero) helper.Aim = Vector2.Normalize(aim);
        if (helper.Reload > 0) return;

        // Installed drones keep tracking while idle. Pickups fight independently.
        if (helper.IsPermanent && Tick > m_supportFireUntil) return;
        var weapon = helper.IsPermanent || Weapon == Bonus.Grenade ? Bonus.None : Weapon;
        FireWeapon(helper.Position, helper.Aim, weapon);
        Play("dronefire", helper.Position.X);
        helper.Reload = FireInterval(weapon) * (helper.IsPermanent ? 2 : 1);
    }
}
