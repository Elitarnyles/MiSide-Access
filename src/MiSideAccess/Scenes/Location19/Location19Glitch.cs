#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location19;

internal sealed partial class Location19Glitch : IMinigame
{
    private readonly Location19Profile _p;
    private static Location19Glitch _inst;

    public Location19Glitch(Location19Profile p) { _p = p; _inst = this; }

    internal const int MaxGame = 4;

    public string Id => "błąd " + _n;
    public bool KeepsWalkFamily => true;
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    private static string T(string key) => GlitchText.Get(key);
    private static string F(string key, params object[] a) => GlitchText.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private int _n;
    private Location19_GlitchGame _gg;
    private readonly Location19_GlitchGame[] _ggs = new Location19_GlitchGame[5];
    private readonly bool[] _ready = new bool[5], _seen = new bool[5], _finishSeen = new bool[5];
    private readonly bool[] _kickSaid = new bool[5], _playSaid = new bool[5], _winSaid = new bool[5];
    private int _kickFrames;
    private bool _kickWas;
    private float _kickAt = -10f;
    private readonly string[] _descPending = new string[5];
    private readonly float[] _playAt = new float[5];

    private bool Playing(int n) => _n == n && !_ready[n] && _gg != null && WorldRefs.Alive(_gg) && Safe(() => _gg.play) && !Safe(() => _gg.finish);

    internal int Kicks { get; private set; }
    internal readonly bool[] AutoUsed = new bool[5];
    internal readonly int[] ManualMoves = new int[5];

    internal bool Ready(int n) => n >= 1 && n <= 4 && _ready[n];
    internal int CurrentGame => _n;
    internal string PhaseName => _gg == null ? "-" : Safe(() => _gg.kickCan) ? "gest" : Safe(() => _gg.play) ? "gra" : Safe(() => _gg.finish) ? "koniec" : "-";

    private static bool Safe(Func<bool> f) { try { return f(); } catch { return false; } }

    public void Reset()
    {
        _n = 0;
        _gg = null;
        for (int i = 0; i < 5; i++)
        {
            _ggs[i] = null; _ready[i] = _seen[i] = _finishSeen[i] = false;
            _kickSaid[i] = _playSaid[i] = _winSaid[i] = false;
            AutoUsed[i] = false; ManualMoves[i] = 0;
            _descPending[i] = null; _playAt[i] = 0f;
        }
        _kickFrames = 0;
        _kickWas = false;
        Kicks = 0;
        ClearDrive();
        _g1 = null; _g2 = null; _g3 = null;
        _snapZ = null; _shots = 0; _lastHits = -1; _sel1 = 0;
        _sel2 = -1; _sel3p = 0; _sel3j = 0;
        _ops.Clear(); _auto = false; _autoTries = 0; _askAt = -10f;
        ResetShooter();
    }

    private Location19_GlitchGame GG(int n)
    {
        if (n < 1 || n > 4) return null;
        var g = _ggs[n];
        if (g != null && WorldRefs.Alive(g)) return g;
        _ggs[n] = null;
        var root = _p.GlitchRoot(n);
        if (root == null) return null;
        try { g = root.GetComponent<Location19_GlitchGame>(); } catch { g = null; }
        _ggs[n] = g;
        return g;
    }

    internal void Watch()
    {
        for (int n = 1; n <= 4; n++)
        {
            if (_ready[n]) continue;
            var gg = GG(n);
            if (gg == null)
            {
                if (_seen[n]) MarkReady(n, "obiekt minigry zniknął po grze");
                continue;
            }
            bool kick = Safe(() => gg.kickCan), play = Safe(() => gg.play), fin = Safe(() => gg.finish);
            if (kick || play || fin) _seen[n] = true;
            if (fin) _finishSeen[n] = true;
            else if (_finishSeen[n] && !play) MarkReady(n, "koniec według gry (finish zgaszone)");
        }
    }

    private void MarkReady(int n, string why)
    {
        if (_ready[n]) return;
        _ready[n] = true;
        ModLog.Line("GLITCH-READY", $"{n}: {why}{(AutoUsed[n] ? " (automat)" : string.Empty)}, ruchów ręcznych {ManualMoves[n]}");
    }

    public bool Active
    {
        get
        {
            for (int n = 1; n <= MaxGame; n++)
            {
                var gg = GG(n);
                if (gg == null) continue;
                try
                {
                    if (!gg.gameObject.activeInHierarchy) continue;
                    bool between = n == _n && !_ready[n] && Now - _kickAt < 4f;
                    if (!(gg.kickCan || gg.play || gg.finish || between)) continue;
                }
                catch { continue; }
                if (n != _n || _gg == null || !WorldRefs.Alive(_gg)) Switch(n, gg);
                return true;
            }
            return false;
        }
    }

    private void Switch(int n, Location19_GlitchGame gg)
    {
        _n = n;
        _gg = gg;
        _g1 = null; _g2 = null; _g3 = null;
        ClearDrive();
        _ops.Clear(); _auto = false; _autoTries = 0;
        if (n == 4) { _plan.Reset(); _autoOn4 = ShooterSetting() && !_autoStopped4; _manualSet = false; }
        ModLog.Line("GLITCH", $"minigra {n}: rama przejęta (gest {Safe(() => gg.kickCan)}, gra {Safe(() => gg.play)}, koniec {Safe(() => gg.finish)})");
    }

    private static bool _patched;
    private Vector3 _feetAtStart;

    public void OnStart()
    {
        EnsurePatches();
        HandInputBridge.EnsureInput();
        HandInputBridge.EnsureNamed();
        HandInputBridge.CtrlGuard = true;
        var f0 = WorldRefs.FeetOrZero;
        _feetAtStart = f0;
        ModLog.Line("GLITCH", FormattableString.Invariant($"minigra {_n}: start modułu (pauza nie gubi stanu: stan z gry); stopy gracza {f0.x:F2};{f0.z:F2}"));
        try
        {
            if (_n == 1 && Safe(() => _gg.play) && G1 != null && G1.indexCaseChangeNow >= 0) { _sel1 = G1.indexCaseChangeNow; ModLog.Line("GAME1", $"po pauzie: trzymany punkt {_sel1 + 1}"); }
            if (_n == 2 && G2 != null && G2.useSphere) ModLog.Line("GAME2", "po pauzie: kula w ręce");
            if (_n == 3 && G3 != null && G3.figureHold != null) ModLog.Line("GAME3", "po pauzie: figura w ręce");
        }
        catch { }
    }

    public void OnStop()
    {
        ClearDrive();
        HandInputBridge.CtrlGuard = false;
        HandInputBridge.ReleaseInput();
        var f1 = WorldRefs.FeetOrZero;
        ModLog.Line("GLITCH", FormattableString.Invariant($"minigra {_n}: koniec modułu; stopy gracza {f1.x:F2};{f1.z:F2} (przesunięcie od startu {new Vector2(f1.x - _feetAtStart.x, f1.z - _feetAtStart.z).magnitude:F2} m)"));
    }

