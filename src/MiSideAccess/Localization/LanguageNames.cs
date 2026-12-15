using MelonLoader.Utils;
using MiSideAccess.Diagnostics;
using MiSideAccess.UI;

namespace MiSideAccess.Localization;

public static class LanguageNames
{
    private static readonly Dictionary<string, string> NativeToLanguage = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> NativeToVoice = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> LanguageFolders = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> VoiceFolders = new(StringComparer.OrdinalIgnoreCase);

    public static string DataDir => Path.Combine(MelonEnvironment.GameRootDirectory, "Data");

    public static void Load()
    {
        Read(Path.Combine(DataDir, "Languages"), NativeToLanguage, LanguageFolders);
        Read(Path.Combine(DataDir, "LanguagesVoice"), NativeToVoice, VoiceFolders);
        ModLog.Info($"Języki gry: {LanguageFolders.Count}, głosy: {VoiceFolders.Count}.");

        foreach (string folder in LanguageFolders)
            if (!Strings.Has("lang." + folder))
                ModLog.Warn($"Brak nazwy w słowniku moda dla języka z folderu \"{folder}\". Mod poda nazwę folderu.");
        foreach (string folder in VoiceFolders)
            if (!Strings.Has("voice." + folder))
                ModLog.Warn($"Brak nazwy w słowniku moda dla głosu z folderu \"{folder}\". Mod poda nazwę folderu.");
    }

    private static void Read(string root, Dictionary<string, string> nativeMap, HashSet<string> folders)
    {
        try
        {
            if (!Directory.Exists(root)) return;
            foreach (string dir in Directory.GetDirectories(root))
            {
                string folder = Path.GetFileName(dir);
                folders.Add(folder);
                string file = Path.Combine(dir, "AlternativeName.txt");
                if (!File.Exists(file)) continue;

                string first = File.ReadLines(file).FirstOrDefault()?.Trim();
                if (!string.IsNullOrEmpty(first)) nativeMap[first] = folder;
            }
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Nie udało się przeczytać {root}: {ex.Message}");
        }
    }

    public static IReadOnlyCollection<string> AllLanguageFolders => LanguageFolders;

    public static bool IsLanguageFolder(string s) => !string.IsNullOrEmpty(s) && LanguageFolders.Contains(s.Trim());

    public static bool IsVoiceFolder(string s) => !string.IsNullOrEmpty(s) && VoiceFolders.Contains(s.Trim());

    public static string LanguageFromFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;
        return Strings.TryGet("lang." + folder.Trim(), out string name) ? name : null;
    }

    public static string VoiceFromFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || folder.Trim() == "0") return Strings.T("voice.none");
        return Strings.TryGet("voice." + folder.Trim(), out string name) ? name : null;
    }

    public static string SpeakLanguage(string folder, string screenText)
    {
        string byFolder = LanguageFromFolder(folder);
        if (byFolder != null) return byFolder;

        string clean = UiText.Collapse(screenText ?? string.Empty);
        if (clean.Length > 0 && NativeToLanguage.TryGetValue(clean, out string f2))
        {
            string byNative = LanguageFromFolder(f2);
            if (byNative != null) return byNative;
            folder ??= f2;
        }

        if (clean.Length > 0 && UiText.IsLatinOnly(clean)) return UiText.NormalizeCase(clean);
        return string.IsNullOrWhiteSpace(folder) ? Strings.T("msg.unlabelled") : folder.Trim();
    }

    public static string SpeakVoice(string folder, string screenText)
    {
        if (folder != null)
        {
            string byFolder = VoiceFromFolder(folder);
            if (byFolder != null) return byFolder;
        }

        string clean = UiText.Collapse(screenText ?? string.Empty);
        if (clean.Length > 0 && NativeToVoice.TryGetValue(clean, out string f2))
        {
            string byNative = VoiceFromFolder(f2);
            if (byNative != null) return byNative;
            folder ??= f2;
        }

        if (clean.Length > 0 && UiText.IsLatinOnly(clean)) return UiText.NormalizeCase(clean);
        return string.IsNullOrWhiteSpace(folder) ? Strings.T("voice.none") : folder.Trim();
    }

    public static string TryListEntry(string valueString, string screenText)
    {
        if (IsLanguageFolder(valueString)) return SpeakLanguage(valueString, screenText);
        if (IsVoiceFolder(valueString)) return SpeakVoice(valueString, screenText);

        string clean = UiText.Collapse(screenText ?? string.Empty);
        if (clean.Length > 0 && NativeToLanguage.TryGetValue(clean, out string lf)) return SpeakLanguage(lf, clean);
        if (clean.Length > 0 && NativeToVoice.TryGetValue(clean, out string vf)) return SpeakVoice(vf, clean);
        return null;
    }
#if FULL

    public static string TryListEntry(string valueString, string screenText, bool voiceList)
    {
        if (voiceList)
        {
            if (IsVoiceFolder(valueString)) return SpeakVoice(valueString, screenText);
            string clean = UiText.Collapse(screenText ?? string.Empty);
            if (clean.Length > 0 && NativeToVoice.TryGetValue(clean, out string vf)) return SpeakVoice(vf, clean);
        }
        return TryListEntry(valueString, screenText);
    }

    public static bool IsVoiceOnlyText(string screenText)
    {
        string clean = UiText.Collapse(screenText ?? string.Empty);
        return clean.Length > 0 && NativeToVoice.ContainsKey(clean) && !NativeToLanguage.ContainsKey(clean);
    }
#endif
}
