#if FULL
namespace MiSideAccess.Scenes.Location13;

internal sealed class QuadLinerAutoCore
{
    public const int Lanes = 9, Cols = 11;

    public sealed class Wave { public float Time; public int[] Enemys = Array.Empty<int>(); public int[] Shield = Array.Empty<int>(); }

    public sealed class Enemy
    {
        public int Index;
        public int Col;
        public float Y;
        public bool Shield, Dead, Fall, Skip;
        public int Row => (int)MathF.Round((-2f - Y) / 22f);
    }

    public sealed class State
    {
        public int Frame;
        public bool Play, Win, DontMove;
        public float TimeRestart, TimeWin, TimeWave;
        public int WaveNow;
        public int Lane;
        public readonly List<Enemy> Enemies = new();
        public Wave[] Waves = Array.Empty<Wave>();
    }

    public struct Act { public bool Right, Left, Shoot; public override string ToString() => (Right ? "P" : "") + (Left ? "L" : "") + (Shoot ? "S" : ""); }

    public const float MinTap = 0.045f;
    public int Delay;

    public int Moves { get; private set; }
    public int Shots { get; private set; }
    public int Escapes { get; private set; }
    public int Starts { get; private set; }
    public int NoPlan { get; private set; }
    public int Target => _target;
    public int PlanWave => _targetWave;
    public string LastWhy { get; private set; } = string.Empty;

    private readonly List<(int frame, int move, int shotCol)> _pending = new();
    private readonly Queue<float> _dts = new();
    private int _lastMoveFrame = -10, _lastShotFrame = -10, _lastMoveDir;
    private float _lastMoveAt = -10f, _lastShotAt = -10f;
    private int _target = -1, _targetWave = -1;

    public void Reset()
    {
        _pending.Clear(); _dts.Clear();
        _lastMoveFrame = _lastShotFrame = -10; _lastMoveDir = 0;
        _lastMoveAt = _lastShotAt = -10f;
        _target = _targetWave = -1;
        Moves = Shots = Escapes = Starts = NoPlan = 0;
    }

    private float FrameTime()
    {
        if (_dts.Count == 0) return 1f / 60f;
        float sum = 0f;
        foreach (var d in _dts) sum += d;
        return MathF.Max(1f / 120f, sum / _dts.Count * 1.1f);
    }

    private static float FallStep(float ft) => ft >= 0.03f ? ft : ft * MathF.Ceiling(0.0301f / ft);

    private readonly int[] _need = new int[Cols];
    private readonly bool[] _blocked = new bool[Cols];
    private readonly bool[] _occupied = new bool[Cols];
    private readonly int[] _pendShots = new int[Cols];

    private void AnalyzeCurrent(State s)
    {
        Array.Clear(_need); Array.Clear(_blocked); Array.Clear(_occupied);
        for (int c = 0; c < Cols; c++)
        {
            int skip = _pendShots[c];
            bool shieldSeen = false;
            for (int i = s.Enemies.Count - 1; i >= 0; i--)
            {
                var e = s.Enemies[i];
                if (e.Col != c || e.Dead || e.Fall) continue;
                _occupied[c] = true;
                if (c == 0 || c == Cols - 1 || e.Index == 0 || shieldSeen || e.Shield) { _blocked[c] = true; if (e.Shield) shieldSeen = true; continue; }
                if (skip > 0) { skip--; continue; }
                _need[c]++;
            }
        }
    }

    private sealed class WaveCols { public int[] Need = new int[Cols]; public bool[] Blocked = new bool[Cols]; public bool[] Occ = new bool[Cols]; public float Time; }

    private WaveCols[] _waveCache;
    private Wave[] _waveCacheSrc;

