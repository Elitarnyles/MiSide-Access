using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MiSideAccess.Screens;

public static class FocusWatcher
{
    private static IntPtr _lastPtr;
    private static bool _pending;
    private static int _pendingFrames;
    private static string _source = "gra";

    private static IntPtr _expected;
    private static int _expectedFrame;

    private static string _lastState;
    private static IntPtr _stateFor;
    private static int _tick;

    private static int _noFocusFrames;
    private static int _autoFocusTries;
    private static bool _parked;
    private static IntPtr _rehighlighted;

    private const int LabelWaitFrames = 12;

    public static bool WaitingForLabel => _pending;

    public static IntPtr LastAnnounced => _lastPtr;

    public static void ResetForScreen()
    {
        _lastPtr = IntPtr.Zero;
        _pending = false;
        _pendingFrames = 0;
        _lastState = null;
        _stateFor = IntPtr.Zero;
        _noFocusFrames = 0;
        _autoFocusTries = 0;
        _parked = false;
        _rehighlighted = IntPtr.Zero;
        _endingFixes = 0;
#if FULL
        _hiddenFrames = 0;
        _hiddenFixes = 0;
#endif
    }

    private static int _endingFixes;

    private static bool FixEndingFocus(string id, ButtonMouseMenu bmm, GameObject cur)
    {
#if !DEMO
        return false;
#else
        if (MenuModel.PlayerLeaving()) return false;
        if (_endingFixes >= 3 || id != "loc:" + MenuModel.AuthorName) return false;
        var menu = GameRefs.Menu;
        var author = MenuModel.EndingLocation(menu);
        if (author == null) return false;
        GameObject start = null;
        try
        {
            if (cur.transform.IsChildOf(author.transform)) return false;
            start = menu.startCase;
            if (start == null || !start.activeInHierarchy || !start.transform.IsChildOf(author.transform)) return false;
            _endingFixes++;
            ExpectFromMod(start);
            bmm.ChangeCase(start);
            ModLog.Call($"ButtonMouseMenu.ChangeCase (zaznaczenie spod ekranu po końcu dema: {UiText.PathOf(cur)}, próba {_endingFixes}) {UiText.PathOf(start)}");
            CursorPark.Park();
            return true;
        }
        catch (Exception ex)
        {
            _endingFixes++;
            ModLog.Call($"ButtonMouseMenu.ChangeCase (koniec dema) {UiText.PathOf(start)}", ex);
            return false;
        }
#endif
    }

    public static void ExpectFromMod(GameObject go)
    {
        _expected = go == null ? IntPtr.Zero : go.Pointer;
        _expectedFrame = Time.frameCount;
    }

    public static void Reannounce()
    {
        _lastPtr = IntPtr.Zero;
    }
#if FULL

    public static void AdoptState()
    {
        _lastState = null;
    }
#endif

    public static string DescribeState()
    {
        return $"ostatnio powiedziane 0x{_lastPtr.ToInt64():X}, czeka na tekst: {_pending} ({_pendingFrames} klatek), "
             + $"źródło: {_source}, klatki bez zaznaczenia: {_noFocusFrames}, próby postawienia zaznaczenia: {_autoFocusTries}, "
             + $"kursor odsunięty: {_parked}, ostatni stan: \"{_lastState}\"";
    }

    public static ButtonMouseMenu ActiveMenuButtons(string id)
    {
        if (ScreenTracker.IsPause(id))
        {
            var pause = GameRefs.PauseObject;
            try { return pause == null ? null : pause.GetComponent<ButtonMouseMenu>(); }
            catch { return null; }
        }
#if FULL
        if (id == ScreenTracker.PhotoId)
        {
            var photo = GameRefs.PhotoObject;
            try { return photo == null ? null : photo.GetComponent<ButtonMouseMenu>(); }
            catch { return null; }
        }
#endif
        return GameRefs.MenuButtons;
    }

