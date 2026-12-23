using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Screens;

public static class LanguageScreen
{
    private const int SectionLanguages = 0;
    private const int SectionVoices = 1;
    private const int SectionApply = 2;

    private static IntPtr _picker;
    private static int _section;
    private static int _index;
    private static bool _announced;
    private static bool _hintGiven;
    private static ChangeLanguageStartButton _highlighted;
    private static int _waitFrames;

    public static bool WaitingToAnnounce { get; private set; }

    private sealed class Entry
    {
        public ChangeLanguageStartButton Button;
        public string Folder;
        public string Label;
        public string Native;
        public bool Selected;
#if FULL
        public bool Community;
#endif
    }

    public static void Tick()
    {
        var picker = ScreenTracker.CurrentId == "language" ? GameRefs.LanguagePicker : null;
        if (picker == null)
        {
            _picker = IntPtr.Zero;
            _highlighted = null;
            WaitingToAnnounce = false;
            return;
        }

        if (picker.Pointer != _picker)
        {
            _picker = picker.Pointer;
            _announced = false;
            _waitFrames = 0;
            WaitingToAnnounce = true;
#if FULL
            _noteSaid = false;
#endif
        }

        if (!_announced)
        {
            var langs = Languages(picker);
            if (langs.Count == 0 && ++_waitFrames < 120) return;

            _section = SectionLanguages;
            _index = Math.Max(0, langs.FindIndex(e => e.Selected));
            Highlight(picker);

            string prefix = ScreenTracker.ConsumePrefix() ?? Strings.T("screen.language");
            string text = prefix + " " + Strings.T("lang.section.languages") + ": " + Describe(picker);
            if (!_hintGiven && Settings.SpeakHints.Value)
            {
                text += ". " + Strings.T("lang.hint");
                _hintGiven = true;
            }
            Speech.Say(text, interrupt: true, context: "focus");
            ModLog.Line("FOCUS", $"ekran języka -> {text}");
            CursorPark.Park();
            _announced = true;
            WaitingToAnnounce = false;
            return;
        }

#if FULL
        CommunityNote(picker);
#endif
        if (Keys.Pressed(KeyCode.UpArrow)) { Step(picker, -1); return; }
        if (Keys.Pressed(KeyCode.DownArrow)) { Step(picker, +1); return; }
        if (Keys.Pressed(KeyCode.LeftArrow)) { SwitchSection(picker, -1); return; }
        if (Keys.Pressed(KeyCode.RightArrow)) { SwitchSection(picker, +1); return; }
        if (Keys.Pressed(KeyCode.Return) || Keys.Pressed(KeyCode.KeypadEnter)) { Activate(picker); return; }

        for (KeyCode k = KeyCode.A; k <= KeyCode.Z; k++)
        {
            if (!Keys.Pressed(k)) continue;
            if (Keys.Held(KeyCode.LeftAlt) || Keys.Held(KeyCode.LeftControl)) return;
            JumpToLetter(picker, (char)('a' + (k - KeyCode.A)));
            return;
        }
    }

    private static List<Entry> Languages(ChangeLanguageStart picker)
    {
        var list = new List<Entry>();
        try
        {
            var cases = picker.caseLangauge;
            var folders = picker.languages;
            string current = GameRefs.GameLanguage;
            if (cases == null) return list;
            for (int i = 0; i < cases.Count; i++)
            {
                var go = cases[i];
                if (go == null) continue;
                var btn = go.GetComponent<ChangeLanguageStartButton>();
                if (btn == null) continue;
                int idx = btn.index;
                string folder = folders != null && idx >= 0 && idx < folders.Length ? folders[idx] : null;
                string text = UiText.ChildText(go, "Text");
                list.Add(new Entry
                {
                    Button = btn,
                    Folder = folder,
                    Label = LanguageNames.SpeakLanguage(folder, text),
                    Native = UiText.Collapse(text ?? string.Empty),
                    Selected = folder != null && string.Equals(folder, current, StringComparison.OrdinalIgnoreCase),
#if FULL
                    Community = IconActive(btn),
#endif
                });
            }
        }
        catch (Exception ex) { ModLog.Verbose("LANG", "lista języków: " + ex.Message); }
        return list;
    }

    private static List<Entry> Voices(ChangeLanguageStart picker)
    {
        var list = new List<Entry>();
        try
        {
            var cases = picker.caseVoice;
            var folders = picker.voices;
            string current = GameRefs.GameVoice ?? string.Empty;
            if (cases == null) return list;
            for (int i = 0; i < cases.Count; i++)
            {
                var go = cases[i];
                if (go == null) continue;
                var btn = go.GetComponent<ChangeLanguageStartButton>();
                if (btn == null) continue;
                int idx = btn.index;
                string folder = folders != null && idx >= 0 && idx < folders.Length ? folders[idx] : string.Empty;
                folder ??= string.Empty;
                string text = UiText.ChildText(go, "Text");
                list.Add(new Entry
                {
                    Button = btn,
                    Folder = folder,
                    Label = LanguageNames.SpeakVoice(folder, text),
                    Selected = string.Equals(folder, current, StringComparison.OrdinalIgnoreCase),
#if FULL
                    Community = IconActive(btn),
#endif
                });
            }
        }
        catch (Exception ex) { ModLog.Verbose("LANG", "lista głosów: " + ex.Message); }
        return list;
    }

