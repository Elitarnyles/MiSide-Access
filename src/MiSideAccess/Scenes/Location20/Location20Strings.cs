#if FULL
namespace MiSideAccess.Scenes.Location20;

internal static class Location20Strings
{
    internal const string Table = "location20";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["room.korytarz"] = "korytarz|korytarza|korytarzem",
        ["room.dol"] = "pomost|pomostu|pomostem",
        ["room.arena"] = "arena|areny|areną",
        ["room.przewod"] = "przewód wentylacyjny|przewodu wentylacyjnego|przewodem wentylacyjnym",
        ["t.girl"] = "dziewczyna z domu",

        ["oi.arena_door"] = "Drzwi na końcu pomostu",
        ["d.arena_door"] = "Białe drzwi ze złotą klamką; Enter je otwiera.",
        ["oi.vent_door"] = "Drzwi na końcu korytarza",
        ["d.vent_door"] = "Drewniane drzwi z klamką tuż przed tobą; Enter je otwiera.",
        ["fd.house"] = "Drzwi domu",
        ["fd.house_d"] = "Zamknięte.",

        ["enter.chain"] = "Otwierasz drzwi i wychodzisz z domu na korytarz.",
        ["start.place"] = "Przed tobą długi, ciemny korytarz; tapeta w pasy odłazi, w podłodze są dziury. Za tobą zamknięte drzwi domu.",
        ["start.way"] = "Na liście jest Dalsza droga.",

        ["b.saw"] = "W domu za tobą rusza piła łańcuchowa. Gra cię odwraca: piła tnie drzwi.",
        ["b.saw_short"] = "Za drzwiami znów odpala piła.",
        ["b.door_back"] = "Za twoimi plecami drzwi rozpadają się z hukiem.",
        ["b.door_short"] = "Drzwi znów pękają; w wyrwie Mita z zakrwawioną piłą.",
        ["b.door_short_censor"] = "Drzwi znów pękają; w wyrwie Mita z piłą.",
        ["b.body_short"] = "Za nią na podłodze leży {0}.",
        ["b.door_kneel"] = "Mita kopniakiem rozbija drzwi; z jej piły cieknie krew. Za nią w kałuży krwi leży {1}.",
        ["b.door_kneel_dry"] = "Mita z piłą w rękach kopniakiem rozbija drzwi. Za nią w kałuży krwi leży {1}.",
        ["b.door_kneel_censor_body"] = "Mita kopniakiem rozbija drzwi. Za nią na podłodze leży postać zamazana pikselami.",
        ["b.door_kneel_censor_saw"] = "Mita kopniakiem rozbija drzwi; ostrze jej piły zasłaniają piksele. Za nią w kałuży krwi leży {1}.",
        ["b.door_kneel_nobody"] = "Mita kopniakiem rozbija drzwi; z jej piły cieknie krew.",
        ["b.door_kneel_nobody_dry"] = "Mita z piłą w rękach kopniakiem rozbija drzwi.",
        ["b.door_stand"] = "Mita rozbija drzwi i staje w progu z piłą. Za nią w kałuży krwi leży {1}, bez ruchu.",
        ["b.door_stand_censor"] = "Mita rozbija drzwi i staje w progu z piłą. Za nią na podłodze leży postać zamazana pikselami.",
        ["b.door_stand_nobody"] = "Mita rozbija drzwi i staje w progu z piłą.",
        ["b.stand"] = "Mita prostuje się z szerokim uśmiechem; {1} leży bez ruchu.",
        ["b.stand_nosmile"] = "Mita prostuje się z piłą w rękach; {1} leży bez ruchu.",
        ["b.stand_nopool"] = "Mita prostuje się z szerokim uśmiechem; {1} leży bez ruchu.",
        ["b.stand_nopool_nosmile"] = "Mita prostuje się z piłą w rękach; {1} leży bez ruchu.",
        ["b.door_stand_nopool"] = "Mita rozbija drzwi i staje w progu z piłą. Za nią na podłodze leży {1}, bez ruchu.",
        ["b.stand_censor"] = "Mita prostuje się; zamazana postać leży bez ruchu.",
        ["run.auto_tail"] = "Automat prowadzi.",
        ["b.run"] = "Uciekasz; Mita z piłą biegnie za tobą.",
        ["b.run_short"] = "Uciekasz znowu.",

