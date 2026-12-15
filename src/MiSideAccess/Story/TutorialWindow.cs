#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.RealRoom;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Story;

public static class TutorialWindow
{
    private static Location1Tutorial _t;
    private static int _searchedAt = int.MinValue / 2;
    private static IntPtr _openFor;
    private static int _cursor;
    private static float _pressedAt = float.NegativeInfinity;
    private static bool _lookSaid, _moveSaid, _lookHalf, _moveHalf, _lookDone, _moveDone;

    public static void Reset()
    {
        _t = null;
        _searchedAt = int.MinValue / 2;
        _openFor = IntPtr.Zero;
        _cursor = 0;
        _pressedAt = float.NegativeInfinity;
        _lookSaid = _moveSaid = _lookHalf = _moveHalf = _lookDone = _moveDone = false;
    }

    private static string S(string key) => RoomStrings.Get(key);

    public static Location1Tutorial Tutorial
    {
        get
        {
            if (!SceneKind.IsFirstLocation) return null;
            if (_t != null && WorldRefs.Alive(_t)) return _t;
            if (Time.frameCount - _searchedAt < 30) return null;
            _searchedAt = Time.frameCount;
            int handle = SceneKind.ActiveHandle;
            try
            {
                foreach (var t in Resources.FindObjectsOfTypeAll<Location1Tutorial>())
                {
                    if (t == null) continue;
                    try { if (t.gameObject.scene.handle != handle) continue; } catch { continue; }
                    _t = t;
                    MiSideAccess.Input.GameAxisBridge.EnsureAxis();
                    break;
                }
            }
            catch { }
            return _t != null && WorldRefs.Alive(_t) ? _t : null;
        }
    }

    private static GameObject OpenFrame()
    {
        var t = Tutorial;
        if (t == null) return null;
        foreach (var f in new[] { Safe(() => t.frameStyle), Safe(() => t.frameTutorial) })
        {
            if (f == null) continue;
            try
            {
                if (!f.activeInHierarchy) continue;
                var uc = f.GetComponent<UI_Colors>();
                if (uc != null && uc.destroyMe) continue;
                return f;
            }
            catch { }
        }
        return null;
    }

    private static T Safe<T>(Func<T> f) where T : class
    {
        try { return f(); } catch { return null; }
    }

    public static bool Open => OpenFrame() != null && Buttons(OpenFrame()).Count > 0;

    public static bool OwnsKeys => Open || _pressFrame == Time.frameCount;

    private static int _pressFrame = -1;

    private static List<(ButtonMouseClick B, string Label)> Buttons(GameObject frame)
    {
        var list = new List<(ButtonMouseClick, string)>();
        if (frame == null) return list;
        try
        {
            foreach (var b in frame.GetComponentsInChildren<ButtonMouseClick>(false))
            {
                if (b == null || !b.enabled) continue;
                list.Add((b, Label(b)));
            }
        }
        catch { }
        list.Sort((a, b) =>
        {
            float xa = 0f, xb = 0f;
            try { xa = a.Item1.transform.position.x; xb = b.Item1.transform.position.x; } catch { }
            return xa.CompareTo(xb);
        });
        return list;
    }

    private static string Label(ButtonMouseClick b)
    {
        string text = null;
        try
        {
            foreach (var tx in b.GetComponentsInChildren<UnityEngine.UI.Text>(false))
            {
                var loc = tx.GetComponent<Localization_UIText>();
                string s = loc != null ? GameText.Of(loc) : tx.text;
                s = UiText.Collapse(s ?? string.Empty);
                if (s.Length > 0 && !UiText.IsPrefabPlaceholder(s)) { text = UiText.NormalizeCase(s); break; }
            }
        }
        catch { }
        if (!string.IsNullOrEmpty(text)) return text;
        string name = UiText.SafeName(b.gameObject);
        string sprite = null;
        try { sprite = b.transform.Find("Icon")?.GetComponent<UnityEngine.UI.Image>()?.sprite?.name; } catch { }
        if (name.EndsWith("Yes", StringComparison.Ordinal) || sprite == "InterfaceGame 1_4") return S("w.yes");
        if (name.EndsWith("No", StringComparison.Ordinal) || sprite == "InterfaceGame 1_3") return S("w.no");
        return string.Format(S("w.button"), name);
    }

    private static string FrameText(GameObject frame)
    {
        try
        {
            var tr = frame.transform.Find("Text");
            if (tr == null) return null;
            var loc = tr.GetComponent<Localization_UIText>();
            string s = loc != null ? GameText.Of(loc) : tr.GetComponent<UnityEngine.UI.Text>()?.text;
            s = UiText.Collapse(s ?? string.Empty);
            if (s.Length == 0) return null;
            s = UiText.NormalizeCase(s);
            char last = s[s.Length - 1];
            return last == '.' || last == '?' || last == '!' ? s : s + ".";
        }
        catch { return null; }
    }

