#if FULL
namespace MiSideAccess.Scenes.Location7;

internal sealed class RaceBossCore
{
    public readonly RaceSteer Steer = new();
    public RaceCarModel Model { get => Steer.Model; set => Steer.Model = value; }

    public const double RoadHalf = 8.6;
    public const double CrystalR = 2.5, CarR = 0.5, RocketKill = 3.0;
    public double Omega = 5.0, PsiMax = 0.6;
    public double PsiUrgent = 1.0;
    public bool UseMpc = false;
    public double OmegaPerFrame = 0.4;
    public double LowFpsMargin = 1.0;
    public double CrystalMargin = 0.7;
    public double HoldMargin = 0.5;
    public double CapBonus = 3.0;
    public double DelayFrames = 1.5;
    public double DroneSpeed = 32.0;
    private double _dt = 1 / 30.0;

    public struct Rocket { public double X, Dz; }
    public struct Crystal { public double X, Dz; }

    public sealed class Input
    {
        public RaceCarState Car;
        public int Attack;
        public bool AttackOn;
        public readonly List<Rocket> Rockets = new();
        public int LaserShots;
        public int LaserLane;
        public double LaserTime;
        public readonly List<Crystal> Crystals = new();
        public bool Drone;
        public double DroneX, DroneDz, DroneTargetX, DroneMove;
        public bool NitroReady;
        public int Carry;
        public double FrameDt = 1 / 30.0;
    }

    public struct Output { public int Horizontal; public bool Shift; public double WantX; public string Why; }

    public int Nitros { get; private set; }
    public string LastWhy { get; private set; } = "-";
    private double _want;
    private int _side;
    private double _droneDzPrev = double.NaN, _droneVrel = double.NaN;

    public void Reset() { Nitros = 0; LastWhy = "-"; _want = 0; _side = 0; _droneDzPrev = double.NaN; _droneVrel = double.NaN; }

    public static int LaneOf(double x) => x < -3 ? 0 : (x >= 3 ? 2 : 1);
    private static readonly double[] LaneX = { -6.2, 0, 6.2 };

    private static double Clamp(double x) => Math.Max(-RoadHalf, Math.Min(RoadHalf, x));

