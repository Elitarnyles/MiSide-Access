#if FULL
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.A11y.RealTime;

public static class FrameProbe
{
    public struct Occluder
    {
        public Vector3 A, B;
        public float Radius;
        public Bounds? Box;
        public bool Oriented;
        public Matrix4x4 WorldToLocal;
        public Bounds LocalBox;
        public string Group;
        public static Occluder Capsule(Vector3 a, Vector3 b, float r) => new() { A = a, B = b, Radius = r };
        public static Occluder Capsule(Vector3 a, Vector3 b, float r, string group) => new() { A = a, B = b, Radius = r, Group = group };
        public static Occluder Aabb(Bounds b) => new() { Box = b };
        public static Occluder Obb(Transform t, Bounds local, string group) => new() { Oriented = true, WorldToLocal = t.worldToLocalMatrix, LocalBox = local, Group = group };
    }

    public sealed class BodyOpts
    {
        public bool ArmatureOnly;
        public float Torso = 0.18f, Head = 0.12f, UpperLeg = 0.08f, LowerLeg = 0.08f, HipLeg = 0.1f, UpperArm = 0.06f, LowerArm = 0.06f;
        public static readonly BodyOpts Legacy = new();
        public static readonly BodyOpts Slim = new() { ArmatureOnly = true, Torso = 0.13f, Head = 0.11f, UpperLeg = 0.075f, LowerLeg = 0.055f, HipLeg = 0.08f, UpperArm = 0.045f, LowerArm = 0.04f };
    }

    public struct Result
    {
        public bool InFrustum;
        public float Visible;
        public float Height;
        public float Angle;
        public float Distance;
        public int ByWorld, ByCharacter, Points;
        public bool Valid;

        public override string ToString() => Valid
            ? FormattableString.Invariant($"stożek {(InFrustum ? "tak" : "nie")}, widać {Visible * 100f:F0}% punktów ({Points - ByWorld - ByCharacter - Outside}/{Points}; zasłania świat {ByWorld}{(Blocker != null ? $" ({Blocker})" : string.Empty)}, postać {ByCharacter}), rzut {Height * 100f:F1}% wysokości, kąt {Angle:F0}°, {Distance:F1} m")
            : "brak kamery albo rzeczy";

        public int Outside;

        public float VisibleInImage => Points - Outside > 0 ? (Points - Outside - ByWorld - ByCharacter) / (float)(Points - Outside) : 0f;

        public string Blocker;
    }


    private static Camera _cam;
    private static int _camFrame = -1;

    public static Camera PlayerCamera()
    {
        int f = Time.frameCount;
        if (f == _camFrame && _cam != null && WorldRefs.Alive(_cam)) return _cam;
        _camFrame = f;
        _cam = null;
        static bool Ok(Camera c) { try { return c != null && c.isActiveAndEnabled && c.targetTexture == null; } catch { return false; } }
        try
        {
            var t = WorldRefs.CameraT;
            if (t != null)
            {
                var c = t.GetComponent<Camera>();
                if (!Ok(c)) c = t.GetComponentInChildren<Camera>();
                if (!Ok(c)) c = t.GetComponentInParent<Camera>();
                if (Ok(c)) return _cam = c;
            }
        }
        catch { }
        try { var m = Camera.main; if (Ok(m)) return _cam = m; } catch { }
        try
        {
            Camera best = null;
            foreach (var c in WorldRefs.Cameras())
                if (Ok(c) && (best == null || c.depth > best.depth)) best = c;
            return _cam = best;
        }
        catch { return null; }
    }

