#if FULL
namespace MiSideAccess.Scenes.Location18;

internal static class Location18Strings
{
    internal const string Table = "location18";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["room.obraz"] = "obraz w ramce|obrazu w ramce|obrazem w ramce",
        ["where"] = "Rysowany obraz z ramką tekstu, bez chodzenia.",

        ["lbl.thoughts"] = "Myśli",
        ["lbl.mita"] = "Mita",
        ["lbl.mita3d"] = "Trójwymiarowa Mita",

        ["hold"] = "Scena z ramką tekstu: Enter albo spacja dalej, F1 opisuje obraz, F4 mówi, na co gra czeka.",
        ["hold_space"] = "Scena z ramką tekstu: spacja dalej, F1 opisuje obraz, F4 mówi, na co gra czeka.",
        ["controls"] = "Enter albo spacja: dalej. F1: obraz. F2: kwestia jeszcze raz, drugie szybkie: poprzednia. F3: plansza albo rzeczy na obrazie. F4: na co gra czeka. Przy wyborze strzałki w lewo i w prawo, potem Enter. Na planszy strzałki po polach i Enter.",
        ["controls_space"] = "Spacja: dalej. F1: obraz. F2: kwestia jeszcze raz, drugie szybkie: poprzednia. F3: plansza albo rzeczy na obrazie. F4: na co gra czeka. Przy wyborze strzałki w lewo i w prawo, potem Enter. Na planszy strzałki po polach i Enter.",
        ["arrows_idle_space"] = "Strzałki działają przy wyborze i na planszy. Teraz spacja: dalej.",
        ["space_twice"] = "Tekst już cały; spacja jeszcze raz przechodzi dalej.",
        ["arrows_idle"] = "Strzałki działają przy wyborze i na planszy. Teraz Enter albo spacja: dalej.",
        ["enter_off"] = "Dalej: spacja.",
        ["no_line"] = "Jeszcze nie ma kwestii.",
        ["no_prev"] = "To pierwsza kwestia.",

        ["wait.next"] = "Gra czeka, aż przejdziesz dalej: Enter albo spacja.",
        ["wait.next_space"] = "Gra czeka, aż przejdziesz dalej: spacja.",
        ["wait.print"] = "Tekst się wypisuje; Enter przechodzi od razu dalej.",
        ["wait.print_space"] = "Tekst się wypisuje; spacja dopisze go do końca, następna przejdzie dalej.",
        ["wait.choice"] = "Gra czeka na wybór: strzałki w lewo i w prawo, potem Enter.",
        ["wait.board_you"] = "Twój ruch na planszy: strzałki po polach, Enter stawia znak.",
        ["wait.board_mita"] = "Ruch Mity; zaczekaj.",
        ["wait.anim"] = "Gra pokazuje animację; zaczekaj, za chwilę można iść dalej.",
        ["wait.scene"] = "Scena toczy się sama; zaczekaj.",
        ["wait.end"] = "Scena się kończy; gra przejdzie dalej sama.",

        ["choice.appear"] = "Gra pokazuje dwie strzałki: z lewej {0}, z prawej {1}. Strzałki w lewo i w prawo wybierają, Enter idzie.",
        ["choice.left"] = "Strzałka z lewej: {0}.",
        ["choice.right"] = "Strzałka z prawej: {0}.",
        ["choice.none"] = "Najpierw wybierz strzałkę: w lewo albo w prawo.",
        ["choice.go"] = "Idziesz: {0}.",

