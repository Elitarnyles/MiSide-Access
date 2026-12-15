#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Threshold;

internal sealed class ThresholdProfile : ISceneProfile
{
    public sealed class Spec
    {
        public int BuildIndex;
        public string RoomKey;
        public RoomInfo Room;
        public string SaveZone;
        public (string Suffix, string Name, string Describe)[] Things = Array.Empty<(string, string, string)>();
        public (string Path, string Name, string Describe)[] FakeDoors = Array.Empty<(string, string, string)>();
        public IReadOnlyList<FurnitureDef> Furniture = Array.Empty<FurnitureDef>();
        public IReadOnlyList<(string Path, string Room)> Roots = Array.Empty<(string, string)>();
        public string StartBeat;
        public string EnterClip, EnterBeat;
        public Rect Bounds;
        public string WayZone;
        public Vector3 WayPoint;
        public string WaitText;
        public (int Theme, string Label)[] SpeakerLabels = Array.Empty<(int, string)>();
        public bool EnterImportant;
        public string AfterSaveText;

        public string BeyondZone;
        public string BeyondText;
        public bool HoldAfterSave;
        public bool HoldOnMenuEntry;
        public string AfterSaveTextNoHold;
        public string HoldAskText, HoldOffText;
        public string HoldArrowText;
        public int WaitUnloadOf = -1;
        public string ApproachText;
        public bool IgnoreForeign;
        public Action<ThresholdProfile> OnTick;
    }

    internal Spec Data => _s;

    public string AfterSaveText => _s.AfterSaveText;

    public string AfterRangeText => _s.HoldAfterSave && !Gameplay.RangeHold.Enabled && _s.AfterSaveTextNoHold != null ? _s.AfterSaveTextNoHold : _s.AfterSaveText;

    private readonly Spec _s;
    private readonly SceneObjects _o = new();

    public ThresholdProfile(Spec s) { _s = s; }

    public int BuildIndex => _s.BuildIndex;
    public bool HasWalking => true;

    private bool _zoneSeen;
    private float _usedAt = -1f;
    private string _why;
    private bool _marked;
    private float _t0 = -1f;
    private float _walkSince = -1f;

    public float SaveSeenAt => _usedAt;

    public void Reset()
    {
        _o.Reset();
        _zoneSeen = false;
        _usedAt = -1f;
        _why = null;
        _marked = false;
        _t0 = -1f;
        _walkSince = -1f;
        _resolved.Clear();
        _foreignSet = false;
        if (_s.IgnoreForeign) PathPlanner.IgnoreForeignScenes = false;
    }

    private bool _foreignSet;

    public string RoomOf(Vector3 p) => _s.RoomKey;

    public RoomInfo Room(string key) => key == _s.RoomKey ? _s.Room : null;

