#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.UI;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location6;

internal static class Location6Keypad
{
    private static string S(string key) => Location6Strings.Get(key);
    private static string F(string key, params object[] a) => Location6Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private static readonly Location6KeypadCore Core = new();

    private static string _known;
    private static float _menuTryAt = -10f;
    private static int _menuTries;
    private static bool _menuLogged;

    internal static bool CodeKnown => _known != null;

    internal static bool EqualsCode(string s) => _known != null && s == _known;

    public static void MenuTick()
    {
        RegisterRedaction();
        if (_known != null || !SceneKind.IsMenu) return;
        if (Now - _menuTryAt < 1f || _menuTries >= 20) return;
        _menuTryAt = Now;
        _menuTries++;
        string why;
        string s = ReadMenuCode(out why);
        if (s != null)
        {
            _known = s;
            ModLog.Line("KP-CODE", $"odczytany z menu: tak (próba {_menuTries}, {why})");
            return;
        }
        if (!_menuLogged && (_menuTries == 1 || _menuTries >= 20))
        {
            if (_menuTries >= 20) _menuLogged = true;
            ModLog.Line("KP-CODE", $"odczytany z menu: nie (próba {_menuTries}: {why})");
        }
    }

    private const string MenuCodeTail = "/Basement/Safe/SafeDoor/Canvas/Text";

