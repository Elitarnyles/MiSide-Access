using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using UnityEngine;

namespace MiSideAccess.Walk;

public sealed class GameWayGoal
{
    public string Key;
    public Vector3 Point;
    public float Radius = 0.3f;
    public Collider Zone;
    public DoorDef Door;
    public Vector3? LookAt;
    public string ArrivedText;
#if FULL
    public Func<Target> Use;
#endif
}

public static class GameWay
{
    public sealed class Station
    {
        public Vector3 Point;
        public Relocations.Portal Portal;
        public Vector3 Cross;
        public readonly List<WayPieces.P> Path = new();
    }

    public sealed class Piece
    {
        public Vector3 Point;
        public WayPieces.Band Band;
    }

    public static List<Piece> Pieces(Station st, out string note)
    {
        note = null;
        if (st == null || !WayPieces.Needed(st.Path, out float chain, out float straight)) return null;
        var cuts = WayPieces.Cuts(st.Path);
        var res = new List<Piece>(cuts.Count);
        int from = 0;
        foreach (int c in cuts)
        {
            var q = st.Path[c];
            res.Add(new Piece { Point = new Vector3(q.X, q.Y, q.Z), Band = new WayPieces.Band(st.Path, from, c) });
            from = c;
        }
        note = $"droga odcinka {chain:F1} m, prosto {straight:F1} m, kawałków {res.Count}";
        return res;
    }

    public sealed class Route
    {
        public string GoalKey;
        public Vector3 From;
        public readonly List<Station> Stations = new();
        public float Length;
        public Vector3 Ahead;
        public int Portals;
        public float At;
        public bool Found;
        public int Nodes;
    }

    private const float G = 0.125f;
    private const float TouchR = 0.3f;
    private const int MaxNodes = 20000;

    private static readonly Dictionary<long, float> Eval = new();
    private static float _evalAt = float.NegativeInfinity;
    private static int _evalVersion = -1;

    private sealed class Node { public float Y, Cost; public long Parent; public bool ViaPortal; public int Portal; public Vector3 Touch; }

    private sealed class Search
    {
        public GameWayGoal Goal;
        public Vector3 Start;
        public List<Relocations.Portal> Portals;
        public Bounds[] Bounds;
        public Bounds? GoalZone;
        public int Touches, Landed, LandFailed, Skips;
        public float Closest = float.MaxValue;
        public Vector3 ClosestAt;
        public readonly HashSet<int> PortalsUsed = new();
        public string FirstFail;
        public readonly Dictionary<long, Node> Nodes = new();
        public readonly PriorityQueue<long, float> Open = new();
        public readonly HashSet<long> Closed = new();
        public long GoalKey = long.MinValue;
        public bool Done;
        public float At;
        public int Serial;
    }

    private static Search _search;
    private static readonly Dictionary<string, Route> Cache = new();
    private static int _relocSeen;
    private static bool _portalsLogged;
    private static int _dumps;

    public static void Reset()
    {
        Eval.Clear();
        Cache.Clear();
        _search = null;
        _relocSeen = Relocations.Serial;
    }

    private static long K(int x, int z, int b) => ((long)(x & 0xFFFFFF) << 40) | ((long)(z & 0xFFFFFF) << 16) | (ushort)(b & 0xFFFF);
    private static int Sx24(long v) { int i = (int)(v & 0xFFFFFF); return (i & 0x800000) != 0 ? i - 0x1000000 : i; }
    private static int KX(long k) => Sx24(k >> 40);
    private static int KZ(long k) => Sx24(k >> 16);
    private static int Level(float y) => Mathf.RoundToInt(y * 2f);
    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static float? Walkable(int ix, int iz, float refY)
    {
        long k = K(ix, iz, Mathf.RoundToInt(refY * 4f));
        if (Eval.TryGetValue(k, out float v)) return float.IsNaN(v) ? null : v;
        float? f = PathPlanner.FloorAt(ix * G, iz * G, refY);
        float res = float.NaN;
        if (f.HasValue && PathPlanner.BodyFits(new Vector3(ix * G, f.Value, iz * G), PathPlanner.BodyRadius - 0.03f)) res = f.Value;
        Eval[k] = res;
        return float.IsNaN(res) ? null : res;
    }

    public static bool Touches(Bounds b, Vector3 floor, float r = TouchR)
    {
        float dx = Mathf.Max(0f, Mathf.Max(b.min.x - floor.x, floor.x - b.max.x));
        float dz = Mathf.Max(0f, Mathf.Max(b.min.z - floor.z, floor.z - b.max.z));
        if (dx * dx + dz * dz > r * r) return false;
        return floor.y + 0.1f < b.max.y && floor.y + 1.9f > b.min.y;
    }

