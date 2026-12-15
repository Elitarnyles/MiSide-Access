using System.Text;
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Screens;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class WalkAutopilot
{
    private static bool _init;
    private static bool _done;
    private static int _menuFrames;
    private static float _loadAt = -1f;
    private static bool _continueTried;
    private static float _beyondAt = -1f;
    private static bool _sawFourth;
    private static float _endMenuAt = -1f;
    private static int _endStage;

    private static int StartLocation
    {
        get
        {
            string v = (Settings.DevWalkScene?.Value ?? "2").Trim().ToLowerInvariant();
            if (v == "kontynuuj") return 0;
            return v == "3" ? 3 : 2;
        }
    }

    private static bool FromSecond => StartLocation == 2;

    private static int UntilIndex
    {
        get
        {
            string v = (Settings.DevWalkUntil?.Value ?? string.Empty).Trim();
            return int.TryParse(v, out int n) && n >= 2 ? n + 2 : -1;
        }
    }

    private static string SceneNameOf(int location)
    {
        try
        {
            string path = UnityEngine.SceneManagement.SceneUtility.GetScenePathByBuildIndex(location + 2);
            return string.IsNullOrEmpty(path) ? null : Path.GetFileNameWithoutExtension(path);
        }
        catch { return null; }
    }

    private const string TestName = "Adam";

    private static float Now => Time.realtimeSinceStartup;

    public static void Tick()
    {
#if FULL
        if (Settings.DevWalkRun.Value || Settings.DevPhoneRun.Value) FullPlayAutopilot.Tick();
        return;
#endif
        if (!Settings.DevWalkRun.Value || _done) return;
        if (Settings.DevRunCount > 1) { _done = true; ModLog.Line("TEST-FAIL", "włączone naraz dwa tryby testowe"); return; }

        if (!_init)
        {
            _init = true;
            bool before = Application.runInBackground;
            Application.runInBackground = true;
            Speech.TestSink = true;
            Location4Solver.TvBothGames = StartLocation == 0;
            Location4Solver.TvFirstGame = 0;
            Location4Solver.TvFightStrategy = StartLocation == 0 ? "passive3" : "naive";
            TestInput.SelfCheck();
            ModLog.Line("TEST", $"start trybu testowego chodzenia od lokacji {Settings.DevWalkScene?.Value}, do {(UntilIndex < 0 ? "końca dema" : "lokacji " + Settings.DevWalkUntil?.Value)}; runInBackground było {before}, teraz true; klawisze moda podawane sztucznie (KEY-TEST); gry na telewizorze: {(Location4Solver.TvBothGames ? "obie" : "jedna i klawisz końca grania")}, słuchacz w walce: {Location4Solver.TvFightStrategy}");
        }
        TestGuards.Tick();

        if (SceneKind.IsMenu) { MenuPhase(); return; }
        if (SceneKind.IsLoading || SceneKind.IsLogo) return;
        if (UntilIndex > 0 && SceneKind.BuildIndex == UntilIndex) { Beyond(); return; }
        if (SceneKind.LocationBeyond) { Beyond(); return; }
        if (StartLocation == 0 && !_sawFourth && SceneKind.IsGameplay && !SceneKind.IsFourthLocation) { Fail($"Kontynuuj wczytało inną lokację niż czwarta (numer {SceneKind.BuildIndex})"); return; }
        if (SceneKind.IsFirstLocation) { Fail("wczytała się scena telefonu zamiast lokacji z chodzeniem"); return; }

        if (SceneKind.IsSecondLocation)
        {
            Location2Solver.Tick();
            if (Location2Solver.Aborted) Fail("przebieg przerwany: " + Location2Solver.AbortReason);
            return;
        }
        if (SceneKind.IsThirdLocation)
        {
            Location3Solver.Tick();
            if (Location3Solver.Aborted) Fail("przebieg przerwany: " + Location3Solver.AbortReason);
            return;
        }
        if (SceneKind.IsFourthLocation)
        {
            if (!_sawFourth && StartLocation == 0) ModLog.Line("TEST-MENU", $"Kontynuuj wczytało lokację o numerze {SceneKind.BuildIndex}");
            _sawFourth = true;
            Location4Solver.Tick();
            if (Location4Solver.Aborted) Fail("przebieg przerwany: " + Location4Solver.AbortReason);
        }
    }

    private static void MenuPhase()
    {
        if (_sawFourth) { EndMenu(); return; }
        if (_loadAt > 0f)
        {
            if (Now - _loadAt > 60f)
            {
                if (!_continueTried && GameRefs.SaveExists && StartLocation != 0)
                {
                    _continueTried = true;
                    _loadAt = Now;
                    try { GameRefs.Menu?.ButtonContinue(); ModLog.Line("TEST-MENU", "zapasowo ButtonContinue"); }
                    catch (Exception ex) { ModLog.Call("Menu.ButtonContinue", ex); }
                    return;
                }
                Fail("po 60 s nie wczytała się lokacja z chodzeniem");
            }
            return;
        }
        if (ScreenTracker.CurrentId == "language") { Fail("ekran wyboru języka; test zakłada zapisany wybór"); return; }
        if (ScreenTracker.CurrentId != "loc:Location Menu") { _menuFrames = 0; return; }
        if (++_menuFrames < 60) return;
        var menu = GameRefs.Menu;
        if (menu == null) return;
        _loadAt = Now;
        if (StartLocation == 0)
        {
            if (!GameRefs.SaveExists) { Fail("brak zapisu do kontynuacji"); return; }
            try { menu.ButtonContinue(); ModLog.Line("TEST-MENU", "Menu.ButtonContinue (przycisk Kontynuuj, zapis gracza)"); }
            catch (Exception ex) { ModLog.Call("Menu.ButtonContinue", ex); }
            return;
        }
        if (!FromSecond)
        {
            try { Il2Cpp.GlobalGame.namePlayer = TestName; ModLog.Line("TEST-SIM", $"imię gracza ustawione na {TestName} (jak po grze w telefonie)"); }
            catch (Exception ex) { ModLog.Call("GlobalGame.namePlayer (test)", ex); }
        }
        string scene = SceneNameOf(StartLocation);
        if (scene == null) { Fail($"brak sceny lokacji {StartLocation} w ustawieniach buildu"); return; }
        try
        {
            menu.ButtonLoadScene(scene);
            ModLog.Line("TEST-MENU", $"Menu.ButtonLoadScene (ta sama droga co Kontynuuj), lokacja {StartLocation}");
        }
        catch (Exception ex) { ModLog.Call("Menu.ButtonLoadScene", ex); }
    }

    private static void EndMenu()
    {
        if (_endMenuAt < 0f) { _endMenuAt = Now; ModLog.Line("TEST-MENU", "menu po końcu dema: test niczego nie wczytuje, czeka na ekran z napisem końcowym"); }
        string id = ScreenTracker.CurrentId;
        switch (_endStage)
        {
            case 0:
                if (id == "loc:" + MenuModel.AuthorName && Now - _endMenuAt > 2f)
                {
                    ModLog.Line("TEST-MENU", $"ekran po końcu dema: {id}");
                    _endStage = 1;
                    _endMenuAt = Now;
                    return;
                }
                if (Now - _endMenuAt > 90f) Fail($"po końcu dema brak ekranu twórców (ekran {id})");
                return;
            case 1:
                if (Now - _endMenuAt < 4f) return;
                Input.Keys.Inject(Input.Keys.Info3);
                ModLog.Line("TEST-MENU", "F3 na ekranie po końcu dema");
                _endStage = 2;
                _endMenuAt = Now;
                return;
            case 2:
                if (Now - _endMenuAt < 6f) return;
                string focus = "brak";
                try { var c = GameRefs.MenuButtons?.caseChangeNow; if (c != null) focus = UI.UiText.PathOf(c); } catch { }
                ModLog.Line("TEST-MENU", $"przed Enterem: ekran {id}, zaznaczenie {focus}");
                Input.Keys.Inject(KeyCode.Return);
                ModLog.Line("TEST-MENU", "Enter na ekranie po końcu dema");
                _endStage = 3;
                _endMenuAt = Now;
                return;
            default:
                if (Now - _endMenuAt < 4f) return;
                ModLog.Line("TEST-MENU", $"po Enterze: ekran {id}; {MenuModel.DescribeState(GameRefs.Menu)}");
                Done("koniec dema i ekran w menu");
                return;
        }
    }

    private static void Beyond()
    {
        if (_beyondAt < 0f) _beyondAt = Now;
        if (Now - _beyondAt < 6f) return;
        Done("scena za zasięgiem wersji wczytana");
    }

    public static void Fail(string why)
    {
        if (_done) return;
        _done = true;
        ModLog.Line("TEST-FAIL", why);
        try
        {
            if (SceneKind.IsFourthLocation) Location4Solver.DumpState();
            else if (SceneKind.IsThirdLocation) Location3Solver.DumpState();
            else if (SceneKind.IsSecondLocation) Location2Solver.DumpState();
        }
        catch { }
        try { Probe.DumpCurrentScreen("TEST-FAIL"); } catch { }
        Check();
        PrefsGuard.End(final: true, why: "niepowodzenie testu chodzenia");
    }

    public static void Done(string why)
    {
        if (_done) return;
        _done = true;
        ModLog.Line("TEST-DONE", why);
        Check();
        PrefsGuard.End(final: true, why: "koniec testu chodzenia");
    }

    private static readonly Regex SceneLine = new(@" (?:SCENE|LOCATION) \[(\d+)\] (?!wczytana|za zasięgiem|koniec zasięgu|zasięg wersji)", RegexOptions.Compiled);

    internal static string[] Segment(string[] lines, int scene, bool toEnd = false)
    {
        int start = -1;
        for (int i = 0; i < lines.Length; i++)
        {
            var m = SceneLine.Match(lines[i]);
            if (!m.Success) continue;
            int n = int.Parse(m.Groups[1].Value);
            if (start < 0 && n == scene) { start = i; continue; }
            if (start >= 0 && n != scene && !toEnd) return lines.Skip(start).Take(i - start).ToArray();
        }
        return start < 0 ? Array.Empty<string>() : lines.Skip(start).ToArray();
    }

    private static void C(bool ok, string what) => ModLog.Line("TEST-CHECK", (ok ? "ok   " : "FAIL ") + what);

    private static bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

    private static bool IsFrameFail(string l) => Regex.IsMatch(l, @"^\S+ f\d+ STEP-FAIL ");

    private static void Check()
    {
        string text;
        try
        {
            using var fs = new FileStream(ModLog.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            text = sr.ReadToEnd();
        }
        catch (Exception ex) { ModLog.Line("TEST-CHECK", "nie da się przeczytać logu: " + ex.Message); return; }

        var lines = text.Split('\n');
        var s2 = Segment(lines, SceneKind.SecondLocationIndex);
        var s3 = Segment(lines, SceneKind.ThirdLocationIndex);
        var s4 = Segment(lines, SceneKind.FourthLocationIndex);
        int start = StartLocation;
        bool from2 = start == 2;
        ModLog.Line("TEST-INFO", $"odcinki logu: scena [4] {s2.Length} wierszy, scena [5] {s3.Length} wierszy, scena [6] {s4.Length} wierszy; start {(start == 0 ? "kontynuuj" : start.ToString())}");

        if (from2) CheckScene2(s2);
        if (start == 2 || start == 3) CheckScene3(s3, from2);
        bool untilBefore4 = UntilIndex > 0 && UntilIndex <= SceneKind.FourthLocationIndex - 1;
        if (!untilBefore4) CheckScene4(lines, s4, start, both: start == 0, fromPrevious: start == 2 || start == 3);

        int cov = lines.Count(l => l.Contains(" COVERAGE "));
        C(cov == 0, $"COVERAGE: zdań o końcu zasięgu wersji {cov}");
        double perf = Core.PerfTotalMs();
        ModLog.Line("PERF", Core.PerfReport());
        TestPerf.Check(C, perf < 1.0, $"PERF: kroki moda średnio {perf:F2} ms na klatkę");
        C(lines.Count(IsFrameFail) == 0, $"błędy kroków klatki {lines.Count(IsFrameFail)}");
        C(lines.Count(l => l.Contains("SILENT-KEY")) == 0, $"KEYS: klawisze bez odpowiedzi {lines.Count(l => l.Contains("SILENT-KEY"))}");
        string wanted = TestVoice.Wanted;
        if (wanted != null) VoiceTestChecks.Run(lines.Select(l => l.TrimEnd('\r')).ToArray(), wanted.Length > 0, C);
    }

    private static readonly Regex FrameRx = new(@"^\S+ f(\d+) ", RegexOptions.Compiled);

    private static int FrameOf(string l)
    {
        var m = FrameRx.Match(l);
        return m.Success ? int.Parse(m.Groups[1].Value) : -1;
    }

    private static List<(int From, int To)> Spans(string[] lines, Func<string, bool> open, Func<string, bool> close)
    {
        var list = new List<(int, int)>();
        int from = -1;
        for (int i = 0; i < lines.Length; i++)
        {
            if (from < 0 && open(lines[i])) from = i;
            else if (from >= 0 && close(lines[i])) { list.Add((from, i)); from = -1; }
        }
        if (from >= 0) list.Add((from, lines.Length - 1));
        return list;
    }

    private static readonly Regex BacklogRx = new(@"kończy się za (\d+\.\d+) s, zdania moda o telewizorze za (\d+\.\d+) s", RegexOptions.Compiled);
    private static readonly Regex ThreatRx = new(@"trudność (-?\d+)", RegexOptions.Compiled);

    private static void CheckTv(string[] all, string[] lines, bool both)
    {
        int Count(string needle) => lines.Count(l => l.Contains(needle));
        bool fightPlayed = lines.Any(l => l.Contains(" TV gra na ekranie: fight"));
        bool icePlayed = lines.Any(l => l.Contains(" TV gra na ekranie: penguin"));
        ModLog.Line("TEST-INFO", $"telewizor: gry w tym przebiegu: {(fightPlayed ? "walka " : string.Empty)}{(icePlayed ? "lodowisko" : string.Empty)}");

        C(all.Count(l => l.Contains(" TEST-PATH ")) == 0, $"S4 TV: zero drogi testowej (TEST-PATH {all.Count(l => l.Contains(" TEST-PATH "))})");
        var audio = all.FirstOrDefault(l => l.Contains(" AUDIO ") && l.Contains("samosprawdzenie"));
        C(audio != null && audio.Contains("działają"), $"S4 AUDIO: {(audio == null ? "brak wiersza" : Tail(audio, "AUDIO"))}");
        int audible = all.Count(l => l.Contains(" SND-AUDIBLE ") && l.Contains("energia na wyjściu"));
        int silent = all.Count(l => l.Contains(" SND-AUDIBLE ") && l.Contains("BRAK energii"));
        bool modMuted = all.Any(l => l.Contains(" TEST-MUTE-MOD ") && l.Contains("głośnością 0"));
        C(modMuted ? silent == 0 : audible > 0 && silent == 0, $"S4 SND-AUDIBLE: dźwięków z energią na wyjściu {audible}, bez energii {silent}{(modMuted ? " (dźwięki moda wyciszone w teście, pomiar pominięty)" : string.Empty)}");

        int menuSaid = Count(" TV menu: ");
        int dPress = 0, dOk = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!(lines[i].Contains(" TEST-SIM ") && lines[i].Contains("zamiast D gry"))) continue;
            dPress++;
            for (int j = i + 1; j < lines.Length; j++)
            {
                if (lines[j].Contains(" TV menu: ")) { dOk++; break; }
                if (lines[j].Contains(" TEST-SIM ") && lines[j].Contains("menu telewizora")) break;
            }
        }
        C(menuSaid > 0 && dOk == dPress, $"S4 TV MENU: zdań o menu {menuSaid}; przesunięć podświetlenia {dPress}, z własnym zdaniem {dOk}");
        int navSaid = lines.Count(l => l.Contains(" SAY-TEST [tv-nav]"));
        if (dPress > 0) C(navSaid >= dPress, $"S4 TV MENU: zmiany podświetlenia we własnym kontekście, z przerwaniem ({navSaid})");
        int games = Count(" TV gra na ekranie: ");
        int intros = lines.Count(l => l.Contains(" TV start gry: "));
        int introLong = lines.Count(l => l.Contains(" TV start gry: ") && Tail(l, "start gry:").Length - "start gry:".Length > 100);
        C(games >= (both ? 2 : 1) && intros == games && introLong == 0, $"S4 TV: gier na ekranie {games}, krótkich zdań ze sterowaniem przy starcie gry {intros}, dłuższych niż 100 znaków {introLong}");
        var legendOk = lines.Where(l => l.Contains(" TEST-STEP ") && l.Contains("objaśnienie gry") && l.Contains("wybrzmiało przed wyborem:")).ToList();
        C(legendOk.Count >= games && legendOk.All(l => l.Contains("wybrzmiało przed wyborem: True")), $"S4 TV LEGEND: objaśnienie gry w menu wybrzmiało przed wyborem: {string.Join(" | ", legendOk.Select(l => Tail(l, "objaśnienie gry")))}");

        var rounds = Spans(lines, l => l.Contains(" TV-FIGHT ") && l.Contains(": start"), l => l.Contains(" TV-FIGHT ") && l.Contains(": koniec"));
        var maps = Spans(lines, l => l.Contains(" TV-PENGUIN ") && Regex.IsMatch(l, @"mapa \d+: start"), l => l.Contains(" TV-PENGUIN ") && Regex.IsMatch(l, @"mapa \d+: koniec"));
        var allowed = new[] { "[f1]", "[f2]", "[f3]", "[f4]", "[walk-nav]", "[volume]", "[dialogue]", "[speaker]" };
        int talk = 0;
        string talkFirst = null;
        foreach (var (a, b) in rounds.Concat(maps))
        {
            for (int i = a; i <= b; i++)
            {
                if (!lines[i].Contains(" SAY-TEST ")) continue;
                if (allowed.Any(x => lines[i].Contains(x))) continue;
                talk++;
                talkFirst ??= Tail(lines[i], "SAY-TEST");
            }
        }
        C((rounds.Count + maps.Count) > 0 && talk == 0, $"S4 EAR: w rundach ({rounds.Count}) i na mapach ({maps.Count}) mod zaczyna mówić tylko w odpowiedzi na klawisze: zdań spoza nich {talk}{(talkFirst == null ? string.Empty : ", pierwsze: " + talkFirst)}");

        var backlog = lines.Where(l => l.Contains(" SAY-BACKLOG ")).ToList();
        double worstAll = 0, worstOwn = 0;
        foreach (var l in backlog)
        {
            var m = BacklogRx.Match(l);
            if (!m.Success) continue;
            worstAll = Math.Max(worstAll, double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
            worstOwn = Math.Max(worstOwn, double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
        }
        int cutAtStart = lines.Count(l => l.Contains(" SAY-CUT ") && l.Contains("start rundy"));
        C(backlog.Count == rounds.Count + maps.Count && worstOwn <= 1.0 && worstAll <= 1.5 && cutAtStart == 0,
            $"S4 EAR BACKLOG: startów rund i map {rounds.Count + maps.Count}, wierszy zaległości {backlog.Count}; najdłużej po starcie: zdania moda {worstOwn:F1} s, cała mowa {worstAll:F1} s; ucięć na starcie {cutAtStart}");

        double worstGap = 0;
        foreach (var (a, b) in rounds)
        {
            double last = Time0(lines[a]);
            bool loop = false;
            for (int i = a; i <= b; i++)
            {
                if (!(lines[i].Contains(" SND ") && lines[i].Contains("g=walka.mita"))) continue;
                double t = Time0(lines[i]);
                if (!loop) worstGap = Math.Max(worstGap, t - last);
                last = t;
                loop = lines[i].Contains("e=ciagly");
            }
            if (!loop) worstGap = Math.Max(worstGap, Time0(lines[b]) - last);
        }
        if (rounds.Count > 0) C(worstGap <= 1.1, $"S4 EAR: dźwięk przeciwniczki co najmniej raz na sekundę rundy (najdłuższa przerwa {worstGap:F2} s)");

        var threats = lines.Where(l => l.Contains(" TEST-THREAT ")).Select(l => (Frame: FrameOf(l), Level: ThreatRx.Match(l) is var tm && tm.Success ? int.Parse(tm.Groups[1].Value) : -1)).ToList();
        var cues = lines.Where(l => l.Contains(" SND ") && l.Contains("g=walka.atak")).Select(FrameOf).ToList();
        bool Near(int cue, int threat) => cue - threat >= -15 && cue - threat <= 3;
        int matched = threats.Count(t => cues.Any(c => Near(c, t.Frame)));
        int falseCues = cues.Count(c => !threats.Any(t => Near(c, t.Frame)));
        var offsets = threats.Select(t => cues.Where(c => Near(c, t.Frame)).Select(c => c - t.Frame).DefaultIfEmpty(999).OrderBy(Math.Abs).First()).Where(o => o != 999).ToList();
        if (rounds.Count > 0)
        {
            C(threats.Count > 0 && matched == threats.Count && falseCues * 10 <= Math.Max(1, cues.Count),
                $"S4 EAR THREAT: ataków według świstu gry {threats.Count}, z sygnałem moda {matched}; sygnałów moda {cues.Count}, bez świstu {falseCues}; przesunięcie w klatkach od {(offsets.Count == 0 ? 0 : offsets.Min())} do {(offsets.Count == 0 ? 0 : offsets.Max())}");
            var top = threats.Where(t => t.Level == 0).ToList();
            int topOk = top.Count(t => cues.Any(c => Near(c, t.Frame)));
            if (Location4Solver.TvFightStrategy == "passive3")
                C(top.Count > 0 && topOk == top.Count, $"S4 EAR THREAT: przy najwyższej trudności ataków {top.Count}, z sygnałem moda {topOk}");
            else ModLog.Line("TEST-INFO", $"atak przy najwyższej trudności: {top.Count}, z sygnałem {topOk}");
        }
        var anim = lines.FirstOrDefault(l => l.Contains(" ANIM ") && l.Contains("stan animatora"));
        ModLog.Line("TEST-INFO", $"ANIM: {(anim == null ? "brak potwierdzenia nazwy stanu" : Tail(anim, "ANIM"))}");

        var fightEnd = lines.FirstOrDefault(l => l.Contains(" TEST-JUDGE ") && l.Contains("walka koniec:"));
        var fightSaid = lines.FirstOrDefault(l => l.Contains(" SAY-TEST ") && l.Contains("Koniec walki. Wygrane rundy:"));
        bool fightSame = fightEnd != null && fightSaid != null && Regex.Match(fightEnd, @"wygrane gracza (\d+), przegrane (\d+)") is var fm && fm.Success
                         && fightSaid.Contains($"ty {fm.Groups[1].Value}, Mita {fm.Groups[2].Value}");
        if (fightPlayed) C(fightSame, $"S4 EAR: walka dokończona, zdanie moda zgodne z grą: {(fightEnd == null ? "brak wyniku" : Tail(fightEnd, "walka koniec:"))}; mod: {(fightSaid == null ? "brak zdania" : Tail(fightSaid, "Koniec walki."))}");
        int roundsWon = lines.Count(l => l.Contains(" TEST-JUDGE ") && l.Contains("walka runda") && l.Contains("dla gracza"));
        int roundsLost = lines.Count(l => l.Contains(" TEST-JUDGE ") && l.Contains("walka runda") && l.Contains("dla przeciwniczki"));
        ModLog.Line("TEST-INFO", $"walka (słuchacz {Location4Solver.TvFightStrategy}): rund wygranych {roundsWon}, przegranych {roundsLost}");
        if (icePlayed)
        {
            var mapLines = lines.Where(l => l.Contains(" TEST-JUDGE ") && l.Contains("lodowisko mapa") && l.Contains("koniec:")).ToList();
            var iceEnd = lines.FirstOrDefault(l => l.Contains(" TEST-JUDGE ") && l.Contains("lodowisko koniec:"));
            C(mapLines.Count == 2 && iceEnd != null, $"S4 EAR: lodowisko dokończone, map {mapLines.Count}: {string.Join(" | ", mapLines.Select(l => Tail(l, "koniec:")))}");
            double iceGap = 0;
            foreach (var (a, b) in maps)
            {
                double last = Time0(lines[a]);
                for (int i = a; i <= b; i++)
                {
                    if (!(lines[i].Contains(" SND ") && lines[i].Contains("g=pingwiny.cel"))) continue;
                    double t = Time0(lines[i]);
                    iceGap = Math.Max(iceGap, t - last);
                    last = t;
                }
            }
            C(maps.Count > 0 && iceGap <= 1.1, $"S4 EAR: impuls celu na lodowisku co najmniej raz na sekundę (najdłuższa przerwa {iceGap:F2} s)");
            int mitaTone = 0;
            foreach (var (a, b) in maps) for (int i = a; i <= b; i++) if (lines[i].Contains(" SND ") && lines[i].Contains("g=pingwiny.mita") && lines[i].Contains("e=ciagly")) mitaTone++;
            C(mitaTone > 0 && lines.Count(l => l.Contains(" SND ") && l.Contains("g=pingwiny.mita") && l.Contains("e=cisza") && l.Contains("daleko")) == 0, $"S4 EAR: ton przeciwniczki na lodowisku przez całą mapę (wierszy tonu {mitaTone})");
            var walls = lines.Where(l => l.Contains(" TV-PENGUIN ") && l.Contains("ostrzeżeń")).Select(l => Tail(l, "sprawdzeń")).ToList();
            ModLog.Line("TEST-INFO", $"lodowisko, ostrzeżenia przed ścianą: {string.Join(" | ", walls)}; wierszy dźwięku ostrzeżenia {Count("g=pingwiny.sciana")}");
        }
        if (both) C(lines.Any(l => l.Contains(" TEST-STEP ") && l.Contains("sesja przy telewizorze skończona sama")), "S4 TV: po obu grach sesja kończy się sama");
        else C(lines.Any(l => l.Contains(" TEST-STEP ") && l.Contains("sesja przy telewizorze skończona klawiszem")), "S4 TV: wyjście klawiszem końca grania po pierwszej grze");
        int tvEnd = Array.FindIndex(lines, l => l.Contains(" TEST-STEP ") && l.Contains("sesja przy telewizorze skończona"));
        C(tvEnd >= 0 && lines.Skip(tvEnd).Any(l => l.Contains(" TEST-STEP ") && l.Contains("G użyło")), "S4 TV: rozmowy poboczne wróciły po sesji (G na następnej rzeczy)");

        int s4From = Array.FindIndex(all, l => l.Contains($" SCENE [{SceneKind.FourthLocationIndex}]"));
        int s4To = s4From < 0 ? -1 : Array.FindIndex(all, s4From + 1, l => Regex.IsMatch(l, @" SCENE \[\d+\]"));
        if (s4To < 0) s4To = all.Length;
        var sims = all.Select((l, i) => (l, i)).Where(x => x.l.Contains(" TEST-SIM ") && x.l.Contains("wejście:")
            && (s4From < 0 || (x.i > s4From && x.i < s4To))
            && !x.l.Contains("wejście: Shift wciśnięte") && !x.l.Contains("wejście: Shift puszczone")).ToList();
        int simOk = 0;
        string simBad = null;
        foreach (var (l, i) in sims)
        {
            var m = Regex.Match(l, @"przyczyna: wiersz (\d+), (\d+\.\d+) s po nim");
            bool ok = m.Success && double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture) >= 0.40;
            if (ok)
            {
                int n = int.Parse(m.Groups[1].Value);
                ok = n >= 1 && n <= all.Length && (all[n - 1].Contains(" SND ") || all[n - 1].Contains(" SAY-TEST ")) && n - 1 < i;
            }
            if (ok) simOk++; else simBad ??= Tail(l, "wejście:");
        }
        C(sims.Count > 0 && simOk == sims.Count, $"S4 EAR: zmian wejścia testu {sims.Count}, z przyczyną w dźwięku albo zdaniu moda co najmniej 0,40 s wcześniej {simOk}{(simBad == null ? string.Empty : ", pierwsza zła: " + simBad)}");
        if (fightPlayed && Location4Solver.TvFightStrategy == "naive") C(all.Any(l => l.Contains(" TEST-INPUT ") && l.Contains("rusza postacią")), "S4 EAR: podstawione wejście naprawdę rusza postacią w walce");
        if (icePlayed) C(all.Any(l => l.Contains(" TEST-INPUT ") && l.Contains("pcha pingwina")), "S4 EAR: podstawione wejście naprawdę pcha pingwina");
        int vol = lines.Count(l => l.Contains(" SAY-TEST ") && l.Contains("[volume]") && l.Contains("Dźwięki moda:"));
        int volTone = lines.Count(l => l.Contains(" SND ") && l.Contains("g=glosnosc"));
        C(vol >= 2 && volTone >= 2, $"S4 VOLUME: zmiana głośności lewym Altem z minusem i ze znakiem równości, wartość powiedziana ({vol}), próbka dźwięku ({volTone})");
        ModLog.Line("TEST-INFO", $"telewizor: wierszy SND {Count(" SND ")}, wstrzymanych zdań w rundzie {Count("SAY-HOLD")}, przepadłych po rundzie {lines.Count(l => l.Contains("SAY-STALE") && l.Contains("wstrzymane w rundzie"))}, podstawionych zmian wejścia {sims.Count}");
    }

    private static void CheckNarrationLabels(string[] lines)
    {
        var modCtx = new[] { "[puzzle]", "[tv-nav]", "[tv-legend]", "[cards-nav]", "[f1]", "[f2]", "[f3]", "[f4]", "[walk-nav]", "[volume]" };
        bool inGame = false, narrated = false;
        int need = 0, ok = 0;
        string bad = null;
        foreach (var l in lines)
        {
            if (l.Contains(" MINIGAME start:")) { inGame = true; narrated = false; continue; }
            if (l.Contains(" MINIGAME koniec:")) { inGame = false; narrated = false; continue; }
            if (!inGame || !l.Contains(" SAY-TEST ")) continue;
            if (l.Contains("[speaker]"))
            {
                string who = l.Substring(l.IndexOf("[speaker]", StringComparison.Ordinal) + "[speaker]".Length).TrimStart(' ', '+').Trim();
                if (narrated) { need++; if (who.StartsWith("Mita", StringComparison.Ordinal)) ok++; else bad ??= who; }
                narrated = false;
                continue;
            }
            if (l.Contains("[dialogue]"))
            {
                if (l.Contains("(powtórka)")) continue;
                string body = l.Substring(l.IndexOf("[dialogue]", StringComparison.Ordinal) + "[dialogue]".Length).TrimStart(' ', '+').Trim();
                if (body.StartsWith("Ty:", StringComparison.Ordinal)) { narrated = false; continue; }
                if (narrated)
                {
                    need++;
                    if (body.StartsWith("Mita:", StringComparison.Ordinal)) ok++;
                    else bad ??= body;
                }
                narrated = false;
                continue;
            }
            if (l.Contains("(powtórka)")) continue;
            if (modCtx.Any(c => l.Contains(c))) narrated = true;
        }
        C(need > 0 && ok == need, $"S4 MINIGAME LABEL: kwestii postaci po zdaniu moda w minigrze {need}, z „Mita:” {ok}{(bad == null ? string.Empty : ", pierwsza bez: " + bad)}");
    }

    internal static void CheckScene4(string[] all, string[] lines, int start, bool both, bool fromPrevious)
    {
        int Count(string needle) => lines.Count(l => l.Contains(needle));
        int Said(string needle) => lines.Count(l => IsSay(l) && l.Contains(needle));
        int Index(Func<string, bool> f) => Array.FindIndex(lines, l => f(l));

        C(lines.Any(l => l.Contains("SCENE [6]")), "S4 SCENE-ENTRY [6]");
        if (lines.Length == 0) return;
        if (start == 0) C(all.Any(l => l.Contains("Kontynuuj wczytało lokację o numerze 6")), "S4 KONTYNUUJ: przycisk Kontynuuj wczytał czwartą lokację");

        var t0 = Time0(lines[0]);
        C(lines.Any(l => IsSay(l) && l.Contains("[scene]") && Time0(l) - t0 <= 3.0), "S4 OPENING: zdanie o tym, co widać, w ciągu 3 s");

        var dlg = lines.Where(l => l.Contains(" DLG3D ")).ToList();
        int ty = dlg.Count(l => l.Contains("motyw 3"));
        int tyOk = dlg.Count(l => l.Contains("motyw 3") && l.Contains(": Ty: "));
        C(dlg.Count >= 80, $"S4 DLG3D: kwestii {dlg.Count}");
        C(ty > 0 && tyOk == ty, $"S4 DLG3D: kwestii gracza {ty}, z „Ty:” {tyOk}");
        int change = 0, changeOk = 0, lastTheme = -1;
        foreach (var l in dlg)
        {
            int th = l.Contains("motyw 0") ? 0 : l.Contains("motyw 3") ? 3 : -1;
            if (th == 0 && lastTheme != 0) { change++; if (l.Contains(": Mita: ")) changeOk++; }
            lastTheme = th;
        }
        C(change > 0 && changeOk == change, $"S4 DLG3D: „Mita:” przy każdej zmianie mówiącego: {changeOk} z {change}");
        C(Count("DLG3D-MISSING") == 0 && Count("SAY-LOST [dialogue]") == 0, $"S4 DLG3D: brakujące {Count("DLG3D-MISSING")}, porzucone {Count("SAY-LOST [dialogue]")}");
        string lastDialogue = null;
        int staleReturns = 0;
        foreach (var l in lines)
        {
            if (!IsSay(l) || !l.Contains("[dialogue]")) continue;
            int b = l.IndexOf("[dialogue]", StringComparison.Ordinal) + "[dialogue]".Length;
            string rest = l.Substring(b).Replace(" + ", " ").Trim();
            bool repeat = rest.StartsWith("(powtórka)", StringComparison.Ordinal);
            string body = repeat ? rest.Substring("(powtórka)".Length).Trim() : rest.TrimStart('+').Trim();
            if (repeat) { if (body != lastDialogue) staleReturns++; }
            else lastDialogue = body;
        }
        C(staleReturns == 0, $"S4 DIALOGUE: powrót kwestii po nowszej: {staleReturns}");
        var cloneLine = all.LastOrDefault(l => l.Contains(" TEST-CLONES "));
        if (cloneLine != null)
        {
            var cm = Regex.Match(cloneLine, @"widziane \d+: (.*)$");
            var ids = cm.Success ? cm.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList() : new List<string>();
            int read = ids.Count(id => dlg.Any(l => l.Contains(" nr " + id + ":")));
            C(ids.Count > 0 && read == ids.Count, $"S4 CLONES: kwestii-klonów {ids.Count}, przeczytanych {read}");
        }
        else C(false, "S4 CLONES: brak wiersza TEST-CLONES");
#if DEMO
        int en = dlg.Count(l => l.Contains("What are we gonna play?") || l.Contains("So, shall we play another game?"));
        int enOk = lines.Count(l => IsSay(l) && (l.Contains("What are we gonna play? (W co zagramy?)") || l.Contains("So, shall we play another game? (")));
        C(en == 0 || enOk >= en, $"S4 UNTRANSLATED: kwestie po angielsku {en}, z tłumaczeniem {enOk}");
        C(Said("Play (graj)") + Said("Continue (dalej)") + Said("Select a game (") > 0, "S4 UNTRANSLATED: podpis albo klawisz po angielsku z tłumaczeniem");
#else
        C(lines.Count(l => IsSay(l) && (l.Contains("(dalej)") || l.Contains("(graj)") || l.Contains("(W co zagramy?)"))) == 0, "S4 FULL: bez tłumaczeń moda w nawiasie (gra jest po polsku)");
#endif

        var goals = lines.Where(l => l.Contains(" GOAL ")).Select(l => l.Substring(l.IndexOf(" GOAL ") + 6).Split(':')[0].Trim()).Distinct().ToList();
        C(goals.Contains("1") && goals.Contains("2") && goals.Contains("3"), $"S4 GOAL: ogłoszone cele {string.Join(",", goals)}");
        C(lines.Count(l => IsSay(l) && l.Contains("[f4]") && l.Contains("Cel:")) >= 2, $"S4 GOAL: F4 powtarza cel ({lines.Count(l => IsSay(l) && l.Contains("[f4]") && l.Contains("Cel:"))})");

        int doorOpen = Index(l => l.Contains(" TEST-STEP ") && l.Contains("drzwi kuchni otwarte: uruchomione"));
        int firstSight = Index(l => l.Contains(" SIGHT ") && l.Contains("Mita") && (l.Contains(": zdanie") || l.Contains("zobaczona przy rozglądaniu")));
        bool listedEarly = lines.Take(doorOpen < 0 ? lines.Length : doorOpen).Any(l => l.Contains("MITA-UKRYTA") && l.Contains("postać na liście True"));
        C(doorOpen >= 0 && firstSight > doorOpen && !listedEarly, $"S4 MITA-UKRYTA: drzwi kuchni otwarte w wierszu {doorOpen}, pierwsze zdanie o postaci w wierszu {firstSight}, na liście wcześniej: {listedEarly}");
        int greet = Index(l => l.Contains(" DLG3D ") && l.Contains("motyw 0"));
        C(firstSight >= 0 && greet > firstSight, $"S4 SIGHT: postać ogłoszona przed powitaniem (wiersz {firstSight}, kwestia {greet})");

        foreach (var (room, n) in new[] { ("łazienka", 10), ("salon", 22), ("sypialnia", 19), ("kuchnia", 16) })
        {
            int first = FurnFirst(lines, room);
            FurnBest(lines, room, out bool withMeters);
#if DEMO
            C(first == n && withMeters, $"S4 FURN: {room}: {first} mebli przy pierwszym wejściu (oczekiwane {n})");
#else
            C(first > 0 && withMeters, $"S4 FURN: {room}: {first} mebli przy pierwszym wejściu (w demie {n})");
#endif
        }
        C(Count("FURN-UNNAMED") == 0 && Count("FURN-MISSING") == 0, $"S4 FURN: nieznane {Count("FURN-UNNAMED")}, brakujące {Count("FURN-MISSING")} (zniknięte w grze {Count("FURN-GONE")})");
        int dry = lines.Count(l => l.Contains(" WALK-PATH-DRY mebel "));
        int dryOut = lines.Count(l => l.Contains(" WALK-PATH-DRY mebel ") && l.Contains("POZA ZASIĘGIEM"));
        C(dry > 0 && dryOut == 0, $"S4 FURN: trasy na sucho do mebli {dry}, poza zasięgiem {dryOut}");

        var depths = Depths(lines.Where(l => !l.Contains("kieszeń")).ToArray());
        int deep = depths.Count(d => d >= 1.2f);
        C(depths.Count > 0 && deep * 10 >= depths.Count * 8, $"S4 DOOR-STEP: krok w głąb co najmniej 1,2 m w {deep} z {depths.Count} przejść" + (depths.Count > 0 ? $" (od {depths.Min():F2} do {depths.Max():F2} m)" : string.Empty));
        C(Count("kieszeń za progiem") > 0 && Said("Za drzwiami ciemność. Dalej iść się nie da.") > 0, $"S4 POCKET: przejście kończy się w kieszeni zdaniem profilu ({Count("kieszeń za progiem")})");
        C(Said("Utknąłeś") == 0 && Said("lewy Alt z Home") == 0 && Said("Nie da się tędy przejść") == 0, $"S4 POCKET: zero utknięcia ({Said("Utknąłeś")}), podpowiedzi teleportu ({Said("lewy Alt z Home")}) i „nie da się przejść” ({Said("Nie da się tędy przejść")})");
        C(Said("Wokół ciemność") > 0 && Said("Jesteś w ciemności") > 0, "S4 DARK: F1 i B w ciemności");
        C(lines.Any(l => l.Contains(" WORLD-TEXT czytam loading")), "S4 DARK: napis w ciemności przeczytany");

        foreach (var name in new[] { "Trigger Entry Kitchen", "Loading/Trigger" })
        {
            var l = lines.FirstOrDefault(x => x.Contains(" TEST-ZONE " + name + ":"));
            C(NaturalWithin(l, 30.0), $"S4 ZONES: {name}: {(l == null ? "nie ruszyło" : Tail(l, "akcja:"))}");
        }
        var look = lines.FirstOrDefault(x => x.Contains(" TEST-LOOK drzwi wejściowe po odwróceniu wzroku:"));
        C(NaturalWithin(look, 30.0), $"S4 LOOK: drzwi wejściowe po odwróceniu wzroku: {(look == null ? "nie ruszyło" : Tail(look, "akcja:"))}");
        var tdry = lines.FirstOrDefault(l => l.Contains(" TELEPORT-DRY "));
        C(tdry != null && tdry.Contains("ucięte na strefie") && tdry.Contains("Trigger Entry Kitchen"), $"S4 TELEPORT-DRY: {(tdry == null ? "brak" : Tail(tdry, "TELEPORT-DRY"))}");

        int saveSaid = Said("Gra zapisała postęp");
#if FULL
        if (fromPrevious) C(Said("nazwa rozdziału") > 0, $"S4 SAVE: okienko z nazwą rozdziału po wejściu z poprzedniej sceny (zapis {saveSaid})");
        else C(Said("nazwa rozdziału") == 0 && saveSaid == 0, $"S4 SAVE: po wczytaniu z menu bez okienka zapisu ({saveSaid})");
#else
        bool hadSave = lines.Any(l => l.Contains(" SAVE ") && l.Contains("zapis tej sceny już jest"));
        if (start == 2 && !hadSave) C(saveSaid > 0, "S4 SAVE: „Gra zapisała postęp” po wejściu z trzeciej lokacji (bez pliku zapisu tej części)");
        else if (start == 2) C(saveSaid == 0, $"S4 SAVE: zapis tej części już był, gra go nie nadpisuje i nie pokazuje okienka; mod nic nie mówi ({saveSaid})");
        else C(saveSaid == 0, $"S4 SAVE: po Kontynuuj gra nie zapisuje i mod nic o zapisie nie mówi ({saveSaid})");
#endif
        if (lines.Any(l => l.Contains(" DLG3D ") && l.Contains("???")))
            C(lines.Any(l => IsSay(l) && l.IndexOf("znaki zapytania zamiast imienia", StringComparison.OrdinalIgnoreCase) >= 0) && !lines.Any(l => IsSay(l) && l.Contains("[dialogue]") && l.Contains("???")), "S4 NAME: znaki zapytania zamiast imienia mówione słowami");

        CheckTv(all, lines, both);
        CheckNarrationLabels(lines);

        C(Count("TEST-CARD-FAIL") == 0 && Count(" TEST-CARD ") >= 5, $"S4 CARDS: zdania zgodne z grą {Count(" TEST-CARD ")}, niezgodne {Count("TEST-CARD-FAIL")}");
        C(Count(" CARD-ORDER ") > 0, $"S4 CARDS: CARD-ORDER {Count(" CARD-ORDER ")}");
        var cend = lines.FirstOrDefault(l => l.Contains(" TEST-CARD ") && l.Contains("koniec:"));
        C(cend != null && cend.Contains("kart gracza 4"), $"S4 CARDS: {(cend == null ? "brak końca" : Tail(cend, "koniec:"))}");
        C(Said("Twój ruch. Żeton:") >= 4 && Said("Masz w ręce") > 0 && Said("Kładziesz:") >= 4, $"S4 CARDS: tury {Said("Twój ruch. Żeton:")}, rozdanie {Said("Masz w ręce")}, położenia {Said("Kładziesz:")}");
        C(Said("Nic się nie zmieniło") == 0, $"S4: „Nic się nie zmieniło” {Said("Nic się nie zmieniło")}");

        C(Count(" WARDROBE ") > 0 && Said("Szafa ") > 0, $"S4 WARDROBE: zdania o stanie szafy {Count(" WARDROBE ")}");
#if FULL
        bool zostan = FullPlayAutopilot.Variant("zostan");
#else
        const bool zostan = false;
#endif
        if (!zostan)
        {
            C(Said("Zamknięte na kłódkę.") > 0 && lines.Any(l => l.Contains(" TEST-STEP ") && l.Contains("wybór: Q ruszyło dalej")), "S4 CHOICE: kłódka po E, Q rusza dalej");
            C(lines.Any(l => l.Contains(" KEYHINT ") && l.Contains("zamknięte na kłódkę")), "S4 CHOICE: prośba gry z kłódką");
        }
#if FULL
        C(lines.Any(l => l.Contains(" WORLD-TEXT czytam board")), "S4 FULL: tablica przy wyborze przeczytana");
#endif

#if DEMO
        int tailFrom = Array.FindIndex(all, l => l.Contains(" TEST-STEP ") && l.Contains("END: dom zniknął"));
        var tail = tailFrom < 0 ? Array.Empty<string>() : all.Skip(tailFrom).ToArray();
        C(tailFrom >= 0, "S4 END: dom zniknął (koniec dema)");
        C(tail.Count(IsFrameFail) == 0, $"S4 END: żadnych błędów kroków klatki po końcu ({tail.Count(IsFrameFail)})");
        var ach = all.Where(l => l.Contains(" ACH-EVENT ")).ToList();
        int fromGame = all.Count(l => l.Contains("TEST-ACH-BLOCK") && l.Contains("(wywołanie z gry)"));
        C(ach.Any(l => l.Contains("osiągnięcie nr 1") && l.Contains("disableSteam 1")) && ach.All(l => l.Contains("disableSteam 1")),
            $"S4 ACH: zdarzeń osiągnięć {ach.Count}, wszystkie przy disableSteam 1 (gra sprawdza je przed wywołaniem Steam); wywołań Steam z gry zatrzymanych łatką {fromGame}");
        C(all.Any(l => l.Contains("samosprawdzenie: StoreStats() zatrzymane")) || all.Count(l => l.Contains("TEST-ACH-BLOCK")) == 0,
            $"S4 ACH: łatka Steam działa (samosprawdzenie) albo zero wywołań Steam; zatrzymanych {all.Count(l => l.Contains("TEST-ACH-BLOCK"))}");
        int popupsRead = all.Count(l => l.Contains(" POPUP "));
        int popupsSeen = all.Count(l => l.Contains(" TEST-POPUP "));
        C(popupsRead >= popupsSeen, $"S4 POPUP: okienek widzianych {popupsSeen}, przeczytanych {popupsRead}");
        C(all.Any(l => l.Contains("SCENE [2]") && Array.IndexOf(all, l) > tailFrom && tailFrom >= 0), "S4 END: powrót do menu po końcu dema");
        var fin = all.FirstOrDefault(l => l.Contains(" MENU-FINAL "));
        C(fin != null && fin.Contains("Gratulacje"), $"S4 MENU: napis końcowy powiedziany sam: {(fin == null ? "brak" : Tail(fin, "MENU-FINAL"))}");
        if (start == 0) C(fin != null && (fin.Contains("minut") || fin.Contains("sekund") || fin.Contains("godzin")), "S4 MENU: czas przejścia słowami (po Kontynuuj)");
        int finIdx = fin == null ? -1 : Array.IndexOf(all, fin);
        int enterIdx = Array.FindIndex(all, l => l.Contains(" TEST-MENU ") && l.Contains("Enter na ekranie po końcu dema"));
        if (finIdx >= 0 && enterIdx > finIdx)
        {
            var win = all.Skip(finIdx).Take(enterIdx - finIdx).ToList();
            int flips = win.Count(l => l.Contains(" SCREEN ") && l.Contains("-> loc:Location Menu"));
            int under = win.Count(l => l.Contains(" FOCUS ") && l.Contains("/Location Menu/"));
            C(flips == 0 && under == 0, $"S4 MENU: ekran z napisem końcowym stoi do Entera (przeskoków ekranu {flips}, ogłoszonych zaznaczeń spod spodu {under})");
            var before = all.Skip(finIdx).FirstOrDefault(l => l.Contains(" TEST-MENU ") && l.Contains("przed Enterem:"));
            C(before != null && before.Contains("Location Author/"), $"S4 MENU: przed Enterem zaznaczenie na ekranie z napisem: {(before == null ? "brak" : Tail(before, "przed Enterem:"))}");
            var after = all.Skip(enterIdx).FirstOrDefault(l => l.Contains(" TEST-MENU ") && l.Contains("po Enterze:"));
            C(after != null && after.Contains("ekran loc:Location Menu") && after.Contains("zaznaczenie: MenuGame/Canvas/FrameMenu/Location Menu/") && !after.Contains("(ukryte)"),
                $"S4 MENU: Enter na Wstecz prowadzi do menu głównego z widocznym zaznaczeniem: {(after == null ? "brak wiersza" : Tail(after, "po Enterze:"))}");
        }
        else C(false, "S4 MENU: brak napisu końcowego albo Entera testu po nim");
        C(!all.Skip(Math.Max(0, tailFrom)).Any(l => l.Contains(" TEST-MENU ") && l.Contains("ButtonLoadScene")), "S4 MENU: po końcu dema test niczego nie wczytał");
#else
        int endAt = Array.FindIndex(all, l => l.Contains(" BEAT black_end:"));
        if (!zostan)
        {
            C(lines.Any(l => l.Contains(" BEAT black_end:")), "S4 FULL END: obraz gaśnie po geście");
            C(all.Any(l => l.Contains(" SCENE [7]")), "S4 FULL END: gra przechodzi do następnej sceny");
        }
        var achF = all.Where(l => l.Contains(" ACH-EVENT ")).ToList();
        C(achF.All(l => l.Contains("pominięte") || l.Contains("disableSteam")) && TestGuards.SteamBlockedFromGame == 0, $"S4 ACH: zdarzeń osiągnięć {achF.Count}, wszystkie zatrzymane; wywołań Steam z gry {TestGuards.SteamBlockedFromGame}");
        int popupsReadF = all.Count(l => l.Contains(" POPUP "));
        int popupsSeenF = all.Count(l => l.Contains(" TEST-POPUP "));
        C(popupsReadF >= popupsSeenF, $"S4 POPUP: okienek widzianych {popupsSeenF}, przeczytanych {popupsReadF}");
        if (endAt >= 0) C(!all.Skip(endAt).TakeWhile(l => !l.Contains(" SCENE [7]")).Any(IsFrameFail), "S4 FULL END: żadnych błędów kroków klatki między końcem sceny a następną");
#endif
        C(Count("TEST-STEP-FAIL") == 0, $"S4 kroki testu nieudane: {Count("TEST-STEP-FAIL")}");
        C(Count("TEST-FALLBACK") == 0, $"S4 drogi zapasowe testu: {Count("TEST-FALLBACK")}");
        C(Count(" WALK-NUDGE ") == 0, $"S4 przesunięcia przy utknięciu {Count(" WALK-NUDGE ")}");
        int redelivered = lines.Count(l => IsSay(l) && l.Contains("(powtórka)"));
        ModLog.Line("TEST-INFO", $"scena [6]: powtórki {redelivered}, SAY-CUT {Count("SAY-CUT")}, SAY-STALE {Count("SAY-STALE")}, SAY-LOST {Count("SAY-LOST")}, SIGHT {Count(" SIGHT ")}, FACE zdań {lines.Count(l => l.Contains(" FACE ") && l.Contains(": zdanie:"))}, BEAT {Count(" BEAT ")}, MINIGAME {Count(" MINIGAME ")}");
    }

    internal static void CheckScene2(string[] lines)
    {
        int Count(string needle) => lines.Count(l => l.Contains(needle));
        int Said(string needle) => lines.Count(l => IsSay(l) && l.Contains(needle));

        C(lines.Any(l => l.Contains("SCENE [4]")), "SCENE-ENTRY: wczytana lokacja z chodzeniem");
        int firstWalk = Array.FindIndex(lines, l => l.Contains(" GATE ") && l.Contains("-> Walk"));
        int sceneSays = lines.Take(firstWalk < 0 ? lines.Length : firstWalk).Count(l => IsSay(l) && l.Contains("[scene]"));
        C(sceneSays >= 3 && Count("CAM-Y") > 0, $"OPENING-NOT-SILENT: opisów sceny przed pierwszym chodzeniem {sceneSays}, CAM-Y {Count("CAM-Y")}");
        int dlg = Count(" DLG3D ");
        int tyLines = lines.Count(l => l.Contains(" DLG3D ") && l.Contains("motyw 3") && l.Contains(": Ty: "));
        C(dlg >= 3 && tyLines == dlg, $"DLG3D: kwestii {dlg}, z etykietą Ty {tyLines}");
        C(Count("SAY-LOST [dialogue]") == 0, $"DLG3D: porzucone kwestie {Count("SAY-LOST [dialogue]")}");
        var goals = lines.Where(l => l.Contains(" GOAL ")).Select(l => l.Substring(l.IndexOf(" GOAL ") + 6).Split(':')[0].Trim()).Distinct().ToList();
        C(goals.Count >= 1, $"GOAL: ogłoszone cele {string.Join(",", goals)}");
        C(Count("MISSING-NAME") == 0, $"TARGETS: cele bez nazwy {Count("MISSING-NAME")}");
        int marches = lines.Count(l => l.Contains(" WALK-END ") && (l.Contains(" go ") || l.Contains(" pass ")));
        int arrived = lines.Count(l => l.Contains(" WALK-END ") && (l.Contains(" go ") || l.Contains(" pass ")) && l.Contains(": arrived"));
        C(marches > 0 && arrived * 10 >= marches * 8, $"MARCHES: dojścia {arrived} z {marches}");
        C(Count("WALK-FIXED") > 0 && lines.Any(l => l.Contains("WALK-FIXED") && l.Contains("moveV=1")), $"WALK-FIXED z moveV=1: {Count("WALK-FIXED")}");
        C(Count(" WALK-NUDGE ") == 0, $"przesunięcia przy utknięciu {Count(" WALK-NUDGE ")}");
        C(Count(" REACT ") > 0, $"REACT: zdań o zmianach {Count(" REACT ")}");
        int remoteClicks = lines.Count(l => l.Contains(" REMOTE ") && l.Contains("ObjectInteractive.Click"));
        int teleports = lines.Count(l => l.Contains(" TELEPORT ") && l.Contains(" -> "));
        int confirms = lines.Count(l => (l.Contains(" TELEPORT ") || l.Contains(" REMOTE ")) && l.Contains("pytanie o potwierdzenie"));
        int triggerLive = lines.Count(l => l.Contains("TELEPORT-TRIGGER") && !l.Contains("na sucho"));
        int triggerDry = lines.Count(l => l.Contains("TELEPORT-TRIGGER") && l.Contains("na sucho"));
        C(remoteClicks > 0, $"G: użycia z daleka {remoteClicks}");
        C(teleports > 0, $"TELEPORT: przeniesienia {teleports}");
        int remoteConfirms = lines.Count(l => l.Contains(" REMOTE ") && l.Contains("pytanie o potwierdzenie"));
        bool confirmRemote = Settings.ConfirmRemoteUse.Value;
        C(confirms >= teleports + (confirmRemote ? remoteClicks : 0), $"potwierdzenia: {confirms} (teleportów {teleports}, G {remoteClicks}, G z potwierdzeniem: {confirmRemote})");
        C(confirmRemote || remoteConfirms == 0, $"G bez pytania o potwierdzenie: pytań {remoteConfirms}");
        C(triggerLive > 0, $"TELEPORT-TRIGGER na żywo: {triggerLive} (na sucho {triggerDry})");
        bool hintShown = false;
        int staleHints = 0;
        foreach (var l in lines)
        {
            if (l.Contains(" KEYHINT ")) hintShown = !l.Contains("schowana");
            else if (IsSay(l) && l.Contains("[hint]") && l.Contains("(powtórka)") && !hintShown) staleHints++;
        }
        C(staleHints == 0, $"powtórki prośby gry po jej zniknięciu: {staleHints}");
        int redelivered = lines.Count(l => IsSay(l) && l.Contains("(powtórka)"));
        ModLog.Line("TEST-INFO", $"scena [4]: powtórki {redelivered}, SAY-CUT {Count("SAY-CUT")}, SAY-STALE {Count("SAY-STALE")}, SAY-LOST {Count("SAY-LOST")}, LOOKBOX-OUT {lines.Count(l => l.Contains(" LOOKBOX-OUT ") && l.Contains(" -> "))}, G ze wzrokiem na cel {Count("wzrok na cel:")}");
        C(!lines.Any(l => IsSay(l) && l.Contains("Chwila..")), "bez „Chwila..” w zdaniach o marszu");
        C(Said("Tu nie da się kucnąć") > 0, "Z: Tu nie da się kucnąć");
        C(Count(" KEYHINT ") > 0, $"KEYHINT: {Count(" KEYHINT ")}");
        C(Count("PHYS-API") > 0, "PHYS-API zapisane");
        foreach (var room in new[] { "łazienka", "sypialnia", "salon", "kuchnia" })
        {
            int best = FurnBest(lines, room, out bool withMeters);
            C(best > 0 && withMeters, $"FURN: wyposażenie w miejscu {room}: {best} mebli z odległościami");
        }
        var corridor = lines.Where(l => l.Contains(" TEST-FURN korytarz:")).ToList();
        C(corridor.Count > 0 && corridor.All(l => l.Contains("korytarz: 0 |")), "FURN: w korytarzu żadnych mebli");
        C(Count("FURN-UNNAMED") == 0, $"FURN: meble z kolizją, których słownik nie zna: {Count("FURN-UNNAMED")}");
        C(Count("FURN-MISSING") == 0, $"FURN: obiekty ze słownika, których nie ma w scenie: {Count("FURN-MISSING")}");
        C(!lines.Any(l => l.Contains(" FURN-BOX ") && l.Contains("brak pudła")), "FURN: każdy mebel ma pudło");
        int dryFurn = lines.Count(l => l.Contains(" WALK-PATH-DRY mebel "));
        int dryFurnOut = lines.Count(l => l.Contains(" WALK-PATH-DRY mebel ") && l.Contains("POZA ZASIĘGIEM"));
        C(dryFurn > 0 && dryFurnOut == 0, $"FURN: trasy na sucho do mebli: {dryFurn}, poza zasięgiem {dryFurnOut}");
        C(Said("Tego się nie używa") > 0, $"FURN: Enter i G na meblu: „Tego się nie używa” ({Said("Tego się nie używa")})");
        C(Said("Wyposażenie:") > 0, $"FURN: F1 wylicza wyposażenie ({Said("Wyposażenie:")})");
        C(lines.Any(l => l.Contains(" TEST-STEP ") && l.Contains("łazienka: dalszy ciąg gry: tak")), "FURN: łazienka: gra rusza dalej (zamek i szafka)");
        C(lines.Any(l => l.Contains(" TEST-STEP ") && l.Contains("dalszy ciąg gry po samym wejściu z krokiem: tak")), "DOOR-STEP: łazienka: gra rusza dalej po samym wejściu z krokiem w głąb, przed jakimkolwiek marszem");
        C(lines.Any(l => l.Contains(" TEST-STEP ") && l.Contains("marsz do mebla w głębi: arrived")), "FURN: marsz do najdalszego mebla w łazience dochodzi");
        C(lines.Any(l => l.Contains(" TEST-STEP ") && l.Contains("NAV-FOLLOW: przeczytany") && l.Contains(": zgodne")), "NAV-FOLLOW: po przejściu mebla do rzeczy odczyt i zaznaczenie to jeden cel");
        int platformOk = lines.Count(l => l.Contains(" TEST-STEP ") && l.Contains("PLATFORM-DRY "));
        C(platformOk >= 2 && Count("PLATFORM-DRY ") == platformOk, $"PLATFORM-DRY: trasa do stolika obok platformy omija platformę ({platformOk} z {Count("PLATFORM-DRY ")})");
        C(Count("FAKEDOOR:") == 0, $"FAKEDOOR: drzwi, które się nie otwierają, poza swoim pokojem: {Count("FAKEDOOR:")}");
        C(!lines.Any(l => l.Contains(" FURN-GOAL ") && l.Contains("zapas:")), $"FURN: cel marszu do mebla bez drogi zapasowej ({lines.Count(l => l.Contains(" FURN-GOAL ") && l.Contains("zapas:"))})");
        var depths = Depths(lines);
        int deep = depths.Count(d => d >= 1.2f);
        C(depths.Count > 0 && deep * 10 >= depths.Count * 8, $"DOOR-STEP: krok w głąb co najmniej 1,2 m w {deep} z {depths.Count} przejść" + (depths.Count > 0 ? $" (od {depths.Min():F2} do {depths.Max():F2} m)" : string.Empty));
        C(Count("TEST-STEP-FAIL") == 0, $"kroki testu nieudane: {Count("TEST-STEP-FAIL")}");
        C(Count("TEST-FALLBACK") == 0, $"zapasowe drogi testu (teleport, G, przesunięcie testu): {Count("TEST-FALLBACK")}");
        C(Count("WALK-PITCH") > 0, $"WALK-PITCH: poziomowanie wzroku na starcie marszu: {Count("WALK-PITCH")}");

        int faced = Count("wzrok na cel:");
        C(faced >= 3 && remoteClicks >= 3 && Count("SAY-LOST [dialogue]") == 0, $"S2 G: rzeczy z daleka {remoteClicks}, z wzrokiem na cel {faced}, porzucone kwestie {Count("SAY-LOST [dialogue]")}");
        var announced = lines.Where(l => l.Contains(" WORLD-TEXT ") && l.Contains("poza polem widzenia")).Select(l => l.Substring(l.IndexOf(" WORLD-TEXT ", StringComparison.Ordinal) + 12).Split(':')[0].Trim()).Distinct().ToList();
        var readKeys = lines.Where(l => l.Contains(" WORLD-TEXT czytam ")).Select(l => l.Substring(l.IndexOf(" WORLD-TEXT czytam ", StringComparison.Ordinal) + 19).Split(':')[0].Trim()).ToHashSet();
        ModLog.Line("TEST-INFO", $"scena [4]: teksty zapowiedziane poza polem widzenia {announced.Count}, z nich nigdy nieprzeczytane: {string.Join(", ", announced.Where(k => !readKeys.Contains(k)))}");
        string f1 = lines.FirstOrDefault(l => IsSay(l) && l.Contains("[f1]"));
        string f2 = lines.FirstOrDefault(l => IsSay(l) && l.Contains("[f2]"));
        C(f1 != null && f2 != null && !f1.Contains("Na wprost przeszkoda") && !f2.Contains("coś, czego"), $"S2 START-F1-F2: {(f1 == null ? "-" : Tail(f1, "[f1]"))} | {(f2 == null ? "-" : Tail(f2, "[f2]"))}");
#if FULL
        C(lines.Any(l => l.Contains(" BEAT front_try:")), "S2 FULL: próba otwarcia drzwi wejściowych opisana");
        C(lines.Any(l => l.Contains(" TEST-STEP ") && l.Contains("drzwi wejściowe po próbie")) && !lines.Any(l => l.Contains("TEST-STEP-FAIL") && l.Contains("drzwi wejściowe po próbie")), "S2 FULL: po próbie drzwi wejściowe są przejściem, które się nie otwiera");
        C(lines.Any(l => l.Contains(" WORLD-TEXT czytam table_start")), "S2 FULL: napis nad stołem przeczytany");
        C(lines.Any(l => l.Contains(" WORLD-TEXT czytam fridge_letters")), "S2 FULL: magnesy-literki na lodówce przeczytane");
        C(lines.Any(l => l.Contains(" BEAT letters_fall")), "S2 FULL: spadające literki opisane (albo słyszane)");
        C(lines.Any(l => l.Contains(" BEAT letters_back:")), "S2 FULL: literki przyczepione z powrotem opisane");
        C(Count("ITEM-UNNAMED") == 0, $"S2 FULL: rzeczy przy sobie bez nazwy {Count("ITEM-UNNAMED")}");
#endif
    }

    private static int FurnBest(string[] lines, string room, out bool withMeters)
    {
        var furnLines = lines.Where(l => l.Contains(" TEST-FURN " + room + ":")).ToList();
        int best = 0;
        foreach (var l in furnLines)
        {
            var rest = l.Substring(l.IndexOf(" TEST-FURN " + room + ":", StringComparison.Ordinal) + (" TEST-FURN " + room + ":").Length).Trim();
            int bar = rest.IndexOf('|');
            if (bar > 0 && int.TryParse(rest.Substring(0, bar).Trim(), out int n)) best = Math.Max(best, n);
        }
        withMeters = furnLines.Any(l => l.Contains(" m"));
        return best;
    }

    private static int FurnFirst(string[] lines, string room)
    {
        var l = lines.FirstOrDefault(x => x.Contains(" TEST-FURN " + room + ":"));
        if (l == null) return -1;
        var rest = l.Substring(l.IndexOf(" TEST-FURN " + room + ":", StringComparison.Ordinal) + (" TEST-FURN " + room + ":").Length).Trim();
        int bar = rest.IndexOf('|');
        return bar > 0 && int.TryParse(rest.Substring(0, bar).Trim(), out int n) ? n : -1;
    }

    private static List<float> Depths(string[] lines)
    {
        var depths = new List<float>();
        foreach (var l in lines)
        {
            if (!l.Contains(" DOOR-STEP ")) continue;
            int i = l.IndexOf("głębokość ", StringComparison.Ordinal);
            if (i < 0 || l.Contains("pominięty")) continue;
            var num = l.Substring(i + "głębokość ".Length).Split(' ')[0];
            if (float.TryParse(num, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d)) depths.Add(d);
        }
        return depths;
    }

    internal static void CheckScene3(string[] lines, bool fromPrevious)
    {
        int Count(string needle) => lines.Count(l => l.Contains(needle));
        int Said(string needle) => lines.Count(l => IsSay(l) && l.Contains(needle));
        int Index(Func<string, bool> f) => Array.FindIndex(lines, l => f(l));

        C(lines.Any(l => l.Contains("SCENE [5]")), "S3 SCENE-ENTRY [5]");
        if (lines.Length == 0) return;

        var t0 = Time0(lines[0]);
        bool opening = lines.Any(l => IsSay(l) && l.Contains("[scene]") && Time0(l) - t0 <= 3.0);
        C(opening, "S3 OPENING: zdanie o tym, co widać, w ciągu 3 s");

        var dlg = lines.Where(l => l.Contains(" DLG3D ")).ToList();
        int ty = dlg.Count(l => l.Contains("motyw 3"));
        int tyOk = dlg.Count(l => l.Contains("motyw 3") && l.Contains(": Ty: "));
        string firstMita = dlg.FirstOrDefault(l => l.Contains("motyw 0"));
        C(dlg.Count >= 100, $"S3 DLG3D: kwestii {dlg.Count}");
        C(ty > 0 && tyOk == ty, $"S3 DLG3D: kwestii bohatera {ty}, z „Ty:” {tyOk}");
        C(firstMita != null && firstMita.Contains(": Mita: "), "S3 DLG3D: pierwsza kwestia postaci z „Mita:”");
        C(Count("DLG3D-MISSING") == 0 && Count("SAY-LOST [dialogue]") == 0, $"S3 DLG3D: brakujące {Count("DLG3D-MISSING")}, porzucone {Count("SAY-LOST [dialogue]")}");

        int sight = Index(l => l.Contains(" SIGHT ") && l.Contains("Mita") && (l.Contains("zdanie") || l.Contains("zobaczona przy rozglądaniu")));
        int greet = Index(l => l.Contains(" DLG3D ") && l.Contains("motyw 0"));
        C(sight >= 0 && (greet < 0 || sight < greet), $"S3 SIGHT: postać ogłoszona przed pierwszą kwestią powitania (wiersz {sight}, kwestia {greet})");
        int saveLine = Index(l => l.Contains(" SAVE ") && l.Contains("zapisała"));
        if (fromPrevious)
            C(saveLine > greet && greet >= 0 && Said("Gra zapisała postęp") > 0, "S3 SAVE: „Gra zapisała postęp” po powitaniu");
        else
            C(saveLine < 0 && Said("Gra zapisała postęp") == 0, "S3 SAVE: po wczytaniu z menu gra nie zapisuje i mod nic o zapisie nie mówi");

        var choice = lines.Where(l => l.Contains(" CHOICE ")).ToList();
        var opens = choice.Where(l => l.Contains("otwarcie")).ToList();
#if FULL
        bool w1 = opens.Any(l => l.Contains(": 4 odpowiedzi") && l.Contains("(klawisz 1)"));
        C(w1, "S3 CHOICE: okno rozmowy z 4 odpowiedziami, z numerami gry");
#else
        bool w1 = opens.Any(l => l.Contains(": 4 odpowiedzi") && Descending(l));
        C(w1, "S3 CHOICE: okno rozmowy z 4 odpowiedziami, od najwyższego indeksu");
#endif
        var counts = opens.Select(l => { var m = Regex.Match(l, @": (\d+) odpowiedzi"); return m.Success ? int.Parse(m.Groups[1].Value) : -1; }).ToList();
        bool w2 = new[] { 6, 5, 4, 3, 2, 1 }.All(n => counts.Contains(n));
        C(w2, $"S3 CHOICE: okno przy stole z 6, 5, 4, 3, 2 i 1 odpowiedziami (liczby otwarć: {string.Join(",", counts)})");
        C(choice.Count >= 10, $"S3 CHOICE: wierszy {choice.Count}");
        int enters = 0, enterOk = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!(lines[i].Contains(" CHOICE ") && lines[i].Contains("wybór Enterem"))) continue;
            enters++;
            double at = Time0(lines[i]);
            for (int j = i + 1; j < lines.Length && Time0(lines[j]) - at <= 0.5; j++)
                if (IsSay(lines[j]) && lines[j].Contains("[choice]") && lines[j].Contains("Ty: ")) { enterOk++; break; }
        }
        C(enters >= 9 && enterOk == enters, $"S3 CHOICE: po Enterze „Ty:” w 0,5 s: {enterOk} z {enters}");
        C(Said("Wybrano: Nieważne") > 0, "S3 CHOICE: Escape gry rozpoznany („Wybrano: Nieważne”)");
        C(!lines.Any(l => l.Contains(" CHOICE-ANSWER") || (l.Contains("TEST-STEP-FAIL") && l.Contains("CHOICE-ANSWER"))), "S3 CHOICE: każde pytanie z co najmniej dwiema kwestiami postaci w 15 s");
        C(lines.Any(l => l.Contains("CHOICE-ICON") && !l.Contains("TEST-STEP-FAIL")), "S3 CHOICE: po trzech pytaniach bez znaku zapytania");
