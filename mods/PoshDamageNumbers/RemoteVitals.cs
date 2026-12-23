using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.PoshDamageNumbers;

// Compare only the medical data replicated to this client. Never publish hidden enemy health.
static class RemoteVitals
{
    sealed class Sample
    {
        public long Tick;
        public bool Dead, Knocked;
        public int Limbs;
        public float? Restored;
        public readonly Dictionary<string, float> Flesh = [];
    }

    static readonly Dictionary<CharacterId, Sample> Previous = [];
    static long s_epoch, s_tick = -1;

    public static bool Scan(ModFrame frame, DamageSettings settings)
    {
        var snapshot = frame.Snapshot;
        bool reset = snapshot.Epoch != s_epoch || snapshot.Tick < s_tick;
        if (!reset && snapshot.Tick == s_tick) return false;
        if (reset) Previous.Clear();
        s_epoch = snapshot.Epoch;
        long before = s_tick;
        s_tick = snapshot.Tick;
        var totals = snapshot.Extra<HealTotals>();
        foreach (var actor in snapshot.Characters)
        {
            if (!settings.Enabled || actor.Body is not { } body || !Watchlist.Watches(actor.Id)) continue;
            if (!Previous.TryGetValue(actor.Id, out var sample))
                Previous[actor.Id] = sample = new Sample { Tick = -1 };
            bool known = sample.Tick >= 0 && sample.Tick == before && !sample.Dead;
            if (known && settings.ShowWords)
            {
                if (body.Dead) HitWatch.Queue.Enqueue(new WordShown(actor.Id, Word.Killed));
                else if (body.Unconscious && !sample.Knocked) HitWatch.Queue.Enqueue(new WordShown(actor.Id, Word.Knockout));
                if (actor.LimbBits != sample.Limbs)
                    for (int bit = 0; bit < 32; bit += 2)
                        if (((sample.Limbs >> bit) & 3) == 0 && ((actor.LimbBits >> bit) & 3) == 1)
                            HitWatch.Queue.Enqueue(new WordShown(actor.Id, Word.Severed));
            }
            float gained = 0;
            if (!settings.ShowHealing || actor.HealthParts.Count == 0 || !known) sample.Flesh.Clear();
            if (actor.IsPlayer && totals is not null)
            {
                float total = totals.Values.GetValueOrDefault(actor.Id);
                if (known && !body.Dead && settings.ShowHealing && sample.Restored is float prior && total > prior)
                    HitWatch.Queue.Enqueue(new HealShown(actor.Id, total - prior));
                sample.Restored = total;
                sample.Flesh.Clear();
            }
            else if (settings.ShowHealing)
            {
                sample.Restored = null;
                foreach (var part in actor.HealthParts)
                {
                    if (sample.Flesh.TryGetValue(part.Id, out float value) && sample.Limbs == actor.LimbBits)
                        gained += MathF.Max(0, part.Flesh - value);
                    sample.Flesh[part.Id] = part.Flesh;
                }
                if (!body.Dead && gained > 0) HitWatch.Queue.Enqueue(new HealShown(actor.Id, gained));
            }
            sample.Tick = s_tick;
            sample.Limbs = actor.LimbBits;
            sample.Dead = body.Dead;
            sample.Knocked = body.Unconscious;
        }
        foreach (var pair in Previous)
            if (pair.Value.Tick != s_tick) Previous.Remove(pair.Key);
        return reset;
    }
}

sealed record HealTotals(Dictionary<CharacterId, float> Values)
{
    internal const int Max = 1024;
}

sealed class HealCodec : Simulation.Network.ISnapshotExtraCodec<HealTotals>
{
    public void Write(BinaryWriter writer, HealTotals totals)
    {
        writer.Write(totals.Values.Count);
        foreach (var (id, value) in totals.Values)
        {
            PortNetwork.Peer.WriteId(writer, id);
            writer.Write(value);
        }
    }

    public HealTotals Read(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count is < 0 or > HealTotals.Max) throw new InvalidDataException();
        var values = new Dictionary<CharacterId, float>(count);
        for (int i = 0; i < count; i++)
        {
            var id = PortNetwork.Peer.ReadId(reader);
            float value = reader.ReadSingle();
            if (!float.IsFinite(value) || value < 0) throw new InvalidDataException();
            values.Add(id, value);
        }
        return new HealTotals(values);
    }
}
