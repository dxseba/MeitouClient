namespace Meitou.StackSort.Search;

/// <summary>
/// Scores of item orders already decoded in one search, keyed by the order's sequence of item kinds. Items of one kind (the same
/// <see cref="PackItem"/>: footprint, record group, type, function, flags) are interchangeable for the decoder and the score, so two orders that
/// differ only by swapping such items score the same. In a bag of identical stacks almost every move is such a swap; this port's choice
/// (the original's caches are left out), it changes no result: every remembered score was compared with the best when it was computed.
/// </summary>
sealed class ScoreMemo
{
    const int Slots = 256;

    readonly byte[] _kind;
    readonly int _n;
    readonly byte[][] _keys = new byte[Slots][];
    readonly long[] _scores = new long[Slots];
    readonly ulong[] _hashes = new ulong[Slots];

    /// <summary>
    /// Null when the problem has more kinds than a byte holds (then nothing is remembered).
    /// </summary>
    public static ScoreMemo? For(PackProblem problem)
    {
        var kinds = new Dictionary<PackItem, int>();
        var kind = new byte[problem.Items.Length];
        for (int i = 0; i < kind.Length; i++)
        {
            if (!kinds.TryGetValue(problem.Items[i], out int k)) kinds[problem.Items[i]] = k = kinds.Count;
            if (k > byte.MaxValue) return null;

            kind[i] = (byte)k;
        }
        return new ScoreMemo(kind);
    }

    ScoreMemo(byte[] kind) => (_kind, _n) = (kind, kind.Length);

    /// <summary>
    /// The remembered score of an order with the same kind sequence as <paramref name="order"/>.
    /// </summary>
    public bool TryGet(int[] order, out long score)
    {
        ulong hash = Hash(order);
        int slot = (int)(hash % Slots);
        score = _scores[slot];
        return _keys[slot] is { } key && _hashes[slot] == hash && Same(key, order);
    }

    /// <summary>
    /// Remembers <paramref name="score"/> for <paramref name="order"/>'s kind sequence (replacing whatever shared its slot).
    /// </summary>
    public void Add(int[] order, long score)
    {
        ulong hash = Hash(order);
        int slot = (int)(hash % Slots);
        var key = _keys[slot] ??= new byte[_n];
        for (int k = 0; k < _n; k++) key[k] = _kind[order[k]];
        (_scores[slot], _hashes[slot]) = (score, hash);
    }

    ulong Hash(int[] order)
    {
        ulong hash = 14695981039346656037UL;
        for (int k = 0; k < _n; k++) hash = (hash ^ _kind[order[k]]) * 1099511628211UL;
        return hash;
    }

    bool Same(byte[] key, int[] order)
    {
        for (int k = 0; k < _n; k++)
        {
            if (key[k] != _kind[order[k]]) return false;
        }
        return true;
    }
}
