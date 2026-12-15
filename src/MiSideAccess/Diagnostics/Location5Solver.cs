#if FULL
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location5;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location5Solver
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

    public static int HardFails { get; private set; }

    public static float PlanEndedFor => _built && _i >= Plan.Count ? Now - _stepAt : 0f;
    public static string AbortReason { get; private set; }

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static Location5Profile Profile => SceneProfiles.Current as Location5Profile;
    private static string S(string key) => Location5Strings.Get(key);

    private static bool Match(Target t, string want) =>
        t != null && (want.StartsWith("key:", StringComparison.Ordinal) ? t.Key == want.Substring(4) : TestText.Same(t.Name, want) || (t.Name != null && t.Name.StartsWith(want + " (", StringComparison.Ordinal)));

    private static string DoorTo(string room)
    {
        var info = SceneProfiles.Current?.Room(room);
        return Strings.T("walk.door_to", info?.Genitive ?? room);
    }

    private const string MitaKey = "key:char:mita";
    private const string LegsKey = "key:char:legs";

    private static string _action = "start";
    private static float _actionAt;

    private static void Act(string what) { _action = what; _actionAt = Now; }

    private static void Press(KeyCode key, string action, params KeyCode[] held)
    {
        Keys.Inject(key, null, held);
        Act(action);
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
        if (r == St.Failed && !s.Soft) { Log("TEST-STEP-FAIL", s.Name); HardFails++; }
        Next();
    }

    private static void Next()
    {
        _i++;
        _stepAt = Now;
        if (_i >= Plan.Count) { Log("TEST-STEP", "scena 7: koniec planu"); return; }
        Log("TEST-STEP", $"scena 7 {_i + 1}/{Plan.Count}: {Plan[_i].Name}");
        try { Plan[_i].Init?.Invoke(); } catch { }
    }

    public static void DumpState()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"krok {_i + 1}/{Plan.Count}: {(_i >= 0 && _i < Plan.Count ? Plan[_i].Name : "-")}");
        sb.AppendLine($"tryb {GameplayGate.Mode} ({GameplayGate.Reason}), pokój {Targets.PlayerRoom}, marsz {Locomotion.Active}/{Locomotion.LastResult}");
        var f = WorldRefs.Feet;
        if (f.HasValue) sb.AppendLine($"stopy {f.Value.x:F2};{f.Value.y:F2};{f.Value.z:F2}, rotX {Look.Yaw:F0}, rotY {Look.Pitch:F0}");
        sb.AppendLine(CharacterSight.Report("mita"));
        sb.AppendLine(CharacterSight.Report("legs"));
        sb.AppendLine("światła: " + Darkness.Report());
        foreach (var t in Targets.All) sb.AppendLine($"  [{(int)t.Group}] {t.Name} | {t.Kind} | {t.Path}");
        ModLog.Block("TEST-STATE", sb.ToString());
    }

    private static void Build()
    {
        Plan.Clear();
        HardFails = 0;
        _action = "start";
        _actionAt = Now;
        Watched.Clear();
        bool slash = FullPlayAutopilot.Variant("ukosnik");
        bool teleport = FullPlayAutopilot.Variant("teleport");
        Log("TEST-STEP", $"scena 7: wariant odwrócenia wzroku {(slash ? "ukośnik" : "rozglądanie")}{(teleport ? ", teleport" : string.Empty)}");

        Plan.Add(WaitFor("tryb chodzenia po starcie", () => GameplayGate.Mode == GameplayMode.Walk, 60f));
        Plan.Add(WaitQuiet(12f));
        Plan.Add(TargetsReport("start"));
        Plan.Add(Do("F1 na starcie", () => Press(Keys.Info1, "F1")));
        Plan.Add(Sleep(1.0f));
        Plan.Add(KeysTest());
        Plan.Add(Do("sam Shift: start", FullProbes.ShiftBegin));
        Plan.Add(Sleep(1.5f));
        Plan.Add(Do("sam Shift: koniec", FullProbes.ShiftEnd));
        Plan.Add(Do("F1 przed lewym Ctrl", () => Press(Keys.Info1, "F1")));
        Plan.Add(Sleep(0.5f));
        Plan.Add(Do("lewy Ctrl w trakcie zdania moda", () => Keys.Inject(KeyCode.LeftControl)));
        Plan.Add(Sleep(2.5f));
        Plan.Add(WaitFor("cel 1", () => Hint() == 1, 20f, soft: true));
        Plan.Add(Do("F4", () => Press(Keys.Info4, "F4")));
        Plan.Add(Sleep(1.2f));

        Plan.Add(RemoteStep(S("oi.scarf")));
        Plan.Add(WaitWalkAgain(15f));
        Plan.Add(RemoteStep(S("oi.door")));
        Plan.Add(WaitWalkAgain(15f));
        Plan.Add(SelectStep(S("oi.door")));
        Plan.Add(Do("End na drzwiach w szafie", () => Press(Keys.ItemDescribe, "End")));
        Plan.Add(Sleep(1.2f));

        Plan.Add(EnsureRoom("salon"));
        Plan.Add(TargetsReport("salon"));
        Plan.Add(TryPass("kuchnia"));
        Plan.Add(WaitWalkAgain(8f));
        if (teleport) Plan.Add(TeleportStep(S("oi.radio")));
        Plan.Add(Go(S("oi.radio")));
        Plan.Add(Use(S("oi.radio")));
        Plan.Add(WaitFor("cel 2", () => Hint() == 2, 30f));
        Plan.Add(WaitWalkAgain(10f));
        Plan.Add(TryPass("łazienka"));
        Plan.Add(WaitWalkAgain(8f));

        Plan.Add(EnsureRoom("kuchnia"));
        Plan.Add(TargetsReport("kuchnia w ciemności"));
        Plan.Add(Do("F1 w ciemności", () => { _f1Dark = Speech.SpokenCount; Press(Keys.Info1, "F1"); }));
        Plan.Add(Sleep(1.5f));
        Plan.Add(ToLight(S("oi.flash")));
        Plan.Add(Go(S("oi.flash")));
        Plan.Add(Use(S("oi.flash")));
        Plan.Add(WaitFor("latarka w ręce", HoldsFlash, 15f));
        Plan.Add(WaitWalkAgain(10f));
        Plan.Add(Do("F3 z latarką", () => Press(Keys.Info3, "F3")));
        Plan.Add(Sleep(1.2f));

        Plan.Add(EnsureRoom("salon"));
        Plan.Add(Sleep(1.0f));
        Plan.Add(Do("F1 po wyjściu z kuchni", () => Press(Keys.Info1, "F1")));
        Plan.Add(Sleep(1.5f));
        Plan.Add(TargetsReport("salon po latarce"));
        Plan.Add(EnsureRoom("łazienka"));
        Plan.Add(GoFurniture(new[] { "Kabina prysznicowa", "Sedes" }));
        Plan.Add(WaitFor("zamknięcie w łazience", () => Profile?.QActive(2) ?? false, 20f));
        Plan.Add(GoFurniture(new[] { "Umywalka z lustrem" }, soft: true));
        Plan.Add(Sleep(4f));
        Plan.Add(Do("Shift z Enter na zamkniętych drzwiach", () => { SelectKey("key:door:DoorPhysic Bedroom-Toilet"); Press(Keys.Use, "Shift z Enter na drzwiach łazienki", KeyCode.LeftShift); }));
        Plan.Add(WaitFor("koniec zamknięcia (drzwi znów ustępują)", () => !(Profile?.QActive(2, "HandsDoor") ?? false) && (Profile?.QActive(2, "TriggerNearKitchen") ?? false), 60f));
        Plan.Add(WaitWalkAgain(10f));

        Plan.Add(EnsureRoom("salon"));
        Plan.Add(EnsureRoom("kuchnia"));
        Plan.Add(GoFurniture(new[] { "Wyspa kuchenna", "Blat kuchenny z szafkami", "Stół z trzema krzesłami" }));
        Plan.Add(WhileZoneArmed(2, "TriggerInKitchen", GoFurniture(new[] { "Szafka pod oknem przy stole" }, soft: true)));
        Plan.Add(WhileZoneArmed(2, "TriggerInKitchen", GoFurniture(new[] { "Wyspa kuchenna", "Blat kuchenny z szafkami" }, soft: true)));
        Plan.Add(Sleep(8f));
        Plan.Add(EnsureRoom("salon"));
        Plan.Add(WaitFor("cel 3", () => Hint() == 3, 20f, soft: true));
        Plan.Add(Do("F4 po celu 3", () => Press(Keys.Info4, "F4")));
        Plan.Add(Sleep(1.2f));
        Plan.Add(FindMita());
        Plan.Add(Go(MitaKey));
        Plan.Add(WaitLookArmed());
        Plan.Add(LookAway(slash));
        Plan.Add(WaitFor("ruch znów wolny po ataku", () => (Profile?.QActive(4) ?? false) && GameplayGate.Mode == GameplayMode.Walk, 40f));
        Plan.Add(Sleep(2f));

        Plan.Add(EnsureRoom("salon"));
        Plan.Add(Do("rozglądanie w salonie", () => Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift)));
        Plan.Add(WaitFor("koniec rozglądania", () => !Look.LookingAround, 15f));
        Plan.Add(Do("F1 w salonie", () => Press(Keys.Info1, "F1")));
        Plan.Add(Sleep(1.5f));
        Plan.Add(FindLegs());
        Plan.Add(Follow(LegsKey));
        Plan.Add(WaitFor("klucz na liście", () => { Targets.RefreshNow(); return Targets.All.Any(t => Match(t, S("oi.key"))); }, 40f));
        Plan.Add(Go(S("oi.key")));
        Plan.Add(Use(S("oi.key")));
        Plan.Add(WaitFor("cel 5", () => Hint() == 5, 20f, soft: true));
        Plan.Add(WaitFor("klucz przy sobie", () => Inventory.Items().Any(x => x.Name == S("item.key")), 10f));
        Plan.Add(Do("F3 z kluczem", () => Press(Keys.Info3, "F3")));
        Plan.Add(Sleep(1.2f));

        Plan.Add(EnsureRoom("sypialnia"));
        Plan.Add(GoFurniture(new[] { "Szafa" }, soft: true));
        Plan.Add(Go(S("oi.door")));
        Plan.Add(Use(S("oi.door")));
        Plan.Add(WaitFor("próg następnej sceny", () => SceneKind.BeyondCoverage || SceneKind.BuildIndex != SceneKind.FifthLocationIndex, 30f));
    }

    private static int _f1Dark;

    private static int Hint()
    {
        try { return WorldRefs.World?.indexHint ?? -1; } catch { return -1; }
    }

    private static bool HoldsFlash()
    {
        try { var n = WorldRefs.PlayerMove?.item?.name; return n != null && n.StartsWith("ItemFlashLight", StringComparison.Ordinal); } catch { return false; }
    }

    private static Step Do(string name, Action a) => new() { Name = name, Run = () => { a(); return St.Done; } };

    private static Step Sleep(float s)
    {
        float until = 0f;
        return new Step { Name = $"czekanie {s:F1} s", Timeout = s + 10f, Init = () => until = Now + s, Run = () => Now >= until ? St.Done : St.Running };
    }

    private static Step WaitFor(string name, Func<bool> cond, float timeout, bool soft = false) =>
        new() { Name = "czekanie: " + name, Timeout = timeout, Soft = soft, Run = () => cond() ? St.Done : St.Running };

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
            if (presses() > 90) return St.Failed;
            press();
            if (WalkNav.Group != t.Group) Keys.Inject(Keys.ItemNext, null, KeyCode.LeftShift);
            else Keys.Inject(Keys.ItemNext);
            return St.Running;
        };
    }

    private static bool SelectKey(string want)
    {
        Targets.RefreshNow();
        var t = Targets.All.FirstOrDefault(x => Match(x, want));
        if (t == null) return false;
        WalkNav.Select(t);
        return true;
    }

    private static Step SelectStep(string want)
    {
        int presses = 0;
        float start = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "zaznacz: " + want,
            Timeout = 20f,
            Soft = true,
            Init = () => { presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 8f); },
            Run = () => select(),
        };
    }

    private static Step Go(string want, bool soft = false)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f, since = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "idź do: " + want,
            Timeout = 90f,
            Soft = soft,
            Init = () => { stage = 0; presses = 0; start = since = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 10f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    if (Locomotion.Active && Now - since < 20f) { start = Now; return St.Running; }
                    var r = select();
                    if (r == St.Failed) { Log(soft ? "TEST-STEP" : "TEST-STEP-FAIL", $"nie ma celu: {want}"); DumpState(); return St.Failed; }
                    if (r == St.Running) return St.Running;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    Press(Keys.ItemRead, "marsz: " + WalkNav.Selected?.Name, KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                string res = Locomotion.LastResult ?? "-";
                Log("TEST-STEP", $"marsz do {want}: {res}");
                if (res == "arrived" || res.StartsWith("stopped:tryb", StringComparison.Ordinal)) return St.Done;
                return St.Failed;
            },
        };
    }

    private static Step Use(string want)
    {
        int stage = 0, presses = 0, clicks = 0;
        float start = 0f, at = 0f, since = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "użyj: " + want,
            Timeout = 40f,
            Init = () => { stage = 0; presses = 0; start = since = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 20f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    if (Locomotion.Active && Now - since < 20f) { start = Now; return St.Running; }
                    var r = select();
                    if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma celu do użycia: {want}"); DumpState(); return St.Failed; }
                    if (r == St.Running) return St.Running;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    clicks = Interact.Clicks;
                    Press(Keys.Use, "Enter: " + want);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Interact.Clicks > clicks) { Log("TEST-STEP", $"użyte: {want}"); return St.Done; }
                if (Interact.Busy || Now - at < 1.5f) return St.Running;
                if (stage == 1)
                {
                    Log("TEST-STEP", $"Enter nie użył: {want}; G");
                    Press(Keys.RemoteUse, "G: " + want);
                    if (Config.Settings.ConfirmRemoteUse.Value) Keys.Inject(Keys.RemoteUse);
                    stage = 2; at = Now;
                    return St.Running;
                }
                return St.Failed;
            },
        };
    }

    private static Step RemoteStep(string want, float wait = 15f)
    {
        int stage = 0, presses = 0, clicks = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "G: " + want,
            Timeout = wait + 25f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < wait); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma celu do G: {want}"); DumpState(); return St.Failed; }
                    if (r != St.Done) return r;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    clicks = Interact.Clicks;
                    Press(Keys.RemoteUse, "G: " + want);
                    if (Config.Settings.ConfirmRemoteUse.Value) Keys.Inject(Keys.RemoteUse);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Interact.Clicks > clicks) { Log("TEST-STEP", $"G użyło: {want}"); return St.Done; }
                if (Now - at < 1.5f) return St.Running;
                if (Now - start < wait) { stage = 0; return St.Running; }
                Log("TEST-STEP-FAIL", $"G nie użyło: {want}");
                return St.Failed;
            },
        };
    }

    private static string NextRoom(string from, string to)
    {
        var p = SceneProfiles.Current;
        if (p == null || from == null || to == null || from == to) return null;
        var prev = new Dictionary<string, string> { [from] = null };
        var q = new Queue<string>();
        q.Enqueue(from);
        while (q.Count > 0)
        {
            string r = q.Dequeue();
            if (r == to) break;
            foreach (var d in p.Doors)
            {
                string o = d.RoomA == r ? d.RoomB : d.RoomB == r ? d.RoomA : null;
                if (o == null || prev.ContainsKey(o)) continue;
                prev[o] = r;
                q.Enqueue(o);
            }
        }
        if (!prev.ContainsKey(to)) return null;
        string cur = to;
        while (prev[cur] != from && prev[cur] != null) cur = prev[cur];
        return cur;
    }

    private static Step EnsureRoom(string room)
    {
        int stage = 0, presses = 0, hops = 0, retries = 0;
        float start = 0f, at = 0f, doneAt = -1f;
        Func<St> select = null;
        string next = null;
        return new Step
        {
            Name = "do pokoju: " + room,
            Timeout = 200f,
            Init = () => { stage = 0; hops = 0; retries = 0; },
            Run = () =>
            {
                Targets.RefreshNow();
                string cur = Targets.PlayerRoom;
                switch (stage)
                {
                    case 0:
                    {
                        if (cur == room) return St.Done;
                        if (hops > 6) return St.Failed;
                        if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        next = NextRoom(cur, room);
                        if (next == null) { Log("TEST-STEP-FAIL", $"brak drogi z {cur} do {room}"); return St.Failed; }
                        presses = 0; start = Now;
                        select = SelectRun(DoorTo(next), () => presses, () => presses++, () => Now - start < 6f);
                        stage = 1;
                        return St.Running;
                    }
                    case 1:
                    {
                        var r = select();
                        if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma drzwi do: {next}"); DumpState(); return St.Failed; }
                        if (r == St.Running || GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        Press(Keys.Use, "przejście: " + next, KeyCode.LeftShift);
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
                            string res = Locomotion.LastResult ?? "-";
                            if ((res.Contains("zamek") || res.Contains("blokada") || res.Contains("bez postępu") || res.StartsWith("stopped:tryb", StringComparison.Ordinal)) && retries < 14)
                            {
                                retries++;
                                hops--;
                                Log("TEST-STEP", $"przejście do {next}: {res}; jeszcze raz za chwilę ({retries})");
                                stage = 0;
                                _nextAt = Now + 3f;
                                return St.Running;
                            }
                            Log("TEST-STEP-FAIL", $"przejście do {next}: {res}, pokój {cur}");
                        }
                        stage = 0;
                        return St.Running;
                    }
                }
            },
        };
    }

    private static Step TryPass(string room)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        string before = null;
        Func<St> select = null;
        return new Step
        {
            Name = "próba przejścia do: " + room,
            Timeout = 40f,
            Soft = true,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(DoorTo(room), () => presses, () => presses++, () => Now - start < 6f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r != St.Done) return r;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    Targets.RefreshNow();
                    before = Targets.PlayerRoom;
                    Press(Keys.Use, "przejście: " + room, KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                Targets.RefreshNow();
                Log("TEST-STEP", $"próba przejścia do {room}: {Locomotion.LastResult}, pokój {Targets.PlayerRoom}, przed próbą {before}");
                return St.Done;
            },
        };
    }

    private static Step WhileZoneArmed(int q, string zone, Step inner)
    {
        bool skip = false;
        return new Step
        {
            Name = inner.Name + $" (gdy strefa {zone} czeka)",
            Timeout = inner.Timeout,
            Soft = true,
            Init = () =>
            {
                skip = !(Profile?.QZoneArmed(q, zone) ?? false);
                if (skip) Log("TEST-STEP", $"strefa {zone} już nie czeka: krok pominięty");
                else inner.Init();
            },
            Run = () => skip ? St.Done : inner.Run(),
        };
    }

    private static Step GoFurniture(string[] names, bool soft = false)
    {
        Step inner = null;
        float start = 0f;
        return new Step
        {
            Name = "do mebla: " + string.Join(" albo ", names),
            Timeout = 100f,
            Soft = soft,
            Init = () => { inner = null; start = Now; },
            Run = () =>
            {
                if (inner == null)
                {
                    Targets.RefreshNow();
                    string pick = names.FirstOrDefault(n => Targets.All.Any(t => Match(t, n)));
                    if (pick == null) { if (Now - start < 8f) return St.Running; Log(soft ? "TEST-STEP" : "TEST-STEP-FAIL", $"nie ma żadnego z mebli: {string.Join(", ", names)}"); DumpState(); return St.Failed; }
                    inner = Go(pick, soft);
                    inner.Init();
                }
                return inner.Run();
            },
        };
    }

    private static Step TeleportStep(string want)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "teleport do: " + want,
            Timeout = 30f,
            Soft = true,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 8f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r != St.Done) return r;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    Keys.Inject(Keys.ItemRead, null, KeyCode.LeftAlt);
                    Keys.Inject(Keys.ItemRead, null, KeyCode.LeftAlt);
                    Act("teleport: " + want);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 1.0f) return St.Running;
                Log("TEST-TELEPORT", $"{want}: {Locomotion.LastResult}, ucięty na strefie: {Locomotion.LastTeleportCut}");
                return St.Done;
            },
        };
    }

    private static Step ToLight(string want)
    {
        int stage = 0, hops = 0, turns = 0;
        float at = 0f;
        Step inner = null;
        return new Step
        {
            Name = "w stronę światła, aż widać: " + want,
            Timeout = 120f,
            Init = () => { stage = 0; hops = 0; turns = 0; inner = null; },
            Run = () =>
            {
                Targets.RefreshNow();
                if (Targets.All.Any(t => Match(t, want)))
                {
                    if (TestInput.AxisNow("Vertical") != 0f) { TestInput.Axis("Vertical", 0f, 0, 0); TestInput.Active = false; }
                    if (Locomotion.Active) return St.Running;
                    Log("TEST-STEP", $"widać: {want} (po {hops} marszach i {turns} obrotach)");
                    return St.Done;
                }
                if (inner != null)
                {
                    var r = inner.Run();
                    if (r == St.Running) return St.Running;
                    inner = null;
                    at = Now;
                    return St.Running;
                }
                if (Now - at < 1.5f || GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                if (stage == 3)
                {
                    if (Now - at < 2.5f) return St.Running;
                    TestInput.Axis("Vertical", 0f, 0, 0);
                    TestInput.Active = false;
                    stage = 0;
                    return St.Running;
                }
                var feet = WorldRefs.FeetOrZero;
                var far = Targets.InGroup(TargetGroup.Furniture).Where(t => t.Room == "kuchnia").OrderByDescending(t => t.Center.x).FirstOrDefault();
                if (far != null && hops < 3 && far.FlatDistance(feet) > 1.6f)
                {
                    hops++;
                    inner = Go(far.Name, soft: true);
                    inner.Init();
                    return St.Running;
                }
                string f1 = Speech.RecentText("f1", 30.0) ?? string.Empty;
                var m = Regex.Match(f1, @"Widać światło[^,]*, na godzinie (\d+)");
                if (stage == 0)
                {
                    Press(Keys.Info1, "F1 o świetle");
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (stage == 1)
                {
                    if (!m.Success) { Log("TEST-STEP", "F1 nie mówi o świetle; marsz na wprost"); stage = 2; return St.Running; }
                    int h = int.Parse(m.Groups[1].Value);
                    int steps = h == 12 ? 0 : h <= 6 ? h : -(12 - h);
                    for (int k = 0; k < Math.Abs(steps); k++) Keys.Inject(steps > 0 ? Keys.TurnRight : Keys.TurnLeft);
                    turns += Math.Abs(steps);
                    Act("obrót w stronę światła");
                    stage = 2; at = Now;
                    return St.Running;
                }
                TestInput.Active = true;
                TestInput.Axis("Vertical", 1f, 0, 0.45);
                Act("klawisz ruchu w stronę światła");
                stage = 3; at = Now;
                return St.Running;
            },
        };
    }

    private static Step FindMita()
    {
        int stage = 0;
        float at = 0f;
        Step inner = null;
        return new Step
        {
            Name = "postać na liście",
            Timeout = 120f,
            Init = () => { stage = 0; inner = null; at = Now; },
            Run = () =>
            {
                Targets.RefreshNow();
                if (Targets.All.Any(t => Match(t, MitaKey)))
                {
                    Log("TEST-STEP", $"postać na liście z pokoju {Targets.PlayerRoom}; {CharacterSight.Report("mita")}");
                    return St.Done;
                }
                if (inner != null)
                {
                    var r = inner.Run();
                    if (r == St.Running) return St.Running;
                    inner = null;
                    at = Now;
                    return St.Running;
                }
                if (Now - at < 2f) return St.Running;
                switch (stage)
                {
                    case 0: stage = 1; inner = EnsureRoom("kuchnia"); inner.Init(); return St.Running;
                    case 1: stage = 2; Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift); at = Now + 6f; return St.Running;
                    case 2: stage = 3; inner = GoFurniture(new[] { "Wyspa kuchenna" }, soft: true); inner.Init(); return St.Running;
                    case 3: stage = 4; Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift); at = Now + 6f; return St.Running;
                    case 4: stage = 5; inner = GoFurniture(new[] { Scenes.Location2.Location2Strings.Get("oi.Fridge/DoorDown") ?? "Lodówka", "Kuchenka" }, soft: true); inner.Init(); return St.Running;
                    case 5: stage = 6; Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift); at = Now + 6f; return St.Running;
                    default: DumpState(); return St.Failed;
                }
            },
        };
    }

    private static Step WaitLookArmed()
    {
        bool held = false;
        return new Step
        {
            Name = "wymuszony obrót wzroku i jego koniec",
            Timeout = 20f,
            Init = () => held = false,
            Run = () =>
            {
                if (GameplayGate.Mode == GameplayMode.Hold) held = true;
                if (held && GameplayGate.Mode == GameplayMode.Walk) { _lookArmedAt = Now; return St.Done; }
                return St.Running;
            },
        };
    }

    private static float _lookArmedAt = -1f;

    private static Step LookAway(bool slash)
    {
        int n = 0;
        float at = 0f;
        return new Step
        {
            Name = slash ? "zwrot w tył ukośnikiem" : "rozglądanie",
            Timeout = 30f,
            Init = () => { n = 0; at = 0f; },
            Run = () =>
            {
                if (!(Profile?.QExists(3, "TriggerLookBack") ?? false) || (Profile?.QActive(4) ?? false)) return St.Done;
                if (Now < at || Look.LookingAround) return St.Running;
                if (n >= 3) return St.Failed;
                n++;
                if (slash) Press(Keys.TurnBack, "zwrot w tył");
                else Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift);
                at = Now + (slash ? 2f : 8f);
                return St.Running;
            },
        };
    }

    private static Step FindLegs()
    {
        int stage = 0;
        float at = 0f;
        Step inner = null;
        return new Step
        {
            Name = "dolna połowa postaci na liście",
            Timeout = 90f,
            Init = () => { stage = 0; inner = null; at = Now; },
            Run = () =>
            {
                Targets.RefreshNow();
                if (Targets.All.Any(t => Match(t, LegsKey))) { Log("TEST-STEP", $"na liście: {CharacterSight.Report("legs")}"); return St.Done; }
                if (inner != null)
                {
                    var r = inner.Run();
                    if (r == St.Running) return St.Running;
                    inner = null;
                    at = Now;
                    return St.Running;
                }
                if (Now - at < 2f) return St.Running;
                switch (stage)
                {
                    case 0: stage = 1; inner = GoFurniture(new[] { "Duża kanapa" }, soft: true); inner.Init(); return St.Running;
                    case 1: stage = 2; Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift); at = Now + 6f; return St.Running;
                    case 2: stage = 3; inner = GoFurniture(new[] { "Komoda pod ścianą od łazienki", "Fotel" }, soft: true); inner.Init(); return St.Running;
                    default: DumpState(); return St.Failed;
                }
            },
        };
    }

    private static Step Follow(string want)
    {
        var go = Go(want);
        var room = EnsureRoom("sypialnia");
        float start = 0f, lookAt = 0f;
        int marches = 0, losts = 0;
        bool inRoom = false, looking = false;
        return new Step
        {
            Name = "za postacią: " + want,
            Timeout = 240f,
            Init = () => { go.Init(); start = Now; marches = 1; losts = 0; inRoom = false; looking = false; },
            Run = () =>
            {
                if (looking)
                {
                    if (Look.LookingAround || Now - lookAt < 0.6f) return St.Running;
                    looking = false;
                    Targets.RefreshNow();
                    if (!Targets.All.Any(t => Match(t, want))) { Log("TEST-STEP", "po rozglądaniu postaci nie widać"); return St.Done; }
                    marches++;
                    go.Init();
                    return St.Running;
                }
                if (inRoom)
                {
                    var rr = room.Run();
                    if (rr == St.Running) return St.Running;
                    inRoom = false;
                    marches++;
                    go.Init();
                    return St.Running;
                }
                var r = go.Run();
                if (r == St.Running) return St.Running;
                var p = Profile;
                bool end = p?.LegsAtEnd ?? false;
                bool lost = Locomotion.LastResult == "lost";
                if (lost) losts++;
                if (!end && marches < 8)
                {
                    if (lost && Targets.PlayerRoom != "sypialnia")
                    {
                        Log("TEST-STEP", "marsz za postacią: stracona z oczu; idę przez drzwi tam, skąd słychać kroki");
                        room.Init();
                        inRoom = true;
                        return St.Running;
                    }
                    if (lost)
                    {
                        Log("TEST-STEP", "marsz za postacią: stracona z oczu; rozglądanie");
                        Press(Keys.TurnBack, "rozglądanie po stracie z oczu", KeyCode.LeftShift);
                        looking = true; lookAt = Now;
                        return St.Running;
                    }
                    marches++;
                    go.Init();
                    return St.Running;
                }
                Log("TEST-FOLLOW", $"marszów Shift z Home {marches}, czas {Now - start:F1} s, ostatni marsz za postacią {Locomotion.LastFollowSeconds:F1} s, stracona z oczu {losts}, postać na końcu drogi {end}");
                return St.Done;
            },
        };
    }

    private static Step TargetsReport(string where)
    {
        return Do("cele: " + where, () =>
        {
            Targets.RefreshNow();
            var feet = WorldRefs.FeetOrZero;
            var sb = new StringBuilder();
            sb.AppendLine($"{where}: pokój moda {Targets.PlayerRoom}; ciemność {Darkness.Active}, światło w miejscu gracza {Darkness.PlayerInRoomLight()}, latarka {Darkness.HandLight()}; światła: {Darkness.Report()}");
            foreach (var t in Targets.All) sb.AppendLine($"  {WalkNav.ReadText(t)} | {t.FlatDistance(feet):F2} m | {t.Kind} {t.Path}");
            ModLog.Block("TEST-TARGETS", sb.ToString());
            var furn = Targets.InGroup(TargetGroup.Furniture).ToList();
            Log("TEST-FURN", $"{where}: {furn.Count} | " + string.Join("; ", furn.OrderBy(t => t.FlatDistance(feet)).Select(t => $"{t.Name} {t.FlatDistance(feet):F1} m")));
        });
    }

    private static Step KeysTest()
    {
        var keys = new List<(string Name, KeyCode Key, KeyCode[] Held, float Wait)>
        {
            ("Page Down", Keys.ItemNext, Array.Empty<KeyCode>(), 0.3f),
            ("Page Up", Keys.ItemPrev, Array.Empty<KeyCode>(), 0.3f),
            ("Shift z Page Down", Keys.ItemNext, new[] { KeyCode.LeftShift }, 0.3f),
            ("Home", Keys.ItemRead, Array.Empty<KeyCode>(), 0.3f),
            ("End", Keys.ItemDescribe, Array.Empty<KeyCode>(), 0.3f),
            ("B", Keys.Where, Array.Empty<KeyCode>(), 0.3f),
            ("F2", Keys.Info2, Array.Empty<KeyCode>(), 0.7f),
            ("F3", Keys.Info3, Array.Empty<KeyCode>(), 0.7f),
            ("F4", Keys.Info4, Array.Empty<KeyCode>(), 0.7f),
            ("F1 dwa razy", Keys.Info1, Array.Empty<KeyCode>(), 0.05f),
            ("F1 dwa razy (drugie)", Keys.Info1, Array.Empty<KeyCode>(), 0.7f),
            ("Z", Keys.Crouch, Array.Empty<KeyCode>(), 0.5f),
            ("lewy nawias", Keys.HistoryBack, Array.Empty<KeyCode>(), 0.3f),
            ("prawy nawias", Keys.HistoryForward, Array.Empty<KeyCode>(), 0.3f),
        };
        int idx = -1, spoken = 0;
        float at = 0f;
        return new Step
        {
            Name = "klawisze moda w ciemnym domu",
            Timeout = 60f,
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
                Press(k.Key, k.Name, k.Held);
                return St.Running;
            },
        };
    }

    private sealed class Watched1
    {
        public string Name;
        public string Kind;
        public Func<bool> Armed;
        public Func<bool> Fired;
        public Vector3 Point;
        public bool WasArmed;
        public bool Logged;
        public float ArmedAt = -1f;
    }

    private static readonly List<Watched1> Watched = new();

    private static Watched1 Zone(int q, string name, Vector3 point) => new()
    {
        Name = name, Kind = "TEST-ZONE", Point = point,
        Armed = () => Profile?.QZoneArmed(q, name) ?? false,
        Fired = () => !(Profile?.QZoneArmed(q, name) ?? true),
    };

    private static Transform _nearToilet;

    private static bool NearToiletArmed()
    {
        var p = Profile;
        if (p == null) return false;
        if (_nearToilet == null || !WorldRefs.Alive(_nearToilet))
            _nearToilet = Location5Profile.FindDeep(p.Quest(1), c => c.name.StartsWith("TriggerNearToilet (", StringComparison.Ordinal), 1);
        try
        {
            if (_nearToilet == null || !_nearToilet.gameObject.activeInHierarchy) return false;
            var te = _nearToilet.GetComponent<Il2Cpp.Trigger_Event>();
            return te == null || (te.enabled && (te.loop || !te.enterTime));
        }
        catch { return false; }
    }

    private static void InitWatch()
    {
        Watched.Clear();
        Watched.Add(Zone(1, "TriggerNearHand", new Vector3(9.95f, 1.5f, 3.33f)));
        Watched.Add(Zone(1, "TriggerExitkitchen", new Vector3(3.65f, 1.5f, 1.43f)));
        Watched.Add(new Watched1 { Name = "pas przed łazienką", Kind = "TEST-ZONE", Point = new Vector3(-2.99f, 1.5f, 0.75f), Armed = NearToiletArmed, Fired = () => !NearToiletArmed() });
        Watched.Add(Zone(1, "TriggerInToilet", new Vector3(-6.06f, 1.5f, 0.75f)));
        Watched.Add(Zone(2, "TriggerNearKitchen", new Vector3(0.18f, 1.5f, 0.08f)));
        Watched.Add(Zone(2, "TriggerInKitchen", new Vector3(8.81f, 1.5f, 3.04f)));
        Watched.Add(Zone(3, "TriggerKitchenDoorExit", new Vector3(5.69f, 1.5f, 1.33f)));
        Watched.Add(Zone(3, "TriggerExitKitchen", new Vector3(3.55f, 1.5f, 1.16f)));
        Watched.Add(Zone(3, "TriggerMitaSit", new Vector3(12.58f, 1.5f, 3.85f)));
        Watched.Add(new Watched1
        {
            Name = "odwrócenie wzroku od postaci", Kind = "TEST-LOOK", Point = new Vector3(9.89f, 1.5f, 0.91f),
            Armed = () => Profile?.QActive(3, "TriggerLookBack") ?? false,
            Fired = () => !(Profile?.QExists(3, "TriggerLookBack") ?? true),
        });
        Watched.Add(new Watched1
        {
            Name = "pierwsze podejście do dolnej połowy postaci", Kind = "TEST-ZONE", Point = new Vector3(-3.69f, 1f, -0.21f),
            Armed = () => (Profile?.QActive(4) ?? false) && !(Profile?.QActive(4, Location5Profile.Key) ?? false),
            Fired = () => Profile?.QActive(4, Location5Profile.Key) ?? false,
        });
    }

    private static float _watchAt;

    private static void Watch()
    {
        if (Watched.Count == 0) InitWatch();
        if (Now - _watchAt < 0.1f) return;
        _watchAt = Now;
        try
        {
            foreach (var w in Watched)
            {
                if (w.Logged) continue;
                bool armed = false, fired = false;
                try { armed = w.Armed(); } catch { }
                try { fired = w.WasArmed && w.Fired(); } catch { }
                if (armed && !w.WasArmed) w.ArmedAt = Now;
                if (armed) w.WasArmed = true;
                if (!fired) continue;
                w.Logged = true;
                var f = WorldRefs.FeetOrZero;
                var cam = WorldRefs.CameraT;
                float ang = -1f;
                try { if (cam != null) ang = Vector3.Angle(cam.forward, w.Point - cam.position); } catch { }
                string march = Locomotion.Active ? $"marsz w toku ({Locomotion.Mode}: {Locomotion.CurrentTarget?.Name})" : $"ostatni marsz {Locomotion.LastResult}";
                Log(w.Kind, $"{w.Name}: uruchomione; akcja: {_action}, {Now - _actionAt:F1} s temu; {march}; stopy {f.x:F2};{f.z:F2}, rotX {Look.Yaw:F0}, rotY {Look.Pitch:F0}, kąt kamery do środka {ang:F0}; od uzbrojenia {(w.ArmedAt > 0 ? (Now - w.ArmedAt).ToString("F1", CultureInfo.InvariantCulture) : "?")} s");
            }
        }
        catch { }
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
        int Said(string n) => seg.Count(l => IsSay(l) && l.Contains(n));
        bool Beat(string id) => seg.Any(l => l.Contains(" BEAT " + id + ":"))
            || (id == "unlock" && all.Any(l => l.Contains(" BEAT unlock:")) && all.Any(l => l.Contains(" BEAT-CARRY profil sceny [7]")));
        C(seg.Length > 0, $"S7 SCENE-ENTRY [7]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;

        var goals = seg.Where(l => l.Contains(" GOAL ")).Select(l => l.Substring(l.IndexOf(" GOAL ") + 6).Split(':')[0].Trim()).Distinct().ToList();
        C(new[] { "1", "2", "3", "4", "5" }.All(g => goals.Contains(g)), $"S7 GOAL: ogłoszone cele {string.Join(",", goals)}");

        foreach (var name in new[] { "TriggerNearHand", "TriggerExitkitchen", "pas przed łazienką", "TriggerInToilet", "TriggerNearKitchen", "TriggerInKitchen", "TriggerKitchenDoorExit", "TriggerExitKitchen", "TriggerMitaSit", "pierwsze podejście do dolnej połowy postaci" })
        {
            var l = seg.FirstOrDefault(x => x.Contains(" TEST-ZONE " + name + ":"));
            bool fallback = l != null && (l.Contains("TEST-FALLBACK") || l.Contains("akcja: teleport"));
            C(l != null && !fallback, $"S7 ZONES: {name}: {(l == null ? "nie ruszyło" : Tail(l, "akcja:"))}");
        }
        var look = seg.FirstOrDefault(x => x.Contains(" TEST-LOOK odwrócenie wzroku od postaci:"));
        bool lookOk = false;
        if (look != null)
        {
            var m = Regex.Match(look, @"od uzbrojenia (\d+\.\d+) s");
            bool natural = look.Contains("akcja: rozglądanie") || look.Contains("akcja: zwrot w tył") || look.Contains("akcja: marsz") || look.Contains("akcja: F1");
            lookOk = natural && m.Success && double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) <= 10.0;
        }
        C(lookOk, $"S7 LOOK: odwrócenie wzroku zwykłym klawiszem moda, do 10 s od uzbrojenia: {(look == null ? "nie ruszyło" : Tail(look, "akcja:"))}");

        var dark = seg.FirstOrDefault(l => l.Contains(" TEST-FURN kuchnia w ciemności:"));
        int darkCount = -1;
        if (dark != null) { var dm = Regex.Match(dark, @"ciemności: (\d+)"); if (dm.Success) darkCount = int.Parse(dm.Groups[1].Value); }
        C(darkCount >= 0 && darkCount < 16, $"S7 DARK: mebli kuchni na liście w ciemności {darkCount} (w jasnej kuchni 16)");
        C(seg.Any(l => IsSay(l) && l.Contains("[f1]") && (l.Contains("Ciemno.") || l.Contains("Wokół ciemność"))), "S7 DARK: F1 w ciemności mówi o ciemności");
        C(seg.Any(l => IsSay(l) && l.Contains("[f1]") && l.Contains("Widać światło")), "S7 DARK: F1 mówi, skąd widać światło");
        C(seg.Any(l => IsSay(l) && l.Contains("[f3]") && l.Contains("latarka w ręce")), "S7 F3: latarka w ręce");
        C(seg.Any(l => IsSay(l) && l.Contains("[f3]") && l.Contains("klucz")), "S7 F3: klucz");
        int flashSeen = Array.FindIndex(seg, l => l.Contains(" TARGETS ") && l.Contains("Latarka"));
        int flashDrop = Array.FindIndex(seg, l => l.Contains(" TEST-ZONE TriggerNearHand:"));
        C(flashSeen < 0 || flashDrop < 0 || flashSeen > flashDrop, $"S7 DARK: latarka na liście dopiero po odłożeniu przez dłoń (lista {flashSeen}, pas {flashDrop})");

        var mirrorSay = seg.Where(l => IsSay(l) && l.Contains("W lustrze widać") && !l.Contains("(powtórka)")).ToList();
        bool mirrorOk = mirrorSay.Count <= 1 && (mirrorSay.Count == 0 || seg.Any(l => l.Contains(" BEAT mirror: lustro w kadrze")));
        C(mirrorOk, $"S7 MIRROR: zdań o odbiciu {mirrorSay.Count}, każde przy lustrze w kadrze; {seg.FirstOrDefault(l => l.Contains(" BEAT mirror: lustro"))?.Trim()}");
        int trapFrom = Array.FindIndex(seg, l => l.Contains(" BEAT trap_push:"));
        int trapTo = trapFrom < 0 ? -1 : Array.FindIndex(seg, trapFrom, l => l.Contains(" ROOM łazienka -> "));
        int listed = trapFrom < 0 ? 0 : seg.Skip(trapFrom).Take((trapTo > trapFrom ? trapTo : seg.Length) - trapFrom).Count(l => l.Contains(" TARGETS ") && l.Contains("[3] Mita"));
        C(trapFrom >= 0 && listed == 0, $"S7 MIRROR: w zamknięciu w łazience postać ani razu na liście ({listed})");

        int heard = Count(" DLG3D-HEARD ");
        C(heard >= 3 && !seg.Any(l => IsSay(l) && l.Contains("gowjg")), $"S7 HEARD: niewyraźnych kwestii {heard}, liter w mowie {seg.Count(l => IsSay(l) && l.Contains("gowjg"))}");

        C(seg.Any(l => l.Contains(" WORLD-TEXT czytam play:")), "S7 TEXT: napis na drzwiach w szafie przeczytany");
        C(seg.Any(l => l.Contains(" WORLD-TEXT czytam afraid:")), "S7 TEXT: napisy wokół drzwi przeczytane");
        C(seg.Any(l => l.Contains(" WORLD-TEXT czytam find:")), "S7 TEXT: napisy na ścianach przeczytane (z liczbą)");

        foreach (var id in new[] { "open", "dark_note", "radio", "hand", "flash", "trap_push", "trap_dark", "glitch", "key", "unlock" })
            C(Beat(id), $"S7 BEAT {id}");
        var knife = seg.FirstOrDefault(l => l.Contains(" BEAT knife: wykryte"));
        C(knife != null && seg.Any(l => l.Contains(" BEAT knife:") && !l.Contains("wykryte")), $"S7 BEAT knife: {(knife == null ? "nie wykryte" : Tail(knife, "BEAT knife:"))}; {seg.FirstOrDefault(l => l.Contains(" BEAT knife:") && !l.Contains("wykryte"))?.Trim()}");
        int glitch = Array.FindIndex(seg, l => l.Contains(" BEAT glitch:"));
        int after = 0;
        if (glitch >= 0)
        {
            double tg = Secs(seg[glitch]);
            for (int i = glitch + 1; i < seg.Length; i++)
            {
                double t = Secs(seg[i]);
                if (t < 0) continue;
                if (t - tg > 2.0) break;
                if ((seg[i].Contains(" SIGHT Mita: zdanie") || seg[i].Contains(" FACE Mita: zdanie"))) after++;
            }
        }
        C(glitch >= 0 && after == 0, $"S7 BEAT glitch: zdań o postaci i jej minie przez 2 s po zakłóceniach {after}");
        ModLog.Line("TEST-INFO", "scena [7] opisy: " + string.Join(", ", seg.Where(l => l.Contains(" BEAT ")).Select(l => Tail(l, "BEAT ").Split(':')[0].Replace("BEAT ", string.Empty)).Distinct()));

        var follow = seg.FirstOrDefault(l => l.Contains(" TEST-FOLLOW "));
        C(seg.Any(l => l.Contains(" WALK-FOLLOW ") && l.Contains("trzyma się za postacią")) && follow != null && follow.Contains("na końcu drogi True"), $"S7 FOLLOW: {(follow == null ? "brak" : Tail(follow, "TEST-FOLLOW"))}");

        C(Said("Drzwi nie ustępują.") + Said("Dalej nie przejdziesz.") > 0, "S7 DOOR: zdanie o drzwiach, które nie ustępują");
        C(Said("lewy Alt z Home") == 0, $"S7: podpowiedzi teleportu {Said("lewy Alt z Home")}");
        C(Said("Zamknięte na klucz.") > 0, "S7 DOOR: drzwi w szafie po próbie: zamknięte na klucz");
        var tries = seg.Where(l => l.Contains(" TEST-STEP próba przejścia do ") && l.Contains(": fail:")).ToList();
        bool backOk = tries.Count > 0 && tries.All(l => { var m = Regex.Match(l, @", pokój (\S+), przed próbą (\S+)$"); return m.Success && m.Groups[1].Value == m.Groups[2].Value; });
        C(backOk, $"S7 DOOR: po nieudanym przejściu gracz w pokoju, z którego szedł ({tries.Count}): {string.Join(" | ", tries.Select(l => Tail(l, "próba przejścia do ")))}");

        if (FullPlayAutopilot.Variant("teleport"))
        {
            var tp = seg.FirstOrDefault(l => l.Contains(" TEST-TELEPORT "));
            C(tp != null && tp.Contains("ucięty na strefie: True") && seg.Any(l => l.Contains(" TELEPORT-TRIGGER ")), $"S7 TELEPORT: ucięty na pierwszym pasie strefy: {(tp == null ? "brak" : Tail(tp, "TEST-TELEPORT"))}");
        }

        C(Count("MISSING-NAME") == 0 && Count("FURN-UNNAMED") == 0 && Count("ITEM-UNNAMED") == 0, $"S7 NAMES: rzeczy bez nazwy {Count("MISSING-NAME")}, meble bez wpisu {Count("FURN-UNNAMED")}, rzeczy przy sobie bez nazwy {Count("ITEM-UNNAMED")}");
        C(Count("TEST-STEP-FAIL") == 0, $"S7 kroki testu nieudane: {Count("TEST-STEP-FAIL")}");
        C(Count("TEST-FALLBACK") == 0 && Count(" WALK-NUDGE ") == 0, $"S7 drogi zapasowe testu {Count("TEST-FALLBACK")}, przesunięcia przy utknięciu {Count(" WALK-NUDGE ")}");
        C(!seg.Any(l => l.Contains(" ACH-EVENT ")), "S7 ACH: scena nie ma osiągnięć");
        ModLog.Line("TEST-INFO", $"scena [7]: SIGHT {Count(" SIGHT ")}, BEAT {Count(" BEAT ")}, DLG3D {Count(" DLG3D ")}, WALK-STUCK {Count(" WALK-STUCK ")}, marszów za postacią {Count(" WALK-FOLLOW ")}");
    }
}
#endif
