#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location17;

internal sealed class Location17Kettle : IMinigame
{
    private readonly Location17Profile _p;
    private readonly KettleAim _aim = new();

    public Location17Kettle(Location17Profile p) { _p = p; }

    public string Id => "czajnik";
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    private static string S(string key) => Location17Strings.Get(key);
    private static string F(string key, params object[] a) => Location17Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private static bool _userStopped;

    private static bool Setting
    {
        get { try { return Settings.KettleAuto.Value; } catch { return true; } }
    }

    internal static bool Auto => Setting && !_userStopped;

    private enum Phase { None, Fill, Stir }
    private Phase _phase;

    public string HoldSentence => _phase == Phase.Stir ? S(Auto ? "k.hold_auto_stir" : "k.hold_manual_stir") : S(Auto ? "k.hold_auto_fill" : "k.hold_manual_fill");
    public string Controls => S(Auto ? "k.controls_auto" : "k.controls_manual");
    public bool QuietRound => false;

    private Location17_Coffee _coffee;
    private ObjectAnimationPlayerHold _hold;

    internal Location17_Coffee Coffee
    {
        get
        {
            if (_coffee != null && WorldRefs.Alive(_coffee)) return _coffee;
            _coffee = _p.O.Comp<Location17_Coffee>(Location17Paths.CoffeeRoot);
            return _coffee;
        }
    }

    internal ObjectAnimationPlayerHold Hold
    {
        get
        {
            if (_hold != null && WorldRefs.Alive(_hold)) return _hold;
            _hold = _p.O.Comp<ObjectAnimationPlayerHold>(Location17Paths.HoldSpoon);
            return _hold;
        }
    }

    internal bool FillNow
    {
        get { var c = Coffee; try { return c != null && c.teapotControl && c.timeWater < 3f; } catch { return false; } }
    }

    internal bool StirNow
    {
        get
        {
            var h = Hold;
            var pm = WorldRefs.PlayerMove;
            if (h == null || pm == null) return false;
            try
            {
                if (h.ready || !pm.animationRun) return false;
                var a = pm.scrAnimationNow;
                if (a == null) return false;
                var s = h.scroap;
                bool same = s != null ? a.Pointer == s.Pointer : a.gameObject.Pointer == h.gameObject.Pointer;
                return same && pm.animationLoopRun;
            }
            catch { return false; }
        }
    }

    public bool Active => FillNow || StirNow;

    internal int Hits { get; private set; }

    internal int FillsDone { get; private set; }

    internal float StirSeconds { get; private set; } = -1f;

    internal int ManualSteps { get; private set; }

    internal int Recoveries { get; private set; }

    public void Reset()
    {
        _userStopped = false;
        _coffee = null;
        _hold = null;
        _phase = Phase.None;
        _aim.Reset();
        Hits = 0;
        FillsDone = 0;
        StirSeconds = -1f;
        ManualSteps = 0;
        Recoveries = 0;
        _goWas = false;
        _disturbed = 0;
        _scoped = false;
        _stepFrame = -1;
    }

    private float _t0, _logAt, _lastDown;
    private bool _goWas;
    private int _disturbed, _downs;
    private bool _scoped;
    private int _stepFrame;
    private float _firstGoAt;
    private float _disturbTw = -1f, _disturbAt;
    private bool _disturbGap;

    public void OnStart()
    {
        _t0 = Now;
        _logAt = 0f;
        if (FillNow)
        {
            _phase = Phase.Fill;
            _aim.Reset();
            Hits = 0;
            _goWas = false;
            _disturbed = 0;
            _firstGoAt = -1f;
            _disturbTw = -1f;
            EnsureBridge();
            ModLog.Line("KETTLE", $"napełnianie: start ({(Auto ? "automat" : "ręcznie, strzałki")}); {State()}");
            Say(S(Auto ? "k.fill_auto" : "k.fill_manual"));
        }
        else
        {
            _phase = Phase.Stir;
            _downs = 0;
            _lastDown = -1f;
            ModLog.Line("STIR", $"mieszanie: start ({(Auto ? "automat" : "ręcznie, przytrzymany Enter")})");
            Say(S(Auto ? "k.stir_auto" : "k.stir_manual"));
        }
    }