    public static bool TouchesZone(Collider zone, Vector3 floor, float r = TouchR)
    {
        if (zone == null) return false;
        Bounds b;
        try { b = zone.bounds; } catch { return false; }
        if (!Touches(b, floor, r)) return false;
#if FULL
        try
        {
            float y = Mathf.Clamp(b.center.y, floor.y + 0.1f, floor.y + 1.9f);
            var q = new Vector3(floor.x, y, floor.z);
            Vector3 cp;
            var box = zone.TryCast<BoxCollider>();
            if (box != null)
            {
                var t = box.transform;
                var lp = t.InverseTransformPoint(q) - box.center;
                var he = box.size * 0.5f;
                var cl = new Vector3(Mathf.Clamp(lp.x, -he.x, he.x), Mathf.Clamp(lp.y, -he.y, he.y), Mathf.Clamp(lp.z, -he.z, he.z));
                cp = t.TransformPoint(cl + box.center);
            }
            else cp = zone.ClosestPoint(q);
            float fx = cp.x - q.x, fz = cp.z - q.z;
            return fx * fx + fz * fz <= r * r && cp.y > floor.y + 0.05f && cp.y < floor.y + 1.95f;
        }
        catch { return true; }
#else
        return true;
#endif
    }

    private static int TouchedPortal(Bounds[] bounds, Vector3 floor)
    {
        for (int i = 0; i < bounds.Length; i++)
            if (Touches(bounds[i], floor)) return i;
        return -1;
    }

    private static Bounds[] BoundsOf(IReadOnlyList<Relocations.Portal> portals)
    {
        var b = new Bounds[portals.Count];
        for (int i = 0; i < portals.Count; i++)
        {
            try { b[i] = portals[i].Zone.bounds; }
            catch { b[i] = new Bounds(new Vector3(0f, -9999f, 0f), Vector3.zero); }
        }
        return b;
    }

    private static Bounds[] _zoneBounds = Array.Empty<Bounds>();
    private static float _zoneBoundsAt = float.NegativeInfinity;

    public static bool InPortalZone(Vector3 floor)
    {
        float now = Time.realtimeSinceStartup;
        if (now - _zoneBoundsAt > 1f || now < _zoneBoundsAt) { _zoneBoundsAt = now; _zoneBounds = BoundsOf(Relocations.All); }
        foreach (var b in _zoneBounds)
            if (Touches(b, floor, TouchR + 0.05f)) return true;
        return false;
    }

    public static void Request(GameWayGoal goal, Vector3 feet)
    {
        float nowE = Time.realtimeSinceStartup;
        if (nowE - _evalAt > 3f || _evalVersion != PathPlanner.GeometryVersion)
        {
            Eval.Clear();
            _evalAt = nowE;
            _evalVersion = PathPlanner.GeometryVersion;
        }
        var s = new Search { Goal = goal, Start = feet, Portals = Relocations.All.ToList(), At = Time.realtimeSinceStartup, Serial = Relocations.Serial };
        s.Bounds = BoundsOf(s.Portals);
        try { if (goal.Zone != null) s.GoalZone = goal.Zone.bounds; } catch { }
        int ix = Mathf.RoundToInt(feet.x / G), iz = Mathf.RoundToInt(feet.z / G);
        for (int r = 0; r <= 4 && s.Nodes.Count == 0; r++)
            for (int dx = -r; dx <= r && s.Nodes.Count == 0; dx++)
                for (int dz = -r; dz <= r && s.Nodes.Count == 0; dz++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    var f = Walkable(ix + dx, iz + dz, feet.y);
                    if (!f.HasValue) continue;
                    long k = K(ix + dx, iz + dz, Level(f.Value));
                    s.Nodes[k] = new Node { Y = f.Value, Cost = Flat(feet, new Vector3((ix + dx) * G, 0f, (iz + dz) * G)), Parent = long.MinValue };
                    s.Open.Enqueue(k, s.Nodes[k].Cost);
                }
        if (s.Nodes.Count == 0)
        {
            s.Done = true;
            ModLog.Line("WAY", $"{goal.Key}: brak wolnej komórki przy stopach {feet.x:F2};{feet.y:F2};{feet.z:F2}");
        }
        _search = s;
        Finish(s, steps: 0);
    }

    public static bool Searching(string key) => _search != null && !_search.Done && _search.Goal.Key == key;

    public static Route Last(string key) => Cache.TryGetValue(key, out var r) ? r : null;

