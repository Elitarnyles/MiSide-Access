#if FULL
namespace MiSideAccess.Diagnostics;

public static class Redaction
{
    private static readonly object Gate = new();
    private static readonly List<string> Sensitive = new();
    private static readonly List<System.Text.RegularExpressions.Regex> DigitMarks = new();

    public static void MaskDigitsAfter(params string[] markers)
    {
        lock (Gate)
        {
            foreach (var m in markers)
                if (!string.IsNullOrEmpty(m))
                    DigitMarks.Add(new System.Text.RegularExpressions.Regex(DigitMarkPattern(m), System.Text.RegularExpressions.RegexOptions.CultureInvariant));
        }
    }

    public static string DigitMarkPattern(string marker) =>
        "(" + System.Text.RegularExpressions.Regex.Escape(marker) + @")(\d(?:, \d)*)(?!\d| \d)";

    public static void MaskDigitAfter(params string[] markers)
    {
        lock (Gate)
        {
            foreach (var m in markers)
                if (!string.IsNullOrEmpty(m))
                    DigitMarks.Add(new System.Text.RegularExpressions.Regex(OneDigitPattern(m), System.Text.RegularExpressions.RegexOptions.CultureInvariant));
        }
    }

    public static string OneDigitPattern(string marker) =>
        "(" + System.Text.RegularExpressions.Regex.Escape(marker) + @")(\d)(?!\d)";

    public static void Register(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length < 12) return;
        lock (Gate)
        {
            if (Sensitive.Contains(text)) return;
            Sensitive.Add(text);
            Sensitive.Sort((a, b) => b.Length.CompareTo(a.Length));
        }
    }

    public static string Placeholder(string text) =>
        $"[tekst zredagowany: {text?.Length ?? 0} znaków, skrót {UI.UiText.ShortHash(text ?? string.Empty)}]";

    public static string Apply(string line)
    {
        if (string.IsNullOrEmpty(line)) return line;
        lock (Gate)
        {
            foreach (var rx in DigitMarks)
                if (rx.IsMatch(line)) line = rx.Replace(line, m => m.Groups[1].Value + "[cyfry: " + ((m.Groups[2].Value.Length + 2) / 3) + "]");
            if (Sensitive.Count == 0) return line;
            foreach (var s in Sensitive)
                if (line.Contains(s, StringComparison.Ordinal)) line = line.Replace(s, Placeholder(s), StringComparison.Ordinal);
        }
        return line;
    }
}
#endif
