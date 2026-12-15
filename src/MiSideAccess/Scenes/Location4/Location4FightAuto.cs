#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using UnityEngine;

namespace MiSideAccess.Scenes.Location4;

internal static class FightAuto
{
    private const string Tag = "fight";
    private static readonly string[] Names = { "Left", "Right", "Up", "Down", "Interactive" };
    private static readonly FightAutoCore Core = new();
    private static ButtonLease _lease;
    private static Location4Fight _f;
    private static bool _patched, _suspended, _round, _sat;
    private static bool? _override;
    private static int _frames, _fails, _rounds, _won, _takeovers, _releases;
    private static float _roundAt, _graceUntil, _saidAt = -99f;

    internal static int Frames => _frames;
    internal static int Rounds => _rounds;
    internal static int Won => _won;
    internal static int Kicks => Core.Kicks;
    internal static int Takeovers => _takeovers;
    internal static int Releases => _releases;

    public static bool On => Playing;
    private static bool Playing => _f != null && (_override ?? Settings.FightAutoPlay.Value);

    private static float Now => Time.realtimeSinceStartup;

    public static void Attach(Location4Fight f)
    {
        if (f == null) return;
        _f = f;
        _override = null;
        _suspended = _round = _sat = false;
        _frames = _fails = _rounds = _won = _takeovers = _releases = 0;
        _graceUntil = 0f;
        _saidAt = -99f;
        Core.Restart();
        _lease = ButtonInputBridge.Lease(Tag, Names);
        ButtonInputBridge.EnsureInput();
        ButtonInputBridge.EnsureUps();
        EnsurePatches();
        ModLog.Line("TV-FIGHT-AUTO", $"walka na ekranie; automat {(Settings.FightAutoPlay.Value ? "włączony (FightAutoPlay)" : "wyłączony (Shift z Home go włącza)")}");
    }

    public static void Detach()
    {
        if (ReferenceEquals(_f, null)) return;
        if (_round) RoundOver("gra zniknęła");
        ModLog.Line("TV-FIGHT-AUTO", $"koniec walki: rund z automatem {_rounds}, wygranych {_won}, klatek {_frames}, kopnięć {Core.Kicks}, przejęć przez gracza {_takeovers}, puszczeń przysiadu {_releases}; most: klatek {ButtonInputBridge.Frames}, naciśnięć {ButtonInputBridge.Downs}");
        _f = null;
        _round = _sat = _suspended = false;
    }

    public static void Suspend(bool on) => _suspended = on;

    public static string Toggle()
    {
        if (_f == null) return null;
        _override = !Playing;
        _graceUntil = Now + 0.5f;
        _saidAt = Now;
        ModLog.Line("TV-FIGHT-AUTO", Playing ? "gracz włączył automat (Shift z Home)" : "gracz zatrzymał automat (Shift z Home)");
        return Location4Strings.Get(Playing ? "f.auto_on" : "f.auto_off");
    }

    public static void SayRound(int round)
    {
        if (!Playing || Now - _saidAt < 4f) return;
        string text = Location4Strings.F("f.auto_round", round);
        ModLog.Line("TV-FIGHT-AUTO", text);
        Speech.Say(text, interrupt: false, context: "fight-auto", allowRepeat: true, valid: Speech.NoReturn);
        Dialogue3DReader.NoteNarration();
        History.Add(text);
    }

    private static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("TV-FIGHT-AUTO", "brak Harmony: automat nie wejdzie"); return; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        try
        {
            h.Patch(typeof(Location4Fight).GetMethod("Update"), prefix: new HarmonyMethod(typeof(FightAuto).GetMethod(nameof(Pre), flags)), postfix: new HarmonyMethod(typeof(FightAuto).GetMethod(nameof(Post), flags)));
            ModLog.Line("BUTTON-BRIDGE", "zakres: Location4Fight.Update (znacznik fight)");
        }
        catch (Exception ex) { ModLog.Line("TV-FIGHT-AUTO", $"łatka na Location4Fight.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Post() => ButtonInputBridge.Exit();

    private static void Pre(Location4Fight __instance)
    {
        ButtonInputBridge.Enter(Tag);
        try
        {
            if (_f == null || __instance == null || __instance.Pointer != _f.Pointer || _lease == null) return;
            if (!_sat && !_round && !Playing) return;
            bool play = _f.play;
            bool fight = play && !_f.win;
            if (!fight && _round) RoundOver(null);
            bool act = fight && Playing && !_suspended && Time.timeScale > 0f;
            if (act && _round && Now > _graceUntil && PlayerKey() is string key) { TakeOver(key); act = false; }
            if (act) Step();
            else if (play && _sat) Release();
        }
        catch (Exception ex)
        {
            if (_fails++ < 3) ModLog.Line("TV-FIGHT-AUTO", $"krok automatu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
        }
    }

    private static void Step()
    {
        var me = _f.playerMain;
        var her = _f.playerEnemy;
        if (!_round)
        {
            _round = true;
            _rounds++;
            _roundAt = Now;
            _graceUntil = Mathf.Max(_graceUntil, Now + 0.5f);
            Core.Reset();
            ModLog.Line("TV-FIGHT-AUTO", $"runda {_f.winG + _f.loseG + 1}: automat walczy (trudność {_f.enemyComplexity}, wygrane ty {_f.winG}, Mita {_f.loseG})");
        }
        var p = me.transform.localPosition;
        var e = her.transform.localPosition;
        var a = Core.Frame(new FightAutoCore.State
        {
            X = p.x, Y = p.y, Ex = e.x, Ey = e.y, Dt = Time.deltaTime,
        });
        int f = Time.frameCount;
        bool sit = me.sit;
        _lease.Set(f,
            new[] { a.Move < 0 ? "Left" : a.Move > 0 ? "Right" : null, a.Sit ? "Down" : null },
            new[] { a.Sit && !sit ? "Down" : null, a.Kick ? "Interactive" : null });
        _lease.SetUps(f, !a.Sit && sit ? "Down" : null);
        _sat = a.Sit;
        _frames++;
    }

    private static string PlayerKey()
    {
        foreach (var n in Names) if (UnityEngine.Input.GetButtonDown(n)) return n;
        return null;
    }

    private static void TakeOver(string key)
    {
        _override = false;
        _takeovers++;
        string text = Location4Strings.Get("f.auto_off");
        ModLog.Line("TV-FIGHT-AUTO", $"klawisz gracza ({key}): automat zatrzymany");
        Speech.SayVerbatim(text, "walk-nav");
        Dialogue3DReader.NoteNarration();
    }

    private static void Release()
    {
        _sat = false;
        if (UnityEngine.Input.GetButton("Down")) return;
        _lease.SetUps(Time.frameCount, "Down");
        _releases++;
    }

    private static void RoundOver(string why)
    {
        _round = false;
        string how = why;
        try
        {
            if (how == null)
            {
                bool won = _f.winWas;
                if (won && Playing) _won++;
                how = FormattableString.Invariant($"{(won ? "wygrana" : "przegrana")}; zdrowie ty {_f.playerMain.health:F0}, Mita {_f.playerEnemy.health:F0}");
            }
        }
        catch { how ??= "koniec rundy"; }
        ModLog.Line("TV-FIGHT-AUTO", FormattableString.Invariant($"runda z automatem: {how}; {Now - _roundAt:F1} s, kopnięć od startu {Core.Kicks}{(Playing ? string.Empty : " (na koniec walczył gracz)")}"));
    }
}
#endif