        ["board.appear"] = "Plansza się rozjaśnia. Ty stawiasz krzyżyki, Mita kółka.",
        ["board.your_turn_first"] = "Twój ruch. Strzałki chodzą po polach, mod mówi rząd i kolumnę; Enter stawia krzyżyk, F3 czyta całą planszę.",
        ["board.your_turn"] = "Twój ruch.",
        ["board.cell"] = "Rząd {0}, kolumna {1}: {2}.",
        ["board.empty"] = "puste",
        ["board.x"] = "krzyżyk",
        ["board.o"] = "kółko",
        ["board.taken"] = "To pole jest zajęte: {0}.",
        ["board.not_yet"] = "Teraz nie twój ruch.",
        ["board.you_put"] = "Stawiasz krzyżyk: rząd {0}, kolumna {1}.",
        ["board.mita_put"] = "Mita stawia kółko: rząd {0}, kolumna {1}.",
        ["board.row"] = "Rząd {0}: {1}.",
        ["board.gone"] = "Planszy już nie ma.",
        ["board.auto_ask"] = "Automat postawi znak za ciebie. Shift z Enterem jeszcze raz w ciągu 10 sekund potwierdza.",
        ["board.auto_off"] = "Automat planszy jest wyłączony w ustawieniu PuzzleAutoSolve.",
        ["board.auto_go"] = "Automat stawia krzyżyk.",
        ["board.edge"] = "Brzeg planszy.",

        ["flash.appear"] = "Z lewej, nisko, na komodzie obok misia, połyskuje coś małego. Page Down zaznacza, Enter bierze.",
        ["flash.name"] = "Coś małego i błyszczącego przy misiu, z lewej, nisko",
        ["flash.appear_col"] = "Z lewej, nisko, na komodzie obok misia: pendrive do kolekcji. Page Down zaznacza, Enter bierze.",
        ["flash.name_col"] = "Pendrive do kolekcji, z lewej, nisko, przy misiu",
        ["choice.flash"] = "Do kolekcji: rzecz jest tylko po lewej stronie; za lewą strzałką, na obrazie kuchni, pojawi się pendrive, którego jeszcze nie masz.",
        ["flash.take"] = "Bierzesz to.",
        ["flash.none"] = "Na obrazie nie ma rzeczy do wzięcia.",
        ["flash.list"] = "Rzeczy na obrazie: {0}. Enter bierze zaznaczoną.",

        ["w.flat"] = "Wszystko stało się płaskie i narysowane, na dole ramka z tekstem. Nie chodzisz; Enter albo spacja przechodzi dalej.",
        ["w.flat_space"] = "Wszystko stało się płaskie i narysowane, na dole ramka z tekstem. Nie chodzisz; spacja przechodzi dalej.",

        ["w.mita3d"] = "W czarnym otworze drzwi kolorowe punkty składają się w postać dziewczyny.",
        ["w.grab"] = "Dziewczyna podchodzi i chwyta ramkę z tekstem.",
        ["w.broke"] = "Trójwymiarowa Mita zgniata ramkę, aż pęka.",
        ["w.left"] = "Ramka wymyka się trójwymiarowej Micie z dłoni i popękana wraca na miejsce, a ona znika po prawej.",
        ["w.glitch"] = "Obraz rwie się w kolorowe pasy, a Mita znika.",
        ["w.hand"] = "Od dołu wysuwa się twoja trójwymiarowa dłoń i sięga do ramki z tekstem.",
        ["w.you_edge"] = "Twoja postać przesuwa się do lewej krawędzi obrazu.",

