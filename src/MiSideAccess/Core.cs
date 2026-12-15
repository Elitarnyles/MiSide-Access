using MelonLoader;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Phone;
using MiSideAccess.Phone.Games;
using MiSideAccess.Screens;
using MiSideAccess.Story;

[assembly: MelonInfo(typeof(MiSideAccess.Core), "MiSide Access", MiSideAccess.Core.Version, "Elitarny Les")]
[assembly: MelonGame("AIHASTO DEMO", "MiSide")]
[assembly: MelonGame("AIHASTO", "MiSideFull")]

namespace MiSideAccess;

public class Core : MelonMod
{
    public const string Version = "0.22.0";

    public static MelonLogger.Instance Log { get; private set; }

    public static bool Enabled { get; private set; } = true;

    public override void OnInitializeMelon()
    {
        Log = LoggerInstance;

        Edition.Detect();
        if (!Edition.Matches)
        {
            Enabled = false;
            try { Lang.Activate(Lang.LikelyPolish() ? Lang.Pl : Lang.En); } catch { }
            ModLog.Open();
            ModLog.Error($"Ten plik MiSide Access {Version} jest dla {Edition.Genitive(Edition.Compiled)}, a gra to {Edition.Nominative(Edition.Running)} ({Edition.RunningDescription}). Mod się wyłącza: do folderu Mods tej gry trzeba włożyć plik moda dla {Edition.Genitive(Edition.Running)}.");
            return;
        }

        Settings.Load();
        Lang.Init();
        ModLog.Open();
        Edition.LogInfo();
        if (Settings.DevModesBlocked)
            ModLog.Warn("Tryb testowy dewelopera był włączony w ustawieniach bez pliku strażnika test-guard.txt. Wyłączony; mod działa normalnie.");
        Speech.TestSink = Settings.AnyDevRun;
        if (Settings.DevRunCount > 1)
            ModLog.Line("TEST-FAIL", "włączone naraz dwa tryby testowe (DevPhoneRun, DevWalkRun, DevMenuTour); żaden test nie ruszy");
        else if (Settings.DevMenuTour.Value)
        {
            ModLog.Line("TEST", "tryb testowy DevMenuTour: mowa tylko do logu (SAY-TEST), mod sam chodzi po menu klawiszami podawanymi na niby");
            TestGuards.Install(HarmonyInstance);
#if FULL
            TestInput.Install(HarmonyInstance);
            MenuTourFull.Install(HarmonyInstance);
#endif
        }
        else if (Settings.DevPhoneRun.Value)
        {
            ModLog.Line("TEST", "tryb testowy DevPhoneRun: mowa tylko do logu (SAY-TEST), mod sam przejdzie grę w telefonie");
            TestGuards.Install(HarmonyInstance);
#if FULL
            TestInput.Install(HarmonyInstance);
#endif
        }
        else if (Settings.DevWalkRun.Value)
        {
            ModLog.Line("TEST", "tryb testowy DevWalkRun: mowa tylko do logu (SAY-TEST), mod sam wczyta lokację z chodzeniem i ją przejdzie");
            TestGuards.Install(HarmonyInstance);
            TestInput.Install(HarmonyInstance);
        }
        if (Settings.DevRunCount == 1)
        {
            TestMute.Install(HarmonyInstance);
#if FULL
            PrefsGuard.Init(Settings.DevMenuRun?.Value?.Trim() == "2" ? 2 : 1);
#else
            PrefsGuard.Init(1);
#endif
            if (PrefsGuard.RestoreOnly) PrefsGuard.End(true, "tylko przywrócenie ustawień gry z zaległej bazy (-TylkoPrzywroc)");
            TestGraphics.Init();
        }
#if FULL
        SafeInstall("GameAxisBridge", () => Input.GameAxisBridge.Install(HarmonyInstance));
        SafeInstall("ArcadeClickBridge", () => Gameplay.ArcadeClickBridge.Install(HarmonyInstance));
        SafeInstall("LinesInputBridge", () => Gameplay.LinesInputBridge.Install(HarmonyInstance));
        SafeInstall("HandInputBridge", () => Gameplay.HandInputBridge.Init(HarmonyInstance));
#endif
        LanguageNames.Load();
        Input.Keys.Rebind();

        ModLog.Info($"MiSide Access {Version} wczytany. Język moda: {Strings.LoadedLanguage} ({Lang.HowChosen}).");
        ModLog.Info("Klawisze w menu: strzałki w górę i w dół, Enter, Backspace wstecz, Delete wartość domyślna, "
                  + "F1 gdzie jestem, F2 zaznaczona pozycja, F3 cały ekran, F4 stan gry, "
                  + "nawiasy kwadratowe historia, lewy Alt z M mowa moda, lewy Ctrl cisza, F10 zrzut, F11 autotest.");
        ModLog.Info("Klawisze w telefonie: strzałki w górę i w dół albo Page Up i Page Down pozycja, z Shiftem grupa, "
                  + "Enter naciśnij, Home powtórz, End opisz, Backspace wstecz, B gdzie jestem; "
                  + "F1–F4 pytania, drugie szybkie naciśnięcie drugie pytanie.");
        ModLog.Info("Klawisze w chodzeniu: Page Up i Page Down cel, z Shiftem grupa; Home odczyt, Shift z Home idź, lewy Alt z Home teleport awaryjny; "
                  + "End opis, Shift z End zwróć się; Enter użyj, Shift z Enter przejdź; B gdzie jestem; przecinek i kropka obrót, ukośnik w tył; "
                  + "Z kucanie; G użycie z daleka; F1–F4 pytania.");

        if (UI.UiText.SelfCheck(out string textCheck))
            ModLog.Info($"Obróbka tekstu działa: {textCheck}");
        else
            ModLog.Error($"Obróbka tekstu NIE działa, etykiety menu mogą milczeć: {textCheck}");
    }

