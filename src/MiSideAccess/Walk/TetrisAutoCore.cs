#if FULL
namespace MiSideAccess.Walk;

internal sealed class TetrisAutoCore
{
    public const int Right = 0, Left = 1, Up = 2, Down = 3, Submit = 4;
    public static readonly string[] Names = { "Right", "Left", "Up", "Down", "Submit" };
    private static readonly float[] Hx = { 1f, -1f, 0f, 0f };
    private static readonly float[] Hy = { 0f, 0f, 1f, -1f };

    public const int MaxObjects = 48;

    public sealed class State
    {
        public bool Play;
        public float MoveX, MoveY, Speed;
        public int Score;
        public int Coins;
        public readonly float[] CoinX = new float[MaxObjects], CoinY = new float[MaxObjects];
        public int Frogs;
        public readonly float[] FrogX = new float[MaxObjects], FrogY = new float[MaxObjects], FrogSpeed = new float[MaxObjects];
        public readonly float[] FrogJump = new float[MaxObjects], FrogAnim = new float[MaxObjects];

        public void AddCoin(float x, float y)
        {
            if (Coins >= MaxObjects) return;
            CoinX[Coins] = x; CoinY[Coins] = y; Coins++;
        }

        public void AddFrog(float x, float y, float speed, float timeJump, float timeAnim)
        {
            if (Frogs >= MaxObjects) return;
            FrogX[Frogs] = x; FrogY[Frogs] = y; FrogSpeed[Frogs] = speed; FrogJump[Frogs] = timeJump; FrogAnim[Frogs] = timeAnim; Frogs++;
        }
    }

    public float Margin = 8f;
    public float MarginFrames = 1.5f;
    public float Step = 1f / 20f;
    public int HorizonSteps = 48;
    public float ReplanEvery = 0.1f;
    public float CoinWindow = 8f;
    public float RestartAfter = 1.5f;

    public int Presses { get; private set; }
    public int Plans { get; private set; }
    public int Tight { get; private set; }
    public int Desperate { get; private set; }
    public int Submits { get; private set; }
    public string LastWhy { get; private set; } = "-";

    private readonly int[] _planDir = new int[3];
    private readonly float[] _planEnd = new float[3];
    private int _planN;
    private float _sincePlan = 999f;
    private int _coinsWas = -1, _frogsWas = -1;
    private float _deadT = -1f, _sinceSubmit = 999f;

    private int _m, _nc;
    private readonly float[][] _fb = { new float[MaxObjects * 4], new float[MaxObjects * 4], new float[MaxObjects * 4], new float[MaxObjects * 4] };
    private readonly float[] _fsp = new float[MaxObjects];
    private readonly float[] _cx = new float[MaxObjects], _cy = new float[MaxObjects];
    private readonly int[] _cp1 = new int[32];
    private int _cp1n;
    private static readonly int[] Cp1Base = { 2, 5, 9, 15, 24 };
    private static readonly int[] Cp2 = { 4, 10, 20 };
    private readonly int[] _pd = new int[3], _pl = new int[3];
    private readonly int[] _bd = new int[3], _bl = new int[3];
    private int _bn, _curDir;
    private float _bv, _bclr, _dtAvg = 1f / 60f, _margin;
    private bool _bcol;

    public void Reset()
    {
        _planN = 0;
        _sincePlan = 999f;
        _coinsWas = _frogsWas = -1;
        _deadT = -1f;
        _sinceSubmit = 999f;
    }

    public static int DirOf(float moveX, float moveY)
    {
        if (moveX < -0.5f) return Right;
        if (moveX > 0.5f) return Left;
        if (moveY < -0.5f) return Up;
        if (moveY > 0.5f) return Down;
        return -1;
    }

