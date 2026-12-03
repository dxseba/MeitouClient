using Meitou.Data.Textures;
using Meitou.Game.Host.Input;
using Meitou.Modding;

namespace Meitou.LiveXpBars;

/// <summary>
/// Port of Live Xp Bars (QoL) (Workshop 3812150449, LEOPARD; licence not stated in its files): on-screen bars of the skills the shown character
/// is training right now (name, level, progress to the next level), held a few seconds after each gain and then faded, placed by dragging in a
/// setup mode (SHIFT+B). Its settings and texts show through the original's catalogues (<c>live_xp_bars</c>).
/// </summary>
public sealed class LiveXpBarsMod : IMod
{
    public void Initialize(ModContext context)
    {
        if (OriginalFolder.Find(context) is { } original) context.AddTranslations("live_xp_bars", original);

        var settings = new BarSettings();
        var group = context.AddSettings(settings);
        var tracker = new BarTracker();
        void Keep(string key, int value) => group.Settings.First(s => s.Key == key).Set(value);
        var ui = new BarsUi(tracker, settings, context.Tr, WhiteSquare(context), Keep);
        var debug = new DebugLine(context.Log);

        context.AddFrame(frame =>
        {
            tracker.Frame(frame, settings);
            if (settings.Debug) debug.Write(tracker, frame.Selected.Count);
        });
        context.AddUi(ui);
        context.AddKeyAction("setup", "Place the bars", _ => ui.ToggleSetup(), Binding.Of(Key.B).With(KeyModifiers.Shift));

        context.Log("Live Xp Bars initialized");
    }

    /// <summary>
    /// The port's white square (tinted for the fills and a flat background), drawn once into its cache folder; empty (logged) when it cannot be
    /// written.
    /// </summary>
    static string WhiteSquare(ModContext context)
    {
        try
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string folder = Path.Combine(root.Length > 0 ? root : Path.GetTempPath(), "Meitou", "mod-cache", context.Id);
            string path = Path.Combine(folder, "white-square.png");
            if (File.Exists(path)) return path;

            Directory.CreateDirectory(folder);
            PngWriter.Write(path, 4, 4, Enumerable.Repeat((byte)255, 4 * 4 * 4).ToArray());
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            context.LogError($"cannot write the white square: {e.Message}; the bars show no fill");
            return "";
        }
    }
}

/// <summary>
/// The detailed log's line (the original's): the shown character, how many are selected, setup mode and the rows, written when it changes.
/// </summary>
sealed class DebugLine(Action<string> log)
{
    /// <summary>
    /// The last line written.
    /// </summary>
    string _last = "";

    /// <summary>
    /// Writes the line when it differs from the last.
    /// </summary>
    public void Write(BarTracker tracker, int selected)
    {
        int shown = tracker.Shown ? tracker.Visible(0.004f).Count() : 0;
        string line = $"character={tracker.Character} selected={selected} setup={(tracker.Setup ? 1 : 0)} rows={tracker.Rows.Count} shown={shown}";
        if (line == _last) return;

        _last = line;
        log(line);
    }
}
