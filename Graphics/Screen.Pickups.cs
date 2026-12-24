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
using DTC.Core.Gaming;

namespace SmashTV;

internal sealed partial class Screen
{
    private static int PickupColour(Bonus type) => type switch
    {
        Bonus.Cash or Bonus.Ring or Bonus.Pod or Bonus.Helper => 0x5affac,
        Bonus.Spray => 0x60cfff,
        Bonus.Ricochet => 0x22faff,
        Bonus.Seeker => 0xff448e,
        Bonus.Nonstop => 0xd881ff,
        Bonus.Shoes or Bonus.Grenade => 0xa2ff50,
        Bonus.Blade => 0xff8134,
        Bonus.Player => 0xff4268,
        _ => 0xffcc55
    };

    private static float ItemPulse(Item item, int tick)
    {
        float idle = 0.8f + 0.2f * MathF.Sin((tick + item.GlintPhase) * 0.085f);
        float warning = 0.55f + 0.45f * MathF.Cos(tick * MathF.Tau / 12);
        return float.Lerp(idle, warning, Fade(90 - (item.Expires - tick), 15) / 256f);
    }

    private static int ItemOpacity(Item item, int tick)
    {
        int left = item.Expires - tick;
        int fade = Math.Min(Fade(Item.Duration(item.Type) - left + 1, 10), Fade(left, 16));
        float warning = Fade(90 - left, 15) / 256f;
        return (int)(fade * (1 - 0.73f * warning * (1 - ItemPulse(item, tick))));
    }

    private void LightItem(Item item, int tick)
    {
        if (item.Type >= Bonus.Cash) return;
        int colour = PickupColour(item.Type);
        var light = new Vector3((colour >> 16) & 255, (colour >> 8) & 255, colour & 255);
        bool chip = item.Type == Bonus.Chip;
        AddLight(item.Position, chip ? 38 : 29, light * ((chip ? 0.42f : 0.19f) * ItemPulse(item, tick) * ItemOpacity(item, tick) / 256));
    }

    private void DrawItem(Item item, int tick)
    {
        var sprite = Art[item.Type];
        int x = (int)item.Position.X, y = (int)item.Position.Y;
        int left = x - sprite.Width / 2, top = y - sprite.Height / 2;
        int opacity = ItemOpacity(item, tick);
        if (opacity == 0) return;
        // A soft contact shadow just below the lower bevel.
        for (int v = -2; v <= 2; v++)
        for (int u = -sprite.Width / 2 - 2; u <= sprite.Width / 2 + 2; u++)
        {
            float edge = Math.Min(1, (sprite.Width / 2 + 3 - Math.Abs(u)) / 4f);
            ref int ground = ref m_scenery[(top + sprite.Height + v) * Width + x + u];
            ground = Blend(ground, Black, (int)((3 - Math.Abs(v)) * 42 * edge * opacity / 256));
        }

        DrawShadedSprite(m_scenery, sprite, x, y, opacity: opacity);
        float pulse = ItemPulse(item, tick);
        bool panel = item.Type < Bonus.Cash;
        float sweep = (tick + item.GlintPhase + x) % 144 * 1.6f - 6;
        if (!panel && sweep > sprite.Width + sprite.Height) return;
        for (int v = 0; v < sprite.Height; v++)
        for (int u = 0; u < sprite.Width; u++)
        {
            int ink = sprite.Pixels[v * sprite.Width + u];
            if (ink == 0) continue;
            ref int pixel = ref m_scenery[(top + v) * Width + left + u];
            if (panel)
            {
                // Light the display and its two LEDs, leaving the case in the room lighting.
                bool display = u is >= 3 and <= 15 && v is >= 3 and <= 15;
                if (display || (v is 1 or 17 && u is >= 6 and <= 12))
                    pixel = Blend(pixel, ink, (int)(205 * pulse * opacity / 256));
            }
            else
            {
                float shine = Math.Max(0, 1 - Math.Abs(u + v * 0.55f - sweep) / 2.6f);
                if (shine > 0 && (ink & 0xff00) >= 0x6000)
                    pixel = Blend(pixel, 0xfffbd5, (int)(shine * 175 * opacity / 256));
            }
        }
    }