    private static string ItemText(List<(ButtonMouseClick B, string Label)> items, int i) =>
        string.Format(S("w.item"), items[i].Label, i + 1, items.Count);

    public static void Tick()
    {
        var t = Tutorial;
        if (t == null) return;
        var frame = OpenFrame();
        if (frame != null && Time.realtimeSinceStartup - _pressedAt > 0.8f) WindowTick(frame);
        else if (frame == null) _openFor = IntPtr.Zero;
        Steps(t);
    }

    private static void WindowTick(GameObject frame)
    {
        var items = Buttons(frame);
        if (items.Count == 0) return;
        IntPtr p;
        try { p = frame.Pointer; } catch { return; }
        if (p != _openFor)
        {
            _openFor = p;
            _cursor = 0;
            string text = string.Format(S("w.open"), FrameText(frame) ?? string.Empty, string.Join("; ", items.Select(x => x.Label)));
            ModLog.Line("GAME-WINDOW", "otwarte: " + text);
            Speech.Say(text, interrupt: false, context: "choice", allowRepeat: true);
            History.Add(text);
            Speech.Track(text);
            return;
        }
        if (_cursor >= items.Count) _cursor = 0;
        if (!Config.Settings.Enabled.Value) return;
        if (GameplayGate.Mode == GameplayMode.None || ScreenTracker() != "gameplay") return;

        bool shift = Keys.ShiftHeld;
        if (Keys.Pressed(Keys.ItemNext) || Keys.Pressed(KeyCode.DownArrow) || Keys.Pressed(KeyCode.RightArrow))
        {
            _cursor = (_cursor + 1) % items.Count;
            Speech.SayVerbatim(ItemText(items, _cursor), "choice-nav");
            return;
        }
        if (Keys.Pressed(Keys.ItemPrev) || Keys.Pressed(KeyCode.UpArrow) || Keys.Pressed(KeyCode.LeftArrow))
        {
            _cursor = (_cursor - 1 + items.Count) % items.Count;
            Speech.SayVerbatim(ItemText(items, _cursor), "choice-nav");
            return;
        }
        if (Keys.Pressed(Keys.ItemRead) && !shift && !Keys.LeftAltHeld) { Speech.SayVerbatim(ItemText(items, _cursor), "choice-nav"); return; }
        if (Keys.Pressed(Keys.ItemDescribe) && !shift)
        {
            Speech.SayVerbatim(string.Format(S("w.open"), FrameText(frame) ?? string.Empty, string.Join("; ", items.Select(x => x.Label))), "choice-nav");
            return;
        }
        if (Keys.Pressed(Keys.Use) && !shift)
        {
            var (b, label) = items[_cursor];
            Press(b, label);
            return;
        }
        if (Keys.Pressed(Keys.Where)) { Speech.SayVerbatim(WalkNav.WhereText(), "walk-nav"); return; }
        if (Keys.Pressed(Keys.ItemRead) || Keys.Pressed(Keys.ItemDescribe) || Keys.Pressed(Keys.Use) || Keys.Pressed(Keys.TurnLeft) || Keys.Pressed(Keys.TurnRight)
            || Keys.Pressed(Keys.TurnBack) || Keys.Pressed(Keys.Crouch) || Keys.Pressed(Keys.RemoteUse))
        {
            ModLog.Line("WALK-KEY", "okno gry z pytaniem: klawisz chodzenia");
            Speech.SayVerbatim(S("w.waiting"), "walk-nav");
        }
    }

    private static string ScreenTracker() => Screens.ScreenTracker.CurrentId;

    private static void Press(ButtonMouseClick b, string label)
    {
        bool changeNow = false;
        try { changeNow = b.changeNow; } catch { }
        if (changeNow && !Keys.SyntheticNow)
        {
            ModLog.Line("GAME-WINDOW", $"Enter zostaje przy grze: {label} ma zaznaczenie kursora");
        }
        else
        {
            try { b.PointerDown(); ModLog.Call($"ButtonMouseClick.PointerDown {UiText.PathOf(b.gameObject)}"); }
            catch (Exception ex) { ModLog.Call("ButtonMouseClick.PointerDown (okno gry)", ex); }
        }
        _pressedAt = Time.realtimeSinceStartup;
        _pressFrame = Time.frameCount;
        Presses++;
        string text = string.Format(S("w.chosen"), label);
        Speech.SayVerbatim(text, "choice");
        History.Add(text);
        ModLog.Line("GAME-WINDOW", "wybrano: " + label);
    }

    public static int Presses { get; private set; }

    public static string F1Text()
    {
        var frame = OpenFrame();
        if (frame == null) return null;
        var items = Buttons(frame);
        if (items.Count == 0) return null;
        if (_cursor >= items.Count) _cursor = 0;
        return string.Format(S("w.where"), FrameText(frame) ?? string.Empty, items[_cursor].Label);
    }

