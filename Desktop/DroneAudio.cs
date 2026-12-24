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
#if !BROWSER
using Raylib_cs;
#endif

namespace SmashTV;

internal sealed class DroneAudio(string helper, string swarm) : IDisposable
{
    private readonly Rotor m_helper = new(helper);
    private readonly Rotor m_swarm = new(swarm);

    public void Update(Arena game, bool playing, double elapsed)
    {
        bool active = playing && game.State is Phase.Fighting or Phase.Exit;
        float blend = 1 - MathF.Exp(-12 * (float)elapsed);
        float speed = Math.Min(1, game.Walk.Length() / game.MoveSpeed);
        int count = game.Helpers.Count;
        float x = 0;
        foreach (var helper in game.Helpers) x += helper.Position.X;
        float gain = active && count > 0 ? Math.Min(0.16f, 0.11f + 0.02f * (count - 1)) : 0;
        m_helper.Update(gain, count > 0 ? x / count : 200, 0.94f + speed * 0.12f, blend);

        // One motor bed for the whole swarm. Bias the stereo position towards
        // nearby drones and cap the gain even when the whole wave bunches up.
        float weight = 0, weightedX = 0, nearest = 0;
        if (active)
        {
            foreach (var enemy in game.Enemies)
            {
                if (enemy.Type != Kind.Swarm || enemy.Age <= 0) continue;
                float proximity = 1 / (1 + Vector2.DistanceSquared(enemy.Position, game.Player) / 14400);
                float contribution = proximity * Math.Min(1, enemy.Age / 12f);
                weight += contribution;
                weightedX += contribution * enemy.Position.X;
                nearest = Math.Max(nearest, contribution);
            }
        }
        float volume = 0.19f * weight / (weight + 1.25f);
        m_swarm.Update(volume, weight > 0 ? weightedX / weight : 200, 0.88f + nearest * 0.26f, blend);
    }

    public void SetPaused(bool paused)
    {
        m_helper.SetPaused(paused);
        m_swarm.SetPaused(paused);
    }

    public void Dispose()
    {
        m_helper.Dispose();
        m_swarm.Dispose();
    }

#if BROWSER
    private sealed class Rotor(string path) : IDisposable
    {
        private readonly string m_name = Path.GetFileName(path);
        private float m_gain;

        public void Update(float gain, float x, float pitch, float blend)
        {
            if (gain == 0 && m_gain == 0) return;
            m_gain = float.Lerp(m_gain, gain, blend);
            if (gain == 0 && m_gain < 0.001f) m_gain = 0;
            GameAudio.Loop(m_name, 0.1f + 0.8f * Math.Clamp(x / Screen.Width, 0, 1), m_gain, pitch);
        }

        // Web Audio pauses all voices together.
        public void SetPaused(bool paused) { }
        public void Dispose() => GameAudio.Loop(m_name, 0.5, 0, 1);
    }
#else
    private sealed class Rotor : IDisposable
    {
        private Music m_stream;
        private float m_gain, m_pan, m_pitch;
        private bool m_playing;

        public Rotor(string path)
        {
            m_stream = Raylib.LoadMusicStream(path);
            m_stream.Looping = true;
        }

        public void Update(float gain, float x, float pitch, float blend)
        {
            if (!Raylib.IsMusicValid(m_stream) || !m_playing && gain == 0) return;
            m_gain = float.Lerp(m_gain, gain, blend);
            if (gain == 0 && m_gain < 0.001f)
            {
                Raylib.StopMusicStream(m_stream);
                m_playing = false;
                m_gain = 0;
                return;
            }

            float pan = 0.1f + 0.8f * Math.Clamp(x / Screen.Width, 0, 1);
            m_pan = m_playing ? float.Lerp(m_pan, pan, blend) : pan;
            m_pitch = m_playing ? float.Lerp(m_pitch, pitch, blend) : pitch;
            Raylib.SetMusicVolume(m_stream, m_gain);
            Raylib.SetMusicPitch(m_stream, m_pitch);
            Raylib.SetMusicPan(m_stream, 1 - m_pan);
            if (!m_playing)
            {
                Raylib.PlayMusicStream(m_stream);
                m_playing = true;
            }
            Raylib.UpdateMusicStream(m_stream);
        }

        public void SetPaused(bool paused)
        {
            if (!m_playing) return;
            if (paused) Raylib.PauseMusicStream(m_stream);
            else Raylib.ResumeMusicStream(m_stream);
        }

        public void Dispose()
        {
            if (Raylib.IsMusicValid(m_stream)) Raylib.UnloadMusicStream(m_stream);
            m_stream = default;
        }
    }
#endif
}
