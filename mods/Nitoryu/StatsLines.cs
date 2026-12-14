using System.Globalization;

namespace Meitou.Nitoryu;

/// <summary>What the stats window shows of a character (written by the serial update, read on the host's thread).</summary>
/// <param name="Effective">Dual Wielding as it counts in a fight (armour and overload).</param>
/// <param name="Overload">The overload factor and <paramref name="OverShare"/> the share carried over capacity.</param>
/// <param name="CapNeeds">The Dual Wielding the next rank needs when it holds the rank back (0: it does not).</param>
/// <param name="PairKind">The carried pair: 1 long + short, 2 equal blades, 0 neither; <paramref name="Mixed"/> two weapon types.</param>
/// <param name="Carries">The character carries an allowed pair.</param>
/// <param name="AttackShift">What the port's stat modifier adds to Attack and Defense (<c>[Stats] panel_pair_bonus</c>).</param>
sealed record PaneInfo(float Effective, float Armour, float Overload, float OverShare, float Path, int Tier, float CapNeeds, float Speed,
    int PairKind, bool Mixed, bool Carries, float AttackShift, float DefenceShift);

/// <summary>One row of the left description panel: a label, a value at the right (empty for none) and whether it is the large title.</summary>
readonly record struct PaneRow(string Label, string Value = "", bool Title = false);

/// <summary>One paragraph of the right description panel: its colour tag (each wrapped line starts with it) and its text; "" is a blank.</summary>
readonly record struct PanePara(string Colour, string Text);

/// <summary>
/// The Dual Wielding line's description panels as the original builds them (its <c>CharacterStatsWindow::update</c> hook), from its texts and
/// settings: the left panel's rows (what the skill affects and how it trains, in a fight now, overload, armour, the Path and rank, the dual
/// speed, the fight's Dexterity, the pair, the five ranks) and the right panel's paragraphs under the next-level bar (the description, the Path's
/// formula and note, the marks).
/// </summary>
sealed class StatsLines(NitoryuSession session)
{
    NitoryuText Text => session.Text;
    NitoryuConfig Config => session.Config;
    bool Coloured => Config.RankColours;

    #region Left panel

    /// <summary>The left panel's rows for <paramref name="i"/>, in the original's order.</summary>
    public List<PaneRow> Left(PaneInfo i)
    {
        string heading = UiColours.Heading;
        var rows = new List<PaneRow>
        {
            new(UiColours.Title + Text["stats.label", "Dual Wielding"], Title: true),
            new(heading + Text["stats.affects_title", "Stats Affected:"]),
            new(Text["stats.affects", "-Dual wielding, and fighting left-handed with a crippled right arm"]),
            new(heading + Text["stats.train_title", "Ways To Train:"]),
            new(Text["stats.train", "-Fighting with two weapons, or left-handed; a Pair Training Dummy"]),
            new(Text["stats.in_fight", "In a fight now:"], Whole(i.Effective).ToString(CultureInfo.InvariantCulture)),
        };
        AddFactors(rows, i);
        rows.Add(new(Text["stats.proficiency", "Path:"], UiColours.Rank(i.Tier, Coloured) + PathText(i)));
        rows.Add(new(Text["stats.speed", "Dual speed bonus:"], "x" + N(i.Speed, "0.00")));
        if (Config.DexterityBonus > 0)
            rows.Add(new(Text["stats.dex_bonus", "Dexterity in a fight:"], "+" + N(MathF.Round(Config.DexterityBonus * 100), "0") + "%"));

        AddPair(rows, i);
        rows.Add(new(""));
        rows.Add(new(heading + Text["stats.ranks_title", "Ranks:"]));
        for (int r = 1; r <= 5; r++) rows.Add(new(RankRow(i, r)));
        return rows;
    }

    /// <summary>The overload and armour rows, each only while its factor is below 0.999.</summary>
    void AddFactors(List<PaneRow> rows, PaneInfo i)
    {
        if (i.Overload < 0.999f)
        {
            string share = N(MathF.Round(i.OverShare * 100), "0");
            rows.Add(new(Text["stats.overloaded", "-Overloaded"], share + "%: x" + N(i.Overload, "0.00")));
        }

        if (i.Armour < 0.999f) rows.Add(new(Text["stats.heavy_armour", "-Armour"], "x" + N(i.Armour, "0.00")));
    }

    /// <summary>
    /// The Path's value: the number below rank 1, else "Ronin (62)", or "62 (rank 3)" for a rank without a name; then what Dual Wielding the
    /// next rank needs when it holds the rank back.
    /// </summary>
    string PathText(PaneInfo i)
    {
        string path = Whole(i.Path).ToString(CultureInfo.InvariantCulture);
        string name = Ranks.Shown(Text, i.Tier);
        string text = i.Tier < 1 ? path
            : name.Length > 0 ? name + " (" + path + ")"
            : path + " (" + Text["stats.tier", "rank"] + " " + i.Tier.ToString(CultureInfo.InvariantCulture) + ")";
        if (i.CapNeeds <= 0) return text;

        string capped = Text.Format("stats.tier_capped", "{amb} Dual Wielding for {next}", ("amb", N(i.CapNeeds, "0")),
            ("next", Ranks.NameOrNumber(Text, i.Tier + 1)));
        return text + "; " + capped;
    }

    /// <summary>The pair's rows: long + short or equal blades, and two weapon types (its label only when it is the only pair row).</summary>
    void AddPair(List<PaneRow> rows, PaneInfo i)
    {
        if (!i.Carries) return;

        string label = Text["stats.pair", "Pair:"];
        bool kind = i.PairKind is 1 or 2;
        if (i.PairKind == 1)
        {
            string x = "x" + N(Config.PairLongShortParry, "0.00");
            rows.Add(new(label, Text.Format("stats.pair_long_short", "long + short, parry {x}", ("x", x))));
        }
        else if (i.PairKind == 2)
        {
            string x = "x" + N(Config.PairEqualTwinShare, "0.00");
            rows.Add(new(label, Text.Format("stats.pair_equal", "equal blades, twin strikes {x}", ("x", x))));
        }

        if (i.Mixed) rows.Add(new(kind ? "" : label, Text["stats.pair_mixed", "two types, full defence bonus"]));
    }

