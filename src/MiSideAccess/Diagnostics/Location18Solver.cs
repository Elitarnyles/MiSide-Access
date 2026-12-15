#if FULL
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location18;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location18Solver
{
    private static readonly PlanRunner R = new("scena 20");
    private static bool _built;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static Location18Novella Nov => (SceneProfiles.Current as Location18Profile)?.Novel;

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        R.Tick();
    }

    public static void DumpState()
    {
        var n = Nov;
        R.DumpState(n == null ? null : $"nowela: kwestii {n.LinesSaid}, ostatni wiersz {n.LastLineIndex}, może dalej {n.CanAdvanceNow}, wypisuje {n.Printing}, wybór {n.ChoiceOpen}, plansza ruch gracza {n.BoardWaiting}; {n.WaitText()}");
    }

    private static void Build()
    {
        R.Clear();
        Log("TEST-STEP", $"scena 20: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : SceneKind.FromPreviousScene ? "łańcuch Single" : "menu")}; wariant {(FullPlayAutopilot.Variant("kuchnia") ? "kuchnia" : "sypialnia")}, {(FullPlayAutopilot.Variant("spacja") ? "spacja" : "Enter")}");
        R.Add(R.WaitFor("nowela na ekranie", () => Nov?.Active == true && GameplayGate.InWalkFamily, 90f));
        R.Add(NovelLoop());
        R.Add(R.WaitFor("następna scena", () => SceneKind.BuildIndex != SceneKind.ThirteenthLocationIndex, 60f));
    }

    private static PlanRunner.Step NovelLoop()
    {
        int lines = -1;
        float lineAt = 0f, actAt = 0f;
        int phase = 0;
        bool f1 = false, f3 = false, f4 = false, firstManual = false, flashDone = false, spaceSecond = false;
        int boardStage = 0, target = -1;
        float autoAskAt = -1f;
        return new PlanRunner.Step
        {
            Name = "nowela do końca sceny",
            Timeout = 900f,
            Init = () => { lines = -1; phase = 0; },
            Run = () =>
            {
                if (SceneKind.BuildIndex != SceneKind.ThirteenthLocationIndex) return PlanRunner.St.Done;
                var n = Nov;
                if (n == null || Keys.SyntheticPending > 0 || Now - actAt < 0.35f) return PlanRunner.St.Running;
                bool kitchen = FullPlayAutopilot.Variant("kuchnia");
                bool space = FullPlayAutopilot.Variant("spacja");
                if (n.LinesSaid != lines) { lines = n.LinesSaid; lineAt = Now; spaceSecond = false; }
                bool quietAll = !Speech.ProtectedBusy() && Speech.QueueLength == 0 && Speech.RawQuietAt <= Speech.Clock;
                if (!FullPlayAutopilot.Variant("szybko") && !quietAll && Now - Math.Max(lineAt, actAt) < 15f) return PlanRunner.St.Running;
                if (Now - lineAt > 120f) { R.Abort($"nowela stoi od {Now - lineAt:F0} s; {n.WaitText()}"); return PlanRunner.St.Failed; }
                if (!f1 && n.LinesSaid >= 3) { f1 = true; R.Press(Keys.Info1, "F1 w noweli"); actAt = Now; return PlanRunner.St.Running; }
                if (n.ChoiceOpen)
                {
                    if (!f4) { f4 = true; R.Press(Keys.Info4, "F4 przy wyborze"); actAt = Now; return PlanRunner.St.Running; }
                    if (phase == 0) { Keys.Inject(kitchen ? KeyCode.LeftArrow : KeyCode.RightArrow); R.Act("strzałka wyboru"); phase = 1; actAt = Now; return PlanRunner.St.Running; }
                    R.Press(Keys.Use, "Enter: wybór"); phase = 0; actAt = Now + 0.6f; return PlanRunner.St.Running;
                }
                if (kitchen && !flashDone && n.FlashVisible)
                {
                    if (phase != 5) { R.Press(Keys.ItemNext, "Page Down: znajdźka"); phase = 5; actAt = Now; return PlanRunner.St.Running; }
                    R.Press(Keys.Use, "Enter: znajdźka"); flashDone = true; phase = 0; actAt = Now + 0.6f; return PlanRunner.St.Running;
                }
                if (n.BoardWaiting)
                {
                    if (!f3) { f3 = true; R.Press(Keys.Info3, "F3 na planszy"); actAt = Now; return PlanRunner.St.Running; }
                    if (!kitchen && !firstManual)
                    {
                        if (boardStage == 0) { target = 0; boardStage = 1; }
                        if (boardStage == 1) { Keys.Inject(KeyCode.UpArrow); R.Act("strzałka w górę na planszy"); boardStage = 2; actAt = Now; return PlanRunner.St.Running; }
                        if (boardStage == 2) { Keys.Inject(KeyCode.LeftArrow); R.Act("strzałka w lewo na planszy"); boardStage = 3; actAt = Now; return PlanRunner.St.Running; }
                        R.Press(Keys.Use, "Enter: krzyżyk w lewym górnym rogu"); firstManual = true; boardStage = 0; actAt = Now + 1.0f; return PlanRunner.St.Running;
                    }
                    if (autoAskAt < 0f || Now - autoAskAt > 8f) { R.Press(Keys.Use, "Shift z Enterem: automat planszy (pytanie)", KeyCode.LeftShift); autoAskAt = Now; actAt = Now; return PlanRunner.St.Running; }
                    R.Press(Keys.Use, "Shift z Enterem: automat planszy (potwierdzenie)", KeyCode.LeftShift); autoAskAt = -1f; actAt = Now + 1.0f; return PlanRunner.St.Running;
                }
                if (!n.CanAdvanceNow) return PlanRunner.St.Running;
                bool quiet = !Speech.ProtectedBusy() && Speech.QueueLength == 0;
                if (!quiet && Now - lineAt < 1.5f) return PlanRunner.St.Running;
                if (space)
                {
                    TestInput.Active = true;
                    TestInput.Tap("Space", 0, 0);
                    R.Act(n.Printing ? "spacja (tekst się wypisuje)" : "spacja");
                    actAt = Now;
                    return PlanRunner.St.Running;
                }
                R.Press(Keys.Use, "Enter: dalej");
                actAt = Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        var seg = Location7Solver.LocSegment(all, SceneKind.ThirteenthLocationIndex);
        C(seg.Length > 0, $"S20 ENTRY [20]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        var nl = seg.Where(l => l.Contains(" NOVELLA ") && l.Contains(" wiersz ") && l.Contains("(mówi ")).ToList();
        var keys = nl.Select(l => Regex.Match(l, @"\[([0-9a-f]+:\d+:\d+)\]").Groups[1].Value).ToList();
        int dupKeys = keys.Count - keys.Distinct().Count();
        int skipped = seg.Count(l => l.Contains(" NOVELLA ") && l.Contains("z bloku postaci trójwymiarowej pominięty"));
        var d3 = seg.Where(l => l.Contains(" DLG3D ") && Regex.IsMatch(l, @"indexString 21[0-6] ")).Select(l => Regex.Match(l, @"indexString (\d+)").Groups[1].Value).ToList();
        bool d3ok = Enumerable.Range(210, 7).All(i => d3.Count(x => x == i.ToString()) == 1);
        bool frame3d = nl.Any(l => Regex.IsMatch(l, @" wiersz 21[0-5] "));
        C(nl.Count >= 100 && dupKeys == 0 && (skipped == 6 || skipped == 7) && d3ok && !frame3d, $"S20 LINES: kwestii ramki {nl.Count}, powtórzonych {dupKeys}, pominiętych z bloku 3D {skipped}, kwestie w świecie 210–216: {string.Join(",", d3)}; wiersz 210–215 z ramki {frame3d}");
        var choice = seg.FirstOrDefault(l => l.Contains(" NOVELLA ") && l.Contains("wybór: strzałka"));
        C(choice != null, $"S20 CHOICE: {(choice != null ? choice.Substring(choice.IndexOf("wybór")) : "brak wyboru")}");
        var board = seg.FirstOrDefault(l => l.Contains(" NOVELLA ") && l.Contains("plansza: koniec według gry"));
        int you = seg.Count(l => l.Contains(" NOVELLA ") && l.Contains("plansza: krzyżyk w polu") && l.Contains("kliknięty"));
        int mita = seg.Count(l => l.Contains(" NOVELLA ") && l.Contains("plansza: Mita stawia"));
        bool auto = seg.Any(l => l.Contains(" NOVELLA ") && l.Contains("(automat)"));
        C(board != null && you >= 2 && you <= 4, $"S20 BOARD: {(board != null ? board.Substring(board.IndexOf("plansza")) : "plansza nie skończona")}; ruchów gracza {you}, Mity {mita}, automat {auto}");
        if (FullPlayAutopilot.Variant("kuchnia"))
        {
            bool seen = seg.Any(l => l.Contains("znajdźka: na obrazie")), taken = seg.Any(l => l.Contains("znajdźka: wzięta"));
            C(seen && taken, $"S20 FLASH: widoczna {seen}, wzięta {taken}");
        }
        var ids = new[] { "l18.flat", "l18.choice", "l18.board", "l18.mita3d", "l18.broke", "l18.glitch" };
        bool heardOk = FullPlayAutopilot.WeightHeard(seg, all, ids, out string heardReport);
        C(heardOk, $"S20 WEIGHT: {heardReport}");
        int withLine = seg.Count(l => l.Contains(" NOVELLA ") && l.Contains("z opisem obrazu przed kwestią"));
        int beats = seg.Count(l => l.Contains(" BEAT l18"));
        int lostScene = seg.Count(l => (l.Contains(" SAY-LOST ") || l.Contains(" SAY-STALE ")) && l.Contains("[scene]"));
        C(lostScene <= 2, $"S20 VISUAL: zdań obrazu {beats}, kwestii z opisem obrazu przed nimi {withLine}, zgubionych zdań sceny {lostScene} (najwyżej 2)");

        string canMove = Localization.Strings.T("msg.can_move");
        int moves = seg.Count(l => IsSay(l) && l.Contains(canMove));
        C(moves == 0, $"S20 NOMOVE: zdań „{canMove}” {moves}");
        var player = seg.FirstOrDefault(l => l.Contains(" L18-PLAYER "));
        C(player != null, $"S20 PLAYER: {(player != null ? player.Substring(player.IndexOf("L18-PLAYER")) : "brak wiersza")}");
        if (FullPlayAutopilot.Variant("spacja"))
        {
            int hint = seg.Count(l => l.Contains(" NOVELLA ") && l.Contains("zdanie o drugiej spacji"));
            ModLog.Line("TEST-INFO", $"S20 SPACE: zdań o drugiej spacji {hint} (raz, gdy spacja trafiła w wypisywanie)");
        }
        var save = seg.FirstOrDefault(l => l.Contains(" SAVE ") && l.Contains("zapisała postęp"));
        ModLog.Line("TEST-INFO", $"S20 SAVE: {(save != null ? save.Substring(save.IndexOf(" SAVE ") + 1) : "brak wiersza zapisu")}");
    }
}
#endif