    private static void SafeInstall(string name, Action install)
    {
        try { install(); }
        catch (Exception ex)
        {
            PatchFailures++;
            ModLog.Error($"Łatka {name} się nie założyła: {ex.GetType().Name}: {ex.Message}. Reszta moda działa; ta część może milczeć.");
        }
    }

    public static int PatchFailures { get; private set; }

    public override void OnLateInitializeMelon()
    {
        if (!Enabled)
        {
            string text = Edition.Running == null ? Strings.T("msg.wrong_build_unknown", Version)
                : Strings.T("msg.wrong_build", Version, Edition.SpokenGenitive(Edition.Compiled), Edition.SpokenGenitive(Edition.Running));
            bool ok = false;
            try { if (A11y.ScreenReader.Available) ok = A11y.ScreenReader.Output(text, true); } catch { }
            ModLog.Line(ok ? "SAY" : "SAY-NOSR", "[startup] " + text);
            return;
        }
        _devWalk = Settings.DevWalkRun.Value;
        Speech.Initialize();
        Speech.ChoiceOpenHook = () => Story.ChoiceReader.Open;
        Speech.Say(Strings.T(Edition.IsFull ? "msg.ready_full" : "msg.ready", Version), interrupt: false, context: "startup");
        if (Edition.VersionMismatch)
            Speech.Say(Strings.T("msg.game_version_mismatch", Edition.RunningVersionLine ?? "?", Edition.ExpectedVersionLine), interrupt: false, context: "startup");
        if (PatchFailures > 0)
            Speech.Say(Strings.T("msg.patch_failed", PatchFailures), interrupt: false, context: "startup");
        if (Settings.DevModesBlocked)
            Speech.Say(Strings.T("msg.dev_blocked"), interrupt: false, context: "startup");
        if (Settings.SpeakHints.Value && Input.Keys.Help != UnityEngine.KeyCode.None)
            Speech.Say(KeyHelp.ReadySentence(), interrupt: false, context: "startup");
    }

    private enum Scope
    {
        Both,
        DemoOnly,
        FullOnly,
    }

    private static (string Name, Action Run)[] ForEdition(params (string Name, Action Run, Scope Scope)[] all) =>
        all.Where(s => s.Scope == Scope.Both || (s.Scope == Scope.DemoOnly ? Edition.IsDemo : Edition.IsFull))
           .Select(s => (s.Name, s.Run))
           .ToArray();

