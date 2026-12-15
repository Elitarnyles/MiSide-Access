#if FULL
namespace MiSideAccess.Scenes.RealRoom;

internal static class RoomStrings
{
    internal const string Table = "realroom";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["room.pokój"] = "pokój|pokoju|pokojem",

        ["oi.Interactive Mobile"] = "Telefon na biurku",
        ["oi.Interactive PC"] = "Komputer",
        ["oi.Interactive Air"] = "Model samolotu na regale",
        ["oi.Interactive TShip"] = "Koszulka na łóżku",
        ["oi.Interactive TShip Tutorial"] = "Koszulka na łóżku",
        ["oi.Interactive PhotoMe"] = "Zdjęcie w ramce nad biurkiem",
        ["oi.Interactive PhotoTeam"] = "Zdjęcie grupowe na ścianie",
        ["oi.Interactive Trash"] = "Śmieci przy koszu",
        ["oi.Interactive Cubik"] = "Kostka Rubika",
        ["oi.Interactive PhotoCat"] = "Zdjęcie kota na tablicy",

        ["t.door"] = "Drzwi pokoju",
        ["d.door"] = "Zamknięte drzwi, przez które wszedłeś. Nie ma przy nich nic do użycia.",
        ["d.clock_time"] = "Budzik pokazuje {0}.",

        ["w.yes"] = "Ptaszek, tak",
        ["w.no"] = "Krzyżyk, nie",
        ["w.button"] = "Przycisk {0}",
        ["w.open"] = "Okno gry: {0} Przyciski: {1}. Page Down i Page Up wybierają, Enter naciska.",
        ["w.item"] = "{0}, {1} z {2}",
        ["w.chosen"] = "Wybrano: {0}.",
        ["w.waiting"] = "Gra czeka na wybór w oknie. Page Down i Page Up wybierają, Enter naciska.",
        ["w.where"] = "Okno gry na środku ekranu: {0} Zaznaczone: {1}.",
        ["w.look_step"] = "Okno gry: {0} Ikona myszy i pasek postępu. Mysz obraca widok; przecinek, kropka, ukośnik i Shift z ukośnikiem robią to samo i liczą się do paska.",
        ["w.move_step"] = "Okno gry: {0} Klawisze W, S, A i D. Strzałki działają tak samo, marsz moda też się liczy.",
        ["w.half"] = "Pasek w połowie.",
        ["w.full"] = "Pasek pełny.",
        ["w.use_key"] = "{0}, klawisz {1}",
        ["w.use_hint"] = "Interakcja, klawisz E i lewy przycisk myszy",
        ["w.text_prefix"] = "Napis przy koszulce",

        ["b.studio"] = "Cały pokój widziany z rogu, na tym tle napis: {0}.",
        ["b.present"] = "Pod nim: {0}.",
        ["b.room_view"] = "Obraz się rozjaśnia: pokój za dnia, pod oknem łóżko.",
        ["b.message"] = "Na biurku rozświetla się telefon: nowa wiadomość.",
        ["b.door"] = "Stoisz w tym pokoju, przy drzwiach.",

        ["b.phone_take"] = "Bierzesz telefon i go odblokowujesz.",
        ["b.phone_download"] = "Siadasz na łóżku z telefonem.",
        ["b.phone_play"] = "Obracasz telefon poziomo, a widok zbliża się do czarnego ekranu.",
        ["b.back_in_room"] = "Znów jesteś w pokoju. Siedzisz na łóżku z telefonem w ręku.",
        ["text.phone_screen"] = "Ekran telefonu",

        ["b.mita_hello"] = "Mita macha do ciebie. Ma czerwony sweter, niebieską spódnicę, długie ciemne włosy i czerwoną opaskę.",
        ["b.mita_house"] = "Za Mitą widać jej domek z góry, bez dachu.",
        ["b.zoom_mita"] = "Widok powoli zbliża się do Mity. Stoi ze złożonymi dłońmi i patrzy na ciebie.",

        ["b.air"] = "Rzucasz model samolotu; ląduje na górnej półce regału.",
        ["b.zoom"] = "Widok przybliża się do zdjęcia.",

        ["b.mirror_figure"] = "W lustrze, za twoimi plecami, stoi postać i patrzy na ciebie. Obraz się zakłóca.",
        ["b.mirror_gone"] = "Postać w lustrze znika. Obraz wraca do normy.",

        ["ff.Sink"] = "Szafka pod umywalką",
        ["ff.BathTumb"] = "Wysoka szafka w łazience",
        ["ff.BedTumb 1"] = "Szafka pod oknem sypialni",
        ["ff.BedTumb 2"] = "Biurko z szufladami",
        ["ff.BedTumb 3"] = "Szafka nocna",
        ["ff.BedTumb 4"] = "Szafka w rogu sypialni",
        ["ff.HallTumb 1"] = "Szafka przy oknie salonu",
        ["ff.HallTumb 2"] = "Szafka pod telewizorem",
        ["ff.HallTumb 3"] = "Szafka obok fotela",
        ["ff.HallTumb 4"] = "Szafka na buty",
        ["ff.HallTumb 5"] = "Komoda",
        ["ff.HallTumb 6"] = "Mała szafka przy kuchni",
        ["ff.HallTumb 7"] = "Niska szafka",
        ["ff.HallTumb 8"] = "Mała szafka z białym blatem",
        ["ff.KitchenTumb 1"] = "Piekarnik",
        ["ff.KitchenTumb 2"] = "Szafki pod blatem",
        ["ff.KitchenTumb 3"] = "Szafka wisząca nad blatem",
        ["ff.KitchenTumb 4"] = "Szafka wisząca przy lodówce",
        ["ff.KitchenTumb 5"] = "Szafka pod oknem kuchni",
        ["ff.opened"] = "otwarte",
        ["ff.frame"] = "w ramce",
        ["ff.empty"] = "Pusto.",
        ["ff.coins"] = "W środku monety.",
        ["ff.duck"] = "W środku gumowa kaczka.",
        ["ff.knife"] = "W środku nóż.",
        ["ff.tumbes"] = "Szafki przewracają się z hukiem.",
        ["ff.saw"] = "W środku piła łańcuchowa.",
        ["ff.brush"] = "W środku szczotka do włosów.",
        ["ff.searching"] = "Przeszukujesz: {0}.",
        ["ff.locked"] = "Teraz nie da się tego otworzyć.",
    };

    public static string Get(string key) => Localization.Lang.Lookup(Table, key, T);
}
#endif
