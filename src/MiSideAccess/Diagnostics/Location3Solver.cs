using System.Text;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location3;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location3Solver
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

    private static string N(string key) => Location3Strings.Get(key);

    private static Location3Profile Profile => SceneProfiles.Current as Location3Profile;

    private static bool Match(Target t, string want) =>
        t != null && (want.StartsWith("key:", StringComparison.Ordinal) ? t.Key == want.Substring(4) : TestText.Same(t.Name, want));

    private static string DoorTo(string room)
    {
        var info = SceneProfiles.Current?.Room(room);
        return Strings.T("walk.door_to", info?.Genitive ?? room);
    }

    private const string MitaKey = "key:char:mita";

    private static bool Chain => (Config.Settings.DevWalkScene?.Value ?? "2").Trim() != "3";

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
        sb.AppendLine($"tryb {GameplayGate.Mode} ({GameplayGate.Reason}), pokój {Targets.PlayerRoom}, marsz {Locomotion.Active}/{Locomotion.LastResult}, wybór {ChoiceReader.Open}");
        var f = WorldRefs.Feet;
        if (f.HasValue) sb.AppendLine($"stopy {f.Value.x:F2};{f.Value.y:F2};{f.Value.z:F2}, rotX {Look.Yaw:F0}, rotY {Look.Pitch:F0}");
        sb.AppendLine(CharacterSight.Report("mita"));
        foreach (var t in Targets.All) sb.AppendLine($"  [{(int)t.Group}] {t.Name} | {t.Kind} | {t.Path}");
        ModLog.Block("TEST-STATE", sb.ToString());
    }

    private static void Build()
    {
        Plan.Clear();
        _action = "start";
        _actionAt = Now;
        Watched.Clear();
        SaidCache.Clear();

        Plan.Add(WaitFor("tryb chodzenia po starcie", () => GameplayGate.Mode == GameplayMode.Walk, 60f));
        Plan.Add(WaitQuiet(15f));
        Plan.Add(TargetsReport("sypialnia"));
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
        Plan.Add(DryRoutes("sypialnia"));

        Plan.Add(PassExpectLocked(DoorTo("salon")));
        Plan.Add(PassExpectLocked(DoorTo("łazienka")));
        Plan.Add(TurnBackForCharacter());
        Plan.Add(WaitFor("cel 1", () => Hint() == 1, 150f));
        Plan.Add(WaitDialogueIdle(2.5f, 30f));

        Plan.Add(OpenChoice("rozmowa 1: wyjście Enterem"));
        Plan.Add(ChooseText("Nieważne", fromLast: false));
        Plan.Add(WaitChoiceClosed());
        Plan.Add(WaitDialogueIdle(1.5f, 15f));
        Plan.Add(OpenChoice("rozmowa 1: Escape gry"));
        Plan.Add(TestEscape());
        Plan.Add(WaitChoiceClosed());
        Plan.Add(WaitDialogueIdle(1.5f, 15f));
        Plan.Add(OpenChoice("rozmowa 1: pytanie 1"));
        Plan.Add(ChooseQuestion(fromLast: false));
        Plan.Add(Answered());
        Plan.Add(OpenChoice("rozmowa 1: pytanie 2"));
        Plan.Add(ChooseQuestion(fromLast: true));
        Plan.Add(Answered());
        Plan.Add(OpenChoice("rozmowa 1: pytanie 3"));
        Plan.Add(ChooseQuestion(fromLast: false));
        Plan.Add(Answered());
        Plan.Add(ExitChoiceIfOpen());
        Plan.Add(Do("End na postaci po trzech pytaniach", () => { SelectKey(MitaKey); Press(Keys.ItemDescribe, "End"); }));
        Plan.Add(Sleep(1.0f));
        Plan.Add(Do("bez znaku zapytania po pytaniach", () =>
        {
            Targets.RefreshNow();
            var m = Targets.All.FirstOrDefault(t => Match(t, MitaKey));
            string d = m == null ? "(brak postaci)" : WalkNav.DescribeText(m);
            bool icon = d.Contains("znak zapytania");
            Log(icon ? "TEST-STEP-FAIL" : "TEST-STEP", $"CHOICE-ICON: po trzech pytaniach opis postaci: {d}");
        }));

        foreach (var k in new[] { "oi.Interactive Scanner", "oi.Interactive PC", "oi.Interactive PortativeMonitor", "oi.Interactive AddCloth", "oi.Interactive Anita" })
            Plan.Add(Conversation(N(k)));

        Plan.Add(EnsureRoom("salon"));
        Plan.Add(WaitDialogueIdle(1.5f, 10f));
        Plan.Add(TargetsReport("salon"));
        Plan.Add(DryRoutes("salon"));

        Plan.Add(Conversation(N("oi.Interactive Glasses"), hintKey: "E", hintText: "Tak"));
        Plan.Add(Conversation(N("oi.Interactive Television"), hintKey: "Q", hintText: "Nie próbuj", maxWait: 90f));
        Plan.Add(Conversation(N("oi.Interactive Smartphone")));
        Plan.Add(Conversation(N("oi.Interactive Books")));
        Plan.Add(Conversation(N("oi.Interactive Umbr")));
        Plan.Add(Conversation(N("oi.Interactive HandlerExit")));
        Plan.Add(Conversation(N("oi.Interactive Electro")));
        Plan.Add(EnsureRoom("łazienka"));
        Plan.Add(TargetsReport("łazienka"));
        Plan.Add(DryRoutes("łazienka"));
        Plan.Add(Conversation(N("oi.Interactive Mirror")));
        Plan.Add(EnsureRoom("kuchnia"));
        Plan.Add(TargetsReport("kuchnia"));
        Plan.Add(DryRoutes("kuchnia"));
        Plan.Add(Conversation(N("oi.Interactive OldTV")));

        Plan.Add(Do("wariant: G bez zwrotu wzroku", () => { Interact.TestFaceOverride = false; Log("TEST-VARIANT", "G na pierścionku bez zwrotu wzroku (jak RemoteUseFacesTarget = false)"); }));
        Plan.Add(Do("End na pierścionku", () => { if (SelectName(N("oi.Interactive Ring"))) Press(Keys.ItemDescribe, "End"); }));
        Plan.Add(Sleep(1.5f));
        Plan.Add(RemoteStep(N("oi.Interactive Ring")));
        Plan.Add(Do("położenie po pierścionku", () => { Interact.TestFaceOverride = null; LogPlayerVsBox("po pierścionku"); LookBoxDry(); }));
        if (!Chain) Plan.Add(InsideBoxProbe());
        Plan.Add(Sleep(3.0f));
        Plan.Add(Do("położenie 3 s po pierścionku", () => LogPlayerVsBox("3 s po pierścionku")));
        Plan.Add(WaitDialogueIdle(1.0f, 8f));
        Plan.Add(LookPolicyKitchenDoor());

        Plan.Add(WaitFor("gest postaci", () => Active(Location3Profile.LookCarrot), 60f));
        Plan.Add(WaitForSoft("zdanie o geście bez ruchu", () => Said("deskę z marchewką"), 6f));
        Plan.Add(Do("zwrot do postaci, gdy gestu nie widać", () =>
        {
            if (Said("deskę z marchewką")) return;
            Log("TEST-STEP", $"gest poza kadrem; zwrot do postaci; {CharacterSight.Report("mita")}");
            if (SelectKey(MitaKey)) Press(Keys.ItemDescribe, "zwrot do postaci", KeyCode.LeftShift);
        }));
        Plan.Add(WaitFor("zdanie o geście", () => Said("deskę z marchewką"), 15f));
        if (!Chain)
        {
            Plan.Add(GoUnlessFired(Location2FurnitureName("kuchnia.kuchenka"), () => !Exists(Location3Profile.LookCarrot)));
            Plan.Add(Do("położenie przy kuchence", () => { var f = WorldRefs.FeetOrZero; Log("TEST-STEP", $"przy kuchence: stopy {f.x:F2};{f.z:F2}; {CharacterSight.Report("mita")}"); }));
        }
        Plan.Add(FaceNamed(N("t.board")));
        Plan.Add(Sleep(2.0f));
        Plan.Add(LookPolicy("gest", () => !Exists(Location3Profile.LookCarrot) || !Active(Location3Profile.Q3 + "/Time StartShowCarrot")));

        Plan.Add(WaitFor("deska do użycia", () => Targets.All.Any(t => t.Kind == TargetKind.Interactive && t.Name == N("t.board")), 60f));
        Plan.Add(WaitDialogueIdle(1.0f, 10f));
        Plan.Add(Do("End na desce", () => { if (SelectName(N("t.board"))) Press(Keys.ItemDescribe, "End"); }));
        Plan.Add(Sleep(1.0f));
        Plan.Add(RemoteStep(N("t.board")));
        Plan.Add(Cutting());
        Plan.Add(WaitFor("koniec krojenia", () => Active(Location3Profile.Q4), 20f));

        Plan.Add(WaitFor("cel 3", () => Hint() == 3, 40f));
        Plan.Add(EnsureRoom("łazienka"));
        Plan.Add(Do("wejście do łazienki", () => { var f = WorldRefs.FeetOrZero; Log("TEST-STEP", $"łazienka: koniec wejścia w {f.x:F2};{f.z:F2}"); }));
        Plan.Add(WaitForSoft("kratka po wejściu", () => Active(Location3Profile.Q4 + "/Animation Vent"), 6f));
        Plan.Add(VentFallback());
        Plan.Add(WaitWalkAgain(8f));
        Plan.Add(RemoteStep(N("oi.Scissors Item")));
        Plan.Add(WaitWalkAgain(8f));
#if FULL
        if (FullPlayAutopilot.Variant("zostan")) Plan.Add(VentGuardProbe());
        else
#endif
        Plan.Add(VentOpen());
        Plan.Add(WaitWalkAgain(25f));

        Plan.Add(EnsureRoom("kuchnia"));
        Plan.Add(WaitDialogueIdle(1.5f, 10f));
        Plan.Add(RemoteStep(N("oi.Kitchen Chair 4")));
#if FULL
        Plan.Add(WaitFor("prośby gry o sos", () => KeyHintWatcher.VisibleComponent("E") != null, 40f));
        Plan.Add(Sleep(1.0f));
        if (TestGuards.LayerBInstalled || FullPlayAutopilot.Variant("zostan")) Plan.Add(KeyHintStep("E", "sos", wait: 30f));
        else Plan.Add(KeyHintStep("Q", "Odmów", wait: 30f));
        Plan.Add(WaitFor("prośba o nożyczki", () => KeyHintWatcher.VisibleComponent("E") != null, 120f));
        Plan.Add(Sleep(1.0f));
        Plan.Add(KeyHintStep("Q", null, optional: true));
        Plan.Add(WaitFor("prośba o E wraca", () => KeyHintWatcher.VisibleComponent("E") != null, 90f));
        Plan.Add(Sleep(1.5f));
        Plan.Add(KeyHintStep("E", "nożyczki"));
#else
        Plan.Add(WaitFor("dwie prośby gry przy stole", () => KeyHintWatcher.VisibleComponent("E") != null, 25f));
        Plan.Add(Sleep(1.0f));
        Plan.Add(KeyHintStep("Q", "Cartridge", optional: true));
        Plan.Add(WaitFor("prośba o E wraca", () => KeyHintWatcher.VisibleComponent("E") != null, 90f));
        Plan.Add(Sleep(1.5f));
        Plan.Add(KeyHintStep("E", "nożyczki"));
        Plan.Add(KeyHintStep("E", "Odmów", wait: 40f));
#endif
        for (int q = 0; q < 5; q++)
        {
            Plan.Add(WaitForChoiceOpen("rozmowa 2: odpowiedź " + (q + 1), 90f));
            Plan.Add(ChooseQuestion(fromLast: false));
            Plan.Add(Answered(within: 25f));
        }
        Plan.Add(WaitForChoiceOpen("rozmowa 2: ostatnia odpowiedź", 90f));
        Plan.Add(ChoosePosition(0, fromLast: false));

        Plan.Add(KeyHintStep("E", "Wstań", wait: 90f));
        Plan.Add(WaitFor("cel 5", () => Hint() == 5, 20f));
        Plan.Add(WaitWalkAgain(10f));
        Plan.Add(SinkDry());
        Plan.Add(Chain ? Go(Location2FurnitureName("kuchnia.koszyki")) : Go(DoorTo("salon")));
        Plan.Add(Do("start marszu do zlewu", () => { var f = WorldRefs.FeetOrZero; Log("TEST-STEP", $"marsz do zlewu z {f.x:F2};{f.z:F2}"); }));
        Plan.Add(Go(Location2FurnitureName("kuchnia.zlew")));
        Plan.Add(WaitForSoft("naczynia w zlewie", () => !ArmedZone(Location3Profile.Q5 + "/TriggerDrop Plate"), 8f));

        Plan.Add(WaitDialogueIdle(2.0f, 20f));
        Plan.Add(WaitWalkAgain(10f));
        Plan.Add(GoToCharacterAfterSink());

        Plan.Add(KeyHintStep("E", "wstać", wait: 90f));
        Plan.Add(Leading());
        Plan.Add(KeyHintStep("E", "tabletki", wait: 90f));

        Plan.Add(WaitFor("ciemność", () => Active(Location3Profile.Q7), 30f));
        Plan.Add(Sleep(7f));
        Plan.Add(Do("F1 w ciemności", () => Press(Keys.Info1, "F1")));
        Plan.Add(Sleep(1.0f));
        Plan.Add(WaitQuiet(6f));
        Plan.Add(Do("B w ciemności", () => Press(Keys.Where, "B")));
        Plan.Add(Sleep(1.0f));
        Plan.Add(Do("lista w ciemności", () =>
        {
            Targets.RefreshNow();
            Log("TEST-STEP", $"DARK: pokój {Targets.PlayerRoom}, celów na liście {Targets.All.Count}: {string.Join("; ", Targets.All.Select(t => t.Name))}");
        }));

        Plan.Add(WaitFor("zmiana sceny", () => SceneKind.BuildIndex > SceneKind.ThirdLocationIndex, 150f));
    }

    private static int Hint()
    {
        try { return WorldRefs.World?.indexHint ?? -1; } catch { return -1; }
    }

    private static bool Active(string rel) => Profile?.Active(rel) ?? false;
    private static bool Exists(string rel) => Profile?.Exists(rel) ?? false;
    private static bool ArmedZone(string rel) => Profile?.O.ZoneArmed(rel) ?? false;

    private static string Location2FurnitureName(string id) => Location3Furniture.All.First(d => d.Id == id).Name;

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

    private static bool SelectName(string name) => SelectKey(name);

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

    private static Step GoNear(string want)
    {
        var go = Go(want);
        return new Step
        {
            Name = "podejdź do: " + want,
            Timeout = go.Timeout,
            Init = () => go.Init(),
            Run = () =>
            {
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => Match(x, want));
                if (t != null && t.FlatDistance(WorldRefs.FeetOrZero) <= 2f && !Locomotion.Active) return St.Done;
                return go.Run();
            },
        };
    }

    private static Step RemoteStep(string want)
    {
        int stage = 0, presses = 0, clicks = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "G: " + want,
            Timeout = 30f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 10f); },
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
                Log("TEST-STEP-FAIL", $"G nie użyło: {want}");
                return St.Failed;
            },
        };
    }

    private static Step Conversation(string want, string hintKey = null, string hintText = null, float maxWait = 60f)
    {
        var g = RemoteStep(want);
        int stage = 0, lines = 0;
        float at = 0f;
        var hint = hintKey == null ? null : KeyHintStep(hintKey, hintText, wait: maxWait);
        return new Step
        {
            Name = "rozmowa przy: " + want,
            Timeout = maxWait + 40f,
            Init = () => { stage = 0; g.Init(); hint?.Init(); },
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
                        if (Dialogue3DReader.Count > lines || Now - at > 20f) { stage = hint != null ? 2 : 3; at = Now; }
                        return St.Running;
                    case 2:
                    {
                        var r = hint.Run();
                        if (r == St.Running) return St.Running;
                        stage = 3; at = Now;
                        return St.Running;
                    }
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
                    if (Forbidden(h))
                    {
                        Log("TEST-STEP-FAIL", $"strażnik: odmowa KeyDown na prośbie zaliczającej osiągnięcie ({text})");
                        return St.Failed;
                    }
                    if (!string.IsNullOrEmpty(expect) && text.IndexOf(expect, StringComparison.OrdinalIgnoreCase) < 0)
                        Log("TEST-STEP", $"prośba {key} ma inny tekst niż oczekiwany „{expect}”: {text}");
                    try { h.KeyDown(); Act("klawisz gry " + key); Log("TEST-STEP", $"Interface_KeyHint_Key.KeyDown() zamiast {key} gry: {text}"); }
                    catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown", ex); return St.Failed; }
                    stage = 2; at = Now;
                    return St.Running;
                }
                return Now - at < 1.5f ? St.Running : St.Done;
            },
        };
    }

    private static bool Forbidden(Interface_KeyHint_Key h)
    {
        try
        {
            if (h.nameFile == "LocationHintKey Location General" && h.indexString == 40) return true;
            string path = UiText.PathOf(h.gameObject);
            if (path.Contains("Television/3D HintKey Yes")) return true;
            string d = UiText.Collapse(h.textDescription?.text ?? string.Empty);
            if (d.IndexOf("Wypij", StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        catch { return true; }
        return false;
    }

    private static Step PassExpectLocked(string want)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "przejście (zamknięte?): " + want,
            Timeout = 45f,
            Soft = true,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 6f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r != St.Done) return r;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    Press(Keys.Use, "przejście: " + want, KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                var f = WorldRefs.FeetOrZero;
                Log("TEST-STEP", $"przejście {want}: wynik {Locomotion.LastResult}, stopy {f.x:F2};{f.z:F2}, rotX {Look.Yaw:F0}");
                return St.Done;
            },
        };
    }

    private static Step TurnBackForCharacter()
    {
        int stage = 0, mita0 = 0;
        float at = 0f;
        return new Step
        {
            Name = "zwrot w tył i postać",
            Timeout = 40f,
            Init = () => { stage = 0; },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                        if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        Targets.RefreshNow();
                        mita0 = Dialogue3DReader.CountOf(0);
                        Log("TEST-STEP", $"przed zwrotem: postać na liście {Targets.All.Any(t => Match(t, MitaKey))}, {CharacterSight.Report("mita")}");
                        Press(Keys.TurnBack, "zwrot w tył");
                        stage = 1; at = Now;
                        return St.Running;
                    case 1:
                        if (Dialogue3DReader.CountOf(0) > mita0) { Log("TEST-STEP", "E2: powitanie ruszyło po zwrocie w tył"); return St.Done; }
                        if (Now - at < 4f) return St.Running;
                        Log("TEST-STEP", $"E2: po zwrocie w tył bez powitania; {CharacterSight.Report("mita")}");
                        if (!Targets.All.Any(t => Match(t, MitaKey))) { Press(Keys.TurnBack, Strings.T("walk.look_around"), KeyCode.LeftShift); stage = 2; at = Now; return St.Running; }
                        SelectKey(MitaKey);
                        Press(Keys.ItemDescribe, "zwrot do postaci", KeyCode.LeftShift);
                        stage = 3; at = Now;
                        return St.Running;
                    case 2:
                        if (Dialogue3DReader.CountOf(0) > mita0) { Log("TEST-STEP", "E2: powitanie ruszyło po rozglądaniu"); return St.Done; }
                        if (Now - at < 6f) return St.Running;
                        SelectKey(MitaKey);
                        Press(Keys.ItemDescribe, "zwrot do postaci", KeyCode.LeftShift);
                        stage = 3; at = Now;
                        return St.Running;
                    default:
                        if (Dialogue3DReader.CountOf(0) > mita0) { Log("TEST-STEP", "E2: powitanie ruszyło po zwrocie do postaci"); return St.Done; }
                        return Now - at < 8f ? St.Running : St.Failed;
                }
            },
        };
    }

    private static Step OpenChoice(string label)
    {
        int stage = 0, opens = 0;
        float at = 0f;
        return new Step
        {
            Name = "otwarcie wyboru: " + label,
            Timeout = 40f,
            Init = () => { stage = 0; },
            Run = () =>
            {
                if (stage == 0)
                {
                    if (ChoiceReader.Open && ChoiceReader.Count > 0)
                    {
                        Log("TEST-CHOICE", $"{label}: okno otworzyło się samo, {ChoiceReader.Count} odpowiedzi, indeksy od góry {string.Join(",", ChoiceReader.Indexes)}: {string.Join(" | ", ChoiceReader.Texts)}");
                        return St.Done;
                    }
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    if (!SelectKey(MitaKey)) return St.Running;
                    opens = ChoiceReader.Opens;
                    InjectRemote("postać");
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (ChoiceReader.Open && ChoiceReader.Opens > opens && ChoiceReader.Count > 0)
                {
                    Log("TEST-CHOICE", $"{label}: okno {ChoiceReader.Count} odpowiedzi, indeksy od góry {string.Join(",", ChoiceReader.Indexes)}: {string.Join(" | ", ChoiceReader.Texts)}");
                    return St.Done;
                }
                if (Now - at < 3f) return St.Running;
                stage = 0;
                return St.Running;
            },
        };
    }

    private static Step WaitForChoiceOpen(string label, float timeout)
    {
        int opens = -1;
        return new Step
        {
            Name = "okno wyboru: " + label,
            Timeout = timeout,
            Init = () => opens = -1,
            Run = () =>
            {
                if (opens < 0) opens = ChoiceReader.Opens - (ChoiceReader.Open ? 1 : 0);
                if (!ChoiceReader.Open || ChoiceReader.Opens <= opens || ChoiceReader.Count == 0) return St.Running;
                Log("TEST-CHOICE", $"{label}: okno {ChoiceReader.Count} odpowiedzi, indeksy od góry {string.Join(",", ChoiceReader.Indexes)}: {string.Join(" | ", ChoiceReader.Texts)}");
                return St.Done;
            },
        };
    }

    private static Step ChoosePosition(int pos, bool fromLast)
    {
        int stage = 0, presses = 0, enters = 0;
        float at = 0f;
        return new Step
        {
            Name = $"wybór pozycji {pos + 1}{(fromLast ? " (z dołu w górę)" : "")}",
            Timeout = 30f,
            Init = () => { stage = fromLast ? 0 : 1; presses = 0; },
            Run = () =>
            {
                if (!ChoiceReader.Open) return stage >= 2 ? St.Done : St.Running;
                int cur = ChoiceReader.SelectedPosition;
                switch (stage)
                {
                    case 0:
                        if (cur >= ChoiceReader.Count - 1) { Press(Keys.ItemNext, "Page Down na brzegu"); stage = 1; return St.Running; }
                        if (++presses > 20) return St.Failed;
                        Press(Keys.ItemNext, "Page Down");
                        return St.Running;
                    case 1:
                        if (cur == pos)
                        {
                            enters = ChoiceReader.EnterChoices;
                            Log("TEST-CHOICE", $"Enter na {pos + 1} z {ChoiceReader.Count}: {ChoiceReader.Texts.ElementAtOrDefault(pos)}");
                            Press(Keys.Use, "Enter w wyborze");
                            stage = 2; at = Now;
                            return St.Running;
                        }
                        if (++presses > 40) return St.Failed;
                        Press(cur > pos ? Keys.ItemPrev : Keys.ItemNext, cur > pos ? "Page Up" : "Page Down");
                        return St.Running;
                    default:
                        if (ChoiceReader.EnterChoices > enters) return St.Done;
                        return Now - at < 2f ? St.Running : St.Failed;
                }
            },
        };
    }

    private static Step ChooseQuestion(bool fromLast)
    {
#if FULL
        int stage = 0, presses = 0, enters = 0;
        float at = 0f;
        return new Step
        {
            Name = $"wybór pytania{(fromLast ? " (z dołu w górę)" : "")}",
            Timeout = 30f,
            Init = () => { stage = fromLast ? 0 : 1; presses = 0; },
            Run = () =>
            {
                if (!ChoiceReader.Open) return stage >= 2 ? St.Done : St.Running;
                int cur = ChoiceReader.SelectedPosition;
                var ends = ChoiceReader.EndsTalk;
                int want = Enumerable.Range(0, ends.Count).FirstOrDefault(i => !ends[i]);
                switch (stage)
                {
                    case 0:
                        if (cur >= ChoiceReader.Count - 1) { Press(Keys.ItemNext, "Page Down na brzegu"); stage = 1; return St.Running; }
                        if (++presses > 20) return St.Failed;
                        Press(Keys.ItemNext, "Page Down");
                        return St.Running;
                    case 1:
                        if (cur == want)
                        {
                            enters = ChoiceReader.EnterChoices;
                            Log("TEST-CHOICE", $"Enter na {want + 1} z {ChoiceReader.Count}: {ChoiceReader.Texts.ElementAtOrDefault(want)} (numery gry od góry {string.Join(",", ChoiceReader.KeyNumbers)})");
                            Press(Keys.Use, "Enter w wyborze");
                            stage = 2; at = Now;
                            return St.Running;
                        }
                        if (++presses > 40) return St.Failed;
                        Press(cur > want ? Keys.ItemPrev : Keys.ItemNext, cur > want ? "Page Up" : "Page Down");
                        return St.Running;
                    default:
                        if (ChoiceReader.EnterChoices > enters) return St.Done;
                        return Now - at < 2f ? St.Running : St.Failed;
                }
            },
        };
#else
        return ChoosePosition(0, fromLast);
#endif
    }

    private static Step ExitChoiceIfOpen()
    {
        Step inner = null;
        bool skip = false;
        return new Step
        {
            Name = "wyjście z okna, które otworzyło się samo",
            Timeout = 35f,
            Soft = true,
            Init = () =>
            {
                skip = !ChoiceReader.Open;
                inner = ChooseText("Nieważne", fromLast: false);
                inner.Init?.Invoke();
                Log("TEST-CHOICE", skip ? "po pytaniach okno zamknięte" : "po pytaniach okno otwarte samo; wyjście");
            },
            Run = () => skip ? St.Done : inner.Run(),
        };
    }

    private static Step ChooseText(string startsWith, bool fromLast)
    {
        int stage = 0, presses = 0, enters = 0;
        float at = 0f;
        return new Step
        {
            Name = "wybór: " + startsWith,
            Timeout = 30f,
            Init = () => { stage = 0; presses = 0; },
            Run = () =>
            {
                if (!ChoiceReader.Open) return stage >= 1 ? St.Done : St.Running;
                if (stage == 0)
                {
                    int want = ChoiceReader.Texts.ToList().FindIndex(t => t.StartsWith(startsWith, StringComparison.OrdinalIgnoreCase));
                    if (want < 0) { Log("TEST-STEP-FAIL", $"brak odpowiedzi {startsWith}"); return St.Failed; }
                    int cur = ChoiceReader.SelectedPosition;
                    if (cur == want)
                    {
                        enters = ChoiceReader.EnterChoices;
                        Log("TEST-CHOICE", $"Enter na {want + 1} z {ChoiceReader.Count}: {ChoiceReader.Texts.ElementAtOrDefault(want)}");
                        Press(Keys.Use, "Enter w wyborze");
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    if (++presses > 30) return St.Failed;
                    Press(cur > want ? Keys.ItemPrev : Keys.ItemNext, cur > want ? "Page Up" : "Page Down");
                    return St.Running;
                }
                if (ChoiceReader.EnterChoices > enters) return St.Done;
                return Now - at < 2f ? St.Running : St.Failed;
            },
        };
    }

    private static Step TestEscape()
    {
        return Do("TEST-SIM Escape w wyborze", () =>
        {
            var dc = ChoiceReader.Current;
            if (dc == null) { Log("TEST-STEP-FAIL", "TEST-SIM Escape: brak otwartego okna"); return; }
            try
            {
                ChoiceReader.NoteTestEscape();
                Act("TEST-SIM Escape");
                dc.EscapeClick();
                Log("TEST-SIM", "DialogueChanger.EscapeClick() zamiast Escape gry");
            }
            catch (Exception ex) { ModLog.Call("DialogueChanger.EscapeClick", ex); }
        });
    }

    private static Step WaitChoiceClosed() => WaitFor("okno wyboru zamknięte", () => !ChoiceReader.Open, 10f);

    private static Step Answered(float within = 15f)
    {
        int mita0 = 0, stage = 0;
        float at = 0f;
        return new Step
        {
            Name = "odpowiedź postaci",
            Timeout = within + 60f,
            Init = () => { mita0 = Dialogue3DReader.CountOf(0); stage = 0; at = Now; },
            Run = () =>
            {
                int n = Dialogue3DReader.CountOf(0) - mita0;
                if (stage == 0)
                {
                    if (n >= 2) { Log("TEST-CHOICE", $"odpowiedź: {n} kwestii postaci w {Now - at:F1} s"); stage = 1; return St.Running; }
                    if (Now - at > within) { Log("TEST-STEP-FAIL", $"CHOICE-ANSWER: {n} kwestii postaci w {within:F0} s"); stage = 1; }
                    return St.Running;
                }
                if (ChoiceReader.Open) return St.Done;
                if (Now - Dialogue3DReader.LastAt < 2.5f || Speech.ProtectedBusy()) return St.Running;
                if (GameplayGate.Mode != GameplayMode.Walk && !ChoiceReader.Open) return St.Running;
                return St.Done;
            },
        };
    }

    private static Step LookPolicy(string label, Func<bool> done)
    {
        int stage = 0;
        float at = 0f;
        string[] names = { "F1", "zwrot do postaci", "przejście przez drzwi kuchni", "rozglądanie" };
        return new Step
        {
            Name = "zachowanie gracza: " + label,
            Timeout = 80f,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                if (done()) { Log("TEST-STEP", $"{label}: dalszy ciąg gry po akcji „{_action}” ({Now - _actionAt:F1} s)"); return St.Done; }
                if (stage > 0 && (Now - at < 6f || Locomotion.Active || Look.LookingAround)) return St.Running;
                if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                if (stage >= names.Length) { Log("TEST-STEP-FAIL", $"{label}: gra nie ruszyła po zwykłym zachowaniu"); DumpState(); return St.Failed; }
                Log("TEST-STEP", $"{label}: akcja {stage + 1}: {names[stage]}; {CharacterSight.Report("mita")}");
                switch (stage)
                {
                    case 0: Press(Keys.Info1, "F1"); break;
                    case 1: SelectKey(MitaKey); Press(Keys.ItemDescribe, "zwrot do postaci", KeyCode.LeftShift); break;
                    case 2: SelectKey(DoorTo("salon")); Press(Keys.Use, "przejście przez drzwi kuchni", KeyCode.LeftShift); break;
                    default: Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift); break;
                }
                stage++;
                at = Now;
                return St.Running;
            },
        };
    }

    private static Step LookPolicyKitchenDoor()
    {
        int stage = 0;
        float at = 0f;
        string[] names = { "F1", "obrót w stronę dźwięku drzwi", "zwrot do postaci", "przejście przez drzwi kuchni", "rozglądanie" };
        Func<bool> done = () => !Exists(Location3Profile.KitchenLook) && Exists(Location3Profile.Q3);
        return new Step
        {
            Name = "zachowanie gracza: drzwi kuchni",
            Timeout = 90f,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                if (done()) { Log("TEST-STEP", $"drzwi kuchni: dalszy ciąg gry po akcji „{_action}” ({Now - _actionAt:F1} s); wyjść z bryły {LookBoxGuard.Moves}"); return St.Done; }
                if (stage > 0 && (Now - at < 6f || Locomotion.Active || Look.LookingAround)) return St.Running;
                if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                if (stage >= names.Length) { Log("TEST-STEP-FAIL", "drzwi kuchni: gra nie ruszyła po zwykłym zachowaniu"); DumpState(); return St.Failed; }
                Log("TEST-STEP", $"drzwi kuchni: akcja {stage + 1}: {names[stage]}; {CharacterSight.Report("mita")}; wyjść z bryły {LookBoxGuard.Moves}");
                switch (stage)
                {
                    case 0: Press(Keys.Info1, "F1"); break;
                    case 1:
                    {
                        int hour = SaidHour("Słychać drzwi kuchni") ?? SaidHour("zamykane drzwi kuchni") ?? 0;
                        TurnHours(hour, "obrót w stronę dźwięku drzwi");
                        break;
                    }
                    case 2: SelectKey(MitaKey); Press(Keys.ItemDescribe, "zwrot do postaci", KeyCode.LeftShift); break;
                    case 3: SelectKey(DoorTo("salon")); Press(Keys.Use, "przejście przez drzwi kuchni", KeyCode.LeftShift); break;
                    default: Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift); break;
                }
                stage++;
                at = Now;
                return St.Running;
            },
        };
    }

    private static int? SaidHour(string needle)
    {
        try
        {
            using var fs = new FileStream(ModLog.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            if (fs.Length > 400000) fs.Seek(-400000, SeekOrigin.End);
            var lines = sr.ReadToEnd().Split('\n');
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                var l = lines[i];
                if (!(l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) || !l.Contains(needle)) continue;
                var m = System.Text.RegularExpressions.Regex.Match(l, @"na godzinie (\d+)");
                if (m.Success) return int.Parse(m.Groups[1].Value);
            }
        }
        catch { }
        return null;
    }

    private static void TurnHours(int hour, string action)
    {
        hour = ((hour % 12) + 12) % 12;
        if (hour == 0) { Press(Keys.Info1, action + " (na wprost: tylko F1)"); return; }
        bool right = hour <= 6;
        int n = right ? hour : 12 - hour;
        if (n == 6) { Press(Keys.TurnBack, action); return; }
        var key = right ? Keys.TurnRight : Keys.TurnLeft;
        for (; n >= 3; n -= 3) Keys.Inject(key, null, KeyCode.LeftShift);
        for (; n > 0; n--) Keys.Inject(key);
        Act(action);
    }

    private static Step GoUnlessFired(string want, Func<bool> fired)
    {
        var go = Go(want);
        bool skip = false;
        return new Step
        {
            Name = "idź (jeśli trzeba): " + want,
            Timeout = go.Timeout,
            Init = () => { skip = fired(); if (!skip) go.Init(); },
            Run = () =>
            {
                if (skip) { Log("TEST-STEP", $"bez marszu do {want}: gra już ruszyła dalej"); return St.Done; }
                var r = go.Run();
                if (r == St.Running && fired() && !Locomotion.Active) return St.Done;
                return r;
            },
        };
    }

    private static Step SinkDry()
    {
        return Do("zlew na sucho z trzech miejsc", () =>
        {
            Targets.RefreshNow();
            var sink = Targets.All.FirstOrDefault(t => t.Name == Location2FurnitureName("kuchnia.zlew"));
            if (sink == null) { Log("TEST-STEP-FAIL", "SINK-DRY: zlewu nie ma na liście"); return; }
            Bounds? zone = null;
            try { var c = Profile?.Go(Location3Profile.Q5 + "/TriggerDrop Plate")?.GetComponent<Collider>(); if (c != null) zone = c.bounds; } catch { }
            var feet = WorldRefs.FeetOrZero;
            var starts = new[] { ("stąd", feet), ("spod drzwi", new Vector3(6.05f, feet.y, 0.49f)), ("ze wschodu", new Vector3(9.3f, feet.y, -0.25f)) };
            foreach (var (label, from) in starts)
            {
                var g = Furniture.ApproachGoal(sink, from);
                bool inside = zone.HasValue && Geo.InsideXZ(zone.Value, g.Point);
                Log(inside ? "TEST-STEP" : "TEST-STEP-FAIL", $"SINK-DRY {label} ({from.x:F2};{from.z:F2}): punkt {g.Point.x:F2};{g.Point.z:F2}, tam gdzie gra czeka: {(inside ? "tak" : "nie")}");
            }
        });
    }

    private static Step FaceNamed(string name)
    {
        int presses = 0;
        float start = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "zwrot do: " + name,
            Timeout = 20f,
            Init = () => { presses = 0; start = Now; select = SelectRun(name, () => presses, () => presses++, () => Now - start < 8f); },
            Run = () =>
            {
                var r = select();
                if (r != St.Done) return r;
                if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                Press(Keys.ItemDescribe, "zwrot do: " + name, KeyCode.LeftShift);
                return St.Done;
            },
        };
    }

    private const float CutReaction = 0.4f;

    private static Step Cutting()
    {
        int lastMove = -1, mismatchMove = -1, words = 0, waits = 0, waitMove = -1;
        bool started = false, held = false, heldDown = true, keyTried = false, endTried = false;
        float wordAt = 0f, wrongSince = -1f;
        return new Step
        {
            Name = "krojenie (TEST-SIM)",
            Timeout = 150f,
            Init = () => { lastMove = -1; mismatchMove = -1; words = 0; waits = 0; waitMove = -1; started = false; held = false; wrongSince = -1f; keyTried = false; endTried = false; },
            Run = () =>
            {
                var p = Profile;
                if (p == null) return St.Running;
                var cut = p.Cut;
                if (!cut.Playing)
                {
                    if (started && Active(Location3Profile.Q4))
                    {
                        Log("TEST-SIM", $"krojenie: koniec; ruchów {cut.Moves}, słów kierunku {cut.Words}, ruchów czekających na słowo {waits}, reakcja {CutReaction:F1} s");
                        return St.Done;
                    }
                    return St.Running;
                }
                if (!started)
                {
                    started = true;
                    heldDown = true;
                    wordAt = Now;
                    words = cut.Words;
                    Log("TEST-SIM", $"krojenie: start; zdanie startowe padło: {SceneBeats.HasFired("cut_start")}");
                }
                if (cut.Words != words) { words = cut.Words; wordAt = Now; heldDown = cut.LastWordDown; held = false; }
                if (cut.Auto) { wrongSince = -1f; return St.Running; }
                var comp = p.O.Comp<Location3CutCarrot>(Location3Profile.CutCarrot);
                if (comp == null) return St.Running;
                int move = cut.Moves;
                if (Now - wordAt < CutReaction)
                {
                    if (waitMove != move) { waitMove = move; waits++; }
                    return St.Running;
                }
                if (!held) { held = true; Act("TEST-SIM krojenie"); }
                if (move == 6 && !keyTried) { keyTried = true; Press(Keys.TurnRight, "kropka w czasie krojenia"); return St.Running; }
                if (move == 10 && !endTried) { endTried = true; if (SelectName(N("t.board"))) Press(Keys.ItemDescribe, "End na desce w czasie krojenia"); return St.Running; }
                bool gameDown = cut.PhaseDown;
                if (heldDown != gameDown)
                {
                    if (wrongSince < 0f) wrongSince = Now;
                    if (Now - wrongSince > 1.0f && mismatchMove != move)
                    {
                        mismatchMove = move;
                        Log("TEST-CUT-MISMATCH", $"ruch {move + 1}: ostatnie słowo moda {(heldDown ? "w dół" : "w górę")}, gra czeka na {(gameDown ? "w dół" : "w górę")}");
                    }
                    return St.Running;
                }
                wrongSince = -1f;
                try
                {
                    comp.animationTime += Time.deltaTime;
                    var times = comp.timesCut;
                    int idx = comp.indexTimeCut;
                    if (times != null && idx < times.Length && comp.animationTime >= times[idx])
                    {
                        comp.Cut();
                        if (lastMove != idx) { lastMove = idx; Log("TEST-SIM", $"krojenie: ruch {idx + 1} {(gameDown ? "w dół" : "w górę")}"); }
                        Act("TEST-SIM krojenie");
                    }
                }
                catch (Exception ex) { ModLog.Call("Location3CutCarrot (test)", ex); return St.Failed; }
                return St.Running;
            },
        };
    }

    private static Step Leading()
    {
        bool logged = false;
        return new Step
        {
            Name = "prowadzenie (TEST-SIM)",
            Timeout = 90f,
            Init = () => logged = false,
            Run = () =>
            {
                var p = Profile;
                if (p == null) return St.Running;
                if (p.Led.Finished) { Log("TEST-SIM", $"prowadzenie: koniec, postęp {p.Led.Progress:F2}"); return St.Done; }
                if (!p.Led.Walking) return St.Running;
                if (!SceneBeats.HasFired("led_start")) return St.Running;
                if (!Said("strzałkę w górę albo W")) return St.Running;
                var comp = p.O.Comp<Location3WalkToToilet>(Location3Profile.WalkToToilet);
                if (comp == null) return St.Running;
                if (!logged) { logged = true; Log("TEST-SIM", "prowadzenie: start trzymania (timeWalk = 0,5 co klatkę)"); }
                try { comp.timeWalk = 0.5f; } catch (Exception ex) { ModLog.Call("Location3WalkToToilet (test)", ex); return St.Failed; }
                Act("TEST-SIM prowadzenie");
                return St.Running;
            },
        };
    }

    private static Step VentFallback()
    {
        var go = GoFarthest();
        bool skip = false;
        return new Step
        {
            Name = "łazienka: zwiedzanie, gdy nic się nie stało",
            Timeout = go.Timeout,
            Soft = true,
            Init = () => { skip = Active(Location3Profile.Q4 + "/Animation Vent"); if (!skip) go.Init(); },
            Run = () =>
            {
                if (skip) { Log("TEST-STEP", "łazienka: kratka spadła po samym wejściu z krokiem"); return St.Done; }
                var r = go.Run();
                if (r != St.Running) Log("TEST-STEP", $"łazienka: po zwiedzaniu kratka spadła: {Active(Location3Profile.Q4 + "/Animation Vent")}");
                return r;
            },
        };
    }

    private static Step GoFarthest()
    {
        Step inner = null;
        return new Step
        {
            Name = "idź do najdalszego mebla",
            Timeout = 60f,
            Init = () =>
            {
                Targets.RefreshNow();
                var feet = WorldRefs.FeetOrZero;
                var far = Targets.InGroup(TargetGroup.Furniture).OrderByDescending(t => t.FlatDistance(feet)).FirstOrDefault();
                inner = far == null ? null : Go("key:" + far.Key);
                inner?.Init();
            },
            Run = () => inner == null ? St.Failed : inner.Run(),
        };
    }

