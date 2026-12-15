#if FULL
using V2 = System.Numerics.Vector2;

namespace MiSideAccess.Scenes.Location11;

internal static class LinesGeo
{
    private static float Orient(V2 p, V2 q, V2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);

    private static bool On(V2 p, V2 q, V2 r) =>
        Math.Min(p.X, q.X) - 1e-3f <= r.X && r.X <= Math.Max(p.X, q.X) + 1e-3f && Math.Min(p.Y, q.Y) - 1e-3f <= r.Y && r.Y <= Math.Max(p.Y, q.Y) + 1e-3f;

    public static bool Cross(V2 a, V2 b, V2 c, V2 d)
    {
        float o1 = Orient(a, b, c), o2 = Orient(a, b, d), o3 = Orient(c, d, a), o4 = Orient(c, d, b);
        const float e = 1e-3f;
        if (((o1 > e && o2 < -e) || (o1 < -e && o2 > e)) && ((o3 > e && o4 < -e) || (o3 < -e && o4 > e))) return true;
        if (Math.Abs(o1) <= e && On(a, b, c)) return true;
        if (Math.Abs(o2) <= e && On(a, b, d)) return true;
        if (Math.Abs(o3) <= e && On(c, d, a)) return true;
        if (Math.Abs(o4) <= e && On(c, d, b)) return true;
        return false;
    }

    public static float PointSeg(V2 p, V2 a, V2 b)
    {
        var ab = b - a;
        float l2 = ab.LengthSquared();
        float t = l2 < 1e-6f ? 0f : Math.Clamp(V2.Dot(p - a, ab) / l2, 0f, 1f);
        return V2.Distance(p, a + ab * t);
    }

    public static float SegSeg(V2 a, V2 b, V2 c, V2 d)
    {
        if (Cross(a, b, c, d)) return 0f;
        return Math.Min(Math.Min(PointSeg(a, c, d), PointSeg(b, c, d)), Math.Min(PointSeg(c, a, b), PointSeg(d, a, b)));
    }
}

internal sealed class LinesBoard
{
    public const float TakeRadius = 50f;

    public const float StartRadius = 80f;

    public const float PassRadius = 60f;

    public const float TouchTolerance = 4f;

    public const float SafeClear = 12f;

    public readonly V2[] P;
    public readonly (V2 A, V2 B)[] Blocks;

    public LinesBoard(IReadOnlyList<V2> points, IReadOnlyList<(V2 A, V2 B)> blocks)
    {
        P = points.ToArray();
        Blocks = (blocks ?? Array.Empty<(V2, V2)>()).ToArray();
    }

    public int Count => P.Length;

    public enum Move { Free, Block, Self, Passes, Taken, Same, Bad }

    public bool HitsBlock(int a, int b) => HitsBlock(P[a], P[b]);

    public bool HitsBlock(V2 a, V2 b)
    {
        foreach (var bl in Blocks)
            if (LinesGeo.SegSeg(a, b, bl.A, bl.B) <= TouchTolerance) return true;
        return false;
    }

    public int PassesOver(int a, int b)
    {
        int best = -1;
        float bestT = float.MaxValue;
        var d = P[b] - P[a];
        for (int k = 0; k < Count; k++)
        {
            if (k == a || k == b) continue;
            if (LinesGeo.PointSeg(P[k], P[a], P[b]) >= PassRadius) continue;
            float t = V2.Dot(P[k] - P[a], d);
            if (t < bestT) { bestT = t; best = k; }
        }
        return best;
    }

    public bool HitsSelf(IReadOnlyList<int> path, int to) => SelfClear(path, to) <= TouchTolerance;

    public float SelfClear(IReadOnlyList<int> path, int to)
    {
        if (path == null || path.Count < 3) return float.MaxValue;
        var from = P[path[path.Count - 1]];
        float min = float.MaxValue;
        for (int k = 1; k <= path.Count - 2; k++)
            min = Math.Min(min, LinesGeo.SegSeg(from, P[to], P[path[k - 1]], P[path[k]]));
        return min;
    }

    public float BlockClear(int a, int b)
    {
        float min = float.MaxValue;
        foreach (var bl in Blocks) min = Math.Min(min, LinesGeo.SegSeg(P[a], P[b], bl.A, bl.B));
        return min;
    }

