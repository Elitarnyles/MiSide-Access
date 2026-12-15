namespace MiSideAccess.A11y.RealTime;

public struct GuideBox
{
    public float Cx, Cz, Hx, Hz, Cos, Sin;

    public static GuideBox Make(float cx, float cz, float yawDeg, float sizeX, float sizeZ)
    {
        double a = yawDeg * Math.PI / 180.0;
        return new GuideBox { Cx = cx, Cz = cz, Hx = Math.Abs(sizeX) * 0.5f, Hz = Math.Abs(sizeZ) * 0.5f, Cos = (float)Math.Cos(a), Sin = (float)Math.Sin(a) };
    }

    private void Local(float px, float pz, out float lx, out float lz)
    {
        float dx = px - Cx, dz = pz - Cz;
        lx = dx * Cos - dz * Sin;
        lz = dx * Sin + dz * Cos;
    }

    public float Distance(float px, float pz)
    {
        Local(px, pz, out float lx, out float lz);
        float ox = Math.Max(Math.Abs(lx) - Hx, 0f), oz = Math.Max(Math.Abs(lz) - Hz, 0f);
        return (float)Math.Sqrt(ox * ox + oz * oz);
    }

    public bool Contains(float px, float pz, float inset)
    {
        Local(px, pz, out float lx, out float lz);
        return Math.Abs(lx) <= Hx - inset && Math.Abs(lz) <= Hz - inset;
    }

    public override string ToString() => FormattableString.Invariant($"{Cx:F2};{Cz:F2} {Hx * 2:F2}x{Hz * 2:F2} kurs {Math.Atan2(Sin, Cos) * 180 / Math.PI:F0}");
}

public interface IGuideForecast
{
    float Step { get; }
    int Samples { get; }
    int ZonesAt(int sample, GuideBox[] buffer);
}

public sealed class GuideGraph
{
    public int Count;
    public float[] X, Y, Z;
    public int[] AdjStart, AdjTo;
    public float[] AdjLen;
    public bool[] AdjBlocked;
    public bool[] NodeOff;
    public float Spacing;

    public int Nearest(float x, float y, float z, float maxDist, float maxDy = 0.9f)
    {
        int best = -1;
        float bd = maxDist * maxDist;
        for (int i = 0; i < Count; i++)
        {
            if (NodeOff != null && NodeOff[i]) continue;
            if (Math.Abs(Y[i] - y) > maxDy) continue;
            float dx = X[i] - x, dz = Z[i] - z;
            float d = dx * dx + dz * dz;
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }
}

public sealed class GuideClearance
{
    public const float Unit = 0.02f;
    public readonly int Nodes, Samples;
    public readonly float Step;
    private readonly byte[] _c;

    private GuideClearance(int nodes, int samples, float step)
    {
        Nodes = nodes; Samples = samples; Step = step;
        _c = new byte[nodes * samples];
    }

    public float At(int node, int sample) => _c[node * Samples + sample] * Unit;

    public float AtTime(int node, float t)
    {
        int s = (int)Math.Floor(t / Step);
        if (s < 0) s = 0;
        if (s >= Samples - 1) return At(node, Samples - 1);
        return Math.Min(At(node, s), At(node, s + 1));
    }

    public static GuideClearance Build(GuideGraph g, IGuideForecast f, GuideBox[] statics, float bodyRadius)
    {
        var c = new GuideClearance(g.Count, f.Samples, f.Step);
        var buf = new GuideBox[64];
        for (int s = 0; s < f.Samples; s++)
        {
            int n = f.ZonesAt(s, buf);
            for (int i = 0; i < g.Count; i++)
            {
                float best = 5.1f;
                float px = g.X[i], pz = g.Z[i];
                for (int k = 0; k < n; k++) { float d = buf[k].Distance(px, pz); if (d < best) best = d; }
                if (statics != null) foreach (var b in statics) { float d = b.Distance(px, pz); if (d < best) best = d; }
                float v = (best - bodyRadius) / Unit;
                c._c[i * c.Samples + s] = (byte)(v <= 0f ? 0 : v >= 255f ? 255 : (int)v);
            }
        }
        return c;
    }
}

public static class GuidePhase
{
    public const int Go1 = 0, Wait1 = 1, Go2 = 2, Wait2 = 3, Go3 = 4, Exit = 5, Count = 6;

