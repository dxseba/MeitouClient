using Meitou.Game.Ui;

namespace Meitou.RecruitMarkers;

/// <summary>
/// Draws the laid-out markers (<see cref="MarkerLayout.Drawn"/>) as pictures on the overlay's Back layer (the original's: under the HUD and the
/// windows, over the world and its name tags), each tinted with its colour and faded by its opacity, as the original's image boxes. The pictures
/// are the original's (<c>gui/gfx/recruitmarkers_icon.png</c>, <c>_trader.png</c>, <c>_leader.png</c> in its folder); a missing one is not drawn.
/// </summary>
sealed class MarkersUi(MarkerLayout layout, IReadOnlyDictionary<MarkerKind, string> pictures) : IUiExtension
{
    public string Id => "dxseba.recruitmarkers.markers";

    public void Register(UiRegistration registration) => registration.Contribute(UiSlots.Overlay, _ => Build(), order: 40);

    /// <summary>
    /// The overlay: one picture per marker.
    /// </summary>
    UiNode Build()
    {
        var drawn = layout.Drawn;

        // The markers follow the camera, so the overlay is laid out every frame while any shows.
        var root = new UiNode("recruitmarkers")
        {
            Placement = UiPlacement.Fill,
            Pickable = false,
            Animated = drawn.Count > 0,
            Layer = UiOverlayLayer.Back,
        };
        for (int i = 0; i < drawn.Count; i++)
        {
            var marker = drawn[i];
            if (!pictures.TryGetValue(marker.Kind, out string? picture)) continue;

            root.Children.Add(new UiNode("recruitmarkers-" + i, UiNodeKind.Image)
            {
                Placement = new UiPlacement(marker.Box.Width, marker.Box.Height, Left: marker.Box.X, Top: marker.Box.Y),
                Image = picture,
                Tint = marker.Colour,
                Opacity = marker.Alpha,
                Pickable = false,
            });
        }

        return root;
    }
}
