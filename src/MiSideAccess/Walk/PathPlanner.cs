using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Walk;

public sealed class PlanGoal
{
    public string Label;
    public Vector3 Point;
    public float Radius;
    public Func<Vector3, bool> Accept;
    public Func<Vector3, bool> Confirm;
    public float Reach;
    public Func<Vector3, bool> Avoid;
}

public sealed class PlanResult
{
    public bool Success;
    public bool Partial;
    public List<Vector3> Corners = new();
    public float Length;
    public int Queries;
    public int Expanded;
    public float Seconds;
    public string Source;
}

public static class PathPlanner
{
    public const float Cell = 0.1f;
    public const float BodyRadius = 0.25f;
    public static float BodyLow { get; private set; } = 0.31f;
    public static float BodyHigh => CrouchedNow ? _crouchHigh : _standHigh;

    private static float _standHigh = 1.75f, _crouchHigh = 0.95f;
    private static bool _crouchLearned, _crouchWas, _crouchNow;
    private static int _crouchFrame = -1;

    public static bool CrouchedNow
    {
        get
        {
            int f = Time.frameCount;
            if (f == _crouchFrame) return _crouchNow;
            _crouchFrame = f;
            bool c = false;
            try { var pm = WorldRefs.PlayerMove; c = pm != null && pm.needSit; } catch { }
            _crouchNow = c;
            if (c != _crouchWas)
            {
                _crouchWas = c;
                GeometryVersion++;
                ModLog.Line("PATH", c ? $"przysiad: siatka liczy ciało do {_crouchHigh:F2} m" : $"postawa stojąca: siatka liczy ciało do {_standHigh:F2} m");
            }
            return c;
        }
    }
    private static bool _bodyKnown;
    public const float NearRadius = 0.4f;
    public const int ObstacleMask = (1 << 0) | (1 << 2) | (1 << 4) | (1 << 9) | (1 << 14) | (1 << 15);
    public const int FloorMask = (1 << 0) | (1 << 8);
    public const int BudgetPerFrame = 1500;
    private const float CellLife = 10f;
    private const int MaxExpanded = 30000;

    private struct CellInfo
    {
        public byte State;
        public bool Near;
        public bool NearKnown;
        public float FloorY;
        public int Version;
        public float At;
    }

    private static readonly Dictionary<long, CellInfo> Cache = new();
    private static readonly Dictionary<long, float> Marked = new();
    private const float MarkLife = 10f;

    public static int GeometryVersion { get; private set; }

    private static int _queries;
    private static int _queryFrame = -1;

    public static int QueriesThisFrame
    {
        get
        {
            if (Time.frameCount != _queryFrame) { _queryFrame = Time.frameCount; _queries = 0; }
            return _queries;
        }
    }

    private static int _bodyApi;
    private static Il2CppReferenceArray<Collider> _buffer;
    private static string _physReport;

    public static void Reset()
    {
        Cache.Clear();
        Marked.Clear();
        ExtraBlockers.Clear();
        GeometryVersion++;
    }

    public static void Bump(string why, bool clearMarks = false)
    {
        GeometryVersion++;
        if (clearMarks && Marked.Count > 0)
        {
            ModLog.Verbose("PATH", $"znaczniki utknięcia wyczyszczone ({Marked.Count}): {why}");
            Marked.Clear();
        }
        ModLog.Verbose("PATH", $"geometria v{GeometryVersion}: {why}");
    }

    public static void ClearMarks(string why)
    {
        if (Marked.Count == 0) return;
        Bump(why, clearMarks: true);
    }

    public static void MarkBlocked(Vector3 p, float radius)
    {
        int r = Mathf.CeilToInt(radius / Cell);
        int cx = Mathf.RoundToInt(p.x / Cell), cz = Mathf.RoundToInt(p.z / Cell);
        float now = Time.realtimeSinceStartup;
        for (int dx = -r; dx <= r; dx++)
            for (int dz = -r; dz <= r; dz++)
                if (dx * dx + dz * dz <= r * r) Marked[Key(cx + dx, cz + dz)] = now;
        Bump("utknięcie");
    }

    private static bool IsMarked(long k, float now) => Marked.TryGetValue(k, out float at) && now - at < MarkLife;

