using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Phone;
using MiSideAccess.Scenes;
using MiSideAccess.UI;

namespace MiSideAccess.Story;

public static class GoalWatcher
{
    private static bool _baseTaken;
    private static int _index = -1;
    private static bool _show;
    private static bool _announcedAny;

    public static string LastText { get; private set; }
    public static float LastAt { get; private set; } = float.NegativeInfinity;

    public static void Reset()
    {
        _baseTaken = false;
        _pendIndex = -1;
        _index = -1;
        _show = false;
        _announcedAny = false;
        LastText = null;
        LastAt = float.NegativeInfinity;
    }

    public static string GoalText(World w, int index)
    {
        if (w == null || index < 1) return null;
        try
        {
            string s = UiText.Collapse(DialogueReader.Clean(GameText.Line("LocationHint " + w.nameLocation, index - 1)));
            if (s.Length == 0 || UiText.IsMissingTranslation(s)) return null;
            return s;
        }
        catch { return null; }
    }

    public static void Tick()
    {
        if (!SceneKind.IsCovered) return;
        var w = WorldRefs.World;
        if (w == null) return;

        int index; bool show;
        try { index = w.indexHint; show = w.showHint; } catch { return; }

        if (!_baseTaken)
        {
            _baseTaken = true;
            _index = index; _show = show;
            ModLog.Line("GOAL-BASE", $"cel {index}, pokazany={show}; na starcie bez ogłoszenia");
            return;
        }

        if (index == _index && show == _show) { PendingTick(w, index, show); return; }
        bool changed = index != _index;
        bool shown = show && !_show;
        if (!show && _show) ModLog.Line("GOAL-HIDE", $"cel {index} schowany");
        _index = index; _show = show;
        if (changed)
        {
            PhoneEvents.OnGoalChanged();
            Walk.Targets.MarkDirty("cel");
        }

        if (!show || !(changed || shown)) { PendingTick(w, index, show); return; }

        if (_pendIndex >= 0 && _pendIndex != index) ModLog.Line("GOAL-SKIP", $"{_pendIndex}: zastąpiony celem {index} przed upływem {GoalMinSeconds:F2} s");
        _pendIndex = index;
        _pendAt = UnityEngine.Time.realtimeSinceStartup;
    }

    private static int _pendIndex = -1;
    private static float _pendAt;
    private const float GoalMinSeconds = 0.25f;

    public static bool PendingSame(string text)
    {
        if (_pendIndex < 0 || text == null) return false;
        string p = GoalText(WorldRefs.World, _pendIndex);
        return p != null && HintScreenWatcher.Same(p, text);
    }

    private static void PendingTick(World w, int index, bool show)
    {
        if (_pendIndex < 0) return;
        if (index != _pendIndex || !show)
        {
            ModLog.Line("GOAL-SKIP", $"{_pendIndex}: widoczny krócej niż {GoalMinSeconds:F2} s, bez ogłoszenia");
            _pendIndex = -1;
            return;
        }
        if (UnityEngine.Time.realtimeSinceStartup - _pendAt < GoalMinSeconds) return;
        _pendIndex = -1;
        Announce(w, index);
    }

    private static void Announce(World w, int index)
    {
        string text = GoalText(w, index);
        ModLog.Line("GOAL", $"{index}: {text ?? "(brak tekstu)"}");
        if (text == null) return;

        _announcedAny = true;
        LastText = text;
        LastAt = UnityEngine.Time.realtimeSinceStartup;
        string spoken = Strings.T("msg.goal", text);
        if (HintScreenWatcher.LastText != null && LastAt - HintScreenWatcher.LastSaidAt < 5f && HintScreenWatcher.Same(HintScreenWatcher.LastText, text))
        {
            ModLog.Line("GOAL-ECHO", $"{index}: ten sam cel przeczytany przed chwilą z okienka podpowiedzi; bez drugiej wypowiedzi");
            History.Add(spoken);
            PhoneEvents.NoteReaction();
            return;
        }
#if FULL
        if (A11y.RealTime.EscapeGuide.GoalAlreadySaid(text) || A11y.RealTime.GazeGuide.GoalAlreadySaid(text))
        {
            ModLog.Line("GOAL-ECHO", $"{index}: ten sam cel w tej samej ucieczce; bez drugiej wypowiedzi");
            History.Add(spoken);
            return;
        }
#endif
        int goalIndex = index;
        Speech.Say(spoken, interrupt: false, context: "goal", allowRepeat: true, holdKey: "goal",
            valid: () => { if (!Speech.VoiceModeOn) return true; try { return WorldRefs.World?.indexHint == goalIndex; } catch { return false; } });
        History.Add(spoken);
        PhoneEvents.NoteReaction();
    }

    public static string Current()
    {
        var w = WorldRefs.World;
        if (w == null) return Strings.T("msg.goal_none");
        int index; bool show;
        try { index = w.indexHint; show = w.showHint; } catch { return Strings.T("msg.goal_none"); }

        if (GameplayGate.InWalkFamily || SceneProfiles.CurrentHasWalking)
        {
            if (!show) return Strings.T("msg.goal_hidden");
            string now = GoalText(w, index);
            return now == null ? Strings.T("msg.goal_none") : Strings.T("msg.goal", now);
        }

        if (!_announcedAny)
        {
            string pause = GoalText(w, index);
            return pause == null ? Strings.T("msg.goal_none") : Strings.T("msg.goal_none_pause", pause);
        }
        if (!show) return Strings.T("msg.goal_hidden");
        return Strings.T("msg.goal", GoalText(w, index) ?? LastText);
    }
}
