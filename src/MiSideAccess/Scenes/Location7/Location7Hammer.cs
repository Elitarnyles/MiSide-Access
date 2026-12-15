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

internal sealed class Location7Hammer : IMinigame
{
    private readonly Location7Profile _p;

    public Location7Hammer(Location7Profile p) { _p = p; }

    public string Id => "przycisk";
    private static string S(string key) => Location7Strings.Get(key);
    private static float Now => Time.realtimeSinceStartup;

    internal enum Mode { OnDemand, Always, Never }

    internal static Mode ModeOf(MelonLoader.MelonPreferences_Entry<string> e)
    {
        string v;
        try { v = e?.Value ?? string.Empty; } catch { v = string.Empty; }
        v = v.Trim().ToLowerInvariant().Replace('ż', 'z').Replace('ą', 'a');
        if (v is "zawsze" or "always") return Mode.Always;
        if (v is "nigdy" or "never" or "wylaczony" or "off") return Mode.Never;
        return Mode.OnDemand;
    }

    private static Mode Setting => TestAlways ? Mode.Always : ModeOf(Settings.HammerAutoPlay);

    internal static bool TestAlways { get; set; }

    private static bool _requested, _userStopped;
    private static float _askAt = -10f;

    internal static bool Auto => Setting != Mode.Never && (Setting == Mode.Always || _requested) && !_userStopped;

    private static Location7_HammerButton _h;
    private static bool _patched, _latched;
    private static bool _toned, _greenSeen, _bedWas;
    private static int _round;
    private static float _toneAt = -1f, _walkSince = -1f;
    private int _hpWas = -9, _hmWas = -9;
    private bool _introSaid, _endSaid, _earlyPending;

    internal static int Tones { get; private set; }
    internal static int AutoPresses { get; private set; }
    internal static int Greens { get; private set; }
    internal static int Reds { get; private set; }
    internal static int Earlies { get; private set; }

    private static float Lead
    {
        get { int ms = ModAudio.LatencyMs; return ms <= 0 ? 0.085f : Mathf.Clamp(ms, 0, 150) / 1000f; }
    }

    private bool On
    {
        get
        {
            var h = _p.Hammer;
            try { return h != null && h.gameObject.activeInHierarchy && h.enabled; } catch { return false; }
        }
    }

    public bool Active
    {
        get
        {
            if (!On) { _latched = false; return false; }
            var h = _p.Hammer;
            if (_h == null || _h.Pointer != h.Pointer) Attach(h);
            bool seated = GameplayGate.Mode != GameplayMode.Walk;
            if (seated) _walkSince = -1f; else if (_walkSince < 0f) _walkSince = Now;
            if (!_latched && seated)
            {
                try { if (h.timeStartPlay > 0f || h.timeTimer > 0 && h.timer != null && h.timer.gameObject.activeInHierarchy) _latched = true; } catch { }
            }
            if (_latched && !seated && Now - _walkSince > 3f) _latched = false;
            return _latched;
        }
    }

    public string HoldSentence => S("hm.hold");
    public string Controls => S(Auto ? "hm.controls_auto" : Setting == Mode.Never ? "hm.controls_never" : "hm.controls_manual");
    public bool QuietRound
    {
        get { var h = _h; try { return h != null && (h.timeTimer > 0 || h.reactionTimeMita > HammerAutoCore.Idle); } catch { return false; } }
    }

    private static readonly HashSet<IntPtr> _roundHints = new();
    private static readonly HashSet<IntPtr> _staleSaid = new();
    private static IntPtr _roundHintsFor = IntPtr.Zero;

    public bool OwnsKeyHint(Interface_KeyHint_Key k)
    {
        try
        {
            if (k == null || k.nameKey != "E" || k.indexString != 72) return false;
            if (On && GameplayGate.Mode != GameplayMode.Walk)
            {
                var h = _p.Hammer;
                if (h != null && h.Pointer != _roundHintsFor) { _roundHintsFor = h.Pointer; _roundHints.Clear(); _staleSaid.Clear(); }
                _roundHints.Add(k.Pointer);
                return true;
            }
            if (!_roundHints.Contains(k.Pointer)) return false;
            if (_staleSaid.Add(k.Pointer)) ModLog.Line("HAMMER", "prośba rundy E po grze przy przycisku: nieaktualna, nie zatrzymuje Entera ani G");
            return true;
        }
        catch { return false; }
    }