    public Move Check(IReadOnlyList<int> path, int to, out int passes)
    {
        passes = -1;
        if (path == null || path.Count == 0 || to < 0 || to >= Count) return Move.Bad;
        int from = path[path.Count - 1];
        if (to == from) return Move.Same;
        if (to == 0 || path.Contains(to)) return Move.Taken;
        int over = PassesOver(from, to);
        if (over >= 0)
        {
            passes = over;
            if (over == 0 || path.Contains(over)) return HitsBlock(P[from], P[over]) ? Move.Block : Move.Self;
            if (HitsBlock(P[from], P[over])) return Move.Block;
            if (SelfClear(path, over) <= TouchTolerance) return Move.Self;
            return Move.Passes;
        }
        if (HitsBlock(from, to)) return Move.Block;
        if (HitsSelf(path, to)) return Move.Self;
        return Move.Free;
    }

    public List<int> Continuations(IReadOnlyList<int> path)
    {
        var res = new List<int>();
        if (path == null || path.Count == 0) return res;
        for (int j = 0; j < Count; j++)
            if (Check(path, j, out _) == Move.Free) res.Add(j);
        return res;
    }

    public List<int> Direct(int i)
    {
        var res = new List<int>();
        for (int j = 0; j < Count; j++)
        {
            if (j == i) continue;
            if (HitsBlock(i, j) || PassesOver(i, j) >= 0) continue;
            res.Add(j);
        }
        return res;
    }

    public int Nodes { get; private set; }

    public float SolvedClear { get; private set; }

    public List<int> Solve(int nodeLimit = 400000)
    {
        Nodes = 0;
        SolvedClear = 0f;
        if (Count == 0) return null;
        if (Count == 1) return new List<int> { 0 };
        foreach (float need in new[] { SafeClear, 0f })
        {
            var best = Search(need, nodeLimit, out float clear);
            if (best != null) { SolvedClear = clear; return best; }
        }
        return null;
    }

    private List<int> Search(float need, int nodeLimit, out float bestClear)
    {
        int n = Count;
        var path = new List<int> { 0 };
        var used = new bool[n];
        used[0] = true;
        List<int> best = null;
        float bestScore = -1f, bestLen = float.MaxValue;
        int nodes = 0;
        bool stop = false;

        void Dfs(float score, float len)
        {
            if (stop) return;
            if (++nodes > nodeLimit) { stop = true; return; }
            if (path.Count == n)
            {
                if (score > bestScore + 1e-3f || (Math.Abs(score - bestScore) <= 1e-3f && len < bestLen))
                {
                    bestScore = score; bestLen = len; best = new List<int>(path);
                }
                return;
            }
            if (best != null && score < bestScore - 1e-3f) return;
            int last = path[path.Count - 1];
            var cand = new List<(int J, float Clear)>();
            for (int j = 0; j < n; j++)
            {
                if (used[j]) continue;
                if (V2.Distance(P[last], P[j]) < StartRadius + 10f) continue;
                if (Check(path, j, out _) != Move.Free) continue;
                float c = Math.Min(BlockClear(last, j), SelfClear(path, j));
                if (c < need) continue;
                cand.Add((j, c));
            }
            foreach (var (j, c) in cand.OrderByDescending(x => x.Clear))
            {
                used[j] = true; path.Add(j);
                Dfs(Math.Min(score, Math.Min(c, 1000f)), len + V2.Distance(P[last], P[j]));
                path.RemoveAt(path.Count - 1); used[j] = false;
                if (stop) return;
            }
        }

        Dfs(1000f, 0f);
        Nodes += nodes;
        bestClear = bestScore;
        return best;
    }
}

internal sealed class LinesGrid
{
    public const float Half = 375f;
    public readonly int N;

    public LinesGrid(int n) { N = Math.Max(3, n); }

    public float Cell => 2f * Half / N;

    public (int C, int R) CellOf(V2 p)
    {
        int c = (int)Math.Floor((p.X + Half) / Cell);
        int r = (int)Math.Floor((Half - p.Y) / Cell);
        return (Math.Clamp(c, 0, N - 1), Math.Clamp(r, 0, N - 1));
    }

    public V2 Center(int c, int r) => new(-Half + (c + 0.5f) * Cell, Half - (r + 0.5f) * Cell);

