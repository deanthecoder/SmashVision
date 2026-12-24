// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

namespace SmashTV;

/// <summary>
/// The presenter has one microphone. Keep the big moments, drop stale commentary.
/// </summary>
internal sealed class Announcer(Arena game)
{
    private readonly Queue<string> m_calls = new();
    private double m_airtime, m_cooldown, m_crowdIn;
    private string m_reaction, m_comment, m_lastComment;
    private int m_panels, m_lastDamageRoom;
    private bool m_insurance, m_cleanup;

    public bool Speaking => m_airtime > 0;

    public void Announce(string line) => m_calls.Enqueue(line);

    public bool Comment(string line)
    {
        if (m_cooldown > 0 || m_calls.Count != 0 || m_comment != null || line == m_lastComment) return false;
        m_comment = line;
        return true;
    }

    public void RoomClear()
    {
        // Count the actual mess once, while it's still on screen.
        m_cleanup = !m_cleanup && !Speaking && m_calls.Count == 0 &&
                    (game.Debris.TornPanels >= 4 || game.Debris.Blood.Count(p => p.Red != 0) >= 3000);
        if (m_cleanup) Announce("host-cleanup");
    }

    public void Report()
    {
        if (!m_cleanup && !game.FinalRoom && !Speaking && m_calls.Count == 0)
            Announce("host-break");
    }

    // The session clock also runs during the melt, score tally and upgrade screen.
    public void Update(double elapsed)
    {
        m_airtime -= elapsed;
        m_cooldown -= elapsed;
        if (m_reaction != null && (m_crowdIn -= elapsed) <= 0)
        {
            game.Play(m_reaction);
            m_reaction = null;
        }
        if (game.Debris.TornPanels != m_panels)
        {
            m_panels = game.Debris.TornPanels;
            if (m_panels >= 2 && game.State == Phase.Fighting && m_lastDamageRoom != game.Number &&
                Comment(m_insurance ? "host-insurance" : "host-winnings"))
            {
                m_lastDamageRoom = game.Number;
                m_insurance = !m_insurance;
            }
        }
        if (Speaking) return;
        // Pickups and kills can share a tick. Let the chip win regardless of collection order.
        if (!m_calls.TryDequeue(out var line))
        {
            if (m_comment == null) return;
            m_lastComment = line = m_comment;
        }
        m_comment = null;
        game.Play(line);
        m_airtime = 3.5; // Allow the longest line and its room tail to finish.
        m_cooldown = 13;
        m_reaction = line switch
        {
            "host-champion" => "cheer",
            "host-dollar" => "applause",
            _ => null
        };
        m_crowdIn = 1.9;
    }
}
