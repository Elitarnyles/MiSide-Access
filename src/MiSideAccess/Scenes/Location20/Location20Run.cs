#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.Sound;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location20;

internal sealed class Location20Run : IMinigame
{
    private readonly Location20Profile _p;
    private readonly RunPlanner _plan = new();
    private readonly RunPlanner.State _st = new();

    public Location20Run(Location20Profile p) { _p = p; }

    public string Id => "bieg";
    private static string S(string key) => Location20Strings.Get(key);
    private static string F(string key, params object[] a) => Location20Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private static bool Setting
    {
        get { try { return Config.Settings.RunAutoGuide.Value; } catch { return true; } }
    }

    private bool _auto = true, _toggled;
    private static bool _autoSaidEver, _manualSaidEver;

    internal bool AutoOn => _auto;

    internal bool SkipAutoNoteOnce;

    internal static int TestSeries { get; set; }

    internal int SeriesDone { get; private set; }

    internal bool TestWrongTurn { get; set; }

    internal int Damages { get; private set; }
    internal int AutoKeys { get; private set; }
    internal int Runs { get; private set; }
    internal float StartedAt { get; private set; } = -1f;

    public void Reset()
    {
        _plan.Reset();
        _auto = Setting;
        _toggled = false;
        Damages = AutoKeys = Runs = SeriesDone = 0;
        StartedAt = -1f;
        TestWrongTurn = false;
        _pending.Clear();
        _sounded.Clear();
        _announced.Clear();
        _bufQ = _bufE = -1f;
        _lastSideLog = -10f;
        _minClear = float.MaxValue;
        _turnLogged = false;
        HandInputBridge.AxisName = null;
    }

    public bool Active
    {
        get
        {
            var rc = _p.RC;
            try { return rc != null && rc.run && SceneKind.IsFifteenthLocation; } catch { return false; }
        }
    }

    public string HoldSentence => S(AutoOn ? "run.hold_auto" : "run.hold_manual");
    public string Controls => S("run.controls");

    public void OnStart() { }

    public void OnStop()
    {
        if (HandInputBridge.AxisName == "Horizontal") HandInputBridge.AxisName = null;
        HandInputBridge.ReleaseInput();
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => OwnsHint(h);

    internal bool OwnsHint(Interface_KeyHint_Key h)
    {
        var rc = _p.RC;
        if (rc == null || h == null) return false;
        try
        {
            IntPtr p = h.Pointer;
            return Same(rc.keyLeft, p) || Same(rc.keyRight, p) || Same(rc.keyOpen, p) || Same(rc.keyJump, p);
        }
        catch { return false; }
    }

    private static bool Same(Interface_KeyHint_Key k, IntPtr p)
    {
        try { return k != null && k.Pointer == p; } catch { return false; }
    }

    public void Tick()
    {
        if (!AutoOn) ManualTick();
        if (_runStartSay != null && Now >= _runStartSayAt)
        {
            Speech.Say(_runStartSay, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1, urgent: !AutoOn);
            History.Add(_runStartSay);
            _runStartSay = null;
        }
    }

    public string Answer(int n, bool second) => Location20Profile.WithWeights(AnswerCore(second), n, second);

    private string AnswerCore(bool second)
    {
        if (second) return Controls;
        var rc = _p.RC;
        if (rc == null) return S("run.next_none");
        int hp = 3;
        try { hp = rc.health; } catch { }
        string state = F("run.f1", hp, hp + 1, S(AutoOn ? "run.f1_auto" : "run.f1_manual"));
        return state + " " + NextEvent(rc);
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemRead && shift)
        {
            _auto = !_auto;
            _toggled = true;
            if (TestWrongTurn) TestWrongTurn = false;
            ModLog.Line("RUN-AUTO", _auto ? "Shift z Home: automat wznowiony" : "Shift z Home: automat zatrzymany do końca sceny");
            if (!_auto && HandInputBridge.AxisName == "Horizontal") HandInputBridge.AxisName = null;
            return S(_auto ? "run.resume" : "run.stop");
        }
        return HoldSentence;
    }

    private string _runStartSay;
    private float _runStartSayAt;

