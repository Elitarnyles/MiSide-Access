#if FULL
namespace MiSideAccess.A11y.RealTime;

public sealed class GazeRoute
{
    public readonly GazeGrid Figs, Player;
    public float TurnRate = 720f;
    public float Clearance = 1.5f;
    public float Near = 1.3f;
    public readonly List<(float X, float Z, float R)> Points = new();
    private readonly List<float[]> _fields = new();
    public float SafeX, SafeZ, SafeR;
    public Func<int, int, bool> Forbid;

    public int Leg { get; private set; }
    public string Note { get; private set; } = "-";
    public int Holds { get; private set; }
    public float MaxArc { get; private set; }

    private int _hold = -1;
    private float _holdSince;
    private int _sweepDir = 1;

    public GazeRoute(GazeGrid figs, GazeGrid player) { Figs = figs; Player = player; }

    public void Prepare()
    {
        _fields.Clear();
        foreach (var p in Points) _fields.Add(Player.Distances(p.X, p.Z, Forbid));
    }

    public void Reset() => ResetTo(0);

    public void ResetTo(int leg) { Leg = Math.Clamp(leg, 0, Points.Count); _hold = -1; Holds = 0; MaxArc = 0f; }

    public bool Done => Leg >= Points.Count;

    private static float Dist(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    public GazeCmd Decide(GazeObs o, bool walk = true)
    {
        var cmd = new GazeCmd { TargetYaw = o.Yaw };
        while (Leg < Points.Count && Dist(o.PX, o.PZ, Points[Leg].X, Points[Leg].Z) <= Points[Leg].R) Leg++;
        if (walk && Leg < Points.Count)
        {
            var p = Points[Leg];
            var (nx, nz) = Player.StepToward(_fields[Leg], o.PX, o.PZ, p.X, p.Z, 0.6f);
            float mx = nx - o.PX, mz = nz - o.PZ;
            if (mx * mx + mz * mz > 1e-6f) { cmd.Move = true; cmd.MoveBearing = GazeMath.Bearing(mx, mz); }
        }
        bool safe = SafeR > 0f && Dist(o.PX, o.PZ, SafeX, SafeZ) < SafeR - SafeInset;
        Camera(o, ref cmd, safe);
        if (!safe) KeepNear(o, ref cmd);
        if (cmd.Move) Steer(o, ref cmd, GazeMath.TurnToward(o.Yaw, cmd.TargetYaw, TurnRate * Math.Max(o.Dt, 0.001f)));
        return cmd;
    }

    public float SafeInset = 1.1f;

    private readonly List<float> _bear = new();

    private void KeepNear(GazeObs o, ref GazeCmd cmd)
    {
        float half = o.HalfH - 7f;
        if (half <= 1f) return;
        float lo = float.NegativeInfinity, hi = float.PositiveInfinity, refB = 0f;
        int count = 0, closest = -1;
        float closestD = float.MaxValue;
        for (int i = 0; i < o.Figs.Length; i++)
        {
            var f = o.Figs[i];
            if (!f.Active || f.Gone) continue;
            float d = Dist(o.PX, o.PZ, f.X, f.Z);
            if (d >= KeepNearRange) continue;
            float b = GazeMath.Norm(GazeMath.Bearing(f.X - o.PX, f.Z - o.PZ));
            if (count == 0) refB = b;
            float rel = GazeMath.Delta(refB, b);
            lo = Math.Max(lo, rel - half);
            hi = Math.Min(hi, rel + half);
            count++;
            if (d < closestD) { closestD = d; closest = i; }
        }
        if (count == 0) return;
        if (lo > hi)
        {
            var f = o.Figs[closest];
            cmd.TargetYaw = GazeMath.Norm(GazeMath.Bearing(f.X - o.PX, f.Z - o.PZ));
            Note = $"bliskie: na najbliższą {closest}";
            return;
        }
        float t = GazeMath.Delta(refB, cmd.TargetYaw);
        float c = Math.Clamp(t, lo, hi);
        if (MathF.Abs(c - t) > 0.01f)
        {
            cmd.TargetYaw = GazeMath.Norm(refB + c);
            Note += " (bliskie w kadrze)";
        }
    }

    public float KeepNearRange = 1.6f;

    private void Camera(GazeObs o, ref GazeCmd cmd, bool safe)
    {
        var cam = new GazeCam { X = o.PX, Z = o.PZ, Yaw = o.Yaw, HalfH = o.HalfH };
        float reach = o.HalfH - 6f;
        if (_hold >= 0)
        {
            var h = o.Figs[_hold];
            if (!h.Active || h.Gone || (!h.Nma && o.Time - _holdSince > 0.08f) || o.Time - _holdSince > 1.5f) _hold = -1;
        }
        if (_hold < 0)
        {
            float best = float.MaxValue;
            for (int i = 0; i < o.Figs.Length; i++)
            {
                var f = o.Figs[i];
                if (!f.Active || f.Gone || !f.Nma) continue;
                float d = Dist(o.PX, o.PZ, f.X, f.Z);
                if (d > 12f) continue;
                bool los = o.Cast != null ? o.Cast[i] : GazeRules.Cast(Figs, o.PX, o.PZ, f);
                if (!los && cam.InView(f.X, f.Z, 4f)) continue;
                if (d < best) { best = d; _hold = i; }
            }
            if (_hold >= 0) { _holdSince = o.Time; Holds++; }
        }
        int near = -1;
        float nearD = Near;
        for (int i = 0; i < o.Figs.Length; i++)
        {
            var f = o.Figs[i];
            if (!f.Active || f.Gone) continue;
            float d = Dist(o.PX, o.PZ, f.X, f.Z);
            if (d < nearD && !cam.InView(f.X, f.Z, 8f)) { nearD = d; near = i; }
        }
        if (_hold >= 0 && near >= 0 && near != _hold)
        {
            var h = o.Figs[_hold];
            var f = o.Figs[near];
            float bh = GazeMath.Norm(GazeMath.Bearing(h.X - o.PX, h.Z - o.PZ));
            float bn = GazeMath.Norm(GazeMath.Bearing(f.X - o.PX, f.Z - o.PZ));
            float sep = GazeMath.Delta(bh, bn);
            if (MathF.Abs(sep) <= 2f * reach - 4f)
            {
                cmd.TargetYaw = GazeMath.Norm(bh + sep * 0.5f);
                Note = $"trzymam {_hold} i bliska {near}";
                return;
            }
            if (nearD < Dist(o.PX, o.PZ, h.X, h.Z)) _hold = -1;
        }
        if (_hold >= 0)
        {
            var h = o.Figs[_hold];
            cmd.TargetYaw = GazeMath.Norm(GazeMath.Bearing(h.X - o.PX, h.Z - o.PZ));
            Note = $"trzymam w kadrze {_hold}";
            return;
        }
        if (near >= 0)
        {
            var f = o.Figs[near];
            float b = GazeMath.Norm(GazeMath.Bearing(f.X - o.PX, f.Z - o.PZ));
            float dd = GazeMath.Delta(o.Yaw, b);
            cmd.TargetYaw = GazeMath.Norm(b - MathF.Sign(dd) * (reach - 6f));
            Note = $"bliska w kadr {near}";
            return;
        }
        _bear.Clear();
        foreach (var f in o.Figs) if (f.Active && !f.Gone) _bear.Add(GazeMath.Norm(GazeMath.Bearing(f.X - o.PX, f.Z - o.PZ)));
        if (_bear.Count == 0 || safe)
        {
            cmd.TargetYaw = cmd.Move ? cmd.MoveBearing : o.Yaw;
            Note = safe ? "w strefie bezpiecznej" : "droga wolna";
            return;
        }
        _bear.Sort();
        float gap = -1f, start = 0f;
        for (int i = 0; i < _bear.Count; i++)
        {
            float a = _bear[i], c = i + 1 < _bear.Count ? _bear[i + 1] : _bear[0] + 360f;
            if (c - a > gap) { gap = c - a; start = c; }
        }
        start = GazeMath.Norm(start);
        float width = _bear.Count == 1 ? 0f : 360f - gap;
        if (width > MaxArc) MaxArc = width;
        if (width <= 2f * reach)
        {
            cmd.TargetYaw = GazeMath.Norm(start + width * 0.5f);
            Note = "grupa w kadrze";
            return;
        }
        float u = GazeMath.Norm(o.Yaw - start);
        if (u > width + (360f - width) * 0.5f) u -= 360f;
        float lo = reach, hi = width - reach;
        if (_sweepDir > 0 && u >= hi - 1f) _sweepDir = -1;
        else if (_sweepDir < 0 && u <= lo + 1f) _sweepDir = 1;
        float tu = _sweepDir > 0 ? hi : lo;
        float step = Math.Clamp(tu - u, -TurnRate * Math.Max(o.Dt, 0.001f), TurnRate * Math.Max(o.Dt, 0.001f));
        cmd.TargetYaw = GazeMath.Norm(start + u + step);
        Note = $"przesuwam kadr po łuku {width:F0}°";
    }

    private void Steer(GazeObs o, ref GazeCmd cmd, float yaw)
    {
        float want = cmd.MoveBearing;
        float nowC = float.MaxValue;
        foreach (var f in o.Figs) if (f.Active && !f.Gone) nowC = Math.Min(nowC, Dist(o.PX, o.PZ, f.X, f.Z));
        int bestK = -1, nearestK = -1;
        float bestScore = float.MinValue, nearestD = float.MaxValue;
        for (int k = 0; k < 8; k++)
        {
            var (v, h) = KeyPairs[k];
            float b = GazeKeys.Bearing(yaw, v, h);
            float delta = MathF.Abs(GazeMath.Delta(want, b));
            if (delta < nearestD) { nearestD = delta; nearestK = k; }
            if (delta > 95f) continue;
            float r = b * MathF.PI / 180f;
            float sx = MathF.Sin(r), sz = MathF.Cos(r);
            float minC = float.MaxValue;
            bool walkOk = true;
            for (int st = 1; st <= 4; st++)
            {
                float x = o.PX + sx * 0.2f * st, z = o.PZ + sz * 0.2f * st;
                if (!Player.WalkAt(x, z)) { walkOk = false; break; }
                foreach (var f in o.Figs)
                {
                    if (!f.Active || f.Gone) continue;
                    float c = Dist(x, z, f.X, f.Z);
                    if (c < minC) minC = c;
                }
            }
            if (!walkOk) continue;
            bool okC = minC >= Clearance || minC >= nowC - 0.02f;
            float score = (okC ? 1000f : minC * 100f) - delta * 0.6f;
            if (score > bestScore) { bestScore = score; bestK = k; }
        }
        int kk = bestK >= 0 ? bestK : nearestK;
        cmd.V = KeyPairs[kk].V;
        cmd.H = KeyPairs[kk].H;
        cmd.KeysSet = true;
        cmd.MoveBearing = GazeKeys.Bearing(yaw, cmd.V, cmd.H);
    }

    private static readonly (int V, int H)[] KeyPairs = { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };
}
#endif
