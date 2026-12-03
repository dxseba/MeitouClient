using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.CharacterInspector;

/// <summary>
/// Port of Character Inspector (Workshop 3772066554, shutori; no licence in the item) as extended by LEOPARD's MCM fork (Workshop 3829848451,
/// GPL-3.0): a STATS button in character inventories opens a window with the character's body silhouette coloured by protection, per-part
/// armour coverage and cut/blunt/pierce, the worn layers of a clicked part and the fork's environmental protection. The fork's silhouette
/// pictures and catalogues (<c>character_inspector</c>) are read from the installed item.
/// </summary>
public sealed class CharacterInspectorMod : IMod
{
    /// <summary>
    /// The fork's settings.
    /// </summary>
    static readonly CiSettings Settings = new();

    /// <summary>
    /// Registers the translations, settings, the inspect system, the window and the button.
    /// </summary>
    public void Initialize(ModContext context)
    {
        string? original = OriginalFolder.Find(context);
        if (original is not null)
        {
            context.AddTranslations("character_inspector", original);
        }

        context.AddSettings(Settings);

        var state = new InspectorState();
        var window = new InspectorWindow(context, Settings, state, new Silhouette(original, context.Log));
        context.AddSystem("inspect", _ => new InspectSystem(state), SystemAnchor.End);
        context.AddUi(window);
        context.AddUi(new StatsButton(Settings, window, context.Tr));
        context.AddFrame(window.Frame);
        context.Log("Character Inspector initialized");
    }
}