    private static void Steps(Location1Tutorial t)
    {
        bool play = false;
        int step = 0;
        float mouse = 0f, move = 0f;
        GameObject frameMouse = null, frameMove = null;
        try
        {
            play = t.play;
            step = t.indexHint;
            frameMouse = t.objectMouseMove;
            frameMove = t.objectMove;
            mouse = t.imageTimeMouse != null ? t.imageTimeMouse.fillAmount : 0f;
            move = t.imageTimeMove != null ? t.imageTimeMove.fillAmount : 0f;
        }
        catch { return; }
        if (!play) return;

        if (step == 1 && Shown(frameMouse))
        {
            if (!_lookSaid)
            {
                _lookSaid = true;
                string text = string.Format(S("w.look_step"), StepText(frameMouse));
                ModLog.Line("GAME-WINDOW", "krok: patrzenie");
                Speech.Say(text, interrupt: false, context: "choice", allowRepeat: true);
                History.Add(text);
            }
            if (!_lookHalf && mouse >= 0.5f) { _lookHalf = true; Progress(S("w.half"), "patrzenie połowa"); }
        }
        if (step >= 2 && _lookSaid && !_lookDone) { _lookDone = true; Progress(S("w.full"), "patrzenie pełny"); }

        if (step == 2 && Shown(frameMove))
        {
            if (!_moveSaid)
            {
                _moveSaid = true;
                string text = string.Format(S("w.move_step"), StepText(frameMove));
                ModLog.Line("GAME-WINDOW", "krok: chodzenie");
                Speech.Say(text, interrupt: false, context: "choice", allowRepeat: true);
                History.Add(text);
            }
            if (!_moveHalf && move >= 0.5f) { _moveHalf = true; Progress(S("w.half"), "chodzenie połowa"); }
        }
        if (step >= 3 && _moveSaid && !_moveDone) { _moveDone = true; Progress(S("w.full"), "chodzenie pełny"); }
    }

    private static void Progress(string text, string log)
    {
        ModLog.Line("GAME-WINDOW", "pasek: " + log);
        Speech.Say(text, interrupt: false, context: "choice", allowRepeat: true);
    }

    private static bool Shown(GameObject go)
    {
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    private static string StepText(GameObject frame)
    {
        string s = FrameText(frame);
        return s ?? string.Empty;
    }

    public static int StepIndex
    {
        get { try { var t = Tutorial; return t == null ? -1 : t.indexHint; } catch { return -1; } }
    }

    public static bool StepsActive
    {
        get { try { var t = Tutorial; return t != null && t.play && (t.indexHint == 1 || t.indexHint == 2); } catch { return false; } }
    }

    public static float StepProgress
    {
        get
        {
            try
            {
                var t = Tutorial;
                if (t == null) return 0f;
                return t.indexHint == 1 ? t.imageTimeMouse.fillAmount : t.indexHint == 2 ? t.imageTimeMove.fillAmount : 0f;
            }
            catch { return 0f; }
        }
    }

    public static GameObject UseHintObject
    {
        get
        {
            var t = Tutorial;
            if (t == null) return null;
            try
            {
                var h = t.transform.Find("HintInteractive");
                if (h == null || !h.gameObject.activeInHierarchy) return null;
                var look = h.GetComponent<UI_LookOnCamera>();
                if (look != null && look.hide) return null;
                return h.gameObject;
            }
            catch { return null; }
        }
    }

    public static string UseHintText()
    {
        var h = UseHintObject;
        if (h == null) return null;
        try
        {
            string word = null, key = null;
            var tr = h.transform.Find("Frame/Text");
            if (tr != null)
            {
                var loc = tr.GetComponent<Localization_UIText>();
                word = UiText.Collapse((loc != null ? GameText.Of(loc) : tr.GetComponent<UnityEngine.UI.Text>()?.text) ?? string.Empty);
            }
            var kt = h.transform.Find("Frame/Key/T");
            if (kt != null) key = UiText.Collapse(kt.GetComponent<UnityEngine.UI.Text>()?.text ?? string.Empty);
            if (string.IsNullOrEmpty(word)) return S("w.use_hint");
            word = UiText.NormalizeCase(word);
            return string.IsNullOrEmpty(key) ? word : string.Format(S("w.use_key"), word, key);
        }
        catch { return S("w.use_hint"); }
    }

    public static void LateClearHighlights()
    {
        var frame = OpenFrame();
        if (frame == null) return;
        foreach (var (b, label) in Buttons(frame))
        {
            try
            {
                if (b == null || !b.changeNow) continue;
                b.PointerExit();
                ModLog.Verbose("NAV", $"okno gry: zgaszone zaznaczenie kursora na {label}");
            }
            catch { }
        }
    }
}
#endif