    /// <summary>A rank's row: its colour (greyed until reached), its name, what it needs when not reached, and what it opens.</summary>
    string RankRow(PaneInfo i, int rank)
    {
        string row = UiColours.Rank(rank <= i.Tier ? rank : 0, Coloured) + Ranks.NameOrNumber(Text, rank);
        if (rank > i.Tier) row += " (" + Needs(rank) + ")";

        return row + ": " + Text["stats.rank" + rank + "_opens", RankOpens[rank]];
    }

    static readonly string[] RankOpens =
    [
        "", "second-blade strikes", "second-blade parries", "twin strikes, ripostes, Cross, Dash, pressure", "flow, the spin, two enemies at once",
        "Mugen",
    ];

    /// <summary>What a rank needs: the Path, and Dual Wielding when the rank asks for it.</summary>
    string Needs(int rank)
    {
        string dp = N(rank <= Config.TierPath.Length ? Config.TierPath[rank - 1] : 0, "0");
        float amb = rank <= Config.TierAmbidexterity.Length ? Config.TierAmbidexterity[rank - 1] : 0;
        return amb > 0
            ? Text.Format("stats.rank_needs", "Path {dp}, Dual Wielding {amb}", ("dp", dp), ("amb", N(amb, "0")))
            : Text.Format("stats.rank_needs_dp", "Path {dp}", ("dp", dp));
    }

    #endregion

    #region Right panel

    /// <summary>The right panel's paragraphs under the next-level bar, in the original's order.</summary>
    public List<PanePara> Right()
    {
        string heading = UiColours.Heading;
        var paras = new List<PanePara>
        {
            new("", ""),
            new(heading, Text["stats.description_title", "Description:"]),
            new("", Text["stats.description", DescriptionEnglish]),
            new("", ""),
            new(heading, Text["stats.path_title", "The Path:"]),
        };
        foreach (string part in Formula().Split('|')) paras.Add(new("", part));

        paras.Add(new("", Text["stats.path_note", NoteEnglish]));
        AddMarks(paras);
        return paras;
    }

    const string DescriptionEnglish = "Skill at fighting with a weapon in each hand. It is trained only by fighting with two weapons or left-handed. "
        + "It learns faster while it is below your weapon skill, and slower once it is above it.";

    const string NoteEnglish = "They count as they are in a fight: wounds, armour and overload lower them, and the Path with them.";

    const string FormulaEnglish = "The Path is the sum of five parts, each counted up to 100:|-{skill}% the lower of your two weapon skills|"
        + "-{dex}% Dexterity|-{atk}% Melee Attack|-{def}% Melee Defence|-{dw}% Dual Wielding";

    /// <summary><c>stats.path_formula</c> with the Path's weights in percent (FCS <c>nitoryu dp weight ...</c>, rounded to 0.1).</summary>
    string Formula() => Text.Format("stats.path_formula", FormulaEnglish, ("skill", G(Config.WeightSkill * 100)),
        ("dex", G(Config.WeightDexterity * 100)), ("atk", G(Config.WeightAttack * 100)), ("def", G(Config.WeightDefence * 100)),
        ("dw", G(Config.WeightAmbidexterity * 100)));

    /// <summary>The marks' paragraphs, while marks show and at least one mark's skill is on: each mark's name in the <c>Good</c> colour.</summary>
    void AddMarks(List<PanePara> paras)
    {
        var c = Config;
        bool any = c.MarksPressure && c.Pressure || c.MarksFlow && c.Flow || c.MarksMugen && c.Mugen;
        if (c.Marks == 0 || !any) return;

        paras.Add(new("", ""));
        paras.Add(new(UiColours.Heading, Text["stats.marks_title", "Marks above the head:"]));
        AddMark(paras, Text.Format("stats.mark_pressure", PressureEnglish, ("max", N(c.PressureMaxStacks, "0"))));
        AddMark(paras, Text.Format("stats.mark_flow", FlowEnglish, ("attacks", N(c.FlowAttacks, "0")),
            ("window", G(c.FlowWindowMs / 1000f)), ("duration", G(c.FlowDurationMs / 1000f))));
        AddMark(paras, Text["stats.mark_mugen", "Loop: Mugen|A twin strike landed, so the next attack is a twin strike again."]);
    }

    const string PressureEnglish = "Diamonds over an enemy: pressure|Every hit of yours the enemy blocks adds one (up to {max}). The more there "
        + "are, the less the enemy attacks. A hit the enemy lands on you clears them.";

    const string FlowEnglish = "Wave: flow|After {attacks} enemy attacks within {window} s the fighter attacks faster and cuts harder for "
        + "{duration} s. The bar is the time left.";

    static void AddMark(List<PanePara> paras, string text)
    {
        string[] parts = text.Split('|');
        for (int p = 0; p < parts.Length; p++) paras.Add(new(p == 0 ? UiColours.Good : "", parts[p]));
    }

    #endregion

    /// <summary>The whole number the original prints: floor(v + 0.0001).</summary>
    public static int Whole(float v) => (int)MathF.Floor(v + 0.0001f);

    static string N(float v, string format) => v.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>A number as C's <c>%g</c> prints it, rounded to 0.1.</summary>
    static string G(float v) => Math.Round(v, 1).ToString("G", CultureInfo.InvariantCulture);
}
