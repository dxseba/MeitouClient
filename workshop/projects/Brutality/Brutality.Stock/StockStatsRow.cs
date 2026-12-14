using System.Globalization;
using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Ui;
using Meitou.Game.Host;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.Brutality;

/// <summary>Shows the lead's Brutality level in the stats window's Combat column, and its description when selected.</summary>
internal sealed class StockStatsRow
{
    const string Stat = "brutality";
    static StockStatsRow? installed;
    readonly FieldInfo player, selectedStat;
    readonly PropertyInfo session;
    readonly FieldInfo? resources;
    readonly PropertyInfo scale;
    readonly MethodInfo selected;

    StockStatsRow(Type window, Type ui)
    {
        player = AccessTools.GetDeclaredFields(window).Single(field => field.FieldType == ui);
        selectedStat = StockHostParts.Field(window, "SelectedStat");
        session = StockHostParts.Property(ui, "Session");
        scale = StockHostParts.Property(ui, "UiScale");
        resources = AccessTools.Field(ui, "UiResources");
        selected = AccessTools.Method(ui, "Selected", Type.EmptyTypes) ?? throw new MissingMethodException(ui.FullName, "Selected");
    }

    internal static void Install(ModContext context)
    {
        try
        {
            var ui = AccessTools.TypeByName("Meitou.Game.PlayerInterface") ?? throw new TypeLoadException("PlayerInterface");
            var window = AccessTools.TypeByName("Meitou.Game.Ui.StatsWindow") ?? throw new TypeLoadException("StatsWindow");
            var content = AccessTools.Method(window, "AddStatsContent", [typeof(List<UiControl>)])
                ?? throw new MissingMethodException(window.FullName, "AddStatsContent");
            var description = AccessTools.Method(window, "AddStatDescription", [typeof(List<UiControl>)])
                ?? throw new MissingMethodException(window.FullName, "AddStatDescription");
            installed = new(window, ui);
            context.Harmony.Patch(content, postfix: new HarmonyMethod(typeof(StockStatsRow), nameof(ContentPostfix)));
            context.Harmony.Patch(description, prefix: new HarmonyMethod(typeof(StockStatsRow), nameof(DescriptionPrefix)));
        }
        catch (Exception error)
        {
            installed = null;
            context.Log($"Brutality stats row unavailable: {error.GetBaseException().Message}");
        }
    }

    static void ContentPostfix(object __instance, List<UiControl> controls) => installed?.AddRow(__instance, controls);

    static bool DescriptionPrefix(object __instance, List<UiControl> controls) =>
        installed is not { } row || row.selectedStat.GetValue(__instance) as string != Stat || !row.AddDescription(__instance, controls);

    /// <summary>The row goes after Martial arts, before the Ranged heading; the rows below it move down one.</summary>
    void AddRow(object window, List<UiControl> controls)
    {
        if (controls.FirstOrDefault(c => c.Name == "Skills2Panel") is not { } panel) return;
        var ui = player.GetValue(window)!;
        float factor = Scale(ui), height = 20 * factor;
        var heading = controls.FirstOrDefault(c => c.Name == "Skills2Panel-heading-4");
        float y = heading?.Bounds.Y + 2 * factor ?? panel.Bounds.Y + 5 * height;
        for (int i = 0; i < controls.Count; i++)
        {
            var control = controls[i];
            if (control.Name.StartsWith("Skills2Panel-", StringComparison.Ordinal) && control.Bounds.Y >= y - 2 * factor)
                controls[i] = control with { Bounds = control.Bounds with { Y = control.Bounds.Y + height } };
        }

        var clip = panel.Bounds.Intersect(panel.Clip ?? panel.Bounds);
        var text = new Dictionary<string, string> { ["FontName"] = "Kenshi_StandardFont_Medium", ["TextAlign"] = "Left VCenter" };
        // The same ink as the stock skill rows (Martial arts is the row above).
        if (controls.FirstOrDefault(c => c.Name == "Skills2Panel-label-3")?.Properties.GetValueOrDefault("TextColour") is { } ink)
            text["TextColour"] = ink;
        string level = MathF.Floor(Progress(ui).Level).ToString("0", CultureInfo.InvariantCulture);
        var label = new UiRect(panel.Bounds.X, y, Math.Max(0, panel.Bounds.Width - 36 * factor), height);
        var value = new UiRect(panel.Bounds.X + panel.Bounds.Width - 32 * factor, y, 32 * factor, height);
        controls.Add(new("brutality-stat-label", "Button", label, "Brutality", "stat:" + Stat, "", true, text, Vector4.Zero, Pickable: true, Clip: clip));
        controls.Add(new("brutality-stat-value", "Button", value, level, "stat:" + Stat, "", true,
            new Dictionary<string, string>(text) { ["TextAlign"] = "Right VCenter" }, Vector4.Zero, Pickable: true, Clip: clip));
    }

