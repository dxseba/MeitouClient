using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.Mercenarie;

/// <summary>
/// The guild window (J, or "I am looking for a contract."), drawn as the original's contract board (README "Contract board"): its header, the
/// offers, the itinerary map and the contract details in its design units and its own art; Contracts, History and Guild as further pages in the
/// same frame. Also the replies to bartenders and Guild House clients, and the building panel's actions. Interface thread only; the world
/// changes through queued commands.
/// </summary>
sealed partial class GuildWindow(ModContext context, GuildSettings settings) : IUiExtension
{
    /// <summary>The design's colours: cream text, gold accents, bronze rules, the gold button's dark text, and dimmed text.</summary>
    static readonly Vector4 Cream = new(.88f, .85f, .79f, 1), Gold = new(.90f, .71f, .42f, 1), Bronze = new(.44f, .37f, .25f, 1),
        Dark = new(.09f, .08f, .04f, 1), Dim = new(.62f, .58f, .52f, 1);

    static readonly string[] Pages = ["Board", "Contracts", "History", "Guild"];

    static volatile bool s_open;
    static volatile int s_page;

    CharacterId _bartender, _player;
    int _selected, _percent;
    bool _negotiating;
    string? _pendingOffer;
    long _confirmUntil;
    bool Confirming => _pendingOffer is not null && _pendingOffer == OfferKey() && Environment.TickCount64 < _confirmUntil;
    BoardArt? _art;
    BoardTexts _texts = BoardTexts.Empty;
    readonly BoardMap _map = new();

    public string Id => "dxseba.mercenarie.guild";

    internal static void Show() => s_open = true;

    public static void Toggle() => s_open = !s_open;

    readonly record struct Styles(string Left, string Right, string Centre, string Block, string Title, string Press, string Rule, string RuleGold,
        string Dot, string Plain);

    readonly record struct Actions(string Page, string Accept, string Cancel, string Close, string Pick, string Demand, string Propose,
        string Exchange, string Negotiate, string Map);

    public void Register(UiRegistration registration)
    {
        string? original = GuildNames.OriginalFolder(context);
        _art = BoardArt.Load(original);
        _texts = BoardTexts.Load(original, context.Language);
        if (_art is null) context.Log("the original's gui/gfx/MercenarieBoard77.xml was not found: the guild window is drawn plain");

        var styles = RegisterStyles(registration);
        var actions = RegisterActions(registration);
        registration.Contribute(UiSlots.Overlay, frame => Build(frame, styles, actions), order: 61);
        registration.AddScreenControls("overview", "MapImage", UiAnchorPlacement.Inside, c => settings.ShowRoutes ? ActiveRoutes(c, styles) : null);
        registration.AddDialogueReplies(Replies);
        registration.AddBuildingActions(BuildingActions);
        if (GuildNames.Load(context) is { } names) registration.AddText(names.Text);
    }

    static Styles RegisterStyles(UiRegistration r) => new(
        r.RegisterStyle("left", Ink("Left VCenter")),
        r.RegisterStyle("right", Ink("Right VCenter")),
        r.RegisterStyle("centre", Ink("Center")),
        r.RegisterStyle("block", Ink("Left Top")),
        r.RegisterStyle("title", Ink("Left VCenter") with { FontName = Design.Capitals }),
        r.RegisterStyle("press", new() { Hover = new(1, 1, 1, .07f), Active = new(1, 1, 1, .12f), Disabled = new(0, 0, 0, .35f) }),
        r.RegisterStyle("rule", new() { Background = Bronze }),
        r.RegisterStyle("rule-gold", new() { Background = Gold }),
        r.RegisterStyle("dot", new() { Background = new(1, .78f, .18f, 1) }),
        r.RegisterStyle("plain", new() { Background = new(.09f, .08f, .07f, .95f) }));

    static UiStyle Ink(string align) => new() { FontName = Design.Font, TextAlign = align, Text = Cream };

    Actions RegisterActions(UiRegistration r) => new(
        r.RegisterAction("page", a => s_page = int.Parse(a.Argument)),
        r.RegisterAction("accept", _ =>
        {
            if (!_negotiating && GuildSystem.Current is { Level: >= 2, Board: { } board }
                && (uint)_selected < (uint)board.Count && board[_selected].Kind is ContractKind.Escort or ContractKind.Caravan)
            {
                _negotiating = true;
                return;
            }
            if (OfferKey() is not { } key) return;
            if (settings.ConfirmAccept && !Confirming)
            {
                _pendingOffer = key;
                _confirmUntil = Environment.TickCount64 + 8000;
                return;
            }
            _pendingOffer = null;
            Send(new AcceptOffer(_selected, _bartender, _player) { OfferKey = key, Tick = context.Tick });
            _negotiating = false;
        }),
        r.RegisterAction("cancel", a =>
        {
            var parts = a.Argument.Split('|', 2);
            if (parts.Length == 2 && int.TryParse(parts[0], out int index))
                Send(new CancelContract(index) { ContractKey = parts[1], Tick = context.Tick });
        }),
        r.RegisterAction("close", _ => s_open = false),
        r.RegisterAction("pick", a => Pick(int.Parse(a.Argument))),
        r.RegisterAction("demand", a => { _pendingOffer = null; _percent = Math.Clamp(_percent + int.Parse(a.Argument), -20, 25); }),
        r.RegisterAction("propose", _ => Send(new NegotiateOffer(_selected, _percent) { OfferKey = OfferKey(), Player = _player, Bartender = _bartender, Tick = context.Tick })),
        r.RegisterAction("exchange", _ => Send(new ExchangeCats(1) { Tick = context.Tick })),
        r.RegisterAction("negotiate", _ => { _pendingOffer = null; _negotiating = !_negotiating; }),
        r.RegisterAction("map", _map.Input));