#if FULL
        C(Said("Escape wybiera tu odpowiedź:") > 0 && Said("Cyfry przy odpowiedziach") > 0, "S3 CHOICE: podpowiedź klawiszy wyboru z odpowiedzią Escape i cyframi gry");
        C(!lines.Any(l => l.Contains(" CHOICE otwarcie") && l.Contains(": 0 odpowiedzi") && !lines.Any(x => x.Contains("odpowiedzi pojawiły się po otwarciu"))), "S3 CHOICE: okno bez odpowiedzi nie ogłoszone jako otwarte");
#else
        C(Said("Escape wybiera tu odpowiedź z dołu listy") > 0, "S3 CHOICE: podpowiedź klawiszy wyboru");
#endif

        var pairs = lines.Where(l => l.Contains(" KEYHINT ") && l.Contains("(naraz 2)")).ToList();
        int scissorSaid = lines.Count(l => IsSay(l) && l.Contains("[hint]") && l.Contains("Podaj nożyczki"));
#if FULL
        C(pairs.Any(l => l.Contains("wyglądają") && l.Contains("zdejmij")), "S3 KEYHINT-PAIR: okulary jednym zdaniem");
        C(pairs.Any(l => l.Contains("Odmów") && l.Contains("Wypij")), "S3 KEYHINT-PAIR: telewizor jednym zdaniem");
        C(pairs.Any(l => l.Contains("sos") && l.Contains("Odmów")), "S3 KEYHINT-PAIR: sos jednym zdaniem");
        bool second = pairs.Any(l => l.Contains("Podaj nożyczki") && l.Contains("Q:"));
        int scissorAny = lines.Count(l => IsSay(l) && (l.Contains("[hint]") || l.Contains("[walk-nav]")) && l.Contains("Podaj nożyczki"));
        C(scissorAny >= (second ? 2 : 1), $"S3 KEYHINT: prośba o nożyczki ({scissorSaid} jako prośba gry, {scissorAny} razem z odpowiedziami na klawisz; druga prośba przy stole: {second})");
        C(lines.Any(l => l.Contains(" BEAT specs_on")), "S3 FULL: postać zakładająca okulary opisana (albo słyszana)");
        if (lines.Any(l => l.Contains("Interface_KeyHint_Key.KeyDown() zamiast E gry") && l.Contains("sos")))
            C(lines.Any(l => l.Contains(" BEAT sauce_player:")) && lines.Any(l => l.Contains(" BEAT hearts:")), "S3 FULL: sos gracza i serduszka opisane");
        int nods = lines.Count(l => l.Contains(" BEAT nod:"));
        ModLog.Line("TEST-INFO", $"scena [5]: kiwnięć głową {nods} (zdań {lines.Count(l => l.Contains(" BEAT nod:") && !l.Contains("poza kadrem"))}), zwrot ku oknom {lines.Any(l => l.Contains(" BEAT windows"))}, WALK-CHAR zejście {lines.Count(l => l.Contains(" WALK-CHAR ") && l.Contains("timeMitaBlock"))}");
