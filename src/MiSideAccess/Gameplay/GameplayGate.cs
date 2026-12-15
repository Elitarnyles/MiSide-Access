using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Phone;
using MiSideAccess.Phone.Games;
using MiSideAccess.Scenes;
using MiSideAccess.Screens;
using MiSideAccess.Story;
using UnityEngine;
using UnityEngine.SceneManagement;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Gameplay;

public enum GameplayMode
{
    None,
    Phone,
    Name,
    Walk,
    Hold,
    Tetris,
}

public static class GameplayGate
{
    public static GameplayMode Mode { get; private set; } = GameplayMode.None;

    public static string Reason { get; private set; } = string.Empty;

    public static float ModeSince { get; private set; }

    private static string _overrideSentence;

    public static string HoldSentence => Mode == GameplayMode.Hold ? _overrideSentence : null;

    public static string HoldKeyText()
    {
        string s = HoldSentence;
        if (!string.IsNullOrEmpty(s)) return s;
        if (Mode == GameplayMode.Hold && Reason == "gate.choice") return Strings.T("choice.waiting");
        return Strings.T("msg.hold_key", Strings.T(Reason));
    }

    private static bool _phoneAnnounced;
    private static bool _walkIntroSaid;
    private static bool _walkIntroEver;
    private static float _firstWalkAt = -1f;
    private static bool _holdSaid;

    private const float HoldAnnounceSeconds = 1.5f;

    private const float HoldStartSeconds = 0.5f;

    private const float UseHoldWindow = 1.5f;

    private const float StartupHoldSeconds = 1.2f;

    private const float WalkIntroMaxWait = 12f;

    public static void Reset()
    {
        Mode = GameplayMode.None;
        Reason = string.Empty;
        ModeSince = 0f;
        _overrideSentence = null;
        _phoneAnnounced = false;
        _walkIntroSaid = false;
        _firstWalkAt = -1f;
        _holdSaid = false;
    }

    public static void MarkHoldAnnounced() => _holdSaid = true;

    public static bool IsWalkFamily(GameplayMode m) =>
        m == GameplayMode.Walk || m == GameplayMode.Hold || m == GameplayMode.Tetris;

    public static bool InWalkFamily => IsWalkFamily(Mode);

    public static bool InFirstLocation
    {
        get
        {
            if (!SceneKind.IsFirstLocation) return false;
            return InCoveredScene;
        }
    }

    public static bool InCoveredScene
    {
        get
        {
            if (!SceneKind.IsCovered) return false;
            if (ScreenTracker.CurrentId != "gameplay") return false;
            if (!GameRefs.Playing) return false;
            try { return Time.timeScale > 0f; } catch { return false; }
        }
    }

    public static void Tick()
    {
        GameplayReset.Check();
        var prev = Mode;
        string prevReason = Reason;
        Mode = Compute(out string reason);
        Reason = reason;
        float now = Time.realtimeSinceStartup;
        if (Mode != prev)
        {
            float lasted = now - ModeSince;
            ModeSince = now;
            ModLog.Line("MODE", $"{prev} -> {Mode}");
            if (IsWalkFamily(Mode) || IsWalkFamily(prev)) ModLog.Line("GATE", $"{prev} -> {Mode} ({reason}); poprzedni trwał {lasted:F1} s");
            OnModeChanged(prev, Mode, lasted);
        }
        else if (Mode == GameplayMode.Hold && reason != prevReason)
        {
            ModLog.Line("GATE", $"Hold: {prevReason} -> {reason}");
        }

        if ((Mode == GameplayMode.Phone || Mode == GameplayMode.Name) && !_phoneAnnounced)
        {
            _phoneAnnounced = true;
            string text = Strings.T("msg.phone_mode");
            Speech.Say(text, interrupt: false, context: "mode", holdKey: "mode",
                valid: () => Mode == GameplayMode.Phone || Mode == GameplayMode.Name);
            History.Add(text);
        }

        WalkAnnouncements(now);
    }

