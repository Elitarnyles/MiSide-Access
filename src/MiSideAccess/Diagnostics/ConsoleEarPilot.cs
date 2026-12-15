using System.Globalization;
using System.Text.RegularExpressions;

namespace MiSideAccess.Diagnostics;

internal static class ConsoleEarPilot
{
    private sealed class Heard
    {
        public long Line;
        public double T;
        public double Delay;
        public string Kind;
        public string Voice;
        public string Ev;
        public float Pan;
        public double Hz;
        public string Text;
    }

    private static readonly object Gate = new();
    private static readonly Queue<Heard> Inbox = new();
    private static readonly Random Rnd = new(4242);
    private static bool _on;
    private static double _latency = 0.085;
    private static string _strategy = "naive";

    private static readonly Regex SndRx = new(@"g=(\S+) e=(\S+) pan=([+-]?\d+\.\d+) hz=(\d+)", RegexOptions.Compiled);

    private static double Clock => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

    public static int HeardCount { get; private set; }

    public static bool On => _on;

    public static void Start(string why, string strategy, int latencyMs)
    {
        lock (Gate) Inbox.Clear();
        ResetState();
        _strategy = string.IsNullOrEmpty(strategy) ? "naive" : strategy;
        _latency = latencyMs > 0 ? latencyMs / 1000.0 : 0.085;
        _on = true;
        ModLog.Observer = OnLine;
        ModLog.Line("TEST-EAR", $"słuchacz włączony ({why}, strategia w walce: {_strategy}); słyszy tylko wiersze SND i SAY-TEST, z opóźnieniem dźwięku {_latency * 1000:F0} ms i reakcji 0,40–0,50 s; wysokość tylko względnie, odległość z rytmu");
    }

    public static void Stop(string why)
    {
        if (!_on) return;
        _on = false;
        ModLog.Observer = null;
        TestInput.ReleaseAll(_lastLine, Math.Max(0.4, Clock - _lastLineT));
        ModLog.Line("TEST-EAR", $"słuchacz wyłączony ({why}); odebranych wierszy {HeardCount}; rund usłyszanych {_roundsHeard}, kopnięć usłyszanych {_kicksHeard}");
    }

    private static void OnLine(long no, string kind, string text)
    {
        if (!_on) return;
        if (kind != "SND" && kind != "SAY-TEST") return;
        var h = new Heard { Line = no, T = Clock, Kind = kind, Text = text };
        h.Delay = (kind == "SND" ? _latency : 0.0) + 0.40 + Rnd.NextDouble() * 0.10;
        if (kind == "SND")
        {
            var m = SndRx.Match(text);
            if (!m.Success) return;
            h.Voice = m.Groups[1].Value;
            h.Ev = m.Groups[2].Value;
            h.Pan = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            h.Hz = double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
        }
        lock (Gate) { Inbox.Enqueue(h); HeardCount++; }
    }

    private static long _lastLine;
    private static double _lastLineT;

    private static double _mitaHeardAt = double.NegativeInfinity;
    private static bool _mitaLoop;
    private static long _mitaLine, _loopLine;
    private static double _mitaLineT, _loopLineT;
    private static double _lastKick = double.NegativeInfinity;
    private static int _side;
    private static int _roundsHeard;
    private static bool _inRoundHeard;
    private static double _crouchUntil = double.NegativeInfinity;
    private static long _kickLine;
    private static double _kickLineT;
    private static int _kicksHeard;

    private static double _targetHeardAt = double.NegativeInfinity;
    private static double _prevImpulseAt = double.NegativeInfinity;
    private static float _tx, _ty, _dist = 5f;
    private static long _targetLine;
    private static double _targetLineT;

    private static string _mode;

    private static void ResetState()
    {
        _mitaHeardAt = _targetHeardAt = _prevImpulseAt = double.NegativeInfinity;
        _mitaLoop = false;
        _lastKick = double.NegativeInfinity;
        _crouchUntil = double.NegativeInfinity;
        _side = 0;
        _roundsHeard = 0;
        _kicksHeard = 0;
        _inRoundHeard = false;
        _tx = _ty = 0f;
        _dist = 5f;
        _mode = null;
        HeardCount = 0;
    }

    private static float Coarse(float pan) => (float)(Math.Round(pan * 4) / 4.0);

