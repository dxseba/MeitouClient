using System.Globalization;
using System.Numerics;
using Meitou.Modding;

namespace Meitou.SimpleCompass;

/// <summary>
/// The compass's looks, numbered as the original's mode (a click goes to the next, after the last back to the first).
/// </summary>
enum CompassLook
{
    /// <summary>
    /// The wide strip of headings, with the number and direction under it.
    /// </summary>
    Full,

    /// <summary>
    /// "123(SE)": the look at start.
    /// </summary>
    NumberWithDirection,

    /// <summary>
    /// "SE".
    /// </summary>
    DirectionOnly,
}

/// <summary>
/// The camera's heading, read once a frame on the host's thread (<c>AddFrame</c>), and the compass's look and pointer state. The heading is the
/// camera's facing direction on the ground: 0 looking north (the world's -Z), 90 east (+X), in [0, 360).
/// </summary>
sealed class Compass
{
    /// <summary>
    /// The eight direction names, from north clockwise, each 45 degrees wide and centred on its heading.
    /// </summary>
    public static readonly string[] Directions = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];

    /// <summary>
    /// The heading at the last frame, in degrees.
    /// </summary>
    public float Heading { get; private set; }

    /// <summary>
    /// Whether the interface showed at the last frame (it is hidden on the title screen).
    /// </summary>
    public bool Visible { get; private set; }

    /// <summary>
    /// The current look; not kept across restarts, as the original's.
    /// </summary>
    public CompassLook Look { get; private set; } = CompassLook.NumberWithDirection;

    /// <summary>
    /// Whether the pointer is over the compass (its text then takes the highlight colour).
    /// </summary>
    public bool Hovered { get; set; }

    /// <summary>
    /// Reads the camera; a view straight down keeps the last heading.
    /// </summary>
    public void Frame(ModFrame frame)
    {
        Visible = frame.UiVisible;
        var look = frame.CameraTarget - frame.CameraEye;
        if (look.X * look.X + look.Z * look.Z < 1e-6f) return;

        Heading = HeadingOf(look);
    }

    /// <summary>
    /// Steps to the next look.
    /// </summary>
    public void Next() => Look = (CompassLook)(((int)Look + 1) % 3);

    /// <summary>
    /// The heading of a view direction: degrees clockwise from north, in [0, 360).
    /// </summary>
    public static float HeadingOf(Vector3 look)
    {
        float degrees = MathF.Atan2(look.X, -look.Z) * (180 / MathF.PI);
        return degrees < 0 ? degrees + 360 : degrees;
    }

    /// <summary>
    /// The direction name of <paramref name="heading"/>: north from 337.5 up to 22.5, then each name 45 degrees on.
    /// </summary>
    public static string DirectionOf(float heading) => Directions[(int)((heading + 22.5f) / 45) % Directions.Length];

    /// <summary>
    /// The number shown: the whole degrees of the heading, cut down.
    /// </summary>
    public static string NumberOf(float heading) => ((int)heading).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The button's caption for the current look; in the full look it sits on the second line, under the strip.
    /// </summary>
    public string Caption() => Look switch
    {
        CompassLook.DirectionOnly => DirectionOf(Heading),
        CompassLook.Full => "\n" + NumberOf(Heading) + "(" + DirectionOf(Heading) + ")",
        _ => NumberOf(Heading) + "(" + DirectionOf(Heading) + ")",
    };
}
