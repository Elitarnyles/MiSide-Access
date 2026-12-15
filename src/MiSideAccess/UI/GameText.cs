using Il2Cpp;

namespace MiSideAccess.UI;

public static class GameText
{
    public static string Line(string file, int index0)
    {
        if (string.IsNullOrEmpty(file) || index0 < 0) return null;
        string s;
        try { s = GlobalLanguage.GetString(file, index0); }
        catch { return null; }
        return StripComment(s);
    }

    public static string StripComment(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        string t = s.TrimStart();
        if (t.StartsWith("//", StringComparison.Ordinal)) return string.Empty;
        int c = s.IndexOf(" //", StringComparison.Ordinal);
        if (c > 0) s = s.Substring(0, c);
        return s;
    }

    public static string Of(Localization_UIText loc)
    {
        if (loc == null) return null;
        string file;
        int number;
        try { file = loc.NameFile; number = loc.StringNumber; }
        catch { return null; }
        if (string.IsNullOrEmpty(file)) return null;
        string s = Line(file, number - 1);
        if (s == null) return null;
        return Substitute(loc, s);
    }

    public static string Substitute(Localization_UIText loc, string s)
    {
#if FULL
        if (s == null || loc == null) return s;
        try
        {
            string r = loc.reffect0;
            if (s.Contains("[0]")) s = s.Replace("[0]", r ?? string.Empty);
            string add = loc.add;
            if (!string.IsNullOrEmpty(add)) s += add;
        }
        catch { }
#endif
        return s;
    }
}