    private static readonly (string Name, Action Run)[] Steps = ForEdition(
        ("keys-frame",      Input.Keys.BeginFrame,              Scope.Both),
        ("probe-keys",      KeyLog.Tick,                        Scope.Both),
        ("global-keys",     Input.Keys.Update,                  Scope.Both),
        ("scene",           SceneKind.Tick,                     Scope.Both),
#if FULL
        ("ending-menu",     Screens.Full.EndingMenu.Tick,       Scope.FullOnly),
        ("keypad-code",     Scenes.Location6.Location6Keypad.MenuTick, Scope.FullOnly),
#endif
        ("screen",          ScreenTracker.Poll,                 Scope.Both),
        ("language-screen", LanguageScreen.Tick,                Scope.Both),
#if FULL
        ("loading-text",    Screens.Full.LoadingText.Tick,      Scope.FullOnly),
#endif
        ("menu-input",      MenuNavigator.Tick,                 Scope.Both),
        ("pause-input",     PauseMenu.Tick,                     Scope.Both),
#if FULL
        ("photo-input",     Screens.Full.PhotoMode.Tick,        Scope.FullOnly),
#endif
        ("focus",           FocusWatcher.Tick,                  Scope.Both),
#if FULL
        ("menu-notes",      Screens.Full.FullMenu.NotesTick,    Scope.FullOnly),
#endif
        ("start-watch",     StartWatcher.Tick,                  Scope.Both),
        ("gameplay-gate",   GameplayGate.Tick,                  Scope.Both),
        ("relocations",     Walk.Relocations.Tick,              Scope.Both),
        ("day-cards",       DayCards.Tick,                      Scope.Both),
        ("dialogue",        DialogueReader.Tick,                Scope.Both),
        ("character-sight", CharacterSight.Tick,                Scope.Both),
        ("face-watch",      FaceWatcher.Tick,                   Scope.Both),
        ("dialogue-3d",     Dialogue3DReader.Tick,              Scope.Both),
        ("voice-watch",     VoiceWatcher.Tick,                  Scope.Both),
        ("goals",           GoalWatcher.Tick,                   Scope.Both),
        ("hint-screen",     HintScreenWatcher.Tick,             Scope.Both),
        ("world-text",      WorldTextWatcher.Tick,              Scope.Both),
        ("scene-beats",     SceneBeats.Tick,                    Scope.Both),
        ("phone-watch",     PhoneEvents.Tick,                   Scope.Both),
        ("name-entry",      NameEntry.Tick,                     Scope.Both),
        ("phone-input",     PhoneNav.Tick,                      Scope.Both),
        ("phone-game",      PhoneGames.TickStep,                Scope.Both),
        ("walk-targets",    Walk.Targets.Tick,                  Scope.Both),
        ("junctions",       Walk.Junctions.Tick,                Scope.Both),
        ("way",             Walk.GameWay.Tick,                  Scope.Both),
        ("tetris-watch",    Walk.TetrisWatch.Tick,              Scope.Both),
        ("key-hint",        Walk.KeyHintWatcher.Tick,           Scope.Both),
#if FULL
        ("warned-use",      Gameplay.WarnedUseGuard.Tick,       Scope.FullOnly),
#endif
        ("choice",          ChoiceReader.Tick,                  Scope.Both),
#if FULL
        ("game-window",     TutorialWindow.Tick,                Scope.FullOnly),
#endif
        ("minigame",        MinigameHost.Tick,                  Scope.Both),
#if FULL
        ("arcade-watch",    Gameplay.ArcadeMinimum.Watch,       Scope.FullOnly),
#endif
        ("sequence",        A11y.RealTime.SequenceHost.Tick,    Scope.Both),
        ("herd",            A11y.RealTime.HerdGuide.Tick,       Scope.Both),
#if FULL
        ("escape",          A11y.RealTime.EscapeGuide.Tick,     Scope.FullOnly),
        ("gaze",            A11y.RealTime.GazeGuide.Tick,       Scope.FullOnly),
#endif
        ("walk-input",      Walk.WalkInput.Tick,                Scope.Both),
        ("walk-look",       Walk.Look.Tick,                     Scope.Both),
        ("walk-interact",   Walk.Interact.Tick,                 Scope.Both),
        ("walk-monitor",    Walk.Locomotion.Monitor,            Scope.Both),
        ("walk-lookbox",    Walk.LookBoxGuard.Tick,             Scope.Both),
        ("walk-reaction",   Walk.ReactionWatcher.Tick,          Scope.Both),
#if FULL
        ("collectibles",    Walk.Collectibles.Tick,             Scope.FullOnly),
#endif
        ("save-notice",     SaveNotice.Tick,                    Scope.Both),
        ("popup",           PopupWatcher.Tick,                  Scope.Both),
        ("coverage-end",    CoverageEnd.Tick,                   Scope.Both),
#if FULL
        ("range-hold",      Gameplay.RangeHold.Tick,            Scope.FullOnly),
#endif
        ("dev-phone",       PhoneAutopilot.Tick,                Scope.DemoOnly),
        ("dev-walk",        WalkAutopilot.Tick,                 Scope.Both),
        ("test-voice",      TestVoiceObserver.Tick,             Scope.Both),
#if FULL
        ("menu-tour",       MenuTourFull.Tick,                  Scope.FullOnly),
#else
        ("menu-tour",       MenuTour.Tick,                      Scope.DemoOnly),
#endif
        ("sequence-cues",   A11y.RealTime.SequenceHost.Cues,    Scope.Both),
        ("track-cue",       A11y.RealTime.TrackCue.Tick,        Scope.Both),
        ("sound",           A11y.Sound.ModAudio.Tick,           Scope.Both),
        ("test-perf",       TestPerf.Tick,                      Scope.Both),
        ("test-gfx",        TestGraphics.Tick,                  Scope.Both),
        ("test-focus",      TestFocus.Tick,                     Scope.Both),
        ("speech",          Speech.Pump,                        Scope.Both));

