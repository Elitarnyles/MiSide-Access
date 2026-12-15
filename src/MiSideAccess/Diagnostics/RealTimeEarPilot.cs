using System.Globalization;
using System.Text.RegularExpressions;
using MiSideAccess.Config;

namespace MiSideAccess.Diagnostics;

internal static class RealTimeEarPilot
{
    private sealed class Heard
    {
        public long Line;
        public double At;
        public double Due;
        public string Kind;
        public string G, E, Rel, Barwa, Ctx, Text;
        public float Pan, Vol, Gap;
        public bool Puls;
    }

    private static readonly object Gate = new();
    private static readonly List<Heard> Inbox = new();
    private static readonly Random Rnd = new(8080);
    private static bool _on;
    private static Func<int, string> _strategyFor = _ => "naiwna";
    private static double _latency = 0.085;

    private static readonly Regex SndRx = new(@"g=(\S+) e=(\S+) pan=([+-]?\d+\.\d+) rel=(\S+) barwa=(\S+) gap=(\d+\.\d+) vol=(\d+\.\d+) puls=(\d)", RegexOptions.Compiled);
    private static readonly Regex SayRx = new(@"^\[([^\]]*)\]( \+)?( \(powtórka\))?( \(klawisz\))? (.*)$", RegexOptions.Compiled);

    private static double Clock => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

    public static bool On => _on;
    public static int Attempt { get; private set; }
    public static bool Exited { get; private set; }
    public static int HeardCount { get; private set; }

    public static void Start(string why, Func<int, string> strategyFor, int latencyMs)
    {
        lock (Gate) Inbox.Clear();
        _strategyFor = strategyFor ?? (_ => "naiwna");
        _latency = latencyMs > 0 ? latencyMs / 1000.0 : 0.085;
        Attempt = 1;
        Exited = false;
        _learnedExit = false;
        HeardCount = 0;
        ResetAll();
        _on = true;
        var prev = ModLog.Observer;
        _chained = prev;
        ModLog.Observer = OnLine;
        TestInput.Active = true;
        ModLog.Line("TEST-EAR", $"słuchacz sekwencji włączony ({why}); próba 1, strategia {_strategyFor(1)}; słyszy tylko SND (pola przed „|”) i SAY-TEST, opóźnienie dźwięku {_latency * 1000:F0} ms, reakcja 0,40–0,50 s");
    }

    private static Action<long, string, string> _chained;

    public static void Stop(string why)
    {
        if (!_on) return;
        _on = false;
        ModLog.Observer = _chained;
        _chained = null;
        TestInput.ReleaseAll(_lastLine, 0.45);
        TestInput.Active = false;
        ModLog.Line("TEST-EAR", $"słuchacz sekwencji wyłączony ({why}); odebranych wierszy {HeardCount}; prób {Attempt}");
    }

    private static void OnLine(long no, string kind, string text)
    {
        try { _chained?.Invoke(no, kind, text); } catch { }
        if (!_on) return;
        if (kind != "SND" && kind != "SAY-TEST") return;
        double now = Clock;
        var h = new Heard { Line = no, At = now, Kind = kind };
        if (kind == "SND")
        {
            int bar = text.IndexOf(" | ", StringComparison.Ordinal);
            string ear = bar >= 0 ? text.Substring(0, bar) : text;
            if (!ear.Contains(" g=rt.")) return;
            var m = SndRx.Match(ear);
            if (!m.Success) return;
            h.G = m.Groups[1].Value;
            h.E = m.Groups[2].Value;
            h.Pan = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            h.Rel = m.Groups[4].Value;
            h.Barwa = m.Groups[5].Value;
            h.Gap = float.Parse(m.Groups[6].Value, CultureInfo.InvariantCulture);
            h.Vol = float.Parse(m.Groups[7].Value, CultureInfo.InvariantCulture);
            h.Puls = m.Groups[8].Value == "1";
            h.Due = now + _latency + 0.40 + Rnd.NextDouble() * 0.10;
        }
        else
        {
            var m = SayRx.Match(text);
            if (!m.Success) return;
            h.Ctx = m.Groups[1].Value;
            h.Text = m.Groups[5].Value;
            int cps = 18;
            try { cps = Math.Clamp(Settings.SpeechCharsPerSecond.Value, 5, 80); } catch { }
            int len = h.Text.Length;
            if (h.Ctx == "rt-fail") len = Math.Min(len, 26);
            else if (h.Ctx == "walk-nav") len = Math.Min(len, 50);
            h.Due = now + 0.35 + len / (double)cps + 0.40 + Rnd.NextDouble() * 0.10;
        }
        lock (Gate) { Inbox.Add(h); HeardCount++; }
    }