    private static ChangeLanguageStartButton ApplyButton(ChangeLanguageStart picker)
    {
        try
        {
            var t = picker.transform.Find("Button Apply");
            return t == null ? null : t.GetComponent<ChangeLanguageStartButton>();
        }
        catch { return null; }
    }

    private static List<Entry> SectionEntries(ChangeLanguageStart picker, int section) => section switch
    {
        SectionLanguages => Languages(picker),
        SectionVoices => Voices(picker),
        _ => new List<Entry> { new() { Button = ApplyButton(picker), Label = Strings.T("lang.apply") } },
    };

    private static string SectionName(int section) => section switch
    {
        SectionLanguages => Strings.T("lang.section.languages"),
        SectionVoices => Strings.T("lang.section.voices"),
        _ => string.Empty,
    };

    private static string Describe(ChangeLanguageStart picker)
    {
        var entries = SectionEntries(picker, _section);
        if (entries.Count == 0) return Strings.T("msg.list_empty");
        _index = Math.Clamp(_index, 0, entries.Count - 1);
        var e = entries[_index];

        if (_section == SectionApply) return e.Label;

        var parts = new List<string> { e.Label };
#if FULL
        if (e.Community) parts.Add(Strings.T("state.community"));
#endif
        if (e.Selected) parts.Add(Strings.T("state.selected"));
        if (Settings.SpeakPositionInList.Value) parts.Add(Strings.T("state.position", _index + 1, entries.Count));
        return string.Join(", ", parts);
    }

    private static void Highlight(ChangeLanguageStart picker)
    {
        var entries = SectionEntries(picker, _section);
        if (entries.Count == 0) return;
        _index = Math.Clamp(_index, 0, entries.Count - 1);
        var btn = entries[_index].Button;

        try
        {
            if (_highlighted != null && btn != null && _highlighted.Pointer != btn.Pointer)
                _highlighted.OnPointerExit(null);
        }
        catch (Exception ex) { ModLog.Call("ChangeLanguageStartButton.OnPointerExit", ex); }

        try
        {
            if (btn != null) btn.OnPointerEnter(null);
        }
        catch (Exception ex) { ModLog.Call("ChangeLanguageStartButton.OnPointerEnter", ex); }

        _highlighted = btn;
    }

    private static void Step(ChangeLanguageStart picker, int delta)
    {
        var entries = SectionEntries(picker, _section);
        if (entries.Count == 0) { Speech.Say(Strings.T("msg.list_empty"), context: "focus"); return; }
        _index = (_index + delta + entries.Count) % entries.Count;
        Highlight(picker);
        Say(Describe(picker));
    }

    private static void SwitchSection(ChangeLanguageStart picker, int delta)
    {
        _section = (_section + delta + 3) % 3;
        var entries = SectionEntries(picker, _section);
        int sel = entries.FindIndex(e => e.Selected);
        _index = sel >= 0 ? sel : 0;
        Highlight(picker);

        string name = SectionName(_section);
        string desc = Describe(picker);
        Say(string.IsNullOrEmpty(name) ? desc : name + ": " + desc);
    }

    private static void JumpToLetter(ChangeLanguageStart picker, char letter)
    {
        if (_section != SectionLanguages)
        {
            _section = SectionLanguages;
            _index = -1;
        }

        var entries = Languages(picker);
        if (entries.Count == 0) return;

        for (int step = 1; step <= entries.Count; step++)
        {
            int i = ((_index < 0 ? -1 : _index) + step + entries.Count) % entries.Count;
            if (StartsWithLetter(entries[i].Label, letter) || StartsWithLetter(entries[i].Native, letter) || StartsWithLetter(entries[i].Folder, letter))
            {
                _index = i;
                Highlight(picker);
                Say(Describe(picker));
                return;
            }
        }

        if (_index < 0) _index = 0;
        Say(Strings.T("lang.no_letter", char.ToUpperInvariant(letter)));
    }

    private static bool StartsWithLetter(string text, char letter)
    {
        if (string.IsNullOrEmpty(text)) return false;
        return char.ToLowerInvariant(text[0]) == letter;
    }

