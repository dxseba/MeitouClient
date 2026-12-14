using Meitou.Data;
using Meitou.Data.Fcs;

namespace Meitou.BerserkMeitou;

/// <summary>The records of BerserkMeitou.mod, layered over BERSERK.mod (workshop 2217031107).</summary>
static class PatchRecords
{
    public const string ModName = "BerserkMeitou";
    public const string ArmMesh = "GUTSIronArm_L.mesh", CapeMesh = "FerneseCapeLined.mesh", BerserkCapeMesh = "BERSERKCapeWhole.mesh", FerneseBodyMesh = "FerneseBody.mesh";

    const string Self = ModName + ".mod";
    const string IronArmId = "1-" + Self, FerneseArmourMatId = "3-" + Self;
    const string ArmMaterial = "5008456-BERSERK.mod";      // "Armour ARM MAT", GUTSarmDIFF.dds
    const string OldArmArmour = "5008455-BERSERK.mod";     // "Mercenary ARMour", the arm worn as clothing
    static readonly string[] GutsCharacters = ["5008458-BERSERK.mod", "5008468-BERSERK.mod"];
    const string FerneseCharacter = "5008442-BERSERK.mod", FerneseCape = "5008444-BERSERK.mod", BerserkCape = "5008471-BERSERK.mod", FerneseRace = "5008438-BERSERK.mod";

    const uint NewFlags = 0x80000002, ModifiedFlags = 0x80000001;

    /// <param name="template">A vanilla left-arm prosthetic (Skeleton Arm (left)) whose stats and icon fields are copied, each layer in load order.</param>
    /// <param name="humanSkin">The Greenlander race's skin files as the load order merges them (key: RACE filename field).</param>
    /// <param name="armourTemplate">BERSERK's Berserk Armour, whose other armour fields the Fernese armour starts from.</param>
    /// <param name="baseArmour">The base game's armours <see cref="GearStats.Templates"/> names, by string id.</param>
    public static FcsFile Build(IEnumerable<FcsRecord> template, IReadOnlyDictionary<string, string> humanSkin, FcsRecord armourTemplate,
        IReadOnlyDictionary<string, GameRecord> baseArmour)
    {
        var file = new FcsFile
        {
            FileType = FcsFileType.V16,
            Author = "MeitouClient",
            Description = "Fixes for BERSERK: Guts's iron arm as a real prosthetic, Fernese's cape lining, record cleanups.",
            NextId = 6,
        };
        file.Dependencies.Add("BERSERK.mod");

        file.Records.Add(IronArm(template));
        foreach (var id in GutsCharacters) file.Records.Add(FitIronArm(id));
        file.Records.Add(LinedCape());
        file.Records.Add(CapeDescription());
        file.Records.Add(FerneseBody(humanSkin));
        foreach (var piece in FerneseArmourPieces) file.Records.Add(FerneseArmour(armourTemplate, baseArmour[TemplateOf(piece)], piece));
        file.Records.Add(FerneseArmourMaterial());
        file.Records.Add(WearFerneseArmour());

        foreach (var (armour, armourStats) in GearStats.BerserkArmours) file.Records.Add(TopTier(armour, baseArmour[armourStats]));
        foreach (var (maker, model) in GearStats.Makers) file.Records.Add(GearStats.MeitouMaker(maker, model));
        file.Records.Add(GearStats.Rapier());

        foreach (var (material, texture) in MetalMaterials) file.Records.Add(GlossyMaterial(material, texture));
        file.Records.Add(DarkLashes());
        return file;
    }