    private static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) return;
        _patched = true;
        try
        {
            HandInputBridge.Scope(typeof(Location19_GlitchGame).GetMethod(nameof(Location19_GlitchGame.Update)), "minigra przy błędzie (metoda klatki ramy)", "glitch");
            HandInputBridge.Scope(typeof(Location19_Game2).GetMethod(nameof(Location19_Game2.Update)), "zagadka z kulą (metoda klatki)", "game2");
            HandInputBridge.Scope(typeof(Location19_Game3).GetMethod(nameof(Location19_Game3.Update)), "zagadka z planetami (metoda klatki)", "game3");
            var bf = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            h.Patch(typeof(Location19_GlitchGame).GetMethod(nameof(Location19_GlitchGame.Update)), prefix: new HarmonyMethod(typeof(Location19Glitch).GetMethod(nameof(GlitchPre), bf)));
            h.Patch(typeof(Location19_Game2).GetMethod(nameof(Location19_Game2.Update)), prefix: new HarmonyMethod(typeof(Location19Glitch).GetMethod(nameof(Game2Pre), bf)));
            h.Patch(typeof(Location19_Game1).GetMethod(nameof(Location19_Game1.Shot)), postfix: new HarmonyMethod(typeof(Location19Glitch).GetMethod(nameof(ShotPost), bf)));
            ModLog.Line("GLITCH", "łatki minigier przy błędach: ruch ręki przed klatką ramy i zagadki z kulą, wynik strzału po Shot");
        }
        catch (Exception ex) { ModLog.Line("GLITCH", $"łatki minigier NIE weszły: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        EnsurePatches4();
    }

    private Func<Vector2?> _goal;
    private Vector2? _sphereGoal;
    private Location19_TriggerClick _click;
    private string _clickWhat;
    private Action _clickAfter;
    private int _clickFrames;
    private float _clickAt;
    private Location19_Game3_Place _place;
    private int _placeFrames;
    private float _placeAt;
    private Action _placeAfter;

    private void ClearDrive()
    {
        _goal = null;
        _sphereGoal = null;
        _click = null;
        _clickAfter = null;
        _place = null;
        _placeAfter = null;
        if (HandInputBridge.MouseTag == "glitch" || HandInputBridge.MouseTag == "game2") { HandInputBridge.MouseX = null; HandInputBridge.MouseY = null; HandInputBridge.MouseTag = null; }
    }

    private static void GlitchPre(Location19_GlitchGame __instance) { try { _inst?.BeforeGlitch(__instance); } catch { } }
    private static void Game2Pre(Location19_Game2 __instance) { try { _inst?.BeforeGame2(__instance); } catch { } }
    private static void ShotPost(Location19_Game1 __instance) { try { _inst?.AfterShot(__instance); } catch (Exception ex) { ModLog.Line("GAME1", $"po strzale: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }

    private static void SetMouse(string tag, float? x, float? z)
    {
        HandInputBridge.MouseTag = tag;
        HandInputBridge.MouseX = x;
        HandInputBridge.MouseY = z;
    }

    private static void ClearMouse(string tag)
    {
        if (HandInputBridge.MouseTag != tag) return;
        HandInputBridge.MouseX = null;
        HandInputBridge.MouseY = null;
    }

    private static Vector2 TipOffset(Location19_GlitchGame gg)
    {
        try
        {
            var c = gg.castHand; var h = gg.handPlayer;
            if (c == null || h == null) return Vector2.zero;
            var d = c.position - h.position;
            return new Vector2(d.x, d.z);
        }
        catch { return Vector2.zero; }
    }

    private static Vector2 Tip(Location19_GlitchGame gg)
    {
        try { var c = gg.castHand; return c != null ? new Vector2(c.position.x, c.position.z) : Vector2.zero; } catch { return Vector2.zero; }
    }

    private void BeforeGlitch(Location19_GlitchGame gg)
    {
        if (gg == null || _gg == null || gg.Pointer != _gg.Pointer) return;
        if (gg.kickCan)
        {
            if (_kickFrames > 0) { SetMouse("glitch", 0f, -0.15f); _kickFrames--; }
            else ClearMouse("glitch");
            return;
        }
        if (_n == 4) { BeforeGlitch4(gg); return; }
        if (!gg.play || _sphereGoal.HasValue) { ClearMouse("glitch"); return; }
        Vector2? goal = null;
        try { goal = _goal?.Invoke(); } catch { goal = null; }
        if (!goal.HasValue || gg.otherUseHand) { ClearMouse("glitch"); return; }
        var off = TipOffset(gg);
        var add = gg.handAddPosition;
        var ph = gg.positionHand;
        float wx = goal.Value.x - off.x - add.x, wz = goal.Value.y - off.y - add.z;
        SetMouse("glitch", wx - ph.x, wz - ph.z);
    }

    private void BeforeGame2(Location19_Game2 g2)
    {
        if (g2 == null || _g2 == null || g2.Pointer != _g2.Pointer || !_sphereGoal.HasValue) { ClearMouse("game2"); return; }
        if (!g2.useSphere) { ClearMouse("game2"); return; }
        var ph = g2.positionHand;
        SetMouse("game2", _sphereGoal.Value.x - ph.x, _sphereGoal.Value.y - ph.z);
    }

    private void Click(Location19_TriggerClick trig, Func<Vector2?> goal, string what, Action after)
    {
        _goal = goal;
        _click = trig;
        _clickWhat = what;
        _clickAfter = after;
        _clickFrames = 0;
        _clickAt = Now;
    }

    private void ClickTick()
    {
        if (_click == null || _gg == null) return;
        if (!WorldRefs.Alive(_click)) { _click = null; return; }
        bool on = false;
        try { var c = _gg.castObject; on = c != null && c.Pointer == _click.gameObject.Pointer; } catch { }
        _clickFrames = on ? _clickFrames + 1 : 0;
        if (_clickFrames >= 2)
        {
            var t = _click;
            string what = _clickWhat;
            var after = _clickAfter;
            _click = null;
            _clickAfter = null;
            try
            {
                HandInputBridge.Manual(() => { t.mouseClick = true; t.eventClickDown.Invoke(); });
                ModLog.Line("GAME" + _n, $"kliknięcie: {what} (gra wskazała element pod palcem przez 2 klatki)");
            }
            catch (Exception ex) { ModLog.Call("Location19_TriggerClick.eventClickDown", ex); }
            try { after?.Invoke(); } catch { }
            return;
        }
        if (Now - _clickAt > 4f)
        {
            var tip = _gg != null ? Tip(_gg) : Vector2.zero;
            ModLog.Line("GAME" + _n, FormattableString.Invariant($"kliknięcie {_clickWhat}: gra nie wskazała elementu w 4 s (palec {tip.x:F3};{tip.y:F3})"));
            _click = null;
            _clickAfter = null;
            if (_auto) AutoFail("palec nie trafił w element");
            else Speech.SayVerbatim(T("reach.fail"), "walk-nav");
        }
    }

    public void Tick()
    {
        if (_gg == null || !WorldRefs.Alive(_gg)) return;
        bool kick = Safe(() => _gg.kickCan), play = Safe(() => _gg.play), fin = Safe(() => _gg.finish);
        if (kick && !_kickSaid[_n])
        {
            _kickSaid[_n] = true;
            ModLog.Line("KICK", $"{_n}: gra czeka na gest (kickCan prawda)");
            var gk = _gg;
            Speech.Say(T("kick"), interrupt: false, context: "puzzle", allowRepeat: true, valid: () => gk != null && WorldRefs.Alive(gk) && Safe(() => gk.kickCan));
            History.Add(T("kick"));
        }
        if (_kickWas && !kick) ModLog.Line("KICK", $"{_n}: kickCan fałsz po geście (gra {play})");
        _kickWas = kick;
        if (play && !_playSaid[_n]) EnterPlay();
        DescTick();
        if (fin && !_winSaid[_n])
        {
            _winSaid[_n] = true;
            _ops.Clear();
            _auto = false;
            ClearDrive();
            ModLog.Line(_n == 4 ? "GAME4-WIN" : "GAME" + _n, _n == 4
                ? $"wygrana według gry (finish): wszystkie statki zniszczone; porażek {Deaths4}, strzałów automatu {AutoShots4}, wygranych serii testowej {SeriesWins4}; automat {(_autoOn4 ? "grał" : "zatrzymany")}"
                : $"wygrana według gry (finish){(AutoUsed[_n] ? ", automat" : string.Empty)}");
            float winAt = Now;
            SceneBeats.Important("l19.g" + _n + ".win", T(_n == 4 ? "g4.win" : "win"), valid: () => Now - winAt < 8f);
        }
        if (!play) return;
        if (_n == 4) { Tick4(); return; }
        ClickTick();
        PlaceTick();
        if (_placeDone != null && Now >= _placeDoneAt) { var pd = _placeDone; _placeDone = null; try { pd(); } catch { } }
        if (_ops.Count > 0) { AutoTick(); return; }
        switch (_n)
        {
            case 1: Game1Tick(); break;
            case 2: Game2Tick(); break;
            case 3: Game3Tick(); break;
        }
    }

    private void EnterPlay()
    {
        _playSaid[_n] = true;
        int n = _n;
        _playAt[n] = Now;
        if (n == 4) { Enter4(); return; }
        string weight = (n switch
        {
            1 => T("g1.weight"),
            2 => F("g2.weight", Read2() ? _c2.P.Count : 9),
            _ => T("g3.weight"),
        }) + " " + T("desc.more");
        ModLog.Line("GAME" + n, $"start gry (play); {StateLine()}");
        SceneBeats.Important("l19.g" + n + ".play", weight, valid: () => Playing(n), maxReturns: 1);
        if (PuzzleMode == AutoMode.Always) { string go = StartAuto("ustawienie PuzzleAutoSolve: zawsze"); if (!string.IsNullOrEmpty(go)) Speech.Say(go, interrupt: false, context: "puzzle", allowRepeat: true, valid: () => Playing(n)); return; }
        string ctl = T("g" + n + ".short") + (PuzzleMode == AutoMode.Never ? string.Empty : " " + T("auto.short"));
        _descPending[n] = Desc(n) + " " + ctl;
    }

    private string Desc(int n) => n switch
    {
        1 => T("g1.desc"),
        2 => F("g2.desc", _n == 2 && Read2() ? _c2.P.Count : 9),
        3 => T("g3.desc"),
        4 => T("g4.desc"),
        _ => null,
    };

    private void DescTick()
    {
        int n = _n;
        if (n < 1 || n > 3) return;
        string d = _descPending[n];
        if (d == null) return;
        if (!Playing(n) || _ops.Count > 0 || _auto || ManualMoves[n] > 0)
        {
            _descPending[n] = null;
            ModLog.Line("GAME" + n, "opis zagadki nie pada sam (gracz już działa albo zagadka się skończyła); jest pod dwoma F1");
            return;
        }
        if (!SceneBeats.IsHeard("l19.g" + n + ".play") && Now - _playAt[n] < 30f) return;
        _descPending[n] = null;
        ModLog.Line("GAME" + n, "opis zagadki po zdaniu wagi wejścia");
        Speech.Say(d, interrupt: false, context: "puzzle", allowRepeat: true, valid: () => Playing(n) && ManualMoves[n] == 0 && !_auto, maxReturns: 1);
        History.Add(d);
    }

    public string HoldSentence => _n switch { 1 => T("g1.hold"), 2 => T("g2.hold"), 3 => T("g3.hold"), 4 => T(_autoOn4 ? "g4.hold" : "g4.hold_off"), _ => T("hold") };

    public string Controls
    {
        get
        {
            bool no = PuzzleMode == AutoMode.Never;
            string c = _n switch
            {
                1 => T(no ? "g1.controls_noauto" : "g1.controls"),
                2 => T(no ? "g2.controls_noauto" : "g2.controls"),
                3 => T(no ? "g3.controls_noauto" : "g3.controls"),
                4 => T(_autoOn4 ? "g4.controls" : "g4.controls_off"),
                _ => T("hold"),
            };
            string d = null;
            try { d = Desc(_n); } catch { }
            return string.IsNullOrEmpty(d) ? c : d + " " + c;
        }
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (_gg == null) return T("hold");
        if (Safe(() => _gg.kickCan))
        {
            if (key != Keys.Use) return T("kick.hold");
            if (_kickFrames > 0) return T("kick.busy");
            _kickFrames = 6;
            _kickAt = Now;
            Kicks++;
            ModLog.Line("KICK", FormattableString.Invariant($"{_n}: Enter: ruch myszą w dół przez 6 klatek (GetMouseY −0,15); kickCan przed {Safe(() => _gg.kickCan)}"));
            return T("kick.go");
        }
        if (Safe(() => _gg.finish)) return T("finish.wait");
        if (!Safe(() => _gg.play)) return T("hold");
        if (_n == 4) return Key4(key, shift);
        if (key == Keys.Use && shift) return AutoKey();
        if (_ops.Count > 0) return T("auto.busy");
        return _n switch
        {
            1 => Key1(key, shift),
            2 => Key2(key, shift),
            3 => Key3(key, shift),
            _ => null,
        };
    }

    public string Answer(int n, bool second)
    {
        if (second) return Controls;
        if (_gg == null) return T("hold");
        if (Safe(() => _gg.kickCan)) return T("kick");
        if (Safe(() => _gg.finish)) return T("finish.wait");
        return _n switch { 1 => State1(), 2 => State2(), 3 => State3(), 4 => State4(), _ => T("hold") };
    }

    private string StateLine()
    {
        try
        {
            switch (_n)
            {
                case 1: Read1(); return "punkty z " + string.Join(" ", _z.Select(z => z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture))) + "; nachylenia " + string.Join(" ", _curve.Select(c => c.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)));
                case 2: Read2(); return FormattableString.Invariant($"przycisków {_c2.P.Count}, kula {_c2.SX:F3};{_c2.SZ:F3}, przy przycisku {_c2.Hold + 1}; ") + string.Join(" ", _c2.P.Select(p => FormattableString.Invariant($"{p.X:F2};{p.Z:F2};r{p.R:F2}")));
                case 3: Read3(); return $"pasuje {_b3.Fits(0)}/{_b3.Fits(1)}/{_b3.Fits(2)}";
                case 4: Read4(); return $"statków {AliveCount}, ścianek {_st.Walls.Count}";
            }
        }
        catch { }
        return "-";
    }

    private Location19_Game1 _g1;
    private readonly float[] _z = new float[ShotBoard.N];
    private readonly float[] _curve = new float[ShotBoard.N];
    private float[] _snapZ;
    private int _shots, _lastHits = -1, _sel1;
    private int _pending1 = -1;
    private float _pending1At;

    private Location19_Game1 G1
    {
        get
        {
            if (_g1 != null && WorldRefs.Alive(_g1)) return _g1;
            try { _g1 = _gg?.objectGame?.GetComponentInChildren<Location19_Game1>(true); } catch { _g1 = null; }
            return _g1;
        }
    }

    private bool Read1()
    {
        var g = G1;
        if (g == null) return false;
        try
        {
            var cs = g.cases;
            var cv = g.shotCurve;
            if (cs == null || cs.Length < ShotBoard.N) return false;
            for (int i = 0; i < ShotBoard.N; i++)
            {
                _z[i] = cs[i].position.z;
                _curve[i] = cv != null && cv.Length > i ? cv[i] : 0f;
            }
            return true;
        }
        catch { return false; }
    }

    private int Held1 { get { try { return G1?.indexCaseChangeNow ?? -1; } catch { return -1; } } }

    private Location19_TriggerClick Trig1(int i)
    {
        try { return G1?.cases[i].GetComponent<Location19_TriggerClick>(); } catch { return null; }
    }

    private Vector2? Point1(int i)
    {
        try { var p = G1.cases[i].position; return new Vector2(p.x, p.z); } catch { return null; }
    }

    private void SetZ1(int i, float worldZ)
    {
        try
        {
            var t = G1.cases[i];
            var lp = t.localPosition;
            float scale = 1f;
            try { if (t.parent != null) scale = Mathf.Max(0.0001f, t.parent.lossyScale.z); } catch { }
            lp.z = Mathf.Clamp(lp.z + (worldZ - t.position.z) / scale, -0.174f, 0.174f);
            t.localPosition = lp;
        }
        catch (Exception ex) { ModLog.Call("Location19_Game1 punkt", ex); }
    }

    private void AfterShot(Location19_Game1 g)
    {
        if (g == null || _g1 == null || g.Pointer != _g1.Pointer || _n != 1) return;
        if (!Read1()) return;
        _snapZ = (float[])_z.Clone();
        var r = ShotBoard.Simulate(_snapZ, _curve);
        _shots++;
        int line = -1;
        try { line = g.lineShot != null ? g.lineShot.positionCount : -1; } catch { }
        ModLog.Line("GAME1", FormattableString.Invariant($"strzał {_shots}: przez punkty {r.Hits} ({string.Join(",", r.Order.Select(o => o + 1))}){(r.Win ? ", wszystkie" : r.Finish ? ", w tarczę" : string.Empty)}; linia gry {line} punktów; z {string.Join(" ", _snapZ.Select(z => z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)))}"));
        if (r.Hits == _lastHits) return;
        _lastHits = r.Hits;
        string say = r.Hits == 0 ? T("g1.shot_none") : r.Hits >= ShotBoard.N ? T("g1.shot_all") : F("g1.shot_some", r.Hits == 1 ? T("g1.points1") : F("g1.pointsN", r.Hits));
        int hits = r.Hits;
        if (_ops.Count == 0) Speech.Say(say, interrupt: false, context: "puzzle", allowRepeat: true, valid: () => _lastHits == hits && Playing(1));
        History.Add(say);
    }

    private string Pos1(int i)
    {
        float d = _z[i] - ShotBoard.GunZ;
        if (MathF.Abs(d) < 0.0025f) return T("g1.pos0");
        return F("g1.pos", GlitchText.Cm(d), T(d > 0 ? "dir.far" : "dir.near"));
    }

    private string Verdict1(int k)
    {
        Read1();
        var v = ShotGuide.Judge(_snapZ, _z, _curve, k);
        switch (v.Kind)
        {
            case ShotGuide.Kind.NoShot: return T("g1.no_shot");
            case ShotGuide.Kind.NotReached: return F("g1.not_reached", v.Other + 1);
            case ShotGuide.Kind.Changed: return F("g1.changed", v.Other + 1);
            case ShotGuide.Kind.Fits:
            {
                A11y.RealTime.SpatialCues.Arrival("l19.fits");
                string s = T("g1.fits");
                if (MathF.Abs(v.Overflow) > 0f) s += " " + F("g1.overflow", k + 1, GlitchText.Cm(v.Overflow), T(v.Overflow > 0 ? "dir.far" : "dir.near"));
                return s;
            }
            default:
            {
                string s = F("g1.off", GlitchText.Cm(v.Diff), T(v.Diff > 0 ? "dir.far" : "dir.near"));
                if (MathF.Abs(v.Overflow) > 0f) s += " " + F("g1.overflow", k + 1, GlitchText.Cm(v.Overflow), T(v.Overflow > 0 ? "dir.far" : "dir.near"));
                return s;
            }
        }
    }

    private void Game1Tick()
    {
        int h = Held1;
        if (_pending1 >= 0 && Now >= _pending1At)
        {
            int k = _pending1;
            _pending1 = -1;
            string v = Verdict1(k);
            ModLog.Line("GAME1", FormattableString.Invariant($"punkt {k + 1} na z {_z[k]:F4}: {v}"));
            Speech.SayVerbatim(v, "walk-nav");
        }
        int dir = 0, sel = 0;
        if (Keys.Pressed(KeyCode.UpArrow)) dir = 1;
        else if (Keys.Pressed(KeyCode.DownArrow)) dir = -1;
        else if (Keys.Pressed(KeyCode.RightArrow)) sel = 1;
        else if (Keys.Pressed(KeyCode.LeftArrow)) sel = -1;
        if (sel != 0) { Speech.SayVerbatim(Select1(_sel1 + sel), "walk-nav"); return; }
        if (dir == 0) return;
        if (h < 0) { Speech.SayVerbatim(T("g1.not_held"), "walk-nav"); return; }
        Read1();
        float step = Keys.ShiftHeld ? 0.02f : 0.005f;
        float want = _z[h] + dir * step;
        float before = _z[h];
        SetZ1(h, want);
        Read1();
        ManualMoves[1]++;
        if (MathF.Abs(_z[h] - before) < 0.0005f) { Speech.SayVerbatim(T("edge"), "walk-nav"); return; }
        ModLog.Line("GAME1", FormattableString.Invariant($"strzałka: punkt {h + 1} z {before:F4} na {_z[h]:F4}"));
        _pending1 = h;
        _pending1At = Now + 0.1f;
    }

    private string Select1(int i)
    {
        Read1();
        if (i < 0) i = ShotBoard.N - 1;
        if (i >= ShotBoard.N) i = 0;
        int h = Held1;
        if (h >= 0 && h != i) Release1(h);
        _sel1 = i;
        int k = i;
        _goal = () => Point1(k);
        return F("g1.select", i + 1, Pos1(i));
    }

    private void Release1(int h)
    {
        var t = Trig1(h);
        if (t == null) return;
        try
        {
            if (_gg.timeStartGame <= 2f || !_gg.play || _gg.finish) return;
            HandInputBridge.Manual(() => { t.eventClickUp.Invoke(); t.mouseClick = false; });
            ModLog.Line("GAME1", $"puszczenie punktu {h + 1} (eventClickUp)");
        }
        catch (Exception ex) { ModLog.Call("Location19_TriggerClick.eventClickUp", ex); }
    }

    private string Key1(KeyCode key, bool shift)
    {
        Read1();
        if (key == Keys.ItemNext) return Select1(_sel1 + 1);
        if (key == Keys.ItemPrev) return Select1(_sel1 - 1);
        if (key == Keys.ItemRead || key == Keys.ItemDescribe) return F("g1.select", _sel1 + 1, Pos1(_sel1)) + (Held1 == _sel1 ? " " + Verdict1(_sel1) : string.Empty);
        if (key != Keys.Use) return null;
        int h = Held1;
        if (h >= 0) { Release1(h); ManualMoves[1]++; return F("g1.drop", h + 1); }
        var trig = Trig1(_sel1);
        if (trig == null) return T("hold");
        int k = _sel1;
        Click(trig, () => Point1(k), "punkt " + (k + 1), () => Speech.SayVerbatim(F("g1.take", k + 1) + " " + Verdict1(k), "walk-nav"));
        ManualMoves[1]++;
        return MinigameHost.Silent;
    }

    private string State1()
    {
        if (!Read1()) return T("hold");
        var parts = new List<string>();
        for (int i = 0; i < ShotBoard.N; i++)
        {
            bool fits = _snapZ != null && ShotGuide.Judge(_snapZ, _z, _curve, i).Kind == ShotGuide.Kind.Fits;
            parts.Add(F("g1.point", i + 1) + ": " + Pos1(i) + (fits ? ", " + T("g3.put_fits") : string.Empty) + (Held1 == i ? T("g1.held_mark") : string.Empty));
        }
        string last = _snapZ == null ? T("g1.no_shot") : _lastHits <= 0 ? T("g1.shot_none") : _lastHits >= ShotBoard.N ? T("g1.shot_all") : F("g1.shot_some", _lastHits == 1 ? T("g1.points1") : F("g1.pointsN", _lastHits));
        return string.Join("; ", parts) + ". " + last;
    }

    private Location19_Game2 _g2;
    private readonly SphereChain _c2 = new();
    private int _sel2 = -1;
    private int _press2 = -1, _press2Hold;
    private float _press2At;
    private int _move2Pending;
    private float _move2At;

    private Location19_Game2 G2
    {
        get
        {
            if (_g2 != null && WorldRefs.Alive(_g2)) return _g2;
            try { _g2 = _gg?.objectGame?.GetComponentInChildren<Location19_Game2>(true); } catch { _g2 = null; }
            return _g2;
        }
    }

    private bool Read2()
    {
        var g = G2;
        if (g == null) return false;
        try
        {
            _c2.P.Clear();
            var pts = g.points;
            if (pts == null) return false;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i];
                var pos = p.point.transform.position;
                _c2.P.Add((pos.x, pos.z, p.distance));
            }
            _c2.Hold = g.indexPointHold;
            var s = g.objectSphere.transform.position;
            _c2.SX = s.x; _c2.SZ = s.z;
            return _c2.P.Count > 0;
        }
        catch { return false; }
    }

    private bool HeldSphere { get { try { return G2 != null && G2.useSphere; } catch { return false; } } }

    private Location19_TriggerClick Trig2(int i)
    {
        try { return i < 0 ? G2.objectSphere.GetComponent<Location19_TriggerClick>() : G2.points[i].point.GetComponent<Location19_TriggerClick>(); } catch { return null; }
    }

    private Vector2? Pos2(int i)
    {
        try
        {
            var p = i < 0 ? G2.objectSphere.transform.position : G2.points[i].point.transform.position;
            return new Vector2(p.x, p.z);
        }
        catch { return null; }
    }

    private string Rel2(float x, float z)
    {
        float dx = x - _c2.SX, dz = z - _c2.SZ;
        if (MathF.Sqrt(dx * dx + dz * dz) < 0.02f) return T("g2.rel0");
        var parts = new List<string>();
        if (MathF.Abs(dz) >= 0.005f) parts.Add(GlitchText.Cm(dz) + " " + T(dz > 0 ? "dir.far" : "dir.near"));
        if (MathF.Abs(dx) >= 0.005f) parts.Add(GlitchText.Cm(dx) + " " + T(dx > 0 ? "dir.right" : "dir.left"));
        return F("g2.rel", string.Join(T("g2.and"), parts));
    }

    private bool Reach2(int i)
    {
        var off = _gg != null ? TipOffset(_gg) : Vector2.zero;
        return _c2.CanReach(i, _c2.SX, _c2.SZ, off.x, off.y, 0f);
    }

    private string Sel2Text()
    {
        Read2();
        if (_sel2 < 0)
        {
            string inC = string.Empty;
            for (int i = 0; i < _c2.P.Count; i++) if (i != _c2.Hold && _c2.InRange(i, _c2.SX, _c2.SZ)) { inC = F("g2.in_circle", i + 1); break; }
            return F("g2.sel_sphere", _c2.Hold + 1, inC);
        }
        var p = _c2.P[_sel2];
        string meta = (_sel2 == _c2.P.Count - 1 ? T("g2.meta") : string.Empty) + (Reach2(_sel2) ? string.Empty : T("g2.out_reach"));
        return F("g2.sel_button", _sel2 + 1, meta, Rel2(p.X, p.Z));
    }

    private void Game2Tick()
    {
        if (_press2 >= 0 && Now - _press2At > 0.7f)
        {
            int i = _press2;
            _press2 = -1;
            Read2();
            string s = _c2.Hold != _press2Hold ? F("g2.link", _c2.Hold + 1) : F("g2.no_link", _c2.Hold + 1);
            ModLog.Line("GAME2", $"naciśnięcie przycisku {i + 1}: kula przy przycisku {_c2.Hold + 1} (przed {_press2Hold + 1})");
            if (_ops.Count == 0) Speech.SayVerbatim(s, "walk-nav");
        }
        if (_move2Pending > 0 && Now >= _move2At)
        {
            _move2Pending = 0;
            Read2();
            string where = string.Empty;
            for (int i = 0; i < _c2.P.Count; i++) if (i != _c2.Hold && _c2.InRange(i, _c2.SX, _c2.SZ)) { where = F("g2.fits", i + 1); A11y.RealTime.SpatialCues.Arrival("l19.fits"); break; }
            bool missed = _sphereGoal.HasValue && new Vector2(_sphereGoal.Value.x - _c2.SX, _sphereGoal.Value.y - _c2.SZ).magnitude > 0.015f;
            var hb = _c2.P[_c2.Hold];
            bool atEdge = missed && SphereChain.Dist(_c2.SX, _c2.SZ, hb.X, hb.Z) >= hb.R - 0.02f;
            int nx = Math.Min(_c2.Hold + 1, _c2.P.Count - 1);
            string s = (atEdge ? T("g2.leash") + " " : string.Empty) + (where.Length > 0 ? where : F("g2.moved_next", nx + 1, Rel2(_c2.P[nx].X, _c2.P[nx].Z)));
            if (missed) _sphereGoal = new Vector2(_c2.SX, _c2.SZ);
            ModLog.Line("GAME2", FormattableString.Invariant($"kula na {_c2.SX:F3};{_c2.SZ:F3}{(atEdge ? " (linka nie puszcza)" : missed ? " (gra przesunęła kulę przy środku przycisku)" : string.Empty)}"));
            Speech.SayVerbatim(s, "walk-nav");
        }
        if (!HeldSphere) return;
        int dx = 0, dz = 0;
        if (Keys.Pressed(KeyCode.UpArrow)) dz = 1;
        else if (Keys.Pressed(KeyCode.DownArrow)) dz = -1;
        else if (Keys.Pressed(KeyCode.RightArrow)) dx = 1;
        else if (Keys.Pressed(KeyCode.LeftArrow)) dx = -1;
        if (dx == 0 && dz == 0) return;
        Read2();
        float step = Keys.ShiftHeld ? 0.10f : 0.02f;
        var from = _sphereGoal ?? new Vector2(_c2.SX, _c2.SZ);
        _sphereGoal = new Vector2(from.x + dx * step, from.y + dz * step);
        ManualMoves[2]++;
        _move2Pending = 1;
        _move2At = Now + 0.45f;
    }

    private string Key2(KeyCode key, bool shift)
    {
        if (!Read2()) return T("hold");
        int n = _c2.P.Count;
        if (key == Keys.ItemNext || key == Keys.ItemPrev)
        {
            if (HeldSphere) return T("g2.take");
            _sel2 += key == Keys.ItemNext ? 1 : -1;
            if (_sel2 >= n) _sel2 = -1;
            if (_sel2 < -1) _sel2 = n - 1;
            int s = _sel2;
            _goal = () => Pos2(s);
            return Sel2Text();
        }
        if (key == Keys.ItemRead || key == Keys.ItemDescribe) return Sel2Text();
        if (key != Keys.Use) return null;
        if (HeldSphere) { Drop2(); ManualMoves[2]++; return F("g2.drop", string.Empty); }
        var trig = Trig2(_sel2);
        if (trig == null) return T("hold");
        int sel = _sel2;
        ManualMoves[2]++;
        if (sel < 0)
        {
            Click(trig, () => Pos2(-1), "kula", () => { _goal = null; Read2(); _sphereGoal = new Vector2(_c2.SX, _c2.SZ); Speech.SayVerbatim(T("g2.take"), "walk-nav"); });
            return MinigameHost.Silent;
        }
        _press2Hold = _c2.Hold;
        Click(trig, () => Pos2(sel), "przycisk " + (sel + 1), () => { try { trig.mouseClick = false; } catch { } _press2 = sel; _press2At = Now; });
        return F("g2.press", sel + 1);
    }

    private void Drop2()
    {
        var g = G2;
        if (g == null) return;
        _sphereGoal = null;
        try
        {
            HandInputBridge.Manual(() => g.TakeSphere(false));
            var t = Trig2(-1);
            if (t != null) t.mouseClick = false;
            Read2();
            ModLog.Line("GAME2", FormattableString.Invariant($"położenie kuli (TakeSphere(false)) na {_c2.SX:F3};{_c2.SZ:F3}, przy przycisku {_c2.Hold + 1}"));
        }
        catch (Exception ex) { ModLog.Call("Location19_Game2.TakeSphere", ex); }
    }

    private string State2()
    {
        if (!Read2()) return T("hold");
        int next = Math.Min(_c2.Hold + 1, _c2.P.Count - 1);
        var p = _c2.P[next];
        string nextTxt = F("g2.next", next + 1, Rel2(p.X, p.Z));
        return F("g2.state", _c2.Hold + 1, _c2.P.Count, HeldSphere ? ", " + Lang.Lower(T("g2.take")).TrimEnd('.') : string.Empty, nextTxt);
    }

    private Location19_Game3 _g3;
    private readonly PlanetSort _b3 = new();
    private readonly Location19_Game3_Figure[,] _fig = new Location19_Game3_Figure[PlanetSort.Planets, PlanetSort.Places];
    private int _sel3p, _sel3j;
    private (int P, int J) _takenFrom = (-1, -1);

    private Location19_Game3 G3
    {
        get
        {
            if (_g3 != null && WorldRefs.Alive(_g3)) return _g3;
            try { _g3 = _gg?.objectGame?.GetComponentInChildren<Location19_Game3>(true); } catch { _g3 = null; }
            return _g3;
        }
    }

    private bool Read3()
    {
        var g = G3;
        if (g == null) return false;
        for (int p = 0; p < PlanetSort.Planets; p++) for (int j = 0; j < PlanetSort.Places; j++) { _b3.T[p, j] = -1; _fig[p, j] = null; }
        try
        {
            foreach (var f in g.GetComponentsInChildren<Location19_Game3_Figure>(true))
            {
                if (f == null || !f.gameObject.activeInHierarchy) continue;
                int p = f.planet, j = f.indexPlace;
                if (p < 0 || p >= PlanetSort.Planets || j < 0 || j >= PlanetSort.Places) continue;
                if (HeldFigure != null && f.gameObject.Pointer == HeldFigure.Pointer) continue;
                _b3.T[p, j] = f.figure;
                _fig[p, j] = f;
            }
            return true;
        }
        catch { return false; }
    }

    private GameObject HeldFigure { get { try { return G3?.figureHold; } catch { return null; } } }

    private int HeldShape { get { try { return HeldFigure?.GetComponent<Location19_Game3_Figure>()?.figure ?? -1; } catch { return -1; } } }

    private Location19_Game3_Place Place3(int p, int j)
    {
        try { return G3.planets[p].triggersPlace[j].GetComponent<Location19_Game3_Place>(); } catch { return null; }
    }

    private Vector2? PlacePos3(int p, int j)
    {
        try { var q = G3.planets[p].triggersPlace[j].transform.position; return new Vector2(q.x, q.z); } catch { return null; }
    }

    private Vector2? FigPos3(int p, int j)
    {
        try { var f = _fig[p, j]; if (f == null) return PlacePos3(p, j); var q = f.transform.position; return new Vector2(q.x, q.z); } catch { return null; }
    }

    private static string Planet(int p) => T("g3.planet" + p);
    private static string Shape(int s) => s < 0 ? T("g3.empty") : T("g3.shape" + s);

    private string Sel3Text()
    {
        Read3();
        int s = _b3.T[_sel3p, _sel3j];
        bool held = HeldFigure != null && _takenFrom == (_sel3p, _sel3j);
        string shape = held ? Shape(HeldShape) + T("g3.held_mark") : Shape(s);
        string fits = !held && s == _sel3p ? T("g3.fits_mark") : string.Empty;
        return WalkCap(F("g3.place", Planet(_sel3p), _sel3j + 1, shape, fits));
    }

    private static string WalkCap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

    private void Game3Tick()
    {
        int dp = 0, dj = 0;
        if (Keys.Pressed(KeyCode.RightArrow)) dp = 1;
        else if (Keys.Pressed(KeyCode.LeftArrow)) dp = -1;
        else if (Keys.Pressed(KeyCode.UpArrow)) dj = 1;
        else if (Keys.Pressed(KeyCode.DownArrow)) dj = -1;
        if (dp == 0 && dj == 0) return;
        _sel3p = (_sel3p + dp + PlanetSort.Planets) % PlanetSort.Planets;
        _sel3j = (_sel3j + dj + PlanetSort.Places) % PlanetSort.Places;
        int p = _sel3p, j = _sel3j;
        _goal = HeldFigure != null ? () => PlacePos3(p, j) : () => FigPos3(p, j);
        Speech.SayVerbatim(Sel3Text(), "walk-nav");
    }

    private string Key3(KeyCode key, bool shift)
    {
        if (!Read3()) return T("hold");
        if (key == Keys.ItemNext || key == Keys.ItemPrev)
        {
            int start = _sel3p * PlanetSort.Places + _sel3j;
            int total = PlanetSort.Planets * PlanetSort.Places;
            for (int s = 1; s <= total; s++)
            {
                int idx = ((start + (key == Keys.ItemNext ? s : -s)) % total + total) % total;
                int p = idx / PlanetSort.Places, j = idx % PlanetSort.Places;
                int sh = _b3.T[p, j];
                if (sh >= 0 && sh != p)
                {
                    _sel3p = p; _sel3j = j;
                    int pp = p, jj = j;
                    _goal = HeldFigure != null ? () => PlacePos3(pp, jj) : () => FigPos3(pp, jj);
                    return Sel3Text();
                }
            }
            return T("g3.none_bad");
        }
        if (key == Keys.ItemRead || key == Keys.ItemDescribe) return Sel3Text();
        if (key != Keys.Use) return null;
        ManualMoves[3]++;
        int sp = _sel3p, sj = _sel3j;
        if (HeldFigure != null) { Put3(sp, sj, null); return MinigameHost.Silent; }
        var f = _fig[sp, sj];
        if (f == null) return Sel3Text();
        Take3(sp, sj, () => Speech.SayVerbatim(F("g3.take", Shape(HeldShape)), "walk-nav"));
        return MinigameHost.Silent;
    }

    private void Take3(int p, int j, Action after)
    {
        var f = _fig[p, j];
        Location19_TriggerClick trig = null;
        try { trig = f?.GetComponent<Location19_TriggerClick>(); } catch { }
        if (trig == null) { if (_auto) AutoFail("brak figury"); return; }
        _takenFrom = (p, j);
        Click(trig, () => FigPos3(p, j), FormattableString.Invariant($"figura {p}/{j}"), () =>
        {
            try { trig.mouseClick = false; } catch { }
            int pp = p, jj = j;
            _goal = () => PlacePos3(pp, jj);
            after?.Invoke();
        });
    }

    private void Put3(int p, int j, Action after)
    {
        var place = Place3(p, j);
        if (place == null) return;
        _goal = () => PlacePos3(p, j);
        _place = place;
        _placeFrames = 0;
        _placeAt = Now;
        int heldShape = HeldShape;
        var from = _takenFrom;
        _placeAfter = () =>
        {
            Read3();
            int now = _b3.T[p, j];
            string s;
            if (from == (p, j)) s = T("g3.back");
            else
            {
                s = WalkCap(F("g3.put", Shape(heldShape), j + 1, now == p ? T("g3.put_fits") : T("g3.put_not")));
                if (from.P >= 0 && from.J >= 0 && _b3.T[from.P, from.J] >= 0) s += F("g3.swap", WalkCap(Shape(_b3.T[from.P, from.J])), Planet(from.P));
            }
            ModLog.Line("GAME3", $"położenie na {p}/{j} (z {from.P}/{from.J}); pasuje {_b3.Fits(0)}/{_b3.Fits(1)}/{_b3.Fits(2)}");
            _takenFrom = (-1, -1);
            if (_ops.Count == 0) Speech.SayVerbatim(s, "walk-nav");
            after?.Invoke();
        };
    }

    private void PlaceTick()
    {
        if (_place == null || G3 == null) return;
        bool on = false;
        try { var c = G3.placeChangeNow; on = c != null && c.Pointer == _place.Pointer; } catch { }
        _placeFrames = on ? _placeFrames + 1 : 0;
        if (_placeFrames >= 2)
        {
            _place = null;
            HandInputBridge.NamedUp("game3");
            ModLog.Line("GAME3", "puszczenie „MouseClick” nad miejscem, które gra wskazała przez 2 klatki");
            var after = _placeAfter;
            _placeAfter = null;
            _placeDoneAt = Now + 0.35f;
            _placeDone = after;
            return;
        }
        if (Now - _placeAt > 5f)
        {
            ModLog.Line("GAME3", "położenie: gra nie wskazała miejsca w 5 s");
            _place = null;
            _placeAfter = null;
            if (_auto) AutoFail("palec nie trafił w miejsce");
            else Speech.SayVerbatim(T("reach.fail"), "walk-nav");
        }
    }

    private Action _placeDone;
    private float _placeDoneAt;

    private string State3()
    {
        if (!Read3()) return T("hold");
        string held = HeldFigure != null ? F("g3.state_held", Shape(HeldShape)) : string.Empty;
        return F("g3.state", _b3.Fits(0), _b3.Fits(1), _b3.Fits(2), held);
    }

    internal int TestHeldPoint => Held1;
    internal bool TestHeldSphere => HeldSphere;
    internal bool TestHeldFigure => HeldFigure != null;
    internal int TestShots => _shots;
    internal bool TestAutoBusy => _ops.Count > 0;

    internal (float Dx, float Dz, bool InNext, int Next, int Hold) TestBallToNext()
    {
        if (!Read2() || _c2.P.Count == 0) return (0f, 0f, false, -1, -1);
        int nx = Math.Min(_c2.Hold + 1, _c2.P.Count - 1);
        var p = _c2.P[nx];
        return (p.X - _c2.SX, p.Z - _c2.SZ, nx != _c2.Hold && _c2.InRange(nx, _c2.SX, _c2.SZ), nx, _c2.Hold);
    }

    internal int TestSel2 => _sel2;
    internal (int P, int J) TestSel3 => (_sel3p, _sel3j);
    internal bool TestSolved3 { get { return Read3() && _b3.Solved(); } }

    internal (int P, int J)? TestBadPlaceForHeld()
    {
        if (!Read3()) return null;
        int s = HeldShape;
        if (s < 0) return null;
        for (int j = 0; j < PlanetSort.Places; j++)
            if (_b3.T[s, j] >= 0 && _b3.T[s, j] != s) return (s, j);
        return null;
    }

    internal bool TestSelectBadPlace()
    {
        if (!Read3()) return false;
        int s = HeldShape;
        if (s < 0) return false;
        for (int j = 0; j < PlanetSort.Places; j++)
        {
            if (_b3.T[s, j] < 0 || _b3.T[s, j] == s) continue;
            _sel3p = s; _sel3j = j;
            int jj = j;
            _goal = () => PlacePos3(s, jj);
            ModLog.Line("GAME3", $"test: wybór miejsca {s}/{j} (tam {Shape(_b3.T[s, j])})");
            return true;
        }
        return false;
    }

    internal enum AutoMode { OnDemand, Always, Never }

    internal static AutoMode PuzzleMode
    {
        get
        {
            if (TestAlways) return AutoMode.Always;
            string v;
            try { v = Config.Settings.PuzzleAutoSolve?.Value ?? string.Empty; } catch { v = string.Empty; }
            v = v.Trim().ToLowerInvariant().Replace('ż', 'z').Replace('ą', 'a');
            if (v is "zawsze" or "always") return AutoMode.Always;
            if (v is "nigdy" or "never" or "wylaczony" or "off") return AutoMode.Never;
            return AutoMode.OnDemand;
        }
    }

    internal static bool TestAlways { get; set; }

    private readonly Queue<(string Name, Func<bool> Start, Func<bool> Done)> _ops = new();
    private bool _auto;
    private int _autoTries;
    private float _askAt = -10f, _opAt;
    private bool _opStarted;

    private string AutoKey()
    {
        if (PuzzleMode == AutoMode.Never) return T("auto.off");
        if (_ops.Count > 0) return T("auto.busy");
        if (Now - _askAt > 10f) { _askAt = Now; ModLog.Line("GAME" + _n, "Shift z Enterem: pytanie o automat"); return T("auto.ask"); }
        _askAt = -10f;
        return StartAuto("Shift z Enterem, potwierdzone");
    }

    private string StartAuto(string why)
    {
        _ops.Clear();
        ClearDrive();
        bool ok = _n switch { 1 => Plan1(), 2 => Plan2(), 3 => Plan3(), _ => false };
        if (!ok) { ModLog.Line("GAME" + _n, $"automat: brak planu ({why})"); return T("auto.fail"); }
        _auto = true;
        _autoTries++;
        AutoUsed[_n] = true;
        _opStarted = false;
        _opAt = Now;
        ModLog.Line("GAME" + _n, $"automat rusza ({why}), próba {_autoTries}: kroków {_ops.Count}");
        return T("auto.go");
    }

    private void AutoFail(string why)
    {
        ModLog.Line("GAME" + _n, $"automat: krok nie wyszedł ({why}), próba {_autoTries}");
        _ops.Clear();
        ClearDrive();
        if (_autoTries < 3) { StartAuto("ponowienie po: " + why); return; }
        _auto = false;
        Speech.SayVerbatim(T("auto.fail"), "walk-nav");
    }

    private void AutoTick()
    {
        var (name, start, done) = _ops.Peek();
        if (!_opStarted)
        {
            _opStarted = true;
            _opAt = Now;
            bool ok;
            try { ok = start(); } catch (Exception ex) { ModLog.Line("GAME" + _n, $"automat {name}: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); ok = false; }
            if (!ok) { AutoFail(name); return; }
            return;
        }
        bool d;
        try { d = done(); } catch { d = false; }
        if (d)
        {
            _ops.Dequeue();
            _opStarted = false;
            if (_ops.Count == 0) { _auto = false; ModLog.Line("GAME" + _n, "automat: koniec kroków"); }
            return;
        }
        if (Now - _opAt > 12f) AutoFail(name + ": przekroczony czas");
    }

    private bool Plan1()
    {
        if (!Read1()) return false;
        var target = ShotBoard.Solve((float[])_curve.Clone());
        if (target == null) return false;
        int h = Held1;
        if (h >= 0) Release1(h);
        int shotsAt = _shots;
        for (int i = 0; i < ShotBoard.N; i++)
        {
            int k = i;
            float tz = target[i];
            if (MathF.Abs(_z[i] - tz) < 0.0008f) continue;
            _ops.Enqueue(("chwyt punktu " + (k + 1), () =>
            {
                var trig = Trig1(k);
                if (trig == null) return false;
                Click(trig, () => Point1(k), "punkt " + (k + 1) + " (automat)", null);
                return true;
            }, () => Held1 == k));
            _ops.Enqueue(("ustawienie punktu " + (k + 1), () => { SetZ1(k, tz); return true; }, () => { Read1(); return MathF.Abs(_z[k] - tz) < 0.001f || Now - _opAt > 0.3f; }));
            _ops.Enqueue(("puszczenie punktu " + (k + 1), () => true, () => { if (Held1 >= 0) Release1(Held1); return Held1 < 0; }));
        }
        ModLog.Line("GAME1", "automat: plan " + string.Join(" ", target.Select(z => z.ToString("F4", System.Globalization.CultureInfo.InvariantCulture))));
        _ops.Enqueue(("czekanie na strzał", () => { _autoShots = _shots; return true; }, () =>
        {
            if (Safe(() => _gg.finish)) return true;
            if (_shots >= _autoShots + 2) { AutoFail("dwa strzały bez wygranej"); return false; }
            return false;
        }));
        return true;
    }

    private int _autoShots;

    private bool Plan2()
    {
        if (!Read2()) return false;
        if (HeldSphere) Drop2();
        int n = _c2.P.Count;
        for (int next = _c2.Hold + 1; next < n; next++)
        {
            int nx = next;
            _ops.Enqueue(("plan kroku do przycisku " + (nx + 1), () => true, () => true));
            _ops.Enqueue(("weź kulę", () =>
            {
                Read2();
                if (_c2.Hold >= nx) return true;
                var trig = Trig2(-1);
                if (trig == null) return false;
                Click(trig, () => Pos2(-1), "kula (automat)", null);
                return true;
            }, () => HeldSphere || _c2.Hold >= nx));
            _ops.Enqueue(("zanieś kulę", () =>
            {
                Read2();
                if (_c2.Hold >= nx) return true;
                var off = _gg != null ? TipOffset(_gg) : Vector2.zero;
                var drop = _c2.PlanDrop(nx, off.x, off.y);
                if (!drop.HasValue) { ModLog.Line("GAME2", $"automat: brak miejsca na kulę dla przycisku {nx + 1}"); return false; }
                _sphereGoal = new Vector2(drop.Value.X, drop.Value.Z);
                ModLog.Line("GAME2", FormattableString.Invariant($"automat: kula do {drop.Value.X:F3};{drop.Value.Z:F3} (krąg przycisku {nx + 1})"));
                return true;
            }, () =>
            {
                Read2();
                if (_c2.Hold >= nx) return true;
                return _sphereGoal.HasValue && new Vector2(_c2.SX - _sphereGoal.Value.x, _c2.SZ - _sphereGoal.Value.y).magnitude < 0.006f || Now - _opAt > 2.5f;
            }));
            _ops.Enqueue(("połóż kulę", () => { if (HeldSphere) Drop2(); return true; }, () => !HeldSphere));
            _ops.Enqueue(("naciśnij przycisk " + (nx + 1), () =>
            {
                Read2();
                if (_c2.Hold >= nx && nx < n - 1) return true;
                var trig = Trig2(nx);
                if (trig == null) return false;
                _press2Hold = _c2.Hold;
                Click(trig, () => Pos2(nx), "przycisk " + (nx + 1) + " (automat)", () => { try { trig.mouseClick = false; } catch { } });
                return true;
            }, () =>
            {
                Read2();
                if (Safe(() => _gg.finish) || Safe(() => G2.finish)) return true;
                return _c2.Hold >= nx && _click == null && Now - _opAt > 0.8f;
            }));
        }
        return true;
    }

    private bool Plan3()
    {
        if (!Read3()) return false;
        if (_b3.Solved()) return false;
        var plan = _b3.Plan();
        ModLog.Line("GAME3", $"automat: plan {plan.Count} zamian");
        foreach (var (from, to) in plan)
        {
            var f = from; var t = to;
            bool placed = false;
            _ops.Enqueue(($"weź figurę {f.P}/{f.J}", () => { Read3(); Take3(f.P, f.J, null); return true; }, () => HeldFigure != null));
            _ops.Enqueue(($"połóż na {t.P}/{t.J}", () => { placed = false; Put3(t.P, t.J, () => placed = true); return true; }, () => placed || (_placeDone == null && _place == null && HeldFigure == null && Now - _opAt > 0.6f)));
        }
        return true;
    }
}
#endif
