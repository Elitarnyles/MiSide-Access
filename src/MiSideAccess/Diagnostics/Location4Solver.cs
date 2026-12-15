using System.Text;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location4;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location4Solver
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

    public static bool ReachedEnd { get; private set; }

    private static float Now => Time.realtimeSinceStartup;

    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    private static string N(string key) => Location4Strings.Get(key);

    private static Location4Profile Profile => SceneProfiles.Current as Location4Profile;

    private static bool Match(Target t, string want) =>
        t != null && (want.StartsWith("key:", StringComparison.Ordinal) ? t.Key == want.Substring(4) : TestText.Same(t.Name, want));

    private static string DoorTo(string room)
    {
        var info = SceneProfiles.Current?.Room(room);
        return Strings.T("walk.door_to", info?.Genitive ?? room);
    }

    private const string MitaKey = "key:char:mita";

    private const float Reaction = 0.45f;

    private static string _action = "start";
    private static float _actionAt;

    private static void Act(string what)
    {
        _action = what;
        _actionAt = Now;
    }

    private static void Press(KeyCode key, string action, params KeyCode[] held)
    {
        Keys.Inject(key, null, held);
        Act(action);
    }

    private static void InjectRemote(string what)
    {
        Keys.Inject(Keys.RemoteUse);
        if (Config.Settings.ConfirmRemoteUse.Value) Keys.Inject(Keys.RemoteUse);
        Act("G: " + what);
    }

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        Watch();
        TvFrame();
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
        if (_i >= Plan.Count) { Log("TEST-STEP", "koniec planu"); return; }
        var s = Plan[_i];
        Log("TEST-STEP", $"{_i + 1}/{Plan.Count}: {s.Name}");
        try { s.Init?.Invoke(); } catch { }
    }

    public static void DumpState()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"krok {_i + 1}/{Plan.Count}: {(_i >= 0 && _i < Plan.Count ? Plan[_i].Name : "-")}");
        sb.AppendLine($"tryb {GameplayGate.Mode} ({GameplayGate.Reason}), pokój {Targets.PlayerRoom}, marsz {Locomotion.Active}/{Locomotion.LastResult}, minigra {MinigameHost.Current?.Id ?? "-"}");
        var f = WorldRefs.Feet;
        if (f.HasValue) sb.AppendLine($"stopy {f.Value.x:F2};{f.Value.y:F2};{f.Value.z:F2}, rotX {Look.Yaw:F0}, rotY {Look.Pitch:F0}");
        sb.AppendLine(CharacterSight.Report("mita"));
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
        SaidCache.Clear();
        Clones.Clear();
        ReachedEnd = false;
        _doorOpenLogged = false;
#if FULL
        if (P18) { BuildPenguins18(); return; }
        if (W22) { BuildFight22(); return; }
#endif

        Plan.Add(WaitFor("tryb chodzenia po starcie", () => GameplayGate.Mode == GameplayMode.Walk, 60f));
        Plan.Add(WaitQuiet(15f));
        Plan.Add(TargetsReport("łazienka"));
        Plan.Add(Do("F1 na starcie", () => Press(Keys.Info1, "F1")));
        Plan.Add(Sleep(1.0f));
        Plan.Add(KeysTest());
#if FULL
        Plan.Add(Do("sam Shift: start", FullProbes.ShiftBegin));
        Plan.Add(Sleep(1.5f));
        Plan.Add(Do("sam Shift: koniec", FullProbes.ShiftEnd));
        Plan.Add(Do("F1 przed lewym Ctrl", () => Press(Keys.Info1, "F1")));
        Plan.Add(Sleep(0.5f));
        Plan.Add(Do("lewy Ctrl w trakcie zdania moda", () => Keys.Inject(KeyCode.LeftControl)));
        Plan.Add(Sleep(2.5f));
#endif
        Plan.Add(DryRoutes("łazienka"));

        Plan.Add(EnsureRoom("salon"));
        Plan.Add(WaitDialogueIdle(1.0f, 8f));
        Plan.Add(TargetsReport("salon"));
        Plan.Add(DryRoutes("salon"));
        Plan.Add(EnsureRoom("sypialnia"));
        Plan.Add(TargetsReport("sypialnia"));
        Plan.Add(DryRoutes("sypialnia"));
        Plan.Add(EnsureRoom("kuchnia"));
        Plan.Add(Do("położenie po wejściu do kuchni", () => { var f = WorldRefs.FeetOrZero; Log("TEST-STEP", $"kuchnia: koniec wejścia w {f.x:F2};{f.z:F2}; {CharacterSight.Report("mita")}"); }));
        Plan.Add(SeeCharacter());
        Plan.Add(TeleportDry(MitaKey));
        Plan.Add(Go(MitaKey));
        Plan.Add(WaitFor("powitanie", () => Dialogue3DReader.CountOf(0) > 0, 20f));
        Plan.Add(TargetsReport("kuchnia"));
        Plan.Add(DryRoutes("kuchnia"));

        Plan.Add(WaitFor("koniec powitania", () => Profile?.LoadingDark ?? false, 150f));
        Plan.Add(WaitDialogueIdle(1.5f, 15f));
        Plan.Add(PassDark());
        Plan.Add(Sleep(1.0f));
        Plan.Add(Do("F1 w ciemności", () => Press(Keys.Info1, "F1")));
        Plan.Add(Sleep(1.2f));
        Plan.Add(Do("B w ciemności", () => Press(Keys.Where, "B")));
        Plan.Add(Sleep(1.0f));
        Plan.Add(Do("lista w ciemności", () =>
        {
            Targets.RefreshNow();
            Log("TEST-STEP", $"DARK: pokój {Targets.PlayerRoom}, celów na liście {Targets.All.Count}: {string.Join("; ", Targets.All.Select(t => t.Name))}");
        }));
        Plan.Add(WaitFor("salon wraca", () => !(Profile?.LoadingDark ?? true), 60f));

        Plan.Add(WaitFor("cel 2", () => Hint() == 2, 180f));
        Plan.Add(WaitDialogueIdle(1.5f, 20f));
        Plan.Add(Do("F4 po celu 2", () => Press(Keys.Info4, "F4")));
        Plan.Add(Sleep(1.2f));
        Plan.Add(EnsureRoom("salon"));
        Plan.Add(TargetsReport("salon"));
        Plan.Add(Conversation(N("oi.Interactive WallClock")));
        Plan.Add(Conversation(N("oi.Interactive PhotoMita")));
        Plan.Add(Conversation(N("oi.Interactive BlueShoes")));
        Plan.Add(Conversation(N("oi.Interactive DoorExit")));
        Plan.Add(Do("odwrót od drzwi wejściowych", () => Press(Keys.TurnBack, "zwrot w tył")));
        Plan.Add(Sleep(2.0f));
        Plan.Add(Do("drzwi wejściowe po odwrocie", () => Log("TEST-STEP", $"drzwi wejściowe: dodatek {(Exists("General/Addon/DoorExit") ? "jest" : "zniknął")}")));

        Plan.Add(Television());

        Plan.Add(EnsureRoom("sypialnia"));
        Plan.Add(TargetsReport("sypialnia"));
        Plan.Add(Conversation(N("oi.Interactive MirrorBedroom")));
        Plan.Add(Conversation(N("oi.Interactive Portal")));

        Plan.Add(RemoteStep(N("oi.Interactive Cards >>")));
        Plan.Add(WaitFor("minigra przy stoliku", () => Profile?.Cards.Active ?? false, 20f));
        Plan.Add(KeyHintStep("E", "Weź karty", wait: 120f));
        Plan.Add(CardsLoop());

        Plan.Add(WaitFor("cel 3", () => Hint() == 3, 150f));
        Plan.Add(WaitWalkAgain(20f));
        Plan.Add(Do("F4 po celu 3", () => Press(Keys.Info4, "F4")));
        Plan.Add(Sleep(1.2f));

        Plan.Add(RemoteStep(N("oi.Interactive Scarf")));
        Plan.Add(WardrobeStep());