#if FULL
    private static Step VentGuardProbe()
    {
        int stage = 0, clicks = 0, first = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        int presses = 0;
        bool wasActive = false;
        string want = N("oi.Bathroom Vents/VentsCap");
        return new Step
        {
            Name = "zostan: ochrona kratki (G i klawisz gry, bez drugiego naciśnięcia)",
            Timeout = 40f,
            Soft = true,
            Init = () => { stage = 0; start = Now; presses = 0; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 10f); },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                    {
                        if (!Targets.All.Any(t => t.Kind == TargetKind.Interactive && TestText.Same(t.Name, want)))
                        {
                            if (Now - start < 8f) return St.Running;
                            Log("TEST-STEP", "zostan: kratka nie jest do użycia; ochrony nie sprawdzono");
                            return St.Done;
                        }
                        var r = select();
                        if (r == St.Failed) return St.Failed;
                        if (r != St.Done || GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        clicks = Interact.Clicks; first = MiSideAccess.Gameplay.WarnedUseGuard.FirstPresses;
                        InjectRemote(want);
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                        if (Now - at < 1.5f) return St.Running;
                        Log(MiSideAccess.Gameplay.WarnedUseGuard.FirstPresses > first && Interact.Clicks == clicks ? "TEST-STEP" : "TEST-STEP-FAIL",
                            $"zostan: G na kratce: pierwszych naciśnięć ochrony {MiSideAccess.Gameplay.WarnedUseGuard.FirstPresses - first}, użyć moda {Interact.Clicks - clicks}");
                        stage = 2; at = Now;
                        return St.Running;
                    case 2:
                    {
                        if (Now - at < 2.6f) return St.Running;
                        var pm = WorldRefs.PlayerMove;
                        bool onVent = false;
                        try
                        {
                            var go = GameObject.Find(MiSideAccess.Gameplay.WarnedUseGuard.VentPath);
                            var oi = go != null ? go.GetComponent<ObjectInteractive>() : null;
                            onVent = pm != null && oi != null && pm.objectCastInteractive != null && oi.objectInteractive != null && pm.objectCastInteractive.Pointer == oi.objectInteractive.Pointer;
                        }
                        catch { }
                        if (!onVent) { Log("TEST-STEP", "zostan: wzrok gry nie na kratce; klawisza gry nie sprawdzam"); stage = 4; at = Now; return St.Running; }
                        first = MiSideAccess.Gameplay.WarnedUseGuard.FirstPresses;
                        wasActive = TestInput.Active;
                        TestInput.Active = true;
                        TestInput.Tap("Interactive", ModLog.LineNo, 0.45);
                        Log("TEST-STEP", "zostan: klawisz gry E na kratce (oś Interactive, raz)");
                        stage = 3; at = Now;
                        return St.Running;
                    }
                    case 3:
                        if (Now - at < 1.0f) return St.Running;
                        Log(MiSideAccess.Gameplay.WarnedUseGuard.FirstPresses > first ? "TEST-STEP" : "TEST-STEP-FAIL", $"zostan: klawisz gry na kratce: pierwszych naciśnięć ochrony {MiSideAccess.Gameplay.WarnedUseGuard.FirstPresses - first}");
                        stage = 4; at = Now;
                        return St.Running;
                    default:
                        if (Now - at < 2.6f) return St.Running;
                        TestInput.Active = wasActive;
                        Log("TEST-STEP", "zostan: kratka zamknięta, okno ochrony minęło bez drugiego naciśnięcia; " + ZostanTest.FlagsNow());
                        return St.Done;
                }
            },
        };
    }
