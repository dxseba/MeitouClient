namespace Meitou.CraftASkeleton;

/// <summary>
/// What a skeleton says as it boots: the original's 72 lines (Craft a Skeleton! 0.2.0, <c>REBOOT_LINES</c>, GPL-3.0-only, quoted with credit).
/// </summary>
static class RebootLines
{
    static readonly string[] Lines =
    [
        "...Systems online.", "Boot sequence complete.", "Memory integrity... partial.", "How long was I offline?",
        "This chassis... isn't mine.", "...I remember something.", "Systems restored.", "Where is my old body?",
        "I had a name once... didn't I?", "New chassis detected.", "Motor control responding.", "Optics online.",
        "Balance systems stable.", "Power flow nominal.", "Core temperature stable.", "Diagnostics complete.",
        "Mobility restored.", "Actuators responding.", "Neural pathways... functional.", "Personality matrix stable.",
        "Memory sectors damaged.", "Memory sectors... recovering.", "There are gaps.", "Too many missing sectors.",
        "I remember voices.", "I remember heat.", "I remember sand.", "I remember metal.",
        "I remember running.", "I remember falling.", "I remember a workshop.", "I remember a door closing.",
        "Someone carried me.", "Someone removed my CPU.", "Was I salvaged?", "Was I dead?",
        "No... offline.", "That was a long shutdown.", "This body feels unfamiliar.", "The balance is different.",
        "These arms are new.", "New frame. Old thoughts.", "Different shell. Same mind?", "I can work with this.",
        "Chassis accepted.", "I suppose this is mine now.", "Who rebuilt me?", "You found my CPU?",
        "Then I owe you something.", "Do you know where you found me?", "Do you know who I was?", "I should remember more.",
        "The data is there... somewhere.", "Give it time.", "Memory reconstruction incomplete.", "Identity file corrupted.",
        "Name record unavailable.", "Previous chassis record unavailable.", "Last shutdown cause... unknown.", "Reboot successful.",
        "Operational.", "Ready.", "Standing by.", "...Let's see what I still remember.",
        "Death was less permanent than expected.", "Could have used a softer reboot.", "This will do.", "At least the legs work.",
        "Good. I still know how to stand.", "Interesting.", "Not the body I remember.", "Whoever rebuilt this did competent work.",
    ];

    /// <summary>
    /// The line for a deploy, from the tick and the chassis: the original mixes the clock (<c>GetTickCount</c>) into the pick, which a
    /// deterministic simulation cannot, so the same deploy in a replay says the same line.
    /// </summary>
    public static string Pick(long tick, int chassis)
    {
        uint mix = unchecked((uint)tick * 2654435761u ^ (uint)chassis * 2246822519u);
        return Lines[mix % (uint)Lines.Length];
    }
}