    public IReadOnlyList<DoorDef> Doors => Array.Empty<DoorDef>();

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            foreach (var t in _s.Things) if (p.EndsWith(t.Suffix, StringComparison.Ordinal)) return t.Name;
        }
        return null;
    }

    public void AddTargets(List<Target> list)
    {
        foreach (var (path, name, describe) in _s.FakeDoors)
        {
            var go = _o.Go(Resolve(path));
            if (go == null) continue;
            try { if (!go.activeInHierarchy) continue; } catch { continue; }
            Collider col = null;
            try { col = go.GetComponentInChildren<Collider>(); } catch { }
            string d = describe;
            list.Add(new Target
            {
                Key = "thr:" + path,
                Group = TargetGroup.Passages,
                Kind = TargetKind.FakeDoor,
                Name = name,
                Go = go,
                Col = col,
                Room = _s.RoomKey,
                Describe = () => d,
                Path = "(drzwi bez przejścia)",
            });
        }
    }

    public bool ThingVisible(Target t)
    {
        if (t == null || _s.Bounds.width <= 0f) return true;
        try { var c = t.Center; return _s.Bounds.Contains(new Vector2(c.x, c.z)); } catch { return true; }
    }

    public string DescribeExtra(Target t)
    {
        if (t == null || t.Kind != TargetKind.Interactive || t.Path == null) return null;
        foreach (var x in _s.Things) if (t.Path.EndsWith(x.Suffix, StringComparison.Ordinal)) return x.Describe;
        return null;
    }

    public void CollectWorldTexts(List<WorldText> list) { }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public void TickBeats()
    {
        float now = Time.realtimeSinceStartup;
        if (_t0 < 0f) _t0 = now;
        try { _s.OnTick?.Invoke(this); } catch (Exception ex) { ModLog.Line("THRESHOLD", $"krok progu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        if (_marked) return;

        if (SceneKind.Entry == LocationEntry.Menu && !SceneKind.FromPreviousScene)
        {
            Mark("wejście z menu w scenę progu");
            return;
        }

        if (_s.EnterClip != null && (SceneKind.Entry == LocationEntry.Chain || SceneKind.FromPreviousScene) && !SceneBeats.HasFired("thr.enter"))
        {
            string clip = null;
            try
            {
                var pm = WorldRefs.PlayerMove;
                var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
                clip = a?.animationStart?.name;
            }
            catch { }
            if (clip != null && clip.Contains(_s.EnterClip))
            {
                if (_s.EnterImportant) SceneBeats.Important("thr.enter", _s.EnterBeat);
                else SceneBeats.Once("thr.enter", _s.EnterBeat, maxReturns: 1);
            }

        }

        if (_s.IgnoreForeign && !_foreignSet && SceneKind.LoadedGameplayScenes > 1)
        {
            _foreignSet = true;
            PathPlanner.IgnoreForeignScenes = true;
            try { PathPlanner.Reset(); } catch { }
            ModLog.Line("THRESHOLD", "poprzednia scena wczytana jeszcze obok: jej zderzacze nie zasłaniają drogi (obronnie)");
        }

        if (Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk)
        {
            if (_walkSince < 0f) _walkSince = now;
            bool waiting = _s.WaitUnloadOf >= 0 && SceneLoaded(_s.WaitUnloadOf);
            if (_s.StartBeat != null && now - _walkSince > 0.3f && !waiting)
                SceneBeats.Once("thr.start", _s.ApproachText != null ? _s.StartBeat + " " + _s.ApproachText : _s.StartBeat);
        }

        if (_usedAt < 0f)
        {
            string why = SaveUsed();
            if (why == null) return;
            _usedAt = now;
            _why = why;
            ModLog.Line("THRESHOLD", $"zapis gry w scenie [{_s.BuildIndex}] ({why}); czekam na zdanie o zapisie, najwyżej 3 s");
        }
        string said = SaveNotice.LastText;
        bool emitted = said != null && SaveNotice.LastAt >= _usedAt - 1f && Speech.RawEndOf(said, Speech.Clock - (now - _usedAt) - 1.5) != null;
        if (!emitted && now - _usedAt < 3f) return;
        Mark(emitted ? $"zapis gry ({_why}), zdanie o zapisie padło" : $"zapis gry ({_why}), bez zdania o zapisie po 3 s");
    }

    private static bool SceneLoaded(int buildIndex)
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

    private readonly Dictionary<string, string> _resolved = new(StringComparer.Ordinal);

    internal string Resolve(string path)
    {
        if (path == null || path.IndexOf('*') < 0) return path;
        if (_resolved.TryGetValue(path, out var done) && _o.Go(done) != null) return done;
        int star = path.IndexOf("/*/", StringComparison.Ordinal);
        if (star < 0) return null;
        string head = path.Substring(0, star), tail = path.Substring(star + 3);
        var parent = _o.Go(head);
        if (parent == null) return null;
        try
        {
            var t = parent.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c.Find(tail) == null) continue;
                string full = head + "/" + c.name + "/" + tail;
                _resolved[path] = full;
                return full;
            }
        }
        catch { }
        return null;
    }

    private string SaveUsed()
    {
        var z = _o.Go(Resolve(_s.SaveZone));
        if (z != null)
        {
            _zoneSeen = true;
            try
            {
                var te = z.GetComponent<Trigger_Event>();
                if (te != null && te.enterTime) return "strefa zapisu zużyta";
            }
            catch { }
        }
        else if (_zoneSeen) return "strefa zapisu zniknęła";
        if (SaveNotice.LastAt >= _t0 && _t0 >= 0f && SaveNotice.LastAt > 0f) return "okienko zapisu gry";
        if (_s.SaveZone == null && SaveNotice.FileSavedAt >= _t0 && _t0 >= 0f) return "plik zapisu gry";
        return null;
    }

    private void Mark(string why)
    {
        if (_marked) return;
        _marked = true;
        var f = WorldRefs.Feet;
        if (f.HasValue) ModLog.Line("THRESHOLD", FormattableString.Invariant($"stopy przy końcu zasięgu {f.Value.x:F2};{f.Value.z:F2}"));
        SceneKind.MarkBeyond(_s.BuildIndex, why);
    }

    public string ItemName(string itemObjectName) => itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public string SpeakerLabel(int theme)
    {
        foreach (var (t, label) in _s.SpeakerLabels) if (t == theme) return label;
        return null;
    }

    public GameWayGoal GameWay(string room)
    {
        if (_s.WayZone == null && _s.WaitText != null && !_marked)
        {
            var feet = WorldRefs.FeetOrZero;
            float yaw = Look.Yaw * Mathf.Deg2Rad;
            var look = feet + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 3f + Vector3.up * 1.5f;
            return new GameWayGoal { Key = "thr:way:wait:" + _s.BuildIndex, Point = feet, Radius = 5f, LookAt = look, ArrivedText = _s.WaitText };
        }
        if (_s.WayZone == null || _marked || _usedAt >= 0f) return null;
        string way = Resolve(_s.WayZone);
        if (way == null || !_o.ZoneArmed(way)) return null;
        Collider zone = null;
        try { zone = _o.Go(way)?.GetComponent<Collider>(); } catch { }
        if (zone == null) return null;
        return new GameWayGoal { Key = "thr:way:" + _s.BuildIndex, Point = _s.WayPoint, Zone = zone };
    }

    public IReadOnlyList<FurnitureDef> Furniture => _s.Furniture;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => _s.Roots;

    public GameObject FindObject(string path) => _o.Go(path);
}
#endif
