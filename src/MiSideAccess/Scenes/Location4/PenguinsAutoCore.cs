#if FULL
namespace MiSideAccess.Scenes.Location4;

internal readonly struct V2
{
    public readonly float X, Z;
    public V2(float x, float z) { X = x; Z = z; }
    public static V2 operator +(V2 a, V2 b) => new(a.X + b.X, a.Z + b.Z);
    public static V2 operator -(V2 a, V2 b) => new(a.X - b.X, a.Z - b.Z);
    public static V2 operator *(V2 a, float k) => new(a.X * k, a.Z * k);
    public float Len => MathF.Sqrt(X * X + Z * Z);
    public float Dot(V2 b) => X * b.X + Z * b.Z;
    public V2 Unit { get { float l = Len; return l > 1e-6f ? new V2(X / l, Z / l) : new V2(0f, 0f); } }
    public override string ToString() => FormattableString.Invariant($"({X:F2}; {Z:F2})");
}

internal interface IPenguinPaths
{
    bool ToBall(V2 from, int ball, out float length, out V2 first);
    float BallToBall(int a, int b);
}

internal sealed class PenguinsAutoCore
{
    public float PlayerAcc = 9.6f, PlayerVmax = 11.5f, MitaAcc = 8f, MitaVmax = 7.8f;
    public float PerpK = 0.6f, Margin = 0.25f, Soft = 0.25f, Gamma = 0.8f, TimeCost = 0.05f, Switch = 0.15f;
    public float SteerTau = 0.22f, TurnK = 3.0f, TurnMin = 3.0f, BrakeAcc = 5.0f, AimOffset = 0.25f;
    public int Candidates = 7, Depth = 3, MitaChain = 10, ReplanSteps = 5;

    public struct Ball { public int Id; public V2 P; }

    public sealed class State
    {
        public V2 P, PV, M, MV;
        public readonly List<Ball> Balls = new();
        public int MitaTarget = -1;
    }

    private int _target = -1, _next = -1, _steps, _ballsWas = -1;
    private float _planScore;
    private readonly Dictionary<long, float> _bb = new();

    public float Dt = 1f / 60f, StuckTime = 1.2f, StuckGain = 0.3f, BlockTime = 2.0f;
    private float _clock, _bestDist = float.MaxValue, _bestAt, _lastLen = -1f;
    private readonly Dictionary<int, float> _blocked = new();
    public int Stucks { get; private set; }
    public V2 LastAim { get; private set; }
    public bool LastDirect { get; private set; }

    public int Target => _target;
    public int NextTarget => _next;
    public float PlanScore => _planScore;
    public int Plans { get; private set; }

    public void Reset() { _target = _next = -1; _steps = 0; _ballsWas = -1; _bb.Clear(); Plans = 0; _clock = 0f; _bestDist = float.MaxValue; _bestAt = 0f; _blocked.Clear(); Stucks = 0; }

    private bool Blocked(int id) => _blocked.TryGetValue(id, out float until) && _clock < until;

    private float BB(IPenguinPaths w, int a, int b)
    {
        if (a == b) return 0f;
        long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        if (_bb.TryGetValue(k, out float v)) return v;
        v = w.BallToBall(a, b);
        _bb[k] = v;
        return v;
    }

    internal float Eta(V2 v, V2 dir, float d, float acc, float vmax, out float vOut)
    {
        float vpar = v.Dot(dir);
        float vperp = (v - dir * vpar).Len;
        float t = 0f;
        if (vpar < 0f) { t += -vpar / acc; d += vpar * vpar / (2f * acc); vpar = 0f; }
        if (vpar > vmax) vpar = vmax;
        float d1 = (vmax * vmax - vpar * vpar) / (2f * acc);
        if (d1 >= d) { float vf = MathF.Sqrt(vpar * vpar + 2f * acc * d); t += (vf - vpar) / acc; vOut = vf; }
        else { t += (vmax - vpar) / acc + (d - d1) / vmax; vOut = vmax; }
        return t + PerpK * vperp / acc;
    }

