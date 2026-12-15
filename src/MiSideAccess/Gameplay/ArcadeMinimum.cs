#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Gameplay;

public sealed class ArcadeMinimum : IMinigame
{
    private readonly Func<MinigamesAutomate> _get;
    private static ArcadeMinimum _current;

    public ArcadeMinimum(Func<MinigamesAutomate> get) { _get = get; }

    private readonly Func<string> _enterText;
    private readonly Func<bool> _screenOwned;
    private readonly string _exitNote;
    private readonly Func<string> _exitText;

    public ArcadeMinimum(Func<MinigamesAutomate> get, Func<string> enterText, Func<bool> screenOwned, string exitNote, Func<string> exitText = null) : this(get)
    {
        _enterText = enterText;
        _screenOwned = screenOwned;
        _exitNote = exitNote;
        _exitText = exitText;
    }

    public string Id => "automat";
    public bool KeepsWalkFamily => true;

    private static string T(string key) => Strings.T(key);

    public bool Active
    {
        get
        {
            var a = Get();
            if (a == null) return false;
            try { return a.loading || (a.game != null && WorldRefs.Alive(a.game)); } catch { return false; }
        }
    }

    private MinigamesAutomate Get()
    {
        try { var a = _get(); return a != null && WorldRefs.Alive(a) ? a : null; } catch { return null; }
    }

    public string HoldSentence => T("arc.hold");

    public string Controls => T("arc.controls");

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    public string OnModKey(KeyCode key, bool shift, bool alt) => null;

    public void OnStart() { }

    public void OnStop() { }

