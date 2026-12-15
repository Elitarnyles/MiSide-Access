namespace MiSideAccess.Localization;

internal static class SettingsStrings
{
    public const string Table = "settings";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["Enabled"] = "Mowa moda. false: mod milczy, ale dalej pisze log.",
        ["Language"] = "Język moda. auto: taki jak w grze. pl albo en: zawsze ten. Inny kod: pakiet językowy z folderu UserData/MiSideAccess/lang.",
        ["AllowSapi"] = "true: gdy nie działa żaden czytnik ekranu, mod mówi głosem Windows.",
        ["VerboseLogging"] = "Szczegółowy log. Przydaje się przy zgłaszaniu błędów.",
        ["LogKeys"] = "Zapisuj w logu naciśnięte klawisze. Przydaje się przy zgłaszaniu błędów.",
        ["LogDir"] = "Folder logów moda. Pusty: UserData/MiSideAccess/logs.",

        ["SpeechCharsPerSecond"] = "Tempo czytnika ekranu w znakach na sekundę. Zwiększ, gdy mod powtarza to, co już było. Zmniejsz, gdy coś ginie.",
        ["SpeakHints"] = "Krótkie podpowiedzi o klawiszach, przy starcie i na nowych ekranach.",
        ["SpeakRoles"] = "Mów rodzaj pozycji w menu, na przykład suwak.",
        ["SpeakPositionInList"] = "Mów miejsce na liście, na przykład 5 z 10.",
        ["SpeakerNameEveryLine"] = "true: imię przed każdą kwestią. false: tylko wtedy, gdy zmienia się mówiący.",
        ["SpeakDialogueReady"] = "Mów, kiedy kwestia jest gotowa i gra czeka na spację.",
        ["ReplaceEmoticons"] = "Uśmieszki w tekście gry mów słowami.",
        ["SpeakSceneBeats"] = "Krótkie opisy tego, co widać, a czego nie słychać.",
        ["SpeakWorldTextAuto"] = "true: napisy w świecie gry mod czyta sam. false: tylko w opisie celu.",
        ["SameTextsOnce"] = "Powtarzające się napisy czytaj raz, z ich liczbą.",
        ["DescribeFaces"] = "Mów, gdy postać w pobliżu zmienia minę.",
#if FULL
        ["ReadOverheadTexts"] = "Czytaj krótkie napisy, które pojawiają się na chwilę w świecie gry.",
        ["BackgroundChatter"] = "Rozmowy w tle. tło: tylko gdy nic innego nie brzmi. tylko historia: bez czytania, do sprawdzenia w historii. jak wątek: jak główna rozmowa.",
        ["LoadingWarningEveryTime"] = "true: ostrzeżenie z ekranu ładowania przy każdym ładowaniu. false: raz na uruchomienie gry.",
#endif
        ["TranslateUntranslated"] = "Gdy polska gra zostawia napis po angielsku, mod dopowiada polskie tłumaczenie. Działa tylko po polsku.",
        ["ReadUntranslatedOriginal"] = "Gdy polska gra pokazuje zamiast kwestii same znaki zapytania, mod dopisuje angielski oryginał.",

        ["VoiceLineMode"] = "Kwestie z nagraniem aktora. auto: mod mówi tylko imię, a gdy głosy są w innym języku niż napisy, czyta całą kwestię. czytaj: zawsze cała kwestia. mowiacy: zawsze tylko imię.",
        ["VoicedSpeakerName"] = "Imię przed kwestią z nagraniem. kazda: zawsze. zmiana: gdy zmienia się mówiący. nigdy: bez imienia.",

        ["WarnNewGameOverwrites"] = "Mów, że Nowa gra zastąpi zapis gry.",
        ["ConfirmNewGame"] = "Nowa gra wymaga drugiego naciśnięcia, gdy jest już zapis.",
        ["PauseArrows"] = "Strzałki i Enter działają w menu pauzy.",
        ["ParkMouseCursor"] = "Odsuwaj kursor myszy z przycisków, żeby nie zmieniał zaznaczenia.",
        ["PhoneArrowsAsList"] = "W telefonie strzałki w górę i w dół chodzą po pozycjach.",
        ["MinigameExitDoubleBackspace"] = "Wyjście z minigry w telefonie wymaga drugiego naciśnięcia.",