    private WaveCols[] DataWaves(Wave[] waves)
    {
        if (ReferenceEquals(waves, _waveCacheSrc) && _waveCache != null) return _waveCache;
        var res = new WaveCols[waves.Length];
        for (int w = 0; w < waves.Length; w++)
        {
            var wc = new WaveCols { Time = waves[w].Time };
            var cnt = new int[Cols];
            foreach (int c in waves[w].Enemys) if (c >= 0 && c < Cols) { cnt[c]++; wc.Occ[c] = true; }
            foreach (int c in waves[w].Shield) if (c >= 0 && c < Cols) { wc.Blocked[c] = true; wc.Occ[c] = true; }
            for (int c = 0; c < Cols; c++)
            {
                if (cnt[c] > 0 && (c == 0 || c == Cols - 1)) wc.Blocked[c] = true;
                if (!wc.Blocked[c]) wc.Need[c] = cnt[c];
            }
            res[w] = wc;
        }
        _waveCache = res; _waveCacheSrc = waves;
        return res;
    }

    private static bool Safe(bool[] blocked, int p) => !blocked[p] && !blocked[p + 1] && !blocked[p + 2];

    private static int Shots3(int[] need, int p) => need[p] + need[p + 1] + need[p + 2];

    private static int Sweep(int q, int lo, int hi, int p)
    {
        if (lo > hi) return Math.Abs(q - p);
        return Math.Min(Math.Abs(q - lo) + (hi - lo) + Math.Abs(hi - p), Math.Abs(q - hi) + (hi - lo) + Math.Abs(lo - p));
    }

    private readonly int[] _cnt = new int[Lanes];

    private float Cost(int q, int p, int[] need, bool[] lethal, float wait, float cyc)
    {
        Array.Clear(_cnt);
        int shots = 0;
        for (int c = p; c <= p + 2; c++) if (need[c] > 0) { _cnt[c - 1] += need[c]; shots += need[c]; }
        int lo = int.MaxValue, hi = int.MinValue;
        for (int x = 0; x < Lanes; x++) if (_cnt[x] > 0) { lo = Math.Min(lo, x); hi = Math.Max(hi, x); }
        if (wait <= 0f) return (Sweep(q, lo, hi, p) + shots) * cyc;
        int a = q, b = q;
        while (a - 1 >= 0 && !lethal[a - 1]) a--;
        while (b + 1 < Lanes && !lethal[b + 1]) b++;
        bool inside = p >= a && p <= b && (lo > hi || (lo >= a && hi <= b));
        if (inside && !lethal[q]) return (Sweep(q, lo, hi, p) + shots) * cyc;
        int loA = int.MaxValue, hiA = int.MinValue, shotsA = 0, loB = int.MaxValue, hiB = int.MinValue, shotsB = 0;
        for (int x = 0; x < Lanes; x++)
        {
            if (_cnt[x] == 0) continue;
            if (x >= a && x <= b && !lethal[q]) { loA = Math.Min(loA, x); hiA = Math.Max(hiA, x); shotsA += _cnt[x]; }
            else { loB = Math.Min(loB, x); hiB = Math.Max(hiB, x); shotsB += _cnt[x]; }
        }
        int endA = q;
        float tA = 0f;
        if (shotsA > 0)
        {
            endA = Math.Abs(q - loA) <= Math.Abs(q - hiA) ? hiA : loA;
            tA = (Sweep(q, loA, hiA, endA) + shotsA) * cyc;
        }
        float tB = (Sweep(endA, loB, hiB, p) + shotsB) * cyc;
        return MathF.Max(wait, tA) + tB;
    }

    private static void LethalAfter(bool[] occ, int clearedP, bool[] into)
    {
        for (int x = 0; x < Lanes; x++)
        {
            into[x] = false;
            for (int c = x; c <= x + 2; c++)
            {
                if (!occ[c]) continue;
                if (c >= clearedP && c <= clearedP + 2) continue;
                into[x] = true;
                break;
            }
        }
    }

    private static bool Hot(State s, int x, int rows)
    {
        foreach (var e in s.Enemies)
        {
            if (!e.Fall || e.Dead || e.Skip) continue;
            int r = e.Row;
            if (r > 8) continue;
            if (x == e.Col - 1) { int k = 7 - r; if (k >= 0 && k <= rows) return true; }
            if (x == e.Col || x == e.Col - 2) { int k = 8 - r; if (k >= 0 && k <= rows) return true; }
        }
        return false;
    }

