using Meitou.Simulation;
using Meitou.Simulation.Saving;

namespace Meitou.Nitoryu;

/// <summary>
/// The rank-up message (<c>[Stats] rank_up_message</c>): the highest rank each player character has been seen at while fighting with two
/// blades, kept as a character save field so a load does not announce it again. The first sighting keeps the rank silently; a rank above the
/// kept one is announced: the character says "&lt;rank&gt;." (not stage-gated), then the game's message <c>stats.rank_up</c> and, when its
/// texts are not empty, <c>stats.rank_up_opens</c>. A rank that falls never re-arms it. Serial.
/// </summary>
sealed class RankUp(NitoryuSession session)
{
    /// <summary>The save key of the highest rank seen (the port's own: the original keeps it only while the game runs).</summary>
    const string SeenKey = "nitoryu rank seen";

    readonly Dictionary<CharacterId, int> _seen = [];

    /// <summary>
    /// Checks a player character fighting with two blades at <paramref name="rank"/>; <paramref name="speech"/> says the rank's name.
    /// </summary>
    public void Check(World world, Speech speech, CharacterId id, string name, int rank)
    {
        int seen = Seen(world, id);
        if (seen >= 0 && rank <= seen) return;

        _seen[id] = rank;
        world.SaveFields.SetInt(id, CharacterSaveRecord.Stats, SeenKey, rank);
        if (seen < 0 || !session.Settings.RankUpMessage) return;

        Announce(world, speech, id, name, rank);
    }

    /// <summary>The highest rank kept for the character: this session's, else its save's; -1 for a first sighting.</summary>
    int Seen(World world, CharacterId id)
    {
        if (_seen.TryGetValue(id, out int seen)) return seen;

        seen = world.SaveFields.Int(id, CharacterSaveRecord.Stats, SeenKey) ?? -1;
        if (seen >= 0) _seen[id] = seen;
        return seen;
    }

    void Announce(World world, Speech speech, CharacterId id, string name, int rank)
    {
        var text = session.Text;
        string shown = Ranks.NameOrNumber(text, rank);
        speech.SayNow(world, id, shown + ".");
        world.Post(text.Format("stats.rank_up", "{who} has reached the rank of {rank}.", ("who", name), ("rank", shown)));

        string opens = text["stats.rank" + rank + "_opens", ""];
        string line = text["stats.rank_up_opens", "{rank} opens: {opens}."];
        if (opens.Length == 0 || line.Length == 0) return;

        world.Post(text.Format("stats.rank_up_opens", line, ("who", name), ("rank", shown), ("opens", opens)));
    }
}
