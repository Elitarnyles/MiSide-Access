#if FULL
namespace MiSideAccess.Scenes.Location14;

internal sealed class SnakeAutoCore
{
    public const int N = 9;
    private static readonly int[] Dx = { 1, -1, 0, 0 };
    private static readonly int[] Dy = { 0, 0, -1, 1 };

    public sealed class State
    {
        public readonly List<int> Body = new();
        public int Apple = -1;
        public int Dir;
        public bool Play;
        public float Tns;
        public int Score;
        public int Frame;
    }

    public static int Step(int cell, int dir)
    {
        int x = cell / N, y = cell % N;
        x = (x + Dx[dir] + N) % N;
        y = (y + Dy[dir] + N) % N;
        return x * N + y;
    }

    public static int Opposite(int dir) => dir switch { 0 => 1, 1 => 0, 2 => 3, _ => 2 };

    public int Plans { get; private set; }
    public int Stalls { get; private set; }
    public int Desperate { get; private set; }
    public string LastWhy { get; private set; } = string.Empty;

    private readonly int[] _avail = new int[N * N];
    private readonly int[] _dist = new int[N * N];
    private readonly int[] _prev = new int[N * N];
    private readonly int[] _queue = new int[N * N];

    private void FillAvail(List<int> body)
    {
        Array.Clear(_avail);
        int n = body.Count;
        for (int i = 0; i < n; i++) _avail[body[i]] = Math.Max(_avail[body[i]], n - i + 1);
    }

    private int Bfs(int head, int target, out int firstDir)
    {
        firstDir = -1;
        Array.Fill(_dist, -1);
        int qh = 0, qt = 0;
        _dist[head] = 0;
        _queue[qt++] = head;
        while (qh < qt)
        {
            int c = _queue[qh++];
            int t = _dist[c] + 1;
            for (int d = 0; d < 4; d++)
            {
                int nc = Step(c, d);
                if (_dist[nc] >= 0 || t < _avail[nc]) continue;
                _dist[nc] = t;
                _prev[nc] = c;
                _queue[qt++] = nc;
                if (nc == target)
                {
                    int k = nc;
                    while (_prev[k] != head) k = _prev[k];
                    for (int dd = 0; dd < 4; dd++) if (Step(head, dd) == k) { firstDir = dd; break; }
                    return t;
                }
            }
        }
        return -1;
    }

    private int Area(int head)
    {
        Array.Fill(_dist, -1);
        int qh = 0, qt = 0;
        _dist[head] = 0;
        _queue[qt++] = head;
        while (qh < qt)
        {
            int c = _queue[qh++];
            int t = _dist[c] + 1;
            for (int d = 0; d < 4; d++)
            {
                int nc = Step(c, d);
                if (_dist[nc] >= 0 || t < _avail[nc]) continue;
                _dist[nc] = t;
                _queue[qt++] = nc;
            }
        }
        return qt;
    }

    private readonly List<int> _virt = new();
    private readonly List<int> _path = new();

    private static void Advance(List<int> body, List<int> path, bool eat, List<int> into)
    {
        into.Clear();
        int len = body.Count + (eat ? 1 : 0);
        for (int i = path.Count - 1; i >= 0 && into.Count < len; i--) into.Add(path[i]);
        for (int i = 0; i < body.Count && into.Count < len; i++) into.Add(body[i]);
    }

    private bool TailReachable(List<int> body)
    {
        if (body.Count < 2) return true;
        FillAvail(body);
        int tail = body[body.Count - 1];
        return Bfs(body[0], tail, out _) > 0;
    }

    public int Choose(State s)
    {
        Plans++;
        var body = s.Body;
        int head = body[0];
        FillAvail(body);
        if (s.Apple >= 0)
        {
            int dist = Bfs(head, s.Apple, out int dir);
            if (dist > 0 && dir >= 0)
            {
                _path.Clear();
                int k = s.Apple;
                while (k != head) { _path.Add(k); k = _prev[k]; }
                _path.Reverse();
                Advance(body, _path, true, _virt);
                if (TailReachable(_virt)) { LastWhy = "jabłko"; return dir; }
            }
        }
        int best = -1, bestScore = int.MinValue;
        bool bestSafe = false;
        for (int d = 0; d < 4; d++)
        {
            if (body.Count > 1 && d == Opposite(s.Dir)) continue;
            int nc = Step(head, d);
            FillAvail(body);
            if (1 < _avail[nc]) continue;
            _path.Clear();
            _path.Add(nc);
            bool eat = nc == s.Apple;
            Advance(body, _path, eat, _virt);
            bool safe = TailReachable(_virt);
            int score;
            if (safe)
            {
                FillAvail(_virt);
                score = 1000 + Bfs(_virt[0], _virt[_virt.Count - 1], out _);
            }
            else
            {
                FillAvail(_virt);
                score = Area(_virt[0]);
            }
            if ((safe && !bestSafe) || (safe == bestSafe && score > bestScore)) { best = d; bestScore = score; bestSafe = safe; }
        }
        if (best < 0) { Desperate++; LastWhy = "brak wyjścia"; return s.Dir; }
        if (bestSafe) { Stalls++; LastWhy = "za ogonem"; }
        else { Desperate++; LastWhy = "najwięcej miejsca"; }
        return best;
    }

    private int _pendHead = -1, _pendLen = -1;
    private bool _pending;

    public int Presses { get; private set; }
    public int Late { get; private set; }

    public void Reset()
    {
        _pending = false; _pendHead = _pendLen = -1;
        Presses = Late = Plans = Stalls = Desperate = 0;
    }

    public int Frame(State s, float unseenDt)
    {
        if (!s.Play || s.Body.Count == 0) { _pending = false; return -1; }
        int head = s.Body[0];
        if (_pending)
        {
            if (head == _pendHead && s.Body.Count == _pendLen) return -1;
            _pending = false;
        }
        bool waiting = s.Tns < 0f;
        if (!waiting && s.Tns + unseenDt >= 0.5f - 0.01f) return -1;
        int d = Choose(s);
        if (!waiting && d == s.Dir) return -1;
        if (!waiting && d == Opposite(s.Dir)) { Late++; return -1; }
        _pending = true; _pendHead = head; _pendLen = s.Body.Count;
        Presses++;
        return d;
    }
}
#endif
