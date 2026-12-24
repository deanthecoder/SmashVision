// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

using System.Runtime.InteropServices.JavaScript;
using DTC.Core.Gaming;

namespace SmashTV;

internal sealed partial class GameAudio : IDisposable
{
    [JSImport("effect", "host")]
    private static partial void Effect(string name, double pan, double gain, double pitch);

    [JSImport("loop", "host")]
    internal static partial void Loop(string name, double pan, double gain, double pitch);

    [JSImport("pause", "host")]
    private static partial void Pause(bool paused);

    [JSImport("stopEffects", "host")]
    private static partial void Stop();

    private float m_gain;
    public void SetPaused(bool paused) => Pause(paused);
    public void StopEffects() => Stop();
    public static GameAudio TryOpen() => new();

    public void Play(string path, float pan, float volume, float pitch = 1, int voice = 0) =>
        Effect(Path.GetFileName(path), pan, volume * 0.8, pitch);

    public void Update(MusicTrack track, double elapsed, float sceneGain)
    {
        if (m_gain == sceneGain) return;
        float step = (float)elapsed / 0.35f;
        m_gain = Math.Clamp(sceneGain, m_gain - step, m_gain + step);
        Loop(Path.GetFileName(track.Path), 0.5, track.Volume * m_gain, 1);
    }

    public void Dispose() => StopEffects();
}