    private static string ReadMenuCode(out string why)
    {
        why = "brak menu";
        if (GameRefs.Menu == null) return null;
        try
        {
            string found = null;
            int n = 0, tail = 0;
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root == null) continue;
                foreach (var x in root.GetComponentsInChildren<Text>(true))
                {
                    if (x == null) continue;
                    string p = UI.UiText.PathOf(x.gameObject) ?? string.Empty;
                    if (!p.EndsWith(MenuCodeTail, StringComparison.Ordinal)) continue;
                    tail++;
                    string d = Location6KeypadCore.FourDigits(x.text);
                    if (d == null) continue;
                    n++;
                    found = d;
                }
            }
            if (n == 1) { why = "napis na drzwiczkach w scence"; return found; }
            why = tail == 0 ? "brak napisu na drzwiczkach" : n == 0 ? "napis bez czterech cyfr" : "kilka napisów z cyframi";
        }
        catch (Exception ex) { why = ex.GetType().Name; }
        return null;
    }

    private static bool _redaction;

    internal static void RegisterRedaction()
    {
        if (_redaction) return;
        _redaction = true;
        Redaction.MaskDigitsAfter("Wpisane: ", "Kod ze scenki po końcu gry: ", "Na wyświetlaczu: ", "Wyświetlacz sejfu: ", "safe: ");
        Redaction.MaskDigitsAfter("Entered: ", "Code from the scene after the ending: ", "On the display: ", "Safe display: ");
        Redaction.MaskDigitAfter("Sejf: przycisk ", "Safe: button ", ButtonPrefix);
    }

    private static ISceneProfile _p;
    private static GameObject _root;
    private static Basement_Safe _lock;
    private static bool _lockSeen;
    private static Text _text;
    private static readonly ObjectInteractive[] _buttons = new ObjectInteractive[11];
    private static ObjectInteractive _handle;
    private static Vector3 _placePos;
    private static bool _placeKnown;
    private static Vector3 _spot;
    private static bool _spotKnown;
    private static float _spotAt = -10f;

    internal static Target SpotTarget() => new()
    {
        Key = "kp:spot",
        Group = TargetGroup.Things,
        Kind = TargetKind.Zone,
        Name = S("kp.spot"),
        Pos = () => _spot,
        Waypoint = true,
        Path = "(klawiatura zamka)",
        OnUse = UseFurniture,
    };
    private const string ButtonPrefix = "SafeDoorButton ";
    private const string ButtonBack = "SafeDoorButton Back";
    private const string HandleName = "SafeDoorHandle";
    private const string GameInside = "ConsoleOpen";
    private const string GameInsideItem = "Console";
    private const string GameInsideLabel = "Stopwatch/Canvas/Image/Text";
    private const string GameInsideOverlay = "Canvas";
    private const string GameInsideCamera = "CameraPlayer";
    private const string GameOpenPoint = "AnimationPlayer OpenSafe";
    private const string GameOpenAnim = "OpenSafe";
    private const string GameTakeAnim = "Take Console";

    private static GameObject _open, _overlay, _cam;
    private static ObjectInteractive _insideItem;
    private static Text _insideLabel;
    private static float _refsAt = -10f;

    private static bool? _right;
    private static bool _on;
    private static bool _owns, _introFull;
    private static float _f1At = -10f;
    private static float _busyAt = -10f, _farAt = -10f;
    private static bool _auto;
    private static float _autoAskAt = -1f, _autoNext = -1f;
    private static int _autoPresses;

    private enum Phase { Closed, Ready, Opening, Inside, Taking, End }
    private static Phase _phase;
    private static bool _openAnimSeen, _insideSaid;
    private static string _insideText;
    private static float _endAt = -1f;
    private static float _insideAt = -1f;
    private static readonly HashSet<float> Shots = new();

    internal static int AutoPresses => _autoPresses;
    internal static bool AutoRunning => _auto;
    internal static string FinalKind => Core.Final?.ToString();
    internal static string PasswordLength => (Core.Password ?? string.Empty).Length.ToString();
    internal static string PhaseName => _phase.ToString();
    internal static int Nope => Core.Nope;

    public static void Reset()
    {
        RegisterRedaction();
        Core.Reset();
        _p = null;
        _root = null;
        _lock = null;
        _lockSeen = false;
        _text = null;
        Array.Clear(_buttons, 0, _buttons.Length);
        _handle = null;
        _placeKnown = false;
        _spotKnown = false;
        _spotAt = -10f;
        _open = _overlay = _cam = null;
        _insideItem = null;
        _insideLabel = null;
        _refsAt = -10f;
        _right = null;
        _on = _owns = _introFull = false;
        _introAt = -10f;
        _f1At = -10f;
        _busyAt = _farAt = -10f;
        _auto = false;
        _autoAskAt = _autoNext = -1f;
        _autoPresses = 0;
        _phase = Phase.Closed;
        _openAnimSeen = _insideSaid = false;
        _insideText = null;
        _insideAt = -1f;
        if (InScene) _endAt = -1f;
        Shots.Clear();
    }

    private static bool InScene => SceneKind.IsSixthLocation || SceneKind.IsNineteenthLocation;

    internal static bool MasksDigitKeys => InScene;

    private const string FinishedSave = "FinishGame";

    internal static bool HasRight
    {
        get
        {
            if (_right.HasValue) return _right.Value;
            bool r = false;
            try { r = GlobalAM.ExistsData(FinishedSave); } catch { r = false; }
            _right = r;
            ModLog.Line("KP-RIGHT", $"plik ukończenia gry: {(r ? "jest" : "brak")}; kod przy zamku i automat {(r && _known != null ? "dostępne" : "niedostępne")}{(_known == null ? " (cyfr z menu brak)" : string.Empty)}");
            return r;
        }
    }

    private static void Refs()
    {
        if (_p == null) return;
        bool lockAlive = _lock != null && WorldRefs.Alive(_lock);
        if (lockAlive && _open != null) return;
        if (Now - _refsAt < 1f) return;
        _refsAt = Now;
        try
        {
            if (_root == null || !WorldRefs.Alive(_root)) _root = _p.FindObject(Location6Profile.Safe);
            if (_root == null) return;
            if (!_lockSeen && Core.Final == null)
            {
                _lock = _root.GetComponentInChildren<Basement_Safe>(true);
                if (_lock != null)
                {
                    _lockSeen = true;
                    _text = _lock.textNumbers;
                    var opt = _lock.transform;
                    for (int i = 0; i <= 10; i++)
                    {
                        var c = opt.Find(i == 10 ? ButtonBack : ButtonPrefix + i);
                        _buttons[i] = c != null ? c.GetComponent<ObjectInteractive>() : null;
                    }
                    var h = opt.Find(HandleName);
                    _handle = h != null ? h.GetComponent<ObjectInteractive>() : null;
                    var place = _lock.interactivePlace;
                    if (place != null) { _placePos = place.transform.position; _placeKnown = true; }
                    int found = _buttons.Count(b => b != null);
                    ModLog.Line("KP", $"zamek znaleziony: przycisków {found} z 11, klamka {(_handle != null ? "jest" : "brak")}, miejsce przed klawiaturą {(_placeKnown ? "znane" : "brak")}");
                }
            }
            if (_open == null)
            {
                var o = _root.transform.Find(GameInside);
                if (o != null)
                {
                    _open = o.gameObject;
                    var c = o.Find(GameInsideItem);
                    _insideItem = c != null ? c.GetComponent<ObjectInteractive>() : null;
                    var w = o.Find(GameInsideLabel);
                    _insideLabel = w != null ? w.GetComponent<Text>() : null;
                    _overlay = o.Find(GameInsideOverlay)?.gameObject;
                    _cam = o.Find(GameInsideCamera)?.gameObject;
                    var sp = o.Find(GameOpenPoint);
                    if (sp != null)
                    {
                        _spot = sp.position;
                        _spotKnown = true;
                    }
                }
            }
        }
        catch (Exception ex) { ModLog.Line("KP", $"odczyt zamka: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static bool LockAlive => _lock != null && WorldRefs.Alive(_lock);

    private static float PlaceDistance()
    {
        if (!_placeKnown) return 99f;
        var f = WorldRefs.FeetOrZero;
        var d = _placePos - f;
        d.y = 0f;
        return d.magnitude;
    }

    private const float OnDistance = 1.6f, OffDistance = 1.75f;

    internal static bool Owns => _owns;

    private static bool ComputeOwns()
    {
        if (!_on || !InScene || !LockAlive) return false;
        bool active;
        try { active = _lock.active; } catch { return false; }
        if (!active) return false;
        if (GameplayGate.Mode != GameplayMode.Walk) return false;
        if (ChoiceReader.Open || MinigameHost.Owns || TutorialWindow.OwnsKeys) return false;
        return true;
    }

    private static bool TurnOn(string why)
    {
        if (!_on) { _on = true; ModLog.Line("KP", FormattableString.Invariant($"klawiatura włączona: {why} ({PlaceDistance():F2} m od miejsca przed nią)")); }
        _owns = ComputeOwns();
        return _owns;
    }

    public static void Tick(ISceneProfile p)
    {
        if (!InScene) return;
        _p = p;
        Refs();
        if (_on && (!LockAlive || PlaceDistance() > OffDistance)) { _on = false; ModLog.Line("KP", LockAlive ? "klawiatura wyłączona: gracz odszedł" : "klawiatura wyłączona: zamek już nie działa"); }
        _owns = ComputeOwns();

        Keys1();
        Press();
        AutoTick();
        Observe();
        AfterOpen();
    }

    private static void Say(string text, bool interrupt = true)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Speech.Say(text, interrupt: interrupt, context: "keypad", allowRepeat: true, maxReturns: 0);
    }

    public static string HelpText() => S("kp.intro") + (Location6KeypadCore.CodeAllowed(HasRight, _known != null) ? " " + S("kp.intro_right") : string.Empty);

    private static float _introAt = -10f;

    private static void Intro()
    {
        if (Now - _introAt < 3f) { ModLog.Line("KP", "wstęp przed chwilą padł: bez powtórki"); return; }
        _introAt = Now;
        string s;
        if (!_introFull)
        {
            _introFull = true;
            s = HelpText();
        }
        else s = S("kp.intro_short");
        ModLog.Line("KP", "zdanie wstępu przy klawiaturze");
        Say(s, interrupt: false);
        History.Add(s);
    }

    private static readonly List<int> FrameKeys = new();

    private static void FrameButtons()
    {
        FrameKeys.Clear();
        string typed = string.Empty;
        try { typed = Keys.Typed ?? string.Empty; } catch { }
        foreach (char ch in typed)
        {
            int k = ch >= '0' && ch <= '9' ? ch - '0' : ch == '\b' ? 10 : -1;
            if (k < 0 || FrameKeys.Contains(k)) continue;
            if (!Keys.Pressed(k == 10 ? KeyCode.Backspace : KeyCode.Alpha0 + k)) continue;
            FrameKeys.Add(k);
        }
        for (int n = 0; n <= 9; n++) if (!FrameKeys.Contains(n) && Keys.Pressed(KeyCode.Alpha0 + n)) FrameKeys.Add(n);
        if (!FrameKeys.Contains(10) && Keys.Pressed(KeyCode.Backspace)) FrameKeys.Add(10);
    }

    private static void Keys1()
    {
        FrameButtons();
        if (FrameKeys.Count == 0) return;
        if (!_owns)
        {
            if (LockAlive && FrameKeys.Any(k => k != 10) && PlaceDistance() < 4f && GameplayGate.Mode == GameplayMode.Walk && !ChoiceReader.Open && Now - _farAt > 1.5f)
            {
                _farAt = Now;
                ModLog.Line("KP-KEY", FormattableString.Invariant($"cyfra przy wyłączonej klawiaturze ({PlaceDistance():F2} m)"));
                Say(S(PlaceDistance() <= OffDistance ? "kp.need_on" : "kp.far"));
            }
            return;
        }
        if (_auto) { _auto = false; ModLog.Line("KP-AUTO", "automat przerwany klawiszem gracza"); Say(S("kp.auto_stop")); }
        if (FrameKeys.Count > 1) ModLog.Line("KP-KEY", $"klawiszy w jednej klatce: {FrameKeys.Count}");
        foreach (int b in FrameKeys) Enqueue(b, "klawisz gracza");
    }

    private static void Enqueue(int b, string why)
    {
        int nope = 0;
        try { nope = LockAlive ? _lock.countNope : 0; } catch { }
        if (nope != 0)
        {
            ModLog.Line("KP-KEY", $"{why}: {(b == 10 ? "cofanie" : "cyfra")} w czasie migania, bez skutku");
            if (Now - _busyAt > 0.8f) { _busyAt = Now; Say(S("kp.busy")); }
            return;
        }
        Core.Enqueue(b);
        GameRefs.ResetAfk();
        ModLog.Line("KP-KEY", $"{why}: {(b == 10 ? "cofanie" : "cyfra")} (w kolejce {Core.Queued})");
    }

    private static bool Ready(int b)
    {
        var oi = b >= 0 && b <= 10 ? _buttons[b] : null;
        if (oi == null || !WorldRefs.Alive(oi)) return false;
        var pm = WorldRefs.PlayerMove;
        try
        {
            if (!oi.active || !oi.gameObject.activeInHierarchy) return false;
            if (pm != null && ((pm.animationRun && !oi.ignoryAnimationHand) || pm.blockInteractive != 0)) return false;
            return true;
        }
        catch { return false; }
    }

    private static void Press()
    {
        if (Core.Queued == 0) return;
        if (!LockAlive) { Core.ClearQueue(); return; }
        int nope = 0;
        try { nope = _lock.countNope; } catch { }
        int? b = Core.Dequeue(Ready, nope, out bool busy);
        if (busy)
        {
            ModLog.Line("KP-KEY", "kolejka przepada: wyświetlacz miga");
            if (Now - _busyAt > 0.8f) { _busyAt = Now; Say(S("kp.busy")); }
            return;
        }
        if (!b.HasValue) return;
        Click(b.Value);
    }

    private static void Click(int b)
    {
        var oi = _buttons[b];
        try
        {
            string now = b == 10 ? _lock.passwordNow : "-";
            if (string.IsNullOrEmpty(now))
            {
                ModLog.Line("KP-KEY", "cofanie przy pustym wpisie");
                Say(S("kp.back_none"));
                return;
            }
            oi.Click();
            Core.NotePress(b == 10, Now);
            ModLog.Line("KP-PRESS", $"{(b == 10 ? "cofanie" : "cyfra")}: kliknięcie gry (wpis przed naciśnięciem: {(Core.Password ?? string.Empty).Length} cyfr)");
        }
        catch (Exception ex) { ModLog.Call("Basement keypad Click", ex); }
    }

    internal static void UseFurniture(bool shift)
    {
        if (shift && _owns) { Say(AutoRequest()); return; }
        if (LockAlive)
        {
            float d = PlaceDistance();
            if (d <= OnDistance)
            {
                TurnOn("Enter na meblu z zamkiem");
                try { if (_placeKnown && GameplayGate.CanTurnView(out _)) Look.AimAt(_placePos); } catch { }
                ModLog.Line("KP", FormattableString.Invariant($"Enter na meblu z zamkiem: wzrok na klawiaturę ({d:F2} m)"));
                Intro();
                return;
            }
            if (d < 4f && _spotKnown && Now - _spotAt > 5f && !Locomotion.Active)
            {
                _spotAt = Now;
                ModLog.Line("KP", FormattableString.Invariant($"Enter na meblu z zamkiem ({d:F2} m od klawiatury): marsz do miejsca przed nią"));
                Locomotion.GoThenUse(SpotTarget());
                return;
            }
            ModLog.Line("KP", FormattableString.Invariant($"Enter na meblu z zamkiem z daleka ({d:F2} m)"));
            Say(S("kp.far"));
            return;
        }
        if (!shift && Core.Final == Location6KeypadCore.Kind.Open && _phase == Phase.Ready)
        {
            var h = Targets.All.FirstOrDefault(x => x.Path != null && x.Path.EndsWith(HandleName, StringComparison.Ordinal));
            if (h != null)
            {
                ModLog.Line("KP", "Enter na meblu z zamkiem po otwarciu zamka: klamka");
                UseNear(h, false);
                return;
            }
        }
        Say(StateText() ?? S("kp.furn_off"));
    }

    internal static void UseNear(Target t, bool shift)
    {
        if (shift && _owns) { Say(AutoRequest()); return; }
        int b = ButtonOf(t?.Path);
        float d;
        try { d = t.FlatDistance(WorldRefs.FeetOrZero); } catch { d = 99f; }
        if (b >= 0 && LockAlive && (_owns || (PlaceDistance() <= OnDistance && TurnOn("Enter na przycisku"))))
        {
            if (_auto) { _auto = false; ModLog.Line("KP-AUTO", "automat przerwany Enterem gracza"); }
            Enqueue(b, "Enter na przycisku");
            return;
        }
        var copy = new Target { Key = t.Key, Group = t.Group, Kind = t.Kind, Name = t.Name, Go = t.Go, Col = t.Col, Oi = t.Oi, Pos = t.Pos, Room = t.Room, Path = t.Path };
        if (d > 1.3f) { Interact.Use(copy); return; }
        ModLog.Line("USE", FormattableString.Invariant($"{t.Name}: przy zamku w zasięgu ({d:F2} m): kliknięcie gry bez celowania"));
        Interact.UseReached(copy);
    }

    internal static int ButtonOf(string path)
    {
        if (path == null) return -1;
        string mark = ButtonPrefix.TrimEnd();
        int i = path.IndexOf(mark, StringComparison.Ordinal);
        if (i < 0) return -1;
        string rest = path.Substring(i + mark.Length).Trim();
        if (rest.StartsWith("Back", StringComparison.Ordinal)) return 10;
        return rest.Length > 0 && char.IsDigit(rest[0]) ? rest[0] - '0' : -1;
    }

    internal static void ShiftEnter() => Say(AutoRequest());

    private static string AutoRequest()
    {
        var gate = Location6KeypadCore.AutoGate(Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Never, HasRight, _known != null);
        if (gate == Location6KeypadCore.Gate.Never) { ModLog.Line("KP-AUTO", "wyłączony ustawieniem"); return S("kp.auto_never"); }
        if (gate == Location6KeypadCore.Gate.NoRight) { ModLog.Line("KP-AUTO", "bez prawa do kodu (brak pliku ukończenia gry)"); return S("kp.auto_none"); }
        if (gate == Location6KeypadCore.Gate.NoDigits) { ModLog.Line("KP-AUTO", "plik ukończenia gry jest, ale cyfr z menu brak"); return S("kp.auto_nocode"); }
        if (_auto) return S("kp.auto_go");
        if (_autoAskAt > 0f && Now - _autoAskAt < 10f)
        {
            _autoAskAt = -1f;
            _auto = true;
            _autoNext = Now + 0.4f;
            ModLog.Line("KP-AUTO", "automat rusza (Shift z Enterem dwa razy)");
            return S("kp.auto_go");
        }
        _autoAskAt = Now;
        ModLog.Line("KP-AUTO", "pierwsze Shift z Enterem: czekam na drugie (10 s)");
        return S("kp.auto_ask");
    }

    private static void AutoTick()
    {
        if (!_auto) return;
        if (!LockAlive || !_owns) { _auto = false; ModLog.Line("KP-AUTO", "automat stoi: zamek nieczynny albo gracz odszedł"); return; }
        if (Now < _autoNext || Core.Queued > 0) return;
        string pw; int nope;
        try { pw = _lock.passwordNow ?? string.Empty; nope = _lock.countNope; } catch { return; }
        int? next = Location6KeypadCore.AutoNext(_known, pw, nope);
        if (!next.HasValue) return;
        if (next.Value == Location6KeypadCore.AutoDone) { _auto = false; ModLog.Line("KP-AUTO", "automat skończył: wpis pełny"); return; }
        _autoNext = Now + 0.35f;
        if (!Ready(next.Value)) { _autoNext = Now + 0.05f; return; }
        _autoPresses++;
        ModLog.Line("KP-AUTO", $"naciśnięcie {_autoPresses}: {(next.Value == 10 ? "cofanie" : "cyfra")}");
        Click(next.Value);
    }

    private static void Observe()
    {
        if (!_lockSeen && Core.Final == null) return;
        var o = new Location6KeypadCore.Obs { Now = Now };
        o.Alive = LockAlive;
        try
        {
            if (o.Alive) { o.Password = _lock.passwordNow ?? string.Empty; o.Nope = _lock.countNope; }
            if (_text != null && WorldRefs.Alive(_text)) { o.DisplayOn = _text.gameObject.activeInHierarchy; o.Display = _text.text; }
            o.HandleActive = _handle != null && WorldRefs.Alive(_handle) && _handle.active;
        }
        catch { }
        foreach (var e in Core.Step(o))
        {
            ModLog.Line("KP-STATE", $"{e.Kind}: wpis {(e.Digits ?? string.Empty).Length} cyfr");
            string d = Location6KeypadCore.Spoken(e.Digits);
            switch (e.Kind)
            {
                case Location6KeypadCore.Kind.Entered: Say(F("kp.entered", d)); break;
                case Location6KeypadCore.Kind.Back: Say(d.Length > 0 ? F("kp.back", d) : S("kp.back_empty")); break;
                case Location6KeypadCore.Kind.Wrong:
                {
                    string s = d.Length > 0 ? F("kp.wrong", d) : S("kp.wrong_plain");
                    Say(s); History.Add(s); Shot("kp-zly-kod");
                    break;
                }
                case Location6KeypadCore.Kind.Timeout: Say(S("kp.timeout"), interrupt: Now - _f1At > 6f); break;
                case Location6KeypadCore.Kind.Lock:
                {
                    _auto = false;
                    string s = d.Length > 0 ? F("kp.lock", d) : S("kp.lock_plain");
                    Say(s); History.Add(s); Shot("kp-blokada");
                    break;
                }
                case Location6KeypadCore.Kind.Open:
                {
                    _auto = false;
                    _phase = Phase.Ready;
                    string s = d.Length > 0 ? F("kp.open", d) : S("kp.open_plain");
                    SceneBeats.Important("kp.open", s, valid: () => _phase == Phase.Ready, maxReturns: 1);
                    Shot("kp-otwarty-zamek");
                    break;
                }
                case Location6KeypadCore.Kind.Off: _auto = false; break;
            }
        }
    }

    private static string AnimNow()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null || !pm.animationRun) return null;
            return pm.scrAnimationNow?.gameObject.name;
        }
        catch { return null; }
    }

    private static bool ActiveSelf(GameObject g)
    {
        try { return g != null && WorldRefs.Alive(g) && g.activeSelf; } catch { return false; }
    }

    private static void AfterOpen()
    {
        if (Core.Final != Location6KeypadCore.Kind.Open) return;
        string anim = AnimNow();
        if (anim != null && anim.Contains(GameOpenAnim) && !_openAnimSeen)
        {
            _openAnimSeen = true;
            _phase = Phase.Opening;
            ModLog.Line("KP-OPEN", "klamka: animacja otwierania");
            SceneBeats.Once("kp.handle", S("kp.handle"), maxReturns: 0);
            Shot("kp-klamka");
        }
        if (_openAnimSeen && !_insideSaid && anim == null)
        {
            bool ready = false;
            try { ready = _insideItem != null && WorldRefs.Alive(_insideItem) && _insideItem.active && _insideItem.gameObject.activeInHierarchy; } catch { }
            if (ready)
            {
                _insideSaid = true;
                _phase = Phase.Inside;
                _insideAt = Now;
                string label = null;
                try { if (_insideLabel != null && WorldRefs.Alive(_insideLabel) && _insideLabel.gameObject.activeInHierarchy) label = UI.UiText.Collapse(_insideLabel.text ?? string.Empty).Trim(); } catch { }
                _insideText = string.IsNullOrEmpty(label) ? S("kp.inside_plain") : F("kp.inside", label);
                ModLog.Line("KP-OPEN", $"wnętrze gotowe do wzięcia; napis w kadrze: {(string.IsNullOrEmpty(label) ? "brak" : label.Length + " znaków")}");
                SceneBeats.Important("kp.inside", _insideText, valid: () => _phase == Phase.Inside, maxReturns: 2);
                Shot("kp-wnetrze");
            }
            else if (_insideItem == null || !WorldRefs.Alive(_insideItem))
            {
                _insideSaid = true;
                _phase = Phase.Inside;
                _insideText = S("kp.empty");
                ModLog.Line("KP-OPEN", "wnętrze puste (rzeczy w środku zniszczone przez grę)");
                SceneBeats.Important("kp.empty", _insideText, maxReturns: 1);
                Shot("kp-pusto");
            }
        }
        if (_phase == Phase.Inside && _insideAt > 0f && Now - _insideAt >= 1.2f && Shots.Add(1.2f)) Shot("kp-wnetrze-2");
        if (anim != null && anim.Contains(GameTakeAnim) && _phase < Phase.Taking)
        {
            _phase = Phase.Taking;
            ModLog.Line("KP-OPEN", "wzięcie rzeczy ze środka: dalej gra prowadzi sama");
            SceneBeats.Once("kp.take", S("kp.take"), maxReturns: 0);
            Shot("kp-wziecie");
        }
        if (_phase >= Phase.Inside && _phase < Phase.End && _open != null && (ActiveSelf(_overlay) || (_cam != null && WorldRefs.Alive(_cam) && !ActiveSelf(_cam))))
        {
            _phase = Phase.End;
            _endAt = Now;
            ModLog.Line("KP-END", "chwila końca: nakładka albo kamera rzeczy w środku; kluczowa chwila, gra zaraz wraca do menu");
            SceneBeats.Important("kp.end", S("kp.end"), valid: () => _endAt > 0f && Now - _endAt < EndHoldSeconds, maxReturns: 1, explain: false, preempt: true, keyMoment: true);
            Shot("kp-koniec");
        }
        if (_phase == Phase.End)
        {
            float t = Now - _endAt;
            foreach (var at in new[] { 0.25f, 0.45f })
                if (t >= at && Shots.Add(at)) Shot(FormattableString.Invariant($"kp-koniec-{at:F2}"));
        }
    }

    private const float EndHoldSeconds = 22f;

    internal static bool EndingHolds => _endAt > 0f && Now - _endAt < EndHoldSeconds;

    private static void Shot(string name) => A11y.RealTime.FrameProbe.Shot(name);

    private static string StateText()
    {
        var fin = Core.Final;
        if (fin == Location6KeypadCore.Kind.Lock) return S("kp.f1_lock");
        if (fin == Location6KeypadCore.Kind.Open)
        {
            return _phase switch
            {
                Phase.Ready => S("kp.f1_open"),
                Phase.Opening => S("kp.f1_opening"),
                Phase.Inside => _insideText,
                Phase.Taking => S("kp.take"),
                _ => null,
            };
        }
        return null;
    }

    internal static string F1Lead()
    {
        if (!InScene) return null;
        if (_owns)
        {
            _f1At = Now;
            bool code = Location6KeypadCore.CodeAllowed(HasRight, _known != null);
            string s = (code ? F("kp.code", Location6KeypadCore.Spoken(_known)) + " " : string.Empty) + DisplayLine();
            ModLog.Line("KP-F1", $"F1 przy klawiaturze: {(code ? "kod i wyświetlacz" : "wyświetlacz, bez kodu")}");
            return s;
        }
        if (Core.Final != null && PlaceDistance() <= 3f) return StateText();
        return FarLine();
    }

    private static Target LockFurniture() =>
        Targets.All.FirstOrDefault(x => x.Kind == TargetKind.Furniture && x.Path != null && x.Path.EndsWith("Basement/Safe", StringComparison.Ordinal));

    private static bool LockWaiting()
    {
        if (!LockAlive || Core.Final != null) return false;
        try { return _lock.active; } catch { return false; }
    }

    private static string FarLine()
    {
        if (!LockWaiting() || !HasRight) return null;
        var t = LockFurniture();
        if (t == null) return null;
        var feet = WorldRefs.FeetOrZero;
        ModLog.Line("KP-F1", FormattableString.Invariant($"F1 z dala od klawiatury: gdzie jest mebel z zamkiem ({t.FlatDistance(feet):F1} m)"));
        return F("kp.f1_far", Geo.Meters(t.FlatDistance(feet)), Geo.HourAt(WalkNav.HourOf(t)));
    }

    private static string DisplayLine()
    {
        bool on = false; string text = null;
        try { if (_text != null && WorldRefs.Alive(_text)) { on = _text.gameObject.activeInHierarchy; text = _text.text; } } catch { }
        if (!on) return S("kp.f1_off");
        return F("kp.f1", Location6KeypadCore.DisplayWords(true, text, S));
    }

    internal static string DescribeFurniture(string fixedText)
    {
        var fin = Core.Final;
        if (fin == Location6KeypadCore.Kind.Lock) return S("kp.furn_lock");
        if (fin == Location6KeypadCore.Kind.Open) return _phase == Phase.Ready ? S("kp.furn_ready") : S("kp.furn_open");
        return fixedText;
    }

    internal static void CollectWorldText(List<WorldText> list)
    {
        if (_owns || !InScene || !LockAlive) return;
        try
        {
            if (_text == null || !WorldRefs.Alive(_text) || !_text.gameObject.activeInHierarchy) return;
            string words = Location6KeypadCore.DisplayWords(true, _text.text, S);
            list.Add(new WorldText { Key = "safe", Prefix = S("text.safe"), Text = words, Position = _text.transform.position, Go = _text.gameObject, StableSeconds = 0.2f, ReadDistance = 2.5f });
        }
        catch { }
    }

    internal static bool SuppressReaction(out string reason)
    {
        reason = null;
        if (!_owns) return false;
        reason = "klawiatura zamka";
        return true;
    }

    private static bool _prepared;

    internal static void Prepare(IReadOnlyList<FurnitureDef> all)
    {
        if (_prepared || all == null) return;
        foreach (var d in all)
        {
            if (d.Id != "dol.sejf" && (d.Path == null || !d.Path.EndsWith("Basement/Safe", StringComparison.Ordinal))) continue;
            d.KeepListed = true;
            d.OnUse = UseFurniture;
            string fixedText = d.Describe;
            var fixedRef = d.DescribeRef;
            d.DescribeLive = () => DescribeFurniture(Localization.Lang.Text(fixedRef, fixedText));
            _prepared = true;
        }
        ModLog.Line("KP", $"mebel z zamkiem w słowniku: {(_prepared ? "oznaczony (zostaje na liście, Enter przez moduł)" : "NIE ZNALEZIONY")}");
    }

    internal static void AddTargets(List<Target> list)
    {
        foreach (var t in list)
        {
            if (t.Kind != TargetKind.Interactive || t.Path == null || !t.Path.Contains("/Safe/")) continue;
            var tt = t;
            t.OnUse = shift => UseNear(tt, shift);
        }
    }
}
#endif
