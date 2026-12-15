#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.Sound;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location7;

internal sealed class Location7Dance : IMinigame
{
    private readonly Location7Profile _p;

    public Location7Dance(Location7Profile p) { _p = p; }

    public string Id => "taniec";
    private static string S(string key) => Location7Strings.Get(key);
    private static float Now => Time.realtimeSinceStartup;

    private static Location7Hammer.Mode Setting => TestAlways ? Location7Hammer.Mode.Always : Location7Hammer.ModeOf(Settings.DanceAutoPlay);

    internal static bool TestAlways { get; set; }

    private static bool _requested, _userStopped;
    private static float _askAt = -10f;

    internal static bool Auto => Setting != Location7Hammer.Mode.Never && (Setting == Location7Hammer.Mode.Always || _requested) && !_userStopped;

    private static float LeadSeconds
    {
        get { int ms = 400; try { ms = Settings.DanceCueLead.Value; } catch { } return Mathf.Clamp(ms, 100, 1500) / 1000f; }
    }

    private static float Latency
    {
        get { int ms = ModAudio.LatencyMs; return ms <= 0 ? 0.085f : Mathf.Clamp(ms, 0, 150) / 1000f; }
    }

    private sealed class Ball { public bool Cued, Hit, Passed, Seen; public float CueLeft; }

    private static Location7_GameDance _d;
    private static bool _patched, _playerTurn, _mitaTurn;
    private static float _center = -1f, _passMove = 1f;
    private static readonly Dictionary<IntPtr, Ball> _balls = new();
    private static int _notes, _hits, _passes, _cues, _autoPresses, _songs;
    private static float _cueMin = 9f, _cueMax = -9f;
    private static float _mid = -1f, _offSum;
    private static int _offCount;
    private static bool _autoPressing;
    private bool _introSaid;
    private static bool _playerWas, _mitaWas;

    internal static int Songs => _songs;
    internal static bool PlayerTurn => _playerTurn;
    internal static int AutoPresses => _autoPresses;

    private bool On
    {
        get
        {
            var d = _p.Dance;
            try { return d != null && d.gameObject.activeInHierarchy && d.enabled; } catch { return false; }
        }
    }

    public bool Active
    {
        get
        {
            if (!On) return false;
            var d = _p.Dance;
            if (_d == null || _d.Pointer != d.Pointer) { _d = d; EnsurePatches(); }
            bool playing = false;
            try { playing = d.playMusic; } catch { }
            return GameplayGate.Mode != GameplayMode.Walk || playing;
        }
    }

    public string HoldSentence => S("dn.hold");
    public string Controls => S(Auto ? "dn.controls_auto" : Setting == Location7Hammer.Mode.Never ? "dn.controls_never" : "dn.controls_manual");
    public bool QuietRound => _playerTurn;

    public bool OwnsKeyHint(Interface_KeyHint_Key k)
    {
        try { return _playerTurn && k != null && (k.indexString == 74 || k.indexString == 75 || k.indexString == 76) && (k.nameKey == "A" || k.nameKey == "S" || k.nameKey == "D"); } catch { return false; }
    }

    public void Reset()
    {
        _requested = _userStopped = false;
        _askAt = -10f;
        _d = null;
        _introSaid = false;
        _playerWas = _mitaWas = false;
        _playerTurn = _mitaTurn = false;
        _balls.Clear();
        _songs = _autoPresses = 0;
        MitaSongs = 0;
    }

    public void OnStart()
    {
        ModLog.Line("DANCE", FormattableString.Invariant($"mata: start ({(Auto ? "automat" : "na słuch")}; ustawienie DanceAutoPlay: {Setting}; wyprzedzenie zapowiedzi {LeadSeconds * 1000f:F0} ms plus dźwięk {Latency * 1000f:F0} ms)"));
        if (!_introSaid) { _introSaid = true; Say(S(Auto ? "dn.intro_auto" : Setting == Location7Hammer.Mode.Never ? "dn.intro_never" : "dn.intro_manual")); }
    }

    public void OnStop()
    {
        _playerTurn = _mitaTurn = false;
        ModLog.Line("DANCE", $"mata: koniec; utworów gracza {_songs}, naciśnięć automatu {_autoPresses}");
    }

    private static void Say(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
        History.Add(text);
    }

    public void Tick() { }

    internal static int MitaSongs { get; private set; }

    internal static bool PlayerStarting { get; private set; }
    internal static bool MitaTurn => _mitaTurn;