    private static void OnModeChanged(GameplayMode prev, GameplayMode now, float lasted)
    {
        if (now == GameplayMode.Hold) _holdSaid = false;

        if (now == GameplayMode.Walk && prev == GameplayMode.Hold && _walkIntroSaid && lasted >= HoldAnnounceSeconds)
        {
#if FULL
            if (QuietModeNow(out string quiet)) { ModLog.Line("GATE", $"powrót do chodzenia bez zdania: {quiet}"); return; }
#endif
            Speech.Say(Strings.T("msg.can_move"), interrupt: false, context: "mode", holdKey: "mode", valid: () => Mode == GameplayMode.Walk);
        }
    }

    private static void WalkAnnouncements(float now)
    {
        if (!IsWalkFamily(Mode)) return;

        if (Mode == GameplayMode.Walk && _firstWalkAt < 0f) _firstWalkAt = now;

#if FULL
        if (SceneProfiles.Current?.SkipWalkIntro ?? false) return;
#endif

        if (!_walkIntroSaid && _firstWalkAt >= 0f && Mode == GameplayMode.Walk)
        {
            if (_walkIntroEver)
            {
                _walkIntroSaid = true;
                ModLog.Line("WALK-INTRO", "pominięta: padła już w tym uruchomieniu gry");
            }
            else
            {
                bool busy = Speech.ProtectedBusy();
                if (!busy || now - _firstWalkAt >= WalkIntroMaxWait)
                {
                    _walkIntroSaid = true;
                    _walkIntroEver = true;
                    string text = Strings.T("msg.walk_intro", Keys.Name(Keys.ItemNext), Keys.Name(Keys.ItemPrev), Keys.Name(Keys.ItemRead), Keys.Name(Keys.Use), Keys.Name(Keys.Info1));
                    if (Keys.Help != KeyCode.None) text += " " + KeyHelp.ReadySentence();
                    Speech.Say(text, interrupt: false, context: "mode");
                    History.Add(text);
                    ModLog.Line("WALK-INTRO", busy ? "po czasie, mowa jeszcze trwa" : "po ciszy");
                }
            }
        }

        if (Mode == GameplayMode.Hold && !_holdSaid && _walkIntroSaid && now - ModeSince >= HoldStartSeconds)
        {
            _holdSaid = true;
            if (_overrideSentence != null) { ModLog.Line("GATE", $"trzymanie z klawiszami gracza ({Reason}): zdanie mówi profil"); return; }
#if FULL
            if (QuietModeNow(out string quiet)) { ModLog.Line("GATE", $"trzymanie bez zdania: {quiet}"); return; }
#endif
            bool own = Reason != "gate.look" && ModeSince - Walk.ReactionWatcher.LastUseAt is >= -0.2f and <= UseHoldWindow;
            if (own) ModLog.Line("GATE", "trzymanie po użyciu przez gracza: bez zdania");
            else
            {
                string key = Reason == "gate.look" ? "msg.hold_look" : "msg.hold_body";
                Speech.Say(Strings.T(key), interrupt: false, context: "mode", holdKey: "mode", valid: () => Mode == GameplayMode.Hold);
            }
        }
    }

#if FULL
    private static bool QuietModeNow(out string why)
    {
        why = null;
        try { if (A11y.RealTime.EscapeGuide.Available) { why = "ucieczka (automat mówi krótko sam)"; return true; } } catch { }
        try { if (A11y.RealTime.GazeGuide.Available) { why = "pościg (automat spojrzeń mówi krótko sam)"; return true; } } catch { }
        try { if (SceneProfiles.Current?.QuietModeSentences ?? false) { why = "chwilę opisuje profil sceny"; return true; } } catch { }
        if (RangeHold.Active) { why = "mod trzyma postać na końcu zasięgu"; return true; }
        return false;
    }
#endif

    public static GameplayMode ComputeNow()
    {
        try { return Compute(out _); } catch { return GameplayMode.None; }
    }

