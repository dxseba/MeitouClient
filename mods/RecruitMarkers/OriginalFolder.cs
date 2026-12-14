using Meitou.Content;
using Meitou.Modding;

namespace Meitou.RecruitMarkers;

/// <summary>
/// The installed original's folder (Workshop item 3820514162, the port's required item): its Workshop folder beside this mod's, else the mod
/// named "RecruitMarkers" without code. Its catalogues and marker pictures are read from there, never shipped with the port.
/// </summary>
static class OriginalFolder
{
    /// <summary>
    /// The original's Workshop item.
    /// </summary>
    const string OriginalItem = "3820514162";

    /// <summary>
    /// The original's mod name.
    /// </summary>
    const string OriginalName = "RecruitMarkers";

    /// <summary>
    /// The original's folder; null (logged) when it is not installed.
    /// </summary>
    public static string? Find(ModContext context)
    {
        string own = Path.GetFullPath(context.Folder);
        string? found = Sibling(own) ?? Installed(context, own);
        if (found is null) context.Log($"the original mod (Workshop {OriginalItem}) is not installed: no markers, settings in English");

        return found;
    }

    /// <summary>
    /// The original's Workshop folder beside this mod's; null when absent.
    /// </summary>
    static string? Sibling(string own) =>
        Path.GetDirectoryName(own) is { } parent && Path.Combine(parent, OriginalItem) is var path && Directory.Exists(path) ? path : null;

    /// <summary>
    /// The installed mod of the original's name without code; null when none.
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
