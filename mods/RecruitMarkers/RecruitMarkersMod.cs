using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.RecruitMarkers;

/// <summary>
/// Port of Recruit Markers (Workshop 3820514162, LEOPARD's MCM fork; no licence stated; it replaces LtEast's Recruitable NPC Highlighter): while
/// the show key is held, a speech bubble over characters whose dialogue lets them join, coins over traders and a gold star over squad leaders.
/// Its settings show through the installed original's catalogues (<c>recruit_markers</c>: en_GB, ru_RU, zh_CN); its pictures are read from there.
/// </summary>
public sealed class RecruitMarkersMod : IMod
{
    /// <summary>
    /// The settings.
    /// </summary>
    internal static readonly MarkerSettings Settings = new();

    public void Initialize(ModContext context)
    {
        string? original = OriginalFolder.Find(context);
        if (original is not null) context.AddTranslations("recruit_markers", original);

        context.AddSettings(Settings);
        var board = new MarkerBoard();
        context.AddSystem("scan", build => Scan(board, build, context.Log), SystemAnchor.End);
        var layout = new MarkerLayout(board, Settings);
        layout.Install(context);
        context.AddUi(new MarkersUi(layout, Pictures(original)));
        context.Log("Recruit Markers initialized");
    }

    /// <summary>
    /// A new world's scan; the last world's markers are forgotten.
    /// </summary>
    static FactScan Scan(MarkerBoard board, SystemBuildContext build, Action<string> log)
    {
        board.Clear();
        return new FactScan(board, Settings, build.Data, log);
    }

    /// <summary>
    /// The original's marker pictures that exist in its folder (none without it: no markers show).
    /// </summary>
    static Dictionary<MarkerKind, string> Pictures(string? original)
    {
        var pictures = new Dictionary<MarkerKind, string>();
        if (original is null) return pictures;

        (MarkerKind Kind, string File)[] files =
        [
            (MarkerKind.Recruit, "recruitmarkers_icon.png"),
            (MarkerKind.Coin, "recruitmarkers_trader.png"),
            (MarkerKind.Star, "recruitmarkers_leader.png"),
        ];
        foreach (var (kind, file) in files)
        {
            string path = Path.Combine(original, "gui", "gfx", file);
            if (File.Exists(path)) pictures[kind] = path;
        }

        return pictures;
    }
}
