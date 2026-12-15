using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.UI;

namespace MiSideAccess.Walk;

public static class TetrisWatch
{
    private static bool _on;
    private static bool _defeat;

    public static void Reset()
    {
        _on = false;
        _defeat = false;
#if FULL
        TetrisAuto.Detach();
#endif
    }

    public static bool Visible
    {
        get
        {
            var gc = WorldRefs.GameController;
            try { return gc != null && gc.tetrisObject != null && gc.tetrisObject.activeSelf; } catch { return false; }
        }
    }

    public static string Score()
    {
        var gc = WorldRefs.GameController;
        try
        {
            var tg = gc?.tetrisComponent;
            if (tg == null) return "0";
            string t = UiText.Collapse(tg.textScore?.text ?? string.Empty);
            var digits = new string(t.Where(char.IsDigit).ToArray());
            return digits.Length > 0 ? digits : tg.score.ToString();
        }
        catch { return "0"; }
    }

    public static void Tick()
    {
        if (!Scenes.SceneProfiles.CurrentHasWalking) return;
        bool on = Visible;
        if (on != _on)
        {
            _on = on;
            Locomotion.StopIfMarching("konsola");
#if FULL
            if (on) { try { TetrisAuto.Attach(WorldRefs.GameController?.tetrisComponent); } catch { } }
            else TetrisAuto.Detach();
            string text = on ? TetrisAuto.Intro() : Strings.T("walk.tetris_off");
#else
            string text = Strings.T(on ? "walk.tetris_on" : "walk.tetris_off");
#endif
            ModLog.Line("TETRIS", on ? "konsola wyjęta" : "konsola schowana");
            Speech.Say(text, interrupt: false, context: "tetris");
            History.Add(text);
            _defeat = false;
        }
        if (!on) return;
        bool defeat = false;
        try { defeat = WorldRefs.GameController?.tetrisComponent?.defeat?.activeSelf ?? false; } catch { }
        if (defeat && !_defeat)
        {
#if FULL
            string text = TetrisAuto.LostSentence(Score());
#else
            string text = Strings.T("walk.tetris_lost", Score());
#endif
            ModLog.Line("TETRIS", text);
            Speech.Say(text, interrupt: false, context: "tetris");
        }
        _defeat = defeat;
    }
}
