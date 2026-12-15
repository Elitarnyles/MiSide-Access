#if FULL
using System.Text;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Screens.Full;

public static class LoadingText
{
    public static bool WaitingToAnnounce { get; private set; }

    public static bool WarningSaidThisRun { get; private set; }

    public static int WarningSaidCount { get; private set; }

    public static int LoadingScreens { get; private set; }

    public static string LastWarningOnScreen { get; private set; }

    public static string LastWarningSaid { get; private set; }

    public static int WarningChanges { get; private set; }

    private static bool _onScreen;
    private static bool _announced;
    private static int _frames;
    private static string _lastText;
    private static int _textChanges;
    private static string _warningShown;

    private const int WaitFrames = 24;

    public static void Tick()
    {
        if (ScreenTracker.CurrentId != "loading")
        {
            _onScreen = false;
            WaitingToAnnounce = false;
            return;
        }

        if (!_onScreen)
        {
            _onScreen = true;
            _announced = false;
            _frames = 0;
            _lastText = null;
            _textChanges = 0;
            _warningShown = null;
            LoadingScreens++;
            WaitingToAnnounce = true;
        }

        _frames++;
        string screenWarning = ScreenWarning();
        string text = Loading();

        if (!_announced)
        {
            if (screenWarning == null && _frames < WaitFrames) return;
            Announce(screenWarning, text);
            return;
        }

        if (_frames % 5 != 0) return;

        if (_warningShown != null && screenWarning != null && screenWarning != _warningShown)
        {
            _warningShown = screenWarning;
            WarningChanges++;
            if (LastWarningSaid != null && Contains(LastWarningSaid, screenWarning))
            {
                ModLog.Line("LOADING-TEXT", $"ostrzeżenie zmieniło się na ekranie (zmiana nr {WarningChanges}, ekran nr {LoadingScreens}) na tekst już powiedziany ({WarningLanguage(screenWarning)}); bez powtórki");
            }
            else
            {
                string w = Spoken(screenWarning);
                LastWarningOnScreen = screenWarning;
                LastWarningSaid = w;
                Speech.Say(w, interrupt: false, context: "loading-text");
                History.Add(w);
                ModLog.Line("LOADING-TEXT", $"ostrzeżenie zmieniło się na ekranie (zmiana nr {WarningChanges}, ekran nr {LoadingScreens}); nowa wersja powiedziana ({WarningLanguage(screenWarning)})");
            }
        }

        if (text == null || text == _lastText) return;
        _lastText = text;
        _textChanges++;
        if (Scenes.Location6.Location6Keypad.EndingHolds) { ModLog.Line("KP-END", "zmiana napisu ładowania pominięta: kluczowa chwila jeszcze brzmi"); return; }
        Speech.Say(text, interrupt: false, context: "loading-text");
        History.Add(text);
        ModLog.Line("LOADING-TEXT", $"napis ładowania zmienił się (zmiana nr {_textChanges} na tym ekranie, ekran nr {LoadingScreens})");
    }

    private static void Announce(string screenWarning, string text)
    {
        _announced = true;
        WaitingToAnnounce = false;

        var parts = new List<string>();
        string prefix = ScreenTracker.ConsumePrefix();
        if (!string.IsNullOrEmpty(prefix)) parts.Add(prefix);

        bool sayWarning = screenWarning != null && (!WarningSaidThisRun || Settings.LoadingWarningEveryTime.Value);
        string spoken = null;
        if (sayWarning)
        {
            spoken = Spoken(screenWarning);
            parts.Add(spoken);
            WarningSaidThisRun = true;
            WarningSaidCount++;
            _warningShown = screenWarning;
            LastWarningOnScreen = screenWarning;
            LastWarningSaid = spoken;
        }
        if (text != null)
        {
            parts.Add(text);
            _lastText = text;
        }
        if (parts.Count == 0) return;

        string all = Questions.Sentences(parts);
        if (!sayWarning && Scenes.Location6.Location6Keypad.EndingHolds)
        {
            ModLog.Line("KP-END", "zdanie ekranu wczytywania pominięte: kluczowa chwila jeszcze brzmi, a ekran zaraz minie");
            return;
        }
        Speech.Say(all, interrupt: false, context: "screen");
        if (sayWarning) History.Add(spoken);
        ModLog.Line("LOADING-TEXT", sayWarning
            ? $"stan 1: ekran ładowania nr {LoadingScreens}, ostrzeżenie powiedziane ({WarningSaidCount}. raz w tym uruchomieniu; na ekranie {WarningLanguage(screenWarning)}{(spoken != screenWarning ? ", z polskim wierszem gry w nawiasie" : "")}), napis ładowania {(text != null ? "też" : "jeszcze pusty")}"
            : $"stan 2: ekran ładowania nr {LoadingScreens}, ostrzeżenie {(screenWarning == null ? "jeszcze nieprzetłumaczone" : "już padło w tym uruchomieniu (F1 je powtarza)")}, napis ładowania {(text != null ? "powiedziany" : "jeszcze pusty")}");
    }

