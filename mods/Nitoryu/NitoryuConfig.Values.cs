namespace Meitou.Nitoryu;

/// <summary>The settings' values, grouped as the original's <c>FCS-settings.md</c> groups them.</summary>
sealed partial class NitoryuConfig
{
    void Fill()
    {
        FillMoves();
        FillPath();
        FillSpeed();
        FillGuard();
        FillFlow();
        FillPair();
        FillNpc();
        FillPressure();
        FillTwoBlades();
        FillTraining();
        FillCompat();
        FillUi();
        FillAnimations();
        FillOffHand();
    }

    void FillMoves()
    {
        OnlyMyStrikes = B("only my strikes");
        DoubleHitCooldownMs = I("double hit cooldown ms");
        NoRepeat = B("no repeat");
        EvenPicks = B("even picks");
        MainMoveShare = F("main move share");
        CrossRiposte = B("cross riposte");
        CrossRiposteChance = F("cross riposte chance");
        CrossRiposteWindowMs = I("cross riposte window ms");
        CrossArmMs = I("cross arm ms");
        BaseStrikeWeightHigh = F("base strike weight high");
        SpecialMinAmbidexterity = F("special min ambidexterity");
        OffHandCarry = B("off hand carry");
        OffHandCarryMs = I("off hand carry ms");
        FarPickGap = F("far pick gap");
        MirrorLongDash = B("mirror long dash");
        LongDashSharedCooldown = B("long dash shared cooldown");
        LongMoveMinDistance = F("long move min distance");
        TwoHandedRepickOver = F("two handed repick over");
        DashSlash = IniBool("moves.dash_slash");
        Spin = IniBool("moves.spin");
        DashCooldownMs = IniInt("moves.dash_cooldown_ms");
        BigChopCooldownMs = IniInt("moves.big_chop_cooldown_ms");
        SpinCooldownMs = IniInt("moves.spin_cooldown_ms");
        SpinMinSkill = IniFloat("moves.spin_min_skill");
        Mugen = B("mugen");
        MugenMinTier = I("mugen min tier");
        MugenCooldown = C("curve mugen cooldown ms");
        OffHandShare = C("curve off hand share");
        TwinShare = C("curve twin share");
        OffHandDamage = C("curve off hand damage");
        DexterityBonus = F("dexterity bonus");
    }

    public bool OnlyMyStrikes { get; private set; }
    public int DoubleHitCooldownMs { get; private set; }
    public bool NoRepeat { get; private set; }
    public bool EvenPicks { get; private set; }
    public float MainMoveShare { get; private set; }
    public bool CrossRiposte { get; private set; }
    public float CrossRiposteChance { get; private set; }
    public int CrossRiposteWindowMs { get; private set; }
    public int CrossArmMs { get; private set; }
    public float BaseStrikeWeightHigh { get; private set; }
    public float SpecialMinAmbidexterity { get; private set; }
    public bool OffHandCarry { get; private set; }
    public int OffHandCarryMs { get; private set; }
    public float FarPickGap { get; private set; }
    public bool MirrorLongDash { get; private set; }
    public bool LongDashSharedCooldown { get; private set; }
    public float LongMoveMinDistance { get; private set; }
    public float TwoHandedRepickOver { get; private set; }
    public bool DashSlash { get; private set; }
    public bool Spin { get; private set; }
    public int DashCooldownMs { get; private set; }
    public int BigChopCooldownMs { get; private set; }
    public int SpinCooldownMs { get; private set; }
    public float SpinMinSkill { get; private set; }
    public bool Mugen { get; private set; }
    public int MugenMinTier { get; private set; }
    public Curve MugenCooldown { get; private set; } = null!;
    public Curve OffHandShare { get; private set; } = null!;
    public Curve TwinShare { get; private set; } = null!;
    public Curve OffHandDamage { get; private set; } = null!;
    public float DexterityBonus { get; private set; }

    void FillPath()
    {
        WeightAmbidexterity = F("dp weight ambidexterity");
        WeightSkill = F("dp weight skill");
        WeightDexterity = F("dp weight dexterity");
        WeightAttack = F("dp weight attack");
        WeightDefence = F("dp weight defence");
        TierPath = L("tier dp");
        TierAmbidexterity = L("tier min ambidexterity");
        AmbidexteritySeed = F("ambidexterity seed");
        XpShare = F("ambidexterity xp share");
        PairWeightMult = F("pair weight mult");
        ArmourHeavyCut = F("armour heavy cut");
        ArmourMediumCut = F("armour medium cut");
        ArmourFloor = F("armour floor");
        OverloadFloor = F("overload floor");
        ClumsinessBase = F("clumsiness base");
        ClumsinessSlope = F("clumsiness slope");
        DividedGuard = L("divided guard");
        OffWeaponBonusShare = F("off weapon bonus share");
    }

    public float WeightAmbidexterity { get; private set; }
    public float WeightSkill { get; private set; }
    public float WeightDexterity { get; private set; }
    public float WeightAttack { get; private set; }
    public float WeightDefence { get; private set; }
    public float[] TierPath { get; private set; } = [];
    public float[] TierAmbidexterity { get; private set; } = [];
    public float AmbidexteritySeed { get; private set; }
    public float XpShare { get; private set; }
    public float PairWeightMult { get; private set; }
    public float ArmourHeavyCut { get; private set; }
    public float ArmourMediumCut { get; private set; }
    public float ArmourFloor { get; private set; }
    public float OverloadFloor { get; private set; }
    public float ClumsinessBase { get; private set; }
    public float ClumsinessSlope { get; private set; }
    public float[] DividedGuard { get; private set; } = [];
    public float OffWeaponBonusShare { get; private set; }

