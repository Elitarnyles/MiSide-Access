using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Screens;

public sealed class MenuItem
{
    public GameObject Go;
    public ButtonMouseClick Button;

    public int ListIndex = -1;

    public string ListValue;

    public string ListText;

    public bool ReadOnly;

    public bool Achievement;
#if FULL

    public bool VoiceList;
#endif

    public IntPtr Ptr => Go == null ? IntPtr.Zero : Go.Pointer;

    public string Name => UiText.SafeName(Go);

    public string LogName => UiText.LogName(Name);
}

public sealed class MenuContext
{
    public string ScreenId;
    public bool IsPause;
    public bool IsOptionsList;
    public bool IsClothes;
    public ButtonMouseMenu Bmm;
    public GameObject Root;
    public GameObject Location;
    public GameObject TitleGo;
    public string TitleFallbackKey;
    public ButtonMouseClick Back;
    public Interface_ChangeScreenButton List;
    public readonly List<MenuItem> Items = new();

    public readonly List<GameObject> InfoTexts = new();

    public string Note;
#if FULL

    public GameObject Description;

    public GameObject Card;

    public bool IsPhoto;
#endif

    public int IndexOf(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero) return -1;
        for (int i = 0; i < Items.Count; i++)
            if (Items[i].Ptr == ptr) return i;
        return -1;
    }

    public MenuItem ItemFor(GameObject go) => go == null ? null : Items.ElementAtOrDefault(IndexOf(go.Pointer));
}

public static class MenuModel
{
    public const string OptionsChangeName = "Location OptionsChange";
    public const string NullLocationName = "Location null";
    public const string ClothesName = "Location Clothes";
    public const string AchievementsName = "Location Achievements";
    public const string PauseMainName = "Location Menu";

    private static GameObject _scannedLocation;
    private static int _scannedAt = int.MinValue / 2;

    private const int LocationScanFrames = 30;

    public static void ResetCache()
    {
        _scannedLocation = null;
        _scannedAt = int.MinValue / 2;
        _lastAchievementList = null;
    }

    public static GameObject CurrentMenuLocation(Il2Cpp.Menu menu)
    {
        if (menu == null) return null;
        try
        {
            var ending = PlayerLeaving() ? null : EndingLocation(menu);
            if (ending != null) return ending;

            var fromFocus = LocationOf(GameRefs.MenuButtons?.caseChangeNow);
            if (fromFocus != null) return fromFocus;

            var last = menu.objectLocationLast;
            if (last != null && last.activeInHierarchy) return last;

            int frame = Time.frameCount;
            if (frame - _scannedAt >= LocationScanFrames)
            {
                _scannedAt = frame;
                _scannedLocation = null;
                var all = UnityEngine.Object.FindObjectsOfType<MenuLocation>();
                if (all != null)
                {
                    foreach (var ml in all)
                    {
                        if (ml != null && ml.active && ml.gameObject.activeInHierarchy)
                        {
                            _scannedLocation = ml.gameObject;
                            break;
                        }
                    }
                }
            }

            if (_scannedLocation != null && _scannedLocation.activeInHierarchy) return _scannedLocation;
            return last;
        }
        catch { return null; }
    }

    public static GameObject EndingLocation(Il2Cpp.Menu menu)
    {
#if DEMO
        if (menu == null) return null;
        try
        {
            var a = menu.firstLocationAuthors;
            if (a == null || !a.activeInHierarchy) return null;
            var t = a.transform.Find("GameFinal");
            return t != null && t.gameObject.activeInHierarchy ? a : null;
        }
        catch { return null; }
#else
        return null;
#endif
    }

    private static float _leaveKeyAt = float.NegativeInfinity;
    private static int _leaveKeyFrame = -1;

    public static bool PlayerLeaving()
    {
        float now = Time.realtimeSinceStartup;
        int f = Time.frameCount;
        if (f != _leaveKeyFrame)
        {
            _leaveKeyFrame = f;
            try
            {
                if (MiSideAccess.Input.Keys.Pressed(KeyCode.Return) || MiSideAccess.Input.Keys.Pressed(KeyCode.KeypadEnter)
                    || MiSideAccess.Input.Keys.Pressed(MiSideAccess.Input.Keys.Back) || MiSideAccess.Input.Keys.Pressed(KeyCode.Escape)
                    || UnityEngine.Input.GetMouseButtonDown(0))
                    _leaveKeyAt = now;
            }
            catch { }
        }
        return now - _leaveKeyAt < 3f && now >= _leaveKeyAt;
    }

