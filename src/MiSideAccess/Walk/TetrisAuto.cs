#if FULL
using System.Diagnostics;
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using UnityEngine;

namespace MiSideAccess.Walk;

internal static class TetrisAuto
{
    private const string Tag = "tetris";
    private static readonly TetrisAutoCore Core = new();
    private static readonly TetrisAutoCore.State St = new();
    private static readonly Dictionary<IntPtr, RectTransform> Rects = new();
    private static readonly Dictionary<IntPtr, TetrisFrog> FrogsOf = new();
    private static readonly Stopwatch Sw = new();
    private static ButtonLease _lease;
    private static TetrisGame _g;
    private static bool _patched, _playWas, _said25;
    private static bool? _override;
    private static int _frames, _fails, _lives, _best, _scoreWas;
    private static float _attachAt, _lifeAt, _logAt;
    private static double _planUsSum, _planUsMax;
    private static int _planCalls;

    internal static int Lives => _lives;
    internal static int Best => _best;
    internal static bool Reached25 { get; private set; }
    internal static int Frames => _frames;
    internal static int Presses => Core.Presses;
    internal static int Score => _g != null ? St.Score : 0;

    public static bool Attached => _g != null;
    public static bool Playing => _g != null && (_override ?? Settings.TetrisAutoPlay.Value);

    public static void Attach(TetrisGame g)
    {
        if (g == null) return;
        _g = g;
        _override = null;
        _frames = _fails = _lives = _best = _planCalls = 0;
        _planUsSum = _planUsMax = 0;
        _scoreWas = -1;
        _playWas = _said25 = false;
        Reached25 = false;
        _attachAt = _logAt = Time.realtimeSinceStartup;
        _lifeAt = -1f;
        Rects.Clear();
        FrogsOf.Clear();
        Core.Reset();
        _lease = ButtonInputBridge.Lease(Tag, "Right", "Left", "Up", "Down", "Submit", "Interactive");
        ButtonInputBridge.EnsureInput();
        EnsurePatches();
        ModLog.Line("TETRIS-AUTO", $"konsola w ręku; automat {(Settings.TetrisAutoPlay.Value ? "włączony (TetrisAutoPlay)" : "wyłączony w ustawieniach (Shift z Home go włącza)")}");
    }

    public static void Detach()
    {
        if (_g == null) return;
        ModLog.Line("TETRIS-AUTO", FormattableString.Invariant($"konsola schowana po {Time.realtimeSinceStartup - _attachAt:F0} s: żyć {_lives}, najlepszy wynik {_best}, 25 monet {(Reached25 ? "tak" : "nie")}, klatek automatu {_frames}, naciśnięć {Core.Presses}, restartów {Core.Submits}, planów {Core.Plans} (średnio {(_planCalls > 0 ? _planUsSum / _planCalls : 0):F0} µs, najdłuższy {_planUsMax:F0} µs), ciasnych {Core.Tight}, bez pewnej drogi {Core.Desperate}; most: klatek {ButtonInputBridge.Frames}, naciśnięć {ButtonInputBridge.Downs}"));
        _g = null;
        Rects.Clear();
        FrogsOf.Clear();
    }

    public static string Intro() => Strings.T(Playing ? "walk.tetris_on_auto" : "walk.tetris_on_full");

    public static string LostSentence(string score) => Strings.T(Playing ? "walk.tetris_lost_auto" : "walk.tetris_lost", score);

    public static bool HandleKeys(bool shift, bool alt)
    {
        if (_g == null || !shift || alt || !Input.Keys.Pressed(Input.Keys.ItemRead)) return false;
        _override = !Playing;
        Core.Reset();
        ModLog.Line("TETRIS-AUTO", Playing ? "gracz włączył automat (Shift z Home)" : "gracz zatrzymał automat (Shift z Home)");
        Speech.SayVerbatim(Strings.T(Playing ? "walk.tetris_auto_on" : "walk.tetris_auto_off"), "tetris");
        return true;
    }