    private static long _lastLine;
    private static double _markerAt = double.NegativeInfinity, _markerTurnAt = double.NegativeInfinity;
    private static int _fresh;
    private static float _mPan;
    private static string _mRel = "rowno";
    private static int _arrivals;
    private static double _arrivalAt = double.NegativeInfinity;
    private static bool _threatOn;
    private static double _threatAt = double.NegativeInfinity;
    private static float _tPan, _tVol;
    private static string _tBarwa = "jasna";
    private static double _alarmAt = double.NegativeInfinity;
    private static double _thumpAt = double.NegativeInfinity;
    private static float _thumpPan;
    private static double _thumpHandled = double.NegativeInfinity, _sideUntil = double.NegativeInfinity;
    private static int _thumpRun, _sideDir;
    private static double _failAt = double.NegativeInfinity, _failEmitAt = double.NegativeInfinity;
    private static double _arrivalEmitAt = double.NegativeInfinity;
    private static bool _learnedExit;
    private static double _keyAt = double.NegativeInfinity;
    private static long _cause;
    private static double _causeAt;

    private static bool _exitSelected;
    private static bool _selWaiting, _inPassages;
    private static double _selKeyAt = double.NegativeInfinity;
    private static int _selPresses;
    private static string _navText;
    private static double _navEmitAt = double.NegativeInfinity;
    private static bool _navNew;
    private static double _faceAt = double.NegativeInfinity;

    private static double _trackAt = double.NegativeInfinity;
    private static float _tkPan;
    private static string _tkRel = "rowno";
    private static int _tkFresh;

    private static void ResetAttempt()
    {
        _trackAt = double.NegativeInfinity;
        _tkFresh = 0;
        _markerAt = _markerTurnAt = double.NegativeInfinity;
        _fresh = 1;
        _mPan = 0f; _mRel = "rowno";
        _arrivals = 0;
        _arrivalAt = _arrivalEmitAt = double.NegativeInfinity;
        _threatOn = false;
        _threatAt = double.NegativeInfinity;
        _alarmAt = double.NegativeInfinity;
        _thumpAt = double.NegativeInfinity;
        _faceAt = double.NegativeInfinity;
        _selWaiting = false;
    }

    private static void ResetAll()
    {
        ResetAttempt();
        _exitSelected = false;
        _inPassages = false;
        _selPresses = 0;
        _navText = null;
        _navNew = false;
        _failAt = _failEmitAt = double.NegativeInfinity;
        _keyAt = double.NegativeInfinity;
    }

    private static float Coarse(float pan) => (float)(Math.Round(pan * 4) / 4.0);

    private static void Perceive(Heard h)
    {
        _lastLine = h.Line;
        if (h.Kind == "SND")
        {
            float pan = Coarse(h.Pan);
            switch (h.G)
            {
                case "rt.droga":
                    if (h.At < _failEmitAt || h.At < _arrivalEmitAt) break;
                    _markerAt = h.Due;
                    if (h.At > _markerTurnAt + 0.05) { _mPan = pan; _mRel = h.Rel; _fresh++; }
                    _cause = h.Line; _causeAt = h.At;
                    break;
                case "rt.dojscie":
                    _arrivals++; _arrivalAt = h.Due; _arrivalEmitAt = h.At;
                    _markerAt = double.NegativeInfinity;
                    _cause = h.Line; _causeAt = h.At;
                    Axis("Vertical", 0f);
                    if (_horiz != 0f) Axis("Horizontal", 0f);
                    break;
                case "rt.cel":
                    if (h.E == "cisza") { _threatOn = false; break; }
                    _threatOn = true; _threatAt = h.Due; _tPan = pan; _tVol = h.Vol; _tBarwa = h.Barwa;
                    break;
                case "rt.alarm":
                    _alarmAt = h.Due; _cause = h.Line; _causeAt = h.At;
                    break;
                case "rt.przeszkoda":
                    _thumpAt = h.Due; _thumpPan = pan; _cause = h.Line; _causeAt = h.At;
                    break;
                case "rt.namiar":
                    if (h.E != "tik") { _trackAt = double.NegativeInfinity; break; }
                    _trackAt = h.Due;
                    if (h.At > _markerTurnAt + 0.05) { _tkPan = pan; _tkRel = h.Rel; _tkFresh++; }
                    _cause = h.Line; _causeAt = h.At;
                    break;
            }
            return;
        }
        string t = h.Text ?? string.Empty;
        if (h.Ctx == "rt-fail")
        {
            if (t.Contains("wróciła") || _arrivals >= 3)
            {
                if (!_learnedExit) ModLog.Line("TEST-EAR", $"wniosek po próbie {Attempt}: po ostatnim dojściu nie czekać");
                _learnedExit = true;
            }
            _failAt = h.Due;
            _failEmitAt = h.At;
            ModLog.Line("TEST-EAR", $"usłyszana porażka w próbie {Attempt}: {t}");
            Attempt++;
            ResetAttempt();
            Release(h.Line, h.At);
            return;
        }
        if (t.Contains("Wychodzisz z piwnicy")) { Exited = true; Release(h.Line, h.At); return; }
        if (h.Ctx == "walk-nav")
        {
            if (t.StartsWith("Zwrócony do:", StringComparison.Ordinal) && !t.Contains(ExitName))
            {
                _exitSelected = false;
                ModLog.Line("TEST-EAR", $"zwrot nie do przejścia na górę, zaznaczam od nowa: {t}");
            }
            else if (t.StartsWith("Nie ma zaznaczonego celu", StringComparison.Ordinal)) _exitSelected = false;
            if (h.At >= _selKeyAt && (ListAnswer.IsMatch(t) || t.Contains(", 0 celów") || t.Contains("nic.")))
            {
                _navText = t; _navEmitAt = h.At; _navNew = true;
                _cause = h.Line; _causeAt = h.At;
            }
        }
    }

