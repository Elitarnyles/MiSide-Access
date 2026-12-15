#if FULL
namespace MiSideAccess.A11y.RealTime;

public sealed class EscapeTrack
{
    public float Step, Cycle, Dx, Dz;
    public float[] X, Z, Yaw;
    public float Box = 3f;

    public (float X, float Z, float Yaw) At(float local)
    {
        if (local < 0f) local = 0f;
        float f = local / Step;
        int a = (int)Math.Floor(f);
        float w = f - a;
        if (a < 0) { a = 0; w = 0f; }
        if (a >= X.Length - 1) return (X[^1], Z[^1], Yaw[^1]);
        float ya = Yaw[a], yb = Yaw[a + 1];
        float dy = yb - ya;
        while (dy > 180f) dy -= 360f;
        while (dy < -180f) dy += 360f;
        return (X[a] + (X[a + 1] - X[a]) * w, Z[a] + (Z[a + 1] - Z[a]) * w, ya + dy * w);
    }

    public GuideBox BoxAt(float local, float rootX, float rootZ)
    {
        var (x, z, yaw) = At(local);
        return GuideBox.Make(x + rootX, z + rootZ, yaw, Box, Box);
    }
}

public struct EscapeCreature
{
    public float Local, Timer, Pause, RootX, RootZ;

    public static EscapeCreature Fresh(EscapeTrack tr, float rootX, float rootZ) => new() { Local = 0f, Timer = tr.Cycle, Pause = 0f, RootX = rootX, RootZ = rootZ };

    public (float Local, int K) At(float t, float cycle)
    {
        if (t < 0f) t = 0f;
        if (t < Timer) return (Math.Min(cycle, Local + Math.Max(0f, t - Pause)), 0);
        float m = t - Timer;
        int extra = (int)Math.Floor(m / cycle);
        return (m - extra * cycle, 1 + extra);
    }

    public GuideBox BoxAt(EscapeTrack tr, float t)
    {
        var (local, k) = At(t, tr.Cycle);
        return tr.BoxAt(local, RootX + k * tr.Dx, RootZ + k * tr.Dz);
    }

    public override string ToString() => FormattableString.Invariant($"oś {Local:F2} s, do końca cyklu {Timer:F2} s, przestój {Pause:F2} s, korzeń {RootX:F2};{RootZ:F2}");
}

public sealed class EscapeForecast : IGuideForecast
{
    private readonly EscapeTrack _t;
    private readonly EscapeCreature _c;
    private readonly int _n;

    public EscapeForecast(EscapeTrack track, EscapeCreature creature, float horizon)
    {
        _t = track;
        _c = creature;
        _n = (int)(horizon / track.Step) + 1;
    }

    public float Step => _t.Step;
    public int Samples => _n;
    public EscapeCreature Creature => _c;

    public int ZonesAt(int sample, GuideBox[] buffer)
    {
        buffer[0] = _c.BoxAt(_t, sample * _t.Step);
        return 1;
    }
}

public sealed class EscapeLayout
{
    public float Dx, Dz;
    public float MinX, MaxX, MinZ, MaxZ;
    public float DoorX0, DoorX1, DoorZ0, DoorZ1, DoorReach = 0.85f;
    public float DoorMaxZ = -18.4f;
    public float ArriveX, ArriveZ;
    public float DoorTime = 2.633f, ClickLatency = 0.35f;
    public float WindowX0, WindowX1, WindowZ0, WindowZ1, WindowReach = 0.85f;
    public float StartX, StartZ, RestartX, RestartZ;
    public float WindowCompanionX = float.NaN, WindowCompanionZ = float.NaN;
    public float Deadline = 44f, Horizon = 46f;

    public static float RectDist(float px, float pz, float x0, float x1, float z0, float z1)
    {
        float dx = Math.Max(Math.Max(x0 - px, 0f), px - x1), dz = Math.Max(Math.Max(z0 - pz, 0f), pz - z1);
        return (float)Math.Sqrt(dx * dx + dz * dz);
    }
}

public sealed class EscapeGraph
{
    public GuideGraph G;
    public byte[] Flags;
    public int PerCopy;
    public int WindowCopy;
    public int ArriveNode = -1;
    public readonly HashSet<int> DoorNodes = new();
    public int Goals;
    public float PlanSpeed;
    public bool[] BaseOff;

