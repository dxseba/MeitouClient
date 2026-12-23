using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace Meitou.Nitoryu;

/// <summary>
/// Port of Nitoryu: Dual Wielding (workshop 3812165089, GPL-3.0): a fighter carrying two blades draws both and fights with one in each hand, by
/// a Dual Wielding skill and a Path of five ranks. The original's data (its moves, settings, training dummies, NPC lists) loads as its own
/// <c>.mod</c>; its <c>Nitoryu.ini</c> and its animation files are read at runtime from the installed original (README "Facts").
/// </summary>
public sealed class NitoryuMod : IMod, IModDataPhase, INitoryuApi, IModDependents
{
    internal static readonly NitoryuSettings Settings = new();

    public void EditData(ModDataContext context) => NitoryuData.Edit(context);

    public void Initialize(ModContext context)
    {
        Diag.Context = context;
        string? ini = OriginalFiles.Find(context.Folder, "Nitoryu.ini", context.Log);
        var config = NitoryuConfig.Load(context.Data, ini, context.Log);
        var text = Texts(context, config);
        var bridge = AddSettings(context, config, text);
        OffHandLook.Grip = OffHandGrip.From(config);

        var skill = context.AddSkill(Skill(text, config));
        context.AddSkill(new ModSkill("nitoryu.path", "Nitoryu Path", skill.Column)
        {
            Start = 0,
            Description = "Current Path for the equipped weapon pair. Rank also depends on effective Dual Wielding.",
            Training = ["Equip two compatible weapons to see this character’s Path.",
                "60% effective Dual Wielding, plus 10% each of the lower weapon skill, Dexterity, melee attack and melee defence."]
        });
        CombatAccess.Bind(context.Log);
        var pairs = new Pairs(context.Data, context.Population.Combat, config);
        var session = new NitoryuSession(config, pairs, new NpcRules(context.Data, config), skill, context.RngPurpose,
            context.Population, context.Data, Settings, context.Log, context.Tr, text, bridge);
        NitoryuSystem.Network(context);
        AddSystems(context, session);
        AddHotkey(context, config);

        AttackChoice.Patch(context);
        CombatPatches.Patch(context);
        ArmsHook.Patch(context, config);
        OffHandLook.Patch(context);
        PanelBonus.Patch(context, config);
        Addons.Enabled = config.AddonsOn;
        AddInterface(context, session, skill);
        context.Log($"Nitoryu initialized ({(ini is null ? "no Nitoryu.ini: the data's settings" : "Nitoryu.ini read")})");
    }

    /// <summary>
    /// The mod's system at the end, and its blow filter after the combat systems (<see cref="NitoryuBlows"/>). The filter's factory runs right
    /// after the system's in each world (factories run in registration order) and takes that world's system.
    /// </summary>
    static void AddSystems(ModContext context, NitoryuSession session)
    {
        NitoryuSystem? built = null;
        context.AddSystem("nitoryu", _ => built = new NitoryuSystem(session), SystemAnchor.End);
        context.AddSystem("nitoryu-blows", _ =>
        {
            var system = built;
            built = null;
            return system is null ? null! : new NitoryuBlows(system);
        }, SystemAnchor.AfterPart(StandardParts.Combat));
    }

    /// <summary>The original's texts in the player's language, with <c>Nitoryu.ini</c>'s own <c>[Stats]</c> texts over them.</summary>
    static NitoryuText Texts(ModContext context, NitoryuConfig config)
    {
        string? english = OriginalFiles.Find(context.Folder, System.IO.Path.Combine("lang", "en.ini"), context.Log);
        var text = NitoryuText.Load(System.IO.Path.GetDirectoryName(english), config.Language, context.Language, context.Log);
        text.OverrideStats(config.IniSection("Stats"));
        return text;
    }

    /// <summary>The Mods page's settings, seeded from the data and the ini, their texts in the player's language; the player's values set.</summary>
    static SettingsBridge AddSettings(ModContext context, NitoryuConfig config, NitoryuText text)
    {
        var bridge = new SettingsBridge(Settings, config);
        bridge.Seed();
        context.AddTranslations(context.Language, SettingsBridge.Translations(text));
        bridge.Attach(context.AddSettings(Settings));
        return bridge;
    }

    /// <summary>The key action, bound by default to <c>[UI] hotkey</c> when it names a key (<see cref="Hotkey"/>; none as shipped).</summary>
    static void AddHotkey(ModContext context, NitoryuConfig config)
    {
        Game.Host.Input.Binding[] defaults = Hotkey.Parse(config.Hotkey) is { } key ? [key] : [];
        context.AddKeyAction("toggle", "Toggle dual stance", Toggle, defaults);
    }

    /// <summary>The stats window's line and panels, the marks, the inventory buttons.</summary>
    static void AddInterface(ModContext context, NitoryuSession session, ModSkill skill)
    {
        context.AddUi(new StatsPane(session, skill));
        var marks = new Marks(session, context.Folder);
        context.AddUi(marks);
        context.MeitouUi.AddPortraitOverlay(marks.NativePortrait);
        context.AddFrame(marks.Frame);
        context.AddFrame(StatsPanels.Frame);
        context.AddUi(new InventoryButtons(session, context.Folder));
    }

    static DualFighter? StateOf(World world, CharacterId id) =>
        NitoryuSystem.Of(world) is { } system && system.State.IsDual(id.Slot, id) ? system.State[id.Slot] : null;

    public bool IsDual(World world, CharacterId character) => StateOf(world, character) is not null;

    public int Rank(World world, CharacterId character) => StateOf(world, character)?.Tier ?? 0;

    public float Path(World world, CharacterId character) => StateOf(world, character)?.Path ?? 0;

    public float DualWielding(World world, CharacterId character) => StateOf(world, character)?.Effective ?? 0;

    public void AddListener(string owner, INitoryuListener listener) => Addons.Add(owner, listener);

    public void AddPairRule(string owner, NitoryuPairRule rule) => Addons.Add(owner, rule);

    public void DependentFailed(string modId) => Addons.Drop(modId);

    /// <summary>The hotkey: the dual stance of the selected (first) character, as the original's on the player's main selection.</summary>
    static void Toggle(Game.Host.Input.ModKeyContext key)
    {
        if (key.Selected.Count > 0) key.Enqueue(new ToggleDualOrder([key.Selected[0]]) { Tick = key.Tick });
    }

    /// <summary>
    /// The Dual Wielding line, under the Weapons column (<c>[Stats] group</c> 1) or the Combat one (2), with the original's texts
    /// (<c>stats.label</c>, <c>affects</c>, <c>train</c>, <c>description</c>); the pane's live lines are <see cref="StatsPane"/>'s.
    /// </summary>
    static ModSkill Skill(NitoryuText text, NitoryuConfig config) =>
        new("nitoryu.ambidexterity", text["stats.label", "Dual Wielding"], config.StatsLineGroup == 2 ? SkillColumn.Combat : SkillColumn.Weapons)
        {
            Description = text["stats.description", "Skill at fighting with a weapon in each hand. It is trained only by fighting with two "
                + "weapons or left-handed. It learns faster while it is below your weapon skill, and slower once it is above it."],
            Affects = [Item(text["stats.affects", "-Dual wielding, and fighting left-handed with a crippled right arm"])],
            Training = [Item(text["stats.train", "-Fighting with two weapons, or left-handed; a Pair Training Dummy"])],
            Start = -1,
        };

    /// <summary>A pane list item without the original's leading dash (the pane draws its own).</summary>
    static string Item(string line) => line.StartsWith('-') ? line[1..] : line;
}
