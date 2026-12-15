#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location20;

internal sealed partial class Location20Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.FifteenthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    internal readonly Location20Run Run;
    internal readonly Location20Arena Arena;
    private readonly Gameplay.IMinigame[] _minigames;

    internal static string S(string key) => Location20Strings.Get(key);
    internal static string F(string key, params object[] a) => Location20Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    internal static Location20Profile Inst { get; private set; }

    internal static string WithWeights(string answer, int n, bool second)
    {
        if (second || n != 1) return answer;
        string w = null;
        try { w = SceneBeats.UnheardWeights(); } catch { }
        if (string.IsNullOrEmpty(w)) return answer;
        ModLog.Line("L20-F1", "F1 mówi najpierw niewybrzmiałe zdania wagi");
        return string.IsNullOrEmpty(answer) ? w : w + " " + answer;
    }

    internal const string RoomCorridor = "korytarz22", RoomBelow = "dol22", RoomArena = "arena22", RoomVent = "przewod22";

    private static readonly Dictionary<string, string> Rooms = new(StringComparer.Ordinal)
    {
        [RoomCorridor] = "room.korytarz",
        [RoomBelow] = "room.dol",
        [RoomArena] = "room.arena",
        [RoomVent] = "room.przewod",
    };

    public Location20Profile()
    {
        Inst = this;
        Run = new Location20Run(this);
        Arena = new Location20Arena(this);
        _minigames = new Gameplay.IMinigame[] { Run, Arena };
        Dialogue3DReader.LineShown += OnLine;
    }

    public void Reset()
    {
        O.Reset();
        _q.Clear();
        _qAt = float.NegativeInfinity;
        _rc = null; _arena = null; _vent = null;
        _foreignSet = false;
        _walkSince = -1f;
        _t0Scene = -1f;
        _name = null;
        _vis.Clear();
        _visAt = -1f;
        StartReset();
        VentReset();
        Run.Reset();
        Arena.Reset();
        if (PathPlanner.IgnoreForeignScenes) PathPlanner.IgnoreForeignScenes = false;
        EnsurePatches();
    }

    private readonly Dictionary<string, Transform> _q = new(StringComparer.Ordinal);
    private float _qAt = float.NegativeInfinity;

    internal Transform Quest(string prefix)
    {
        if (_q.TryGetValue(prefix, out var t) && t != null && WorldRefs.Alive(t)) return t;
        if (Now - _qAt < 0.5f && _q.ContainsKey(prefix)) return null;
        _qAt = Now;
        _q[prefix] = null;
        var root = O.Go("Quests");
        if (root == null) return null;
        try
        {
            var rt = root.transform;
            for (int i = 0; i < rt.childCount; i++)
            {
                var c = rt.GetChild(i);
                if (c != null && c.name.StartsWith(prefix, StringComparison.Ordinal)) { _q[prefix] = c; return c; }
            }
        }
        catch { }
        return null;
    }

    internal Transform Q1 => Quest("Quest1 ");
    internal Transform Q2 => Quest("Quest2 ");
    internal Transform Q3 => Quest("Quest3 ");
    internal Transform Q4 => Quest("Quest4 ");

    internal static bool ActiveT(Transform t)
    {
        try { return t != null && WorldRefs.Alive(t) && t.gameObject.activeInHierarchy; } catch { return false; }
    }

    internal static Transform Child(Transform root, string rel)
    {
        if (root == null || rel == null) return null;
        try { return root.Find(rel); } catch { return null; }
    }

    private Location20_RunCorridor _rc;
    private Location20_Arena _arena;
    private Location20_Ventilation _vent;

    internal Location20_RunCorridor RC
    {
        get
        {
            if (_rc != null && WorldRefs.Alive(_rc)) return _rc;
            var q = Q1;
            try { _rc = q != null ? q.GetComponent<Location20_RunCorridor>() : null; } catch { _rc = null; }
            return _rc;
        }
    }

    internal Location20_Arena ArenaComp
    {
        get
        {
            if (_arena != null && WorldRefs.Alive(_arena)) return _arena;
            var q = Q3;
            try { _arena = q != null ? q.GetComponent<Location20_Arena>() : null; } catch { _arena = null; }
            return _arena;
        }
    }

    internal Location20_Ventilation VentComp
    {
        get
        {
            if (_vent != null && WorldRefs.Alive(_vent)) return _vent;
            var q = Q4;
            try { _vent = q != null ? q.GetComponent<Location20_Ventilation>() : null; } catch { _vent = null; }
            return _vent;
        }
    }

    internal static bool Armed(Transform zone)
    {
        if (zone == null) return false;
        try
        {
            if (!WorldRefs.Alive(zone) || !zone.gameObject.activeInHierarchy) return false;
            var te = zone.GetComponent<Trigger_Event>();
            if (te == null) return true;
            if (!te.enabled) return false;
            return te.loop || !te.enterTime;
        }
        catch { return false; }
    }

    internal static bool Used(Transform zone)
    {
        if (zone == null) return false;
        try { var te = zone.GetComponent<Trigger_Event>(); return te != null && te.enterTime; } catch { return false; }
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

    private string _name;

    internal string GirlName
    {
        get
        {
            if (_name != null) return _name;
            string n = null;
            try
            {
                var w = WorldRefs.World;
                string raw = w != null ? GlobalLanguage.GetString("LocationDialogue " + w.nameLocation, 1) : null;
                raw = UI.UiText.Collapse(raw ?? string.Empty).Trim();
                if (raw.Length > 0 && !UI.UiText.IsMissingTranslation(raw))
                {
                    var first = raw.Split(new[] { ' ', '!', ',', '.', '?' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                    if (first != null && first.Length > 1 && first.Length < 16 && char.IsUpper(first[0])) n = first;
                }
            }
            catch { }
            _name = n ?? S("t.girl");
            if (n == null) ModLog.Line("L20-NAME", "imienia postaci z domu nie dało się wziąć z pliku kwestii; opis wyglądu");
            return _name;
        }
    }

    public string RoomOf(Vector3 p)
    {
        if (p.y > 8f) return RoomVent;
        if (p.y < -2f) return p.x < -10.4f ? RoomArena : RoomBelow;
        return RoomCorridor;
    }

    public RoomInfo Room(string key) => key != null && Rooms.TryGetValue(key, out var text) ? Location20Strings.Room(text, key) : null;

    public IReadOnlyList<DoorDef> Doors => Array.Empty<DoorDef>();

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.EndsWith("EnterArena/DoorCageArena/Door", StringComparison.Ordinal)) return S("oi.arena_door");
            if (p.EndsWith("Ventilation/DoorCage/Door", StringComparison.Ordinal)) return S("oi.vent_door");
        }
        return null;
    }

    public string DescribeExtra(Target t)
    {
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        if (t.Path.EndsWith("EnterArena/DoorCageArena/Door", StringComparison.Ordinal)) return S("d.arena_door");
        if (t.Path.EndsWith("Ventilation/DoorCage/Door", StringComparison.Ordinal)) return S("d.vent_door");
        return null;
    }

    public void AddTargets(List<Target> list)
    {
        if (RoomOf(WorldRefs.FeetOrZero) != RoomCorridor) return;
        var door = Child(Q1, "Start/Main House/RoomDoorCage Exit");
        if (!ActiveT(door) || StartBegun) return;
        Collider col = null;
        try { col = door.GetComponentInChildren<Collider>(); } catch { }
        list.Add(new Target
        {
            Key = "l20:dom",
            Group = TargetGroup.Passages,
            Kind = TargetKind.FakeDoor,
            Name = S("fd.house"),
            Go = door.gameObject,
            Col = col,
            Room = RoomCorridor,
            Describe = () => S("fd.house_d"),
            Path = "(drzwi bez przejścia)",
        });
    }

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        var feet = WorldRefs.FeetOrZero;
        if (t.Path.EndsWith("EnterArena/DoorCageArena/Door", StringComparison.Ordinal)) return feet.y < -2f && !ActiveT(Q3);
        if (t.Path.EndsWith("Ventilation/DoorCage/Door", StringComparison.Ordinal))
        {
            try { return Used(Child(Q4, "TriggerExitVentilation")) || Vector3.Distance(feet, t.Center) < 3.5f; } catch { return true; }
        }
        return true;
    }

    public void CollectWorldTexts(List<WorldText> list) { }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;

    public string ItemName(string itemObjectName) => itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => Array.Empty<FurnitureDef>();

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Array.Empty<(string, string)>();

    public GameObject FindObject(string path) => O.Go(path);

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => Run.OwnsHint(h) || Arena.OwnsHint(h);

    public string HintNote(Interface_KeyHint_Key h) => Arena.HintNote(h);

    public bool QuietModeSentences => StartBegun && !RunStopped || Arena.InArena || VentIntro;

    public string PauseExitNote => Attempt > 0 || RunStopped || Arena.InArena || ActiveT(Q4) ? S("pause.note") : null;

    public string F1Lead()
    {
        if (RoomOf(WorldRefs.FeetOrZero) == RoomVent && ActiveT(Q4) && !Used(Child(Q4, "TriggerExitVentilation"))) return S("vent.f1");
        return null;
    }

    private bool _foreignSet;
    private float _walkSince = -1f, _t0Scene = -1f;

    private void EnterTick()
    {
        float now = Now;
        if (_t0Scene < 0f) _t0Scene = now;
        bool chain = SceneKind.Entry == LocationEntry.Chain || SceneKind.FromPreviousScene;
        if (chain && !SceneBeats.HasFired("l20.enter"))
        {
            string clip = PlayerClip();
            if (clip != null && clip.Contains("Player Open")) SceneBeats.Important("l20.enter", S("enter.chain"));
        }
        if (!_foreignSet && SceneKind.LoadedGameplayScenes > 1 && RoomOf(WorldRefs.FeetOrZero) == RoomCorridor && !StartBegun)
        {
            _foreignSet = true;
            PathPlanner.IgnoreForeignScenes = true;
            try { PathPlanner.Reset(); } catch { }
            ModLog.Line("L20", "poprzednia scena wczytana jeszcze obok: jej zderzacze nie zasłaniają drogi");
        }
        if (_foreignSet && SceneKind.LoadedGameplayScenes <= 1 && PathPlanner.IgnoreForeignScenes && RoomOf(WorldRefs.FeetOrZero) == RoomCorridor)
        {
            PathPlanner.IgnoreForeignScenes = false;
            try { PathPlanner.Reset(); } catch { }
        }
        if (Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk && !StartBegun)
        {
            if (_walkSince < 0f) _walkSince = now;
            bool waiting = chain && SceneLoaded(SceneKind.FourteenthLocationIndex);
            if (now - _walkSince > 0.3f && !waiting && RoomOf(WorldRefs.FeetOrZero) == RoomCorridor)
                SceneBeats.Once("l20.start", S("start.place") + " " + S("start.way"));
        }
    }

    internal static bool SceneLoaded(int buildIndex)
    {
        try
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (sc.isLoaded && sc.buildIndex == buildIndex) return true;
            }
        }
        catch { }
        return false;
    }

    public GameWayGoal GameWay(string room)
    {
        var start = Child(Q1, "Start/TriggerStart");
        if (!RunStopped && Armed(start) && room == RoomCorridor)
            return Zone("l20:way:start", start, new Vector3(0.525f, 0f, 7.6f));
        var jump = Child(Q2, "EventJump/TriggerJump");
        if (Armed(jump)) return Zone("l20:way:jump", jump, new Vector3(0.525f, 0f, 52.6f));
        var door = O.Go("General/EnterArena/DoorCageArena/Door");
        if (door != null && ActiveDoor(door) && WorldRefs.FeetOrZero.y < -2f && !ActiveT(Q3))
            return new GameWayGoal { Key = "l20:way:arena_door", Point = new Vector3(-7.95f, -4f, 57.86f), Radius = 0.35f, LookAt = new Vector3(-8.65f, -3.0f, 57.86f), Use = () => FindTarget("EnterArena/DoorCageArena/Door") };
        var arenaStart = FindChildPrefix(Q3, "Scene1 ", "TriggerStart");
        if (ActiveT(Q3) && Armed(arenaStart)) return Zone("l20:way:arena", arenaStart, new Vector3(-10.97f, -4f, 57.80f));
        var exit = Child(Q4, "TriggerExitVentilation");
        if (ActiveT(Q4) && Armed(exit)) return Zone("l20:way:vent", exit, new Vector3(-19.74f, 12f, -108.54f));
        var vdoor = Child(Q4, "Ventilation/DoorCage/Door");
        if (ActiveT(Q4) && Used(exit) && vdoor != null && ActiveDoor(vdoor.gameObject))
            return new GameWayGoal { Key = "l20:way:vent_door", Point = new Vector3(-21.45f, 12f, -108.51f), Radius = 0.35f, LookAt = new Vector3(-21.98f, 12.9f, -108.5f), Use = () => FindTarget("Ventilation/DoorCage/Door") };
        return null;
    }

    private static GameWayGoal Zone(string key, Transform zone, Vector3 point)
    {
        Collider c = null;
        try { c = zone.GetComponent<Collider>(); } catch { }
        if (c == null) return null;
        return new GameWayGoal { Key = key, Point = point, Zone = c };
    }

    private static bool ActiveDoor(GameObject go)
    {
        try
        {
            if (go == null || !go.activeInHierarchy) return false;
            var oi = go.GetComponent<ObjectInteractive>();
            return oi != null && oi.enabled && oi.active;
        }
        catch { return false; }
    }

    private static Target FindTarget(string suffix)
    {
        try
        {
            Targets.RefreshNow();
            return Targets.All.FirstOrDefault(t => t.Path != null && t.Path.EndsWith(suffix, StringComparison.Ordinal));
        }
        catch { return null; }
    }

    internal static Transform FindChildPrefix(Transform root, string prefix, string rest)
    {
        if (root == null) return null;
        try
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c == null || !c.name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                var r = rest == null ? c : c.Find(rest);
                if (r != null) return r;
            }
        }
        catch { }
        return null;
    }

    public void TickBeats()
    {
        EnterTick();
        StartTick();
        RunEndTick();
        Arena.BeatsTick();
        VentTick();
        FlushVisual();
    }

    public void CarryOverBeats() => VentCarry();

    private void OnLine(int scene, int index, int theme, bool background)
    {
        if (scene != BuildIndex) return;
        if (index == 2 || index == 13 || index == 92) ModLog.Line("L20-LINE", $"wiersz [{index}]");
    }

    private readonly List<(string Text, bool Important, float FlushAfter)> _vis = new();
    private float _visAt = -1f;

    internal void Visual(string id, string text, bool important, float wait = 2f)
    {
        if (string.IsNullOrEmpty(text) || SceneBeats.HasFired(id)) return;
        if (important)
        {
            if (!SceneBeats.Important(id, text, speak: false)) return;
            text = SceneBeats.LastImportantText ?? text;
        }
        else
        {
            SceneBeats.Skip(id);
            ModLog.Line("BEAT", $"{id}: {text} (lokacja [{SceneKind.BuildIndex}], przed kwestią)");
            History.Add(text);
        }
        if (_vis.Count == 0) _visAt = Now;
        _vis.Add((text, important, wait));
    }

    public string LinePrefix(Dialogue_3DText d, int index)
    {
        try { StartLinePrefix(index); } catch (Exception ex) { ModLog.Line("L20", $"obraz przed kwestią [{index}]: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try { Arena.LinePrefix(index); } catch (Exception ex) { ModLog.Line("L20", $"obraz areny przed kwestią [{index}]: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        if (_vis.Count == 0) return null;
        string s = string.Join(" ", _vis.Select(v => v.Text));
        ModLog.Line("L20-VIS", $"obraz przed kwestią [{index}]: {s}");
        _vis.Clear();
        _visAt = -1f;
        return s;
    }

    private void FlushVisual()
    {
        if (_vis.Count == 0) return;
        float wait = _vis.Min(v => v.FlushAfter);
        if (Now - _visAt < wait) return;
        bool imp = _vis.Any(v => v.Important);
        string text = string.Join(" ", _vis.Select(v => v.Text));
        _vis.Clear();
        _visAt = -1f;
        ModLog.Line("L20-VIS", $"obraz bez kwestii: {text}");
        Speech.Track(text);
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: imp ? -1 : 1, important: imp);
    }
}
#endif
