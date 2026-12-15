using MelonLoader;
using MiSideAccess.Diagnostics;
using UnityEngine;

namespace MiSideAccess.Config;

public static class Settings
{
    private const string Category = "MiSideAccess";

    public static MelonPreferences_Entry<bool> Enabled;
    public static MelonPreferences_Entry<string> Language;
    public static MelonPreferences_Entry<bool> LangExportTemplate;
    public static MelonPreferences_Entry<bool> VerboseLogging;
    public static MelonPreferences_Entry<bool> AllowSapi;

    public static MelonPreferences_Entry<bool> SpeakRoles;
    public static MelonPreferences_Entry<bool> SpeakPositionInList;
    public static MelonPreferences_Entry<bool> SpeakHints;
    public static MelonPreferences_Entry<bool> WarnNewGameOverwrites;
    public static MelonPreferences_Entry<bool> ConfirmNewGame;

    public static MelonPreferences_Entry<bool> ParkMouseCursor;
    public static MelonPreferences_Entry<bool> PauseArrows;

    public static MelonPreferences_Entry<bool> PhoneArrowsAsList;
    public static MelonPreferences_Entry<bool> MinigameExitDoubleBackspace;
    public static MelonPreferences_Entry<bool> ReplaceEmoticons;
    public static MelonPreferences_Entry<bool> SpeakerNameEveryLine;
    public static MelonPreferences_Entry<bool> SpeakDialogueReady;
    public static MelonPreferences_Entry<int> SpeechCharsPerSecond;

    public static MelonPreferences_Entry<bool> SpeakSceneBeats;
    public static MelonPreferences_Entry<bool> SpeakWorldTextAuto;
    public static MelonPreferences_Entry<bool> DoorNamesFromStart;
    public static MelonPreferences_Entry<bool> AllowNudges;
    public static MelonPreferences_Entry<bool> SpeakAheadAfterTurn;
    public static MelonPreferences_Entry<bool> ConfirmEmergencyKeys;
    public static MelonPreferences_Entry<bool> ConfirmRemoteUse;
    public static MelonPreferences_Entry<bool> RemoteUseFacesTarget;
    public static MelonPreferences_Entry<bool> DescribeFaces;
    public static MelonPreferences_Entry<bool> ReadUntranslatedOriginal;

    public static MelonPreferences_Entry<string> VoiceLineMode;
    public static MelonPreferences_Entry<string> VoicedSpeakerName;

    public static MelonPreferences_Entry<bool> SightRule;
    public static MelonPreferences_Entry<bool> FollowMovingCharacter;
    public static MelonPreferences_Entry<bool> SameTextsOnce;

    public static MelonPreferences_Entry<bool> TranslateUntranslated;
    public static MelonPreferences_Entry<bool> TurnRelevantFirst;

    public static MelonPreferences_Entry<int> SoundVolume;
    public static MelonPreferences_Entry<bool> SoundAttackCue;
    public static MelonPreferences_Entry<bool> SoundHitCue;
    public static MelonPreferences_Entry<bool> SoundWallCue;