    public static string WhereText()
    {
        var parts = new List<string> { Strings.T("screen.loading") };
        string text = Loading();
        if (text != null) parts.Add(text);
        string warning = ScreenWarning();
        if (warning != null) parts.Add(Spoken(warning));
        return Questions.Sentences(parts);
    }

    private static string Spoken(string screenWarning)
    {
        if (screenWarning == null || !Settings.TranslateUntranslated.Value) return screenWarning;
        if (!string.Equals(GameRefs.GameLanguage, "Polish", StringComparison.OrdinalIgnoreCase)) return screenWarning;
        string pl = GameLine("Polish");
        if (pl == null || Same(pl, screenWarning)) return screenWarning;
        return screenWarning.TrimEnd() + " (" + pl.TrimEnd() + ")";
    }

    private static bool Same(string a, string b) =>
        a != null && b != null && string.Equals(UiText.Collapse(a).ToLowerInvariant(), UiText.Collapse(b).ToLowerInvariant(), StringComparison.Ordinal);

    private static bool Contains(string whole, string part) =>
        whole != null && part != null && UiText.Collapse(whole).ToLowerInvariant().Contains(UiText.Collapse(part).ToLowerInvariant(), StringComparison.Ordinal);

    public static string WarningLanguage(string screenWarning)
    {
        if (screenWarning == null) return "brak napisu";
        if (Same(screenWarning, GameLine("Polish"))) return "po polsku";
        if (Same(screenWarning, GameLine("English"))) return "po angielsku";
        return "w innym języku";
    }

    public static string CurrentScreenWarning() => ScreenWarning();

    private static readonly Dictionary<string, string> LineCache = new(StringComparer.OrdinalIgnoreCase);

    public static string GameLine(string language)
    {
        if (LineCache.TryGetValue(language, out string cached)) return cached;
        string result = null;
        try
        {
            string file = "Menu";
            int number = 147;
            try
            {
                var loc = GameRefs.Loading?.localizationWarning;
                if (loc != null)
                {
                    if (!string.IsNullOrEmpty(loc.NameFile)) file = loc.NameFile;
                    if (loc.StringNumber > 0) number = loc.StringNumber;
                }
            }
            catch { }
            string path = Path.Combine(LanguageNames.DataDir, "Languages", language, file + ".txt");
            if (File.Exists(path))
            {
                var lines = File.ReadAllLines(path, Encoding.UTF8);
                if (number - 1 < lines.Length) result = Ready(lines[number - 1].ToUpperInvariant());
            }
        }
        catch { result = null; }
        if (result != null) LineCache[language] = result;
        return result;
    }

    private static string Loading()
    {
        try { return Ready(TextOf(GameRefs.Loading?.textLoading)); }
        catch { return null; }
    }

    private static string ScreenWarning()
    {
        try { return Ready(TextOf(GameRefs.Loading?.localizationWarning)); }
        catch { return null; }
    }

    private static string TextOf(Il2Cpp.Localization_UIText loc)
    {
        if (loc == null) return null;
        var go = loc.gameObject;
        if (go == null || !go.activeInHierarchy) return null;
        var t = go.GetComponent<UnityEngine.UI.Text>();
        return t == null ? null : t.text;
    }

    private static string Ready(string raw)
    {
        string s = UiText.Collapse(raw ?? string.Empty);
        if (s.Length == 0 || UiText.IsPrefabPlaceholder(s) || UiText.IsMissingTranslation(s)) return null;
        if (s.StartsWith("LOADING", StringComparison.Ordinal)) return null;
        return UiText.NormalizeCase(s);
    }
}
#endif
