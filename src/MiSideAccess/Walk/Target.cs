using Il2Cpp;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using UnityEngine;

namespace MiSideAccess.Walk;

public enum TargetGroup
{
    Things = 0,
    Furniture = 1,
    Passages = 2,
    Characters = 3,
}

public static class TargetGroups
{
    public const int Count = 4;
}

public enum TargetKind
{
    Interactive,
    State,
    Sign,
    Door,
    FakeDoor,
    Zone,
    Moving,
    Character,
    Furniture,
}

public sealed class DoorDef
{
    public string PathSuffix;
    public string RoomA;
    public string RoomB;
    public Vector3 Center;
    public Vector3 Normal;
    public float Approach = 0.9f;
#if FULL
    public bool SideByRoom;

    public float ApproachSide(Vector3 feet, string room)
    {
        if (SideByRoom && room != null && (room == RoomA || room == RoomB)) return room == RoomB ? 1f : -1f;
        return Side(feet);
    }
#endif

    public float Side(Vector3 p)
    {
        var d = p - Center;
        d.y = 0f;
        return Vector3.Dot(d, Normal);
    }

    public string OtherRoom(string room) => room == RoomA ? RoomB : RoomA;

    public Vector3 ApproachPoint(string fromRoom)
    {
        float sign = fromRoom == RoomB ? 1f : -1f;
        return Center + Normal * (Approach * sign);
    }

    public Vector3 ExitPoint(string fromRoom)
    {
        float sign = fromRoom == RoomB ? -1f : 1f;
        return Center + Normal * (Approach * sign);
    }
}

public sealed class Target
{
    public string Key;
    public TargetGroup Group;
    public TargetKind Kind;
    public string Name;

    public GameObject Go;
    public Collider Col;

    public ObjectInteractive Oi;

    public DoorDef Door;
    public ObjectDoor DoorComp;

    public Func<Vector3> Pos;

    public Collider Zone;

    public Func<string> Describe;

    public string Room;

    public bool Glows;

    public bool Surrounds;

    public string WorldTextKey;

    public string Path;

    public Box3? Box;

    public GameObject[] Members;

    public Box3? Footprint;

    public bool Waypoint;

    public Action<Func<Vector3, Vector3>> Relocate;

    public GameWayGoal GameWay;

    public Func<Vector3, float?> DistanceOverride;

#if FULL
    public Action<bool> OnUse;

    public Action OnRemote;

    public bool UseInPlace;
#endif

    public bool Alive => Go == null ? Pos != null : WorldRefs.Alive(Go);

    public Vector3 Center
    {
        get
        {
            try
            {
                if (Pos != null) return Pos();
                if (Box.HasValue) return Box.Value.Center;
                if (Col != null && WorldRefs.Alive(Col)) return Col.bounds.center;
                if (Go != null) return Go.transform.position;
            }
            catch { }
            return Vector3.zero;
        }
    }

    public Vector3 ClosestPoint(Vector3 from)
    {
        try
        {
            if (Pos == null && Box.HasValue)
            {
                var b = Box.Value;
                return b.Clamp(new Vector3(from.x, b.Center.y, from.z));
            }
            if (Pos == null && Col != null && WorldRefs.Alive(Col) && Col.enabled && ClosestPointSupported(Col))
            {
                var c = Col.bounds.center;
                var probe = new Vector3(from.x, c.y, from.z);
                return Col.ClosestPoint(probe);
            }
            if (Pos == null && Col != null && WorldRefs.Alive(Col))
            {
                var c = Col.bounds.center;
                return Geo.ClampToBox(Col.bounds, new Vector3(from.x, c.y, from.z));
            }
        }
        catch { }
        return Center;
    }

    public static bool ClosestPointSupported(Collider c)
    {
        try
        {
            var mc = c.TryCast<MeshCollider>();
            return mc == null || mc.convex;
        }
        catch { return false; }
    }

    public float FlatDistance(Vector3 feet)
    {
        if (DistanceOverride != null)
        {
            float? d = null;
            try { d = DistanceOverride(feet); } catch { }
            if (d.HasValue) return d.Value;
        }
        var p = ClosestPoint(feet);
        p.y = 0f; feet.y = 0f;
        return Vector3.Distance(p, feet);
    }

    public bool Usable
    {
        get
        {
            if (Kind != TargetKind.Interactive || Oi == null) return false;
            try
            {
                return WorldRefs.Alive(Oi) && Oi.active && Oi.enabled && Oi.gameObject.activeInHierarchy
                       && (Oi.objectInteractive == null || Oi.objectInteractive.activeInHierarchy);
            }
            catch { return false; }
        }
    }
}

