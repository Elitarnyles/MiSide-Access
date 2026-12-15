#if FULL
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location3;
using UnityEngine;

namespace MiSideAccess.Scenes.Location19;

internal static class Location19Furniture
{
    internal const string Table = "furn.location19";

    private const string H = HouseCommon.H;
    private const string M = H + "Main/";
    private const string K = H + "Kitchen/";
    private const string B = H + "Bedroom/";

    public const string BookTable = K + "(stół z książkami)";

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

    private static List<FurnitureDef> Build()
    {
        var list = Location3Furniture.All.Select(Copy).ToList();
        FurnitureDef Get(string id) => list.FirstOrDefault(d => d.Id == id);
        void AddParts(string id, params string[] p) { var d = Get(id); if (d != null) d.Parts = d.Parts.Concat(p).ToArray(); }
        foreach (var d in list) d.YieldTo = Array.Empty<string>();
        var regal = Get("salon.regal");
        if (regal != null) regal.YieldTo = new[] { "Interactive Book" };
        AddParts("kuchnia.telewizor", K + "KitchenTv");
        AddParts("sypialnia.biurko", B + "PC Monitor", B + "PC Mouse");
        list.Add(new FurnitureDef
        {
            Id = "salon.stojak",
            Room = "salon",
            Path = M + "KatanaSwordCase",
            Name = "Katana",
            Short = "katana",
            Describe = "W czarnej pochwie, na szafce przed telewizorem.",
        });
        list.Add(new FurnitureDef
        {
            Id = "kuchnia.stolik",
            Room = "kuchnia",
            Path = BookTable,
            Name = "Stół z książkami",
            Short = "stół z książkami",
            Describe = "Duży, nakryty różowym obrusem do samej podłogi. Leży na nim stos książek.",
        });
        var stolik = Get("salon.stolik");
        if (stolik != null) stolik.Describe = "Niski, między kanapą a telewizorem. Leżą na nim książki, stoi pojemnik na długopisy.";
        var rog = Get("sypialnia.szafka_rog");
        if (rog != null)
        {
            rog.Describe = "Niska, w rogu, niedaleko drzwi do łazienki. Na niej doniczka.";
            rog.Parts = rog.Parts.Where(p => p != B + "Roses").ToArray();
        }
        list.Add(new FurnitureDef
        {
            Id = "sypialnia.dluga_szafka",
            Room = "sypialnia",
            Path = B + "BedRoom LongTumb",
            Name = "Długa komoda",
            Short = "długa komoda",
            Describe = "Pod ścianą naprzeciw łóżka. Stoi na niej wazon z różami, nad nią półka z radiomagnetofonem i książkami, a wyżej zegar.",
            Parts = new[] { B + "Roses", B + "Bedroom Shelves 1", B + "Recorder", B + "Bedroom Books", B + "HallWallClocks" },
        });
        list.Add(new FurnitureDef
        {
            Id = "sypialnia.fotel",
            Room = "sypialnia",
            Path = B + "BedroomChair",
            Name = "Fotel z poduszką",
            Short = "fotel",
            Describe = "W rogu przy drzwiach do salonu, obok okrągłego stolika. Leży na nim poduszka.",
            Parts = new[] { B + "CozyPillows 2" },
        });
        foreach (var d in list) d.Texts(Table);
        return list;
    }
}
#endif
