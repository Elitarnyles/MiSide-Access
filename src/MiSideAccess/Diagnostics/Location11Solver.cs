#if FULL
using System.Globalization;
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Config;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location11;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static partial class Location11Solver
{
    private static bool _ghost;

    private static readonly PlanRunner R = new("scena 13");
    private static bool _built;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string WayName => Strings.T("way.name");
    private static Location11Profile Profile => SceneProfiles.Current as Location11Profile;

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        R.Tick();
    }

    public static void DumpState()
    {
        var p = Profile;
        R.DumpState(p == null ? null : $"pokój {Targets.PlayerRoom}; pościg {(p.Chase.Started ? "zaczęty" : "nie")}, {(p.Chase.Finished ? "skończony" : "trwa albo przed")}; automat {GazeGuide.ModeName}, prób {GazeGuide.Attempts}, porażek {GazeGuide.Failures}, dojść {GazeGuide.Reached}");
    }

    private static void Build()
    {
        R.Clear();
        _ghost = GhostVariant;
        if (_ghost) { BuildGhost(); return; }
        if (FullPlayAutopilot.Variant("prog13"))
        {
            R.Add(R.WaitFor("tryb chodzenia", () => GameplayGate.InWalkFamily, 30f));
            R.Add(R.Do("pokój na wejściu", () => Log("TEST-STEP", $"prog13: wejście {SceneKind.Entry}, pokój {Targets.PlayerRoom}")));
            R.Add(R.TargetsReport("próg"));
            R.Add(WayTo("korytarz sceny", () => Targets.PlayerRoom == "korytarz13", 40f));
            R.Add(R.WaitQuiet(8f));
            R.Add(R.TargetsReport("korytarz"));
            R.Add(R.Do("koniec wariantu prog13", () => FullPlayAutopilot.Done("prog13: z progu do korytarza Dalszą drogą")));
            return;
        }
        bool chase = FullPlayAutopilot.Variant("s13a");
        Log("TEST-STEP", $"scena 13: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}, wariant {(chase ? "s13a (pościg: seria prób)" : FullPlayAutopilot.Variant("pauza") ? "linie101,pauza (pościg raz, droga do terminala 1, pauza w trakcie linii; koniec po terminalu 1)" : FullPlayAutopilot.Variant("linie101") ? "linie101 (pościg raz, droga do terminali, łamigłówki z liniami; koniec po drugim terminalu)" : FullPlayAutopilot.Variant("lancuch13") ? "lancuch13 (łańcuch do cichego zapisu)" : "s13b (pościg raz, dalsza część do cichego zapisu)")}");
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily || SceneKind.BeyondCoverage, 90f));
        R.Add(R.WaitWalk(40f));
        R.Add(R.WaitQuiet(12f));
        R.Add(R.TargetsReport("korytarz"));
        R.Add(R.Do("F1 w korytarzu", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(2f));
        R.Add(ChaseSeries(series: chase, deliberateFail: !chase && !FullPlayAutopilot.Variant("lancuch13") && !FullPlayAutopilot.Variant("drzwi") && !FullPlayAutopilot.Variant("linie101") && !CollectVariant && !PrayerVariant && !ShooterVariant));
        R.Add(R.WaitWalk(30f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.TargetsReport("galeria"));
        if (CollectVariant)
        {
            R.Add(R.Do("koniec wariantu kolekcja13", () => FullPlayAutopilot.Done("kolekcja13: pościg z czekaniem w kole, rzecz do kolekcji i drabina")));
            return;
        }
        if (chase)
        {
            R.Add(WayTo("żelazne drzwi", () => Targets.PlayerRoom == "wyjscie6" && Flat(WorldRefs.FeetOrZero, new Vector3(29.6f, 0f, -104.9f)) < 1.2f, 240f));
            R.Add(R.Do("koniec wariantu s13a", () => FullPlayAutopilot.Done("wariant s13a: pościg i droga do żelaznych drzwi")));
            return;
        }
        R.Add(FarWalk());
        if (FullPlayAutopilot.Variant("czarny"))
        {
            _ghost = true;
            AddGhostRoom();
            R.Add(R.WaitWalk(30f));
            R.Add(Chase2Series(FullPlayAutopilot.Variant("poscig5")));
            R.Add(R.WaitFor("następna scena", () => SceneKind.BuildIndex != SceneKind.EleventhLocationIndex, 40f));
            return;
        }
        R.Add(R.Sleep(3f));
        R.Add(R.Do("koniec wariantu", () =>
        {
            var p = Profile;
            if (p != null && p.SilentSaved && !SceneKind.BeyondCoverage) FullPlayAutopilot.Done("scena 13: cichy zapis bez końca zasięgu (od 0.11.0)");
            else FullPlayAutopilot.Fail("scena 13: cichy zapis NIE rozpoznany albo koniec zasięgu w scenie 13");
        }));
    }

    private static PlanRunner.Step FarWalk()
    {
        float at = 0f, turretLogAt = 0f, waitLogAt = 0f, stallAt = 0f, linesDoneAt = -1f;
        var stallPos = Vector3.zero;
        int presses = 0, guardWarnings = 0;
        PlanRunner.Step arcade = null, prayer = null;
        bool arcadeTried = false, turretSeen = false;
        string lastRoom = null, lastKey = null, waitKeySaid = null;
        return new PlanRunner.Step
        {
            Name = "dalsza część do cichego zapisu",
            Timeout = 2100f,
            Init = () => { at = 0f; presses = 0; linesDoneAt = -1f; arcade = null; prayer = null; arcadeTried = false; stallAt = Now; stallPos = WorldRefs.FeetOrZero; LinesTest.Prepare(); },
            Run = () =>
            {
                if (SceneKind.BeyondCoverage) { Log("TEST-STEP", $"dalsza część: koniec zasięgu po {presses} marszach; ostrzeżeń strażnika rozmowy {guardWarnings}"); return PlanRunner.St.Done; }
                var p = Profile;
                if (p == null) return PlanRunner.St.Running;
                if (p.SilentSaved) { Log("TEST-STEP", $"dalsza część: koniec zasięgu po {presses} marszach (cichy zapis bez końca zasięgu); ostrzeżeń strażnika rozmowy {guardWarnings}"); return PlanRunner.St.Done; }
                if (FullPlayAutopilot.Variant("drzwi") && p.DoorProbes >= 3) { FullPlayAutopilot.Done("wariant drzwi: diagnostyka otworu za przedsionkiem"); return PlanRunner.St.Done; }
                string room = Targets.PlayerRoom;
                if (room != lastRoom) { Log("TEST-ROOM", $"{lastRoom ?? "-"} -> {room ?? "-"}"); lastRoom = room; }
                bool bothLines = LinesBothDone(p);
                if (FullPlayAutopilot.Variant("pauza") && LinesFinished.Contains(1))
                {
                    if (linesDoneAt < 0f) { linesDoneAt = Now; Log("TEST-STEP", "wariant pauza: terminal 1 rozwiązany według gry"); }
                    if (Now - linesDoneAt > 2f) { FullPlayAutopilot.Done("wariant linie101,pauza: pauza w trakcie linii na terminalu 1"); return PlanRunner.St.Done; }
                    return PlanRunner.St.Running;
                }
                if (bothLines && FullPlayAutopilot.Variant("linie101"))
                {
                    if (linesDoneAt < 0f) { linesDoneAt = Now; Log("TEST-STEP", "wariant linie101: oba terminale rozwiązane według gry"); }
                    if (Now - linesDoneAt > 2f) { FullPlayAutopilot.Done("wariant linie101: łamigłówki z liniami na obu terminalach"); return PlanRunner.St.Done; }
                    return PlanRunner.St.Running;
                }
                if (PrayerVariant)
                {
                    if (prayer != null)
                    {
                        var pr = prayer.Run();
                        if (pr == PlanRunner.St.Done) { FullPlayAutopilot.Done("o19e: miejsce z klawiaturą na balkonie"); return PlanRunner.St.Done; }
                        if (pr == PlanRunner.St.Failed) { FullPlayAutopilot.Fail("o19e: miejsce z klawiaturą na balkonie NIE przeszło"); return PlanRunner.St.Failed; }
                        stallAt = Now;
                        return PlanRunner.St.Running;
                    }
                    if (!p.Lines.Active && GameplayGate.Mode == GameplayMode.Walk && !Locomotion.Active && Keys.SyntheticPending == 0 && Targets.All.Any(x => x.Key == "l11:prayer_zone"))
                    {
                        Log("TEST-PRAYER", $"cel strefy na liście (pokój {room ?? "-"}); test miejsca z klawiaturą");
                        prayer = PrayerTest();
                        prayer.Init();
                        return PlanRunner.St.Running;
                    }
                    if (p.Lines.Active) { LinesQuick(p.Lines); stallAt = Now; return PlanRunner.St.Running; }
                }
                if (p.Lines.Active && ShooterVariant) { LinesQuick(p.Lines); stallAt = Now; return PlanRunner.St.Running; }
                if (p.Lines.Active)
                {
                    if (FullPlayAutopilot.Variant("pauza")) LinesPauseTest.Tick(p.Lines); else LinesTest.Tick(p.Lines);
                    stallAt = Now;
                    return PlanRunner.St.Running;
                }
                if (Location11Turret.Deaths >= 3) { Log("TEST-TURRET", $"trzy porażki przy armacie (strzałów {Location11Turret.Shots}, w głowę {Location11Turret.Hits}); koniec kroku"); return PlanRunner.St.Failed; }
                if (p.Turret.Active)
                {
                    if (!turretSeen) { turretSeen = true; Log("TEST-TURRET", "armata: automat celowania prowadzi"); }
                    if (Now - turretLogAt > 15f) { turretLogAt = Now; Log("TEST-TURRET", $"jazda trwa; strzałów {Location11Turret.Shots}, w głowę {Location11Turret.Hits}, porażek {Location11Turret.Deaths}"); }
                    return PlanRunner.St.Running;
                }
                if (arcade != null)
                {
                    var r = arcade.Run();
                    if (r != PlanRunner.St.Running)
                    {
                        Log("TEST-STEP", $"automat do gier: krok {(r == PlanRunner.St.Done ? "ukończony" : "nieudany")}"); arcade = null; at = Now;
                        if (ShooterVariant)
                        {
                            if (r == PlanRunner.St.Done) FullPlayAutopilot.Done(Location11Shooter.Won ? VT + ": strzelanka w automacie do gier, wygrana i wyjście" : VT + ": strzelanka w automacie do gier BEZ wygranej w budżecie testu, wyjście");
                            else FullPlayAutopilot.Fail(VT + ": strzelanka w automacie do gier NIE przeszła");
                            return r;
                        }
                    }
                    return PlanRunner.St.Running;
                }
                if (!arcadeTried && room == "peron" && GameplayGate.Mode == GameplayMode.Walk && !Locomotion.Active && R.Has(Location11Strings.Get("oi.arcade")))
                {
                    arcadeTried = true;
                    arcade = ShooterVariant ? ShooterStep() : R.ArcadeStep(Location11Strings.Get("oi.arcade"), () => Location11Strings.Get(Location11Shooter.WillPlay ? "arc.shooter_enter" : "arc.shooter_enter_manual"));
                    arcade.Init();
                    Log("TEST-STEP", ShooterVariant ? VT + ": automat do gier, strzelanka z automatem moda" : "automat do gier: wejście i wyjście (minimum)");
                    return PlanRunner.St.Running;
                }
                var feetNow = WorldRefs.FeetOrZero;
                if (Flat(feetNow, stallPos) > 1f || GameplayGate.Mode != GameplayMode.Walk) { stallPos = feetNow; stallAt = Now; }
                else if (Now - stallAt > 60f) { Log("TEST-STEP", $"dalsza część: bez postępu 60 s w trybie chodzenia (pokój {room ?? "-"}): przerywam"); return PlanRunner.St.Failed; }
                if (Locomotion.Active || Keys.SyntheticPending > 0 || GameplayGate.Mode != GameplayMode.Walk || Now - at < 1.5f) return PlanRunner.St.Running;
                var said = Speech.LastEmitted("walk-nav");
                if (said.HasValue && said.Value.Text == Location11Strings.Get("g.talk_guard") && Now - at < 6f && guardWarnings == 0) { guardWarnings++; Log("TEST-GUARD", "strażnik rozmowy ostrzegł; drugi raz Shift z Home"); }
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => x.Name == WayName);
                if (t == null)
                {
                    stallAt = Now;
                    if (Now - waitLogAt > 15f) { waitLogAt = Now; Log("TEST-STEP", $"dalsza część: czekam (pokój {room ?? "-"}, brak celu „Dalsza droga”)"); }
                    return PlanRunner.St.Running;
                }
                if (WalkNav.Selected != t) { WalkNav.Select(t); return PlanRunner.St.Running; }
                if (Location11Profile.IsWaitKey(t.GameWay?.Key))
                {
                    stallAt = Now;
                    if (t.GameWay.Key != waitKeySaid)
                    {
                        waitKeySaid = t.GameWay.Key;
                        R.Press(Keys.ItemRead, $"marsz: dalsza droga, czekanie ({room}, {t.GameWay.Key})", KeyCode.LeftShift);
                        at = Now;
                    }
                    else if (Now - waitLogAt > 15f) { waitLogAt = Now; Log("TEST-STEP", $"dalsza część: czekam na grę ({room}, {t.GameWay.Key})"); }
                    return PlanRunner.St.Running;
                }
                if (t.GameWay?.Key == "l11:way:picture" && lastKey == t.GameWay.Key && Now - at < 10f) return PlanRunner.St.Running;
                lastKey = t.GameWay?.Key;
                bool door = t.GameWay?.Door != null || t.GameWay?.Use != null;
                if (door) R.Press(Keys.Use, $"przejście: dalsza droga ({room}, {t.GameWay?.Key})", KeyCode.LeftShift);
                else R.Press(Keys.ItemRead, $"marsz: dalsza droga ({room}, {t.GameWay?.Key})", KeyCode.LeftShift);
                presses++;
                at = Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static readonly HashSet<int> LinesFinished = new();
    private static float _linesCheckAt = -10f;

    private static bool LinesBothDone(Location11Profile p)
    {
        if (Now - _linesCheckAt < 0.5f) return LinesFinished.Contains(1) && LinesFinished.Contains(2);
        _linesCheckAt = Now;
        for (int t = 1; t <= 2; t++)
        {
            if (LinesFinished.Contains(t)) continue;
            try { var m = p.LinesOf(t); if (m != null && m.finish) LinesFinished.Add(t); } catch { }
        }
        return LinesFinished.Contains(1) && LinesFinished.Contains(2);
    }

    private static class LinesTest
    {
        private static int _term = -1, _level = -1, _phase, _sub, _arrow, _presses, _target = -1, _returns0, _undos0;
        private static float _at, _deadline, _levelAt;
        private static List<int> _before = new();
        private static (int C, int R) _expect;
        private static bool _neverChecked;

        private static bool Always => FullPlayAutopilot.Variant("zawsze") || (FullPlayAutopilot.Variant("zawsze2") && _term == 2);

        private static void Res(bool ok, string what) => Log("TEST-LINES-RESULT", (ok ? "ok   " : "FAIL ") + $"terminal {_term}, poziom {_level + 1}: {what}");

        private static string Said() => Speech.LastEmitted("walk-nav")?.Text ?? string.Empty;

        private static string SaidResult() => Speech.LastEmitted("ln-result")?.Text ?? string.Empty;

        private static readonly (KeyCode Key, bool Shift, string Name)[] Arrows =
        {
            (KeyCode.RightArrow, false, "strzałka w prawo"), (KeyCode.DownArrow, false, "strzałka w dół"), (KeyCode.LeftArrow, false, "strzałka w lewo"),
            (KeyCode.UpArrow, false, "strzałka w górę"), (KeyCode.RightArrow, true, "Shift ze strzałką w prawo"),
        };

        public static void Prepare()
        {
            if (!Always) return;
            Settings.LinesAutoSolve.Value = "nigdy";
            Log("TEST-LINES", "wariant zawsze: LinesAutoSolve = „nigdy” w pamięci do pierwszego sprawdzenia");
        }

        private static (int C, int R) ExpectArrow(LinesBoard b, LinesGrid g, (int C, int R) c, KeyCode k, bool shift)
        {
            int dc = k == KeyCode.RightArrow ? 1 : k == KeyCode.LeftArrow ? -1 : 0;
            int dr = k == KeyCode.DownArrow ? 1 : k == KeyCode.UpArrow ? -1 : 0;
            if (!shift)
            {
                int nc = c.C + dc, nr = c.R + dr;
                return nc < 0 || nr < 0 || nc >= g.N || nr >= g.N ? c : (nc, nr);
            }
            for (int s = 1; s < g.N; s++)
            {
                int nc = c.C + dc * s, nr = c.R + dr * s;
                if (nc < 0 || nr < 0 || nc >= g.N || nr >= g.N) break;
                if (b.P.Any(p => g.CellOf(p) == (nc, nr))) return (nc, nr);
            }
            return c;
        }

        public static void Tick(Location11Lines L)
        {
            var m = L.Main;
            if (m == null) return;
            int term = L.Terminal, lvl = L.LevelIndex;
            var b = L.CurrentBoard;
            var g = L.Grid;
            if (b == null || g == null || lvl < 0) return;
            if (term != _term || lvl != _level)
            {
                bool newTerm = term != _term;
                _term = term; _level = lvl; _phase = 0; _sub = 0; _arrow = 0; _at = Now + 1.5f; _levelAt = Now;
                if (newTerm && term == 2 && FullPlayAutopilot.Variant("zawsze2") && !_neverChecked)
                {
                    Settings.LinesAutoSolve.Value = "nigdy";
                    Log("TEST-LINES", "wariant zawsze2: terminal 2, LinesAutoSolve = „nigdy” w pamięci do pierwszego sprawdzenia");
                }
                Log("TEST-LINES", $"terminal {term}, poziom {lvl + 1}: punktów {b.Count}, przegród {b.Blocks.Length}, siatka {g.N} na {g.N}");
            }
            if (L.LevelDone)
            {
                if (_phase != 99)
                {
                    _phase = 99;
                    Res(true, FormattableString.Invariant($"poziom ukończony według gry po {Now - _levelAt:F1} s od {(Always ? "pokazania poziomu" : "potwierdzenia automatu")}"));
                }
                return;
            }
            if (Now < _at || Keys.SyntheticPending > 0) return;
            if (Always) { TickAlways(L); return; }
            TickOnDemand(L, m, b, g);
        }

        private static void TickAlways(Location11Lines L)
        {
            if (!_neverChecked)
            {
                if (_sub == 0) { Keys.Inject(Keys.Use, null, KeyCode.LeftShift); Log("TEST-LINES", "„nigdy”: Shift z Enterem"); _sub = 1; _at = Now + 0.5f; return; }
                if (_sub == 1) { Keys.Inject(Keys.Use, null, KeyCode.LeftShift); Log("TEST-LINES", "„nigdy”: drugi Shift z Enterem"); _sub = 2; _at = Now + 0.8f; return; }
                string said = Said();
                bool refused = said.Contains("wyłączony");
                Res(refused && !L.DriverBusy && !LinesInputBridge.Held, $"ustawienie „nigdy”: automat odmówił ({said}), kierowca {(L.DriverBusy ? "RUSZYŁ" : "stoi")}, przycisk {(LinesInputBridge.Held ? "WCIŚNIĘTY" : "puszczony")}");
                _neverChecked = true;
                Settings.LinesAutoSolve.Value = "zawsze";
                Log("TEST-LINES", "wariant zawsze: LinesAutoSolve = „zawsze” w pamięci; dalej bez klawiszy");
                _levelAt = Now;
                _sub = 0;
                return;
            }
            if (Now - _levelAt > 20f && _phase != 98) { _phase = 98; Res(false, "automat „zawsze” nie ukończył poziomu w 20 s"); }
        }

        private static void Next(int phase, float delay = 0.3f) { _phase = phase; _sub = 0; _presses = 0; _at = Now + delay; }

        private static void TickOnDemand(Location11Lines L, Il2Cpp.Location11_GameLinesMain m, LinesBoard b, LinesGrid g)
        {
            var path = L.GamePath(m);
            bool on = Location11Lines.LineOn(m);
            switch (_phase)
            {
                case 0:
                {
                    if (_arrow >= Arrows.Length) { Next(10); return; }
                    var a = Arrows[_arrow];
                    if (_sub == 0)
                    {
                        _expect = ExpectArrow(b, g, L.GridCursor, a.Key, a.Shift);
                        if (a.Shift) Keys.Inject(a.Key, null, KeyCode.LeftShift); else Keys.Inject(a.Key);
                        _sub = 1; _at = Now + 0.4f;
                        return;
                    }
                    var cur = L.GridCursor;
                    string said = Said();
                    Res(cur == _expect && said.Length > 0, $"{a.Name}: kursor siatki {cur.C + 1},{cur.R + 1} (oczekiwane {_expect.C + 1},{_expect.R + 1}); zdanie: {said}");
                    _arrow++; _sub = 0; _at = Now + 0.2f;
                    return;
                }
                case 10:
                {
                    if (_sub == 0)
                    {
                        int sel = L.Selected;
                        _target = sel < 0 ? 0 : (sel + 1) % b.Count;
                        Keys.Inject(Keys.ItemNext);
                        _sub = 1; _at = Now + 0.4f;
                        return;
                    }
                    string said = Said();
                    bool ok = L.Selected == _target && said.StartsWith($"Punkt {_target + 1}") && said.Contains("Prosto bez przegrody");
                    Res(ok, $"Page Down: punkt {L.Selected + 1} (oczekiwany {_target + 1}); zdanie: {said}");
                    Next(20);
                    return;
                }
                case 20:
                {
                    if (_sub == 0) { Keys.Inject(Keys.Use); _sub = 1; _deadline = Now + 4f; _at = Now + 0.3f; return; }
                    if (L.DriverBusy && Now < _deadline) return;
                    bool ok = on && path.Count == 1 && path[0] == 0;
                    Res(ok, $"Enter: linia według gry {(on ? "trwa" : "NIE trwa")}, punkty {LinesText.Nums(path)}; zdanie: {SaidResult()}");
                    Next(b.Count >= 3 ? 30 : 70);
                    return;
                }
                case 30:
                case 40:
                {
                    if (_sub == 0)
                    {
                        var next = b.Continuations(path);
                        if (next.Count == 0 || !on) { Res(false, $"ruch {(_phase == 30 ? 1 : 2)}: brak punktu na liście albo linia nie trwa"); Next(70); return; }
                        _target = next[0];
                        _before = new List<int>(path);
                        _sub = 1;
                        return;
                    }
                    if (_sub == 1)
                    {
                        if (L.Selected != _target)
                        {
                            if (++_presses > b.Count + 1) { Res(false, $"Page Down nie doszedł do punktu {_target + 1}"); Next(70); return; }
                            Keys.Inject(Keys.ItemNext); _at = Now + 0.3f; return;
                        }
                        Keys.Inject(Keys.Use);
                        _sub = 2; _deadline = Now + 4f; _at = Now + 0.3f;
                        return;
                    }
                    if (L.DriverBusy && Now < _deadline) return;
                    bool ok = on && path.Count == _before.Count + 1 && path.Take(_before.Count).SequenceEqual(_before) && path[path.Count - 1] == _target;
                    Res(ok, $"Enter do punktu {_target + 1} z listy: linia według gry {LinesText.Nums(path)}; zdanie: {SaidResult()}");
                    Next(_phase == 30 && b.Count >= 4 && ok ? 40 : 50);
                    return;
                }
                case 50:
                {
                    if (_sub == 0)
                    {
                        if (!on || path.Count < 2) { Next(60); return; }
                        _before = new List<int>(path);
                        _undos0 = L.Undos;
                        Keys.Inject(KeyCode.Backspace);
                        _sub = 1; _deadline = Now + 6f; _at = Now + 0.3f;
                        return;
                    }
                    if ((L.DriverBusy || L.Undos == _undos0) && Now < _deadline) return;
                    var want = _before.Take(_before.Count - 1).ToList();
                    bool ok = on && path.SequenceEqual(want) && L.Undos == _undos0 + 1;
                    Res(ok, $"Backspace: linia przed {LinesText.Nums(_before)}, po według gry {LinesText.Nums(path)} (oczekiwane {LinesText.Nums(want)}); zdanie: {SaidResult()}");
                    Next(60);
                    return;
                }
                case 60:
                {
                    if (_sub == 0)
                    {
                        if (!on) { Next(70); return; }
                        _target = -1;
                        foreach (var want in new[] { LinesBoard.Move.Block, LinesBoard.Move.Self })
                            for (int j = 0; j < b.Count && _target < 0; j++)
                                if (b.Check(path, j, out int over) == want && over != 0) _target = j;
                        if (_target < 0) { Log("TEST-LINES", $"terminal {_term}, poziom {_level + 1}: z końca linii nie ma ruchu w przeszkodę; bez tej próby"); Next(70); return; }
                        _before = new List<int>(path);
                        _returns0 = L.Returns;
                        _sub = 1;
                        return;
                    }
                    if (_sub == 1)
                    {
                        if (L.Selected != _target)
                        {
                            if (++_presses > b.Count + 1) { Res(false, $"Page Down nie doszedł do punktu {_target + 1}"); Next(70); return; }
                            Keys.Inject(Keys.ItemNext); _at = Now + 0.3f; return;
                        }
                        Keys.Inject(Keys.Use);
                        _sub = 2; _deadline = Now + 5f; _at = Now + 0.4f;
                        return;
                    }
                    if ((L.DriverBusy || L.Returns == _returns0) && Now < _deadline) return;
                    bool ok = on && L.Returns == _returns0 + 1 && path.SequenceEqual(_before) && !L.DriverBusy;
                    Res(ok, $"Enter w przeszkodę (punkt {_target + 1}): gra zatrzymała {(L.Returns > _returns0 ? "tak" : "NIE")}, linia według gry {LinesText.Nums(path)} (przed {LinesText.Nums(_before)}); zdanie: {SaidResult()}");
                    Next(70);
                    return;
                }
                case 70:
                {
                    if (_sub == 0) { Keys.Inject(Keys.Use, null, KeyCode.LeftShift); _sub = 1; _at = Now + 0.5f; return; }
                    if (_sub == 1)
                    {
                        string ask = Said();
                        Res(ask.Contains("jeszcze raz") && !L.DriverBusy, $"Shift z Enterem: pytanie o automat ({ask})");
                        Keys.Inject(Keys.Use, null, KeyCode.LeftShift);
                        _sub = 2; _deadline = Now + 20f; _levelAt = Now; _at = Now + 0.3f;
                        return;
                    }
                    if (Now < _deadline) return;
                    Res(false, "automat na żądanie nie ukończył poziomu w 20 s");
                    _phase = 98;
                    return;
                }
            }
        }
    }

    private static class LinesPauseTest
    {
        private sealed class Step
        {
            public string Name;
            public Action Start;
            public Func<bool> Done;
            public float Timeout = 8f;
            public Action Check;
        }

        private static readonly List<Step> Steps = new();
        private static Location11Lines _L;
        private static int _term = -1, _level = -1, _i, _undos0, _target = -1, _sub, _tries;
        private static bool _started, _byMethod;
        private static float _stepAt, _at, _tryAt;
        private static List<int> _before = new();
        private static bool _onBeforePause, _preOn, _preBusy;
        private static List<int> _pre = new();

        private static void Res(bool ok, string what) => Log("TEST-LINES-RESULT", (ok ? "ok   " : "FAIL ") + $"terminal {_term}, poziom {_level + 1}: {what}");
        private static string SaidResult() => Speech.LastEmitted("ln-result")?.Text ?? string.Empty;
        private static string SaidLevel() => _L?.LastLevelText ?? string.Empty;
        private static bool InPause() => Screens.ScreenTracker.IsPause(Screens.ScreenTracker.CurrentId);
        private static Il2Cpp.Location11_GameLinesMain M => _L?.Main;
        private static bool On => M != null && Location11Lines.LineOn(M);
        private static List<int> Path => M != null ? _L.GamePath(M) : new List<int>();
        private static bool Back => !InPause() && ReferenceEquals(MinigameHost.Current, _L);

        public static void Tick(Location11Lines L)
        {
            _L = L;
            var m = L.Main;
            if (m == null) return;
            int term = L.Terminal, lvl = L.LevelIndex;
            if (L.CurrentBoard == null || L.Grid == null || lvl < 0) return;
            if (term != _term || lvl != _level)
            {
                _term = term; _level = lvl; _i = 0; _started = false; _at = Now + 1.5f;
                Build();
                Log("TEST-LINES", $"wariant pauza: terminal {term}, poziom {lvl + 1}: kroków {Steps.Count}");
            }
            if (_i >= Steps.Count || Now < _at || Keys.SyntheticPending > 0) return;
            var s = Steps[_i];
            if (!_started)
            {
                _started = true; _stepAt = Now; _sub = 0; _tries = 0; _tryAt = -10f;
                Log("TEST-LINES", $"krok: {s.Name}");
                s.Start?.Invoke();
                _at = Now + 0.3f;
                return;
            }
            bool done = false;
            try { done = s.Done(); } catch (Exception ex) { Log("TEST-LINES", $"{s.Name}: wyjątek {ex.GetType().Name}"); }
            if (!done && Now - _stepAt < s.Timeout) return;
            if (!done) Res(false, $"{s.Name}: przekroczony czas {s.Timeout:F0} s");
            else s.Check?.Invoke();
            _i++; _started = false; _at = Now + 0.3f;
        }

        private static Step Key(string name, KeyCode k, bool shift, Func<bool> done, Action check, float timeout = 8f) => new()
        {
            Name = name,
            Start = () => { if (shift) Keys.Inject(k, null, KeyCode.LeftShift); else Keys.Inject(k); },
            Done = done,
            Check = check,
            Timeout = timeout,
        };

        private static bool Idle() => !_L.DriverBusy && Now - _stepAt > 0.5f;

        private static Step StartLine() => Key("Enter: początek linii", Keys.Use, false, Idle,
            () => Res(On && Path.Count == 1 && Path[0] == 0, $"Enter: linia według gry {(On ? "trwa" : "NIE trwa")}, punkty {LinesText.Nums(Path)}"));

        private static Step MoveFromList() => new()
        {
            Name = "ruch na punkt z listy „Dalej prosto do”",
            Timeout = 12f,
            Start = () =>
            {
                _before = Path;
                var next = _L.CurrentBoard.Continuations(_before);
                _target = next.Count > 0 ? next[0] : -1;
            },
            Done = () =>
            {
                if (_target < 0) return true;
                if (_sub == 0)
                {
                    if (_L.Selected != _target) { if (Now - _tryAt > 0.3f) { _tryAt = Now; Keys.Inject(Keys.ItemNext); } return false; }
                    Keys.Inject(Keys.Use); _sub = 1; _tryAt = Now; return false;
                }
                return !_L.DriverBusy && Now - _tryAt > 0.5f;
            },
            Check = () =>
            {
                var p = Path;
                bool ok = _target >= 0 && On && p.Count == _before.Count + 1 && p.Take(_before.Count).SequenceEqual(_before) && p[p.Count - 1] == _target;
                Res(ok, $"Enter na punkt {_target + 1} z listy: linia według gry {LinesText.Nums(p)} (przed {LinesText.Nums(_before)})");
            },
        };

        private static Step Pause() => new()
        {
            Name = "pauza (Escape gry)",
            Timeout = 15f,
            Start = () => { _preOn = On; _pre = Path; _preBusy = _L.DriverBusy; },
            Done = () =>
            {
                if (InPause()) { if (_sub == 0) { _sub = 1; _tryAt = Now; _onBeforePause = On; _before = Path; } return Now - _tryAt > 1.5f; }
                if (Now - _tryAt < 2.5f) return false;
                _tryAt = Now;
                if (++_tries <= 3) { TestInput.Active = true; TestInput.Tap("Cancel", ModLog.LineNo, 0); Log("TEST-LINES", $"pauza: Escape gry, próba {_tries}"); }
                else if (!_byMethod) { _byMethod = true; try { GameRefs.GameController?.FastMenuOpen(); Log("TEST-LINES", "pauza: GameController.FastMenuOpen() (zapas testu)"); } catch (Exception ex) { Log("TEST-LINES", "pauza: FastMenuOpen: " + ex.GetType().Name); } }
                return false;
            },
            Check = () =>
            {
                bool stopped = !ReferenceEquals(MinigameHost.Current, _L);
                bool lineSame = On == _onBeforePause && (!_onBeforePause || Path.SequenceEqual(_before))
                    && (_preBusy || (_preOn == _onBeforePause && (!_preOn || _pre.SequenceEqual(_before))));
                bool kept = !_onBeforePause || (LinesInputBridge.Held && LinesInputBridge.Driving && LinesInputBridge.InputOk);
                Res(stopped && lineSame && kept, $"w pauzie ({Screens.ScreenTracker.CurrentId}): minigra moda {(stopped ? "przerwana" : "TRWA")}, linia według gry {(On ? "trwa: " + LinesText.Nums(Path) : "nie trwa")} (w chwili pauzy {(_onBeforePause ? LinesText.Nums(_before) : "nie trwała")}, przed klawiszem {(_preOn ? LinesText.Nums(_pre) : "nie trwała")}{(_preBusy ? ", kierowca w ruchu" : string.Empty)}), przycisk moda {(LinesInputBridge.Held ? "wciśnięty" : "puszczony")}, kursor {(LinesInputBridge.Driving ? "moda" : "myszy")}, łatki {(LinesInputBridge.InputOk ? "są" : "zdjęte")}");
            },
        };

        private static Step Resume() => new()
        {
            Name = "powrót z pauzy",
            Timeout = 15f,
            Start = () => { TestInput.Active = true; TestInput.Tap("Cancel", ModLog.LineNo, 0); _tryAt = Now; _tries = 1; Log("TEST-LINES", "powrót: Escape gry, próba 1"); },
            Done = () =>
            {
                if (Back) { if (_sub == 0) { _sub = 1; _tryAt = Now; TestInput.Active = false; } return Now - _tryAt > 1.2f; }
                if (!InPause() || Now - _tryAt < 2.5f) return false;
                _tryAt = Now;
                if (++_tries <= 2) { TestInput.Tap("Cancel", ModLog.LineNo, 0); Log("TEST-LINES", $"powrót: Escape gry, próba {_tries}"); }
                else { try { GameRefs.GameController?.FastMenuClose(); Log("TEST-LINES", "powrót: GameController.FastMenuClose() (zapas testu)"); } catch (Exception ex) { Log("TEST-LINES", "powrót: FastMenuClose: " + ex.GetType().Name); } }
                return false;
            },
            Check = () =>
            {
                var p = Path;
                bool on = On;
                bool same = on == _onBeforePause && (!on || p.SequenceEqual(_before));
                bool lateDown = !_onBeforePause && on && p.Count == 1;
                if (lateDown) Log("TEST-LINES", "po powrocie: linia zaczęta wciśnięciem sprzed pauzy (gra odebrała je po powrocie)");
                same |= lateDown;
                bool adopted = !on || (LinesInputBridge.Held && LinesInputBridge.Driving);
                bool reset = on || (!LinesInputBridge.Held && !LinesInputBridge.Driving);
                string said = SaidLevel();
                bool sentence = !on || said.Contains("Twoja linia trwa");
                Res(same && adopted && reset && sentence, $"po powrocie: linia według gry {(on ? "trwa: " + LinesText.Nums(p) : "nie trwa")} (przed pauzą {(_onBeforePause ? LinesText.Nums(_before) : "nie trwała")}), przycisk moda {(LinesInputBridge.Held ? "wciśnięty" : "puszczony")}, kursor {(LinesInputBridge.Driving ? "moda" : "myszy")}; zdanie: {said}");
            },
        };

        private static Step Undo(string name, bool drop) => new()
        {
            Name = name,
            Timeout = 8f,
            Start = () =>
            {
                _before = Path;
                _undos0 = _L.Undos;
                if (drop) LinesInputBridge.TestDrop();
                Keys.Inject(KeyCode.Backspace);
            },
            Done = () => !_L.DriverBusy && _L.Undos > _undos0 && Now - _stepAt > 0.5f,
            Check = () =>
            {
                var p = Path;
                var want = _before.Take(Math.Max(1, _before.Count - 1)).ToList();
                bool ok = On && p.SequenceEqual(want) && _L.Undos == _undos0 + 1;
                Res(ok, $"{name}: linia przed {LinesText.Nums(_before)}, po według gry {LinesText.Nums(p)} (oczekiwane {LinesText.Nums(want)}); zdanie: {SaidResult()}");
            },
        };

        private static Step ClearLine() => Key("Shift z Backspace: kasowanie linii", KeyCode.Backspace, true,
            () => !_L.DriverBusy && !On && Now - _stepAt > 0.5f,
            () => Res(!On && !LinesInputBridge.Held, $"Shift z Backspace: linia według gry {(On ? "TRWA" : "nie trwa")}, przycisk moda {(LinesInputBridge.Held ? "WCIŚNIĘTY" : "puszczony")}; zdanie: {SaidResult()}"));

        private static Step Auto(string name, bool drop, bool waitDone = true) => new()
        {
            Name = name,
            Timeout = waitDone ? 25f : 5f,
            Start = () => Keys.Inject(Keys.Use, null, KeyCode.LeftShift),
            Done = () =>
            {
                if (_sub == 0)
                {
                    if (Now - _stepAt < 0.6f) return false;
                    if (drop) LinesInputBridge.TestDrop();
                    Keys.Inject(Keys.Use, null, KeyCode.LeftShift);
                    _sub = 1; _tryAt = Now;
                    return false;
                }
                return waitDone ? _L.LevelDone : Now - _tryAt > 0.25f;
            },
            Check = () => { if (waitDone) Res(_L.LevelDone, $"{name}: poziom ukończony według gry"); else Log("TEST-LINES", $"{name}: automat rysuje; linia według gry {(On ? LinesText.Nums(Path) : "nie trwa")}"); },
        };

        private static void Build()
        {
            Steps.Clear();
            switch (_level)
            {
                case 0:
                    Steps.Add(StartLine());
                    Steps.Add(Pause());
                    Steps.Add(Resume());
                    Steps.Add(ClearLine());
                    Steps.Add(Auto("automat po pauzie i kasowaniu", false));
                    break;
                case 1:
                    Steps.Add(StartLine());
                    Steps.Add(MoveFromList());
                    Steps.Add(Pause());
                    Steps.Add(Resume());
                    Steps.Add(Undo("Backspace po pauzie", false));
                    Steps.Add(MoveFromList());
                    Steps.Add(Undo("Backspace przy zgubionym przycisku moda (stan z pierwszego wydania 0.10.1)", true));
                    Steps.Add(Auto("automat przy zgubionym przycisku moda", true));
                    break;
                default:
                    Steps.Add(Auto("automat, przed pauzą w trakcie rysowania", false, waitDone: false));
                    Steps.Add(Pause());
                    Steps.Add(Resume());
                    Steps.Add(Auto("automat po pauzie w trakcie rysowania", false));
                    break;
            }
        }
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static PlanRunner.Step WayTo(string what, Func<bool> done, float timeout)
    {
        float at = 0f;
        int presses = 0;
        return new PlanRunner.Step
        {
            Name = "dalsza droga do: " + what,
            Timeout = timeout,
            Init = () => { at = 0f; presses = 0; },
            Run = () =>
            {
                if (done()) { Log("TEST-STEP", $"dalsza droga: {what} osiągnięte po {presses} marszach"); return PlanRunner.St.Done; }
                if (Locomotion.Active || Keys.SyntheticPending > 0 || GameplayGate.Mode != GameplayMode.Walk || Now - at < 1.5f) return PlanRunner.St.Running;
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => x.Name == WayName);
                if (t == null) { if (Now - at > 20f && at > 0f) { Log("TEST-STEP", $"dalsza droga: brak celu w pokoju {Targets.PlayerRoom}"); at = Now; } return PlanRunner.St.Running; }
                if (WalkNav.Selected != t) { WalkNav.Select(t); return PlanRunner.St.Running; }
                bool door = t.GameWay?.Door != null || t.GameWay?.Use != null;
                if (door) R.Press(Keys.Use, $"przejście: dalsza droga ({Targets.PlayerRoom})", KeyCode.LeftShift);
                else R.Press(Keys.ItemRead, $"marsz: dalsza droga ({Targets.PlayerRoom})", KeyCode.LeftShift);
                presses++;
                at = Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static bool CollectVariant => FullPlayAutopilot.Variant("kolekcja13");

    private static bool PrayerVariant => FullPlayAutopilot.Variant("o19e");

    private static int _lqLevel = -1, _lqPhase;
    private static float _lqAt;

    private static void LinesQuick(Location11Lines L)
    {
        int key = L.Terminal * 100 + L.LevelIndex;
        if (key != _lqLevel) { _lqLevel = key; _lqPhase = 0; _lqAt = Now + 1.5f; Log("TEST-PRAYER", $"łamigłówka: terminal {L.Terminal}, poziom {L.LevelIndex + 1}; automat na żądanie"); }
        if (L.LevelDone || L.DriverBusy || Now < _lqAt || Keys.SyntheticPending > 0) return;
        if (_lqPhase == 0) { Keys.Inject(Keys.Use, null, KeyCode.LeftShift); _lqPhase = 1; _lqAt = Now + 0.6f; return; }
        if (_lqPhase == 1) { Keys.Inject(Keys.Use, null, KeyCode.LeftShift); _lqPhase = 2; _lqAt = Now + 5f; return; }
        _lqPhase = 0;
    }

    private static void PrayerRes(bool ok, string what) => Log("TEST-PRAYER-RESULT", (ok ? "ok   " : "FAIL ") + what);

    private static PlanRunner.Step PrayerTest()
    {
        int phase = 0, typed = 0, tries = 0, blocks0 = 0, passes0 = 0, ignored0 = 0, seriesN = 0;
        bool rightSent = false;
        float at = 0f, phaseAt = 0f, frameAt = 0f, firstAt = -1f, lastPressAt = 0f;
        void Next(int ph, float delay) { phase = ph; at = Now + delay; phaseAt = Now; }
        return new PlanRunner.Step
        {
            Name = "o19e: miejsce z klawiaturą",
            Timeout = 180f,
            Init = () => { phase = 0; typed = 0; tries = 0; at = Now; phaseAt = Now; },
            Run = () =>
            {
                var p = Profile;
                if (p == null) return PlanRunner.St.Running;
                var room = p.PrayerRoomComp();
                bool lit = p.BkActive("Room 7 (Fog)/Prayer Room");
                if (Now < at || Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                switch (phase)
                {
                    case 0:
                    {
                        if (lit) { PrayerRes(true, "wejście w strefę: pokój z klawiaturą zapalony"); Next(1, 2f); return PlanRunner.St.Running; }
                        if (Locomotion.Active) return PlanRunner.St.Running;
                        if (Now - phaseAt > 60f || tries >= 3) { PrayerRes(false, "nie doszedł w strefę"); return PlanRunner.St.Failed; }
                        Targets.RefreshNow();
                        var z = Targets.All.FirstOrDefault(x => x.Key == "l11:prayer_zone");
                        if (z == null) return PlanRunner.St.Running;
                        if (WalkNav.Selected != z) { WalkNav.Select(z); return PlanRunner.St.Running; }
                        tries++;
                        if (tries == 2) R.Press(Keys.Use, $"przejście: cel strefy (próba {tries})", KeyCode.LeftShift);
                        else R.Press(Keys.ItemRead, $"marsz: cel strefy (próba {tries})", KeyCode.LeftShift);
                        at = Now + 2f;
                        return PlanRunner.St.Running;
                    }
                    case 1:
                    {
                        Targets.RefreshNow();
                        var kb = Targets.All.FirstOrDefault(x => x.Kind == TargetKind.Interactive && x.Name == Location11Strings.Get("oi.prayer"));
                        PrayerRes(kb != null, "klawiatura na liście po zapaleniu");
                        PrayerRes(SceneBeats.HasFired("l11.prayer_room"), "zdanie o zapaleniu klawiatury");
                        if (kb == null) return PlanRunner.St.Failed;
                        WalkNav.Select(kb);
                        tries = 0;
                        Next(2, 0.5f);
                        return PlanRunner.St.Running;
                    }
                    case 2:
                    {
                        bool input = false;
                        try { input = room != null && room.inputCan; } catch { }
                        if (input) { PrayerRes(true, $"siedzi przy klawiaturze po {tries} naciśnięciach"); Next(3, 1.5f); return PlanRunner.St.Running; }
                        if (Locomotion.Active || GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                        if (tries >= 4) { PrayerRes(false, "nie usiadł przy klawiaturze"); return PlanRunner.St.Failed; }
                        Targets.RefreshNow();
                        var kb = Targets.All.FirstOrDefault(x => x.Kind == TargetKind.Interactive && x.Name == Location11Strings.Get("oi.prayer"));
                        if (kb == null) { if (Now - phaseAt > 20f) { PrayerRes(false, "klawiatura zniknęła z listy"); return PlanRunner.St.Failed; } return PlanRunner.St.Running; }
                        if (WalkNav.Selected != kb) { WalkNav.Select(kb); return PlanRunner.St.Running; }
                        tries++;
                        float d = kb.FlatDistance(WorldRefs.FeetOrZero);
                        if (tries == 1 && d > 1.3f) R.Press(Keys.ItemRead, FormattableString.Invariant($"marsz do klawiatury ({d:F1} m)"), KeyCode.LeftShift);
                        else if (tries <= 2) R.Press(Keys.Use, FormattableString.Invariant($"Enter na klawiaturze ({d:F1} m)"));
                        else R.Press(Keys.RemoteUse, "G na klawiaturze");
                        at = Now + 3f;
                        return PlanRunner.St.Running;
                    }
                    case 3:
                    {
                        PrayerRes(Speech.LastEmitted("l11-prayer")?.Text == Location11Strings.Get("b.prayer_sit"), "zdanie przy siadaniu do pisania");
                        Next(4, 0.2f);
                        return PlanRunner.St.Running;
                    }
                    case 4:
                    {
                        bool input = false, frame = false;
                        try { input = room != null && room.inputCan; frame = room != null && room.canChangeDiscord; } catch { }
                        if (!input)
                        {
                            PrayerRes(typed == 33, $"wpis zatwierdzony po {typed} naciśnięciach");
                            Next(5, 0.5f);
                            return PlanRunner.St.Running;
                        }
                        if (typed >= 40) { PrayerRes(false, "40 naciśnięć bez zatwierdzenia"); return PlanRunner.St.Failed; }
                        try { room.InputKeyDown(); typed++; } catch (Exception ex) { PrayerRes(false, $"InputKeyDown: {ex.GetType().Name}"); return PlanRunner.St.Failed; }
                        at = Now + 0.12f;
                        return PlanRunner.St.Running;
                    }
                    case 5:
                    {
                        bool frame = false;
                        try { frame = room != null && room.canChangeDiscord; } catch { }
                        if (!frame) { if (Now - phaseAt > 15f) { PrayerRes(false, "ramka nie dała wyboru w 15 s"); return PlanRunner.St.Failed; } return PlanRunner.St.Running; }
                        PrayerRes(true, FormattableString.Invariant($"ramka daje wybór po {Now - phaseAt:F1} s"));
                        frameAt = Now;
                        float x = 0f;
                        try { x = room.changeCase.anchoredPosition.x; } catch { }
                        Log("TEST-PRAYER", FormattableString.Invariant($"wybór na starcie ramki: x = {x:F0}"));
                        blocks0 = Location11Profile.PrayerBlocks; passes0 = Location11Profile.PrayerPasses; ignored0 = Location11Profile.PrayerIgnored;
                        seriesN = 0; firstAt = -1f;
                        if (!PrayerGuardCore.WouldOpen(x)) { rightSent = true; Location11Profile.PrayerTestButton = "Right"; Log("TEST-PRAYER", "strzałka w prawo mostem przycisków (gra zmienia wybór)"); Next(6, 1.5f); }
                        else Next(6, 0f);
                        return PlanRunner.St.Running;
                    }
                    case 6:
                    {
                        if (seriesN == 0)
                        {
                            float x = 0f;
                            try { x = room.changeCase.anchoredPosition.x; } catch { }
                            PrayerRes(PrayerGuardCore.WouldOpen(x), FormattableString.Invariant($"wybór „otwórz” przed serią E (x = {x:F0})"));
                            if (!PrayerGuardCore.WouldOpen(x)) return PlanRunner.St.Failed;
                            if (rightSent) PrayerRes(Speech.LastEmitted("l11-prayer")?.Text == Location11Strings.Get("pr.sel_open"), "zdanie po zmianie wyboru na „otwórz”");
                            Log("TEST-PRAYER", FormattableString.Invariant($"seria E mostem przycisków co 0,1 s od {Now - frameAt:F1} s po otwarciu ramki"));
                        }
                        if (firstAt < 0f && Location11Profile.PrayerBlocks > blocks0) firstAt = Now;
                        if (seriesN > 0 && Now - frameAt >= 4f)
                        {
                            Log("TEST-PRAYER", FormattableString.Invariant($"seria skończona: {seriesN} naciśnięć E w {lastPressAt - frameAt:F1} s od otwarcia ramki"));
                            Next(7, 0.3f);
                            return PlanRunner.St.Running;
                        }
                        if (Location11Profile.PrayerTestButton == null) { Location11Profile.PrayerTestButton = "Interactive"; seriesN++; lastPressAt = Now; }
                        at = Now + 0.1f;
                        return PlanRunner.St.Running;
                    }
                    case 7:
                    {
                        if (firstAt < 0f && Location11Profile.PrayerBlocks > blocks0) firstAt = Now;
                        bool frame = false;
                        try { frame = room.canChangeDiscord; } catch { }
                        int blocks = Location11Profile.PrayerBlocks - blocks0, passes = Location11Profile.PrayerPasses - passes0, ignored = Location11Profile.PrayerIgnored - ignored0;
                        PrayerRes(passes == 0, $"seria {seriesN} naciśnięć E nie przeszła ani razu (przejść {passes})");
                        PrayerRes(blocks == 1, $"seria dała jedno ostrzeżenie (zatrzymań ze zdaniem {blocks})");
                        PrayerRes(blocks + ignored == seriesN, $"każde E serii zatrzymane: ze zdaniem {blocks}, bez słowa {ignored}, z {seriesN}");
                        PrayerRes(frame, "ramka dalej otwarta po serii");
                        PrayerRes(Speech.LastEmitted("l11-prayer")?.Text == Location11Strings.Get("pr.guard"), "zdanie ochrony padło");
                        PrayerRes(SceneBeats.HasFired("l11.prayer_frame"), "zdanie przy ramce padło (zdanie wagi)");
                        PrayerRes(Location11Profile.PrayerPatchOk, "łatka ochrony na Update pokoju");
                        PrayerRes(Location11Profile.OpenUrlBlocked == 0, "Application.OpenURL nie zawołane w serii");
                        if (firstAt < 0f || passes != 0 || !frame) return PlanRunner.St.Failed;
                        float speak = 0f;
                        try { speak = (float)Speech.EstimateSeconds(Location11Strings.Get("pr.guard")); } catch { }
                        float target = Math.Max(firstAt + speak + 0.6f, lastPressAt + 0.7f);
                        Log("TEST-PRAYER", FormattableString.Invariant($"pierwsze zatrzymanie około {firstAt - frameAt:F1} s po otwarciu ramki; zdanie ostrzeżenia około {speak:F1} s; jedno E za {target - Now:F1} s (okno do {firstAt + speak + PrayerGuardCore.Window - Now:F1} s)"));
                        Next(8, Math.Max(0f, target - Now));
                        return PlanRunner.St.Running;
                    }
                    case 8:
                    {
                        Location11Profile.PrayerTestButton = "Interactive";
                        Log("TEST-PRAYER", "jedno E mostem przycisków po zdaniu ostrzeżenia, z przerwą");
                        Next(9, 0.8f);
                        return PlanRunner.St.Running;
                    }
                    case 9:
                    {
                        PrayerRes(Location11Profile.PrayerPasses == passes0 + 1, "E po zdaniu ostrzeżenia z przerwą przeszłoby (w teście zatrzymane)");
                        PrayerRes(Location11Profile.OpenUrlBlocked == 0, "Application.OpenURL ani razu nie zawołane");
                        Log("TEST-PRAYER", $"koniec: wpis {typed}, seria {seriesN}, zatrzymań ze zdaniem {Location11Profile.PrayerBlocks}, bez słowa {Location11Profile.PrayerIgnored}, przejść {Location11Profile.PrayerPasses}, OpenURL {Location11Profile.OpenUrlBlocked}");
                        return PlanRunner.St.Done;
                    }
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static void CheckCollect13(string[] seg, Action<bool, string> C, Func<string, string, string> Tail)
    {
        int hold = Array.FindIndex(seg, l => l.Contains(" GAZE-FLASH koniec drogi: rzecz do kolekcji w kole"));
        int taken = Array.FindIndex(seg, l => l.Contains(" COL-TAKE wzięte"));
        int go = Array.FindIndex(seg, l => l.Contains(" GAZE-FLASH rzecz do kolekcji wzięta"));
        int ladder = Array.FindIndex(seg, l => l.Contains(" GAZE ") && l.Contains("rzecz na końcu użyta"));
        C(hold >= 0, "S13C HOLD: " + (hold >= 0 ? Tail(seg[hold], "GAZE-FLASH") : "automat NIE czekał przy rzeczy do kolekcji"));
        int killsInHold = hold < 0 ? -1 : seg.Skip(hold).Take(Math.Max(0, (go >= 0 ? go : seg.Length) - hold)).Count(l => l.Contains(" GAZE ") && l.Contains("PORAŻKA"));
        var said = hold < 0 ? null : seg.Skip(hold).FirstOrDefault(l => l.Contains(" GAZE mówi: ") && l.Contains("pendrive do kolekcji"));
        C(said != null, "S13C SAY: " + (said != null ? "zdanie o czekaniu w kole" : "BRAK zdania"));
        var wait = seg.FirstOrDefault(l => l.Contains(" TEST-COL ") && l.Contains("czekania: porażek"));
        C(killsInHold == 0 && wait != null, $"S13C SAFE: porażek w czasie czekania {killsInHold}; {(wait != null ? Tail(wait, "po ") : "brak pomiaru")}");
        var autoSel = hold < 0 ? null : seg.Skip(hold).FirstOrDefault(l => l.Contains(" COL-TAKE czekanie automatu: zaznaczona"));
        var leftSel = seg.FirstOrDefault(l => l.Contains(" TEST-COL zaznaczenie przed Enterem") && l.Contains("(rzecz do kolekcji)"));
        C(autoSel != null && leftSel != null, "S13C SELECT: " + (autoSel != null ? Tail(autoSel, "czekanie") : "automat NIE zaznaczył rzeczy") + (leftSel != null ? "; zaznaczenie zostało do Enteru" : "; zaznaczenie przed Enterem inne"));
        var otherSel = seg.FirstOrDefault(l => l.Contains(" TEST-COL test zaznacza inny cel"));
        var enterHeld = seg.FirstOrDefault(l => l.Contains(" WALK-KEY ") && l.Contains("rzecz do kolekcji przy czekaniu automatu"));
        C(otherSel != null && enterHeld != null && taken > hold && hold >= 0, "S13C ANYSEL: " + (otherSel != null ? Tail(otherSel, "test") : "test NIE zaznaczył innego celu") + (enterHeld != null ? "; Enter skierowany do rzeczy" : "; brak wiersza o skierowaniu Enteru"));
        C(taken > hold && hold >= 0, "S13C TAKEN: " + (taken >= 0 ? Tail(seg[taken], "wzięte") : "BRAK zapisu rzeczy do kolekcji"));
        C(go > hold && ladder > go, $"S13C LADDER: po zapisie automat {(go > hold ? "ruszył" : "NIE ruszył")}, drabina {(ladder > go && go >= 0 ? "użyta po rzeczy" : "NIE użyta po rzeczy")}");
    }

    private static PlanRunner.Step ChaseSeries(bool series, bool deliberateFail = false)
    {
        int stage = 0, successes = 0, streak = 0, failures0 = 0, reached0 = 0, attempts0 = 0, keyIdx = 0, sit = 0, plan = 0, colFails = 0;
        float at = 0f, chaseAt = 0f, resetAt = -1f, holdUntil = -1f, attemptAt = 0f, colHoldAt = -1f;
        bool colG = false;
        bool stopDone = false, resumeDone = false, failPlanned = false, failSent = false, finalAttempt = false, f4Done = false, caps = false;
        int wakes0 = 0;
        var randomKeys = new (KeyCode Key, KeyCode[] Held, string Name)[]
        {
            (KeyCode.PageDown, Array.Empty<KeyCode>(), "Page Down"), (KeyCode.Return, Array.Empty<KeyCode>(), "Enter"), (KeyCode.Z, Array.Empty<KeyCode>(), "Z"),
            (KeyCode.Comma, Array.Empty<KeyCode>(), "przecinek"), (KeyCode.F1, Array.Empty<KeyCode>(), "F1"), (KeyCode.G, Array.Empty<KeyCode>(), "G"),
        };
        var variants = new (float Delay, bool Step)[] { (0f, false), (1.0f, true), (2.5f, false), (1.0f, false), (2.5f, true), (0f, true), (1.0f, false), (2.5f, false) };
        return new PlanRunner.Step
        {
            Name = series ? "pościg: seria prób (automat spojrzeń)" : "pościg (automat spojrzeń)",
            Timeout = series ? 1200f : 400f,
            Init = () =>
            {
                stage = 0; at = Now; successes = 0; plan = 0;
                failPlanned = deliberateFail;
                GazeGuide.TestHoldFinish = series ? () => !finalAttempt : null;
                Log("TEST-GAZE", series ? "seria prób: drabina nieużywana do ostatniej próby (TestHoldFinish)" : "pościg jak u Lesa: bez TestHoldFinish");
            },
            Run = () =>
            {
                var p = Profile;
                if (p == null) return SceneKind.BeyondCoverage ? PlanRunner.St.Failed : PlanRunner.St.Running;
                int attempt = GazeGuide.Attempts;
                if (stage == 0)
                {
                    if (p.Chase.Started || attempt > 0) { stage = 1; chaseAt = Now; attemptAt = Now; Log("TEST-GAZE", "pościg się zaczął"); return PlanRunner.St.Running; }
                    if (Locomotion.Active || Keys.SyntheticPending > 0 || GameplayGate.Mode != GameplayMode.Walk || Now - at < 2f) return PlanRunner.St.Running;
                    Targets.RefreshNow();
                    var t = Targets.All.FirstOrDefault(x => x.Name == WayName);
                    if (t == null) { if (Now - at > 30f) { Log("TEST-GAZE", "brak celu „Dalsza droga” przed pościgiem"); return PlanRunner.St.Failed; } return PlanRunner.St.Running; }
                    if (WalkNav.Selected != t) { WalkNav.Select(t); return PlanRunner.St.Running; }
                    R.Press(Keys.ItemRead, "marsz: dalsza droga (strefa pościgu)", KeyCode.LeftShift);
                    at = Now;
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    float t = Now - chaseAt;
                    if (series && !stopDone && t > 4f && GazeGuide.Active) { stopDone = true; Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift); Log("TEST-GAZE", "część sucha: Shift z Home (stop)"); }
                    if (series && stopDone && !resumeDone && t > 5.2f) { resumeDone = true; Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift); Log("TEST-GAZE", "część sucha: Shift z Home (wznowienie)"); }
                    if (series && resumeDone && t > 7f && t < 12f && keyIdx < randomKeys.Length && GazeGuide.Active && Now - at > 0.8f)
                    {
                        at = Now;
                        var k = randomKeys[keyIdx++];
                        Keys.Inject(k.Key, null, k.Held);
                        Log("TEST-GAZE", $"przypadkowy klawisz w czasie pościgu: {k.Name}");
                    }
                    if (GazeGuide.Failures > failures0)
                    {
                        failures0 = GazeGuide.Failures;
                        Log("TEST-GAZE-RESULT", $"część sucha: PORAŻKA według gry (próba {attempt})");
                    }
                    if (WorldRefs.FeetOrZero.y < -1.0f)
                    {
                        Log("TEST-GAZE-RESULT", FormattableString.Invariant($"część sucha: zejście do wody po {Now - chaseAt:F1} s; porażek {GazeGuide.Failures}; druga figura {(p.Chase.SecondDryWoke ? "OBUDZONA" : "śpi")}"));
                        stage = 2; attemptAt = Now; wakes0 = GazeGuide.Wakes;
                        return PlanRunner.St.Running;
                    }
                    if (t > 150f) { Log("TEST-GAZE", "część sucha trwa ponad 150 s"); return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                if (stage == 2)
                {
                    float t = Now - attemptAt;
                    bool woke = GazeGuide.Wakes > wakes0;
                    if (CollectVariant && GazeGuide.FlashHolding)
                    {
                        if (colHoldAt < 0f) { colHoldAt = Now; colFails = GazeGuide.Failures; Log("TEST-COL", FormattableString.Invariant($"automat czeka w kole przy rzeczy do kolekcji; gracz {WorldRefs.FeetOrZero.x:F2};{WorldRefs.FeetOrZero.z:F2}")); }
                        if (!colG && Now - colHoldAt > 15f && Keys.SyntheticPending == 0)
                        {
                            Targets.RefreshNow();
                            var ft = Targets.All.FirstOrDefault(x => Collectibles.IsCollectible(x));
                            if (ft != null)
                            {
                                colG = true;
                                var selNow = WalkNav.Selected;
                                Log("TEST-COL", $"zaznaczenie przed Enterem (zostawione przez automat): {(selNow == null ? "-" : selNow.Name)}{(selNow != null && Collectibles.IsCollectible(selNow) ? " (rzecz do kolekcji)" : string.Empty)}");
                                var other = Targets.All.FirstOrDefault(x => !Collectibles.IsCollectible(x) && x.Name != null && x.Name.Contains("Drabina"))
                                            ?? Targets.All.FirstOrDefault(x => !Collectibles.IsCollectible(x));
                                if (other != null) { WalkNav.Select(other); Log("TEST-COL", $"test zaznacza inny cel: {other.Name}"); }
                                Log("TEST-COL", FormattableString.Invariant($"po {Now - colHoldAt:F1} s czekania: porażek w czasie czekania {GazeGuide.Failures - colFails}, najmniejszy odstęp od figury poza kadrem {GazeGuide.AttemptMinClear:F2} m; Enter przy zaznaczonym {(WalkNav.Selected == null ? "-" : WalkNav.Selected.Name)} ({ft.FlatDistance(WorldRefs.FeetOrZero):F2} m od rzeczy do kolekcji)"));
                                R.Press(Keys.Use, "Enter przy innym zaznaczeniu: rzecz do kolekcji przy drabinie");
                            }
                            else if (Now - colHoldAt > 25f) { colG = true; Log("TEST-COL", "rzeczy do kolekcji nie ma na liście w czasie czekania"); }
                        }
                    }
                    if (holdUntil > 0f && Now > holdUntil) { TestInput.Axis("Vertical", 0f, 0, 0); TestInput.Active = false; holdUntil = -1f; Log("TEST-GAZE", FormattableString.Invariant($"krok naprzód puszczony; gracz {WorldRefs.FeetOrZero.x:F2};{WorldRefs.FeetOrZero.z:F2}")); }
                    if (!f4Done && woke && attempt >= 3 && t > 6f && GazeGuide.Active) { f4Done = true; Keys.Inject(Keys.Info4); Log("TEST-GAZE", "F4 w czasie pościgu w hali"); }
                    if (sit == 0 && woke && attempt >= 4 && t > 5f && GazeGuide.Active) { TestInput.Active = true; TestInput.Hold("Sit", true, 0, 0); sit = 1; Log("TEST-GAZE", "lewy Ctrl gry (oś Sit) wciśnięty na 0,4 s w hali"); }
                    else if (sit == 1 && t > 5.4f) { TestInput.Hold("Sit", false, 0, 0); TestInput.Active = false; sit = 2; var pm = WorldRefs.PlayerMove; Log("TEST-GAZE", $"lewy Ctrl gry puszczony; kucanie teraz {(pm != null && pm.needSit)}"); }
                    if (!caps && woke && attempt >= 4 && t > 7f && GazeGuide.Active) { caps = true; Keys.Inject(KeyCode.CapsLock); Log("TEST-GAZE", "Caps Lock w czasie pościgu (uciszenie mowy)"); }
                    if (failPlanned && !failSent && woke && attempt != attempts0 && GazeGuide.Active && t > 1.5f)
                    {
                        failSent = true;
                        attempts0 = attempt;
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                        Log("TEST-GAZE", $"próba {attempt}: Shift z Home po przebudzeniu figur (celowa porażka; automat ma ruszyć sam po powrocie)");
                    }
                    if (GazeGuide.Reached > reached0)
                    {
                        reached0 = GazeGuide.Reached;
                        successes++;
                        streak++;
                        Log("TEST-GAZE-RESULT", FormattableString.Invariant($"próba {attempt}: DOJŚCIE bez porażki według gry po {GazeGuide.LastReachedAt:F2} s; najmniejszy odstęp od figury poza kadrem {GazeGuide.AttemptMinClear:F2} m, największy obrót {GazeGuide.AttemptMaxTurn:F0}°/s"));
                        if (finalAttempt || !series) { stage = 9; at = Now; return PlanRunner.St.Running; }
                        if (streak >= 5) failPlanned = true;
                        resetAt = Now + 0.8f;
                        stage = 3;
                        return PlanRunner.St.Running;
                    }
                    if (GazeGuide.Failures > failures0)
                    {
                        failures0 = GazeGuide.Failures;
                        bool planned = failSent && attempt == attempts0;
                        Log("TEST-GAZE-RESULT", $"próba {attempt}: PORAŻKA według gry{(planned ? " — celowa" : string.Empty)}");
                        if (planned) finalAttempt = true;
                        else streak = 0;
                        attemptAt = Now; wakes0 = GazeGuide.Wakes;
                        return PlanRunner.St.Running;
                    }
                    if (t > 150f) { Log("TEST-GAZE", $"próba {attempt} trwa ponad 150 s"); return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                if (stage == 3)
                {
                    if (Now < resetAt) return PlanRunner.St.Running;
                    var v = variants[plan % variants.Length];
                    plan++;
                    float delay = v.Step ? Math.Max(v.Delay, 1.0f) : v.Delay;
                    GazeGuide.TestStartDelay = delay;
                    if (!ResetToCheckpoint()) return PlanRunner.St.Failed;
                    Log("TEST-RESET", FormattableString.Invariant($"pościg: powrót do punktu kontrolnego metodą gry po próbie {attempt}; następna z opóźnieniem startu {delay:F1} s{(v.Step ? ", krok naprzód w korytarzu" : string.Empty)}{(failPlanned ? " (celowa porażka)" : string.Empty)}"));
                    if (v.Step) { holdUntil = Now + 0.9f; resetAt = Now + 0.35f; stage = 4; }
                    else { stage = 2; attemptAt = Now; wakes0 = GazeGuide.Wakes; }
                    return PlanRunner.St.Running;
                }
                if (stage == 4)
                {
                    if (Now < resetAt) return PlanRunner.St.Running;
                    TestInput.Active = true;
                    TestInput.Axis("Vertical", 1f, 0, 0);
                    holdUntil = Now + 0.5f;
                    Log("TEST-GAZE", "krok naprzód w korytarzu w czasie opóźnienia startu");
                    stage = 2; attemptAt = Now; wakes0 = GazeGuide.Wakes;
                    return PlanRunner.St.Running;
                }
                if (p.Chase.Finished || Now - at > 20f)
                {
                    Log("TEST-GAZE", FormattableString.Invariant($"pościg skończony: prób {GazeGuide.Attempts}, porażek {GazeGuide.Failures}, dojść {GazeGuide.Reached}, przebudzeń {GazeGuide.Wakes}; zgodność kadru gry z modelem {GazeGuide.VisAgree}/{GazeGuide.VisTotal}; koniec według gry {(p.Chase.Finished ? "tak" : "NIE")}"));
                    GazeGuide.TestHoldFinish = null;
                    return p.Chase.Finished ? PlanRunner.St.Done : PlanRunner.St.Failed;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static bool ResetToCheckpoint()
    {
        try
        {
            foreach (var c in Resources.FindObjectsOfTypeAll<GazeCheckpoint>())
            {
                if (c == null || c.gameObject.scene.buildIndex < 0 || !SceneKind.InLocation(c.gameObject)) continue;
                c.PlayerDeath();
                return true;
            }
            Log("TEST-RESET", "brak komponentu punktów kontrolnych w scenie");
        }
        catch (Exception ex) { Log("TEST-RESET", $"wyjątek {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        return false;
    }

    private static void CheckFar(string[] all, string[] seg, Action<bool, string> C, Func<string, string, string> Tail)
    {
        bool t1 = seg.Any(l => l.Contains(" L11 ") && l.Contains("terminala 1 rozwiązana"));
        bool t2 = seg.Any(l => l.Contains(" L11 ") && l.Contains("terminala 2 rozwiązana"));
        int levels = seg.Count(l => l.Contains(" LINES ") && l.Contains("ukończony według gry"));
        int stepFails = seg.Count(l => l.Contains(" TEST-LINES-RESULT FAIL"));
        C(t1 && t2, $"S13 LINES: terminal 1 {(t1 ? "rozwiązany" : "NIE")}, terminal 2 {(t2 ? "rozwiązany" : "NIE")}; poziomów ukończonych według gry {levels}; niespełnionych kroków testu łamigłówki {stepFails}");
        var bridge = seg.Where(l => l.Contains(" LINES-BRIDGE ")).Select(l => Tail(l, "LINES-BRIDGE")).Distinct().Take(4).ToList();
        ModLog.Line("TEST-INFO", "S13 LINES-BRIDGE: " + (bridge.Count > 0 ? string.Join(" | ", bridge) : "brak wierszy"));
        int noWay = seg.Count(l => l.Contains(" WAY ") && l.Contains("brak drogi"));
        int stuck = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("Utknąłeś"));
        bool farDone = seg.Any(l => l.Contains(" TEST-STEP ") && l.Contains("dalsza część: koniec zasięgu"));

        C(farDone && stuck == 0, $"S13 WAY: dalsza część do końca zasięgu {(farDone ? "tak" : "NIE")}; „Utknąłeś” {stuck}, szukań bez drogi {noWay}");
        var guard = seg.Where(l => l.Contains(" L11 ") && l.Contains("strażnik rozmowy")).Select(l => Tail(l, "strażnik")).ToList();
        bool roofTalk = seg.Any(l => l.Contains(" DLG3D ") && l.Contains(" motyw 0 "));
        bool warned = guard.Any(g => g.Contains("tylko ostrzega"));
        C(!roofTalk || warned, $"S13 TALK-GUARD: rozmowa na dachu {(roofTalk ? "była" : "nie była")}; {(guard.Count > 0 ? string.Join(" | ", guard) : "strażnik nie odezwał się ani razu")}");
        var turretEnd = seg.FirstOrDefault(l => l.Contains(" TURRET ") && l.Contains("koniec jazdy"));
        int tDeaths = seg.Count(l => l.Contains(" TURRET ") && l.Contains("PORAŻKA"));
        var axis = seg.FirstOrDefault(l => l.Contains(" TURRET ") && l.Contains("linia strzału"));
        C(turretEnd != null && tDeaths == 0, $"S13 TURRET: {(turretEnd != null ? Tail(turretEnd, "koniec jazdy") : "brak końca jazdy")}; porażek {tDeaths}; {(axis != null ? Tail(axis, "linia strzału") : "brak wiersza linii strzału")}");
        var arc = seg.LastOrDefault(l => l.Contains(" ARCADE-RESULT "));
        bool s23 = all.Any(l => l.Contains(" SCENE [23]") && l.Contains("zasięg bez zmian"));
        bool cov23 = false;
        int a0 = Array.FindIndex(all, l => l.Contains(" SCENE [23]"));
        if (a0 >= 0) { int a1 = Array.FindIndex(all, a0, l => l.Contains(" ARCADE-RESULT ")); if (a1 < 0) a1 = all.Length; for (int i = a0; i < a1; i++) if (all[i].Contains(" COVERAGE ")) cov23 = true; }
        C(arc != null && arc.Contains("ok") && s23 && !cov23, $"S13 ARCADE: {(arc != null ? Tail(arc, "ARCADE-RESULT") : "brak wyniku")}; SCENE [23] {(s23 ? "bez zmiany zasięgu" : "BRAK wiersza")}; koniec zasięgu w czasie minigry {(cov23 ? "TAK (źle)" : "nie")}");
        bool shift = seg.Any(l => l.Contains(" L11 ") && l.Contains("przeniesienie po obrazie"));
        bool bell = seg.Any(l => l.Contains(" SND ") && l.Contains("g=rt.uwaga") && l.Contains("l11.shift"));
        bool shiftSay = seg.Any(l => l.Contains(" BEAT l11.shift:"));
        C(shift && bell && shiftSay, $"S13 SHIFT: przeniesienie {(shift ? "tak" : "NIE")}, dzwonek {(bell ? "tak" : "NIE")}, zdanie {(shiftSay ? "tak" : "NIE")}");
        var ghost = seg.FirstOrDefault(l => l.Contains(" L11 ") && l.Contains("cichy zapis:"));
        int saveSay = Array.FindIndex(all, l => l.Contains(" SAY-TEST ") && l.Contains("Gra zapisała postęp") && ghost != null && string.CompareOrdinal(l.Substring(0, 12), ghost.Substring(0, 12)) >= 0);
        int cov13 = seg.Count(l => l.Contains(" COVERAGE ") && l.Contains("scena [13]"));
        C(ghost != null && saveSay >= 0 && cov13 == 0, $"S13 GHOST-NOCUT: {(ghost != null ? Tail(ghost, "cichy zapis") : "brak")}; zdanie o zapisie (wiersz {saveSay}); końców zasięgu w scenie 13: {cov13}");
        bool prayer = seg.Any(l => l.Contains(" L11 ") && l.Contains("STREFA rzeczy nieobowiązkowej"));
        C(!prayer, $"S13 OPTIONAL: strefa rzeczy nieobowiązkowej na balkonie {(prayer ? "ODWIEDZONA (źle)" : "nietknięta")}");
        static string Body(string s) => s.Replace("[scene]", string.Empty).Replace("(powtórka)", string.Empty).Replace("+", string.Empty).Trim();
        var sceneSays = seg.Where(l => l.Contains(" SAY-TEST [scene]")).Select(l => Body(Tail(l, "[scene]"))).GroupBy(x => x).Where(g => g.Count() > 2).Select(g => $"{g.Count()}× {g.Key}").ToList();
        C(sceneSays.Count == 0, $"S13 WEIGHT: zdań opisu powtórzonych więcej niż dwa razy {sceneSays.Count}{(sceneSays.Count > 0 ? ": " + string.Join(" | ", sceneSays.Take(3)) : string.Empty)}");
    }

    private static void CheckLines101(string[] seg, Action<bool, string> C, Func<string, string, string> Tail)
    {
        bool always = FullPlayAutopilot.Variant("zawsze");
        bool mixed = FullPlayAutopilot.Variant("zawsze2");
        bool t1 = seg.Any(l => l.Contains(" L11 ") && l.Contains("terminala 1 rozwiązana"));
        bool t2 = seg.Any(l => l.Contains(" L11 ") && l.Contains("terminala 2 rozwiązana"));
        C(t1 && t2, $"S13 LINES: terminal 1 {(t1 ? "rozwiązany" : "NIE")}, terminal 2 {(t2 ? "rozwiązany" : "NIE")} (według gry)");
        int byGame = seg.Count(l => l.Contains(" LINES ") && l.Contains("ukończony według gry ("));
        int byAuto = seg.Count(l => l.Contains(" LINES ") && l.Contains("ukończony według gry (automat)"));
        int said = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("Automat rozwiązał poziom"));
        C(byGame == 6 && byAuto == 6 && said == 6, $"S13 LINES AUTO: poziomów ukończonych według gry {byGame} z 6, w tym automatem {byAuto}; zdań „Automat rozwiązał” {said} ({(always ? "ustawienie zawsze" : mixed ? "terminal 1 na żądanie, terminal 2 ustawienie zawsze" : "na żądanie, Shift z Enterem dwa razy")})");
        var res = seg.Where(l => l.Contains(" TEST-LINES-RESULT ")).ToList();
        var fails = res.Where(l => l.Contains("TEST-LINES-RESULT FAIL")).Select(l => Tail(l, "terminal")).ToList();
        C(fails.Count == 0 && res.Count > 0, $"S13 LINES STEPS: sprawdzeń kroków {res.Count}, niespełnionych {fails.Count}{(fails.Count > 0 ? ": " + string.Join(" | ", fails.Take(4)) : string.Empty)}");
        if (always || mixed)
        {
            bool never = res.Any(l => l.Contains("ustawienie „nigdy”") && l.Contains("TEST-LINES-RESULT ok"));
            int keys = 0;
            bool inside = false;
            foreach (var l in seg)
            {
                if (l.Contains(" LINES ") && l.Contains("łamigłówka na ekranie")) inside = !mixed || l.Contains("terminal 2");
                else if (l.Contains(" LINES ") && l.Contains("łamigłówka zamknięta")) inside = false;
                else if (inside && l.Contains(" KEY-TEST ")) keys++;
            }
            C(never && keys == 2, $"S13 LINES ALWAYS: „nigdy” odmówiło {(never ? "tak" : "NIE")}; klawiszy testu przy terminal{(mixed ? "u 2" : "ach")} {keys} (tylko dwa Shift z Enterem przy „nigdy”)");
        }
        if (mixed)
        {
            int arrows = res.Count(l => l.Contains("strzałk") && l.Contains("TEST-LINES-RESULT ok") && l.Contains("terminal 1,"));
            int pg = res.Count(l => l.Contains("Page Down: punkt") && l.Contains("TEST-LINES-RESULT ok") && l.Contains("terminal 1,"));
            int start = res.Count(l => l.Contains("Enter: linia według gry trwa") && l.Contains("TEST-LINES-RESULT ok") && l.Contains("terminal 1,"));
            int enters = res.Count(l => l.Contains("z listy: linia według gry") && l.Contains("TEST-LINES-RESULT ok") && l.Contains("terminal 1,"));
            int undo = res.Count(l => l.Contains("Backspace: linia przed") && l.Contains("TEST-LINES-RESULT ok") && l.Contains("terminal 1,"));
            int block = res.Count(l => l.Contains("Enter w przeszkodę") && l.Contains("TEST-LINES-RESULT ok") && l.Contains("terminal 1,"));
            int ask = res.Count(l => l.Contains("pytanie o automat") && l.Contains("TEST-LINES-RESULT ok") && l.Contains("terminal 1,"));
            C(arrows >= 15 && pg == 3 && start == 3 && enters >= 4 && undo >= 2 && block >= 1 && ask == 3,
                $"S13 LINES MAP (terminal 1): strzałek {arrows} z 15, Page Down {pg} z 3, początków linii {start} z 3, ruchów z listy {enters} (co najmniej 4), cofnięć {undo} (co najmniej 2), ruchów w przeszkodę z powrotem {block} (co najmniej 1), pytań automatu {ask} z 3");
        }
        else if (!always)
        {
            int arrows = res.Count(l => l.Contains("strzałk") && l.Contains("TEST-LINES-RESULT ok"));
            int pg = res.Count(l => l.Contains("Page Down: punkt") && l.Contains("TEST-LINES-RESULT ok"));
            int start = res.Count(l => l.Contains("Enter: linia według gry trwa") && l.Contains("TEST-LINES-RESULT ok"));
            int enters = res.Count(l => l.Contains("z listy: linia według gry") && l.Contains("TEST-LINES-RESULT ok"));
            int undo = res.Count(l => l.Contains("Backspace: linia przed") && l.Contains("TEST-LINES-RESULT ok"));
            int block = res.Count(l => l.Contains("Enter w przeszkodę") && l.Contains("TEST-LINES-RESULT ok"));
            int ask = res.Count(l => l.Contains("pytanie o automat") && l.Contains("TEST-LINES-RESULT ok"));
            C(arrows >= 30 && pg == 6 && start == 6 && enters >= 8 && undo >= 5 && block >= 3 && ask == 6,
                $"S13 LINES MAP: strzałek {arrows} z 30, Page Down {pg} z 6, początków linii {start} z 6, ruchów z listy {enters} (co najmniej 8), cofnięć {undo} (co najmniej 5), ruchów w przeszkodę z powrotem {block} (co najmniej 3), pytań automatu {ask} z 6");
        }
        bool exact = seg.Any(l => l.Contains(" LINES-BRIDGE ") && l.Contains("kursor dokładny"));
        int stuck = seg.Count(l => l.Contains(" LINES ") && l.Contains("kierowca: Stuck"));
        int autoFail = seg.Count(l => l.Contains(" LINES ") && l.Contains("automat: próba") && l.Contains("nieudana"));
        int gone = seg.Count(l => l.Contains(" LINES ") && l.Contains("linia zgasła (nie z ruchu moda)"));
        C(exact && stuck == 0 && autoFail == 0 && gone == 0, $"S13 LINES DRIVER: kursor dokładny {(exact ? "tak" : "NIE")}; zatrzymań kierowcy {stuck}, nieudanych prób automatu {autoFail}, linii zgasłych nie z ruchu moda {gone}");
        var sol = seg.Where(l => l.Contains(" LINES ") && l.Contains("automat: rozwiązanie")).Select(l => Tail(l, "automat:")).ToList();
        ModLog.Line("TEST-INFO", "S13 LINES SOLVE: " + (sol.Count > 0 ? string.Join(" | ", sol) : "brak wierszy"));
    }

    private static void CheckLinesPause(string[] seg, Action<bool, string> C, Func<string, string, string> Tail)
    {
        bool t1 = seg.Any(l => l.Contains(" L11 ") && l.Contains("terminala 1 rozwiązana"));
        int byAuto = seg.Count(l => l.Contains(" LINES ") && l.Contains("ukończony według gry (automat)"));
        C(t1 && byAuto == 3, $"S13 LINES PAUSE T1: terminal 1 {(t1 ? "rozwiązany" : "NIE")} według gry; poziomów automatem {byAuto} z 3");
        var res = seg.Where(l => l.Contains(" TEST-LINES-RESULT ")).ToList();
        var fails = res.Where(l => l.Contains("TEST-LINES-RESULT FAIL")).Select(l => Tail(l, "terminal")).ToList();
        C(fails.Count == 0 && res.Count >= 16, $"S13 LINES PAUSE STEPS: sprawdzeń kroków {res.Count} (co najmniej 16), niespełnionych {fails.Count}{(fails.Count > 0 ? ": " + string.Join(" | ", fails.Take(4)) : string.Empty)}");
        int pauses = seg.Count(l => l.Contains(" SCREEN ") && l.Contains("-> pause:"));
        int kept = seg.Count(l => l.Contains(" LINES ") && l.Contains("łamigłówka przerwana, terminal na ekranie"));
        int adopted = seg.Count(l => l.Contains(" LINES ") && l.Contains("mod ją przejmuje"));
        int forced = seg.Count(l => l.Contains(" LINES ") && l.Contains("mod go nie trzymał, a linia gry trwa"));
        bool method = seg.Any(l => l.Contains("FastMenuOpen() (zapas testu)") || l.Contains("FastMenuClose() (zapas testu)"));
        C(pauses >= 3 && kept >= 2 && adopted >= 2 && forced >= 2, $"S13 LINES PAUSE KEPT: pauz {pauses} (co najmniej 3), przerwań z zachowanym stanem {kept}, przejęć linii po powrocie {adopted}, puszczeń bez trzymanego przycisku {forced} (co najmniej 2){(method ? "; pauza albo powrót metodą gry (zapas)" : "; pauza i powrót Escape'em gry")}");
        int stuck = seg.Count(l => l.Contains(" LINES ") && l.Contains("kierowca: Stuck"));
        int autoFail = seg.Count(l => l.Contains(" LINES ") && l.Contains("automat: próba") && l.Contains("nieudana"));
        int gone = seg.Count(l => l.Contains(" LINES ") && l.Contains("linia zgasła (nie z ruchu moda)"));
        C(stuck == 0 && autoFail == 0 && gone == 0, $"S13 LINES PAUSE DRIVER: zatrzymań kierowcy {stuck}, nieudanych prób automatu {autoFail}, linii zgasłych nie z ruchu moda {gone}");
    }

    private static double Secs(string l)
    {
        var m = Regex.Match(l, @"^(\d\d):(\d\d):(\d\d)\.(\d\d\d)");
        if (!m.Success) return 0;
        return int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value) + int.Parse(m.Groups[4].Value) / 1000.0;
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        var seg = Location7Solver.LocSegment(all, SceneKind.EleventhLocationIndex);
        C(seg.Length > 0, $"S13 ENTRY [13]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        string Tail(string l, string k) { int i = l.IndexOf(k, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        if (FullPlayAutopilot.Variant("sciana"))
        {
            var a2 = seg.FirstOrDefault(l => l.Contains(" TEST-A2 "));
            C(a2 != null && a2.Contains("wynik marszu arrived"), $"S13 A2 WALL: {(a2 != null ? Tail(a2, "TEST-A2") : "brak marszu do ściany")}");
            int doors = a2 == null ? 0 : System.Text.RegularExpressions.Regex.Matches(a2, "Drzwi; za nimi ten sam pokój|Drugie drzwi").Count;
            C(doors >= 2, $"S13 A2 DOORS: drzwi pokoju z pętlą na liście {doors}");
            C(seg.Any(l => l.Contains(" L11 ") && l.Contains("ściana z szafą: wzrok odwrócony")), "S13 A2 G: G na ścianie z szafą po marszu");
            var reach = seg.Where(l => l.Contains("cel z użyciem z odległości")).Select(l => Tail(l, "WALK-PATH")).FirstOrDefault();
            ModLog.Line("TEST-INFO", $"S13 A2 REACH: {reach ?? "trasa pełna, bez reguły zasięgu G"}; okna zasłonięte przez postać: {seg.Count(l => l.Contains(" L11-WIN ") && l.Contains("zasłania postać"))}");
            int sfa = seg.Count(l => l.Contains(" STEP-FAIL ") || l.Contains(" TEST-STEP-FAIL "));
            C(sfa == 0, $"S13 A2 STEP-FAIL: błędów kroków {sfa}");
            return;
        }
        if (_ghost && !seg.Any(l => l.Contains(" TEST-GAZE-RESULT ") && l.Contains("część sucha")))
        {
            CheckGhost(all, seg, C, Tail);
            int sf = seg.Count(l => l.Contains(" STEP-FAIL ") || l.Contains(" TEST-STEP-FAIL "));
            C(sf == 0, $"S13 STEP-FAIL: błędów kroków w scenie {sf}");
            return;
        }
        bool series = FullPlayAutopilot.Variant("s13a");

        var dry = seg.FirstOrDefault(l => l.Contains(" TEST-GAZE-RESULT ") && l.Contains("część sucha: zejście"));
        int dryFails = seg.Count(l => l.Contains(" TEST-GAZE-RESULT ") && l.Contains("część sucha: PORAŻKA"));
        bool m2 = seg.Any(l => l.Contains(" L11 ") && l.Contains("DRUGA FIGURA"));
        C(dry != null && dryFails == 0 && !m2, $"S13 DRY: {(dry != null ? Tail(dry, "część sucha") : "brak zejścia do wody")}; porażek {dryFails}; druga figura {(m2 ? "OBUDZONA" : "śpi")}");
        if (series)
        {
            int stopL = Array.FindIndex(seg, l => l.Contains(" GAZE ") && l.Contains("gracz zatrzymał automat"));
            int resL = Array.FindIndex(seg, l => l.Contains(" GAZE ") && l.Contains("gracz wznowił automat"));
            bool stopSaid = seg.Any(l => l.Contains(" GAZE mówi: ") && l.Contains("Automat zatrzymany"));
            bool resSaid = seg.Any(l => l.Contains(" GAZE mówi: ") && l.Contains("Automat wznowiony"));
            int keys = seg.Count(l => l.Contains("przypadkowy klawisz w czasie pościgu"));
            int blocked = seg.Count(l => l.Contains(" WALK-KEY ") && l.Contains("działanie w czasie pościgu"));
            C(stopL >= 0 && resL > stopL && stopSaid && resSaid && keys >= 4, $"S13 DRY KEYS: Shift z Home stop {(stopL >= 0 ? "tak" : "NIE")}, wznowienie {(resL > stopL ? "tak" : "NIE")}, zdania {(stopSaid && resSaid ? "oba" : "BRAK")}; przypadkowych klawiszy {keys}, z nich z odmową działania {blocked}");
        }

        var results = seg.Where(l => l.Contains(" TEST-GAZE-RESULT ") && l.Contains("próba ")).ToList();
        int streak = 0, best = 0;
        foreach (var l in results)
        {
            if (l.Contains("DOJŚCIE")) { streak++; best = Math.Max(best, streak); }
            else streak = 0;
        }
        if (series) C(best >= 5, $"S13 WET: najdłuższa seria dojść bez porażki według gry {best} (wymagane 5); wyników {results.Count}");
        else C(results.Count >= 1 && results.Any(l => l.Contains("DOJŚCIE")) && results.All(l => l.Contains("DOJŚCIE") || l.Contains("celowa")), $"S13 WET: {string.Join(" | ", results.Select(l => Tail(l, "próba")))}");
        var clear = results.Where(l => l.Contains("DOJŚCIE")).Select(l => Regex.Match(l, @"poza kadrem (\d+\.\d+) m")).Where(m => m.Success).Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        var turns = results.Where(l => l.Contains("DOJŚCIE")).Select(l => Regex.Match(l, @"obrót (\d+)°/s")).Where(m => m.Success).Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        if (clear.Count > 0) ModLog.Line("TEST-INFO", FormattableString.Invariant($"S13 WET CLEAR: najmniejszy odstęp od figury poza kadrem {clear.Min():F2} m (w próbach dojścia)"));
        if (turns.Count > 0) C(turns.Max() <= 760, FormattableString.Invariant($"S13 WET TURN: największy obrót kamery {turns.Max():F0}°/s (limit 720°/s, zapas na długą klatkę)"));
        if (series)
        {
            int fail = results.FindIndex(l => l.Contains("PORAŻKA") && l.Contains("celowa"));
            bool after = fail >= 0 && results.Skip(fail + 1).Any(l => l.Contains("DOJŚCIE"));
            bool ladder = seg.Any(l => l.Contains(" GAZE ") && l.Contains("rzecz na końcu użyta"));
            C(fail >= 0 && after && ladder, $"S13 RESTART: celowa porażka {(fail >= 0 ? "jest" : "BRAK")}, potem dojście {(after ? "tak" : "NIE")}, drabina użyta {(ladder ? "tak" : "NIE")}");
            int f4 = Array.FindIndex(seg, l => l.Contains(" TEST-GAZE ") && l.Contains("F4 w czasie pościgu"));
            var f4s = f4 < 0 ? null : seg.Skip(f4).FirstOrDefault(l => l.Contains(" SAY-TEST [f4]"));
            C(f4s != null && f4s.Contains("Figur w pościgu"), $"S13 F4: {(f4s != null ? Tail(f4s, "[f4]") : "brak odpowiedzi F4")}");
        }
        var sum = seg.LastOrDefault(l => l.Contains(" TEST-GAZE ") && l.Contains("pościg skończony"))
            ?? seg.LastOrDefault(l => l.Contains(" GAZE ") && l.Contains("zgodność kadru gry z modelem"))
            ?? seg.LastOrDefault(l => l.Contains(" GAZE koniec") && l.Contains("zgodność kadru"));
        var vm = sum == null ? null : Regex.Match(sum, @"zgodność kadru(?: gry z modelem)? (\d+)/(\d+)");
        double agree = vm != null && vm.Success && int.Parse(vm.Groups[2].Value) > 0 ? int.Parse(vm.Groups[1].Value) / (double)int.Parse(vm.Groups[2].Value) : -1;
        C(agree >= 0.95, FormattableString.Invariant($"S13 TRACE: zgodność kadru gry (isVisible) z kadrem modelu {agree:P1} poza pasem 3° przy krawędzi; {(sum != null ? Tail(sum, "pościg skończony") : "brak podsumowania")}"));
        bool finished = seg.Any(l => l.Contains(" L11 ") && l.Contains("pościg skończony"));
        C(finished, "S13 LADDER: pościg skończony według położenia (galeria nad halą)");
        if (FullPlayAutopilot.Variant("pauza")) CheckLinesPause(seg, C, Tail);
        else if (FullPlayAutopilot.Variant("linie101")) CheckLines101(seg, C, Tail);
        else if (CollectVariant) CheckCollect13(seg, C, Tail);
        else if (ShooterVariant) CheckShooter(seg, C, Tail);
        else if (!series) CheckFar(all, seg, C, Tail);
        if (_ghost) CheckGhost(all, seg, C, Tail);
        var kills = seg.Where(l => l.Contains(" GAZE ") && l.Contains("PORAŻKA")).Select(l => Tail(l, "PORAŻKA")).ToList();
        ModLog.Line("TEST-INFO", $"S13 KILLS: {kills.Count}{(kills.Count > 0 ? ": " + string.Join(" | ", kills) : string.Empty)}");
        if (series)
        {
            bool iron = seg.Any(l => l.Contains(" TEST-STEP ") && l.Contains("dalsza droga: żelazne drzwi osiągnięte"));
            C(iron, "S13 WAY IRON: dalsza droga z galerii przez salę do żelaznych drzwi");
        }
        int stepFail = seg.Count(l => l.Contains(" STEP-FAIL ") || l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"S13 STEP-FAIL: błędów kroków w scenie {stepFail}");
    }
}
#endif
