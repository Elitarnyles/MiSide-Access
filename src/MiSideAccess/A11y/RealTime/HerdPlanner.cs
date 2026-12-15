using System.Globalization;
using System.Text;

namespace MiSideAccess.A11y.RealTime;

public sealed class HerdGrid
{
    public float X0, Z0, Cell = 0.1f;
    public int NX, NZ;
    public byte[] Player;
    public byte[] Small;
    public float[] Dist;
    public float[] Clear;
    public float GoalX, GoalZ, GoalR;

    public int Idx(int ix, int iz) => iz * NX + ix;
    public bool In(int ix, int iz) => ix >= 0 && iz >= 0 && ix < NX && iz < NZ;
    public int IX(float x) => (int)MathF.Round((x - X0) / Cell);
    public int IZ(float z) => (int)MathF.Round((z - Z0) / Cell);
    public float CX(int ix) => X0 + ix * Cell;
    public float CZ(int iz) => Z0 + iz * Cell;

    public static HerdGrid Make(float x0, float z0, float maxX, float maxZ, float cell = 0.1f)
    {
        var g = new HerdGrid { X0 = x0, Z0 = z0, Cell = cell };
        g.NX = (int)MathF.Floor((maxX - x0) / cell) + 1;
        g.NZ = (int)MathF.Floor((maxZ - z0) / cell) + 1;
        g.Player = new byte[g.NX * g.NZ];
        g.Small = new byte[g.NX * g.NZ];
        return g;
    }

    public bool PlayerAt(float x, float z)
    {
        int ix = IX(x), iz = IZ(z);
        return In(ix, iz) && Player[Idx(ix, iz)] != 0;
    }

    public bool SmallAt(float x, float z)
    {
        int ix = IX(x), iz = IZ(z);
        return In(ix, iz) && Small[Idx(ix, iz)] != 0;
    }

