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
using Avalonia.Input;
using DTC.Core.Gaming;
#if !BROWSER
using DTC.Core.Extensions;
#endif

namespace SmashTV;

internal sealed class Session : IGameSession, IGamepadAim
{
    private readonly Arena m_game;
    private readonly Screen m_screen = new();
    private readonly FixedStepClock m_clock = new();
    private readonly HashSet<Key> m_keys = [], m_pad = [];
    private readonly GameAudio m_audio;
    private readonly DroneAudio m_drones;
    private readonly MusicTrack m_ambience;
    private readonly Dictionary<string, string> m_sounds = new();
    private readonly Dictionary<string, int> m_voices = new();
    private readonly string[] m_intros = ["host-live", "host-contestant", "host-welcome", "host-fresh"];
    private int m_nextIntro;
    private int m_lastBlast = -30, m_lastDroneShot = -1;
    private Vector2 m_stick;
    private Vector2? m_cursor;
    private bool m_pressed, m_paused, m_ready;
    // Both dialogs put the choice to keep playing on the left.
    private bool? m_endGame;
    private bool m_wasPaused;
    private Difficulty m_selection = Difficulty.Default;
    private TitleChoice m_titleChoice;
    private bool ShowingAbout => m_titleChoice is TitleChoice.Back or TitleChoice.Coffee;
    private double m_titleTime, m_idleTime, m_attractTime;
    private const double ScoresAfter = 10, DemoAfter = ScoresAfter + 6;
    private bool TitleScores => m_ready && m_idleTime >= ScoresAfter;
    private bool GameEnded => !m_ready && m_game.State is Phase.Over or Phase.Won;
    private bool EndScores => GameEnded && !m_endGame.HasValue;
    private readonly HighScoreTable m_scores = new(
        new("DTC", 100000), new("SAL", 75000), new("CAM", 50000), new("MSH", 30000),
        new("LAV", 20000), new("ERC", 10000), new("NIK", 5000), new("ACK", 1000));
    private int m_scoreTicks;
    private AttractPlayer m_attract;
    private RoundReport m_report;
    private UpgradeStation m_station;
    private ColumnMelt m_melt;

    public Session(bool sound, bool demo = false)
    {
        m_game = new Arena(Random.Shared.Next(), demo);
        m_ready = !demo;
        if (!sound) return;
        m_ambience = new MusicTrack(SoundPath("factory"), 0.42f) { LoopWholeTrack = true };
        m_audio = GameAudio.TryOpen();
        if (m_audio != null)
        {
            m_drones = new DroneAudio(SoundPath("helper"), SoundPath("swarm"));
            m_game.Sound += Play;
        }
    }

    private string SoundPath(string name)
    {
        if (!m_sounds.TryGetValue(name, out var path))
            m_sounds[name] = path = Path.Combine(AppContext.BaseDirectory, "Resources", "Sfx", name + ".wav");
        return path;
    }

    private void Play(string effect, float pan)
    {
        if (effect.StartsWith("host-", StringComparison.Ordinal))
        {
            m_audio.Play(SoundPath(effect), 0.5f, effect == "host-guest" ? 1 : 0.87f);
            return;
        }
        float volume = effect switch
        {
            "relay" => 0.19f, "discharge" => 0.32f, "squelch0" => 0.38f, "impact" => 0.2f,
            "tally" => 0.48f, "tallylock" => 0.72f, "clatter1" => 0.45f, "reload" => 0.85f,
            "upgrade" => 0.65f,
            "spray" => 0.30f, "pierce" => 0.34f, "grenade" => 0.44f, "pod" => 0.32f,
            "seeker" => 0.28f, "ricochet" => 0.29f, "bank" => 0.09f,
            "armour" => 0.18f, "dronefire" => 0.13f,
            "applause" => 0.24f, "roar" => 0.32f, "cheer" => 0.52f, "kaching" => 0.48f,
            "turretshot" => 0.45f, "blast" => 0.34f, "playerdeath" => 0.8f, _ => 0.58f
        };
        if (effect == "blast")
        {
            // Keep isolated blasts at full weight. A chain of grenades shares the rumble.
            int gap = m_game.Tick - m_lastBlast;
            if (gap is >= 0 and < 7) return;
            if (gap >= 0) volume *= Math.Clamp(gap / 24f, 0.48f, 1);
            m_lastBlast = m_game.Tick;
        }
        if (effect == "dronefire")
        {
            // A formation often fires in unison. Play one pulse for the volley.
            if (m_lastDroneShot == m_game.Tick) return;
            m_lastDroneShot = m_game.Tick;
        }
        if (m_game.Host?.Speaking == true) volume *= 0.72f;
        int voice = m_voices[effect] = (m_voices.GetValueOrDefault(effect) + 1) % 4;
        float pitch = effect is "pickup" or "clear" or "reload" ? 1 : 0.95f + Random.Shared.NextSingle() * 0.1f;
        m_audio.Play(SoundPath(effect), 0.1f + pan * 0.8f, volume, pitch, voice);
    }

