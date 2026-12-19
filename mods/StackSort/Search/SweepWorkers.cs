using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;

namespace Meitou.StackSort.Search;

/// <summary>
/// The background threads of every sweep, as the original's <c>num_workers</c> background packing threads: that many threads below normal
/// priority, so the game's own threads come first and the shared thread pool is never held. A sweep's refinement shares them with the
/// thread that runs it (<see cref="ForEach"/>); which thread searches a target changes no result.
/// </summary>
sealed class SweepWorkers
{
    readonly BlockingCollection<Action> _work = [];
    readonly Thread[] _threads;

    public SweepWorkers(int count)
    {
        Count = Math.Max(1, count);
        _threads = new Thread[Count];
        for (int i = 0; i < Count; i++)
        {
            _threads[i] = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = $"StackSort worker {i + 1}" };
            _threads[i].Start();
        }
    }

    /// <summary>
    /// The threads.
    /// </summary>
    public int Count { get; }

    /// <summary>
    /// Normal priority while the simulation step waits for a sweep (<paramref name="on"/>), else below normal.
    /// </summary>
    public void Urgent(bool on)
    {
        foreach (var thread in _threads) thread.Priority = on ? ThreadPriority.Normal : ThreadPriority.BelowNormal;
    }

    /// <summary>
    /// Runs <paramref name="work"/> on a worker when one is free.
    /// </summary>
    public void Post(Action work) => _work.Add(work);

    void Work()
    {
        foreach (var work in _work.GetConsumingEnumerable()) work();
    }

    /// <summary>
    /// <paramref name="body"/> for each of <paramref name="items"/>: the calling thread takes them one after another, helped by up to
    /// <paramref name="degree"/> - 1 workers that are free in time; it waits only for items a helper already took. The first exception is
    /// thrown once every taken item is done.
    /// </summary>
    public void ForEach(int[] items, int degree, Action<int> body)
    {
        var run = new Shared(items, body);
        for (int h = 1; h < Math.Min(degree, items.Length); h++) Post(run.Help);

        run.Drain();
        run.Close();
        if (run.Error is { } error) ExceptionDispatchInfo.Throw(error);
    }

    /// <summary>
    /// One <see cref="ForEach"/>: the next item, the threads still on one (the caller counts until it closes), the first error.
    /// </summary>
    sealed class Shared(int[] items, Action<int> body)
    {
        readonly object _gate = new();
        int _next = -1, _busy = 1;
        bool _closed;
        Exception? _error;

        public Exception? Error => Volatile.Read(ref _error);

        public void Drain()
        {
            for (int i = Interlocked.Increment(ref _next); i < items.Length && Error is null; i = Interlocked.Increment(ref _next))
            {
                try
                {
                    body(items[i]);
                }
                catch (Exception e)
                {
                    Interlocked.CompareExchange(ref _error, e, null);
                }
            }
        }

        /// <summary>
        /// A worker's help: nothing once the caller closed the run.
        /// </summary>
        public void Help()
        {
            lock (_gate)
            {
                if (_closed) return;

                _busy++;
            }

            try
            {
                Drain();
            }
            finally
            {
                Leave();
            }
        }

        /// <summary>
        /// The caller is done: later helpers do nothing, and it waits for the ones still on an item.
        /// </summary>
        public void Close()
        {
            lock (_gate)
            {
                _closed = true;
                _busy--;
                while (_busy > 0) Monitor.Wait(_gate);
            }
        }

        void Leave()
        {
            lock (_gate)
            {
                if (--_busy == 0) Monitor.PulseAll(_gate);
            }
        }
    }
}
