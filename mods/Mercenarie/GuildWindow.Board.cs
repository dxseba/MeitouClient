using System.Globalization;
using System.Numerics;
using Meitou.Game.Ui;

namespace Meitou.Mercenarie;

/// <summary>
/// The contract board page (README "Contract board"): the available offers on the left, the itinerary map in the middle, the selected offer's
/// details and rewards on the right, and the gold "Select this contract" button under the map (halved, beside Negotiate, from guild level 2).
/// </summary>
sealed partial class GuildWindow
{
    const float CardStep = 112;

    /// <summary>The info cards' tops and heights, and the reward cards' (design units).</summary>
    static readonly float[] InfoTop = [48, 130, 218, 304], InfoHeight = [82, 88, 80, 80], RewardTop = [433, 519, 587], RewardHeight = [76, 66, 64];

    void Board(UiNode window, GuildView v, Design d, Styles st, Actions act)
    {
        var board = v.Board ?? [];
        _selected = Math.Clamp(_selected, 0, Math.Max(0, board.Count - 1));
        var offer = board.Count > 0 ? board[_selected] : null;

        window.Children.Add(Offers(v, board, d, st, act));
        window.Children.Add(MapPanel(window, offer, d, st, act));
        window.Children.Add(Details(v, offer, d, st));
        SelectButtons(window, v, offer is not null, d, st, act);
        if (_negotiating && v.Level >= 2 && offer is not null) window.Children.Add(Negotiation(v, d, st, act));
    }

    #region Offers

    UiNode Offers(GuildView v, IReadOnlyList<Contract> board, Design d, Styles st, Actions act)
    {
        var panel = Panel("merc-offers", d, 8, 106, 442, 740, "Board77Panel", st);
        Outline(panel, "merc-offers", d, 442, 740, 1, st.Rule);
        panel.Children.Add(Text("merc-offers-t", _texts["ui.available_offers", "AVAILABLE OFFERS"], d, 14, 4, 412, 40, 17, Cream, st.Left));
        if (board.Count == 0)
        {
            string none = context.Tr("No active contract. Visit a bartender or a Guild House to obtain a mission.");
            panel.Children.Add(Text("merc-offers-none", none, d, 14, 52, 412, 120, 15, Dim, st.Block));
            return panel;
        }

        for (int i = 0; i < Math.Min(board.Count, 6); i++) panel.Children.Add(OfferCard(i, board[i], v, d, st, act));

        panel.Children.Add(Text("merc-offers-f", Rotation(v, board.Count), d, 14, 700, 420, 28, 16, Dim, st.Left));
        return panel;
    }

    UiNode OfferCard(int i, Contract c, GuildView v, Design d, Styles st, Actions act)
    {
        string id = $"merc-offer{i}";
        var card = new UiNode(id, UiNodeKind.Button)
        {
            Placement = d.At(12, 52 + CardStep * i, 418, 106), Style = st.Press, Action = act.Pick, Argument = i.ToString(CultureInfo.InvariantCulture),
        };
        _art?.Paint(card, "Board77Card", d.Px(418), d.Px(106));
        Outline(card, id, d, 418, 106, 2, i == _selected ? st.RuleGold : st.Rule);
        if (_art is not null) card.Children.Add(_art.Icon(id + "-i", BoardArt.ContractIcons, TypeIcon(c.Kind), d.At(18, 26, 52, 52), Cream));

        card.Children.Add(Text(id + "-n", c.ToName, d, 90, 2, 282, 40, 22, Cream, st.Left));
        card.Children.Add(Text(id + "-k", Kind(c.Kind).ToUpperInvariant(), d, 90, 39, 310, 28, 14, Gold, st.Left));
        card.Children.Add(Text(id + "-r", $"[ {Tier(c.Tier)} ]", d, 90, 64, 160, 40, 14, Dim, st.Left));
        card.Children.Add(Text(id + "-p", Cats(Offered(v, i, c)), d, 206, 64, 198, 40, 22, Gold, st.Right));
        return card;
    }

    /// <summary>"N offers Â· next rotation in H h": a board is drawn per town and day, so the next one comes at the next midnight.</summary>
    string Rotation(GuildView v, int count)
    {
        int hours = (int)Math.Ceiling(24 * (v.Day + 1) - v.Hours);
        return $"{count} {_texts["ui.offers", "offers"]} Â· {_texts["ui.next_rotation_in", "next rotation in"]} {Math.Max(1, hours)} h";
    }

    #endregion

    #region Details