    public static string Name(int p) => p switch
    {
        Go1 => "do kryjówki 1",
        Wait1 => "w kryjówce 1",
        Go2 => "do kryjówki 2",
        Wait2 => "w kryjówce 2",
        Go3 => "do kryjówki 3",
        Exit => "do wyjścia",
        _ => "?",
    };
}

public static class GuideFlag
{
    public const byte Hide1 = 1, Hide2 = 2, Hide3 = 4, Exit = 8, Sit = 16, Stand = 32, Wait1 = 64, Wait2 = 128;
}

public sealed class GuideMission
{
    public float T0;
    public int Start;
    public int Phase;
    public int Posture;
    public float FreeUntil = -1f;
    public float FreeFrom = float.NegativeInfinity;
    public bool[] NeverFree;
    public float StartGrace = 0.25f;
    public float Margin = 0.4f;
    public float[] MarginProfile;
    public float Inflate = 0.18f;
    public float SpeedStand = 1.5f, SpeedCrouch = 1.0f;
    public float Switch1 = 15f, Switch2 = 41.83f, StandFrom = 33.28f, Deadline = 67f;
    public byte[] Flags;
    public int MaxSkips = 2;
}

public struct GuideStep
{
    public int Node;
    public float Arrive, Depart;
    public int Phase, Posture;
}

public sealed class GuidePlan
{
    public bool Ok;
    public readonly List<GuideStep> Steps = new();
    public int Skips;
    public float Margin;
    public int Expanded;
    public double Ms;
    public string Why;
    public float EndTime => Steps.Count == 0 ? 0f : Steps[^1].Arrive;
}

public static class GuidePlanner
{
    private struct Ivl { public float A, B; }

    public static GuidePlan Search(GuideGraph g, GuideClearance c, GuideMission m)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var plan = new GuidePlan { Margin = m.Margin };
        if (m.Start < 0 || m.Start >= g.Count) { plan.Why = "brak węzła startu"; return plan; }

        float step = c.Step;
        int s0 = Math.Max(0, (int)Math.Floor(m.T0 / step));
        int sEnd = Math.Min(c.Samples - 1, (int)Math.Ceiling((m.Deadline + 0.5f) / step));
        float need = m.Margin + m.Inflate;
        int needU = (int)Math.Ceiling(need / GuideClearance.Unit);
        int[] needAt = null;
        if (m.MarginProfile != null)
        {
            needAt = new int[c.Samples];
            for (int s = 0; s < c.Samples; s++)
                needAt[s] = (int)Math.Ceiling(((s < m.MarginProfile.Length ? m.MarginProfile[s] : m.Margin) + m.Inflate) / GuideClearance.Unit);
        }

        var ivlOff = new int[g.Count + 1];
        var ivls = new List<Ivl>(g.Count * 4);
        for (int n = 0; n < g.Count; n++)
        {
            ivlOff[n] = ivls.Count;
            bool inside = false;
            float a = 0f;
            for (int s = s0; s <= sEnd; s++)
            {
                float ts = s * step;
                bool free = ts >= m.FreeFrom && ts < m.FreeUntil && (m.NeverFree == null || !m.NeverFree[n]);
                bool safe = free || (n == m.Start && ts < m.T0 + m.StartGrace) || c.At(n, s) * (1f / GuideClearance.Unit) >= (needAt != null ? needAt[s] : needU);
                if (safe && !inside) { inside = true; a = s == s0 ? m.T0 : ts; }
                else if (!safe && inside)
                {
                    inside = false;
                    float b = (s - 1) * step;
                    if (b >= a) ivls.Add(new Ivl { A = a, B = b });
                }
            }
            if (inside) ivls.Add(new Ivl { A = a, B = float.MaxValue });
        }
        ivlOff[g.Count] = ivls.Count;