    private static readonly (string Name, Action Run)[] LateSteps = ForEdition(
        ("phone-highlight", PhoneActions.LateClearHighlights,   Scope.Both),
#if FULL
        ("menu-slider-shift", Screens.Full.FullMenu.LateSliderShift, Scope.FullOnly),
        ("window-highlight", TutorialWindow.LateClearHighlights, Scope.FullOnly),
#endif
        ("walk-drive",      Walk.Locomotion.Drive,              Scope.Both),
        ("sequence-drive",  A11y.RealTime.SequenceHost.Drive,   Scope.Both),
        ("herd-drive",      A11y.RealTime.HerdGuide.Drive,      Scope.Both),
#if FULL
        ("escape-drive",    A11y.RealTime.EscapeGuide.Drive,    Scope.FullOnly),
        ("gaze-drive",      A11y.RealTime.GazeGuide.Drive,      Scope.FullOnly),
        ("l11-turret",      Scenes.Location11.Location11Profile.LateTick, Scope.FullOnly),
        ("l12-chase",       Scenes.Location12.Location12Chase.LateDrive, Scope.FullOnly),
        ("l8-corridor",     Scenes.Location8.Location8Corridor.Drive, Scope.FullOnly),
#endif
        ("test-mute",       TestMute.Late,                      Scope.Both),
        ("black-box",       CzarnaSkrzynka.Tick,                Scope.Both));

    private static readonly int[] StepFailures = new int[Steps.Length];
    private static readonly string[] StepLastError = new string[Steps.Length];
    private static readonly int[] LateFailures = new int[LateSteps.Length];
    private static readonly string[] LateLastError = new string[LateSteps.Length];

    private const int StepFailureLogLimit = 3;

    public static IEnumerable<(string Name, int Failures, string LastError)> StepStates()
    {
        for (int i = 0; i < Steps.Length; i++)
            yield return (Steps[i].Name, StepFailures[i], StepLastError[i]);
        for (int i = 0; i < LateSteps.Length; i++)
            yield return ("late:" + LateSteps[i].Name, LateFailures[i], LateLastError[i]);
    }