    public float DistAt(float x, float z)
    {
        if (Dist == null) return float.PositiveInfinity;
        int ix = IX(x), iz = IZ(z);
        if (In(ix, iz) && Small[Idx(ix, iz)] != 0) return Dist[Idx(ix, iz)];
        float best = float.PositiveInfinity;
        for (int r = 1; r <= 3; r++)
        {
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r) continue;
                    int jx = ix + dx, jz = iz + dz;
                    if (!In(jx, jz) || Small[Idx(jx, jz)] == 0) continue;
                    float v = Dist[Idx(jx, jz)] + MathF.Sqrt(dx * dx + dz * dz) * Cell;
                    if (v < best) best = v;
                }
            if (!float.IsPositiveInfinity(best)) return best;
        }
        return best;
    }

    private static readonly (int dx, int dz, float c)[] N8 =
    {
        (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
        (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f),
    };

    public void ComputeDist(float goalX, float goalZ, float goalR)
    {
        GoalX = goalX; GoalZ = goalZ; GoalR = goalR;
        int n = NX * NZ;
        Clear = new float[n];
        var q = new Queue<int>();
        for (int i = 0; i < n; i++)
        {
            if (Small[i] == 0) { Clear[i] = 0f; q.Enqueue(i); }
            else Clear[i] = float.PositiveInfinity;
        }
        for (int iz = 0; iz < NZ; iz++)
            for (int ix = 0; ix < NX; ix++)
                if ((ix == 0 || iz == 0 || ix == NX - 1 || iz == NZ - 1) && Small[Idx(ix, iz)] != 0) { Clear[Idx(ix, iz)] = Cell; q.Enqueue(Idx(ix, iz)); }
        while (q.Count > 0)
        {
            int i = q.Dequeue();
            int ix = i % NX, iz = i / NX;
            foreach (var (dx, dz, c) in N8)
            {
                int jx = ix + dx, jz = iz + dz;
                if (!In(jx, jz)) continue;
                int j = Idx(jx, jz);
                float v = Clear[i] + c * Cell;
                if (v < Clear[j] && v <= 0.8f) { Clear[j] = v; q.Enqueue(j); }
            }
        }
        Dist = new float[n];
        for (int i = 0; i < n; i++) Dist[i] = float.PositiveInfinity;
        var pq = new PriorityQueue<int, float>();
        for (int iz = 0; iz < NZ; iz++)
            for (int ix = 0; ix < NX; ix++)
            {
                int i = Idx(ix, iz);
                if (Small[i] == 0) continue;
                float dx = CX(ix) - goalX, dz = CZ(iz) - goalZ;
                if (MathF.Sqrt(dx * dx + dz * dz) <= goalR) { Dist[i] = 0f; pq.Enqueue(i, 0f); }
            }
        while (pq.TryDequeue(out int i, out float d))
        {
            if (d > Dist[i]) continue;
            int ix = i % NX, iz = i / NX;
            foreach (var (dx, dz, c) in N8)
            {
                int jx = ix + dx, jz = iz + dz;
                if (!In(jx, jz)) continue;
                int j = Idx(jx, jz);
                if (Small[j] == 0) continue;
                if (dx != 0 && dz != 0 && (Small[Idx(ix + dx, iz)] == 0 || Small[Idx(ix, iz + dz)] == 0)) continue;
                float wall = Clear[j] < 0.45f ? (0.45f - Clear[j]) * 2.5f : 0f;
                float v = d + c * Cell * (1f + wall);
                if (v < Dist[j]) { Dist[j] = v; pq.Enqueue(j, v); }
            }
        }
    }

    public bool Downhill(float x, float z, float look, out float dirX, out float dirZ)
    {
        dirX = dirZ = 0f;
        if (Dist == null) return false;
        int ix = IX(x), iz = IZ(z);
        if (!In(ix, iz) || Small[Idx(ix, iz)] == 0 || float.IsPositiveInfinity(Dist[Idx(ix, iz)]))
        {
            int bx = -1, bz = -1; float bd = float.MaxValue;
            for (int dz = -4; dz <= 4; dz++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int jx = ix + dx, jz = iz + dz;
                    if (!In(jx, jz) || Small[Idx(jx, jz)] == 0 || float.IsPositiveInfinity(Dist[Idx(jx, jz)])) continue;
                    float dd = dx * dx + dz * dz;
                    if (dd < bd) { bd = dd; bx = jx; bz = jz; }
                }
            if (bx < 0) return false;
            ix = bx; iz = bz;
        }
        float walked = 0f;
        int cx = ix, cz = iz;
        int guard = 0;
        while (walked < look && guard++ < 200)
        {
            float cur = Dist[Idx(cx, cz)];
            if (cur <= 0f) break;
            int nx = -1, nz = -1; float nd = cur; float step = 0f;
            foreach (var (dx, dz, c) in N8)
            {
                int jx = cx + dx, jz = cz + dz;
                if (!In(jx, jz) || Small[Idx(jx, jz)] == 0) continue;
                float v = Dist[Idx(jx, jz)];
                if (v < nd) { nd = v; nx = jx; nz = jz; step = c * Cell; }
            }
            if (nx < 0) break;
            cx = nx; cz = nz; walked += step;
        }
        float tx = CX(cx) - x, tz = CZ(cz) - z;
        float len = MathF.Sqrt(tx * tx + tz * tz);
        if (len < 0.05f)
        {
            tx = GoalX - x; tz = GoalZ - z; len = MathF.Sqrt(tx * tx + tz * tz);
            if (len < 0.01f) return false;
        }
        dirX = tx / len; dirZ = tz / len;
        return true;
    }

    public string Serialize()
    {
        var sb = new StringBuilder();
        sb.Append(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3} {4}\n", X0, Z0, Cell, NX, NZ));
        for (int iz = 0; iz < NZ; iz++) { for (int ix = 0; ix < NX; ix++) sb.Append(Player[Idx(ix, iz)] != 0 ? '1' : '0'); sb.Append('\n'); }
        for (int iz = 0; iz < NZ; iz++) { for (int ix = 0; ix < NX; ix++) sb.Append(Small[Idx(ix, iz)] != 0 ? '1' : '0'); sb.Append('\n'); }
        return sb.ToString();
    }

    public static HerdGrid Parse(string text)
    {
        var lines = text.Replace("\r", string.Empty).Split('\n');
        var h = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var g = new HerdGrid
        {
            X0 = float.Parse(h[0], CultureInfo.InvariantCulture),
            Z0 = float.Parse(h[1], CultureInfo.InvariantCulture),
            Cell = float.Parse(h[2], CultureInfo.InvariantCulture),
            NX = int.Parse(h[3], CultureInfo.InvariantCulture),
            NZ = int.Parse(h[4], CultureInfo.InvariantCulture),
        };
        g.Player = new byte[g.NX * g.NZ];
        g.Small = new byte[g.NX * g.NZ];
        for (int iz = 0; iz < g.NZ; iz++)
            for (int ix = 0; ix < g.NX; ix++)
            {
                g.Player[g.Idx(ix, iz)] = (byte)(lines[1 + iz][ix] == '1' ? 1 : 0);
                g.Small[g.Idx(ix, iz)] = (byte)(lines[1 + g.NZ + iz][ix] == '1' ? 1 : 0);
            }
        return g;
    }
}

