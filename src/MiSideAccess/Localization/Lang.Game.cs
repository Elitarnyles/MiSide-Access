using System.Runtime.InteropServices;
using MelonLoader;
using MelonLoader.Utils;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Localization;

public static partial class Lang
{
    public static bool Auto { get; private set; } = true;

    public static string HowChosen { get; private set; } = string.Empty;

    private static string _appliedGame;
    private static float _nextPoll;
    private static string _firstRunSeen;
    private static bool _firstRunPicked;
    private static bool _prefsSynced;
    private static bool _ready;
    private static bool _polled;

    public static void Init()
    {
        LogLine = static (kind, text) => ModLog.Line(kind, text);
        UserDir = Path.Combine(MelonEnvironment.UserDataDirectory, "MiSideAccess", "lang");
        LangTables.RegisterAll();
        WritePolishTemplate();
        Apply("start", fromInit: true);
        Settings.Describe();
        MelonPreferences.Save();
        _ready = true;
        ExportIfRequested();
    }

    public static void Reload()
    {
        if (!_ready) return;
        Apply("zapis ustawień", fromInit: !_polled);
    }

    private static void Apply(string why, bool fromInit)
    {
        string before = Code;
        string setting = string.Empty;
        try { setting = (Settings.Language?.Value ?? "auto").Trim(); } catch { }
        string code;
        string how;

        if (setting.Length == 0 || setting.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            Auto = true;
            code = ResolveAuto(fromInit, out how);
        }
        else if (setting.Equals(Pl, StringComparison.OrdinalIgnoreCase) || setting.Equals(En, StringComparison.OrdinalIgnoreCase) || PackExists(setting))
        {
            Auto = false;
            code = setting;
            how = "ustawienie Language";
        }
        else
        {
            LogLine("WARN", $"Ustawienie Language = „{setting}”, ale w {UserDir} nie ma ani folderu {setting}, ani pliku {setting}.txt. Mod wybiera język sam, jak przy „auto”.");
            Auto = true;
            code = ResolveAuto(fromInit, out how);
        }

        Activate(code);
        HowChosen = (Auto ? "auto, " : string.Empty) + how;
        if (fromInit || Code != before)
            LogLine("LANG-SET", $"język moda: {Code} ({DisplayName}; {how}; liczba mnoga {PluralRule}, znak dziesiętny „{Decimal}”; powód: {why})");
    }

    private static string ResolveAuto(bool fromInit, out string how)
    {
        string game = fromInit ? SavedChoice() : (_appliedGame ?? ObserveGameLanguage());
        if (game != null)
        {
            _appliedGame = game;
            how = $"język gry {game}";
            return FromGameLanguage(game);
        }
        bool pl = WindowsIsPolish();
        how = $"język Windows ({(pl ? "polski" : "inny niż polski")}), bo gra jeszcze nie podała swojego";
        return pl ? Pl : En;
    }

    public static void Poll()
    {
        _polled = true;
        if (!Auto) return;
        float now = Time.realtimeSinceStartup;
        if (now < _nextPoll) return;
        _nextPoll = now + 1f;

        string game = ObserveGameLanguage();
        if (game == null || string.Equals(game, _appliedGame, StringComparison.Ordinal)) return;
        _appliedGame = game;
        string want = FromGameLanguage(game);
        if (want == null || string.Equals(want, Code, StringComparison.OrdinalIgnoreCase)) return;
        string before = Code;
        Activate(want);
        HowChosen = $"auto, język gry {game}";
        Settings.Describe();
        LogLine("LANG-SET", $"język moda: {before} -> {Code} ({DisplayName}; język gry {game}; liczba mnoga {PluralRule}, znak dziesiętny „{Decimal}”)");
    }

    private static string SavedChoice()
    {
        try
        {
            if (PlayerPrefs.GetInt("FirstStart", 0) != 1) return null;
            string s = PlayerPrefs.GetString("Language", string.Empty);
            return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        }
        catch { return null; }
    }

    private static string ObserveGameLanguage()
    {
        string live = GameRefs.GameLanguage;
        live = string.IsNullOrWhiteSpace(live) ? null : live.Trim();
        string saved = null;
        int firstStart = -1;
        try
        {
            firstStart = PlayerPrefs.GetInt("FirstStart", 0);
            string s = PlayerPrefs.GetString("Language", string.Empty);
            saved = string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        }
        catch { }

        if (firstStart == 0)
        {
            if (live == null) return null;
            if (_firstRunSeen == null) { _firstRunSeen = live; return null; }
            if (!_firstRunPicked && !string.Equals(live, _firstRunSeen, StringComparison.OrdinalIgnoreCase)) _firstRunPicked = true;
            return _firstRunPicked ? live : null;
        }

        if (live != null && saved != null && string.Equals(live, saved, StringComparison.OrdinalIgnoreCase)) _prefsSynced = true;
        return _prefsSynced ? (live ?? saved) : (saved ?? live);
    }

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();

    internal static bool LikelyPolish()
    {
        string setting = (Settings.Language?.Value ?? "auto").Trim();
        if (setting.Length > 0 && !setting.Equals("auto", StringComparison.OrdinalIgnoreCase)) return setting.Equals(Pl, StringComparison.OrdinalIgnoreCase);
        string game = null;
        try { game = SavedChoice(); } catch { }
        return game == null ? WindowsIsPolish() : game.Equals("Polish", StringComparison.OrdinalIgnoreCase);
    }

    private static bool WindowsIsPolish()
    {
        try { return (GetUserDefaultUILanguage() & 0x3FF) == 0x15; }
        catch { }
        try { return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Pl; }
        catch { return false; }
    }

    public static bool UntranslatedAllowed => Code == Pl && GameRefs.LanguageIsPolish;

    private static void WritePolishTemplate()
    {
        try
        {
            Directory.CreateDirectory(UserDir);
            var header = new[]
            {
                "# MiSide Access - teksty wzorcowe, po polsku",
                "# Plik zapisywany przy każdym starcie. Nie edytuj go; skopiuj do <kod>.txt i zmień tamten.",
                "# Format: klucz = tekst. Wiersze zaczynające się od # są pomijane.",
                "# Tekst w cudzysłowach zachowuje spacje na początku i na końcu; \\n to nowy wiersz.",
                "# Klucze ui.* to etykiety pozycji; część po ui. to nazwa obiektu gry i nie wolno jej tłumaczyć.",
                "# Kod pliku wybiera ustawienie Language w UserData/MelonPreferences.cfg.",
            };
            WriteTable(Path.Combine(UserDir, "pl.default.txt"), header, Strings.Defaults, null);
        }
        catch (Exception ex)
        {
            LogLine("WARN", $"Nie udało się zapisać szablonu tekstów: {ex.Message}");
        }
    }

    private static void ExportIfRequested()
    {
        try
        {
            if (Settings.LangExportTemplate == null || !Settings.LangExportTemplate.Value) return;
            string dir = Path.Combine(UserDir, "template");
            int n = ExportTemplates(dir);
            LogLine("LANG-SET", $"szablony dla tłumaczy: {n} tabel w {dir}");
            Settings.LangExportTemplate.Value = false;
            MelonPreferences.Save();
        }
        catch (Exception ex)
        {
            LogLine("WARN", $"Nie udało się zapisać szablonów dla tłumaczy: {ex.Message}");
        }
    }
}
