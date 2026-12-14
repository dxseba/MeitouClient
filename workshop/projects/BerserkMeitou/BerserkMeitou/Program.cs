using Meitou.BerserkMeitou;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Ogre;

// Builds mods/BerserkMeitou in the Kenshi install from the user's own BERSERK workshop copy. Nothing from either is in this repo.
const string BerserkWorkshopId = "2217031107";

if (GameInstall.Locate() is not { } install)
{
    Console.Error.WriteLine("Kenshi install not found (set KENSHI_PATH or meitou.local.json).");
    return 1;
}

string berserk = args.Length > 0 ? args[0] : Path.Combine(install.WorkshopDirectory ?? "", BerserkWorkshopId);
string output = args.Length > 1 ? args[1] : Path.Combine(install.ModsDirectory, PatchRecords.ModName);
if (!File.Exists(Path.Combine(berserk, "BERSERK.mod")))
{
    Console.Error.WriteLine($"BERSERK.mod not found in {berserk}; pass its folder as the first argument.");
    return 1;
}
Directory.CreateDirectory(output);

var skeleton = OgreSkeletonReader.ReadFile(Path.Combine(install.DataDirectory, "character", "meshes", "male_skeleton", "male_skeleton.skeleton"));
OgreMesh Mesh(string name) => OgreMeshReader.Read(File.ReadAllBytes(Path.Combine(berserk, name)));

var arm = MeshEdits.IronArm(Mesh("GUTSArm.mesh"), Mesh("GUTS.mesh"), skeleton);
SimpleMeshWriter.WriteFile(arm, Path.Combine(output, PatchRecords.ArmMesh));
Console.WriteLine($"{PatchRecords.ArmMesh}: cuff of {arm.SubMeshes[1].Indices.Count / 3} triangles");

var cape = MeshEdits.CapeWithLining(Mesh("FerneseCape.mesh"));
SimpleMeshWriter.WriteFile(cape, Path.Combine(output, PatchRecords.CapeMesh));
Console.WriteLine($"{PatchRecords.CapeMesh}: lining of {cape.SubMeshes[1].Indices.Count / 3} triangles");

var berserkCape = Mesh("BERSERKCape.mesh");
var wholeCape = MeshEdits.CapeWithoutHole(berserkCape);
SimpleMeshWriter.WriteFile(wholeCape, Path.Combine(output, PatchRecords.BerserkCapeMesh));
Console.WriteLine($"{PatchRecords.BerserkCapeMesh}: hole closed with {MeshEdits.FilledTriangles(berserkCape, wholeCape)} triangles");

var fernese = Mesh("FerneseHerself.mesh");
var femaleSkeleton = OgreSkeletonReader.ReadFile(Path.Combine(install.DataDirectory, "character", "meshes", "female_skeleton", "female_skeleton.skeleton"));
var (armourBody, armourPants, armourBoots) = MeshEdits.FerneseArmourPieces(fernese, femaleSkeleton);
foreach (var (piece, mesh) in PatchRecords.FerneseArmourPieces.Zip([armourBody, armourPants, armourBoots]))
{
    SimpleMeshWriter.WriteFile(mesh, Path.Combine(output, piece.Mesh));
    (piece.IconH, piece.IconV, piece.IconZoom) = IconFraming.Centred(mesh, piece.Width, piece.Height);
    Console.WriteLine($"{piece.Mesh}: {mesh.SubMeshes[0].Indices.Count / 3} triangles, icon H {piece.IconH:F2} V {piece.IconV:F2} zoom {piece.IconZoom:F2}");
}

// The Greenlander race as the whole load order merges it: other mods may give it their own body mesh and skin (BerserkMeitou loads after them).
var merged = GameDatabase.Load(LoadOrder.FromInstall(install));
var greenlander = merged.Find("17-gamedata.quack") ?? throw new InvalidOperationException("no Greenlander race");
string[] skinKeys = ["female mesh", "body mask female", "body texture female", "nm female", "nm female skinny", "nm female strong",
    "body mask male", "body texture male", "nm male", "nm male skinny", "nm male strong"];
var humanSkin = skinKeys.ToDictionary(k => k, k => greenlander.GetPath(k));
Console.WriteLine($"Greenlander body: {humanSkin["female mesh"]}, {humanSkin["body texture female"]}");
var vanillaFemale = OgreMeshReader.Read(File.ReadAllBytes(ModFiles.Resolve(install, humanSkin["female mesh"])));
var ferneseBody = MeshEdits.FerneseBody(vanillaFemale, fernese);
SimpleMeshWriter.WriteFile(ferneseBody, Path.Combine(output, PatchRecords.FerneseBodyMesh));
Console.WriteLine($"{PatchRecords.FerneseBodyMesh}: {ferneseBody.SubMeshes[0].Vertices.Count} vertices");
MetalGloss.Write(berserk, output);
LashTexture.Write(berserk, output);
PartMap.Write(ferneseBody, femaleSkeleton, Path.Combine(output, PartMap.FileName));

SkinTones.Write(Path.Combine(berserk, "editor_data_Patriot.xml"), Path.Combine(output, SkinTones.FileName));
Console.WriteLine($"{SkinTones.FileName}: light warm skin tones");

var newworld = FcsReader.ReadFile(Path.Combine(install.DataDirectory, "Newwworld.mod"));
var gamedata = FcsReader.ReadFile(Path.Combine(install.DataDirectory, "gamedata.base"));
var rebirth = FcsReader.ReadFile(Path.Combine(install.DataDirectory, "rebirth.mod"));
// Skeleton Arm (left) as merged: rebirth.mod sets its 2 x 6 footprint (the limb slot's size; a 4 x 1 one is not drawn there) and its icon view.
var template = new[] { newworld, rebirth }.SelectMany(f => f.Records.Where(r => r.StringId == "95747-Newwworld.mod")).ToList();

var berserkMod = FcsReader.ReadFile(Path.Combine(berserk, "BERSERK.mod"));
var berserkArmour = berserkMod.Records.First(r => r.StringId == "5008463-BERSERK.mod");   // Berserk Armour
var baseGame = GameDatabase.Load(LoadOrder.BaseGame(install));
var baseArmour = GearStats.Templates.ToDictionary(id => id, id => baseGame.Find(id) ?? throw new InvalidOperationException($"base game has no {id}"));
var mod = PatchRecords.Build(template, humanSkin, berserkArmour, baseArmour);
FcsWriter.WriteFile(mod, Path.Combine(output, PatchRecords.ModName + ".mod"));
Console.WriteLine($"{PatchRecords.ModName}.mod: {mod.Records.Count} records -> {output}");
return 0;
