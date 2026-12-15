using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class Furniture
{
    private sealed class Entry
    {
        public FurnitureDef Def;
        public GameObject Go;
        public GameObject[] Members = Array.Empty<GameObject>();
        public List<Renderer> Renderers = new();
        public Box3? Box;
        public Vector3 BoxPos;
        public bool BoxMoved;
        public string BoxSource;
        public bool BoxLogged;
        public bool MissingLogged;
        public bool GoneLogged;
        public bool Seen;
    }

    private static readonly Dictionary<string, Entry> Entries = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> Moved = new(StringComparer.Ordinal);
    private static readonly HashSet<string> CoverageDone = new(StringComparer.Ordinal);
    private static readonly HashSet<string> HideLogged = new(StringComparer.Ordinal);
    private static readonly HashSet<string> KeepLogged = new(StringComparer.Ordinal);

    private static readonly float[] Rings = { 0.45f, 0.7f, 0.95f, 1.25f, 1.6f };
    private const float SampleStep = 0.5f;
    private const float CornerPenalty = 0.3f;
    private const float EyeHeight = 1.55f;

    public static int Unnamed { get; private set; }

    public static void Reset()
    {
        Entries.Clear();
        Moved.Clear();
        CoverageDone.Clear();
        HideLogged.Clear();
        KeepLogged.Clear();
        Unnamed = 0;
    }

    public static string KeyOf(FurnitureDef d) => "f:" + d.Id;

    public static bool Supported
    {
        get
        {
            try { return SceneProfiles.Current?.Furniture?.Count > 0; }
            catch { return false; }
        }
    }

    public static string MovedTo(string furnitureKey) =>
        furnitureKey != null && Moved.TryGetValue(furnitureKey, out var k) ? k : null;

    public static void Scan(ISceneProfile profile)
    {
        IReadOnlyList<FurnitureDef> defs;
        try { defs = profile?.Furniture; } catch { defs = null; }
        if (defs == null || defs.Count == 0) return;
        foreach (var d in defs)
        {
            if (!Entries.TryGetValue(d.Id, out var e)) { e = new Entry { Def = d }; Entries[d.Id] = e; }
            if (e.Go != null && WorldRefs.Alive(e.Go)) continue;
            if (!ReferenceEquals(e.Go, null))
            {
                if (!e.GoneLogged) { e.GoneLogged = true; ModLog.Line("FURN-GONE", d.Id); }
                continue;
            }
            GameObject go = null;
            try { go = profile.FindObject(d.Path); } catch { }
            if (go == null)
            {
                if (!e.MissingLogged && Settings.DevWalkRun.Value) ModLog.Line("FURN-MISSING", d.Id + " | " + d.Path);
                e.MissingLogged = true;
                continue;
            }
            e.Go = go;
            var members = new List<GameObject>();
            foreach (var p in d.Parts)
            {
                GameObject m = null;
                try { m = profile.FindObject(p); } catch { }
                if (m != null) members.Add(m);
                else if (Settings.DevWalkRun.Value) ModLog.Line("FURN-MISSING", d.Id + " część | " + p);
            }
            e.Members = members.ToArray();
            e.Renderers.Clear();
            try
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    if (r != null) e.Renderers.Add(r);
            }
            catch { }
        }
        if (Settings.DevWalkRun.Value) CheckCoverage(profile);
    }

    public static void AddTargets(List<Target> list, string room)
    {
        if (room == null || Entries.Count == 0) return;
        foreach (var e in Entries.Values)
        {
            var d = e.Def;
            if (d.Room != room) continue;
            if (e.Go == null || !WorldRefs.Alive(e.Go)) continue;
            try { if (!e.Go.activeInHierarchy) continue; } catch { continue; }
            if (!AnyRendererOn(e)) continue;
            Vector3 at = e.BoxPos;
            try { at = e.Go.transform.position; } catch { }
            if (e.Box.HasValue && !d.Min.HasValue)
            {
                if (e.BoxMoved) { e.BoxMoved = false; e.Box = null; }
                else if ((at - e.BoxPos).sqrMagnitude > 0.25f) e.BoxMoved = true;
            }
            if (!e.Box.HasValue) { ComputeBox(e); e.BoxPos = at; }
            if (!e.Box.HasValue) continue;
            if (d.NeedsSight && !e.Seen)
            {
                if (!InSight(e)) continue;
                e.Seen = true;
                ModLog.Line("FURN-SEEN", $"{d.Name}: wszedł w kadr, od teraz na liście");
            }

            string key = KeyOf(d);
            if (d.KeepListed && KeepLogged.Add(key)) ModLog.Line("FURN-KEEP", $"{d.Name}: zostaje obok swoich rzeczy");
            var thing = d.KeepListed ? null : ThingOn(e, list);
            if (thing != null)
            {
                Moved[key] = thing.Key;
                if (HideLogged.Add(key)) ModLog.Line("FURN-HIDE", $"{d.Name}: gra pozwala użyć, na liście rzecz {thing.Name}");
                continue;
            }
            if (Moved.Remove(key)) { HideLogged.Remove(key); ModLog.Line("FURN-HIDE", $"{d.Name}: znów mebel"); }

            list.Add(new Target
            {
                Key = key,
                Group = TargetGroup.Furniture,
                Kind = TargetKind.Furniture,
                Name = d.SpokenName,
                Go = e.Go,
                Box = e.Box,
                Members = e.Members,
                Room = d.Room,
                Path = d.Path,
#if FULL
                Describe = () => d.DescribeLive?.Invoke() ?? d.SpokenDescribe,
                OnUse = d.OnUse,
#else
                Describe = () => d.SpokenDescribe,
#endif
            });
        }
    }

    private static bool InSight(Entry e)
    {
        try
        {
            var c = e.Box.Value.Center;
            return Story.WorldTextWatcher.Readable(new WorldText { Position = c, Go = e.Go, ReadDistance = 8f });
        }
        catch { return false; }
    }

    private static bool AnyRendererOn(Entry e)
    {
        if (e.Renderers.Count == 0) return true;
        foreach (var r in e.Renderers)
        {
            try { if (WorldRefs.Alive(r) && r.enabled && r.gameObject.activeInHierarchy) return true; }
            catch { }
        }
        return false;
    }

    private static Target ThingOn(Entry e, List<Target> list)
    {
        foreach (var t in list)
        {
            if (t.Kind != TargetKind.Interactive || t.Go == null) continue;
            if (t.Room != null && t.Room != e.Def.Room) continue;
            if (Owns(e.Go, null, t.Go)) return t;
            var yield = e.Def.YieldTo;
            if (yield != null && t.Path != null)
                foreach (var y in yield)
                    if (!string.IsNullOrEmpty(y) && t.Path.EndsWith(y, StringComparison.Ordinal)) return t;
        }
        return null;
    }

    private static bool Owns(GameObject main, GameObject[] members, GameObject go)
    {
        if (go == null) return false;
        try
        {
            if (main != null && (go.Pointer == main.Pointer || go.transform.IsChildOf(main.transform))) return true;
            if (members != null)
                foreach (var m in members)
                    if (m != null && (go.Pointer == m.Pointer || go.transform.IsChildOf(m.transform))) return true;
        }
        catch { }
        return false;
    }

    public static bool Owns(Target t, GameObject go) => t != null && t.Kind == TargetKind.Furniture && Owns(t.Go, t.Members, go);

    private static void ComputeBox(Entry e)
    {
        var d = e.Def;
        if (d.Min.HasValue && d.Max.HasValue)
        {
            e.Box = new Box3(d.Min.Value, d.Max.Value);
            e.BoxSource = "słownik";
        }
        else
        {
            var fromCol = CollidersBox(e.Go);
            if (fromCol.HasValue) { e.Box = fromCol; e.BoxSource = "kolizja"; }
            else
            {
                var fromRen = RenderersBox(e.Go);
                if (fromRen.HasValue) { e.Box = fromRen; e.BoxSource = "renderer"; }
            }
        }
        if (!e.BoxLogged && Settings.DevWalkRun.Value)
        {
            e.BoxLogged = true;
            string extra = string.Empty;
            if (e.BoxSource == "słownik")
            {
                var c = CollidersBox(e.Go);
                var r = RenderersBox(e.Go);
                extra = $" | kolizja {(c.HasValue ? c.Value.ToString() : "brak")} | renderer {(r.HasValue ? r.Value.ToString() : "brak")}";
            }
            ModLog.Line("FURN-BOX", e.Box.HasValue ? $"{d.Id}: {e.BoxSource} {e.Box.Value}{extra}" : $"{d.Id}: brak pudła");
        }
    }

    private static Box3? CollidersBox(GameObject go)
    {
        Box3? box = null;
        try
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(false))
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                if (((1 << c.gameObject.layer) & PathPlanner.ObstacleMask) == 0) continue;
                var b = Geo.BoxOf(c.bounds);
                if (!Sane(b)) continue;
                box = box.HasValue ? box.Value.Union(b) : b;
            }
        }
        catch { }
        return box;
    }

    private static Box3? RenderersBox(GameObject go)
    {
        Box3? box = null;
        try
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled) continue;
                var b = Geo.BoxOf(r.bounds);
                if (!Sane(b)) continue;
                box = box.HasValue ? box.Value.Union(b) : b;
            }
        }
        catch { }
        return box;
    }

    private static bool Sane(Box3 b)
    {
        var s = b.Size;
        if (s.x < 0.01f && s.y < 0.01f && s.z < 0.01f) return false;
        return s.x < 6f && s.z < 6f && s.y < 6f;
    }

    private struct Sample
    {
        public Vector3 P;
        public bool Corner;
        public bool Front;
        public float Along;
    }

    private const float AlongPenalty = 2f;

    private const float ArriveNear = 0.25f;

    private struct Footprint
    {
        public Box3 Box;
        public float Margin;
    }

    private const float BodyClear = PathPlanner.BodyRadius + 0.05f;

    private const float FurnitureClear = 0.05f;

    public static PlanGoal ApproachGoal(Target t, Vector3 feet)
    {
        var profile = SceneProfiles.Current;
        var avoid = FloorFootprints(t, feet);
        if (!t.Box.HasValue) return Fallback(t, 1.0f, "bez pudła", avoid);
        var box = t.Box.Value;
        PathPlanner.Sync();
        var rejected = new System.Text.StringBuilder();
        for (int ri = 0; ri < Rings.Length; ri++)
        {
            float ring = Rings[ri];
            var valid = new List<Sample>();
            int total = 0, noCell = 0, otherRoom = 0, onOther = 0, noSight = 0;
            string blocker = null;
            foreach (var s in RingSamples(box, ring, feet))
            {
                total++;
                var p = new Vector3(s.P.x, feet.y, s.P.z);
                if (Avoided(avoid, p)) { onOther++; continue; }
                if (!PathPlanner.CellFree(p)) { noCell++; continue; }
                string room = null;
                try { room = profile?.RoomOf(p); } catch { }
                if (t.Room != null && room != t.Room) { otherRoom++; continue; }
                if (!SeesBox(t, p, out string hit)) { noSight++; blocker ??= hit; continue; }
                valid.Add(new Sample { P = p, Corner = s.Corner, Front = s.Front, Along = s.Along });
            }
            if (Settings.DevWalkRun.Value)
                rejected.Append($" [{ring:F2}: zajęte {noCell}, inny pokój {otherRoom}, na innym celu {onOther}, bez widoku {noSight}{(blocker != null ? " (" + blocker + ")" : string.Empty)}]");
            if (valid.Count == 0) continue;
            var front = valid.Where(s => s.Front).ToList();
            var best = front.Count > 0
                ? front.OrderBy(s => Flat(s.P, feet) + AlongPenalty * s.Along).First()
                : valid.OrderBy(s => Flat(s.P, feet) + (s.Corner ? CornerPenalty : 0f)).First();
            float accept = ring + 0.1f;
            var point = best.P;
            ModLog.Line("FURN-GOAL", $"{t.Name}: pierścień {ring:F2} m, ważnych próbek {valid.Count} z {total} (na wprost {front.Count}), punkt {point.x:F2};{point.z:F2}{(best.Front ? $" (na wprost, {best.Along:F2} m od środka boku)" : best.Corner ? " (narożnik)" : " (z boku)")}, obrysów do ominięcia {avoid.Count}{rejected}");
            return new PlanGoal
            {
                Label = t.Name,
                Point = point,
                Radius = 0.2f,
                Accept = c => Flat(c, point) <= ArriveNear && t.FlatDistance(c) <= accept && !Avoided(avoid, c),
                Confirm = c => SeesBox(t, c),
                Reach = accept,
                Avoid = AvoidOf(avoid),
            };
        }
        return Fallback(t, Rings[^1] + 0.1f, "żadna próbka", avoid);
    }

    private static PlanGoal Fallback(Target t, float reach, string why, List<Footprint> avoid)
    {
        ModLog.Line("FURN-GOAL", $"{t.Name}: {why}, zapas: zasięg {reach:F2} m z linią wzroku");
        return new PlanGoal
        {
            Label = t.Name,
            Point = t.Center,
            Radius = reach,
            Accept = c => t.FlatDistance(c) <= reach && !Avoided(avoid, c),
            Confirm = c => SeesBox(t, c),
            Reach = reach,
            Avoid = AvoidOf(avoid),
        };
    }

    private static Func<Vector3, bool> AvoidOf(List<Footprint> avoid) =>
        avoid == null || avoid.Count == 0 ? null : c => Avoided(avoid, c);

    private static bool Avoided(List<Footprint> avoid, Vector3 p)
    {
        if (avoid == null) return false;
        foreach (var f in avoid)
            if (f.Box.FlatDistance(p) < f.Margin) return true;
        return false;
    }

    private static List<Footprint> FloorFootprints(Target t, Vector3 feet)
    {
        var list = new List<Footprint>();
        try
        {
            foreach (var o in Targets.All)
            {
                if (o == null || o.Key == t.Key || o.Surrounds) continue;
                if (o.Kind == TargetKind.Door || o.Kind == TargetKind.FakeDoor || o.Kind == TargetKind.Moving) continue;
                if (t.Room != null && o.Room != null && o.Room != t.Room) continue;
                var b = FootprintBox(o);
                if (!b.HasValue) continue;
                var box = b.Value;
                var s = box.Size;
                if (box.Min.y > feet.y + 0.5f || s.x > 3f || s.z > 3f) continue;
                list.Add(new Footprint { Box = box, Margin = o.Kind == TargetKind.Furniture ? FurnitureClear : BodyClear });
            }
        }
        catch (Exception ex) { ModLog.Verbose("FURN", "obrysy: " + ex.Message); }
        return list;
    }

    private static Box3? FootprintBox(Target o)
    {
        try
        {
            if (o.Footprint.HasValue) return o.Footprint;
            if (o.Box.HasValue) return o.Box;
            if (o.Zone != null && WorldRefs.Alive(o.Zone) && o.Zone.enabled) return Geo.BoxOf(o.Zone.bounds);
            if (o.Col != null && WorldRefs.Alive(o.Col) && o.Col.enabled) return Geo.BoxOf(o.Col.bounds);
            if (o.Go == null || !WorldRefs.Alive(o.Go) || !o.Go.activeInHierarchy) return null;
            Box3? box = null;
            foreach (var c in o.Go.GetComponents<Collider>())
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                var b = Geo.BoxOf(c.bounds);
                if (!Sane(b)) continue;
                box = box.HasValue ? box.Value.Union(b) : b;
            }
            return box;
        }
        catch { return null; }
    }

    private static IEnumerable<Sample> RingSamples(Box3 box, float ring, Vector3 feet)
    {
        float x0 = box.Min.x - ring, x1 = box.Max.x + ring, z0 = box.Min.z - ring, z1 = box.Max.z + ring;
        float mx = (box.Min.x + box.Max.x) * 0.5f, mz = (box.Min.z + box.Max.z) * 0.5f;
        yield return new Sample { P = new Vector3(x0, 0f, z0), Corner = true };
        yield return new Sample { P = new Vector3(x1, 0f, z0), Corner = true };
        yield return new Sample { P = new Vector3(x1, 0f, z1), Corner = true };
        yield return new Sample { P = new Vector3(x0, 0f, z1), Corner = true };
        yield return OnSide(new Vector3(mx, 0f, z0), box, true);
        yield return OnSide(new Vector3(mx, 0f, z1), box, true);
        yield return OnSide(new Vector3(x0, 0f, mz), box, false);
        yield return OnSide(new Vector3(x1, 0f, mz), box, false);
        foreach (var p in Along(x0, x1, z0, true)) yield return OnSide(p, box, true);
        foreach (var p in Along(x0, x1, z1, true)) yield return OnSide(p, box, true);
        foreach (var p in Along(z0, z1, x0, false)) yield return OnSide(p, box, false);
        foreach (var p in Along(z0, z1, x1, false)) yield return OnSide(p, box, false);
        bool outX = feet.x <= x0 || feet.x >= x1;
        bool outZ = feet.z <= z0 || feet.z >= z1;
        if (outX || outZ)
        {
            var p = new Vector3(Mathf.Clamp(feet.x, x0, x1), 0f, Mathf.Clamp(feet.z, z0, z1));
            if (outX && outZ) yield return new Sample { P = p, Corner = true };
            else yield return OnSide(p, box, alongX: outZ);
        }
    }

    private static Sample OnSide(Vector3 p, Box3 box, bool alongX)
    {
        float a = alongX ? p.x : p.z;
        float lo = alongX ? box.Min.x : box.Min.z, hi = alongX ? box.Max.x : box.Max.z;
        bool front = a >= lo - 0.01f && a <= hi + 0.01f;
        return new Sample { P = p, Front = front, Along = Mathf.Abs(a - (lo + hi) * 0.5f) };
    }

    private static IEnumerable<Vector3> Along(float a0, float a1, float fixedCoord, bool alongX)
    {
        float len = a1 - a0;
        int n = Mathf.Max(1, Mathf.CeilToInt(len / SampleStep));
        for (int i = 1; i < n; i++)
        {
            float a = a0 + len * i / n;
            yield return alongX ? new Vector3(a, 0f, fixedCoord) : new Vector3(fixedCoord, 0f, a);
        }
        if (n == 1)
        {
            float mid = (a0 + a1) * 0.5f;
            yield return alongX ? new Vector3(mid, 0f, fixedCoord) : new Vector3(fixedCoord, 0f, mid);
        }
    }

    public static bool SeesBox(Target t, Vector3 floor) => SeesBox(t, floor, out _);

    public static bool SeesBox(Target t, Vector3 floor, out string blocker)
    {
        blocker = null;
        if (!t.Box.HasValue) return Sight.Clear(floor + Vector3.up * EyeHeight, t.Center, t.Go);
        var box = t.Box.Value;
        var eye = floor + Vector3.up * EyeHeight;
        var to = box.Clamp(new Vector3(eye.x, box.Center.y, eye.z));
        try
        {
            var dir = to - eye;
            float dist = dir.magnitude;
            if (dist < 0.05f) return true;
            if (!Physics.Raycast(eye, dir / dist, out RaycastHit hit, dist, Sight.Mask, QueryTriggerInteraction.Ignore)) return true;
            var col = hit.collider;
            if (col == null) return true;
            if (Owns(t.Go, t.Members, col.gameObject)) return true;
            if (hit.distance >= dist - 0.25f) return true;
            if (Settings.DevWalkRun.Value)
            {
                try { blocker = col.gameObject.name + $" {hit.distance:F2}/{dist:F2} m"; } catch { }
            }
            return false;
        }
        catch { return true; }
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public static string F1Text(Vector3 feet)
    {
        if (!Supported) return null;
        var list = Targets.InGroup(TargetGroup.Furniture).ToList();
        if (list.Count == 0) return Darkness.Active ? null : Strings.T("walk.f1_no_furniture");
        var names = list.OrderBy(t => t.FlatDistance(feet)).Select(ShortName).ToList();
        const int max = 6;
        string text = string.Join(", ", names.Take(max));
        if (names.Count > max) text += " " + Strings.T("walk.f1_more", names.Count - max);
        return Strings.T("walk.f1_furniture", text);
    }

    private static string ShortName(Target t)
    {
        foreach (var e in Entries.Values)
            if (KeyOf(e.Def) == t.Key && !string.IsNullOrEmpty(e.Def.Short)) return e.Def.SpokenShort;
        return Lang.LowerFirst(t.Name);
    }

    private static void CheckCoverage(ISceneProfile profile)
    {
        IReadOnlyList<(string Path, string Room)> roots;
        try { roots = profile.FurnitureRoots; } catch { return; }
        if (roots == null) return;
        HashSet<string> known = null;
        foreach (var (path, room) in roots)
        {
            if (CoverageDone.Contains(path)) continue;
            GameObject root = null;
            try { root = profile.FindObject(path); } catch { }
            if (root == null) continue;
            try { if (!root.activeInHierarchy) continue; } catch { continue; }
            CoverageDone.Add(path);
            if (known == null)
            {
                known = new HashSet<string>(StringComparer.Ordinal);
                foreach (var d in profile.Furniture) { known.Add(d.Path); foreach (var p in d.Parts) known.Add(p); }
#if FULL
                if (profile is Scenes.RealRoom.RoomProfile) known.Add(Scenes.RealRoom.RoomProfile.DoorPath);
#endif
            }
            int listed = 0;
            var tr = root.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                Transform ch;
                try { ch = tr.GetChild(i); } catch { continue; }
                string childPath = path + "/" + ch.name;
                if (known.Contains(childPath)) { listed++; continue; }
                var b = CollidersBox(ch.gameObject);
                if (!b.HasValue) continue;
                var s = b.Value.Size;
                if (s.y <= 0.3f || Mathf.Max(s.x, s.z) >= 3.5f) continue;
                Unnamed++;
                ModLog.Line("FURN-UNNAMED", $"{room}: {childPath} ({b.Value})");
            }
            ModLog.Line("FURN-COVER", $"{room}: dzieci {tr.childCount}, znanych ze słownika {listed}");
        }
    }
}
