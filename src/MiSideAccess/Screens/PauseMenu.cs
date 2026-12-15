using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Screens;

public static class PauseMenu
{
    private static bool _keyMoveLogged;
    private static bool _arrowNoteLogged;

    private static bool _inPause;
    private static int _goalAt = -1;

    private const int GoalDelayFrames = 25;

    public static int GoalsSaid { get; private set; }

    public static void Tick()
    {
        string id = ScreenTracker.CurrentId;
        bool pause = ScreenTracker.IsPause(id);
        if (pause && !_inPause) _goalAt = SceneKind.IsCovered || Edition.IsFull ? Time.frameCount + GoalDelayFrames : -1;
        _inPause = pause;
        if (!pause) { _goalAt = -1; return; }
        if (_goalAt > 0 && Time.frameCount >= _goalAt)
        {
            _goalAt = -1;
            SayGoal();
#if FULL
            SayConditionList();
#endif
        }

        Il2Cpp.ButtonMouseMenu pauseBmm = null;
        try { pauseBmm = Game.GameRefs.PauseObject?.GetComponent<Il2Cpp.ButtonMouseMenu>(); } catch { }

        if (!Settings.PauseArrows.Value)
        {
#if FULL
            if (Input.Keys.Pressed(Input.Keys.Back)) MenuInput.Back(MenuModel.Build(id));
#endif
            return;
        }

#if FULL
        Full.FullMenu.PauseKeyMoveTick(pauseBmm);
        Full.FullMenu.SliderStepTick(pauseBmm);
#endif
        MenuInput.FineSliderTick(pauseBmm);

        if (!MenuNavigator.AnyMenuKey()) return;

        var ctx = MenuModel.Build(id);
        if (ctx?.Bmm == null) return;

        bool keyMove = false;
        try { keyMove = ctx.Bmm.keyMove; } catch { }
        if (keyMove)
        {
            if (!_keyMoveLogged)
            {
                _keyMoveLogged = true;
                ModLog.Warn("Pauza: ButtonMouseMenu.keyMove jest włączone, gra sama obsługuje klawisze. Mod je oddaje.");
            }
            return;
        }

        if (!_arrowNoteLogged && (Input.Keys.Pressed(KeyCode.UpArrow) || Input.Keys.Pressed(KeyCode.DownArrow)))
        {
            _arrowNoteLogged = true;
            float ts = -1f;
            try { ts = Time.timeScale; } catch { }
            ModLog.Line("PAUSE", $"pierwsza strzałka w pauzie; timeScale={ts}. Jeśli coś w grze zareagowało, wyłącz PauseArrows.");
        }

        MenuInput.Handle(ctx);
    }

    private static void SayGoal()
    {
        try
        {
            var fm = GameRefs.PauseObject?.GetComponent<Il2Cpp.InterfaceFastMenu>();
            var hint = fm?.textHint;
            if (hint == null) return;
#if FULL
            if (!hint.gameObject.activeInHierarchy) return;
#endif
            string text = UI.UiText.Collapse(Story.DialogueReader.Clean(hint.text ?? string.Empty));
            if (text.Length == 0 || UI.UiText.IsMissingTranslation(text) || UI.UiText.IsPrefabPlaceholder(text)) return;
#if FULL
            if (text.StartsWith("TEXT", StringComparison.OrdinalIgnoreCase)) return;
#endif
            GoalsSaid++;
            ModLog.Line("PAUSE", "cel w pauzie: " + text);
            A11y.Speech.Say(Localization.Strings.T("msg.goal", text), interrupt: false, context: "pause-goal");
        }
        catch (Exception ex) { ModLog.Verbose("PAUSE", "cel w pauzie: " + ex.Message); }
    }

#if FULL

    private static string _listSig;
    private static int _listScene = -1;
    private static bool _spritesLogged;

    internal static int ListsFull { get; private set; }
    internal static int ListsShort { get; private set; }

    internal static List<(string Text, bool Tick, string Mark)> ConditionRows()
    {
        try
        {
            var fm = GameRefs.PauseObject?.GetComponent<Il2Cpp.InterfaceFastMenu>();
            var note = fm?.ListNote();
            if (note == null || !note.activeInHierarchy) return null;
            var imgs = fm.ListMarks();
            var ready = fm.ListReady();
            var rows = new List<(string, bool, string)>();
            var names = new List<string>();
            int n = imgs?.Length ?? 0;
            for (int i = 0; i < n; i++)
            {
                string text = null;
                try
                {
                    var tx = note.transform.Find($"Task {i + 2}/Text")?.GetComponent<UnityEngine.UI.Text>();
                    text = UI.UiText.NormalizeCase(Story.DialogueReader.Clean(tx?.text ?? string.Empty)).Trim().TrimEnd('.', '!', ' ');
                }
                catch { }
                if (string.IsNullOrEmpty(text) || UI.UiText.IsMissingTranslation(text)) continue;
                var img = imgs[i];
                Sprite sp = null;
                try { sp = img != null && img.enabled && img.gameObject.activeInHierarchy ? img.sprite : null; } catch { }
                string spName = null;
                try { spName = sp?.name; } catch { }
                names.Add(spName ?? "-");
                bool tick = sp != null && ready != null && sp.Pointer == ready.Pointer;
                string mark = tick ? Localization.Strings.T("pause.tick")
                    : sp != null && (spName ?? string.Empty).EndsWith("1_3", StringComparison.Ordinal) ? Localization.Strings.T("pause.cross")
                    : Localization.Strings.T("pause.empty");
                rows.Add((text, tick, mark));
            }
            if (!_spritesLogged && names.Count > 0)
            {
                _spritesLogged = true;
                string readyName = null;
                try { readyName = ready?.name; } catch { }
                ModLog.Line("PAUSE-LIST", $"obrazki pól: {string.Join(", ", names)}; obrazek gotowego: {readyName ?? "-"}");
            }
            return rows.Count == 0 ? null : rows;
        }
        catch (Exception ex) { ModLog.Verbose("PAUSE", "lista w pauzie: " + ex.Message); return null; }
    }

    internal static string ConditionListFull()
    {
        var rows = ConditionRows();
        if (rows == null) return null;
        return Localization.Strings.T("pause.list_full", string.Join("; ", rows.Select(r => Localization.Strings.T("pause.list_row", r.Text, r.Mark))));
    }

    private static void SayConditionList()
    {
        var rows = ConditionRows();
        if (rows == null) return;
        string sig = string.Join("|", rows.Select(r => r.Text + ":" + r.Mark));
        int scene = SceneKind.BuildIndex;
        bool full = scene != _listScene || sig != _listSig;
        _listScene = scene;
        _listSig = sig;
        string text;
        if (full)
        {
            ListsFull++;
            text = ConditionListFull();
        }
        else
        {
            ListsShort++;
            text = Localization.Strings.T("pause.list_short", rows.Count(r => r.Tick), rows.Count);
        }
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("PAUSE-LIST", $"{(full ? "pełna" : "krótko")}: {string.Join("; ", rows.Select(r => r.Text + ": " + r.Mark))}");
        A11y.Speech.Say(text, interrupt: false, context: "pause-goal");
    }
#endif
}
