#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.Sound;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location19;

internal sealed partial class Location19Glitch
{
    private Location19_Game4 _g4;
    private readonly ShooterPlanner _plan = new();
    private readonly ShooterPlanner.State _st = new();
    private bool _autoOn4 = true, _autoStopped4, _play4Said;
    private int _decideFrame = -1, _clickFrame = -1;
    private float _manualX;
    private bool _manualSet;
    private int _aliveSaid = -1, _laneWas = -1;
    private float _stateLogAt, _dodgeLogAt, _warnAt, _shotLogAt, _busySaidAt = -10f;
    private bool _dodgeWas;

    internal int Deaths4 { get; private set; }
    internal int AutoShots4 { get; private set; }
    internal int SeriesWins4 { get; private set; }

    internal static int TestSeries4 { get; set; }

    internal bool TestKill4 { get; set; }

    private bool _seriesRestart;

    private void ResetShooter()
    {
        _g4 = null;
        _plan.Reset();
        _autoOn4 = ShooterSetting();
        _autoStopped4 = false;
        _play4Said = false;
        _decideFrame = _clickFrame = -1;
        _manualSet = false;
        _aliveSaid = -1;
        _laneWas = -1;
        _dodgeWas = false;
        _seriesRestart = false;
        Deaths4 = AutoShots4 = SeriesWins4 = 0;
        TestKill4 = false;
    }

    private static bool ShooterSetting()
    {
        try { return Config.Settings.ShooterAutoPlay.Value; } catch { return true; }
    }

    internal bool Shooter4On => _autoOn4;

    private Location19_Game4 G4
    {
        get
        {
            if (_g4 != null && WorldRefs.Alive(_g4)) return _g4;
            try { _g4 = _gg?.objectGame?.GetComponentInChildren<Location19_Game4>(true); } catch { _g4 = null; }
            return _g4;
        }
    }

    private static bool _patched4;