    private const string ExitName = "Schody na górę";
    private static readonly Regex ListAnswer = new(@"\d+ z \d+|\d+ cel", RegexOptions.Compiled);

    private static float _vert, _horiz;

    private static void Axis(string name, float v)
    {
        if (name == "Vertical") { if (Math.Abs(_vert - v) < 0.01f) return; _vert = v; }
        else { if (Math.Abs(_horiz - v) < 0.01f) return; _horiz = v; }
        TestInput.Axis(name, v, _cause, Clock - _causeAt);
    }

    private static void Release(long line, double at)
    {
        _vert = _horiz = 0f;
        TestInput.ReleaseAll(line, Clock - at);
    }

    private static bool KeyReady(double now, double gap = 0.35) => now - _keyAt >= gap && Input.Keys.SyntheticPending == 0;

    private static void Turned(double now)
    {
        _keyAt = now;
        _markerTurnAt = now;
        _fresh = 0;
        _tkFresh = 0;
    }

    private static void Turn(double now, int dir, bool big)
    {
        if (big) Input.Keys.Inject(dir > 0 ? Input.Keys.TurnRight : Input.Keys.TurnLeft, null, Input.Keys.ShiftKey);
        else Input.Keys.Inject(dir > 0 ? Input.Keys.TurnRight : Input.Keys.TurnLeft);
        Turned(now);
    }

    private static void TurnBack(double now)
    {
        Input.Keys.Inject(Input.Keys.TurnBack);
        Turned(now);
    }

    public static void Tick()
    {
        if (!_on) return;
        double now = Clock;
        List<Heard> due = null;
        lock (Gate)
        {
            for (int i = Inbox.Count - 1; i >= 0; i--)
            {
                if (Inbox[i].Due > now) continue;
                (due ??= new List<Heard>()).Add(Inbox[i]);
                Inbox.RemoveAt(i);
            }
        }
        if (due != null) foreach (var h in due.OrderBy(x => x.Due)) Perceive(h);
        if (Exited) return;

        string strat = _strategyFor(Attempt);
        if (strat == "stoj") { if (_vert != 0f || _horiz != 0f) Release(_lastLine, now); return; }

        if (now - _failAt < 1.5) { if (_vert != 0f || _horiz != 0f) Release(_lastLine, now); return; }
        bool markerLive = now - _markerAt < 1.2;
        if (_arrivals == 0 && !markerLive && now - _failAt < 30)
        {
            double ph = (now - _failAt - 1.5) % 1.2;
            if (_horiz != 0f) Axis("Horizontal", 0f);
            Axis("Vertical", ph < 0.5 ? 1f : 0f);
            return;
        }

        if (_thumpAt > _thumpHandled && _vert > 0f && Math.Abs(_thumpPan) < 0.9f)
        {
            _thumpHandled = _thumpAt;
            _thumpRun = now - _sideUntil < 1.5 ? _thumpRun + 1 : 1;
            int dir = Math.Abs(_mPan) >= 0.25f ? Math.Sign(_mPan) : (_thumpPan > 0 ? -1 : 1);
            if ((_thumpRun - 1) / 3 % 2 == 1) dir = -dir;
            _sideDir = dir;
            _sideUntil = now + 0.5;
        }
        if (now < _sideUntil) Axis("Horizontal", _sideDir);
        else if (_horiz != 0f) Axis("Horizontal", 0f);

        if (markerLive) { FollowMarker(now); return; }

        if (now - _alarmAt < 1.2 && (_arrivals == 0 || (_threatOn && now - _threatAt < 1.0)))
        {
            if (_threatOn && now - _threatAt < 1.0)
            {
                Axis("Vertical", _tBarwa == "jasna" ? -1f : 1f);
                Axis("Horizontal", Math.Abs(_tPan) >= 0.25f ? -Math.Sign(_tPan) : 0f);
            }
            else Axis("Vertical", 1f);
            return;
        }

        if (_arrivals >= 3 && strat != "czekaj" && _learnedExit && now - _arrivalAt >= 0.5) { ExitWalk(now); return; }
        Axis("Vertical", 0f);
        if (_arrivals >= 3) { SelectExit(now); return; }
        if (_arrivals > 0) SelectExit(now);
    }

