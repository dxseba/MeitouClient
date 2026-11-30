using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;

namespace Meitou.Mercenarie;

/// <summary>
/// The itinerary map's view (README "Contract board"): which part of the original's world map shows, in map points 0..1 (the game map's
/// projection). It fits the selected offer's two towns, the wheel zooms about the pointer and dragging pans, as the original's. Interface
/// thread only.
/// </summary>
sealed class BoardMap
{
    const float MinSpan = .03f, Margin = 1.7f;

    Vector2 _centre = new(.5f);
    float _span = 1;
    bool _fitted;
    UiRect _screen;

    /// <summary>Fits the view again to the next offer drawn.</summary>
    public void Reset() => _fitted = false;

    /// <summary>
    /// The map region (top left, bottom right, in map points) shown in <paramref name="screen"/>, fitted to <paramref name="from"/> and
    /// <paramref name="to"/> the first time after a <see cref="Reset"/>.
    /// </summary>
    public (Vector2 Min, Vector2 Max) View(UiRect screen, Vector2 from, Vector2 to)
    {
        _screen = screen;
        if (!_fitted)
        {
            _centre = (from + to) / 2;
            var gap = Vector2.Abs(from - to);
            _span = Math.Max(gap.X, gap.Y / Aspect) * Margin + MinSpan;
            _fitted = true;
        }

        Clamp();
        var half = new Vector2(_span, _span * Aspect) / 2;
        return (_centre - half, _centre + half);
    }

    /// <summary>A drag pans; a wheel step zooms by a fifth about the pointer.</summary>
    public void Input(UiActionContext c)
    {
        if (_screen.Width <= 0 || _screen.Height <= 0) return;

        var size = new Vector2(_span, _span * Aspect);
        if (c.Kind == UiEventKind.Drag)
        {
            _centre -= c.Delta / new Vector2(_screen.Width, _screen.Height) * size;
        }
        else if (c.Kind == UiEventKind.Wheel && c.Wheel != 0)
        {
            var at = _centre + ((c.Position - new Vector2(_screen.X, _screen.Y)) / new Vector2(_screen.Width, _screen.Height) - new Vector2(.5f)) * size;
            float span = Math.Clamp(_span * (c.Wheel > 0 ? .8f : 1.25f), MinSpan, MaxSpan);
            _centre = at + (_centre - at) * (span / _span);
            _span = span;
        }

        Clamp();
    }

    float Aspect => _screen.Width > 0 ? _screen.Height / _screen.Width : 1;

    /// <summary>The widest view that stays on the map.</summary>
    float MaxSpan => Aspect > 1 ? 1 / Aspect : 1;

    void Clamp()
    {
        _span = Math.Clamp(_span, MinSpan, MaxSpan);
        var half = new Vector2(_span, _span * Aspect) / 2;
        _centre = Vector2.Clamp(_centre, half, Vector2.One - half);
    }
}
