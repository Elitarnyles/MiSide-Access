#if FULL
namespace MiSideAccess.Scenes.Location4;

internal sealed class PenguinsGrid : IPenguinPaths
{
    public readonly float X0, Z0, Cell;
    public readonly int NX, NZ;
    public readonly bool[] Block;
    private readonly V2[] _balls;
    private readonly float[][] _field;

    public int Fields { get; private set; }

    public PenguinsGrid(float x0, float z0, int nx, int nz, float cell, bool[] block, V2[] balls)
    {
        X0 = x0; Z0 = z0; NX = nx; NZ = nz; Cell = cell; Block = block; _balls = balls;
        _field = new float[balls.Length][];
    }

    public int BallCount => _balls.Length;

    public static bool[] FromPoints(IEnumerable<V2> points, float infl, float x0, float z0, int nx, int nz, float cell)
    {
        var block = new bool[nx * nz];
        int r = (int)MathF.Ceiling(infl / cell) + 1;
        float i2 = infl * infl;
        foreach (var p in points)
        {
            int ci = (int)MathF.Round((p.X - x0) / cell), cj = (int)MathF.Round((p.Z - z0) / cell);
            for (int i = Math.Max(0, ci - r); i <= Math.Min(nx - 1, ci + r); i++)
                for (int j = Math.Max(0, cj - r); j <= Math.Min(nz - 1, cj + r); j++)
                {
                    float dx = x0 + i * cell - p.X, dz = z0 + j * cell - p.Z;
                    if (dx * dx + dz * dz < i2) block[i * nz + j] = true;
                }
        }
        return block;
    }

    private int Ci(float x) => Math.Clamp((int)MathF.Round((x - X0) / Cell), 0, NX - 1);
    private int Cj(float z) => Math.Clamp((int)MathF.Round((z - Z0) / Cell), 0, NZ - 1);
    private V2 Center(int c) => new(X0 + (c / NZ) * Cell, Z0 + (c % NZ) * Cell);

    public bool Blocked(V2 p) => Block[Ci(p.X) * NZ + Cj(p.Z)];

    public float[] Field(int k)
    {
        var f = _field[k];
        if (f != null) return f;
        f = Dijkstra(_balls[k]);
        _field[k] = f;
        Fields++;
        return f;
    }

    public int Precompute(int max)
    {
        int done = 0;
        for (int k = 0; k < _field.Length && done < max; k++)
            if (_field[k] == null) { Field(k); done++; }
        return done;
    }

    public bool AllFields => Fields >= _field.Length;

    private float[] Dijkstra(V2 src)
    {
        var f = new float[NX * NZ];
        Array.Fill(f, float.MaxValue);
        var pq = new PriorityQueue<int, float>();
        int s = Free(Ci(src.X), Cj(src.Z));
        f[s] = 0f; pq.Enqueue(s, 0f);
        while (pq.TryDequeue(out int c, out float d))
        {
            if (d > f[c]) continue;
            int ci = c / NZ, cj = c % NZ;
            for (int di = -1; di <= 1; di++)
                for (int dj = -1; dj <= 1; dj++)
                {
                    if (di == 0 && dj == 0) continue;
                    int ni = ci + di, nj = cj + dj;
                    if (ni < 0 || nj < 0 || ni >= NX || nj >= NZ) continue;
                    int n = ni * NZ + nj;
                    if (Block[n]) continue;
                    if (di != 0 && dj != 0 && (Block[ci * NZ + nj] || Block[ni * NZ + cj])) continue;
                    float nd = d + Cell * (di != 0 && dj != 0 ? 1.41421f : 1f);
                    if (nd < f[n]) { f[n] = nd; pq.Enqueue(n, nd); }
                }
        }
        return f;
    }

    private int Free(int i, int j)
    {
        if (!Block[i * NZ + j]) return i * NZ + j;
        int best = -1; int bd = int.MaxValue;
        for (int di = -6; di <= 6; di++)
            for (int dj = -6; dj <= 6; dj++)
            {
                int ni = i + di, nj = j + dj;
                if (ni < 0 || nj < 0 || ni >= NX || nj >= NZ || Block[ni * NZ + nj]) continue;
                int dd = di * di + dj * dj;
                if (dd < bd) { bd = dd; best = ni * NZ + nj; }
            }
        return best < 0 ? i * NZ + j : best;
    }

    public bool Los(V2 a, V2 b)
    {
        float L = (b - a).Len; int n = (int)(L / (Cell * 0.5f)) + 1;
        for (int k = 0; k <= n; k++)
        {
            float t = (float)k / n;
            if (Block[Ci(a.X + (b.X - a.X) * t) * NZ + Cj(a.Z + (b.Z - a.Z) * t)]) return false;
        }
        return true;
    }

    public bool ToBall(V2 from, int ball, out float length, out V2 first)
    {
        if (ball < 0 || ball >= _balls.Length) { length = 0f; first = from; return false; }
        var bp = _balls[ball];
        if (Los(from, bp)) { length = (bp - from).Len; first = bp; return true; }
        var f = Field(ball);
        int c = Free(Ci(from.X), Cj(from.Z));
        if (f[c] == float.MaxValue) { length = (bp - from).Len; first = bp; return false; }
        length = f[c] + (from - Center(c)).Len;
        first = Center(c);
        int steps = 0;
        while (steps++ < 400)
        {
            int ci = c / NZ, cj = c % NZ, bn = -1; float bv = f[c];
            for (int di = -1; di <= 1; di++)
                for (int dj = -1; dj <= 1; dj++)
                {
                    int ni = ci + di, nj = cj + dj;
                    if (ni < 0 || nj < 0 || ni >= NX || nj >= NZ) continue;
                    int n = ni * NZ + nj;
                    if (f[n] < bv) { bv = f[n]; bn = n; }
                }
            if (bn < 0) break;
            c = bn;
            var cp = Center(c);
            if (Los(from, cp)) first = cp; else if (steps > 3) break;
            if (f[c] < 0.05f) { if (Los(from, bp)) first = bp; break; }
        }
        return true;
    }

    public bool Reachable(V2 from, int ball)
    {
        if (ball < 0 || ball >= _balls.Length) return false;
        return Field(ball)[Free(Ci(from.X), Cj(from.Z))] != float.MaxValue;
    }

    public float BallToBall(int a, int b)
    {
        if (a < 0 || b < 0 || a >= _balls.Length || b >= _balls.Length) return 0f;
        var f = Field(b); var pa = _balls[a];
        int c = Free(Ci(pa.X), Cj(pa.Z));
        return f[c] == float.MaxValue ? (_balls[b] - pa).Len : f[c];
    }
}
#endif
