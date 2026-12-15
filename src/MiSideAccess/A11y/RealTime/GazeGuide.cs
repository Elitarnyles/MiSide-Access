#if FULL
using System.Globalization;
using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.A11y.RealTime;

public sealed class GazeLayout
{
    public GazeGrid Grid;
    public (float X, float Z, float R)[] Route = Array.Empty<(float, float, float)>();
    public int SecondPart;
    public Func<float, float, bool> Forbid;
    public float SafeX, SafeZ, SafeR;
    public float TurnRate = 720f;
}

public interface IGazeSequence
{
    string Id { get; }

    bool Armed { get; }

    GazeLayout Layout { get; }

    int Stage { get; }

    IReadOnlyList<GazeMob> Mobs { get; }

    bool SecondPartMob(GazeMob m);

    ObjectInteractive Finish { get; }

    int LegFor(Vector3 feet);

    string Text(string key, bool autoOn);

    bool EndsInZone => false;
}

public static class GazeGuide
{
    private enum Mode { Off, Wait, Run, Failed, Finish, Done }

    private static Mode _mode = Mode.Off;
    private static IGazeSequence _seq;
    private static bool _on, _userStopped;
    private static float Now => Time.realtimeSinceStartup;
    private static string T(string key) => Strings.T(key);

    public static int Attempts { get; private set; }
    public static int Failures { get; private set; }
    public static int Reached { get; private set; }
    public static float AttemptMinClear { get; private set; } = 99f;
    public static float AttemptMaxTurn { get; private set; }
    public static float LastReachedAt { get; private set; } = -1f;
    public static int VisAgree { get; private set; }
    public static int VisTotal { get; private set; }
    public static int Wakes { get; private set; }

    public static Func<bool> TestHoldFinish;

    public static float TestStartDelay;

    public static Func<bool> TestHoldZone;

    private static float _delayNow;

    public static bool Active => _on && _seq != null && (_mode == Mode.Run || (_mode == Mode.Finish && !_flashHold));

    public static bool On => _on;

    private static bool _flashHold, _flashHoldDone;
    private static GameObject _flashGo;
    private static int _holdPhase;
    private static float _holdAt, _holdX, _holdZ, _holdYaw, _holdBest, _holdBestAt;

    public static bool FlashHolding => _flashHold;

    public static bool HoldingFor(GameObject go)
    {
        try { return _flashHold && _flashGo != null && go != null && go.Pointer == _flashGo.Pointer; } catch { return false; }
    }

    public static bool Available => _seq != null && (_mode == Mode.Run || _mode == Mode.Failed || _mode == Mode.Finish || (_mode == Mode.Wait && _lastStage is 1 or 2));

    public static string ModeName => _mode.ToString();

    public static void Reset()
    {
        _mode = Mode.Off;
        _seq = null;
        _on = false;
        _flashHold = _flashHoldDone = false;
        _flashGo = null;
        _userStopped = false;
        _route = null;
        _routeFor = null;
        _fieldsTask = null;
        _lastStage = -1;
        _killing = false;
        _otherAnim = false;
        _otherAnimUntil = float.NegativeInfinity;
        _hasLast = false;
        _drovePrev = false;
        _wakeSaid = false;
        _introSaid = false;
        TestHoldFinish = null;
        TestHoldZone = null;
        GoalsSaid.Clear();
    }

    private static readonly HashSet<string> GoalsSaid = new(StringComparer.Ordinal);

    public static bool GoalAlreadySaid(string text)
    {
        if (!Available || string.IsNullOrEmpty(text)) return false;
        return !GoalsSaid.Add(text);
    }

    private static bool Setting()
    {
        try { return Settings.SequenceAutoGuide.Value; } catch { return true; }
    }

    private static IGazeSequence Find()
    {
        try { return SceneProfiles.Current?.Gaze; } catch { return null; }
    }

    private static GazeRoute _route;
    private static GazeLayout _routeFor;
    private static Task<GazeRoute> _fieldsTask;
    private static GazeRoute _camOnly;

    private static void PrepareRoute(IGazeSequence s)
    {
        var lay = s.Layout;
        if (lay?.Grid == null) return;
        if (_routeFor == lay && (_route != null || _fieldsTask != null)) { PollFields(); return; }
        _routeFor = lay;
        _route = null;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _fieldsTask = Task.Run(() =>
        {
            var r = new GazeRoute(lay.Grid, lay.Grid) { TurnRate = lay.TurnRate, SafeX = lay.SafeX, SafeZ = lay.SafeZ, SafeR = lay.SafeR };
            foreach (var p in lay.Route) r.Points.Add(p);
            if (lay.Forbid != null) r.Forbid = (i, j) => lay.Forbid(lay.Grid.Cx(i), lay.Grid.Cz(j));
            r.Prepare();
            return r;
        });
        ModLog.Line("GAZE", FormattableString.Invariant($"droga: liczę pola odległości ({lay.Route.Length} punktów, mapa {lay.Grid.NX}×{lay.Grid.NZ} po {lay.Grid.Cell} m)"));
    }

