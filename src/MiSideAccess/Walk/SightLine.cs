using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class SightLine
{
    public const int Mask = Sight.Mask;

    private static readonly Dictionary<int, bool> InvisibleCache = new();

    public static void Reset() => InvisibleCache.Clear();

    public static bool IsInvisible(Collider c)
    {
        if (c == null) return false;
        int id;
        try { id = c.GetInstanceID(); } catch { return false; }
        if (InvisibleCache.TryGetValue(id, out bool v)) return v;
        v = false;
        try
        {
            var mr = c.gameObject.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (!mr.enabled) v = true;
                else
                {
                    var mats = mr.sharedMaterials;
                    v = mats == null || mats.Length == 0;
                }
            }
        }
        catch { v = false; }
        InvisibleCache[id] = v;
        if (v && Config.Settings.DevWalkRun.Value) ModLog.Line("SIGHTLINE", "kolizja niewidzialna dla oka (pomijana w linii wzroku): " + UI.UiText.PathOf(c.gameObject));
        return v;
    }

    public static bool IsInvisible(GameObject go)
    {
        if (go == null) return false;
        try { return IsInvisible(go.GetComponent<Collider>()); } catch { return false; }
    }

    public static bool Clear(Vector3 from, Vector3 to, GameObject self, GameObject[] members = null)
    {
        try
        {
            var dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.05f) return true;
            if (Blocked(from, dir / dist, dist, self, members, 0.25f, 0f)) return false;
            return !Blocked(to, -dir / dist, dist, self, members, 0.05f, 0.25f);
        }
        catch { return true; }
    }

    private static bool Blocked(Vector3 origin, Vector3 dir, float dist, GameObject self, GameObject[] members, float skipEnd, float skipStart)
    {
        var hits = Physics.RaycastAll(origin, dir, dist, Mask, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0) return false;
        var player = WorldRefs.PlayerObject;
        for (int i = 0; i < hits.Length; i++)
        {
            var h = hits[i];
            var c = h.collider;
            if (c == null) continue;
            if (h.distance < skipStart || h.distance > dist - skipEnd) continue;
            if (IsInvisible(c)) continue;
            if (Belongs(c.gameObject, self, members)) continue;
            try { if (player != null && c.transform.IsChildOf(player.transform)) continue; } catch { }
            return true;
        }
        return false;
    }

    private static bool Belongs(GameObject g, GameObject self, GameObject[] members)
    {
        if (g == null) return false;
        try
        {
            if (self != null && (g.Pointer == self.Pointer || g.transform.IsChildOf(self.transform))) return true;
            if (self != null && self.transform.IsChildOf(g.transform) && !IsShell(g)) return true;
            if (members != null)
                foreach (var m in members)
                    if (m != null && (g.Pointer == m.Pointer || g.transform.IsChildOf(m.transform))) return true;
        }
        catch { }
        return false;
    }

    internal static bool IsShell(GameObject g)
    {
        try
        {
            var c = g.GetComponent<Collider>();
            if (c == null) return false;
            var e = c.bounds.extents;
            return Mathf.Max(e.x, e.z) * 2f > 3.5f;
        }
        catch { return false; }
    }

