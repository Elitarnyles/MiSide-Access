#if FULL
namespace MiSideAccess.Scenes.Location7;

internal sealed class RaceTrack
{
    public readonly int Count;
    public readonly double[] S, Kap, Wl, Wr, Line;
    public readonly (double S, double D)[] Coins;
    public readonly double FinishS;

    public RaceTrack(double[] s, double[] kap, double[] wl, double[] wr, double[] line, (double S, double D)[] coins, double finishS)
    {
        Count = s.Length; S = s; Kap = kap; Wl = wl; Wr = wr; Line = line; Coins = coins; FinishS = finishS;
    }

    public int Seg(double s)
    {
        if (s <= S[0]) return 0;
        if (s >= S[Count - 1]) return Count - 2;
        int lo = 0, hi = Count - 1;
        while (hi - lo > 1) { int m = (lo + hi) >> 1; if (S[m] <= s) lo = m; else hi = m; }
        return lo;
    }

    private double Lerp(double[] a, double s)
    {
        if (s <= S[0]) return a[0];
        if (s >= S[Count - 1]) return a[Count - 1];
        int i = Seg(s);
        double t = (s - S[i]) / Math.Max(1e-6, S[i + 1] - S[i]);
        return a[i] + (a[i + 1] - a[i]) * t;
    }

    public double KapAt(double s) => s < S[0] ? 0 : Lerp(Kap, s);
    public double LineAt(double s) => Lerp(Line, s);
    public double WlAt(double s) => s < S[0] ? 8 : Lerp(Wl, s);
    public double WrAt(double s) => s < S[0] ? 8 : Lerp(Wr, s);
}

internal sealed class RaceCarModel
{
    public double SpeedMax = 150, SpeedRotate = 150;
    public double Accel = 1.0, Drag = 3.0;
    public const double Fixed = 0.02;
    public double NitroSet => SpeedMax / 5.0;
}

internal struct RaceCarState
{
    public double S, D, Psi, Vt, Vr, Sf, Fn;
    public double Speed => Math.Sqrt(Vt * Vt + Vr * Vr);
}

internal sealed class RaceSteer
{
    public RaceCarModel Model = new();
    private static readonly double[] SegT = { 0.08, 0.16, 0.25 };
    private static readonly double[] WSeg = { 0.5, 1.0, 1.5, 3.0 };

    public static void Step(ref RaceCarState c, RaceCarModel m, double kap, int rot, double dt)
    {
        c.Psi += rot * m.SpeedRotate * (Math.PI / 180.0) * (c.Sf / m.SpeedMax) * dt;
        double a = c.Sf * dt * Math.Max(1.0, c.Fn) * m.Accel;
        c.Vt += Math.Cos(c.Psi) * a;
        c.Vr += Math.Sin(c.Psi) * a;
        double damp = Math.Max(0, 1 - m.Drag * dt);
        c.Vt *= damp; c.Vr *= damp;
        c.Fn = Math.Max(1.0, c.Fn - 0.2 * dt);
        double den = 1 - kap * c.D;
        if (den < 0.2) den = 0.2;
        double ds = c.Vt / den * dt;
        c.S += ds;
        c.D += c.Vr * dt;
        double w = kap * ds;
        if (w != 0)
        {
            c.Psi -= w;
            double cw = Math.Cos(w), sw = Math.Sin(w);
            double vt = c.Vt * cw + c.Vr * sw, vr = -c.Vt * sw + c.Vr * cw;
            c.Vt = vt; c.Vr = vr;
        }
        c.Sf += (m.SpeedMax - c.Sf) * Math.Min(1.0, dt * 5);
    }

