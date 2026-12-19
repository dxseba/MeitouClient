using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Data.Ui;
using Meitou.Modding;

namespace Meitou.QuickStartSelect;

sealed partial class StartWindow
{
    static StartWindow? s_window;
    static MethodInfo? s_button;
    Dictionary<string, StartInfo> _byId = [];
    string[] _nativeRaces = [];

    internal void InstallNative(ModContext context)
    {
        var type = AccessTools.TypeByName("Meitou.Game.Title.MeitouNewGameDialog");
        if (type is null || AccessTools.Method(type, "DrawStartsColumn") is not { } draw ||
            AccessTools.Method(type, "FilterStarts") is not { } filter || AccessTools.Field(type, "_filtered") is null) return;
        s_button = AccessTools.Method(draw.GetParameters()[0].ParameterType, "ForgedButton");
        if (s_button?.GetParameters().Length != 9) return;
        foreach (var start in starts) _byId[start.Start.Id] = start;
        _nativeRaces = starts.SelectMany(x => x.Races).Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
        s_window = this;
        context.Harmony.Patch(draw, prefix: new HarmonyMethod(typeof(StartWindow), nameof(Toolbar)));
        context.Harmony.Patch(filter, postfix: new HarmonyMethod(typeof(StartWindow), nameof(SortRows)));
    }

    bool Enabled => settings.Enabled;
    string OrderCaption(bool difficulty) =>
        difficulty == settings.ByDifficulty ? settings.SortDesc ? " -" : " +" : "";

    static void Toolbar(object canvas, ref UiRect r, float s)
    {
        if (s_window is not { Enabled: true } window) return;
        var bar = r with { Height = 26 * s };
        r = r with { Y = r.Y + 30 * s, Height = r.Height - 30 * s };
        float third = bar.Width / 3;
        bool Button(int n, string text)
        {
            var box = bar with { X = bar.X + n * third, Width = third - 3 * s };
            return s_button!.Invoke(canvas, [0x51535310UL + (uint)n, box, text, false, false, false, 11f, false, text]) is true;
        }
        if (Button(0, "Name" + window.OrderCaption(false))) window.SortBy("By name");
        if (Button(1, "Difficulty" + window.OrderCaption(true))) window.SortBy("By difficulty");
        if (Button(2, window._race ?? "All races"))
        {
            int next = Array.IndexOf(window._nativeRaces, window._race) + 1;
            window._race = next < window._nativeRaces.Length ? window._nativeRaces[next] : null;
        }
    }

    // Keep indices into the game's unmodified list so keyboard navigation and selection agree.
#pragma warning disable IDE1006
    static void SortRows(IReadOnlyList<NewGameStart> starts, List<int> ____filtered)
    {
        if (s_window is not { Enabled: true } window) return;
        if (window._race is { } race)
            ____filtered.RemoveAll(i => i < 0 || window._byId.GetValueOrDefault(starts[i].Id)?.Races.Contains(race) != true);
        ____filtered.Sort((a, b) => a < 0 || b < 0 ? a.CompareTo(b) : window.Compare(starts[a], starts[b]));
    }
#pragma warning restore IDE1006

    int Compare(NewGameStart a, NewGameStart b)
    {
        var left = _byId.GetValueOrDefault(a.Id);
        var right = _byId.GetValueOrDefault(b.Id);
        int order = settings.ByDifficulty ? (left?.Rank ?? int.MaxValue).CompareTo(right?.Rank ?? int.MaxValue) : 0;
        if (order == 0) order = StringComparer.CurrentCultureIgnoreCase.Compare(left?.Name ?? a.Name, right?.Name ?? b.Name);
        if (order == 0) order = string.CompareOrdinal(a.Id, b.Id);
        return settings.SortDesc ? -order : order;
    }
}
