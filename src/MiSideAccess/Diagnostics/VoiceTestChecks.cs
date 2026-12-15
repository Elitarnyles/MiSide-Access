using System.Globalization;
using System.Text.RegularExpressions;

namespace MiSideAccess.Diagnostics;

internal static class VoiceTestChecks
{
    private static bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

    private static string Tail(string l, string after)
    {
        int i = l.IndexOf(after, StringComparison.Ordinal);
        return i < 0 ? l : l.Substring(i);
    }

    public static void Run(string[] lines, bool voice, Action<bool, string> C)
    {
        int starts = lines.Count(l => l.Contains(" VOICE-START "));
        int miss = lines.Count(l => l.Contains(" VOICE-MISS "));
        int voicedLines = lines.Count(l => (l.Contains(" DLG3D-VOICE ") || l.Contains(" DLG-VOICE ")) && l.Contains("nagranie aktora"));
        if (!voice)
        {
            C(starts == 0 && voicedLines == 0, $"głos wyłączony: nagrań {starts}, kwestii z nagraniem {voicedLines}");
            return;
        }
        C(voicedLines > 0 && voicedLines == starts + miss, $"kwestie z nagraniem {voicedLines} = początki nagrań {starts} + braki {miss}");
        C(miss <= Math.Max(1, voicedLines / 20), $"zapowiedziane nagrania, które nie zagrały: {miss}");

        int pairs = 0, lenOk = 0;
        var rx = new Regex(@"TEST-VOICE start (\S+ -?\d+): klip (\d+\.\d+) s", RegexOptions.Compiled);
        for (int i = 0; i < lines.Length; i++)
        {
            var m = rx.Match(lines[i]);
            if (!m.Success) continue;
            string what = m.Groups[1].Value;
            double clip = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            int j = Array.FindIndex(lines, i + 1, l => l.Contains(" TEST-VOICE stop " + what + ":"));
            if (j < 0) continue;
            pairs++;
            var dm = Regex.Match(lines[j], @"trwało (\d+\.\d+) s");
            double dur = dm.Success ? double.Parse(dm.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
            if (lines[j].Contains("koniec") ? Math.Abs(dur - clip) <= 0.25 : true) lenOk++;
        }
        C(pairs > 0 && lenOk == pairs, $"nagrania według obserwatora: {pairs}, długość zgodna z klipem {lenOk}");

        var names = lines.Where(l => l.Contains(" SAY-VNAME ")).ToList();
        int late = 0;
        string lateFirst = null;
        foreach (var l in names)
        {
            var nm = Regex.Match(l, @", (-?\d+\.\d+) s po starcie nagrania");
            if (nm.Success && double.Parse(nm.Groups[1].Value, CultureInfo.InvariantCulture) > 0.5) { late++; lateFirst ??= Tail(l, "SAY-VNAME"); }
        }
        C(names.Count > 0 && late == 0, $"imię mówiącego zaczyna brzmieć najwyżej 0,5 s po starcie nagrania: {names.Count - late} z {names.Count}{(lateFirst == null ? string.Empty : ", pierwsze spóźnione: " + lateFirst)}");
        int talk = lines.Count(l => l.Contains(" SAY-VTALK "));
        C(talk == 0, $"w czasie nagrań zdania o tym, co dzieje się samo: {talk}{(talk > 0 ? ", pierwsze: " + Tail(lines.First(l => l.Contains(" SAY-VTALK ")), "SAY-VTALK") : string.Empty)}");
        int keyBack = lines.Count(l => l.Contains(" SAY-VCUT [") && l.Contains("wraca po imieniu"));
        ModLog.Line("TEST-INFO", $"nagrania: odpowiedzi na klawisz ucięte startem nagrania i powtórzone po imieniu {keyBack / 2}");
        var second = lines.Where(l => l.Contains(" SAY-VCUT [") && l.Contains("drugi powrót po nagraniu")).ToList();
        int badSecond = second.Count(l =>
        {
            var pm = Regex.Match(l, @"wybrzmiało (\d+)%");
            return !pm.Success || int.Parse(pm.Groups[1].Value) >= 50;
        });
        int noMore = lines.Count(l => l.Contains(" SAY-VCUT [") && l.Contains("już raz wróciło po nagraniu, nie wraca"));
        C(badSecond == 0, $"zdania odłożone drugi raz po powrocie po nagraniu: {second.Count}, w tym po połowie albo później {badSecond}; przepadłych zamiast tego {noMore}");
        int vhold = lines.Count(l => l.Contains(" SAY-VHOLD [")) + lines.Count(l => l.Contains(" SAY-VCUT [") && l.Contains("czeka do jego końca"));
        int vrel = lines.Count(l => l.Contains(" SAY-VRELEASE "));
        int vstale = lines.Count(l => l.Contains(" SAY-STALE ") && l.Contains("nagrani"));
        int lastEnd = Array.FindLastIndex(lines, l => l.Contains(" SAY-VHOLD koniec wstrzymania"));
        int pendingAtEnd = lastEnd < 0 ? 0 : lines.Skip(lastEnd + 1).Count(l => l.Contains(" SAY-VHOLD [") || (l.Contains(" SAY-VCUT [") && l.Contains("czeka do jego końca")))
            - lines.Skip(lastEnd + 1).Count(l => l.Contains(" SAY-STALE ") && l.Contains("nagrani"));
        if (pendingAtEnd < 0) pendingAtEnd = 0;
        C(vhold - pendingAtEnd == vrel + vstale, $"wstrzymane do końca nagrania {vhold} (w tym czekające jeszcze na końcu testu {pendingAtEnd}) = wypuszczone {vrel} + przepadłe {vstale}");
        var dlg = lines.Where(l => l.Contains(" DLG3D ") || l.Contains(" DLG kwestia")).ToList();
        int hist = lines.Count(l => l.Contains(" HIST ") && l.Contains(": "));
        C(hist >= voicedLines, $"historia: wierszy HIST z mówiącym {hist}, kwestii z nagraniem {voicedLines}, wszystkich kwestii {dlg.Count}");
    }
}
