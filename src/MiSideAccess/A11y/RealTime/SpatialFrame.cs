using MiSideAccess.Game;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.A11y.RealTime;

public readonly struct SpatialRel
{
    public readonly float Angle;
    public readonly float Distance;
    public readonly float Dy;

    public SpatialRel(float angle, float distance, float dy)
    {
        Angle = angle;
        Distance = distance;
        Dy = dy;
    }

    public float Front => Mathf.Cos(Angle * Mathf.Deg2Rad);

    public float Pan => Mathf.Clamp(Mathf.Sin(Angle * Mathf.Deg2Rad), -1f, 1f);

    public int Hour => Geo.Hour(Angle);

    public string RelWord => Front > 0.25f ? "wyzej" : Front < -0.25f ? "nizej" : "rowno";

    public string Timbre => Front >= 0f ? "jasna" : "stlumiona";
}

public static class SpatialFrame
{
    public static Vector3 Ear => WorldRefs.Eyes ?? WorldRefs.FeetOrZero;

    public static float Yaw => Look.Yaw;

    public static SpatialRel Rel(Vector3 p)
    {
        var ear = Ear;
        float dx = p.x - ear.x, dz = p.z - ear.z;
        float dist = Mathf.Sqrt(dx * dx + dz * dz);
        float bearing = Geo.Bearing(ear, p);
        float angle = Geo.Delta(Yaw, bearing);
        return new SpatialRel(angle, dist, p.y - ear.y);
    }

    public static bool Facing(Vector3 from, Vector3 forward, Vector3 to, float maxDeg)
    {
        var f = forward; f.y = 0f;
        var d = to - from; d.y = 0f;
        if (f.sqrMagnitude < 1e-4f || d.sqrMagnitude < 1e-4f) return false;
        return Vector3.Angle(f, d) <= maxDeg;
    }
}