#if FULL
    public sealed class Blocker
    {
        public string Name;
        public float Distance;
        public bool OnRight;
        public bool Centered;
    }

    public static Blocker FirstCharacterBlocker(Vector3 eyes, Vector3 to)
    {
        IReadOnlyList<Scenes.CharacterDef> chars = null;
        try { chars = Scenes.SceneProfiles.Current?.Characters; } catch { }
        if (chars == null || chars.Count == 0) return null;
        var dir = to - eyes;
        float dist = dir.magnitude;
        if (dist < 0.1f) return null;
        try
        {
            var hits = Physics.RaycastAll(eyes, dir / dist, dist - 0.05f, ~0, QueryTriggerInteraction.Ignore);
            if (hits != null && hits.Length > 0)
            {
                var list = new List<RaycastHit>(hits.Length);
                foreach (var h in hits) list.Add(h);
                list.Sort((a, b) => a.distance.CompareTo(b.distance));
                var player = WorldRefs.PlayerObject;
                foreach (var h in list)
                {
                    var c = h.collider;
                    if (c == null) continue;
                    try { if (player != null && c.transform.IsChildOf(player.transform)) continue; } catch { }
                    if (IsInvisible(c)) continue;
                    var b = MakeBlocker(chars, c.gameObject, h.point, eyes, dir);
                    if (b != null) return b;
                    break;
                }
            }
        }
        catch { }
        try
        {
            var cam = WorldRefs.CameraT;
            if (cam != null && Vector3.Angle(cam.forward, dir) <= 8f)
            {
                GameObject g = null;
                float hd = 0f;
                Vector3 hp = Vector3.zero;
                var pm = WorldRefs.PlayerMove;
                try { if (pm != null) { g = pm.objectCast; hd = pm.hit.distance; hp = pm.hit.point; } } catch { g = null; }
                bool ok = g != null && hd > 0f && hd <= dist - 0.1f;
                if (!ok && Look.OwnCast(out g, out hd) && g != null && hd <= dist - 0.1f) { hp = cam.position + cam.forward * hd; ok = true; }
                if (ok)
                {
                    var b = MakeBlocker(chars, g, hp, eyes, dir);
                    if (b != null) return b;
                }
            }
        }
        catch { }
        foreach (var def in chars)
        {
            GameObject body = null;
            try { body = def.Body?.Invoke(); } catch { }
            if (body == null) continue;
            Vector3 f;
            try { f = def.Feet?.Invoke() ?? body.transform.position; } catch { continue; }
            if (!SegmentPassesCylinder(eyes.x, eyes.y, eyes.z, to.x, to.y, to.z, f.x, f.y, f.z, 0.3f, 1.65f, out float tt)) continue;
            var point = eyes + (to - eyes) * tt;
            var bc = MakeBlocker(chars, body, point, eyes, dir);
            if (bc != null) return bc;
        }
        return null;
    }

    internal static bool SegmentPassesCylinder(float ex, float ey, float ez, float tx, float ty, float tz, float cx, float cy, float cz, float r, float h, out float t)
    {
        t = 0f;
        float dx = tx - ex, dz = tz - ez;
        float len2 = dx * dx + dz * dz;
        if (len2 < 1e-6f) return false;
        t = ((cx - ex) * dx + (cz - ez) * dz) / len2;
        if (t < 0.05f || t > 0.95f) return false;
        float px = ex + dx * t, pz = ez + dz * t, py = ey + (ty - ey) * t;
        float hx = px - cx, hz = pz - cz;
        if (hx * hx + hz * hz > r * r) return false;
        return py >= cy && py <= cy + h;
    }

    private static Blocker MakeBlocker(IReadOnlyList<Scenes.CharacterDef> chars, GameObject g, Vector3 point, Vector3 eyes, Vector3 dir)
    {
        if (g == null) return null;
        foreach (var def in chars)
        {
            GameObject body = null;
            try { body = def.Body?.Invoke(); } catch { }
            if (body == null) continue;
            bool owned;
            try
            {
                var parent = body.transform.parent;
                owned = g.Pointer == body.Pointer || g.transform.IsChildOf(body.transform)
                        || (body.transform.IsChildOf(g.transform) && !IsShell(g))
                        || (parent != null && g.transform.IsChildOf(parent) && !IsShell(g));
            }
            catch { owned = false; }
            if (!owned) continue;
            Vector3 bp;
            try { bp = body.transform.position; } catch { bp = point; }
            var flat = new Vector3(dir.x, 0f, dir.z).normalized;
            var rel = new Vector3(bp.x - eyes.x, 0f, bp.z - eyes.z);
            float side = flat.z * rel.x - flat.x * rel.z;
            return new Blocker
            {
                Name = def.Name,
                Distance = new Vector2(point.x - eyes.x, point.z - eyes.z).magnitude,
                OnRight = side > 0f,
                Centered = Mathf.Abs(side) < 0.15f,
            };
        }
        return null;
    }
#endif

    public static bool Sees(Vector3 eyes, Target t, float range)
    {
        if (t == null) return false;
        Vector3 center;
        try { center = t.Center; } catch { return false; }
        var near = t.ClosestPoint(eyes);
        float flat = new Vector2(near.x - eyes.x, near.z - eyes.z).magnitude;
        if (flat > range) return false;
        foreach (var p in Points(t, center, near))
            if (Clear(eyes, p, t.Go, t.Members)) return true;
        return false;
    }

    private static IEnumerable<Vector3> Points(Target t, Vector3 center, Vector3 near)
    {
        yield return center;
        if (t.Box.HasValue)
        {
            var b = t.Box.Value;
            yield return new Vector3(b.Center.x, b.Max.y - 0.05f, b.Center.z);
            yield return new Vector3(near.x, Mathf.Clamp(center.y, b.Min.y + 0.05f, b.Max.y - 0.05f), near.z);
            yield return new Vector3(b.Min.x + 0.05f, b.Center.y, b.Min.z + 0.05f);
            yield return new Vector3(b.Max.x - 0.05f, b.Center.y, b.Max.z - 0.05f);
            yield break;
        }
        Bounds? bd = null;
        try { if (t.Col != null && WorldRefs.Alive(t.Col) && t.Col.enabled) bd = t.Col.bounds; } catch { }
        if (bd.HasValue)
        {
            var c = bd.Value.center; var e = bd.Value.extents;
            yield return new Vector3(c.x, c.y + e.y - 0.05f, c.z);
            yield return new Vector3(near.x, c.y, near.z);
            yield break;
        }
        yield return center + Vector3.up * 0.5f;
    }
}