    private static double Semi(double hz, double reference) => hz <= 0 ? 0 : 12 * Math.Log(hz / reference, 2);

    private static void Perceive(Heard h, double now)
    {
        _lastLine = h.Line;
        _lastLineT = h.T;
        if (h.Kind != "SND") return;
        float pan = Coarse(h.Pan);
        if (h.Voice == "walka.mita")
        {
            _mode = "walka";
            if (h.Ev == "cisza") { _mitaLoop = false; return; }
            if (!_inRoundHeard || now - _mitaHeardAt > 1.5) { _roundsHeard++; _inRoundHeard = true; }
            _mitaHeardAt = now;
            _mitaLoop = h.Ev == "ciagly";
            _mitaLine = h.Line; _mitaLineT = h.T;
            if (_mitaLoop) { _loopLine = h.Line; _loopLineT = h.T; }
            if (Math.Abs(pan) >= 0.25f) _side = pan > 0 ? 1 : -1;
        }
        else if (h.Voice == "walka.atak")
        {
            _kicksHeard++;
            _kickLine = h.Line; _kickLineT = h.T;
            _crouchUntil = now + 0.6;
        }
        else if (h.Voice == "pingwiny.cel" && h.Ev == "impuls")
        {
            _mode = "lod";
            float x = pan * 6f;
            double s = Semi(h.Hz, 600);
            float y = Math.Abs(s) < 1 ? 0f : (float)(Math.Sign(s) * (Math.Abs(s) <= 4 ? 2.0 : 4.5));
            double interval = now - _prevImpulseAt;
            if (interval > 0.03 && interval < 0.8) _dist = interval < 0.075 ? 0.5f : (float)Math.Clamp((interval - 0.06) / 0.05, 0.5, 9.0);
            _prevImpulseAt = now;
            _tx = x; _ty = y;
            _targetHeardAt = now;
            _targetLine = h.Line; _targetLineT = h.T;
        }
    }

    public static void Tick()
    {
        if (!_on) return;
        double now = Clock;
        while (true)
        {
            Heard h;
            lock (Gate)
            {
                if (Inbox.Count == 0) break;
                h = Inbox.Peek();
                if (h.T + h.Delay > now) break;
                Inbox.Dequeue();
            }
            Perceive(h, now);
        }
        if (_mode == "walka") Fight(now);
        else if (_mode == "lod") Ice(now);
    }

    private static void Fight(double now)
    {
        bool active = _mitaLoop || now - _mitaHeardAt < 0.8;
        if (!active)
        {
            _inRoundHeard = false;
            TestInput.ReleaseAll(_lastLine, now - _lastLineT);
            return;
        }
        if (_strategy == "passive3" && _roundsHeard <= 3) return;
        double age = now - _mitaLineT;
        bool crouch = now < _crouchUntil;
        TestInput.Hold("Down", crouch, crouch ? _kickLine : _mitaLine, crouch ? now - _kickLineT : age);
        if (!_mitaLoop)
        {
            TestInput.Hold(_side >= 0 ? "Left" : "Right", false, _mitaLine, age);
            TestInput.Hold(_side >= 0 ? "Right" : "Left", true, _mitaLine, age);
            return;
        }
        TestInput.Hold("Left", false, _loopLine, now - _loopLineT);
        TestInput.Hold("Right", false, _loopLine, now - _loopLineT);
        if (now - _lastKick >= 0.2)
        {
            _lastKick = now;
            TestInput.Tap("Interactive", _loopLine, now - _loopLineT);
        }
    }

    private static void Ice(double now)
    {
        bool active = now - _targetHeardAt < 1.0;
        if (!active)
        {
            TestInput.ReleaseAll(_lastLine, now - _lastLineT);
            return;
        }
        double age = now - _targetLineT;
        float h = _dist <= 0.6f ? 0f : (Math.Abs(_tx) >= 0.75f ? Math.Sign(_tx) : 0f);
        float v = _dist <= 0.6f ? 0f : (Math.Abs(_ty) > 0.1f ? Math.Sign(_ty) : 0f);
        TestInput.Axis("Horizontal", h, _targetLine, age);
        TestInput.Axis("Vertical", v, _targetLine, age);
    }
}
