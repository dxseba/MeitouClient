using System.Globalization;
using Meitou.Modding;
using Meitou.Simulation;

namespace Meitou.Kenshi200Lvl;

/// <summary>
/// Port of LVL 200 Max [1.4.2] (Kenshi 200 LVL) (Workshop 3786090885, The Anton; licence not stated in its files): skills and attributes train
/// past 101 up to a configured maximum, on a curve that eases off from the fade level, optionally for the player's characters only, with lower
/// caps for the skills that break the game's balance.
/// </summary>
public sealed class Kenshi200LvlMod : IMod
{
    public void Initialize(ModContext context)
    {
        var settings = new LevelSettings();
        var group = context.AddSettings(settings);
        var curve = new LevelCurve(LevelRules.From(settings));
        group.Changed += _ => Apply(context, settings, curve);
        context.AddSystem("curve", _ => curve, SystemAnchor.End);
        if (settings.DebugLog) context.Log(Describe(settings));

        context.Log("Kenshi 200 LVL initialized");
    }

    /// <summary>
    /// Hands the changed settings to the curve at once (the original rereads its ini once a second while the game runs).
    /// </summary>
    static void Apply(ModContext context, LevelSettings settings, LevelCurve curve)
    {
        curve.Rules = LevelRules.From(settings);
        if (settings.DebugLog) context.Log("Config updated: " + Describe(settings));
    }

    /// <summary>
    /// The settings as the original's console prints them at start.
    /// </summary>
    static string Describe(LevelSettings s) => string.Create(CultureInfo.InvariantCulture,
        $"enabled={s.Enabled} max level={s.MaxLevel:0.##} fade level={s.FadeLevel:0.##} player characters only={s.PlayerCharactersOnly}");
}
