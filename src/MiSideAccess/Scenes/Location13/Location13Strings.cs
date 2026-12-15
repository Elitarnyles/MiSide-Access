#if FULL
namespace MiSideAccess.Scenes.Location13;

internal static class Location13Strings
{
    internal const string Table = "location13";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["room.pokoj"] = "pokój z rdzeniem|pokoju z rdzeniem|pokojem z rdzeniem",
        ["room.korytarz"] = "korytarz|korytarza|korytarzem",

        ["oi.talk"] = "Rozmowa z Mitą",
        ["oi.pc"] = "Konsola",
        ["d.pc"] = "Konsola na podeście, na wprost wejścia: ekran z zieloną ramką wśród ciemnych monitorów. Enter jej używa.",
        ["oi.sofa"] = "Kanapa",
        ["d.sofa"] = "Niska kanapa w rogu, obok lustra; leżą na niej dwie poduszki w paski. Enter siada na niej.",
        ["oi.cartridge"] = "Kaseta (nieobowiązkowe)",
        ["d.cartridge"] = "Nieobowiązkowe: kaseta do zebrania, jak w poprzednich scenach.",
        ["oi.door16"] = "Drzwi",
        ["d.door16"] = "Te same drzwi, którymi wyszła Mita, teraz uchylone; w szparze widać ciemny pokój ze stolikiem. Enter je otwiera.",
        ["t.drawing"] = "Rysunek przy monitorze",
        ["d.drawing"] = "Ręczny rysunek białymi kreskami, płasko przy przewróconym monitorze po prawej stronie rdzenia, na wysokości podestu. Narysowany jest ten sam układ czternastu kółek połączonych liniami co na ekranie logowania konsoli. Trzy kółka są zamalowane: skrajne lewe górne, kółko pod środkowym i rozgałęzienie na prawo od środka.",
        ["d.mita"] = "Wygląda jak Mita z poprzednich scen: długie ciemne włosy z czerwoną spinką, czerwony sweter, niebieska spódnica i czerwone pończochy z paskami u góry.",
        ["a.mita_wall"] = "stoi po drugiej stronie wejścia, z dłonią na czerwonych liniach",
        ["a.no_talk"] = "Teraz z nią nie porozmawiasz.",
        ["d.talk_icon"] = "Nad jej głową wisi ikonka rozmowy: Enter otwiera pytania.",

        ["b.enter"] = "W drzwiach stoi Mita; chwyta cię za rękę i wciąga do środka.",
        ["b.hit_door"] = "Coś uderza w zamknięte drzwi.",
        ["b.ring"] = "Pierścień rozbłyskuje; jego napis {0} zmienia się na {1}.",
        ["b.ring_plain"] = "Pierścień rozbłyskuje.",
        ["s.room"] = "Mały pokój: kanapa, szafa, lustro. Naprzeciw drzwi szerokie wejście, przecięte drgającymi czerwonymi liniami; obok stoi Mita.",
        ["b.entry"] = "Ciemna hala pełna maszyn, w czerwonym świetle. Pod sufitem okrągła komora, z której zwisa bosa noga.",
        ["b.core"] = "{0}W komorze pod sufitem podnosi się jakaś postać.",
        ["b.core_seen"] = "{0}W komorze pod sufitem siedzi postać jak naga lalka i patrzy na ciebie świecącym okiem.",
        ["b.drawing"] = "{0}Przy przewróconym monitorze leży rysunek białymi kreskami.",
        ["b.mita_exit"] = "Mita wychodzi i zamyka drzwi.",
        ["b.sit"] = "Siadasz na kanapie.",
        ["b.sleep"] = "Obraz gaśnie, zasypiasz.",
        ["b.wake"] = "Budzisz się na kanapie.",
        ["b.door_ajar"] = "{0}Drzwi są uchylone.",
        ["s.small_figure"] = "Przed Mitą pojawia się mała postać i biega w kółko.",
        ["s.zoom"] = "Obraz przybliża się do głowy postaci w rdzeniu.",

