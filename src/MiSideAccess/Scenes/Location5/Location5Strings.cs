#if FULL
using MiSideAccess.Scenes.Location2;

namespace MiSideAccess.Scenes.Location5;

internal static class Location5Strings
{
    internal const string Table = "location5";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["oi.radio"] = "Radio",
        ["oi.flash"] = "Latarka",
        ["oi.scarf"] = "Szafa",
        ["oi.door"] = "Drzwi w szafie",
        ["oi.key"] = "Klucz",

        ["item.flash"] = "latarka w ręce",
        ["item.key"] = "klucz",

        ["t.mita"] = "Mita",
        ["t.legs"] = "Dolna połowa Mity",
        ["d.legs"] = "Sama dolna połowa ciała Mity: biodra, niebieska plisowana spódnica, czerwone pończochy z paskami u góry i buty.",
        ["a.no_talk"] = "Teraz nie da się z nią porozmawiać.",
        ["a.door"] = "stoi w uchylonych drzwiach łazienki i patrzy w twoją stronę",
        ["a.table"] = "stoi w kuchni przy stole",
        ["a.knife"] = "trzyma nóż",
        ["a.knife_run"] = "biegnie na ciebie z nożem",
        ["a.sits"] = "siedzi na podłodze w rogu kuchni, przy lodówce",
        ["a.stands"] = "stoi",
        ["a.stands_radio"] = "stoi pod ścianą salonu, przy komodzie z radiem",
        ["a.walks"] = "idzie",
        ["a.runs"] = "przebiega przez salon",
        ["a.kicks"] = "kopie w ścianę",
        ["a.no_talk_legs"] = "Nie da się z tym porozmawiać.",

        ["t.front_door"] = Location2Strings.Polish("t.front_door"),
        ["d.front_door"] = "Zamknięte.",
        ["t.wall_door"] = "Drzwi obok wejścia",
        ["d.wall_door"] = "W tej samej ścianie co wejście, po lewej od niego, blisko rogu.",
        ["d.wardrobe_open"] = "Otwarta. W głębi, w miejscu tylnej ściany, drzwi.",
        ["d.door_locked"] = "Zamknięte na klucz.",
        ["d.door"] = "W głębi otwartej szafy, w miejscu tylnej ściany.",
        ["d.caption"] = "Przy celowaniu gra pokazuje podpis: {0}.",
        ["f.chairs"] = "Krzesła na podłodze",
        ["f.chairs_d"] = "Leżą w przejściu, rzucone, tam, gdzie upadły.",
        ["f.hanged"] = "Ciało na sznurze",
        ["f.hanged_d"] = "Szara postać człowieka wisi na sznurze pośrodku łazienki.",

        ["door.held"] = "Drzwi nie ustępują.",
        ["door.wall"] = "Dalej nie przejdziesz.",

        ["f1.dark"] = "Ciemno.",
        ["f1.dark_hand"] = "Wokół ciemność; świeci tylko twoja latarka.",
        ["f1.light"] = "Widać światło {0}, {1}, {2}.",
        ["f1.light_and"] = " Drugie {0}, {1}, {2}.",
        ["loc.łazienka"] = "w łazience",
        ["loc.salon"] = "w salonie",
        ["loc.sypialnia"] = "w sypialni",
        ["loc.kuchnia"] = "w kuchni",

        ["heard.mita"] = "Słychać niewyraźny głos Mity, {0}.",
        ["heard.someone"] = "Słychać niewyraźny głos, {0}.",

        ["text.play"] = "Napis na drzwiach",
        ["text.play_t"] = "Chodź się pobawić",
        ["text.afraid"] = "Napisy wokół drzwi",
        ["text.afraid_t"] = "Boisz się mnie?",
        ["text.find"] = "Napisy na ścianach",
        ["text.find_t"] = "Znajdź mnie",
        ["text.count"] = "{0}; takich napisów {1}",

