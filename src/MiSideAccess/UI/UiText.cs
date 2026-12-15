using System.Text;
using System.Text.RegularExpressions;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.UI;

public static class UiText
{
    private static readonly string[] KeepUpper = { "FPS", "3D", "2D", "HDR", "AO", "UI", "PC", "DLC", "URL", "OK" };

    private static readonly Regex Ratio = new(@"(\d+)\s*[:xX×]\s*(\d+)", RegexOptions.Compiled);

    public static string Collapse(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        text = text.Replace("\\r\\n", " ").Replace("\\n", " ").Replace("\\r", " ").Replace("\\t", " ");

        var sb = new StringBuilder(text.Length);
        bool inTag = false;
        bool lastWasSpace = false;
        foreach (char c in text)
        {
            if (c == '<') { inTag = true; continue; }
            if (c == '>') { inTag = false; continue; }
            if (inTag) continue;
            if (c == '*') continue;

            if (char.IsWhiteSpace(c))
            {
                if (!lastWasSpace && sb.Length > 0) sb.Append(' ');
                lastWasSpace = true;
                continue;
            }
            sb.Append(c);
            lastWasSpace = false;
        }
        return sb.ToString().Trim();
    }

    public static string NormalizeCase(string text)
    {
        text = Collapse(text);
        if (text.Length == 0) return text;

        bool anyLetter = false, anyLower = false;
        foreach (char c in text)
        {
            if (!char.IsLetter(c)) continue;
            anyLetter = true;
            if (char.IsLower(c)) { anyLower = true; break; }
        }

        if (anyLetter && !anyLower)
        {
            text = text.ToLowerInvariant();
            foreach (string acr in KeepUpper)
                text = Regex.Replace(text, @"(?<![\p{L}\d])" + Regex.Escape(acr.ToLowerInvariant()) + @"(?![\p{L}\d])", acr);
            if (string.Equals(GameRefs.GameLanguage, "English", StringComparison.OrdinalIgnoreCase))
                text = Regex.Replace(text, @"(?<![\p{L}\d])(?:i|mita)(?![\p{L}\d])", static m => m.Value == "i" ? "I" : "Mita");
        }

        for (int i = 0; i < text.Length; i++)
        {
            if (!char.IsLetter(text[i])) continue;
            if (char.IsLower(text[i]))
                text = text[..i] + char.ToUpperInvariant(text[i]) + text[(i + 1)..];
            break;
        }
        return text;
    }

    public static string SpeakRatio(string text) => SpeakRatio(text, Localization.Strings.T("fmt.ratio"));

    private const string RatioPolish = "$1 na $2";

    private static string SpeakRatio(string text, string pattern)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return Ratio.Replace(text, pattern);
    }

    public static bool HasCyrillic(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
            if (c >= 'Ѐ' && c <= 'ӿ') return true;
        return false;
    }

    public static bool IsPrefabPlaceholder(string text) => HasCyrillic(text) && !GameRefs.LanguageUsesCyrillic;

    private static readonly Regex TrailingNote = new(@"\s*\((?!\d+\)|Clone\))[^()]*\)\s*$", RegexOptions.Compiled);

    public static string LogName(string name)
    {
        if (string.IsNullOrEmpty(name)) return name ?? string.Empty;
#if FULL
        try { return RedactCyrillic(TrailingNote.Replace(name, " (…)")); }
        catch { return RedactCyrillic(name); }
#else
        try { return TrailingNote.Replace(name, " (…)"); }
        catch { return name; }
#endif
    }

#if FULL
    private static readonly Regex CyrillicRun = new(@"[Ѐ-ӿ]+(?:[ \-][Ѐ-ӿ]+)*", RegexOptions.Compiled);

    public static string RedactCyrillic(string text)
    {
        if (string.IsNullOrEmpty(text) || !HasCyrillic(text)) return text ?? string.Empty;
        return CyrillicRun.Replace(text, m => "[cyrylica " + ShortHash(m.Value) + "]");
    }

    public static string ShortHash(string text)
    {
        uint h = 2166136261;
        foreach (char c in text ?? string.Empty) { h ^= c; h *= 16777619; }
        return (h & 0xFFFF).ToString("x4");
    }
#endif

    public static bool SelfCheck(out string detail)
    {
        const string input = "ĄĘ GŁOŚNOŚĆ FPS 1920X1080";
        const string expected = "Ąę głośność FPS 1920 na 1080";
        try
        {
            string got = SpeakRatio(NormalizeCase(input), RatioPolish);
            bool ok = got == expected;
            detail = ok
                ? $"\"{input}\" -> \"{got}\""
                : $"\"{input}\" -> \"{got}\", oczekiwano \"{expected}\"";
            return ok;
        }
        catch (Exception ex)
        {
            detail = $"wyjątek {ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    public static bool IsLatinOnly(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
        {
            if (c < 0x250) continue;
            return false;
        }
        return true;
    }

    public static bool IsLockedMarker(string text)
    {
        text = Collapse(text);
        return text.Length >= 5 && text.All(c => c == '?');
    }

    public static bool IsMissingTranslation(string text) => Collapse(text) == "???";

    public static string Prettify(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        string s = name.Trim();

        int paren = s.LastIndexOf(" (", StringComparison.Ordinal);
        if (paren > 0 && s.EndsWith(")", StringComparison.Ordinal)) s = s[..paren];

        foreach (string prefix in new[] { "Button ", "Location ", "Btn_", "UI_" })
            if (s.StartsWith(prefix, StringComparison.Ordinal)) { s = s[prefix.Length..]; break; }

        s = s.Replace('_', ' ').Replace('-', ' ');

        var sb = new StringBuilder(s.Length + 8);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bool boundary = i > 0 && char.IsUpper(c)
                && (char.IsLower(s[i - 1]) || (i + 1 < s.Length && char.IsLower(s[i + 1]) && char.IsUpper(s[i - 1])));
            if (boundary && sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
            sb.Append(c);
        }
        return Collapse(sb.ToString());
    }

    public static string PathOf(GameObject go)
    {
        if (go == null) return "<null>";
        try
        {
            var stack = new List<string>();
            Transform t = go.transform;
            while (t != null && stack.Count < 32)
            {
                stack.Add(LogName(t.name));
                t = t.parent;
            }
            stack.Reverse();
            return string.Join("/", stack);
        }
        catch { return LogName(SafeName(go)); }
    }

    public static string SafeName(GameObject go)
    {
        try { return go == null ? string.Empty : go.name ?? string.Empty; }
        catch { return string.Empty; }
    }

    public static string ChildText(GameObject go, string childPath)
    {
        if (go == null) return null;
        try
        {
            Transform t = go.transform.Find(childPath);
            if (t == null) return null;
            if (!t.gameObject.activeInHierarchy) return null;
            var text = t.GetComponent<UnityEngine.UI.Text>();
            return text == null ? null : text.text;
        }
        catch { return null; }
    }

    public static string OwnText(GameObject go)
    {
        if (go == null) return null;
        try
        {
            var text = go.GetComponent<UnityEngine.UI.Text>();
            return text == null ? null : text.text;
        }
        catch { return null; }
    }
}
