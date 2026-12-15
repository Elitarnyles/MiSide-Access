#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location12;

internal sealed class Location12Chase : IMinigame
{
    private readonly Location12Profile _p;
    private Location12ChasePlanner _plan;

    public Location12Chase(Location12Profile p) { _p = p; }

    public string Id => "pościg14";
    private static string S(string key) => Location12Strings.Get(key);
    private static string F(string key, params object[] a) => Location12Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private static bool Setting
    {
        get { try { return Config.Settings.SequenceAutoGuide.Value; } catch { return true; } }
    }

    private bool _auto = true;
    internal bool AutoOn => _auto;

    internal static int TestSeries { get; set; }

    internal static bool TestKillAfterSeries { get; set; }

    internal int SeriesDone { get; private set; }
    internal int Kills { get; private set; }
    internal int TestKills { get; private set; }
    internal bool Ended { get; private set; }
    private bool _testKillPending, _testKillActive;

    public void Reset()
    {
        if (_hunting && !Ended && SceneKind.BuildIndex == SceneKind.SeventeenthLocationIndex) EndByTakeover();
        _auto = Setting;
        _armedWas = -1;
        _hunting = false;
        _startedAt = _bandAt = _planAt = _killAt = _stuckSince = _sideUntil = -1f;
        _flick = null;
        _target = null;
        _mode = "-";
        _gap = 99f;
        _minGap = 99f;
        _drove = false;
        _killClip = false;
        _speedSamples.Clear();
        _girlPrev = null;
        _speedLogged = false;
        _vc = 1.125f;
        SeriesDone = Kills = TestKills = 0;
        Ended = false;
        _testKillPending = _testKillActive = false;
        _bandFull.Clear();
        _autoSaid = false;
        _preLogged = false;
        _lastFeet = Vector3.zero;
    }

    internal bool Started => _hunting;

    internal bool Hunting
    {
        get
        {
            var mp = _p.GirlPerson;
            try { return mp != null && mp.gameObject.activeInHierarchy && mp.tTarget != null && mp.nma != null && mp.nma.enabled; }
            catch { return false; }
        }
    }

    internal int Armed
    {
        get
        {
            if (_p.Active(Location12Profile.Band1)) return 0;
            if (_p.Active(Location12Profile.Band2)) return 1;
            if (_p.Active(Location12Profile.Band3)) return 2;
            return 3;
        }
    }

    public bool Active
    {
        get
        {
            if (!SceneKind.IsSixteenthLocation || Ended) return false;
            var st = _p.Cur;
            return st == Location12Profile.Stage.PreChase || st == Location12Profile.Stage.Chase;
        }
    }

    public string HoldSentence => S(_auto ? "chase.hold_auto" : "chase.hold_manual");
    public string Controls => S("chase.controls");
    public bool QuietRound => false;

    public void OnStart() { }

    public void OnStop() => ZeroMoves();

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => OwnsHint(h);

    internal bool OwnsHint(Interface_KeyHint_Key h) => Active && _auto;

    public void Tick() { }

