using System.Collections.Concurrent;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;

namespace Meitou.Nitoryu;

/// <summary>
/// The original's speech lines (<c>speech.*</c>, README "How to use it"): one helper for all of them, shown only with <c>[General] env=stage</c>
/// (the shipped <c>prod</c> shows none); each character has one time of its last line, and a line comes only when its cooldown has passed
/// since then. The hooks queue a line from any step (<see cref="Queue"/>); the serial update says them (<see cref="Speak"/>), as the original
/// queues them for its main thread. Display only.
/// </summary>
sealed class Speech(NitoryuSession session)
{
    readonly ConcurrentQueue<(CharacterId Who, string Key, float Cooldown)> _queued = new();
    readonly Dictionary<CharacterId, long> _last = [];
    DialogueSystem? _dialogue;

    /// <summary>The English of each line, for a text the files lack.</summary>
    static readonly Dictionary<string, string> English = new(StringComparer.Ordinal)
    {
        ["two_blades"] = "Two blades.", ["one_blade"] = "One blade.", ["any_weapon"] = "Any weapon.", ["blades_only"] = "Blades only.",
        ["pressured"] = "Can't find an opening!", ["flow"] = "Flow.", ["mugen"] = "Mugen.", ["split"] = "Both of you.",
    };

    /// <summary>The draw's line cooldown (s): <c>two_blades</c> when a player character draws its pair.</summary>
    public const float DrawCooldown = 20;

    /// <summary>The pressured enemy's line cooldown (s).</summary>
    public const float PressureCooldown = 15;

    /// <summary>The Mugen chain's and the split's line cooldown (s).</summary>
    public const float SkillCooldown = 3;

    /// <summary>Queues <paramref name="who"/>'s line <c>speech.&lt;key&gt;</c>; nothing outside a stage build. Any thread.</summary>
    public void Queue(CharacterId who, string key, float cooldown = 0)
    {
        if (session.Config.Stage) _queued.Enqueue((who, key, cooldown));
    }

    /// <summary>Says the queued lines whose cooldown has passed (serial).</summary>
    public void Speak(World world)
    {
        if (_queued.IsEmpty) return;

        _dialogue ??= world.Systems.OfType<DialogueSystem>().FirstOrDefault();
        while (_queued.TryDequeue(out var line))
        {
            Say(world, line.Who, line.Key, line.Cooldown);
        }
    }

    void Say(World world, CharacterId who, string key, float cooldown)
    {
        long now = world.Tick;
        long wait = (long)MathF.Ceiling(cooldown / world.TickSeconds);
        if (_last.TryGetValue(who, out long last) && now - last < wait) return;

        _last[who] = now;
        _dialogue?.Say(world, who, session.Text["speech." + key, English.GetValueOrDefault(key, key)]);
    }

    /// <summary>A line that is never gated (the rank-up's own name), said at once (serial).</summary>
    public void SayNow(World world, CharacterId who, string text)
    {
        _dialogue ??= world.Systems.OfType<DialogueSystem>().FirstOrDefault();
        _dialogue?.Say(world, who, text);
    }
}
