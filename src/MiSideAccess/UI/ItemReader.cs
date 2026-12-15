using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Screens;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.UI;

public static class ItemReader
{
    public static string ListOriginValue;

    private static readonly HashSet<string> MissingLabelLogged = new(StringComparer.Ordinal);

    public sealed class Reading
    {
        public string Label;
        public bool Ready = true;
        public string Role;
        public string State;
        public bool ValueFirst;
        public readonly List<string> Flags = new();
        public readonly List<string> Extras = new();
#if FULL
        public readonly List<string> Notes = new();
#endif
    }

    private static readonly HashSet<string> DescribeFailLogged = new(StringComparer.Ordinal);

    public static string Describe(MenuContext ctx, MenuItem item, bool force, out bool ready, bool extras = false)
    {
        try
        {
            return DescribeCore(ctx, item, force, out ready, extras);
        }
        catch (Exception ex)
        {
            ready = true;
            string name = UiText.SafeName(item?.Go);
            if (DescribeFailLogged.Add(name))
                ModLog.Warn($"Opis pozycji \"{UiText.LogName(name)}\" się nie udał, mówię nazwę zapasową. {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}");
#if FULL
            return Strings.T("msg.unlabelled");
#else
            string pretty = UiText.Prettify(name);
            return string.IsNullOrEmpty(pretty) ? Strings.T("msg.unlabelled") : pretty;
#endif
        }
    }

