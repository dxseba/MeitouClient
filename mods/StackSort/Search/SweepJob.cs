namespace Meitou.StackSort.Search;

/// <summary>
/// One sweep of a grid, goal and budget (<see cref="TargetSweep.Run"/>): queued on the workers, or claimed and run by the first thread that
/// wants its answer; cancelled once no window shows its grid.
/// </summary>
sealed class SweepJob(PackProblem problem, bool width, SweepBudget budget, SweepWorkers workers)
{
    const int Fresh = 0, Queued = 1, Claimed = 2;

    readonly CancellationTokenSource _cancel = new();
    readonly ManualResetEventSlim _done = new();
    int _state;
    SearchResult?[]? _result;
    Exception? _error;

    public bool Cancelled => _cancel.IsCancellationRequested;

    public bool Finished => _done.IsSet;

    /// <summary>
    /// Queues the sweep on a worker; false when it was queued or claimed before.
    /// </summary>
    public bool Queue()
    {
        if (Interlocked.CompareExchange(ref _state, Queued, Fresh) != Fresh) return false;

        workers.Post(() =>
        {
            if (Claim()) Run();
        });
        return true;
    }

    /// <summary>
    /// The sweep's answer: run here when no thread claimed it yet, else waited for (the workers at normal priority meanwhile, as the waiting
    /// simulation step is). Throws when the sweep failed.
    /// </summary>
    public SearchResult?[] Result()
    {
        if (Claim()) Run();
        else Wait();

        return _error is null ? _result! : throw new InvalidOperationException(_error.Message, _error);
    }

    public void Cancel() => _cancel.Cancel();

    void Wait()
    {
        if (_done.IsSet) return;

        workers.Urgent(true);
        try
        {
            _done.Wait();
        }
        finally
        {
            workers.Urgent(false);
        }
    }

    bool Claim() =>
        Interlocked.CompareExchange(ref _state, Claimed, Fresh) == Fresh || Interlocked.CompareExchange(ref _state, Claimed, Queued) == Queued;

    void Run()
    {
        try
        {
            _result = TargetSweep.Run(problem, width, budget, workers, _cancel.Token);
        }
        catch (Exception e)
        {
            _error = e;
        }
        finally
        {
            _done.Set();
        }
    }
}