#if FULL
        if (FullPlayAutopilot.Variant("zostan"))
        {
            Plan.Add(StayChoiceStep());
            Plan.Add(WaitFor("fragment na ekranie", () => Profile?.Fragment.Active == true && Profile.Fragment.Walking, 90f));
            Plan.Add(WaitForSoft("kluczowa chwila wybrzmiała", () => Story.SceneBeats.IsHeard("stay_change"), 30f));
            Plan.Add(WaitForSoft("zdanie modułu fragmentu wybrzmiało", () => !Speech.ProtectedBusy(), 20f));
            Plan.Add(Do("F1 we fragmencie", () => Press(Keys.Info1, "F1 we fragmencie")));
            Plan.Add(Sleep(2.0f));
            Plan.Add(Do("F4 we fragmencie", () => Press(Keys.Info4, "F4 we fragmencie")));
            Plan.Add(Sleep(2.0f));
            Plan.Add(Do("dwa razy F1 we fragmencie", () => { Keys.Inject(Keys.Info1); Keys.Inject(Keys.Info1); Log("TEST-STEP", "zostan: dwa razy F1 we fragmencie (sterowanie)"); }));
            Plan.Add(Sleep(2.0f));
            Plan.Add(Do("Shift z Home we fragmencie", () => Press(Keys.ItemRead, "Shift z Home: marsz do znacznika", KeyCode.LeftShift)));
            Plan.Add(WaitFor("gra posadziła postać", () => Profile?.Fragment.Sat == true, 45f));
            Plan.Add(WaitFor("okienko końcowe", () => Profile?.Fragment.FinishShown == true, 60f));
            Plan.Add(Do("okienko", () => { Log("TEST-STEP", "zostan: okienko końcowe na ekranie; " + ZostanTest.FlagsNow()); LogClones(); ReachedEnd = true; Log("TEST-STEP", "END: gałąź po wyborze przy szafie, gra wraca do menu sama"); }));
            return;
        }
#endif
        Plan.Add(ChoiceStep());

#if FULL
        Plan.Add(WaitFor("ciemny ekran po geście", () => Profile == null || Active(Location4Profile.BlackEnd), 90f));
        Plan.Add(Do("ciemny ekran", () => { Log("TEST-STEP", $"END: ciemny ekran; okienek przeczytanych {PopupWatcher.Count}, widzianych {_popupsSeen}"); _houseGoneAt = Now; LogClones(); }));
        Plan.Add(WaitFor("następna scena", () => SceneKind.BuildIndex != SceneKind.FourthLocationIndex && SceneKind.IsGameplay, 60f));
        Plan.Add(Do("koniec planu sceny", () => { ReachedEnd = true; Log("TEST-STEP", $"END: następna scena [{SceneKind.BuildIndex}] po {Now - _houseGoneAt:F1} s od ciemnego ekranu"); }));
#else
        Plan.Add(WaitFor("dom znika", () => Profile?.HouseGone ?? SceneKind.IsMenu, 90f));
        Plan.Add(Do("dom zniknął", () => { Log("TEST-STEP", $"END: dom zniknął; od tej chwili żadnych błędów kroków klatki; okienek przeczytanych {PopupWatcher.Count}, widzianych {_popupsSeen}"); _houseGoneAt = Now; LogClones(); }));
        Plan.Add(WaitFor("powrót do menu", () => SceneKind.IsMenu || SceneKind.IsLoading, 30f));
        Plan.Add(Do("koniec planu sceny", () => { ReachedEnd = true; Log("TEST-STEP", $"END: gra opuściła scenę po {Now - _houseGoneAt:F1} s od zniknięcia domu; okienek przeczytanych {PopupWatcher.Count}, widzianych {_popupsSeen}"); LogClones(); }));
