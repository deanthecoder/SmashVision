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
using static SmashTV.Kind;

namespace SmashTV;

internal sealed partial class Arena
{
    // The arcade scheduler advances once per raster (8 MHz, 506 pixels by 289 lines).
    public const double ArcadeHz = 8_000_000.0 / (506 * 289);
    public static readonly Vector2[] Doors = [new(18,132), new(382,132), new(200,36), new(200,252)];
    public readonly List<Enemy> Enemies = new(48);
    public readonly List<(Enemy Actor, int End)> FadingEnemies = new(16);
    public const int EnemyFadeTicks = 6;
    public readonly List<Shot> Shots = new(64);
    public readonly List<Item> Items = new(32);
    public readonly List<PickupTransfer> Pickups = new(8);
    public readonly ArenaFire Fire = new();
    public readonly ArenaDebris Debris = new();
    public readonly Vent[] Vents = [new(96, 103), new(292, 103), new(100, 200), new(291, 200)];
    public readonly DoorFog[] Fog = [new(0), new(1), new(2), new(3)];
    public readonly List<Impact> Impacts = new(50);
    public readonly int[] Gates = new int[4];
    public Vector2 Player, Aim, Walk;
    internal float MoveSpeed => (Speed > 0 ? 2.1f : 1.375f) * (1 + Benefit(Upgrade.Speed, Rank(Upgrade.Speed)) / 100f);
    public Vector2 Camera { get; private set; }
    public int Number, Lives, Score, Tick, Delay, Immunity, Reload, Ammo, Blades, Speed;
    public int RoomClearedAt { get; private set; }
    public Bonus Weapon;
    public Phase State;
    public Room Room => Room.Circuit[Number - 1];
    public int RushTicks => Number == 5 ? Math.Max(0, Room.Waves[0].FirstTick - m_time) : 0;
    public Difficulty Difficulty { get; private set; } = Difficulty.Default;
    public bool LeavingRoom => State == Phase.Travel && Delay == 1;
    public bool FinalRoom => m_destination > Room.Circuit.Length;
    public int Destination => m_destination;
    public int Visited { get; private set; }
    public event Action<string, float> Sound;
    public Announcer Host { get; set; }

    private readonly Random m_random;
    private readonly bool m_demo;
    private RoundStats m_completed, m_roomStats;
    private int m_extraLives, m_ammoStartsAt, m_ammoCapacity;
    private bool m_easeGrunts;
    private readonly int[] m_remaining = new int[7], m_next = new int[7];
    private int m_time, m_stopSpawning, m_bonusAt, m_cashAt, m_destination, m_exit;
    private bool m_bossDefeated;
    private int m_entrance, m_entranceTicks;

    public Arena(int seed, bool demo = false, Difficulty difficulty = null)
    {
        m_demo = demo;
        m_random = new(seed);
        Start(difficulty);
    }

    public void Start(Difficulty difficulty = null)
    {
        Difficulty = difficulty ?? Difficulty;
        m_completed = m_roomStats = default;
        m_extraLives = 0;
        Visited = 0;
        DisplayedLives = Lives = 3;
        Immunity = 0;
        DisplayedScore = Score = Tick = 0;
        Helpers.Clear();
        ResetUpgrades();
        ClearPower();
        Enter(1, 0);
    }

    public void Continue()
    {
        if (State != Phase.Over) return;
        Lives = 3;
        m_completed = m_roomStats = default;
        DisplayedScore = Score = 0;
        ScoreGlow = 0;
        State = Phase.Dying;
        Delay = 1;
    }

    private void ClearPower()
    {
        Ammo = m_ammoStartsAt = m_ammoCapacity = Blades = Speed = Reload = 0;
        Weapon = Bonus.None;
        AmmoMeter = 0;
        Array.Clear(BladeLife);
        Array.Clear(m_bladeHits);
    }