    public static string DescribeState(Il2Cpp.Menu menu)
    {
        if (menu == null) return "brak Menu";
        var parts = new List<string>();
        try
        {
            var all = UnityEngine.Object.FindObjectsOfType<MenuLocation>();
            if (all != null)
                foreach (var ml in all)
#if FULL
                    if (ml != null) parts.Add($"{UiText.LogName(UiText.SafeName(ml.gameObject))} czynna (flaga {(ml.active ? 1 : 0)})");
#else
                    if (ml != null) parts.Add($"{UiText.SafeName(ml.gameObject)} czynna (flaga {(ml.active ? 1 : 0)})");
#endif
        }
        catch { }
        try
        {
            var last = menu.objectLocationLast;
#if FULL
            parts.Add("ostatnia: " + (last == null ? "brak" : UiText.LogName(UiText.SafeName(last)) + (last.activeInHierarchy ? "" : " (ukryta)")));
#else
            parts.Add("ostatnia: " + (last == null ? "brak" : UiText.SafeName(last) + (last.activeInHierarchy ? "" : " (ukryta)")));
#endif
        }
        catch { }
        try { parts.Add("napis końcowy: " + (EndingLocation(menu) != null ? "na ekranie" : "nie")); } catch { }
        try
        {
            var cur = GameRefs.MenuButtons?.caseChangeNow;
            parts.Add("zaznaczenie: " + (cur == null ? "brak" : UiText.PathOf(cur) + (cur.activeInHierarchy ? "" : " (ukryte)")));
        }
        catch { }
        return string.Join("; ", parts);
    }

    private static GameObject LocationOf(GameObject go)
    {
        if (go == null) return null;
        try
        {
            Transform t = go.transform;
            for (int depth = 0; t != null && depth < 12; depth++, t = t.parent)
            {
                if (t.GetComponent<MenuLocation>() == null) continue;
                return t.gameObject.activeInHierarchy ? t.gameObject : null;
            }
        }
        catch { }
        return null;
    }

    public static GameObject CurrentPauseLocation(GameObject fastMenu)
    {
        if (fastMenu == null) return null;
        try
        {
            Transform buttons = fastMenu.transform.Find("Buttons");
            if (buttons == null) return null;

            GameObject main = null;
            for (int i = 0; i < buttons.childCount; i++)
            {
                var c = buttons.GetChild(i).gameObject;
                if (!c.activeInHierarchy) continue;
                if (!c.name.StartsWith("Location", StringComparison.Ordinal)) continue;
                if (c.name == PauseMainName) { main = c; continue; }
                return c;
            }
            return main;
        }
        catch { return null; }
    }

    public static MenuContext Build(string screenId)
    {
        if (string.IsNullOrEmpty(screenId)) return null;
        if (screenId.StartsWith("pause:", StringComparison.Ordinal)) return BuildPause(screenId);
#if FULL
        if (screenId == ScreenTracker.PhotoId) return BuildPhoto(screenId);
#endif
        if (screenId.StartsWith("loc:", StringComparison.Ordinal) || screenId == "options-list") return BuildMenu(screenId);
        return null;
    }

    private static MenuContext BuildMenu(string screenId)
    {
        var menu = GameRefs.Menu;
        if (menu == null) return null;
        var loc = CurrentMenuLocation(menu);
        if (loc == null) return null;

        var ctx = new MenuContext
        {
            ScreenId = screenId,
            Bmm = GameRefs.MenuButtons,
            Root = menu.gameObject,
            Location = loc,
            TitleFallbackKey = "screen." + loc.name,
            IsOptionsList = loc.name == OptionsChangeName,
            IsClothes = loc.name == ClothesName,
        };

        MenuLocation ml = null;
        try { ml = loc.GetComponent<MenuLocation>(); } catch { }
        if (ml != null)
        {
            try
            {
                var back = ml.buttonBack;
                if (back != null) ctx.Back = back.GetComponent<ButtonMouseClick>();
            }
            catch { }

            Il2CppSystem.Collections.Generic.List<RectTransform> objects = null;
            try { objects = ml.objects; } catch { }
            if (objects != null)
            {
                for (int i = 0; i < objects.Count; i++)
                {
                    RectTransform rect;
                    try { rect = objects[i]; } catch { continue; }
                    if (rect == null) continue;
                    AddObject(ctx, rect.gameObject);
                }
            }
        }

        if (ctx.IsClothes) AddClothes(ctx);
#if FULL
        if (ctx.IsClothes) KeepLast(ctx);
        AddFullExtras(ctx);
        Dedupe(ctx);
#endif
        return ctx;
    }

#if FULL
    private const string AuthorCreditsPath = "Canvas/Location Author";