#endif
    }

    private static float _houseGoneAt;

    private static int Hint()
    {
        try { return WorldRefs.World?.indexHint ?? -1; } catch { return -1; }
    }

    private static bool Active(string rel) => Profile?.Active(rel) ?? false;
    private static bool Exists(string rel) => Profile?.Exists(rel) ?? false;
    private static bool ArmedZone(string rel) => Profile?.O.ZoneArmed(rel) ?? false;

    private static readonly Dictionary<string, (float At, bool Value)> SaidCache = new();

    private static bool Said(string needle)
    {
        if (SaidCache.TryGetValue(needle, out var c) && (c.Value || Now - c.At < 0.5f)) return c.Value;
        bool v = SaidNow(needle);
        SaidCache[needle] = (Now, v);
        return v;
    }

    private static bool SaidNow(string needle)
    {
        try
        {
            using var fs = new FileStream(ModLog.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            if (fs.Length > 400000) fs.Seek(-400000, SeekOrigin.End);
            string text = sr.ReadToEnd();
            return text.Split('\n').Any(l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && l.Contains(needle));
        }
        catch { return false; }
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

    private static Step WaitDialogueIdle(float quiet, float max)
    {
        return new Step
        {
            Name = $"koniec rozmowy ({quiet:F1} s ciszy)",
            Timeout = max,
            Soft = true,
            Run = () =>
            {
                if (Now - Dialogue3DReader.LastAt < quiet) return St.Running;
                if (Speech.ProtectedBusy()) return St.Running;
                if (GameplayGate.Mode != GameplayMode.Walk || ReactionWatcher.Watching || Interact.Busy) return St.Running;
                return St.Done;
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
                        Press(Keys.ItemRead, "marsz: " + WalkNav.Selected?.Name, KeyCode.LeftShift);
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                        if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                        if (Locomotion.LastResult == "arrived") return St.Done;
                        if ((Locomotion.LastResult ?? string.Empty).StartsWith("stopped:tryb", StringComparison.Ordinal))
                        {
                            Log("TEST-STEP", $"marsz do {want}: {Locomotion.LastResult}; gra przejęła postać");
                            return St.Done;
                        }
                        Log("TEST-STEP-FAIL", $"marsz do {want}: {Locomotion.LastResult}");
                        Log("TEST-FALLBACK", $"teleport do {want}");
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftAlt);
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftAlt);
                        Act("TEST-FALLBACK teleport");
                        stage = 2; at = Now;
                        return St.Running;
                    default:
                        if (Locomotion.Active || Now - at < 0.6f) return St.Running;
                        return St.Done;
                }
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
                    InjectRemote(want);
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

    private static Step Conversation(string want, float maxWait = 90f)
    {
        var g = RemoteStep(want, wait: 25f);
        int stage = 0, lines = 0;
        float at = 0f;
        return new Step
        {
            Name = "rozmowa przy: " + want,
            Timeout = maxWait + 60f,
            Init = () => { stage = 0; g.Init(); },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                    {
                        if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        lines = Dialogue3DReader.Count;
                        var r = g.Run();
                        if (r == St.Running) return St.Running;
                        if (r == St.Failed) return St.Failed;
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                        if (Dialogue3DReader.Count > lines || Now - at > 25f) { stage = 2; at = Now; }
                        return St.Running;
                    default:
                        if (Now - Dialogue3DReader.LastAt < 6f || Speech.ProtectedBusy()) return St.Running;
                        if (GameplayGate.Mode != GameplayMode.Walk || ReactionWatcher.Watching) return St.Running;
                        Log("TEST-STEP", $"rozmowa przy {want}: kwestii {Dialogue3DReader.Count - lines}");
                        return St.Done;
                }
            },
        };
    }

    private static Step KeyHintStep(string key, string expect, float wait = 30f, bool optional = false)
    {
        int stage = 0;
        float at = 0f;
        return new Step
        {
            Name = $"prośba gry {key}: {expect}",
            Timeout = wait + 6f,
            Soft = optional,
            Init = () => { stage = 0; },
            Run = () =>
            {
                if (stage == 0)
                {
                    var h = KeyHintWatcher.VisibleComponent(key);
                    if (h == null) return St.Running;
                    Press(Keys.Use, "Enter przy prośbie gry");
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (stage == 1)
                {
                    if (Now - at < 0.7f) return St.Running;
                    var h = KeyHintWatcher.VisibleComponent(key);
                    if (h == null) { Log("TEST-STEP", $"prośba {key} zniknęła przed naciśnięciem"); return St.Failed; }
                    string text = KeyHintWatcher.Sentence() ?? string.Empty;
                    if (!string.IsNullOrEmpty(expect) && text.IndexOf(expect, StringComparison.OrdinalIgnoreCase) < 0)
                        Log("TEST-STEP", $"prośba {key} ma inny tekst niż oczekiwany „{expect}”: {text}");
                    try { Keys.InjectGame(KeyFor(key)); h.KeyDown(); Act("klawisz gry " + key); Log("TEST-SIM", $"Interface_KeyHint_Key.KeyDown() zamiast {key} gry: {text}"); }
                    catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown", ex); return St.Failed; }
                    stage = 2; at = Now;
                    return St.Running;
                }
                return Now - at < 1.5f ? St.Running : St.Done;
            },
        };
    }

    private static KeyCode KeyFor(string key) => key switch
    {
        "E" => KeyCode.E,
        "Q" => KeyCode.Q,
        "W" => KeyCode.W,
        "A" => KeyCode.A,
        "S" => KeyCode.S,
        "D" => KeyCode.D,
        _ => KeyCode.Space,
    };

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
        float start = 0f, at = 0f, doneAt = -1f, hopFrom = -1f;
        Func<St> select = null;
        string next = null;
        DoorDef door = null;
        return new Step
        {
            Name = "do pokoju: " + room,
            Timeout = 180f,
            Init = () => { stage = 0; hops = 0; retries = 0; hopFrom = -1f; },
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
                        if (hopFrom < 0f) hopFrom = Now;
                        if (Now - hopFrom < 12f && (Speech.ProtectedBusy() || Now - Dialogue3DReader.LastAt < 1.5f)) return St.Running;
                        hopFrom = -1f;
                        next = NextRoom(cur, room);
                        if (next == null) { Log("TEST-STEP-FAIL", $"brak drogi z {cur} do {room}"); return St.Failed; }
                        string want = DoorTo(next);
                        presses = 0; start = Now;
                        select = SelectRun(want, () => presses, () => presses++, () => Now - start < 6f);
                        stage = 1;
                        return St.Running;
                    }
                    case 1:
                    {
                        var r = select();
                        if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma drzwi do: {next}"); DumpState(); return St.Failed; }
                        if (r == St.Running || GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        door = WalkNav.Selected?.Door;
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
                            if ((res.Contains("zamek") || res.Contains("blokada") || res.StartsWith("stopped:tryb", StringComparison.Ordinal)) && retries < 12)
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

    private static Step SeeCharacter()
    {
        int stage = 0;
        float at = 0f;
        return new Step
        {
            Name = "postać w kadrze",
            Timeout = 30f,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                bool listed = Targets.All.Any(t => Match(t, MitaKey));
                if (listed && Now - at > 1.0f && !CharacterSight.IsPending("mita"))
                {
                    Log("TEST-STEP", $"postać na liście i ogłoszona; {CharacterSight.Report("mita")}");
                    return St.Done;
                }
                if (stage == 0 && Now - at > 4f)
                {
                    Log("TEST-STEP", $"postać jeszcze nieogłoszona; rozglądanie; {CharacterSight.Report("mita")}");
                    Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift);
                    stage = 1; at = Now;
                }
                return St.Running;
            },
        };
    }

    private static Step TeleportDry(string want)
    {
        PathPlanner.Job job = null;
        Target t = null;
        return new Step
        {
            Name = "teleport na sucho: " + want,
            Timeout = 20f,
            Soft = true,
            Init = () => { job = null; t = null; },
            Run = () =>
            {
                if (job == null)
                {
                    Targets.RefreshNow();
                    t = Targets.All.FirstOrDefault(x => Match(x, want));
                    if (t == null) { Log("TELEPORT-DRY", $"{want}: celu nie ma na liście"); return St.Failed; }
                    job = new PathPlanner.Job(WorldRefs.FeetOrZero, Locomotion.GoalFor(t, WorldRefs.FeetOrZero));
                    return St.Running;
                }
                job.Step(PathPlanner.BudgetPerFrame);
                if (!job.Done) return St.Running;
                var r = job.Result;
                string zone = EventZones.FirstCrossedPath(r.Corners, out Vector3 entry, out _);
                var end = r.Corners.Count > 0 ? r.Corners[^1] : WorldRefs.FeetOrZero;
                Log("TELEPORT-DRY", zone != null
                    ? $"{t.Name}: trasa {r.Length:F1} m, przeniesienie ucięte na strefie {zone} w {entry.x:F2};{entry.z:F2} (koniec trasy {end.x:F2};{end.z:F2})"
                    : $"{t.Name}: trasa {r.Length:F1} m, bez strefy po drodze, koniec {end.x:F2};{end.z:F2}");
                return St.Done;
            },
        };
    }

    private static Step PassDark()
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "przejście przez drzwi kuchni do ciemności",
            Timeout = 60f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(DoorTo("salon"), () => presses, () => presses++, () => Now - start < 8f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r != St.Done) return r;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    Press(Keys.Use, "przejście przez drzwi kuchni", KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                var f = WorldRefs.FeetOrZero;
                Log("TEST-STEP", $"PASS-DARK: wynik {Locomotion.LastResult}, stopy {f.x:F2};{f.z:F2}, pokój {Targets.PlayerRoom}, strefa za drzwiami zużyta: {!ArmedZone(Location4Profile.LoadingTrigger)}");
                return St.Done;
            },
        };
    }

    public static bool TvBothGames { get; set; }

    public static int TvFirstGame { get; set; }

    public static string TvFightStrategy { get; set; } = "naive";

#if FULL
    private static readonly string[] TvGameNames = { "Mleczny Skandal", "Pingwinie Kloce" };
    private const string QFinish = "Q: Skończ grać";
#else
    private static readonly string[] TvGameNames = { "Milk scandal", "Penguin snowballs" };
    private const string QFinish = "Q: Finish playing";