public struct HerdAgent
{
    public int Id;
    public float X, Z;
    public bool Busy;
}

public sealed class HerdPlanner
{
    public HerdGrid G;
    public float FleeR = 0.85f;
    public float Behind = 0.6f;
    public float Keep = 1.1f;

    public int TargetId = -1;
    public string Mode = "idle";
    public float AimX, AimZ;
    public bool Go;
    public string Note;
    public readonly List<(float X, float Z)> Path = new();

    private readonly Dictionary<int, float> _cool = new();
    private float _bestDist, _bestAt, _chosenAt = -99f, _pathAt = -99f;
    private float _planSX, _planSZ;
    private int _planTarget = -1;
    private int _pathIdx;
    private int _noPath;
    private float _angle;
    private string _lastMode;
    public int Switches { get; private set; }
    public int DeadPoints { get; private set; }

    public void Reset()
    {
        TargetId = -1; Mode = "idle"; Go = false; Path.Clear(); _cool.Clear(); _chosenAt = -99f; _pathAt = -99f;
        _planTarget = -1; _lastMode = null; Note = null; Switches = 0; DeadPoints = 0; _noPath = 0;
    }

    private static float Flat(float ax, float az, float bx, float bz) { float dx = ax - bx, dz = az - bz; return MathF.Sqrt(dx * dx + dz * dz); }

    private void Log(string s) { Note = Note == null ? s : Note + "; " + s; }

    private bool Cooled(int id, float now) => _cool.TryGetValue(id, out float until) && now < until;

    private float Cost(HerdAgent a, float px, float pz, float now)
    {
        float d = G.DistAt(a.X, a.Z);
        if (float.IsPositiveInfinity(d)) d = 50f;
        return d + 0.5f * Flat(px, pz, a.X, a.Z) + (Cooled(a.Id, now) ? 100f : 0f);
    }

