using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MiSideAccess.Phone;

public static class PhoneActions
{
    private static ButtonMouseClick _pending;
    private static PhoneItem _pendingItem;
    private static int _pendingFrames;

    private const int LockWaitFrames = 60;

    private static readonly List<ButtonMouseClick> NoMenuButtons = new();
    private static IntPtr _noMenuFor;
    private static float _noMenuAt = float.NegativeInfinity;

    public static void Reset()
    {
        _pending = null;
        _pendingItem = null;
        _pendingFrames = 0;
        NoMenuButtons.Clear();
        _noMenuFor = IntPtr.Zero;
        _noMenuAt = float.NegativeInfinity;
    }

    public static bool TriggerUsable(Trigger_MouseClick t)
    {
        try { return t != null && t.enabled && t.active && t.gameObject.activeInHierarchy; }
        catch { return false; }
    }

    public static void Activate(PhoneItem item, bool fromKey)
    {
        if (item == null) return;
        ResetAfk();
        switch (item.Kind)
        {
            case PhoneItemKind.UiButton: ClickUi(item, fromKey); break;
            case PhoneItemKind.UnityButton: ClickUnity(item, fromKey); break;
            case PhoneItemKind.Trigger: ClickTrigger(item.Trigger, item.LogName, item); break;
            case PhoneItemKind.Virtual:
                try { item.Activate?.Invoke(); ModLog.Line("CALL", $"(mod) {item.Name} -> ok"); }
                catch (Exception ex) { ModLog.Call($"(mod) {item.Name}", ex); }
                break;
        }
    }

    private static void ClickUi(PhoneItem item, bool fromKey)
    {
        var b = item.Button;
        if (b == null) return;

        bool locked = false, interactable = true, changeNow = false, noMenu = false;
        try { locked = b.lockButton; interactable = b.interactable; changeNow = b.changeNow; noMenu = b.menuButton == null; } catch { }

        if (!interactable)
        {
            Speech.Say(Strings.T("msg.unavailable"), context: "phone-nav");
            return;
        }

        if (fromKey && changeNow && noMenu)
        {
            if (!Input.Keys.SyntheticNow)
            {
                ModLog.Line("NAV", $"Enter zostaje przy grze: {item.LogName} ma podświetlenie i nie należy do menu");
                PhoneEvents.ExpectReaction(item);
                return;
            }
            ModLog.Line("NAV", $"(test) {item.LogName} ma podświetlenie; gra nie widzi sztucznego Entera, naciska mod");
        }

        if (locked)
        {
            _pending = b;
            _pendingItem = item;
            _pendingFrames = 0;
            ModLog.Verbose("NAV", $"naciśnięcie czeka na odblokowanie: {item.LogName}");
            return;
        }

        PressUi(b, item);
    }

    private static void PressUi(ButtonMouseClick b, PhoneItem item)
    {
        PhoneEvents.ExpectReaction(item);
        try
        {
            b.PointerDown();
            ModLog.Call($"ButtonMouseClick.PointerDown {item?.LogName ?? UiText.PathOf(b.gameObject)}");
        }
        catch (Exception ex) { ModLog.Call($"ButtonMouseClick.PointerDown {item?.LogName}", ex); }
    }

    public static bool PressButton(GameObject go, string what)
    {
        if (go == null) return false;
        ButtonMouseClick b = null;
        try { b = go.GetComponent<ButtonMouseClick>(); } catch { }
        if (b == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            if (!b.interactable) { Speech.Say(Strings.T("msg.unavailable"), context: "phone-nav"); return true; }
        }
        catch { return false; }
        ResetAfk();
        PressUi(b, new PhoneItem { Go = go, Name = what, Kind = PhoneItemKind.UiButton, Button = b });
        return true;
    }