    public void OnStop()
    {
        if (_phase == Phase.Fill)
        {
            float tw = 0f;
            try { tw = Coffee?.timeWater ?? 0f; } catch { }
            HandInputBridge.AxisName = null;
            HandInputBridge.AxisName2 = null;
            HandInputBridge.ReleaseInput();
            if (tw >= 3f - 0.001f)
            {
                FillsDone++;
                ModLog.Line("KETTLE", FormattableString.Invariant($"napełnianie skończone według gry: timeWater {tw:F2} s, trafień {Hits}, {Now - _t0:F1} s od początku, pierwsze trafienie po {(_firstGoAt < 0f ? -1f : _firstGoAt - _t0):F2} s, szukań po spirali {_aim.Searches}"));
                Say(S("k.full"));
            }
            else ModLog.Line("KETTLE", FormattableString.Invariant($"napełnianie przerwane: timeWater {tw:F2} s"));
        }
        else if (_phase == Phase.Stir)
        {
            bool ready = false;
            float hold = 0f;
            try { var h = Hold; ready = h != null && h.ready; hold = h?.animationTimeHold ?? 0f; } catch { }
            if (ready || hold >= 0.999f)
            {
                StirSeconds = Now - _t0;
                ModLog.Line("STIR", FormattableString.Invariant($"mieszanie skończone według gry po {StirSeconds:F2} s, wywołań AnimationDown {_downs}"));
                Say(S("k.stir_done"));
            }
            else ModLog.Line("STIR", FormattableString.Invariant($"mieszanie przerwane (postęp {hold:F2})"));
        }
        _phase = Phase.None;
    }

    private void EnsureBridge()
    {
        if (!_scoped) _scoped = HandInputBridge.Scope(typeof(Location17_Coffee).GetMethod(nameof(Location17_Coffee.Update)), "czajnik pod kranem (metoda klatki czajnika)");
        HandInputBridge.EnsureInput();
    }

    private static void Say(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
        History.Add(text);
    }

    public void Tick()
    {
        if (_phase == Phase.Fill) FillTick();
        else if (_phase == Phase.Stir) StirTick();
    }

    private string State()
    {
        var c = Coffee;
        if (c == null) return "brak czajnika";
        try
        {
            var src = c.rectWater.position;
            var f = c.waterForTeapot.position;
            var h = c.targetTeapotControl.position;
            return FormattableString.Invariant($"źródło strumienia {src.x:F3};{src.y:F3};{src.z:F3}, otwór {f.x:F3};{f.y:F3};{f.z:F3}, ręka {h.x:F3};{h.z:F3}, woda do środka {c.waterGo}, timeWater {c.timeWater:F2}");
        }
        catch (Exception ex) { return "odczyt: " + ex.GetType().Name; }
    }

    private void FillTick()
    {
        var c = Coffee;
        if (c == null) return;
        Vector3 src, f;
        bool go;
        float tw;
        try { src = c.rectWater.position; f = c.waterForTeapot.position; go = c.waterGo; tw = c.timeWater; }
        catch { return; }
        if (go && !_goWas)
        {
            Hits++;
            if (_firstGoAt < 0f) { _firstGoAt = Now; Say(S("k.water_in")); }
            ModLog.Line("KETTLE", FormattableString.Invariant($"trafienie {Hits}: woda leci do środka po {Now - _t0:F2} s (timeWater {tw:F2})"));
        }
        else if (!go && _goWas && !Auto) Speech.SayVerbatim(S("k.water_out"), "walk-nav");
        _goWas = go;
        if (_disturbTw >= 0f)
        {
            if (!go) _disturbGap = true;
            if (tw >= _disturbTw + 0.25f || tw >= 2.99f)
            {
                Recoveries++;
                ModLog.Line("KETTLE", FormattableString.Invariant($"odzyskanie {Recoveries}: po zakłóceniu woda znów do środka {(_disturbGap ? "po przerwie" : "bez przerwy")}, {Now - _disturbAt:F2} s po zakłóceniu"));
                _disturbTw = -1f;
            }
        }

        if (Settings.AnyDevRun && FullPlayAutopilot.Variant("czajnik5") && _disturbed < 4 && tw >= 0.5f * (_disturbed + 1))
        {
            _disturbed++;
            try
            {
                var rnd = new System.Random(_disturbed * 7919 + (int)(Now * 10f));
                var hp = c.targetTeapotControl.position;
                var np = hp;
                for (int k = 0; k < 30; k++)
                {
                    np = new Vector3(-41.9f + (float)rnd.NextDouble() * 0.4f, hp.y, -105.85f + (float)rnd.NextDouble() * 0.424f);
                    if (new Vector2(np.x - hp.x, np.z - hp.z).magnitude >= 0.08f) break;
                }
                c.targetTeapotControl.position = np;
                _disturbTw = tw;
                _disturbAt = Now;
                _disturbGap = false;
                ModLog.Line("TEST-DISTURB", FormattableString.Invariant($"czajnik: ręka przesunięta z {hp.x:F3};{hp.z:F3} do {np.x:F3};{np.z:F3} (zakłócenie {_disturbed} po {tw:F2} s lania)"));
            }
            catch (Exception ex) { ModLog.Call("czajnik: zakłócenie testowe", ex); }
        }

        if (Auto)
        {
            var (ax, ay) = _aim.Step(src.x, src.z, f.x, f.z, go, Time.deltaTime);
            HandInputBridge.AxisName = "Mouse X";
            HandInputBridge.AxisValue = ax;
            HandInputBridge.AxisName2 = "Mouse Y";
            HandInputBridge.AxisValue2 = ay;
            if (Now - _logAt > 0.5f)
            {
                _logAt = Now;
                float d = new Vector2(src.x + _aim.OffX - f.x, src.z + _aim.OffZ - f.z).magnitude;
                ModLog.Line("KETTLE", FormattableString.Invariant($"automat: błąd {d * 100f:F1} cm, oś {ax:F2};{ay:F2}, woda do środka {go}, timeWater {tw:F2}, szukań {_aim.Searches}"));
            }
            return;
        }

        if (_stepFrame >= 0 && Time.frameCount > _stepFrame)
        {
            HandInputBridge.AxisValue = 0f;
            HandInputBridge.AxisValue2 = 0f;
            _stepFrame = -1;
            Speech.SayVerbatim(OffsetText(), "walk-nav");
        }
        int dx = 0, dz = 0;
        if (Keys.Pressed(KeyCode.RightArrow)) dx = 1;
        else if (Keys.Pressed(KeyCode.LeftArrow)) dx = -1;
        else if (Keys.Pressed(KeyCode.UpArrow)) dz = 1;
        else if (Keys.Pressed(KeyCode.DownArrow)) dz = -1;
        if (dx == 0 && dz == 0) return;
        HandInputBridge.AxisName = "Mouse X";
        HandInputBridge.AxisName2 = "Mouse Y";
        HandInputBridge.AxisValue = dx * KettleAim.MaxAxis;
        HandInputBridge.AxisValue2 = dz * KettleAim.MaxAxis;
        _stepFrame = Time.frameCount;
        ManualSteps++;
        ModLog.Line("KETTLE", $"ręcznie: strzałka {(dx > 0 ? "w prawo" : dx < 0 ? "w lewo" : dz > 0 ? "dalej" : "bliżej")}; {State()}");
    }