    public void Step(float now, float px, float pz, List<HerdAgent> agents)
    {
        Go = false;
        if (G == null || agents == null || agents.Count == 0) { SetMode("idle"); TargetId = -1; return; }

        int curIdx = agents.FindIndex(a => a.Id == TargetId);
        if (curIdx < 0 || Cooled(TargetId, now) || now - _chosenAt > 4f)
        {
            int best = -1; float bc = float.MaxValue;
            for (int i = 0; i < agents.Count; i++)
            {
                float c = Cost(agents[i], px, pz, now);
                if (c < bc) { bc = c; best = i; }
            }
            bool switchOk = curIdx < 0 || Cooled(TargetId, now) || (best != curIdx && bc < Cost(agents[curIdx], px, pz, now) - 2.5f);
            if (switchOk && best >= 0 && agents[best].Id != TargetId)
            {
                TargetId = agents[best].Id;
                curIdx = best;
                _bestDist = G.DistAt(agents[best].X, agents[best].Z);
                _bestAt = now;
                _planTarget = -1;
                Switches++;
                Log(FormattableString.Invariant($"postać {TargetId}: odległość drogą do celu {_bestDist:F1} m"));
            }
            _chosenAt = now;
        }
        if (curIdx < 0) { SetMode("idle"); return; }
        var t = agents[curIdx];

        float dist = G.DistAt(t.X, t.Z);
        if (dist < _bestDist - 0.25f) { _bestDist = dist; _bestAt = now; }
        else if (now - _bestAt > 8f)
        {
            _cool[t.Id] = now + 10f;
            DeadPoints++;
            Log(FormattableString.Invariant($"postać {t.Id}: bez postępu 8 s (odległość {dist:F1} m); na chwilę inna"));
            TargetId = -1;
            SetMode("idle");
            return;
        }

        if (!G.Downhill(t.X, t.Z, 1.0f, out float dx, out float dz))
        {
            _cool[t.Id] = now + 5f;
            Log($"postać {t.Id}: poza siatką; na chwilę inna");
            TargetId = -1;
            return;
        }

        float ux = 0f, uz = 0f; bool found = false;
        foreach (float deg in new[] { 0f, 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f })
        {
            Rot(dx, dz, deg, out float rx, out float rz);
            float sx = t.X - rx * Behind, sz = t.Z - rz * Behind;
            if (!G.PlayerAt(sx, sz) || !FleeOk(t.X, t.Z, rx, rz)) continue;
            float after = G.DistAt(t.X + rx * 0.75f, t.Z + rz * 0.75f);
            if (!(after < dist - 0.2f) && dist > 0.3f) continue;
            ux = rx; uz = rz; found = true; _angle = deg; break;
        }
        if (!found)
        {
            float bestScore = float.MinValue;
            for (float deg = 0f; deg < 360f; deg += 30f)
            {
                Rot(dx, dz, deg, out float rx, out float rz);
                float sx = t.X - rx * Behind, sz = t.Z - rz * Behind;
                if (!G.PlayerAt(sx, sz) || !FleeOk(t.X, t.Z, rx, rz)) continue;
                float score = dist - G.DistAt(t.X + rx * 0.75f, t.Z + rz * 0.75f);
                if (score > bestScore) { bestScore = score; ux = rx; uz = rz; found = true; _angle = deg; }
            }
            if (!found)
                for (float deg = 0f; deg < 360f && !found; deg += 30f)
                {
                    float d2 = deg <= 180f ? deg : deg - 360f;
                    Rot(dx, dz, d2, out float rx, out float rz);
                    float sx = t.X - rx * Behind, sz = t.Z - rz * Behind;
                    if (!G.PlayerAt(sx, sz)) continue;
                    ux = rx; uz = rz; found = true; _angle = d2;
                }
            if (!found)
            {
                _cool[t.Id] = now + 6f;
                Log($"postać {t.Id}: nie da się stanąć obok; na chwilę inna");
                TargetId = -1;
                return;
            }
        }

        float spotX = t.X - ux * Behind, spotZ = t.Z - uz * Behind;
        float vx = px - t.X, vz = pz - t.Z;
        float vd = MathF.Sqrt(vx * vx + vz * vz);
        float cos = vd < 1e-3f ? 1f : (vx * -ux + vz * -uz) / vd;

        if (vd <= 1.3f && cos >= 0.866f)
        {
            SetMode("push");
            AimX = t.X - ux * 0.3f;
            AimZ = t.Z - uz * 0.3f;
            Go = vd > 0.35f || t.Busy;
            if (!G.PlayerAt(AimX, AimZ)) { AimX = spotX; AimZ = spotZ; }
            Path.Clear();
            return;
        }

        SetMode("position");
        bool replan = _planTarget != t.Id || Flat(spotX, spotZ, _planSX, _planSZ) > 0.35f || now - _pathAt > 1.0f
                      || (Path.Count == 0 && now - _pathAt > 0.3f);
        if (replan)
        {
            _planTarget = t.Id; _planSX = spotX; _planSZ = spotZ; _pathAt = now;
            bool ok = PlanPath(px, pz, spotX, spotZ, t, ux, uz, agents, Keep) || PlanPath(px, pz, spotX, spotZ, t, ux, uz, agents, FleeR + 0.05f);
            if (!ok)
            {
                Path.Clear();
                _noPath++;
                if (_noPath == 1 || _noPath % 10 == 0)
                    Log(FormattableString.Invariant($"postać {t.Id}: brak drogi za nią (gracz {px:F2};{pz:F2}, postać {t.X:F2};{t.Z:F2}, miejsce {spotX:F2};{spotZ:F2}, prób {_noPath})"));
                if (_noPath >= 12) { _cool[t.Id] = now + 6f; TargetId = -1; _noPath = 0; return; }
            }
            else { _noPath = 0; _pathIdx = 0; }
        }
        if (Path.Count == 0)
        {
            if (vd < Keep)
            {
                AimX = px + (vx / Math.Max(vd, 1e-3f)) * 0.5f; AimZ = pz + (vz / Math.Max(vd, 1e-3f)) * 0.5f;
                Go = G.PlayerAt(AimX, AimZ);
            }
            return;
        }
        while (_pathIdx < Path.Count - 1 && Flat(px, pz, Path[_pathIdx].X, Path[_pathIdx].Z) < 0.25f) _pathIdx++;
        var p = Path[Math.Min(_pathIdx, Path.Count - 1)];
        if (Flat(px, pz, spotX, spotZ) < 0.15f) { Go = false; return; }
        AimX = p.X; AimZ = p.Z;
        Go = true;
    }

    private void SetMode(string m)
    {
        Mode = m;
        if (m != _lastMode) { _lastMode = m; }
    }

    private static void Rot(float x, float z, float deg, out float rx, out float rz)
    {
        float a = deg * MathF.PI / 180f;
        float c = MathF.Cos(a), s = MathF.Sin(a);
        rx = x * c - z * s;
        rz = x * s + z * c;
    }

