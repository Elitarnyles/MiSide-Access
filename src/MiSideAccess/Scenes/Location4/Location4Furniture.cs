using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location2;
using UnityEngine;

namespace MiSideAccess.Scenes.Location4;

internal static class Location4Furniture
{
    internal const string Table = "furn.location4";

    public const string H = HouseNormal.H;
    private const string T = H + "Toilet/", B = H + "Bedroom/", M = H + "Main/", K = H + "Kitchen/";

    public static readonly IReadOnlyList<(string Path, string Room)> Roots = new List<(string, string)>
    {
        (H + "Toilet", "łazienka"), (H + "Bedroom", "sypialnia"), (H + "Main", "salon"), (H + "Kitchen", "kuchnia"),
    };

    public static readonly IReadOnlyList<FurnitureDef> All = Build();

    private static FurnitureDef F(string id, string room, string path, string name, string shortName, string describe,
                                  string[] parts = null, float[] box = null)
    {
        var d = new FurnitureDef { Id = id, Room = room, Path = path, Name = name, Short = shortName, Describe = describe, Parts = parts ?? Array.Empty<string>() };
        if (box != null && box.Length == 6) { d.Min = new Vector3(box[0], box[1], box[2]); d.Max = new Vector3(box[3], box[4], box[5]); }
        return d;
    }

    private static FurnitureDef Y(FurnitureDef d, params string[] yieldTo) { d.YieldTo = yieldTo; return d; }