    private static void AddFullExtras(MenuContext ctx)
    {
        try
        {
            if (!ctx.IsPause)
            {
                var card = Full.FullMenu.CardObject();
                if (card != null) { ctx.Card = card; ctx.InfoTexts.Insert(0, card); }
            }
            if (UiText.SafeName(ctx.Location) == AuthorName)
            {
                var credits = ctx.Root.transform.Find(AuthorCreditsPath);
                if (credits != null && credits.gameObject.activeInHierarchy) ctx.InfoTexts.Add(credits.gameObject);
            }
            if (ctx.IsOptionsList)
            {
                var addon = ctx.Location.transform.Find("TextAddon");
                if (addon != null && addon.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(UiText.OwnText(addon.gameObject)))
                    ctx.InfoTexts.Add(addon.gameObject);
            }
        }
        catch { }
    }

    private static bool AddChildButton(MenuContext ctx, GameObject go)
    {
        try
        {
            var t = go.transform.Find("Button");
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            var b = t.GetComponent<ButtonMouseClick>();
            if (b == null) return false;
            ctx.Items.Add(new MenuItem { Go = t.gameObject, Button = b });
            return true;
        }
        catch { return false; }
    }

    private static void AddButtonsContainer(MenuContext ctx, GameObject container)
    {
        MenuItem back = null;
        try
        {
            Transform t = container.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i).gameObject;
                if (!c.activeInHierarchy) continue;
                var b = c.GetComponent<ButtonMouseClick>();
                if (b == null) continue;
                var item = new MenuItem { Go = c, Button = b };
                if (c.name == "Button Back") back = item; else ctx.Items.Add(item);
            }
        }
        catch { }
        if (back != null) ctx.Items.Add(back);
    }

    private static void Dedupe(MenuContext ctx)
    {
        var seen = new HashSet<IntPtr>();
        ctx.Items.RemoveAll(i => i.Ptr != IntPtr.Zero && !seen.Add(i.Ptr));
    }

    private static void KeepLast(MenuContext ctx)
    {
        var last = new Dictionary<IntPtr, int>();
        for (int i = 0; i < ctx.Items.Count; i++) last[ctx.Items[i].Ptr] = i;
        var kept = ctx.Items.Where((it, i) => it.Ptr == IntPtr.Zero || last[it.Ptr] == i).ToList();
        ctx.Items.Clear();
        ctx.Items.AddRange(kept);
    }

    private static MenuContext BuildPhoto(string screenId)
    {
        var root = GameRefs.PhotoObject;
        if (root == null) return null;
        Transform left = null;
        try { left = root.transform.Find("InterfaceLeft"); } catch { }
        if (left == null) return null;

        var ctx = new MenuContext
        {
            ScreenId = screenId,
            IsPhoto = true,
            Root = root,
            Location = left.gameObject,
            TitleFallbackKey = "screen.photo",
        };
        try { ctx.Bmm = root.GetComponent<ButtonMouseMenu>(); } catch { }
        try
        {
            for (int i = 0; i < left.childCount; i++)
            {
                var c = left.GetChild(i).gameObject;
                if (!c.activeInHierarchy) continue;
                ButtonMouseClick b = null;
                try { b = c.GetComponent<ButtonMouseClick>(); } catch { }
                if (b != null)
                {
                    ctx.Items.Add(new MenuItem { Go = c, Button = b });
                    if (c.name == "Button Back") ctx.Back = b;
                    continue;
                }
                if (HasAnyText(c)) ctx.InfoTexts.Add(c);
            }
        }
        catch { }
        try
        {
            var pm = root.GetComponent<PhotoModeMain>();
            if (pm != null && pm.hideInterface) ctx.Note = Strings.T("msg.photo_hidden");
        }
        catch { }
        return ctx;
    }