#endif

    private static bool _tvOn;

    private static bool HeardAll(float since, float cap) =>
        Now - since > cap
        || (Now - since >= 0.25f && Speech.QueueLength == 0 && !Speech.VoiceBusy && Speech.VoiceHeldCount == 0 && !Speech.VoiceHoldActive
            && Speech.Clock >= Speech.RawQuietAt + Reaction);

    private static Step Television()
    {
        int stage = 0, menuSeen = 0, played = 0, menuMoves = 0, toggle = 0;
        float at = 0f, menuAt = -1f, gameAt = -1f, qAt = -1f, toggleAt = -1f;
        bool f1Done = false, f3Done = false, pgDone = false, homeDone = false;
        int volStage = 0;
        float volAt = 0f;
        string kind = null;
        var g = RemoteStep(N("oi.Interactive Aihastion"), wait: 30f);
        return new Step
        {
            Name = "telewizor (gry na ucho)",
            Timeout = 900f,
            Init = () => { stage = 0; played = 0; menuMoves = 0; g.Init(); },
            Run = () =>
            {
                var p = Profile;
                if (p == null) return St.Running;
                var con = p.Console;
                if (con.MenuReads != menuSeen) { menuSeen = con.MenuReads; menuAt = Now; }
                switch (stage)
                {
                    case 0:
                    {
                        var r = g.Run();
                        if (r == St.Running) return St.Running;
                        if (r == St.Failed) return St.Failed;
                        _tvOn = true;
                        ConsoleJudge.Reset();
                        Log("TEST-STEP", $"pad wzięty klawiszem G moda; gry w tym przebiegu: {(TvBothGames ? "obie, sesja kończy się sama" : "jedna, potem klawisz końca grania")}");
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                    {
                        if (menuAt < 0f || con.MenuKey("E") == null) return Now - at < 120f ? St.Running : St.Failed;
                        if (!HeardAll(menuAt, 120f)) return St.Running;
                        string heard = con.LastMenuLine ?? string.Empty;
                        double after = Speech.Clock - Speech.RawQuietAt;
                        int want = played == 0 ? TvFirstGame : 1 - TvFirstGame;
                        if (heard.IndexOf(TvGameNames[want], StringComparison.Ordinal) < 0)
                        {
                            if (menuMoves > 4) { Log("TEST-STEP-FAIL", "menu telewizora: zdanie moda nie dochodzi do wybranej gry"); return St.Failed; }
                            var d = con.MenuKey("D");
                            if (d == null) return St.Running;
                            try { Keys.InjectGame(KeyCode.D); d.KeyDown(); Act("TEST-SIM D w menu"); Log("TEST-SIM", $"menu telewizora: KeyDown() zamiast D gry, {after:F2} s po końcu mowy; zdanie moda: {heard}"); }
                            catch (Exception ex) { ModLog.Call("KeyDown D (telewizor)", ex); return St.Failed; }
                            menuMoves++;
                            menuAt = -1f;
                            return St.Running;
                        }
                        Log("TEST-STEP", $"menu telewizora: objaśnienie gry {TvGameNames[want]} wybrzmiało przed wyborem: {con.LegendDone(want)}");
                        try { Keys.InjectGame(KeyCode.E); con.MenuKey("E").KeyDown(); Act("TEST-SIM E w menu"); Log("TEST-SIM", $"menu telewizora: KeyDown() zamiast E gry, {after:F2} s po końcu mowy; zdanie moda: {heard} (odczytów menu {con.MenuReads})"); }
                        catch (Exception ex) { ModLog.Call("KeyDown E (telewizor)", ex); return St.Failed; }
                        stage = 2; at = Now;
                        return St.Running;
                    }
                    case 2:
                        if (con.GameKind == null) return Now - at < 90f ? St.Running : St.Failed;
                        kind = con.GameKind;
                        if (P18 && kind == "penguin") { Log("TEST-STEP", "gra z kulkami: gra automat moda, bez słuchacza testu i bez klawiszy ruchu od testu"); toggle = 0; }
                        else if (W22 && kind == "fight") { Log("TEST-STEP", "walka: walczy automat moda, bez słuchacza testu"); toggle = 0; }
                        else
                        {
                            TestInput.Active = true;
                            ConsoleEarPilot.Start(kind == "fight" ? "walka" : "lodowisko", TvFightStrategy, A11y.Sound.ModAudio.LatencyMs);
                        }
                        f1Done = f3Done = pgDone = homeDone = false;
                        if (played == 0) volStage = 0;
                        gameAt = Now;
                        stage = 3; at = Now;
                        return St.Running;
                    case 3:
                    {
                        if (con.GameKind == null)
                        {
                            ConsoleEarPilot.Stop("gra zniknęła z ekranu");
                            TestInput.Active = false;
                            played++;
                            Log("TEST-STEP", $"gra na telewizorze ({kind}) skończona po {Now - gameAt:F0} s; sędzia: walka {ConsoleJudge.FightWins}:{ConsoleJudge.FightLosses}, map lodowiska {ConsoleJudge.Maps}");
                            at = Now;
                            if (TvBothGames && played < 2) { stage = 1; menuMoves = 0; }
                            else stage = TvBothGames ? 5 : 4;
                            return St.Running;
                        }
                        bool round = con.QuietRound;
                        if (P18 && kind == "penguin")
                        {
                            if (toggle == 0 && !round && Now - gameAt > 2f) { Press(Keys.ItemRead, "Shift z Home: zatrzymanie automatu", KeyCode.LeftShift); toggle = 1; toggleAt = Now; }
                            else if (toggle == 1 && Now - toggleAt > 1.5f) { Press(Keys.ItemRead, "Shift z Home: wznowienie automatu", KeyCode.LeftShift); toggle = 2; Log("TEST-STEP", $"gra z kulkami: Shift z Home dwa razy {(round ? "(mapa już trwała)" : "przed mapą")}"); }
                            return Now - gameAt < 600f ? St.Running : St.Failed;
                        }
#if FULL
                        if (W22 && kind == "fight") { Fight22Frame(con, round, gameAt, ref toggle, ref toggleAt); return Now - gameAt < 600f ? St.Running : St.Failed; }
#endif
                        bool calm = Now - Dialogue3DReader.LastAt >= 2f && !Speech.ProtectedBusy();
                        if (round && calm && !f1Done && Now - gameAt > 25f) { f1Done = true; volAt = Now; Press(Keys.Info1, "F1 w rundzie"); }
                        if (!round && calm && f1Done && !f3Done && Now - gameAt > 30f) { f3Done = true; Press(Keys.Info3, "F3 w przerwie"); }
                        if (played == 0 && calm && f1Done && volStage == 0 && Now - volAt > 3f) { volStage = 1; volAt = Now; Press(Keys.SoundDown, "lewy Alt z minusem", KeyCode.LeftAlt); }
                        else if (volStage == 1 && calm && Now - volAt > 1.5f) { volStage = 2; Press(Keys.SoundUp, "lewy Alt ze znakiem równości", KeyCode.LeftAlt); }
                        if (kind == "penguin" && round && calm && f1Done && !pgDone && Now - gameAt > 28f) { pgDone = true; Press(Keys.ItemNext, "Page Down w trakcie mapy"); }
                        else if (kind == "penguin" && round && calm && pgDone && !homeDone && Now - gameAt > 32f) { homeDone = true; Press(Keys.ItemRead, "Home w trakcie mapy"); }
                        return Now - gameAt < 600f ? St.Running : St.Failed;
                    }
                    case 4:
                    {
                        var q = con.MenuKey("Q");
                        if (q == null || !Said(QFinish)) { qAt = -1f; return Now - at < 90f ? St.Running : St.Failed; }
                        if (qAt < 0f) qAt = Now;
                        if (!HeardAll(qAt, 120f)) return St.Running;
                        try { Keys.InjectGame(KeyCode.Q); q.KeyDown(); Act("TEST-SIM Q w menu"); Log("TEST-SIM", $"menu telewizora: KeyDown() zamiast Q gry (koniec grania), {Speech.Clock - Speech.RawQuietAt:F2} s po końcu mowy"); }
                        catch (Exception ex) { ModLog.Call("KeyDown Q (telewizor)", ex); return St.Failed; }
                        stage = 5; at = Now;
                        return St.Running;
                    }
                    default:
                        if (con.Active || GameplayGate.Mode != GameplayMode.Walk) return Now - at < 90f ? St.Running : St.Failed;
                        if (Now - Dialogue3DReader.LastAt < 3f || Speech.ProtectedBusy()) return St.Running;
                        _tvOn = false;
                        Log("TEST-STEP", $"sesja przy telewizorze skończona {(TvBothGames ? "sama, po obu grach" : "klawiszem końca grania")}; gier {con.GamesStarted}, zakończonych {con.GamesEnded}, odczytów menu {con.MenuReads}");
                        return St.Done;
                }
            },
        };
    }

#if FULL
    private static bool P18 => FullPlayAutopilot.Variant("pingwiny18");
#else
    private static bool P18 => false;
#endif

#if FULL
    private static void BuildPenguins18()
    {
        BuildTvOnly(1);
        Plan.Add(Do("koniec testu", () => FullPlayAutopilot.Done($"pingwiny18: gra z kulkami z automatem skończona; map {PenguinsAutoMaps()}")));
    }

    private static void BuildTvOnly(int game)
    {
        TvFirstGame = game;
        TvBothGames = false;
        Plan.Add(WaitFor("tryb chodzenia po starcie", () => GameplayGate.Mode == GameplayMode.Walk, 60f));
        Plan.Add(WaitQuiet(15f));
        Plan.Add(EnsureRoom("salon"));
        Plan.Add(WaitDialogueIdle(1.0f, 8f));
        Plan.Add(EnsureRoom("sypialnia"));
        Plan.Add(EnsureRoom("kuchnia"));
        Plan.Add(SeeCharacter());
        Plan.Add(Go(MitaKey));
        Plan.Add(WaitFor("powitanie", () => Dialogue3DReader.CountOf(0) > 0, 20f));
        Plan.Add(WaitFor("koniec powitania", () => Profile?.LoadingDark ?? false, 150f));
        Plan.Add(WaitDialogueIdle(1.5f, 15f));
        Plan.Add(PassDark());
        Plan.Add(WaitFor("salon wraca", () => !(Profile?.LoadingDark ?? true), 60f));
        Plan.Add(WaitFor("cel 2", () => Hint() == 2, 180f));
        Plan.Add(WaitDialogueIdle(1.5f, 20f));
        Plan.Add(EnsureRoom("salon"));
        Plan.Add(Television());
    }

    private static int PenguinsAutoMaps() { try { return Scenes.Location4.PenguinsAuto.Maps; } catch { return -1; } }

    public static void CheckPenguins18(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        C(Has("łatki automatu: 3 z 3"), "S6P PATCH: " + (Has("łatki automatu: 3 z 3") ? "łatki automatu 3 z 3" : "łatki automatu NIE wszystkie"));
        bool agent = Has("agent dróg: typ") && !Has("agent dróg NIE powstał");
        C(agent, "S6P AGENT: " + (agent ? Tail(seg.First(l => l.Contains("agent dróg: typ")), "agent dróg") : "agent dróg NIE powstał"));
        bool off = Has("gracz zatrzymał automat (Shift z Home)") && seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("Automat zatrzymany"));
        bool on = Has("gracz włączył automat (Shift z Home)") && seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("Automat gra: sam pcha"));
        C(off && on, $"S6P TOGGLE: Shift z Home zatrzymanie {(off ? "tak" : "NIE")}, wznowienie {(on ? "tak" : "NIE")}");
        int maps = seg.Count(l => l.Contains(" TV-PENGUIN-AUTO mapa ") && l.Contains(": automat gra"));
        C(maps == 2, $"S6P MAPS: map z automatem {maps} z 2");
        var ends = seg.Where(l => l.Contains(" TV-PENGUIN mapa ") && l.Contains(": koniec, kulki ty ")).ToList();
        int wins = 0;
        foreach (var l in ends)
        {
            var m = System.Text.RegularExpressions.Regex.Match(l, @"mapa (\d+): koniec, kulki ty (\d+), Mita (\d+)");
            if (!m.Success) continue;
            bool w = int.Parse(m.Groups[2].Value) > int.Parse(m.Groups[3].Value);
            if (w) wins++;
            C(w, $"S6P MAP{m.Groups[1].Value}: ty {m.Groups[2].Value}, Mita {m.Groups[3].Value} ({(w ? "wygrana" : "NIE wygrana")})");
        }
        C(ends.Count == 2, $"S6P ENDS: końców map {ends.Count} z 2, wygranych {wins}");
        var gridLines = seg.Where(l => l.Contains(" TV-PENGUIN-AUTO kratka (") && l.Contains("przyjęta")).ToList();
        int gridMaps = seg.Count(l => l.Contains(" TV-PENGUIN-AUTO mapa ") && l.Contains("drogi: kratka z promieni fizyki"));
        C(gridLines.Count >= 2 && gridMaps == 2, $"S6P GRID: kratek przyjętych {gridLines.Count}, map z drogami po kratce {gridMaps} z 2" + (gridLines.Count > 0 ? "; " + Tail(gridLines[0], "kratka (") : string.Empty));
        bool retry = seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("wczytaj ten rozdział od nowa"));
        C(wins >= 2 ? !retry : retry, $"S6P CLOTH-RETRY: wygranych {wins}, zdanie o ponownym wczytaniu {(retry ? "tak" : "nie")}");
        var stat = seg.LastOrDefault(l => l.Contains(" TV-PENGUIN-AUTO mapa ") && l.Contains("automat skończył"));
        bool paths = false, axes = false;
        if (stat != null)
        {
            var m = System.Text.RegularExpressions.Regex.Match(stat, @"wywołań siatki (\d+), nieudanych (\d+)");
            if (stat.Contains("drogi: kratka")) paths = true;
            else if (m.Success) { int d = int.Parse(m.Groups[1].Value), f = int.Parse(m.Groups[2].Value); paths = d > 0 && f * 20 <= d; }
            var a = System.Text.RegularExpressions.Regex.Match(stat, @"z ruchem (\d+), odczytów osi (\d+), siła wprost: (\w+)");
            if (a.Success) axes = int.Parse(a.Groups[1].Value) > 0 && (int.Parse(a.Groups[2].Value) > 0 || a.Groups[3].Value == "tak");
        }
        C(paths, "S6P PATHS: " + (stat != null ? Tail(stat, "planów") : "BRAK wiersza statystyki"));
        C(axes, "S6P AXES: " + (stat != null ? Tail(stat, "kroków") : "BRAK wiersza statystyki"));
        C(!Has("gra nie czyta osi przez łatkę"), "S6P PATCH-AXIS: " + (Has("gra nie czyta osi przez łatkę") ? "INFO: łatka osi bez skutku, automat dał siłę wprost" : "gra czytała osie przez łatkę"));
        int stepErr = seg.Count(l => l.Contains(" TV-PENGUIN-AUTO krok automatu:"));
        C(stepErr == 0, $"S6P STEP-ERR: wyjątków w kroku automatu {stepErr}");
        C(Has("gra automat moda, bez słuchacza testu"), "S6P EAR: " + (Has("gra automat moda, bez słuchacza testu") ? "grał tylko automat moda" : "BRAK wiersza o automacie"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
        C(exc == 0, $"S6P EXC: wyjątków i łatek, które nie weszły: {exc}");
        int stepFail = seg.Count(l => l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"S6P STEP-FAIL: {stepFail}");
    }
#endif

#if FULL
    private static bool W22P3 => FullPlayAutopilot.Variant("walka22p3");
    private static bool W22 => W22P3 || FullPlayAutopilot.Variant("walka22");
#else
    private static bool W22 => false;
#endif

#if FULL
    private static float _roundSince = -1f;

    private static void BuildFight22()
    {
        BuildTvOnly(0);
        Plan.Add(Do("koniec testu", () => FullPlayAutopilot.Done($"{(W22P3 ? "walka22p3" : "walka22")}: walka z automatem skończona, {ConsoleJudge.FightWins}:{ConsoleJudge.FightLosses}")));
    }

    private static void Fight22Frame(Location4Console con, bool round, float gameAt, ref int stage, ref float at)
    {
        if (!round) _roundSince = -1f;
        else if (_roundSince < 0f) _roundSince = Now;
        bool deep = round && Now - _roundSince > 2.5f;
        int rounds = FightAuto.Rounds;
        switch (stage)
        {
            case 0:
                if (Now - gameAt < 2f || (W22P3 && (con.Fight.WinsMita < 3 || round))) return;
                Press(Keys.ItemRead, "Shift z Home: włączenie automatu", KeyCode.LeftShift);
                stage = W22P3 ? 9 : 1;
                return;
            case 1:
                if (!deep || rounds < 2) return;
                TestInput.Active = true;
                TestInput.Tap("Left", 0, 0);
                stage = 2; at = Now;
                return;
            case 2:
                if (Now - at < 0.6f) return;
                TestInput.ReleaseAll(0, 0);
                TestInput.Active = false;
                Log("TEST-STEP", $"walka: po klawiszu gracza automat {(FightAuto.On ? "NADAL walczy" : "zatrzymany")}, przysiad {(Sitting() ? "ZOSTAŁ" : "puszczony")}");
                Press(Keys.ItemRead, "Shift z Home: wznowienie po klawiszu gracza", KeyCode.LeftShift);
                stage = 3;
                return;
            case 3:
                if (!deep || rounds < 3) return;
                Press(Keys.ItemRead, "Shift z Home: zatrzymanie automatu", KeyCode.LeftShift);
                stage = 4; at = Now;
                return;
            case 4:
                if (Now - at < 0.6f) return;
                Log("TEST-STEP", $"walka: po Shift z Home automat {(FightAuto.On ? "NADAL walczy" : "zatrzymany")}, przysiad {(Sitting() ? "ZOSTAŁ" : "puszczony")}");
                Press(Keys.ItemRead, "Shift z Home: wznowienie automatu", KeyCode.LeftShift);
                stage = 5;
                return;
        }
    }

    private static bool Sitting()
    {
        try { return UnityEngine.Object.FindObjectOfType<Il2Cpp.Location4Fight>().playerMain.sit; } catch { return false; }
    }

    public static void CheckFight22(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        int Count(string s) => seg.Count(l => l.Contains(s));
        bool p3 = W22P3;
        bool own = Has("walczy automat moda, bez słuchacza testu");
        C(own, "S6W EAR: " + (own ? "walczył tylko automat moda" : "BRAK wiersza o automacie"));
        bool said = Has("gracz włączył automat (Shift z Home)") && seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains(Location4Strings.Get("f.auto_on")));
        C(said, $"S6W ON: włączenie automatu ze zdaniem {(said ? "tak" : "NIE")}");
        int wins = Count(": dla gracza; wygrane gracza"), losses = Count(": dla przeciwniczki; wygrane gracza");
        int withAuto = Count(" TV-FIGHT-AUTO runda z automatem: wygrana"), lostAuto = Count(" TV-FIGHT-AUTO runda z automatem: przegrana");
        C(wins == 4, $"S6W RESULT: rundy {wins}:{losses} {(wins == 4 ? "(wygrana walka)" : "(NIE wygrana)")}; z automatem wygranych {withAuto}, przegranych {lostAuto}");
        var stat = seg.LastOrDefault(l => l.Contains(" TV-FIGHT-AUTO koniec walki: "));
        C(stat != null, "S6W STAT: " + (stat != null ? stat.Substring(stat.IndexOf("koniec walki: ", StringComparison.Ordinal)) : "BRAK wiersza końca"));
        int roundSaid = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("[fight-auto]"));
        C(roundSaid >= (p3 ? 0 : 2), $"S6W ROUND-SAID: zdań o rundzie z automatem {roundSaid}");
        if (!p3)
        {
            bool key = Has("klawisz gracza (Left): automat zatrzymany") && Has("po klawiszu gracza automat zatrzymany, przysiad puszczony");
            C(key, "S6W TAKEOVER: " + (key ? "klawisz gracza zatrzymał automat, przysiad puszczony" : "klawisz gracza NIE przejął walki albo przysiad został"));
            bool stop = Has("po Shift z Home automat zatrzymany, przysiad puszczony");
            C(stop, "S6W STOP: " + (stop ? "Shift z Home zatrzymał automat, przysiad puszczony" : "zatrzymanie NIE potwierdzone"));
        }
        int stepErr = Count(" TV-FIGHT-AUTO krok automatu:");
        C(stepErr == 0, $"S6W STEP-ERR: wyjątków w kroku automatu {stepErr}");
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
        C(exc == 0, $"S6W EXC: wyjątków i łatek, które nie weszły: {exc}");
        int stepFail = Count(" TEST-STEP-FAIL ");
        C(stepFail == 0, $"S6W STEP-FAIL: {stepFail}");
    }
