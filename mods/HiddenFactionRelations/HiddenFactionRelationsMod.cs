using Meitou.Game.Host.Input;
using Meitou.Modding;

namespace Meitou.HiddenFactionRelations;

/// <summary>
/// Port of Hidden Faction Relations (Workshop 3699367182, Emkej; RE_Kenshi plugin, no licence stated): a "Hidden Factions" view of the player's
/// relations with the hidden (<c>not real</c>) factions, with search, sort, an all/hidden scope, a non-zero filter and colour-coded values.
/// Opened by its shortcut (default Ctrl+Alt+G, the original's) as an overlay window.
/// </summary>
public sealed class HiddenFactionRelationsMod : IMod
{
    /// <summary>
    /// The original's settings.
    /// </summary>
    static readonly HfrSettings Settings = new();

    /// <summary>
    /// Registers the settings, the window and its shortcut.
    /// </summary>
    public void Initialize(ModContext context)
    {
        context.AddSettings(Settings);

        var window = new RelationsWindow(context.Population, Settings, context.Log);
        context.AddUi(window);
        context.AddKeyAction("open", "Hidden Factions", _ => window.Toggle(), Binding.Of(Key.G).With(KeyModifiers.Ctrl | KeyModifiers.Alt));
        context.Log("Hidden Faction Relations initialized");
    }
}
