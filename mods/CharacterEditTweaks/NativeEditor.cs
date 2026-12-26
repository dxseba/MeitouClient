using System.Reflection;
using HarmonyLib;
using Meitou.Data.Ui;
using Meitou.Modding;

namespace Meitou.CharacterEditTweaks;

sealed partial class EditorUi
{
    static EditorUi? s_ui;
    static MethodInfo? s_button, s_hit;
    static PropertyInfo? s_input, s_picker, s_editor;

    internal void InstallNative(ModContext context)
    {
        var type = AccessTools.TypeByName("Meitou.Game.Ui.Hud.MeitouCharacterEditor");
        if (type is null || AccessTools.Method(type, "Draw") is not { } draw) return;
        var canvas = draw.GetParameters()[0].ParameterType;
        s_editor = AccessTools.Property(draw.GetParameters()[1].ParameterType, "CharacterEditor");
        s_input = AccessTools.Property(canvas, "Input");
        s_picker = AccessTools.Property(type, "HasGridPicker");
        s_hit = s_input is null ? null : AccessTools.Method(s_input.PropertyType, "RegisterOverlayHitArea");
        s_button = AccessTools.Method(canvas, "ForgedButton");
        if (s_button?.GetParameters().Length is not (9 or 10) || s_hit is null || s_picker is null || s_editor is null)
        {
            context.Log("Native editor controls unavailable");
            return;
        }
        s_ui = this;
        context.Harmony.Patch(draw, postfix: new HarmonyMethod(typeof(EditorUi), nameof(NativeToolbar)));
    }

#pragma warning disable IDE1006 // Harmony arguments
    static void NativeToolbar(object __instance, bool __result, object player, object canvas, float viewportW, float viewportH, float baseScale)
    {
        if (!__result || s_ui is not { } ui || s_picker!.GetValue(__instance) is true ||
            s_editor!.GetValue(player) is not { } editor) return;
        EditorAccess.Capture(editor);
        if (EditorAccess.View() is not { Draft: { } draft } view) return;
        ui.ResetHeightOnChange(draft, view.Tab);
        float s = Math.Min(baseScale, viewportW / 1200);
        float width = 64 * s, gap = 4 * s, height = 28 * s;
        float left = viewportW * .46f - 2.5f * (width + gap);
        bool Button(int index, string label, bool disabled = false)
        {
            var r = new UiRect(left + index * (width + gap), viewportH - height - 14 * s, width, height);
            s_hit!.Invoke(s_input!.GetValue(canvas), [r]);
            object?[] args = [0x43455400UL + (uint)index, r, label, false, false, disabled, 12f, false, null];
            return s_button!.Invoke(canvas, s_button.GetParameters().Length == 10 ? [.. args, false] : args) is true;
        }

        if (Button(0, ui.Translate("Undo"), ChangeTracker.Undo.Count == 0)) Step(false);
        if (Button(1, ui.Translate("Redo"), ChangeTracker.Redo.Count == 0)) Step(true);
        if (Button(2, "Cam -")) ui.AdjustCamera(4);
        if (Button(3, "Cam +")) ui.AdjustCamera(-4);
        if (InPlay && EditorAccess.ConfirmReady && Button(4, ui.Translate("Cancel"))) Cancel();
    }
#pragma warning restore IDE1006

    string Translate(string label) => tr(label);

    void AdjustCamera(int delta)
    {
        _position = Math.Clamp(_position + delta, 0, HeightSteps * 2);
        CameraPatches.Height = (HeightSteps - _position) * HeightPerStep;
    }
}
