#if FULL
using System.Globalization;
using System.Text.RegularExpressions;
using Il2Cpp;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location8;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location8Solver
{
    private static readonly PlanRunner R = new("scena 10");
    private static bool _built;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string WayName => Strings.T("way.name");
    private static Location8Profile Profile => SceneProfiles.Current as Location8Profile;

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        R.Tick();
    }

    public static void DumpState()
    {
        var p = Profile;
        R.DumpState(p == null ? null : $"pokój pętli {p.RoomIndex}, przepuszcza {p.CanNext}, przejść {p.Loop.Transits}; automat ucieczki {EscapeGuide.ModeName}, prób {EscapeGuide.Attempts}, porażek {EscapeGuide.Failures}, dojść {EscapeGuide.Reached}");
    }

    private static void Build()
    {
        R.Clear();
        _grabProbed = false;
        _grabHintAt = -1f;
        bool chain = FullPlayAutopilot.Variant("lancuch");
        bool clocks = !chain && FullPlayAutopilot.Variant("zegary");
        bool shortcut = !chain && (FullPlayAutopilot.Variant("skrot") || FullPlayAutopilot.Variant("korytarz") || clocks);
        _digitalAsked = _f1Asked = false;
        Log("TEST-STEP", $"scena 10: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}, wariant {(clocks ? "zegary (obejścia do pokoju 14, pokój 14 naturalnie, koniec w pokoju 15)" : FullPlayAutopilot.Variant("korytarz") ? "skrót do pokoju 15 (kręty korytarz)" : shortcut ? "skrót do pokoju 18" : "pełny")}");
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.WaitWalk(40f));
        R.Add(R.WaitQuiet(12f));
        R.Add(R.TargetsReport("korytarz"));
        R.Add(R.Do("F1 w korytarzu", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(2f));
        R.AddCritical(R.Pass(WayName, wait: 20f));
        R.AddCritical(R.WaitFor("pokój pętli", () => Targets.PlayerRoom == "pokoj" && GameplayGate.Mode == GameplayMode.Walk, 40f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.TargetsReport("pokój, numer 0"));
        R.Add(LoopStep(shortcut));
        if (clocks) { R.Add(R.Do("koniec wariantu zegary", () => FullPlayAutopilot.Done("wariant zegary: pokój 15"))); return; }
        R.Add(chain ? NaturalEscape() : EscapeSeries());
        R.Add(R.WaitFor("następna scena po rozbiciu okna", () => SceneKind.BuildIndex != SceneKind.EighthLocationIndex || SceneKind.BeyondCoverage, 120f));
    }

    private static PlanRunner.Step _sub;
    private static float _subAt;
    private static bool _digitalAsked, _f1Asked;

    private static PlanRunner.Step LoopStep(bool shortcut)
    {
        int roomAt = -1;
        float roomSince = 0f;
        int bypasses = 0;
        return new PlanRunner.Step
        {
            Name = shortcut ? "pokoje pętli: obejścia do pokoju 18" : "pokoje pętli do pokoju 19",
            Timeout = 2400f,
            Init = () => { _sub = null; roomAt = -1; },
            Run = () =>
            {
                var p = Profile;
                if (p == null) return PlanRunner.St.Running;
                GrabReleaseProbe(p);
                int idx = p.RoomIndex;
                if (idx != roomAt)
                {
                    if (roomAt >= 0) Log("TEST-ROOM", FormattableString.Invariant($"pokój {roomAt} -> {idx} po {Now - roomSince:F0} s"));
                    roomAt = idx;
                    roomSince = Now;
                    _sub = null;
                }
                bool clocks = FullPlayAutopilot.Variant("zegary");
                if (clocks && idx >= 15) { Log("TEST-STEP", $"pokój pętli {idx}: koniec wariantu zegary; obejść testu {bypasses}"); return PlanRunner.St.Done; }
                if (idx >= Location8EscapeData.ChaseRoom) { Log("TEST-STEP", $"pokój pętli {idx}: początek serii ucieczki; obejść testu {bypasses}"); return PlanRunner.St.Done; }
                bool stuck = Now - roomSince > 150f;
                int limit = FullPlayAutopilot.Variant("korytarz") ? 15 : clocks ? 14 : 16;
                if ((shortcut && idx < limit && Now - roomSince > 2.5f && GameplayGate.Mode == GameplayMode.Walk) || stuck)
                {
                    bypasses++;
                    Bypass(p, stuck ? $"pokój {idx} nie poszedł dalej w 150 s" : $"wariant skrótu, pokój {idx}");
                    roomSince = Now;
                    _sub = null;
                    return PlanRunner.St.Running;
                }
                if (_sub != null)
                {
                    PlanRunner.St r;
                    try { r = _sub.Run(); }
                    catch (Exception ex) { Log("TEST-STEP-FAIL", $"{_sub.Name}: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); r = PlanRunner.St.Failed; }
                    if (r == PlanRunner.St.Running && Now - _subAt > _sub.Timeout) { Log("TEST-STEP", $"{_sub.Name}: przekroczony czas {_sub.Timeout:F0} s"); r = PlanRunner.St.Failed; }
                    if (r == PlanRunner.St.Running) return PlanRunner.St.Running;
                    Log("TEST-STEP", $"pokój {idx}: {_sub.Name}: {(r == PlanRunner.St.Done ? "zrobione" : "nie wyszło")}");
                    _sub = null;
                    return PlanRunner.St.Running;
                }
                if (Keys.SyntheticPending > 0 || Locomotion.Active || Interact.Busy || Location8Corridor.Active) return PlanRunner.St.Running;
                if (GameplayGate.Mode != GameplayMode.Walk && !p.Clock.Holding) return PlanRunner.St.Running;
                if (clocks && idx == 14 && !_digitalAsked)
                {
                    _digitalAsked = true;
                    _sub = Seq("End na zegarze cyfrowym", 25f, R.Select("Zegar cyfrowy", wait: 8f, soft: true), R.Do("End", () => R.Press(Keys.ItemDescribe, "End: zegar cyfrowy")), R.Sleep(1.5f));
                    _subAt = Now;
                    Log("TEST-STEP", $"pokój {idx}: {_sub.Name}");
                    try { _sub.Init?.Invoke(); } catch { }
                    return PlanRunner.St.Running;
                }
                if (clocks && idx == 14 && !_f1Asked && p.Clock.RoomSaid != null && !p.Clock.Holding)
                {
                    _f1Asked = true;
                    R.Press(Keys.Info1, "F1 po zatrzymaniu zegarów");
                    return PlanRunner.St.Running;
                }
                var next = Choose(p, idx);
                if (next == null) return PlanRunner.St.Running;
                _sub = next;
                _subAt = Now;
                Log("TEST-STEP", $"pokój {idx}: {next.Name}");
                try { _sub.Init?.Invoke(); } catch { }
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step Choose(Location8Profile p, int idx)
    {
        if (p.Clock.Holding) return ClockStep(p);
        string room = Targets.PlayerRoom;
        var goal = p.GameWay(room);
        if (goal == null) return R.Sleep(1f);
        string key = goal.Key;
        string k = key.Substring(key.LastIndexOf(':') + 1);
        int transits = p.Loop.Transits;
        switch (k)
        {
            case "door":
            case "first":
                return Seq($"przez drzwi ({k})", 60f, R.Pass(WayName, wait: 15f), R.WaitFor("przejście drzwiami", () => p.Loop.Transits > transits || Targets.PlayerRoom != room, 20f, soft: true), R.WaitWalk(15f), R.WaitQuiet(8f));
            case "blood":
            case "batzone":
            case "stopclock":
                return Seq($"wejście w strefę ({k})", 60f, R.Go(WayName, soft: true, wait: 15f), R.WaitFor("strefa zużyta", () => p.GameWay(Targets.PlayerRoom)?.Key != key, 8f, soft: true), R.WaitQuiet(6f));
            case "ceiling":
            case "tv":
            case "scare":
            case "scare_fwd":
                return Seq($"spojrzenie ({k})", 60f, R.Go(WayName, soft: true, wait: 15f), R.WaitFor("gra zaliczyła spojrzenie", () => p.GameWay(Targets.PlayerRoom)?.Key != key, 8f, soft: true), R.WaitQuiet(6f));
            case "clock":
                return Seq("budzik", 60f, R.Pass(WayName, soft: true, wait: 15f), R.WaitFor("budzik w ręce", () => p.Clock.Holding, 8f, soft: true));
            case "curve_in":
                return Seq("wejście do krętego korytarza", 60f, R.Go(WayName, soft: true, wait: 15f), R.WaitFor("prowadzenie osią", () => Location8Corridor.Active, 3f, soft: true), R.WaitFor("koniec prowadzenia osią", () => !Location8Corridor.Active, 160f, soft: true), R.Do("wynik", () => Log("TEST-STEP", $"kręty korytarz: {Location8Corridor.LastEnd}")));
            case "finish":
                return Seq("drzwi na końcu krętego korytarza (Shift z Enter)", 90f, R.Select(WayName, wait: 10f, soft: true), R.WaitWalk(10f), R.Do("Shift z Enter", () => R.Press(Keys.Use, "Shift z Enter: drzwi na końcu", KeyCode.LeftShift)), R.WaitFor("prowadzenie", () => Location8Corridor.Active, 3f, soft: true), R.WaitFor("koniec prowadzenia", () => !Location8Corridor.Active, 60f, soft: true), R.Do("wynik", () => Log("TEST-STEP", $"drzwi na końcu: {Location8Corridor.LastEnd}")), R.WaitFor("przejście drzwiami", () => p.Loop.Transits > transits || p.RoomIndex != idx, 20f, soft: true), R.WaitWalk(15f));
            case "curve":
                if (Location8Corridor.Active) return R.Sleep(1f);
                return Seq("kręty korytarz (Shift z Home)", 170f, R.Select(WayName, wait: 10f, soft: true), R.WaitWalk(10f), R.Do("Shift z Home", () => R.Press(Keys.ItemRead, "Shift z Home: kręty korytarz", KeyCode.LeftShift)), R.WaitFor("prowadzenie osią", () => Location8Corridor.Active, 3f, soft: true), R.WaitFor("koniec prowadzenia osią", () => !Location8Corridor.Active, 160f, soft: true), R.Do("wynik", () => Log("TEST-STEP", $"kręty korytarz: {Location8Corridor.LastEnd}")));
            default:
                return Seq($"użycie ({k})", 60f, R.Pass(WayName, soft: true, wait: 15f), R.WaitFor("zmiana celu", () => p.GameWay(Targets.PlayerRoom)?.Key != key, 10f, soft: true), R.WaitWalk(15f), R.WaitQuiet(6f));
        }
    }

    private static PlanRunner.Step Seq(string name, float timeout, params PlanRunner.Step[] steps)
    {
        int i = 0;
        return new PlanRunner.Step
        {
            Name = name,
            Timeout = timeout,
            Init = () => { i = 0; try { steps[0].Init?.Invoke(); } catch { } _innerAt = Now; },
            Run = () =>
            {
                while (i < steps.Length)
                {
                    var s = steps[i];
                    PlanRunner.St r;
                    try { r = s.Run(); } catch { r = PlanRunner.St.Failed; }
                    if (r == PlanRunner.St.Running && Now - _innerAt > s.Timeout) r = PlanRunner.St.Failed;
                    if (r == PlanRunner.St.Running) return r;
                    if (r == PlanRunner.St.Failed && !s.Soft) { Log("TEST-STEP", $"{name}: krok „{s.Name}” nie wyszedł"); return r; }
                    i++;
                    _innerAt = Now;
                    if (i < steps.Length) { try { steps[i].Init?.Invoke(); } catch { } }
                }
                return PlanRunner.St.Done;
            },
        };
    }

    private static float _innerAt;

    private static bool O7Corridor(Location8Profile p)
    {
        try { var go = p.O.Go("Quest/Quest 7 - MitaTakePlayer/Corridor Curve 1"); return go != null && go.activeInHierarchy; } catch { return false; }
    }

    private static void Bypass(Location8Profile p, string why)
    {
        try
        {
            Locomotion.Stop(null, "test: obejście");
            var w = p.World;
            {
                var oi = p.Oi("Quest/Quest 7 - MitaTakePlayer/RoomFinish/DoorExit/DoorPhysic Exit");
                if (oi != null && O7Corridor(p))
                {
                    try { p.O.Go("Quest/Quest 7 - MitaTakePlayer/RoomFinish")?.SetActive(true); } catch { }
                    if (oi.gameObject.activeInHierarchy) { oi.Click(); Log("TEST-BYPASS", $"{why}: drzwi na końcu krętego korytarza metodą gry"); return; }
                }
            }
            var pm = WorldRefs.PlayerMove;
            pm.moveV = 0;
            pm.TeleportPlayer(new Vector3(-2.3f, 0f, -18.6f), 180f);
            w.CanNext(true);
            w.StartNextRoom();
            pm.TeleportPlayer(new Vector3(-12.30f, 0f, -9.22f), 180f);
            Targets.MarkDirty("test: obejście");
            Log("TEST-BYPASS", $"{why}: przeniesienie przed drzwi wyjścia, CanNext(1), StartNextRoom i do przedsionka; numer teraz {p.RoomIndex}");
        }
        catch (Exception ex) { Log("TEST-BYPASS", $"{why}: wyjątek {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    internal static float ParseHour(string reading)
    {
        if (string.IsNullOrEmpty(reading)) return float.NaN;
        int comma = reading.IndexOf(", minutowa", StringComparison.Ordinal);
        string h = comma > 0 ? reading.Substring(0, comma) : reading;
        var m = Regex.Match(h, @"między (\d+) a (\d+), bliżej (\d+)");
        if (m.Success) { int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value), n = int.Parse(m.Groups[3].Value); return (a % 12) + (n == a ? 0.25f : 0.75f); }
        m = Regex.Match(h, @"w połowie między (\d+) a (\d+)");
        if (m.Success) return int.Parse(m.Groups[1].Value) % 12 + 0.5f;
        m = Regex.Match(h, @"na (\d+)");
        if (m.Success) return int.Parse(m.Groups[1].Value) % 12;
        return float.NaN;
    }

    private static string HourPart(string reading)
    {
        if (reading == null) return null;
        int comma = reading.IndexOf(", minutowa", StringComparison.Ordinal);
        return comma > 0 ? reading.Substring(0, comma) : reading;
    }

    private static PlanRunner.Step ClockStep(Location8Profile p)
    {
        int stage = 0, dir = 1, pulses = 0;
        float at = 0f, before = float.NaN;
        return new PlanRunner.Step
        {
            Name = "budzik: wskazówki według zdań moda",
            Timeout = 150f,
            Init = () => { stage = 0; at = Now; pulses = 0; },
            Run = () =>
            {
                var clock = p.Clock;
                string target = HourPart(clock.RoomSaid), now = HourPart(clock.AlarmSaid);
                if (stage == 0)
                {
                    if (target == null) { if (Now - at > 5f) { Log("TEST-CLOCK", "brak zdania moda o zegarach w pokoju"); return PlanRunner.St.Failed; } return PlanRunner.St.Running; }
                    if (now == null || Now - at < 1.0f) return PlanRunner.St.Running;
                    TestInput.Active = true;
                    Log("TEST-CLOCK", $"cel ze zdania moda: „{target}”; budzik: „{now}”");
                    stage = 1;
                }
                if (stage == 1)
                {
                    if (now == target)
                    {
                        TestInput.Axis("Horizontal", 0f, 0, 0);
                        Log("TEST-CLOCK", $"budzik zgodny ze zdaniem moda o zegarach („{now}”) po {pulses} ruchach; E odkłada");
                        stage = 3; at = Now;
                        return PlanRunner.St.Running;
                    }
                    float tv = ParseHour(target), cv = ParseHour(now);
                    float diff = tv - cv;
                    while (diff > 6f) diff -= 12f;
                    while (diff < -6f) diff += 12f;
                    if (pulses == 0) dir = diff >= 0 ? 1 : -1;
                    before = cv;
                    TestInput.Axis("Horizontal", dir, 0, 0);
                    Log("TEST-SIM", FormattableString.Invariant($"oś Horizontal {dir:+0;-0} (jak {(dir > 0 ? "D" : "A")}), budzik „{now}”, cel „{target}”"));
                    stage = 2; at = Now; pulses++;
                    return PlanRunner.St.Running;
                }
                if (stage == 2)
                {
                    float hold = Math.Abs(ParseHour(target) - ParseHour(now)) > 1.0f ? 0.8f : 0.3f;
                    if (Now - at < hold) return PlanRunner.St.Running;
                    TestInput.Axis("Horizontal", 0f, 0, 0);
                    if (Now - at < hold + 0.7f) return PlanRunner.St.Running;
                    float cv = ParseHour(now), tv = ParseHour(target);
                    if (pulses == 1 && !float.IsNaN(before) && !float.IsNaN(cv))
                    {
                        float moved = cv - before; while (moved > 6f) moved -= 12f; while (moved < -6f) moved += 12f;
                        float want = tv - before; while (want > 6f) want -= 12f; while (want < -6f) want += 12f;
                        if (Math.Abs(moved) > 0.01f && Math.Sign(moved) != Math.Sign(want)) { dir = -dir; Log("TEST-CLOCK", "oś obraca w drugą stronę; zmiana kierunku"); }
                    }
                    if (pulses > 200) { Log("TEST-CLOCK", "za dużo ruchów"); return PlanRunner.St.Failed; }
                    stage = 1;
                    return PlanRunner.St.Running;
                }
                if (stage == 3)
                {
                    if (Now - at < 0.6f) return PlanRunner.St.Running;
                    var h = KeyHintWatcher.VisibleComponent("E");
                    if (h == null) { if (Now - at > 5f) return PlanRunner.St.Failed; return PlanRunner.St.Running; }
                    try { h.KeyDown(); Log("TEST-SIM", "E gry (Interface_KeyHint_Key.KeyDown): odłożenie budzika"); } catch (Exception ex) { ModLog.Call("KeyDown (budzik)", ex); }
                    stage = 4; at = Now;
                    return PlanRunner.St.Running;
                }
                if (Now - at < 3f) return PlanRunner.St.Running;
                TestInput.Active = false;
                try
                {
                    var c = p.O.Comp<Location8_Clock>("Quest/Quest 6 - Clock");
                    float d = c == null ? float.NaN : Math.Abs(c.timeClock - c.timeOtherClock);
                    Log("TEST-CLOCK-RESULT", FormattableString.Invariant($"wyrocznia gry: różnica {d:F3} obrotu (próg 0,03), wygrana według gry {(c != null && c.win)}"));
                }
                catch { }
                return PlanRunner.St.Done;
            },
        };
    }

    private static bool _grabProbed;
    private static float _grabHintAt = -1f;

    private static void GrabReleaseProbe(Location8Profile p)
    {
        if (_grabProbed) return;
        if (EscapeGuide.Active || !p.Grab.Holding) { _grabHintAt = -1f; return; }
        var h = p.Grab.ReleaseHint();
        if (h == null) return;
        if (_grabHintAt < 0f) { _grabHintAt = Now; return; }
        if (Now - _grabHintAt < 0.25f) return;
        _grabProbed = true;
        bool ok = EscapeGuide.PressRelease(h, "test: ta sama droga co w ucieczce");
        Log("TEST-GRAB", FormattableString.Invariant($"naciśnięcie prośby gry o klawisz w chwycie {p.Grab.Count} ({(ok ? "wyszło" : "wyjątek")}) {Now - _grabHintAt:F2} s po jej pojawieniu się"));
    }

    private static PlanRunner.Step NaturalEscape()
    {
        int stage = 0, sit = 0;
        float at = 0f, chaseAt = -1f;
        bool caps = false;
        return new PlanRunner.Step
        {
            Name = "ucieczka jak u Lesa (automat, prawdziwe okno)",
            Timeout = 360f,
            Init = () =>
            {
                stage = 0; sit = 0; at = Now; chaseAt = -1f; caps = false;
                EscapeGuide.TestHoldWindow = null;
                Log("TEST-ESC", "ucieczka jak u Lesa: bez TestHoldWindow, od pasa startu w pokoju 19 przez drzwi do okna i następnej sceny");
            },
            Run = () =>
            {
                var p = Profile;
                if (p == null) return SceneKind.BuildIndex != SceneKind.EighthLocationIndex ? PlanRunner.St.Done : PlanRunner.St.Running;
                int attempt = EscapeGuide.Attempts;
                if (stage == 0)
                {
                    if (attempt > 0) { stage = 1; chaseAt = Now; return PlanRunner.St.Running; }
                    if (Locomotion.Active || Keys.SyntheticPending > 0 || GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                    if (Now - at > 2f && WorldRefs.FeetOrZero.z > -12.6f)
                    {
                        if (WalkNav.Selected?.Name != WayName) SelectWay();
                        R.Press(Keys.ItemRead, "marsz: dalsza droga (pokój 19)", KeyCode.LeftShift);
                        at = Now;
                    }
                    if (Now - at > 120f) { Log("TEST-ESC", "pościg nie ruszył"); return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    float t = Now - chaseAt;
                    var pm = WorldRefs.PlayerMove;
                    if (sit == 0 && t > 2.0f && EscapeGuide.Active) { TestInput.Active = true; TestInput.Hold("Sit", true, 0, 0); sit = 1; Log("TEST-ESC", "lewy Ctrl gry (oś Sit) wciśnięty na 0,3 s w czasie biegu"); }
                    else if (sit == 1 && t > 2.3f) { TestInput.Hold("Sit", false, 0, 0); sit = 2; Log("TEST-ESC", $"lewy Ctrl gry puszczony; kucanie teraz {(pm != null && pm.needSit)}, zdjęć kucania przez automat {EscapeGuide.SitCleared}"); }
                    else if (sit == 2 && t > 5.0f && EscapeGuide.Active) { TestInput.Hold("Sit", true, 0, 0); sit = 3; Log("TEST-ESC", "lewy Ctrl gry (oś Sit) wciśnięty na 1,2 s w czasie biegu"); }
                    else if (sit == 3 && t > 6.2f) { TestInput.Hold("Sit", false, 0, 0); TestInput.Active = false; sit = 4; Log("TEST-ESC", $"lewy Ctrl gry puszczony; kucanie teraz {(pm != null && pm.needSit)}, zdjęć kucania przez automat {EscapeGuide.SitCleared}"); }
                    if (!caps && t > 3.5f && EscapeGuide.Active) { caps = true; Keys.Inject(KeyCode.CapsLock); Log("TEST-ESC", "Caps Lock w czasie biegu (uciszenie mowy)"); }
                    if (EscapeGuide.Reached > 0)
                    {
                        if (sit > 0 && sit < 4) { TestInput.Hold("Sit", false, 0, 0); TestInput.Active = false; }
                        Log("TEST-ESC-RESULT", FormattableString.Invariant($"ucieczka jak u Lesa: okno po {EscapeGuide.LastReachedAt:F2} s, prób {attempt}, porażek {EscapeGuide.Failures}, uwolnień {EscapeGuide.Releases}, najmniejszy odstęp ciała {EscapeGuide.AttemptMinClear:F2} m, zdjęć kucania {EscapeGuide.SitCleared}"));
                        stage = 2;
                        return PlanRunner.St.Running;
                    }
                    if (t > 240f) { Log("TEST-ESC", $"ucieczka trwa ponad 240 s (prób {attempt}, porażek {EscapeGuide.Failures})"); TestInput.Active = false; return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                return PlanRunner.St.Done;
            },
        };
    }

    private static PlanRunner.Step EscapeSeries()
    {
        int stage = 0;
        float at = 0f;
        int reached0 = 0, failures0 = 0, attempts0 = 0;
        bool finalAttempt = false;
        float keysAt = 0f;
        int keyIdx = 0;
        int plannedAttempts = 9;
        var randomKeys = new (KeyCode Key, KeyCode[] Held, string Name)[]
        {
            (KeyCode.PageDown, Array.Empty<KeyCode>(), "Page Down"), (KeyCode.Home, Array.Empty<KeyCode>(), "Home"), (KeyCode.Comma, Array.Empty<KeyCode>(), "przecinek"),
            (KeyCode.End, Array.Empty<KeyCode>(), "End"), (KeyCode.Period, Array.Empty<KeyCode>(), "kropka"), (KeyCode.F1, Array.Empty<KeyCode>(), "F1"),
            (KeyCode.Return, Array.Empty<KeyCode>(), "Enter"), (KeyCode.Z, Array.Empty<KeyCode>(), "Z"), (KeyCode.Slash, Array.Empty<KeyCode>(), "ukośnik"),
            (KeyCode.PageUp, Array.Empty<KeyCode>(), "Page Up"), (KeyCode.G, Array.Empty<KeyCode>(), "G"), (KeyCode.F4, Array.Empty<KeyCode>(), "F4"),
        };
        return new PlanRunner.Step
        {
            Name = "seria ucieczki (automat)",
            Timeout = 900f,
            Init = () =>
            {
                stage = 0; at = Now;
                EscapeGuide.TestHoldWindow = () => !finalAttempt;
                Log("TEST-ESC", "seria ucieczki: okno nie klikane do ostatniej próby (TestHoldWindow)");
            },
            Run = () =>
            {
                var p = Profile;
                if (p == null) return PlanRunner.St.Running;
                int attempt = EscapeGuide.Attempts;
                if (stage == 0)
                {
                    if (attempt > 0) { stage = 1; return PlanRunner.St.Running; }
                    if (Locomotion.Active || Keys.SyntheticPending > 0 || GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                    if (Now - at > 2f && WorldRefs.FeetOrZero.z > -12.6f)
                    {
                        if (WalkNav.Selected?.Name != WayName) SelectWay();
                        R.Press(Keys.ItemRead, "marsz: dalsza droga (pokój 19)", KeyCode.LeftShift);
                        at = Now;
                    }
                    if (Now - at > 120f) { Log("TEST-ESC", "pościg nie ruszył"); return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    if (attempt == 2 && EscapeGuide.Active && Now - keysAt > 0.7f && EscapeGuide.ModeName == "Follow")
                    {
                        keysAt = Now;
                        var k = randomKeys[keyIdx++ % randomKeys.Length];
                        Keys.Inject(k.Key, null, k.Held);
                        Log("TEST-ESC", $"przypadkowy klawisz w czasie ucieczki: {k.Name}");
                    }
                    if (attempt == 6 && EscapeGuide.Active && EscapeGuide.ModeName == "Follow" && attempt != attempts0)
                    {
                        attempts0 = attempt;
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                        Log("TEST-ESC", "próba 6: Shift z Home zaraz po starcie (celowa porażka; automat ma ruszyć sam po powrocie na start)");
                    }
                    if (attempt == 8 && EscapeGuide.Active && p.RoomIndex >= Location8EscapeData.WindowRoom && EscapeGuide.ModeName == "Follow" && attempt != attempts0)
                    {
                        attempts0 = attempt;
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                        Log("TEST-ESC", "próba 8: Shift z Home po przejściu drzwiami (celowa porażka w ostatnim pokoju)");
                    }
                    if (EscapeGuide.Reached > reached0)
                    {
                        reached0 = EscapeGuide.Reached;
                        Log("TEST-ESC-RESULT", FormattableString.Invariant($"próba {attempt}: DOJŚCIE do okna po {EscapeGuide.LastReachedAt:F2} s bez porażki według gry; najmniejszy odstęp ciała {EscapeGuide.AttemptMinClear:F2} m, pokój {p.RoomIndex}"));
                        if (finalAttempt) { stage = 9; at = Now; return PlanRunner.St.Running; }
                        stage = 2; at = Now;
                        return PlanRunner.St.Running;
                    }
                    if (EscapeGuide.Failures > failures0)
                    {
                        failures0 = EscapeGuide.Failures;
                        Log("TEST-ESC-RESULT", $"próba {attempt}: PORAŻKA według gry (pokój {p.RoomIndex}){(attempt == 6 || attempt == 8 ? " — celowa" : string.Empty)}");
                        if (attempt == 8) finalAttempt = true;
                        return PlanRunner.St.Running;
                    }
                    if (Now - at > 240f) { Log("TEST-ESC", $"próba {attempt} trwa ponad 240 s"); return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                if (stage == 2)
                {
                    if (Now - at < 0.8f) return PlanRunner.St.Running;
                    if (attempt >= plannedAttempts) { finalAttempt = true; }
                    var life = p.O.Comp<Location8_SlouchLife>(Location8Profile.SlouchLifePath);
                    try
                    {
                        p.World.TimeRoom(Location8EscapeData.ChaseRoom);
                        life.Restart();
                        Log("TEST-RESET", $"seria ucieczki: TimeRoom({Location8EscapeData.ChaseRoom}) i Restart ścigającego po próbie {attempt}; następna próba {attempt + 1}{(finalAttempt ? " (ostatnia, z prawdziwym oknem)" : string.Empty)}");
                    }
                    catch (Exception ex) { Log("TEST-RESET", $"wyjątek {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return PlanRunner.St.Failed; }
                    stage = 1; at = Now;
                    return PlanRunner.St.Running;
                }
                if (Now - at < 1f) return PlanRunner.St.Running;
                Log("TEST-ESC", $"seria ucieczki skończona: prób {EscapeGuide.Attempts}, dojść {EscapeGuide.Reached}, porażek {EscapeGuide.Failures}, planów {EscapeGuide.Plans}, uwolnień {EscapeGuide.Releases}, największy błąd toru {EscapeGuide.MaxForecastError:F2} m");
                return PlanRunner.St.Done;
            },
        };
    }

    private static void SelectWay()
    {
        Targets.RefreshNow();
        var t = Targets.All.FirstOrDefault(x => x.Name == WayName);
        if (t != null) WalkNav.Select(t);
    }

    private static void CheckClocks(string[] seg, Action<bool, string> C, Func<string, string, string> Tail)
    {
        string Said(string l) { int i = l.IndexOf("] ", l.IndexOf("SAY-TEST", StringComparison.Ordinal) + 8, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i + 2).TrimStart('+', ' '); }
        var end = seg.FirstOrDefault(l => l.Contains(" SAY-TEST ") && l.Contains("Zegar cyfrowy.") && l.Contains("Pokazuje "));
        string shown = end == null ? null : Regex.Match(end, @"Pokazuje ([^.]+)\.").Groups[1].Value.Trim();
        var loop14 = seg.LastOrDefault(l => l.Contains(" LOOP ") && l.Contains("(numer 14, zegar cyfrowy "));
        string game = loop14 == null ? null : Regex.Match(loop14, @"zegar cyfrowy ([^)]+)\)").Groups[1].Value.Trim();
        C(shown != null && game != null && shown == game, $"S10 DIGITAL END: End na zegarze cyfrowym „{shown ?? "brak"}”, gra „{game ?? "brak wiersza LOOP pokoju 14"}”");
        int spinLog = Array.FindIndex(seg, l => l.Contains(" CLOCK ") && l.Contains("zegary wirują:"));
        var spinBeat = seg.FirstOrDefault(l => l.Contains(" BEAT l8.tv_screen:"));
        bool spinBell = seg.Any(l => l.Contains(" SND ") && l.Contains("g=rt.uwaga") && l.Contains("x_id=l8.clocks_spin"));
        double dtSpin = spinLog >= 0 && spinBeat != null ? Secs(spinBeat) - Secs(seg[spinLog]) : -1;
        bool plainScreen = seg.Any(l => l.Contains(" BEAT ") && l.Contains("Na ekranie telewizora zegar."));
        C(spinLog >= 0 && spinBell && spinBeat != null && spinBeat.Contains("wirują") && dtSpin >= 0 && dtSpin <= 0.5 && !plainScreen,
            FormattableString.Invariant($"S10 SPIN: wirowanie według gry {(spinLog >= 0 ? "tak" : "BRAK")}, dzwonek {(spinBell ? "tak" : "BRAK")}, zdanie {(spinBeat != null ? Tail(spinBeat, "l8.tv_screen") : "BRAK")} po {dtSpin:F2} s; osobne zdanie o samym ekranie {(plainScreen ? "TAK (źle)" : "nie")}"));
        int stop = Array.FindIndex(seg, l => l.Contains(" CLOCK ") && l.Contains("zegary stanęły:"));
        bool stopBell = seg.Any(l => l.Contains(" SND ") && l.Contains("g=rt.uwaga") && l.Contains("x_id=l8.clocks_stop"));
        int goal = stop < 0 ? -1 : Array.FindIndex(seg, stop, l => l.Contains(" SAY-TEST [goal]") && l.Contains("Cel:"));
        int upto = goal < 0 ? Math.Min(seg.Length, stop + 400) : goal;
        var firstScene = stop < 0 ? null : seg.Skip(stop).Take(Math.Max(0, upto - stop)).FirstOrDefault(l => l.Contains(" SAY-TEST [scene]"));
        bool arrived = stop >= 0 && seg.Skip(stop).Take(Math.Max(0, upto - stop)).Any(l => l.Contains(" SAY-TEST ") && l.Contains("Jesteś przy"));
        bool light = seg.Any(l => l.Contains(" BEAT l8.light.14"));
        C(stop >= 0 && stopBell && firstScene != null && firstScene.Contains("naraz stanęły") && firstScene.Contains("Zapalają się światła") && !arrived && !light,
            $"S10 STOP: zatrzymanie {(stop >= 0 ? "tak" : "BRAK")}, dzwonek {(stopBell ? "tak" : "BRAK")}, pierwsze zdanie [scene]: {(firstScene != null ? Said(firstScene) : "BRAK")}; „Jesteś przy” przed celem {(arrived ? "TAK (źle)" : "nie")}; osobne zdanie o światłach {(light ? "TAK (źle)" : "nie")}");
        var take = seg.Where(l => l.Contains(" CLOCK mówi: ") && l.Contains("Budzik w ręce:")).ToList();
        C(take.Count == 1 && take[0].Contains("Zegary na ścianach:") && !take[0].Contains("A i D"), $"S10 TAKE: zdań przy wzięciu budzika {take.Count}: {(take.Count > 0 ? Tail(take[0], "mówi:") : "brak")}");
        int f1Key = stop < 0 ? -1 : Array.FindIndex(seg, stop, l => Regex.IsMatch(l, @" KEY-TEST F1\s*$"));
        var f1 = f1Key < 0 ? null : seg.Skip(f1Key).FirstOrDefault(l => l.Contains(" SAY-TEST [f1]"));
        C(f1 != null && f1.Contains("stoją; wszystkie pokazują"), $"S10 F1: {(f1 != null ? Said(f1) : "brak odpowiedzi F1 po zatrzymaniu")}");
        var res = seg.LastOrDefault(l => l.Contains(" TEST-CLOCK-RESULT "));
        C(res != null && res.Contains("wygrana według gry True"), $"S10 CLOCK: {(res != null ? Tail(res, "TEST-CLOCK-RESULT") : "brak wyniku")}");
        int sf = seg.Count(l => l.Contains(" STEP-FAIL "));
        C(sf == 0, $"S10 STEP-FAIL: błędów kroków w scenie {sf}");
    }

    private static double Secs(string l)
    {
        var m = Regex.Match(l, @"^(\d\d):(\d\d):(\d\d)\.(\d\d\d)");
        if (!m.Success) return 0;
        return int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value) + int.Parse(m.Groups[4].Value) / 1000.0;
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        var seg = Location7Solver.LocSegment(all, SceneKind.EighthLocationIndex);
        C(seg.Length > 0, $"S10 ENTRY [10]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        string Tail(string l, string k) { int i = l.IndexOf(k, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        bool chain = FullPlayAutopilot.Variant("lancuch");
        bool shortcut = !chain && (FullPlayAutopilot.Variant("skrot") || FullPlayAutopilot.Variant("korytarz") || FullPlayAutopilot.Variant("zegary"));

        if (FullPlayAutopilot.Variant("korytarz") || !shortcut)
        {
            var cor = seg.Where(l => l.Contains(" CORRIDOR ") && l.Contains("koniec prowadzenia")).Select(l => Tail(l, "koniec prowadzenia")).ToList();
            bool axisEnd = cor.Any(l => l.Contains("koniec osi"));
            bool door = cor.Any(l => l.Contains("przy drzwiach na końcu"));
            bool by15 = seg.Any(l => l.Contains(" TEST-BYPASS ") && l.Contains("pokój 15"));
            C(axisEnd && door && !by15, $"S10 CORRIDOR: koniec osi {(axisEnd ? "tak" : "nie")}, drzwi na końcu {(door ? "tak" : "nie")}, obejście pokoju 15 {(by15 ? "tak" : "nie")}; {string.Join(" | ", cor.Take(4))}");
        }

        var transits = seg.Where(l => l.Contains(" LOOP ") && l.Contains("przejście drzwiami")).ToList();
        var descr = seg.Where(l => l.Contains(" LOOP ") && l.Contains("opis po przejściu")).ToList();
        var bypass = seg.Where(l => l.Contains(" TEST-BYPASS ")).ToList();
        int maxRoom = seg.Select(l => Regex.Match(l, @"TEST-ROOM pokój \d+ -> (\d+)")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max();
        bool clocks = !chain && FullPlayAutopilot.Variant("zegary");
        C(maxRoom >= (clocks ? 15 : Location8EscapeData.ChaseRoom), $"S10 LOOP: najwyższy numer pokoju {maxRoom}, przejść drzwiami {transits.Count}, opisów po przejściu {descr.Count}");
        if (!shortcut) C(bypass.Count == 0, $"S10 BYPASS: obejść testu {bypass.Count}{(bypass.Count > 0 ? ": " + string.Join("; ", bypass.Select(l => Tail(l, "TEST-BYPASS"))) : string.Empty)}");
        int digital = descr.Count(l => { int i = l.IndexOf("): ", StringComparison.Ordinal); return i >= 0 && Regex.IsMatch(l.Substring(i), @"[Zz]egar cyfrowy:? \d"); });
        int digitalSaid = seg.Count(l => l.Contains(" SAY-TEST ") && Regex.IsMatch(l, @"[Zz]egar cyfrowy: \d"));
        C(digital == 0 && digitalSaid == 0, $"S10 DIGITAL: opisów po przejściu z liczbą z zegara cyfrowego {digital} z {descr.Count}, zdań z liczbą {digitalSaid} (oczekiwane 0)");
        if (clocks) CheckClocks(seg, C, Tail);
        if (!shortcut)
        {
            var clk = seg.FirstOrDefault(l => l.Contains(" CLOCK ") && l.Contains("naraz stanęły"));
            int alarms = seg.Count(l => l.Contains(" CLOCK ") && l.Contains("budzik: "));
            var res = seg.LastOrDefault(l => l.Contains(" TEST-CLOCK-RESULT "));
            C(clk != null, $"S10 CLOCK SAY: {(clk != null ? Tail(clk, "mówi:") : "brak zdania o zatrzymanych zegarach")}; odczytów budzika {alarms}");
            C(res != null && res.Contains("wygrana według gry True"), $"S10 CLOCK: {(res != null ? Tail(res, "TEST-CLOCK-RESULT") : "brak wyniku")}");
            int looks = seg.Count(l => l.Contains(" TEST-STEP ") && l.Contains("spojrzenie") && l.Contains("zrobione"));
            C(looks >= 2, $"S10 LOOK: spojrzeń zaliczonych przez grę {looks} (pokój 7 i telewizor)");
            int grabs = seg.Count(l => l.Contains(" GRAB ") && Regex.IsMatch(l, @" GRAB chwyt \d"));
            var gs = seg.Where(l => l.Contains(" GRAB ") && l.Contains("zdanie o chwycie po")).ToList();
            int withKey = gs.Count(l => l.Contains("puszcza"));
            int late = gs.Count(l => { var m = Regex.Match(l, @"po (\d+[.,]\d+) s"); return m.Success && double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture) > 2.05; });
            ModLog.Line("TEST-INFO", $"S10 GRAB: chwytów {grabs}, zdań o chwycie {gs.Count}, z klawiszem {withKey}, wznowień marszu {seg.Count(l => l.Contains(" GRAB ") && l.Contains("wznowienie marszu"))}");
            C(grabs == 0 || (gs.Count >= 1 && withKey >= 1 && late == 0), $"S10 GRAB SAY: chwytów {grabs}, zdań {gs.Count}, z klawiszem {withKey}, po więcej niż 2 s {late}");
            int press = Array.FindIndex(seg, l => l.Contains(" TEST-GRAB ") && l.Contains("naciśnięcie"));
            if (press >= 0)
            {
                int end = Array.FindIndex(seg, press, l => l.Contains(" GRAB ") && l.Contains("koniec chwytu"));
                double dt = end >= 0 ? Secs(seg[end]) - Secs(seg[press]) : -1;
                C(end >= 0 && dt >= 0 && dt < 1.0, FormattableString.Invariant($"S10 GRAB RELEASE: koniec chwytu {(end >= 0 ? $"{dt:F2} s" : "BRAK")} po naciśnięciu prośby gry (gra puszcza sama po około 3 s)"));
            }
            else if (chain) C(false, "S10 GRAB RELEASE: w teście nie było chwytu z prośbą gry poza ucieczką");
            var beatIds = new[] { "l8.nosave:", "l8.dark.", "l8.flashlight.", "l8.ceiling_gone:", "l8.bat_fall:", "l8.kick.1:", "l8.kick.2:", "l8.kick.3:", "l8.tv_on.", "l8.tv_screen:", "l8.corridor:", "l8.help:", "l8.back:" };
            var missing = beatIds.Where(id => !seg.Any(l => l.Contains(" BEAT " + id))).ToList();
            C(missing.Count == 0, $"S10 BEATS: opisów zdarzeń {beatIds.Length - missing.Count} z {beatIds.Length}{(missing.Count > 0 ? "; brak: " + string.Join(", ", missing) : string.Empty)}");
        }
        C(seg.Count(l => l.Contains(" ITEM-UNNAMED ")) == 0, $"S10 NAMES: rzeczy przy sobie bez nazwy {seg.Count(l => l.Contains(" ITEM-UNNAMED "))}");
        if (clocks) return;
        if (chain)
        {
            var res = seg.LastOrDefault(l => l.Contains(" TEST-ESC-RESULT ") && l.Contains("jak u Lesa"));
            int fails = seg.Count(l => l.Contains(" SEQ-ESC ") && l.Contains("PORAŻKA"));
            bool clicked = seg.Any(l => l.Contains(" SEQ-ESC ") && l.Contains("okno kliknięte"));
            bool next = Location7Solver.LocSegment(all, SceneKind.NinthLocationIndex).Length > 0;
            C(res != null && fails == 0 && clicked && next, $"S10 ESC NATURAL: {(res != null ? Tail(res, "ucieczka") : "brak wyniku")}; porażek według gry {fails}; okno {(clicked ? "kliknięte" : "NIE")}; następna scena {(next ? "wczytana" : "NIE")}");
            C(seg.Any(l => l.Contains(" BEAT l8.window:")), "S10 WINDOW BEAT: opis przy oknie");
            var sitLines = seg.Where(l => l.Contains(" TEST-ESC ") && l.Contains("kucanie teraz")).Select(l => Tail(l, "kucanie")).ToList();
            ModLog.Line("TEST-INFO", "S10 ESC CTRL: " + (sitLines.Count > 0 ? string.Join(" | ", sitLines) : "brak"));
            var run0 = seg.LastOrDefault(l => l.Contains(" SEQ-ESC ") && l.Contains("zmierzony bieg"));
            ModLog.Line("TEST-INFO", "S10 ESC BIEG: " + (run0 != null ? Tail(run0, "SEQ-ESC") : "brak pomiaru"));
            int escSay = seg.Count(l => l.Contains(" SAY-TEST ") && (l.Contains("[esc-auto]") || l.Contains("[hint]") || l.Contains("[mode]") || l.Contains("[goal]")));
            ModLog.Line("TEST-INFO", $"S10 ESC MOWA: zdań automatu, próśb, trybu i celów w scenie {escSay}");
            int stepFail0 = seg.Count(l => l.Contains(" STEP-FAIL "));
            C(stepFail0 == 0, $"S10 STEP-FAIL: błędów kroków w scenie {stepFail0}");
            return;
        }
        var results = seg.Where(l => l.Contains(" TEST-ESC-RESULT ")).ToList();
        int streak = 0, best = 0;
        foreach (var l in results)
        {
            if (l.Contains("DOJŚCIE")) { streak++; best = Math.Max(best, streak); }
            else streak = 0;
        }
        C(best >= 5, $"S10 ESC STREAK: najdłuższa seria dojść bez porażki według gry {best} (wymagane 5); wyników {results.Count}");
        var r2 = results.FirstOrDefault(l => l.Contains("próba 2:"));
        C(r2 != null && r2.Contains("DOJŚCIE") && seg.Count(l => l.Contains("przypadkowy klawisz w czasie ucieczki")) >= 3, $"S10 ESC KEYS: próba z przypadkowymi klawiszami: {(r2 != null ? Tail(r2, "próba 2:") : "brak")}");
        var r6 = results.FirstOrDefault(l => l.Contains("próba 6:"));
        var r7 = results.FirstOrDefault(l => l.Contains("próba 7:"));
        C(r6 != null && r6.Contains("PORAŻKA") && r7 != null && r7.Contains("DOJŚCIE"), $"S10 ESC AFTER FAIL: celowa porażka {(r6 != null ? "jest" : "brak")}, następna próba {(r7 != null ? Tail(r7, "próba 7:") : "brak")}");
        var r9 = results.FirstOrDefault(l => l.Contains("próba 9:"));
        C(r9 != null && r9.Contains("DOJŚCIE") && r9.Contains("pokój 20"), $"S10 ESC ROOM20: próba po porażce w ostatnim pokoju: {(r9 != null ? Tail(r9, "próba 9:") : "brak")}");
        var err = seg.LastOrDefault(l => l.Contains(" TEST-ESC ") && l.Contains("seria ucieczki skończona"));
        ModLog.Line("TEST-INFO", "S10 ESC: " + (err != null ? Tail(err, "seria") : "brak podsumowania serii"));
        var speed = seg.LastOrDefault(l => l.Contains(" SEQ-ESC ") && l.Contains("zmierzony bieg"));
        ModLog.Line("TEST-INFO", "S10 ESC BIEG: " + (speed != null ? Tail(speed, "SEQ-ESC") : "brak pomiaru"));
        var arrive = seg.Where(l => l.Contains(" SEQ-ESC ") && l.Contains("po animacji drzwi")).Take(3).ToList();
        foreach (var a in arrive) ModLog.Line("TEST-INFO", "S10 ESC DRZWI: " + Tail(a, "po animacji"));
        int stepFail = seg.Count(l => l.Contains(" STEP-FAIL "));
        C(stepFail == 0, $"S10 STEP-FAIL: błędów kroków w scenie {stepFail}");
    }
}
#endif
