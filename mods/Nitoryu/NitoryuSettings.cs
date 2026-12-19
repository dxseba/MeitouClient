using Meitou.Modding;

namespace Meitou.Nitoryu;

/// <summary>
/// The player's settings on the Settings screen's Mods page: the port's own switches, then the rows of the original's Mod Config Menu pages
/// (<c>Nitoryu</c> and <c>Nitoryu: extra</c>, its <c>mcm.*</c> texts; one sub-group per header), each the <c>Nitoryu.ini</c> key it names
/// (<see cref="IniAttribute"/>). Each starts at the value the data and the ini give and, once the player changes it, wins over them as an
/// uncommented ini key would (<see cref="SettingsBridge"/>). The sliders' ranges are the port's where the original gives none.
/// </summary>
public sealed class NitoryuSettings
{
    [Setting("Dual wielding", Hint = "Fighters carrying an allowed pair draw both and fight with one in each hand.")]
    public bool Enabled { get; set; } = true;

    [Setting("Second blade parries", Hint = "From Bushi the second blade parries hits the main one missed ([Guard] guard).")]
    [Ini("guard.guard")]
    public bool Guard { get; set; } = true;

    [Setting("Flow", Hint = "From Kenshi, three attacks in 5 s give 4 s of faster, harder cuts ([Flow] flow).")]
    [Ini("flow.flow")]
    public bool Flow { get; set; } = true;

    [Setting("Own animations", Hint = "The pair's own strikes, blocks, draws, specials and stances play the original's animations.")]
    public bool Animations { get; set; } = true;

    [Setting("Only Nitoryu strikes",
        Hint = "A fighter with two blades attacks only with Nitoryu's own strikes. Off = the game's swings and other mods' moves are mixed in,"
            + " mirrored onto the left arm", SubGroup = "Main")]
    [Ini("main.only_my_strikes")]
    public bool OnlyMyStrikes { get; set; } = true;

    [Setting("Stance 1",
        Hint = "The left arm thrown back, its blade trailing low; the whole body leans deep. Tick several: each fighter gets one of them, always"
            + " the same one. None ticked = Stance 4", SubGroup = "Animations: run")]
    [Ini("animations.run_stances", Bit = 1)]
    public bool AnimationsRunStances1 { get; set; } = false;

    [Setting("Stance 2",
        Hint = "The right blade dragging behind, the left at the shoulder; the whole body leans deep. Tick several: each fighter gets one of"
            + " them, always the same one. None ticked = Stance 4", SubGroup = "Animations: run")]
    [Ini("animations.run_stances", Bit = 2)]
    public bool AnimationsRunStances2 { get; set; } = false;

    [Setting("Stance 3",
        Hint = "The right blade reversed along the back, the left out to the right; the whole body leans deep. Tick several: each fighter gets"
            + " one of them, always the same one. None ticked = Stance 4", SubGroup = "Animations: run")]
    [Ini("animations.run_stances", Bit = 3)]
    public bool AnimationsRunStances3 { get; set; } = true;

    [Setting("Stance 4",
        Hint = "The old run: both blades trail over the game legs. None ticked = this one. Over another mod's run every stance gives way to it",
        SubGroup = "Animations: run")]
    [Ini("animations.run_stances", Bit = 4)]
    public bool AnimationsRunStances4 { get; set; } = false;

    [Setting("Dual Wielding XP multiplier",
        Hint = "Multiplies all Dual Wielding XP, hits taken included. 1 = the normal pace (half of what a weapon skill gets for the same blow,"
            + " block or parry), 2 = twice as fast, 0 = no XP", SubGroup = "Balance (a modpack may set these in FCS)", Min = 0, Max = 10,
        Step = 0.01)]
    [Ini("tuning.xp_rate")]
    public float TuningXpRate { get; set; } = 1;