    /// <summary>The help lines, the next-level bar and the cleave chance, in the stock description panels.</summary>
    bool AddDescription(object window, List<UiControl> controls)
    {
        if (controls.FirstOrDefault(c => c.Name == "Description1Panel") is not { } left
            || controls.FirstOrDefault(c => c.Name == "Description2Panel") is not { } right) return false;
        var ui = player.GetValue(window)!;
        float factor = Scale(ui), row = Math.Min(20 * factor, Math.Max(8, (left.Bounds.Height - 4 * factor) / 9));
        var progress = Progress(ui);
        var inks = Inks(ui);
        string ink = inks.Body;
        AddHelp(controls, left, factor, row, inks);

        // The stock bar (StatsWindow.AddNextLevelBar): track, fill and frame, "Next Level:" at the left and the percent at the right, in the
        // headings' ink.
        var bar = new UiRect(right.Bounds.X + 17 * factor, right.Bounds.Y + 8 * factor, Math.Max(0, right.Bounds.Width - 30 * factor), 12 * factor);
        var rightClip = right.Bounds.Intersect(right.Clip ?? right.Bounds);
        var none = new Dictionary<string, string>();
        controls.Add(new("brutality-progress-empty", "Widget", bar, "", "", "Kenshi_ProgressBarEmptySkin", true, none, Vector4.Zero, Pickable: false, Clip: rightClip));
        if (progress.Progress01 > 0)
            controls.Add(new("brutality-progress-fill", "Widget", bar with { Width = bar.Width * progress.Progress01 }, "", "",
                "Kenshi_ProgressBarFilledSkin", true, none, Vector4.Zero, Pickable: false, Clip: rightClip));
        controls.Add(new("brutality-progress-frame", "Widget", bar, "", "", "Kenshi_ProgressBarSkin", true, none, Vector4.Zero, Pickable: false, Clip: rightClip));
        var barText = new UiRect(bar.X + 10 * factor, bar.Y - 4 * factor, bar.Width - 20 * factor, row);
        bool mastered = progress.Level >= BrutalityProgress.MaximumLevel;
        Text(controls, "brutality-progress-caption", barText, mastered ? "Mastered" : "Next Level:", right.Bounds, factor, inks.Heading, wrap: false);
        if (!mastered)
            Text(controls, "brutality-progress-percent", barText, ((int)(progress.Progress01 * 100)).ToString(CultureInfo.InvariantCulture) + "%",
                right.Bounds, factor, inks.Heading, wrap: false, align: "Right Top");

        string chance = BrutalityPolicy.BisectionChance(progress.Level).ToString("P0", CultureInfo.InvariantCulture);
        string body = "Experience in brutal melee combat teaches precise finishing cuts.\n\nBody cleaves require a lethal, powerful slash to the "
            + "chest or stomach after armour. The weapon and attack direction must allow it.\n\nCurrent cleave chance on eligible hits: "
            + chance + ".\nAt level 100: 95%.";
        var area = new UiRect(bar.X, bar.Y + 28 * factor, bar.Width, Math.Max(0, right.Bounds.Height - 38 * factor));
        Text(controls, "brutality-description", area, body, right.Bounds, factor, ink);
        return true;
    }

    /// <summary>
    /// The inks of the stock skill descriptions (<c>StatsWindow.AddDescriptionPanels</c>): the title's and the headings' named colours, and the
    /// body's from the <c>Kenshi_GenericTextBoxSkin</c> template, so a UI mod's colours reach the Brutality description as they reach the others.
    /// </summary>
    (string Title, string Heading, string Body) Inks(object ui)
    {
        string body = resources?.GetValue(ui) is MyGuiResources skins ? MyGuiColours.TemplateInk(skins, "Kenshi_GenericTextBoxSkin") : "";
        if (string.IsNullOrEmpty(body)) body = "0.48 0.40 0.32";
        return (MyGuiColours.Named("Title", "492620"), MyGuiColours.Named("Main", "afa68b"), body);
    }

    static void AddHelp(List<UiControl> controls, UiControl left, float factor, float row, (string Title, string Heading, string Body) inks)
    {
        string[] lines =
        [
            "Brutality", "Combat effects", "20: Scalp wounds", "40: Major head wounds, decapitation", "60: Body cleaves",
            "Training", "Fight capable enemies in melee", "Stronger opponents improve experience", "Helpless targets grant no experience",
        ];
        for (int i = 0; i < lines.Length; i++)
        {
            var bounds = new UiRect(left.Bounds.X + 16 * factor, left.Bounds.Y + 4 * factor + row * i, left.Bounds.Width - 24 * factor, row);
            // The title, the two headings (as the stock "Stats Affected" and "Ways To Train"), the rest the body's ink.
            string ink = i == 0 ? inks.Title : i is 1 or 5 ? inks.Heading : inks.Body;
            Text(controls, $"brutality-help-{i}", bounds, lines[i], left.Bounds, factor, ink, i == 0 ? 18 : 14);
        }
    }

    static void Text(List<UiControl> controls, string name, UiRect bounds, string caption, UiRect clip, float factor, string ink, int pixels = 14,
        bool wrap = true, string align = "Left Top")
    {
        var properties = new Dictionary<string, string>
        {
            ["FontPixels"] = Math.Max(8, (int)MathF.Round(pixels * factor)).ToString(CultureInfo.InvariantCulture),
            ["TextColour"] = ink, ["TextAlign"] = align, ["WordWrap"] = wrap ? "true" : "false",
        };
        controls.Add(new(name, "TextBox", bounds, caption, "", "", true, properties, Vector4.Zero, Pickable: false, Clip: clip));
    }

    float Scale(object ui) => scale.GetValue(ui) is float factor && factor > 0 ? factor : 1;

    /// <summary>The first selected character's published progression, as the Brutality panel reads it.</summary>
    BrutalityProgress Progress(object ui)
    {
        float experience = 0;
        if (session.GetValue(ui) is WorldSession shown && selected.Invoke(ui, null) is IReadOnlyList<CharacterSnapshot> { Count: > 0 } chosen
            && StockProgression.For(shown.World) is { } progression)
            progression.TryExperience(chosen[0].Id, out experience);
        return new(experience);
    }
}
