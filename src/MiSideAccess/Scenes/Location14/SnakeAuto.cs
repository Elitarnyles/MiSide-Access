#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using UnityEngine;

namespace MiSideAccess.Scenes.Location14;

internal static class SnakeAuto
{
    private const string Tag = "snake";
    private static readonly string[] Names = { "Right", "Left", "Up", "Down" };
    private static readonly SnakeAutoCore Core = new();
    private static readonly SnakeAutoCore.State St = new();
    private static ButtonLease _lease;
    private static Location14_PCSnaker _s;
    private static bool _patched, _playWas;
    private static bool? _override;
    private static int _frames, _fails, _scoreWas, _games;
    private static float _attachAt, _startAt = -1f;

    internal static int Presses => Core.Presses;
    internal static int Frames => _frames;
    internal static int Games => _games;

    public static bool Attached => _s != null;
    public static bool On => Playing;
    private static bool Playing => _s != null && (_override ?? Settings.SnakeAutoPlay.Value);

    public static void Attach(Location14_PCSnaker s)
    {
        if (s == null) return;
        _s = s;
        _override = null;
        _frames = _fails = _games = 0;
        _scoreWas = -1;
        _playWas = false;
        _startAt = -1f;
        _attachAt = Time.realtimeSinceStartup;
        Core.Reset();
        _lease = ButtonInputBridge.Lease(Tag, Names);
        ButtonInputBridge.EnsureInput();
        EnsurePatches();
        ModLog.Line("SNAKE-AUTO", $"wąż na ekranie; automat {(Settings.SnakeAutoPlay.Value ? "włączony (SnakeAutoPlay)" : "wyłączony w ustawieniach (Shift z Home go włącza)")}");
    }

    public static void Detach()
    {
        if (_s == null) return;
        ModLog.Line("SNAKE-AUTO", FormattableString.Invariant($"wąż zamknięty po {Time.realtimeSinceStartup - _attachAt:F0} s: gier {_games}, klatek automatu {_frames}, naciśnięć {Core.Presses}, planów {Core.Plans}, krążenia za ogonem {Core.Stalls}, ruchów awaryjnych {Core.Desperate}; most: klatek {ButtonInputBridge.Frames}, naciśnięć {ButtonInputBridge.Downs}"));
        _s = null;
    }

    public static string Toggle()
    {
        if (_s == null) return null;
        _override = !Playing;
        ModLog.Line("SNAKE-AUTO", Playing ? "gracz włączył automat (Shift z Home)" : "gracz zatrzymał automat (Shift z Home)");
        return Location14Strings.Get(Playing ? "pc.snake_auto_on" : "pc.snake_auto_off");
    }

    public static string Intro() => Location14Strings.Get(Playing ? "pc.snake_intro_auto" : "pc.snake_intro");

    private static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("SNAKE-AUTO", "brak Harmony: automat nie wejdzie"); return; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        try
        {
            h.Patch(typeof(Location14_PCSnaker).GetMethod("Update"), prefix: new HarmonyMethod(typeof(SnakeAuto).GetMethod(nameof(Pre), flags)), postfix: new HarmonyMethod(typeof(SnakeAuto).GetMethod(nameof(Post), flags)));
            ModLog.Line("BUTTON-BRIDGE", "zakres: Location14_PCSnaker.Update (znacznik snake)");
        }
        catch (Exception ex) { ModLog.Line("SNAKE-AUTO", $"łatka na Location14_PCSnaker.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Post() => ButtonInputBridge.Exit();

    private static void Pre(Location14_PCSnaker __instance)
    {
        ButtonInputBridge.Enter(Tag);
        try
        {
            if (_s == null || __instance == null || __instance.Pointer != _s.Pointer || !Playing || _lease == null) return;
            if (Time.timeScale <= 0f) return;
            int f = Time.frameCount;
            Fill(f - 1);
            if (St.Play && !_playWas) { _games++; _startAt = Time.realtimeSinceStartup; ModLog.Line("SNAKE-AUTO", $"gra {_games}: automat gra"); }
            if (!St.Play && _playWas) ModLog.Line("SNAKE-AUTO", FormattableString.Invariant($"gra {_games} skończona: wynik {St.Score} po {Time.realtimeSinceStartup - _startAt:F0} s, naciśnięć {Core.Presses}, ruchów awaryjnych {Core.Desperate}"));
            _playWas = St.Play;
            if (!St.Play) return;
            if (St.Score != _scoreWas)
            {
                if (St.Score > 0 && St.Score % 5 == 0) ModLog.Line("SNAKE-AUTO", FormattableString.Invariant($"wynik {St.Score} po {Time.realtimeSinceStartup - _startAt:F0} s, długość {St.Body.Count}, powód ruchu {Core.LastWhy}"));
                _scoreWas = St.Score;
            }
            int d = Core.Frame(St, Time.deltaTime);
            _lease.Set(f, null, d >= 0 ? new[] { Names[d] } : null);
            _frames++;
        }
        catch (Exception ex)
        {
            if (_fails++ < 3) ModLog.Line("SNAKE-AUTO", $"krok automatu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
        }
    }

    private static void Fill(int frame)
    {
        var s = _s;
        St.Frame = frame;
        St.Play = s.playNow;
        St.Tns = s.timeNextStep;
        St.Dir = s.directionMove;
        St.Score = s.score;
        St.Body.Clear();
        var xs = s.snakePositionX; var ys = s.snakePositionY;
        int n = Math.Min(xs.Count, ys.Count);
        for (int i = 0; i < n; i++) St.Body.Add(xs[i] * SnakeAutoCore.N + ys[i]);
        St.Apple = -1;
        var g = s.grid;
        if (g == null) return;
        for (int x = 0; x < g.Count && x < SnakeAutoCore.N && St.Apple < 0; x++)
        {
            var row = g[x];
            if (row == null) continue;
            for (int y = 0; y < row.Count && y < SnakeAutoCore.N; y++) if (row[y] == 1) { St.Apple = x * SnakeAutoCore.N + y; break; }
        }
    }
}
#endif
