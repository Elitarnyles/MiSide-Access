#if FULL
namespace MiSideAccess.Scenes.Location19;

internal static class GlitchText
{
    internal const string Table = "location19glitch";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["kick"] = "Ręka tkwi w kuli. Na ekranie pionowy pasek z rysunkiem myszy: gra czeka na ruch myszą w dół, do siebie. Enter zrobi ten ruch.",
        ["kick.hold"] = "Gra czeka na ruch myszą w dół; Enter go zrobi.",
        ["kick.go"] = "Ruch myszą w dół.",
        ["kick.busy"] = "Ruch już trwa.",
        ["finish.wait"] = "Obraz bieleje; za chwilę wrócisz do domu.",
        ["hold"] = "Trwa minigra przy błędzie; F1 mówi, co widać.",
        ["auto.ask"] = "Automat dokończy zagadkę ruchami ręki. Naciśnij Shift z Enterem jeszcze raz w ciągu 10 sekund.",
        ["auto.go"] = "Automat kończy zagadkę.",
        ["auto.busy"] = "Automat pracuje.",
        ["auto.off"] = "Automat zagadek jest wyłączony w ustawieniach (PuzzleAutoSolve).",
        ["auto.fail"] = "Automat nie dał rady; spróbuj sam albo jeszcze raz Shift z Enterem.",
        ["edge"] = "Dalej się nie da.",
        ["reach.fail"] = "Ręka nie sięga; spróbuj jeszcze raz.",
        ["dir.far"] = "dalej",
        ["dir.near"] = "bliżej",
        ["dir.right"] = "w prawo",
        ["dir.left"] = "w lewo",

        ["desc.more"] = "Dwa razy F1: opis i sterowanie.",

        ["g1.weight"] = "Obraz zmienia się całkowicie: ręka weszła w błąd. To zagadka bez limitu czasu: działo, tarcza i pięć świecących punktów między nimi.",
        ["g1.desc"] = "Ciemna przestrzeń z gwiazdami; z lewej działo, z prawej tarcza, między nimi pięć świecących punktów w rzędzie, każdy na krótkiej szynie biegnącej w głąb. Działo strzela samo co trzy sekundy; strzał leci w prawo, a na każdym punkcie, przez który przejdzie, skręca. Po strzale przez chwilę widać jego tor.",
        ["g1.controls"] = "Strzałki w lewo i w prawo albo Page Up i Page Down wybierają punkt, Enter go bierze i puszcza, strzałki w górę i w dół przesuwają trzymany punkt o pół centymetra dalej albo bliżej, z Shiftem o dwa centymetry. F1 mówi stan. Shift z Enterem dwa razy: automat.",
        ["g1.controls_noauto"] = "Strzałki w lewo i w prawo albo Page Up i Page Down wybierają punkt, Enter go bierze i puszcza, strzałki w górę i w dół przesuwają trzymany punkt o pół centymetra dalej albo bliżej, z Shiftem o dwa centymetry. F1 mówi stan.",
        ["g1.hold"] = "Zagadka z działem: strzałki i Enter; F1 mówi stan.",
        ["g1.short"] = "Strzałki w lewo i w prawo wybierają punkt, Enter go bierze i puszcza, strzałki w górę i w dół przesuwają trzymany punkt. F1 mówi stan, dwa razy F1 całe sterowanie.",
        ["g1.point"] = "Punkt {0}",
        ["g1.select"] = "Punkt {0}, {1}.",
        ["g1.held_mark"] = " (trzymasz go)",
        ["g1.take"] = "Trzymasz punkt {0}.",
        ["g1.drop"] = "Puszczasz punkt {0}.",
        ["g1.not_held"] = "Najpierw weź punkt Enterem.",
        ["g1.pos"] = "{0} {1} niż linia działa",
        ["g1.pos0"] = "na wysokości lufy działa",
        ["g1.fits"] = "Pasuje do linii ostatniego strzału.",
        ["g1.off"] = "Linia ostatniego strzału biegnie {0} {1}.",
        ["g1.not_reached"] = "Ostatni strzał tu nie doszedł: minął punkt {0}.",
        ["g1.changed"] = "Linia sprzed zmiany: punkt {0} przesunął się od ostatniego strzału; zaczekaj na następny.",
        ["g1.no_shot"] = "Działo jeszcze nie strzeliło.",
        ["g1.overflow"] = "Przy punkcie {0} linia ostatniego strzału biegnie {1} {2} niż koniec jego szyny.",
        ["g1.shot_none"] = "Strzał prosto w tarczę, bez żadnego punktu.",
        ["g1.shot_some"] = "Strzał przez {0}, potem obok.",
        ["g1.shot_all"] = "Strzał przez wszystkie pięć punktów.",
        ["g1.points1"] = "punkt 1",
        ["g1.pointsN"] = "punkty od 1 do {0}",