    public int Frame(State s, float dt)
    {
        if (!s.Play)
        {
            _planN = 0;
            _sincePlan = 999f;
            if (_deadT < 0f) _deadT = 0f;
            _deadT += dt;
            _sinceSubmit += dt;
            if (_deadT >= RestartAfter && _sinceSubmit >= 1f)
            {
                _sinceSubmit = 0f;
                Submits++;
                LastWhy = "restart";
                return Submit;
            }
            return -1;
        }
        _deadT = -1f;
        _dtAvg += (dt - _dtAvg) * 0.1f;
        int cur = DirOf(s.MoveX, s.MoveY);
        _sincePlan += dt;
        bool need = _planN == 0 || _sincePlan >= ReplanEvery || s.Coins != _coinsWas || s.Frogs != _frogsWas || _sincePlan + dt * 0.5f >= _planEnd[_planN - 1];
        if (need) Plan(s, cur);
        float t = _sincePlan + dt * 0.5f;
        int want = _planDir[_planN - 1];
        for (int i = 0; i < _planN; i++) if (t < _planEnd[i]) { want = _planDir[i]; break; }
        if (want == cur || want < 0) return -1;
        Presses++;
        return want;
    }

    private void Plan(State s, int cur)
    {
        Plans++;
        _sincePlan = 0f;
        _coinsWas = s.Coins;
        _frogsWas = s.Frogs;
        _curDir = cur;
        _m = Math.Min(s.Frogs, MaxObjects);
        _nc = Math.Min(s.Coins, 63);
        var f0 = _fb[3];
        for (int i = 0; i < _m; i++)
        {
            int b = i * 4;
            f0[b] = s.FrogX[i]; f0[b + 1] = s.FrogY[i]; f0[b + 2] = s.FrogJump[i]; f0[b + 3] = s.FrogAnim[i];
            _fsp[i] = s.FrogSpeed[i];
        }
        for (int i = 0; i < _nc; i++) { _cx[i] = s.CoinX[i]; _cy[i] = s.CoinY[i]; }
        _bv = float.NegativeInfinity;
        _bn = 0;
        float spd = Math.Max(1f, s.Speed);
        _margin = Margin + MarginFrames * spd * _dtAvg;
        for (int d = 0; d < 4; d++)
        {
            BuildCp1(d, spd);
            Seg(0, d, 0, 0f, 0f, spd, 0UL, 0f, 1e6f, f0);
        }
        if (_bn == 0) { _planN = 1; _planDir[0] = cur < 0 ? Right : cur; _planEnd[0] = ReplanEvery; LastWhy = "brak planu"; return; }
        float acc = 0f;
        for (int i = 0; i < _bn; i++) { acc += _bl[i] * Step; _planDir[i] = _bd[i]; _planEnd[i] = acc; }
        _planN = _bn;
        if (_bcol) { Desperate++; LastWhy = "ucieczka bez pewnej drogi"; }
        else if (_bclr < _margin) { Tight++; LastWhy = "ciasno"; }
        else LastWhy = "plan";
    }

    private void BuildCp1(int d, float spd)
    {
        _cp1n = 0;
        foreach (int c in Cp1Base) _cp1[_cp1n++] = c;
        float v = spd * Step;
        for (int i = 0; i < _nc && _cp1n < _cp1.Length; i++)
        {
            float need = Hx[d] != 0f ? _cx[i] * Hx[d] : _cy[i] * Hy[d];
            if (need <= 0f) continue;
            int k = (int)MathF.Round(need / v);
            if (k < 1 || k >= HorizonSteps) continue;
            bool dup = false;
            for (int j = 0; j < _cp1n; j++) if (_cp1[j] == k) { dup = true; break; }
            if (!dup) _cp1[_cp1n++] = k;
        }
    }

    private bool IsCp(int depth, int off)
    {
        if (depth == 0) { for (int i = 0; i < _cp1n; i++) if (_cp1[i] == off) return true; return false; }
        for (int i = 0; i < Cp2.Length; i++) if (Cp2[i] == off) return true;
        return false;
    }