#endif

    private static void TvFrame()
    {
        if (!_tvOn) return;
        ConsoleJudge.Tick();
        ConsoleEarPilot.Tick();
    }

    private static Step CardsLoop()
    {
        int stage = 0, turn = 0, keyIdx = 0, saidSeen = 0, actSerial = 0;
        float at = 0f;
        string pending = null;
        double heardAt = -1, saidClock = 0;
        bool turnHeard = false;
        var keys = new List<(string Name, KeyCode Key, KeyCode[] Held)>
        {
            ("F1", Keys.Info1, Array.Empty<KeyCode>()),
            ("F2", Keys.Info2, Array.Empty<KeyCode>()),
            ("F3", Keys.Info3, Array.Empty<KeyCode>()),
            ("F4", Keys.Info4, Array.Empty<KeyCode>()),
            ("End", Keys.ItemDescribe, Array.Empty<KeyCode>()),
            ("Home", Keys.ItemRead, Array.Empty<KeyCode>()),
            ("Page Down", Keys.ItemNext, Array.Empty<KeyCode>()),
            ("Enter", Keys.Use, Array.Empty<KeyCode>()),
            ("G", Keys.RemoteUse, Array.Empty<KeyCode>()),
            ("Shift z Home", Keys.ItemRead, new[] { KeyCode.LeftShift }),
        };
        int spoken = 0;
        return new Step
        {
            Name = "minigra przy stoliku (TEST-SIM)",
            Timeout = 480f,
            Init = () => { stage = 0; turn = 0; keyIdx = 0; saidSeen = 0; actSerial = 0; pending = null; heardAt = -1; turnHeard = false; },
            Run = () =>
            {
                var p = Profile;
                var c = p?.Cards;
                var g = c?.Game;
                if (g == null) return St.Running;
                bool stop = false, show = false;
                try { stop = g.gameStop; show = g.showCards; } catch { }
                if (stop)
                {
                    int sp = -1, sm = -1, steps = -1;
                    try { sp = g.scorePlayer; sm = g.scoreMita; steps = g.countSteps; } catch { }
                    Log("TEST-CARD", $"koniec: tur {turn}, kart gracza {steps}, wynik gry {sp}/{sm}");
                    return St.Done;
                }
                if (c.Said != saidSeen)
                {
                    saidSeen = c.Said;
                    pending = c.LastText;
                    heardAt = -1;
                    saidClock = Speech.Clock - 0.05;
                    CheckLastSentence(g, pending);
                    if (pending != null && pending.Contains("Twój ruch")) turnHeard = true;
                    if (pending != null && pending.Contains("Kładziesz:")) turnHeard = false;
                }
                if (pending != null && heardAt < 0) { var e = Speech.RawEndOf(pending, saidClock); if (e.HasValue) heardAt = e.Value; }
                bool ready = heardAt > 0 && Speech.Clock >= heardAt + Reaction;
                bool fresh = saidSeen > actSerial;
                switch (stage)
                {
                    case 0:
                        if (!turnHeard || !ready) return St.Running;
                        turn++;
                        Sim("W", () => { g.ShowCard(true); SetHints(g, show: true); }, KeyCode.W, heardAt);
                        stage = 1; at = Now; actSerial = saidSeen;
                        return St.Running;
                    case 1:
                        if (!show || !fresh || !ready) return Now - at < 30f ? St.Running : St.Failed;
                        Sim("A", () => g.RightCard(), KeyCode.A, heardAt);
                        stage = 2; at = Now; actSerial = saidSeen;
                        return St.Running;
                    case 2:
                        if (!fresh || !ready) return Now - at < 30f ? St.Running : St.Failed;
                        Sim("D", () => g.LeftCard(), KeyCode.D, heardAt);
                        stage = turn == 1 ? 3 : turn == 2 ? 5 : 7;
                        at = Now; keyIdx = 0; actSerial = saidSeen;
                        return St.Running;
                    case 3:
                        if (keyIdx > 0)
                        {
                            bool said = Speech.SpokenCount > spoken || Speech.QueueLength > 0;
                            if (!said && Now - at < 1.2f) return St.Running;
                            if (!said) Log("SILENT-KEY", "przy stoliku: " + keys[keyIdx - 1].Name);
                            if (Now - at < 0.8f) return St.Running;
                        }
                        else if (!fresh || !ready) return Now - at < 30f ? St.Running : St.Failed;
                        if (keyIdx >= keys.Count) { stage = 7; at = Now; actSerial = saidSeen - 1; return St.Running; }
                        if ((Now - Dialogue3DReader.LastAt < 2f || Speech.ProtectedBusy()) && Now - at < 8f) return St.Running;
                        spoken = Speech.SpokenCount;
                        Press(keys[keyIdx].Key, "przy stoliku: " + keys[keyIdx].Name, keys[keyIdx].Held);
                        keyIdx++; at = Now;
                        return St.Running;
                    case 5:
                        if (!fresh || !ready) return Now - at < 30f ? St.Running : St.Failed;
                        Sim("S", () => { g.ShowCard(false); SetHints(g, show: false); }, KeyCode.S, heardAt);
                        stage = 6; at = Now; actSerial = saidSeen;
                        return St.Running;
                    case 6:
                        if (show || !fresh || !ready) return Now - at < 30f ? St.Running : St.Failed;
                        Sim("W", () => { g.ShowCard(true); SetHints(g, show: true); }, KeyCode.W, heardAt);
                        stage = 7; at = Now; actSerial = saidSeen;
                        return St.Running;
                    case 7:
                        if (!show || !ready || (!fresh && Now - at < 3f)) return Now - at < 30f ? St.Running : St.Failed;
                        Sim("spacja", () => g.PlayerChangeCard(), KeyCode.Space, heardAt);
                        stage = 8; at = Now; actSerial = saidSeen;
                        return St.Running;
                    default:
                        if (turnHeard && fresh) stage = 0;
                        return St.Running;
                }
            },
        };
    }

    private static void SetHints(Location4TableCardGame g, bool show)
    {
        try
        {
            g.buttonShowCards.hide = show;
            g.buttonHideCards.hide = !show;
            g.buttonThrowCard.hide = !show;
            g.buttonLeftCard.hide = !show;
            g.buttonRightCard.hide = !show;
        }
        catch { }
    }

    private static void Sim(string key, Action a, KeyCode code, double heardAt)
    {
        try
        {
            Keys.InjectGame(code);
            a();
            Act("TEST-SIM " + key);
            Log("TEST-SIM", $"stolik: {key} metodą gry, {Speech.Clock - heardAt:F2} s po szacowanym końcu zdania moda");
        }
        catch (Exception ex) { ModLog.Call("stolik (test) " + key, ex); }
    }

    private static void CheckLastSentence(Location4TableCardGame g, string line)
    {
        try
        {
            if (string.IsNullOrEmpty(line)) return;
            int fishka = g.typeFishkaNow;
            if ((line.Contains("Wybrana:") || line.Contains(" od lewej")) && g.showCards && Mathf.Approximately(g.stepGame, 2f))
            {
                var hold = g.cardsPlayer[g.indexCard];
                var m = g.cardsGeneral[hold.indexMemory];
                string name = N("card." + hold.indexMemory);
                bool ok = line.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0
                          && line.Contains("serca " + m.heart) && line.Contains("obrażenia " + m.damage) && line.Contains("obrona " + m.shield);
                Log(ok ? "TEST-CARD" : "TEST-CARD-FAIL", $"wybrana: indexCard {g.indexCard}, {name} {m.heart}/{m.damage}/{m.shield}, żeton {fishka}: {line}");
            }
            if (line.Contains("Mita kładzie:") && g.cardMitaShow)
            {
                var hold = g.cardsMita[g.indexCardMitaThrow];
                var m = g.cardsGeneral[hold.indexMemory];
                bool ok = line.Contains("serca " + m.heart) && line.Contains("obrażenia " + m.damage) && line.Contains("obrona " + m.shield);
                Log(ok ? "TEST-CARD" : "TEST-CARD-FAIL", $"karta postaci: {m.heart}/{m.damage}/{m.shield}: {line}");
            }
            if (line.Contains("Wynik: ty "))
            {
                bool ok = line.Contains($"Wynik: ty {g.scorePlayer}, Mita {g.scoreMita}");
                Log(ok ? "TEST-CARD" : "TEST-CARD-FAIL", $"wynik gry {g.scorePlayer}/{g.scoreMita}: {line}");
            }
        }
        catch { }
    }

    private static Step WardrobeStep()
    {
        int stage = 0, taps = 0, said0 = 0;
        float at = 0f;
        return new Step
        {
            Name = "szafa (TEST-SIM)",
            Timeout = 60f,
            Init = () => { stage = 0; taps = 0; at = 0f; },
            Run = () =>
            {
                var p = Profile;
                var w = p?.Wardrobe;
                if (w == null) return St.Running;
                var h = w.Hold;
                bool ready = false;
                try { ready = h != null && h.ready; } catch { }
                if (ready) { Log("TEST-STEP", $"szafa otwarta; zdań o stanie {w.StateSaid}"); return St.Done; }
                if (!w.Holding) return St.Running;
                switch (stage)
                {
                    case 0:
                        if (KeyHintWatcher.VisibleComponent("Q") == null || !Said("Q: Otw")) return St.Running;
                        if (at <= 0f) at = Now;
                        if ((Now - Dialogue3DReader.LastAt < 2f || Speech.ProtectedBusy()) && Now - at < 15f) return St.Running;
                        Press(Keys.Info2, "F2 przy szafie");
                        stage = 1; at = Now;
                        return St.Running;
                    case 1:
                        if (Now - at < 1.0f) return St.Running;
                        if ((Now - Dialogue3DReader.LastAt < 2f || Speech.ProtectedBusy()) && Now - at < 10f) return St.Running;
                        Press(Keys.Use, "Enter przy szafie");
                        stage = 2; at = Now;
                        return St.Running;
                    case 2:
                        if (Now - at < (taps == 0 ? 1.0f : 0.5f)) return St.Running;
                        try { Keys.InjectGame(KeyCode.Q); h.AnimationDown(); Act("TEST-SIM Q szafa"); Log("TEST-SIM", $"szafa: krótkie Q ({taps + 1}), postęp {w.Progress:F2}"); } catch (Exception ex) { ModLog.Call("AnimationDown (test)", ex); }
                        taps++; at = Now;
                        if (taps >= 3) { stage = 3; said0 = w.StateSaid; }
                        return St.Running;
                    case 3:
                        if (w.StateSaid == said0 && Now - at < 3f) return St.Running;
                        Log("TEST-STEP", $"szafa: po trzech krótkich Q postęp {w.Progress:F2}, zdań o stanie {w.StateSaid}");
                        stage = 4; at = Now;
                        Log("TEST-SIM", "szafa: Q trzymane (AnimationDown co klatkę)");
                        return St.Running;
                    default:
                        try { h.AnimationDown(); } catch { }
                        Act("TEST-SIM Q trzymane");
                        return Now - at < 6f ? St.Running : St.Failed;
                }
            },
        };
    }

