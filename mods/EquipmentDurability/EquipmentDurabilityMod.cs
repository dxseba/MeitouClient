using Meitou.PortNetwork;
using System.Globalization;
using Meitou.Game.Ui;
using Meitou.Localisation;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.EquipmentDurability;

/// <summary>
/// Port of Equipment Durability (workshop 3834344700, "Durability" 1.2.0), from its shipped source's behaviour and README: every weapon, crossbow and
/// covering armour piece rolls a durability in its class's range, player characters' use wears it (better grades slower), worn gear hits or protects
/// less and gear in good condition more, the tooltip shows it, and Repair Weapon / Repair Armour rows repair it with Tools. Settings come from
/// <c>Durability.cfg</c> in the mod folder, under the original's keys.
/// </summary>
public sealed class EquipmentDurabilityMod : IMod
{
    /// <summary>
    /// The settings, read at start.
    /// </summary>
    internal static DurabilityConfig Config { get; private set; } = new();

    /// <summary>
    /// The running world's system, for the interface; null before a world starts.
    /// </summary>
    internal static volatile DurabilitySystem? Running;

    internal sealed record RepairView(CharacterId[] Holders);
    internal static volatile bool Replica;
    internal static volatile RepairView? Remote;

    public void Initialize(ModContext context)
    {
        Config = DurabilityConfig.Load(context.Folder, context.Log);
        var verbose = new VerboseLog(Config, context.Log);
        verbose.Settings();
        if (!Config.Enabled)
        {
            context.Log("Enabled = 0 in " + DurabilityConfig.FileName + ": doing nothing");
            return;
        }

        context.AddSystem("durability",
            _ => Running = new DurabilitySystem(Config, context.Population, context.RngPurpose, context.Log, s => Post(context, s), verbose),
            SystemAnchor.End);
        if (Config.Repair) TakeOriginalSound(context, Config.RepairSound);
        if (Config.Repair) context.AddCombatMove(RepairMove);
        context.RegisterSnapshotExtra<RepairView>("repair-tools-v1", new ViewCodec<RepairView>());
        context.RegisterCommand<RepairOrder>("repair-v1", new RequestCodec<RepairOrder>((r, tick) =>
            new RepairOrder(r.Repairer, r.Owner, r.Armour) { Tick = tick }),
            (world, order) => Config.Repair && (!order.Armour || Config.Armour)
                && (Config.RepairOthers || order.Repairer == order.Owner)
                && Peer.Owns(world, order, order.Repairer) && Peer.Owns(world, order, order.Owner));
        context.AddFrame(frame =>
        {
            Replica = Peer.Replica(frame);
            Remote = Replica ? frame.Snapshot.Extra<RepairView>() : null;
        });
        if (Config.Repair) context.AddUi(new RepairMenu());
        context.RegisterCommand<RollOrder>("roll-v1", new RequestCodec<RollOrder>((r, tick) =>
            new RollOrder(r.Owner, r.Index, r.Record) { Tick = tick }),
            (world, order) => Config.ShowTooltip && order.Index >= 0 && !string.IsNullOrEmpty(order.Record)
                && order.Owner.Holder == Simulation.Items.ItemHolder.Character
                && Peer.Owns(world, order, order.Owner.Character));
        if (Config.ShowTooltip) context.AddUi(new DurabilityTooltip(context.Population));
    }

    /// <summary>The repair sound on the interface, with its handle (stopped when the repair is cancelled).</summary>
    static SoundHandle Post(ModContext context, string sound)
    {
        context.PostInterfaceSound(sound, out var handle);
        return handle;
    }

    /// <summary>
    /// The repair animation of a character repairing in <paramref name="world"/> (its own durability system's jobs).
    /// </summary>
    static CombatMove? RepairMove(World world, CharacterId id, long tick)
    {
        var systems = world.Systems;
        for (int i = 0; i < systems.Count; i++)
        {
            if (systems[i] is DurabilitySystem system) return system.RepairMove(world, id, tick);
        }

        return null;
    }

    /// <summary>
    /// Copies the repair sound from the installed original into this mod's folder when it is missing here, since a loose sound plays only from
    /// the mod's own folder (docs/modding.md "Sounds"). The file stays the original's: it is the user's copy, never shipped with the port.
    /// </summary>
    static void TakeOriginalSound(ModContext context, string sound)
    {
        if (sound.Length == 0 || Path.IsPathRooted(sound) || File.Exists(Path.Combine(context.Folder, sound))) return;
        if (OriginalFolder.Find(context) is not { } original || Path.Combine(original, sound) is var source && !File.Exists(source)) return;

        try
        {
            File.Copy(source, Path.Combine(context.Folder, sound));
            context.Log($"{sound} copied from the original mod");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            context.Log($"{sound} not copied from the original mod: {e.Message}");
        }
    }
}