    public static void Tick()
    {
        string id = ScreenTracker.CurrentId;
        if (!ScreenTracker.IsMenuLike(id)) { _pending = false; return; }

        var bmm = ActiveMenuButtons(id);
        if (bmm == null) return;

        GuardEventSystem();
        SyncClothes(id, bmm);

        GameObject cur = null;
        try { cur = bmm.caseChangeNow; } catch { }
        if (cur != null && FixEndingFocus(id, bmm, cur)) return;
#if FULL
        if (cur != null && Full.EndingMenu.MuteFocus(cur)) { _lastPtr = cur.Pointer; _pending = false; return; }
#endif
        IntPtr ptr = cur == null ? IntPtr.Zero : cur.Pointer;

        if (ptr != _lastPtr)
        {
            _lastPtr = ptr;
            _pending = ptr != IntPtr.Zero;
            _pendingFrames = 0;
            _rehighlighted = IntPtr.Zero;
            bool byMod = ptr == _expected && Time.frameCount - _expectedFrame < 30;
            _source = byMod ? "mod" : "gra/mysz";
        }

        if (cur == null)
        {
            TickNoFocus(id, bmm);
            return;
        }
        _noFocusFrames = 0;
#if FULL
        if (_pending && !SafeActive(cur))
        {
            if (++_hiddenFrames >= 30 && _hiddenFixes < 3)
            {
                _hiddenFrames = 0;
                _hiddenFixes++;
                var ctxH = MenuModel.Build(id);
                var first = ctxH?.Items.FirstOrDefault(i => i.Button != null && SafeActive(i.Go));
                if (first != null)
                {
                    try
                    {
                        ExpectFromMod(first.Go);
                        bmm.ChangeCase(first.Go);
                        ModLog.Call($"ButtonMouseMenu.ChangeCase (zaznaczenie gry na ukrytym {UiText.PathOf(cur)}, próba {_hiddenFixes}) {first.LogName}");
                    }
                    catch (Exception ex) { ModLog.Call("ButtonMouseMenu.ChangeCase (zaznaczenie na ukrytym)", ex); }
                }
            }
            return;
        }
        _hiddenFrames = 0;
#endif

        if (!_parked)
        {
            _parked = true;
            CursorPark.Park();
        }

        if (_pending)
        {
            if (_pendingFrames < 2) { _pendingFrames++; return; }

            var ctx = MenuModel.Build(id);
            var item = ctx?.ItemFor(cur) ?? Standalone(cur);
            string desc = ItemReader.Describe(ctx, item, _pendingFrames >= LabelWaitFrames, out bool ready);
            if (!ready) { _pendingFrames++; return; }

            string prefix = ScreenTracker.ConsumePrefix();
            string text = string.IsNullOrEmpty(prefix) ? desc : prefix + " " + desc;
            bool interrupt = true;
#if FULL
            if (_source != "mod" && Full.EndingMenu.HoldsSpeech) { interrupt = false; ModLog.Line("MENU-ENDING", "zdanie zaznaczenia ustawionego przez grę staje za zdaniami scenki"); }
            else if (_source != "mod" && Scenes.Location6.Location6Keypad.EndingHolds) { interrupt = false; ModLog.Line("KP-END", "zdanie zaznaczenia w menu staje za kluczową chwilą"); }
#endif
            Speech.Say(text, interrupt: interrupt, context: "focus");
            ModLog.Line("FOCUS", $"{_source} {UiText.PathOf(cur)} -> {desc}");

            _pending = false;
            _lastState = ItemReader.StateOnly(ctx, item) ?? string.Empty;
            _stateFor = ptr;
            return;
        }

        if (++_tick % 3 != 0) return;

        var c2 = MenuModel.Build(id);
        var it2 = c2?.ItemFor(cur) ?? Standalone(cur);

        Rehighlight(it2);

        string state = ItemReader.StateOnly(c2, it2);
        if (state == null) return;
        if (_stateFor == ptr && _lastState != null && state != _lastState && !string.IsNullOrWhiteSpace(state))
        {
            Speech.Say(state.TrimStart(',', ' '), interrupt: true, context: "value");
            ModLog.Line("VALUE", $"{UiText.PathOf(cur)}: {_lastState} -> {state}");
        }
        _lastState = state;
        _stateFor = ptr;
    }

#if FULL
    private static int _hiddenFrames, _hiddenFixes;