    private static GameplayMode Compute(out string reason)
    {
        reason = string.Empty;
        if (SceneKind.IsFirstLocation)
        {
            var phone = ComputePhone();
            if (phone != GameplayMode.None || !SceneProfiles.CurrentHasWalking) return phone;
        }
        if (!SceneProfiles.CurrentHasWalking) return GameplayMode.None;
        if (!InCoveredScene) return GameplayMode.None;

        var pm = WorldRefs.PlayerMove;
        if (pm == null || !WorldRefs.PlayerActive)
        {
            var keep = MinigameHost.FindKeepingFamily();
            if (keep != null)
            {
                reason = "gate.minigame";
                try { _overrideSentence = keep.HoldSentence; } catch { _overrideSentence = null; }
                return GameplayMode.Hold;
            }
            return GameplayMode.None;
        }
        var gc = WorldRefs.GameController;

        if (Time.realtimeSinceStartup - GameplayReset.SceneStartedAt < StartupHoldSeconds)
        {
            reason = "gate.animation";
            return GameplayMode.Hold;
        }

        try
        {
            if (gc != null)
            {
                var tetris = gc.tetrisObject;
                bool playing = false;
#if FULL
                try { playing = gc.tetrisPlay; } catch { }
#endif
                if ((tetris != null && tetris.activeSelf) || gc.timeAFK < 0f || playing)
                {
                    reason = "gate.tetris";
                    return GameplayMode.Tetris;
                }
            }
        }
        catch { }

        if (ChoiceReader.Open) { reason = "gate.choice"; return GameplayMode.Hold; }

        try
        {
            var profile = SceneProfiles.Current;
            if (profile != null && profile.HoldOverride(out string key, out string sentence) && !string.IsNullOrEmpty(key))
            {
                reason = key;
                _overrideSentence = sentence;
                return GameplayMode.Hold;
            }
        }
        catch { }
        _overrideSentence = null;

        try
        {
            if (pm.animationRun) { reason = "gate.animation"; return GameplayMode.Hold; }
            if (pm.lookTarget != null || pm.lookTime > 0f) { reason = "gate.look"; return GameplayMode.Hold; }
            if (pm.dontMove)
            {
#if FULL
                if (!pm.stopMouseMove && pm.timeCameraFreeze <= 0f && !(gc != null && gc.cutsceneRun)) { reason = "gate.look_only"; return GameplayMode.Hold; }
#endif
                reason = "gate.dont_move";
                return GameplayMode.Hold;
            }
        }
        catch { }

        try
        {
            if (gc != null)
            {
                if (gc.cutsceneRun) { reason = "gate.cutscene"; return GameplayMode.Hold; }
            }
        }
        catch { }

        try
        {
            if (ConsoleMain.active || ConsoleMain.cameraFly) { reason = "gate.console"; return GameplayMode.Hold; }
        }
        catch { }

        reason = "gate.free";
        return GameplayMode.Walk;
    }

    private static GameplayMode ComputePhone()
    {
        if (!InFirstLocation) return GameplayMode.None;
        var tm = PhoneRefs.Tama;
        if (tm == null) return GameplayMode.None;
        try
        {
            if (!tm.play) return GameplayMode.None;
            var player = GlobalTag.player;
            if (player != null && player.activeSelf) return GameplayMode.None;
        }
        catch { return GameplayMode.None; }

        return NameEntry.KeyboardVisible ? GameplayMode.Name : GameplayMode.Phone;
    }

    public static bool LookOnly => Mode == GameplayMode.Hold && Reason == "gate.look_only";

    public static bool CanTurnView(out string why)
    {
        why = null;
        var pm = WorldRefs.PlayerMove;
        if (pm == null) { why = "gate.none"; return false; }
        try
        {
            if (pm.animationRun) { why = "gate.animation"; return false; }
            if (pm.lookTarget != null || pm.lookTime > 0f) { why = "gate.look"; return false; }
            if (pm.stopMouseMove || pm.timeCameraFreeze > 0f) { why = "gate.view_held"; return false; }
        }
        catch { why = "gate.none"; return false; }
        return true;
    }
}

