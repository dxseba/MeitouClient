using System.Globalization;
using System.Numerics;
using Meitou.Game.Ui;
using Meitou.Simulation.Population;

namespace Meitou.HiddenFactionRelations;

/// <summary>
/// The "Hidden Factions" view as an overlay window (the original's was a tab of the game's Options window, which the API does not offer): title,
/// the player's faction, search, sort, scope and non-zero controls, the "Showing N / M" line, four count cards and the faction rows with their
/// value and band in the sign's colour. Esc or Close shuts it.
/// </summary>
sealed class RelationsWindow(PopulationData population, HfrSettings settings, Action<string> log) : IUiExtension
{
    #region State and actions

    /// <summary>
    /// The sort choices' texts, in <see cref="FactionSort"/> order.
    /// </summary>
    static readonly string[] SortTexts = ["Relation ascending", "Relation descending", "Name A-Z", "Name Z-A"];

    /// <summary>
    /// Whether the window shows (host thread).
    /// </summary>
    bool _open;

    /// <summary>
    /// The view's choices; the original opens on hidden factions, non-zero only, relation ascending.
    /// </summary>
    FactionQuery _query = new(HiddenOnly: true, NonZeroOnly: true, Search: "", Sort: FactionSort.RelationAscending);

    /// <summary>
    /// The last view written to the log (debug logging).
    /// </summary>
    string _logged = "";

    /// <summary>
    /// The registered actions' keys.
    /// </summary>
    string _close = "", _search = "", _sort = "", _scope = "", _nonZero = "";

    /// <summary>
    /// The registered styles' keys.
    /// </summary>
    string _panel = "", _text = "", _button = "", _card = "", _box = "";

    /// <summary>
    /// The extension's id.
    /// </summary>
    public string Id => "dxseba.hiddenfactionrelations.ui";

    /// <summary>
    /// Opens or shuts the window (the key action); nothing while the mod is disabled.
    /// </summary>
    public void Toggle() => _open = !_open && settings.Enabled;

    /// <summary>
    /// Registers the styles, actions, Esc handling and the overlay.
    /// </summary>
    public void Register(UiRegistration registration)
    {
        RegisterStyles(registration);
        _close = registration.RegisterAction("close", _ => _open = false);
        _search = registration.RegisterAction("search", c => _query = _query with { Search = c.Text });
        _sort = registration.RegisterAction("sort", _ => _query = _query with { Sort = NextSort(_query.Sort) });
        _scope = registration.RegisterAction("scope", _ => _query = _query with { HiddenOnly = !_query.HiddenOnly });
        _nonZero = registration.RegisterAction("non-zero", _ => _query = _query with { NonZeroOnly = !_query.NonZeroOnly });
        registration.AddKeyInput(Escape);
        registration.Contribute(UiSlots.Overlay, Build, order: 58);
    }

    /// <summary>
    /// The sort after <paramref name="sort"/>, wrapping round.
    /// </summary>
    static FactionSort NextSort(FactionSort sort) => (FactionSort)(((int)sort + 1) % SortTexts.Length);

    /// <summary>
    /// Esc shuts the open window.
    /// </summary>
    bool Escape(UiKeyInput input)
    {
        if (!_open || !input.Cancel)
        {
            return false;
        }

        _open = false;
        return true;
    }

    /// <summary>
    /// Registers the panel, text, button, card and search box styles.
    /// </summary>
    void RegisterStyles(UiRegistration registration)
    {
        var pad = new Meitou.Data.Ui.UiInsets(6, 1, 6, 1);
        _panel = registration.RegisterStyle("panel", new() { Background = new(.10f, .085f, .07f, .95f), Text = Colours.Ink });
        _text = registration.RegisterStyle("text", new() { Text = Colours.Ink, TextPadding = pad });
        _card = registration.RegisterStyle("card", new() { Background = new(.15f, .125f, .10f, .95f), Text = Colours.Ink, TextPadding = pad });
        _box = registration.RegisterStyle("box", new() { Background = new(.05f, .045f, .04f, 1), Text = Colours.Ink, TextPadding = pad });
        _button = registration.RegisterStyle("button", new()
        {
            Background = new(.20f, .15f, .11f, .95f), Hover = new(.32f, .22f, .16f, 1), Text = Colours.Ink, TextPadding = pad, TextAlign = "Center",
        });
    }