    public HashSet<(int C, int R)> CellsOf(V2 a, V2 b)
    {
        var res = new HashSet<(int, int)>();
        float len = V2.Distance(a, b);
        int steps = Math.Max(1, (int)Math.Ceiling(len / (Cell / 8f)));
        for (int i = 0; i <= steps; i++)
        {
            var p = V2.Lerp(a, b, i / (float)steps);
            if (p.X < -Half - 1f || p.X > Half + 1f || p.Y < -Half - 1f || p.Y > Half + 1f) continue;
            res.Add(CellOf(p));
        }
        return res;
    }

    public static int ChooseN(IEnumerable<(V2[] Points, (V2 A, V2 B)[] Blocks)> levels)
    {
        var list = levels.ToList();
        int firstDistinct = -1;
        for (int n = 7; n <= 15; n += 2)
        {
            var g = new LinesGrid(n);
            bool distinct = true, clean = true;
            foreach (var (pts, blocks) in list)
            {
                var cells = pts.Select(g.CellOf).ToList();
                if (cells.Distinct().Count() != cells.Count) { distinct = false; break; }
                var pc = new HashSet<(int, int)>(cells);
                foreach (var bl in blocks ?? Array.Empty<(V2, V2)>())
                    if (g.CellsOf(bl.A, bl.B).Overlaps(pc)) clean = false;
            }
            if (!distinct) continue;
            if (firstDistinct < 0) firstDistinct = n;
            if (clean) return n;
        }
        return firstDistinct > 0 ? firstDistinct : 9;
    }
}

internal interface ILinesGame
{
    bool Hold { get; }

    bool Blocked { get; }

    int Last { get; }

    bool IsTaken(int i);

    bool Pause { get; }

    bool Button { get; }

    void Cursor(V2 board);

    void Press();

    void Release();
}

internal sealed class LinesDriver
{
    public enum Kind { Release, Start, Move, Back }

    public readonly record struct Op(Kind K, int To = -1, float Dur = 0.3f);

    public enum Ev { Started, Released, Taken, Blocked, Returned, Stuck, Finished }

    public readonly record struct Event(Ev E, int Point, string Why = null);

    private readonly Queue<Op> _ops = new();
    private Op? _cur;
    private int _phase;
    private float _t0, _waitFrom;
    private V2 _from, _to, _pos;
    private int _moveFrom = -1;
    private bool _blockSeen;
    private int _lastSeen = -1;
    private int _n, _n0, _nWait;

    public const int MinTicks = 8;

    private bool Late(float since, int nSince, float secs, float now) => now - since > secs && _n - nSince >= MinTicks;

    public readonly List<Event> Events = new();

    public V2 CursorPos => _pos;

    public bool Busy => _cur != null || _ops.Count > 0;

    public bool Quiet { get; set; }

    public string Label { get; private set; }

    public int MovingTo => _cur is { K: Kind.Move } c ? c.To : -1;

    public void Clear()
    {
        _ops.Clear();
        _cur = null;
        _phase = 0;
        Label = null;
        Quiet = false;
    }

    public void Enqueue(string label, bool quiet, IEnumerable<Op> ops)
    {
        if (!Busy) { Label = label; Quiet = quiet; }
        foreach (var o in ops) _ops.Enqueue(o);
    }

    public void Tick(ILinesGame g, LinesBoard board, float now)
    {
        _n++;
        if (_cur == null)
        {
            if (_ops.Count == 0) return;
            _cur = _ops.Dequeue();
            _phase = 0;
            _t0 = now;
            _n0 = _n;
        }
        var op = _cur.Value;
        switch (op.K)
        {
            case Kind.Release: TickRelease(g, now); break;
            case Kind.Start: TickStart(g, board, now); break;
            case Kind.Move: TickMove(g, board, op, now); break;
            case Kind.Back: TickBack(g, board, op, now); break;
        }
    }

    private void Next(Event? e = null)
    {
        if (e.HasValue) Events.Add(e.Value);
        _cur = null;
        _phase = 0;
        if (_ops.Count == 0)
        {
            Events.Add(new Event(Ev.Finished, -1, Label));
            Label = null;
            Quiet = false;
        }
    }

    private void Fail(string why, int point = -1)
    {
        _ops.Clear();
        _cur = null;
        _phase = 0;
        Events.Add(new Event(Ev.Stuck, point, why));
        Label = null;
        Quiet = false;
    }

    private void TickRelease(ILinesGame g, float now)
    {
        if (_phase == 0)
        {
            if (g.Hold || g.Button) g.Release();
            _phase = 1;
            _t0 = now;
            _n0 = _n;
            return;
        }
        if (!g.Hold && now - _t0 >= 0.06f) { Next(new Event(Ev.Released, -1)); return; }
        if (Late(_t0, _n0, 1.5f, now)) Fail("gra nie skasowała linii po puszczeniu przycisku");
    }

