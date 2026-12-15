#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Screens.Full;

public static class PhotoMode
{
    private const float SliderStepsPerScale = 20f;

    private const int ShiftMultiplier = 4;

    public static int SliderMoves { get; private set; }

    public static void Tick()
    {
        if (ScreenTracker.CurrentId != ScreenTracker.PhotoId) return;
        if (!MenuNavigator.AnyMenuKey()) return;
        var ctx = MenuModel.Build(ScreenTracker.PhotoId);
        if (ctx?.Bmm == null) return;

        GameObject cur = null;
        try { cur = ctx.Bmm.caseChangeNow; } catch { }
        var sw = ItemReader.Switch(cur);
        if (sw != null && HandleSwitch(ctx, cur, sw)) return;
        MenuInput.Handle(ctx);
    }

    private static bool HandleSwitch(MenuContext ctx, GameObject cur, MenuCaseOptionSwitch sw)
    {
        int dir = Keys.Pressed(KeyCode.LeftArrow) ? -1 : Keys.Pressed(KeyCode.RightArrow) ? +1 : 0;
        bool enter = Keys.Pressed(KeyCode.Return) || Keys.Pressed(KeyCode.KeypadEnter);
        bool reset = Keys.Pressed(Keys.ResetDefault);

        MenuCaseOptionSwitch.TypeCaseSwitch kind;
        try { kind = sw.typeCase; } catch { return false; }

        if (kind == MenuCaseOptionSwitch.TypeCaseSwitch.slider)
        {
            UnityEngine.UI.Slider s = null;
            try { s = sw.slider; } catch { }
            if (s == null) return false;
            if (dir != 0) { Step(s, Keys.ShiftHeld ? dir * ShiftMultiplier : dir); return true; }
            if (enter)
            {
                var item = ctx.ItemFor(cur) ?? new MenuItem { Go = cur, Button = cur.GetComponent<ButtonMouseClick>() };
                Speech.Say(ItemReader.Describe(ctx, item, true, out _), context: "focus");
                return true;
            }
            if (reset)
            {
                float before = SafeValue(s);
                try { sw.ClickDefault(); ModLog.Call($"MenuCaseOptionSwitch.ClickDefault {UiText.LogName(UiText.SafeName(cur))}"); }
                catch (Exception ex) { ModLog.Call("MenuCaseOptionSwitch.ClickDefault", ex); }
                if (Math.Abs(SafeValue(s) - before) < 1e-5f) FocusWatcher.Reannounce();
                return true;
            }
            return false;
        }

        if (dir != 0) { MenuInput.Activate(ctx); return true; }
        return false;
    }

    private static float SafeValue(UnityEngine.UI.Slider s)
    {
        try { return s.value; } catch { return float.NaN; }
    }

    private static void Step(UnityEngine.UI.Slider s, int steps)
    {
        float min, max, v;
        try { min = s.minValue; max = s.maxValue; v = s.value; }
        catch (Exception ex) { ModLog.Call("Slider (odczyt, tryb fotograficzny)", ex); return; }
        float step = (max - min) / SliderStepsPerScale;
        if (step <= 0f) { FocusWatcher.Reannounce(); return; }
        float k = (float)Math.Round((v - min) / step);
        float next = Math.Clamp(min + (k + steps) * step, min, max);
        if (Math.Abs(next - v) < step * 0.01f) { FocusWatcher.Reannounce(); return; }
        try
        {
            s.value = next;
            SliderMoves++;
            ModLog.Call($"Slider.value (tryb fotograficzny) {F(v)} -> {F(next)}");
        }
        catch (Exception ex) { ModLog.Call("Slider.value (tryb fotograficzny)", ex); }
    }

    private static string F(float f) => f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}
#endif