    private static void LearnBody()
    {
        if (!_crouchLearned && CrouchedNow) LearnCrouch();
        if (_bodyKnown) return;
        try
        {
            var cap = WorldRefs.Capsule;
            var feet = WorldRefs.Feet;
            if (cap == null || !feet.HasValue) return;
            var b = cap.bounds;
            float bottom = b.center.y - b.extents.y - feet.Value.y;
            float top = b.center.y + b.extents.y - feet.Value.y;
            if (top - bottom < 1.5f || top > 2.6f || bottom < -0.3f) return;
            BodyLow = Mathf.Max(0.05f, bottom + 0.1f);
            _standHigh = top;
            _bodyKnown = true;
            GeometryVersion++;
            ModLog.Line("PATH", $"ciało z kapsuły gracza: od {BodyLow:F2} do {_standHigh:F2} m nad podłogą");
        }
        catch (Exception ex) { ModLog.Verbose("PATH", "kapsuła: " + ex.Message); }
    }

    private static void LearnCrouch()
    {
        try
        {
            var cap = WorldRefs.Capsule;
            var feet = WorldRefs.Feet;
            if (cap == null || !feet.HasValue) return;
            var b = cap.bounds;
            float top = b.center.y + b.extents.y - feet.Value.y;
            _crouchLearned = true;
            if (top > 0.5f && top < 1.45f) _crouchHigh = top;
            GeometryVersion++;
            ModLog.Line("PATH", FormattableString.Invariant($"przysiad: kapsuła gracza do {top:F2} m nad podłogą; siatka liczy ciało do {_crouchHigh:F2} m"));
        }
        catch { }
    }

    private static long Key(int x, int z) => ((long)x << 32) | (uint)z;

    public static bool MultiLevel
    {
        get
        {
            try { return Scenes.SceneProfiles.Current?.MultiLevelFloors ?? false; } catch { return false; }
        }
    }

    private static int Level(float y) => Mathf.RoundToInt(y);

    private static long KeyM(int x, int z, int level) =>
        ((long)(x & 0xFFFFFF) << 40) | ((long)(z & 0xFFFFFF) << 16) | (ushort)(level & 0xFFFF);

    private static int Sx24(long v) { int i = (int)(v & 0xFFFFFF); return (i & 0x800000) != 0 ? i - 0x1000000 : i; }
    private static int XM(long k) => Sx24(k >> 40);
    private static int ZM(long k) => Sx24(k >> 16);

    private static void Count(int n = 1)
    {
        int f = Time.frameCount;
        if (f != _queryFrame) { _queryFrame = f; _queries = 0; }
        _queries += n;
        TotalQueries += n;
    }

    public static long TotalQueries { get; private set; }

    public static void Sync()
    {
        try { Physics.SyncTransforms(); } catch { }
    }

    public static string PhysicsReport()
    {
        if (_bodyApi == 0) ProbeBodyApi();
        return _physReport ?? "nieznane";
    }

    private static void ProbeBodyApi()
    {
        var p = (WorldRefs.Feet ?? Vector3.zero) + Vector3.up * 3f;
        try
        {
            _buffer ??= new Il2CppReferenceArray<Collider>(16);
            Physics.OverlapCapsuleNonAlloc(p, p + Vector3.up * 0.5f, 0.1f, _buffer, ObstacleMask, QueryTriggerInteraction.Ignore);
            _bodyApi = 1;
            _physReport = "OverlapCapsuleNonAlloc działa";
        }
        catch (Exception ex1)
        {
            try
            {
                Physics.OverlapBox(p, new Vector3(0.1f, 0.1f, 0.1f), Quaternion.identity, ObstacleMask, QueryTriggerInteraction.Ignore);
                _bodyApi = 2;
                _physReport = $"OverlapCapsuleNonAlloc nie działa ({ex1.GetType().Name}); zapas: OverlapBox";
            }
            catch (Exception ex2)
            {
                _bodyApi = 3;
                _physReport = $"OverlapCapsuleNonAlloc ({ex1.GetType().Name}) i OverlapBox ({ex2.GetType().Name}) nie działają; zapas: CheckCapsule";
            }
        }
        ModLog.Line("PHYS-API", _physReport);
    }

    public static bool BodyFits(Vector3 floor, float radius) => BodyFits(floor, radius, ObstacleMask);

    public static readonly List<Collider> ExtraBlockers = new();

