namespace MiSideAccess.Gameplay;

internal sealed class WarnedUseCore
{
    internal enum Verdict { Pass, First, Confirm }

    private readonly float _window;
    private string _armedKey, _armedVia;
    private float _armedAt = float.NegativeInfinity, _armedUntil = float.NegativeInfinity;

    internal WarnedUseCore(float window) { _window = window; }

    internal string ExpiredKey { get; private set; }
    internal string ExpiredVia { get; private set; }
    internal float ExpiredAge { get; private set; }
    internal float ArmedAge { get; private set; }

    internal float ArmedUntil => _armedKey == null ? float.NegativeInfinity : _armedUntil;

    internal void Reset() { _armedKey = null; _armedVia = null; _armedAt = _armedUntil = float.NegativeInfinity; }

    internal Verdict Decide(string key, string via, float now, bool on, float extra = 0f)
    {
        ExpiredKey = null;
        ExpiredVia = null;
        if (!on) return Verdict.Pass;
        if (_armedKey == key && _armedVia == via && now <= _armedUntil)
        {
            ArmedAge = now - _armedAt;
            _armedKey = null;
            _armedVia = null;
            return Verdict.Confirm;
        }
        if (_armedKey != null) { ExpiredKey = _armedKey; ExpiredVia = _armedVia; ExpiredAge = now - _armedAt; }
        _armedKey = key;
        _armedVia = via;
        _armedAt = now;
        _armedUntil = now + Math.Max(0f, extra) + _window;
        return Verdict.First;
    }
}