    private static bool SafeActive(GameObject go)
    {
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }
#endif

    private static MenuItem Standalone(GameObject go)
    {
        ButtonMouseClick btn = null;
        try { btn = go.GetComponent<ButtonMouseClick>(); } catch { }
        return new MenuItem { Go = go, Button = btn };
    }

    private static void Rehighlight(MenuItem item)
    {
        var btn = item?.Button;
        if (btn == null || _rehighlighted == item.Ptr) return;
        try
        {
            if (btn.lockButton || btn.changeNow || !btn.interactable) return;
            if (btn.menuButton == null) return;
            _rehighlighted = item.Ptr;
            btn.PointerEnter();
            ModLog.Call($"ButtonMouseClick.PointerEnter (ponowne podświetlenie) {item.LogName}");
        }
        catch (Exception ex)
        {
            _rehighlighted = item.Ptr;
            ModLog.Call($"ButtonMouseClick.PointerEnter (ponowne podświetlenie) {item.LogName}", ex);
        }
    }

    private static int _clothesTick;
    private static int _clothesSyncedAt = int.MinValue / 2;

    private static void SyncClothes(string id, ButtonMouseMenu bmm)
    {
        if (id != "loc:" + MenuModel.ClothesName) return;
        if (++_clothesTick % 3 != 0) return;
        if (Time.frameCount - _clothesSyncedAt < 15) return;

        GameObject cur = null;
        try { cur = bmm.caseChangeNow; } catch { }
        IntPtr curPtr = cur == null ? IntPtr.Zero : cur.Pointer;

        var ctx = MenuModel.Build(id);
        if (ctx == null) return;

        foreach (var item in ctx.Items)
        {
            var b = item.Button;
            if (b == null || item.Ptr == curPtr) continue;

            bool candidate;
            try { candidate = b.menuButton == null && b.changeNow && b.interactable; }
            catch { continue; }
            if (!candidate) continue;

            _clothesSyncedAt = Time.frameCount;
            ModLog.Line("CLOTHES", $"podświetlony strój {item.LogName} różni się od zaznaczenia menu; przenoszę zaznaczenie");
            try
            {
                bmm.ChangeCase(item.Go);
                ModLog.Call($"ButtonMouseMenu.ChangeCase (Ubrania) {item.LogName}");
            }
            catch (Exception ex)
            {
                ModLog.Call($"ButtonMouseMenu.ChangeCase (Ubrania) {item.LogName}", ex);
            }
            return;
        }
    }

    private static void TickNoFocus(string id, ButtonMouseMenu bmm)
    {
        if (_autoFocusTries >= 3) return;
        if (++_noFocusFrames < 20) return;
        _noFocusFrames = 0;

        var ctx = MenuModel.Build(id);
        var first = ctx?.Items.FirstOrDefault(i => i.Button != null);
        if (first == null) return;

        _autoFocusTries++;
        try
        {
            ExpectFromMod(first.Go);
            bmm.ChangeCase(first.Go);
            ModLog.Call($"ButtonMouseMenu.ChangeCase (brak zaznaczenia, próba {_autoFocusTries}) {first.LogName}");
        }
        catch (Exception ex)
        {
            ModLog.Call($"ButtonMouseMenu.ChangeCase (brak zaznaczenia) {first.LogName}", ex);
        }
    }

    private static void GuardEventSystem()
    {
        try
        {
            var es = EventSystem.current;
            if (es == null) return;
            var sel = es.currentSelectedGameObject;
            if (sel == null) return;
            if (sel.GetComponent<UnityEngine.UI.Slider>() == null && sel.GetComponent<UnityEngine.UI.Scrollbar>() == null) return;

            es.SetSelectedGameObject(null);
            ModLog.Line("CALL", $"EventSystem.SetSelectedGameObject(null): zdjęto zaznaczenie z {UiText.PathOf(sel)}");
        }
        catch { }
    }
}
