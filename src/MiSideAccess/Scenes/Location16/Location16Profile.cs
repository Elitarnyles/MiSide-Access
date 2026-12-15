#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using GameEnd = Il2Cpp.Location16;

namespace MiSideAccess.Scenes.Location16;

internal sealed class Location16Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.TwentiethLocationIndex;
    public bool HasWalking => true;

    internal static string S(string key) => Location16Strings.Get(key);
    internal static string F(string key, params object[] a) => Location16Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    internal static Location16Profile Inst { get; private set; }

    internal const string RoomKey = RealRoom.RoomFurniture.Room;
    private static readonly RoomInfo RoomI = Location16Strings.Room("room.pokoj", RoomKey);

    public Location16Profile() { Inst = this; }

    internal bool Entered { get; private set; }
    internal bool HintSeen { get; private set; }
    internal bool DeleteSeen { get; private set; }
    internal bool LastSaid { get; private set; }
    internal float MinRun { get; private set; } = 1f;

    private GameEnd _loc;
    private float _enterAt, _wakeAt, _deleteAt, _logAt, _findAt;
    private bool _phoneSaid, _dropSaid, _slowSaid, _shotEnter;
    private readonly HashSet<string> _shots = new(StringComparer.Ordinal);

    public void Reset()
    {
        _loc = null;
        _enterAt = _wakeAt = _deleteAt = _logAt = _findAt = -1f;
        Entered = HintSeen = DeleteSeen = LastSaid = false;
        _phoneSaid = _dropSaid = _slowSaid = _shotEnter = false;
        MinRun = 1f;
        _shots.Clear();
    }

    private GameEnd Loc
    {
        get
        {
            if (_loc != null && WorldRefs.Alive(_loc)) return _loc;
            _loc = null;
            if (Now - _findAt < 1f) return null;
            _findAt = Now;
            try
            {
                foreach (var c in UnityEngine.Object.FindObjectsOfType<GameEnd>())
                    if (c != null && c.gameObject.scene.buildIndex == SceneKind.TwentiethLocationIndex) { _loc = c; break; }
            }
            catch { }
            return _loc;
        }
    }

    internal static string PlayerClip()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
            return a?.animationStart?.name;
        }
        catch { return null; }
    }

    internal (float Run, float Stop, bool Playing, bool Ready) TimeState()
    {
        var l = Loc;
        if (l == null) return (-1f, -1f, false, false);
        try { return (l.timeScaleRun, l.timeStop, l.playStopTime, l.ready); } catch { return (-1f, -1f, false, false); }
    }

    private void Shot(string name)
    {
        if (!_shots.Add(name)) return;
        A11y.RealTime.FrameProbe.Shot(name);
    }

    public void TickBeats()
    {
        float now = Now;
        string clip = PlayerClip();
        if (!Entered)
        {
            Entered = true;
            _enterAt = now;
            ModLog.Line("L18-STEP", $"wejście: {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}; klip gracza {clip ?? "-"}");
            SceneBeats.Important("l18.enter", S("b.enter"), valid: () => !DeleteSeen, maxReturns: 1, explain: false);
        }
        if (!_shotEnter)
        {
            foreach (var at in new[] { 1f, 3f, 6f, 10.5f, 12.8f })
                if (now - _enterAt >= at) Shot(FormattableString.Invariant($"wejscie-{at:F1}"));
            if (now - _enterAt > 13f) _shotEnter = true;
        }
        if (clip != null && clip.Contains("Awake") && _wakeAt < 0f) { _wakeAt = now; ModLog.Line("L18-STEP", "przebudzenie (animacja gracza)"); }
        if (!_phoneSaid && _wakeAt >= 0f && now - _wakeAt >= 10.4f && !DeleteSeen)
        {
            _phoneSaid = true;
            ModLog.Line("L18-STEP", "telefon w ręce");
            SceneBeats.Once("l18.phone", S("s.phone"), valid: () => !DeleteSeen, maxReturns: 1);
            Shot("telefon");
        }
        if (!HintSeen && KeyHintWatcher.VisibleHint() is { } h)
        {
            HintSeen = true;
            ModLog.Line("L18-STEP", $"prośba gry o klawisz: {h.Key}: {h.Description}");
            Shot("prosba");
        }
        if (!DeleteSeen && clip != null && clip.Contains("DeleteGame"))
        {
            DeleteSeen = true;
            _deleteAt = now;
            ModLog.Line("L18-STEP", "klawisz gracza: usuwanie gry (animacja gracza)");
            SceneBeats.Important("l18.delete", S("b.delete"), valid: () => !LastSaid, explain: false, preempt: true, keyMoment: true);
        }
        if (DeleteSeen)
        {
            float e = now - _deleteAt;
            foreach (var at in new[] { 0.5f, 3.0f, 4.5f, 6.1f, 10f, 20f, 26f })
                if (e >= at) Shot(FormattableString.Invariant($"usuniecie-{at:F1}"));
            if (!_dropSaid && e >= 6.0f)
            {
                _dropSaid = true;
                ModLog.Line("L18-STEP", "telefon upada (zdarzenie animacji)");
                SceneBeats.Important("l18.drop", S("b.drop"), valid: () => !LastSaid, maxReturns: 1, explain: false);
            }
        }
        var (run, stop, playing, ready) = TimeState();
        if (run >= 0f && run < MinRun) MinRun = run;
        if (!_slowSaid && playing && run >= 0f && run < 0.6f)
        {
            _slowSaid = true;
            ModLog.Line("L18-STEP", FormattableString.Invariant($"zwalnianie czasu: timeScaleRun {run:F2}"));
            SceneBeats.Important("l18.slow", S("b.slow"), valid: () => !LastSaid, maxReturns: 1, explain: false, keyMoment: true);
        }
        if (!LastSaid && playing && run >= 0f && run <= 0.051f && stop >= 0.8f)
        {
            LastSaid = true;
            ModLog.Line("L18-STEP", FormattableString.Invariant($"ostatnia chwila: timeScaleRun {run:F2}, timeStop {stop:F2} s"));
            SceneBeats.Important("l18.last", S("b.last"), valid: () => !Screens.Full.EndingMenu.CutsceneOver, maxReturns: 1, explain: false, keyMoment: true);
            Shot("ostatnia");
        }
        if (_logAt < 0f || now - _logAt >= 1f)
        {
            _logAt = now;
            float ts = -1f;
            try { ts = Time.timeScale; } catch { }
            ModLog.Line("L18-TIME", FormattableString.Invariant($"timeScale {ts:F2}, timeScaleRun {run:F2}, timeStop {stop:F2}, playStopTime {playing}, ready {ready}, klip gracza {clip ?? "-"}"));
        }
    }

    public string RoomOf(Vector3 p) => RoomKey;
    public RoomInfo Room(string key) => key == RoomKey ? RoomI : null;
    public IReadOnlyList<DoorDef> Doors => Array.Empty<DoorDef>();
    public string DoorLabel(DoorDef door, string fromRoom) => null;
    public string InteractiveName(string colliderPath, string componentPath) => null;
    public void AddTargets(List<Target> list) => list.Clear();
    public string DescribeExtra(Target t) => null;
    public void CollectWorldTexts(List<WorldText> list) { }
    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();
    public string ItemName(string itemObjectName) => itemObjectName;
    public string Plural(string itemName, int n) => null;
    public int CoverageCut() => 0;
    public bool IsEventZone(Collider c) => false;
    public IReadOnlyList<FurnitureDef> Furniture => Array.Empty<FurnitureDef>();
    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Array.Empty<(string, string)>();
    public GameObject FindObject(string path) => null;
    public bool QuietModeSentences => true;
    public bool SkipWalkIntro => true;
    public string PauseExitNote => S("pause.note");

    public string F1Override()
    {
        var (run, _, playing, _) = TimeState();
        if (playing && run >= 0f && run < 0.95f) return S("f1.slow");
        if (DeleteSeen) return S("f1.delete");
        if (KeyHintWatcher.VisibleHint() is { } h) return string.IsNullOrWhiteSpace(h.Description) ? S("f1.wait_plain") : F("f1.wait", h.Description.Trim().TrimEnd('.'));
        return S("f1.wake");
    }
}
#endif
