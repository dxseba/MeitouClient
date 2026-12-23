using Meitou.Game.Host.Input;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.CombatLevels;

/// <summary>
/// Port of Combat Level (Workshop 3845977790, CombatLevel 0.9.15 by PaiN, GPLv3): an Old School RuneScape style combat level from the melee
/// stats, over the heads of characters near the selected one, beside the pointer and on a line under the stats, coloured from green (weaker)
/// through yellow to red (stronger) by the gap to your level. Its box picture is read from the installed original.
/// </summary>
public sealed class CombatLevelsMod : IMod
{
    /// <summary>
    /// The original's box picture's file name.
    /// </summary>
    const string BoxPicture = "CombatLevel_box.png";

    /// <summary>
    /// The settings.
    /// </summary>
    internal static readonly LevelSettings Settings = new();

    public void Initialize(ModContext context)
    {
        string? original = OriginalFolder.Find(context);
        var group = context.AddSettings(Settings);
        var board = new LevelBoard();
        context.RegisterSnapshotExtra<LevelPacket>("levels-v1", new LevelCodec());
        context.AddSystem("levels", _ => Scan(board), SystemAnchor.End);

        var overlay = new LevelOverlay(board, Settings);
        context.AddFrame(overlay.Frame);
        var boxes = new LevelBoxes(Settings, Picture(original));
        context.AddUi(new LevelsUi(overlay, Settings, boxes, new StatsLine(board, overlay, Settings)));

        // The original's NearbyKey is F10, the game's debug menu here, so the default is Ctrl+F10.
        var nearby = group.Settings.First(s => s.Key == nameof(LevelSettings.Nearby));
        var key = Binding.Of(Key.F10).With(KeyModifiers.Ctrl);
        context.AddKeyAction("nearby", "Combat levels: everyone else", _ => nearby.Set(!Settings.Nearby), key);
        context.Log("Combat Levels initialized");
    }

    /// <summary>
    /// A new world's scan; the last world's levels are forgotten.
    /// </summary>
    static LevelScan Scan(LevelBoard board)
    {
        board.Clear();
        return new LevelScan(board);
    }

    /// <summary>
    /// The original's box picture (<c>gui/fonts/CombatLevel_box.png</c>); null without it (the game's label box stands in).
    /// </summary>
    static string? Picture(string? original) =>
        original is not null && Path.Combine(original, "gui", "fonts", BoxPicture) is var path && File.Exists(path) ? path : null;
}