    private void Entered()
    {
        _texts.Clear();
        _lastScreen = null;
        _menuWas = false;
        _menuSel = -1;
        _sayAt = float.NegativeInfinity;
        string text = null;
        try { text = _enterText?.Invoke(); } catch { }
        if (string.IsNullOrEmpty(text)) text = T("arc.enter");
        ModLog.Line("ARCADE", "wejście: automat ładuje grę");
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, valid: () => Running, maxReturns: 1);
        History.Add(text);
    }

    private void Left()
    {
        ModLog.Line("ARCADE", "wyjście: automat wyłączony, świat wrócił");
        string text = null;
        try { text = _exitText?.Invoke(); } catch { }
        if (string.IsNullOrEmpty(text)) text = T("arc.exit");
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, valid: Speech.NoReturn);
    }

    public void Tick() { }

    public string Answer(int n, bool second)
    {
        if (n == 1 && second) return Controls;
        if (n == 1)
        {
            string menu = MenuText();
            if (menu != null) return menu;
            return _lastScreen != null ? Strings.T("arc.f1", _lastScreen) : T("arc.f1_none");
        }
        return null;
    }

    private readonly Dictionary<string, (string Text, float Since, bool Said)> _texts = new(StringComparer.Ordinal);
    private string _lastScreen;
    private bool _menuWas;
    private int _menuSel = -1;
    private float _scanAt = float.NegativeInfinity;
    private float _sayAt = float.NegativeInfinity;

    public static void Watch()
    {
        if (!SceneKind.IsCovered) { _current = null; return; }
        ArcadeMinimum found = null;
        try
        {
            var list = Scenes.SceneProfiles.Current?.Minigames;
            if (list != null)
                foreach (var m in list)
                    if (m is ArcadeMinimum am && am.Active) { found = am; break; }
        }
        catch { }
        float now = Time.realtimeSinceStartup;
        if (found == null && _current != null)
        {
            if (_lostAt < 0f) _lostAt = now;
            if (now - _lostAt < 1.5f) found = _current;
        }
        else _lostAt = -1f;
        if (found != _current)
        {
            try { _current?.Left(); } catch { }
            _current = found;
            _lostAt = -1f;
            try { _current?.Entered(); } catch { }
        }
        if (_current == null) return;
        try { _current.WatchOwn(); } catch (Exception ex) { ModLog.Verbose("ARCADE", ex.Message); }
    }

    public static void Reset() { _current = null; _lostAt = -1f; }

    private static float _lostAt = -1f;

    public static bool Running => _current != null;

    private void WatchOwn()
    {
        var a = Get();
        if (a == null) return;
        float now = Time.realtimeSinceStartup;
        if (now - _scanAt < 0.25f) return;
        _scanAt = now;

        var fm = FastMenu();
        bool menu = fm != null;
        if (menu)
        {
            int sel = -1;
            try { sel = fm.indexChangeButton; } catch { }
            if (!_menuWas)
            {
                _menuSel = sel;
                string all = MenuText();
                if (all != null) { ModLog.Line("ARCADE", "menu minigry otwarte"); Speech.Say(all, interrupt: true, context: "walk-nav", allowRepeat: true); }
            }
            else if (sel != _menuSel)
            {
                _menuSel = sel;
                string item = MenuItem(fm, sel, withPosition: true);
                if (item != null) Speech.Say(item, interrupt: true, context: "walk-nav", allowRepeat: true);
            }
        }
        else if (_menuWas) ModLog.Line("ARCADE", "menu minigry zamknięte");
        _menuWas = menu;
        if (menu) return;

        GameObject root = null;
        try { root = a.game; } catch { }
        var texts = new List<(string Key, string Text)>();
        try
        {
            var loading = a.textLoadingInfo;
            if (loading != null && loading.gameObject.activeInHierarchy) texts.Add(("ładowanie", UiText.Collapse(loading.text ?? string.Empty)));
        }
        catch { }
        bool owned = false;
        try { owned = _screenOwned != null && _screenOwned(); } catch { }
        if (!owned && root != null && WorldRefs.Alive(root))
        {
            try
            {
                foreach (var t in root.GetComponentsInChildren<UnityEngine.UI.Text>(false))
                {
                    if (t == null || !t.enabled) continue;
                    string s = UiText.Collapse(t.text ?? string.Empty);
                    if (s.Length == 0) continue;
                    texts.Add((t.gameObject.name + "#" + t.GetInstanceID(), s));
                }
            }
            catch { }
        }
        foreach (var (key, s) in texts)
        {
            if (!_texts.TryGetValue(key, out var e) || e.Text != s) { _texts[key] = (s, now, false); continue; }
            if (e.Said || now - e.Since < 0.6f) continue;
            _texts[key] = (s, e.Since, true);
            if (!Wordy(s)) continue;
            if (now - _sayAt < 1.5f) { _texts[key] = (s, e.Since, false); continue; }
            _sayAt = now;
            _lastScreen = s;
            ModLog.Line("ARCADE", $"ekran: {s}");
            Speech.Say(Strings.T("arc.screen", s), interrupt: false, context: "world-text", allowRepeat: true);
        }
    }

    private static bool Wordy(string s)
    {
        int letters = 0;
        foreach (char c in s) if (char.IsLetter(c)) letters++;
        return letters >= 3;
    }

    private static MinigamesFastMenu FastMenu()
    {
        try
        {
            foreach (var f in UnityEngine.Object.FindObjectsOfType<MinigamesFastMenu>())
                if (f != null && f.gameObject.activeInHierarchy && f.enabled) return f;
        }
        catch { }
        return null;
    }

    private string MenuText()
    {
        var fm = FastMenu();
        if (fm == null) return null;
        int n = 0, sel = -1;
        var items = new List<string>();
        try
        {
            sel = fm.indexChangeButton;
            var cases = fm.cases;
            n = cases?.Length ?? 0;
            for (int i = 0; i < n; i++) { string it = MenuItem(fm, i, withPosition: false); if (it != null) items.Add(it); }
        }
        catch { }
        if (items.Count == 0) return null;
        string selText = MenuItem(fm, sel, withPosition: false) ?? "-";
        return Strings.T("arc.menu", string.Join(", ", items), selText);
    }

    private static readonly HashSet<string> ExitLogged = new(StringComparer.Ordinal);

    private static List<string> CaseMethods(MinigamesFastMenu_Case c)
    {
        var list = new List<string>();
        try
        {
            var ev = c?.eventClick;
            if (ev == null) return list;
            int n = ev.GetPersistentEventCount();
            for (int k = 0; k < n; k++) { string m = ev.GetPersistentMethodName(k); if (!string.IsNullOrEmpty(m)) list.Add(m); }
        }
        catch { }
        return list;
    }

    private static bool IsExit(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<MinigamesFastMenu_Case> cases, int i)
    {
        bool any = false;
        for (int k = 0; k < cases.Length; k++)
        {
            var ms = CaseMethods(cases[k]);
            if (ms.Count > 0) any = true;
            if (k == i && ms.Any(m => m.Contains("StopGame", StringComparison.OrdinalIgnoreCase) || m.Contains("Exit", StringComparison.OrdinalIgnoreCase)))
            {
                if (ExitLogged.Add("m" + i)) ModLog.Line("ARC", $"pozycja {i + 1}: wyjście według metody gry ({string.Join(", ", ms)})");
                return true;
            }
        }
        if (any) return false;
        if (i == cases.Length - 1 && ExitLogged.Add("p" + i)) ModLog.Line("ARC", $"pozycja {i + 1}: menu bez danych o metodach; wyjście według miejsca (ostatnia)");
        return i == cases.Length - 1;
    }

    private string MenuItem(MinigamesFastMenu fm, int i, bool withPosition)
    {
        try
        {
            var cases = fm.cases;
            if (cases == null || i < 0 || i >= cases.Length || cases[i] == null) return null;
            var c = cases[i];
            var rect = c.caseRect;
            string s = null;
            if (rect != null)
            {
                var t = rect.GetComponentInChildren<UnityEngine.UI.Text>(true);
                s = UiText.Collapse(t?.text ?? string.Empty);
            }
            if (string.IsNullOrEmpty(s)) s = Strings.T("arc.item_n", i + 1);
            if (c.isLock) s = Strings.T("arc.locked", s);
            if (_exitNote != null && IsExit(cases, i)) s += ", " + _exitNote;
            return withPosition ? Strings.T("arc.menu_item", s, i + 1, cases.Length) : s;
        }
        catch { return null; }
    }
}
#endif