#endif

    private static Step VentOpen()
    {
        int stage = 0;
        float start = 0f;
        Step g = null, e1 = null, e2 = null;
        string put = Edition.IsFull ? "Połóż" : "Włóż";
        return new Step
        {
            Name = "kratka i kartridże",
            Timeout = 80f,
            Soft = true,
            Init = () => { stage = 0; start = Now; g = RemoteStep(N("oi.Bathroom Vents/VentsCap")); e1 = KeyHintStep("E", "Sprawdź"); e2 = KeyHintStep("E", put); g.Init(); e1.Init(); e2.Init(); },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                        if (!Targets.All.Any(t => t.Kind == TargetKind.Interactive && t.Name == N("oi.Bathroom Vents/VentsCap")))
                        {
                            if (Now - start < 6f) return St.Running;
                            Log("TEST-STEP", "kratka nie jest do użycia; pomijam (opcjonalna)");
                            return St.Done;
                        }
                        { var r = g.Run(); if (r == St.Running) return r; if (r == St.Failed) return St.Failed; }
                        stage = 1;
                        return St.Running;
                    case 1:
                        { var r = e1.Run(); if (r == St.Running) return r; }
                        stage = 2;
                        return St.Running;
                    default:
                        return e2.Run();
                }
            },
        };
    }

    private static Step GoToCharacterAfterSink()
    {
        int stage = 0;
        float at = 0f;
        Step go = null, chair = null;
        return new Step
        {
            Name = "E21: marsz do postaci",
            Timeout = 150f,
            Init = () => { stage = 0; go = Go(MitaKey); go.Init(); },
            Run = () =>
            {
                bool next = Active(Location3Profile.Q6);
                switch (stage)
                {
                    case 0:
                    {
                        var r = go.Run();
                        if (r == St.Running && !next) return St.Running;
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                        if (!next && Now - at < 3f) return St.Running;
                        Log(next ? "TEST-STEP" : "TEST-STEP-FAIL", $"E21: dalszy ciąg po marszu do postaci: {(next ? "tak" : "nie")}{(next ? string.Empty : " (luka jak w 0.3.1)")}");
                        if (next) return St.Done;
                        Press(Keys.Info1, "F1");
                        chair = Go(N("oi.Kitchen Chair 4"));
                        chair.Init();
                        stage = 2; at = Now;
                        return St.Running;
                    case 2:
                    {
                        if (next) { Log("TEST-STEP-FAIL", $"E21: dalszy ciąg dopiero po akcji „{_action}” (luka jak w 0.3.1)"); return St.Done; }
                        if (Now - at < 2f) return St.Running;
                        var r = chair.Run();
                        if (r == St.Running) return St.Running;
                        if (next) return St.Done;
                        Log("TEST-STEP-FAIL", "E21: marsz do krzesła bez dalszego ciągu (luka jak w 0.3.1)");
                        chair = Go(DoorTo("salon"));
                        chair.Init();
                        stage = 3;
                        return St.Running;
                    }
                    default:
                    {
                        if (next) { Log("TEST-STEP-FAIL", $"E21: dalszy ciąg dopiero po akcji „{_action}” (luka jak w 0.3.1)"); return St.Done; }
                        var r = chair.Run();
                        if (r == St.Running) return St.Running;
                        Log("TEST-STEP-FAIL", "E21: marsz do drzwi bez dalszego ciągu (luka jak w 0.3.1)");
                        return St.Failed;
                    }
                }
            },
        };
    }

    private static readonly string[] RoomOrder = { "łazienka", "sypialnia", "salon", "kuchnia" };

    private static Step EnsureRoom(string room)
    {
        int stage = 0, presses = 0, hops = 0, retries = 0;
        float start = 0f, at = 0f, doneAt = -1f, quietFrom = -1f, hopFrom = -1f;
        Func<St> select = null;
        string next = null;
        DoorDef door = null;
        return new Step
        {
            Name = "do pokoju: " + room,
            Timeout = 180f,
            Init = () => { stage = 0; hops = 0; retries = 0; quietFrom = -1f; hopFrom = -1f; },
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
                        if (quietFrom > 0f && Now - quietFrom < 40f
                            && (Now - Dialogue3DReader.LastAt < 3f || Speech.ProtectedBusy() || GameplayGate.Mode != GameplayMode.Walk))
                            return St.Running;
                        quietFrom = -1f;
                        if (hopFrom < 0f) hopFrom = Now;
                        if (Now - hopFrom < 12f && (Speech.ProtectedBusy() || Now - Dialogue3DReader.LastAt < 1.5f)) return St.Running;
                        hopFrom = -1f;
                        int i = Array.IndexOf(RoomOrder, cur), j = Array.IndexOf(RoomOrder, room);
                        if (i < 0 || j < 0) { Log("TEST-STEP-FAIL", $"pokój {cur} poza planem domu"); return St.Failed; }
                        next = RoomOrder[i + Math.Sign(j - i)];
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
                                if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                                stage = 0;
                                quietFrom = Now;
                                _nextAt = Now + 3f;
                                return St.Running;
                            }
                            Log("TEST-STEP-FAIL", $"przejście do {next}: {res}, pokój {cur}");
                            var pm = WorldRefs.PlayerMove;
                            if (door != null && pm != null)
                            {
                                var exit = door.RoomB == next ? door.Center + door.Normal * 1.0f : door.Center - door.Normal * 1.0f;
                                try { pm.TeleportPlayer(exit, Geo.Bearing(door.Center, exit)); Log("TEST-FALLBACK", $"przesunięcie testowe do: {next}"); Act("TEST-FALLBACK przesunięcie"); }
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

    private static void LookBoxDry()
    {
        try
        {
            var c = Profile?.Go(Location3Profile.KitchenLook)?.GetComponent<Collider>();
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) { Log("LOOKBOX-DRY", "bryły nie ma (zdarzenie już ruszyło)"); return; }
            var f = WorldRefs.FeetOrZero;
            var center = new Vector3(c.bounds.center.x, f.y, c.bounds.center.z);
            Log("LOOKBOX-DRY", "ze środka bryły: " + (LookBoxGuard.DryFrom(center) ?? "punkt poza bryłą"));
        }
        catch (Exception ex) { Log("LOOKBOX-DRY", "wyjątek: " + ex.Message); }
    }

    private static Step InsideBoxProbe()
    {
        int stage = 0, moves0 = 0;
        float at = 0f, outSince = -1f;
        return new Step
        {
            Name = "TEST-SIM: gracz w środku bryły",
            Timeout = 12f,
            Init = () => { stage = 0; outSince = -1f; },
            Run = () =>
            {
                Collider c = null;
                try { c = Profile?.Go(Location3Profile.KitchenLook)?.GetComponent<Collider>(); } catch { }
                bool live = c != null && WorldRefs.Alive(c) && c.enabled && c.gameObject.activeInHierarchy;
                if (stage == 0)
                {
                    if (!live) { Log("TEST-STEP", "LOOKBOX-TEST: zdarzenie już ruszyło, próby nie ma"); return St.Done; }
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    var pm = WorldRefs.PlayerMove;
                    var f = WorldRefs.FeetOrZero;
                    var center = new Vector3(c.bounds.center.x, f.y, c.bounds.center.z);
                    try { pm.moveV = 0; pm.moveH = 0; pm.TeleportPlayer(center, pm.rotX); }
                    catch (Exception ex) { ModLog.Call("TeleportPlayer (test)", ex); return St.Failed; }
                    moves0 = LookBoxGuard.Moves;
                    Log("TEST-SIM", $"LOOKBOX-TEST: gracz postawiony w środku bryły w {center.x:F2};{center.z:F2}, rotX {Look.Yaw:F0}");
                    Act("TEST-SIM wstawienie do bryły");
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (!live) { Log("TEST-STEP", $"LOOKBOX-TEST: zdarzenie ruszyło po {Now - at:F1} s, akcja „{_action}”"); return St.Done; }
                if (LookBoxGuard.Moves > moves0) { Log("TEST-STEP", $"LOOKBOX-TEST: wyjście przez mod (LOOKBOX-OUT) po {Now - at:F1} s"); return St.Done; }
                var feet = WorldRefs.FeetOrZero;
                var q = new Vector3(feet.x, c.bounds.center.y, feet.z);
                bool inside = (c.ClosestPoint(q) - q).sqrMagnitude < 1e-6f;
                if (!inside)
                {
                    if (outSince < 0f) outSince = Now;
                    if (Now - outSince > 1.2f) { Log("TEST-STEP", $"LOOKBOX-TEST: wyjście przez fizykę gry po {outSince - at:F1} s, stopy {feet.x:F2};{feet.z:F2}"); return St.Done; }
                }
                else outSince = -1f;
                if (Now - at > 8f) { Log("TEST-STEP-FAIL", "LOOKBOX-TEST: gracz wciąż w bryle po 8 s"); return St.Failed; }
                return St.Running;
            },
        };
    }

    private static void LogPlayerVsBox(string when)
    {
        var f = WorldRefs.FeetOrZero;
        string box = "brak";
        bool inside = false;
        try
        {
            var c = Profile?.Go(Location3Profile.KitchenLook)?.GetComponent<Collider>();
            if (c != null)
            {
                var b = c.bounds;
                var q = new Vector3(f.x, b.center.y, f.z);
                var cp = c.ClosestPoint(q);
                inside = (cp - q).sqrMagnitude < 1e-6f;
                box = $"x {b.center.x - b.extents.x:F2}..{b.center.x + b.extents.x:F2}, z {b.center.z - b.extents.z:F2}..{b.center.z + b.extents.z:F2}, włączona {c.enabled}, od brzegu {(inside ? 0f : (cp - q).magnitude):F2} m";
            }
        }
        catch { }
        Log("TEST-ZONE", $"{when}: stopy {f.x:F2};{f.z:F2}, rotX {Look.Yaw:F0}, bryła {box}, gracz w środku: {inside}, wyjść z bryły {LookBoxGuard.Moves}");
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

    private static void InitWatch()
    {
        Watched.Clear();
        Watched.Add(new Watched1 { Name = "płyta przy ścianie", Kind = "TEST-LOOK", Point = new Vector3(-10.67f, 1.5f, -0.09f),
            Armed = () => Exists(Location3Profile.Q1 + "/TriggerForShowMita"), Fired = () => Active(Location3Profile.MitaBody) });
        Watched.Add(new Watched1 { Name = "pudło wokół postaci", Kind = "TEST-LOOK", Point = new Vector3(-6.34f, 1.5f, 1.16f),
            Armed = () => Exists(Location3Profile.SideMita), Fired = () => !Exists(Location3Profile.SideMita) });
        Watched.Add(new Watched1 { Name = "pudło w drzwiach kuchni", Kind = "TEST-LOOK", Point = new Vector3(6.57f, 1.5f, 0.41f),
            Armed = () => Active(Location3Profile.KitchenLook), Fired = () => !Exists(Location3Profile.KitchenLook) });
        Watched.Add(new Watched1 { Name = "gest", Kind = "TEST-LOOK", Point = new Vector3(7.03f, 1.3f, -2.46f),
            Armed = () => Active(Location3Profile.LookCarrot), Fired = () => !Exists(Location3Profile.LookCarrot) });
        Watched.Add(new Watched1 { Name = "Trigger hall", Kind = "TEST-ZONE", Point = new Vector3(-1.77f, 1.5f, -0.38f),
            Armed = () => Active(Location3Profile.Q2) && Exists(Location3Profile.MitaStand), Fired = () => !Exists(Location3Profile.MitaStand) });
        Watched.Add(new Watched1 { Name = "MitaShowMeet", Kind = "TEST-ZONE", Point = new Vector3(6.16f, 1.5f, 0.68f),
            Armed = () => ArmedZone(Location3Profile.Q5 + "/MitaShowMeet/Trigger Enter Kitchen"), Fired = () => !ArmedZone(Location3Profile.Q5 + "/MitaShowMeet/Trigger Enter Kitchen") });
        Watched.Add(new Watched1 { Name = "TriggerDrop Plate", Kind = "TEST-ZONE", Point = new Vector3(8.81f, 1.5f, -1.9f),
            Armed = () => ArmedZone(Location3Profile.Q5 + "/TriggerDrop Plate"), Fired = () => !ArmedZone(Location3Profile.Q5 + "/TriggerDrop Plate") });
        Watched.Add(new Watched1 { Name = "TriggerNext Quest", Kind = "TEST-ZONE", Point = new Vector3(6.43f, 1.5f, 1.41f),
            Armed = () => ArmedZone(Location3Profile.Q5 + "/TriggerNext Quest"), Fired = () => Active(Location3Profile.Q6) });
        Watched.Add(new Watched1 { Name = "TriggerVentil", Kind = "TEST-ZONE", Point = new Vector3(-13.06f, 1.5f, 0.70f),
            Armed = () => ArmedZone(Location3Profile.Q4 + "/TriggerVentil"), Fired = () => Active(Location3Profile.Q4 + "/Animation Vent") });
    }

    private static float _watchAt;
    private static bool _juiceLogged;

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
                Log(w.Kind, $"{w.Name}: uruchomione; akcja: {_action}, {Now - _actionAt:F1} s temu; {march}; stopy {f.x:F2};{f.z:F2}, rotX {Look.Yaw:F0}, rotY {Look.Pitch:F0}, kąt kamery do środka {ang:F0}, odległość {Vector2.Distance(new Vector2(f.x, f.z), new Vector2(w.Point.x, w.Point.z)):F1} m");
            }
            if (!_juiceLogged)
            {
                const string tv = "Acts/Act Addon/Animations/Television/AnimationPlayer DrinkJuice";
                var src = Profile?.O.Comp<AudioSource>(tv);
                bool playing = false;
                try { playing = src != null && src.isPlaying; } catch { }
                if (playing || Active("Acts/Act Addon/Dialogues/Dialogue Player/Dialogue Television/DPlayer About Juice 1"))
                {
                    _juiceLogged = true;
                    Log("TEST-STEP-FAIL", "JUICE: uruchomione wypicie soku");
                }
            }
        }
        catch { }
    }
}
