using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class Junctions
{
    private const float G = 0.25f;
    private const int MaxCells = 6000;
    private const int TotalMaxCells = 18000;
    private const float MaxRadius = 30f;
    private const int CellsPerFrame = 300;
    private const int ClassifyPerFrame = 250;
    private const float BodyR = PathPlanner.BodyRadius;

    public enum Kind { Junction, Turn, Stairs, Opening }

    public sealed class Feature
    {
        public Kind Kind;
        public Vector3 Floor;
        public List<int> Exits = new();
        public Vector3 Top, Bottom;
        public string Key;
    }

    private sealed class PointRef { public Vector3 P; }

    private static readonly Dictionary<long, float> Eval = new();
    private static readonly Dictionary<long, List<float>> Flood = new();
    private static readonly Queue<(int X, int Z, float Y)> Open = new();
    private static readonly HashSet<long> Seen = new();
    private static Vector3 _origin;
    private static bool _flooding, _ready;
    private static int _floodSerial, _regionCells;
    private static readonly List<Feature> Features = new();
    private static IEnumerator<bool> _classify;
    private static float _checkAt = float.NegativeInfinity;
    private static bool _explained;
    private static string _room;

    public static void Reset()
    {
        Eval.Clear();
        Flood.Clear();
        Open.Clear();
        Seen.Clear();
        Features.Clear();
        _flooding = _ready = false;
        _classify = null;
        _checkAt = float.NegativeInfinity;
        _room = null;
        _regionCells = 0;
    }

    private static long K2(int x, int z) => ((long)x << 32) | (uint)z;
    private static long K3(int x, int z, int b) => ((long)(x & 0xFFFFFF) << 40) | ((long)(z & 0xFFFFFF) << 16) | (ushort)(b & 0xFFFF);
    private static int Bucket(float y) => Mathf.RoundToInt(y * 4f);

    private static float? Walkable(int ix, int iz, float refY)
    {
        long k = K3(ix, iz, Bucket(refY));
        if (Eval.TryGetValue(k, out float v)) return float.IsNaN(v) ? null : v;
        float? f = PathPlanner.FloorAt(ix * G, iz * G, refY);
        float res = float.NaN;
        if (f.HasValue && PathPlanner.BodyFits(new Vector3(ix * G, f.Value, iz * G), BodyR)) res = f.Value;
        Eval[k] = res;
        return float.IsNaN(res) ? null : res;
    }

    private static float? FloodFloor(int ix, int iz, float refY, float tol = 0.3f)
    {
        if (!Flood.TryGetValue(K2(ix, iz), out var ys)) return null;
        float? best = null;
        foreach (float y in ys)
            if (Mathf.Abs(y - refY) <= tol && (!best.HasValue || Mathf.Abs(y - refY) < Mathf.Abs(best.Value - refY))) best = y;
        return best;
    }

    private static readonly (int dx, int dz)[] Dirs = { (0, 1), (1, 0), (0, -1), (-1, 0) };

    public static bool Active
    {
        get
        {
            var p = SceneProfiles.Current;
            if (p == null) return false;
            try { return p.LimitedGuidance(Targets.PlayerRoom); } catch { return false; }
        }
    }

    private static void StartFlood(Vector3 feet)
    {
        bool keep = Seen.Count > 0 && Seen.Count < TotalMaxCells - MaxCells;
        if (!keep)
        {
            Flood.Clear();
            Seen.Clear();
            Features.Clear();
        }
        Open.Clear();
        _origin = feet;
        _flooding = true;
        _ready = false;
        _classify = null;
        _regionCells = 0;
        _floodSerial++;
        int ix = Mathf.RoundToInt(feet.x / G), iz = Mathf.RoundToInt(feet.z / G);
        for (int r = 0; r <= 2; r++)
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    var f = Walkable(ix + dx, iz + dz, feet.y);
                    if (!f.HasValue) continue;
                    Push(ix + dx, iz + dz, f.Value);
                    ModLog.Line("JUNCTIONS", $"szkielet korytarzy: start w {feet.x:F2};{feet.y:F2};{feet.z:F2} (przebieg {_floodSerial}{(keep ? $", dokładany do znanych {Seen.Count - 1} komórek" : string.Empty)})");
                    return;
                }
        _flooding = false;
        _ready = Features.Count > 0;
        ModLog.Line("JUNCTIONS", $"szkielet korytarzy: brak wolnej komórki przy {feet.x:F2};{feet.y:F2};{feet.z:F2}");
    }

    private static void Push(int x, int z, float y)
    {
        long sk = K3(x, z, Mathf.RoundToInt(y * 2f));
        if (!Seen.Add(sk)) return;
        if (!Flood.TryGetValue(K2(x, z), out var ys)) { ys = new List<float>(1); Flood[K2(x, z)] = ys; }
        ys.Add(y);
        Open.Enqueue((x, z, y));
        _regionCells++;
    }

    private static void StepFlood()
    {
        PathPlanner.Sync();
        int n = 0;
        while (Open.Count > 0 && n < CellsPerFrame)
        {
            var (x, z, y) = Open.Dequeue();
            foreach (var (dx, dz) in Dirs)
            {
                int nx = x + dx, nz = z + dz;
                float px = nx * G - _origin.x, pz = nz * G - _origin.z;
                if (px * px + pz * pz > MaxRadius * MaxRadius) continue;
                if (_regionCells >= MaxCells || Seen.Count >= TotalMaxCells) break;
                var f = Walkable(nx, nz, y);
                n++;
                if (!f.HasValue) continue;
                Push(nx, nz, f.Value);
            }
        }
        if (Open.Count > 0 && _regionCells < MaxCells && Seen.Count < TotalMaxCells) return;
        Open.Clear();
        _flooding = false;
        _classify = ClassifyIter();
        _classifyT0 = System.Diagnostics.Stopwatch.GetTimestamp();
        _classifyFrames = 0;
    }

    private static long _classifyT0;
    private static int _classifyFrames;
    private static double _classifyMs;

    private static bool StepClassify()
    {
        var t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        bool more;
        try { more = _classify != null && _classify.MoveNext(); }
        catch (Exception ex) { ModLog.Line("JUNCTIONS", $"klasyfikacja: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); more = false; }
        _classifyMs += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        _classifyFrames++;
        if (more) return false;
        _classify = null;
        KeepGuidedOnly();
        _ready = true;
        ModLog.Line("JUNCTIONS", $"szkielet korytarzy gotowy: komórek {Seen.Count}, rozwidleń {Features.Count(f => f.Kind == Kind.Junction)}, zakrętów {Features.Count(f => f.Kind == Kind.Turn)}, wylotów {Features.Count(f => f.Kind == Kind.Opening)}, schodów {Features.Count(f => f.Kind == Kind.Stairs)}, klasyfikacja {_classifyMs:F1} ms w {_classifyFrames} klatkach");
        _classifyMs = 0;
        if (Settings.DevWalkRun.Value)
            foreach (var f in Features)
                ModLog.Line("JUNCTIONS", $"  {f.Kind} {f.Floor.x:F2};{f.Floor.y:F2};{f.Floor.z:F2} kierunki {string.Join("", f.Exits.Select(e => "NESW"[e]))}{(f.Kind == Kind.Stairs ? $" góra {f.Top.x:F2};{f.Top.y:F2};{f.Top.z:F2} dół {f.Bottom.x:F2};{f.Bottom.y:F2};{f.Bottom.z:F2}" : string.Empty)}");
        return true;
    }

    private static int Arm(int x, int z, float y, int dx, int dz, int cap = 10)
    {
        int n = 0;
        while (n < cap)
        {
            var f = FloodFloor(x + dx, z + dz, y);
            if (!f.HasValue) break;
            x += dx; z += dz; y = f.Value; n++;
        }
        return n;
    }

    private static int Width(int x, int z, float y, int dx, int dz) => Arm(x, z, y, -dz, dx, 8) + Arm(x, z, y, dz, -dx, 8) + 1;

    private static bool CorridorArm(int x, int z, float y, int dx, int dz)
    {
        for (int i = 0; i < 5; i++)
        {
            var f = FloodFloor(x + dx, z + dz, y);
            if (!f.HasValue) return false;
            x += dx; z += dz; y = f.Value;
        }
        return Width(x, z, y, dx, dz) <= 4;
    }

    private static int Area(int x, int z, float y)
    {
        int n = 0;
        for (int ax = -3; ax <= 3; ax++)
            for (int az = -3; az <= 3; az++)
                if (FloodFloor(x + ax, z + az, y, 0.6f).HasValue) n++;
        return n;
    }

    private static Vector3? OpeningAt(int x, int z, float y, int d)
    {
        var (dx, dz) = Dirs[d];
        if (Width(x, z, y, dx, dz) > 4) return null;
        var nf = FloodFloor(x + dx, z + dz, y);
        if (!nf.HasValue || Width(x + dx, z + dz, nf.Value, dx, dz) < 7) return null;
        int bx = x, bz = z; float by = y;
        for (int i = 0; i < 3; i++)
        {
            var bf = FloodFloor(bx - dx, bz - dz, by);
            if (!bf.HasValue) return null;
            bx -= dx; bz -= dz; by = bf.Value;
            if (Width(bx, bz, by, dx, dz) > 5) return null;
        }
        int px = x, pz = z; float py = y;
        for (int i = 0; i < 4; i++)
        {
            var pf = FloodFloor(px + dx, pz + dz, py);
            if (!pf.HasValue) break;
            px += dx; pz += dz; py = pf.Value;
        }
        return new Vector3(px * G, py, pz * G);
    }

    private static IEnumerator<bool> ClassifyIter()
    {
        var nodes = new List<(int X, int Z, float Y, int Mask)>();
        var ramp = new List<(int X, int Z, float Y)>();
        var openings = new List<(Vector3 P, int Dir)>();
        var keys = Flood.Keys.ToList();
        int done = 0;
        foreach (var key in keys)
        {
            if (!Flood.TryGetValue(key, out var ys)) continue;
            int x = (int)(key >> 32), z = (int)(uint)(key & 0xffffffffL);
            foreach (float y in ys)
            {
                int mask = 0, count = 0;
                for (int d = 0; d < 4; d++)
                    if (CorridorArm(x, z, y, Dirs[d].dx, Dirs[d].dz)) { mask |= 1 << d; count++; }
                bool node = count >= 3 || (count == 2 && mask != 0b0101 && mask != 0b1010);
                if (node && Area(x, z, y) <= 34) nodes.Add((x, z, y, mask));
                for (int d = 0; d < 4; d++)
                {
                    var f = FloodFloor(x + Dirs[d].dx, z + Dirs[d].dz, y);
                    if (f.HasValue && Mathf.Abs(f.Value - y) > 0.07f) { ramp.Add((x, z, y)); break; }
                }
                for (int d = 0; d < 4; d++)
                {
                    var o = OpeningAt(x, z, y, d);
                    if (o.HasValue) openings.Add((o.Value, d));
                }
            }
            if (++done % ClassifyPerFrame == 0) yield return true;
        }

        var features = new List<Feature>();

        var used = new bool[nodes.Count];
        for (int i = 0; i < nodes.Count; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            var comp = new List<int> { i };
            for (int q = 0; q < comp.Count; q++)
            {
                var a = nodes[comp[q]];
                for (int j = 0; j < nodes.Count; j++)
                {
                    if (used[j]) continue;
                    var b = nodes[j];
                    if (Mathf.Abs(b.X - a.X) <= 4 && Mathf.Abs(b.Z - a.Z) <= 4 && Mathf.Abs(b.Y - a.Y) < 0.4f) { used[j] = true; comp.Add(j); }
                }
            }
            int mask = 0;
            float sx = 0, sz = 0, sy = 0;
            foreach (int c in comp) { mask |= nodes[c].Mask; sx += nodes[c].X; sz += nodes[c].Z; sy += nodes[c].Y; }
            var exits = new List<int>();
            for (int d = 0; d < 4; d++) if ((mask & (1 << d)) != 0) exits.Add(d);
            if (exits.Count < 2) continue;
            if (exits.Count == 2 && (mask == 0b0101 || mask == 0b1010)) continue;
            var pos = new Vector3(sx / comp.Count * G, sy / comp.Count, sz / comp.Count * G);
            var k = exits.Count >= 3 ? Kind.Junction : Kind.Turn;
            features.Add(new Feature { Kind = k, Floor = pos, Exits = exits, Key = KeyOf(k, pos) });
        }
        yield return true;

        var rused = new bool[ramp.Count];
        for (int i = 0; i < ramp.Count; i++)
        {
            if (rused[i]) continue;
            rused[i] = true;
            var comp = new List<int> { i };
            for (int q = 0; q < comp.Count; q++)
            {
                var a = ramp[comp[q]];
                for (int j = 0; j < ramp.Count; j++)
                {
                    if (rused[j]) continue;
                    var b = ramp[j];
                    if (Mathf.Abs(b.X - a.X) <= 1 && Mathf.Abs(b.Z - a.Z) <= 1 && Mathf.Abs(b.Y - a.Y) < 0.35f) { rused[j] = true; comp.Add(j); }
                }
            }
            if (comp.Count < 6) continue;
            var top = comp.Select(c => ramp[c]).OrderByDescending(c => c.Y).First();
            var bot = comp.Select(c => ramp[c]).OrderBy(c => c.Y).First();
            if (top.Y - bot.Y < 0.6f) continue;
            var tops = comp.Select(c => ramp[c]).Where(c => c.Y >= top.Y - 0.12f).ToList();
            var bots = comp.Select(c => ramp[c]).Where(c => c.Y <= bot.Y + 0.12f).ToList();
            var tp = new Vector3((float)tops.Average(c => c.X) * G, top.Y, (float)tops.Average(c => c.Z) * G);
            var bp = new Vector3((float)bots.Average(c => c.X) * G, bot.Y, (float)bots.Average(c => c.Z) * G);
            features.Add(new Feature { Kind = Kind.Stairs, Floor = (tp + bp) * 0.5f, Top = tp, Bottom = bp, Key = KeyOf(Kind.Stairs, (tp + bp) * 0.5f) });
        }
        yield return true;

        var oused = new bool[openings.Count];
        for (int i = 0; i < openings.Count; i++)
        {
            if (oused[i]) continue;
            oused[i] = true;
            var comp = new List<int> { i };
            for (int q = 0; q < comp.Count; q++)
            {
                var a = openings[comp[q]].P;
                for (int j = 0; j < openings.Count; j++)
                {
                    if (oused[j]) continue;
                    var b = openings[j].P;
                    if (Flat(a, b) <= 1.25f && Mathf.Abs(a.y - b.y) < 0.4f) { oused[j] = true; comp.Add(j); }
                }
            }
            var pos = new Vector3(comp.Average(c => openings[c].P.x), comp.Average(c => openings[c].P.y), comp.Average(c => openings[c].P.z));
            if (features.Any(f => f.Kind != Kind.Stairs && Flat(f.Floor, pos) < 1.0f && Mathf.Abs(f.Floor.y - pos.y) < 0.4f)) continue;
            features.Add(new Feature { Kind = Kind.Opening, Floor = pos, Exits = new List<int> { openings[i].Dir }, Key = KeyOf(Kind.Opening, pos) });
        }

        Features.Clear();
        Features.AddRange(features);
    }

    private static void KeepGuidedOnly()
    {
        var p = SceneProfiles.Current;
        if (p == null) return;
        int before = Features.Count;
        Features.RemoveAll(f =>
        {
            string room = null;
            try { room = p.RoomOf(f.Floor + Vector3.up * 0.3f); } catch { }
            bool ok = false;
            try { ok = room != null && p.LimitedGuidance(room); } catch { }
            return !ok;
        });
        if (Features.Count != before) ModLog.Line("JUNCTIONS", $"punkty poza miejscem z ograniczonym prowadzeniem pominięte: {before - Features.Count}");
    }

    private static string KeyOf(Kind k, Vector3 p) =>
        $"jn:{(int)k}:{Mathf.RoundToInt(p.x * 2f)}:{Mathf.RoundToInt(p.z * 2f)}:{Mathf.RoundToInt(p.y)}";

    public static void Tick()
    {
        if (!Active) { _room = null; return; }
        var feet = WorldRefs.Feet;
        if (!feet.HasValue) return;
        string room = Targets.PlayerRoom;
        if (room != _room)
        {
            _room = room;
            Explain();
        }
        if (_flooding) { StepFlood(); return; }
        if (_classify != null) { if (StepClassify()) Targets.MarkDirty("szkielet korytarzy"); return; }
        float now = Time.realtimeSinceStartup;
        if (now - _checkAt < 0.5f) return;
        _checkAt = now;
        int ix = Mathf.RoundToInt(feet.Value.x / G), iz = Mathf.RoundToInt(feet.Value.z / G);
        bool inside = false;
        for (int dx = -1; dx <= 1 && !inside; dx++)
            for (int dz = -1; dz <= 1 && !inside; dz++)
                inside = FloodFloor(ix + dx, iz + dz, feet.Value.y, 0.5f).HasValue;
        if (!inside) StartFlood(feet.Value);
    }

    private static void Explain()
    {
        if (_explained) return;
        _explained = true;
        string text = Strings.T("jn.explain");
#if FULL
        try { if (Settings.GameWayTarget.Value && SceneProfiles.Current?.GameWay(Targets.PlayerRoom) != null) text += " " + Strings.T("jn.explain_way"); } catch { }
#endif
        ModLog.Line("JUNCTIONS", "objaśnienie przy pierwszym wejściu");
        Speech.Say(text, interrupt: false, context: "mode", allowRepeat: true);
        History.Add(text);
    }

    public static void AddTargets(List<Target> list, ISceneProfile profile, string room)
    {
        if (!_ready || profile == null) return;
        bool on = false;
        try { on = profile.LimitedGuidance(room); } catch { }
        if (!on) return;
        float range = 12f;
        try { float r = profile.SightRange(room); if (r > 0f) range = r; } catch { }
        var feet = WorldRefs.FeetOrZero;
        var eyes = WorldRefs.Eyes ?? feet + Vector3.up * 1.6f;
        foreach (var f in Features)
        {
            if (f.Kind == Kind.Stairs) { AddStairs(list, f, feet, eyes, range); continue; }
            if (Mathf.Abs(f.Floor.y - feet.y) > 0.6f) continue;
            if (!Visible(eyes, f.Floor, range)) continue;
            string name;
            float flat = Flat(feet, f.Floor);
            if (f.Kind == Kind.Junction)
                name = flat <= 2f ? Strings.T("jn.junction_ways", Ways(f.Exits.Count)) : Strings.T("jn.junction");
            else if (f.Kind == Kind.Opening) name = Strings.T("jn.opening");
            else name = TurnName(f, feet);
            var kind = f.Kind;
            list.Add(Make(f.Key, name, f.Floor, () => kind == Kind.Junction ? Strings.T("jn.d_junction") : kind == Kind.Opening ? Strings.T("jn.d_opening") : Strings.T("jn.d_turn")));
        }
    }

    private static void AddStairs(List<Target> list, Feature f, Vector3 feet, Vector3 eyes, float range)
    {
        bool atTop = Mathf.Abs(feet.y - f.Top.y) <= 0.6f;
        bool atBottom = Mathf.Abs(feet.y - f.Bottom.y) <= 0.6f;
        bool onRamp = !atTop && !atBottom && feet.y < f.Top.y && feet.y > f.Bottom.y && Flat(feet, f.Floor) < 3f;
        if (atTop || onRamp)
        {
            var at = onRamp || Flat(feet, f.Top) <= 1.5f ? f.Bottom : f.Top;
            if (Visible(eyes, at, range))
                list.Add(Make(f.Key + ":d", Strings.T("jn.stairs_down"), at, () => Strings.T("jn.d_stairs_down")));
        }
        if (atBottom || onRamp)
        {
            var at = onRamp || Flat(feet, f.Bottom) <= 1.5f ? f.Top : f.Bottom;
            if (Visible(eyes, at, range))
                list.Add(Make(f.Key + ":u", Strings.T("jn.stairs_up"), at, () => Strings.T("jn.d_stairs_up")));
        }
    }

    private static Target Make(string key, string name, Vector3 floor, Func<string> describe)
    {
        var holder = new PointRef { P = floor + Vector3.up * 0.9f };
        return new Target
        {
            Key = key,
            Group = TargetGroup.Passages,
            Kind = TargetKind.Zone,
            Name = name,
            Pos = () => holder.P,
            Waypoint = true,
            Relocate = map => holder.P = map(holder.P),
            Describe = describe,
            Path = "(punkt drogi)",
        };
    }

    private static bool Visible(Vector3 eyes, Vector3 floor, float range)
    {
        if (Flat(eyes, floor) > range) return false;
        return SightLine.Clear(eyes, floor + Vector3.up * 1.0f, null) || SightLine.Clear(eyes, floor + Vector3.up * 0.4f, null);
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static float Bearing(int dir) => dir * 90f;

    private static string TurnName(Feature f, Vector3 feet)
    {
        var toPlayer = new Vector3(feet.x - f.Floor.x, 0f, feet.z - f.Floor.z);
        int inArm = f.Exits.OrderByDescending(d => Vector3.Dot(DirVec(d), toPlayer)).First();
        int outArm = f.Exits.First(d => d != inArm);
        var travel = -DirVec(inArm);
        float y = Vector3.Cross(travel, DirVec(outArm)).y;
        return Strings.T(y > 0f ? "jn.turn_right" : "jn.turn_left");
    }

    private static Vector3 DirVec(int d) => new(Dirs[d].dx, 0f, Dirs[d].dz);

    private static string Ways(int n) => Strings.T(n >= 5 ? "jn.ways_many" : "jn.ways_few", n);

    public static string ExitsText()
    {
        if (!_ready || !Active) return null;
        var feet = WorldRefs.FeetOrZero;
        Feature best = null;
        float bd = 1.5f;
        foreach (var f in Features)
        {
            if ((f.Kind != Kind.Junction && f.Kind != Kind.Turn) || Mathf.Abs(f.Floor.y - feet.y) > 0.6f) continue;
            float d = Flat(feet, f.Floor);
            if (d <= bd) { bd = d; best = f; }
        }
        if (best == null) return null;
        float yaw = Look.Yaw;
        int ix = Mathf.RoundToInt(best.Floor.x / G), iz = Mathf.RoundToInt(best.Floor.z / G);
        var parts = new List<(int Hour, string Text)>();
        foreach (int d in best.Exits)
        {
            int hour = Geo.Hour(Bearing(d) - yaw);
            string kind = StairsAlong(ix, iz, best.Floor.y, d);
            parts.Add((hour, Strings.T(kind ?? "jn.way_corridor", Geo.HourAt(hour))));
        }
        parts.Sort((a, b) => (a.Hour % 12).CompareTo(b.Hour % 12));
        ModLog.Line("JUNCTIONS", $"drogi z punktu {best.Kind} {best.Floor.x:F2};{best.Floor.z:F2}: {parts.Count}");
        return Strings.T("jn.exits", string.Join(", ", parts.Select(p => p.Text)));
    }

    private static string StairsAlong(int x, int z, float y0, int d)
    {
        float y = y0;
        for (int i = 0; i < 8; i++)
        {
            var f = FloodFloor(x + Dirs[d].dx, z + Dirs[d].dz, y);
            if (!f.HasValue) break;
            x += Dirs[d].dx; z += Dirs[d].dz; y = f.Value;
            if (y < y0 - 0.25f) return "jn.way_down";
            if (y > y0 + 0.25f) return "jn.way_up";
        }
        return null;
    }

    public static int ExitsHere()
    {
        if (!_ready) return -1;
        var feet = WorldRefs.FeetOrZero;
        foreach (var f in Features)
            if (f.Kind == Kind.Junction && Mathf.Abs(f.Floor.y - feet.y) <= 0.6f && Flat(feet, f.Floor) <= 1.5f) return f.Exits.Count;
        return -1;
    }

    public static bool RouteInView(Vector3 startEyes, List<Vector3> corners, float range)
    {
        if (corners == null) return false;
        foreach (var c in corners)
        {
            if (Flat(startEyes, c) > range) return false;
            if (!SightLine.Clear(startEyes, c + Vector3.up * 1.0f, null) && !SightLine.Clear(startEyes, c + Vector3.up * 0.4f, null)) return false;
        }
        return true;
    }
}
