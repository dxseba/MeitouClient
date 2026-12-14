using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace Meitou.UniversalAnimationPatcher;

/// <summary>
/// The patch (README "Rules"): the Greenlander's <c>animation files</c> whose ANIMATION_FILE has a male or female animation are the packs; each
/// RACE a mod defined, not named by any ANIMAL_CHARACTER's <c>race</c>, gets the packs it lacks, with the Greenlander's reference values. A
/// <c>single gender</c> race gets only the packs with a male animation.
/// </summary>
static class AnimationPatch
{
    /// <summary>
    /// The Greenlander RACE and the list the packs are in.
    /// </summary>
    const string Greenlander = "17-gamedata.quack", Packs = "animation files";

    /// <summary>
    /// One pack: its ANIMATION_FILE, the Greenlander's reference values and whether it has a male animation.
    /// </summary>
    sealed record Pack(string Id, ReferenceValues Values, bool Male);

    public static void Apply(ModDataContext context)
    {
        var data = context.Data;
        if (data.Find(Greenlander) is not { Type: FcsRecordType.Race } greenlander)
        {
            context.LogError("Greenlander missing from the merged data; no race patched");
            return;
        }

        var packs = PacksOf(data, greenlander);
        var animals = AnimalRaces(data);
        int races = 0, pairs = 0;
        foreach (var race in ModdedRaces(data, animals))
        {
            int added = Patch(context, race, packs);
            races += added > 0 ? 1 : 0;
            pairs += added;
        }

        context.Log($"Greenlander packs={packs.Count}, animal races={animals.Count}, patched races={races}, race/pack pairs added={pairs}");
    }

    /// <summary>
    /// The Greenlander's packs in its list order: those naming an ANIMATION_FILE with a male or female animation.
    /// </summary>
    static List<Pack> PacksOf(GameDatabase data, GameRecord greenlander)
    {
        var packs = new List<Pack>();
        foreach (var reference in greenlander.GetReferences(Packs))
        {
            if (data.Find(reference.TargetStringId) is not { Type: FcsRecordType.AnimationFile } file) continue;

            bool male = file.GetPath("male animation").Length > 0;
            if (male || file.GetPath("female animation").Length > 0) packs.Add(new Pack(reference.TargetStringId, reference.Values, male));
        }

        return packs;
    }

    /// <summary>
    /// The races some ANIMAL_CHARACTER names in its <c>race</c> list.
    /// </summary>
    static HashSet<string> AnimalRaces(GameDatabase data) =>
        data.OfType(FcsRecordType.AnimalCharacter).SelectMany(a => a.GetReferences("race")).Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// The races a mod defined (not one of the game's own data files), animals left out, in id order.
    /// </summary>
    static IEnumerable<GameRecord> ModdedRaces(GameDatabase data, HashSet<string> animals) =>
        data.OfType(FcsRecordType.Race).Where(r => !LoadOrder.BaseFiles.Contains(r.DefinedBy) && !animals.Contains(r.StringId))
            .OrderBy(r => r.StringId, StringComparer.Ordinal);

    /// <summary>
    /// Adds to <paramref name="race"/> the packs it lacks (with a male animation only, for a single-gender race); returns how many.
    /// </summary>
    static int Patch(ModDataContext context, GameRecord race, List<Pack> packs)
    {
        bool single = race.GetBool("single gender");
        var has = race.GetReferences(Packs).Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
        var missing = packs.Where(p => (!single || p.Male) && !has.Contains(p.Id)).ToList();
        if (missing.Count == 0) return 0;

        var change = context.Edit(race.StringId);
        change.References[Packs] = [.. missing.Select(p => new FcsReference(p.Id, p.Values.Value0, p.Values.Value1, p.Values.Value2))];
        return missing.Count;
    }
}
