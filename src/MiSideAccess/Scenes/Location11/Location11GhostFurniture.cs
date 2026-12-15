using UnityEngine;

namespace MiSideAccess.Scenes.Location11;

internal static class Location11GhostFurniture
{
    internal const string Table = "furn.location11ghost";

    private const string B = "Quest/Quest 3 Ghost/WorldRoom/Bedroom/";
    private const string R = "czarny";

    public static readonly IReadOnlyList<(string Path, string Room)> Roots = new List<(string, string)> { ("Quest/Quest 3 Ghost/WorldRoom/Bedroom", R) };

    public static readonly IReadOnlyList<FurnitureDef> All = Build();

    private static FurnitureDef F(string id, string path, string name, string shortName, string describe, params string[] parts) => new FurnitureDef
    {
        Id = id,
        Room = R,
        Path = B + path,
        Name = name,
        Short = shortName,
        Describe = describe,
        Parts = parts.Select(p => B + p).ToArray(),
    }.Texts(Table);

    private static List<FurnitureDef> Build() => new()
    {
        F("czarny.lozko", "Bed", "Łóżko", "łóżko", "Duże, podwójne, pod oknem, wzdłuż ściany po lewej od pierwszych drzwi; wezgłowiem do szafki nocnej.", "Bedroom BedSeat"),
        F("czarny.biurko", "Bedroom ComputerTable", "Biurko z komputerem", "biurko", "W rogu przy drugich drzwiach, po stronie łóżka: monitor z potłuczonym ekranem, klawiatura i lampka. Przed nim krzesło.", "ChairPC", "Bedroom TrashBucket", "Bedroom Cube Shelves 1"),
        F("czarny.szafa", "Bedroom Wardrobe", "Szafa", "szafa", "Wysoka, dwudrzwiowa, pod ścianą naprzeciw łóżka, w rogu przy drugich drzwiach."),
        F("czarny.lustro", "Bedroom Mirror", "Lustro stojące", "lustro", "Wysokie, przy ścianie z drugimi drzwiami, obok szafy. Szkło jest potłuczone."),
        F("czarny.toaletka", "Bedroom MUTable", "Toaletka z lusterkiem", "toaletka", "Pod ścianą z łóżkiem, przy pierwszych drzwiach; przed nią taboret. Lusterko jest potłuczone.", "Bedroom MUTableSeat", "MakeUpTableStaff"),
        F("czarny.szafka_nocna", "Bedroom Bedtumb", "Szafka nocna", "szafka nocna", "Przy łóżku, od strony toaletki."),
        F("czarny.komoda", "BedRoom LongTumb", "Długa komoda pod zegarem", "długa komoda", "Niska i długa, pod ścianą naprzeciw łóżka; nad nią wisi zegar.", "BedroomBoxes 2", "HallWallClocks"),
        F("czarny.szafka_drzwi", "TumbBedroom", "Wąska szafka przy drzwiach", "wąska szafka", "Przy ścianie z pierwszymi drzwiami, obok drzwi, z kilkoma szufladami."),
        F("czarny.szafka_rog", "BedroomCornerTumb", "Szafka w rogu", "szafka w rogu", "Niska, dwudrzwiowa, przy ścianie z drugimi drzwiami, obok drzwi. Na niej roślina w doniczce i trzy pudełka."),
        F("czarny.szafka_torby", "Bedroom TumbonRoll", "Wózek z torbami", "wózek z torbami", "Pod ścianą naprzeciw łóżka, między szafą a komodą."),
        F("czarny.stolik", "BedroomMiniTable", "Okrągły stolik", "okrągły stolik", "Mały, w rogu przy pierwszych drzwiach, po stronie szafy, obok fotela.", "Bedroom Cube Shelves 2"),
        F("czarny.krzeslo", "BedroomChair", "Fotel z poduszką", "fotel", "W rogu przy pierwszych drzwiach, obok okrągłego stolika."),
        F("czarny.kosz", "BedroomBasket", "Kosz przy toaletce", "kosz", "Wysoki, na podłodze przy ścianie z pierwszymi drzwiami.", "BedroomBoxes 1"),
    };
}
