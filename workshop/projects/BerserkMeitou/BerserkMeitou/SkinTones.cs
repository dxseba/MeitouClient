using System.Text.RegularExpressions;

namespace Meitou.BerserkMeitou;

/// <summary>
/// Her race's editor limits (editor_data_Patriot.xml), which pick her look when she is made. It offers only greys for <c>Skin Tone</c>: her old body was the armour
/// texture, kept untinted, and the body she has now is tinted by the skin tone. This copy gives both genders pale, warm tones, and the female body slim (stomach,
/// waist, arms), with fuller legs and hips and a large breast size (a plain range: it scales the breast bones). Other sliders stay.
/// </summary>
static partial class SkinTones
{
    public const string FileName = "editor_data_Fernese.xml";

    const string Pale = """
           <ColourRange name="Skin Tone">
              <Colour r="255" g="246" b="242" />
              <Colour r="253" g="240" b="234" />
              <Colour r="250" g="234" b="227" />
           </ColourRange>
        """;

    // Female body ranges (min, max, mid) replacing hers, e.g. Stomach was 60..200 around 80 and Legs bulk 70..140 around 95.
    static readonly (string Name, int Min, int Max, int Mid)[] FemaleBody =
    [
        ("Breast size", 135, 150, 145),
        // Hers sat high and wide apart (height 0..140 around 125, spacing 50..125 around 125; vanilla women's mids are 100): lower and closer.
        ("Breast height", 70, 95, 85),
        ("Breast spacing", 70, 92, 82),
        ("Stomach", 60, 72, 64),
        ("Waist", 15, 45, 28),
        ("Arm bulk", 70, 88, 78),
        ("Hips", 100, 112, 106),   // hips also widen the lower abdomen (the Spine bone)
        ("Legs bulk", 92, 106, 99),   // 112..135 looked too muscular; the muscle stat thickens limbs further (CharacterShape bulk)
    ];

    public static void Write(string source, string target)
    {
        string xml = File.ReadAllText(source);
        string fixedXml = SkinToneRange().Replace(xml, Pale.Trim('\n'));
        if (fixedXml == xml) throw new InvalidOperationException($"{source}: no Skin Tone range to replace");

        int female = fixedXml.IndexOf("<Config gender=\"Female\">", StringComparison.Ordinal);
        if (female < 0) throw new InvalidOperationException($"{source}: no female section");
        string femalePart = fixedXml[female..];
        foreach (var (name, min, max, mid) in FemaleBody)
        {
            var range = new Regex($"""<Range[^>]*name="{Regex.Escape(name)}"[^>]*/>""");
            if (!range.IsMatch(femalePart)) throw new InvalidOperationException($"{source}: no female {name} range");
            femalePart = range.Replace(femalePart, $"""<Range max="{max}" min="{min}"  mid="{mid}" name="{name}"/>""", 1);
        }
        File.WriteAllText(target, fixedXml[..female] + femalePart);
    }

    [GeneratedRegex("""[ \t]*<ColourRange name="Skin Tone">.*?</ColourRange>""", RegexOptions.Singleline)]
    private static partial Regex SkinToneRange();
}
