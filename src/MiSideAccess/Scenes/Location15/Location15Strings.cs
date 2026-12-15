#if FULL
namespace MiSideAccess.Scenes.Location15;

internal static class Location15Strings
{
    internal const string Table = "location15";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["room.klatka"] = "klatka|klatki|klatką",
        ["room.przedsionek"] = "mały pokój|małego pokoju|małym pokojem",
        ["room.rdzen"] = "pokój z rdzeniem|pokoju z rdzeniem|pokojem z rdzeniem",
        ["t.mita"] = "Mita",

        ["oi.flash"] = "Pendrive (nieobowiązkowe)",
        ["oi.cartridge"] = "Kaseta (nieobowiązkowe)",
        ["oi.lever"] = "Dźwignia",
        ["oi.console"] = "Konsola",
        ["oi.pc"] = "Komputer przy ścianie monitorów",
        ["oi.front"] = "Drzwi wejściowe",
        ["oi.wardrobe"] = "Drzwiczki szafy",
        ["d.flash"] = "Mały pendrive. Rzecz nieobowiązkowa.",
        ["d.cartridge"] = "Kaseta do konsoli. Rzecz nieobowiązkowa.",
        ["d.lever"] = "Duża dźwignia na prawo od konsoli.",
        ["d.console"] = "Konsola na podeście, na wprost wejścia.",
        ["d.pc"] = "Komputer z klawiaturą przed ścianą monitorów; na głównym ekranie pole na numer.",
        ["d.front"] = "Ciemnobrązowe drzwi wejściowe w przedpokoju, obok skrzynki elektrycznej.",

        ["a.cage"] = "stoi przy klatce",
        ["a.follow"] = "idzie za tobą",
        ["a.stand"] = "stoi",
        ["a.sit"] = "siedzi na kanapie przy wejściu do rdzenia",
        ["a.sit_bed"] = "siedzi w sypialni",
        ["a.kitchen"] = "siedzi przy stole w kuchni z herbatą",
        ["a.no_talk"] = "Gra nie pozwala teraz z nią rozmawiać.",
        ["d.mita"] = "Długie rozpuszczone ciemne włosy z czerwoną spinką, czerwony sweter, niebieska spódnica i czerwone pończochy z paskami u góry.",
        ["d.mita_day"] = "Ciemne włosy z czerwoną opaską, związane przy uszach w dwa kucyki białymi kwiatami; czerwony sweter, niebieska spódnica i czerwone pończochy z paskami u góry.",
        ["s.follow"] = "Mita idzie za tobą.",

        ["b.wake"] = "Budzisz się w piwnicy, na podłodze zamkniętej klatki.",
        ["s.lights"] = "Za kratami zapala się światło.",
        ["s.cage_mita"] = "Do krat podchodzi Mita.",
        ["b.lock"] = "Mita otwiera kłódkę.",
        ["b.unlock"] = "Mita odeszła, a klatka jest otwarta.",
        ["b.red"] = "Salon robi się czerwony. {0}Drzwi łazienki rozbłyskują przy każdym uderzeniu.",
        ["km.bath1"] = "W drzwiach stoi Mita z nożem. Trzyma za włosy odciętą głowę tej, która cię uwolniła.",
        ["km.bath2"] = "Głowa uderza cię i przewraca. Leży przy twojej twarzy, patrzy na ciebie i się uśmiecha.",
        ["km.bath3"] = "Z łazienki wypada ciało Mity bez głowy, prosto w kałużę krwi.",
        ["km.bath3_censor"] = "Z łazienki wypada ciało Mity bez głowy, zamazane pikselami.",
        ["b.vanish"] = "Ciało, głowa i krew migoczą i znikają, a czerwone światło gaśnie.",
        ["s.look_wait"] = "Gra czeka, aż spojrzysz w miejsce, które wskazuje Dalsza droga.",
        ["b.bedroom_mita"] = "W sypialni siedzi taka sama Mita, cała i zdrowa.",
        ["s.hands"] = "Bierzesz ją za ręce.",
        ["b.items"] = "W jej dłoniach leżą pierścień i kartka.",
        ["b.ring_on"] = "Wkładasz pierścień na palec; rozbłyskuje zielono.",
        ["b.paper"] = "Bierzesz kartkę z odręcznymi cyframi; przy konsoli poda je F3.",
        ["s.help"] = "Pomagasz jej wstać.",
        ["item.paper"] = "Kartka z cyframi: u góry zero zero kropka dziewięćdziesiąt osiem; niżej, podkreślone, pięć sześć siedem siedem zero dziewięć osiem",
        ["item.ring"] = "Pierścień na palcu",
        ["c.paper"] = "Do ekranu konsoli przyklejona jest kartka: u góry zero zero kropka dziewięćdziesiąt osiem; niżej, podkreślone, pięć sześć siedem siedem zero dziewięć osiem.",
        ["b.front_auto"] = "{0}Drzwi wejściowe otwierają się same. Za nimi mały pokój, a dalej rdzeń.",
        ["b.core_wake"] = "{0}Drzwi się zamykają, a postać w komorze pod sufitem się podnosi.",
        ["s.lever"] = "Opuszczasz dźwignię.",
        ["b.core_down"] = "{0}Postać z komory schodzi na podłogę.",
        ["b.throw"] = "Postać chwyta cię i rzuca przez całą halę.",
        ["b.day"] = "Lądujesz w salonie. Za oknami jest dzień.",
        ["s.ring"] = "Na pierścieniu świeci napis {0}.",
        ["s.ring_plain"] = "Patrzysz na pierścień na palcu.",
        ["s.tea"] = "{0}Przy stole siedzi Mita z filiżanką.",
        ["b.wall"] = "Za drzwiami jest tylko ściana z płytami obwodów.",
        ["b.behind"] = "Gra czeka, aż spojrzysz za siebie. Dalsza droga obróci tam twój wzrok.",
        ["b.white"] = "Za drzwiami jest tylko białe światło.",
        ["b.hug"] = "Mita cię przytula.",
        ["b.watch"] = "Mita pokazuje stoper: sto procent, gotowe.",
        ["b.scratch"] = "Mita zdrapuje z twarzy jakby maskę, płatek po płatku.",
        ["b.red_end"] = "Salon robi się czerwony.",
        ["km.face1"] = "Mita zrzuca długie włosy jak perukę; jedno oko świeci jej na czerwono.",
        ["km.face2"] = "W prawej ręce trzyma zakrwawiony nóż.",
        ["b.white_end"] = "Drzwi domu się zamykają i wszystko zalewa biel.",

