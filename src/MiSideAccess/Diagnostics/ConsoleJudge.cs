using Il2Cpp;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

internal static class ConsoleJudge
{
    private static Location4Fight _f;
    private static MT_GameCnowballs _p;
    private static int _winG = -1, _loseG = -1, _rounds;
    private static bool _prevWin, _prevPlay;
    private static float _prevAttack;
    private static int _kicks, _animChecks;
    private static int _animUntil = -1;
    private static string _animSeen;
    private static int _inputFrames, _inputBad;
    private static bool _inputVerified, _iceVerified;
    private static int _maps, _scoreP, _scoreM, _ballsAtStart;
    private static float _axisSince = -1f;
    private static bool _prevWingPlaying, _prevWasWing, _wingWarned;
    private static float _prevWingTime;
    private static float _searchF = float.NegativeInfinity, _searchP = float.NegativeInfinity;

    public static int FightWins => _winG;
    public static int FightLosses => _loseG;

    public static int Maps => _maps;

    public static void Reset()
    {
        _f = null; _p = null;
        _winG = _loseG = -1; _rounds = 0;
        _prevWin = _prevPlay = false;
        _prevAttack = 0f;
        _kicks = _animChecks = 0;
        _animUntil = -1;
        _inputFrames = _inputBad = 0;
        _inputVerified = _iceVerified = false;
        _maps = 0;
        _axisSince = -1f;
    }

