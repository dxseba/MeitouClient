using System.Numerics;
using HarmonyLib;
using Meitou.Modding;
using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace Meitou.Mercenarie;

/// <summary>
/// The board's itinerary panel (README "Contract board"): the title and distance, the original's world map (<c>GuildEscortMap.png</c>) with the
/// issuing town's green marker, the destination's red one, their name tags and the route between them as yellow dots, and the two hints.
/// The port draws the straight route (the original follows its road grid).
/// </summary>
sealed partial class GuildWindow
{
    const float MapX = 8, MapY = 42, MapW = 672, MapH = 666;

    // The native overview paints its own marker list, outside the classic MapImage controls.
    internal static void InstallNativeRoutes(ModContext mod)
    {
        var type = typeof(UiWorldMapView).Assembly.GetType("Meitou.Game.Ui.WorldMap");
        if (type is not null && AccessTools.Method(type, "BuildNativeFrame") is { } frame
            && frame.GetParameters().Length == 4 && type.GetNestedType("NativeMapLabel", System.Reflection.BindingFlags.NonPublic) is { } label
            && label.GetConstructor([typeof(string), typeof(float), typeof(float), typeof(Vector4)]) is { } ctor)
        {
            s_label = ctor;
            mod.Harmony.Patch(frame, postfix: new HarmonyMethod(typeof(GuildWindow), nameof(FrameRoutes)));
            return;
        }
        if (type is null || AccessTools.Method(type, "BuildNativeMarkers") is not { } target
            || target.ReturnType != typeof(List<UiControl>))
        {
            mod.Log("Native map marker API unavailable");
            return;
        }

        mod.Harmony.Patch(target, postfix: new HarmonyMethod(typeof(GuildWindow), nameof(NativeRoutes)));
    }

    static System.Reflection.ConstructorInfo? s_label;

    static void FrameRoutes(UiRect imageBounds, object labels)
    {
        if (labels is System.Collections.IList buffer && s_label is { } ctor)
            RouteLabels(imageBounds, (p, caption, colour) => buffer.Add(ctor.Invoke([caption, p.X, p.Y - 6, colour])));
    }

#pragma warning disable IDE1006 // Harmony injects the return value by this parameter name.
    static void NativeRoutes(List<UiControl> __result)
#pragma warning restore IDE1006
    {
        if (__result.Count == 0) return;
        var props = new Dictionary<string, string>();
        RouteLabels(__result[0].Bounds, (p, caption, colour) =>
            __result.Add(new($"merc-map-{__result.Count}", "TextBox", new(p.X - 80, p.Y - 6, 160, 14),
                caption, "", "", true, props, Vector4.Zero, TextColour: colour, Pickable: false)));
    }

    static void RouteLabels(UiRect image, Action<Vector2, string, Vector4> mark)
    {
        if (GuildSystem.Current is not { Active.Count: > 0 } guild) return;
        var origin = new Vector2(image.X, image.Y);
        var size = new Vector2(image.Width, image.Height);
        var labels = new List<Vector2>();
        var marked = new HashSet<int>();
        foreach (var c in guild.Active)
        {
            if (c.From < 0 || c.To < 0) continue;
            var a = origin + Point(c.From) * size;
            var b = origin + (c.WantedPosition is { } at ? UiWorldMapView.WorldToMap(at) : Point(c.To)) * size;
            if (c.Stage != 3)
            {
                int count = Math.Clamp((int)(Vector2.Distance(a, b) / 8), 2, 160);
                for (int i = 1; i < count; i++) mark(Vector2.Lerp(a, b, i / (float)count), ".", Gold);
            }
            if (marked.Add(c.From)) Label(a, c.FromName, new Vector4(.45f, 1, .5f, 1));
            if (c.Stage != 3 && (c.WantedPosition.HasValue || marked.Add(c.To)))
                Label(b, c.WantedPosition.HasValue ? (GuildSystem.Running?.Name(ContractKind.Bounty) ?? "Bounty hunt") : c.ToName, Gold);
        }

        void Label(Vector2 position, string name, Vector4 colour)
        {
            mark(position, "+", colour);
            var label = position + new Vector2(0, -16);
            while (labels.Any(p => Math.Abs(p.X - label.X) < 90 && Math.Abs(p.Y - label.Y) < 13)) label.Y -= 14;
            labels.Add(label);
            mark(label, name, colour);
        }
    }

