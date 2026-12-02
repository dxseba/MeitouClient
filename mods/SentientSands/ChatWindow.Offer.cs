using System.Text.Json;

namespace Meitou.SentientSands;

/// <summary>
/// The offer popup (server <c>chat/offers.py</c> <c>command</c>): <c>CMD: OFFER: </c> then, one to a line, the offer's id, the NPC's and the
/// speaker's keys, the NPC's name, the popup's text, the <c>CHECK:</c> lines (<c>CATS side n</c>, <c>ITEM holder count name</c>,
/// <c>ROOM holder count name</c>), <c>RESTOCK:</c> and the <c>BOX:</c> lines of a trade (<c>BOX: side text</c>). Accept checks that each side still
/// holds its part and answers <c>/offer</c> with <c>accept</c> (or <c>failed</c>); Decline answers <c>decline</c>; <c>CMD: OFFER_GONE</c> closes it.
/// The <c>/chat</c> answer's <c>offer</c> says a popup is due; the pipe drops a message no pipe instance takes in time, so a popup that does not
/// come is asked for again with <c>/offer</c> <c>show</c> (the server resends it, or <c>OFFER_GONE</c>).
/// </summary>
sealed partial class ChatWindow
{
    /// <summary>How long the server stays quiet, after the answer or its last message, before a due popup is asked for again.</summary>
    const long QuietMs = 10_000;

    sealed record OfferView(string Id, string Npc, string Text, IReadOnlyList<string> Checks, IReadOnlyList<string> PlayerBox,
        IReadOnlyList<string> NpcBox);

    OfferView? _offer;

    /// <summary>A popup the last <c>/chat</c> answer announced, until it is answered or gone; whether it was asked for again; the time of the
    /// server's last word (<see cref="_clock"/>).</summary>
    bool _offerDue, _offerAsked;
    long _heardMs;

    /// <summary>The <c>/chat</c> answer: <c>"offer": true</c> when the reply holds an offer, whose popup comes through the pipe after its
    /// lines.</summary>
    void Answered(JsonElement? answer)
    {
        _heardMs = _clock.ElapsedMilliseconds;
        if (answer is { ValueKind: JsonValueKind.Object } a && a.TryGetProperty("offer", out var offer) && offer.ValueKind == JsonValueKind.True)
        {
            (_offerDue, _offerAsked) = (true, false);
        }
    }

    bool OfferMissing => _offerDue && _offer is null;

    /// <summary>Each frame: a due popup that has not come once the server has been quiet for <see cref="QuietMs"/> is asked for again,
    /// once.</summary>
    void AwaitOffer()
    {
        if (!OfferMissing || _offerAsked || _clock.ElapsedMilliseconds - _heardMs < QuietMs) return;

        _offerAsked = true;
        ShowOffer();
    }

    void ShowOffer() => bridge.Request("/offer", new { answer = "show" }, null);

    void OfferGone()
    {
        _offer = null;
        _offerDue = false;
    }

    void Offer(string rest)
    {
        var lines = rest.Split('\n');
        if (lines.Length < 4) return;

        string Value(string prefix, string line) => line[prefix.Length..].Trim();
        var checks = lines.Where(l => l.StartsWith("CHECK: ", StringComparison.Ordinal)).Select(l => Value("CHECK: ", l)).ToList();
        var boxes = lines.Where(l => l.StartsWith("BOX: ", StringComparison.Ordinal)).Select(l => Value("BOX: ", l)).ToList();
        _offer = new OfferView(lines[0].Trim(), lines[2].Trim(), lines[3].Trim(), checks,
            [.. boxes.Where(b => b.StartsWith("player ", StringComparison.Ordinal)).Select(b => b[7..])],
            [.. boxes.Where(b => b.StartsWith("npc ", StringComparison.Ordinal)).Select(b => b[4..])]);
    }

    void Answer(bool accept)
    {
        if (_offer is not { } offer) return;

        string answer = !accept ? "decline" : Holds(offer) ? "accept" : "failed";
        var f = SentientSystem.Facts;
        bridge.Request("/offer", new { id = offer.Id, answer, npc = offer.Npc, day = f.Day, hour = f.Hour, minute = f.Minute }, null);
        if (answer == "failed") Add(context.Tr("The deal fell through: a side no longer holds its part."));

        OfferGone();
    }

    /// <summary>Whether every CHECK line still holds (the player's cats; the items each holder carries; a trader's stock is not checked).</summary>
    bool Holds(OfferView offer)
    {
        var facts = SentientSystem.Facts;
        foreach (string check in offer.Checks)
        {
            var p = check.Split(' ', 4);
            if (p.Length >= 3 && p[0] == "CATS" && p[1] == "player" && facts.Money < SentientSystem.Cats(p[2])) return false;
            if (p.Length == 4 && p[0] == "ITEM" && !Carries(facts, p[1], int.TryParse(p[2], out int n) ? n : 1, p[3])) return false;
        }

        return true;
    }

    bool Carries(GameFacts facts, string holder, int count, string name)
    {
        var who = holder switch { "player" => _player, "npc" => _npc, _ => ServerMessage.FromKey(holder) ?? _player };
        if (facts.Of(who) is not { } c) return true;
        if (holder == "npc" && c.IsTrader) return true;

        return c.Inventory.Where(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)).Sum(i => i.Count) >= count;
    }
}
