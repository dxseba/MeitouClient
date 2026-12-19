using System.Globalization;
using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;
using TaskType = Meitou.Data.Gameplay.Ai.TaskType;

namespace Meitou.SentientSands;

/// <summary>A line the server sends for <see cref="Speaker"/> (a bubble; empty text ends the "...").</summary>
public sealed record ChatLine(CharacterId Speaker, string Text) : SimCommand, IPausedCommand;

/// <summary>A server notice for the top of the screen.</summary>
public sealed record ChatNotice(string Text) : SimCommand, IPausedCommand;

/// <summary>
/// An action the server's reply carries for <see cref="Npc"/> toward the player's <see cref="Player"/> (<c>[ACTION: NAME: args]</c>);
/// <see cref="Holder"/> is the squad mate after the label's <c>&gt;</c> (none: the player's speaker).
/// </summary>
public sealed record ChatAction(CharacterId Npc, CharacterId Player, string Name, string Args) : SimCommand, IPausedCommand
{
    public CharacterId Holder { get; init; } = CharacterId.None;
}

/// <summary>The chat window opened on <see cref="Npc"/> (held while <see cref="Hold"/>), or opens the trade window with it.</summary>
public sealed record ChatTalk(CharacterId Npc, CharacterId Player, bool Hold, bool Trade) : SimCommand, IPausedCommand;

/// <summary>
/// The in-game side of the original's actions, in the serial step: bubbles and notices, recruiting, freeing a prisoner, hiring, cats and items both
/// ways, relations, an attack, first aid, travel and raids, the trade window, holding the NPC while the player talks, and the game events the
/// requests report. The chat's commands are paused commands: the server talks and deals while the game is paused, so they apply at once then
/// (docs/modding.md "Commands while paused"), as the original's plugin acts on each message when it comes.
/// </summary>
sealed partial class SentientSystem(SentientSettings settings, PopulationData population, Action<string> log) : IPausedCommandHandler, IWorldReady
{
    static readonly MethodInfo? JoinPlayer = typeof(DialogueSystem).GetMethod("JoinPlayer", BindingFlags.Static | BindingFlags.NonPublic,
        [typeof(World), typeof(PopulationData), typeof(int)]);

    /// <summary>The NPC held while the chat is open on it, the speaker it follows, and whether an order holds it (else a stop each beat).</summary>
    CharacterId _held = CharacterId.None, _heldFor = CharacterId.None;

    bool _heldByOrder;

