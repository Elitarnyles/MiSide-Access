using MiSideAccess.A11y;
using MiSideAccess.A11y.Sound;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Localization;
using UnityEngine;

namespace MiSideAccess.Scenes.Location4;

internal sealed class FightEar
{
    private Il2Cpp.Location4Fight _f;

    internal const float Reach = 2.95f;

    private bool _prevRound, _prevWin;
    private int _round;
    private float _prevMitaAttack, _prevHpMita = -1f, _prevHpYou = -1f;
    private float _nextPulse;
    private int _kicks, _hitsYou, _hitsMita;

    private bool _inRange;
    private int _rangeFrames;
    private const int RangeFrames = 3;

    private static readonly int HashKick = Animator.StringToHash("Base Layer.Milk Kick");
    private static readonly int HashSitKick = Animator.StringToHash("Base Layer.Milk Sit Kick");
    private int _kickHash;
    private float _kickTime;
    private bool _kickTransition;
    private bool _animFailed;

    internal int Kicks => _kicks;

    private static string S(string key) => Location4Strings.Get(key);

    private static float Now => Time.realtimeSinceStartup;

    public void Attach(Il2Cpp.Location4Fight f)
    {
        _f = f;
        _prevRound = _prevWin = false;
        _round = 0;
        _prevMitaAttack = 0f;
        _prevHpMita = _prevHpYou = -1f;
        _nextPulse = 0f;
        _kicks = _hitsYou = _hitsMita = 0;
        _inRange = false;
        _rangeFrames = 0;
        _kickHash = 0;
        _kickTime = 0f;
        _kickTransition = false;
        _animFailed = false;
#if FULL
        FightAuto.Attach(f);
#endif
        try
        {
            var p = f.playerMain.transform;
            ModLog.Line("TV-FIGHT", $"walka na ekranie: rodzic postaci {p.parent?.name}, skala {p.lossyScale.x:F2}; ty x={p.localPosition.x:F2}, Mita x={f.playerEnemy.transform.localPosition.x:F2}; ściany ±{f.distanceWall:F1}");
        }
        catch { }
    }

    public void Detach()
    {
#if FULL
        FightAuto.Detach();
#endif
        ModAudio.StopAll("koniec walki");
        _f = null;
    }

    public bool InRound
    {
        get
        {
            try { return _f != null && _f.play && !_f.win; } catch { return false; }
        }
    }

    public int WinsYou { get { try { return _f.winG; } catch { return 0; } } }
    public int WinsMita { get { try { return _f.loseG; } catch { return 0; } } }

    public string Intro() => S(IntroKey) + (ModAudio.Failed ? " " + S("f.no_sound") : string.Empty);

#if FULL
    private static string IntroKey => FightAuto.On ? "f.intro_auto" : "f.intro";
#else
    private const string IntroKey = "f.intro";
#endif

    public static string Legend(string gameName) => Location4Strings.F("f.legend", gameName) + " " + S("tv.volume")
        + (ModAudio.Failed ? " " + S("f.no_sound") : string.Empty);

#if FULL
    private static string AutoKey => " " + S(FightAuto.On ? "f.auto_key_stop" : "f.auto_key");
#else
    private const string AutoKey = "";
#endif

    public static string SoundLegend() => S("f.sounds");

    private readonly struct View
    {
        public readonly float YouX, YouY, MitaX, MitaY;
        public readonly bool YouSit, MitaSit;
        public readonly float HpYou, HpMita, MitaAttack, Wall;

        public View(Il2Cpp.Location4Fight f)
        {
            var p = f.playerMain;
            var e = f.playerEnemy;
            var pp = p.transform.localPosition;
            var ep = e.transform.localPosition;
            YouX = pp.x; YouY = pp.y; MitaX = ep.x; MitaY = ep.y;
            YouSit = p.sit; MitaSit = e.sit;
            HpYou = p.health; HpMita = e.health;
            MitaAttack = e.timeAttack;
            Wall = f.distanceWall;
        }

        public float Dx => MitaX - YouX;
        public float Dist => Mathf.Abs(Dx);
    }

    private bool Read(out View v)
    {
        v = default;
        if (_f == null) return false;
        try { v = new View(_f); return true; }
        catch { return false; }
    }