    public void Reset()
    {
        _requested = _userStopped = false;
        _askAt = -10f;
        _latched = false;
        _h = null;
        _introSaid = _endSaid = _earlyPending = false;
        _hpWas = _hmWas = -9;
        Tones = AutoPresses = Greens = Reds = Earlies = 0;
        _round = 0;
    }

    private static void Attach(Location7_HammerButton h)
    {
        _h = h;
        _toned = _greenSeen = _bedWas = false;
        EnsurePatches();
    }

    public void OnStart()
    {
        ModLog.Line("HAMMER", $"gra przy przycisku: start ({(Auto ? "automat" : "na słuch")}; ustawienie HammerAutoPlay: {Setting}; wyprzedzenie tonu {Lead * 1000f:F0} ms)");
        if (!_introSaid)
        {
            _introSaid = true;
            Say(S(Auto ? "hm.intro_auto" : "hm.intro_manual"));
        }
    }

    public void OnStop()
    {
        ModLog.Line("HAMMER", $"gra przy przycisku: koniec; rund zielonych {Greens}, czerwonych {Reds}, tonów {Tones}, naciśnięć automatu {AutoPresses}, za wcześnie {Earlies}");
    }

    private static void Say(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
        History.Add(text);
    }

    public void Tick()
    {
        var h = _h;
        if (h == null) return;
        int hp, hm;
        try { hp = h.hpPlayer; hm = h.hpMita; } catch { return; }
        if (_hpWas == -9) { _hpWas = hp; _hmWas = hm; }
        if (_endSaid && hp == 2 && hm == 2 && (_hpWas < 0 || _hmWas < 0))
        {
            _endSaid = false;
            _hpWas = hp; _hmWas = hm;
            ModLog.Line("HAMMER", "nowa gra przy przycisku: serca od nowa");
            Say(Location7Strings.F("hm.hearts", HammerAutoCore.Hearts(hp), HammerAutoCore.Hearts(hm)));
            return;
        }
        if (Early) { Early = false; _earlyPending = true; }
        if (hp != _hpWas || hm != _hmWas)
        {
            string text;
            if (hm < 0 && !_endSaid) { _endSaid = true; text = S("hm.win"); }
            else if (hp < 0 && !_endSaid) { _endSaid = true; text = S(Setting == Mode.Never ? "hm.lose_never" : "hm.lose"); }
            else text = Location7Strings.F(_earlyPending ? "hm.early_hearts" : "hm.hearts", HammerAutoCore.Hearts(hp), HammerAutoCore.Hearts(hm));
            _earlyPending = false;
            ModLog.Line("HAMMER", $"serca: gracz {HammerAutoCore.Hearts(hp)}, postać {HammerAutoCore.Hearts(hm)} (pola {hp} i {hm}): {text}");
            Say(text);
            _hpWas = hp; _hmWas = hm;
        }
    }

    private static bool Early;

