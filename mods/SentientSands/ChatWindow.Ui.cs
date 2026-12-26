using System.Globalization;
using System.Numerics;
using Meitou.Game.Ui;

namespace Meitou.SentientSands;

/// <summary>
/// The chat window's layout, after the original's (README "Facts"): a window at 18.75 % and 21.5 % of the screen, 62.5 % wide and 36.5 % high,
/// drawn with the skins of the game's <c>Kenshi_WindowCX</c> template (its header with "Talking to:" the target and a close button, and its body);
/// the open thread's title in gold; the lines, word-wrapped and scrolled to the newest; the speaker button, Barter, Trade,
/// "Message for" the target and the target button; the text box; the three modes, Send, Cancel and Trigger Radiant. The barter table opens
/// below, the offer popup over it.
/// </summary>
sealed partial class ChatWindow
{
    const float Line = 22, Row = Line + 6, Pad = 12, Gap = 4, Goods = 8, Bar = 14, Head = 38, Inset = 5, SquadBar = 200;

    const int ShownLines = 60;

    const string History = "ss-history";

    static readonly Vector4 Gold = new(1, .9f, .5f, 1);

    readonly record struct Styles(string Header, string Caption, string Shut, string Window, string Text, string Line, string Button, string Chosen,
        string Box, string Field);

    readonly record struct Actions(string Type, string Send, string Barter, string Trade, string Close, string Give, string Take, string Clear,
        string GiveCats, string TakeCats, string Accept, string Decline, string Speaker, string Target, string Mode, string Radiant);

    UiRegistration? _ui;

    /// <summary>The lines at the last layout; the history scrolls to the newest when they change.</summary>
    int _shown = -1;

    /// <summary>A send took the keys from the text box: it is laid out once without focus, so it takes them again.</summary>
    bool _refocus;
    string _dragChat = "";
    Vector2 _chatOffset;

    readonly Dictionary<(string Text, int Width), List<string>> _wrapped = [];

    public void Register(UiRegistration registration)
    {
        _ui = registration;
        registration.AddKeyInput(input =>
        {
            if (!input.Cancel || !_open || _offer is not null) return false;
            Close();
            return true;
        });
        _dragChat = registration.RegisterAction("drag-chat", c =>
        {
            if (c.Kind == UiEventKind.Drag) _chatOffset += c.Delta;
        });
        var styles = RegisterStyles(registration);
        var actions = RegisterActions(registration);
        registration.Contribute(UiSlots.Overlay, frame => Build(frame, styles, actions), order: 61);
    }

    /// <summary>The skins the game's templates are made of (the overlay draws a skin, not a template): <c>Kenshi_WindowCX</c>'s header, close
    /// button and body, <c>Kenshi_Button1</c>'s skin and painted font (its text colours: normal, and checked for the chosen mode), and
    /// <c>Kenshi_EditBox</c>'s input box.</summary>
    static Styles RegisterStyles(UiRegistration r) => new(
        r.RegisterStyle("header", new() { Skin = "Kenshi_GenericWindowHeaderSkin" }),
        r.RegisterStyle("caption", Painted(new(.78f, .72f, .62f, 1)) with { Skin = "Kenshi_TextBoxEmptySkin" }),
        r.RegisterStyle("shut", new() { Skin = "Kenshi_CloseButtonSkin" }),
        r.RegisterStyle("window", new() { Skin = "Kenshi_GenericWindowSkin" }),
        r.RegisterStyle("text", new() { Skin = "Kenshi_TextBoxEmptySkin", TextPadding = new(6, 1, 6, 1) }),
        r.RegisterStyle("line", new() { Text = new(.92f, .88f, .78f, 1), TextPadding = new(4, 0, 4, 0) }),
        r.RegisterStyle("button", Painted(new(.4f, .38f, .357f, 1)) with { Skin = "Kenshi_Button1Skin" }),
        r.RegisterStyle("chosen", Painted(new(.69f, .678f, .596f, 1)) with { Skin = "Kenshi_Button1Skin" }),
        r.RegisterStyle("box", new() { Skin = "Kenshi_GenericInputBoxSkin", TextPadding = new(10, 2, 10, 2) }),
        r.RegisterStyle("field", new() { Skin = "Kenshi_GenericTextBoxFlatSkin" }));

    static UiStyle Painted(Vector4 colour) => new() { FontName = "Kenshi_PaintedTextFont_Medium", TextAlign = "Center", Text = colour };