    public override void OnUpdate()
    {
        if (Enabled) RunSteps(Steps, StepFailures, StepLastError);
        if (Enabled)
        {
            try { Lang.Poll(); }
            catch (Exception ex) { if (++_langPollFailures <= 3) ModLog.Line("STEP-FAIL", "lang-poll: " + ModLog.FirstLine(ex.Message)); }
        }
        if (Enabled && ++_nameFrames % 600 == 0)
        {
            try { string n = Il2Cpp.GlobalGame.namePlayer; if (!string.IsNullOrEmpty(n)) ModLog.PlayerName = n; }
            catch { }
        }
    }

    private static int _nameFrames;
    private static int _langPollFailures;

    public override void OnLateUpdate()
    {
        if (Enabled && LateSteps.Length > 0) RunSteps(LateSteps, LateFailures, LateLastError);
    }

    public override void OnFixedUpdate()
    {
        if (!_devWalk || !Enabled) return;
        try { Walk.Locomotion.FixedProbe(); }
        catch { }
    }

    private static bool _devWalk;

    private static readonly Dictionary<string, long> PerfTicks = new();
    private static long _perfFrames;

    public static string PerfReport()
    {
        if (_perfFrames == 0) return "brak pomiaru";
        double freq = System.Diagnostics.Stopwatch.Frequency / 1000.0;
        var parts = PerfTicks.OrderByDescending(kv => kv.Value)
            .Select(kv => $"{kv.Key} {kv.Value / freq / _perfFrames:F2} ms");
        double total = PerfTicks.Values.Sum() / freq / _perfFrames;
        return $"razem {total:F2} ms na klatkę w {_perfFrames} klatkach, najdłuższa klatka {_perfMaxFrame / freq:F2} ms ({_perfMaxStep}; {_perfMaxWhere}), najdłuższa w sekwencji {_perfMaxSeqFrame / freq:F2} ms ({_perfMaxSeqStep}); " + string.Join(", ", parts);
    }

    public static double PerfMaxMs() => _perfMaxFrame / (System.Diagnostics.Stopwatch.Frequency / 1000.0);

    private static long _perfMaxFrame;
    private static string _perfMaxStep = "-";
    private static string _perfMaxWhere = "-";
    private static long _perfMaxSeqFrame;
    private static string _perfMaxSeqStep = "-";

    public static (double Ms, string Step) PerfMaxInSequence() => (_perfMaxSeqFrame / (System.Diagnostics.Stopwatch.Frequency / 1000.0), _perfMaxSeqStep);

    public static double PerfTotalMs()
    {
        if (_perfFrames == 0) return 0;
        return PerfTicks.Values.Sum() / (System.Diagnostics.Stopwatch.Frequency / 1000.0) / _perfFrames;
    }

    private static bool IsWalkStep(string name) =>
        name.StartsWith("walk-") || name == "dialogue-3d" || name == "world-text" || name == "scene-beats" || name == "key-hint" || name == "tetris-watch"
        || name == "choice" || name == "character-sight" || name == "save-notice" || name == "face-watch"
        || name == "minigame" || name == "popup" || name == "sound" || name == "sequence" || name == "sequence-cues"
        || name == "relocations" || name == "junctions" || name == "track-cue" || name == "arcade-watch" || name == "herd" || name == "way" || name == "escape";

