using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.House;

internal sealed class HouseXform
{
    public readonly int Angle;
    public readonly float OX, OY, OZ;
    public readonly string PathPrefix;
    public readonly HouseLayout Layout;

    private HouseXform(int angle, float ox, float oy, float oz, string pathPrefix, HouseLayout layout = HouseLayout.Common)
    {
        Angle = angle;
        OX = ox; OY = oy; OZ = oz;
        PathPrefix = pathPrefix;
        Layout = layout;
    }

    public static readonly HouseXform Scene19 = new(180, -33.14f, 12f, -108.02f, null);

    public static readonly HouseXform Scene14 = new(90, -28.14f, 12f, -102.3142f, "World/HouseGame Tamagotchi/House/");

    public static readonly HouseXform Scene16 = new(90, -28.29f, 12f, -79.01f, "World/Tamagotchi/HouseGameNormal Tamagotchi/HouseGame Tamagotchi/House/", HouseLayout.Normal);

    public Vector3 ToWorld(Vector3 l) => Angle == 90
        ? new Vector3(OX + l.z, OY + l.y, OZ - l.x)
        : new Vector3(OX - l.x, OY + l.y, OZ - l.z);

    public Vector3 ToLocal(Vector3 w) => Angle == 90
        ? new Vector3(OZ - w.z, w.y - OY, w.x - OX)
        : new Vector3(OX - w.x, w.y - OY, OZ - w.z);

    public Vector3 Dir(Vector3 n) => Angle == 90 ? new Vector3(n.z, n.y, -n.x) : new Vector3(-n.x, n.y, -n.z);

    public (Vector3 Min, Vector3 Max) Box(Vector3 lmin, Vector3 lmax) => Angle == 90
        ? (new Vector3(OX + lmin.z, OY + lmin.y, OZ - lmax.x), new Vector3(OX + lmax.z, OY + lmax.y, OZ - lmin.x))
        : (new Vector3(OX - lmax.x, OY + lmin.y, OZ - lmax.z), new Vector3(OX - lmin.x, OY + lmax.y, OZ - lmin.z));

    public string RoomOfHouse(Vector3 w) => Layout == HouseLayout.Normal ? HouseNormal.RoomOfHouse(ToLocal(w)) : HouseCommon.RoomOfHouse(ToLocal(w));

    private string DemoPrefix => Layout == HouseLayout.Normal ? HouseNormal.H : HouseCommon.H;

    public string Path(string demoPath)
    {
        string h = DemoPrefix;
        if (PathPrefix == null || demoPath == null || !demoPath.StartsWith(h, StringComparison.Ordinal)) return demoPath;
        return PathPrefix + demoPath.Substring(h.Length);
    }

    public DoorDef Door(DoorDef d) => new()
    {
        PathSuffix = d.PathSuffix,
        RoomA = d.RoomA,
        RoomB = d.RoomB,
        Center = ToWorld(d.Center),
        Normal = Dir(d.Normal),
        Approach = d.Approach,
    };

    public FurnitureDef Furniture(FurnitureDef d)
    {
        var c = new FurnitureDef
        {
            Id = d.Id,
            Room = d.Room,
            Path = Path(d.Path),
            Parts = d.Parts.Select(Path).ToArray(),
            Name = d.Name,
            Short = d.Short,
            Describe = d.Describe,
            NameRef = d.NameRef,
            ShortRef = d.ShortRef,
            DescribeRef = d.DescribeRef,
            YieldTo = d.YieldTo.ToArray(),
            NeedsSight = d.NeedsSight,
        };
        if (d.Min.HasValue && d.Max.HasValue)
        {
            var (mn, mx) = Box(d.Min.Value, d.Max.Value);
            c.Min = mn;
            c.Max = mx;
        }
        return c;
    }
}

internal enum HouseLayout { Common, Normal }