    private void Enter(int number, int entrance)
    {
        m_completed.Add(m_roomStats);
        m_roomStats = default;
        m_destination = 0;
        m_easeGrunts = false;
        Number = number;
        Visited |= 1 << number;
        m_entrance = entrance;
        PlayerSpawned = Tick - 12;
        BladeFade = ShieldFade = 0;
        m_nextReaction = m_killCount = 0;
        ScoreGlow = 0;
        DisplayedScore = Score;
        RoomProgress = 0;
        Enemies.Clear();
        FadingEnemies.Clear();
        BombVictims.Clear();
        Items.Clear();
        Pickups.Clear();
        Impacts.Clear();
        Fire.Clear();
        Debris.Clear();
        foreach (var vent in Vents) vent.Clear();
        foreach (var fog in Fog) fog.Clear();
        Shots.Clear();
        Array.Clear(Gates);
        Array.Clear(m_remaining);
        // Allow the player to move and shoot during the opening grace period.
        m_time = -120;
        m_stopSpawning = int.MaxValue;
        m_bossDefeated = false;
        BossEntry = BossDeath = LaserTick = 0;
        FlyingHeads.Clear();
        m_headBurst = 0;
        m_bonusAt = 90;
        m_helperDropped = false;
        m_cashAt = 50;
        State = Phase.Fighting;
        Delay = 0;
        m_entranceTicks = m_demo ? 0 : 84;
        Walk = Vector2.Zero;
        Aim = entrance switch { 2 => Vector2.UnitY, 3 => -Vector2.UnitY, _ => Vector2.UnitX };
        Camera = new(200, 145);
        Player = m_demo ? Camera : Doors[entrance] + Aim * 40;
        foreach (var helper in Helpers) helper.Deploy(Player, Aim, Tick);
        EquipUpgrades();
        if (m_demo)
        {
            Immunity = 0;
            return;
        }

        Immunity = Math.Max(150, Immunity);
        for (int i = 0; i < Room.Mines; i++)
            Spawn(Mine, true);
        foreach (var wave in Room.Waves)
        {
            int initial = Difficulty.InitialCount(wave);
            m_remaining[(int)wave.Type] = wave.Count - initial;
            m_next[(int)wave.Type] = Difficulty.FirstRelease(wave);
            for (int i = 0; i < initial; i++) Spawn(wave.Type, true, wave.Level);
        }
        if (number == 5)
        {
            // Reserve the opening for a dash through the prizes, before the first wave.
            m_bonusAt = m_cashAt = Room.Waves[0].FirstTick;
            for (int i = 0; i < 15; i++) Drop(i % 3 == 0 ? Bonus.Cash : Bonus.GoldStack);
            React("cheer");
        }
    }

    internal void Play(string effect, float x = 200) => Sound?.Invoke(effect, Math.Clamp(x / 400, 0, 1));

    private Vector2 FreeSpot(float distance, bool perimeter = false)
    {
        Vector2 spot = default;
        for (int n = 0; n < 60; n++)
        {
            spot = new Vector2(m_random.Next(45,356), m_random.Next(96,224));
            if (perimeter)
                spot = PatrolHeading(spot, -1) switch
                {
                    0 => new(42, spot.Y), 2 => new(spot.X, 98),
                    4 => new(358, spot.Y), _ => new(spot.X, 226)
                };
            if (Vector2.DistanceSquared(spot, Player) < distance * distance) continue;
            bool occupied = false;
            foreach (var e in Enemies) occupied |= e.Touches(spot, 12);
            foreach (var item in Items) occupied |= Vector2.DistanceSquared(item.Position, spot) < 650;
            if (!occupied) break;
        }
        return spot;
    }

