using System.Text;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location2;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location2Solver
{
    private enum St { Running, Done, Failed }

    private sealed class Step
    {
        public string Name;
        public Func<St> Run;
        public Action Init;
        public float Timeout = 60f;
        public bool Soft;
    }

    private static readonly List<Step> Plan = new();
    private static int _i = -1;
    private static float _stepAt;
    private static bool _built;
    private static float _nextAt;

    public static bool Aborted { get; private set; }
    public static string AbortReason { get; private set; }

    private static float Now => Time.realtimeSinceStartup;

    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    private static string N(string key) => Location2Strings.Get(key);

    private static Location2Profile Profile => SceneProfiles.Current as Location2Profile;

    private static bool Match(Target t, string want) =>
        t != null && (want.StartsWith("key:", StringComparison.Ordinal) ? t.Key == want.Substring(4) : TestText.Same(t.Name, want));

    private static void InjectTeleport()
    {
        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftAlt);
        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftAlt);
    }

    private static void InjectRemote()
    {
        Keys.Inject(Keys.RemoteUse);
        if (Config.Settings.ConfirmRemoteUse.Value) Keys.Inject(Keys.RemoteUse);
    }

    private const string PortalKey = "key:l2:portal";

    private static string DoorTo(string room)
    {
        var info = SceneProfiles.Current?.Room(room);
        return Strings.T("walk.door_to", info?.Genitive ?? room);
    }

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        Watch();
        if (Keys.SyntheticPending > 0) return;
        if (Now < _nextAt) return;
        if (_i < 0) Next();
        if (_i >= Plan.Count) return;

        var s = Plan[_i];
        St r;
        try { r = s.Run(); }
        catch (Exception ex) { Log("TEST-STEP-FAIL", $"{s.Name}: wyjątek {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}"); r = St.Failed; }
        if (r == St.Running && Now - _stepAt > s.Timeout)
        {
            Log(s.Soft ? "TEST-STEP" : "TEST-STEP-FAIL", $"{s.Name}: przekroczony czas {s.Timeout:F0} s");
            r = St.Failed;
        }
        if (r == St.Running) return;
        if (r == St.Failed && !s.Soft) Log("TEST-STEP-FAIL", s.Name);
        Next();
    }

    private static void Next()
    {
        _i++;
        _stepAt = Now;
        if (_i >= Plan.Count) { Log("TEST-STEP", "koniec planu"); return; }
        var s = Plan[_i];
        Log("TEST-STEP", $"{_i + 1}/{Plan.Count}: {s.Name}");
        try { s.Init?.Invoke(); } catch { }
    }

    public static void DumpState()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"krok {_i + 1}/{Plan.Count}: {(_i >= 0 && _i < Plan.Count ? Plan[_i].Name : "-")}");
        sb.AppendLine($"tryb {GameplayGate.Mode} ({GameplayGate.Reason}), pokój {Targets.PlayerRoom}, marsz {Locomotion.Active}/{Locomotion.LastResult}");
        var f = WorldRefs.Feet;
        if (f.HasValue) sb.AppendLine($"stopy {f.Value.x:F2};{f.Value.y:F2};{f.Value.z:F2}, rotX {Look.Yaw:F0}");
        foreach (var t in Targets.All) sb.AppendLine($"  [{(int)t.Group}] {t.Name} | {t.Kind} | {t.Path}");
        ModLog.Block("TEST-STATE", sb.ToString());
    }

    private static void Build()
    {
        Plan.Clear();
        _followKey = null;
        _followSelected = false;
        FakeDoorLogged.Clear();
        _bathLockBefore = _bathCabinetBefore = _bathAfterStep = false;
        _bathMarchAt = -1f;

        Plan.Add(WaitFor("tryb chodzenia po animacji startowej", () => GameplayGate.Mode == GameplayMode.Walk, 60f));
        Plan.Add(WaitQuiet(30f));
        Plan.Add(Do("F4 na starcie", () => Keys.Inject(Keys.Info4)));
        Plan.Add(Sleep(0.8f));
        Plan.Add(TargetsReport("salon"));
        Plan.Add(KeysTest());
        Plan.Add(RotationTest());
        Plan.Add(FaceTest());
        Plan.Add(DryRoutes("salon"));
        Plan.Add(Do("PHYS-API", () => Log("TEST-PHYS", PathPlanner.PhysicsReport())));
#if FULL
        Plan.Add(Go(N("t.front_door")));
        Plan.Add(Use(N("t.front_door")));
        Plan.Add(WaitWalkAgain(15f));
        Plan.Add(WaitFor("drzwi wejściowe po próbie", () => { Targets.RefreshNow(); return Targets.All.Any(t => t.Kind == TargetKind.FakeDoor && t.Name == N("t.front_door")); }, 15f));
        Plan.Add(WaitQuiet(10f));
        Plan.Add(Do("sam Shift: start", FullProbes.ShiftBegin));
        Plan.Add(Sleep(1.5f));
        Plan.Add(Do("sam Shift: koniec", FullProbes.ShiftEnd));
        Plan.Add(Do("F1 przed lewym Ctrl", () => Keys.Inject(Keys.Info1)));
        Plan.Add(Sleep(0.5f));
        Plan.Add(Do("lewy Ctrl w trakcie zdania moda", () => Keys.Inject(KeyCode.LeftControl)));
        Plan.Add(Sleep(2.5f));
#endif

        Plan.Add(Pass(DoorTo("sypialnia"), "sypialnia"));
        Plan.Add(TargetsReport("sypialnia"));
        Plan.Add(DryRoutes("sypialnia"));
        Plan.Add(PlatformDry("platforma bez strefy"));
        Plan.Add(FaceTest());
        Plan.Add(Go(N("oi.WireButtonStart/ButtonStart")));
        Plan.Add(Use(N("oi.WireButtonStart/ButtonStart")));
        Plan.Add(WaitFor("cel 2", () => Hint() == 2, 15f));
        Plan.Add(WaitWalkAgain(12f));
        Plan.Add(WaitQuiet(20f));
        Plan.Add(Go(N("oi.Scanner/ButtonScanner")));
        Plan.Add(Use(N("oi.Scanner/ButtonScanner")));
        Plan.Add(WaitWalkAgain(8f));
        Plan.Add(Remote(N("oi.Scanner/ButtonScanner")));
        Plan.Add(WaitWalkAgain(8f));
        Plan.Add(RemoteMust(N("oi.ItemTake Pencil")));
        Plan.Add(WaitWalkAgain(8f));

        Plan.Add(Pass(DoorTo("łazienka"), "łazienka"));
        Plan.Add(TargetsReport("łazienka"));
        Plan.Add(Do("F1 w łazience", () => Keys.Inject(Keys.Info1)));
        Plan.Add(Sleep(0.8f));
        Plan.Add(DryRoutes("łazienka"));
        Plan.Add(RemoteMust(N("oi.ItemTake Bow")));
        Plan.Add(WaitWalkAgain(8f));
        Plan.Add(EnsureRoom("kuchnia"));
        Plan.Add(TargetsReport("kuchnia"));
        Plan.Add(DryRoutes("kuchnia"));
        Plan.Add(InterruptTest(N("oi.ItemTake Spoon")));
        Plan.Add(Go(N("oi.ItemTake Spoon")));
        Plan.Add(Use(N("oi.ItemTake Spoon")));
        Plan.Add(WaitWalkAgain(8f));
        Plan.Add(EnsureRoom("sypialnia"));

        foreach (var k in new[] { "oi.GiveItems/Spoon", "oi.GiveItems/Pencil", "oi.GiveItems/Scrunchy" })
        {
            Plan.Add(Go(N(k)));
            Plan.Add(Use(N(k)));
            Plan.Add(WaitWalkAgain(10f));
        }
        Plan.Add(WaitFor("cel 3", () => Hint() == 3, 10f));
        Plan.Add(Go(N("oi.Scanner/ButtonScanner")));
        Plan.Add(Use(N("oi.Scanner/ButtonScanner")));
        Plan.Add(WaitWalkAgain(10f));
        Plan.Add(WaitQuiet(15f));
        Plan.Add(Go(N("oi.WireButtonStart/ButtonStart")));
        Plan.Add(Use(N("oi.WireButtonStart/ButtonStart")));
        Plan.Add(WaitWalkAgain(6f));
        Plan.Add(WaitFor("przejście gotowe", () => Targets.All.Any(t => Match(t, PortalKey)), 15f));
        Plan.Add(PlatformDry("strefa aktywna"));
        Plan.Add(Pass(PortalKey, null, zone: true));
        Plan.Add(WaitFor("etap po pierwszej sekwencji", () => Profile != null && Profile.Active("Quests/Quest 3"), 25f));
        Plan.Add(WaitWalkAgain(10f));
        Plan.Add(WaitQuiet(20f));
        Plan.Add(Do("K1 minięty", () => Log("TEST-STEP", "punkt K1 minięty")));

        Plan.Add(EnsureRoom("salon"));
        Plan.Add(TeleportInRoom(N("t.front_door")));
        Plan.Add(Go(N("oi.Electrical panel/Door")));
        Plan.Add(Use(N("oi.Electrical panel/Door")));
        Plan.Add(WaitWalkAgain(15f));
        Plan.Add(DryTeleportZone());
        Plan.Add(WaitQuiet(15f));

        Plan.Add(EnsureRoom("sypialnia"));
        Plan.Add(WaitQuiet(10f));
        Plan.Add(Do("stan przed wejściem do łazienki", () =>
        {
            _bathLockBefore = BathroomLocked();
            _bathCabinetBefore = CabinetUsable();
            _followKey = CabinetFurnitureKey;
            _followSelected = false;
            Log("TEST-STEP", $"przed wejściem do łazienki: zamek {_bathLockBefore}, szafka do użycia {_bathCabinetBefore}");
        }));
        Plan.Add(EnsureRoom("łazienka"));
        Plan.Add(Do("koniec wejścia do łazienki", () =>
        {
            var f = WorldRefs.FeetOrZero;
            Log("TEST-STEP", $"łazienka: wejście skończone w {f.x:F2};{f.z:F2}, marsz {Locomotion.LastResult}");
        }));
        Plan.Add(WaitForSoft("zamek i szafka po samym wejściu", () => BathroomLocked() && CabinetUsable(), 12f));
        Plan.Add(Do("łazienka: dalszy ciąg gry po samym wejściu", () =>
        {
            bool cabinet = CabinetUsable();
            bool locked = BathroomLocked();
            _bathAfterStep = cabinet && locked && !_bathCabinetBefore && !_bathLockBefore;
            Log("TEST-STEP", $"łazienka: dalszy ciąg gry po samym wejściu z krokiem: {(_bathAfterStep ? "tak" : "nie")} (przed: zamek {_bathLockBefore}, szafka do użycia {_bathCabinetBefore}; po: zamek {locked}, szafka do użycia {cabinet})");
        }));
        Plan.Add(SelectionFollowCheck());
        Plan.Add(TargetsReport("łazienka"));
        Plan.Add(GoFarthestFurniture("łazienka"));
        Plan.Add(WaitFor("szafka do użycia", CabinetUsable, 15f));
        Plan.Add(Do("łazienka: dalszy ciąg gry", () =>
        {
            bool cabinet = CabinetUsable();
            bool locked = BathroomLocked();
            bool ok = cabinet && !_bathCabinetBefore && !_bathLockBefore;
            string how = _bathAfterStep ? "po samym wejściu z krokiem" : _bathMarchAt > 0f ? "dopiero po marszu do mebla" : "bez marszu";
            Log(ok ? "TEST-STEP" : "TEST-STEP-FAIL",
                $"łazienka: dalszy ciąg gry: {(ok ? "tak" : "nie")}, {how} (przed wejściem: zamek {_bathLockBefore}, szafka do użycia {_bathCabinetBefore}; teraz: zamek {locked}, szafka do użycia {cabinet})");
        }));
        Plan.Add(Do("Z w łazience", () => Keys.Inject(Keys.Crouch)));
        Plan.Add(Sleep(0.5f));
        Plan.Add(Go(N("oi.Scarf/Door")));
        Plan.Add(Use(N("oi.Scarf/Door")));
        Plan.Add(KeyHintE());
        Plan.Add(WaitFor("korytarz", () => Profile != null && Profile.CorridorOn, 20f));
        Plan.Add(WaitWalkAgain(10f));
        Plan.Add(Do("K2 minięty", () => Log("TEST-STEP", "punkt K2 minięty")));

        Plan.Add(Pass(N("t.bathroom_door"), "korytarz"));
        Plan.Add(TargetsReport("korytarz"));
        Plan.Add(Pass(N("t.corridor_end"), "kuchnia"));
        Plan.Add(WaitQuiet(10f));
        Plan.Add(TargetsReport("kuchnia"));
        Plan.Add(Go(N("oi.ItemTake BataryServer")));
        Plan.Add(Use(N("oi.ItemTake BataryServer")));
        Plan.Add(WaitWalkAgain(8f));
        Plan.Add(WaitFor("powrót domu", () => Profile != null && Profile.Active("Quests/Quest 5"), 10f));
        Plan.Add(EnsureRoom("salon"));
        Plan.Add(WaitQuiet(10f));
        Plan.Add(TargetsReport("salon"));
        Plan.Add(TeleportExpectCut(N("oi.ItemTake BataryServer")));
        Plan.Add(WaitWalkAgain(5f));
        Plan.Add(Go(N("oi.ItemTake BataryServer")));
        Plan.Add(Use(N("oi.ItemTake BataryServer")));
        Plan.Add(WaitWalkAgain(8f));
        Plan.Add(EnsureRoom("kuchnia"));
        Plan.Add(WaitFor("lodówka do użycia", () => Targets.All.Any(t => t.Kind == TargetKind.Interactive && t.Name == N("oi.Fridge/DoorDown")), 15f));
        Plan.Add(Go(N("oi.Fridge/DoorDown")));
        Plan.Add(Use(N("oi.Fridge/DoorDown")));
        Plan.Add(KeyHintE());
        Plan.Add(WaitWalkAgain(10f));
#if FULL
        Plan.Add(WaitForSoft("literki na podłodze", () => { Targets.RefreshNow(); return Targets.All.Any(t => t.Name == N("oi.Quest 5/InteractiveChars")); }, 10f));
        if (FullPlayAutopilot.Variant("zostan"))
        {
            Plan.Add(WaitForSoft("zdanie o literkach brzmi", () => Story.SceneBeats.HasFired("letters_fall") || Story.SceneBeats.HasFired("letters_floor"), 8f));
            Plan.Add(Sleep(0.8f));
            Plan.Add(Do("lewy Ctrl w trakcie zdania o literkach", () => Keys.Inject(KeyCode.LeftControl)));
            Plan.Add(WaitForSoft("zdanie o literkach wybrzmiało po uciszeniu", () => Story.SceneBeats.IsHeard("letters_fall") || Story.SceneBeats.IsHeard("letters_floor"), 20f));
        }
        Plan.Add(Do("F1 przy lodówce", () => Keys.Inject(Keys.Info1)));
        Plan.Add(Sleep(1.0f));
        Plan.Add(RemoteMust(N("oi.Quest 5/InteractiveChars")));
        Plan.Add(WaitWalkAgain(10f));
        Plan.Add(WaitQuiet(10f));
#endif
        Plan.Add(EnsureRoom("sypialnia"));
        Plan.Add(Do("F3 z bateriami", () => Keys.Inject(Keys.Info3)));
        Plan.Add(Sleep(0.8f));
        for (int i = 1; i <= 4; i++)
        {
            Plan.Add(Go(N("oi.BlockBatary " + i)));
            Plan.Add(Use(N("oi.BlockBatary " + i)));
            Plan.Add(WaitWalkAgain(12f));
        }
        Plan.Add(WaitFor("cel 6", () => Hint() == 6, 10f));
        Plan.Add(WaitQuiet(15f));
        Plan.Add(Do("zużyta strefa nie jest przejściem", () =>
        {
            bool listed = Targets.All.Any(t => Match(t, PortalKey));
            Log(listed ? "TEST-STEP-FAIL" : "TEST-STEP", $"przed drugim uruchomieniem przejście na liście: {listed}");
        }));
        Plan.Add(Go(N("oi.WireButtonStart/ButtonStart")));
        Plan.Add(Use(N("oi.WireButtonStart/ButtonStart")));
        Plan.Add(WaitWalkAgain(6f));
        Plan.Add(WaitFor("przejście gotowe drugi raz", () => Targets.All.Any(t => Match(t, PortalKey)), 15f));
        Plan.Add(Pass(PortalKey, null, zone: true));
        Plan.Add(WaitFor("zmiana sceny", () => SceneKind.BuildIndex > SceneKind.SecondLocationIndex, 30f));
    }

    private static int Hint()
    {
        try { return WorldRefs.World?.indexHint ?? -1; } catch { return -1; }
    }

    private static Step Do(string name, Action a) => new() { Name = name, Run = () => { a(); return St.Done; } };

    private static Step Sleep(float s)
    {
        float until = 0f;
        return new Step { Name = $"czekanie {s:F1} s", Init = () => until = Now + s, Run = () => Now >= until ? St.Done : St.Running };
    }

    private static Step WaitFor(string name, Func<bool> cond, float timeout) =>
        new() { Name = "czekanie: " + name, Timeout = timeout, Run = () => cond() ? St.Done : St.Running };

    private static Step WaitForSoft(string name, Func<bool> cond, float timeout) =>
        new() { Name = "czekanie: " + name, Timeout = timeout, Soft = true, Run = () => cond() ? St.Done : St.Running };

    private static Step WaitQuiet(float max)
    {
        float quietSince = -1f;
        return new Step
        {
            Name = "cisza chronionej mowy",
            Timeout = max,
            Soft = true,
            Init = () => quietSince = -1f,
            Run = () =>
            {
                if (Speech.ProtectedBusy()) { quietSince = -1f; return St.Running; }
                if (quietSince < 0f) quietSince = Now;
                return Now - quietSince > 0.3f ? St.Done : St.Running;
            },
        };
    }

    private static Step WaitWalkAgain(float max)
    {
        float since = -1f;
        return new Step
        {
            Name = "postać znów wolna",
            Timeout = max,
            Soft = true,
            Init = () => since = -1f,
            Run = () =>
            {
                if (GameplayGate.Mode != GameplayMode.Walk || Interact.Busy || ReactionWatcher.Watching) { since = -1f; return St.Running; }
                if (since < 0f) since = Now;
                return Now - since > 0.5f ? St.Done : St.Running;
            },
        };
    }

    private static Func<St> SelectRun(string want, Func<int> presses, Action press, Func<bool> mayWait)
    {
        return () =>
        {
            var sel = WalkNav.Selected;
            if (Match(sel, want)) return St.Done;
            Targets.RefreshNow();
            var t = Targets.All.FirstOrDefault(x => Match(x, want));
            if (t == null) return mayWait() ? St.Running : St.Failed;
            if (presses() > 80) return St.Failed;
            press();
            if (WalkNav.Group != t.Group) Keys.Inject(Keys.ItemNext, null, KeyCode.LeftShift);
            else Keys.Inject(Keys.ItemNext);
            return St.Running;
        };
    }

    private static Step Select(string want)
    {
        int presses = 0;
        float start = 0f;
        var run = SelectRun(want, () => presses, () => presses++, () => Now - start < 8f);
        return new Step { Name = "wybór: " + want, Timeout = 25f, Init = () => { presses = 0; start = Now; }, Run = run };
    }

    private static Step Go(string want)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "idź do: " + want,
            Timeout = 75f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 8f); },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                    {
                        var r = select();
                        if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma celu: {want}"); DumpState(); return St.Failed; }
                        if (r == St.Running) return St.Running;
                        if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                        if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                        if (Locomotion.LastResult == "arrived") return St.Done;
                        Log("TEST-STEP-FAIL", $"marsz do {want}: {Locomotion.LastResult}");
                        Log("TEST-FALLBACK", $"teleport do {want}");
                        InjectTeleport();
                        stage = 2; at = Now;
                        return St.Running;
                    default:
                        if (Locomotion.Active || Now - at < 0.6f) return St.Running;
                        return St.Done;
                }
            },
        };
    }

    private static bool _bathLockBefore, _bathCabinetBefore, _bathAfterStep;
    private static float _bathMarchAt = -1f;

    private const string CabinetFurnitureKey = "f:lazienka.szafka";

    private static bool BathroomLocked()
    {
        try { return Profile?.Go("House/HouseGame Tamagotchi/House/DoorPhysic Bedroom-Toilet")?.GetComponent<ObjectDoor>()?.lockDoor ?? false; }
        catch { return false; }
    }

    private static bool CabinetUsable() =>
        Targets.All.Any(t => t.Kind == TargetKind.Interactive && t.Name == N("oi.Scarf/Door"));

    private static string _followKey;
    private static bool _followSelected;
    private static readonly HashSet<string> FakeDoorLogged = new();

    private static void Watch()
    {
        try
        {
            if (_followKey != null && !_followSelected && Furniture.MovedTo(_followKey) == null)
            {
                var f = Targets.ByKey(_followKey);
                if (f != null)
                {
                    WalkNav.Select(f);
                    _followSelected = true;
                    Log("TEST-STEP", $"NAV-FOLLOW: zaznaczony mebel {f.Name}, grupa {WalkNav.Group}");
                }
            }
            string room = Targets.PlayerRoom;
            if (room == null) return;
            foreach (var t in Targets.All)
            {
                if (t.Kind != TargetKind.FakeDoor || t.Room == null || t.Room == room) continue;
                if (FakeDoorLogged.Add(t.Key + "@" + room))
                    Log("TEST-STEP-FAIL", $"FAKEDOOR: {t.Name} z miejsca {t.Room} na liście w miejscu {room}");
            }
        }
        catch { }
    }

    private static Step SelectionFollowCheck()
    {
        int stage = 0;
        float at = 0f;
        string moved = null;
        return new Step
        {
            Name = "zaznaczenie za meblem, który przeszedł do rzeczy",
            Timeout = 15f,
            Soft = true,
            Init = () => { stage = 0; moved = null; },
            Run = () =>
            {
                if (stage == 0)
                {
                    if (!_followSelected)
                    {
                        Log("TEST-STEP-FAIL", "NAV-FOLLOW: mebel nie był zaznaczony, zanim przeszedł do rzeczy");
                        _followKey = null;
                        return St.Done;
                    }
                    moved = Furniture.MovedTo(_followKey);
                    if (moved == null) return St.Running;
                    Log("TEST-STEP", $"NAV-FOLLOW: mebel przeszedł do rzeczy, grupa przed Page Down {WalkNav.Group}");
                    Keys.Inject(Keys.ItemNext);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Now - at < 0.4f) return St.Running;
                var sel = WalkNav.Selected;
                bool ok = sel != null && sel.Key == WalkNav.LastReadKey && sel.Key == moved && WalkNav.Group == TargetGroup.Things;
                Log(ok ? "TEST-STEP" : "TEST-STEP-FAIL",
                    $"NAV-FOLLOW: przeczytany {WalkNav.LastReadKey}, zaznaczony {sel?.Key} ({sel?.Name}), grupa {WalkNav.Group}, rzecz po meblu {moved}: {(ok ? "zgodne" : "NIEZGODNE")}");
                _followKey = null;
                return St.Done;
            },
        };
    }

    private static Step PlatformDry(string label)
    {
        PathPlanner.Job job = null;
        PlanGoal goal = null;
        Target table = null;
        Vector3 from = Vector3.zero;
        bool started = false;
        return new Step
        {
            Name = "stolik ze stóp przy platformie: " + label,
            Timeout = 30f,
            Init = () => { job = null; goal = null; table = null; started = false; },
            Run = () =>
            {
                if (!started)
                {
                    started = true;
                    Targets.RefreshNow();
                    table = Targets.ByKey("f:sypialnia.stolik");
                    if (table == null) { Log("TEST-STEP-FAIL", $"PLATFORM-DRY {label}: stolika nie ma na liście (pokój {Targets.PlayerRoom})"); return St.Done; }
                    float y = WorldRefs.FeetOrZero.y;
                    PathPlanner.Sync();
                    from = new Vector3(-6.5f, y, 1.45f);
                    foreach (var c in new[] { new Vector3(-6.5f, y, 1.45f), new Vector3(-6.6f, y, 1.35f), new Vector3(-6.4f, y, 1.3f), new Vector3(-7.0f, y, 1.4f) })
                        if (PathPlanner.CellFree(c)) { from = c; break; }
                    goal = Furniture.ApproachGoal(table, from);
                    job = new PathPlanner.Job(from, goal);
                    return St.Running;
                }
                job.Step(PathPlanner.BudgetPerFrame);
                if (!job.Done) return St.Running;
                var r = job.Result;
                var plat = Profile?.PlatformFootprint();
                Box3? zone = null;
                try
                {
                    var z = Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Zone)?.Zone;
                    if (z != null && WorldRefs.Alive(z) && z.enabled) zone = Geo.BoxOf(z.bounds);
                }
                catch { }
                bool OnPlatform(Vector3 p)
                {
                    if (!plat.HasValue) return false;
                    var c = plat.Value.Center;
                    float rad = Mathf.Min(plat.Value.Size.x, plat.Value.Size.z) * 0.5f;
                    float dx = p.x - c.x, dz = p.z - c.z;
                    return Mathf.Sqrt(dx * dx + dz * dz) < rad;
                }
                bool TouchesZone(Vector3 p) => zone.HasValue && zone.Value.FlatDistance(p) < PathPlanner.BodyRadius;
                bool bad(Vector3 p) => OnPlatform(p) || TouchesZone(p);
                var pts = new List<Vector3>();
                for (int i = 1; i < r.Corners.Count; i++)
                {
                    var a = r.Corners[i - 1]; var b = r.Corners[i];
                    int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.1f));
                    for (int k = 1; k <= n; k++) pts.Add(Vector3.Lerp(a, b, (float)k / n));
                }
                int badPts = pts.Count(bad);
                bool goalBad = bad(goal.Point);
                var start = r.Corners.Count > 0 ? r.Corners[0] : from;
                bool startBad = bad(start);
                var end = r.Corners.Count > 0 ? r.Corners[^1] : from;
                bool reached = r.Success || (r.Partial && table.FlatDistance(end) <= goal.Reach + 0.35f && Furniture.SeesBox(table, end));
                bool ok = plat.HasValue && !goalBad && !startBad && badPts == 0 && reached;
                Log(ok ? "TEST-STEP" : "TEST-STEP-FAIL",
                    $"PLATFORM-DRY {label}: stopy {from.x:F2};{from.z:F2}, start trasy {start.x:F2};{start.z:F2}{(startBad ? " (NA PLATFORMIE)" : string.Empty)}, punkt {goal.Point.x:F2};{goal.Point.z:F2}, trasa {(r.Success ? "pełna" : r.Partial ? "częściowa" : "brak")} {r.Length:F1} m do {end.x:F2};{end.z:F2}, "
                    + $"platforma {(plat.HasValue ? plat.Value.ToString() : "brak")}, strefa {(zone.HasValue ? "aktywna" : "brak")}, "
                    + $"punkt na platformie albo przy strefie: {(goalBad ? "tak" : "nie")}, takich punktów trasy {badPts} z {pts.Count}");
                return St.Done;
            },
        };
    }

    private static Step GoFarthestFurniture(string room)
    {
        int stage = 0, presses = 0, tries = 0;
        float start = 0f, at = 0f;
        string want = null;
        Func<St> select = null;
        return new Step
        {
            Name = "idź do najdalszego mebla: " + room,
            Timeout = 60f,
            Init = () => { stage = 0; presses = 0; tries = 0; want = null; },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                    {
                        if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        Targets.RefreshNow();
                        var feet = WorldRefs.FeetOrZero;
                        var far = Targets.InGroup(TargetGroup.Furniture).OrderByDescending(t => t.FlatDistance(feet)).FirstOrDefault();
                        if (far == null) { Log("TEST-STEP-FAIL", $"{room}: brak mebli na liście"); DumpState(); return St.Failed; }
                        want = "key:" + far.Key;
                        _bathMarchAt = Now;
                        Log("TEST-STEP", $"{room}: najdalszy mebel {far.Name}, {far.FlatDistance(feet):F2} m, stopy {feet.x:F2};{feet.z:F2}");
                        presses = 0; start = Now;
                        select = SelectRun(want, () => presses, () => presses++, () => Now - start < 5f);
                        stage = 1;
                        return St.Running;
                    }
                    case 1:
                    {
                        var r = select();
                        if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma mebla: {want}"); DumpState(); return St.Failed; }
                        if (r == St.Running || GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                        tries++;
                        stage = 2; at = Now;
                        return St.Running;
                    }
                    default:
                    {
                        if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                        string res = Locomotion.LastResult ?? "-";
                        var feet = WorldRefs.FeetOrZero;
                        if (res == "arrived")
                        {
                            Log("TEST-STEP", $"marsz do mebla w głębi: arrived, stopy {feet.x:F2};{feet.z:F2}");
                            return St.Done;
                        }
                        if (res.StartsWith("stopped:tryb", StringComparison.Ordinal) && tries < 2)
                        {
                            if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                            Log("TEST-STEP", $"marsz do mebla w głębi: {res} w {feet.x:F2};{feet.z:F2}; gra oddała postać, jeszcze raz");
                            presses = 0; start = Now;
                            stage = 1;
                            return St.Running;
                        }
                        Log("TEST-STEP-FAIL", $"marsz do mebla w głębi: {res}");
                        return St.Failed;
                    }
                }
            },
        };
    }

    private static Step Use(string want)
    {
        int stage = 0, presses = 0, clicks = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "użyj: " + want,
            Timeout = 40f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 8f); },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                    {
                        var r = select();
                        if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma celu do użycia: {want}"); DumpState(); return St.Failed; }
                        if (r == St.Running) return St.Running;
                        if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        clicks = Interact.Clicks;
                        Keys.Inject(Keys.Use);
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                        if (Interact.Clicks > clicks) { Log("TEST-STEP", $"użyte: {want}"); return St.Done; }
                        if (Interact.Busy || Now - at < 1.2f) return St.Running;
                        Log("TEST-STEP-FAIL", $"Enter nie użył: {want}");
                        Log("TEST-FALLBACK", $"G na {want}");
                        InjectRemote();
                        stage = 2; at = Now;
                        return St.Running;
                    default:
                        if (Interact.Clicks > clicks) return St.Done;
                        return Now - at < 1.0f ? St.Running : St.Failed;
                }
            },
        };
    }

    private static Step Remote(string want)
    {
        int stage = 0, presses = 0, clicks = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "G: " + want,
            Timeout = 20f,
            Soft = true,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 3f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r != St.Done) return r;
                    clicks = Interact.Clicks;
                    InjectRemote();
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Interact.Clicks > clicks) return St.Done;
                return Now - at < 1.5f ? St.Running : St.Failed;
            },
        };
    }

    private static Step RemoteMust(string want)
    {
        int stage = 0, presses = 0, clicks = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "G (jak Les): " + want,
            Timeout = 25f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 8f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma celu do G: {want}"); DumpState(); return St.Failed; }
                    if (r != St.Done) return r;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    clicks = Interact.Clicks;
                    InjectRemote();
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Interact.Clicks > clicks) { Log("TEST-STEP", $"G użyło: {want}"); return St.Done; }
                if (Now - at < 1.5f) return St.Running;
                Log("TEST-STEP-FAIL", $"G nie użyło: {want}");
                return St.Failed;
            },
        };
    }

    private static Step Pass(string want, string expectRoom, bool zone = false)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f, doneAt = -1f;
        Func<St> select = null;
        DoorDef door = null;
        return new Step
        {
            Name = "przejdź: " + want,
            Timeout = 80f,
            Init = () => { stage = 0; presses = 0; start = Now; door = null; doneAt = -1f; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 8f); },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                    {
                        var r = select();
                        if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma przejścia: {want}"); DumpState(); return St.Failed; }
                        if (r == St.Running) return St.Running;
                        if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        door = WalkNav.Selected?.Door;
                        Keys.Inject(Keys.Use, null, KeyCode.LeftShift);
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                        if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                        if (doneAt < 0f) doneAt = Now;
                        Targets.RefreshNow();
                        if (!zone && expectRoom != null && Targets.PlayerRoom != expectRoom && Now - doneAt < 0.8f) return St.Running;
                        if (zone)
                        {
                            if (GameplayGate.Mode == GameplayMode.Hold || Locomotion.LastResult == "arrived") return St.Done;
                            Log("TEST-STEP-FAIL", $"wejście w {want}: {Locomotion.LastResult}");
                            Log("TEST-FALLBACK", $"teleport do {want}");
                            InjectTeleport();
                            stage = 3; at = Now;
                            return St.Running;
                        }
                        if (Locomotion.LastResult == "arrived" && (expectRoom == null || Targets.PlayerRoom == expectRoom)) return St.Done;
                        Log("TEST-STEP-FAIL", $"przejście {want}: {Locomotion.LastResult}, pokój {Targets.PlayerRoom}");
                        if (door != null && expectRoom != null)
                        {
                            var pm = WorldRefs.PlayerMove;
                            var exit = door.RoomB == expectRoom ? door.Center + door.Normal * 1.0f : door.Center - door.Normal * 1.0f;
                            try { pm.TeleportPlayer(exit, Geo.Bearing(door.Center, exit)); Log("TEST-FALLBACK", $"przesunięcie testowe za {want}"); }
                            catch (Exception ex) { ModLog.Call("TeleportPlayer (test)", ex); }
                        }
                        stage = 2; at = Now;
                        return St.Running;
                    case 2:
                        return Now - at < 1.0f ? St.Running : St.Done;
                    default:
                        if (Now - at < 1.5f) return St.Running;
                        if (GameplayGate.Mode != GameplayMode.Hold)
                        {
                            var t = Targets.All.FirstOrDefault(x => Match(x, want));
                            var pm = WorldRefs.PlayerMove;
                            if (t != null && pm != null)
                            {
                                try { pm.TeleportPlayer(new Vector3(t.Center.x, 0f, t.Center.z), pm.rotX); Log("TEST-FALLBACK", $"przesunięcie testowe w {want}"); }
                                catch { }
                            }
                        }
                        return St.Done;
                }
            },
        };
    }

    private static readonly string[] RoomOrder = { "łazienka", "sypialnia", "salon", "kuchnia" };

    private static Step EnsureRoom(string room)
    {
        int stage = 0, presses = 0, hops = 0;
        float start = 0f, at = 0f, doneAt = -1f;
        Func<St> select = null;
        string next = null;
        DoorDef door = null;
        return new Step
        {
            Name = "do pokoju: " + room,
            Timeout = 120f,
            Init = () => { stage = 0; hops = 0; },
            Run = () =>
            {
                Targets.RefreshNow();
                string cur = Targets.PlayerRoom;
                switch (stage)
                {
                    case 0:
                    {
                        if (cur == room) return St.Done;
                        if (hops > 5) return St.Failed;
                        int i = Array.IndexOf(RoomOrder, cur), j = Array.IndexOf(RoomOrder, room);
                        if (i < 0 || j < 0) { Log("TEST-STEP-FAIL", $"pokój {cur} poza planem domu"); return St.Failed; }
                        next = RoomOrder[i + Math.Sign(j - i)];
                        string want = DoorTo(next);
                        presses = 0; start = Now;
                        select = SelectRun(want, () => presses, () => presses++, () => Now - start < 5f);
                        stage = 1;
                        return St.Running;
                    }
                    case 1:
                    {
                        var r = select();
                        if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma drzwi do: {next}"); DumpState(); return St.Failed; }
                        if (r == St.Running || GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        door = WalkNav.Selected?.Door;
                        Keys.Inject(Keys.Use, null, KeyCode.LeftShift);
                        stage = 2; at = Now; doneAt = -1f; hops++;
                        return St.Running;
                    }
                    default:
                    {
                        if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                        if (doneAt < 0f) doneAt = Now;
                        if (cur != next && Now - doneAt < 0.8f) return St.Running;
                        if (cur != next)
                        {
                            Log("TEST-STEP-FAIL", $"przejście do {next}: {Locomotion.LastResult}, pokój {cur}");
                            var pm = WorldRefs.PlayerMove;
                            if (door != null && pm != null)
                            {
                                var exit = door.RoomB == next ? door.Center + door.Normal * 1.0f : door.Center - door.Normal * 1.0f;
                                try { pm.TeleportPlayer(exit, Geo.Bearing(door.Center, exit)); Log("TEST-FALLBACK", $"przesunięcie testowe do: {next}"); }
                                catch (Exception ex) { ModLog.Call("TeleportPlayer (test)", ex); }
                            }
                        }
                        stage = 0;
                        return St.Running;
                    }
                }
            },
        };
    }

    private static Step PassExpectBlocked(string want)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "blokada: " + want,
            Timeout = 40f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 5f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r != St.Done) return r;
                    Keys.Inject(Keys.Use, null, KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                bool blocked = (Locomotion.LastResult ?? string.Empty).Contains("blokada");
                Log("TEST-STEP", $"blokada w przejściu: wynik {Locomotion.LastResult}");
                return blocked ? St.Done : St.Failed;
            },
        };
    }

    private static Step TeleportInRoom(string want)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "teleport w pokoju: " + want,
            Timeout = 20f,
            Soft = true,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 3f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r != St.Done) return r;
                    InjectTeleport();
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 0.5f) return St.Running;
                return Locomotion.LastResult == "teleport" ? St.Done : St.Failed;
            },
        };
    }

    private static Step TeleportExpectCut(string want)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "teleport z ucięciem na strefie: " + want,
            Timeout = 20f,
            Soft = true,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 5f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r != St.Done) return r;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    InjectTeleport();
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 0.6f) return St.Running;
                bool cut = Locomotion.LastResult == "teleport" && Locomotion.LastTeleportCut;
                Log(cut ? "TEST-STEP" : "TEST-STEP-FAIL", $"teleport do {want}: wynik {Locomotion.LastResult}, ucięty na strefie {Locomotion.LastTeleportCut}");
                return St.Done;
            },
        };
    }

    private static Step DryTeleportZone()
    {
        return Do("teleport na sucho przez strefę wejścia do sypialni", () =>
        {
            var a = new Vector3(-3.0f, 0f, 0.6f);
            var b = new Vector3(-7.0f, 0f, 0.6f);
            string z = EventZones.FirstCrossed(a, b, out Vector3 e);
            if (z != null) Log("TELEPORT-TRIGGER", $"na sucho: odcinek salon–sypialnia przecina strefę {z} w {e.x:F2};{e.z:F2}");
            else Log("TEST-STEP", "na sucho: brak strefy na odcinku (strefa jeszcze wyłączona albo już zużyta)");
        });
    }

    private static Step KeyHintE()
    {
        int stage = 0;
        float at = 0f;
        return new Step
        {
            Name = "podpowiedź E",
            Timeout = 30f,
            Init = () => { stage = 0; },
            Run = () =>
            {
                if (stage == 0)
                {
                    var h = KeyHintWatcher.VisibleComponent();
                    if (h == null) return St.Running;
                    Keys.Inject(Keys.Use);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (stage == 1)
                {
                    if (Now - at < 0.6f) return St.Running;
                    var h = KeyHintWatcher.VisibleComponent();
                    if (h == null) return St.Failed;
                    try { h.KeyDown(); Log("TEST-STEP", "Interface_KeyHint_Key.KeyDown() zamiast E gry"); }
                    catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown", ex); return St.Failed; }
                    stage = 2; at = Now;
                    return St.Running;
                }
                return Now - at < 1.5f ? St.Running : St.Done;
            },
        };
    }

    private static Step TargetsReport(string room)
    {
        return Do("cele w miejscu: " + room, () =>
        {
            Targets.RefreshNow();
            var feet = WorldRefs.FeetOrZero;
            var sb = new StringBuilder();
            sb.AppendLine($"pokój moda {Targets.PlayerRoom}, oczekiwany {room}; rotX {Look.Yaw:F0}");
            foreach (var t in Targets.All)
            {
                float d = t.FlatDistance(feet);
                var p = t.ClosestPoint(feet);
                float bearing = Geo.Bearing(feet, p);
                int hour = Geo.Hour(bearing - Look.Yaw);
                sb.AppendLine($"  {WalkNav.ReadText(t)} | wyliczone: {d:F2} m, kurs {bearing:F0}, godzina {hour} | {t.Kind} {t.Path}");
            }
            ModLog.Block("TEST-TARGETS", sb.ToString());
            var furn = Targets.InGroup(TargetGroup.Furniture).ToList();
            Log("TEST-FURN", $"{room}: {furn.Count} | " + string.Join("; ", furn.OrderBy(t => t.FlatDistance(feet)).Select(t => $"{t.Name} {t.FlatDistance(feet):F1} m")));
            if (Targets.PlayerRoom != room) Log("TEST-STEP-FAIL", $"pokój {Targets.PlayerRoom}, oczekiwany {room}");
        });
    }

    private static Step KeysTest()
    {
        var keys = new List<(string Name, KeyCode Key, KeyCode[] Held, float Wait)>
        {
            ("Page Down", Keys.ItemNext, Array.Empty<KeyCode>(), 0.3f),
            ("Page Up", Keys.ItemPrev, Array.Empty<KeyCode>(), 0.3f),
            ("Shift z Page Down", Keys.ItemNext, new[] { KeyCode.LeftShift }, 0.3f),
            ("Shift z Page Down", Keys.ItemNext, new[] { KeyCode.LeftShift }, 0.3f),
            ("Shift z Page Up", Keys.ItemPrev, new[] { KeyCode.LeftShift }, 0.3f),
            ("Home", Keys.ItemRead, Array.Empty<KeyCode>(), 0.3f),
            ("End", Keys.ItemDescribe, Array.Empty<KeyCode>(), 0.3f),
            ("B", Keys.Where, Array.Empty<KeyCode>(), 0.3f),
            ("F1", Keys.Info1, Array.Empty<KeyCode>(), 0.7f),
            ("F1 dwa razy", Keys.Info1, Array.Empty<KeyCode>(), 0.05f),
            ("F1 dwa razy (drugie)", Keys.Info1, Array.Empty<KeyCode>(), 0.7f),
            ("F2", Keys.Info2, Array.Empty<KeyCode>(), 0.7f),
            ("F2 dwa razy", Keys.Info2, Array.Empty<KeyCode>(), 0.05f),
            ("F2 dwa razy (drugie)", Keys.Info2, Array.Empty<KeyCode>(), 0.7f),
            ("F3", Keys.Info3, Array.Empty<KeyCode>(), 0.7f),
            ("F3 dwa razy", Keys.Info3, Array.Empty<KeyCode>(), 0.05f),
            ("F3 dwa razy (drugie)", Keys.Info3, Array.Empty<KeyCode>(), 0.7f),
            ("F4", Keys.Info4, Array.Empty<KeyCode>(), 0.7f),
            ("F4 dwa razy", Keys.Info4, Array.Empty<KeyCode>(), 0.05f),
            ("F4 dwa razy (drugie)", Keys.Info4, Array.Empty<KeyCode>(), 0.7f),
            ("Z", Keys.Crouch, Array.Empty<KeyCode>(), 0.5f),
            ("Enter na pierwszym celu", Keys.Use, Array.Empty<KeyCode>(), 1.6f),
            ("G na meblu", Keys.RemoteUse, Array.Empty<KeyCode>(), 0.8f),
            ("Shift z ukośnikiem", Keys.TurnBack, new[] { KeyCode.LeftShift }, 4.5f),
            ("lewy nawias", Keys.HistoryBack, Array.Empty<KeyCode>(), 0.3f),
            ("prawy nawias", Keys.HistoryForward, Array.Empty<KeyCode>(), 0.3f),
        };
        int idx = -1;
        int spoken = 0;
        float at = 0f;
        return new Step
        {
            Name = "klawisze moda w chodzeniu",
            Timeout = 90f,
            Init = () => { idx = -1; at = 0f; },
            Run = () =>
            {
                if (idx >= 0)
                {
                    var (name, _, _, wait) = keys[idx];
                    bool said = Speech.SpokenCount > spoken || Speech.QueueLength > 0;
                    if (!said && Now - at < Math.Max(1.0f, wait)) return St.Running;
                    if (!said) Log("SILENT-KEY", name);
                    else if (Now - at < wait) return St.Running;
                }
                idx++;
                if (idx >= keys.Count) return St.Done;
                var k = keys[idx];
                spoken = Speech.SpokenCount;
                at = Now;
                Keys.Inject(k.Key, null, k.Held);
                return St.Running;
            },
        };
    }

    private static Step RotationTest()
    {
        int stage = 0, n = 0;
        float yaw0 = 0f, at = 0f;
        return new Step
        {
            Name = "obroty",
            Timeout = 40f,
            Init = () => { stage = 0; n = 0; },
            Run = () =>
            {
                if (Now < at) return St.Running;
                switch (stage)
                {
                    case 0: yaw0 = Look.Yaw; stage = 1; n = 0; return St.Running;
                    case 1:
                        if (n < 12) { Keys.Inject(Keys.TurnRight); n++; at = Now + 0.15f; return St.Running; }
                        Log("TEST-ROT", $"12 kropek: {yaw0:F1} -> {Look.Yaw:F1}, różnica {Geo.Delta(yaw0, Look.Yaw):F1}");
                        if (Mathf.Abs(Geo.Delta(yaw0, Look.Yaw)) > 1f) Log("TEST-STEP-FAIL", "12 kropek nie wraca do kursu");
                        stage = 2; n = 0; yaw0 = Look.Yaw; return St.Running;
                    case 2:
                        if (n < 3) { Keys.Inject(Keys.TurnLeft); n++; at = Now + 0.15f; return St.Running; }
                        Log("TEST-ROT", $"3 przecinki: różnica {Geo.Delta(yaw0, Look.Yaw):F1}");
                        if (Mathf.Abs(Geo.Delta(yaw0, Look.Yaw) + 90f) > 1f) Log("TEST-STEP-FAIL", "3 przecinki to nie -90");
                        yaw0 = Look.Yaw; Keys.Inject(Keys.TurnBack); stage = 3; at = Now + 0.2f; return St.Running;
                    case 3:
                        Log("TEST-ROT", $"ukośnik: różnica {Geo.Delta(yaw0, Look.Yaw):F1}");
                        if (Mathf.Abs(Mathf.Abs(Geo.Delta(yaw0, Look.Yaw)) - 180f) > 1f) Log("TEST-STEP-FAIL", "ukośnik to nie 180");
                        Keys.Inject(Keys.TurnBack); stage = 4; at = Now + 0.2f; return St.Running;
                    default:
                        return St.Done;
                }
            },
        };
    }

    private static Step FaceTest()
    {
        List<Target> list = null;
        int idx = -1, frames = 0;
        return new Step
        {
            Name = "zwrot do każdej rzeczy",
            Timeout = 60f,
            Soft = true,
            Init = () => { list = null; idx = -1; },
            Run = () =>
            {
                if (list == null)
                {
                    Targets.RefreshNow();
                    list = Targets.All.Where(t => t.Group == TargetGroup.Things && t.Go != null && t.Col != null).ToList();
                }
                if (idx >= 0)
                {
                    var pm = WorldRefs.PlayerMove;
                    GameObject cast = null;
                    try { cast = pm?.objectCast; } catch { }
                    var hit = Look.TargetFor(cast);
                    if (hit != null && hit.Key == list[idx].Key)
                    {
                        Log("TEST-FACE", $"ok {list[idx].Name} po {frames} klatkach");
                    }
                    else if (++frames < 30) return St.Running;
                    else Log("TEST-FACE", $"FAIL {list[idx].Name}: wzrok trafia w {(cast == null ? "nic" : UiText.PathOf(cast))}");
                }
                idx++;
                frames = 0;
                if (idx >= list.Count) return St.Done;
                WalkNav.Select(list[idx]);
                Keys.Inject(Keys.ItemDescribe, null, KeyCode.LeftShift);
                return St.Running;
            },
        };
    }

    private static Step DryRoutes(string room)
    {
        List<Target> list = null;
        int idx = -1;
        PathPlanner.Job job = null;
        PlanGoal goal = null;
        return new Step
        {
            Name = "trasy na sucho: " + room,
            Timeout = 120f,
            Soft = true,
            Init = () => { list = null; idx = -1; job = null; },
            Run = () =>
            {
                var feet = WorldRefs.FeetOrZero;
                if (list == null)
                {
                    Targets.RefreshNow();
                    list = Targets.All.Where(t => t.Kind == TargetKind.Interactive || t.Kind == TargetKind.State
                                                  || t.Kind == TargetKind.Door || t.Kind == TargetKind.Furniture).ToList();
                }
                if (job != null)
                {
                    job.Step(PathPlanner.BudgetPerFrame);
                    if (!job.Done) return St.Running;
                    var r = job.Result;
                    var t0 = list[idx];
                    string reach = string.Empty;
                    if (t0.Kind == TargetKind.Furniture)
                    {
                        bool ok = r.Success;
                        if (!ok && r.Partial && r.Corners.Count > 0)
                        {
                            var end = r.Corners[^1];
                            ok = t0.FlatDistance(end) <= goal.Reach + 0.35f && Furniture.SeesBox(t0, end);
                        }
                        reach = ok ? ", mebel w zasięgu" : ", mebel POZA ZASIĘGIEM";
                    }
                    Log("WALK-PATH-DRY", $"{(t0.Kind == TargetKind.Furniture ? "mebel " : string.Empty)}{t0.Name}: {(r.Success ? "pełna" : r.Partial ? "częściowa" : "brak")}, {r.Length:F1} m, narożników {r.Corners.Count}, {r.Seconds * 1000f:F0} ms, zapytań {r.Queries}{reach}");
                    job = null;
                }
                idx++;
                if (idx >= list.Count) return St.Done;
                goal = Locomotion.GoalFor(list[idx], feet);
                job = new PathPlanner.Job(feet, goal);
                return St.Running;
            },
        };
    }

    private static Step InterruptTest(string want)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "marsz przerwany strzałką: " + want,
            Timeout = 30f,
            Soft = true,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 5f); },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                    {
                        var r = select();
                        if (r != St.Done) return r;
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                        if (!Locomotion.Active || Now - at < 1.2f) return Now - at > 5f ? St.Failed : St.Running;
                        Keys.Inject(KeyCode.UpArrow);
                        stage = 2; at = Now;
                        return St.Running;
                    default:
                        if (Locomotion.Active) return Now - at > 2f ? St.Failed : St.Running;
                        int mv = -9;
                        try { mv = WorldRefs.PlayerMove.moveV; } catch { }
                        Log("TEST-STEP", $"marsz przerwany: wynik {Locomotion.LastResult}, moveV {mv}");
                        return St.Done;
                }
            },
        };
    }
}