    /// <summary>
    /// Writes the view to the log when it changed (debug logging only).
    /// </summary>
    void LogView(FactionViewResult view)
    {
        if (!settings.DebugLogging)
        {
            return;
        }

        var q = _query;
        string text = string.Create(CultureInfo.InvariantCulture,
            $"view hidden={q.HiddenOnly} nonZero={q.NonZeroOnly} sort={q.Sort} search=\"{q.Search}\" -> {view.Rows.Count}/{view.Total}");
        if (text != _logged)
        {
            _logged = text;
            log(text);
        }
    }

    #endregion

    #region Layout

    /// <summary>
    /// Space around and between the window's parts, pixels.
    /// </summary>
    const float Pad = 10, Gap = 6;

    /// <summary>
    /// A text line's and a faction row's height (rows step 28 with the gap, as the original's).
    /// </summary>
    const float Line = 24, Row = 26;

    /// <summary>
    /// The card row's and the list's heights.
    /// </summary>
    const float CardHeight = 52, ListHeight = 392;

    /// <summary>
    /// The sort, scope and non-zero buttons' widths.
    /// </summary>
    const float SortWidth = 170, ScopeWidth = 130, FilterWidth = 160;

    /// <summary>
    /// The value, band and origin columns' widths, and room for the list's scroll bar.
    /// </summary>
    const float ValueWidth = 80, BandWidth = 90, OriginWidth = 170, ScrollRoom = 22;

    /// <summary>
    /// The window, or a hidden node while it is shut.
    /// </summary>
    UiNode Build(UiFrameContext frame)
    {
        if (!_open || !settings.Enabled)
        {
            return new UiNode("hfr-hidden") { Visible = false };
        }

        var view = FactionView.Build(population, _query);
        LogView(view);

        float width = Math.Max(700, settings.SearchWidth + SortWidth + ScopeWidth + FilterWidth + 3 * Gap + 2 * Pad);
        float inner = width - 2 * Pad;
        UiNode[] parts = [Header(inner), PlayerLine(), Captions(), Toolbar(), Showing(view), Cards(view, inner), List(view, inner)];
        float height = 2 * Pad + parts.Sum(p => p.Placement.Height.Pixels) + (parts.Length - 1) * Gap;

        var window = new UiNode("hfr-window")
        {
            Placement = new(width, height, Left: (frame.Viewport.Width - width) / 2, Top: 90),
            Style = _panel, Flow = UiFlow.Column, Padding = Pad, Gap = Gap,
        };
        window.Children.AddRange(parts);

        var root = new UiNode("hfr") { Placement = UiPlacement.Fill, Pickable = false };
        root.Children.Add(window);
        return root;
    }

    /// <summary>
    /// The title and the Close button.
    /// </summary>
    UiNode Header(float inner)
    {
        var row = RowNode("hfr-header", Line);
        row.Children.Add(Label("hfr-title", "HIDDEN FACTION RELATIONS", inner - 80 - Gap, Colours.Ink));
        row.Children.Add(Button("hfr-close", "Close", _close, 80, Line));
        return row;
    }

    /// <summary>
    /// "Player faction: name [string id]".
    /// </summary>
    UiNode PlayerLine()
    {
        string text = "Player faction: ";
        int player = population.PlayerFaction;
        if (population.Relations.Contains(player))
        {
            string id = population.Relations.Factions[player].Id;
            text += population.ShownFactionName(player) + (id.Length > 0 ? $" [{id}]" : "");
        }

        return Label("hfr-player", text, UiLength.Fill, Colours.CardLabel);
    }

