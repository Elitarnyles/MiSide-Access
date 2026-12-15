#if FULL
namespace MiSideAccess.Scenes.Location19;

internal sealed class ShotBoard
{
    public const int N = 5;

    public const float GunX = -0.30f, GunZ = 0.07f;

    public const float RayStart = 0.05f, RayMax = 1.0f;
    public const int MaxIter = 10;

    public static readonly float[] X = { -0.2f, -0.1f, 0f, 0.1f, 0.2f };
    public const float ZBase = 0.0738f, ZHalfRange = 0.174f;
    public const float ZMin = ZBase - ZHalfRange, ZMax = ZBase + ZHalfRange;

    public const float HalfX = 0.01725f, HalfZ = 0.0168f;

    public const float FinX = 0.35f - 0.0548f, FinHalfX = 0.01525f, FinZ = 0.07f, FinHalfZ = 0.025f;

    public readonly float[] Z = new float[N];

    public readonly float[] Curve = new float[N];

    public static float Clamp(float z) => Math.Clamp(z, ZMin, ZMax);

    public sealed class Result
    {
        public int Hits;
        public bool Win, Finish;
        public readonly List<int> Order = new();
        public readonly List<(float X, float Z)> Path = new();
    }

    private static float RayBox(float ox, float oz, float dx, float dz, float cx, float cz, float hx, float hz, float tmax)
    {
        float t0 = 0f, t1 = tmax;
        if (MathF.Abs(dx) < 1e-9f) { if (ox < cx - hx || ox > cx + hx) return -1f; }
        else
        {
            float a = (cx - hx - ox) / dx, b = (cx + hx - ox) / dx;
            if (a > b) (a, b) = (b, a);
            t0 = MathF.Max(t0, a); t1 = MathF.Min(t1, b);
        }
        if (MathF.Abs(dz) < 1e-9f) { if (oz < cz - hz || oz > cz + hz) return -1f; }
        else
        {
            float a = (cz - hz - oz) / dz, b = (cz + hz - oz) / dz;
            if (a > b) (a, b) = (b, a);
            t0 = MathF.Max(t0, a); t1 = MathF.Min(t1, b);
        }
        return t0 <= t1 ? t0 : -1f;
    }

    public Result Simulate() => Simulate(Z, Curve);

    public static Result Simulate(float[] z, float[] curve)
    {
        var r = new Result();
        float px = GunX, pz = GunZ, dx = 1f, dz = 0f;
        r.Path.Add((px, pz));
        for (int iter = 0; iter < MaxIter; iter++)
        {
            if (r.Hits == N) { r.Win = true; return r; }
            float len = MathF.Sqrt(dx * dx + dz * dz), ux = dx / len, uz = dz / len;
            float ox = px + ux * RayStart, oz = pz + uz * RayStart;
            float best = float.MaxValue; int which = -2;
            for (int k = 0; k < N; k++)
            {
                float t = RayBox(ox, oz, ux, uz, X[k], z[k], HalfX, HalfZ, RayMax);
                if (t >= 0f && t < best) { best = t; which = k; }
            }
            float tf = RayBox(ox, oz, ux, uz, FinX, FinZ, FinHalfX, FinHalfZ, RayMax);
            if (tf >= 0f && tf < best) { best = tf; which = -1; }
            if (which == -2)
            {
                px += ux; pz += uz;
                r.Path.Add((px, pz));
                continue;
            }
            if (which == -1) { r.Finish = true; r.Path.Add((ox + ux * best, oz + uz * best)); return r; }
            float hz = oz + uz * best;
            px = X[which]; pz = which == 0 ? hz : z[which];
            dx = 1f; dz = curve[which];
            r.Hits++;
            r.Order.Add(which);
            r.Path.Add((px, pz));
        }
        r.Win = r.Hits == N;
        return r;
    }

    public float? LineAt(int k)
    {
        float px = GunX, pz = GunZ, slope = 0f;
        for (int j = 0; j < k; j++)
        {
            float lineZ = pz + slope * (X[j] - px);
            if (MathF.Abs(lineZ - Z[j]) > HalfZ + MathF.Abs(slope) * HalfX) return null;
            pz = j == 0 ? lineZ : Z[j];
            px = X[j];
            slope = Curve[j];
        }
        return pz + slope * (X[k] - px);
    }

    public float Tol(int k)
    {
        float slope = k == 0 ? 0f : Curve[k - 1];
        return HalfZ + MathF.Abs(slope) * HalfX;
    }

    public const float FitCenter = 0.004f;