    internal static float PanFor(float dx) => Mathf.Sign(dx) * 0.85f * Mathf.Clamp01(Mathf.Abs(dx) / 2.5f);

    internal static double HzFor(float y, bool sit)
    {
        if (y > 0.05f) return 392.0 * Math.Pow(2, Mathf.Clamp(y, 0f, 2.5f) / 2.5f);
        return sit ? 262.0 : 392.0;
    }

    internal static float GapFor(float dist) => Mathf.Lerp(0.12f, 0.5f, Mathf.InverseLerp(Reach, 8f, dist));

    public void Tick(Action<string, string> say)
    {
        if (!Read(out var v)) return;
        bool round = InRound;
        bool win = false;
        try { win = _f.win; } catch { }

        if (round && !_prevRound)
        {
            _round++;
            _prevHpMita = v.HpMita;
            _prevHpYou = v.HpYou;
            _prevMitaAttack = v.MitaAttack;
            _nextPulse = 0f;
            ModLog.Line("TV-FIGHT", $"runda {_round}: start (wygrane ty {WinsYou}, Mita {WinsMita})");
        }
        if (!round && _prevRound)
        {
            ModAudio.StopAll("koniec rundy");
            ModLog.Line("TV-FIGHT", $"runda {_round}: koniec; zdrowie ty {v.HpYou:F0}, Mita {v.HpMita:F0}; kopnięć Mity {_kicks}, trafień twoich {_hitsMita}, jej {_hitsYou}");
        }
        if (win && !_prevWin)
        {
            bool youWon = false;
            try { youWon = _f.winWas; } catch { }
            say(Location4Strings.F(youWon ? "f.ko_you" : "f.ko_mita", WinsYou, WinsMita), "nokaut");
        }
        _prevRound = round;
        _prevWin = win;
        if (!round) return;

        float now = Now;
        float pan = PanFor(v.Dx);
        double hz = HzFor(v.MitaY, v.MitaSit);

        bool rawIn = v.Dist < Reach;
        if (rawIn != _inRange) { if (++_rangeFrames >= RangeFrames) { _inRange = rawIn; _rangeFrames = 0; if (!rawIn) _nextPulse = now + 0.06f; } }
        else _rangeFrames = 0;

        if (_inRange)
        {
            ModAudio.Loop("walka.mita", Wave.Triangle, 392, hz, pan, 0.55f, $"zasieg dx={v.Dx:F2}");
            _nextPulse = now + 0.06f;
        }
        else
        {
            ModAudio.Stop("walka.mita", "poza zasięgiem");
            if (now >= _nextPulse)
            {
                float gap = GapFor(v.Dist);
                ModAudio.Pulse("walka.mita", Wave.Triangle, hz, 0.06, pan, 0.55f, gap, $"dx={v.Dx:F2}");
                _nextPulse = now + gap;
            }
        }

        if (KickStarted(v, out string how, out bool low))
        {
            _kicks++;
            if (Settings.SoundAttackCue.Value)
                ModAudio.Event("walka.atak", low ? "kick_low2" : "kick_high2",
                    r => Synth.Tone(r, low ? 880 : 1568, 0.07, Wave.Crack, 0.002, 0.02), low ? 880 : 1568, pan, 0.8f, (low ? "kopniecie nisko" : "kopniecie wysoko") + " " + how);
            else ModLog.Line("TV-FIGHT", $"kopnięcie Mity {(low ? "nisko" : "wysoko")} {how} (sygnał wyłączony w ustawieniach)");
        }
        _prevMitaAttack = v.MitaAttack;

        if (_prevHpMita >= 0f && v.HpMita < _prevHpMita - 0.01f)
        {
            _hitsMita++;
            if (Settings.SoundHitCue.Value)
                ModAudio.Event("walka.trafienie", "hit_mita", r => Synth.TwoTones(r, 988, 1480, 0.035), 988, pan, 0.7f, $"trafiasz zdrowie Mity {v.HpMita:F0}");
        }
        if (_prevHpYou >= 0f && v.HpYou < _prevHpYou - 0.01f)
        {
            _hitsYou++;
            if (Settings.SoundHitCue.Value)
                ModAudio.Event("walka.trafiona", "hit_you2", r => Synth.Thump(r), 180, 0f, 0.85f, $"trafia cie zdrowie {v.HpYou:F0}");
        }
        _prevHpMita = v.HpMita;
        _prevHpYou = v.HpYou;

        float toWall = v.Wall - Mathf.Abs(v.YouX);
        if (Settings.SoundWallCue.Value && toWall < WallNear)
        {
            float g = 0.15f + 0.3f * Mathf.Clamp01(1f - toWall / WallNear);
            ModAudio.Loop("walka.sciana", Wave.Rumble, 150, 150, Mathf.Sign(v.YouX) * 0.9f, g, $"sciana {toWall:F2}");
        }
        else ModAudio.Stop("walka.sciana", "z dala od ściany");
    }

