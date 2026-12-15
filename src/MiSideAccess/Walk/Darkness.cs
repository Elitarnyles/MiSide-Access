using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Scenes;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class Darkness
{
    private struct Lamp
    {
        public Vector3 Pos;
        public Vector3 Fwd;
        public float Range;
        public float CosHalf;
        public bool Spot;
        public bool Hand;
        public bool Sun;
        public float Intensity;
        public GameObject Go;
    }

    private static readonly List<Lamp> Lamps = new();
    private static float _scanAt = float.NegativeInfinity;
    private static bool _logged;
#if FULL
    private static string _handSig;

    private static float HandSpotTurnRange(float range) => Mathf.Clamp(range * 0.8f, 4f, 8f);

    private const float HandSpotViewRange = 12f;
    private const float HandSpotViewAngle = 45f;

    private static bool InCameraCone(Vector3 p, Vector3? eyes)
    {
        var cam = WorldRefs.CameraT;
        if (!eyes.HasValue || cam == null) return false;
        try { return Vector3.Angle(cam.forward, p - eyes.Value) <= HandSpotViewAngle; } catch { return false; }
    }
#endif

    private const float MinIntensity = 0.05f;
    private const float NearMeters = 1.5f;
    private const float ScanPeriod = 0.25f;

    public static void Reset()
    {
        Lamps.Clear();
        _scanAt = float.NegativeInfinity;
        _logged = false;
#if FULL
        _handSig = null;
#endif
    }

    public static bool Active
    {
        get
        {
            try { return Settings.SightRule.Value && (SceneProfiles.Current?.Dark ?? false); }
            catch { return false; }
        }
    }

    private static void Refresh()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _scanAt < ScanPeriod && now >= _scanAt) return;
        _scanAt = now;
        Lamps.Clear();
        Transform player = null, cam = null;
        try { player = WorldRefs.PlayerObject?.transform; } catch { }
        try { cam = WorldRefs.CameraT; } catch { }
        int handle = SceneKind.ActiveHandle;
        try
        {
            foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>())
            {
                if (l == null) continue;
                try
                {
                    if (!l.enabled || !l.gameObject.activeInHierarchy) continue;
                    if (l.intensity < MinIntensity) continue;
                    var t = l.transform;
                    bool hand = (player != null && t.IsChildOf(player)) || (cam != null && t.IsChildOf(cam));
                    if (!hand && l.gameObject.scene.handle != handle) continue;
                    var type = l.type;
                    var lamp = new Lamp { Pos = t.position, Fwd = t.forward, Range = l.range, Intensity = l.intensity, Hand = hand, Go = l.gameObject };
                    if (type == LightType.Directional) { lamp.Sun = true; lamp.Range = float.MaxValue; }
                    else if (type == LightType.Spot) { lamp.Spot = true; lamp.CosHalf = Mathf.Cos(Mathf.Clamp(l.spotAngle * 0.5f, 1f, 89f) * Mathf.Deg2Rad); }
                    else if (type != LightType.Point) continue;
                    Lamps.Add(lamp);
                }
                catch { }
            }
        }
        catch (Exception ex) { ModLog.Verbose("DARK", "światła: " + ex.Message); }
#if FULL
        bool relog = false;
        string handSig = string.Join(";", Lamps.Where(x => x.Hand).Select(x => $"{(x.Spot ? "S" : "P")}{x.Range:F0}"));
        if (handSig != _handSig) { relog = _handSig != null; _handSig = handSig; }
        if ((!_logged || relog) && Settings.DevWalkRun.Value && Active)
#else
        if (!_logged && Settings.DevWalkRun.Value && Active)
