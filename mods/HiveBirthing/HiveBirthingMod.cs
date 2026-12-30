using Meitou.PortNetwork;
using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.HiveBirthing;

/// <summary>
/// A hive birthing port: a player queen of <see cref="Variant"/>'s kind pays hunger (or oil) to give birth to a worker, soldier or prince, who
/// joins her squad knocked out beside her, and the character editor opens on the newborn. Each port names its original's rules.
/// </summary>
public abstract class HiveBirthingMod : IMod
{
    /// <summary>
    /// The player's settings.
    /// </summary>
    internal static readonly BirthSettings Settings = new();

    /// <summary>
    /// The port's rules.
    /// </summary>
    private protected abstract BirthVariant Variant { get; }

    /// <summary>
    /// The interface extension's id (unique per port).
    /// </summary>
    private protected abstract string UiId { get; }

    public void Initialize(ModContext context)
    {
        context.AddSettings(Settings);

        var variant = Variant;
        var templates = FoundTemplates(context, variant);
        var data = context.Data;
        var queens = new QueenRules(variant, templates, id => data.Find(id)?.Name);
        context.AddSystem("birthing", _ => new BirthSystem(Settings, variant, queens, context.Log), SystemAnchor.End);
        context.RegisterSnapshotExtra<BirthSystem.Roster>("queens-v1", new ViewCodec<BirthSystem.Roster>());
        context.RegisterCommand<GiveBirthOrder>("birth-v1", new ActorCodec<GiveBirthOrder>(
            c => c.Queen, c => (byte)c.Kind, (id, kind, tick) => new GiveBirthOrder(id, kind) { Tick = tick }, 2),
            (world, command) => command is GiveBirthOrder order && Settings.Enabled &&
                world.Players.Seats.All(s => s.Faction.Index == world.Player.Faction) &&
                Peer.Owns(world, order, order.Queen));
        context.AddFrame(frame =>
        {
            BirthSystem.Replica = Peer.Replica(frame);
            BirthSystem.Remote = BirthSystem.Replica ? frame.Snapshot.Extra<BirthSystem.Roster>() : null;
        });
        var button = new BirthButton(UiId, variant);
        context.AddUi(button);
        context.AddFrame(button.Frame);
        EditorOpener.Install(context);
        context.Log($"{variant.LogName}: initialized, {templates.Count} of {variant.Templates.Count} templates found");
    }

    /// <summary>
    /// The variant's templates that are CHARACTER records of the merged data; each missing one is logged (its births are not offered).
    /// </summary>
    static HashSet<string> FoundTemplates(ModContext context, BirthVariant variant)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in variant.Templates)
        {
            if (context.Data.Find(id) is { Type: FcsRecordType.Character }) found.Add(id);
            else context.Log($"{variant.LogName}: no template {id}; its births are not offered");
        }

        return found;
    }
}

/// <summary>
/// Tells a character's plan: the variant's rule on its <see cref="NamePool"/>, with the births whose template the data lacks left out (a plan
/// with no births left is none).
/// </summary>
sealed class QueenRules(BirthVariant variant, HashSet<string> templates, Func<string, string?> templateName)
{
    public BirthPlan? PlanOf(CharacterCold character)
    {
        string? template = character.RecordId.Length > 0 ? templateName(character.RecordId) : null;
        if (variant.Plan(NamePool.Of(character.Race?.Name, template, character.Name)) is not { } plan) return null;

        var kinds = plan.Kinds.Where(k => templates.Contains(k.Template)).ToList();
        return kinds.Count == 0 ? null : plan with { Kinds = kinds };
    }
}

/// <summary>
/// The mod's settings.
/// </summary>
public sealed class BirthSettings
{
    /// <summary>
    /// Whether the GIVE BIRTH button shows at all (this port's switch).
    /// </summary>
    [Setting("Enable Give Birth", Hint = "Shows the GIVE BIRTH button in your queens' inventory windows.")]
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Whether the character editor opens on each newborn (the original always opens it).
    /// </summary>
    [Setting("Open editor on birth", Hint = "Opens the character editor on each newborn.")]
    public bool OpenEditorOnBirth { get; set; } = true;
}

/// <summary>
/// <paramref name="Queen"/> gives birth to the kind at <paramref name="Kind"/> in the original menu's order (0 worker, 1 soldier, 2 prince).
/// </summary>
public sealed record GiveBirthOrder(CharacterId Queen, int Kind) : SimCommand;