    private string OffsetText()
    {
        var c = Coffee;
        if (c == null) return S("k.on_target");
        try
        {
            if (c.waterGo) return S("k.on_target");
            var src = c.rectWater.position;
            var f = c.waterForTeapot.position;
            float ex = src.x - f.x, ez = src.z - f.z;
            var parts = new List<string>();
            if (Mathf.Abs(ex) >= 0.005f) parts.Add($"{Cm(Mathf.Abs(ex))} {S(ex > 0 ? "dir.right" : "dir.left")}");
            if (Mathf.Abs(ez) >= 0.005f) parts.Add($"{Cm(Mathf.Abs(ez))} {S(ez > 0 ? "dir.far" : "dir.near")}");
            if (parts.Count == 0) return S("k.on_target");
            return F("k.offset", string.Join(S("k.and"), parts));
        }
        catch { return S("k.on_target"); }
    }

    private static string Cm(float m)
    {
        int cm = Mathf.Max(1, Mathf.RoundToInt(m * 100f));
        return Localization.Strings.T("unit.cm", cm);
    }

    private void StirTick()
    {
        var h = Hold;
        if (h == null) return;
        bool want = Auto || Keys.Held(Keys.Use);
        if (!want || Now - _lastDown < 0.1f) return;
        _lastDown = Now;
        try { h.AnimationDown(); _downs++; }
        catch (Exception ex) { ModLog.Call("ObjectAnimationPlayerHold.AnimationDown", ex); }
        if (_downs % 10 == 1)
        {
            float p = 0f;
            try { p = h.animationTimeHold; } catch { }
            ModLog.Line("STIR", FormattableString.Invariant($"mieszanie: wywołanie {_downs}, postęp {p:F2}, {Now - _t0:F1} s"));
        }
    }

    public string Answer(int n, bool second)
    {
        if (n == 4 || n == 3)
        {
            if (_phase == Phase.Fill)
            {
                float tw = 0f;
                try { tw = Coffee?.timeWater ?? 0f; } catch { }
                return F("k.progress_fill", Lang.Num(tw.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)), OffsetText());
            }
            if (_phase == Phase.Stir)
            {
                float p = 0f;
                try { p = Hold?.animationTimeHold ?? 0f; } catch { }
                return F("k.progress_stir", Mathf.RoundToInt(Mathf.Clamp01(p) * 100f));
            }
        }
        if (n == 1) return HoldSentence;
        return null;
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemDescribe) return Answer(4, false);
        if (key == Keys.ItemRead && shift)
        {
            if (!Setting) return S("k.auto_setting_off");
            _userStopped = !_userStopped;
            HandInputBridge.AxisValue = 0f;
            HandInputBridge.AxisValue2 = 0f;
            ModLog.Line("KETTLE", $"Shift z Home: automat {(_userStopped ? "zatrzymany przez gracza" : "wznowiony")}");
            return S(_userStopped ? "k.auto_stopped" : "k.auto_resumed");
        }
        return HoldSentence;
    }

}
#endif
