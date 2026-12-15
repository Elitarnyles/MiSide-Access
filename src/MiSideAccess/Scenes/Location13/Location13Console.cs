#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.UI;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location13;

internal sealed class ConsoleHost
{
    public int SceneIndex;
    public string Id;
    public Func<GamesCore_Main> FindMain;
    public Func<ObjectInteractive> Seat;
    public Func<string> Paper;
    public Func<bool> FlashLeft;
    public string ArcadeAchievement;
    public bool InScene => SceneKind.BuildIndex == SceneIndex && SceneKind.IsCovered;
}

internal sealed class Location13Console : IMinigame
{
    private readonly ConsoleHost _h;

    public Location13Console(Location13Profile p)
    {
        _h = new ConsoleHost
        {
            SceneIndex = SceneKind.SeventeenthLocationIndex,
            Id = "konsola15",
            FindMain = () => p.O.Go(Location13Profile.ConsoleGame)?.GetComponent<GamesCore_Main>(),
            Seat = () => p.Usable(Location13Profile.Pc) ? p.O.Go(Location13Profile.Pc)?.GetComponent<ObjectInteractive>() : null,
            ArcadeAchievement = "ACHI_logA",
        };
    }

    public Location13Console(ConsoleHost host) { _h = host; }

    public string Id => _h.Id;
    private static string S(string key) => Location13Strings.Get(key);
    private static string F(string key, params object[] a) => Location13Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    internal enum Screen { None, Start, Entry, DontEntry, Folders, Input, Game, Switch, Reload }

    internal int Fails { get; private set; }
    internal int ModPresses { get; private set; }
    internal bool LoginOk { get; private set; }
    internal bool VersionOk { get; private set; }
    internal bool AutoUsed { get; private set; }
    internal Screen Cur => _screen;

    public void Reset()
    {
        _gm = null;
        _gmAt = float.NegativeInfinity;
        _screen = Screen.None;
        _screenText = null;
        _textSaid = null;
        _textAt = -1f;
        _cursorWas = -1;
        _litWas = -1;
        _fieldWas = null;
        _buttonWas = -1;
        _folderWas = -1;
        _active = false;
        _introSaid = false;
        _gameSaid = false;
        _auto = false;
        _autoAskAt = -1f;
        _autoNext = -1f;
        _press = null;
        _pressFrame = -1;
        _pressAt = -1f;
        Fails = ModPresses = 0;
        LoginOk = VersionOk = AutoUsed = false;
        _flashNoted = _flashPassed = _flashStopSaid = false;
        _flashStopAt = -1f;
        _flashTaking = _flashTakenByAuto = false;
        _flashPressAt = -1f;
        _flashText = null;
        _flashSince = 0.0;
        _protectUntil = -1f;
        _playerKeyAt = -10f;
        F1FlashRepeats = 0;
        _dontEntryWas = false;
        _keyAt = -1f;
        _keyName = null;
        _inputKeysSaid = false;
        _readyLogged = false;
        _logSaid = false;
        _arcadePassed = _arcadeStopped = _arcadeStopSaid = _arcadeWon = _pausedByKey = false;
        _arcadeStopAt = -1f;
        _arcadeText = null;
        _arcadeSince = 0.0;
        _arcadeAch = null;
        _arcadeAchFrom = null;
        _arcadeSaveAt = -10f;
        F1ArcadeRepeats = KeyPauses = KeyResumes = 0;
        HandInputBridge.CtrlGuard = false;
    }

    private GamesCore_Main _gm;
    private float _gmAt = float.NegativeInfinity;

    internal GamesCore_Main Gm
    {
        get
        {
            if (_gm != null && WorldRefs.Alive(_gm)) return _gm;
            _gm = null;
            if (Now - _gmAt < 1f) return null;
            _gmAt = Now;
            try { _gm = _h.FindMain(); } catch { }
            return _gm;
        }
    }

    private GameObject Under(string rel)
    {
        var gm = Gm;
        try { var t = gm != null ? gm.transform.Find(rel) : null; return t != null ? t.gameObject : null; } catch { return null; }
    }

    private GameObject ScreenGame => Under("Interface/ScreenGame");
    private GameObject ScreenSwitch => Under("Interface/ScreenSwitch");
    private GameObject ScreenReload => Under("Interface/ScreenReload");