#if FULL
    private static Step StayChoiceStep()
    {
        int stage = 0;
        float at = 0f;
        return new Step
        {
            Name = "wybór przy szafie bez kłódki: E (TEST-SIM)",
            Timeout = 180f,
            Init = () => { stage = 0; },
            Run = () =>
            {
                var w = Profile?.Wardrobe;
                if (w == null) return St.Running;
                switch (stage)
                {
                    case 0:
                        if (!w.ChoiceOpen || KeyHintWatcher.VisibleComponent("E") == null || KeyHintWatcher.VisibleComponent("Q") == null) return St.Running;
                        if (!Said("Gra prosi o E")) return St.Running;
                        if (w.LockShown) { Log("TEST-STEP-FAIL", "wybór: kłódka na tablicy, gałąź zablokowana; " + ZostanTest.FlagsNow()); return St.Failed; }
                        stage = 1; at = Now;
                        return St.Running;
                    case 1:
                        if (!Said("Tablica przy szafie") && Now - at < 8f) return St.Running;
                        if (Now - at < 3f) return St.Running;
                        try { Keys.InjectGame(KeyCode.E); KeyHintWatcher.VisibleComponent("E").KeyDown(); Act("TEST-SIM E bez kłódki"); Log("TEST-SIM", "wybór: KeyDown() zamiast E gry (bez kłódki)"); } catch (Exception ex) { ModLog.Call("KeyDown E (wybór)", ex); }
                        stage = 2; at = Now;
                        return St.Running;
                    default:
                        if (Profile?.StayBranch == true) { Log("TEST-STEP", "wybór: gałąź po E ruszyła; " + ZostanTest.FlagsNow()); return St.Done; }
                        return Now - at < 10f ? St.Running : St.Failed;
                }
            },
        };
    }
