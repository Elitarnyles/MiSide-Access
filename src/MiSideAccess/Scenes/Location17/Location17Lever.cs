#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.Sound;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location17;

internal sealed class Location17Lever : IMinigame
{
    private readonly Location17Profile _p;

    public Location17Lever(Location17Profile p) { _p = p; }

    public string Id => "dźwignie";
    private static string S(string key) => Location17Strings.Get(key);
    private static float Now => Time.realtimeSinceStartup;

    internal const float PressAt = 3.00f;

    internal const float SmLength = 3.92f;

    internal static readonly float[] CountAt = { 0.672f, 1.76f, 2.701f };

    private static bool _userStopped;

    private static bool Setting
    {
        get { try { return Settings.LeverAutoPull.Value; } catch { return true; } }
    }

    internal static bool Auto => Setting && !_userStopped;

    public string HoldSentence => S(Auto ? "l.hold_auto" : "l.hold_manual");
    public string Controls => S(Auto ? "l.controls_auto" : "l.controls_manual");
    public bool QuietRound => _counting;

    private Location17_DoorLamp _lamp;
    private Interface_KeyHint_Key _hint;
    private Animator _sm;

    internal Location17_DoorLamp Lamp
    {
        get
        {
            if (_lamp != null && WorldRefs.Alive(_lamp)) return _lamp;
            _lamp = _p.O.Comp<Location17_DoorLamp>(Location17Paths.ButtonRoom);
            return _lamp;
        }
    }

    private Interface_KeyHint_Key Hint
    {
        get
        {
            if (_hint != null && WorldRefs.Alive(_hint)) return _hint;
            _hint = _p.O.Comp<Interface_KeyHint_Key>(Location17Paths.HintKey);
            return _hint;
        }
    }

    private Animator SmAnimator
    {
        get
        {
            if (_sm != null && WorldRefs.Alive(_sm)) return _sm;
            _sm = _p.O.Comp<Animator>(Location17Paths.SwitchRight) ?? _p.O.Comp<Animator>(Location17Paths.SwitchRightMoved);
            return _sm;
        }
    }

    internal bool HintVisible
    {
        get { var h = Hint; try { return h != null && h.gameObject.activeInHierarchy && !h.hide; } catch { return false; } }
    }

    private bool _won;

    internal bool Won => _won;