    Actions RegisterActions(UiRegistration r) => new(
        r.RegisterAction("type", Type),
        r.RegisterAction("send", _ => Send()),
        r.RegisterAction("barter", _ => ToggleBarter()),
        r.RegisterAction("trade", _ => context.Enqueue(new ChatTalk(_npc, _player, Hold: true, Trade: true) { Tick = context.Tick })),
        r.RegisterAction("close", _ => Close()),
        r.RegisterAction("give", a => Put(true, a.Argument, "npc")),
        r.RegisterAction("take", a => Put(false, a.Argument, ServerMessage.Key(_player))),
        r.RegisterAction("clear", _ => ClearDeal()),
        r.RegisterAction("givecats", a => _giveCats = SentientSystem.Cats(a.Text)),
        r.RegisterAction("takecats", a => _takeCats = SentientSystem.Cats(a.Text)),
        r.RegisterAction("accept", _ => Answer(true)),
        r.RegisterAction("decline", _ => Answer(false)),
        r.RegisterAction("speaker", _ => NextSpeaker()),
        r.RegisterAction("target", _ => NextTarget()),
        r.RegisterAction("mode", a => _mode = Math.Clamp(int.TryParse(a.Argument, CultureInfo.InvariantCulture, out int m) ? m : 0, 0, 2)),
        r.RegisterAction("radiant", _ => TriggerRadiant()));

    void Type(UiActionContext ui)
    {
        if (ui.Kind == UiEventKind.Submit) Send();
        else _text = ui.Text;
    }

    UiNode Build(UiFrameContext frame, Styles styles, Actions actions)
    {
        var root = new UiNode("ss-chat-root") { Placement = UiPlacement.Fill, Pickable = false };
        if (_open) root.Children.Add(Chat(frame, styles, actions));
        if (_offer is { } offer) root.Children.Add(Popup(offer, styles, actions));

        return root;
    }

    /// <summary>
    /// The window: the header ("Talking to:" the target, the close button) over the body. With the barter table open it rises to stay above
    /// the squad bar.
    /// </summary>
    UiNode Chat(UiFrameContext frame, Styles styles, Actions actions)
    {
        float table = _barter ? TableHeight + Gap : 0;
        float screen = frame.Viewport.Height, height = .365f * screen + table;
        float top = Math.Max(.02f * screen, Math.Min(.215f * screen, screen - SquadBar - height));
        float width = frame.Viewport.Width;
        float left = Math.Clamp(.1875f * width + _chatOffset.X, 0, .375f * width);
        float y = Math.Clamp(top + _chatOffset.Y, 0, Math.Max(0, screen - height));
        _chatOffset = new(left - .1875f * width, y - top);
        var window = new UiNode("ss-chat")
        {
            Placement = new(UiLength.Percent(62.5f), height, Left: left, Top: y),
        };

        var header = new UiNode("ss-head") { Placement = new(UiLength.Fill, Head), Style = styles.Header };
        header.Children.Add(new UiNode("ss-caption", UiNodeKind.Label)
        {
            Placement = new(new UiLength(-56, 1), Head - 10, Left: 12, Top: 5), Text = $"{context.Tr("Talking to:")} {TargetName}",
            Style = styles.Caption, Pickable = true, Pointer = UiPointerEvents.Drag, Action = _dragChat,
        });
        header.Children.Add(new UiNode("ss-shut", UiNodeKind.Button)
        {
            Placement = new(31, 32, Left: new UiLength(-40, 1), Top: 4), Style = styles.Shut, Action = actions.Close,
        });
        window.Children.Add(header);
        window.Children.Add(Body(frame, styles, actions, table));
        return window;
    }

    /// <summary>The window's body: the thread's title, the lines, the speaker row, the text box, the buttons and the barter table.</summary>
    UiNode Body(UiFrameContext frame, Styles styles, Actions actions, float table)
    {
        var window = new UiNode("ss-body")
        {
            Placement = new(UiLength.Fill, new UiLength(-Head, 1), Top: Head), Style = styles.Window, Flow = UiFlow.Column, Padding = Pad, Gap = Gap,
        };
        window.Children.Add(new UiNode("ss-header", UiNodeKind.Label)
        {
            Placement = new(UiLength.Fill, Line), Text = _header, Style = styles.Text, TextColour = Gold,
        });

        float below = Line + 3 * Row + 4 * Gap + table;
        window.Children.Add(Lines(frame, styles, new UiLength(-below, 1)));
        window.Children.Add(TalkRow(styles, actions));
        window.Children.Add(new UiNode("ss-box", UiNodeKind.TextBox)
        {
            Placement = new(UiLength.Fill, Row), Text = _text, Action = actions.Type, MaxLength = 400, Focus = !_refocus, Style = styles.Box,
        });
        _refocus = false;
        window.Children.Add(ButtonRow(styles, actions));
        if (_barter) window.Children.Add(Table(styles, actions));

        return window;
    }