    private static void PollFields()
    {
        if (_fieldsTask == null || !_fieldsTask.IsCompleted) return;
        var t = _fieldsTask;
        _fieldsTask = null;
        if (t.IsFaulted) { ModLog.Line("GAZE", $"droga: błąd {t.Exception?.InnerException?.GetType().Name} {ModLog.FirstLine(t.Exception?.InnerException?.Message)}"); _routeFor = null; return; }
        _route = t.Result;
        int leg = _pendingLeg;
        _route.ResetTo(leg);
        ModLog.Line("GAZE", $"droga gotowa; odcinek startu {leg}");
    }

    private static int _pendingLeg;

    private static int _lastStage = -1;
    private static bool _killing, _otherAnim, _hasLast, _wakeSaid, _introSaid, _animJumpLogged;
    private static float _otherAnimUntil = float.NegativeInfinity;
    private static Vector3 _lastFeet;
    private static float _attemptAt;

    public static void Tick()
    {
        var s = Find();
        bool armed = false;
        try { armed = s != null && s.Armed; } catch { }
        if (!armed)
        {
            if (_seq != null) Stop("koniec miejsca pościgu");
            return;
        }
        if (_seq != s)
        {
            _seq = s;
            _mode = Mode.Wait;
            _lastStage = -1;
            _on = Setting() && !_userStopped;
            ModLog.Line("GAZE", $"miejsce pościgu: {s.Id}; automat {(_on ? "włączony" : "wyłączony w ustawieniach (Shift z Home go włącza)")}");
        }
        try { PrepareRoute(s); } catch (Exception ex) { ModLog.Line("GAZE", $"droga: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }

        int st = 0;
        try { st = s.Stage; } catch { }
        if (st != _lastStage)
        {
            int prev = _lastStage;
            _lastStage = st;
            OnStage(s, prev, st);
        }

        bool anim = false, kill = false;
        string clip = null;
        try
        {
            var pm = WorldRefs.PlayerMove;
            anim = pm != null && pm.animationRun && (st == 1 || st == 2);
            if (anim)
            {
                clip = pm.scrAnimationNow?.animationStart?.name;
                kill = clip != null && clip.Contains(Scene13Names.KillClip, StringComparison.Ordinal);
            }
        }
        catch { }
        if (anim && !kill && !_otherAnim) { ModLog.Line("GAZE", $"animacja gracza w czasie pościgu: {clip ?? "-"} (to nie złapanie; bez porażki)"); _animJumpLogged = false; }
        _otherAnim = anim && !kill;
        if (_otherAnim) _otherAnimUntil = Time.time + 0.6f;
        if (kill && !_killing && (_mode == Mode.Run || _mode == Mode.Wait)) OnFailure(s);
        _killing = kill;

        var feet = WorldRefs.FeetOrZero;
        if (_hasLast && Flat(feet, _lastFeet.x, _lastFeet.z) > 4f && (st == 1 || st == 2))
        {
            if (Time.time < _otherAnimUntil && _mode != Mode.Failed)
            {
                if (!_animJumpLogged) ModLog.Line("GAZE", FormattableString.Invariant($"skok położenia gracza z {_lastFeet.x:F2};{_lastFeet.z:F2} do {feet.x:F2};{feet.z:F2} w czasie animacji gracza albo tuż po niej: to nie powrót do punktu kontrolnego"));
                _animJumpLogged = true;
            }
            else OnTeleport(s, feet);
        }
        _lastFeet = feet;
        _hasLast = true;

        WakeWatch(s);
        if (Active) Speech.SequenceOwns = true;
    }

    private static void OnStage(IGazeSequence s, int prev, int st)
    {
        ModLog.Line("GAZE", $"etap pościgu: {prev} -> {st} (tryb automatu {_mode})");
        if (st == 1 || st == 2)
        {
            if (_mode == Mode.Wait || _mode == Mode.Off)
            {
                if (prev <= 0) { Start(s, st, first: true); _hasLast = false; }
                else if (_on) Start(s, st, first: false);
            }
            return;
        }
        if (st >= 3)
        {
            if (_mode != Mode.Done)
            {
                _mode = Mode.Done;
                ZeroMoves();
                ModLog.Line("GAZE", FormattableString.Invariant($"koniec pościgu według gry; prób {Attempts}, porażek {Failures}, dojść {Reached}; zgodność kadru {VisAgree}/{VisTotal}"));
            }
        }
    }

    private static void Start(IGazeSequence s, int st, bool first)
    {
        var feet = WorldRefs.FeetOrZero;
        int leg = 0;
        try { leg = s.LegFor(feet); } catch { }
        Attempts++;
        _attemptAt = Time.time;
        AttemptMinClear = 99f;
        AttemptMaxTurn = 0f;
        _pendingLeg = leg;
        _route?.ResetTo(leg);
        _mode = Mode.Run;
        _flashHold = _flashHoldDone = false;
        _flashGo = null;
        _delayNow = first ? 0f : TestStartDelay;
        TestStartDelay = 0f;
        string text = null;
        if (first && !_introSaid)
        {
            _introSaid = true;
            try { text = s.Text("start", _on); } catch { }
        }
        ModLog.Line("GAZE", FormattableString.Invariant($"start próby {Attempts} (etap {st}, odcinek {leg}, gracz {feet.x:F2};{feet.z:F2}); automat {(_on ? "prowadzi" : "wyłączony")}"));
        if (_on) { try { Locomotion.StopIfMarching("automat spojrzeń"); } catch { } }
        Say(text, "gaze-auto");
    }

    private static void OnFailure(IGazeSequence s)
    {
        Failures++;
        string clip = null;
        try { clip = WorldRefs.PlayerMove?.scrAnimationNow?.animationStart?.name; } catch { }
        bool kill = clip != null && clip.Contains(Scene13Names.KillClip, StringComparison.Ordinal);
        ModLog.Line("GAZE", FormattableString.Invariant($"PORAŻKA w próbie {Attempts} po {Time.time - _attemptAt:F2} s (animacja gracza {(kill ? "złapania" : "inna: " + (clip ?? "-"))}); najmniejszy odstęp od postaci poza kadrem {AttemptMinClear:F2} m, największy obrót {AttemptMaxTurn:F0}°/s, odcinek {(_route != null ? _route.Leg : -1)}, {(_route != null ? _route.Note : "-")}"));
        ZeroMoves();
        _mode = Mode.Failed;
        if (Setting()) { _on = true; _userStopped = false; }
        string text = null;
        try { text = s.Text("fail", _on); } catch { }
        if (!string.IsNullOrEmpty(text))
        {
            Speech.Say(text, interrupt: true, context: "rt-fail", allowRepeat: true, urgent: true);
            History.Add(text);
            ModLog.Line("GAZE", $"mówi: {text}");
        }
    }

    private static void OnTeleport(IGazeSequence s, Vector3 feet)
    {
        ModLog.Line("GAZE", FormattableString.Invariant($"skok położenia gracza z {_lastFeet.x:F2};{_lastFeet.z:F2} do {feet.x:F2};{feet.z:F2} (tryb {_mode}): gra cofnęła do punktu kontrolnego"));
        _wakeSaid = _wakeSaid && Wakes > 0;
        if (_mode == Mode.Failed || _mode == Mode.Run || _mode == Mode.Wait || _mode == Mode.Finish)
        {
            if (_on) Start(s, _lastStage, first: false);
            else _mode = Mode.Wait;
        }
    }

    private static int _activeSecond;

    private static void WakeWatch(IGazeSequence s)
    {
        int n = 0;
        try
        {
            var mobs = s.Mobs;
            if (mobs != null)
                foreach (var m in mobs)
                    if (m != null && s.SecondPartMob(m) && m.active && !m.stop && !m.destroyed) n++;
        }
        catch { }
        if (n > 0 && _activeSecond == 0)
        {
            Wakes++;
            ModLog.Line("GAZE", $"przebudzenie postaci drugiej części: {n}");
            if (!_wakeSaid)
            {
                _wakeSaid = true;
                string text = null;
                try { text = s.Text("wake", _on); } catch { }
                Say(text, "gaze-auto");
            }
        }
        _activeSecond = n;
    }

    private static void Stop(string why)
    {
        ModLog.Line("GAZE", FormattableString.Invariant($"koniec: {why}; prób {Attempts}, porażek {Failures}, dojść {Reached}, zgodność kadru {VisAgree}/{VisTotal}"));
        ZeroMoves();
        _seq = null;
        _mode = Mode.Off;
    }

    private static bool _drovePrev;
    private static GazeFig[] _figs = Array.Empty<GazeFig>();
    private static bool[] _cast = Array.Empty<bool>();
    private static bool[] _gameVis = Array.Empty<bool>();
    private static readonly GazeObs Obs = new();
    private static GazeCam _prevCam;
    private static bool _prevCamOk;
    private static float _traceAt;
    private static float _aimAt = -1f;
    private static float _sitLogAt = float.NegativeInfinity;

    private static void ZeroMoves()
    {
        if (!_drovePrev) return;
        _drovePrev = false;
        var pm = WorldRefs.PlayerMove;
        try { if (pm != null) { pm.moveV = 0; pm.moveH = 0; } } catch { }
    }

    private static float Flat(Vector3 a, float x, float z)
    {
        float dx = a.x - x, dz = a.z - z;
        return (float)Math.Sqrt(dx * dx + dz * dz);
    }

    public static void Drive()
    {
        var pm = WorldRefs.PlayerMove;
        var s = _seq;
        bool paused = false;
        try { paused = Time.timeScale <= 0f; } catch { }
        if (!_on || s == null || pm == null || paused || GameplayGate.Mode != GameplayMode.Walk || (_mode != Mode.Run && _mode != Mode.Finish))
        {
            ZeroMoves();
            _prevCamOk = false;
            return;
        }
        var feet = WorldRefs.FeetOrZero;
        float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
        var lay = s.Layout;
        Observe(s, pm, feet, dt);
        if (_delayNow > 0f && Time.time - _attemptAt < _delayNow) { ZeroMoves(); return; }

        if (_mode == Mode.Finish) { DriveFinish(s, pm, feet); return; }

        GazeCmd cmd;
        var route = _route;
        bool zoneEnd = false;
        try { zoneEnd = s.EndsInZone; } catch { }
        if (route != null && zoneEnd && route.Points.Count > 0 && route.Leg >= route.Points.Count - 1 && HoldZone())
        {
            Reached++;
            LastReachedAt = Time.time - _attemptAt;
            ModLog.Line("GAZE", FormattableString.Invariant($"DOJŚCIE w próbie {Attempts} po {LastReachedAt:F2} s (test: przed strefą końca, bez wejścia); najmniejszy odstęp od postaci poza kadrem {AttemptMinClear:F2} m, największy obrót {AttemptMaxTurn:F0}°/s, gracz {feet.x:F2};{feet.z:F2}"));
            ZeroMoves();
            _mode = Mode.Wait;
            return;
        }
        if (route != null) cmd = route.Decide(Obs);
        else
        {
            _camOnly ??= new GazeRoute(lay.Grid, lay.Grid) { TurnRate = lay.TurnRate };
            cmd = _camOnly.Decide(Obs, walk: false);
        }
        float yaw = Obs.Yaw;
        float ny = GazeMath.TurnToward(yaw, cmd.TargetYaw, lay.TurnRate * dt);
        float turn = Math.Abs(GazeMath.Delta(yaw, ny)) / dt;
        if (turn > AttemptMaxTurn) AttemptMaxTurn = turn;
        try
        {
            pm.rotX = ny;
            pm.rotY = Mathf.MoveTowards(pm.rotY, 0f, lay.TurnRate * dt);
            int v = 0, h = 0;
            if (cmd.Move) { if (cmd.KeysSet) { v = cmd.V; h = cmd.H; } else (v, h) = GazeKeys.Keys(ny, cmd.MoveBearing); }
            pm.moveV = v;
            pm.moveH = h;
            bool go = v != 0 || h != 0;
            if (go && pm.animationHeadWalkTime == 0f) pm.animationHeadWalkTime = 0.001f;
            if (go && pm.needSit)
            {
                pm.SitNeed(false);
                if (Now - _sitLogAt > 2f) { _sitLogAt = Now; ModLog.Line("GAZE", "kucanie z klawisza gry zdjęte: automat prowadzi"); }
            }
            if (go && (pm.needRun || pm.canRun)) { pm.speed = 1.5f; pm.speedAnim = 2f; }
            GameRefs.ResetAfk();
        }
        catch (Exception ex) { ModLog.Verbose("GAZE", "drive: " + ex.Message); }
        _drovePrev = true;
        Trace(cmd, route);

        if (route != null && route.Done)
        {
            _mode = Mode.Finish;
            _aimAt = Now;
            ModLog.Line("GAZE", FormattableString.Invariant($"koniec drogi w próbie {Attempts} po {Time.time - _attemptAt:F2} s; najmniejszy odstęp od postaci poza kadrem {AttemptMinClear:F2} m, największy obrót {AttemptMaxTurn:F0}°/s"));
        }
    }

    private static void Observe(IGazeSequence s, PlayerMove pm, Vector3 feet, float dt)
    {
        IReadOnlyList<GazeMob> mobs = null;
        try { mobs = s.Mobs; } catch { }
        int n = mobs?.Count ?? 0;
        if (_figs.Length != n) { _figs = new GazeFig[n]; _cast = new bool[n]; _gameVis = new bool[n]; }
        float yaw = 0f;
        try { yaw = Geo.Norm360(pm.rotX); } catch { }
        float halfH = 42f;
        try
        {
            var cam = Camera.main;
            if (cam != null) halfH = GazeCam.HalfHorizontal(cam.fieldOfView, cam.aspect);
        }
        catch { }
        for (int i = 0; i < n; i++)
        {
            var m = mobs[i];
            ref var f = ref _figs[i];
            f = default;
            if (m == null) continue;
            try
            {
                var tr = m.transform;
                var p = tr.position;
                f.X = p.x; f.Z = p.z; f.Y = p.y;
                f.Yaw = tr.eulerAngles.y;
                f.Active = m.active && m.gameObject.activeInHierarchy;
                f.Gone = m.stop || m.destroyed;
                f.Nma = m.nma != null && m.nma.enabled;
                f.Nmo = m.nmo != null && m.nmo.enabled;
                f.TimeDontMove = m.timeDontmove;
                f.TimeVis = m.timeVis;
                f.TimeCheckKill = m.timeCheckKill;
                f.Invalid = m.invalidStatus;
                f.Speed = m.speedNav;
                _cast[i] = m.castPlayer;
                _gameVis[i] = m.rendVisible != null && m.rendVisible.isVisible;
            }
            catch { f.Active = false; }
        }
        Obs.Time = Time.time;
        Obs.Dt = dt;
        Obs.PX = feet.x;
        Obs.PZ = feet.z;
        Obs.Yaw = yaw;
        Obs.HalfH = halfH;
        Obs.RunSpeed = 2.35f;
        Obs.Figs = _figs;
        Obs.Cast = _cast;
        try { Obs.PlayerAnim = pm.animationRun; } catch { Obs.PlayerAnim = false; }

        var camNow = new GazeCam { X = feet.x, Z = feet.z, Yaw = yaw, HalfH = halfH };
        for (int i = 0; i < n; i++)
        {
            ref var f = ref _figs[i];
            if (!f.Active || f.Gone) continue;
            float d = Flat(feet, f.X, f.Z);
            if (!_gameVis[i] && d < AttemptMinClear) AttemptMinClear = d;
            if (_prevCamOk)
            {
                bool inner = _prevCam.InView(f.X, f.Z, 3f);
                bool outer = _prevCam.InView(f.X, f.Z, -3f);
                if (inner == outer)
                {
                    VisTotal++;
                    if (inner == _gameVis[i]) VisAgree++;
                }
            }
        }
        _prevCam = camNow;
        _prevCamOk = true;
    }

    private static void Trace(GazeCmd cmd, GazeRoute route)
    {
        if (!Speech.TestSink || Now - _traceAt < 0.1f) return;
        _traceAt = Now;
        var sb = new System.Text.StringBuilder();
        sb.Append(FormattableString.Invariant($"t {Time.time - _attemptAt:F2} gracz {Obs.PX:F2};{Obs.PZ:F2} kurs {Obs.Yaw:F0} cel {cmd.TargetYaw:F0} kadr {Obs.HalfH:F1} ruch {(cmd.Move ? $"{cmd.V},{cmd.H}" : "-")} odc {(route != null ? route.Leg : -1)} {(route != null ? route.Note : "bez drogi")} |"));
        for (int i = 0; i < _figs.Length; i++)
        {
            var f = _figs[i];
            if (!f.Active) continue;
            string st = f.Gone ? "x" : f.Nma ? "I" : f.Nmo ? "s" : "c";
            sb.Append(FormattableString.Invariant($" {i}:{st}{f.X:F1};{f.Z:F1}{(_gameVis[i] ? "K" : "")}{(_cast[i] ? "L" : "")}"));
        }
        ModLog.Line("GAZE-TRACE", sb.ToString());
    }

    private static bool HoldZone()
    {
        try { return TestHoldZone?.Invoke() ?? false; } catch { return false; }
    }

    private static void DriveFinish(IGazeSequence s, PlayerMove pm, Vector3 feet)
    {
        if (FlashHoldStep(s, pm, feet)) return;
        try { pm.moveV = 0; pm.moveH = 0; } catch { }
        bool zoneEnd = false;
        try { zoneEnd = s.EndsInZone; } catch { }
        if (zoneEnd)
        {
            Reached++;
            LastReachedAt = Time.time - _attemptAt;
            ModLog.Line("GAZE", FormattableString.Invariant($"DOJŚCIE w próbie {Attempts} po {LastReachedAt:F2} s; koniec drogi w strefie gry; najmniejszy odstęp od postaci poza kadrem {AttemptMinClear:F2} m, największy obrót {AttemptMaxTurn:F0}°/s; zgodność kadru gry z modelem {VisAgree}/{VisTotal}, gracz {feet.x:F2};{feet.z:F2}"));
            string fin = null;
            try { fin = s.Text("finish", _on); } catch { }
            Say(fin, "gaze-auto");
            _mode = Mode.Done;
            ZeroMoves();
            return;
        }
        bool hold = false;
        try { hold = TestHoldFinish?.Invoke() ?? false; } catch { }
        if (hold)
        {
            Reached++;
            LastReachedAt = Time.time - _attemptAt;
            ModLog.Line("GAZE", FormattableString.Invariant($"DOJŚCIE w próbie {Attempts} po {LastReachedAt:F2} s (test: rzecz na końcu nieużyta); najmniejszy odstęp od postaci poza kadrem {AttemptMinClear:F2} m, największy obrót {AttemptMaxTurn:F0}°/s, gracz {feet.x:F2};{feet.z:F2}"));
            _mode = Mode.Wait;
            return;
        }
        ObjectInteractive oi = null;
        try { oi = s.Finish; } catch { }
        if (oi == null) { if (Now - _aimAt > 1.5f) { _aimAt = Now; ModLog.Line("GAZE", "rzecz na końcu nieczynna; czekam przy niej"); } return; }
        if (!AimAndClick(pm, oi)) return;
        Reached++;
        LastReachedAt = Time.time - _attemptAt;
        ModLog.Line("GAZE", FormattableString.Invariant($"DOJŚCIE w próbie {Attempts} po {LastReachedAt:F2} s; rzecz na końcu użyta; najmniejszy odstęp od postaci poza kadrem {AttemptMinClear:F2} m, największy obrót {AttemptMaxTurn:F0}°/s; zgodność kadru gry z modelem {VisAgree}/{VisTotal}"));
        string text = null;
        try { text = s.Text("finish", _on); } catch { }
        Say(text, "gaze-auto");
        _mode = Mode.Done;
        ZeroMoves();
    }

    private static bool FlashHoldStep(IGazeSequence s, PlayerMove pm, Vector3 feet)
    {
        bool zoneEnd = false;
        try { zoneEnd = s.EndsInZone; } catch { }
        GazeLayout lay = null;
        try { lay = s.Layout; } catch { }
        if (zoneEnd || lay == null || lay.SafeR <= 0f || _flashHoldDone || lay.Route.Length < 2) return false;
        bool anim = false;
        try { anim = pm.animationRun; } catch { }
        GameObject left = null;
        try { left = Walk.Collectibles.LeftInSafeCircle(lay.SafeX, lay.SafeZ, lay.SafeR, GazeRules.KillRange); } catch { }
        var fin = lay.Route[lay.Route.Length - 1];
        var back = lay.Route[lay.Route.Length - 2];
        if (!_flashHold)
        {
            if (left == null) return false;
            _flashHold = true;
            _flashGo = left;
            _holdPhase = 0;
            _holdAt = Now;
            _holdBest = float.MaxValue;
            _holdBestAt = Now;
            var hp = Walk.CollectiblesCore.HoldPoint(lay.SafeX, lay.SafeZ, lay.SafeR, fin.X, fin.Z, 0.9f);
            if (!Walkable(lay.Grid, hp.X, hp.Z)) hp = Walk.CollectiblesCore.HoldPoint(lay.SafeX, lay.SafeZ, lay.SafeR, fin.X, fin.Z, 0.45f);
            if (!Walkable(lay.Grid, hp.X, hp.Z)) hp = (feet.x, feet.z);
            _holdX = hp.X;
            _holdZ = hp.Z;
            _holdYaw = GazeMath.Bearing(back.X - hp.X, back.Z - hp.Z);
            float edge = lay.SafeR - Flat(new Vector3(hp.X, 0f, hp.Z), lay.SafeX, lay.SafeZ);
            ModLog.Line("GAZE-FLASH", FormattableString.Invariant($"koniec drogi: rzecz do kolekcji w kole; automat czeka w {hp.X:F2};{hp.Z:F2} ({edge:F2} m od brzegu koła), wzrok na kurs {_holdYaw:F0}; gracz {feet.x:F2};{feet.z:F2}"));
            try { Walk.Collectibles.SelectHeld(); } catch (Exception ex) { ModLog.Line("GAZE-FLASH", "zaznaczenie rzeczy: " + ex.GetType().Name); }
            string text = null;
            try { text = s.Text("flash_hold", _on); } catch { }
            Say(text, "gaze-auto");
        }
        if (anim)
        {
            if (_holdPhase < 2) { try { pm.moveV = 0; pm.moveH = 0; } catch { } }
            return true;
        }
        if (left == null)
        {
            _flashHold = false;
            _flashHoldDone = true;
            _flashGo = null;
            _aimAt = Now;
            ModLog.Line("GAZE-FLASH", FormattableString.Invariant($"rzecz do kolekcji wzięta po {Now - _holdAt:F1} s czekania; automat dalej, do rzeczy na końcu drogi; najmniejszy odstęp od figury poza kadrem w próbie {AttemptMinClear:F2} m"));
            string text = null;
            try { text = s.Text("flash_go", _on); } catch { }
            Say(text, "gaze-auto");
            return false;
        }
        float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
        if (_holdPhase == 0)
        {
            float dx = _holdX - feet.x, dz = _holdZ - feet.z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < _holdBest - 0.05f) { _holdBest = d; _holdBestAt = Now; }
            bool stuck = Now - _holdBestAt > 0.8f;
            if (d > 0.25f && Now - _holdAt < 4f && !stuck)
            {
                float want = GazeMath.Bearing(dx, dz);
                try
                {
                    float ny = GazeMath.TurnToward(pm.rotX, want, lay.TurnRate * dt);
                    pm.rotX = ny;
                    pm.moveV = Math.Abs(GazeMath.Delta(ny, want)) < 35f ? 1 : 0;
                    pm.moveH = 0;
                    _drovePrev = true;
                }
                catch { }
                return true;
            }
            _holdPhase = 1;
            ZeroMoves();
            try { pm.moveV = 0; pm.moveH = 0; } catch { }
            float margin = lay.SafeR - Flat(feet, lay.SafeX, lay.SafeZ);
            ModLog.Line("GAZE-FLASH", FormattableString.Invariant($"automat w miejscu czekania po {Now - _holdAt:F1} s; gracz {feet.x:F2};{feet.z:F2}, {margin:F2} m od brzegu koła"));
            if (margin < GazeRules.KillRange + 0.05f)
            {
                _flashHold = false;
                _flashHoldDone = true;
                _flashGo = null;
                _aimAt = Now;
                ModLog.Line("GAZE-FLASH", "za blisko brzegu koła, żeby bezpiecznie czekać; automat idzie dalej bez rzeczy do kolekcji");
                string t2 = null;
                try { t2 = s.Text("flash_unsafe", _on); } catch { }
                Say(t2, "gaze-auto");
                return false;
            }
        }
        if (_holdPhase == 1)
        {
            try
            {
                float ny = GazeMath.TurnToward(pm.rotX, _holdYaw, lay.TurnRate * dt);
                pm.rotX = ny;
                if (Math.Abs(GazeMath.Delta(ny, _holdYaw)) < 4f) { _holdPhase = 2; ModLog.Line("GAZE-FLASH", "wzrok w stronę drogi, którą przyszedł gracz; klawisze gracza"); }
            }
            catch { _holdPhase = 2; }
            return true;
        }
        return true;
    }

    private static bool Walkable(GazeGrid g, float x, float z)
    {
        if (g == null) return true;
        try
        {
            int i = g.Ix(x), j = g.Iz(z);
            return g.In(i, j) && g.Walk[g.K(i, j)] != 0;
        }
        catch { return true; }
    }

    private static Vector3 CenterOf(ObjectInteractive oi)
    {
        try
        {
            var go = oi.objectInteractive ?? oi.gameObject;
            var c = go.GetComponent<Collider>();
            return c != null ? c.bounds.center : go.transform.position + Vector3.up * 1.2f;
        }
        catch { return WorldRefs.FeetOrZero + Vector3.up * 1.5f; }
    }

    private static float _noCastLogAt = float.NegativeInfinity;

    private static bool AimAndClick(PlayerMove pm, ObjectInteractive oi)
    {
        var center = CenterOf(oi);
        Look.AimAt(center);
        bool cast = false;
        try { var want = oi.objectInteractive ?? oi.gameObject; cast = pm.objectCastInteractive != null && want != null && pm.objectCastInteractive.Pointer == want.Pointer; } catch { }
        if (!cast)
        {
            var feet = WorldRefs.FeetOrZero;
            bool far = Flat(feet, center.x, center.z) > 0.7f;
            try { pm.moveV = far && Now - _aimAt > 0.4f ? 1 : 0; pm.moveH = 0; _drovePrev = true; } catch { }
            if (Now - _noCastLogAt > 1.5f) { _noCastLogAt = Now; ModLog.Line("GAZE", FormattableString.Invariant($"rzecz na końcu: wzrok gry jeszcze nie na niej ({Flat(feet, center.x, center.z):F2} m){(far ? "; krok bliżej" : string.Empty)}")); }
            return false;
        }
        try { pm.moveV = 0; pm.moveH = 0; } catch { }
        try
        {
            if (!oi.active || !oi.gameObject.activeInHierarchy || pm.blockInteractive != 0) { if (Now - _aimAt > 1.5f) { _aimAt = Now; ModLog.Line("GAZE", "rzecz na końcu: gra nie pozwala teraz"); } return false; }
            oi.Click();
            GameRefs.ResetAfk();
            ModLog.Line("GAZE", "rzecz na końcu: ObjectInteractive.Click po zwrocie wzroku (wzrok gry na celu)");
            return true;
        }
        catch (Exception ex) { ModLog.Call("ObjectInteractive.Click (koniec pościgu)", ex); return false; }
    }

    private static void Say(string text, string context, bool key = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("GAZE", $"mówi: {text}");
        if (key) Speech.SayVerbatim(text, context);
        else Speech.Say(text, interrupt: false, context: context, allowRepeat: true, urgent: true);
        History.Add(text);
    }

    public static bool PlayerClip(string part)
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
            string clip = a?.animationStart?.name;
            return clip != null && clip.Contains(part, StringComparison.Ordinal);
        }
        catch { return false; }
    }

    public static bool HandleKeys(bool shift, bool alt)
    {
        if (!Available) return false;
        if (Input.Keys.Pressed(Input.Keys.ItemRead) && shift && !alt) { Toggle(); return true; }
        if (!_on || !Active) return false;
        Func<KeyCode, bool> K = Input.Keys.Pressed;
        bool action = (K(Input.Keys.ItemRead) && (alt || shift)) || K(Input.Keys.Use) || K(Input.Keys.RemoteUse) || K(Input.Keys.Crouch)
            || K(Input.Keys.TurnLeft) || K(Input.Keys.TurnRight) || K(Input.Keys.TurnBack) || (K(Input.Keys.ItemDescribe) && shift);
        if (action)
        {
            ModLog.Line("WALK-KEY", "działanie w czasie pościgu: automat prowadzi");
            Speech.SayVerbatim(T("gaze.blocked"), "walk-nav");
            return true;
        }
        return false;
    }

    public static void Toggle()
    {
        if (!Available) return;
        if (_on && _flashHold)
        {
            _flashHold = false;
            _flashHoldDone = true;
            _flashGo = null;
            _aimAt = Now;
            ModLog.Line("GAZE-FLASH", "gracz pominął rzecz do kolekcji (Shift z Home); automat dalej");
            string text = null;
            try { text = _seq?.Text("flash_skip", _on); } catch { }
            Say(text, "gaze-auto", key: true);
            return;
        }
        if (_on)
        {
            _on = false;
            _userStopped = true;
            ZeroMoves();
            ModLog.Line("GAZE", "gracz zatrzymał automat (Shift z Home)");
            Say(T("gaze.stopped"), "gaze-auto", key: true);
        }
        else
        {
            _on = true;
            _userStopped = false;
            if (_mode == Mode.Wait && (_lastStage == 1 || _lastStage == 2) && _seq != null)
            {
                var feet = WorldRefs.FeetOrZero;
                int leg = 0;
                try { leg = _seq.LegFor(feet); } catch { }
                if (_route != null) leg = Math.Max(leg, _route.Leg);
                _route?.ResetTo(leg);
                _pendingLeg = leg;
                _mode = Mode.Run;
            }
            ModLog.Line("GAZE", "gracz wznowił automat (Shift z Home)");
            Say(T("gaze.resumed"), "gaze-auto", key: true);
        }
    }

    public static bool Answer(int n, bool second)
    {
        if (n != 4 || second || !Available || !GameplayGate.InWalkFamily) return false;
        var parts = new List<string>();
        string goal = Story.GoalWatcher.Current();
        if (!string.IsNullOrEmpty(goal)) parts.Add(goal);
        parts.Add(T(_on ? "gaze.status_on" : "gaze.status_off"));
        try
        {
            var mobs = _seq.Mobs;
            int awake = 0, standing = 0;
            float best = float.MaxValue;
            Vector3 bestAt = Vector3.zero;
            var feet = WorldRefs.FeetOrZero;
            var danger = new List<(float D, string Text)>();
            if (mobs != null)
                foreach (var m in mobs)
                {
                    if (m == null || !m.active || m.stop || m.destroyed || !m.gameObject.activeInHierarchy) continue;
                    awake++;
                    bool moving = m.nma != null && m.nma.enabled;
                    if (!moving) standing++;
                    bool seen = m.rendVisible != null && m.rendVisible.isVisible;
                    bool vis = seen && m.castPlayer;
                    var p = m.transform.position;
                    float d = Flat(feet, p.x, p.z);
                    if (vis && d < best) { best = d; bestAt = p; }
                    if (moving || !seen)
                        danger.Add((d, Strings.T("gaze.fig", Geo.Meters(d), Geo.HourAt(Geo.HourOf(feet, p, Look.Yaw)), T(moving ? "gaze.fig_moving" : "gaze.fig_standing")) + (seen ? string.Empty : T("gaze.fig_unseen"))));
                }
            if (!Active && danger.Count > 0)
                parts.Add(Strings.T("gaze.status_danger", string.Join("; ", danger.OrderBy(x => x.D).Take(3).Select(x => x.Text))));
            if (awake > 0)
            {
                parts.Add(Strings.T("gaze.status_count", awake, standing));
                if (best < float.MaxValue) parts.Add(Strings.T("gaze.status_nearest", Geo.Meters(best), Geo.HourAt(Geo.HourOf(feet, bestAt, Look.Yaw))));
            }
        }
        catch { }
        Speech.SayVerbatim(string.Join(" ", parts), "f4");
        return true;
    }
}
#endif
