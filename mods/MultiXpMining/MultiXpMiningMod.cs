using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace Meitou.MultiXpMining;

/// <summary>
/// Port of Multi XP Mining (QoL) (Workshop 3829848414, LEOPARD; licence not stated in its files): a player character working a mine with
/// Labouring also trains Strength, Toughness and Dexterity by per-source rules (the original's SourceData tables, read from the installed
/// original; mines without a rule use the <c>[Defaults]</c> settings), up to optional per-source caps. Other unconfigured work sources can be
/// recorded to <c>UnknownSources.ini</c>. Its settings show through the original's catalogues (<c>multi_xp_mining</c>).
/// </summary>
public sealed class MultiXpMiningMod : IMod
{
    public void Initialize(ModContext context)
    {
        string? original = OriginalFolder.Find(context);
        if (original is not null) context.AddTranslations("multi_xp_mining", original);

        var settings = new MiningSettings();
        var group = context.AddSettings(settings);
        var board = new MiningBoard();
        var tables = Load(context, original, settings);
        board.Publish(settings, tables);
        group.Changed += _ => board.Publish(settings, tables);
        settings.Reload = () =>
        {
            tables = Load(context, original, settings);
            board.Publish(settings, tables);
        };

        var unknown = new UnknownSources(Path.Combine(context.Folder, "UnknownSources.ini"), context.LogError);
        context.AddFrame(unknown.Frame);
        context.AddSystem("mining-xp", build => new MiningXpSystem(board, XpOf(build), unknown, context.Log), SystemAnchor.End);

        context.Log("Multi XP Mining initialized");
    }

    /// <summary>
    /// Reads the SourceData tables (the original's, then the port's own) and logs what was read.
    /// </summary>
    static SourceTables Load(ModContext context, string? original, MiningSettings settings)
    {
        var tables = SourceTables.Load([original, context.Folder], context.LogError);
        int rules = tables.Rules(settings.DefaultRule()).Count;
        context.Log($"loaded {rules} source rules from {tables.Files} SourceData files");
        return tables;
    }

    /// <summary>
    /// The world's experience entries, as its standard systems make them.
    /// </summary>
    static XpService XpOf(SystemBuildContext build) => new(build.Data.Bodies.Constants, build.Data.BodyOptions);
}