    UiNode Details(GuildView v, Contract? c, Design d, Styles st)
    {
        var panel = Panel("merc-details", d, 1156, 106, 372, 740, "Board77Panel", st);
        Outline(panel, "merc-details", d, 372, 740, 1, st.Rule);
        panel.Children.Add(Text("merc-details-t", _texts["board.design.details", "CONTRACT DETAILS"], d, 14, 4, 344, 40, 17, Cream, st.Left));
        if (c is null)
        {
            panel.Children.Add(Text("merc-details-none", _texts["contracts.ui.select", "Select a contract."], d, 14, 52, 344, 40, 15, Dim, st.Left));
            return panel;
        }

        InfoCards(panel, c, d, st);
        panel.Children.Add(Text("merc-reward-t", _texts["board.design.reward", "ESTIMATED REWARD"], d, 14, 395, 344, 34, 17, Cream, st.Left));
        RewardCards(panel, v, c, d, st);
        return panel;
    }

    void InfoCards(UiNode panel, Contract c, Design d, Styles st)
    {
        string[] texts = [Kind(c.Kind), Route(c), $"{_texts["board.design.danger", "DANGER"]}", Group(c)];
        for (int i = 0; i < texts.Length; i++)
        {
            var card = DetailCard(panel, $"merc-info{i}", d, InfoTop[i], InfoHeight[i], st);
            card.Children.Add(InfoIcon(i, c, d, card.Id));
            float font = i == 0 ? 20 : 15;
            card.Children.Add(Text(card.Id + "-t", texts[i], d, 68, 4, 272, InfoHeight[i] - 8, font, Cream, i == 0 ? st.Left : st.Block));
            if (i == 2) DangerPips(card, c.Danger, d, st);
        }
    }

    UiNode InfoIcon(int row, Contract c, Design d, string card)
    {
        if (_art is null) return new UiNode(card + "-i") { Visible = false };

        var place = d.At(6, 14, 48, 48);
        return row switch
        {
            0 => _art.Icon(card + "-i", BoardArt.ContractIcons, TypeIcon(c.Kind), place, TypeColour(c.Kind)),
            1 => _art.Icon(card + "-i", BoardArt.MenuIcons, 2, place),
            2 => _art.Icon(card + "-i", BoardArt.ContractIcons, 7, place, Gold),
            _ => _art.Icon(card + "-i", BoardArt.MenuIcons, 3, place),
        };
    }

    /// <summary>The danger card's "d / 5" and its five marks, lit up to the danger (the original's red and grey).</summary>
    void DangerPips(UiNode card, int danger, Design d, Styles st)
    {
        var lit = new Vector4(.84f, .16f, .25f, 1);
        var dark = new Vector4(.30f, .29f, .26f, 1);
        card.Children.Add(Text(card.Id + "-v", $"{danger} / 5", d, 68, 38, 80, 34, 18, Cream, st.Left));
        if (_art is null) return;

        for (int i = 0; i < 5; i++)
            card.Children.Add(_art.Icon($"{card.Id}-p{i}", BoardArt.ContractIcons, 7, d.At(152 + 34 * i, 43, 23, 23), i < danger ? lit : dark));
    }

    void RewardCards(UiNode panel, GuildView v, Contract c, Design d, Styles st)
    {
        int xp = Pricing.Xp(c.Kind, c.RoundTrip ? 2 * c.Km : c.Km, c.Danger, noLosses: true);
        string[] texts =
        [
            Cats(Offered(v, _selected, c)),
            $"{_texts["board.design.xp", "GUILD XP"]}\n+{xp} ({context.Tr("without losses")})",
            $"{_texts["board.design.reputation", "REPUTATION"]}\n+5  {c.FromName}",
        ];
        int[] icons = [4, 1, 3];
        for (int i = 0; i < texts.Length; i++)
        {
            var card = DetailCard(panel, $"merc-reward{i}", d, RewardTop[i], RewardHeight[i], st);
            if (_art is not null) card.Children.Add(_art.Icon(card.Id + "-i", BoardArt.MenuIcons, icons[i], d.At(6, 12, 46, 46)));

            var (font, colour, style) = i == 0 ? (30f, Gold, st.Left) : (15f, Cream, st.Block);
            card.Children.Add(Text(card.Id + "-t", texts[i], d, 68, 3, 274, RewardHeight[i] - 6, font, colour, style));
        }
    }

    UiNode DetailCard(UiNode panel, string id, Design d, float top, float height, Styles st)
    {
        var card = Panel(id, d, 12, top, 348, height, "Board77Card", st);
        Outline(card, id, d, 348, height, 1, st.Rule);
        panel.Children.Add(card);
        return card;
    }