    public void SetKey(Key key, bool down) => Button(m_keys, key, down);
    public void SetGamepadKey(Key key, bool down) => Button(m_pad, key, down);

    private void Button(HashSet<Key> buttons, Key key, bool down)
    {
        if (!down)
        {
            buttons.Remove(key);
            if (key is Key.Up or Key.Down or Key.W or Key.S) m_scores.Scroll(0);
            return;
        }
        if (!buttons.Add(key)) return;
        if (InterruptAttract()) return;
        if (EndScores)
        {
            if (m_melt == null) ScoreButton(key);
            return;
        }
        if (m_endGame.HasValue)
        {
            bool offeringContinue = m_game.State == Phase.Over;
            if (key is Key.Escape or Key.N) AnswerDialog(offeringContinue);
            else if (key == Key.Y) AnswerDialog(!offeringContinue);
            else if (key is Key.Left or Key.A or Key.Right or Key.D)
            {
                m_cursor = null;
                m_endGame = key is Key.Right or Key.D;
            }
            else if (key is Key.Enter or Key.Space or Key.LeftCtrl) AnswerDialog(m_endGame.Value);
            return;
        }
        if (key == Key.Escape && !m_ready && m_melt == null)
        {
            m_wasPaused = m_paused;
            m_endGame = false;
            Pause(true);
            return;
        }
        if (m_ready)
        {
            if (m_melt != null) return;
            m_cursor = null;
            if (key is Key.Enter or Key.Space or Key.LeftCtrl) ChooseTitle(m_titleChoice);
            else if (ShowingAbout)
            {
                if (key is Key.Escape or Key.Back) ChooseTitle(TitleChoice.Back);
                else if (key is Key.Left or Key.A) m_titleChoice = TitleChoice.Back;
                else if (key is Key.Right or Key.D) m_titleChoice = TitleChoice.Coffee;
            }
            else if (key is Key.Up or Key.Down or Key.W or Key.S)
                m_titleChoice = m_titleChoice == TitleChoice.Start ? TitleChoice.About : TitleChoice.Start;
            else if (key is Key.Left or Key.Right or Key.A or Key.D)
                ChangeDifficulty(key is Key.Left or Key.A ? -1 : 1);
            return;
        }
        if (key == Key.P)
        {
            if (!m_ready && m_game.State is not (Phase.Over or Phase.Won)) Pause(!m_paused);
            return;
        }
        if (m_station != null)
        {
            if (m_paused || m_melt != null) return;
            if (key is Key.Up or Key.W or Key.Down or Key.S)
            {
                m_cursor = null;
                m_station.Move(m_game, key is Key.Up or Key.W ? -1 : 1);
            }
            else if (key is Key.Enter or Key.Space or Key.LeftCtrl) m_station.Confirm(m_game);
            return;
        }
        if (key is Key.Enter or Key.Space or Key.LeftCtrl) Confirm();
        if (buttons == m_keys && key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            m_cursor = null;
            if (m_report != null) Confirm();
        }
    }

    private void ShowScores()
    {
        if (m_attract != null)
        {
            ReturnToMenu();
            return;
        }
        m_scoreTicks = 0;
        if (m_scores.BeginEntry(m_game.Score))
        {
            m_game.Play("tallylock");
            if (m_scores.SelectedRow == 0) m_game.Host?.Announce("host-champion");
        }
    }