    public int Heading(in RaceCarState c, double kap, double dStar, double slope, double frameDt, int carry, double omega, double psiMax, double kapFf = double.NaN)
    {
        Plans++;
        double a = Math.Max(20.0, c.Sf * Model.Accel * Math.Max(1.0, c.Fn));
        double k = Model.Drag;
        double k1 = omega * omega / a;
        double k2 = Math.Max(0.0, (2 * omega - k) / a);
        double v = Math.Max(5.0, c.Vt);
        double kf = double.IsNaN(kapFf) ? kap : kapFf;
        double ff = Math.Asin(Math.Max(-0.9, Math.Min(0.9, kf * v * v / a)));
        double vrWant = v * slope;
        double psiStar = Math.Atan(slope) + ff + Math.Max(-psiMax, Math.Min(psiMax, k1 * (dStar - c.D) - k2 * (c.Vr - vrWant)));
        double rate = Model.SpeedRotate * (Math.PI / 180.0) * (c.Sf / Model.SpeedMax);
        double step = rate * Math.Max(RaceCarModel.Fixed, Math.Min(0.1, frameDt));
        double drift = -kap * v * frameDt;
        double err = psiStar - (c.Psi + drift);
        int bestA = 0; double best = double.MaxValue;
        for (int act = -1; act <= 1; act++)
        {
            int eff = act == 0 ? carry : act;
            double e = Math.Abs(err - eff * step);
            if (e < best - 1e-9 || (Math.Abs(e - best) < 1e-9 && act == 0)) { best = e; bestA = act; }
        }
        LastPsiStar = psiStar;
        return bestA;
    }

    public double LastPsiStar { get; private set; }

    public delegate double PathAt(double s);

    public int Plans { get; private set; }

    public int Choose(in RaceCarState start, Func<double, double> kapAt, PathAt target, Func<double, (double Lo, double Hi)> bounds, int carry, double frameDt, double psiLimit = 9)
    {
        Plans++;
        double best = double.MaxValue; int bestA = 0;
        frameDt = Math.Max(RaceCarModel.Fixed, Math.Min(0.1, frameDt));
        double[] segs = { frameDt, Math.Max(0.06, 2 * frameDt), SegT[2], 0.35 };
        int[] acts = new int[4];
        for (int a1 = -1; a1 <= 1; a1++)
            for (int a2 = -1; a2 <= 1; a2++)
                for (int a3 = -1; a3 <= 1; a3++)
                {
                    var c = start;
                    double cost = 0, t = 0, end = 0;
                    acts[0] = a1; acts[1] = a2; acts[2] = a3; acts[3] = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        end += segs[k];
                        while (t < end - 1e-9)
                        {
                            int rot = acts[k];
                            if (k == 0 && carry != 0 && rot == 0) rot = carry;
                            Step(ref c, Model, kapAt(c.S), rot, RaceCarModel.Fixed);
                            t += RaceCarModel.Fixed;
                        }
                        double e = c.D - target(c.S);
                        var (lo, hi) = bounds(c.S);
                        double over = c.D < lo ? lo - c.D : (c.D > hi ? c.D - hi : 0);
                        cost += WSeg[k] * e * e + 40.0 * over * over;
                        double pex = Math.Abs(c.Psi) - psiLimit;
                        if (pex > 0) cost += 200.0 * pex * pex;
                    }
                    double ds = 3.0;
                    double slope = (target(c.S + ds) - target(c.S - ds)) / (2 * ds);
                    double chi = Math.Atan2(c.Vr, Math.Max(1.0, c.Vt));
                    double he = chi - Math.Atan(slope);
                    double v = Math.Max(10, c.Speed);
                    cost += 0.004 * v * v * he * he;
                    cost += 0.01 * (Math.Abs(a1) + Math.Abs(a2) + Math.Abs(a3));
                    if (cost < best) { best = cost; bestA = a1; }
                }
        return bestA;
    }
}

internal sealed class RaceDriveCore
{
    public readonly RaceTrack Track;
    public readonly RaceSteer Steer = new();
    public RaceCarModel Model { get => Steer.Model; set => Steer.Model = value; }

    public RaceDriveCore(RaceTrack track) { Track = track; }

    public bool UseHeading = true;
    public double Omega = 2.5, PsiMax = 0.35, Preview = 0.12;
    public double NitroMaxKap = 0.02;
    public double FfPreview = 0.2;
    public int FfMode = 0;

    private double KapAvg(double s, double len)
    {
        double sum = 0; int n = 0;
        for (double u = s; u <= s + len + 1e-9; u += 1.5) { sum += Track.KapAt(u); n++; }
        return n > 0 ? sum / n : Track.KapAt(s);
    }

    public struct Rival { public double S, D, V; }

    public sealed class Input
    {
        public RaceCarState Car;
        public readonly List<Rival> Rivals = new();
        public bool NitroReady;
        public int Carry;
        public double FrameDt = 1 / 30.0;
        public int CoinsTaken;
    }

