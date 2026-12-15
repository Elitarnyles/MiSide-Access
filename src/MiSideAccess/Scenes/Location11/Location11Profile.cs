#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location11;

internal sealed partial class Location11Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.EleventhLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    internal readonly Location11Chase Chase;
    private readonly List<DoorDef> _doors;

    internal static string S(string key) => Location11Strings.Get(key);

    internal static readonly DoorDef D1 = new() { PathSuffix = "Doors/DoorCage 1/DoorPhysic", RoomA = "labirynt", RoomB = "pierscien", Center = new Vector3(-27.0f, 0f, -70.4f), Normal = Vector3.back };
    internal static readonly DoorDef D2 = new() { PathSuffix = "Doors/DoorCage 2/DoorPhysic", RoomA = "pierscien", RoomB = "schody", Center = new Vector3(-27.0f, 0f, -84.9f), Normal = Vector3.back };
    internal static readonly DoorDef D3 = new() { PathSuffix = "Doors/DoorCage 3/DoorPhysic", RoomA = "galeria", RoomB = "sluza", Center = new Vector3(18.7f, 0.1f, -88.1f), Normal = Vector3.right };
    internal static readonly DoorDef D4 = new() { PathSuffix = "Doors/DoorCage 4/DoorPhysic", RoomA = "sluza", RoomB = "miasto", Center = new Vector3(20.6f, 0.1f, -88.1f), Normal = Vector3.right };
    internal static readonly DoorDef D5 = new() { PathSuffix = "Doors/DoorCage 5/DoorPhysic", RoomA = "miasto", RoomB = "wyjscie6", Center = new Vector3(29.3f, 0.1f, -101.9f), Normal = Vector3.back };

    public Location11Profile()
    {
        Chase = new Location11Chase(this);
        _doors = new List<DoorDef> { D1, D2, D3, D4, D5, D9, D10 };
        FarInit();
    }

    public void Reset()
    {
        O.Reset();
        Chase.Reset();
        _bk = null;
        _walkSince = -1f;
        _roomSeen = null;
        _roomStable = null;
        _roomSince = -1f;
        _ladderAt = -1f;
        _doorsFitted = false;
        FarReset();
    }

    private string _bk;

    internal GameObject Bk(string tail)
    {
        if (_bk == null || O.Go(_bk) == null)
        {
            _bk = null;
            var w = O.Go("World");
            if (w == null) return null;
            try
            {
                var t = w.transform;
                for (int i = 0; i < t.childCount && _bk == null; i++)
                {
                    var c = t.GetChild(i);
                    if (c.Find("Room 5") != null || c.Find("Room 7 (Fog)") != null || c.Find("Room 9 (Picture)") != null || c.Find("Room 10") != null) _bk = "World/" + c.name;
                }
            }
            catch { }
            if (_bk == null) return null;
        }
        return O.Go(_bk + "/" + tail);
    }

    internal bool BkActive(string tail)
    {
        var go = Bk(tail);
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    private static readonly string[] RoomKeys = { "korytarz13", "labirynt", "pierscien", "schody", "hala", "galeria", "sluza", "miasto", "wyjscie6",
        "mgla", "dom", "pietro", "most", "tunel", "stacja", "wagon", "trasa", "peron", "obraz", "pokoj9b", "czarny", "dom10", "dalej" };

    private static bool BeforeCorridor(Vector3 p) => p.y > -1.5f && p.y < 2.5f && p.x > -11.7f && p.x < -2.4f && p.z >= -54f && p.z < -47.8f;

    public string RoomOf(Vector3 p)
    {
        var g0 = GhostRoomFirst(p);
        if (g0 != null) return g0;
        var far0 = FarRoomFirst(p);
        if (far0 != null) return far0;
        if (p.y < -1.0f && p.x > -12.7f && p.x < 42f && p.z < -58f && p.z > -125f) return "hala";
        if (p.y < 1.5f && p.x < -12.4f && p.z < -84.6f && p.z > -92f) return "schody";
        if (p.y < -1.0f && p.x < -12.4f && p.z < -84.6f) return "schody";
        if (p.y > -1.5f && p.y < 2.5f)
        {
            if (p.x >= -13.9f && p.x < -6f && p.z > -59f && p.z < -54f) return "korytarz13";
            if (p.x > -29f && p.x < -12.4f && p.z <= -54f && p.z > -70.4f) return "labirynt";
            if (p.x > -30f && p.x < -24f && p.z <= -70.4f && p.z > -84.9f) return "pierscien";
            if (p.x > 1.5f && p.x < 18.7f && p.z < -78f && p.z > -98f) return "galeria";
            if (p.x >= 18.7f && p.x < 20.6f && p.z < -85f && p.z > -91f) return "sluza";
            if (p.x >= 18.3f && p.x < 44f && p.z <= -76f && p.z > -101.9f) return "miasto";
            if (p.x > 24f && p.x < 31f && p.z <= -101.9f && p.z > -106.1f) return "wyjscie6";
        }
        return FarRoom(p) ?? "dalej";
    }

    public RoomInfo Room(string key)
    {
        if (key == null || Array.IndexOf(RoomKeys, key) < 0) return null;
        return new RoomInfo { Key = key, Nominative = S("room." + key), Genitive = S("room." + key + ".gen"), Instrumental = S("room." + key + ".ins") };
    }

    public IReadOnlyList<DoorDef> Doors { get { FitDoors(); return _doors; } }

    private bool _doorsFitted;

    private void FitDoors()
    {
        if (_doorsFitted) return;
        var cage = O.Go("World/Doors/DoorCage 3");
        if (cage == null) return;
        _doorsFitted = true;
        foreach (var (d, path) in new[] { (D3, "World/Doors/DoorCage 3"), (D4, "World/Doors/DoorCage 4"), (D5, "World/Doors/DoorCage 5") })
        {
            var c = O.Go(path);
            if (c == null) continue;
            try
            {
                var p = c.transform.position;
                if ((d.Center - p).sqrMagnitude > 0.0025f)
                {
                    d.Center = new Vector3(p.x, p.y, p.z);
                    ModLog.Line("L11", FormattableString.Invariant($"drzwi {d.PathSuffix}: środek {p.x:F2};{p.y:F2};{p.z:F2} (z gry)"));
                }
            }
            catch { }
        }
    }

    public string DoorLabel(DoorDef door, string fromRoom) => door == D9 && LoopOn ? S("door.loop_first") : door == D10 ? S(LoopOn ? "door.loop_second" : "door.second") : null;

    public bool MultiLevelFloors => true;

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            var ghost = GhostName(p);
            if (ghost != null) return ghost;
            if (p.Contains("Room 5/Ladder")) return S("oi.ladder");
            if (p.Contains("R6 Door")) return S("oi.iron_door");
            if (p.Contains("FlashMita")) return S("oi.flash");
            var far = FarName(p);
            if (far != null) return far;
        }
        return null;
    }

    public string DescribeExtra(Target t)
    {
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        var ghost = GhostDescribe(t);
        if (ghost != null) return ghost;
        if (t.Path.Contains("Room 5/Ladder")) return S("d.ladder");
        if (t.Path.Contains("R6 Door")) return S("d.iron_door");
        return FarDescribe(t);
    }

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        if (!GhostVisible(t)) return false;
        if (t.Path.Contains("FlashMita")) return SmallThings.SeenOnce(t, 3f, "mała rzecz");
        return FarVisible(t);
    }

    public IReadOnlyList<NoReturnPoint> NoReturnPoints => _noReturn ??= new[]
    {
        new NoReturnPoint
        {
            Id = "l11.nr_ladder", Text = S("nr.ladder"), Covers = r => r == "hala", SelectItem = true,
            Due = () => Targets.PlayerRoom == "hala" && (!A11y.RealTime.GazeGuide.Available || !A11y.RealTime.GazeGuide.On)
                        && Bk("Room 5/Ladder") is GameObject l && FlatTo(l.transform.position) < 3.0f,
        },
        new NoReturnPoint
        {
            Id = "l11.nr_wardrobe", Text = S("nr.wardrobe"), Covers = r => r == "czarny",
            Due = () => Targets.PlayerRoom == "czarny" && GhostUsable(Q3Game + "AnimationPlayer OpenScarf/Interactive ExitWardrobe")
                        && FlatTo(O.PosOf(Q3Game + "AnimationPlayer OpenScarf/Interactive ExitWardrobe", Vector3.zero)) < 3.0f,
        },
    };

    private NoReturnPoint[] _noReturn;

    private static float FlatTo(Vector3 p)
    {
        var f = WorldRefs.FeetOrZero;
        float dx = f.x - p.x, dz = f.z - p.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public string ItemName(string itemObjectName) => GhostItem(itemObjectName) ?? itemObjectName;

    public string Plural(string itemName, int n) => GhostPlural(itemName, n);

    public GameWayGoal GameWay(string room)
    {
        var feet = WorldRefs.FeetOrZero;
        if (GhostActive || InRoom10(feet)) return GhostWay(room, feet);
        if (!Chase.Started && room == "dalej" && BeforeCorridor(feet))
            return new GameWayGoal { Key = "l11:way:enter", Point = new Vector3(-7.3f, 0f, -55.6f), Radius = 0.5f };
        if (!Chase.Started && (room == "korytarz13" || room == "labirynt"))
        {
            var z = Bk("Room 1/Trigger Play");
            Collider zone = null;
            try { zone = z != null && z.activeInHierarchy ? z.GetComponent<Collider>() : null; } catch { }
            if (zone != null) return new GameWayGoal { Key = "l11:way:play", Point = new Vector3(-13.1f, 0f, -57.0f), Zone = zone };
        }
        string atDoor = S("way.arrived_door");
        if (Chase.Started && !Chase.Finished && !A11y.RealTime.GazeGuide.Active)
        {
            if (room == "labirynt" && feet.x > -26.4f) return new GameWayGoal { Key = "l11:way:row", Point = new Vector3(-27.0f, 0f, -62.4f), Radius = 0.6f };
            if (room == "labirynt") return new GameWayGoal { Key = "l11:way:d1", Point = D1.Center - D1.Normal * D1.Approach, Radius = 0.3f, Door = D1, ArrivedText = atDoor };
            if (room == "pierscien") return new GameWayGoal { Key = "l11:way:d2", Point = D2.Center - D2.Normal * D2.Approach, Radius = 0.3f, Door = D2, ArrivedText = atDoor };
        }
        if (Chase.Finished)
        {
            FitDoors();
            if (room == "galeria") return new GameWayGoal { Key = "l11:way:d3", Point = D3.Center - D3.Normal * D3.Approach, Radius = 0.3f, Door = D3, ArrivedText = atDoor };
            if (room == "sluza") return new GameWayGoal { Key = "l11:way:d4", Point = D4.Center - D4.Normal * D4.Approach, Radius = 0.3f, Door = D4, ArrivedText = atDoor };
            if (room == "miasto") return new GameWayGoal { Key = "l11:way:d5", Point = D5.Center - D5.Normal * D5.Approach, Radius = 0.3f, Door = D5, ArrivedText = atDoor };
            if (room == "wyjscie6" && Usable("Room 6 (City)/R6 Door"))
                return new GameWayGoal { Key = "l11:way:iron", Point = new Vector3(29.6f, 0.1f, -104.9f), Radius = 0.4f, LookAt = new Vector3(29.6f, 1.4f, -105.8f), Use = IronDoorTarget, ArrivedText = S("way.arrived_iron") };
            if (room == "wyjscie6" && BkActive("Room 6 (City)/R6 Door") && !Usable("Room 6 (City)/R6 Door") && !BkActive("Room 7 (Fog)")) return null;
            return FarWay(room, feet);
        }
        return null;
    }

    private Target IronDoorTarget()
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Interactive && t.Path != null && t.Path.Contains("R6 Door"));
    }

    public A11y.RealTime.IGazeSequence Gaze => InRoom10(WorldRefs.FeetOrZero) || Chase2.Started ? Chase2 : Chase;

    public bool HintOptional(Interface_KeyHint_Key h)
    {
        try
        {
            string k = h?.nameKey;
            if (k == null || !k.Equals("Shift", StringComparison.OrdinalIgnoreCase)) return false;
            bool auto = true;
            try { auto = Config.Settings.SequenceAutoGuide.Value; } catch { }
            if (!auto) return false;
            bool chase = (Chase.Started && !Chase.Finished) || (Chase2.Started && !Chase2.Finished);
            if (chase && !A11y.RealTime.GazeGuide.Active && !A11y.RealTime.GazeGuide.FlashHolding) return false;
            return true;
        }
        catch { return false; }
    }

    public string PauseExitNote => GhostActive || InRoom10(WorldRefs.FeetOrZero) ? S("pause.nosave_ghost") : S("pause.nosave");

    public bool BeyondOnMenuEntry(int entryLevel) => false;

    private float _walkSince = -1f;
    private string _roomSeen, _roomStable;
    private float _roomSince = -1f;
    private float _ladderAt = -1f;

    private string StableRoom(string room, float now)
    {
        if (room != _roomSeen) { _roomSeen = room; _roomSince = now; }
        if (now - _roomSince >= 0.3f && _roomStable != room) _roomStable = room;
        return _roomStable;
    }

    public void TickBeats()
    {
        float now = Time.realtimeSinceStartup;
        string room = StableRoom(Targets.PlayerRoom, now);
        FarTick(room, now);
        bool walk = Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk;
        if (walk)
        {
            if (_walkSince < 0f) _walkSince = now;
        }
        if (_walkSince < 0f || now - _walkSince < 0.5f) return;
        bool chase = A11y.RealTime.GazeGuide.Available;
        if (room == "korytarz13" && !Chase.Started) Place("l11.start", S("b.start"));
        if (Chase.Started && (A11y.RealTime.GazeGuide.Wakes > 0 || Chase.Finished || A11y.RealTime.GazeGuide.ModeName == "Done")) SceneBeats.Skip("l11.hall");
        bool ladder = room == "hala" && A11y.RealTime.GazeGuide.PlayerClip("Player Ladder");
        if (!ladder) _ladderAt = -1f;
        else if (_ladderAt < 0f) _ladderAt = now;
        if (ladder && now - _ladderAt > 1.7f) Place("l11.bodies", S("b.bodies"));
        if (chase) return;
        if (room == "labirynt") Place("l11.maze", S("b.maze"));
        if (room == "pierscien") Place("l11.ring", S("b.ring"));
        if (room == "schody") Place("l11.stairs", S("b.stairs"));
        if (room == "hala" && !Chase.Finished) Place("l11.hall", S("b.hall"));
        if (room == "galeria") Place("l11.gallery", S("b.gallery"));
        if (room == "miasto") Place("l11.city", S("b.city"));
        if (room == "wyjscie6") Place("l11.exit6", S("b.exit6"));
        FarBeats(room, now);
    }

    public string F1Extra()
    {
        if (!A11y.RealTime.GazeGuide.Available) return null;
        return Targets.PlayerRoom switch
        {
            "labirynt" => S("b.maze"),
            "pierscien" => S("b.ring"),
            "schody" => S("b.stairs"),
            "hala" => S("b.hall_f1"),
            _ => null,
        };
    }

    public string SpeakerLabel(int theme) => theme switch
    {
        13 => S("t.radio"),
        4 => S("t.mini"),
        _ => null,
    };

    private CharacterDef _roofDef, _miniDef;
    private List<CharacterDef> _chars;

    public IReadOnlyList<CharacterDef> Characters
    {
        get
        {
            if (_chars != null) return _chars;
            _roofDef = new CharacterDef
            {
                Key = "mita_dach",
                NameOf = () => S("t.mita_roof"),
                Present = () => RoofBody() != null,
                Feet = () => { var b = RoofBody(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
                Body = RoofBody,
                Activity = () => S("a.mita_roof"),
            };
            _miniDef = new CharacterDef
            {
                Key = "mini_mita",
                NameOf = () => S("t.mini"),
                Present = () => MiniBody() != null,
                Feet = () => { var b = MiniBody(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
                Body = MiniBody,
            };
            _chars = new List<CharacterDef> { _roofDef, _miniDef, DarkDef };
            return _chars;
        }
    }

    private GameObject RoofBody()
    {
        var go = O.Go("Acts/Mita/MitaPerson Mita");
        try { return go != null && go.activeInHierarchy && SceneKind.InLocation(go) && go.transform.position.x > 0f && go.transform.position.x < 45f && go.transform.position.z < -100f ? go : null; } catch { return null; }
    }

    private SmallLift _mini;
    private float _miniAt = float.NegativeInfinity;

    private GameObject MiniBody()
    {
        if (_mini == null || !WorldRefs.Alive(_mini))
        {
            _mini = null;
            float now = Time.realtimeSinceStartup;
            if (now - _miniAt < 1f) return null;
            _miniAt = now;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<SmallLift>())
                    if (c != null && c.gameObject.scene.buildIndex >= 0 && SceneKind.InLocation(c.gameObject)) { _mini = c; break; }
            }
            catch { }
            if (_mini == null) return null;
        }
        try { var go = _mini.gameObject; return go.activeInHierarchy ? go : null; } catch { return null; }
    }

    private void AddCharacter(List<Target> list, CharacterDef def, GameObject body, Func<string> describe)
    {
        if (body == null) return;
        Vector3 feet = Vector3.zero;
        try { feet = body.transform.position; } catch { }
        list.Add(new Target
        {
            Key = CharacterSight.KeyOf(def),
            Group = TargetGroup.Characters,
            Kind = TargetKind.Character,
            Name = def.Name,
            Go = body,
            Pos = () => { try { return body.transform.position + Vector3.up * 1.0f; } catch { return feet; } },
            Room = RoomOf(feet),
            Describe = describe,
            Path = def.Key,
        });
    }

    public void AddTargets(List<Target> list)
    {
        var _ = Characters;
        GhostTargets(list);
        PrayerTargets(list);
        AddCharacter(list, _roofDef, RoofBody(), () => S("d.mita_roof"));
        AddCharacter(list, _miniDef, MiniBody(), () => S("d.mini"));
        if (!Chase.Started || Chase.Finished) return;
        try
        {
            var mobs = Chase.Mobs;
            int k = 0;
            foreach (var m in mobs)
            {
                k++;
                if (m == null || !m.active || m.stop || m.destroyed || !m.gameObject.activeInHierarchy) continue;
                var mob = m;
                var p0 = m.transform.position;
                list.Add(new Target
                {
                    Key = "fig:" + k.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Group = TargetGroup.Characters,
                    Kind = TargetKind.Character,
                    Name = Localization.Strings.T("gaze.fig_name", k),
                    Go = m.gameObject,
                    Pos = () => { try { return mob.transform.position + Vector3.up * 1.0f; } catch { return p0; } },
                    Room = RoomOf(p0),
                    Describe = () => S("d.figure"),
                    Path = "(figura pościgu)",
                });
            }
        }
        catch { }
    }

    public void CollectWorldTexts(List<WorldText> list) { }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => Location11GhostFurniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Location11GhostFurniture.Roots;

    public GameObject FindObject(string path) => O.Go(path);
}
#endif