    private static float Clear(float rx, float ry) => MathF.Max(MathF.Abs(rx) - 16f, MathF.Abs(ry) - 10f);

    private void Seg(int depth, int dir, int k0, float px, float py, float spd, ulong got, float val, float clr, float[] fin)
    {
        var f = _fb[depth];
        Array.Copy(fin, f, _m * 4);
        _pd[depth] = dir;
        int n = HorizonSteps;
        float h = Step;
        for (int k = k0; ; k++)
        {
            int off = k - k0;
            if (depth < 2 && off > 0 && k < n && IsCp(depth, off))
            {
                _pl[depth] = off;
                for (int nd = 0; nd < 4; nd++) if (nd != dir) Seg(depth + 1, nd, k, px, py, spd, got, val, clr, f);
            }
            if (k >= n) break;
            float opx = px, opy = py;
            px += Hx[dir] * spd * h;
            py += Hy[dir] * spd * h;
            spd += h;
            for (int i = 0; i < _m; i++)
            {
                int b = i * 4;
                float fx = f[b], fy = f[b + 1], tj = f[b + 2] + h, ta = f[b + 3];
                float ofx = fx, ofy = fy;
                if (tj > 2f) { tj = 0f; ta = 0f; }
                if (ta < 1f)
                {
                    ta += h * 1.5f;
                    if (ta > 1f) ta = 1f;
                    float rx = fx - px, ry = fy - py;
                    float dd = MathF.Sqrt(rx * rx + ry * ry);
                    if (dd > 1e-3f) { float sc = 30f * _fsp[i] * h / dd; fx -= rx * sc; fy -= ry * sc; }
                }
                f[b] = fx; f[b + 1] = fy; f[b + 2] = tj; f[b + 3] = ta;
                float c = Clear(fx - px, fy - py);
                float cm = Clear((fx + ofx) * 0.5f - (px + opx) * 0.5f, (fy + ofy) * 0.5f - (py + opy) * 0.5f);
                if (cm < c) c = cm;
                if (c < clr) clr = c;
            }
            if (clr < 0f)
            {
                _pl[depth] = k + 1 - k0;
                Leaf(depth, -1e6f + k * 1000f + clr, clr, true);
                return;
            }
            for (int i = 0; i < _nc; i++)
            {
                ulong bit = 1UL << i;
                if ((got & bit) != 0) continue;
                if (MathF.Abs(_cx[i] - px) < CoinWindow && MathF.Abs(_cy[i] - py) < CoinWindow)
                {
                    got |= bit;
                    val += 1000f * (1f - 0.35f * k / n);
                }
            }
        }
        _pl[depth] = n - k0;
        float v = val;
        if (clr < _margin) v -= (_margin - clr) * 250f;
        float best = float.MaxValue;
        for (int i = 0; i < _nc; i++)
        {
            if ((got & (1UL << i)) != 0) continue;
            float d = MathF.Max(0f, MathF.Abs(_cx[i] - px) - 6f) + MathF.Max(0f, MathF.Abs(_cy[i] - py) - 6f);
            if (d < best) best = d;
        }
        if (best < float.MaxValue) v -= best / spd * 150f;
        for (int i = 0; i < _m; i++)
        {
            int b = i * 4;
            float c = Clear(f[b] - px, f[b + 1] - py);
            float r = 50f + 12f * _fsp[i];
            if (c < r) v -= (r - c) * 3f;
        }
        if (_pd[0] == _curDir) v += 5f;
        Leaf(depth, v, clr, false);
    }

    private void Leaf(int depth, float v, float clr, bool collided)
    {
        if (v <= _bv) return;
        _bv = v;
        _bn = depth + 1;
        _bclr = clr;
        _bcol = collided;
        for (int i = 0; i <= depth; i++) { _bd[i] = _pd[i]; _bl[i] = _pl[i]; }
    }
}
#endif
