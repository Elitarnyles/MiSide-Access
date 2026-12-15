#if FULL
namespace MiSideAccess.Scenes.Location19;

internal sealed class ShooterPlanner
{
    public const float ShipSpeed = 0.1f;
    public const float ShipXRange = 0.4f;
    public const float ShipHalfX = 0.085f / 2f;
    public const float WallHalfX = 0.102f / 2f;
    public const float WallHalfZ = 0.020f / 2f;
    public const float Charge = 1f;
    public const float StartDelay = 2f;
    public const float BulletV = 0.5f;
    public const float RayOff = 0.03f;
    public const float ShotCooldown = 1.5f;
    public const float HandXLim = 0.5f;
    public const float HandLerp = 20f;

    public struct Ship
    {
        public bool Alive, Healthy, Right, Flying;
        public float X, Z, BX, BZ;
        public float TShot;
    }

    public struct Wall { public float X, Z; }

    public sealed class State
    {
        public float HandX, TargetX, FingerX, FingerZ;
        public float Cool, TimeStart;
        public float HandBoxCx = -0.001f, HandBoxHx = 0.108f / 2f, HandBoxZmax = -0.02f - 0.012f + 0.116f / 2f;
        public readonly List<Ship> Ships = new();
        public readonly List<Wall> Walls = new();
    }

    public float Margin = 0.035f;
    public float TSlack = 0.10f;
    public float Horizon = 1.6f;
    public float AimTol = 0.022f;

    private float? _prevTarget;
    private int _prevShip = -1;

    public int AimShip { get; private set; } = -1;
    public int Dangers { get; private set; }
    public bool Dodging { get; private set; }

    public void Reset()
    {
        _prevTarget = null;
        _prevShip = -1;
        AimShip = -1;
        Dangers = 0;
        Dodging = false;
    }

    public static float ShipXAt(float x, bool right, float t)
    {
        for (int i = 0; i < 64 && t > 0f; i++)
        {
            if (right)
            {
                float to = ShipXRange - x, d = ShipSpeed * t;
                if (d < to) return x + d;
                t -= to / ShipSpeed; x = ShipXRange; right = false;
            }
            else
            {
                float to = x + ShipXRange, d = ShipSpeed * t;
                if (d < to) return x - d;
                t -= to / ShipSpeed; x = -ShipXRange; right = true;
            }
        }
        return x;
    }

    private readonly List<(float Lo, float Hi, float T1, float T2)> _ds = new();

    private void ComputeDangers(State g)
    {
        _ds.Clear();
        float faceHi = g.HandBoxZmax + RayOff, faceLo = g.HandBoxZmax - RayOff;
        float waitStart = MathF.Max(0f, StartDelay - g.TimeStart);
        foreach (var s in g.Ships)
        {
            if (!s.Alive) continue;
            float bx, bz, tf;
            if (s.Flying) { bx = s.BX; bz = s.BZ; tf = 0f; }
            else
            {
                tf = waitStart + (Charge - s.TShot);
                if (tf > Horizon) continue;
                bx = ShipXAt(s.X, s.Right, tf); bz = s.Z;
            }
            if (bz < faceLo) continue;
            bool blocked = false;
            foreach (var w in g.Walls)
                if (MathF.Abs(bx - w.X) < WallHalfX - 0.006f && g.HandBoxZmax < w.Z && w.Z < bz - 0.005f) { blocked = true; break; }
            if (blocked) continue;
            float t1 = tf + (bz - faceHi) / BulletV - TSlack;
            float t2 = tf + (bz - faceLo) / BulletV + TSlack;
            if (t2 < 0f || t1 > Horizon) continue;
            float lo = bx - g.HandBoxCx - g.HandBoxHx - Margin;
            float hi = bx - g.HandBoxCx + g.HandBoxHx + Margin;
            _ds.Add((lo, hi, t1, t2));
        }
        Dangers = _ds.Count;
    }