    internal const float WallNear = 0.4f;

    private bool KickStarted(View v, out string how, out bool low)
    {
        how = null;
        low = v.MitaSit;
        if (!_animFailed)
        {
            try
            {
                var anim = _f.playerEnemy.anim;
                if (anim != null)
                {
                    var cur = anim.GetCurrentAnimatorStateInfo(0);
                    bool trans = anim.IsInTransition(0);
                    int curHash = cur.fullPathHash;
                    bool curKick = curHash == HashKick || curHash == HashSitKick;
                    int hash = 0;
                    float t = 0f;
                    bool kickTrans = false;
                    if (trans)
                    {
                        var next = anim.GetNextAnimatorStateInfo(0);
                        int nh = next.fullPathHash;
                        if (nh == HashKick || nh == HashSitKick) { hash = nh; t = next.normalizedTime; kickTrans = true; }
                    }
                    if (hash == 0 && curKick) { hash = curHash; t = cur.normalizedTime; }
                    bool started = false;
                    if (hash != 0)
                    {
                        if (_kickHash == 0) { started = true; how = "anim wejście"; }
                        else if (hash != _kickHash) { started = true; how = "anim zmiana"; }
                        else if (kickTrans && !_kickTransition && curKick) { started = true; how = "anim ponowne"; }
                        else if (t < _kickTime - 0.2f) { started = true; how = "anim od nowa"; }
                    }
                    _kickHash = hash;
                    _kickTime = t;
                    _kickTransition = kickTrans;
                    if (started) low = hash == HashSitKick;
                    return started;
                }
            }
            catch (Exception ex)
            {
                _animFailed = true;
                ModLog.Line("TV-FIGHT", $"odczyt animatora przeciwniczki zawiódł ({ex.GetType().Name}); kopnięcie po liczniku ataku");
            }
        }
        if (v.MitaAttack > _prevMitaAttack + 0.05f) { how = "licznik"; return true; }
        return false;
    }

    private static string Side(float dx) => S(dx >= 0 ? "f.dir_right" : "f.dir_left");

    public string Answer(int n, bool second, Func<string> hints, string gameName)
    {
        if (!Read(out var v)) return null;
        switch (n)
        {
            case 1:
            {
                if (second) return InRound ? SoundLegend() : Legend(gameName) + AutoKey;
                string pose = v.MitaY > 0.05f ? S("f.pose_air") : v.MitaSit ? S("f.pose_sit") : S("f.pose_stand");
                string range = v.Dist < Reach ? S("f.in_range") : S("f.out_range");
                return Location4Strings.F("f.mita", Strings.Meters(v.Dist), Side(v.Dx), pose, range) + (InRound ? string.Empty : " " + S("f.break"));
            }
            case 2:
            {
                if (second) return hints();
                string pose = v.YouY > 0.05f ? S("f.you_air") : v.YouSit ? S("f.you_sit") : S("f.you_stand");
                float toWall = v.Wall - Mathf.Abs(v.YouX);
                return Location4Strings.F("f.you", pose, S(v.YouX >= 0 ? "f.wall_right" : "f.wall_left"), Strings.Meters(Mathf.Max(0f, toWall)));
            }
            case 3:
                if (second) return S("tv.hold");
                return Location4Strings.F("f.state", Mathf.RoundToInt(v.HpYou), Mathf.RoundToInt(v.HpMita), WinsYou, WinsMita);
            case 4:
                if (second) return null;
                return S("f.goal") + " " + Location4Strings.F("f.rounds", WinsYou, WinsMita);
        }
        return null;
    }
}