#endif

    private static MenuContext BuildPause(string screenId)
    {
        var pause = GameRefs.PauseObject;
        if (pause == null) return null;
        var loc = CurrentPauseLocation(pause);
        if (loc == null) return null;

        var ctx = new MenuContext
        {
            ScreenId = screenId,
            IsPause = true,
            Root = pause,
            Location = loc,
            TitleFallbackKey = loc.name == PauseMainName ? "screen.pause" : "screen." + loc.name,
            IsOptionsList = loc.name == OptionsChangeName,
        };
        try { ctx.Bmm = pause.GetComponent<ButtonMouseMenu>(); } catch { }

        try
        {
            Transform t = loc.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i).gameObject;
                string n = c.name;
                if (n == "FrameHint" || n == "Scroll View Dialogue") continue;
                AddObject(ctx, c);
            }

            var back = t.Find("Button Back");
            if (back != null && back.gameObject.activeInHierarchy)
                ctx.Back = back.GetComponent<ButtonMouseClick>();
        }
        catch { }

        if (loc.name == PauseMainName) { ctx.TitleGo = null; ctx.InfoTexts.Clear(); }
        return ctx;
    }

    private static void AddObject(MenuContext ctx, GameObject go)
    {
        if (go == null) return;
        bool active;
        try { active = go.activeInHierarchy; } catch { return; }
        if (!active) return;

        string name = UiText.SafeName(go);
        if (name == "-") return;

        ButtonMouseClick btn = null;
        try { btn = go.GetComponent<ButtonMouseClick>(); } catch { }

        if (btn != null)
        {
            ctx.Items.Add(new MenuItem { Go = go, Button = btn });
            return;
        }

#if FULL
        if (AddChildButton(ctx, go)) return;
        if (name == "Buttons") { AddButtonsContainer(ctx, go); return; }
        if (name == "Case Description")
        {
            ctx.Description = go;
            ctx.InfoTexts.Add(go);
            return;
        }
#endif

        if (name == "Scroll View")
        {
            if (ctx.IsOptionsList) AddOptionsList(ctx);
            else AddScrollContent(ctx, go);
            return;
        }

        bool hasText = UiText.OwnText(go) != null;
        if (hasText && ctx.TitleGo == null && ctx.Items.Count == 0) { ctx.TitleGo = go; return; }
        if (hasText || HasAnyText(go)) ctx.InfoTexts.Add(go);
    }

    private static bool HasAnyText(GameObject go)
    {
        try
        {
            var texts = go.GetComponentsInChildren<UnityEngine.UI.Text>(false);
            return texts != null && texts.Length > 0;
        }
        catch { return false; }
    }

    private static void AddOptionsList(MenuContext ctx)
    {
        var list = GameRefs.FindOptionsList(ctx.Location) ?? GameRefs.FindOptionsList(ctx.Root);
        ctx.List = list;
        if (list == null) return;

        try
        {
            var buttons = list.buttonsNow;
            var infos = list.casesButton;
            if (buttons == null) return;
            for (int i = 0; i < buttons.Count; i++)
            {
                GameObject b = buttons[i];
                if (b == null || !b.activeInHierarchy) continue;
                var item = new MenuItem { Go = b, ListIndex = i };
                try { item.Button = b.GetComponent<ButtonMouseClick>(); } catch { }
                if (infos != null && i < infos.Count && infos[i] != null)
                {
                    try { item.ListValue = infos[i].value_string; } catch { }
                    try { item.ListText = infos[i].buttonText; } catch { }
                }
                ctx.Items.Add(item);
            }
        }
        catch { }
#if FULL
        bool voices = ctx.Items.Any(i => i.ListIndex >= 0
            && ((LanguageNames.IsVoiceFolder(i.ListValue) && !LanguageNames.IsLanguageFolder(i.ListValue))
                || LanguageNames.IsVoiceOnlyText(i.ListText) || LanguageNames.IsVoiceOnlyText(UiText.ChildText(i.Go, "Text"))));
        if (voices) foreach (var i in ctx.Items) if (i.ListIndex >= 0) i.VoiceList = true;
#endif
    }

    private static void AddScrollContent(MenuContext ctx, GameObject scroll)
    {
        int before = ctx.Items.Count;
        bool achievements = UiText.SafeName(ctx.Location) == AchievementsName;
        try
        {
            Transform content = scroll.transform.Find("Viewport/Content");
            if (content != null)
            {
                for (int i = 0; i < content.childCount; i++)
                {
                    var c = content.GetChild(i).gameObject;
                    if (!c.activeInHierarchy) continue;
                    if (c.name == "Change" || c.name == "ChangeTarget") continue;

                    ButtonMouseClick btn = null;
                    try { btn = c.GetComponent<ButtonMouseClick>(); } catch { }
#if FULL
                    ctx.Items.Add(new MenuItem { Go = c, Button = btn, ReadOnly = achievements, Achievement = achievements && AchievementEntry.Is(c) });
#else
                    ctx.Items.Add(new MenuItem { Go = c, Button = btn, ReadOnly = true, Achievement = achievements && AchievementEntry.Is(c) });
#endif
                }
            }
        }
        catch { }

        if (ctx.Items.Count == before) { ctx.Note = Strings.T("msg.list_empty"); return; }
        if (achievements) AchievementSummary(ctx, before);
    }

    private static string _lastAchievementList;

    private static void AchievementSummary(MenuContext ctx, int from)
    {
        int total = 0, got = 0, hidden = 0;
        bool allKnown = true;
        for (int i = from; i < ctx.Items.Count; i++)
        {
            var it = ctx.Items[i];
            if (!it.Achievement) continue;
            total++;
            bool? g = AchievementEntry.Got(it.Go);
            if (g == null) allKnown = false;
            else if (g.Value) got++;
            if (AchievementEntry.NameHidden(it.Go)) hidden++;
        }
        if (total == 0) return;
        if (allKnown) ctx.Note = Strings.T("ach.summary", got, total - got);

        string line = $"wpisów {total}, zdobyte według ikon {got}{(allKnown ? "" : " (nie każdą ikonę dało się odczytać)")}, z nazwą ukrytą („???”) {hidden}";
        if (line != _lastAchievementList)
        {
            _lastAchievementList = line;
            ModLog.Line("ACH-LIST", line);
        }
    }

    private static void AddClothes(MenuContext ctx)
    {
        try
        {
            var clothes = ctx.Location.GetComponent<MenuClothes>();
            var cases = clothes?.casesCloth;
            if (cases != null)
            {
                for (int i = 0; i < cases.Count; i++)
                {
                    var c = cases[i];
                    if (c == null || !c.activeInHierarchy) continue;
                    ButtonMouseClick btn = null;
                    try { btn = c.GetComponent<ButtonMouseClick>(); } catch { }
                    ctx.Items.Add(new MenuItem { Go = c, Button = btn });
                }
            }
        }
        catch { }

        try
        {
            Transform buttons = ctx.Location.transform.Find("Buttons");
            if (buttons == null) return;
            MenuItem back = null;
            foreach (string name in new[] { "Button Left", "Button Right", "Button Animation", "Button Back" })
            {
                Transform t = buttons.Find(name);
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                var btn = t.GetComponent<ButtonMouseClick>();
                if (btn == null) continue;
                var item = new MenuItem { Go = t.gameObject, Button = btn };
                if (name == "Button Back") back = item; else ctx.Items.Add(item);
            }
            if (back != null) ctx.Items.Add(back);
        }
        catch { }
    }

    public static string Title(MenuContext ctx, out bool ready)
    {
        ready = true;
        if (ctx == null) return string.Empty;

        if (ctx.IsOptionsList)
        {
            string t = UiText.ChildText(ctx.Location, "TextLocation");
            if (!string.IsNullOrWhiteSpace(t) && !UiText.IsPrefabPlaceholder(t) && !UiText.IsMissingTranslation(t))
                return UiText.NormalizeCase(t);
            ready = string.IsNullOrWhiteSpace(t) ? true : false;
            return Strings.T("screen.options_list");
        }

        if (ctx.TitleGo != null)
        {
            string raw = UiText.OwnText(ctx.TitleGo);
            if (!string.IsNullOrWhiteSpace(raw) && !UiText.IsPrefabPlaceholder(raw) && !UiText.IsMissingTranslation(raw))
                return UiText.NormalizeCase(raw).TrimEnd('.');
            ready = false;
        }

#if FULL
        return Strings.Has(ctx.TitleFallbackKey) ? Strings.T(ctx.TitleFallbackKey) : Strings.T("screen.untitled");
#else
        return Strings.Has(ctx.TitleFallbackKey)
            ? Strings.T(ctx.TitleFallbackKey)
            : UiText.Prettify(UiText.SafeName(ctx.Location));
#endif
    }

    public static int SelectableCount(MenuContext ctx) => ctx?.Items.Count(i => i.Button != null) ?? 0;

    public const string AuthorName = "Location Author";

    public static string FinalText(MenuContext ctx)
    {
        var loc = ctx?.Location;
        if (loc == null || UiText.SafeName(loc) != AuthorName) return null;
        try
        {
            var t = loc.transform.Find("GameFinal");
#if FULL
            if (t == null && ctx.Root != null) t = ctx.Root.transform.Find(AuthorCreditsPath + "/GameFinal");
#endif
            if (t == null || !t.gameObject.activeInHierarchy) return null;
            var texts = t.GetComponentsInChildren<UnityEngine.UI.Text>(false);
            var parts = new List<string>();
            foreach (var tx in texts)
            {
                string s = UiText.Collapse(tx.text);
                if (s.Length == 0 || UiText.IsPrefabPlaceholder(s) || UiText.IsMissingTranslation(s)) continue;
                parts.Add(Strings.TimesToWords(UiText.NormalizeCase(s)).TrimEnd('.'));
            }
            if (parts.Count == 0) return null;
            return string.Join(" ", parts.Select(p => p.EndsWith("!") || p.EndsWith("?") ? p : p + "."));
        }
        catch { return null; }
    }
}