    private (float Hard, float Soft) Exposure(float h0, float t0, float x, float dt)
    {
        float m = Margin, sl = TSlack;
        float step = MathF.Max(dt, 1f / 60f);
        float f = 1f - MathF.Pow(1f - MathF.Min(1f, HandLerp * dt), step / dt);
        float h = h0, tgt = t0, tau = 0f, hard = 0f, soft = 0f;
        bool settled = false;
        while (tau < Horizon)
        {
            float a, b, nxt;
            if (settled) { a = b = x; nxt = Horizon; }
            else
            {
                float hp = h;
                h = h + (tgt - h) * f;
                tgt = x;
                if (hp <= h) { a = hp; b = h; } else { a = h; b = hp; }
                nxt = tau + step;
                settled = MathF.Abs(h - x) < 0.0005f && MathF.Abs(hp - h) < 0.0005f;
            }
            foreach (var (lo, hi, t1, t2) in _ds)
            {
                float ov = MathF.Min(nxt, t2) - MathF.Max(tau, t1);
                if (ov > 0f && !(b < lo || a > hi))
                {
                    soft += ov;
                    float hov = MathF.Min(nxt, t2 - sl) - MathF.Max(tau, t1 + sl);
                    if (hov > 0f && !(b < lo + m || a > hi - m)) hard += hov;
                }
            }
            tau = nxt;
        }
        return (hard, soft);
    }

    public static int LaneFirst(State g, float fx)
    {
        float fz = g.FingerZ;
        float best = float.PositiveInfinity;
        int kind = -1;
        foreach (var w in g.Walls)
            if (MathF.Abs(fx - w.X) < WallHalfX + 0.004f && w.Z - WallHalfZ > fz && w.Z < best) { best = w.Z; kind = -2; }
        for (int i = 0; i < g.Ships.Count; i++)
        {
            var s = g.Ships[i];
            if (!s.Alive) continue;
            if (MathF.Abs(fx - s.X) < ShipHalfX && s.Z > fz && s.Z < best) { best = s.Z; kind = i; }
        }
        return kind;
    }

    public static float ReadyIn(State g) => MathF.Max(0f, MathF.Max(ShotCooldown - g.Cool, StartDelay - g.TimeStart));

    public (float Mouse, bool Click) Decide(State g, float dt)
    {
        if (dt <= 0f) dt = 1f / 60f;
        ComputeDangers(g);
        float hx = g.HandX, t0 = g.TargetX;
        float fo = g.FingerX - g.HandX;
        float readyIn = ReadyIn(g);
        float? desired = null;
        float best = 1e9f;
        int pick = -1;
        for (int i = 0; i < g.Ships.Count; i++)
        {
            var s = g.Ships[i];
            if (!s.Alive) continue;
            float sx = ShipXAt(s.X, s.Right, readyIn + 0.02f);
            float ax = sx - fo;
            if (MathF.Abs(ax) > HandXLim - 0.01f) continue;
            int first = LaneFirst(g, sx);
            if (first < 0) continue;
            float cost = MathF.Abs(ax - hx) + (first == i ? 0f : 0.05f) - (i == _prevShip ? 0.08f : 0f);
            if (cost < best) { best = cost; desired = ax; pick = i; }
        }
        _prevShip = pick;
        AimShip = pick;
        float want = desired ?? _prevTarget ?? t0;
        var (hd0, sf0) = Exposure(hx, t0, want, dt);
        float target;
        if (hd0 == 0f && sf0 == 0f) { target = want; Dodging = false; }
        else
        {
            float bestc = float.PositiveInfinity, bx = want;
            int n = (int)MathF.Round(2f * HandXLim / 0.01f);
            for (int k = 0; k <= n; k++)
            {
                float x = -HandXLim + k * 0.01f;
                var (hd, sf) = Exposure(hx, t0, x, dt);
                float cost = 1000f * hd + 100f * sf + MathF.Abs(x - want) + (_prevTarget.HasValue ? 0.15f * MathF.Abs(x - _prevTarget.Value) : 0f);
                if (cost < bestc) { bestc = cost; bx = x; }
            }
            target = bx;
            Dodging = MathF.Abs(target - want) > 0.005f;
        }
        _prevTarget = target;
        float mouse = target - t0;
        bool click = false;
        if (readyIn <= 0f)
        {
            int first = LaneFirst(g, g.FingerX);
            if (first >= 0 && MathF.Abs(g.FingerX - g.Ships[first].X) < AimTol) click = true;
        }
        return (mouse, click);
    }
}
#endif