    public float FitTol(int k) => Relaxed(k) ? Tol(k) * 0.8f : FitCenter;

    public bool Relaxed(int k)
    {
        if (LineAt(k) is not float l) return false;
        if (l < ZMin || l > ZMax) return true;
        if (k == 0 || k + 1 >= N) return false;
        float l2 = l + Curve[k] * (X[k + 1] - X[k]);
        float t = (HalfZ + MathF.Abs(Curve[k]) * HalfX) * 0.8f;
        return l2 > ZMax + t || l2 < ZMin - t;
    }

    public bool Fits(int k) => LineAt(k) is float l && MathF.Abs(l - Z[k]) <= FitTol(k);

    public int FitCount() { int k = 0; while (k < N && Fits(k)) k++; return k; }

    public float Overflow(int k)
    {
        if (LineAt(k) is not float l) return 0f;
        float t = Tol(k) * 0.8f;
        if (l > ZMax + t) return l - (ZMax + t);
        if (l < ZMin - t) return l - (ZMin - t);
        return 0f;
    }

    public static float[] Solve(float[] curve)
    {
        var z = new float[N];
        float[] offs = { 0f, 0.5f, -0.5f, 0.85f, -0.85f };
        var best = (float[])null;
        Rec(0, 0f, GunX, GunZ, 0f);
        return best;

        void Rec(int k, float _, float px, float pz, float slope)
        {
            if (best != null) return;
            if (k == N)
            {
                var res = Simulate(z, curve);
                if (res.Win) best = (float[])z.Clone();
                return;
            }
            float line = pz + slope * (X[k] - px);
            float tol = HalfZ + MathF.Abs(slope) * HalfX;
            foreach (var o in offs)
            {
                float want = line + o * tol;
                if (want < ZMin || want > ZMax) continue;
                z[k] = want;
                float npz = k == 0 ? line : want;
                Rec(k + 1, 0f, X[k], npz, curve[k]);
                if (best != null) return;
            }
        }
    }

    public static void RandomCurve(Random rnd, float[] c)
    {
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        if (rnd.Next(0, 2) != 0) { c[0] = -R(0.5f, 1.5f); c[1] = R(0.5f, 1.5f); }
        else { c[0] = R(0.5f, 1.5f); c[1] = -R(0.5f, 1.5f); }
        c[2] = R(-0.5f, 0.5f);
        c[3] = -c[0];
        c[4] = -c[1];
    }
}

internal sealed class SphereChain
{
    public const float DeadZone = 0.07f;

    public const float Reach = 0.5f, ReachAhead = 0.25f;

    public const float ButtonGrip = 0.1f, SphereGrip = 0.08f;

    public readonly List<(float X, float Z, float R)> P = new();

    public int Hold;
    public float SX, SZ;

    public static float Dist(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    public bool InRange(int i, float x, float z) => Dist(P[i].X, P[i].Z, x, z) <= P[i].R;

    public bool CanReach(int i, float sx, float sz, float offX, float offZ, float margin = 0.01f)
    {
        float cx = sx, cz = sz + ReachAhead;
        float hx = P[i].X - offX, hz = P[i].Z - offZ;
        float d = Dist(hx, hz, cx, cz);
        if (d > Reach) { hx = cx + (hx - cx) / d * Reach; hz = cz + (hz - cz) / d * Reach; }
        return Dist(hx + offX, hz + offZ, P[i].X, P[i].Z) <= ButtonGrip - margin;
    }

    public (float X, float Z)? PlanDrop(int next, float offX, float offZ)
    {
        var h = P[Hold]; var n = P[next];
        float d = Dist(h.X, h.Z, n.X, n.Z);
        (float, float)? best = null; float bestScore = float.MinValue;
        for (float ax = -h.R; ax <= h.R; ax += 0.01f)
            for (float az = -h.R; az <= h.R; az += 0.01f)
            {
                float x = h.X + ax, z = h.Z + az;
                float dh = Dist(x, z, h.X, h.Z), dn = Dist(x, z, n.X, n.Z);
                if (dh > h.R - 0.015f || dh < DeadZone + 0.01f) continue;
                if (dn > n.R - 0.015f) continue;
                if (!CanReach(next, x, z, offX, offZ, 0.02f)) continue;
                float score = -dn;
                if (score > bestScore) { bestScore = score; best = (x, z); }
            }
        return best;
    }

    public static SphereChain Random(Random rnd)
    {
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        var radii = new List<float> { 0.25f, 0.25f, 0.25f };
        int i = 0;
        do { radii.Add(R(0.25f, 0.4f)); i++; } while (i < rnd.Next(6, 9));
        (radii[1], radii[^1]) = (radii[^1], radii[1]);
        var c = new SphereChain();
        c.P.Add((0f, 0f, radii[0]));
        for (int k = 1; k < radii.Count; k++)
        {
            float x = R(-1f, 1f), z = R(0.05f, 1f), l = MathF.Sqrt(x * x + z * z);
            float s = R(0.7f, 0.9f) * (radii[k - 1] + radii[k]);
            var prev = c.P[k - 1];
            c.P.Add((prev.X + x / l * s, prev.Z + z / l * s, radii[k]));
        }
        c.Hold = 0; c.SX = 0f; c.SZ = -0.1817f;
        return c;
    }
}

internal sealed class PlanetSort
{
    public const int Planets = 3, Places = 8;