public static class CoverageEnd
{
    private static bool _said;
    private static bool _midSaid;
    private static int _midScene = -1;

    public static void Tick()
    {
        int idx = SceneKind.BuildIndex;
        if (SceneKind.IsCovered) _said = false;
#if FULL
        if (SceneKind.BeyondCoverage)
        {
            if (_said || !GameRefs.Playing && Time.realtimeSinceStartup - SceneKind.BeyondSince < 5f) return;
            float since = Time.realtimeSinceStartup - SceneKind.BeyondSince;
            bool held = false;
            try { var pm = WorldRefs.PlayerMove; held = pm != null && ((pm.dontMove && !RangeHold.Active) || pm.animationRun); } catch { }
            if (held && since < 5f) return;
            _said = true;
            string own = null;
            try { own = SceneProfiles.For(SceneKind.BeyondIndex)?.AfterRangeText; } catch { }
            string text = SceneKind.BeyondMid
                ? (own != null ? string.Format(own, Core.Version) : Strings.T("thr.after_save", Core.Version))
                : Strings.T("msg.coverage_end", Core.Version);

            Speech.Say(text, interrupt: false, context: "coverage");
            History.Add(text);
            ModLog.Line("COVERAGE", $"scena [{SceneKind.BeyondIndex}] poza zasięgiem wersji {Core.Version} (aktywna [{idx}], {since:F1} s po zgłoszeniu{(SceneKind.BeyondMid ? ", na zapisie gry" : string.Empty)})");
            return;
        }
#endif

        if (!_said && SceneKind.LocationBeyond && GameRefs.Playing)
        {
            _said = true;
            string text = Strings.T("msg.coverage_end", Core.Version);
            Speech.Say(text, interrupt: false, context: "coverage");
            History.Add(text);
            ModLog.Line("COVERAGE", $"scena [{idx}] poza zasięgiem wersji {Core.Version}");
            return;
        }

        if (_midScene != idx) { _midScene = idx; _midSaid = false; }
        if (_midSaid) return;
        var p = SceneProfiles.Current;
        if (p == null) return;
        int cut = 0;
        try { cut = p.CoverageCut(); } catch { }
        if (cut <= 0) return;
        _midSaid = true;
        string mid = Strings.T("msg.coverage_end_mid", Core.Version);
        Speech.Say(mid, interrupt: false, context: "coverage");
        History.Add(mid);
        ModLog.Line("COVERAGE", $"punkt awaryjny K{cut} w scenie [{idx}]: dalej poza zasięgiem wersji {Core.Version}");
    }
}

public static class GameplayReset
{
    public static void OnScene(int buildIndex)
    {
        if (SceneKind.BuildIndex != buildIndex)
        {
            ModLog.Line("SCENE", $"[{buildIndex}] wczytana, ale lokacja to [{SceneKind.BuildIndex}] (aktywna scena Unity [{SceneKind.UnityActiveIndex}]); stan rozgrywki zostaje");
            return;
        }
        Check();
    }

    private static int _sceneHandle = int.MinValue;

    public static float SceneStartedAt { get; private set; } = float.NegativeInfinity;

    public static void Check()
    {
        SceneKind.Tick();
        int handle = SceneKind.ActiveHandle;
        if (handle == 0 || handle == _sceneHandle) return;
        _sceneHandle = handle;
        SceneStartedAt = Time.realtimeSinceStartup;
        if (SceneKind.IsGameplay) ModLog.Line("RESET", $"stan rozgrywki od nowa: lokacja [{SceneKind.BuildIndex}], aktywna scena Unity [{SceneKind.UnityActiveIndex}]");
        Speech.LocationChanged();
        ResetAll();
    }

