#if FULL
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Phone;
using MiSideAccess.Phone.Games;
using MiSideAccess.Scenes;
using MiSideAccess.Screens;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

public static class FullPlayAutopilot
{
    private static bool _init, _done, _seenGameplay;
    private static float _endingWaitAt = -1f;
    private static int _menuFrames;
    private static float _loadAt = -1f;
    private static float _beyondAt = -1f;
    private static float _covSeenAt = -1f;
    private static double _beyondClock;
    private static float _lastPhoneTick = -1f;
    private static bool _phoneStarted;
    private static float _startAt = -1f;
    private static bool _continueLogged;
    private static bool _f1Beyond;
    private static float _f1At;

    private static float Now => Time.realtimeSinceStartup;

    internal static int StartLocation
    {
        get
        {
            string v = (Settings.DevWalkScene?.Value ?? "1").Trim().ToLowerInvariant();
            if (Settings.DevPhoneRun.Value) return 1;
            if (v == "kontynuuj") return 0;
            if (StartChapter > 0) return _chapterLocation > 0 ? _chapterLocation : 0;
            return int.TryParse(v, out int n) && n >= 1 && n <= 18 ? n : 1;
        }
    }

    internal static int StartChapter
    {
        get
        {
            string v = (Settings.DevWalkScene?.Value ?? string.Empty).Trim().ToLowerInvariant();
            return v.Length > 1 && v[0] == 'r' && int.TryParse(v.Substring(1), out int n) && n >= 1 ? n : 0;
        }
    }

    private static int _chapterLocation;
    internal static int StartLevel { get; private set; }

    private static int BuildIndexOf(string sceneName)
    {
        try
        {
            int n = UnityEngine.SceneManagement.SceneManager.sceneCountInBuildSettings;
            for (int i = 0; i < n; i++)
            {
                string path = UnityEngine.SceneManagement.SceneUtility.GetScenePathByBuildIndex(i);
                if (!string.IsNullOrEmpty(path) && Path.GetFileNameWithoutExtension(path) == sceneName) return i;
            }
        }
        catch { }
        return -1;
    }

    private static int UntilIndex
    {
        get
        {
            if (Settings.DevPhoneRun.Value) return SceneKind.SecondLocationIndex;
            string v = (Settings.DevWalkUntil?.Value ?? string.Empty).Trim();
            return int.TryParse(v, out int n) && n >= 1 ? n + 2 : -1;
        }
    }

    internal static bool Variant(string word)
    {
        string v = (Settings.DevWalkVariant?.Value ?? string.Empty).ToLowerInvariant();
        return v.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Contains(word);
    }

    internal static bool WeightHeard(string[] seg, string[] all, IEnumerable<string> ids, out string report, params string[] optional)
    {
        var parts = new List<string>();
        bool ok = true;
        foreach (var id in ids)
        {
            string tag = " BEAT " + id + ":";
            int b = Array.FindIndex(seg, l => l.Contains(tag));
            if (b < 0)
            {
                if (Array.IndexOf(optional, id) < 0) ok = false;
                parts.Add($"{id} brak zdania{(Array.IndexOf(optional, id) >= 0 ? " (nieobowiązkowe)" : string.Empty)}");
                continue;
            }
            int beats = seg.Count(l => l.Contains(tag));
            string line = seg[b];
            int s = line.IndexOf(tag, StringComparison.Ordinal) + tag.Length;
            int e = line.LastIndexOf(" (lokacja", StringComparison.Ordinal);
            string text = (e > s ? line.Substring(s, e - s) : line.Substring(s)).Trim();
            string probe = text.Length > 40 ? text.Substring(0, 40) : text;
            int bAll = Array.IndexOf(all, line);
            var after = bAll >= 0 ? all.Skip(bAll) : seg.Skip(b);
            bool heard = after.Any(l => l.Contains(" WEIGHT-HEARD " + id + ":"));
            bool unheard = after.Any(l => l.Contains(" WEIGHT-UNHEARD " + id + ":"));
            int lost = (bAll >= 0 ? all.Skip(bAll) : seg.Skip(b)).Count(l => (l.Contains(" SAY-LOST ") || l.Contains(" SAY-STALE ")) && l.Contains(probe));
            bool one = beats == 1 && heard && !unheard && lost == 0;
            if (!one) ok = false;
            var hl = after.FirstOrDefault(l => l.Contains(" WEIGHT-HEARD " + id + ":"));
            string when = hl != null ? Regex.Match(hl, @"całości (\d+[.,]\d) s").Groups[1].Value : null;
            parts.Add($"{id} {beats}×, {(heard ? "wybrzmiało" + (string.IsNullOrEmpty(when) ? string.Empty : " po " + when + " s") : "NIE wybrzmiało")}{(lost > 0 ? $", zgubione {lost}" : string.Empty)}");
        }
        report = string.Join("; ", parts);
        return ok;
    }