#else
        C(pairs.Any(l => l.Contains("Tak") && l.Contains("Q: Nie")), "S3 KEYHINT-PAIR: okulary jednym zdaniem");
        C(pairs.Any(l => l.Contains("Nie próbuj")), "S3 KEYHINT-PAIR: telewizor jednym zdaniem");
        C(pairs.Any(l => l.Contains("Podaj nożyczki") && l.Contains("Cartridge")), "S3 KEYHINT-PAIR: stół jednym zdaniem");
        C(scissorSaid >= 2, $"S3 KEYHINT: prośba o nożyczki powiedziana znowu po powrocie ({scissorSaid})");
#endif

        var goals = lines.Where(l => l.Contains(" GOAL ")).Select(l => l.Substring(l.IndexOf(" GOAL ") + 6).Split(':')[0].Trim()).Distinct().ToList();
        C(goals.Count >= 5, $"S3 GOAL: ogłoszone cele {string.Join(",", goals)}");

        foreach (var name in new[] { "płyta przy ścianie", "pudło wokół postaci", "pudło w drzwiach kuchni", "gest" })
        {
            var l = lines.FirstOrDefault(x => x.Contains(" TEST-LOOK " + name + ":"));
            C(NaturalWithin(l, 10.0), $"S3 LOOK-EVENTS: {name}: {(l == null ? "nie ruszyło" : Tail(l, "akcja:"))}");
        }
        int sideAt = Index(l => l.Contains(" TEST-LOOK pudło wokół postaci:"));
        int carrotAt = Index(l => l.Contains(" TEST-LOOK gest:"));
        int stim2 = Index(l => l.Contains(" SIGHT ") && l.Contains("Mita") && (l.Contains(": zdanie") || l.Contains("zobaczona przy rozglądaniu")));
        int stim9 = Index(l => l.Contains(" BEAT carrot: ") && l.Contains("deskę z marchewką"));
        C(stim2 >= 0 && (sideAt < 0 || stim2 < sideAt), "S3 LOOK-EVENTS: zdanie o postaci przed zdarzeniem wokół postaci");
        C(stim9 >= 0 && (carrotAt < 0 || stim9 < carrotAt), "S3 LOOK-EVENTS: zdanie o geście przed zdarzeniem gestu");
        foreach (var name in new[] { "Trigger hall", "MitaShowMeet", "TriggerDrop Plate", "TriggerNext Quest" })
        {
            var l = lines.FirstOrDefault(x => x.Contains(" TEST-ZONE " + name + ":"));
            bool ok = NaturalWithin(l, 30.0);
            if (name == "TriggerNext Quest") ok = ok && l.Contains("marsz") && l.Contains("Mita");
            C(ok, $"S3 ZONES: {name}: {(l == null ? "nie ruszyło" : Tail(l, "akcja:"))}");
        }

        int cutSims = lines.Count(l => l.Contains(" TEST-SIM ") && l.Contains("krojenie: ruch"));
        int words = lines.Count(l => IsSay(l) && l.Contains("[puzzle]") && (l.EndsWith("w dół") || l.EndsWith("w górę") || l.Contains("] w dół") || l.Contains("] w górę")));
        string cutEnd = lines.FirstOrDefault(l => l.Contains(" TEST-SIM ") && l.Contains("krojenie: koniec"));
        C(cutSims >= 30 && Count("TEST-CUT-MISMATCH") == 0 && words >= 20 && cutEnd != null,
            $"S3 PUZZLE-CUT: ruchów {cutSims}, słów kierunku {words}, kierunek ze słów moda z reakcją 0,4 s, niezgodności {Count("TEST-CUT-MISMATCH")}; {(cutEnd == null ? "bez końca" : Tail(cutEnd, "krojenie:"))}");
        C(Said("Kroisz marchewkę") > 0 && Said("Marchewka pokrojona") > 0, "S3 PUZZLE-CUT: zdanie startowe i koniec");
        C(lines.Any(l => IsSay(l) && l.Contains("Kroisz marchewkę; teraz")) && lines.Any(l => IsSay(l) && l.Contains("[walk-nav]") && (l.Contains("Teraz w dół") || l.Contains("Teraz w górę") || l.Contains("Teraz nóż"))),
            "S3 PUZZLE-CUT: klawisz działania i End mówią bieżący kierunek");

        int ledSay = Index(l => IsSay(l) && l.Contains("strzałkę w górę albo W"));
        int ledSim = Index(l => l.Contains(" TEST-SIM ") && l.Contains("prowadzenie: start"));
        C(ledSay >= 0 && ledSim >= 0 && ledSay < ledSim, "S3 LED-WALK: zdanie o klawiszu przed trzymaniem");
        C(Said("Drzwi do sypialni otwierają się") > 0 && Said("Drzwi do łazienki otwierają się") > 0 && Said("Jesteś w łazience") > 0, "S3 LED-WALK: drzwi i koniec drogi");