    public int CopyOf(int node) => node / Math.Max(1, PerCopy);

    public bool IsDoorEdge(int a, int b) => b == ArriveNode && DoorNodes.Contains(a);

    public static EscapeGraph Build(IReadOnlyList<float> xs, IReadOnlyList<float> ys, IReadOnlyList<float> zs, IReadOnlyList<(int A, int B)> edges,
        EscapeLayout lay, int windowCopy, float planSpeed, float spacing)
    {
        int n1 = xs.Count;
        int n = n1 * 2;
        var eg = new EscapeGraph { PerCopy = n1, WindowCopy = windowCopy, PlanSpeed = planSpeed };
        var g = new GuideGraph { Count = n, X = new float[n], Y = new float[n], Z = new float[n], AdjStart = new int[n + 1], Spacing = spacing, NodeOff = new bool[n] };
        for (int c = 0; c < 2; c++)
            for (int i = 0; i < n1; i++)
            {
                g.X[c * n1 + i] = xs[i] + c * lay.Dx;
                g.Y[c * n1 + i] = ys[i];
                g.Z[c * n1 + i] = zs[i] + c * lay.Dz;
            }
        var adj = new List<(int To, float Len)>[n];
        for (int i = 0; i < n; i++) adj[i] = new List<(int, float)>(8);
        foreach (var (a, b) in edges)
        {
            if (a < 0 || b < 0 || a >= n1 || b >= n1 || a == b) continue;
            float dx = xs[a] - xs[b], dz = zs[a] - zs[b], dy = ys[a] - ys[b];
            float len = (float)Math.Sqrt(dx * dx + dz * dz + dy * dy);
            for (int c = 0; c < 2; c++)
            {
                adj[c * n1 + a].Add((c * n1 + b, len));
                adj[c * n1 + b].Add((c * n1 + a, len));
            }
        }
        if (!float.IsNaN(lay.WindowCompanionX))
        {
            float cx = lay.WindowCompanionX + windowCopy * lay.Dx, cz = lay.WindowCompanionZ + windowCopy * lay.Dz;
            for (int i = windowCopy * n1; i < (windowCopy + 1) * n1; i++)
                if (Hyp(g.X[i] - cx, g.Z[i] - cz) < 0.5f) g.NodeOff[i] = true;
        }
        eg.BaseOff = (bool[])g.NodeOff.Clone();
        if (windowCopy == 1)
        {
            float bd = float.MaxValue;
            for (int i = n1; i < n; i++)
            {
                if (g.NodeOff[i]) continue;
                float d = Hyp(g.X[i] - (lay.ArriveX + lay.Dx), g.Z[i] - (lay.ArriveZ + lay.Dz));
                if (d < bd) { bd = d; eg.ArriveNode = i; }
            }
            for (int i = 0; i < n1; i++)
                if (EscapeLayout.RectDist(g.X[i], g.Z[i], lay.DoorX0, lay.DoorX1, lay.DoorZ0, lay.DoorZ1) <= lay.DoorReach && g.Z[i] < lay.DoorMaxZ)
                    eg.DoorNodes.Add(i);
        }
        var flags = new byte[n];
        float wx = windowCopy * lay.Dx, wz = windowCopy * lay.Dz;
        for (int i = windowCopy * n1; i < (windowCopy + 1) * n1; i++)
            if (!g.NodeOff[i] && EscapeLayout.RectDist(g.X[i] - wx, g.Z[i] - wz, lay.WindowX0, lay.WindowX1, lay.WindowZ0, lay.WindowZ1) <= lay.WindowReach)
            {
                flags[i] |= GuideFlag.Exit;
                eg.Goals++;
            }
        var to = new List<int>(n * 8);
        var len2 = new List<float>(n * 8);
        for (int i = 0; i < n; i++)
        {
            g.AdjStart[i] = to.Count;
            foreach (var (t, l) in adj[i]) { to.Add(t); len2.Add(l); }
            if (eg.ArriveNode >= 0 && eg.DoorNodes.Contains(i)) { to.Add(eg.ArriveNode); len2.Add(planSpeed * (lay.ClickLatency + lay.DoorTime)); }
        }
        g.AdjStart[n] = to.Count;
        g.AdjTo = to.ToArray();
        g.AdjLen = len2.ToArray();
        g.AdjBlocked = new bool[g.AdjTo.Length];
        eg.G = g;
        eg.Flags = flags;
        return eg;
    }

