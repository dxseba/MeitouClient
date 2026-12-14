using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using Meitou.Game.Ui;

namespace Meitou.Mercenarie;

/// <summary>
/// The original's interface art, read from its installed folder (<c>gui/gfx</c>, nothing shipped): the <c>Board77*</c> skins of
/// <c>MercenarieBoard77.xml</c> (nine-slice parts of <c>MercenarieNegotiationPlate74.png</c>), drawn as cropped image nodes the way MyGUI lays
/// out a skin's parts in a widget of another size, and the board's pictures (map, city markers, icon atlases).
/// </summary>
sealed class BoardArt
{
    const string SkinFile = "MercenarieBoard77.xml";

    /// <summary>The contract icons atlas: eight 96-pixel cells (escort 1, caravan 2, expedition 3, bounty 4, mail 5, danger 7).</summary>
    public const string ContractIcons = "ContractIconsV6.png";

    /// <summary>The guild menu icons atlas: cells 434 wide at x 434 i, y 135, 454 tall (0 house, 1 scroll, 2 building, 3 group, 4 coins).</summary>
    public const string MenuIcons = "GuildMenuIcons.png";

    readonly string _folder;
    readonly Dictionary<string, Skin> _skins;

    BoardArt(string folder, Dictionary<string, Skin> skins) => (_folder, _skins) = (folder, skins);

    /// <summary>One part of a skin: its type (SubSkin or TileRect), its place in the skin's reference size, its alignment and texture region.</summary>
    sealed record Part(bool Tiled, Vector4 Place, string Align, Vector4 Region);

    sealed record Skin(string Texture, Vector2 Size, Part[] Parts);

    /// <summary>The art under <paramref name="originalFolder"/>; null when the original or its skin file is missing.</summary>
    public static BoardArt? Load(string? originalFolder)
    {
        string? folder = originalFolder is null ? null : System.IO.Path.Combine(originalFolder, "gui", "gfx");
        if (folder is null || !File.Exists(System.IO.Path.Combine(folder, SkinFile))) return null;

        try
        {
            return new BoardArt(folder, ReadSkins(System.IO.Path.Combine(folder, SkinFile)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Xml.XmlException or FormatException)
        {
            return null;
        }
    }

    /// <summary>The full path of the original's picture <paramref name="file"/>.</summary>
    public string Path(string file) => System.IO.Path.Combine(_folder, file);

    /// <summary>Adds the parts of <paramref name="skin"/> sized <paramref name="width"/> by <paramref name="height"/> to <paramref name="node"/>.</summary>
    public void Paint(UiNode node, string skin, float width, float height)
    {
        if (!_skins.TryGetValue(skin, out var s)) return;

        string texture = Path(s.Texture);
        foreach (var part in s.Parts)
        {
            var (x, w) = Axis(part.Place.X, part.Place.Z, s.Size.X, width, part.Align, "Left", "Right", "HStretch");
            var (y, h) = Axis(part.Place.Y, part.Place.W, s.Size.Y, height, part.Align, "Top", "Bottom", "VStretch");
            if (w <= 0 || h <= 0) continue;

            if (part.Tiled) Tile(node, texture, part.Region, x, y, w, h);
            else node.Children.Add(Piece(node.Id + "-sk" + node.Children.Count, texture, part.Region, x, y, w, h));
        }
    }

    /// <summary>An image of the cell <paramref name="cell"/> of an atlas (<see cref="ContractIcons"/> or <see cref="MenuIcons"/>).</summary>
    public UiNode Icon(string id, string atlas, int cell, UiPlacement placement, Vector4? tint = null)
    {
        var region = atlas == MenuIcons ? new Vector4(434 * cell, 135, 434, 454) : new Vector4(96 * cell, 0, 96, 96);
        return new UiNode(id, UiNodeKind.Image)
        {
            Placement = placement,
            Image = Path(atlas),
            ImageCrop = UiImageCrop.Pixels(region.X, region.Y, region.Z, region.W),
            Tint = tint,
        };
    }

    /// <summary>
    /// A part's offset and length along one axis of a widget <paramref name="size"/> long, for a part at <paramref name="offset"/> of
    /// <paramref name="length"/> in a skin <paramref name="reference"/> long: kept to the near side, moved with the far one, or stretched.
    /// </summary>
    static (float Offset, float Length) Axis(float offset, float length, float reference, float size, string align, string near, string far,
        string stretch)
    {
        float grow = size - reference;
        bool stretched = align.Contains(stretch, StringComparison.Ordinal) || align.Split(' ').Contains("Stretch");
        if (stretched) return (offset, length + grow);
        if (align.Contains(far, StringComparison.Ordinal)) return (offset + grow, length);
        if (align.Contains(near, StringComparison.Ordinal)) return (offset, length);

        return (offset + grow / 2, length);
    }

    /// <summary>The texture region repeated at its own size over the part (MyGUI's TileRect), the last row and column cut.</summary>
    static void Tile(UiNode node, string texture, Vector4 region, float x, float y, float w, float h)
    {
        for (float ty = 0; ty < h; ty += region.W)
        {
            for (float tx = 0; tx < w; tx += region.Z)
            {
                float cw = Math.Min(region.Z, w - tx), ch = Math.Min(region.W, h - ty);
                var cut = new Vector4(region.X, region.Y, cw, ch);
                node.Children.Add(Piece(node.Id + "-sk" + node.Children.Count, texture, cut, x + tx, y + ty, cw, ch));
            }
        }
    }

    static UiNode Piece(string id, string texture, Vector4 region, float x, float y, float w, float h) => new(id, UiNodeKind.Image)
    {
        Placement = new(w, h, Left: x, Top: y),
        Image = texture,
        ImageCrop = UiImageCrop.Pixels(region.X, region.Y, region.Z, region.W),
    };

    /// <summary>The ResourceSkin resources of the file with their SubSkin and TileRect parts (each part's normal state).</summary>
    static Dictionary<string, Skin> ReadSkins(string path)
    {
        var skins = new Dictionary<string, Skin>(StringComparer.Ordinal);
        foreach (var resource in XDocument.Load(path).Descendants("Resource"))
        {
            if ((string?)resource.Attribute("type") != "ResourceSkin" || (string?)resource.Attribute("name") is not { } name) continue;

            var size = Numbers((string?)resource.Attribute("size") ?? "0 0");
            var parts = resource.Elements("BasisSkin").Select(PartOf).OfType<Part>().ToArray();
            skins[name] = new Skin((string?)resource.Attribute("texture") ?? "", new(size[0], size[1]), parts);
        }

        return skins;
    }

    static Part? PartOf(XElement basis)
    {
        string type = (string?)basis.Attribute("type") ?? "";
        var normal = basis.Elements("State").FirstOrDefault(s => (string?)s.Attribute("name") == "normal");
        if (type is not ("SubSkin" or "TileRect") || (string?)normal?.Attribute("offset") is not { } region) return null;

        var place = Numbers((string?)basis.Attribute("offset") ?? "0 0 0 0");
        var cut = Numbers(region);
        return new Part(type == "TileRect", new(place[0], place[1], place[2], place[3]), (string?)basis.Attribute("align") ?? "",
            new(cut[0], cut[1], cut[2], cut[3]));
    }

    static float[] Numbers(string text) =>
        [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n => float.Parse(n, CultureInfo.InvariantCulture))];
}
