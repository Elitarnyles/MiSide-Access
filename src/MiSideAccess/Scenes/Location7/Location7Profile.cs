#if FULL
using Il2Cpp;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location7;

internal sealed partial class Location7Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.SeventhLocationIndex;
    public bool HasWalking => true;
    public bool MultiLevelFloors => true;

    internal readonly SceneObjects O = new();
    private readonly List<DoorDef> _doors;
    private readonly List<CharacterDef> _characters;
    private readonly Location7Beats _beats;
    private readonly Location7Herd _herd;

    internal const string PersonKey = "czlowiek";
    internal const string LockedDoor = "Doors/DoorCage ChibiPlayers - NextLadder/DoorPhysic";
    internal const string TallKey = "wysoka";

    public Location7Profile()
    {
        _doors = new List<DoorDef>
        {
            Door("Doors/DoorCage Bedroom - Hall/DoorPhysic", "sypialnia", "salon", new Vector3(7.82f, 0f, -1.68f), Vector3.forward),
            Door("Doors/DoorCage Bedroom -Toilet/DoorPhysic", "lazienka", "sypialnia", new Vector3(7.81f, 0f, -8.68f), Vector3.forward),
            Door("Doors/DoorCage Find/DoorPhysic", "korytarze", "telewizor", new Vector3(-3.24f, 1f, -1.88f), Vector3.forward),
            Door("Doors/DoorCage Find - OtherPerson/DoorPhysic", "dlugi", "korytarze", new Vector3(-7.63f, 1f, -17.18f), Vector3.forward),
            Door("Doors/DoorCage OtherPerson - ChibiPlayers/DoorPhysic", "kartony", "dlugi", new Vector3(-7.63f, 1f, -28.22f), Vector3.forward),
            Door(LockedDoor, "waski", "kartony", new Vector3(-7.63f, 1f, -33.36f), Vector3.forward),
            Door("Doors/DoorCage/DoorPhysic", "automat", "hala", new Vector3(-13.72f, 0f, 11.76f), Vector3.right),
            Door("DoorCage Bedroom-Hall/DoorPhysic", "dsalon", "dsyp", new Vector3(-22.29f, 0f, 3.22f), Vector3.forward),
            Door("DoorCage Toilet-Bedroom/DoorPhysic", "dsyp", "dlaz", new Vector3(-22.29f, 0f, 10.21f), Vector3.forward),
            Door("DoorCage Hall-Kitchen/DoorPhysic", "dkuch", "dsalon", new Vector3(-22.29f, 0f, -6.09f), Vector3.forward),
        };
        _characters = new List<CharacterDef>
        {
            new CharacterDef
            {
                Key = PersonKey,
                NameOf = () => S("t.person"),
                Present = () => PersonGo() != null,
                Feet = () => { var go = PersonGo(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
                Body = PersonGo,
                Activity = PersonActivity,
                NoTalkOf = () => S("a.no_talk"),
            },
            new CharacterDef
            {
                Key = TallKey,
                NameOf = () => S("t.tall"),
                Present = () => TallGo() != null,
                Feet = () => { var go = TallGo(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
                Body = TallGo,
                Activity = () => S("a.tall_stands"),
                NoTalkOf = () => S("a.no_talk"),
            },
        };
        _characters.AddRange(HomeCharacters());
        _beats = new Location7Beats(this);
        _herd = new Location7Herd(this);
        _herdAuto = new Location7HerdAuto(this);
        _home = new Location7HomeBeats(this);
        _race = new Location7Race(this, () => _arcade);
        _arcade = new Gameplay.ArcadeMinimum(() => Arcade, () => S("rc.enter"), () => _race.OwnsScreen, null);
        _hammerMg = new Location7Hammer(this);
        _danceMg = new Location7Dance(this);
        _minigames = new Gameplay.IMinigame[] { _race, _arcade, _hammerMg, _danceMg };
    }

    private static DoorDef Door(string suffix, string a, string b, Vector3 center, Vector3 normal) =>
        new() { PathSuffix = suffix, RoomA = a, RoomB = b, Center = center, Normal = normal };

    internal static string S(string key) => Location7Strings.Get(key);

    internal Location7Herd Herd => _herd;

    private readonly Location7HerdAuto _herdAuto;

    public A11y.RealTime.IHerdSequence Herding => _herdAuto;

    public void Reset()
    {
        O.Reset();
        _back = null;
        _roomCache.Clear();
        _quests.Clear();
        _person = null;
        _personSearchAt = float.NegativeInfinity;
        _beats.Reset();
        _herd.Reset();
        HomeReset();
        _race.Reset();
        _race.ResetRoom();
    }

    private Transform _back;

    internal Transform BackRoot
    {
        get
        {
            if (_back != null && WorldRefs.Alive(_back)) return _back;
            _back = null;
            var house = O.Go("House");
            if (house == null) return null;
            try
            {
                var t = house.transform;
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    if (c != null && (c.Find("Room Find") != null || c.Find("Room Stolbs") != null || c.Find("Room Bedroom") != null)) { _back = c; break; }
                }
            }
            catch { }
            return _back;
        }
    }

    internal Transform Back(string rel)
    {
        var b = BackRoot;
        if (b == null || rel == null) return null;
        try { return b.Find(rel); } catch { return null; }
    }

    private readonly Dictionary<int, Transform> _quests = new();

    internal Transform Quest(int n)
    {
        if (_quests.TryGetValue(n, out var t) && t != null && WorldRefs.Alive(t)) return t;
        _quests.Remove(n);
        var qs = O.Go("Quests");
        if (qs == null) return null;
        try
        {
            string prefix = "Quest" + n + " ";
            var tr = qs.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                var c = tr.GetChild(i);
                if (c != null && c.name.StartsWith(prefix, StringComparison.Ordinal)) { _quests[n] = c; return c; }
            }
        }
        catch { }
        return null;
    }

    internal GameObject Q(int n, string rel)
    {
        var q = Quest(n);
        if (q == null) return null;
        try { var t = string.IsNullOrEmpty(rel) ? q : q.Find(rel); return t != null ? t.gameObject : null; } catch { return null; }
    }

    internal bool QActive(int n, string rel = null)
    {
        var go = Q(n, rel);
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    internal bool QZoneArmed(int n, string rel)
    {
        var go = Q(n, rel);
        if (go == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            var te = go.GetComponent<Trigger_Event>();
            if (te == null) return true;
            if (!te.enabled) return false;
            return te.loop || !te.enterTime;
        }
        catch { return false; }
    }

    internal bool QZoneUsed(int n, string rel)
    {
        var go = Q(n, rel);
        if (go == null) return false;
        try { var te = go.GetComponent<Trigger_Event>(); return te != null && te.enterTime; } catch { return false; }
    }

    internal ObjectDoor DoorComp(string suffix)
    {
        var def = _doors.FirstOrDefault(d => d.PathSuffix == suffix);
        return def == null ? null : Targets.DoorComp(def);
    }

    private Location7_PersonLimping _person;
    private float _personSearchAt = float.NegativeInfinity;

    internal Location7_PersonLimping Person
    {
        get
        {
            if (_person != null && WorldRefs.Alive(_person)) return _person.gameObject.activeInHierarchy ? _person : null;
            _person = null;
            float now = Time.realtimeSinceStartup;
            if (now - _personSearchAt < 1f) return null;
            _personSearchAt = now;
            try
            {
                foreach (var c in UnityEngine.Object.FindObjectsOfType<Location7_PersonLimping>())
                    if (c != null && SceneKind.InLocation(c.gameObject)) { _person = c; break; }
            }
            catch { }
            return _person;
        }
    }

    internal GameObject PersonGo()
    {
        var p = Person;
        try { return p != null && p.gameObject.activeInHierarchy ? p.gameObject : null; } catch { return null; }
    }

    private string PersonActivity()
    {
        var p = Person;
        if (p == null) return null;
        try
        {
            if (p.exit) return S("a.person_exit");
            return p.walk ? S("a.person_walks") : S("a.person_stops");
        }
        catch { return null; }
    }

    internal GameObject TallGo()
    {
        var t = Back("Room Stolbs/Difference/Room 2/Mita Longer");
        if (t == null) return null;
        try
        {
            if (!t.gameObject.activeInHierarchy) return null;
            var f = WorldRefs.FeetOrZero;
            var p = t.position;
            if (new Vector2(p.x - f.x, p.z - f.z).magnitude > 25f) return null;
            return t.gameObject;
        }
        catch { return null; }
    }

    private static readonly Dictionary<string, string> RoomKeys = new(StringComparer.Ordinal)
    {
        ["Room Bedroom"] = "sypialnia",
        ["Room Bathroom"] = "lazienka",
        ["Room Hall"] = "salon",
        ["Room NextFind"] = "telewizor",
        ["Room Find"] = "korytarze",
        ["Room OtherPerson"] = "dlugi",
        ["Room ChibiPlayers"] = "kartony",
        ["Room NextLadder"] = "waski",
        ["Room Ladder"] = "drabina",
        ["Room Stolbs"] = "hala",
        ["Room Stolbs Infinity"] = "hala",
        ["Room Ending"] = "automat",
    };

    private readonly Dictionary<long, string> _roomCache = new();
    private float _lastBest = float.MaxValue;

    public string RoomOf(Vector3 p)
    {
        string home = HomeRoomOf(p);
        if (home != null) return home;
        long key = ((long)Mathf.RoundToInt(p.x * 2f) << 40) ^ ((long)(Mathf.RoundToInt(p.z * 2f) & 0xFFFFFF) << 16) ^ (Mathf.RoundToInt(p.y) & 0xFFFF);
        if (_roomCache.TryGetValue(key, out var cached)) return cached;
        string room = null;
        _lastBest = float.MaxValue;
        try
        {
            var hits = Physics.RaycastAll(p + Vector3.up * 0.5f, Vector3.down, 4f, 1 << 0, QueryTriggerInteraction.Ignore);
            var player = WorldRefs.PlayerObject;
            float best = float.MaxValue;
            Transform bestT = null;
            if (hits != null)
                for (int i = 0; i < hits.Length; i++)
                {
                    var c = hits[i].collider;
                    if (c == null) continue;
                    if (player != null && c.transform.IsChildOf(player.transform)) continue;
                    if (hits[i].distance < best) { best = hits[i].distance; bestT = c.transform; }
                }
            _lastBest = best;
            for (var t = bestT; t != null && room == null; t = t.parent)
                if (RoomKeys.TryGetValue(t.name.Replace("(Clone)", string.Empty).Trim(), out var k)) room = k;
        }
        catch { room = null; }
        bool anim = false;
        try { var pm = WorldRefs.PlayerMove; anim = pm != null && pm.animationRun; } catch { }
        if (room != null && _lastBest < 0.9f && !anim) _roomCache[key] = room;
        return room;
    }

    public RoomInfo Room(string key)
    {
        if (key == null || !(RoomKeys.ContainsValue(key) || HomeRooms.Contains(key))) return null;
        return new RoomInfo { Key = key, Nominative = S("room." + key), Genitive = S("room." + key + ".gen"), Instrumental = S("room." + key + ".ins") };
    }

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom)
    {
        string home = HomeDoorLabel(door, fromRoom);
        if (home != null) return home;
        try
        {
            string to = door?.OtherRoom(fromRoom);
            if (to != null && !Targets.WasIn(to)) return S("t.door");
        }
        catch { }
        return null;
    }

    public float SightRange(string room) => room switch
    {
        "korytarze" => 12f,
        "waski" => 12f,
        "hala" => 15f,
        _ => 0f,
    };

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        if (t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return SmallThings.SeenOnce(t, 4f, "mała rzecz");
        if (t.Path.Contains("FlashMita")) return SmallThings.SeenOnce(t, 3f, "mała rzecz");
        return true;
    }

    public IReadOnlyList<NoReturnPoint> NoReturnPoints => _noReturn ??= new[]
    {
        new NoReturnPoint
        {
            Id = "l7.nr_hall", Text = S("nr.hall"), Covers = r => r == "hala",
            Due = () => Targets.PlayerRoom == "hala" && _doors.FirstOrDefault(d => d.PathSuffix == "Doors/DoorCage/DoorPhysic") is DoorDef d
                        && NrFlat(d.Center) < 2.5f,
        },
        new NoReturnPoint
        {
            Id = "l7.nr_ring", Text = S("nr.ring"), Covers = r => r == "dkuch",
            Due = () => _takeRing != null && _takeRing.Usable,
        },
    };

    private NoReturnPoint[] _noReturn;

    private static float NrFlat(Vector3 p)
    {
        var f = WorldRefs.FeetOrZero;
        float dx = f.x - p.x, dz = f.z - p.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public bool LimitedGuidance(string room) => room == "korytarze" || room == "waski";

    public GameWayGoal GameWay(string room)
    {
        switch (room)
        {
            case "korytarze":
            {
                var def = _doors.First(d => d.PathSuffix == "Doors/DoorCage Find - OtherPerson/DoorPhysic");
                if (Targets.DoorComp(def) == null) return null;
                return new GameWayGoal
                {
                    Key = "l7:way:korytarze",
                    Point = def.ApproachPoint("korytarze"),
                    Radius = 0.25f,
                    Door = def,
                    LookAt = def.Center + Vector3.up * 1.2f,
                    ArrivedText = S("way.arrived_door"),
                };
            }
            case "waski":
            {
                if (!QZoneArmed(1, "AnimationPlayer Ladder")) return null;
                Collider zone = null;
                try { zone = Q(1, "AnimationPlayer Ladder")?.GetComponent<Collider>(); } catch { }
                if (zone == null) return null;
                return new GameWayGoal { Key = "l7:way:waski", Point = new Vector3(-4.45f, 1.0f, 12.52f), Zone = zone };
            }
            case "dsyp":
                return GreetWay();
            case "hala":
            {
                if (!QZoneArmed(1, "TriggerEnterRoom")) return null;
                var def = _doors.First(d => d.PathSuffix == "Doors/DoorCage/DoorPhysic");
                if (Targets.DoorComp(def) == null) return null;
                return new GameWayGoal
                {
                    Key = "l7:way:hala",
                    Point = def.ApproachPoint("hala"),
                    Radius = 0.25f,
                    Door = def,
                    LookAt = def.Center + Vector3.up * 1.2f,
                    ArrivedText = S("way.arrived_door"),
                };
            }
        }
        return null;
    }

    public string InteractiveName(string colliderPath, string componentPath)
    {
        string home = HomeName(colliderPath, componentPath);
        if (home != null) return home;
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.EndsWith("/BoxChibi", StringComparison.Ordinal)) return S("oi.box");
            if (p.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("oi.cartridge");
            if (p.Contains("/GameAutomate/")) return S("oi.arcade");
            int slash = p.LastIndexOf('/');
            string last = slash >= 0 ? p.Substring(slash + 1) : p;
            if (RoomKeys.ContainsKey(last)) return WalkNav.Capital(Strings.T("walk.surface_wall"));
        }
        return null;
    }

    public string ItemName(string itemObjectName) => itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string SpeakerLabel(int theme) => theme switch
    {
        9 => S("t.person"),
        2 => S("t.mita"),
        5 => CapLabel,
        _ => null,
    };

    public IReadOnlyList<CharacterDef> Characters => _characters;

    public string NoMarch(Target t) => _herd.NoMarch(t) ?? HomeNoMarch(t);

    public bool TrackTarget(Target t) => Location7Herd.IsSmall(t);

    public void AddTargets(List<Target> list)
    {
        var feet = WorldRefs.FeetOrZero;
        string room = Targets.PlayerRoom;

        AddHomeTargets(list, room);
        AddCharacter(list, _characters[0], PersonGo(), () => DescribeCharacter(_characters[0], S("d.person")));
        AddCharacter(list, _characters[1], TallGo(), () => DescribeCharacter(_characters[1], S("d.tall")));

        if (room == "salon" && QZoneArmed(1, "AnimationPlayer Window"))
        {
            Collider zone = null;
            try { zone = Q(1, "AnimationPlayer Window")?.GetComponent<Collider>(); } catch { }
            list.Add(new Target
            {
                Key = "l7:window",
                Group = TargetGroup.Passages,
                Kind = TargetKind.Zone,
                Name = S("t.window"),
                Zone = zone,
                Pos = () => new Vector3(3.95f, 0.9f, 2.96f),
                Room = "salon",
                Describe = () => S("d.window"),
                Path = "(okno)",
            });
        }

        if (room == "drabina" && QZoneArmed(1, "AnimationPlayer Ladder"))
        {
            Collider zone = null;
            try { zone = Q(1, "AnimationPlayer Ladder")?.GetComponent<Collider>(); } catch { }
            list.Add(new Target
            {
                Key = "l7:ladder",
                Group = TargetGroup.Passages,
                Kind = TargetKind.Zone,
                Name = S("t.ladder"),
                Zone = zone,
                Pos = () => new Vector3(-4.45f, 1.9f, 12.52f),
                Room = "drabina",
                Describe = () => S("d.ladder"),
                Path = "(drabina)",
            });
        }

        if (room == "waski")
        {
            var holder = new Vector3[] { new(-5.2f, 1.9f, -39.95f) };
            var eyes = WorldRefs.Eyes ?? feet + Vector3.up * 1.6f;
            if (SightLine.Clear(eyes, holder[0] + Vector3.up * 0.1f, null) && new Vector2(holder[0].x - feet.x, holder[0].z - feet.z).magnitude <= 12f)
            {
                list.Add(new Target
                {
                    Key = "l7:further",
                    Group = TargetGroup.Passages,
                    Kind = TargetKind.Zone,
                    Name = S("t.further"),
                    Pos = () => holder[0],
                    Waypoint = true,
                    Relocate = map => holder[0] = map(holder[0]),
                    Room = "waski",
                    Describe = () => S("d.further"),
                    Path = "(korytarz dalej)",
                });
            }
        }

        if (room == "hala")
        {
            bool upper = feet.y > 0.5f;
            var holder = new Vector3[] { upper ? new Vector3(-12.85f, 0.9f, 11.62f) : new Vector3(-10.55f, 1.9f, 11.62f) };
            list.Add(new Target
            {
                Key = upper ? "l7:hall_down" : "l7:hall_up",
                Group = TargetGroup.Passages,
                Kind = TargetKind.Zone,
                Name = S(upper ? "t.stairs_down" : "t.stairs_up"),
                Pos = () => holder[0],
                Waypoint = true,
                Room = "hala",
                Describe = () => S(upper ? "d.stairs_down" : "d.stairs_up"),
                Path = "(schody w hali)",
            });
        }

        AddFakeDoor(list, "l7:door_back", Back("Room Bedroom/BasementDoorFrame"), "sypialnia", "d.door_back");
        var side = O.Go("Doors/DoorCage ExitOther Person");
        AddFakeDoor(list, "l7:door_side", side, "dlugi", "d.door_side");
        AddFakeDoor(list, "l7:door_ladder", Back("Room Ladder/DoorPhysic Exit"), "drabina", "d.door_fake");

        _herd.AddTargets(list, room);
    }

    private void AddFakeDoor(List<Target> list, string key, Transform t, string room, string describeKey) =>
        AddFakeDoor(list, key, t != null ? t.gameObject : null, room, describeKey);

    private void AddFakeDoor(List<Target> list, string key, GameObject go, string room, string describeKey)
    {
        if (go == null) return;
        try { if (!go.activeInHierarchy) return; } catch { return; }
        Collider col = null;
        try { col = go.GetComponentInChildren<Collider>(); } catch { }
        list.Add(new Target
        {
            Key = key,
            Group = TargetGroup.Passages,
            Kind = TargetKind.FakeDoor,
            Name = S("t.door"),
            Go = go,
            Col = col,
            Room = room,
            Describe = () => S(describeKey),
            Path = "(drzwi bez przejścia)",
        });
    }

    private void AddCharacter(List<Target> list, CharacterDef def, GameObject body, Func<string> describe)
    {
        if (body == null) return;
        Collider col = null;
        try { col = body.GetComponentInChildren<Collider>(); } catch { }
        Vector3 feet = Vector3.zero;
        try { feet = body.transform.position; } catch { }
        list.Add(new Target
        {
            Key = CharacterSight.KeyOf(def),
            Group = TargetGroup.Characters,
            Kind = TargetKind.Character,
            Name = def.Name,
            Go = body,
            Col = col != null && !col.isTrigger ? col : null,
            Pos = () => { try { return body.transform.position + Vector3.up * 1.0f; } catch { return feet; } },
            Room = RoomOf(feet),
            Describe = describe,
            Path = def.Key,
        });
    }

    private static string DescribeCharacter(CharacterDef def, string fixedText)
    {
        var parts = new List<string> { fixedText };
        string a = null;
        try { a = def.Activity?.Invoke(); } catch { }
        if (!string.IsNullOrEmpty(a)) parts.Add(WalkNav.Capital(a) + ".");
        string face = null;
        try { face = FaceWatcher.NowText(def); } catch { }
        if (!string.IsNullOrEmpty(face)) parts.Add(face);
        return string.Join(" ", parts);
    }

    public string DescribeExtra(Target t) => HomeDescribeExtra(t);

    public void CollectWorldTexts(List<WorldText> list) => _herd.CollectWorldTexts(list);

    public string F1Override() => _herd.F1();

    public string F1Extra()
    {
        if (Targets.PlayerRoom != "hala") return null;
        float yaw = Look.Yaw;
        string a = Geo.HourAt(Geo.Hour(0f - yaw));
        string b = Geo.HourAt(Geo.Hour(180f - yaw));
        return Location7Strings.F("f1.hall", a, b);
    }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public void TickBeats()
    {
        _beats.Tick();
        _home.Tick();
        GreetTick();
        _race.Poll();
        _race.RoomTick();
    }

    private readonly Location7Race _race;

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    private static readonly List<FurnitureDef> AllFurniture = Location7Furniture.All.Concat(Location7HomeFurniture.All).ToList();
    private static readonly List<(string, string)> AllRoots = Location7Furniture.Roots.Concat(Location7HomeFurniture.Roots).ToList();

    public IReadOnlyList<FurnitureDef> Furniture => AllFurniture;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => AllRoots;

    public GameObject FindObject(string path)
    {
        if (path == null) return null;
        if (path.StartsWith("@/", StringComparison.Ordinal)) { var t = Back(path.Substring(2)); return t != null ? t.gameObject : null; }
        if (path.Length > 3 && path[0] == '#' && char.IsDigit(path[1]) && path[2] == '/') return Q(path[1] - '0', path.Substring(3));
        return O.Go(path);
    }
}
#endif
