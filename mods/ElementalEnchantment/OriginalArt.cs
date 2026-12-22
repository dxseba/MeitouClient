using Meitou.Data.Textures;
using Meitou.Modding;

namespace Meitou.ElementalEnchantment;

/// <summary>
/// The window's pictures. The original's two raw images sit beside its plugin (<c>plugin/ee_silhouette.bgra</c>, 1199 by 1312, and
/// <c>plugin/ee_elements.bgra</c>, 2172 by 724: five 434 by 724 icons, Fire, Lightning, Wind, Water, Ice), BGRA rows with no header, read
/// whole or not at all; nothing of them is shipped. The radar and the figure drawn from them are written once per look as PNG files in
/// the port's cache folder and shown by image nodes.
/// </summary>
sealed class OriginalArt
{
    public const int SilhouetteWidth = 1199, SilhouetteHeight = 1312, ElementsWidth = 2172, ElementsHeight = 724, CellWidth = 434;

    /// <summary>Bumped when the drawing changes, so stale cached pictures are not reused.</summary>
    const int Version = 1;

    readonly string _cache;
    readonly Action<string> _log;
    readonly Dictionary<string, string> _made = new(StringComparer.Ordinal);

    /// <summary>The original's figure, BGRA; null when it is not installed.</summary>
    public byte[]? Silhouette { get; }

    /// <summary>The original's icons, BGRA; null when it is not installed.</summary>
    public byte[]? Icons { get; }

    public OriginalArt(ModContext context)
    {
        _log = context.Log;
        _cache = CacheFolder(context);
        string? plugin = OriginalPlugin.Find(context) is { } dll ? Path.GetDirectoryName(dll) : null;
        Silhouette = Read(plugin, "ee_silhouette.bgra", SilhouetteWidth * SilhouetteHeight * 4, 150 * 228 * 4);
        Icons = Read(plugin, "ee_elements.bgra", ElementsWidth * ElementsHeight * 4, 80 * 400 * 4);
    }

    /// <summary>The radar picture's file for these aptitudes (in <see cref="RadarArt.Order"/>) and main element.</summary>
    public string Radar(int[] aptitudes, Element main) =>
        Made($"radar-{(int)main}-{string.Join('-', aptitudes)}-{Icons?.Length ?? 0}", () => RadarArt.Draw(aptitudes, main, Icons));

    /// <summary>The figure's file for these elements.</summary>
    public string Figure(Element main, Element second, Element ward) =>
        Made($"figure-{(int)main}-{(int)second}-{(int)ward}-{Silhouette?.Length ?? 0}",
            () => SilhouetteArt.Draw(main, second, ward, Silhouette));

    string Made(string key, Func<ArtCanvas> draw)
    {
        if (_made.TryGetValue(key, out var path)) return path;

        path = Path.Combine(_cache, $"ee-v{Version}-{key}.png");
        if (!File.Exists(path)) Write(path, draw());
        _made[key] = path;
        return path;
    }

    void Write(string path, ArtCanvas canvas)
    {
        try
        {
            string temp = path + ".tmp";
            PngWriter.Write(temp, ArtCanvas.Size, ArtCanvas.Size, canvas.Pixels);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"window picture not written ({e.Message})");
        }
    }

    byte[]? Read(string? folder, string name, int length, int compactLength)
    {
        string? path = folder is null ? null : Path.Combine(folder, name);
        try
        {
            if (path is not null && File.Exists(path))
            {
                long size = new FileInfo(path).Length;
                if (size == compactLength || size == length) return File.ReadAllBytes(path);
                _log($"Unsupported {name} size: {size}");
                return null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"{name} not read ({e.Message})");
            return null;
        }

        _log($"{name} not found beside the original's plugin: the window draws without it");
        return null;
    }

    static string CacheFolder(ModContext context)
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (root.Length == 0) root = Path.GetTempPath();

        string folder = Path.Combine(root, "Meitou", "mod-cache", context.Id);
        Directory.CreateDirectory(folder);
        return folder;
    }
}