    static FcsRecord IronArm(IEnumerable<FcsRecord> template)
    {
        var r = new FcsRecord
        {
            Type = (int)FcsRecordType.LimbReplacement,
            Name = "Guts's Iron Arm (left)",
            StringId = IronArmId,
            Flags = NewFlags,
        };
        foreach (var layer in template) CopyFields(layer, r);

        r.Strings["description"] = "A crude iron prosthetic, heavy enough to break bones. Something is loaded inside the forearm.";
        r.Filenames["mesh"] = $@".\mods\{ModName}\{ArmMesh}";
        r.Filenames["mesh female"] = $@".\mods\{ModName}\{ArmMesh}";
        r.Ints["slot"] = 50;   // left arm
        r.Ints["HP"] = 250;
        r.Ints["HP 1"] = 250;
        r.Ints["unarmed damage bonus"] = 10;
        r.Ints["unarmed damage bonus 1"] = 10;
        r.Ints["value"] = 4000;
        r.Ints["value 1"] = 12000;
        r.Floats["weight kg"] = 8;
        r.Floats["strength mult"] = 1.1f;
        r.Floats["strength mult 1"] = 1.1f;
        r.Floats["dexterity mult"] = 0.9f;
        r.Floats["dexterity mult 1"] = 0.9f;
        r.References["material"] = [new FcsReference(ArmMaterial, 0, 0, 0)];
        UseArmIconView(r);
        return r;
    }

    /// <summary>
    /// An icon camera centred on this mesh (X 1.0..2.45, Y 7.4..14.2) for its 2 x 6 cells: upright (no turn), moved by minus its centre, zoom 1.8 to fit its height.
    /// Skeleton Arm's (pitch 90, roll 90, V -11) is made for its own mesh and puts this one wholly outside the picture (checked through ItemIconStyle.Matrices).
    /// </summary>
    static void UseArmIconView(FcsRecord r)
    {
        r.Floats["icon offset H"] = -1.72f;
        r.Floats["icon offset V"] = -10.8f;
        r.Floats["icon offset pitch"] = 0;
        r.Floats["icon offset yaw"] = 90;
        r.Floats["icon offset roll"] = 0;
        r.Floats["icon zoom"] = 1.8f;
    }

    static void CopyFields(FcsRecord from, FcsRecord to)
    {
        foreach (var (k, v) in from.Bools) to.Bools[k] = v;
        foreach (var (k, v) in from.Floats) to.Floats[k] = v;
        foreach (var (k, v) in from.Ints) to.Ints[k] = v;
        foreach (var (k, v) in from.Strings) to.Strings[k] = v;
        foreach (var (k, v) in from.Filenames) to.Filenames[k] = v;
    }

    /// <summary>Takes the arm off the clothing list and fits it as a robot limb instead (CHARACTER <c>robot limbs</c>: v0 level, v1 weight).</summary>
    static FcsRecord FitIronArm(string characterId)
    {
        var r = Modify(FcsRecordType.Character, characterId);
        r.References["clothing"] = [FcsReference.Removed(OldArmArmour)];
        r.References["robot limbs"] = [new FcsReference(IronArmId, 100, 100, 0)];
        GearStats.Masterwork(r);
        return r;
    }

    static FcsRecord LinedCape()
    {
        var r = Modify(FcsRecordType.Container, FerneseCape);
        r.Filenames["mesh"] = $@".\mods\{ModName}\{CapeMesh}";
        r.Filenames["mesh female"] = $@".\mods\{ModName}\{CapeMesh}";
        return r;
    }

    static FcsRecord CapeDescription()
    {
        var r = Modify(FcsRecordType.Container, BerserkCape);
        r.Strings["description"] = "A tattered black cape, worn over the Berserker armour.";
        r.Filenames["mesh"] = $@".\mods\{ModName}\{BerserkCapeMesh}";
        r.Filenames["mesh female"] = $@".\mods\{ModName}\{BerserkCapeMesh}";
        return r;
    }

