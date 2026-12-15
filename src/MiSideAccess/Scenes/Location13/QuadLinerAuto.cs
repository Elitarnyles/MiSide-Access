#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using UnityEngine;

namespace MiSideAccess.Scenes.Location13;

internal static class QuadLinerAuto
{
    private const string Tag = "quadliner";
    private static readonly QuadLinerAutoCore Core = new();
    private static readonly QuadLinerAutoCore.State St = new();
    private static ButtonLease _lease;
    private static QuadLinerMain _q;
    private static bool _patched, _second;
    private static bool? _override;
    private static int _frames, _losses, _wins, _waveWas = -1, _fails;
    private static bool _loseWas, _winWas, _playWas;
    private static float _attachAt;

    internal static int Losses => _losses;
    internal static int Wins => _wins;
    internal static int Frames => _frames;
    internal static int WaveNow => _waveWas;
    internal static int WaveCount => St.Waves.Length;

    public static bool On => Playing;
    public static bool Attached => _q != null;
    private static bool Playing => _q != null && (_override ?? Settings.QuadLinerAutoPlay.Value);

    public static void Attach(QuadLinerMain q)
    {
        if (q == null) return;
        if (_q != null && _q.Pointer == q.Pointer) return;
        _q = q;
        _override = null;
        _frames = _losses = _wins = _fails = 0;
        _waveWas = -1;
        _loseWas = _winWas = _playWas = false;
        _attachAt = Time.realtimeSinceStartup;
        Core.Reset();
        _lease = ButtonInputBridge.Lease(Tag, "Right", "Left", "Interactive", "MouseClick");
        ButtonInputBridge.EnsureInput();
        EnsurePatches();
        ReadWaves();
        try { _second = q.secondPhase; } catch { _second = false; }
        int enemies = St.Waves.Sum(w => w.Enemys.Length), shields = St.Waves.Sum(w => w.Shield.Length);
        ModLog.Line("QL-AUTO", FormattableString.Invariant($"gra zręcznościowa na ekranie (faza {(_second ? 2 : 1)}): fal {St.Waves.Length}, wrogów {enemies}, z tarczą {shields}, czas fal {St.Waves.Sum(w => w.Time):F1} s; automat {(Settings.QuadLinerAutoPlay.Value ? "włączony (QuadLinerAutoPlay)" : "wyłączony w ustawieniach (Shift z Home go włącza)")}"));
    }

    public static void Detach()
    {
        if (_q == null) return;
        ModLog.Line("QL-AUTO", FormattableString.Invariant($"koniec gry zręcznościowej po {Time.realtimeSinceStartup - _attachAt:F0} s: fala {_waveWas} z {St.Waves.Length}, wygranych {_wins}, przegranych {_losses}, klatek automatu {_frames}, ruchów {Core.Moves}, strzałów {Core.Shots}, ucieczek {Core.Escapes}, fal bez pewnego planu (klatki) {Core.NoPlan}; most: klatek {ButtonInputBridge.Frames}, naciśnięć {ButtonInputBridge.Downs}"));
        _q = null;
    }

    public static string Toggle()
    {
        if (_q == null) return null;
        _override = !Playing;
        ModLog.Line("QL-AUTO", Playing ? "gracz włączył automat (Shift z Home)" : "gracz zatrzymał automat (Shift z Home)");
        return Location13Strings.Get(Playing ? "ql.auto_on" : "ql.auto_off");
    }

    public static string Intro() => Location13Strings.Get(Playing ? "ql.intro_auto" : "ql.intro_manual");

    public static string Tick()
    {
        if (_q == null) return null;
        bool lose = false, win = false;
        int wave = -1;
        try { lose = _q.dontMove; win = _q.win; wave = _q.waveNow; } catch { return null; }
        string say = null;
        if (wave != _waveWas)
        {
            if (Playing || TestGuards.Installed) ModLog.Line("QL-WAVE", FormattableString.Invariant($"fala {wave} z {St.Waves.Length}: tor {St.Lane}, cel {Core.Target}, ruchów {Core.Moves}, strzałów {Core.Shots}, ucieczek {Core.Escapes}, powód {Core.LastWhy}"));
            _waveWas = wave;
        }
        if (lose && !_loseWas)
        {
            _losses++;
            ModLog.Line("QL-AUTO", $"przegrana w fali {wave} (razem {_losses}); gra zacznie od pierwszej fali po 2 s; automat {(Playing ? "gra dalej" : "nie gra")}");
            say = Location13Strings.Get(Playing ? "ql.lose_auto" : "ql.lose");
        }
        if (win && !_winWas)
        {
            _wins++;
            ModLog.Line("QL-AUTO", $"wygrana: wszystkie fale ({St.Waves.Length}) przetrwane, przegranych wcześniej {_losses}");
            say = Location13Strings.Get("ql.win");
        }
        _loseWas = lose; _winWas = win;
        return say;
    }

