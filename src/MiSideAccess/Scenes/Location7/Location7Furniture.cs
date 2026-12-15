#if FULL
using UnityEngine;

namespace MiSideAccess.Scenes.Location7;

internal static class Location7Furniture
{
    internal const string Table = "furn.location7";

    internal const string Hidden = "-";

    public static IReadOnlyList<(string Path, string Room)> Roots { get; } = new List<(string, string)>
    {
        ("@/Room Bedroom", "sypialnia"),
        ("@/Room Bathroom", "lazienka"),
        ("@/Room Hall", "salon"),
        ("@/Room NextFind", "telewizor"),
        ("@/Room Find", "korytarze"),
        ("@/Room OtherPerson", "dlugi"),
        ("@/Room ChibiPlayers", "kartony"),
        ("@/Room Ladder", "drabina"),
        ("@/Room Stolbs", "hala"),
        ("@/Room Stolbs/Decor", "hala"),
    };

    public static readonly IReadOnlyList<FurnitureDef> All = new List<FurnitureDef>
    {
        F("sypialnia", "lodowka", "Room Bedroom/Fridge", "Lodówka", "lodówka", "Wysoka turkusowa lodówka pod ścianą, nie na swoim miejscu; na niej talerz z czerwonym jabłkiem."),
        F("sypialnia", "kosz", "Room Bedroom/Kitchen BusketBox", "Skrzynka", "skrzynka", "Niebieska plastikowa skrzynka przy drzwiach; w środku beżowy worek."),
        F("sypialnia", "taboret", "Room Bedroom/Kitchen Stool 2", "Taboret", "taboret", "Drewniany taboret; stoi na nim roślina w doniczce."),
        F("sypialnia", "lustro", "Room Bedroom/Bedroom Mirror", "Lustro", "lustro", "Wysokie lustro w ramie, oparte o ścianę."),
        F("sypialnia", "krzeslo_obrotowe", "Room Bedroom/ChairPC", "Krzesło obrotowe", "krzesło obrotowe", "Różowe krzesło obrotowe na kółkach, na beżowym dywaniku; biurka przy nim nie ma."),
        F("sypialnia", "krzeslo", "Room Bedroom/BedroomChair", "Fotel", "fotel", "Różowy fotel na drewnianych nóżkach."),
        F("sypialnia", "szafka", "Room Bedroom/BedroomCornerTumb", "Szafka w rogu", "szafka", "Niska szafka w rogu."),
        F("sypialnia", "lampa", "Room Bedroom/BedroomFloorLamp 1", "Lampa", "lampa", "Lampa pod sufitem."),
        F(Hidden, "drzwi_sypialnia", "Room Bedroom/BasementDoorFrame", "Drzwi", "drzwi", "Drzwi w ścianie."),

        F("lazienka", "kanapa", "Room Bathroom/Sofa", "Kanapa", "kanapa", "Kanapa, zupełnie nie na swoim miejscu w łazience."),
        F("lazienka", "naroznik", "Room Bathroom/CornerSofa", "Narożna kanapa", "narożna kanapa", "Stoi w łazience."),
        F("lazienka", "fotel", "Room Bathroom/SofaChair", "Fotel", "fotel", "Miękki fotel."),
        F("lazienka", "sedes", "Room Bathroom/Toilet 1", "Sedes", "sedes", "Sedes pod ścianą."),
        F("lazienka", "roslina", "Room Bathroom/RoomPlant 1", "Roślina", "roślina", "Roślina w doniczce."),

        F("salon", "lampy", "Room Hall/BigLamp", "Lampy stojące", "lampy stojące", "Gąszcz wysokich lamp stojących przy ścianie z oknem; na podłodze między nimi małe lampki. Wąskie przejście jest tylko na wysokości okna.",
            parts: new[] { "Room Hall/BigLamp 1", "Room Hall/BigLamp 2", "Room Hall/BigLamp 3", "Room Hall/BigLamp 4", "Room Hall/BigLamp 5", "Room Hall/BigLamp 6", "Room Hall/BigLamp 7", "Room Hall/LittleCover" },
            min: new Vector3(3.68f, 0f, 1.41f), max: new Vector3(5.30f, 1.83f, 4.44f)),
        F("salon", "szafka_buty", "Room Hall/HallwayTumb", "Szafka na buty", "szafka na buty", "Wąska szafka na buty."),
        F("salon", "szafka_kwiatek", "Room Hall/LivingRoomPlantTumb1", "Okrągły stolik", "okrągły stolik", "Mały i niski."),
        F("salon", "stolik", "Room Hall/LivingTable", "Stolik kawowy", "stolik", "Niski stolik kawowy."),
        F("salon", "stojak", "Room Hall/UmbrellaBucket", "Stojak na parasole", "stojak na parasole", "Stojak na parasole przy lampach."),
        F("salon", "koszyk", "Room Hall/BedroomBasket", "Kosz", "kosz", "Biały, okrągły, z pokrywą; stoi na podłodze."),
        F("salon", "szafka", "Room Hall/LivingRoomTumb", "Szafka", "szafka", "Niska szafka przy drzwiach."),
        F("salon", "lampa", "Room Hall/RoomFloorLamp", "Lampa pod sufitem", "lampa", "Wiatrak pod sufitem, z lampą."),

        F("telewizor", "telewizor", "Room NextFind/TV", "Telewizor", "telewizor", "Płaski telewizor z ciemnym ekranem."),
        F("telewizor", "siedzisko", "Room NextFind/Bedroom BedSeat", "Ławka", "ławka", "Niska, miękka ławka przed telewizorem.", parts: new[] { "Room NextFind/Bedroom Carpet" }),
        F("telewizor", "beczka", "Room NextFind/Barrel", "Beczka", "beczka", "Metalowa beczka."),
        F("telewizor", "karton", "Room NextFind/CardboardBox1 7", "Karton", "karton", "Kartonowe pudło na podłodze."),
        F("telewizor", "lampa_foto", "Room NextFind/Softbox 3", "Lampa fotograficzna", "lampa fotograficzna", "Lampa fotograficzna na statywie."),
        F("telewizor", "kanistry", "Room NextFind/Canister 2", "Kanistry", "kanistry", "Cztery niebieskie kanistry w rzędzie pod ścianą.",
            parts: new[] { "Room NextFind/Canister 2 (1)", "Room NextFind/Canister 2 (2)", "Room NextFind/Canister 2 (3)" },
            min: new Vector3(-1.01f, 0.98f, 4.26f), max: new Vector3(2.57f, 1.59f, 4.97f)),
        F("telewizor", "roslina", "Room NextFind/BigPlant 1 (1)", "Duża roślina", "roślina", "Wysokie, smukłe drzewko w szarej donicy."),
        F("telewizor", "kosz", "Room NextFind/Bedroom TrashBucket", "Kosz na śmieci", "kosz", "Mały różowy kosz na śmieci przy komodzie."),
        F("telewizor", "komoda", "Room NextFind/LivingRoomBigTumb", "Komoda z lampką", "komoda", "Drewniana komoda przy drzwiach, na niej lampka z różowym kloszem; nad nią, na półce, gaśnica.",
            parts: new[] { "Room NextFind/Bedroom TumbLamp 2" }),

        F("korytarze", "szafka_poduszka", "Room Find/CornerTumb", "Szafka z poduszką", "szafka z poduszką", "Niska szafka w rogu; leży na niej poduszka."),
        F(Hidden, "schody_1", "Room Find/Ladder 1", "Schody", "schody", "Schody."),
        F(Hidden, "schody_2", "Room Find/Ladder 2", "Schody", "schody", "Schody."),
        F(Hidden, "schody_3", "Room Find/Ladder 3", "Schody", "schody", "Schody."),
        F(Hidden, "schody_4", "Room Find/Ladder 4", "Schody", "schody", "Schody."),

        F("dlugi", "szafa", "Room OtherPerson/Bedroom Wardrobe", "Szafa", "szafa", "Wysoka szafa pod ścianą bocznego korytarza."),
        F("dlugi", "szafki_nocne", "Room OtherPerson/TumbBedroom", "Wąskie szafki", "wąskie szafki", "Białe, z szufladami, obok szafy; na jednej stoi wiklinowe pudełko.", parts: new[] { "Room OtherPerson/TumbBedroom (1)", "Room OtherPerson/Box 2" },
            min: new Vector3(-11.45f, 1.0f, -27.10f), max: new Vector3(-8.79f, 2.01f, -26.30f)),
        F("dlugi", "szafka_okno", "Room OtherPerson/Kitchen TumbWindow", "Drewniana szafka", "drewniana szafka", "Pod ścianą; na niej dwa pady do gier i pojemnik z ołówkami."),
        F("dlugi", "koszyk", "Room OtherPerson/BedroomBasket", "Kosz", "kosz", "Biały, okrągły, z pokrywą; stoi na podłodze."),
        F("dlugi", "roze", "Room OtherPerson/Roses", "Róże", "róże", "Róże w wazonie na podłodze.", parts: new[] { "Room OtherPerson/Box 2 (1)" }),
        F("dlugi", "lawka", "Room OtherPerson/LivingRoomSeatTumb", "Siedzisko", "siedzisko", "Niskie, miękkie siedzisko pod ścianą."),
        F("dlugi", "wiadro", "Room OtherPerson/Bucket", "Wiadro", "wiadro", "Wiadro na podłodze."),
        F("dlugi", "kartony", "Room OtherPerson/CardboardBox2", "Kartony", "kartony", "Kilka kartonów, jeden na drugim.",
            parts: new[] { "Room OtherPerson/CardboardBox2 (1)", "Room OtherPerson/CardboardBox2 (2)" },
            min: new Vector3(-16.88f, 1.0f, -25.33f), max: new Vector3(-14.51f, 2.38f, -24.53f)),
        F("dlugi", "roslina", "Room OtherPerson/Plant 4", "Roślina", "roślina", "Roślina w doniczce."),
        F("dlugi", "lampa", "Room OtherPerson/Lamp", "Lampa pod sufitem", "lampa", "Lampa pod sufitem."),
        F(Hidden, "czlowiek", "Room OtherPerson/LimpingPerson", "Człowiek", "człowiek", "Człowiek."),

        F("kartony", "szafka", "Room ChibiPlayers/HallwayTumb", "Szafka w rogu", "szafka", "Wąska szafka w rogu pomieszczenia."),
        F("kartony", "stos_sciana", "Room ChibiPlayers/Box 2", "Stos kartonów pod ścianą", "stos kartonów pod ścianą", "Kartony ustawione jeden na drugim pod ścianą.",
            parts: new[] { "Room ChibiPlayers/Box 3", "Room ChibiPlayers/Box 5", "Room ChibiPlayers/Box 6", "Room ChibiPlayers/Box 8", "Room ChibiPlayers/Box 9", "Room ChibiPlayers/Box 10", "Room ChibiPlayers/Box 11", "Room ChibiPlayers/Box 12" },
            min: new Vector3(-16.54f, 0.99f, -35.69f), max: new Vector3(-14.97f, 1.63f, -32.57f)),
        F("kartony", "stos_srodek", "Room ChibiPlayers/Box 17", "Stos kartonów na środku", "stos kartonów na środku", "Kartony ustawione na środku pomieszczenia.",
            parts: new[] { "Room ChibiPlayers/Box 18", "Room ChibiPlayers/Box 19", "Room ChibiPlayers/Box 20", "Room ChibiPlayers/Box 21" },
            min: new Vector3(-11.60f, 1.0f, -33.18f), max: new Vector3(-10.19f, 2.21f, -31.48f)),
        F("kartony", "skrzynki", "Room ChibiPlayers/WoodBox 1", "Kartony i skrzynki", "kartony i skrzynki", "Kartony i drewniane skrzynki pod ścianą przy drzwiach.",
            parts: new[] { "Room ChibiPlayers/WoodBox 2", "Room ChibiPlayers/WoodBox 6", "Room ChibiPlayers/WoodenBox1 3", "Room ChibiPlayers/Box 16", "Room ChibiPlayers/Box 22", "Room ChibiPlayers/Box 23" },
            min: new Vector3(-12.30f, 1.0f, -29.11f), max: new Vector3(-8.77f, 2.16f, -28.36f)),
        F("kartony", "kartony_drzwiczki", "Room ChibiPlayers/Box 24", "Kartony przy ścianie", "kartony przy ścianie", "Dwa kartony pod ścianą.",
            parts: new[] { "Room ChibiPlayers/Box 28" },
            min: new Vector3(-7.01f, 1.0f, -30.84f), max: new Vector3(-6.65f, 1.62f, -29.07f)),
        F("kartony", "lampa", "Room ChibiPlayers/BasementLongLamp 1", "Lampa pod sufitem", "lampa", "Podłużna lampa pod sufitem."),
        F(Hidden, "pudlo", "Room ChibiPlayers/AnimationPlayer BoxChibi", "Pudło", "pudło", "Pudło."),
        F(Hidden, "drzwiczki_plyta", "Room ChibiPlayers/PlaceFor ChibiPlayers", "Drzwiczki", "drzwiczki", "Drzwiczki."),

        F("drabina", "fotel", "Room Ladder/SofaChair 1", "Fotel", "fotel", "Miękki fotel."),
        F("drabina", "fotel_2", "Room Ladder/SofaChair 3", "Drugi fotel", "fotel", "Miękki fotel."),
        F("drabina", "taborety", "Room Ladder/Kitchen Stool 1", "Taborety", "taborety", "Kilka taboretów w rzędzie pod ścianą z drabiną.",
            parts: new[] { "Room Ladder/Kitchen Stool 2", "Room Ladder/Kitchen Stool 3", "Room Ladder/Kitchen Stool 4", "Room Ladder/Kitchen Stool 5" },
            min: new Vector3(-5.13f, 1.0f, 10.73f), max: new Vector3(-4.58f, 1.71f, 13.91f)),
        F("drabina", "lampa", "Room Ladder/RoomFloorLamp", "Lampa pod sufitem", "lampa", "Lampa pod sufitem."),
        F(Hidden, "drzwi_drabina", "Room Ladder/DoorPhysic Exit", "Drzwi", "drzwi", "Drzwi."),

        F("hala", "szafka", "Room Stolbs/Decor/Tumb", "Szafka", "szafka", "Szafka pod ścianą."),
        F("hala", "fotel", "Room Stolbs/Decor/LivingRoomBook Chair", "Niski stołek", "niski stołek", "Drewniany; stoi na nim roślina w doniczce."),
        F("hala", "roslina", "Room Stolbs/Decor/BigPlant 1", "Duża roślina", "roślina", "Duża roślina w donicy."),
        F("hala", "podnozki", "Room Stolbs/Decor/SofaOttoman 1", "Pufy", "pufy", "Dwie miękkie pufy.", parts: new[] { "Room Stolbs/Decor/SofaOttoman 2" },
            min: new Vector3(-12.56f, 0.14f, 9.10f), max: new Vector3(-10.88f, 0.57f, 9.95f)),
        F("hala", "karton", "Room Stolbs/Decor/CardboardBox", "Karton", "karton", "Kartonowe pudło."),
        F("hala", "narzedzia", "Room Stolbs/Decor/ToolCase", "Skrzynka z narzędziami", "skrzynka z narzędziami", "Skrzynka z narzędziami na podłodze."),
        F("hala", "skrzynki", "Room Stolbs/Decor/WoodenBox 1", "Drewniane skrzynki", "skrzynki", "Kilka drewnianych skrzynek.",
            parts: new[] { "Room Stolbs/Decor/WoodenBox 2", "Room Stolbs/Decor/WoodenBoxL 1" },
            min: new Vector3(-6.88f, 1.0f, 9.08f), max: new Vector3(-5.62f, 1.80f, 10.25f)),
        F("hala", "monitory", "Room Stolbs/Decor/MonitorsBatteries 1", "Monitory i baterie", "monitory", "Stare monitory i baterie na podłodze.", parts: new[] { "Room Stolbs/Decor/MonitorsBatteries 2" }),
        F(Hidden, "schody_hala", "Room Stolbs/Ladder", "Schody", "schody", "Schody."),
        F(Hidden, "dekoracje", "Room Stolbs/Decor", "Wystrój", "wystrój", "Wystrój."),
    };

    private static FurnitureDef F(string room, string id, string path, string name, string shortName, string describe,
        string[] parts = null, Vector3? min = null, Vector3? max = null, bool sight = false, string[] yield = null) => new FurnitureDef
    {
        Id = room + "." + id,
        Room = room,
        Path = "@/" + path,
        Parts = (parts ?? Array.Empty<string>()).Select(p => "@/" + p).ToArray(),
        Name = name,
        Short = shortName,
        Describe = describe,
        Min = min,
        Max = max,
        NeedsSight = sight,
        YieldTo = yield ?? Array.Empty<string>(),
    }.Texts(Table);
}
#endif
