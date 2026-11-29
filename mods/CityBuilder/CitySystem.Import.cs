using System.Globalization;
using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Construction;

namespace Meitou.CityBuilder;

/// <summary>
/// A save the port has no state for (one the original made, under RE_Kenshi): the original's own state of it, <c>saves/&lt;save&gt;.txt</c> in its
/// folder (<c>KENSHI_CITY|8</c>). As the original's own import does, a sold place is open again and gets its people back once one of the
/// player's people is near (a guard post its guards); one not yet sold waits for new buyers. Read once, when the world is ready.
/// </summary>
internal sealed partial class CitySystem
{
    const string Magic = "KENSHI_CITY|8";

    /// <summary>The original's state of a sold place (City.dll: 3).</summary>
    const int OriginalSold = 3;

    /// <summary>How far (horizontally) a saved place may lie from its building's site.</summary>
    const float MatchRadius = 4;

    /// <summary>The installed original's folder, whose <c>saves</c> it reads; null when it is not installed.</summary>
    internal string? Original { get; init; }

    /// <summary>The mod's log.</summary>
    internal Action<string>? Log { get; init; }

    /// <summary>Whether the port's own state came with the save (then the original's is not read).</summary>
    bool _ownState;

    void ImportOriginal(World world)
    {
        if (_ownState || _places.Count > 0 || Original is null || world.Start.SaveFolder is not { } folder) return;

        string path = Path.Combine(Original, "saves", Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)) + ".txt");
        try
        {
            if (File.Exists(path)) Import(world, File.ReadAllLines(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log?.Invoke($"City: the original's {path} was not read: {e.Message}");
        }
    }

    void Import(World world, string[] lines)
    {
        if (lines.Length == 0 || lines[0].Trim() != Magic)
        {
            Log?.Invoke("City: the original's save is not KENSHI_CITY|8: not imported");
            return;
        }

        int came = 0, people = 0;
        foreach (string line in lines.Skip(1))
        {
            if (OriginalPlace.Parse(line) is not { } saved || Match(world, saved) is not { } site) continue;
            if (_catalog.Find(site.Record) is not { } building) continue;

            var place = new CityPlace { Site = site.Id, Record = site.Record };
            _places[site.Id] = place;
            came++;
            if (saved.State == OriginalSold && Reopen(world, place, building, saved)) people++;
            else Start(world, place, building);
        }

        if (came == 0) return;

        Log?.Invoke($"City: imported {came} places from the original's save, {people} get their people back when nearby");
        world.Post(_tr("City places came over from the original's save: ") + came.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>A sold place, open again; whether people are to come back to it.</summary>
    bool Reopen(World world, CityPlace place, CityBuilding building, OriginalPlace saved)
    {
        place.State = PlaceState.Open;
        place.Price = saved.Price;
        place.LastPaidDay = saved.LastPaidDay;
        if (building.Kind == CityKind.TradeHouse) place.Shop = CityCatalog.ShopKinds.Contains(saved.Shop) ? saved.Shop : CityCatalog.ShopKinds[0];
        if (building.Kind == CityKind.Residence)
        {
            var templates = CityCatalog.Residents(building.People);
            place.Template = templates[Rng.Int(Roll(world), templates.Length)];
        }

        if (building.Kind == CityKind.GuardPost)
        {
            place.PendingGuards = Math.Min(saved.People, building.GuardCapacity);
            return place.PendingGuards > 0;
        }

        place.Restore = true;
        return true;
    }

    /// <summary>The player's finished CITY building of the saved record nearest the saved place, not yet taken.</summary>
    BuildSite? Match(World world, OriginalPlace saved)
    {
        BuildSite? best = null;
        float bestDistance = MatchRadius * MatchRadius;
        foreach (var site in world.Buildings.All)
        {
            if (site.Parent is not null || site.Destroyed || site.Owner != world.Player.Faction || site.Record != saved.Record) continue;
            if (_places.ContainsKey(site.Id)) continue;

            float distance = Vector2.DistanceSquared(new(site.Position.X, site.Position.Z), new(saved.At.X, saved.At.Z));
            if (distance > bestDistance) continue;

            best = site;
            bestDistance = distance;
        }

        return best;
    }

    /// <summary>
    /// The people of imported sold places come back once one of the player's people is within the scan radius: the residents, the trader, the
    /// innkeeper (guards wait as hired ones, <see cref="PostGuards"/>).
    /// </summary>
    void RestorePeople(World world)
    {
        foreach (var place in _places.Values)
        {
            if (!place.Restore || _catalog.Find(place.Record) is not { } building || world.Buildings.Find(place.Site) is not { } site) continue;
            if (!PlayerNear(world, site.Position, _rules.ScanRadius)) continue;

            var squad = building.Kind switch
            {
                CityKind.Residence => MakeSquad(world, site, "home", place.Template, shop: false),
                CityKind.TradeHouse => MakeSquad(world, site, "shop", CityCatalog.Shop(building.People, place.Shop), shop: true),
                _ => MakeSquad(world, site, "inn", CityCatalog.Innkeeper, shop: true),
            };
            if (squad is null) continue;

            place.Restore = false;
            world.Post(_tr("Welcome, ") + Names(world, squad));
        }
    }
}

/// <summary>
/// A place line of the original's save, <c>P|record|x|y|z|state|hours|price|shop|...|last paid day|...|names</c> (City.dll's writer: 15 values
/// after the record, then one name per person).
/// </summary>
internal readonly record struct OriginalPlace(string Record, Vector3 At, int State, long Price, int Shop, int LastPaidDay, int People)
{
    const int Names = 17;

    public static OriginalPlace? Parse(string line)
    {
        string[] f = line.TrimEnd('\r').Split('|');
        if (f.Length < Names || f[0] != "P") return null;

        var inv = CultureInfo.InvariantCulture;
        if (!float.TryParse(f[2], NumberStyles.Float, inv, out float x) || !float.TryParse(f[3], NumberStyles.Float, inv, out float y)
            || !float.TryParse(f[4], NumberStyles.Float, inv, out float z))
            return null;

        if (!int.TryParse(f[5], inv, out int state) || !long.TryParse(f[7], inv, out long price) || !int.TryParse(f[8], inv, out int shop)
            || !int.TryParse(f[13], inv, out int paid))
            return null;

        int people = f.Skip(Names).Count(n => n.Length > 0);
        return new OriginalPlace(f[1], new Vector3(x, y, z), state, price, shop, paid, people);
    }
}
