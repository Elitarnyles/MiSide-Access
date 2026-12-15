using MiSideAccess.Scenes;
using UnityEngine;

namespace MiSideAccess.Scenes.Location2;

internal static class Location2Furniture
{
    internal const string Table = "furn.location2";

    private const string H = "House/HouseGame Tamagotchi/House/";
    private const string T = H + "Toilet/";
    private const string B = H + "Bedroom/";
    private const string M = H + "Main/";
    private const string K = H + "Kitchen/";

    public static readonly IReadOnlyList<(string Path, string Room)> Roots = new List<(string, string)>
    {
        (H + "Toilet", "łazienka"),
        (H + "Bedroom", "sypialnia"),
        (H + "Main", "salon"),
        (H + "Kitchen", "kuchnia"),
    };

    public static readonly IReadOnlyList<FurnitureDef> All = Build();

    private static FurnitureDef F(string id, string room, string path, string name, string shortName, string describe,
                                  string[] parts = null, float[] box = null)
    {
        var d = new FurnitureDef
        {
            Id = id,
            Room = room,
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
        return d;
    }

    private static string[] P(string root, params string[] names) => names.Select(n => root + n).ToArray();

    private static List<FurnitureDef> Build()
    {
        const string L = "łazienka", S = "sypialnia", SA = "salon", KU = "kuchnia";
        string scarf = Location2Strings.Polish("oi.Scarf/Door");
        string fridge = Location2Strings.Polish("oi.Fridge/DoorDown");
        string panel = Location2Strings.Polish("oi.Electrical panel/Door");

        var list = new List<FurnitureDef>
        {
            F("lazienka.umywalka", L, T + "Bathroom Sink", "Umywalka z lustrem", "umywalka z lustrem",
              "Na szafce, pod ścianą po lewej od wejścia. Nad nią lustro i lampka, na brzegu kubek ze szczoteczkami.",
              P(T, "Bathroom SinkMirror", "ToothBrushesCup", "SoapsBox 5", "BathroomSinkCup", "TowelTwisted 1", "Bathroom Lamp 3")),
            F("lazienka.szafka", L, T + "Scarf", scarf, "szafka obok umywalki",
              "Wysoki regał, mniej więcej do wysokości oczu, między umywalką a drzwiami. Na dole otwarte półki z plastikową miską, u góry szafka z drzwiczkami, na wierzchu roślina.",
              P(T, "Scarf/Door", "WashPlasticBasket 1", "BathDuck", "Panties", "RoomPlant 1"),
              new[] { -12.22f, 0f, -1.50f, -11.32f, 2.21f, -0.91f }),
            F("lazienka.kosz", L, T + "WashBasket", "Kosz na pranie", "kosz na pranie",
              "Okrągły, przy drzwiach, po lewej od wejścia. Na wierzchu leży ubranie.",
              P(T, "WashPlasticBasket Cloth")),
            F("lazienka.prysznic", L, T + "Shower", "Kabina prysznicowa", "kabina prysznicowa",
              "Narożna, ze szklanymi ściankami, w kącie naprzeciw wejścia, po lewej.",
              null, new[] { -14.87f, 0f, -1.47f, -13.39f, 2.53f, 0.01f }),
            F("lazienka.sedes", L, T + "Toilet", "Sedes", "sedes",
              "Ze spłuczką, w kącie naprzeciw wejścia, po prawej. Obok szczotka, na ścianie papier, wysoko nad nim półeczka z rośliną.",
              P(T, "ToiletBrush", "Toilet Paper", "BathroomShelves 4", "ShelvesPlant 3", "WashPlasticBasket 3")),
            F("lazienka.pralka", L, T + "WashMachine", "Pralka", "pralka",
              "Z okrągłym okienkiem, tuż po prawej od wejścia."),
            F("lazienka.regal", L, T + "BathroomShelves", "Regał nad pralką", "regał nad pralką",
              "Wąski i wysoki, przy ścianie z drzwiami, nad pralką. Na półkach miska, ręcznik i kosmetyki.",
              P(T, "WashPlasticBasket 2", "SoapsBox 3", "SoapsBox 4", "TowelTwisted 3")),
            F("lazienka.niska_szafka", L, T + "BathroomShelves 2", "Niska szafka z półkami", "niska szafka",
              "Pod ścianą po prawej, między pralką a sedesem. Na półkach ręcznik, pudełko i kosmetyki, nad nią obrazek.",
              P(T, "Box 1", "SoapsBox 2", "TowelTwisted 2", "BathroomPicture", "SoapsBox 1", "Box 2", "ShelvesPlant 2")),
            F("lazienka.suszarka", L, T + "Bathroom TowelTubes", "Suszarka na ręczniki", "suszarka na ręczniki",
              "Rurowa, z białym ręcznikiem, na ścianie naprzeciw wejścia, pod nią niska półeczka.",
              P(T, "BathroomShelves 3")),
            F("lazienka.kratka", L, T + "Bathroom Vents", "Kratka wentylacyjna", "kratka wentylacyjna",
              "Duża, nisko na ścianie po prawej, przykręcona czterema śrubami.",
              null, new[] { -12.76f, 0.11f, 2.46f, -12.08f, 0.80f, 2.50f }),

            F("sypialnia.lozko", S, B + "Bed", "Łóżko", "łóżko",
              "Duże, podwójne, z poduszkami, wezgłowiem pod oknem.",
              P(B, "CozyPillows 3", "CozyPillows 4")),
            F("sypialnia.lawka", S, B + "Bedroom BedSeat", "Ławka w nogach łóżka", "ławka",
              "Niska i miękka, z poduszką. Obok na podłodze stoją buty.",
              P(B, "CozyPillows 1", "ShoesBedroom")),
            F("sypialnia.szafka_nocna", S, B + "Bedroom Bedtumb", "Szafka nocna", "szafka nocna",
              "Przy łóżku, od strony łazienki. Na niej lampka i budzik.",
              P(B, "Bedroom TumbLamp 1", "BedroomSleepClocks", "BedroomBox 1")),
            F("sypialnia.lustro", S, B + "Bedroom Mirror", "Lustro stojące", "lustro stojące",
              "Wysokie, pod ścianą z oknem, między szafką nocną a szafą."),
            F("sypialnia.szafa", S, B + "Bedroom Wardrobe", "Szafa", "szafa",
              "Wysoka, dwudrzwiowa, pod ścianą od łazienki, w rogu przy oknie. Na jej boku wisi szkolny mundurek.",
              P(B, "SchoolForm")),
            F("sypialnia.kosz", S, B + "BedroomBasket", "Kosz przy szafie", "kosz",
              "Wysoki, na podłodze, między szafą a toaletką."),
            F("sypialnia.toaletka", S, B + "Bedroom MUTable", "Toaletka z lusterkiem", "toaletka",
              "Pod ścianą od łazienki, tuż obok drzwi do niej. Na blacie kosmetyki, lampka i wazonik z kwiatkiem.",
              P(B, "Bedroom MUTable Mirror", "MakeUpTableStaff", "TableFlower", "Bedroom TumbLamp 2")),
            F("sypialnia.taboret", S, B + "Bedroom MUTableSeat", "Taboret przy toaletce", "taboret",
              "Okrągły, przed toaletką."),
            F("sypialnia.biurko", S, B + "Bedroom ComputerTable", "Biurko z komputerem", "biurko",
              "Pod ścianą z oknem, bliżej drzwi do salonu. Monitor, klawiatura, myszka, słuchawki i lampka. Obok kosz na śmieci, nad biurkiem półki.",
              P(B, "PC", "PC Monitor", "PC Keyboard", "PC Mouse", "PC EarsListener", "Bedroom TableLamp", "Discketa",
                "Bedroom TrashBucket", "Bedroom Cube Shelves 1", "Bedroom ShelvesBoxes 2", "Cactus", "Hall Shelves 2", "DigitalClock")),
            F("sypialnia.krzeslo", S, B + "ChairPC", "Krzesło przy biurku", "krzesło przy biurku",
              "Z oparciem, przed biurkiem."),
            F("sypialnia.szafka_drzwi", S, B + "TumbBedroom", "Szafka przy drzwiach do salonu", "szafka przy drzwiach",
              "Wąska, pod ścianą od salonu, tuż obok drzwi. Przy samych drzwiach stoją na podłodze pudła.",
              P(B, "BedroomBoxes")),
            F("sypialnia.stolik", S, B + "BedroomMiniTable", "Okrągły stolik w rogu", "okrągły stolik",
              "Mały, z lampką, w rogu przy ścianie od salonu. Nad nim półka z książkami i pudełkami.",
              P(B, "Bedroom TumbLamp 3", "Bedroom Cube Shelves 2", "Bedroom ShelvesBoxes 1", "Bedroom Books 2", "BedroomPictures 5")),
            F("sypialnia.szafka_rog", S, B + "BedroomCornerTumb", "Szafka w rogu przy łazience", "szafka w rogu",
              "Niska, w rogu, niedaleko drzwi do łazienki. Na niej doniczka i wazon z różami.",
              P(B, "Plant 1", "Roses")),
            F("sypialnia.szafka_torby", S, B + "Bedroom TumbonRoll", "Wózek z torbami", "wózek z torbami",
              "Biały, na kółkach, z trzema półkami, pod ścianą obok szafki w rogu. Leżą na nim torebka i szkolny plecak.",
              P(B, "Bedroom TumbonRoll/Bag", "Bedroom TumbonRoll/SchoolBag", "BedroomBox 2")),
            F("sypialnia.okno", S, B + "Windows Bedroom", "Okno nad łóżkiem", "okno",
              "Z zasłonami, nad wezgłowiem łóżka. Na parapecie pluszowy miś, doniczka i mały wiatraczek.",
              P(B, "Bedroom Curtains", "BedroomWindowStaff", "Teddy", "Plant 2", "RoomFan"),
              new[] { -9.07f, 0.56f, -4.61f, -6.23f, 2.78f, -3.89f }),

            F("salon.kanapa", SA, M + "Sofa", "Duża kanapa", "duża kanapa",
              "Jasna, z poduszkami, na środku salonu, przodem do telewizora.",
              P(M, "SofaPillowsAndCover")),
            F("salon.kanapa_kuchnia", SA, M + "CornerSofa", "Kanapa pod ścianą od kuchni", "kanapa pod ścianą od kuchni",
              "Zielona, z poduszkami w paski, między rogiem z oknem a drzwiami do kuchni."),
            F("salon.fotel", SA, M + "SofaChair", "Fotel", "fotel",
              "Duży, w rogu, blisko drzwi do sypialni."),
            F("salon.lampa", SA, M + "BigLamp", "Lampa stojąca", "lampa stojąca",
              "Wysoka, między fotelem a drzwiami do sypialni."),
            F("salon.stolik", SA, M + "LivingTable", "Stolik kawowy", "stolik kawowy",
              "Niski, między kanapą a telewizorem. Leżą na nim dwa pady do gier, pilot i książki.",
              P(M, "GamepadBlue", "GamepadPink", "RemoteTV", "Books3", "PenBucket")),
            F("salon.telewizor", SA, M + "TVTumb", "Telewizor na szafce", "telewizor",
              "Duży telewizor na niskiej szafce pod ścianą z oknami, między oknami. W szafce konsola, nad telewizorem półka z głośnikami, wyżej zegar.",
              P(M, "TV", "GameConcole", "Loudspeakers", "Books1", "Folders3", "HallWallClocks")),
            F("salon.okno_sypialnia", SA, M + "Windows Hall 2", "Okno od strony sypialni", "okno od strony sypialni",
              "Z zasłonami, po prawej stronie telewizora, gdy na niego patrzysz.",
              P(M, "Hall Curtains 1"),
              new[] { -2.60f, 0.63f, -4.38f, -0.55f, 2.87f, -3.80f }),
            F("salon.okno_kuchnia", SA, M + "Windows Hall 1", "Okno od strony kuchni", "okno od strony kuchni",
              "Z zasłonami, po lewej stronie telewizora, gdy na niego patrzysz.",
              P(M, "Hall Curtains 2"),
              new[] { 1.56f, 0.63f, -4.38f, 3.61f, 2.87f, -3.80f }),
            F("salon.pufa", SA, M + "SofaOttoman", "Pufa pod oknem", "pufa",
              "Miękka, pod oknem od strony kuchni."),
            F("salon.regal", SA, M + "LivingRoomBookScaff", "Regał z książkami", "regał z książkami",
              "Wysoki, w rogu pod oknem od strony sypialni, pełen książek i segregatorów.",
              P(M, "Books4", "Folders1")),
            F("salon.stolek", SA, M + "LivingRoomBook Chair", "Niski stołek przy regale", "niski stołek",
              "Obok regału. Stoi na nim wiklinowe pudełko i doniczka.",
              P(M, "RotangBox", "Plant 1")),
            F("salon.komoda", SA, M + "LivingRoomBigTumb", "Komoda pod ścianą od sypialni", "komoda",
              "Między regałem a drzwiami do sypialni. Wyżej półka z rośliną, obok obrazki.",
              P(M, "Plant 2")),
            F("salon.roslina_okno", SA, M + "LivingRoomPlantTumb1", "Stolik z wazonem pod oknem", "stolik z wazonem",
              "Mały, okrągły, pod oknem od strony sypialni. W wazonie kilka gałązek.",
              P(M, "Plant 5")),
            F("salon.roslina_rog", SA, M + "Plant 6", "Wysoka roślina w rogu", "wysoka roślina",
              "W donicy, w rogu przy kanapie od kuchni."),
            F("salon.szafka_kanapa", SA, M + "SofaTumb 1", "Szafka z lampką przy kanapie", "szafka przy kanapie",
              "Niska, przy końcu dużej kanapy, od strony sypialni.",
              P(M, "BedroomTableLamp", "Box 1")),
            F("salon.szafka_fotel", SA, M + "SofaTumb 2", "Szafka z kwiatkiem obok fotela", "szafka obok fotela",
              "Niska, z doniczką, pod ścianą między fotelem a przedpokojem.",
              P(M, "Plant 3")),
            F("salon.szafka_mala", SA, M + "CornerTumb", "Mała szafka z lampką przy drzwiach do kuchni", "mała szafka z lampką",
              "Z lampką i książkami, tuż obok drzwi do kuchni, od strony okien.",
              P(M, "LittleLamp 1", "Books5")),
            F("salon.szafka_dluga", SA, M + "LivingRoomTumb", "Długa szafka z kwiatkiem przy drzwiach do kuchni", "długa szafka z kwiatkiem",
              "Niska, pod ścianą od kuchni, między drzwiami do kuchni a przedpokojem.",
              P(M, "Plant 4")),
            F("salon.regalik", SA, M + "MiniShelvesStairs", "Schodkowy regalik", "schodkowy regalik",
              "Niski, w kształcie schodków, z książkami, pod ścianą przy przedpokoju. Wysoko nad nim klimatyzator.",
              P(M, "Books6", "Conder")),
            F("salon.szafa", SA, M + "ScarfEnterMain", "Szafa w przedpokoju", "szafa w przedpokoju",
              "Wysoka, wnękowa, naprzeciw szafki na buty."),
            F("salon.szafka_buty", SA, M + "HallwayTumb", "Szafka na buty", "szafka na buty",
              "W przedpokoju. Na niej i obok buty, pudełka, lampka i doniczka.",
              P(M, "Shoes", "ShoesBedroom", "Box 2", "Box 3", "LittleLamp 2", "Plant 7")),
            F("salon.wieszak", SA, M + "HangingClothes", "Wieszak z ubraniami", "wieszak z ubraniami",
              "Na ścianie obok drzwi wejściowych, wiszą na nim ubrania. Pod nim stojak na parasole.",
              P(M, "HallwayHanger", "UmbrellaBucket")),
            F("salon.skrzynka", SA, M + "Electrical panel", panel, "skrzynka elektryczna",
              "Z klapką, na ścianie obok drzwi wejściowych, mniej więcej na wysokości piersi.",
              P(M, "Electrical panel/Door")),

            F("kuchnia.kuchenka", KU, K + "Kitchen Stove", "Kuchenka", "kuchenka",
              "Z piekarnikiem, w rogu przy ścianie od salonu, nad nią okap. Na palniku czajnik.",
              P(K, "Hoods", "Kitchen Teapot")),
            F("kuchnia.blat", KU, K + "Kitchen Headset", "Blat kuchenny z szafkami", "blat z szafkami",
              "Długi, pod ścianą, od kuchenki do lodówki. Nad częścią przy kuchence wiszą szafki. Na blacie deska do krojenia i wazonik.",
              P(K, "Kitchen CutBoard", "TableFlower", "Kitchen Decorate", "KitchenBox"),
              new[] { 6.33f, 0f, -3.00f, 9.66f, 0.93f, -2.00f }),
            F("kuchnia.zlew", KU, K + "Kitchen Headset", "Zlew pod oknem", "zlew",
              "W blacie, pod oknem, z kranem.",
              P(K, "Kitchen Headset/KitchenHeadSetSinkCap", "Kitchen Headset/KitchenHeadsetColdWater"),
              new[] { 8.43f, 0.60f, -2.85f, 9.23f, 1.30f, -2.25f }),
            F("kuchnia.wyspa", KU, K + "Kitchen Headset", "Wyspa kuchenna", "wyspa kuchenna",
              "Wolnostojący blat z szafkami między blatem pod oknem a stołem. Leży na nim talerz z jabłkami, przy końcu od strony salonu stoi kosz na śmieci.",
              P(K, "ApplePlate", "TrashBox"),
              new[] { 7.01f, 0f, -0.70f, 9.43f, 0.92f, 0.06f }),
#if FULL
            F("kuchnia.lodowka", KU, K + "Fridge", fridge, "lodówka",
              "Miętowa, dwudrzwiowa, stoi pod ścianą naprzeciw wejścia, przy końcu blatu; nad nią wiszą szafki. Na górnych drzwiach kartka pod czerwonym magnesem i magnetyczne literki.",
              P(K, "Fridge/DoorUp", "Fridge/DoorUpMesh", "Fridge/DoorDown", "Fridge/DoorUp/FridgeMagnetLetter")),
#else
            F("kuchnia.lodowka", KU, K + "Fridge", fridge, "lodówka",
              "Wysoka, dwudrzwiowa, w zabudowie, pod ścianą naprzeciw wejścia, przy końcu blatu. Na drzwiach kartka przypięta magnesem.",
              P(K, "Fridge/DoorUp", "Fridge/DoorDown", "Fridge/DoorUp/FridgeMagnetLetter")),
#endif
            F("kuchnia.koszyki", KU, K + "TumbVegetablesBuskets", "Regalik z koszami na warzywa", "regalik z koszami",
              "Niski, obok lodówki, pod oknem. Obok skrzynka.",
              P(K, "Kitchen BusketBox")),
            F("kuchnia.taboret_okno", KU, K + "Kitchen Stool 1", "Taboret pod oknem obok lodówki", "taboret",
              "Pod oknem, niedaleko lodówki."),
            F("kuchnia.stol", KU, K + "Kitchen Table", "Stół z czterema krzesłami", "stół z krzesłami",
              "Kuchenny, nakryty różowym obrusem, z solniczką. Wokół cztery krzesła, po dwa z każdej dłuższej strony.",
              P(K, "Kitchen Table/Tablecloth", "Kitchen Table/Kitchen SaltShaker", "Kitchen Chair 1", "Kitchen Chair 2", "Kitchen Chair 3", "Kitchen Chair 4"),
              new[] { 6.72f, 0f, 1.96f, 8.76f, 0.97f, 4.13f }),
            F("kuchnia.szafka_okno", KU, K + "Kitchen TumbWindow", "Szafka pod oknem przy stole", "szafka pod oknem",
              "Niska, pod oknem, na niej wazon z różami. Obok karton z pluszowym misiem i duża roślina w donicy.",
              P(K, "Roses", "CardboardBox2", "Teddy", "Bigplant2")),
            F("kuchnia.telewizor", KU, K + "Kitchen TV Tumb", "Mały telewizor na szafce", "mały telewizor",
              "Na szafce z koronkową serwetką, w rogu kuchni najdalej od drzwi.",
              P(K, "KitchenTv", "Kitchen LaceCover", "ShelvesPlant 2", "KitchenPanno")),
            F("kuchnia.szafka_salon", KU, K + "Kitchen Tumb", "Szafka z lampką pod ścianą od salonu", "szafka z lampką",
              "Pod ścianą od strony salonu, obok karton.",
              P(K, "Kitchen LittleLamp", "CardboardBox1")),
            F("kuchnia.taboret_rog", KU, K + "Kitchen Stool 2", "Taboret z doniczką w rogu", "taboret z doniczką",
              "W rogu przy ścianie od salonu. Nad nim półka z książkami.",
              P(K, "RoomPlant2", "Kitchen Shelves2", "Kitchen Books 2", "ShelvesPlant 1")),
#if FULL
            F("kuchnia.okno_zlew", KU, K + "Windows Kitchen", "Okno nad zlewem", "okno nad zlewem",
              "Z drewnianą żaluzją podciągniętą do góry, nad zlewem.",
              P(K, "Kitchen LittleCurtains"),
              new[] { 8.31f, 1.05f, -3.17f, 9.41f, 2.64f, -2.30f }),
#else
            F("kuchnia.okno_zlew", KU, K + "Windows Kitchen", "Okno nad zlewem", "okno nad zlewem",
              "Z firanką, nad zlewem.",
              P(K, "Kitchen LittleCurtains"),
              new[] { 8.31f, 1.05f, -3.17f, 9.41f, 2.64f, -2.97f }),
#endif
            F("kuchnia.okno_lodowka", KU, K + "Windows Kitchen", "Okno obok lodówki", "okno obok lodówki",
              "Z zasłonami, w ścianie naprzeciw wejścia, niedaleko lodówki.",
              P(K, "Kitchen Curtains 2"),
              new[] { 10.21f, 1.05f, -0.57f, 10.47f, 2.64f, 0.53f }),
            F("kuchnia.okno_stol", KU, K + "Windows Kitchen", "Okno przy stole", "okno przy stole",
              "Z zasłonami, w ścianie naprzeciw wejścia, nad szafką z różami. Obok na ścianie półeczka z książkami i zegar.",
              P(K, "Kitchen Curtains 1", "Kitchen Shelves1", "Kitchen Books 1", "WallClocks"),
              new[] { 10.21f, 1.05f, 2.43f, 10.47f, 2.64f, 3.43f }),
        };

        list.First(d => d.Id == "lazienka.szafka").NameFrom(Location2Strings.Ref("oi.Scarf/Door"));
        list.First(d => d.Id == "kuchnia.lodowka").NameFrom(Location2Strings.Ref("oi.Fridge/DoorDown"));
        list.First(d => d.Id == "salon.skrzynka").NameFrom(Location2Strings.Ref("oi.Electrical panel/Door"));
#if FULL
        var fridgeFull = list.First(d => d.Id == "kuchnia.lodowka");
        fridgeFull.DescribeRef = Localization.Lang.Inline(Table, "kuchnia.lodowka.desc_full", fridgeFull.Describe);
        var sinkWindowFull = list.First(d => d.Id == "kuchnia.okno_zlew");
        sinkWindowFull.DescribeRef = Localization.Lang.Inline(Table, "kuchnia.okno_zlew.desc_full", sinkWindowFull.Describe);
#endif
        foreach (var d in list) d.Texts(Table);
        return list;
    }
}
