using Meitou.Data.Gameplay.Dialogue;

namespace Meitou.RecruitMarkers;

/// <summary>
/// Whether a character's dialogue can end with it joining the player (<b>Verified</b>, DLL decompile, its dialogue walk): its conversations for
/// the player talking to it (event 1) are walked line by line, at most 40 deep and 4000 lines in all. A line that passes and has the effect
/// "join squad" (3, with the edit screen, or 18, fast) makes the character recruitable; a passing line without it leads on to its children. A line
/// passes unless it is locked for the character; a conversation also needs its "is character" list empty or naming the character. The game's
/// dialogue conditions and its once-only memory are not checked (README "Missing").
/// </summary>
static class RecruitWalk
{
    /// <summary>
    /// The deepest line walked and the most lines walked in all.
    /// </summary>
    const int MaxDepth = 40, MaxLines = 4000;

    internal readonly record struct Speaker(DialogueDatabase Dialogue, string Faction, string Race)
    {
        public bool Allows(DialogueNode node) =>
            (node.MyFaction.Count == 0 || node.MyFaction.Contains(Faction))
            && (node.MyRace.Count == 0 || Dialogue.RaceMatches(Race, node.MyRace))
            && (node.MySubrace.Count == 0 || node.MySubrace.Contains(Race));
    }

    /// <summary>
    /// Whether <paramref name="set"/> lets the character of record <paramref name="record"/>, with its dialogue locks <paramref name="locks"/>, join.
    /// </summary>
    public static bool Joins(DialogueSet set, string record, IReadOnlyDictionary<string, bool>? locks, Speaker speaker)
    {
        int budget = MaxLines;
        foreach (var root in set.For(DialogueEvents.PlayerTalkToMe))
        {
            if (budget <= 0) return false;

            budget--;
            if (!RootPasses(root, record, locks) || !speaker.Allows(root)) continue;

            if (JoinsHere(root) || Below(root, 1, ref budget, speaker)) return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a conversation passes: not locked for the character, and its is-character list empty or naming it.
    /// </summary>
    static bool RootPasses(DialogueNode root, string record, IReadOnlyDictionary<string, bool>? locks)
    {
        bool locked = locks is not null && locks.TryGetValue(root.StringId, out bool own) ? own : root.Locked;
        return !locked && (root.IsCharacter.Count == 0 || root.IsCharacter.Contains(record));
    }

    /// <summary>
    /// Whether a line under <paramref name="line"/> makes the character join, within the depth and the budget.
    /// </summary>
    static bool Below(DialogueNode line, int depth, ref int budget, Speaker speaker)
    {
        if (depth > MaxDepth) return false;

        foreach (var child in line.Children)
        {
            if (budget <= 0) return false;

            budget--;
            if (!speaker.Allows(child)) continue;
            if (JoinsHere(child) || Below(child, depth + 1, ref budget, speaker)) return true;
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="line"/> has a join effect.
    /// </summary>
    static bool JoinsHere(DialogueNode line)
    {
        foreach (var effect in line.Effects)
        {
            if (effect.Action is DialogueActions.JoinSquadWithEdit or DialogueActions.JoinSquadFast) return true;
        }

        return false;
    }
}
