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
    private const int White = unchecked((int)0xfffff5d9);
    private const int Red = unchecked((int)0xffff542e);
    private const int Black = unchecked((int)0xff090a0f);
    private readonly Dictionary<(string, int), Sprite> m_animation = new();

    private Sprite Animation(string prefix, int frame)
    {
        var key = (prefix, frame);
        if (!m_animation.TryGetValue(key, out var image))
            m_animation.Add(key, image = Art[prefix + frame]);
        return image;
    }

    private void Box(int x, int y, int width, int height, int color)
    {
        for (int row = 0; row < height; row++)
            Frame.AsSpan((y + row) * Width + x, width).Fill(color);
    }

    private void Banner(string title, string sub = null)
    {
        int width = sub == null ? 118 : 260, height = sub == null ? 31 : 47;
        int x = 199 - width / 2, y = 140 - height / 2;
        DialogShadow(Frame, x, y, width, height);
        Frame.CopyTo(m_panel.Pixels, 0);
        m_panel.Rect(x, y, width, height, 0x10141d);
        m_panel.Rect(x, y, width, 1, Amber);
        m_panel.Rect(x, y + height - 1, width, 1, 0x975128);
        CentreText(title, y + 8, 3, Amber);
        if (sub != null) CentreText(sub, y + 31, 1, White);
        m_panel.Pixels.CopyTo(Frame, 0);
    }

    private void Scoreboard(Arena game)
    {
        DrawDigits(Frame, 121, 55, game.DisplayedScore, 8, game.ScoreGlow);
        DrawStatus(game);
        DrawSegments(34, game.AmmoMeter, 0x9dffbb, 0x14d258);
        DrawSegments(271, game.RoomProgress, 0xffcd78, 0xff6318);
        Spill(35, 131, 1.5f * (1 + game.ScoreGlow * 0.65f));
        Spill(271, 367, 1.5f);
        if (game.Number == 10)
        {
            var boss = game.Enemies.Find(e => e.Type == Kind.Boss);
            Box(273, 69, 75, 3, Black);
            if (boss != null) Box(273, 69, (boss.Health * 75 + boss.MaxHealth - 1) / boss.MaxHealth, 3, Red);
        }
    }

    private void DrawSegments(int start, float amount, int top, int bottom)
    {
        for (int segment = 0; segment < 6; segment++)
        {
            int strength = (int)(Math.Clamp(amount * 6 - segment, 0, 1) * 256);
            if (strength == 0) break;
            int left = start + segment * 13;
            for (int x = Math.Max(start + 1, left); x < left + 12; x++)
            {
                int i = 70 * Width + x;
                Frame[i] = Blend(Frame[i], top, strength);
                Frame[i + Width] = Blend(Frame[i + Width], bottom, strength);
            }
        }
    }

    private readonly Sprite[] m_gatePanels = new Sprite[3];

    private void DrawGates(Arena game)
    {
        for (int side = 0; side <= 1; side++)
        {
            int lift = game.Opening(side);
            var panel = Animation("SDOOR", lift < 4 ? 1 : lift < 6 ? 2 : 3);
            m_gatePanels[side] = panel;
            panel.Draw(Frame, side == 0 ? 15 : 384 - panel.Width, 97, side == 1);
        }
        m_breached = game.WallBreached;
        if (m_breached)
        {
            DrawBreach();
            return;
        }
        int gap = game.Opening(2);
        // The open frames retain the jambs. The passages and lower sill are already in the arena.
        var gate = gap == 0 ? Art["FDR"] : Animation("FDR", Math.Min(7, gap));
        m_gatePanels[2] = gate;
        gate.Draw(Frame, 162, 17);
        gate.Draw(Frame, 238 - gate.Width, 17, true);
    }

    private void DrawImpacts(Arena game, bool castShadows)
    {
        foreach (var impact in game.Impacts)
        {
            if (impact.CastsShadow != castShadows || impact.Start > game.Tick) continue;
            var frame = Animation(impact.Sequence, 1 + (game.Tick - impact.Start) / impact.Duration);
            int x = (int)impact.Position.X, y = (int)impact.Position.Y;
            int age = game.Tick - impact.Start;
            int remaining = impact.Count * impact.Duration - age;
            if (castShadows) Body(frame, x, y, false, player: true, opacity: Fade(remaining, 15));
            else frame.Centre(Frame, x, y, opacity: Fade(Math.Min(age + 1, remaining), 3), backdrop: m_scenery);
        }
    }

    public void Draw(Arena game, bool paused, Vector2? cursor)
    {
        Floor.CopyTo(Frame, 0);
        DrawGates(game);
        Array.Clear(m_dynamicLight);
        LightCombat(game);
        if (game.LaserTick > 0) EyeBeams(game, lighting: true);
        foreach (var pickup in game.Pickups) LightPickup(game, pickup);
        LightRoom(game);
        LightFloorFixtures(game);
        foreach (var item in game.Items) LightItem(item, game.Tick);
        float blades = BladePower(game);
        if (blades > 0) LightBlades(game, blades);
        Scoreboard(game);
        PrepareScenery();
        foreach (var (actor, end) in game.FadingEnemies)
            DrawEnemy(actor, game, Fade(end - game.Tick, Arena.EnemyFadeTicks));
        foreach (var victim in game.BombVictims)
            DrawEnemy(victim.Actor, game);
        bool showPlayer = game.State is not (Phase.Dying or Phase.Over or Phase.Won);
        Enemy foreground = null;
        foreach (var enemy in game.Enemies)
        {
            if (enemy.Age < 0) continue;
            if (showPlayer && enemy.Type == Kind.Boss && game.Player.Y < enemy.Position.Y)
                foreground = enemy;
            else DrawEnemy(enemy, game);
        }
        if (showPlayer) DrawPlayer(game);
        if (foreground != null)
        {
            DrawEnemy(foreground, game);
            // A cool silhouette keeps the player visible behind the head and shoulders.
            var offset = foreground.Position - game.Player;
            int overlap = (int)Math.Min(64 - Math.Abs(offset.X), Math.Min(offset.Y, 70 - offset.Y));
            if (overlap > 0) DrawPlayer(game, Fade(overlap, 18));
        }
        foreach (var (point, velocity, age) in game.FlyingHeads)
        {
            int spin = age / 2 % 12;
            int pose = 1 + Math.Min(spin % 6, 6 - spin % 6);
            DrawShadedSprite(Frame, Animation("MUG", pose), (int)point.X, (int)point.Y,
                (spin >= 6) != (velocity.X > 0), opacity: Fade(age + 1, 5));
        }
        DrawImpacts(game, castShadows: true);
        LightActorEdges();
        foreach (var helper in game.Helpers) DrawHelper(game, helper);
        foreach (var shot in game.Shots)
            if (shot.Weapon == Bonus.Grenade) DrawGrenadeShadow(shot);
        ShadeFloor(game);
        DrawArcs(game);
        DrawDebris(game.Debris);
        foreach (var vent in game.Vents) DrawSteam(vent);
        foreach (var fog in game.Fog)
            if (fog.Active) DrawDoorFog(fog);
        foreach (var item in game.Items) DrawItem(item, game.Tick);
        foreach (var pickup in game.Pickups) DrawPickup(game, pickup);
        if (blades > 0) DrawBlades(game, blades);
        foreach (var shot in game.Shots)
            if (shot.Weapon != Bonus.Grenade) DrawShot(shot);
        DrawImpacts(game, castShadows: false);
        DrawFumes(game);
        DrawFire(game);
        if (game.LaserTick > 0) EyeBeams(game, lighting: false);
        ProjectWalls(game.Camera);

        // A grenade's arc can overlap the door even though it lands inside the arena.
        // Only its ground shadow belongs behind the panels.
        foreach (var shot in game.Shots)
            if (shot.Weapon == Bonus.Grenade) DrawGrenade(shot);

        DrawSpotlightAir(game);
        if (game.State is Phase.Exit or Phase.Travel) DrawRoute(game);
        DrawLives(game);
        if (game.State == Phase.Fighting) DrawCursor(cursor);
        if (paused) Banner("PAUSED");
    }

    private void DrawCursor(Vector2? cursor)
    {
        if (cursor is not { } point) return;
        const int outline = unchecked((int)0xff070d17);
        int x = Math.Clamp((int)point.X, 8, Width - 9), y = Math.Clamp((int)point.Y, 8, Height - 9);
        for (int offset = -6; offset <= 6; offset += 12)
        {
            Box(x + offset - 2, y - 1, 5, 3, outline);
            Box(x - 1, y + offset - 2, 3, 5, outline);
            Box(x + offset - 1, y, 3, 1, White);
            Box(x, y + offset - 1, 1, 3, White);
        }
    }
}