    private void TickStart(ILinesGame g, LinesBoard board, float now)
    {
        if (_phase == 0)
        {
            if (g.Pause) { _t0 = now; _n0 = _n; return; }
            if (g.Hold && g.Button) { _lastSeen = 0; Next(new Event(Ev.Started, 0)); return; }
            _pos = board.P[0];
            g.Cursor(_pos);
            _phase = 1;
            _t0 = now;
            _n0 = _n;
            return;
        }
        g.Cursor(_pos);
        if (_phase == 1)
        {
            if (now - _t0 < 0.1f) return;
            g.Press();
            _phase = 2;
            _t0 = now;
            _n0 = _n;
            return;
        }
        if (g.Hold) { _lastSeen = 0; Next(new Event(Ev.Started, 0)); return; }
        if (Late(_t0, _n0, 1.5f, now)) Fail("gra nie zaczęła linii po wciśnięciu przycisku na punkcie 1", 0);
    }

    private void TickMove(ILinesGame g, LinesBoard board, Op op, float now)
    {
        if (_phase == 0)
        {
            if (g.Pause) { _t0 = now; _n0 = _n; return; }
            if (!g.Hold) { Fail("linia nie trwa", op.To); return; }
            _moveFrom = g.Last;
            if (_moveFrom < 0 || _moveFrom >= board.Count) { Fail("gra nie podaje końca linii", op.To); return; }
            _from = board.P[_moveFrom];
            _to = board.P[op.To];
            _lastSeen = _moveFrom;
            _blockSeen = false;
            _phase = 1;
            _t0 = now;
            _n0 = _n;
        }
        if (_phase == 1)
        {
            float t = Math.Clamp((now - _t0) / Math.Max(0.01f, op.Dur), 0f, 1f);
            _pos = V2.Lerp(_from, _to, t);
            g.Cursor(_pos);
            NoteTakes(g);
            if (g.Blocked) _blockSeen = true;
            if (t >= 1f) { _phase = 2; _waitFrom = now; _nWait = _n; }
            return;
        }
        g.Cursor(_pos);
        NoteTakes(g);
        if (g.IsTaken(op.To) && g.Last == op.To && !g.Blocked) { Next(); return; }
        if (g.Blocked || (_blockSeen && now - _waitFrom > 0.3f))
        {
            if (now - _waitFrom < 0.12f) return;
            Events.Add(new Event(Ev.Blocked, op.To));
            _ops.Clear();
            _ops.Enqueue(new Op(Kind.Back, -1, 0.25f));
            _cur = null;
            _phase = 0;
            return;
        }
        if (!g.Hold) { Fail("linia zgasła w czasie ruchu", op.To); return; }
        if (Late(_waitFrom, _nWait, 0.8f, now)) Fail("gra nie złapała punktu na końcu ruchu", op.To);
    }

    private void TickBack(ILinesGame g, LinesBoard board, Op op, float now)
    {
        if (_phase == 0)
        {
            int last = g.Last;
            if (last < 0 || last >= board.Count) { Fail("gra nie podaje końca linii (powrót)"); return; }
            _from = _pos;
            _to = board.P[last];
            _phase = 1;
            _t0 = now;
            _n0 = _n;
        }
        float t = Math.Clamp((now - _t0) / Math.Max(0.01f, op.Dur), 0f, 1f);
        _pos = V2.Lerp(_from, _to, t);
        g.Cursor(_pos);
        if (t < 1f) return;
        if (!g.Blocked) { Next(new Event(Ev.Returned, g.Last)); return; }
        if (Late(_t0, _n0, op.Dur + 0.8f, now)) Fail("kursor wrócił, a gra dalej widzi przeszkodę");
    }

    private void NoteTakes(ILinesGame g)
    {
        int last = g.Last;
        if (last != _lastSeen && last >= 0 && g.IsTaken(last))
        {
            _lastSeen = last;
            Events.Add(new Event(Ev.Taken, last));
        }
    }

    public static IEnumerable<Op> Redraw(IReadOnlyList<int> path, float dur)
    {
        yield return new Op(Kind.Release);
        yield return new Op(Kind.Start);
        for (int i = 1; i < path.Count; i++) yield return new Op(Kind.Move, path[i], dur);
    }
}
#endif
