using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Screens;

public static class Questions
{
    private static void Say(string text, string context)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Speech.SayVerbatim(text, context);
    }

    private static bool InPhone
    {
        get
        {
            var m = Gameplay.GameplayGate.Mode;
            return m == Gameplay.GameplayMode.Phone || m == Gameplay.GameplayMode.Name;
        }
    }

    private static bool InWalk => Gameplay.GameplayGate.InWalkFamily;

    private static string OutOfCoverage() => Strings.T("msg.coverage_end", Core.Version);
#if FULL

    private static string FullScreenAnswer(string id)
    {
        if (id == "gameplay") return SceneKind.IsCovered ? null : Strings.T("msg.coverage_end_full", Core.Version);
        if (id == "loading") return Full.LoadingText.WhereText();
        if (id == "menu-loading") return Strings.T("msg.language_changing");
        if (id == ScreenTracker.EndingId) return Full.EndingMenu.Answer();
        if (id == ScreenTracker.LoadingPauseId) return Strings.T("msg.busy_loading");
        return null;
    }
#endif

    public static void Where(bool second = false)
    {
        if (InPhone) { Phone.PhoneQuestions.F1(second); return; }
        if (Gameplay.MinigameHost.Answer(1, second)) return;
        if (A11y.RealTime.SequenceHost.Answer(1, second)) return;
        if (InWalk) { Walk.WalkQuestions.F1(second); return; }
        string id = ScreenTracker.CurrentId;
#if FULL
        { string a = FullScreenAnswer(id); if (a != null) { Say(a, "f1"); return; } }
#endif
        if (id == "gameplay") { Say(Strings.T("msg.gameplay"), "f1"); return; }
        if (id == "language") { Say(LanguageScreenWhere(), "f1"); return; }

        if (ScreenTracker.IsMenuLike(id))
        {
            var ctx = MenuModel.Build(id);
            if (ctx != null)
            {
                string title = MenuModel.Title(ctx, out _).TrimEnd('.', '?', ' ');
                if (ctx.Location != null && UiText.SafeName(ctx.Location) == "Location ExitGame") title += "?";
                string count = Strings.Count(ctx.Items.Count, "f1.position_forms");
                string text = Strings.T("f1.screen_count", title, count);
                if (!string.IsNullOrEmpty(ctx.Note)) text += " " + UiText.NormalizeCase(ctx.Note) + ".";
#if FULL
                if (!ctx.IsPause && Full.FullMenu.CardName() is string card) text += " " + Strings.T("msg.card_open", card);
                if (!ctx.IsPause && ctx.Location != null && UiText.SafeName(ctx.Location) == "Location Menu" && Full.EndingMenu.MainMenuNote() is string note) text += " " + note;
                if (!ctx.IsPause && ctx.Location != null && UiText.SafeName(ctx.Location) == "Location Menu" && Full.EndingMenu.TopNote() is string top) text += " " + top;
#endif
                Say(text, "f1");
                return;
            }
        }

        Say(ScreenTracker.NameOf(id, out _), "f1");
    }

    public static void Focused(bool second = false)
    {
        if (InPhone) { Phone.PhoneQuestions.F2(second); return; }
        if (Gameplay.MinigameHost.Answer(2, second)) return;
        if (InWalk) { Walk.WalkQuestions.F2(second); return; }
        string id = ScreenTracker.CurrentId;
#if FULL
        { string a = FullScreenAnswer(id); if (a != null) { Say(a, "f2"); return; } }
#endif
        if (id == "gameplay") { Say(SceneKind.IsCovered ? Strings.T("msg.wait") : OutOfCoverage(), "f2"); return; }
        if (id == "language") { Say(LanguageScreenFocus(), "f2"); return; }

        if (ScreenTracker.IsMenuLike(id))
        {
            var ctx = MenuModel.Build(id);
            GameObject cur = null;
            try { cur = ctx?.Bmm?.caseChangeNow; } catch { }
            if (ctx != null && cur != null)
            {
#if FULL
                if (second && !ctx.IsPause && Full.FullMenu.DetailsFor(cur) != null) { Full.FullMenu.SayDetails(cur); return; }
#endif
                var item = ctx.ItemFor(cur) ?? new MenuItem { Go = cur, Button = cur.GetComponent<Il2Cpp.ButtonMouseClick>() };
                Say(ItemReader.Describe(ctx, item, true, out _, extras: true), "f2");
                return;
            }
            Say(Strings.T("msg.nothing_here"), "f2");
            return;
        }

        Where();
    }

    public static void WholeScreen(bool second = false)
    {
        if (InPhone) { Phone.PhoneQuestions.F3(second); return; }
        if (Gameplay.MinigameHost.Answer(3, second)) return;
        if (A11y.RealTime.SequenceHost.Answer(3, second)) return;
        if (InWalk) { Walk.WalkQuestions.F3(second); return; }
        string id = ScreenTracker.CurrentId;
#if FULL
        { string a = FullScreenAnswer(id); if (a != null) { Say(a, "f3"); return; } }
#endif
        if (id == "gameplay") { Say(SceneKind.IsCovered ? Strings.T("msg.wait") : OutOfCoverage(), "f3"); return; }
        if (id == "language") { Say(LanguageScreenWhole(), "f3"); return; }

        if (ScreenTracker.IsMenuLike(id))
        {
            var ctx = MenuModel.Build(id);
            if (ctx != null)
            {
                var parts = new List<string>();
                string title = MenuModel.Title(ctx, out _).TrimEnd('.', ' ');
                parts.Add(string.IsNullOrEmpty(ctx.Note) ? title : title + ", " + ctx.Note);

                foreach (var info in ctx.InfoTexts)
                {
#if FULL
                    string t = info == ctx.Description ? Full.FullMenu.DescriptionText(info)
                             : info == ctx.Card ? Full.FullMenu.CardForWholeScreen()
                             : InfoText(info);
#else
                    string t = InfoText(info);
#endif
                    if (!string.IsNullOrEmpty(t)) parts.Add(t);
                }

                foreach (var item in ctx.Items)
                {
                    string d = ItemReader.Describe(ctx, item, true, out _, extras: true);
                    if (!string.IsNullOrEmpty(d)) parts.Add(d);
                }
#if FULL
                if (ctx.IsPause && PauseMenu.ConditionListFull() is string list) parts.Add(list.TrimEnd('.'));
#endif

                Say(Sentences(parts), "f3");
                return;
            }
        }

        if (id == "unknown")
        {
            var texts = Probe.ActiveTexts(60)
                .Select(t => UiText.NormalizeCase(t.Text))
                .Where(t => t.Length > 0 && !UiText.IsPrefabPlaceholder(t))
                .Distinct()
                .ToList();
            Say(texts.Count == 0 ? Strings.T("screen.unknown") : Sentences(texts), "f3");
            return;
        }

        Where();
    }

    internal static string Sentences(IEnumerable<string> parts)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var raw in parts)
        {
            string p = raw?.Trim();
            if (string.IsNullOrEmpty(p)) continue;
            if (sb.Length > 0) sb.Append(EndsSentence(sb[sb.Length - 1]) ? " " : ". ");
            sb.Append(p);
        }
        if (sb.Length > 0 && !EndsSentence(sb[sb.Length - 1])) sb.Append('.');
        return sb.ToString();
    }

    private static bool EndsSentence(char c) => c == '.' || c == '?' || c == '!' || c == '…';

    private static string InfoText(GameObject go)
    {
        try
        {
            var texts = go.GetComponentsInChildren<UnityEngine.UI.Text>(false);
            var parts = new List<string>();
            foreach (var t in texts)
            {
                string s = UiText.Collapse(t.text);
                if (s.Length == 0 || UiText.IsPrefabPlaceholder(s) || UiText.IsMissingTranslation(s)) continue;
                parts.Add(Strings.TimesToWords(UiText.NormalizeCase(s)));
            }
            return string.Join(", ", parts);
        }
        catch { return null; }
    }

    public static void GameState(bool second = false)
    {
        if (InPhone) { Phone.PhoneQuestions.F4(second); return; }
        if (Gameplay.MinigameHost.Answer(4, second)) return;
        if (A11y.RealTime.SequenceHost.Answer(4, second)) return;
        if (A11y.RealTime.HerdGuide.Answer(4, second)) return;
#if FULL
        if (A11y.RealTime.EscapeGuide.Answer(4, second)) return;
        if (A11y.RealTime.GazeGuide.Answer(4, second)) return;
#endif
        if (InWalk) { Walk.WalkQuestions.F4(second); return; }
        string id = ScreenTracker.CurrentId;
#if FULL
        if ((id == "gameplay" && !SceneKind.IsCovered) || id == "menu-loading") { Say(FullScreenAnswer(id), "f4"); return; }
#endif
        if (id == "gameplay")
        {
            Say(SceneKind.IsCovered ? Story.GoalWatcher.Current() : OutOfCoverage(), "f4");
            return;
        }

        var parts = new List<string>();

        string ach = AchievementProgress();
        bool achFirst = id == "loc:" + MenuModel.AchievementsName && !string.IsNullOrEmpty(ach);
        if (achFirst) parts.Add(Strings.T("f4.achievements", ach));

        string version = GameVersion();
        if (!string.IsNullOrEmpty(version)) parts.Add(Strings.T("f4.version", version));

        parts.Add(Strings.T(GameRefs.SaveExists ? "f4.save_yes" : "f4.save_no"));

        if (!achFirst && !string.IsNullOrEmpty(ach)) parts.Add(Strings.T("f4.achievements", ach));

        string lang = LanguageNames.SpeakLanguage(GameRefs.GameLanguage, null);
        string voice = LanguageNames.SpeakVoice(GameRefs.GameVoice ?? string.Empty, null);
        parts.Add(Strings.T("f4.language", lang, voice));

        Say(string.Join(" ", parts), "f4");
    }

    public static string GameVersion()
    {
        try
        {
            var all = Resources.FindObjectsOfTypeAll<UnityEngine.UI.Text>();
            foreach (var t in all)
            {
                if (t == null || t.name != "TextVersion") continue;
                string s = UiText.Collapse(t.text);
#if FULL
                var m = System.Text.RegularExpressions.Regex.Match(s, @"^version\s+(\S+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (m.Success) return m.Groups[1].Value;
#endif
                if (s.Length > 0 && !UiText.IsPrefabPlaceholder(s)) return UiText.NormalizeCase(s);
            }
        }
        catch { }

        try { return Application.version; } catch { return null; }
    }

    private static string AchievementProgress()
    {
        try
        {
            var menu = GameRefs.Menu;
            var t = menu?.textAchievementProgress;
            if (t == null) return null;
            string s = UiText.Collapse(t.text);
#if FULL
            s = ItemReader.AchievementFraction(s) ?? s;
#endif
            return s.Length == 0 ? null : s;
        }
        catch { return null; }
    }

    private static string LanguageScreenWhere() => LanguageScreen.WhereText();
    private static string LanguageScreenFocus() => LanguageScreen.FocusText();
    private static string LanguageScreenWhole() => LanguageScreen.WholeText();
}
