using MiSideAccess.Config;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class TestPerf
{
    private static readonly int[] Hist = new int[501];
    private static long _frames;

    public static void Tick()
    {
        if (Settings.DevRunCount != 1) return;
        try
        {
            if (!Gameplay.GameplayGate.InWalkFamily) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            int ms = Math.Min(500, (int)Math.Round(dt * 1000f));
            Hist[ms]++;
            _frames++;
        }
        catch { }
    }

    public static float MedianFps
    {
        get
        {
            if (_frames < 30) return -1f;
            long half = _frames / 2, acc = 0;
            for (int i = 0; i < Hist.Length; i++)
            {
                acc += Hist[i];
                if (acc >= half) return i <= 0 ? 1000f : 1000f / i;
            }
            return -1f;
        }
    }

    public static string OtherGame => PrefsGuard.OtherGame;

    public static bool InfoOnly
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(OtherGame)) return true;
            float m = MedianFps;
            return m > 0f && m < 30f;
        }
    }

    public static string Why()
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(OtherGame)) parts.Add("działała inna gra");
        float m = MedianFps;
        if (m > 0f) parts.Add($"mediana {m:F0} klatek na sekundę");
        return parts.Count == 0 ? "bez pomiaru" : string.Join(", ", parts);
    }

    public static void Report() => ModLog.Line("FPS", $"rozgrywka: {Why()} (klatek {_frames}); warunki płynności {(InfoOnly ? "jako informacja" : "jako warunki")}");

    public static void Check(Action<bool, string> c, bool ok, string what)
    {
        if (ok || !InfoOnly) { c(ok, what); return; }
        ModLog.Line("TEST-CHECK", $"info {what} (informacja, nie porażka: {Why()})");
    }
}