    [Setting("Heavy armour: Ambidexterity cut",
        Hint = "Each worn heavy piece lowers effective Ambidexterity by this share (0.07 = 7 percent); the pieces add up",
        SubGroup = "Balance (a modpack may set these in FCS)", Min = 0, Max = 1, Step = 0.01)]
    [Ini("tuning.armour_heavy_cut")]
    public float TuningArmourHeavyCut { get; set; } = 0.07f;

    [Setting("Medium armour: Ambidexterity cut",
        Hint = "Each worn medium piece lowers effective Ambidexterity by this share. Light armour and clothing cut nothing",
        SubGroup = "Balance (a modpack may set these in FCS)", Min = 0, Max = 1, Step = 0.01)]
    [Ini("tuning.armour_medium_cut")]
    public float TuningArmourMediumCut { get; set; } = 0.04f;

    [Setting("Armour: lowest factor", Hint = "However much armour is worn, effective Ambidexterity keeps at least this share",
        SubGroup = "Balance (a modpack may set these in FCS)", Min = 0, Max = 1, Step = 0.01)]
    [Ini("tuning.armour_floor")]
    public float TuningArmourFloor { get; set; } = 0.3f;

    [Setting("Starting Ambidexterity", Hint = "A character seen for the first time starts at this share of its best weapon skill",
        SubGroup = "Balance (a modpack may set these in FCS)", Min = 0, Max = 1, Step = 0.01)]
    [Ini("tuning.ambidexterity_seed")]
    public float TuningAmbidexteritySeed { get; set; } = 0.25f;

    [Setting("Pair weight", Hint = "A pair weighs this times the two weapons together in the weight and speed formula",
        SubGroup = "Balance (a modpack may set these in FCS)", Min = 0, Max = 4, Step = 0.01)]
    [Ini("tuning.pair_weight")]
    public float TuningPairWeight { get; set; } = 1.25f;

    [Setting("Clumsiness at the start",
        Hint = "Melee Attack and Defence points a fighter loses with two blades at Dual Wielding 0; they come back as it grows",
        SubGroup = "Balance (a modpack may set these in FCS)", Min = 0, Max = 30, Step = 0.1)]
    [Ini("tuning.clumsiness")]
    public float TuningClumsiness { get; set; } = 10;

    [Setting("Base strikes from Ronin on",
        Hint = "How often the rank 1 strikes come up from Ronin on, against the others: 1 = as often, 0.5 = half as often, 0 = never",
        SubGroup = "Balance (a modpack may set these in FCS)", Min = 0, Max = 4, Step = 0.01)]
    [Ini("tuning.base_strike_weight_high")]
    public float TuningBaseStrikeWeightHigh { get; set; } = 0.5f;

    [Setting("Angled block",
        Hint = "A blow from the left or the right is met with both blades together, leaning to that side. Off = the game's mirrored block",
        SubGroup = "Animations: blocks and hits")]
    [Ini("animations.angled_block")]
    public bool AnimationsAngledBlock { get; set; } = true;

    [Setting("Angled block: swap sides", Hint = "Turn it on if the angled block leans away from the blow instead of into it",
        SubGroup = "Animations: blocks and hits")]
    [Ini("animations.angled_block_swap")]
    public bool AnimationsAngledBlockSwap { get; set; } = false;

    [Setting("Overhead block", Hint = "A blow from above is met with the right blade flat over the head", SubGroup = "Animations: blocks and hits")]
    [Ini("animations.main_block")]
    public bool AnimationsMainBlock { get; set; } = true;

    [Setting("Scissor block", Hint = "A blow from the front is met with both blades crossed in an X", SubGroup = "Animations: blocks and hits")]
    [Ini("animations.scissor_block")]
    public bool AnimationsScissorBlock { get; set; } = true;

    [Setting("One-blade block",
        Hint = "A blow from the front is sometimes met with one blade: the right one up across the front, the left one back at the hip",
        SubGroup = "Animations: blocks and hits")]
    [Ini("animations.main_block_single")]
    public bool AnimationsMainBlockSingle { get; set; } = true;

