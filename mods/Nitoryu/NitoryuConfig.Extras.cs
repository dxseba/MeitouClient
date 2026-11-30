namespace Meitou.Nitoryu;

/// <summary>The settings of pressure, the rank skills, training, other plugins, the UI, the animations and the left arm.</summary>
sealed partial class NitoryuConfig
{
    void FillPressure()
    {
        Pressure = B("pressure");
        PressureMinTier = I("pressure min tier");
        PressureMaxStacks = I("pressure max stacks");
        PressureDecayMs = I("pressure decay ms");
        PressurePoints = C("curve pressure points");
        PressurePointsFixed = F("pressure points fixed");
        PressureShoutStacks = I("pressure shout stacks");
        PressureShout = IniBool("pressure.shout");
        Tempo = B("tempo");
        TempoCurve = C("curve tempo");
    }

    public bool Pressure { get; private set; }
    public int PressureMinTier { get; private set; }
    public int PressureMaxStacks { get; private set; }
    public int PressureDecayMs { get; private set; }
    public Curve PressurePoints { get; private set; } = null!;
    public float PressurePointsFixed { get; private set; }
    public int PressureShoutStacks { get; private set; }

    /// <summary><c>[Pressure] shout</c>: the pressured enemy's speech line (stage builds only, <see cref="Stage"/>).</summary>
    public bool PressureShout { get; private set; }
    public bool Tempo { get; private set; }
    public Curve TempoCurve { get; private set; } = null!;

    /// <summary>The attack levels one pressure stack counts at <paramref name="path"/>: the fixed value when set, else the curve.</summary>
    public float PressurePointsAt(float path) => PressurePointsFixed >= 0 ? PressurePointsFixed : PressurePoints.At(path);

    void FillTwoBlades()
    {
        Scissor = B("scissor");
        ScissorChance = C("curve scissor chance");
        ScissorWindowMs = I("scissor window ms");
        Split = B("split");
        SplitMinTier = I("split min tier");
        SplitChance = C("curve split chance");
        SplitArcDegrees = F("split arc deg");
        SplitReach = F("split reach");
        SplitAttackerMs = I("split attacker ms");
        MugenChain = C("curve mugen chain");
        MugenChainWindowMs = I("mugen chain window ms");
        LeftHand = B("left hand");
        LeftHandMinAmbidexterity = F("left hand min ambidexterity");
        LeftHandDamageAtMin = F("left hand damage at min");
        LeftHandSpeedAtMin = F("left hand speed at min");
        LeftHandBlockPenaltyAtMin = F("left hand block penalty at min");
    }

    public bool Scissor { get; private set; }
    public Curve ScissorChance { get; private set; } = null!;
    public int ScissorWindowMs { get; private set; }
    public bool Split { get; private set; }
    public int SplitMinTier { get; private set; }
    public Curve SplitChance { get; private set; } = null!;
    public float SplitArcDegrees { get; private set; }
    public float SplitReach { get; private set; }
    public int SplitAttackerMs { get; private set; }
    public Curve MugenChain { get; private set; } = null!;
    public int MugenChainWindowMs { get; private set; }
    public bool LeftHand { get; private set; }
    public float LeftHandMinAmbidexterity { get; private set; }
    public float LeftHandDamageAtMin { get; private set; }
    public float LeftHandSpeedAtMin { get; private set; }
    public float LeftHandBlockPenaltyAtMin { get; private set; }

    void FillTraining()
    {
        PairDummy = B("pair dummy training");
        XpParry = F("dual wielding xp parry");
        XpPull = B("dual wielding xp pull");
        XpTwin = F("dual wielding xp twin");
        XpRiposte = F("dual wielding xp riposte");
        XpOutnumbered = F("dual wielding xp outnumbered");
        XpOutnumberedMs = I("dual wielding xp outnumbered ms");
        XpHitTaken = F("dual wielding xp hit taken");
    }

    public bool PairDummy { get; private set; }
    public float XpParry { get; private set; }
    public bool XpPull { get; private set; }
    public float XpTwin { get; private set; }
    public float XpRiposte { get; private set; }
    public float XpOutnumbered { get; private set; }
    public int XpOutnumberedMs { get; private set; }
    public float XpHitTaken { get; private set; }