    /// <summary>The conversation's lines, word-wrapped to the window, in a scroll view inside the field's border that follows the newest.</summary>
    UiNode Lines(UiFrameContext frame, Styles styles, UiLength height)
    {
        float width = frame.Viewport.Width * .625f - 2 * (Pad + Inset + Bar) - 16;
        var field = new UiNode("ss-field") { Placement = new(UiLength.Fill, height), Style = styles.Field, Padding = Inset };
        var view = new UiNode(History, UiNodeKind.ScrollView) { Flow = UiFlow.Column };
        field.Children.Add(view);
        int n = 0;
        foreach (string line in _log.TakeLast(ShownLines))
        {
            foreach (string row in Wrap(frame, line, width))
            {
                view.Children.Add(new UiNode($"ss-h{n++}", UiNodeKind.Label)
                {
                    Placement = new(new UiLength(-Bar, 1), Line - 2), Text = row, Style = styles.Line,
                });
            }
        }

        if (_log.Count != _shown)
        {
            _shown = _log.Count;
            _ui?.ScrollTo(History, 1e6f);
        }

        return field;
    }

    /// <summary><paramref name="text"/> broken at spaces into rows no wider than <paramref name="width"/> (one row where nothing measures).</summary>
    List<string> Wrap(UiFrameContext frame, string text, float width)
    {
        var key = (text, (int)width);
        if (_wrapped.TryGetValue(key, out var rows)) return rows;

        rows = [];
        string row = "";
        foreach (string word in text.Split(' '))
        {
            string longer = row.Length == 0 ? word : row + " " + word;
            if (row.Length > 0 && frame.Measure(longer).X > width)
            {
                rows.Add(row);
                longer = word;
            }

            row = longer;
        }

        rows.Add(row);
        if (_wrapped.Count > 500) _wrapped.Clear();

        _wrapped[key] = rows;
        return rows;
    }

    /// <summary>The speaker button, Barter and Trade, "Message for" the target, and the target button.</summary>
    UiNode TalkRow(Styles styles, Actions actions)
    {
        var row = RowNode("ss-talk");
        row.Children.Add(Button("ss-speaker", SpeakerName, actions.Speaker, "", styles.Button, Share(17),
            tooltip: context.Tr("Who speaks: the next of your characters")));
        row.Children.Add(Button("ss-barter", context.Tr("Barter"), actions.Barter, "", _barter ? styles.Chosen : styles.Button, Share(12),
            enabled: !_anyone));
        row.Children.Add(Button("ss-trade", context.Tr("Trade"), actions.Trade, "", styles.Button, Share(12), enabled: !_anyone));
        row.Children.Add(new UiNode("ss-for", UiNodeKind.Label)
        {
            Placement = new(Share(42), Row), Text = $"{context.Tr("Message for")} {TargetName}", Style = styles.Text,
        });
        row.Children.Add(Button("ss-target", TargetName, actions.Target, "", styles.Button, Share(17),
            tooltip: context.Tr("Who you talk to: the next character near the speaker, or Anyone")));
        return row;
    }

    /// <summary>Talk, Yell and Whisper (the chosen one in gold), Send, Cancel and Trigger Radiant.</summary>
    UiNode ButtonRow(Styles styles, Actions actions)
    {
        var row = RowNode("ss-buttons");
        string[] names = ["Talk", "Yell", "Whisper"];
        for (int i = 0; i < names.Length; i++)
        {
            string index = i.ToString(CultureInfo.InvariantCulture);
            row.Children.Add(Button($"ss-mode{i}", context.Tr(names[i]), actions.Mode, index, i == _mode ? styles.Chosen : styles.Button, Share(14)));
        }

        row.Children.Add(Button("ss-send", context.Tr("Send"), actions.Send, "", styles.Button, Share(18)));
        row.Children.Add(Button("ss-cancel", context.Tr("Cancel"), actions.Close, "", styles.Button, Share(18)));
        row.Children.Add(Button("ss-radiant", context.Tr("Trigger Radiant"), actions.Radiant, "", styles.Button, Share(22)));
        return row;
    }

    static float TableHeight => (Goods + 2) * (Line + Gap) + Row;

