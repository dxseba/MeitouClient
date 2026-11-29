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
        string? english = OriginalFiles.Find(context.Folder, System.IO.Path.Combine("lang", "en.ini"), context.Log);
        var text = NitoryuText.Load(System.IO.Path.GetDirectoryName(english), config.Language, context.Language, context.Log);
        OffHandLook.Grip = OffHandGrip.From(config, context.Log);
        Settings.OnlyMyStrikes = config.OnlyMyStrikes;
        Settings.Guard = config.Guard;
        Settings.Flow = config.Flow;
        context.AddSettings(Settings);

        var skill = context.AddSkill(Skill(text, config));
        CombatAccess.Bind(context.Log);
        var session = new NitoryuSession(config, new Pairs(context.Data, config), new NpcRules(context.Data, config), skill, context.RngPurpose,
            context.Population, context.Data, Settings, context.Log, context.Tr, text);
        context.AddSystem("nitoryu", _ => new NitoryuSystem(session), SystemAnchor.End);
        context.AddKeyAction("toggle", "Toggle dual stance", Toggle);

        AttackChoice.Patch(context);
        CombatPatches.Patch(context);
        PoseLayer.Patch(context);
        Mirror.Patch(context);
        ArmMirror.Patch(context);
        OffHandLook.Patch(context);
        StatsPane.Patch(context, skill);
        context.AddCombatMove(SheathMoves.Source);
        Addons.Enabled = config.AddonsOn;
        var marks = new Marks(config.Marks);
        context.AddUi(marks);
        context.AddFrame(marks.Frame);
        context.AddUi(new InventoryButtons(config.ToggleButton, config.AnyWeaponButton));
        context.Log($"Nitoryu initialized ({(ini is null ? "no Nitoryu.ini: the data's settings" : "Nitoryu.ini read")})");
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

    static void Toggle(Game.Host.Input.ModKeyContext key) => key.Enqueue(new ToggleDualOrder(key.Selected) { Tick = key.Tick });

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