public static class Geo
{
    public static float Bearing(Vector3 from, Vector3 to)
    {
        float dx = to.x - from.x, dz = to.z - from.z;
        float a = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
        return Norm360(a);
    }

    public static float Norm360(float a)
    {
        a %= 360f;
        if (a < 0f) a += 360f;
        return a;
    }

    public static float Delta(float from, float to)
    {
        float d = Norm360(to - from);
        if (d > 180f) d -= 360f;
        return d;
    }

    public static int Hour(float relative)
    {
        int h = (int)Math.Round(Norm360(relative) / 30f, MidpointRounding.AwayFromZero) % 12;
        return h == 0 ? 12 : h;
    }

    public static int HourOf(Vector3 from, Vector3 to, float yaw) => Hour(Bearing(from, to) - yaw);

    public static string HourText(int hour) => Strings.T("walk.hour", hour);

    public static string HourAt(int hour) => Strings.T("walk.hour_at", hour);

    public static string Meters(float m) => Strings.Meters(m);

    public static bool InsideXZ(Bounds b, Vector3 p)
    {
        var c = b.center; var e = b.extents;
        return Mathf.Abs(p.x - c.x) <= e.x && Mathf.Abs(p.z - c.z) <= e.z;
    }

    public static Vector3 ClampToBox(Bounds b, Vector3 p)
    {
        var c = b.center; var e = b.extents;
        return new Vector3(Mathf.Clamp(p.x, c.x - e.x, c.x + e.x), Mathf.Clamp(p.y, c.y - e.y, c.y + e.y), Mathf.Clamp(p.z, c.z - e.z, c.z + e.z));
    }

    public static Box3 BoxOf(Bounds b)
    {
        var c = b.center; var e = b.extents;
        return new Box3(c - e, c + e);
    }

    public static float SegmentEntersXZ(Bounds b, Vector3 a, Vector3 bEnd)
    {
        var c = b.center; var e = b.extents;
        float t0 = 0f, t1 = 1f;
        float[] p0 = { a.x, a.z };
        float[] d = { bEnd.x - a.x, bEnd.z - a.z };
        float[] mn = { c.x - e.x, c.z - e.z };
        float[] mx = { c.x + e.x, c.z + e.z };
        for (int i = 0; i < 2; i++)
        {
            if (Mathf.Abs(d[i]) < 1e-6f)
            {
                if (p0[i] < mn[i] || p0[i] > mx[i]) return -1f;
                continue;
            }
            float ta = (mn[i] - p0[i]) / d[i], tb = (mx[i] - p0[i]) / d[i];
            if (ta > tb) { var tmp = ta; ta = tb; tb = tmp; }
            t0 = Mathf.Max(t0, ta);
            t1 = Mathf.Min(t1, tb);
            if (t0 > t1) return -1f;
        }
        return t0;
    }
}

public readonly struct Box3
{
    public readonly Vector3 Min;
    public readonly Vector3 Max;

    public Box3(Vector3 min, Vector3 max)
    {
        Min = new Vector3(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Min(min.z, max.z));
        Max = new Vector3(Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y), Mathf.Max(min.z, max.z));
    }

    public Vector3 Center => new((Min.x + Max.x) * 0.5f, (Min.y + Max.y) * 0.5f, (Min.z + Max.z) * 0.5f);
    public Vector3 Size => new(Max.x - Min.x, Max.y - Min.y, Max.z - Min.z);

    public Box3 Union(Box3 o) => new(
        new Vector3(Mathf.Min(Min.x, o.Min.x), Mathf.Min(Min.y, o.Min.y), Mathf.Min(Min.z, o.Min.z)),
        new Vector3(Mathf.Max(Max.x, o.Max.x), Mathf.Max(Max.y, o.Max.y), Mathf.Max(Max.z, o.Max.z)));

    public Vector3 Clamp(Vector3 p) => new(Mathf.Clamp(p.x, Min.x, Max.x), Mathf.Clamp(p.y, Min.y, Max.y), Mathf.Clamp(p.z, Min.z, Max.z));

    public float FlatDistance(Vector3 p)
    {
        float dx = Mathf.Max(0f, Mathf.Max(Min.x - p.x, p.x - Max.x));
        float dz = Mathf.Max(0f, Mathf.Max(Min.z - p.z, p.z - Max.z));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public override string ToString() =>
        $"x {Min.x:F2}..{Max.x:F2}, y {Min.y:F2}..{Max.y:F2}, z {Min.z:F2}..{Max.z:F2}";
}
