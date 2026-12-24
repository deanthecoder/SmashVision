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
    // Pre-render one tumble per flight. The light stays above the shell as the fuse turns.
    private static readonly Sprite[] s_grenades = Enumerable.Range(0, Shot.GrenadeFlight)
        .Select(GrenadeFrame).ToArray();

    private static Sprite GrenadeFrame(int age)
    {
        float t = age / (float)Shot.GrenadeFlight;
        float scale = Math.Min(1, 0.4f + 3 * Math.Min(t, 1 - t));
        var rotation = Matrix3x2.CreateRotation(-MathF.Tau * t);
        var pixels = new int[11 * 11];
        for (int y = -5; y <= 5; y++)
        for (int x = -5; x <= 5; x++)
        {
            var point = new Vector2(x, y) / scale;
            var local = Vector2.Transform(point, rotation);
            float u = Math.Abs(local.X), v = local.Y;
            float radius = point.LengthSquared();
            int colour;
            if (v < -2.3f && v >= -5 && u < 1.7f)
                colour = v < -3.8f ? 0xffce56 : 0x8a9aab;
            else if (radius <= 15)
            {
                bool seam = u < 0.42f || Math.Abs(v) < 0.42f;
                float light = Math.Clamp(0.62f - (point.X + point.Y) * 0.12f, 0, 1);
                colour = radius > 12 ? 0x091317 : seam ? 0x214625 : Blend(0x165022, 0xa9ec36, (int)(light * 256));
                if (Vector2.DistanceSquared(point, new(-1.3f, -1.9f)) < 1.6f) colour = 0xf6ffaf;
            }
            else continue;
            pixels[(y + 5) * 11 + x + 5] = colour | unchecked((int)0xff000000);
        }
        return new Sprite(11, 11, 0, 0, pixels);
    }

    private static Vector3 ShotColour(Shot shot) => shot.Hostile ? new(78, 17, 4) : shot.Weapon switch
    {
        Bonus.Spray => new(12, 43, 69),
        Bonus.Ricochet => new(5, 68, 96),
        Bonus.Seeker => new(76, 12, 43),
        Bonus.Nonstop => new(32, 31, 92),
        Bonus.Pod => new(15, 67, 24),
        _ => new(61, 35, 5)
    };

    private void DrawGrenadeShadow(Shot shot)
    {
        // Keep the shadow on the floor, softening and widening it as the grenade rises.
        var centre = new Vector2(shot.ProjectedPosition.X, shot.Position.Y + 3);
        float height = shot.Height / Shot.GrenadePeak;
        float radius = 3 + 2.5f * height;
        float opacity = (192 - 62 * height) * GrenadeOpacity(shot) / 256;
        for (int y = (int)centre.Y - 4; y <= (int)centre.Y + 4; y++)
        for (int x = (int)centre.X - 6; x <= (int)centre.X + 6; x++)
        {
            if (!IsFloor(x, y)) continue;
            float dx = x - centre.X, dy = (y - centre.Y) * 1.55f;
            float falloff = 1 - (dx * dx + dy * dy) / (radius * radius);
            if (falloff <= 0) continue;
            ref int pixel = ref m_scenery[y * Width + x];
            pixel = Blend(pixel, unchecked((int)0xff010207), (int)(opacity * falloff * falloff));
        }
    }

    private static int GrenadeOpacity(Shot shot) =>
        Fade(Math.Min(shot.Age, shot.Fuse - shot.Age), 4);

    private void DrawGrenade(Shot shot)
    {
        var position = shot.ProjectedPosition;
        int frame = shot.Velocity.X < 0 && shot.Age > 0 ? Shot.GrenadeFlight - shot.Age : shot.Age;
        s_grenades[frame].Centre(Frame, (int)position.X, (int)position.Y - (int)shot.Height, opacity: GrenadeOpacity(shot));
    }

    private void DrawShot(Shot shot)
    {
        var position = shot.ProjectedPosition;
        // Trail particles follow the actual direction of travel, including free aim and ricochets.
        var direction = shot.Velocity.LengthSquared() > 0 ? Vector2.Normalize(shot.Velocity) : Vector2.Zero;
        var colour = ShotColour(shot);
        float radius = shot.Hostile ? 2.3f : shot.Weapon switch
        {
            Bonus.Pod => 2.1f + 0.35f * MathF.Sin(shot.Age * 0.7f),
            Bonus.Nonstop => 1.6f,
            Bonus.Ricochet => 1.55f,
            Bonus.Seeker => 0.95f,
            Bonus.Spray => 1.25f,
            _ => 1.05f
        };
        int length = shot.Hostile ? 4 : shot.Weapon switch
        {
            Bonus.Pod => 4, Bonus.Nonstop => 13, Bonus.Spray => 6,
            Bonus.Ricochet => 11, Bonus.Seeker => 4, _ => 9
        };
        // Trim the trail to the distance travelled since leaving the barrel.
        if (shot.LaunchOffset != Vector2.Zero)
            length = Math.Min(length, (int)(shot.Velocity.Length() * (shot.Age - 0.5f)));
        for (int i = length; i >= 1; i--)
        {
            float t = 1 - i / (length + 1f);
            Particle(position - direction * i, radius * (0.45f + 0.55f * t), colour * (2.7f * t), t * t);
        }
        Particle(position, radius, colour * 3.8f, 1);
    }

    private void Particle(Vector2 position, float radius, Vector3 colour, float heat)
    {
        int left = Math.Max(0, (int)(position.X - radius - 1));
        int right = Math.Min(Width - 1, (int)(position.X + radius + 1));
        int bottom = Math.Min(Height - 1, (int)(position.Y + radius + 1));
        for (int y = Math.Max(0, (int)(position.Y - radius - 1)); y <= bottom; y++)
        for (int x = left; x <= right; x++)
        {
            float dx = x - position.X, dy = y - position.Y;
            float d = MathF.Sqrt(dx * dx + dy * dy) / radius;
            if (d >= 1.35f) continue;
            int index = y * Width + x;
            ref int pixel = ref Frame[index];
            float core = Math.Max(0, 1 - d) * heat;
            var spill = colour * Math.Min(1, 1.35f - d) + new Vector3(240 * core);
            pixel = LitPixel(pixel == 0 ? m_scenery[index] : pixel, spill);
        }
    }
}
