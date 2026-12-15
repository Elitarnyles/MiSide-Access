#if FULL
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.Location20;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location20Solver
{
    private static readonly PlanRunner R = new("scena 22");
    private static bool _init;
    private static PlanRunner.Step _cur;
    private static float _curAt, _idleSince = -1f, _startSaidAt = -1f, _choiceSeen = -1f, _f1At = -1f;
    private static bool _choiceDone, _f1Done, _seriesKillSet, _doneCalled, _failSet;
    private static int _fails;
    private static string _failName;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails { get; private set; }
    public static float PlanEndedFor => 0f;

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string WayName => Localization.Strings.T("way.name");
    private static Location20Profile P => Location20Profile.Inst;

    private static void Init()
    {
        _init = true;
        bool seriesRun = FullPlayAutopilot.Variant("seria-bieg");
        bool seriesArena = FullPlayAutopilot.Variant("seria-arena");
        Location20Run.TestSeries = seriesRun ? 5 : 0;
        Location20Arena.TestSeries = seriesArena ? 5 : 0;
        Location20Arena.TestKillAfterSeries = seriesArena;
        Log("TEST-STEP", $"scena 22: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : SceneKind.FromPreviousScene ? "łańcuch Single" : "menu")}; wariant: {(seriesRun ? "seria biegów " : string.Empty)}{(seriesArena ? "seria areny " : string.Empty)}{(FullPlayAutopilot.Variant("pomiar22") ? "pomiar kadru ze zrzutami" : string.Empty)}");
    }

    public static void DumpState()
    {
        var p = P;
        R.DumpState(p == null ? null : $"bieg: {p.Run.Summary()}; arena: serie {string.Join("/", p.Arena.SeriesDone)}, porażki {string.Join("/", p.Arena.Deaths)}");
    }

    public static void Tick()
    {
        if (!_init) Init();
        if (Keys.SyntheticPending > 0) return;
        var p = P;
        if (p == null) return;
        if (FullPlayAutopilot.Variant("ctrl-km") && !_ctrlDone)
        {
            if (_doorBeatAt < 0f && SceneBeats.HasFired("l20.door")) _doorBeatAt = Now;
            if (_doorBeatAt > 0f && Now - _doorBeatAt >= 2.8f)
            {
                _ctrlDone = true;
                Keys.Inject(KeyCode.LeftControl);
                Log("TEST-STEP", "scena 22: lewy Ctrl 2,8 s po kroku 1 kluczowej chwili (jak w teście Lesa)");
            }
        }
        if (!_failSet && FullPlayAutopilot.Variant("porazka-bieg") && p.Run.Runs == 0)
        {
            _failSet = true;
            p.Run.TestWrongTurn = true;
            Log("TEST-STEP", "scena 22: pierwszy bieg z celową porażką (zły skręt)");
        }
        if (_cur != null)
        {
            PlanRunner.St r;
            try { r = _cur.Run(); } catch (Exception ex) { Log("TEST-STEP-FAIL", $"{_cur.Name}: {ex.GetType().Name}"); r = PlanRunner.St.Failed; }
            if (r == PlanRunner.St.Running && Now - _curAt > _cur.Timeout) { Log("TEST-STEP", $"{_cur.Name}: przekroczony czas"); r = PlanRunner.St.Failed; }
            if (r == PlanRunner.St.Running) return;
            if (r == PlanRunner.St.Failed && !_cur.Soft) { HardFails++; Log("TEST-STEP-FAIL", _cur.Name); }
            if (r == PlanRunner.St.Failed) { _fails = _cur.Name == _failName ? _fails + 1 : 1; _failName = _cur.Name; }
            else { _fails = 0; _failName = null; }
            if (_fails >= 12) { R.Abort($"krok „{_cur.Name}” nieudany {_fails} razy pod rząd"); DumpState(); }
            _cur = null;
            _idleSince = Now;
            return;
        }
        SeriesHooks(p);
        if (_doneCalled) return;
        if (ChoiceTick()) return;
        if (FullPlayAutopilot.Variant("tylko-start") && p.Run.StartedAt > 0f && !_doneCalled
            && ((_f1Done && SceneBeats.IsHeard("l20.door") && SceneBeats.IsHeard("l20.run")) || Now - p.Run.StartedAt > 45f))
        {
            _doneCalled = true;
            FullPlayAutopilot.Done("wariant tylko-start: ważna chwila i start biegu");
            return;
        }
        if (p.Run.Active && !_f1Done)
        {
            if (_f1At < 0f) _f1At = Now;
            if (Now - _f1At > (FullPlayAutopilot.Variant("ctrl-km") ? 32f : 14f) && (!FullPlayAutopilot.Variant("ctrl-km") || !Speech.ProtectedBusy())) { _f1Done = true; R.Press(Keys.Info1, "F1 w ucieczce"); Log("TEST-STEP", "F1 w ucieczce"); }
            return;
        }
        if (MinigameHost.Owns) { _idleSince = Now; return; }
        if (GameplayGate.Mode != GameplayMode.Walk || Locomotion.Active || Interact.Busy) { _idleSince = Now; return; }
        if (_startSaidAt < 0f)
        {
            if (_idleSince < 0f) _idleSince = Now;
            if (!SceneBeats.HasFired("l20.start") && Now - _idleSince < 15f) return;
            _startSaidAt = Now;
            Begin(R.WaitQuiet(12f));
            return;
        }
        if (R.Has(Location20Strings.Get("oi.vent_door"))) { Begin(R.Use(Location20Strings.Get("oi.vent_door"))); return; }
        if (R.Has(Location20Strings.Get("oi.arena_door"))) { Begin(R.Use(Location20Strings.Get("oi.arena_door"))); return; }
        if (R.Has(WayName)) { Begin(R.Go(WayName, soft: true, wait: 5f)); return; }
        if (_idleSince < 0f) _idleSince = Now;
        if (Now - _idleSince > 90f) { R.Abort("90 s bez celu do marszu w trybie chodzenia"); DumpState(); }
    }

    private static void Begin(PlanRunner.Step s)
    {
        _cur = s;
        _curAt = Now;
        Log("TEST-STEP", "scena 22: " + s.Name);
        try { s.Init(); } catch { }
    }

    private static bool ChoiceTick()
    {
        if (_choiceDone) return false;
        var q = KeyHintWatcher.VisibleComponent("Q");
        if (q == null) { _choiceSeen = -1f; return false; }
        string n;
        try { n = q.gameObject.name; } catch { return false; }
        if (n != "ChangeLeft") return false;
        if (_choiceSeen < 0f) _choiceSeen = Now;
        string said = KeyHintWatcher.LastHint;
        double? end = said == null ? null : Speech.RawEndOf(said);
        if (end == null && Now - _choiceSeen < 6f) return true;
        if (end != null && Speech.Clock < end.Value + 0.45) return true;
        try { q.KeyDown(); Log("TEST-SIM", $"wybór ręki: Q gry (KeyDown) 0,45 s po zdaniu moda: {said}"); } catch (Exception ex) { ModLog.Call("KeyDown Q (wybór)", ex); }
        _choiceDone = true;
        return true;
    }

    private static void SeriesHooks(Location20Profile p)
    {
        if (Location20Run.TestSeries <= 0) return;
        if (!_seriesKillSet && p.Run.SeriesDone >= Location20Run.TestSeries && !p.RestartPending && !p.Run.Active)
        {
            _seriesKillSet = true;
            p.Run.TestWrongTurn = true;
            Log("TEST-STEP", "seria biegów skończona: następny bieg z celową porażką (automat zatrzymany, zły skręt)");
        }
        if (_seriesKillSet && p.Kills > 0 && p.RunStopped && !_doneCalled)
        {
            _doneCalled = true;
            Log("TEST-STEP", $"seria biegów: po celowej porażce automat doprowadził bieg do końca; {p.Run.Summary()}");
            FullPlayAutopilot.Done("seria biegów skończona (pięć biegów, celowa porażka, bieg do końca)");
        }
    }

    private static bool _ctrlDone;
    private static float _doorBeatAt = -1f;

    private static void KeyMomentChecks(string[] seg, string[] all, Action<bool, string> C, bool ctrl)
    {
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Text(string id)
        {
            var b = seg.FirstOrDefault(l => l.Contains(" BEAT " + id + ":"));
            if (b == null) return null;
            int s = b.IndexOf(" BEAT " + id + ":", StringComparison.Ordinal) + (" BEAT " + id + ":").Length;
            int e = b.LastIndexOf(" (lokacja", StringComparison.Ordinal);
            string t = (e > s ? b.Substring(s, e - s) : b.Substring(s)).Trim();
            return t.Length > 40 ? t.Substring(0, 40) : t;
        }
        string door = Text("l20.door"), stand = Text("l20.stand"), run = Text("l20.run");
        double ds = FullPlayAutopilot.WeightLatency(seg, "l20.door", true);
        var pose1 = seg.FirstOrDefault(l => l.Contains(" L20-POSE ") && l.Contains("krok 1"));
        bool kneel1 = pose1 != null && pose1.Contains(": Kneel");
        C(ds >= 0 && ds <= 0.2 && pose1 != null, FormattableString.Invariant($"S22 KM-STEP1: początek {ds:F1} s po zdarzeniu (≤ 0,2); {(pose1 != null ? Tail(pose1, "L20-POSE") : "BRAK L20-POSE kroku 1")}"));
        if (ctrl)
        {
            var ret = seg.FirstOrDefault(l => l.Contains(" SAY-KM ") && l.Contains("wraca raz") && door != null && l.Contains(door));
            var rep = Array.FindIndex(seg, l => l.Contains(" SAY-TEST ") && l.Contains("(powtórka)") && door != null && l.Contains(door));
            bool heard = all.Any(l => l.Contains(" WEIGHT-HEARD l20.door:"));
            C(ret != null && rep >= 0 && heard, $"S22 KM-RETURN: {(ret != null ? "SAY-KM: wraca raz" : "BRAK SAY-KM")}, powtórka w mowie {(rep >= 0 ? "tak" : "BRAK")}, opis {(heard ? "wybrzmiał w całości" : "NIE wybrzmiał")}");
        }
        bool standBeat = stand != null;
        bool standHeard = all.Any(l => l.Contains(" WEIGHT-HEARD l20.stand:"));
        var pose2 = seg.FirstOrDefault(l => l.Contains(" L20-POSE ") && (l.Contains("krok 2") || l.Contains("krok 2 nie pada") || l.Contains("nie pada")));
        var variant = seg.FirstOrDefault(l => l.Contains(" L20-POSE krok 2: wariant"));
        bool poolSaid = variant != null && variant.Contains("z kałużą");
        if (kneel1) C(standBeat && standHeard && (poolSaid || (variant != null && variant.Contains("zasłona"))), $"S22 KM-STEP2: {(standBeat ? "krok 2 padł" : "BRAK kroku 2")}, {(standHeard ? "wybrzmiał" : "NIE wybrzmiał")}; {(variant != null ? Tail(variant, "L20-POSE") : "BRAK wariantu")}; {(pose2 != null ? Tail(pose2, "L20-POSE") : "-")}");
        else ModLog.Line("TEST-INFO", "S22 KM-STEP2: krok 1 bez klęczenia (postać stała w chwili decyzji): krok 2 nie pada; " + (pose1 != null ? Tail(pose1, "L20-POSE") : "-"));
        int iDoor = door == null ? -1 : Array.FindIndex(seg, l => l.Contains(" SAY-TEST ") && l.Contains(door) && !l.Contains("(powtórka)"));
        int iStand = stand == null ? -1 : Array.FindIndex(seg, l => l.Contains(" SAY-TEST ") && l.Contains(stand));
        int iRun = run == null ? -1 : Array.FindIndex(seg, l => l.Contains(" SAY-TEST ") && l.Contains(run));
        string autoShort = Location20Strings.Get("run.auto_short") ?? "@@";
        int autoSep = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains(autoShort));
        bool runAuto = iRun >= 0 && seg[iRun].Contains(Location20Strings.Get("run.auto_tail") ?? "@@");
        bool order = iDoor >= 0 && iRun > iDoor && (!standBeat || (iStand > iDoor && iRun > iStand));
        C(order && autoSep == 0 && runAuto, $"S22 KM-ORDER: drzwi {iDoor}, krok 2 {iStand}, bieg {iRun} (wiersze odcinka); bieg razem z automatem {(runAuto ? "tak" : "NIE")}, osobnych zdań o automacie {autoSep}");
        int st = Location15Solver.KeyMomentStacked(seg, "l20.door", out string first);
        int st2 = standBeat ? Location15Solver.KeyMomentStacked(seg, "l20.stand", out string first2) : 0;
        C(st == 0 && st2 <= 0, $"S22 KM-NOSTACK: innych zdań w czasie kroku 1 {st}{(first != null ? ": " + first : string.Empty)}, w czasie kroku 2 {st2}");
        var kmWait = seg.Where(l => l.Contains(" SAY-KM ") && l.Contains("[dialogue]") && l.Contains("zostaje i padnie po niej")).Select(l => { int i = l.IndexOf("po niej: ", StringComparison.Ordinal); return i < 0 ? null : l.Substring(i + 9).Trim(); }).Where(x => !string.IsNullOrEmpty(x)).ToList();
        int dlgStale = seg.Count(l => l.Contains(" SAY-STALE [dialogue]") && l.Contains("kluczowej chwili"));
        int dlgSaid = kmWait.Count(k => seg.Any(l => l.Contains(" SAY-TEST [dialogue]") && l.Contains(k.Length > 30 ? k.Substring(0, 30) : k)));
        if (ctrl) C(dlgStale == 0 && dlgSaid == kmWait.Count, $"S22 KM-DLG: kwestii czekających za kluczową chwilą przy Ctrl {kmWait.Count}, padło po niej {dlgSaid}, przepadło {dlgStale}");
        var occ = seg.FirstOrDefault(l => l.Contains(" L20-OCC "));
        double Vol(string l, string after)
        {
            var m = System.Text.RegularExpressions.Regex.Match(l, after + @" (\d+\.\d+)×(\d+\.\d+)×(\d+\.\d+)");
            if (!m.Success) return -1;
            double x = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), y = double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), z = double.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
            return x * y * z;
        }
        double vAll = occ != null ? Vol(occ, "ze wszystkich rendererów") : -1, vMesh = occ != null ? Vol(occ, "z samych siatek") : -1;
        C(occ != null && vMesh > 0 && vMesh <= vAll && !occ.Contains("ZEPSUTY"), FormattableString.Invariant($"S22 OCC: pudło piły z siatek {vMesh:F3} m³ wobec wszystkich rendererów {vAll:F3} m³; {(occ != null ? Tail(occ, "L20-OCC") : "BRAK L20-OCC")}"));
        int wsRun = Array.FindIndex(seg, l => l.Contains(" WEIGHT-START l20.run:"));
        C(wsRun < 0 || (iRun >= 0 && wsRun > iRun), $"S22 NOFALSE-START: WEIGHT-START biegu w wierszu {wsRun}, zdanie o biegu w mowie w wierszu {iRun}");
        var poses = seg.Where(l => l.Contains(" L20-POSE T+")).Select(l => Tail(l, "L20-POSE")).ToList();
        ModLog.Line("TEST-INFO", $"S22 POSE: wierszy {poses.Count}; " + string.Join(" | ", poses.Where((x, i) => i % 4 == 0).Take(8)));
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        int index = SceneKind.FifteenthLocationIndex;
        var seg = Location7Solver.LocSegment(all, index);
        C(seg.Length > 0, $"S22 ENTRY [{index}]{(fromPrevious ? " z poprzedniej sceny (łańcuch)" : " wczytana wprost (Kontynuuj)")}");
        if (seg.Length == 0) return;
        bool Has(string s) => seg.Any(l => l.Contains(s));
        int Count(string s) => seg.Count(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        bool seriesRun = FullPlayAutopilot.Variant("seria-bieg");
        bool seriesArena = FullPlayAutopilot.Variant("seria-arena");
        C(!Has(" HOLD-ON "), $"S22 NOHOLD: zatrzymań postaci {Count(" HOLD-ON ")}");
        C(Has(" BEAT l20.start:"), "S22 START: opis korytarza " + (Has(" BEAT l20.start:") ? "padł" : "BRAK"));
        bool w = FullPlayAutopilot.WeightHeard(seg, all, new[] { "l20.saw", "l20.door", "l20.run" }, out string wr);
        C(w, $"S22 WEIGHT: {wr}");
        double sawEnd = FullPlayAutopilot.WeightLatency(seg, "l20.saw", false);
        double doorStart = FullPlayAutopilot.WeightLatency(seg, "l20.door", true);
        double doorEnd = FullPlayAutopilot.WeightLatency(seg, "l20.door", false);
        double runEnd = FullPlayAutopilot.WeightLatency(seg, "l20.run", false);
        bool km = seg.Any(l => l.Contains(" BEAT l20.door:") && l.Contains("kluczowa chwila"));
        bool ctrl = FullPlayAutopilot.Variant("ctrl-km");
        double doorMax = km ? (ctrl ? 20.0 : 9.5) : 9.5, runMax = km ? 40.0 : 13.5;
        C(sawEnd >= 0 && sawEnd <= 6.0 && doorStart >= 0 && doorStart <= (km ? 0.2 : 1.2) && doorEnd >= 0 && doorEnd <= doorMax && runEnd >= 0 && runEnd <= runMax,
            FormattableString.Invariant($"S22 LATENCY: piła koniec {sawEnd:F1} s (≤ 6,0), drzwi początek {doorStart:F1} s (≤ {(km ? 0.2 : 1.2):F1}), koniec {doorEnd:F1} s (≤ {doorMax:F1}), bieg koniec {runEnd:F1} s (≤ {runMax:F1}) po swoich zdarzeniach"));
        int preempts = seg.Count(l => l.Contains(" SAY-PREEMPT "));
        ModLog.Line("TEST-INFO", $"S22 PREEMPT: ucięć zaległości przez zdanie wagi z pierwszeństwem {preempts}");
        bool all22 = FullPlayAutopilot.WeightsAll(seg, all, km ? 40.0 : 15.0, out string all22r);
        C(all22, $"S22 WEIGHT-ALL: {all22r}");
        if (km) KeyMomentChecks(seg, all, C, ctrl);
        var body = seg.FirstOrDefault(l => l.Contains(" L20-BODY "));
        C(body != null && body.Contains("W KADRZE"), $"S22 BODY: {(body != null ? Tail(body, "L20-BODY") : "brak decyzji o kadrze")}");
        int views = Count(" L20-VIEW ");
        C(views >= 40, $"S22 VIEW: wierszy pomiaru kadru {views}");
        int vis = seg.Count(l => l.Contains(" L20-VIS ") && l.Contains("[2]"));
        ModLog.Line("TEST-INFO", $"S22 VIS: obraz przed okrzykiem gracza {(vis > 0 ? "doklejony do kwestii [2]" : "bez kwestii (osobno)")}");
        int starts = Count(" RUN-START ");
        int kills = Count(" RUN-KILL ");
        int dmg = Count(" RUN-DAMAGE ");
        int series = Count(" RUN-SERIES ");
        int notTaken = seg.Count(l => l.Contains(" RUN-KEY ") && l.Contains("NIE przyjęte"));
        int sideHit = seg.Count(l => l.Contains(" RUN-SIDE ") && l.Contains("Z UDERZENIEM"));
        bool stop = seg.Any(l => l.Contains(" RUN-FINISH ") && l.Contains("bieg stop"));
        if (seriesRun)
        {
            C(series == 5, $"S22 RUN-SERIES: biegów serii do końca {series} z 5");
            C(kills == 1 && seg.Any(l => l.Contains(" RUN-KILL ") && l.Contains("Kill End")), $"S22 RUN-KILL: porażek {kills} (oczekiwana jedna celowa, Kill End)");
            C(seg.Any(l => l.Contains(" RUN-AUTO ") && l.Contains("po celowej porażce")), "S22 RUN-BACK: automat znów prowadzi po celowej porażce");
            C(dmg == 0, $"S22 RUN-DAMAGE: obrażeń {dmg}");
            C(Has(" BEAT l20.saw.r"), "S22 RUN-SHORT: krótkie zdanie po powrocie gry " + (Has(" BEAT l20.saw.r") ? "padło" : "BRAK"));
        }
        else if (FullPlayAutopilot.Variant("porazka-bieg"))
        {
            bool realRestart = seg.Any(l => l.Contains(" RUN-RESTART ") && !l.Contains("seria testowa"));
            C(kills == 1 && dmg == 0 && realRestart && Has(" BEAT l20.restart:") && Has(" BEAT l20.saw.r2:") && Has(" BEAT l20.run.r2:"),
                $"S22 RUN-FAIL: porażek {kills} (oczekiwana jedna celowa), obrażeń {dmg}, powrót gry {(realRestart ? "tak" : "BRAK")}, zdanie o powrocie {(Has(" BEAT l20.restart:") ? "tak" : "BRAK")}, krótkie zdania drugiej próby {(Has(" BEAT l20.saw.r2:") && Has(" BEAT l20.run.r2:") ? "tak" : "BRAK")}");
            int kSay = Array.FindIndex(seg, l => l.Contains(" SAY-TEST ") && l.Contains(Location20Strings.Get("run.kill_end") ?? "@@"));
            int rSay = Array.FindIndex(seg, l => l.Contains(" SAY-TEST ") && l.Contains(Location20Strings.Get("run.restart") ?? "@@"));
            int sSay = Array.FindIndex(seg, l => l.Contains(" SAY-TEST ") && l.Contains(Location20Strings.Get("b.saw_short") ?? "@@"));
            int uSay = Array.FindIndex(seg, l => l.Contains(" SAY-TEST ") && l.Contains(Location20Strings.Get("b.run_short") ?? "@@"));
            C(kSay >= 0 && rSay > kSay && sSay > rSay && uSay > sSay, $"S22 RUN-ORDER: porażka {kSay}, powrót {rSay}, piła znowu {sSay}, bieg znowu {uSay} (wiersze odcinka)");
            int late = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("(powtórka)") && (l.Contains(Location20Strings.Get("run.kill_end") ?? "@@") || l.Contains(Location20Strings.Get("run.restart") ?? "@@")));
            C(late == 0, $"S22 RUN-STALE: zdania o porażce i powrocie jako powtórka: {late}");
        }
        else
        {
            C(kills == 0 && dmg == 0, $"S22 RUN: biegów {starts}, porażek {kills}, obrażeń {dmg}");
        }
        if (!FullPlayAutopilot.Variant("tylko-start"))
            C(stop, "S22 RUN-FINISH: " + (stop ? Tail(seg.First(l => l.Contains(" RUN-FINISH ") && l.Contains("bieg stop")), "RUN-FINISH") : "brak zatrzymania na końcu biegu"));
        C(notTaken == 0 && sideHit == 0, $"S22 RUN-KEYS: naciśnięć nieprzyjętych {notTaken}, przeszkód z uderzeniem {sideHit}");
        ModLog.Line("TEST-INFO", $"S22 RUN-INFO: {string.Join(" | ", seg.Where(l => l.Contains(" RUN-FINISH ") || l.Contains(" RUN-START ")).Select(l => Tail(l, "RUN-")).Take(12))}");
        if (seriesRun || FullPlayAutopilot.Variant("tylko-start")) return;
        C(Has(" BEAT l20.landed:"), "S22 LAND: " + (Has(" BEAT l20.landed:") ? "lądowanie opisane" : "BRAK lądowania"));
        C(Has("drzwi z kraty przed areną otwarte"), "S22 DOOR: drzwi areny " + (Has("drzwi z kraty przed areną otwarte") ? "otwarte" : "NIE otwarte"));
        bool wa = FullPlayAutopilot.WeightHeard(seg, all, new[] { "l20.arena_in", "l20.knives", "l20.phase1", "l20.phase2", "l20.phase3", "l20.fall" }, out string war);
        C(wa, $"S22 ARENA-WEIGHT: {war}");
        C(seg.Any(l => l.Contains(" TEST-SIM ") && l.Contains("wybór ręki")), "S22 CHOICE: wybór ręki Q po zdaniu moda");
        for (int ph = 1; ph <= 2; ph++)
        {
            int k = ph;
            bool done = seg.Any(l => l.Contains(" ARENA-PHASE ") && l.Contains($"PlayerUseSwitch: faza {k} DONE"));
            C(done, $"S22 ARENA-{k}: dźwignia " + (done ? "pociągnięta" : "BRAK"));
        }
        C(Has("faza 3 DONE"), "S22 ARENA-3: " + (Has("faza 3 DONE") ? "upadek z mostu" : "BRAK końca części trzeciej"));
        int deaths = seg.Count(l => l.Contains(" ARENA-DEATH ") && l.Contains("(PlayerDeath)"));
        int spotted = seg.Count(l => l.Contains(" ARENA-DEATH ") && l.Contains("zauważony") && l.Contains("automat prowadził"));
        if (seriesArena)
        {
            for (int ph = 1; ph <= 3; ph++)
            {
                int k = ph;
                int done = seg.Count(l => l.Contains(" ARENA-SERIES ") && l.Contains($"część {k}, przejście"));
                int test = seg.Count(l => l.Contains(" ARENA-DEATH ") && l.Contains($"faza {k}:") && l.Contains("celowa porażka testu"));
                int bad = seg.Count(l => l.Contains(" ARENA-DEATH ") && l.Contains($"faza {k}:") && l.Contains("(PlayerDeath)") && l.Contains("automat prowadził"));
                C(done == 5 && test == 1 && bad == 0, $"S22 ARENA-SERIES-{k}: przejść serii {done} z 5, celowych porażek {test}, porażek automatu {bad}");
            }
        }
        else C(deaths == 0 && spotted == 0, $"S22 ARENA: porażek {deaths}, zauważeń przy automacie {spotted}");
        ModLog.Line("TEST-INFO", $"S22 ARENA-MARGIN: {string.Join(" | ", seg.Where(l => l.Contains(" ARENA-MARGIN ")).Select(l => Tail(l, "ARENA-MARGIN")).Take(20))}");
        C(Has(" BEAT l20.vent:") && Has(" BEAT l20.vent_exit:"), $"S22 VENT: wejście {(Has(" BEAT l20.vent:") ? "tak" : "BRAK")}, wyjście {(Has(" BEAT l20.vent_exit:") ? "tak" : "BRAK")}");
        bool ring = all.Any(l => l.Contains(" BEAT l20.ring:"));
        C(ring, "S22 RING: " + (ring ? "zdanie o dłoni padło" : "BRAK"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły"));
        C(exc == 0, $"S22 EXC: wyjątków i łatek, które nie weszły: {exc}");
        int loc14 = Array.FindIndex(all, l => l.Contains($" LOCATION [{SceneKind.SixteenthLocationIndex}] z [{index}]"));
        int un22 = loc14 < 0 ? -1 : Array.FindIndex(all, loc14, l => l.Contains($" SCENE-UNLOAD [{index}]"));
        C(loc14 >= 0 && un22 >= 0, $"S22 CHAIN-14: przejście {(loc14 >= 0 ? Tail(all[loc14], "LOCATION") : "BRAK")}; rozładowanie sceny 22 {(un22 >= 0 ? "jest" : "BRAK")}");
    }
}
#endif
