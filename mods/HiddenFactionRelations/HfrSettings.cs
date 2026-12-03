using Meitou.Modding;

namespace Meitou.HiddenFactionRelations;

/// <summary>
/// The original's <c>mod-config.json</c> settings (keys and defaults as there). Its shortcut keys (<c>openMenuKeycode</c> 34 = G with
/// <c>openMenuRequireCtrl</c> and <c>openMenuRequireAlt</c>) are the key action's default instead, rebindable on the Controls page.
/// </summary>
sealed class HfrSettings
{
    /// <summary>
    /// <c>enabled</c>: the window opens.
    /// </summary>
    [Setting("Enabled", Hint = "Turn the Hidden Factions window on or off")]
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// <c>autoFocusSearchOnOpen</c>: the search box takes the keys when the window opens.
    /// </summary>
    [Setting("Auto-focus search on open", Hint = "Focus the Hidden Factions search box when the window opens")]
    public bool AutoFocusSearch { get; set; } = true;

    /// <summary>
    /// <c>searchInputWidth</c>: the search box's width in pixels.
    /// </summary>
    [Setting("Search width", Hint = "Preferred Hidden Factions search box width in pixels", Min = 120, Max = 720, Step = 10)]
    public int SearchWidth { get; set; } = 270;

    /// <summary>
    /// <c>searchInputHeight</c>: the height of the window's controls in pixels.
    /// </summary>
    [Setting("Search height", Hint = "Preferred Hidden Factions control height in pixels", Min = 22, Max = 48, Step = 1)]
    public int SearchHeight { get; set; } = 34;

    /// <summary>
    /// <c>debugLogging</c>: logs each change of the view (scope, filter, sort, search) with its counts.
    /// </summary>
    [Setting("Debug logging", Hint = "Log the window's view changes")]
    public bool DebugLogging { get; set; }
}
