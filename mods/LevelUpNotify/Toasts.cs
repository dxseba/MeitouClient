using System.Diagnostics;
using Meitou.Modding;

namespace Meitou.LevelUpNotify;

/// <summary>
/// The shown toasts, aged on the real clock as the original's frame timer: once a frame (<see cref="ModContext.AddFrame"/>) it takes the new level
/// ups of the running world's watch (only the selected character's when <see cref="LevelUpSettings.WholeSquad"/> is off), drops the expired and the
/// oldest past <see cref="LevelUpSettings.MaxShown"/>. <see cref="ToastUi"/> reads <see cref="Current"/> on the same (host) thread.
/// </summary>
static class Toasts
{
    public const int Slots = 64;

    sealed record Toast(string Text, long Born);

    static LevelUpSettings s_settings = new();
    static readonly List<Toast> Shown = [];
    static volatile LevelWatchSystem? s_running;
    static LevelWatchSystem? s_watch;
    static long s_lastNumber;

    /// <summary>
    /// The original's preview text (its "Show Preview" button).
    /// </summary>
    const string PreviewText = "Preview: Athletics Lv.42";

    /// <summary>
    /// A preview asked for by the Settings screen, shown at the next frame.
    /// </summary>
    static volatile bool s_preview;

    /// <summary>
    /// Asks for the preview toast; any thread.
    /// </summary>
    public static void RequestPreview() => s_preview = true;

    /// <summary>Makes the watch system of a new world, the one the toasts follow from then on.</summary>
    public static LevelWatchSystem Watch(LevelUpSettings settings) => s_running = new LevelWatchSystem(settings);

    public static void Install(ModContext context, LevelUpSettings settings)
    {
        s_settings = settings;
        context.AddFrame(Update);
    }

    static void Update(ModFrame frame)
    {
        bool remote = PortNetwork.Peer.Replica(frame);
        var watch = remote ? null : s_running;
        var rows = remote ? frame.Snapshot.Extra<LevelFeed>()?.Rows : watch?.Recent;

        long now = Stopwatch.GetTimestamp();
        TakeNew(frame, watch, rows, now);
        if (s_preview)
        {
            s_preview = false;
            Add(PreviewText, now);
        }

        Shown.RemoveAll(t => Age(t, now) >= s_settings.Duration);
    }

    static bool s_ready;

    static void TakeNew(ModFrame frame, LevelWatchSystem? watch, LevelUp[]? rows, long now)
    {
        if (rows is null)
        {
            s_ready = false;
            Shown.Clear();
            return;
        }
        if (!s_ready || !ReferenceEquals(watch, s_watch) || rows.LastOrDefault().Number < s_lastNumber)
        {
            s_ready = true;
            s_watch = watch;
            Shown.Clear();
            s_lastNumber = rows.LastOrDefault().Number;
            return;
        }

        var selected = s_settings.WholeSquad || frame.Selected.Count == 0 ? (Simulation.CharacterId?)null : frame.Selected[0];
        foreach (var level in rows)
        {
            if (level.Number <= s_lastNumber) continue;

            s_lastNumber = level.Number;
            if (s_settings.Enabled && (s_settings.WholeSquad || selected == level.Character)) Add(level.Text, now);
        }
    }

    /// <summary>
    /// Shows a toast, dropping the oldest past <see cref="LevelUpSettings.MaxShown"/>.
    /// </summary>
    static void Add(string text, long now)
    {
        Shown.Add(new(text, now));

        int max = Math.Clamp(s_settings.MaxShown, 1, Slots);
        if (Shown.Count > max) Shown.RemoveRange(0, Shown.Count - max);
    }

    static float Age(Toast toast, long now) => (float)Stopwatch.GetElapsedTime(toast.Born, now).TotalSeconds;

    /// <summary>The toasts now, oldest first, each with its fade: in over the fade, solid, out over the fade (opacity not applied).</summary>
    public static List<(float Fade, string Text)> Current()
    {
        var list = new List<(float, string)>();
        if (!s_settings.Enabled) return list;

        long now = Stopwatch.GetTimestamp();
        float fade = s_settings.FadeSeconds, life = s_settings.Duration;
        foreach (var toast in Shown)
        {
            float age = Age(toast, now);
            float ramp = age < fade ? age / fade : age > life - fade ? (life - age) / fade : 1;
            list.Add((Math.Clamp(ramp, 0, 1), toast.Text));
        }

        return list;
    }
}
