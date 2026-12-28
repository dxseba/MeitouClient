using System.Numerics;
using System.Text.Json;
using Meitou.Simulation;

namespace Meitou.SentientSands;

/// <summary>
/// Who talks to whom, as the original's speaker and target buttons choose it: the speaker is one of the player's characters, the target a
/// character near the speaker or Anyone (the server's <c>anyone</c>: the line goes to everyone near the speaker, and the server picks who
/// answers). The mode is talk, yell or whisper (the server's hearing radii). The thread already open with the target fills the window
/// (<c>/chat_thread</c>: its title and lines).
/// </summary>
sealed partial class ChatWindow
{
    static readonly string[] Modes = ["talk", "yell", "whisper"];

    /// <summary>The line goes to Anyone; the speaker stands in as its target.</summary>
    bool _anyone;

    /// <summary>The index in <see cref="Modes"/>; kept between chats, as the original keeps it.</summary>
    int _mode;

    /// <summary>The open thread's title, or empty.</summary>
    string _header = "";

    void Open(CharacterId speaker, CharacterId target, string name)
    {
        (_open, _anyone, _npc, _player, _npcName, _text, _header) = (true, false, target, speaker, name, "", "");
        _log.Clear();
        _deal.Clear();
        bridge.Listen();
        Hold(true);
        FetchThread();
    }

    /// <summary>The target held while the chat is open (a follow order on the speaker); Anyone holds no one.</summary>
    void Hold(bool hold)
    {
        if (_anyone || _npc.IsNone) return;

        context.Enqueue(new ChatTalk(_npc, _player, Hold: hold, Trade: false) { Tick = context.Tick });
    }

    /// <summary>The next of the player's characters near the target as the speaker (never the target itself).</summary>
    void NextSpeaker()
    {
        var facts = SentientSystem.Facts;
        var near = facts.Of(_anyone ? _player : _npc)?.Position ?? facts.Of(_player)?.Position ?? default;
        var speakers = facts.Characters.Values
            .Where(c => c.IsPlayer && !c.Down && !c.Animal && c.Id != _npc && Vector3.Distance(c.Position, near) <= SquadReach)
            .OrderBy(c => c.Name, StringComparer.Ordinal).ThenBy(c => c.Key, StringComparer.Ordinal).ToList();
        if (speakers.Count == 0) return;

        int at = speakers.FindIndex(c => c.Id == _player);
        Hold(false);
        _player = speakers[(at + 1) % speakers.Count].Id;
        Hold(true);
        FetchThread();
    }

    /// <summary>The next character near the speaker as the target, nearest first, then Anyone, then round again.</summary>
    void NextTarget()
    {
        var facts = SentientSystem.Facts;
        if (facts.Of(_player) is not { } speaker) return;

        var targets = facts.Near(speaker.Position, Reach).Where(c => c.Id != _player && !c.Down).ToList();
        int at = _anyone ? targets.Count : targets.FindIndex(c => c.Id == _npc);
        int next = (at + 1) % (targets.Count + 1);
        Hold(false);
        _barter = _barter && next < targets.Count;
        (_anyone, _npc, _npcName) = next < targets.Count ? (false, targets[next].Id, targets[next].Name) : (true, CharacterId.None, "");
        Hold(true);
        FetchThread();
    }

    string TargetName => _anyone ? context.Tr("Anyone") : _npcName;

    string SpeakerName => SentientSystem.Facts.Of(_player)?.Name ?? "";

    // If pipe delivery failed, only replay a new reply from the current direct conversation.
    static string WithoutTime(string line) =>
        line.StartsWith("[Day ", StringComparison.Ordinal) && line.IndexOf(']') is int end && end >= 5
            ? line[(end + 1)..].TrimStart() : line;

    void Recover()
    {
        _recoverAt = 0;
        if (!_open || _anyone || SentientSystem.Facts.Of(_npc) is not { } facts) return;
        int request = _request;
        var target = _npc;
        var body = new Dictionary<string, object?> { ["npc_id"] = "h:" + facts.Key, ["anyone"] = false };
        bridge.Request("/chat_thread", body, answer =>
        {
            if (!_open || _anyone || target != _npc || request != _request ||
                answer is not { ValueKind: JsonValueKind.Object } a ||
                !a.TryGetProperty("lines", out var lines) || lines.ValueKind != JsonValueKind.String) return;
            if (!a.TryGetProperty("open", out var open) || open.ValueKind != JsonValueKind.True) return;
            var history = lines.GetString()!.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (history.Length < 2 || _log.Contains(history[^1])) return;
            string previous = WithoutTime(history[^2]);
            string expected = SpeakerName + ": " + _pendingText;
            if (previous != expected && previous != "(Whispered) " + expected && previous != "(Yelled) " + expected) return;
            string last = WithoutTime(history[^1]);
            string prefix = _npcName + ": ";
            if (!last.StartsWith(prefix, StringComparison.Ordinal) || last.Length <= prefix.Length) return;
            Thread(answer);
            _recovered = last;
            _ignoreUntil = _clock.ElapsedMilliseconds + 10000;
            context.Enqueue(new ChatLine(target, last[prefix.Length..]) { Tick = context.Tick });
        });
    }

    /// <summary>
    /// Asks for the thread already open with the target (with Anyone: the speaker's thread of lines to Anyone); the header says so meanwhile, as
    /// the original's does. An answer for an earlier target is dropped.
    /// </summary>
    void FetchThread()
    {
        _request++;
        _recoverAt = 0;
        _recovered = null;
        _header = context.Tr("Loading the conversation...");
        _log.Clear();
        var who = _anyone ? _player : _npc;
        if (SentientSystem.Facts.Of(who) is not { } facts)
        {
            _header = context.Tr("No open conversation.");
            return;
        }

        var body = new Dictionary<string, object?> { ["npc_id"] = "h:" + facts.Key, ["anyone"] = _anyone };
        bridge.Request("/chat_thread", body, answer =>
        {
            if (_open && who == (_anyone ? _player : _npc)) Thread(answer);
        });
    }

    /// <summary>The <c>/chat_thread</c> answer: <c>open</c>, its <c>title</c> and its <c>lines</c> (one to a line).</summary>
    void Thread(JsonElement? answer)
    {
        if (answer is not { ValueKind: JsonValueKind.Object } a)
        {
            _header = context.Tr("Could not load the conversation.");
            return;
        }

        bool open = a.TryGetProperty("open", out var flag) && flag.ValueKind == JsonValueKind.True;
        string title = open && a.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
        _header = title.Length > 0 ? title : context.Tr("No open conversation.");
        if (!open) return;
        if (!a.TryGetProperty("lines", out var lines) || lines.ValueKind != JsonValueKind.String) return;

        _log.Clear();
        foreach (string line in (lines.GetString() ?? "").Split('\n').Where(l => l.Trim().Length > 0)) Add(line.Trim());
    }

    /// <summary>Whether a shown message belongs in the open window: a notice, the player's line, or a line of the speaker or the target.</summary>
    bool Concerns(string message)
    {
        if (!_open) return false;
        if (!message.StartsWith("NPC_SAY: ", StringComparison.Ordinal)) return true;

        var who = ServerMessage.Sayer(message);
        return _anyone || who == _npc || who == _player;
    }
}
