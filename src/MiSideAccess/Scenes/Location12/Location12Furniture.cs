#if FULL
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location3;

namespace MiSideAccess.Scenes.Location12;

internal static class Location12Furniture
{
    internal const string Table = "furn.location12";

    private const string M = Location12Profile.H + "Main/";
    private const string K = Location12Profile.H + "Kitchen/";
    private const string B = Location12Profile.H + "Bedroom/";

    public static readonly IReadOnlyList<FurnitureDef> All = Build();

    private static List<FurnitureDef> Build()
    {
        var list = Location3Furniture.All.Select(HouseXform.Scene14.Furniture).ToList();
        void Change(string id, string describe, params string[] missingParts)
        {
            var d = list.First(x => x.Id == id);
            d.Describe = describe;
            if (missingParts.Length > 0) d.Parts = d.Parts.Where(p => !missingParts.Contains(p)).ToArray();
        }
        Change("sypialnia.okno", "Z zasłonami, nad wezgłowiem łóżka. Na parapecie doniczka i mały wiatraczek.", B + "Teddy");
        Change("sypialnia.szafka_rog", "Niska, w rogu, niedaleko drzwi do łazienki. Na niej doniczka.", B + "Roses");
        Change("sypialnia.szafka_torby", "Na kółkach, z trzema półkami, pod ścianą obok szafki w rogu. Leżą na nim torebka i szkolny plecak.");
        Change("kuchnia.szafka_okno", "Niska, pod oknem, na niej wazon z różami. Obok karton i duża roślina w donicy.", K + "Teddy");
        Change("kuchnia.taboret_rog", "W rogu przy ścianie od salonu.", K + "Kitchen Shelves2", K + "Kitchen Books 2", K + "ShelvesPlant 1");
        Change("salon.stolik", "Niski, między kanapą a telewizorem. Leżą na nim dwa pady do gier.", M + "RemoteTV", M + "Books3");
        Change("salon.kanapa_kuchnia", "W fioletowo-czarnej szachownicy, z białym siedziskiem, między rogiem z oknem a drzwiami do kuchni.");
        Change("salon.pufa", "Miękka, pod oknem od strony sypialni, przy regale z książkami.");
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