    private void Spawn(Kind kind, bool initial, int level = 0, int group = 1)
    {
        if (kind == Boss)
        {
            StartBoss();
            return;
        }
        int gate = initial ? -1 : m_random.Next(4);
        Vector2 pos = gate < 0 ? FreeSpot(75, perimeter: kind == Heavy) : Doors[gate];
        if (kind == Wall) pos = new(Enemies.Exists(e => e.Type == Wall) ? 330 : 70, 91);
        if (gate >= 0)
        {
            // Extend an open door for a second wave. If it's closing, reverse
            // from its current frame rather than snapping it shut.
            int counter = Gates[gate];
            if (counter == 0) Play("relay", pos.X);
            Gates[gate] = counter < 16 ? 70 - counter : Math.Max(counter, 40);
        }
        int count = kind == Swarm ? Difficulty.SwarmSize : group;
        for (int i = 0; i < count; i++)
        {
            var start = pos;
            int delay = i * 5;
            bool gang = kind == Grunt && group > 1;
            if (gang)
            {
                // The group starts scattered behind one door. Represent depth behind
                // the wall as time to reach the threshold rather than off-map physics.
                if (gate < 2) start.Y += m_random.Next(-20, 21);
                else start.X += m_random.Next(-24, 25);
                if (i > 0) delay = m_random.Next(gate < 2 ? 64 : 80);
            }
            else if (count > 1)
            {
                int lane = (i % 3 - 1) * 15;
                if (gate < 2) start.Y += lane;
                else start.X += lane;
            }
            var e = new Enemy(kind, start, m_random.Next(10000), Difficulty) { Gate = gate, Age = -delay };
            // Give the player a chance to silence one wall gun before the crossfire starts.
            if (kind == Wall && Difficulty == Difficulty.Easy) e.Attack = start.X < 200 ? 130 : 220;
            e.Level = kind == Grunt && m_easeGrunts ? 0 : gang ? m_random.Next(4) : level;
            e.Facing = gate switch
            {
                0 => Vector2.UnitX, 1 => -Vector2.UnitX, 2 => Vector2.UnitY, 3 => -Vector2.UnitY,
                _ => Vector2.Normalize(Player - start)
            };
            e.Heading = Heading(e.Facing, 8);
            if (kind == Tank)
            {
                e.Heading *= 2;
                e.Turret = Heading(e.Facing, 16);
                e.MoveTicks = 20;
            }
            e.TargetHeading = e.Heading;
            if (kind == Grunt)
            {
                e.Level = Math.Min(e.Level, Difficulty.MaxGruntLevel);
                e.AlternatePalette = e.Level >= 4;
            }
            if (kind == Heavy)
            {
                // In Total Carnage only the bombers coming through the doors are blue.
                e.AlternatePalette = Number >= (initial ? 8 : 7);
                e.MoveTicks = m_random.Next(30, 101);
                e.Heading = PatrolHeading(start, gate);
            }
            if (gate >= 0 && kind == Grunt) e.MoveTicks = gang ? 30 : m_random.Next(5, 16);
            Enemies.Add(e);
        }
    }

    private void ReleaseWave(Wave wave)
    {
        int id = (int)wave.Type;
        if (m_remaining[id] == 0 || m_time < m_next[id]) return;

        // A failed attempt at the cap still consumes a release period.
        bool grunts = wave.Type == Grunt;
        m_next[id] = m_time + Difficulty.WaveInterval(wave);
        int active = 0;
        foreach (var enemy in Enemies)
            if (enemy.Type == wave.Type) active++;

        int limit = Difficulty.WaveLimit(wave);
        if (active >= limit) return;
        int group = 1;
        if (grunts && m_random.Next(1000) < 140)
        {
            group = m_remaining[id] < 16 ? m_remaining[id] : m_random.Next(7, 17);
            if (Difficulty.SpreadWaves)
                group = Math.Min(group, Math.Min(limit - active, 3));
        }
        Spawn(wave.Type, false, wave.Level, group);
        // Every non-boss room has one grunt wave. A group can cross the halfway point.
        if (grunts && m_remaining[id] > wave.Count / 2 && m_remaining[id] - group <= wave.Count / 2)
            Drop(Bonus.Chip);
        m_remaining[id] -= group;
        if (wave.Type == Grunt && m_remaining[id] == 0)
            m_stopSpawning = m_time + 120;
    }

    private void FadeEnemy(Enemy enemy)
    {
        if (enemy.Age >= 0) FadingEnemies.Add((enemy, Tick + EnemyFadeTicks));
    }

    private static bool BlocksExit(Enemy enemy) => enemy.Type is not (Mine or Wall) && !enemy.DriverGone;

