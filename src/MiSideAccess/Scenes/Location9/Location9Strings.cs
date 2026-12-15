#if FULL
namespace MiSideAccess.Scenes.Location9;

internal static class Location9Strings
{
    internal const string Table = "location9";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["room.pokoj"] = "pokój z fabryczką", ["room.pokoj.gen"] = "pokoju z fabryczką", ["room.pokoj.ins"] = "pokojem z fabryczką",

        ["t.small"] = "Malutka postać na stole",
        ["t.small_named"] = "Mini Mita",
        ["d.small"] = "Malutka postać, wysoka na kilkanaście centymetrów, w czerwonym sweterku i niebieskiej spódniczce, z pomarańczową opaską na granatowych włosach.",
        ["a.small_stands"] = "stoi na stole",
        ["a.small_walks"] = "idzie po stole",
        ["a.small_search"] = "przeszukuje malutki mebel",
        ["a.small_nope"] = "kręci głową",
        ["a.small_found"] = "pokazuje malutki kluczyk",
        ["a.small_door"] = "otwiera kluczykiem drzwiczki w ścianie pokoiku",
        ["a.small_cart"] = "pcha wózek",
        ["a.small_point_cart"] = "wskazuje wózek z żelazem",
        ["a.small_point_pipe"] = "wskazuje rurę na piecu",
        ["a.small_point_wood"] = "wskazuje drewno",
        ["a.small_wood"] = "wkłada polana do pieca",
        ["a.small_sit"] = "siedzi przy miechu",
        ["a.small_cup"] = "otwiera tygiel",
        ["a.small_button"] = "naciska mały przycisk",
        ["a.small_hands"] = "unosi rączki",
        ["a.small_talk"] = "nad jej głową dymek rozmowy",
        ["a.no_talk"] = "Teraz nie da się z nią rozmawiać.",

        ["oi.tumb"] = "Malutka szafka",
        ["oi.scarf"] = "Malutka szafa",
        ["oi.longtumb"] = "Malutka komoda",
        ["oi.shelves"] = "Malutki regał",
        ["d.mini"] = "Miniaturowy mebel w różowym pokoiku na stole, obok fabryczki.",
        ["d.mark"] = "Nad nim świeci wykrzyknik.",
        ["oi.cart"] = "Wózek z żelazem",
        ["d.cart"] = "Malutki niebieski wózek ze sztabkami żelaza, przy rurze fabryczki.",
        ["oi.woods"] = "Drewno",
        ["d.woods"] = "Kilka malutkich polan na półeczce z tyłu fabryczki.",
        ["oi.blowood"] = "Miech",
        ["d.blowood"] = "Malutki miech przy piecu fabryczki.",
        ["oi.bigbutton"] = "Duży przycisk",
        ["d.bigbutton"] = "Duży czerwony przycisk na czerwonej skrzynce fabryczki, obok prasy.",
        ["oi.key"] = "Klucz",
        ["nr.exit"] = "Uwaga: na taborecie z kaktusem leży jeszcze {0}. Za tymi drzwiami do tego pokoju już nie wrócisz; weź to przed wyjściem.",
        ["d.key"] = "Złoty klucz świeżo odlany w formie; leży na jej kratce.",
        ["oi.door"] = "Drzwi",
        ["d.door"] = "Drewniane drzwi w ścianie ze stołem, tuż obok niego.",
        ["d.door_locked"] = "Drewniane drzwi w ścianie ze stołem, tuż obok niego. Zamknięte na klucz.",
        ["oi.lock"] = "Zamek przy drzwiach",
        ["d.lock"] = "Okrągły metalowy zamek w wydartej ścianie, tuż obok drzwi.",
        ["oi.flash"] = "Pendrive",
        ["oi.talk"] = "Malutka postać: rozmowa",
        ["item.key"] = "klucz",

        ["bellows.note"] = "; każde naciśnięcie E to jedno dmuchnięcie miecha",
        ["bellows.progress"] = "Miech: {0} procent.",
        ["bellows.ready"] = "Ogień w piecu buzuje.",

        ["b.start"] = "Wysoki pokój z antresolą. Na wprost stół z miniaturową fabryczką, w dziurze wydartej w ścianie i podłodze.",
        ["b.marks"] = "Nad czterema malutkimi meblami w różowym pokoiku na stole zapalają się wykrzykniki.",
        ["b.search"] = "Mini Mita zagląda do mebelka.",
        ["b.nope"] = "Kręci głową. Wykrzykniki nad pozostałymi meblami świecą dalej.",
        ["b.found"] = "Wyciąga malutki kluczyk, podskakuje i macha nim.",
        ["b.door"] = "Otwiera nim drzwiczki w ścianie pokoiku i wychodzi przez nie do fabryczki.",
        ["b.cart"] = "{0}Przyprowadza wózek ze sztabkami żelaza i stawia go przy rurze.",
        ["b.pour"] = "Wsypujesz sztabki z wózka do rury na piecu.",
        ["b.take_woods"] = "Przekładasz polana z półki na stół.",
        ["b.wood"] = "Otwiera piec, wrzuca polana jedno po drugim, zamyka drzwiczki i naciska przycisk.",
        ["b.sit"] = "Siada na stołeczku przy miechu.",
        ["b.cup"] = "Otwiera tygiel. {0}Płynny metal powoli spływa do formy w kształcie klucza; maszyna pracuje sama.",
        ["b.button"] = "Naciska mały przycisk. Szklana osłona odchyla się i odsłania duży czerwony przycisk.",
        ["b.press"] = "Prasa opada na rozżarzoną formę.",
        ["b.key"] = "Złoty klucz wyskakuje z formy i opada na jej kratkę.",
        ["b.talk_icon"] = "Nad głową Mini Mity pojawia się dymek rozmowy.",
        ["b.unlock"] = "Wkładasz klucz do zamka i przekręcasz go. Zamek ustępuje; klucz zostaje w zamku.",
        ["b.ring"] = "Pierścień rozbłyskuje; jego napis {0} zmienia się na {1}.",
        ["b.ring_plain"] = "Pierścień rozbłyskuje.",

        ["t.small_unnamed"] = "Malutka postać",
    };

    public static string Get(string key) => Localization.Lang.Lookup(Table, key, T);

    public static string F(string key, params object[] args)
    {
        string t = Get(key) ?? key;
        try { return string.Format(t, args); } catch { return t; }
    }
}
#endif