    public static MelonPreferences_Entry<bool> SpatialSounds;
    public static MelonPreferences_Entry<bool> SpatialPathTurns;
    public static MelonPreferences_Entry<bool> SpatialThroughWalls;
    public static MelonPreferences_Entry<bool> SpatialAlertCue;
    public static MelonPreferences_Entry<bool> SequenceAutoGuide;
    public static MelonPreferences_Entry<bool> SoundPathCorners;

#if FULL
    public static MelonPreferences_Entry<bool> LoadingWarningEveryTime;
    public static MelonPreferences_Entry<bool> ReadDetailPanels;
    public static MelonPreferences_Entry<bool> ReadOverheadTexts;
    public static MelonPreferences_Entry<bool> TeleportWhereLimited;
    public static MelonPreferences_Entry<bool> GameWayTarget;
    public static MelonPreferences_Entry<bool> EscapeReleaseGrab;
    public static MelonPreferences_Entry<bool> ArcadeCtrlClick;
    public static MelonPreferences_Entry<bool> LinesCrossHint;
    public static MelonPreferences_Entry<string> LinesAutoSolve;
    public static MelonPreferences_Entry<string> PuzzleAutoSolve;
    public static MelonPreferences_Entry<bool> TurretAutoAim;
    public static MelonPreferences_Entry<bool> SpatialNoticeCue;
    public static MelonPreferences_Entry<bool> KettleAuto;
    public static MelonPreferences_Entry<bool> LeverAutoPull;
    public static MelonPreferences_Entry<bool> NovelEnterNext;
    public static MelonPreferences_Entry<string> BackgroundChatter;
    public static MelonPreferences_Entry<bool> ShooterAutoPlay;
    public static MelonPreferences_Entry<bool> RangeEndHold;
    public static MelonPreferences_Entry<bool> RunAutoGuide;
    public static MelonPreferences_Entry<bool> ArenaAutoPlay;
    public static MelonPreferences_Entry<bool> ConfirmWarnedUse;
    public static MelonPreferences_Entry<bool> CollectiblesOnList;
    public static MelonPreferences_Entry<bool> PenguinsAutoPlay;
    public static MelonPreferences_Entry<bool> FightAutoPlay;
    public static MelonPreferences_Entry<bool> SnakeAutoPlay;
    public static MelonPreferences_Entry<bool> QuadLinerAutoPlay;
    public static MelonPreferences_Entry<bool> TetrisAutoPlay;
    public static MelonPreferences_Entry<bool> RaceAutoPlay;
    public static MelonPreferences_Entry<bool> ArcadeShooterAutoPlay;
    public static MelonPreferences_Entry<bool> ArcadeShooterAutoRetry;
    public static MelonPreferences_Entry<string> HammerAutoPlay;
    public static MelonPreferences_Entry<string> DanceAutoPlay;
    public static MelonPreferences_Entry<int> DanceCueLead;
    public static MelonPreferences_Entry<string> DevMenuRun;
    public static MelonPreferences_Entry<bool> DevMenuRunLast;
#endif

    public static MelonPreferences_Entry<bool> LogKeys;
    public static MelonPreferences_Entry<string> LogDir;
    public static MelonPreferences_Entry<bool> DevMenuTour;
    public static MelonPreferences_Entry<bool> DevPhoneRun;
    public static MelonPreferences_Entry<bool> DevWalkRun;
    public static MelonPreferences_Entry<string> DevWalkScene;
    public static MelonPreferences_Entry<string> DevWalkUntil;
    public static MelonPreferences_Entry<string> DevVoice;
    public static MelonPreferences_Entry<string> DevLanguage;
    public static MelonPreferences_Entry<string> DevWalkVariant;
    public static MelonPreferences_Entry<bool> DevBlackBox;

    public static bool AnyDevRun
    {
        get
        {
            try { return (DevPhoneRun?.Value ?? false) || (DevWalkRun?.Value ?? false) || (DevMenuTour?.Value ?? false); }
            catch { return false; }
        }
    }

    public static int DevRunCount
    {
        get
        {
            try { return ((DevPhoneRun?.Value ?? false) ? 1 : 0) + ((DevWalkRun?.Value ?? false) ? 1 : 0) + ((DevMenuTour?.Value ?? false) ? 1 : 0); }
            catch { return 0; }
        }
    }