    private static void Ends(Location7_GameDance d, bool player, bool mita)
    {
        if (_playerWas && !player)
        {
            int sp = -1, sm = -1;
            try { sp = d.scorePlayer; sm = d.scoreMita; } catch { }
            string text = Location7Strings.F("dn.result", Math.Max(0, sp), Math.Max(0, sm), _hits, _notes);
            int leadMs = (int)Math.Round(LeadSeconds * 1000f);
            if (DanceAutoCore.Advice(_offSum, _offCount, leadMs, out int meanMs, out int suggest))
            {
                string adv = Math.Abs(meanMs) < 25 ? S("dn.timing_ok")
                    : Location7Strings.F(meanMs < 0 ? "dn.timing_early" : "dn.timing_late", Math.Abs(meanMs), suggest);
                text += " " + adv;
                ModLog.Line("DANCE-TIMING", FormattableString.Invariant($"utwór gracza {_songs}: naciśnięć gracza przy kulach {_offCount}, średnio {meanMs} ms od środka okna; DanceCueLead {leadMs}, pasowałoby {suggest}"));
            }
            ModLog.Line("DANCE-RESULT", FormattableString.Invariant($"utwór gracza {_songs}: wynik gracza {sp}, postaci {sm}; kul {_notes}, trafionych {_hits}, ominiętych {_passes}; zapowiedzi {_cues} ({(_cues > 0 ? FormattableString.Invariant($"od {_cueMin * 1000f:F0} do {_cueMax * 1000f:F0} ms przed środkiem okna") : "brak")}; {(Auto ? "cicho, automat" : "na słuch")}); naciśnięć automatu {_autoPresses}"));
            Say(text);
        }
        if (_mitaWas && !mita)
        {
            MitaSongs++;
            int sm = -1;
            try { sm = d.scoreMita; } catch { }
            ModLog.Line("DANCE-RESULT", $"utwór postaci: wynik {sm}");
            if (sm >= 0) Say(Location7Strings.F("dn.mita_score", sm));
        }
        _playerWas = player; _mitaWas = mita;
    }