    string Route(Contract c)
    {
        string km = c.RoundTrip ? $"{c.Km:0} km {context.Tr("each way")}" : $"{c.Km:0} km";
        int days = c.Deadline - (GuildSystem.Current?.Day ?? 0);
        return $"{c.FromName} > {c.ToName}\n{km}  Â·  {Math.Max(0, days)} {context.Tr("day(s)")} {context.Tr("left")}";
    }

    string Group(Contract c) => c.Kind switch
    {
        ContractKind.Mail => $"{_texts["board.design.delivery", "DELIVERY"]}\n1 {_texts["board.design.sealed", "sealed letter(s)"]}",
        ContractKind.Bounty => $"{_texts["board.design.group", "GROUP"]}\n{c.Group} {context.Tr("wanted")}",
        ContractKind.Caravan => $"{_texts["board.design.group", "GROUP"]}\n{c.Group} {context.Tr("caravan members")}",
        ContractKind.Expedition => $"{_texts["board.design.group", "GROUP"]}\n{_texts["ui.lead_scientist", "Lead Scientist"]}",
        _ => $"{_texts["board.design.group", "GROUP"]}\n{Math.Max(1, c.Group)} {context.Tr("client(s)")}",
    };

    #endregion

    #region Selecting and negotiating

    void SelectButtons(UiNode window, GuildView v, bool any, Design d, Styles st, Actions act)
    {
        bool negotiable = v.Level >= 2;
        string select = Confirming ? context.Tr("Confirm contract") : _negotiating ? context.Tr("Accept contract") : _texts["board.design.select", "Select this contract"];
        window.Children.Add(Press("merc-select", d, 464, 862, negotiable ? 334 : 678, 52, select, 24, Dark, act.Accept, "", any, st, "Board77Gold"));
        if (negotiable) window.Children.Add(Press("merc-negotiate", d, 808, 862, 334, 52, context.Tr("Negotiate"), 22, Gold, act.Negotiate, "", any, st));
    }

    /// <summary>The negotiation strip over the map's foot: the demand (-20 % to +25 %, by 5), Propose, and the client's answer.</summary>
    UiNode Negotiation(GuildView v, Design d, Styles st, Actions act)
    {
        var strip = Panel("merc-neg", d, 470, 700, 668, 104, "Board77Card", st, pickable: true);
        Outline(strip, "merc-neg", d, 668, 104, 2, st.RuleGold);
        strip.Children.Add(Press("merc-neg-minus", d, 12, 10, 90, 40, "-5%", 18, Gold, act.Demand, "-5", true, st));
        strip.Children.Add(Text("merc-neg-pc", $"{_percent:+0;-0;0}%", d, 108, 10, 90, 40, 22, Cream, st.Centre));
        strip.Children.Add(Press("merc-neg-plus", d, 204, 10, 90, 40, "+5%", 18, Gold, act.Demand, "5", true, st));
        strip.Children.Add(Press("merc-neg-go", d, 306, 10, 200, 40, context.Tr("Propose"), 18, Gold, act.Propose, "", true, st));

        string answer = v.Negotiation is { } n && n.Index == _selected
            ? $"{n.Answer}  ({context.Tr("Attempts used")}: {n.Attempts}/2)"
            : context.Tr("Demand -20% to +25%; the client's budget is hidden. Two attempts, then the last offer stands.");
        strip.Children.Add(Text("merc-neg-a", answer, d, 12, 56, 644, 40, 14, Cream, st.Left));
        return strip;
    }

    #endregion

    #region Values

    static int Offered(GuildView v, int index, Contract c) => Pricing.Paid(v.Negotiation is { } n && n.Index == index ? n.Offered : c.Reward, v.RewardPercent);

    static string Cats(int amount) => amount.ToString("#,0", CultureInfo.InvariantCulture) + " Cats";

    string Kind(ContractKind k) => GuildSystem.Running?.Name(k) ?? k.ToString();

    string Tier(int tier) => context.Tr(tier switch { 0 => "NEAR", 1 => "MEDIUM", _ => "LONG" });

    /// <summary>The kind's cell in the contract icons: the kind's number (the original's type table, <c>FUN_180145d40</c>).</summary>
    static int TypeIcon(ContractKind k) => (int)k;

    /// <summary>The kind's colour in the original's type table.</summary>
    static Vector4 TypeColour(ContractKind k) => k switch
    {
        ContractKind.Escort => Rgb(55, 210, 54),
        ContractKind.Caravan => Rgb(205, 146, 65),
        ContractKind.Expedition => Rgb(57, 205, 235),
        ContractKind.Bounty => Rgb(206, 76, 83),
        _ => Rgb(210, 183, 98),
    };

    static Vector4 Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f, 1);

    #endregion
}