    [Setting("Second-blade parry",
        Hint = "The left blade goes up across the front and the turn of the body throws the blow off. Off = the left blade is lifted over the"
            + " head (the high block below)", SubGroup = "Animations: blocks and hits")]
    [Ini("animations.offhand_block")]
    public bool AnimationsOffhandBlock { get; set; } = true;

    [Setting("High block", Hint = "The left blade lifted over the head: the parry used when the second-blade parry is off",
        SubGroup = "Animations: blocks and hits")]
    [Ini("animations.high_block")]
    public bool AnimationsHighBlock { get; set; } = true;

    [Setting("Back guard", Hint = "Ronin and up: a blow from behind is caught without turning round, the blade laid across the back",
        SubGroup = "Animations: blocks and hits")]
    [Ini("animations.back_guard")]
    public bool AnimationsBackGuard { get; set; } = true;

    [Setting("Held back guard",
        Hint = "Ronin and up: a block from behind lasts as long as the game keeps it, the main blade laid across the back the whole time",
        SubGroup = "Animations: blocks and hits")]
    [Ini("animations.back_guard_hold")]
    public bool AnimationsBackGuardHold { get; set; } = true;

    [Setting("Two-blade block: front angle",
        Hint = "Degrees. The two-blade blocks play only while the attacker stands within this angle of where the fighter looks. Further to the"
            + " side and from behind, the game's one-blade block. 180 = always", SubGroup = "Animations: blocks and hits", Min = 0, Max = 180,
        Step = 1)]
    [Ini("animations.dual_block_cone")]
    public float AnimationsDualBlockCone { get; set; } = 30;

    [Setting("Hit taken", Hint = "A blow that lands while the fighter was not blocking rocks it back once; both blades stay in the hands",
        SubGroup = "Animations: blocks and hits")]
    [Ini("animations.hit_taken")]
    public bool AnimationsHitTaken { get; set; } = true;

    [Setting("Game reactions first",
        Hint = "Staggered, knocked down, knocked out, getting up: the game's own animation shows. Off = the dual pose stays on",
        SubGroup = "Animations: blocks and hits")]
    [Ini("animations.yield_to_reactions")]
    public bool AnimationsYieldToReactions { get; set; } = true;

    [Setting("Keep the chest lean",
        Hint = "Draws, sheathes, blocks and walking stances keep their own chest lean over any hips, another mod's jog or step back too. Off ="
            + " the chest tilts with the hips", SubGroup = "Animations: blocks and hits")]
    [Ini("animations.lean_carry")]
    public bool AnimationsLeanCarry { get; set; } = true;

    [Setting("Dual draw",
        Hint = "The hands go up to the hilts behind the head, pull both blades and swing them out wide into the guard; the second one from the"
            + " hip if it is worn there", SubGroup = "Animations: draw, sheathe, stances")]
    [Ini("animations.dual_draw")]
    public bool AnimationsDualDraw { get; set; } = true;

    [Setting("Blades stay sheathed until gripped",
        Hint = "In the dual draw both blades hang on the back until the hands take the hilts. Off = they are in the hands from the first frame",
        SubGroup = "Animations: draw, sheathe, stances")]
    [Ini("animations.dual_draw_hold")]
    public bool AnimationsDualDrawHold { get; set; } = true;

    [Setting("Dual sheathe", Hint = "A flick, the right blade home first, then the left. Only the look takes a moment: the game sheathes at once",
        SubGroup = "Animations: draw, sheathe, stances")]
    [Ini("animations.dual_sheathe")]
    public bool AnimationsDualSheathe { get; set; } = true;

    [Setting("Blood flick", Hint = "A fighter who sheathes right after a won fight first flicks both blades down and out, pauses, then sheathes",
        SubGroup = "Animations: draw, sheathe, stances")]
    [Ini("animations.dual_chiburi")]
    public bool AnimationsDualChiburi { get; set; } = true;

    [Setting("No flourish before a job",
        Hint = "The flick and the sheathe are skipped when the fighter goes straight on to first aid, a splint, looting or lifting someone",
        SubGroup = "Animations: draw, sheathe, stances")]
    [Ini("animations.sheathe_yields_to_jobs")]
    public bool AnimationsSheatheYieldsToJobs { get; set; } = true;

