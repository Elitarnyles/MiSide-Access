#if FULL
using UnityEngine;

namespace MiSideAccess.Scenes.RealRoom;

internal static class RoomFurniture
{
    internal const string Table = "furn.realroom";

    public const string Room = "pokój";

    public static readonly IReadOnlyList<(string Path, string Room)> Roots = new List<(string, string)>
    {
        ("~/World/RealRoom Furniture", Room),
    };

    public static readonly IReadOnlyList<FurnitureDef> All = Build();

    private static FurnitureDef F(string id, string path, string name, string shortName, string describe, string[] parts, float[] box = null)
    {
        var d = new FurnitureDef
        {
            Id = id,
            Room = Room,
            Path = path,
            Name = name,
            Short = shortName,
            Describe = describe,
            Parts = parts ?? Array.Empty<string>(),
        };
        if (box != null && box.Length == 6)
        {
            d.Min = new Vector3(box[0], box[1], box[2]);
            d.Max = new Vector3(box[3], box[4], box[5]);
        }
        return d.Texts(Table);
    }

    private static List<FurnitureDef> Build() => new()
    {
            F("pokoj.lozko", "~/World/RealRoom Furniture/PlayerBed", "Łóżko", "łóżko",
              "Pojedyncze, pod oknem w ścianie naprzeciw drzwi. W wezgłowiu od strony biurka półeczka: kubek, okulary, zegarek, listki tabletek. Pod łóżkiem pudełka i ubranie, obok na podłodze butelki i puszka.",
              new string[] { "~/World/RealRoom Furniture/CoffeeCup", "~/World/RealRoom Furniture/HandClock", "~/World/RealRoom Furniture/PlanePills1", "~/World/RealRoom Furniture/PlanePills2", "~/World/RealRoom Furniture/RoomBox1 1", "~/World/RealRoom Furniture/RoomBox1 2", "~/World/RealRoom Furniture/RoomBox2 2", "~/World/RealRoom Furniture/Cloth 1", "~/World/RealRoom Furniture/PlasticBottle1 2", "~/World/RealRoom Furniture/PlasticBottle2", "~/World/RealRoom Furniture/SodaBottle 3", "~/World/RealRoom Furniture/TrashPaperPiece 2" }),
            F("pokoj.biurko", "~/World/RealRoom Furniture/PCTable", "Biurko z komputerem", "biurko z komputerem",
              "W prawym rogu naprzeciw drzwi. Na blacie monitor, słuchawki, lampka, kubek z długopisami, czasopisma i kubki po zupkach instant. Nad nim klimatyzator.",
              new string[] { "~/World/RealRoom Furniture/PCTableMat", "~/World/RealRoom Furniture/PCMonitor", "~/World/RealRoom Furniture/PCBox", "~/World/RealRoom Furniture/PCHeadphones", "~/World/RealRoom Furniture/Magazines 1", "~/World/RealRoom Furniture/PenBucket", "~/World/RealRoom Furniture/Pills1", "~/World/RealRoom Furniture/Pills2", "~/World/RealRoom Furniture/RamenBusket 2", "~/World/RealRoom Furniture/RamenBusket 3", "~/World/RealRoom Furniture/Stickers", "~/World/RealRoom Furniture/TableLamp", "~/World/RealRoom Furniture/Napkins", "~/World/RealRoom Furniture/Socket 3", "~/World/RealRoom Furniture/Conder" }),
            F("pokoj.krzeslo", "~/World/RealRoom Furniture/ChairPC", "Krzesło przy biurku", "krzesło",
              "Obrotowe, odsunięte od biurka w stronę środka pokoju.",
              new string[] {  }),
            F("pokoj.polka_biurko", "~/World/RealRoom Furniture/Shelf 1", "Półka nad biurkiem", "półka nad biurkiem",
              "Na ścianie nad biurkiem. Stoją na niej książki z globusem, zdjęcie dwóch osób w ramce, budzik cyfrowy i segregator.",
              new string[] { "~/World/RealRoom Furniture/DigitalClock", "~/World/RealRoom Furniture/DocFolder2 1", "~/World/RealRoom Furniture/Globus" },
              box: new[] { -3.676f, 1.593f, -5.000f, -2.716f, 1.993f, -4.722f }),
            F("pokoj.tablica", "~/World/RealRoom Furniture/StickerDeck", "Tablica z karteczkami nad biurkiem", "tablica z karteczkami",
              "Na ścianie nad biurkiem, obok półki. Przypięte karteczki, zdjęcia, wykresy i mapa świata.",
              new string[] {  },
              box: new[] { -2.560f, 1.289f, -4.999f, -1.601f, 2.063f, -4.954f }),
            F("pokoj.szafa", "~/World/RealRoom Furniture/Wardrobe", "Szafa", "szafa",
              "Wysoka, przy ścianie z drzwiami, po prawej od wejścia. Na górze kartony i pudełka.",
              new string[] { "~/World/RealRoom Furniture/CardboardBox 3", "~/World/RealRoom Furniture/RoomBox1 3", "~/World/RealRoom Furniture/StaffBox 3" }),
            F("pokoj.komoda", "~/World/RealRoom Furniture/Tumb 1", "Komoda przy drzwiach", "komoda przy drzwiach",
              "Tuż po prawej od drzwi. Na niej lampka, grzebień i czasopisma. Nad nią lustro, obok włącznik światła, pod nią buty.",
              new string[] { "~/World/RealRoom Furniture/TumbLamp", "~/World/RealRoom Furniture/HairBrush", "~/World/RealRoom Furniture/Magazines 3", "~/World/RealRoom Furniture/Switcher", "~/World/RealRoom Furniture/Shoes" }),
            F("pokoj.lustro", "~/World/RealRoom Furniture/Mirror", "Lustro nad komodą", "lustro",
              "Prostokątne, na ścianie z drzwiami, nad komodą. Odbija pokój i ciebie.",
              new string[] {  },
              box: new[] { -0.848f, 1.423f, -0.016f, -0.355f, 2.057f, 0.002f }),
            F("pokoj.regal", "~/World/RealRoom Furniture/Shelves", "Regał z radiomagnetofonem", "regał z radiomagnetofonem",
              "W rogu przy ścianie z drzwiami, obok szafy. Na półkach radiomagnetofon, konsola do gier, głośnik, model samolotu, segregatory i kaktus.",
              new string[] { "~/World/RealRoom Furniture/TapePlayer", "~/World/RealRoom Furniture/GameConcole", "~/World/RealRoom Furniture/Loudspeaker ", "~/World/RealRoom Furniture/PenCup", "~/World/RealRoom Furniture/Pills3", "~/World/RealRoom Furniture/Scissors", "~/World/RealRoom Furniture/RoomBox2 1", "~/World/RealRoom Furniture/Magazines 2", "~/World/RealRoom Furniture/DocFolder1 5", "~/World/RealRoom Furniture/DocFolder1 6", "~/World/RealRoom Furniture/DocFolder1 7", "~/World/RealRoom Furniture/DocFolder2 2", "~/World/RealRoom Furniture/Cactus" }),
            F("pokoj.szafka_niska", "~/World/RealRoom Furniture/ShelfTumb", "Niska szafka z segregatorami", "niska szafka",
              "Pod ścianą z oknem, przy rogu z regałem. Stoi na niej wazon z gałązką i rząd książek, w środku segregatory i pudełka z płytami. Wyżej, na półce, portret w ramie.",
              new string[] { "~/World/RealRoom Furniture/DocFolder1 1", "~/World/RealRoom Furniture/DocFolder1 2", "~/World/RealRoom Furniture/DocFolder1 3", "~/World/RealRoom Furniture/DocFolder1 4", "~/World/RealRoom Furniture/ConsoleDisks", "~/World/RealRoom Furniture/Plant 2", "~/World/RealRoom Furniture/Shelf 2", "~/World/RealRoom Furniture/Picture 1" }),
            F("pokoj.wentylator", "~/World/RealRoom Furniture/RoomFan", "Wentylator stojący", "wentylator",
              "Na podłodze pod ścianą z oknem, obok niskiej szafki.",
              new string[] {  }),
            F("pokoj.okno_bok", "~/World/RealRoom Furniture/Window 1", "Okno w ścianie po prawej", "okno po prawej",
              "Z zasłonami, w ścianie po prawej od wejścia. Pod nim kaloryfer, na parapecie pudełka i butelka.",
              new string[] { "~/World/RealRoom Furniture/Curtain 2", "~/World/RealRoom Furniture/Tube", "~/World/RealRoom Furniture/RoomBox1 4", "~/World/RealRoom Furniture/StaffBox 2", "~/World/RealRoom Furniture/PlasticBottle1 1" },
              box: new[] { -4.413f, 0.979f, -3.385f, -3.983f, 2.657f, -1.614f }),
            F("pokoj.okno_lozko", "~/World/RealRoom Furniture/Window 2", "Okno nad łóżkiem", "okno nad łóżkiem",
              "Z zasłonami, w ścianie naprzeciw drzwi, nad łóżkiem.",
              new string[] { "~/World/RealRoom Furniture/Curtain 1" },
              box: new[] { -0.966f, 0.979f, -5.413f, 0.027f, 2.657f, -4.983f }),
            F("pokoj.szafka_wysoka", "~/World/RealRoom Furniture/Tumb 2", "Wysoka szafka w rogu", "wysoka szafka",
              "W lewym rogu naprzeciw drzwi, obok łóżka. Na niej roślina, żelazko, torba i ubranie, nad nią obrazek.",
              new string[] { "~/World/RealRoom Furniture/Plant 1", "~/World/RealRoom Furniture/Iron", "~/World/RealRoom Furniture/Bag", "~/World/RealRoom Furniture/Cloth 2", "~/World/RealRoom Furniture/Picture 4" }),
            F("pokoj.taboret", "~/World/RealRoom Furniture/Stool", "Taboret z pudełkiem", "taboret",
              "Przy łóżku, od strony wysokiej szafki. Stoi na nim pudełko.",
              new string[] { "~/World/RealRoom Furniture/RoomBox1 5" }),
            F("pokoj.worek", "~/World/RealRoom Furniture/ClothBag", "Kosz z praniem", "kosz z praniem",
              "Pod ścianą po lewej od wejścia, w głębi pokoju.",
              new string[] {  }),
            F("pokoj.zegar", "~/World/RealRoom Furniture/Clocks", "Zegar ścienny i kalendarz", "zegar i kalendarz",
              "Na ścianie po lewej od wejścia, w głębi: kwadratowy zegar, pod nim kalendarz.",
              new string[] { "~/World/RealRoom Furniture/Calendar" },
              box: new[] { 1.967f, 2.030f, -3.987f, 2.000f, 2.379f, -3.638f }),
            F("pokoj.szafa_wneka", "~/World/RealRoom Furniture/ScarfEnterMain", "Wąska szafa w ścianie", "szafa w ścianie",
              "Wnękowa, w ścianie po lewej od wejścia, w połowie głębokości pokoju. Na jej białych drzwiach żaluzjowych wisi na wieszaku bluza.",
              new string[] { "~/World/RealRoom Furniture/ClothHook" }),
            F("pokoj.ubrania", "~/World/RealRoom Furniture/HangingClothes1", "Ubrania na wieszaku przy drzwiach", "ubrania na wieszaku",
              "Na ścianie po lewej od wejścia, blisko drzwi: na wieszaku wiszą płaszcz, szalik i parasol, wyżej leży pudełko.",
              new string[] { "~/World/RealRoom Furniture/Hanger", "~/World/RealRoom Furniture/Umbrella", "~/World/RealRoom Furniture/StaffBox 1" },
              box: new[] { 1.814f, 0.981f, -1.404f, 2.012f, 1.972f, -0.778f }),
            F("pokoj.karton", "~/World/RealRoom Furniture/CardboardBox 2", "Karton na podłodze", "karton",
              "Pod ścianą po lewej od wejścia, między ubraniami na wieszaku a szafą w ścianie.",
              new string[] {  }),
            F("pokoj.kosz", "~/World/RealRoom Furniture/TrashBox", "Kosz na śmieci przy drzwiach", "kosz na śmieci",
              "Tuż po lewej od drzwi. Wokół niego na podłodze butelki, kubek po zupce i zmięte papiery.",
              new string[] { "~/World/RealRoom Furniture/RamenBusket 1", "~/World/RealRoom Furniture/SodaBottle 1", "~/World/RealRoom Furniture/SodaBottle 2", "~/World/RealRoom Furniture/PlasticBottle1 3", "~/World/RealRoom Furniture/TrashPaperPiece 1" }),
            F("pokoj.plecak", "~/World/RealRoom Furniture/Backpack", "Plecak na podłodze", "plecak",
              "Między komodą a szafą, przy ścianie z drzwiami.",
              new string[] {  }),
    };
}
#endif