    public Output Frame(Input inp)
    {
        var car = inp.Car;
        _dt = inp.FrameDt;
        double x = car.D;
        string why;
        double want;
        double psiLim = PsiMax;
        bool rocketsNear = false;
        foreach (var r in inp.Rockets) if (r.Dz > -1 && r.Dz < 80) { rocketsNear = true; break; }
        bool rocketStance = !inp.AttackOn || inp.Attack == 0;
        if (!(rocketStance && !inp.Drone)) _side = 0;
        else if (_side == 0) _side = x >= 0 ? 1 : -1;
        double side = _side != 0 ? _side : (x >= 0 ? 1 : -1);
        if (!inp.Drone) { _droneDzPrev = double.NaN; _droneVrel = double.NaN; }
        if (rocketStance && !inp.Drone && SideFree(inp.Rockets, side * SideX))
        {
            want = side * SideX;
            why = rocketsNear ? "rakiety" : "czeka z boku";
        }
        else if (rocketStance && !inp.Drone && SideFree(inp.Rockets, -side * SideX))
        {
            want = -side * SideX;
            why = rocketsNear ? "rakiety" : "czeka z boku";
        }
        else if (rocketsNear)
        {
            double best = double.MinValue; want = x;
            for (double c = -RoadHalf; c <= RoadHalf + 1e-9; c += 0.25)
            {
                double score = 0;
                foreach (var r in inp.Rockets)
                {
                    if (r.Dz <= -1 || r.Dz > 80) continue;
                    double m = Math.Abs(c - r.X) - (RocketKill + CarR);
                    double w = r.Dz < 30 ? 3.0 : 1.0;
                    score += m < 0 ? -100 * w + 10 * m : Math.Min(m, 2.5) * w;
                }
                score -= 0.08 * Math.Abs(c - x);
                if (score > best) { best = score; want = c; }
            }
            why = "rakiety";
        }
        else if (inp.Attack == 1 && inp.AttackOn && inp.LaserShots > 0)
        {
            int cur = LaneOf(x);
            int aimed = inp.LaserLane;
            if (cur != aimed && Math.Abs(x - LaneX[cur]) < 2.2) { want = LaneX[cur]; }
            else
            {
                int pick = -1; double bd = double.MaxValue;
                for (int l = 0; l < 3; l++)
                {
                    if (l == aimed) continue;
                    double dd = Math.Abs(LaneX[l] - x);
                    if (dd < bd) { bd = dd; pick = l; }
                }
                want = LaneX[pick];
            }
            why = "laser";
        }
        else if (AnyRow(inp.Crystals))
        {
            want = CrystalTarget(inp.Crystals, x, car.Vt, out bool urgent);
            if (urgent) psiLim = Math.Max(PsiMax, PsiUrgent);
            why = urgent ? "kryształy, ostro" : "kryształy";
        }
        else if (inp.Drone)
        {
            if (!double.IsNaN(_droneDzPrev) && inp.FrameDt > 1e-4)
            {
                double meas = (_droneDzPrev - inp.DroneDz) / inp.FrameDt;
                double a = Math.Min(1.0, inp.FrameDt / 0.3);
                _droneVrel = double.IsNaN(_droneVrel) ? meas : _droneVrel + (meas - _droneVrel) * a;
            }
            _droneDzPrev = inp.DroneDz;
            double vrel = Math.Max(2.0, double.IsNaN(_droneVrel) ? car.Vt - DroneSpeed : _droneVrel);
            double tc = Math.Max(0, inp.DroneDz) / vrel;
            double remain = Math.Max(0, 1 - inp.DroneMove);
            double frac = remain <= 1e-6 ? 1 : Math.Min(1, tc / Math.Max(0.05, remain));
            want = inp.DroneX + (inp.DroneTargetX - inp.DroneX) * frac;
            why = "robot";
        }
        else { want = 0; why = "czeka"; }
        want = Clamp(want);
        _want = want;
        double w0 = want;
        int h = UseMpc
            ? Steer.Choose(car, _ => 0.0, _ => w0, _ => (-RoadHalf - 0.3, RoadHalf + 0.3), inp.Carry, inp.FrameDt, psiLim)
            : Steer.Heading(car, 0.0, w0, 0.0, inp.FrameDt, inp.Carry, Math.Min(Omega, OmegaPerFrame / Math.Max(0.008, inp.FrameDt)), psiLim);
        bool shift = inp.Drone && inp.NitroReady;
        if (shift) { Nitros++; why += "+nitro"; }
        LastWhy = why;
        return new Output { Horizontal = h, Shift = shift, WantX = want, Why = why };
    }

    public double SideX = RoadHalf;

    private static bool SideFree(List<Rocket> rs, double x)
    {
        foreach (var r in rs) if (r.Dz > -1 && Math.Abs(x - r.X) < RocketKill + 0.4) return false;
        return true;
    }

    private const double Body0 = 3.0, Body1 = 7.0, CarHalfLen = 0.5;
    private const double Grid = 0.25;
    private static readonly int GridN = (int)Math.Round(2 * RoadHalf / Grid) + 1;
    private const int MaxRows = 4;
    private static double Rad => CrystalR + CarR;

    private double MarginNow => CrystalMargin + LowFpsMargin * Math.Max(0, _dt - 1 / 30.0) / 0.05;

    private static bool AnyRow(List<Crystal> cs)
    {
        foreach (var c in cs) if (c.Dz + Body1 + CarHalfLen + Rad > 0 && c.Dz < 120) return true;
        return false;
    }

    private readonly List<Crystal> _cs = new();
    private readonly List<(double Dz, int From, int To)> _rows = new();
    private readonly double[][] _cost = { new double[GridN], new double[GridN], new double[GridN], new double[GridN] };
    private readonly int[][] _back = { new int[GridN], new int[GridN], new int[GridN], new int[GridN] };
    private readonly double[] _step = new double[GridN];
    private double _runLo, _runHi;
    public bool CrossModel = true;
    public double AimDeeper = 2.5;

