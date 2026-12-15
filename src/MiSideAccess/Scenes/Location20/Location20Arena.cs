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

namespace MiSideAccess.Scenes.Location20;

internal sealed class Location20Arena : IMinigame
{
    private readonly Location20Profile _p;
    private readonly ArenaPlanner _plan = new();
    private readonly ArenaPlanner.Snapshot _s = new();

    public Location20Arena(Location20Profile p) { _p = p; }

    public string Id => "arena";
    private static string S(string key) => Location20Strings.Get(key);
    private static string F(string key, params object[] a) => Location20Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private static bool Setting
    {
        get { try { return Config.Settings.ArenaAutoPlay.Value; } catch { return true; } }
    }

    private bool _auto = true;
    private static readonly bool[] _autoSaidEver = new bool[4];

    internal bool AutoOn => _auto && !TestKill;

    internal static int TestSeries { get; set; }

    internal bool TestKill { get; set; }

    internal static bool TestKillAfterSeries { get; set; }

    internal readonly int[] SeriesDone = new int[4];
    internal readonly int[] Deaths = new int[4];
    internal readonly bool[] KillDone = new bool[4];
    internal int Spotted { get; private set; }
    internal int LeverPresses { get; private set; }

    public void Reset()
    {
        _plan.Reset();
        _auto = Setting;
        Array.Clear(SeriesDone, 0, 4);
        Array.Clear(Deaths, 0, 4);
        Array.Clear(KillDone, 0, 4);
        Array.Clear(_phaseStarted, 0, 4);
        Spotted = 0;
        LeverPresses = 0;
        TestKill = false;
        _phaseWas = -99;
        _playWas = false;
        _upAt.Clear();
        _bombs.Clear();
        _deathAt = -1f;
        _resetAt = -1f;
        _fallAt = -1f;
        _inArenaAt = -1f;
        _eyesWas = 0;
        _musicWas = 0;
        _needKillWas = false;
        _decWas = null;
        _throwWas = false;
        _throwsInPhase = 0;
        _throwFirst = false;
        _minCone = float.MaxValue;
        _choiceNoted = false;
        _spottedSaid = false;
        HandInputBridge.AxisName = null;
    }

    private Location20_Arena Ar => _p.ArenaComp;

    internal bool InArena
    {
        get
        {
            var q3 = _p.Q3;
            if (!Location20Profile.ActiveT(q3) || Location20Profile.ActiveT(_p.Q4)) return false;
            var start = Location20Profile.FindChildPrefix(q3, "Scene1 ", "TriggerStart");
            return start == null || Location20Profile.Used(start) || !Location20Profile.Armed(start);
        }
    }

    private static T Safe<T>(Func<T> f, T d = default) { try { return f(); } catch { return d; } }

    public bool Active => InArena && SceneKind.IsFifteenthLocation;
    public bool KeepsWalkFamily => true;

    public string HoldSentence
    {
        get
        {
            var a = Ar;
            if (a == null || !Safe(() => a.playPhase) || Safe(() => a.phase) < 1) return S("a.hold");
            return S(AutoOn ? "a.hold_auto" : "a.hold_manual");
        }
    }

    public string Controls => S("a.controls");

    public void OnStart() { ModLog.Line("ARENA-PHASE", "arena: start (strefa na moście)"); }

