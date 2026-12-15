#if FULL
using System.Text;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal sealed class PlanRunner
{
    public enum St { Running, Done, Failed }

    public sealed class Step
    {
        public string Name;
        public Func<St> Run;
        public Action Init = static () => { };
        public float Timeout = 60f;
        public bool Soft;
        public bool Critical;
    }

    private readonly string _tag;
    private readonly List<Step> _plan = new();
    private int _i = -1;
    private float _stepAt;
    private float _nextAt;

    public PlanRunner(string tag) { _tag = tag; }

    public bool Aborted { get; private set; }
    public string AbortReason { get; private set; }
    public int HardFails { get; private set; }
    public bool Ended => _i >= _plan.Count && _plan.Count > 0;
    public float PlanEndedFor => Ended ? Now - _stepAt : 0f;
    public string CurrentName => _i >= 0 && _i < _plan.Count ? _plan[_i].Name : "-";
    public int Index => _i;
    public int Count => _plan.Count;

    public List<Step> Steps => _plan;

    public string Action { get; private set; } = "start";
    public float ActionAt { get; private set; }

    public static float Now => Time.realtimeSinceStartup;
    public static void Log(string kind, string text) => ModLog.Line(kind, text);

    public void Add(Step s) => _plan.Add(s);

    public void AddCritical(Step s) { s.Critical = true; _plan.Add(s); }
    public void Clear() { _plan.Clear(); _i = -1; HardFails = 0; }
    public void Act(string what) { Action = what; ActionAt = Now; }
    public void Delay(float seconds) => _nextAt = Now + seconds;

    public void Press(KeyCode key, string action, params KeyCode[] held)
    {
        Keys.Inject(key, null, held);
        Act(action);
    }

    public void Abort(string why) { Aborted = true; AbortReason = why; }

    public void Tick()
    {
        if (Keys.SyntheticPending > 0) return;
        if (Now < _nextAt) return;
        if (_i < 0) Next();
        if (_i >= _plan.Count) return;
        var s = _plan[_i];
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
        if (r == St.Failed && s.Critical) { Abort("krok niezbędny dla dalszego przebiegu: " + s.Name); DumpState(); return; }
        Next();
    }

    private void Next()
    {
        _i++;
        _stepAt = Now;
        if (_i >= _plan.Count) { Log("TEST-STEP", $"{_tag}: koniec planu"); return; }
        Log("TEST-STEP", $"{_tag} {_i + 1}/{_plan.Count}: {_plan[_i].Name}");
        try { _plan[_i].Init?.Invoke(); } catch { }
    }

    public void DumpState(string extra = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{_tag}: krok {_i + 1}/{_plan.Count}: {CurrentName}");
        sb.AppendLine($"tryb {GameplayGate.Mode} ({GameplayGate.Reason}), pokój {Targets.PlayerRoom}, marsz {Locomotion.Active}/{Locomotion.LastResult}, wybór {ChoiceReader.Open}");
        var f = WorldRefs.Feet;
        if (f.HasValue) sb.AppendLine($"stopy {f.Value.x:F2};{f.Value.y:F2};{f.Value.z:F2}, rotX {Look.Yaw:F0}, rotY {Look.Pitch:F0}");
        if (extra != null) sb.AppendLine(extra);
        foreach (var t in Targets.All) sb.AppendLine($"  [{(int)t.Group}] {t.Name} | {t.Kind} | {t.Path}");
        ModLog.Block("TEST-STATE", sb.ToString());
    }

    public static bool Match(Target t, string want) =>
        t != null && (want.StartsWith("key:", StringComparison.Ordinal) ? t.Key == want.Substring(4) : TestText.Same(t.Name, want) || (t.Name != null && t.Name.StartsWith(want + " (", StringComparison.Ordinal)) || DoorTo(t, want));

    private static bool DoorTo(Target t, string want)
    {
        if (t?.Door == null || !want.StartsWith("Drzwi do ", StringComparison.Ordinal) || t.Name == null || (Lang.IsPolish && !t.Name.StartsWith("Drzwi", StringComparison.Ordinal))) return false;
        try
        {
            var p = SceneProfiles.Current;
            string to = t.Door.OtherRoom(t.Room ?? t.Door.RoomA);
            var info = p?.Room(to);
            return info != null && (want == "Drzwi do " + info.Genitive || (!Lang.IsPolish && TestText.Of(want.Substring("Drzwi do ".Length)).Contains(info.Genitive)));
        }
        catch { return false; }
    }

    public Step Do(string name, Action a) => new() { Name = name, Run = () => { a(); return St.Done; } };

    public Step Sleep(float s)
    {
        float until = 0f;
        return new Step { Name = $"czekanie {s:F1} s", Timeout = s + 10f, Init = () => until = Now + s, Run = () => Now >= until ? St.Done : St.Running };
    }

    public Step WaitFor(string name, Func<bool> cond, float timeout, bool soft = false) =>
        new() { Name = "czekanie: " + name, Timeout = timeout, Soft = soft, Run = () => cond() ? St.Done : St.Running };

    public Step WaitQuiet(float max)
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
                if (Speech.ProtectedBusy() || Speech.QueueLength > 0) { quietSince = -1f; return St.Running; }
                if (quietSince < 0f) quietSince = Now;
                return Now - quietSince > 0.4f ? St.Done : St.Running;
            },
        };
    }

    public Step WaitWalk(float max, bool soft = true)
    {
        float since = -1f;
        return new Step
        {
            Name = "postać wolna",
            Timeout = max,
            Soft = soft,
            Init = () => since = -1f,
            Run = () =>
            {
                if (GameplayGate.Mode != GameplayMode.Walk || Interact.Busy || ReactionWatcher.Watching || ChoiceReader.Open) { since = -1f; return St.Running; }
                if (since < 0f) since = Now;
                return Now - since > 0.5f ? St.Done : St.Running;
            },
        };
    }

    private Func<St> SelectRun(string want, Func<int> presses, Action press, Func<bool> mayWait)
    {
        return () =>
        {
            if (Match(WalkNav.Selected, want)) return St.Done;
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

    public bool Has(string want)
    {
        Targets.RefreshNow();
        return Targets.All.Any(t => Match(t, want));
    }

    public Step Select(string want, float wait = 10f, bool soft = false)
    {
        int presses = 0;
        float start = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "zaznacz: " + want,
            Timeout = wait + 15f,
            Soft = soft,
            Init = () => { presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < wait); },
            Run = () => select(),
        };
    }

    public Step Go(string want, bool soft = false, float wait = 10f)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f, since = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "idź do: " + want,
            Timeout = 100f,
            Soft = soft,
            Init = () => { stage = 0; presses = 0; start = since = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < wait); },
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

    public Step Pass(string want, bool soft = false, float wait = 10f)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f, since = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "przejdź: " + want,
            Timeout = 100f,
            Soft = soft,
            Init = () => { stage = 0; presses = 0; start = since = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < wait); },
            Run = () =>
            {
                if (stage == 0)
                {
                    if (Locomotion.Active && Now - since < 20f) { start = Now; return St.Running; }
                    var r = select();
                    if (r == St.Failed) { Log(soft ? "TEST-STEP" : "TEST-STEP-FAIL", $"nie ma przejścia: {want}"); DumpState(); return St.Failed; }
                    if (r == St.Running) return St.Running;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    Press(Keys.Use, "przejście: " + WalkNav.Selected?.Name, KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                string res = Locomotion.LastResult ?? "-";
                Log("TEST-STEP", $"przejście przez {want}: {res}");
                if (res == "arrived" || res.StartsWith("stopped:tryb", StringComparison.Ordinal)) return St.Done;
                return St.Failed;
            },
        };
    }

    public Step Use(string want, float wait = 20f)
    {
        int stage = 0, presses = 0, clicks = 0;
        float start = 0f, at = 0f, since = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "użyj: " + want,
            Timeout = wait + 40f,
            Init = () => { stage = 0; presses = 0; start = since = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < wait); },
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
                if (Interact.Busy || Locomotion.Active || Now - at < 1.5f) return St.Running;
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

    public Step KeyHintE(string what, float timeout = 60f)
    {
        int stage = 0;
        float at = 0f, seen = -1f;
        return new Step
        {
            Name = "prośba gry o E: " + what,
            Timeout = timeout,
            Init = () => { stage = 0; seen = -1f; },
            Run = () =>
            {
                var h = KeyHintWatcher.VisibleComponent("E");
                if (stage == 0)
                {
                    if (h == null) { seen = -1f; return St.Running; }
                    if (seen < 0f) seen = Now;
                    string said = KeyHintWatcher.LastHint;
                    if (said != null && said.IndexOf(what, StringComparison.OrdinalIgnoreCase) < 0) said = null;
                    double? end = said == null ? null : Speech.RawEndOf(said);
                    if (end == null && Speech.VoiceHoldActive) { seen = Now; return St.Running; }
                    if (end == null)
                    {
                        if (Now - seen < 6f) return St.Running;
                        Log("KEYHINT-SILENT", $"prośba gry o E widoczna od 6 s bez zdania moda (ostatnie zdanie o prośbie: {said ?? "brak"})");
                        end = Speech.Clock - 1.0;
                    }
                    if (Speech.Clock < end.Value + 0.45) return St.Running;
                    if (Speech.VoiceBusy) return St.Running;
                    try { h.KeyDown(); Log("TEST-SIM", $"E gry (Interface_KeyHint_Key.KeyDown) 0,45 s po zdaniu moda: {said}"); Act("TEST-SIM E: " + what); }
                    catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown", ex); return St.Failed; }
                    stage = 1; at = Now;
                    return St.Running;
                }
                return Now - at < 1.0f ? St.Running : St.Done;
            },
        };
    }

    public Step HoldE(string what, float timeout = 60f)
    {
        int stage = 0;
        float seen = -1f, holdAt = 0f, readyAt = 0f;
        bool fallback = false, wasActive = false;
        return new Step
        {
            Name = "przytrzymanie E: " + what,
            Timeout = timeout,
            Init = () => { stage = 0; seen = -1f; fallback = false; },
            Run = () =>
            {
                var hold = CurrentHold();
                if (stage == 2)
                {
                    if (Now - readyAt < 0.6f) return St.Running;
                    if (!wasActive) TestInput.Active = false;
                    return St.Done;
                }
                if (stage == 0)
                {
                    var h = KeyHintWatcher.VisibleComponent("E");
                    if (h == null || hold == null) { seen = -1f; return St.Running; }
                    if (seen < 0f) seen = Now;
                    string said = KeyHintWatcher.LastHint;
                    if (said != null && said.IndexOf(what, StringComparison.OrdinalIgnoreCase) < 0) said = null;
                    double? end = said == null ? null : Speech.RawEndOf(said);
                    if (end == null)
                    {
                        if (Now - seen < 6f) return St.Running;
                        Log("KEYHINT-SILENT", $"prośba o przytrzymanie widoczna od 6 s bez zdania moda");
                        end = Speech.Clock - 1.0;
                    }
                    if (Speech.Clock < end.Value + 0.45) return St.Running;
                    string key = "E";
                    try { if (!string.IsNullOrEmpty(hold.key)) key = hold.key; } catch { }
                    wasActive = TestInput.Active;
                    TestInput.Active = true;
                    TestInput.KeyHold(key, true, 0, 0.45);
                    _holdKey = key;
                    Log("TEST-SIM", $"E gry przytrzymane (klawisz „{key}” po nazwie, jak gracz) 0,45 s po zdaniu moda: {said}");
                    Act("TEST-SIM E trzymane: " + what);
                    stage = 1; holdAt = Now;
                    return St.Running;
                }
                bool ready = false;
                try { ready = hold == null || hold.ready; } catch { ready = true; }
                if (ready)
                {
                    TestInput.KeyHold(_holdKey ?? "E", false, 0, 0);
                    Log("TEST-STEP", $"przytrzymanie: gotowe po {Now - holdAt:F1} s{(fallback ? " (droga zapasowa)" : string.Empty)}; klawisz puszczony");
                    stage = 2; readyAt = Now;
                    return St.Running;
                }
                float progress = 0f;
                try { progress = hold.animationTimeHoldNow; } catch { }
                if (!fallback && Now - holdAt > 4f && progress <= 0.001f)
                {
                    fallback = true;
                    Log("TEST-SIM", "gra nie liczy przytrzymania klawiszem po nazwie przez 4 s; droga zapasowa: AnimationDown co klatkę");
                }
                if (fallback)
                {
                    try { Keys.InjectGame(KeyCode.E); hold.AnimationDown(); } catch (Exception ex) { ModLog.Call("AnimationDown (test)", ex); return St.Failed; }
                }
                if (Now - holdAt < 20f) return St.Running;
                TestInput.KeyHold(_holdKey ?? "E", false, 0, 0);
                if (!wasActive) TestInput.Active = false;
                return St.Failed;
            },
        };
    }

    private string _holdKey;

    public Step TapE(string what, float timeout = 60f)
    {
        int stage = 0, taps = 0;
        float seen = -1f, at = 0f, startAt = 0f;
        bool down = false, wasActive = false;
        return new Step
        {
            Name = "stukanie E: " + what,
            Timeout = timeout,
            Init = () => { stage = 0; taps = 0; seen = -1f; down = false; },
            Run = () =>
            {
                var hold = CurrentHold();
                if (stage == 0)
                {
                    var h = KeyHintWatcher.VisibleComponent("E");
                    if (h == null || hold == null) { seen = -1f; return St.Running; }
                    if (seen < 0f) seen = Now;
                    string said = KeyHintWatcher.LastHint;
                    if (said != null && said.IndexOf(what, StringComparison.OrdinalIgnoreCase) < 0) said = null;
                    double? end = said == null ? null : Speech.RawEndOf(said);
                    if (end == null)
                    {
                        if (Now - seen < 6f) return St.Running;
                        Log("KEYHINT-SILENT", "prośba o stukanie widoczna od 6 s bez zdania moda");
                        end = Speech.Clock - 1.0;
                    }
                    if (Speech.Clock < end.Value + 0.45) return St.Running;
                    wasActive = TestInput.Active;
                    TestInput.Active = true;
                    Log("TEST-SIM", $"E gry stukane (klawisz po nazwie, co 0,4 s) 0,45 s po zdaniu moda: {said}");
                    Act("TEST-SIM E stukane: " + what);
                    stage = 1; at = Now - 1f; startAt = Now;
                    return St.Running;
                }
                bool ready = false;
                try { ready = hold == null || hold.ready; } catch { ready = true; }
                if (down) { TestInput.KeyHold("E", false, 0, 0); down = false; at = Now; }
                if (ready)
                {
                    if (!wasActive) TestInput.Active = false;
                    Log("TEST-TAP", $"stukanie: gotowe po {taps} naciśnięciach i {Now - startAt:F1} s");
                    return St.Done;
                }
                if (Now - at >= 0.4f)
                {
                    TestInput.KeyHold("E", true, 0, 0);
                    down = true;
                    taps++;
                }
                if (Now - startAt < 30f) return St.Running;
                if (!wasActive) TestInput.Active = false;
                Log("TEST-TAP", $"stukanie: brak gotowości po {taps} naciśnięciach");
                return St.Failed;
            },
        };
    }

    public static Il2Cpp.ObjectAnimationPlayerHold CurrentHold()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null || !pm.animationRun) return null;
            var now = pm.scrAnimationNow;
            if (now != null)
            {
                var own = now.gameObject.GetComponent<Il2Cpp.ObjectAnimationPlayerHold>();
                if (own != null) return own;
            }
            foreach (var h in UnityEngine.Object.FindObjectsOfType<Il2Cpp.ObjectAnimationPlayerHold>())
                if (h != null && !h.ready && h.gameObject.activeInHierarchy && SceneKind.InLocation(h.gameObject)) return h;
            return null;
        }
        catch { return null; }
    }

    public Step WaitChoiceOpen(string label, float timeout)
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
                Log("TEST-CHOICE", $"{label}: okno {ChoiceReader.Count} odpowiedzi: {string.Join(" | ", ChoiceReader.Texts)}; strzałka {string.Join(",", ChoiceReader.Arrows)}; wyjście {string.Join(",", ChoiceReader.Exits)}");
                return St.Done;
            },
        };
    }

    public Step Choose(string label, Func<int> pick)
    {
        int stage = 0, presses = 0, enters = 0, pos = -1;
        float at = 0f;
        return new Step
        {
            Name = "wybór: " + label,
            Timeout = 40f,
            Init = () => { stage = 0; presses = 0; pos = -1; at = Now; },
            Run = () =>
            {
                if (!ChoiceReader.Open) return stage >= 2 ? St.Done : St.Running;
                if (stage == 0)
                {
                    if ((Speech.ProtectedBusy() || Speech.QueueLength > 0) && Now - at < 12f) return St.Running;
                    pos = pick();
                    if (pos < 0) { Log("TEST-STEP-FAIL", $"wybór {label}: brak takiej odpowiedzi"); return St.Failed; }
                    stage = 1;
                }
                int cur = ChoiceReader.SelectedPosition;
                if (stage == 1)
                {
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
                }
                if (ChoiceReader.EnterChoices > enters) return St.Done;
                return Now - at < 2f ? St.Running : St.Failed;
            },
        };
    }

    public Step TargetsReport(string where)
    {
        return Do("cele: " + where, () =>
        {
            Targets.RefreshNow();
            var feet = WorldRefs.FeetOrZero;
            var sb = new StringBuilder();
            sb.AppendLine($"{where}: pokój moda {Targets.PlayerRoom}; stopy {feet.x:F2};{feet.y:F2};{feet.z:F2}");
            foreach (var t in Targets.All) sb.AppendLine($"  {WalkNav.ReadText(t)} | {t.FlatDistance(feet):F2} m | {t.Kind} {t.Path}");
            ModLog.Block("TEST-TARGETS", sb.ToString());
            var furn = Targets.InGroup(TargetGroup.Furniture).ToList();
            Log("TEST-FURN", $"{where}: {furn.Count} | " + string.Join("; ", furn.OrderBy(t => t.FlatDistance(feet)).Select(t => $"{t.Name} {t.FlatDistance(feet):F1} m")));
        });
    }

    public Step KeysTest(string name, List<(string Name, KeyCode Key, KeyCode[] Held, float Wait)> keys)
    {
        int idx = -1, spoken = 0, stops = 0;
        float at = 0f;
        return new Step
        {
            Name = name,
            Timeout = 20f + keys.Count * 3f,
            Init = () => { idx = -1; at = 0f; },
            Run = () =>
            {
                if (idx >= 0)
                {
                    var (n, _, _, wait) = keys[idx];
                    bool said = Speech.SpokenCount > spoken || Speech.QueueLength > 0 || Speech.StopCount > stops;
                    if (!said && Now - at < Math.Max(1.5f, wait)) return St.Running;
                    if (!said) Log("SILENT-KEY", n);
                    else if (Now - at < wait) return St.Running;
                }
                idx++;
                if (idx >= keys.Count) return St.Done;
                var k = keys[idx];
                spoken = Speech.SpokenCount;
                stops = Speech.StopCount;
                at = Now;
                Press(k.Key, k.Name, k.Held);
                return St.Running;
            },
        };
    }

    public Step ArcadeStep(string targetName, Func<string> enterText)
    {
        int stage = 0;
        float at = 0f, inAt = 0f, usedAt = 0f;
        bool used = false;
        Step use = null;
        return new Step
        {
            Name = "automat: wejście i wyjście (wariant)",
            Timeout = 120f,
            Soft = true,
            Init = () => { stage = 0; used = false; use = Use(targetName, wait: 15f); use.Init(); },
            Run = () =>
            {
                switch (stage)
                {
                    case 0:
                    {
                        if (ArcadeMinimum.Running) { stage = 1; at = Now; inAt = at; return St.Running; }
                        if (used) return Now - usedAt < 20f ? St.Running : St.Failed;
                        var r = use.Run();
                        if (r == St.Failed) { Log("ARCADE-RESULT", "BEZ wejścia: Enter nie użył automatu"); return r; }
                        if (r == St.Done) { used = true; usedAt = Now; }
                        return St.Running;
                    }
                    case 1:
                    {
                        string enter = null; try { enter = enterText?.Invoke(); } catch { }
                        var end = enter == null ? null : Speech.RawEndOf(enter);
                        MinigamesController mc = null;
                        try { foreach (var c in UnityEngine.Object.FindObjectsOfType<MinigamesController>()) if (c != null && c.gameObject.activeInHierarchy) { mc = c; break; } } catch { }
                        if (mc == null) return Now - at < 30f ? St.Running : St.Failed;
                        if ((end == null || Speech.Clock < end.Value + 0.45) && Now - at < 10f) return St.Running;
                        if (end == null) Log("ARCADE-SILENT", "automat: zdania moda o wejściu brak po 10 s");
                        if (Now - at < 3f) return St.Running;
                        Press(Keys.Info1, "F1 w automacie");
                        TestInput.Active = true;
                        TestInput.Tap("Cancel", 0, 0.45);
                        Log("TEST-SIM", "Escape gry w automacie (przycisk Cancel przez TestInput) po zdaniu moda o wejściu");
                        _arcEsc = true;
                        stage = 2; at = Now;
                        return St.Running;
                    }
                    case 2:
                    {
                        var said = Speech.LastEmitted("walk-nav");
                        bool menuSaid = said.HasValue && said.Value.Text.StartsWith(Strings.T("arc.menu").Split('{')[0].Trim(), StringComparison.Ordinal);
                        if (!menuSaid && Now - at < 4f) return St.Running;
                        if (!menuSaid && _arcEsc)
                        {
                            _arcEsc = false;
                            Log("ARCADE-RESULT", "Escape gry NIE otworzył menu minigry w 4 s; droga zapasowa metodą gry (FastMenu)");
                            try { foreach (var c in UnityEngine.Object.FindObjectsOfType<MinigamesController>()) if (c != null && c.gameObject.activeInHierarchy) { c.FastMenu(); break; } } catch (Exception ex) { ModLog.Call("MinigamesController.FastMenu (test)", ex); }
                            at = Now;
                            return St.Running;
                        }
                        if (!menuSaid && Now - at < 6f) return St.Running;
                        if (menuSaid && Speech.Clock < said.Value.End + 0.45) return St.Running;
                        Log("TEST-STEP", $"automat: menu {(menuSaid ? "powiedziane: " + said.Value.Text : "BEZ zdania moda")}{(_arcEsc ? " (otwarte Escape gry)" : string.Empty)}");
                        if (_arcEsc) Log("ARCADE-RESULT", "Escape gry otworzył menu minigry");
                        _arcDowns = 0;
                        stage = 3; at = Now;
                        return St.Running;
                    }
                    case 3:
                    {
                        var said = Speech.LastEmitted("walk-nav");
                        string txt = said.HasValue ? said.Value.Text : string.Empty;
                        string up = txt.ToUpperInvariant();
                        string menuHead = Strings.T("arc.menu").Split('{')[0].Trim();
                        bool exitWord = up.Contains("WYJŚ") || up.Contains("WYJD") || up.Contains("WYJS");
                        bool onExit = txt.StartsWith(menuHead, StringComparison.Ordinal)
                            ? up.Contains("ZAZNACZONE: WYJ")
                            : exitWord && up.IndexOf("WYJ", StringComparison.Ordinal) < 3;
                        if (said.HasValue && Speech.Clock < said.Value.End + 0.45) return St.Running;
                        if (onExit)
                        {
                            TestInput.Tap("Interactive", 0, 0.45);
                            Log("TEST-SIM", $"E gry w menu minigry (przycisk Interactive przez TestInput) na pozycji: {txt}");
                            stage = 4; at = Now;
                            return St.Running;
                        }
                        if (Now - at < 0.9f) return St.Running;
                        if (++_arcDowns > 6)
                        {
                            Log("ARCADE-RESULT", "strzałki nie doprowadziły do pozycji wyjścia; droga zapasowa: zdarzenie pozycji");
                            ExitByEvent();
                            stage = 5; at = Now;
                            return St.Running;
                        }
                        TestInput.Tap("Down", 0, 0.45);
                        Log("TEST-SIM", $"strzałka w dół w menu minigry (przycisk Down przez TestInput), {_arcDowns}");
                        at = Now;
                        return St.Running;
                    }
                    case 4:
                    {
                        if (!ArcadeMinimum.Running && GameplayGate.Mode == GameplayMode.Walk) { stage = 5; return St.Running; }
                        if (Now - at < 6f) return St.Running;
                        Log("ARCADE-RESULT", "E gry na pozycji wyjścia nie zakończył gry w 6 s; droga zapasowa: zdarzenie pozycji");
                        ExitByEvent();
                        stage = 5; at = Now;
                        return St.Running;
                    }
                    default:
                        if (!ArcadeMinimum.Running && GameplayGate.Mode == GameplayMode.Walk)
                        {
                            TestInput.Active = false;
                            Log("ARCADE-RESULT", $"ok: wejście i wyjście{(_arcEsc ? " klawiszami gry (Escape, strzałki, E)" : " (droga zapasowa)")}; wyjście {Now - at:F1} s po wyborze, całość {Now - inAt:F0} s");
                            return St.Done;
                        }
                        if (Now - at > 30f) { Log("ARCADE-RESULT", "BEZ wyjścia w 30 s"); return St.Failed; }
                        return St.Running;
                }
            },
        };
    }

    private bool _arcEsc;
    private int _arcDowns;

    private void ExitByEvent()
    {
        _arcEsc = false;
        try
        {
            MinigamesFastMenu fm = null;
            foreach (var f in UnityEngine.Object.FindObjectsOfType<MinigamesFastMenu>()) if (f != null && f.gameObject.activeInHierarchy) { fm = f; break; }
            bool clicked = false;
            if (fm != null && fm.cases != null)
                for (int i = fm.cases.Length - 1; i >= 0 && !clicked; i--)
                {
                    var c = fm.cases[i];
                    if (c == null || c.isLock) continue;
                    string txt = c.caseRect?.GetComponentInChildren<UnityEngine.UI.Text>(true)?.text ?? string.Empty;
                    string up = txt.ToUpperInvariant();
                    if (!up.Contains("WYJD") && !up.Contains("WYJŚ") && !up.Contains("WYJS")) continue;
                    c.eventClick?.Invoke();
                    clicked = true;
                    Log("TEST-SIM", $"pozycja menu gry „{txt}” (zdarzenie pozycji, droga zapasowa)");
                }
            if (!clicked) { foreach (var c in UnityEngine.Object.FindObjectsOfType<MinigamesController>()) if (c != null) { c.ExitGame(); Log("TEST-SIM", "wyjście z gry metodą ExitGame (droga zapasowa)"); break; } }
        }
        catch (Exception ex) { ModLog.Call("menu gry (test)", ex); }
    }

}
#endif