    /// <summary>
    /// Lady Fernese's race takes the Greenlander body as the load order has it (MeshEdits.FerneseBody: its female mesh with her head; its skin and normal maps; her armour becomes <see cref="FerneseArmour"/>),
    /// and the vanilla male skin instead of KenDollMen's, which BERSERK does not depend on. Her part map is painted for this body (<see cref="PartMap"/>).
    /// </summary>
    static FcsRecord FerneseBody(IReadOnlyDictionary<string, string> humanSkin)
    {
        var r = Modify(FcsRecordType.Race, FerneseRace);
        r.Filenames["female mesh"] = $@".\mods\{ModName}\{FerneseBodyMesh}";
        r.Filenames["editor limits"] = $@".\mods\{ModName}\{SkinTones.FileName}";
        r.Filenames["part map female"] = $@".\mods\{ModName}\{PartMap.FileName}";
        string[] keys = ["body mask female", "body texture female", "nm female", "nm female skinny", "nm female strong",
            "body mask male", "body texture male", "nm male", "nm male skinny", "nm male strong"];
        foreach (var key in keys)
        {
            if (humanSkin.TryGetValue(key, out var value) && value.Length > 0) r.Filenames[key] = value;
        }
        return r;
    }

    // LOCATIONAL_DAMAGE parts of the human body, as BERSERK's armours cover them: 30/31 the legs (its spurs cover only these), 28/29 the arms, 100/101 the torso.
    static readonly string[] Torso = ["28-gamedata.quack", "29-gamedata.quack", "100-gamedata.quack", "101-gamedata.quack"];
    static readonly string[] Legs = ["30-gamedata.quack", "31-gamedata.quack"];

    /// <summary>One of the pieces her armour is split into (MeshEdits.FerneseArmourPieces); the icon camera is framed on its mesh by the caller.</summary>
    public sealed record ArmourPiece(string Id, string Name, string Mesh, int Slot, int HideParts, string[] Covers, int Coverage, int Width, int Height,
        float WeightKg, string Description)
    {
        public float IconH { get; set; }
        public float IconV { get; set; }
        public float IconZoom { get; set; } = 2.7f;
    }

    public const string FerneseArmourId = "2-" + Self, FernesePantsId = "4-" + Self, FerneseBootsId = "5-" + Self;

    /// <summary>The three pieces: slots 5 body, 6 legs, 9 boots, each hiding the body it covers through her own part map (<see cref="PartMap"/>).</summary>
    public static readonly ArmourPiece[] FerneseArmourPieces =
    [
        new(FerneseArmourId, "Holy Iron Chain Knight Armour", "FerneseArmour.mesh", 5, PartMap.Torso | PartMap.Arms, Torso, 100, 4, 5, 10,
            "The white breastplate and arms of the Holy Iron Chain Knights' commander, made for Lady Farnese."),
        new(FernesePantsId, "Holy Iron Chain Knight Tassets", "FernesePants.mesh", 6, PartMap.Hips, Legs, 100, 3, 6, 5,
            "Plated tassets and the long white skirt of a Holy Iron Chain Knight."),
        new(FerneseBootsId, "Holy Iron Chain Knight Greaves", "FerneseBoots.mesh", 9, PartMap.Shins, Legs, 40, 3, 3, 3,
            "Knee-high plate greaves, gilded at the edges."),
    ];

    static string TemplateOf(ArmourPiece piece) => piece.Slot switch { 5 => GearStats.SamuraiArmour, 6 => GearStats.SamuraiLegplates, _ => GearStats.SamuraiBoots };