        ["g2.weight"] = "Obraz zmienia się całkowicie: ręka weszła w błąd. To zagadka bez limitu czasu: świecąca kula na lince i łańcuch {0} przycisków.",
        ["g2.desc"] = "Ciemna przestrzeń z gwiazdami; na podłodze łańcuch {0} okrągłych przycisków biegnący w głąb, ostatni to meta. Przy pierwszym świecąca kula, przywiązana do niego świetlną linką.",
        ["g2.controls"] = "Page Up i Page Down wybierają kulę albo przycisk, Enter bierze i kładzie kulę albo naciska przycisk, strzałki przesuwają trzymaną kulę o dwa centymetry, z Shiftem o dziesięć. F1 mówi stan. Shift z Enterem dwa razy: automat.",
        ["g2.controls_noauto"] = "Page Up i Page Down wybierają kulę albo przycisk, Enter bierze i kładzie kulę albo naciska przycisk, strzałki przesuwają trzymaną kulę o dwa centymetry, z Shiftem o dziesięć. F1 mówi stan.",
        ["g2.hold"] = "Zagadka z kulą: Page Up i Page Down, Enter, strzałki; F1 mówi stan.",
        ["g2.short"] = "Page Up i Page Down wybierają kulę albo przycisk, Enter bierze i kładzie kulę albo naciska przycisk, strzałki przesuwają kulę. F1 mówi stan, dwa razy F1 całe sterowanie.",
        ["g2.meta"] = ", meta",
        ["g2.sel_sphere"] = "Kula, przywiązana do przycisku {0}{1}.",
        ["g2.sel_button"] = "Przycisk {0}{1}: {2}.",
        ["g2.in_circle"] = "; leży w kręgu przycisku {0}",
        ["g2.rel"] = "{0} od kuli",
        ["g2.rel0"] = "tuż przy kuli",
        ["g2.out_reach"] = ", poza zasięgiem ręki",
        ["g2.take"] = "Trzymasz kulę.",
        ["g2.drop"] = "Kładziesz kulę{0}.",
        ["g2.press"] = "Naciskasz przycisk {0}.",
        ["g2.link"] = "Linka przeskoczyła do przycisku {0}.",
        ["g2.no_link"] = "Linka została przy przycisku {0}.",
        ["g2.fits"] = "Kula w kręgu przycisku {0}.",
        ["g2.leash"] = "Dalej linka nie puszcza.",
        ["g2.moved_next"] = "Przycisk {0}: {1}.",
        ["g2.state"] = "Kula przywiązana do przycisku {0} z {1}{2}. {3}",
        ["g2.next"] = "Następny, przycisk {0}: {1}.",

        ["g3.weight"] = "Obraz zmienia się całkowicie: ręka weszła w błąd. To zagadka bez limitu czasu: trzy planety, a na nich pomieszane figury.",
        ["g3.desc"] = "W ciemności krążą trzy planety: w środku planeta w kształcie kuli, wokół niej planeta-gwiazda i planeta-trójkąt. Na każdej pierścień ośmiu małych figur: kule, gwiazdy i trójkąty, pomieszane. Figurę można wziąć i położyć na innym miejscu; położona na zajętym zamienia się z tamtą.",
        ["g3.controls"] = "Strzałki w lewo i w prawo wybierają planetę, w górę i w dół miejsce od 1 do 8, Enter bierze figurę i kładzie ją na wybranym miejscu. Page Up i Page Down przeskakują do figur, które nie pasują do swojej planety. F1 mówi stan. Shift z Enterem dwa razy: automat.",
        ["g3.controls_noauto"] = "Strzałki w lewo i w prawo wybierają planetę, w górę i w dół miejsce od 1 do 8, Enter bierze figurę i kładzie ją na wybranym miejscu. Page Up i Page Down przeskakują do figur, które nie pasują do swojej planety. F1 mówi stan.",
        ["g3.hold"] = "Zagadka z planetami: strzałki, Enter, Page Up i Page Down; F1 mówi stan.",
        ["g3.short"] = "Strzałki wybierają planetę i miejsce, Enter bierze i kładzie figurę, Page Up i Page Down przeskakują do figur, które nie pasują. F1 mówi stan, dwa razy F1 całe sterowanie.",
        ["auto.short"] = "Shift z Enterem dwa razy: automat dokończy zagadkę.",
        ["g3.planet0"] = "planeta w kształcie kuli",
        ["g3.planet1"] = "planeta-gwiazda",
        ["g3.planet2"] = "planeta-trójkąt",
        ["g3.shape0"] = "kula",
        ["g3.shape1"] = "gwiazda",
        ["g3.shape2"] = "trójkąt",
        ["g3.place"] = "{0}, miejsce {1} z 8: {2}{3}.",
        ["g3.fits_mark"] = ", pasuje",
        ["g3.held_mark"] = " (trzymasz ją)",
        ["g3.empty"] = "puste",
        ["g3.take"] = "Trzymasz: {0}.",
        ["g3.put"] = "{0} na miejscu {1}: {2}.",
        ["g3.put_fits"] = "pasuje",
        ["g3.put_not"] = "nie pasuje",
        ["g3.swap"] = " {0} trafia na miejsce, z którego wziąłeś figurę: {1}.",
        ["g3.back"] = "Figura wróciła na swoje miejsce.",
        ["g3.none_bad"] = "Wszystkie figury pasują.",
        ["g3.state"] = "Pasuje: na planecie w kształcie kuli {0} z 8, na planecie-gwieździe {1} z 8, na planecie-trójkącie {2} z 8.{3}",
        ["g3.state_held"] = " Trzymasz: {0}.",

