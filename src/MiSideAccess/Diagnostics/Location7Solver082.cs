#if FULL
using System.Globalization;
using System.Text.RegularExpressions;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes.Location7;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static partial class Location7Solver
{
    private static readonly Vector3 MazeExitApproach = new(-7.63f, 1.0f, -16.28f);
    private static readonly Vector3 HallDoorApproach = new(-12.82f, 0f, 11.76f);
    private static string WayName => Strings.T("way.name");

    private static void Build082()
    {
        R.Clear();
        bool herdOnly = FullPlayAutopilot.Variant("zaganianie");
        bool mazeOnly = FullPlayAutopilot.Variant("labirynt");
        bool chain = SceneKind.Entry == LocationEntry.Chain;
        Log("TEST-STEP", $"scena 9: wariant 0.8.2 ({(herdOnly ? "zaganianie" : mazeOnly ? "labirynt" : "pełny")}); wejście {(chain ? "łańcuch" : "menu")}");

        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.WaitFor("tryb chodzenia", () => GameplayGate.Mode == GameplayMode.Walk, 60f, soft: true));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.WaitFor("cel 1", () => Hint() == 1, 30f, soft: true));
        R.Add(R.WaitQuiet(8f));
        R.AddCritical(R.Pass("Drzwi do " + S("room.salon.gen")));
        R.Add(R.WaitWalk(10f));
        R.AddCritical(R.Pass(S("t.window"), wait: 15f));
        R.AddCritical(R.WaitFor("pokój za oknem", () => GameplayGate.Mode == GameplayMode.Walk && Targets.PlayerRoom == "telewizor", 40f));
        R.Add(R.WaitQuiet(10f));
        R.AddCritical(R.Pass("Drzwi do " + S("room.korytarze.gen")));
        R.Add(R.WaitWalk(10f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("korytarze, wejście"));

        if (herdOnly) R.Add(WayStep(1, "korytarze", pass: true, reset: null));
        else
        {
            R.Add(WayStep(1, "korytarze", pass: false, reset: null));
            R.Add(WayStep(2, "korytarze", pass: false, reset: (new Vector3(-9.4f, -1.34f, -3.62f), 270f, "dolny korytarz")));
            R.Add(R.Do("zdanie przy utknięciu w korytarzach", () =>
            {
                var f = WorldRefs.FeetOrZero;
                Log("TEST-STUCK-TEXT", $"korytarze: ograniczone prowadzenie {(Junctions.Active ? "tak" : "nie")}, TeleportWhereLimited {(Config.Settings.TeleportWhereLimited.Value ? "włączone" : "wyłączone")}, pokój {Targets.PlayerRoom}: {Locomotion.StuckTextForTest(f)}");
            }));
            R.Add(WayStep(3, "korytarze", pass: true, reset: (new Vector3(1.8f, 1.0f, -11.5f), 0f, "korytarz po drugiej stronie przejść")));
        }
        R.Add(FallbackStep("korytarze", () => Targets.PlayerRoom == "korytarze", () =>
        {
            TestTeleport(new Vector3(-7.6f, 1.0f, -16.2f), 180f, "obejście testu: przed drzwi wyjścia");
            Log("TEST-BYPASS", "korytarze: dalsza droga nie doprowadziła; przeniesienie testu przed drzwi wyjścia");
        }, R.Pass("Drzwi do " + S("room.dlugi.gen"), wait: 15f)));
        R.AddCritical(R.WaitFor("długi korytarz", () => Targets.PlayerRoom == "dlugi", 30f));
        R.Add(R.WaitWalk(10f));
        R.Add(R.TargetsReport("długi korytarz"));
        if (mazeOnly)
        {
            R.Add(R.Sleep(2f));
            R.Add(R.Do("koniec", () => FullPlayAutopilot.Done("koniec testu 0.8.2 (labirynt)")));
            return;
        }
        R.AddCritical(R.Pass("Drzwi do " + S("room.kartony.gen"), wait: 20f));
        R.Add(R.WaitWalk(10f));

        R.AddCritical(R.Use(S("oi.box"), wait: 20f));
        R.AddCritical(R.WaitFor("ludziki w pokoju", () => (Profile?.Herd.Smalls().Count ?? 0) > 0, 30f));
        R.Add(HerdAutoStep(1));
        R.Add(R.WaitQuiet(6f));
        R.Add(HerdAutoStep(2));
        if (herdOnly)
        {
            R.Add(R.Sleep(2f));
            R.Add(R.Do("koniec", () => FullPlayAutopilot.Done("koniec testu 0.8.2 (zaganianie)")));
            return;
        }
        R.Add(R.WaitQuiet(8f));
        R.AddCritical(R.Pass("Drzwi do " + S("room.waski.gen"), wait: 20f));
        R.Add(R.WaitWalk(10f));
        R.Add(WayNarrowStep());
        R.Add(FallbackStep("waski", () => !(Profile?.QZoneUsed(1, "AnimationPlayer Ladder") ?? true), () => Log("TEST-BYPASS", "wąski korytarz: dalej marszami z 0.8.0"), NarrowStep()));
        R.Add(FallbackStep("drabina", () => !(Profile?.QZoneUsed(1, "AnimationPlayer Ladder") ?? true), () => { }, R.Pass(S("t.ladder"), wait: 15f)));
        R.AddCritical(R.WaitFor("hala po drabinie", () => GameplayGate.Mode == GameplayMode.Walk && Targets.PlayerRoom == "hala", 60f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.TargetsReport("hala"));

        R.Add(WayStep(1, "hala", pass: false, reset: null));
        R.Add(HallLoopStep(north: true));
        R.Add(WayStep(2, "hala", pass: false, reset: null));
        R.Add(HallLoopStep(north: false));
        R.Add(WayStep(3, "hala", pass: true, reset: null));
        R.Add(FallbackStep("hala", () => !((Profile?.QZoneUsed(1, "TriggerEnterRoom") ?? false) || (Profile?.QActive(2) ?? false)), () => Log("TEST-BYPASS", "hala: dalej przejściem przez drzwi z listy"), R.Pass(S("t.door_room"), wait: 20f)));
        R.AddCritical(R.WaitFor("strefa za drzwiami", () => (Profile?.QZoneUsed(1, "TriggerEnterRoom") ?? false) || (Profile?.QActive(2) ?? false), 20f));
        R.Add(R.Sleep(3f));
        R.Add(R.Do("koniec", () => FullPlayAutopilot.Done("koniec testu 0.8.2: koniec pierwszej części sceny 9")));
    }

    private static PlanRunner.Step FallbackStep(string where, Func<bool> needed, Action before, PlanRunner.Step inner)
    {
        bool run = false;
        return new PlanRunner.Step
        {
            Name = "obejście testu, gdy trzeba: " + where,
            Timeout = 150f,
            Soft = true,
            Init = () =>
            {
                run = false;
                try { run = needed(); } catch { run = false; }
                if (!run) return;
                before();
                inner.Init();
            },
            Run = () => run ? inner.Run() : PlanRunner.St.Done,
        };
    }

    private static float FlatD(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static void TestTeleport(Vector3 dest, float yaw, string why)
    {
        Locomotion.Stop(null, "test: " + why);
        var pm = WorldRefs.PlayerMove;
        try { pm.moveV = 0; pm.moveH = 0; pm.TeleportPlayer(dest, yaw); }
        catch (Exception ex) { ModLog.Call("TeleportPlayer (TEST-RESET)", ex); }
        Targets.MarkDirty("test: przeniesienie");
        Log("TEST-RESET", $"{why}: {Fmt(dest)}, kurs {yaw:F0}");
    }

    private static PlanRunner.Step WayStep(int n, string where, bool pass, (Vector3 P, float Yaw, string Name)? reset)
    {
        int stage = 0;
        float at = 0f, t0 = 0f;
        int serial0 = 0;
        return new PlanRunner.Step
        {
            Name = $"dalsza droga: {where}, próba {n}{(reset.HasValue ? ", z miejsca: " + reset.Value.Name : string.Empty)}{(pass ? ", przez drzwi" : string.Empty)}",
            Timeout = 300f,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                if (stage == 0)
                {
                    if (Locomotion.Active) return PlanRunner.St.Running;
                    if (reset.HasValue) TestTeleport(reset.Value.P, reset.Value.Yaw, $"{where}, przed próbą {n}");
                    stage = 1; at = Now;
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    if (Now - at < 2.0f || GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                    Targets.RefreshNow();
                    var t = Targets.All.FirstOrDefault(x => x.Name == WayName);
                    if (t == null)
                    {
                        if (Now - at < 15f) return PlanRunner.St.Running;
                        Log("WAY-RESULT", $"{where} próba {n}: NIEUDANA; brak celu „{WayName}” na liście (pokój {Targets.PlayerRoom}, stopy {Fmt(WorldRefs.FeetOrZero)})");
                        return PlanRunner.St.Failed;
                    }
                    WalkNav.Select(t);
                    Log("WAY-TEST", $"{where} próba {n}: {WalkNav.ReadText(t)} | {WalkNav.DescribeText(t)} | stopy {Fmt(WorldRefs.FeetOrZero)}");
                    t0 = Now;
                    serial0 = Relocations.Serial;
                    R.Press(pass ? Keys.Use : Keys.ItemRead, (pass ? "przejście: " : "marsz: ") + t.Name, KeyCode.LeftShift);
                    stage = 2; at = Now;
                    return PlanRunner.St.Running;
                }
                if (Locomotion.Active || Now - at < 0.8f) return PlanRunner.St.Running;
                string res = Locomotion.LastResult ?? "-";
                var f = WorldRefs.FeetOrZero;
                int crossed = Relocations.Serial - serial0;
                bool ok;
                string judge;
                if (where == "korytarze")
                {
                    if (pass)
                    {
                        bool dlugi = Targets.PlayerRoom == "dlugi";
                        bool roomOn = false;
                        try { roomOn = Profile?.Back("Room OtherPerson")?.gameObject.activeInHierarchy ?? false; } catch { }
                        ok = dlugi && roomOn;
                        judge = $"pokój gracza {Targets.PlayerRoom}, dalsze pomieszczenie {(roomOn ? "włączone przez grę" : "wyłączone")}";
                    }
                    else
                    {
                        float d = FlatD(f, MazeExitApproach);
                        ok = res == "arrived" && d < 0.6f && Mathf.Abs(f.y - 1f) < 0.5f;
                        judge = $"{d:F2} m od miejsca przed drzwiami wyjścia";
                    }
                }
                else
                {
                    if (pass)
                    {
                        ok = (Profile?.QZoneUsed(1, "TriggerEnterRoom") ?? false) || (Profile?.QActive(2) ?? false);
                        judge = $"strefa gry za drzwiami {(ok ? "użyta" : "nieużyta")}, pokój {Targets.PlayerRoom}";
                    }
                    else
                    {
                        float d = FlatD(f, HallDoorApproach);
                        ok = res == "arrived" && d < 0.6f && Mathf.Abs(f.y) < 0.5f;
                        judge = $"{d:F2} m od miejsca przed drzwiami w ścianie";
                    }
                }
                Log("WAY-RESULT", FormattableString.Invariant($"{where} próba {n}: {(ok ? "DOJŚCIE" : "NIEUDANA")}; {judge}; wynik marszu {res}, {Now - t0:F1} s, przeniesień przez strefy gry {crossed}, stopy {Fmt(f)}"));
                return ok ? PlanRunner.St.Done : PlanRunner.St.Failed;
            },
        };
    }

    private static PlanRunner.Step WayNarrowStep()
    {
        int stage = 0;
        float at = 0f, t0 = 0f;
        int serial0 = 0;
        return new PlanRunner.Step
        {
            Name = "dalsza droga: wąski korytarz do drabiny",
            Timeout = 120f,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                if (stage == 0)
                {
                    if (Now - at < 1.5f || GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                    Targets.RefreshNow();
                    var t = Targets.All.FirstOrDefault(x => x.Name == WayName);
                    if (t == null)
                    {
                        if (Now - at < 15f) return PlanRunner.St.Running;
                        Log("WAY-RESULT", $"waski próba 1: NIEUDANA; brak celu „{WayName}” (pokój {Targets.PlayerRoom})");
                        return PlanRunner.St.Failed;
                    }
                    WalkNav.Select(t);
                    Log("WAY-TEST", $"waski próba 1: {WalkNav.ReadText(t)} | {WalkNav.DescribeText(t)} | stopy {Fmt(WorldRefs.FeetOrZero)}");
                    t0 = Now;
                    serial0 = Relocations.Serial;
                    R.Press(Keys.ItemRead, "marsz: " + t.Name, KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return PlanRunner.St.Running;
                }
                bool used = Profile?.QZoneUsed(1, "AnimationPlayer Ladder") ?? false;
                if (used || GameplayGate.Mode != GameplayMode.Walk && Now - at > 1f)
                {
                    Log("WAY-RESULT", FormattableString.Invariant($"waski próba 1: {(used ? "DOJŚCIE" : "NIEUDANA")}; strefa gry przy drabinie {(used ? "użyta" : "nieużyta")}, wynik marszu {Locomotion.LastResult ?? "-"}, {Now - t0:F1} s, przeniesień przez strefy gry {Relocations.Serial - serial0}"));
                    return used ? PlanRunner.St.Done : PlanRunner.St.Failed;
                }
                if (!Locomotion.Active && Now - at > 1f)
                {
                    Log("WAY-RESULT", FormattableString.Invariant($"waski próba 1: NIEUDANA; marsz skończony ({Locomotion.LastResult ?? "-"}) bez strefy, stopy {Fmt(WorldRefs.FeetOrZero)}, {Now - t0:F1} s"));
                    return PlanRunner.St.Failed;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static readonly Vector3 HallLoopStart = new(-8.86f, 1.0f, 12.4f);

    private static PlanRunner.Step HallLoopStep(bool north)
    {
        int stage = 0;
        float at = 0f;
        int serial0 = 0;
        string dir = north ? "północ" : "południe";
        return new PlanRunner.Step
        {
            Name = $"hala: pętla na {dir} (gracz sam)",
            Timeout = 30f,
            Soft = true,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                if (stage == 0)
                {
                    if (Locomotion.Active || GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                    TestTeleport(HallLoopStart, north ? 0f : 180f, $"hala, przed pętlą na {dir}: środek hali");
                    stage = 1; at = Now;
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    if (Now - at < 1.0f) return PlanRunner.St.Running;
                    var f = WorldRefs.FeetOrZero;
                    Look.AimAt(f + new Vector3(0f, 1.6f, north ? 5f : -5f));
                    serial0 = Relocations.Serial;
                    stage = 2; at = Now;
                    return PlanRunner.St.Running;
                }
                if (stage == 2)
                {
                    if (Now - at < 0.6f) return PlanRunner.St.Running;
                    TestInput.Active = true;
                    TestInput.Axis("Vertical", 1f, ModLog.LineNo, 0);
                    stage = 3; at = Now;
                    return PlanRunner.St.Running;
                }
                if (stage == 3)
                {
                    if (Relocations.Serial != serial0) { stage = 4; at = Now; }
                    else if (Now - at > 8f) { stage = 5; at = Now; }
                    return PlanRunner.St.Running;
                }
                if (stage == 4)
                {
                    if (Now - at < 0.6f) return PlanRunner.St.Running;
                    stage = 5; at = Now;
                }
                if (stage == 5)
                {
                    TestInput.ReleaseAll(ModLog.LineNo, 0);
                    TestInput.Active = false;
                    string zone = Relocations.Serial != serial0 ? Relocations.Last?.Name ?? "-" : "-";
                    Log("TEST-STEP", $"hala: pętla na {dir}: przeniesień przez strefy gry {Relocations.Serial - serial0} (strefa {zone}), stopy {Fmt(WorldRefs.FeetOrZero)}");
                    stage = 6; at = Now;
                    return PlanRunner.St.Running;
                }
                if (stage == 6 && Now - at > 1.0f) return PlanRunner.St.Done;
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step HerdAutoStep(int round)
    {
        float t0 = 0f, at = 0f;
        int need = round == 1 ? 3 : 6;
        bool resultLogged = false;
        float unavailSince = -1f;
        return new PlanRunner.Step
        {
            Name = $"zaganianie automatem, runda {round}",
            Timeout = round == 1 ? 420f : 300f,
            Soft = round == 2,
            Init = () =>
            {
                t0 = Now; at = Now; resultLogged = false; unavailSince = -1f;
                if (round == 1) _herdVar = 0;
                _herdOn = true;
                _herdAt = Now;
                _herdLast = -1;
                if (round == 2) HerdGuide.TestRestart(6);
            },
            Run = () =>
            {
                int n = Profile?.Herd.Count ?? -1;
                bool unlocked = false;
                try { var d = Profile?.DoorComp(Location7Profile.LockedDoor); unlocked = d != null && !d.lockDoor; } catch { }
                if (n >= need)
                {
                    if (!resultLogged)
                    {
                        resultLogged = true;
                        ReleaseHerdInput();
                        string lockState = round == 1 ? $", zamek {(unlocked ? "puścił" : "trzyma")}" : " (runda testowa; zamek otwarty od rundy 1)";
                        Log("HERD-RESULT", FormattableString.Invariant($"runda {round}: licznik {n} po {Now - t0:F0} s{lockState}; automat: zmian postaci {HerdGuide.Switches}, martwych punktów {HerdGuide.DeadPoints}"));
                        at = Now;
                    }
                    if (Now - at < 2f) return PlanRunner.St.Running;
                    _herdOn = false;
                    return PlanRunner.St.Done;
                }
                if (round == 1 && Now - t0 > 400f)
                {
                    ReleaseHerdInput();
                    Log("HERD-RESULT", FormattableString.Invariant($"runda 1: BEZ kompletu w 400 s (licznik {n}); automat: zmian postaci {HerdGuide.Switches}, martwych punktów {HerdGuide.DeadPoints}"));
                    try
                    {
                        var door = Profile?.Herd.Door;
                        for (int i = Math.Max(0, n); i < 3 && door != null; i++) door.ChibiReady();
                        Log("TEST-BYPASS", $"zaganianie: metoda gry zaliczyła brakujące do trzech (licznik {Profile?.Herd.Count})");
                    }
                    catch (Exception ex) { ModLog.Call("ChibiReady (TEST-BYPASS)", ex); }
                    _herdOn = false;
                    return PlanRunner.St.Failed;
                }
                if (round == 2 && Now - t0 > 290f)
                {
                    Log("HERD-RESULT", FormattableString.Invariant($"runda 2: BEZ kompletu w 290 s (licznik {n}); automat: zmian postaci {HerdGuide.Switches}, martwych punktów {HerdGuide.DeadPoints}"));
                    _herdOn = false;
                    return PlanRunner.St.Failed;
                }
                if (HerdGuide.Available) unavailSince = -1f;
                else if (unavailSince < 0f) unavailSince = Now;
                if (round == 2 && Now - t0 > 3f && unavailSince > 0f && Now - unavailSince > 8f)
                {
                    Log("HERD-RESULT", FormattableString.Invariant($"runda 2: automat skończył bez kompletu (licznik {n}); postaci do zagnania brak albo poza pomieszczeniem, {Now - t0:F0} s"));
                    _herdOn = false;
                    return PlanRunner.St.Failed;
                }
                float since = Now - t0;
                if (_herdVar == 0 && HerdGuide.Active && since > 3f && HerdGuide.Available)
                {
                    R.Press(Keys.ItemRead, "Shift z Home: automat stop", KeyCode.LeftShift);
                    _herdVar = 1; _herdVarAt = Now;
                }
                else if (_herdVar == 1 && Now - _herdVarAt > 3f)
                {
                    Log("TEST-HERD", $"3 s po Shift z Home: automat {(HerdGuide.Active ? "WŁĄCZONY" : "zatrzymany")}");
                    if (HerdGuide.Available) R.Press(Keys.ItemRead, "Shift z Home: automat start", KeyCode.LeftShift);
                    _herdVar = 2; _herdVarAt = Now;
                }
                else if (_herdVar == 2 && Now - _herdVarAt > 1.5f)
                {
                    Log("TEST-HERD", $"po drugim Shift z Home: automat {(HerdGuide.Active ? "zagania" : "WYŁĄCZONY")}");
                    R.Press(Keys.Info4, "F4");
                    _herdVar = 3; _herdVarAt = Now;
                }
                else if (_herdVar == 3 && Now - _herdVarAt > 2f && HerdGuide.Active)
                {
                    TestInput.Active = true;
                    _herdVar = 4; _herdVarAt = Now;
                    Log("TEST-HERD", "przypadkowe klawisze ruchu przez 4 s");
                }
                else if (_herdVar == 4)
                {
                    float sv = Now - _herdVarAt;
                    if (sv > 4f || !HerdGuide.Available)
                    {
                        ReleaseHerdInput();
                        Log("TEST-HERD", $"koniec przypadkowych klawiszy po {sv:F1} s; automat {(HerdGuide.Active ? "dalej zagania" : HerdGuide.Available ? "WYŁĄCZONY" : "skończył zaganianie")}");
                        _herdVar = 5;
                    }
                    else
                    {
                        float phase = sv % 1.0f;
                        int which = (int)(sv / 1.0f) % 4;
                        bool held = phase < 0.35f;
                        string axis = which % 2 == 0 ? "Vertical" : "Horizontal";
                        float val = which switch { 0 => 1f, 1 => -1f, 2 => -1f, _ => 1f };
                        TestInput.Axis("Vertical", held && axis == "Vertical" ? val : 0f, ModLog.LineNo, 0);
                        TestInput.Axis("Horizontal", held && axis == "Horizontal" ? val : 0f, ModLog.LineNo, 0);
                    }
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static int _herdVar;
    private static float _herdVarAt;

    private static void ReleaseHerdInput()
    {
        try { TestInput.ReleaseAll(ModLog.LineNo, 0); TestInput.Active = false; } catch { }
    }

    private static void Check082(string[] seg, Action<bool, string> C)
    {
        bool herdOnly = seg.Any(l => l.Contains("scena 9: wariant 0.8.2 (zaganianie)"));
        bool mazeOnly = seg.Any(l => l.Contains("scena 9: wariant 0.8.2 (labirynt)"));
        string T(string l, string k) { int i = l.IndexOf(k, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        var way = seg.Where(l => l.Contains(" WAY-RESULT ")).ToList();
        var maze = way.Where(l => l.Contains("WAY-RESULT korytarze")).ToList();
        int mazeOk = maze.Count(l => l.Contains(": DOJŚCIE;"));
        int mazeNeed = herdOnly ? 1 : 3;
        C(maze.Count >= mazeNeed && mazeOk == maze.Count, $"S9 WAY KORYTARZE: prób {maze.Count}, z dojściem według stanu gry {mazeOk}: {string.Join(" | ", maze.Select(l => T(l, "korytarze")))}");
        var mazePass = maze.LastOrDefault();
        C(mazePass != null && mazePass.Contains("dalsze pomieszczenie włączone przez grę"), "S9 WAY DALEJ: po ostatniej próbie gracz w dalszym pomieszczeniu, które gra włączyła drzwiami");
        int portalMap = seg.Count(l => l.Contains(" PORTAL-MAP dalsza droga: przejście na trasie"));
        int portalOff = seg.Count(l => l.Contains(" PORTAL-MAP dalsza droga: przejście poza trasą"));
        int through = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("Przechodzisz przejściem."));
        C(portalMap >= (mazeOnly ? 5 : herdOnly ? 2 : 6) && through == portalMap + portalOff, $"S9 WAY PRZEJŚCIA: przejść na trasie {portalMap}, poza trasą {portalOff}, zdań „Przechodzisz przejściem.” {through}");
        int noRoute = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains(Strings.T("way.no_route")));
        C(noRoute == 0, $"S9 WAY BEZ DROGI: zdań „{Strings.T("way.no_route")}” {noRoute}");
        int stuckWay = seg.Count(l => l.Contains(" WALK-STUCK ") && l.Contains(WayName));
        ModLog.Line("TEST-INFO", $"S9 WAY UTKNIĘCIA: wierszy WALK-STUCK w marszach „{WayName}” {stuckWay}");
        if (!herdOnly)
        {
            var st = seg.FirstOrDefault(l => l.Contains(" TEST-STUCK-TEXT "));
            C(st != null && st.Contains("ograniczone prowadzenie tak") && st.Contains("TeleportWhereLimited wyłączone") && !st.Contains("lewy Alt"),
                $"S9 STUCK-TEXT: {(st == null ? "brak próby" : T(st, "korytarze"))}");
        }
        int iMaze = Array.FindIndex(seg, l => l.Contains("TEST-STEP") && l.Contains("cele: korytarze, wejście"));
        int iLong = Array.FindIndex(seg, l => l.Contains("TEST-STEP") && l.Contains("cele: długi korytarz"));
        if (iMaze >= 0)
        {
            int to = iLong > iMaze ? iLong : seg.Length;
            int altSay = 0;
            for (int i = iMaze; i < to; i++) if (seg[i].Contains(" SAY-TEST ") && seg[i].Contains("lewy Alt z Home")) altSay++;
            C(altSay == 0, $"S9 STUCK-SAY: zdań z „lewy Alt z Home” w korytarzach {altSay}");
        }
        int teleports = seg.Count(l => l.Contains(" TELEPORT ") && !l.Contains("TEST"));
        int nudges = seg.Count(l => l.Contains(" WALK-NUDGE "));
        C(teleports == 0, $"S9 TELEPORT: teleport awaryjny moda użyty {teleports} razy; przesunięć przy utknięciu (WALK-NUDGE) {nudges}");
        if (mazeOnly) return;
        if (!herdOnly)
        {
            var narrow = way.FirstOrDefault(l => l.Contains("WAY-RESULT waski"));
            C(narrow != null && narrow.Contains(": DOJŚCIE;"), $"S9 WAY WĄSKI: {(narrow == null ? "brak" : T(narrow, "waski"))}");
            var hall = way.Where(l => l.Contains("WAY-RESULT hala")).ToList();
            int hallOk = hall.Count(l => l.Contains(": DOJŚCIE;"));
            C(hall.Count >= 3 && hallOk == hall.Count, $"S9 WAY HALA: prób {hall.Count}, z dojściem {hallOk}: {string.Join(" | ", hall.Select(l => T(l, "hala")))}");
            var loops = seg.Where(l => l.Contains(" TEST-STEP hala: pętla na")).Select(l => Regex.Match(l, @"przeniesień przez strefy gry (\d+)")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).ToList();
            C(loops.Count >= 2 && loops.All(x => x >= 1), $"S9 WAY HALA PĘTLA: przeniesień strefą pętli przed próbami 2 i 3: {(loops.Count == 0 ? "brak kroków" : string.Join(", ", loops))}");
            var hallStarts = seg.Where(l => l.Contains(" WAY-TEST hala próba ")).Select(l => Regex.Match(l, @"stąd ([\d,]+) metr")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
            ModLog.Line("TEST-INFO", $"S9 WAY HALA ODLEGŁOŚCI: {string.Join("; ", hallStarts)} m");
        }

        var r1 = seg.FirstOrDefault(l => l.Contains(" HERD-RESULT runda 1:"));
        C(r1 != null && Regex.IsMatch(r1, @"licznik [3-6] ") && r1.Contains("zamek puścił"), $"S9 HERD-AUTO RUNDA 1: {(r1 == null ? "brak wyniku" : T(r1, "runda"))}");
        var r2 = seg.FirstOrDefault(l => l.Contains(" HERD-RESULT runda 2:"));
        C(r2 != null && r2.Contains("licznik 6"), $"S9 HERD-AUTO RUNDA 2 (pozostałe trzy, test): {(r2 == null ? "brak wyniku" : T(r2, "runda"))}");
        var keys = seg.FirstOrDefault(l => l.Contains(" TEST-HERD koniec przypadkowych klawiszy"));
        C(keys != null && (keys.Contains("dalej zagania") || keys.Contains("skończył zaganianie")), $"S9 HERD-AUTO KLAWISZE: {(keys == null ? "nie było" : T(keys, "koniec"))}");
        var stopL = seg.FirstOrDefault(l => l.Contains(" TEST-HERD 3 s po Shift z Home"));
        var startL = seg.FirstOrDefault(l => l.Contains(" TEST-HERD po drugim Shift z Home"));
        int stopSay = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains(Strings.T("herd.stopped")));
        C(stopL != null && stopL.Contains("zatrzymany") && startL != null && startL.Contains("zagania") && stopSay >= 1, $"S9 HERD-AUTO SHIFT-HOME: {(stopL == null ? "brak" : T(stopL, "3 s"))}; {(startL == null ? "brak" : T(startL, "po drugim"))}; zdań o zatrzymaniu {stopSay}");
        var f4 = seg.FirstOrDefault(l => l.Contains(" SAY-TEST [f4]") && l.Contains("Jeszcze"));
        C(f4 != null, $"S9 HERD-AUTO F4: {(f4 == null ? "brak odpowiedzi z liczbą" : T(f4, "[f4]"))}");
        bool intro = seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains(S("herd.intro")));
        bool left = seg.Any(l => l.Contains(" SAY-TEST [herd-auto]") && (l.Contains(S("herd.left2")) || l.Contains(S("herd.left1"))));
        bool done = seg.Any(l => l.Contains(" SAY-TEST [herd-auto]") && l.Contains(S("herd.done")));
        C(intro && left && done, $"S9 HERD-AUTO MOWA: wstęp {intro}, ile zostało {left}, koniec {done}");
        int smallMarch = seg.Count(l => Regex.IsMatch(l, @" WALK (go|pass|teleport): Ludzik"));
        C(smallMarch == 0, $"S9 HERD-NOMARCH: marszów do ludzików {smallMarch}");
        ModLog.Line("TEST-INFO", $"S9 HERD-AUTO: utknięć {seg.Count(l => l.Contains(" HERD-AUTO utknięcie"))}, martwych punktów {seg.Count(l => l.Contains(" HERD-AUTO ") && l.Contains("bez postępu"))}, braków drogi za postacią {seg.Count(l => l.Contains(" HERD-AUTO ") && l.Contains("brak drogi za nią"))}");
        if (!herdOnly)
            C(seg.Any(l => l.Contains("koniec pierwszej części sceny 9")), "S9 END: strefa za drzwiami z hali (koniec części 1)");
    }
}
#endif