    private static void ClickUnity(PhoneItem item, bool fromKey)
    {
        var ub = item.UButton;
        if (ub == null) return;
        try
        {
            var es = EventSystem.current;
            if (fromKey && es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.Pointer == item.Go.Pointer)
            {
                if (!Input.Keys.SyntheticNow)
                {
                    ModLog.Line("NAV", $"Enter zostaje przy grze: {item.LogName} jest wybrany w EventSystem");
                    PhoneEvents.ExpectReaction(item);
                    return;
                }
                ModLog.Line("NAV", $"(test) {item.LogName} jest wybrany w EventSystem; gra nie widzi sztucznego Entera, naciska mod");
            }
        }
        catch { }

        PhoneEvents.ExpectReaction(item);
        try
        {
            ub.onClick.Invoke();
            ModLog.Call($"Button.onClick {item.LogName}");
        }
        catch (Exception ex) { ModLog.Call($"Button.onClick {item.LogName}", ex); }
    }

    public static bool ClickTrigger(Trigger_MouseClick t, string logName, PhoneItem item = null)
    {
        if (!TriggerUsable(t))
        {
            ModLog.Line("CALL", $"Trigger_MouseClick.Click {logName} -> pominięte, gra nie pozwala kliknąć");
            Speech.Say(Strings.T("msg.nothing_happens"), context: "phone-event");
            return false;
        }
#if FULL
        if (Games.FurnitureSearch.IsStove(t) && !Gameplay.WarnedUseGuard.Allow(Gameplay.WarnedUseGuard.StoveKey, Gameplay.WarnedUseGuard.StoveName, 6, "Enter"))
        {
            ModLog.Line("CALL", $"Trigger_MouseClick.Click {logName} -> wstrzymane, ochrona przed przypadkowym użyciem");
            return false;
        }
#endif
        ResetAfk();
        PhoneEvents.ExpectReaction(item ?? new PhoneItem { Go = t.gameObject, Name = logName, Kind = PhoneItemKind.Trigger, Trigger = t });
        try
        {
            t.Click();
            ModLog.Call($"Trigger_MouseClick.Click {logName}");
            return true;
        }
        catch (Exception ex)
        {
            ModLog.Call($"Trigger_MouseClick.Click {logName}", ex);
            return false;
        }
    }

    public static void TickPending()
    {
        if (_pending == null) return;
        bool locked = true;
        try { locked = _pending.lockButton; } catch { _pending = null; return; }
        if (!locked)
        {
            var b = _pending; var item = _pendingItem;
            _pending = null; _pendingItem = null;
            PressUi(b, item);
            return;
        }
        if (++_pendingFrames >= LockWaitFrames)
        {
            _pending = null; _pendingItem = null;
            Speech.Say(Strings.T("msg.still_locked"), context: "phone-nav");
        }
    }

    public static void ResetAfk() => GameRefs.ResetAfk();

    public static void LateClearHighlights()
    {
        var mode = Gameplay.GameplayGate.Mode;
        if (mode != Gameplay.GameplayMode.Phone && mode != Gameplay.GameplayMode.Name) return;
        var tm = PhoneRefs.Tama;
        if (tm == null) return;

        IntPtr p;
        try { p = tm.Pointer; } catch { return; }
        float now = Time.realtimeSinceStartup;
        if (p != _noMenuFor || now - _noMenuAt > 2f)
        {
            _noMenuFor = p;
            _noMenuAt = now;
            NoMenuButtons.Clear();
            try
            {
                foreach (var b in tm.GetComponentsInChildren<ButtonMouseClick>(true))
                    if (b != null && b.menuButton == null) NoMenuButtons.Add(b);
            }
            catch { }
        }

        foreach (var b in NoMenuButtons)
        {
            try
            {
                if (b == null || b.WasCollected || !b.changeNow) continue;
                b.PointerExit();
                ModLog.Verbose("NAV", $"zgaszone podświetlenie myszy: {UiText.PathOf(b.gameObject)}");
            }
            catch { }
        }
    }
}
