#if FULL
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using UnityEngine;

namespace MiSideAccess.Screens.Full;

public static class EndingMenu
{
    private static string S(string key) => EndingMenuStrings.Get(key);

    internal const bool ReadSafeDigits = false;

    public static bool Active { get; private set; }
    public static float StartedAt { get; private set; } = -1f;

    public static bool CutsceneOver => Active && Time.realtimeSinceStartup - StartedAt > 14f;

    public static bool MenuShown
    {
        get
        {
            var m = GameRefs.Menu;
            try { return m != null && m.rectMenu != null && m.rectMenu.gameObject.activeInHierarchy; } catch { return false; }
        }
    }

    private static int _step;
    private static string _last;
    private static bool _noteSaid, _focusFreed, _shownLogged;
    private static float _shotAt = -1f;
    private static readonly HashSet<string> Shots = new(StringComparer.Ordinal);

    internal static int Said => _step;
    internal static bool NoteSaid => _noteSaid;

    public static void OnScene(int buildIndex)
    {
        if (buildIndex == SceneKind.MenuIndex && Active && Time.realtimeSinceStartup - StartedAt < 3f) return;
        Active = false;
        StartedAt = -1f;
        _step = 0;
        _last = null;
        _noteSaid = _focusFreed = _shownLogged = false;
        _shotAt = -1f;
        Shots.Clear();
    }

    public static void Tick()
    {
        if (!SceneKind.IsMenu) return;
        var m = GameRefs.Menu;
        if (m == null) return;
        bool fin = false;
        try { fin = m.final; } catch { }
        if (fin && !Active) Begin();
        if (!Active) return;
        float t = Time.realtimeSinceStartup - StartedAt;
        foreach (var at in new[] { 0.3f, 0.8f, 1.7f, 3f, 5.2f, 6.5f, 8.1f, 9f, 12f, 13.6f, 15.3f, 18f })
            if (t >= at && Shots.Add(at.ToString("F1", System.Globalization.CultureInfo.InvariantCulture))) A11y.RealTime.FrameProbe.Shot(FormattableString.Invariant($"menu-po-koncu-{at:F1}"));
        if (_step == 0 && t >= 0.2f)
        {
            _step = 1;
            _last = S("b.scene");
            ModLog.Line("MENU-ENDING", "scenka: pierwsze zdanie (kluczowa chwila)");
            SceneBeats.Important("menu.ending", _last, valid: SceneValid, maxReturns: 1, explain: false, keyMoment: true);
        }
        if (_step == 1 && t >= 5.13f) { _step = 2; Line("s.console"); }
        if (_step == 2 && t >= 8.27f)
        {
            _step = 3;
            string name = CartridgeName();
            ModLog.Line("MENU-ENDING", $"napis na kasecie: {(name == null ? "brak" : name.Length + " znaków")}");
            _last = name != null ? EndingMenuStrings.F("s.cartridge", name) : S("s.cartridge_plain");
            SceneBeats.Once("menu.ending.cart", _last, valid: SceneValid, maxReturns: 1);
        }
        if (!_shownLogged && MenuShown)
        {
            _shownLogged = true;
            ModLog.Line("MENU-ENDING", FormattableString.Invariant($"ramka menu widoczna po {t:F1} s"));
        }
    }

    private static void Line(string key)
    {
        _last = S(key);
        SceneBeats.Once("menu.ending." + key, _last, valid: SceneValid, maxReturns: 1);
    }

    private static bool SceneValid() => Active && Time.realtimeSinceStartup - StartedAt < 17f;

    public static bool HoldsSpeech => Active && Time.realtimeSinceStartup - StartedAt < 25f;

    private static void Begin()
    {
        Active = true;
        StartedAt = Time.realtimeSinceStartup;
        bool cont = false, timeOn = false;
        int nameLen = -1, changed = 0;
        string shot = "brak";
        try { cont = Il2Cpp.GlobalAM.ExistsData("Continue"); } catch { }
        try { timeOn = Il2Cpp.GlobalGame.timeGameplay; } catch { }
        try { nameLen = (Il2Cpp.GlobalGame.namePlayer ?? string.Empty).Length; } catch { }
        try { var tex = Il2Cpp.GlobalGame.screenCapture; if (tex != null) shot = tex.width + "×" + tex.height; } catch { }
        try
        {
            string dir = Path.Combine(Application.persistentDataPath, "Save");
            if (Directory.Exists(dir))
                foreach (var f in Directory.GetFiles(dir))
                    if ((DateTime.Now - File.GetLastWriteTime(f)).TotalSeconds < 60) changed++;
        }
        catch { }
        ModLog.Line("MENU-ENDING", $"menu po zakończeniu gry: Continue {(cont ? "JEST" : "skasowane przez grę")}, plików zapisu zmienionych w ostatniej minucie {changed}, czas gry {(timeOn ? "liczony (napis końcowy z czasem)" : "nieliczony (wczytany rozdział)")}, imię {nameLen} znaków, zrzut ekranu {shot}");
    }

