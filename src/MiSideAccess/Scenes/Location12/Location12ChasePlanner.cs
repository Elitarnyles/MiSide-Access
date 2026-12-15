#if FULL
using System.IO.Compression;

namespace MiSideAccess.Scenes.Location12;

public sealed class Location12ChasePlanner
{
    public readonly int NX, NZ;
    public readonly float X0, Z0, H;
    private readonly bool[] _walk;

    public float VC = 1.125f, VRun = 2.35f, VWalk = 1.5f, Margin = 1.6f, Kill = 0.8f;

    public static readonly (float Z, float Depth, float TX, float TZ)[] Bands =
    {
        (-96.10f, 1.0f, -27.62f, -92.36f),
        (-100.18f, 1.0f, -28.58f, -102.96f),
        (-95.89f, 1.0f, -27.91f, -92.85f),
    };

    public const float EndZ = -77.25f, EndX = -27.65f;

    public const float KitchenZ = -107.55f;

    public static readonly (float X, float Z)[] Loop =
    {
        (-26.4f, -100.3f), (-25.2f, -102.5f), (-25.6f, -104.9f), (-28.5f, -105.2f), (-30.6f, -104.6f), (-30.6f, -101.2f), (-29.0f, -100.3f),
    };

    public const float StartX = -27.6f, StartZ = -99.2f;

    public struct Decision
    {
        public bool Ok;
        public float TX, TZ;
        public string Mode;
        public float Gap;
        public float PathLen;
    }

    private readonly float[] _dc, _dp, _dc2, _ds, _tmp;
    private readonly int[] _prev;
    private readonly int[] _heapIdx;
    private readonly float[] _heapKey;

    public Location12ChasePlanner(int nx, int nz, float x0, float z0, float h, bool[] walk)
    {
        NX = nx; NZ = nz; X0 = x0; Z0 = z0; H = h;
        _walk = (bool[])walk.Clone();
        for (int i = 0; i < NX; i++)
            for (int k = 0; k < NZ; k++)
                if (Z0 + k * H < KitchenZ) _walk[i * NZ + k] = false;
        int n = NX * NZ;
        _dc = new float[n]; _dp = new float[n]; _dc2 = new float[n]; _ds = new float[n]; _tmp = new float[n];
        _prev = new int[n];
        _heapIdx = new int[n * 8 + 16];
        _heapKey = new float[n * 8 + 16];
    }

    public static Location12ChasePlanner FromGrid()
    {
        int nx = Location12ChaseGrid.NX, nz = Location12ChaseGrid.NZ;
        var walk = new bool[nx * nz];
        var raw = Convert.FromBase64String(Location12ChaseGrid.Data);
        using var ms = new MemoryStream(raw);
        using var ds = new DeflateStream(ms, CompressionMode.Decompress);
        using var outMs = new MemoryStream();
        ds.CopyTo(outMs);
        var bits = outMs.ToArray();
        for (int idx = 0; idx < walk.Length; idx++)
            walk[idx] = (idx >> 3) < bits.Length && (bits[idx >> 3] & (1 << (idx & 7))) != 0;
        return new Location12ChasePlanner(nx, nz, Location12ChaseGrid.X0, Location12ChaseGrid.Z0, Location12ChaseGrid.Cell, walk);
    }

    public int Walkable
    {
        get { int c = 0; foreach (var b in _walk) if (b) c++; return c; }
    }

    public bool WalkAt(float x, float z)
    {
        var (i, k) = Cell(x, z);
        return _walk[i * NZ + k];
    }

    public (int I, int K) Cell(float x, float z)
    {
        int i = (int)Math.Round((x - X0) / H, MidpointRounding.AwayFromZero);
        int k = (int)Math.Round((z - Z0) / H, MidpointRounding.AwayFromZero);
        return (Math.Min(Math.Max(i, 0), NX - 1), Math.Min(Math.Max(k, 0), NZ - 1));
    }

    public (float X, float Z) Center(int idx) => (X0 + (idx / NZ) * H, Z0 + (idx % NZ) * H);

    public int NearWalk(float x, float z)
    {
        var (ci, ck) = Cell(x, z);
        if (_walk[ci * NZ + ck]) return ci * NZ + ck;
        int best = -1, bd = int.MaxValue;
        for (int i = Math.Max(0, ci - 8); i < Math.Min(NX, ci + 9); i++)
            for (int k = Math.Max(0, ck - 8); k < Math.Min(NZ, ck + 9); k++)
            {
                if (!_walk[i * NZ + k]) continue;
                int d = (i - ci) * (i - ci) + (k - ck) * (k - ck);
                if (d < bd) { bd = d; best = i * NZ + k; }
            }
        return best;
    }

    private static readonly int[] DI = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DK = { 0, 0, 1, -1, 1, -1, 1, -1 };
    private static readonly float[] DW = { 1f, 1f, 1f, 1f, 1.4142f, 1.4142f, 1.4142f, 1.4142f };