        int startIvl = -1;
        for (int k = ivlOff[m.Start]; k < ivlOff[m.Start + 1]; k++)
            if (ivls[k].A <= m.T0 + 1e-4f && ivls[k].B >= m.T0) { startIvl = k; break; }
        if (startIvl < 0) { plan.Why = "węzeł startu nie jest bezpieczny"; plan.Ms = sw.Elapsed.TotalMilliseconds; return plan; }

        int total = ivls.Count * GuidePhase.Count * 3;
        var best = new float[total];
        var skipsOf = new int[total];
        var parent = new int[total];
        var departOf = new float[total];
        var closed = new bool[total];
        for (int i = 0; i < total; i++) { best[i] = float.MaxValue; parent[i] = -1; }
        int NodeOfIvl(int k)
        {
            int lo = 0, hi = g.Count - 1;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;
                if (ivlOff[mid] <= k) lo = mid; else hi = mid - 1;
            }
            return lo;
        }
        static int Sid(int k, int p, int q) => (k * GuidePhase.Count + p) * 3 + q;

        var open = new PriorityQueue<int, double>();
        int phase0 = m.Phase;
        if (phase0 == GuidePhase.Wait1 && (m.Flags[m.Start] & GuideFlag.Wait1) == 0) phase0 = GuidePhase.Go1;
        if (phase0 == GuidePhase.Wait2 && (m.Flags[m.Start] & GuideFlag.Wait2) == 0) phase0 = GuidePhase.Go2;
        int startPhase = Advance(m, phase0, m.Start, m.T0, out int startSkip);
        int startPost = PostureAfter(m, m.Posture, m.Start, m.T0);
        int sid0 = Sid(startIvl, startPhase, startPost);
        best[sid0] = m.T0;
        skipsOf[sid0] = startSkip;
        departOf[sid0] = m.T0;
        open.Enqueue(sid0, startSkip * 1e5 + m.T0);

        int goal = -1;
        int expanded = 0;
        var flags = m.Flags;

        void Push(int sid, float t, int skips, int from, float depart)
        {
            if (skips > m.MaxSkips) return;
            double key = skips * 1e5 + t;
            double cur = best[sid] == float.MaxValue ? double.MaxValue : skipsOf[sid] * 1e5 + best[sid];
            if (key >= cur) return;
            best[sid] = t;
            skipsOf[sid] = skips;
            parent[sid] = from;
            departOf[sid] = depart;
            open.Enqueue(sid, key);
        }

