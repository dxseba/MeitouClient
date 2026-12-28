using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.SentientSands;

/// <summary>
/// The chat (the original's key, <c>\</c> by default): a window from the selected character to the character under the pointer or the NPC nearest
/// it, a text box sent to the server's <c>/chat</c> on Enter or Send, the conversation's lines, the speaker, target and mode buttons, the barter
/// table, the offer popup, Trade (the game's trade window) and Cancel. Each frame the server's messages and answers are taken in, the game events
/// reported and radiant talks started. Interface thread only.
/// </summary>
sealed partial class ChatWindow(ModContext context, ServerBridge bridge, SentientSettings settings) : IUiExtension
{
    const float Reach = 300;

    readonly List<string> _log = [];
    CharacterId _npc = CharacterId.None, _player = CharacterId.None;
    string _npcName = "", _text = "";
    bool _open;

    /// <summary>The character under the pointer at the last frame (the chat key opens on it).</summary>
    CharacterId? _hovered;

    public string Id => "dxseba.sentientsands.chat";

    #region Opening

    /// <summary>
    /// The chat key: opens on the character under the pointer (an NPC or a squad mate, within 300 of the first selected character), else on the
    /// NPC nearest that character; or closes.
    /// </summary>
    public void Toggle(Game.Host.Input.ModKeyContext key)
    {
        if (_open)
        {
            Close();
            return;
        }

        if (key.Selected.Count == 0 || Target(key.Snapshot, key.Selected[0]) is not { } npc) return;

        Open(key.Selected[0], npc.Id, npc.Name);
    }

    /// <summary>The character the chat opens on for the speaker <paramref name="from"/>: the hovered one, else the nearest NPC.</summary>
    CharacterSnapshot? Target(WorldSnapshot snapshot, CharacterId from)
    {
        var me = snapshot.Characters.FirstOrDefault(c => c.Id == from);
        if (me is null) return null;

        float Far(CharacterSnapshot c) => System.Numerics.Vector3.Distance(c.Position, me.Position);
        bool Talkable(CharacterSnapshot c) => c.Id != from && c.Body is { Dead: false } && Far(c) <= Reach;

        var hovered = _hovered is { } h ? snapshot.Characters.FirstOrDefault(c => c.Id == h) : null;
        if (hovered is not null && Talkable(hovered)) return hovered;

        return snapshot.Characters.Where(c => !c.IsPlayer && Talkable(c)).OrderBy(Far).FirstOrDefault();
    }

    void Close()
    {
        _request++;
        _recoverAt = 0;
        _open = false;
        _barter = false;
        Hold(false);
    }

    /// <summary>Trigger Radiant: closes the window and starts a radiant talk now.</summary>
    void TriggerRadiant()
    {
        Close();
        _elapsed = 0;
        SendRadiant();
    }

    #endregion

    #region Each frame

    /// <summary>Each frame: the server's messages, the answers to requests, renames, a due offer popup, and the radiant clock.</summary>
    public void Frame(ModFrame frame)
    {
        _hovered = frame.Hovered;
        bridge.Listen();
        bridge.RunReplies();
        if (_recoverAt > 0 && _clock.ElapsedMilliseconds >= _recoverAt) Recover();
        while (bridge.Incoming.TryDequeue(out string? message)) Take(message, frame.Tick);

        while (SentientSystem.Renamed.TryDequeue(out var renamed))
        {
            if (SentientSystem.Facts.Context(renamed) is { } ctx) bridge.Post("/squad_rename", System.Text.Json.JsonSerializer.Serialize(ctx));
        }

        AwaitOffer();
        Radiant(context.Interface.Paused);
    }

    int _request;
    long _recoverAt;
    string _pendingText = "";
    string? _recovered;
    long _ignoreUntil;

    void Take(string message, long tick)
    {
        _heardMs = _clock.ElapsedMilliseconds;
        // SSR wraps control messages that are outside its four passthrough prefixes.
        if (message.StartsWith("CMD: SET_CONFIG: ", StringComparison.Ordinal)
            || message.StartsWith("CMD: REPORT:", StringComparison.Ordinal)) message = message[5..];
        if (Command(message)) return;

        if (_open && ServerMessage.Sayer(message) == _npc && ServerMessage.Shown(message) is { } line)
        {
            _request++;
            _recoverAt = 0;
            if (line == _recovered && _clock.ElapsedMilliseconds < _ignoreUntil)
            {
                _recovered = null;
                return;
            }
        }
        if (ServerMessage.Parse(message, _player) is { } command) context.Enqueue(command with { Tick = tick });
        if (ServerMessage.Shown(message) is { } shown && Concerns(message)) Add(shown);
    }