    public static MelonPreferences_Entry<string> KeyHelp;
    public static MelonPreferences_Entry<string> KeyInfo1;
    public static MelonPreferences_Entry<string> KeyInfo2;
    public static MelonPreferences_Entry<string> KeyInfo3;
    public static MelonPreferences_Entry<string> KeyInfo4;
    public static MelonPreferences_Entry<string> KeyDump;
    public static MelonPreferences_Entry<string> KeySelfTest;
    public static MelonPreferences_Entry<string> KeyHistoryBack;
    public static MelonPreferences_Entry<string> KeyHistoryForward;
    public static MelonPreferences_Entry<string> KeyToggleSpeech;
    public static MelonPreferences_Entry<string> KeySilence;
    public static MelonPreferences_Entry<string> KeyBack;
    public static MelonPreferences_Entry<string> KeyResetDefault;
    public static MelonPreferences_Entry<string> KeyItemPrev;
    public static MelonPreferences_Entry<string> KeyItemNext;
    public static MelonPreferences_Entry<string> KeyItemRead;
    public static MelonPreferences_Entry<string> KeyItemDescribe;
    public static MelonPreferences_Entry<string> KeyUse;
    public static MelonPreferences_Entry<string> KeyWhere;
    public static MelonPreferences_Entry<string> KeyTurnLeft;
    public static MelonPreferences_Entry<string> KeyTurnRight;
    public static MelonPreferences_Entry<string> KeyTurnBack;
    public static MelonPreferences_Entry<string> KeyCrouch;
    public static MelonPreferences_Entry<string> KeyRemoteUse;
    public static MelonPreferences_Entry<string> KeySoundDown;
    public static MelonPreferences_Entry<string> KeySoundUp;

    private static MelonPreferences_Category _cat;

