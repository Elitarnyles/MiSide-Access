#if FULL
namespace MiSideAccess.A11y.RealTime;

public sealed class GazeGrid
{
    public float X0, Z0, Cell;
    public int NX, NZ;
    public byte[] Walk, Block;
    public float[] Floor;

    public GazeGrid(float x0, float z0, float cell, int nx, int nz)
    {
        X0 = x0; Z0 = z0; Cell = cell; NX = nx; NZ = nz;
        Walk = new byte[nx * nz];
        Block = new byte[nx * nz];
        Floor = new float[nx * nz];
        for (int i = 0; i < Floor.Length; i++) Floor[i] = float.NaN;
    }

    public int Ix(float x) => (int)Math.Floor((x - X0) / Cell);
    public int Iz(float z) => (int)Math.Floor((z - Z0) / Cell);
    public bool In(int i, int j) => i >= 0 && j >= 0 && i < NX && j < NZ;
    public int K(int i, int j) => i * NZ + j;
    public float Cx(int i) => X0 + (i + 0.5f) * Cell;
    public float Cz(int j) => Z0 + (j + 0.5f) * Cell;

    public bool WalkAt(float x, float z)
    {
        int i = Ix(x), j = Iz(z);
        return In(i, j) && Walk[K(i, j)] != 0;
    }

    public bool BlockAt(float x, float z)
    {
        int i = Ix(x), j = Iz(z);
        return In(i, j) && Block[K(i, j)] != 0;
    }

    public bool LineClear(float ax, float az, float bx, float bz)
    {
        float dx = bx - ax, dz = bz - az;
        float len = MathF.Sqrt(dx * dx + dz * dz);
        int n = Math.Max(1, (int)(len / (Cell * 0.5f)));
        int last = -1;
        for (int s = 0; s <= n; s++)
        {
            float t = s / (float)n;
            int i = Ix(ax + dx * t), j = Iz(az + dz * t);
            if (!In(i, j)) continue;
            int k = K(i, j);
            if (k == last) continue;
            last = k;
            if (Block[k] != 0) return false;
        }
        return true;
    }

    public bool WalkLine(float ax, float az, float bx, float bz)
    {
        float dx = bx - ax, dz = bz - az;
        float len = MathF.Sqrt(dx * dx + dz * dz);
        int n = Math.Max(1, (int)(len / (Cell * 0.5f)));
        for (int s = 0; s <= n; s++)
        {
            float t = s / (float)n;
            int i = Ix(ax + dx * t), j = Iz(az + dz * t);
            if (!In(i, j) || Walk[K(i, j)] == 0) return false;
        }
        return true;
    }

    public int NearestWalk(float x, float z, float maxR = 2f)
    {
        int ci = Ix(x), cj = Iz(z);
        if (In(ci, cj) && Walk[K(ci, cj)] != 0) return K(ci, cj);
        int r = (int)Math.Ceiling(maxR / Cell);
        int best = -1;
        float bd = float.MaxValue;
        for (int i = ci - r; i <= ci + r; i++)
            for (int j = cj - r; j <= cj + r; j++)
            {
                if (!In(i, j) || Walk[K(i, j)] == 0) continue;
                float d = (Cx(i) - x) * (Cx(i) - x) + (Cz(j) - z) * (Cz(j) - z);
                if (d < bd) { bd = d; best = K(i, j); }
            }
        return best;
    }

    public float[] Distances(float x, float z, Func<int, int, bool> forbid = null)
    {
        var d = new float[NX * NZ];
        for (int i = 0; i < d.Length; i++) d[i] = float.PositiveInfinity;
        int s = NearestWalk(x, z, 3f);
        if (s < 0) return d;
        var pq = new PriorityQueue<int, float>();
        d[s] = 0f;
        pq.Enqueue(s, 0f);
        const float D = 1.41421356f;
        while (pq.TryDequeue(out int k, out float dk))
        {
            if (dk > d[k]) continue;
            int i = k / NZ, j = k % NZ;
            for (int di = -1; di <= 1; di++)
                for (int dj = -1; dj <= 1; dj++)
                {
                    if (di == 0 && dj == 0) continue;
                    int ni = i + di, nj = j + dj;
                    if (!In(ni, nj)) continue;
                    int nk = K(ni, nj);
                    if (Walk[nk] == 0) continue;
                    if (forbid != null && forbid(ni, nj)) continue;
                    if (di != 0 && dj != 0 && (Walk[K(i + di, j)] == 0 || Walk[K(i, j + dj)] == 0)) continue;
                    float nd = dk + Cell * (di != 0 && dj != 0 ? D : 1f);
                    if (nd < d[nk]) { d[nk] = nd; pq.Enqueue(nk, nd); }
                }
        }
        return d;
    }

