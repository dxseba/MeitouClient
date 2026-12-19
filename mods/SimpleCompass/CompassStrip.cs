using System.Globalization;
using System.Text;

namespace Meitou.SimpleCompass;

/// <summary>
/// The full look's strip (<b>Verified</b>, DLL decompile, its update step): a ring of 24 marks, one every 15 degrees with a dash after each, the
/// eight directions bracketed ("[N]-15-30-[NE]-60-..."). The heading picks a character of the ring: between two marks it moves evenly from the
/// middle of the one before to the middle of the next. That character shows in the centre, the 48 before it to its left and the 48 after it to
/// its right, all wrapping round the ring.
/// </summary>
static class CompassStrip
{
    /// <summary>
    /// The characters shown on either side of the centre.
    /// </summary>
    public const int Side = 48;

    /// <summary>
    /// The marks round the ring.
    /// </summary>
    const int Marks = 24;

    /// <summary>
    /// The degrees between two marks.
    /// </summary>
    const float MarkDegrees = 360f / Marks;

    /// <summary>
    /// The ring's text.
    /// </summary>
    public static readonly string Ring = BuildRing();

    /// <summary>
    /// The index of each mark's middle character in <see cref="Ring"/> (a fraction for a mark of even length).
    /// </summary>
    static readonly float[] Middles = BuildMiddles();

    /// <summary>
    /// The centre character and the texts on its left and right for <paramref name="heading"/>.
    /// </summary>
    public static (string Left, string Centre, string Right) At(float heading)
    {
        int centre = CentreIndex(heading);
        return (Slice(centre - Side, Side), Ring[centre].ToString(), Slice(centre + 1, Side));
    }

    /// <summary>
    /// The ring index of the centre character: moved evenly between the middles of the marks either side of the heading.
    /// </summary>
    static int CentreIndex(float heading)
    {
        float steps = heading / MarkDegrees;
        int mark = (int)MathF.Floor(steps) % Marks;
        float from = Middles[mark];
        float to = mark + 1 < Marks ? Middles[mark + 1] : Middles[0] + Ring.Length;
        float index = from + (steps - MathF.Floor(steps)) * (to - from);
        return Wrap((int)MathF.Floor(index + 0.5f));
    }

    /// <summary>
    /// <paramref name="count"/> characters of the ring from <paramref name="start"/>, wrapping round.
    /// </summary>
    static string Slice(int start, int count)
    {
        var text = new StringBuilder(count);
        for (int i = 0; i < count; i++)
        {
            text.Append(Ring[Wrap(start + i)]);
        }

        return text.ToString();
    }

    /// <summary>
    /// <paramref name="index"/> brought into the ring.
    /// </summary>
    static int Wrap(int index) => ((index % Ring.Length) + Ring.Length) % Ring.Length;

    /// <summary>
    /// Mark <paramref name="i"/>: a bracketed direction every third, else its degrees.
    /// </summary>
    static string Mark(int i) =>
        i % 3 == 0 ? "[" + Compass.Directions[i / 3] + "]" : (i * (int)MarkDegrees).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The marks, each followed by a dash.
    /// </summary>
    static string BuildRing()
    {
        var ring = new StringBuilder();
        for (int i = 0; i < Marks; i++)
        {
            ring.Append(Mark(i)).Append('-');
        }

        return ring.ToString();
    }

    /// <summary>
    /// The index of each mark's middle character in the ring.
    /// </summary>
    static float[] BuildMiddles()
    {
        var middles = new float[Marks];
        int start = 0;
        for (int i = 0; i < Marks; i++)
        {
            int length = Mark(i).Length;
            middles[i] = start + (length - 1) / 2f;
            start += length + 1;
        }

        return middles;
    }
}