    private double CrystalTarget(List<Crystal> crystals, double x, double v, out bool urgent)
    {
        urgent = false;
        v = Math.Max(20, v);
        _cs.Clear();
        foreach (var c in crystals) if (c.Dz < 120) _cs.Add(c);
        _cs.Sort((a, b) => a.Dz.CompareTo(b.Dz));
        _rows.Clear();
        for (int i = 0; i < _cs.Count;)
        {
            int j = i;
            while (j + 1 < _cs.Count && _cs[j + 1].Dz - _cs[i].Dz < 1.0) j++;
            if (_cs[j].Dz + Body1 + CarHalfLen + Rad > 0) _rows.Add((_cs[i].Dz, i, j));
            i = j + 1;
        }
        if (_rows.Count == 0) return x;
        bool inZone = _rows[0].Dz - Body0 - CarHalfLen - Rad < 0;
        int first = inZone ? 1 : 0;
        double target = x;
        _runLo = _runHi = target;
        if (first < _rows.Count) target = PlanRows(first, x, v, inZone);
        else target = 0.0;
        double aim = target;
        if (first < _rows.Count)
        {
            double room = _rows[first].Dz - Body0 - CarHalfLen - 1.0;
            urgent = SNeed(Math.Abs(target - x), false, v) + v * DelayFrames * _dt > room;
            if (urgent && AimDeeper > 0) aim = target > x ? Math.Min(_runHi, target + AimDeeper) : Math.Max(_runLo, target - AimDeeper);
        }
        return inZone ? ClampAtRow(_rows[0], x, aim) : aim;
    }

    private bool Free(int row, double c, double need)
    {
        var (_, from, to) = _rows[row];
        for (int k = from; k <= to; k++) if (Math.Abs(c - _cs[k].X) < need) return false;
        return true;
    }

    private static double Pen(double needS, double avail)
    {
        double shortM = needS - avail;
        return shortM <= 0 ? 0 : 10 + 3 * shortM;
    }

    private bool Crosses(int row, double a, double b)
    {
        if (row < 0 || !CrossModel) return false;
        double lo = Math.Min(a, b), hi = Math.Max(a, b);
        var (_, from, to) = _rows[row];
        for (int k = from; k <= to; k++) if (_cs[k].X > lo && _cs[k].X < hi) return true;
        return false;
    }

    private double PlanRows(int first, double x, double v, bool inZone)
    {
        int nr = Math.Min(_rows.Count - first, MaxRows);
        double need = Rad + MarginNow;
        double rr = Rad + HoldMargin;
        double half = 0.5 * CapBonus;
        double delay = v * DelayFrames * _dt;
        for (int k = 0; k < GridN; k++) _step[k] = SNeed(k * Grid, true, v) + delay;
        for (int r = 0; r < nr; r++)
        {
            var cost = _cost[r]; var back = _back[r];
            int row = first + r;
            int prev = r > 0 ? row - 1 : (inZone ? 0 : -1);
            double baseAvail = r > 0
                ? (_rows[row].Dz - _rows[row - 1].Dz) - (Body1 + Body0 + 2 * CarHalfLen)
                : inZone ? (_rows[row].Dz - Body0 - CarHalfLen) - Math.Max(0, _rows[0].Dz + Body1 + CarHalfLen)
                         : _rows[row].Dz - Body0 - CarHalfLen;
            bool last = r == nr - 1;
            for (int g = 0; g < GridN; g++)
            {
                double c = -RoadHalf + g * Grid;
                cost[g] = double.MaxValue; back[g] = -1;
                if (!Free(row, c, need)) continue;
                double extra = last ? 0.35 * Math.Abs(c) : 0;
                if (r == 0)
                {
                    double d = Math.Abs(c - x);
                    double av = baseAvail + (Crosses(row, x, c) ? -rr : half) + (prev < 0 ? 0 : Crosses(prev, x, c) ? -rr : half);
                    cost[g] = d + Pen(SNeed(d, true, v) + delay, av) + extra;
                    continue;
                }
                var pc = _cost[r - 1];
                double best = double.MaxValue; int bi = -1;
                for (int p = 0; p < GridN; p++)
                {
                    if (pc[p] == double.MaxValue) continue;
                    double px = -RoadHalf + p * Grid;
                    int dk = Math.Abs(g - p);
                    double av = baseAvail + (Crosses(row, px, c) ? -rr : half) + (Crosses(prev, px, c) ? -rr : half);
                    double tot = pc[p] + 1.5 * dk * Grid + Pen(_step[dk], av);
                    if (tot < best) { best = tot; bi = p; }
                }
                if (bi >= 0) { cost[g] = best + extra; back[g] = bi; }
            }
        }
        int gi = -1; double bc = double.MaxValue;
        var lc = _cost[nr - 1];
        for (int g = 0; g < GridN; g++) if (lc[g] < bc) { bc = lc[g]; gi = g; }
        if (gi < 0) return x;
        for (int r = nr - 1; r > 0; r--) { gi = _back[r][gi]; if (gi < 0) return x; }
        int lo = gi, hi = gi;
        while (lo > 0 && _cost[0][lo - 1] != double.MaxValue) lo--;
        while (hi < GridN - 1 && _cost[0][hi + 1] != double.MaxValue) hi++;
        _runLo = -RoadHalf + lo * Grid; _runHi = -RoadHalf + hi * Grid;
        return -RoadHalf + gi * Grid;
    }