    public float Sample(float[] field, float x, float z)
    {
        int i = Ix(x), j = Iz(z);
        if (In(i, j)) { float v = field[K(i, j)]; if (!float.IsInfinity(v)) return v; }
        int k = NearestWalk(x, z, 1f);
        return k < 0 ? float.PositiveInfinity : field[k];
    }

    public (float X, float Z) StepToward(float[] field, float x, float z, float tx, float tz, float step)
    {
        float dx = tx - x, dz = tz - z;
        float dist = MathF.Sqrt(dx * dx + dz * dz);
        if (dist <= step) return (tx, tz);
        if (dist < 12f && WalkLine(x, z, tx, tz)) return (x + dx / dist * step, z + dz / dist * step);
        float here = Sample(field, x, z);
        float best = here;
        float bx = x, bz = z;
        float probe = Math.Max(step, Cell * 1.5f);
        for (int a = 0; a < 16; a++)
        {
            float ang = a * MathF.PI / 8f;
            float ex = x + MathF.Cos(ang) * probe, ez = z + MathF.Sin(ang) * probe;
            if (!WalkAt(ex, ez)) continue;
            float v = Sample(field, ex, ez);
            float sx = x + MathF.Cos(ang) * step, sz = z + MathF.Sin(ang) * step;
            if (v < best && WalkAt(sx, sz)) { best = v; bx = sx; bz = sz; }
        }
        return (bx, bz);
    }
}

public struct GazeCam
{
    public float X, Z, Yaw;
    public float HalfH;

    public static float HalfHorizontal(float fovV, float aspect) => MathF.Atan(MathF.Tan(fovV * 0.5f * MathF.PI / 180f) * aspect) * 180f / MathF.PI;

    public bool InView(float px, float pz, float margin = 0f)
    {
        float dx = px - X, dz = pz - Z;
        float d = MathF.Sqrt(dx * dx + dz * dz);
        if (d < 0.05f) return true;
        float rel = MathF.Abs(GazeMath.Delta(Yaw, GazeMath.Bearing(dx, dz)));
        float widen = MathF.Atan(0.21f / Math.Max(d, 0.21f)) * 180f / MathF.PI;
        return rel <= HalfH + widen - margin;
    }
}

public static class GazeMath
{
    public static float Bearing(float dx, float dz) => MathF.Atan2(dx, dz) * 180f / MathF.PI;

    public static float Delta(float a, float b)
    {
        float d = (b - a) % 360f;
        if (d > 180f) d -= 360f;
        if (d < -180f) d += 360f;
        return d;
    }

    public static float Norm(float a)
    {
        a %= 360f;
        return a < 0 ? a + 360f : a;
    }

    public static float TurnToward(float yaw, float target, float maxStep)
    {
        float d = Delta(yaw, target);
        if (MathF.Abs(d) <= maxStep) return Norm(target);
        return Norm(yaw + MathF.Sign(d) * maxStep);
    }
}

public sealed class GazeObs
{
    public float Time, Dt;
    public float PX, PZ, Yaw, HalfH, RunSpeed;
    public GazeFig[] Figs;
    public bool[] Cast;
    public bool PlayerAnim;
}

public struct GazeCmd
{
    public float TargetYaw;
    public int Spin;
    public bool Move;
    public float MoveBearing;
    public int V, H;
    public bool KeysSet;
    public string Phase;
}

public static class GazeKeys
{
    public static (int V, int H) Keys(float camYaw, float moveBearing)
    {
        float rel = GazeMath.Delta(camYaw, moveBearing);
        int k = (int)MathF.Round(rel / 45f);
        k = ((k % 8) + 8) % 8;
        return k switch
        {
            0 => (1, 0),
            1 => (1, 1),
            2 => (0, 1),
            3 => (-1, 1),
            4 => (-1, 0),
            5 => (-1, -1),
            6 => (0, -1),
            _ => (1, -1),
        };
    }

    public static float Bearing(float camYaw, int v, int h) => GazeMath.Norm(camYaw + GazeMath.Bearing(h, v));
}

