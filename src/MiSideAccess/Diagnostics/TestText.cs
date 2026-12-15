using MiSideAccess.Localization;

namespace MiSideAccess.Diagnostics;

internal static class TestText
{
    private const string DoorPl = "Drzwi do ";
    private static readonly Dictionary<string, (double At, HashSet<string> Set)> Cache = new(StringComparer.Ordinal);
    private static string _code;

    public static bool Same(string name, string want) =>
        name == want || (!Lang.IsPolish && name != null && want != null && Of(want).Contains(name));

    public static bool Starts(string text, string want)
    {
        if (text == null || want == null) return false;
        if (text.StartsWith(want, StringComparison.Ordinal)) return true;
        if (Lang.IsPolish) return false;
        foreach (string v in Of(want)) if (v.Length > 0 && text.StartsWith(v, StringComparison.Ordinal)) return true;
        return false;
    }

    public static HashSet<string> Of(string want)
    {
        if (_code != Lang.Code) { _code = Lang.Code; Cache.Clear(); }
        double now = Ear.Clock;
        if (Cache.TryGetValue(want, out var c) && (c.Set.Count > 0 || now - c.At < 1.0)) return c.Set;
        var set = Lang.TranslationsOf(want);
        if (want.StartsWith(DoorPl, StringComparison.Ordinal))
        {
            string room = want.Substring(DoorPl.Length);
            set.Add(Strings.T("walk.door_to", room));
            foreach (string r in Lang.TranslationsOf(room)) set.Add(Strings.T("walk.door_to", r));
        }
        Cache[want] = (now, set);
        return set;
    }
}