    public static void Tick()
    {
        var s = _search;
        if (s == null || s.Done) return;
        PathPlanner.Sync();
        int steps = 0;
        int start = PathPlanner.QueriesThisFrame;
        while (s.Open.Count > 0 && !s.Done)
        {
            if (PathPlanner.QueriesThisFrame - start >= 1000 || PathPlanner.QueriesThisFrame >= PathPlanner.BudgetPerFrame) return;
            if (++steps > 800) return;
            long cur = s.Open.Dequeue();
            if (!s.Closed.Add(cur)) continue;
            var n = s.Nodes[cur];
            var p = new Vector3(KX(cur) * G, n.Y, KZ(cur) * G);
            if (Accept(s, p)) { s.GoalKey = cur; break; }
            float dg = Flat(p, s.Goal.Point) + Mathf.Abs(p.y - s.Goal.Point.y);
            if (dg < s.Closest) { s.Closest = dg; s.ClosestAt = p; }
            if (s.Closed.Count > MaxNodes) break;
            int cx = KX(cur), cz = KZ(cur);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int sx = dx, sz = dz;
                    var f = Walkable(cx + dx, cz + dz, n.Y);
                    if (!f.HasValue)
                    {
                        if (dx != 0 && dz != 0) continue;
                        for (int k = 2; k <= 3 && !f.HasValue; k++)
                        {
                            var fk = Walkable(cx + dx * k, cz + dz * k, n.Y);
                            if (fk.HasValue && Mathf.Abs(fk.Value - n.Y) <= 0.18f * k) { f = fk; sx = dx * k; sz = dz * k; }
                        }
                        if (!f.HasValue) continue;
                        s.Skips++;
                    }
                    if (dx != 0 && dz != 0 && (!Walkable(cx + dx, cz, n.Y).HasValue || !Walkable(cx, cz + dz, n.Y).HasValue)) continue;
                    var np = new Vector3((cx + sx) * G, f.Value, (cz + sz) * G);
                    float step = (dx != 0 && dz != 0 ? 1.4142f : Mathf.Max(Mathf.Abs(sx), Mathf.Abs(sz))) * G;
                    int portal = TouchedPortal(s.Bounds, np);
                    if (portal >= 0)
                    {
                        var mapped = Relocations.Map(s.Portals[portal], np);
                        s.Touches++;
                        if (!Land(mapped, s.Bounds, out long lk, out float ly))
                        {
                            s.LandFailed++;
                            s.FirstFail ??= $"{s.Portals[portal].Name}: {np.x:F2};{np.y:F2};{np.z:F2} -> {mapped.x:F2};{mapped.y:F2};{mapped.z:F2}";
                            continue;
                        }
                        s.Landed++;
                        s.PortalsUsed.Add(portal);
                        Push(s, lk, ly, n.Cost + step, cur, true, portal, np);
                        continue;
                    }
                    Push(s, K(cx + sx, cz + sz, Level(f.Value)), f.Value, n.Cost + step, cur, false, -1, default, np);
                }
        }
        Finish(s, steps);
    }

    private static void Push(Search s, long k, float y, float cost, long parent, bool via, int portal, Vector3 touch, Vector3? at = null)
    {
        if (s.Closed.Contains(k)) return;
        if (s.Nodes.TryGetValue(k, out var old) && old.Cost <= cost) return;
        s.Nodes[k] = new Node { Y = y, Cost = cost, Parent = parent, ViaPortal = via, Portal = portal, Touch = touch };
        float h = 0f;
        if (at.HasValue && s.Portals.Count == 0)
        {
            if (s.Goal.Zone == null) h = Mathf.Max(0f, Flat(at.Value, s.Goal.Point) - s.Goal.Radius - 0.15f);
            else if (s.GoalZone.HasValue) h = Mathf.Max(0f, Flat(at.Value, Geo.ClampToBox(s.GoalZone.Value, at.Value)) - 0.15f);
        }
        s.Open.Enqueue(k, cost + h);
    }

    private static bool Land(Vector3 mapped, Bounds[] bounds, out long key, out float y)
    {
        key = 0; y = 0f;
        int ix = Mathf.RoundToInt(mapped.x / G), iz = Mathf.RoundToInt(mapped.z / G);
        for (int r = 0; r <= 4; r++)
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    var f = Walkable(ix + dx, iz + dz, mapped.y);
                    if (!f.HasValue) continue;
                    var p = new Vector3((ix + dx) * G, f.Value, (iz + dz) * G);
                    if (TouchedPortal(bounds, p) >= 0) continue;
                    key = K(ix + dx, iz + dz, Level(f.Value));
                    y = f.Value;
                    return true;
                }
        return false;
    }

    private static bool Accept(Search s, Vector3 p)
    {
        var g = s.Goal;
        if (g.Zone != null) return s.GoalZone.HasValue && Touches(s.GoalZone.Value, p, 0.15f) && TouchesZone(g.Zone, p, 0.15f);
        return Flat(p, g.Point) <= g.Radius + 0.15f && Mathf.Abs(p.y - g.Point.y) <= 0.6f;
    }

    private static void Finish(Search s, int steps)
    {
        bool exhausted = s.Open.Count == 0 || s.Closed.Count > MaxNodes;
        if (s.GoalKey == long.MinValue && !exhausted && !s.Done) return;
        s.Done = true;
        var route = new Route { GoalKey = s.Goal.Key, From = s.Start, At = Time.realtimeSinceStartup, Nodes = s.Closed.Count };
        if (s.GoalKey != long.MinValue)
        {
            route.Found = true;
            var chain = new List<long>();
            long k = s.GoalKey;
            int guard = 0;
            while (k != long.MinValue && guard++ < MaxNodes + 10)
            {
                chain.Add(k);
                k = s.Nodes[k].Parent;
            }
            chain.Reverse();
            Vector3 prev = s.Start;
            float len = 0f;
            bool aheadSet = false;
            var seg = new List<WayPieces.P>();
            for (int i = 0; i < chain.Count; i++)
            {
                var n = s.Nodes[chain[i]];
                var p = new Vector3(KX(chain[i]) * G, n.Y, KZ(chain[i]) * G);
                if (n.ViaPortal && i > 0)
                {
                    var portal = s.Portals[n.Portal];
                    var before = new Vector3(KX(chain[i - 1]) * G, s.Nodes[chain[i - 1]].Y, KZ(chain[i - 1]) * G);
                    Vector3 cross = n.Touch - before;
                    try
                    {
                        var c = Geo.ClampToBox(portal.Zone.bounds, before);
                        var d = c - before;
                        d.y = 0f;
                        if (d.sqrMagnitude > 0.0025f) cross = d;
                    }
                    catch { }
                    cross.y = 0f;
                    var ps = new Station { Point = before, Portal = portal, Cross = cross.sqrMagnitude > 1e-4f ? cross.normalized : Vector3.forward };
                    ps.Path.AddRange(seg);
                    route.Stations.Add(ps);
                    seg.Clear();
                    seg.Add(new WayPieces.P(p.x, p.y, p.z));
                    route.Portals++;
                    if (!aheadSet) { route.Ahead = before; aheadSet = true; }
                    len += G;
                    prev = p;
                    continue;
                }
                seg.Add(new WayPieces.P(p.x, p.y, p.z));
                len += Flat(prev, p);
                prev = p;
                if (!aheadSet && len >= 1.5f) { route.Ahead = p; aheadSet = true; }
            }
            var last = chain[^1];
            var lp = new Vector3(KX(last) * G, s.Nodes[last].Y, KZ(last) * G);
            var end = s.Goal.Zone != null ? lp : s.Goal.Point;
            var fs = new Station { Point = end, Portal = null };
            fs.Path.AddRange(seg);
            route.Stations.Add(fs);
            if (!aheadSet) route.Ahead = end;
            route.Length = len;
        }
        Cache[s.Goal.Key] = route;
        float ms = (Time.realtimeSinceStartup - s.At) * 1000f;
        ModLog.Line("WAY", route.Found
            ? $"{s.Goal.Key}: droga {route.Length:F1} m, przejść {route.Portals}, odcinków {route.Stations.Count}, komórek {route.Nodes}, {ms:F0} ms; start {s.Start.x:F2};{s.Start.y:F2};{s.Start.z:F2}"
              + (Settings.DevWalkRun.Value ? " | " + string.Join(" > ", route.Stations.Select(st => $"{st.Point.x:F2};{st.Point.y:F2};{st.Point.z:F2}{(st.Portal != null ? " [przejście " + st.Portal.Name + "]" : string.Empty)}")) : string.Empty)
            : $"{s.Goal.Key}: brak drogi (komórek {route.Nodes}, {ms:F0} ms); start {s.Start.x:F2};{s.Start.y:F2};{s.Start.z:F2}");
        ModLog.Line("WAY", $"{s.Goal.Key}: stref przeniesienia {s.Portals.Count} (użytych {s.PortalsUsed.Count}), dotknięć {s.Touches}, lądowań {s.Landed}, nieudanych {s.LandFailed}, przeskoków {s.Skips}{(s.FirstFail != null ? ", pierwsze nieudane " + s.FirstFail : string.Empty)}; cel {s.Goal.Point.x:F2};{s.Goal.Point.y:F2};{s.Goal.Point.z:F2}, najbliżej {s.Closest:F2} m w {s.ClosestAt.x:F2};{s.ClosestAt.y:F2};{s.ClosestAt.z:F2}");
        if (!route.Found && Settings.DevWalkRun.Value && _dumps < 2)
        {
            _dumps++;
            try
            {
                string dir = Path.Combine(ModLog.BaseDir, "dumps");
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, $"dump-droga-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");
                using var w = new StreamWriter(path);
                w.WriteLine($"# {s.Goal.Key}: komórki przeszukane (x z y przez_strefę), cel {s.Goal.Point.x:F2};{s.Goal.Point.y:F2};{s.Goal.Point.z:F2}");
                foreach (var kv in s.Nodes)
                    w.WriteLine(FormattableString.Invariant($"{KX(kv.Key) * G:F2} {KZ(kv.Key) * G:F2} {kv.Value.Y:F2} {(kv.Value.ViaPortal ? 1 : 0)} {(s.Closed.Contains(kv.Key) ? 1 : 0)}"));
                ModLog.Line("WAY", $"komórki zapisane do zrzutu {Path.GetFileName(path)}");
            }
            catch (Exception ex) { ModLog.Line("WAY", "zrzut: " + ex.Message); }
        }
        if (!_portalsLogged && Settings.DevWalkRun.Value)
        {
            _portalsLogged = true;
            for (int i = 0; i < s.Portals.Count; i++)
            {
                var pp = s.Portals[i];
                try
                {
                    var b = s.Bounds[i];
                    var zt = pp.ZoneT; var tt = pp.Target;
                    ModLog.Line("WAY", $"  strefa {pp.Name}: pudło {b.center.x:F2};{b.center.y:F2};{b.center.z:F2} rozmiar {b.size.x:F2};{b.size.y:F2};{b.size.z:F2}; strefa {zt.position.x:F2};{zt.position.y:F2};{zt.position.z:F2} kurs {zt.eulerAngles.y:F0} skala {zt.lossyScale.x:F2};{zt.lossyScale.y:F2};{zt.lossyScale.z:F2}; cel {tt.position.x:F2};{tt.position.y:F2};{tt.position.z:F2} kurs {tt.eulerAngles.y:F0}");
                }
                catch (Exception ex) { ModLog.Line("WAY", $"  strefa {pp.Name}: {ex.GetType().Name}"); }
            }
        }
    }

    private static float _wantAt = float.NegativeInfinity;

    public static void AddTargets(List<Target> list, ISceneProfile profile, string room)
    {
        if (profile == null || room == null) return;
        bool on = true;
#if FULL
        try { on = Settings.GameWayTarget.Value; } catch { }
#endif
        if (!on) return;
        GameWayGoal goal = null;
        try { goal = profile.GameWay(room); } catch { }
        if (goal == null) return;
        var feet = WorldRefs.FeetOrZero;
        var route = Last(goal.Key);
        float now = Time.realtimeSinceStartup;
        bool stale = route == null || Flat(feet, route.From) > 1.5f || Mathf.Abs(feet.y - route.From.y) > 0.6f || _relocSeen != Relocations.Serial;
        if (stale && !Searching(goal.Key) && now - _wantAt > 1.0f && !Locomotion.Active)
        {
            _wantAt = now;
            _relocSeen = Relocations.Serial;
            Request(goal, feet);
        }
        var g = goal;
        list.Add(new Target
        {
            Key = "way:" + g.Key,
            Group = TargetGroup.Passages,
            Kind = TargetKind.Zone,
            Name = Strings.T("way.name"),
            Pos = () =>
            {
                var r = Last(g.Key);
                var p = r != null && r.Found ? r.Ahead : g.Point;
                return p + Vector3.up * 0.9f;
            },
            GameWay = g,
            DistanceOverride = f =>
            {
                var r = Last(g.Key);
                if (r == null || !r.Found) return null;
                return r.Length + Flat(f, r.From);
            },
            Room = room,
            Describe = () =>
            {
                var r = Last(g.Key);
                return r != null && r.Found ? Strings.T("way.desc", Geo.Meters(r.Length + Flat(WorldRefs.FeetOrZero, r.From))) : Strings.T("way.desc_wait");
            },
            Path = "(dalsza droga)",
        });
    }
}
