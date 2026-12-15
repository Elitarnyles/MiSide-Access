using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;

namespace MiSideAccess.Screens;

public static class ScreenTracker
{
    public static string CurrentId { get; private set; } = string.Empty;
    public static string PreviousId { get; private set; } = string.Empty;
#if FULL

    public static int ChangeCount { get; private set; }
#endif

    private static string _pendingId;
    private static int _pendingFrames;

    private const int PrefixGraceFrames = 12;

    private const int PrefixMaxFrames = 30;

    public static bool IsMenuLike(string id) =>
        id != null && (id.StartsWith("loc:", StringComparison.Ordinal) || id == "options-list" || id.StartsWith("pause:", StringComparison.Ordinal) || id == PhotoId);

    public const string PhotoId = "photo";

    public const string EndingId = "menu-ending";

    public static bool IsPause(string id) => id != null && id.StartsWith("pause:", StringComparison.Ordinal);

    public const string LoadingPauseId = "loading-pause";

    private static bool LoadingPause()
    {
        try
        {
            var sl = WorldRefs.World?.GetComponent<Il2Cpp.Scene_Load>();
            if (sl != null && sl.loadPause) return true;
            foreach (var s in UnityEngine.Object.FindObjectsOfType<Il2Cpp.Scene_Load>())
                if (s != null && s.loadPause) return true;
        }
        catch { }
        return false;
    }

    private static void LoadingPauseKeys()
    {
        if (CurrentId != LoadingPauseId) return;
        foreach (var k in new[] { Input.Keys.ItemPrev, Input.Keys.ItemNext, Input.Keys.ItemRead, Input.Keys.ItemDescribe, Input.Keys.Use, Input.Keys.Where,
                                  Input.Keys.TurnLeft, Input.Keys.TurnRight, Input.Keys.TurnBack, Input.Keys.Crouch, Input.Keys.RemoteUse })
        {
            if (k == UnityEngine.KeyCode.None || !Input.Keys.Pressed(k)) continue;
            Speech.SayVerbatim(Strings.T("msg.busy_loading"), "screen");
            return;
        }
    }

    public static void OnScene(int buildIndex)
    {
        _finalSaid = false;
        _finalWaitFrom = -1f;
    }

    private static bool _finalSaid;
    private static float _finalWaitFrom = -1f;

    private static void FinalLate()
    {
        if (_finalSaid || CurrentId != "loc:" + MenuModel.AuthorName || _pendingId != null) { _finalWaitFrom = -1f; return; }
        float now = UnityEngine.Time.realtimeSinceStartup;
        if (_finalWaitFrom < 0f) _finalWaitFrom = now;
        if (now - _finalWaitFrom > 10f) return;
        string fin = MenuModel.FinalText(MenuModel.Build(CurrentId));
        if (fin == null) return;
        _finalSaid = true;
        ModLog.Line("MENU-FINAL", "po wejściu: " + fin);
        Speech.Say(fin, interrupt: false, context: "screen");
        History.Add(fin);
    }

    public static void Poll()
    {
        string id = Detect();
        if (id != CurrentId)
        {
            PreviousId = CurrentId;
            CurrentId = id;
#if FULL
            ChangeCount++;
#endif
            OnChanged(PreviousId, id);
            if (SceneKind.IsMenu && IsMenuLike(id)) ModLog.Line("MENU-STATE", MenuModel.DescribeState(GameRefs.Menu));
        }

        if (_pendingId != null)
        {
            _pendingFrames++;
            bool focusWaiting = FocusWatcher.WaitingForLabel || LanguageScreen.WaitingToAnnounce;
#if FULL
            focusWaiting = focusWaiting || Full.LoadingText.WaitingToAnnounce;
#endif
            if (_pendingFrames >= PrefixMaxFrames || (_pendingFrames >= PrefixGraceFrames && !focusWaiting))
            {
                string prefix = ConsumePrefix();
#if FULL
                if (!string.IsNullOrEmpty(prefix) && Scenes.Location6.Location6Keypad.EndingHolds && (CurrentId == "loading" || CurrentId == "menu-intro"))
                {
                    ModLog.Line("KP-END", $"nazwa ekranu {CurrentId} pominięta: kluczowa chwila jeszcze brzmi, a ekran zaraz minie");
                    prefix = null;
                }
#endif
                if (!string.IsNullOrEmpty(prefix)) Speech.Say(prefix, interrupt: false, context: "screen");
            }
        }

        if (SceneKind.IsMenu) FinalLate();
        LoadingPauseKeys();
    }