    private static bool HitsExtra(Vector3 p1, Vector3 p2, float radius)
    {
        if (ExtraBlockers.Count == 0) return false;
        float lo = Mathf.Min(p1.y, p2.y) - radius, hi = Mathf.Max(p1.y, p2.y) + radius;
        for (int i = 0; i < ExtraBlockers.Count; i++)
        {
            var c = ExtraBlockers[i];
            try
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                var b = c.bounds;
                if (p1.x < b.min.x - radius || p1.x > b.max.x + radius || p1.z < b.min.z - radius || p1.z > b.max.z + radius) continue;
                if (hi < b.min.y || lo > b.max.y) continue;
                return true;
            }
            catch { }
        }
        return false;
    }

    public static bool BodyFits(Vector3 floor, float radius, int mask)
    {
        if (_bodyApi == 0) ProbeBodyApi();
        LearnBody();
        var p1 = new Vector3(floor.x, floor.y + BodyLow + radius, floor.z);
        var p2 = new Vector3(floor.x, floor.y + BodyHigh - radius, floor.z);
        if (HitsExtra(p1, p2, radius)) return false;
        Count();
        var player = WorldRefs.PlayerObject;
        try
        {
            switch (_bodyApi)
            {
                case 1:
                {
                    int n = Physics.OverlapCapsuleNonAlloc(p1, p2, radius, _buffer, mask, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; i++)
                        if (!IsPlayerPart(_buffer[i], player)) return false;
                    return true;
                }
                case 2:
                {
                    var center = (p1 + p2) * 0.5f;
                    var half = new Vector3(radius, (BodyHigh - BodyLow) * 0.5f, radius);
                    var hits = Physics.OverlapBox(center, half, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
                    if (hits == null) return true;
                    for (int i = 0; i < hits.Length; i++)
                        if (!IsPlayerPart(hits[i], player)) return false;
                    return true;
                }
                default:
                    return !Physics.CheckCapsule(p1, p2, radius, mask, QueryTriggerInteraction.Ignore);
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose("PATH", "ciało: " + ex.Message);
            if (_bodyApi < 3) { _bodyApi++; _physReport += $"; przełączone na API {_bodyApi}"; ModLog.Line("PHYS-API", _physReport); }
            return true;
        }
    }

    public static bool IgnoreForeignScenes;

    private static bool Foreign(Collider c)
    {
        try { int b = c.gameObject.scene.buildIndex; return b >= SceneKind.FirstGameplayIndex && b != SceneKind.BuildIndex; } catch { return false; }
    }

    private static bool IsPlayerPart(Collider c, GameObject player)
    {
        if (c == null) return true;
        if (IgnoreForeignScenes && Foreign(c)) return true;
        try
        {
            if (player == null) return false;
            return c.transform.IsChildOf(player.transform);
        }
        catch { return true; }
    }

    public static float? FloorAt(float x, float z, float feetY)
    {
        Count();
        try
        {
            var origin = new Vector3(x, feetY + 0.5f, z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 1.0f, FloorMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.7f && Mathf.Abs(hit.point.y - feetY) <= 0.3f) return hit.point.y;
            }
        }
        catch { }
        return null;
    }

    private static CellInfo Evaluate(int ix, int iz, float feetY, bool needNear, bool multi = false)
    {
        long k = multi ? KeyM(ix, iz, Level(feetY)) : Key(ix, iz);
        float now = Time.realtimeSinceStartup;
        if (Cache.TryGetValue(k, out var c) && c.Version == GeometryVersion && now - c.At < CellLife)
        {
            if (!needNear || c.NearKnown || c.State != 1) return c;
        }
        else
        {
            c = new CellInfo { Version = GeometryVersion, At = now };
            if (IsMarked(Key(ix, iz), now)) { c.State = 2; Cache[k] = c; return c; }
            float x = ix * Cell, z = iz * Cell;
            var floor = FloorAt(x, z, feetY);
            if (!floor.HasValue) c.State = 3;
            else
            {
                c.FloorY = floor.Value;
                c.State = BodyFits(new Vector3(x, floor.Value, z), BodyRadius) ? (byte)1 : (byte)2;
            }
        }
        if (needNear && c.State == 1 && !c.NearKnown)
        {
            c.NearKnown = true;
            c.Near = !BodyFits(new Vector3(ix * Cell, c.FloorY, iz * Cell), NearRadius);
        }
        Cache[k] = c;
        return c;
    }

    public static bool CellFree(Vector3 p)
    {
        var feet = WorldRefs.Feet ?? p;
        var c = Evaluate(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell), feet.y, false);
        return c.State == 1;
    }

    public static bool StraightClear(Vector3 a, Vector3 b)
    {
        var dir = b - a;
        dir.y = 0f;
        float len = dir.magnitude;
        if (len < 0.05f) return true;
        dir /= len;
        float r = BodyRadius - 0.02f;
        var p1 = new Vector3(a.x, a.y + BodyLow + BodyRadius, a.z);
        var p2 = new Vector3(a.x, a.y + BodyHigh - BodyRadius, a.z);
        if (ExtraBlockers.Count > 0)
            for (float d = 0f; d <= len; d += 0.1f)
                if (HitsExtra(p1 + dir * d, p2 + dir * d, r)) return false;
        Count();
        try
        {
            if (!Physics.CapsuleCast(p1, p2, r, dir, out RaycastHit hit, len, ObstacleMask, QueryTriggerInteraction.Ignore)) return true;
            var player = WorldRefs.PlayerObject;
            return IsPlayerPart(hit.collider, player);
        }
        catch { return false; }
    }

    public sealed class Job
    {
        public readonly PlanGoal Goal;
        public readonly Vector3 Start;
        public PlanResult Result;
        public bool Done => Result != null;

        private readonly float _feetY;
        private readonly PriorityQueue<long, float> _open = new();
        private readonly Dictionary<long, float> _g = new();
        private readonly Dictionary<long, long> _parent = new();
        private readonly HashSet<long> _closed = new();
        private readonly int _version;
        private readonly float _t0;
        private readonly long _q0;
        private int _expanded;
        private long _best;
        private float _bestH = float.MaxValue;
        private readonly int _minX, _maxX, _minZ, _maxZ;
        private readonly bool _multi;

        public Job(Vector3 start, PlanGoal goal)
        {
            Start = start;
            Goal = goal;
            _feetY = start.y;
            _multi = MultiLevel;
            _version = GeometryVersion;
            _t0 = Time.realtimeSinceStartup;
            _q0 = TotalQueries;
            int sx = Mathf.RoundToInt(start.x / Cell), sz = Mathf.RoundToInt(start.z / Cell);
            int gx = Mathf.RoundToInt(goal.Point.x / Cell), gz = Mathf.RoundToInt(goal.Point.z / Cell);
            int pad = Mathf.RoundToInt(8f / Cell);
            _minX = Math.Min(sx, gx) - pad; _maxX = Math.Max(sx, gx) + pad;
            _minZ = Math.Min(sz, gz) - pad; _maxZ = Math.Max(sz, gz) + pad;
            Sync();

            long s = K(sx, sz, _feetY);
            var sc = Evaluate(sx, sz, _feetY, false, _multi);
            if (sc.State != 1)
            {
                bool found = false;
                for (int r = 1; r <= 4 && !found; r++)
                    for (int dx = -r; dx <= r && !found; dx++)
                        for (int dz = -r; dz <= r && !found; dz++)
                        {
                            if (Math.Abs(dx) != r && Math.Abs(dz) != r) continue;
                            if (Evaluate(sx + dx, sz + dz, _feetY, false, _multi).State == 1) { s = K(sx + dx, sz + dz, _feetY); found = true; }
                        }
            }
            _g[s] = 0f;
            _open.Enqueue(s, H(s));
            _best = s;
            _bestH = H(s);
        }

        private long K(int x, int z, float refY) => _multi ? KeyM(x, z, Level(refY)) : Key(x, z);
        private int X(long k) => _multi ? XM(k) : (int)(k >> 32);
        private int Z(long k) => _multi ? ZM(k) : (int)(uint)(k & 0xffffffffL);

        private Vector3 CellPoint(long k)
        {
            var c = Cache.TryGetValue(k, out var ci) ? ci.FloorY : _feetY;
            return new Vector3(X(k) * Cell, c, Z(k) * Cell);
        }

        private float H(long k)
        {
            float dx = X(k) * Cell - Goal.Point.x, dz = Z(k) * Cell - Goal.Point.z;
            return Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - Goal.Radius);
        }

        private static readonly (int dx, int dz, float cost)[] Dirs =
        {
            (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
            (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f),
        };

        public bool Step(int budget)
        {
            if (Result != null) return true;
            if (_version != GeometryVersion)
            {
            }
            int startQueries = QueriesThisFrame;
            while (_open.Count > 0)
            {
                if (QueriesThisFrame - startQueries >= budget) return false;
                if (QueriesThisFrame >= BudgetPerFrame) return false;
                long cur = _open.Dequeue();
                if (_closed.Contains(cur)) continue;
                _closed.Add(cur);
                _expanded++;
                var p = CellPoint(cur);
                if (Goal.Accept(p) && (Goal.Confirm == null || Goal.Confirm(p)))
                {
                    Finish(cur, true, false);
                    return true;
                }
                float h = H(cur);
                if (h < _bestH) { _bestH = h; _best = cur; }
                if (_expanded > MaxExpanded) break;

                int cx = X(cur), cz = Z(cur);
                float gcur = _g[cur];
                bool curAvoided = Goal.Avoid != null && Goal.Avoid(p);
                float refY = _multi ? p.y : _feetY;
                foreach (var (dx, dz, cost) in Dirs)
                {
                    int nx = cx + dx, nz = cz + dz;
                    if (nx < _minX || nx > _maxX || nz < _minZ || nz > _maxZ) continue;
                    long nk = K(nx, nz, refY);
                    if (_closed.Contains(nk)) continue;
                    if (Goal.Avoid != null && !curAvoided && Goal.Avoid(new Vector3(nx * Cell, refY, nz * Cell))) continue;
                    var nc = Evaluate(nx, nz, refY, true, _multi);
                    if (nc.State != 1) continue;
                    if (dx != 0 && dz != 0)
                    {
                        if (Evaluate(cx + dx, cz, refY, false, _multi).State != 1) continue;
                        if (Evaluate(cx, cz + dz, refY, false, _multi).State != 1) continue;
                    }
                    float g = gcur + cost * Cell + (nc.Near ? 0.05f : 0f);
                    if (_g.TryGetValue(nk, out float old) && old <= g) continue;
                    _g[nk] = g;
                    _parent[nk] = cur;
                    _open.Enqueue(nk, g + H(nk));
                }
            }
            Finish(_best, false, true);
            return true;
        }

        private void Finish(long end, bool success, bool partial)
        {
            var cells = new List<Vector3>();
            long k = end;
            int guard = 0;
            while (guard++ < 100000)
            {
                cells.Add(CellPoint(k));
                if (!_parent.TryGetValue(k, out long pk)) break;
                k = pk;
            }
            cells.Reverse();
            var res = new PlanResult
            {
                Success = success,
                Partial = !success && partial && cells.Count > 1,
                Expanded = _expanded,
                Queries = (int)(TotalQueries - _q0),
                Seconds = Time.realtimeSinceStartup - _t0,
                Source = "kratownica",
            };
            res.Corners = Simplify(cells, Goal.Avoid);
            float len = 0f;
            for (int i = 1; i < res.Corners.Count; i++) len += Vector3.Distance(res.Corners[i - 1], res.Corners[i]);
            res.Length = len;
            Result = res;
        }
    }

    private static List<Vector3> Simplify(List<Vector3> cells, Func<Vector3, bool> avoid)
    {
        if (cells.Count <= 2) return new List<Vector3>(cells);
        var corners = new List<Vector3> { cells[0] };
        for (int i = 1; i < cells.Count - 1; i++)
        {
            var a = cells[i] - cells[i - 1];
            var b = cells[i + 1] - cells[i];
            a.y = 0f; b.y = 0f;
            if (Vector3.Cross(a.normalized, b.normalized).sqrMagnitude > 1e-4f || Vector3.Dot(a, b) < 0f)
                corners.Add(cells[i]);
        }
        corners.Add(cells[^1]);

        bool floorCheck = MultiLevel && Junctions.Active;
        var outList = new List<Vector3> { corners[0] };
        int anchor = 0, checks = 0;
        while (anchor < corners.Count - 1)
        {
            int next = anchor + 1;
            for (int j = corners.Count - 1; j > anchor + 1 && checks < 60; j--)
            {
                checks++;
                if (AvoidFree(corners[anchor], corners[j], avoid) && StraightClear(corners[anchor], corners[j])
                    && (!floorCheck || Mathf.Abs(corners[j].y - corners[anchor].y) <= 0.3f || FloorFollows(corners[anchor], corners[j])))
                { next = j; break; }
            }
            outList.Add(corners[next]);
            anchor = next;
        }
        return outList;
    }

    private static bool FloorFollows(Vector3 a, Vector3 b)
    {
        float dx = b.x - a.x, dz = b.z - a.z;
        int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(dx * dx + dz * dz) / Cell));
        float y = a.y;
        for (int i = 1; i <= n; i++)
        {
            float t = (float)i / n;
            var f = FloorAt(a.x + dx * t, a.z + dz * t, y);
            if (!f.HasValue) return false;
            y = f.Value;
        }
        return Mathf.Abs(y - b.y) <= 0.3f;
    }

    private static bool AvoidFree(Vector3 a, Vector3 b, Func<Vector3, bool> avoid)
    {
        if (avoid == null || avoid(a)) return true;
        float dx = b.x - a.x, dz = b.z - a.z;
        int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(dx * dx + dz * dz) / Cell));
        for (int i = 1; i <= n; i++)
            if (avoid(Vector3.Lerp(a, b, (float)i / n))) return false;
        return true;
    }
}