    private void Field(int src, float[] d, bool[] safe = null, int[] prev = null)
    {
        Array.Fill(d, float.PositiveInfinity);
        if (prev != null) Array.Fill(prev, -1);
        if (src < 0) return;
        d[src] = 0f;
        int hn = 0;
        Push(ref hn, src, 0f);
        while (hn > 0)
        {
            var (u, du) = Pop(ref hn);
            if (du > d[u]) continue;
            int ui = u / NZ, uk = u % NZ;
            for (int n = 0; n < 8; n++)
            {
                int a = ui + DI[n], b = uk + DK[n];
                if (a < 0 || a >= NX || b < 0 || b >= NZ) continue;
                int v = a * NZ + b;
                if (!_walk[v] || (safe != null && !safe[v])) continue;
                if (DI[n] != 0 && DK[n] != 0 && !(_walk[(ui + DI[n]) * NZ + uk] && _walk[ui * NZ + uk + DK[n]])) continue;
                float nd = du + DW[n] * H;
                if (nd < d[v]) { d[v] = nd; if (prev != null) prev[v] = u; Push(ref hn, v, nd); }
            }
        }
    }

    private void Push(ref int n, int idx, float key)
    {
        int i = n++;
        _heapIdx[i] = idx; _heapKey[i] = key;
        while (i > 0)
        {
            int p = (i - 1) >> 1;
            if (_heapKey[p] <= _heapKey[i]) break;
            (_heapIdx[p], _heapIdx[i]) = (_heapIdx[i], _heapIdx[p]);
            (_heapKey[p], _heapKey[i]) = (_heapKey[i], _heapKey[p]);
            i = p;
        }
    }

    private (int, float) Pop(ref int n)
    {
        int top = _heapIdx[0];
        float key = _heapKey[0];
        n--;
        _heapIdx[0] = _heapIdx[n]; _heapKey[0] = _heapKey[n];
        int i = 0;
        while (true)
        {
            int l = 2 * i + 1, r = l + 1, m = i;
            if (l < n && _heapKey[l] < _heapKey[m]) m = l;
            if (r < n && _heapKey[r] < _heapKey[m]) m = r;
            if (m == i) break;
            (_heapIdx[m], _heapIdx[i]) = (_heapIdx[i], _heapIdx[m]);
            (_heapKey[m], _heapKey[i]) = (_heapKey[i], _heapKey[m]);
            i = m;
        }
        return (top, key);
    }

    public Decision Toward(float px, float pz, float tx, float tz)
    {
        var res = new Decision { Ok = false, Mode = "dojście", PathLen = -1f };
        int pc = NearWalk(px, pz), gc = NearWalk(tx, tz);
        if (pc < 0 || gc < 0) return res;
        Field(pc, _tmp, null, _prevAll ??= new int[_dc.Length]);
        if (float.IsInfinity(_tmp[gc])) return res;
        var path = new List<int> { gc };
        int guard = 0;
        while (path[^1] != pc && _prevAll[path[^1]] >= 0 && guard++ < 4000) path.Add(_prevAll[path[^1]]);
        path.Reverse();
        int next = path[Math.Min(3, path.Count - 1)];
        var (cx, cz) = Center(next);
        res.Ok = true;
        res.TX = path.Count <= 4 ? tx : cx;
        res.TZ = path.Count <= 4 ? tz : cz;
        res.PathLen = _tmp[gc];
        return res;
    }

    public static float LoopDistance(float x, float z)
    {
        float best = float.PositiveInfinity;
        for (int j = 0; j < Loop.Length; j++)
        {
            var a = Loop[j];
            var b = Loop[(j + 1) % Loop.Length];
            float dx = b.X - a.X, dz = b.Z - a.Z;
            float l2 = dx * dx + dz * dz;
            float t = l2 > 0f ? Math.Clamp(((x - a.X) * dx + (z - a.Z) * dz) / l2, 0f, 1f) : 0f;
            float px = a.X + t * dx - x, pz = a.Z + t * dz - z;
            best = Math.Min(best, MathF.Sqrt(px * px + pz * pz));
        }
        return best;
    }

    private bool[] _safe;
    private int[] _prevAll;

