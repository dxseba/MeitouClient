using System.Diagnostics;
using System.Globalization;

namespace Meitou.SentientSands;

/// <summary>
/// Radiant talks (decompile: <c>/radiant</c> with <c>participants</c>, <c>npcs</c>, <c>player_context</c>, <c>events</c>, <c>changed_towns</c>,
/// <c>unique_states</c>, <c>player_towns</c>): every <c>g_radiantIntervalSeconds</c> of unpaused play the player's characters near the lead
/// (within <c>g_proximityRadius</c>) and the NPCs near it are sent, never an animal or a downed character; the server picks who talks and plays
/// the lines through the pipe. The server sets the clock and the radius with <c>SET_CONFIG</c> (its defaults: on, 10 minutes, a talk radius of
/// 150).
/// </summary>
sealed partial class ChatWindow
{
    readonly Stopwatch _clock = Stopwatch.StartNew();
    double _radiantSeconds = 600, _elapsed;
    float _radius = 150;
    bool _radiantOn = true;
    long _lastMs;

    void Radiant(bool paused)
    {
        long now = _clock.ElapsedMilliseconds;
        if (!paused) _elapsed += (now - _lastMs) / 1000.0;
        _lastMs = now;
        if (!settings.Radiant || !_radiantOn || _open || _elapsed < _radiantSeconds) return;

        _elapsed = 0;
        SendRadiant();
    }

    /// <summary>The most characters of a squad's radiant talk, and the fewest the original sends one with (README "Facts").</summary>
    const int MostTalkers = 5, FewestTalkers = 3;

    void SendRadiant()
    {
        var facts = SentientSystem.Facts;
        if (Center(facts) is not { } center) return;

        var participants = Participants(facts, center);
        var npcs = facts.Near(center.Position, Math.Max(_radius, 1000)).Where(c => !c.IsPlayer && CanTalk(c)).Take(20).ToList();
        if (participants.Count == 0 && npcs.Count == 0) return;

        var body = new Dictionary<string, object?>
        {
            ["participants"] = participants.Select(c => c.Context(facts.Day, facts.Hour, facts.Minute)).ToList(),
            ["npcs"] = npcs.Select(c => c.Context(facts.Day, facts.Hour, facts.Minute)).ToList(),
        };
        bridge.Listen();
        bridge.Request("/radiant", Report(body, "player_context"), null);
    }

    /// <summary>Whether a character can take part in a radiant talk: awake, and not an animal (the original's lists leave animals out).</summary>
    static bool CanTalk(CharacterFacts c) => !c.Down && !c.Animal;

    /// <summary>The character the talk forms round: the lead, else the first of the player's characters that can talk.</summary>
    static CharacterFacts? Center(GameFacts facts) => facts.Of(facts.Lead) is { } lead && CanTalk(lead)
        ? lead
        : facts.Characters.Values.FirstOrDefault(c => c.IsPlayer && CanTalk(c));

    /// <summary>
    /// The squad's talkers: <paramref name="center"/>, then the player's characters nearest it within the talk radius, at most
    /// <see cref="MostTalkers"/>; none when fewer than <see cref="FewestTalkers"/> stand together.
    /// </summary>
    List<CharacterFacts> Participants(GameFacts facts, CharacterFacts center)
    {
        var near = facts.Near(center.Position, _radius).Where(c => c.IsPlayer && c.Id != center.Id && CanTalk(c));
        List<CharacterFacts> talkers = [center, .. near.Take(MostTalkers - 1)];
        return talkers.Count < FewestTalkers ? [] : talkers;
    }

    /// <summary><c>SET_CONFIG: name: value</c> for the settings this side keeps.</summary>
    void Config(string rest)
    {
        int colon = rest.IndexOf(':');
        if (colon < 0) return;

        string name = rest[..colon].Trim(), value = rest[(colon + 1)..].Trim();
        bool number = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v);
        switch (name)
        {
            case "g_enableRadiant": _radiantOn = value == "1"; break;
            case "g_radiantIntervalSeconds" when number && v > 0: _radiantSeconds = v; break;
            case "g_proximityRadius" when number && v > 0: _radius = (float)v; break;
        }
    }
}