    /// <summary>The messages the interface answers itself: offers, barter turns, settings and the report.</summary>
    bool Command(string message)
    {
        if (message.StartsWith("CMD: OFFER: ", StringComparison.Ordinal)) Offer(message[12..]);
        else if (message.StartsWith("CMD: OFFER_GONE", StringComparison.Ordinal)) OfferGone();
        else if (message.StartsWith("CMD: BARTER_TURN:", StringComparison.Ordinal)) BarterTurn(message[17..]);
        else if (message.StartsWith("SET_CONFIG: ", StringComparison.Ordinal)) Config(message[12..]);
        else if (message.StartsWith("REPORT:", StringComparison.Ordinal)) Report("/report");
        else return message.StartsWith("CMD:", StringComparison.Ordinal) || message.StartsWith("APPLY_TRANSLATION:", StringComparison.Ordinal);

        return true;
    }

    void Add(string line)
    {
        _shown = -1;
        _log.Add(line);
        if (_log.Count > 60) _log.RemoveAt(0);
    }

    #endregion

    #region Requests

    /// <summary>The game events since the last request (the plugin sends them with every request).</summary>
    static List<Dictionary<string, object?>> Events()
    {
        var events = new List<Dictionary<string, object?>>();
        while (SentientSystem.Events.TryDequeue(out var e)) events.Add(e);
        return events;
    }

    /// <summary>The report's parts every request carries: the player's context, the events and the town lists.</summary>
    Dictionary<string, object?> Report(Dictionary<string, object?> body, string playerKey)
    {
        var facts = SentientSystem.Facts;
        body[playerKey] = facts.Context(facts.Lead);
        body["events"] = Events();
        body["changed_towns"] = facts.ChangedTowns;
        body["unique_states"] = null;
        body["player_towns"] = facts.PlayerTowns;
        return body;
    }

    void Report(string path) => bridge.Request(path, Report([], "player"), null);

    /// <summary>
    /// Posts the line to <c>/chat</c>. While a popup the last answer announced has not come, the line is kept and the popup asked for instead, as
    /// the original does (decompile: <c>{"answer": "show"}</c> to <c>/offer</c> on a send).
    /// </summary>
    void Send()
    {
        string text = Outgoing();
        if (text.Length == 0 || _npc.IsNone && !_anyone) return;

        if (OfferMissing)
        {
            _offerDue = false;
            ShowOffer();
            return;
        }

        int request = ++_request;
        var target = _npc;
        var speaker = _player;
        bool direct = !_anyone && !_barter;
        _pendingText = text;
        _recovered = null;
        _recoverAt = 0;
        bridge.Request("/chat", ChatBody(text), answer =>
        {
            Answered(answer);
            if (direct && request == _request && _open && !_anyone && target == _npc && speaker == _player
                && answer is { ValueKind: System.Text.Json.JsonValueKind.Object } a
                && a.TryGetProperty("status", out var status) && status.ToString() == "ok")
                _recoverAt = _clock.ElapsedMilliseconds + 5000;
        });
        _text = "";
        _refocus = true;
    }

    /// <summary>
    /// The line to send. At the barter table every line is a trade line: the original's barter box sends <c>!b </c> and its text, or
    /// "How about this deal?" when it is empty (decompile); a line already marked with <c>!</c> goes as it is.
    /// </summary>
    string Outgoing()
    {
        string text = _text.Trim();
        if (!_barter || text.StartsWith('!')) return text;

        return "!b " + (text.Length == 0 ? context.Tr("How about this deal?") : text);
    }

    /// <summary>
    /// The <c>/chat</c> body. A line to Anyone names the speaker as its target, as the original's does (server <c>chat/routes.py</c>), with
    /// <c>anyone</c> set.
    /// </summary>
    Dictionary<string, object?> ChatBody(string text)
    {
        var facts = SentientSystem.Facts;
        var target = _anyone ? _player : _npc;
        string npcLabel = $"{(_anyone ? SpeakerName : _npcName)}|{ServerMessage.Key(target)}";
        var body = new Dictionary<string, object?>
        {
            ["npc"] = npcLabel, ["npcs"] = new[] { npcLabel }, ["player"] = facts.Of(_player)?.Name ?? "Drifter", ["message"] = text,
            ["mode"] = Modes[_mode], ["anyone"] = _anyone, ["context"] = facts.Context(target), ["speaker_key"] = ServerMessage.Key(_player),
            ["nearby"] = NearbyContexts(facts),
        };
        Report(body, "speaker");
        body["speaker"] = facts.Context(_player);
        if (_barter) body["barter"] = BarterWindow(facts);

        return body;
    }

    /// <summary>The 12 characters nearest the speaker besides the two talking (the server's overhearers).</summary>
    IEnumerable<Dictionary<string, object?>> NearbyContexts(GameFacts facts)
    {
        var at = facts.Of(_player)?.Position ?? default;
        return facts.Near(at, float.MaxValue).Where(c => c.Id != _npc && c.Id != _player).Take(12)
            .Select(c => c.Context(facts.Day, facts.Hour, facts.Minute));
    }

    #endregion
}
