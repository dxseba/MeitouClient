using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace Meitou.CombatLevels;

/// <summary>
/// The box behind a level (<b>Verified</b>, the original's <c>boxShow</c> and <c>gui/fonts/CombatLevel_box.xml</c>): with Box style Framed the
/// original's 16 by 16 picture (<c>gui/fonts/CombatLevel_box.png</c> in its folder) in nine pieces, 3-pixel corners kept and the edges and middle
/// stretched, so its lines stay one pixel wide; with Game, or without the picture, the game's <c>Kenshi_GenericTextBoxFlatSmallSkin</c>. Box
/// opacity fades it. The room round the text grows with the text: Box padding x text height / 16 pixels, all of it at the sides plus 4, half of it
/// above and below plus 3.
/// </summary>
sealed class LevelBoxes(LevelSettings settings, string? picture)
{
    /// <summary>
    /// The picture's corner size and the size of its stretched middle, pixels.
    /// </summary>
    const float Corner = 3, Middle = 10;

    /// <summary>
    /// The game's label box style's key.
    /// </summary>
    string _skin = "";

    /// <summary>
    /// Registers the game's label box style.
    /// </summary>
    public void Register(UiRegistration registration) =>
        _skin = registration.RegisterStyle("box", new UiStyle { Skin = "Kenshi_GenericTextBoxFlatSmallSkin" });

    /// <summary>
    /// The room between a text <paramref name="textHeight"/> pixels high and its box's edge: (sides, top and bottom).
    /// </summary>
    public (int X, int Y) Pads(float textHeight)
    {
        int room = settings.BackgroundPadding * (int)textHeight / 16;
        return (4 + room, 3 + room / 2);
    }

    /// <summary>
    /// A box at <paramref name="box"/> (screen pixels) in the chosen style.
    /// </summary>
    public void Add(UiNode root, string id, UiRect box)
    {
        float alpha = Math.Clamp(settings.BackgroundAlpha, 1, 100) / 100f;
        if (settings.BackgroundStyle == LevelSettings.StyleFramed && picture is not null) AddFramed(root, id, box, alpha, picture);
        else root.Children.Add(new UiNode(id, UiNodeKind.Panel) { Placement = Place(box), Style = _skin, Opacity = alpha, Pickable = false });
    }

    /// <summary>
    /// The framed box: the picture's nine pieces.
    /// </summary>
    static void AddFramed(UiNode root, string id, UiRect box, float alpha, string picture)
    {
        float inner = Math.Max(0, box.Width - 2 * Corner), tall = Math.Max(0, box.Height - 2 * Corner);
        float right = box.X + box.Width - Corner, bottom = box.Y + box.Height - Corner;
        float[] xs = [box.X, box.X + Corner, right], ys = [box.Y, box.Y + Corner, bottom];
        float[] widths = [Corner, inner, Corner], heights = [Corner, tall, Corner];
        float[] cells = [0, Corner, Corner + Middle], sizes = [Corner, Middle, Corner];
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                root.Children.Add(new UiNode($"{id}-{row}{column}", UiNodeKind.Image)
                {
                    Placement = Place(new UiRect(xs[column], ys[row], widths[column], heights[row])),
                    Image = picture,
                    ImageCrop = UiImageCrop.Pixels(cells[column], cells[row], sizes[column], sizes[row]),
                    Opacity = alpha,
                    Pickable = false,
                });
            }
        }
    }

    /// <summary>
    /// A placement of <paramref name="box"/>.
    /// </summary>
    static UiPlacement Place(UiRect box) => new(box.Width, box.Height, Left: box.X, Top: box.Y);
}