    /// <summary>
    /// The controls' captions: Search, Sort, Scope, Filter.
    /// </summary>
    UiNode Captions()
    {
        var row = RowNode("hfr-captions", Line);
        row.Children.Add(Label("hfr-c-search", "Search", settings.SearchWidth, Colours.CardLabel));
        row.Children.Add(Label("hfr-c-sort", "Sort", SortWidth, Colours.CardLabel));
        row.Children.Add(Label("hfr-c-scope", "Scope", ScopeWidth, Colours.CardLabel));
        row.Children.Add(Label("hfr-c-filter", "Filter", FilterWidth, Colours.CardLabel));
        return row;
    }

    /// <summary>
    /// The search box and the sort, scope and non-zero buttons.
    /// </summary>
    UiNode Toolbar()
    {
        float height = settings.SearchHeight;
        var row = RowNode("hfr-toolbar", height);
        row.Children.Add(new UiNode("hfr-search", UiNodeKind.TextBox)
        {
            Placement = new(settings.SearchWidth, height), Text = _query.Search, Action = _search, Style = _box, MaxLength = 64,
            Focus = settings.AutoFocusSearch,
        });
        row.Children.Add(Button("hfr-sort", SortTexts[(int)_query.Sort], _sort, SortWidth, height));
        row.Children.Add(Button("hfr-scope", _query.HiddenOnly ? "Scope: hidden" : "Scope: all", _scope, ScopeWidth, height));
        row.Children.Add(Button("hfr-non-zero", _query.NonZeroOnly ? "Non-zero only: on" : "Non-zero only: off", _nonZero, FilterWidth, height));
        return row;
    }

    /// <summary>
    /// "Showing N / M hidden factions" (or "factions" for all).
    /// </summary>
    UiNode Showing(FactionViewResult view)
    {
        string noun = _query.HiddenOnly ? " hidden factions" : " factions";
        string text = string.Create(CultureInfo.InvariantCulture, $"Showing {view.Rows.Count} / {view.Total}{noun}");
        return Label("hfr-showing", text, UiLength.Fill, Colours.Ink);
    }

    /// <summary>
    /// The four cards: total shown, hostile, friendly, neutral.
    /// </summary>
    UiNode Cards(FactionViewResult view, float inner)
    {
        float width = (inner - 3 * Gap) / 4;
        var row = RowNode("hfr-cards", CardHeight);
        row.Children.Add(Card("hfr-card-total", _query.HiddenOnly ? "TOTAL HIDDEN" : "TOTAL SHOWN", view.Rows.Count, Colours.Total, width));
        row.Children.Add(Card("hfr-card-hostile", "HOSTILE", view.Hostile, Colours.Negative, width));
        row.Children.Add(Card("hfr-card-friendly", "FRIENDLY", view.Friendly, Colours.Positive, width));
        row.Children.Add(Card("hfr-card-neutral", "NEUTRAL", view.Neutral, Colours.Zero, width));
        return row;
    }

    /// <summary>
    /// One card: its label above its count.
    /// </summary>
    UiNode Card(string id, string label, int count, Vector4 tone, float width)
    {
        var card = new UiNode(id) { Placement = new(width, CardHeight), Style = _card, Flow = UiFlow.Column, Padding = 2, Pickable = false };
        card.Children.Add(Label(id + "-label", label, UiLength.Fill, Colours.CardLabel));
        card.Children.Add(new UiNode(id + "-count", UiNodeKind.Label)
        {
            Placement = new(UiLength.Fill, Line), Text = count.ToString(CultureInfo.InvariantCulture), Style = _text, TextColour = tone,
            TextScale = 1.3f,
        });
        return card;
    }

    /// <summary>
    /// The faction rows in a scroll view, or the empty-state text.
    /// </summary>
    UiNode List(FactionViewResult view, float inner)
    {
        var list = new UiNode("hfr-list", UiNodeKind.ScrollView)
        {
            Placement = new(inner, ListHeight), Flow = UiFlow.Column, Gap = 2, ScrollStep = Row + 2,
        };

        if (view.Rows.Count == 0)
        {
            list.Children.Add(Label("hfr-empty", EmptyText(view), UiLength.Fill, Colours.CardLabel));
            return list;
        }

        float nameWidth = inner - ScrollRoom - OriginWidth - ValueWidth - BandWidth - 3 * Gap;
        for (int i = 0; i < view.Rows.Count; i++)
        {
            list.Children.Add(FactionLine(view.Rows[i], i, nameWidth));
        }

        return list;
    }

