#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.Location13;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location13Solver
{
    private static readonly PlanRunner R = new("scena 15");
    private static bool _init;
    private static PlanRunner.Step _cur;
    private static Action _then;
    private static float _curAt, _idleSince = -1f, _nextPress = -1f, _phaseAt = -1f;
    private static int _fails, _phase, _presses;
    private static string _failName;
    private static readonly Queue<string> Seq = new();

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails { get; private set; }

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string WayName => Localization.Strings.T("way.name");
    private static Location13Profile P => Location13Profile.Inst;
    private static bool Manual => FullPlayAutopilot.Variant("konsola-recznie");

    public static void DumpState()
    {
        var p = P;
        R.DumpState(p == null ? null : $"etap {p.Cur}; konsola: ekran {p.Console.Cur}, faza testu {_phase}, porażek logowania {p.Console.Fails}");
    }

    private static void Begin(PlanRunner.Step s)
    {
        _cur = s;
        _curAt = Now;
        Log("TEST-STEP", "scena 15: " + s.Name);
        try { s.Init(); } catch { }
    }

    private static Location13Profile.Stage _stage = (Location13Profile.Stage)(-1);
    private static bool _doneCalled;
    private static float _stageAt = -1f, _sceneAt = -1f;

    private static float StageLimit(Location13Profile.Stage s) => s == Location13Profile.Stage.Console ? (Arcade15 ? 450f : 300f) : 150f;

    private static bool StageStalled(Location13Profile.Stage cur)
    {
        if (R.Aborted) return true;
        if (_sceneAt < 0f) _sceneAt = Now;
        if (Now - _sceneAt > (Arcade15 ? 720f : 600f)) { R.Abort("scena 15 trwa za długo"); DumpState(); return true; }
        if (cur != _stage) { _stage = cur; _stageAt = Now; return false; }
        if (Now - _stageAt <= StageLimit(cur)) return false;
        R.Abort($"etap {cur} trwa ponad {StageLimit(cur):F0} s");
        DumpState();
        return true;
    }

    public static void Tick()
    {
        if (!_init) { _init = true; Log("TEST-STEP", $"scena 15: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}; wariant konsoli: {(Manual ? "ręcznie z błędami, rysunek, gra zręcznościowa, potem automat" : "automat od razu")}"); }
        if (Keys.SyntheticPending > 0) return;
        var p = P;
        if (p == null) return;
        if (StageStalled(p.Cur)) return;
        if ((FullPlayAutopilot.Variant("do-konsoli15") || Arcade15) && !_doneCalled && p.Cur > Location13Profile.Stage.Console)
        {
            _doneCalled = true;
            FullPlayAutopilot.Done(Arcade15 ? $"o19g: konsola skończona; zatrzymań przy grze zręcznościowej {_arcStops}" : "wariant do-konsoli15: konsola skończona");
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
            Begin(R.Choose("pytanie", () =>
            {
                var t = ChoiceReader.Texts;
                int i = t.ToList().FindIndex(x => x != null && (x.Contains("rdzeń") || x.Contains("sposób")));
                if (i >= 0) return i;
                return t.ToList().FindIndex(x => x != null && x.StartsWith("Nieważne", StringComparison.Ordinal));
            }));
            return;
        }
        if (p.Console.Active) { ConsoleTick(p); _idleSince = Now; return; }
        if (MinigameHost.Owns) { _idleSince = Now; return; }
        if (GameplayGate.Mode != GameplayMode.Walk || Locomotion.Active || Interact.Busy) { _idleSince = Now; return; }
        switch (p.Cur)
        {
            case Location13Profile.Stage.Talk1:
            case Location13Profile.Stage.Talk2:
                if (!p.TalkUsable) return;
                if (!R.Has(WayName)) break;
                Begin(R.Go(WayName, soft: true, wait: 5f));
                _then = () => Begin(R.Use("Mita"));
                return;
            case Location13Profile.Stage.CoreEnter:
            case Location13Profile.Stage.Activation:
            case Location13Profile.Stage.Index:
                Begin(R.Go(WayName, soft: true, wait: 5f));
                return;
            case Location13Profile.Stage.Console:
                if (Manual && _phase == 2 && p.Console.Fails >= 2) { DrawingStep(p); return; }
                if (!R.Has(Location13Strings.Get("oi.pc"))) break;
                Begin(R.Go(WayName, soft: true, wait: 5f));
                _then = () => Begin(R.Use(Location13Strings.Get("oi.pc")));
                return;
            case Location13Profile.Stage.Sofa:
                if (!SceneBeats.IsHeard("l13.mita_exit") && Now - _stageAt < 4f) return;
                Begin(R.Go(WayName, soft: true, wait: 5f));
                _then = () => Begin(R.Use(Location13Strings.Get("oi.sofa")));
                return;
            case Location13Profile.Stage.Door:
                if (!R.Has(Location13Strings.Get("oi.door16"))) break;
                Begin(R.Go(WayName, soft: true, wait: 5f));
                _then = () => Begin(R.Use(Location13Strings.Get("oi.door16")));
                return;
        }
        if (_idleSince < 0f) _idleSince = Now;
        if (Now - _idleSince > 150f) { R.Abort($"150 s bez celu w etapie {p.Cur}"); DumpState(); }
    }

    private static float _drawAt = -1f;

    private static void DrawingStep(Location13Profile p)
    {
        var d = p.Drawing();
        if (_drawAt < 0f)
        {
            _drawAt = Now;
            if (d != null) { Look.CancelAround("test"); Look.AimAt(d.transform.position); Log("TEST-STEP", "scena 15: wzrok na rysunek przy monitorze (jak gracz, który się rozgląda)"); }
            return;
        }
        if (Now - _drawAt < 2f) return;
        if (R.Has(Location13Strings.Get("t.drawing")))
        {
            _phase = 3;
            Begin(R.Select(Location13Strings.Get("t.drawing"), wait: 5f, soft: true));
            _then = () => { R.Press(Keys.ItemDescribe, "End na rysunku"); Log("TEST-STEP", "scena 15: End na rysunku"); };
            return;
        }
        if (Now - _drawAt > 8f) { Log("TEST-STEP", "scena 15: rysunek nie trafił na listę w 8 s"); _phase = 3; }
    }

    private static void ConsoleTick(Location13Profile p)
    {
        var c = p.Console;
        if (Now < _nextPress) return;
        if (Arcade15) { ArcadeTick(p, c); return; }
        if (c.ArcadeStopped && !_arcAsked) { _arcAsked = true; Log("TEST-STEP", "scena 15: automat stoi przy grze zręcznościowej, test prowadzi dalej bez gry"); AutoTwice(); return; }
        if (!Manual)
        {
            if (c.Cur == Location13Console.Screen.Entry && !c.AutoUsed && c.EntryReady) { AutoTwice(); }
            return;
        }
        if (Seq.Count > 0)
        {
            if (c.Cur == Location13Console.Screen.Entry || c.Cur == Location13Console.Screen.Folders)
            {
                string b = Seq.Dequeue();
                c.TestPress(b);
                _presses++;
                _nextPress = Now + 0.45f;
            }
            return;
        }
        switch (_phase)
        {
            case 0:
            case 1:
                if (c.Fails < _phase) return;
                if (c.Cur != Location13Console.Screen.Entry || !c.EntryReady) return;
                foreach (var b in new[] { "Interactive", "Left", "Interactive", "Left", "Interactive" }) Seq.Enqueue(b);
                Log("TEST-STEP", $"scena 15: błędne logowanie {_phase + 1} (przyciski gry przez most konsoli)");
                _phase++;
                _nextPress = Now + 1.5f;
                return;
            case 3:
                if (c.Cur != Location13Console.Screen.Entry || !c.EntryReady) return;
                foreach (var b in new[] { "Left", "Left", "Left", "Interactive", "Right", "Right", "Right", "Down", "Interactive", "Up", "Right", "Interactive" }) Seq.Enqueue(b);
                Log("TEST-STEP", "scena 15: logowanie ręcznie");
                _phase = 4;
                _nextPress = Now + 1.5f;
                return;
            case 4:
                if (c.Cur != Location13Console.Screen.Folders)
                {
                    if (c.Fails >= 3 && c.Cur == Location13Console.Screen.Entry && c.EntryReady) { Log("TEST-STEP", "scena 15: ręczne logowanie nie wyszło, automat"); AutoTwice(); _phase = 7; }
                    return;
                }
                if (_phaseAt < 0f) _phaseAt = Now;
                if (Now - _phaseAt < 2f) return;
                {
                    int i = c.TestFolderIndex(33);
                    int cur = c.TestCursor;
                    if (i < 0) { Log("TEST-STEP", "scena 15: brak folderu z grą zręcznościową"); _phase = 6; return; }
                    if (cur != i) { c.TestPress(cur < i ? "Down" : "Up"); _nextPress = Now + 0.45f; return; }
                    c.TestPress("Interactive");
                    _phase = 5; _phaseAt = Now; _nextPress = Now + 2f;
                    return;
                }
            case 5:
                if (c.Cur == Location13Console.Screen.Game)
                {
                    if (Now - _phaseAt < 4f) return;
                    c.TestExitGame();
                    _phase = 6; _phaseAt = Now; _nextPress = Now + 2f;
                    return;
                }
                if (c.Cur != Location13Console.Screen.Folders) return;
                {
                    int i = c.TestFolderIndex(12);
                    int cur = c.TestCursor;
                    if (i < 0) { _nextPress = Now + 0.5f; if (Now - _phaseAt > 6f) { Log("TEST-STEP", "scena 15: brak pozycji gry zręcznościowej"); _phase = 6; } return; }
                    if (cur != i) { c.TestPress(cur < i ? "Down" : "Up"); _nextPress = Now + 0.45f; return; }
                    c.TestPress("Interactive");
                    _nextPress = Now + 2f;
                    return;
                }
            case 6:
                if (c.Cur != Location13Console.Screen.Folders) return;
                AutoTwice();
                _phase = 7;
                return;
        }
    }

    private static void AutoTwice()
    {
        R.Press(Keys.Use, "Shift z Enter (automat konsoli)", KeyCode.LeftShift);
        Begin(R.Sleep(1.2f));
        _then = () => { R.Press(Keys.Use, "Shift z Enter drugi raz (automat konsoli)", KeyCode.LeftShift); Log("TEST-STEP", "scena 15: automat konsoli na żądanie"); };
        _nextPress = Now + 5f;
    }

    private static bool Arcade15 => FullPlayAutopilot.Variant("o19g");
    private static bool _arcAsked;
    private static int _arcPhase, _arcStops, _arcPresses;
    private static float _arcAt = -1f, _arcLogAt = -100f;

    private static void ArcadeTick(Location13Profile p, Location13Console c)
    {
        switch (_arcPhase)
        {
            case 0:
                if (c.Cur != Location13Console.Screen.Entry || !c.EntryReady || c.AutoUsed) return;
                AutoTwice();
                _arcPhase = 1; _arcAt = Now; _nextPress = Now + 1.3f;
                return;
            case 1:
                if (!c.AutoOn) { if (Now - _arcAt > 15f) { R.Abort("o19g: automat konsoli nie ruszył w 15 s"); DumpState(); } return; }
                _arcPhase = 2; _arcAt = Now; _nextPress = Now + 0.3f;
                return;
            case 2:
                R.Press(Keys.ItemRead, $"o19g: Shift z Home (zatrzymanie automatu konsoli, ekran {c.Cur})", KeyCode.LeftShift);
                _arcPhase = 3; _nextPress = Now + 0.5f;
                return;
            case 3:
                Log("TEST-ARC", $"po Shift z Home: automat prowadzi {(c.AutoOn ? "TAK (błąd)" : "nie")}, zatrzymań klawiszem {c.KeyPauses}, ekran {c.Cur}");
                _arcPresses = c.ModPresses;
                _arcPhase = 4; _nextPress = Now + 2.5f;
                return;
            case 4:
                Log("TEST-ARC", $"w przerwie bez naciśnięć automatu: {(c.ModPresses == _arcPresses ? "tak" : $"NIE ({c.ModPresses - _arcPresses})")}");
                R.Press(Keys.ItemRead, "o19g: Shift z Home (wznowienie automatu konsoli)", KeyCode.LeftShift);
                _arcPhase = 5; _nextPress = Now + 0.5f;
                return;
            case 5:
                Log("TEST-ARC", $"po drugim Shift z Home: automat prowadzi {(c.AutoOn ? "tak" : "NIE")}, wznowień {c.KeyResumes}");
                _arcPhase = 6; _arcAt = Now;
                return;
            case 6:
                if (!c.ArcadeStopped) { if (Now - _arcAt > 30f) { R.Abort("o19g: automat nie stanął w folderach w 30 s"); DumpState(); } return; }
                _arcStops++;
                Log("TEST-ARC", "automat stoi w folderach przy grze zręcznościowej");
                _arcPresses = c.ModPresses;
                _arcPhase = 7; _arcAt = Now;
                return;
            case 7:
            {
                string t = c.ArcadeText;
                if (t == null) { if (Now - _arcAt > 15f) { Log("TEST-ARC", "zdanie zatrzymania NIE padło w 15 s"); _arcPhase = 8; } return; }
                bool whole = Speech.HeardFully(t, c.ArcadeSince);
                if (!whole && Now - _arcAt < 45f) return;
                Log("TEST-ARC", $"zdanie zatrzymania wybrzmiało w całości: {(whole ? "tak" : "NIE")}; naciśnięć automatu od zatrzymania {c.ModPresses - _arcPresses}");
                R.Press(Keys.Info1, "o19g: F1 na liście folderów");
                _arcPhase = 8; _nextPress = Now + 1.5f;
                return;
            }
            case 8:
                Log("TEST-ARC", $"po F1 powtórzeń zdania o grze zręcznościowej {c.F1ArcadeRepeats}");
                _arcPhase = 9; _arcAt = Now;
                return;
            case 9:
            case 10:
            {
                int want = _arcPhase == 9 ? 33 : 12;
                if (c.Cur != Location13Console.Screen.Folders) return;
                int idx = c.TestFolderIndex(want);
                if (idx < 0) { if (Now - _arcAt > 20f) { R.Abort($"o19g: pozycji {want} nie ma na liście folderów"); DumpState(); } return; }
                int cur = c.TestCursor;
                if (cur != idx) { c.TestPress(cur < idx ? "Down" : "Up"); _nextPress = Now + 0.45f; return; }
                R.Press(Keys.Use, $"o19g: Enter na pozycji folderu {want}");
                _arcPhase++; _arcAt = Now; _nextPress = Now + 1.6f;
                return;
            }
            case 11:
                if (c.Cur != Location13Console.Screen.Game) { if (Now - _arcAt > 12f) { R.Abort("o19g: gra zręcznościowa nie otworzyła się w 12 s"); DumpState(); } return; }
                Log("TEST-STEP", "o19g: gra zręcznościowa otwarta; automat gra sam");
                _arcPhase = 12; _arcAt = Now;
                return;
            case 12:
                if (QuadLinerAuto.Wins > 0 || Now - _arcAt > 240f)
                {
                    Log("TEST-STEP", FormattableString.Invariant($"o19g: koniec gry: wygranych {QuadLinerAuto.Wins}, przegranych {QuadLinerAuto.Losses}, po {Now - _arcAt:F0} s"));
                    _arcPhase = 13; _nextPress = Now + 2.5f;
                    return;
                }
                if (Now - _arcLogAt > 20f) { _arcLogAt = Now; Log("TEST-STEP", FormattableString.Invariant($"o19g: fala {QuadLinerAuto.WaveNow} z {QuadLinerAuto.WaveCount}, przegranych {QuadLinerAuto.Losses}, {Now - _arcAt:F0} s")); }
                return;
            case 13:
                c.TestExitGame();
                _arcPhase = 14; _arcAt = Now; _nextPress = Now + 1f;
                return;
            case 14:
                if (c.Cur != Location13Console.Screen.Folders) { if (Now - _arcAt > 10f) { R.Abort("o19g: po wyjściu z gry brak folderów w 10 s"); DumpState(); } return; }
                _arcPresses = c.ModPresses;
                _arcPhase = 15; _nextPress = Now + 3f;
                return;
            case 15:
                Log("TEST-ARC", $"po wyjściu z gry automat stoi: {(!c.AutoOn && c.ModPresses == _arcPresses ? "tak" : "NIE")} (prowadzi {c.AutoOn}, naciśnięć {c.ModPresses - _arcPresses})");
                AutoTwice();
                _arcPhase = 16;
                return;
            case 16:
                if (c.ArcadeStopped) { _arcStops++; Log("TEST-ARC", "automat stanął przy grze drugi raz (błąd)"); _arcPhase = 17; }
                return;
        }
    }

    private static void CheckArcade15(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        C(Has("TEST-ARC po Shift z Home: automat prowadzi nie") && Has("TEST-ARC w przerwie bez naciśnięć automatu: tak") && Has("automat konsoli zatrzymany (Shift z Home)"), "S15A PAUSE: " + Last(" TEST-ARC po Shift z Home") + "; " + Last(" TEST-ARC w przerwie"));
        C(Has("TEST-ARC po drugim Shift z Home: automat prowadzi tak") && Has("automat konsoli rusza (Shift z Home: wznowienie)"), "S15A RESUME: " + Last(" TEST-ARC po drugim Shift z Home"));
        int stops = seg.Count(l => l.Contains(" CONSOLE-AUTO automat stoi w folderach"));
        C(stops == 1 && !Has("automat stanął przy grze drugi raz"), $"S15A STOP: zatrzymań w folderach {stops} (oczekiwane 1); " + Last(" CONSOLE-AUTO automat stoi w folderach"));
        C(Has("CONSOLE-ARCADE zdanie: automat stoi w folderach przy grze zręcznościowej (z napisem folderu, po odczycie pozycji: tak)"), "S15A SAY: " + Last(" CONSOLE-ARCADE zdanie:"));
        C(Has("TEST-ARC zdanie zatrzymania wybrzmiało w całości: tak; naciśnięć automatu od zatrzymania 0"), "S15A WHOLE: " + Last(" TEST-ARC zdanie zatrzymania"));
        C(!Has("TEST-ARC po F1 powtórzeń zdania o grze zręcznościowej 0") && Has("TEST-ARC po F1 powtórzeń"), "S15A F1: " + Last(" TEST-ARC po F1"));
        C(Has("CONSOLE-SCREEN Folders -> Game"), "S15A GAME: " + (Has("CONSOLE-SCREEN Folders -> Game") ? "gra otwarta Enterem gracza" : "BRAK"));
        C(Has("QL-AUTO gra zręcznościowa na ekranie (faza 1)") && Has("automat włączony (QuadLinerAutoPlay)"), "S15A AUTO: " + Last(" QL-AUTO gra zręcznościowa na ekranie"));
        C(Has("QL-AUTO gra ruszyła (automat: pierwsze naciśnięcie)"), "S15A START: " + (Has("QL-AUTO gra ruszyła") ? "automat ruszył grę sam" : "BRAK"));
        int ach = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 21 w"));
        C(ach >= 0, "S15A ACH: " + (ach >= 0 ? Tail(seg[ach], "ACH-EVENT") : "BRAK wpisu nr 21"));
        C(Has("QL-AUTO wygrana: wszystkie fale"), "S15A WIN: " + Last(" QL-AUTO wygrana"));
        int losses = seg.Count(l => l.Contains(" QL-AUTO przegrana w fali"));
        ModLog.Line("TEST-INFO", $"S15A LOSSES: przegranych {losses}{(losses > 0 ? ": " + string.Join(" | ", seg.Where(l => l.Contains(" QL-AUTO przegrana w fali")).Select(l => Tail(l, "przegrana")).Take(5)) : string.Empty)}");
        int g0 = Array.FindIndex(seg, l => l.Contains(" CONSOLE-SCREEN Folders -> Game"));
        int g1 = g0 < 0 ? -1 : Array.FindIndex(seg, g0, l => l.Contains(" CONSOLE-SCREEN Game -> "));
        int quiet = g0 < 0 ? -1 : seg.Skip(g0).Take((g1 < 0 ? seg.Length : g1) - g0).Count(l => l.Contains(" CONSOLE-KEY automat") || l.Contains(" CONSOLE-AUTO "));
        C(g0 >= 0 && quiet == 0, $"S15A CONSOLE-QUIET: przycisków automatu konsoli w czasie gry {quiet}");
        string exit = Location13Strings.Get("c.game_exit_stopped");
        C(Has("TEST-ARC po wyjściu z gry automat stoi: tak") && seg.Any(l => l.Contains(" SAY") && l.Contains(exit)), "S15A EXIT: " + Last(" TEST-ARC po wyjściu z gry") + "; zdanie " + (seg.Any(l => l.Contains(" SAY") && l.Contains(exit)) ? "padło" : "BRAK"));
        int g2 = g1 < 0 ? -1 : Array.FindIndex(seg, g1, l => l.Contains("automat konsoli rusza (Shift z Enterem dwa razy)"));
        C(g2 >= 0, "S15A ON: " + (g2 >= 0 ? "po wyjściu automat ruszył na Shift z Enterem dwa razy" : "BRAK"));
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        int index = SceneKind.SeventeenthLocationIndex;
        var seg = Location7Solver.LocSegment(all, index);
        C(seg.Length > 0, $"S15 ENTRY [{index}]{(fromPrevious ? " z poprzedniej sceny (łańcuch)" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        bool Has(string s) => seg.Any(l => l.Contains(s));
        int Count(string s) => seg.Count(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        bool shortRun = FullPlayAutopilot.Variant("do-konsoli15") || Arcade15;
        if (Arcade15) CheckArcade15(seg, C);
        bool w = FullPlayAutopilot.WeightsAll(seg, all, 15.0, out string wr);
        C(w && Has(" BEAT l13.enter:") && (shortRun || (Has(" BEAT l13.sleep:") && Has(" BEAT l13.wake:"))), $"S15 WEIGHT: {wr}");
        var core = seg.FirstOrDefault(l => l.Contains(" BEAT l13.core:") || l.Contains(" BEAT l13.core_seen:"));
        ModLog.Line("TEST-INFO", $"S15 CORE: {(core != null ? Tail(core, "BEAT") : "brak")}");
        C(Has(" BEAT l13.room:"), "S15 ROOM: " + (Has(" BEAT l13.room:") ? "opis pokoju padł" : "BRAK"));
        C(Has("CONSOLE-BRIDGE łatki konsoli: 5 z 5"), "S15 BRIDGE: " + (Has("CONSOLE-BRIDGE") ? Tail(seg.First(l => l.Contains("CONSOLE-BRIDGE")), "CONSOLE-BRIDGE") : "BRAK łatek konsoli"));
        if (Manual)
        {
            C(Count("logowanie nieudane") == 2, $"S15 FAIL2: nieudanych logowań {Count("logowanie nieudane")} (oczekiwane 2)");
            C(Has("rysunek przy monitorze na liście od teraz") && seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("zamalowane")), $"S15 DRAWING: na liście {(Has("rysunek przy monitorze na liście od teraz") ? Tail(seg.First(l => l.Contains("rysunek przy monitorze na liście od teraz")), "L13-BEAT") : "NIE")}, opis End {(seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("zamalowane")) ? "padł" : "BRAK")}");
            C(Has("CONSOLE-SCREEN Folders -> Game") && Has("CONSOLE-SCREEN Game -> Folders"), "S15 GAME: gra zręcznościowa " + (Has("CONSOLE-SCREEN Folders -> Game") ? "wejście tak" : "wejście BRAK") + ", " + (Has("CONSOLE-SCREEN Game -> Folders") ? "wyjście tak" : "wyjście BRAK"));
        }
        C(Has("logowanie udane"), "S15 LOGIN: " + (Has("logowanie udane") ? "logowanie udane" : "BRAK"));
        C(Has("automat konsoli rusza"), "S15 AUTO: " + (Has("automat konsoli rusza") ? Tail(seg.First(l => l.Contains("automat konsoli rusza")), "CONSOLE-AUTO") : "BRAK automatu"));
        C(Has(" L13-STAGE Console -> Index") || Has(" L13-STAGE Console -> Talk2"), "S15 VERSION: " + (Has("L13-STAGE Console ->") ? "konsola skończona" : "BRAK końca konsoli") + "; pole: " + string.Join(" | ", seg.Where(l => l.Contains(" CONSOLE-FIELD ")).Select(l => Tail(l, "CONSOLE-FIELD")).TakeLast(2)));
        if (!shortRun) C(Has(" BEAT l13.sleep:") && Has(" BEAT l13.wake:"), "S15 SLEEP: " + (Has(" BEAT l13.sleep:") ? "sen" : "BRAK snu") + ", " + (Has(" BEAT l13.wake:") ? "przebudzenie" : "BRAK przebudzenia"));
        C(seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains(Location13Strings.Get("c.input_keys") ?? "@@")), "S15 INPUT-KEYS: " + (seg.Any(l => l.Contains(Location13Strings.Get("c.input_keys") ?? "@@")) ? "zdanie o klawiszach pola znaków padło" : "BRAK"));
        int keyNot = Count("nieodebrany przez grę");
        C(keyNot == 0, $"S15 KEYS: przycisków moda nieodebranych przez grę {keyNot}");
        bool defer = all.Any(l => l.Contains(" LOCATION-DEFER [15] zostaje lokacją")) && all.Any(l => l.Contains(" LOCATION-DEFER [16] przejmuje lokację po [15]"));
        if (!shortRun) C(defer, "S15 DEFER: " + (defer ? "odroczenie lokacji 15→16 i przejęcie przy drzwiach" : "BRAK wierszy LOCATION-DEFER"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
        C(exc == 0, $"S15 EXC: wyjątków i łatek, które nie weszły: {exc}");
    }
}
#endif
