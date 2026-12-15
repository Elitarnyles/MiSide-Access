using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Screens;

public static class MenuInput
{
    private static double _newGameArmedAt = double.NegativeInfinity;
    private const double NewGameConfirmSeconds = 5.0;

    private static IntPtr _pendingEnter;
    private static int _pendingEnterFrames;
    private static string _pendingEnterScreen;

    private static ButtonMouseClick _pendingUp;
    private static int _pendingUpFrames;

    private const int LockWaitFrames = 30;

    private const int RotateHoldFrames = 20;

    public static bool HasPending => _pendingEnter != IntPtr.Zero || _pendingUp != null
#if FULL
        || Full.ListConfirm.Pending || Full.GalleryCard.Pending
#endif
        ;

    public static void Handle(MenuContext ctx)
    {
        TickPending(ctx);
        if (ctx == null || ctx.Bmm == null) return;

#if DEMO
        if (HandleFineSlider(ctx)) return;
#endif

        if (Keys.Pressed(KeyCode.UpArrow)) { Move(ctx, -1); return; }
        if (Keys.Pressed(KeyCode.DownArrow)) { Move(ctx, +1); return; }
        if (Keys.Pressed(KeyCode.Return) || Keys.Pressed(KeyCode.KeypadEnter)) { Activate(ctx); return; }
        if (Keys.Pressed(Keys.Back)) { Back(ctx); return; }
        if (Keys.Pressed(Keys.ResetDefault)) { ResetDefault(ctx); return; }
    }

    private static GameObject Current(MenuContext ctx)
    {
        try { return ctx.Bmm.caseChangeNow; } catch { return null; }
    }

    private const float FineSliderSteps = 20f;

    private const int FineSliderShiftMultiplier = 4;

    private const int FineGuardFrames = 30;

    private static UnityEngine.UI.Slider _guardSlider;
    private static float _guardTarget;
    private static int _guardFrames;
    private static bool _latchWarned;

    private static UnityEngine.UI.Slider FineSlider(GameObject go, out MenuCaseOption opt)
    {
        opt = null;
        if (go == null) return null;
        UnityEngine.UI.Slider s = null;
        try { opt = go.GetComponent<MenuCaseOption>(); s = opt?.slider; } catch { return null; }
        if (s == null) return null;
        try
        {
            if (s.wholeNumbers) return null;
            if (s.maxValue - s.minValue > 2f) return null;
        }
        catch { return null; }
        return s;
    }

    public static void FineSliderTick(ButtonMouseMenu bmm)
    {
#if DEMO
        GuardFineSlider();
        if (bmm == null) return;

        GameObject cur = null;
        try { cur = bmm.caseChangeNow; } catch { return; }
        var slider = FineSlider(cur, out var opt);
        if (slider == null) return;

        LogLatchOffsetOnce();
        try { opt.inputPosition = true; }
        catch (Exception ex)
        {
            if (!_latchWarned) { _latchWarned = true; ModLog.Warn($"Znacznik suwaka nie dał się ustawić, zostaje sama straż: {ex.Message}"); }
        }
#endif
    }

    private static bool HandleFineSlider(MenuContext ctx)
    {
        var slider = FineSlider(Current(ctx), out _);
        if (slider == null) return false;

        int dir = Keys.Pressed(KeyCode.LeftArrow) ? -1 : Keys.Pressed(KeyCode.RightArrow) ? +1 : 0;
        if (dir == 0) return false;

        if (Keys.ShiftHeld) dir *= FineSliderShiftMultiplier;
        StepFineSlider(slider, dir);
        return true;
    }

    private static bool _offsetLogged;

    private static void LogLatchOffsetOnce()
    {
#if DEMO
        if (_offsetLogged) return;
        _offsetLogged = true;
        try
        {
            var cls = Il2CppInterop.Runtime.Il2CppClassPointerStore<MenuCaseOption>.NativeClassPtr;
            var field = Il2CppInterop.Runtime.IL2CPP.GetIl2CppField(cls, "inputPosition");
            uint off = Il2CppInterop.Runtime.IL2CPP.il2cpp_field_get_offset(field);
            if (off == 0x84) ModLog.Info("Znacznik suwaka: inputPosition pod 0x84, zgodnie z kodem gry.");
            else ModLog.Warn($"Znacznik suwaka: inputPosition pod 0x{off:X}, a gra czyta 0x84. Działa sama straż.");
        }
        catch (Exception ex) { ModLog.Warn($"Nie udało się sprawdzić przesunięcia inputPosition: {ex.Message}"); }
#endif
    }