    private static void ReadWaves()
    {
        var list = new List<QuadLinerAutoCore.Wave>();
        try
        {
            var w = _q.waves;
            for (int i = 0; i < w.Length; i++)
            {
                var x = w[i];
                var e = x.enemys; var s = x.enemysShield;
                var we = new int[e == null ? 0 : e.Length];
                for (int k = 0; k < we.Length; k++) we[k] = e[k];
                var ws = new int[s == null ? 0 : s.Length];
                for (int k = 0; k < ws.Length; k++) ws[k] = s[k];
                list.Add(new QuadLinerAutoCore.Wave { Time = x.time, Enemys = we, Shield = ws });
            }
        }
        catch (Exception ex) { ModLog.Line("QL-AUTO", $"dane fal nieczytelne: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        St.Waves = list.ToArray();
    }

    private static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("QL-AUTO", "brak Harmony: automat nie wejdzie"); return; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        try
        {
            h.Patch(typeof(QuadLinerMain).GetMethod("Update"), prefix: new HarmonyMethod(typeof(QuadLinerAuto).GetMethod(nameof(Pre), flags)), postfix: new HarmonyMethod(typeof(QuadLinerAuto).GetMethod(nameof(Post), flags)));
            ModLog.Line("BUTTON-BRIDGE", "zakres: QuadLinerMain.Update (znacznik quadliner)");
        }
        catch (Exception ex) { ModLog.Line("QL-AUTO", $"łatka na QuadLinerMain.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Post() => ButtonInputBridge.Exit();

    private static void Pre(QuadLinerMain __instance)
    {
        ButtonInputBridge.Enter(Tag);
        try
        {
            if (_q == null || __instance == null || __instance.Pointer != _q.Pointer || !Playing || _lease == null) return;
            if (Time.timeScale <= 0f) return;
            int f = Time.frameCount;
            Fill(f - 1);
            float dt = Time.deltaTime;
            var a = Core.Frame(St, f, dt, dt, Time.time);
            var held = new List<string>(2);
            if (a.Right) held.Add("Right");
            if (a.Left) held.Add("Left");
            _lease.Set(f, held, a.Shoot ? new[] { "Interactive" } : null);
            _frames++;
            if (!_playWas && St.Play) ModLog.Line("QL-AUTO", "gra ruszyła (automat: pierwsze naciśnięcie)");
            _playWas = St.Play;
        }
        catch (Exception ex)
        {
            if (_fails++ < 3) ModLog.Line("QL-AUTO", $"krok automatu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
        }
    }

    private static void Fill(int frame)
    {
        var q = _q;
        St.Frame = frame;
        St.Play = q.play; St.Win = q.win; St.DontMove = q.dontMove;
        St.TimeRestart = q.timeRestart; St.TimeWin = q.timeWin; St.TimeWave = q.timeWave;
        St.WaveNow = q.waveNow;
        St.Lane = Math.Clamp((int)MathF.Round((q.player.anchoredPosition.x - 2f) / 22f), 0, QuadLinerAutoCore.Lanes - 1);
        St.Enemies.Clear();
        var list = q.enemyes;
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            var go = list[i];
            if (go == null) continue;
            var en = go.GetComponent<QuadLiner_Enemy>();
            if (en == null) continue;
            var p = en.rect.anchoredPosition;
            St.Enemies.Add(new QuadLinerAutoCore.Enemy
            {
                Index = i,
                Col = (int)MathF.Round((p.x - 2f) / 22f),
                Y = p.y,
                Shield = en.shield,
                Dead = en.destroyPlayer,
                Fall = en.fall,
                Skip = en.skipLose,
            });
        }
    }
}
#endif
