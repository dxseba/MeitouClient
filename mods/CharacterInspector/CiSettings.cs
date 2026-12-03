using Meitou.Modding;

namespace Meitou.CharacterInspector;

/// <summary>
/// The fork's settings, keys and defaults as its <c>CharacterInspector.defaults.ini</c> (<c>[CharacterInspector]</c>); labels and hints are the
/// fork's catalogue texts, so they show translated with it.
/// </summary>
sealed class CiSettings
{
    /// <summary>
    /// <c>Enabled=1</c>: the window and its button.
    /// </summary>
    [Setting("Enabled", Hint = "Enable the inspector window and its controls.")]
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// <c>InventoryButton=1</c>: the STATS button in character inventories.
    /// </summary>
    [Setting("Inventory button", Hint = "Show the STATS button in character inventories.")]
    public bool InventoryButton { get; set; } = true;

    /// <summary>
    /// <c>Debug=0</c>: logs the button, the inspected character and the window's changes (to the game's log).
    /// </summary>
    [Setting("Detailed log", Hint = "Log the inventory button, the inspected character and the window's changes.")]
    public bool Debug { get; set; }
}