    private readonly Dictionary<int, float> _tm = new();

    private void PredictMita(State s, IPenguinPaths w)
    {
        _tm.Clear();
        var left = new List<Ball>(s.Balls);
        if (left.Count == 0) return;
        int cur = s.MitaTarget;
        if (cur < 0 || !left.Any(b => b.Id == cur))
        {
            float best = float.MaxValue;
            foreach (var b in left) { float d = (b.P - s.M).Len; if (d < best) { best = d; cur = b.Id; } }
        }
        V2 pos = s.M, vel = s.MV;
        float t = 0f;
        for (int k = 0; k < MitaChain && left.Count > 0; k++)
        {
            var bc = left.First(b => b.Id == cur);
            float len; V2 first;
            if (k == 0) { if (!w.ToBall(pos, cur, out len, out first)) { len = (bc.P - pos).Len; first = bc.P; } }
            else { len = BB(w, Prev, cur); first = bc.P; }
            V2 dir = (first - pos).Unit;
            t += Eta(vel, dir, len, MitaAcc, MitaVmax, out float vo);
            _tm[cur] = t;
            vel = (bc.P - pos).Unit * vo;
            pos = bc.P;
            Prev = cur;
            left.RemoveAll(b => b.Id == cur);
            if (left.Count == 0) break;
            float bd = float.MaxValue;
            foreach (var b in left) { float d = (b.P - pos).Len; if (d < bd) { bd = d; cur = b.Id; } }
        }
        foreach (var b in left) if (!_tm.ContainsKey(b.Id)) _tm[b.Id] = t + 3f;
    }

    private int Prev;

    private float Tm(int id) => _tm.TryGetValue(id, out float v) ? v : 99f;

    private float Win(float tp, float tm) { float x = (tm - tp - Margin) / Soft; return 1f / (1f + MathF.Exp(-x)); }

    private void Plan(State s, IPenguinPaths w)
    {
        Plans++;
        PredictMita(s, w);
        var cand = new List<(Ball B, float Len, V2 First)>();
        bool anyFree = s.Balls.Any(b => !Blocked(b.Id));
        foreach (var b in s.Balls.Where(b => !anyFree || !Blocked(b.Id)).OrderBy(b => (b.P - s.P).Len).Take(Candidates * 2))
        {
            if (!w.ToBall(s.P, b.Id, out float len, out V2 first)) { len = (b.P - s.P).Len; first = b.P; }
            cand.Add((b, len, first));
        }
        cand.Sort((a, b) => a.Len.CompareTo(b.Len));
        if (cand.Count > Candidates) cand.RemoveRange(Candidates, cand.Count - Candidates);
        float bestScore = float.MinValue; int bestFirst = -1, bestSecond = -1;
        float curScore = float.MinValue; int curSecond = -1;
        var used = new List<int>(Depth);
        foreach (var c in cand)
        {
            V2 dir = (c.First - s.P).Unit;
            float t1 = Eta(s.PV, dir, c.Len, PlayerAcc, PlayerVmax, out float vo);
            V2 v1 = (c.B.P - s.P).Unit * vo;
            float g1 = Win(t1, Tm(c.B.Id));
            used.Clear(); used.Add(c.B.Id);
            float sub = Extend(s, w, c.B, v1, t1, 1, used, out int second);
            float score = g1 + Gamma * sub - TimeCost * t1;
            if (score > bestScore) { bestScore = score; bestFirst = c.B.Id; bestSecond = second; }
            if (c.B.Id == _target) { curScore = score; curSecond = second; }
        }
        if (_target >= 0 && curScore > float.MinValue && curScore >= bestScore - Switch) { _next = curSecond; _planScore = curScore; return; }
        if (bestFirst != _target) { _bestDist = float.MaxValue; _bestAt = _clock; }
        _target = bestFirst;
        _next = bestSecond;
        _planScore = bestScore;
    }