    [Setting("A stance per rank", Hint = "In a fight, when the fighter is not attacking, blocking or running, it holds the stance of its rank",
        SubGroup = "Animations: draw, sheathe, stances")]
    [Ini("animations.idle_stances")]
    public bool AnimationsIdleStances { get; set; } = true;

    [Setting("Running with the blades", Hint = "Both blades trail behind, the body leans into the run",
        SubGroup = "Animations: draw, sheathe, stances")]
    [Ini("animations.run_hold")]
    public bool AnimationsRunHold { get; set; } = true;

    [Setting("Run over another mod's run",
        Hint = "Over another mod's run animation that mine cannot keep in step with, the torso takes this share of my run pose. 0 = none, 1 = all",
        SubGroup = "Animations: draw, sheathe, stances", Min = 0, Max = 1, Step = 0.01)]
    [Ini("animations.run_hold_free_weight")]
    public float AnimationsRunHoldFreeWeight { get; set; } = 0.5f;

    [Setting("Jogging with the blades",
        Hint = "The fighter's run stance, calmer, while it jogs (slower than a run). Over another mod's jog the blades still trail, the legs stay"
            + " that mod's", SubGroup = "Animations: draw, sheathe, stances")]
    [Ini("animations.jog_hold")]
    public bool AnimationsJogHold { get; set; } = true;

    [Setting("Limp arm swings", Hint = "Left-hand fighting: the crippled right arm swings as the body moves. Off = it hangs still",
        SubGroup = "Animations: draw, sheathe, stances")]
    [Ini("animations.limp_arm_swing")]
    public bool AnimationsLimpArmSwing { get; set; } = true;

