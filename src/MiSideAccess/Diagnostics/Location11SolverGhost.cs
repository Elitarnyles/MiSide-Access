#if FULL
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location11;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static partial class Location11Solver
{
    public static void TailTick() { if (_built) R.Tick(); }

    private static bool GhostVariant => FullPlayAutopilot.Variant("czarny") || (SceneKind.Entry == LocationEntry.Menu && SceneKind.EntryLevel >= 1);

    private static void BuildGhost()
    {
        bool series = FullPlayAutopilot.Variant("poscig5");
        Log("TEST-STEP", $"scena 13: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}, etap {SceneKind.EntryLevel}; wariant „czarny” (pokój z pętlą{(series ? ", pościg: seria prób" : ", pościg raz")})");
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.WaitWalk(40f));
        R.Add(R.WaitQuiet(12f));
        R.Add(R.TargetsReport("pokój z obrazem po Kontynuuj"));
        R.Add(R.Do("F1 na progu", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(2f));
        AddGhostRoom();
        if (FullPlayAutopilot.Variant("sciana"))
        {
            R.Add(R.Do("koniec testu A2 po pokoju z pętlą", () => FullPlayAutopilot.Done("wariant sciana: pokój z pętlą przejdzie, koniec testu A2")));
            return;
        }
        R.Add(R.WaitWalk(30f));
        R.Add(R.TargetsReport("ciemny dom"));
        R.Add(Chase2Series(series));
        R.Add(R.WaitFor("następna scena", () => SceneKind.BuildIndex != SceneKind.EleventhLocationIndex, 40f));
    }

    private static void AddGhostRoom()
    {
        R.Add(GhostRoom());
    }

    private static Location11Profile P => SceneProfiles.Current as Location11Profile;

    private static bool ModTalking()
    {
        if (Speech.QueueLength > 0) return true;
        foreach (var x in Speech.Sounding())
            if (x.Context != "dialogue" && x.Context != "speaker" && x.Left > 0.05) return true;
        return false;
    }

    private static PlanRunner.Step GhostRoom()
    {
        float at = 0f, waitLogAt = 0f, stallAt = 0f, holdUntil = -1f, clockAt = -1f;
        var stallPos = Vector3.zero;
        int presses = 0, winEnters = 0;
        bool cancelDone = FullPlayAutopilot.Variant("okno"), loopDone = false, loopTry = false, clockG = false, wallG = false, glueEnter = false;
        bool wallMarch = false, wallMarchLogged = false, winAuto = false;
        string lastKey = null, waitKeySaid = null, lastRoom = null;
        int paperPhase = 0;
        float paperAt = 0f;
        return new PlanRunner.Step
        {
            Name = "pokój z pętlą do szafy",
            Timeout = 1200f,
            Init = () => { at = 0f; stallAt = Now; stallPos = WorldRefs.FeetOrZero; },
            Run = () =>
            {
                var p = P;
                if (p == null) return PlanRunner.St.Running;
                var feet = WorldRefs.FeetOrZero;
                if (p.InRoom10(feet)) { Log("TEST-STEP", $"pokój z pętlą: przejście przez szafę po {presses} marszach; okien zamkniętych przez mod {p.WindowClicks}, Enterów na oknach {winEnters}, pętli {p.Loops}"); return PlanRunner.St.Done; }
                string room = Targets.PlayerRoom;
                if (room != lastRoom) { Log("TEST-ROOM", $"{lastRoom ?? "-"} -> {room ?? "-"}"); lastRoom = room; }
                if (Keys.SyntheticPending > 0 || Now < holdUntil) return PlanRunner.St.Running;
                if (p.Paper.Active)
                {
                    stallAt = Now;
                    PaperTick(p, ref paperPhase, ref paperAt);
                    return PlanRunner.St.Running;
                }
                if (p.Glue.Active)
                {
                    stallAt = Now;
                    if (!glueEnter && Now - at > 1.0f) { glueEnter = true; R.Press(Keys.Use, "klejenie: Enter"); at = Now; }
                    return PlanRunner.St.Running;
                }
                if (clockG)
                {
                    stallAt = Now;
                    if (!p.ClockPending || Now - clockAt > 20f) { clockG = false; Log("TEST-STEP", FormattableString.Invariant($"zegar: {(p.ClockPending ? "NIE skończony w 20 s" : "skończony według gry")} po {Now - clockAt:F1} s od G")); at = Now; holdUntil = Now + 2.5f; }
                    return PlanRunner.St.Running;
                }
                var feetNow = feet;
                if (Flat(feetNow, stallPos) > 0.6f || GameplayGate.Mode != GameplayMode.Walk) { stallPos = feetNow; stallAt = Now; }
                else if (Now - stallAt > 75f) { Log("TEST-STEP", $"pokój z pętlą: bez postępu 75 s (pokój {room ?? "-"})"); return PlanRunner.St.Failed; }
                if (Locomotion.Active || Interact.Busy || GameplayGate.Mode != GameplayMode.Walk || Now - at < 1.2f) return PlanRunner.St.Running;
                if (ModTalking() && Now - at < 8f) return PlanRunner.St.Running;
                Targets.RefreshNow();
                var cancel = Targets.All.FirstOrDefault(t => t.Path != null && t.Path.Contains("/WindowError/") && t.Path.Contains("Button Cancel"));
                if (cancel != null && !cancelDone && cancel.FlatDistance(feet) < 1.0f)
                {
                    if (WalkNav.Selected != cancel) { WalkNav.Select(cancel); return PlanRunner.St.Running; }
                    cancelDone = true;
                    R.Press(Keys.Use, "okno błędu: Enter na CANCEL");
                    at = Now; holdUntil = Now + 3.0f;
                    return PlanRunner.St.Running;
                }
                var windows = Targets.All.FirstOrDefault(t => t.Key == "l11:windows");
                if (windows != null && windows.FlatDistance(feet) < 1.4f)
                {
                    stallAt = Now;
                    if (WalkNav.Selected != windows) { WalkNav.Select(windows); return PlanRunner.St.Running; }
                    if (FullPlayAutopilot.Variant("sciana"))
                    {
                        if (!winAuto) { winAuto = true; R.Press(Keys.Use, "okna błędów: Shift z Enterem (pytanie o automat)", KeyCode.LeftShift); at = Now; holdUntil = Now + 1.0f; return PlanRunner.St.Running; }
                        if (winEnters == 0) { winEnters++; R.Press(Keys.Use, "okna błędów: Shift z Enterem (automat)", KeyCode.LeftShift); at = Now; holdUntil = Now + 1.0f; return PlanRunner.St.Running; }
                        if (p.WindowsBusy || Now - at < 2.5f) { holdUntil = Now + 1.0f; return PlanRunner.St.Running; }
                    }
                    winEnters++;
                    R.Press(Keys.Use, $"okna błędów: Enter ({winEnters})");
                    at = Now; holdUntil = Now + 0.45f;
                    return PlanRunner.St.Running;
                }
                if (!loopTry && p.LoopOn && p.GhostTalkDone && cancelDone && windows == null)
                {
                    var door = Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Door);
                    if (door != null)
                    {
                        loopTry = true;
                        if (WalkNav.Selected != door) WalkNav.Select(door);
                        R.Press(Keys.Use, $"przejście przez drzwi pętli ({door.Name})", KeyCode.LeftShift);
                        at = Now; holdUntil = Now + 6f;
                        return PlanRunner.St.Running;
                    }
                }
                if (loopTry && !loopDone && p.Loops > 0) { loopDone = true; Log("TEST-STEP", "pętla: gra przeniosła z powrotem do pokoju"); }
                var wall = Targets.All.FirstOrDefault(t => t.Key == "l11:wall");
                if (wall != null && !wallG)
                {
                    if (WalkNav.Selected != wall) { WalkNav.Select(wall); return PlanRunner.St.Running; }
                    if (FullPlayAutopilot.Variant("sciana") && !wallMarch)
                    {
                        wallMarch = true;
                        R.Press(Keys.ItemRead, "ściana z szafą: marsz Shift z Home", KeyCode.LeftShift);
                        at = Now; holdUntil = Now + 0.6f;
                        return PlanRunner.St.Running;
                    }
                    if (wallMarch && !wallMarchLogged) { wallMarchLogged = true; Log("TEST-A2", $"ściana z szafą: wynik marszu {Locomotion.LastResult}; drzwi na liście: {string.Join(", ", Targets.All.Where(x => x.Kind == TargetKind.Door).Select(x => x.Name))}"); }
                    wallG = true;
                    R.Press(Keys.RemoteUse, "ściana z szafą: G");
                    at = Now; holdUntil = Now + 1.5f;
                    return PlanRunner.St.Running;
                }
                var t = Targets.All.FirstOrDefault(x => x.Name == WayName);
                if (t == null)
                {
                    stallAt = Now;
                    if (Now - waitLogAt > 15f) { waitLogAt = Now; Log("TEST-STEP", $"pokój z pętlą: czekam (pokój {room ?? "-"}, brak celu „Dalsza droga”)"); }
                    return PlanRunner.St.Running;
                }
                if (WalkNav.Selected != t) { WalkNav.Select(t); return PlanRunner.St.Running; }
                string key = t.GameWay?.Key;
                if (key != null && key.StartsWith("l11:way:wait", StringComparison.Ordinal))
                {
                    stallAt = Now;
                    if (key != waitKeySaid) { waitKeySaid = key; R.Press(Keys.ItemRead, $"marsz: dalsza droga, czekanie ({key})", KeyCode.LeftShift); at = Now; }
                    else if (Now - waitLogAt > 15f) { waitLogAt = Now; Log("TEST-STEP", $"pokój z pętlą: czekam na grę ({key})"); }
                    return PlanRunner.St.Running;
                }
                if (key == "l11:way:clock")
                {
                    var clock = Targets.All.FirstOrDefault(x => x.Key == "l11:clock");
                    if (clock != null && lastKey == key && !Locomotion.Active)
                    {
                        WalkNav.Select(clock);
                        R.Press(Keys.RemoteUse, "zegar: G na celu zegara");
                        clockG = true; clockAt = Now; at = Now;
                        lastKey = null;
                        return PlanRunner.St.Running;
                    }
                    R.Press(Keys.ItemRead, "marsz: dalsza droga (zegar)", KeyCode.LeftShift);
                    lastKey = key; presses++; at = Now;
                    return PlanRunner.St.Running;
                }
                lastKey = key;
                bool use = t.GameWay?.Door != null || t.GameWay?.Use != null;
                if (use) R.Press(Keys.Use, $"przejście: dalsza droga ({room}, {key})", KeyCode.LeftShift);
                else R.Press(Keys.ItemRead, $"marsz: dalsza droga ({room}, {key})", KeyCode.LeftShift);
                presses++;
                at = Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static void PaperTick(Location11Profile p, ref int phase, ref float at)
    {
        var pz = p.Paper;
        var b = pz.Board;
        if (Now - at < 0.35f) return;
        at = Now;
        switch (phase)
        {
            case 0:
                if (b.OnCount < 5) { Log("TEST-PAPER", $"na blacie {b.OnCount} z 5; czekam"); at = Now + 1.5f; return; }
                if (pz.Selected != 1) { R.Press(Keys.ItemNext, "układanka: Page Down"); return; }
                R.Press(Keys.Use, "układanka: Enter (wzięcie kawałka 2)");
                phase = 1;
                return;
            case 1:
            {
                if (pz.HeldIndex != 1) { if (++_paperWaits > 10) { Log("TEST-PAPER", "kawałek 2 nie trafił do ręki; od razu automat"); phase = 3; } return; }
                var (j, err, dx, dz) = b.Best(1);
                if (err <= PaperBoard.FitTol || _paperArrows >= 40)
                {
                    R.Press(Keys.Use, $"układanka: Enter (położenie; błąd do kawałka {j + 1}: {err * 1000f:F1} mm, strzałek {_paperArrows})");
                    phase = 2;
                    return;
                }
                var d = new Vector2(dx, dz);
                float r = Vector2.Dot(d, pz.RightDir), f = Vector2.Dot(d, pz.FwdDir);
                bool big = Mathf.Max(Mathf.Abs(r), Mathf.Abs(f)) > 0.02f;
                KeyCode k = Mathf.Abs(r) >= Mathf.Abs(f) ? (r > 0 ? KeyCode.RightArrow : KeyCode.LeftArrow) : (f > 0 ? KeyCode.UpArrow : KeyCode.DownArrow);
                _paperArrows++;
                if (big) R.Press(k, $"układanka: Shift ze strzałką {k}", KeyCode.LeftShift);
                else R.Press(k, $"układanka: strzałka {k}");
                return;
            }
            case 2:
                Log("TEST-PAPER", $"kroki ręczne: zdań „pasuje” {pz.FitsSaid}");
                R.Press(Keys.Use, "układanka: Shift z Enterem (pytanie o automat)", KeyCode.LeftShift);
                phase = 3;
                at = Now + 0.4f;
                return;
            case 3:
                R.Press(Keys.Use, "układanka: Shift z Enterem (potwierdzenie automatu)", KeyCode.LeftShift);
                phase = 4;
                at = Now + 1.0f;
                return;
            default:
                return;
        }
    }

    private static int _paperWaits, _paperArrows;

    private static PlanRunner.Step Chase2Series(bool series)
    {
        int stage = 0, streak = 0, failures0 = 0, reached0 = 0, attempt0 = 0, plan = 0;
        float at = 0f, resetAt = -1f, attemptAt = 0f;
        bool failPlanned = false, failSent = false, finalAttempt = !series, f4Done = false, awayOn = false, awayDone = false;
        float awayYaw = 0f;
        var delays = new[] { 0f, 1.0f, 0.5f, 1.5f, 0f, 1.0f, 0.5f, 1.5f };
        return new PlanRunner.Step
        {
            Name = series ? "drugi pościg: seria prób (automat spojrzeń)" : "drugi pościg (automat spojrzeń)",
            Timeout = series ? 900f : 300f,
            Init = () =>
            {
                stage = 0; at = Now; streak = 0;
                GazeGuide.TestHoldZone = series ? () => !finalAttempt : null;
                Log("TEST-GAZE", series ? "seria prób: strefa końca nieużywana do ostatniej próby (TestHoldZone)" : "drugi pościg jak u Lesa: bez TestHoldZone");
            },
            Run = () =>
            {
                var p = P;
                if (p == null) return SceneKind.BuildIndex != SceneKind.EleventhLocationIndex ? PlanRunner.St.Done : PlanRunner.St.Running;
                if (p.Chase2.Finished || SceneKind.BuildIndex != SceneKind.EleventhLocationIndex)
                {
                    if (stage == 1 && GazeGuide.Failures == failures0)
                        Log("TEST-GAZE-RESULT", FormattableString.Invariant($"drugi pościg, próba {GazeGuide.Attempts}: DOJŚCIE do strefy końca według gry (prawdziwe wyjście) po {Now - attemptAt:F2} s; najmniejszy odstęp od figury poza kadrem {GazeGuide.AttemptMinClear:F2} m, największy obrót {GazeGuide.AttemptMaxTurn:F0}°/s"));
                    Log("TEST-GAZE", FormattableString.Invariant($"drugi pościg skończony: prób {GazeGuide.Attempts}, porażek {GazeGuide.Failures}, dojść {GazeGuide.Reached}; zgodność kadru gry z modelem {GazeGuide.VisAgree}/{GazeGuide.VisTotal}; koniec według gry tak"));
                    GazeGuide.TestHoldZone = null;
                    return PlanRunner.St.Done;
                }
                int attempt = GazeGuide.Attempts;
                if (stage == 0)
                {
                    if (attempt > 0) { stage = 1; attemptAt = Now; attempt0 = attempt; Log("TEST-GAZE", "drugi pościg: automat ruszył sam"); }
                    else if (Now - at > 40f) { Log("TEST-GAZE", "drugi pościg: automat nie ruszył w 40 s"); return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    float t = Now - attemptAt;
                    if (!f4Done && t > 8f && GazeGuide.Active) { f4Done = true; R.Press(Keys.Info4, "F4 w czasie drugiego pościgu"); }
                    if (failPlanned && !failSent && attempt != attempt0 && GazeGuide.Active && t > 7f && GazeGuide.Wakes > 0)
                    {
                        failSent = true;
                        attempt0 = attempt;
                        R.Press(Keys.ItemRead, $"próba {attempt}: Shift z Home przy obudzonych figurach (celowa porażka; automat ma ruszyć sam po powrocie)", KeyCode.LeftShift);
                    }
                    if (failSent && !awayDone && attempt == attempt0 && !GazeGuide.Active && GazeGuide.Failures == failures0)
                    {
                        var pmA = WorldRefs.PlayerMove;
                        if (pmA != null)
                        {
                            float y0 = pmA.rotX;
                            awayYaw = y0 + 180f;
                            awayOn = true;
                            awayDone = true;
                            Log("TEST-GAZE", FormattableString.Invariant($"próba {attempt}: automat zatrzymany; wzrok odwrócony od figur o 180° (rotX {y0:F0} -> {awayYaw:F0}) i trzymany do porażki"));
                        }
                    }
                    if (awayOn)
                    {
                        if (GazeGuide.Active || GazeGuide.Failures != failures0) awayOn = false;
                        else { var pmA = WorldRefs.PlayerMove; if (pmA != null) { pmA.rotX = awayYaw; pmA.rotY = 0f; } }
                    }
                    if (GazeGuide.Reached > reached0)
                    {
                        reached0 = GazeGuide.Reached;
                        streak++;
                        Log("TEST-GAZE-RESULT", FormattableString.Invariant($"drugi pościg, próba {attempt}: DOJŚCIE bez porażki według gry po {GazeGuide.LastReachedAt:F2} s; najmniejszy odstęp od figury poza kadrem {GazeGuide.AttemptMinClear:F2} m, największy obrót {GazeGuide.AttemptMaxTurn:F0}°/s"));
                        if (finalAttempt) { stage = 9; at = Now; return PlanRunner.St.Running; }
                        if (streak >= 5) failPlanned = true;
                        resetAt = Now + 0.8f;
                        stage = 2;
                        return PlanRunner.St.Running;
                    }
                    if (GazeGuide.Failures > failures0)
                    {
                        failures0 = GazeGuide.Failures;
                        awayOn = false;
                        bool planned = failSent && attempt == attempt0;
                        Log("TEST-GAZE-RESULT", $"drugi pościg, próba {attempt}: PORAŻKA według gry{(planned ? " — celowa" : string.Empty)}");
                        if (planned) finalAttempt = true;
                        else streak = 0;
                        attemptAt = Now;
                        return PlanRunner.St.Running;
                    }
                    if (t > 120f) { Log("TEST-GAZE", $"drugi pościg: próba {attempt} trwa ponad 120 s"); return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                if (stage == 2)
                {
                    if (Now < resetAt) return PlanRunner.St.Running;
                    float delay = delays[plan % delays.Length];
                    plan++;
                    GazeGuide.TestStartDelay = delay;
                    if (!ResetToCheckpoint()) return PlanRunner.St.Failed;
                    Log("TEST-RESET", FormattableString.Invariant($"drugi pościg: powrót do punktu kontrolnego metodą gry po próbie {attempt}; następna z opóźnieniem startu {delay:F1} s{(failPlanned ? " (celowa porażka)" : string.Empty)}"));
                    stage = 1; attemptAt = Now;
                    return PlanRunner.St.Running;
                }
                if (Now - at > 25f) { Log("TEST-GAZE", "drugi pościg: po dojściu 25 s bez końca według gry"); GazeGuide.TestHoldZone = null; return PlanRunner.St.Failed; }
                return PlanRunner.St.Running;
            },
        };
    }

    private static void CheckGhost(string[] all, string[] seg, Action<bool, string> C, Func<string, string, string> Tail)
    {
        var ghost = seg.FirstOrDefault(l => l.Contains(" L11 ") && l.Contains("cichy zapis:"));
        bool saveSaid = seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("Gra zapisała postęp"));
        int cov13 = seg.Count(l => l.Contains(" COVERAGE ") && l.Contains("scena [13]"));
        C(ghost != null && saveSaid && cov13 == 0, $"S13 GHOST-NOCUT: {(ghost != null ? Tail(ghost, "cichy zapis") : "brak rozpoznania cichego zapisu")}; zdanie o zapisie {(saveSaid ? "jest" : "BRAK")}; końców zasięgu w scenie 13: {cov13}");
        int talk = Array.FindIndex(seg, l => l.Contains(" L11 ") && l.Contains("rozmowa przy wejściu skończona"));
        string[] furniture = { "Toaletka z lusterkiem", "Szafka nocna", "Długa komoda pod zegarem", "Wąska szafka przy drzwiach", "Szafka w rogu", ": Szafa" };
        int firstSearch = Array.FindIndex(seg, l => l.Contains("ObjectInteractive.Click") && furniture.Any(f => l.Contains(f)));
        int searched = furniture.Count(f => seg.Any(l => l.Contains("ObjectInteractive.Click") && l.Contains(f)));
        C(talk >= 0 && firstSearch > talk && searched >= 5, $"S13B SEARCH: rozmowa skończona (wiersz {talk}), pierwsze przeszukanie (wiersz {firstSearch}); przeszukanych mebli {searched} z 6");
        bool loop = seg.Any(l => l.Contains(" L11 ") && l.Contains("pętla pokoju: przeniesienie"));
        bool loopBell = seg.Any(l => l.Contains(" SND ") && l.Contains("rt.uwaga") && l.Contains("l11.loop"));
        int loopSaid = seg.Count(l => l.Contains(" BEAT l11.loop:"));
        C(loop && loopSaid == 1 && loopBell, $"S13B LOOP: przeniesienie {(loop ? "rozpoznane" : "NIE")}, zdanie {loopSaid} raz, dzwonek {(loopBell ? "tak" : "NIE")}");
        int clicks = seg.Count(l => l.Contains(" L11-WIN ") && l.Contains("kliknięcie"));
        bool cascade = seg.Any(l => l.Contains(" BEAT l11.windows:"));
        bool end = seg.Any(l => l.Contains(" BEAT l11.win_end:"));
        bool paper3 = seg.Any(l => l.Contains("ObjectInteractive.Click") && l.Contains("Kawałek rysunku na szafce w rogu"));
        bool cancel = seg.Any(l => l.Contains("ObjectInteractive.Click") && l.Contains("CANCEL"));
        C(cascade && end && paper3 && clicks >= 20, $"S13B WINDOWS: kaskada z dzwonkiem {(cascade ? "tak" : "NIE")}, kliknięć celu zbiorczego {clicks} (plus przyciski pierwszego okna; CANCEL {(cancel ? "tak" : "nie")}), koniec okien {(end ? "tak" : "NIE")}, kawałek spod okien wzięty {(paper3 ? "tak" : "NIE")}");
        int g = Array.FindIndex(seg, l => l.Contains(" L11 ") && l.Contains("zegar: wzrok na zegar"));
        int done = Array.FindIndex(seg, l => l.Contains(" L11 ") && l.Contains("zegar: koniec według gry"));
        int stages = seg.Count(l => l.Contains(" BEAT l11.ghost:") && l.Contains("Ściana pęka"));
        bool paper1 = seg.Any(l => l.Contains("ObjectInteractive.Click") && l.Contains("Kawałek rysunku na długiej komodzie"));
        double gs = g >= 0 && done > g ? Secs(seg[done]) - Secs(seg[g]) : -1;
        C(g >= 0 && done > g && gs <= 12 && stages >= 4 && paper1, FormattableString.Invariant($"S13B CLOCK: G (wiersz {g}), koniec według gry po {gs:F1} s, etapów powiedzianych {stages}, kawałek spod zegara wzięty {(paper1 ? "tak" : "NIE")}"));
        bool fit = seg.Any(l => l.Contains(" PAPER ") && l.Contains("pasuje: kawałek"));
        bool autoGo = seg.Any(l => l.Contains(" PAPER ") && l.Contains("automat rusza"));
        var solved = seg.FirstOrDefault(l => l.Contains(" PAPER ") && l.Contains("układanka rozwiązana według gry"));
        C(fit && autoGo && solved != null, $"S13B JIGSAW: „pasuje” po krokach ręcznych {(fit ? "tak" : "NIE")}, automat na żądanie {(autoGo ? "ruszył" : "NIE")}; {(solved != null ? Tail(solved, "układanka") : "układanka NIE rozwiązana według gry")}");
        var bridge = seg.Where(l => l.Contains(" HAND-BRIDGE ")).Select(l => Tail(l, "HAND-BRIDGE")).Distinct().Take(6).ToList();
        ModLog.Line("TEST-INFO", "S13B HAND-BRIDGE: " + (bridge.Count > 0 ? string.Join(" | ", bridge) : "brak wierszy"));
        var glue = seg.FirstOrDefault(l => l.Contains(" GLUE ") && l.Contains("klejenie skończone według gry"));
        var gm = glue == null ? null : Regex.Match(glue, @"(\d+\.\d) s od Entera");
        double glueS = gm != null && gm.Success ? double.Parse(gm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : -1;
        C(glue != null && glueS >= 0 && glueS <= 25, $"S13B GLUE: {(glue != null ? Tail(glue, "klejenie") : "klejenie NIE skończone według gry")}");
        bool give = seg.Any(l => l.Contains("ObjectInteractive.Click") && l.Contains("Mita, oddanie rysunku"));
        bool color = seg.Any(l => l.Contains(" BEAT l11.color:"));
        C(give && color, $"S13B GIVE: oddanie rysunku {(give ? "tak" : "NIE")}, zmiana barw ze zdaniem {(color ? "tak" : "NIE")}");
        bool wallG = seg.Any(l => l.Contains(" L11 ") && l.Contains("ściana z szafą: wzrok odwrócony"));
        bool pointer = seg.Any(l => l.Contains(" BEAT l11.pointer:"));
        bool exitW = seg.Any(l => l.Contains("ObjectInteractive.Click") && l.Contains("Szafa, wejście"));
        C(pointer && (wallG || exitW), $"S13B LOOKBACK: wskazanie szafy ze zdaniem {(pointer ? "tak" : "NIE")}, G na ścianie {(wallG ? "tak" : "nie")}, szafa do wejścia {(exitW ? "użyta" : "NIE")}");
        bool wardrobe = seg.Any(l => l.Contains(" L11 ") && l.Contains("przejście przez szafę"));
        bool wardrobeBell = seg.Any(l => l.Contains(" SND ") && l.Contains("rt.uwaga") && l.Contains("l11.wardrobe"));
        C(exitW && wardrobe && wardrobeBell, $"S13B WARDROBE: szafa użyta {(exitW ? "tak" : "NIE")}, przejście do pokoju na wysokości 12 m {(wardrobe ? "tak" : "NIE")}, dzwonek {(wardrobeBell ? "tak" : "NIE")}");
        int wIdx = Array.FindIndex(seg, l => l.Contains(" L11 ") && l.Contains("przejście przez szafę"));
        int gIdx = Array.FindIndex(seg, l => l.Contains(" TEST-GAZE ") && l.Contains("automat ruszył sam"));
        if (wIdx >= 0 && gIdx > wIdx)
        {
            var entry = seg.Skip(wIdx).Take(gIdx - wIdx + 1).ToList();
            int flick = entry.Count(l => l.Contains(" ROOM dom10 -> "));
            int starts = entry.Count(l => l.Contains(" GAZE start próby "));
            C(flick == 0 && starts == 1, $"S13B ROOM10 ENTRY: zmian miejsca z ciemnego domu przy wejściu {flick}, startów próby przed pierwszym krokiem {starts} (wymagane 0 i 1)");
        }
        else C(false, "S13B ROOM10 ENTRY: brak wiersza przejścia przez szafę albo startu automatu");
        var results = seg.Where(l => l.Contains(" TEST-GAZE-RESULT ") && l.Contains("drugi pościg")).ToList();
        int streak = 0, best = 0;
        foreach (var l in results) { if (l.Contains("DOJŚCIE")) { streak++; best = Math.Max(best, streak); } else streak = 0; }
        bool series = FullPlayAutopilot.Variant("poscig5");
        if (series)
        {
            int fail = results.FindIndex(l => l.Contains("PORAŻKA") && l.Contains("celowa"));
            bool after = fail >= 0 && results.Skip(fail + 1).Any(l => l.Contains("DOJŚCIE"));
            C(best >= 5 && fail >= 0 && after, $"S13B CHASE2: najdłuższa seria dojść bez porażki według gry {best} (wymagane 5); celowa porażka {(fail >= 0 ? "jest" : "BRAK")}, potem dojście {(after ? "tak" : "NIE")}; wyników {results.Count}");
        }
        else C(results.Count >= 1 && results.All(l => l.Contains("DOJŚCIE")), $"S13B CHASE2: {string.Join(" | ", results.Select(l => Tail(l, "próba")))}");
        bool exitEnd = seg.Any(l => l.Contains(" L11 ") && l.Contains("drugi pościg skończony"));
        bool ring = seg.Any(l => l.Contains(" BEAT l11.exit10:"));
        C(exitEnd && ring, $"S13B EXIT: koniec drugiego pościgu według gry {(exitEnd ? "tak" : "NIE")}, zdanie o wyjściu {(ring ? "tak" : "NIE")}");
        var turns = results.Where(l => l.Contains("DOJŚCIE")).Select(l => Regex.Match(l, @"obrót (\d+)°/s")).Where(m => m.Success).Select(m => double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        if (turns.Count > 0) C(turns.Max() <= 760, FormattableString.Invariant($"S13B CHASE2 TURN: największy obrót kamery {turns.Max():F0}°/s (limit 720°/s)"));
        static string Body(string s) => s.Replace("[scene]", string.Empty).Replace("(powtórka)", string.Empty).Replace("+", string.Empty).Trim();
        var weightIds = new[] { "l11.loop", "l11.windows", "l11.clock_sign", "l11.clock_done", "l11.color", "l11.pointer", "l11.wardrobe", "l11.exit10" };
        var weightTexts = all.Where(l => l.Contains(" BEAT l11.") && l.Contains(", waga)")).Select(l => Tail(l, ": ")).ToList();
        string emptySay = Location11Strings.Get("b.empty");
        var sceneSays = seg.Where(l => l.Contains(" SAY-TEST [scene]")).Select(l => Body(Tail(l, "[scene]"))).Where(x => x != emptySay).Where(x => !weightTexts.Any(w => w.Length > 12 && w.Contains(x.Length > 30 ? x.Substring(0, 30) : x))).GroupBy(x => x).Where(gg => gg.Count() > 2).Select(gg => $"{gg.Count()}× {gg.Key}").ToList();
        C(sceneSays.Count == 0, $"S13B WEIGHT: zdań opisu (poza zdaniami wagi) powtórzonych więcej niż dwa razy {sceneSays.Count}{(sceneSays.Count > 0 ? ": " + string.Join(" | ", sceneSays.Take(3)) : string.Empty)}");
        bool heardOk = FullPlayAutopilot.WeightHeard(seg, all, weightIds, out string heardReport);
        C(heardOk, $"S13B WEIGHT-HEARD: {heardReport}");
        var bells = seg.Where(l => l.Contains(" SND ") && l.Contains("rt.uwaga")).Select(l => Regex.Match(l, @"(l11\.[a-z0-9_]+)").Groups[1].Value).Where(x => x.Length > 0).Distinct().ToList();
        var foreignBells = bells.Where(b => Array.IndexOf(weightIds, b) < 0 && b != "l11.shift").ToList();
        C(foreignBells.Count == 0, $"S13B BELL: dzwonek wagi przy {(bells.Count == 0 ? "-" : string.Join(", ", bells))}{(foreignBells.Count > 0 ? "; spoza zdań wagi: " + string.Join(", ", foreignBells) : string.Empty)}");

        int noWay = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains(Strings.T("way.no_route")));
        C(noWay == 0, $"S13B NOWAY: „Nie znajduję stąd dalszej drogi” {noWay} razy");
    }
}
#endif