        while (open.TryDequeue(out int sid, out double key))
        {
            if (closed[sid]) continue;
            closed[sid] = true;
            expanded++;
            int q = sid % 3;
            int p = sid / 3 % GuidePhase.Count;
            int k = sid / 3 / GuidePhase.Count;
            int n = NodeOfIvl(k);
            float t = best[sid];
            int sk = skipsOf[sid];
            var iv = ivls[k];

            if (p == GuidePhase.Exit && (flags[n] & GuideFlag.Exit) != 0) { goal = sid; break; }

            if (p == GuidePhase.Wait1 || p == GuidePhase.Go1)
            {
                float tw = Math.Max(t, m.Switch1);
                if (tw <= iv.B && tw <= m.Deadline)
                {
                    int np = Advance(m, GuidePhase.Go2, n, tw, out int add);
                    Push(Sid(k, np, q), tw, sk + add + (p == GuidePhase.Go1 ? 1 : 0), sid, tw);
                }
            }
            else if (p == GuidePhase.Wait2 || p == GuidePhase.Go2)
            {
                float tw = Math.Max(t, m.Switch2);
                if (tw <= iv.B && tw <= m.Deadline)
                {
                    int np = Advance(m, GuidePhase.Go3, n, tw, out int add);
                    Push(Sid(k, np, q), tw, sk + add + (p == GuidePhase.Go2 ? 1 : 0), sid, tw);
                }
            }
            if (q == 1 && (flags[n] & GuideFlag.Stand) != 0)
            {
                float tw = Math.Max(t, m.StandFrom);
                if (tw <= iv.B && tw <= m.Deadline) Push(Sid(k, p, 2), tw, sk, sid, tw);
            }

            float speed = q == 1 ? m.SpeedCrouch : m.SpeedStand;
            for (int e = g.AdjStart[n]; e < g.AdjStart[n + 1]; e++)
            {
                if (g.AdjBlocked != null && g.AdjBlocked[e]) continue;
                int v = g.AdjTo[e];
                if (g.NodeOff != null && g.NodeOff[v]) continue;
                float tau = g.AdjLen[e] / speed;
                for (int kv = ivlOff[v]; kv < ivlOff[v + 1]; kv++)
                {
                    var jv = ivls[kv];
                    if (jv.A > iv.B) break;
                    float tdep = Math.Max(t, jv.A);
                    float latest = Math.Min(iv.B, jv.B) - tau;
                    if (tdep > latest) continue;
                    float tarr = tdep + tau;
                    if (tarr > m.Deadline) continue;
                    if (p == GuidePhase.Wait1 && tarr < m.Switch1 && (flags[v] & GuideFlag.Wait1) == 0) continue;
                    if (p == GuidePhase.Wait2 && tarr < m.Switch2 && (flags[v] & GuideFlag.Wait2) == 0) continue;
                    int np = Advance(m, p, v, tarr, out int add);
                    int nq = PostureAfter(m, q, v, tarr);
                    Push(Sid(kv, np, nq), tarr, sk + add, sid, tdep);
                }
            }
        }

        plan.Expanded = expanded;
        if (goal < 0) { plan.Why = "brak drogi"; plan.Ms = sw.Elapsed.TotalMilliseconds; return plan; }