        ["run.auto_short"] = "Automat prowadzi ucieczkę.",
        ["run.manual_first"] = "Ucieczka bez automatu: mod zapowiada każde zdarzenie, a Q albo E naciśnięte od zapowiedzi poda grze w pierwszej chwili, w której gra je przyjmie. W bok przesuwasz się strzałkami w lewo i w prawo. Shift z Home włącza automat.",
        ["run.hold_auto"] = "Trwa ucieczka; automat prowadzi. F1 mówi stan, Shift z Home zatrzymuje automat.",
        ["run.hold_manual"] = "Trwa ucieczka bez automatu: strzałki w lewo i w prawo przesuwają cię w bok, Q i E odpowiadają na prośby gry. Shift z Home włącza automat.",
        ["run.controls"] = "W ucieczce gra biegnie sama; ty przesuwasz się w bok strzałkami w lewo i w prawo albo A i D, a na prośby gry odpowiadasz Q albo E: skręt w lewo Q, w prawo E, drzwi Q, skok E. Automat robi to sam; Shift z Home go zatrzymuje i wznawia.",
        ["run.stop"] = "Automat ucieczki zatrzymany do końca sceny. Shift z Home włącza go znowu.",
        ["run.resume"] = "Automat ucieczki znowu prowadzi.",
        ["run.damage"] = "Uderzenie. Mita z piłą jest bliżej.",
        ["run.damage_last"] = "Jeszcze jeden błąd i piła cię dosięgnie.",
        ["run.f1"] = "Ucieczka korytarzem; zdrowie {0} z trzech, Mita {1} metry za tobą; {2}.",
        ["run.f1_auto"] = "automat prowadzi",
        ["run.f1_manual"] = "automat zatrzymany",
        ["run.next_turn"] = "Najbliżej skrzyżowanie za {0}; lampa świeci po {1}.",
        ["run.next_door"] = "Najbliżej drzwi w poprzek korytarza za {0}.",
        ["run.next_jump"] = "Najbliżej niska przeszkoda do skoku za {0}.",
        ["run.next_side"] = "Najbliżej rupiecie pod {1} ścianą za {0}.",
        ["run.next_none"] = "Przed tobą prosty korytarz.",
        ["run.side_left"] = "lewą",
        ["run.side_right"] = "prawą",
        ["run.lamp_left"] = "lewej",
        ["run.lamp_right"] = "prawej",
        ["run.ann_turn"] = "Skrzyżowanie, lampa świeci po {0}: {1}.",
        ["run.ann_door"] = "Drzwi: Q.",
        ["run.ann_jump"] = "Przeszkoda do skoku: E.",
        ["run.ann_side"] = "Rupiecie pod {0} ścianą: w {1}.",
        ["run.ann_side_dir_left"] = "lewo",
        ["run.ann_side_dir_right"] = "prawo",
        ["run.look"] = "Przeskakujesz i omijasz szafy oklejone żółtą taśmą.",
        ["run.kill_end"] = "Ślepy zaułek. Mita dopada cię piłą łańcuchową; krew, potem ciemność.",
        ["run.kill_slow"] = "Mita dopada cię piłą łańcuchową; krew, potem ciemność.",
        ["run.kill_short"] = "Piła cię dosięga.",
        ["run.restart"] = "Stoisz znów na korytarzu przed drzwiami domu; drzwi są całe. Gdy ruszysz naprzód, wszystko zacznie się od nowa.",
        ["run.restart_short"] = "Znów przed drzwiami domu.",
        ["run.collapse"] = "Korytarz przed tobą się wali: lecą deski i gruz.",
        ["run.stopped"] = "Stoisz na krawędzi. Przed tobą czarna pustka, niżej metalowy pomost. Na liście jest Dalsza droga.",
        ["run.jump"] = "Bierzesz rozbieg i skaczesz w dół.",
        ["run.landed"] = "Lądujesz na metalowym pomoście. Skręca w lewo, do urwanego kawałka korytarza z drzwiami. Na liście jest Dalsza droga.",