    public static void OnSceneUnloaded(int buildIndex)
    {
        if (buildIndex < SceneKind.FirstGameplayIndex || buildIndex == SceneKind.BuildIndex) return;
        Safe(() => Walk.Targets.MarkDirty("rozładowanie poprzedniej sceny"));
        Safe(() => Walk.PathPlanner.Bump("rozładowanie poprzedniej sceny", clearMarks: true));
        Safe(Walk.EventZones.Reset);
        Safe(Walk.Darkness.Reset);
        Safe(Walk.Relocations.Reset);
        Safe(Walk.Junctions.Reset);
        Safe(Walk.GameWay.Reset);
        Safe(() => A11y.RealTime.AutoGuide.ForgetGraph("rozładowanie poprzedniej sceny"));
        ModLog.Line("RESET-LIGHT", $"rozładowana scena [{buildIndex}]; lokacja [{SceneKind.BuildIndex}] bez zmian: przegląd celów, tras, stref i świateł od nowa");
    }

    private static void Safe(Action a)
    {
        try { a(); }
        catch (Exception ex) { ModLog.Line("RESET-FAIL", ex.GetType().Name + ": " + ModLog.FirstLine(ex.Message)); }
    }

    private static void ResetAll()
    {
        Safe(Walk.Locomotion.Reset);
        Safe(PhoneRefs.Reset);
        Safe(WorldRefs.Reset);
        Safe(GameplayGate.Reset);
        Safe(PhoneState.Reset);
        Safe(PhoneNav.Reset);
        Safe(PhoneEvents.Reset);
        Safe(PhoneActions.Reset);
        Safe(PhoneGames.Reset);
        Safe(NameEntry.Reset);
        Safe(DayCards.Reset);
        Safe(DialogueReader.Reset);
        Safe(GoalWatcher.Reset);
        Safe(HintScreenWatcher.Reset);
        Safe(Dialogue3DReader.Reset);
        Safe(WorldTextWatcher.Reset);
        Safe(SceneBeats.Reset);
        Safe(SceneProfiles.ResetAll);
        Safe(() => { if (SceneKind.Entry == LocationEntry.Chain) SceneBeats.CarryFrom(SceneProfiles.For(SceneKind.PreviousIndex)); });
        Safe(Walk.Targets.Reset);
        Safe(Walk.WalkNav.Reset);
        Safe(Walk.PathPlanner.Reset);
        Safe(Walk.Look.Reset);
        Safe(Walk.Interact.Reset);
        Safe(Walk.KeyHintWatcher.Reset);
        Safe(Walk.ReactionWatcher.Reset);
        Safe(Walk.TetrisWatch.Reset);
        Safe(Walk.Crouch.Reset);
        Safe(ChoiceReader.Reset);
        Safe(CharacterSight.Reset);
        Safe(SaveNotice.Reset);
        Safe(Walk.LookBoxGuard.Reset);
        Safe(Walk.EventZones.Reset);
        Safe(Walk.Darkness.Reset);
        Safe(FaceWatcher.Reset);
        Safe(MinigameHost.Reset);
        Safe(A11y.RealTime.SequenceHost.Reset);
        Safe(Walk.Relocations.Reset);
        Safe(Walk.SightLine.Reset);
        Safe(Walk.Junctions.Reset);
        Safe(A11y.RealTime.TrackCue.Reset);
        Safe(A11y.RealTime.HerdGuide.Reset);
        Safe(Walk.GameWay.Reset);
#if FULL
        Safe(A11y.RealTime.EscapeGuide.Reset);
        Safe(A11y.RealTime.GazeGuide.Reset);
        Safe(LinesInputBridge.ReleaseInput);
        Safe(HandInputBridge.ReleaseInput);
#endif
        Safe(PopupWatcher.Reset);
        Safe(VoiceWatcher.Reset);
#if FULL
        Safe(TutorialWindow.Reset);
        Safe(ArcadeMinimum.Reset);
        Safe(WarnedUseGuard.Reset);
#endif
    }
}