        ["s.warn_lever"] = "Pendrive z konsoli nie trafił do kolekcji, a konsola jest już nieczynna: w tym przejściu go nie weźmiesz. Wróci przy następnym wczytaniu tego rozdziału.",
        ["s.warn_exit"] = "Dalsza droga prowadzi teraz do drzwi wejściowych; za nimi gra nie wraca już do pokoi domu. Zostaje tam: {0}.",
        ["s.warn_flash"] = "pendrive w sypialni",
        ["s.warn_cart"] = "kaseta na stole w piwnicy",

        ["way.wait_game"] = "Gra prowadzi tę chwilę sama; Dalsza droga pojawi się, gdy gra pozwoli iść.",
        ["way.wait_key"] = "Gra czeka na klawisz z prośby na ekranie.",
        ["way.arrived_zone"] = "Jesteś na miejscu.",
        ["way.arrived_cage"] = "Jesteś przy drzwiczkach klatki. Shift z Enter przechodzi, pchając je.",
        ["way.arrived_door"] = "Jesteś przy drzwiach. Shift z Enter przechodzi.",
        ["way.arrived_look"] = "Patrzysz tam, gdzie gra czeka na spojrzenie.",
        ["way.arrived_thing"] = "Jesteś przy tej rzeczy. Enter jej używa.",

        ["id.intro"] = "Siedzisz przed ścianą monitorów. Na głównym ekranie pole numeru, a pod nim rząd przycisków: cyfry od zera do dziewięciu i R. Na dwunastu mniejszych ekranach wpisy z imieniem i numerem. Cyfry wpisujesz z górnego rzędu klawiatury; strzałki w lewo i w prawo wybierają przycisk, E albo Enter go naciska, Q wstaje. Page Up i Page Down czytają mniejsze ekrany po kolei, Home powtarza bieżący, F1 mówi stan pola. Shift z Enterem dwa razy w ciągu dziesięciu sekund: automat dokończy wpisywanie.",
        ["id.hold"] = "Ekrany z numerami: cyfry wpisują, strzałki wybierają przycisk, E albo Enter naciska, Q wstaje. Page Up i Page Down czytają mniejsze ekrany, F1 stan pola.",
        ["id.screen"] = "Ekran {0} z {1}: {2}.",
        ["id.field"] = "Pole numeru: {0}. Wybrany przycisk: {1}.",
        ["id.empty"] = "puste",
        ["id.typed"] = "Wpisane: {0}.",
        ["id.full"] = "Pole jest pełne; R je czyści.",
        ["id.back"] = "Backspace tu nic nie robi; pole czyści przycisk R.",
        ["id.btn_r"] = "R, czyszczenie pola",
        ["id.wrong"] = "Ten numer nie pasuje; pole jest pełne i nie przyjmie więcej cyfr. Żeby je wyczyścić, wybierz R strzałkami i naciśnij E albo Enter.",
        ["id.ok"] = "Na głównym ekranie pojawia się znak zgody i ikona wyjścia. Gra zaraz cię podniesie.",
        ["id.none"] = "Ekrany jeszcze się nie włączyły.",
        ["id.auto_ask"] = "Automat ekranów: naciśnij Shift z Enterem jeszcze raz w ciągu dziesięciu sekund.",
        ["id.auto_go"] = "Automat wpisuje numer.",
        ["id.auto_never"] = "Automat jest wyłączony ustawieniem PuzzleAutoSolve.",

        ["pause.part1"] = "Kontynuuj wraca do klatki na początku tej części gry.",
        ["pause.part2"] = "Kontynuuj wraca do cichego zapisu w pokoju z rdzeniem.",
        ["silent"] = "Gra po cichu zapisała postęp, bez okienka. Od teraz Kontynuuj wraca do pokoju z rdzeniem.",
        ["b.resume"] = "Jesteś w pokoju z rdzeniem, przy konsoli. Gra czeka, aż wejdziesz przed rdzeń; Dalsza droga tam prowadzi.",

        ["s.and"] = " i ",
    };

    public static string Get(string key) => Localization.Lang.Lookup(Table, key, T);

    public static string F(string key, params object[] a)
    {
        string s = Get(key);
        if (s == null) return null;
        try { return string.Format(s, a); } catch { return s; }
    }

    public static RoomInfo Room(string key, string roomKey)
    {
        var p = (Get(key) ?? roomKey).Split('|');
        return new RoomInfo { Key = roomKey, Nominative = p[0], Genitive = p.Length > 1 ? p[1] : p[0], Instrumental = p.Length > 2 ? p[2] : p[0] };
    }
}
#endif