    public static Result Measure(Camera cam, Bounds b, GameObject self = null, IList<Occluder> occluders = null, int grid = 3, GameObject pass = null,
        Bounds? aperture = null)
    {
        grid = Mathf.Clamp(grid, 2, 7);
        var r = new Result();
        if (cam == null) return r;
        try
        {
            var camT = cam.transform;
            Vector3 eye = camT.position;
            r.InFrustum = BoxInView(cam, b);
            var to = b.center - eye;
            r.Distance = to.magnitude;
            r.Angle = Vector3.Angle(camT.forward, to);
            r.Valid = true;
            float yMin = float.MaxValue, yMax = float.MinValue;
            bool any = false;
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                var v = cam.WorldToViewportPoint(c);
                if (v.z <= 0.01f) continue;
                any = true;
                yMin = Mathf.Min(yMin, Mathf.Clamp01(v.y));
                yMax = Mathf.Max(yMax, Mathf.Clamp01(v.y));
            }
            r.Height = any ? Mathf.Max(0f, yMax - yMin) : 0f;
            if (!r.InFrustum) { r.Points = 1 + grid * grid; r.Outside = r.Points; return r; }
            var pts = new List<Vector3>(1 + grid * grid) { b.center };
            float top = b.max.y - Mathf.Min(0.03f, b.size.y * 0.1f);
            for (int ix = 0; ix < grid; ix++)
                for (int iz = 0; iz < grid; iz++)
                    pts.Add(new Vector3(Mathf.Lerp(b.min.x, b.max.x, 0.15f + 0.7f * ix / (grid - 1)), top, Mathf.Lerp(b.min.z, b.max.z, 0.15f + 0.7f * iz / (grid - 1))));
            r.Points = pts.Count;
            int seen = 0;
            var player = WorldRefs.PlayerObject;
            foreach (var p in pts)
            {
                var v = cam.WorldToViewportPoint(p);
                if (v.z <= 0.01f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) { r.Outside++; continue; }
                var d = p - eye;
                float dist = d.magnitude;
                if (dist < 0.05f) { seen++; continue; }
                var dir = d / dist;
                if (aperture.HasValue)
                {
                    if (!SegmentHitsBox(eye, p, aperture.Value)) { r.ByWorld++; r.Blocker ??= "ściana poza otworem"; continue; }
                }
                else
                {
                    string blocker = WorldBlocker(eye, dir, dist, self, player, pass);
                    if (blocker != null) { r.ByWorld++; r.Blocker ??= blocker; continue; }
                }
                if (occluders != null && CharacterBlocks(eye, p, occluders)) { r.ByCharacter++; continue; }
                seen++;
            }
            r.Visible = r.Points > 0 ? seen / (float)r.Points : 0f;
        }
        catch (Exception ex) { ModLog.Line("VIEW", $"pomiar kadru: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); r.Valid = false; }
        return r;
    }

    public static bool ClearLine(Vector3 eye, Vector3 p, GameObject self = null)
    {
        var d = p - eye;
        float dist = d.magnitude;
        if (dist < 0.05f) return true;
        try { return WorldBlocker(eye, d / dist, dist, self, WorldRefs.PlayerObject, null) == null; } catch { return false; }
    }

    private static readonly Dictionary<int, bool> Seen = new();

    private static string WorldBlocker(Vector3 eye, Vector3 dir, float dist, GameObject self, GameObject player, GameObject pass)
    {
        var hits = Physics.RaycastAll(eye, dir, Mathf.Max(0f, dist - 0.1f), ~0, QueryTriggerInteraction.Ignore);
        if (hits == null) return null;
        string best = null;
        float bestD = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null) continue;
            try
            {
                var t = c.transform;
                if (player != null && t.IsChildOf(player.transform)) continue;
                if (self != null && t.IsChildOf(self.transform)) continue;
                if (pass != null && t.IsChildOf(pass.transform)) continue;
                if (hits[i].distance < 0.15f) continue;
                if (!VisibleCollider(c)) continue;
                if (hits[i].distance < bestD) { bestD = hits[i].distance; best = c.gameObject.name; }
            }
            catch { continue; }
        }
        return best;
    }

    private static bool VisibleCollider(Collider c)
    {
        int id;
        try { id = c.GetInstanceID(); } catch { return true; }
        if (Seen.TryGetValue(id, out bool v)) return v;
        v = false;
        try
        {
            if (!Walk.SightLine.IsInvisible(c))
                foreach (var r in c.gameObject.GetComponentsInChildren<Renderer>(false))
                    if (r != null && r.enabled && r.gameObject.name != "Pixelixation") { v = true; break; }
        }
        catch { v = true; }
        if (Seen.Count > 4000) Seen.Clear();
        Seen[id] = v;
        return v;
    }

    private static bool CharacterBlocks(Vector3 eye, Vector3 p, IList<Occluder> occ) => CharacterBlocker(eye, p, occ) != null;

    private static string CharacterBlocker(Vector3 eye, Vector3 p, IList<Occluder> occ)
    {
        for (int i = 0; i < occ.Count; i++)
        {
            var o = occ[i];
            if (o.Oriented)
            {
                var a = o.WorldToLocal.MultiplyPoint3x4(eye);
                var b = o.WorldToLocal.MultiplyPoint3x4(p);
                if (SegmentHitsBoxLocal(a, b, o.LocalBox, (p - eye).magnitude)) return o.Group ?? "pudło";
                continue;
            }
            if (o.Box.HasValue)
            {
                if (SegmentHitsBox(eye, p, o.Box.Value)) return o.Group ?? "pudło";
                continue;
            }
            if (SegmentDistance(eye, p, o.A, o.B) < o.Radius) return o.Group ?? "postać";
        }
        return null;
    }

    private static bool SegmentHitsBoxLocal(Vector3 a, Vector3 b, Bounds box, float worldLen)
    {
        var d = b - a;
        if (worldLen < 0.06f) return false;
        float tMax = (worldLen - 0.05f) / worldLen, tMin = 0f;
        for (int k = 0; k < 3; k++)
        {
            float o = a[k], v = d[k], lo = box.min[k], hi = box.max[k];
            if (Mathf.Abs(v) < 1e-7f) { if (o < lo || o > hi) return false; continue; }
            float t1 = (lo - o) / v, t2 = (hi - o) / v;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = Mathf.Max(tMin, t1);
            tMax = Mathf.Min(tMax, t2);
            if (tMin > tMax) return false;
        }
        return true;
    }

    public static Result MeasurePoints(Camera cam, IList<Vector3> pts, GameObject self, IList<Occluder> occluders, Bounds? aperture, Dictionary<string, int> byGroup = null)
    {
        var r = new Result();
        if (cam == null || pts == null || pts.Count == 0) return r;
        try
        {
            var eye = cam.transform.position;
            r.Valid = true;
            r.Points = pts.Count;
            var b = new Bounds(pts[0], Vector3.zero);
            foreach (var p in pts) b.Encapsulate(p);
            r.InFrustum = BoxInView(cam, b);
            r.Distance = (b.center - eye).magnitude;
            r.Angle = Vector3.Angle(cam.transform.forward, b.center - eye);
            float yMin = float.MaxValue, yMax = float.MinValue;
            int seen = 0;
            var player = WorldRefs.PlayerObject;
            void Count(string g) { if (byGroup == null) return; byGroup.TryGetValue(g, out int n); byGroup[g] = n + 1; }
            foreach (var p in pts)
            {
                var v = cam.WorldToViewportPoint(p);
                if (v.z <= 0.01f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) { r.Outside++; Count("poza kadrem"); continue; }
                yMin = Mathf.Min(yMin, v.y);
                yMax = Mathf.Max(yMax, v.y);
                var d = p - eye;
                float dist = d.magnitude;
                if (dist < 0.05f) { seen++; continue; }
                if (aperture.HasValue)
                {
                    if (!SegmentHitsBox(eye, p, aperture.Value)) { r.ByWorld++; r.Blocker ??= "ściana poza otworem"; Count("ściana poza otworem"); continue; }
                }
                else
                {
                    string blocker = WorldBlocker(eye, d / dist, dist, self, player, null);
                    if (blocker != null) { r.ByWorld++; r.Blocker ??= blocker; Count("świat"); continue; }
                }
                string g = occluders != null ? CharacterBlocker(eye, p, occluders) : null;
                if (g != null) { r.ByCharacter++; Count(g); continue; }
                seen++;
            }
            r.Height = yMax > yMin ? yMax - yMin : 0f;
            r.Visible = r.Points > 0 ? seen / (float)r.Points : 0f;
        }
        catch (Exception ex) { ModLog.Line("VIEW", $"pomiar punktów: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); r.Valid = false; }
        return r;
    }

    public static List<Occluder> MeshObbs(GameObject go, string group)
    {
        var list = new List<Occluder>();
        if (go == null) return list;
        try
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(false))
            {
                if (mf == null || mf.gameObject.name == "Pixelixation") continue;
                var r = mf.GetComponent<MeshRenderer>();
                var mesh = mf.sharedMesh;
                if (r == null || !r.enabled || mesh == null) continue;
                list.Add(Occluder.Obb(mf.transform, mesh.bounds, group));
            }
        }
        catch { }
        return list;
    }

    public static Bounds? MeshBoundsOnly(GameObject go)
    {
        if (go == null) return null;
        try
        {
            Bounds? acc = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || r.gameObject.name == "Pixelixation") continue;
                if (r.TryCast<MeshRenderer>() == null && r.TryCast<SkinnedMeshRenderer>() == null) continue;
                if (acc == null) acc = r.bounds; else { var b = acc.Value; b.Encapsulate(r.bounds); acc = b; }
            }
            return acc;
        }
        catch { return null; }
    }

    public static (List<Vector3> Body, List<Vector3> Pool, string Note) SubmeshPoints(GameObject go, Bounds? fallbackBody = null, Bounds? fallbackPool = null)
    {
        var body = new List<Vector3>();
        var pool = new List<Vector3>();
        if (go == null) return (body, pool, "brak rzeczy");
        Mesh mesh = null;
        Transform tr = go.transform;
        try
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf != null) mesh = mf.sharedMesh;
            if (mesh == null) { var smr = go.GetComponent<SkinnedMeshRenderer>(); if (smr != null) mesh = smr.sharedMesh; }
        }
        catch { }
        Bounds? bodyB = null, poolB = null;
        var heads = new List<Vector3>();
        string note;
        try
        {
            if (mesh == null) throw new InvalidOperationException("brak siatki");
            int n = mesh.subMeshCount;
            for (int i = 0; i < n; i++)
            {
                var sm = mesh.GetSubMesh(i);
                var bb = sm.bounds;
                var s = bb.size;
                float mx = Mathf.Max(s.x, Mathf.Max(s.y, s.z)), mn = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
                bool flat = mx > 0f && mn < 0.15f * mx && sm.indexCount < 2000;
                if (flat) { if (poolB == null) poolB = bb; else { var p = poolB.Value; p.Encapsulate(bb); poolB = p; } continue; }
                if (bodyB == null) bodyB = bb; else { var p = bodyB.Value; p.Encapsulate(bb); bodyB = p; }
                if (i == 2 || i == 3) heads.Add(bb.center);
            }
            note = $"podsiatki {n}";
        }
        catch (Exception ex)
        {
            note = $"podsiatki niedostępne ({ex.GetType().Name}): zapasowe pudła";
            bodyB = fallbackBody;
            poolB = fallbackPool;
        }
        if (bodyB == null) return (body, pool, note + "; brak ciała");
        Matrix4x4 m;
        try { m = tr.localToWorldMatrix; } catch { return (body, pool, note + "; brak macierzy"); }
        int up = 0;
        float best = -1f;
        for (int k = 0; k < 3; k++)
        {
            var axis = Vector3.zero; axis[k] = 1f;
            float dot = Mathf.Abs(Vector3.Dot(m.MultiplyVector(axis).normalized, Vector3.up));
            if (dot > best) { best = dot; up = k; }
        }
        int a1 = (up + 1) % 3, a2 = (up + 2) % 3;
        var bdy = bodyB.Value;
        int along = bdy.size[a1] >= bdy.size[a2] ? a1 : a2, across = along == a1 ? a2 : a1;
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 3; j++)
            {
                var p = bdy.center;
                p[along] = Mathf.Lerp(bdy.min[along], bdy.max[along], 0.15f + 0.7f * i / 4f);
                p[across] = Mathf.Lerp(bdy.min[across], bdy.max[across], 0.15f + 0.7f * j / 2f);
                p[up] = bdy.center[up];
                body.Add(m.MultiplyPoint3x4(p));
            }
        if (heads.Count == 0) { var c = bdy.center; heads.Add(c); var c2 = bdy.center; c2[along] = Mathf.Lerp(bdy.min[along], bdy.max[along], 0.9f); heads.Add(c2); }
        foreach (var h in heads.Take(2)) body.Add(m.MultiplyPoint3x4(h));
        if (poolB.HasValue)
        {
            var pb = poolB.Value;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    var p = pb.center;
                    p[a1] = Mathf.Lerp(pb.min[a1], pb.max[a1], 0.15f + 0.7f * i / 2f);
                    p[a2] = Mathf.Lerp(pb.min[a2], pb.max[a2], 0.15f + 0.7f * j / 2f);
                    if (p[a1] >= bdy.min[a1] && p[a1] <= bdy.max[a1] && p[a2] >= bdy.min[a2] && p[a2] <= bdy.max[a2]) continue;
                    float sgn = Mathf.Sign(Vector3.Dot(m.MultiplyVector(UnitAxis(up)), Vector3.up));
                    p[up] = sgn >= 0f ? Mathf.Lerp(pb.min[up], pb.max[up], 0.1f) : Mathf.Lerp(pb.max[up], pb.min[up], 0.1f);
                    pool.Add(m.MultiplyPoint3x4(p));
                }
        }
        return (body, pool, note);
    }

    private static Vector3 UnitAxis(int k) { var v = Vector3.zero; v[k] = 1f; return v; }

    public static bool SegmentHitsBox(Vector3 a, Vector3 b, Bounds box)
    {
        var d = b - a;
        float len = d.magnitude;
        if (len < 0.06f) return false;
        float tMax = (len - 0.05f) / len, tMin = 0f;
        for (int k = 0; k < 3; k++)
        {
            float o = a[k], v = d[k], lo = box.min[k], hi = box.max[k];
            if (Mathf.Abs(v) < 1e-6f) { if (o < lo || o > hi) return false; continue; }
            float t1 = (lo - o) / v, t2 = (hi - o) / v;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = Mathf.Max(tMin, t1);
            tMax = Mathf.Min(tMax, t2);
            if (tMin > tMax) return false;
        }
        return true;
    }

    public static bool BoxInView(Camera cam, Bounds b)
    {
        bool anyFront = false, left = false, right = false, below = false, above = false;
        for (int i = 0; i < 9; i++)
        {
            var c = i == 8 ? b.center : new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
            var v = cam.WorldToViewportPoint(c);
            if (v.z <= 0.01f) continue;
            anyFront = true;
            if (v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f) return true;
            if (v.x < 0f) left = true; else if (v.x > 1f) right = true;
            if (v.y < 0f) below = true; else if (v.y > 1f) above = true;
        }
        return anyFront && ((left && right) || (below && above));
    }

    public static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-6f && e <= 1e-6f) return (p1 - p2).magnitude;
        if (a <= 1e-6f) { s = 0f; t = Mathf.Clamp01(f / e); }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-6f) { t = 0f; s = Mathf.Clamp01(-c / a); }
            else
            {
                float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                s = denom != 0f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
            }
        }
        return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
    }

    public static List<Occluder> BodyOf(Animator a) => BodyOf(a, BodyOpts.Legacy);

    public static Transform Bone(Animator a, HumanBodyBones h, string name, bool armatureOnly)
    {
        if (a == null) return null;
        Transform t = null;
        try { if (a.isHuman) t = a.GetBoneTransform(h); } catch { }
        if (t != null) return t;
        if (!armatureOnly) return FindDeep(a.transform, name);
        var arm = FindDeep(a.transform, "Armature");
        if (arm != null) return FindDeep(arm, name);
        return FindDeepNoRenderer(a.transform, name);
    }

    private static Transform FindDeepNoRenderer(Transform root, string name)
    {
        if (root == null) return null;
        try
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == name && c.GetComponent<Renderer>() == null) return c;
                var d = FindDeepNoRenderer(c, name);
                if (d != null) return d;
            }
        }
        catch { }
        return null;
    }

    public static List<Occluder> BodyOf(Animator a, BodyOpts o)
    {
        var list = new List<Occluder>();
        if (a == null) return list;
        o ??= BodyOpts.Legacy;
        Transform B(HumanBodyBones h, string name) => Bone(a, h, name, o.ArmatureOnly);
        var hips = B(HumanBodyBones.Hips, "Hips");
        var chest = B(HumanBodyBones.Chest, "Chest");
        var head = B(HumanBodyBones.Head, "Head");
        void Cap(Transform x, Transform y, float r, string g) { if (x != null && y != null) list.Add(Occluder.Capsule(x.position, y.position, r, g)); }
        Cap(hips, chest, o.Torso, "tułów");
        Cap(chest, head, o.ArmatureOnly ? Mathf.Min(o.Torso, 0.11f) : o.Torso, "tułów");
        if (head != null) list.Add(Occluder.Capsule(head.position, head.position + Vector3.up * 0.12f, o.Head, "głowa"));
        Cap(B(HumanBodyBones.LeftUpperLeg, "Left leg"), B(HumanBodyBones.LeftLowerLeg, "Left knee"), o.UpperLeg, "nogi");
        Cap(B(HumanBodyBones.LeftLowerLeg, "Left knee"), B(HumanBodyBones.LeftFoot, "Left ankle"), o.LowerLeg, "nogi");
        Cap(B(HumanBodyBones.RightUpperLeg, "Right leg"), B(HumanBodyBones.RightLowerLeg, "Right knee"), o.UpperLeg, "nogi");
        Cap(B(HumanBodyBones.RightLowerLeg, "Right knee"), B(HumanBodyBones.RightFoot, "Right ankle"), o.LowerLeg, "nogi");
        Cap(hips, B(HumanBodyBones.LeftUpperLeg, "Left leg"), o.HipLeg, "nogi");
        Cap(hips, B(HumanBodyBones.RightUpperLeg, "Right leg"), o.HipLeg, "nogi");
        Cap(B(HumanBodyBones.LeftUpperArm, "Left arm"), B(HumanBodyBones.LeftLowerArm, "Left elbow"), o.UpperArm, "ręce");
        Cap(B(HumanBodyBones.LeftLowerArm, "Left elbow"), B(HumanBodyBones.LeftHand, "Left wrist"), o.LowerArm, "ręce");
        Cap(B(HumanBodyBones.RightUpperArm, "Right arm"), B(HumanBodyBones.RightLowerArm, "Right elbow"), o.UpperArm, "ręce");
        Cap(B(HumanBodyBones.RightLowerArm, "Right elbow"), B(HumanBodyBones.RightHand, "Right wrist"), o.LowerArm, "ręce");
        return list;
    }

    public static Bounds? BoneBounds(GameObject go)
    {
        if (go == null) return null;
        Animator a = null;
        try { a = go.GetComponent<Animator>() ?? go.GetComponentInChildren<Animator>(true); } catch { }
        if (a == null) return null;
        var caps = BodyOf(a);
        if (caps.Count == 0) return null;
        var b = new Bounds(caps[0].A, Vector3.zero);
        foreach (var c in caps) { b.Encapsulate(c.A); b.Encapsulate(c.B); }
        b.Expand(0.3f);
        return b;
    }

    public static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        try
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == name) return c;
                var d = FindDeep(c, name);
                if (d != null) return d;
            }
        }
        catch { }
        return null;
    }

    public static Bounds? RendererBounds(GameObject go)
    {
        if (go == null) return null;
        try
        {
            Bounds? acc = null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled) continue;
                if (r.gameObject.name == "Pixelixation") continue;
                if (acc == null) acc = r.bounds; else { var b = acc.Value; b.Encapsulate(r.bounds); acc = b; }
            }
            return acc;
        }
        catch { return null; }
    }

    public static void Shot(string name)
    {
        try
        {
            if (!Config.Settings.DevWalkRun.Value || !ShotVariant()) return;
            string dir = ShotDir;
            if (dir == null) return;
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, $"{DateTime.Now:HH-mm-ss-fff}-{name}.png");
            ScreenCapture.CaptureScreenshot(file);
            ModLog.Line("SHOT", $"zrzut ekranu (tylko tryb testowy): {Path.GetFileName(file)}");
        }
        catch (Exception ex) { ModLog.Line("SHOT", $"zrzut nie wyszedł: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static bool ShotVariant()
    {
        string v = (Config.Settings.DevWalkVariant?.Value ?? string.Empty).ToLowerInvariant();
        foreach (var w in v.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
            if (w.StartsWith("pomiar", StringComparison.Ordinal) || w == "zostan" || w == "sejf") return true;
        return false;
    }

    private static string ShotDir
    {
        get
        {
            string local = LocalDir;
            return local == null ? null : Path.Combine(local, "pelna-0140-testy-ZAWIERA-SPOILERY", "kadry", DateTime.Now.ToString("yyyy-MM-dd_HH"));
        }
    }

    internal static string LocalDir
    {
        get
        {
            try
            {
                string guard = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "MiSideAccess", "test-guard.txt");
                if (!File.Exists(guard)) return null;
                foreach (var l in File.ReadAllLines(guard))
                {
                    var t = l.Trim();
                    if (!t.StartsWith("dir", StringComparison.Ordinal)) continue;
                    int eq = t.IndexOf('=');
                    if (eq < 0) continue;
                    string backup = t.Substring(eq + 1).Trim();
                    return Directory.GetParent(backup)?.FullName;
                }
            }
            catch { }
            return null;
        }
    }
}
#endif
