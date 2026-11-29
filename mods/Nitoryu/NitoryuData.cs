using Meitou.Data.Fcs;
using Meitou.Data.Ogre;
using Meitou.Modding;

namespace Meitou.Nitoryu;

/// <summary>
/// The data phase: makes the original's own clips (<c>Nitoryu_L3_male.skeleton</c> / <c>_female</c>, 67 tracks named <c>nitoryu ...</c>) playable
/// by Meitou's animation system, which the original does with its own pose engine (README "Facts"):
/// <list type="bullet">
/// <item>the original's ANIMATION_FILE <c>Nitoryu animations</c> gets the two skeletons as its <c>male animation</c> / <c>female animation</c>
/// and is linked to every RACE (<c>animation files</c>), so the tracks join each rig's clips;</item>
/// <item>each track gets an ANIMATION record of category 3 (played by name only: no selector of the game picks it), named as the track, whole
/// body for strikes, blocks, draws and specials, upper body and looping for stances and runs; the records give the tracks' lengths to the
/// game side (<see cref="PoseDriver"/>), and the pose engine (<see cref="ArmsPose"/>) samples the tracks from the rig itself.</item>
/// </list>
/// Nothing is changed without the original's data (its ANIMATION_FILE) and skeletons.
/// </summary>
static class NitoryuData
{
    /// <summary>The original's ANIMATION_FILE record.</summary>
    public const string AnimationFileId = "28-Nitoryu.mod";

    /// <summary>The prefix of the original's tracks.</summary>
    public const string ClipPrefix = "nitoryu ";

    const string MaleSkeleton = "character/meshes/male_skeleton/Nitoryu_L3_male.skeleton";
    const string FemaleSkeleton = "character/meshes/female_skeleton/Nitoryu_L3_female.skeleton";

    /// <summary>The ANIMATION category no selector takes (<c>AnimationLibrary</c>: category 3 is played by name only).</summary>
    const int ByNameOnly = 3;

    public static void Edit(ModDataContext context)
    {
        DummyTexts(context);
        if (context.Data.Find(AnimationFileId) is not { Type: FcsRecordType.AnimationFile })
        {
            context.Log("the original's data (Nitoryu.mod) is not enabled: its moves and animations are missing");
            return;
        }

        string? male = OriginalFiles.Find(context.Folder, MaleSkeleton, context.Log);
        string? female = OriginalFiles.Find(context.Folder, FemaleSkeleton, context.Log);
        if (male is null || female is null)
        {
            context.Log("the original's skeletons were not found: its own animations do not play");
            return;
        }

        var clips = ClipNames(male, context.Log);
        LinkFile(context);
        AddClips(context, clips);
        context.Log($"{clips.Count} of the original's tracks linked to {context.Data.OfType(FcsRecordType.Race).Count()} races");
    }

    #region The Pair Training Dummies' texts

    /// <summary>
    /// The pair dummies' and their researches' texts in the player's language, as the original writes them over the records when a game loads
    /// (<c>dummy.*</c> of its <c>lang</c> files): the BUILDINGs <c>19</c>, <c>18</c>, <c>17-Nitoryu.mod</c> (mkI to mkIII) get <c>dummy.nameN</c>,
    /// <c>Description</c> <c>dummy.descN</c> and <c>building group</c> <c>dummy.group</c>; the researches <c>20</c> to <c>22-Nitoryu.mod</c>
    /// <c>dummy.researchN</c>, <c>description</c> <c>dummy.research_descN</c> and <c>category</c> <c>dummy.research_category</c>. A record not
    /// loaded, or a text the files lack, is left as it is.
    /// </summary>
    static void DummyTexts(ModDataContext context)
    {
        string? ini = OriginalFiles.Find(context.Folder, "Nitoryu.ini", context.Log);
        string? english = OriginalFiles.Find(context.Folder, Path.Combine("lang", "en.ini"), context.Log);
        if (english is null) return;

        var config = NitoryuConfig.Load(context.Data, ini, _ => { });
        var text = NitoryuText.Load(Path.GetDirectoryName(english), config.Language, Localisation.Loc.Language.Code, _ => { });
        for (int n = 1; n <= 3; n++)
        {
            string tier = n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Retext(context, text, (20 - n) + "-Nitoryu.mod", "dummy.name" + tier, ("Description", "dummy.desc" + tier),
                ("building group", "dummy.group"));
            Retext(context, text, (19 + n) + "-Nitoryu.mod", "dummy.research" + tier, ("description", "dummy.research_desc" + tier),
                ("category", "dummy.research_category"));
        }
    }

    /// <summary>Gives the record <paramref name="id"/> the name <paramref name="nameKey"/> and each field its text, those the files have.</summary>
    static void Retext(ModDataContext context, NitoryuText text, string id, string nameKey, params (string Field, string Key)[] fields)
    {
        if (context.Data.Find(id) is null) return;

        var edit = context.Edit(id);
        if (text.Has(nameKey))
        {
            edit.Name = text[nameKey, edit.Name];
            edit.Flags |= 2;
        }

        foreach (var (field, key) in fields)
        {
            if (text.Has(key)) edit.Strings[field] = text[key, ""];
        }
    }

    #endregion

    /// <summary>The <c>nitoryu ...</c> track names of a skeleton file, in file order.</summary>
    static List<string> ClipNames(string path, Action<string> log)
    {
        try
        {
            var skeleton = OgreSkeletonReader.Read(File.ReadAllBytes(path));
            return [.. skeleton.Animations.Select(a => a.Name).Where(n => n.StartsWith(ClipPrefix, StringComparison.Ordinal)).Distinct()];
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log($"{Path.GetFileName(path)} not read: {e.Message}");
            return [];
        }
    }

    static void LinkFile(ModDataContext context)
    {
        var file = context.Edit(AnimationFileId);
        file.Filenames["male animation"] = ".\\" + MaleSkeleton.Replace('/', '\\');
        file.Filenames["female animation"] = ".\\" + FemaleSkeleton.Replace('/', '\\');
        foreach (var race in context.Data.OfType(FcsRecordType.Race))
        {
            var edit = context.Edit(race.StringId);
            edit.References["animation files"] = [new FcsReference(AnimationFileId, 0, 0, 0)];
        }
    }

    static void AddClips(ModDataContext context, IReadOnlyList<string> clips)
    {
        for (int i = 0; i < clips.Count; i++)
        {
            string clip = clips[i];
            bool held = IsHeld(clip);
            var record = context.Add($"{i + 1}-nitoryu-port", FcsRecordType.Animation, clip);
            record.Strings["anim name"] = clip;
            record.Strings["layer"] = held || IsUpper(clip) ? "upper" : "all";
            record.Ints["category"] = ByNameOnly;
            record.Bools["loop"] = held;
            record.Floats["play speed"] = 1;
        }
    }

    /// <summary>A track that is held while a state lasts (a stance, a run or jog hold): looping, upper body.</summary>
    public static bool IsHeld(string clip) => clip.Contains(" stance ", StringComparison.Ordinal) || clip.EndsWith(" trail", StringComparison.Ordinal);

    /// <summary>A track of the arms alone: blocks, draws, sheathes, the flick, the hit taken.</summary>
    static bool IsUpper(string clip) =>
        new[] { " block", " draw", " sheathe", "chiburi", "hit taken", "back guard" }.Any(k => clip.Contains(k, StringComparison.Ordinal));

    /// <summary>The track a technique's <c>nitoryu clip</c> names (<c>x_cut</c>: <c>nitoryu x cut</c>).</summary>
    public static string TrackOf(string clipField) => ClipPrefix + clipField.Replace('_', ' ');
}