    public static void Load()
    {
        var cat = _cat = MelonPreferences.CreateCategory(Category, "MiSide Access");

        Enabled = cat.CreateEntry("Enabled", true);
        Language = cat.CreateEntry("Language", "auto");
        AllowSapi = cat.CreateEntry("AllowSapi", false);

        bool pl = Localization.Lang.LikelyPolish();
        string Word(string polish, string english) => pl ? polish : english;

        SpeechCharsPerSecond = cat.CreateEntry("SpeechCharsPerSecond", 18);
        SpeakHints = cat.CreateEntry("SpeakHints", true);
        SpeakRoles = cat.CreateEntry("SpeakRoles", true);
        SpeakPositionInList = cat.CreateEntry("SpeakPositionInList", true);
        SpeakerNameEveryLine = cat.CreateEntry("SpeakerNameEveryLine", false);
        SpeakDialogueReady = cat.CreateEntry("SpeakDialogueReady", false);
        ReplaceEmoticons = cat.CreateEntry("ReplaceEmoticons", true);
        SpeakSceneBeats = cat.CreateEntry("SpeakSceneBeats", true);
        SpeakWorldTextAuto = cat.CreateEntry("SpeakWorldTextAuto", true);
        SameTextsOnce = cat.CreateEntry("SameTextsOnce", true);
        DescribeFaces = cat.CreateEntry("DescribeFaces", true);
#if FULL
        ReadOverheadTexts = cat.CreateEntry("ReadOverheadTexts", true);
        BackgroundChatter = cat.CreateEntry("BackgroundChatter", Word("tło", "background"));
        LoadingWarningEveryTime = cat.CreateEntry("LoadingWarningEveryTime", false);
#endif
        TranslateUntranslated = cat.CreateEntry("TranslateUntranslated", true);
        ReadUntranslatedOriginal = cat.CreateEntry("ReadUntranslatedOriginal", false);

        VoiceLineMode = cat.CreateEntry("VoiceLineMode", "auto");
        VoicedSpeakerName = cat.CreateEntry("VoicedSpeakerName", Word("kazda", "every"));

        WarnNewGameOverwrites = cat.CreateEntry("WarnNewGameOverwrites", true);
        ConfirmNewGame = cat.CreateEntry("ConfirmNewGame", true);
        PauseArrows = cat.CreateEntry("PauseArrows", true);
        ParkMouseCursor = cat.CreateEntry("ParkMouseCursor", true);
        PhoneArrowsAsList = cat.CreateEntry("PhoneArrowsAsList", true);
        MinigameExitDoubleBackspace = cat.CreateEntry("MinigameExitDoubleBackspace", true);

        DoorNamesFromStart = cat.CreateEntry("DoorNamesFromStart", true);
        SpeakAheadAfterTurn = cat.CreateEntry("SpeakAheadAfterTurn", true);
        FollowMovingCharacter = cat.CreateEntry("FollowMovingCharacter", true);
        SightRule = cat.CreateEntry("SightRule", true);
        RemoteUseFacesTarget = cat.CreateEntry("RemoteUseFacesTarget", true);
        ConfirmRemoteUse = cat.CreateEntry("ConfirmRemoteUse", false);
        ConfirmEmergencyKeys = cat.CreateEntry("ConfirmEmergencyKeys", true);
        AllowNudges = cat.CreateEntry("AllowNudges", true);
#if FULL
        ConfirmWarnedUse = cat.CreateEntry("ConfirmWarnedUse", true);
        GameWayTarget = cat.CreateEntry("GameWayTarget", true);
        TeleportWhereLimited = cat.CreateEntry("TeleportWhereLimited", false);
        CollectiblesOnList = cat.CreateEntry("CollectiblesOnList", false);
#endif

        SoundVolume = cat.CreateEntry("SoundVolume", 70);
        SpatialSounds = cat.CreateEntry("SpatialSounds", true);
        SpatialPathTurns = cat.CreateEntry("SpatialPathTurns", true);
        SpatialThroughWalls = cat.CreateEntry("SpatialThroughWalls", false);
        SpatialAlertCue = cat.CreateEntry("SpatialAlertCue", true);
#if FULL
        SpatialNoticeCue = cat.CreateEntry("SpatialNoticeCue", true);
#endif
        SoundAttackCue = cat.CreateEntry("SoundAttackCue", true);
        SoundHitCue = cat.CreateEntry("SoundHitCue", true);
        SoundWallCue = cat.CreateEntry("SoundWallCue", true);
        SoundPathCorners = cat.CreateEntry("SoundPathCorners", false);

        SequenceAutoGuide = cat.CreateEntry("SequenceAutoGuide", true);
#if FULL
        EscapeReleaseGrab = cat.CreateEntry("EscapeReleaseGrab", true);
        RunAutoGuide = cat.CreateEntry("RunAutoGuide", true);
        ArenaAutoPlay = cat.CreateEntry("ArenaAutoPlay", true);
        TurretAutoAim = cat.CreateEntry("TurretAutoAim", true);
        ShooterAutoPlay = cat.CreateEntry("ShooterAutoPlay", true);
        LeverAutoPull = cat.CreateEntry("LeverAutoPull", true);
        KettleAuto = cat.CreateEntry("KettleAuto", true);
        PuzzleAutoSolve = cat.CreateEntry("PuzzleAutoSolve", Word("na żądanie", "on demand"));
        LinesAutoSolve = cat.CreateEntry("LinesAutoSolve", Word("na żądanie", "on demand"));
        HammerAutoPlay = cat.CreateEntry("HammerAutoPlay", Word("na żądanie", "on demand"));
        DanceAutoPlay = cat.CreateEntry("DanceAutoPlay", Word("na żądanie", "on demand"));
        PenguinsAutoPlay = cat.CreateEntry("PenguinsAutoPlay", false);
        FightAutoPlay = cat.CreateEntry("FightAutoPlay", false);
        SnakeAutoPlay = cat.CreateEntry("SnakeAutoPlay", false);
        QuadLinerAutoPlay = cat.CreateEntry("QuadLinerAutoPlay", false);
        TetrisAutoPlay = cat.CreateEntry("TetrisAutoPlay", false);
        RaceAutoPlay = cat.CreateEntry("RaceAutoPlay", false);
        ArcadeShooterAutoPlay = cat.CreateEntry("ArcadeShooterAutoPlay", false);
        ArcadeShooterAutoRetry = cat.CreateEntry("ArcadeShooterAutoRetry", true);
#endif

        TurnRelevantFirst = cat.CreateEntry("TurnRelevantFirst", true);
#if FULL
        LinesCrossHint = cat.CreateEntry("LinesCrossHint", true);
        DanceCueLead = cat.CreateEntry("DanceCueLead", 400);
        NovelEnterNext = cat.CreateEntry("NovelEnterNext", true);
        ArcadeCtrlClick = cat.CreateEntry("ArcadeCtrlClick", false);
#endif

        KeyHelp = cat.CreateEntry("KeyHelp", "F5");
        KeyInfo1 = cat.CreateEntry("KeyInfo1", "F1");
        KeyInfo2 = cat.CreateEntry("KeyInfo2", "F2");
        KeyInfo3 = cat.CreateEntry("KeyInfo3", "F3");
        KeyInfo4 = cat.CreateEntry("KeyInfo4", "F4");
        KeyItemPrev = cat.CreateEntry("KeyItemPrev", "PageUp");
        KeyItemNext = cat.CreateEntry("KeyItemNext", "PageDown");
        KeyItemRead = cat.CreateEntry("KeyItemRead", "Home");
        KeyItemDescribe = cat.CreateEntry("KeyItemDescribe", "End");
        KeyUse = cat.CreateEntry("KeyUse", "Return");
        KeyRemoteUse = cat.CreateEntry("KeyRemoteUse", "G");
        KeyWhere = cat.CreateEntry("KeyWhere", "B");
        KeyTurnLeft = cat.CreateEntry("KeyTurnLeft", "Comma");
        KeyTurnRight = cat.CreateEntry("KeyTurnRight", "Period");
        KeyTurnBack = cat.CreateEntry("KeyTurnBack", "Slash");
        KeyCrouch = cat.CreateEntry("KeyCrouch", "Z");
        KeyBack = cat.CreateEntry("KeyBack", "Backspace");
        KeyResetDefault = cat.CreateEntry("KeyResetDefault", "Delete");
        KeyHistoryBack = cat.CreateEntry("KeyHistoryBack", "LeftBracket");
        KeyHistoryForward = cat.CreateEntry("KeyHistoryForward", "RightBracket");
        KeySilence = cat.CreateEntry("KeySilence", "LeftControl");
        KeyToggleSpeech = cat.CreateEntry("KeyToggleSpeech", "M");
        KeySoundDown = cat.CreateEntry("KeySoundDown", "Minus");
        KeySoundUp = cat.CreateEntry("KeySoundUp", "Equals");
        KeyDump = cat.CreateEntry("KeyDump", "F10");
        KeySelfTest = cat.CreateEntry("KeySelfTest", "F11");

        VerboseLogging = cat.CreateEntry("VerboseLogging", true);
        LogKeys = cat.CreateEntry("LogKeys", true);
        LogDir = cat.CreateEntry("LogDir", "");

#if FULL
        ReadDetailPanels = cat.CreateEntry("ReadDetailPanels", false,
            description: "Nieużywane od 0.13.1.", is_hidden: true, dont_save_default: true);
        RangeEndHold = cat.CreateEntry("RangeEndHold", true,
            description: "Nieużywane od 0.14.0: mod obejmuje całą grę.", is_hidden: true, dont_save_default: true);
#endif

        LangExportTemplate = cat.CreateEntry("LangExportTemplate", false,
            description: "Dla tłumaczy: true zapisuje przy następnym starcie gry szablony wszystkich tabel tekstów moda do UserData/MiSideAccess/lang/template (każdy klucz z polskim tekstem i angielskim, gdy jest), potem samo wraca do false. Szablony zawierają teksty z całej gry, także z jej dalszych części.", is_hidden: true, dont_save_default: true);
        DevMenuTour = cat.CreateEntry("DevMenuTour", false,
            description: "Tryb testowy dla dewelopera: po otwarciu menu mod sam chodzi po menu swoimi klawiszami podawanymi na niby, wchodzi w Osiągnięcia i przechodzi każdy wpis, potem odwiedza pozostałe podmenu, a to, co by powiedział, pisze tylko do logu (SAY-TEST), bez NVDA. Enter naciska tylko na przyciskach, które prowadzą do podmenu, oraz raz na wpisie osiągnięcia, gdzie Enter tylko powtarza wpis, a gra tego naciśnięcia nie dostaje; niczego nie zmienia. Tylko przez skrypt run-menu-test.ps1 (run-dev-test.ps1 -Mode Menu), z kopią zapisów i rejestru. Nie włączaj razem z innym trybem testowym.", is_hidden: true, dont_save_default: true);
        DevPhoneRun = cat.CreateEntry("DevPhoneRun", false,
            description: "Tryb testowy dla dewelopera: mod sam zaczyna nową grę i przechodzi grę w telefonie, a to, co by powiedział, pisze tylko do logu (SAY-TEST), bez NVDA. KASUJE ZAPIS DO KONTYNUACJI i zmienia imię w grze. Tylko z kopią zapisów i rejestru.", is_hidden: true, dont_save_default: true);
        DevWalkRun = cat.CreateEntry("DevWalkRun", false,
            description: "Tryb testowy dla dewelopera: mod sam wczytuje lokację z chodzeniem i przechodzi ją swoimi klawiszami podawanymi na niby, a to, co by powiedział, pisze tylko do logu (SAY-TEST), bez NVDA. ZMIENIA ZAPIS GRY. Tylko z kopią zapisów i rejestru, przez skrypt run-walk-test.ps1. Nie włączaj razem z DevPhoneRun.", is_hidden: true, dont_save_default: true);
        DevWalkScene = cat.CreateEntry("DevWalkScene", "2",
            description: "Tryb testowy chodzenia: numer lokacji, od której test zaczyna (w demie 2 albo 3, w pełnej grze od 1 do 10), „rN” (pozycja numer N listy rozdziałów w menu wczytywania) albo „kontynuuj” (wczytanie z menu przyciskiem Kontynuuj). Ustawia go skrypt testu i po teście przywraca.", is_hidden: true, dont_save_default: true);
#if FULL
        DevMenuRun = cat.CreateEntry("DevMenuRun", "1",
            description: "Pełna gra, tryby testowe: numer uruchomienia testu, „1” (pierwsze) albo „2” (drugie, z ustawieniami i zapisem z pierwszego); od 0.13.1 także „kasety”, czyli krótka trasa w zakładce Postacie na stanie gry gracza. Ustawia go skrypt testu.", is_hidden: true, dont_save_default: true);
        DevMenuRunLast = cat.CreateEntry("DevMenuRunLast", false,
            description: "Pełna gra, tryby testowe: to ostatnie uruchomienie testu, więc na jego końcu strażnik ustawień gry (plik test-guard.txt od skryptu) przywraca je albo kasuje z wnętrza gry i sprawdza wynik. Ustawia go skrypt testu.", is_hidden: true, dont_save_default: true);
#endif
        DevWalkUntil = cat.CreateEntry("DevWalkUntil", "",
            description: "Tryb testowy chodzenia: numer lokacji, po której wczytaniu test kończy się po kilku sekundach. Pusty: do końca dema albo do progu za zasięgiem wersji. Ustawia go skrypt testu i po teście czyści.", is_hidden: true, dont_save_default: true);
        DevVoice = cat.CreateEntry("DevVoice", "",
            description: "Tryb testowy: głos dubbingu na czas testu, wyłącznie w pamięci procesu gry (bez zmiany ustawień gry). Pusty: bez zmian; „wylaczony”: bez dubbingu; inaczej nazwa folderu głosu. Ustawia go skrypt testu i po teście czyści.", is_hidden: true, dont_save_default: true);
        DevLanguage = cat.CreateEntry("DevLanguage", "",
            description: "Tryb testowy: język gry na czas testu, wyłącznie w pamięci procesu gry (bez zmiany ustawień gry). Pusty: bez zmian; inaczej nazwa folderu języka, na przykład English. Ustawia go skrypt testu i po teście czyści.", is_hidden: true, dont_save_default: true);
        DevWalkVariant = cat.CreateEntry("DevWalkVariant", "",
            description: "Tryb testowy: wariant przebiegu (słowa po przecinku), na przykład „tak” albo „nie” przy pytaniu gry. Pusty: przebieg domyślny. Ustawia go skrypt testu i po teście czyści.", is_hidden: true, dont_save_default: true);
        DevBlackBox = cat.CreateEntry("DevBlackBox", false,
            description: "Dla dewelopera: czarna skrzynka. Obok logu moda powstaje plik MiSideAccess-…-czarna-skrzynka.log, a w nim co klatkę to, co gra pokazuje: klipy animacji, mimika twarzy, ruch, kamera, obiekty, które się pojawiają i znikają, dźwięki. Niczego w grze nie zmienia. Działa tylko razem z plikiem strażnika test-guard.txt; ustawia go skrypt testu i po teście czyści. Plik zdradza treść gry.", is_hidden: true, dont_save_default: true);

        BlockDevModesWithoutGuard();
    }

