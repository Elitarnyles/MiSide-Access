using System.Globalization;
using System.Text.RegularExpressions;
using MiSideAccess.Config;

namespace MiSideAccess.Diagnostics;

internal sealed class Ear
{
    public sealed class Heard
    {
        public long Line;
        public double At, Due;
        public string Kind, Ctx, Text;
        public string G, E, Rel, Barwa;
        public float Pan, Gap, Vol;
    }

    private static readonly Regex SndRx = new(@"g=(\S+) e=(\S+) pan=([+-]?\d+\.\d+) rel=(\S+) barwa=(\S+) gap=(\d+\.\d+) vol=(\d+\.\d+)", RegexOptions.Compiled);
    private static readonly Regex SayRx = new(@"^\[([^\]]*)\]( \+)?( \(powtórka\))?( \(klawisz\))? (.*)$", RegexOptions.Compiled);

    private readonly object _gate = new();
    private readonly List<Heard> _inbox = new();
    private Action<long, string, string> _chained;
    private readonly Action<long, string, string> _handler;
    private bool _on;
    private readonly Random _rnd;
    private readonly int _sense;

    public Ear(int seed, int sense = 0)
    {
        _rnd = new Random(seed);
        _sense = sense;
        _handler = OnLine;
    }

    public static double Clock => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

    public bool On => _on;

    public void Start()
    {
        if (_on) return;
        lock (_gate) _inbox.Clear();
        _chained = ModLog.Observer;
        ModLog.Observer = _handler;
        _on = true;
    }

    public void Stop()
    {
        if (!_on) return;
        _on = false;
        if (ModLog.Observer == _handler) ModLog.Observer = _chained;
        _chained = null;
    }

    private void OnLine(long no, string kind, string text)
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
            var m = SndRx.Match(ear);
            if (!m.Success) return;
            h.G = m.Groups[1].Value;
            h.E = m.Groups[2].Value;
            h.Pan = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            h.Rel = m.Groups[4].Value;
            h.Barwa = m.Groups[5].Value;
            h.Gap = float.Parse(m.Groups[6].Value, CultureInfo.InvariantCulture);
            h.Vol = float.Parse(m.Groups[7].Value, CultureInfo.InvariantCulture);
            h.Due = now + 0.085 + 0.40 + _rnd.NextDouble() * 0.10;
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
            if (_sense > 0 && (h.Ctx == "walk-nav" || h.Ctx == "walk-result")) len = Math.Min(len, _sense);
            h.Due = now + 0.35 + len / (double)cps + 0.40 + _rnd.NextDouble() * 0.10;
        }
        lock (_gate) _inbox.Add(h);
    }

    public List<Heard> Due()
    {
        double now = Clock;
        var due = new List<Heard>();
        lock (_gate)
        {
            for (int i = _inbox.Count - 1; i >= 0; i--)
            {
                if (_inbox[i].Due > now) continue;
                due.Add(_inbox[i]);
                _inbox.RemoveAt(i);
            }
        }
        due.Sort((a, b) => a.Due.CompareTo(b.Due));
        return due;
    }

    public static float Meters(string s)
    {
        if (string.IsNullOrEmpty(s)) return -1f;
        if (s.Contains("mniej niż")) return 0.05f;
        var m = Regex.Match(s, @"(\d+)(?:,(\d))?\s*metr");
        if (!m.Success) return -1f;
        float v = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        if (m.Groups[2].Success) v += int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) / 10f;
        return v;
    }
}