    /// <summary>The serial step's copy for the interface.</summary>
    internal static volatile GameFacts Facts = GameFacts.Empty;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            switch (command)
            {
                case ChatLine line when line.Text.Length > 0: world.Bark(line.Speaker, line.Text); break;
                case ChatNotice notice: world.Post(notice.Text); break;
                case ChatTalk talk: Talk(world, talk); break;
                case ChatAction action: Run(world, action); break;
            }
        }
    }

    /// <summary>An import keeps the characters' server keys of the save it read (<see cref="ImportedKeys"/>).</summary>
    public void Ready(World world, bool fromSave)
    {
        if (world.Start is not { Kind: WorldStartKind.Import, SaveFolder: { } folder }) return;

        try
        {
            log($"Sentient Sands: kept the server keys of {ImportedKeys.Carry(world, folder)} imported characters");
        }
        catch (IOException e)
        {
            log("Sentient Sands: could not read the imported save's character ids: " + e.Message);
        }
    }

    public void SlowWorld(World world)
    {
        if (!world.Beat(20, 7)) return;

        Facts = FactsReader.Read(world, population);
        WatchStates(world);
        WatchNames(world);
        if (_held.IsNone || _heldByOrder || !settings.HoldInDialogue) return;

        if (world.Characters.TryResolveNext(_held, out int s) && world.Characters.Cold(s) is { InCombat: false })
            TaskStart.Stand(world.Characters, s);
    }

    void Talk(World world, ChatTalk talk)
    {
        if (talk.Trade)
        {
            if (!GameWindows.Trade(world, talk.Player, talk.Npc)) log("the trade window could not be opened (the port needs an update)");
            return;
        }

        LetGo(world);
        if (talk.Hold && settings.HoldInDialogue) Hold(world, talk.Npc, talk.Player);
    }

    /// <summary>
    /// Holds an NPC while the player talks to it: a follow order on the speaker (row 31, the player's Follow), which wins over its AI, so it stays
    /// by the speaker instead of stopping and walking on in turn. When the game refuses the order, it is stopped once a beat instead. A player
    /// character is not held.
    /// </summary>
    void Hold(World world, CharacterId npc, CharacterId speaker)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(npc, out int n) || table.Cold(n) is not { IsPlayer: false, InCombat: false }) return;

        _held = npc;
        _heldFor = speaker;
        _heldByOrder = world.CanOrder(TaskType.StayCloseToTarget, npc, speaker).Can;
        if (_heldByOrder) world.GiveOrder(npc, TaskType.StayCloseToTarget, speaker);
        else TaskStart.Stand(table, n);
    }

    /// <summary>
    /// Lets the held NPC go: while it still runs the hold's follow order, a move to where it stands replaces it, and its AI takes it back on
    /// arrival. An order since given (an action's travel or attack) is left alone.
    /// </summary>
    void LetGo(World world)
    {
        var (npc, speaker, byOrder) = (_held, _heldFor, _heldByOrder);
        (_held, _heldFor, _heldByOrder) = (CharacterId.None, CharacterId.None, false);
        var table = world.Characters;
        if (!byOrder || !table.TryResolveNext(npc, out int n) || table.Cold(n) is not { } cold) return;

        if (cold.OrderQueue.Front is { Row: TaskType.StayCloseToTarget } front && front.Target == speaker)
            world.GiveOrder(npc, TaskType.MoveCusOrdered, point: table.Next[n].Position);
    }

    void Run(World world, ChatAction a)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(a.Npc, out int n) || table.Cold(n) is not { } npc) return;

        if (RunItem(world, a, npc)) return;

        switch (a.Name)
        {
            case "JOIN_PARTY": Recruit(world, n, npc, Cats(a.Args)); break;
            case "RELEASE_PRISONER" or "RELEASE": Release(world, a.Player); break;
            case "HIRE": Hire(world, npc, a, Cats(a.Args)); break;
            case "END_HIRE" or "EXPIRE_HIRE": EndHire(world, npc); break;
            case "GIVE_CATS" or "ADD_CATS": world.Player.Money += Cats(a.Args); break;
            case "TAKE_CATS": world.Player.Money = Math.Max(0, world.Player.Money - Cats(a.Args)); break;
            case "RAISE_RELATION": Relation(world, npc, Cats(a.Args)); break;
            case "ATTACK": world.Defer(new AttackOrder([a.Npc], a.Player) { Tick = world.Tick + 1, Cause = "a chat" }); break;
            case "TRADE" or "BARTER": GameWindows.Trade(world, a.Player, a.Npc); break;
            case "FIRST_AID": world.GiveOrder(a.Npc, Data.Gameplay.Ai.TaskType.FirstAidOrder, a.Player); break;
            case "TRAVEL_TO_TARGET_TOWN" or "TRAVEL_TO_TARGET_TOWN_FAST": Travel(world, a.Npc, npc, a.Args, raid: false); break;
            case "RAID_TOWN": Travel(world, a.Npc, npc, a.Args, raid: true); break;
            default: log($"action {a.Name} is not ported"); break;
        }
    }

    internal static long Cats(string args)
    {
        string first = args.Split(':', 2)[0].Trim().TrimEnd('c', 'C').Replace(",", "");
        return long.TryParse(first, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? Math.Abs(v) : 0;
    }

    /// <summary>
    /// The original's <c>JOIN_PARTY</c> (decompile): with the fee paid, any NPC the server lets join is recruited by the game's own recruit, which
    /// asks for no dialogue line, and a slave among them is a slave no more. The port refuses only a dead NPC and the faction's head cap, where the
    /// game's recruit says "It looks like your squad is a little full." (docs/game/dialogue.md "Recruiting"). Until 2026-12-08 the port asked
    /// Meitou's debug-menu check, which also wants a dialogue line that recruits, so most NPCs said they had none (player report).
    /// </summary>
    void Recruit(World world, int n, CharacterCold npc, long fee)
    {
        if (npc.IsPlayer || JoinPlayer is null) return;

        if (RecruitRefusal(world, n, npc) is { } why)
        {
            world.Post(why);
            return;
        }

        if (world.Player.Money < fee)
        {
            world.Post("Not enough cats.");
            return;
        }

        if (JoinPlayer.Invoke(null, [world, population, n]) is not true) return;

        world.Player.Money -= fee;
        if (npc.SlaveState != 0) FixtureRegistry.ClearSlave(world, npc);
        world.Post($"{npc.Name} joined your squad.");
    }

    string? RecruitRefusal(World world, int n, CharacterCold npc)
    {
        if (!world.Characters.IsAlive(world.Characters.IdOf(n))) return $"{npc.Name} is dead";

        bool full = Simulation.Factions.SquadManagement.CappedHeads(world) >= population.Bodies.MaxFactionSize;
        return full ? "It looks like your squad is a little full." : null;
    }

    /// <summary>The player's character in a cage gets out: the cage unlocks and it is ordered out; its shackles' lock breaks (the game's DA
    /// 53).</summary>
    static void Release(World world, CharacterId prisoner)
    {
        var table = world.Characters;
        if (!table.TryResolveNext(prisoner, out int p) || table.Cold(p) is not { } c) return;

        var spot = world.Fixtures.CageSpots(table).FirstOrDefault(s => s.Occupant == prisoner);
        if (spot is not null && world.Fixtures.Find(spot.Id) is { } cage)
        {
            world.Fixtures.SetLocked(cage, false);
            world.Defer(new GetOutOrder([prisoner]) { Tick = world.Tick + 1 });
        }

        if (LockSystem.WornShackles(c) is not null || c.SlaveState != 0) FixtureRegistry.FreeSlave(world, p, c);
    }

    /// <summary>The NPC's squad follows the player on a contract (the original's <c>Blackboard::setContractJob</c>): hours after a colon, else
    /// 24.</summary>
    void Hire(World world, CharacterCold npc, ChatAction a, long fee)
    {
        if (npc.SquadId < 0 || npc.IsPlayer) return;

        var parts = a.Args.Split(':');
        float hours = parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float h) ? h : 24;
        world.Player.Money = Math.Max(0, world.Player.Money - fee);
        world.Defer(new StartContract(npc.SquadId, settings.HirePackage, hours, a.Player) { Tick = world.Tick + 1 });
    }

    static void EndHire(World world, CharacterCold npc)
    {
        if (npc.SquadId >= 0) world.Defer(new EndContract(npc.SquadId) { Tick = world.Tick + 1 });
    }

    void Relation(World world, CharacterCold npc, long by)
    {
        if (npc.Faction >= 0 && world.Player.Faction >= 0) population.Relations.Add(npc.Faction, world.Player.Faction, Math.Clamp(by, 0, 100));
    }

    /// <summary>
    /// The original gives the NPC task 53 (travel to a town) or 18 (raid a town) toward the town the args name (decompile). The port orders that
    /// row with the town when the game takes it as an order; else it holds the NPC's platoon, sends it there off screen and walks the NPC there.
    /// </summary>
    void Travel(World world, CharacterId id, CharacterCold npc, string town, bool raid)
    {
        var site = population.Sites.FirstOrDefault(s => string.Equals(s.Town.Name, town.Trim(), StringComparison.OrdinalIgnoreCase));
        if (site is null)
        {
            log($"no town named '{town}'");
            return;
        }

        var row = raid ? Data.Gameplay.Ai.TaskType.RaidTown : Data.Gameplay.Ai.TaskType.TravelToTargetTown;
        if (world.CanOrder(row, id, site: site.Town.Id).Can)
        {
            world.GiveOrder(id, row, site: site.Town.Id);
            return;
        }

        if (world.Squads.Find(npc.SquadId) is { PlatoonId: >= 0 } squad && PopulationSystem.HoldPlatoon(world, squad.PlatoonId, true))
            PopulationSystem.SendPlatoon(world, squad.PlatoonId, new System.Numerics.Vector2(site.Position.X, site.Position.Z));

        world.GiveOrder(id, Data.Gameplay.Ai.TaskType.MoveCusOrdered, point: site.Position);
    }
}