    public string Answer(int n, bool second)
    {
        var d = _d;
        if (n == 1 && !second && d != null)
        {
            try { if (_playerTurn || _mitaTurn) return Location7Strings.F("dn.score_now", Math.Max(0, d.scorePlayer), Math.Max(0, d.scoreMita)); } catch { }
        }
        if (n == 1) return Controls;
        return null;
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.Use && shift)
        {
            if (Setting == Location7Hammer.Mode.Never) return S("dn.auto_never");
            if (Auto) return S("dn.auto_on");
            if (_userStopped) { _userStopped = false; ModLog.Line("DANCE", "Shift z Enterem: automat wznowiony"); return S("dn.auto_on"); }
            if (Now - _askAt > 10f) { _askAt = Now; ModLog.Line("DANCE", "Shift z Enterem: pytanie o automat (10 s)"); return S("dn.ask"); }
            _askAt = -10f;
            _requested = true;
            ModLog.Line("DANCE", "Shift z Enterem dwa razy: automat gra w tym i w następnych utworach");
            return S("dn.auto_on");
        }
        if (key == Keys.ItemRead && shift)
        {
            if (Setting == Location7Hammer.Mode.Never) return S("dn.auto_never");
            if (!Auto && !_userStopped) return S("dn.auto_off");
            _userStopped = !_userStopped;
            ModLog.Line("DANCE", $"Shift z Home: automat {(_userStopped ? "zatrzymany" : "wznowiony")}");
            return S(_userStopped ? "dn.auto_off" : "dn.auto_on");
        }
        return HoldSentence;
    }

    private static void EnsurePatches()
    {
        if (_patched) return;
        var hy = HandInputBridge.Harmony;
        if (hy == null) { ModLog.Line("DANCE", "brak Harmony: zapowiedzi i automat nie wejdą"); return; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        try
        {
            hy.Patch(typeof(Location7_GameDance).GetMethod("Update"), postfix: new HarmonyMethod(typeof(Location7Dance).GetMethod(nameof(Post), flags)));
            ModLog.Line("DANCE", "łatka na Location7_GameDance.Update weszła (postfiks)");
        }
        catch (Exception ex) { ModLog.Line("DANCE", $"łatka na Location7_GameDance.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try
        {
            hy.Patch(typeof(Location7_GameDance).GetMethod("ButtonSide"), prefix: new HarmonyMethod(typeof(Location7Dance).GetMethod(nameof(SidePre), flags)));
            ModLog.Line("DANCE", "łatka na Location7_GameDance.ButtonSide weszła (pomiar naciśnięć gracza)");
        }
        catch (Exception ex) { ModLog.Line("DANCE", $"łatka na Location7_GameDance.ButtonSide NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void SidePre(Location7_GameDance __instance, int __0)
    {
        try
        {
            if (_autoPressing || !_playerTurn) return;
            var d = _d;
            if (d == null || __instance == null || __instance.Pointer != d.Pointer) return;
            var list = d.spheres;
            if (list == null) return;
            float best = 9f;
            int n = list.Count;
            for (int i = 0; i < n; i++)
            {
                var s = list[i];
                if (s == null || s.sphere == null || s.side != __0 || s.destroyAlpha) continue;
                float off = DanceAutoCore.PressOffset(s.timeMove, _mid);
                if (Math.Abs(off) < Math.Abs(best)) best = off;
            }
            if (Math.Abs(best) > DanceAutoCore.OffsetMax) return;
            _offSum += best;
            _offCount++;
        }
        catch { }
    }

    private static readonly double[] CueHz = { 523.25, 659.25, 783.99 };
    private static readonly float[] CuePan = { -0.85f, 0f, 0.85f };

    private static void Post(Location7_GameDance __instance)
    {
        try
        {
            var d = _d;
            if (d == null || __instance == null || __instance.Pointer != d.Pointer) return;
            bool play = d.playMusic, mitaOn = d.mitaStayOnDance;
            bool running = play && d.indexScreenGame == 2 && d.timeStart == 3;
            bool playerNow = running && !mitaOn, mitaNow = running && mitaOn;
            if (playerNow && !_playerTurn)
            {
                _songs++;
                _balls.Clear();
                _notes = _hits = _passes = _cues = 0;
                _cueMin = 9f; _cueMax = -9f;
                _offSum = 0f; _offCount = 0;
                var curve = d.animationSphereMoveNow;
                Func<float, float> c = x => { try { return curve.Evaluate(x); } catch { return x; } };
                _center = DanceAutoCore.MoveAtY(c, DanceAutoCore.YCenter);
                _passMove = DanceAutoCore.MoveAtY(c, DanceAutoCore.WinLo);
                _mid = (DanceAutoCore.MoveAtY(c, DanceAutoCore.WinHi) + _passMove) / 2f;
                ModLog.Line("DANCE", FormattableString.Invariant($"utwór gracza {_songs}: start ({(Auto ? "automat" : "na słuch")}); środek okna przy liczniku kuli {_center:F3}, koniec okna {_passMove:F3}, utwór {d.musicIndexPlay}"));
            }
            _playerTurn = playerNow;
            _mitaTurn = mitaNow;
            PlayerStarting = play && !mitaOn;
            Ends(d, playerNow, mitaNow);
            if (!playerNow) return;
            var list = d.spheres;
            if (list == null) return;
            bool auto = Auto;
            float lead = LeadSeconds, lat = Latency;
            bool p0 = false, p1 = false, p2 = false;
            int n = list.Count;
            for (int i = 0; i < n; i++)
            {
                var s = list[i];
                if (s == null || s.sphere == null) continue;
                if (!_balls.TryGetValue(s.Pointer, out var b)) { b = new Ball(); _balls[s.Pointer] = b; _notes++; }
                float move = s.timeMove;
                bool hit = s.destroyAlpha;
                int side = s.side;
                if (hit && !b.Hit)
                {
                    b.Hit = true;
                    if (!b.Passed) _hits++;
                    if (!auto) { try { ModAudio.Event("dance.hit", "dance.hit", rate => Synth.Tone(rate, 1318.5, 0.035, Wave.Sine), 1318.5, side >= 0 && side < 3 ? CuePan[side] : 0f, 0.5f, silentLog: true); } catch { } }
                }
                if (!b.Cued && DanceAutoCore.CueNow(move, _center, lead, lat, false))
                {
                    b.Cued = true;
                    _cues++;
                    float left = DanceAutoCore.SecondsToCenter(move, _center);
                    _cueMin = Math.Min(_cueMin, left); _cueMax = Math.Max(_cueMax, left);
                    if (!auto && side >= 0 && side < 3)
                    {
                        int sd = side;
                        try { ModAudio.Event("dance.cue" + sd, "dance.cue" + sd, rate => Synth.Tone(rate, CueHz[sd], 0.09, Wave.Sine), CueHz[sd], CuePan[sd], 0.85f, silentLog: true); } catch { }
                    }
                    if (_cues <= 3) ModLog.Line("DANCE-CUE", FormattableString.Invariant($"zapowiedź kuli {_cues} (strona {side}): {left * 1000f:F0} ms przed środkiem okna{(auto ? " (cicho, automat)" : string.Empty)}"));
                }
                if (!hit && !b.Passed && move >= _passMove)
                {
                    b.Passed = true;
                    _passes++;
                    if (!auto) { try { ModAudio.Event("dance.pass", "dance.pass", rate => Synth.Thump(rate, 140, 0.08, 0.7), 140, side >= 0 && side < 3 ? CuePan[side] : 0f, 0.6f, silentLog: true); } catch { } }
                }
                if (auto && !hit && d.goNextMusicMita != 2)
                {
                    float y = s.sphere.anchoredPosition.y;
                    if (DanceAutoCore.PressNow(y, hit)) { if (side == 0) p0 = true; else if (side == 1) p1 = true; else if (side == 2) p2 = true; }
                }
            }
            if (p0) Press(d, 0);
            if (p1) Press(d, 1);
            if (p2) Press(d, 2);
        }
        catch (Exception ex) { ModLog.Line("DANCE", $"postfiks: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Press(Location7_GameDance d, int side)
    {
        int before = d.scorePlayer;
        _autoPressing = true;
        try { d.ButtonSide(side); } finally { _autoPressing = false; }
        _autoPresses++;
        if (_autoPresses <= 3 || d.scorePlayer <= before)
            ModLog.Line("DANCE-AUTO", $"automat: strona {side} (ButtonSide); wynik gracza {before} -> {d.scorePlayer}");
    }
}
#endif
