using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class Relocations
{
    public sealed class Portal
    {
        public Collider Zone;
        public Transform ZoneT;
        public Transform Target;
        public string Name;
#if FULL
        public Il2Cpp.Trigger_Teleport Comp;
#endif
    }

    private static readonly List<Portal> List = new();
    private static float _listAt = float.NegativeInfinity;
    private const float ListLife = 1.0f;

    private static Vector3? _prevFeet;
    private static int _prevFrame = -1;

    public static int Serial { get; private set; }

    public static Portal Last { get; private set; }
    public static Vector3 LastFrom { get; private set; }
    public static Vector3 LastTo { get; private set; }
    public static float LastAt { get; private set; } = float.NegativeInfinity;

    public static void Reset()
    {
        List.Clear();
        _listAt = float.NegativeInfinity;
        _prevFeet = null;
        _prevFrame = -1;
        Last = null;
        LastAt = float.NegativeInfinity;
    }

    public static IReadOnlyList<Portal> All
    {
        get
        {
#if FULL
            float now = Time.realtimeSinceStartup;
            if (now - _listAt < ListLife && now >= _listAt) return List;
            _listAt = now;
            List.Clear();
            try
            {
                foreach (var tp in UnityEngine.Object.FindObjectsOfType<Il2Cpp.Trigger_Teleport>())
                {
                    if (tp == null || !tp.enabled || !tp.gameObject.activeInHierarchy) continue;
                    if (!SceneKind.InLocation(tp.gameObject)) continue;
                    var c = tp.GetComponent<Collider>();
                    if (c == null || !c.enabled) continue;
                    Transform target = null;
                    try { target = tp.targetTeleport; } catch { }
                    if (target == null) continue;
                    List.Add(new Portal
                    {
                        Zone = c,
                        ZoneT = tp.transform,
                        Target = target,
                        Comp = tp,
                        Name = Settings.DevWalkRun.Value ? UI.UiText.PathOf(tp.gameObject) : "strefa",
                    });
                }
            }
            catch (Exception ex) { ModLog.Verbose("PORTAL", "przegląd: " + ex.Message); }
#endif
            return List;
        }
    }

    public static Vector3 Map(Portal p, Vector3 point)
    {
        try
        {
            var l = p.ZoneT.InverseTransformPoint(point);
            var t = p.Target;
            return t.position + t.right * l.x + t.up * l.y + t.forward * l.z;
        }
        catch { return point; }
    }

    public static Vector3 Unmap(Portal p, Vector3 point)
    {
        try
        {
            var t = p.Target;
            var d = point - t.position;
            var l = new Vector3(Vector3.Dot(d, t.right), Vector3.Dot(d, t.up), Vector3.Dot(d, t.forward));
            return p.ZoneT.TransformPoint(l);
        }
        catch { return point; }
    }

    public static float MapYaw(Portal p, float yaw)
    {
        try { return Geo.Norm360(p.Target.eulerAngles.y + (yaw - p.ZoneT.eulerAngles.y)); }
        catch { return yaw; }
    }

    public static int Side(Portal p, Vector3 point)
    {
        try
        {
            var l = p.ZoneT.InverseTransformPoint(point);
            float axis = l.x;
            var bc = p.Zone.TryCast<BoxCollider>();
            if (bc != null)
            {
                var s = bc.size;
                l -= bc.center;
                axis = Mathf.Abs(s.x) <= Mathf.Abs(s.z) ? l.x : l.z;
            }
            return axis > 0.01f ? 1 : axis < -0.01f ? -1 : 0;
        }
        catch { return 0; }
    }

    public static bool IsZone(Collider c)
    {
        if (c == null) return false;
        foreach (var p in All) { try { if (p.Zone.Pointer == c.Pointer) return true; } catch { } }
        return false;
    }

    public static Portal Crossed(Vector3 a, Vector3 b, out float t)
    {
        t = -1f;
        var feet = WorldRefs.Feet ?? a;
        Portal best = null;
        float bestT = float.MaxValue;
        foreach (var p in All)
        {
            Bounds bd;
            try { bd = p.Zone.bounds; } catch { continue; }
            if (Geo.InsideXZ(bd, feet) && Mathf.Abs(feet.y + 1f - bd.center.y) <= bd.extents.y + 1f) continue;
            float y = (a.y + b.y) * 0.5f + 1.0f;
            if (Mathf.Abs(y - bd.center.y) > bd.extents.y + 0.6f) continue;
            float tt = Geo.SegmentEntersXZ(bd, a, b);
            if (tt >= 0f && tt < bestT) { bestT = tt; best = p; }
        }
        if (best != null) t = bestT;
        return best;
    }

    public static Portal CrossedPath(List<Vector3> corners, out int segment)
    {
        segment = -1;
        if (corners == null) return null;
        for (int i = 1; i < corners.Count; i++)
        {
            var p = Crossed(corners[i - 1], corners[i], out _);
            if (p != null) { segment = i; return p; }
        }
        return null;
    }

    public static void Tick()
    {
#if FULL
        if (!Scenes.SceneProfiles.CurrentHasWalking) { _prevFeet = null; return; }
        var feet = WorldRefs.Feet;
        if (!feet.HasValue) { _prevFeet = null; return; }
        int frame = Time.frameCount;
        var prev = _prevFeet;
        bool consecutive = frame - _prevFrame <= 2;
        _prevFeet = feet;
        _prevFrame = frame;
        if (!prev.HasValue || !consecutive) return;
        if ((feet.Value - prev.Value).magnitude < 0.8f) return;
        Portal hit = null;
        foreach (var p in All)
        {
            float dont = 0f;
            try { dont = p.Comp.timeDontTP; } catch { continue; }
            if (dont > 0f && dont <= 0.2f + 1e-4f) { hit = p; break; }
        }
        if (hit == null) return;
        Serial++;
        Last = hit;
        LastFrom = prev.Value;
        LastTo = feet.Value;
        LastAt = Time.realtimeSinceStartup;
        ModLog.Line("PORTAL", $"{hit.Name}: {prev.Value.x:F2};{prev.Value.y:F2};{prev.Value.z:F2} -> {feet.Value.x:F2};{feet.Value.y:F2};{feet.Value.z:F2}, kurs {Look.Yaw:F0}");
        Targets.MarkDirty("przeniesienie");
#endif
    }
}