    private static void StepFineSlider(UnityEngine.UI.Slider s, int steps)
    {
        float min, max, v;
        try { min = s.minValue; max = s.maxValue; v = s.value; }
        catch (Exception ex) { ModLog.Call("Slider (odczyt)", ex); return; }

        float step = (max - min) / FineSliderSteps;
        float k = (float)Math.Round((v - min) / step);
        float next = Math.Clamp(min + (k + steps) * step, min, max);

        if (Math.Abs(next - v) < step * 0.01f)
        {
            FocusWatcher.Reannounce();
            return;
        }

        try
        {
            s.value = next;
            ModLog.Call($"Slider.value {v.ToString(System.Globalization.CultureInfo.InvariantCulture)} -> {next.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        }
        catch (Exception ex) { ModLog.Call("Slider.value", ex); return; }

        _guardSlider = s;
        _guardTarget = next;
        _guardFrames = FineGuardFrames;
    }

    private static void GuardFineSlider()
    {
        if (_guardFrames <= 0 || _guardSlider == null) return;
        _guardFrames--;
        try
        {
            float step = (_guardSlider.maxValue - _guardSlider.minValue) / FineSliderSteps;
            float v = _guardSlider.value;
            if (Math.Abs(v - _guardTarget) > step * 0.5f)
            {
                _guardSlider.value = _guardTarget;
                ModLog.Warn($"Gra przeskoczyła suwak ({v.ToString(System.Globalization.CultureInfo.InvariantCulture)}); mod przywrócił {_guardTarget.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
            }
        }
        catch
        {
            _guardSlider = null;
            _guardFrames = 0;
        }
        if (_guardFrames <= 0) _guardSlider = null;
    }

    public static void Move(MenuContext ctx, int delta)
    {
        var items = ctx.Items.Where(i => i.Button != null).ToList();
        if (items.Count == 0) { Speech.Say(Strings.T("msg.nothing_here"), context: "focus"); return; }

        GameObject cur = Current(ctx);
        int i = cur == null ? -1 : items.FindIndex(x => x.Ptr == cur.Pointer);

        if (i >= 0)
        {
            var btn = items[i].Button;
            try
            {
                if (btn.menuButton == null)
                {
                    var neighbour = delta < 0 ? btn.changeUp : btn.changeDown;
                    if (neighbour != null)
                    {
                        ModLog.Verbose("NAV", $"strzałka zostaje przy grze: {items[i].LogName} ma sąsiada");
                        return;
                    }
                }
            }
            catch { }
        }

        int next = i < 0 ? (delta > 0 ? 0 : items.Count - 1) : (i + delta + items.Count) % items.Count;
        Select(ctx, items[next]);
    }

    public static void Select(MenuContext ctx, MenuItem item)
    {
        if (item?.Go == null) return;

        GameObject beforeGo = Current(ctx);
        IntPtr before = beforeGo == null ? IntPtr.Zero : beforeGo.Pointer;

        FocusWatcher.ExpectFromMod(item.Go);
        try
        {
            ctx.Bmm.ChangeCase(item.Go);
            ModLog.Verbose("CALL", $"ButtonMouseMenu.ChangeCase {item.LogName} -> ok");
        }
        catch (Exception ex)
        {
            ModLog.Call($"ButtonMouseMenu.ChangeCase {item.LogName}", ex);
            try { item.Button?.PointerEnter(); ModLog.Call($"ButtonMouseClick.PointerEnter {item.LogName}"); }
            catch (Exception ex2) { ModLog.Call($"ButtonMouseClick.PointerEnter {item.LogName}", ex2); }
        }

        if (item.Ptr == before)
        {
            FocusWatcher.Reannounce();
            return;
        }

        GameObject afterGo = Current(ctx);
        IntPtr after = afterGo == null ? IntPtr.Zero : afterGo.Pointer;
        if (after == before)
        {
            ModLog.Warn($"Zaznaczenie nie przesunęło się na {item.LogName}.");
            string text = Strings.T("msg.move_failed");
            if (afterGo != null)
            {
                var stay = ctx.ItemFor(afterGo) ?? new MenuItem { Go = afterGo, Button = afterGo.GetComponent<ButtonMouseClick>() };
                string desc = ItemReader.Describe(ctx, stay, true, out _);
                if (!string.IsNullOrEmpty(desc)) text += " " + desc;
            }
            Speech.Say(text, interrupt: true, context: "focus", allowRepeat: true);
        }
    }

    public static void Activate(MenuContext ctx)
    {
        GameObject cur = Current(ctx);
        if (cur == null) { Speech.Say(Strings.T("msg.nothing_here"), context: "focus"); return; }

        var item = ctx.ItemFor(cur) ?? new MenuItem { Go = cur, Button = cur.GetComponent<ButtonMouseClick>() };
        var btn = item.Button;
        if (btn == null) { Speech.Say(Strings.T("msg.not_selectable"), context: "focus"); return; }

        try
        {
            if (btn.menuButton == null && !item.ReadOnly)
            {
                ModLog.Verbose("NAV", $"Enter zostaje przy grze: {item.LogName} nie należy do menu");
                return;
            }
        }
        catch { }

        if (item.ReadOnly)
        {
            Speech.Say(ItemReader.Describe(ctx, item, true, out _, extras: true), context: "focus");
            return;
        }

        bool locked = false, interactable = true;
        try { locked = btn.lockButton; interactable = btn.interactable; } catch { }

        if (locked)
        {
            _pendingEnter = item.Ptr;
            _pendingEnterFrames = 0;
            _pendingEnterScreen = ctx.ScreenId;
            ModLog.Verbose("NAV", $"Enter czeka na odblokowanie: {item.LogName}");
            return;
        }

        if (!interactable)
        {
            Speech.Say(Strings.T("msg.unavailable"), context: "focus");
            return;
        }

        Press(ctx, item);
    }

    private static void Press(MenuContext ctx, MenuItem item)
    {
        var btn = item.Button;
        GameObject go = item.Go;

        MenuCaseOption opt = null;
        try { opt = go.GetComponent<MenuCaseOption>(); } catch { }

        if (opt != null)
        {
            MenuCaseOption.TypeCaseOption kind = MenuCaseOption.TypeCaseOption.Volume;
            try { kind = opt.option; } catch { }

            if (kind is MenuCaseOption.TypeCaseOption.Resolution
                     or MenuCaseOption.TypeCaseOption.Language
                     or MenuCaseOption.TypeCaseOption.LanguageVoice)
            {
                OpenList(ctx, item, opt);
                return;
            }

            UnityEngine.UI.Slider slider = null;
            try { slider = opt.slider; } catch { }
            if (slider != null)
            {
                Speech.Say(ItemReader.Describe(ctx, item, true, out _), context: "focus");
                return;
            }

            if (kind == MenuCaseOption.TypeCaseOption.ExitGame)
            {
                Speech.SayNow(Strings.T("msg.exiting"), "exit");
                Click(item);
                return;
            }
        }

        string name = item.Name;
        if (name == "Button NewGame" && Settings.ConfirmNewGame.Value && !Settings.AnyDevRun && GameRefs.SaveExists)
        {
            double now = Speech.Clock;
            if (now - _newGameArmedAt > NewGameConfirmSeconds)
            {
                _newGameArmedAt = now;
                Speech.Say(Strings.T("msg.new_game_confirm"), context: "focus");
                return;
            }
        }
        _newGameArmedAt = double.NegativeInfinity;
        if (name == "Button Right" || name == "Button Left")
        {
            Click(item);
            _pendingUp = btn;
            _pendingUpFrames = 0;
            return;
        }

#if FULL
        string confirmed = null;
#endif
        if (item.ListIndex >= 0)
        {
            string label = ItemReader.Label(item, true, out _);
            History.Add(Strings.T("hist.confirmed", label));
#if FULL
            confirmed = label;
#endif
        }

        if (name == "Button NewGame") History.Add(Strings.T("hist.new_game"));

        Click(item);
#if FULL
        if (confirmed != null) Full.ListConfirm.Begin(item, confirmed);
        else if (Full.FullMenu.IsGalleryItem(item.Button)) Full.GalleryCard.AfterClick(item);
#endif
    }

    private static void Click(MenuItem item)
    {
        try
        {
            item.Button.PointerDown();
            ModLog.Call($"ButtonMouseClick.PointerDown {item.LogName}");
        }
        catch (Exception ex)
        {
            ModLog.Call($"ButtonMouseClick.PointerDown {item.LogName}", ex);
        }
    }

    private static void OpenList(MenuContext ctx, MenuItem item, MenuCaseOption opt)
    {
        var r = ItemReader.Read(ctx, item, true, false);
        ItemReader.ListOriginValue = r.State;

        Exception err = null;
        try { item.Button.PointerDown(); }
        catch (Exception ex) { err = ex; }
        ModLog.Call($"ButtonMouseClick.PointerDown (lista) {item.LogName}", err);

        var list = GameRefs.FindOptionsList(ctx.Root);
        int built = 0;
        try { built = list?.buttonsNow?.Count ?? 0; } catch { }

        if (err != null || built == 0)
        {
            try
            {
                opt.Click();
                ModLog.Call($"MenuCaseOption.Click {item.LogName}");
            }
            catch (Exception ex)
            {
                ModLog.Call($"MenuCaseOption.Click {item.LogName}", ex);
            }

            list = GameRefs.FindOptionsList(ctx.Root);
            try { built = list?.buttonsNow?.Count ?? 0; } catch { built = 0; }
        }

        if (list == null || built == 0)
        {
            ModLog.Warn($"Lista wyboru dla {item.LogName} nie powstała.");
            return;
        }

        try
        {
            int idx = Math.Clamp(list.indexChangeNow, 0, built - 1);
            var target = list.buttonsNow[idx];
            if (target != null)
            {
                FocusWatcher.ExpectFromMod(target);
                ctx.Bmm.ChangeCase(target);
                ModLog.Call($"ButtonMouseMenu.ChangeCase (lista, pozycja {idx + 1}) {UiText.LogName(UiText.SafeName(target))}");
            }
        }
        catch (Exception ex)
        {
            ModLog.Call("ButtonMouseMenu.ChangeCase (lista)", ex);
        }
    }

    public static void Back(MenuContext ctx)
    {
        var back = ctx.Back;
        if (back == null)
        {
            Speech.Say(Strings.T(ctx.IsPause ? "msg.pause_no_back" : "msg.main_menu_no_back"), context: "focus");
            return;
        }

        try
        {
            back.PointerDown();
            ModLog.Call($"ButtonMouseClick.PointerDown (wstecz) {UiText.LogName(UiText.SafeName(back.gameObject))}");
        }
        catch (Exception ex)
        {
            ModLog.Call("ButtonMouseClick.PointerDown (wstecz)", ex);
        }
    }

    public static void ResetDefault(MenuContext ctx)
    {
        GameObject cur = Current(ctx);
        MenuCaseOption opt = null;
        try { opt = cur?.GetComponent<MenuCaseOption>(); } catch { }

        bool hasSlider = false, hasCase = false;
        try { hasSlider = opt != null && opt.slider != null; } catch { }
        try { hasCase = cur != null && cur.transform.Find("Case") != null; } catch { }

        if (!hasSlider || !hasCase)
        {
            Speech.Say(Strings.T("msg.no_default"), context: "focus");
            return;
        }

        try
        {
            opt.ResetDefault();
            ModLog.Call($"MenuCaseOption.ResetDefault {UiText.LogName(UiText.SafeName(cur))}");
        }
        catch (Exception ex)
        {
            ModLog.Call($"MenuCaseOption.ResetDefault {UiText.LogName(UiText.SafeName(cur))}", ex);
        }
    }

    private static void TickPending(MenuContext ctx)
    {
#if FULL
        Full.ListConfirm.Tick(ctx);
        Full.GalleryCard.Tick(ctx);
#endif
        if (_pendingUp != null && ++_pendingUpFrames >= RotateHoldFrames)
        {
            try { _pendingUp.PointerUp(); ModLog.Call("ButtonMouseClick.PointerUp (obracanie)"); }
            catch (Exception ex) { ModLog.Call("ButtonMouseClick.PointerUp (obracanie)", ex); }
            _pendingUp = null;
        }

        if (_pendingEnter == IntPtr.Zero) return;
        if (ctx == null || ctx.ScreenId != _pendingEnterScreen) { _pendingEnter = IntPtr.Zero; return; }

        var item = ctx.Items.FirstOrDefault(i => i.Ptr == _pendingEnter);
        if (item?.Button == null) { _pendingEnter = IntPtr.Zero; return; }

        bool locked = true;
        try { locked = item.Button.lockButton; } catch { }

        if (!locked)
        {
            _pendingEnter = IntPtr.Zero;
            bool interactable = true;
            try { interactable = item.Button.interactable; } catch { }
            if (!interactable) { Speech.Say(Strings.T("msg.unavailable"), context: "focus"); return; }
            Press(ctx, item);
            return;
        }

        if (++_pendingEnterFrames >= LockWaitFrames)
        {
            _pendingEnter = IntPtr.Zero;
            Speech.Say(Strings.T("msg.still_locked"), context: "focus");
        }
    }
}