    public string Answer(int n, bool second)
    {
        if (n != 1) return null;
        string auto = S(_auto ? "chase.f1_auto" : "chase.f1_manual");
        if (!_hunting) return S("chase.pre") + " " + auto;
        return F("chase.f1", auto, Geo.Meters(_gap));
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemRead && shift)
        {
            _auto = !_auto;
            ModLog.Line("CHASE-AUTO", _auto ? "Shift z Home: automat wznowiony" : "Shift z Home: automat zatrzymany");
            if (!_auto) ZeroMoves();
            return S(_auto ? "chase.auto_on" : "chase.auto_off");
        }
        return HoldSentence;
    }

    private int _armedWas = -1;
    private bool _hunting, _killClip, _autoSaid, _preLogged, _speedLogged;
    private float _startedAt = -1f, _bandAt = -1f, _planAt = -1f, _killAt = -1f;
    private (float X, float Z)? _flick;
    private (float X, float Z)? _target;
    private string _mode = "-";
    private float _gap = 99f, _minGap = 99f, _vc = 1.125f;
    private readonly List<float> _speedSamples = new();
    private Vector3? _girlPrev;
    private float _girlPrevAt;
    private readonly HashSet<int> _bandFull = new();

    internal void EndByTakeover()
    {
        if (Ended || !_hunting) return;
        Ended = true;
        ZeroMoves();
        var feet = WorldRefs.FeetOrZero;
        ModLog.Line("CHASE-END", FormattableString.Invariant($"koniec pościgu w korytarzu (gra przeszła do następnej sceny w strefie końca); gracz {feet.x:F2};{feet.z:F2}; złapań {Kills}, najmniejszy odstęp {_minGap:F2} m, seria {SeriesDone}"));
    }

    internal void Bookkeeping()
    {
        if (!SceneKind.IsSixteenthLocation) return;
        if (_p.Cur == Location12Profile.Stage.End && !Ended)
        {
            Ended = true;
            ZeroMoves();
            ModLog.Line("CHASE-END", FormattableString.Invariant($"koniec pościgu w korytarzu (strefa gry zużyta); złapań {Kills}, najmniejszy odstęp {_minGap:F2} m, seria {SeriesDone}"));
            return;
        }
        if (!Active) return;
        if (!_preLogged && _p.Cur == Location12Profile.Stage.PreChase)
        {
            _preLogged = true;
            ModLog.Line("CHASE-START", $"koniec pytań: przed pościgiem; automat {(_auto ? "ustawia gracza w salonie przed drzwiami sypialni" : "wyłączony")}");
        }
        bool h = Hunting;
        if (h && !_hunting)
        {
            _hunting = true;
            _startedAt = Now;
            ModLog.Line("CHASE-START", $"pościg ruszył; automat {(_auto ? "prowadzi" : "zatrzymany")}{(TestSeries > 0 ? $", seria testowa {SeriesDone}/{TestSeries}" : string.Empty)}");
            if (!_autoSaid && !_auto)
            {
                _autoSaid = true;
                Speech.Say(S("s.chase_manual"), interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
                History.Add(S("s.chase_manual"));
            }
        }
        var feetK = WorldRefs.FeetOrZero;
        string clip = Location12Profile.PlayerClip();
        bool kill = clip != null && clip.Contains("Player Kill");
        if (kill && !_killClip)
        {
            _killClip = true;
            _killAt = Now;
            Kills++;
            if (_testKillActive) TestKills++;
            ModLog.Line("CHASE-KILL", FormattableString.Invariant($"złapanie {Kills}: automat {(_auto ? "prowadził" : "zatrzymany")}{(_testKillActive ? " (celowa porażka testu)" : string.Empty)}; gracz {feetK.x:F2};{feetK.z:F2}; tryb planu {_mode}; pasów {Armed}"));
            ZeroMoves();
            bool px = false;
            try { px = Story.CensorView.Covered(_p.O.Go(Location12Profile.Knife)); } catch { }
            float kAt = _killAt;
            if (Kills == 1) SceneBeats.Important("l12.caught", S(px ? "b.caught_px" : "b.caught"), valid: () => Now - kAt < 8f, maxReturns: 1);
            else SceneBeats.Important("l12.caught.r" + Kills, S("b.caught_short"), valid: () => Now - kAt < 8f, maxReturns: 1);
            A11y.RealTime.FrameProbe.Shot("zlapanie-" + Kills);
        }
        if (!kill && _killClip)
        {
            _killClip = false;
            ModLog.Line("CHASE-RESET", FormattableString.Invariant($"gra cofnęła pościg (koniec klipu złapania); gracz {feetK.x:F2};{feetK.z:F2}; sypialnia {(_p.Active(Location12Profile.H + "Bedroom") ? "włączona" : "wyłączona")}"));
            _target = null;
            if (_testKillActive)
            {
                _testKillActive = false;
                _auto = true;
                ModLog.Line("CHASE-AUTO", "po celowej porażce testu automat znów prowadzi");
            }
        }

        if (!h) return;
        var feet = WorldRefs.FeetOrZero;
        var gp = _p.GirlPos();
        if (gp.HasValue) _gap = Location12Profile.Flat(feet, gp.Value);
        if (gp.HasValue && !_killClip && _gap < _minGap) _minGap = _gap;
        SpeedTick(gp);

        int armed = Armed;
        if (_armedWas >= 0 && armed > _armedWas)
        {
            _bandAt = Now;
            if (_girlPrev.HasValue) _flick = (_girlPrev.Value.x, _girlPrev.Value.z);
            ModLog.Line("CHASE-BAND", FormattableString.Invariant($"pas {armed}: gra przeniosła ścigającą; odstęp teraz {_gap:F2} m; gracz {feet.x:F2};{feet.z:F2}"));
            bool full = _bandFull.Add(armed) && Kills == 0;
            string text = full ? S("b.tp" + armed) : S("b.tp_short");
            float bandAt = _bandAt;
            Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 0, valid: () => Now - bandAt < 3f);
            History.Add(text);
            ModLog.Line("BEAT", $"l12.tp{armed}{(full ? string.Empty : ".r")}: {text} (lokacja [{SceneKind.BuildIndex}])");
        }
        _armedWas = armed;

        if (TestSeries > 0 && SeriesDone < TestSeries && feet.z > -80f && !kill)
        {
            SeriesDone++;
            ModLog.Line("CHASE-SERIES", FormattableString.Invariant($"seria testowa: dojście {SeriesDone} z {TestSeries} bez złapania (gracz {feet.x:F2};{feet.z:F2}); powrót gry przez Location12.ResetHunter"));
            try { _p.Loc?.ResetHunter(); } catch (Exception ex) { ModLog.Line("CHASE-SERIES", $"ResetHunter nie wyszło: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
            _target = null;
            _armedWas = -1;
            if (SeriesDone >= TestSeries && TestKillAfterSeries) _testKillPending = true;
        }
        if (_testKillPending && !kill && feet.z < -99f)
        {
            _testKillPending = false;
            _testKillActive = true;
            _auto = false;
            ZeroMoves();
            ModLog.Line("CHASE-AUTO", "seria skończona: celowa porażka testu (automat stoi, aż gra złapie gracza)");
        }
    }

    internal bool Band3Said => _bandFull.Contains(3);

    internal void AutoSentenceTick()
    {
        if (_autoSaid || !_hunting || Ended || _killClip) return;
        if (!_auto) { _autoSaid = true; return; }
        if (!Band3Said && Now - Math.Max(_startedAt, _bandAt) < 8f) return;
        _autoSaid = true;
        Speech.Say(S("s.chase_auto"), interrupt: false, context: "scene", allowRepeat: true, valid: () => _auto && _hunting && !Ended, maxReturns: 1);
        History.Add(S("s.chase_auto"));
    }

    private void SpeedTick(Vector3? gp)
    {
        if (!gp.HasValue) return;
        if (_girlPrev.HasValue && Now - _girlPrevAt >= 0.5f)
        {
            float d = Location12Profile.Flat(gp.Value, _girlPrev.Value);
            float v = d / (Now - _girlPrevAt);
            if (v > 0.3f && v < 3f && Now - _bandAt > 1.5f && !_killClip) _speedSamples.Add(v);
            _girlPrev = gp;
            _girlPrevAt = Now;
            if (_speedSamples.Count >= 6 && !_speedLogged)
            {
                _speedLogged = true;
                var sorted = _speedSamples.OrderBy(x => x).ToList();
                float med = sorted[sorted.Count / 2], max = sorted[^1];
                float run = 0f, walk = 0f;
                try { var pm = WorldRefs.PlayerMove; run = pm != null ? pm.speed : 0f; } catch { }
                _vc = Math.Max(1.125f, max);
                if (_plan != null) _plan.VC = _vc;
                ModLog.Line("CHASE-SPEED", FormattableString.Invariant($"ścigająca: mediana {med:F2} m/s, najwięcej {max:F2} m/s z {sorted.Count} próbek po 0,5 s; plan liczy {_vc:F2} m/s (harness: 1,125, gorsze 1,4, najgorsze 1,7); prędkość gracza w polu gry {run:F2} (bez jednostki)"));
            }
        }
        else if (!_girlPrev.HasValue) { _girlPrev = gp; _girlPrevAt = Now; }
    }

    private bool _drove;
    private float _stuckSince = -1f, _sideUntil = -1f;
    private int _sideDir = 1;
    private Vector3 _lastFeet;
    private float _feetAt;

    private void ZeroMoves()
    {
        if (!_drove) return;
        _drove = false;
        var pm = WorldRefs.PlayerMove;
        try { if (pm != null) { pm.moveV = 0; pm.moveH = 0; } } catch { }
    }

    public static void LateDrive()
    {
        var p = Location12Profile.Inst;
        if (p == null || !SceneKind.IsSixteenthLocation) return;
        try { p.Chase.Drive(); } catch (Exception ex) { ModLog.Verbose("CHASE", "drive: " + ex.Message); }
    }

    private void Drive()
    {
        var pm = WorldRefs.PlayerMove;
        bool paused = false;
        try { paused = Time.timeScale <= 0f; } catch { }
        if (!_auto || !Active || pm == null || paused || _killClip || GameplayGate.Mode != GameplayMode.Walk || ChoiceReader.Open)
        {
            ZeroMoves();
            return;
        }
        _plan ??= InitPlan();
        if (_plan == null) { ZeroMoves(); return; }
        var feet = WorldRefs.FeetOrZero;
        float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
        bool hunting = _hunting && Hunting;
        if (Now - _planAt >= 0.1f || _target == null)
        {
            _planAt = Now;
            Location12ChasePlanner.Decision d;
            if (hunting)
            {
                var gp = _p.GirlPos() ?? feet;
                bool walkOnly = _bandAt > 0f && Now - _bandAt < 0.4f;
                (float, float)? fl = _flick.HasValue && Now - _bandAt < 0.45f ? _flick : null;
                d = _plan.Plan(feet.x, feet.z, gp.x, gp.z, Armed, walkOnly, fl);
            }
            else d = _plan.Toward(feet.x, feet.z, Location12ChasePlanner.StartX, Location12ChasePlanner.StartZ);
            if (d.Ok)
            {
                if (d.Mode != _mode) ModLog.Line("CHASE-PLAN", FormattableString.Invariant($"tryb {_mode} -> {d.Mode}; gracz {feet.x:F2};{feet.z:F2}; odstęp po siatce {d.Gap:F2} m"));
                _target = (d.TX, d.TZ);
                _mode = d.Mode;
            }
        }
        if (_target == null) { ZeroMoves(); return; }
        var tgt = new Vector3(_target.Value.X, feet.y, _target.Value.Z);
        float dist = Location12Profile.Flat(feet, tgt);
        if (!hunting && dist < 0.2f)
        {
            ZeroMoves();
            try
            {
                var gp = _p.GirlPos();
                var face = gp ?? new Vector3(-27.54f, feet.y, -98.17f);
                float want = Geo.Bearing(feet, new Vector3(face.x, feet.y, face.z));
                pm.rotX = GazeTurn(Geo.Norm360(pm.rotX), want, 540f * dt);
                pm.rotY = Mathf.MoveTowards(pm.rotY, 0f, 360f * dt);
            }
            catch { }
            return;
        }
        float yaw;
        try { yaw = Geo.Norm360(pm.rotX); } catch { return; }
        float desired = Geo.Bearing(feet, tgt);
        float ny = GazeTurn(yaw, desired, 720f * dt);
        float diff = Math.Abs(Geo.Delta(ny, desired));
        if (Location12Profile.Flat(feet, _lastFeet) > 0.05f) { _lastFeet = feet; _feetAt = Now; }
        bool stuck = Now - _feetAt > 0.8f && diff < 40f;
        if (stuck && _sideUntil < Now)
        {
            _sideUntil = Now + 0.35f;
            _sideDir = -_sideDir;
            _feetAt = Now;
            ModLog.Line("CHASE-PLAN", FormattableString.Invariant($"bez postępu 0,8 s przy {feet.x:F2};{feet.z:F2}: krok w bok"));
        }
        try
        {
            pm.rotX = ny;
            pm.rotY = Mathf.MoveTowards(pm.rotY, 0f, 360f * dt);
            int v = diff < 55f ? 1 : 0, h = 0;
            if (_sideUntil > Now) { h = _sideDir; v = 0; }
            pm.moveV = v;
            pm.moveH = h;
            bool go = v != 0 || h != 0;
            if (go && pm.animationHeadWalkTime == 0f) pm.animationHeadWalkTime = 0.001f;
            if (go && pm.needSit) pm.SitNeed(false);
            if (go && hunting && (pm.needRun || pm.canRun)) { pm.speed = 1.5f; pm.speedAnim = 2f; }
            GameRefs.ResetAfk();
        }
        catch (Exception ex) { ModLog.Verbose("CHASE", "drive: " + ex.Message); }
        _drove = true;
    }

    private static float GazeTurn(float from, float to, float maxStep)
    {
        float d = Geo.Delta(from, to);
        if (Math.Abs(d) <= maxStep) return Geo.Norm360(to);
        return Geo.Norm360(from + Math.Sign(d) * maxStep);
    }

    private Location12ChasePlanner InitPlan()
    {
        try
        {
            var p = Location12ChasePlanner.FromGrid();
            p.VC = _vc;
            ModLog.Line("CHASE", $"mapa pościgu: {p.NX}×{p.NZ} po {p.H} m, chodliwych bez kuchni {p.Walkable} (z kuchnią {Location12ChaseGrid.Walkable})");
            return p;
        }
        catch (Exception ex) { ModLog.Line("CHASE", $"mapa pościgu nie wczytana: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return null; }
    }
}
#endif
