#if FULL
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location19;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location19Solver
{
    private static readonly PlanRunner R = new("scena 21");
    private static bool _built;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static Location19Profile P => SceneProfiles.Current as Location19Profile;

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        R.Tick();
    }

    public static void DumpState()
    {
        var p = P;
        R.DumpState(p == null ? null : $"krok {p.Step}, rozmowa {p.Talking}, symulacja {p.Simulation}; minigra {p.Glitch.CurrentGame} ({p.Glitch.PhaseName}), gotowe {p.Glitch.Ready(1)}/{p.Glitch.Ready(2)}/{p.Glitch.Ready(3)}");
    }

    private static bool _always, _series;

    private static void Build()
    {
        R.Clear();
        _always = FullPlayAutopilot.Variant("zagadki-zawsze");
        _series = FullPlayAutopilot.Variant("seria4");
        Location19Glitch.TestAlways = _always;
        Location19Glitch.TestSeries4 = _series ? 5 : 0;
        Log("TEST-STEP", $"scena 21: warianty: zagadki zawsze {_always}, seria strzelanki {_series}");
        Log("TEST-STEP", $"scena 21: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : SceneKind.FromPreviousScene ? "łańcuch Single" : "menu")}");
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.Sleep(20f));
        R.Add(R.Do("F1 w powitaniu", () => R.Press(Keys.Info1, "F1 w powitaniu")));
        R.AddCritical(R.WaitFor("krok 2 (cel: opuść dom)", () => P != null && P.Step >= 2, 360f));
        R.Add(R.WaitWalk(90f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("sypialnia, krok 2"));
        R.Add(R.Pass("Drzwi do salonu", wait: 20f));
        R.Add(R.Go("Drzwi wejściowe", soft: true, wait: 15f));
        R.AddCritical(R.Use("Drzwi wejściowe", 20f));
        R.Add(R.KeyHintE("Zamknij", 60f));
        R.AddCritical(R.WaitFor("krok 3 (cel: rozejrzyj się)", () => P != null && P.Step >= 3, 150f));
        R.Add(R.WaitWalk(60f));
        R.Add(R.TargetsReport("salon, krok 3"));
        if (FullPlayAutopilot.Variant("o19f"))
        {
            R.AddCritical(CarrotSeries());
            R.Add(R.Do("koniec wariantu o19f", () => FullPlayAutopilot.Done("o19f: rzecz w kuchni przez wszystkie miejsca")));
            return;
        }
        if (!_always) R.Add(Refusal());
        R.Add(R.WaitWalk(30f));
        R.Add(R.Pass("Drzwi do kuchni", wait: 20f));
        R.Add(R.Go("Kula błędu", soft: true, wait: 15f));
        R.AddCritical(Gaze(1));
        R.AddCritical(R.WaitFor("cel 3 (kula do użycia)", () => P != null && P.Lines.Contains(89), 150f));
        R.Add(R.WaitWalk(60f));
        R.AddCritical(UseSphere(1));
        R.AddCritical(_always ? Minigame(1) : MinigameAsPlayer(1));
        R.AddCritical(R.WaitFor("GLITCH-READY 1", () => P != null && P.Glitch.Ready(1), 60f));
        R.AddCritical(R.WaitFor("krok 4 (kąpiel)", () => P != null && P.Step >= 4, 60f));
        R.Add(R.WaitWalk(40f));
        R.Add(R.TargetsReport("kuchnia po błędzie 1"));
        R.Add(R.Pass("Drzwi do salonu", wait: 20f));
        R.Add(R.Pass("Drzwi do sypialni", wait: 20f));
        R.Add(R.Pass("Drzwi do łazienki", wait: 20f));
        R.Add(R.WaitFor("gracz w łazience według gry", () => { try { return P?.Loc != null && P.Loc.playerInToilet; } catch { return false; } }, 15f, soft: true));
        R.Add(R.Sleep(8f));
        R.Add(R.Pass("Drzwi do sypialni", wait: 20f));
        R.Add(R.WaitFor("zdanie o dalszej drodze z łazienki", () => SceneBeats.HasFired("l19.leave_bath"), 20f, soft: true));
        R.Add(R.WaitQuiet(6f));
        R.Add(R.Go(Strings.T("way.name"), soft: true, wait: 15f));
        R.AddCritical(R.WaitFor("rozmowa po kąpieli: kula 2", () => P != null && P.Lines.Contains(129), 240f));
        R.Add(R.WaitWalk(60f));
        R.Add(R.Pass("Drzwi do łazienki", wait: 20f));
        R.AddCritical(UseSphere(2));
        R.AddCritical(_always ? Minigame(2) : MinigameAsPlayer(2));
        R.AddCritical(R.WaitFor("GLITCH-READY 2", () => P != null && P.Glitch.Ready(2), 60f));
        R.AddCritical(R.WaitFor("krok 5 (stolik)", () => P != null && P.Step >= 5, 60f));
        R.Add(R.WaitWalk(40f));
        R.Add(R.Pass("Drzwi do sypialni", wait: 20f));
        R.Add(R.Pass("Drzwi do salonu", wait: 20f));
        R.Add(R.Pass("Drzwi do kuchni", wait: 20f));
        R.Add(R.Go("Stół z książkami w kuchni", soft: true, wait: 20f));
        R.AddCritical(R.Use("Stół z książkami w kuchni", 30f));
        R.AddCritical(R.WaitFor("rozmowa pod stołem: kula 3", () => P != null && P.Lines.Contains(165), 240f));
        R.Add(R.WaitWalk(60f));
        R.Add(R.Pass("Drzwi do salonu", wait: 20f));
        R.AddCritical(UseSphere(3));
        R.AddCritical(_always ? Minigame(3) : MinigameAsPlayer(3));
        R.AddCritical(R.WaitFor("GLITCH-READY 3", () => P != null && P.Glitch.Ready(3), 60f));
        R.AddCritical(R.WaitFor("krok 6 (postać z kataną)", () => P != null && P.Step >= 6, 90f));
        R.Add(R.WaitWalk(60f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("salon, krok 6"));
        R.Add(GoGirl("krok 6"));
        R.AddCritical(Looks("krok 6", () => P != null && P.Lines.Contains(176), 180f));
        R.AddCritical(R.WaitFor("kula 4 czynna ([200])", () => P != null && P.Lines.Contains(200), 150f));
        R.Add(R.WaitWalk(60f));
        R.Add(R.Pass("Drzwi do sypialni", wait: 20f));
        R.Add(R.WaitQuiet(25f));
        R.AddCritical(UseSphere(4));
        R.AddCritical(Shooter());
        R.AddCritical(R.WaitFor("GLITCH-READY 4", () => P != null && P.Glitch.Ready(4), 60f));
        R.AddCritical(R.WaitFor("krok 7 (pompki)", () => P != null && P.Step >= 7, 60f));
        R.Add(R.WaitWalk(60f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("sypialnia, krok 7"));
        if (!_always) R.Add(DoorWhileLook());
        R.Add(GoGirl("krok 7"));
        R.AddCritical(Looks("krok 7", () => P != null && P.Lines.Contains(240), 240f));
        R.Add(R.WaitWalk(60f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.Pass("Drzwi do salonu", wait: 20f));
        R.Add(R.Go("Drzwi wejściowe", soft: true, wait: 20f));
        R.AddCritical(UseFree("Drzwi wejściowe"));
        R.AddCritical(R.WaitFor("krok 8 (zakończenie sceny)", () => P != null && P.Step >= 8, 30f));
        if (!_always) R.Add(KeyDuringFall());
        R.AddCritical(R.WaitFor("zakończenie sceny: wyjście czynne", () => P != null && P.ExitReady, 360f));
        R.Add(R.WaitWalk(30f));
        R.Add(R.WaitQuiet(20f));
        R.AddCritical(ExitEnter());
        R.Add(R.WaitFor("scena 22 (łańcuch)", () => SceneKind.BuildIndex == SceneKind.FifteenthLocationIndex, 40f));
    }

    private static PlanRunner.Step DoorWhileLook()
    {
        int stage = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = "krok 7: przejście przez zamknięte drzwi, gdy gra czeka na spojrzenie",
            Timeout = 60f,
            Soft = true,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                var p = P;
                if (p == null || Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                if (stage == 0)
                {
                    if (p.ArmedLook() == null || GameplayGate.Mode != GameplayMode.Walk || Dialogue3DReader.LastAt > Now - 4f) return PlanRunner.St.Running;
                    Targets.RefreshNow();
                    var door = Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Door && t.Name != null && t.Name.Contains("salonu"));
                    if (door == null) return Now - at > 30f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                    WalkNav.Select(door);
                    R.Press(Keys.Use, $"przejście: {door.Name} (gra czeka na spojrzenie)", KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return PlanRunner.St.Running;
                }
                if (Locomotion.Active || Now - at < 3f) return PlanRunner.St.Running;
                Log("TEST-STEP", $"przejście przez zamknięte drzwi w kroku 7: {Locomotion.LastResult}");
                return PlanRunner.St.Done;
            },
        };
    }

    private static PlanRunner.Step KeyDuringFall()
    {
        int stage = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = "klawisz w trakcie zdania upadku",
            Timeout = 300f,
            Soft = true,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                if (Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                if (stage == 0)
                {
                    if (!Story.SceneBeats.HasFired("l19.fall")) return PlanRunner.St.Running;
                    stage = 1; at = Now;
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    bool sounding = Speech.Sounding().Any(s => s.Text != null && s.Text.Contains("osuwa się na podłogę") && s.Left > 1.5);
                    if (!sounding) { if (Now - at > 12f) { Log("TEST-STEP", "zdanie upadku nie brzmiało w 12 s (poza kadrem albo już wybrzmiało); bez klawisza"); return PlanRunner.St.Done; } return PlanRunner.St.Running; }
                    R.Press(Keys.ItemRead, "Home w trakcie zdania upadku");
                    Log("TEST-STEP", "Home w trakcie zdania wagi upadku (zakończenie sceny)");
                    stage = 2; at = Now;
                    return PlanRunner.St.Running;
                }
                return PlanRunner.St.Done;
            },
        };
    }

    private static PlanRunner.Step ExitEnter()
    {
        var fallback = UseFree("Drzwi wejściowe");
        int stage = 0, clicks = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = "wyjście: Enter na celu zaznaczonym przez mod",
            Timeout = 150f,
            Init = () => { stage = 0; at = Now; fallback.Init?.Invoke(); },
            Run = () =>
            {
                var p = P;
                if (p == null || Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                if (stage == 0)
                {
                    if (p.Talking || GameplayGate.Mode != GameplayMode.Walk || Now - at < 1f) return PlanRunner.St.Running;
                    var sel = WalkNav.Selected;
                    bool exitSel = sel != null && sel.Path != null && sel.Path.EndsWith("Interactive ExitLocation", StringComparison.Ordinal);
                    Log("TEST-STEP", $"wyjście: zaznaczony cel {(sel == null ? "brak" : sel.Name)}{(exitSel ? " (drzwi wejściowe zaznaczył mod)" : " (nie drzwi wejściowe; test wybierze je sam)")}");
                    if (!exitSel) { stage = 9; return PlanRunner.St.Running; }
                    clicks = Interact.Clicks;
                    R.Press(Keys.Use, "Enter na zaznaczonym celu (wyjście)");
                    stage = 1; at = Now;
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    if (Interact.Clicks > clicks || SceneKind.BuildIndex == SceneKind.FifteenthLocationIndex) return PlanRunner.St.Done;
                    if (Now - at > 6f) { stage = 9; return PlanRunner.St.Running; }
                    return PlanRunner.St.Running;
                }
                return fallback.Run();
            },
        };
    }

    private static PlanRunner.Step UseFree(string want)
    {
        int tries = 0, clicks = 0, stage = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = $"użyj, gdy postać nie mówi: {want}",
            Timeout = 150f,
            Init = () => { tries = 0; stage = 0; at = Now; },
            Run = () =>
            {
                var p = P;
                if (p == null || Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                if (stage == 1)
                {
                    if (Interact.Clicks > clicks) { Log("TEST-STEP", $"użyte: {want} (próba {tries})"); return PlanRunner.St.Done; }
                    if (Interact.Busy || Locomotion.Active || Now - at < 2f) return PlanRunner.St.Running;
                    stage = 0; at = Now;
                    return PlanRunner.St.Running;
                }
                if (p.Talking || GameplayGate.Mode != GameplayMode.Walk || Now - at < 1f) return PlanRunner.St.Running;
                if (tries >= 8) return PlanRunner.St.Failed;
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => PlanRunner.Match(x, want));
                if (t == null) return Now - at > 30f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                WalkNav.Select(t);
                clicks = Interact.Clicks;
                tries++;
                R.Press(Keys.Use, $"Enter: {want} (próba {tries})");
                stage = 1; at = Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step GoGirl(string when)
    {
        int stage = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = $"marsz do postaci ({when})",
            Timeout = 60f,
            Soft = true,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                if (Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                if (stage == 0)
                {
                    if (GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                    Targets.RefreshNow();
                    var girl = Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Character);
                    if (girl == null) return Now - at > 30f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                    WalkNav.Select(girl);
                    R.Press(Keys.ItemRead, $"marsz do postaci ({when})", KeyCode.LeftShift);
                    stage = 1; at = Now;
                    return PlanRunner.St.Running;
                }
                if (Locomotion.Active || Now - at < 0.6f) return PlanRunner.St.Running;
                Log("TEST-STEP", $"marsz do postaci ({when}): {Locomotion.LastResult}");
                return PlanRunner.St.Done;
            },
        };
    }

    private static PlanRunner.Step Looks(string when, Func<bool> done, float timeout)
    {
        int presses = 0;
        float at = 0f, armedAt = -1f, noneSince = -1f;
        string armed = null;
        bool retried = false;
        return new PlanRunner.Step
        {
            Name = $"spojrzenia na postać ({when})",
            Timeout = timeout,
            Init = () => { presses = 0; at = Now; armedAt = -1f; armed = null; noneSince = Now; retried = false; },
            Run = () =>
            {
                var p = P;
                if (p == null) return PlanRunner.St.Running;
                if (done()) { Log("TEST-STEP", $"spojrzenia ({when}): gra poszła dalej po {presses} naciśnięciach G"); return PlanRunner.St.Done; }
                if (Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                var look = p.ArmedLook();
                if (look?.Name != armed) { armed = look?.Name; armedAt = Now; }
                if (look == null)
                {
                    if (p.Step == 6 && !p.Lines.Contains(173) && !retried && Now - noneSince > 20f && GameplayGate.Mode == GameplayMode.Walk && !Locomotion.Active)
                    {
                        retried = true;
                        Targets.RefreshNow();
                        var g0 = Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Character);
                        if (g0 != null) { WalkNav.Select(g0); R.Press(Keys.ItemRead, $"marsz do postaci jeszcze raz ({when}): nic nie czeka na spojrzenie", KeyCode.LeftShift); }
                    }
                    return PlanRunner.St.Running;
                }
                noneSince = Now;
                if (Now - armedAt < 2.5f || Now - at < 4f) return PlanRunner.St.Running;
                if (!_always && look.Value.Name == "TriggerLook Click" && !Story.SceneBeats.HasFired("l19.look." + look.Value.Name) && Now - armedAt < 20f) return PlanRunner.St.Running;
                if (!GameplayGate.CanTurnView(out _) || !GameplayGate.InWalkFamily) return PlanRunner.St.Running;
                if (presses >= 14) return PlanRunner.St.Failed;
                Targets.RefreshNow();
                var girl = Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Character);
                if (girl == null) return PlanRunner.St.Running;
                WalkNav.Select(girl);
                R.Press(Keys.RemoteUse, $"G na postaci ({when}, bryła {look.Value.Name})");
                presses++;
                at = Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step Shooter()
    {
        int stage = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = "strzelanka: gest, automat" + (FullPlayAutopilot.Variant("seria4") ? ", seria pięciu wygranych, celowa porażka, powrót" : string.Empty),
            Timeout = 420f,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                var p = P;
                if (p == null || Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                var g = p.Glitch;
                if (g.Ready(4) || (stage >= 6 && g.PhaseName == "koniec")) { Log("TEST-STEP", $"strzelanka: wygrana według gry (etap testu {stage}); porażek {g.Deaths4}, wygranych serii {g.SeriesWins4}, strzałów automatu {g.AutoShots4}"); return PlanRunner.St.Done; }
                if (!MinigameHost.Owns) return Now - at > 30f && stage == 0 ? PlanRunner.St.Failed : PlanRunner.St.Running;
                string phase = g.PhaseName;
                switch (stage)
                {
                    case 0:
                        if (phase != "gest" || Now - at < 2.5f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, "strzelanka: Enter (gest)");
                        stage = 1; at = Now;
                        return PlanRunner.St.Running;
                    case 1:
                        if (phase == "gest") { if (Now - at > 6f) { at = Now; R.Press(Keys.Use, "strzelanka: Enter (gest, jeszcze raz)"); } return PlanRunner.St.Running; }
                        if (phase != "gra") return PlanRunner.St.Running;
                        stage = _series ? 2 : 6; at = Now;
                        return PlanRunner.St.Running;
                    case 2:
                        if (g.SeriesWins4 < 5) return PlanRunner.St.Running;
                        Log("TEST-STEP", $"strzelanka: pięć wygranych pod rząd w serii; porażek {g.Deaths4}");
                        stage = 3; at = Now;
                        return PlanRunner.St.Running;
                    case 3:
                        if (Now - at < 3f) return PlanRunner.St.Running;
                        R.Press(Keys.ItemRead, "strzelanka: Shift z Home (zatrzymanie automatu)", KeyCode.LeftShift);
                        stage = 4; at = Now;
                        return PlanRunner.St.Running;
                    case 4:
                        if (Now - at < 1f) return PlanRunner.St.Running;
                        if (g.Shooter4On) { Log("TEST-STEP-FAIL", "strzelanka: Shift z Home nie zatrzymał automatu"); return PlanRunner.St.Failed; }
                        g.TestKill4 = true;
                        Log("TEST-STEP", $"strzelanka: celowa porażka (automat zatrzymany, ręka w tor lecącego pocisku); porażek przed {g.Deaths4}");
                        stage = 5; at = Now;
                        return PlanRunner.St.Running;
                    case 5:
                        if (g.Deaths4 < 1) return Now - at > 45f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                        if (Now - at < 1.5f) return PlanRunner.St.Running;
                        R.Press(Keys.ItemRead, "strzelanka: Shift z Home (wznowienie automatu)", KeyCode.LeftShift);
                        Log("TEST-STEP", "strzelanka: po celowej porażce automat wznowiony");
                        stage = 6; at = Now;
                        return PlanRunner.St.Running;
                    default:
                        return Now - at > 150f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                }
            },
        };
    }


    private static void CarrotRes(bool ok, string what) => Log("TEST-CARROT-RESULT", (ok ? "ok   " : "FAIL ") + what);

    private static readonly string[] HouseOrder = { "łazienka", "sypialnia", "salon", "kuchnia" };

    private static string NextRoomToward(string from, string to)
    {
        int a = Array.IndexOf(HouseOrder, from), b = Array.IndexOf(HouseOrder, to);
        if (a < 0 || b < 0 || a == b) return null;
        return HouseOrder[a + Math.Sign(b - a)];
    }

    private static PlanRunner.Step CarrotSeries()
    {
        float at = 0f, lastMoveAt = 0f;
        int lastMoves = 0, presses = 0, tries = 0;
        var seen = new HashSet<int>();
        return new PlanRunner.Step
        {
            Name = "o19f: rzecz w kuchni przez wszystkie miejsca",
            Timeout = 360f,
            Init = () => { at = Now; lastMoveAt = Now; lastMoves = P?.CarrotMoves ?? 0; presses = 0; tries = 0; seen.Clear(); },
            Run = () =>
            {
                var p = P;
                if (p == null) return PlanRunner.St.Running;
                if (p.CarrotMoves != lastMoves)
                {
                    lastMoves = p.CarrotMoves;
                    lastMoveAt = Now;
                    tries = 0;
                    Log("TEST-CARROT", $"przeniesienie {lastMoves}: miejsce {p.CarrotIndex + 1} z {p.CarrotCount} według gry");
                    at = Now + 2f;
                }
                if (p.CarrotCompleted)
                {
                    CarrotRes(seen.Count >= p.CarrotCount, $"cel na liście z numerem miejsca równym grze na każdym miejscu ({seen.Count} z {p.CarrotCount})");
                    CarrotRes(SceneBeats.HasFired("l19.carrot_done"), "zdanie o obejściu wszystkich miejsc");
                    Log("TEST-CARROT", $"obeszła wszystkie miejsca: przeniesień {p.CarrotMoves}, naciśnięć Shift z Enterem {presses}");
                    return PlanRunner.St.Done;
                }
                if (Now < at || Locomotion.Active || Keys.SyntheticPending > 0 || GameplayGate.Mode != GameplayMode.Walk || p.Talking) return PlanRunner.St.Running;
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => x.Key == "l19:carrot");
                if (t == null)
                {
                    string next = NextRoomToward(Targets.PlayerRoom, p.CarrotRoom);
                    if (next != null)
                    {
                        string doorName = Strings.T("walk.door_to", HouseCommon.Room(next)?.Genitive ?? next);
                        string here = Targets.PlayerRoom;
                        var door = Targets.All.FirstOrDefault(x => x.Kind == TargetKind.Door && x.Door != null && ((x.Door.RoomA == here && x.Door.RoomB == next) || (x.Door.RoomB == here && x.Door.RoomA == next)));
                        if (door != null)
                        {
                            if (WalkNav.Selected != door) { WalkNav.Select(door); return PlanRunner.St.Running; }
                            R.Press(Keys.Use, $"przejście: {doorName} (rzecz w pokoju {p.CarrotRoom})", KeyCode.LeftShift);
                            at = Now + 2f;
                            return PlanRunner.St.Running;
                        }
                    }
                    if (Now - lastMoveAt > 45f) { CarrotRes(false, $"brak celu na liście przez 45 s (miejsce {p.CarrotIndex + 1}, pokój rzeczy {p.CarrotRoom ?? "-"}, gracza {Targets.PlayerRoom ?? "-"})"); return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                string want = Location19Strings.F("t.carrot_n", p.CarrotIndex + 1, p.CarrotCount);
                if (TestText.Same(t.Name, want)) seen.Add(p.CarrotIndex);
                else if (tries == 0) Log("TEST-CARROT", $"nazwa celu „{t.Name}”, oczekiwana „{want}”");
                if (WalkNav.Selected != t) { WalkNav.Select(t); return PlanRunner.St.Running; }
                if (!p.CarrotArmed)
                {
                    if (Now - lastMoveAt > 60f) { CarrotRes(false, $"bryła spojrzenia gry nieczynna przez 60 s (miejsce {p.CarrotIndex + 1})"); return PlanRunner.St.Failed; }
                    return PlanRunner.St.Running;
                }
                if (tries >= 3) { CarrotRes(false, $"trzy próby bez przeniesienia (miejsce {p.CarrotIndex + 1})"); return PlanRunner.St.Failed; }
                tries++;
                presses++;
                R.Press(Keys.Use, $"Shift z Enterem na rzeczy w kuchni (miejsce {p.CarrotIndex + 1}, próba {tries})", KeyCode.LeftShift);
                at = Now + 7f;
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step Refusal()
    {
        int stage = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = "Enter w czasie mowy postaci",
            Timeout = 90f,
            Soft = true,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                var p = P;
                if (p == null) return PlanRunner.St.Running;
                if (Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                switch (stage)
                {
                    case 0:
                    {
                        Targets.RefreshNow();
                        var girl = Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Character);
                        if (girl == null) return Now - at > 20f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                        if (GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                        WalkNav.Select(girl);
                        R.Press(Keys.ItemRead, "marsz do postaci", KeyCode.LeftShift);
                        stage = 1; at = Now;
                        return PlanRunner.St.Running;
                    }
                    case 1:
                        if (Locomotion.Active || Now - at < 0.6f) return PlanRunner.St.Running;
                        stage = 2; at = Now;
                        return PlanRunner.St.Running;
                    case 2:
                    {
                        Targets.RefreshNow();
                        if (!p.Talking) return Now - at > 70f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                        var frozen = Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Interactive && !t.Usable);
                        if (frozen == null) return Now - at > 70f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                        WalkNav.Select(frozen);
                        R.Press(Keys.Use, "Enter w czasie mowy postaci: " + frozen.Name);
                        Log("TEST-STEP", $"Enter w czasie mowy postaci na: {frozen.Name}");
                        stage = 3; at = Now;
                        return PlanRunner.St.Running;
                    }
                    default:
                        return Now - at > 1.2f ? PlanRunner.St.Done : PlanRunner.St.Running;
                }
            },
        };
    }

    private static PlanRunner.Step Gaze(int n)
    {
        int stage = 0, presses = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = $"G na kuli błędu {n} (spojrzenie)",
            Timeout = 90f,
            Init = () => { stage = 0; presses = 0; at = Now; },
            Run = () =>
            {
                var p = P;
                if (p == null) return PlanRunner.St.Running;
                if (p.Lines.Contains(77) || !p.LookGlitchPending(n)) { Log("TEST-STEP", $"spojrzenie na kulę {n}: gra zareagowała po {presses} naciśnięciach G"); return PlanRunner.St.Done; }
                if (Keys.SyntheticPending > 0 || Now - at < 4f) return PlanRunner.St.Running;
                if (GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => x.Key == "l19:sphere:" + n);
                if (t == null) return PlanRunner.St.Running;
                if (presses >= 6) return PlanRunner.St.Failed;
                WalkNav.Select(t);
                R.Press(Keys.RemoteUse, $"G na kuli błędu {n}");
                presses++;
                at = Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static Target SphereTarget(int n)
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Interactive && t.Usable && t.Path != null && t.Path.Contains("GlitchGame " + n + "/", StringComparison.Ordinal));
    }

    private static PlanRunner.Step UseSphere(int n)
    {
        int stage = 0, clicks = 0;
        float at = 0f, start = 0f;
        return new PlanRunner.Step
        {
            Name = $"kula błędu {n}: dojście i Enter",
            Timeout = 120f,
            Init = () => { stage = 0; start = at = Now; },
            Run = () =>
            {
                var p = P;
                if (p == null || Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                if (p.Glitch.Active) { Log("TEST-STEP", $"kula {n}: minigra ruszyła"); return PlanRunner.St.Done; }
                switch (stage)
                {
                    case 0:
                    {
                        var t = SphereTarget(n);
                        if (t == null) return Now - start > 60f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                        if (GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                        WalkNav.Select(t);
                        float d = t.FlatDistance(WorldRefs.FeetOrZero);
                        if (d > 0.9f) { R.Press(Keys.ItemRead, $"marsz do kuli {n} ({d:F1} m)", KeyCode.LeftShift); stage = 1; }
                        else stage = 2;
                        at = Now;
                        return PlanRunner.St.Running;
                    }
                    case 1:
                        if (Locomotion.Active || Now - at < 0.6f) return PlanRunner.St.Running;
                        Log("TEST-STEP", $"marsz do kuli {n}: {Locomotion.LastResult}");
                        stage = 2; at = Now;
                        return PlanRunner.St.Running;
                    case 2:
                    {
                        var t = SphereTarget(n);
                        if (t == null) return PlanRunner.St.Running;
                        WalkNav.Select(t);
                        clicks = Interact.Clicks;
                        R.Press(Keys.Use, $"Enter na kuli {n}");
                        stage = 3; at = Now;
                        return PlanRunner.St.Running;
                    }
                    case 3:
                        if (Interact.Clicks > clicks) { stage = 5; at = Now; return PlanRunner.St.Running; }
                        if (Interact.Busy || Now - at < 2f) return PlanRunner.St.Running;
                        R.Press(Keys.RemoteUse, $"G na kuli {n} (Enter nie użył)");
                        stage = 4; at = Now;
                        return PlanRunner.St.Running;
                    case 4:
                        if (Interact.Clicks > clicks) { stage = 5; at = Now; return PlanRunner.St.Running; }
                        return Now - at > 4f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                    default:
                        return Now - at > 15f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                }
            },
        };
    }

    private static PlanRunner.Step MinigameAsPlayer(int n)
    {
        int stage = 0, moves = 0, shotsAt = 0, swaps = 0, presses = 0;
        float at = 0f, start = 0f;
        (int P, int J)? want = null;
        return new PlanRunner.Step
        {
            Name = $"minigra {n} jak gracz",
            Timeout = 300f,
            Init = () => { stage = 0; at = start = Now; moves = swaps = presses = 0; want = null; },
            Run = () =>
            {
                var p = P;
                if (p == null || Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                var g = p.Glitch;
                if (g.Ready(n) || (stage >= 3 && g.PhaseName == "koniec")) { Log("TEST-STEP", $"minigra {n}: wygrana według gry (etap testu {stage}, ruchów {moves}, zamian {swaps})"); return PlanRunner.St.Done; }
                if (!MinigameHost.Owns) return Now - at > 30f && stage == 0 ? PlanRunner.St.Failed : PlanRunner.St.Running;
                string phase = g.PhaseName;
                switch (stage)
                {
                    case 0:
                        if (phase != "gest" || Now - at < 2.5f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, $"minigra {n}: Enter (gest)");
                        stage = 1; at = Now;
                        return PlanRunner.St.Running;
                    case 1:
                        if (phase == "gest") { if (Now - at > 6f) { at = Now; R.Press(Keys.Use, $"minigra {n}: Enter (gest, jeszcze raz)"); } return PlanRunner.St.Running; }
                        if (phase != "gra") return PlanRunner.St.Running;
                        stage = n == 1 ? 10 : n == 2 ? 20 : 30; at = Now;
                        return PlanRunner.St.Running;
                    case 10:
                        if (Now - at < 3f) return PlanRunner.St.Running;
                        R.Press(Keys.Info1, "minigra 1: F1 trzy sekundy po wejściu (w trakcie zdania wagi)");
                        stage = 11; at = Now;
                        return PlanRunner.St.Running;
                    case 11:
                        if (Now - at < 1.5f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, "minigra 1: Enter (wzięcie punktu 1)");
                        stage = 12; at = Now;
                        return PlanRunner.St.Running;
                    case 12:
                        if (g.TestHeldPoint < 0) { if (Now - at > 8f) { Log("TEST-STEP", "minigra 1: punkt nie trafił do ręki w 8 s; automat"); stage = 90; at = Now; } return PlanRunner.St.Running; }
                        shotsAt = g.TestShots;
                        stage = 13; at = Now;
                        return PlanRunner.St.Running;
                    case 13:
                        if (Now - at < (moves % 2 == 0 ? 1.5f : 2.5f)) return PlanRunner.St.Running;
                        if (moves >= 6)
                        {
                            stage = 14; at = Now;
                            return PlanRunner.St.Running;
                        }
                        if (moves % 2 == 1) R.Press(KeyCode.UpArrow, $"minigra 1: strzałka w górę z Shiftem ({moves + 1})", KeyCode.LeftShift);
                        else R.Press(KeyCode.UpArrow, $"minigra 1: strzałka w górę ({moves + 1})");
                        moves++; at = Now;
                        return PlanRunner.St.Running;
                    case 14:
                        if (g.TestShots <= shotsAt + 1 && Now - at < 8f) return PlanRunner.St.Running;
                        Log("TEST-STEP", $"minigra 1: gra ręczna, ruchów {moves}, strzałów od wzięcia punktu {g.TestShots - shotsAt}");
                        stage = 90; at = Now;
                        return PlanRunner.St.Running;
                    case 20:
                        if (Now - at < 3f) return PlanRunner.St.Running;
                        if ((Story.SceneBeats.UnheardWeight() != null || Speech.ProtectedBusy()) && Now - at < 45f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, "minigra 2: Enter (wzięcie kuli)");
                        stage = 21; at = Now;
                        return PlanRunner.St.Running;
                    case 21:
                        if (!g.TestHeldSphere) { if (Now - at > 8f) { Log("TEST-STEP", "minigra 2: kula nie trafiła do ręki w 8 s; automat"); stage = 90; at = Now; } return PlanRunner.St.Running; }
                        stage = 22; at = Now;
                        return PlanRunner.St.Running;
                    case 22:
                    {
                        if (Now - at < 1.0f) return PlanRunner.St.Running;
                        var b = g.TestBallToNext();
                        if (b.InNext) { Log("TEST-STEP", FormattableString.Invariant($"minigra 2: kula w kręgu przycisku {b.Next + 1} po {moves} ruchach")); R.Press(Keys.Use, "minigra 2: Enter (położenie kuli)"); stage = 23; at = Now; return PlanRunner.St.Running; }
                        if (moves >= 30) { Log("TEST-STEP", "minigra 2: 30 ruchów bez kręgu następnego przycisku; automat"); R.Press(Keys.Use, "minigra 2: Enter (położenie kuli)"); stage = 90; at = Now; return PlanRunner.St.Running; }
                        bool xAxis = Mathf.Abs(b.Dx) > Mathf.Abs(b.Dz);
                        float v = xAxis ? b.Dx : b.Dz;
                        KeyCode k = xAxis ? (v > 0 ? KeyCode.RightArrow : KeyCode.LeftArrow) : (v > 0 ? KeyCode.UpArrow : KeyCode.DownArrow);
                        if (Mathf.Abs(v) > 0.12f) R.Press(k, $"minigra 2: Shift ze strzałką {k}", KeyCode.LeftShift);
                        else R.Press(k, $"minigra 2: strzałka {k}");
                        moves++; at = Now;
                        return PlanRunner.St.Running;
                    }
                    case 23:
                    {
                        if (Now - at < 1.5f) return PlanRunner.St.Running;
                        if (g.TestHeldSphere) { R.Press(Keys.Use, "minigra 2: Enter (położenie kuli, jeszcze raz)"); at = Now; return PlanRunner.St.Running; }
                        var b = g.TestBallToNext();
                        if (g.TestSel2 != b.Next) { if (++presses > 12) { stage = 90; at = Now; return PlanRunner.St.Running; } R.Press(Keys.ItemNext, "minigra 2: Page Down"); at = Now - 0.8f; return PlanRunner.St.Running; }
                        R.Press(Keys.Use, $"minigra 2: Enter (naciśnięcie przycisku {b.Next + 1})");
                        stage = 24; at = Now;
                        return PlanRunner.St.Running;
                    }
                    case 24:
                        if (Now - at < 2.5f) return PlanRunner.St.Running;
                        Log("TEST-STEP", $"minigra 2: po naciśnięciu linka przy przycisku {g.TestBallToNext().Hold + 1}");
                        stage = 90; at = Now;
                        return PlanRunner.St.Running;
                    case 30:
                        if (Now - at < 3f) return PlanRunner.St.Running;
                        if ((Story.SceneBeats.UnheardWeight() != null || Speech.ProtectedBusy()) && Now - at < 45f) return PlanRunner.St.Running;
                        stage = 31; at = Now;
                        return PlanRunner.St.Running;
                    case 31:
                        if (Now - at < 1.0f) return PlanRunner.St.Running;
                        if (g.TestSolved3) return PlanRunner.St.Running;
                        if (swaps >= 24) { Log("TEST-STEP", "minigra 3: 24 zamiany bez końca; automat"); stage = 90; at = Now; return PlanRunner.St.Running; }
                        R.Press(Keys.ItemNext, "minigra 3: Page Down (figura, która nie pasuje)");
                        stage = 32; at = Now;
                        return PlanRunner.St.Running;
                    case 32:
                        if (Now - at < 1.0f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, "minigra 3: Enter (wzięcie figury)");
                        stage = 33; at = Now;
                        return PlanRunner.St.Running;
                    case 33:
                        if (!g.TestHeldFigure) { if (Now - at > 6f) { stage = 31; at = Now; } return PlanRunner.St.Running; }
                        want = g.TestBadPlaceForHeld();
                        if (want == null) { Log("TEST-STEP", "minigra 3: brak miejsca do zamiany; automat"); stage = 90; at = Now; return PlanRunner.St.Running; }
                        stage = 34; at = Now;
                        return PlanRunner.St.Running;
                    case 34:
                    {
                        if (Now - at < 0.45f) return PlanRunner.St.Running;
                        var sel = g.TestSel3;
                        var w = want.Value;
                        if (sel.P != w.P) { R.Press(KeyCode.RightArrow, "minigra 3: strzałka w prawo (planeta)"); at = Now; return PlanRunner.St.Running; }
                        if (sel.J != w.J)
                        {
                            int up = ((w.J - sel.J) % 8 + 8) % 8;
                            if (up <= 4) R.Press(KeyCode.UpArrow, "minigra 3: strzałka w górę (miejsce)");
                            else R.Press(KeyCode.DownArrow, "minigra 3: strzałka w dół (miejsce)");
                            at = Now;
                            return PlanRunner.St.Running;
                        }
                        R.Press(Keys.Use, $"minigra 3: Enter (położenie na planecie {w.P}, miejsce {w.J + 1})");
                        swaps++;
                        stage = 35; at = Now;
                        return PlanRunner.St.Running;
                    }
                    case 35:
                        if (g.TestHeldFigure && Now - at < 6f) return PlanRunner.St.Running;
                        stage = 31; at = Now;
                        return PlanRunner.St.Running;
                    case 90:
                        if (Now - at < 1.5f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, $"minigra {n}: Shift z Enterem (pytanie o automat)", KeyCode.LeftShift);
                        stage = 91; at = Now;
                        return PlanRunner.St.Running;
                    case 91:
                        if (Now - at < 1.0f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, $"minigra {n}: Shift z Enterem (potwierdzenie)", KeyCode.LeftShift);
                        stage = 92; at = Now;
                        return PlanRunner.St.Running;
                    default:
                        return Now - at > 150f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                }
            },
        };
    }

    private static PlanRunner.Step Minigame(int n)
    {
        int stage = 0, shotsAt = 0;
        float at = 0f;
        bool sphereBefore = false;
        return new PlanRunner.Step
        {
            Name = $"minigra {n}: gest, ręcznie, automat",
            Timeout = 240f,
            Init = () => { stage = 0; at = Now; },
            Run = () =>
            {
                var p = P;
                if (p == null || Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                var g = p.Glitch;
                if (g.Ready(n) || (stage >= 3 && g.PhaseName == "koniec")) { Log("TEST-STEP", $"minigra {n}: wygrana według gry (etap testu {stage})"); return PlanRunner.St.Done; }
                if (!MinigameHost.Owns) return Now - at > 30f && stage == 0 ? PlanRunner.St.Failed : PlanRunner.St.Running;
                string phase = g.PhaseName;
                switch (stage)
                {
                    case 0:
                        if (phase != "gest") return PlanRunner.St.Running;
                        if (Now - at < 2.5f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, $"minigra {n}: Enter (gest)");
                        stage = 1; at = Now;
                        return PlanRunner.St.Running;
                    case 1:
                        if (phase == "gest") { if (Now - at > 6f) { at = Now; R.Press(Keys.Use, $"minigra {n}: Enter (gest, jeszcze raz)"); } return PlanRunner.St.Running; }
                        if (phase != "gra") return PlanRunner.St.Running;
                        stage = 2; at = Now;
                        return PlanRunner.St.Running;
                    case 2:
                        if (_always) { stage = 92; at = Now; Log("TEST-STEP", $"minigra {n}: automat „zawsze” (wariant testu)"); return PlanRunner.St.Running; }
                        if (Now - at < 3.5f) return PlanRunner.St.Running;
                        if ((Story.SceneBeats.UnheardWeight() != null || Speech.ProtectedBusy()) && Now - at < 60f) return PlanRunner.St.Running;
                        if (n == 3) R.Press(Keys.ItemNext, "minigra 3: Page Down (figura, która nie pasuje)");
                        else R.Press(Keys.Use, $"minigra {n}: Enter (wzięcie)");
                        stage = 10; at = Now;
                        return PlanRunner.St.Running;
                    case 10:
                        if (n == 3) { if (Now - at < 1.0f) return PlanRunner.St.Running; R.Press(Keys.Use, "minigra 3: Enter (wzięcie figury)"); stage = 30; at = Now; return PlanRunner.St.Running; }
                        if (n == 2) { if (g.TestHeldSphere) { stage = 20; at = Now; } else if (Now - at > 8f) { Log("TEST-STEP", "minigra 2: kula nie trafiła do ręki w 8 s; automat"); stage = 90; } return PlanRunner.St.Running; }
                        if (g.TestHeldPoint >= 0) { stage = 11; at = Now; return PlanRunner.St.Running; }
                        if (Now - at > 8f) { Log("TEST-STEP", "minigra 1: punkt nie trafił do ręki w 8 s; automat"); stage = 90; }
                        return PlanRunner.St.Running;
                    case 11:
                        if (Now - at < 1.2f) return PlanRunner.St.Running;
                        R.Press(KeyCode.UpArrow, "minigra 1: strzałka w górę (1)", KeyCode.LeftShift);
                        stage = 12; at = Now;
                        return PlanRunner.St.Running;
                    case 12:
                        if (Now - at < 1.2f) return PlanRunner.St.Running;
                        R.Press(KeyCode.UpArrow, "minigra 1: strzałka w górę (2)");
                        shotsAt = g.TestShots;
                        stage = 13; at = Now;
                        return PlanRunner.St.Running;
                    case 13:
                        if (g.TestShots <= shotsAt && Now - at < 8f) return PlanRunner.St.Running;
                        Log("TEST-STEP", $"minigra 1: strzałów od ruchu {g.TestShots - shotsAt}");
                        stage = 90; at = Now;
                        return PlanRunner.St.Running;
                    case 20:
                        if (Now - at < 1.0f) return PlanRunner.St.Running;
                        R.Press(KeyCode.UpArrow, "minigra 2: strzałka w górę");
                        stage = 21; at = Now;
                        return PlanRunner.St.Running;
                    case 21:
                        if (Now - at < 1.5f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, "minigra 2: Enter (położenie kuli)");
                        stage = 22; at = Now;
                        return PlanRunner.St.Running;
                    case 22:
                        if (Now - at < 1.5f) return PlanRunner.St.Running;
                        R.Press(Keys.ItemNext, "minigra 2: Page Down");
                        stage = 24; at = Now;
                        return PlanRunner.St.Running;
                    case 24:
                        if (Now - at < 1.0f) return PlanRunner.St.Running;
                        R.Press(Keys.ItemPrev, "minigra 2: Page Up (kula)");
                        stage = 25; at = Now;
                        return PlanRunner.St.Running;
                    case 25:
                        if (Now - at < 1.5f) return PlanRunner.St.Running;
                        sphereBefore = g.TestHeldSphere;
                        HandInputBridge.TestCtrl = true;
                        TestInput.Active = true;
                        TestInput.Tap("MouseClick", 0, 0);
                        Log("TEST-CTRL", $"lewy Ctrl testu i „MouseClick” na jedną klatkę (kula w ręce przed: {sphereBefore}); blokad przed: {HandInputBridge.CtrlBlocked}");
                        stage = 23; at = Now;
                        return PlanRunner.St.Running;
                    case 23:
                        if (Now - at < 0.6f) return PlanRunner.St.Running;
                        HandInputBridge.TestCtrl = false;
                        TestInput.Active = false;
                        Log("TEST-CTRL", $"po: kula w ręce {g.TestHeldSphere} (przed {sphereBefore}); blokad {HandInputBridge.CtrlBlocked}; {(g.TestHeldSphere == sphereBefore ? "bez zmiany stanu" : "STAN ZMIENIONY")}");
                        stage = 90; at = Now;
                        return PlanRunner.St.Running;
                    case 30:
                        if (!g.TestHeldFigure) { if (Now - at > 8f) { Log("TEST-STEP", "minigra 3: figura nie trafiła do ręki w 8 s; automat"); stage = 90; } return PlanRunner.St.Running; }
                        if (Now - at < 1.0f) return PlanRunner.St.Running;
                        if (!g.TestSelectBadPlace()) { Log("TEST-STEP", "minigra 3: brak miejsca do zamiany"); stage = 90; return PlanRunner.St.Running; }
                        stage = 31; at = Now;
                        return PlanRunner.St.Running;
                    case 31:
                        if (Now - at < 1.5f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, "minigra 3: Enter (położenie figury)");
                        stage = 32; at = Now;
                        return PlanRunner.St.Running;
                    case 32:
                        if (g.TestHeldFigure && Now - at < 8f) return PlanRunner.St.Running;
                        stage = 90; at = Now;
                        return PlanRunner.St.Running;
                    case 90:
                        if (Now - at < 1.5f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, $"minigra {n}: Shift z Enterem (pytanie o automat)", KeyCode.LeftShift);
                        stage = 91; at = Now;
                        return PlanRunner.St.Running;
                    case 91:
                        if (Now - at < 1.0f) return PlanRunner.St.Running;
                        R.Press(Keys.Use, $"minigra {n}: Shift z Enterem (potwierdzenie)", KeyCode.LeftShift);
                        stage = 92; at = Now;
                        return PlanRunner.St.Running;
                    default:
                        return Now - at > 150f ? PlanRunner.St.Failed : PlanRunner.St.Running;
                }
            },
        };
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        int index = SceneKind.FourteenthLocationIndex;
        var seg = Location7Solver.LocSegment(all, index);
        C(seg.Length > 0, $"S21 ENTRY [{index}]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost (Kontynuuj)")}");
        if (seg.Length == 0) return;
        bool Has(string s) => seg.Any(l => l.Contains(s));
        int Count(string s) => seg.Count(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }

        var steps = seg.Where(l => l.Contains(" L19-STEP ")).Select(l => Tail(l, "L19-STEP")).ToList();
        C(Enumerable.Range(2, 7).All(k => steps.Any(s => s.Contains("-> " + k))), $"S21 STEPS: {string.Join("; ", steps)}");
        bool always = FullPlayAutopilot.Variant("zagadki-zawsze");
        bool series = FullPlayAutopilot.Variant("seria4");
        var goals = seg.Where(l => l.Contains(" GOAL ") && Regex.IsMatch(l, @" GOAL [1234]: ")).Select(l => Tail(l, "GOAL")).ToList();
        C(goals.Count >= 4, $"S21 GOALS: {string.Join("; ", goals)}");
        int named = Array.FindIndex(seg, l => l.Contains(" DLG3D-LABEL ") && l.Contains("sceny 21 ma od teraz imię"));
        int introLine = Array.FindIndex(seg, l => l.Contains(" DLG3D ") && l.Contains("indexString 43 "));
        bool descBefore = seg.Take(introLine < 0 ? seg.Length : introLine).Any(l => l.Contains(" DLG3D ") && l.Contains("motyw 12 ") && l.Contains("Dziewczyna przy komputerze:"));
        bool descAfter = named >= 0 && seg.Skip(named + 1).Any(l => l.Contains(" DLG3D ") && l.Contains("motyw 12 ") && l.Contains("Dziewczyna przy komputerze:"));
        C(descBefore && named >= 0 && !descAfter, $"S21 LABEL: opisowa przed przedstawieniem {descBefore}, imię od wiersza {named}, opisowa po imieniu {descAfter}");
        int dots = seg.Count(l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && (Regex.IsMatch(l, @"\] \+? ?(\(powtórka\) )?\.\.\.$") || Regex.IsMatch(l, @": \.\.\.$") || l.Contains("„...”")));
        C(dots == 0, $"S21 DOTS: zdań z samymi trzema kropkami {dots}");
        int kicks = Enumerable.Range(1, 4).Count(n => Has($" KICK {n}: kickCan fałsz po geście"));
        C(kicks == 4, $"S21 KICK: gestów z wejściem do gry {kicks} z 4; {string.Join("; ", seg.Where(l => l.Contains(" KICK ") && l.Contains("Enter")).Select(l => Tail(l, "KICK")).Take(8))}");
        var ready = seg.Where(l => l.Contains(" GLITCH-READY ")).Select(l => Tail(l, "GLITCH-READY")).ToList();
        C(Enumerable.Range(1, 4).All(n => ready.Any(r => r.StartsWith($"GLITCH-READY {n}:", StringComparison.Ordinal))), $"S21 READY: {string.Join("; ", ready)}");
        bool m1 = Has(" GAME1 ") && seg.Any(l => l.Contains(" GAME1 ") && l.Contains("strzałka: punkt"));
        bool m2 = seg.Any(l => l.Contains(" GAME2 ") && l.Contains("położenie kuli (TakeSphere(false))"));
        bool m3 = seg.Any(l => l.Contains(" GAME3 ") && l.Contains("położenie na") && !l.Contains("automat"));
        var autos = Enumerable.Range(1, 3).Select(n => seg.Any(l => l.Contains($" GAME{n} ") && l.Contains("automat rusza"))).ToList();
        bool m3Whole = seg.Any(l => l.Contains(" GLITCH-READY 3:") && !l.Contains("(automat)"));
        C(always ? autos.All(a => a) : (m1 && m2 && m3 && autos[0] && autos[1] && m3Whole), $"S21 PUZZLES: ręcznie {m1}/{m2}/{m3}{(always ? " (wariant zagadki-zawsze: bez ruchów ręcznych)" : $", zagadka 3 cała ręcznie {m3Whole}")}, automat {string.Join("/", autos)}");
        bool gaze = seg.Any(l => l.Contains(" DLG3D ") && l.Contains("indexString 77 "));
        C(gaze, $"S21 GAZE: kwestia po spojrzeniu {gaze}; G: {string.Join("; ", seg.Where(l => l.Contains(" L19-GAZE")).Select(l => Tail(l, "L19-GAZE")).Take(4))}");
        var ids15 = new[] { "l19.enter", "l19.scared", "l19.doors", "l19.kitchen", "l19.shower", "l19.toilet_lag", "l19.hall_lag", "l19.g1.play", "l19.g2.play", "l19.g3.play", "l19.g1.win", "l19.g2.win", "l19.g3.win" };
        var ids68 = new[] { "l19.cut", "l19.bedroom_lag", "l19.g4.play", "l19.g4.win", "l19.push_nohands", "l19.push_fall", "l19.corridor", "l19.fall" };
        var stateIds = new HashSet<string> { "l19.kitchen", "l19.shower", "l19.toilet_lag", "l19.hall_lag", "l19.bedroom_lag", "l19.g1.play", "l19.g2.play", "l19.g3.play", "l19.g4.play", "l19.g1.win", "l19.g2.win", "l19.g3.win", "l19.g4.win" };
        if (always)
        {
            FullPlayAutopilot.WeightHeard(seg, all, ids15, out string wr15);
            ModLog.Line("TEST-INFO", $"S21 WEIGHT 1–5 (wariant zagadki-zawsze, informacja): {wr15}");
        }
        var wIds = (always ? ids68 : ids15.Concat(ids68)).ToList();
        bool w = FullPlayAutopilot.WeightHeard(seg, all, wIds.Where(i => !stateIds.Contains(i)), out string wr);
        C(w, $"S21 WEIGHT{(always ? " 6–8" : string.Empty)} (zdarzenia): {wr}");
        var sParts = new List<string>();
        bool sOk = true;
        foreach (var id in wIds.Where(i => stateIds.Contains(i)))
        {
            int beats = seg.Count(l => l.Contains(" BEAT " + id + ":"));
            bool heard = all.Any(l => l.Contains(" WEIGHT-HEARD " + id + ":"));
            bool stale = all.Any(l => l.Contains(" WEIGHT-STALE " + id + ":"));
            if (beats != 1 || !(heard || stale)) sOk = false;
            sParts.Add($"{id} {beats}×, {(heard ? "wybrzmiało" : stale ? "nieaktualne (nie wraca)" : "NIE wybrzmiało i nadal ważne")}");
        }
        C(sOk, $"S21 WEIGHT-STATE: {string.Join("; ", sParts)}");
        var intro = new List<string>();
        bool introOk = true;
        for (int n = 1; n <= 4; n++)
        {
            string bl = seg.FirstOrDefault(l => l.Contains($" BEAT l19.g{n}.play:"));
            if (bl == null) { intro.Add($"{n}: brak"); introOk = false; continue; }
            int s0 = bl.IndexOf("błąd. ", StringComparison.Ordinal);
            string probe = s0 >= 0 && bl.Length > s0 + 46 ? bl.Substring(s0 + 6, 40) : bl;
            int ret = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("(powtórka)") && l.Contains(probe));
            int end = Array.FindIndex(seg, l => l.Contains($" GLITCH minigra {n}: koniec modułu"));
            int after = end < 0 ? 0 : seg.Skip(end + 1).Count(l => l.Contains(" SAY-TEST ") && l.Contains(probe));
            if (ret > 1 || after > 0) introOk = false;
            intro.Add($"{n}: powrotów {ret}, po końcu modułu {after}");
        }
        C(introOk, $"S21 INTRO: {string.Join("; ", intro)}");
        int kickRet = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("(powtórka)") && l.Contains("Ręka tkwi w kuli"));
        C(kickRet == 0, $"S21 KICK-RETURN: zdanie gestu wróciło po geście {kickRet} razy");
        int bgCutOthers = seg.Count(l => l.Contains(" SAY-CUT ") && l.Contains("przerwane przez [chatter]"));
        C(bgCutOthers == 0, $"S21 BG: kwestia w tle przerwała inne zdanie {bgCutOthers} razy; kwestii w tle pokazanych {seg.Count(l => l.Contains(" DLG3D ") && l.Contains("(w tle)"))}, powiedzianych {Count(" SAY-BG ")}, tylko w historii {Count(" SAY-BG-HIST ")}, uciętych ważniejszym {Count(" SAY-BG-CUT ")}");
        var refusals = seg.Where(l => (l.Contains(" USE ") || l.Contains(" REMOTE ")) && l.Contains("odmowa profilu")).ToList();
        var ctrl = seg.Where(l => l.Contains(" TEST-CTRL ") && l.Contains("po:")).Select(l => Tail(l, "TEST-CTRL")).FirstOrDefault();
        string cbl = seg.FirstOrDefault(l => l.Contains("CTRL-BLOCK"));
        if (always)
        {
            ModLog.Line("TEST-INFO", $"S21 REFUSAL: {(refusals.Count > 0 ? Tail(refusals[0], "odmowa") : "brak (wariant bez tego kroku)")}; S21 CTRL: {ctrl ?? "brak (wariant bez tego kroku)"}");
        }
        else
        {
            C(refusals.Count >= 1, $"S21 REFUSAL: {(refusals.Count > 0 ? Tail(refusals[0], "odmowa") : "brak")}");
            if (ctrl != null || Has("TEST-CTRL")) C(Has("CTRL-BLOCK") && ctrl != null && ctrl.Contains("bez zmiany stanu"), $"S21 CTRL: {ctrl ?? "brak"}; {(cbl != null ? Tail(cbl, "CTRL-BLOCK") : "brak CTRL-BLOCK")}");
            else ModLog.Line("TEST-INFO", "S21 CTRL: krok z lewym Ctrl nie należy do łańcucha jak gracz (sprawdzony w A1b)");
        }
        string lb = seg.FirstOrDefault(l => l.Contains(" BEAT l19.leave_bath"));
        string wayEnd = seg.FirstOrDefault(l => l.Contains(" WALK-END ") && l.Contains(Strings.T("way.name")));
        C(lb != null && Has("indexString 109 "), $"S21 BATH-OUT: zdanie {(lb != null ? "jest" : "brak")}; marsz {(wayEnd != null ? Tail(wayEnd, "WALK-END") : "brak")}; rozmowa po kąpieli {Has("indexString 109 ")}");
        ModLog.Line("TEST-INFO", $"S21 REACH: dojść w zasięgu G {Count("cel z użyciem z odległości")}");
        C(!Has(" L19-CUT ") && !seg.Any(l => l.Contains(" COVERAGE ")), $"S21 NOCUT: tymczasowego końca zasięgu budowy A brak; zdań o końcu zasięgu w scenie 21: {Count(" COVERAGE ")}");
        int g6 = seg.Count(l => l.Contains(" L19-GAZE6 ") && l.Contains("gra zareagowała na spojrzenie"));
        int g7 = seg.Count(l => l.Contains(" L19-GAZE7 ") && l.Contains("gra zareagowała na spojrzenie"));
        C(g6 >= 3 && g7 >= 3, $"S21 LOOKS: spojrzeń z reakcją gry w kroku 6 {g6} z 3, w kroku 7 {g7} z 3; G na postaci {seg.Count(l => l.Contains("G: wzrok na bryłę gry"))} razy");
        int deaths = Count(" GAME4-DEATH ");
        int seriesWins = seg.Count(l => l.Contains(" GAME4-WIN ") && l.Contains("seria testowa"));
        int firstDeath = Array.FindIndex(seg, l => l.Contains(" GAME4-DEATH "));
        int fifthWin = seg.Select((l, i) => (l, i)).Where(x => x.l.Contains(" GAME4-WIN ") && x.l.Contains("seria testowa")).Select(x => x.i).Skip(4).DefaultIfEmpty(-1).First();
        int realWin = Array.FindIndex(seg, l => l.Contains(" GAME4-WIN ") && l.Contains("wygrana według gry (finish)"));
        if (series)
        {
            bool deliberate = firstDeath >= 0 && seg[firstDeath].Contains("celowa porażka testu");
            C(seriesWins >= 5 && fifthWin >= 0 && (firstDeath < 0 || firstDeath > fifthWin) && deaths == 1 && deliberate && realWin > firstDeath,
                $"S21 SHOOTER: wygranych serii {seriesWins} (pięć pod rząd przed porażką: {fifthWin >= 0 && (firstDeath < 0 || firstDeath > fifthWin)}), porażek {deaths} (celowa {deliberate}), prawdziwa wygrana po powrocie automatu {realWin > firstDeath && firstDeath >= 0}; strzałów automatu {seg.Count(l => l.Contains(" AUTO-SHOOT "))} w logu");
        }
        else C(deaths == 0 && realWin >= 0, $"S21 SHOOTER: porażek {deaths}, wygrana {realWin >= 0}");
        int vis = Count(" L19-VIS ");
        bool exit = all.Any(l => l.Contains($" LOCATION [{SceneKind.FifteenthLocationIndex}] z [{SceneKind.FourteenthLocationIndex}]"));
        C(Has(" BEAT l19.corridor") && exit && vis >= 2, $"S21 END: obraz przed kwestią {vis} razy, drzwi na korytarz {Has(" BEAT l19.corridor")}, wyjście (łańcuch do sceny 22) {exit}");
        if (!always)
        {
            int arrows1 = seg.Count(l => l.Contains(" GAME1 ") && l.Contains("strzałka: punkt"));
            int a1 = Array.FindIndex(seg, l => l.Contains(" GAME1 ") && l.Contains("start gry (play)"));
            int au1 = Array.FindIndex(seg, l => l.Contains(" GAME1 ") && l.Contains("automat rusza"));
            int shots1 = a1 < 0 ? 0 : seg.Skip(a1).Take(au1 > a1 ? au1 - a1 : seg.Length).Count(l => l.Contains(" SAY-TEST ") && l.Contains("Strzał "));
            C(arrows1 >= 4 && shots1 >= 1, $"S21 G1-MANUAL: ruchów strzałką {arrows1}, zdań o strzale w grze ręcznej {shots1}");
            bool rule = seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("przenosi linkę"));
            bool moved = seg.Any(l => l.Contains(" SAY-TEST ") && Regex.IsMatch(l, @"\] Przycisk \d+: .* od kuli\.$") || (l.Contains(" SAY-TEST ") && l.Contains("Przycisk") && l.Contains("tuż przy kuli")));
            bool link = seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("Linka przeskoczyła do przycisku"));
            C(!rule && moved && link, $"S21 G2-RULE: reguła z góry {rule}, zdanie po ruchu kuli z następnym przyciskiem {moved}, przeniesienie linki ręcznie {link}");
            string g3 = seg.FirstOrDefault(l => l.Contains(" TEST-STEP ") && l.Contains("minigra 3: wygrana"));
            C(m3Whole, $"S21 G3-MANUAL: zagadka 3 skończona ręcznie {m3Whole}; {(g3 != null ? Tail(g3, "minigra 3") : "brak")}");
            bool hint = Has(" BEAT l19.look.TriggerLook Click:");
            C(hint, $"S21 LOOK-HINT: zdanie „gra znów czeka” przy trzeciej bryle kroku 6 {hint}; zdania o spojrzeniu: {string.Join(" | ", seg.Where(l => l.Contains(" BEAT l19.look.")).Select(l => Tail(l, "BEAT")).Take(6))}");
            var doorSay = seg.FirstOrDefault(l => (l.Contains(" SAY-TEST ") || l.Contains(" SAY ")) && l.Contains("Drzwi nie ustępują"));
            C(doorSay != null && doorSay.Contains("Gra czeka"), $"S21 DOOR-WAIT: {(doorSay != null ? Tail(doorSay, "Drzwi") : "brak zdania")}");
            bool key = Has("Home w trakcie zdania wagi upadku");
            bool fallHeard = all.Any(l => l.Contains(" WEIGHT-HEARD l19.fall:"));
            C(key && fallHeard, $"S21 FALL-KEY: klawisz w trakcie zdania upadku {key}, zdanie wybrzmiało {fallHeard}");
            bool exitSel = Has("drzwi wejściowe zaznaczone na liście") && Has("drzwi wejściowe zaznaczył mod");
            C(exitSel, $"S21 EXIT-SEL: drzwi wejściowe zaznaczone przez mod przed Enterem {exitSel}");
        }
        ModLog.Line("TEST-INFO", $"S21 KICK-MEASURE: {string.Join(" | ", seg.Where(l => l.Contains(" L19-KICK ")).Select(l => Tail(l, "L19-KICK")))}; VIEW: {string.Join(" | ", seg.Where(l => l.Contains(" L19-VIEW ")).Select(l => Tail(l, "L19-VIEW")).Take(12))}");
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || (l.Contains(" MINIGAME ") && l.Contains("Exception")) || l.Contains(" GLITCH ") && l.Contains("NIE weszły"));
        C(exc == 0, $"S21 EXC: wyjątków {exc}{(exc > 0 ? ": " + string.Join(" | ", seg.Where(l => l.Contains("WYJĄTEK") || l.Contains("Exception")).Take(3).Select(l => Tail(l, " "))) : string.Empty)}");
    }
}
#endif
