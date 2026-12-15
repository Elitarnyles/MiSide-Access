#if FULL
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location3;

namespace MiSideAccess.Scenes.Location17;

internal static class Location17Furniture
{
    internal const string Table = "furn.location17";

    private const string M = HouseCommon.H + "Main/";
    private const string K = HouseCommon.H + "Kitchen/";
    private const string B = HouseCommon.H + "Bedroom/";

    public static readonly IReadOnlyList<FurnitureDef> All = Build();

    private static List<FurnitureDef> Build()
    {
        var list = Location3Furniture.All.Select(HouseXform.Scene19.Furniture).ToList();
        void Change(string id, string describe, string missingPart)
        {
            var d = list.First(x => x.Id == id);
            d.Describe = describe;
            d.Parts = d.Parts.Where(p => p != missingPart).ToArray();
        }
        Change("kuchnia.kuchenka", "Z piekarnikiem, w rogu przy ścianie od salonu, nad nią okap.", K + "Kitchen Teapot");
        Change("sypialnia.szafka_rog", "Niska, w rogu, niedaleko drzwi do łazienki. Na niej doniczka.", B + "Roses");
        Change("salon.szafka_dluga", "Niska, pod ścianą od kuchni, między drzwiami do kuchni a przedpokojem. Stoi na niej kwiatek.", M + "HallRoomPictures 4");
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