#endif
        {
            _logged = true;
            ModLog.Line("DARK", "reguła ciemności działa; świateł włączonych " + Lamps.Count + ": " + string.Join("; ", Lamps.Select(x => $"{(x.Hand ? "w ręku " : string.Empty)}{(x.Spot ? "reflektor" : x.Sun ? "kierunkowe" : "punktowe")} {x.Intensity:F2} zasięg {x.Range:F1} w {x.Pos.x:F1};{x.Pos.y:F1};{x.Pos.z:F1}")));
        }
    }

    public static string Report()
    {
        Refresh();
        return string.Join("; ", Lamps.Select(x => $"{(x.Hand ? "ręka " : string.Empty)}{(x.Spot ? "S" : "P")}{x.Intensity:F2}/{x.Range:F0} {x.Pos.x:F1};{x.Pos.z:F1}"));
    }

    public static bool Lit(Vector3 p, GameObject self = null)
    {
        Refresh();
        var eyes = WorldRefs.Eyes;
        foreach (var l in Lamps)
        {
            if (l.Sun) return true;
            var origin = l.Hand && eyes.HasValue ? eyes.Value : l.Pos;
            var d = p - l.Pos;
            float dist = d.magnitude;
            if (dist > l.Range) continue;
#if FULL
            if (l.Spot && l.Hand && dist > HandSpotTurnRange(l.Range) && (dist > HandSpotViewRange || !InCameraCone(p, eyes))) continue;
#endif
            if (l.Spot && !l.Hand && dist > 0.3f && Vector3.Dot(d / dist, l.Fwd) < l.CosHalf) continue;
            if (!Sight.Clear(origin, p, self ?? l.Go)) continue;
            return true;
        }
        return false;
    }

    public static bool Sees(Vector3 p, GameObject self = null)
    {
        if (!Active) return true;
        var eyes = WorldRefs.Eyes;
        if (eyes.HasValue && (p - eyes.Value).magnitude <= NearMeters) return true;
        var feet = WorldRefs.Feet;
        if (feet.HasValue && new Vector2(p.x - feet.Value.x, p.z - feet.Value.z).magnitude <= NearMeters * 0.8f && p.y < (feet.Value.y + 2.2f)) return true;
        return Lit(p, self);
    }

    public static bool SeesTarget(Target t)
    {
        if (!Active || t == null) return true;
        var eyes = WorldRefs.Eyes ?? WorldRefs.FeetOrZero + Vector3.up * 1.6f;
        Vector3 c = t.Center;
        if (Sees(c, t.Go)) return true;
        if (t.Kind == TargetKind.Character && t.Go != null)
        {
            Vector3 feet;
            try { feet = t.Go.transform.position; } catch { return false; }
            foreach (float h in new[] { 0.5f, 0.9f, 1.4f })
                if (Sees(feet + Vector3.up * h, t.Go)) return true;
            return false;
        }
        Vector3 cp;
        try { cp = t.ClosestPoint(eyes); } catch { return false; }
        if ((cp - c).sqrMagnitude < 0.04f) return false;
        cp.y = Mathf.Min(cp.y, c.y + 0.5f);
        return Sees(cp, t.Go);
    }

    public static bool PlayerInRoomLight()
    {
        Refresh();
        var eyes = WorldRefs.Eyes;
        if (!eyes.HasValue) return true;
        var p = eyes.Value - Vector3.up * 0.4f;
        foreach (var l in Lamps)
        {
            if (l.Hand) continue;
            if (l.Sun) return true;
            var d = p - l.Pos;
            float dist = d.magnitude;
            if (dist > l.Range) continue;
            if (l.Spot && dist > 0.3f && Vector3.Dot(d / dist, l.Fwd) < l.CosHalf) continue;
            if (!Sight.Clear(l.Pos, p, l.Go)) continue;
            return true;
        }
        return false;
    }

    public static bool HandLight()
    {
        Refresh();
        return Lamps.Any(l => l.Hand);
    }

    public static List<(Vector3 Pos, float Dist)> VisibleLamps(int max)
    {
        Refresh();
        var list = new List<(Vector3, float)>();
        var eyes = WorldRefs.Eyes;
        if (!eyes.HasValue) return list;
        foreach (var l in Lamps)
        {
            if (l.Hand || l.Sun) continue;
            float dist = (l.Pos - eyes.Value).magnitude;
            if (dist > 25f) continue;
            if (!Sight.Clear(eyes.Value, l.Pos, l.Go)) continue;
            if (list.Any(x => (x.Item1 - l.Pos).magnitude < 0.6f)) continue;
            list.Add((l.Pos, dist));
        }
        return list.OrderBy(x => x.Item2).Take(max).ToList();
    }
}
