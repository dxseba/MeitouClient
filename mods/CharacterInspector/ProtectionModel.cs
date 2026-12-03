using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Weather;

namespace Meitou.CharacterInspector;

/// <summary>
/// Cut, blunt and pierce protection as fractions (1 = 100%; a part's coverage-weighted sum may pass 1).
/// </summary>
readonly record struct Resists(float Cut, float Blunt, float Pierce)
{
    /// <summary>
    /// The sum of two.
    /// </summary>
    public static Resists operator +(Resists a, Resists b) => new(a.Cut + b.Cut, a.Blunt + b.Blunt, a.Pierce + b.Pierce);

    /// <summary>
    /// Each scaled by <paramref name="factor"/>.
    /// </summary>
    public Resists Times(float factor) => new(Cut * factor, Blunt * factor, Pierce * factor);
}

/// <summary>
/// One worn piece covering a part: its name, coverage of that part (fraction) and its own protection.
/// </summary>
sealed record PieceView(string Name, float Coverage, Resists Resists);

/// <summary>
/// One body part: its name, silhouette layer ("" none), the coverage-weighted sum of its pieces' protection and the pieces.
/// </summary>
sealed record PartView(string Name, string Layer, Resists Weighted, IReadOnlyList<PieceView> Pieces);

/// <summary>
/// What the window shows for a character: its name, the parts' average protection, the parts in anatomy order and the worn environmental
/// protection (fractions, unclamped) in the fork's order: dust, acid, burn, gas, rain.
/// </summary>
sealed record CharacterView(CharacterId Id, string Name, Resists Totals, IReadOnlyList<PartView> Parts, IReadOnlyList<float> Environment);

/// <summary>
/// Builds a <see cref="CharacterView"/> as the original does (its public source, <c>ProtectionModel.cpp</c>, <c>GameProtectionAdapter.cpp</c>,
/// <c>PartLayerResolve.cpp</c>; the environment from the fork): for each anatomy part, every worn piece with coverage of it adds its cut, blunt
/// and pierce times that coverage; the totals are the parts' plain average.
/// </summary>
static class ProtectionModel
{
    /// <summary>
    /// The environmental kinds in the fork's order.
    /// </summary>
    static readonly WeatherAffecting[] EnvironmentKinds =
        [WeatherAffecting.DustStorm, WeatherAffecting.Acid, WeatherAffecting.Burning, WeatherAffecting.Gas, WeatherAffecting.Rain];

    /// <summary>
    /// The view of <paramref name="cold"/> (null: "Unknown" with no parts, as the original for no character).
    /// </summary>
    public static CharacterView Build(CharacterId id, CharacterCold? cold)
    {
        if (cold?.Medical is not { } medical)
        {
            return new CharacterView(id, cold?.Name ?? "Unknown", default, [], [0, 0, 0, 0, 0]);
        }

        var armour = cold.Fighter is { } fighter ? fighter.Armour.ToArray() : [];
        var layers = Layers(medical.Parts);
        var parts = new List<PartView>();
        for (int i = 0; i < medical.Parts.Count; i++)
        {
            parts.Add(Part(medical.Parts[i].Template, layers[i], armour));
        }

        var totals = parts.Count == 0 ? default : parts.Aggregate(default(Resists), (sum, p) => sum + p.Weighted).Times(1f / parts.Count);
        float[] environment = [.. EnvironmentKinds.Select(kind => WeatherSystem.Protection(cold, kind))];
        return new CharacterView(id, cold.Name, totals, parts, environment);
    }

    /// <summary>
    /// One part with the pieces that cover it (coverage above 0).
    /// </summary>
    static PartView Part(BodyPartTemplate template, string layer, ArmourPiece[] armour)
    {
        var pieces = new List<PieceView>();
        var weighted = default(Resists);
        foreach (var piece in armour)
        {
            float coverage = piece.Data.CoverageOf(template.StringId) / 100f;
            if (coverage <= 0)
            {
                continue;
            }

            var resists = new Resists(Normalized(piece.CutDefence), Normalized(piece.BluntDefence), Normalized(piece.PierceDefence));
            pieces.Add(new PieceView(piece.Data.Name, coverage, resists));
            weighted += resists.Times(coverage);
        }

        return new PartView(template.Name, layer, weighted, pieces);
    }

    /// <summary>
    /// A raw defence as a fraction: above 1.5 it is a percentage (pierce is a flat amount, read the same way), below 0 it is 0.
    /// </summary>
    static float Normalized(float value) => value > 1.5f ? value / 100f : Math.Max(0, value);

    /// <summary>
    /// Each part's silhouette layer: the head; a torso named as the chest or stomach by its name (a port choice, see <see cref="Layer"/>), else by
    /// hit weight, the most hit the chest and the next the stomach (ties by anatomy order); arms and legs by side, else by their name.
    /// </summary>
    static string[] Layers(IReadOnlyList<HealthPart> parts)
    {
        var torsos = Enumerable.Range(0, parts.Count)
            .Where(i => parts[i].Template.Type == BodyPartType.Torso)
            .OrderByDescending(i => parts[i].HitWeight)
            .ThenBy(i => i)
            .ToList();

        var layers = new string[parts.Count];
        for (int i = 0; i < parts.Count; i++)
        {
            layers[i] = Layer(parts[i].Template, torsos.IndexOf(i));
        }

        return layers;
    }

    /// <summary>
    /// The layer of one part (<paramref name="torsoRank"/> its rank among the torsos, -1 for a limb or the head). The original ranks torsos
    /// only; Meitou lists the stomach first, so with the base races' weights the rank put the stomach on the chest picture (seen in game).
    /// </summary>
    static string Layer(BodyPartTemplate template, int torsoRank) => template.Type switch
    {
        BodyPartType.Head => "head",
        BodyPartType.Arm or BodyPartType.Leg => Limb(template),
        _ => Torso(template.Name, torsoRank),
    };

    /// <summary>
    /// A torso's layer: chest or stomach by its name, else by its rank.
    /// </summary>
    static string Torso(string name, int torsoRank)
    {
        string named = FromName(name);
        return named is "chest" or "stomach" ? named : RankedTorso(torsoRank);
    }

    /// <summary>
    /// A torso's layer by its rank among the torsos: the most hit the chest, the next the stomach.
    /// </summary>
    static string RankedTorso(int torsoRank) => torsoRank switch
    {
        0 => "chest",
        1 => "stomach",
        _ => "",
    };

    /// <summary>
    /// An arm's or leg's layer by its side, else by its name.
    /// </summary>
    static string Limb(BodyPartTemplate template)
    {
        string limb = template.Type == BodyPartType.Arm ? "arm" : "leg";
        return template.Side switch
        {
            BodySide.Left => "left_" + limb,
            BodySide.Right => "right_" + limb,
            _ => FromName(template.Name),
        };
    }

    /// <summary>
    /// The original's name rules for a part without a side: head, stomach or belly, chest or torso, then arm or leg with left ("left", "l.")
    /// or right ("right", "r."); "" otherwise.
    /// </summary>
    static string FromName(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("head"))
        {
            return "head";
        }

        if (n.Contains("stomach") || n.Contains("belly"))
        {
            return "stomach";
        }

        if (n.Contains("chest") || n.Contains("torso"))
        {
            return "chest";
        }

        string side = n.Contains("left") || n.Contains("l.") ? "left_" : n.Contains("right") || n.Contains("r.") ? "right_" : "";
        string limb = n.Contains("arm") ? "arm" : n.Contains("leg") ? "leg" : "";
        return side.Length > 0 && limb.Length > 0 ? side + limb : "";
    }
}
