using System.Numerics;
using System.Reflection;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;

namespace Meitou.SlaverMod;

/// <summary>
/// Enslaving and freeing. The owner walks over and puts the shackles on through the game's own <see cref="PutShacklesOrder"/> (handed a pair
/// first when it carries none; with <c>RequireShackles</c> a shackle kit, or loose shackles, of the owner or a free member nearby is used up);
/// once they are on, the target joins the slave squad as a slave of the player's faction.
/// </summary>
sealed partial class SlaverSystem
{
    static readonly MethodInfo? LeaveMethod = typeof(DialogueSystem).GetMethod("Leave", BindingFlags.Static | BindingFlags.NonPublic,
        [typeof(World), typeof(CharacterId), typeof(CharacterCold)]);

    /// <summary>
    /// Whether <paramref name="c"/> may be enslaved: alive, not the player's, down, caged or chained; another faction's slave only with stealing
    /// allowed; an animal only when allowed.
    /// </summary>
    bool Enslaveable(CharacterCold c, bool alive)
    {
        if (!alive || c.Medical is { Dead: true } || c.IsPlayer) return false;
        if (SquadRegistry.IsAnimal(c) && !settings.AnimalSlaves) return false;
        if (c.SlaveState == 1 && !settings.AllowStealingSlaves) return false;

        return c.IsImprisoned || c.Medical is { Incapacitated: true } || LockSystem.Chained(c) || LockSystem.WornShackles(c) is not null;
    }