        ["b.open"] = "Ciemność ustępuje. Jest noc, sypialnia w półmroku. Przed tobą szafa.",
        ["b.dark_note"] = "Jest ciemno, więc lista celów, opisy i napisy obejmują tylko to, co oświetla jakieś światło, i to, co masz tuż przy sobie. F1 mówi, skąd widać światło.",
        ["b.mita_hide"] = "Mita cofa się za drzwi łazienki. Drzwi się domykają.",
        ["b.wardrobe_open"] = "Otwierasz szafę. W jej głębi, w miejscu tylnej ściany, są drzwi.",
        ["b.door_locked"] = "Klamka nie puszcza. Drzwi są zamknięte.",
        ["b.radio"] = "Wyłączasz radio.",
        ["b.hand"] = "W głębi kuchni, w zlewie pod oknem, świeci zapalona latarka.",
        ["b.hand_drop"] = "Czyjaś dłoń unosi latarkę znad zlewu, świeci nią prosto na ciebie, zostawia ją w zlewie i znika.",
        ["b.flash"] = "Bierzesz latarkę. Światła w domu gasną; świeci tylko twoja latarka.",
        ["b.chair_moves"] = "Krzesło przy stole samo się odsuwa.",
        ["b.chair_falls_near"] = "Tuż obok ciebie, {0}, z hukiem upada krzesło.",
        ["b.chair_falls_at"] = "Z hukiem upada krzesło, {0} od ciebie, {1}.",
        ["b.chair_falls_more1"] = "Upada jeszcze jedno krzesło.",
        ["b.chair_falls_more_few"] = "Upadają jeszcze {0} krzesła.",
        ["b.chair_falls_more_many"] = "Upada jeszcze {0} krzeseł.",
        ["b.toilet_open"] = "W łazience zapala się czerwone światło. Drzwi łazienki powoli się otwierają.",
        ["b.hanged"] = "W łazience na sznurze wisi szara postać człowieka.",
        ["b.hanged_rush"] = "Ciało rzuca się na ciebie i znika.",
        ["b.toilet_slam"] = "Drzwi łazienki się zatrzaskują.",
        ["b.hanged_gone"] = "Ciała w łazience już nie ma.",
        ["b.trap_push"] = "Coś pcha cię w głąb łazienki.",
        ["b.mirror"] = "W lustrze widać Mitę, inną niż zwykle. Stoi {0} i zbliża się.",
        ["b.mirror_behind"] = "za twoimi plecami",
        ["b.mirror_at"] = "{0}",
        ["b.trap_dark"] = "Światło w łazience gaśnie.",
        ["b.mirror_break"] = "Lustro pęka.",
        ["b.hands"] = "Drzwi się uchylają, a w szparę wsuwają się czyjeś dłonie.",
        ["b.slam"] = "Drzwi z trzaskiem przycinają dłonie, raz po raz. Leje się krew, a na podłogę spadają palce.",
        ["b.slam_pixel"] = "Drzwi z trzaskiem przycinają dłonie, raz po raz. To miejsce zasłania mozaika z pikseli.",
        ["b.hands_gone"] = "Dłonie znikają, a drzwi się domykają.",
        ["b.knife"] = "Mita bierze ze stołu nóż. Jej twarz staje się upiorna: blada, z pustymi oczami i czarnymi smugami.",
        ["b.knife_far"] = "Mita bierze ze stołu nóż.",
        ["b.kitchen_shut"] = "Drzwi kuchni same się zatrzaskują.",
        ["b.sit_move"] = "Mita pochyla się nisko.",
        ["b.knife_run"] = "Od strony drzwi biegnie prosto na ciebie Mita z nożem, z upiorną, bladą twarzą.",
        ["b.glitch"] = "Mita rozpada się w migoczące piksele i znika.",
        ["b.glitch_only"] = "Obraz rozpada się w zakłócenia.",
        ["b.dots"] = "Na ścianie salonu świecą dwa białe punkty.",
        ["b.kick"] = "Dolna połowa Mity kopie w ścianę przy wąskiej szafce.",
        ["b.key"] = "Na wąskiej szafce w sypialni leży klucz.",
        ["b.unlock"] = "Otwierasz drzwi kluczem.",
    };

    public static string Get(string key) => Localization.Lang.Lookup(Table, key, T);

    public static string F(string key, params object[] args)
    {
        string t = Get(key) ?? key;
        try { return string.Format(t, args); } catch { return t; }
    }
}
#endif
