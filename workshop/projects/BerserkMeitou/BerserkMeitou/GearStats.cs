using Meitou.Data;
using Meitou.Data.Fcs;

namespace Meitou.BerserkMeitou;

/// <summary>
/// BERSERK's and the patch's gear at the base game's top tier. Armour copies the defence and stat fields of the base game's strongest piece for its slot (ranked by
/// Masterwork cut + blunt with Meitou's ArmourPiece.Create, 2026-11-19); BERSERK's own (cut and blunt def bonus 0.9, dexterity and damage 1.5) were far above any.
/// Its characters wear Masterwork (CHARACTER <c>armour grade</c> 5, no upgrade roll) and their weapons are made at level 100 (Meitou), as Cross makes its Meitou.
/// </summary>
static class GearStats
{
    // Base-game templates: Crab Armour 90% / 66%, Samurai Armour 81% / 62%, Samurai Legplates and Boots 81% / 62%, Samurai Helmet 90% / 63% at Masterwork.
    public const string CrabArmour = "64892-Newwworld.mod", SamuraiArmour = "2122-gamedata.base", SamuraiLegplates = "2150-gamedata.base",
        SamuraiBoots = "549-gamedata.base", SamuraiHelmet = "2145-gamedata.base";

    public static readonly string[] Templates = [CrabArmour, SamuraiArmour, SamuraiLegplates, SamuraiBoots, SamuraiHelmet];

    /// <summary>BERSERK's armours and the template each takes (coverage, meshes and names stay theirs).</summary>
    public static readonly (string Armour, string Template)[] BerserkArmours =
    [
        ("5008452-BERSERK.mod", SamuraiArmour),   // Mercenary Armour
        ("5008454-BERSERK.mod", SamuraiHelmet),   // Mercenary Helm
        ("5008457-BERSERK.mod", SamuraiBoots),    // Mercenary Spurs
        ("5008463-BERSERK.mod", CrabArmour),      // Berserk Armour
        ("5008466-BERSERK.mod", SamuraiHelmet),   // Berserk Helm
        ("5008470-BERSERK.mod", SamuraiBoots),    // Berserk Spurs
    ];

    static readonly string[] IntKeys = ["class", "material type", "level bonus", "combat attk bonus", "combat def bonus", "combat skill bonus", "unarmed bonus",
        "perception bonus", "ranged bonus"];

    static readonly string[] FloatKeys = ["cut def bonus", "blunt def bonus", "pierce def mult", "cut into stun", "hardness", "combat speed mult", "dexterity mult",
        "dodge mult", "athletics mult", "stealth mult", "ranged skill mult", "asassination mult", "damage output mult", "fist injury mult", "relative price mult"];

    /// <summary>Copies the template's defence and stat fields (and weight, when <paramref name="weight"/>) into <paramref name="r"/>.</summary>
    public static void CopyArmour(GameRecord template, FcsRecord r, bool weight = true)
    {
        foreach (var key in IntKeys)
        {
            if (template.Ints.TryGetValue(key, out int v)) r.Ints[key] = v;
        }
        foreach (var key in FloatKeys.Concat(weight ? ["weight kg"] : []))
        {
            if (template.Floats.TryGetValue(key, out float v)) r.Floats[key] = v;
        }
        if (template.Strings.TryGetValue("class name", out var className)) r.Strings["class name"] = className;
    }

    /// <summary>Masterwork armour on a character, without the chance of a higher roll (there is none above it).</summary>
    public static void Masterwork(FcsRecord character)
    {
        character.Ints["armour grade"] = 5;
        character.Ints["armour upgrade chance"] = 0;
    }

    /// <summary>The weapon makers of Guts (Master Smith: Dragon Slayer) and Lady Fernese (Sacred Forge: her rapier), and their one model each.</summary>
    public static readonly (string Maker, string Model)[] Makers =
    [
        ("5008462-BERSERK.mod", "5008461-BERSERK.mod"),
        ("5008447-BERSERK.mod", "5008448-BERSERK.mod"),
    ];

    /// <summary>A maker whose model is made at level 100 (Meitou; BERSERK's were 40).</summary>
    public static FcsRecord MeitouMaker(string maker, string model) => new FcsRecord
    {
        Type = (int)FcsRecordType.WeaponManufacturer,
        StringId = maker,
        Flags = 0x80000001,
    }.With(r => r.References["weapon models"] = [new FcsReference(model, 100, 100, 0)]);

    /// <summary>
    /// Lady Fernese's rapier as a top katana-class blade (skill category 0, like the Nodachi: cut 1.2, minimum cut 1): BERSERK's cut 0.9 was below every good katana.
    /// Its light weight, reach and indoor bonus stay.
    /// </summary>
    public static FcsRecord Rapier() => new FcsRecord
    {
        Type = (int)FcsRecordType.Weapon,
        StringId = "5008446-BERSERK.mod",
        Flags = 0x80000001,
    }.With(r =>
    {
        r.Floats["cut damage multiplier"] = 1.15f;
        r.Floats["min cut damage mult"] = 1;
        r.Floats["armour penetration"] = -0.1f;
        r.Ints["attack mod"] = 3;
        r.Ints["defence mod"] = 0;
    });

    static FcsRecord With(this FcsRecord r, Action<FcsRecord> set)
    {
        set(r);
        return r;
    }
}