/// <summary>
/// The item at <paramref name="Index"/> of <paramref name="Owner"/>'s items, of <paramref name="Record"/>, rolls its durability if it has none: its first
/// tooltip (the original rolls there).
/// </summary>
public sealed record RollOrder(Simulation.Items.ItemOwner Owner, int Index, string Record) : SimCommand;

/// <summary>
/// The original's own texts in the game's language (its <c>UiText</c> table: English, Portuguese, German, French, Russian, Spanish).
/// </summary>
readonly record struct UiText(string Label, string Broken, string Damage, string Resist, string Reload, string RepairWeapon, string RepairArmour)
{
    static readonly UiText English = new("Durability", "BROKEN", "dmg", "resist", "reload", "Repair Weapon", "Repair Armour");

    static readonly Dictionary<string, UiText> ByLanguage = new()
    {
        ["pt"] = new("Durabilidade", "QUEBRADO", "dano", "resist.", "recarga", "Reparar Arma", "Reparar Armadura"),
        ["de"] = new("Haltbarkeit", "DEFEKT", "Schaden", "Widerstand", "Nachladen", "Waffe reparieren", "Rüstung reparieren"),
        ["fr"] = new("Durabilité", "CASSÉ", "dégâts", "résistance", "rechargement", "Réparer l'arme", "Réparer l'armure"),
        ["ru"] = new("Прочность", "СЛОМАНО", "урон", "сопр.", "перезарядка", "Починить оружие", "Починить броню"),
        ["es"] = new("Durabilidad", "ROTO", "daño", "resist.", "recarga", "Reparar arma", "Reparar armadura"),
    };

    /// <summary>
    /// The texts of the game's language (English for any other).
    /// </summary>
    public static UiText Current
    {
        get
        {
            string code = Loc.Language.Code;
            string language = code.Length >= 2 ? code[..2].ToLowerInvariant() : "";
            return ByLanguage.GetValueOrDefault(language, English);
        }
    }
}

/// <summary>
/// Repair Weapon and Repair Armour on a player character's menu, when there is a repairer (the original's <c>PickRepairer</c>): with
/// <c>RepairOthers</c> and another character selected, that one if it is a player character carrying the repair item (else no rows); otherwise the
/// clicked character itself if it carries one.
/// </summary>
sealed class RepairMenu : IUiExtension
{
    public string Id => "dxseba.equipmentdurability.menu";

    public void Register(UiRegistration registration) => registration.AddCharacterMenuVerbs(Verbs);

    static IEnumerable<UiMenuVerb> Verbs(UiMenuContext menu)
    {
        var config = EquipmentDurabilityMod.Config;
        var running = EquipmentDurabilityMod.Replica ? null : EquipmentDurabilityMod.Running;
        IReadOnlySet<CharacterId>? holders = EquipmentDurabilityMod.Replica
            ? EquipmentDurabilityMod.Remote?.Holders.ToHashSet() : running?.ToolHolders;
        if (holders is null || !menu.Target.IsPlayer) return [];
        var found = Repairer(menu, holders, config.RepairOthers);
        if (running is not null) Diagnose(running, menu, found is not null);
        if (found is not { } repairer) return [];

        var owner = menu.Target.Id;
        var texts = UiText.Current;
        string weapon = config.RepairWeaponText == "Repair Weapon" ? texts.RepairWeapon : config.RepairWeaponText;
        var rows = new List<UiMenuVerb> { new(weapon, () => menu.Enqueue(new RepairOrder(repairer, owner, false) { Tick = menu.Tick })) };
        if (!config.Armour) return rows;

        string armour = config.RepairArmourText == "Repair Armour" ? texts.RepairArmour : config.RepairArmourText;
        rows.Add(new(armour, () => menu.Enqueue(new RepairOrder(repairer, owner, true) { Tick = menu.Tick })));
        return rows;
    }

    /// <summary>
    /// The diagnostics' menu line, and the selected character's item listing (the original's, written by the world's slow step).
    /// </summary>
    static void Diagnose(DurabilitySystem running, UiMenuContext menu, bool adding)
    {
        if (!running.Verbose.On) return;

        running.Verbose.Menu(menu.Target.Name, menu.Target.IsPlayer, adding);
        if (menu.Selected.Count > 0) running.AskListing(menu.Selected[0]);
    }

    static CharacterId? Repairer(UiMenuContext menu, IReadOnlySet<CharacterId> holders, bool others)
    {
        var target = menu.Target.Id;
        if (others && menu.Selected.Count > 0 && menu.Selected[0] != target) return holders.Contains(menu.Selected[0]) ? menu.Selected[0] : null;

        return holders.Contains(target) ? target : null;
    }
}