    private double ClampAtRow((double Dz, int From, int To) row, double x, double want)
    {
        double rr = Rad + HoldMargin;
        double lo = -RoadHalf, hi = RoadHalf;
        for (int k = row.From; k <= row.To; k++)
        {
            var cr = _cs[k];
            double gapBack = -CarHalfLen - (cr.Dz + Body1);
            double half;
            if (gapBack <= 0) half = rr;
            else if (gapBack >= rr) continue;
            else half = Math.Sqrt(rr * rr - gapBack * gapBack);
            if (cr.X <= x) lo = Math.Max(lo, cr.X + half); else hi = Math.Min(hi, cr.X - half);
        }
        if (lo > hi) return x;
        return Math.Max(lo, Math.Min(hi, want));
    }

    private const double SNeedStep = 0.25;
    private const int SNeedN = 81;
    private readonly double[,] _sneed = new double[2, SNeedN];
    private (double, double, double, double, double, double) _sneedKey = (double.NaN, 0, 0, 0, 0, 0);
    private double _sneedV0 = 36;

    private double SNeed(double d, bool urgentPsi, double v)
    {
        var key = (Model.Accel, Model.Drag, Model.SpeedMax, Model.SpeedRotate, PsiMax, PsiUrgent);
        if (!key.Equals(_sneedKey)) { BuildSNeed(); _sneedKey = key; }
        int p = urgentPsi ? 1 : 0;
        double f = d / SNeedStep;
        int i = (int)f;
        double val = i >= SNeedN - 1 ? _sneed[p, SNeedN - 1] + (d - (SNeedN - 1) * SNeedStep) * 3 : _sneed[p, i] + (_sneed[p, i + 1] - _sneed[p, i]) * (f - i);
        return val * v / _sneedV0;
    }

    private void BuildSNeed()
    {
        _sneedV0 = Math.Max(20, Model.SpeedMax * Model.Accel / Math.Max(0.5, Model.Drag));
        for (int p = 0; p < 2; p++)
        {
            double lim = p == 0 ? PsiMax : Math.Max(PsiMax, PsiUrgent);
            var c = new RaceCarState { S = 0, D = 0, Psi = 0, Vt = _sneedV0, Vr = 0, Sf = Model.SpeedMax, Fn = 1 };
            _sneed[p, 0] = 0;
            int i = 1;
            for (int step = 0; step < 600 && i < SNeedN; step++)
            {
                RaceSteer.Step(ref c, Model, 0, c.Psi < lim - 1e-9 ? 1 : 0, RaceCarModel.Fixed);
                if (c.Psi > lim) c.Psi = lim;
                while (i < SNeedN && c.D >= i * SNeedStep) { _sneed[p, i] = c.S; i++; }
            }
            for (; i < SNeedN; i++) _sneed[p, i] = c.S + (i * SNeedStep - c.D) * 3;
        }
    }
}
#endif