    public string Answer(int n, bool second)
    {
        var h = _h;
        if (n == 1 && !second && h != null)
        {
            try { return Location7Strings.F("hm.hearts", HammerAutoCore.Hearts(h.hpPlayer), HammerAutoCore.Hearts(h.hpMita)); } catch { }
        }
        if (n == 1) return Controls;
        return null;
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.Use && shift)
        {
            if (Setting == Mode.Never) return S("hm.auto_never");
            if (Auto) return S("hm.auto_on");
            if (_userStopped) { _userStopped = false; ModLog.Line("HAMMER", "Shift z Enterem: automat wznowiony"); return S("hm.auto_on"); }
            if (Now - _askAt > 10f) { _askAt = Now; ModLog.Line("HAMMER", "Shift z Enterem: pytanie o automat (10 s)"); return S("hm.ask"); }
            _askAt = -10f;
            _requested = true;
            ModLog.Line("HAMMER", "Shift z Enterem dwa razy: automat gra do końca gry przy przycisku");
            return S("hm.auto_on");
        }
        if (key == Keys.ItemRead && shift)
        {
            if (Setting == Mode.Never) return S("hm.auto_never");
            if (!Auto && !_userStopped) return S("hm.auto_off");
            _userStopped = !_userStopped;
            ModLog.Line("HAMMER", $"Shift z Home: automat {(_userStopped ? "zatrzymany" : "wznowiony")}");
            return S(_userStopped ? "hm.auto_off" : "hm.auto_on");
        }
        return HoldSentence;
    }

    private static void EnsurePatches()
    {
        if (_patched) return;
        var hy = HandInputBridge.Harmony;
        if (hy == null) { ModLog.Line("HAMMER", "brak Harmony: ton i automat nie wejdą"); return; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        try
        {
            hy.Patch(typeof(Location7_HammerButton).GetMethod("Update"), prefix: new HarmonyMethod(typeof(Location7Hammer).GetMethod(nameof(Pre), flags)), postfix: new HarmonyMethod(typeof(Location7Hammer).GetMethod(nameof(Post), flags)));
            ModLog.Line("HAMMER", "łatki na Location7_HammerButton.Update weszły (prefiks i postfiks)");
        }
        catch (Exception ex) { ModLog.Line("HAMMER", $"łatka na Location7_HammerButton.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Pre(Location7_HammerButton __instance)
    {
        try
        {
            var h = _h;
            if (h == null || __instance == null || __instance.Pointer != h.Pointer) return;
            if (Time.timeScale <= 0f) return;
            int timer = h.timeTimer;
            float mili = h.timeTimerMili, dt = Time.deltaTime;
            bool green = h.canButtonDown;
            if (timer == 3 && mili > 0f) { if (_toned || _greenSeen) _round++; _toned = false; _greenSeen = false; }
            if (Auto)
            {
                if (HammerAutoCore.PressInPrefix(green, timer, mili, dt) && !h.playerWantButtonDown)
                {
                    h.KeyButtonPlayer();
                    AutoPresses++;
                    ModLog.Line("HAMMER", FormattableString.Invariant($"automat: E w klatce zielonego znaczka (prefiks; zostało {mili * 1000f:F1} ms, klatka {dt * 1000f:F1} ms)"));
                }
                return;
            }
            if (!_toned && HammerAutoCore.ToneNow(green, timer, mili, dt, Lead))
            {
                _toned = true;
                _toneAt = Time.time;
                Tones++;
                try { ModAudio.Event("hammer.go", "hammer.go", rate => Synth.Tone(rate, 1568, 0.16, Wave.Sine), 1568, 0f, 0.9f, silentLog: true); } catch { }
                ModLog.Line("HAMMER-TONE", FormattableString.Invariant($"ton zielonego znaczka: do znaczka {Math.Max(0f, mili - dt) * 1000f:F0} ms po tej klatce (wyprzedzenie {Lead * 1000f:F0} ms, klatka {dt * 1000f:F1} ms)"));
            }
        }
        catch (Exception ex) { ModLog.Line("HAMMER", $"prefiks: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Post(Location7_HammerButton __instance)
    {
        try
        {
            var h = _h;
            if (h == null || __instance == null || __instance.Pointer != h.Pointer) return;
            int timer = h.timeTimer;
            float mili = h.timeTimerMili, reaction = h.reactionTimeMita;
            bool green = h.canButtonDown, want = h.playerWantButtonDown, bed = h.playerWantButtonDownBed;
            if (green && timer == 0 && reaction > 0f && !_greenSeen)
            {
                _greenSeen = true;
                Greens++;
                ModLog.Line("HAMMER-TONE", FormattableString.Invariant($"zielony znaczek w klatce gry (czas reakcji postaci {reaction * 1000f:F0} ms); ton {(_toneAt >= 0f && Time.time - _toneAt < 0.5f ? FormattableString.Invariant($"padł {(Time.time - _toneAt) * 1000f:F0} ms wcześniej") : Auto ? "bez tonu (automat)" : "NIE padł")}"));
                if (Auto && HammerAutoCore.PressInPostfix(green, timer, mili, reaction, want))
                {
                    h.KeyButtonPlayer();
                    AutoPresses++;
                    ModLog.Line("HAMMER", FormattableString.Invariant($"automat: E w postfiksie klatki znaczka (zapas; czas reakcji postaci {reaction * 1000f:F0} ms)"));
                }
                _toneAt = -1f;
            }
            if (!green && timer == 3 && mili < -1.5f && !_greenSeen) { _greenSeen = true; Reds++; ModLog.Line("HAMMER-TONE", "czerwony znaczek: bez tonu"); }
            if (bed && !_bedWas)
            {
                Earlies++;
                Early = true;
                try { ModAudio.Event("hammer.early", "hammer.early", rate => Synth.TwoTones(rate, 330, 196, 0.12, Wave.Triangle), 196, 0f, 0.7f, silentLog: true); } catch { }
                ModLog.Line("HAMMER", "naciśnięcie za wcześnie według gry (playerWantButtonDownBed)");
            }
            _bedWas = bed;
        }
        catch (Exception ex) { ModLog.Line("HAMMER", $"postfiks: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }
}
#endif