        ["a.door_open"] = "Za drzwiami most i okrągła sala o czerwonych oknach.",
        ["b.arena_in"] = "Gra przejmuje postać. Obraz sunie mostem do okrągłego podestu. Z otworu w podeście wyjeżdża Mita, tyłem do ciebie, z nożem w każdej ręce.",
        ["s.look_back"] = "Mita odwraca się do ciebie i szczerzy zęby.",
        ["b.knives"] = "Mita podnosi oba noże; ostrza są we krwi.",
        ["b.knives_censor"] = "Mita podnosi oba noże; ostrza zasłaniają piksele.",
        ["a.choice_note"] = "; gra czeka bez limitu czasu",
        ["s.throw_knives"] = "Mita odrzuca oba noże za siebie.",
        ["s.recorder"] = "Mita wyjmuje duży radiomagnetofon.",
        ["s.recorder_click"] = "Wciska przycisk; gra muzyka.",
        ["b.phase0"] = "Obraz się oddala: stoisz na moście, który prawie okrąża podest Mity. Na obu końcach są dźwignie, wzdłuż leżą złożone osłony.",
        ["b.phase1"] = "Most, którym tu wszedłeś, opada.",
        ["s.recorder_drop"] = "Mita odrzuca radiomagnetofon w bok.",
        ["s.eyes_close"] = "Mita zasłania oczy dłońmi.",
        ["s.eyes_open"] = "Mita odsłania oczy.",
        ["b.phase2"] = "Na drodze do drugiej dźwigni podnosi się pięć osłon. Mita zasłania oczy i kręci się w miejscu.",
        ["s.take_bomb"] = "Mita podnosi w dłoni fioletową bombę.",
        ["b.phase3"] = "Na całym moście podnoszą się osłony. Mita rzuca w ciebie bombami; wybuch rozbija osłonę.",
        ["b.spotted"] = "Mita cię widzi: obraca się do ciebie i sięga po bombę.",
        ["b.death"] = "Bomba wybucha tuż przy tobie. Wybuch rozrywa twoje ciało; krew rozpryskuje się po moście.",
        ["b.death_censor"] = "Bomba wybucha tuż przy tobie. Wybuch rozrywa twoje ciało; zakrywa je pikselowa zasłona.",
        ["s.death_back"] = "Obraz miga w negatywie; po chwili wracasz na początek tej części areny.",
        ["b.death_short"] = "Bomba cię dosięgła; ta część areny od początku.",
        ["b.fall"] = "Most pod tobą się zawala. Spadasz w przepaść.",
        ["s.fall_after"] = "Mita wychyla się przez barierkę i patrzy w dół.",
        ["a.auto1_first"] = "Automat prowadzi tę część: idzie tylko przy muzyce, staje w ciszy i sam pociąga dźwignię. Shift z Home go zatrzyma.",
        ["a.auto2_first"] = "Automat idzie od osłony do osłony, gdy Mita ma zamknięte oczy, i staje za osłoną albo za jej plecami, zanim je otworzy. Wyższy ton: oczy zamknięte, niższy: otwarte.",
        ["a.auto3_first"] = "Automat biegnie wzdłuż osłon i staje przy całej osłonie, zanim bomba spadnie.",
        ["a.auto_short"] = "Automat prowadzi.",
        ["a.manual1"] = "Bez automatu: strzałka w prawo prowadzi cię mostem dookoła do dźwigni; idź tylko wtedy, gdy gra muzyka. E pociąga dźwignię.",
        ["a.manual2"] = "Bez automatu: strzałka w lewo prowadzi z powrotem dookoła do drugiej dźwigni; idź, gdy Mita ma zamknięte oczy, i stawaj za osłonami. Wyższy ton: oczy zamknięte, niższy: otwarte.",
        ["a.manual3"] = "Bez automatu: strzałka w prawo prowadzi dookoła do końca mostu; przy rzucie bomby stań przy całej osłonie.",
        ["a.hold"] = "Arena: tę chwilę gra prowadzi sama. F1 mówi stan.",
        ["a.hold_auto"] = "Arena: automat prowadzi. F1 mówi stan, Shift z Home zatrzymuje automat.",
        ["a.hold_manual"] = "Arena bez automatu: strzałki w lewo i w prawo przesuwają cię po moście, E pociąga dźwignię. Shift z Home włącza automat.",
        ["a.controls"] = "Na arenie poruszasz się tylko po moście, strzałkami w lewo i w prawo albo A i D; E pociąga dźwignię, gdy jesteś przy niej. Automat robi to sam; Shift z Home go zatrzymuje i wznawia.",
        ["a.stop"] = "Automat areny zatrzymany. Shift z Home włącza go znowu.",
        ["a.resume"] = "Automat areny znowu prowadzi.",
        ["a.lever"] = "Automat pociąga dźwignię.",
        ["a.f1_phase1"] = "Część pierwsza: {0}. Do dźwigni {1} po moście.",
        ["a.f1_phase2"] = "Część druga: Mita ma oczy {0}. Do najbliższej osłony {1}, do dźwigni {2}.",
        ["a.f1_phase2_none"] = "Część druga: Mita ma oczy {0}. Podniesionej osłony nie ma; do dźwigni {1}.",
        ["a.f1_phase3"] = "Część trzecia: Mita rzuca bombami. Do najbliższej całej osłony {0}, do końca mostu {1}.",
        ["a.f1_phase3_none"] = "Część trzecia: Mita rzuca bombami. Całej osłony nie ma; do końca mostu {0}.",
        ["a.f1_cut"] = "Arena: przerywnik, gra prowadzi.",
        ["a.music_on"] = "gra muzyka",
        ["a.music_off"] = "cisza",
        ["a.eyes_closed"] = "zamknięte",
        ["a.eyes_open"] = "otwarte",
        ["a.auto_tail"] = " Automat prowadzi.",
        ["a.manual_tail"] = " Automat zatrzymany.",

        ["b.vent"] = "Opadasz szybem do ciemnego, blaszanego przewodu; kucasz.",
        ["s.vent_way"] = "Przewód biegnie prosto około ośmiu metrów, potem skręca w lewo; dalsza droga na liście.",
        ["vent.f1"] = "Przewód wentylacyjny; kucasz, w ciemności widać na trzy metry. Za tobą słychać, jak coś sunie po blasze.",
        ["s.vent_wall"] = "Przewód przechodzi w wąski korytarz z tapetą.",
        ["s.vent_exit"] = "Wstajesz. Na końcu korytarza są drewniane drzwi. Na liście jest Dalsza droga.",
        ["b.ring"] = "Pierścień rozbłyskuje; jego napis V 1.0F zmienia się na V 0.5.",

        ["pause.note"] = "Od początku ucieczki ta scena nie zapisuje postępu: Kontynuuj wraca na korytarz za domem, przed ucieczkę.",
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