        ["win"] = "Zagadka rozwiązana: obraz bieleje i ręka wraca z błędu.",

        ["g4.weight_auto"] = "Obraz zmienia się całkowicie: ręka weszła w błąd. Strzelanka na czas; automat gra za ciebie, nic nie naciskaj. Shift z Home go zatrzymuje.",
        ["g4.weight_off"] = "Obraz zmienia się całkowicie: ręka weszła w błąd. Strzelanka na czas, a automat jest wyłączony: strzałki w lewo i w prawo przesuwają rękę, Enter strzela.",
        ["g4.desc"] = "Czarna przestrzeń z gwiazdami; na dole świecąca ręka z wyciągniętym palcem, przed nią sześć małych statków w rzędach, jeden za drugim w głąb, każdy sunie w lewo i w prawo, a między rzędami krótkie ścianki. Statki ładują pociski i strzelają nimi prosto w stronę ręki; ścianki zatrzymują pociski. Ręka chodzi tylko w lewo i w prawo i strzela palcem prosto przed siebie; każdy statek trzeba trafić dwa razy. Gdy pocisk trafi rękę, gra zaczyna od nowa.",
        ["g4.hold"] = "Strzelanka: gra automat; Shift z Home go zatrzymuje, F1 mówi stan.",
        ["g4.hold_off"] = "Strzelanka: strzałki w lewo i w prawo przesuwają rękę, Enter strzela, F1 mówi stan; Shift z Home włącza automat.",
        ["g4.controls"] = "Strzelanka: automat prowadzi rękę, omija pociski i strzela, a po trafieniu ręki gra dalej sam. Shift z Home go zatrzymuje i wznawia. F1 mówi położenie ręki, co jest nad nią i ile statków zostało.",
        ["g4.controls_off"] = "Strzelanka bez automatu: strzałki w lewo i w prawo przesuwają rękę, przytrzymane dłużej przesuwają dalej; Enter strzela, gdy palec jest gotowy. Krótki wysoki ton: na torze palca pierwszy jest statek. Niski ton z lewej albo z prawej: pocisk leci w tor ręki z tej strony. F1 mówi stan. Shift z Home włącza automat.",
        ["g4.stopped"] = "Automat strzelanki zatrzymany. Strzałki przesuwają rękę, Enter strzela; Shift z Home go wznawia.",
        ["g4.resumed"] = "Automat strzelanki gra dalej.",
        ["g4.auto_busy"] = "Gra automat; Shift z Home go zatrzymuje.",
        ["g4.auto_mark"] = "Gra automat.",
        ["g4.not_ready"] = "Palec jeszcze się ładuje.",
        ["g4.left2"] = "Zostały dwa statki.",
        ["g4.left1"] = "Został jeden statek.",
        ["g4.death"] = "Pocisk trafił rękę. Gra zaczyna od nowa: statki i ścianki ustawiły się inaczej, wszystkie statki są znów całe.",
        ["g4.death_short"] = "Pocisk znów trafił rękę; gra zaczyna od nowa w innym ułożeniu.",
        ["g4.death_auto"] = "Automat gra dalej.",
        ["g4.death_manual"] = "Automat jest zatrzymany; Shift z Home go włącza.",
        ["g4.win"] = "Ostatni statek wybuchł. Obraz bieleje i ręka wraca z błędu.",
        ["g4.state"] = "Ręka {0}; {1}. Statków {2}, w tym całych {3}. {4}",
        ["g4.pos_mid"] = "pośrodku",
        ["g4.pos"] = "{0} {1} od środka",
        ["g4.over_ship"] = "pierwszy na torze palca jest cały statek",
        ["g4.over_damaged"] = "pierwszy na torze palca jest uszkodzony statek",
        ["g4.over_wall"] = "na torze palca stoi ścianka",
        ["g4.over_none"] = "na torze palca nic nie ma",
        ["g4.ready"] = "Palec gotowy do strzału.",
        ["g4.charging"] = "Palec się ładuje.",

        ["g2.and"] = " i ",
    };

    public static string Get(string key) => Localization.Lang.Lookup(Table, key, T) ?? key;

    public static string F(string key, params object[] a)
    {
        string s = Get(key);
        try { return string.Format(s, a); } catch { return s; }
    }

    public static string Cm(float m)
    {
        float cm = MathF.Round(MathF.Abs(m) * 200f) / 2f;
        if (cm < 0.5f) cm = 0.5f;
        string n = Localization.Lang.Num(cm.ToString(cm % 1f == 0f ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture));
        return Localization.Strings.T("unit.cm", n);
    }
}
#endif