    UiNode? ActiveRoutes(UiScreenContext screen, Styles styles)
    {
        if (screen.Map is not { } view || GuildSystem.Current is not { Active.Count: > 0 } guild) return null;
        var root = new UiNode("merc-routes", UiNodeKind.Panel) { Pickable = false };
        var size = new Vector2(view.Image.Width, view.Image.Height);
        float scale = Math.Clamp(view.UiScale, 0.6f, 2f);
        int index = 0;
        foreach (var contract in guild.Active)
        {
            if (contract.From < 0 || contract.To < 0) continue;
            var route = new UiNode($"merc-route-{index++}", UiNodeKind.Panel) { Pickable = false, Placement = UiPlacement.Fill };
            var from = Point(contract.From) * size;
            if (contract.Kind == ContractKind.Bounty && contract.Stage == 3)
            {
                Endpoint(route, "report", from, contract.FromName, Gold);
                root.Children.Add(route);
                continue;
            }
            var to = (contract.WantedPosition is { } at ? UiWorldMapView.WorldToMap(at) : Point(contract.To)) * size;
            Route(route, from, to, size, new Design(scale), styles);
            Endpoint(route, "origin", from, contract.FromName, new Vector4(.45f, 1, .5f, 1));
            Endpoint(route, "goal", to, contract.WantedPosition.HasValue ? context.Tr("Bounty hunt") : contract.ToName, Gold);
            root.Children.Add(route);
        }
        return root;

        void Endpoint(UiNode route, string id, Vector2 at, string label, Vector4 colour)
        {
            route.Children.Add(new UiNode($"merc-{id}-{index}", UiNodeKind.Label)
            {
                Placement = new(180 * scale, 26 * scale, Left: at.X - 90 * scale, Top: at.Y - 13 * scale),
                Text = "◆ " + label, Style = styles.Centre, TextScale = scale, TextColour = colour, Pickable = false,
            });
        }
    }

    UiNode MapPanel(UiNode window, Contract? offer, Design d, Styles st, Actions act)
    {
        var panel = Panel("merc-map", d, 460, 106, 688, 740, "Board77Panel", st);
        Outline(panel, "merc-map", d, 688, 740, 1, st.Rule);
        panel.Children.Add(Text("merc-map-t", _texts["board.design.route", "ITINERARY"], d, 12, 0, 432, 40, 17, Cream, st.Left));
        if (offer is not null)
        {
            string km = offer.RoundTrip ? $"{offer.Km:0} km x 2" : $"{offer.Km:0} km";
            panel.Children.Add(Text("merc-map-km", km, d, 472, 0, 196, 40, 20, Cream, st.Right));
        }

        if (_art is not null) panel.Children.Add(Map(window, offer, d, st, act));

        panel.Children.Add(Text("merc-map-h1", _texts["board.design.map_controls", "Wheel: zoom · Drag: pan"], d, 10, 710, 288, 28, 16, Dim, st.Left));
        string hint = context.Tr("Direct route (estimate)");
        panel.Children.Add(Text("merc-map-h2", hint, d, 292, 710, 388, 28, 16, Dim, st.Right));
        return panel;
    }

