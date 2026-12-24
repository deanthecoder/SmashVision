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
    // Heights are in sprite pixels. The floor is foreshortened in the camera view.
    private static readonly (int X, int Y)[] s_lights = [(200, -24), (-14, 115), (414, 115)];
    // One byte per lamp, with the high byte reserved for ambient shade.
    private const int AmbientMask = 255 << 24;
    private readonly int[] m_shadowMask = new int[Width * Height];
    private readonly int[] m_shadowBlur = new int[Width * Height];
    private readonly int[] m_roomLight = new int[Width * Height];
    private readonly int[] m_lightWeights = new int[Width * Height];
    // Partial silhouettes also transmit the light and fire behind them.
    private readonly byte[] m_actorTransparency = new byte[Width * Height];
    private readonly int[] m_actorLight = new int[Width * Height];
    private readonly float[] m_spotlight = new float[Width * Height];
    private readonly Dictionary<int, (int Height, Sprite Mask)[]> m_hullSlices = new(), m_gunSlices = new();
    private const float PlayerAmbient = 0.89f, EnemyAmbient = 0.69f;

    internal const int BoardLeft = 140, BoardRight = 259, BoardBottom = 82;
    internal static bool IsFloor(int x, int y) =>
        x >= Left && x <= Right && y >= Top && y <= Bottom &&
        (y >= BoardBottom || x is >= BoardLeft and <= BoardRight); // Exclude the scoreboard housings.

    // The arena tiles paint the shade up to row 96 and 42 pixels in from
    // either side. Feather across those edges for sprites straddling them.
    private static float Exposure(int x, int y) =>
        Math.Clamp(Math.Min((y - 89) / 14f, (Math.Min(x, Width - 1 - x) - 37) / 10f), 0, 1);

    private void SetUpLighting()
    {
        foreach (int view in s_tankViews)
        {
            m_hullSlices[view] = Slices($"HULL{view}", 1, 5, 9);
            m_gunSlices[view] = Slices($"GUN{view}", 11, 13, 17);
        }

        (int, Sprite)[] Slices(string prefix, params int[] heights) =>
            heights.Select(h => (h, Art[$"{prefix}_{h}"])).ToArray();

        Span<float> power = stackalloc float[s_lights.Length];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            int i = y * Width + x;
            float total = 0;
            for (int k = 0; k < s_lights.Length; k++)
            {
                var light = s_lights[k];
                int dx = x - light.X, dy = y - light.Y;
                power[k] = 1 / (1 + (dx * dx + dy * dy * 1.65f) / 20000f);
                total += power[k];
            }

            // Each shadow removes that lamp's share of direct light. Keep a little
            // ambient fill even at the feet, where all three silhouettes meet.
            float direct = 0.08f;
            foreach (float p in power) direct += p * p;
            float exposure = Exposure(x, y);
            for (int k = 0; k < power.Length; k++)
                m_lightWeights[i] |= (int)(255 * exposure * power[k] * power[k] / direct) << (k * 8);

            m_actorLight[i] = (int)(78 + (0.34f + 0.66f * exposure) * 197 * total);
            // Keep the painted wall shadows. Cool the metal, letting more light
            // reach the middle of the playing surface than the unlit corners.
            float edge = Math.Clamp(Math.Min(Math.Min(x, Width - x), Math.Min(y, Height - y)) / 65f, 0, 1);
            int lightLevel = Math.Min(235, (int)(64 + 100 * total + 64 * edge));
            if (IsFloor(x, y)) lightLevel = lightLevel * 3 / 4;
            m_roomLight[i] = (int)MathF.Round(lightLevel * AmbientVisibility(x, y));
        }
    }

    // Bake the loss of ambient light at the arena's fixed seams. Distances
    // are in artwork coordinates, before perspective moves the walls.
    private static float AmbientVisibility(int x, int y)
    {
        static float Contact(float distance, float radius)
        {
            float t = Math.Max(0, 1 - distance / radius);
            return t * t;
        }

        int side = Math.Min(x, Width - 1 - x);
        if (side < 12 || y < 11 || y > Bottom) return 1;

        if (y < Top)
        {
            // The two wall faces meet along a diagonal behind each scoreboard.
            float seam = Left - (Top - y) * 16f / (Top - 11);
            return 1 - 0.22f * Contact(Math.Abs(side - seam), 18)
                     - 0.12f * Contact(Top - y, 10);
        }

        float visibility = 1 - 0.16f * Contact(Math.Abs(side - Left), 18);
        visibility *= 1 - 0.16f * Contact(Bottom - y, 17);
        if (IsFloor(x, y))
        {
            visibility *= 1 - 0.15f * Contact(y - Top, 14);
            // Distance to the nearest raised scoreboard, including its outer corner.
            int dx = Math.Max(0, side - 139), dy = Math.Max(0, y - 81);
            visibility *= 1 - 0.22f * Contact(MathF.Sqrt(dx * dx + dy * dy), 16);
        }
        return visibility;
    }

    private Vector2 m_leftPool, m_rightPool;

    private void SweepSpotlights(Arena game)
    {
        // The two beams drift independently. Pause freezes them with the action.
        float t = (float)(game.Tick / Arena.ArcadeHz);
        Array.Clear(m_spotlight);
        float focus = game.State is Phase.Exit or Phase.Travel or Phase.Won
            ? Math.Clamp((game.Tick - game.RoomClearedAt) / 29f, 0, 1) : 0;
        focus = focus * focus * (3 - 2 * focus);
        var target = Vector2.Clamp(game.Player, new(34, 56), new(366, 233));
        m_leftPool = Vector2.Lerp(new(200 + 101 * MathF.Sin(t * 0.75f + 1.88f), 148 + 37 * MathF.Sin(t * 0.94f - 0.21f)), target, focus);
        m_rightPool = Vector2.Lerp(new(200 - 117 * MathF.Cos(t * 0.61f + 0.43f), 153 + 42 * MathF.Cos(t * 0.82f + 0.61f)), target, focus);
        AddSpotlight(m_leftPool.X, m_leftPool.Y);
        AddSpotlight(m_rightPool.X, m_rightPool.Y);
    }

    private void AddSpotlight(float cx, float cy)
    {
        // Soft, foreshortened pools. The floor and actors share the same samples.
        const int radius = 70;
        int left = Math.Max(0, (int)cx - radius), right = Math.Min(Width - 1, (int)cx + radius);
        for (int y = Math.Max(0, (int)cy - radius); y <= Math.Min(Height - 1, cy + radius); y++)
        {
            float dy = (y - cy) * (y - cy) * 2.1f;
            for (int x = left; x <= right; x++)
            {
                float d = (x - cx) * (x - cx) + dy;
                if (d >= radius * radius) continue;
                float r = MathF.Sqrt(d);
                float fade = Math.Min(1, (radius - r) / 44);
                m_spotlight[y * Width + x] += fade * fade * (3 - 2 * fade) * (1 - 0.003f * r);
            }
        }
    }

    private void LightRoom(Arena game)
    {
        SweepSpotlights(game);
        for (int i = 0; i < Frame.Length; i++)
        {
            int c = Frame[i], light = m_roomLight[i];
            int mark = game.Debris.Damage[i];
            if (mark != 0 && !(m_breached && i / Width < Top && i % Width is >= 130 and < 270))
                c = Blend(c, mark, mark >>> 24);
            int r = ((c >> 16) & 255) * (light - 17) >> 8;
            int g = ((c >> 8) & 255) * light >> 8;
            int b = (c & 255) * (light + 21) >> 8;
            int pixel = (255 << 24) | (r << 16) | (g << 8) | b;
            var stain = game.Debris.Blood[i];
            if (stain.Red != 0 && game.Tick >= stain.Tick)
            {
                // Stains dry in place on the artwork, before shadows and wall projection.
                float wet = Math.Max(0, 1 - (game.Tick - stain.Tick) / 330f);
                int red = (int)(stain.Red * (0.38f + 0.62f * wet) * light / 128);
                pixel = Blend(pixel, (red << 16) | 0x0309, 176);
            }
            int x = i % Width, y = i / Width;
            bool floor = IsFloor(x, y);
            float ambient = floor ? 0.83f : 0.61f;
            pixel = (255 << 24) | ((int)(((pixel >> 16) & 255) * ambient * 0.92f) << 16)
                    | ((int)(((pixel >> 8) & 255) * ambient) << 8) | (int)((pixel & 255) * ambient * 1.05f);
            if (floor)
            {
                float beam = m_spotlight[i];
                if (beam > 0) pixel = LitPixel(pixel, new Vector3(r * 0.64f, g * 0.78f, b * 0.94f) * beam);
            }
            else
                pixel = LightSteel(pixel, x, y);
            Frame[i] = pixel;
        }
    }

    private void Body(Sprite part, int x, int y, bool mirror, int tint = 0, int? ground = null, bool massive = false, bool player = false, int tintAmount = 128, int opacity = 256)
    {
        if (opacity == 0) return;
        bool anchored = ground.HasValue;
        int left = x - (anchored ? part.HorizontalAnchor(mirror) : part.Width / 2);
        int top = y - (anchored ? part.AnchorY : part.Height / 2);
        int feet = ground ?? top + part.Bottom;
        int weights = m_lightWeights[Math.Clamp(feet, 0, Height - 1) * Width + Math.Clamp(x, 0, Width - 1)];
        DrawLitBody(Frame, part, left, top, mirror, x, feet, weights, tint, player ? PlayerAmbient : EnemyAmbient, tintAmount, opacity);

        // Union the silhouettes for each lamp before softening them. Crossing
        // shadows and multi-part sprites can only block a given lamp once.
        for (int k = 0; k < s_lights.Length; k++)
        {
            int mask = 255 << (k * 8);
            int blocked = ((weights >> (k * 8) & 255) * opacity >> 8) << (k * 8);
            if (blocked == 0) continue;
            var light = s_lights[k];
            float dx = (x - light.X) / 204f;
            float dy = (feet - light.Y) / 235f;
            // Turn some of the sprite's width into depth when seen side-on
            // by a lamp. Keep the feet fixed as the silhouette turns.
            float side = dx / MathF.Sqrt(dx * dx + dy * dy + 0.04f);
            for (int row = 0; row < part.Height; row++)
            {
                float h = Math.Max(0, feet - (top + row)) * (massive ? 0.48f : 1);
                int sy = feet + (int)MathF.Round(h * dy);
                int origin = left + (int)MathF.Round(h * dx);
                int src = row * part.Width;
                float turn = side * Math.Min(1, h / 6f);
                // Strengthen contact at the boots, fading back to the normal shadow up the legs.
                float contact = player && anchored ? Math.Max(0, 1 - h / 12) : 0;
                for (int u = 0; u < part.Width; u++)
                {
                    if (part.Pixels[src + (mirror ? part.Width - 1 - u : u)] == 0) continue;
                    float offset = (left + u - x) * turn;
                    int px = origin + u - (int)MathF.Round(offset * turn * 0.4f);
                    int py = sy - (int)MathF.Round(offset * 0.55f);
                    if (px < Left || px > Right || py < Top || py > Bottom) continue;
                    // Both the caster and the receiving floor must see this lamp.
                    int i = py * Width + px;
                    int shade = Math.Min(blocked, m_lightWeights[i] & mask);
                    if (contact > 0) shade = Math.Min((int)(shade * (1 + 0.6f * contact)), mask) & mask;
                    // The boss's broad chassis blocks more of the surrounding fill.
                    if (massive) shade = Math.Min(shade * 2, mask);
                    BlockLamp(i, mask, shade);
                }
            }
        }
    }

    private void BlockLamp(int i, int mask, int shade)
    {
        if ((uint)shade > (uint)(m_shadowMask[i] & mask))
            m_shadowMask[i] = (m_shadowMask[i] & ~mask) | shade;
    }

    // A tank occupies a patch of floor. Project horizontal slices from its
    // pivot instead of treating the near end of both tracks as a pair of feet.
    private void DrawTankPart(Sprite part, int x, int y, int feet, int heading, int hit, int opacity,
        (int Height, Sprite Mask)[] slices)
    {
        if (opacity == 0) return;
        bool mirror = heading is > 0 and < 8;
        int pivot = mirror ? x + 1 : x;
        int weights = m_lightWeights[Math.Clamp(feet, 0, Height - 1) * Width + Math.Clamp(pivot, 0, Width - 1)];
        DrawLitBody(Frame, part, pivot - part.HorizontalAnchor(mirror), y - 61 - part.AnchorY,
            mirror, pivot, feet, weights, 0xffffff, EnemyAmbient, hit, opacity);
        ProjectSlices(x, y, mirror, weights, opacity, slices);
    }

    private void ProjectSlices(int x, int y, bool mirror, int weights, int opacity, (int Height, Sprite Mask)[] slices)
    {
        int pivot = mirror ? x + 1 : x;
        for (int k = 0; k < s_lights.Length; k++)
        {
            int shift = k * 8, mask = 255 << shift;
            int blocked = ((weights >> shift & 255) * opacity >> 8) << shift;
            if (blocked == 0) continue;
            float dx = (x - s_lights[k].X) / 204f;
            float dy = (y - s_lights[k].Y) / 235f;
            foreach (var (height, slice) in slices)
            {
                int left = pivot - slice.HorizontalAnchor(mirror) + (int)MathF.Round(height * dx);
                int top = y - slice.AnchorY + (int)MathF.Round(height * dy);
                for (int v = Math.Max(0, Top - top); v < slice.Height && top + v <= Bottom; v++)
                for (int u = Math.Max(0, Left - left); u < slice.Width && left + u <= Right; u++)
                {
                    if (slice.Pixels[v * slice.Width + (mirror ? slice.Width - 1 - u : u)] == 0) continue;
                    int i = (top + v) * Width + left + u;
                    BlockLamp(i, mask, Math.Min(blocked, m_lightWeights[i] & mask));
                }
            }
        }
    }

    private void DrawShadedSprite(int[] target, Sprite sprite, int x, int y, bool mirror = false, int tint = 0, int? ground = null, int tintAmount = 128, int opacity = 256)
    {
        int left = x - sprite.Width / 2, top = y - sprite.Height / 2;
        int feet = ground ?? top + sprite.Bottom;
        int weights = m_lightWeights[Math.Clamp(feet, 0, Height - 1) * Width + Math.Clamp(x, 0, Width - 1)];
        DrawLitBody(target, sprite, left, top, mirror, x, feet, weights, tint, target == Frame ? EnemyAmbient : 1, tintAmount, opacity);
    }

    private void DrawLitBody(int[] target, Sprite part, int left, int top, bool mirror, int centre, int feet, int weights, int tint, float ambient, int tintAmount, int opacity)
    {
        int floorRow = Math.Clamp(feet, 0, Height - 1) * Width;
        // Use the same light balance across all parts of a pose, including
        // independently aimed arms. Brighten the side facing the dominant lamp.
        int side = (weights >> 16) - ((weights >> 8) & 255);
        int overhead = weights & 255;
        int end = Math.Min(part.Width, Width - left);
        int bottom = Math.Min(part.Height, Height - top);
        for (int row = Math.Max(0, -top); row < bottom; row++)
        {
            int start = (top + row) * Width + left;
            int height = feet - top - row;
            int up = Math.Clamp(height - 10, -10, 12);
            // A tall sprite can overlap a sign while standing well out in the room.
            // Fade just the display spill above a normal character's height.
            float above = Math.Max(0, height - 28) / 16f;
            float sign = s_spill[top + row] / (1 + above * above);
            for (int u = Math.Max(0, -left); u < end; u++)
            {
                int c = part.Pixels[row * part.Width + (mirror ? part.Width - 1 - u : u)];
                if (c == 0) continue;
                int i = start + u;
                int across = Math.Clamp(left + u - centre, -7, 7);
                int gain = m_actorLight[i] + side * across / 22 + overhead * up / 44;
                gain = (int)(gain * ambient + 87 * m_spotlight[floorRow + left + u]);
                int r = Illuminate((c >> 16) & 255, gain - 13);
                int g = Illuminate((c >> 8) & 255, gain);
                int b = Illuminate(c & 255, gain + 9);
                int pixel = (255 << 24) | (r << 16) | (g << 8) | b;
                // Keep the dark outlines and roll off the light on bright armour.
                var incident = m_dynamicLight[i] + m_displayColumns[left + u] * sign;
                if (incident != Vector3.Zero)
                {
                    float reflectance = Math.Min(1, Math.Max(r, Math.Max(g, b)) / 84f);
                    var light = incident * (reflectance * 2.4f);
                    var white = new Vector3(255);
                    pixel = LitPixel(pixel, light / (white + light) * (white - new Vector3(r, g, b)));
                }
                if (tint != 0 && tintAmount != 0) pixel = Blend(pixel, tint, tintAmount);
                if (target == Frame)
                {
                    int transparent = target[i] == 0 ? 256 : m_actorTransparency[i];
                    m_actorTransparency[i] = (byte)(transparent * (256 - opacity) >> 8);
                }
                target[i] = opacity == 256 ? pixel : Blend(target[i] == 0 ? m_scenery[i] : target[i], pixel, opacity);
            }
        }
    }

    // Roll off highlights so the brightest lamp still shows the palette detail.
    private static int Illuminate(int channel, int gain) =>
        gain <= 256 ? channel * gain >> 8 : channel + (channel * (255 - channel) * (gain - 256) >> 16);

    private void TrackShadow(int x, int y, int opacity)
    {
        // The low contact shadow stays under each tread even near the front wall.
        for (int v = -7; v <= 7; v++)
        for (int u = -22; u <= 22; u++)
        {
            float strength = 1 - u * u / 484f - v * v / 49f;
            if (strength <= 0 || !IsFloor(x + u, y + v)) continue;
            ref int pixel = ref m_scenery[(y + v) * Width + x + u];
            pixel = Blend(pixel, unchecked((int)0xff03050a), (int)(strength * 150 * opacity / 256));
        }
    }

    private void ShadeFloor(Arena game)
    {
        // Separable 1-2-1 blur. Combine the blocked lamps in the horizontal pass.
        for (int y = Top; y <= Bottom; y++)
        {
            int previous = 0, current = 0;
            for (int x = Left; x <= Right + 1; x++)
            {
                int i = y * Width + x;
                int mask = m_shadowMask[i];
                int value = Math.Min(255, (mask & 255) + ((mask >> 8) & 255) + ((mask >> 16) & 255) + (mask >>> 24));
                m_shadowMask[i] = 0;
                m_shadowBlur[i - 1] = previous + current * 2 + value;
                previous = current;
                current = value;
            }
        }

        for (int y = Top; y <= Bottom; y++)
        for (int x = Left; x <= Right; x++)
        {
            if (!IsFloor(x, y)) continue;
            int i = y * Width + x;
            int shade = (m_shadowBlur[i - Width] + 2 * m_shadowBlur[i] + m_shadowBlur[i + Width]) >> 4;
            // Retain some reflected light under the strongest shadows.
            int opacity = shade - (shade * shade >> 9);
            ref int pixel = ref m_scenery[i];
            if (opacity > 0) pixel = Blend(pixel, unchecked((int)0xff03050a), opacity);
            // Projectiles can light a shadow. Recesses in the floor reflect less.
            var light = m_dynamicLight[i] + m_displayColumns[x] * s_spill[y];
            if (light != Vector3.Zero)
                pixel = LitPixel(pixel, light * Math.Min(1, (((pixel >> 8) & 255) + 8) / 36f));

            var stain = game.Debris.Blood[i];
            int age = game.Tick - stain.Tick;
            if (stain.Red == 0 || age < 0 || age >= 330) continue;
            // Broken highlights follow the moving beams and nearby muzzle flashes.
            // A little surface grain prevents the whole puddle turning silver.
            float wet = 1 - age / 330f;
            float grain = ((stain.Red * 31 + x / 3 + y * 17) & 31) / 31f;
            float highlight = Math.Min(1.25f, m_spotlight[i]);
            var reflection = new Vector3(36, 39, 49) * (highlight * highlight) + light * 0.85f;
            pixel = LitPixel(pixel, reflection * (wet * wet * (0.14f + grain * grain * grain) * (1 - opacity / 256f)));
        }
    }
}