    private float Extend(State s, IPenguinPaths w, Ball from, V2 v, float t, int depth, List<int> used, out int firstId)
    {
        firstId = -1;
        if (depth >= Depth) return 0f;
        float best = 0f;
        var near = s.Balls.Where(b => !used.Contains(b.Id)).OrderBy(b => (b.P - from.P).Len).Take(Candidates - 2).ToList();
        foreach (var b in near)
        {
            float len = BB(w, from.Id, b.Id);
            V2 dir = (b.P - from.P).Unit;
            float t2 = t + Eta(v, dir, len, PlayerAcc, PlayerVmax, out float vo);
            float g = Win(t2, Tm(b.Id));
            used.Add(b.Id);
            float sub = Extend(s, w, b, dir * vo, t2, depth + 1, used, out _);
            used.RemoveAt(used.Count - 1);
            float score = g + Gamma * sub - TimeCost * (t2 - t);
            if (score > best || firstId < 0) { if (score > best) best = score; firstId = b.Id; }
        }
        return best;
    }

    public (int X, int Z) Step(State s, IPenguinPaths w)
    {
        if (s.Balls.Count == 0) return (0, 0);
        _clock += Dt;
        bool gone = _target >= 0 && !s.Balls.Any(b => b.Id == _target);
        if (_target >= 0 && !gone && _lastLen >= 0f)
        {
            if (_lastLen < _bestDist - StuckGain) { _bestDist = _lastLen; _bestAt = _clock; }
            else if (_clock - _bestAt > StuckTime) { _blocked[_target] = _clock + BlockTime; Stucks++; _target = -1; _bestDist = float.MaxValue; _bestAt = _clock; }
        }
        _lastLen = -1f;
        if (gone || _target < 0 || s.Balls.Count != _ballsWas || ++_steps >= ReplanSteps)
        {
            _steps = 0;
            _ballsWas = s.Balls.Count;
            if (gone) _target = -1;
            Plan(s, w);
        }
        if (_target < 0) return (0, 0);
        var tb = s.Balls.First(b => b.Id == _target);
        if (!w.ToBall(s.P, _target, out float len, out V2 first)) { len = (tb.P - s.P).Len; first = tb.P; }
        _lastLen = len;
        bool direct = (first - tb.P).Len < 0.2f;
        V2 aim = first, after;
        int nx = _next;
        if (direct)
        {
            if (nx >= 0 && s.Balls.Any(b => b.Id == nx))
            {
                var nb = s.Balls.First(b => b.Id == nx);
                after = nb.P;
                aim = tb.P + (nb.P - tb.P).Unit * AimOffset;
            }
            else after = tb.P + (tb.P - s.P).Unit;
        }
        else after = tb.P;
        LastAim = aim;
        LastDirect = direct;
        V2 to = aim - s.P;
        float d = to.Len;
        V2 u = to.Unit;
        V2 un = (after - aim).Unit;
        float cos = Math.Clamp(u.Dot(un), -1f, 1f);
        float ang = MathF.Acos(cos);
        float vexit = ang < 0.35f ? PlayerVmax : Math.Clamp(TurnK / ang, TurnMin, PlayerVmax);
        float vd = MathF.Min(PlayerVmax, MathF.Sqrt(vexit * vexit + 2f * BrakeAcc * MathF.Max(0f, d - 0.2f)));
        V2 e = u * vd - s.PV;
        V2 ad = e * (1f / SteerTau);
        int bx = 0, bz = 0; float bestErr = float.MaxValue;
        for (int ix = -1; ix <= 1; ix++)
            for (int iz = -1; iz <= 1; iz++)
            {
                float ex = ix * 8f - ad.X, ez = iz * 8f - ad.Z;
                float err = ex * ex + ez * ez;
                if (err < bestErr) { bestErr = err; bx = ix; bz = iz; }
            }
        return (bx, bz);
    }
}
#endif