    internal static bool WeightsAll(string[] seg, string[] all, double maxLatency, out string report, ISet<string> mustHear = null)
    {
        var parts = new List<string>();
        bool ok = true;
        int n = 0;
        var rx = new Regex(@" BEAT (\S+): (.*) \(lokacja \[\d+\], waga(, kluczowa chwila)?\)");
        foreach (var line in seg)
        {
            var m = rx.Match(line);
            if (!m.Success) continue;
            n++;
            string id = m.Groups[1].Value;
            string text = m.Groups[2].Value.Trim();
            string probe = text.Length > 40 ? text.Substring(0, 40) : text;
            int bAll = Array.IndexOf(all, line);
            var after = bAll >= 0 ? all.Skip(bAll).ToArray() : seg;
            string hl = after.FirstOrDefault(l => l.Contains(" WEIGHT-HEARD " + id + ":"));
            bool stale = after.Any(l => l.Contains(" WEIGHT-STALE " + id + ":"));
            bool unheard = after.Any(l => l.Contains(" WEIGHT-UNHEARD " + id + ":"));
            int reps = after.Count(l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && l.Contains("(powtórka)") && l.Contains(probe));
            double lat = -1;
            if (hl != null)
            {
                var mm = Regex.Match(hl, @"całości (\d+[.,]\d) s");
                if (mm.Success) lat = double.Parse(mm.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
            }
            bool good = !unheard && (hl != null ? lat >= 0 && lat <= maxLatency : stale && (mustHear == null || !mustHear.Contains(id))) && reps <= 1;
            if (!good) ok = false;
            parts.Add($"{id} {(hl != null ? $"wybrzmiało po {lat:F1} s" : stale ? "nieaktualne przed wybrzmieniem" : unheard ? "NIE wybrzmiało" : "BRAK wyniku")}{(reps > 0 ? $", powtórek {reps}" : string.Empty)}{(good ? string.Empty : " (ZŁE)")}");
        }
        report = n == 0 ? "brak zdań wagi" : $"zdań wagi {n}, granica {maxLatency:F0} s: " + string.Join("; ", parts);
        return ok;
    }

    internal static double WeightLatency(string[] seg, string id, bool start)
    {
        string tag = (start ? " WEIGHT-START " : " WEIGHT-HEARD ") + id + ":";
        var l = seg.FirstOrDefault(x => x.Contains(tag));
        if (l == null) return -1;
        var mm = Regex.Match(l, start ? @"brzmieć (-?\d+[.,]\d) s" : @"całości (\d+[.,]\d) s");
        return mm.Success ? double.Parse(mm.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) : -1;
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

    private const int MaxHardFails = 12;

    private const float MaxMinutes = 240f;

    public static void Tick()
    {
        if (_done) return;
        if (Settings.DevRunCount > 1) { _done = true; ModLog.Line("TEST-FAIL", "włączone naraz dwa tryby testowe"); return; }
        if (!_init)
        {
            _init = true;
            bool before = Application.runInBackground;
            Application.runInBackground = true;
            Speech.TestSink = true;
            TestInput.SelfCheck();
            Location4Solver.TvBothGames = StartLocation == 4;
            Location4Solver.TvFirstGame = 0;
            Location4Solver.TvFightStrategy = StartLocation == 4 ? "passive3" : "naive";
            ModLog.Line("TEST", $"pełna gra: test rozgrywki od {(StartChapter > 0 ? $"pozycji listy rozdziałów nr {StartChapter}" : StartLocation == 0 ? "lokacji kontynuuj" : "lokacji " + StartLocation)}, do {(UntilIndex < 0 ? "progu za zasięgiem" : "sceny [" + UntilIndex + "]")}; wariant „{Settings.DevWalkVariant?.Value}”; głos testu „{Settings.DevVoice?.Value}”; runInBackground było {before}; klawisze moda podawane sztucznie (KEY-TEST)");
        }

        if (_startAt < 0f) _startAt = Now;
        if (Now - _startAt > MaxMinutes * 60f) { Fail($"test trwa ponad {MaxMinutes:F0} minut"); return; }
        if (Variant("zostan")) { ZostanTest.Tick(); ZostanTest.Latch(); }

        if (SceneKind.IsMenu && (Screens.Full.EndingMenu.Active || (_seenGameplay && _loadAt > 0f && Now - _loadAt > 5f && SceneKind.PreviousIndex == SceneKind.TwentiethLocationIndex)))
        {
            if (Screens.Full.EndingMenu.Active) Location16Solver.MenuTick();
            else if (_endingWaitAt < 0f) _endingWaitAt = Now;
            else if (Now - _endingWaitAt > 30f) Fail("po ostatniej scenie menu po zakończeniu nie rozpoznane w 30 s");
            return;
        }
        if (SceneKind.IsMenu && Variant("zostan") && ZostanTest.Latched) { ZostanTest.MenuTick(); return; }
        if (SceneKind.IsMenu && Variant("sejf") && _seenGameplay) { KeypadTest.MenuTick(); return; }
        if (SceneKind.IsMenu) { MenuPhase(); return; }
        if (SceneKind.IsGameplay) _seenGameplay = true;
        if (SceneKind.IsLoading || SceneKind.IsLogo) return;
        if (Variant("zostan") && UntilIndex > 0 && SceneKind.BuildIndex == UntilIndex && SceneKind.IsGameplay && !ZostanTest.PauseDone) { ZostanTest.PauseTick(); return; }
        if (SceneKind.BeyondCoverage || SceneKind.LocationBeyond || (UntilIndex > 0 && SceneKind.BuildIndex == UntilIndex)) { Beyond(); return; }
        if (StartLocation == 0 && !_continueLogged && SceneKind.IsGameplay)
        {
            _continueLogged = true;
            ModLog.Line("TEST-MENU", $"Kontynuuj wczytało lokację o numerze {SceneKind.BuildIndex}");
        }

        if (SceneKind.IsFourthLocation)
        {
            Location4Solver.Tick();
            if (Location4Solver.Aborted) Fail("przebieg czwartej lokacji przerwany: " + Location4Solver.AbortReason);
            else if (Location4Solver.HardFails >= MaxHardFails) Fail($"czwarta lokacja: {Location4Solver.HardFails} nieudanych kroków");
            else if (Location4Solver.PlanEndedFor > 60f) Fail("60 s po końcu planu czwartej lokacji bez następnej sceny");
            return;
        }
        if (SceneKind.IsTwelfthLocation)
        {
            Location17Solver.Tick();
            if (Location17Solver.Aborted) Fail("przebieg sceny 19 przerwany: " + Location17Solver.AbortReason);
            else if (Location17Solver.HardFails >= MaxHardFails) Fail($"scena 19: {Location17Solver.HardFails} nieudanych kroków");
            else if (Location17Solver.PlanEndedFor > 90f) Fail("90 s po końcu planu sceny 19 bez następnej sceny");
            return;
        }
        if (SceneKind.IsThirteenthLocation)
        {
            Location18Solver.Tick();
            if (Location18Solver.Aborted) Fail("przebieg sceny 20 przerwany: " + Location18Solver.AbortReason);
            else if (Location18Solver.HardFails >= MaxHardFails) Fail($"scena 20: {Location18Solver.HardFails} nieudanych kroków");
            else if (Location18Solver.PlanEndedFor > 90f) Fail("90 s po końcu planu sceny 20 bez następnej sceny");
            return;
        }
        if (SceneKind.IsFifteenthLocation)
        {
            Location20Solver.Tick();
            if (Location20Solver.Aborted) Fail("przebieg sceny 22 przerwany: " + Location20Solver.AbortReason);
            else if (Location20Solver.HardFails >= MaxHardFails) Fail($"scena 22: {Location20Solver.HardFails} nieudanych kroków");
            return;
        }
        if (SceneKind.IsSixteenthLocation)
        {
            Location12Solver.Tick();
            if (Location12Solver.Aborted) Fail("przebieg sceny 14 przerwany: " + Location12Solver.AbortReason);
            else if (Location12Solver.HardFails >= MaxHardFails) Fail($"scena 14: {Location12Solver.HardFails} nieudanych kroków");
            return;
        }
        if (SceneKind.IsSeventeenthLocation)
        {
            Location13Solver.Tick();
            if (Location13Solver.Aborted) Fail("przebieg sceny 15 przerwany: " + Location13Solver.AbortReason);
            else if (Location13Solver.HardFails >= MaxHardFails) Fail($"scena 15: {Location13Solver.HardFails} nieudanych kroków");
            return;
        }
        if (SceneKind.IsEighteenthLocation)
        {
            Location14Solver.Tick();
            if (Location14Solver.Aborted) Fail("przebieg sceny 16 przerwany: " + Location14Solver.AbortReason);
            else if (Location14Solver.HardFails >= MaxHardFails) Fail($"scena 16: {Location14Solver.HardFails} nieudanych kroków");
            return;
        }
        if (SceneKind.IsNineteenthLocation)
        {
            Location15Solver.Tick();
            if (Location15Solver.Aborted) Fail("przebieg sceny 17 przerwany: " + Location15Solver.AbortReason);
            else if (Location15Solver.HardFails >= MaxHardFails) Fail($"scena 17: {Location15Solver.HardFails} nieudanych kroków");
            return;
        }
        if (SceneKind.IsTwentiethLocation)
        {
            Location16Solver.Tick();
            if (Location16Solver.Aborted) Fail("przebieg sceny 18 przerwany: " + Location16Solver.AbortReason);
            return;
        }
        if (SceneKind.IsFourteenthLocation)
        {
            Location19Solver.Tick();
            if (Location19Solver.Aborted) Fail("przebieg sceny 21 przerwany: " + Location19Solver.AbortReason);
            else if (Location19Solver.HardFails >= MaxHardFails) Fail($"scena 21: {Location19Solver.HardFails} nieudanych kroków");
            else if (Location19Solver.PlanEndedFor > 120f) Fail("120 s po końcu planu sceny 21 bez końca zasięgu");
            return;
        }
        if (SceneKind.IsEleventhLocation)
        {
            Location11Solver.Tick();
            if (Location11Solver.Aborted) Fail("przebieg sceny 13 przerwany: " + Location11Solver.AbortReason);
            else if (Location11Solver.HardFails >= MaxHardFails) Fail($"scena 13: {Location11Solver.HardFails} nieudanych kroków");
            else if (Location11Solver.PlanEndedFor > 90f) Fail("90 s po końcu planu sceny 13 bez końca zasięgu");
            return;
        }
        if (SceneKind.IsTenthLocation)
        {
            Location10Solver.Tick();
            if (Location10Solver.Aborted) Fail("przebieg sceny 12 przerwany: " + Location10Solver.AbortReason);
            else if (Location10Solver.HardFails >= MaxHardFails) Fail($"scena 12: {Location10Solver.HardFails} nieudanych kroków");
            else if (Location10Solver.PlanEndedFor > 90f) Fail("90 s po końcu planu sceny 12 bez następnej sceny");
            return;
        }
        if (SceneKind.IsNinthLocation)
        {
            Location9Solver.Tick();
            if (Location9Solver.Aborted) Fail("przebieg sceny 11 przerwany: " + Location9Solver.AbortReason);
            else if (Location9Solver.HardFails >= MaxHardFails) Fail($"scena 11: {Location9Solver.HardFails} nieudanych kroków");
            else if (Location9Solver.PlanEndedFor > 90f) Fail("90 s po końcu planu sceny 11 bez następnej sceny");
            return;
        }
        if (SceneKind.IsEighthLocation)
        {
            Location8Solver.Tick();
            if (Location8Solver.Aborted) Fail("przebieg sceny 10 przerwany: " + Location8Solver.AbortReason);
            else if (Location8Solver.HardFails >= MaxHardFails * 3) Fail($"scena 10: {Location8Solver.HardFails} nieudanych kroków");
            else if (Location8Solver.PlanEndedFor > 150f) Fail("150 s po końcu planu sceny 10 bez następnej sceny");
            return;
        }
        if (SceneKind.IsSeventhLocation)
        {
            Location7Solver.Tick();
            if (Location7Solver.Aborted) Fail("przebieg sceny 9 przerwany: " + Location7Solver.AbortReason);
            else if (Location7Solver.HardFails >= MaxHardFails) Fail($"scena 9: {Location7Solver.HardFails} nieudanych kroków");
            else if (Location7Solver.PlanEndedFor > 60f) Fail("60 s po końcu planu sceny 9 bez końca testu");
            return;
        }
        if (SceneKind.IsSixthLocation)
        {
            Location6Solver.Tick();
            if (Location6Solver.Aborted) Fail("przebieg sceny 8 przerwany: " + Location6Solver.AbortReason);
            else if (Location6Solver.HardFails >= MaxHardFails) Fail($"scena 8: {Location6Solver.HardFails} nieudanych kroków");
            else if (Location6Solver.PlanEndedFor > 60f) Fail("60 s po końcu planu sceny 8 bez progu następnej sceny");
            return;
        }
        if (SceneKind.IsFifthLocation)
        {
            Location5Solver.Tick();
            if (Location5Solver.Aborted) Fail("przebieg piątej sceny przerwany: " + Location5Solver.AbortReason);
            else if (Location5Solver.HardFails >= MaxHardFails) Fail($"scena 7: {Location5Solver.HardFails} nieudanych kroków");
            else if (Location5Solver.PlanEndedFor > 45f) Fail("45 s po końcu planu sceny 7 bez progu następnej sceny");
            return;
        }

        if (SceneKind.IsSecondLocation && Variant("o20a")) { TetrisAutoTest.Tick(); return; }
        if (SceneKind.IsSecondLocation)
        {
            Location2Solver.Tick();
            if (Location2Solver.Aborted) Fail("przebieg drugiej lokacji przerwany: " + Location2Solver.AbortReason);
            return;
        }
        if (SceneKind.IsThirdLocation)
        {
            Location3Solver.Tick();
            if (Location3Solver.Aborted) Fail("przebieg trzeciej lokacji przerwany: " + Location3Solver.AbortReason);
            return;
        }

        if (SceneKind.IsFirstLocation)
        {
            var mode = GameplayGate.Mode;
            if (mode == GameplayMode.Phone || mode == GameplayMode.Name)
            {
                if (!_phoneStarted) { _phoneStarted = true; ModLog.Line("TEST-STEP", "gra w telefonie: przebieg łańcucha"); }
                if (Now - _lastPhoneTick > 1f) PhoneAutopilot.ChainResume();
                _lastPhoneTick = Now;
                PhoneAutopilot.ChainTick();
                return;
            }
            if (!_phoneStarted)
            {
                RoomSolver.Tick();
                if (RoomSolver.Aborted) Fail("przebieg pokoju przerwany: " + RoomSolver.AbortReason);
                else if (RoomSolver.PlanEndedFor > 45f) Fail("45 s po końcu planu pokoju gra w telefonie nie ruszyła");
                return;
            }
            RoomSolver.MidPhoneTick();
        }
    }

    private static void MenuPhase()
    {
        if (_loadAt > 0f)
        {
            if (!_seenGameplay && Now - _loadAt > 90f) Fail("po 90 s nie wczytała się scena rozgrywki");
            return;
        }
        if (ScreenTracker.CurrentId == "language") { Fail("ekran wyboru języka; test zakłada zapisany wybór"); return; }
        if (ScreenTracker.CurrentId != "loc:Location Menu") { _menuFrames = 0; return; }
        if (++_menuFrames < 90) return;
        var menu = GameRefs.Menu;
        if (menu == null) return;
        TestGuards.FullFunctionalCheck();
        _loadAt = Now;
        int start = StartLocation;
        try
        {
            int chapter = StartChapter;
            if (chapter > 0)
            {
                var cases = menu.casesLoad;
                if (chapter == 98 && cases != null)
                {
                    for (int i = 0; i < cases.Length; i++)
                    {
                        var ci = cases[i];
                        if (ci == null || BuildIndexOf(ci.nameScene) != SceneKind.FifteenthLocationIndex || ci.level != 0) continue;
                        chapter = i + 1;
                        ModLog.Line("TEST-MENU", $"pozycja 98: początek sceny [{SceneKind.FifteenthLocationIndex}] to pozycja listy rozdziałów nr {chapter}");
                        break;
                    }
                }
                if (chapter == 99 && cases != null)
                {
                    for (int i = 0; i < cases.Length; i++)
                    {
                        var ci = cases[i];
                        if (ci == null || BuildIndexOf(ci.nameScene) != SceneKind.EleventhLocationIndex || ci.level < 1) continue;
                        chapter = i + 1;
                        ModLog.Line("TEST-MENU", $"pozycja 99: cichy zapis w środku sceny [{SceneKind.EleventhLocationIndex}] to pozycja listy rozdziałów nr {chapter}");
                        break;
                    }
                }
                if (cases == null || chapter > cases.Length || cases[chapter - 1] == null) { Fail($"lista rozdziałów nie ma pozycji {chapter}"); return; }
                var c = cases[chapter - 1];
                int idx = BuildIndexOf(c.nameScene);
                _chapterLocation = idx >= SceneKind.FirstGameplayIndex ? idx - 2 : 0;
                StartLevel = c.level;
                if (Variant("zegary") && (idx != SceneKind.EighthLocationIndex || c.level != 0)) { Fail($"wariant zegary: pozycja {chapter} listy rozdziałów to scena [{idx}], etap {c.level}, a nie początek sceny [{SceneKind.EighthLocationIndex}]"); return; }
                menu.ButtonLoadScene(c.nameSave);
                ModLog.Line("TEST-MENU", $"Menu.ButtonLoadScene: pozycja listy rozdziałów nr {chapter} (scena [{idx}], etap {c.level})");
                return;
            }
            if (start == 0)
            {
                if (!GameRefs.SaveExists) { Fail("brak zapisu do kontynuacji"); return; }
                if (Variant("cenzura"))
                {
                    try { Il2Cpp.GlobalGame.censor = true; ModLog.Line("TEST-CENZURA", "flaga zasłony pikselowej nadpisana w pamięci procesu na czas testu (bez zapisu ustawień)"); }
                    catch (Exception ex) { ModLog.Line("TEST-CENZURA", "nadpisanie nie wyszło: " + ex.GetType().Name); }
                }
                menu.ButtonContinue();
                ModLog.Line("TEST-MENU", "Menu.ButtonContinue (przycisk Kontynuuj)");
            }
            else if (start == 1)
            {
                menu.ButtonNewGame();
                ModLog.Line("TEST-MENU", "Menu.ButtonNewGame (Nowa gra, droga gracza)");
            }
            else if (start == 5 || start == 10 || start == 15 || start == 16 || start == 17 || start == 18)
            {
                string scene = SceneNameOf(start);
                if (scene == null) { Fail($"brak sceny lokacji {start} w ustawieniach buildu"); return; }
                Il2Cpp.GlobalGame.nameLoadedScene = scene;
                menu.ButtonLoadScene("-");
                ModLog.Line("TEST-MENU", $"Menu.ButtonLoadScene z nazwą sceny w polu gry (scena bez pozycji na liście rozdziałów), lokacja {start}");
            }
            else
            {
                string scene = SceneNameOf(start);
                if (scene == null) { Fail($"brak sceny lokacji {start} w ustawieniach buildu"); return; }
                string save = null;
                try
                {
                    var cases = menu.casesLoad;
                    for (int i = 0; cases != null && i < cases.Length && save == null; i++)
                        if (cases[i] != null && cases[i].nameScene == scene) save = cases[i].nameSave;
                }
                catch (Exception ex) { ModLog.Call("Menu.casesLoad", ex); }
                if (save == null) { Fail($"lokacja {start} nie ma pozycji na liście wczytywania rozdziałów"); return; }
                menu.ButtonLoadScene(save);
                ModLog.Line("TEST-MENU", $"Menu.ButtonLoadScene (pozycja listy rozdziałów), lokacja {start}");
            }
        }
        catch (Exception ex) { ModLog.Call("Menu (start testu)", ex); }
    }

    private static int _beyondFrom = -1;

    private static void Beyond()
    {
        if (_beyondAt < 0f) { _beyondAt = Now; _beyondClock = Speech.Clock; _covSeenAt = -1f; _beyondFrom = SceneKind.PreviousIndex; ModLog.Line("TEST-STEP", $"scena [{(SceneKind.BeyondCoverage ? SceneKind.BeyondIndex : SceneKind.BuildIndex)}]: próg testu albo za zasięgiem; czekam na zdanie o końcu zasięgu"); }
        if (Now - _beyondAt < 3f && (SceneKind.BuildIndex == SceneKind.EleventhLocationIndex || _beyondFrom == SceneKind.EleventhLocationIndex) && !Location11Solver.Aborted)
        {
            try { Location11Solver.TailTick(); } catch { }
        }
        bool expectCoverage = SceneKind.BeyondCoverage || SceneKind.LocationBeyond;
        if (expectCoverage)
        {
            var cov = Speech.LastEmitted("coverage");
            bool emitted = cov.HasValue && cov.Value.End > _beyondClock;
            if (emitted && _covSeenAt < 0f) _covSeenAt = Now;
            if (!emitted && Now - _beyondAt < 15f) return;
            if (emitted && (Now - _covSeenAt < 1f || Now - _beyondAt < 4f)) return;
            if (emitted && !_f1Beyond) { _f1Beyond = true; _f1At = Now; Keys.Inject(Keys.Info1); ModLog.Line("TEST-STEP", "F1 za progiem zasięgu"); return; }
            if (_f1Beyond && Now - _f1At < 2.5f) return;

        }
        else if (Now - _beyondAt < 4f) return;
        bool last = Settings.DevMenuRunLast?.Value ?? true;
        if (!last && !SceneKind.BeyondCoverage && SaveNotice.SavedAt < _beyondAt && Now - _beyondAt < 60f) return;
        Done("scena za progiem testu wczytana");
    }

    public static void Fail(string why)
    {
        if (_done) return;
        _done = true;
        ModLog.Line("TEST-FAIL", why);
        try
        {
            if (SceneKind.IsFifteenthLocation) Location20Solver.DumpState();
            else if (SceneKind.IsNineteenthLocation) Location15Solver.DumpState();
            else if (SceneKind.IsTwentiethLocation || SceneKind.IsMenu) Location16Solver.DumpState();
            else if (SceneKind.IsSixteenthLocation) Location12Solver.DumpState();
            else if (SceneKind.IsSeventeenthLocation) Location13Solver.DumpState();
            else if (SceneKind.IsEighteenthLocation) Location14Solver.DumpState();
            else if (SceneKind.IsTwelfthLocation) Location17Solver.DumpState();
            else if (SceneKind.IsThirteenthLocation) Location18Solver.DumpState();
            else if (SceneKind.IsFourteenthLocation) Location19Solver.DumpState();
            else if (SceneKind.IsEleventhLocation) Location11Solver.DumpState();
            else if (SceneKind.IsTenthLocation) Location10Solver.DumpState();
            else if (SceneKind.IsNinthLocation) Location9Solver.DumpState();
            else if (SceneKind.IsEighthLocation) Location8Solver.DumpState();
            else if (SceneKind.IsSeventhLocation) Location7Solver.DumpState();
            else if (SceneKind.IsSixthLocation) Location6Solver.DumpState();
            else if (SceneKind.IsFifthLocation) Location5Solver.DumpState();
            else if (SceneKind.IsFourthLocation) Location4Solver.DumpState();
            else if (SceneKind.IsThirdLocation) Location3Solver.DumpState();
            else if (SceneKind.IsSecondLocation) Location2Solver.DumpState();
            else RoomSolver.DumpState();
        }
        catch { }
        try { Probe.DumpCurrentScreen("TEST-FAIL"); } catch { }
        Finish("niepowodzenie testu rozgrywki pełnej gry");
    }

    public static void Done(string why)
    {
        if (_done) return;
        _done = true;
        ModLog.Line("TEST-DONE", why);
        Finish("koniec testu rozgrywki pełnej gry");
    }

    private static void Finish(string why)
    {
        try { TestInput.Active = false; } catch { }
        try { Check(); } catch (Exception ex) { ModLog.Line("TEST-CHECK", "FAIL sprawdzenie zawiodło: " + ex.GetType().Name + " " + ModLog.FirstLine(ex.Message)); }
        TestVoice.Restore();
        bool last = Settings.DevMenuRunLast?.Value ?? true;
        if (!last)
        {
            PrefsGuard.End(final: false, why: why);
            ModLog.Line("TEST", "to nie ostatnie uruchomienie: gra zamknie się sama za 3 s");
            MelonLoader.MelonCoroutines.Start(QuitLater());
            return;
        }
        PrefsGuard.End(final: true, why: why);
    }

    private static System.Collections.IEnumerator QuitLater()
    {
        float until = Time.realtimeSinceStartup + 3f;
        while (Time.realtimeSinceStartup < until) yield return null;
        Application.Quit();
    }

    private static void C(bool ok, string what) => ModLog.Line("TEST-CHECK", (ok ? "ok   " : "FAIL ") + what);

    private static bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

    private static readonly Regex TimeRx = new(@"^(\d\d):(\d\d):(\d\d)\.(\d\d\d) ", RegexOptions.Compiled);

    private static double T0(string l)
    {
        var m = TimeRx.Match(l);
        if (!m.Success) return -1;
        return int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value) + int.Parse(m.Groups[4].Value) / 1000.0;
    }

    private static string Tail(string l, string after)
    {
        int i = l.IndexOf(after, StringComparison.Ordinal);
        return i < 0 ? l : l.Substring(i);
    }

    private static void Check()
    {
        string text;
        using (var fs = new FileStream(ModLog.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var sr = new StreamReader(fs, Encoding.UTF8)) text = sr.ReadToEnd();
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        int Count(string needle) => lines.Count(l => l.Contains(needle));
        int start = StartLocation;
        bool voice = TestVoice.Wanted != null && TestVoice.Wanted.Length > 0;

        if (start == 1)
        {
            RoomSolver.Check(lines, C);
            PhoneAutopilot.ChainCheck(lines, C);
        }

        bool reached4 = lines.Any(l => l.Contains($" SCENE [{SceneKind.SecondLocationIndex}]"));
        bool reached5 = lines.Any(l => l.Contains($" SCENE [{SceneKind.ThirdLocationIndex}]"));
        if (reached4 && Variant("o20a"))
            TetrisAutoTest.Check(WalkAutopilot.Segment(lines, SceneKind.SecondLocationIndex), C);
        else if (reached4 && (UntilIndex < 0 || UntilIndex > SceneKind.SecondLocationIndex))
            WalkAutopilot.CheckScene2(WalkAutopilot.Segment(lines, SceneKind.SecondLocationIndex));
        if (reached5 && (UntilIndex < 0 || UntilIndex > SceneKind.ThirdLocationIndex))
            WalkAutopilot.CheckScene3(WalkAutopilot.Segment(lines, SceneKind.ThirdLocationIndex), fromPrevious: reached4);
        bool reached6 = lines.Any(l => l.Contains($" SCENE [{SceneKind.FourthLocationIndex}]"));
        bool reached7 = lines.Any(l => l.Contains($" SCENE [{SceneKind.FifthLocationIndex}]"));
        if (reached6 && Variant("pingwiny18"))
            Location4Solver.CheckPenguins18(WalkAutopilot.Segment(lines, SceneKind.FourthLocationIndex), C);
        else if (reached6 && (Variant("walka22") || Variant("walka22p3")))
            Location4Solver.CheckFight22(WalkAutopilot.Segment(lines, SceneKind.FourthLocationIndex), C);
        else if (reached6 && (UntilIndex < 0 || UntilIndex > SceneKind.FourthLocationIndex))
            WalkAutopilot.CheckScene4(lines, WalkAutopilot.Segment(lines, SceneKind.FourthLocationIndex), start, both: start == 4, fromPrevious: reached5);
        if (reached7 && (UntilIndex < 0 || UntilIndex > SceneKind.FifthLocationIndex))
            Location5Solver.Check(lines, WalkAutopilot.Segment(lines, SceneKind.FifthLocationIndex), C, fromPrevious: reached6);
        bool reached8 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.SixthLocationIndex}]"));
        if (reached8 && (UntilIndex < 0 || UntilIndex > SceneKind.SixthLocationIndex))
            Location6Solver.Check(lines, WalkAutopilot.Segment(lines, SceneKind.SixthLocationIndex), C, fromPrevious: reached7);
        if (reached7 && reached8) ChainCheck(lines, SceneKind.FifthLocationIndex, SceneKind.SixthLocationIndex);
        bool reached9 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.SeventhLocationIndex}]"));
        if (reached9 && (UntilIndex < 0 || UntilIndex > SceneKind.SeventhLocationIndex))
            Location7Solver.Check(lines, WalkAutopilot.Segment(lines, SceneKind.SeventhLocationIndex), C, fromPrevious: reached8);
        if (reached8 && reached9) ChainCheck(lines, SceneKind.SixthLocationIndex, SceneKind.SeventhLocationIndex);
        bool reached10 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.EighthLocationIndex}]"));
        if (reached10 && (UntilIndex < 0 || UntilIndex > SceneKind.EighthLocationIndex)) Location8Solver.Check(lines, C, fromPrevious: reached9);
        if (reached9 && reached10) ChainCheck(lines, SceneKind.SeventhLocationIndex, SceneKind.EighthLocationIndex);
        bool reached11 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.NinthLocationIndex}]"));
        if (reached11 && (UntilIndex < 0 || UntilIndex > SceneKind.NinthLocationIndex)) Location9Solver.Check(lines, C, fromPrevious: reached10);
        if (reached10 && reached11) ChainCheck(lines, SceneKind.EighthLocationIndex, SceneKind.NinthLocationIndex);
        bool reached12 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.TenthLocationIndex}]"));
        if (reached12 && (UntilIndex < 0 || UntilIndex > SceneKind.TenthLocationIndex)) Location10Solver.Check(lines, C, fromPrevious: reached11);
        if (reached11 && reached12) ChainCheck(lines, SceneKind.NinthLocationIndex, SceneKind.TenthLocationIndex);
        bool reached13 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.EleventhLocationIndex}]"));
        if (reached13) Location11Solver.Check(lines, C, fromPrevious: reached12);
        if (reached12 && reached13) ChainCheck(lines, SceneKind.TenthLocationIndex, SceneKind.EleventhLocationIndex);
        bool reached19 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.TwelfthLocationIndex}]"));
        bool reached20 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.ThirteenthLocationIndex}]"));
        bool reached21 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.FourteenthLocationIndex}]"));
        if (reached19 && UntilIndex != SceneKind.TwelfthLocationIndex) Location17Solver.Check(lines, C, fromPrevious: reached13);
        if (reached13 && reached19)
        {
            int loc19 = Array.FindIndex(lines, l => l.Contains($" LOCATION [{SceneKind.TwelfthLocationIndex}] z [{SceneKind.EleventhLocationIndex}]"));
            int un13 = loc19 < 0 ? -1 : Array.FindIndex(lines, loc19, l => l.Contains($" SCENE-UNLOAD [{SceneKind.EleventhLocationIndex}]"));
            ModLog.Line("TEST-INFO", $"CHAIN 13->19: zmiana lokacji {(loc19 >= 0 ? Tail(lines[loc19], "LOCATION") : "brak")}; rozładowanie sceny 13 {(un13 >= 0 ? Tail(lines[un13], "SCENE-UNLOAD") : "BRAK wiersza (warunek S19 SCENES sprawdza obronę)")}");
        }

        if (reached20 && UntilIndex != SceneKind.ThirteenthLocationIndex) Location18Solver.Check(lines, C, fromPrevious: reached19);
        if (reached21 && UntilIndex != SceneKind.FourteenthLocationIndex) Location19Solver.Check(lines, C, fromPrevious: reached20);
        bool reached22 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.FifteenthLocationIndex}]"));
        if (reached22) Location20Solver.Check(lines, C, fromPrevious: reached21);
        if (reached21 && reached22) ChainCheck(lines, SceneKind.FourteenthLocationIndex, SceneKind.FifteenthLocationIndex);
        bool reached14 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.SixteenthLocationIndex}]"));
        if (reached14) Location12Solver.Check(lines, C, fromPrevious: reached22);
        if (reached22 && reached14) ChainCheck(lines, SceneKind.FifteenthLocationIndex, SceneKind.SixteenthLocationIndex);
        bool reached15 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.SeventeenthLocationIndex}]"));
        if (reached15) Location13Solver.Check(lines, C, fromPrevious: reached14);
        if (reached14 && reached15) ChainCheck(lines, SceneKind.SixteenthLocationIndex, SceneKind.SeventeenthLocationIndex);
        bool reached16 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.EighteenthLocationIndex}]"));
        if (reached16) Location14Solver.Check(lines, C, fromPrevious: reached15);
        if (reached15 && reached16) ChainCheck(lines, SceneKind.SeventeenthLocationIndex, SceneKind.EighteenthLocationIndex);
        bool reached17 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.NineteenthLocationIndex}]"));
        if (reached17) Location15Solver.Check(lines, C, fromPrevious: reached16);
        bool reached18 = lines.Any(l => l.Contains($" LOCATION [{SceneKind.TwentiethLocationIndex}]"));
        if (reached18) Location16Solver.Check(lines, C, fromPrevious: reached17);
        var gfx = lines.Where(l => l.Contains(" GFX-TEST ")).ToList();
        if (gfx.Count > 0) C(gfx.Any(l => l.Contains("zgodne z ustawieniami testu") || l.Contains("bez innej gry: grafika gry bez zmian")), $"GFX-TEST: wierszy {gfx.Count}; {Tail(gfx.Last(), "GFX-TEST")}");
        var focus = lines.Where(l => l.Contains(" FOCUS-RETURN ")).ToList();
        ModLog.Line("TEST-INFO", $"FOCUS-RETURN: {(focus.Count == 0 ? "brak wierszy (skrypt nie podał okna)" : string.Join(" | ", focus.Take(4).Select(l => Tail(l, "FOCUS-RETURN"))))}");
        if (reached4 || reached5 || reached6 || reached7 || reached8 || reached9 || reached10 || reached11 || reached12 || reached19 || reached20 || reached22)
        {
            var shifts = lines.Where(l => l.Contains(" TEST-SHIFT ")).ToList();
            bool still = shifts.Count > 0 && shifts.All(l =>
            {
                var m = Regex.Match(l, @"przesunięcie (\d+\.\d+) m");
                return m.Success && double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) < 0.05;
            });
            if (shifts.Count == 0) ModLog.Line("TEST-INFO", "sam Shift: w tym przebiegu bez próby (TEST-SHIFT)");
            else C(still, $"sam Shift nic nie robi w żadnej scenie: {string.Join("; ", shifts.Select(l => Tail(l, "TEST-SHIFT")))}");
            double perf = Core.PerfTotalMs();
            ModLog.Line("PERF", Core.PerfReport());
            TestPerf.Check(C, perf < 1.0, $"PERF: kroki moda średnio {perf:F2} ms na klatkę");
            var seqMax = Core.PerfMaxInSequence();
            if (seqMax.Ms > 0) TestPerf.Check(C, seqMax.Ms < 60.0, $"PERF SEQ: najdłuższa klatka kroków moda w sekwencji {seqMax.Ms:F1} ms ({seqMax.Step})");
        }

        var cov = lines.Where(l => l.Contains(" COVERAGE ")).ToList();
        int expectAt = UntilIndex > 0 ? UntilIndex : SceneKind.ThresholdIndex > 0 ? SceneKind.ThresholdIndex : SceneKind.NextBeyondIndex;
        bool beyondReached = lines.Any(l => l.Contains($" SCENE [{expectAt}]"));
        if (beyondReached && (SceneKind.IsBeyondIndex(expectAt) || expectAt == SceneKind.ThresholdIndex))
        {
            int covSaid = lines.Count(l => IsSay(l) && l.Contains("[coverage]"));
            C(cov.Count == 1 && cov[0].Contains($"scena [{expectAt}]") && covSaid >= 1, $"COVERAGE: zdań o końcu zasięgu {cov.Count}, wysłanych do czytnika {covSaid}{(cov.Count > 0 ? ": " + Tail(cov[0], "COVERAGE") : string.Empty)}");
        }
        else ModLog.Line("TEST-INFO", $"COVERAGE: {cov.Count} (próg testu przed końcem zasięgu)");

        int ach = Count(" ACH-EVENT ");
        C(TestGuards.SteamBlockedFromGame == 0, $"osiągnięcia: zdarzeń {ach}, wywołań Steam z gry {TestGuards.SteamBlockedFromGame} (blokada)");
        C(TestGuards.FunctionalCheckOk == true, $"blokada osiągnięć: samosprawdzenie funkcjonalne {TestGuards.FunctionalCheckOk}");

        C(Count(" TEST-MUTE ") >= 1, "dźwięk gry wyciszony w teście");

        int stepFail = lines.Count(l => Regex.IsMatch(l, @"^\S+ f\d+ STEP-FAIL "));
        C(stepFail == 0, $"błędy kroków klatki {stepFail}");
        C(Count("SILENT-KEY") == 0, $"klawisze bez odpowiedzi {Count("SILENT-KEY")}");

        int stopAt = Array.FindIndex(lines, l => l.Contains(" SAY-STOP "));
        var kmProbes = lines.Where(l => l.Contains(" BEAT ") && l.Contains("kluczowa chwila")).Select(l =>
        {
            int s0 = l.IndexOf(": ", l.IndexOf(" BEAT ", StringComparison.Ordinal), StringComparison.Ordinal) + 2;
            string tx = s0 >= 2 && s0 < l.Length ? l.Substring(s0) : string.Empty;
            return tx.Length > 40 ? tx.Substring(0, 40) : tx;
        }).Where(x => x.Length > 0).ToList();
        int again = stopAt < 0 ? 0 : lines.Skip(stopAt).Take(40).Count(l => IsSay(l) && l.Contains("(powtórka)") && !kmProbes.Any(k => l.Contains(k)));
        bool ctrlPressed = lines.Any(l => l.Contains("lewy Ctrl w trakcie zdania moda") || l.Contains("KEY-TEST LeftControl") || l.Contains("KEY-TEST CapsLock") || l.Contains("Caps Lock w czasie"));
        if (stopAt < 0 && !ctrlPressed) ModLog.Line("TEST-INFO", "Ctrl: ten przebieg nie naciskał lewego Ctrl ani Caps Lock w trakcie zdania; warunek pominięty");
        else C(stopAt >= 0 && again == 0, $"Ctrl: {(stopAt < 0 ? "brak SAY-STOP" : Tail(lines[stopAt], "SAY-STOP"))}; powtórek zaraz po nim {again}");

        int dupHints = 0;
        string dupFirst = null;
        for (int i = 0; i < lines.Length; i++)
        {
            if (!IsSay(lines[i]) || !lines[i].Contains("[hint]")) continue;
            string body = Tail(lines[i], "[hint]").Substring(6).Replace("+", string.Empty).Replace("(powtórka)", string.Empty).Replace("(klawisz)", string.Empty).Trim().TrimEnd('.');
            if (body.Length < 8) continue;
            double t = T0(lines[i]);
            for (int j = i - 1; j >= 0 && j >= i - 60; j--)
            {
                double tj = T0(lines[j]);
                if (tj >= 0 && t - tj > 1.0) break;
                if (IsSay(lines[j]) && lines[j].Contains("[walk-nav]") && lines[j].Contains(body)) { dupHints++; dupFirst ??= body; break; }
            }
        }
        C(dupHints == 0, $"prośby gry powtórzone zaraz po odpowiedzi na klawisz: {dupHints}{(dupFirst == null ? string.Empty : ", pierwsza: " + dupFirst)}");

        var realKeys = lines.Where(l => Regex.IsMatch(l, @"^\S+ f\d+ KEY ")).ToList();
        int real = realKeys.Count;
        if (real > 0)
        {
            string lastStep = "-";
            var described = new List<string>();
            foreach (var l in lines)
            {
                if (l.Contains(" TEST-STEP ")) lastStep = Tail(l, "TEST-STEP");
                if (Regex.IsMatch(l, @"^\S+ f\d+ KEY ") && described.Count < 12)
                    described.Add($"{l.Substring(0, Math.Min(12, l.Length))} {Tail(l, "KEY")} (krok: {(lastStep.Length > 60 ? lastStep.Substring(0, 60) : lastStep)})");
            }
            ModLog.Line("TEST-WARN", $"prawdziwych klawiszy z klawiatury w czasie testu: {real} (gra zabiera fokus okna): {string.Join("; ", described)}");
        }
        else ModLog.Line("TEST-INFO", "prawdziwych klawiszy z klawiatury w czasie testu: 0");

        VoiceTestChecks.Run(lines, voice, C);
        if (Variant("zostan")) ZostanTest.Check(lines, C);

        C(Count(" TEST-MUTE-MOD ") >= 1, "dźwięki moda w teście przez wyciszonego słuchacza gry (TEST-MUTE-MOD)");
        var aud = lines.Where(l => l.Contains(" SND-AUDIBLE ")).ToList();
        int audOk = aud.Count(l => l.Contains("energia na wyjściu") || l.Contains("energia w klipie"));
        int audBad = aud.Count(l => l.Contains("BRAK energii"));
        var rtOk = aud.Where(l => l.Contains("g=rt.") && (l.Contains("energia na wyjściu") || l.Contains("energia w klipie"))).Select(l => Regex.Match(l, @"g=(\S+):").Groups[1].Value).Distinct().ToList();
        C(audBad == 0 && (aud.Count == 0 || audOk > 0), $"SND-AUDIBLE: kanałów z energią (na źródle albo w klipie przy wyciszonym słuchaczu) {audOk}, bez energii {audBad}; kanały w przestrzeni z energią: {(rtOk.Count == 0 ? "brak" : string.Join(", ", rtOk))}");
        var extra = lines.Where(l => l.Contains(" TEST-MUTE-EXTRA ")).ToList();
        int extraN = extra.Sum(l => { var m = Regex.Match(l, @"\(spoza moda\) (\d+), odtwarzaczy filmów (\d+)"); return m.Success ? int.Parse(m.Groups[1].Value) + int.Parse(m.Groups[2].Value) : 0; });
        C(extra.Count >= 1 && extraN == 0, $"TEST-MUTE-EXTRA: przeglądów {extra.Count}, źródeł do wyciszenia {extraN}");
    }

    private static void ChainCheck(string[] lines, int from, int to)
    {
        static long Frame(string l) { var m = Regex.Match(l, @"^\S+ f(\d+) "); return m.Success ? long.Parse(m.Groups[1].Value) : -1; }
        int loc = Array.FindIndex(lines, l => l.Contains($" LOCATION [{to}] z [{from}]"));
        int scene = Array.FindIndex(lines, l => l.Contains($" SCENE [{to}] (scena rozgrywki)") || l.Contains($" SCENE [{to}] wczytana"));
        C(loc >= 0, $"CHAIN {from}->{to}: zmiana lokacji {(loc >= 0 ? Tail(lines[loc], "LOCATION") : "brak")}");
        if (loc < 0) return;
        bool background = scene >= 0 && scene < loc && lines.Skip(scene).Take(loc - scene).Any(l => l.Contains($" SCENE [{to}] wczytana, ale lokacja to"));
        if (background) ModLog.Line("TEST-INFO", $"CHAIN {from}->{to}: scena wczytana w tle {Frame(lines[loc]) - Frame(lines[scene])} klatek przed wejściem gracza");
        else if (scene >= 0) C(Math.Abs(Frame(lines[loc]) - Frame(lines[scene])) <= 2, $"CHAIN {from}->{to}: lokacja najwyżej 2 klatki od zgłoszenia sceny (klatki {Frame(lines[loc])} i {Frame(lines[scene])})");
        int unload = Array.FindIndex(lines, loc, l => l.Contains($" SCENE-UNLOAD [{from}]"));
        int resetsBetween = unload < 0 ? 0 : lines.Skip(loc).Take(unload - loc).Count(l => l.Contains(" RESET stan rozgrywki"));
        C(unload > loc && resetsBetween <= 1, $"CHAIN {from}->{to}: rozładowanie poprzedniej sceny po zmianie lokacji (wiersz {unload}), resetów między nimi {resetsBetween} (jeden przy samej zmianie lokacji)");
        var seg = WalkAutopilot.Segment(lines, to);
        int resets = seg.Count(l => l.Contains(" RESET stan rozgrywki"));
        C(resets <= 1, $"CHAIN {from}->{to}: resetów stanu w odcinku nowej lokacji {resets}");
        int oldBeats = lines.Skip(loc + 1).Count(l => l.Contains(" BEAT ") && l.Contains($"(lokacja [{from}])"));
        C(oldBeats == 0, $"CHAIN {from}->{to}: opisów poprzedniego profilu po zmianie lokacji {oldBeats}");
        var chainLine = lines.Skip(loc).FirstOrDefault(l => l.Contains(" TEST-CHAIN lokacja [" + to + "]"));
        ModLog.Line("TEST-INFO", $"CHAIN {from}->{to}: {(chainLine == null ? "brak TEST-CHAIN" : Tail(chainLine, "TEST-CHAIN"))}");
    }

}

