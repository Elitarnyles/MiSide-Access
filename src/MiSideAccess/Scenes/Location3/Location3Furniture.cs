using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location2;
using UnityEngine;

namespace MiSideAccess.Scenes.Location3;

internal static class Location3Furniture
{
    internal const string Table = "furn.location3";

    private const string H = HouseCommon.H;
    private const string T = H + "Toilet/";
    private const string M = H + "Main/";
    private const string K = H + "Kitchen/";
    private const string TB = HouseCommon.Table + "/";

    public const string VentsPath = T + "Bathroom Vents";
    public const string VentsMovedPath = H + "ToiletParent/Bathroom Vents";

    public static readonly IReadOnlyList<(string Path, string Room)> Roots = new List<(string, string)>
    {
        (HouseCommon.Toilet, "łazienka"),
        (HouseCommon.Bedroom, "sypialnia"),
        (HouseCommon.Main, "salon"),
        (HouseCommon.Kitchen, "kuchnia"),
        (HouseCommon.Table, "sypialnia"),
    };

    public static readonly IReadOnlyList<FurnitureDef> All = Build();

    private static FurnitureDef Copy(FurnitureDef d) => new()
    {
        Id = d.Id,
        Room = d.Room,
        Path = d.Path,
        Parts = d.Parts.ToArray(),
        Name = d.Name,
        Short = d.Short,
        Describe = d.Describe,
        NameRef = d.NameRef,
        ShortRef = d.ShortRef,
        DescribeRef = d.DescribeRef,
        Min = d.Min,
        Max = d.Max,
        YieldTo = d.YieldTo.ToArray(),
        NeedsSight = d.NeedsSight,
    };

    private static FurnitureDef F(string id, string room, string path, string name, string shortName, string describe,
                                  string[] parts = null, float[] box = null)
    {
        var d = new FurnitureDef { Id = id, Room = room, Path = path, Name = name, Short = shortName, Describe = describe, Parts = parts ?? Array.Empty<string>() };
        if (box != null && box.Length == 6)
        {
            d.Min = new Vector3(box[0], box[1], box[2]);
            d.Max = new Vector3(box[3], box[4], box[5]);
        }
        return d;
    }

    private static List<FurnitureDef> Build()
    {
        const string L = "łazienka", S = "sypialnia", KU = "kuchnia";
        var list = Location2Furniture.All.Select(Copy).ToList();
        FurnitureDef Get(string id) => list.First(d => d.Id == id);
        void AddParts(string id, params string[] p) { var d = Get(id); d.Parts = d.Parts.Concat(p).ToArray(); }
        void RemoveParts(string id, params string[] p) { var d = Get(id); d.Parts = d.Parts.Where(x => !p.Contains(x)).ToArray(); }

        RemoveParts("lazienka.szafka", T + "BathDuck");
#if FULL
        RemoveParts("kuchnia.lodowka", K + "Fridge/DoorUpMesh");
#endif
        AddParts("lazienka.umywalka", T + "MirrorToilet");
        AddParts("lazienka.kratka", T + "ToiletVentsTonnel");
        AddParts("salon.szafka_dluga", M + "HallRoomPictures 4");
        Get("salon.szafka_dluga").Describe = "Niska, pod ścianą od kuchni, między drzwiami do kuchni a przedpokojem. Stoją na niej kwiatek i obrazek w ramce.";

        Get("salon.skrzynka").YieldTo = new[] { "Interactives/Interactive Electro" };
        Get("salon.regal").YieldTo = new[] { "Interactives/Interactive Books" };
        Get("kuchnia.telewizor").YieldTo = new[] { "Interactives/Interactive OldTV" };

        list.Add(F("lazienka.kaczka", L, T + "BathDuck 1", "Gumowa kaczka", "gumowa kaczka",
            "Mała, nisko, na dolnej półce szafki obok umywalki, przy plastikowej misce."));
        var ducks = F("lazienka.kaczki", L, T + "DuckSecret", "Gumowe kaczki w kabinie prysznicowej", "gumowe kaczki",
            "Kilka małych i jedna większa, na dnie kabiny prysznicowej.",
            null, new[] { -14.84f, 0.06f, -1.43f, -14.21f, 0.24f, -0.79f });
        ducks.NeedsSight = true;
        list.Add(ducks);
        var duck2 = F("kuchnia.kaczka", KU, K + "BathDuck 2", "Gumowa kaczka na szafkach", "gumowa kaczka",
            "Wysoko, na wiszących szafkach nad blatem przy kuchence.");
        duck2.NeedsSight = true;
        list.Add(duck2);
        list.Add(F("sypialnia.stol", S, TB + "Table", "Stół z urządzeniem", "stół z urządzeniem",
            "Długi, metalowy, pod ścianą naprzeciw łóżka, zastawiony czerwonym urządzeniem: skaner, mały ekran, gniazda baterii i kable.",
            new[] { "BataryServer", "BlockBatary 1", "BlockBatary 2", "BlockBatary 3", "BlockBatary 4", "GraphicCards", "PortativeMonitor",
                    "Scanner", "Table Decor", "Ventils", "WireButtonStart", "Wires", "Canvas mini", "Blowtorch", "Bolts", "Glue", "ScrewDriver", "Tape" }
                .Select(n => TB + n).ToArray()));
        list.Add(F("sypialnia.platforma", S, TB + "Portal", "Okrągła platforma przy stole", "okrągła platforma",
            "Różowa, płaska i okrągła, na podłodze obok stołu z urządzeniem, połączona z nim grubymi kablami. Da się na nią wejść.",
            null, new[] { -6.19f, 0f, 1.85f, -4.97f, 0.18f, 2.99f }));
        foreach (var d in list) d.Texts(Table);
        return list;
    }
}
