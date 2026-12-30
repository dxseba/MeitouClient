using System.Globalization;
using Meitou.Game.Ui;

namespace Meitou.Mercenarie;

/// <summary>
/// The window's other pages in the board's frame and skins: the contracts in progress (each with its stage and Cancel), the history, and the
/// guild (level, XP, Guild Houses, leases, reputation and the Cats to XP exchange). The port's own pages: the original shows these in its
/// separate guild management window, which is not ported (README).
/// </summary>
sealed partial class GuildWindow
{
    const int HistoryLines = 24;

    void ActivePage(UiNode window, GuildView v, Design d, Styles st, Actions act)
    {
        var panel = PagePanel(window, "merc-active", _texts["contracts.ui.active", "IN PROGRESS"], d, st);
        if (v.Active.Count == 0) panel.Children.Add(Text("merc-active-none", context.Tr("No active contract."), d, 14, 52, 900, 40, 16, Dim, st.Left));

        for (int i = 0; i < Math.Min(v.Active.Count, 6); i++) panel.Children.Add(ActiveCard(i, v.Active[i], v.Day, d, st, act));
    }

    UiNode ActiveCard(int i, Contract c, int day, Design d, Styles st, Actions act)
    {
        string id = $"merc-active{i}";
        var card = Panel(id, d, 12, 52 + CardStep * i, 1496, 106, "Board77Card", st, pickable: true);
        Outline(card, id, d, 1496, 106, 1, st.Rule);
        if (_art is not null) card.Children.Add(_art.Icon(id + "-i", BoardArt.ContractIcons, TypeIcon(c.Kind), d.At(18, 26, 52, 52), TypeColour(c.Kind)));

        card.Children.Add(Text(id + "-n", $"{Kind(c.Kind)}:  {c.FromName} > {c.ToName}", d, 90, 2, 900, 40, 22, Cream, st.Left));
        card.Children.Add(Text(id + "-f", Facts(c, day), d, 90, 39, 1000, 28, 15, Gold, st.Left));
        card.Children.Add(Text(id + "-s", $"{context.Tr("Stage")}: {Stage(c)}", d, 90, 66, 900, 32, 15, Dim, st.Left));
        card.Children.Add(Text(id + "-p", Cats(Pricing.Paid(c.Reward, GuildSystem.Current?.RewardPercent ?? 100)), d, 1000, 6, 250, 40, 22, Gold, st.Right));
        string cancel = _texts["contracts.ui.cancel", "CANCEL CONTRACT"];
        card.Children.Add(Press(id + "-x", d, 1276, 30, 204, 46, cancel, 15, Gold, act.Cancel, i.ToString(CultureInfo.InvariantCulture) + "|" + GuildSystem.Key(c), true, st));
        return card;
    }

    string Facts(Contract c, int day)
    {
        string km = c.RoundTrip ? $"{c.Km:0.0} km {context.Tr("each way")}" : $"{c.Km:0.0} km";
        string time = $"{Math.Max(0, c.Deadline - day)} {context.Tr("day(s)")} {context.Tr("left")}";
        return $"{km}   |   {_texts["board.design.danger", "DANGER"]} {c.Danger}/5   |   {Group(c).Replace('\n', ' ')}   |   {time}";
    }

    string Stage(Contract c) => context.Tr(c switch
    {
        { Kind: ContractKind.Mail } => "talk to a bartender at the destination and choose Report a contract",
        { Kind: ContractKind.Bounty, Stage: 3 } => "report to the bartender",
        { Kind: ContractKind.Bounty } => "hunt them down",
        { Squad: < 0 } => "the client is on the way",
        { Stage: 1 } => "research at the ruin",
        { Stage: 2 } => "return leg",
        _ => "outbound",
    });

    void HistoryPage(UiNode window, GuildView v, Design d, Styles st)
    {
        var panel = PagePanel(window, "merc-history", context.Tr("History").ToUpperInvariant(), d, st);
        var lines = v.History.AsEnumerable().Reverse().Take(HistoryLines).Select(History).ToList();
        if (lines.Count == 0) lines.Add(_texts["contracts.ui.empty", "No matching contracts."]);

        Lines(panel, "merc-history", lines, d, st);
    }

    string History(ClosedContract h)
    {
        string result = h.Success ? $"{context.Tr("Completed")}, {Cats(h.Reward)}, +{h.Xp} XP" : context.Tr("Failed");
        return $"{context.Tr("day")} {h.Day}:  {Kind(h.Kind)}  {h.FromName} > {h.ToName}  -  {result}";
    }

    void GuildPage(UiNode window, GuildView v, Design d, Styles st, Actions act)
    {
        var panel = PagePanel(window, "merc-guildpage", $"{_texts["ui.guild_level", "GUILD LEVEL"]} {v.Level}", d, st);
        Lines(panel, "merc-guildpage", [.. Guild(v)], d, st);
        string exchange = context.Tr("CATS > XP EXCHANGE (10,000 Cats: 120 XP)");
        panel.Children.Add(Press("merc-exchange", d, 14, 744, 460, 52, exchange, 17, Gold, act.Exchange, "", true, st));
    }

    IEnumerable<string> Guild(GuildView v)
    {
        string next = v.Level < 10 ? $"{v.Xp} / {Pricing.XpFor(v.Level + 1)} XP" : $"{context.Tr("Prestige")}: {v.Prestige}";
        yield return $"{context.Tr("Guild XP")}: {next}    {context.Tr("day")} {v.Day}";
        yield return $"Funds {v.Funds} Cats    Active contracts {v.Active.Count}    Completed history {v.History.Count}";
        if (v.Salaried > 0)
            yield return $"Payroll {v.Salaried} members    {v.Weekly} Cats / week    Due day {v.Payday}    Paid {v.Paid} Cats"
                + (v.Day >= v.Payday && v.Funds < v.Weekly ? "    Insufficient funds" : "");
        yield return context.Tr("YOUR GUILD HOUSES") + (v.Houses.Count == 0 ? ": " + context.Tr("No active Guild House.") : "");
        foreach (var h in v.Houses) yield return $"    {h.Name}";

        foreach (var l in v.Leases)
        {
            yield return $"    {context.Tr("Lease")}: {l.Weekly} Cats / {context.Tr("week")}, {context.Tr("next")} {context.Tr("day")} {l.NextDue}, "
                + $"{context.Tr("debt")} {l.Debt}";
        }

        yield return context.Tr("AREAS AND REPUTATIONS");
        foreach (var (town, rep) in v.Reputation.OrderByDescending(r => r.Rep).Take(10)) yield return $"    {town}: {rep:+0;-0;0}";
    }

    /// <summary>A page's panel under the header (1520 by 808 units) with its title.</summary>
    UiNode PagePanel(UiNode window, string id, string title, Design d, Styles st)
    {
        var panel = Panel(id, d, 8, 106, 1520, 808, "Board77Panel", st);
        Outline(panel, id, d, 1520, 808, 1, st.Rule);
        panel.Children.Add(Text(id + "-t", title, d, 14, 4, 1000, 40, 17, Cream, st.Left));
        window.Children.Add(panel);
        return panel;
    }

    static void Lines(UiNode panel, string id, IReadOnlyList<string> lines, Design d, Styles st)
    {
        for (int i = 0; i < lines.Count; i++) panel.Children.Add(Text($"{id}-l{i}", lines[i], d, 14, 52 + 28 * i, 1490, 28, 16, Cream, st.Left));
    }
}