    internal void OnRunStart(bool full)
    {
        Runs++;
        StartedAt = Now;
        _damagesAtStart = Damages;
        _cueWas.Clear();
        _plan.Reset();
        _pending.Clear();
        _sounded.Clear();
        _announced.Clear();
        _minClear = float.MaxValue;
        _turnLogged = false;
        var rc = _p.RC;
        bool cs = false;
        int hp = 3;
        try { cs = rc.changeSide; hp = rc.health; } catch { }
        ModLog.Line("RUN-START", $"bieg {Runs} (próba startu {_p.Attempt}): zdrowie {hp}, poprzedni wybór skrętu {(cs ? "prawo" : "lewo")}, automat {(AutoOn ? "prowadzi" : "zatrzymany")}{(TestSeries > 0 ? $", seria testowa {SeriesDone}/{TestSeries}" : string.Empty)}{(TestWrongTurn ? ", celowa porażka testu (zły skręt)" : string.Empty)}");
        string say;
        if (AutoOn && SkipAutoNoteOnce) { say = null; _autoSaidEver = true; ModLog.Line("RUN-START", "zdanie o automacie już w zdaniu o biegu (okno kluczowej chwili)"); }
        else if (AutoOn) { say = S("run.auto_short"); _autoSaidEver = true; }
        else { say = !_manualSaidEver ? S("run.manual_first") : null; _manualSaidEver = true; }
        SkipAutoNoteOnce = false;
        if (say != null) { _runStartSay = say; _runStartSayAt = Now + 0.2f; }
        if (Runs == 1) DumpParts(rc);
    }