    private void ScoreButton(Key key)
    {
        if (key is Key.Enter or Key.Space or Key.LeftCtrl)
            Confirm();
        else if (m_scores.IsEditing)
        {
            switch (key)
            {
                case Key.Up or Key.W: m_scores.Scroll(1); break;
                case Key.Down or Key.S: m_scores.Scroll(-1); break;
                case Key.Left or Key.A or Key.Back: m_scores.Back(); break;
                case Key.Right or Key.D: Confirm(); return;
                case Key.Escape: m_scores.Cancel(); return;
                default: return;
            }
            m_game.Play("tally");
        }
        else if (key is Key.R or Key.Escape) ReturnToMenu();
    }

    private void AnswerDialog(bool endGame)
    {
        m_endGame = null;
        if (m_game.State == Phase.Over)
        {
            if (endGame) ShowScores();
            else m_game.Continue();
            return;
        }
        Pause(!endGame && m_wasPaused);
        if (!endGame) return;
        DrawFrame();
        Melt(0.55);
        ReturnToMenu();
    }

    private void ChooseTitle(TitleChoice button)
    {
        switch (button)
        {
            case TitleChoice.Start:
                StartGame(false);
                break;
            case TitleChoice.About:
                m_titleChoice = TitleChoice.Back;
                break;
            case TitleChoice.Back:
                m_titleChoice = TitleChoice.Start;
                break;
            case TitleChoice.Coffee:
                const string url = "https://buymeacoffee.com/deanthecoder";
#if BROWSER
                BrowserGame.OpenCoffee(url);
#else
                try { new Uri(url).Open(); }
                catch (System.ComponentModel.Win32Exception) { /* No browser. The QR code stays visible. */ }
#endif
                break;
        }
    }

    private void ChangeDifficulty(int delta)
    {
        m_titleChoice = TitleChoice.Start;
        var settings = Difficulty.Settings;
        int index = (Array.IndexOf(settings, m_selection) + delta + settings.Length) % settings.Length;
        m_selection = settings[index];
        m_game.Play("tally");
    }

    private string NextIntro()
    {
        if (m_nextIntro == 0 || m_nextIntro == m_intros.Length)
        {
            // Avoid repeating the last introduction across shuffles.
            string previous = m_nextIntro == 0 ? null : m_intros[^1];
            do Random.Shared.Shuffle(m_intros);
            while (m_intros[0] == previous);
            m_nextIntro = 0;
        }
        return m_intros[m_nextIntro++];
    }

    private void StartGame(bool autoplay)
    {
        if (TitleScores) DrawFrame();
        else m_screen.DrawTitle(m_selection, null, (float)m_titleTime);
        m_idleTime = 0;
        m_audio?.StopEffects();
        Melt(0.8);
        m_ready = false;
        if (autoplay)
        {
            m_attract = new AttractPlayer();
            m_attractTime = 0;
        }
        m_game.Start(autoplay ? Difficulty.Normal : m_selection);
        if (!autoplay)
        {
            m_game.Host = new Announcer(m_game);
            m_game.Host.Announce(NextIntro());
        }
    }

    private bool InterruptAttract()
    {
        bool scores = TitleScores;
        m_idleTime = 0;
        if (m_attract == null) return scores;
        // Capture the visible image even if input arrives halfway through a melt.
        DrawFrame();
        Melt(0.55);
        ReturnToMenu();
        return true;
    }

    private void ReturnToMenu()
    {
        m_scores.Cancel();
        m_game.Host = null;
        m_report = null;
        m_station = null;
        m_attract = null;
        m_titleTime = m_idleTime = 0;
        m_titleChoice = TitleChoice.Start;
        m_ready = true;
    }

    private void Confirm()
    {
        if (m_paused || m_melt != null) return;
        if (m_report != null)
        {
            m_report.Skip();
            return;
        }
        if (m_ready) ChooseTitle(m_titleChoice);
        else if (m_scores.IsEditing) m_game.Play(m_scores.Confirm() ? "tallylock" : "tally");
        else if (EndScores) ReturnToMenu();
    }

    private void Pause(bool value)
    {
        m_paused = value;
        m_audio?.SetPaused(value);
        m_drones?.SetPaused(value);
    }

