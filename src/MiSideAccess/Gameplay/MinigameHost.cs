using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Gameplay;

public interface IMinigame
{
    string Id { get; }

    bool Active { get; }

    string HoldSentence { get; }

    string Controls { get; }

    void Tick();

    void OnStart();
    void OnStop();

    string Answer(int n, bool second);

    string OnModKey(KeyCode key, bool shift, bool alt);

    bool OwnsKeyHint(Interface_KeyHint_Key h);

    bool QuietRound => false;

    bool KeepsWalkFamily => false;
}

public static class MinigameHost
{
    private static IMinigame _active;

    public const string Silent = "\u0001";

    public static IMinigame Current => _active;

    public static bool Owns => _active != null;

    public static void Reset()
    {
        _active = null;
        Speech.Quiet = false;
    }

    public static IMinigame Find()
    {
        IReadOnlyList<IMinigame> list = null;
        try { list = SceneProfiles.Current?.Minigames; } catch { }
        if (list == null) return null;
        foreach (var m in list)
        {
            try { if (m.Active) return m; } catch { }
        }
        return null;
    }

    public static IMinigame FindKeepingFamily()
    {
        IReadOnlyList<IMinigame> list = null;
        try { list = SceneProfiles.Current?.Minigames; } catch { }
        if (list == null) return null;
        foreach (var m in list)
        {
            try { if (m.KeepsWalkFamily && m.Active) return m; } catch { }
        }
        return null;
    }

    public static void Tick()
    {
        if (!GameplayGate.InWalkFamily) { if (_active != null) Stop("poza chodzeniem"); Speech.Quiet = false; return; }
        var m = Find();
        if (m != _active)
        {
            if (_active != null) Stop("koniec");
            if (m != null)
            {
                _active = m;
                ModLog.Line("MINIGAME", $"start: {m.Id}");
                try { m.OnStart(); } catch (Exception ex) { ModLog.Line("MINIGAME", $"{m.Id} OnStart: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
            }
        }
        if (_active == null) { Speech.Quiet = false; return; }
        try { _active.Tick(); }
        catch (Exception ex) { ModLog.Line("MINIGAME", $"{_active.Id} Tick: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        bool quiet = false;
        try { quiet = _active.QuietRound; } catch { }
        Speech.Quiet = quiet;
        if (Settings.Enabled.Value) ModKeys();
    }

    private static void Stop(string why)
    {
        var m = _active;
        _active = null;
        Speech.Quiet = false;
        if (m == null) return;
        ModLog.Line("MINIGAME", $"koniec: {m.Id} ({why})");
        try { m.OnStop(); } catch { }
    }

    public static bool Answer(int n, bool second)
    {
        var m = _active;
        if (m == null) return false;
        string text = null;
        try { text = m.Answer(n, second); }
        catch (Exception ex) { ModLog.Line("MINIGAME", $"{m.Id} F{n}: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        if (string.IsNullOrWhiteSpace(text))
        {
            if (n == 4 && second) text = Story.GoalWatcher.Current();
            else if (n == 1 && second) text = m.Controls ?? Strings.T("mg.no_controls");
            else text = Strings.T("mg.no_state");
        }
        Speech.SayVerbatim(text, "f" + n);
        Story.Dialogue3DReader.NoteNarration();
        return true;
    }

    private static void ModKeys()
    {
        var m = _active;
        bool shift = Keys.ShiftHeld;
        bool alt = Keys.LeftAltHeld;
        KeyCode key = KeyCode.None;
        foreach (var k in new[] { Keys.ItemPrev, Keys.ItemNext, Keys.ItemRead, Keys.ItemDescribe, Keys.Use, Keys.Where,
                                  Keys.TurnLeft, Keys.TurnRight, Keys.TurnBack, Keys.Crouch, Keys.RemoteUse })
        {
            if (k != KeyCode.None && Keys.Pressed(k)) { key = k; break; }
        }
        if (key == KeyCode.None) return;
        string text = null;
        try { text = m.OnModKey(key, shift, alt); }
        catch (Exception ex) { ModLog.Line("MINIGAME", $"{m.Id} klawisz {key}: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        if (text == Silent)
        {
            ModLog.Line("WALK-KEY", $"{key}{(shift ? " z Shiftem" : string.Empty)}{(alt ? " z lewym Altem" : string.Empty)}: minigra {m.Id} (bez zdania: odpowie sam moduł)");
            return;
        }
        if (string.IsNullOrWhiteSpace(text)) text = Walk.KeyHintWatcher.SentenceAnswer();
        if (string.IsNullOrWhiteSpace(text)) text = m.HoldSentence ?? Strings.T("mg.keys_only");
        ModLog.Line("WALK-KEY", $"{key}{(shift ? " z Shiftem" : string.Empty)}{(alt ? " z lewym Altem" : string.Empty)}: minigra {m.Id}");
        Speech.SayVerbatim(text, "walk-nav");
        Story.Dialogue3DReader.NoteNarration();
    }

    public static bool OwnsKeyHint(Interface_KeyHint_Key h)
    {
        IReadOnlyList<IMinigame> list = null;
        try { list = SceneProfiles.Current?.Minigames; } catch { }
        if (list == null) return false;
        foreach (var m in list)
        {
            try { if (m.OwnsKeyHint(h)) return true; } catch { }
        }
        return false;
    }
}
