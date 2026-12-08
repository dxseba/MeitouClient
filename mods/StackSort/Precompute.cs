using System.Collections.Concurrent;
using Meitou.Simulation;
using Meitou.StackSort.Search;

namespace Meitou.StackSort;

/// <summary>
/// The search's results per grid, goal and budget (a pure function of them, so a cached or background-computed result is the one a press would
/// compute), and the background precompute for the open windows (StackSort.md "Precompute"): once an open window's grid has stayed unchanged
/// for <c>mutation_debounce_ms</c>, at most <c>resnapshots_per_frame</c> grids per step are copied (merged first on a copy with Merge stacks)
/// and swept on the <c>num_workers</c> background threads (<see cref="SweepWorkers"/>). A press runs a sweep no worker took yet itself and
/// waits for one still running, so when it ran never changes a layout. A sweep is cancelled when its window closes, or when the window's grid
/// changed and the new grid's sweeps started without it (moving stacks in a bag of like stacks leaves the problem, so its sweep, unchanged).
/// </summary>
static class Precompute
{
    const int CacheSize = 32;

    /// <summary>
    /// The open windows' grids, by character and bag, with the host's clock when the strip was last built (host thread writes; the simulation
    /// only reads it to choose what to precompute, never for a layout).
    /// </summary>
    public static readonly ConcurrentDictionary<(CharacterId Character, bool Bag), long> Open = new();

    /// <summary>
    /// The open windows whose grid needs no step to start its precompute: started, or showing a cycle (simulation writes, host reads).
    /// </summary>
    static readonly ConcurrentDictionary<(CharacterId, bool), bool> Settled = new();

    static readonly Lock Gate = new();
    static readonly Dictionary<string, SweepJob> Cache = [];
    static readonly Queue<string> Age = new();
    static SweepWorkers? s_workers;

    /// <summary>
    /// The host's view of the clock (host thread): the last tick a strip saw, when it changed, and when a watch step was last asked for.
    /// </summary>
    static long s_tick = -1, s_tickSince, s_asked;

    /// <summary>
    /// The watched grids (simulation thread): what they held and for which goal, since when (the host's clock), the sweeps started for it, and
    /// those started for what the window held before (kept until this grid's sweeps start, in case it needs them too).
    /// </summary>
    static readonly Dictionary<(CharacterId, bool), Watch> Watched = [];

    sealed class Watch(GridMark mark, Goal goal, long since, List<string> stale)
    {
        public GridMark Mark { get; } = mark;
        public Goal Goal { get; } = goal;
        public long Since { get; } = since;
        public List<string> Started { get; } = [];
        public List<string> Stale { get; } = stale;
    }

    /// <summary>
    /// The sweep of <paramref name="problem"/>: from the cache, waiting for a running one, or computed now (on this thread, the workers helping).
    /// </summary>
    public static SearchResult?[] Sweep(PackProblem problem, bool width, SweepBudget budget) => Job(problem, width, budget).Result();

    /// <summary>
    /// Whether the strip of <paramref name="key"/> should ask for a watch step (<see cref="StackSortWatch"/>), host thread: while the clock
    /// stands (paused, when the simulation runs only for commands) and the grid's precompute has not started, at most once per
    /// <c>mutation_debounce_ms</c>. Running, every step watches.
    /// </summary>
    public static bool WantsStep((CharacterId, bool) key, long tick, long now)
    {
        if (tick != s_tick)
        {
            (s_tick, s_tickSince) = (tick, now);
            return false;
        }

        long every = Math.Max(StackSortMod.Original.DebounceMs, 50);
        if (now - s_tickSince < 100 || Settled.ContainsKey(key) || now - s_asked < every) return false;

        s_asked = now;
        return true;
    }

    static SweepWorkers Workers(int count)
    {
        lock (Gate)
        {
            return s_workers ??= new SweepWorkers(count);
        }
    }

    static string Key(PackProblem problem, bool width, SweepBudget budget) => $"{(width ? 'W' : 'H')}|{budget.Key()}|{problem.Key()}";