    private static string CartridgeName()
    {
        try
        {
            var tx = GameRefs.Menu?.textNameCartridge;
            if (tx == null) return null;
            string s = UI.UiText.Collapse(tx.text ?? string.Empty).Trim();
            return s.Length > 0 ? s : null;
        }
        catch { return null; }
    }

    public static string Answer() => _last != null ? _last + " " + S("msg.wait") : S("msg.wait");

    public static string BusyText => S("msg.wait");

    public static bool MuteFocus(GameObject cur)
    {
        if (!Active || _focusFreed || cur == null) return false;
        GameObject start = null;
        try { start = GameRefs.Menu?.startCaseEnding; } catch { }
        if (start != null && cur.Pointer == start.Pointer) return true;
        if (MenuShown) { _focusFreed = true; ModLog.Line("MENU-ENDING", "gra przeniosła zaznaczenie z przycisku bez działania"); }
        return false;
    }

    public static bool EnterOnMuted()
    {
        if (!Active || _focusFreed) return false;
        GameObject cur = null, start = null;
        try { cur = GameRefs.MenuButtons?.caseChangeNow; start = GameRefs.Menu?.startCaseEnding; } catch { }
        if (cur == null || start == null || cur.Pointer != start.Pointer) return false;
        Speech.Say(S("msg.auto"), interrupt: true, context: "busy");
        return true;
    }

    private static bool _stayReturn, _topNoteSaid;

    internal static void NoteStayBranch() => _stayReturn = true;

    public static string TopNote()
    {
        if (!_stayReturn || _topNoteSaid) return null;
        string name = null;
        try
        {
            var ctx = MenuModel.Build("loc:Location Menu");
            var go = ctx != null && ctx.Items.Count > 0 ? ctx.Items[0].Go : null;
            if (go == null || !go.activeInHierarchy) return null;
            if (go.name == "Button Continue" || go.name == "Button NewGame" || go.name == "Button Load") return null;
            name = UI.UiText.NormalizeCase(go.GetComponentInChildren<UnityEngine.UI.Text>()?.text ?? string.Empty).Trim();
        }
        catch { return null; }
        if (string.IsNullOrEmpty(name) || UI.UiText.IsMissingTranslation(name)) return null;
        _topNoteSaid = true;
        ModLog.Line("MENU-TOP", $"F1: zdanie o nowej pozycji na górze menu: {name}");
        return Localization.Strings.T("menu.new_top", name);
    }

    public static string MainMenuNote()
    {
        if (!Active || _noteSaid) return null;
        _noteSaid = true;
        ModLog.Line("MENU-ENDING", "F1: zdanie o zniknięciu Kontynuuj");
        return S("msg.note");
    }
}

internal static class EndingMenuStrings
{
    internal const string Table = "endingmenu";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["b.scene"] = "Dłoń Mity wystukuje kod na sejfie. W środku stoi konsola, a na jej ekranie widać twój pokój.",
        ["s.console"] = "Mita bierze konsolę do rąk.",
        ["s.cartridge"] = "Wyjmuje z niej kasetę z napisem {0} i ekran gaśnie. Mita się uśmiecha.",
        ["s.cartridge_plain"] = "Wyjmuje z niej kasetę i ekran gaśnie. Mita się uśmiecha.",
        ["msg.wait"] = "Trwa scenka po końcu gry; menu pojawi się samo.",
        ["msg.auto"] = "Za chwilę gra sama przejdzie dalej.",
        ["msg.note"] = "Po końcu gry przycisk Kontynuuj zniknął; rozdziały są w menu Wczytaj grę.",
    };

    public static string Get(string key) => Localization.Lang.Lookup(Table, key, T);

    public static string F(string key, params object[] a)
    {
        string s = Get(key);
        if (s == null) return null;
        try { return string.Format(s, a); } catch { return s; }
    }
}
#endif