    void Begin(World world, EnslaveOrder order)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(order.Target, out int t) || table.Cold(t) is not { } target || !Enslaveable(target, table.Next[t].Alive))
        {
            world.Post("Cannot enslave: must be unconscious, chained or caged");
            return;
        }

        if (!table.TryResolveNext(order.Owner, out int o) || table.Cold(o) is not { IsPlayer: true } owner || PlayerSlave(owner)) return;

        if (world.Players.Of(owner.Faction) is not { } clan ||
            SquadManagement.CappedHeads(world, clan) >= SquadManagement.HeadCap(world, clan, population.Bodies.MaxFactionSize))
        {
            world.Post("Cannot recruit: faction size limit reached.");
            return;
        }
        if (_state.Pending.ContainsKey(Lasting(world, order.Target))) return;
        bool worn = LockSystem.WornShackles(target) is not null;
        var carried = LockSystem.CarriedShackles(owner);
        if (!worn && carried is not null && Simulation.Items.InventoryCommands.SectionClosedFor(target, carried.EquipmentSection, carried))
        {
            world.Post("Cannot enslave: replace the carried shackles with a compatible pair");
            return;
        }
        var pay = settings.RequireShackles ? FindKit(world, o) : null;
        if (settings.RequireShackles && pay is null)
        {
            world.Post("Cannot enslave: no shackle kit: buy one from a slave trader");
            return;
        }

        Simulation.Items.ItemInstance? added = null;
        if (!worn && carried is null)
        {
            if (!settings.GiveShackles && !settings.RequireShackles) return;
            foreach (string record in new[] { settings.ShackleItem, settings.ShackleItemAlt }.Distinct())
            {
                if (string.IsNullOrWhiteSpace(record) || population.Items.Create(record) is not { Lock: not null } item
                    || Simulation.Items.InventoryCommands.SectionClosedFor(target, item.EquipmentSection, item)) continue;
                item.Lock.Locked = false;
                if (owner.Inventory?.Add(item) != true) continue;
                added = item;
                break;
            }
            if (added is null)
            {
                world.Post("Cannot enslave: no space or no compatible shackles");
                return;
            }
        }
        if (pay is not null && !pay())
        {
            if (added is not null) owner.Inventory!.Remove(added);
            return;
        }

        ulong lasting = Lasting(world, order.Target);
        _state.Pending[lasting] = (Lasting(world, order.Owner), world.Tick + (long)(120 / world.TickSeconds));
        if (!worn) world.Defer(new PutShacklesOrder([order.Owner], order.Target) { Seat = order.Seat, Tick = world.Tick + 1 });
    }

    // Resolve payment before generating shackles, consume the kit only after the pair fits.
    Func<bool>? FindKit(World world, int owner)
    {
        var table = world.Characters;
        for (int i = 0; i < table.Next.Length; i++)
        {
            if (table.Cold(i) is not { IsPlayer: true, Inventory: { } inv } m || PlayerSlave(m)) continue;
            if (m.Faction != table.Cold(owner)?.Faction) continue;
            if (i != owner && Distance(world, i, owner) > settings.SupervisionRange) continue;

            if (LockSystem.CarriedShackles(m) is not null) return static () => true;
            if (inv.All().FirstOrDefault(it => it.Record == settings.ShackleKitItem) is { } kit) return () => inv.RemoveOne(kit);
        }

        return null;
    }

    /// <summary>The enslavements under way: shackles on means enslaved; past the time limit they are dropped.</summary>
    void FinishPending(World world)
    {
        foreach (var (target, (owner, until)) in _state.Pending.ToList())
        {
            if (!Resolve(world, target, out int t, out var c) || world.Tick > until)
            {
                _state.Pending.Remove(target);
                continue;
            }

            if (LockSystem.WornShackles(c) is null) continue;

            _state.Pending.Remove(target);
            Enslave(world, t, c, target, Resolve(world, owner, out int o, out _) ? world.Characters.IdOf(o) : CharacterId.None);
        }
    }

    void Enslave(World world, int slot, CharacterCold c, ulong lasting, CharacterId owner)
    {
        bool prisoner = c.IsImprisoned || LockSystem.Chained(c);
        bool recaptured = _state.Runaways.TryGetValue(lasting, out var ran);
        string origin = recaptured && ran!.Origin.Length > 0 ? ran.Origin : FactionId(c.Faction);
        if (!world.Characters.TryResolveNext(owner, out int o) || world.Characters.Cold(o) is not { IsPlayer: true } actor
            || c.IsPlayer || !MakeSlave(world, slot, c, lasting, StartSubmission(c, prisoner, lasting), origin, actor.Faction)) return;

        if (!owner.IsNone) Say(world, owner, recaptured ? "RecaptureMaster" : "EnslaveMaster");
        if (c.Medical is not { Incapacitated: true }) Say(world, world.Characters.IdOf(slot), "EnslaveSlave");

        world.Post($"{c.Name} is now a slave of your faction.");
    }

    /// <summary>
    /// The character joins the slave squad (the recruit path, <c>PopulationSystem.JoinPlayerSquad</c>) and becomes a slave of the player's
    /// faction obeying that squad. False when the game refuses it (the squad or faction caps).
    /// </summary>
    bool MakeSlave(World world, int slot, CharacterCold c, ulong lasting, float submission, string origin, int? ownerFaction = null)
    {
        int owner = ownerFaction ?? world.Player.Faction;
        if (world.Players.Of(owner) is not { } clan || spawner is null) return false;
        if (SquadManagement.CappedHeads(world, clan) >= SquadManagement.HeadCap(world, clan, population.Bodies.MaxFactionSize))
        {
            world.Post("Cannot recruit: faction size limit reached.");
            return false;
        }
        if (SlaveSquad(world, slot, owner) is not { } squad) return false;

        if (!(c.IsImprisoned ? JoinPrisoner(world, slot, c, squad) : spawner.JoinPlayerSquad(world, world.Characters.IdOf(slot), squad.Id)))
        {
            world.Post($"The game refused to recruit {c.Name}");
            return false;
        }

        FixtureRegistry.Enslave(world, c, squad.Faction, squad.Id);
        _state.Slaves[lasting] = new SlaveRecord { Submission = submission, Origin = origin };
        _state.Runaways.Remove(lasting);
        _state.Rebels.Remove(lasting);
        return true;
    }

    // JoinPlayerSquad excludes prisoners. Use the same transfer after checking the other conditions, keeping the cage occupied.
    static readonly MethodInfo? JoinMethod = typeof(DialogueSystem).GetMethod("Join", BindingFlags.Static | BindingFlags.NonPublic,
        [typeof(World), typeof(PopulationData), typeof(int), typeof(Squad), typeof(int)]);

    bool JoinPrisoner(World world, int slot, CharacterCold c, Squad squad)
    {
        if (JoinMethod is null || world.Characters.Phase == TablePhase.Parallel || c.IsPlayer || c.DiedTick >= 0
            || world.Players.Of(squad.Faction) is not { } faction || !SquadManagement.PlayerSquads(world, faction).Contains(squad)
            || squad.Members.Count >= SquadManagement.SquadSizeCap(world, population.Bodies.MaxSquadSize)) return false;
        if (!squad.Uncounted && SquadManagement.CappedHeads(world, faction) >= SquadManagement.HeadCap(world, faction, population.Bodies.MaxFactionSize))
            return false;

        JoinMethod.Invoke(null, [world, population, slot, squad, faction.Index]);
        return true;
    }

    float StartSubmission(CharacterCold c, bool prisoner, ulong lasting)
    {
        if (_state.Runaways.TryGetValue(lasting, out var ran)) return Math.Max(0, ran.Submission - settings.EscapeRecapturePenalty);

        float start = Race(c).Start ?? settings.SubmissionStart;
        return Math.Clamp(start + (prisoner ? settings.SubmissionPrisonerBonus : 0), 0, 100);
    }

    /// <summary>The player's squad named after the setting with room, else a new one of that name where the slave lies.</summary>
    Squad? SlaveSquad(World world, int slot, int owner)
    {
        if (world.Players.Of(owner) is not { } clan) return null;
        int max = SquadManagement.SquadSizeCap(world, population.Bodies.MaxSquadSize);
        var squad = SquadManagement.PlayerSquads(world, clan).FirstOrDefault(s => s.Name == settings.SquadName && s.Members.Count < max);
        if (squad is not null) return squad;

        var relations = population.Relations;
        string faction = relations.Contains(owner) ? relations.Factions[owner].Name : "Nameless";
        squad = SquadManagement.NewSquad(world, clan, population.Db, world.Characters.Next[slot].Position, faction);
        squad.Name = settings.SquadName;
        return squad;
    }

    /// <summary>
    /// Freeing: the shackles' lock breaks and the slave state goes (the game's DA 53); with kits one kit goes back to the owner; one at or above
    /// the stay submission stays in the player's faction, the others leave for the faction they were taken from (the escape faction when unknown).
    /// </summary>
    void Free(World world, int slot, CharacterCold c, ulong lasting, CharacterId owner)
    {
        var record = _state.Slaves.GetValueOrDefault(lasting);
        _state.Slaves.Remove(lasting);
        FixtureRegistry.FreeSlave(world, slot, c);
        Say(world, owner, "FreeMaster");
        if (settings.RequireShackles) GiveKit(world, owner);

        if (record is not null && record.Submission >= settings.FreeStayMinSubmission)
        {
            Say(world, world.Characters.IdOf(slot), "FreeSlaveStays");
            world.Post($"{c.Name} was freed and stays in your faction ({record.Submission:0}).");
            return;
        }

        Say(world, world.Characters.IdOf(slot), "FreeSlave");
        world.Post($"{c.Name} was freed and goes back to {FactionName(record?.Origin ?? "")}.");
        GoHome(world, slot, c, record?.Origin ?? "");
    }

    void GiveKit(World world, CharacterId owner)
    {
        if (world.Characters.TryResolveNext(owner, out int o) && world.Characters.Cold(o)?.Inventory is { } inv
            && population.Items.Create(settings.ShackleKitItem) is { } kit)
            inv.Add(kit);
    }

    string FactionName(string id) => population.Relations.IndexOf(id) is int f and >= 0 ? population.Relations.Factions[f].Name : "their own";

    /// <summary>
    /// The character leaves the player for a new squad of <paramref name="origin"/> (the escape faction when unknown) where it stands.
    /// </summary>
    bool GoHome(World world, int slot, CharacterCold c, string origin)
    {
        int faction = population.Relations.IndexOf(origin);
        if (faction < 0 || world.Players.Of(faction) != null) faction = population.Relations.IndexOf(settings.EscapeFaction);
        if (faction < 0 || world.Players.Of(faction) != null) faction = population.Relations.IndexOf("51707-rebirth.mod");
        if (faction < 0 || world.Players.Of(faction) != null || LeaveMethod is null) return false;
        JoinNpcSquad(world, slot, c, faction, NewNpcSquad(world, slot, faction, FreedTemplate));
        return true;
    }

    Squad NewNpcSquad(World world, int slot, int faction, string template)
    {
        var at = world.Characters.Next[slot].Position;
        var squad = new Squad
        {
            Id = world.Squads.NextId(), TemplateId = template, Faction = faction, Town = HomeTown(at, faction), Position = at,
            HomeCentre = new(at.X, at.Z), HomeRadius = 2000,
        };
        world.Squads.Add(squad);
        return squad;
    }

    /// <summary>
    /// The new squad's town: the nearest placed town of <paramref name="faction"/>, else the nearest of any (the original makes its faction's nearest
    /// town the freed squad's home). Meitou's save writes an NPC squad only with a town or a platoon of its own: one without was gone after a load.
    /// </summary>
    int HomeTown(Vector3 at, int faction)
    {
        int own = -1, any = -1;
        float ownD = float.MaxValue, anyD = float.MaxValue;
        var sites = population.Sites;
        for (int i = 0; i < sites.Count; i++)
        {
            if (sites[i].Town.Type is TownType.NestMarker or TownType.Null) continue;

            float d = Vector3.DistanceSquared(at, sites[i].Position);
            if (d < anyD) (any, anyD) = (i, d);
            if (d < ownD && SiteFaction(sites[i].Index) == faction) (own, ownD) = (i, d);
        }

        return own >= 0 ? own : any;
    }

    int SiteFaction(int site) => site < population.SiteFactions.Count ? population.SiteFactions[site] : -1;

    /// <summary>
    /// The character leaves the player's squad for an NPC squad of <paramref name="faction"/> (as the game's own squad split does).
    /// </summary>
    void JoinNpcSquad(World world, int slot, CharacterCold c, int faction, Squad squad)
    {
        if (LeaveMethod is null) return;

        var me = world.Characters.IdOf(slot);
        LeaveMethod.Invoke(null, [world, me, c]);
        foreach (var seat in world.Players.Seats) seat.Selection.Remove(me);
        c.Save = null;   // out of the player's platoon file: kept, the next save wrote the character there and it loaded as the player's
        c.IsPlayer = false;
        c.Faction = faction;
        c.Ai = null;
        c.Role = (int)(squad.Leader.IsNone ? SquadRole.Leader : SquadRole.Squad1);
        c.SquadId = squad.Id;
        squad.Members.Add(me);
        if (squad.Leader.IsNone) squad.Leader = me;
    }

    /// <summary>The original's <c>FreedSquadTemplate</c> / <c>EscapeSquadTemplate</c> default: "UC escaped slave".</summary>
    const string FreedTemplate = "54294-rebirth.mod";
}
