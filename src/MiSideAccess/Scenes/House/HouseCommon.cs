using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.House;

internal static class HouseCommon
{
    public const string H = "House/HouseGame Tamagotchi/House/";
    public const string Toilet = H + "Toilet";
    public const string Bedroom = H + "Bedroom";
    public const string Main = H + "Main";
    public const string Kitchen = H + "Kitchen";
    public const string WallDoor = H + "Kitchen/KitchenWallDoor";
    public const string Table = "House/Table MehMita";

    public const float ToiletBedroomX = -11.15f, BedroomMainX = -4.15f, MainKitchenX = 5.15f;

    public static readonly Box3 WallDoorBox = new(new Vector3(7.18f, 0f, 5.92f), new Vector3(8.42f, 2.71f, 6.0f));

    internal const string TextTable = "house";

    internal static readonly Dictionary<string, string> RoomForms = new(StringComparer.Ordinal)
    {
        ["salon"] = "salon|salonu|salonem",
        ["sypialnia"] = "sypialnia|sypialni|sypialnią",
        ["łazienka"] = "łazienka|łazienki|łazienką",
        ["kuchnia"] = "kuchnia|kuchni|kuchnią",
    };

    public static string RoomOfHouse(Vector3 p)
    {
        if (p.x < ToiletBedroomX) return "łazienka";
        if (p.x < BedroomMainX) return "sypialnia";
        if (p.x < MainKitchenX) return "salon";
        return "kuchnia";
    }

    public static RoomInfo Room(string key) => Forms(key, key != null ? Localization.Lang.Lookup(TextTable, key, RoomForms) : null);

    public static RoomInfo Forms(string key, string forms)
    {
        if (key == null || forms == null) return null;
        var f = forms.Split('|');
        return new RoomInfo { Key = key, Nominative = f[0], Genitive = f.Length > 1 ? f[1] : f[0], Instrumental = f.Length > 2 ? f[2] : f[0] };
    }

    public static (DoorDef MainBedroom, DoorDef BedroomToilet, DoorDef KitchenMain) CreateDoors()
    {
        var mainBedroom = new DoorDef { PathSuffix = "DoorPhysic Main-Bedroom", RoomA = "sypialnia", RoomB = "salon", Center = new Vector3(BedroomMainX + 0.002f, 0f, 0.6f), Normal = Vector3.right };
        var bedroomToilet = new DoorDef { PathSuffix = "DoorPhysic Bedroom-Toilet", RoomA = "łazienka", RoomB = "sypialnia", Center = new Vector3(ToiletBedroomX, 0f, 0.6f), Normal = Vector3.right };
        var kitchenMain = new DoorDef { PathSuffix = "DoorPhysic Kitchen-Main", RoomA = "salon", RoomB = "kuchnia", Center = new Vector3(MainKitchenX + 0.002f, 0f, 0.6f), Normal = Vector3.right };
        return (mainBedroom, bedroomToilet, kitchenMain);
    }

    public static readonly IReadOnlyList<(string Path, string Room)> RoomRoots = new List<(string, string)>
    {
        (Toilet, "łazienka"),
        (Bedroom, "sypialnia"),
        (Main, "salon"),
        (Kitchen, "kuchnia"),
    };
}