    UiNode Table(Styles styles, Actions actions)
    {
        var facts = SentientSystem.Facts;
        var table = new UiNode("ss-table") { Placement = new(UiLength.Fill, TableHeight), Flow = UiFlow.Column, Gap = Gap };
        var columns = new UiNode("ss-cols") { Placement = new(UiLength.Fill, Goods * (Line + Gap)), Flow = UiFlow.Row, Gap = 6 };
        columns.Children.Add(GoodsColumn("ss-npc", facts.Of(_npc)?.Goods ?? [], actions.Give, styles));
        columns.Children.Add(GoodsColumn("ss-mine", facts.Of(_player)?.Inventory ?? [], actions.Take, styles));
        table.Children.Add(columns);

        string get = string.Join(", ", _deal.Where(d => d.Give).Select(d => $"{d.Count} {d.Name}"));
        string give = string.Join(", ", _deal.Where(d => !d.Give).Select(d => $"{d.Count} {d.Name}"));
        string deal = $"{context.Tr("You get")}: {get} {_giveCats} c.  {context.Tr("You give")}: {give} {_takeCats} c.";
        table.Children.Add(Text("ss-deal", deal, styles));

        var cats = RowNode("ss-cats");
        cats.Children.Add(Box("ss-givecats", _giveCats.ToString(CultureInfo.InvariantCulture), actions.GiveCats, styles.Box, 160));
        cats.Children.Add(Box("ss-takecats", _takeCats.ToString(CultureInfo.InvariantCulture), actions.TakeCats, styles.Box, 160));
        cats.Children.Add(Button("ss-clear", context.Tr("Clear"), actions.Clear, "", styles.Button, 120));
        table.Children.Add(cats);
        return table;
    }

    /// <summary>One side's goods (a trader's whole shop stock), in a scroll view.</summary>
    UiNode GoodsColumn(string id, IReadOnlyList<CarriedItem> items, string action, Styles styles)
    {
        var column = new UiNode(id, UiNodeKind.ScrollView)
        {
            Placement = new(new UiLength(-3, .5f), UiLength.Fill), Style = styles.Field, Flow = UiFlow.Column, Gap = 1,
        };
        foreach (var (item, i) in items.Select((x, i) => (x, i)))
        {
            string text = $"{item.Name} x{item.Count} ({item.Price} c.)";
            column.Children.Add(Button($"{id}{i}", text, action, item.Name, styles.Button, new UiLength(-Bar, 1)));
        }

        return column;
    }

    UiNode Popup(OfferView offer, Styles styles, Actions actions)
    {
        int lines = 2 + offer.PlayerBox.Count + offer.NpcBox.Count;
        float height = 2 * Pad + lines * (Line + Gap) + Row;
        var popup = new UiNode("ss-offer")
        {
            Placement = new(480, height, Left: new UiLength(-240, .5f), Top: new UiLength(-height / 2, .5f)),
            Style = styles.Window, Flow = UiFlow.Column, Padding = Pad, Gap = Gap, Layer = UiOverlayLayer.Popup,
        };
        popup.Children.Add(new UiNode("ss-offer-npc", UiNodeKind.Label)
        {
            Placement = new(UiLength.Fill, Line), Text = offer.Npc, Style = styles.Text, TextColour = Gold,
        });
        popup.Children.Add(Text("ss-offer-text", offer.Text, styles));
        foreach (var (b, i) in offer.PlayerBox.Select((b, i) => (b, i)))
            popup.Children.Add(Text($"ss-offer-p{i}", $"{context.Tr("You give")}: {b}", styles));
        foreach (var (b, i) in offer.NpcBox.Select((b, i) => (b, i)))
            popup.Children.Add(Text($"ss-offer-n{i}", $"{context.Tr("You get")}: {b}", styles));

        var row = RowNode("ss-offer-buttons");
        row.Children.Add(Button("ss-accept", context.Tr("Accept"), actions.Accept, "", styles.Button, new UiLength(-Gap / 2, .5f)));
        row.Children.Add(Button("ss-decline", context.Tr("Decline"), actions.Decline, "", styles.Button, new UiLength(-Gap / 2, .5f)));
        popup.Children.Add(row);
        return popup;
    }

    /// <summary><paramref name="percent"/> of a row less a gap, so a row's shares add up to 100 at any width.</summary>
    static UiLength Share(float percent) => new(-Gap, percent / 100);

    static UiNode RowNode(string id) => new(id) { Placement = new(UiLength.Fill, Row), Flow = UiFlow.Row, Gap = Gap };

    static UiNode Text(string id, string text, Styles styles) =>
        new(id, UiNodeKind.Label) { Placement = new(UiLength.Fill, Line), Text = text, Style = styles.Text };

    static UiNode Box(string id, string text, string action, string style, float width) =>
        new(id, UiNodeKind.TextBox) { Placement = new(width, Row), Text = text, Action = action, MaxLength = 12, Style = style };

    static UiNode Button(string id, string text, string action, string argument, string style, UiLength width, bool enabled = true,
        string tooltip = "") => new(id, UiNodeKind.Button)
    {
        Placement = new(width, Row), Text = text, Action = action, Argument = argument, Style = style, Enabled = enabled, Tooltip = tooltip,
        Opacity = enabled ? 1 : .45f,
    };
}