    private float FallWait(State s, float fs, float ft)
    {
        int rows = -1;
        foreach (var e in s.Enemies)
        {
            if (!e.Fall || e.Dead || e.Skip) continue;
            int r = e.Row;
            if (r > 8) continue;
            rows = Math.Max(rows, 8 - r);
        }
        return rows < 0 ? 0f : rows * fs + (Delay + 1) * ft;
    }

    private const int Horizon = 8;
    private readonly int[,] _depth = new int[Horizon + 1, Lanes];
    private readonly bool[] _lethal = new bool[Lanes];
    private readonly bool[] _hotNow = new bool[Lanes];

    private int PlanTarget(State s, int lane, float remain, float cyc, float fs, float ft)
    {
        var data = DataWaves(s.Waves);
        int w0 = s.WaveNow;
        int last = Math.Min(s.Waves.Length - 1, w0 + Horizon);
        float margin = ft;
        float fallAll = 8 * fs + (Delay + 1) * ft;
        for (int w = last; w > w0; w--)
        {
            int k = w - w0;
            var wc = data[w];
            for (int p = 0; p < Lanes; p++)
            {
                if (!Safe(wc.Blocked, p)) { _depth[k, p] = 0; continue; }
                int best = 0;
                if (w < last)
                {
                    var nx = data[w + 1];
                    LethalAfter(wc.Occ, p, _lethal);
                    for (int p2 = 0; p2 < Lanes; p2++)
                    {
                        if (_depth[k + 1, p2] <= best || !Safe(nx.Blocked, p2)) continue;
                        if (Cost(p, p2, nx.Need, _lethal, fallAll, cyc) <= nx.Time - margin) best = _depth[k + 1, p2];
                    }
                }
                _depth[k, p] = 1 + best;
            }
        }
        int target = -1, tScore = -1;
        float tCost = float.MaxValue;
        float wait = FallWait(s, fs, ft);
        for (int x = 0; x < Lanes; x++) _hotNow[x] = Hot(s, x, 64);
        for (int p = 0; p < Lanes; p++)
        {
            if (!Safe(_blocked, p)) continue;
            float cost = Cost(lane, p, _need, _hotNow, wait, cyc);
            bool feasible = cost <= remain - margin || cost == 0f;
            int score = 0;
            if (w0 < last)
            {
                var nx = data[w0 + 1];
                LethalAfter(_occupied, p, _lethal);
                for (int p2 = 0; p2 < Lanes; p2++)
                {
                    if (_depth[1, p2] <= score || !Safe(nx.Blocked, p2)) continue;
                    if (Cost(p, p2, nx.Need, _lethal, fallAll, cyc) <= nx.Time - margin) score = _depth[1, p2];
                }
            }
            score = (feasible ? 1000 : 0) + score;
            bool keep = p == _target && _targetWave == w0;
            if (score > tScore || (score == tScore && (cost < tCost - 0.001f || (keep && cost <= tCost + cyc))))
            {
                target = p; tScore = score; tCost = cost;
            }
        }
        if (target < 0)
        {
            int bc = int.MaxValue;
            for (int p = 0; p < Lanes; p++)
            {
                int b = (_blocked[p] ? 1 : 0) + (_blocked[p + 1] ? 1 : 0) + (_blocked[p + 2] ? 1 : 0);
                if (b < bc || (b == bc && Math.Abs(p - lane) < Math.Abs(target - lane))) { bc = b; target = p; }
            }
        }
        if (tScore < 1000) NoPlan++;
        return target;
    }

