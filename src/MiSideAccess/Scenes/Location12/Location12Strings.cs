#if FULL
namespace MiSideAccess.Scenes.Location12;

internal static class Location12Strings
{
    internal const string Table = "location12";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["room.korytarz"] = "korytarz|korytarza|korytarzem",

        ["t.girl"] = "Blada dziewczyna",
        ["t.girl_named"] = "Blada Mita",
        ["d.girl"] = "Bardzo blada dziewczyna o długich, jasnobrązowych włosach; grzywka zasłania jej jedno oko. Czarna opaska na szyi, jasna sukienka z guzikami, czarną kokardką pod szyją i ciemnym paskiem przy dole. Długie palce z czarnymi paznokciami, bose stopy.",
        ["a.sits_floor"] = "siedzi na kanapie w salonie",
        ["a.door"] = "stoi w drzwiach i patrzy na ciebie bez wyrazu",
        ["a.chair"] = "siedzi na taborecie w salonie",
        ["a.chair_knife"] = "jest przy taborecie, z nożem w ręku",
        ["a.chase"] = "idzie za tobą z nożem",
        ["a.no_talk"] = "Teraz z nią nie porozmawiasz.",
        ["d.talk_icon"] = "Nad jej głową wisi ikonka rozmowy: Enter otwiera pytania.",
        ["d.give"] = "Enter oddaje jej misia.",
        ["s.distorted"] = "Jej napisy są zniekształcone; mod czyta je zwykłą pisownią.",

        ["oi.teddy"] = "Pluszowy miś",
        ["d.teddy"] = "Mały pluszowy miś na podłodze w rogu sypialni, w szparze między lustrem a szafą.",
        ["oi.exit_door"] = "Drzwi wejściowe (nieobowiązkowe)",
        ["d.exit_door"] = "Drzwi wejściowe domu w przedpokoju salonu, całe w fioletowo-czarnej szachownicy.",
        ["oi.flash"] = "Pendrive (nieobowiązkowe)",
        ["d.flash"] = "Nieobowiązkowe: pendrive do zebrania, jak w poprzednich scenach.",
        ["oi.cartridge"] = "Kaseta (nieobowiązkowe)",
        ["nr.chase_bed"] = "Uwaga: w sypialni, przy biurku, leży jeszcze {0}. Po trzecim pytaniu zacznie się pościg i rzecz zniknie; weź ją przed pytaniami.",
        ["nr.chase_kitchen"] = "Uwaga: w kuchni leży jeszcze {0}. Po trzecim pytaniu zacznie się pościg i rzecz zniknie; weź ją przed pytaniami.",
        ["d.cartridge"] = "Nieobowiązkowe: kaseta do zebrania, jak w poprzednich scenach.",
        ["oi.give"] = "Oddaj misia",
        ["oi.talk"] = "Rozmowa",
        ["door.corridor_locked"] = "Drzwi w głębi sypialni nie ustępują.",

        ["enter.chain"] = "Drewniane drzwi są za twoimi plecami. Jest noc, jesteś w ciemnej części kuchni znajomego domu; w głębi nad blatem świeci lampa. Wiele rzeczy pokrywa fioletowo-czarna szachownica.",
        ["enter.menu"] = "Noc. Stoisz w ciemnej części kuchni znajomego domu, plecami do drewnianych drzwi; w głębi nad blatem świeci lampa. Wiele rzeczy pokrywa fioletowo-czarna szachownica.",
        ["enter.way"] = "Drzwi do salonu są w prawej ścianie, w głębi. Na liście jest Dalsza droga.",

        ["b.hide"] = "Otwierają się drzwi sypialni. Gra chowa cię za kanapą.",
        ["b.cs_crawl"] = "Z sypialni wychodzi na czworakach blada dziewczyna w jasnej sukience.",
        ["b.cs_sniff"] = "Dziewczyna wysuwa głowę zza kanapy tuż przy tobie i węszy przy podłodze.",
        ["b.cs_sit"] = "Blada dziewczyna siada w fotelu w rogu salonu.",
        ["b.cs_mita"] = "Podchodzi do niej Mita i nachyla się nad nią.",
        ["b.cs_knife"] = "Mita idzie z nożem w ręku do drzwi wejściowych.",
        ["b.cs_exit"] = "Mita rozgląda się i wychodzi.",
        ["b.cs_end"] = "{0}Tuż obok na kanapie siedzi już blada dziewczyna i zgrzyta zębami.",

        ["b.stands_door"] = "{0}Otwierają się drzwi, a w nich stoi blada dziewczyna i patrzy na ciebie bez wyrazu.",
        ["s.wait_turn"] = "Gra czeka, aż spojrzysz na drzwi. G zwraca tam wzrok.",
        ["s.tp_wait"] = "Gra czeka, aż za twoimi plecami zrobi się wolne miejsce: stoisz tyłem tuż przy {0}. Dalsza droga prowadzi kawałek dalej, tam, gdzie za plecami jest dość miejsca.",
        ["s.tp_wait_wall"] = "ścianie",
        ["s.tp_wait_thing"] = "meblu",
        ["s.tp_wait_her"] = "Gra czeka, aż odsuniesz się od niej: stoisz za blisko. Dalsza droga prowadzi kawałek dalej, tam, gdzie za plecami jest dość miejsca.",
        ["s.tp_wait_none"] = "Gra czeka, aż za twoimi plecami zrobi się wolne miejsce. Mod nie znalazł takiego miejsca w kuchni; odejdź od ściany na środek kuchni, przodem do drzwi.",
        ["b.dark"] = "Gaśnie światło.",
        ["b.dark_bedroom"] = "Światło gaśnie; zapada ciemność. Gra przenosi cię z powrotem do kuchni, przodem do drzwi salonu.",
        ["b.light"] = "Światło wraca. {0}Tuż obok stoi już blada dziewczyna z ogromną głową.",
        ["b.spiders_door"] = "{0}Na drzwiach w głębi siedzą cztery wielkie pająki z czaszkami zamiast ciał.",