#if FULL
        C(Said("Stoisz przed lustrem") > 0, "S3 MIRROR: zdanie przed lustrem");
#endif

#if FULL
        if (FullPlayAutopilot.Variant("zostan")) ModLog.Line("TEST-INFO", "S3 CARTRIDGES: wariant zostan, kratka zamknięta z założenia");
        else
#endif
        {
            C(lines.Any(l => IsSay(l) && l.Contains("naklej") && HasName(l)), "S3 CARTRIDGES: imię z naklejki w zdaniu");
            C(lines.Any(l => IsSay(l) && l.Contains("Na kasecie w dłoni") && HasName(l)), "S3 CARTRIDGES: imię na kartridżu w dłoni");
        }

#if FULL
        C(Said("Continue (dalej)") == 0 && Said("(kaseta)") == 0, "S3 UNTRANSLATED: pełna gra bez dopisków tłumaczenia moda");
#else
        C(Said("same znaki zapytania") >= 1, $"S3 UNTRANSLATED: „same znaki zapytania” ({Said("same znaki zapytania")})");
        C(Said("Continue (dalej)") > 0, "S3 UNTRANSLATED: „Continue (dalej)”");
        C(!lines.Any(l => IsSay(l) && l.Contains(": Cartridge, po polsku")), "S3 UNTRANSLATED: prośba gry bez dwóch dwukropków");