    public void Pointer(Vector2? position, bool pressed)
    {
        if (m_endGame.HasValue)
        {
            if (position is { } p && Screen.DialogButton(p) is { } endGame)
            {
                if (position != m_cursor) m_endGame = endGame;
                if (!m_pressed && pressed) AnswerDialog(endGame);
            }
            m_cursor = position;
            m_pressed = pressed;
            return;
        }
        if (TitleScores && (position != m_cursor || pressed))
        {
            m_idleTime = 0;
            m_cursor = position;
            m_pressed = pressed;
            return;
        }
        if (position != m_cursor) m_idleTime = 0;
        if (m_ready)
        {
            bool click = !m_pressed && pressed;
            m_pressed = pressed;
            m_cursor = position;
            if (m_melt != null || position is not { } pointer) return;
            if (Screen.TitleButton(pointer, ShowingAbout) is { } button)
            {
                m_titleChoice = button;
                if (click) ChooseTitle(button);
            }
            else if (click && !ShowingAbout)
            {
                int delta = Screen.DifficultyButton(pointer);
                if (delta != 0) ChangeDifficulty(delta);
                else StartGame(false);
            }
            return;
        }
        if (m_station != null && !m_paused && m_melt == null && position is { } point)
        {
            if (Screen.UpgradeButton(point) is { } option && m_game.CanUpgrade(option))
            {
                if (position != m_cursor || pressed) m_station.Select(m_game, option);
                if (!m_pressed && pressed && !InterruptAttract()) m_station.Confirm(m_game);
            }
            else if (!m_pressed && pressed) InterruptAttract();
            m_cursor = position;
            m_pressed = pressed;
            return;
        }
        m_cursor = position;
        if (!m_pressed && pressed && !InterruptAttract()) Confirm();
        m_pressed = pressed;
    }

    public void SetGamepadAim(Vector2 direction)
    {
        if (m_stick == Vector2.Zero && direction != Vector2.Zero && !InterruptAttract() && !ShowingAbout && (m_ready || m_report != null))
            Confirm();
        m_stick = direction;
        if (direction == Vector2.Zero) return;
        m_cursor = null;
    }

    public void ClearInput()
    {
        m_scores.Scroll(0);
        m_keys.Clear();
        m_pad.Clear();
        m_pressed = false;
        m_stick = Vector2.Zero;
        if (!m_ready && m_attract == null && m_game.State is not (Phase.Over or Phase.Won)) Pause(true);
    }

    private static Vector2 Axes(HashSet<Key> buttons, Key left, Key right, Key up, Key down)
    {
        var direction = new Vector2((buttons.Contains(right) ? 1 : 0) - (buttons.Contains(left) ? 1 : 0),
            (buttons.Contains(down) ? 1 : 0) - (buttons.Contains(up) ? 1 : 0));
        return direction == Vector2.Zero ? direction : Vector2.Normalize(direction);
    }

