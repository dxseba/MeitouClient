using Meitou.Content;
using Meitou.Modding;

namespace Meitou.MultiXpMining;

/// <summary>
/// The installed original's folder (Workshop item 3829848414, the port's required item): its Workshop folder beside this mod's, else the mod
/// named "MultiXPMining" without code. Its SourceData tables and catalogues are read from there, never shipped with the port.
/// </summary>
static class OriginalFolder
{
    /// <summary>
    /// The original's Workshop item.
    /// </summary>
    const string OriginalItem = "3829848414";

    /// <summary>
    /// The original's mod name (its <c>.mod</c> file).
    /// </summary>
    const string OriginalName = "MultiXPMining";

    /// <summary>
    /// The original's folder; null (logged) when it is not installed.
    /// </summary>
    public static string? Find(ModContext context)
    {
        string own = Path.GetFullPath(context.Folder);
        string? found = Sibling(own) ?? Installed(context, own);
        if (found is null)
        {
            context.Log($"the original mod (Workshop {OriginalItem}) is not installed: its SourceData tables and translations are not used");
        }

        return found;
    }

    /// <summary>
    /// The original's Workshop folder beside the port's.
    /// </summary>
    static string? Sibling(string own) =>
        Path.GetDirectoryName(own) is { } parent && Path.Combine(parent, OriginalItem) is var path && Directory.Exists(path) ? path : null;

    /// <summary>
    /// The original among the installed mods.
    /// </summary>
    static string? Installed(ModContext context, string own)
    {
        try
        {
            if (GameInstall.Locate() is not { } install) return null;

            bool IsOriginal(ModInfo m) =>
                m.Name == OriginalName && !m.HasCode && !string.Equals(Path.GetFullPath(m.Folder), own, StringComparison.OrdinalIgnoreCase);

            return ModList.Discover(install).FirstOrDefault(IsOriginal)?.Folder;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            context.Log($"mod folders not read: {e.Message}");
            return null;
        }
    }
}