    public static void Tick()
    {
        try { TickFight(); } catch (Exception ex) { ModLog.Line("TEST-JUDGE", $"walka: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try { TickPenguins(); } catch (Exception ex) { ModLog.Line("TEST-JUDGE", $"lodowisko: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void TickFight()
    {
        if (!ReferenceEquals(_f, null) && _f == null)
        {
            ModLog.Line("TEST-JUDGE", $"walka koniec: pola gry z ostatniej klatki: wygrane gracza {_winG}, przegrane {_loseG}; rund {_rounds}, kopnięć przeciwniczki {_kicks}");
            _f = null;
            return;
        }
        if (ReferenceEquals(_f, null))
        {
            if (Time.realtimeSinceStartup - _searchF < 0.25f) return;
            _searchF = Time.realtimeSinceStartup;
            var f = UnityEngine.Object.FindObjectOfType<Location4Fight>();
            if (f == null) return;
            _f = f;
            _prevWin = false;
            _prevAttack = 0f;
            _prevWingPlaying = _prevWasWing = false;
            _prevWingTime = 0f;
            ModLog.Line("TEST-JUDGE", $"walka na ekranie: trudność startowa {f.enemyComplexity}, zdrowie {f.playerMain.health:F0}/{f.playerEnemy.health:F0}");
        }
        var e = _f.playerEnemy;
        var me = _f.playerMain;
        _winG = _f.winG;
        _loseG = _f.loseG;
        bool win = _f.win;
        if (win && !_prevWin)
        {
            _rounds++;
            ModLog.Line("TEST-JUDGE", $"walka runda {_rounds}: {(_f.winWas ? "dla gracza" : "dla przeciwniczki")}; wygrane gracza {_winG}, przegrane {_loseG}; zdrowie gracz {me.health:F0}, przeciwniczka {e.health:F0}; trudność {_f.enemyComplexity}");
        }
        _prevWin = win;

        try
        {
            var src = e.audioWing;
            var wing = e.soundWing;
            bool playing = src != null && src.isPlaying;
            var clip = playing ? src.clip : null;
            bool isWing = clip != null && wing != null && clip.Pointer == wing.Pointer;
            float t = playing ? src.time : 0f;
            bool inRound = _f.play && !_f.win;
            if (isWing && inRound && (!_prevWingPlaying || !_prevWasWing || t < _prevWingTime - 0.01f))
            {
                _kicks++;
                int c = -1;
                try { c = _f.enemyComplexity; } catch { }
                ModLog.Line("TEST-THREAT", $"przeciwniczka: świst ataku gry {(e.sit ? "nisko" : "wysoko")}, klatka {Time.frameCount}, trudność {c}");
                if (_animChecks < 3) { _animChecks++; _animUntil = Time.frameCount + 12; _animSeen = null; }
            }
            _prevWingPlaying = playing;
            _prevWasWing = isWing;
            _prevWingTime = t;
        }
        catch (Exception ex) { if (!_wingWarned) { _wingWarned = true; ModLog.Line("TEST-JUDGE", $"odczyt świstu ataku: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }
        _prevAttack = e.timeAttack;
        if (_animUntil >= Time.frameCount)
        {
            try
            {
                var st = e.anim.GetCurrentAnimatorStateInfo(0);
                string seen = st.IsName("Base Layer.Milk Kick") ? "Base Layer.Milk Kick"
                    : st.IsName("Base Layer.Milk Sit Kick") ? "Base Layer.Milk Sit Kick"
                    : st.IsName("Milk Kick") ? "Milk Kick" : st.IsName("Milk Sit Kick") ? "Milk Sit Kick" : null;
                if (seen != null && seen != _animSeen)
                {
                    _animSeen = seen;
                    ModLog.Line("ANIM", $"przeciwniczka: stan animatora {seen} w klatce {Time.frameCount} (hash {st.fullPathHash})");
                }
                if (_animUntil == Time.frameCount && _animSeen == null)
                    ModLog.Line("ANIM", $"przeciwniczka: w 12 klatkach po kopnięciu żaden stan o nazwie kopnięcia (ostatni hash {st.fullPathHash})");
            }
            catch (Exception ex) { ModLog.Line("ANIM", $"odczyt stanu animatora: {ex.GetType().Name}"); _animUntil = -1; }
        }

        if (!_inputVerified && TestInput.Active && _f.play && !win)
        {
            int want = (TestInput.HeldNow("Right") ? 1 : 0) - (TestInput.HeldNow("Left") ? 1 : 0);
            if (want != 0)
            {
                _inputFrames++;
                if (me.move == want) { _inputVerified = true; ModLog.Line("TEST-INPUT", $"walka: podstawione wejście rusza postacią (move {me.move}) po {_inputFrames} klatkach{(TestInput.Fallback ? ", droga zapasowa" : ", łatka odczytu osi")}"); }
                else if (++_inputBad > 30 && !TestInput.Fallback)
                {
                    ModLog.Line("TEST-INPUT", $"walka: po {_inputBad} klatkach postać nie rusza (move {me.move}, chciane {want})");
                    TestInput.EnableFallback("postać nie rusza się od łatki odczytu osi");
                    _inputBad = 0;
                }
            }
        }
    }

    private static void TickPenguins()
    {
        if (!ReferenceEquals(_p, null) && _p == null)
        {
            ModLog.Line("TEST-JUDGE", $"lodowisko koniec: rozegrane mapy {_maps}");
            _p = null;
            return;
        }
        if (ReferenceEquals(_p, null))
        {
            if (Time.realtimeSinceStartup - _searchP < 0.25f) return;
            _searchP = Time.realtimeSinceStartup;
            var p = UnityEngine.Object.FindObjectOfType<MT_GameCnowballs>();
            if (p == null) return;
            _p = p;
            _prevPlay = false;
            ModLog.Line("TEST-JUDGE", "lodowisko na ekranie");
        }
        bool play = _p.play;
        if (play && !_prevPlay)
        {
            _ballsAtStart = _p.ballsObjects?.Count ?? -1;
            ModLog.Line("TEST-JUDGE", $"lodowisko mapa {_maps + 1} start: kulek {_ballsAtStart}");
        }
        if (play)
        {
            _scoreP = _p.scorePlayer;
            _scoreM = _p.scoreMita;
        }
        if (!play && _prevPlay)
        {
            _maps++;
            ModLog.Line("TEST-JUDGE", $"lodowisko mapa {_maps} koniec: pola gry gracz {_p.scorePlayer}, przeciwniczka {_p.scoreMita}, na starcie kulek {_ballsAtStart}");
        }
        _prevPlay = play;

        if (!_iceVerified && TestInput.Active && play)
        {
            float h = TestInput.AxisNow("Horizontal");
            if (h != 0f)
            {
                if (_axisSince < 0f) _axisSince = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - _axisSince > 0.4f)
                {
                    var v = _p.playerRb.velocity;
                    bool ok = Mathf.Sign(v.x) == Mathf.Sign(h) && Mathf.Abs(v.x) > 0.3f;
                    if (ok) { _iceVerified = true; ModLog.Line("TEST-INPUT", $"lodowisko: podstawione wejście pcha pingwina (prędkość x {v.x:F1}){(TestInput.Fallback ? ", droga zapasowa" : ", łatka odczytu osi")}"); }
                    else if (Time.realtimeSinceStartup - _axisSince > 1.5f && !TestInput.Fallback)
                    {
                        ModLog.Line("TEST-INPUT", $"lodowisko: pingwin nie reaguje na oś (prędkość x {v.x:F1}, oś {h})");
                        TestInput.EnableFallback("pingwin nie reaguje na łatkę odczytu osi");
                        _axisSince = -1f;
                    }
                }
            }
            else _axisSince = -1f;
        }
    }
}