        ["c.intro"] = "Stoisz przy konsoli. Działa na klawiszach gry: strzałki przesuwają, E albo spacja zatwierdza, Enter też, poza polem znaków. F1 mówi cały ekran. Wyjścia na żądanie nie ma. Shift z Enterem dwa razy w ciągu dziesięciu sekund: automat dokończy to, czego gra tu oczekuje; Shift z Home zatrzymuje go i wznawia.",
        ["c.hold"] = "Konsola: strzałki, E albo spacja; Enter też, poza polem znaków. F1 mówi cały ekran.",
        ["c.back"] = "Backspace tu nic nie robi; Backspace kasuje znak tylko w polu znaków.",
        ["c.input_keys"] = "Pole znaków: cyfry z górnego rzędu wpisują wprost, Backspace kasuje, Enter zatwierdza całe pole. Strzałki w lewo i w prawo wybierają przycisk na ekranie, E albo spacja go naciska.",
        ["c.no_sphere"] = "Tam nie ma kółka.",
        ["c.list_end"] = "Koniec listy.",
        ["c.no_change"] = "Bez zmian.",
        ["c.screen"] = "Ekran: {0}",
        ["c.entry"] = "Ekran logowania: czternaście kółek połączonych liniami. Kursor na: {0}.",
        ["c.graph"] = "Ze środkowego kółka wychodzą cztery linie. W lewo do kółka na lewo od środka, a z niego dwie: w górę do lewego wyższego i dalej do skrajnego lewego górnego oraz w dół do lewego niższego i dalej do skrajnego lewego dolnego. W górę do kółka nad środkowym i dalej do najwyższego. W dół do kółka pod środkowym i dalej do najniższego. W prawo do rozgałęzienia, z którego linie idą do prawego środkowego i do prawego górnego; prawe górne łączy się ze skrajnym prawym, a skrajne prawe z prawym środkowym.",
        ["c.sphere"] = "{0}, {1}.",
        ["c.lit"] = "zapalone",
        ["c.unlit"] = "niezapalone",
        ["c.nb"] = "{0}: {1}",
        ["c.nb_right"] = "w prawo",
        ["c.nb_left"] = "w lewo",
        ["c.nb_up"] = "w górę",
        ["c.nb_down"] = "w dół",
        ["c.lit_count"] = "Zapalone kółka: {0}.",
        ["c.lit_list"] = "Zapalone: {0}.",
        ["c.fail"] = "Login nieprawidłowy. Gra odsuwa cię od konsoli.",
        ["c.folders"] = "Foldery. Zaznaczone: {0}. Pozycji: {1}.",
        ["c.folder_item"] = "{0}.",
        ["c.input"] = "Pole znaków: {0}. Przycisk: {1}.",
        ["c.input_wait"] = "Pole znaków czeka; gra jeszcze nie pozwala pisać.",
        ["c.typed"] = "Wpisane: {0}.",
        ["c.btn_digit"] = "cyfra {0}",
        ["c.btn_back"] = "kasowanie",
        ["c.btn_enter"] = "zatwierdź",
        ["c.empty"] = "puste",
        ["c.comma"] = "przecinek",
        ["c.game"] = "Gra zręcznościowa na konsoli (nieobowiązkowa): strzałki w lewo i w prawo przesuwają, E albo spacja strzela. Przytrzymane Q wraca do folderów.",
        ["c.game_exit"] = "Wracasz do folderów.",
        ["c.game_exit_stopped"] = "Wracasz do folderów. Automat konsoli stoi; Shift z Enterem dwa razy poprowadzi go dalej.",
        ["c.game_exit_auto"] = "Wracasz do folderów; automat konsoli prowadzi dalej.",
        ["c.game_exit_paused"] = "Wracasz do folderów. Automat konsoli jest zatrzymany; Shift z Home go wznawia.",
        ["c.auto_ask"] = "Automat konsoli: naciśnij Shift z Enterem jeszcze raz w ciągu dziesięciu sekund.",
        ["c.auto_go"] = "Automat dokańcza konsolę. Shift z Home go zatrzymuje.",
        ["c.auto_game"] = "Automat konsoli ruszy, gdy wyjdziesz z gry zręcznościowej: przytrzymaj Q.",
        ["ql.intro_auto"] = "Gra zręcznościowa na konsoli (nieobowiązkowa). Automat gra za ciebie: sam przesuwa i strzela do końca wszystkich fal. Shift z Home zatrzymuje go i wznawia. Przytrzymane Q wraca do folderów.",
        ["ql.intro_manual"] = "Gra zręcznościowa na konsoli (nieobowiązkowa): strzałki w lewo i w prawo przesuwają, E albo spacja strzela. Shift z Home włącza automat. Przytrzymane Q wraca do folderów.",
        ["ql.auto_on"] = "Automat gra: sam przesuwa i strzela. Shift z Home go zatrzymuje.",
        ["ql.auto_off"] = "Automat zatrzymany: strzałki w lewo i w prawo przesuwają, E albo spacja strzela. Shift z Home włącza go znowu.",
        ["ql.lose"] = "Przegrana. Gra zaczyna od pierwszej fali.",
        ["ql.lose_auto"] = "Przegrana. Automat zaczyna od pierwszej fali.",
        ["ql.win"] = "Wygrana: wszystkie fale za tobą. Przytrzymane Q wraca do folderów.",
        ["c.auto_never"] = "Automat konsoli jest wyłączony ustawieniem PuzzleAutoSolve.",
        ["c.auto_done_lever"] = "Automat skończył na ekranie potwierdzenia. Zostało użyć dźwigni na prawo od konsoli; gra zaraz odsunie cię od konsoli.",
        ["c.flash_note"] = "Do kolekcji: w tej konsoli jest pendrive, w folderze {0}. Weź go teraz, przed wyborem wersji: po wpisaniu indeksu konsola wyłączy się na stałe. F1 powtarza to zdanie.",
        ["c.auto_flash_stop"] = "Automat stoi przed wyborem wersji, bo w konsoli jest pendrive do kolekcji, w folderze {0}. Shift z Enterem dwa razy: automat weźmie go za ciebie i poprowadzi dalej. Możesz też sam: strzałkami do tego folderu, Enter, potem strzałkami do pozycji z pendrive’em i Enter. F1 powtarza to zdanie.",
        ["c.auto_flash_take"] = "Automat bierze pendrive do kolekcji, potem prowadzi dalej.",
        ["c.auto_flash_taken"] = "Pendrive wzięty i zapisany w kolekcji. Automat prowadzi dalej.",
        ["c.auto_flash_fail"] = "Automat nie wziął pendrive’a i stoi, żeby go nie stracić. Weź go sam strzałkami i Enterem albo naciśnij Shift z Enterem dwa razy, żeby automat spróbował jeszcze raz.",
        ["c.auto_flash_gone"] = "Pozycji z pendrive’em nie ma już w konsoli, a gra nie zapisała go w kolekcji. Automat stoi; Shift z Enterem dwa razy poprowadzi dalej bez pendrive’a.",
        ["c.auto_flash_input"] = "Automat stoi przy polu wersji, bo w konsoli jest jeszcze pendrive do kolekcji, a z tego pola automat do niego nie wróci. Po wpisaniu wersji i indeksu konsola wyłączy się na stałe i pendrive przepadnie. Shift z Enterem dwa razy: automat wpisze mimo to.",
        ["c.flash_folder_unknown"] = "z dodatkowymi funkcjami",
        ["c.auto_arcade_stop"] = "Automat stoi na liście folderów, bo gra zręcznościowa na tej konsoli nie dała ci jeszcze osiągnięcia. Gra jest w folderze {0}: strzałkami do tego folderu, Enter, potem strzałkami do gry i Enter. {1} Przytrzymane Q wraca z gry do folderów. Shift z Enterem dwa razy: automat poprowadzi konsolę dalej bez gry. F1 powtarza to zdanie.",
        ["c.auto_arcade_here"] = "Automat stoi, bo gra zręcznościowa na tej konsoli nie dała ci jeszcze osiągnięcia. Gra jest na tej liście: strzałkami do niej i Enter. {0} Przytrzymane Q wraca z gry do folderów. Shift z Enterem dwa razy: automat poprowadzi konsolę dalej bez gry. F1 powtarza to zdanie.",
        ["c.arcade_auto_on"] = "W grze automat gra za ciebie do końca.",
        ["c.arcade_auto_off"] = "W grze Shift z Home włącza automat.",
        ["c.auto_paused"] = "Automat konsoli zatrzymany; klawisze konsoli są twoje. Shift z Home go wznawia.",
        ["c.auto_resumed"] = "Automat konsoli rusza dalej. Shift z Home go zatrzymuje.",
        ["c.auto_not_running"] = "Automat konsoli teraz nie prowadzi. Shift z Enterem dwa razy w ciągu dziesięciu sekund go włącza.",
        ["c.log"] = "Obok listy przewijają się wpisy techniczne. F1 czyta ostatnie dwa.",
        ["c.log_last"] = "Ostatnie wpisy obok listy: {0}.",

