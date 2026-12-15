#if FULL
namespace MiSideAccess.Scenes.Location7;

internal static class Location7HomeFurniture
{
    internal const string Table = "furn.location7home";

    public static IReadOnlyList<(string Path, string Room)> Roots { get; } = new List<(string, string)>
    {
        ("@/Room Ending", "automat"),
        ("House/Bedroom/Bedroom", "dsyp"),
        ("#4/House/Toilet", "dlaz"),
        ("#4/House/Main", "dsalon"),
        ("#4/House/Kitchen", "dkuch"),
    };

    public static readonly IReadOnlyList<FurnitureDef> All = new List<FurnitureDef>
    {
        F("automat", "toaletka", "@/Room Ending/Bedroom MUTable", "Toaletka z krzesłem", "toaletka", "W głębi pokoju, naprzeciw wejścia z hali. Na blacie roślinka i budzik, przed nią krzesło, na podłodze obok poduszki.", parts: new[] { "@/Room Ending/Bedroom MUChair", "@/Room Ending/BedroomSleepClocks", "@/Room Ending/Plant 1", "@/Room Ending/CozyPillows 1", "@/Room Ending/CozyPillows 2", "@/Room Ending/CozyPillows 3", "@/Room Ending/CozyPillows 4", "@/Room Ending/Box 5" }),
        F("automat", "automat", "@/Game SpaceCar/GameAutomate/GameAutomate", "Automat do gier", "automat", "Wysoki, fioletowy, ze świecącym ekranem i przyciskami, pod ścianą po prawej, mniej więcej w połowie pokoju.", yield: new[] { "GameAutomate/Interactive" }),

        F("dsyp", "lozko", "House/Bedroom/Bedroom/Bed", "Łóżko", "łóżko", "Duże, podwójne, wezgłowiem pod oknem w ścianie naprzeciw stołu z urządzeniem.", parts: new[] { "House/Bedroom/Bedroom/CozyPillows 3", "House/Bedroom/Bedroom/CozyPillows 4", "House/Bedroom/Bedroom/BedRoomCarpet" }),
        F("dsyp", "lawka", "House/Bedroom/Bedroom/Bedroom BedSeat", "Ławka w nogach łóżka", "ławka", "Niska i miękka, z poduszką; obok na podłodze buty.", parts: new[] { "House/Bedroom/Bedroom/CozyPillows 1", "House/Bedroom/Bedroom/ShoesBedroom" }),
        F("dsyp", "szafka_nocna", "House/Bedroom/Bedroom/Bedroom Bedtumb", "Szafka nocna", "szafka nocna", "Przy wezgłowiu, od strony szafy; na niej lampka i pudełko.", parts: new[] { "House/Bedroom/Bedroom/Bedroom TumbLamp 1", "House/Bedroom/Bedroom/BedroomBox 1" }),
        F("dsyp", "gitara", "House/Bedroom/Bedroom/Guitar/Stand", "Gitara elektryczna na stojaku", "gitara", "Różowo-biała, na stojaku przy łóżku, obok szafki nocnej.", parts: new[] { "House/Bedroom/Bedroom/Guitar/Guitar" }),
        F("dsyp", "lustro", "House/Bedroom/Bedroom/Bedroom Mirror", "Lustro stojące", "lustro stojące", "Wysokie, pod ścianą z oknem, między szafką nocną a szafą."),
        F("dsyp", "szafa", "House/Bedroom/Bedroom/Bedroom Wardrobe", "Szafa", "szafa", "Wysoka, dwudrzwiowa, w rogu przy oknie, pod ścianą z drugimi drzwiami. Na jej boku wisi szkolny mundurek.", parts: new[] { "House/Bedroom/Bedroom/SchoolForm" }),
        F("dsyp", "kosz", "House/Bedroom/Bedroom/BedroomBasket", "Kosz przy szafie", "kosz", "Wysoki, na podłodze, między szafą a toaletką."),
        F("dsyp", "toaletka", "House/Bedroom/Bedroom/Bedroom MUTable", "Toaletka z lusterkiem", "toaletka", "Pod ścianą z drugimi drzwiami, obok nich, bliżej okna. Na blacie lusterko, lampka, kosmetyki i wazonik z kwiatem.", parts: new[] { "House/Bedroom/Bedroom/Bedroom MUTable Mirror", "House/Bedroom/Bedroom/Bedroom TumbLamp 2", "House/Bedroom/Bedroom/MakeUpTableStaff", "House/Bedroom/Bedroom/TableFlower" }),
        F("dsyp", "taboret", "House/Bedroom/Bedroom/Bedroom MUTableSeat", "Taboret przy toaletce", "taboret", "Okrągły, przed toaletką."),
        F("dsyp", "szafka_narzedzia", "House/Bedroom/Bedroom/BedroomCornerTumb", "Szafka w rogu z narzędziami", "szafka z narzędziami", "W rogu, po drugiej stronie tych samych drzwi co toaletka. Na niej roślina, pudełka, palnik, śrubokręt, klej, kable i śrubki.", parts: new[] { "House/Bedroom/Bedroom/Plant 1", "House/Bedroom/Bedroom/BedroomBox 2", "House/Bedroom/Bedroom/BedroomBox 2 (1)", "House/Bedroom/Bedroom/Blowtorch", "House/Bedroom/Bedroom/ScrewDriver", "House/Bedroom/Bedroom/Glue", "House/Bedroom/Bedroom/Wires 1", "House/Bedroom/Bedroom/Wires 2", "House/Bedroom/Bedroom/Bolts" }),
        F("dsyp", "stol", "House/Bedroom/Bedroom/Table MehMita/Table", "Stół z urządzeniem", "stół z urządzeniem", "Długi, metalowy, pod ścianą naprzeciw okna, zastawiony czerwonym urządzeniem: skaner, gniazda baterii, karty i kable. Na brzegu róże w wazonie, nad stołem półka z książkami i radiem.", parts: new[] { "House/Bedroom/Bedroom/Table MehMita/Scanner", "House/Bedroom/Bedroom/Table MehMita/GraphicCards", "House/Bedroom/Bedroom/Table MehMita/BataryServer 1", "House/Bedroom/Bedroom/Table MehMita/BlockBatary 1", "House/Bedroom/Bedroom/Table MehMita/Table Decor", "House/Bedroom/Bedroom/Table MehMita/Wires", "House/Bedroom/Bedroom/Table MehMita/Tape", "House/Bedroom/Bedroom/Roses", "House/Bedroom/Bedroom/Bedroom Shelves 1", "House/Bedroom/Bedroom/Bedroom Books", "House/Bedroom/Bedroom/Recorder" }),
        F("dsyp", "platforma", "House/Bedroom/Bedroom/Table MehMita/Portal", "Okrągła platforma przy stole", "okrągła platforma", "Różowa, płaska i okrągła, na podłodze przy końcu stołu z urządzeniem, od strony drzwi do salonu, połączona z nim grubymi kablami. Da się na nią wejść."),
        F("dsyp", "fotel", "House/Bedroom/Bedroom/BedroomChair", "Fotel z poduszką", "fotel", "W rogu przy drzwiach do salonu, między nimi a stołem z urządzeniem; obok okrągły stolik z lampką.", parts: new[] { "House/Bedroom/Bedroom/CozyPillows 2" }, yield: new[] { "Interactive JustSit", "Interactive Sit" }),
        F("dsyp", "stolik", "House/Bedroom/Bedroom/BedroomMiniTable", "Okrągły stolik z lampką", "okrągły stolik", "Mały, przy fotelu, między nim a drzwiami do salonu.", parts: new[] { "House/Bedroom/Bedroom/Bedroom TumbLamp 3" }),
        F("dsyp", "szafka_waska", "House/Bedroom/Bedroom/TumbBedroom", "Wąska szafka przy drzwiach do salonu", "wąska szafka", "Pod ścianą z drzwiami do salonu, po stronie okna; obok na podłodze pudełka.", parts: new[] { "House/Bedroom/Bedroom/BedroomBoxes" }),
        F("dsyp", "biurko", "House/Bedroom/Bedroom/Bedroom ComputerTable", "Biurko z komputerem", "biurko", "W rogu przy oknie, pod ścianą z drzwiami do salonu. Na nim monitor, klawiatura, myszka, słuchawki i budzik; obok kosz na śmieci.", parts: new[] { "House/Bedroom/Bedroom/PC", "House/Bedroom/Bedroom/PC Monitor", "House/Bedroom/Bedroom/PC Keyboard", "House/Bedroom/Bedroom/PC Mouse", "House/Bedroom/Bedroom/PC EarsListener", "House/Bedroom/Bedroom/BedroomSleepClocks", "House/Bedroom/Bedroom/Bedroom TableLamp", "House/Bedroom/Bedroom/Discketa", "House/Bedroom/Bedroom/Bedroom TrashBucket", "House/Bedroom/Bedroom/BedroomPCcarpet" }),
        F("dsyp", "krzeslo", "House/Bedroom/Bedroom/ChairPC", "Krzesło przy biurku", "krzesło przy biurku", "Obrotowe, przed biurkiem."),
        F("dsyp", "polki", "House/Bedroom/Bedroom/Bedroom Cube Shelves 1", "Półki nad biurkiem", "półki nad biurkiem", "Na ścianie nad biurkiem, z pudełkami i kaktusem.", parts: new[] { "House/Bedroom/Bedroom/Bedroom ShelvesBoxes 2", "House/Bedroom/Bedroom/Cactus" }),
        F("dsyp", "polka_drzwi", "House/Bedroom/Bedroom/Bedroom Cube Shelves 2", "Półka przy drzwiach do salonu", "półka przy drzwiach", "Na ścianie nad fotelem i stolikiem, z pudełkami i książkami.", parts: new[] { "House/Bedroom/Bedroom/Bedroom ShelvesBoxes 1", "House/Bedroom/Bedroom/Bedroom Books 2" }),
        F("dsyp", "okno", "House/Bedroom/Bedroom/Windows Bedroom", "Okno nad łóżkiem", "okno", "Nad wezgłowiem. Na parapecie roślina, pluszowy miś i wentylator.", parts: new[] { "House/Bedroom/Bedroom/Bedroom Curtains", "House/Bedroom/Bedroom/Plant 2", "House/Bedroom/Bedroom/Teddy", "House/Bedroom/Bedroom/RoomFan", "House/Bedroom/Bedroom/BedroomWindowStaff" }),

        F(Location7Furniture.Hidden, "gitara_grupa", "House/Bedroom/Bedroom/Guitar", "Gitara", "gitara", "Gitara."),
        F(Location7Furniture.Hidden, "stol_grupa", "House/Bedroom/Bedroom/Table MehMita", "Stół", "stół", "Stół."),
        F(Location7Furniture.Hidden, "drzwi_rama", "#4/House/Main/RoomDoorCage Exit", "Drzwi", "drzwi", "Drzwi."),

        F("dlaz", "umywalka", "#4/House/Toilet/Bathroom Sink", "Umywalka z lustrem", "umywalka z lustrem", "Na szafce, pod ścianą po prawej od wejścia. Nad nią lustro i lampka, na brzegu kubek ze szczoteczkami.", parts: new[] { "#4/House/Toilet/Bathroom SinkMirror", "#4/House/Toilet/ToothBrushesCup", "#4/House/Toilet/SoapsBox 5", "#4/House/Toilet/BathroomSinkCup", "#4/House/Toilet/TowelTwisted 1", "#4/House/Toilet/Bathroom Lamp 3", "#4/House/Toilet/MirrorToilet" }),
        F("dlaz", "szafka", "#4/House/Toilet/Scarf", "Szafka obok umywalki", "szafka obok umywalki", "Wysoki regał w rogu przy drzwiach, po prawej od wejścia: na dole otwarte półki z plastikową miską, u góry szafka z drzwiczkami, na wierzchu roślina.", parts: new[] { "#4/House/Toilet/Scarf/Door", "#4/House/Toilet/WashPlasticBasket 1", "#4/House/Toilet/RoomPlant 1" }),
        F("dlaz", "kosz", "#4/House/Toilet/WashBasket", "Kosz na pranie", "kosz na pranie", "Okrągły, tuż przy drzwiach, po prawej od wejścia. Na wierzchu leży ubranie.", parts: new[] { "#4/House/Toilet/WashPlasticBasket Cloth" }),
        F("dlaz", "prysznic", "#4/House/Toilet/Shower", "Kabina prysznicowa", "kabina prysznicowa", "Narożna, ze szklanymi ściankami, w rogu naprzeciw wejścia, po prawej."),
        F("dlaz", "sedes", "#4/House/Toilet/Toilet", "Sedes", "sedes", "Ze spłuczką, w rogu naprzeciw wejścia, po lewej. Obok szczotka, na ścianie papier, wysoko półeczka z rośliną.", parts: new[] { "#4/House/Toilet/ToiletBrush", "#4/House/Toilet/Toilet Paper", "#4/House/Toilet/BathroomShelves 4", "#4/House/Toilet/ShelvesPlant 3", "#4/House/Toilet/ToiletCarpet" }),
        F("dlaz", "pralka", "#4/House/Toilet/WashMachine", "Pralka", "pralka", "Z okrągłym okienkiem, tuż po lewej od wejścia."),
        F("dlaz", "regal", "#4/House/Toilet/BathroomShelves", "Regał nad pralką", "regał nad pralką", "Wąski i wysoki, przy ścianie z drzwiami, nad pralką. Na półkach miska, ręcznik, kosmetyki i gumowe kaczki.", parts: new[] { "#4/House/Toilet/WashPlasticBasket 2", "#4/House/Toilet/SoapsBox 3", "#4/House/Toilet/SoapsBox 4", "#4/House/Toilet/TowelTwisted 3" }),
        F("dlaz", "niska_szafka", "#4/House/Toilet/BathroomShelves 2", "Niska szafka z półkami", "niska szafka", "Pod ścianą po lewej, między pralką a sedesem. Na półkach ręcznik, pudełka i kosmetyki, nad nią obrazek.", parts: new[] { "#4/House/Toilet/Box 1", "#4/House/Toilet/SoapsBox 2", "#4/House/Toilet/TowelTwisted 2", "#4/House/Toilet/BathroomPicture", "#4/House/Toilet/SoapsBox 1", "#4/House/Toilet/ShelvesPlant 2" }),
        F("dlaz", "suszarka", "#4/House/Toilet/Bathroom TowelTubes", "Suszarka na ręczniki", "suszarka na ręczniki", "Rurowa, na ścianie naprzeciw wejścia, między kabiną a sedesem; pod nią niska półeczka.", parts: new[] { "#4/House/Toilet/BathroomShelves 3" }),
        F("dlaz", "kratka", "#4/House/Toilet/Bathroom Vents", "Kratka wentylacyjna", "kratka wentylacyjna", "Duża, nisko na ścianie po lewej, przykręcona czterema śrubami."),
        F("dlaz", "kaczki", "#4/House/Toilet/Duck 31", "Gumowe kaczki", "gumowe kaczki", "Wszędzie: rząd na podłodze przy szafce, na umywalce, na półkach regału nad pralką, na niskiej szafce, w kabinie prysznicowej jedna duża. Kilkadziesiąt.", parts: new[] { "#4/House/Toilet/Duck 1", "#4/House/Toilet/Duck 2", "#4/House/Toilet/Duck 3", "#4/House/Toilet/Duck 4", "#4/House/Toilet/Duck 5", "#4/House/Toilet/Duck 6", "#4/House/Toilet/Duck 7", "#4/House/Toilet/Duck 8", "#4/House/Toilet/Duck 9", "#4/House/Toilet/Duck 10", "#4/House/Toilet/Duck 11", "#4/House/Toilet/Duck 12", "#4/House/Toilet/Duck 13", "#4/House/Toilet/Duck 14", "#4/House/Toilet/Duck 15", "#4/House/Toilet/Duck 16", "#4/House/Toilet/Duck 17", "#4/House/Toilet/Duck 18", "#4/House/Toilet/Duck 19", "#4/House/Toilet/Duck 20", "#4/House/Toilet/Duck 21", "#4/House/Toilet/Duck 22", "#4/House/Toilet/Duck 23", "#4/House/Toilet/Duck 24", "#4/House/Toilet/Duck 25", "#4/House/Toilet/Duck 26", "#4/House/Toilet/Duck 27", "#4/House/Toilet/Duck 28", "#4/House/Toilet/Duck 29", "#4/House/Toilet/Duck 30", "#4/House/Toilet/Duck 32", "#4/House/Toilet/Duck 33", "#4/House/Toilet/Duck 34", "#4/House/Toilet/Duck 35", "#4/House/Toilet/Duck 36", "#4/House/Toilet/BathDuck" }),

        F("dsalon", "kanapa", "#4/House/Main/Sofa", "Duża kanapa", "duża kanapa", "Z poduszkami, na środku salonu, przodem do telewizora.", parts: new[] { "#4/House/Main/SofaPillowsAndCover" }),
        F("dsalon", "telewizor", "#4/House/Main/TVTumb", "Telewizor na szafce", "telewizor", "Duży telewizor na niskiej szafce pod ścianą z oknami, między oknami. W szafce konsola, nad telewizorem półka z głośnikami, wyżej zegar.", parts: new[] { "#4/House/Main/TV", "#4/House/Main/TVConsole", "#4/House/Main/GameConcole", "#4/House/Main/Loudspeakers", "#4/House/Main/Books1", "#4/House/Main/Folders3", "#4/House/Main/HallWallClocks", "#4/House/Main/PlugsSocketsHall" }),
        F("dsalon", "mata", "#4/Игры/Dance/Dance", "Mata do tańca", "mata do tańca", "Na dywanie między kanapą a telewizorem: trzy podświetlane pola, lewe, środkowe i prawe.", yield: new[] { "Interactive Dance" }),
        F("dsalon", "stolik", "#4/House/Main/LivingTable", "Stolik kawowy", "stolik kawowy", "Niski, przy kanapie od strony kuchni. Na nim dwa pady, książki i kubek z długopisami.", parts: new[] { "#4/House/Main/GamepadBlue", "#4/House/Main/GamepadPink", "#4/House/Main/Books3", "#4/House/Main/PenBucket" }),
        F("dsalon", "szafka_kanapa", "#4/House/Main/SofaTumb 1", "Szafka z lampką przy kanapie", "szafka przy kanapie", "Przy końcu kanapy od strony sypialni. Na niej lampka i pudełko.", parts: new[] { "#4/House/Main/BedroomTableLamp", "#4/House/Main/Box 1" }),
        F("dsalon", "fotel", "#4/House/Main/SofaChair", "Fotel", "fotel", "W rogu przy drzwiach do sypialni, od strony przedpokoju; obok lampa stojąca."),
        F("dsalon", "lampa", "#4/House/Main/BigLamp", "Lampa stojąca", "lampa stojąca", "Wysoka, między drzwiami do sypialni a fotelem."),
        F("dsalon", "szafka_fotel", "#4/House/Main/SofaTumb 2", "Szafka z kwiatkiem obok fotela", "szafka obok fotela", "Niska, obok fotela, od strony przedpokoju.", parts: new[] { "#4/House/Main/Plant 3" }),
        F("dsalon", "komoda", "#4/House/Main/LivingRoomBigTumb", "Komoda pod ścianą od sypialni", "komoda", "Obok drzwi do sypialni, od strony okien. Na niej roślina, nad nią zdjęcia.", parts: new[] { "#4/House/Main/Plant 2", "#4/House/Main/HallRoomPictures 1" }),
        F("dsalon", "regal", "#4/House/Main/LivingRoomBookScaff", "Regał z książkami", "regał z książkami", "Wysoki, w rogu między ścianą od sypialni a ścianą z oknami.", parts: new[] { "#4/House/Main/Books4", "#4/House/Main/Folders1" }, yield: new[] { "Interactive Book" }),
        F("dsalon", "stolek", "#4/House/Main/LivingRoomBook Chair", "Niski stołek przy regale", "niski stołek", "Obok regału, z koszykiem i roślinką.", parts: new[] { "#4/House/Main/RotangBox", "#4/House/Main/Plant 1" }),
        F("dsalon", "roslina_okno", "#4/House/Main/LivingRoomPlantTumb1", "Stolik z wazonem pod oknem", "stolik z wazonem", "Mały, okrągły, pod oknem bliżej sypialni. W wazonie kilka gałązek.", parts: new[] { "#4/House/Main/Plant 5" }),
        F("dsalon", "pufa", "#4/House/Main/SofaOttoman", "Pufa pod oknem", "pufa", "Pod oknem bliżej kuchni."),
        F("dsalon", "roslina_pufa", "#4/House/Main/Plant 6", "Wysoka roślina w rogu", "wysoka roślina", "W rogu między ścianą z oknami a ścianą od kuchni."),
        F("dsalon", "kanapa_kuchnia", "#4/House/Main/CornerSofa", "Kanapa pod ścianą od kuchni", "kanapa pod ścianą od kuchni", "Między wysoką rośliną a drzwiami do kuchni.", parts: new[] { "#4/House/Main/Books5" }),
        F("dsalon", "szafka_mala", "#4/House/Main/CornerTumb", "Mała szafka z lampką przy drzwiach do kuchni", "mała szafka z lampką", "Między kanapą a drzwiami do kuchni.", parts: new[] { "#4/House/Main/LittleLamp 1" }),
        F("dsalon", "szafka_dluga", "#4/House/Main/LivingRoomTumb", "Długa szafka z kwiatkiem przy drzwiach do kuchni", "długa szafka z kwiatkiem", "Po drugiej stronie drzwi do kuchni, pod tą samą ścianą.", parts: new[] { "#4/House/Main/Plant 4", "#4/House/Main/HallRoomPictures 4" }),
        F("dsalon", "regalik", "#4/House/Main/MiniShelvesStairs", "Schodkowy regalik", "schodkowy regalik", "Obok długiej szafki, od strony przedpokoju; na nim książki.", parts: new[] { "#4/House/Main/Books6" }),
        F("dsalon", "szafa", "#4/House/Main/ScarfEnterMain", "Szafa w przedpokoju", "szafa w przedpokoju", "Przy drzwiach wejściowych, od strony sypialni; obok stojak na parasole.", parts: new[] { "#4/House/Main/UmbrellaBucket" }),
        F("dsalon", "wieszak", "#4/House/Main/HangingClothes", "Wieszak z ubraniami", "wieszak z ubraniami", "Na ścianie z drzwiami wejściowymi, przy szafie.", parts: new[] { "#4/House/Main/HallwayHanger" }),
        F("dsalon", "szafka_buty", "#4/House/Main/HallwayTumb", "Szafka na buty", "szafka na buty", "W przedpokoju, po drugiej stronie drzwi wejściowych niż szafa; na niej lampka i buty.", parts: new[] { "#4/House/Main/LittleLamp 2", "#4/House/Main/Shoes", "#4/House/Main/ShoesBedroom", "#4/House/Main/Box 2", "#4/House/Main/Box 3", "#4/House/Main/Plant 7" }),
        F("dsalon", "skrzynka", "#4/House/Main/Electrical panel", "Skrzynka elektryczna", "skrzynka elektryczna", "Na ścianie przy drzwiach wejściowych, nad szafką na buty."),
        F("dsalon", "okno_sypialnia", "#4/House/Main/Windows Hall 2", "Okno od strony sypialni", "okno od strony sypialni", "Między regałem a telewizorem."),
        F("dsalon", "okno_kuchnia", "#4/House/Main/Windows Hall 1", "Okno od strony kuchni", "okno od strony kuchni", "Między telewizorem a rogiem z rośliną."),

        F("dkuch", "kuchenka", "#4/House/Kitchen/Kitchen Stove", "Kuchenka", "kuchenka", "W rogu po prawej od wejścia; nad nią okap, obok czajnik.", parts: new[] { "#4/House/Kitchen/Hoods", "#4/House/Kitchen/Kitchen Teapot" }),
        F("dkuch", "blat", "#4/House/Kitchen/Kitchen Headset", "Blat kuchenny z szafkami", "blat z szafkami", "Wzdłuż ściany po prawej, od kuchenki do lodówki, z wiszącymi szafkami u góry. Na blacie deski do krojenia i kwiat w wazonie.", parts: new[] { "#4/House/Kitchen/Kitchen CutBoard 1", "#4/House/Kitchen/Kitchen CutBoard 2", "#4/House/Kitchen/Kitchen CutBoard 3", "#4/House/Kitchen/Kitchen CutBoard 4", "#4/House/Kitchen/Kitchen CutBoard 5", "#4/House/Kitchen/Kitchen CutBoard 6", "#4/House/Kitchen/TableFlower", "#4/House/Kitchen/KitchenBox", "#4/House/Kitchen/Kitchen Decorate" }),
        F("dkuch", "lodowka", "#4/House/Kitchen/Fridge", "Lodówka", "lodówka", "Wysoka, dwudrzwiowa, w rogu naprzeciw wejścia, po prawej.", parts: new[] { "#4/House/Kitchen/Fridge/DoorUp", "#4/House/Kitchen/Fridge/DoorDown" }),
        F("dkuch", "koszyki", "#4/House/Kitchen/TumbVegetablesBuskets", "Regalik z koszami na warzywa", "regalik z koszami", "Obok lodówki, pod ścianą naprzeciw wejścia. Na nim talerz z jabłkami.", parts: new[] { "#4/House/Kitchen/ApplePlate", "#4/House/Kitchen/Kitchen BusketBox" }),
        F("dkuch", "taborety", "#4/House/Kitchen/Kitchen Stool 1", "Trzy taborety pod oknem", "taborety pod oknem", "W rzędzie pod ścianą naprzeciw wejścia, pod półką z książkami i zegarem; obok karton i pluszowy miś.", parts: new[] { "#4/House/Kitchen/Kitchen Stool 3", "#4/House/Kitchen/Kitchen Shelves1", "#4/House/Kitchen/Kitchen Books 1", "#4/House/Kitchen/WallClocks", "#4/House/Kitchen/CardboardBox2", "#4/House/Kitchen/Teddy" }),
        F("dkuch", "szafka_okno", "#4/House/Kitchen/Kitchen TumbWindow", "Szafka pod oknem z różami", "szafka pod oknem", "Niska, pod oknem naprzeciw wejścia, po lewej od taboretów. Na niej róże i zdjęcie w ramce.", parts: new[] { "#4/House/Kitchen/Roses", "#4/House/Kitchen/Kitchen LaceCover 1", "#4/House/Kitchen/Kitchen Pictures 2" }),
        F("dkuch", "roslina", "#4/House/Kitchen/Bigplant2", "Duża roślina", "duża roślina", "W donicy, między szafką pod oknem a małym telewizorem."),
        F("dkuch", "telewizor", "#4/House/Kitchen/Kitchen TV Tumb", "Mały telewizor na szafce", "mały telewizor", "W rogu naprzeciw wejścia, po lewej.", parts: new[] { "#4/House/Kitchen/KitchenTv", "#4/House/Kitchen/Kitchen LaceCover", "#4/House/Kitchen/KitchenPanno" }),
        F("dkuch", "stol", "#4/House/Kitchen/Kitchen Table", "Stół z czterema krzesłami", "stół z krzesłami", "Kuchenny, nakryty obrusem, z solniczką, po lewej stronie kuchni. Wokół cztery krzesła.", parts: new[] { "#4/House/Kitchen/Kitchen Table/Tablecloth", "#4/House/Kitchen/Kitchen Table/Kitchen SaltShaker", "#4/House/Kitchen/Kitchen Chair 1", "#4/House/Kitchen/Kitchen Chair 2", "#4/House/Kitchen/Kitchen Chair 3", "#4/House/Kitchen/Kitchen Chair 4" }),
        F("dkuch", "szafka_lampka", "#4/House/Kitchen/Kitchen Tumb", "Szafka z lampką przy drzwiach", "szafka z lampką", "Pod ścianą z drzwiami do salonu, po lewej od nich, gdy wchodzisz.", parts: new[] { "#4/House/Kitchen/Kitchen LittleLamp" }),
        F("dkuch", "karton", "#4/House/Kitchen/CardboardBox1", "Karton", "karton", "Na podłodze w rogu po lewej od wejścia, obok taboretu z doniczką."),
        F("dkuch", "taboret_doniczka", "#4/House/Kitchen/Kitchen Stool 2", "Taboret z doniczką", "taboret z doniczką", "W rogu po lewej od wejścia; nad nim półka z książkami i rośliną.", parts: new[] { "#4/House/Kitchen/RoomPlant2", "#4/House/Kitchen/Kitchen Shelves2", "#4/House/Kitchen/Kitchen Books 2", "#4/House/Kitchen/ShelvesPlant 1" }),
        F("dkuch", "kosz", "#4/House/Kitchen/TrashBox", "Kosz na śmieci", "kosz na śmieci", "Przy blacie, niedaleko kuchenki."),
        F("dkuch", "plaskie_drzwi", "#4/House/Kitchen/KitchenWallDoor", "Drzwi w ścianie po lewej", "drzwi w ścianie", "Płaskie, w ścianie po lewej od wejścia, za stołem."),
        F("dkuch", "okno", "#4/House/Kitchen/Windows Kitchen", "Okna", "okna", "W ścianie naprzeciw wejścia, nad blatem i nad szafką z różami.", parts: new[] { "#4/House/Kitchen/Kitchen Curtains 1", "#4/House/Kitchen/Kitchen Curtains 2", "#4/House/Kitchen/Kitchen LittleCurtains" }),
    };

    private static FurnitureDef F(string room, string id, string path, string name, string shortName, string describe,
        string[] parts = null, string[] yield = null) => new FurnitureDef
    {
        Id = room + "." + id,
        Room = room,
        Path = path,
        Parts = parts ?? Array.Empty<string>(),
        Name = name,
        Short = shortName,
        Describe = describe,
        YieldTo = yield ?? Array.Empty<string>(),
    }.Texts(Table);
}
#endif