internal static class FullProbes
{
    private static Vector3 _shiftFrom;

    public static void ShiftBegin()
    {
        _shiftFrom = WorldRefs.FeetOrZero;
        TestInput.Active = true;
        TestInput.Hold("Shift", true, 0, 0);
    }

    public static void ShiftEnd()
    {
        var p1 = WorldRefs.FeetOrZero;
        float v = 0f;
        try { v = WorldRefs.PlayerMove?.rb.velocity.magnitude ?? 0f; } catch { }
        TestInput.Hold("Shift", false, 0, 0);
        TestInput.Active = false;
        float moved = new Vector2(p1.x - _shiftFrom.x, p1.z - _shiftFrom.z).magnitude;
        ModLog.Line("TEST-SHIFT", $"scena [{SceneKind.BuildIndex}]: sam Shift przez 1,5 s: przesunięcie {moved:F3} m, prędkość {v:F3}");
    }
}

internal static class RoomSolver
{
    private enum St { Running, Done, Failed }

    private sealed class Step
    {
        public string Name;
        public Func<St> Run;
        public Action Init;
        public float Timeout = 60f;
        public bool Soft;
    }

    private static readonly List<Step> Plan = new();
    private static int _i = -1;
    private static float _stepAt;
    private static bool _built;

    public static bool Aborted { get; private set; }