    public void SetPlanSpeed(EscapeLayout lay, float planSpeed)
    {
        PlanSpeed = planSpeed;
        if (ArriveNode < 0) return;
        for (int i = 0; i < G.Count; i++)
            for (int e = G.AdjStart[i]; e < G.AdjStart[i + 1]; e++)
                if (G.AdjTo[e] == ArriveNode && DoorNodes.Contains(i)) G.AdjLen[e] = planSpeed * (lay.ClickLatency + lay.DoorTime);
    }

    public int Nearest(float x, float z, float maxDist, int copy = -1)
    {
        int best = -1;
        float bd = maxDist * maxDist;
        int from = copy < 0 ? 0 : copy * PerCopy, to = copy < 0 ? G.Count : (copy + 1) * PerCopy;
        for (int i = from; i < to; i++)
        {
            if (G.NodeOff != null && G.NodeOff[i]) continue;
            float dx = G.X[i] - x, dz = G.Z[i] - z;
            float d = dx * dx + dz * dz;
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    private static float Hyp(float a, float b) => (float)Math.Sqrt(a * a + b * b);
}

public static class EscapePlanner
{
    public static readonly float[] Margins = { 0.5f, 0.38f, 0.26f, 0.16f, 0.08f, 0.03f };

    public const float BodyRadius = 0.3f;

    public static GuideClearance Clearance(EscapeGraph eg, EscapeForecast f) => GuideClearance.Build(eg.G, f, null, BodyRadius);

    public static GuidePlan Plan(EscapeGraph eg, GuideClearance c, int start, float t0, float planSpeed, float deadline, bool[] off, out string note)
    {
        note = null;
        var g = eg.G;
        if (off != null)
        {
            var merged = (bool[])eg.BaseOff.Clone();
            for (int i = 0; i < merged.Length && i < off.Length; i++) if (off[i] && i != start) merged[i] = true;
            g = new GuideGraph { Count = g.Count, X = g.X, Y = g.Y, Z = g.Z, AdjStart = g.AdjStart, AdjTo = g.AdjTo, AdjLen = g.AdjLen, AdjBlocked = g.AdjBlocked, NodeOff = merged, Spacing = g.Spacing };
        }
        {
            var m = new GuideMission
            {
                T0 = t0,
                Start = start,
                Phase = GuidePhase.Exit,
                Posture = 0,
                Margin = Margins[0],
                Inflate = 0.19f,
                SpeedStand = planSpeed,
                SpeedCrouch = planSpeed,
                Switch1 = 1e6f,
                Switch2 = 1e6f,
                StandFrom = 1e6f,
                Deadline = deadline,
                Flags = eg.Flags,
                MaxSkips = 0,
            };
            return GuidePlanner.SearchBest(g, c, m, Margins, out note);
        }
    }

    public static string Describe(EscapeGraph eg, GuidePlan p)
    {
        if (p == null || !p.Ok) return p?.Why ?? "brak planu";
        var sb = new System.Text.StringBuilder();
        var g = eg.G;
        for (int i = 0; i < p.Steps.Count; i++)
        {
            var st = p.Steps[i];
            bool door = i + 1 < p.Steps.Count && eg.IsDoorEdge(st.Node, p.Steps[i + 1].Node);
            if (i % 8 != 0 && !door && i != p.Steps.Count - 1) continue;
            sb.Append(FormattableString.Invariant($" [{st.Arrive:F1}-{st.Depart:F1} {g.X[st.Node]:F1};{g.Z[st.Node]:F1}{(door ? " drzwi" : string.Empty)}]"));
            if (sb.Length > 600) { sb.Append(" …"); break; }
        }
        return FormattableString.Invariant($"zapas {p.Margin:F2} m, okno o {p.EndTime:F2} s, kroków {p.Steps.Count}, {p.Ms:F0} ms;{sb}");
    }
}
#endif
