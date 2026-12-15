#if FULL
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location4;
using MiSideAccess.Screens;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class ZostanTest
{
    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    private static string _flags;
    private static float _flagsAt = float.NegativeInfinity;
    private static bool _bridged;

    internal static string FlagsNow()
    {
        try
        {
            return $"piekarnik {B(Il2Cpp.Location4ChangeSide.nolookstove)}, magnesy {B(Il2Cpp.Location4ChangeSide.takemagnetfridge)}, wentylacja {B(Il2Cpp.Location4ChangeSide.nolookventil)}, sos {B(Il2Cpp.Location4ChangeSide.trysous)}, konsola {B(Il2Cpp.Location4ChangeSide.playconsole)}; lista w pauzie {B(ListFields.ListShown)}";
        }
        catch (Exception ex) { return "odczyt nie wyszedł: " + ex.GetType().Name; }
    }

    private static string B(bool b) => b ? "1" : "0";

    internal static void Tick()
    {
        string f = FlagsNow();
        if (f != _flags || Now - _flagsAt >= 5f)
        {
            if (f != _flags) Log("TEST-FLAGS", f + $" (scena [{SceneKind.BuildIndex}])");
            _flags = f;
            _flagsAt = Now;
        }
        if (!_bridged && FullPlayAutopilot.StartChapter > 0 && SceneKind.IsThirdLocation && SceneKind.IsGameplay)
        {
            _bridged = true;
            try
            {
                Il2Cpp.Location4ChangeSide.nolookstove = true;
                Il2Cpp.Location4ChangeSide.takemagnetfridge = true;
                ListFields.TestSetListShown(true);
                Log("TEST-FLAGS", "pomost po wczytaniu rozdziału (tylko pamięć procesu testu): piekarnik i magnesy na prawdę, lista w pauzie włączona; po ustawieniu: " + FlagsNow());
            }
            catch (Exception ex) { Log("TEST-FLAGS", "pomost NIE wyszedł: " + ex.GetType().Name + " " + ModLog.FirstLine(ex.Message)); }
        }
        if (!_bridged && FullPlayAutopilot.StartChapter == 0 && FullPlayAutopilot.StartLocation == 2 && SceneKind.IsSecondLocation && SceneKind.IsGameplay)
        {
            _bridged = true;
            try
            {
                Il2Cpp.Location4ChangeSide.nolookstove = true;
                ListFields.TestSetListShown(true);
                Log("TEST-FLAGS", "pomost po wczytaniu sceny 2 (tylko pamięć procesu testu): piekarnik na prawdę, lista w pauzie włączona; po ustawieniu: " + FlagsNow());
            }
            catch (Exception ex) { Log("TEST-FLAGS", "pomost NIE wyszedł: " + ex.GetType().Name + " " + ModLog.FirstLine(ex.Message)); }
        }
    }

    internal static bool PauseDone { get; private set; }
    private static int _pPhase;
    private static float _pAt = -1f, _pStep;
    private static int _pTries;
    private static int _full0, _short0;

    private static bool InPause => ScreenTracker.IsPause(ScreenTracker.CurrentId);

    private static void Esc(string why)
    {
        TestInput.Active = true;
        TestInput.Tap("Cancel", ModLog.LineNo, 0);
        Log("TEST-STEP", "pauza: Escape gry (" + why + ")");
    }

    internal static void PauseTick()
    {
        if (PauseDone) return;
        if (_pAt < 0f) { _pAt = Now; _pStep = Now; Log("TEST-STEP", "zostan: próba listy w pauzie na progu testu"); }
        if (Keys.SyntheticPending > 0) return;
        float s = Now - _pStep;
        if (Now - _pAt > 90f) { Log("TEST-STEP-FAIL", "zostan: próba pauzy nie skończyła się w 90 s"); PauseDone = true; return; }
        switch (_pPhase)
        {
            case 0:
                if (ScreenTracker.CurrentId != "gameplay" || s < 5f) return;
                _full0 = PauseMenu.ListsFull; _short0 = PauseMenu.ListsShort;
                Esc("pierwsze otwarcie"); _pTries = 1; _pPhase = 1; _pStep = Now; return;
            case 1:
                if (InPause) { _pPhase = 2; _pStep = Now; return; }
                if (s > 2.5f) { if (++_pTries <= 3) { Esc("ponowna próba"); _pStep = Now; } else { try { GameRefs.GameController?.FastMenuOpen(); Log("TEST-STEP", "pauza: GameController.FastMenuOpen() (zapas testu)"); } catch { } _pStep = Now; } }
                return;
            case 2:
                if (PauseMenu.ListsFull > _full0 && s > 4f || s > 10f) { Log("TEST-STEP", $"zostan: pierwsze otwarcie pauzy, pełnych list {PauseMenu.ListsFull - _full0}"); Esc("zamknięcie"); _pPhase = 3; _pStep = Now; }
                return;
            case 3:
                if (!InPause && s > 1.5f) { Esc("drugie otwarcie"); _pPhase = 4; _pStep = Now; }
                else if (s > 6f) { Esc("zamknięcie, ponowna próba"); _pStep = Now; }
                return;
            case 4:
                if (InPause && (PauseMenu.ListsShort > _short0 || PauseMenu.ListsFull > _full0 + 1) && s > 2.5f) { Log("TEST-STEP", $"zostan: drugie otwarcie pauzy, krótkich zdań {PauseMenu.ListsShort - _short0}"); Keys.Inject(Keys.Info3); _pPhase = 5; _pStep = Now; }
                else if (!InPause && s > 3f) { Esc("drugie otwarcie, ponowna próba"); _pStep = Now; }
                else if (s > 10f) { Keys.Inject(Keys.Info3); _pPhase = 5; _pStep = Now; }
                return;
            case 5:
                if (s > 3f) { Esc("zamknięcie po F3"); _pPhase = 6; _pStep = Now; }
                return;
            default:
                if (!InPause && s > 1.5f || s > 6f) { PauseDone = true; Log("TEST-STEP", "zostan: próba pauzy skończona"); }
                return;
        }
    }

    private static int _mPhase;
    private static float _mAt = -1f, _mStep;

    internal static bool BranchSeen
    {
        get
        {
            try { return (SceneProfiles.Current as Location4Profile)?.StayBranch == true || _branchLatched; } catch { return _branchLatched; }
        }
    }

    private static bool _branchLatched;

    internal static void Latch()
    {
        if (_branchLatched) return;
        try { if ((SceneProfiles.Current as Location4Profile)?.StayBranch == true) _branchLatched = true; } catch { }
    }

    internal static bool Latched => _branchLatched;

    internal static void MenuTick()
    {
        if (_mAt < 0f) { _mAt = Now; _mStep = Now; Log("TEST-STEP", "zostan: menu po powrocie z gałęzi"); }
        if (Keys.SyntheticPending > 0) return;
        float s = Now - _mStep;
        if (Now - _mAt > 90f) { FullPlayAutopilot.Fail("zostan: menu po gałęzi nie przeszło w 90 s"); return; }
        string id = ScreenTracker.CurrentId;
        switch (_mPhase)
        {
            case 0:
                if (id != "loc:Location Menu" || s < 4f || Speech.ProtectedBusy()) return;
                LogMenu("menu główne po powrocie");
                Keys.Inject(Keys.Info1); Log("TEST-STEP", "zostan: F1 w menu głównym");
                _mPhase = 1; _mStep = Now; return;
            case 1:
                if (s < 4f) return;
                if (CurrentName() != PeaceName()) { Keys.Inject(KeyCode.UpArrow); Log("TEST-STEP", "zostan: strzałka w górę"); _mStep = Now; if (++_ups > 12) { _mPhase = 2; } return; }
                _mPhase = 2; _mStep = Now; return;
            case 2:
                if (s < 2f) return;
                Log("TEST-STEP", $"zostan: zaznaczenie przed Enterem: {CurrentName() ?? "-"}");
                if (CurrentName() != PeaceName()) { FullPlayAutopilot.Fail("zostan: zaznaczenie nie doszło do nowej pozycji menu"); return; }
                Keys.Inject(Keys.Use); _mPhase = 3; _mStep = Now; return;
            case 3:
                if (id != "loc:Location Menu" && id.StartsWith("loc:", StringComparison.Ordinal) && s > 5f && !Speech.ProtectedBusy() || s > 12f)
                {
                    LogMenu("ekran nowej pozycji");
                    Keys.Inject(Keys.Info3); Log("TEST-STEP", "zostan: F3 na ekranie nowej pozycji");
                    _mPhase = 4; _mStep = Now;
                }
                return;
            case 4:
                if (s < 6f && Speech.ProtectedBusy()) return;
                if (s < 2f) return;
                Keys.Inject(Keys.Back); Log("TEST-STEP", "zostan: Wstecz z ekranu nowej pozycji");
                _mPhase = 5; _mStep = Now; return;
            case 5:
                if (id == "loc:Location Menu" && s > 3f || s > 10f)
                {
                    Log("TEST-STEP", $"zostan: po powrocie zaznaczenie: {CurrentName() ?? "-"} (ekran {id})");
                    FullPlayAutopilot.Done("zostan: menu po powrocie z gałęzi");
                }
                return;
        }
    }

    private static int _ups;

    private static string CurrentName()
    {
        try
        {
            var cur = GameRefs.MenuButtons?.caseChangeNow;
            return cur == null ? null : cur.name;
        }
        catch { return null; }
    }

    private static string PeaceName() => EndingMenuTop();

    private static string EndingMenuTop()
    {
        try { var ctx = MenuModel.Build("loc:Location Menu"); return ctx != null && ctx.Items.Count > 0 ? ctx.Items[0].Go?.name : null; } catch { return null; }
    }

    private static void LogMenu(string what)
    {
        try
        {
            var ctx = MenuModel.Build(ScreenTracker.CurrentId);
            if (ctx == null) { Log("TEST-MENU", what + ": brak modelu"); return; }
            var names = ctx.Items.Select(i => { try { return i.Go != null ? i.Go.name : "-"; } catch { return "-"; } }).ToList();
            Log("TEST-MENU", $"{what}: pozycji {ctx.Items.Count}: {string.Join(", ", names)}; tekstów {ctx.InfoTexts.Count}");
        }
        catch (Exception ex) { Log("TEST-MENU", what + ": " + ex.GetType().Name); }
    }

    private static bool Shouts(string l) => Regex.IsMatch(l.Substring(Math.Max(0, l.IndexOf(']') + 1)), @"\b[A-ZĄĆĘŁŃÓŚŹŻ]{3,}\s+[A-ZĄĆĘŁŃÓŚŹŻ]{2,}\b");

    internal static void Check(string[] lines, Action<bool, string> C)
    {
        bool g1 = FullPlayAutopilot.StartLocation == 1 && FullPlayAutopilot.StartChapter == 0;
        bool g3 = FullPlayAutopilot.StartLocation == 2 && FullPlayAutopilot.StartChapter == 0;
        var raw = lines.FirstOrDefault(l => (l.Contains(" SAY ") || l.Contains(" SAY-TEST ")) && Regex.IsMatch(l, @"\{\d\}"));
        C(raw == null, "zdania moda bez surowego {0}: " + (raw == null ? "tak" : raw.Substring(Math.Max(0, raw.IndexOf("SAY", StringComparison.Ordinal)))));
        if (g3)
        {
            C(lines.Any(l => l.Contains(" TEST-FLAGS pomost po wczytaniu sceny 2")), "G3 pomost po wczytaniu sceny 2");
            C(lines.Any(l => l.Contains(" BEAT letters_fall:") && l.Contains("kluczowa chwila") || l.Contains(" BEAT letters_floor:") && l.Contains("kluczowa chwila")), "G3 literki: kluczowa chwila przy liście w pauzie");
            C(lines.Any(l => l.Contains(" WEIGHT-HEARD letters_fall:") || l.Contains(" WEIGHT-HEARD letters_floor:")), "G3 literki: zdanie wybrzmiało w całości po lewym Ctrl");
            C(lines.Any(l => l.Contains(" TEST-FLAGS ") && l.Contains("magnesy 1")), "G3 FLAGS magnesy: warunek spełniony po G");
            C(lines.Any(l => l.Contains(" BEAT letters_back:")), "G3 literki z powrotem na drzwiach");
            var full3 = lines.FirstOrDefault(l => l.Contains(" PAUSE-LIST pełna:"));
            C(full3 != null && Regex.Matches(full3, ": (ptaszek|krzyżyk|puste pole)").Count == 5, "G3 PAUSE-LIST pełna: " + (full3 == null ? "brak" : full3.Substring(full3.IndexOf("PAUSE-LIST", StringComparison.Ordinal))));
            C(full3 != null && Regex.Matches(full3, ": ptaszek").Count == 2, "G3 PAUSE-LIST ptaszki przy piekarniku i magnesach");
            var listSay = lines.Where(l => (l.Contains(" SAY ") || l.Contains(" SAY-TEST ")) && l.Contains("W pauzie lista")).ToList();
            C(listSay.Count > 0 && !listSay.Any(Shouts), "G3 lista w pauzie zwykłą pisownią (UiText.NormalizeCase): " + (listSay.Count == 0 ? "brak zdania" : listSay[0].Substring(listSay[0].IndexOf("W pauzie", StringComparison.Ordinal))));
            C(lines.Any(l => l.Contains(" PAUSE-LIST krótko:")), "G3 PAUSE-LIST krótko przy drugim otwarciu");
            C(lines.Any(l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && l.Contains("[f3]") && l.Contains("W pauzie lista")), "G3 F3 w pauzie z pełną listą");
            C(lines.Any(l => l.Contains(" RESET stan rozgrywki od nowa: lokacja [5]")) , "G3 próg testu: scena 3 wczytana łańcuchem");
            return;
        }
        int guards = lines.Count(l => l.Contains(" GUARD pierwsze naciśnięcie"));
        int confirms = lines.Count(l => l.Contains(" GUARD potwierdzenie"));
        string lastFlags = lines.LastOrDefault(l => l.Contains(" TEST-FLAGS ") && !l.Contains("pomost"));
        C(lines.Any(l => l.Contains(" TEST-FLAGS ")), "TEST-FLAGS: " + (lastFlags == null ? "brak" : lastFlags.Substring(lastFlags.IndexOf("TEST-FLAGS", StringComparison.Ordinal))));
        C(confirms == 0, $"GUARD: pierwszych naciśnięć {guards}, potwierdzeń {confirms} (test nie potwierdza)");
        if (g1)
        {
            C(lines.Any(l => l.Contains(" GUARD pierwsze naciśnięcie") && l.Contains("(Enter)") && l.Contains(Gameplay.WarnedUseGuard.StoveName)), "G1 GUARD piekarnik: pierwszy Enter zatrzymany ze zdaniem");
            C(lines.Any(l => l.Contains(" TEST-FLAGS ") && l.Contains("piekarnik 1")), "G1 FLAGS piekarnik: warunek spełniony na starcie dnia 20");
            C(lines.Any(l => l.Contains(" TEST-FLAGS ") && l.Contains("magnesy 1")), "G1 FLAGS magnesy: warunek spełniony po G");
            C(lines.Any(l => l.Contains(" TEST-FLAGS ") && l.Contains("lista w pauzie 1")), "G1 FLAGS lista w pauzie włączona przez Nową grę");
            bool heard = lines.Any(l => l.Contains(" WEIGHT-HEARD letters_fall:") || l.Contains(" WEIGHT-HEARD letters_floor:"));
            C(heard, "G1 WEIGHT literki: zdanie wagi wybrzmiało w całości");
            C(lines.Any(l => l.Contains(" BEAT letters_back:")), "G1 literki z powrotem na drzwiach");
            var full = lines.FirstOrDefault(l => l.Contains(" PAUSE-LIST pełna:"));
            C(full != null && Regex.Matches(full, ": (ptaszek|krzyżyk|puste pole)").Count == 5, "G1 PAUSE-LIST pełna: " + (full == null ? "brak" : full.Substring(full.IndexOf("PAUSE-LIST", StringComparison.Ordinal))));
            C(full != null && Regex.Matches(full, ": ptaszek").Count == 2, "G1 PAUSE-LIST ptaszki przy dwóch spełnionych warunkach");
            C(lines.Any(l => l.Contains(" PAUSE-LIST krótko:")), "G1 PAUSE-LIST krótko przy drugim otwarciu");
            C(lines.Any(l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && l.Contains("[f3]") && l.Contains("W pauzie lista")), "G1 F3 w pauzie z pełną listą");
            return;
        }
        C(lines.Any(l => l.Contains(" TEST-FLAGS pomost")), "G2 pomost po wczytaniu rozdziału");
        C(lines.Any(l => l.Contains(" GUARD pierwsze naciśnięcie") && l.Contains("(G)")), "G2 GUARD kratka: pierwsze G zatrzymane");
        bool keyGuard = lines.Any(l => l.Contains(" GUARD pierwsze naciśnięcie") && l.Contains("(klawisz gry)"));
        bool keyTried = lines.Any(l => l.Contains("zostan: klawisz gry E na kratce"));
        if (keyTried) C(keyGuard, "G2 GUARD kratka: klawisz gry E zatrzymany");
        else ModLog.Line("TEST-INFO", "G2 GUARD kratka: klawisza gry nie sprawdzono (wzrok gry nie na kratce)");
        C(lines.Any(l => l.Contains(" TEST-FLAGS ") && l.Contains("wentylacja 1") && l.Contains("sos 1")), "G2 FLAGS wentylacja i sos spełnione");
        C(lines.Any(l => l.Contains(" TEST-FLAGS ") && l.Contains("konsola 1")), "G2 FLAGS konsola spełniona");
        var board = lines.LastOrDefault(l => l.Contains(" WORLD-TEXT board:"));
        C(board != null && Regex.Matches(board, "ptaszek").Count == 6 && !board.Contains("kłódka"), "G2 tablica: sześć ptaszków, bez kłódki: " + (board == null ? "brak" : board.Substring(board.IndexOf("board:", StringComparison.Ordinal))));
        C(!lines.Any(l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && (l.Contains("napis drży") || l.Contains("zamknięte na kłódkę"))), "G2 prośba gry bez „napis drży” i bez kłódki");
        C(lines.Any(l => l.Contains(" STAY gałąź")), "G2 gałąź rozpoznana");
        C(lines.Any(l => l.Contains(" WEIGHT-HEARD stay_change:")), "G2 kluczowa chwila przemiany wybrzmiała");
        int stayAt = Array.FindIndex(lines, l => l.Contains(" STAY gałąź"));
        C(stayAt >= 0 && !lines.Skip(stayAt).Any(l => (l.Contains(" BEAT black_end:") || l.Contains(" BEAT dark:") || (l.Contains(" SAY ") && l.Contains("ciemnoś"))) && !l.Contains("TEST-")), "G2 po wyborze bez „Obraz gaśnie.” i bez ciemności");
        C(lines.Any(l => l.Contains(" MINIGAME start: fragment")), "G2 moduł fragmentu aktywny");
        C(lines.Any(l => l.Contains(" FRAG-MARCH start")), "G2 marsz we fragmencie ruszył");
        var sit = lines.FirstOrDefault(l => l.Contains(" FRAG-SIT "));
        C(sit != null, "G2 gra posadziła postać: " + (sit == null ? "brak" : sit.Substring(sit.IndexOf("FRAG-SIT", StringComparison.Ordinal))));
        foreach (var id in new[] { "fr_intro", "fr_phone", "fr_finish" })
            C(lines.Any(l => l.Contains(" WEIGHT-HEARD " + id + ":")), $"G2 zdanie wagi {id} wybrzmiało");
        int goMenu = Array.FindIndex(lines, l => l.Contains(" SCENE [") && l.Contains("SceneLoading") || l.Contains(" SCENE [1]"));
        C(lines.Any(l => l.Contains(" TEST-MENU menu główne po powrocie")), "G2 menu po powrocie: " + (lines.FirstOrDefault(l => l.Contains(" TEST-MENU menu główne po powrocie")) is string m ? m.Substring(m.IndexOf("pozycji", StringComparison.Ordinal)) : "brak"));
        C(lines.Any(l => l.Contains(" MENU-TOP F1")), "G2 F1 w menu: zdanie o nowej pozycji");
        C(!lines.Any(l => l.Contains(" MENU-ENDING ")), "G2 bez menu po zakończeniu domyślnym (MENU-ENDING)");
        int afkMax = 0;
        foreach (var l in lines.Where(l => l.Contains(" FRAG-AFK ")))
        {
            var mm = Regex.Match(l, @"timeAFK (-?\d+)");
            if (mm.Success && int.TryParse(mm.Groups[1].Value, out int v)) afkMax = Math.Max(afkMax, v);
        }
        ModLog.Line("TEST-INFO", $"G2 FRAG-AFK: największy licznik bezczynności {afkMax} s");
    }
}
#endif
