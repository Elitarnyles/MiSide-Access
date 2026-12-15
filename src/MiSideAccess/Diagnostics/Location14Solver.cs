#if FULL
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.Location14;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location14Solver
{
    private static readonly PlanRunner R = new("scena 16");
    private static bool _init, _doneCalled;
    private static PlanRunner.Step _cur;
    private static Action _then;
    private static float _curAt, _idleSince = -1f, _nextKey = -1f;
    private static int _fails;
    private static string _failName;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails { get; private set; }

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string WayName => Localization.Strings.T("way.name");
    private static Location14Profile P => Location14Profile.Inst;
    private static string S(string key) => Location14Strings.Get(key);

    public static void DumpState()
    {
        var p = P;
        R.DumpState(p == null ? null : $"etap {p.Cur}; dzień {p.Days.Day}, krok {p.Days.Step}, cel {p.Days.Icon ?? "-"}; komputer {p.Pc.Cur}; monitor stan {p.Monitor.State}, dzień gry {p.Monitor.Inside}; ciało z telefonu {(p.Mobile.Active ? "jest" : "brak")}");
    }

    private static void Begin(PlanRunner.Step s)
    {
        _cur = s;
        _curAt = Now;
        Log("TEST-STEP", "scena 16: " + s.Name);
        try { s.Init(); } catch { }
    }

    private static Location14Profile.Stage _stage = (Location14Profile.Stage)(-1);
    private static float _stageAt = -1f, _sceneAt = -1f;

    private static float StageLimit(Location14Profile.Stage s) => s switch
    {
        Location14Profile.Stage.Room => 1500f,
        Location14Profile.Stage.Kitchen => 420f,
        Location14Profile.Stage.Monitor => 480f,
        _ => 240f,
    };

    private static bool StageStalled(Location14Profile.Stage cur)
    {
        if (R.Aborted) return true;
        if (_sceneAt < 0f) _sceneAt = Now;
        if (Now - _sceneAt > 2700f) { R.Abort("scena 16 trwa ponad 45 minut"); DumpState(); return true; }
        if (cur != _stage) { _stage = cur; _stageAt = Now; Log("TEST-STEP", $"scena 16: etap {cur}"); return false; }
        if (Now - _stageAt <= StageLimit(cur)) return false;
        R.Abort($"etap {cur} trwa ponad {StageLimit(cur):F0} s");
        DumpState();
        return true;
    }

    public static void Tick()
    {
        var p = P;
        if (p == null) return;
        if (!_init)
        {
            _init = true;
            Log("TEST-STEP", $"scena 16: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}, etap {SceneKind.EntryLevel}; warianty: {(FullPlayAutopilot.Variant("pomiar16") ? "pomiar16 " : string.Empty)}{(FullPlayAutopilot.Variant("kartridz") ? "kartridz " : string.Empty)}{(FullPlayAutopilot.Variant("pliki-dobrze") ? "pliki-dobrze " : string.Empty)}{(FullPlayAutopilot.Variant("do-pokoju") ? "do-pokoju" : string.Empty)}");
        }
        PatternTick();
        if (Keys.SyntheticPending > 0) return;
        if (StageStalled(p.Cur)) return;
        if (FullPlayAutopilot.Variant("do-pokoju") && !_doneCalled && p.Cur == Location14Profile.Stage.Room && p.Days.GoalsSaid >= 1 && Now - _stageAt > 20f)
        {
            _doneCalled = true;
            FullPlayAutopilot.Done("wariant do-pokoju: pierwszy cel dnia w pokoju");
            return;
        }
        if (_cur != null)
        {
            PlanRunner.St r;
            try { r = _cur.Run(); } catch (Exception ex) { Log("TEST-STEP-FAIL", $"{_cur.Name}: {ex.GetType().Name}"); r = PlanRunner.St.Failed; }
            if (r == PlanRunner.St.Running && Now - _curAt > _cur.Timeout) { Log("TEST-STEP", $"{_cur.Name}: przekroczony czas"); r = PlanRunner.St.Failed; }
            if (r == PlanRunner.St.Running) return;
            if (r == PlanRunner.St.Failed && !_cur.Soft) { HardFails++; Log("TEST-STEP-FAIL", _cur.Name); }
            if (r == PlanRunner.St.Failed) { _fails = _cur.Name == _failName ? _fails + 1 : 1; _failName = _cur.Name; }
            else { _fails = 0; _failName = null; }
            if (_fails >= 12) { R.Abort($"krok „{_cur.Name}” nieudany {_fails} razy pod rząd"); DumpState(); }
            _cur = null;
            _idleSince = Now;
            if (_then != null) { var t = _then; _then = null; try { t(); } catch (Exception ex) { Log("TEST-STEP-FAIL", $"krok po marszu: {ex.GetType().Name}"); } }
            return;
        }
        if (ChoiceReader.Open)
        {
            Begin(R.Choose("okno wyboru (pierwsza odpowiedź)", () => 0));
            return;
        }
        if (p.Mobile.Active) { MobileTick(p); _idleSince = Now; return; }
        if (p.Pc.Active) { PcTick(p); _idleSince = Now; return; }
        if (p.Monitor.Active) { MonitorTick(p); _idleSince = Now; return; }
        if (PauseTick(p)) { _idleSince = Now; return; }
        if (KeyHintWatcher.VisibleComponent("E") != null && !Locomotion.Active && !Interact.Busy)
        {
            Begin(R.KeyHintE(string.Empty, 30f));
            return;
        }
        if (GameplayGate.Mode != GameplayMode.Walk || Locomotion.Active || Interact.Busy) { _idleSince = Now; return; }
        switch (p.Cur)
        {
            case Location14Profile.Stage.House:
            {
                if (FullPlayAutopilot.Variant("kartridz") && p.CartridgeLeft && SceneBeats.HasFired("l16.cart_warn") && CartridgeTick(p)) return;
                if (InReach(S("oi.phone"))) { Begin(R.Use(S("oi.phone"))); return; }
                if (!R.Has(WayName)) break;
                Begin(WayIsDoor() ? R.Pass(WayName, soft: true, wait: 10f) : R.Go(WayName, soft: true, wait: 10f));
                return;
            }
            case Location14Profile.Stage.Room:
            {
                string icon = p.Days.Icon;
                string name = icon != null ? ThingName(icon) : null;
                if (name == null && R.Has(S("oi.ChairAfter"))) name = S("oi.ChairAfter");
                if (name == null) break;
                var stand = p.Days.GoalStand;
                float d = stand.HasValue ? Location14Profile.Flat(WorldRefs.FeetOrZero, stand.Value) : 99f;
                if (d <= 0.45f || InReach(name)) { Begin(R.Use(name)); return; }
                Begin(R.Go(WayName, soft: true, wait: 8f));
                return;
            }
        }
        if (_idleSince < 0f) _idleSince = Now;
        if (Now - _idleSince > 150f) { R.Abort($"150 s bez celu w etapie {p.Cur}"); DumpState(); }
    }

    private static bool InReach(string name)
    {
        Targets.RefreshNow();
        var t = Targets.All.FirstOrDefault(x => PlanRunner.Match(x, name));
        if (t == null) return false;
        float reach = Interact.Reach;
        try { var r = P?.ReachFor(t); if (r.HasValue) reach = Math.Max(reach, r.Value); } catch { }
        return t.FlatDistance(WorldRefs.FeetOrZero) <= reach;
    }

    private static bool WayIsDoor()
    {
        Targets.RefreshNow();
        var t = Targets.All.FirstOrDefault(x => x.GameWay != null);
        return t?.GameWay?.Door != null;
    }

    private static string ThingName(string icon) => icon switch
    {
        "WashUp" => S("oi.FashUp"),
        "WashDown" => S("oi.FashDown"),
        "Dress" => S("oi.Dress"),
        "Undress" => S("oi.Undress"),
        "Chair" => S("oi.Chair"),
        "Ramen" => S("oi.Ramen"),
        "Bed" => S("oi.Bed"),
        _ => null,
    };

    private static int _cartPhase;

    private static bool CartridgeTick(Location14Profile p)
    {
        switch (_cartPhase)
        {
            case 0:
                _cartPhase = 1;
                Begin(R.Go("Drzwi do sypialni", soft: true, wait: 8f));
                _then = () => Begin(R.Pass("Drzwi do sypialni", soft: true, wait: 5f));
                return true;
            case 1:
                _cartPhase = 2;
                try { var c = p.O.Go(Location14Profile.Cartridge); if (c != null) { Look.CancelAround("test"); Look.AimAt(c.transform.position); } } catch { }
                Begin(R.Sleep(1.5f));
                return true;
            case 2:
                _cartPhase = 3;
                Begin(R.Go(S("oi.cartridge"), soft: true, wait: 8f));
                _then = () => Begin(R.Use(S("oi.cartridge"), wait: 8f));
                return true;
        }
        return false;
    }

    private static void MobileTick(Location14Profile p)
    {
        if (Now < _nextKey || p.Mobile.Marching) return;
        bool play = false;
        try { play = p.Mobile.Mm != null && p.Mobile.Mm.play; } catch { }
        if (!play) return;
        if (Speech.ProtectedBusy()) return;
        R.Press(Keys.ItemRead, "Shift z Home: marsz ciała z telefonu (Dalsza droga)", KeyCode.LeftShift);
        Log("TEST-STEP", "scena 16: Shift z Home ciałem z telefonu");
        _nextKey = Now + 3f;
    }

    private static int _pcAutoDay = -1;
    private static Location14Pc.Prog _pcAutoProg;
    private static bool _stopDone, _snakeDone, _helloDone, _filesForced;
    private static bool Snake19 => FullPlayAutopilot.Variant("o19a");
    private static bool _snakeEndLogged, _snake19Done;
    private static float _snakeLogAt = -100f;
    private static float _snakeAt = -1f, _deskAt = -1f, _deskBusyAt = -1f;
    private static string _deskItemsWas;
    private static int _sliderPhase;

    private static void PcTick(Location14Profile p)
    {
        var pc = p.Pc;
        if (Now < _nextKey) return;
        int day = p.Days.Day;
        switch (pc.Cur)
        {
            case Location14Pc.Prog.Print:
            case Location14Pc.Prog.Files:
            case Location14Pc.Prog.Sliders:
                if (day >= 2)
                {
                    if (_pcAutoDay == day && _pcAutoProg == pc.Cur) return;
                    if (Speech.ProtectedBusy()) return;
                    _pcAutoDay = day;
                    _pcAutoProg = pc.Cur;
                    AutoTwice($"automat programu {pc.Cur} (dzień {day})");
                    return;
                }
                if (pc.Cur == Location14Pc.Prog.Print) PrintByHand(pc);
                else if (pc.Cur == Location14Pc.Prog.Files) FilesByHand(p, pc);
                else SlidersByHand(pc);
                return;
            case Location14Pc.Prog.Desktop:
                DesktopTick(pc);
                return;
        }
    }

    private static void AutoTwice(string why)
    {
        R.Press(Keys.Use, "Shift z Enter (" + why + ")", KeyCode.LeftShift);
        Log("TEST-STEP", "scena 16: " + why + ": pierwsze Shift z Enter");
        Begin(R.Sleep(1.0f));
        _then = () => { R.Press(Keys.Use, "Shift z Enter drugi raz (" + why + ")", KeyCode.LeftShift); };
        _nextKey = Now + 3f;
    }

    private static int _letterDone = -1;
    private static float _letterSeen = -1f;

    private static void PrintByHand(Location14Pc pc)
    {
        int l = pc.TestLetter;
        if (l < 0) { _letterSeen = -1f; return; }
        if (_letterSeen < 0f) { _letterSeen = Now; return; }
        if (Now - _letterSeen < 0.5f) return;
        string button = l switch { 0 => "Down", 1 => "Up", 2 => "Left", _ => "Right" };
        TestInput.Active = true;
        TestInput.Tap(button, ModLog.LineNo, 0);
        Log("TEST-SIM", $"pisanie: przycisk gry {button} (jak klawisz gracza)");
        _letterSeen = -1f;
        _nextKey = Now + 0.25f;
    }

    private static int _filesStep;

    private static void FilesByHand(Location14Profile p, Location14Pc pc)
    {
        if (FullPlayAutopilot.Variant("pliki-dobrze") && !_filesForced)
        {
            _filesForced = true;
            ForceFilesGood(p);
            _nextKey = Now + 2f;
            return;
        }
        var (fi, wi) = pc.TestBadFile();
        if (fi < 0) return;
        if (!pc.TestHolding)
        {
            if (pc.TestSelected != fi) { R.Press(Keys.ItemNext, "Page Down: plik"); _nextKey = Now + 0.2f; return; }
            R.Press(Keys.Use, "Enter: weź plik");
            _nextKey = Now + 0.4f;
            return;
        }
        int want = pc.TestWindowIndex(wi);
        if (pc.TestSelected != want) { R.Press(Keys.ItemNext, "Page Down: okno"); _nextKey = Now + 0.2f; return; }
        R.Press(Keys.Use, "Enter: odłóż plik");
        _nextKey = Now + 0.6f;
    }

    private static void ForceFilesGood(Location14Profile p)
    {
        try
        {
            var g = p.Pc.G;
            int moved = 0;
            foreach (int w in new[] { 1, 2, 3, 4 })
            {
                var list = w switch { 1 => g.filesRed, 2 => g.filesYellow, 3 => g.filesGreen, _ => g.filesBlue };
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var f = list[i];
                    int c = f.GetComponent<Il2Cpp.Location14_PCFiles>().indexColor;
                    int need = c switch { 0 => 1, 3 => 2, 1 => 3, _ => 4 };
                    if (need == w) continue;
                    list.RemoveAt(i);
                    var to = need switch { 1 => g.filesRed, 2 => g.filesYellow, 3 => g.filesGreen, _ => g.filesBlue };
                    to.Add(f);
                    moved++;
                }
            }
            g.SetPositionsFiles(false);
            Log("TEST-STEP", $"scena 16: wariant pliki-dobrze: {moved} plików ułożonych dobrze bez sprawdzenia gry (stan „wszystko dobrze od startu”)");
            R.Press(Keys.Info1, "F1: stan programu z plikami");
        }
        catch (Exception ex) { Log("TEST-STEP", $"scena 16: wariant pliki-dobrze nie wyszedł: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void SlidersByHand(Location14Pc pc)
    {
        var cs = pc.TestCircles();
        var sl = pc.TestSliderValues();
        if (cs.Count == 0 || sl.Length < 3) return;
        int ci = cs.FindIndex(c => !c.Ready);
        if (ci < 0) return;
        var c = cs[ci];
        float[] v = { c.X, c.Y, c.Z };
        int circleItem = 3 + ci;
        if (_sliderPhase == 0)
        {
            if (pc.TestSelected != circleItem) { R.Press(Keys.ItemNext, "Page Down: koło"); _nextKey = Now + 0.15f; return; }
            _sliderPhase = 1;
            return;
        }
        for (int k = 0; k < 3; k++)
        {
            if (Mathf.Abs(sl[k] - v[k]) <= 0.33f) continue;
            if (pc.TestSelected != k) { R.Press(Keys.ItemNext, "Page Down: suwak"); _nextKey = Now + 0.15f; return; }
            R.Press(sl[k] < v[k] ? Keys.TurnRight : Keys.TurnLeft, sl[k] < v[k] ? "kropka: suwak w górę" : "przecinek: suwak w dół");
            _nextKey = Now + 0.12f;
            return;
        }
        if (pc.TestSelected != circleItem) { R.Press(Keys.ItemNext, "Page Down: koło"); _nextKey = Now + 0.15f; return; }
        R.Press(Keys.Use, "Enter: kliknij koło");
        _sliderPhase = 0;
        _nextKey = Now + 0.5f;
    }

    private static void DesktopTick(Location14Pc pc)
    {
        if (_deskAt < 0f) _deskAt = Now;
        if (Now - _deskAt < 2f) return;
        if (Speech.ProtectedBusy())
        {
            if (_deskBusyAt < 0f) _deskBusyAt = Now;
            if (Now - _deskBusyAt < 6f) return;
            if (Now - _deskBusyAt < 6.1f) Log("TEST-STEP", "scena 16: pulpit: mowa chroniona trwa ponad 6 s; test idzie dalej");
        }
        else _deskBusyAt = -1f;
        var items = pc.TestDesktopNames();
        string joined = string.Join(" | ", items);
        if (joined != _deskItemsWas) { _deskItemsWas = joined; Log("TEST-STEP", "scena 16: pulpit, lista: " + (joined.Length == 0 ? "pusta" : joined)); }
        if (items.Count == 0) return;
        string want;
        Action after = null;
        if (!_stopDone)
        {
            string close = items.FirstOrDefault(i => i.StartsWith("Zamknij okno", StringComparison.Ordinal));
            if (close != null && pc.TestStopOpen) { want = close; after = () => _stopDone = true; }
            else want = items.FirstOrDefault(i => i.Contains("Scriptor")) ?? items.FirstOrDefault(i => i.StartsWith("Ikona", StringComparison.Ordinal) && !i.Contains("HELLO", StringComparison.OrdinalIgnoreCase) && !i.Contains("Snake"));
        }
        else if (!_snakeDone)
        {
            if (pc.SnakeOpened && _snakeAt < 0f) _snakeAt = Now;
            if (_snakeAt >= 0f)
            {
                if (Snake19)
                {
                    int sc = pc.TestSnakeScore;
                    bool enough = (sc >= 25 && Now - _snakeAt > 2f) || pc.TestSnakeEnd != 0 || Now - _snakeAt > 150f;
                    if (!enough) { if (Now - _snakeLogAt > 15f) { _snakeLogAt = Now; Log("TEST-STEP", FormattableString.Invariant($"o19a: wąż, wynik {sc} po {Now - _snakeAt:F0} s")); } return; }
                    if (!_snakeEndLogged) { _snakeEndLogged = true; Log("TEST-STEP", FormattableString.Invariant($"o19a: wąż kończy: wynik {sc}, koniec gry {pc.TestSnakeEnd}, po {Now - _snakeAt:F0} s; zamykam okno")); }
                }
                else if (Now - _snakeAt < 4f) return;
                want = items.FirstOrDefault(i => i.StartsWith("Zamknij okno", StringComparison.Ordinal));
                after = () => _snakeDone = true;
            }
            else want = items.FirstOrDefault(i => i.Contains("Snake"));
        }
        else
        {
            if (Snake19) { if (!_snake19Done) { _snake19Done = true; FullPlayAutopilot.Done("o19a: wąż z automatem sprawdzony, okno zamknięte"); } return; }
            if (_helloDone) return;
            want = items.FirstOrDefault(i => i.Contains("HELLO", StringComparison.OrdinalIgnoreCase));
            after = () => _helloDone = true;
        }
        if (want == null) return;
        int idx = items.IndexOf(want);
        if (pc.TestSelected != idx) { R.Press(Keys.ItemNext, "Page Down: pulpit"); _nextKey = Now + 0.2f; return; }
        R.Press(Keys.Use, "Enter: " + want);
        Log("TEST-STEP", "scena 16: pulpit: " + want);
        after?.Invoke();
        _nextKey = Now + 2.5f;
    }

    private static bool _thoughtDone;
    private static float _lineQuietAt = -1f, _busySince = -1f, _printSeen = -1f, _readerBusySince = -1f, _monKeyAt = -1f;

    private static void MonPress(KeyCode key, string action)
    {
        R.Press(key, action);
        _monKeyAt = Now;
    }

    private static bool BusyCapped(string where)
    {
        if (!Speech.ProtectedBusy()) { _busySince = -1f; return false; }
        if (_busySince < 0f) _busySince = Now;
        if (Now - _busySince < 8f) return true;
        if (Now - _busySince < 8.1f) Log("TEST-STEP", $"scena 16: {where}: mowa chroniona trwa ponad 8 s; test idzie dalej");
        return false;
    }

    private static void MonitorTick(Location14Profile p)
    {
        var m = p.Monitor;
        if (Now < _nextKey) return;
        bool readerBusy = Speech.RawQuietAt > Speech.Clock;
        if (readerBusy && _readerBusySince < 0f) _readerBusySince = Now;
        if (!readerBusy) _readerBusySince = -1f;
        if (readerBusy && Now - Math.Max(_readerBusySince, _monKeyAt) < 20f) return;
        if (m.TestChoice)
        {
            if (BusyCapped("wybór na monitorze")) return;
            MonPress(Keys.Use, "Enter: wybór (pierwsza pozycja)");
            _nextKey = Now + 1.5f;
            return;
        }
        if (m.TestDialogue)
        {
            if (!m.TestCanAdvance) return;
            if (m.TestPrinting)
            {
                if (_printSeen < 0f) { _printSeen = Now; return; }
                if (Now - _printSeen < 0.5f) return;
                _printSeen = -1f;
                _lineQuietAt = -1f;
                MonPress(Keys.Use, "Enter: dalej w rozmowie (gra jeszcze wypisuje wiersz)");
                _nextKey = Now + 0.6f;
                return;
            }
            _printSeen = -1f;
            if (BusyCapped("rozmowa na monitorze") || Speech.QueueLength > 0) { _lineQuietAt = -1f; return; }
            if (_lineQuietAt < 0f) { _lineQuietAt = Now; return; }
            if (Now - _lineQuietAt < 0.4f) return;
            _lineQuietAt = -1f;
            MonPress(Keys.Use, "Enter: dalej w rozmowie");
            _nextKey = Now + 0.6f;
            return;
        }
        if (m.TestCanLastClick)
        {
            if (BusyCapped("kliknięcie w stanie 4")) return;
            MonPress(Keys.Use, "Enter: kliknięcie w stanie 4");
            _nextKey = Now + 3f;
            return;
        }
        if (!m.TestCanClick || BusyCapped("rzecz na monitorze")) return;
        var items = m.TestItems;
        if (items.Count == 0) return;
        string want = items.FirstOrDefault(i => i == S("mon.Mita"));
        if (want == null && !_thoughtDone) { want = items.FirstOrDefault(i => i == S("mon.Bed")); if (want != null) _thoughtDone = true; }
        want ??= items.FirstOrDefault(i => i == S("mon.Chair"));
        if (want == null) return;
        int idx = items.IndexOf(want);
        if (m.TestSelectedIndex != idx) { MonPress(Keys.ItemNext, "Page Down: rzecz na monitorze"); _nextKey = Now + 0.2f; return; }
        MonPress(Keys.Use, "Enter: " + want);
        Log("TEST-STEP", "scena 16: monitor: " + want);
        _nextKey = Now + 2.5f;
    }

    private static int _pausePhase;
    private static float _pauseAt = -1f;

    private static bool PauseTick(Location14Profile p)
    {
        if (_pausePhase >= 3 || p.Cur != Location14Profile.Stage.Room || p.Days.Day != 1 || p.Days.Icon == null) return false;
        bool inPause = Screens.ScreenTracker.IsPause(Screens.ScreenTracker.CurrentId);
        switch (_pausePhase)
        {
            case 0:
                if (GameplayGate.Mode != GameplayMode.Walk || Locomotion.Active || Interact.Busy) return false;
                TestInput.Active = true;
                TestInput.Tap("Cancel", ModLog.LineNo, 0);
                Log("TEST-STEP", "scena 16: pauza w pokoju (Escape gry)");
                _pausePhase = 1; _pauseAt = Now;
                return true;
            case 1:
                if (inPause && Now - _pauseAt > 4f)
                {
                    Log("TEST-PAUSE", $"pauza w pokoju: ekran {Screens.ScreenTracker.CurrentId}");
                    TestInput.Tap("Cancel", ModLog.LineNo, 0);
                    _pausePhase = 2; _pauseAt = Now;
                    return true;
                }
                if (!inPause && Now - _pauseAt > 6f) { Log("TEST-PAUSE", "pauza się nie otworzyła"); _pausePhase = 3; }
                return true;
            case 2:
                if (!inPause || Now - _pauseAt > 6f) { Log("TEST-PAUSE", $"powrót z pauzy: {(inPause ? "NIE" : "tak")}"); _pausePhase = 3; }
                return true;
        }
        return false;
    }

    private static int _silentSeen;

    private static void PatternTick()
    {
        if (SaveNotice.SilentCount == _silentSeen) return;
        _silentSeen = SaveNotice.SilentCount;
        CopyPattern("cichy16");
    }

    internal static void CopyPattern(string name)
    {
        try
        {
            string local = FrameProbe.LocalDir;
            if (local == null) { Log("TEST-PATTERN", $"{name}: brak folderu .local (plik strażnika)"); return; }
            string dir = System.IO.Path.Combine(local, "pelna-0140-wzorce-ZAWIERA-SPOILERY", name);
            System.IO.Directory.CreateDirectory(dir);
            string save = System.IO.Path.Combine(Application.persistentDataPath, "Save");
            string src = System.IO.Path.Combine(save, "Continue");
            if (!System.IO.File.Exists(src)) { Log("TEST-PATTERN", $"{name}: brak pliku Continue"); return; }
            string dst = System.IO.Path.Combine(dir, "Continue");
            System.IO.File.Copy(src, dst, true);
            string sha;
            using (var h = System.Security.Cryptography.SHA256.Create()) sha = Convert.ToHexString(h.ComputeHash(System.IO.File.ReadAllBytes(dst)));
            long len = new System.IO.FileInfo(dst).Length;
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "wzorzec-lista.txt"), $"Continue {len} {sha} {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}\n");
            Log("TEST-PATTERN", $"{name}: Continue {len} B, SHA256 {sha.Substring(0, 8)}… w folderze wzorców");
        }
        catch (Exception ex) { Log("TEST-PATTERN", $"{name}: kopia nie wyszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void CheckSnake19(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        C(Has("BUTTON-BRIDGE łatki mostu przycisków: 2 z 2") && Has("BUTTON-BRIDGE zakres: Location14_PCSnaker.Update"), "S19A BRIDGE: " + Last(" BUTTON-BRIDGE łatki mostu"));
        C(Has("SNAKE-AUTO wąż na ekranie; automat włączony"), "S19A AUTO: " + Last(" SNAKE-AUTO wąż na ekranie"));
        C(Has("SNAKE-AUTO gra 1: automat gra"), "S19A START: " + (Has("SNAKE-AUTO gra 1: automat gra") ? "automat ruszył sam (pierwsze naciśnięcie)" : "BRAK"));
        int ach = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 19 w"));
        C(ach >= 0, "S19A ACH: " + (ach >= 0 ? Tail(seg[ach], "ACH-EVENT") : "BRAK wpisu nr 19"));
        int lose = Array.FindIndex(seg, l => l.Contains(" PC-SNAKE przegrana"));
        C(ach >= 0 && (lose < 0 || lose > ach), "S19A NOLOSE: " + (lose < 0 ? "bez przegranej" : lose > ach ? "przegrana dopiero po 25" : "PRZEGRANA przed 25: " + Tail(seg[lose], "PC-SNAKE")));
        C(Has("PC-SNAKE wąż zamknięty") && Has("SNAKE-AUTO wąż zamknięty po"), "S19A CLOSE: " + Last(" SNAKE-AUTO wąż zamknięty po"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł") || (l.Contains(" SNAKE-AUTO ") && l.Contains("krok automatu:")));
        C(exc == 0, $"S19A EXC: wyjątków i łatek, które nie weszły: {exc}");
        int stepFail = seg.Count(l => l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"S19A STEP-FAIL: {stepFail}");
    }
    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        int index = SceneKind.EighteenthLocationIndex;
        var seg = Location7Solver.LocSegment(all, index);
        C(seg.Length > 0, $"S16 ENTRY [{index}]{(fromPrevious ? " z poprzedniej sceny (łańcuch)" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        bool Has(string s) => seg.Any(l => l.Contains(s));
        int Count(string s) => seg.Count(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        if (Snake19) { CheckSnake19(seg, C); return; }
        bool shortRun = FullPlayAutopilot.Variant("do-pokoju");
        bool fromDay1 = seg.Length > 0 && seg[0].Contains("etap 1");
        bool w = FullPlayAutopilot.WeightsAll(seg, all, 30.0, out string wr, new HashSet<string>(StringComparer.Ordinal) { "l16.kick", "l16.dark", "l16.room" });
        C(w, $"S16 WEIGHT: {wr}");
        C(!fromDay1 ? Has("L16-STAGE House -> Phone") || Has("L16-STAGE House -> Mobile") || Has("L16-STAGE House -> Kitchen") : true, "S16 PHONE: " + (Has("L16-STAGE House ->") ? Last(" L16-STAGE House ->") : fromDay1 ? "wejście od dnia 1 (bez części 1)" : "BRAK telefonu"));
        if (!fromDay1)
        {
            C(Has("MOBILE chodzenie zdalne skończone") || Has("L16-STAGE Mobile -> Kitchen"), "S16 MOBILE: " + Last(" MOBILE chodzenie zdalne skończone"));
            ModLog.Line("TEST-INFO", $"S16 MOBILE-DOOR: popchnięć przy drzwiach {Count(" MOBILE-DOOR ")}; marsz: {string.Join(" | ", seg.Where(l => l.Contains(" MOBILE marsz")).Select(l => Tail(l, "MOBILE")).Take(6))}");
            C(Has(" BEAT l16.grab:") && Has(" BEAT l16.kick:"), $"S16 KITCHEN: chwycenie {(Has(" BEAT l16.grab:") ? "tak" : "BRAK")}, cios {(Has(" BEAT l16.kick:") ? "tak" : "BRAK")}");
            C(Has("cichy zapis gry w scenie [16]: zdanie profilu"), "S16 SILENT: " + Last(" SAVE cichy zapis gry"));
            C(Has("TEST-PATTERN cichy16: Continue"), "S16 PATTERN: " + Last(" TEST-PATTERN cichy16"));
            var ring = seg.FirstOrDefault(l => l.Contains(" L16-RING napis na pierścieniu:"));
            ModLog.Line("TEST-INFO", $"S16 RING: {(ring != null ? Tail(ring, "L16-RING") : "bez animacji pierścienia w tym przebiegu")}");
        }
        if (!fromDay1 && FullPlayAutopilot.Variant("kartridz"))
        {
            bool warn = Has("L16-BEAT ostrzeżenie przed punktem bez powrotu");
            bool taken = seg.Any(l => (l.Contains("ObjectInteractive.Click") || l.Contains(" CALL ")) && l.Contains("Cartridge Console"));
            C(warn && taken, $"S16 CART: przypomnienie {(warn ? Last(" L16-BEAT ostrzeżenie") : "BRAK")}; kartridż {(taken ? "wzięty" : "NIE wzięty")}");
        }
        if (shortRun) return;
        int days = seg.Count(l => l.Contains(" L16-GOAL "));
        C(Has("dzień 999") || Has(" BEAT l16.last_day:"), $"S16 DAYS: celów dnia {days}; ostatni dzień {(Has(" BEAT l16.last_day:") ? "tak" : "BRAK")}; przewijanie {(Has(" BEAT l16.skip:") ? "tak" : "BRAK")}");
        int progs = Count(" PC-PROG None -> Print") + Count(" PC-PROG None -> Files") + Count(" PC-PROG None -> Sliders");
        C(progs >= 15, $"S16 PC: programów {progs} (oczekiwane 15: trzy w każdym z pięciu dni); automatów {Count(" PC-AUTO automat programu rusza")}");
        C(Count(" TEST-SIM pisanie: przycisk gry") >= 20 && Count(" PC-FILES Enter gracza: plik") >= 1 && Count(" PC-CIRCLE Enter gracza: koło") >= 1,
            $"S16 PC-HAND: liter klawiszem gry {Count(" TEST-SIM pisanie: przycisk gry")}, plików klawiszami moda {Count(" PC-FILES Enter gracza: plik")}, kół {Count(" PC-CIRCLE Enter gracza: koło")}, ruchów suwaka {Count(" PC-SLIDER klawisz gracza")}");
        if (FullPlayAutopilot.Variant("pliki-dobrze")) C(Has("PC-FILES") && seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("Wszystkie pliki leżą już")), "S16 FILES-OK: " + (seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("Wszystkie pliki leżą już")) ? "zdanie o stanie padło" : "BRAK zdania"));
        C(Has(" BEAT l16.screamer:"), "S16 SCREAMER: " + Last(" BEAT l16.screamer:"));
        C(Has("PC-SNAKE wąż otwarty") && Has("PC-SNAKE wąż zamknięty"), $"S16 SNAKE: {(Has("PC-SNAKE wąż otwarty") ? "otwarty" : "BRAK")}, {(Has("PC-SNAKE wąż zamknięty") ? "zamknięty" : "BRAK")}");
        C(Has("PC-DESK Enter gracza: kliknięte Icon HelloGame"), "S16 HELLO: " + Last(" PC-DESK Enter gracza: kliknięte Icon HelloGame"));
        C(Has(" MON kliknięcie w stanie 4") || Has("Enter gracza: kliknięcie w stanie 4"), $"S16 MONITOR: kliknięć rzeczy {Count(" MON Enter gracza: kliknięta rzecz")}, wierszy {Count(" MON-LINE ")}, wyborów {Count(" MON Enter gracza: wybór")}, stan 4 {(Has("kliknięcie w stanie 4") ? "kliknięty" : "BRAK")}");
        C(Has(" BEAT l16.attack:"), "S16 ATTACK: " + Last(" BEAT l16.attack:"));
        bool printChoice = Has("druk dokończony; gra czeka na wybór");
        bool choiceBad = Has("wybór bez rozmowy w grze") || Has("MON wybór: ");
        C(!choiceBad && Count(" MON Enter gracza: wybór") >= 1, $"S16 MON-PRINT: Enter w trakcie druku {Count("druk dokończony")}×, w tym przed wyborem {(printChoice ? "tak" : "nie (przypadek z harnessu H6b)")}; wyborów {Count(" MON Enter gracza: wybór")}; błąd wyboru {(choiceBad ? "TAK" : "nie")}");
        bool chairNear = seg.Any(l => l.Contains(" USE ") && l.Contains(S("oi.ChairAfter") ?? "@@") && l.Contains("rzecz dnia w zasięgu"));
        bool chairBlocked = seg.Any(l => l.Contains(" USE ") && l.Contains(S("oi.ChairAfter") ?? "@@") && l.Contains("gra nie uznała celu"));
        C(chairNear && !chairBlocked, $"S16 CHAIR-AFTER: Enter na krześle po straszaku {(chairNear ? "kliknął bez celowania" : "BRAK")}{(chairBlocked ? ", celowanie nieudane" : string.Empty)}");
        var pause = seg.FirstOrDefault(l => l.Contains(" TEST-PAUSE pauza w pokoju: ekran"));
        C(pause != null && !Has("Nieznany ekran"), "S16 PAUSE: " + (pause != null ? Tail(pause, "TEST-PAUSE") : "BRAK"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
        C(exc == 0, $"S16 EXC: wyjątków i łatek, które nie weszły: {exc}");
        int missing = Count(" MISSING-NAME ");
        ModLog.Line("TEST-INFO", $"S16 MISSING-NAME: {missing}: {string.Join(" | ", seg.Where(l => l.Contains(" MISSING-NAME ")).Select(l => Tail(l, "MISSING-NAME")).Take(8))}");
    }
}
#endif
