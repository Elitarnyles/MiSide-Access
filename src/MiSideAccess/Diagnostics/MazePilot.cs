using System.Text.RegularExpressions;

namespace MiSideAccess.Diagnostics;

internal static class MazePilot
{
    private enum St { Off, Ask, WaitAsk, Select, WaitSelect, March, WaitMarch, Pass, WaitPass, ManualTurn, ManualWalk, Done }

    private sealed class Entry
    {
        public string Name;
        public float Dist;
        public int Hour;
        public int Index, Count;
        public override string ToString() => $"{Name} ({Dist:F1} m, godz. {Hour})";
    }

    private const string DistPat = @"(?<d>\d+(?:,\d)? metr\w*|mniej niż 10 centymetrów)";
    private static readonly Regex EntryRx = new(@"^(?<name>.+?), (?<i>\d+) z (?<n>\d+), " + DistPat + @", na godzinie (?<h>\d+)", RegexOptions.Compiled);
    private static readonly Regex ListItemRx = new(@"^(?<name>.+), " + DistPat + @", na godzinie (?<h>\d+)$", RegexOptions.Compiled);
    private const string Passages = "Przejścia i drzwi";

    private static Ear _ear;
    private static Random _rnd;
    private static St _st = St.Off;
    private static double _keyAt, _stAt;
    private static Entry _choice;
    private static List<Entry> _list = new();
    private static string _group;
    private static int _presses;
    private static bool _passExit;
    private static readonly HashSet<string> Failed = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, HashSet<string>> Tried = new(StringComparer.Ordinal);
    private static int _passFails, _exitBlockedUntil = -1;
    private static string _manualDir;
    private static double _manualUntil;

    public static bool On => _st != St.Off;
    public static int Attempt { get; private set; }
    public static int Seed { get; private set; }
    public static int Decisions { get; private set; }
    public static bool ExitFound { get; private set; }
    public static bool Passed { get; private set; }
    public static string EntranceDoor { get; private set; }
    public static double StartedAt { get; private set; }

    public static int LastWays { get; private set; }
    public static int WaysSerial { get; private set; }

    private static double Clock => Ear.Clock;
    private static void Log(string text) => ModLog.Line("MAZE", text);

    public static void Start(int attempt, int seed, string entranceDoor, bool passExit)
    {
        Stop("nowa próba");
        Attempt = attempt;
        Seed = seed;
        EntranceDoor = entranceDoor;
        _passExit = passExit;
        _rnd = new Random(seed);
        _ear = new Ear(seed, sense: 34);
        _ear.Start();
        Failed.Clear();
        Tried.Clear();
        _passFails = 0;
        _exitBlockedUntil = -1;
        _list = new List<Entry>();
        _choice = null;
        _group = null;
        Decisions = 0;
        ExitFound = Passed = false;
        StartedAt = Clock;
        Go(St.Ask);
        Log($"próba {attempt}: start, ziarno {seed}, drzwi wejścia „{entranceDoor}”, {(passExit ? "przejście przez wyjście" : "zgłoszenie wyjścia bez przejścia")}");
    }

    public static void Stop(string why)
    {
        if (_st == St.ManualWalk || _st == St.ManualTurn) { TestInput.Axis("Vertical", 0f, 0, 0); TestInput.Active = false; }
        if (_st == St.Off && _ear == null) return;
        _ear?.Stop();
        _ear = null;
        if (_st != St.Off) Log($"próba {Attempt}: stop ({why}), decyzji {Decisions}");
        _st = St.Off;
    }

    private static void Go(St s) { _st = s; _stAt = Clock; }

    private static bool KeyReady(double gap = 0.35) => Clock - _keyAt >= gap && Input.Keys.SyntheticPending == 0;

    private static void Press(Action inject)
    {
        inject();
        _keyAt = Clock;
    }