public struct GazeFig
{
    public float X, Z, Y;
    public float Yaw;
    public bool Active, Gone;
    public bool Nma, Nmo;
    public float TimeDontMove, TimeVis, TimeCheckKill, Anim;
    public int Invalid;
    public float Speed;

    public bool Threat => Active && !Gone && (Nma || (!Nmo && TimeDontMove > 0f));
    public bool Moving => Active && !Gone && Nma;
    public bool Resting => Active && !Gone && !Nma && Nmo;
}

public static class GazeRules
{
    public const float KillRange = 0.75f, KillCheck = 0.2f, DontMove = 0.5f, VisOut = 0.35f, VisIn = 0.01f, EyeHeight = 1.5f, Offset = 0.25f;

    public static bool Cast(GazeGrid g, float px, float pz, in GazeFig f)
    {
        float r = f.Yaw * MathF.PI / 180f;
        float fx = MathF.Sin(r), fz = MathF.Cos(r);
        float rx = fz, rz = -fx;
        return g.LineClear(px, pz, f.X + rx * Offset, f.Z + rz * Offset)
            || g.LineClear(px, pz, f.X - rx * Offset, f.Z - rz * Offset)
            || g.LineClear(px, pz, f.X + fx * Offset, f.Z + fz * Offset)
            || g.LineClear(px, pz, f.X - fx * Offset, f.Z - fz * Offset);
    }

    public static bool Step(GazeGrid g, float[] field, ref GazeFig f, bool vis, bool cast, float px, float pz, float dt, bool playerAnim, float speedScale = 1f)
    {
        if (!f.Active || f.Gone) return false;
        bool seen = (vis && cast) || f.Invalid != 0;
        if (seen)
        {
            if (f.TimeVis > 0f)
            {
                f.TimeVis -= dt;
                if (f.Nma) Move(g, field, ref f, px, pz, dt, speedScale);
                if (f.TimeVis < 0f) { f.TimeVis = 0f; StopNav(ref f); }
            }
            else
            {
                f.Anim += (0f - f.Anim) * Math.Clamp(dt * 15f, 0f, 1f);
                if (f.Anim < 0.2f) StopNav(ref f);
                else if (f.Nma) Move(g, field, ref f, px, pz, dt, speedScale);
            }
            if (!f.Nma && !f.Nmo) f.Nmo = true;
            if (f.Invalid > 0) f.Invalid--;
        }
        else
        {
            if (f.TimeDontMove > 0f)
            {
                f.TimeDontMove -= dt;
                if (f.TimeDontMove <= 0f) { f.TimeDontMove = 0f; f.Nma = true; }
            }
            if (f.Nmo)
            {
                f.Nmo = false;
                f.TimeDontMove = DontMove;
            }
            else if (f.TimeDontMove == 0f)
            {
                if (field == null || float.IsInfinity(g.Sample(field, f.X, f.Z))) { f.Invalid = 2; }
                else
                {
                    if (f.Nma) Move(g, field, ref f, px, pz, dt, speedScale);
                    f.Anim = 1f;
                    f.TimeVis = vis ? VisIn : VisOut;
                }
            }
        }
        float dx = f.X - px, dz = f.Z - pz;
        if (dx * dx + dz * dz < KillRange * KillRange && !playerAnim)
        {
            f.TimeCheckKill += dt;
            if (f.TimeCheckKill > KillCheck)
            {
                f.TimeCheckKill = 0f;
                if (!vis && cast) return true;
            }
        }
        return false;
    }

    private static void StopNav(ref GazeFig f)
    {
        if (!f.Nma) return;
        f.Nma = false;
        f.Nmo = true;
    }

    public const float BodyGap = 0.5f;

    private static void Move(GazeGrid g, float[] field, ref GazeFig f, float px, float pz, float dt, float speedScale)
    {
        if (field == null) return;
        float step = f.Speed * speedScale * dt;
        float ddx = px - f.X, ddz = pz - f.Z;
        float dd = MathF.Sqrt(ddx * ddx + ddz * ddz);
        if (dd - step < BodyGap) step = Math.Max(0f, dd - BodyGap);
        if (step <= 0f) return;
        var (nx, nz) = g.StepToward(field, f.X, f.Z, px, pz, step);
        float mx = nx - f.X, mz = nz - f.Z;
        if (mx * mx + mz * mz > 1e-8f) f.Yaw = GazeMath.Bearing(mx, mz);
        f.X = nx;
        f.Z = nz;
    }
}
#endif