        var chain = new List<int>();
        for (int s = goal; s >= 0; s = parent[s]) chain.Add(s);
        chain.Reverse();
        for (int i = 0; i < chain.Count; i++)
        {
            int s = chain[i];
            int k = s / 3 / GuidePhase.Count;
            int n = NodeOfIvl(k);
            var st = new GuideStep { Node = n, Arrive = best[s], Depart = i + 1 < chain.Count ? departOf[chain[i + 1]] : best[s], Phase = s / 3 % GuidePhase.Count, Posture = s % 3 };
            if (plan.Steps.Count > 0 && plan.Steps[^1].Node == n && plan.Steps[^1].Phase == st.Phase && plan.Steps[^1].Posture == st.Posture)
            {
                var last = plan.Steps[^1];
                last.Depart = st.Depart;
                plan.Steps[^1] = last;
            }
            else plan.Steps.Add(st);
        }
        plan.Ok = true;
        plan.Skips = skipsOf[goal];
        plan.Ms = sw.Elapsed.TotalMilliseconds;
        return plan;
    }

    public static GuidePlan SearchBest(GuideGraph g, GuideClearance c, GuideMission m, float[] levels, out string profileNote)
    {
        profileNote = null;
        GuidePlan best = null;
        float floorMargin = -1f;
        foreach (float lv in levels)
        {
            m.Margin = lv; m.MarginProfile = null;
            var p = Search(g, c, m);
            if (p.Ok) { best = p; floorMargin = lv; break; }
        }
        if (best == null || floorMargin >= levels[0]) return best;
        var prof = new float[c.Samples];
        for (int i = 0; i < prof.Length; i++) prof[i] = floorMargin;
        float step = c.Step;
        int s0 = Math.Max(0, (int)Math.Floor(m.T0 / step));
        int sEnd = Math.Min(c.Samples - 1, (int)Math.Ceiling(m.Deadline / step));
        int win = (int)Math.Round(2f / step);
        var raised = new List<string>();
        for (int a = s0; a <= sEnd; a += win)
        {
            int b = Math.Min(sEnd, a + win - 1);
            foreach (float lv in levels)
            {
                if (lv <= floorMargin) break;
                var trial = (float[])prof.Clone();
                for (int i = a; i <= b; i++) trial[i] = lv;
                m.MarginProfile = trial;
                var p = Search(g, c, m);
                if (p.Ok) { prof = trial; best = p; break; }
            }
        }
        m.MarginProfile = prof;
        var sb = new System.Text.StringBuilder();
        int run = -1;
        for (int i = s0; i <= sEnd + 1; i++)
        {
            bool low = i <= sEnd && prof[i] < levels[0] - 1e-4f;
            if (low && run < 0) run = i;
            if (!low && run >= 0) { sb.Append(FormattableString.Invariant($"{(sb.Length > 0 ? ", " : string.Empty)}{run * step:F0}-{(i - 1) * step:F0} s: {prof[run]:F2}")); run = -1; }
        }
        profileNote = sb.Length > 0 ? "zapas mniejszy niż " + levels[0].ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " m tylko w chwilach " + sb : null;
        best.Margin = floorMargin;
        return best;
    }

    public static int Advance(GuideMission m, int p, int v, float t, out int skips)
    {
        skips = 0;
        byte f = m.Flags[v];
        for (int guard = 0; guard < 8; guard++)
        {
            switch (p)
            {
                case GuidePhase.Go1:
                    if ((f & GuideFlag.Hide1) != 0 && t < m.Switch1) { p = GuidePhase.Wait1; continue; }
                    if (t >= m.Switch1) { p = GuidePhase.Go2; skips++; continue; }
                    return p;
                case GuidePhase.Wait1:
                    if (t >= m.Switch1) { p = GuidePhase.Go2; continue; }
                    return p;
                case GuidePhase.Go2:
                    if ((f & GuideFlag.Hide2) != 0 && t < m.Switch2) { p = GuidePhase.Wait2; continue; }
                    if (t >= m.Switch2) { p = GuidePhase.Go3; skips++; continue; }
                    return p;
                case GuidePhase.Wait2:
                    if (t >= m.Switch2) { p = GuidePhase.Go3; continue; }
                    return p;
                case GuidePhase.Go3:
                    if ((f & GuideFlag.Hide3) != 0) { p = GuidePhase.Exit; continue; }
                    return p;
                default:
                    return p;
            }
        }
        return p;
    }

    public static int PostureAfter(GuideMission m, int q, int v, float t)
    {
        byte f = m.Flags[v];
        if (q == 0 && (f & GuideFlag.Sit) != 0) return 1;
        if (q == 1 && (f & GuideFlag.Stand) != 0 && t >= m.StandFrom) return 2;
        return q;
    }

    public static List<int> StaticPath(GuideGraph g, int start, Func<int, bool> allowed, Func<int, bool> goal)
    {
        var result = new List<int>();
        if (start < 0) return result;
        var dist = new float[g.Count];
        var par = new int[g.Count];
        for (int i = 0; i < g.Count; i++) { dist[i] = float.MaxValue; par[i] = -1; }
        var open = new PriorityQueue<int, float>();
        dist[start] = 0f;
        open.Enqueue(start, 0f);
        int found = -1;
        while (open.TryDequeue(out int n, out float d))
        {
            if (d > dist[n]) continue;
            if (goal(n)) { found = n; break; }
            if (n != start && !allowed(n)) continue;
            for (int e = g.AdjStart[n]; e < g.AdjStart[n + 1]; e++)
            {
                if (g.AdjBlocked != null && g.AdjBlocked[e]) continue;
                int v = g.AdjTo[e];
                if (g.NodeOff != null && g.NodeOff[v]) continue;
                if (!allowed(v) && !goal(v)) continue;
                float nd = d + g.AdjLen[e];
                if (nd < dist[v]) { dist[v] = nd; par[v] = n; open.Enqueue(v, nd); }
            }
        }
        if (found < 0) return result;
        for (int n = found; n >= 0; n = par[n]) result.Add(n);
        result.Reverse();
        return result;
    }
}