    private static void DumpParts(Location20_RunCorridor rc)
    {
        try
        {
            var parts = rc.objectsRun;
            int n = parts?.Count ?? 0;
            int sides = 0;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n; i++)
            {
                var part = parts[i];
                var go = part?.objectPart;
                if (go == null) continue;
                var t = go.transform;
                var names = new List<string>();
                for (int k = 0; k < t.childCount; k++) { var c = t.GetChild(k); names.Add(c.name); if (c.name.StartsWith("Obstacle Side", StringComparison.Ordinal)) sides++; }
                var p = t.position;
                sb.Append(FormattableString.Invariant($"[{i}] typ {part.typeCorridor} w {p.x:F1};{p.z:F1}: {string.Join(", ", names.Take(8))}; "));
            }
            ModLog.Line("RUN-PART", $"odcinków {n}, przeszkód bocznych {sides}: {sb}");
        }
        catch (Exception ex) { ModLog.Line("RUN-PART", $"odczyt odcinków: {ex.GetType().Name}"); }
    }

    internal void OnRestart()
    {
        _plan.Reset();
        HandInputBridge.AxisName = null;
        if (TestWrongTurn) { TestWrongTurn = false; ModLog.Line("RUN-AUTO", "po celowej porażce testu automat znowu prowadzi"); }
    }

    internal void OnKill(string kind)
    {
        HandInputBridge.AxisName = null;
    }

    internal void OnDamage(Location20_RunCorridor rc)
    {
        Damages++;
        int hp = -1;
        try { hp = rc.health; } catch { }
        ModLog.Line("RUN-DAMAGE", $"obrażenie {Damages}: zdrowie po {hp}; automat {(AutoOn ? "prowadził" : "zatrzymany")}");
        if (hp == 2) Speech.Say(S("run.damage"), interrupt: true, context: "rt", allowRepeat: true, maxReturns: 0);
        else if (hp == 1) Speech.Say(S("run.damage_last"), interrupt: true, context: "rt", allowRepeat: true, maxReturns: 0);
    }

    private bool _turnLogged;

    internal void OnTurnKey(Location20_RunCorridor rc, bool right)
    {
        bool need = false;
        try { need = rc.needChangeSide; } catch { }
        bool mine = _pressing;
        if (!mine) ModLog.Line("RUN-USERKEY", $"skręt w {(right ? "prawo" : "lewo")} przyjęty z klawisza gracza{(right == need ? string.Empty : " (ZŁA strona)")}");
        ModLog.Line("RUN-TURN", $"wybór gry: skręt w {(right ? "prawo" : "lewo")}, strona poprawna {(need ? "prawo" : "lewo")}{(right == need ? string.Empty : ": ZŁA strona")}; lampa: {LampSide(rc)}; {(mine ? "automat" : "gracz")}");
    }

    internal void OnObstacleKey(Location20_RunCorridor rc)
    {
        if (!_pressing) ModLog.Line("RUN-USERKEY", "prośba drzwi albo skoku przyjęta z klawisza gracza");
    }

    private static readonly Vector3[] Head = { new(0, 0, 1), new(1, 0, 0), new(-1, 0, 0), new(0, 0, -1) };
    private float _lastSideLog = -10f, _minClear = float.MaxValue;
    private readonly HashSet<IntPtr> _sounded = new();

    internal void Prefix(Location20_RunCorridor rc)
    {
        if (!Config.Settings.Enabled.Value) return;
        bool run = false;
        try { run = rc.run; } catch { }
        if (!run || !AutoOn)
        {
            if (HandInputBridge.AxisName == "Horizontal") HandInputBridge.AxisName = null;
            return;
        }
        HandInputBridge.EnsureInput();
        HandInputBridge.AxisName = "Horizontal";
        FillState(rc);
        float axis = _plan.Axis(_st, out int zone, out bool pair);
        HandInputBridge.AxisValue = axis;
        if (zone >= 0 && Now - _lastSideLog > 0.5f)
        {
            _lastSideLog = Now;
            var z = _st.Zones[zone];
            ModLog.Line("RUN-SIDE", FormattableString.Invariant($"przeszkoda po {(z.Left ? "lewej" : "prawej")} za {z.Lo:F1}–{z.Hi:F1} m; cel boczny {_plan.Target:F2}{(pair ? " (para naprzemienna)" : string.Empty)}, strona teraz {_st.Side:F2}, promień {_st.Radius:F2}"));
        }
    }

    private Vector3 Heading(Location20_RunCorridor rc)
    {
        int r = 0;
        try { r = rc.rotate; } catch { }
        return r >= 0 && r < 4 ? Head[r] : Head[0];
    }

    private void FillState(Location20_RunCorridor rc)
    {
        _st.Dt = Time.deltaTime;
        _st.Side = rc.sidePlayer;
        _st.SpeedRun = rc.speedRun;
        _st.Run = rc.run;
        _st.Moving = rc.timeAnimationRun >= 0.999f && rc.timeRotatePlayer <= 0f;
        _st.Radius = PlayerRadius();
        _st.Zones.Clear();
        var h = Heading(rc);
        var right = new Vector3(h.z, 0f, -h.x);
        Vector3 pm;
        try { pm = rc.positionMove.position; } catch { return; }
        foreach (var (trig, used) in SideTriggers(rc))
        {
            if (used) continue;
            Bounds b;
            try { b = trig.bounds; } catch { continue; }
            var c = b.center - pm;
            float lat = Vector3.Dot(c, right);
            if (Mathf.Abs(lat) > 2.0f) continue;
            float a1 = Vector3.Dot(b.min - pm, h), a2 = Vector3.Dot(b.max - pm, h);
            float lo = Mathf.Min(a1, a2), hi = Mathf.Max(a1, a2);
            if (hi < -3f || lo > 30f) continue;
            _st.Zones.Add(new RunPlanner.Zone { Lo = lo, Hi = hi, Left = lat < 0f });
        }
    }

    private static float PlayerRadius()
    {
        try
        {
            var c = WorldRefs.Capsule;
            if (c != null)
            {
                var s = c.transform.lossyScale;
                return c.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
            }
        }
        catch { }
        return 0.25f;
    }

    private static IEnumerable<(Collider Trig, bool Used)> SideTriggers(Location20_RunCorridor rc)
    {
        var list = new List<(Collider, bool)>();
        try
        {
            var parts = rc.objectsRun;
            if (parts == null) return list;
            int n = parts.Count;
            for (int i = Math.Max(0, n - 18); i < n; i++)
            {
                var part = parts[i];
                var go = part?.objectPart;
                if (go == null) continue;
                var t = go.transform;
                for (int k = 0; k < t.childCount; k++)
                {
                    var c = t.GetChild(k);
                    if (c == null || !c.name.StartsWith("Obstacle Side", StringComparison.Ordinal)) continue;
                    Collider trig = null;
                    foreach (var col in c.GetComponentsInChildren<Collider>(true))
                        if (col != null && col.isTrigger) { trig = col; break; }
                    if (trig == null) continue;
                    bool used = false;
                    try { var te = trig.GetComponent<Trigger_Event>(); used = te != null && te.enterTime; } catch { }
                    list.Add((trig, used));
                }
            }
        }
        catch { }
        return list;
    }

    private bool _pressing;
    private readonly HashSet<IntPtr> _pending = new();

    internal static bool Visible(Interface_KeyHint_Key h)
    {
        try { return h != null && WorldRefs.Alive(h) && h.gameObject.activeInHierarchy && !h.hide; } catch { return false; }
    }

    private static float Blocked()
    {
        try { var pm = WorldRefs.PlayerMove; return pm != null ? pm.timeAnimationAfter : 0f; } catch { return 0f; }
    }

    internal void Postfix(Location20_RunCorridor rc)
    {
        if (!Config.Settings.Enabled.Value) return;
        bool run = false;
        try { run = rc.run; } catch { }
        if (!run) return;
        Interface_KeyHint_Key left = null, right = null, open = null, jump = null;
        try { left = rc.keyLeft; right = rc.keyRight; open = rc.keyOpen; jump = rc.keyJump; } catch { }
        bool turn = Visible(left) || Visible(right);
        Cue(turn, "turn", rc);
        Cue(Visible(open), "door", rc);
        Cue(Visible(jump), "jump", rc);
        PassingTicks(rc);
        if (TestWrongTurn && turn)
        {
            bool need = false;
            try { need = rc.needChangeSide; } catch { }
            var wrong = need ? left : right;
            if (Press(wrong, "celowa porażka testu: zły skręt")) TestWrongTurnDone = true;
            turn = false;
        }
        if (AutoOn || TestWrongTurn)
        {
            if (turn)
            {
                bool need = false;
                try { need = rc.needChangeSide; } catch { }
                Press(RunPlanner.TurnRight(need) ? right : left, need ? "skręt w prawo" : "skręt w lewo");
            }
            if (Visible(open)) Press(open, "drzwi");
            if (Visible(jump)) Press(jump, "skok");
            return;
        }
        float now = Now;
        if (_bufQ > 0f && now - _bufQ < 4f)
        {
            if (Visible(open) && Press(open, "drzwi z bufora Q")) _bufQ = -1f;
            else if (Visible(left) && Press(left, "skręt w lewo z bufora Q")) _bufQ = -1f;
        }
        if (_bufE > 0f && now - _bufE < 4f)
        {
            if (Visible(jump) && Press(jump, "skok z bufora E")) _bufE = -1f;
            else if (Visible(right) && Press(right, "skręt w prawo z bufora E")) _bufE = -1f;
        }
    }

    internal bool TestWrongTurnDone { get; set; }

    private bool Press(Interface_KeyHint_Key h, string what)
    {
        if (!Visible(h)) return false;
        float block = Blocked();
        if (block > 0f)
        {
            IntPtr p = IntPtr.Zero;
            try { p = h.Pointer; } catch { }
            if (_pending.Add(p)) ModLog.Line("RUN-KEY", FormattableString.Invariant($"{what}: gra jeszcze nie przyjmuje (blokada {block:F2} s po klipie); ponawiam w następnej klatce"));
            return false;
        }
        _pressing = true;
        try { h.KeyDown(); }
        catch (Exception ex) { ModLog.Line("RUN-KEY", $"{what}: KeyDown nie wyszło: {ex.GetType().Name}"); return false; }
        finally { _pressing = false; }
        bool ok = !Visible(h);
        if (ok) AutoKeys++;
        ModLog.Line("RUN-KEY", $"{what}: {(ok ? "przyjęte" : "NIE przyjęte")} (KeyDown prośby gry)");
        return ok;
    }

    private void Cue(bool visible, string kind, Location20_RunCorridor rc)
    {
        _cueWas.TryGetValue(kind, out bool was);
        _cueWas[kind] = visible;
        if (!visible || was) return;
        try
        {
            switch (kind)
            {
                case "turn":
                    bool right = false;
                    try { right = rc.needChangeSide; } catch { }
                    float pan = right ? 0.7f : -0.7f;
                    ModAudio.Event("run.skret", right ? "run.turn_r" : "run.turn_l", r => Synth.TwoTones(r, right ? 523 : 784, right ? 784 : 523, 0.07, Wave.Sine), 650, pan, 0.55f, right ? "skręt w prawo" : "skręt w lewo");
                    break;
                case "door":
                    ModAudio.Event("run.drzwi", "run.door", r => Synth.Thump(r, 150, 0.12), 150, 0f, 0.7f, "drzwi");
                    break;
                case "jump":
                    ModAudio.Event("run.skok", "run.jump", r => Synth.TwoTones(r, 440, 880, 0.06, Wave.Triangle), 660, 0f, 0.55f, "skok");
                    break;
            }
        }
        catch { }
    }

    private readonly Dictionary<string, bool> _cueWas = new(StringComparer.Ordinal);

    private void PassingTicks(Location20_RunCorridor rc)
    {
        Vector3 pm;
        try { pm = rc.positionMove.position; } catch { return; }
        var h = Heading(rc);
        var right = new Vector3(h.z, 0f, -h.x);
        foreach (var (trig, used) in SideTriggers(rc))
        {
            IntPtr p;
            try { p = trig.Pointer; } catch { continue; }
            if (_sounded.Contains(p)) continue;
            Bounds b;
            try { b = trig.bounds; } catch { continue; }
            var c = b.center - pm;
            if (Mathf.Abs(Vector3.Dot(c, right)) > 2f) continue;
            float hi = Mathf.Max(Vector3.Dot(b.min - pm, h), Vector3.Dot(b.max - pm, h));
            float lo = Mathf.Min(Vector3.Dot(b.min - pm, h), Vector3.Dot(b.max - pm, h));
            if (lo <= 0f && hi >= 0f)
            {
                bool leftSide = Vector3.Dot(c, right) < 0f;
                float lat = 0f;
                try { lat = rc.sidePlayer / RunPlanner.LatK; } catch { }
                float clear = leftSide ? lat - PlayerRadius() : -(lat + PlayerRadius());
                _minClear = Mathf.Min(_minClear, clear);
            }
            if (hi >= 0f) continue;
            _sounded.Add(p);
            bool l = Vector3.Dot(c, right) < 0f;
            try { ModAudio.Event("run.mijana", "run.pass", r => Synth.Tone(r, 1100, 0.04, Wave.Triangle), 1100, l ? -0.8f : 0.8f, 0.4f, l ? "przeszkoda po lewej minięta" : "przeszkoda po prawej minięta", silentLog: true); } catch { }
            ModLog.Line("RUN-SIDE", $"przeszkoda po {(l ? "lewej" : "prawej")} minięta {(used ? "Z UDERZENIEM" : "bez uderzenia")}");
        }
    }

    internal string Summary() => FormattableString.Invariant($"biegów {Runs}, obrażeń {Damages}, naciśnięć automatu {AutoKeys}, najmniejszy zapas boczny {(_minClear == float.MaxValue ? "-" : _minClear.ToString("F2", System.Globalization.CultureInfo.InvariantCulture))} m");

    private readonly HashSet<IntPtr> _announced = new();
    private float _bufQ = -1f, _bufE = -1f;

    private void ManualTick()
    {
        var rc = _p.RC;
        if (rc == null) return;
        try
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.Q) && !Visible(rc.keyOpen) && !Visible(rc.keyLeft)) { _bufQ = Now; ModLog.Line("RUN-BUFFER", "Q zapamiętane do najbliższej prośby"); }
            if (UnityEngine.Input.GetKeyDown(KeyCode.E) && !Visible(rc.keyJump) && !Visible(rc.keyRight)) { _bufE = Now; ModLog.Line("RUN-BUFFER", "E zapamiętane do najbliższej prośby"); }
        }
        catch { }
        Vector3 pm;
        try { pm = rc.positionMove.position; } catch { return; }
        var h = Heading(rc);
        try
        {
            var parts = rc.objectsRun;
            int n = parts?.Count ?? 0;
            for (int i = Math.Max(0, n - 18); i < n; i++)
            {
                var part = parts[i];
                var go = part?.objectPart;
                if (go == null) continue;
                IntPtr p = go.Pointer;
                if (_announced.Contains(p)) continue;
                float along = Vector3.Dot(go.transform.position - pm, h);
                if (along < 0f || along > 20f) continue;
                string say = null;
                int type = part.typeCorridor;
                if (type == 2)
                {
                    bool r = rc.needChangeSide;
                    say = F("run.ann_turn", S(r ? "run.lamp_right" : "run.lamp_left"), r ? "E" : "Q");
                }
                else if (type == 1) say = S("run.ann_door");
                else
                {
                    var t = go.transform;
                    for (int k = 0; k < t.childCount && say == null; k++)
                    {
                        var c = t.GetChild(k);
                        if (c.name.StartsWith("Obstacle Jump", StringComparison.Ordinal)) say = S("run.ann_jump");
                        else if (c.name.StartsWith("Obstacle Side", StringComparison.Ordinal))
                        {
                            var right = new Vector3(h.z, 0f, -h.x);
                            bool l = Vector3.Dot(c.position - pm, right) < 0f;
                            say = F("run.ann_side", S(l ? "run.side_left" : "run.side_right"), S(l ? "run.ann_side_dir_right" : "run.ann_side_dir_left"));
                        }
                    }
                }
                _announced.Add(p);
                if (say == null) continue;
                Speech.Say(say, interrupt: true, context: "rt", allowRepeat: true, maxReturns: 0);
            }
        }
        catch { }
    }

    private string NextEvent(Location20_RunCorridor rc)
    {
        try
        {
            var pm = rc.positionMove.position;
            var h = Heading(rc);
            var parts = rc.objectsRun;
            int n = parts?.Count ?? 0;
            for (int i = Math.Max(0, n - 18); i < n; i++)
            {
                var part = parts[i];
                var go = part?.objectPart;
                if (go == null) continue;
                float along = Vector3.Dot(go.transform.position - pm, h);
                if (along < 0f) continue;
                string m = Walk.Geo.Meters(along);
                if (part.typeCorridor == 2) return F("run.next_turn", m, S(rc.needChangeSide ? "run.lamp_right" : "run.lamp_left"));
                if (part.typeCorridor == 1) return F("run.next_door", m);
                var t = go.transform;
                for (int k = 0; k < t.childCount; k++)
                {
                    var c = t.GetChild(k);
                    if (c.name.StartsWith("Obstacle Jump", StringComparison.Ordinal)) return F("run.next_jump", m);
                    if (c.name.StartsWith("Obstacle Side", StringComparison.Ordinal))
                    {
                        var right = new Vector3(h.z, 0f, -h.x);
                        bool l = Vector3.Dot(c.position - pm, right) < 0f;
                        return F("run.next_side", m, S(l ? "run.side_left" : "run.side_right"));
                    }
                }
            }
        }
        catch { }
        return S("run.next_none");
    }

    private static string LampSide(Location20_RunCorridor rc)
    {
        try
        {
            var parts = rc.objectsRun;
            int n = parts?.Count ?? 0;
            for (int i = n - 1; i >= 0; i--)
            {
                var part = parts[i];
                if (part == null || part.typeCorridor != 2 || part.objectPart == null) continue;
                var l = Location20Profile.Child(part.objectPart.transform, "LampL") ?? A11y.RealTime.FrameProbe.FindDeep(part.objectPart.transform, "LampL");
                var r = Location20Profile.Child(part.objectPart.transform, "LampR") ?? A11y.RealTime.FrameProbe.FindDeep(part.objectPart.transform, "LampR");
                bool la = false, ra = false;
                try { var a = l?.GetComponent<Animator>(); la = a != null && a.enabled; } catch { }
                try { var a = r?.GetComponent<Animator>(); ra = a != null && a.enabled; } catch { }
                return $"lewa {(l == null ? "brak" : la ? "świeci" : "nie")}, prawa {(r == null ? "brak" : ra ? "świeci" : "nie")}";
            }
        }
        catch { }
        return "nieznana";
    }

    internal bool GenerationAllowed(Location20_RunCorridor rc)
    {
        if (TestSeries <= 0 || SeriesDone >= TestSeries || _p.RestartPending) return !_p.RestartPending;
        try { if (!Config.Settings.DevWalkRun.Value) return true; } catch { return true; }
        try
        {
            if (rc.finish || rc.countForFinish > 1 || rc.rotate != 0 || rc.waitDoor || rc.waitRotate || rc.waitJump || rc.timeRotatePlayer > 0f) return true;
            SeriesDone++;
            ModLog.Line("RUN-SERIES", $"seria testowa: bieg {SeriesDone} z {TestSeries} doprowadzony do końca bez porażki według gry (zdrowie {rc.health}, obrażeń w tym biegu {DamagesSinceStart}); koniec zamieniony na powrót gry (tylko tryb testowy); {Summary()}");
            _p.RestartPending = true;
            return false;
        }
        catch { return true; }
    }

    private int DamagesSinceStart => Damages - _damagesAtStart;
    private int _damagesAtStart;
}
#endif