    private void Director()
    {
        if (BossEntry > 0) RollIn();
        if (BossDeath > 0 && !FinishBoss()) return;
        m_time++;
        if (m_time < 0 || BombVictims.Count > 0) return;
        if (!m_bossDefeated && m_time < m_stopSpawning && m_time % 3 == 0)
            foreach (var wave in Room.Waves) ReleaseWave(wave);

        // DEXIT stops the release process before checking for live enemies.
        // Unreleased reinforcements, wall emplacements and mines don't hold the exit shut.
        if (m_bossDefeated || (m_time >= m_stopSpawning + 10L && !Enemies.Exists(BlocksExit)))
        {
            foreach (var e in Enemies)
            {
                FadeEnemy(e);
                Explode(e.Position);
            }
            Enemies.Clear();
            Shots.Clear();
            State = Phase.Exit;
            RoomClearedAt = Tick;
            Delay = 0;
            Play("clear");
            Play("cheer");
            Host?.RoomClear();
            return;
        }
        if (m_time >= m_bonusAt)
        {
            Drop(NextBonus());
            m_bonusAt = m_time + m_random.Next(175, 290);
        }
        if (m_time >= m_cashAt)
        {
            Drop(m_random.Next(6) switch { 0 => Bonus.GoldStack, 1 => Bonus.Gold, _ => Bonus.Cash });
            m_cashAt = m_time + (Number == 5 ? 33 : m_random.Next(90, 165));
        }
    }

    // The same opening drives the gate panels and the draft across the threshold.
    public int Opening(int door)
    {
        if (m_entranceTicks > 0 && door == m_entrance) return Math.Min(8, m_entranceTicks / 2);
        if (State is (Phase.Exit or Phase.Travel or Phase.Won) && Room.HasExit(door))
            return Math.Min(8, (Tick - RoomClearedAt) / 2);
        int counter = Gates[door];
        return Math.Min(8, Math.Min(counter, 70 - counter) / 2);
    }

    public void Step(Vector2 move, Vector2 fire)
    {
        Tick++;
        for (int i = Helpers.Count - 1; i >= 0; i--)
            if (Helpers[i].Expires <= Tick) Helpers.RemoveAt(i);
        if (m_headBurst > 0 || FlyingHeads.Count > 0) UpdateFlyingHeads();
        UpdateDisplay();
        for (int i = FadingEnemies.Count - 1; i >= 0; i--)
            if (Tick >= FadingEnemies[i].End) FadingEnemies.RemoveAt(i);
        Fire.Step(Tick);
        Fire.SmokeDamage(Enemies, Tick);
        Debris.Step(Tick);
        Debris.DamageEffects(Tick, Fire);
        if (BombVictims.Count > 0) UpdateSmartBomb();
        foreach (var vent in Vents) vent.Step(this);
        for (int door = 0; door < Fog.Length; door++)
        {
            bool passage = m_entranceTicks > 0 && door == m_entrance ||
                           State is (Phase.Exit or Phase.Travel) && Room.HasExit(door);
            if (passage || Fog[door].Active) Fog[door].Step(this, passage ? Opening(door) : 0);
        }
        for (int i = Pickups.Count - 1; i >= 0; i--)
            if (Tick - Pickups[i].Start >= PickupTransfer.Lifetime) Pickups.RemoveAt(i);
        Camera = Vector2.Lerp(Camera, Player, 0.08f);
        for (int i = Impacts.Count - 1; i >= 0; i--)
            if (Expired(Impacts[i])) Impacts.RemoveAt(i);
        if (State is Phase.Over or Phase.Won) return;
        if (State == Phase.Travel)
        {
            // Keep the wide exit trigger, but line up with the clear opening
            // before crossing the sill. Count travel time from the crossing.
            bool crossing = FaceExit();
            Player += Walk * 1.6f;
            if (crossing && --Delay == 0)
            {
                if (FinalRoom) State = Phase.Won;
                else Enter(m_destination, m_exit switch { 2 => 3, 3 => 2, _ => 0 });
            }
            return;
        }
        if (State == Phase.Dying)
        {
            foreach (var enemy in Enemies)
                if (enemy.Swing > 0) enemy.Swing--;
            if (--Delay == 0)
            {
                if (Lives <= 0)
                {
                    ResetUpgrades();
                    State = Phase.Over;
                }
                else
                {
                    Player = Enemies.Exists(e => e.Type == Boss) ? FreeSpot(0) : new(200, 145);
                    Shots.Clear();
                    Immunity = Difficulty.RespawnImmunity;
                    PlayerSpawned = Tick;
                    State = Phase.Fighting;
                    EquipUpgrades();
                }
            }
            return;
        }
        if (m_entranceTicks > 0) m_entranceTicks--;
        m_roomStats.Ticks++;
        if (Immunity > 0) Immunity--;
        if (Reload > 0) Reload--;
        if (Blades > 0) UpdateBlades();
        if (Speed > 0) Speed--;
        for (int i = 0; i < Gates.Length; i++)
            if (Gates[i] > 0) Gates[i]--;
        if (State == Phase.Exit) move = GuideExitApproach(move);
        var next = Confine(Player + move * MoveSpeed);
        var boss = Enemies.Find(e => e.Type == Boss);
        bool contact = boss != null && boss.TouchesPlayer(next);
        if (contact) next = boss.SlideAlongTracks(Player, next, boss.Position);
        Walk = next - Player;
        Player = next;
        Collect();
        if (contact && BossEntry == 0)
        {
            Die();
            if (State == Phase.Dying) return;
        }
        if (fire != Vector2.Zero) Aim = fire;
        else if (move != Vector2.Zero) Aim = move;
        if (Helpers.Count > 0) UpdateHelpers(fire != Vector2.Zero);
        if (State == Phase.Exit)
        {
            Delay++;
            if (AtSideExit && Player.X >= SideExitX) Leave(Room.Right, 1);
            if (Room.Up != 0 && Player.Y <= 58 && Math.Abs(Player.X - 200) < 34) Leave(Room.Up,2);
            if (Room.Down != 0 && Player.Y >= 229 && Math.Abs(Player.X - 200) < 34) Leave(Room.Down,3);
            return;
        }
        if (fire != Vector2.Zero && Reload <= 0 && BossDeath == 0) Shoot();
        if (!m_demo) Director();
        if (State != Phase.Fighting || BossDeath > 0) return;
        UpdateShots();
        if (BossDeath > 0) Shots.Clear();
        else if (State == Phase.Fighting && m_time >= 0) UpdateEnemies();
    }

