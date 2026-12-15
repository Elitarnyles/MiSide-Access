using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.House;

internal static class HouseNormal
{
    public const string H = "House/HouseGameNormal Tamagotchi/HouseGame Tamagotchi/House/";
    public const string Toilet = H + "Toilet";
    public const string Bedroom = H + "Bedroom";
    public const string Main = H + "Main";
    public const string Kitchen = H + "Kitchen";
    public const string WallDoor = H + "Kitchen/KitchenWallDoor";
    public const string FrontDoor = H + "DoorExit";

    public const float ToiletMainX = -4.15f, MainEastX = 5.15f, BedroomKitchenZ = -0.8f;

    public static readonly Box3 WallDoorBox = new(new Vector3(5.30f, 0f, 3.80f), new Vector3(5.37f, 2.71f, 5.04f));

    public static string RoomOfHouse(Vector3 p)
    {
        if (p.x < ToiletMainX) return "łazienka";
        if (p.x < MainEastX) return "salon";
        return p.z < BedroomKitchenZ ? "sypialnia" : "kuchnia";
    }

    public static (DoorDef ToiletMain, DoorDef MainKitchen, DoorDef MainBedroom) CreateDoors()
    {
        var toiletMain = new DoorDef { PathSuffix = "DoorPhysic Bedroom-Toilet", RoomA = "łazienka", RoomB = "salon", Center = new Vector3(-4.149f, 0f, 0.748f), Normal = Vector3.right };
        var mainKitchen = new DoorDef { PathSuffix = "DoorPhysic Kitchen-Main", RoomA = "salon", RoomB = "kuchnia", Center = new Vector3(5.152f, 0f, 1.487f), Normal = Vector3.right };
        var mainBedroom = new DoorDef { PathSuffix = "DoorPhysic Main-Bedroom", RoomA = "salon", RoomB = "sypialnia", Center = new Vector3(5.152f, 0f, -2.645f), Normal = Vector3.right };
        return (toiletMain, mainKitchen, mainBedroom);
    }

    public static readonly IReadOnlyList<(string Path, string Room)> RoomRoots = new List<(string, string)>
    {
        (Toilet, "łazienka"),
        (Bedroom, "sypialnia"),
        (Main, "salon"),
        (Kitchen, "kuchnia"),
    };

    public static string RootOf(string room) => room switch
    {
        "łazienka" => Toilet,
        "salon" => Main,
        "sypialnia" => Bedroom,
        "kuchnia" => Kitchen,
        _ => null,
    };
}
