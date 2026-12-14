using Meitou.Content;
using Meitou.Modding;

namespace Meitou.CharacterInspector;

/// <summary>
/// The installed original's folder: the MCM fork (Workshop 3829848451, the port's required item) beside this mod's Workshop folder, else
/// shutori's original (3772066554, pictures but no translations), else a mod named "Character Inspector" without Meitou code. Its pictures
/// and catalogues are read from there, never shipped with the port.
/// </summary>
static class OriginalFolder
{
    /// <summary>
    /// The Workshop items looked for beside this mod's, the fork first.
    /// </summary>
    static readonly string[] Items = ["3829848451", "3772066554"];

    /// <summary>
    /// The original's mod name (its .mod file).
    /// </summary>
    const string OriginalName = "Character Inspector";

    /// <summary>
    /// The original's folder; null (logged) when it is not installed.
    /// </summary>
    public static string? Find(ModContext context)
    {
        string own = Path.GetFullPath(context.Folder);
        string? found = Sibling(own) ?? Installed(context, own);
        if (found is null)
        {
            context.Log("Character Inspector (Workshop 3829848451) is not installed: no silhouette, English texts");
        }

        return found;
    }

    /// <summary>
    /// The first of <see cref="Items"/> beside this mod's folder.
    /// </summary>
    static string? Sibling(string own)
    {
        if (Path.GetDirectoryName(own) is not { } parent)
        {
            return null;
        }

        return Items.Select(item => Path.Combine(parent, item)).FirstOrDefault(Directory.Exists);
    }

    /// <summary>
    /// The installed mod named <see cref="OriginalName"/> without Meitou code, other than this one.
    /// </summary>
    static string? Installed(ModContext context, string own)
    {
        try
        {
            if (GameInstall.Locate() is not { } install)
            {
                return null;
            }

            return ModList.Discover(install).FirstOrDefault(m => IsOriginal(m, own))?.Folder;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            context.Log($"mod folders not read: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// Whether <paramref name="mod"/> is the original: its name, no Meitou code, not this mod's folder.
    /// </summary>
    static bool IsOriginal(ModInfo mod, string own) =>
        mod.Name == OriginalName && !mod.HasCode && !string.Equals(Path.GetFullPath(mod.Folder), own, StringComparison.OrdinalIgnoreCase);
}