    private static Vector2 PickupTarget(Arena game, Bonus type)
    {
        if (type >= Bonus.Key) return new(88, 60);
        var chest = game.Player - new Vector2(0, 3);
        if (type is not (Bonus.Spray or Bonus.Grenade or Bonus.Nonstop or Bonus.Pod or Bonus.Ricochet or Bonus.Seeker)) return chest;
        return Vector2.Lerp(chest, game.Player + MuzzleOffset(game.Aim, type), 0.52f);
    }

    private static Vector2 PickupPath(PickupTransfer pickup, Vector2 target, float t)
    {
        var bend = new Vector2(10 * pickup.Direction, -16);
        return Vector2.Lerp(pickup.Item.Position, target, t * t) + bend * (4 * t * (1 - t));
    }

    private void LightPickup(Arena game, PickupTransfer pickup)
    {
        int age = game.Tick - pickup.Start;
        int colour = PickupColour(pickup.Item.Type);
        var light = new Vector3((colour >> 16) & 255, (colour >> 8) & 255, colour & 255);
        var target = PickupTarget(game, pickup.Item.Type);
        float t = Math.Clamp((age - 4) / 16f, 0, 1);
        float fade = Math.Min(1, (PickupTransfer.Lifetime - age) / 16f);
        AddLight(PickupPath(pickup, target, t), 32, light * ((0.08f + 0.19f * t) * fade * fade));
    }

    // Disabuse's pixel transfer at native resolution. Reconstruct each flight
    // from the collection tick so skipped or repeated draws don't change it.
    private void DrawPickup(Arena game, PickupTransfer pickup)
    {
        var item = pickup.Item;
        var sprite = Art[item.Type];
        var target = PickupTarget(game, item.Type);
        int glow = PickupColour(item.Type);
        int age = game.Tick - pickup.Start;
        int seed = (int)item.Position.X * 397 + (int)item.Position.Y;
        for (int y = 0; y < sprite.Height; y++)
        for (int x = 0; x < sprite.Width; x++)
        {
            int index = y * sprite.Width + x;
            int colour = sprite.Pixels[index];
            if (colour == 0) continue;

            int key = seed + index * 4;
            int flight = age - (int)(ParticleNoise.RandomUnit(key) * 8);
            var offset = new Vector2(x - sprite.Width / 2, y - sprite.Height / 2);
            if (flight <= 0)
            {
                var p = item.Position + offset;
                m_scenery[(int)p.Y * Width + (int)p.X] = colour;
                continue;
            }

            int duration = 12 + (int)(ParticleNoise.RandomUnit(key + 1) * 8);
            float spread = (float)ParticleNoise.RandomUnit(key + 2);
            int past = flight - duration;
            if (past > 0 && (item.Type >= Bonus.Key || spread < 0.95f || past > 9)) continue;
            float t = Math.Min(1, flight / (float)duration);
            var (sin, cos) = MathF.SinCos(t * 5.5f * pickup.Direction);
            var spiral = new Vector2(offset.X * cos - offset.Y * sin, offset.X * sin + offset.Y * cos);
            var position = PickupPath(pickup, target, t) + spiral * ((1 - t) * (1 + 3.2f * t * spread));
            int alpha = 218;
            if (past > 0)
            {
                // A few hot flecks escape the swirl and fall away.
                float drift = (float)ParticleNoise.RandomUnit(key + 3) * 2.6f - 1.3f;
                position += new Vector2(drift, -1.85f + 0.14f * past) * past;
                alpha = (10 - past) * 22;
            }

            int px = (int)MathF.Round(position.X), py = (int)MathF.Round(position.Y);
            if (!InsideArena(px, py, true)) continue;
            colour = Blend(colour, glow, Math.Min(145, 25 * flight));
            colour = Blend(colour, 0xfff5db, (int)(155 * t));
            int i = py * Width + px;
            if (Frame[i] != 0) alpha /= 2;
            Frame[i] = Blend(Frame[i] == 0 ? m_scenery[i] : Frame[i], colour, alpha);
        }
    }
}