    public static void Tick()
    {
        if (_st == St.Off || _st == St.Done || _ear == null) return;
        var heard = _ear.Due();
        double now = Clock;
        switch (_st)
        {
            case St.Ask:
                if (!KeyReady(0.6)) return;
                Press(() => Input.Keys.Inject(Input.Keys.Info1));
                Press(() => Input.Keys.Inject(Input.Keys.Info1));
                Go(St.WaitAsk);
                return;

            case St.WaitAsk:
                foreach (var h in heard)
                {
                    if (h.Kind != "SAY-TEST" || h.Ctx != "f1" || h.At < _keyAt) continue;
                    string t = h.Text ?? string.Empty;
                    if (t.StartsWith("Stąd:", StringComparison.Ordinal))
                    {
                        int ways = t.Substring(5).Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries).Length;
                        ModLog.Line("MAZE-WAYS", $"próba {Attempt}: drogi z rozwidlenia {ways}: {t}");
                        LastWays = ways;
                        WaysSerial++;
                        _list = new List<Entry>();
                        _choice = null;
                        _presses = 0;
                        Go(St.Select);
                        return;
                    }
                    if (t.StartsWith("Przejścia:", StringComparison.Ordinal))
                    {
                        _list = ParseList(t.Substring("Przejścia:".Length).Trim().TrimEnd('.'));
                        Decide();
                        return;
                    }
                    if (t.StartsWith("Nie widać przejść", StringComparison.Ordinal))
                    {
                        Log($"próba {Attempt}: brak przejść w zasięgu wzroku; zwrot w tył");
                        Press(() => Input.Keys.Inject(Input.Keys.TurnBack));
                        Go(St.Ask);
                        return;
                    }
                }
                if (now - _stAt > 45.0) Go(St.Ask);
                return;

            case St.Select:
                foreach (var h in heard)
                {
                    if (h.Kind != "SAY-TEST" || h.Ctx != "walk-nav" || h.At < _keyAt) continue;
                    OnSelectAnswer(h.Text ?? string.Empty);
                    if (_st != St.Select) return;
                }
                if (!KeyReady(0.4)) return;
                if (Clock - _keyAt < 4.5 && _presses > 0 && !_answered) return;
                _answered = false;
                if (++_presses > 24) { Log($"próba {Attempt}: zaznaczenie nie wyszło po 24 klawiszach; od nowa"); _choice = null; Go(St.Ask); return; }
                if (_group != Passages) Press(() => Input.Keys.Inject(Input.Keys.ItemNext, null, Input.Keys.ShiftKey));
                else Press(() => Input.Keys.Inject(Input.Keys.ItemNext));
                return;

            case St.March:
                if (!KeyReady(0.4)) return;
                Decisions++;
                Log($"próba {Attempt}: marsz {Decisions} do {_choice}");
                Press(() => Input.Keys.Inject(Input.Keys.ItemRead, null, Input.Keys.ShiftKey));
                Go(St.WaitMarch);
                return;

            case St.WaitMarch:
                foreach (var h in heard)
                {
                    if (h.Kind != "SAY-TEST" || h.At < _keyAt) continue;
                    string t = h.Text ?? string.Empty;
                    if (t.StartsWith("Jesteś przy:", StringComparison.Ordinal) || t.StartsWith("Już jesteś przy:", StringComparison.Ordinal))
                    {
                        if (_choice != null && IsDoor(_choice))
                        {
                            ExitFound = true;
                            Log($"próba {Attempt}: przy drzwiach wyjścia po {Clock - StartedAt:F0} s, decyzji {Decisions} ({t})");
                            Go(St.Done);
                            return;
                        }
                        _choice = null;
                        Go(St.Ask);
                        return;
                    }
                    if (t.StartsWith("Nie znajduję", StringComparison.Ordinal) || t.StartsWith("Stąd nie widać drogi", StringComparison.Ordinal) || t.StartsWith("Utknąłeś", StringComparison.Ordinal)
                        || t.StartsWith("Marsz przerwany", StringComparison.Ordinal) || t.StartsWith("Nie da się", StringComparison.Ordinal)
                        || t.StartsWith("Cel zniknął", StringComparison.Ordinal) || t.Contains("nie ma sensu"))
                    {
                        if (_choice != null && IsDoor(_choice))
                        {
                            _exitBlockedUntil = Decisions + 3;
                            Log($"próba {Attempt}: do drzwi wyjścia stąd nie dojść ({t}); szukam dalej, wrócę do nich po trzech marszach");
                            _choice = null;
                            Go(St.Ask);
                            return;
                        }
                        if (_choice != null) Failed.Add(Key(_choice));
                        Log($"próba {Attempt}: marsz nie wyszedł ({t}); wybór od nowa");
                        _choice = null;
                        Go(St.Ask);
                        return;
                    }
                }
                if (now - _stAt > 75.0)
                {
                    if (_choice != null && IsDoor(_choice)) _exitBlockedUntil = Decisions + 3;
                    Log($"próba {Attempt}: marsz bez wyniku po 75 s");
                    _choice = null;
                    Go(St.Ask);
                }
                return;

            case St.ManualTurn:
                if (!KeyReady(0.4)) return;
                Decisions++;
                Log($"próba {Attempt}: skręt {Decisions} sam, w {_manualDir}, i kilka kroków przed siebie");
                Press(() => Input.Keys.Inject(_manualDir == "lewo" ? Input.Keys.TurnLeft : Input.Keys.TurnRight, null, Input.Keys.ShiftKey));
                _manualUntil = Clock + 0.8 + 2.2;
                TestInput.Active = true;
                Go(St.ManualWalk);
                return;

            case St.ManualWalk:
                if (Clock < _manualUntil - 2.2) return;
                if (Clock < _manualUntil) { TestInput.Axis("Vertical", 1f, 0, 0); return; }
                TestInput.Axis("Vertical", 0f, 0, 0);
                TestInput.Active = false;
                _keyAt = Clock + 0.3;
                Go(St.Ask);
                return;

            case St.Pass:
                if (!KeyReady(0.4)) return;
                Log($"próba {Attempt}: przejście przez {_choice}");
                Press(() => Input.Keys.Inject(Input.Keys.Use, null, Input.Keys.ShiftKey));
                Go(St.WaitPass);
                return;

            case St.WaitPass:
                foreach (var h in heard)
                {
                    if (h.Kind != "SAY-TEST" || h.At < _keyAt) continue;
                    string t = h.Text ?? string.Empty;
                    if (t.StartsWith("Długi korytarz", StringComparison.Ordinal) || (t.StartsWith("Jesteś przy:", StringComparison.Ordinal) && t.Contains("Drzwi")))
                    {
                        Passed = true;
                        Log($"próba {Attempt}: przejście przez wyjście usłyszane ({t}) po {Clock - StartedAt:F0} s, decyzji {Decisions}");
                        Go(St.Done);
                        return;
                    }
                    if (t.StartsWith("Nie da się", StringComparison.Ordinal) || t.StartsWith("Utknąłeś", StringComparison.Ordinal) || t.StartsWith("Nie znajduję", StringComparison.Ordinal) || t.StartsWith("Stąd nie widać drogi", StringComparison.Ordinal))
                    {
                        _passFails++;
                        if (_passFails >= 2)
                        {
                            _passFails = 0;
                            _exitBlockedUntil = Decisions + 3;
                            Log($"próba {Attempt}: przejście nie wyszło drugi raz ({t}); szukam dalej, do drzwi wrócę po trzech marszach");
                        }
                        else Log($"próba {Attempt}: przejście nie wyszło ({t}); jeszcze raz");
                        _choice = null;
                        Go(St.Ask);
                        return;
                    }
                }
                if (now - _stAt > 60.0) { Log($"próba {Attempt}: przejście bez wyniku po 60 s"); Go(St.Ask); }
                return;
        }
    }

    private static bool _answered;

    private static string Key(Entry e) => e.Name + "|" + e.Hour;

    private static List<Entry> ParseList(string body)
    {
        var list = new List<Entry>();
        foreach (var part in body.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries))
        {
            var m = ListItemRx.Match(part.Trim());
            if (!m.Success) continue;
            list.Add(new Entry { Name = m.Groups["name"].Value, Dist = Ear.Meters(m.Groups["d"].Value), Hour = int.Parse(m.Groups["h"].Value) });
        }
        return list;
    }

    private static bool Behind(int h) => h >= 5 && h <= 7;

    private static double Gap(Entry a, Entry b)
    {
        double ra = a.Hour % 12 * Math.PI / 6.0, rb = b.Hour % 12 * Math.PI / 6.0;
        double ax = a.Dist * Math.Sin(ra), az = a.Dist * Math.Cos(ra), bx = b.Dist * Math.Sin(rb), bz = b.Dist * Math.Cos(rb);
        return Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
    }

    private static bool IsDoor(Entry e) => e.Name.StartsWith("Drzwi", StringComparison.Ordinal);

    private static void Decide()
    {
        string heardList = string.Join("; ", _list.Select(e => e.ToString()));
        var exit = Decisions < _exitBlockedUntil ? null : _list.FirstOrDefault(e => IsDoor(e) && e.Name != EntranceDoor);
        if (exit != null)
        {
            _choice = exit;
            Log($"próba {Attempt}: drzwi wyjścia widać po {Clock - StartedAt:F0} s, decyzji {Decisions}: {exit} | lista: {heardList}");
            _presses = 0;
            Go(St.Select);
            return;
        }
        var cand = _list.Where(e => !IsDoor(e) && e.Dist >= 0.7f && !Behind(e.Hour) && !Failed.Contains(Key(e))).ToList();
        if (cand.Count == 0) cand = _list.Where(e => !IsDoor(e) && e.Dist >= 0.7f && !Failed.Contains(Key(e))).ToList();
        if (cand.Count == 0)
        {
            Log($"próba {Attempt}: nic do wyboru ({heardList}); zwrot w tył");
            Failed.Clear();
            Press(() => Input.Keys.Inject(Input.Keys.TurnBack));
            Go(St.Ask);
            return;
        }
        string sig = string.Join("; ", _list.Select(e => $"{e.Name}/{Math.Round(e.Dist)}/{e.Hour}").OrderBy(x => x, StringComparer.Ordinal));
        if (!Tried.TryGetValue(sig, out var tried)) Tried[sig] = tried = new HashSet<string>(StringComparer.Ordinal);
        var bend = _list.FirstOrDefault(e => e.Dist <= 0.6f && (e.Name.StartsWith("Zakręt w lewo", StringComparison.Ordinal) || e.Name.StartsWith("Zakręt w prawo", StringComparison.Ordinal)));
        if (bend != null) cand.Add(new Entry { Name = "(sam) " + bend.Name, Dist = 0f, Hour = 12 });
        var fresh = cand.Where(e => !tried.Contains(Key(e))).ToList();
        string memo = tried.Count == 0 ? string.Empty : $"; to miejsce brzmi znajomo, próbowane stąd {tried.Count}{(fresh.Count == 0 ? ", wszystkie" : string.Empty)}";
        if (fresh.Count > 0) cand = fresh;
        var heardExit = _list.FirstOrDefault(e => IsDoor(e) && e.Name != EntranceDoor);
        string toward = string.Empty;
        if (heardExit != null && cand.Count > 1)
        {
            var best = cand.Where(e => !e.Name.StartsWith("(sam) ", StringComparison.Ordinal))
                           .OrderBy(e => Gap(e, heardExit)).FirstOrDefault();
            if (best != null && _rnd.NextDouble() < 0.8)
            {
                cand = new List<Entry> { best };
                toward = $"; w stronę drzwi wyjścia ({heardExit}), od nich około {Gap(best, heardExit):F0} m";
            }
        }
        _choice = cand[_rnd.Next(cand.Count)];
        tried.Add(Key(_choice));
        Log($"próba {Attempt}: wybór {_choice} spośród {cand.Count}{memo}{toward} | lista: {heardList}");
        _presses = 0;
        if (_choice.Name.StartsWith("(sam) ", StringComparison.Ordinal))
        {
            _manualDir = _choice.Name.Contains("w lewo") ? "lewo" : "prawo";
            _choice = null;
            Go(St.ManualTurn);
            return;
        }
        Go(St.Select);
    }

    private static void OnSelectAnswer(string t)
    {
        _answered = true;
        foreach (var g in new[] { "Rzeczy", "Wyposażenie", Passages, "Postacie" })
            if (t.StartsWith(g + ",", StringComparison.Ordinal) || t.StartsWith(g + ":", StringComparison.Ordinal)) { _group = g; break; }
        if (_group != Passages) return;
        int dot = t.StartsWith(Passages, StringComparison.Ordinal) ? t.IndexOf(". ", StringComparison.Ordinal) : -1;
        string body = dot >= 0 ? t.Substring(dot + 2) : t;
        var m = EntryRx.Match(body);
        if (!m.Success)
        {
            if (t.Contains(": nic.")) { Log($"próba {Attempt}: przejść brak; zwrot w tył"); Press(() => Input.Keys.Inject(Input.Keys.TurnBack)); Go(St.Ask); }
            return;
        }
        var e = new Entry { Name = m.Groups["name"].Value, Dist = Ear.Meters(m.Groups["d"].Value), Hour = int.Parse(m.Groups["h"].Value), Index = int.Parse(m.Groups["i"].Value), Count = int.Parse(m.Groups["n"].Value) };
        if (_choice == null)
        {
            if (_list.Any(x => x.Index == e.Index)) { Decide(); return; }
            _list.Add(e);
            if (_list.Count >= e.Count) Decide();
            return;
        }
        int dh = Math.Abs(e.Hour - _choice.Hour) % 12;
        if (dh > 6) dh = 12 - dh;
        if (e.Name == _choice.Name && dh <= 1)
        {
            _choice = e;
            Go(IsDoor(e) && _passExit ? St.Pass : St.March);
        }
    }
}