    private static List<FurnitureDef> Build()
    {
        const string L = "łazienka", S = "sypialnia", SA = "salon", KU = "kuchnia";
        string scarf = Location2Strings.Polish("oi.Scarf/Door");
        string fridge = Location2Strings.Polish("oi.Fridge/DoorDown");
        string panel = Location2Strings.Polish("oi.Electrical panel/Door");
        var list = new List<FurnitureDef>
        {
            F("lazienka.umywalka", L, T + "Bathroom Sink", "Umywalka z lustrem", "umywalka z lustrem", "Na szafce, pod ścianą po lewej od wejścia. Nad nią lustro i lampka, na brzegu kubek ze szczoteczkami.", new[] { T + "Bathroom SinkMirror", T + "ToothBrushesCup", T + "SoapsBox 5", T + "BathroomSinkCup", T + "TowelTwisted 1", T + "Bathroom Lamp 3", T + "MirrorToilet" }),
            F("lazienka.szafka", L, T + "Scarf", scarf, "szafka obok umywalki", "Wysoki regał, mniej więcej do wysokości oczu, między umywalką a drzwiami. Na dole otwarte półki z plastikową miską, u góry szafka z drzwiczkami, na wierzchu roślina.", new[] { T + "Scarf/Door", T + "WashPlasticBasket 1", T + "BathDuck", T + "Panties", T + "RoomPlant 1" }, new[] { -5.22f, 0.00f, -1.35f, -4.32f, 2.21f, -0.76f }),
            F("lazienka.kosz", L, T + "WashBasket", "Kosz na pranie", "kosz na pranie", "Okrągły, przy drzwiach, po lewej od wejścia. Na wierzchu leży ubranie.", new[] { T + "WashPlasticBasket Cloth" }),
            F("lazienka.prysznic", L, T + "Shower", "Kabina prysznicowa", "kabina prysznicowa", "Narożna, ze szklanymi ściankami, w kącie naprzeciw wejścia, po lewej.", null, new[] { -7.87f, 0.00f, -1.32f, -6.39f, 2.53f, 0.16f }),
            F("lazienka.sedes", L, T + "Toilet", "Sedes", "sedes", "Ze spłuczką, w kącie naprzeciw wejścia, po prawej. Obok szczotka, na ścianie papier, wysoko nad nim półeczka z rośliną.", new[] { T + "ToiletBrush", T + "Toilet Paper", T + "BathroomShelves 4", T + "ShelvesPlant 3", T + "WashPlasticBasket 3" }),
            F("lazienka.pralka", L, T + "WashMachine", "Pralka", "pralka", "Z okrągłym okienkiem, tuż po prawej od wejścia."),
            F("lazienka.regal", L, T + "BathroomShelves", "Regał nad pralką", "regał nad pralką", "Wąski i wysoki, przy ścianie z drzwiami, nad pralką. Na półkach miska, ręcznik i kosmetyki.", new[] { T + "WashPlasticBasket 2", T + "SoapsBox 3", T + "SoapsBox 4", T + "TowelTwisted 3" }),
            F("lazienka.niska_szafka", L, T + "BathroomShelves 2", "Niska szafka z półkami", "niska szafka", "Pod ścianą po prawej, między pralką a sedesem. Na półkach ręcznik, pudełko i kosmetyki, nad nią obrazek.", new[] { T + "Box 1", T + "SoapsBox 2", T + "TowelTwisted 2", T + "BathroomPicture", T + "SoapsBox 1", T + "Box 2", T + "ShelvesPlant 2" }),
            F("lazienka.suszarka", L, T + "Bathroom TowelTubes", "Suszarka na ręczniki", "suszarka na ręczniki", "Rurowa, z białym ręcznikiem, na ścianie naprzeciw wejścia, pod nią niska półeczka.", new[] { T + "BathroomShelves 3" }),
            F("lazienka.kratka", L, T + "Bathroom Vents", "Kratka wentylacyjna", "kratka wentylacyjna", "Duża, nisko na ścianie po prawej, przykręcona czterema śrubami.", null, new[] { -5.76f, 0.11f, 2.61f, -5.08f, 0.80f, 2.65f }),
            F("sypialnia.lozko", S, B + "Bed", "Łóżko", "łóżko", "Duże, podwójne, z poduszkami, wezgłowiem pod oknem.", new[] { B + "CozyPillows 3", B + "CozyPillows 4" }),
            F("sypialnia.lawka", S, B + "Bedroom BedSeat", "Ławka w nogach łóżka", "ławka", "Niska i miękka, z poduszką. Obok na podłodze stoją buty.", new[] { B + "CozyPillows 1", B + "ShoesBedroom" }),
            F("sypialnia.szafka_nocna", S, B + "Bedroom Bedtumb", "Szafka nocna", "szafka nocna", "Przy wezgłowiu łóżka, od strony szafy. Na niej lampka i budzik.", new[] { B + "Bedroom TumbLamp 1", B + "BedroomSleepClocks", B + "BedroomBox 1" }),
            Y(F("sypialnia.lustro", S, B + "Bedroom Mirror", "Lustro stojące", "lustro stojące", "Wysokie, pod ścianą z oknem, między szafką nocną a szafą. Nic się w nim nie odbija."), "Addon/Interactive MirrorBedroom"),
            Y(F("sypialnia.szafa", S, B + "Bedroom Wardrobe", "Szafa", "szafa", "Wysoka, dwudrzwiowa, pod ścianą po prawej od wejścia, w rogu przy oknie. Na jej boku wisi szkolny mundurek.", new[] { B + "SchoolForm" }), "Quest 2 OpenScarf/Interactive Scarf"),
            F("sypialnia.kosz", S, B + "BedroomBasket", "Kosz przy szafie", "kosz", "Wysoki, na podłodze, między szafą a toaletką."),
            F("sypialnia.toaletka", S, B + "Bedroom MUTable", "Toaletka z lusterkiem", "toaletka", "Pod ścianą po prawej od wejścia, między koszem a fotelem. Na blacie kosmetyki, lampka i wazonik z kwiatkiem.", new[] { B + "Bedroom MUTable Mirror", B + "MakeUpTableStaff", B + "TableFlower", B + "Bedroom TumbLamp 2" }),
            F("sypialnia.taboret", S, B + "Bedroom MUTableSeat", "Taboret przy toaletce", "taboret", "Okrągły, przed toaletką."),
            F("sypialnia.biurko", S, B + "Bedroom ComputerTable", "Biurko z komputerem", "biurko", "Pod ścianą z oknem, w rogu po lewej od wejścia. Monitor, klawiatura, myszka, słuchawki i lampka. Obok kosz na śmieci, nad biurkiem półki.", new[] { B + "PC", B + "PC Monitor", B + "PC Keyboard", B + "PC Mouse", B + "PC EarsListener", B + "Bedroom TableLamp", B + "Discketa", B + "Bedroom TrashBucket", B + "Bedroom Cube Shelves 1", B + "Bedroom ShelvesBoxes 2", B + "Cactus", B + "Hall Shelves 2", B + "DigitalClock" }),
            F("sypialnia.krzeslo", S, B + "ChairPC", "Krzesło przy biurku", "krzesło przy biurku", "Z oparciem, przed biurkiem."),
            F("sypialnia.szafka_waska", S, B + "TumbBedroom", "Wąska szafka pod ścianą od kuchni", "wąska szafka", "Pod ścianą po lewej od wejścia, mniej więcej w połowie pokoju. Obok, bliżej drzwi, stoją na podłodze pudła, nad szafką wisi obrazek.", new[] { B + "BedroomBoxes", B + "BedroomPictures 6" }),
            F("sypialnia.stolik", S, B + "BedroomMiniTable", "Okrągły stolik z lampką", "okrągły stolik", "Mały, pod ścianą z drzwiami, między wózkiem z torbami a długą komodą.", new[] { B + "Bedroom TumbLamp 3" }),
            F("sypialnia.szafka_rog", S, B + "BedroomCornerTumb", "Szafka w rogu przy fotelu", "szafka w rogu", "Niska, w rogu po prawej od wejścia, obok fotela. Stoi na niej doniczka.", new[] { B + "Plant 1" }),
            F("sypialnia.szafka_torby", S, B + "Bedroom TumbonRoll", "Wózek z torbami", "wózek z torbami", "Biały, na kółkach, z trzema półkami, pod ścianą z drzwiami, obok szafki w rogu. Leżą na nim torebka i szkolny plecak.", new[] { B + "Bedroom TumbonRoll/Bag", B + "Bedroom TumbonRoll/SchoolBag", B + "BedroomBox 2" }),
            F("sypialnia.okno", S, B + "Windows Bedroom", "Okno nad łóżkiem", "okno", "Z zasłonami, nad wezgłowiem łóżka. Na parapecie pluszowy miś, doniczka i mały wiatraczek.", new[] { B + "Bedroom Curtains", B + "BedroomWindowStaff", B + "Teddy", B + "Plant 2", B + "RoomFan" }, new[] { 12.19f, 0.56f, -6.61f, 12.91f, 2.78f, -3.77f }),
            F("salon.kanapa", SA, M + "Sofa", "Duża kanapa", "duża kanapa", "Jasna, z poduszkami, na środku salonu, przodem do telewizora.", new[] { M + "SofaPillowsAndCover" }),
            F("salon.kanapa_kuchnia", SA, M + "CornerSofa", "Kanapa pod ścianą od kuchni", "kanapa pod ścianą od kuchni", "Zielona, z poduszkami w paski, między drzwiami do sypialni a drzwiami do kuchni."),
            F("salon.fotel", SA, M + "SofaChair", "Fotel", "fotel", "Duży, w rogu, blisko drzwi do łazienki."),
            F("salon.lampa", SA, M + "BigLamp", "Lampa stojąca", "lampa stojąca", "Wysoka, między fotelem a drzwiami do łazienki."),
            F("salon.stolik", SA, M + "LivingTable", "Stolik kawowy", "stolik kawowy", "Niski, między kanapą a telewizorem. Leżą na nim dwa pady do gier, pilot i książki.", new[] { M + "GamepadBlue", M + "GamepadPink", M + "RemoteTV", M + "Books3", M + "PenBucket" }),
            F("salon.telewizor", SA, M + "TVTumb", "Telewizor na szafce", "telewizor", "Duży telewizor na niskiej szafce pod ścianą z oknami, między oknami. W szafce konsola, nad telewizorem półka z głośnikami, wyżej zegar.", new[] { M + "TV", M + "GameConcole", M + "Loudspeakers", M + "Books1", M + "Folders3", M + "HallWallClocks" }),
            F("salon.okno_lazienka", SA, M + "Windows Hall 2", "Okno od strony łazienki", "okno od strony łazienki", "Z zasłonami, po prawej stronie telewizora, gdy na niego patrzysz.", new[] { M + "Hall Curtains 1" }, new[] { -2.60f, 0.63f, -4.23f, -0.55f, 2.87f, -3.65f }),
            F("salon.okno_kuchnia", SA, M + "Windows Hall 1", "Okno od strony kuchni", "okno od strony kuchni", "Z zasłonami, po lewej stronie telewizora, gdy na niego patrzysz.", new[] { M + "Hall Curtains 2" }, new[] { 1.56f, 0.63f, -4.23f, 3.61f, 2.87f, -3.65f }),
            F("salon.pufa", SA, M + "SofaOttoman", "Pufa pod oknem", "pufa", "Miękka, pod oknem od strony kuchni."),
            F("salon.regal", SA, M + "LivingRoomBookScaff", "Regał z książkami", "regał z książkami", "Wysoki, w rogu pod oknem od strony łazienki, pełen książek i segregatorów.", new[] { M + "Books4", M + "Folders1" }),
            F("salon.stolek", SA, M + "LivingRoomBook Chair", "Niski stołek przy regale", "niski stołek", "Obok regału. Stoi na nim wiklinowe pudełko i doniczka.", new[] { M + "RotangBox", M + "Plant 1" }),
            F("salon.komoda", SA, M + "LivingRoomBigTumb", "Komoda pod ścianą od łazienki", "komoda", "Między regałem a drzwiami do łazienki. Wyżej półka z rośliną, obok obrazki.", new[] { M + "Plant 2" }),
            F("salon.roslina_okno", SA, M + "LivingRoomPlantTumb1", "Stolik z wazonem pod oknem", "stolik z wazonem", "Mały, okrągły, pod oknem od strony łazienki. W wazonie kilka gałązek.", new[] { M + "Plant 5" }),
            F("salon.roslina_pufa", SA, M + "Plant 6", "Wysoka roślina obok pufy", "wysoka roślina", "W donicy, pod oknem od strony kuchni, tuż obok pufy, bliżej drzwi do sypialni."),
            F("salon.szafka_kanapa", SA, M + "SofaTumb 1", "Szafka z lampką przy kanapie", "szafka przy kanapie", "Niska, przy końcu dużej kanapy, od strony łazienki.", new[] { M + "BedroomTableLamp", M + "Box 1" }),
            F("salon.szafka_fotel", SA, M + "SofaTumb 2", "Szafka z kwiatkiem obok fotela", "szafka obok fotela", "Niska, z doniczką, pod ścianą między fotelem a przedpokojem.", new[] { M + "Plant 3" }),
            F("salon.szafka_mala", SA, M + "CornerTumb", "Mała szafka z lampką przy drzwiach do kuchni", "mała szafka z lampką", "Z lampką i książkami, tuż obok drzwi do kuchni, od strony okien.", new[] { M + "LittleLamp 1", M + "Books5" }),
            F("salon.szafka_dluga", SA, M + "LivingRoomTumb", "Długa szafka z kwiatkiem przy drzwiach do kuchni", "długa szafka z kwiatkiem", "Niska, pod ścianą od przedpokoju, między przejściem do przedpokoju a rogiem przy drzwiach do kuchni. Stoją na niej kwiatek i obrazek w ramce, wysoko nad nią klimatyzator.", new[] { M + "Plant 4", M + "HallRoomPictures 4", M + "Conder" }),
            F("kuchnia.regalik", KU, K + "MiniShelvesStairs", "Schodkowy regalik", "schodkowy regalik", "Niski, w kształcie schodków, z książkami, pod ścianą po lewej od wejścia, między kartonem z misiem a taboretem pod oknem.", new[] { K + "MiniShelvesStairs/Books6" }),
            F("salon.szafa", SA, M + "ScarfEnterMain", "Szafa w przedpokoju", "szafa w przedpokoju", "Wysoka, wnękowa, naprzeciw szafki na buty."),
            F("salon.szafka_buty", SA, M + "HallwayTumb", "Szafka na buty", "szafka na buty", "W przedpokoju. Na niej i obok buty, pudełka, lampka i doniczka.", new[] { M + "Shoes", M + "ShoesBedroom", M + "Box 2", M + "Box 3", M + "LittleLamp 2", M + "Plant 7" }),
            F("salon.wieszak", SA, M + "HangingClothes", "Wieszak z ubraniami", "wieszak z ubraniami", "Na ścianie obok drzwi wejściowych, wiszą na nim ubrania. Pod nim stojak na parasole.", new[] { M + "HallwayHanger", M + "UmbrellaBucket" }),
            F("salon.skrzynka", SA, M + "Electrical panel", panel, "skrzynka elektryczna", "Z klapką, na ścianie obok drzwi wejściowych, mniej więcej na wysokości piersi.", new[] { M + "Electrical panel/Door" }),
            F("kuchnia.kuchenka", KU, K + "Kitchen Stove", "Kuchenka", "kuchenka", "Z piekarnikiem, w głębi kuchni, w rogu po prawej, nad nią okap. Na palniku czajnik.", new[] { K + "Hoods", K + "Kitchen Teapot" }),
            F("kuchnia.blat", KU, K + "Kitchen Headset", "Blat kuchenny z szafkami", "blat z szafkami", "Długi, pod ścianą naprzeciw wejścia, od kuchenki do lodówki. Nad częścią przy kuchence wiszą szafki. Na blacie deska do krojenia i wazonik.", new[] { K + "Kitchen CutBoard", K + "TableFlower", K + "Kitchen Decorate", K + "KitchenBox" }, new[] { 13.30f, 0.00f, 1.52f, 14.30f, 0.93f, 4.85f }),
            F("kuchnia.zlew", KU, K + "Kitchen Headset", "Zlew pod oknem", "zlew", "W blacie, pod oknem, z kranem.", new[] { K + "Kitchen Headset/KitchenHeadSetSinkCap", K + "Kitchen Headset/KitchenHeadsetColdWater" }, new[] { 13.55f, 0.60f, 3.62f, 14.15f, 1.30f, 4.42f }),
            F("kuchnia.wyspa", KU, K + "Kitchen Headset", "Wyspa kuchenna", "wyspa kuchenna", "Wolnostojący blat z szafkami między blatem pod oknem a stołem. Leży na nim talerz z jabłkami, przy końcu bliżej kuchenki stoi kosz na śmieci.", new[] { K + "ApplePlate", K + "TrashBox" }, new[] { 11.24f, 0.00f, 2.20f, 12.00f, 0.92f, 4.62f }),
#if FULL
            F("kuchnia.lodowka", KU, K + "Fridge", fridge, "lodówka", "Miętowa, dwudrzwiowa, stoi pod ścianą po lewej, w głębi kuchni, przy końcu blatu; nad nią wiszą szafki. Na górnych drzwiach kartka pod czerwonym magnesem i magnetyczne literki.", new[] { K + "Fridge/DoorUp", K + "Fridge/DoorDown", K + "Fridge/DoorUp/FridgeMagnetLetter" }),
#else
            F("kuchnia.lodowka", KU, K + "Fridge", fridge, "lodówka", "Wysoka, dwudrzwiowa, w zabudowie, pod ścianą po lewej, w głębi kuchni, przy końcu blatu. Na drzwiach kartka przypięta magnesem.", new[] { K + "Fridge/DoorUp", K + "Fridge/DoorDown", K + "Fridge/DoorUp/FridgeMagnetLetter" }),
#endif
            F("kuchnia.koszyki", KU, K + "TumbVegetablesBuskets", "Regalik z koszami na warzywa", "regalik z koszami", "Niski, obok lodówki, pod oknem. Obok skrzynka.", new[] { K + "Kitchen BusketBox" }),
            F("kuchnia.taboret_okno", KU, K + "Kitchen Stool 1", "Taboret pod oknem obok lodówki", "taboret", "Pod oknem, niedaleko lodówki."),
            F("kuchnia.stol", KU, K + "Kitchen Table", "Stół z czterema krzesłami", "stół z krzesłami", "Kuchenny, nakryty różowym obrusem, z solniczką, na środku bliższej części kuchni. Wokół cztery krzesła, po dwa z każdej dłuższej strony.", new[] { K + "Kitchen Table/Tablecloth", K + "Kitchen Table/Kitchen SaltShaker", K + "Kitchen Chair 1", K + "Kitchen Chair 2", K + "Kitchen Chair 3", K + "Kitchen Chair 4" }, new[] { 7.17f, 0.00f, 1.91f, 9.34f, 0.97f, 3.95f }),
            F("kuchnia.szafka_okno", KU, K + "Kitchen TumbWindow", "Szafka pod oknem przy stole", "szafka pod oknem", "Niska, pod oknem, na niej wazon z różami. Obok karton z pluszowym misiem i duża roślina w donicy.", new[] { K + "Roses", K + "CardboardBox2", K + "Teddy", K + "Bigplant2" }),
            F("kuchnia.telewizor", KU, K + "Kitchen TV Tumb", "Mały telewizor na szafce", "mały telewizor", "Na szafce z koronkową serwetką, pod ścianą z drzwiami, po lewej od wejścia. Obok doniczka, nad nim półka z książkami.", new[] { K + "KitchenTv", K + "Kitchen LaceCover", K + "ShelvesPlant 2", K + "Kitchen Shelves2", K + "Kitchen Books 2", K + "ShelvesPlant 1" }),
            F("kuchnia.szafka_lampka", KU, K + "Kitchen Tumb", "Szafka z lampką pod ścianą po prawej", "szafka z lampką", "Pod ścianą po prawej od wejścia, za taboretem z doniczką. Obok karton.", new[] { K + "Kitchen LittleLamp", K + "CardboardBox1" }),
            F("kuchnia.taboret_doniczka", KU, K + "Kitchen Stool 2", "Taboret z doniczką", "taboret z doniczką", "Pod ścianą po prawej od wejścia, niedaleko drzwi. Stoi na nim doniczka.", new[] { K + "RoomPlant2" }),
#if FULL
            F("kuchnia.okno_zlew", KU, K + "Windows Kitchen", "Okno nad zlewem", "okno nad zlewem", "Z drewnianą żaluzją podciągniętą do góry, nad zlewem.", new[] { K + "Kitchen LittleCurtains" }, new[] { 13.30f, 1.05f, 3.50f, 14.47f, 2.64f, 4.60f }),
#else
            F("kuchnia.okno_zlew", KU, K + "Windows Kitchen", "Okno nad zlewem", "okno nad zlewem", "Z firanką, nad zlewem.", new[] { K + "Kitchen LittleCurtains" }, new[] { 14.27f, 1.05f, 3.50f, 14.47f, 2.64f, 4.60f }),
#endif
            F("kuchnia.okno_lodowka", KU, K + "Windows Kitchen", "Okno obok lodówki", "okno obok lodówki", "Z zasłonami, w ścianie po lewej od wejścia, niedaleko lodówki.", new[] { K + "Kitchen Curtains 2" }, new[] { 10.77f, 1.05f, 5.40f, 11.87f, 2.64f, 5.66f }),
            F("kuchnia.okno_stol", KU, K + "Windows Kitchen", "Okno przy stole", "okno przy stole", "Z zasłonami, w ścianie po lewej od wejścia, nad szafką z różami. Obok na ścianie półeczka z książkami i zegar.", new[] { K + "Kitchen Curtains 1", K + "Kitchen Shelves1", K + "Kitchen Books 1", K + "WallClocks" }, new[] { 7.87f, 1.05f, 5.40f, 8.87f, 2.64f, 5.66f }),
            Y(F("sypialnia.dluga_szafka", S, B + "BedRoom LongTumb", "Długa komoda", "długa komoda", "Pod ścianą z drzwiami, naprzeciw łóżka. Stoi na niej wazon z różami, nad nią półka z radiomagnetofonem i książkami, a wyżej zegar.", new[] { B + "Roses", B + "Bedroom Shelves 1", B + "Recorder", B + "Bedroom Books", B + "HallWallClocks" }), "Addon/Interactive Portal"),
            Y(F("sypialnia.stolik_karty", S, B + "Bedroom TableGame", "Niski stolik z kartami", "niski stolik", "Kwadratowy, na dywanie, między długą komodą a ławką w nogach łóżka. Leżą na nim karty i żeton."), "Addon/Interactive Cards >>"),
            F("sypialnia.fotel", S, B + "BedroomChair", "Fotel z poduszką", "fotel", "Duży, pod ścianą po prawej od wejścia, między szafką w rogu a toaletką. Leży na nim poduszka.", new[] { B + "CozyPillows 2" }),
            F("sypialnia.polka", S, B + "Bedroom Cube Shelves 2", "Półka na ścianie przy drzwiach", "półka przy drzwiach", "Na ścianie po lewej od wejścia, tuż za drzwiami, mniej więcej na wysokości oczu. Stoją na niej pudełka i książki, nad nią obrazek.", new[] { B + "Bedroom ShelvesBoxes 1", B + "Bedroom Books 2", B + "BedroomPictures 5" }),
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