    void FillSpeed()
    {
        SpeedAtZero = F("speed at dp 0");
        SpeedFullPath = F("speed full dp");
        SpeedBonus = F("speed bonus");
        SpeedBonusFrom = F("speed bonus from");
        AttackSpeedCap = F("attack speed cap");
        BlockSpeedCap = F("block speed cap");
    }

    public float SpeedAtZero { get; private set; }
    public float SpeedFullPath { get; private set; }
    public float SpeedBonus { get; private set; }
    public float SpeedBonusFrom { get; private set; }
    public float AttackSpeedCap { get; private set; }
    public float BlockSpeedCap { get; private set; }

    void FillGuard()
    {
        Guard = B("guard");
        GuardMinTier = I("guard min tier");
        GuardCooldownMs = I("guard cooldown ms");
        GuardArcDegrees = F("guard arc deg");
        GuardShareCombo = F("guard share combo");
        GuardShareMain = F("guard share main");
        GuardMainMinTier = I("guard main min tier");
        BackGuardMinTier = I("back guard min tier");
        BackGuardShare = F("back guard share");
        OffHandGuard = C("curve off hand guard");
        Counter = B("counter");
        CounterMinTier = I("counter min tier");
        CounterWindowMs = I("counter window ms");
        CounterChance = C("curve counter chance");
        CounterChanceFixed = F("counter chance fixed");
        ParryPose = IniFloat("guard.parry_pose");
        ParryMs = IniInt("guard.parry_ms");
    }

    public bool Guard { get; private set; }
    public int GuardMinTier { get; private set; }
    public int GuardCooldownMs { get; private set; }
    public float GuardArcDegrees { get; private set; }
    public float GuardShareCombo { get; private set; }
    public float GuardShareMain { get; private set; }
    public int GuardMainMinTier { get; private set; }
    public int BackGuardMinTier { get; private set; }
    public float BackGuardShare { get; private set; }
    public Curve OffHandGuard { get; private set; } = null!;
    public bool Counter { get; private set; }
    public int CounterMinTier { get; private set; }
    public int CounterWindowMs { get; private set; }
    public Curve CounterChance { get; private set; } = null!;

    /// <summary>0-1: one riposte chance at every Path instead of <see cref="CounterChance"/>; below 0 the curve.</summary>
    public float CounterChanceFixed { get; private set; }
    public float ParryPose { get; private set; }
    public int ParryMs { get; private set; }

    /// <summary>The riposte chance at <paramref name="path"/>: the fixed one when set, else the curve.</summary>
    public float CounterChanceAt(float path) => CounterChanceFixed >= 0 ? CounterChanceFixed : CounterChance.At(path);

    void FillFlow()
    {
        Flow = B("flow");
        FlowMinTier = I("flow min tier");
        FlowAttacks = I("flow attacks");
        FlowWindowMs = I("flow window ms");
        FlowDurationMs = I("flow duration ms");
        FlowCooldownMs = I("flow cooldown ms");
        FlowDexterityBonus = F("flow dexterity bonus");
        FlowSpeed = F("flow speed");
        FlowCapBonus = F("flow attack cap bonus");
    }

    public bool Flow { get; private set; }
    public int FlowMinTier { get; private set; }
    public int FlowAttacks { get; private set; }
    public int FlowWindowMs { get; private set; }
    public int FlowDurationMs { get; private set; }
    public int FlowCooldownMs { get; private set; }
    public float FlowDexterityBonus { get; private set; }
    public float FlowSpeed { get; private set; }
    public float FlowCapBonus { get; private set; }

    void FillPair()
    {
        PairBonuses = B("pair bonuses");
        PairShortRatio = F("pair short ratio");
        PairEqualRatio = F("pair equal ratio");
        PairLongShortParry = F("pair long short parry");
        PairEqualTwinShare = F("pair equal twin share");
        PairMixedDefenceShare = F("pair mixed defence share");
        Categories = [.. L("weapon categories").Select(v => (int)v)];
    }

    public bool PairBonuses { get; private set; }
    public float PairShortRatio { get; private set; }
    public float PairEqualRatio { get; private set; }
    public float PairLongShortParry { get; private set; }
    public float PairEqualTwinShare { get; private set; }
    public float PairMixedDefenceShare { get; private set; }
    public int[] Categories { get; private set; } = [];

    void FillNpc()
    {
        NpcDual = S("npc dual").ToLowerInvariant();
        NpcMaxTier = I("npc max tier");
        NpcMinDexterity = F("npc min dexterity");
        NpcMinSkill = F("npc min skill");
        NpcStrengthShare = F("npc strength share");
    }

    public string NpcDual { get; private set; } = "all";
    public int NpcMaxTier { get; private set; }
    public float NpcMinDexterity { get; private set; }
    public float NpcMinSkill { get; private set; }
    public float NpcStrengthShare { get; private set; }
}
