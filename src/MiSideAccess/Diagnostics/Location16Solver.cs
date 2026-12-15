#if FULL
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Scenes.Location16;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location16Solver
{
    private static readonly PlanRunner R = new("scena 18");
    private static PlanRunner.Step _cur;
    private static float _curAt, _f1At = -1f;
    private static bool _f1Done, _pressed;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails { get; private set; }

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    public static void DumpState()
    {
        var p = Location16Profile.Inst;
        var t = p?.TimeState();
        R.DumpState(p == null ? null : FormattableString.Invariant($"wejście {p.Entered}, prośba {p.HintSeen}, usuwanie {p.DeleteSeen}, ostatnia chwila {p.LastSaid}, czas {t?.Run:F2}"));
    }

    public static void Tick()
    {
        var p = Location16Profile.Inst;
        if (p == null) return;
        if (Keys.SyntheticPending > 0) return;
        if (_cur != null)
        {
            PlanRunner.St r;
            try { r = _cur.Run(); } catch (Exception ex) { Log("TEST-STEP-FAIL", $"{_cur.Name}: {ex.GetType().Name}"); r = PlanRunner.St.Failed; }
            if (r == PlanRunner.St.Running && Now - _curAt > _cur.Timeout) { Log("TEST-STEP", $"{_cur.Name}: przekroczony czas"); r = PlanRunner.St.Failed; }
            if (r == PlanRunner.St.Running) return;
            if (r == PlanRunner.St.Failed && !_cur.Soft) { HardFails++; Log("TEST-STEP-FAIL", _cur.Name); }
            _cur = null;
            return;
        }
        if (_pressed) return;
        if (KeyHintWatcher.VisibleComponent("E") != null)
        {
            if (!_f1Done)
            {
                if (_f1At < 0f) _f1At = Now;
                if (Now - _f1At > 3f && !Speech.ProtectedBusy()) { _f1Done = true; R.Press(Keys.Info1, "F1 przed prośbą gry"); Log("TEST-STEP", "scena 18: F1 przed klawiszem"); }
                return;
            }
            _pressed = true;
            _cur = R.KeyHintE(string.Empty, 120f);
            _curAt = Now;
            Log("TEST-STEP", "scena 18: prośba gry o E");
            try { _cur.Init(); } catch { }
        }
    }

    private static float _menuAt = -1f, _menuStepAt = -1f, _authorAt = -1f;
    private static int _menuPhase;

    internal static void MenuTick()
    {
        if (_menuAt < 0f) { _menuAt = Now; _menuStepAt = Now; Log("TEST-STEP", "menu po zakończeniu: czekam na scenkę, ramkę menu i napis końcowy"); }
        if (Keys.SyntheticPending > 0) return;
        float t = Now - _menuAt;
        switch (_menuPhase)
        {
            case 0:
                if (!FullPlayAutopilot.Variant("klawisz-w-scence")) { if (t > 1f) { _menuPhase = 1; _menuStepAt = Now; } return; }
                if (t > 3f && (Story.SceneBeats.IsHeard("menu.ending") || t > 11f)) { R.Press(KeyCode.DownArrow, "strzałka w czasie scenki"); _menuPhase = 1; _menuStepAt = Now; }
                return;
            case 1:
                if (Screens.ScreenTracker.CurrentId != "loc:" + Screens.MenuModel.AuthorName) _authorAt = -1f;
                else if (_authorAt < 0f) _authorAt = Now;
                if (_authorAt > 0f && Now - _authorAt > 4f && Now - _menuStepAt > 3f && (FinalSaid || Now - _menuAt > 40f) && !Speech.ProtectedBusy())
                {
                    R.Press(Keys.Back, "Wstecz z ekranu twórców");
                    _menuPhase = 2; _menuStepAt = Now;
                    return;
                }
                if (t > 60f) { FullPlayAutopilot.Fail("menu po zakończeniu: ekran twórców nie pojawił się w 60 s"); }
                return;
            case 2:
                if (Screens.ScreenTracker.CurrentId == "loc:Location Menu" && Now - _menuStepAt > 2.5f)
                {
                    R.Press(Keys.Info1, "F1 w menu głównym po zakończeniu");
                    _menuPhase = 3; _menuStepAt = Now;
                    return;
                }
                if (Now - _menuStepAt > 15f) { Log("TEST-STEP", "menu po zakończeniu: menu główne nie wróciło po Wstecz w 15 s"); _menuPhase = 3; _menuStepAt = Now; }
                return;
            case 3:
                if (Now - _menuStepAt > 4f && !Speech.ProtectedBusy()) FullPlayAutopilot.Done("menu po zakończeniu gry: scenka, napis końcowy i menu główne");
                return;
        }
    }

    private static bool FinalSaid
    {
        get
        {
            try
            {
                using var fs = new FileStream(ModLog.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var sr = new StreamReader(fs, System.Text.Encoding.UTF8);
                fs.Seek(Math.Max(0, fs.Length - 60000), SeekOrigin.Begin);
                return sr.ReadToEnd().Contains(" MENU-FINAL ");
            }
            catch { return false; }
        }
    }

    private static double T(string l)
    {
        try { var p = l.Substring(0, 12).Split(':', '.'); return int.Parse(p[0]) * 3600 + int.Parse(p[1]) * 60 + int.Parse(p[2]) + int.Parse(p[3]) / 1000.0; } catch { return -1; }
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        int index = SceneKind.TwentiethLocationIndex;
        var seg = Location7Solver.LocSegment(all, index);
        C(seg.Length > 0, $"S18 ENTRY [{index}]{(fromPrevious ? " z poprzedniej sceny (łańcuch)" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        C(Has(" BEAT l18.enter:"), "S18 ENTER: " + (Has(" BEAT l18.enter:") ? "zdanie wejścia" : "BRAK"));
        int hint = Array.FindIndex(seg, l => l.Contains(" L18-STEP prośba gry o klawisz"));
        bool hintSaid = hint >= 0 && seg.Skip(hint).Any(l => l.Contains(" SAY-TEST ") && l.Contains("[hint]"));
        C(hintSaid, "S18 HINT: " + (hint >= 0 ? Tail(seg[hint], "L18-STEP") : "BRAK prośby") + (hintSaid ? "; przeczytana" : "; NIE przeczytana"));
        foreach (var id in new[] { "l18.delete", "l18.slow", "l18.last" })
        {
            bool km = all.Any(l => l.Contains(" BEAT " + id + ":") && l.Contains("kluczowa chwila"));
            bool heard = all.Any(l => l.Contains(" WEIGHT-HEARD " + id + ":"));
            int st = Location15Solver.KeyMomentStacked(all, id, out string first);
            C(km && heard && st <= 0, $"S18 KM {id}: {(km ? "kluczowa chwila" : "BRAK")}, {(heard ? "wybrzmiała" : "NIE wybrzmiała")}, inne zdania w trakcie {st}{(first != null ? ": " + first : string.Empty)}");
        }
        var times = seg.Where(l => l.Contains(" L18-TIME ")).ToList();
        bool low = times.Any(l => l.Contains("timeScaleRun 0.05"));
        C(Has("ostatnia chwila: timeScaleRun") && low, $"S18 TIME: wierszy L18-TIME {times.Count}, najniższy czas osiągnięty {(low ? "tak" : "NIE")}; {(Has("ostatnia chwila") ? Tail(seg.First(l => l.Contains("ostatnia chwila")), "L18-STEP") : "BRAK ostatniej chwili")}");
        var slow = times.Where(l => { var m = System.Text.RegularExpressions.Regex.Match(l, @"timeScale (\d+\.\d+)"); return m.Success && double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) < 0.5; }).ToList();
        var gaps = new List<double>();
        for (int i = 1; i < slow.Count; i++) gaps.Add(T(slow[i]) - T(slow[i - 1]));
        double med = gaps.Count > 0 ? gaps.OrderBy(x => x).ElementAt(gaps.Count / 2) : -1;
        C(gaps.Count >= 3 && med > 0.8 && med < 1.5, FormattableString.Invariant($"S18 UNSCALED: wierszy przy czasie gry poniżej 0,5: {slow.Count}, mediana odstępu {med:F2} s czasu rzeczywistego"));
        int menu = Array.FindIndex(all, l => l.Contains(" MENU-ENDING menu po zakończeniu gry"));
        C(menu >= 0 && all[menu].Contains("skasowane przez grę"), "MENU-END: " + (menu >= 0 ? Tail(all[menu], "MENU-ENDING") : "BRAK menu po zakończeniu"));
        if (menu < 0) return;
        var after = all.Skip(menu).ToArray();
        int unknown = after.Count(l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && l.Contains(Localization.Strings.T("screen.unknown") ?? "@@"));
        C(unknown == 0, $"MENU-NOUNKNOWN: zdań „nieznany ekran” {unknown}");
        int freed = Array.FindIndex(after, l => l.Contains("gra przeniosła zaznaczenie"));
        int focusBefore = freed < 0 ? -1 : after.Take(freed).Count(l => l.Contains(" SAY-TEST [focus]"));
        C(freed >= 0 && focusBefore == 0, $"MENU-NULL: zaznaczenie przycisku bez działania nie mówione (zdań zaznaczenia przed przeniesieniem przez grę {focusBefore}{(freed < 0 ? ", BRAK przeniesienia" : string.Empty)})");
        bool timeOn = all[menu].Contains("czas gry liczony");
        var fin = after.FirstOrDefault(l => l.Contains(" MENU-FINAL "));
        if (timeOn) C(fin != null && after.Count(l => l.Contains(" MENU-FINAL ")) == 1 && (fin.Contains("godzin") || fin.Contains("minut") || fin.Contains("sekund")), "MENU-FINAL: " + (fin != null ? Tail(fin, "MENU-FINAL") : "BRAK napisu końcowego"));
        else ModLog.Line("TEST-INFO", "MENU-FINAL: czas gry nieliczony (wczytany rozdział): gra nie pokazuje napisu końcowego; " + (fin != null ? Tail(fin, "MENU-FINAL") : "brak"));
        var name = after.FirstOrDefault(l => l.Contains("napis na kasecie:"));
        C(name != null && !name.Contains("brak"), "MENU-NAME: " + (name != null ? Tail(name, "MENU-ENDING") : "BRAK zdania o kasecie"));
        int credits = Array.FindIndex(after, l => l.Contains(" SCREEN ") && l.Contains("Location Author"));
        var sceneTexts = new[] { "b.scene", "s.console" }.Select(k => Screens.Full.EndingMenuStrings.Get(k)).Where(x => x != null).Select(x => x.Substring(0, Math.Min(30, x.Length))).ToList();
        var cartLine = after.FirstOrDefault(l => l.Contains(" BEAT menu.ending.cart:"));
        if (cartLine != null) { int c0 = cartLine.IndexOf("cart: ", StringComparison.Ordinal) + 6; sceneTexts.Add(cartLine.Substring(c0, Math.Min(30, cartLine.Length - c0))); }
        int said = sceneTexts.Count(p => after.Any(l => l.Contains(" SAY-TEST ") && l.Contains(p)));
        int stale = after.Count(l => l.Contains(" SAY-STALE ") && sceneTexts.Any(p => l.Contains(p)));
        int cut = credits < 0 ? 0 : after.Skip(credits).Count(l => l.Contains(" SAY-CUT ") && sceneTexts.Any(p => l.Contains(p)));
        C(said == 3 && stale == 0 && cut == 0, $"MENU-HEARD: zdań scenki w mowie {said} z 3, nieaktualnych {stale}, uciętych po ekranie twórców {cut}");
        bool kmMenu = after.Any(l => l.Contains(" BEAT menu.ending:") && l.Contains("kluczowa chwila"));
        bool kmHeard = after.Any(l => l.Contains(" WEIGHT-HEARD menu.ending:"));
        int lastSay = Array.FindIndex(all, l => l.Contains(" SAY-TEST ") && l.Contains(Location16Strings.Get("b.last") ?? "@@"));
        int sceneSay = Array.FindIndex(all, l => l.Contains(" SAY-TEST ") && l.Contains((Screens.Full.EndingMenuStrings.Get("b.scene") ?? "@@").Substring(0, 30)));
        C(kmMenu && kmHeard && lastSay >= 0 && sceneSay > lastSay, $"MENU-KM: scenka {(kmMenu ? "kluczowa chwila" : "BRAK")}, {(kmHeard ? "wybrzmiała" : "NIE wybrzmiała")}; ostatnia chwila gry w mowie {lastSay}, scenka {sceneSay} (wiersze logu)");
        C(after.Any(l => l.Contains("F1: zdanie o zniknięciu Kontynuuj")), "MENU-NOTE: " + (after.Any(l => l.Contains("F1: zdanie o zniknięciu Kontynuuj")) ? "F1 powiedziało o Kontynuuj" : "BRAK"));
        int busy = after.Count(l => l.Contains(" SAY-TEST ") && l.Contains(Screens.Full.EndingMenuStrings.Get("msg.wait") ?? "@@"));
        if (FullPlayAutopilot.Variant("klawisz-w-scence")) C(busy >= 1, $"MENU-KEYS: zdań o scence na klawisz {busy}");
        else ModLog.Line("TEST-INFO", "MENU-KEYS: scenka bez klawisza testu (warunek MENU-HEARD); zdanie na klawisz sprawdzone w B2c");
    }
}
#endif