    public readonly int[,] T = new int[Planets, Places];

    public bool Solved()
    {
        for (int p = 0; p < Planets; p++) for (int j = 0; j < Places; j++) if (T[p, j] != p) return false;
        return true;
    }

    public int Fits(int p) { int n = 0; for (int j = 0; j < Places; j++) if (T[p, j] == p) n++; return n; }

    public void Swap((int P, int J) a, (int P, int J) b) => (T[a.P, a.J], T[b.P, b.J]) = (T[b.P, b.J], T[a.P, a.J]);

    public List<((int P, int J) From, (int P, int J) To)> Plan()
    {
        var t = (int[,])T.Clone();
        var plan = new List<((int, int), (int, int))>();
        for (int guard = 0; guard < 64; guard++)
        {
            (int, int)? a = null, b = null;
            for (int p = 0; p < Planets && a == null; p++)
                for (int j = 0; j < Places && a == null; j++)
                {
                    int s = t[p, j];
                    if (s == p) continue;
                    for (int k = 0; k < Places; k++)
                        if (t[s, k] == p) { a = (p, j); b = (s, k); break; }
                }
            for (int p = 0; p < Planets && a == null; p++)
                for (int j = 0; j < Places && a == null; j++)
                {
                    int s = t[p, j];
                    if (s == p) continue;
                    for (int k = 0; k < Places; k++)
                        if (t[s, k] != s) { a = (p, j); b = (s, k); break; }
                }
            if (a == null) break;
            var (ap, aj) = a.Value; var (bp, bj) = b.Value;
            plan.Add(((ap, aj), (bp, bj)));
            (t[ap, aj], t[bp, bj]) = (t[bp, bj], t[ap, aj]);
        }
        return plan;
    }

    public static PlanetSort Random(Random rnd)
    {
        var s = new PlanetSort();
        int a = 8, b = 8, c = 8;
        for (int p = 0; p < Planets; p++)
            for (int j = 0; j < Places; j++)
            {
                int r = rnd.Next(0, 3), t;
                if (r == 0 && a > 0) { a--; t = 0; }
                else if ((r == 0 || r == 1) && b > 0) { b--; t = 1; }
                else if (c > 0) { c--; t = 2; }
                else if (a > 0) { a--; t = 0; }
                else { b--; t = 1; }
                s.T[p, j] = t;
            }
        return s;
    }
}

internal static class ShotGuide
{
    public enum Kind { NoShot, NotReached, Changed, Fits, Off }

    public struct Verdict
    {
        public Kind Kind;
        public int Other;
        public float Diff;
        public float Overflow;
    }

    public const float Moved = 0.001f;

    public static Verdict Judge(float[] snapZ, float[] curZ, float[] curve, int k)
    {
        var v = new Verdict { Other = -1 };
        if (snapZ == null) { v.Kind = Kind.NoShot; return v; }
        var r = ShotBoard.Simulate(snapZ, curve);
        if (r.Hits < k) { v.Kind = Kind.NotReached; v.Other = r.Hits; return v; }
        for (int j = 0; j < k; j++)
            if (MathF.Abs(curZ[j] - snapZ[j]) > Moved) { v.Kind = Kind.Changed; v.Other = j; return v; }
        var b = new ShotBoard();
        for (int i = 0; i < ShotBoard.N; i++) { b.Z[i] = curZ[i]; b.Curve[i] = curve[i]; }
        float? line = b.LineAt(k);
        if (line is not float l) { v.Kind = Kind.NotReached; v.Other = Math.Max(0, k - 1); return v; }
        v.Diff = l - curZ[k];
        v.Overflow = b.Overflow(k);
        v.Kind = b.Fits(k) ? Kind.Fits : Kind.Off;
        return v;
    }
}
#endif
