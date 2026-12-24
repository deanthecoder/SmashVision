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
    private static int Clock(Vector2 direction)
    {
        float dx = Math.Abs(direction.X);
        if (dx < Math.Abs(direction.Y) * 0.414f) return direction.Y > 0 ? 6 : 12;
        if (Math.Abs(direction.Y) < dx * 0.414f) return 9;
        return direction.Y > 0 ? 8 : 10;
    }

    private static readonly string[] s_stance = ["P1SH6","P1SH8","P1SH9","P1S10","P1S12"];
    private static readonly string[] s_run = ["P1RN6L","P1RN8L","P1R9L","P1R10L","P1R12L"];
    private static readonly int[] s_directions = [6,8,9,10,12];

    // Barrel tips in the firing frames, relative to the player. Columns follow
    // s_directions (6, 8, 9, 10, 12 o'clock). The other poses mirror these.
    private static readonly Vector2[] s_rifleTips = [new(-1, 7), new(-16, 3), new(-18, -9.5f), new(-11, -17), new(0, -15)];
    private static readonly Vector2[] s_sprayTips = [new(-6, 11), new(-16, 2), new(-21, -8), new(-9, -16), new(4, -20)];
    private static readonly Vector2[] s_podTips = [new(-9, 4), new(-13, -1), new(-17, -7), new(-10, -9), new(0, -16)];
    private static readonly Vector2[] s_nonstopTips = [new(-10, -3), new(-15, -3), new(-17, -12), new(-4, -18), new(6, -20)];
    private static readonly Vector2[] s_grenadeTips = [new(-10, 0), new(-17, -10), new(-13, -16), new(3, -20), new(6, -21)];

    private static Bonus GunModel(Bonus weapon) => weapon switch
    {
        Bonus.Ricochet => Bonus.Nonstop,
        Bonus.Seeker => Bonus.Pod,
        _ => weapon
    };

    internal static Vector2 MuzzleOffset(Vector2 aim, Bonus weapon)
    {
        var tips = GunModel(weapon) switch
        {
            Bonus.Spray => s_sprayTips,
            Bonus.Pod => s_podTips,
            Bonus.Nonstop => s_nonstopTips,
            Bonus.Grenade => s_grenadeTips,
            _ => s_rifleTips
        };
        var tip = tips[Array.IndexOf(s_directions, Clock(aim))];
        if (aim.X > 0) tip.X = -tip.X - 1;
        return tip;
    }

    private readonly Dictionary<(int Face, Bonus Weapon, int Pose), Sprite> m_torsos = new();

    private Sprite Torso(int face, Bonus weapon, int pose)
    {
        if (m_torsos.TryGetValue((face, weapon, pose), out var sprite)) return sprite;
        string prefix = weapon switch
        {
            Bonus.Grenade => "P1GG" + s_directions[face],
            Bonus.Pod => "P1B" + s_directions[face],
            Bonus.Spray => "P1SG" + s_directions[face],
            Bonus.Nonstop => "P1GL" + s_directions[face],
            _ => s_stance[face]
        };
        sprite = Art[prefix + "T" + pose];
        m_torsos.Add((face, weapon, pose), sprite);
        return sprite;
    }

    private readonly Sprite[,] m_legs = new Sprite[5, 11];

    private void DrawPlayer(Arena g, int silhouette = 0)
    {
        var direction = g.Walk == Vector2.Zero ? g.Aim : g.Walk;
        int x = (int)Math.Round(g.Player.X), y = (int)Math.Round(g.Player.Y);
        int leg = Array.IndexOf(s_directions, Clock(direction));
        int face = Array.IndexOf(s_directions, Clock(g.Aim));
        int step = g.Tick / (g.Speed > 0 ? 2 : 3) % 10;
        var legs = m_legs[leg, g.Walk == Vector2.Zero ? 10 : step];
        var weapon = GunModel(g.Reload > 0 ? g.FiredWeapon : g.Weapon);
        int pose = g.Reload is > 0 and <= 4 && weapon is not (Bonus.Pod or Bonus.Nonstop) ? 2 : 1;
        if (weapon == Bonus.Spray && g.Reload > 0) pose++;
        int feet = y - 41 - legs.AnchorY + legs.Bottom;
        int opacity = Fade(g.Tick - g.PlayerSpawned + 1, 10);
        if (silhouette > 0)
        {
            int alpha = opacity * silhouette * 150 >> 16;
            legs.At(Frame, x, y - 41, direction.X > 0, Ice, alpha);
            Torso(face, weapon, pose).At(Frame, x, y - 41, g.Aim.X > 0, Ice, alpha);
            return;
        }
        int pulse = ImmunityPulse(g);
        const int mint = 0x56ffac;
        Body(legs, x, y - 41, direction.X > 0, mint, feet, player: true, tintAmount: pulse, opacity: opacity);
        Body(Torso(face, weapon, pose), x, y - 41, g.Aim.X > 0, mint, feet, player: true, tintAmount: pulse, opacity: opacity);
    }

    private readonly Dictionary<(Kind, int, int), Sprite> m_poses = new();

    private Sprite Pose(Kind kind, int direction, int step)
    {
        var key = (kind, direction, step);
        if (!m_poses.TryGetValue(key, out var sprite))
        {
            string frame = kind switch
            {
                Kind.Heavy => (direction >= 10 ? "new12" : direction == 6 ? "f6w" : "f9w") + (char)('a' + step),
                Kind.Tank => "TNK" + direction + (step == 0 ? "A" : "B"),
                _ => "MTK" + direction
            };
            m_poses.Add(key, sprite = Art[frame]);
        }
        return sprite;
    }

    private static readonly int[] s_tankViews = [12, 115, 11, 10, 9, 85, 8, 7, 6];
    private static readonly int[] s_swing = [1, 2, 3, 4, 3, 2, 1, 5, 6, 7, 6, 5];
    private static readonly int[] s_bat = [2, 3, 4, 5, 6, 5, 4, 3, 2, 8, 2];

    private void DrawTank(Enemy e, int x, int y, int tick, int hit, int opacity, int stride)
    {
        // The chassis and gun share a registration point, even when facing different ways.
        int body = s_tankViews[Math.Min(e.Heading, 16 - e.Heading)];
        int turret = s_tankViews[Math.Min(e.Turret, 16 - e.Turret)];
        int track = e.Heading % 2 == 0 ? stride / 5 % 2 : 0;
        var chassis = Pose(Kind.Tank, body, track);
        int feet = y - 61 - chassis.AnchorY + chassis.Bottom;
        DrawTankPart(chassis, x, y, feet, e.Heading, hit, opacity, m_hullSlices[body]);
        int gun = e.DriverGone ? Fade(6 - (tick - e.LostGun), 6) : 256;
        if (gun > 0)
            DrawTankPart(Pose(Kind.Wall, turret, 0), x, y, feet, e.Turret, hit, opacity * gun / 256, m_gunSlices[turret]);
    }

    private void DrawEnemy(Enemy e, Arena game, int opacity = 256)
    {
        int x = (int)Math.Round(e.Position.X), y = (int)Math.Round(e.Position.Y);
        // Walk into view during the door opening, reaching the spawn point
        // just before the enemy becomes vulnerable.
        if (e.Gate >= 0 && e.Age < 11)
        {
            int remaining = 11 - e.Age;
            switch (e.Gate)
            {
                case 0: x -= remaining * 2; break;
                case 1: x += remaining * 2; break;
                case 2: y -= remaining * 4; break;
                case 3: y += remaining; break;
            }
        }
        int direction = Clock(e.Facing);
        int t = e.Age + e.Seed;
        int walk = (int)(e.WalkTicks * game.Difficulty.EnemySpeed);
        int hit = (int)(128 * e.HitIntensity(game.Tick));
        if (e.Gate >= 0) opacity = opacity * Fade(e.Age + 1, 6) / 256;
        bool right = e.Facing.X > 0;
        switch (e.Type)
        {
            case Kind.Grunt:
                if (e.Swing > 0)
                {
                    int pose = (48 - e.Swing) / 4;
                    var swing = e.Facing.Y < 0 ? Animation("BAT", s_bat[pose % s_bat.Length]) : Animation("SWING", s_swing[pose]);
                    Body(Art.Uniform(swing, e.AlternatePalette), x, y, right, opacity: opacity);
                }
                else
                {
                    int duration = e.Level < 2 ? 5 : e.Level < 5 ? 4 : 3;
                    int strideTicks = 7 * duration;
                    int phase = (e.Gate >= 0 ? t : walk) % strideTicks;
                    int step = e.TurnTicks > 0 ? 10 : phase * 10 / strideTicks;
                    var grunt = m_grunts[Array.IndexOf(s_directions, direction), step, e.AlternatePalette ? 1 : 0];
                    Body(grunt, x, y, right, 0xffffff, tintAmount: hit, opacity: opacity);
                }
                break;
            case Kind.Heavy:
                // Three smooth warning pulses during the 60-tick fuse. Start dark
                // and build to a final red peak as the shrapnel is released.
                float fuse = Math.Clamp(-e.Attack / 60f, 0, 1);
                float wave = 0.5f - 0.5f * MathF.Cos(fuse * 7 * MathF.PI);
                int red = (int)((96 + 48 * fuse) * wave);
                int amount = red + hit - red * hit / 256;
                int tint = amount == 0 ? 0 : Blend(0xff2310, 0xffffff, hit * 256 / amount);
                // Hold the last stride while the fuse counts down.
                int stride = e.Seed + (int)((e.Age + Math.Min(0, e.Attack)) * game.Difficulty.EnemySpeed);
                if (e.Attack < -40) x += e.Attack / 2 % 2 == 0 ? 1 : -1;
                Body(Art.Uniform(Pose(e.Type, direction, stride / 7 % 5), e.AlternatePalette), x, y, right, tint, tintAmount: amount, opacity: opacity);
                break;
            case Kind.Tank:
                DrawTank(e, x, y, game.Tick, hit, opacity, walk);
                break;
            case Kind.Wall:
                DrawShadedSprite(Frame, s_mount, x, y - 4, opacity: opacity);
                var gun = Pose(e.Type, direction, 0);
                // Aim around the socket. Centring the cropped view lets the barrel
                // pull the turret off the mount as it turns.
                int gunX = x + gun.Width / 2 - gun.HorizontalAnchor(right) + (right ? 1 : 0);
                int gunY = y + gun.Height / 2 - gun.AnchorY - 61 + 8;
                DrawShadedSprite(Frame, gun, gunX, gunY, right, 0xffffff, tintAmount: hit, opacity: opacity);
                break;
            case Kind.Mine:
                DrawShadedSprite(Frame, s_mine, x, y, opacity: opacity);
                int pulse = (int)(155 + 97 * MathF.Sin(t * 0.16f));
                for (int dx = -1; dx <= 1; dx++)
                {
                    ref int led = ref Frame[(y - 1) * Width + x + dx];
                    led = Blend(led, 0xff4315, pulse * opacity / 256);
                }
                break;
            case Kind.Swarm:
                DrawAttackDrone(x, y, t, hit, opacity);
                break;
            case Kind.Boss:
                DrawBoss(e, x, y - 70, game, hit, opacity);
                break;
        }
    }

    private void DrawBoss(Enemy boss, int x, int y, Arena game, int hit, int opacity)
    {
        int tick = game.Tick;
        if (game.BossDeath > 0) opacity = opacity * Fade(Arena.CollapseDuration - game.BossDeath, 23) / 256;
        int Remaining(int lost) => lost < 0 ? 256 : Fade(10 - (tick - lost), 10);
        int torso = Remaining(boss.LostRibs);
        int chest = Remaining(boss.LostChest);
        int head = Remaining(boss.LostHead);
        const int tint = 0xff2310;
        int track = 1 + boss.Age / 6 % 3;
        var tread = Animation("TRD", track);
        int ground = y - tread.AnchorY + tread.Bottom;
        // Much of the boss's height on screen is the depth of the chassis.
        // A full-height projection would land beyond the front wall.
        void Part(Sprite sprite, bool flip, int color = 0, int strength = 256) =>
            Body(sprite, x, y, flip, color, ground, massive: true, tintAmount: hit, opacity: opacity * strength / 256);
        for (int side = 0; side < 2; side++)
        {
            bool flip = side != 0;
            Part(Art["MTNK1A"], flip);
            Part(Art[track switch { 1 => "TRD1A", 2 => "TRD2A", _ => "TRD3A" }], flip);
            Part(tread, flip);
            TrackShadow(x + (flip ? 1 : -1) * tread.Width / 2, ground, opacity);
            if (chest < 256) Part(Art["TRS1A"], flip, tint, torso);
            if (chest > 0) Part(Art["TRS1"], flip, tint, chest);
            int arm = Remaining(flip ? boss.LostRightArm : boss.LostLeftArm);
            if (arm > 0)
                Part(Animation("MARM", boss.ArmPose), flip, tint, arm);
        }
        DrawShadedSprite(Frame, Art[boss.Attack < 12 ? "BELLY2" : "BELLY1"], x, y + 70, tint: tint, ground: ground, tintAmount: hit, opacity: opacity * chest / 256);
        if (head < 256 && torso > 0) DrawSocket(x, y + 31, opacity * torso / 256);
        if (head > 0) Part(Art[boss.Attack < 14 ? "MUG1C" : "MUG1"], false, tint, head);
        foreach (var gun in game.Gunners)
        {
            int strength = Remaining(gun.LostGun) * Fade(48 - game.BossDeath, 15) / 256;
            if (strength == 0) continue;
            int view = Math.Min(gun.Turret, 16 - gun.Turret);
            Body(Animation("CREW", view), (int)gun.Position.X, (int)gun.Position.Y - 52,
                gun.Turret is > 0 and < 8, 0xffffff, ground, massive: true,
                tintAmount: (int)(128 * gun.HitIntensity(tick)), opacity: opacity * strength / 256);
        }
    }
}