    /// <summary>
    /// The cached sweep of <paramref name="problem"/>, or a new one (not yet run) in the cache.
    /// </summary>
    static SweepJob Job(PackProblem problem, bool width, SweepBudget budget, string? known = null)
    {
        string key = known ?? Key(problem, width, budget);
        var workers = Workers(budget.Workers);
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var job) && !job.Cancelled) return job;

            job = new SweepJob(problem, width, budget, workers);
            if (!Cache.ContainsKey(key)) Age.Enqueue(key);
            Cache[key] = job;
            while (Age.Count > CacheSize) Cache.Remove(Age.Dequeue());

            return job;
        }
    }

    /// <summary>
    /// One simulation step: forgets windows not drawn for two seconds (cancelling their sweeps), and starts the sweeps of open windows' grids
    /// that have stayed unchanged long enough (a read of the inventories; they are copied before anything is merged).
    /// </summary>
    public static void Step(World world, ItemFacts facts)
    {
        int left = StackSortMod.Original.ResnapshotsPerStep;
        long now = Environment.TickCount64;
        foreach (var (key, seen) in Open.OrderBy(o => o.Key.Character.Slot).ThenBy(o => o.Key.Bag))
        {
            if (now - seen > 2000)
            {
                Open.TryRemove(key, out _);
                Forget(key);
                continue;
            }

            if (Look(world, facts, key, now, left > 0)) left--;
        }
    }

    /// <summary>
    /// Stops watching a closed window's grid, cancelling its sweeps.
    /// </summary>
    static void Forget((CharacterId, bool) key)
    {
        Settled.TryRemove(key, out _);
        if (Watched.Remove(key, out var watch)) Cancel([.. watch.Started, .. watch.Stale]);
    }

    /// <summary>
    /// Cancels a watch's sweeps of what its window held before.
    /// </summary>
    static void Retire(Watch watch)
    {
        Cancel(watch.Stale);
        watch.Stale.Clear();
    }

    /// <summary>
    /// Cancels the unfinished <paramref name="sweeps"/> no watched grid started (finished ones stay cached, for an undo back to that grid).
    /// </summary>
    static void Cancel(List<string> sweeps)
    {
        foreach (string sweep in sweeps)
        {
            if (Watched.Values.Any(w => w.Started.Contains(sweep))) continue;

            lock (Gate)
            {
                if (!Cache.TryGetValue(sweep, out var job) || job.Finished) continue;

                Cache.Remove(sweep);
                job.Cancel();
            }
        }
    }

    /// <summary>
    /// Watches one window's grid; true when it started a sweep. Only a grid that held for <c>mutation_debounce_ms</c> is copied and searched.
    /// </summary>
    static bool Look(World world, ItemFacts facts, (CharacterId Character, bool Bag) key, long now, bool may)
    {
        var watch = Watched.GetValueOrDefault(key);
        if (LayoutCycle.Watchable(world, key.Character, key.Bag) is not { } inventory)
        {
            if (watch is not null) Retire(watch);

            Settled[key] = true;
            return false;
        }

        var goal = LayoutCycle.Current;
        if (watch is null || watch.Goal != goal || !watch.Mark.Matches(inventory, key.Bag))
        {
            Settled.TryRemove(key, out _);
            List<string> stale = watch is null ? [] : [.. watch.Stale, .. watch.Started];
            Watched[key] = new Watch(GridMark.Of(Packer.Grids(inventory, key.Bag)), goal, now, stale);
            return false;
        }

        if (watch.Started.Count > 0 || !may || now - watch.Since < StackSortMod.Original.DebounceMs) return false;
        if (LayoutCycle.Problems(world, key.Character, key.Bag, facts) is not { } problems) return false;

        return Begin(watch, problems, goal == Goal.Width, key);
    }

    static bool Begin(Watch watch, List<PackProblem> problems, bool width, (CharacterId, bool) key)
    {
        var budget = StackSortMod.Original.Budget;
        bool started = false;
        foreach (var problem in problems)
        {
            string sweep = Key(problem, width, budget);
            started |= Job(problem, width, budget, sweep).Queue();
            watch.Started.Add(sweep);
        }

        Retire(watch);
        Settled[key] = true;
        return started;
    }
}
