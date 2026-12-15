namespace MiSideAccess.A11y.Sound;

public enum Wave
{
    Sine,
    Triangle,
    Hollow,
    Rumble,
    Crack,
    Muffled,
    TrianglePulse,
    MuffledPulse,
}

public static class Synth
{
    private static double Sample(Wave w, double phase)
    {
        double x = 2 * Math.PI * phase;
        switch (w)
        {
            case Wave.Triangle:
            {
                double p = phase - Math.Floor(phase);
                double tri = p < 0.25 ? 4 * p : p < 0.75 ? 2 - 4 * p : 4 * p - 4;
                return 0.85 * tri + 0.15 * Math.Sin(2 * x);
            }
            case Wave.Hollow:
                return 0.62 * Math.Sin(x) + 0.26 * Math.Sin(3 * x) + 0.12 * Math.Sin(5 * x);
            case Wave.Muffled:
                return 0.7 * Math.Sin(x);
            default:
                return Math.Sin(x);
        }
    }

    public static float[] Tone(int rate, double hz, double seconds, Wave wave, double attack = 0.004, double release = 0.006, double gain = 0.9)
    {
        int n = Math.Max(16, (int)Math.Round(rate * seconds));
        var data = new float[n];
        int a = Math.Max(1, (int)(rate * attack)), r = Math.Max(1, (int)(rate * release));
        var rnd = new Random(1234);
        double lp = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)rate;
            double v;
            if (wave == Wave.Crack)
            {
                double noise = rnd.NextDouble() * 2 - 1;
                double decay = Math.Exp(-t / 0.012);
                v = 0.55 * noise * decay + 0.6 * Math.Sin(2 * Math.PI * hz * t);
            }
            else if (wave == Wave.Rumble)
            {
                double noise = rnd.NextDouble() * 2 - 1;
                lp += (noise - lp) * 0.15;
                v = 0.6 * Math.Sin(2 * Math.PI * hz * t) + 1.6 * lp;
            }
            else v = Sample(wave, hz * t);
            double env = 1.0;
            if (i < a) env = i / (double)a;
            if (n - 1 - i < r) env = Math.Min(env, (n - 1 - i) / (double)r);
            data[i] = (float)Math.Clamp(v * env * gain, -1.0, 1.0);
        }
        return data;
    }

    public static float[] Thump(int rate, double fromHz = 180, double seconds = 0.09, double gain = 0.9)
    {
        int n = Math.Max(16, (int)Math.Round(rate * seconds));
        var data = new float[n];
        var rnd = new Random(4321);
        double lp = 0, phase = 0;
        int a = Math.Max(1, (int)(rate * 0.002)), r = Math.Max(1, (int)(rate * 0.01));
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)rate;
            double hz = fromHz * Math.Pow(0.5, t / seconds);
            phase += hz / rate;
            lp += ((rnd.NextDouble() * 2 - 1) - lp) * 0.25;
            double v = 0.7 * Math.Sin(2 * Math.PI * phase) + 1.1 * lp * Math.Exp(-t / 0.025);
            double env = 1.0;
            if (i < a) env = i / (double)a;
            if (n - 1 - i < r) env = Math.Min(env, (n - 1 - i) / (double)r);
            data[i] = (float)Math.Clamp(v * env * gain, -1.0, 1.0);
        }
        return data;
    }

    public static float[] RefTone(int rate, double refHz, double hz, double refSeconds, double gapSeconds, double seconds, Wave wave)
    {
        var a = Tone(rate, refHz, refSeconds, wave, gain: 0.7);
        var b = Tone(rate, hz, seconds, wave);
        int gap = (int)(rate * gapSeconds);
        var data = new float[a.Length + gap + b.Length];
        Array.Copy(a, 0, data, 0, a.Length);
        Array.Copy(b, 0, data, a.Length + gap, b.Length);
        return data;
    }

    public static float[] TwoTones(int rate, double hz1, double hz2, double each, Wave wave = Wave.Sine)
    {
        var a = Tone(rate, hz1, each, wave);
        var b = Tone(rate, hz2, each, wave);
        int gap = (int)(rate * 0.012);
        var data = new float[a.Length + gap + b.Length];
        Array.Copy(a, 0, data, 0, a.Length);
        Array.Copy(b, 0, data, a.Length + gap, b.Length);
        return data;
    }

    public static float[] Bell(int rate, double hz1 = 1319, double hz2 = 1976, double seconds = 0.35, double attack = 0.004, double gain = 0.8)
    {
        int n = Math.Max(16, (int)Math.Round(rate * seconds));
        var data = new float[n];
        int a = Math.Max(1, (int)(rate * attack)), r = Math.Max(1, (int)(rate * 0.01));
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)rate;
            double v = 0.55 * Math.Sin(2 * Math.PI * hz1 * t) + 0.45 * Math.Sin(2 * Math.PI * hz2 * t) * Math.Exp(-t / 0.12);
            double env = Math.Exp(-t / (seconds * 0.35));
            if (i < a) env *= i / (double)a;
            if (n - 1 - i < r) env *= (n - 1 - i) / (double)r;
            data[i] = (float)Math.Clamp(v * env * gain, -1.0, 1.0);
        }
        return data;
    }

    public static float[] Loop(int rate, double hz, Wave wave, out double actualHz, double gain = 0.9)
    {
        int periods = Math.Max(1, (int)Math.Round(hz * 0.25));
        int n = Math.Max(16, (int)Math.Round(periods * rate / hz));
        actualHz = periods * rate / (double)n;
        var data = new float[n];
        if (wave == Wave.Rumble)
        {
            var rnd = new Random(77);
            var raw = new double[2 * n];
            double lp = 0;
            for (int i = 0; i < raw.Length; i++) { lp += ((rnd.NextDouble() * 2 - 1) - lp) * 0.15; raw[i] = lp; }
            int fade = Math.Min(n / 4, rate / 50);
            for (int i = 0; i < n; i++)
            {
                double noise = raw[i];
                if (i < fade) { double w = i / (double)fade; noise = raw[i] * w + raw[n + i] * (1 - w); }
                double v = 0.6 * Math.Sin(2 * Math.PI * actualHz * i / rate) + 1.6 * noise;
                data[i] = (float)Math.Clamp(v * gain, -1.0, 1.0);
            }
            return data;
        }
        bool trem = wave == Wave.TrianglePulse || wave == Wave.MuffledPulse;
        Wave b = wave == Wave.TrianglePulse ? Wave.Triangle : wave == Wave.MuffledPulse ? Wave.Muffled : wave;
        for (int i = 0; i < n; i++)
        {
            double t = trem ? 0.15 + 0.85 * (0.5 - 0.5 * Math.Cos(2 * Math.PI * 2.0 * i / n)) : 1.0;
            data[i] = (float)(Sample(b, actualHz * i / rate) * gain * t);
        }
        return data;
    }

    public static double Rms(float[] data)
    {
        if (data == null || data.Length == 0) return 0;
        double s = 0;
        foreach (var v in data) s += v * (double)v;
        return Math.Sqrt(s / data.Length);
    }
}