/// <summary>
/// The tooltip's Durability row (the original's <c>AddTooltipRow</c>): "N / max", or BROKEN at 0, then the effect: "(-NN% dmg)" or "(+NN% dmg)" for a
/// melee weapon, "(-NN% resist)" for armour, "(+N.N s reload)" for a crossbow, in <c>PenaltyColor</c> while a penalty applies (or at a quarter of
/// the cap or less) and <c>BonusColor</c> while the bonus does. Gear not rolled yet shows none; its first tooltip asks the world to roll it.
/// </summary>
sealed class DurabilityTooltip(Simulation.Population.PopulationData data) : IUiExtension
{
    public string Id => "dxseba.equipmentdurability.tooltip";

    public void Register(UiRegistration registration) => registration.AddItemTooltipLines(Lines);

    /// <summary>
    /// The row the line follows, as the original's (<c>AddTooltipRow</c>: after the "Sell value" row in any of its languages). The engine keys
    /// that row by its English label whatever the game's language, so <c>TooltipAfterRow</c> (a translated label) is not needed.
    /// </summary>
    const string SellValue = "Sell value";

    readonly Condition _rules = new(EquipmentDurabilityMod.Config, data);

    IEnumerable<UiItemTooltipLine> Lines(UiItemTooltipContext item)
    {
        var config = EquipmentDurabilityMod.Config;
        var rules = _rules;
        if (data.Db.Find(item.Record)?.Type is not { } type || rules.ClassOf(item.Record, type, locked: false) is not { } c) return [];

        int cap = rules.RangeOf(c).Cap;
        if (Condition.InTag(item.ModTag, cap) is not { } dur)
        {
            AskRoll(item);
            return [];
        }

        var texts = UiText.Current;
        string label = config.TooltipLabel == "Durability" ? texts.Label : config.TooltipLabel;
        string shown = dur <= 0 ? texts.Broken : dur.ToString(CultureInfo.InvariantCulture) + " / " + cap.ToString(CultureInfo.InvariantCulture);
        var (effect, tone) = Effect(rules, c, dur, cap, texts);
        return [new UiItemTooltipLine(label, shown + effect) { Style = Tone(config, tone, dur, cap), After = SellValue }];
    }

    /// <summary>
    /// The row's value colour: the bonus colour with a bonus; the penalty colour with a penalty, broken or at a quarter of the cap or less; else
    /// the tooltip's own.
    /// </summary>
    static UiLineStyle? Tone(DurabilityConfig config, int tone, int dur, int cap)
    {
        if (tone > 0) return new UiLineStyle(Value: config.BonusColour);
        if (tone < 0 || dur <= 0 || dur * 4 <= cap) return new UiLineStyle(Value: config.PenaltyColour);
        return null;
    }

    /// <summary>
    /// An item without a value asks the world to roll it on its tooltip's first build (only an item a command can name).
    /// </summary>
    static void AskRoll(UiItemTooltipContext item)
    {
        if (item.First && item.Owner is { } owner && item.Index >= 0
            && (!EquipmentDurabilityMod.Replica || owner.Holder == Simulation.Items.ItemHolder.Character)
            && Condition.InTag(item.ModTag, int.MaxValue) is null)
            item.Enqueue(new RollOrder(owner, item.Index, item.Record) { Tick = item.Tick });
    }

    /// <summary>
    /// The effect after the value (empty when none applies) and its tone: -1 a penalty, 1 a bonus, 0 none.
    /// </summary>
    static (string Text, int Tone) Effect(Condition rules, GearClass c, int dur, int cap, UiText texts)
    {
        if (c == GearClass.Ranged)
        {
            float delta = rules.ReloadDelta(dur, cap);
            if (delta > 0.05f) return (" (+" + delta.ToString("0.0", CultureInfo.InvariantCulture) + " s " + texts.Reload + ")", -1);
            if (delta < -0.05f) return (" (" + delta.ToString("0.0", CultureInfo.InvariantCulture) + " s " + texts.Reload + ")", 1);
            return ("", 0);
        }

        bool armour = Condition.IsArmour(c);
        float factor = armour ? rules.ResistFactor(dur, cap) : rules.DamageFactor(dur, cap);
        string word = armour ? texts.Resist : texts.Damage;
        if (factor < 0.999f) return (" (-" + Percent(1 - factor) + "% " + word + ")", -1);
        if (factor > 1.001f) return (" (+" + Percent(factor - 1) + "% " + word + ")", 1);
        return ("", 0);
    }

    static string Percent(float share) => ((int)(share * 100 + 0.5f)).ToString(CultureInfo.InvariantCulture);
}
