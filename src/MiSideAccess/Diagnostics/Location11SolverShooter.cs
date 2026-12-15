#if FULL
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.Location11;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static partial class Location11Solver
{
    private static bool ShooterVariant => FullPlayAutopilot.Variant("o21a") || FullPlayAutopilot.Variant("o21b");
    private static bool ShooterB => FullPlayAutopilot.Variant("o21b");
    private static string VT => ShooterB ? "o21b" : "o21a";

    private const float ShooterGameBudget = 600f;

    private const float ShooterDeadline = 790f;

    private const float ShooterDeadlineB = 790f;

    private static float _shootLogAt;

    private static PlanRunner.Step ShooterStep()
    {
        int stage = 0;
        float at = 0f, t0 = 0f;
        bool used = false;
        PlanRunner.Step use = null;
        void Go(int s, string text) { stage = s; at = Now; if (text != null) Log("TEST-STEP", VT + ": " + text); }
        PlanRunner.St Fail(string why) { Log("TEST-STEP", VT + ": " + why); return PlanRunner.St.Failed; }
        return new PlanRunner.Step
        {
            Name = VT + ": gra w automacie do gier (strzelanka, wyjście)",
            Timeout = ShooterB ? 1150f : 900f,
            Init = () => { stage = 0; at = t0 = Now; used = false; use = R.Use(Location11Strings.Get("oi.arcade"), wait: 15f); use.Init(); },
            Run = () =>
            {
                float since = Now - at;
                switch (stage)
                {
                    case 0:
                    {
                        if (ArcadeMinimum.Running) { Go(1, FormattableString.Invariant($"automat do gier ładuje grę po {Now - t0:F1} s")); return PlanRunner.St.Running; }
                        if (used) return since < 20f ? PlanRunner.St.Running : Fail("automat nie ruszył w 20 s od Entera");
                        var r = use.Run();
                        if (r == PlanRunner.St.Failed) return Fail("Enter nie użył automatu do gier");
                        if (r == PlanRunner.St.Done) { used = true; at = Now; }
                        return PlanRunner.St.Running;
                    }
                    case 1:
                        if (Location11Shooter.OnStartScreen) { Go(2, FormattableString.Invariant($"ekran wstępu strzelanki po {since:F1} s")); return PlanRunner.St.Running; }
                        return since < 90f ? PlanRunner.St.Running : Fail("ekranu wstępu strzelanki brak w 90 s");
                    case 2:
                    {
                        var s = Location11Shooter.StartSentence;
                        var end = s == null ? null : Speech.RawEndOf(s);
                        if ((end == null || Speech.Clock < end.Value + 0.4) && since < 15f) return PlanRunner.St.Running;
                        R.Press(Keys.Info1, VT + ": F1 na ekranie wstępu");
                        Go(3, "F1 na ekranie wstępu (klawisz moda)");
                        return PlanRunner.St.Running;
                    }
                    case 3:
                        if (since < 2.5f) return PlanRunner.St.Running;
                        Log("TEST-STEP", $"{VT}: po F1 {(Location11Shooter.OnStartScreen ? "nadal ekran wstępu" : "EKRANU WSTĘPU NIE MA")}");
                        Location11Shooter.TestKick("wstępu");
                        Go(4, "klawisz na ekranie wstępu (jak Enter gracza)");
                        return PlanRunner.St.Running;
                    case 4:
                        if (Location11Shooter.InGame) { Go(5, FormattableString.Invariant($"gra ruszyła po {since:F1} s")); _shootLogAt = Now; return PlanRunner.St.Running; }
                        if (since > 4f && since < 5f && Location11Shooter.OnStartScreen) Location11Shooter.TestKick("wstępu");
                        return since < 30f ? PlanRunner.St.Running : Fail("gra nie ruszyła w 30 s od klawisza");
                    case 5:
                        if (ShooterB)
                        {
                            if (Location11Shooter.Won) { Go(6, FormattableString.Invariant($"wygrana w podejściu {Location11Shooter.Attempt} po {Now - t0:F0} s od wejścia; trafień {Location11Shooter.HitsTaken}, śmierci {Location11Shooter.Deaths}, licznik obrażeń {Location11Shooter.WonDamage:F1}")); return PlanRunner.St.Running; }
                            if (Now - _shootLogAt > 30f) { _shootLogAt = Now; Log("TEST-STEP", FormattableString.Invariant($"o21b: {Now - t0:F0} s od wejścia; podejście {Location11Shooter.Attempt}, stan powtórki {Location11Shooter.RetryState}, fala {Location11Shooter.Wave}, trafień {Location11Shooter.HitsTaken}")); }
                            if (Location11Shooter.Attempt >= 3 && Location11Shooter.RetryState == "WaitWalk")
                            {
                                Location11Shooter.TestStopRetry("trzy podejścia z trafieniem");
                                Go(7, "trafienie w trzecim podejściu: koniec testu po wyjściu automatu z gry");
                                return PlanRunner.St.Running;
                            }
                            if (Now - t0 < 660f && Now < ShooterDeadlineB) return PlanRunner.St.Running;
                            Log("TEST-BYPASS", FormattableString.Invariant($"o21b: bez wygranej po {Now - t0:F0} s od wejścia (podejście {Location11Shooter.Attempt}, stan powtórki {Location11Shooter.RetryState}, fala {Location11Shooter.Wave}); budżet testu, powtórki zatrzymane, wyjście metodą gry MinigamesController.ExitGame"));
                            Location11Shooter.TestStopRetry("budżet testu");
                            try { foreach (var mc in UnityEngine.Object.FindObjectsOfType<Il2Cpp.MinigamesController>()) if (mc != null && mc.gameObject.activeInHierarchy) { mc.ExitGame(); break; } } catch (Exception ex) { ModLog.Call("MinigamesController.ExitGame (test)", ex); }
                            Go(7, "wyjście z gry po budżecie (obejście testu)");
                            return PlanRunner.St.Running;
                        }
                        if (Location11Shooter.Won) { Go(6, FormattableString.Invariant($"wygrana po {since:F0} s; trafień {Location11Shooter.HitsTaken}, śmierci {Location11Shooter.Deaths}, licznik obrażeń {Location11Shooter.WonDamage:F1}")); return PlanRunner.St.Running; }
                        if (Now - _shootLogAt > 30f) { _shootLogAt = Now; Log("TEST-STEP", FormattableString.Invariant($"o21a: gra trwa {since:F0} s; fala {Location11Shooter.Wave}, trafień {Location11Shooter.HitsTaken}, śmierci {Location11Shooter.Deaths}")); }
                        if (since < ShooterGameBudget && Now < ShooterDeadline) return PlanRunner.St.Running;
                        Log("TEST-BYPASS", FormattableString.Invariant($"o21a: bez wygranej po {since:F0} s gry (fala {Location11Shooter.Wave}, trafień {Location11Shooter.HitsTaken}, śmierci {Location11Shooter.Deaths}); budżet testu, wyjście metodą gry MinigamesController.ExitGame"));
                        try { foreach (var mc in UnityEngine.Object.FindObjectsOfType<Il2Cpp.MinigamesController>()) if (mc != null && mc.gameObject.activeInHierarchy) { mc.ExitGame(); break; } } catch (Exception ex) { ModLog.Call("MinigamesController.ExitGame (test)", ex); }
                        Go(7, "wyjście z gry po budżecie (obejście testu)");
                        return PlanRunner.St.Running;
                    case 6:
                    {
                        if (!Location11Shooter.OnResultScreen) return since < 40f ? PlanRunner.St.Running : Fail("ekranu wyniku brak w 40 s od wygranej");
                        var s = Location11Shooter.ResultSentence;
                        var end = s == null ? null : Speech.RawEndOf(s);
                        if ((end == null || Speech.Clock < end.Value + 0.4) && since < 50f) return PlanRunner.St.Running;
                        Location11Shooter.TestKick("wyniku");
                        Go(7, "klawisz na ekranie wyniku (jak Enter gracza)");
                        return PlanRunner.St.Running;
                    }
                    case 7:
                        if (!ArcadeMinimum.Running && GameplayGate.Mode == GameplayMode.Walk && !Location11Shooter.Retrying) { Go(8, FormattableString.Invariant($"gra wyszła, chodzenie wróciło po {since:F1} s")); return PlanRunner.St.Running; }
                        if (since > 5f && since < 6f && Location11Shooter.OnResultScreen) Location11Shooter.TestKick("wyniku");
                        return since < 60f ? PlanRunner.St.Running : Fail("gra automatu nie wyszła albo chodzenie nie wróciło w 60 s");
                    case 8:
                        if (since < 2f) return PlanRunner.St.Running;
                        Keys.Inject(Keys.ItemNext, null, KeyCode.LeftShift);
                        Go(9, "Shift z PageDown w chodzeniu: inny cel niż automat");
                        return PlanRunner.St.Running;
                    case 9:
                        if (since < 1.5f) return PlanRunner.St.Running;
                        Log("TEST-STEP", VT + ": zaznaczony cel: " + (WalkNav.SelectedKey ?? "brak"));
                        Keys.Inject(Keys.Use);
                        Go(10, "Enter w chodzeniu");
                        return PlanRunner.St.Running;
                    case 10:
                        if (since < 2.5f) return PlanRunner.St.Running;
                        Keys.Inject(Keys.RemoteUse);
                        Go(11, "G w chodzeniu");
                        return PlanRunner.St.Running;
                    case 11:
                        return since < 2.5f ? PlanRunner.St.Running : PlanRunner.St.Done;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static void CheckRetry(string[] seg, Action<bool, string> C, Func<string, string, string> Tail)
    {
        bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");
        var attempts = seg.Where(l => l.Contains(" SHOOT-RETRY podejście ") && l.Contains(" z 8")).Select(l => Tail(l, "SHOOT-RETRY")).ToList();
        ModLog.Line("TEST-INFO", $"O21B ATTEMPTS: {attempts.Count}: " + string.Join(" | ", attempts.Take(10)));
        var outcomes = seg.Where(l => (l.Contains(" SHOOT-RETRY trafienie w podejściu")) || l.Contains(" SHOOT-AUTO wygrana po")).Select(l => l.Contains("wygrana po") ? Tail(l, "SHOOT-AUTO") : Tail(l, "SHOOT-RETRY")).ToList();
        ModLog.Line("TEST-INFO", $"O21B OUTCOMES: " + (outcomes.Count > 0 ? string.Join(" | ", outcomes) : "brak wyniku podejścia"));
        C(seg.Any(l => IsSay(l) && l.Contains("Po trafieniu automat sam zacznie od nowa")), "O21B SAY-RETRY-NOTE: zdanie wstępu z zapowiedzią powtórek");
        int hit1 = Array.FindIndex(seg, l => l.Contains(" SHOOT-RETRY trafienie w podejściu 1 z 8"));
        if (hit1 < 0) ModLog.Line("TEST-INFO", "O21B RETRY: w pierwszym podejściu bez trafienia; ścieżka powtórki sprawdzona tylko harnessem");
        else
        {
            bool said = seg.Skip(hit1).Any(l => IsSay(l) && l.Contains("automat zaczyna od nowa"));
            int click = Array.FindIndex(seg, hit1, l => l.Contains(" SHOOT-RETRY podejście 2 z 8: ObjectInteractive.Click"));
            int kick = click < 0 ? -1 : Array.FindIndex(seg, click, l => l.Contains(" SHOOT-RETRY ekran wstępu w podejściu 2: klawisz od automatu"));
            int go = kick < 0 ? -1 : Array.FindIndex(seg, kick, l => l.Contains(" SHOOT-AUTO start gry: automat gra, podejście 2"));
            bool testKey = click >= 0 && seg.Skip(click).Any(l => l.Contains("test: naciśnięcie klawisza na ekranie wstępu"));
            bool enter = click >= 0 && seg.Skip(click).Any(l => IsSay(l) && l.Contains("Podejście 2 z 8; gra się ładuje."));
            C(said && click >= 0 && kick >= 0 && go >= 0 && !testKey && enter, $"O21B RETRY: zdanie {(said ? "jest" : "BRAK")}, kliknięcie {(click >= 0 ? "jest" : "BRAK")}, zdanie wejścia {(enter ? "jest" : "BRAK")}, klawisz automatu {(kick >= 0 ? "jest" : "BRAK")}, start {(go >= 0 ? "jest" : "BRAK")}, klawisz testu po powtórce {(testKey ? "BYŁ" : "nie")}");
        }
        C(!seg.Any(l => l.Contains(" SHOOT-RETRY powtórka stanęła")), "O21B NOT-STUCK: " + (seg.LastOrDefault(l => l.Contains(" SHOOT-RETRY powtórka stanęła")) is string st ? Tail(st, "SHOOT-RETRY") : "powtórka nie stanęła"));
        int a23 = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 23 w"));
        int a24 = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 24 w"));
        bool clean = seg.Any(l => l.Contains(" SHOOT-AUTO wygrana po") && l.Contains("(bez trafienia)"));
        C(clean && a23 >= 0 && a24 >= 0, $"O21B WIN-CLEAN: wygrana bez trafienia {(clean ? "jest" : "BRAK")}, wpis nr 23 {(a23 >= 0 ? "jest" : "BRAK")}, wpis nr 24 {(a24 >= 0 ? "jest" : "BRAK")}");
    }

    private static void CheckShooter(string[] seg, Action<bool, string> C0, Func<string, string, string> Tail)
    {
        string V = ShooterB ? "O21B" : "O21A", v = VT;
        void C(bool ok, string text) => C0(ok, text.StartsWith("O21A ") ? V + text.Substring(4) : text);
        bool Has(string s) => seg.Any(l => l.Contains(s));
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");
        string Say(string s) => seg.FirstOrDefault(l => IsSay(l) && l.Contains(s)) is string x ? Tail(x, "SAY") : "BRAK zdania";
        C(Has("SHOOT-AUTO łatki automatu strzelanki: 2 z 2") && Has("BUTTON-BRIDGE łatka osi mostu: jest") && Has("BUTTON-BRIDGE zakres: Shooter_Player.Update"), "O21A BRIDGE: " + Last(" SHOOT-AUTO łatki automatu strzelanki"));
        C(Has("SHOOT-AUTO gra ze strzelanką w automacie; automat włączony") && Has("gracz jest"), "O21A AUTO: " + Last(" SHOOT-AUTO gra ze strzelanką"));
        C(seg.Any(l => IsSay(l) && l.Contains("Automat do gier na peronie działa tylko do przejścia dalej")), "O21A REMIND: " + Say("Automat do gier na peronie działa tylko"));
        C(seg.Any(l => IsSay(l) && l.Contains("Automat do gier ze strzelanką")) && !seg.Any(l => IsSay(l) && l.Contains("każdy klawisz poza Escape")), "O21A SAY-ENTER: " + Say("Automat do gier ze strzelanką"));
        C(Has("SHOOT-AUTO ekran wstępu strzelanki: zdanie moda") && seg.Any(l => IsSay(l) && l.Contains("Automat zagra za ciebie")), "O21A SAY-START: " + Say("Automat zagra za ciebie"));
        C(Has(v + ": po F1 nadal ekran wstępu"), "O21A F1-START: " + Last(" TEST-STEP " + v + ": po F1"));
        C(Has("SHOOT-AUTO start gry: automat gra") && seg.Any(l => IsSay(l) && l.Contains("Automat gra.")), "O21A GO: " + Last(" SHOOT-AUTO start gry"));
        int probes = seg.Count(l => l.Contains(" SHOOT-PROBE t "));
        C(probes >= 40, $"O21A PROBE: wierszy gry {probes}");
        C(Has("SHOOT-AUTO fala 3 z 3"), "O21A WAVES: " + Last(" SHOOT-AUTO fala "));
        C(Has("SHOOT-AUTO wygrana po"), "O21A WIN: " + Last(" SHOOT-AUTO wygrana po"));
        int a23 = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 23 w"));
        C(a23 >= 0, "O21A ACH-WIN: " + (a23 >= 0 ? Tail(seg[a23], "ACH-EVENT") : "BRAK wpisu nr 23"));
        int a24 = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 24 w"));
        ModLog.Line("TEST-INFO", V + " ACH-CLEAN (informacja): " + (a24 >= 0 ? Tail(seg[a24], "ACH-EVENT") : "brak wpisu nr 24"));
        var hits = seg.Where(l => l.Contains(" SHOOT-AUTO trafienie gracza")).Select(l => Tail(l, "trafienie gracza")).ToList();
        ModLog.Line("TEST-INFO", $"{V} HITS: trafień {hits.Count}{(hits.Count > 0 ? ": " + string.Join(" | ", hits.Take(12)) : string.Empty)}");
        ModLog.Line("TEST-INFO", $"{V} DEATHS: {seg.Count(l => l.Contains(" SHOOT-AUTO postać padła"))}");
        C(Has("SHOOT-AUTO ekran wyniku strzelanki: zdanie moda") && seg.Any(l => IsSay(l) && l.Contains("Ekran wyniku. Enter kończy grę.")), "O21A RESULT: " + Say("Ekran wyniku"));
        C(Has(v + ": gra wyszła, chodzenie wróciło"), "O21A EXIT: " + Last(" TEST-STEP " + v + ": gra wyszła"));
        int exit = Array.FindIndex(seg, l => l.Contains(" TEST-STEP " + v + ": gra wyszła"));
        int enter = exit < 0 ? -1 : Array.FindIndex(seg, exit, l => l.Contains(" KEY-TEST " + Keys.Use));
        int g = enter < 0 ? -1 : Array.FindIndex(seg, enter, l => l.Contains(" KEY-TEST " + Keys.RemoteUse));
        bool Refusal(string l) => (IsSay(l) && (l.Contains("To klawisz gry") || l.Contains("Trwa gra na automacie") || l.Contains("Grasz na automacie"))) || (l.Contains(" REMOTE ") && l.Contains("odmowa: gra prosi"));
        bool Counts(string l) => !Refusal(l) && !(l.Contains(" WALK-KEY ") && l.Contains("minigra")) && !(l.Contains(" USE ") && l.Contains("Automat do gier"))
            && (IsSay(l) || l.Contains(" USE ") || l.Contains(" REMOTE ") || l.Contains(" WALK-KEY "));
        bool Answered(int from, int to) => from >= 0 && seg.Skip(from + 1).Take((to > from ? to : seg.Length) - from - 1).Any(Counts);
        int refusals = exit < 0 ? -1 : seg.Skip(exit).Count(Refusal);
        C(enter >= 0 && g >= 0 && Answered(enter, g) && Answered(g, -1) && refusals == 0, $"O21A ENTER-G: Enter {(Answered(enter, g) ? "odpowiada" : "BEZ odpowiedzi")}, G {(Answered(g, -1) ? "odpowiada" : "BEZ odpowiedzi")}, odmów po wyjściu {refusals}; " + Last(" TEST-STEP " + v + ": zaznaczony cel"));
        if (ShooterB) CheckRetry(seg, C, Tail);
        int exc = seg.Count(l => l.Contains("NIE weszła") || (l.Contains(" SHOOT-AUTO ") && l.Contains("krok automatu:")) || (l.Contains(" SHOOT-RETRY ") && l.Contains("krok powtórki:")));
        C(exc == 0, $"O21A EXC: wyjątków automatu i łatek, które nie weszły: {exc}");
        int stepFail = seg.Count(l => l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"O21A STEP-FAIL: {stepFail}");
    }
}
#endif
