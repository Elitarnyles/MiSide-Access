#if FULL
using System.Globalization;
using System.Text.RegularExpressions;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Game;
using MiSideAccess.Scenes.Location6;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location6AutoTest
{
    private static Location6Profile Profile => Scenes.SceneProfiles.Current as Location6Profile;
    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    internal static readonly string[] Variants =
    {
        "zwykła od konsoli",
        "po restarcie",
        "opóźnienie przed startem",
        "ruch gracza przed automatem",
        "przerwa w środku",
        "przypadkowe klawisze ruchu",
        "przerwa przy wyjściu",
        "z innego miejsca",
        "zwykła",
        "prawdziwe wyjście gry",
    };

    internal static readonly string[] ShortVariants =
    {
        "zwykła od konsoli",
        "późny start",
        "start w trakcie łaski",
        "celowa porażka",
        "po porażce sam",
        "zwykła",
        "prawdziwe wyjście gry",
    };

    internal static readonly string[] MiniVariants =
    {
        "zwykła od konsoli",
        "późny start",
        "prawdziwe wyjście gry",
    };

    private static string[] _list = Variants;

    private sealed class Try
    {
        public int N;
        public string Variant;
        public int Seen, Kills;
        public int SeenByTest;
        public float ExitClock = -1f;
        public bool AutoLostUnexpected;
        public float StartedAt;
        public string Where;
    }

    private static Try _cur;
    private static readonly List<Try> Done = new();
    private static float _prevLose;
    private static bool _prevKill, _prevExit;
    private static int _stage;
    private static float _stageAt;
    private static bool _testOff;
    private static float _restartAt = -1f;
    private static bool _finished;
    private static int _keyIdx;
    private static float _lose;

    private static void Press(PlanRunner r, string what) => r.Press(Keys.ItemRead, what, KeyCode.LeftShift);

    private static void SetExit(bool on)
    {
        try
        {
            var go = Profile?.O.Go(Location6Profile.Exit);
            var c = go != null ? go.GetComponent<Collider>() : null;
            if (c == null) { Log("TEST-AUTO", "strefa wyjścia gry: brak kolizji"); return; }
            c.enabled = on;
            Log("TEST-EXIT", on ? "strefa wyjścia gry włączona (próba z prawdziwym wyjściem)" : "strefa wyjścia gry wyłączona na czas próby (dojście ocenia sędzia po stopach)");
        }
        catch (Exception ex) { Log("TEST-AUTO", "strefa wyjścia: " + ex.GetType().Name); }
    }

    private static bool FeetInExit(Vector3 f)
    {
        try
        {
            var go = Profile?.O.Go(Location6Profile.Exit);
            var bc = go != null ? go.GetComponent<BoxCollider>() : null;
            if (bc == null) return false;
            var tr = bc.transform;
            var c = tr.TransformPoint(bc.center);
            var sz = Vector3.Scale(bc.size, tr.lossyScale);
            var box = GuideBox.Make(c.x, c.z, tr.eulerAngles.y, Mathf.Abs(sz.x), Mathf.Abs(sz.z));
            return f.y > -0.6f && box.Contains(f.x, f.z, 0f);
        }
        catch { return false; }
    }

    private static void NewTry(int n)
    {
        _cur = new Try { N = n, Variant = _list[Math.Min(n - 1, _list.Length - 1)], StartedAt = Now };
        _stage = 0;
        _stageAt = Now;
        _testOff = false;
        _keyIdx = 0;
        Log("TEST-AUTO", $"próba {n}: {_cur.Variant}");
        SetExit(n >= _list.Length);
    }

    private static void Finish(string how)
    {
        var t = _cur;
        string label;
        if (t.Variant == "celowa porażka")
            label = t.Kills == 1 && t.Seen == 0 && t.SeenByTest >= 1 ? "PORAŻKA ZGODNIE Z PLANEM" : "NIEUDANA";
        else if (t.Variant == "start w trakcie łaski")
            label = t.Seen == 0 && t.Kills == 0 && t.ExitClock > 0f && !t.AutoLostUnexpected && t.SeenByTest >= 1 ? "BEZ PORAŻKI (łaska zaczęta przed włączeniem automatu)" : "NIEUDANA";
        else if (t.Variant == "późny start" && t.Seen > 0)
            label = t.Kills == 0 && t.SeenByTest == 0 && t.ExitClock > 0f && !t.AutoLostUnexpected ? "BEZ PORAŻKI (zauważenie w oknie łaski)" : "NIEUDANA";
        else
            label = t.Seen == 0 && t.Kills == 0 && t.SeenByTest == 0 && t.ExitClock > 0f && !t.AutoLostUnexpected ? "BEZ ZAUWAŻENIA" : "NIEUDANA";
        float body = AutoGuide.AttemptMinBody;
        string bodyNote = body >= 8.9f ? "bez pomiaru" : body.ToString("F2", CultureInfo.InvariantCulture) + " m";
        Log("TEST-AUTO", FormattableString.Invariant($"wynik próby {t.N} ({t.Variant}): {label}; {how}; wyjście o {t.ExitClock:F2} s, zauważeń przy automacie {t.Seen}, zauważeń przy automacie wyłączonym przez test {t.SeenByTest}, porażek {t.Kills}, automat niespodziewanie wyłączony {(t.AutoLostUnexpected ? "tak" : "nie")}, najmniejszy odstęp ciała od stref (prognoza) {bodyNote}, czas próby {Now - t.StartedAt:F0} s{(t.Where != null ? ", " + t.Where : string.Empty)}"));
        Done.Add(t);
    }

    public static PlanRunner.Step Step(PlanRunner r)
    {
        return new PlanRunner.Step
        {
            Name = FullPlayAutopilot.Variant("mini") ? "sekwencja (automat, 3 próby, zestaw najkrótszy)" : FullPlayAutopilot.Variant("krotki") ? "sekwencja (automat, 7 prób, zestaw krótki)" : "sekwencja (automat, 10 prób)",
            Timeout = 1500f,
            Init = () =>
            {
                _list = FullPlayAutopilot.Variant("mini") ? MiniVariants : FullPlayAutopilot.Variant("krotki") ? ShortVariants : Variants;
                Log("TEST-AUTO", $"zestaw prób: {(_list == MiniVariants ? "najkrótszy" : _list == ShortVariants ? "krótki" : "pełny")} ({_list.Length})");
                Done.Clear();
                _finished = false;
                _restartAt = -1f;
                _prevLose = 0f; _prevKill = _prevExit = false;
                NewTry(1);
            },
            Run = () => Run(r),
        };
    }

    private static PlanRunner.St Run(PlanRunner r)
    {
        var p = Profile;
        var k = p?.Chaser;
        if (_finished) return PlanRunner.St.Done;
        if (k == null)
        {
            if (_prevExit) { _finished = true; return PlanRunner.St.Done; }
            return PlanRunner.St.Running;
        }
        float lose = 0f; bool kill = false, exit = false; float t = -1f;
        try { lose = k.timeLose; kill = k.killNow; exit = k.playerExit; } catch { }
        try { t = (float)k.cutScene.time; } catch { }
        var seq = SequenceHost.Current as IGuidedSequence;
        bool running = false, awaiting = false;
        try { running = seq?.TimelineRunning ?? false; awaiting = seq?.AwaitingStart ?? false; } catch { }
        var feet = WorldRefs.FeetOrZero;

        if (_prevLose <= 0f && lose > 0f && !kill && _cur != null)
        {
            if (_testOff) _cur.SeenByTest++; else _cur.Seen++;
            Log("TEST-AUTO", FormattableString.Invariant($"próba {_cur.N}: ZAUWAŻENIE w chwili {t:F2} s, gracz {feet.x:F2};{feet.y:F2};{feet.z:F2}{(_testOff ? " (automat wyłączony przez test)" : string.Empty)}"));
        }
        if (kill && !_prevKill && _cur != null)
        {
            _cur.Kills++;
            ReleaseInput();
            Finish(FormattableString.Invariant($"porażka w chwili {t:F2} s"));
            _prevKill = true;
            _prevLose = lose;
            if (Done.Count >= 14) return PlanRunner.St.Failed;
            NewTry(_cur.N + 1);
            return PlanRunner.St.Running;
        }
        _prevKill = kill;
        _prevLose = lose;

        if (exit && !_prevExit && _cur != null)
        {
            _prevExit = true;
            _cur.ExitClock = t;
            Finish("prawdziwe wyjście gry (gra uznała wyjście)");
            _finished = true;
            ReleaseInput();
            return PlanRunner.St.Done;
        }

        if (_restartAt < 0f && _cur != null && _cur.ExitClock < 0f && running && FeetInExit(feet))
        {
            _cur.ExitClock = t;
            Finish(FormattableString.Invariant($"stopy w prostokącie wyjścia gry ({feet.x:F2};{feet.y:F2};{feet.z:F2})"));
            _restartAt = Now + 0.8f;
            ReleaseInput();
        }
        if (_restartAt > 0f && Now >= _restartAt)
        {
            _restartAt = -1f;
            try
            {
                k.cutScene.Stop();
                k.RestartGame();
                Log("TEST-RESTART", "test: PlayableDirector.Stop i Location6_MitaKiller.RestartGame (te same metody, które gra woła po porażce); przebieg od nowa po kroku w pas startu");
            }
            catch (Exception ex) { Log("TEST-RESTART", "restart: " + ex.GetType().Name + " " + ModLog.FirstLine(ex.Message)); }
            AutoGuide.AttemptRestarted("restart testu");
            if (Done.Count >= 14) return PlanRunner.St.Failed;
            NewTry(_cur.N + 1);
            return PlanRunner.St.Running;
        }

        if (_cur != null && _restartAt < 0f && Now - _cur.StartedAt > 150f)
        {
            Finish("przekroczony czas próby (150 s)");
            _restartAt = Now;
            return PlanRunner.St.Running;
        }

        if (_cur != null && SequenceHost.Owns && !_testOff && !AutoGuide.Active && !kill && _restartAt < 0f && _cur.ExitClock < 0f)
        {
            if (!_cur.AutoLostUnexpected) Log("TEST-AUTO", FormattableString.Invariant($"próba {_cur.N}: automat wyłączony bez Shift z Home testu (chwila {t:F2} s)"));
            _cur.AutoLostUnexpected = true;
        }

        _lose = lose;
        Variant(r, t, running, awaiting, feet);
        return PlanRunner.St.Running;
    }

    private static void ReleaseInput()
    {
        try { TestInput.ReleaseAll(ModLog.LineNo, 0); TestInput.Active = false; } catch { }
    }

    private static void Off(PlanRunner r, string why)
    {
        _testOff = true;
        Press(r, "Shift z Home: automat stop (" + why + ")");
        Log("TEST-AUTO", $"próba {_cur.N}: test zatrzymuje automat ({why})");
    }

    private static void On(PlanRunner r, string why, Vector3 feet)
    {
        _testOff = false;
        Press(r, "Shift z Home: automat start (" + why + ")");
        _cur.Where = FormattableString.Invariant($"automat włączony znowu w {feet.x:F2};{feet.z:F2}");
        Log("TEST-AUTO", FormattableString.Invariant($"próba {_cur.N}: test włącza automat ({why}) w {feet.x:F2};{feet.y:F2};{feet.z:F2}"));
    }

    private static void Next() { _stage++; _stageAt = Now; }

    private static void Variant(PlanRunner r, float t, bool running, bool awaiting, Vector3 feet)
    {
        if (_cur == null || _restartAt > 0f || _cur.ExitClock > 0f) return;
        float since = Now - _stageAt;
        switch (_cur.Variant)
        {
            case "opóźnienie przed startem":
                if (_stage == 0 && awaiting && AutoGuide.Active) { Off(r, "opóźnienie"); Next(); }
                else if (_stage == 1 && since > 4f) { On(r, "po 4 s stania przed pasem startu", feet); Next(); }
                break;
            case "ruch gracza przed automatem":
                if (_stage == 0 && awaiting && AutoGuide.Active) { Off(r, "gracz sam robi krok"); Next(); }
                else if (_stage == 1 && since > 0.6f)
                {
                    TestInput.Active = true;
                    TestInput.Axis("Vertical", 1f, ModLog.LineNo, 0);
                    Next();
                }
                else if (_stage == 2 && (running || since > 2.5f)) { Next(); }
                else if (_stage == 3 && since > 0.25f) { ReleaseInput(); Next(); }
                else if (_stage == 4 && (t >= 1.3f || since > 3f)) { On(r, "po kroku gracza w pas startu", feet); Next(); }
                break;
            case "przerwa w środku":
                if (_stage == 0 && running && t >= 22f && AutoGuide.Active) { Off(r, "przerwa w środku"); Next(); }
                else if (_stage == 1 && since > 4f) { On(r, "po 4 s przerwy", feet); Next(); }
                break;
            case "przypadkowe klawisze ruchu":
                if (_stage == 0 && running && t >= 4f) { TestInput.Active = true; Next(); _keyIdx = 0; }
                else if (_stage == 1)
                {
                    if (t >= 12f) { ReleaseInput(); Next(); Log("TEST-AUTO", $"próba {_cur.N}: koniec przypadkowych klawiszy; automat {(AutoGuide.Active ? "dalej prowadzi" : "WYŁĄCZONY")}"); break; }
                    float phase = since % 1.2f;
                    int which = (int)(since / 1.2f) % 4;
                    bool held = phase < 0.3f;
                    string axis = which % 2 == 0 ? "Vertical" : "Horizontal";
                    float val = which switch { 0 => 1f, 1 => -1f, 2 => -1f, _ => 1f };
                    TestInput.Axis("Vertical", held && axis == "Vertical" ? val : 0f, ModLog.LineNo, 0);
                    TestInput.Axis("Horizontal", held && axis == "Horizontal" ? val : 0f, ModLog.LineNo, 0);
                }
                break;
            case "przerwa przy wyjściu":
            {
                int gp = -1;
                try { gp = (SequenceHost.Current as IGuidedSequence)?.GamePhase ?? -1; } catch { }
                if (_stage == 0 && running && AutoGuide.Active && (gp == GuidePhase.Exit && t >= 46f || t >= 50f)) { Off(r, "przerwa przy ostatniej kryjówce"); Next(); }
                else if (_stage == 1 && since > 3f) { On(r, "po 3 s przerwy", feet); Next(); }
                break;
            }
            case "późny start":
                if (_stage == 0 && awaiting && AutoGuide.Active) { Off(r, "późny start: gracz najpierw sam"); Next(); }
                else if (_stage == 1 && since > 0.6f) { TestInput.Active = true; TestInput.Axis("Vertical", 1f, ModLog.LineNo, 0); Next(); }
                else if (_stage == 2 && (running || since > 2.5f)) Next();
                else if (_stage == 3 && since > 0.5f) { ReleaseInput(); Log("TEST-AUTO", FormattableString.Invariant($"próba {_cur.N}: gracz stoi w {feet.x:F2};{feet.z:F2} (chwila {t:F2} s), automat dalej wyłączony")); Next(); }
                else if (_stage == 4 && running && t >= 8f) { On(r, "8 s po starcie przebiegu", feet); Next(); }
                break;
            case "start w trakcie łaski":
            case "celowa porażka":
            {
                bool grace = _cur.Variant == "start w trakcie łaski";
                if (_stage == 0 && awaiting && AutoGuide.Active) { Off(r, grace ? "gracz sam idzie w strefę" : "celowa porażka bez automatu"); Next(); }
                else if (_stage == 1 && since > 0.6f) { TestInput.Active = true; TestInput.Axis("Vertical", 1f, ModLog.LineNo, 0); Next(); }
                else if (_stage == 2 && _lose > 0f)
                {
                    if (grace) { ReleaseInput(); On(r, FormattableString.Invariant($"w trakcie łaski, zostało {_lose:F2} s"), feet); Next(); }
                    else Next();
                }
                else if (_stage == 2 && since > 8f) { ReleaseInput(); Log("TEST-AUTO", $"próba {_cur.N}: łaska się nie zaczęła (8 s marszu); odmiana nie sprawdzona"); if (grace) On(r, "bez łaski", feet); _stage = 9; }
                else if (_stage == 3 && !grace && since > 0.4f) { ReleaseInput(); Next(); }
                break;
            }
            case "z innego miejsca":
                if (_stage == 0 && awaiting && AutoGuide.Active) { Off(r, "gracz odchodzi gdzie indziej"); Next(); }
                else if (_stage == 1 && since > 0.6f) { r.Press(Keys.TurnLeft, "obrót w lewo o trzy godziny", KeyCode.LeftShift); Next(); }
                else if (_stage == 2 && since > 0.6f) { TestInput.Active = true; TestInput.Axis("Vertical", 1f, ModLog.LineNo, 0); Next(); }
                else if (_stage == 3 && (since > 1.0f || running)) { ReleaseInput(); Next(); }
                else if (_stage == 4 && since > 0.6f) { On(r, running ? "po wejściu w pas startu" : "z innego miejsca przed pasem startu", feet); Next(); }
                break;
        }
    }

    public static void Check(string[] seg, Action<bool, string> C)
    {
        if (seg.Any(l => l.Contains(" TEST-AUTO zestaw prób: najkrótszy"))) { CheckMini(seg, C); return; }
        if (seg.Any(l => l.Contains(" TEST-AUTO zestaw prób: krótki"))) { CheckShort(seg, C); return; }
        var results = seg.Where(l => l.Contains(" TEST-AUTO wynik próby ")).ToList();
        int tries = results.Count;
        int okCount = results.Count(l => l.Contains(": BEZ ZAUWAŻENIA;"));
        int run = 0, bestRun = 0;
        foreach (var l in results) { if (l.Contains(": BEZ ZAUWAŻENIA;")) { run++; bestRun = Math.Max(bestRun, run); } else run = 0; }
        int seen = seg.Count(l => l.Contains(" TEST-AUTO próba ") && l.Contains("ZAUWAŻENIE"));
        int kills = results.Count(l => Regex.IsMatch(l, @"porażek [1-9]"));
        int judgeSeen = seg.Count(l => l.Contains(" TEST-JUDGE zauważenie:"));
        int judgeKills = seg.Count(l => l.Contains(" TEST-JUDGE porażka:"));
        C(bestRun >= 8 && okCount == tries && judgeSeen == 0 && judgeKills == 0, $"S8 AUTO PRÓBY: prób {tries}, bez zauważenia {okCount}, najdłuższa seria {bestRun}, zauważeń {seen} (sędzia {judgeSeen}), porażek {kills} (sędzia {judgeKills})");
        foreach (var v in new[] { "opóźnienie przed startem", "ruch gracza przed automatem", "przerwa w środku", "przypadkowe klawisze ruchu", "przerwa przy wyjściu", "z innego miejsca" })
        {
            var l = results.FirstOrDefault(x => x.Contains("(" + v + ")"));
            C(l != null && l.Contains(": BEZ ZAUWAŻENIA;"), $"S8 AUTO ODMIANA {v}: {(l == null ? "nie było" : l.Substring(l.IndexOf("wynik", StringComparison.Ordinal)))}");
        }
        var keysEnd = seg.FirstOrDefault(l => l.Contains(" TEST-AUTO ") && l.Contains("koniec przypadkowych klawiszy"));
        C(keysEnd != null && keysEnd.Contains("dalej prowadzi"), $"S8 AUTO KLAWISZE: przypadkowe klawisze ruchu nie przerwały automatu ({(keysEnd == null ? "brak" : keysEnd.Substring(keysEnd.IndexOf("koniec", StringComparison.Ordinal)))})");
        int stopSay = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("Automat zatrzymany"));
        int startSay = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("Automat prowadzi."));
        int presses = seg.Count(l => l.Contains(" TEST-AUTO ") && (l.Contains("test zatrzymuje automat") || l.Contains("test włącza automat")));
        C(stopSay >= 5 && startSay >= 5 && stopSay + startSay == presses, $"S8 AUTO SHIFT-HOME: naciśnięć {presses}, zdań „Automat zatrzymany” {stopSay}, „Automat prowadzi.” {startSay}");
        var real = seg.FirstOrDefault(l => l.Contains(" TEST-JUDGE wyjście:"));
        C(real != null && results.LastOrDefault()?.Contains("prawdziwe wyjście gry") == true, $"S8 AUTO WYJŚCIE: prawdziwe wyjście gry w ostatniej próbie ({(real == null ? "brak" : real.Substring(real.IndexOf("wyjście", StringComparison.Ordinal)))})");
        var errs = seg.Where(l => l.Contains(" SEQ-AUTO ") && l.Contains("największy błąd prognozy")).Select(l => Regex.Match(l, @"największy błąd prognozy(?: w próbie)? ([\d\.]+) m")).Where(m => m.Success).Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        double maxErr = errs.Count == 0 ? -1 : errs.Max();
        C(errs.Count > 0 && maxErr <= 0.3, $"S8 AUTO PROGNOZA: największy błąd prognozy stref wobec gry {maxErr:F2} m ({errs.Count} prób)");
        int phrases = seg.Count(l => l.Contains(" SAY-TEST [rt-auto]"));
        bool hide = seg.Any(l => l.Contains(" SAY-TEST [rt-auto]") && l.Contains("Prowadzę do kryjówki."));
        bool wait = seg.Any(l => l.Contains(" SAY-TEST [rt-auto]") && l.Contains("Czekamy."));
        bool next = seg.Any(l => l.Contains(" SAY-TEST [rt-auto]") && l.Contains("Idziemy dalej."));
        bool exitSay = seg.Any(l => l.Contains(" SAY-TEST [rt-auto]") && l.Contains("Wychodzimy."));
        C(hide && wait && next && exitSay, $"S8 AUTO MOWA: zdań automatu {phrases}; prowadzę {hide}, czekamy {wait}, dalej {next}, wychodzimy {exitSay}");
        int nudges = seg.Count(l => l.Contains(" TEST-RESTART "));
        ModLog.Line("TEST-INFO", $"scena [8], automat: restartów testu {nudges}, planów {seg.Count(l => l.Contains(" SEQ-AUTO plan ("))}, przeliczeń {seg.Count(l => l.Contains(" SEQ-AUTO liczę drogę"))}, utknięć {seg.Count(l => l.Contains(" SEQ-AUTO utknięcie"))}");

        CheckGoalOnce(seg, C);
    }

    private static void CheckShort(string[] seg, Action<bool, string> C)
    {
        var results = seg.Where(l => l.Contains(" TEST-AUTO wynik próby ")).ToList();
        string R(string v) { var l = results.FirstOrDefault(x => x.Contains("(" + v + ")")); return l; }
        string Short(string l) => l == null ? "nie było" : l.Substring(l.IndexOf("wynik", StringComparison.Ordinal));
        int bad = results.Count(l => l.Contains(": NIEUDANA;"));
        C(results.Count >= ShortVariants.Length && bad == 0, $"S8 AUTO KRÓTKI: prób {results.Count} z {ShortVariants.Length}, nieudanych {bad}");
        foreach (var v in new[] { "zwykła od konsoli", "późny start", "po porażce sam", "zwykła", "prawdziwe wyjście gry" })
        {
            var l = R(v);
            C(l != null && l.Contains(": BEZ ZAUWAŻENIA;"), $"S8 AUTO ODMIANA {v}: {Short(l)}");
        }
        var g = R("start w trakcie łaski");
        C(g != null && g.Contains(": BEZ PORAŻKI"), $"S8 AUTO ODMIANA start w trakcie łaski: {Short(g)}");
        var f = R("celowa porażka");
        C(f != null && f.Contains(": PORAŻKA ZGODNIE Z PLANEM;"), $"S8 AUTO ODMIANA celowa porażka: {Short(f)}");
        int seenTest = seg.Count(l => l.Contains(" TEST-AUTO próba ") && l.Contains("ZAUWAŻENIE") && l.Contains("(automat wyłączony przez test)"));
        int seenAuto = seg.Count(l => l.Contains(" TEST-AUTO próba ") && l.Contains("ZAUWAŻENIE") && !l.Contains("(automat wyłączony przez test)"));
        int judgeSeen = seg.Count(l => l.Contains(" TEST-JUDGE zauważenie:"));
        int judgeKills = seg.Count(l => l.Contains(" TEST-JUDGE porażka:"));
        C(seenAuto == 0 && judgeSeen == seenTest && judgeKills == 1, $"S8 AUTO SĘDZIA: zauważeń przy automacie {seenAuto}, przy automacie wyłączonym przez test {seenTest}, sędzia: zauważeń {judgeSeen}, porażek {judgeKills} (oczekiwana jedna, celowa)");
        int iFail = Array.FindIndex(seg, l => l.Contains(" TEST-AUTO wynik próby ") && l.Contains("(celowa porażka)"));
        int iNext = iFail < 0 ? -1 : Array.FindIndex(seg, iFail + 1, l => l.Contains(" TEST-AUTO wynik próby "));
        bool selfStart = iFail >= 0 && seg.Any(l => l.Contains(" SEQ-AUTO po porażce automat rusza sam w następnej próbie"));
        int pressesAfter = iFail < 0 || iNext < 0 ? -1 : seg.Skip(iFail + 1).Take(iNext - iFail).Count(l => l.Contains(" TEST-AUTO ") && (l.Contains("test włącza automat") || l.Contains("test zatrzymuje automat")));
        C(selfStart && pressesAfter == 0, $"S8 AUTO PO PORAŻCE: wiersz „rusza sam” {(selfStart ? "jest" : "brak")}, klawiszy testu w następnej próbie {pressesAfter}");
        int stopSay = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("Automat zatrzymany"));
        int startSay = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("Automat prowadzi."));
        int presses = seg.Count(l => l.Contains(" TEST-AUTO ") && (l.Contains("test zatrzymuje automat") || l.Contains("test włącza automat")));
        C(presses >= 5 && stopSay + startSay == presses, $"S8 AUTO SHIFT-HOME: naciśnięć {presses}, zdań „Automat zatrzymany” {stopSay}, „Automat prowadzi.” {startSay}");
        var real = seg.FirstOrDefault(l => l.Contains(" TEST-JUDGE wyjście:"));
        C(real != null && results.LastOrDefault()?.Contains("prawdziwe wyjście gry") == true, $"S8 AUTO WYJŚCIE: prawdziwe wyjście gry w ostatniej próbie ({(real == null ? "brak" : real.Substring(real.IndexOf("wyjście", StringComparison.Ordinal)))})");
        var errs = seg.Where(l => l.Contains(" SEQ-AUTO ") && l.Contains("największy błąd prognozy")).Select(l => Regex.Match(l, @"największy błąd prognozy(?: w próbie)? ([\d\.]+) m")).Where(m => m.Success).Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        double maxErr = errs.Count == 0 ? -1 : errs.Max();
        C(errs.Count > 0 && maxErr <= 0.3, $"S8 AUTO PROGNOZA: największy błąd prognozy stref wobec gry {maxErr:F2} m ({errs.Count} prób)");
        bool hide = seg.Any(l => l.Contains(" SAY-TEST [rt-auto]") && l.Contains("Prowadzę do kryjówki."));
        bool wait = seg.Any(l => l.Contains(" SAY-TEST [rt-auto]") && l.Contains("Czekamy."));
        bool next = seg.Any(l => l.Contains(" SAY-TEST [rt-auto]") && l.Contains("Idziemy dalej."));
        bool exitSay = seg.Any(l => l.Contains(" SAY-TEST [rt-auto]") && l.Contains("Wychodzimy."));
        C(hide && wait && next && exitSay, $"S8 AUTO MOWA: prowadzę {hide}, czekamy {wait}, dalej {next}, wychodzimy {exitSay}");
        var bodies = results.Where(l => !l.Contains("(celowa porażka)") && !l.Contains("(start w trakcie łaski)")).Select(l => Regex.Match(l, @"najmniejszy odstęp ciała od stref \(prognoza\) (-?[\d\.]+) m")).Where(m => m.Success).Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        ModLog.Line("TEST-INFO", $"scena [8], automat (zestaw krótki): najmniejszy odstęp ciała w próbach prowadzonych automatem {(bodies.Count == 0 ? "brak pomiaru" : bodies.Min().ToString("F2", CultureInfo.InvariantCulture) + " m")} ({bodies.Count} prób), planów {seg.Count(l => l.Contains(" SEQ-AUTO plan ("))}, przeliczeń {seg.Count(l => l.Contains(" SEQ-AUTO liczę drogę"))}, z powodu odstępu ciała {seg.Count(l => l.Contains(" SEQ-AUTO liczę drogę (odstęp ciała"))}, utknięć {seg.Count(l => l.Contains(" SEQ-AUTO utknięcie"))}, restartów testu {seg.Count(l => l.Contains(" TEST-RESTART "))}");
        CheckGoalOnce(seg, C);
    }

    private static void CheckMini(string[] seg, Action<bool, string> C)
    {
        var results = seg.Where(l => l.Contains(" TEST-AUTO wynik próby ")).ToList();
        string R(string v) => results.FirstOrDefault(x => x.Contains("(" + v + ")"));
        string Short(string l) => l == null ? "nie było" : l.Substring(l.IndexOf("wynik", StringComparison.Ordinal));
        var l1 = R("zwykła od konsoli");
        C(l1 != null && l1.Contains(": BEZ ZAUWAŻENIA;"), $"S8 AUTO ODMIANA zwykła od konsoli: {Short(l1)}");
        var l2 = R("późny start");
        C(l2 != null && (l2.Contains(": BEZ ZAUWAŻENIA;") || l2.Contains(": BEZ PORAŻKI")), $"S8 AUTO ODMIANA późny start (850119f): {Short(l2)}");
        var real = seg.FirstOrDefault(l => l.Contains(" TEST-JUDGE wyjście:"));
        C(real != null && results.LastOrDefault()?.Contains("prawdziwe wyjście gry") == true, $"S8 AUTO WYJŚCIE: prawdziwe wyjście gry w ostatniej próbie ({(real == null ? "brak" : real.Substring(real.IndexOf("wyjście", StringComparison.Ordinal)))})");
        int judgeKills = seg.Count(l => l.Contains(" TEST-JUDGE porażka:"));
        int judgeSeen = seg.Count(l => l.Contains(" TEST-JUDGE zauważenie:"));
        C(judgeKills == 0, $"S8 AUTO SĘDZIA: porażek według sędziego {judgeKills}, zauważeń {judgeSeen}");
        var late = seg.FirstOrDefault(l => l.Contains(" TEST-AUTO próba ") && l.Contains("test włącza automat (8 s po starcie przebiegu)"));
        ModLog.Line("TEST-INFO", $"S8 AUTO PÓŹNY START: {(late == null ? "automat nie został włączony w 8 s" : late.Substring(late.IndexOf("próba", StringComparison.Ordinal)))}; łask w prognozie planu {seg.Count(l => l.Contains(" SEQ-AUTO ") && l.Contains("łask"))}");
        var errs = seg.Where(l => l.Contains(" SEQ-AUTO ") && l.Contains("największy błąd prognozy")).Select(l => Regex.Match(l, @"największy błąd prognozy(?: w próbie)? ([\d\.]+) m")).Where(m => m.Success).Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        double maxErr = errs.Count == 0 ? -1 : errs.Max();
        C(errs.Count > 0 && maxErr <= 0.3, $"S8 AUTO PROGNOZA: największy błąd prognozy stref wobec gry {maxErr:F2} m ({errs.Count} prób)");
    }

    private static void CheckGoalOnce(string[] seg, Action<bool, string> C)
    {
        var goalTexts = seg.Where(l => l.Contains(" GOAL ")).Select(l => Regex.Match(l, @" GOAL (\d+): (.+)$")).Where(m => m.Success).Select(m => m.Groups[2].Value.Trim()).Distinct().ToList();
        var counts = goalTexts.Select(g => (g, n: seg.Count(l => l.Contains(" SAY-TEST ") && (l.Contains("[goal]") || l.Contains("[hint-screen]")) && !l.Contains("(powtórka)") && l.EndsWith("Cel: " + g, StringComparison.Ordinal)))).ToList();
        C(goalTexts.Count >= 3 && counts.All(c => c.n == 1), $"S8 CEL RAZ: {string.Join("; ", counts.Select(c => $"„{c.g}” {c.n}"))}; GOAL-ECHO {seg.Count(l => l.Contains(" GOAL-ECHO "))}");
    }
}
#endif
