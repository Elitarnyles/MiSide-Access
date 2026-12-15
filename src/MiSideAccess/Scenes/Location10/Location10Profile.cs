#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location10;

internal sealed class Location10Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.TenthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    private readonly CharacterDef _mita;
    private readonly List<CharacterDef> _characters;
    private readonly List<DoorDef> _doors;
    internal readonly Gameplay.ArcadeListGame Game;
    private readonly Gameplay.ArcadeMinimum _arcade;
    private readonly Gameplay.IMinigame[] _minigames;

    internal const string MitaPath = "General/Mita Old/MitaPerson Old";
    internal const string NearZone = "Quest 1/Mita Stop/Trigger Near";
    internal const string LookCube = "Quest 2/Mita RoomGame/Mita Finish/EventLookBack";
    internal const string MitaFinish = "Quest 2/Mita RoomGame/Mita Finish";
    internal const string LookNext = "Dialogues/DialogueMita/Dialogue Rotate/Next";
    internal const string Board = "World/Room GameAutomate/Room/SchoolBoard";
    internal static readonly Vector3 CubePos = new(-14.90f, 4.83f, -39.60f);

    internal static string S(string key) => Location10Strings.Get(key);

    internal static readonly DoorDef D2 = new() { PathSuffix = "Doors/DoorPhysic 2", RoomA = "salon1", RoomB = "sypialnia2", Center = new Vector3(-7.29f, 0f, -31.54f), Normal = Vector3.back };
    internal static readonly DoorDef D3 = new() { PathSuffix = "Doors/DoorPhysic 3", RoomA = "sypialnia2", RoomB = "salon2", Center = new Vector3(-7.29f, 0f, -38.55f), Normal = Vector3.back };
    internal static readonly DoorDef DSide = new() { PathSuffix = "DoorCage Enter GameAutomate/DoorPhysic", RoomA = "salon2", RoomB = "korytarz", Center = new Vector3(-11.52f, 0f, -43.17f), Normal = Vector3.left };
    internal static readonly DoorDef DUp = new() { PathSuffix = "DoorCage Corridor/DoorPhysic", RoomA = "korytarz", RoomB = "automat", Center = new Vector3(-11.47f, 3.6f, -49.74f), Normal = Vector3.right, SideByRoom = true };
    internal static readonly DoorDef DBack = new() { PathSuffix = "DoorCage Exit/DoorPhysic", RoomA = "salon2", RoomB = "korytarz", Center = new Vector3(-11.52f, 0f, -43.17f), Normal = Vector3.left };
    internal static readonly DoorDef D4 = new() { PathSuffix = "Doors/DoorPhysic 4", RoomA = "salon2", RoomB = "sypialnia4", Center = new Vector3(-7.29f, 0f, -47.84f), Normal = Vector3.back };
    internal static readonly DoorDef D5 = new() { PathSuffix = "Room 4/DoorPhysic 5", RoomA = "sypialnia4", RoomB = "dalej", Center = new Vector3(-7.29f, 0f, -54.84f), Normal = Vector3.back };

    public Location10Profile()
    {
        _mita = new CharacterDef
        {
            Key = "mita_inna",
            NameOf = () => S("t.mita"),
            Present = () => MitaBody() != null,
            Feet = () => { var go = MitaBody(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
            Body = MitaBody,
            Activity = MitaActivity,
            NoTalkOf = () => S("a.no_talk"),
            Face = MitaFace,
        };
        _characters = new List<CharacterDef> { _mita };
        _doors = new List<DoorDef> { D2, D3, DSide, DUp, DBack, D4, D5 };
        Game = new Gameplay.ArcadeListGame(() => Automate);
        _arcade = new Gameplay.ArcadeMinimum(() => Automate, () => S("arc.enter"), () => Game.Active, S("mm.exit_note"), () => S("arc.exit"));
        _minigames = new Gameplay.IMinigame[] { Game, _arcade };
    }

    public void Reset()
    {
        O.Reset();
        _automate = null;
        _automateAt = float.NegativeInfinity;
        _talk = null;
        _walkSince = -1f;
        _hadLight = false;
        _wasGame = false;
        _attackSeen = false;
        _roomBounds = null;
        _layoutAt = float.NegativeInfinity;
        _roomSeen = null;
        _roomStable = null;
        _roomSince = -1f;
        _shadows = null;
        _shadowScanAt = float.NegativeInfinity;
        _dolls = null;
        _dollsSince = -1f;
        _dollScanAt = float.NegativeInfinity;
    }

    internal GameObject MitaBody()
    {
        var go = O.Go(MitaPath);
        try { return go != null && go.activeInHierarchy && SceneKind.InLocation(go) ? go : null; } catch { return null; }
    }

    internal bool AfterGame => O.Active("Quest 2");

    private string MitaActivity()
    {
        var b = MitaBody();
        if (b == null) return null;
        if (AfterGame) return S("a.mita_sits");
        var (now, next) = MitaClips();
        return S(now == "Mita Wait Idle" && next != "Mita Down" ? "a.mita_cabinet" : "a.mita_stands");
    }

    private (string Now, string Next) MitaClips()
    {
        try { return Clips(O.Go("General/Mita Old")?.GetComponent<MitaPerson>()?.animMita); } catch { return (null, null); }
    }

    private static (string Now, string Next) Clips(Animator a)
    {
        if (a == null || !a.isActiveAndEnabled) return (null, null);
        var ci = a.GetCurrentAnimatorClipInfo(0);
        var ni = a.IsInTransition(0) ? a.GetNextAnimatorClipInfo(0) : null;
        return (ci != null && ci.Length > 0 ? ci[0].clip?.name : null, ni != null && ni.Length > 0 ? ni[0].clip?.name : null);
    }

    private int? MitaFace()
    {
        try
        {
            var mp = O.Go("General/Mita Old")?.GetComponent<MitaPerson>();
            if (mp == null || !mp.faceEmotion) return null;
            return mp.animMita?.GetInteger("FaceEmotion");
        }
        catch { return null; }
    }

    public IReadOnlyList<CharacterDef> Characters => _characters;

    public string SpeakerLabel(int theme) => theme == 1 ? S("t.mita") : null;

    private Target _talk;

    public Target CharacterUse(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(_mita)) return null;
        return _talk != null && _talk.Usable ? _talk : null;
    }

    public bool SeeThrough(Collider c)
    {
        if (c == null) return false;
        try { return c.GetComponent<Renderer>() == null && c.GetComponent<ObjectInteractive>() != null; } catch { return false; }
    }

    private MinigamesAutomate _automate;
    private float _automateAt = float.NegativeInfinity;

    internal MinigamesAutomate Automate
    {
        get
        {
            if (_automate != null && WorldRefs.Alive(_automate)) return _automate;
            float now = Time.realtimeSinceStartup;
            if (now - _automateAt < 2f) return null;
            _automateAt = now;
            _automate = O.Comp<MinigamesAutomate>("World/Room GameAutomate/Room/GameAutomate");
            if (_automate == null)
            {
                try
                {
                    foreach (var c in Resources.FindObjectsOfTypeAll<MinigamesAutomate>())
                        if (c != null && SceneKind.InLocation(c.gameObject) && c.gameObject.scene.buildIndex >= 0) { _automate = c; break; }
                }
                catch { }
            }
            return _automate;
        }
    }

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;

    private static readonly string[] RoomKeys = { "salon1", "sypialnia2", "salon2", "korytarz", "automat", "sypialnia4" };

    internal const string RoomPath = "World/Room GameAutomate/Room";
    private Bounds? _roomBounds;
    private float _layoutAt = float.NegativeInfinity;

    private void RefreshLayout()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _layoutAt < 1f) return;
        _layoutAt = now;
        try
        {
            var room = O.Go(RoomPath);
            var col = room != null ? room.GetComponent<Collider>() : null;
            _roomBounds = col != null ? col.bounds : null;
        }
        catch { _roomBounds = null; }
        if (_roomBounds.HasValue)
        {
            var rc = _roomBounds.Value.center;
            Fit(DUp, "World/Room GameAutomate/DoorCage Corridor", rc, towardB: true);
            Fit(DBack, "World/Room GameAutomate/DoorCage Exit", new Vector3(-7.0f, 0f, -43.2f), towardB: false);
        }
    }

    private void Fit(DoorDef d, string cagePath, Vector3 side, bool towardB)
    {
        try
        {
            var cage = O.Go(cagePath);
            if (cage == null) return;
            var col = cage.GetComponent<Collider>();
            var p = cage.transform.position;
            Vector3 n = Vector3.right;
            if (col != null)
            {
                var s = col.bounds.size;
                n = s.x < s.z ? Vector3.right : Vector3.forward;
            }
            var toSide = side - p; toSide.y = 0f;
            float dot = Vector3.Dot(n, toSide);
            if ((towardB && dot < 0f) || (!towardB && dot > 0f)) n = -n;
            if ((d.Center - p).sqrMagnitude > 0.01f || (d.Normal - n).sqrMagnitude > 0.01f)
            {
                d.Center = p;
                d.Normal = n;
                ModLog.Line("L10", FormattableString.Invariant($"drzwi {d.PathSuffix}: środek {p.x:F2};{p.y:F2};{p.z:F2}, oś {n.x:F0};{n.z:F0} (z gry)"));
            }
        }
        catch { }
    }

    private bool InAutomatRoom(Vector3 p)
    {
        RefreshLayout();
        if (!_roomBounds.HasValue) return false;
        var b = _roomBounds.Value;
        return p.x > b.min.x - 0.4f && p.x < b.max.x + 0.4f && p.z > b.min.z - 0.4f && p.z < b.max.z + 0.4f && p.y > b.min.y - 1.0f && p.y < b.max.y;
    }

    public string RoomOf(Vector3 p)
    {
        if (InAutomatRoom(p)) return "automat";
        if (p.y > 2.6f) return "korytarz";
        bool after = AfterGame;
        if (!after && p.x <= -11.5f && p.x > -15.5f && p.z < -42.0f && p.z > -51.6f) return "korytarz";
        if (after && p.z > -38.55f && p.x > -16.5f && p.x < -2.4f) return "korytarz";
        if (p.x < -11.7f || p.x > -2.4f) return null;
        if (p.z > -31.54f) return p.z < -21.5f ? "salon1" : null;
        if (p.z > -38.55f) return "sypialnia2";
        if (p.z > -47.84f) return "salon2";
        if (p.z > -54.86f) return "sypialnia4";
        return "dalej";
    }

    public RoomInfo Room(string key)
    {
        if (key == null || Array.IndexOf(RoomKeys, key) < 0) return null;
        return new RoomInfo { Key = key, Nominative = S("room." + key), Genitive = S("room." + key + ".gen"), Instrumental = S("room." + key + ".ins") };
    }

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public bool Dark
    {
        get
        {
            string room = Targets.PlayerRoom;
            return room == "sypialnia2" || room == "salon2";
        }
    }

    public bool MultiLevelFloors => true;

    public string DoorRefusal(DoorDef door, bool locked)
    {
        if (!locked || door == null) return null;
        if (door == DSide) return S("door.locked_side");
        if (door == DUp) return S("door.locked_corridor");
        return null;
    }

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.Contains("Room/GameAutomate")) return S("oi.automat");
            if (p.Contains("Cartridge")) return S("oi.cartridge");
            if (p.Contains("FlashMita")) return S("oi.flash");
            if (p.Contains("InteractiveBoard")) return S("oi.board");
            if (p.Contains("Dialogue Chagner") || p.Contains("DialogueMita")) return S("t.mita");
        }
        return null;
    }

    public string DescribeExtra(Target t)
    {
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        if (t.Path.Contains("Room/GameAutomate")) return S("d.automat");
        return null;
    }

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        if (t.Path.Contains("Cartridge")) return SmallThings.SeenOnce(t, 4f, "mała rzecz");
        if (t.Path.Contains("FlashMita")) return SmallThings.SeenOnce(t, 3f, "mała rzecz");
        return true;
    }

    public IReadOnlyList<NoReturnPoint> NoReturnPoints => _noReturn ??= new[]
    {
        new NoReturnPoint
        {
            Id = "l10.nr_arcade", Text = S("nr.arcade"), Covers = r => r == "salon1" || r == "sypialnia2" || r == "salon2",
            Due = () => Targets.PlayerRoom == "automat" && !AfterGame,
        },
        new NoReturnPoint
        {
            Id = "l10.nr_exit4", Text = S("nr.exit4"), Covers = r => r == "sypialnia4",
            Due = () => Targets.PlayerRoom == "sypialnia4" && WorldRefs.FeetOrZero.z < -52.3f,
        },
    };

    private NoReturnPoint[] _noReturn;

    public string ItemName(string itemObjectName) => HandItemName(itemObjectName) ?? itemObjectName;

    public string HandItemName(string objectName) => objectName != null && objectName.Contains("FlashLight", StringComparison.OrdinalIgnoreCase) ? S("item.flashlight") : null;

    public string Plural(string itemName, int n) => null;

    public void AddTargets(List<Target> list)
    {
        string room = Targets.PlayerRoom;
        _talk = null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            if (t.Kind != TargetKind.Interactive || t.Path == null) continue;
            if (t.Path.Contains("Dialogue Chagner") || t.Path.Contains("DialogueMita")) { _talk = t; list.RemoveAt(i); }
        }

        var body = MitaBody();
        if (body != null)
        {
            Vector3 feet = Vector3.zero;
            try { feet = body.transform.position; } catch { }
            bool sits = AfterGame;
            Collider col = null;
            try { col = body.GetComponent<Collider>(); if (col != null && (!col.enabled || col.isTrigger)) col = null; } catch { }
            list.Add(new Target
            {
                Key = CharacterSight.KeyOf(_mita),
                Group = TargetGroup.Characters,
                Kind = TargetKind.Character,
                Name = _mita.Name,
                Go = body,
                Col = col,
                Pos = () => { try { return body.transform.position + Vector3.up * (sits ? 0.7f : 1.0f); } catch { return feet; } },
                Room = RoomOf(feet),
                Describe = () =>
                {
                    string a = null;
                    try { a = MitaActivity(); } catch { }
                    return string.IsNullOrEmpty(a) ? S("d.mita") : S("d.mita") + " " + WalkNav.Capital(a) + ".";
                },
                Path = _mita.Key,
            });
        }

        if (room == "sypialnia2" || room == "salon2")
        {
            bool dolls = O.Active("World/Room 3");
            list.Add(new Target
            {
                Key = "l10:figures",
                Group = TargetGroup.Things,
                Kind = TargetKind.State,
                Name = S("t.figures"),
                Pos = () => WorldRefs.FeetOrZero + Vector3.up * 1.0f,
                Room = room,
                Surrounds = true,
                Describe = () => S(dolls ? "d.figures_dolls" : "d.figures_mitas"),
                Path = "(postacie w ciemności)",
            });
        }
        if (room == "sypialnia4")
        {
            var sit = FindChild("World/Room 4", n => n.StartsWith("Mita ", StringComparison.Ordinal) && n.EndsWith(" Danger", StringComparison.Ordinal));
            var stand = FindChild("Quest 2", n => n.StartsWith("Mita ", StringComparison.Ordinal) && n.EndsWith(" Attack", StringComparison.Ordinal));
            bool sitOn = Act(sit), standOn = Act(stand);
            var go = standOn ? stand : sitOn ? sit : null;
            if (go != null)
            {
                list.Add(new Target
                {
                    Key = "l10:figure",
                    Group = TargetGroup.Things,
                    Kind = TargetKind.State,
                    Name = S(standOn ? "t.standing_figure" : "t.chair_figure"),
                    Go = go,
                    Pos = () => new Vector3(-5.9f, 1.0f, -51.9f),
                    Room = "sypialnia4",
                    Describe = () => S(standOn ? "d.standing_figure" : "d.chair_figure"),
                    Path = "(figura)",
                });
            }
        }
        if (room == "automat")
        {
            var board = O.Go(Board);
            if (Act(board))
            {
                list.Add(new Target
                {
                    Key = "l10:board",
                    Group = TargetGroup.Things,
                    Kind = TargetKind.State,
                    Name = S("t.board"),
                    Go = board,
                    Pos = () => { try { return board.transform.position; } catch { return new Vector3(-9.80f, 4.92f, -47.87f); } },
                    Room = "automat",
                    Describe = BoardText,
                    Path = "(tablica)",
                });
            }
        }

        if (room == "salon1")
        {
            AddFake(list, "l10:door_back", "World/Room 1/DoorKitchen", "salon1", "door.back", "d.door_back", new Vector3(-7.29f, 1.0f, -22.24f));
            AddFake(list, "l10:door_side", "World/Room 1/DoorExit", "salon1", "door.side", "d.door_side", new Vector3(-11.53f, 1.0f, -26.87f));
        }
        if (room == "salon2" && O.Active("World/Room 2.5"))
            AddFake(list, "l10:door_ajar", "World/Room 2.5/Main 3/RoomDoorCage", "salon2", "door.ajar", "d.door_ajar", new Vector3(-7.29f, 1.0f, -47.84f));
    }

    private string BoardText()
    {
        string text = null;
        try { text = UiText.Collapse(GameText.Line("Location 10", 9) ?? string.Empty); } catch { }
        if (string.IsNullOrEmpty(text) || UiText.IsMissingTranslation(text)) return S("d.board");
        return S("d.board") + " " + text;
    }

    private void AddFake(List<Target> list, string key, string path, string room, string nameKey, string descKey, Vector3 pos)
    {
        var go = O.Go(path);
        if (!Act(go)) return;
        Collider col = null;
        try { col = go.GetComponentInChildren<Collider>(); } catch { }
        list.Add(new Target
        {
            Key = key,
            Group = TargetGroup.Passages,
            Kind = TargetKind.FakeDoor,
            Name = S(nameKey),
            Go = go,
            Col = col,
            Pos = () => pos,
            Room = room,
            Describe = () => S(descKey),
            Path = "(drzwi bez przejścia)",
        });
    }

    private static bool Act(GameObject go) { try { return go != null && go.activeInHierarchy; } catch { return false; } }

    private GameObject FindChild(string parent, Func<string, bool> match)
    {
        var p = O.Go(parent);
        if (p == null) return null;
        try
        {
            var t = p.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c != null && match(c.name)) return c.gameObject;
            }
        }
        catch { }
        return null;
    }

    internal bool LookPending => O.Active(MitaFinish) && O.Active(LookCube) && !O.Active(LookNext);

    public GameWayGoal GameWay(string room)
    {
        if (room == "salon2" && O.ZoneArmed(NearZone))
        {
            Collider zone = null;
            try { zone = O.Go(NearZone)?.GetComponent<Collider>(); } catch { }
            if (zone != null) return new GameWayGoal { Key = "l10:way:near", Point = new Vector3(-7.3f, 0f, -46.6f), Zone = zone };
        }
        if (room == "automat" && LookPending && !Game.Active)
        {
            var feet = WorldRefs.FeetOrZero;
            return new GameWayGoal { Key = "l10:way:look", Point = feet, Radius = 0.8f, LookAt = CubePos, ArrivedText = S("b.look_done") };
        }
        if (room == "automat" && AfterGame && !LookPending && !Game.Active && !DoorLocked(DUp))
            return new GameWayGoal { Key = "l10:way:down", Point = DUp.Center + DUp.Normal * DUp.Approach, Radius = 0.3f, Door = DUp };
        return null;
    }

    internal static bool DoorLocked(DoorDef d)
    {
        try { var c = Targets.DoorComp(d); return c == null || c.lockDoor; } catch { return true; }
    }

    public string PauseExitNote => S("pause.nosave");

    private float _walkSince = -1f;
    private bool _hadLight, _wasGame, _attackSeen;
    private string _roomSeen, _roomStable;
    private float _roomSince = -1f;

    private string StableRoom(string room, float now)
    {
        if (room != _roomSeen) { _roomSeen = room; _roomSince = now; }
        if (now - _roomSince >= 0.3f && _roomStable != room)
        {
            _roomStable = room;
            ModLog.Verbose("L10", $"pokój dla opisów: {room ?? "-"}");
        }
        return _roomStable;
    }

    private List<(Location10_MitaInShadow Shadow, GameObject Figure)> _shadows;
    private float _shadowScanAt = float.NegativeInfinity;

    private const float LightAngle = 35f;

    private const float LightRange = 2f;

    private bool MitaHidesInLight(float now)
    {
        if (now - _shadowScanAt < 0.1f) return false;
        _shadowScanAt = now;
        _shadows ??= Shadows();
        var eyes = WorldRefs.Eyes;
        var cam = WorldRefs.CameraT;
        if (!eyes.HasValue || cam == null) return false;
        foreach (var (shadow, figure) in _shadows)
        {
            try
            {
                if (shadow == null || !shadow.hideAnimation || !figure.activeInHierarchy) continue;
                foreach (float h in new[] { 1.2f, 1.5f })
                {
                    var p = shadow.transform.position + Vector3.up * h;
                    float dist = (p - eyes.Value).magnitude, angle = Vector3.Angle(cam.forward, p - eyes.Value);
                    if (dist > LightRange || angle > LightAngle) continue;
                    if (!StartsHiding(shadow.anim)) break;
                    if (!SightLine.Clear(eyes.Value, p, figure)) continue;
                    ModLog.Line("L10", FormattableString.Invariant($"postać {figure.name} chowa się w świetle latarki: {dist:F2} m, {angle:F0} stopni od osi"));
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    private static bool StartsHiding(Animator a)
    {
        var (now, next) = Clips(a);
        if (next != null && next.Contains("StartHide", StringComparison.Ordinal)) return true;
        return now != null && now.Contains("StartHide", StringComparison.Ordinal) && a.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.5f;
    }

    private List<(Location10_MitaInShadow, GameObject)> Shadows()
    {
        var list = new List<(Location10_MitaInShadow, GameObject)>();
        foreach (var path in new[] { "World/Room 2", "World/Room 2.5" })
        {
            try
            {
                var room = O.Go(path)?.transform;
                for (int i = 0; room != null && i < room.childCount; i++)
                {
                    var figure = room.GetChild(i);
                    string n = figure.name;
                    if (n.Length < 6 || !n.StartsWith("Mita ", StringComparison.Ordinal) || !char.IsDigit(n[5])) continue;
                    var shadow = figure.GetComponentInChildren<Location10_MitaInShadow>(true);
                    if (shadow != null) list.Add((shadow, figure.gameObject));
                }
            }
            catch { }
        }
        ModLog.Line("L10", $"postacie w cieniu do zdania o chowaniu się: {list.Count}");
        return list;
    }

    private List<GameObject> _dolls;
    private float _dollsSince = -1f, _dollScanAt = float.NegativeInfinity;

    private const float DollsFallback = 10f;

    private bool DollSeen(float now, bool light)
    {
        if (_dollsSince < 0f) _dollsSince = now;
        if (now - _dollsSince > DollsFallback) return true;
        if (!light || now - _dollScanAt < 0.1f) return false;
        _dollScanAt = now;
        var eyes = WorldRefs.Eyes;
        var cam = WorldRefs.CameraT;
        if (!eyes.HasValue || cam == null) return false;
        if (_dolls == null)
        {
            _dolls = new List<GameObject>();
            try
            {
                var room = O.Go("World/Room 3")?.transform;
                for (int i = 0; room != null && i < room.childCount; i++)
                    if (room.GetChild(i).name.StartsWith("Mita Maneken", StringComparison.Ordinal)) _dolls.Add(room.GetChild(i).gameObject);
            }
            catch { }
            ModLog.Line("L10", $"figury do zdania o łysych figurach: {_dolls.Count}");
        }
        foreach (var doll in _dolls)
        {
            try
            {
                if (doll == null || !doll.activeInHierarchy) continue;
                foreach (float h in new[] { 1.2f, 1.5f })
                {
                    var p = doll.transform.position + Vector3.up * h;
                    float dist = (p - eyes.Value).magnitude, angle = Vector3.Angle(cam.forward, p - eyes.Value);
                    if (dist > LightRange || angle > LightAngle || !SightLine.Clear(eyes.Value, p, doll)) continue;
                    ModLog.Line("L10", FormattableString.Invariant($"figura {doll.name} w świetle latarki: {dist:F2} m, {angle:F0} stopni od osi"));
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    public void TickBeats()
    {
        float now = Time.realtimeSinceStartup;
        RefreshLayout();
        if (SceneKind.Entry == LocationEntry.Chain && !SceneBeats.HasFired("l9.ring") && Location9.Location9Profile.PlayerClipContains("EnterInInfinityRoom"))
            SceneBeats.Once("l9.ring", Location9.Location9Profile.RingSentence());

        string room = StableRoom(Targets.PlayerRoom, now);
        if (Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk)
        {
            if (_walkSince < 0f) _walkSince = now;
            if (now - _walkSince > 0.5f)
            {
                if (room == "salon1") SceneBeats.Once("l10.start", S("b.start"));
                SceneBeats.Once("l10.nosave", S("b.nosave"));
            }
        }

        bool light = Darkness.HandLight();
        if (light && !_hadLight) SceneBeats.Once("l10.light." + room, S("b.flashlight"));
        if (!light && _hadLight && room == "korytarz" && !AfterGame) SceneBeats.Once("l10.light_off", S("b.flashlight_off"));
        _hadLight = light;
        var feetNow = WorldRefs.FeetOrZero;

        if (room == "sypialnia2") SceneBeats.Once("l10.bedroom2", S("b.dark_bedroom"));
        if ((room == "sypialnia2" || room == "salon2") && !AfterGame && light && !SceneBeats.HasFired("l10.mitas_hide") && MitaHidesInLight(now))
            SceneBeats.Once("l10.mitas_hide", S("b.mitas_hide"));
        if (room == "salon2" && O.Active("World/Room 2.5")) SceneBeats.Once("l10.salon2", S("b.dark_salon"));
        if (room == "salon2" && !AfterGame && !SceneBeats.HasFired("l10.mita_jump"))
        {
            var (clipNow, clipNext) = MitaClips();
            if (clipNow == "Mita Down" || clipNext == "Mita Down")
            {
                SceneBeats.Once("l10.mita_jump", S("b.mita_jump"));
                FaceWatcher.NoteSaid(_mita.Key, Localization.Strings.T("face.11"));
            }
        }
        if (room == "salon2" && !SceneBeats.HasFired("l10.dolls") && O.Active("World/Room 3") && DollSeen(now, light)) SceneBeats.Once("l10.dolls", S("b.dolls"));
        if (room == "korytarz") SceneBeats.Once("l10.corridor", S("b.corridor"));
        if (room == "automat" && !AfterGame) SceneBeats.Once("l10.automat", S("b.automat_room"));
        if (room == "sypialnia4" && feetNow.y < 1.0f) SceneBeats.Once("l10.bedroom4", S("b.bedroom4"));

        _wasGame = Game.Active;

        if (!_attackSeen && room == "sypialnia4" && Location9.Location9Profile.PlayerClipContains("Attack"))
        {
            _attackSeen = true;
            SceneBeats.Once("l10.attack", S("b.attack"));
        }
        if (_attackSeen && Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk) SceneBeats.Once("l10.attack_after", S("b.attack_after"));
    }

    public void CollectWorldTexts(List<WorldText> list) { }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => Location10Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Location10Furniture.Roots;

    public GameObject FindObject(string path) => O.Go(path);
}
#endif
