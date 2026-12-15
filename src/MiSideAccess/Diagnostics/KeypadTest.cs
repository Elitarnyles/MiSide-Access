#if FULL
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes.Location6;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class KeypadTest
{
    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    internal static string WrongCode(int i)
    {
        var cands = new[] { "1111", "2222", "3333", "6666", "8888", "1212", "3434" };
        int k = 0;
        foreach (var c in cands)
        {
            if (Location6Keypad.EqualsCode(c)) continue;
            if (k++ == i) return c;
        }
        return "1111";
    }

    internal static PlanRunner.Step Type(PlanRunner R, string name, Func<string> keys, float gap)
    {
        int i = 0;
        float next = 0f;
        string s = null;
        return new PlanRunner.Step
        {
            Name = "klawiatura zamka: " + name,
            Timeout = 40f,
            Init = () => { i = 0; next = 0f; s = null; },
            Run = () =>
            {
                s ??= keys() ?? string.Empty;
                if (Now < next) return PlanRunner.St.Running;
                if (i >= s.Length) return PlanRunner.St.Done;
                char ch = s[i++];
                var k = ch == '<' ? KeyCode.Backspace : KeyCode.Alpha0 + (ch - '0');
                R.Press(k, "klawiatura zamka: " + (ch == '<' ? "Backspace" : "cyfra"));
                next = Now + gap;
                return PlanRunner.St.Running;
            },
        };
    }

    internal static PlanRunner.Step Note(string text) => new() { Name = "notatka", Run = () => { Log("TEST-STEP", text); return PlanRunner.St.Done; } };

    internal static PlanRunner.Step ListedNow(PlanRunner R, string where) => new()
    {
        Name = "sejf na liście: " + where,
        Run = () => { Log("TEST-STEP", $"sejf: mebel na liście ({where}): {(R.Has("Sejf") ? "tak" : "nie")}"); return PlanRunner.St.Done; },
    };

    private static PlanRunner.Step WalkUp() => new()
    {
        Name = "podejście pod klawiaturę bez włączania",
        Timeout = 40f,
        Init = () => { var t = Location6Keypad.SpotTarget(); t.OnUse = null; Walk.Locomotion.Go(t); },
        Run = () => Walk.Locomotion.Active ? PlanRunner.St.Running : PlanRunner.St.Done,
    };

    private static PlanRunner.Step OwnsNow(string where) => new()
    {
        Name = "klawiatura włączona: " + where,
        Run = () => { Log("TEST-STEP", $"sejf: klawiatura włączona ({where}): {(Location6Keypad.Owns ? "tak" : "nie")}"); return PlanRunner.St.Done; },
    };

    private static PlanRunner.Step UnlessOpening(PlanRunner.Step inner) => new()
    {
        Name = inner.Name + " (gdy klamka jeszcze nie ruszyła)",
        Timeout = inner.Timeout,
        Init = () => { if (Location6Keypad.PhaseName == "Ready") inner.Init?.Invoke(); },
        Run = () => Location6Keypad.PhaseName != "Ready" ? PlanRunner.St.Done : inner.Run(),
    };

    private static DateTime _planAt = DateTime.MinValue;

    internal static void Build8(PlanRunner R, PlanRunner.Step downStairs)
    {
        _planAt = DateTime.Now;
        Log("TEST-STEP", $"sejf: plan sceny 8 (T1); cyfry z menu {(Location6Keypad.CodeKnown ? "są" : "BRAK")}");
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 60f));
        R.Add(R.WaitFor("tryb chodzenia", () => GameplayGate.Mode == GameplayMode.Walk, 40f, soft: true));
        R.Add(R.WaitQuiet(15f));
        R.AddCritical(downStairs);
        R.Add(R.WaitQuiet(10f));
        R.Add(R.TargetsReport("dół schodów"));
        R.Add(ListedNow(R, "dół schodów, z daleka"));
        R.Add(R.Do("F1 na dole schodów", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(1.0f));
        R.Add(R.WaitQuiet(15f));
        R.AddCritical(WalkUp());
        R.Add(R.Sleep(1.5f));
        R.Add(R.WaitQuiet(15f));
        R.Add(OwnsNow("po samym podejściu"));
        R.Add(Type(R, "cyfra przy wyłączonej klawiaturze", () => "5", 0.1f));
        R.Add(R.Sleep(1.0f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.Select("Sejf", wait: 8f));
        R.Add(R.Do("Enter na „Sejf”", () => R.Press(Keys.Use, "Enter na „Sejf”")));
        R.AddCritical(R.WaitFor("klawiatura włączona", () => Location6Keypad.Owns, 15f));
        R.Add(R.WaitQuiet(20f));
        AddKeypadChecks(R, lockAtEnd: false);
        R.Add(R.Do("F1 przy klawiaturze", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(1.0f));
        R.Add(R.WaitQuiet(20f));
        R.Add(R.Do("F10 przy klawiaturze", () => R.Press(Keys.Dump, "F10")));
        R.Add(R.Sleep(1.5f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.Do("Shift z Enter (1)", () => R.Press(Keys.Use, "Shift z Enter", KeyCode.LeftShift)));
        R.Add(R.Sleep(1.5f));
        R.Add(R.Do("Shift z Enter (2)", () => R.Press(Keys.Use, "Shift z Enter", KeyCode.LeftShift)));
        R.AddCritical(R.WaitFor("zamek otwarty automatem", () => Location6Keypad.FinalKind == "Open", 20f));
        R.Add(R.WaitQuiet(20f));
        R.Add(R.Do("F1 po otwarciu", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(1.0f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.Select("Sejf", wait: 5f, soft: true));
        R.Add(R.Do("Enter na meblu z zamkiem", () => R.Press(Keys.Use, "Enter na meblu")));
        R.Add(R.WaitFor("klamka przez Enter na meblu", () => Location6Keypad.PhaseName != "Ready", 6f, soft: true));
        R.AddCritical(UnlessOpening(R.Use(Location6Strings.Get("oi.safe_handle"), wait: 8f)));
        R.AddCritical(R.WaitFor("wnętrze opisane", () => SceneBeats.HasFired("kp.inside") || SceneBeats.HasFired("kp.empty"), 20f));
        R.Add(R.WaitQuiet(25f));
        R.AddCritical(R.Use(Location6Strings.Get("oi.safe_console"), wait: 8f));
        R.Add(Note("sejf: rzecz w środku wzięta; dalej gra prowadzi sama do menu"));
        R.Add(R.WaitFor("menu główne", () => SceneKind.IsMenu, 60f));
    }

    internal static void AddKeypadChecks(PlanRunner R, bool lockAtEnd)
    {
        R.Add(Type(R, "zły kod", () => WrongCode(0), 0.45f));
        R.Add(R.Sleep(0.35f));
        R.Add(Type(R, "cyfra w czasie migania", () => "5", 0.1f));
        R.Add(R.Sleep(3.0f));
        R.Add(R.WaitQuiet(10f));
        R.Add(Type(R, "cyfra i Backspace", () => "7<", 0.9f));
        R.Add(R.Sleep(1.5f));
        R.Add(R.WaitQuiet(10f));
        R.Add(Type(R, "cyfra i cisza", () => "9", 0.1f));
        R.Add(R.Sleep(7.0f));
        R.Add(R.WaitQuiet(10f));
        if (!lockAtEnd) return;
        R.Add(Type(R, "drugi zły kod", () => WrongCode(1), 0.45f));
        R.Add(R.Sleep(3.0f));
        R.Add(R.WaitQuiet(10f));
        R.Add(Type(R, "trzeci zły kod", () => WrongCode(2), 0.45f));
        R.AddCritical(R.WaitFor("blokada", () => Location6Keypad.FinalKind == "Lock", 6f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.Do("F1 po blokadzie", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(1.0f));
        R.Add(R.WaitQuiet(10f));
    }

    internal static List<PlanRunner.Step> Plan17(PlanRunner R)
    {
        var tmp = new PlanRunner("sejf17");
        tmp.Add(ListedNow(R, "po wyjściu z klatki"));
        tmp.Add(R.Pass("Sejf", wait: 8f));
        tmp.Add(R.WaitFor("gracz przy klawiaturze", () => Location6Keypad.Owns, 10f));
        tmp.Add(R.WaitQuiet(20f));
        AddKeypadChecks(tmp, lockAtEnd: true);
        return tmp.Steps;
    }

    private static float _menuAt = -1f, _quietAt = -1f;

    internal static void MenuTick()
    {
        if (_menuAt < 0f)
        {
            _menuAt = Now;
            bool fin = false;
            try { fin = GameRefs.Menu?.final ?? false; } catch { }
            Log("TEST-STEP", $"sejf: menu po powrocie; menu po zakończeniu gry: {(fin ? "TAK" : "nie")}, kluczowa chwila trzyma zdania menu: {(Location6Keypad.EndingHolds ? "tak" : "nie")}");
        }
        bool busy = Speech.ProtectedBusy() || Speech.QueueLength > 0;
        if (busy) _quietAt = -1f; else if (_quietAt < 0f) _quietAt = Now;
        if ((Now - _menuAt > 8f && _quietAt > 0f && Now - _quietAt > 2f) || Now - _menuAt > 30f)
            FullPlayAutopilot.Done("sejf: powrót do menu po drodze przy zamku");
    }

    private static bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");
    private static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
    private static readonly Regex Leak = new(@"(?:(?:Wpisane|Kod ze scenki po końcu gry|Na wyświetlaczu|Wyświetlacz sejfu|safe): |Sejf: przycisk |SafeDoorButton )\d", RegexOptions.Compiled);

    private static void Common(string tag, string[] seg, string[] all, Action<bool, string> C)
    {
        int Count(string s) => seg.Count(l => l.Contains(s));
        bool Said(string s) => seg.Any(l => IsSay(l) && l.Contains(s));
        C(all.Any(l => l.Contains(" KP-CODE odczytany z menu: tak")), $"{tag} CODE: cyfry z napisu w menu odczytane (bez wartości)");
        C(seg.Any(l => l.Contains(" FURN-KEEP Sejf:")), $"{tag} KEEP: mebel z zamkiem zostaje na liście (FURN-KEEP)");
        C(Count(" FURN-HIDE Sejf:") == 0, $"{tag} HIDE: mebel z zamkiem nie ustępuje przyciskom (FURN-HIDE {Count(" FURN-HIDE Sejf:")})");
        var listed = seg.FirstOrDefault(l => l.Contains(" TEST-STEP sejf: mebel na liście ("));
        C(listed != null && listed.EndsWith("tak"), $"{tag} LIST: {(listed == null ? "brak sprawdzenia" : Tail(listed, "sejf:"))}");
        C(seg.Any(l => l.Contains(" KP klawiatura włączona:")), $"{tag} OWNS: klawiatura włączona przez gracza");
        C(Said(Location6Strings.Get("kp.intro").Substring(0, 40)), $"{tag} INTRO: zdanie wstępu przy klawiaturze");
        C(Said("Wyświetlacz miga i gaśnie"), $"{tag} WRONG: zły kod (miganie)");
        C(Said(Location6Strings.Get("kp.busy")), $"{tag} BUSY: przycisk w czasie migania");
        C(Said("Cofnięte."), $"{tag} BACK: cofnięcie");
        C(Said(Location6Strings.Get("kp.timeout")), $"{tag} TIMEOUT: skasowanie po czasie");
        C(seg.Count(l => l.Contains(" SILENT-KEY")) == 0, $"{tag} SILENT: klawiszy bez odpowiedzi {seg.Count(l => l.Contains(" SILENT-KEY"))}");
        int leaks = all.Count(l => Leak.IsMatch(l) || (l.Contains(" KEY ") && Regex.IsMatch(l, @" KEY Alpha\d")));
        C(leaks == 0, $"{tag} LOG: wierszy z cyframi wpisu albo kodu w logu {leaks}");
        int react = seg.Count(l => IsSay(l) && l.Contains("Nic się nie zmieniło"));
        C(react == 0, $"{tag} REACTION: zdań „Nic się nie zmieniło” {react}");
    }

    private static bool Said8(string[] seg, string s) => seg.Any(l => IsSay(l) && l.Contains(s));

    internal static void Check8(string[] all, string[] seg, Action<bool, string> C)
    {
        C(seg.Length > 0, "S8K SCENE-ENTRY [8]");
        if (seg.Length == 0) return;
        Common("S8K", seg, all, C);
        bool SaidAll(string s) => all.Any(l => IsSay(l) && l.Contains(s));
        bool F1(string s) => seg.Any(l => l.Contains(" SAY-TEST [f1]") && l.Contains(s));
        int f1Step = Array.FindIndex(seg, l => l.Contains(" TEST-STEP ") && l.Contains(": F1 na dole schodów"));
        string f1Far = f1Step < 0 ? null : seg.Skip(f1Step + 1).FirstOrDefault(l => l.Contains(" SAY-TEST [f1]"));
        string farHead = Location6Strings.Get("kp.f1_far");
        farHead = farHead.Substring(0, farHead.IndexOf('{'));
        C(f1Far != null && f1Far.Contains(farHead), "S8K F1-LIST: F1 na dole schodów mówi, gdzie jest sejf (" + (f1Far == null ? "brak odpowiedzi" : f1Far.Contains(farHead) ? "jest" : "BRAK") + ")");
        C(F1("Kod ze scenki po końcu gry: [cyfry: 4]"), "S8K F1-CODE: F1 przy klawiaturze mówi kod (w logu bez cyfr)");
        var up = seg.FirstOrDefault(l => l.Contains(" TEST-STEP sejf: klawiatura włączona (po samym podejściu)"));
        int onAt = Array.FindIndex(seg, l => l.Contains(" KP klawiatura włączona:")), upAt = Array.FindIndex(seg, l => l == up);
        int introAt = Array.FindIndex(seg, l => l.Contains(" KP zdanie wstępu przy klawiaturze"));
        C(up != null && up.EndsWith("nie") && onAt > upAt && introAt > upAt, $"S8K DEMAND: samo podejście nie włącza klawiatury ({(up == null ? "brak sprawdzenia" : Tail(up, "("))}), włącza Enter");
        C(Said8(seg, Location6Strings.Get("kp.need_on")), "S8K NEED-ON: cyfra przy wyłączonej klawiaturze mówi, czym ją włączyć");
        C(!seg.Any(l => l.Contains("kp:way")), "S8K WAY: dalsza droga nie prowadzi do zamka");
        int intro = seg.Count(l => l.Contains(" KP zdanie wstępu przy klawiaturze"));
        C(intro == 1, $"S8K INTRO-ONCE: zdanie wstępu przy klawiaturze padło {intro} raz(y)");
        bool handleByFurniture = seg.Any(l => l.Contains(" KP Enter na meblu z zamkiem po otwarciu zamka: klamka"));
        C(handleByFurniture, $"S8K HANDLE: Enter na meblu po dobrym kodzie naciska klamkę ({(handleByFurniture ? "tak" : "NIE, klamka przez osobną pozycję")})");
        int dumps = 0, dumpLeaks = 0; bool dumpMasked = false;
        try
        {
            if (Directory.Exists(Probe.DumpDir))
                foreach (var f in Directory.GetFiles(Probe.DumpDir, "dump-*.txt"))
                {
                    if (File.GetLastWriteTime(f) < _planAt || Path.GetFileName(f).StartsWith("dump-siatka", StringComparison.Ordinal)) continue;
                    dumps++;
                    foreach (var l in File.ReadAllLines(f))
                    {
                        if (Leak.IsMatch(l)) dumpLeaks++;
                        if (l.Contains("Kod ze scenki po końcu gry: [cyfry: 4]")) dumpMasked = true;
                    }
                }
        }
        catch (Exception ex) { Log("TEST-INFO", "sejf: odczyt plików zrzutu: " + ex.GetType().Name); }
        C(dumps > 0 && dumpLeaks == 0 && dumpMasked, $"S8K DUMP: plików zrzutu {dumps}, wierszy z cyframi {dumpLeaks}, kod zastąpiony liczbą cyfr: {(dumpMasked ? "tak" : "NIE")}");
        C(seg.Any(l => l.Contains(" KP-AUTO automat rusza")) && seg.Any(l => l.Contains(" KP-STATE Open: wpis 4 cyfr")), "S8K AUTO: automat na żądanie wpisał kod, zamek otwarty po skutku");
        int ach = all.Count(l => l.Contains(" ACH-EVENT ") && !l.Contains("samosprawdzenie"));
        C(ach == 1, $"S8K ACH: zdarzeń osiągnięcia gry {ach} (Steam zablokowany, warunek ogólny)");
        foreach (var id in new[] { "kp.open", "kp.inside" })
        {
            bool beat = seg.Any(l => l.Contains(" BEAT " + id + ":"));
            bool heard = all.Any(l => l.Contains(" WEIGHT-HEARD " + id + ":"));
            C(beat && heard, $"S8K WEIGHT {id}: {(beat ? "padło" : "BRAK")}, {(heard ? "wybrzmiało" : "NIE wybrzmiało")}");
        }
        C(seg.Any(l => l.Contains(" BEAT kp.handle:")) && seg.Any(l => l.Contains(" BEAT kp.take:")), "S8K STEPS: klamka i wzięcie powiedziane");
        bool km = seg.Any(l => l.Contains(" BEAT kp.end:") && l.Contains("kluczowa chwila"));
        bool kmHeard = all.Any(l => l.Contains(" WEIGHT-HEARD kp.end:"));
        bool kmLost = all.Any(l => (l.Contains(" WEIGHT-STALE kp.end:") || l.Contains(" WEIGHT-UNHEARD kp.end:")));
        C(km && kmHeard && !kmLost, $"S8K END: kluczowa chwila {(km ? "padła" : "BRAK")}, {(kmHeard ? "wybrzmiała w całości" : "NIE wybrzmiała")}{(kmLost ? ", przepadła" : string.Empty)}");
        int endAt = Array.FindIndex(all, l => l.Contains(" BEAT kp.end:"));
        int heardAt = Array.FindIndex(all, l => l.Contains(" WEIGHT-HEARD kp.end:"));
        int menuAt = Array.FindIndex(all, l => l.Contains(" TEST-STEP sejf: menu po powrocie"));
        C(menuAt > endAt && endAt >= 0 && heardAt > menuAt, $"S8K MENU: kluczowa chwila brzmiała jeszcze w menu (BEAT {endAt}, menu {menuAt}, wybrzmiała {heardAt})");
        var menuLine = menuAt >= 0 ? all[menuAt] : null;
        C(menuLine != null && menuLine.Contains("menu po zakończeniu gry: nie"), "S8K FINAL: menu bez scenki końca gry (" + (menuLine == null ? "brak" : Tail(menuLine, "menu po")) + ")");
        C(all.Count(l => l.Contains(" MENU-ENDING ") && !l.Contains("scenka: pierwsze")) == 0, "S8K MENU-ENDING: bez wierszy menu po zakończeniu gry");
        int cut = 0;
        if (endAt >= 0 && heardAt > endAt)
            for (int i = endAt + 1; i < heardAt; i++) if (all[i].Contains(" SAY-STOP ") || all[i].Contains(" SAY-CUT ")) cut++;
        C(cut == 0, $"S8K CUT: ucięć mowy w czasie kluczowej chwili {cut}");
        var save = seg.Where(l => l.Contains(" SAVE ")).Select(l => Tail(l, "SAVE")).ToList();
        Log("TEST-INFO", $"sejf: wiersze zapisu gry w scenie 8: {(save.Count == 0 ? "brak" : string.Join(" | ", save))}");
        C(SaidAll(Location6Strings.Get("kp.end").Substring(0, 30)), "S8K END-SAY: zdanie końca wysłane do czytnika");
    }

    internal static void Check17(string[] all, string[] seg, Action<bool, string> C)
    {
        Common("S17K", seg, all, C);
        C(seg.Any(l => l.Contains(" KP-STATE Lock: wpis 4 cyfr")) && seg.Any(l => IsSay(l) && l.Contains("Na wyświetlaczu pojawia się X")), "S17K LOCK: trzeci zły kod blokuje zamek (X)");
        C(seg.Any(l => l.Contains(" SAY-TEST [f1]") && l.Contains(Location6Strings.Get("kp.f1_lock"))), "S17K F1-LOCK: F1 po blokadzie mówi X");
        C(all.Count(l => l.Contains(" ACH-EVENT ") && !l.Contains("samosprawdzenie")) == 0, "S17K ACH: bez osiągnięcia");
    }
}
#endif