    [Setting("Off-hand chest cut", Hint = "A cut across the chest with the left blade",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.off_hand_cut")]
    public bool AnimationsOffHandCut { get; set; } = true;

    [Setting("Main-hand chest cut", Hint = "A cut across the chest with the right blade",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.main_hand_cut")]
    public bool AnimationsMainHandCut { get; set; } = true;

    [Setting("Off-hand belly cut", Hint = "A low cut across the belly with the left blade",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.off_belly_cut")]
    public bool AnimationsOffBellyCut { get; set; } = true;

    [Setting("Main-hand chop", Hint = "The right blade comes down from over the head onto the head and collarbone",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.main_chop")]
    public bool AnimationsMainChop { get; set; } = true;

    [Setting("Off-hand shoulder cut", Hint = "The left blade falls from over the left shoulder through the neck",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.off_shoulder_cut")]
    public bool AnimationsOffShoulderCut { get; set; } = true;

    [Setting("Main-hand level cut", Hint = "The right blade loops up behind the shoulder and cuts across the chest without stopping",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.main_level_cut")]
    public bool AnimationsMainLevelCut { get; set; } = true;

    [Setting("Off-hand high cut", Hint = "The left blade loops down past the hip and rises into the neck without stopping",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.off_high_cut")]
    public bool AnimationsOffHighCut { get; set; } = true;

    [Setting("Main-hand backhand", Hint = "The right blade from over the left shoulder, level at the head",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.main_short_cut")]
    public bool AnimationsMainShortCut { get; set; } = true;

    [Setting("Big chop", Hint = "A strike from range: three steps in, the right blade comes down the diagonal from the neck to the hip",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.big_chop")]
    public bool AnimationsBigChop { get; set; } = true;

    [Setting("Step cut", Hint = "Deshi, Bushi: one stamping step in, the right blade from over the left shoulder down across, then overbalanced",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.step_cut")]
    public bool AnimationsStepCut { get; set; } = true;

    [Setting("Big chop 2",
        Hint = "Deshi, Bushi: a clumsy run-in, both blades up on the run, the left falls from over the head, the right rips up from low, a long"
            + " recovery", SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.big_chop_2")]
    public bool AnimationsBigChop2 { get; set; } = true;

    [Setting("Leg cut", Hint = "The left blade goes for the legs", SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.off_leg_cut")]
    public bool AnimationsOffLegCut { get; set; } = true;

    [Setting("Off-hand backhand", Hint = "A backhand cut with the left blade", SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.off_backhand")]
    public bool AnimationsOffBackhand { get; set; } = true;

    [Setting("One-two", Hint = "The right blade, then the left, one after the other", SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.one_two")]
    public bool AnimationsOneTwo { get; set; } = true;

    [Setting("Two step",
        Hint = "Ronin: a twin strike from range, the one-two walking in: the right blade down on the first step, the left across on the second",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.two_step")]
    public bool AnimationsTwoStep { get; set; } = true;

    [Setting("Rengeki", Hint = "Ronin: two level cuts on a gliding approach, the right through the neck, the left through the belly",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.our_rengeki")]
    public bool AnimationsOurRengeki { get; set; } = true;

    [Setting("Advancing three", Hint = "Kenshi and up: three steps in and three cuts, quick, quick, then a wide swing round over the head",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.advancing_three")]
    public bool AnimationsAdvancingThree { get; set; } = true;

    [Setting("Double chop", Hint = "Both blades chop down together", SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.double_chop")]
    public bool AnimationsDoubleChop { get; set; } = true;

    [Setting("Dual cut", Hint = "Both blades cut in one swing", SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.dual_cut")]
    public bool AnimationsDualCut { get; set; } = true;

    [Setting("Twin body cut",
        Hint = "Bushi: one step in, both blades come in level from both sides, the left through the belly, the right through the chest",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.twin_body_cut")]
    public bool AnimationsTwinBodyCut { get; set; } = true;

    [Setting("Twin sweep", Hint = "A twin strike: both blades sweep across together", SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.twin_sweep")]
    public bool AnimationsTwinSweep { get; set; } = true;

    [Setting("Twin shear", Hint = "Ronin: a twin strike, the blades cross going opposite ways, neck and thigh",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.twin_shear")]
    public bool AnimationsTwinShear { get; set; } = true;

    [Setting("Figure eight", Hint = "Ronin: a twin strike, each blade wheels round into its own diagonal without a stop",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.figure_eight")]
    public bool AnimationsFigureEight { get; set; } = true;

    [Setting("Head wrap", Hint = "Kenshi: a twin strike, the right blade swings round behind the head and it ends in a long lunge",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.head_wrap")]
    public bool AnimationsHeadWrap { get; set; } = true;

    [Setting("Three cuts", Hint = "Kenshi: a twin strike, three small quick cuts walking in",
        SubGroup = "Animations: strikes (off = the move is not used)")]
    [Ini("animations.three_cuts")]
    public bool AnimationsThreeCuts { get; set; } = true;

    [Setting("X cut", Hint = "The right blade down, then the left: an X, with the whole body",
        SubGroup = "Animations: the specials (off = the game's animation)")]
    [Ini("animations.x_cut")]
    public bool AnimationsXCut { get; set; } = true;

    [Setting("Dash slash", Hint = "A sprint from a distance, the blades cross in an X and split out on the hit",
        SubGroup = "Animations: the specials (off = the game's animation)")]
    [Ini("animations.dash_slash")]
    public bool AnimationsDashSlash { get; set; } = true;

    [Setting("Spin", Hint = "A rush, a sweep with both blades, a side step, a turn rising into an X over the head and a cross-split",
        SubGroup = "Animations: the specials (off = the game's animation)")]
    [Ini("animations.spin")]
    public bool AnimationsSpin { get; set; } = true;

    [Setting("Two-blades button",
        Hint = "The button on the back weapon slot of the inventory: turns fighting with two blades on and off for this character",
        SubGroup = "Inventory buttons")]
    [Ini("ui.toggle_button")]
    public bool UiToggleButton { get; set; } = true;

    [Setting("Any-weapon button",
        Hint = "A second button on a character who carries two blunt weapons or hackers: lets it fight with them as a pair. Saved with the"
            + " character", SubGroup = "Inventory buttons")]
    [Ini("ui.any_weapon_button")]
    public bool UiAnyWeaponButton { get; set; } = true;

    [Setting("Button hints", Hint = "The mouse over a button says what it does", SubGroup = "Inventory buttons")]
    [Ini("ui.button_tips")]
    public bool UiButtonTips { get; set; } = true;

    [Setting("Button size, px", Hint = "The side of the inventory buttons in pixels", SubGroup = "Inventory buttons", Min = 12, Max = 64)]
    [Ini("ui.button_size")]
    public int UiButtonSize { get; set; } = 22;

    [Setting("NPCs with two blades", Hint = "Which NPCs fight with two blades when they carry an allowed pair", SubGroup = "NPCs",
        Options = ["All", "Only those a mod names", "None"])]
    [Ini("npc.dual", Values = ["all", "authored", "off"])]
    public string NpcDual { get; set; } = "All";

    [Setting("Highest NPC rank", Hint = "The highest Dual Wielding rank an NPC fights at (0-5). NPCs a mod names are not capped", SubGroup = "NPCs",
        Min = 0, Max = 5)]
    [Ini("npc.max_tier")]
    public int NpcMaxTier { get; set; } = 3;

    [Setting("Attack speed cap", Hint = "A fighter with two blades cannot attack faster than this. The game's own cap is 1.2",
        SubGroup = "Speed caps", Min = 0.05, Max = 5, Step = 0.01)]
    [Ini("speed.dual_attack_cap")]
    public float SpeedDualAttackCap { get; set; } = 1.5f;

    [Setting("Block speed cap", Hint = "A fighter with two blades cannot block faster than this. The game's own cap is 4.0", SubGroup = "Speed caps",
        Min = 0.05, Max = 10, Step = 0.01)]
    [Ini("speed.dual_block_cap")]
    public float SpeedDualBlockCap { get; set; } = 4;

    [Setting("Show the second blade", Hint = "The second blade is drawn in the left hand",
        SubGroup = "Left arm (leave it alone unless a race looks wrong)")]
    [Ini("offhand.show_blade")]
    public bool ShowBlade { get; set; } = true;

    [Setting("Left arm mirrors the right", Hint = "The left arm takes the mirrored pose of the right one. Off = it hangs as the game leaves it",
        SubGroup = "Left arm (leave it alone unless a race looks wrong)")]
    [Ini("offhand.mirror_pose")]
    public bool OffhandMirrorPose { get; set; } = true;

    [Setting("Mirror off-hand strikes", Hint = "The body is mirrored during a strike of the left blade, so the left arm does the cutting",
        SubGroup = "Left arm (leave it alone unless a race looks wrong)")]
    [Ini("offhand.swap_strikes")]
    public bool OffhandSwapStrikes { get; set; } = true;

    [Setting("Square the chest", Hint = "How far the chest turns to face the enemy in a fight. 0 = the game's side-on chest, 1 = fully square",
        SubGroup = "Left arm (leave it alone unless a race looks wrong)", Min = 0, Max = 1, Step = 0.01)]
    [Ini("offhand.square_torso")]
    public float OffhandSquareTorso { get; set; } = 0.8f;

    [Setting("Keep the hands apart",
        Hint = "Each hand stays at least this share of the shoulder's offset on its own side, so the arms do not cross. 0 = off",
        SubGroup = "Left arm (leave it alone unless a race looks wrong)", Min = 0, Max = 1, Step = 0.01)]
    [Ini("offhand.uncross")]
    public float OffhandUncross { get; set; } = 0.7f;

    [Setting("Show marks for",
        Hint = "Small marks that show the rank skills at work: a wave = flow, a loop = a Mugen chain is waiting, pips over an enemy = pressure."
            + " What they mean is in the Dual Wielding description in the stats window", SubGroup = "Marks above the heads",
        Options = ["None", "Selected characters", "All my characters", "Every fighter"])]
    [Ini("marks.marks", Values = ["0", "1", "2", "3"])]
    public string MarksMarks { get; set; } = "Selected characters";

    [Setting("Where", Hint = "Where the marks are drawn", SubGroup = "Marks above the heads",
        Options = ["Above the heads", "On the squad portraits", "Both"])]
    [Ini("marks.place", Values = ["2", "1", "3"])]
    public string MarksPlace { get; set; } = "Above the heads";

    [Setting("Flow mark", Hint = "A wave for a fighter in flow, with a bar under it that runs out with the flow", SubGroup = "Marks above the heads")]
    [Ini("marks.flow")]
    public bool MarksFlow { get; set; } = true;

    [Setting("Mugen mark", Hint = "A loop for a fighter whose chained twin strike is waiting", SubGroup = "Marks above the heads")]
    [Ini("marks.mugen")]
    public bool MarksMugen { get; set; } = true;

    [Setting("Pressure mark", Hint = "One pip per pressure stack; the pips change colour at full pressure", SubGroup = "Marks above the heads")]
    [Ini("marks.pressure")]
    public bool MarksPressure { get; set; } = true;

    [Setting("Mark hints", Hint = "The mouse over a mark shows the skill's name and what it does", SubGroup = "Marks above the heads")]
    [Ini("marks.tips")]
    public bool MarksTips { get; set; } = false;

    [Setting("Mark size, px", Hint = "Above the heads: the side of a mark in pixels. On a portrait the marks follow the portrait's size",
        SubGroup = "Marks above the heads", Min = 8, Max = 64)]
    [Ini("marks.size")]
    public int MarksSize { get; set; } = 22;

    [Setting("On top of the name",
        Hint = "Above the heads: the marks sit right on top of the character's name when it is shown. Off = always at the height below",
        SubGroup = "Marks above the heads")]
    [Ini("marks.on_name")]
    public bool MarksOnName { get; set; } = true;

    [Setting("Height", Hint = "Above the heads: how far above the feet the marks sit, in game units, when the name is not shown",
        SubGroup = "Marks above the heads", Min = 0, Max = 100, Step = 1)]
    [Ini("marks.height")]
    public float MarksHeight { get; set; } = 24;

    [Setting("Dual Wielding line", Hint = "The Dual Wielding line in the character's stats window", SubGroup = "Stats window")]
    [Ini("stats.show")]
    public bool StatsShow { get; set; } = true;

    [Setting("Line position", Hint = "Where the Dual Wielding line sits in the stats window", SubGroup = "Stats window",
        Options = ["End of the Weapons group", "Combat group"])]
    [Ini("stats.group", Values = ["1", "2"])]
    public string StatsGroup { get; set; } = "End of the Weapons group";

    [Setting("Rank colours", Hint = "The rank is coloured like item grades", SubGroup = "Stats window")]
    [Ini("stats.rank_colours")]
    public bool StatsRankColours { get; set; } = true;

    [Setting("Rank in the window title", Hint = "The rank is also written in the title of the stats window", SubGroup = "Stats window")]
    [Ini("stats.rank_in_title")]
    public bool StatsRankInTitle { get; set; } = false;

    [Setting("Rank-up message", Hint = "A message when a character reaches a new rank", SubGroup = "Stats window")]
    [Ini("stats.rank_up_message")]
    public bool RankUpMessage { get; set; } = true;

    [Setting("Pair in Attack and Defense", Hint = "The character panel's Attack and Defense count the second blade while the pair is drawn",
        SubGroup = "Stats window")]
    [Ini("stats.panel_pair_bonus")]
    public bool StatsPanelPairBonus { get; set; } = true;
}

/// <summary>
/// The <c>Nitoryu.ini</c> key (<c>section.key</c>) a setting stands for: a choice's ini value of each option (in the options' order), or the
/// number of the one bit of a list value (<c>run_stances</c> 1 to 4) it ticks.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
sealed class IniAttribute(string key) : Attribute
{
    public string Key { get; } = key;

    public string[] Values { get; init; } = [];

    public int Bit { get; init; }
}