    public struct Output { public int Horizontal; public bool Shift; public string Why; }

    public int Nitros { get; private set; }
    public int Avoids { get; private set; }
    public string LastWhy { get; private set; } = "-";

    private readonly List<(double S0, double S1, double Dt)> _bumps = new();

    public void Reset() { Nitros = 0; Avoids = 0; _bumps.Clear(); LastWhy = "-"; }

    private double Base(double s) => s < Track.S[0] ? StartLine(s) : Track.LineAt(s);

    private double StartLine(double s) => Track.Line[0];

    public (double Lo, double Hi) Bounds(double s)
    {
        double lo = -(Track.WlAt(s) - 1.4), hi = Track.WrAt(s) - 1.4;
        if (lo > hi) { double m = (lo + hi) / 2; lo = hi = m; }
        return (lo, hi);
    }

    private static double Smooth(double x) => x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x);

    public double Target(double s)
    {
        double d = Base(s);
        foreach (var b in _bumps)
        {
            double w;
            if (s < b.S0 - 22) w = 0;
            else if (s < b.S0) w = Smooth((s - (b.S0 - 22)) / 22);
            else if (s <= b.S1) w = 1;
            else if (s < b.S1 + 18) w = 1 - Smooth((s - b.S1) / 18);
            else w = 0;
            if (w > 0) d = d + (b.Dt - d) * w;
        }
        var (lo, hi) = Bounds(s);
        return Math.Min(hi, Math.Max(lo, d));
    }

    private (bool Has, double D) CoinNear(double s0, double s1)
    {
        foreach (var c in Track.Coins)
            if (c.S >= s0 && c.S <= s1) return (true, c.D);
        return (false, 0);
    }

    private double MaxKapAhead(double s, double len)
    {
        double m = 0;
        for (double u = s; u <= s + len; u += 3) m = Math.Max(m, Math.Abs(Track.KapAt(u)));
        return m;
    }

    public Output Frame(Input inp)
    {
        var car = inp.Car;
        double v = Math.Max(5, car.Vt);
        _bumps.Clear();
        foreach (var r in inp.Rivals)
        {
            double ds = r.S - car.S;
            if (ds < -4 || ds > 70) continue;
            double vrel = v - r.V;
            double tc = ds <= 0 ? 0 : (vrel > 0.5 ? ds / vrel : 99);
            if (tc > 3.0) continue;
            double sm = car.S + v * tc;
            double line = Base(sm);
            if (Math.Abs(line - r.D) >= 2.9) continue;
            var (lo, hi) = Bounds(sm);
            double left = r.D - 3.1, right = r.D + 3.1;
            bool okL = left >= lo, okR = right <= hi;
            var coin = CoinNear(sm - 25, sm + 12);
            double pick;
            if (coin.Has)
            {
                double dl = Math.Abs(left - coin.D), dr = Math.Abs(right - coin.D);
                if (Math.Min(dl, dr) > 1.6) continue;
                pick = dl <= dr ? left : right;
            }
            else if (okL && okR) pick = Math.Abs(left - line) <= Math.Abs(right - line) ? left : right;
            else if (okL) pick = left;
            else if (okR) pick = right;
            else continue;
            _bumps.Add((sm - 6, sm + 6, pick));
            Avoids++;
        }
        int h;
        if (UseHeading)
        {
            double sp = car.S + v * Preview;
            double dStar = Target(sp);
            double slope = (Target(sp + 3) - Target(sp - 3)) / 6.0;
            h = Steer.Heading(car, Track.KapAt(car.S), dStar, slope, inp.FrameDt, inp.Carry, Omega, PsiMax, FfMode == 1 ? KapAvg(car.S, v * FfPreview) : Track.KapAt(car.S + v * FfPreview));
        }
        else h = Steer.Choose(car, Track.KapAt, Target, Bounds, inp.Carry, inp.FrameDt);
        bool shift = false;
        string why = _bumps.Count > 0 ? "omija" : "linia";
        if (inp.NitroReady && MaxKapAhead(car.S, v * 1.5) <= NitroMaxKap)
        {
            shift = true;
            Nitros++;
            why += "+nitro";
        }
        LastWhy = why;
        return new Output { Horizontal = h, Shift = shift, Why = why };
    }
}
#endif