#endif

        int rawMarks = lines.Count(l => IsSay(l) && l.Contains("[dialogue]") && l.Contains("???"));
#if FULL
        C(rawMarks == 0, $"S3 NAME: surowe „???” w mowie {rawMarks}, kwestii ze znakami zapytania zamiast imienia {Said("znaki zapytania zamiast imienia")}");
#else
        if (fromPrevious)
            C(rawMarks == 0 && Said("znaki zapytania zamiast imienia") > 0, $"S3 NAME: bez imienia (jak po Kontynuuj): „znaki zapytania zamiast imienia” {Said("znaki zapytania zamiast imienia")}, surowe „???” w mowie {rawMarks}");
        else
            C(rawMarks == 0 && lines.Any(l => l.Contains(" DLG3D ") && l.Contains("Adam")) && !lines.Any(l => l.Contains(" DLG3D ") && l.Contains("???") && !l.TrimEnd().EndsWith(": Mita: ???")),
                $"S3 NAME: z imieniem z gry w telefonie: imię w kwestiach {lines.Count(l => l.Contains(" DLG3D ") && l.Contains("Adam"))}, surowe „???” w mowie {rawMarks}");
#endif

        C(lines.Any(l => IsSay(l) && l.Contains("Napis na ekranie telewizora:")), "S3 WORLD-TEXT: napis na ekranie telewizora przeczytany z treścią");

        string f1 = lines.FirstOrDefault(l => IsSay(l) && l.Contains("[f1]"));
        string f2 = lines.FirstOrDefault(l => IsSay(l) && l.Contains("[f2]"));
        C(f1 != null && f2 != null && !f1.Contains("Na wprost przeszkoda") && !f2.Contains("coś, czego"), $"S3 START-F1-F2: {(f1 == null ? "-" : Tail(f1, "[f1]"))} | {(f2 == null ? "-" : Tail(f2, "[f2]"))}");

        int afterChoice = 0, afterChoiceOk = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!(lines[i].Contains(" CHOICE ") && (lines[i].Contains("wybór Enterem") || lines[i].Contains("wybrano bez Entera") || lines[i].Contains("wybrano myszą")))) continue;
            for (int j = i + 1; j < lines.Length; j++)
            {
                if (lines[j].Contains(" CHOICE ") && (lines[j].Contains("wybór Enterem") || lines[j].Contains("wybrano"))) break;
                if (!lines[j].Contains(" DLG3D ") || !lines[j].Contains("motyw 0")) continue;
                afterChoice++;
                if (lines[j].Contains(": Mita: ")) afterChoiceOk++;
                break;
            }
        }
        C(afterChoice >= 5 && afterChoiceOk == afterChoice, $"S3 CHOICE: „Mita:” przed pierwszą kwestią postaci po wyborze: {afterChoiceOk} z {afterChoice}");

        string lastDialogue = null;
        int staleReturns = 0, returns = 0;
        foreach (var l in lines)
        {
            if (!IsSay(l) || !l.Contains("[dialogue]")) continue;
            int b = l.IndexOf("[dialogue]", StringComparison.Ordinal) + "[dialogue]".Length;
            string rest = l.Substring(b).Replace(" + ", " ").Trim();
            bool repeat = rest.StartsWith("(powtórka)", StringComparison.Ordinal);
            string body = repeat ? rest.Substring("(powtórka)".Length).Trim() : rest.TrimStart('+').Trim();
            if (repeat) { returns++; if (body != lastDialogue) staleReturns++; }
            else lastDialogue = body;
        }
        C(staleReturns == 0, $"S3 DIALOGUE: powrót kwestii po nowszej: {staleReturns} (powrotów kwestii {returns})");

        int faces = lines.Count(l => l.Contains(" FACE ") && l.Contains(": zdanie:"));
        C(faces >= 1 && lines.Count(l => IsSay(l) && l.Contains("[scene]") && (l.Contains("Mita się uśmiecha") || l.Contains("Mita smutnieje") || l.Contains("Mita patrzy pytająco"))) >= 1,
            $"S3 FACES: zdań o minie {faces} (zmian miny {lines.Count(l => l.Contains(" FACE ") && l.Contains("mina"))})");

        string after15 = lines.FirstOrDefault(l => l.Contains(" TEST-ZONE 3 s po pierścionku:"));
        string before = lines.FirstOrDefault(l => l.Contains(" TEST-ZONE po pierścionku:"));
        int lookboxOut = lines.Count(l => l.Contains(" LOOKBOX-OUT ") && l.Contains(" -> "));
        bool stillInside = after15 != null && after15.Contains("gracz w środku: True");
        C(after15 != null && !stillInside, $"S3 LOOKBOX: G bez zwrotu wzroku: po G w bryle: {(before != null && before.Contains("gracz w środku: True"))}, 3 s później w bryle: {stillInside}, LOOKBOX-OUT {lookboxOut}, LOOKBOX-STUCK {Count("LOOKBOX-STUCK")}");
        C(!lines.Any(l => IsSay(l) && (l.Contains("postawiła przeszkodę") || l.Contains("niewidzialn"))), "S3 LOOKBOX: zdanie o przesunięciu bez przyczyny i bez „przeszkody”");
        string dryBox = lines.FirstOrDefault(l => l.Contains(" LOOKBOX-DRY "));
        C(dryBox != null && dryBox.Contains(" -> "), $"S3 LOOKBOX-DRY: wyjście ze środka bryły na żywej geometrii: {(dryBox == null ? "brak" : Tail(dryBox, "LOOKBOX-DRY"))}");
        if (!fromPrevious)
        {
            string probe = lines.FirstOrDefault(l => l.Contains("LOOKBOX-TEST:") && !l.Contains("postawiony"));
            C(probe != null && !probe.Contains("TEST-STEP-FAIL"), $"S3 LOOKBOX-TEST: gracz postawiony w środku bryły: {(probe == null ? "brak wyniku" : Tail(probe, "LOOKBOX-TEST:"))}");
        }

        int sinkDry = lines.Count(l => l.Contains("SINK-DRY") && l.Contains("tam gdzie gra czeka: tak"));
        C(sinkDry == 3, $"S3 SINK: cel marszu do zlewu na sucho z trzech miejsc w miejscu, w którym gra czeka: {sinkDry} z 3");
        ModLog.Line("TEST-INFO", $"scena [5]: FACE-AROUND {Count("FACE-AROUND")}, FURN-SEEN {Count("FURN-SEEN")}, AHEAD-UNNAMED {Count("AHEAD-UNNAMED")}, F2-UNNAMED {Count("F2-UNNAMED")}, SIGHT bez zdania {lines.Count(l => l.Contains(" SIGHT ") && l.Contains("bez zdania"))}");

        C(Said("Wokół ciemność") > 0 && Said("Jesteś w ciemności") > 0, "S3 DARK: F1 i B");
        C(lines.Any(l => l.Contains(" TEST-STEP ") && l.Contains("DARK:") && l.Contains("celów na liście 0")), "S3 DARK: lista celów pusta");

        foreach (var (room, n, yielded) in new[] { ("łazienka", 11, 11), ("sypialnia", 17, 17), ("salon", 23, 21), ("kuchnia", 15, 14) })
        {
            int first = FurnFirst(lines, room);
            FurnBest(lines, room, out bool withMeters);
            C((first == n || first == yielded) && withMeters, $"S3 FURN: {room}: {first} mebli przy pierwszym wejściu (oczekiwane {n}, z rzeczami na meblach {yielded})");
        }
        C(Count("FURN-UNNAMED") == 0 && Count("FURN-MISSING") == 0, $"S3 FURN: nieznane {Count("FURN-UNNAMED")}, brakujące {Count("FURN-MISSING")} (zniknięte w grze {Count("FURN-GONE")})");
        int dry = lines.Count(l => l.Contains(" WALK-PATH-DRY mebel "));
        int dryOut = lines.Count(l => l.Contains(" WALK-PATH-DRY mebel ") && l.Contains("POZA ZASIĘGIEM"));
        C(dry > 0 && dryOut == 0, $"S3 FURN: trasy na sucho do mebli {dry}, poza zasięgiem {dryOut}");

        C(Count("TEST-STEP-FAIL") == 0, $"S3 kroki testu nieudane: {Count("TEST-STEP-FAIL")}");
        C(Count("TEST-FALLBACK") == 0, $"S3 drogi zapasowe testu: {Count("TEST-FALLBACK")}");
        C(Count(" WALK-NUDGE ") == 0, $"S3 przesunięcia przy utknięciu {Count(" WALK-NUDGE ")}");
        var ends = lines.Where(l => l.Contains(" WALK-END ") && (l.Contains(" go ") || l.Contains(" pass "))).ToList();
        int marches = ends.Count;
        int arrived = ends.Count(l => l.Contains(": arrived"));
        int zoneStops = ends.Count(l => l.Contains("stopped:tryb"));
        int refused = ends.Count(l => l.Contains("fail:zamek") || l.Contains("fail:blokada"));
        int other = marches - arrived - zoneStops - refused;
        C(marches > 0 && (arrived + zoneStops) * 10 >= (marches - refused) * 8,
            $"S3 MARCHES: marszów {marches}: dojścia {arrived}, zatrzymania, bo gra przejęła postać {zoneStops}, odmowy gry (zamek, blokada) {refused}, inne {other}");
        int redelivered = lines.Count(l => IsSay(l) && l.Contains("(powtórka)"));
        ModLog.Line("TEST-INFO", $"scena [5]: powtórki {redelivered}, SAY-CUT {Count("SAY-CUT")}, SAY-STALE {Count("SAY-STALE")}, SAY-LOST {Count("SAY-LOST")}, SIGHT {Count(" SIGHT ")}, WALK-CHAR {Count("WALK-CHAR")}, LOOKBOX-OUT {lines.Count(l => l.Contains(" LOOKBOX-OUT ") && l.Contains(" -> "))}, LOOKBOX-STUCK {Count("LOOKBOX-STUCK")}, G ze wzrokiem na cel {Count("wzrok na cel:")}");

        C(Count("JUICE") == 0 && !lines.Any(l => l.Contains("strażnik: odmowa")), "S3 SAFETY: prośba zaliczająca osiągnięcie nie naciśnięta");
    }

    private static bool Descending(string openLine)
    {
        var idx = Regex.Matches(openLine, @"\[(\d+)\]").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        for (int i = 1; i < idx.Count; i++) if (idx[i] >= idx[i - 1]) return false;
        return idx.Count > 0;
    }

    private static bool NaturalWithin(string line, double seconds)
    {
        if (line == null) return false;
        var m = Regex.Match(line, @"akcja: (.*?), ([\d\.,]+) s temu");
        if (!m.Success) return false;
        string action = m.Groups[1].Value;
        if (action.Contains("TEST-SIM") || action.Contains("TEST-FALLBACK")) return false;
        if (!double.TryParse(m.Groups[2].Value.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double dt)) return false;
        return dt <= seconds || line.Contains("marsz w toku");
    }

    private static string Tail(string line, string from)
    {
        int i = line.IndexOf(from, StringComparison.Ordinal);
        return i < 0 ? line.Trim() : line.Substring(i).Trim();
    }

    private static bool HasName(string line)
    {
        try
        {
            for (int i = 9; i < 47; i++)
            {
                string n = Il2Cpp.GlobalLanguage.GetString("Names", i);
                if (!string.IsNullOrWhiteSpace(n) && n != "???" && line.Contains(n.Trim())) return true;
            }
        }
        catch { }
        return false;
    }

    private static double Time0(string line)
    {
        var m = Regex.Match(line, @"(\d\d):(\d\d):(\d\d)[\.,](\d+)");
        if (!m.Success) return 0;
        return int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value)
               + double.Parse("0." + m.Groups[4].Value, System.Globalization.CultureInfo.InvariantCulture);
    }
}
