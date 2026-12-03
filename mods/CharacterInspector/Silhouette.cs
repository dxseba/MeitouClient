using Meitou.Data.Textures;

namespace Meitou.CharacterInspector;

/// <summary>
/// The original's body pictures in its <c>gui/silhouette</c> folder: per layer a fill per band (<c>body_&lt;layer&gt;_&lt;band&gt;.png</c>, grey
/// for a part the anatomy lacks) and a highlight (<c>_hl</c>), and <c>body_hitmap.png</c>, whose red channel holds the layer under each pixel
/// (1 head, 2 chest, 3 stomach, 4 left arm, 5 right arm, 6 left leg, 7 right leg; alpha below 0.05 is nothing).
/// </summary>
sealed class Silhouette
{
    /// <summary>
    /// The layers in the original's order, each a hit map id less one.
    /// </summary>
    public static readonly string[] Layers = ["head", "chest", "stomach", "left_arm", "right_arm", "left_leg", "right_leg"];

    /// <summary>
    /// The pictures' folder, or null without the original.
    /// </summary>
    readonly string? _folder;

    /// <summary>
    /// The hit map once read off the UI thread, or null.
    /// </summary>
    volatile RgbaImage? _hitmap;

    /// <summary>
    /// Starts reading the hit map from the original's folder; <paramref name="log"/> gets a failure.
    /// </summary>
    public Silhouette(string? original, Action<string> log)
    {
        _folder = original is null ? null : Path.Combine(original, "gui", "silhouette");
        if (_folder is not null && Directory.Exists(_folder))
        {
            Task.Run(() => ReadHitmap(log));
        }
        else
        {
            _folder = null;
        }
    }

    /// <summary>
    /// Whether the pictures are there.
    /// </summary>
    public bool Available => _folder is not null;

    /// <summary>
    /// The full path of <c>body_&lt;layer&gt;_&lt;suffix&gt;.png</c>.
    /// </summary>
    public string Picture(string layer, string suffix) => Path.Combine(_folder ?? "", $"body_{layer}_{suffix}.png");

    /// <summary>
    /// The layer under a point given as fractions of the picture (0..1), or "" (none, or the hit map not read).
    /// </summary>
    public string LayerAt(float u, float v)
    {
        if (_hitmap is not { } map || u < 0 || v < 0 || u > 1 || v > 1)
        {
            return "";
        }

        var (r, _, _, a) = map[(int)(u * (map.Width - 1)), (int)(v * (map.Height - 1))];
        return a < 0.05f * 255 || r < 1 || r > Layers.Length ? "" : Layers[r - 1];
    }

    /// <summary>
    /// Reads the hit map (logged when it fails).
    /// </summary>
    void ReadHitmap(Action<string> log)
    {
        try
        {
            _hitmap = TextureLoader.LoadFile(Path.Combine(_folder!, "body_hitmap.png"), allMips: false).Levels[0];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or InvalidDataException)
        {
            log($"body_hitmap.png not read: {e.Message}");
        }
    }
}