    public void OnStop()
    {
        if (HandInputBridge.AxisName == "Horizontal") HandInputBridge.AxisName = null;
        HandInputBridge.ReleaseInput();
        ModLog.Line("ARENA-PHASE", "arena: koniec modułu");
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => OwnsHint(h);

    internal bool OwnsHint(Interface_KeyHint_Key h)
    {
        var a = Ar;
        if (a == null || h == null || !AutoOn) return false;
        try { IntPtr p = h.Pointer; return (a.keyLeftSwitch != null && a.keyLeftSwitch.Pointer == p) || (a.keyRightSwitch != null && a.keyRightSwitch.Pointer == p); } catch { return false; }
    }

    private bool _choiceNoted;

    internal string HintNote(Interface_KeyHint_Key h)
    {
        if (h == null) return null;
        try { if (h.gameObject.name != "ChangeLeft") return null; } catch { return null; }
        if (!_choiceNoted)
        {
            _choiceNoted = true;
            ModLog.Line("ARENA-PHASE", "wybór ręki (Q albo E): gra czeka bez limitu czasu; wybiera gracz");
        }
        return S("a.choice_note");
    }

    public string Answer(int n, bool second) => Location20Profile.WithWeights(AnswerCore(second), n, second);

    private string AnswerCore(bool second)
    {
        if (second) return Controls;
        var a = Ar;
        if (a == null) return S("a.f1_cut");
        int phase = Safe(() => a.phase);
        bool play = Safe(() => a.playPhase);
        if (!play || phase < 1) return S("a.f1_cut");
        float th = Safe(() => a.rotateMovePlayer);
        string tail = S(AutoOn ? "a.auto_tail" : "a.manual_tail");
        switch (phase)
        {
            case 1:
                return F("a.f1_phase1", S(Safe(() => a.musicPlay) ? "a.music_on" : "a.music_off"), MS(th - ArenaPlanner.Switch1Below)) + tail;
            case 2:
            {
                bool closed = Safe(() => a.timeCloseEyes) > 0f;
                float near = float.MaxValue;
                foreach (var i in ArenaPlanner.Phase2Shields) if (ShieldUp(a, i)) near = Mathf.Min(near, Mathf.Abs(ArenaPlanner.ShieldTheta(i) - th));
                return (near == float.MaxValue ? F("a.f1_phase2_none", S(closed ? "a.eyes_closed" : "a.eyes_open"), MS(ArenaPlanner.Switch2Above - th)) : F("a.f1_phase2", S(closed ? "a.eyes_closed" : "a.eyes_open"), MS(near), MS(ArenaPlanner.Switch2Above - th))) + tail;
            }
            case 3:
            {
                float near = float.MaxValue;
                for (int i = 0; i < 29; i++) if (ShieldUp(a, i)) near = Mathf.Min(near, Mathf.Abs(ArenaPlanner.ShieldTheta(i) - th));
                return (near == float.MaxValue ? F("a.f1_phase3_none", MS(th - ArenaPlanner.FallBelow)) : F("a.f1_phase3", MS(near), MS(th - ArenaPlanner.FallBelow))) + tail;
            }
        }
        return S("a.f1_cut");
    }

    private static string MS(float deg) => Walk.Geo.Meters(Mathf.Abs(deg) * 0.2234f);

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemRead && shift)
        {
            _auto = !_auto;
            TestKill = false;
            ModLog.Line("AUTO-ARENA", _auto ? "Shift z Home: automat wznowiony" : "Shift z Home: automat zatrzymany");
            if (!_auto && HandInputBridge.AxisName == "Horizontal") HandInputBridge.AxisName = null;
            return S(_auto ? "a.resume" : "a.stop");
        }
        if (key == Keys.Use && !AutoOn)
        {
            var h = VisibleLever();
            if (h != null) { try { h.KeyDown(); LeverPresses++; ModLog.Line("ARENA-PHASE", "Enter: dźwignia (KeyDown podpowiedzi gry)"); } catch { } return MinigameHost.Silent; }
        }
        return HoldSentence;
    }

    public void Tick() { }

    private static bool _patched;

    internal static void EnsurePatches(HarmonyLib.Harmony h)
    {
        if (_patched || h == null) return;
        _patched = true;
        var t = typeof(Location20_Arena);
        var bf = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        HarmonyMethod M(string n) => new(typeof(Location20Arena).GetMethod(n, bf));
        int ok = 0;
        void P(string method, string post)
        {
            try { h.Patch(t.GetMethod(method), postfix: M(post)); ok++; }
            catch (Exception ex) { ModLog.Line("ARENA", $"łatka {method} NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        }
        try
        {
            HandInputBridge.Scope(t.GetMethod(nameof(Location20_Arena.Update)), "arena (metoda klatki)", "arena");
            h.Patch(t.GetMethod(nameof(Location20_Arena.Update)), prefix: M(nameof(UpdatePre)));
            ok++;
        }
        catch (Exception ex) { ModLog.Line("ARENA", $"łatka klatki areny NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        P(nameof(Location20_Arena.PlayPhase), nameof(PlayPhasePost));
        P(nameof(Location20_Arena.PlayerDeath), nameof(DeathPost));
        P(nameof(Location20_Arena.ResetPhase), nameof(ResetPost));
        P(nameof(Location20_Arena.PlayerUseSwitch), nameof(SwitchPost));
        P(nameof(Location20_Arena.MitaThrowBomb), nameof(ThrowPost));
        P(nameof(Location20_Arena.MitaSwitchRecorder), nameof(RecorderPost));
        try { h.Patch(t.GetMethod(nameof(Location20_Arena.ExplosionBomb)), prefix: M(nameof(ExplosionPre)), postfix: M(nameof(ExplosionPost))); ok++; }
        catch (Exception ex) { ModLog.Line("ARENA", $"łatka ExplosionBomb NIE weszła: {ex.GetType().Name}"); }
        ModLog.Line("ARENA", $"łatki areny: {ok} z 8");
    }

    private static Location20Arena Me(Location20_Arena a)
    {
        var p = Location20Profile.Inst;
        if (p == null || a == null || SceneKind.BuildIndex != SceneKind.FifteenthLocationIndex) return null;
        var mine = p.ArenaComp;
        try { return mine != null && mine.Pointer == a.Pointer ? p.Arena : null; } catch { return null; }
    }

    private static void UpdatePre(Location20_Arena __instance) { try { Me(__instance)?.Decide(__instance); } catch (Exception ex) { ModLog.Line("AUTO-ARENA", $"decyzja: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }
    private static void PlayPhasePost(Location20_Arena __instance, int __0) { try { Me(__instance)?.OnPlayPhase(__instance, __0); } catch { } }
    private static void DeathPost(Location20_Arena __instance) { try { Me(__instance)?.OnDeath(__instance); } catch { } }
    private static void ResetPost(Location20_Arena __instance) { try { Me(__instance)?.OnReset(__instance); } catch { } }
    private static void SwitchPost(Location20_Arena __instance) { try { Me(__instance)?.OnSwitch(__instance); } catch { } }
    private static void ThrowPost(Location20_Arena __instance) { try { Me(__instance)?.OnThrow(__instance); } catch { } }
    private static void RecorderPost(Location20_Arena __instance) { try { Me(__instance)?.OnRecorder(__instance); } catch { } }

    private static bool[] _upBefore = new bool[29];
    private static void ExplosionPre(Location20_Arena __instance)
    {
        try
        {
            var a = __instance;
            for (int i = 0; i < 29; i++) _upBefore[i] = ShieldUp(a, i);
        }
        catch { }
    }
    private static void ExplosionPost(Location20_Arena __instance, Vector3 __0) { try { Me(__instance)?.OnExplosion(__instance, __0); } catch { } }

    private static readonly Vector3 C = new(-32.698f, -4f, 57.863f);
    private readonly Dictionary<int, float> _upAt = new();
    private string _decWas;
    private float _minCone = float.MaxValue;
    private int _eyesWas, _musicWas;
    private bool _needKillWas, _throwWas, _throwFirst;
    private int _throwsInPhase;

    internal static bool ShieldUp(Location20_Arena a, int i)
    {
        try { var su = a.shieldsUp; return su != null && i >= 0 && i < su.Length && su[i]; } catch { return false; }
    }

    private static float ThetaOf(Vector3 p) => Mathf.Atan2(-(p.x - C.x), -(p.z - C.z)) * Mathf.Rad2Deg;
    private static float ThetaDir(Vector3 f) => Mathf.Atan2(-f.x, -f.z) * Mathf.Rad2Deg;

    private void Fill(Location20_Arena a)
    {
        float now = Time.time;
        _s.Dt = Time.deltaTime;
        _s.Clock = now;
        _s.Phase = a.phase;
        _s.PlayPhase = a.playPhase;
        _s.MoveCan = a.playerMoveCan;
        _s.Fall = a.fallPlayer;
        _s.CanUseSwitch = a.canUseSwitch;
        _s.TimeAnimPlayer = a.timeAnimationPlayer;
        _s.TimeReset = a.timeReset;
        _s.Theta = a.rotateMovePlayer;
        _s.ThetaActual = _s.Theta;
        try { var pt = a.playerT; if (pt != null) _s.ThetaActual = _s.Theta + ArenaPlanner.Wrap(ThetaOf(pt.position) - _s.Theta); } catch { }
        _s.MusicPlay = a.musicPlay;
        _s.NeedKill = a.mitaNeedKillPlayer;
        _s.TimeMusicSwitch = a.timeMusicSwitch;
        _s.TimeStartDontMove = a.timeStartDontMovePlayer;
        _s.EyesClosedFlag = a.mitaCloseEyes;
        _s.TimeCloseEyes = a.timeCloseEyes;
        try { _s.MitaTheta = ThetaDir(a.mita.forward); } catch { }
        try { _s.GazeTheta = ThetaDir(a.mitaHead.forward); } catch { _s.GazeTheta = _s.MitaTheta; }
        for (int i = 0; i < 29; i++)
        {
            bool up = ShieldUp(a, i);
            if (up && !_upAt.ContainsKey(i)) _upAt[i] = now;
            if (!up) _upAt.Remove(i);
            _s.ShieldUp[i] = up;
            _s.ShieldRisen[i] = up && _upAt.TryGetValue(i, out float at) && now - at >= 0.6f;
        }
        _s.TimeStartAttack = a.timeStartAttack;
        _s.TimeThrowAnim = a.timeAnimationThrowBomb;
        _s.FirstBomb = a.firstBomb;
        bool throwing = _s.TimeThrowAnim > 0f;
        if (throwing && !_throwWas) { _throwFirst = _throwsInPhase == 0; _throwsInPhase++; }
        _throwWas = throwing;
        _s.ThrowAnimIsFirst = _throwFirst;
        _s.BombLandIn = BombLandIn();
    }

    private readonly List<Location20_Bomb> _bombs = new();

    private float BombLandIn()
    {
        float best = -1f;
        for (int i = _bombs.Count - 1; i >= 0; i--)
        {
            var b = _bombs[i];
            if (b == null || !WorldRefs.Alive(b)) { _bombs.RemoveAt(i); continue; }
            float fly;
            try { fly = b.timeAnimationFly; } catch { _bombs.RemoveAt(i); continue; }
            if (fly >= 1f) continue;
            float left = (1f - fly) / 3f;
            if (best < 0f || left < best) best = left;
        }
        return best;
    }

    private void Decide(Location20_Arena a)
    {
        if (!Config.Settings.Enabled.Value) return;
        Fill(a);
        EdgesTick(a);
        if (!AutoOn)
        {
            if (TestKill && _s.PlayPhase && _s.Phase >= 1) { TestKillAxis(a); return; }
            if (HandInputBridge.AxisName == "Horizontal") HandInputBridge.AxisName = null;
            return;
        }
        if (!_s.PlayPhase || _s.Phase < 1)
        {
            if (HandInputBridge.AxisName == "Horizontal") HandInputBridge.AxisName = null;
            return;
        }
        HandInputBridge.EnsureInput();
        HandInputBridge.AxisName = "Horizontal";
        var d = _plan.Decide(_s);
        int axis = ArenaPlanner.Step(d, _s.Theta, _s.Dt);
        if (SeriesHere() && (d.Press || (_s.Phase == 3 && _s.Theta < ArenaPlanner.FallBelow + 4f)))
        {
            HandInputBridge.AxisValue = 0f;
            SeriesStep(a);
            return;
        }
        HandInputBridge.AxisValue = axis;
        if (d.Press) PressLever(a); else _canSwitchSince = -1f;
        if (d.Plan != _decWas)
        {
            _decWas = d.Plan;
            ModLog.Line("AUTO-ARENA", FormattableString.Invariant($"faza {_s.Phase}: {d.Plan}; kąt {_s.Theta:F1} (model {_s.ThetaActual:F1}), oś {axis}{(float.IsNaN(d.Target) ? string.Empty : $", cel {d.Target:F1}")}"));
        }
    }

    private bool SeriesHere()
    {
        if (TestSeries <= 0) return false;
        try { if (!Config.Settings.DevWalkRun.Value) return false; } catch { return false; }
        int ph = _s.Phase;
        return ph >= 1 && ph <= 3 && SeriesDone[ph] < TestSeries;
    }

    private float _seriesAt = -10f;

    private void SeriesStep(Location20_Arena a)
    {
        if (Now - _seriesAt < 1f) return;
        _seriesAt = Now;
        int ph = _s.Phase;
        SeriesDone[ph]++;
        ModLog.Line("ARENA-SERIES", FormattableString.Invariant($"seria testowa: część {ph}, przejście {SeriesDone[ph]} z {TestSeries} bez porażki według gry (kąt {_s.Theta:F1}, porażek w tej części {Deaths[ph]}); powrót części (ResetPhase, tylko tryb testowy)"));
        try { a.ResetPhase(); } catch (Exception ex) { ModLog.Line("ARENA-SERIES", $"ResetPhase nie wyszło: {ex.GetType().Name}"); }
        _plan.Reset();
        if (SeriesDone[ph] >= TestSeries && TestKillAfterSeries && !KillDone[ph])
        {
            TestKill = true;
            ModLog.Line("ARENA-SERIES", $"część {ph}: po serii celowa porażka (automat zatrzymany do pierwszej porażki)");
        }
    }

    private float _testKillAt = -1f;

    private void TestKillAxis(Location20_Arena a)
    {
        if (_testKillAt < 0f) _testKillAt = Now;
        if (Now - _testKillAt > 45f)
        {
            ModLog.Line("ARENA-SERIES", $"faza {_s.Phase}: celowa porażka nie wyszła w 45 s; automat wraca");
            TestKill = false;
            KillDone[Mathf.Clamp(_s.Phase, 0, 3)] = true;
            _testKillAt = -1f;
            return;
        }
        HandInputBridge.EnsureInput();
        HandInputBridge.AxisName = "Horizontal";
        float axis = 0f;
        switch (_s.Phase)
        {
            case 1: axis = 1f; break;
            case 2:
                if (_s.TimeCloseEyes < 0f) axis = ArenaPlanner.Wrap(_s.GazeTheta - _s.Theta) > 0f ? -1f : 1f;
                break;
            case 3: axis = 0f; break;
        }
        HandInputBridge.AxisValue = axis;
    }

    private Interface_KeyHint_Key VisibleLever()
    {
        var a = Ar;
        if (a == null) return null;
        try
        {
            foreach (var h in new[] { a.keyLeftSwitch, a.keyRightSwitch })
                if (h != null && WorldRefs.Alive(h) && h.gameObject.activeInHierarchy && !h.hide) return h;
        }
        catch { }
        return null;
    }

    private float _leverAt = -10f, _canSwitchSince = -1f;

    private void PressLever(Location20_Arena a)
    {
        if (_canSwitchSince < 0f) _canSwitchSince = Now;
        if (Now - _leverAt < 0.5f) return;
        Interface_KeyHint_Key h = null;
        try { h = _s.Phase == 1 ? a.keyLeftSwitch : a.keyRightSwitch; } catch { }
        float block = 0f;
        try { var pm = WorldRefs.PlayerMove; block = pm != null ? pm.timeAnimationAfter : 0f; } catch { }
        if (block > 0f) return;
        _leverAt = Now;
        bool vis = false;
        try { vis = h != null && h.gameObject.activeInHierarchy && !h.hide; } catch { }
        if (Now - _canSwitchSince > 1.5f)
        {
            ModLog.Line("AUTO-ARENA", $"faza {_s.Phase}: naciśnięcie podpowiedzi nie wyszło przez 1,5 s (podpowiedź {(vis ? "widoczna" : "schowana")}); metoda gry PlayerUseSwitch");
            try { a.PlayerUseSwitch(); LeverPresses++; } catch (Exception ex) { ModLog.Line("AUTO-ARENA", $"PlayerUseSwitch: {ex.GetType().Name}"); }
        }
        else
        {
            if (h == null) return;
            try { h.KeyDown(); LeverPresses++; } catch (Exception ex) { ModLog.Line("AUTO-ARENA", $"dźwignia: KeyDown nie wyszło: {ex.GetType().Name}"); return; }
            ModLog.Line("AUTO-ARENA", $"faza {_s.Phase}: automat pociąga dźwignię (KeyDown podpowiedzi gry, podpowiedź {(vis ? "widoczna" : "schowana")})");
        }
        if (!SceneBeats.HasFired("l20.lever." + _s.Phase)) SceneBeats.Once("l20.lever." + _s.Phase, S("a.lever"), maxReturns: 1);
    }

    private void EdgesTick(Location20_Arena a)
    {
        if (_s.PlayPhase && _s.Phase >= 1 && _s.Phase <= 3 && !_phaseStarted[_s.Phase]) PhaseStart(_s.Phase, "pole phase");
        if (!_s.PlayPhase || _s.Phase < 1) return;
        int music = _s.MusicPlay ? 1 : 2;
        if (_s.Phase == 1 && music != _musicWas)
        {
            if (_musicWas != 0 && !AutoOn) ModAudio.Event("arena.muzyka", music == 1 ? "arena.music_on" : "arena.music_off", r => Synth.Tone(r, music == 1 ? 880 : 330, 0.08, Wave.Sine), music == 1 ? 880 : 330, 0f, 0.5f, music == 1 ? "muzyka" : "cisza");
            _musicWas = music;
        }
        int eyes = _s.TimeCloseEyes > 0f ? 1 : 2;
        if (_s.Phase == 2 && eyes != _eyesWas)
        {
            if (_eyesWas != 0) ModAudio.Event("arena.oczy", eyes == 1 ? "arena.eyes_closed" : "arena.eyes_open", r => Synth.Tone(r, eyes == 1 ? 1047 : 392, 0.07, Wave.Triangle), eyes == 1 ? 1047 : 392, 0f, 0.5f, eyes == 1 ? "oczy zamknięte" : "oczy otwarte");
            if (eyes == 1 && _eyesWas == 2 && _minCone < float.MaxValue)
            {
                ModLog.Line("ARENA-MARGIN", FormattableString.Invariant($"faza 2: najmniejszy odstęp od stożka wzroku przy otwartych oczach w tym oknie {_minCone:F1}°"));
                _minCone = float.MaxValue;
            }
            _eyesWas = eyes;
        }
        if (_s.Phase == 2 && eyes == 2)
        {
            bool hidden = false;
            foreach (var i in ArenaPlanner.Phase2Shields) if (_s.ShieldUp[i] && Mathf.Abs(ArenaPlanner.ShieldTheta(i) - _s.ThetaActual) <= 5.4f) hidden = true;
            if (!hidden) _minCone = Mathf.Min(_minCone, ArenaPlanner.AngDist(_s.ThetaActual, _s.GazeTheta) - ArenaPlanner.ConeHalf);
        }
        if (_s.NeedKill && !_needKillWas)
        {
            Spotted++;
            ModLog.Line("ARENA-DEATH", FormattableString.Invariant($"faza {_s.Phase}: zauważony (mitaNeedKillPlayer); kąt {_s.Theta:F1}, wzrok {_s.GazeTheta:F1}, ciało {_s.MitaTheta:F1}; automat {(AutoOn ? "prowadził" : "zatrzymany")}"));
            if (!_spottedSaid) { _spottedSaid = true; SceneBeats.Important("l20.spotted", S("b.spotted"), valid: () => Ar != null && Safe(() => Ar.mitaNeedKillPlayer)); }
        }
        _needKillWas = _s.NeedKill;
    }

    private bool _spottedSaid;

    private int _phaseWas = -99;
    private bool _playWas;
    private float _deathAt = -1f, _resetAt = -1f, _fallAt = -1f, _inArenaAt = -1f;
    private int _deathPhase;

    private readonly bool[] _phaseStarted = new bool[4];

    private void OnPlayPhase(Location20_Arena a, int x) => PhaseStart(x, "PlayPhase");

    private void PhaseStart(int x, string from)
    {
        if (x < 0 || x > 3 || _phaseStarted[x]) return;
        _phaseStarted[x] = true;
        ModLog.Line("ARENA-PHASE", $"faza {x} START ({from}); automat {(AutoOn ? "prowadzi" : "zatrzymany")}{(TestSeries > 0 ? $", seria testowa po {TestSeries}" : string.Empty)}");
        _plan.Reset();
        _throwsInPhase = 0;
        _eyesWas = 0;
        _musicWas = 0;
        _minCone = float.MaxValue;
        _p.Shot("arena-faza" + x);
        switch (x)
        {
            case 0: SceneBeats.Important("l20.phase0", S("b.phase0"), valid: () => PhaseValid(0), maxReturns: 2); break;
            case 1: SceneBeats.Important("l20.phase1", S("b.phase1"), valid: () => PhaseValid(1), maxReturns: 2); AutoSentence(1); break;
            case 2: SceneBeats.Important("l20.phase2", S("b.phase2"), valid: () => PhaseValid(2), maxReturns: 2); AutoSentence(2); break;
            case 3: SceneBeats.Important("l20.phase3", S("b.phase3"), valid: () => PhaseValid(3), maxReturns: 2); AutoSentence(3); break;
        }
    }

    private bool PhaseValid(int x)
    {
        var a = Ar;
        if (a == null) return false;
        return Safe(() => a.phase) <= x && !Safe(() => a.fallPlayer);
    }

    private void AutoSentence(int phase)
    {
        string say;
        if (AutoOn) { say = _autoSaidEver[phase] ? S("a.auto_short") : S("a.auto" + phase + "_first"); _autoSaidEver[phase] = true; }
        else say = S("a.manual" + phase);
        if (say == null) return;
        Speech.Say(say, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
        History.Add(say);
    }

    private void OnDeath(Location20_Arena a)
    {
        int ph = Safe(() => a.phase);
        if (ph < 1 || ph > 3 || Safe(() => a.timeReset) <= 0f)
        {
            ModLog.Line("ARENA-DEATH", FormattableString.Invariant($"PlayerDeath bez skutku w grze (faza {ph}, powrót {Safe(() => a.timeReset):F2} s); bez zdania"));
            return;
        }
        Deaths[ph]++;
        _deathAt = Now;
        _deathPhase = ph;
        bool testKill = TestKill, wasAuto = AutoOn;
        if (TestKill) { TestKill = false; KillDone[ph] = true; _testKillAt = -1f; }
        float th = Safe(() => a.rotateMovePlayer);
        ModLog.Line("ARENA-DEATH", FormattableString.Invariant($"faza {ph}: porażka {Deaths[ph]} (PlayerDeath); kąt {th:F1}; automat {(wasAuto ? "prowadził" : "zatrzymany")}{(testKill ? ", celowa porażka testu; automat wraca" : string.Empty)}"));
        _p.Shot("arena-porazka-f" + ph + "-" + Deaths[ph]);
    }

    private void OnReset(Location20_Arena a)
    {
        _resetAt = Now;
        _plan.Reset();
        _throwsInPhase = 0;
        _bombs.Clear();
        ModLog.Line("ARENA-PHASE", FormattableString.Invariant($"ResetPhase: faza {Safe(() => a.phase)} od początku (kąt {Safe(() => a.rotateMovePlayer):F1})"));
    }

    private void OnSwitch(Location20_Arena a)
    {
        ModLog.Line("ARENA-PHASE", $"PlayerUseSwitch: faza {Safe(() => a.phase)} DONE (dźwignia); porażek w tej części {Deaths[Mathf.Clamp(Safe(() => a.phase), 0, 3)]}");
        _p.Shot("arena-dzwignia-f" + Safe(() => a.phase));
    }

    private void OnThrow(Location20_Arena a)
    {
        try
        {
            foreach (var b in UnityEngine.Object.FindObjectsOfType<Location20_Bomb>())
            {
                if (b == null) continue;
                bool known = false;
                foreach (var k in _bombs) if (k != null && k.Pointer == b.Pointer) { known = true; break; }
                if (known) continue;
                _bombs.Add(b);
                bool atPlayer = false;
                try { atPlayer = b.killPlayer != null; } catch { }
                ModLog.Line("ARENA-BOMB", FormattableString.Invariant($"faza {Safe(() => a.phase)}: rzut, bomba {(atPlayer ? "namierza gracza" : "leci w osłonę")}; kąt gracza {Safe(() => a.rotateMovePlayer):F1}"));
            }
        }
        catch { }
        if (!AutoOn) ModAudio.Event("arena.rzut", "arena.throw", r => Synth.TwoTones(r, 660, 440, 0.05, Wave.Hollow), 550, 0f, 0.5f, "rzut");
    }

    private void OnRecorder(Location20_Arena a)
    {
        bool on = Safe(() => a.musicPlay);
        float ptm = Safe(() => a.playerTimeMove);
        if (!on) ModLog.Line("ARENA-MARGIN", FormattableString.Invariant($"faza {Safe(() => a.phase)}: cisza; {(ptm > 0f ? $"gracz ruszał się jeszcze {0.2f - ptm:F2} s temu (łaska 0,8 s)" : "gracz nie ruszał się w ostatnich 0,2 s")}"));
    }

    private void OnExplosion(Location20_Arena a, Vector3 at)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 29; i++) if (_upBefore[i] && !ShieldUp(a, i)) sb.Append(sb.Length > 0 ? "," : string.Empty).Append(i + 1);
        float th = Safe(() => a.rotateMovePlayer);
        float thAt = ThetaOf(at);
        ModLog.Line("ARENA-BOMB", FormattableString.Invariant($"faza {Safe(() => a.phase)}: wybuch przy kącie {thAt:F1}; gracz {th:F1}; rozbite osłony {(sb.Length > 0 ? sb.ToString() : "żadna")}"));
        if (sb.Length > 0)
        {
            float best = float.MaxValue;
            foreach (var s in sb.ToString().Split(',')) best = Mathf.Min(best, Mathf.Abs(ArenaPlanner.ShieldTheta(int.Parse(s) - 1) - th));
            ModLog.Line("ARENA-MARGIN", FormattableString.Invariant($"faza 3: gracz {best:F2}° od środka rozbitej osłony (ochrona sięga 6,72°)"));
        }
    }

    internal void BeatsTick()
    {
        var q3 = _p.Q3;
        if (!Location20Profile.ActiveT(q3)) return;
        var start = Location20Profile.FindChildPrefix(q3, "Scene1 ", "TriggerStart");
        if (start != null && Location20Profile.Used(start) && _inArenaAt < 0f)
        {
            _inArenaAt = Now;
            ModLog.Line("ARENA-PHASE", "strefa na moście zużyta: przerywnik wejścia");
            SceneBeats.Important("l20.arena_in", S("b.arena_in"), valid: () => Now - _inArenaAt < 60f, maxReturns: 2);
            GameplayGate.MarkHoldAnnounced();
            _p.Shot("arena-wejscie-0");
        }
        if (_inArenaAt > 0f && Now - _inArenaAt > 4f) _p.Shot("arena-wejscie-4");
        if (_inArenaAt > 0f && Now - _inArenaAt > 8.5f) _p.Shot("arena-wejscie-85");
        var a = Ar;
        if (a == null) return;
        if (_deathAt > 0f && Now - _deathAt > 0.2f)
        {
            int ph = _deathPhase;
            int n = Deaths[ph];
            bool covered = CensorView.Covered(_p.Q3 != null ? Location20Profile.Child(_p.Q3, "ArenaGame/PointCenter/PlayerMove/Pixel")?.gameObject : null);
            if (n == 1)
                SceneBeats.Important("l20.death." + ph, S(covered ? "b.death_censor" : "b.death") + " " + S("s.death_back"), valid: () => Deaths[ph] == n);
            else
                SceneBeats.Once("l20.death." + ph + "." + n, S("b.death_short"), maxReturns: 1);
            _deathAt = -1f;
        }
        bool fall = Safe(() => a.fallPlayer);
        if (fall && _fallAt < 0f)
        {
            _fallAt = Now;
            ModLog.Line("ARENA-PHASE", $"faza 3 DONE: zawalenie mostu i upadek (porażek w tej części {Deaths[3]})");
            SceneBeats.Important("l20.fall", S("b.fall"), valid: () => !Location20Profile.ActiveT(_p.Q4), maxReturns: 1, explain: false, preempt: true);
            _p.Shot("arena-upadek-0");
        }
        if (_fallAt > 0f && Now - _fallAt > 1.6f) { SceneBeats.Once("l20.fall_after", S("s.fall_after"), maxReturns: 1); _p.Shot("arena-upadek-2"); }
    }

    internal void LinePrefix(int index)
    {
        if (!Location20Profile.ActiveT(_p.Q3)) return;
        switch (index)
        {
            case 10: _p.Visual("l20.lookback", S("s.look_back"), false); break;
            case 28:
            {
                var knife = Location20Profile.FindChildPrefix(_p.Q3, "Arena", "Main/CenterPanel/Mita/MitaPerson Mita/RightItem/KnifeR");
                bool covered = CensorView.Covered(knife?.gameObject);
                ModLog.Line("L20-VIEW", $"noże: zasłona {CensorView.Describe(knife?.gameObject)}");
                _p.Visual("l20.knives", S(covered ? "b.knives_censor" : "b.knives"), true);
                _p.Shot("arena-noze");
                break;
            }
            case 39: _p.Visual("l20.throw_knives", S("s.throw_knives"), false); break;
            case 43: _p.Visual("l20.recorder", S("s.recorder"), false); break;
            case 45: _p.Visual("l20.recorder_click", S("s.recorder_click"), false); break;
            case 65: _p.Visual("l20.recorder_drop", S("s.recorder_drop"), false); break;
            case 73: _p.Visual("l20.eyes_close", S("s.eyes_close"), false); break;
            case 75: _p.Visual("l20.eyes_open", S("s.eyes_open"), false); break;
            case 86: _p.Visual("l20.take_bomb", S("s.take_bomb"), false); break;
        }
    }
}
#endif
