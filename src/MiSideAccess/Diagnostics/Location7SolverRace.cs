#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.Location7;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static partial class Location7Solver
{
    private static bool RaceVariant => FullPlayAutopilot.Variant("o20b") || RaceOnly;

    private static bool RaceOnly => FullPlayAutopilot.Variant("o20c");

    private static void BuildRace()
    {
        R.Clear();
        Log("TEST-STEP", RaceOnly ? "scena 9: wariant o20b (wyścig w automacie do gier), o20c: sam wyścig" : "scena 9: wariant o20b (wyścig w automacie do gier)");
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.WaitFor("tryb chodzenia", () => GameplayGate.Mode == GameplayMode.Walk, 60f, soft: true));
        R.Add(R.WaitQuiet(10f));
        R.AddCritical(R.Pass("Drzwi do " + S("room.salon.gen")));
        R.Add(R.WaitWalk(10f));
        R.AddCritical(R.Pass(S("t.window"), wait: 15f));
        R.AddCritical(R.WaitFor("pokój za oknem", () => GameplayGate.Mode == GameplayMode.Walk && Targets.PlayerRoom == "telewizor", 40f));
        R.Add(R.WaitQuiet(6f));
        R.AddCritical(R.Pass("Drzwi do " + S("room.korytarze.gen")));
        R.Add(R.WaitWalk(10f));
        R.Add(R.WaitQuiet(8f));
        R.Add(WayStep(1, "korytarze", pass: true, reset: null));
        R.Add(FallbackStep("korytarze", () => Targets.PlayerRoom == "korytarze", () =>
        {
            TestTeleport(new Vector3(-7.6f, 1.0f, -16.2f), 180f, "obejście testu: przed drzwi wyjścia");
            Log("TEST-BYPASS", "korytarze: dalsza droga nie doprowadziła; przeniesienie testu przed drzwi wyjścia");
        }, R.Pass("Drzwi do " + S("room.dlugi.gen"), wait: 15f)));
        R.AddCritical(R.WaitFor("długi korytarz", () => Targets.PlayerRoom == "dlugi", 30f));
        R.Add(R.WaitWalk(10f));
        R.AddCritical(R.Pass("Drzwi do " + S("room.kartony.gen"), wait: 20f));
        R.Add(R.WaitWalk(10f));
        R.AddCritical(R.Use(S("oi.box"), wait: 20f));
        R.AddCritical(R.WaitFor("ludziki w pokoju", () => (Profile?.Herd.Smalls().Count ?? 0) > 0, 30f));
        R.Add(HerdAutoStep(1));
        R.Add(R.WaitQuiet(6f));
        R.Add(HerdAutoStep(2));
        R.Add(R.WaitQuiet(6f));
        R.AddCritical(R.Pass("Drzwi do " + S("room.waski.gen"), wait: 20f));
        R.Add(R.WaitWalk(10f));
        R.Add(WayNarrowStep());
        R.Add(FallbackStep("waski", () => !(Profile?.QZoneUsed(1, "AnimationPlayer Ladder") ?? true), () => Log("TEST-BYPASS", "wąski korytarz: dalej marszami z 0.8.0"), NarrowStep()));
        R.Add(FallbackStep("drabina", () => !(Profile?.QZoneUsed(1, "AnimationPlayer Ladder") ?? true), () => { }, R.Pass(S("t.ladder"), wait: 15f)));
        R.AddCritical(R.WaitFor("hala po drabinie", () => GameplayGate.Mode == GameplayMode.Walk && Targets.PlayerRoom == "hala", 60f));
        R.Add(R.WaitQuiet(6f));
        R.Add(WayStep(3, "hala", pass: true, reset: null));
        R.Add(FallbackStep("hala", () => !((Profile?.QZoneUsed(1, "TriggerEnterRoom") ?? false) || (Profile?.QActive(2) ?? false)), () => Log("TEST-BYPASS", "hala: dalej przejściem przez drzwi z listy"), R.Pass(S("t.door_room"), wait: 20f)));
        R.AddCritical(R.WaitFor("strefa za drzwiami", () => (Profile?.QZoneUsed(1, "TriggerEnterRoom") ?? false) || (Profile?.QActive(2) ?? false), 20f));
        R.Add(R.WaitQuiet(8f));
        R.AddCritical(R.Use(S("oi.arcade"), wait: 20f));
        R.AddCritical(RaceRunStep());
        R.Add(R.Do("koniec", () => FullPlayAutopilot.Done(RaceOnly ? "o20c: wyścig w automacie do gier sprawdzony do mety" : "o20b: wyścig i walka w automacie do gier sprawdzone, wyjście z gry")));
    }

    private static PlanRunner.Step RaceRunStep()
    {
        int stage = 0;
        float at = 0f, t0 = 0f;
        void Go(int s, string text) { stage = s; at = Now; if (text != null) Log("TEST-STEP", "o20b: " + text); }
        return new PlanRunner.Step
        {
            Name = "o20b: gra w automacie (wyścig, walka, wyjście)",
            Timeout = 560f,
            Init = () => { stage = 0; at = t0 = Now; },
            Run = () =>
            {
                float since = Now - at;
                switch (stage)
                {
                    case 0:
                        if (Location7Race.OnStartScreen) { Go(1, FormattableString.Invariant($"ekran startu wyścigu po {Now - t0:F1} s")); return PlanRunner.St.Running; }
                        return since < 60f ? PlanRunner.St.Running : Fail("ekranu startu wyścigu brak w 60 s");
                    case 1:
                    {
                        var s = Location7Race.StartSentence;
                        var end = s == null ? null : Speech.RawEndOf(s);
                        if ((end == null || Speech.Clock < end.Value + 0.4) && since < 15f) return PlanRunner.St.Running;
                        if (RaceOnly) { Go(3, "o20c: bez Shift z Home"); at -= 10f; return PlanRunner.St.Running; }
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                        Go(2, "Shift z Home na ekranie startu: zatrzymanie automatu");
                        return PlanRunner.St.Running;
                    }
                    case 2:
                        if (since < 2.5f) return PlanRunner.St.Running;
                        Log("TEST-STEP", $"o20b: po Shift z Home automat {(Location7Race.Playing ? "JEDZIE" : "stoi")}");
                        Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                        Go(3, "Shift z Home: wznowienie automatu");
                        return PlanRunner.St.Running;
                    case 3:
                        if (since < 2.5f) return PlanRunner.St.Running;
                        Log("TEST-STEP", $"o20b: po drugim Shift z Home automat {(Location7Race.Playing ? "jedzie" : "STOI")}");
                        Location7Race.TestKick();
                        Go(4, "klawisz na ekranie startu (jak Enter gracza)");
                        return PlanRunner.St.Running;
                    case 4:
                        if (Location7Race.InRace) { Go(5, FormattableString.Invariant($"wyścig ruszył po {since:F1} s")); return PlanRunner.St.Running; }
                        if (since > 4f && Location7Race.OnStartScreen && since < 5f) Location7Race.TestKick();
                        return since < 20f ? PlanRunner.St.Running : Fail("wyścig nie ruszył w 20 s od klawisza");
                    case 5:
                        if (Location7Race.RaceFinished)
                        {
                            Go(6, FormattableString.Invariant($"meta po {since:F0} s: miejsce {Location7Race.FinishPlace}, monety {Location7Race.FinishCoins}"));
                            return RaceOnly ? PlanRunner.St.Done : PlanRunner.St.Running;
                        }
                        return since < 150f ? PlanRunner.St.Running : Fail("brak mety w 150 s");
                    case 6:
                        if (Location7Race.BossFight) { Go(7, FormattableString.Invariant($"walka po {since:F0} s od mety")); return PlanRunner.St.Running; }
                        return since < 40f ? PlanRunner.St.Running : Fail("walka nie zaczęła się w 40 s od mety");
                    case 7:
                        if (Location7Race.BossWon) { Go(8, FormattableString.Invariant($"boss pokonany po {since:F0} s; rozbić {Location7Race.Deaths}, trafień {Location7Race.Hits}")); return PlanRunner.St.Running; }
                        if (Now - _raceLogAt > 20f) { _raceLogAt = Now; Log("TEST-STEP", FormattableString.Invariant($"o20b: walka trwa {since:F0} s; rozbić {Location7Race.Deaths}, trafień {Location7Race.Hits}")); }
                        return since < RaceBossBudget ? PlanRunner.St.Running : Fail(FormattableString.Invariant($"walka bez wygranej w {RaceBossBudget:F0} s (rozbić {Location7Race.Deaths}, trafień {Location7Race.Hits})"));
                    case 8:
                        if (!ArcadeMinimum.Running && GameplayGate.Mode == GameplayMode.Walk) { Go(9, FormattableString.Invariant($"gra wyszła, chodzenie wróciło po {since:F1} s")); return PlanRunner.St.Running; }
                        return since < 45f ? PlanRunner.St.Running : Fail("gra automatu nie wyszła albo chodzenie nie wróciło w 45 s");
                    case 9:
                        if (since < 2f) return PlanRunner.St.Running;
                        Keys.Inject(Keys.ItemNext);
                        Go(10, "PageDown w chodzeniu: inny cel niż automat");
                        return PlanRunner.St.Running;
                    case 10:
                        if (since < 1.5f) return PlanRunner.St.Running;
                        Log("TEST-STEP", "o20b: zaznaczony cel: " + (WalkNav.SelectedKey ?? "brak"));
                        Keys.Inject(Keys.Use);
                        Go(11, "Enter w chodzeniu");
                        return PlanRunner.St.Running;
                    case 11:
                        if (since < 2.5f) return PlanRunner.St.Running;
                        Keys.Inject(Keys.RemoteUse);
                        Go(12, "G w chodzeniu");
                        return PlanRunner.St.Running;
                    case 12:
                        return since < 2.5f ? PlanRunner.St.Running : PlanRunner.St.Done;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static float _raceLogAt;
    private static float RaceBossBudget => FullPlayAutopilot.Variant("o20c") ? 300f : 240f;

    private static PlanRunner.St Fail(string why)
    {
        Log("TEST-STEP", "o20b: " + why);
        FullPlayAutopilot.Fail("o20b: " + why);
        return PlanRunner.St.Failed;
    }

    private static void CheckRace(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");
        C(Has("RACE-AUTO łatki automatu wyścigu: 2 z 2") && Has("BUTTON-BRIDGE łatka osi mostu: jest") && Has("BUTTON-BRIDGE zakres: CarSpace_Player.Update"), "O20B BRIDGE: " + Last(" RACE-AUTO łatki automatu wyścigu"));
        C(Has("RACE-AUTO gra z wyścigiem w automacie; automat włączony") && Has("tor 1292 punktów"), "O20B AUTO: " + Last(" RACE-AUTO gra z wyścigiem"));
        C(Has("RACE-AUTO ekran startu wyścigu: zdanie moda") && seg.Any(l => IsSay(l) && l.Contains("Automat poprowadzi auto")), "O20B SAY-START: " + (seg.FirstOrDefault(l => IsSay(l) && l.Contains("Automat poprowadzi auto")) is string s0 ? Tail(s0, "SAY") : "BRAK zdania"));
        int stop = Array.FindIndex(seg, l => l.Contains(" RACE-AUTO gracz zatrzymał automat"));
        int resume = Array.FindIndex(seg, l => l.Contains(" RACE-AUTO gracz włączył automat"));
        bool only = Has("o20c: sam wyścig");
        if (!only) C(seg.Any(l => IsSay(l) && l.Contains("Automat do gier z wyścigiem.")) && !seg.Any(l => IsSay(l) && l.Contains("Gra rusza dowolnym klawiszem")), "O20B SAY-ENTER: " + (seg.FirstOrDefault(l => IsSay(l) && l.Contains("Automat do gier z wyścigiem.")) is string se ? Tail(se, "SAY") : "BRAK zdania"));
        if (!only) C(stop >= 0 && resume > stop && Has("o20b: po Shift z Home automat stoi") && Has("o20b: po drugim Shift z Home automat jedzie")
          && seg.Skip(Math.Max(0, stop)).Any(l => IsSay(l) && l.Contains("Automat wyścigu zatrzymany")) && seg.Skip(Math.Max(0, resume)).Any(l => IsSay(l) && l.Contains("Automat wyścigu jedzie.")),
          $"O20B KEY: zatrzymanie {(stop >= 0 ? "jest" : "BRAK")}, wznowienie {(resume > stop ? "jest" : "BRAK")}");
        C(Has("RACE-AUTO start wyścigu: automat jedzie") && seg.Any(l => IsSay(l) && l.Contains("Automat jedzie.")), "O20B GO: " + Last(" RACE-AUTO start wyścigu"));
        int probes = seg.Count(l => l.Contains(" RACE-PROBE t "));
        C(probes >= 40, $"O20B PROBE: wierszy jazdy {probes}");
        C(Has("RACE-AUTO meta: miejsce 1, monety 10 z 10"), "O20B FINISH: " + Last(" RACE-AUTO meta:"));
        int a16 = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 16 w"));
        C(a16 >= 0, "O20B ACH-RACE: " + (a16 >= 0 ? Tail(seg[a16], "ACH-EVENT") : "BRAK wpisu nr 16"));
        if (only)
        {
            int ex = seg.Count(l => l.Contains("NIE weszła") || (l.Contains(" RACE-AUTO ") && l.Contains("krok automatu:")));
            C(ex == 0, $"O20C EXC: wyjątków automatu i łatek, które nie weszły: {ex}");
            C(seg.Count(l => l.Contains(" TEST-STEP-FAIL ")) == 0, $"O20C STEP-FAIL: {seg.Count(l => l.Contains(" TEST-STEP-FAIL "))}");
            return;
        }
        C(Has("RACE-AUTO walka: start") && seg.Any(l => IsSay(l) && l.Contains("Walka. Automat")), "O20B BOSS: " + Last(" RACE-AUTO walka: start"));
        C(Has("RACE-AUTO walka: boss pokonany"), "O20B WIN: " + Last(" RACE-AUTO walka: boss pokonany"));
        int a11 = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 11 w"));
        C(a11 >= 0, "O20B ACH-BOSS: " + (a11 >= 0 ? Tail(seg[a11], "ACH-EVENT") : "BRAK wpisu nr 11"));
        int deaths = seg.Count(l => l.Contains(" RACE-AUTO walka: rozbite"));
        ModLog.Line("TEST-INFO", $"O20B DEATHS: rozbić {deaths}: {string.Join("; ", seg.Where(l => l.Contains(" RACE-AUTO walka: rozbite")).Select(l => Tail(l, "rozbite")))}");
        C(Has("o20b: gra wyszła, chodzenie wróciło"), "O20B EXIT: " + Last(" TEST-STEP o20b: gra wyszła"));
        int exit = Array.FindIndex(seg, l => l.Contains(" TEST-STEP o20b: gra wyszła"));
        int enter = exit < 0 ? -1 : Array.FindIndex(seg, exit, l => l.Contains(" KEY-TEST " + Keys.Use));
        int g = enter < 0 ? -1 : Array.FindIndex(seg, enter, l => l.Contains(" KEY-TEST " + Keys.RemoteUse));
        bool Refusal(string l) => (IsSay(l) && (l.Contains("To klawisz gry") || l.Contains("Trwa gra na automacie") || l.Contains("Grasz na automacie"))) || (l.Contains(" REMOTE ") && l.Contains("odmowa: gra prosi"));
        bool Counts(string l) => !Refusal(l) && !(l.Contains(" WALK-KEY ") && l.Contains("minigra")) && !(l.Contains(" USE ") && l.Contains("Automat do gier"))
            && (IsSay(l) || l.Contains(" USE ") || l.Contains(" REMOTE ") || l.Contains(" WALK-KEY "));
        bool Answered(int from, int to) => from >= 0 && seg.Skip(from + 1).Take((to > from ? to : seg.Length) - from - 1).Any(Counts);
        int refusals = exit < 0 ? -1 : seg.Skip(exit).Count(Refusal);
        int again = enter < 0 ? -1 : seg.Skip(enter).Count(l => l.Contains(" MINIGAME start: automat"));
        C(enter >= 0 && g >= 0 && Answered(enter, g) && Answered(g, -1) && refusals == 0 && again == 0, $"O20B ENTER-G: Enter {(Answered(enter, g) ? "odpowiada" : "BEZ odpowiedzi")}, G {(Answered(g, -1) ? "odpowiada" : "BEZ odpowiedzi")}, odmów po wyjściu {refusals}, ponowne wejście do automatu {again}; " + Last(" TEST-STEP o20b: zaznaczony cel"));
        int exc = seg.Count(l => l.Contains("NIE weszła") || (l.Contains(" RACE-AUTO ") && l.Contains("krok automatu:")));
        C(exc == 0, $"O20B EXC: wyjątków automatu i łatek, które nie weszły: {exc}");
        int stepFail = seg.Count(l => l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"O20B STEP-FAIL: {stepFail}");
    }
}
#endif