    void FillCompat()
    {
        ForeignControl = S("foreign control").ToLowerInvariant();
        ForeignPlugins = [.. S("foreign control plugins").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
        ForeignHoldMs = I("foreign control hold ms");
        ForeignRunMs = I("foreign control run ms");
        AddonsOn = B("addons");
    }

    /// <summary><c>off</c>, <c>auto</c> (only with one of <see cref="ForeignPlugins"/> loaded) or <c>on</c>.</summary>
    public string ForeignControl { get; private set; } = "auto";
    public string[] ForeignPlugins { get; private set; } = [];
    public int ForeignHoldMs { get; private set; }
    public int ForeignRunMs { get; private set; }
    public bool AddonsOn { get; private set; }

    void FillUi()
    {
        Language = IniRaw("general.language").Trim().ToLowerInvariant();
        Stage = IniRaw("general.env").Trim().Equals("stage", StringComparison.OrdinalIgnoreCase);
        ToggleButton = IniBool("ui.toggle_button");
        AnyWeaponButton = IniBool("ui.any_weapon_button");
        ButtonSize = IniInt("ui.button_size");
        ButtonTips = IniBool("ui.button_tips");
        Hotkey = IniRaw("ui.hotkey").Trim();
        StatsShow = IniBool("stats.show");
        RankColours = IniBool("stats.rank_colours");
        RankUpMessage = IniBool("stats.rank_up_message");
        RankInTitle = IniBool("stats.rank_in_title");
        PanelPairBonus = IniBool("stats.panel_pair_bonus");
        StatsLineGroup = I("stats line group");
        FillMarks();
    }

    public string Language { get; private set; } = "auto";

    /// <summary><c>[General] env=stage</c> (a test build): the speech lines show; <c>prod</c> (shipped) none.</summary>
    public bool Stage { get; private set; }
    public bool ToggleButton { get; private set; }
    public bool AnyWeaponButton { get; private set; }
    public int ButtonSize { get; private set; }
    public bool ButtonTips { get; private set; }
    public string Hotkey { get; private set; } = "";
    public bool StatsShow { get; private set; }
    public bool RankColours { get; private set; }
    public bool RankUpMessage { get; private set; }
    public bool RankInTitle { get; private set; }
    public bool PanelPairBonus { get; private set; }
    public int StatsLineGroup { get; private set; }

    void FillMarks()
    {
        Marks = I("marks");
        MarksPlace = I("marks place");
        MarksFlow = B("marks flow");
        MarksMugen = B("marks mugen");
        MarksPressure = B("marks pressure");
        MarksSize = I("marks size");
        MarksHeight = F("marks height");
        MarksOnName = B("marks on name");
        MarksTips = B("marks tips");
    }

    public int Marks { get; private set; }

    /// <summary>1 = on the squad portraits, 2 = above the heads, 3 = both.</summary>
    public int MarksPlace { get; private set; }
    public bool MarksFlow { get; private set; }
    public bool MarksMugen { get; private set; }
    public bool MarksPressure { get; private set; }
    public int MarksSize { get; private set; }
    public float MarksHeight { get; private set; }
    public bool MarksOnName { get; private set; }
    public bool MarksTips { get; private set; }

    void FillAnimations()
    {
        foreach (string clip in SettingsTable.ClipSwitches)
        {
            Clips[clip] = !IniHas("animations." + clip) || IniBool("animations." + clip);
        }

        AngledBlockSwap = IniBool("animations.angled_block_swap");
        DualDrawHold = IniBool("animations.dual_draw_hold");
        SheatheYieldsToJobs = IniBool("animations.sheathe_yields_to_jobs");
        DualSheatheMainBlade = IniBool("animations.dual_sheathe_main_blade");
        BackGuardHold = IniBool("animations.back_guard_hold");
        RunHold = IniBool("animations.run_hold");
        JogHold = IniBool("animations.jog_hold");
        IdleStances = IniBool("animations.idle_stances");
        LimpArmSwing = IniBool("animations.limp_arm_swing");
        RunHoldFreeWeight = F("run hold free weight");
        DualBlockCone = F("dual block cone");
        YieldToReactions = B("yield to reactions");
        LeanCarry = B("lean carry");
        RunStances = ReadRunStances();
    }

    /// <summary>
    /// <c>run stances</c> (1 to 4, each fighter one of them); when the ini does not set it but sets the older <c>run_style</c>, that one
    /// (0 = 4, 1 to 3 = that one, 4 = 1 and 3). An empty list or a 0 is stance 4.
    /// </summary>
    int[] ReadRunStances()
    {
        if (!IniHas("animations.run_stances") && IniHas("animations.run_style"))
        {
            return I("run style") switch { 0 => [4], 4 => [1, 3], var one => [one] };
        }

        int[] stances = [.. L("run stances").Select(v => (int)v is 0 ? 4 : (int)v).Distinct()];
        return stances.Length > 0 ? stances : [4];
    }

    /// <summary>The <c>[Animations]</c> switch of each of the original's own tracks (<see cref="SettingsTable.ClipSwitches"/>).</summary>
    public Dictionary<string, bool> Clips { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether the original's track named by its ini switch is on (a name with no switch is on).</summary>
    public bool ClipOn(string clip) => Clips.GetValueOrDefault(clip, true);

    public bool AngledBlockSwap { get; private set; }
    public bool DualDrawHold { get; private set; }
    public bool SheatheYieldsToJobs { get; private set; }

    /// <summary>The main blade shows in the hand while the sheathe clip plays.</summary>
    public bool DualSheatheMainBlade { get; private set; }
    public bool BackGuardHold { get; private set; }
    public bool RunHold { get; private set; }
    public bool JogHold { get; private set; }
    public bool IdleStances { get; private set; }
    public bool LimpArmSwing { get; private set; }
    public float RunHoldFreeWeight { get; private set; }
    public float DualBlockCone { get; private set; }
    public bool YieldToReactions { get; private set; }
    public bool LeanCarry { get; private set; }
    public int[] RunStances { get; private set; } = [];

    void FillOffHand()
    {
        ShowBlade = IniBool("offhand.show_blade");
        MirrorPose = IniBool("offhand.mirror_pose");
        SquareTorso = IniFloat("offhand.square_torso");
        Uncross = IniFloat("offhand.uncross");
        SwapStrikes = IniBool("offhand.swap_strikes");
        BlendMs = IniInt("offhand.blend_ms");
    }

    public bool ShowBlade { get; private set; }
    public bool MirrorPose { get; private set; }
    public float SquareTorso { get; private set; }
    public float Uncross { get; private set; }
    public bool SwapStrikes { get; private set; }
    public int BlendMs { get; private set; }
}