    private static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("TETRIS-AUTO", "brak Harmony: automat nie wejdzie"); return; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        try
        {
            h.Patch(typeof(TetrisGame).GetMethod("Update"), prefix: new HarmonyMethod(typeof(TetrisAuto).GetMethod(nameof(Pre), flags)), postfix: new HarmonyMethod(typeof(TetrisAuto).GetMethod(nameof(Post), flags)));
            ModLog.Line("BUTTON-BRIDGE", "zakres: TetrisGame.Update (znacznik tetris)");
        }
        catch (Exception ex) { ModLog.Line("TETRIS-AUTO", $"łatka na TetrisGame.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Post() => ButtonInputBridge.Exit();

    private static void Pre(TetrisGame __instance)
    {
        ButtonInputBridge.Enter(Tag);
        try
        {
            if (_g == null || __instance == null || __instance.Pointer != _g.Pointer || _lease == null) return;
            float now = Time.realtimeSinceStartup;
            Fill(__instance);
            if (St.Play && !_playWas) { _lives++; _lifeAt = now; ModLog.Line("TETRIS-AUTO", $"życie {_lives}: {(Playing ? "automat gra" : "gra gracz albo gra sama")}"); }
            if (!St.Play && _playWas) ModLog.Line("TETRIS-AUTO", FormattableString.Invariant($"życie {_lives} skończone: przegrana przy wyniku {_scoreWas} po {now - _lifeAt:F0} s{(Playing ? "; automat zacznie od nowa" : string.Empty)}"));
            _playWas = St.Play;
            if (St.Play && St.Score != _scoreWas)
            {
                _scoreWas = St.Score;
                if (St.Score > _best) _best = St.Score;
                if (St.Score >= 25 && !Reached25)
                {
                    Reached25 = true;
                    ModLog.Line("TETRIS-AUTO", FormattableString.Invariant($"25 monet w życiu {_lives} po {now - _lifeAt:F0} s, tempo {St.Speed:F0}"));
                }
                if (St.Score >= 25 && Playing && !_said25)
                {
                    _said25 = true;
                    Speech.Say(Strings.T("walk.tetris_25"), interrupt: false, context: "tetris");
                }
            }
            if (now - _logAt >= 10f)
            {
                _logAt = now;
                float afk = 0f;
                try { afk = WorldRefs.GameController?.timeAFK ?? 0f; } catch { }
                ModLog.Line("TETRIS-AUTO", FormattableString.Invariant($"wynik {St.Score}, tempo {St.Speed:F0}, monet {St.Coins}, przeciwników {St.Frogs}, gra {(St.Play ? "trwa" : "przegrana")}, automat {(Playing ? "gra" : "stoi")}, timeAFK {afk:F2}, powód ruchu {Core.LastWhy}"));
            }
            if (!Playing || Time.timeScale <= 0f) return;
            int f = Time.frameCount;
            int plans = Core.Plans;
            Sw.Restart();
            int press = Core.Frame(St, Time.deltaTime);
            Sw.Stop();
            if (Core.Plans != plans) { double us = Sw.Elapsed.TotalMilliseconds * 1000.0; _planUsSum += us; _planCalls++; if (us > _planUsMax) _planUsMax = us; }
            _lease.Set(f, null, press >= 0 ? new[] { TetrisAutoCore.Names[press] } : null);
            _frames++;
        }
        catch (Exception ex)
        {
            if (_fails++ < 3) ModLog.Line("TETRIS-AUTO", $"krok automatu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
        }
    }

    private static void Fill(TetrisGame g)
    {
        St.Play = g.play;
        var mv = g.move;
        St.MoveX = mv.x;
        St.MoveY = mv.y;
        St.Speed = g.speed;
        St.Score = g.score;
        St.Coins = 0;
        St.Frogs = 0;
        if (Rects.Count > 300) Rects.Clear();
        if (FrogsOf.Count > 300) FrogsOf.Clear();
        var coins = g.obejctsMoney;
        if (coins != null)
            for (int i = 0; i < coins.Count; i++)
            {
                var go = coins[i];
                if (go == null || !go.activeSelf) continue;
                if (!Rects.TryGetValue(go.Pointer, out var rt) || rt == null) { rt = go.GetComponent<RectTransform>(); Rects[go.Pointer] = rt; }
                if (rt == null) continue;
                var p = rt.anchoredPosition;
                St.AddCoin(p.x, p.y);
            }
        var frogs = g.obejctsEnemy;
        if (frogs != null)
            for (int i = 0; i < frogs.Count; i++)
            {
                var go = frogs[i];
                if (go == null || !go.activeSelf) continue;
                if (!FrogsOf.TryGetValue(go.Pointer, out var fr) || fr == null) { fr = go.GetComponent<TetrisFrog>(); FrogsOf[go.Pointer] = fr; }
                if (fr == null) continue;
                var rt = fr.rect;
                if (rt == null) { if (!Rects.TryGetValue(go.Pointer, out rt) || rt == null) { rt = go.GetComponent<RectTransform>(); Rects[go.Pointer] = rt; } }
                if (rt == null) continue;
                var p = rt.anchoredPosition;
                St.AddFrog(p.x, p.y, fr.speed, fr.timeJump, fr.timeAnimationJump);
            }
    }
}
#endif
