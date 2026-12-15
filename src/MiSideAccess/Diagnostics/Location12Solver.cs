#if FULL
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.Location12;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location12Solver
{
    private static readonly PlanRunner R = new("scena 14");
    private static bool _init;
    private static PlanRunner.Step _cur;
    private static float _curAt, _idleSince = -1f, _startSaidAt = -1f, _scaredAt = -1f, _frozenAt = -1f, _gAt = -1f, _f1At = -1f;
    private static bool _gDone, _frontDone, _f1Done, _doneCalled;
    private static int _fails, _questions;
    private static string _failName;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails { get; private set; }

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string WayName => Localization.Strings.T("way.name");
    private static Location12Profile P => Location12Profile.Inst;

    private static void Init()
    {
        _init = true;
        bool series = FullPlayAutopilot.Variant("seria-poscig");
        Location12Chase.TestSeries = series ? 5 : 0;
        Location12Chase.TestKillAfterSeries = series;
        Location12Profile.TestWallStand = FullPlayAutopilot.Variant("plecy");
        Log("TEST-STEP", $"scena 14: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : SceneKind.FromPreviousScene ? "łańcuch Single" : "menu")}; wariant: {(series ? "seria pościgu " : string.Empty)}{(Location12Profile.TestWallStand ? "plecy przy ścianie " : string.Empty)}{(FullPlayAutopilot.Variant("pomiar14") ? "pomiar kadru ze zrzutami" : string.Empty)}");
    }

    private static Location12Profile.Stage _stage = (Location12Profile.Stage)(-1);
    private static float _stageAt = -1f, _sceneAt = -1f;

    private static float StageLimit(Location12Profile.Stage s) => s switch
    {
        Location12Profile.Stage.Chase => 360f,
        Location12Profile.Stage.PreChase => 150f,
        Location12Profile.Stage.Frozen => 60f,
        _ => 150f,
    };

    private static bool StageStalled(Location12Profile.Stage cur)
    {
        if (R.Aborted) return true;
        if (_sceneAt < 0f) _sceneAt = Now;
        if (Now - _sceneAt > 840f) { R.Abort("scena 14 trwa ponad 840 s"); DumpState(); return true; }
        if (cur != _stage) { _stage = cur; _stageAt = Now; return false; }
        if (Now - _stageAt <= StageLimit(cur)) return false;
        R.Abort($"etap {cur} trwa ponad {StageLimit(cur):F0} s");
        DumpState();
        return true;
    }

    public static void DumpState()
    {
        var p = P;
        R.DumpState(p == null ? null : $"etap {p.Cur}; pościg: seria {p.Chase.SeriesDone}, złapań {p.Chase.Kills}, automat {p.Chase.AutoOn}");
    }

    public static void Tick()
    {
        if (!_init) Init();
        if (Keys.SyntheticPending > 0) return;
        var p = P;
        if (p == null) return;
        if (StageStalled(p.Cur)) return;
        if (FullPlayAutopilot.Variant("tylko-wejscie14") && !_doneCalled && p.Cur >= Location12Profile.Stage.Search)
        {
            _doneCalled = true;
            FullPlayAutopilot.Done("wariant tylko-wejscie14: wejście i przerywnik sceny 14");
            return;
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
            if (_then != null) { var t = _then; _then = null; try { t(); } catch (Exception ex) { Log("TEST-STEP-FAIL", $"krok po marszu: {ex.GetType().Name}"); } }
            return;
        }
        if (ChoiceReader.Open)
        {
            _questions++;
            Begin(R.Choose("pytanie " + _questions, () => 0));
            return;
        }
        if (p.Freeze.Active)
        {
            if (_frozenAt < 0f) _frozenAt = Now;
            if (Now - _frozenAt > 4f && (_gAt < 0f || Now - _gAt > 4f))
            {
                _gAt = Now;
                R.Press(Keys.RemoteUse, "G w zamrożeniu");
                Log("TEST-STEP", "scena 14: G w zamrożeniu");
            }
            return;
        }
        if (p.Chase.Active)
        {
            if (!_f1Done && p.Chase.Hunting)
            {
                if (_f1At < 0f) _f1At = Now;
                if (Now - _f1At > 8f) { _f1Done = true; R.Press(Keys.Info1, "F1 w pościgu"); Log("TEST-STEP", "F1 w pościgu"); }
            }
            _idleSince = Now;
            return;
        }
        if (MinigameHost.Owns) { _idleSince = Now; return; }
        if (GameplayGate.Mode != GameplayMode.Walk || Locomotion.Active || Interact.Busy) { _idleSince = Now; return; }
        if (_startSaidAt < 0f)
        {
            if (_idleSince < 0f) _idleSince = Now;
            if (!SceneBeats.HasFired("l12.start") && Now - _idleSince < 15f) return;
            _startSaidAt = Now;
            Begin(R.WaitQuiet(12f));
            return;
        }
        switch (p.Cur)
        {
            case Location12Profile.Stage.Entry:
            case Location12Profile.Stage.ExitKitchen:
                Begin(Way());
                return;
            case Location12Profile.Stage.Search:
                if (FullPlayAutopilot.Variant("pomiar14") && !_frontDone && R.Has(Location12Strings.Get("oi.exit_door")))
                {
                    _frontDone = true;
                    Begin(R.Go(Location12Strings.Get("oi.exit_door"), soft: true));
                    _then = () => Begin(R.Use(Location12Strings.Get("oi.exit_door")));
                    return;
                }
                Begin(Way());
                return;
            case Location12Profile.Stage.Scared:
                if (_scaredAt < 0f) _scaredAt = Now;
                if (Now - _scaredAt < 4f) return;
                if (Location12Profile.TestWallStand) { Begin(Way()); return; }
                if (!_gDone)
                {
                    _gDone = true;
                    Begin(R.Select(p.GirlDef.Name, wait: 5f, soft: true));
                    _then = () => { R.Press(Keys.RemoteUse, "G na postaci w drzwiach"); Log("TEST-STEP", "scena 14: G na postaci w drzwiach"); };
                    return;
                }
                if (Now - _scaredAt > 12f) Begin(Way());
                return;
            case Location12Profile.Stage.TpWait:
                if (R.Has(WayName) && p.TpSpotKnown) { Begin(Way()); return; }
                return;
            case Location12Profile.Stage.Teddy:
                GoThen(() => Begin(R.Use(Location12Strings.Get("oi.teddy"))));
                return;
            case Location12Profile.Stage.Give:
            case Location12Profile.Stage.Questions:
                if (!p.CharacterUsable) { if (Now - _idleSince > 60f) { R.Abort("60 s bez okna pytań i bez możliwości użycia postaci"); DumpState(); } return; }
                GoThen(() => Begin(R.Use(p.GirlDef.Name)));
                return;
        }
        if (_idleSince < 0f) _idleSince = Now;
        if (Now - _idleSince > 120f) { R.Abort($"120 s bez celu w etapie {p.Cur}"); DumpState(); }
    }

    private static Action _then;

    private static bool WayIsDoor()
    {
        Targets.RefreshNow();
        var t = Targets.All.FirstOrDefault(x => x.GameWay != null);
        return t?.GameWay?.Door != null;
    }

    private static PlanRunner.Step Way() => WayIsDoor() ? R.Pass(WayName, soft: true, wait: 5f) : R.Go(WayName, soft: true, wait: 5f);

    private static void GoThen(Action then)
    {
        bool door = WayIsDoor();
        Begin(Way());
        if (!door) _then = then;
    }

    private static void Begin(PlanRunner.Step s)
    {
        _cur = s;
        _curAt = Now;
        Log("TEST-STEP", "scena 14: " + s.Name);
        try { s.Init(); } catch { }
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        int index = SceneKind.SixteenthLocationIndex;
        var seg = Location7Solver.LocSegment(all, index);
        C(seg.Length > 0, $"S14 ENTRY [{index}]{(fromPrevious ? " z poprzedniej sceny (łańcuch)" : " wczytana wprost (Kontynuuj)")}");
        if (seg.Length == 0) return;
        bool Has(string s) => seg.Any(l => l.Contains(s));
        int Count(string s) => seg.Count(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        C(Has(" BEAT l12.start:"), "S14 START: opis wejścia " + (Has(" BEAT l12.start:") ? "padł" : "BRAK"));
        C(Has(" BEAT l12.hide:"), "S14 HIDE: przerywnik " + (Has(" BEAT l12.hide:") ? "opisany" : "BRAK"));
        if (FullPlayAutopilot.Variant("tylko-wejscie14"))
        {
            int exc0 = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
            C(exc0 == 0, $"S14 EXC: wyjątków i łatek, które nie weszły: {exc0}");
            return;
        }
        ModLog.Line("TEST-INFO", $"S14 VIEW: wierszy pomiaru kadru {Count(" L12-VIEW ")}; zdania przerywnika: {string.Join(", ", new[] { "l12.cs_crawl", "l12.cs_sniff", "l12.cs_sit", "l12.cs_mita", "l12.cs_knife", "l12.cs_exit", "l12.cs_end" }.Where(id => Has(" BEAT " + id + ":")))}");
        C(Has("postać w drzwiach: gra czeka na spojrzenie"), "S14 SCARE: " + (Has("postać w drzwiach: gra czeka na spojrzenie") ? "strach w drzwiach" : "BRAK strachu"));
        C(Has("gra zarejestrowała spojrzenie"), "S14 LOOK: " + (Has("gra zarejestrowała spojrzenie") ? "spojrzenie zarejestrowane" : "BRAK"));
        C(Has(" L12-STAGE przeniesienie:"), "S14 TP: " + (Has(" L12-STAGE przeniesienie:") ? Tail(seg.First(l => l.Contains(" L12-STAGE przeniesienie:")), "L12-STAGE") : "BRAK przeniesienia"));
        if (FullPlayAutopilot.Variant("plecy"))
            C(Has(" L12-TP-WAIT ") && Has(" L12-STAGE przeniesienie:"), "S14 TP-WAIT: " + (Has(" L12-TP-WAIT ") ? Tail(seg.First(l => l.Contains(" L12-TP-WAIT ")), "L12-TP-WAIT") : "BRAK czekania na wolne miejsce"));
        C(Has(" BEAT l12.teddy:"), "S14 TEDDY: " + (Has(" BEAT l12.teddy:") ? "rzecz wzięta" : "BRAK"));
        C(Has("ruch wrócił po"), "S14 FREEZE: " + (Has("ruch wrócił po") ? Tail(seg.First(l => l.Contains("ruch wrócił po")), "L12-FREEZE") : "BRAK powrotu ruchu"));
        C(Has(" BEAT l12.give:"), "S14 GIVE: " + (Has(" BEAT l12.give:") ? "oddane" : "BRAK"));
        C(Has("pytań zadanych 3"), "S14 QUESTIONS: " + (Has("pytań zadanych 3") ? "trzy pytania" : "BRAK trzeciego pytania"));
        bool w = FullPlayAutopilot.WeightsAll(seg, all, 15.0, out string wr);
        C(w, $"S14 WEIGHT: {wr}");
        int StaleRepeats(string id, string key)
        {
            string text = Location12Strings.Get(key);
            if (string.IsNullOrEmpty(text)) return 0;
            int at = text.IndexOf("{0}", StringComparison.Ordinal);
            if (at >= 0) text = text.Substring(text.IndexOf(' ', at));
            int st = Array.FindIndex(seg, l => l.Contains(" WEIGHT-STALE " + id + ":"));
            if (st < 0) return 0;
            return seg.Skip(st + 1).Count(l => l.Contains(" SAY-TEST ") && l.Contains("(powtórka)") && l.Contains(text));
        }
        int stalePrev = StaleRepeats("l12.dark", "b.dark") + StaleRepeats("l12.cs_end", "b.cs_end");
        C(stalePrev == 0, $"S14 STALE: powtórki zdań o ciemności i o postaci na kanapie po zmianie stanu: {stalePrev}");
        int sightDup = seg.Count(l => l.Contains(" SIGHT ") && l.Contains("zdanie (") && l.Contains("stoi w drzwiach"));
        ModLog.Line("TEST-INFO", $"S14 SIGHT-DUP: zdań o zobaczeniu postaci w drzwiach obok zdania wagi: {sightDup}; w pościgu: {seg.Count(l => l.Contains(" SIGHT ") && l.Contains("zdanie (") && l.Contains(Location12Strings.Get("a.chase") ?? "@@"))}");
        var neck = seg.FirstOrDefault(l => l.Contains(" L12-BEAT ") && (l.Contains("długa szyja w kadrze") || l.Contains("samo zdanie o obrocie")));
        ModLog.Line("TEST-INFO", $"S14 NECK: {(neck != null ? Tail(neck, "L12-BEAT") : "brak")}");
        int distorted = seg.Count(l => l.Contains(" DLG3D-SPOKEN "));
        C(distorted > 0 && seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains(Location12Strings.Get("s.distorted") ?? "@@")), $"S14 SPOKEN: kwestii w zwykłej pisowni do mowy {distorted}, zdanie o zniekształconych napisach {(seg.Any(l => l.Contains(Location12Strings.Get("s.distorted") ?? "@@")) ? "padło" : "BRAK")}");
        int kills = Count(" CHASE-KILL ");
        int testKills = seg.Count(l => l.Contains(" CHASE-KILL ") && l.Contains("celowa porażka testu"));
        C(Has("pościg ruszył"), "S14 CHASE-START: " + (Has("pościg ruszył") ? "pościg ruszył" : "BRAK"));
        if (FullPlayAutopilot.Variant("seria-poscig"))
        {
            int series = Count(" CHASE-SERIES ");
            C(series == 5 && kills - testKills == 0, $"S14 CHASE-SERIES: dojść serii {series} z 5, złapań przy automacie {kills - testKills}");
            C(testKills == 1 && Has("po celowej porażce testu automat znów prowadzi"), $"S14 CHASE-BACK: celowych porażek {testKills}, powrót automatu {(Has("po celowej porażce testu automat znów prowadzi") ? "tak" : "BRAK")}");
        }
        else C(kills == 0, $"S14 CHASE: złapań {kills}");
        string endLine = seg.FirstOrDefault(l => l.Contains(" CHASE-END ")) ?? all.FirstOrDefault(l => l.Contains(" CHASE-END "));
        C(endLine != null, "S14 CHASE-END: " + (endLine != null ? Tail(endLine, "CHASE-END") : "BRAK końca pościgu"));
        ModLog.Line("TEST-INFO", $"S14 CHASE-SPEED: {(Has(" CHASE-SPEED ") ? Tail(seg.First(l => l.Contains(" CHASE-SPEED ")), "CHASE-SPEED") : "brak pomiaru")}");
        ModLog.Line("TEST-INFO", $"S14 CHASE-RESET: {string.Join(" | ", seg.Where(l => l.Contains(" CHASE-RESET ")).Select(l => Tail(l, "CHASE-RESET")).Take(6))}");
        bool defer = all.Any(l => l.Contains(" LOCATION-DEFER [14] zostaje lokacją")) && all.Any(l => l.Contains(" LOCATION-DEFER [15] przejmuje lokację po [14]"));
        C(defer, "S14 DEFER: " + (defer ? "odroczenie lokacji 14→15 i przejęcie przy wejściu" : "BRAK wierszy LOCATION-DEFER"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
        C(exc == 0, $"S14 EXC: wyjątków i łatek, które nie weszły: {exc}");
    }
}
#endif
