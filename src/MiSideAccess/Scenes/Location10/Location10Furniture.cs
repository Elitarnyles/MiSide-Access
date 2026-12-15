#if FULL
namespace MiSideAccess.Scenes.Location10;

internal static class Location10Furniture
{
    internal const string Table = "furn.location10";

    private const string S1 = "World/Room 1/Main 1/";
    private const string S2 = "World/Room 2.5/Main 3/";
    private const string S3 = "World/Room 3/Main 3/";
    private const string B2 = "World/Room 2/Bedroom 2/";
    private const string B4 = "World/Room 4/Bedroom 4/";
    private const string A = "World/Room GameAutomate/Room/";

    public static readonly List<(string Path, string Room)> Roots = new()
    {
        (S1.TrimEnd('/'), "salon1"),
        (B2.TrimEnd('/'), "sypialnia2"),
        (S2.TrimEnd('/'), "salon2"),
        (S3.TrimEnd('/'), "salon2"),
        (B4.TrimEnd('/'), "sypialnia4"),
    };

    public static readonly List<FurnitureDef> All = Build();

    private static List<FurnitureDef> Build()
    {
        var list = new List<FurnitureDef>();
        foreach (var (root, tag) in new[] { (S1, "s1"), (S2, "s2"), (S3, "s3") })
        {
            string room = tag == "s1" ? "salon1" : "salon2";
            list.Add(D(tag, room, "kanapa", root + "Sofa", "Kanapa", "kanapa", "Kanapa na środku salonu, przodem do telewizora.", root + "SofaTumb 1", root + "SofaTumb 2"));
            list.Add(D(tag, room, "narozna", root + "CornerSofa", "Narożna kanapa", "narożna kanapa", "Narożna kanapa w rogu, obok pufa.", root + "SofaOttoman"));
            list.Add(D(tag, room, "stolik", root + "LivingTable", "Stolik kawowy", "stolik kawowy", "Niski stolik przed kanapą; leżą na nim książki.", root + "Books2", root + "Books3"));
            list.Add(D(tag, room, "telewizor", root + "TVTumb", "Telewizor na szafce", "telewizor", "Telewizor na niskiej szafce pod ścianą.", root + "TV"));
            list.Add(D(tag, room, "regal", root + "LivingRoomBookScaff", "Regał z książkami", "regał", "Regał z książkami w rogu, obok niski stołek.", root + "Books4", root + "LivingRoomBook Chair"));
            list.Add(D(tag, room, "fotel", root + "SofaChair", "Fotel", "fotel", "Miękki fotel, obok stojąca lampa.", root + "BigLamp"));
            list.Add(D(tag, room, "szafki", root + "HallwayTumb", "Szafki w przedpokoju", "szafki", "Szafki przy wejściu, wieszak z ubraniami i stojak na parasole.", root + "ScarfEnterMain", root + "UmbrellaBucket", root + "HangingClothes", root + "MiniShelvesStairs", root + "Books6"));
            list.Add(D(tag, room, "komoda", root + "LivingRoomBigTumb", "Duża komoda", "komoda", "Duża komoda pod ścianą."));
            list.Add(D(tag, room, "szafka_rog", root + "CornerTumb", "Szafka w rogu", "szafka", "Szafka w rogu, obok druga.", root + "LivingRoomTumb", root + "Books5"));
            list.Add(D(tag, room, "roslina", root + "LivingRoomPlantTumb1", "Rośliny", "rośliny", "Rośliny w doniczkach.", root + "Plant 6"));
        }
        list.Add(D("b2", "sypialnia2", "lozko", B2 + "Bed", "Łóżko", "łóżko", "Duże łóżko pod ścianą, obok szafka nocna.", B2 + "Bedroom Bedtumb", B2 + "Bedroom BedSeat"));
        list.Add(D("b2", "sypialnia2", "biurko", B2 + "Bedroom ComputerTable", "Biurko z komputerem", "biurko", "Biurko z komputerem i krzesło.", B2 + "PC Monitor", B2 + "ChairPC"));
        list.Add(D("b2", "sypialnia2", "szafa", B2 + "Bedroom Wardrobe", "Szafa", "szafa", "Szafa na ubrania, obok lustro.", B2 + "Bedroom Mirror"));
        list.Add(D("b2", "sypialnia2", "toaletka", B2 + "Bedroom MUTable", "Toaletka", "toaletka", "Toaletka z lustrem i taboretem.", B2 + "Bedroom MUTable Mirror", B2 + "Bedroom MUTableSeat", B2 + "MakeUpTableStaff"));
        list.Add(D("b2", "sypialnia2", "komoda", B2 + "BedRoom LongTumb", "Długa komoda", "długa komoda", "Pod ścianą."));
        list.Add(D("b4", "sypialnia4", "lozko", B4 + "Bed", "Łóżko", "łóżko", "Duże łóżko, obok szafka nocna.", B4 + "Bedroom Bedtumb"));
        list.Add(D("b4", "sypialnia4", "szafa", B4 + "Bedroom Wardrobe", "Szafa", "szafa", "Szafa na ubrania, obok lustro.", B4 + "Bedroom Mirror"));
        list.Add(D("b4", "sypialnia4", "toaletka", B4 + "Bedroom MUTable", "Toaletka", "toaletka", "Toaletka z lustrem.", B4 + "Bedroom MUTable Mirror", B4 + "MakeUpTableStaff"));
        list.Add(D("b4", "sypialnia4", "komoda", B4 + "BedRoom LongTumb", "Długa komoda", "długa komoda", "Pod ścianą."));
        list.Add(D("a", "automat", "kartony", A + "CardboardBox2 6", "Kartony", "kartony", "Dwa kartony przy automacie.", A + "CardboardBox2 7"));
        list.Add(D("a", "automat", "drabina", A + "Stepladder", "Drabina i skrzynie", "drabina", "Drabina i drewniane skrzynie w kącie.", A + "WoodenBox2 4", A + "WoodenBox3 6"));
        return list;
    }

    private static FurnitureDef D(string tag, string room, string id, string path, string name, string shortName, string describe, params string[] parts) => new FurnitureDef
    {
        Id = room + "." + tag + "." + id,
        Room = room,
        Path = path,
        Parts = parts,
        Name = name,
        Short = shortName,
        Describe = describe,
    }.Texts(Table);
}
#endif