    private static bool On(GameObject go)
    {
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    private Screen ReadScreen()
    {
        var gm = Gm;
        if (gm == null) return Screen.None;
        try
        {
            if (On(ScreenReload)) return Screen.Reload;
            if (On(ScreenSwitch)) return Screen.Switch;
            if (On(ScreenGame)) return Screen.Game;
            if (On(gm.screenInput)) return Screen.Input;
            if (On(gm.screenFolders)) return Screen.Folders;
            if (On(gm.screenDontEntry)) return Screen.DontEntry;
            if (On(gm.screenEntry)) return Screen.Entry;
            if (On(gm.screenStart)) return Screen.Start;
        }
        catch { }
        return Screen.None;
    }

    private static string TextOf(GameObject screen)
    {
        if (screen == null) return null;
        try
        {
            var parts = new List<string>();
            foreach (var n in new[] { "Text", "Text 1", "Text 2" })
            {
                var t = screen.transform.Find(n);
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                var tx = t.GetComponent<Text>();
                if (tx == null) continue;
                string s = UiText.Collapse(Location2.Location2Profile.TextOf(tx) ?? string.Empty);
                if (s.Length > 0) parts.Add(s);
            }
            return parts.Count == 0 ? null : string.Join(" ", parts);
        }
        catch { return null; }
    }

    private GameObject ScreenGo(Screen s)
    {
        var gm = Gm;
        if (gm == null) return null;
        try
        {
            return s switch
            {
                Screen.Start => gm.screenStart,
                Screen.Entry => gm.screenEntry,
                Screen.DontEntry => gm.screenDontEntry,
                Screen.Folders => gm.screenFolders,
                Screen.Input => gm.screenInput,
                Screen.Game => ScreenGame,
                Screen.Switch => ScreenSwitch,
                Screen.Reload => ScreenReload,
                _ => null,
            };
        }
        catch { return null; }
    }

    private bool _active;

    public bool Active
    {
        get
        {
            if (!_h.InScene) return false;
            string clip = Location13Profile.PlayerClip();
            return clip != null && clip.Contains("PC") && !clip.Contains("StopPC");
        }
    }

    public string HoldSentence => _screen == Screen.Game ? QuadLinerAuto.Intro() : S("c.hold");
    public string Controls => S("c.hold");

    public void OnStart()
    {
        EnsurePatches();
        ModLog.Line("CONSOLE", "gracz siada przy konsoli");
        string s = _introSaid ? S("c.hold") : S("c.intro");
        _introSaid = true;
        Speech.Say(s, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
        History.Add(s);
    }

    public void OnStop()
    {
        ModLog.Line("CONSOLE", "gracz wstaje od konsoli");
        HandInputBridge.CtrlGuard = false;
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => true;

    public void Tick() { }

    public string Answer(int n, bool second)
    {
        if (n == 3) { string p = null; try { p = _h.Paper?.Invoke(); } catch { } return p; }
        if (n != 1) return null;
        string full = FullScreen() ?? S("c.hold");
        string log = LogLines();
        string res = log != null ? full + " " + F("c.log_last", log) : full;
        string ar = ArcadeRepeat();
        if (ar != null)
        {
            F1ArcadeRepeats++;
            ModLog.Line("CONSOLE-ARCADE", "F1: zdanie o grze zręcznościowej powtórzone");
            res = ar + " " + res;
        }
        string fl = FlashRepeat();
        if (fl == null) return res;
        F1FlashRepeats++;
        ModLog.Line("CONSOLE-FLASH", "F1: zdanie o pendrivie powtórzone");
        return fl + " " + res;
    }

    private string FlashRepeat()
    {
        var gm = Gm;
        if (gm == null) return null;
        int kind = ConsoleFlashCore.F1Kind(_screen == Screen.Folders, FlashLeftNow() && !FlashInSave(), _flashPassed, _auto, _flashTaking);
        if (kind == 0) return null;
        if (kind == 3) return S("c.auto_flash_take");
        string folder = FlashFolderName(gm, FolderItems(gm), out _);
        return kind == 1 ? F("c.auto_flash_stop", folder) : F("c.flash_note", folder);
    }

    private string LogLines()
    {
        try
        {
            var tx = Gm?.textLog;
            if (tx == null || !tx.gameObject.activeInHierarchy) return null;
            var lines = (tx.text ?? string.Empty).Replace("\r", string.Empty).Split('\n').Select(l => UiText.Collapse(l).Trim()).Where(l => l.Length > 0).ToList();
            if (lines.Count == 0) return null;
            return string.Join("; ", lines.Skip(Math.Max(0, lines.Count - 2)));
        }
        catch { return null; }
    }

    private bool _logSaid;

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (_screen == Screen.Game && shift && !alt && key == Keys.ItemRead) return QuadLinerAuto.Toggle() ?? HoldSentence;
        if (shift && !alt && key == Keys.ItemRead) return KeyToggle();
        if (key == Keys.Use)
        {
            if (shift) return AutoRequest();
            if (_screen == Screen.Input) return MinigameHost.Silent;
            Press("Interactive", "Enter gracza");
            return MinigameHost.Silent;
        }
        if (key == Keys.ItemRead && !shift) return CursorText() ?? FullScreen() ?? S("c.hold");
        if (key == Keys.ItemDescribe) return FullScreen() ?? S("c.hold");
        if (key == Keys.Back) return _screen == Screen.Input ? MinigameHost.Silent : S("c.back");
        return HoldSentence;
    }

    private static string SphereName(int i) => S("s" + i) ?? (S("c.sphere_n") + i);

    private bool Lit(GamesCore_Main gm, int i)
    {
        try
        {
            var sp = gm.spheres[i];
            var go = sp?.sphere;
            if (go == null) return false;
            var img = go.GetComponent<Image>();
            return img != null && img.sprite != null && gm.spheresActive != null && img.sprite.Pointer == gm.spheresActive.Pointer;
        }
        catch { return false; }
    }

    private bool SpheresReady(GamesCore_Main gm)
    {
        try
        {
            if (gm.spheres == null || gm.spheres.Length < 15) return false;
            for (int i = 1; i <= 14; i++) if (gm.spheres[i]?.sphere == null) return false;
            return true;
        }
        catch { return false; }
    }

    private string SphereText(GamesCore_Main gm, int i)
    {
        if (i < 1 || i > 14) return null;
        var parts = new List<string>();
        try
        {
            var sp = gm.spheres[i];
            void Nb(int j, string dir) { if (j >= 1 && j <= 14) parts.Add(F("c.nb", S(dir), SphereName(j))); }
            Nb(sp.indexSphereRight, "c.nb_right");
            Nb(sp.indexSphereLeft, "c.nb_left");
            Nb(sp.indexSphereUp, "c.nb_up");
            Nb(sp.indexSphereDown, "c.nb_down");
        }
        catch { }
        string head = F("c.sphere", WalkNav.Capital(SphereName(i)), S(Lit(gm, i) ? "c.lit" : "c.unlit"));
        return parts.Count > 0 ? head + " " + string.Join("; ", parts) + "." : head;
    }

    private (int Count, string List) LitState(GamesCore_Main gm)
    {
        var names = new List<string>();
        for (int i = 1; i <= 14; i++) if (Lit(gm, i)) names.Add(SphereName(i));
        return (names.Count, string.Join(", ", names));
    }

    private List<(GameObject Item, GamesCore_Main_Folder Folder)> FolderItems(GamesCore_Main gm)
    {
        var res = new List<(GameObject, GamesCore_Main_Folder)>();
        try
        {
            var items = gm.foldersInstantiate;
            var cur = gm.foldersCreate;
            var defs = new List<GamesCore_Main_Folder>();
            if (cur?.folders != null) foreach (var f in cur.folders) if (f != null && !f.dontShow) defs.Add(f);
            if (items == null) return res;
            for (int i = 0; i < items.Count; i++) res.Add((items[i], i < defs.Count ? defs[i] : null));
        }
        catch { }
        return res;
    }

    private static string ItemText(GameObject item)
    {
        if (item == null) return null;
        try
        {
            var tx = item.GetComponentInChildren<Text>(true);
            string s = tx != null ? UiText.Collapse(Location2.Location2Profile.TextOf(tx) ?? string.Empty) : string.Empty;
            return s.Length == 0 ? null : s;
        }
        catch { return null; }
    }

    private GamesCore_InputField Field()
    {
        var gm = Gm;
        try { return gm?.screenInput != null ? gm.screenInput.GetComponentInChildren<GamesCore_InputField>(true) : null; } catch { return null; }
    }

    private static string Typed(GamesCore_InputField f)
    {
        try
        {
            var list = f.fieldCharsNow;
            if (list == null || list.Count == 0) return S("c.empty");
            var parts = new List<string>();
            for (int i = 0; i < list.Count; i++)
            {
                string c = list[i]?.charInput ?? string.Empty;
                if (c == ",") parts.Add(S("c.comma"));
                else if (string.IsNullOrWhiteSpace(c) || c == "_") parts.Add(S("c.empty"));
                else parts.Add(c);
            }
            return string.Join(" ", parts);
        }
        catch { return S("c.empty"); }
    }

    private static string ButtonName(int b) => b >= 0 && b <= 9 ? F("c.btn_digit", b) : b == 10 ? S("c.btn_back") : b == 11 ? S("c.btn_enter") : "?";

    private string CursorText()
    {
        var gm = Gm;
        if (gm == null) return null;
        try
        {
            switch (_screen)
            {
                case Screen.Entry:
                    return SpheresReady(gm) ? SphereText(gm, gm.indexInstantiate) : null;
                case Screen.Folders:
                {
                    var items = FolderItems(gm);
                    int c = gm.indexInstantiate;
                    return c >= 0 && c < items.Count ? F("c.folder_item", ItemText(items[c].Item)) : null;
                }
                case Screen.Input:
                {
                    var f = Field();
                    if (f == null) return null;
                    return F("c.input", Typed(f), ButtonName(f.indexButtonNow));
                }
            }
        }
        catch { }
        return null;
    }

    private string FullScreen()
    {
        var gm = Gm;
        if (gm == null) return null;
        string text = TextOf(ScreenGo(_screen));
        try
        {
            switch (_screen)
            {
                case Screen.Entry:
                {
                    if (!SpheresReady(gm)) return text != null ? F("c.screen", text) : null;
                    var (n, list) = LitState(gm);
                    string s = (text != null ? F("c.screen", text) + " " : string.Empty) + F("c.entry", SphereName(gm.indexInstantiate)) + " " + S("c.graph");
                    s += " " + (n > 0 ? F("c.lit_list", list) : F("c.lit_count", 0));
                    return s;
                }
                case Screen.Folders:
                {
                    var items = FolderItems(gm);
                    int c = gm.indexInstantiate;
                    var names = items.Select(it => ItemText(it.Item) ?? "?").ToList();
                    string sel = c >= 0 && c < names.Count ? names[c] : "?";
                    return (text != null ? F("c.screen", text) + " " : string.Empty) + F("c.folders", sel, names.Count) + " " + string.Join("; ", names) + ".";
                }
                case Screen.Input:
                {
                    var f = Field();
                    string s = (text != null ? F("c.screen", text) + " " : string.Empty) + (f != null ? F("c.input", Typed(f), ButtonName(f.indexButtonNow)) : string.Empty);
                    bool can = false;
                    try { can = f != null && f.canInput; } catch { }
                    if (f != null && !can) s += " " + S("c.input_wait");
                    s += " " + S("c.input_keys");
                    return s;
                }
                case Screen.Game:
                    return S("c.game");
            }
        }
        catch { }
        return text != null ? F("c.screen", text) : null;
    }

    private Screen _screen;
    private string _screenText, _textSaid;
    private float _textAt = -1f;
    private int _cursorWas = -1, _litWas = -1, _buttonWas = -1, _folderWas = -1;
    private string _fieldWas;
    private bool _introSaid, _gameSaid, _dontEntryWas, _readyLogged, _inputKeysSaid;
    private float _arcadeFindAt = -10f;

    internal void Watch()
    {
        if (!_h.InScene) return;
        PressHousekeeping();
        bool act = Active;
        if (act != _active) _active = act;
        var gm = Gm;
        if (gm == null) return;
        EnsurePatches();
        NotePlayerKey();
        if (!_logSaid && act && LogLines() != null) { _logSaid = true; Say(S("c.log")); }
        var sc = ReadScreen();
        if (sc != _screen)
        {
            ModLog.Line("CONSOLE-SCREEN", $"{_screen} -> {sc}");
            if (_screen == Screen.Game)
            {
                HandInputBridge.CtrlGuard = false;
                QuadLinerAuto.Detach();
                string exit = ExitSentence();
                ModLog.Line("CONSOLE-ARCADE", $"wyjście z gry zręcznościowej: automat konsoli {(_auto ? "prowadzi dalej (gracz poprosił w grze)" : _pausedByKey ? "zatrzymany Shift z Home" : _arcadeStopped ? "stoi po zatrzymaniu przy grze (rusza na Shift z Enterem dwa razy)" : "nie prowadził")}; wygrana w tym wczytaniu: {(_arcadeWon ? "tak" : "nie")}");
                Say(exit);
            }
            _screen = sc;
            _screenText = null;
            _textSaid = null;
            _textAt = Now;
            _cursorWas = _litWas = _buttonWas = _folderWas = -1;
            _fieldWas = null;
            if (sc == Screen.Game)
            {
                HandInputBridge.EnsureNamed();
                HandInputBridge.CtrlGuard = true;
                if (!_arcadePassed) { _arcadePassed = true; ModLog.Line("CONSOLE-ARCADE", "gra zręcznościowa otwarta: automat konsoli w tym wczytaniu już przy niej nie stanie"); }
                QuadLinerAuto.Attach(Arcade());
                if (!_gameSaid) { _gameSaid = true; Say(QuadLinerAuto.Intro()); }
            }
            if (sc == Screen.DontEntry && !_dontEntryWas)
            {
                Fails++;
                ModLog.Line("CONSOLE-LOGIN", $"logowanie nieudane ({Fails}. raz)");
                SceneBeats.Important("l13.fail" + Fails, S("c.fail"), maxReturns: 1);
            }
            if (sc == Screen.Folders && !LoginOk) { LoginOk = true; ModLog.Line("CONSOLE-LOGIN", "logowanie udane: foldery"); }
            if (sc == Screen.Input && !_inputKeysSaid) { _inputKeysSaid = true; Say(S("c.input_keys")); }
        }
        _dontEntryWas = sc == Screen.DontEntry;
        if (sc == Screen.Game)
        {
            if (!QuadLinerAuto.Attached && Now - _arcadeFindAt > 0.5f) { _arcadeFindAt = Now; QuadLinerAuto.Attach(Arcade()); }
            string ql = QuadLinerAuto.Tick();
            if (ql != null) Say(ql);
            if (!_arcadeWon && QuadLinerAuto.Attached && QuadLinerAuto.Wins > 0) { _arcadeWon = true; ModLog.Line("CONSOLE-ARCADE", "gra zręcznościowa wygrana w tym wczytaniu: automat konsoli już przy niej nie stanie"); }
        }
        string text = TextOf(ScreenGo(sc));
        if (text != _screenText) { _screenText = text; _textAt = Now; }
        else if (text != null && text != _textSaid && Now - _textAt > 0.6f && sc != Screen.Game && sc != Screen.None)
        {
            _textSaid = text;
            ModLog.Line("CONSOLE-TEXT", $"{sc}: {text}");
            if (sc != Screen.DontEntry)
            {
                string read = F("c.screen", text);
                if (act) Say(read);
                else
                {
                    float at = Now;
                    Speech.Say(read, interrupt: false, context: "console", valid: () => Now - at < 2f, maxReturns: 0);
                    History.Add(read);
                }
            }
        }
        try
        {
            switch (sc)
            {
                case Screen.Entry:
                    if (!SpheresReady(gm)) break;
                    if (!_readyLogged) { _readyLogged = true; ModLog.Line("CONSOLE", "ekran logowania: kółka gotowe"); }
                    int c = gm.indexInstantiate;
                    if (c != _cursorWas)
                    {
                        if (_cursorWas >= 0) Say(SphereText(gm, c));
                        else Say(F("c.entry", SphereName(c)));
                        _cursorWas = c;
                    }
                    var (n, list) = LitState(gm);
                    if (n != _litWas)
                    {
                        if (_litWas >= 0 && n > _litWas) { Say(F("c.lit_list", list)); ModLog.Line("CONSOLE-LIT", $"zapalone {n}: {list}"); }
                        else if (_litWas >= 0 && n < _litWas) { Say(n > 0 ? F("c.lit_list", list) : F("c.lit_count", 0)); ModLog.Line("CONSOLE-LIT", $"zapalone mniej: {n}"); }
                        _litWas = n;
                    }
                    break;
                case Screen.Folders:
                {
                    var items = FolderItems(gm);
                    int fc = gm.indexInstantiate;
                    if (fc != _folderWas && fc >= 0 && fc < items.Count)
                    {
                        string name = ItemText(items[fc].Item);
                        if (name != null) { Say(F("c.folder_item", name)); _folderWas = fc; }
                    }
                    bool itemRead = ConsoleFlashCore.ItemRead(items.Count, fc, _folderWas);
                    if (_flashPassed && !_flashStopSaid && !_auto)
                    {
                        string folder = FlashFolderName(gm, items, out bool known);
                        if (ConsoleFlashCore.SayNow(known, itemRead, Now - _flashStopAt))
                        {
                            _flashStopSaid = true;
                            SayFlash(F("c.auto_flash_stop", folder), $"zdanie zatrzymanego automatu ({(known ? "z napisem folderu" : "opis zastępczy")}, po odczycie pozycji: {(itemRead ? "tak" : "nie")})");
                        }
                    }
                    if (!_flashNoted && !_auto && FlashLeftNow() && !FlashInSave())
                    {
                        if (_flashStopAt < 0f) _flashStopAt = Now;
                        string folder = FlashFolderName(gm, items, out bool known);
                        if (ConsoleFlashCore.SayNow(known, itemRead, Now - _flashStopAt))
                        {
                            _flashNoted = true;
                            SayFlash(F("c.flash_note", folder), $"lista folderów: pozycja z pendrive’em do kolekcji jeszcze w konsoli (przypomnienie, {(known ? "z napisem folderu" : "opis zastępczy")}, po odczycie pozycji: {(itemRead ? "tak" : "nie")})");
                        }
                    }
                    if (_arcadeStopped && !_arcadeStopSaid && !_auto)
                    {
                        string t = ArcadeSentence(gm, items, out bool known, out bool here);
                        if (ConsoleFlashCore.SayNow(known || here, itemRead, Now - _arcadeStopAt))
                        {
                            _arcadeStopSaid = true;
                            SayFlash(t, $"zdanie: automat stoi w folderach przy grze zręcznościowej ({(here ? "gra na tej liście" : known ? "z napisem folderu" : "opis zastępczy")}, po odczycie pozycji: {(itemRead ? "tak" : "nie")})", valid: () => _screen == Screen.Folders && _arcadeStopped && !_auto);
                        }
                    }
                    break;
                }
                case Screen.Input:
                {
                    var f = Field();
                    if (f == null) break;
                    int b = f.indexButtonNow;
                    if (b != _buttonWas) { if (_buttonWas >= 0) Say(ButtonName(b) + "."); _buttonWas = b; }
                    string typed = Typed(f);
                    if (typed != _fieldWas)
                    {
                        if (_fieldWas != null) Say(F("c.typed", typed));
                        ModLog.Line("CONSOLE-FIELD", $"pole: {typed}");
                        _fieldWas = typed;
                    }
                    break;
                }
            }
        }
        catch (Exception ex) { ModLog.Verbose("CONSOLE", "watch: " + ex.Message); }
        KeyFeedback(gm, sc);
        AutoTick(gm, sc);
    }

    private float _keyAt = -1f;
    private string _keyName;
    private Screen _keyScreen;
    private string _keyState;

    private string StateKey(GamesCore_Main gm, Screen sc)
    {
        try
        {
            switch (sc)
            {
                case Screen.Entry: return SpheresReady(gm) ? gm.indexInstantiate + "/" + LitState(gm).Count : null;
                case Screen.Folders: return gm.indexInstantiate + "/" + FolderItems(gm).Count;
                case Screen.Input: { var f = Field(); return f != null ? f.indexButtonNow + "/" + Typed(f) : null; }
            }
        }
        catch { }
        return null;
    }

    private void KeyFeedback(GamesCore_Main gm, Screen sc)
    {
        if (!Active || _auto || _press != null || sc == Screen.Game || sc == Screen.None || sc == Screen.Start || sc == Screen.DontEntry) { _keyAt = -1f; return; }
        string pressed = null;
        try
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.UpArrow) || UnityEngine.Input.GetKeyDown(KeyCode.W)) pressed = "up";
            else if (UnityEngine.Input.GetKeyDown(KeyCode.DownArrow) || UnityEngine.Input.GetKeyDown(KeyCode.S)) pressed = "down";
            else if (UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow) || UnityEngine.Input.GetKeyDown(KeyCode.A)) pressed = "left";
            else if (UnityEngine.Input.GetKeyDown(KeyCode.RightArrow) || UnityEngine.Input.GetKeyDown(KeyCode.D)) pressed = "right";
            else if (UnityEngine.Input.GetKeyDown(KeyCode.E) || UnityEngine.Input.GetKeyDown(KeyCode.Space)) pressed = "use";
        }
        catch { }
        if (pressed != null)
        {
            _keyAt = Now;
            _keyName = pressed;
            _keyScreen = sc;
            _keyState = StateKey(gm, sc);
            return;
        }
        if (_keyAt < 0f || Now - _keyAt < 0.35f) return;
        _keyAt = -1f;
        if (sc != _keyScreen || _keyState == null) return;
        string now = StateKey(gm, sc);
        if (now != _keyState) return;
        string say;
        if (sc == Screen.Entry && _keyName != "use") say = S("c.no_sphere");
        else if (sc == Screen.Folders && (_keyName == "up" || _keyName == "down")) say = S("c.list_end");
        else say = S("c.no_change");
        ModLog.Line("CONSOLE-KEY", $"klawisz gry „{_keyName}” bez skutku na ekranie {sc}: {say}");
        Say(say);
    }

    private static void Say(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        bool queue = ConsoleFlashCore.Queue(Now, _protectUntil, _playerKeyAt);
        if (queue) ModLog.Line("CONSOLE-FLASH", $"zdanie o pendrivie brzmi: odczyt w kolejce, bez przerywania: {text}");
        Speech.Say(text, interrupt: !queue, context: "console", allowRepeat: true, maxReturns: 0);
        History.Add(text);
    }

    private static float _protectUntil = -1f, _playerKeyAt = -10f;
    private string _flashText;
    private double _flashSince;

    internal string FlashText => _flashText;
    internal double FlashSince => _flashSince;
    internal int F1FlashRepeats { get; private set; }

    private void SayFlash(string text, string why, float spare = 3f, Screen screen = Screen.Folders, Func<bool> valid = null)
    {
        if (valid != null) { _arcadeText = text; _arcadeSince = Speech.Clock - 0.05; }
        else { _flashText = text; _flashSince = Speech.Clock - 0.05; }
        _protectUntil = Now + (float)Speech.EstimateSeconds(text) + spare;
        ModLog.Line(valid != null ? "CONSOLE-ARCADE" : "CONSOLE-FLASH", why);
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, valid: valid ?? (() => _screen == screen && FlashLeftNow()), maxReturns: 1, important: true);
        History.Add(text);
    }

    private static void NotePlayerKey()
    {
        try
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.UpArrow) || UnityEngine.Input.GetKeyDown(KeyCode.DownArrow) || UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow)
                || UnityEngine.Input.GetKeyDown(KeyCode.RightArrow) || UnityEngine.Input.GetKeyDown(KeyCode.W) || UnityEngine.Input.GetKeyDown(KeyCode.S)
                || UnityEngine.Input.GetKeyDown(KeyCode.A) || UnityEngine.Input.GetKeyDown(KeyCode.D) || UnityEngine.Input.GetKeyDown(KeyCode.E)
                || UnityEngine.Input.GetKeyDown(KeyCode.Space) || UnityEngine.Input.GetKeyDown(KeyCode.Return))
                _playerKeyAt = Now;
        }
        catch { }
    }

    private static bool FlashInSave()
    {
        if (Now - _saveAt < 0.5f) return _saveHas;
        _saveAt = Now;
        try { _saveHas = GlobalAM.LoadDataStringExists("Flashes", "mtacore"); } catch { _saveHas = false; }
        return _saveHas;
    }

    private static float _saveAt = -10f;
    private static bool _saveHas;

    private static bool _patched;
    private static int _scope;
    private static int _scopeFrame = -1;
    private static string _press;
    private static int _pressFrame = -1;
    private static float _pressAt = -1f;

    private static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) return;
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        var pre = new HarmonyMethod(typeof(Location13Console).GetMethod(nameof(ScopeIn), flags));
        var post = new HarmonyMethod(typeof(Location13Console).GetMethod(nameof(ScopeOut), flags));
        int ok = 0;
        var fieldPre = new HarmonyMethod(typeof(Location13Console).GetMethod(nameof(FieldScopeIn), flags));
        var fieldPost = new HarmonyMethod(typeof(Location13Console).GetMethod(nameof(FieldScopeOut), flags));
        foreach (var m in new[] { typeof(GamesCore_Main).GetMethod("Update"), typeof(GamesCore_InputField).GetMethod("Update"), typeof(QuadLinerMain).GetMethod("Update") })
        {
            bool field = m != null && m.DeclaringType == typeof(GamesCore_InputField);
            try { if (m != null) { h.Patch(m, prefix: field ? fieldPre : pre, postfix: field ? fieldPost : post); ok++; } } catch (Exception ex) { ModLog.Line("CONSOLE-BRIDGE", $"zakres {m?.DeclaringType?.Name} NIE wszedł: {ex.GetType().Name}"); }
        }
        try
        {
            var gbd = typeof(UnityEngine.Input).GetMethod("GetButtonDown", new[] { typeof(string) });
            h.Patch(gbd, postfix: new HarmonyMethod(typeof(Location13Console).GetMethod(nameof(ButtonDownPost), flags)));
            ok++;
        }
        catch (Exception ex) { ModLog.Line("CONSOLE-BRIDGE", $"łatka na Input.GetButtonDown NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try
        {
            var gkd = typeof(UnityEngine.Input).GetMethod("GetKeyDown", new[] { typeof(KeyCode) });
            h.Patch(gkd, postfix: new HarmonyMethod(typeof(Location13Console).GetMethod(nameof(KeyDownPost), flags)));
            ok++;
        }
        catch (Exception ex) { ModLog.Line("CONSOLE-BRIDGE", $"łatka na Input.GetKeyDown NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("CONSOLE-BRIDGE", $"łatki konsoli: {ok} z 5 (zakres metod klatki konsoli, odczyt przycisków gry i maska Entera w polu znaków)");
    }

    private static int _field, _fieldFrame = -1;
    private static int _maskFrame = -1;

    private static void FieldScopeIn()
    {
        ScopeIn();
        int f = Time.frameCount;
        if (_fieldFrame != f) { _field = 0; _fieldFrame = f; }
        _field++;
    }

    private static void FieldScopeOut()
    {
        ScopeOut();
        if (_field > 0) _field--;
    }

    internal static bool MaskEnter(bool inField, bool result, KeyCode key, bool shiftHeld) =>
        result && inField && shiftHeld && (key == KeyCode.Return || key == KeyCode.KeypadEnter);

    private static void KeyDownPost(KeyCode __0, ref bool __result)
    {
        if (_field <= 0 || !__result || _fieldFrame != Time.frameCount) return;
        bool shift = false;
        try { shift = UnityEngine.Input.GetKey(KeyCode.LeftShift) || UnityEngine.Input.GetKey(KeyCode.RightShift); } catch { }
        if (!MaskEnter(_field > 0, __result, __0, shift)) return;
        __result = false;
        if (_maskFrame != Time.frameCount)
        {
            _maskFrame = Time.frameCount;
            ModLog.Line("CONSOLE-KEY", "Shift z Enterem w polu znaków: Enter nie dochodzi do gry (klawisz moda)");
        }
    }

    private static void ScopeIn()
    {
        int f = Time.frameCount;
        if (_scopeFrame != f) { _scope = 0; _scopeFrame = f; }
        _scope++;
    }

    private static void ScopeOut()
    {
        if (_scope > 0) _scope--;
    }

    private static void ButtonDownPost(string __0, ref bool __result)
    {
        if (_press == null || _scope <= 0 || _scopeFrame != Time.frameCount || __0 != _press) return;
        if (_pressFrame >= 0 && _pressFrame != Time.frameCount) return;
        _pressFrame = Time.frameCount;
        __result = true;
    }

    private void Press(string button, string why)
    {
        EnsurePatches();
        _press = button;
        _pressFrame = -1;
        _pressAt = Now;
        ModPresses++;
        ModLog.Line("CONSOLE-KEY", $"{why}: przycisk gry „{button}”");
    }

    private static void PressHousekeeping()
    {
        if (_press == null) return;
        if (_pressFrame >= 0 && Time.frameCount > _pressFrame) { _press = null; _pressFrame = -1; return; }
        if (_pressFrame < 0 && Now - _pressAt > 1f)
        {
            ModLog.Line("CONSOLE-KEY", $"przycisk „{_press}” nieodebrany przez grę w 1 s: przepadł");
            _press = null;
        }
    }

    internal bool EntryReady { get { var gm = Gm; return gm != null && _screen == Screen.Entry && _textSaid != null && SpheresReady(gm); } }

    internal int TestCursor { get { try { return Gm?.indexInstantiate ?? -1; } catch { return -1; } } }

    internal void TestPress(string button) => Press(button, "test (jak klawisz gracza)");

    internal int TestFolderIndex(int nameFolder)
    {
        var gm = Gm;
        if (gm == null) return -1;
        var items = FolderItems(gm);
        for (int i = 0; i < items.Count; i++) if (items[i].Folder != null && items[i].Folder.nameFolder == nameFolder) return i;
        return -1;
    }

    private QuadLinerMain Arcade()
    {
        try
        {
            foreach (var q in Resources.FindObjectsOfTypeAll<QuadLinerMain>())
                if (q != null && q.gameObject.scene.buildIndex == _h.SceneIndex && q.gameObject.activeInHierarchy) return q;
        }
        catch (Exception ex) { ModLog.Line("QL-AUTO", $"gra zręcznościowa nie do znalezienia: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        return null;
    }

    internal void TestExitGame()
    {
        try
        {
            foreach (var q in Resources.FindObjectsOfTypeAll<QuadLinerMain>())
            {
                if (q == null || q.gameObject.scene.buildIndex != _h.SceneIndex) continue;
                q.ExitGame();
                ModLog.Line("CONSOLE", "test: wyjście z gry zręcznościowej (metoda gry, którą rusza przytrzymane Q)");
                return;
            }
        }
        catch (Exception ex) { ModLog.Line("CONSOLE", $"test: wyjście z gry zręcznościowej nie wyszło: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private bool _auto;
    private float _autoAskAt = -1f, _autoNext = -1f;

    internal static bool TestStart { get; set; }

    private string AutoRequest()
    {
        if (Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Never) return S("c.auto_never");
        if (_autoAskAt > 0f && Now - _autoAskAt < 10f)
        {
            _autoAskAt = -1f;
            return StartAuto("Shift z Enterem dwa razy");
        }
        _autoAskAt = Now;
        ModLog.Line("CONSOLE-AUTO", "pierwsze Shift z Enterem: czekam na drugie (10 s)");
        return S("c.auto_ask");
    }

    internal string StartAuto(string why)
    {
        _auto = true;
        AutoUsed = true;
        _autoNext = Now + 0.3f;
        _pausedByKey = false;
        if (_arcadeStopped || _screen == Screen.Game) _arcadePassed = true;
        _arcadeStopped = false;
        ModLog.Line("CONSOLE-AUTO", $"automat konsoli rusza ({why}); ekran {_screen}");
        if (!_flashTaking && ConsoleFlashCore.TakeOnRequest(_flashPassed, FlashLeftNow(), FlashInSave(), _screen == Screen.Folders || _screen == Screen.Game))
        {
            _flashTaking = true;
            _flashPressAt = -1f;
            ModLog.Line("CONSOLE-AUTO", "automat bierze pozycję z pendrive’em sam (drugie żądanie przy zatrzymaniu, pendrive’a nie ma w zapisie)");
        }
        if (_screen == Screen.Game) return S("c.auto_game");
        if (_screen == Screen.Input && ConsoleFlashCore.InputStop(FlashLeftNow(), FlashInSave(), _inputFlashStopped))
        {
            InputFlashStop("żądanie automatu na polu wersji");
            return MinigameHost.Silent;
        }
        return _flashTaking ? S("c.auto_flash_take") : S("c.auto_go");
    }

    private bool _inputFlashStopped;

    internal bool InputFlashStopped => _inputFlashStopped;

    private void InputFlashStop(string why)
    {
        _inputFlashStopped = true;
        _auto = false;
        ModLog.Line("CONSOLE-AUTO", $"automat stoi na polu wersji ({why}): w konsoli jest jeszcze pendrive do kolekcji, zapis go nie ma");
        SayFlash(S("c.auto_flash_input"), "zdanie: automat stoi na polu wersji przy pendrivie w konsoli", screen: Screen.Input);
    }

    private bool _flashTaking, _flashTakenByAuto;
    private float _flashPressAt = -1f;

    internal bool FlashTakenByAuto => _flashTakenByAuto;

    private void FlashTakeTick(GamesCore_Main gm, List<(GameObject Item, GamesCore_Main_Folder Folder)> items)
    {
        if (_flashPressAt > 0f)
        {
            if (FlashInSave() && !FlashLeftNow())
            {
                _flashTaking = false;
                _flashTakenByAuto = true;
                string t = S("c.auto_flash_taken");
                ModLog.Line("CONSOLE-AUTO", $"automat wziął pendrive: zapis ma go po {Now - _flashPressAt:F1} s; automat prowadzi dalej");
                SayFlash(t, "zdanie: pendrive wzięty przez automat", spare: 0f);
                _autoNext = Now + (float)Speech.EstimateSeconds(t) + 0.5f;
                return;
            }
            if (Now - _flashPressAt > 8f) { FlashTakeFail("po Enterze na pozycji nie ma zapisu w 8 s"); return; }
            return;
        }
        if (!FlashLeftNow()) { if (FlashInSave()) { _flashTaking = false; ModLog.Line("CONSOLE-AUTO", "pendrive już w zapisie: automat prowadzi dalej"); } else FlashTakeFail("pozycji nie ma w konsoli, a zapis jej nie ma"); return; }
        var adv = gm.folders?[0]?.folders?[3];
        var flash = adv?.folders?[6];
        var list = new List<ConsoleFlashCore.Item>(items.Count);
        foreach (var (_, f) in items)
        {
            if (f == null) { list.Add(new ConsoleFlashCore.Item(-1, false, false, false, false)); continue; }
            list.Add(new ConsoleFlashCore.Item(f.nameFolder, f.needChange, f.isBack, adv != null && f.Pointer == adv.Pointer, flash != null && f.Pointer == flash.Pointer));
        }
        int c = gm.indexInstantiate;
        var step = ConsoleFlashCore.TakeStep(list, c, out int target, out bool onFlash);
        switch (step)
        {
            case ConsoleFlashCore.Step.Fail: FlashTakeFail("na liście nie ma drogi do pozycji z pendrive’em"); return;
            case ConsoleFlashCore.Step.Enter:
                Press("Interactive", onFlash ? "automat: pozycja z pendrive’em" : "automat: droga do pendrive’a");
                if (onFlash) _flashPressAt = Now;
                _autoNext = Now + (onFlash ? 0.5f : 0.6f);
                return;
            default:
                Press(step == ConsoleFlashCore.Step.Down ? "Down" : "Up", "automat: droga do pendrive’a");
                return;
        }
    }

    private void FlashTakeFail(string why)
    {
        _flashTaking = false;
        _auto = false;
        bool gone = !FlashLeftNow();
        ModLog.Line("CONSOLE-AUTO", $"automat NIE wziął pendrive’a ({why}) i stoi przed wyborem wersji; pozycja w konsoli: {(gone ? "nie" : "tak")}");
        SayFlash(S(gone ? "c.auto_flash_gone" : "c.auto_flash_fail"), gone ? "zdanie: pozycji nie ma w konsoli, a zapis jej nie ma" : "zdanie: automat nie wziął pendrive’a", spare: 0f);
    }

    private void AutoTick(GamesCore_Main gm, Screen sc)
    {
        if (!_auto && !_pausedByKey && (TestStart || Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Always) && Active && sc == Screen.Entry)
            StartAuto(TestStart ? "tryb testowy" : "ustawienie PuzzleAutoSolve: zawsze");
        if (!_auto || Now < _autoNext || _press != null) return;
        _autoNext = Now + 0.25f;
        try
        {
            switch (sc)
            {
                case Screen.Entry:
                {
                    if (!SpheresReady(gm)) return;
                    int[] want = { 4, 9, 11 };
                    int cur = gm.indexInstantiate;
                    foreach (int t in want)
                    {
                        if (Lit(gm, t)) continue;
                        if (cur == t) { Press("Interactive", "automat: zapalenie kółka"); return; }
                        string step = FirstStep(gm, cur, t);
                        if (step != null) { Press(step, "automat: kursor"); return; }
                        ModLog.Line("CONSOLE-AUTO", $"brak drogi kursora z {cur} do {t}");
                        _auto = false;
                        return;
                    }
                    return;
                }
                case Screen.DontEntry:
                    return;
                case Screen.Folders:
                {
                    var items = FolderItems(gm);
                    if (_flashTaking) { FlashTakeTick(gm, items); return; }
                    if (!_flashPassed && FlashLeftNow() && !FlashInSave())
                    {
                        _flashPassed = true;
                        _flashNoted = true;
                        _auto = false;
                        _flashStopAt = Now;
                        _flashStopSaid = false;
                        ModLog.Line("CONSOLE-AUTO", "automat stoi przed wyborem wersji: w konsoli jest jeszcze pozycja z pendrive’em do kolekcji");
                        return;
                    }
                    if (!_arcadePassed && ArcadeOpen())
                    {
                        _arcadePassed = true;
                        _arcadeStopped = true;
                        _auto = false;
                        _arcadeStopAt = Now;
                        _arcadeStopSaid = false;
                        ModLog.Line("CONSOLE-AUTO", $"automat stoi w folderach: osiągnięcia gry zręcznościowej tej konsoli nie ma w zapisie (identyfikator: {_arcadeAchFrom})");
                        return;
                    }
                    int c = gm.indexInstantiate;
                    var desc = new List<ConsoleFlashCore.Item>(items.Count);
                    foreach (var (_, f) in items) desc.Add(f == null ? new ConsoleFlashCore.Item(-1, false, false, false, false) : new ConsoleFlashCore.Item(f.nameFolder, f.needChange, f.isBack, false, false));
                    int target = ConsoleFlashCore.VersionTarget(desc);
                    if (target < 0) return;
                    if (c == target) { Press("Interactive", "automat: folder"); return; }
                    Press(c < target ? "Down" : "Up", "automat: folder");
                    return;
                }
                case Screen.Input:
                {
                    if (ConsoleFlashCore.InputStop(FlashLeftNow(), FlashInSave(), _inputFlashStopped)) { InputFlashStop("automat na polu wersji"); return; }
                    var f = Field();
                    if (f == null) return;
                    bool can = false;
                    try { can = f.canInput; } catch { }
                    if (!can) { if (Now - _autoAskAt > 5f) { _autoAskAt = Now; } return; }
                    string need = "00,98";
                    try { if (!string.IsNullOrEmpty(f.fieldCharsNeed)) need = f.fieldCharsNeed; } catch { }
                    string have = string.Concat(Enumerable.Range(0, f.fieldCharsNow.Count).Select(i => { string ch = f.fieldCharsNow[i]?.charInput; return string.IsNullOrEmpty(ch) ? ' ' : ch[0]; }));
                    int want = -1;
                    bool wrong = false;
                    for (int i = 0; i < need.Length && i < have.Length; i++)
                    {
                        if (need[i] == ',') continue;
                        if (have[i] == need[i]) continue;
                        if (char.IsDigit(have[i])) wrong = true;
                        want = i;
                        break;
                    }
                    int btn;
                    if (wrong) btn = 10;
                    else if (want < 0) btn = 11;
                    else btn = need[want] - '0';
                    int curB = f.indexButtonNow;
                    if (curB == btn) { Press("Interactive", $"automat: przycisk {ButtonName(btn)}"); return; }
                    int right = (btn - curB + 12) % 12, left = (curB - btn + 12) % 12;
                    Press(right <= left ? "Right" : "Left", "automat: wybór przycisku");
                    return;
                }
                case Screen.Game:
                    return;
                case Screen.Switch:
                case Screen.Reload:
                    _auto = false;
                    ModLog.Line("CONSOLE-AUTO", "automat konsoli skończył na ekranie potwierdzenia (dźwignia zostaje graczowi)");
                    Say(S("c.auto_done_lever"));
                    return;
            }
        }
        catch (Exception ex) { ModLog.Line("CONSOLE-AUTO", $"krok automatu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        if (!Active && sc != Screen.Folders && sc != Screen.Input && sc != Screen.Switch && sc != Screen.Reload && GameplayGate.Mode == GameplayMode.Walk)
        {
            try
            {
                var oi = _h.Seat?.Invoke();
                if (oi != null && Location13Profile.Flat(WorldRefs.FeetOrZero, oi.transform.position) < 2.5f)
                {
                    ModLog.Line("CONSOLE-AUTO", "automat siada znowu przy konsoli");
                    oi.Click();
                    _autoNext = Now + 2.5f;
                }
            }
            catch { }
        }
    }

    private bool _flashNoted, _flashPassed, _flashStopSaid;
    private float _flashStopAt = -1f;

    internal bool FlashPaused => _flashPassed && !_auto && _screen == Screen.Folders;

    internal int TestFlashIndex(out string what)
    {
        what = null;
        var gm = Gm;
        if (gm == null) return -1;
        try
        {
            var items = FolderItems(gm);
            var adv = gm.folders?[0]?.folders?[3];
            var flash = adv?.folders?[6];
            for (int i = 0; i < items.Count; i++) if (flash != null && items[i].Folder != null && items[i].Folder.Pointer == flash.Pointer) { what = "pendrive"; return i; }
            for (int i = 0; i < items.Count; i++) if (adv != null && items[i].Folder != null && items[i].Folder.Pointer == adv.Pointer) { what = "folder"; return i; }
        }
        catch { }
        return -1;
    }

    internal int TestBackIndex()
    {
        var gm = Gm;
        if (gm == null) return -1;
        var items = FolderItems(gm);
        for (int i = 0; i < items.Count; i++) if (items[i].Folder != null && items[i].Folder.isBack) return i;
        return -1;
    }

    private bool FlashLeftNow()
    {
        try { return Walk.Collectibles.Enabled && (_h.FlashLeft?.Invoke() ?? false); } catch { return false; }
    }

    private string FlashFolderName(GamesCore_Main gm, List<(GameObject Item, GamesCore_Main_Folder Folder)> items, out bool known)
    {
        known = false;
        try
        {
            var adv = gm.folders?[0]?.folders?[3];
            if (adv != null)
                foreach (var (item, folder) in items)
                    if (folder != null && folder.Pointer == adv.Pointer && ItemText(item) is string s) { known = true; return "„" + s.TrimEnd('.') + "”"; }
        }
        catch { }
        return S("c.flash_folder_unknown");
    }

    private bool _arcadePassed, _arcadeStopped, _arcadeStopSaid, _arcadeWon, _pausedByKey, _arcadeSaveHas;
    private float _arcadeStopAt = -1f, _arcadeSaveAt = -10f;
    private string _arcadeText, _arcadeAch, _arcadeAchFrom;
    private double _arcadeSince;

    internal bool ArcadeStopped => _arcadeStopped && !_auto && _screen == Screen.Folders;
    internal string ArcadeText => _arcadeText;
    internal double ArcadeSince => _arcadeSince;
    internal int F1ArcadeRepeats { get; private set; }
    internal bool AutoOn => _auto;
    internal int KeyPauses { get; private set; }
    internal int KeyResumes { get; private set; }

    private string ArcadeAchievementId()
    {
        if (_arcadeAch != null) return _arcadeAch;
        string id = null;
        try
        {
            var sg = ScreenGame;
            var q = sg != null ? sg.GetComponentInChildren<QuadLinerMain>(true) : null;
            if (q == null)
                foreach (var x in Resources.FindObjectsOfTypeAll<QuadLinerMain>())
                    if (x != null && x.gameObject.scene.buildIndex == _h.SceneIndex) { q = x; break; }
            if (q != null) id = q.achievement;
        }
        catch { }
        if (!string.IsNullOrEmpty(id)) _arcadeAchFrom = "pole gry";
        else { id = _h.ArcadeAchievement; _arcadeAchFrom = id != null ? "stała moda, pola gry brak" : "brak"; }
        _arcadeAch = id;
        return id;
    }

    private bool ArcadeInSave(string id)
    {
        if (Now - _arcadeSaveAt < 0.5f) return _arcadeSaveHas;
        _arcadeSaveAt = Now;
        try { _arcadeSaveHas = GlobalAM.ExistsData("Achi " + id); } catch { _arcadeSaveHas = false; }
        return _arcadeSaveHas;
    }

    private bool ArcadeOpen()
    {
        if (!Walk.Collectibles.Enabled || _arcadeWon) return false;
        string id = ArcadeAchievementId();
        return !string.IsNullOrEmpty(id) && !ArcadeInSave(id);
    }

    private static bool ArcadeHere(GamesCore_Main gm, List<(GameObject Item, GamesCore_Main_Folder Folder)> items)
    {
        try
        {
            var kids = gm.folders?[0]?.folders?[3]?.folders;
            if (kids == null) return false;
            foreach (var (_, f) in items)
            {
                if (f == null || f.nameFolder != 12) continue;
                for (int i = 0; i < kids.Length; i++) if (kids[i] != null && kids[i].Pointer == f.Pointer) return true;
            }
        }
        catch { }
        return false;
    }

    private string ArcadeSentence(GamesCore_Main gm, List<(GameObject Item, GamesCore_Main_Folder Folder)> items, out bool known, out bool here)
    {
        here = ArcadeHere(gm, items);
        string folder = FlashFolderName(gm, items, out known);
        string play = S(Config.Settings.QuadLinerAutoPlay.Value ? "c.arcade_auto_on" : "c.arcade_auto_off");
        return here ? F("c.auto_arcade_here", play) : F("c.auto_arcade_stop", folder, play);
    }

    private string ArcadeRepeat()
    {
        var gm = Gm;
        if (gm == null || _screen != Screen.Folders || !_arcadeStopped || _auto || !ArcadeOpen()) return null;
        return ArcadeSentence(gm, FolderItems(gm), out _, out _);
    }

    private string ExitSentence()
    {
        if (_auto) return S("c.game_exit_auto");
        if (_pausedByKey) return S("c.game_exit_paused");
        if (_arcadeStopped) return S("c.game_exit_stopped");
        return S("c.game_exit");
    }

    private string KeyToggle()
    {
        if (Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Never) return S("c.auto_never");
        if (_auto)
        {
            _auto = false;
            _pausedByKey = true;
            KeyPauses++;
            ModLog.Line("CONSOLE-AUTO", $"automat konsoli zatrzymany (Shift z Home); ekran {_screen}");
            return S("c.auto_paused");
        }
        if (_pausedByKey)
        {
            KeyResumes++;
            string r = StartAuto("Shift z Home: wznowienie");
            return r == S("c.auto_go") ? S("c.auto_resumed") : r;
        }
        ModLog.Line("CONSOLE-AUTO", $"Shift z Home: automat konsoli nie prowadzi; ekran {_screen}");
        return S("c.auto_not_running");
    }

    private static string FirstStep(GamesCore_Main gm, int from, int to)
    {
        var prev = new Dictionary<int, (int From, string Btn)> { [from] = (-1, null) };
        var q = new Queue<int>();
        q.Enqueue(from);
        while (q.Count > 0)
        {
            int c = q.Dequeue();
            if (c == to) break;
            var sp = gm.spheres[c];
            foreach (var (n, b) in new[] { (sp.indexSphereRight, "Right"), (sp.indexSphereLeft, "Left"), (sp.indexSphereUp, "Up"), (sp.indexSphereDown, "Down") })
            {
                if (n < 1 || n > 14 || prev.ContainsKey(n)) continue;
                prev[n] = (c, b);
                q.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(to)) return null;
        int cur = to;
        string btn = null;
        while (prev[cur].From >= 0)
        {
            btn = prev[cur].Btn;
            if (prev[cur].From == from) break;
            cur = prev[cur].From;
        }
        return btn;
    }
}
#endif
