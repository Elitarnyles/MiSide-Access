#if FULL
namespace MiSideAccess.Scenes.Location11;

internal readonly struct SV
{
    public readonly double X, Y, Z;
    public SV(double x, double y, double z) { X = x; Y = y; Z = z; }
    public static SV operator +(SV a, SV b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static SV operator -(SV a, SV b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static SV operator *(SV a, double k) => new(a.X * k, a.Y * k, a.Z * k);
    public double Dot(SV b) => X * b.X + Y * b.Y + Z * b.Z;
    public double Len => Math.Sqrt(X * X + Y * Y + Z * Z);
    public double LenXZ => Math.Sqrt(X * X + Z * Z);
    public SV Norm { get { double l = Len; return l > 1e-9 ? new SV(X / l, Y / l, Z / l) : new SV(0, 0, 1); } }
    public static readonly SV Zero = new(0, 0, 0);
}

internal enum ShooterKind { Fight = 0, Shooter = 1, Healer = 2, Boss = 3 }

internal struct ShotHit
{
    public int Target;
    public bool Head;
    public double Mult;
    public bool Shield;
    public bool Hit => Target >= 0;
    public static ShotHit Miss => new() { Target = -1 };
}

internal interface IShooterWorld
{
    ShotHit Shot(SV eye, SV dir);
}

internal sealed class ShooterAutoCore
{
    public sealed class Enemy
    {
        public int Id;
        public ShooterKind Kind;
        public SV Feet, Vel;
        public SV[] Aim = Array.Empty<SV>();
        public bool Aggressive;
        public double Health;
        public int Shield;
    }

    public sealed class Input
    {
        public SV Eye, Feet, Vel;
        public double RotX, RotY;
        public double ParentYaw;
        public double NoiseX, NoiseY;
        public bool CanRotate = true, ShotReady = true;
        public double Dt = 1.0 / 60;
        public IShooterWorld World;
        public readonly List<Enemy> Enemies = new();
    }

    public struct Output
    {
        public double MouseX, MouseY, Horizontal, Vertical;
        public bool Click;
        public int Target;
        public bool Head;
        public string Why;
    }

    public double Gain;
    public int GainSamples;
    public double LeadTime;
    public SV Anchor;
    public bool HasAnchor;
    public double AnchorRadius = 0.9;

    public int Shots, Probes;
    private double _lastAxisX, _lastRotX;
    private bool _haveLast;
    private int _lastTarget = -1;

    public void Reset() { _haveLast = false; _lastAxisX = 0; _lastTarget = -1; }

    public static double Wrap(double a) { a %= 360.0; if (a > 180) a -= 360; if (a < -180) a += 360; return a; }

    public static (double Yaw, double Pitch) Angles(SV dir, double parentYaw)
    {
        double yaw = Math.Atan2(dir.X, dir.Z) * 180.0 / Math.PI - parentYaw;
        double pitch = -Math.Atan2(dir.Y, Math.Sqrt(dir.X * dir.X + dir.Z * dir.Z)) * 180.0 / Math.PI;
        return (Wrap(yaw), pitch);
    }

    public static SV Dir(double rotX, double rotY, double parentYaw)
    {
        double y = (rotX + parentYaw) * Math.PI / 180.0, p = rotY * Math.PI / 180.0;
        return new SV(Math.Cos(p) * Math.Sin(y), -Math.Sin(p), Math.Cos(p) * Math.Cos(y));
    }

    private static int Rank(Enemy e, SV feet)
    {
        double d = (e.Feet - feet).LenXZ;
        return e.Kind switch
        {
            ShooterKind.Shooter => e.Aggressive ? 0 : 3,
            ShooterKind.Fight => d < 14 ? 1 : 3,
            ShooterKind.Boss => d < 18 ? 1 : 3,
            _ => 2,
        };
    }

    public Output Frame(Input s)
    {
        var o = new Output { Target = -1, Why = "-" };
        if (_haveLast && Math.Abs(_lastAxisX) > 1e-3)
        {
            double d = Wrap(s.RotX - _lastRotX);
            if (Math.Abs(d) > 1e-4)
            {
                double g = d / _lastAxisX;
                if (g > 1e-3 && g < 1000)
                {
                    Gain = GainSamples == 0 ? g : Gain + (g - Gain) / Math.Min(GainSamples + 1, 20);
                    GainSamples++;
                }
            }
        }
        _haveLast = true;
        _lastRotX = s.RotX;
        _lastAxisX = 0;
        if (!HasAnchor) { Anchor = s.Feet; HasAnchor = true; }
        Move(s, ref o);

        if (Gain <= 0)
        {
            if (s.CanRotate) { o.MouseX = 1.0; _lastAxisX = 1.0; Probes++; o.Why = "próba czułości"; }
            return o;
        }

        Enemy best = null; SV bestDir = SV.Zero; bool bestHead = false; int bestRank = int.MaxValue; double bestD = double.MaxValue;
        Enemy look = null; double lookScore = double.MaxValue; SV lookDir = SV.Zero;
        var curDir = Dir(s.RotX + s.NoiseX, s.RotY + s.NoiseY, s.ParentYaw);
        foreach (var e in s.Enemies)
        {
            if (e.Health <= 0) continue;
            int r = Rank(e, s.Feet);
            double dist = (e.Feet - s.Feet).Len;
            SV lead = e.Vel * LeadTime;
            bool found = false; SV dirFound = SV.Zero; bool head = false;
            if (r < bestRank || (r == bestRank && dist < bestD))
            {
                foreach (var a in e.Aim)
                {
                    var dir = (a + lead - s.Eye).Norm;
                    if (!s.CanRotate) dir = curDir;
                    var hit = s.World.Shot(s.Eye, dir);
                    if (hit.Target == e.Id) { found = true; dirFound = dir; head = hit.Head; break; }
                    if (!s.CanRotate) break;
                }
            }
            if (found)
            {
                best = e; bestDir = dirFound; bestHead = head; bestRank = r; bestD = dist;
            }
            double ls = r * 1000 + dist;
            if (ls < lookScore && e.Aim.Length > 0) { lookScore = ls; look = e; lookDir = (e.Aim[0] + lead - s.Eye).Norm; }
        }
        SV want;
        if (best != null) { want = bestDir; o.Target = best.Id; o.Head = bestHead; o.Why = (bestHead ? "głowa " : "tułów ") + best.Kind; }
        else if (look != null) { want = lookDir; o.Why = "obrót ku " + look.Kind; }
        else { o.Why = "czeka"; return o; }

        if (s.CanRotate)
        {
            var (yaw, pitch) = Angles(want, s.ParentYaw);
            double ry = Math.Max(-89, Math.Min(89, pitch - s.NoiseY));
            o.MouseX = Wrap(yaw - s.NoiseX - s.RotX) / Gain;
            o.MouseY = -(ry - s.RotY) / Gain;
            _lastAxisX = o.MouseX;
        }
        if (best != null && s.ShotReady)
        {
            o.Click = true;
            Shots++;
        }
        _lastTarget = o.Target;
        return o;
    }

    private void Move(Input s, ref Output o)
    {
        var d = Anchor - s.Feet;
        double dist = d.LenXZ;
        if (dist <= AnchorRadius || s.Vel.LenXZ > 3.0) return;
        double yaw = (s.RotX + s.ParentYaw) * Math.PI / 180.0;
        double fx = Math.Sin(yaw), fz = Math.Cos(yaw);
        double rx = fz, rz = -fx;
        double v = (d.X * fx + d.Z * fz) / dist, h = (d.X * rx + d.Z * rz) / dist;
        o.Vertical = v; o.Horizontal = h;
    }
}

internal sealed class ShooterRetryFlow
{
    public enum St { Idle, Playing, Exiting, WaitWalk, Loading, Starting, Stopped }
    public enum Act { None, HitRetry, HitKeep, HitManual, HitGiveUp, Exit, Click, Kick, Stuck }

    public const int MaxAttempts = 8;
    public const double ExitTimeout = 20, WalkTimeout = 25, LoadTimeout = 60, StartTimeout = 20;
    public const double WalkSettle = 1.0;
    public const double KickFirst = 0.6, KickSecond = 3.5;

    public sealed class In
    {
        public double Now;
        public bool Game;
        public bool StartScreen, InGame, Finished;
        public double CountDamage;
        public bool Auto;
        public bool RetryOn, Miss23, Miss24;
        public bool WalkFree;
        public bool Clickable;
    }

    public St State { get; private set; } = St.Idle;
    public int Attempt { get; private set; }
    public string StuckAt { get; private set; }
    private double _at, _freeAt = -1;
    private int _kicks;
    private bool _hitSeen, _hitManual, _final;

    public bool Retrying => State is St.Exiting or St.WaitWalk or St.Loading or St.Starting;

    public bool? Choice { get; private set; }
    public bool Will(bool setting) => Choice ?? setting;
    public void Toggle(bool setting) => Choice = !Will(setting);
    public void GameGone() { if (!Retrying) Choice = null; }

    public void Reset() { State = St.Idle; Attempt = 0; StuckAt = null; _hitSeen = _hitManual = _final = false; _kicks = 0; Choice = null; }

    public void Attached(double now)
    {
        _hitSeen = _hitManual = false;
        if (State is St.Loading or St.Starting) return;
        State = St.Playing; Attempt = 1; StuckAt = null; _final = false;
    }

    public Act Step(In s)
    {
        double since = s.Now - _at;
        if (Retrying && !s.Auto && State != St.Exiting)
        {
            StuckAt = null;
            State = s.Game && (State is St.Loading or St.Starting) ? St.Playing : St.Idle;
            _hitSeen = _hitManual = false;
            return Act.None;
        }
        switch (State)
        {
            case St.Playing:
                if (!s.Game) { State = St.Idle; return Act.None; }
                if (_hitManual && s.Auto) _hitSeen = _hitManual = false;
                if (_hitSeen || !s.InGame || s.Finished || Math.Floor(s.CountDamage) < 1) return Act.None;
                _hitSeen = true;
                if (!s.Miss24) return Act.None;
                if (!s.Auto) { _hitManual = true; return Act.HitManual; }
                if (!s.RetryOn) return Act.HitKeep;
                if (Attempt < MaxAttempts) { State = St.Exiting; _at = s.Now; _final = false; return Act.HitRetry; }
                if (s.Miss23) return Act.HitKeep;
                State = St.Exiting; _at = s.Now; _final = true; return Act.HitGiveUp;
            case St.Exiting:
                if (!s.Game) { State = _final ? St.Idle : St.WaitWalk; _at = s.Now; _freeAt = -1; return Act.None; }
                if (since > ExitTimeout) return Stuck("wyjście");
                return Act.None;
            case St.WaitWalk:
                if (s.Game) { State = St.Idle; return Act.None; }
                if (s.WalkFree && s.Clickable)
                {
                    if (_freeAt < 0) _freeAt = s.Now;
                    if (s.Now - _freeAt >= WalkSettle) { State = St.Loading; _at = s.Now; _freeAt = -1; Attempt++; return Act.Click; }
                }
                else _freeAt = -1;
                if (since > WalkTimeout) return Stuck("wstawanie");
                return Act.None;
            case St.Loading:
                if (s.InGame) { State = St.Playing; return Act.None; }
                if (s.StartScreen) { State = St.Starting; _at = s.Now; _kicks = 0; return Act.None; }
                if (since > LoadTimeout) return Stuck("ładowanie");
                return Act.None;
            case St.Starting:
                if (s.InGame) { State = St.Playing; return Act.None; }
                if (!s.Game) return Stuck("start");
                if (s.StartScreen && ((_kicks == 0 && since >= KickFirst) || (_kicks == 1 && since >= KickSecond))) { _kicks++; return Act.Kick; }
                if (since > StartTimeout) return Stuck("start");
                return Act.None;
        }
        return Act.None;
    }

    private Act Stuck(string where) { State = St.Stopped; StuckAt = where; return Act.Stuck; }
}
#endif