    private static void RunSteps((string Name, Action Run)[] steps, int[] failures, string[] lastErrors)
    {
        bool perf = _devWalk && Gameplay.GameplayGate.InWalkFamily;
        if (perf && ReferenceEquals(steps, Steps)) _perfFrames++;
        long frameTicks = 0, worstStep = 0;
        string worstName = null;
        for (int i = 0; i < steps.Length; i++)
        {
            long t0 = perf ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            try
            {
                steps[i].Run();
                if (perf && IsWalkStep(steps[i].Name))
                {
                    long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
                    PerfTicks.TryGetValue(steps[i].Name, out long acc);
                    PerfTicks[steps[i].Name] = acc + dt;
                    frameTicks += dt;
                    if (dt > worstStep) { worstStep = dt; worstName = steps[i].Name; }
                }
                if (failures[i] > StepFailureLogLimit)
                    ModLog.Line("STEP-OK", $"{steps[i].Name} znowu działa po {failures[i]} błędach.");
                failures[i] = 0;
            }
            catch (Exception ex)
            {
                int n = ++failures[i];
                lastErrors[i] = $"{ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}";
                if (n <= StepFailureLogLimit)
                    ModLog.Line("STEP-FAIL", $"{steps[i].Name}: {ex}");
                else if (n == StepFailureLogLimit + 1)
                    ModLog.Line("STEP-FAIL", $"{steps[i].Name} nadal zawodzi; cisza w logu aż do wyzdrowienia.");

                if (n == 1)
                {
                    try { History.Add(Strings.T("hist.step_failed", steps[i].Name)); }
                    catch {  }
                }
            }
        }
        if (perf && frameTicks > _perfMaxFrame)
        {
            _perfMaxFrame = frameTicks;
            _perfMaxStep = worstName ?? "-";
            try { _perfMaxWhere = $"lokacja [{Game.SceneKind.BuildIndex}], {UnityEngine.Time.realtimeSinceStartup:F0} s od startu{(A11y.RealTime.SequenceHost.Owns ? ", w sekwencji" : string.Empty)}"; } catch { }
        }
        if (perf && A11y.RealTime.SequenceHost.Owns && frameTicks > _perfMaxSeqFrame)
        {
            _perfMaxSeqFrame = frameTicks;
            _perfMaxSeqStep = worstName ?? "-";
        }
    }

    public override void OnPreferencesSaved()
    {
        if (!Enabled) return;
        Input.Keys.Rebind();
        Lang.Reload();
        Settings.Describe();
    }

    public override void OnSceneWasInitialized(int buildIndex, string sceneName)
    {
        if (!Enabled) return;
        GameRefs.Reset();
        MenuModel.ResetCache();
        SceneKind.OnSceneInitialized(buildIndex);
        SceneKind.OnScene(buildIndex);
        ScreenTracker.OnScene(buildIndex);
#if FULL
        Screens.Full.EndingMenu.OnScene(buildIndex);
#endif
        StartWatcher.OnScene(buildIndex);
        GameplayReset.OnScene(buildIndex);
        TestGuards.OnScene(buildIndex);
        try { TestGraphics.OnScene(buildIndex); } catch { }
        ModLog.Line("SCENE", buildIndex <= SceneKind.MenuIndex
            ? $"[{buildIndex}] {sceneName}"
            : $"[{buildIndex}] (scena rozgrywki)");
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        if (!Enabled) return;
        ModLog.Line("SCENE-UNLOAD", buildIndex <= SceneKind.MenuIndex
            ? $"[{buildIndex}] {sceneName}"
            : $"[{buildIndex}] (scena rozgrywki); lokacja przed odczytem [{SceneKind.BuildIndex}]");
        try { SceneKind.OnSceneUnloaded(buildIndex); } catch (Exception ex) { ModLog.Line("SCENE-UNLOAD", "SceneKind: " + ModLog.FirstLine(ex.Message)); }
        try { GameplayReset.OnSceneUnloaded(buildIndex); } catch (Exception ex) { ModLog.Line("SCENE-UNLOAD", "reset: " + ModLog.FirstLine(ex.Message)); }
    }

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        if (!Enabled) return;
        try { TestVoice.OnSceneLoaded(buildIndex); }
        catch (Exception ex) { ModLog.Line("TEST-VOICE-SET", "wyjątek: " + ModLog.FirstLine(ex.Message)); }
    }

    public override void OnApplicationQuit()
    {
        if (Enabled) CzarnaSkrzynka.Close();
        ModLog.Info("Zamykanie gry.");
#if FULL
        if (Enabled && Settings.DevMenuTour.Value) MenuTourFull.OnQuit();
#endif
        if (Enabled) Speech.Shutdown();
        ModLog.Close();
    }
}