        ["b.teddy_taken"] = "Bierzesz misia do ręki.",
        ["s.frozen"] = "Nie możesz się ruszyć, tylko rozglądać. Gra czeka, aż spojrzysz na głowę; G zwraca tam wzrok.",
        ["b.head"] = "{0}Tuż obok wisi ogromna głowa; jej szyja ciągnie się przez cały pokój od drzwi salonu.",
        ["b.head_hides"] = "Głowa cofa się przez drzwi do salonu i znika.",
        ["frozen.hold"] = "Nie możesz się ruszyć, tylko rozglądać. G zwraca wzrok tam, gdzie gra czeka.",
        ["frozen.f1"] = "Stoisz z misiem w ręku i nie możesz się ruszyć; gra czeka na spojrzenie. G zwraca wzrok.",
        ["frozen.g"] = "Wzrok tam, gdzie gra czeka.",

        ["b.give"] = "Oddajesz misia. Blada dziewczyna bierze go w ręce.",
        ["s.questions"] = "Gra czeka na pytania: trzeba zadać trzy z sześciu, a po każdej odpowiedzi okno wraca.",
        ["b.ape"] = "Dziewczyna szarpie głową na boki.",
        ["b.spider"] = "Zza jej głowy wyłazi na ścianę wielki pająk.",
        ["b.picture"] = "Pająk znika w obrazie, a obraz zmienia się w szachownicę.",

        ["b.knife"] = "{0}Dziewczyna wyrywa nóż z misia.",
        ["b.chase"] = "{0}Dziewczyna wstaje i rusza na ciebie z nożem.",
        ["s.chase_auto"] = "Automat prowadzi cię przez dom; Shift z Home go zatrzymuje i wznawia.",
        ["s.chase_manual"] = "Automat jest wyłączony; Shift z Home go włącza.",
        ["b.tp1"] = "Nagle jest pod drzwiami w głębi sypialni.",
        ["b.tp2"] = "Nagle jest w salonie.",
        ["b.tp3"] = "Znów jest pod drzwiami w głębi sypialni.",
        ["b.tp_short"] = "Nagle zmieniła miejsce.",
        ["b.caught"] = "Dopada cię i dźga zakrwawionym nożem. Ciemność. Stoisz w salonie, a ona znów rusza od taboretu.",
        ["b.caught_px"] = "Dopada cię i dźga nożem; krew na ostrzu jest zamazana pikselami. Ciemność. Stoisz w salonie, a ona znów rusza od taboretu.",
        ["b.caught_short"] = "Złapała cię. Znów w salonie; ona rusza od taboretu.",
        ["b.spiders_run"] = "Pająki uciekły z drzwi w głębi sypialni.",
        ["b.kick"] = "Pająki spod drzwi rzucają się na ciebie i odpychają cię w tył.",
        ["b.corridor"] = "Długi, ciemny korytarz; na końcu czerwone światło.",
        ["chase.hold_auto"] = "Pościg prowadzi automat. Shift z Home go zatrzymuje.",
        ["chase.hold_manual"] = "Pościg bez automatu: biegniesz sam. Shift z Home włącza automat.",
        ["chase.controls"] = "Strzałki i Shift do biegu jak zwykle; Shift z Home włącza i wyłącza automat.",
        ["chase.f1"] = "Pościg. {0} Ona jest {1} za tobą.",
        ["chase.f1_auto"] = "Automat prowadzi.",
        ["chase.f1_manual"] = "Automat wyłączony.",
        ["chase.auto_on"] = "Automat włączony.",
        ["chase.auto_off"] = "Automat zatrzymany. Biegniesz sam.",
        ["chase.pre"] = "Za chwilę zacznie się pościg. Automat ustawia cię w salonie przed drzwiami sypialni, przodem do niej.",

        ["way.arrived_door"] = "Jesteś przy drzwiach. Shift z Enter przez nie przechodzi.",
        ["way.arrived_wall"] = "Stoisz w kuchni i patrzysz na jej dalszą ścianę.",
        ["way.arrived_zone"] = "Jesteś na miejscu.",
        ["way.arrived_use"] = "Jesteś przy niej. Shift z Enter albo Enter na postaci.",
        ["way.arrived_teddy"] = "Jesteś przy misiu. Shift z Enter albo Enter go bierze.",
        ["way.arrived_tp"] = "Za plecami jest teraz dość miejsca; gra powinna ruszyć dalej.",
        ["way.wait_game"] = "Gra prowadzi tę chwilę sama; trzeba poczekać.",
        ["way.wait_tp"] = "Gra czeka, aż za twoimi plecami zrobi się wolne miejsce; mod jeszcze go szuka.",
        ["way.wait_look"] = "Gra czeka, aż spojrzysz na postać w drzwiach. Patrzysz tam teraz.",
        ["way.wait_chase"] = "Pościg prowadzi automat.",

        ["b.exit_door"] = "Szarpiesz drzwi wejściowe; wyrywają się i odlatują. Wyjścia tędy nie ma.",

        ["pause.restart"] = "Kontynuuj wraca na początek tej sceny, do kuchni.",

        ["item.teddy"] = "pluszowy miś",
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