#endif

    private static Step ChoiceStep()
    {
        int stage = 0, locks = 0;
        float at = 0f;
        return new Step
        {
            Name = "wybór przy szafie (TEST-SIM)",
            Timeout = 180f,
            Init = () => { stage = 0; },
            Run = () =>
            {
                var w = Profile?.Wardrobe;
                if (w == null) return St.Running;
                switch (stage)
                {
                    case 0:
                        if (!w.ChoiceOpen || KeyHintWatcher.VisibleComponent("E") == null || KeyHintWatcher.VisibleComponent("Q") == null) return St.Running;
                        if (!Said("zamknięte na kłódkę")) return St.Running;
                        stage = 1; at = Now;
                        return St.Running;
                    case 1:
                        if (Now - at < Reaction) return St.Running;
                        locks = w.LockSaid;
                        try { Keys.InjectGame(KeyCode.E); KeyHintWatcher.VisibleComponent("E").KeyDown(); Act("TEST-SIM E przy kłódce"); Log("TEST-SIM", "wybór: KeyDown() zamiast E gry (kłódka)"); } catch (Exception ex) { ModLog.Call("KeyDown E (wybór)", ex); }
                        stage = 2; at = Now;
                        return St.Running;
                    case 2:
                        if (Now - at < 1.5f) return St.Running;
                        bool still = w.ChoiceOpen;
                        Log(w.LockSaid > locks && still ? "TEST-STEP" : "TEST-STEP-FAIL", $"wybór: po E zdań o kłódce {w.LockSaid - locks}, wybór nadal na ekranie: {still}");
                        try { Keys.InjectGame(KeyCode.Q); KeyHintWatcher.VisibleComponent("Q").KeyDown(); Act("TEST-SIM Q w wyborze"); Log("TEST-SIM", "wybór: KeyDown() zamiast Q gry"); } catch (Exception ex) { ModLog.Call("KeyDown Q (wybór)", ex); }
                        stage = 3; at = Now;
                        return St.Running;
                    default:
                        if (w.ChoiceOpen) return Now - at < (Edition.IsFull ? 15f : 5f) ? St.Running : St.Failed;
                        Log("TEST-STEP", "wybór: Q ruszyło dalej");
                        return St.Done;
                }
            },
        };
    }

    private static bool _doorOpenLogged;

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
                sb.AppendLine($"  {WalkNav.ReadText(t)} | wyliczone: {d:F2} m | {t.Kind} {t.Path}");
            }
            ModLog.Block("TEST-TARGETS", sb.ToString());
            var furn = Targets.InGroup(TargetGroup.Furniture).ToList();
            Log("TEST-FURN", $"{room}: {furn.Count} | " + string.Join("; ", furn.OrderBy(t => t.FlatDistance(feet)).Select(t => $"{t.Name} {t.FlatDistance(feet):F1} m")));
            if (Targets.PlayerRoom != room) Log("TEST-STEP-FAIL", $"pokój {Targets.PlayerRoom}, oczekiwany {room}");
            bool kitchen = Active(HouseNormal.Kitchen);
            bool listed = Targets.All.Any(t => Match(t, MitaKey));
            Log("TEST-STEP", $"MITA-UKRYTA: kuchnia włączona {kitchen}, postać na liście {listed}");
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
            ("Enter na meblu", Keys.Use, Array.Empty<KeyCode>(), 0.8f),
            ("G na meblu", Keys.RemoteUse, Array.Empty<KeyCode>(), 0.8f),
            ("Shift z Page Up", Keys.ItemPrev, new[] { KeyCode.LeftShift }, 0.3f),
            ("B", Keys.Where, Array.Empty<KeyCode>(), 0.3f),
            ("F2", Keys.Info2, Array.Empty<KeyCode>(), 0.7f),
            ("F2 dwa razy", Keys.Info2, Array.Empty<KeyCode>(), 0.05f),
            ("F2 dwa razy (drugie)", Keys.Info2, Array.Empty<KeyCode>(), 0.7f),
            ("F3", Keys.Info3, Array.Empty<KeyCode>(), 0.7f),
            ("F4", Keys.Info4, Array.Empty<KeyCode>(), 0.7f),
            ("Z", Keys.Crouch, Array.Empty<KeyCode>(), 0.5f),
            ("lewy nawias", Keys.HistoryBack, Array.Empty<KeyCode>(), 0.3f),
            ("prawy nawias", Keys.HistoryForward, Array.Empty<KeyCode>(), 0.3f),
        };
        int idx = -1;
        int spoken = 0;
        float at = 0f;
        return new Step
        {
            Name = "klawisze moda w chodzeniu",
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
                    list = Targets.All.Where(t => t.Kind == TargetKind.Furniture || t.Kind == TargetKind.Door).ToList();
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
                    Log("WALK-PATH-DRY", $"{(t0.Kind == TargetKind.Furniture ? "mebel " : string.Empty)}{t0.Name}: {(r.Success ? "pełna" : r.Partial ? "częściowa" : "brak")}, {r.Length:F1} m, narożników {r.Corners.Count}{reach}");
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

    private sealed class Watched1
    {
        public string Name;
        public string Kind;
        public Func<bool> Armed;
        public Func<bool> Fired;
        public Vector3 Point;
        public bool WasArmed;
        public bool Logged;
    }

    private static readonly List<Watched1> Watched = new();
    private static readonly HashSet<int> Clones = new();
    private static int _popupsSeen;
    private static readonly HashSet<int> PopupIds = new();

    private static void InitWatch()
    {
        Watched.Clear();
        Watched.Add(new Watched1 { Name = "drzwi kuchni otwarte", Kind = "TEST-STEP", Point = new Vector3(5.15f, 1.5f, 1.49f),
            Armed = () => !Active(HouseNormal.Kitchen), Fired = () => Active(HouseNormal.Kitchen) });
        Watched.Add(new Watched1 { Name = "Trigger Entry Kitchen", Kind = "TEST-ZONE", Point = new Vector3(8.36f, 1.5f, 3.13f),
            Armed = () => ArmedZone(Location4Profile.EntryKitchen), Fired = () => !ArmedZone(Location4Profile.EntryKitchen) });
        Watched.Add(new Watched1 { Name = "Loading/Trigger", Kind = "TEST-ZONE", Point = new Vector3(3.68f, 1.5f, 1.41f),
            Armed = () => ArmedZone(Location4Profile.LoadingTrigger), Fired = () => !ArmedZone(Location4Profile.LoadingTrigger) });
        Watched.Add(new Watched1 { Name = "drzwi wejściowe po odwróceniu wzroku", Kind = "TEST-LOOK", Point = new Vector3(0.5f, 1.5f, 4.86f),
            Armed = () => Active("General/Addon/DoorExit/Trigger UnvisibleDoor"), Fired = () => !Exists("General/Addon/DoorExit") });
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
                if (armed) w.WasArmed = true;
                if (!fired) continue;
                w.Logged = true;
                var f = WorldRefs.FeetOrZero;
                var cam = WorldRefs.CameraT;
                float ang = -1f;
                try { if (cam != null) ang = Vector3.Angle(cam.forward, w.Point - cam.position); } catch { }
                string march = Locomotion.Active ? $"marsz w toku ({Locomotion.Mode}: {Locomotion.CurrentTarget?.Name})" : $"ostatni marsz {Locomotion.LastResult}";
                Log(w.Kind, $"{w.Name}: uruchomione; akcja: {_action}, {Now - _actionAt:F1} s temu; {march}; stopy {f.x:F2};{f.z:F2}, rotX {Look.Yaw:F0}, kąt kamery do środka {ang:F0}");
            }
            foreach (var d in UnityEngine.Object.FindObjectsOfType<Dialogue_3DText>())
            {
                if (d == null) continue;
                try { if (d.gameObject.name.Contains("(Clone)")) Clones.Add(d.GetInstanceID()); } catch { }
            }
            foreach (var n in new[] { "InterfaceAchievement(Clone)", "InterfaceCloth(Clone)" })
            {
                var go = GameObject.Find(n);
                if (go != null && PopupIds.Add(go.GetInstanceID())) { _popupsSeen++; Log("TEST-POPUP", $"okienko na ekranie: {n}"); }
            }
        }
        catch { }
    }

    private static void LogClones() => Log("TEST-CLONES", $"klony kwestii widziane {Clones.Count}: {string.Join(",", Clones)}");

    public static IReadOnlyCollection<int> CloneIds => Clones;
}