    public static void Describe()
    {
        if (_cat == null) return;
        string read = Input.Keys.Name(ParseKey(KeyItemRead, warn: false)), use = Input.Keys.Name(ParseKey(KeyUse, warn: false));
        foreach (var e in _cat.Entries)
        {
            string text = Localization.SettingsStrings.Get(e.Identifier);
            if (text == null) continue;
            try { e.Description = string.Format(text, read, use); }
            catch (FormatException) { e.Description = text; }
        }
    }

    public static IEnumerable<(KeyCode Was, KeyCode Now)> ChangedKeys()
    {
        if (_cat == null) yield break;
        foreach (var entry in _cat.Entries)
            if (entry is MelonPreferences_Entry<string> e && e.Identifier.StartsWith("Key", StringComparison.Ordinal)
                && Enum.TryParse(e.DefaultValue, out KeyCode was) && ParseKey(e, warn: false) is var now && now != was)
                yield return (was, now);
    }

    public static bool DevModesBlocked { get; private set; }

    public static bool TestGuardPresent
    {
        get
        {
            try { return System.IO.File.Exists(System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "MiSideAccess", PrefsGuard.FileName)); }
            catch { return false; }
        }
    }

    private static void BlockDevModesWithoutGuard()
    {
        if (TestGuardPresent) return;
        bool any = false;
        void Off(MelonPreferences_Entry<bool> e) { if (e != null && e.Value != e.DefaultValue) { e.Value = e.DefaultValue; any = true; } }
        void Reset(MelonPreferences_Entry<string> e) { if (e != null && e.Value != e.DefaultValue) { e.Value = e.DefaultValue; any = true; } }
        Off(DevMenuTour); Off(DevPhoneRun); Off(DevWalkRun); Off(DevBlackBox);
        Reset(DevWalkScene); Reset(DevWalkUntil); Reset(DevVoice); Reset(DevLanguage); Reset(DevWalkVariant);
#if FULL
        Reset(DevMenuRun); Off(DevMenuRunLast);
#endif
        if (!any) return;
        DevModesBlocked = true;
    }

    public static KeyCode ParseKey(MelonPreferences_Entry<string> entry, bool warn = true)
    {
        string name = entry?.Value;
        if (string.IsNullOrWhiteSpace(name)) return KeyCode.None;
        if (Enum.TryParse(name.Trim(), ignoreCase: true, out KeyCode key)) return key;

        if (warn) ModLog.Warn($"Nieznana nazwa klawisza \"{name}\" w {entry.Identifier}. Klawisz nieprzypisany.");
        return KeyCode.None;
    }
}
