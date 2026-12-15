#if FULL
using System.Globalization;
using System.Text.RegularExpressions;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location17;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location17Solver
{
    private static readonly PlanRunner R = new("scena 19");
    private static bool _built;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string WayName => Localization.Strings.T("way.name");
    private static Location17Profile Profile => SceneProfiles.Current as Location17Profile;

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        R.Tick();
    }

    public static void DumpState()
    {
        var p = Profile;
        string goal = null;
        try { goal = p?.GameWay(Targets.PlayerRoom)?.Key; } catch { }
        R.DumpState(p == null ? null : $"dalsza droga {goal ?? "-"}; czajnik {p.Kettle.Active}, dźwignie {p.Lever.Active} (odliczań {p.Lever.Countdowns}, sukcesów {p.Lever.Successes}, wygrana {p.Lever.Won})");
    }

    private static void Build()
    {
        R.Clear();
        Log("TEST-STEP", $"scena 19: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : SceneKind.FromPreviousScene ? "łańcuch Single" : "menu")}");
        if (PumpkinVariant) { BuildPumpkins(); return; }
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.WaitWalk(40f));
        R.Add(R.WaitQuiet(12f));
        R.Add(R.TargetsReport("sypialnia"));
        R.Add(R.Do("F1", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(2f));
        R.Add(WayLoop());
        R.Add(R.WaitFor("następna scena", () => SceneKind.BuildIndex != SceneKind.TwelfthLocationIndex, 60f));
    }

    private static PlanRunner.Step _sub;
    private static float _subAt;
    private static bool _kitchenF4, _boilF4;

    private static PlanRunner.Step WayLoop()
    {
        string lastKey = null;
        float keySince = 0f;
        return new PlanRunner.Step
        {
            Name = "dalsza droga przez całą scenę",
            Timeout = 900f,
            Init = () => { _sub = null; lastKey = null; _kitchenF4 = _boilF4 = false; },
            Run = () =>
            {
                if (SceneKind.BuildIndex != SceneKind.TwelfthLocationIndex) return PlanRunner.St.Done;
                var p = Profile;
                if (p == null) return PlanRunner.St.Running;
                if (_sub != null)
                {
                    PlanRunner.St r;
                    try { r = _sub.Run(); }
                    catch (Exception ex) { Log("TEST-STEP-FAIL", $"{_sub.Name}: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); r = PlanRunner.St.Failed; }
                    if (r == PlanRunner.St.Running && Now - _subAt > _sub.Timeout) { Log("TEST-STEP", $"{_sub.Name}: przekroczony czas {_sub.Timeout:F0} s"); r = PlanRunner.St.Failed; }
                    if (r == PlanRunner.St.Running) return PlanRunner.St.Running;
                    Log("TEST-STEP", $"scena 19: {_sub.Name}: {(r == PlanRunner.St.Done ? "zrobione" : "nie wyszło")}");
                    _sub = null;
                    return PlanRunner.St.Running;
                }
                if (Keys.SyntheticPending > 0 || Locomotion.Active || Interact.Busy) return PlanRunner.St.Running;
                var goal = p.GameWay(Targets.PlayerRoom);
                string key = goal?.Key;
                if (key != lastKey) { lastKey = key; keySince = Now; Log("TEST-WAY", $"dalsza droga: {key ?? "brak"} (pokój {Targets.PlayerRoom})"); }
                if (Now - keySince > (key == null || Location17Profile.IsWaitKey(key) ? 240f : 150f)) { R.Abort($"dalsza droga stoi na „{key ?? "brak"}” od {Now - keySince:F0} s"); return PlanRunner.St.Failed; }
                if (goal == null || Location17Profile.IsWaitKey(key))
                {
                    if (key == "l17:way:wait_boil" && !_boilF4) { _boilF4 = true; _sub = Seq("czekanie na czajnik: Shift z Home", 30f, R.Go(WayName, soft: true, wait: 8f)); _subAt = Now; try { _sub.Init?.Invoke(); } catch { } }
                    return PlanRunner.St.Running;
                }
                if (GameplayGate.Mode != GameplayMode.Walk) return PlanRunner.St.Running;
                var next = Choose(p, key);
                _sub = next;
                _subAt = Now;
                Log("TEST-STEP", $"scena 19: {next.Name}");
                try { _sub.Init?.Invoke(); } catch { }
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step Choose(Location17Profile p, string key)
    {
        string room = Targets.PlayerRoom;
        if (key.StartsWith("l17:way:door:", StringComparison.Ordinal))
            return Seq($"przez drzwi ({key.Substring(13)})", 70f, R.Pass(WayName, wait: 15f), R.WaitFor("inny pokój", () => Targets.PlayerRoom != room, 12f, soft: true), R.WaitWalk(15f), R.WaitQuiet(6f));
        if (key.Contains(":zone_") || key == "l17:way:exit")
            return Seq($"wejście w strefę ({key.Substring(8)})", 70f, R.Go(WayName, soft: true, wait: 15f), R.WaitFor("strefa zużyta", () => p.GameWay(Targets.PlayerRoom)?.Key != key, 10f, soft: true), R.WaitQuiet(6f));
        return Seq($"użycie ({key.Substring(8)})", 90f, R.Pass(WayName, soft: true, wait: 15f), R.WaitFor("zmiana celu", () => p.GameWay(Targets.PlayerRoom)?.Key != key, 12f, soft: true), R.WaitWalk(30f), R.WaitQuiet(6f));
    }

    private static PlanRunner.Step Seq(string name, float timeout, params PlanRunner.Step[] steps)
    {
        int i = 0;
        float innerAt = 0f;
        return new PlanRunner.Step
        {
            Name = name,
            Timeout = timeout,
            Init = () => { i = 0; try { steps[0].Init?.Invoke(); } catch { } innerAt = Now; },
            Run = () =>
            {
                while (i < steps.Length)
                {
                    var s = steps[i];
                    PlanRunner.St r;
                    try { r = s.Run(); } catch { r = PlanRunner.St.Failed; }
                    if (r == PlanRunner.St.Running && Now - innerAt > s.Timeout) r = PlanRunner.St.Failed;
                    if (r == PlanRunner.St.Running) return r;
                    if (r == PlanRunner.St.Failed && !s.Soft) { Log("TEST-STEP", $"{name}: krok „{s.Name}” nie wyszedł"); return r; }
                    i++;
                    innerAt = Now;
                    if (i < steps.Length) { try { steps[i].Init?.Invoke(); } catch { } }
                }
                return PlanRunner.St.Done;
            },
        };
    }

    private static bool PumpkinVariant => FullPlayAutopilot.Variant("dynie19");
    private static Location17Pumpkins Pz => Profile?.Pumpkins;

    private static Target PumpkinTarget()
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(x => x.Kind == TargetKind.Interactive && x.Path != null && x.Path.EndsWith(Location17Paths.Pumpkins, StringComparison.Ordinal));
    }

    private static void BuildPumpkins()
    {
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.WaitWalk(40f));
        R.Add(R.WaitQuiet(12f));
        R.Add(R.Do("dynie przed kuchnią", () => Log("TEST-PZ", $"przed kuchnią: dynie na liście {(PumpkinTarget() != null ? "tak" : "nie")}; strój w zapisie {Pz?.ClothHas(force: true)}")));
        R.Add(R.Pass("Drzwi do salonu", wait: 15f));
        R.Add(R.WaitFor("salon", () => Targets.PlayerRoom == "salon", 12f, soft: true));
        R.Add(R.WaitWalk(15f));
        R.Add(R.Pass("Drzwi do kuchni", wait: 15f));
        R.Add(R.WaitFor("kuchnia", () => Targets.PlayerRoom == "kuchnia", 12f, soft: true));
        R.Add(R.WaitWalk(15f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.TargetsReport("kuchnia"));
        R.Add(R.Do("nazwa dyń na liście", () => { var t = PumpkinTarget(); Log("TEST-PZ", $"w kuchni: dynie na liście {(t != null ? "tak, „" + t.Name + "”" : "NIE")}"); }));
        R.Add(R.Use(Location17Strings.Get("oi.pumpkins_col"), wait: 15f));
        R.Add(R.WaitFor("gra przyjmuje kliknięcia", () => Pz != null && Pz.TestPlaying, 20f));
        R.Add(R.WaitQuiet(20f));
        R.Add(PumpkinPlay());
        R.Add(R.WaitFor("gracz wstał od stołu", () => Pz != null && !Pz.Active && Pz.Won, 15f));
        R.Add(R.WaitWalk(20f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.Do("lista po wygranej", () => { var t = PumpkinTarget(); Log("TEST-PZ", $"po wygranej: dynie na liście {(t != null ? "tak, „" + t.Name + "”" : "nie")}"); }));
        R.Add(R.Do("koniec wariantu dynie19", () => FullPlayAutopilot.Done("dynie19: gra z dyniami z klawiatury, zdania i automat na żądanie")));
    }

    private static PlanRunner.Step PumpkinPlay()
    {
        int stage = 0;
        float at = 0f, autoAt = 0f;
        List<int> order = null;
        KeyCode Digit(Location17Pumpkins pz, int idx) => KeyCode.Alpha0 + pz.TestNum(idx);
        void Note(Location17Pumpkins pz, string what) => Log("TEST-PZ", $"{what}: świecą {pz.TestTimeClick} z 5, kliknięć {pz.Clicks}, zapaleń {pz.LitCount}, pomyłek {pz.Wrongs}, wybrana dynia od lewej {pz.TestNum(pz.TestSelected)}");
        return new PlanRunner.Step
        {
            Name = "dynie: klawisze, zdania i automat",
            Timeout = 150f,
            Init = () => { stage = 0; at = Now; order = null; },
            Run = () =>
            {
                var pz = Pz;
                if (pz == null) return PlanRunner.St.Running;
                if (!pz.Active)
                {
                    if (stage >= 13 || (stage >= 12 && (pz.TestWin || pz.Won))) { Note(pz, "wygrana (gracz już wstał)"); return PlanRunner.St.Done; }
                    Log("TEST-PZ", $"gracz nie siedzi przy stole (etap {stage})");
                    return PlanRunner.St.Failed;
                }
                if (Keys.SyntheticPending > 0 || pz.TestBusy || Now < at) return PlanRunner.St.Running;
                if (order == null)
                {
                    order = pz.TestOrder();
                    if (order.Count != 5) { Log("TEST-PZ", $"kolejność gry: {order.Count} pozycji"); return PlanRunner.St.Failed; }
                    Log("TEST-PZ", "kolejność gry (numery od lewej, tylko do świadomej pomyłki): " + string.Join(",", order.Select(pz.TestNum)));
                    Note(pz, "start");
                }
                switch (stage)
                {
                    case 0: R.Press(KeyCode.RightArrow, "strzałka w prawo"); stage = 1; at = Now + 2.5f; break;
                    case 1: R.Press(KeyCode.LeftArrow, "strzałka w lewo"); stage = 2; at = Now + 2.5f; break;
                    case 2: R.Press(Digit(pz, order.First(i => i != order[0])), "cyfra: zła dynia"); stage = 3; at = Now + 2f; break;
                    case 3: R.Press(Keys.Use, "Enter: zła dynia (nic nie świeci)"); stage = 4; at = Now + 4f; break;
                    case 4:
                    {
                        Note(pz, "po pierwszej pomyłce");
                        int cur = pz.TestNum(pz.TestSelected), want = pz.TestNum(order[0]);
                        if (cur != want) { R.Press(cur < want ? KeyCode.RightArrow : KeyCode.LeftArrow, "strzałka do dobrej dyni"); at = Now + 2f; break; }
                        R.Press(Keys.Use, "Enter: dobra dynia");
                        stage = 5; at = Now + 4f;
                        break;
                    }
                    case 5:
                        Note(pz, "po dobrej dyni");
                        R.Press(Digit(pz, order.First(i => i != order[0] && i != order[1])), "cyfra: zła dynia przy świecącej");
                        stage = 6; at = Now + 2f;
                        break;
                    case 6: R.Press(Keys.Use, "Enter: zła dynia (gasi)"); stage = 7; at = Now + 5f; break;
                    case 7: Note(pz, "po pomyłce gaszącej"); R.Press(Digit(pz, order[0]), "cyfra: dobra dynia"); stage = 8; at = Now + 2f; break;
                    case 8: R.Press(Keys.Use, "Enter: dobra dynia znowu"); stage = 9; at = Now + 4f; break;
                    case 9: Note(pz, "przed F1"); R.Press(Keys.Info1, "F1"); stage = 10; at = Now + 5f; break;
                    case 10: R.Press(Keys.Use, "Shift z Enterem (pierwsze)", KeyCode.LeftShift); stage = 11; at = Now + 4f; break;
                    case 11: R.Press(Keys.Use, "Shift z Enterem (drugie)", KeyCode.LeftShift); stage = 12; at = Now + 1f; autoAt = Now; break;
                    case 12:
                        if (pz.TestWin) { Note(pz, "wygrana"); stage = 13; break; }
                        if (Now - autoAt > 20f) { Note(pz, "automat bez wygranej po 20 s"); return PlanRunner.St.Failed; }
                        break;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static void CheckPumpkins(string[] seg, Action<bool, string> C)
    {
        int Find(Func<string, bool> f) => Array.FindIndex(seg, l => f(l));
        bool Said(string probe) => seg.Any(l => IsSay(l) && l.Contains(probe));
        string Line(int i, string after) => i >= 0 ? Tail(seg[i], after) : "BRAK";
        int seen = Find(l => l.Contains(" COL-SEEN ") && l.Contains("gra o strój do kolekcji"));
        C(seen >= 0 && Said("Na liście pojawiły się dynie na stole"), $"S19P SEEN: {Line(seen, "COL-SEEN")}; zdanie {(Said("Na liście pojawiły się dynie na stole") ? "powiedziane" : "BRAK")}");
        int name = Find(l => l.Contains(" TEST-PZ ") && l.Contains("w kuchni: dynie na liście"));
        C(name >= 0 && seg[name].Contains(Location17Strings.Get("oi.pumpkins_col")), "S19P NAME: " + Line(name, "w kuchni"));
        bool sit = seg.Any(l => l.Contains(" MINIGAME start: dynie"));
        C(sit && Said("Siedzisz przy pięciu dyniach"), $"S19P SIT: minigra {(sit ? "ruszyła" : "BRAK")}, zdanie wstępu {(Said("Siedzisz przy pięciu dyniach") ? "jest" : "BRAK")}");
        var l2r = seg.FirstOrDefault(l => l.Contains(" PUMPKINS kolejność od lewej"));
        ModLog.Line("TEST-INFO", "S19P L2R: " + (l2r != null ? Tail(l2r, "kolejność") : "brak"));
        int arrows = seg.Count(l => l.Contains(" PUMPKINS-KEY strzałka"));
        int digits = seg.Count(l => l.Contains(" PUMPKINS-KEY cyfra"));
        C(arrows >= 2 && digits >= 3 && Said("od lewej."), $"S19P SELECT: strzałek {arrows}, cyfr {digits}, zdanie o wybranej dyni {(Said("od lewej.") ? "jest" : "BRAK")}");
        int wrong = Find(l => l.Contains(" PUMPKINS kliknięcie") && l.Contains(": Wrong;"));
        C(wrong >= 0 && Said("nie ta. Nie świeci żadna"), $"S19P WRONG: {Line(wrong, "kliknięcie")}; zdanie {(Said("nie ta. Nie świeci żadna") ? "jest" : "BRAK")}");
        int lit = Find(l => l.Contains(" PUMPKINS kliknięcie") && l.Contains(": Lit;"));
        C(lit >= 0 && Said("świeci. Świeci 1 z 5"), $"S19P LIT: {Line(lit, "kliknięcie")}; zdanie {(Said("świeci. Świeci 1 z 5") ? "jest" : "BRAK")}");
        int reset = Find(l => l.Contains(" PUMPKINS kliknięcie") && l.Contains(": WrongReset;"));
        C(reset >= 0 && Said("Wszystkie zgasły"), $"S19P RESET: {Line(reset, "kliknięcie")}; zdanie {(Said("Wszystkie zgasły") ? "jest" : "BRAK")}");
        C(Said("Świeci 1 z 5: dynia"), $"S19P F1: odpowiedź o świecących {(Said("Świeci 1 z 5: dynia") ? "jest" : "BRAK")}");
        int autoGo = Find(l => l.Contains(" PUMPKINS-AUTO automat dyń rusza"));
        int autoClicks = seg.Count(l => l.Contains(" PUMPKINS kliknięcie") && l.Contains("(automat)"));
        int win = Find(l => l.Contains(" PUMPKINS kliknięcie") && l.Contains(": Win;"));
        C(autoGo >= 0 && autoClicks == 4 && win >= 0 && Said("Pięć z pięciu, wygrana"), $"S19P AUTO: {Line(autoGo, "automat")}; kliknięć automatu {autoClicks} (oczekiwane 4 od jednej świecącej); wygrana {(win >= 0 ? "jest" : "BRAK")}");
        int won = Find(l => l.Contains(" PUMPKINS wygrana według gry"));
        C(won >= 0 && seg[won].Contains("strój w zapisie strojów: tak") && Said("Strój za dynie trafił do kolekcji"), "S19P WIN: " + Line(won, "wygrana") + (Said("Strój za dynie trafił do kolekcji") ? "; zdanie jest" : "; zdanie BRAK"));
        int after = Find(l => l.Contains(" TEST-PZ ") && l.Contains("po wygranej: dynie na liście"));
        C(after >= 0 && seg[after].Contains("na liście nie"), "S19P LIST-AFTER: " + Line(after, "po wygranej"));
        int fails = seg.Count(l => l.Contains(" PUMPKINS-KEY") && (l.Contains("bez kliknięcia") || l.Contains(": Click:")));
        int stalled = seg.Count(l => l.Contains(" PUMPKINS-AUTO automat dyń zatrzymany"));
        C(fails == 0 && stalled == 0, $"S19P CLEAN: kliknięć bez skutku {fails}, zatrzymań automatu {stalled}");
    }

    private static bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

    private static string Tail(string l, string after)
    {
        int i = l.IndexOf(after, StringComparison.Ordinal);
        return i < 0 ? l : l.Substring(i);
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        var seg = Location7Solver.LocSegment(all, SceneKind.TwelfthLocationIndex);
        C(seg.Length > 0, $"S19 ENTRY [19]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        if (PumpkinVariant) { CheckPumpkins(seg, C); return; }
        bool variantKettle = FullPlayAutopilot.Variant("czajnik5"), variantLever = FullPlayAutopilot.Variant("dzwignie5");
        int saveIdx = Array.FindIndex(seg, l => l.Contains(" SAVE ") && l.Contains("gra zapisała postęp"));
        int saySave = saveIdx < 0 ? -1 : Array.FindIndex(seg, saveIdx, l => IsSay(l) && l.Contains("Gra zapisała postęp"));
        int covIdx = Array.FindIndex(seg, l => l.Contains(" COVERAGE "));
        var cont = seg.FirstOrDefault(l => l.Contains(" SAVE ") && l.Contains("plik Continue"));
        if (fromPrevious)
            C(saveIdx >= 0 && saySave >= 0 && (covIdx < 0 || covIdx > saySave), $"S19 SAVE: {(saveIdx >= 0 ? seg[saveIdx].Substring(seg[saveIdx].IndexOf(" SAVE ") + 1) : "BRAK rozpoznania zapisu przez mod")}; zdanie o zapisie {(saySave >= 0 ? "jest" : "BRAK")}; koniec zasięgu przed zdaniem {(covIdx >= 0 && covIdx < saySave ? "TAK" : "nie")}; plik Continue: {(cont != null ? "zapisany" : "-")}");
        else ModLog.Line("TEST-INFO", $"S19 SAVE (wejście z menu: gra nadpisuje tylko Continue, bez okienka): {(cont ?? seg.FirstOrDefault(l => l.Contains(" SAVE ")) ?? "brak wiersza")}");
        var start = seg.FirstOrDefault(l => l.Contains(" BEAT l17.start:"));
        string startBody = start != null ? Tail(start, "l17.start:").Substring(10).Trim() : null;
        string startProbe = startBody != null ? startBody.Substring(0, Math.Min(40, startBody.Length)) : null;
        bool startLost = startProbe != null && seg.Any(l => (l.Contains(" SAY-LOST ") || l.Contains(" SAY-STALE ")) && l.Contains(startProbe));
        bool startSaid = startProbe != null && seg.Any(l => IsSay(l) && l.Contains(startProbe));
        C(start != null && startSaid && !startLost, $"S19 START: pierwsze zdanie {(start == null ? "BRAK" : startSaid ? "powiedziane" : "NIE powiedziane")}{(startLost ? ", zgubione (SAY-LOST albo SAY-STALE)" : string.Empty)}");
        var firstWay = seg.FirstOrDefault(l => l.Contains(" TEST-WAY "));
        var band = seg.FirstOrDefault(l => l.Contains(" L17 ") && l.Contains("pas progu łazienki"));
        ModLog.Line("TEST-INFO", $"S19 FIRST-WAY: {(firstWay != null ? Tail(firstWay, "TEST-WAY") : "brak")}; {(band != null ? Tail(band, "pas progu") : "pas progu: brak wiersza")}");
        if (fromPrevious)
        {
            bool doorFirst = firstWay != null && firstWay.Contains("Bedroom-Toilet");
            C(!doorFirst, $"S19 THRESHOLD: pierwszy krok „Dalszej drogi” po wejściu łańcuchem {(doorFirst ? "przez drzwi łazienka–sypialnia (BŁĄD)" : "bez drzwi łazienki")}");
        }
        var kDone = seg.FirstOrDefault(l => l.Contains(" KETTLE ") && l.Contains("napełnianie skończone według gry"));
        int hits = seg.Count(l => l.Contains(" KETTLE ") && l.Contains("trafienie "));
        int disturbs = seg.Count(l => l.Contains(" TEST-DISTURB ") && l.Contains("czajnik"));
        int recov = seg.Count(l => l.Contains(" KETTLE ") && l.Contains("odzyskanie "));
        C(kDone != null && (!variantKettle || (hits >= 1 && disturbs >= 4 && recov >= 4)), $"S19 KETTLE: {(kDone != null ? kDone.Substring(kDone.IndexOf("napełnianie")) : "napełnianie nie skończone")}; zboczy trafienia {hits}, zakłóceń {disturbs}, odzyskań {recov}{(variantKettle ? " (wariant czajnik5: start i 4 odzyskania)" : string.Empty)}");
        var boil = seg.FirstOrDefault(l => l.Contains(" BEAT l17.boiled"));
        C(boil != null, $"S19 BOIL: {(boil != null ? "zdanie przy zagotowaniu" : "brak zdania o zagotowaniu")}; czekanie z pozostałym czasem: {seg.Count(l => l.Contains("TEST-WAY") && l.Contains("wait_boil"))} razy");
        var stir = seg.FirstOrDefault(l => l.Contains(" STIR ") && l.Contains("skończone według gry"));
        double stirS = -1;
        if (stir != null) { var m = Regex.Match(stir, @"po (\d+[.,]\d+) s"); if (m.Success) stirS = double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture); }
        C(stir != null && stirS >= 0 && stirS <= 6.0, $"S19 STIR: {(stir != null ? stir.Substring(stir.IndexOf("mieszanie")) : "mieszanie nie skończone")}");
        bool fall = seg.Any(l => l.Contains(" BEAT l17.mita_falls")), stand = seg.Any(l => l.Contains(" BEAT l17.mita_stands"));
        int noWay = seg.Count(l => IsSay(l) && l.Contains("Nie znajduję stąd dalszej drogi"));
        int aside = seg.Count(l => l.Contains(" L17 ") && l.Contains("na drodze marszu"));
        C(fall && stand && noWay == 0, $"S19 MITA: upadek {fall}, sen na stojąco {stand}, „Nie znajduję stąd dalszej drogi” {noWay}, odsunięć postaci {aside}");
        var win = seg.FirstOrDefault(l => l.Contains(" LEVER ") && l.Contains("wygrana według gry"));
        int succ = seg.Count(l => l.Contains(" LEVER ") && l.Contains("; sukces "));
        int lose = seg.Count(l => l.Contains(" LEVER ") && l.Contains("porażka według gry"));
        var maxFrame = seg.LastOrDefault(l => l.Contains(" LEVER ") && l.Contains("najdłuższa klatka"));
        C(win != null && lose == 0 && (!variantLever || succ >= 5), $"S19 LEVER: wygrana {(win != null)}, sukcesów {succ}, porażek {lose}{(variantLever ? " (wariant dzwignie5: 5 pod rząd)" : string.Empty)}; {(maxFrame != null ? maxFrame.Substring(maxFrame.IndexOf("najdłuższa")) : "-")}");
        bool passage = seg.Any(l => l.Contains(" BEAT l17.passage_open"));
        bool button = seg.Any(l => l.Contains("TEST-WAY") && l.Contains("l17:way:exit")) || seg.Any(l => l.Contains(" BEAT l17.wires"));
        C(passage && button, $"S19 DOOR: przejście otwarte {passage}, przycisk użyty (wyjście uzbrojone) {button}");
        bool next = all.Any(l => l.Contains($" LOCATION [{SceneKind.ThirteenthLocationIndex}] z [{SceneKind.TwelfthLocationIndex}]"));
        bool exitBeat = seg.Any(l => l.Contains(" BEAT l17.exit"));
        C(next && exitBeat, $"S19 EXIT: animacja wyjścia ze zdaniem {exitBeat}, następna scena [{SceneKind.ThirteenthLocationIndex}] {next}");
        var ids = new[] { "l17.mita_falls", "l17.mita_stands", "l17.lever_win", "l17.passage_open", "l17.exit" };
        bool heardOk = FullPlayAutopilot.WeightHeard(seg, all, ids, out string heardReport);
        C(heardOk, $"S19 WEIGHT: {heardReport}");
        var scenes = seg.Where(l => l.Contains(" L17-SCENES ")).Select(l => l.Substring(l.IndexOf("L17-SCENES"))).ToList();
        bool scenesOk = scenes.Count > 0;
        if (fromPrevious)
        {
            var late = scenes.Where(l => l.Contains("12 s po wejściu") || l.Contains("40 s po wejściu")).ToList();
            scenesOk = late.Count == 2 && late.All(l => l.Contains("inna scena rozgrywki wczytana: False") || l.Contains("pomijane: True"));
        }
        C(scenesOk, $"S19 SCENES: {string.Join(" | ", scenes)}");

    }
}
#endif