    UiNode Map(UiNode window, Contract? offer, Design d, Styles st, Actions act)
    {
        var (from, to) = offer is null ? (new Vector2(.5f), new Vector2(.5f)) : (Point(offer.From), Point(offer.To));
        var screen = new UiRect(Left(window) + d.Px(460 + MapX), Top(window) + d.Px(106 + MapY), d.Px(MapW), d.Px(MapH));
        if (offer is null) _map.Reset();

        var (min, max) = _map.View(screen, from, to);
        var map = new UiNode("merc-map-img", UiNodeKind.Image)
        {
            Placement = d.At(MapX, MapY, MapW, MapH), Image = _art!.Path("GuildEscortMap.png"), ImageCrop = UiImageCrop.Uv(min.X, min.Y, max.X, max.Y),
            Pickable = true, Pointer = UiPointerEvents.Drag | UiPointerEvents.Wheel, Action = act.Map,
        };
        if (offer is null) return map;

        var size = new Vector2(screen.Width, screen.Height);
        Vector2 Local(Vector2 p) => (p - min) / (max - min) * size;
        Route(map, Local(from), Local(to), size, d, st);
        Marker(map, "merc-from", "GuildEscortCityGreen.png", offer.FromName, Local(from), size, d, st);
        Marker(map, "merc-to", "GuildEscortCityRed.png", offer.ToName, Local(to), size, d, st);
        return map;
    }

    /// <summary>A site's point on the map (0..1): the game map's projection of its ground position.</summary>
    static Vector2 Point(int site) => (GuildSystem.RemoteSite(site) ?? GuildSystem.Running?.SiteXz(site)) is { } at
        ? UiWorldMapView.WorldToMap(at) : new Vector2(.5f);

    /// <summary>Yellow 7-unit dots about every 14 units from one town to the other, those on the map shown.</summary>
    static void Route(UiNode map, Vector2 a, Vector2 b, Vector2 size, Design d, Styles st)
    {
        float dot = Math.Max(2, d.Px(7)), length = Vector2.Distance(a, b);
        int count = (int)Math.Clamp(length / Math.Max(1, d.Px(14)), 2, 160);
        for (int k = 1; k < count; k++)
        {
            var p = Vector2.Lerp(a, b, k / (float)count) - new Vector2(dot / 2);
            if (p.X < 0 || p.Y < 0 || p.X + dot > size.X || p.Y + dot > size.Y) continue;

            map.Children.Add(new UiNode($"merc-dot{k}") { Placement = new(dot, dot, Left: p.X, Top: p.Y), Style = st.Dot, Pickable = false });
        }
    }

    /// <summary>A city marker (68 units) on the town and its name tag (140 by 28) under it, when the town is on the map.</summary>
    void Marker(UiNode map, string id, string picture, string name, Vector2 at, Vector2 size, Design d, Styles st)
    {
        float m = d.Px(68), tagW = d.Px(140), tagH = d.Px(28);
        if (at.X < 0 || at.Y < 0 || at.X > size.X || at.Y > size.Y) return;

        map.Children.Add(new UiNode(id, UiNodeKind.Image)
        {
            Placement = new(m, m, Left: Math.Clamp(at.X - m / 2, 0, size.X - m), Top: Math.Clamp(at.Y - m / 2, 0, size.Y - m)),
            Image = _art!.Path(picture),
        });

        var tag = new UiNode(id + "-tag")
        {
            Placement = new(tagW, tagH, Left: Math.Clamp(at.X - tagW / 2, 0, size.X - tagW), Top: Math.Clamp(at.Y + m / 2 - d.Px(6), 0, size.Y - tagH)),
            Pickable = false,
        };
        _art.Paint(tag, "Board77Card", tagW, tagH);
        tag.Children.Add(new UiNode(id + "-tag-t", UiNodeKind.Label)
        {
            Placement = UiPlacement.Fill, Text = name, Style = st.Centre, TextScale = d.Text(14), TextColour = Cream,
        });
        map.Children.Add(tag);
    }

    static float Left(UiNode node) => node.Placement.Left.Pixels;

    static float Top(UiNode node) => node.Placement.Top.Pixels;
}
