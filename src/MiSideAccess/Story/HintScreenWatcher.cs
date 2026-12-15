using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.Phone;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Story;

public static class HintScreenWatcher
{
    private static bool _wasActive;
    private static string _lastRaw;
    private static GameObject _screen;
    private static float _tabAt = float.NegativeInfinity;

    private const float TabEchoSeconds = 1.5f;

    public static string LastText { get; private set; }

    public static float LastSaidAt { get; private set; } = float.NegativeInfinity;

    public static void Reset()
    {
        LastText = null;
        LastSaidAt = float.NegativeInfinity;
        _wasActive = false;
        _lastRaw = null;
        _screen = null;
        _tabAt = float.NegativeInfinity;
    }

    private static GameObject Screen
    {
        get
        {
            if (PhoneRefs.Alive(_screen)) return _screen;
            try
            {
                var gc = GlobalTagGameController();
                _screen = gc?.transform.Find("Interface/HintScreen")?.gameObject;
            }
            catch { _screen = null; }
            return PhoneRefs.Alive(_screen) ? _screen : null;
        }
    }

    private static GameObject GlobalTagGameController()
    {
        try { return Il2Cpp.GlobalTag.gameController; } catch { return null; }
    }

    public static void Tick()
    {
        if (!SceneKind.IsCovered) return;

        if (GameplayGate.Mode != GameplayMode.None && Keys.Pressed(KeyCode.Tab)) AnswerTab();

        var s = Screen;
        bool active = false;
        try { active = s != null && s.activeInHierarchy; } catch { }

        if (active)
        {
            string raw = null;
            try { raw = s.transform.Find("Text")?.GetComponent<UnityEngine.UI.Text>()?.text; } catch { }
            raw ??= string.Empty;
            if (!_wasActive || raw != _lastRaw)
            {
                _lastRaw = raw;
                ReadScreen(raw);
            }
        }
        else _lastRaw = null;
        _wasActive = active;
    }

    private static void ReadScreen(string raw)
    {
        string bare = raw.Trim();
        if (bare.Length == 0 || bare.All(c => c == '.' || c == '…' || char.IsWhiteSpace(c)))
        {
            ModLog.Line("HINT", "(bez tekstu)");
            return;
        }
        string text = UiText.Collapse(DialogueReader.Clean(raw));
        ModLog.Line("HINT", text);
        if (text.Length == 0 || UiText.IsMissingTranslation(text)) return;

        float now = Time.realtimeSinceStartup;
        if (now - _tabAt < TabEchoSeconds) return;
        bool justSaid = GoalWatcher.LastText != null && Same(GoalWatcher.LastText, text)
                        && now - GoalWatcher.LastAt < 5f;
        if (justSaid) return;
        if (GoalWatcher.PendingSame(text)) { ModLog.Line("HINT", "ten sam cel za chwilę ogłosi GoalWatcher; okienko bez osobnej wypowiedzi"); return; }

        LastText = text;
        LastSaidAt = now;
        Speech.Say(Strings.T("msg.goal", text), interrupt: false, context: "hint-screen", allowRepeat: true);
        PhoneEvents.NoteReaction();
    }

    private static void AnswerTab()
    {
        _tabAt = Time.realtimeSinceStartup;
        string answer;
        var w = WorldRefs.World;
        bool show = false;
        int index = -1;
        try { if (w != null) { show = w.showHint; index = w.indexHint; } } catch { }
        string goal = show ? GoalWatcher.GoalText(w, index) : null;
        answer = goal == null ? Strings.T("msg.goal_hidden") : Strings.T("msg.goal", goal);
        ModLog.Line("HINT", $"Tab: {answer}");
        Speech.SayVerbatim(answer, "hint-tab");
        PhoneEvents.NoteReaction();
    }

    internal static bool Same(string a, string b) =>
        string.Equals(UiText.Collapse(a).Trim(), UiText.Collapse(b).Trim(), StringComparison.OrdinalIgnoreCase);
}