        ["bg.Novella LightEyes"] = "Oślepiająca, rozmyta jasność, różowa i pastelowa.",
        ["bg.Novella Hall"] = "Rysowany salon w letnim słońcu: telewizor na szafce, regał, komoda, stolik i kanapa, wentylator pod sufitem.",
        ["bg.Novella HandNoRing"] = "Zbliżenie: twoja dłoń, narysowana, bez pierścienia na palcu.",
        ["bg.Novella Kitchen"] = "Jasna kuchnia: stół z różowym obrusem, turkusowa lodówka, kuchenka, okna w zasłonach; z lewej komoda, obok pluszowy miś.",
        ["bg.Novella Bedroom With MitaSit"] = "Sypialnia; Mita siedzi po turecku na łóżku, z zamkniętymi oczami i dłońmi ułożonymi jak do medytacji, w słońcu z okna.",
        ["bg.Novella Bedroom"] = "Różowa sypialnia z łóżkiem, biurkiem z komputerem, szafą i toaletką.",
        ["bg.Novella GameScene"] = "Zbliżenie łóżka: Mita siedzi naprzeciw ciebie, twarz poza kadrem, w dłoni czerwony flamaster. Przed nią drewniana plansza trzy na trzy, z prawej drugi flamaster, bez skuwki.",
        ["bg.Novella Bedroom Door"] = "Zamknięte drzwi sypialni od środka, przygaszone światło; z lewej różowy fotel i półka z książkami, z prawej komoda.",
        ["bg.Novella Bedroom DoorOpen"] = "Drzwi sypialni wyważone: skrzydło pęknięte przy klamce, za progiem czarna pustka.",
        ["bg.Novella Corridor"] = "Ciemny, wąski, długi korytarz w paski.",
        ["bg.Novella Corridor HandRing"] = "Widok z góry, zza twoich pleców: Mita trzyma cię za nadgarstek, a w drugiej dłoni podnosi pierścień świecący na zielono.",
        ["bg.short.Novella LightEyes"] = "Oślepiająca jasność.",
        ["bg.short.Novella Hall"] = "Obraz: salon.",
        ["bg.short.Novella HandNoRing"] = "Obraz: zbliżenie twojej wyciągniętej dłoni.",
        ["bg.short.Novella Kitchen"] = "Obraz: kuchnia.",
        ["bg.short.Novella Bedroom With MitaSit"] = "Obraz: sypialnia. Mita ma zamknięte oczy i dłonie ułożone jak do medytacji.",
        ["bg.short.Novella Bedroom"] = "Obraz: sypialnia.",
        ["bg.short.Novella GameScene"] = "Obraz: zbliżenie łóżka, przed Mitą mała plansza.",
        ["bg.short.Novella Bedroom Door"] = "Obraz: zamknięte drzwi sypialni w półmroku.",
        ["bg.short.Novella Bedroom DoorOpen"] = "Obraz: otwarte drzwi w kłębie pyłu, za progiem czarna pustka.",
        ["bg.short.Novella Corridor"] = "Obraz: ciemny korytarz.",
        ["bg.short.Novella Corridor HandRing"] = "Obraz: Mita trzyma cię za nadgarstek i podnosi świecący pierścień.",
        ["bg.unknown"] = "Obraz się zmienia.",

        ["p.mita"] = "Mita",
        ["p.you"] = "Twoja postać",
        ["p.mita_look"] = "Pośrodku staje dziewczyna: niebieskie kucyki z czerwonymi kokardami, czerwona chustka na szyi, czerwona koszulka na pasiastej bluzce, niebieska spódnica. Uśmiecha się z rękami na biodrach.",
        ["p.you_look"] = "Pośrodku staje twoja narysowana postać: chłopak o granatowych włosach, w błękitnej koszuli z krawatem, z dłonią na karku.",
        ["p.mood.Mita Стоит"] = "uśmiecha się z rękami na biodrach",
        ["p.mood.Mita Стоит Недовольно"] = "krzyżuje ręce i patrzy spode łba",
        ["p.mood.Mita Показывает кольцо на пальце"] = "pochyla się ku tobie, na czubku uniesionego palca błyszczy pierścień",
        ["p.beat.Mita Показывает кольцо на пальце"] = "pochyla się ku tobie z uśmieszkiem",
        ["p.mood.Mita Стоит Веселится"] = "śmieje się",
        ["p.mood.Mita Напугана"] = "zaciska pięści przy piersi i szeroko otwiera oczy",
        ["p.mood.Mita Грустит"] = "stoi ze spuszczoną głową",
        ["p.mood.Player Стоит"] = "pochyla głowę z dłonią na karku",
        ["p.left"] = "z lewej",
        ["p.center"] = "na środku",
        ["p.right"] = "z prawej",
        ["p.near"] = "blisko",
        ["p.edge"] = "przy lewej krawędzi",
        ["p.appears"] = "{0} pojawia się {1}.",
        ["p.mood"] = "{0} {1}.",
        ["p.is"] = "{0}, {2}, {1}.",
        ["f1.mita3d"] = "W drzwiach stoi trójwymiarowa Mita.",

        ["pause"] = "Ta scena zapisuje tylko na początku: Kontynuuj zacznie ją od początku.",
    };

    public static string Get(string key) => Localization.Lang.Lookup(Table, key, T);

    public static string F(string key, params object[] args)
    {
        string t = Get(key) ?? key;
        try { return string.Format(t, args); } catch { return t; }
    }
}
#endif