    private static void EnsurePatches4()
    {
        if (_patched4) return;
        var h = HandInputBridge.Harmony;
        if (h == null) return;
        _patched4 = true;
        try
        {
            HandInputBridge.Scope(typeof(Location19_Game4).GetMethod(nameof(Location19_Game4.Update)), "strzelanka (metoda klatki)", "game4");
            var bf = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            h.Patch(typeof(Location19_Game4).GetMethod(nameof(Location19_Game4.Update)), prefix: new HarmonyMethod(typeof(Location19Glitch).GetMethod(nameof(Game4Pre), bf)));
            h.Patch(typeof(Location19_Game4).GetMethod(nameof(Location19_Game4.Death)), postfix: new HarmonyMethod(typeof(Location19Glitch).GetMethod(nameof(DeathPost), bf)));
            h.Patch(typeof(Location19_GlitchGame).GetMethod(nameof(Location19_GlitchGame.Finish)), prefix: new HarmonyMethod(typeof(Location19Glitch).GetMethod(nameof(FinishPre), bf)));
            ModLog.Line("GAME4", "łatki strzelanki: decyzja przed klatką gry, porażka po Death, koniec (tylko seria testowa)");
        }
        catch (Exception ex) { ModLog.Line("GAME4", $"łatki strzelanki NIE weszły: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Game4Pre(Location19_Game4 __instance) { try { _inst?.Decide4(); } catch (Exception ex) { ModLog.Line("GAME4", $"decyzja: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }

    private static void DeathPost(Location19_Game4 __instance) { try { _inst?.OnDeath4(__instance); } catch { } }

    private static bool FinishPre(Location19_GlitchGame __instance)
    {
        try
        {
            var me = _inst;
            if (me == null || TestSeries4 <= 0 || !Config.Settings.DevWalkRun.Value) return true;
            var g4root = me.GG(4);
            if (g4root == null || __instance == null || __instance.Pointer != g4root.Pointer) return true;
            if (me.SeriesWins4 >= TestSeries4) return true;
            me.SeriesWins4++;
            me._seriesRestart = true;
            ModLog.Line("GAME4-WIN", $"seria testowa: wygrana {me.SeriesWins4} z {TestSeries4} według gry (wszystkie statki zniszczone); koniec wstrzymany, nowe ułożenie (tylko tryb testowy); porażek dotąd {me.Deaths4}");
            return false;
        }
        catch { return true; }
    }

    private void OnDeath4(Location19_Game4 g)
    {
        if (g == null || _g4 == null || g.Pointer != _g4.Pointer) return;
        Deaths4++;
        _plan.Reset();
        _aliveSaid = -1;
        var f = _st.FingerX;
        ModLog.Line("GAME4-DEATH", FormattableString.Invariant($"pocisk trafił rękę (porażka {Deaths4}); automat {(_autoOn4 ? "gra" : "zatrzymany")}; ręka x {_st.HandX:F3}, palec {f:F3}{(TestKill4 ? ", celowa porażka testu" : string.Empty)}"));
        int dn = Deaths4;
        string text = (dn == 1 ? T("g4.death") : T("g4.death_short")) + " " + (_autoOn4 ? T("g4.death_auto") : T("g4.death_manual"));
        bool autoAt = _autoOn4;
        SceneBeats.Important("l19.g4.death." + dn, text, valid: () => Deaths4 == dn && Playing(4) && _autoOn4 == autoAt);
        if (TestKill4) TestKill4 = false;
    }

    private bool Read4()
    {
        var g = G4;
        var gg = _gg;
        if (g == null || gg == null) return false;
        try
        {
            var root = g.transform.position;
            float x0 = root.x, z0 = root.z;
            var hand = g.hand;
            if (hand == null) return false;
            var hp = hand.position;
            _st.HandX = hp.x - x0;
            var box = hand.GetComponent<BoxCollider>();
            if (box != null)
            {
                var b = box.bounds;
                _st.HandBoxCx = b.center.x - hp.x;
                _st.HandBoxHx = b.extents.x;
                _st.HandBoxZmax = b.max.z - z0;
            }
            _st.TargetX = gg.positionHand.x - x0;
            var ps = g.positionShot;
            if (ps != null) { var p = ps.position; _st.FingerX = p.x - x0; _st.FingerZ = p.z - z0; }
            _st.Cool = g.timeShot;
            _st.TimeStart = gg.timeStartGame;
            _st.Ships.Clear();
            var ships = g.ships;
            if (ships != null)
                for (int i = 0; i < ships.Length; i++)
                {
                    var sc = ships[i];
                    var s = new ShooterPlanner.Ship();
                    var go = sc?.ship;
                    if (go != null && WorldRefs.Alive(go) && go.activeInHierarchy)
                    {
                        var sp = go.transform.position;
                        s.Alive = true;
                        s.X = sp.x - x0; s.Z = sp.z - z0;
                        s.Healthy = sc.health;
                        s.Right = sc.moveSide;
                        s.TShot = sc.timeShot;
                        var bl = sc.bullet;
                        if (bl != null && WorldRefs.Alive(bl))
                        {
                            var bt = bl.transform;
                            s.Flying = bt.parent == null || bt.parent.Pointer != go.transform.Pointer;
                            var bpos = bt.position;
                            s.BX = bpos.x - x0; s.BZ = bpos.z - z0;
                        }
                    }
                    _st.Ships.Add(s);
                }
            _st.Walls.Clear();
            var objs = g.createObjects;
            string wallName = null;
            try { wallName = g.wallPrefab != null ? g.wallPrefab.name : null; } catch { }
            if (objs != null)
                for (int i = 0; i < objs.Count; i++)
                {
                    var o = objs[i];
                    if (o == null || !WorldRefs.Alive(o) || !o.activeInHierarchy) continue;
                    if (wallName != null && !o.name.StartsWith(wallName, StringComparison.Ordinal)) continue;
                    var c = o.GetComponent<Collider>();
                    var cpos = c != null ? c.bounds.center : o.transform.position;
                    _st.Walls.Add(new ShooterPlanner.Wall { X = cpos.x - x0, Z = cpos.z - z0 });
                }
            return true;
        }
        catch { return false; }
    }

    private int AliveCount { get { int n = 0; foreach (var s in _st.Ships) if (s.Alive) n++; return n; } }
    private int HealthyCount { get { int n = 0; foreach (var s in _st.Ships) if (s.Alive && s.Healthy) n++; return n; } }

    private bool RayOnShip()
    {
        var g = G4;
        var gg = _gg;
        try
        {
            var ps = g?.positionShot;
            if (ps == null || gg == null) return false;
            if (!Physics.Raycast(ps.position, Vector3.forward, out RaycastHit hit, 10f, gg.layerCast.value)) return false;
            var c = hit.collider;
            return c != null && c.GetComponentInParent<Location19_Game4_Ship>() != null;
        }
        catch { return false; }
    }

    private void BeforeGlitch4(Location19_GlitchGame gg)
    {
        if (!gg.play || gg.finish) { ClearMouse("glitch"); return; }
        Decide4();
    }

    private float _mouse4;

    private void Decide4()
    {
        if (_n != 4 || _gg == null) return;
        int f = Time.frameCount;
        if (f == _decideFrame) return;
        _decideFrame = f;
        bool play = Safe(() => _gg.play), fin = Safe(() => _gg.finish);
        if (!play || fin) { ClearMouse("glitch"); return; }
        try { if (Time.timeScale <= 0f) { ClearMouse("glitch"); return; } } catch { }
        if (!Read4()) { ClearMouse("glitch"); return; }
        float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.15f);
        if (_clickFrame >= 0 && f - _clickFrame > 2 && HandInputBridge.NamedPending) { HandInputBridge.NamedCancel(); _clickFrame = -1; }
        float mouse;
        if (TestKill4)
        {
            float want = _st.TargetX;
            float bz = float.PositiveInfinity;
            foreach (var s in _st.Ships) if (s.Alive && s.Flying && s.BZ < bz) { bz = s.BZ; want = s.BX - _st.HandBoxCx; }
            mouse = want - _st.TargetX;
        }
        else if (_autoOn4)
        {
            var (m, click) = _plan.Decide(_st, dt);
            mouse = m;
            if (click && _clickFrame < 0 && RayOnShip())
            {
                HandInputBridge.NamedDown("game4");
                _clickFrame = f;
                AutoShots4++;
                int a = _plan.AimShip;
                if (Now - _shotLogAt > 0.3f || AutoShots4 <= 3)
                {
                    _shotLogAt = Now;
                    string ship = a >= 0 && a < _st.Ships.Count ? FormattableString.Invariant($"statek {a + 1} x {_st.Ships[a].X:F3} {( _st.Ships[a].Healthy ? "zdrowy" : "uszkodzony")}") : "statek";
                    ModLog.Line("AUTO-SHOOT", FormattableString.Invariant($"strzał {AutoShots4}: palec x {_st.FingerX:F3}, {ship}; statków {AliveCount} (zdrowych {HealthyCount})"));
                }
            }
            if (_plan.Dodging != _dodgeWas)
            {
                _dodgeWas = _plan.Dodging;
                if (_plan.Dodging && Now - _dodgeLogAt > 2f) { _dodgeLogAt = Now; ModLog.Line("AUTO-DODGE", FormattableString.Invariant($"unik: zagrożeń {_plan.Dangers}, ręka x {_st.HandX:F3} -> {_st.TargetX + m:F3}")); }
            }
        }
        else
        {
            if (!_manualSet) { _manualX = _st.TargetX; _manualSet = true; }
            mouse = _manualX - _st.TargetX;
        }
        if (_clickFrame >= 0 && !HandInputBridge.NamedPending) _clickFrame = -1;
        _mouse4 = mouse;
        SetMouse("glitch", mouse, 0f);
    }

    private void Enter4()
    {
        _play4Said = true;
        _plan.Reset();
        _manualSet = false;
        _aliveSaid = -1;
        Read4();
        ModLog.Line("GAME4", FormattableString.Invariant($"start gry (play); automat {(_autoOn4 ? "gra" : "zatrzymany")}; statków {AliveCount}, ścianek {_st.Walls.Count}; ręka x {_st.HandX:F3}, palec x {_st.FingerX:F3} z {_st.FingerZ:F3}; pudło ręki środek {_st.HandBoxCx:F3}, pół {_st.HandBoxHx:F3}, przód {_st.HandBoxZmax:F3}"));
        SceneBeats.Important("l19.g4.play", T(_autoOn4 ? "g4.weight_auto" : "g4.weight_off"), valid: () => Playing(4), maxReturns: 1);
    }

    private void Tick4()
    {
        if (_seriesRestart)
        {
            _seriesRestart = false;
            var g = G4;
            try
            {
                if (g != null) { g.gameFinish = false; g.RestartWorld(); }
                _plan.Reset();
                _aliveSaid = -1;
                ModLog.Line("GAME4", $"seria testowa: nowe ułożenie po wygranej {SeriesWins4} (growe RestartWorld)");
            }
            catch (Exception ex) { ModLog.Call("Location19_Game4.RestartWorld (seria testowa)", ex); }
        }
        if (!Read4()) return;
        int alive = AliveCount;
        if (alive != _aliveSaid)
        {
            if (_aliveSaid > 0 && alive < _aliveSaid && (alive == 2 || alive == 1))
            {
                string s = alive == 2 ? T("g4.left2") : T("g4.left1");
                Speech.Say(s, interrupt: false, context: "puzzle", allowRepeat: true, maxReturns: 0);
                History.Add(s);
            }
            if (_aliveSaid > alive && alive >= 0) ModLog.Line("GAME4", $"statków zostało {alive} (zdrowych {HealthyCount}); porażek {Deaths4}");
            _aliveSaid = alive;
        }
        if (Now - _stateLogAt > 5f)
        {
            _stateLogAt = Now;
            ModLog.Line("GAME4", FormattableString.Invariant($"stan: statków {alive} (zdrowych {HealthyCount}), ścianek {_st.Walls.Count}, porażek {Deaths4}, strzałów automatu {AutoShots4}; ręka x {_st.HandX:F3}, chłodzenie {_st.Cool:F2}, klatki {1f / Mathf.Max(0.001f, Time.smoothDeltaTime):F0}"));
        }
        if (_autoOn4 || TestKill4)
        {
            if (_autoOn4 && (Keys.Pressed(KeyCode.LeftArrow) || Keys.Pressed(KeyCode.RightArrow)) && Now - _busySaidAt > 4f)
            {
                _busySaidAt = Now;
                Speech.SayVerbatim(T("g4.auto_busy"), "walk-nav");
            }
            return;
        }
        if (!_manualSet) { _manualX = _st.TargetX; _manualSet = true; }
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
        if (Keys.Held(KeyCode.LeftArrow)) _manualX = Mathf.Clamp(_manualX - 0.6f * dt, -ShooterPlanner.HandXLim, ShooterPlanner.HandXLim);
        if (Keys.Held(KeyCode.RightArrow)) _manualX = Mathf.Clamp(_manualX + 0.6f * dt, -ShooterPlanner.HandXLim, ShooterPlanner.HandXLim);
        Cues4();
    }

    private void Cues4()
    {
        int lane = ShooterPlanner.LaneFirst(_st, _st.FingerX);
        if (lane >= 0 && lane != _laneWas) ModAudio.Pulse("g4.tor", Wave.Sine, 988, 0.05, 0f, 0.35f, 0f, "statek na torze");
        _laneWas = lane;
        if (Now - _warnAt < 0.25f) return;
        float hc = _st.HandX + _st.HandBoxCx;
        foreach (var s in _st.Ships)
        {
            if (!s.Alive || !s.Flying || s.BZ < _st.HandBoxZmax - 0.03f) continue;
            if (MathF.Abs(s.BX - hc) > _st.HandBoxHx + 0.03f) continue;
            if (s.BZ - _st.HandBoxZmax > 0.8f) continue;
            _warnAt = Now;
            float pan = Mathf.Clamp((s.BX - hc) * 8f, -1f, 1f);
            ModAudio.Pulse("g4.pocisk", Wave.Hollow, 440, 0.08, pan, 0.45f, 0.25f, "pocisk w torze ręki");
            break;
        }
    }

    private string Key4(KeyCode key, bool shift)
    {
        if (key == Keys.ItemRead && shift)
        {
            _autoOn4 = !_autoOn4;
            _autoStopped4 = !_autoOn4;
            _plan.Reset();
            _manualSet = false;
            ModLog.Line("GAME4", $"Shift z Home: automat {(_autoOn4 ? "wznowiony" : "zatrzymany")}");
            return _autoOn4 ? T("g4.resumed") : T("g4.stopped");
        }
        if (_autoOn4)
        {
            if (key == Keys.Use) return T("g4.auto_busy");
            return null;
        }
        if (key == Keys.Use)
        {
            Read4();
            if (ShooterPlanner.ReadyIn(_st) > 0f) return T("g4.not_ready");
            HandInputBridge.NamedDown("game4");
            _clickFrame = Time.frameCount;
            ManualMoves[4]++;
            ModLog.Line("GAME4", FormattableString.Invariant($"Enter: strzał ręczny, palec x {_st.FingerX:F3}"));
            return MinigameHost.Silent;
        }
        if (key == Keys.ItemRead || key == Keys.ItemDescribe) return State4();
        return null;
    }

    private string State4()
    {
        if (!Read4()) return T("hold");
        int lane = ShooterPlanner.LaneFirst(_st, _st.FingerX);
        string over = lane >= 0 ? (_st.Ships[lane].Healthy ? T("g4.over_ship") : T("g4.over_damaged")) : lane == -2 ? T("g4.over_wall") : T("g4.over_none");
        float x = _st.HandX;
        string pos = MathF.Abs(x) < 0.03f ? T("g4.pos_mid") : F("g4.pos", GlitchText.Cm(x), T(x > 0 ? "dir.right" : "dir.left"));
        string ready = ShooterPlanner.ReadyIn(_st) <= 0f ? T("g4.ready") : T("g4.charging");
        return F("g4.state", pos, over, AliveCount, HealthyCount, ready) + (_autoOn4 ? " " + T("g4.auto_mark") : string.Empty);
    }

    internal int TestAlive4 => AliveCount;
}
#endif
