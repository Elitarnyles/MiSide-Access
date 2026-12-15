#if FULL
using System.Globalization;
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location7;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static partial class Location7Solver
{
    private static readonly PlanRunner R = new("scena 9");
    private static bool _built;
    private static Location7Profile Profile => SceneProfiles.Current as Location7Profile;
    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string S(string key) => Location7Strings.Get(key);

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    private static int Hint()
    {
        try { return WorldRefs.World?.indexHint ?? -1; } catch { return -1; }
    }

    private static int _mazeAttempts = 5;
    private static bool _mazeOn, _herdOn, _v082;

    public static void Tick()
    {
        if (!_built) { _built = true; if (SceneKind.EntryLevel >= 1) BuildFromSave(); else Build(); }
        if (_mazeOn) { MazePilot.Tick(); MazeJudge(); }
        if (_herdOn) { if (!_v082) HerdPilot.Tick(); HerdJudge(); }
        R.Tick();
    }

    public static void DumpState()
    {
        R.DumpState($"korytarze: pilot {MazePilot.On}, próba {MazePilot.Attempt}, decyzji {MazePilot.Decisions}; zaganianie: pilot {HerdPilot.On}, cykli {HerdPilot.Cycles}; cel {Hint()}");
    }

    private static string EntranceDoor => "Drzwi do " + S("room.telewizor.gen");

    private static void Build()
    {
        if (FullPlayAutopilot.Variant("082")) { _v082 = true; Build082(); return; }
        if (RaceVariant) { _v082 = true; BuildRace(); return; }
        R.Clear();
        bool talk = FullPlayAutopilot.Variant("rozmowa");
        _mazeAttempts = FullPlayAutopilot.Variant("labirynt1") ? 1 : 3;
        bool chain = SceneKind.Entry == LocationEntry.Chain;
        bool part1Only = FullPlayAutopilot.Variant("czesc1");
        Log("TEST-STEP", $"scena 9: wejście {(chain ? "łańcuch" : "menu")}; prób korytarzy {_mazeAttempts}; rozmowa {(talk ? "tak" : "nie")}; {(part1Only ? "tylko część pierwsza" : "obie części")}");

        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.WaitFor("tryb chodzenia", () => GameplayGate.Mode == GameplayMode.Walk, 60f, soft: true));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("start"));
        R.Add(R.Do("F1 na starcie", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(1.5f));
        R.Add(R.Do("sam Shift: start", FullProbes.ShiftBegin));
        R.Add(R.Sleep(1.5f));
        R.Add(R.Do("sam Shift: koniec", FullProbes.ShiftEnd));
        R.Add(R.KeysTest("klawisze moda na starcie", new List<(string, KeyCode, KeyCode[], float)>
        {
            ("Page Down", Keys.ItemNext, Array.Empty<KeyCode>(), 0.3f),
            ("Shift z Page Down", Keys.ItemNext, new[] { KeyCode.LeftShift }, 0.3f),
            ("Home", Keys.ItemRead, Array.Empty<KeyCode>(), 0.3f),
            ("End", Keys.ItemDescribe, Array.Empty<KeyCode>(), 0.3f),
            ("B", Keys.Where, Array.Empty<KeyCode>(), 0.3f),
            ("F2", Keys.Info2, Array.Empty<KeyCode>(), 0.7f),
            ("F3", Keys.Info3, Array.Empty<KeyCode>(), 0.7f),
            ("F4", Keys.Info4, Array.Empty<KeyCode>(), 0.7f),
            ("Caps Lock", KeyCode.CapsLock, Array.Empty<KeyCode>(), 0.2f),
            ("lewy Ctrl", KeyCode.LeftControl, Array.Empty<KeyCode>(), 0.2f),
        }));
        R.Add(R.WaitFor("cel 1", () => Hint() == 1, 30f, soft: true));
        R.Add(R.WaitQuiet(10f));

        R.AddCritical(R.Pass("Drzwi do " + S("room.salon.gen")));
        R.Add(R.WaitWalk(10f));
        R.Add(R.TargetsReport("salon"));
        R.AddCritical(R.Pass(S("t.window"), wait: 15f));
        R.AddCritical(R.WaitFor("pokój za oknem", () => GameplayGate.Mode == GameplayMode.Walk && Targets.PlayerRoom == "telewizor", 40f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.TargetsReport("pokój z telewizorem"));
        R.AddCritical(R.Pass("Drzwi do " + S("room.korytarze.gen")));
        R.Add(R.WaitWalk(10f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("korytarze, wejście"));

        R.Add(MazeStep());
        R.Add(R.WaitWalk(10f));
        R.Add(PassIfStill("korytarze", "Drzwi do " + S("room.dlugi.gen")));
        R.Add(R.TargetsReport("długi korytarz"));
        if (talk) R.Add(TalkStep());
        R.AddCritical(R.Pass("Drzwi do " + S("room.kartony.gen"), wait: 20f));
        R.Add(R.WaitWalk(10f));
        R.Add(R.TargetsReport("pomieszczenie z kartonami"));

        R.AddCritical(R.Use(S("oi.box"), wait: 20f));
        R.AddCritical(R.WaitFor("ludziki w pokoju", () => (Profile?.Herd.Smalls().Count ?? 0) > 0, 30f));
        R.Add(R.WaitFor("cel 2", () => Hint() == 2, 15f, soft: true));
        R.Add(R.WaitQuiet(12f));
        R.Add(HerdStep());
        R.Add(R.WaitQuiet(10f));
        R.AddCritical(R.Pass("Drzwi do " + S("room.waski.gen"), wait: 20f));
        R.Add(R.WaitWalk(10f));
        R.AddCritical(NarrowStep());
        R.Add(R.WaitWalk(10f));
        R.Add(R.TargetsReport("pokój z drabiną"));
        R.AddCritical(R.Pass(S("t.ladder"), wait: 15f));
        R.AddCritical(R.WaitFor("hala po drabinie", () => GameplayGate.Mode == GameplayMode.Walk && Targets.PlayerRoom == "hala", 60f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.TargetsReport("hala"));
        R.Add(R.Do("F1 w hali", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(3f));
        R.Add(R.Go(S("t.stairs_down"), soft: true));
        R.Add(R.WaitWalk(10f));
        R.AddCritical(R.Pass(S("t.door_room"), wait: 20f));
        R.AddCritical(R.WaitFor("strefa za drzwiami", () => (Profile?.QZoneUsed(1, "TriggerEnterRoom") ?? false) || (Profile?.QActive(2) ?? false), 20f));
        R.Add(R.WaitFor("cel 3 (gra pokazuje go najwyżej chwilę)", () => Hint() == 3, 8f, soft: true));
        if (part1Only)
        {
            R.Add(R.Sleep(3f));
            R.Add(R.Do("koniec części 1", () => FullPlayAutopilot.Done("koniec pierwszej części sceny 9")));
            return;
        }
        R.Add(R.Do("koniec części 1 (dalej część 2)", () => Log("TEST-STEP", "scena 9: koniec pierwszej części, dalej druga")));
        BuildHome(fromSave: false);
    }

    private static PlanRunner.Step PassIfStill(string room, string door)
    {
        PlanRunner.Step inner = null;
        return new PlanRunner.Step
        {
            Name = "przejście, gdy gracz został w pokoju " + room,
            Timeout = 110f,
            Init = () => inner = null,
            Run = () =>
            {
                if (inner == null)
                {
                    Targets.RefreshNow();
                    if (Targets.PlayerRoom != room) return PlanRunner.St.Done;
                    inner = R.Pass(door, wait: 15f);
                    inner.Init();
                }
                return inner.Run();
            },
        };
    }

    private static int _mazeAttempt;
    private static int _waysSeen;
    private static float _attemptAt;
    private static readonly List<(int Attempt, float Seconds, bool Ok, int Decisions)> MazeResults = new();

    private static PlanRunner.Step MazeStep()
    {
        int seedBase = 0;
        return new PlanRunner.Step
        {
            Name = "korytarze (pilot bez wiedzy o rozwiązaniu)",
            Timeout = _mazeAttempts * 15f * 60f + 120f,
            Init = () =>
            {
                seedBase = Environment.TickCount & 0x7fff;
                _mazeAttempt = 1;
                _attemptAt = Now;
                _mazeOn = true;
                _judgeNode = null;
                MazePilot.Start(1, seedBase + 1, EntranceDoor, passExit: _mazeAttempts == 1);
                Log("MAZE-JUDGE", $"próba 1 start w {Fmt(WorldRefs.FeetOrZero)}");
            },
            Run = () =>
            {
                if (MazePilot.Passed && Targets.PlayerRoom == "dlugi")
                {
                    MazeResults.Add((_mazeAttempt, Now - _attemptAt, true, MazePilot.Decisions));
                    Log("MAZE-RESULT", $"próba {_mazeAttempt}: wyjście przejściem po {Now - _attemptAt:F0} s, decyzji {MazePilot.Decisions}, droga {_judgePath:F0} m");
                    MazePilot.Stop("wyjście");
                    _mazeOn = false;
                    return PlanRunner.St.Done;
                }
                if (MazePilot.WaysSerial != _waysSeen) { _waysSeen = MazePilot.WaysSerial; JudgeWays(MazePilot.LastWays); }
                bool found = MazePilot.ExitFound;
                bool timeUp = Now - _attemptAt > 15f * 60f;
                if ((found && _mazeAttempt < _mazeAttempts) || timeUp)
                {
                    bool ok = found && !timeUp;
                    MazeResults.Add((_mazeAttempt, Now - _attemptAt, ok, MazePilot.Decisions));
                    Log("MAZE-RESULT", $"próba {_mazeAttempt}: {(ok ? "przy drzwiach wyjścia" : "BEZ wyjścia w 15 min")} po {Now - _attemptAt:F0} s, decyzji {MazePilot.Decisions}, droga {_judgePath:F0} m, sędzia: {(JudgeNearExit() ? "gracz przy wyjściu" : "gracz daleko od wyjścia")}");
                    if (_mazeAttempt >= _mazeAttempts)
                    {
                        MazePilot.Stop("koniec prób");
                        _mazeOn = false;
                        if (ok) return PlanRunner.St.Done;
                        MazeBypass();
                        return PlanRunner.St.Failed;
                    }
                    _mazeAttempt++;
                    TestReset();
                    _attemptAt = Now;
                    _judgePath = 0f;
                    MazePilot.Start(_mazeAttempt, seedBase + _mazeAttempt, EntranceDoor, passExit: _mazeAttempt == _mazeAttempts);
                    return PlanRunner.St.Running;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static void MazeBypass()
    {
        Locomotion.Stop(null, "obejście testu");
        var pm = WorldRefs.PlayerMove;
        var dest = new Vector3(-7.6f, 1.0f, -16.2f);
        try { pm.moveV = 0; pm.moveH = 0; pm.TeleportPlayer(dest, 180f); }
        catch (Exception ex) { ModLog.Call("TeleportPlayer (TEST-BYPASS)", ex); }
        Targets.MarkDirty("obejście testu");
        Log("TEST-BYPASS", $"korytarze: pilot nie znalazł wyjścia; przeniesienie testu przed drzwi wyjścia {Fmt(dest)} (warunek S9 MAZE niespełniony)");
    }

    private static void TestReset()
    {
        Locomotion.Stop(null, "powrót testu do wejścia");
        var pm = WorldRefs.PlayerMove;
        var dest = new Vector3(-3.2f, 1.0f, -2.75f);
        try { pm.moveV = 0; pm.moveH = 0; pm.TeleportPlayer(dest, 180f); }
        catch (Exception ex) { ModLog.Call("TeleportPlayer (TEST-RESET)", ex); }
        Targets.MarkDirty("powrót testu");
        _judgeNode = null;
        Log("TEST-RESET", $"powrót do wejścia korytarzy przed próbą {_mazeAttempt}: {Fmt(dest)}, kurs 180");
    }

    private static readonly (string Name, Vector3 P, int Ways)[] Nodes =
    {
        ("wejście", new Vector3(-3.2f, 1f, -2.6f), 0),
        ("A", new Vector3(-4.4f, 1f, -2.9f), 0),
        ("B", new Vector3(-9.2f, 1f, -2.4f), 3),
        ("C", new Vector3(-9.7f, 1f, -5.4f), 3),
        ("D", new Vector3(-1.7f, 1f, -8.7f), 4),
        ("F", new Vector3(1.8f, 1f, -11.5f), 0),
        ("L", new Vector3(-9.0f, -1.35f, -4.5f), 0),
        ("H", new Vector3(1.5f, 2.0f, -1.5f), 0),
        ("S", new Vector3(-1.0f, -1.34f, -9.47f), 0),
        ("X", new Vector3(-6.0f, 1f, -14.1f), 0),
    };

    private static readonly Vector3 ExitDoor = new(-7.63f, 2.0f, -17.18f);
    private static readonly Vector3 Pillow = new(-8.37f, 1.4f, -12.28f);

    private static string _judgeNode;
    private static float _judgeAt, _judgePath;
    private static Vector3 _judgePrev;
    private static int _leaks;
    private static float _leakSince = -1f;
    private static int _waysOk, _waysAll;

    private static string Fmt(Vector3 v) => $"{v.x:F2};{v.y:F2};{v.z:F2}";

    private static bool JudgeNearExit()
    {
        var f = WorldRefs.FeetOrZero;
        return new Vector2(f.x - ExitDoor.x, f.z - ExitDoor.z).magnitude < 6.5f && Mathf.Abs(f.y - 1f) < 0.6f;
    }

    private static bool JudgeSees(Vector3 p)
    {
        var cam = WorldRefs.CameraT;
        if (cam == null) return false;
        var from = cam.position;
        var d = p - from;
        if (new Vector2(d.x, d.z).magnitude > 12.5f) return false;
        try
        {
            foreach (var (o, dir, skip) in new[] { (from, d.normalized, 0f), (p, -d.normalized, 0.6f) })
            {
                var hits = Physics.RaycastAll(o, dir, d.magnitude, Sight.Mask, QueryTriggerInteraction.Ignore);
                if (hits == null) continue;
                foreach (var h in hits)
                {
                    var c = h.collider;
                    if (c == null || SightLine.IsInvisible(c)) continue;
                    if (skip == 0f ? h.distance < d.magnitude - 0.6f : h.distance > 0.6f && h.distance < d.magnitude - 0.1f) return false;
                }
            }
            return true;
        }
        catch { return true; }
    }

    private static void MazeJudge()
    {
        if (Now - _judgeAt < 0.25f) return;
        _judgeAt = Now;
        var f = WorldRefs.FeetOrZero;
        if (_judgePrev != Vector3.zero)
        {
            float step = new Vector2(f.x - _judgePrev.x, f.z - _judgePrev.z).magnitude;
            if (step < 0.8f) _judgePath += step;
        }
        _judgePrev = f;
        string node = null;
        foreach (var n in Nodes)
            if (new Vector2(f.x - n.P.x, f.z - n.P.z).magnitude < 1.2f && Mathf.Abs(f.y - n.P.y) < 0.8f) { node = n.Name; break; }
        if (node != null && node != _judgeNode)
        {
            _judgeNode = node;
            Log("MAZE-JUDGE", $"próba {_mazeAttempt}: węzeł {node} po {Now - _attemptAt:F0} s, droga {_judgePath:F0} m, gracz {Fmt(f)}");
        }

        bool listed = Targets.All.Any(t => PlanRunner.Match(t, "Drzwi do " + S("room.dlugi.gen")) || t.Name == "Szafka z poduszką");
        bool seen = JudgeSees(ExitDoor) || JudgeSees(Pillow);
        if (listed && !seen)
        {
            if (_leakSince < 0f) _leakSince = Now;
            else if (Now - _leakSince > 0.75f) { _leaks++; _leakSince = Now + 5f; Log("MAZE-LEAK", $"próba {_mazeAttempt}: wyjście albo szafka na liście bez linii wzroku sędziego, gracz {Fmt(f)}"); }
        }
        else _leakSince = -1f;
    }

    internal static void JudgeWays(int ways)
    {
        var f = WorldRefs.FeetOrZero;
        foreach (var n in Nodes)
        {
            if (n.Ways == 0) continue;
            if (new Vector2(f.x - n.P.x, f.z - n.P.z).magnitude > 1.8f || Mathf.Abs(f.y - n.P.y) > 0.8f) continue;
            _waysAll++;
            if (ways == n.Ways) _waysOk++;
            Log("MAZE-WAYS-JUDGE", $"węzeł {n.Name}: mod {ways}, sędzia {n.Ways}{(ways == n.Ways ? string.Empty : " (RÓŻNICA)")}");
            return;
        }
        Log("MAZE-WAYS-JUDGE", $"rozwidlenie poza węzłami sędziego przy {Fmt(f)}: mod {ways}");
    }

    private static PlanRunner.Step TalkStep()
    {
        int stage = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = "człowiek w długim korytarzu (marsz do niego, rozmowa)",
            Timeout = 180f,
            Soft = true,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                var p = Profile;
                if (stage == 0)
                {
                    Targets.RefreshNow();
                    if (Targets.All.Any(t => t.Name == S("t.person")))
                    {
                        WalkNav.Select(Targets.All.First(t => t.Name == S("t.person")));
                        R.Press(Keys.ItemRead, "marsz do człowieka", KeyCode.LeftShift);
                        stage = 2; at = Now;
                        return PlanRunner.St.Running;
                    }
                    if (!Locomotion.Active && Now - at > 1f)
                    {
                        var door = Targets.All.FirstOrDefault(t => PlanRunner.Match(t, "Drzwi do " + S("room.kartony.gen")));
                        if (door == null) return Now - at > 30f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                        WalkNav.Select(door);
                        R.Press(Keys.ItemRead, "marsz w stronę drzwi (człowiek pojawi się po drodze)", KeyCode.LeftShift);
                        stage = 1;
                    }
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    Targets.RefreshNow();
                    if (Targets.All.Any(t => t.Name == S("t.person")))
                    {
                        Locomotion.Stop(null, "test: człowiek na liście celów");
                        stage = 0; at = Now - 0.1f;
                        return PlanRunner.St.Running;
                    }
                    if (!Locomotion.Active) { stage = 0; at = Now; }
                    return Now - at > 90f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                }
                if (Locomotion.Active) return PlanRunner.St.Running;
                bool gone = p?.PersonGo() == null;
                if (gone) { Log("TEST-STEP", $"człowiek odszedł po {Now - at:F0} s"); return PlanRunner.St.Done; }
                return Now - at > 150f ? PlanRunner.St.Done : PlanRunner.St.Running;
            },
        };
    }

    private static float _herdAt;
    private static int _herdLast = -1;
    private static bool _herdOk;
    private static float _herdLogAt;

    private static PlanRunner.Step HerdStep()
    {
        return new PlanRunner.Step
        {
            Name = "zaganianie (pilot ze słuchu)",
            Timeout = 10f * 60f + 30f,
            Init = () =>
            {
                _herdOn = true;
                _herdAt = Now;
                _herdLast = -1;
                HerdPilot.Start(Environment.TickCount & 0x7fff);
            },
            Run = () =>
            {
                int n = Profile?.Herd.Count ?? -1;
                bool unlocked = false;
                try { var d = Profile?.DoorComp(Location7Profile.LockedDoor); unlocked = d != null && !d.lockDoor; } catch { }
                if (n >= 3 || unlocked)
                {
                    if (!_herdOk) Log("HERD-RESULT", $"licznik {n}, zamek {(unlocked ? "puścił" : "trzyma")} po {Now - _herdAt:F0} s, cykli pilota {HerdPilot.Cycles}");
                    _herdOk = true;
                    if (HerdPilot.Finished || Now - _herdAt > 5f) { HerdPilot.Stop("koniec"); _herdOn = false; return PlanRunner.St.Done; }
                    return PlanRunner.St.Running;
                }
                if (Now - _herdAt > 10f * 60f)
                {
                    Log("HERD-RESULT", $"BEZ trzech w 10 min: licznik {n}, cykli {HerdPilot.Cycles}");
                    HerdPilot.Stop("czas");
                    _herdOn = false;
                    try
                    {
                        var door = Profile?.Herd.Door;
                        for (int i = Math.Max(0, n); i < 3 && door != null; i++) door.ChibiReady();
                        Log("TEST-BYPASS", $"zaganianie: metoda gry zaliczyła brakujące do trzech (licznik {Profile?.Herd.Count})");
                    }
                    catch (Exception ex) { ModLog.Call("ChibiReady (TEST-BYPASS)", ex); }
                    return PlanRunner.St.Failed;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static void HerdJudge()
    {
        int n = Profile?.Herd.Count ?? -1;
        if (n != _herdLast)
        {
            _herdLast = n;
            Log("HERD-JUDGE", $"licznik {n} po {Now - _herdAt:F0} s");
        }
        if (Now - _herdLogAt < 3f) return;
        _herdLogAt = Now;
        var f = WorldRefs.FeetOrZero;
        var smalls = Profile?.Herd.Smalls() ?? new List<(GameObject, int, bool)>();
        var lp = Profile?.Herd.LiftPoint;
        string pos = string.Join(", ", smalls.Select(s => { var p = s.Item1.transform.position; return $"{s.Item2}:{p.x:F1};{p.z:F1}{(lp.HasValue ? $" ({new Vector2(p.x - lp.Value.x, p.z - lp.Value.z).magnitude:F1} m od drzwiczek)" : string.Empty)}"; }));
        Log("HERD-JUDGE", $"gracz {f.x:F1};{f.z:F1}, kurs {Look.Yaw:F0}; ludziki: {pos}");
    }

    private static float _narrowWalkUntil = -1f;

    private static PlanRunner.Step NarrowStep()
    {
        int marches = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = "wąski korytarz do pokoju z drabiną (marsze do widocznych punktów drogi)",
            Timeout = 120f,
            Init = () => { marches = 0; at = 0f; },
            Run = () =>
            {
                if (_narrowWalkUntil > 0f && Now >= _narrowWalkUntil) { TestInput.Axis("Vertical", 0f, 0, 0); TestInput.Active = false; _narrowWalkUntil = -1f; }
                if (Targets.PlayerRoom == "drabina" && !Locomotion.Active && _narrowWalkUntil < 0f) return PlanRunner.St.Done;
                if (Locomotion.Active || Now - at < 1.0f) return PlanRunner.St.Running;
                if (++marches > 8) return PlanRunner.St.Failed;
                Targets.RefreshNow();
                var feet = WorldRefs.FeetOrZero;
                var further = Targets.All.FirstOrDefault(t => t.Name == S("t.further"));
                var pick = further ?? Targets.InGroup(TargetGroup.Passages).Where(t => t.Waypoint && t.FlatDistance(feet) > 0.8f)
                    .OrderByDescending(t => t.FlatDistance(feet)).FirstOrDefault();
                if (pick == null)
                {
                    Log("TEST-STEP", "wąski korytarz: brak widocznego punktu drogi; kroki przed siebie (TEST-SIM)");
                    TestInput.Active = true;
                    TestInput.Axis("Vertical", 1f, 0, 0.45);
                    _narrowWalkUntil = Now + 1.5f;
                    at = Now + 1.5f;
                    return PlanRunner.St.Running;
                }
                WalkNav.Select(pick);
                R.Press(Keys.ItemRead, "marsz: " + pick.Name, KeyCode.LeftShift);
                at = Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

    private static double Secs(string l)
    {
        var m = Regex.Match(l, @"^(\d\d):(\d\d):(\d\d)\.(\d\d\d) ");
        if (!m.Success) return -1;
        return int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value) + int.Parse(m.Groups[4].Value) / 1000.0;
    }

    private static string Tail(string l, string after)
    {
        int i = l.IndexOf(after, StringComparison.Ordinal);
        return i < 0 ? l : l.Substring(i);
    }

    public static void Check(string[] all, string[] seg, Action<bool, string> C, bool fromPrevious)
    {
        int Count(string n) => seg.Count(l => l.Contains(n));
        C(seg.Length > 0, $"S9 SCENE-ENTRY [9]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        if (seg.Any(l => l.Contains("scena 9: wariant o20b"))) { CheckRace(seg, C); return; }
        if (seg.Any(l => l.Contains("scena 9: wariant 0.8.2")))
        {
            int bad2 = seg.Count(l => IsSay(l) && (l.Contains("(Clone)") || l.Contains("Brak etykiety") || Regex.IsMatch(l, @"[Ѐ-ӿ]")));
            C(bad2 == 0, $"S9 SAY: zdań z (Clone), cyrylicą albo bez etykiety {bad2}");
            C(Count("FURN-UNNAMED") == 0 && Count(" MISSING-NAME ") == 0, $"S9 NAMES: meble bez wpisu {Count("FURN-UNNAMED")}, rzeczy bez nazwy {Count(" MISSING-NAME ")}");
            C(Count("TEST-STEP-FAIL") == 0, $"S9 kroki testu nieudane: {Count("TEST-STEP-FAIL")}");
            Check082(seg, C);
            return;
        }
        if (House19) { CheckHouse19(seg, C); return; }
        try { CheckHome(all, seg, C); } catch (Exception ex) { C(false, "S9H: sprawdzenie zawiodło: " + ex.GetType().Name); }
        if (seg.Any(l => l.Contains("scena 9 (z zapisu w środku sceny")))
        {
            int bad0 = seg.Count(l => IsSay(l) && (l.Contains("(Clone)") || l.Contains("Brak etykiety") || Regex.IsMatch(l, @"[Ѐ-ӿ]")));
            C(bad0 == 0, $"S9 SAY: zdań z (Clone), cyrylicą albo bez etykiety {bad0}");
            int miss0 = Count(" MISSING-NAME ");
            C(Count("FURN-UNNAMED") == 0 && miss0 == 0, $"S9 NAMES: meble bez wpisu {Count("FURN-UNNAMED")}, rzeczy bez nazwy {miss0}");
            C(Count("TEST-STEP-FAIL") == 0, $"S9 kroki testu nieudane: {Count("TEST-STEP-FAIL")}");
            return;
        }

        var goals = seg.Where(l => l.Contains(" GOAL ")).Select(l => l.Substring(l.IndexOf(" GOAL ") + 6).Split(':')[0].Trim()).Distinct().ToList();
        C(goals.Contains("1") && goals.Contains("2"), $"S9 GOAL: ogłoszone cele {string.Join(",", goals)}; pominięte (GOAL-SKIP) {Count(" GOAL-SKIP ")}");

        var dlg = seg.Where(l => l.Contains(" DLG3D [")).ToList();
        int need = 0, ok = 0, last = -1;
        foreach (var l in dlg)
        {
            var m = Regex.Match(l, @" DLG3D \[\d+\] motyw (-?\d+) ");
            if (!m.Success) continue;
            int th = int.Parse(m.Groups[1].Value);
            if (th != last && th == 9) { need++; if (l.Contains(": " + S("t.person") + ": ")) ok++; }
            last = th;
        }
        if (need > 0) C(ok == need, $"S9 LABELS: kwestii człowieka przy zmianie mówiącego {need}, z etykietą {ok}");
        else ModLog.Line("TEST-INFO", "S9 LABELS: brak kwestii człowieka (rozmowa nieobowiązkowa nie ruszyła)");
        int bad = seg.Count(l => IsSay(l) && (l.Contains("(Clone)") || l.Contains("Brak etykiety") || Regex.IsMatch(l, @"[Ѐ-ӿ]")));
        C(bad == 0, $"S9 SAY: zdań z (Clone), cyrylicą albo bez etykiety {bad}");
        int missing = Count(" MISSING-NAME ");
        C(Count("FURN-UNNAMED") == 0 && missing == 0, $"S9 NAMES: meble bez wpisu {Count("FURN-UNNAMED")}, rzeczy bez nazwy {missing}");
        C(Count("TEST-STEP-FAIL") == 0, $"S9 kroki testu nieudane: {Count("TEST-STEP-FAIL")}");

        var results = seg.Where(l => l.Contains(" MAZE-RESULT ")).ToList();
        var secs = results.Select(l => Regex.Match(l, @"po (\d+) s")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).OrderBy(v => v).ToList();
        int okRes = results.Count(l => l.Contains("wyjście przejściem") || (l.Contains("przy drzwiach wyjścia") && l.Contains("gracz przy wyjściu")));
        string stats = secs.Count == 0 ? "brak" : $"mediana {secs[secs.Count / 2]} s, najdłużej {secs[^1]} s";
        C(results.Count >= 1 && okRes == results.Count, $"S9 MAZE: prób {results.Count}, z wyjściem w 15 min {okRes}; {stats}");
        C(Count(" MAZE-LEAK ") == 0, $"S9 MAZE-LEAK: wyjście albo szafka na liście bez linii wzroku sędziego {Count(" MAZE-LEAK ")}");
        var ways = seg.Where(l => l.Contains(" MAZE-WAYS-JUDGE ") && l.Contains("węzeł")).ToList();
        int waysBad = ways.Count(l => l.Contains("RÓŻNICA"));
        C(ways.Count == 0 || waysBad == 0, $"S9 WAYS: drogi z rozwidlenia zgodne z grafem sędziego w {ways.Count - waysBad} z {ways.Count}");
        var wayCounts = seg.Where(l => l.Contains(" MAZE-WAYS ")).Select(l => Regex.Match(l, @"drogi z rozwidlenia (\d+)")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).ToList();
        C(wayCounts.All(v => v >= 3), $"S9 WAYS-3: odpowiedzi na drugie F1 przy rozwidleniu {wayCounts.Count}, każda z co najmniej trzema drogami: {wayCounts.All(v => v >= 3)}");

        var portals = seg.Where(l => l.Contains(" PORTAL ")).ToList();
        C(portals.Count >= 1, $"S9 PORTAL: przeniesień {portals.Count}, przeliczeń marszu {Count(" PORTAL-MAP ")}");
        int loud = 0; string loudFirst = null;
        var allowed = new[] { "[walk-nav]", "[walk-result]", "[f1]", "[f2]", "[f3]", "[f4]", "[dialogue]", "[speaker]", "[history]" };
        foreach (var p in portals)
        {
            double t0 = Secs(p);
            foreach (var x in seg)
            {
                double tx = Secs(x);
                if (tx < t0 || tx > t0 + 0.5) continue;
                if (!x.Contains(" SAY-TEST ") || allowed.Any(a => x.Contains(a))) continue;
                loud++; loudFirst ??= Tail(x, "SAY-TEST");
            }
        }
        C(loud == 0, $"S9 PORTAL-SILENT: zdań moda w 0,5 s po przeniesieniu (poza odpowiedziami i wynikiem marszu) {loud}{(loudFirst != null ? ": " + loudFirst : string.Empty)}");
        C(Count(" WALK-NUDGE ") == 0, $"S9 NUDGE: przesunięć przy utknięciu {Count(" WALK-NUDGE ")}");
        int noPath = seg.Count(l => l.Contains(" SAY-TEST ") && (l.Contains("Nie znajduję drogi") || l.Contains("Nie znajduję stąd drogi") || l.Contains("Stąd nie widać drogi")));
        ModLog.Line("TEST-INFO", $"S9 NO-PATH: zdań „Nie znajduję drogi” {noPath}");

        var herd = seg.FirstOrDefault(l => l.Contains(" HERD-RESULT "));
        C(herd != null && !herd.Contains("BEZ"), $"S9 HERD: {(herd == null ? "brak wyniku" : Tail(herd, "HERD-RESULT"))}");
        int smallMarch = seg.Count(l => Regex.IsMatch(l, @" WALK (go|pass|teleport): Ludzik"));
        int smallRefused = seg.Count(l => l.Contains("odmowa profilu sceny (cel bez marszu)"));
        C(smallMarch == 0, $"S9 HERD-NOMARCH: marszów do ludzików {smallMarch}, odmów ze zdaniem {smallRefused}");
        var counts = seg.Where(l => l.Contains(" BEAT l7.count.")).Select(l => Regex.Match(l, @"l7\.count\.(\d+)").Groups[1].Value).ToList();
        C(new[] { "1", "2", "3" }.All(c => counts.Contains(c)), $"S9 COUNTER: licznik przeczytany przy zmianach {string.Join(",", counts)}");
        ModLog.Line("TEST-INFO", $"S9 OVERHEAD: napisów nad ludzikami przeczytanych {seg.Count(l => l.Contains(" WORLD-TEXT czytam small:"))}");
        int namiar = seg.Count(l => l.Contains(" SND ") && l.Contains("g=rt.namiar e=tik"));
        int rtOther = seg.Count(l => l.Contains(" SND ") && l.Contains(" g=rt.") && !l.Contains("g=rt.namiar"));
        bool herdAuto = seg.Any(l => l.Contains("HERD-AUTO start:") && l.Contains("automat włączony"));
        C((namiar > 0 || herdAuto) && rtOther == 0, $"S9 RT: tików namiaru {namiar}{(herdAuto ? " (zaganiał automat)" : string.Empty)}, innych dźwięków w przestrzeni {rtOther}");

        C(seg.Any(l => l.Contains("pierwszej części")) || all.Any(l => l.Contains("TEST-DONE") && l.Contains("pierwszej części")), "S9 END: strefa za drzwiami z hali (koniec części 1)");
        ModLog.Line("TEST-INFO", $"scena [9]: BEAT {Count(" BEAT ")}, DLG3D {dlg.Count}, PORTAL {portals.Count}, JUNCTIONS {Count(" JUNCTIONS ")}, MAZE {Count(" MAZE ")}, HERD {Count(" HERD ")}");
    }
}
#endif
