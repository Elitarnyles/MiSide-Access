#if FULL
namespace MiSideAccess.Scenes.Location11;

internal sealed class PrayerGuardCore
{
    public const float Window = 2f;

    public const float MinGap = 0.6f;

    public const float Settle = 1f;

    public const float OpenX = 55f;

    public enum Verdict { Pass, First, Ignored }

    private float _openedAt = float.NegativeInfinity;
    private float _firstAt = float.NegativeInfinity;
    private float _windowFrom = float.PositiveInfinity;
    private float _lastAt = float.NegativeInfinity;

    private bool Armed => !float.IsNegativeInfinity(_firstAt);

    public void FrameOpened(float now) { Reset(); _openedAt = now; }

    public Verdict Decide(bool wouldOpen, float now, float speakSeconds)
    {
        float last = _lastAt;
        _lastAt = now;
        if (!wouldOpen) { ClearFirst(); return Verdict.Pass; }
        if (now - _openedAt < Settle) return Verdict.Ignored;
        if (Armed && now >= _windowFrom && now - _windowFrom <= Window && now - _firstAt >= MinGap && now - last >= MinGap)
        {
            ClearFirst();
            return Verdict.Pass;
        }
        if (Armed && now <= _windowFrom + Window) return Verdict.Ignored;
        _firstAt = now;
        _windowFrom = now + (speakSeconds > 0f ? speakSeconds : 0f);
        return Verdict.First;
    }

    public bool Allow(bool wouldOpen, float now) => Decide(wouldOpen, now, 0f) == Verdict.Pass;

    private void ClearFirst() { _firstAt = float.NegativeInfinity; _windowFrom = float.PositiveInfinity; }

    public void Reset() { ClearFirst(); _lastAt = float.NegativeInfinity; _openedAt = float.NegativeInfinity; }
    public static bool WouldOpen(float caseX) => caseX == OpenX;

    public static bool ZoneVisible(bool listOn, bool fogActive, bool zoneActive, bool roomActive, float x, float y, float z)
        => listOn && fogActive && zoneActive && !roomActive && y > 3f && x > 5f && x < 32f && z < -119.5f && z > -142f;

    public static bool Balcony(float x, float y, float z) => y > 3f && y < 9f && x > 3f && x <= 13f && z < -125f && z > -142f;
}
#endif