    private static void Activate(ChangeLanguageStart picker)
    {
        var entries = SectionEntries(picker, _section);
        if (entries.Count == 0) return;
        _index = Math.Clamp(_index, 0, entries.Count - 1);
        var e = entries[_index];
        if (e.Button == null) { ModLog.Warn("Ekran języka: brak przycisku pod kursorem."); return; }

        if (_section == SectionApply)
        {
            string lang = Languages(picker).FirstOrDefault(x => x.Selected)?.Label ?? GameRefs.GameLanguage;
            string voice = Voices(picker).FirstOrDefault(x => x.Selected)?.Label ?? LanguageNames.SpeakVoice(GameRefs.GameVoice ?? string.Empty, null);
            History.Add(Strings.T("hist.selected_language", lang));
            History.Add(Strings.T("hist.selected_voice", voice));
        }

        try
        {
            e.Button.OnPointerDown(null);
            ModLog.Call($"ChangeLanguageStartButton.OnPointerDown sekcja={_section} pozycja={_index + 1} {e.Folder}");
        }
        catch (Exception ex)
        {
            ModLog.Call($"ChangeLanguageStartButton.OnPointerDown sekcja={_section} pozycja={_index + 1}", ex);
            return;
        }

        if (_section == SectionApply) return;

        Say(Describe(picker));
    }

    public static string WhereText()
    {
        var picker = GameRefs.LanguagePicker;
        if (picker == null) return Strings.T("screen.language");
        if (_section == SectionApply)
            return Strings.T("screen.language") + " " + Strings.T("lang.apply") + ".";
        int n = SectionEntries(picker, _section).Count;
        return Strings.T("f1.language", SectionName(_section), Strings.Count(n, "f1.position_forms"));
    }

    public static string FocusText()
    {
        var picker = GameRefs.LanguagePicker;
        if (picker == null) return Strings.T("screen.language");
        string name = SectionName(_section);
        string desc = Describe(picker);
        return string.IsNullOrEmpty(name) ? desc : name + ": " + desc;
    }

    public static string WholeText()
    {
        var picker = GameRefs.LanguagePicker;
        if (picker == null) return Strings.T("screen.language");
        var langs = Languages(picker);
        var voices = Voices(picker);
        string lang = langs.FirstOrDefault(e => e.Selected)?.Label ?? "-";
        string voice = voices.FirstOrDefault(e => e.Selected)?.Label ?? "-";
        string whole = Strings.T("screen.language") + " "
             + Strings.T("lang.section.languages") + ": " + Strings.Count(langs.Count, "f1.position_forms") + ", " + Strings.T("state.selected") + " " + lang + ". "
             + Strings.T("lang.section.voices") + ": " + string.Join(", ", voices.Select(v => v.Label)) + "; " + Strings.T("state.selected") + " " + voice + ". "
             + Strings.T("lang.apply") + ".";
#if FULL
        string note = NoteText(picker);
        if (note != null) whole += " " + note;
#endif
        return whole;
    }
#if FULL

    private static bool _noteSaid;

    private static bool IconActive(ChangeLanguageStartButton btn)
    {
        try
        {
            var icon = btn.iconCommunity;
            return icon != null && icon.activeInHierarchy;
        }
        catch { return false; }
    }

    private static string NoteText(ChangeLanguageStart picker)
    {
        foreach (var t in new[] { SafeText(() => picker.textComLanguage), SafeText(() => picker.textComLanguageVoice) })
        {
            if (t == null) continue;
            try
            {
                if (!t.gameObject.activeInHierarchy) continue;
                string s = UiText.Collapse(t.text);
                if (s.Length == 0 || UiText.IsPrefabPlaceholder(s) || UiText.IsMissingTranslation(s)) continue;
                return UiText.NormalizeCase(s);
            }
            catch { }
        }
        return null;
    }

    private static UnityEngine.UI.Text SafeText(Func<UnityEngine.UI.Text> get)
    {
        try { return get(); } catch { return null; }
    }

    private static void CommunityNote(ChangeLanguageStart picker)
    {
        if (_noteSaid) return;
        if (Time.frameCount % 10 != 0) return;
        string note = NoteText(picker);
        if (note == null) return;
        _noteSaid = true;
        Speech.Say(note, interrupt: false, context: "lang-note");
        ModLog.Line("LANG-NOTE", "napis o tłumaczeniu fanów powiedziany (raz na ekran)");
    }

    internal static int TestSection => _section;

    internal static int TestIndex => _index;

    internal static bool TestReady => _announced && GameRefs.LanguagePicker != null;

    internal static List<(string Label, string Folder, bool Community, bool Selected)> TestEntries(int section)
    {
        var picker = GameRefs.LanguagePicker;
        if (picker == null) return new();
        return SectionEntries(picker, section).Select(e => (e.Label, e.Folder, e.Community, e.Selected)).ToList();
    }

    internal static bool TestNoteSaid => _noteSaid;
#endif

    private static void Say(string text)
    {
        Speech.Say(text, interrupt: true, context: "focus");
        ModLog.Line("FOCUS", $"ekran języka -> {text}");
    }
}
