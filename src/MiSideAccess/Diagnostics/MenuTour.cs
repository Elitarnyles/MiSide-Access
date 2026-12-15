using System.Text;
using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Screens;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class MenuTour
{
    private readonly record struct Act(string Kind, string Arg, string Screen);

    private static readonly Act[] Route =
    {
        new("goto", "Button Load", MainId), new("enter", "Button Load", "loc:Location Load"), new("f3", null, null), new("back", null, MainId),
        new("goto", "Button Settings", MainId), new("enter", "Button Settings", "loc:Location MainOptions"), new("f3", null, null),
        new("goto", "Button Option Graphics", "loc:Location MainOptions"), new("enter", "Button Option Graphics", "loc:Location Options Graphics"), new("f3", null, null), new("back", null, "loc:Location MainOptions"),
        new("goto", "Button Option Game", "loc:Location MainOptions"), new("enter", "Button Option Game", "loc:Location Options Game"), new("f3", null, null), new("back", null, "loc:Location MainOptions"),
        new("back", null, MainId),
        new("goto", "Button Autor", MainId), new("enter", "Button Autor", "loc:Location Author"), new("f3", null, null), new("back", null, MainId),
        new("goto", "Button Exit", MainId), new("enter", "Button Exit", "loc:Location ExitGame"), new("f3", null, null), new("back", null, MainId),
    };

    private static readonly string[] RouteScreens = Route.Where(a => a.Kind == "enter").Select(a => a.Screen).ToArray();

    private const string MainId = "loc:Location Menu";
    private const string AchId = "loc:" + MenuModel.AchievementsName;

    private const float KeyGap = 1.1f;

    private enum Phase { WaitMenu, ToAchButton, EnterAch, Questions, WalkUp, WalkDown, OnEntry, CrossCheck, Back, Tour, Finished }

    private static Phase _phase = Phase.WaitMenu;
    private static float _phaseAt = -1f;
    private static float _nextAt;
    private static float _stableSince = -1f;
    private static int _count;
    private static int _positions;
    private static bool _done;
    private static int _routeStep;

    private static int _dataGot = -1;
    private static int _dataTotal = -1;

    private static float Now => Time.realtimeSinceStartup;

    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    private static void C(bool ok, string what) => Log("TEST-CHECK", (ok ? "ok   " : "FAIL ") + what);

    public static void Tick()
    {
        if (_done || !Settings.DevMenuTour.Value) return;
        if (Settings.DevRunCount > 1) { _done = true; return; }

        TestGuards.Tick();
        var menu = GameRefs.Menu;
        if (menu == null) return;

        if (_phaseAt < 0f) _phaseAt = Now;
        if (_phase != Phase.WaitMenu && Now - _phaseAt > 40f) { Fail($"faza {_phase} trwa ponad 40 s"); return; }
        if (_phase == Phase.WaitMenu && Now - _phaseAt > 180f) { Fail("menu główne nie pojawiło się w 3 minuty"); return; }

        switch (_phase)
        {
            case Phase.WaitMenu: WaitMenu(); break;
            case Phase.ToAchButton: ToAchButton(); break;
            case Phase.EnterAch: EnterAch(); break;
            case Phase.Questions: Questions(); break;
            case Phase.WalkUp: Walk(KeyCode.UpArrow, Phase.WalkDown); break;
            case Phase.WalkDown: Walk(KeyCode.DownArrow, Phase.OnEntry); break;
            case Phase.OnEntry: OnEntry(); break;
            case Phase.CrossCheck: CrossCheck(); break;
            case Phase.Back: BackToMain(); break;
            case Phase.Tour: RouteTick(); break;
            case Phase.Finished: Finish(); break;
        }
    }

    private static void Next(Phase p, float delay)
    {
        Log("TOUR", $"faza {p}");
        _phase = p;
        _phaseAt = Now;
        _nextAt = Now + delay;
        _count = 0;
        _stableSince = -1f;
    }

    private static bool Settled()
    {
        return !FocusWatcher.WaitingForLabel && !ScreenTracker.HasPendingPrefix && Keys.SyntheticPending == 0
               && FocusWatcher.LastAnnounced != IntPtr.Zero;
    }

    private static GameObject Focus()
    {
        try { return GameRefs.MenuButtons?.caseChangeNow; } catch { return null; }
    }

    private static void Press(KeyCode k)
    {
        Keys.Inject(k);
        _nextAt = Now + KeyGap;
        _count++;
    }

    private static void WaitMenu()
    {
        if (ScreenTracker.CurrentId != MainId || !Settled()) { _stableSince = -1f; return; }
        if (_stableSince < 0f) { _stableSince = Now; return; }
        if (Now - _stableSince < 2f) return;
        Log("TOUR", "początek przeglądu menu (test bez klawiszy, klawisze moda podawane na niby)");
        Next(Phase.ToAchButton, 0.2f);
    }

    private static void ToAchButton()
    {
        if (Now < _nextAt || !Settled()) return;
        var cur = Focus();
        if (cur != null && UiText.SafeName(cur) == "Button Achievement" && FocusWatcher.LastAnnounced == cur.Pointer)
        {
            Next(Phase.EnterAch, 0.6f);
            return;
        }
        if (_count >= 12) { Fail("12 strzałek w dół i zaznaczenie nie doszło do przycisku Osiągnięcia"); return; }
        Press(KeyCode.DownArrow);
    }

    private static void EnterAch()
    {
        if (Now < _nextAt) return;
        if (_count == 0) { Press(KeyCode.Return); _nextAt = Now + 0.5f; return; }
        if (ScreenTracker.CurrentId != AchId || !Settled()) return;

        var ctx = MenuModel.Build(AchId);
        if (ctx == null) { Fail("ekran Osiągnięcia bez modelu"); return; }
        _positions = ctx.Items.Count(i => i.Button != null);
        int entries = ctx.Items.Count(i => i.Achievement);
        Log("TOUR", $"{AchId}: pozycji {_positions}, wpisów osiągnięć {entries}, uwaga do nazwy ekranu: {ctx.Note ?? "brak"}");
        if (_positions == 0 || entries == 0) { Fail("na ekranie Osiągnięcia brak wpisów"); return; }
        Next(Phase.Questions, 1.5f);
    }

    private static void Questions()
    {
        if (Now < _nextAt || !Settled()) return;
        var keys = new[] { Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4 };
        if (_count < keys.Length) { Press(keys[_count]); return; }
        Next(Phase.WalkUp, 0.2f);
    }

    private static void Walk(KeyCode key, Phase then)
    {
        if (Now < _nextAt || !Settled()) return;
        if (_count < _positions) { Press(key); return; }
        Next(then, 0.2f);
    }

    private static void OnEntry()
    {
        if (Now < _nextAt || !Settled()) return;
        if (_count == 0) { Press(KeyCode.UpArrow); return; }
        if (_count == 1) { Press(KeyCode.Return); return; }
        if (_count == 2) { Press(Keys.Info2); return; }
        Next(Phase.CrossCheck, 0.2f);
    }

    private static void CrossCheck()
    {
        if (Now < _nextAt || !Settled()) return;
        var ctx = MenuModel.Build(AchId);
        var entries = ctx?.Items.Where(i => i.Achievement).ToList() ?? new List<MenuItem>();

        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<DataAchievementsValues> data = null;
        int controllers = 0;
        try
        {
            foreach (var ac in Resources.FindObjectsOfTypeAll<AchievementsController>())
            {
                var d = ac == null ? null : ac.dataAchievements;
                if (d == null || d.Length == 0) continue;
                controllers++;
                if (data == null || d.Length == entries.Count) data = d;
            }
        }
        catch (Exception ex) { Log("TEST-INFO", "odczyt AchievementsController: " + ModLog.FirstLine(ex.Message)); }

        C(data != null && data.Length == entries.Count,
            $"ACH: wpisów na ekranie {entries.Count}, osiągnięć w danych gry {(data == null ? "brak" : data.Length.ToString())} (kontrolerów z danymi {controllers})");
        if (data == null) { Next(Phase.Back, 0.3f); return; }

        int got = 0;
        for (int i = 0; i < entries.Count && i < data.Length; i++)
        {
            var go = entries[i].Go;
            var v = data[i];
#if DEMO
            bool dataGot = v != null && v.intNow == v.intMax;
#else
            bool dataGot = v != null && v.get;
#endif
            if (dataGot) got++;
            bool? modGot = AchievementEntry.Got(go);
            bool hidden = AchievementEntry.NameHidden(go);
            string label = AchievementEntry.Label(go, true, out _);
            string shown = UiText.Collapse(AchievementEntry.ShownText(go) ?? string.Empty);

            bool iconIsOwn = false;
            float alpha = -1f;
            try
            {
                var img = go.transform.Find("Icon/Image").GetComponent<UnityEngine.UI.Image>();
                iconIsOwn = v?.icon != null && img.sprite != null && img.sprite.Pointer == v.icon.Pointer;
                alpha = go.transform.Find("TextName").GetComponent<UnityEngine.UI.Text>().color.a;
            }
            catch { }

            string a = alpha.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            Log("TEST-INFO", $"ACH wpis {i + 1}: dane gry {(dataGot ? "zdobyte" : "niezdobyte")}, ikona {(iconIsOwn ? "obrazek tego osiągnięcia" : "inny obrazek")}, napis {(hidden ? "„???”" : "nazwa")}, przezroczystość napisu {a}");
            C(modGot == dataGot, $"ACH wpis {i + 1}: stan z ikony ({(modGot == null ? "nieczytelny" : modGot.Value ? "zdobyte" : "niezdobyte")}) zgodny z danymi gry ({(dataGot ? "zdobyte" : "niezdobyte")})");
            C(hidden == !dataGot, $"ACH wpis {i + 1}: nazwa {(hidden ? "ukryta przez grę" : "widoczna")} przy {(dataGot ? "zdobytym" : "niezdobytym")}");
            C(hidden ? label == Localization.Strings.T("ach.hidden_name") : label == UiText.NormalizeCase(shown) && label.Length > 0 && shown != "NAME",
                $"ACH wpis {i + 1}: etykieta moda to {(hidden ? "„Nazwa ukryta”" : "napis z ekranu")}");
            if (dataGot) C(iconIsOwn, $"ACH wpis {i + 1}: zdobyte, a na ikonie obrazek tego osiągnięcia z danych gry");
        }
        _dataGot = got;
        _dataTotal = data.Length;
        Next(Phase.Back, 0.3f);
    }

    private static void BackToMain()
    {
        if (Now < _nextAt) return;
        if (_count == 0) { Press(Keys.Back); _nextAt = Now + 0.5f; return; }
        if (ScreenTracker.CurrentId != MainId || !Settled()) return;
        Next(Phase.Tour, 1.0f);
        _routeStep = 0;
    }

    private static void RouteTick()
    {
        if (Now < _nextAt || !Settled()) return;
        if (_routeStep >= Route.Length) { Next(Phase.Finished, 1.5f); return; }

        var a = Route[_routeStep];
        var cur = Focus();
        string curName = cur == null ? null : UiText.SafeName(cur);

        switch (a.Kind)
        {
            case "goto":
                if (ScreenTracker.CurrentId != a.Screen) { Fail($"trasa: przed „{a.Arg}” ekran {ScreenTracker.CurrentId}, oczekiwany {a.Screen}"); return; }
                if (curName == a.Arg && FocusWatcher.LastAnnounced == cur.Pointer) { StepDone(0.4f); return; }
                if (_count >= 12) { Fail($"trasa: 12 strzałek w dół i zaznaczenie nie doszło do {a.Arg}"); return; }
                Press(KeyCode.DownArrow);
                return;

            case "enter":
                if (_count == 0)
                {
                    if (curName != a.Arg) { Fail($"trasa: Enter miał paść na {a.Arg}, a zaznaczone jest {curName}"); return; }
                    Press(KeyCode.Return);
                    return;
                }
                if (ScreenTracker.CurrentId != a.Screen) return;
                LogCurrent();
                StepDone(1.0f);
                return;

            case "f3":
                if (_count == 0) { Press(Keys.Info3); return; }
                StepDone(0.2f);
                return;

            case "back":
                if (_count == 0) { Press(Keys.Back); return; }
                if (ScreenTracker.CurrentId != a.Screen) return;
                StepDone(1.0f);
                return;
        }
    }

    private static void StepDone(float delay)
    {
        _routeStep++;
        _count = 0;
        _phaseAt = Now;
        _nextAt = Now + delay;
    }

    private static void LogCurrent()
    {
        string id = ScreenTracker.CurrentId;
        var ctx = MenuModel.Build(id);
        if (ctx == null) { Log("TOUR", $"{id}: brak modelu"); return; }
        Log("TOUR", $"{id}: {MenuModel.Title(ctx, out _)} ({ctx.Items.Count} pozycji)");
        foreach (var item in ctx.Items)
            Log("TOUR", $"  {item.LogName}: {ItemReader.Describe(ctx, item, true, out _, extras: true)}");
        foreach (var info in ctx.InfoTexts)
            Log("TOUR", $"  tekst: {UiText.PathOf(info)}");
    }

    private static void Fail(string why)
    {
        _done = true;
        Log("TEST-FAIL", why);
        try { Log("TEST-FAIL-STATE", $"faza {_phase}, ekran moda {ScreenTracker.CurrentId}, zaznaczenie {UiText.PathOf(Focus())}"); } catch { }
        Check();
        PrefsGuard.End(final: true, why: "niepowodzenie testu menu");
    }

    private static void Finish()
    {
        if (Now < _nextAt) return;
        _done = true;
        Log("TEST-DONE", "przegląd menu skończony; gra zostaje w menu głównym");
        Check();
        PrefsGuard.End(final: true, why: "koniec testu menu");
    }

    private static void Check()
    {
        string text;
        try
        {
            using var fs = new FileStream(ModLog.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            text = sr.ReadToEnd();
        }
        catch (Exception ex) { Log("TEST-CHECK", "nie da się przeczytać logu: " + ex.Message); return; }

        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        static string Body(string l, string kind)
        {
            int i = l.IndexOf(" " + kind + " ", StringComparison.Ordinal);
            return i < 0 ? string.Empty : l[(i + kind.Length + 2)..];
        }
        bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

        int achFrom = lines.FindIndex(l => l.Contains(" SCREEN ") && l.TrimEnd().EndsWith("-> " + AchId));
        int achTo = achFrom < 0 ? -1 : lines.FindIndex(achFrom + 1, l => l.Contains(" SCREEN ") && l.Contains(AchId + " -> "));
        if (achTo < 0) achTo = lines.Count;
        var ach = achFrom < 0 ? new List<string>() : lines.GetRange(achFrom, achTo - achFrom);

        int lastKey = achFrom <= 0 ? -1 : lines.FindLastIndex(achFrom, l => l.Contains(" KEY-TEST "));
        C(lastKey >= 0 && lines[lastKey].Contains("KEY-TEST Return"), "ACH: ekran Osiągnięcia otwarty Enterem na przycisku Osiągnięcia");
        string summary = _dataGot < 0 ? null : Localization.Strings.T("ach.summary", _dataGot, _dataTotal - _dataGot);
        C(summary != null && ach.Any(l => IsSay(l) && l.Contains("Osiągnięcia, " + summary + ".")),
            $"ACH: przy wejściu nazwa ekranu z liczbą zdobytych według danych gry ({summary ?? "brak danych"})");

        var achSay = ach.Where(IsSay).ToList();
        C(achSay.Count > 0 && !achSay.Any(l => l.Contains("Ach Simple") || l.Contains("(Clone)")),
            $"ACH: żadne zdanie nie zawiera nazwy obiektu (Ach Simple, (Clone)); zdań na tym ekranie {achSay.Count}");
        C(!achSay.Any(l => l.Contains("bez etykiety")), "ACH: żadnej pozycji bez etykiety");
        C(!lines.Any(l => l.Contains("Brak etykiety dla \"Ach Simple")), "ACH: brak ostrzeżenia o brakującej etykiecie wpisu");

        var entryFocus = ach.Where(l => l.Contains(" FOCUS ") && l.Contains("/Ach Simple")).Select(l => Body(l, "FOCUS")).ToList();
        var positions = new HashSet<int>();
        bool formatOk = entryFocus.Count > 0;
        foreach (var f in entryFocus)
        {
            string desc = f.Contains(" -> ") ? f[(f.IndexOf(" -> ", StringComparison.Ordinal) + 4)..] : f;
            var m = System.Text.RegularExpressions.Regex.Match(desc, @"^(.+), (zdobyte|niezdobyte), (\d+) z (\d+)$");
            if (!m.Success || int.Parse(m.Groups[4].Value) != _positions) { formatOk = false; continue; }
            positions.Add(int.Parse(m.Groups[3].Value));
        }
        int entryCount = Math.Max(0, _positions - 1);
        C(formatOk && positions.Count == entryCount && Enumerable.Range(1, entryCount).All(positions.Contains),
            $"ACH: każdy wpis powiedziany jako „etykieta, stan, x z {_positions}” ({entryFocus.Count} zaznaczeń, różnych pozycji {positions.Count} z {entryCount})");

        string F(string ctx) => achSay.FirstOrDefault(l => l.Contains("[" + ctx + "]")) ?? string.Empty;
        C(summary != null && F("f1").Contains("Osiągnięcia, " + Strings5(_positions)) && F("f1").Contains(UiText.NormalizeCase(summary) + "."),
            $"ACH F1: nazwa ekranu, liczba pozycji i zdobyte ({ModLog.FirstLine(Body(F("f1"), "SAY-TEST"))})");
        var f2 = achSay.Where(l => l.Contains("[f2]")).ToList();
        C(f2.Count >= 2 && f2.Any(l => l.Contains("zdobyte")), $"ACH F2: zaznaczona pozycja, także na wpisie ({f2.Count} odpowiedzi)");
        string f3 = F("f3");
        C(f3.Length > 0 && Enumerable.Range(1, _positions).All(k => f3.Contains($"{k} z {_positions}")),
            "ACH F3: cały ekran, każda pozycja po kolei");
        string f4 = Body(F("f4"), "SAY-TEST");
        C(f4.StartsWith("[f4] Osiągnięcia: ", StringComparison.Ordinal) && f4.Contains("%"),
            $"ACH F4: stan gry, na tym ekranie najpierw procent osiągnięć ({ModLog.FirstLine(f4)})");

        int enterAt = ach.FindLastIndex(l => l.Contains("KEY-TEST Return"));
        C(enterAt >= 0 && ach.Skip(enterAt + 1).TakeWhile(l => !l.Contains(" KEY-TEST ")).Any(l => IsSay(l) && (l.Contains("zdobyte") || l.Contains("niezdobyte"))),
            "ACH: Enter na wpisie powtarza wpis");

        int keys = 0, silent = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            if (!lines[i].Contains(" KEY-TEST ")) continue;
            keys++;
            bool said = false;
            for (int j = i + 1; j < lines.Count && !lines[j].Contains(" KEY-TEST "); j++)
                if (IsSay(lines[j])) { said = true; break; }
            if (!said) { silent++; Log("TEST-INFO", "bez odpowiedzi: " + Body(lines[i], "KEY-TEST")); }
        }
        C(keys >= 8 + 2 * _positions && silent == 0, $"po każdym klawiszu moda odpowiedź ({keys} naciśnięć, bez odpowiedzi {silent})");

        C(lines.Any(l => l.Contains(" SCREEN ") && l.Contains(AchId + " -> " + MainId)), "ACH: Backspace wraca do menu głównego");

        foreach (string screen in RouteScreens)
        {
            int from = lines.FindIndex(l => l.Contains(" SCREEN ") && l.TrimEnd().EndsWith("-> " + screen));
            int to = from < 0 ? -1 : lines.FindIndex(from + 1, l => l.Contains(" SCREEN ") && l.Contains(screen + " -> "));
            var seg = from < 0 ? new List<string>() : lines.GetRange(from, (to < 0 ? lines.Count : to) - from);
            string f3s = seg.FirstOrDefault(l => IsSay(l) && l.Contains("[f3]")) ?? string.Empty;
            var items = seg.Where(l => l.Contains(" TOUR   ")).Select(l => Body(l, "TOUR")).Where(b => !b.StartsWith("  tekst:")).ToList();
            bool labelled = items.Count > 0 && items.All(b => b.Length > b.IndexOf(": ", StringComparison.Ordinal) + 2 && !b.Contains("bez etykiety") && !b.Contains("(Clone)"));
            C(from >= 0 && to >= 0 && f3s.Length > 0 && !f3s.Contains("bez etykiety") && labelled,
                $"trasa: {screen.Substring(4)} otwarte Enterem, F3 odpowiada, {items.Count} pozycji z etykietą, Backspace wraca");
        }

        var f3All = lines.Where(l => IsSay(l) && l.Contains("[f3]")).ToList();
        int doubled = f3All.Count(l => l.Contains("?.") || l.Contains("!."));
        C(f3All.Count >= 1 + RouteScreens.Length && doubled == 0,
            $"F3: zdania bez podwójnej interpunkcji „?.” ani „!.” ({f3All.Count} odpowiedzi F3, z podwójną {doubled})");

        C(TestGuards.SelfCheckOk && lines.Any(l => l.Contains("TEST-ACH") && l.Contains("blokada działa")), "osiągnięcia Steam: łatka założona i samosprawdzenie zatrzymane");
        C(!lines.Any(l => l.Contains(" ACH-EVENT ")) && TestGuards.SteamBlockedFromGame == 0, $"osiągnięcia Steam: żadnego zdarzenia osiągnięcia, wywołań Steam z gry {TestGuards.SteamBlockedFromGame}");
        int real = lines.Count(l => l.Contains(" KEY ") && !l.Contains(" KEY-TEST "));
        C(real == 0, real == 0 ? "klawisze z klawiatury: żadnego (test niezakłócony)" : $"klawisze z klawiatury: {real}, test ZAKŁÓCONY");
        C(!lines.Any(l => l.Contains(" STEP-FAIL ")), $"błędy kroków: {lines.Count(l => l.Contains(" STEP-FAIL "))}");
    }

    private static string Strings5(int n) => Localization.Strings.Count(n, "f1.position_forms");
}