    private static string DescribeCore(MenuContext ctx, MenuItem item, bool force, out bool ready, bool extras)
    {
        var r = Read(ctx, item, force, extras);
        ready = r.Ready;
        if (!r.Ready) return null;

        var parts = new List<string>(6) { r.Label };
        bool roles = Settings.SpeakRoles.Value;

        if (r.ValueFirst)
        {
            if (!string.IsNullOrEmpty(r.State)) parts.Add(r.State);
            if (roles && !string.IsNullOrEmpty(r.Role)) parts.Add(r.Role);
        }
        else
        {
            if (roles && !string.IsNullOrEmpty(r.Role)) parts.Add(r.Role);
            if (!string.IsNullOrEmpty(r.State)) parts.Add(r.State);
        }

        parts.AddRange(r.Flags);
#if FULL
        parts.AddRange(r.Notes);
#endif
        if (extras) parts.AddRange(r.Extras);

        if (Settings.SpeakPositionInList.Value && ctx != null)
        {
            int index = ctx.IndexOf(item.Ptr);
            if (index >= 0) parts.Add(Strings.T("state.position", index + 1, ctx.Items.Count));
        }

        return string.Join(", ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    public static string StateOnly(MenuContext ctx, MenuItem item)
    {
        try
        {
            var r = Read(ctx, item, force: true, extras: false);
            string flags = r.Flags.Count > 0 ? ", " + string.Join(", ", r.Flags) : string.Empty;
            return (r.State ?? string.Empty) + flags;
        }
        catch { return null; }
    }

    public static Reading Read(MenuContext ctx, MenuItem item, bool force, bool extras)
    {
        var r = new Reading();
        if (item?.Go == null) { r.Label = Strings.T("msg.unlabelled"); return r; }

        GameObject go = item.Go;
        ButtonMouseClick btn = item.Button;

        r.Label = Label(item, force, out bool ready);
        r.Ready = ready;
        if (!ready) return r;

        MenuCaseOption opt = null;
        MenuClothes_Case cloth = null;
        try { opt = go.GetComponent<MenuCaseOption>(); } catch { }
        try { cloth = go.GetComponent<MenuClothes_Case>(); } catch { }

        if (item.ListIndex >= 0)
        {
#if FULL
            if (ChildActive(go, "IconAddon")) r.Flags.Add(Strings.T("state.community"));
#endif
            if (!string.IsNullOrEmpty(ListOriginValue) && string.Equals(r.Label, ListOriginValue, StringComparison.OrdinalIgnoreCase))
                r.Flags.Add(Strings.T("state.selected"));
        }
        else if (cloth != null)
        {
            try { if (cloth.dressNow) r.State = Strings.T("state.dressed"); } catch { }
#if FULL
#else
            try { if (cloth.lockCloth) r.Flags.Add(Strings.T("state.cloth_locked")); } catch { }
#endif
        }
#if FULL
        else if (Switch(go) is MenuCaseOptionSwitch sw)
        {
            ReadSwitch(sw, r);
        }
#endif
        else if (item.Achievement)
        {
            r.Role = null;
            r.State = AchievementEntry.StateWord(go);
        }
        else if (item.ReadOnly)
        {
            r.Role = null;
        }
        else if (opt != null)
        {
            ReadOption(go, opt, r);
        }
        else if (IsLink(go, btn))
        {
            r.Role = Strings.T("role.link");
        }
        else
        {
            r.Role = Strings.T("role.button");
        }

        string progress = UiText.ChildText(go, "Text Progress");
        if (!string.IsNullOrWhiteSpace(progress) && string.IsNullOrEmpty(r.State))
        {
            r.State = UiText.Collapse(progress);
#if FULL
            r.State = AchievementFraction(r.State) ?? r.State;
#endif
        }

        if (btn != null)
        {
            bool interactable = true;
            try { interactable = btn.interactable; } catch { }
            if (!interactable) r.Flags.Add(Strings.T("state.disabled"));
        }

        if (Settings.WarnNewGameOverwrites.Value && UiText.SafeName(go) == "Button NewGame" && GameRefs.SaveExists)
            r.Flags.Add(Strings.T("state.overwrites_save"));
#if FULL
        if (Screens.Full.FullMenu.DetailsFor(go) != null) r.Notes.Add(Strings.T("msg.details_f2"));
        if (ctx != null && ctx.IsPause && UiText.SafeName(go) == "Button Exit")
        {
            string note = null;
            try { note = Scenes.SceneProfiles.Current?.PauseExitNote; } catch { }
            if (!string.IsNullOrEmpty(note)) r.Notes.Add(note);
        }
#endif

        if (extras)
        {
#if FULL
            string fps = UiText.ChildText(go, "Text FPS");
            if (fps != null && fps.Any(char.IsDigit)) AddExtra(r, fps);
#else
            AddExtra(r, UiText.ChildText(go, "Text FPS"));
#endif
            AddExtra(r, UiText.ChildText(go, "TextTranslate"));
        }

        return r;
    }

#if FULL
    public static string AchievementFraction(string s)
    {
        var m = System.Text.RegularExpressions.Regex.Match(s ?? string.Empty, @"^\s*(\d+)\s*/\s*(\d+)\s*$");
        if (!m.Success) return null;
        int got = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        int all = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        return all >= got ? Strings.T("ach.summary", got, all - got) : null;
    }

    public static MenuCaseOptionSwitch Switch(GameObject go)
    {
        try { return go == null ? null : go.GetComponent<MenuCaseOptionSwitch>(); } catch { return null; }
    }

    private static void ReadSwitch(MenuCaseOptionSwitch sw, Reading r)
    {
        MenuCaseOptionSwitch.TypeCaseSwitch kind;
        try { kind = sw.typeCase; } catch { r.Role = Strings.T("role.button"); return; }
        switch (kind)
        {
            case MenuCaseOptionSwitch.TypeCaseSwitch.toggle:
            {
                r.Role = Strings.T("role.toggle");
                bool on = false;
                try
                {
                    var img = sw.toggleImage;
                    var sp = img == null ? null : img.sprite;
                    if (sp != null && sw.toggleOn != null && sp.Pointer == sw.toggleOn.Pointer) on = true;
                    else if (sp != null && sw.toggleOff != null && sp.Pointer == sw.toggleOff.Pointer) on = false;
                    else on = sw.toggle;
                }
                catch { try { on = sw.toggle; } catch { } }
                r.State = on ? Strings.T("state.on") : Strings.T("state.off");
                return;
            }
            case MenuCaseOptionSwitch.TypeCaseSwitch.slider:
            {
                r.Role = Strings.T("role.slider");
                try
                {
                    var s = sw.slider;
                    if (s != null) r.State = Lang.Num(Math.Round(s.value, 2).ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                catch { }
                return;
            }
            default:
            {
                r.Role = Strings.T("role.counter");
                try
                {
                    var t = sw.volumeText;
                    string v = t == null ? null : UiText.Collapse(t.text);
                    if (!string.IsNullOrEmpty(v)) r.State = System.Text.RegularExpressions.Regex.Replace(v, @"(\d+)\s*/\s*(\d+)", Strings.T("fmt.of"));
                }
                catch { }
                return;
            }
        }
    }

    private static bool ChildActive(GameObject go, string path)
    {
        try
        {
            var t = go.transform.Find(path);
            return t != null && t.gameObject.activeInHierarchy;
        }
        catch { return false; }
    }
#endif

    private static void AddExtra(Reading r, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string clean = UiText.Collapse(text).Replace("[", "").Replace("]", "").Trim();
        if (clean.Length == 0 || UiText.IsPrefabPlaceholder(clean)) return;
        r.Extras.Add(UiText.NormalizeCase(clean));
    }

    private static void ReadOption(GameObject go, MenuCaseOption opt, Reading r)
    {
        MenuCaseOption.TypeCaseOption kind;
        try { kind = opt.option; } catch { r.Role = Strings.T("role.button"); return; }

        switch (kind)
        {
            case MenuCaseOption.TypeCaseOption.Resolution:
                r.Role = Strings.T("role.list");
                r.ValueFirst = true;
                r.State = UiText.SpeakRatio(UiText.Collapse(UiText.ChildText(go, "Text Resolution") ?? string.Empty));
                return;

            case MenuCaseOption.TypeCaseOption.Language:
                r.Role = Strings.T("role.list");
                r.ValueFirst = true;
                r.State = LanguageNames.SpeakLanguage(GameRefs.GameLanguage, UiText.ChildText(go, "Text Language"));
                return;

            case MenuCaseOption.TypeCaseOption.LanguageVoice:
                r.Role = Strings.T("role.list");
                r.ValueFirst = true;
                r.State = LanguageNames.SpeakVoice(GameRefs.GameVoice ?? string.Empty, UiText.ChildText(go, "Text Language"));
                return;

            case MenuCaseOption.TypeCaseOption.Loadgame:
            case MenuCaseOption.TypeCaseOption.ExitGame:
                r.Role = Strings.T("role.button");
                return;
        }

        Slider slider = null;
        try { slider = opt.slider; } catch { }
        if (slider != null)
        {
            r.Role = Strings.T("role.slider");
            r.State = SliderValue(opt, slider);
            return;
        }

        if (HasToggle(go, opt))
        {
            r.Role = Strings.T("role.toggle");
            r.State = ToggleOn(go, opt) ? Strings.T("state.on") : Strings.T("state.off");
            return;
        }

        r.Role = Strings.T("role.button");
    }

    public static string SliderValue(MenuCaseOption opt, Slider slider)
    {
        try
        {
            var ts = opt.textSlider;
            if (ts != null)
            {
                string t = UiText.Collapse(ts.text);
                if (t.Length > 0 && !UiText.IsPrefabPlaceholder(t)) return UiText.NormalizeCase(t);
            }
        }
        catch { }

        try
        {
            float v = slider.value;
            return slider.wholeNumbers
                ? ((int)Math.Round(v)).ToString(System.Globalization.CultureInfo.InvariantCulture)
                : Lang.Num(Math.Round(v, 2).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        catch { return string.Empty; }
    }

    public static bool HasToggle(GameObject go, MenuCaseOption opt)
    {
        try { if (opt.toggleImg != null) return true; } catch { }
        try { return go.transform.Find("Case/CaseCheck") != null; } catch { return false; }
    }

    public static bool ToggleOn(GameObject go, MenuCaseOption opt)
    {
        Image img = null;
        try { var ti = opt.toggleImg; if (ti != null) img = ti.GetComponent<Image>(); } catch { }
        if (img == null)
        {
            try { var t = go.transform.Find("Case/CaseCheck"); if (t != null) img = t.GetComponent<Image>(); } catch { }
        }

        if (img != null)
        {
            try
            {
                var sp = img.sprite;
                var yes = opt.spriteToggleY;
                var no = opt.spriteToggleN;
                if (sp != null && yes != null && sp.Pointer == yes.Pointer) return true;
                if (sp != null && no != null && sp.Pointer == no.Pointer) return false;
            }
            catch { }
        }

        try { return opt.toggleActive != 0; }
        catch { return false; }
    }

    public static bool IsLink(GameObject go, ButtonMouseClick btn)
    {
        try { if (go.GetComponent<ButtonURL>() != null) return true; } catch { }
        foreach (string m in ClickMethods(btn))
            if (m == "ButtonURL") return true;
        return false;
    }

    public static List<string> ClickMethods(ButtonMouseClick btn)
    {
        var list = new List<string>();
        if (btn == null) return list;
        try
        {
            var ev = btn.eventClick;
            if (ev == null) return list;
            int n = ev.GetPersistentEventCount();
            for (int i = 0; i < n; i++)
            {
                try { list.Add(ev.GetPersistentMethodName(i) ?? string.Empty); } catch { }
            }
        }
        catch { }
        return list;
    }

    public static string RawText(MenuItem item)
    {
        GameObject go = item?.Go;
        if (go == null) return null;

        if (item.ListIndex >= 0) return UiText.ChildText(go, "Text") ?? item.ListText;

        string t = UiText.ChildText(go, "Text");
        if (t != null) return t;
        t = UiText.ChildText(go, "Mask/Text");
        if (t != null) return t;
        t = UiText.ChildText(go, "TextName");
        if (t != null) return t;
        t = UiText.OwnText(go);
        if (t != null) return t;

        try
        {
            var any = go.GetComponentInChildren<Text>(false);
            return any == null ? null : any.text;
        }
        catch { return null; }
    }

    public static string Label(MenuItem item, bool force, out bool ready)
    {
        ready = true;
        GameObject go = item.Go;

        if (item.Achievement) return AchievementEntry.Label(go, force, out ready);

        string name = UiText.SafeName(go);

        if (Strings.TryUiLabel(name, out string over)) return over;

        string raw = RawText(item);

        if (item.ListIndex >= 0)
        {
#if FULL
            string mapped = LanguageNames.TryListEntry(item.ListValue, raw ?? item.ListText, item.VoiceList);
#else
            string mapped = LanguageNames.TryListEntry(item.ListValue, raw ?? item.ListText);
#endif
            if (mapped != null) return mapped;
        }

#if FULL
        if (IsOnlyQuestionMarks(raw) && (UiText.Collapse(raw).Length >= 5 || !Interactable(item.Button)))
            return Strings.T("ach.hidden_name");
#endif
        if (UiText.IsLockedMarker(raw)) return Strings.T("state.locked_item");

        string clean = UiText.Collapse(raw ?? string.Empty);
        if (clean.Length == 0) return Missing(name);

        if (UiText.IsPrefabPlaceholder(clean) || UiText.IsMissingTranslation(clean))
        {
            if (!force) { ready = false; return null; }
            return Missing(name);
        }

        return UiText.SpeakRatio(UiText.NormalizeCase(clean));
    }

    private static string Missing(string name)
    {
        if (MissingLabelLogged.Add(name))
            ModLog.Warn($"Brak etykiety dla \"{UiText.LogName(name)}\". Dodaj wiersz ui.<nazwa obiektu> = … w pliku tekstów moda; nazwę i gotowy wiersz poda zrzut F10.");
#if FULL
        return Strings.T("msg.unlabelled");
#else
        string pretty = UiText.Prettify(name);
        return string.IsNullOrEmpty(pretty) ? Strings.T("msg.unlabelled") : pretty;
#endif
    }
#if FULL

    private static bool Interactable(ButtonMouseClick b)
    {
        if (b == null) return true;
        try { return b.interactable; } catch { return true; }
    }

    public static bool IsOnlyQuestionMarks(string raw)
    {
        string t = UiText.Collapse(raw ?? string.Empty);
        return t.Length >= 3 && t.All(c => c == '?');
    }
#endif
}