    public Decision Plan(float px, float pz, float cx, float cz, int armed, bool walkOnly, (float X, float Z)? flicker = null)
    {
        var res = new Decision { Ok = false, Mode = "-", PathLen = -1f };
        int pc = NearWalk(px, pz), cc = NearWalk(cx, cz);
        if (pc < 0 || cc < 0) return res;
        Field(cc, _dc);
        if (flicker.HasValue)
        {
            int fc = NearWalk(flicker.Value.X, flicker.Value.Z);
            if (fc >= 0)
            {
                Field(fc, _dc2);
                for (int i = 0; i < _dc.Length; i++) if (_dc2[i] < _dc[i]) _dc[i] = _dc2[i];
            }
        }
        Field(pc, _dp);
        float vp = walkOnly ? VWalk : VRun;
        float ratio = VC / vp;
        _safe ??= new bool[_dc.Length];
        for (int i = 0; i < _safe.Length; i++)
            _safe[i] = _walk[i] && !float.IsInfinity(_dc[i]) && !float.IsInfinity(_dp[i]) && _dc[i] - ratio * _dp[i] > Margin;
        for (int i = 0; i < _safe.Length; i++) if (_walk[i] && float.IsInfinity(_dc[i]) && !float.IsInfinity(_dp[i])) _safe[i] = true;
        _safe[pc] = true;
        res.Gap = _dc[pc];
        Field(pc, _ds, _safe, _prev);

        int goal = -1;
        int[] usePrev = _prev;
        bool endOk = armed >= 3 || Bands[armed].Z + Bands[armed].Depth / 2f < pz - 0.05f;
        if (endOk)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < NX; i++)
                for (int k = 0; k < NZ; k++)
                {
                    int v = i * NZ + k;
                    if (!_walk[v] || float.IsInfinity(_ds[v])) continue;
                    if (Z0 + k * H < EndZ || Math.Abs(X0 + i * H - EndX) >= 0.7f) continue;
                    if (_ds[v] < best) { best = _ds[v]; goal = v; }
                }
            if (goal >= 0) res.Mode = "droga";
        }
        if (goal < 0 && armed < 3)
        {
            float zc = Bands[armed].Z, dep = Bands[armed].Depth;
            float best = float.PositiveInfinity;
            for (int i = 0; i < NX; i++)
                for (int k = 0; k < NZ; k++)
                {
                    int v = i * NZ + k;
                    if (!_walk[v] || float.IsInfinity(_ds[v])) continue;
                    if (Math.Abs(Z0 + k * H - zc) > dep / 2f - 0.05f) continue;
                    if (_ds[v] < best) { best = _ds[v]; goal = v; }
                }
            if (goal >= 0) res.Mode = "pas " + (armed + 1);
        }
        if (goal < 0)
        {
            res.Mode = "wodzenie";
            bool standBad = res.Gap < Margin + 1.5f;
            float bestV = float.NegativeInfinity;
            foreach (var (lx, lz) in Loop)
            {
                int wc = NearWalk(lx, lz);
                if (wc < 0 || float.IsInfinity(_dc[wc]) || float.IsInfinity(_dp[wc])) continue;
                if (standBad && _dp[wc] < 0.5f) continue;
                float v = _dc[wc] - ratio * _dp[wc];
                if (float.IsInfinity(_ds[wc])) v -= 50f;
                if (v > bestV) { bestV = v; goal = wc; }
            }
            if (goal < 0)
            {
                float bv = float.NegativeInfinity;
                for (int v = 0; v < _ds.Length; v++)
                {
                    if (float.IsInfinity(_ds[v]) || float.IsInfinity(_dc[v])) continue;
                    float c = _dc[v] - 0.3f * _ds[v];
                    if (c > bv) { bv = c; goal = v; }
                }
            }
            bool flee = goal < 0 || float.IsInfinity(_ds[goal]) || (goal == pc && standBad);
            if (flee)
            {
                Field(pc, _tmp, null, _prevAll ??= new int[_dc.Length]);
                int g2 = -1;
                for (int pass = 0; pass < 2 && g2 < 0; pass++)
                {
                    float bv = float.NegativeInfinity;
                    for (int v = 0; v < _tmp.Length; v++)
                    {
                        if (float.IsInfinity(_tmp[v]) || _tmp[v] > 3.0f || float.IsInfinity(_dc[v])) continue;
                        if (pass == 0)
                        {
                            var (vx, vz) = Center(v);
                            if (LoopDistance(vx, vz) > 0.9f) continue;
                        }
                        float c = _dc[v] - ratio * _tmp[v];
                        if (c > bv) { bv = c; g2 = v; }
                    }
                }
                if (g2 >= 0)
                {
                    goal = g2;
                    res.Mode = "ucieczka";
                    usePrev = _prevAll;
                }
            }
        }
        if (goal < 0) return res;
        var path = new List<int> { goal };
        int guard = 0;
        while (path[^1] != pc && usePrev[path[^1]] >= 0 && guard++ < 4000) path.Add(usePrev[path[^1]]);
        path.Reverse();
        int next = path[Math.Min(3, path.Count - 1)];
        var (tx, tz) = Center(next);
        res.Ok = true;
        res.TX = tx; res.TZ = tz;
        res.PathLen = usePrev == _prev ? _ds[goal] : _tmp[goal];
        if (float.IsInfinity(res.PathLen)) res.PathLen = -1f;
        return res;
    }
}
#endif
