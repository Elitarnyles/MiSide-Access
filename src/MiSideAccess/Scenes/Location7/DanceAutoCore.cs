#if FULL
namespace MiSideAccess.Scenes.Location7;

internal sealed class DanceAutoCore
{
    internal const float YStart = 586f, YEnd = -93f, WinLo = 20f, WinHi = 190f, YCenter = 105f;

    internal const float Rate = 0.5f;

    internal const float OffsetMax = 0.3f;

    internal static float PressOffset(float move, float midMove) => (move - midMove) / Rate;

    internal static bool Advice(float sum, int count, int leadMs, out int meanMs, out int suggestMs)
    {
        meanMs = 0;
        suggestMs = leadMs;
        if (count < 5) return false;
        meanMs = (int)System.Math.Round(sum / count * 1000f);
        int s = (int)(System.Math.Round((leadMs + meanMs) / 10.0) * 10);
        suggestMs = s < 100 ? 100 : s > 1500 ? 1500 : s;
        return true;
    }


    internal static float YOf(float v) => YStart + (YEnd - YStart) * v;

    internal static float MoveAtY(Func<float, float> curve, float y)
    {
        float lo = 0f, hi = 1f;
        for (int i = 0; i < 40; i++)
        {
            float mid = 0.5f * (lo + hi);
            if (YOf(curve(mid)) > y) lo = mid; else hi = mid;
        }
        return 0.5f * (lo + hi);
    }

    internal static float SecondsToCenter(float move, float centerMove) => (centerMove - move) / Rate;

    internal static bool PressNow(float y, bool hit) => !hit && y > WinLo && y < WinHi;

    internal static bool CueNow(float move, float centerMove, float lead, float latency, bool cued) =>
        !cued && SecondsToCenter(move, centerMove) <= lead + latency;

    internal static float Hermite(float t, float m0, float m1)
    {
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        float t2 = t * t, t3 = t2 * t;
        return (t3 - 2f * t2 + t) * m0 + (-2f * t3 + 3f * t2) + (t3 - t2) * m1;
    }
}
#endif