        ["DoorNamesFromStart"] = "true: drzwi od początku mają nazwę pomieszczenia za nimi. false: dopiero gdy przez nie przejdziesz.",
        ["SpeakAheadAfterTurn"] = "Po obrocie mów, co jest na wprost.",
        ["FollowMovingCharacter"] = "true: gdy idziesz do postaci, która się rusza, mod idzie za nią dalej. false: droga kończy się przy niej.",
        ["SightRule"] = "W miejscach z ograniczonym widokiem mów tylko o tym, co naprawdę widać.",
        ["RemoteUseFacesTarget"] = "Użycie z daleka najpierw zwraca wzrok na cel.",
        ["ConfirmRemoteUse"] = "Użycie z daleka wymaga drugiego naciśnięcia.",
        ["ConfirmEmergencyKeys"] = "Przeniesienie się do celu wymaga drugiego naciśnięcia.",
        ["AllowNudges"] = "Gdy postać utknie, mod może przesunąć ją o krok w wolne miejsce.",
#if FULL
        ["ConfirmWarnedUse"] = "Rzecz, przed którą gra ostrzega na ekranie, wymaga drugiego naciśnięcia.",
        ["GameWayTarget"] = "W labiryntach i podobnych miejscach na liście jest cel Dalsza droga.",
        ["TeleportWhereLimited"] = "Przeniesienie się do celu działa także w labiryntach i podobnych miejscach.",
        ["CollectiblesOnList"] = "Pomoc w zebraniu wszystkiego, dla grających drugi raz. Zdradza miejsca ukrytych rzeczy.",
#endif

        ["SoundVolume"] = "Głośność dźwięków moda, od 0 do 100.",
        ["SpatialSounds"] = "Tam, gdzie idziesz bez prowadzenia, dźwięki mówią, w którą stronę. Najlepiej w słuchawkach.",
        ["SpatialPathTurns"] = "true: dźwięk prowadzi zakręt po zakręcie. false: wskazuje cel w linii prostej.",
        ["SpatialThroughWalls"] = "Ruchomy cel słychać także przez ściany.",
        ["SpatialAlertCue"] = "Dwa opadające tony, gdy gra bez dźwięku pokazuje coś ważnego.",
#if FULL
        ["SpatialNoticeCue"] = "Dzwonek, gdy gra nagle i bez dźwięku zmienia cały obraz.",
#endif
        ["SoundAttackCue"] = "Sygnał zagrożenia w grach na refleks.",
        ["SoundHitCue"] = "Sygnał trafienia w grach na refleks.",
        ["SoundWallCue"] = "Sygnał ściany w grach na refleks.",
        ["SoundPathCorners"] = "W grach na refleks dźwięk prowadzi wokół przeszkód. false: prosto do celu.",

        ["SequenceAutoGuide"] = "Automat prowadzi postać w skradaniu, zaganianiu i ucieczkach. {0} z Shiftem zatrzymuje go i włącza znowu.",
#if FULL
        ["EscapeReleaseGrab"] = "Gdy w ucieczce z automatem ktoś przytrzyma postać, mod sam naciska klawisz gry.",
        ["RunAutoGuide"] = "Automat prowadzi bieg z przeszkodami. {0} z Shiftem zatrzymuje go i włącza znowu.",
        ["ArenaAutoPlay"] = "Automat gra na arenie z dźwigniami. {0} z Shiftem zatrzymuje go i włącza znowu.",
        ["TurretAutoAim"] = "Automat celuje przy armacie. {0} z Shiftem zatrzymuje go i włącza znowu.",
        ["ShooterAutoPlay"] = "Automat gra w krótkiej strzelance w trakcie gry. {0} z Shiftem zatrzymuje go i włącza znowu.",
        ["LeverAutoPull"] = "Przy dźwigni z odliczaniem mod sam naciska klawisz we właściwej chwili.",
        ["KettleAuto"] = "Mod sam wykonuje dwie czynności, które wymagają płynnego ruchu myszą.",
        ["PuzzleAutoSolve"] = "Automat zagadek bez limitu czasu. na żądanie: {1} z Shiftem dwa razy. zawsze: rozwiązuje sam. nigdy: wyłączony.",
        ["LinesAutoSolve"] = "Automat łamigłówki z liniami: na żądanie, zawsze albo nigdy. Działa jak PuzzleAutoSolve.",
        ["HammerAutoPlay"] = "Automat gry na refleks z przyciskiem: na żądanie, zawsze albo nigdy. Działa jak PuzzleAutoSolve.",
        ["DanceAutoPlay"] = "Automat gry rytmicznej: na żądanie, zawsze albo nigdy. Działa jak PuzzleAutoSolve.",
        ["PenguinsAutoPlay"] = "true: w grę z pingwinami od początku gra automat. false: włącza go {0} z Shiftem.",
        ["FightAutoPlay"] = "true: w walce przy telewizorze od początku walczy automat. false: włącza go {0} z Shiftem.",
        ["SnakeAutoPlay"] = "true: w węża od początku gra automat. false: włącza go {0} z Shiftem.",
        ["QuadLinerAutoPlay"] = "true: w grę zręcznościową na komputerze od początku gra automat. false: włącza go {0} z Shiftem.",
        ["TetrisAutoPlay"] = "true: na konsoli w ręku od początku gra automat. false: włącza go {0} z Shiftem.",
        ["RaceAutoPlay"] = "true: w wyścigu na automacie do gier od początku prowadzi automat. false: włącza go {0} z Shiftem.",
        ["ArcadeShooterAutoPlay"] = "true: w strzelance na automacie do gier od początku gra automat. false: włącza go {0} z Shiftem.",
        ["ArcadeShooterAutoRetry"] = "Gdy gra automat, strzelanka po trafieniu zaczyna się od nowa, najwyżej osiem razy.",
#endif