    /// <summary>
    /// One faction: name, origin, value and band, the last two in the sign's colour.
    /// </summary>
    UiNode FactionLine(FactionRow faction, int index, float nameWidth)
    {
        var tone = Colours.Tone(faction.Relation);
        var row = RowNode($"hfr-row{index}", Row);
        row.Children.Add(Label($"hfr-row{index}-name", faction.Name, nameWidth, Colours.Ink));
        row.Children.Add(Label($"hfr-row{index}-origin", faction.Origin, OriginWidth, Colours.Origin));
        row.Children.Add(Label($"hfr-row{index}-value", FactionView.ValueText(faction.Relation), ValueWidth, tone));
        row.Children.Add(Label($"hfr-row{index}-band", FactionView.Band(faction.Relation), BandWidth, tone));
        return row;
    }

    /// <summary>
    /// The original's empty-state text for the scope, telling an empty scope from one the filters emptied.
    /// </summary>
    string EmptyText(FactionViewResult view) => (_query.HiddenOnly, view.Total == 0) switch
    {
        (true, true) => "No hidden factions were available in the current world.",
        (true, false) => "No hidden factions match the current view.",
        (false, true) => "No factions with relation data were available in the current world.",
        _ => "No factions match the current view.",
    };

    /// <summary>
    /// A row of nodes, <paramref name="height"/> high, across the window.
    /// </summary>
    static UiNode RowNode(string id, float height) =>
        new(id) { Placement = new(UiLength.Fill, height), Flow = UiFlow.Row, Gap = Gap, Pickable = false };

    /// <summary>
    /// A one-line label in <paramref name="colour"/>.
    /// </summary>
    UiNode Label(string id, string text, UiLength width, Vector4 colour) =>
        new(id, UiNodeKind.Label) { Placement = new(width, Line), Text = text, Style = _text, TextColour = colour };

    /// <summary>
    /// A button running <paramref name="action"/>.
    /// </summary>
    UiNode Button(string id, string text, string action, float width, float height) =>
        new(id, UiNodeKind.Button) { Placement = new(width, height), Text = text, Style = _button, Action = action };

    #endregion
}

/// <summary>
/// The original's colours (decompile constants): red below 0, green above, yellow at 0, near-white for the total, greys for origins and labels.
/// </summary>
static class Colours
{
    /// <summary>
    /// Ordinary text.
    /// </summary>
    public static readonly Vector4 Ink = new(.91f, .86f, .74f, 1);

    /// <summary>
    /// A negative relation.
    /// </summary>
    public static readonly Vector4 Negative = new(.95f, .33f, .28f, 1);

    /// <summary>
    /// A positive relation.
    /// </summary>
    public static readonly Vector4 Positive = new(.33f, .86f, .55f, 1);

    /// <summary>
    /// A relation of 0.
    /// </summary>
    public static readonly Vector4 Zero = new(.90f, .78f, .38f, 1);

    /// <summary>
    /// The total card's count.
    /// </summary>
    public static readonly Vector4 Total = new(.92f, .92f, .92f, 1);

    /// <summary>
    /// A row's origin.
    /// </summary>
    public static readonly Vector4 Origin = new(.48f, .48f, .48f, 1);

    /// <summary>
    /// The cards' labels and secondary lines.
    /// </summary>
    public static readonly Vector4 CardLabel = new(.72f, .72f, .72f, 1);

    /// <summary>
    /// The colour of a relation's sign.
    /// </summary>
    public static Vector4 Tone(float relation) => relation < 0 ? Negative : relation > 0 ? Positive : Zero;
}