    public void Update(double elapsed)
    {
        if (m_paused) return;
        m_game.Host?.Update(elapsed);
        m_audio?.Update(m_ambience, elapsed, m_game.Host?.Speaking == true ? 0.7f : 1);
        m_drones?.Update(m_game, !m_ready && !GameEnded && m_melt == null && m_report == null && m_station == null, elapsed);
        if (m_endGame.HasValue) return;
        if (m_ready)
        {
            if (m_titleTime < Screen.RackTime && m_titleTime + elapsed >= Screen.RackTime)
                m_game.Play("reload");
            m_titleTime += elapsed;
            if (m_melt == null)
            {
                if (!ShowingAbout && !m_pressed && m_keys.Count == 0 && m_pad.Count == 0 && m_stick == Vector2.Zero)
                    m_idleTime += elapsed;
                if (m_idleTime >= DemoAfter) StartGame(true);
                return;
            }
        }
        else if (m_attract != null && m_game.Tick > 0)
        {
            m_attractTime += elapsed;
            if (m_attractTime >= 60)
            {
                InterruptAttract();
                return;
            }
        }
        // Convert wall time to the shared clock's 60 Hz units. Audio stays in real time.
        m_clock.Advance(elapsed * (Arena.ArcadeHz / 60));
        var move = Axes(m_keys, Key.A, Key.D, Key.W, Key.S);
        if (move == Vector2.Zero) move = Axes(m_pad, Key.Left, Key.Right, Key.Up, Key.Down);
        var fire = Axes(m_keys, Key.Left, Key.Right, Key.Up, Key.Down);
        if (fire == Vector2.Zero) fire = m_stick;
        while (m_clock.TryStep())
        {
            if (EndScores) m_scoreTicks++;
            if (m_melt != null)
            {
                if (m_melt.Advance(1 / Arena.ArcadeHz)) m_melt = null;
                continue;
            }
            if (m_ready) break;
            if (EndScores)
            {
                if (m_scores.Update(1 / Arena.ArcadeHz)) m_game.Play("tally");
                continue;
            }
            if (m_station != null)
            {
                if (m_station.Advance(m_game, m_attract != null)) NextRoom();
                continue;
            }
            if (m_report != null)
            {
                if (m_report.Advance(m_game)) FinishReport();
                continue;
            }
            var aim = fire;
            if (m_attract != null)
                (move, aim) = m_attract.Controls(m_game);
            else if (m_pressed && m_cursor is { } target && target != m_game.Player)
                aim = Vector2.Normalize(target - m_game.Player);
            else if (aim == Vector2.Zero && (m_keys.Contains(Key.Space) || m_keys.Contains(Key.LeftCtrl) || m_pad.Contains(Key.LeftCtrl)))
                aim = move == Vector2.Zero ? m_game.Aim : move;
            // The host starts during the melt. Let the crowd greet the player on the first playable frame.
            if (m_game.Tick == 0 && m_game.Host != null) m_game.Play("cheer");
            m_game.Step(move, aim);
            // Let the death animation finish, then cut away before the respawn.
            if (m_attract != null && m_game.State == Phase.Dying && m_game.Delay == 1)
            {
                InterruptAttract();
                break;
            }
            if (m_game.State == Phase.Over)
            {
                m_endGame = false;
                m_cursor = null;
                break;
            }
            else if (m_game.LeavingRoom)
            {
                m_report = new RoundReport(m_game);
                m_game.Host?.Report();
            }
        }
    }

    private void FinishReport()
    {
        if (!m_game.HasChip || m_report.Final)
        {
            NextRoom();
            return;
        }
        DrawFrame();
        Melt(0.35);
        m_report = null;
        m_station = new UpgradeStation(m_game);
    }

    private void NextRoom()
    {
        DrawFrame();
        Melt(70.0 / 60);
        m_report = null;
        m_station = null;
        m_game.Step(default, default);
        if (m_game.State == Phase.Won) ShowScores();
    }

    private void Melt(double duration)
    {
        m_melt = new ColumnMelt(Screen.Width, Screen.Height, m_screen.Frame, duration, stripWidth: 2);
        m_game.Play("clatter1");
    }

    private void DrawFrame()
    {
        if (m_ready) m_screen.DrawTitle(m_selection, TitleScores ? null : m_cursor, (float)m_titleTime, m_titleChoice);
        else m_screen.Draw(m_game, m_paused && !m_endGame.HasValue, m_attract == null && !m_endGame.HasValue ? m_cursor : null);
        if (TitleScores || EndScores)
        {
            int ticks = TitleScores ? (int)((m_idleTime - ScoresAfter) * Arena.ArcadeHz) : m_scoreTicks;
            m_screen.DrawScores(m_scores, TitleScores ? null : m_game, ticks);
        }
        if ((!m_paused || m_endGame.HasValue) && m_report != null) m_screen.DrawReport(m_report);
        if ((!m_paused || m_endGame.HasValue) && m_station != null) m_screen.DrawStation(m_game, m_station, m_endGame.HasValue ? null : m_cursor);
        if (m_endGame is { } endGame) m_screen.DrawConfirmation(endGame, m_game.State == Phase.Over, m_cursor);
        m_melt?.Draw(m_screen.Frame);
    }

    public void CopyFrame(Span<int> destination)
    {
        DrawFrame();
        m_screen.Frame.CopyTo(destination);
    }

    public void Dispose()
    {
        m_drones?.Dispose();
        m_audio?.Dispose();
    }
}
