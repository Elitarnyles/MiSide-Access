#if FULL
using System.Text.RegularExpressions;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class ThresholdSolver
{
    private static readonly PlanRunner R = new("próg");
    private static bool _built;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        R.Tick();
    }

    public static void DumpState() => R.DumpState();

    private static void Build()
    {
        R.Clear();
        ModLog.Line("TEST-STEP", $"scena [{SceneKind.BuildIndex}] (próg): wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : SceneKind.FromPreviousScene ? "łańcuch Single" : "menu")}");
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily || SceneKind.BeyondCoverage, 90f));
#if FULL
        if (SceneKind.BuildIndex == SceneKind.EleventhLocationIndex)
        {
            R.Add(R.WaitWalk(30f));
            R.Add(R.WaitQuiet(10f));
            R.Add(R.TargetsReport("próg"));
            R.Add(R.Go(Localization.Strings.T("way.name"), soft: true, wait: 15f));
        }
#endif
        if (SceneKind.BuildIndex == SceneKind.FourteenthLocationIndex)
        {
            R.Add(R.Sleep(12f));
            R.Add(R.Do("F4 w progu", () => R.Press(Keys.Info4, "F4 w progu")));
            R.Add(R.Sleep(2f));
            R.Add(R.TargetsReport("próg sceny 21"));
            R.Add(R.WaitFor("zapis gry i koniec zasięgu", () => SceneKind.BeyondCoverage, 200f));
            return;
        }
        if (SceneKind.BuildIndex == SceneKind.EighteenthLocationIndex)
        {
            R.Add(R.WaitWalk(40f));
            R.Add(R.WaitQuiet(10f));
            R.Add(R.TargetsReport("próg sceny 16"));
            R.Add(R.Go(Localization.Strings.T("way.name"), soft: true, wait: 15f));
        }
        R.Add(R.WaitFor("zapis gry i koniec zasięgu", () => SceneKind.BeyondCoverage, 90f));
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious, int index)
    {
        var seg = Location7Solver.LocSegment(all, index);
        string tag = "S" + index;
        C(seg.Length > 0, $"{tag} ENTRY [{index}]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        bool menu = seg[0].Contains("wejście: menu") && !seg[0].Contains("łańcuch Single");
        if (index == SceneKind.FourteenthLocationIndex)
        {
            C(!menu, $"{tag} CHAIN: {seg[0].Substring(seg[0].IndexOf("LOCATION"))}");
            int mark = Array.FindIndex(seg, l => l.Contains(" SCENE ") && l.Contains("koniec zasięgu"));
            int saveAt = Array.FindIndex(seg, l => l.Contains(" SAVE ") && l.Contains("zapisała postęp"));
            C(mark < 0 || (saveAt >= 0 && mark > saveAt), $"{tag} NOEARLY: koniec zasięgu w wierszu {mark}, zapis gry w wierszu {saveAt}");
            if (!menu)
            {
                bool enterOk = FullPlayAutopilot.WeightHeard(seg, all, new[] { "thr.enter" }, out string enterReport);
                C(enterOk, $"{tag} ENTER: {enterReport}");
            }
            var thrSave = seg.FirstOrDefault(l => l.Contains(" THRESHOLD ") && l.Contains("zapis gry w scenie"));
            ModLog.Line("TEST-INFO", $"{tag} THRESHOLD: {(thrSave != null ? thrSave.Substring(thrSave.IndexOf("THRESHOLD")) : "brak")}; czas od wejścia do zapisu: {(saveAt >= 0 ? (Secs(seg[saveAt]) - Secs(seg[0])).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " s" : "-")}");
        }
        var cov = seg.Where(l => l.Contains(" COVERAGE ")).ToList();
        C(cov.Count == 1 && cov[0].Contains($"[{index}]"), $"{tag} COVERAGE: wierszy {cov.Count}{(cov.Count > 0 ? ": " + cov[0].Substring(cov[0].IndexOf("COVERAGE")) : string.Empty)}");
        int covSay = Array.FindIndex(seg, l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && l.Contains("[coverage]"));
        if (menu)
        {
            double t0 = Secs(seg[0]), t1 = covSay >= 0 ? Secs(seg[covSay]) : -1;
            TestPerf.Check(C, covSay >= 0 && t1 - t0 < 20, $"{tag} MENU: zdanie o końcu zasięgu {(covSay >= 0 ? $"{t1 - t0:F1} s po wejściu" : "BRAK")}");
            return;
        }
        int save = Array.FindIndex(seg, l => l.Contains(" SAVE ") && l.Contains("zapisała"));
        int saveSay = Array.FindIndex(seg, l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && l.Contains("[scene]") && l.Contains("zapisała"));
        C(save >= 0, $"{tag} SAVE: {(save >= 0 ? seg[save].Substring(seg[save].IndexOf(" SAVE ") + 1) : "brak wiersza zapisu gry")}");
        C(saveSay >= 0 && covSay > saveSay, $"{tag} ORDER: zdanie o zapisie (wiersz {saveSay}) przed zdaniem o końcu zasięgu (wiersz {covSay})");
        if (index == SceneKind.FourteenthLocationIndex)
            C(covSay >= 0 && seg[covSay].Contains("od początku rozmowy"), $"{tag} AFTER-SAVE: {(covSay >= 0 ? seg[covSay].Substring(seg[covSay].IndexOf("[coverage]")) : "brak zdania")}");

        int f1 = covSay < 0 ? -1 : Array.FindIndex(seg, covSay, l => l.Contains(" SAY-TEST ") && l.Contains("[f1]"));
        C(f1 >= 0 && seg[f1].Contains("Poza zasięgiem wersji"), $"{tag} F1: {(f1 >= 0 ? seg[f1].Substring(seg[f1].IndexOf("[f1]")) : "brak odpowiedzi F1 po końcu zasięgu")}");
        var feet = seg.FirstOrDefault(l => l.Contains(" THRESHOLD ") && l.Contains("stopy przy końcu zasięgu"));
        if (index == SceneKind.EleventhLocationIndex && feet != null)
        {
            var mm = Regex.Match(feet, @"zasięgu (-?\d+\.\d+);");
            float x = mm.Success ? float.Parse(mm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : -99f;
            C(x > -11.5f, $"{tag} BOUNDS: stopy przy końcu zasięgu x {x:F2} (granica −11,5)");
        }
        if (index == SceneKind.EighteenthLocationIndex)
        {
            C(!seg.Any(l => l.Contains(" HOLD-ON ")), $"{tag} NOHOLD: zatrzymań postaci {seg.Count(l => l.Contains(" HOLD-ON "))}");
            var trg = seg.FirstOrDefault(l => l.Contains(" L16-TRIGGERS "));
            ModLog.Line("TEST-INFO", $"{tag} TRIGGERS: {(trg != null ? trg.Substring(trg.IndexOf("L16-TRIGGERS")) : "brak wiersza")}");
            var ring = seg.FirstOrDefault(l => l.Contains(" L16-RING napis na pierścieniu:"));
            bool ringSaid = seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("świeci na nim napis"));
            C(ring != null && !ring.Contains("brak") && ringSaid, $"{tag} RING: {(ring != null ? ring.Substring(ring.IndexOf("L16-RING")) : "brak wiersza")}; zdanie z napisem {(ringSaid ? "padło" : "BRAK")}");
        }
        var thr = seg.FirstOrDefault(l => l.Contains(" THRESHOLD "));
        ModLog.Line("TEST-INFO", $"{tag}: " + (thr == null ? "brak wiersza THRESHOLD" : thr.Substring(thr.IndexOf("THRESHOLD"))));
    }

    private static double Secs(string l)
    {
        var m = Regex.Match(l, @"^(\d\d):(\d\d):(\d\d)\.(\d\d\d) ");
        if (!m.Success) return -1;
        return int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value) + int.Parse(m.Groups[4].Value) / 1000.0;
    }
}
#endif