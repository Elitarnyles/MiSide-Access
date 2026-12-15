using MelonLoader;
using MiSideAccess.Diagnostics;

namespace MiSideAccess.Game;

public enum GameEdition
{
    Demo,
    Full,
}

public static class Edition
{
#if FULL
    public const GameEdition Compiled = GameEdition.Full;
    public const bool IsFull = true;
#else
    public const GameEdition Compiled = GameEdition.Demo;
    public const bool IsFull = false;
#endif

    public const bool IsDemo = !IsFull;

    public const string DemoDeveloper = "AIHASTO DEMO";
    public const string DemoName = "MiSide";

    public const string FullDeveloper = "AIHASTO";
    public const string FullName = "MiSideFull";

    public const string DemoVersionLine = "DEMO VERSION 1.21";
    public const string FullVersionLine = "VERSION 0.93L";

    public static GameEdition? Running { get; private set; }

    public static string RunningDescription { get; private set; } = "nieznane";

    public static bool Matches => Running == Compiled;

    public static void Detect()
    {
        string dev = null, name = null;
        try { dev = MelonLoader.InternalUtils.UnityInformationHandler.GameDeveloper; } catch { }
        try { name = MelonLoader.InternalUtils.UnityInformationHandler.GameName; } catch { }
        RunningDescription = $"firma „{dev ?? "?"}”, produkt „{name ?? "?"}”";

        if (string.Equals(dev, DemoDeveloper, StringComparison.Ordinal) && string.Equals(name, DemoName, StringComparison.Ordinal))
            Running = GameEdition.Demo;
        else if (string.Equals(dev, FullDeveloper, StringComparison.Ordinal) && string.Equals(name, FullName, StringComparison.Ordinal))
            Running = GameEdition.Full;
        else
            Running = null;
    }

    public static string Genitive(GameEdition? e) => e switch
    {
        GameEdition.Demo => "dema",
        GameEdition.Full => "pełnej gry",
        _ => "nieznanej gry",
    };

    public static string SpokenGenitive(GameEdition? e) => Localization.Strings.T(e switch
    {
        GameEdition.Demo => "edition.demo.gen",
        GameEdition.Full => "edition.full.gen",
        _ => "edition.unknown.gen",
    });

    public static string Nominative(GameEdition? e) => e switch
    {
        GameEdition.Demo => "demo",
        GameEdition.Full => "pełna gra",
        _ => "nieznana gra",
    };

    public static string RunningVersionLine { get; private set; }

    public static string ExpectedVersionLine => Compiled == GameEdition.Full ? FullVersionLine : DemoVersionLine;

    public static bool VersionMismatch { get; private set; }

    public static void LogInfo()
    {
        string appVersion = "?";
        try { appVersion = UnityEngine.Application.version; } catch { }
        string versionLine = ReadVersionLine();
        ModLog.Line("EDITION", $"budowa moda: {Genitive(Compiled)}; gra: {Genitive(Running)} ({RunningDescription}); Application.version {appVersion}; Data\\Version.txt: {versionLine ?? "brak"}");

        RunningVersionLine = versionLine;
        if (!Matches) return;
        string expected = ExpectedVersionLine;
        VersionMismatch = !string.Equals(versionLine, expected, StringComparison.Ordinal);
        if (VersionMismatch)
            ModLog.Warn($"Wersja gry „{versionLine ?? "brak"}” różni się od sprawdzonej („{expected}”). Mod może czegoś nie odczytać; po aktualizacji gry trzeba sprawdzić zgodność i zbudować mod ponownie.");
    }

    private static string ReadVersionLine()
    {
        try
        {
            string path = Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "Data", "Version.txt");
            if (!File.Exists(path)) return null;
            return File.ReadLines(path).FirstOrDefault()?.Trim();
        }
        catch { return null; }
    }
}