    private static void OnChanged(string from, string to)
    {
#if FULL
        ModLog.Line("SCREEN", $"{UI.UiText.LogName(from)} -> {UI.UiText.LogName(to)}");
#else
        ModLog.Line("SCREEN", $"{from} -> {to}");
#endif
        FocusWatcher.ResetForScreen();

#if FULL
        if (to == "menu-loading")
        {
            _pendingId = null;
            string t = Strings.T("msg.language_changing");
            Speech.Say(t, interrupt: true, context: "screen");
            return;
        }
#endif

        if (to == "gameplay")
        {
            _pendingId = null;
            if (IsPause(from) || from == PhotoId)
            {
                string text = Strings.T("msg.back_to_game");
                var mode = Gameplay.GameplayGate.ComputeNow();
                if (mode == Gameplay.GameplayMode.Phone || mode == Gameplay.GameplayMode.Name)
                    text += " " + Phone.PhoneNav.WhereText();
                else if (Gameplay.GameplayGate.IsWalkFamily(mode))
                    text += " " + Walk.WalkNav.WhereText();
                Speech.Say(text, interrupt: true, context: "screen");
                History.Add(text);
            }
            return;
        }

        if (to == "unknown" || string.IsNullOrEmpty(to)) { _pendingId = null; return; }
#if FULL
        if (to == EndingId) { _pendingId = null; return; }
#endif
        if (to == LoadingPauseId) { _pendingId = null; return; }

        _pendingId = to;
        _pendingFrames = 0;
    }

    public static string ConsumePrefix()
    {
        if (_pendingId == null) return null;
        string id = _pendingId;
        _pendingId = null;

        string name = NameOf(id, out _);
        if (string.IsNullOrEmpty(name)) return null;
        History.Add(name);
        return name;
    }

    public static bool HasPendingPrefix => _pendingId != null;

    public static string NameOf(string id, out MenuContext ctx)
    {
        ctx = null;
        switch (id)
        {
            case "logo": return Strings.T("screen.logo");
            case "language": return Strings.T("screen.language");
            case "loading": return Strings.T("screen.loading");
            case "menu-intro": return Strings.T("screen.menu_intro");
            case "starting": return Strings.T("screen.starting");
            case "gameplay": return Strings.T("screen.gameplay");
            case "unknown": return Strings.T("screen.unknown");
#if FULL
            case "menu-loading": return Strings.T("screen.menu_loading");
            case EndingId: return null;
#endif
        }

        if (IsMenuLike(id))
        {
            ctx = MenuModel.Build(id);
            if (ctx == null) return Strings.T("screen.unknown");
            string title = MenuModel.Title(ctx, out _);
            if (!string.IsNullOrEmpty(ctx.Note)) title += ", " + ctx.Note;
            title = title.TrimEnd(' ');
            title = title.EndsWith("?") || title.EndsWith("!") || title.EndsWith(".") ? title : title + ".";
            if (!_finalSaid && SceneKind.IsMenu)
            {
                string fin = MenuModel.FinalText(ctx);
                if (fin != null)
                {
                    _finalSaid = true;
                    ModLog.Line("MENU-FINAL", fin);
                    title += " " + fin;
                }
            }
            return title;
        }

        return id;
    }

    private static string Detect()
    {
        if (SceneKind.IsLogo) return "logo";

        if (SceneKind.IsLoading)
            return GameRefs.LanguagePicker != null ? "language" : "loading";

        if (SceneKind.IsMenu)
        {
            var menu = GameRefs.Menu;
            if (menu == null) return "menu-intro";

            bool skipped;
            try { skipped = menu.skiped; } catch { skipped = true; }
            if (!skipped) return "menu-intro";
#if FULL
            bool loading = false;
            try { loading = menu.loading; } catch { }
            if (loading) return "menu-loading";
            if (Full.EndingMenu.Active && !Full.EndingMenu.MenuShown) return EndingId;
#endif

            var loc = MenuModel.CurrentMenuLocation(menu);
            if (loc == null) return "unknown";

            string n = UiText(loc);
            if (n == MenuModel.NullLocationName) return "starting";
            if (n == MenuModel.OptionsChangeName) return "options-list";
            return "loc:" + n;
        }

        if (SceneKind.IsGameplay)
        {
#if FULL
            if (GameRefs.PhotoObject != null) return PhotoId;
#endif
            var pause = GameRefs.PauseObject;
            if (pause == null) return "gameplay";
            if (LoadingPause()) return LoadingPauseId;
            var loc = MenuModel.CurrentPauseLocation(pause);
            return "pause:" + (loc == null ? "" : UiText(loc));
        }

        return "unknown";
    }

    private static string UiText(UnityEngine.GameObject go) => MiSideAccess.UI.UiText.SafeName(go);
}