    public Act Frame(State s, int frame, float dt, float unseenDt, float now)
    {
        var act = new Act();
        _dts.Enqueue(dt);
        while (_dts.Count > 30) _dts.Dequeue();
        _pending.RemoveAll(a => a.frame <= s.Frame);
        float ft = FrameTime();
        float fs = FallStep(ft);
        float cyc = MathF.Max(2f * ft, MinTap);
        bool heldBefore = _lastMoveFrame == frame - 1;
        bool shotBefore = _lastShotFrame == frame - 1;
        bool canMove = !s.DontMove && !s.Win && now - _lastMoveAt >= MinTap;
        bool canShoot = !s.DontMove && !s.Win && !shotBefore && now - _lastShotAt >= MinTap;

        int lane = s.Lane;
        Array.Clear(_pendShots);
        foreach (var a in _pending)
        {
            if (!s.DontMove && !s.Win) lane = Math.Clamp(lane + a.move, 0, Lanes - 1);
            if (a.shotCol >= 0) _pendShots[a.shotCol]++;
        }

        if (s.DontMove || s.TimeRestart > 0f) { LastWhy = "przegrana: gra wraca do pierwszej fali"; return act; }
        if (s.Win) { LastWhy = "wygrana"; return act; }

        if (!s.Play && s.TimeWin <= 0f)
        {
            if (canShoot) { act.Shoot = true; Starts++; Remember(frame, now, 0, -1, true); LastWhy = "start"; }
            return act;
        }

        int framesStay = (int)MathF.Ceiling(cyc / ft) + 1;
        int rowsNow = 2 + Delay, rowsStay = framesStay + 1 + Delay;

        if (Hot(s, lane, rowsNow))
        {
            int best = 0;
            bool bestCalm = false;
            foreach (int d in new[] { 1, -1 })
            {
                int x = lane + d;
                if (x < 0 || x >= Lanes || Hot(s, x, rowsNow)) continue;
                bool calm = !Hot(s, x, 64);
                if (best == 0 || (calm && !bestCalm) || (calm == bestCalm && _target >= 0 && Math.Sign(_target - lane) == d)) { best = d; bestCalm = calm; }
            }
            if (best != 0 && !s.DontMove && !(heldBefore && _lastMoveDir == best))
            {
                if (best > 0) act.Right = true; else act.Left = true;
                Escapes++;
                Remember(frame, now, best, -1, false);
                LastWhy = "ucieczka przed spadającym";
            }
            return act;
        }

        if (s.TimeWin > 0f) { LastWhy = "ostatnia fala spada"; return act; }

        float remain = s.TimeWave - unseenDt;
        AnalyzeCurrent(s);
        int target = PlanTarget(s, lane, remain, cyc, fs, ft);
        if (target != _target || _targetWave != s.WaveNow) { _target = target; _targetWave = s.WaveNow; }
        if (target < 0) { LastWhy = "brak bezpiecznego toru"; return act; }

        int col = lane + 1;
        bool shootHere = col >= target && col <= target + 2 && _need[col] > 0;
        if (shootHere)
        {
            if (canShoot) { act.Shoot = true; Remember(frame, now, 0, col, true); LastWhy = "strzał"; }
            return act;
        }
        int segLo = lane, segHi = lane;
        while (segLo - 1 >= 0 && !Hot(s, segLo - 1, 64)) segLo--;
        while (segHi + 1 < Lanes && !Hot(s, segHi + 1, 64)) segHi++;
        int goal = -1, gd = int.MaxValue;
        for (int c = target; c <= target + 2; c++)
        {
            if (_need[c] <= 0) continue;
            int l = c - 1, d = Math.Abs(l - lane) + (l >= segLo && l <= segHi ? 0 : 100);
            if (d < gd) { gd = d; goal = l; }
        }
        if (goal < 0) goal = target;
        if (goal == lane) { LastWhy = "na miejscu"; return act; }
        int dir = Math.Sign(goal - lane);
        int next = lane + dir;
        if (!canMove || (heldBefore && _lastMoveDir == dir)) { LastWhy = "odstęp stuknięcia"; return act; }
        if (Hot(s, next, 64)) { LastWhy = "czekam, aż spadną"; return act; }
        if (dir > 0) act.Right = true; else act.Left = true;
        int ncol = next + 1;
        bool shootNext = canShoot && ncol >= target && ncol <= target + 2 && _need[ncol] > 0;
        if (shootNext) act.Shoot = true;
        Remember(frame, now, dir, shootNext ? ncol : -1, shootNext);
        LastWhy = shootNext ? "ruch i strzał" : "ruch";
        return act;
    }

    private void Remember(int frame, float now, int move, int shotCol, bool shot)
    {
        if (move != 0) { _lastMoveFrame = frame; _lastMoveAt = now; _lastMoveDir = move; Moves++; }
        if (shot) { _lastShotFrame = frame; _lastShotAt = now; Shots++; }
        _pending.Add((frame, move, shotCol));
    }
}
#endif