    public static float PlanEndedFor => _endedAt < 0f ? 0f : Now - _endedAt;
    private static float _endedAt = -1f;
    public static string AbortReason { get; private set; }

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    private static string R(string key) => Scenes.RealRoom.RoomStrings.Get(key);

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        if (Keys.SyntheticPending > 0) return;
        if (_i < 0) Next();
        if (_i >= Plan.Count) return;
        var s = Plan[_i];
        St r;
        try { r = s.Run(); }
        catch (Exception ex) { Log("TEST-STEP-FAIL", $"{s.Name}: wyjątek {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}"); r = St.Failed; }
        if (r == St.Running && Now - _stepAt > s.Timeout)
        {
            Log(s.Soft ? "TEST-STEP" : "TEST-STEP-FAIL", $"{s.Name}: przekroczony czas {s.Timeout:F0} s");
            r = St.Failed;
        }
        if (r == St.Running) return;
        if (r == St.Failed && !s.Soft) Log("TEST-STEP-FAIL", s.Name);
        Next();
    }

    private static void Next()
    {
        _i++;
        _stepAt = Now;
        if (_i >= Plan.Count) { Log("TEST-STEP", "pokój: koniec planu"); _endedAt = Now; return; }
        Log("TEST-STEP", $"pokój {_i + 1}/{Plan.Count}: {Plan[_i].Name}");
        try { Plan[_i].Init?.Invoke(); } catch { }
    }

    public static void DumpState()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"krok {_i + 1}/{Plan.Count}: {(_i >= 0 && _i < Plan.Count ? Plan[_i].Name : "-")}");
        sb.AppendLine($"tryb {GameplayGate.Mode} ({GameplayGate.Reason}), marsz {Locomotion.Active}/{Locomotion.LastResult}, okno {TutorialWindow.Open}, krok okien {TutorialWindow.StepIndex}, pasek {TutorialWindow.StepProgress:F2}");
        var f = WorldRefs.Feet;
        if (f.HasValue) sb.AppendLine($"stopy {f.Value.x:F2};{f.Value.y:F2};{f.Value.z:F2}, rotX {Look.Yaw:F0}");
        foreach (var t in Targets.All) sb.AppendLine($"  [{(int)t.Group}] {t.Name} | {t.Kind} | {t.Path}");
        ModLog.Block("TEST-STATE", sb.ToString());
    }

    private static Step Do(string name, Action a) => new() { Name = name, Run = () => { a(); return St.Done; } };

    private static Step Wait(string name, Func<bool> cond, float timeout, bool soft = false) =>
        new() { Name = name, Timeout = timeout, Soft = soft, Run = () => cond() ? St.Done : St.Running };

    private static Step Sleep(float s)
    {
        float until = 0f;
        return new Step { Name = $"czekanie {s:F1} s", Timeout = s + 10f, Init = () => until = Now + s, Run = () => Now >= until ? St.Done : St.Running };
    }

    private static Step Listen(float max = 12f)
    {
        float since = 0f;
        return new Step
        {
            Name = "słucham",
            Timeout = max + 2f,
            Soft = true,
            Init = () => since = Now,
            Run = () => !Speech.ProtectedBusy() && Speech.QueueLength == 0 && Now - since > 0.4f || Now - since > max ? St.Done : St.Running,
        };
    }

    private static Func<St> SelectRun(string want, Func<int> presses, Action press, Func<bool> mayWait)
    {
        return () =>
        {
            var sel = WalkNav.Selected;
            if (sel != null && TestText.Same(sel.Name, want)) return St.Done;
            Targets.RefreshNow();
            var t = Targets.All.FirstOrDefault(x => TestText.Same(x.Name, want));
            if (t == null) return mayWait() ? St.Running : St.Failed;
            if (presses() > 80) return St.Failed;
            press();
            if (WalkNav.Group != t.Group) Keys.Inject(Keys.ItemNext, null, KeyCode.LeftShift);
            else Keys.Inject(Keys.ItemNext);
            return St.Running;
        };
    }

    private static Step Go(string want)
    {
        int stage = 0, presses = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "idź do: " + want,
            Timeout = 60f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 8f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma celu: {want}"); DumpState(); return St.Failed; }
                    if (r == St.Running) return St.Running;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Locomotion.Active || Now - at < 0.4f) return St.Running;
                Log("TEST-STEP", $"marsz do {want}: {Locomotion.LastResult}");
                return Locomotion.LastResult == "arrived" ? St.Done : St.Failed;
            },
        };
    }

    private static Step Use(string want, bool remote = false)
    {
        int stage = 0, presses = 0, clicks = 0;
        float start = 0f, at = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = (remote ? "G: " : "użyj: ") + want,
            Timeout = 30f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun(want, () => presses, () => presses++, () => Now - start < 25f); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = select();
                    if (r == St.Failed) { Log("TEST-STEP-FAIL", $"nie ma celu do użycia: {want}"); DumpState(); return St.Failed; }
                    if (r == St.Running) return St.Running;
                    if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                    clicks = Interact.Clicks;
                    Keys.Inject(remote ? Keys.RemoteUse : Keys.Use);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Interact.Clicks > clicks) { Log("TEST-STEP", $"użyte: {want}"); return St.Done; }
                if (Interact.Busy || Now - at < 1.5f) return St.Running;
                if (stage == 1 && !remote)
                {
                    Log("TEST-STEP", $"Enter nie użył: {want}; G");
                    Keys.Inject(Keys.RemoteUse);
                    stage = 2; at = Now;
                    return St.Running;
                }
                return St.Failed;
            },
        };
    }

    private static Step KeyHintE(string what)
    {
        int stage = 0;
        float at = 0f, seen = -1f;
        return new Step
        {
            Name = "prośba gry o E: " + what,
            Timeout = 40f,
            Init = () => { stage = 0; seen = -1f; },
            Run = () =>
            {
                var h = KeyHintWatcher.VisibleComponent("E");
                if (stage == 0)
                {
                    if (h == null) { seen = -1f; return St.Running; }
                    if (seen < 0f) seen = Now;
                    string said = KeyHintWatcher.LastHint;
                    if (said != null && said.IndexOf(what, StringComparison.OrdinalIgnoreCase) < 0) said = null;
                    double? end = said == null ? null : Speech.RawEndOf(said);
                    if (end == null && Speech.VoiceHoldActive) { seen = Now; return St.Running; }
                    if (end == null)
                    {
                        if (Now - seen < 6f) return St.Running;
                        Log("KEYHINT-SILENT", $"prośba gry o E widoczna od 6 s bez zdania moda (ostatnie zdanie o prośbie: {said ?? "brak"})");
                        end = Speech.Clock - 1.0;
                    }
                    if (Speech.Clock < end.Value + 0.45) return St.Running;
                    if (Speech.VoiceBusy) return St.Running;
                    try { h.KeyDown(); Log("TEST-SIM", $"E gry (Interface_KeyHint_Key.KeyDown) 0,45 s po zdaniu moda: {said}"); }
                    catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown", ex); return St.Failed; }
                    _hintsPressed++;
                    stage = 1; at = Now;
                    return St.Running;
                }
                return Now - at < 1.0f ? St.Running : St.Done;
            },
        };
    }

    private static int _hintsPressed;

    private static Step Choose(string label)
    {
        int stage = 0, presses = 0, before = 0;
        float at = 0f;
        return new Step
        {
            Name = "okno gry: " + label,
            Timeout = 30f,
            Init = () => { stage = 0; presses = 0; },
            Run = () =>
            {
                if (!TutorialWindow.Open) return stage >= 1 ? St.Done : St.Running;
                if (stage == 0)
                {
                    string f1 = Speech.RecentText("choice-nav", 5.0) ?? string.Empty;
                    if (presses == 0 || !TestText.Starts(f1, label))
                    {
                        if (presses > 4) return St.Failed;
                        presses++;
                        Keys.Inject(Keys.ItemNext);
                        at = Now;
                        return St.Running;
                    }
                    if (Now - at < 0.6f) return St.Running;
                    before = TutorialWindow.Presses;
                    Keys.Inject(Keys.Use);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (stage == 1)
                {
                    if (TutorialWindow.Presses > before) { stage = 2; at = Now; }
                    return Now - at > 3f ? St.Failed : St.Running;
                }
                return Now - at > 5f ? St.Failed : St.Running;
            },
        };
    }

    private static void Build()
    {
        Plan.Clear();
        bool yes = FullPlayAutopilot.Variant("tak");
        bool mirror = FullPlayAutopilot.Variant("lustro");
        Log("TEST-STEP", $"pokój: wariant okna „{(yes ? "tak" : "nie")}”{(mirror ? ", lustro" : string.Empty)}");

        Plan.Add(Wait("tryb chodzenia albo trzymania w pokoju", () => GameplayGate.InWalkFamily, 60f));
        Plan.Add(Do("F1 w przerywniku", () => { _f1Hold = Speech.SpokenCount; Keys.Inject(Keys.Info1); }));
        Plan.Add(Wait("okno gry z pytaniem", () => TutorialWindow.Open, 60f));
        Plan.Add(Listen());
        Plan.Add(Do("F1 i End przy oknie", () => { Keys.Inject(Keys.Info1); Keys.Inject(Keys.ItemDescribe); }));
        Plan.Add(Listen(6f));
        Plan.Add(Do("klawisz chodzenia przy oknie (oczekiwane: gra czeka na wybór)", () => Keys.Inject(Keys.TurnLeft)));
        Plan.Add(Sleep(0.6f));
        Plan.Add(Choose(yes ? R("w.yes") : R("w.no")));
        Plan.Add(Do("okno: naciśnięcia", () => Log("TEST-WINDOW", $"naciśnięć moda {TutorialWindow.Presses}, okno otwarte {TutorialWindow.Open}")));
        if (yes)
        {
            Plan.Add(Wait("krok z patrzeniem", () => TutorialWindow.StepIndex == 1 && GameplayGate.LookOnly, 15f));
            Plan.Add(Listen(10f));
            Plan.Add(LookStep());
            Plan.Add(Wait("krok z chodzeniem", () => TutorialWindow.StepIndex >= 2, 20f));
            Plan.Add(Listen(10f));
            Plan.Add(MoveStep());
            Plan.Add(Wait("napis przy rzeczy", () => TutorialWindow.StepIndex >= 3, 15f));
            Plan.Add(Listen(8f));
            Plan.Add(Go(R("oi.Interactive TShip Tutorial")));
            Plan.Add(Use(R("oi.Interactive TShip Tutorial")));
            Plan.Add(Wait("rzeczy w pokoju dostępne", () => Targets.InGroup(TargetGroup.Things).Count() >= 7 && GameplayGate.Mode == GameplayMode.Walk, 40f));
        }
        else
        {
            Plan.Add(Wait("rzeczy w pokoju dostępne od razu", () => { Targets.RefreshNow(); return Targets.InGroup(TargetGroup.Things).Count() >= 9; }, 8f));
        }
        Plan.Add(Listen());
        Plan.Add(Do("liczba rzeczy i mebli", () =>
        {
            Targets.RefreshNow();
            int things = Targets.InGroup(TargetGroup.Things).Count();
            int furn = Targets.InGroup(TargetGroup.Furniture).Count();
            int pass = Targets.InGroup(TargetGroup.Passages).Count();
            Log("TEST-ROOM-TARGETS", $"rzeczy {things}, meble {furn}, przejścia {pass}; {string.Join("; ", Targets.All.Select(t => $"[{(int)t.Group}] {t.Name}"))}");
        }));
        Plan.Add(KeysTest());
        Plan.Add(ShiftAlone());
        Plan.Add(Go("Krzesło przy biurku"));
        Plan.Add(Listen(15f));
        Plan.Add(Use(R("oi.Interactive PC")));
        Plan.Add(CtrlTest());
        Plan.Add(Wait("kwestie przy komputerze skończone (rzeczy znów do użycia)", () => Available(R("oi.Interactive Cubik")) && !Speech.VoiceBusy, 90f));
        Plan.Add(Listen(20f));
        Plan.Add(Use(R("oi.Interactive Cubik"), remote: true));
        Plan.Add(Wait("kwestie przy kostce skończone", () => Available(R("oi.Interactive Mobile")) && !Speech.VoiceBusy, 90f));
        Plan.Add(Listen(20f));
        if (mirror)
        {
            Plan.Add(Go("Lustro nad komodą"));
            Plan.Add(Do("zwrot do lustra", () => Keys.Inject(Keys.ItemDescribe, null, KeyCode.LeftShift)));
            Plan.Add(Sleep(72f));
            Plan.Add(Do("lustro: wynik", () => Log("TEST-MIRROR", $"opis postaci w lustrze {SceneBeats.HasFired("mirror.figure")}")));
            Plan.Add(Sleep(6f));
        }
        Plan.Add(Do("F3 i End na półce", () => { Keys.Inject(Keys.Info3); }));
        Plan.Add(Listen(6f));
        Plan.Add(Go(R("oi.Interactive Mobile")));
        Plan.Add(Use(R("oi.Interactive Mobile")));
        Plan.Add(KeyHintE("otwórz wiadomość"));
        Plan.Add(KeyHintE("pobierz aplikację"));
        Plan.Add(KeyHintE("włącz aplikację"));
        Plan.Add(Wait("gra w telefonie", () => GameplayGate.Mode == GameplayMode.Phone || GameplayGate.Mode == GameplayMode.Name, 40f));
    }

    private static int _f1Hold;

    private static bool Available(string name)
    {
        Targets.RefreshNow();
        return GameplayGate.Mode == GameplayMode.Walk && Targets.All.Any(t => TestText.Same(t.Name, name));
    }

    private static Step LookStep()
    {
        int n = 0;
        float at = 0f;
        bool around = false;
        return new Step
        {
            Name = "patrzenie klawiszami obrotu moda",
            Timeout = 40f,
            Init = () => { n = 0; at = 0f; around = false; },
            Run = () =>
            {
                if (TutorialWindow.StepIndex >= 2) { Log("TEST-STEP", $"patrzenie zaliczone po {n} obrotach{(around ? " i rozglądaniu" : string.Empty)}"); return St.Done; }
                if (Now < at) return St.Running;
                if (Look.LookingAround) return St.Running;
                if (n == 4 && !around) { around = true; Keys.Inject(Keys.TurnBack, null, KeyCode.LeftShift); at = Now + 0.5f; return St.Running; }
                Keys.Inject(n % 2 == 0 ? Keys.TurnRight : Keys.TurnLeft);
                n++;
                at = Now + 0.55f;
                return St.Running;
            },
        };
    }

    private static Step MoveStep()
    {
        int stage = 0;
        float at = 0f, prog = 0f;
        int presses = 0;
        float start = 0f;
        Func<St> select = null;
        return new Step
        {
            Name = "chodzenie: marsz moda, potem klawisz ruchu",
            Timeout = 60f,
            Init = () => { stage = 0; presses = 0; start = Now; select = SelectRun("Szafa", () => presses, () => presses++, () => Now - start < 5f); },
            Run = () =>
            {
                if (TutorialWindow.StepIndex >= 3)
                {
                    TestInput.Axis("Vertical", 0f, 0, 0);
                    TestInput.Active = false;
                    Log("TEST-STEP", $"chodzenie zaliczone (etap {stage})");
                    return St.Done;
                }
                switch (stage)
                {
                    case 0:
                    {
                        var r = select();
                        if (r == St.Failed) { stage = 2; return St.Running; }
                        if (r == St.Running) return St.Running;
                        if (GameplayGate.Mode != GameplayMode.Walk) return St.Running;
                        prog = TutorialWindow.StepProgress;
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                        stage = 1; at = Now;
                        return St.Running;
                    }
                    case 1:
                        if (Locomotion.Active || Now - at < 0.5f) return St.Running;
                        Log("TEST-STEP", $"marsz w kroku chodzenia: {Locomotion.LastResult}, pasek {prog:F2} -> {TutorialWindow.StepProgress:F2}");
                        stage = 2;
                        return St.Running;
                    case 2:
                    {
                        string said = Speech.LastEmitted("choice")?.Text;
                        double? end = said == null ? null : Speech.RawEndOf(said);
                        if (end != null && Speech.Clock < end.Value + 0.45) return St.Running;
                        TestInput.Active = true;
                        TestInput.Axis("Vertical", 1f, 0, end == null ? 0 : Speech.Clock - end.Value);
                        stage = 3; at = Now;
                        return St.Running;
                    }
                    default:
                        return St.Running;
                }
            },
        };
    }

    private static Step ShiftAlone()
    {
        int stage = 0;
        float at = 0f;
        Vector3 p0 = Vector3.zero;
        return new Step
        {
            Name = "sam Shift nic nie robi",
            Timeout = 10f,
            Soft = true,
            Init = () => stage = 0,
            Run = () =>
            {
                var pm = WorldRefs.PlayerMove;
                if (pm == null) return St.Failed;
                if (stage == 0)
                {
                    p0 = WorldRefs.FeetOrZero;
                    TestInput.Active = true;
                    TestInput.Hold("Shift", true, 0, 0);
                    stage = 1; at = Now;
                    return St.Running;
                }
                if (Now - at < 1.5f) return St.Running;
                var p1 = WorldRefs.FeetOrZero;
                float v = 0f;
                try { v = pm.rb.velocity.magnitude; } catch { }
                TestInput.Hold("Shift", false, 0, 0);
                TestInput.Active = false;
                float moved = new Vector2(p1.x - p0.x, p1.z - p0.z).magnitude;
                Log("TEST-SHIFT", $"sam Shift przez 1,5 s: przesunięcie {moved:F3} m, prędkość {v:F3}");
                return St.Done;
            },
        };
    }

    private static Step CtrlTest()
    {
        int stage = 0;
        float at = 0f;
        return new Step
        {
            Name = "lewy Ctrl w trakcie zdania moda",
            Timeout = 10f,
            Soft = true,
            Init = () => stage = 0,
            Run = () =>
            {
                if (stage == 0) { Keys.Inject(Keys.Info1); stage = 1; at = Now; return St.Running; }
                if (stage == 1) { if (Now - at < 0.5f) return St.Running; Keys.Inject(KeyCode.LeftControl); stage = 2; at = Now; return St.Running; }
                return Now - at < 2.5f ? St.Running : St.Done;
            },
        };
    }

    private static Step KeysTest()
    {
        var keys = new List<(string Name, KeyCode Key, KeyCode[] Held, float Wait)>
        {
            ("Page Down", Keys.ItemNext, Array.Empty<KeyCode>(), 0.3f),
            ("Page Up", Keys.ItemPrev, Array.Empty<KeyCode>(), 0.3f),
            ("Shift z Page Down", Keys.ItemNext, new[] { KeyCode.LeftShift }, 0.3f),
            ("Home", Keys.ItemRead, Array.Empty<KeyCode>(), 0.3f),
            ("End", Keys.ItemDescribe, Array.Empty<KeyCode>(), 0.3f),
            ("B", Keys.Where, Array.Empty<KeyCode>(), 0.3f),
            ("F1", Keys.Info1, Array.Empty<KeyCode>(), 0.7f),
            ("F1 dwa razy", Keys.Info1, Array.Empty<KeyCode>(), 0.05f),
            ("F1 dwa razy (drugie)", Keys.Info1, Array.Empty<KeyCode>(), 0.7f),
            ("F2", Keys.Info2, Array.Empty<KeyCode>(), 0.7f),
            ("F3", Keys.Info3, Array.Empty<KeyCode>(), 0.7f),
            ("F4", Keys.Info4, Array.Empty<KeyCode>(), 0.7f),
            ("F4 dwa razy", Keys.Info4, Array.Empty<KeyCode>(), 0.05f),
            ("F4 dwa razy (drugie)", Keys.Info4, Array.Empty<KeyCode>(), 0.7f),
            ("kropka", Keys.TurnRight, Array.Empty<KeyCode>(), 0.4f),
            ("przecinek", Keys.TurnLeft, Array.Empty<KeyCode>(), 0.4f),
            ("Z", Keys.Crouch, Array.Empty<KeyCode>(), 0.5f),
            ("lewy nawias", Keys.HistoryBack, Array.Empty<KeyCode>(), 0.3f),
            ("prawy nawias", Keys.HistoryForward, Array.Empty<KeyCode>(), 0.3f),
        };
        int idx = -1, spoken = 0;
        float at = 0f;
        return new Step
        {
            Name = "klawisze moda w pokoju",
            Timeout = 60f,
            Init = () => { idx = -1; at = 0f; },
            Run = () =>
            {
                if (idx >= 0)
                {
                    var (name, _, _, wait) = keys[idx];
                    bool said = Speech.SpokenCount > spoken || Speech.QueueLength > 0;
                    if (!said && Now - at < Math.Max(1.0f, wait)) return St.Running;
                    if (!said) Log("SILENT-KEY", name);
                    else if (Now - at < wait) return St.Running;
                }
                idx++;
                if (idx >= keys.Count) return St.Done;
                var k = keys[idx];
                spoken = Speech.SpokenCount;
                at = Now;
                Keys.Inject(k.Key, null, k.Held);
                return St.Running;
            },
        };
    }

    private static float _midAt = -1f;
    private static int _midPresses;

    public static void MidPhoneTick()
    {
        if (Keys.SyntheticPending > 0) return;
        var h = KeyHintWatcher.VisibleComponent("E");
        if (h == null) { _midAt = -1f; return; }
        string said = KeyHintWatcher.LastHint;
        double? end = said == null ? null : Speech.RawEndOf(said);
        if (end == null || Speech.Clock < end.Value + 0.45 || Speech.VoiceBusy) return;
        if (_midAt > 0f && Now - _midAt < 2f) return;
        _midAt = Now;
        try { h.KeyDown(); _midPresses++; ModLog.Line("TEST-SIM", $"pokój w trakcie telefonu: E gry (KeyDown) 0,45 s po zdaniu moda: {said}"); }
        catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown", ex); }
    }

    public static void Check(string[] lines, Action<bool, string> C)
    {
        bool yes = FullPlayAutopilot.Variant("tak");
        int Count(string n) => lines.Count(l => l.Contains(n));
        bool Beat(string id) => lines.Any(l => l.Contains(" BEAT " + id + ":"));
        var studio = new[] { "cut.studio", "cut.present", "cut.view", "cut.message", "cut.door" };
        C(studio.All(Beat), "przerywnik na początku opisany: " + string.Join(", ", studio.Select(s => s + (Beat(s) ? " tak" : " NIE"))));
        int view = Array.FindIndex(lines, l => l.Contains(" BEAT cut.door:"));
        int roomSaid = view < 0 ? 0 : lines.Take(view).Count(l => l.Contains(" SAY-TEST [world-text]"));
        C(roomSaid == 0, $"w przerywniku bez napisów z pokoju: {roomSaid}");
        var opened = lines.FirstOrDefault(l => l.Contains(" GAME-WINDOW otwarte:"));
        C(opened != null, "okno gry z pytaniem: " + (opened == null ? "nie padło" : Tail(opened, "otwarte:")));
        var win = lines.FirstOrDefault(l => l.Contains(" TEST-WINDOW "));
        C(win != null && win.Contains("naciśnięć moda 1,"), "okno: jedno naciśnięcie Entera, jedno kliknięcie: " + (win == null ? "brak" : Tail(win, "naciśnięć")));
        C(lines.Any(l => IsSay(l) && l.Contains(R("w.waiting"))), "klawisz chodzenia przy oknie: gra czeka na wybór");
        C(Count(" SAY-TEST [f1]") >= 2, $"F1 w przerywniku i przy oknie ({Count(" SAY-TEST [f1]")})");
        if (yes)
        {
            C(lines.Any(l => l.Contains(" AXIS-BRIDGE obrót moda")), "most osi: obrót moda liczy się jak ruch myszą");
            C(lines.Any(l => l.Contains(" GAME-WINDOW pasek: patrzenie pełny")), "pasek patrzenia pełny");
            C(lines.Any(l => l.Contains(" GAME-WINDOW pasek: chodzenie pełny")), "pasek chodzenia pełny");
            C(lines.Any(l => l.Contains(" AXIS-BRIDGE marsz moda")) || lines.Any(l => l.Contains(" TEST-SIM ") && l.Contains("Vertical")), "chodzenie: marsz moda przez most osi albo klawisz ruchu po zdaniu moda");
            C(lines.Any(l => l.Contains(" WORLD-TEXT czytam use-hint")), "napis przy rzeczy przeczytany");
        }
        var tgt = lines.LastOrDefault(l => l.Contains(" TEST-ROOM-TARGETS "));
        var m = tgt == null ? null : Regex.Match(tgt, @"rzeczy (\d+), meble (\d+)");
        int things = m != null && m.Success ? int.Parse(m.Groups[1].Value) : -1;
        int furn = m != null && m.Success ? int.Parse(m.Groups[2].Value) : -1;
        C(things == (yes ? 8 : 9) && furn >= 20, $"rzeczy na liście {things} (oczekiwane {(yes ? 8 : 9)}), meble {furn} (słownik 22, część ustępuje rzeczom)");
        C(Count(" FURN-UNNAMED ") == 0 && Count(" MISSING-NAME ") == 0, $"meble bez wpisu {Count(" FURN-UNNAMED ")}, rzeczy bez nazwy {Count(" MISSING-NAME ")}");
        var hints = lines.Where(l => l.Contains(" TEST-SIM ") && l.Contains("E gry (Interface_KeyHint_Key.KeyDown) 0,45 s po zdaniu moda")).ToList();
        C(hints.Count >= 3, $"trzy prośby gry o E przed telefonem: {hints.Count}");
        C(Count(" KEYHINT-SILENT ") == 0, $"prośby gry o E bez zdania moda: {Count(" KEYHINT-SILENT ")}");
        var shift = lines.FirstOrDefault(l => l.Contains(" TEST-SHIFT "));
        var sm = shift == null ? null : Regex.Match(shift, @"przesunięcie (\d+\.\d+) m");
        C(sm != null && sm.Success && double.Parse(sm.Groups[1].Value, CultureInfo.InvariantCulture) < 0.05, "sam Shift nic nie robi: " + (shift == null ? "brak" : Tail(shift, "sam Shift")));
        C(lines.Any(l => IsSay(l) && l.Contains("[f3]")), "F3 w pokoju odpowiada");
        C(lines.Any(l => l.Contains(" BEAT phone.take:")) && lines.Any(l => l.Contains(" BEAT phone.play:")), "telefon w ręku opisany (wzięcie, uruchomienie)");
        C(lines.Any(l => l.Contains(" BEAT phone.back:")), "powrót do pokoju w trakcie telefonu opisany");
        C(_midPresses >= 1, $"powrót do pokoju: prośba o E naciśnięta ({_midPresses})");
        if (FullPlayAutopilot.Variant("lustro"))
        {
            var mir = lines.FirstOrDefault(l => l.Contains(" TEST-MIRROR "));
            ModLog.Line("TEST-INFO", "lustro: " + (mir == null ? "brak" : Tail(mir, "TEST-MIRROR")));
            C(lines.Any(l => l.Contains(" BEAT mirror.figure:")), "lustro: opis zdarzenia, gdy lustro w kadrze");
        }
    }

    private static bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

    private static string Tail(string l, string after)
    {
        int i = l.IndexOf(after, StringComparison.Ordinal);
        return i < 0 ? l : l.Substring(i);
    }
}
#endif