    private static void FollowMarker(double now)
    {
        if (_fresh == 0) return;
        float ap = Math.Abs(_mPan);
        int side = _mPan >= 0f ? 1 : -1;
        if (_mRel == "nizej")
        {
            if (!KeyReady(now)) { Axis("Vertical", 0f); return; }
            if (ap >= 0.75f) Turn(now, side, true); else TurnBack(now);
            Axis("Vertical", 1f);
            return;
        }
        if (_mRel == "rowno" || ap >= 1.0f)
        {
            if (!KeyReady(now)) { Axis("Vertical", 0f); return; }
            Turn(now, side, true);
            Axis("Vertical", 1f);
            return;
        }
        if (ap >= 0.5f && KeyReady(now)) Turn(now, side, false);
        Axis("Vertical", 1f);
    }

    private static void SelectExit(double now)
    {
        if (_exitSelected || _selPresses >= 12) return;
        if (_selWaiting)
        {
            if (!_navNew)
            {
                if (now - _selKeyAt > 10.0) _selWaiting = false;
                return;
            }
            _navNew = false;
            _selWaiting = false;
            string t = _navText ?? string.Empty;
            if (t.StartsWith(ExitName, StringComparison.Ordinal) || t.Contains(". " + ExitName + ","))
            {
                _exitSelected = true;
                ModLog.Line("TEST-EAR", $"przejście na górę zaznaczone po {_selPresses} klawiszach: {t}");
                return;
            }
            if (t.StartsWith("Przejścia i drzwi", StringComparison.Ordinal)) _inPassages = true;
            else if (!Regex.IsMatch(t, @"^\S.*, \d+ z \d+,")) _inPassages = false;
        }
        if (!KeyReady(now, 0.5)) return;
        _navNew = false;
        _selKeyAt = now;
        _keyAt = now;
        _selWaiting = true;
        _selPresses++;
        if (_inPassages) Input.Keys.Inject(Input.Keys.ItemNext);
        else Input.Keys.Inject(Input.Keys.ItemNext, null, Input.Keys.ShiftKey);
    }

    private static void ExitWalk(double now)
    {
        if (!_exitSelected) { Axis("Vertical", 0f); SelectExit(now); return; }
        if (now - _trackAt < 1.0)
        {
            if (_tkFresh == 0) { Axis("Vertical", 1f); return; }
            float ap = Math.Abs(_tkPan);
            int side = _tkPan >= 0f ? 1 : -1;
            if (_tkRel == "nizej")
            {
                if (!KeyReady(now)) { Axis("Vertical", 0f); return; }
                if (ap >= 0.75f) Turn(now, side, true); else TurnBack(now);
            }
            else if (_tkRel == "rowno" || ap >= 1.0f) { if (KeyReady(now)) Turn(now, side, true); }
            else if (ap >= 0.5f && KeyReady(now)) Turn(now, side, false);
            Axis("Vertical", 1f);
            return;
        }
        if (now - _faceAt > 1.2 && KeyReady(now))
        {
            Input.Keys.Inject(Input.Keys.ItemDescribe, null, Input.Keys.ShiftKey);
            _faceAt = now;
            Turned(now);
        }
        Axis("Vertical", 1f);
    }
}