    public bool Active
    {
        get
        {
            if (_won) return false;
            var l = Lamp;
            try { return l != null && l.withMita && _p.O.Exists(Location17Paths.HintKey); } catch { return false; }
        }
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => IsLeverHint(h);

    internal static bool IsLeverHint(Interface_KeyHint_Key h)
    {
        try { return h != null && h.nameKey == "E" && h.indexString == 87 && h.gameObject.name == "3D HintKey"; } catch { return false; }
    }

    internal int Countdowns { get; private set; }
    internal int Successes { get; private set; }
    internal int Losses { get; private set; }
    internal int AutoPresses { get; private set; }
    internal float MaxFrame { get; private set; }

    public void Reset()
    {
        _userStopped = false;
        _lamp = null;
        _hint = null;
        _sm = null;
        _won = false;
        _counting = false;
        Countdowns = Successes = Losses = AutoPresses = 0;
        MaxFrame = 0f;
        _startSaid = false;
    }

    private bool _counting, _pressed, _readySeen, _hintWas, _startSaid;
    private float _t, _readyAt, _countFrameMax;
    private int _tone;
    private bool _resetDone;

    public void OnStart()
    {
        ModLog.Line("LEVER", $"dźwignie z postacią: start ({(Auto ? "automat" : "ręcznie, E na trzy")})");
        if (!_startSaid)
        {
            _startSaid = true;
            string text = S(Auto ? "l.start_auto" : "l.start_manual");
            Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
            History.Add(text);
        }
    }

    public void OnStop()
    {
        _counting = false;
        ModLog.Line("LEVER", $"dźwignie z postacią: koniec ({(_won ? "wygrana według gry" : "przerwane")}); odliczań {Countdowns}, sukcesów {Successes}, porażek {Losses}, naciśnięć automatu {AutoPresses}, najdłuższa klatka w odliczaniu {MaxFrame * 1000f:F0} ms");
    }

    private float CountTime(out bool fromAnim)
    {
        fromAnim = false;
        var a = SmAnimator;
        if (a != null)
        {
            try
            {
                var st = a.GetCurrentAnimatorStateInfo(0);
                if (st.IsName("SM")) { fromAnim = true; return st.normalizedTime * SmLength; }
            }
            catch { }
        }
        return _t;
    }

    public void Tick()
    {
        bool vis = HintVisible;
        float dt = Time.deltaTime;
        if (vis && !_hintWas)
        {
            Countdowns++;
            _counting = true;
            _pressed = false;
            _readySeen = false;
            _readyAt = -1f;
            _resetDone = false;
            _t = 0f;
            _tone = 0;
            _countFrameMax = 0f;
            ModLog.Line("LEVER", $"odliczanie {Countdowns}: start");
        }
        _hintWas = vis;
        if (!_counting) return;
        _t += dt;
        if (_t > 0.05f) { _countFrameMax = Mathf.Max(_countFrameMax, dt); MaxFrame = Mathf.Max(MaxFrame, dt); }
        float t = CountTime(out bool fromAnim);

        if (!Auto && _tone < CountAt.Length && t >= CountAt[_tone])
        {
            double hz = _tone == 2 ? 1175 : 784;
            try { ModAudio.Event("lever.count", "lever.count" + _tone, rate => Synth.Tone(rate, hz, _tone == 2 ? 0.14 : 0.08, Wave.Sine), hz, 0f, 0.5f, silentLog: true); } catch { }
            _tone++;
        }

        if (!_pressed && !vis && _t > 0.2f && t < 3.6f)
        {
            _pressed = true;
            ModLog.Line("LEVER", FormattableString.Invariant($"odliczanie {Countdowns}: prośba o E zniknęła w {t:F2} s (naciśnięcie gracza)"));
        }
        if (Auto && !_pressed && vis && t >= PressAt)
        {
            _pressed = true;
            AutoPresses++;
            try { Hint?.KeyDown(); }
            catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown (dźwignia)", ex); }
            ModLog.Line("LEVER", FormattableString.Invariant($"odliczanie {Countdowns}: automat naciska E w {t:F3} s od startu ({(fromAnim ? "stan SM animatora" : "suma klatek")}; klatka {dt * 1000f:F0} ms)"));
        }

        bool ready = false;
        try { ready = Lamp?.ready ?? false; } catch { }
        if (ready && !_readySeen)
        {
            _readySeen = true;
            _readyAt = _t;
            Successes++;
            ModLog.Line("LEVER", FormattableString.Invariant($"odliczanie {Countdowns}: obie dźwignie naraz według gry (ready) w {t:F2} s; sukces {Successes}"));
        }
        if (_readySeen && !_resetDone && _t - _readyAt >= 0.8f && Settings.AnyDevRun && FullPlayAutopilot.Variant("dzwignie5") && Successes < 5)
        {
            _resetDone = true;
            try { var l = Lamp; l.timeLeftSwitch = 0f; l.timeRightSwitch = 0f; l.ready = false; } catch { }
            ModLog.Line("TEST-RESET", $"dźwignie: sukces {Successes}; ready wyzerowane w trybie testowym, gra odliczy jeszcze raz");
        }
        if (_t >= 5.9f)
        {
            _counting = false;
            bool readyNow = false;
            try { readyNow = Lamp?.ready ?? false; } catch { }
            if (readyNow)
            {
                _won = true;
                ModLog.Line("LEVER", FormattableString.Invariant($"odliczanie {Countdowns}: wygrana według gry; najdłuższa klatka w odliczaniu {_countFrameMax * 1000f:F0} ms"));
            }
            else if (!_readySeen)
            {
                Losses++;
                ModLog.Line("LEVER", FormattableString.Invariant($"odliczanie {Countdowns}: porażka według gry (bez ready; naciśnięcie {_pressed}); najdłuższa klatka {_countFrameMax * 1000f:F0} ms"));
                string text = !Auto ? S(_pressed ? "l.lose_early" : "l.lose_none") : S("l.lose_auto");
                Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
                History.Add(text);
            }
        }
    }

    public string Answer(int n, bool second)
    {
        if (n == 4) return _counting ? S("l.counting") : S("l.waiting");
        if (n == 1) return HoldSentence;
        return null;
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemRead && shift)
        {
            if (!Setting) return S("l.auto_setting_off");
            _userStopped = !_userStopped;
            ModLog.Line("LEVER", $"Shift z Home: automat {(_userStopped ? "zatrzymany przez gracza" : "wznowiony")}");
            return S(_userStopped ? "l.auto_stopped" : "l.auto_resumed");
        }
        return _counting ? null : HoldSentence;
    }

}
#endif