    /// <summary>A piece as an ARMOUR: Berserk Armour's other fields, the defence and stats of the base game's best piece for its slot (<see cref="GearStats"/>), its own weight.</summary>
    static FcsRecord FerneseArmour(FcsRecord template, GameRecord stats, ArmourPiece piece)
    {
        var r = new FcsRecord { Type = (int)FcsRecordType.Armour, Name = piece.Name, StringId = piece.Id, Flags = NewFlags };
        CopyFields(template, r);
        GearStats.CopyArmour(stats, r, weight: false);

        r.Strings["description"] = piece.Description;
        r.Filenames["mesh"] = $@".\mods\{ModName}\{piece.Mesh}";
        r.Filenames["mesh female"] = $@".\mods\{ModName}\{piece.Mesh}";
        r.Ints["slot"] = piece.Slot;
        r.Ints["hide parts"] = piece.HideParts;
        r.Ints["value"] = (int)(piece.WeightKg * 400);
        r.Ints["inventory footprint width"] = piece.Width;
        r.Ints["inventory footprint height"] = piece.Height;
        r.Bools["hide hair"] = false;
        foreach (var (key, value) in new (string, float)[]
                 {
                     ("weight kg", piece.WeightKg), ("icon offset H", piece.IconH), ("icon offset V", piece.IconV), ("icon zoom", piece.IconZoom),
                     ("icon offset pitch", 0), ("icon offset yaw", 90), ("icon offset roll", 0),
                 })
        {
            r.Floats[key] = value;
        }
        r.References["material"] = [new FcsReference(FerneseArmourMatId, 0, 0, 0)];
        r.References["part coverage"] = [.. piece.Covers.Select(c => new FcsReference(c, piece.Coverage, 100, 0))];
        return r;
    }

    /// <summary>A BERSERK armour with the defence and stats of the base game's best piece for its slot; its own weight, coverage, look and name.</summary>
    static FcsRecord TopTier(string armour, GameRecord stats)
    {
        var r = Modify(FcsRecordType.Armour, armour);
        GearStats.CopyArmour(stats, r, weight: false);
        return r;
    }

    /// <summary>Her old body texture on the armour. Its normal map is AnyNORM.dds: AnyNORMracespecial.dds has alpha below 0.6 everywhere, which a worn item clips away.</summary>
    static FcsRecord FerneseArmourMaterial()
    {
        var r = new FcsRecord { Type = (int)FcsRecordType.MaterialSpecsClothing, Name = "Fernese Armour MAT", StringId = FerneseArmourMatId, Flags = NewFlags };
        r.Filenames["texture map"] = $@".\mods\{ModName}\FerneseBODMetal.dds";
        r.Filenames["normal map"] = @".\mods\BERSERK\AnyNORM.dds";
        r.Ints["material type"] = 2;
        r.Floats["paint factor 1"] = 1;
        r.Floats["paint factor 2"] = 1;
        r.Floats["specular mult"] = 1;
        return r;
    }

    /// <summary>BERSERK's armour materials (Mercenary, Berserk Armour, Berserk Helm) and the <see cref="MetalGloss"/> copy each one takes.</summary>
    static readonly (string Material, string Texture)[] MetalMaterials =
    [
        ("5008453-BERSERK.mod", "GUTSArmourMetal.dds"),
        ("5008464-BERSERK.mod", "BerserkarmourMetal.dds"),
        ("5008467-BERSERK.mod", "BerserkhelmetMetal.dds"),
    ];

    static FcsRecord GlossyMaterial(string material, string texture)
    {
        var r = Modify(FcsRecordType.MaterialSpecsClothing, material);
        r.Filenames["texture map"] = $@".\mods\{ModName}\{texture}";
        return r;
    }

    /// <summary>Fernese Hair 1 with <see cref="LashTexture"/>'s copy, so her eyelashes are black to the tips.</summary>
    static FcsRecord DarkLashes()
    {
        var r = Modify(FcsRecordType.Attachment, "5008443-BERSERK.mod");
        r.Filenames["texture map"] = $@".\mods\{ModName}\{LashTexture.Copy}";
        r.Filenames["texture map female"] = $@".\mods\{ModName}\{LashTexture.Copy}";
        return r;
    }

    static FcsRecord WearFerneseArmour()
    {
        var r = Modify(FcsRecordType.Character, FerneseCharacter);
        r.References["clothing"] = [.. FerneseArmourPieces.Select(p => new FcsReference(p.Id, 1, 100, 0))];
        GearStats.Masterwork(r);
        return r;
    }

    static FcsRecord Modify(FcsRecordType type, string stringId) => new()
    {
        Type = (int)type,
        StringId = stringId,
        Flags = ModifiedFlags,
    };
}