        ["s1"] = "środkowe",
        ["s2"] = "na lewo od środka",
        ["s3"] = "lewe wyższe",
        ["s4"] = "skrajne lewe górne",
        ["s5"] = "lewe niższe",
        ["s6"] = "skrajne lewe dolne",
        ["s7"] = "nad środkowym",
        ["s8"] = "najwyższe",
        ["s9"] = "pod środkowym",
        ["s10"] = "najniższe",
        ["s11"] = "rozgałęzienie na prawo od środka",
        ["s12"] = "prawe środkowe",
        ["s13"] = "prawe górne",
        ["s14"] = "skrajne prawe",

        ["way.arrived_mita"] = "Jesteś przy Micie. Shift z Enter albo Enter na niej otwiera pytania.",
        ["way.arrived_zone"] = "Jesteś na miejscu.",
        ["way.arrived_pc"] = "Jesteś przy konsoli. Shift z Enter albo Enter jej używa.",
        ["way.arrived_sofa"] = "Jesteś przy kanapie. Shift z Enter albo Enter na niej siada.",
        ["way.arrived_door"] = "Jesteś przy drzwiach. Shift z Enter albo Enter je otwiera.",
        ["way.wait_game"] = "Gra prowadzi tę chwilę sama; trzeba poczekać.",
        ["way.wait_talk"] = "Trwa rozmowa; trzeba poczekać.",
        ["pause.note"] = "Ta scena nie zapisuje postępu: Kontynuuj wraca na początek poprzedniej, do kuchni domu.",

        ["t.mita"] = "Mita",
        ["c.sphere_n"] = "kółko ",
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
