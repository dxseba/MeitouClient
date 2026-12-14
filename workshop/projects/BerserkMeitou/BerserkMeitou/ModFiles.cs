using Meitou.Content;

namespace Meitou.BerserkMeitou;

/// <summary>A file a record names (<c>.\data\...</c> or <c>.\mods\&lt;mod&gt;\...</c>) on disk: under the install, or in that mod's own folder (a workshop item).</summary>
static class ModFiles
{
    public static string Resolve(GameInstall install, string recordPath)
    {
        string relative = recordPath.Replace('\\', '/').TrimStart('.', '/');
        string local = Path.Combine(install.Root, relative);
        if (File.Exists(local)) return local;

        var parts = relative.Split('/', 3);
        if (parts is ["mods", var mod, var rest] && ModList.FindMods(install).TryGetValue(mod, out var modFile)
            && Path.Combine(Path.GetDirectoryName(modFile)!, rest) is var inMod && File.Exists(inMod))
        {
            return inMod;
        }
        throw new FileNotFoundException($"{recordPath}: not under the install or its mod's folder");
    }
}