    private bool FleeOk(float x, float z, float ux, float uz)
    {
        for (float s = 0.1f; s <= 1.151f; s += 0.1f)
            if (!G.SmallAt(x + ux * s, z + uz * s)) return false;
        return true;
    }

    private bool PlanPath(float px, float pz, float gx, float gz, HerdAgent t, float ux, float uz, List<HerdAgent> agents, float keep)
    {
        Path.Clear();
        int sx = G.IX(px), sz = G.IZ(pz), tx = G.IX(gx), tz = G.IZ(gz);
        if (!G.In(sx, sz) || !G.In(tx, tz)) return false;
        if (G.Player[G.Idx(sx, sz)] == 0 && !Nearest(ref sx, ref sz)) return false;
        if (G.Player[G.Idx(tx, tz)] == 0 && !Nearest(ref tx, ref tz)) return false;
        int n = G.NX * G.NZ;
        var gsc = new Dictionary<int, float>();
        var par = new Dictionary<int, int>();
        var closed = new HashSet<int>();
        var open = new PriorityQueue<int, float>();
        int s0 = G.Idx(sx, sz), goal = G.Idx(tx, tz);
        gsc[s0] = 0f;
        open.Enqueue(s0, 0f);
        float cos35 = 0.819f;
        int expanded = 0;
        while (open.TryDequeue(out int cur, out _))
        {
            if (!closed.Add(cur)) continue;
            if (cur == goal) break;
            if (++expanded > 8000) break;
            int cx = cur % G.NX, cz = cur / G.NX;
            float gc = gsc[cur];
            for (int k = 0; k < 8; k++)
            {
                int ddx = k switch { 0 => 1, 1 => -1, 4 or 5 => 1, 6 or 7 => -1, _ => 0 };
                int ddz = k switch { 2 => 1, 3 => -1, 4 or 6 => 1, 5 or 7 => -1, _ => 0 };
                int jx = cx + ddx, jz = cz + ddz;
                if (!G.In(jx, jz)) continue;
                int j = G.Idx(jx, jz);
                if (G.Player[j] == 0 || closed.Contains(j)) continue;
                if (ddx != 0 && ddz != 0 && (G.Player[G.Idx(cx + ddx, cz)] == 0 || G.Player[G.Idx(cx, cz + ddz)] == 0)) continue;
                float wx = G.CX(jx), wz = G.CZ(jz);
                float ox = wx - t.X, oz = wz - t.Z;
                float od = MathF.Sqrt(ox * ox + oz * oz);
                bool startInside = Flat(px, pz, t.X, t.Z) < keep;
                if (od < keep && !(startInside && od > Flat(G.CX(cx), G.CZ(cz), t.X, t.Z)))
                {
                    float cs = od < 1e-3f ? 1f : (ox * -ux + oz * -uz) / od;
                    if (cs < cos35 || od < 0.45f) continue;
                }
                float step = (ddx != 0 && ddz != 0 ? 1.4142f : 1f) * G.Cell;
                float pen = 0f;
                foreach (var a in agents)
                {
                    if (a.Id == t.Id) continue;
                    if (Flat(wx, wz, a.X, a.Z) < 0.95f) { pen += 0.3f; }
                }
                float ng = gc + step + pen * G.Cell;
                if (gsc.TryGetValue(j, out float old) && old <= ng) continue;
                gsc[j] = ng;
                par[j] = cur;
                open.Enqueue(j, ng + Flat(wx, wz, G.CX(tx), G.CZ(tz)));
            }
        }
        if (!par.ContainsKey(goal) && goal != s0) return false;
        var cells = new List<int>();
        int c2 = goal;
        int guard = 0;
        while (guard++ < n)
        {
            cells.Add(c2);
            if (c2 == s0 || !par.TryGetValue(c2, out int pp)) break;
            c2 = pp;
        }
        cells.Reverse();
        for (int i = 0; i < cells.Count; i++)
            if (i % 3 == 2 || i == cells.Count - 1)
                Path.Add((G.CX(cells[i] % G.NX), G.CZ(cells[i] / G.NX)));
        if (Path.Count == 0) Path.Add((gx, gz));
        return true;
    }

    private bool Nearest(ref int ix, ref int iz)
    {
        for (int r = 1; r <= 5; r++)
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r) continue;
                    int jx = ix + dx, jz = iz + dz;
                    if (G.In(jx, jz) && G.Player[G.Idx(jx, jz)] != 0) { ix = jx; iz = jz; return true; }
                }
        return false;
    }

    public string ModeNote => FormattableString.Invariant($"tryb {Mode}, postać {TargetId}, kąt {_angle:F0}");
}