        ["TurnRelevantFirst"] = "W grach turowych najpierw ta liczba, która teraz się liczy.",
#if FULL
        ["LinesCrossHint"] = "W łamigłówce z liniami mów, czy prosta droga do punktu jest wolna.",
        ["DanceCueLead"] = "O ile milisekund wcześniej pada ton w grze rytmicznej, od 100 do 1500.",
        ["NovelEnterNext"] = "W grze z czytaniem Enter przechodzi do następnej kwestii. false: tylko spacja.",
        ["ArcadeCtrlClick"] = "true: w minigrach na mysz lewy Ctrl klika, jak w grze. false: możesz nim uciszać czytnik.",
#endif

        ["KeyHelp"] = "Klawisze, które działają w tym miejscu gry. Nazwy klawiszy w tym pliku są angielskie, na przykład PageUp, Comma, LeftBracket. Pusta wartość wyłącza klawisz.",
        ["KeyInfo1"] = "Pytanie pierwsze: gdzie jesteś.",
        ["KeyInfo2"] = "Pytanie drugie: co jest zaznaczone albo przed tobą.",
        ["KeyInfo3"] = "Pytanie trzecie: cały ekran albo co masz przy sobie.",
        ["KeyInfo4"] = "Pytanie czwarte: cel gry.",
        ["KeyItemPrev"] = "Poprzednia pozycja albo poprzedni cel.",
        ["KeyItemNext"] = "Następna pozycja albo następny cel.",
        ["KeyItemRead"] = "Powtórz pozycję albo cel. Z Shiftem: idź do celu.",
        ["KeyItemDescribe"] = "Opisz pozycję albo cel. Z Shiftem: spójrz na cel.",
        ["KeyUse"] = "Użyj. Z Shiftem: przejdź przez drzwi.",
        ["KeyRemoteUse"] = "Użyj z daleka.",
        ["KeyWhere"] = "W którym jesteś miejscu.",
        ["KeyTurnLeft"] = "Obrót w lewo.",
        ["KeyTurnRight"] = "Obrót w prawo.",
        ["KeyTurnBack"] = "Obrót do tyłu. Z Shiftem: rozejrzyj się.",
        ["KeyCrouch"] = "Kucnij albo wstań.",
        ["KeyBack"] = "Wróć o jeden ekran.",
        ["KeyResetDefault"] = "Przywróć wartość domyślną suwaka.",
        ["KeyHistoryBack"] = "Wcześniejsze zdanie z historii. Z Shiftem: najdawniejsze.",
        ["KeyHistoryForward"] = "Późniejsze zdanie z historii. Z Shiftem: ostatnie.",
        ["KeySilence"] = "Ucisz mod w menu. Prawy Ctrl robi to zawsze.",
        ["KeyToggleSpeech"] = "Z lewym Altem: wyłącz albo włącz mowę moda.",
        ["KeySoundDown"] = "Z lewym Altem: ciszej dźwięki moda.",
        ["KeySoundUp"] = "Z lewym Altem: głośniej dźwięki moda.",
        ["KeyDump"] = "Zapisz stan gry do zgłoszenia błędu.",
        ["KeySelfTest"] = "Autotest moda.",
    };

    public static string Get(string entry) => Lang.Lookup(Table, entry, T);
}