    public RoundStats ReportStats()
    {
        var stats = m_roomStats;
        if (FinalRoom) stats.Add(m_completed);
        return stats;
    }

    private void Award(int points)
    {
        Score += points;
        m_roomStats.Points += points;
    }

    private bool Expired(Impact impact) => Tick - impact.Start >= impact.Count * impact.Duration;

    private void Leave(int destination, int door)
    {
        m_destination = destination;
        m_exit = door;
        FaceExit();
        State = Phase.Travel;
        Delay = 32;
        Play("relay", Player.X);
    }

    private const int SideExitX = 363, SideExitCentre = 136;
    private bool AtSideExit => Room.Right != 0 && Math.Abs(Player.Y - Doors[1].Y) < 32;

    private Vector2 GuideExitApproach(Vector2 move)
    {
        // A raised rifle reaches the side panel before the player reaches the
        // trigger. Only steer while pressing outwards, so the player can back out.
        float remaining = SideExitX - Player.X;
        if (move.X <= 0 || remaining is <= 0 or > 15 || !AtSideExit) return move;
        return Vector2.Normalize(new Vector2(remaining, SideExitCentre - Player.Y));
    }

    private bool FaceExit()
    {
        // The side panels leave rows 117-153 clear. Allow for the helmet
        // above the player origin and the boots below it.
        bool side = m_exit == 1;
        float offset = side ? SideExitCentre - Player.Y : 200 - Player.X;
        if (Math.Abs(offset) > (side ? 2 : 14))
        {
            Walk = Aim = (side ? Vector2.UnitY : Vector2.UnitX) * Math.Sign(offset);
            return false;
        }
        Aim = side ? Vector2.UnitX : m_exit == 2 ? -Vector2.UnitY : Vector2.UnitY;
        Walk = Opening(m_exit) == 8 ? Aim : Vector2.Zero;
        return Walk != Vector2.Zero;
    }

    internal static Vector2 Confine(Vector2 p)
    {
        p = Vector2.Clamp(p, new(34,56), new(366,233));
        if (p.Y < 93)
        {
            if (p.X < 143 && p.X > 143 - (93 - p.Y)) p.X = 143;
            if (p.X > 257 && p.X < 257 + (93 - p.Y)) p.X = 257;
            if (p.X < 143 || p.X > 257) p.Y = 93;
        }
        return p;
    }
}