    string? OfferKey() => GuildSystem.Current?.Board is { } board && (uint)_selected < (uint)board.Count
        ? GuildSystem.Key(board[_selected]) : null;

    void Send(SimCommand command) => context.Enqueue(command);

    /// <summary>Selects offer <paramref name="index"/>: its details, its route on the map, the negotiation's target.</summary>
    void Pick(int index)
    {
        if (index != _selected) (_percent, _negotiating, _pendingOffer) = (0, false, null);

        _selected = index;
        _map.Reset();
    }

    #region Replies and the building panel

    IEnumerable<UiDialogueReply> Replies(UiDialogueContext c)
    {
        var view = GuildSystem.Current;
        if (c.Npc is not { } npc) yield break;
        bool board = IsGiver(npc, view);
        if (!board && (!npc.IsTrader || npc.IsPlayer || view?.Active.Any(a =>
            a.Kind == ContractKind.Mail && a.To == context.Population.TownAt(npc.Position)) != true)) yield break;

        var (giver, player) = (npc.Id, c.Conversation.Player);
        Action<SimCommand> enqueue = c.Enqueue;
        if (board) yield return new UiDialogueReply(context.Tr("I am looking for a contract."), () =>
        {
            _pendingOffer = null;
            (_bartender, _player, _selected, _percent, _negotiating) = (giver, player, 0, 0, false);
            _map.Reset();
            enqueue(new AskBoard(giver, player) { Tick = c.Tick });
            (s_open, s_page) = (true, 0);
            c.Leave();
        });

        bool report = view?.Active.Any(a => a.Kind == ContractKind.Mail || a is { Kind: ContractKind.Bounty, Stage: 3 }) == true;
        if (report)
        {
            yield return new UiDialogueReply(context.Tr("I have come to report a contract."),
                () => enqueue(new ReportToBartender(giver, player) { Tick = c.Tick }));
        }
    }

    /// <summary>
    /// Whom the simulation takes for a contract giver (<c>GuildSystem.Giver</c>): a bartender by its shown or English name or its bar squad, or a
    /// Guild House's waiting client.
    /// </summary>
    bool IsGiver(CharacterSnapshot npc, GuildView? view) =>
        GuildSystem.IsBartenderName(npc.Name, context.Data.Find(npc.RecordId)) || view?.BarSquads.Contains(npc.SquadId) == true
        || view?.Clients.Contains(npc.Id) == true;

    IEnumerable<UiBuildingAction> BuildingActions(UiBuildingContext b)
    {
        if (GuildSystem.Current is not { } view) yield break;

        string key = b.Building.Instance;
        Action<SimCommand> enqueue = b.Enqueue;
        var lease = view.Leases.FirstOrDefault(l => l.Building == key);
        if (lease is not null)
        {
            yield return new UiBuildingAction("END LEASE", "End this lease immediately, without a refund? Existing debt remains due.",
                () => enqueue(new LeaseBuilding(key, End: true) { Tick = b.Tick }));
            yield return new UiBuildingAction($"BUY OUT ({lease.Weekly * 10 + lease.Debt} Cats)", null,
                () => enqueue(new BuyOutLease(key) { Tick = b.Tick }));
        }
        else if (!b.Building.Owned && view.Rent is { } rent && rent.Building == key)
        {
            string tip = $"Weekly rent: {rent.Weekly} Cats, a tenth of its price. The first week is paid at signing.";
            yield return new UiBuildingAction("RENT THIS BUILDING", tip, () => enqueue(new LeaseBuilding(key, End: false) { Tick = b.Tick }));
        }

        if (!b.Building.Owned) yield break;

        bool house = view.Houses.Any(h => h.Building == key);
        string caption = house ? "ABANDON GUILD HOUSE" : "DEFINE GUILD BUILDING";
        yield return new UiBuildingAction(caption, house ? null : "Guild level 3: one Guild House, level 4: three; one per town.",
            () => enqueue(new DefineGuildHouse(key, Abandon: house) { Tick = b.Tick }));
    }

    #endregion
}
