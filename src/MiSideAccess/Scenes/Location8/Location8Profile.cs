#if FULL
using Il2Cpp;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location8;

internal sealed partial class Location8Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.EighthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    private readonly List<CharacterDef> _characters;
    internal readonly Location8Loop Loop;
    internal readonly Location8Clock Clock;
    internal readonly Location8Grab Grab;
    internal readonly Location8Escape Esc;
    internal readonly Location8Beats Beats;
    private readonly IPuzzle[] _puzzles;

    internal const string SmallKey = "mala";
    internal const string CreatureKey = "stwor";
    internal const string MitaRoot = "Acts/MitaBroke";
    internal const string MitaBody = "Acts/MitaBroke/BrokenMita";
    internal const string SlouchLifePath = "Quest/Quest 8 - Finish/SlouchLife";
    internal const string ExitDoor = "House/Room Infinity/DoorExit/DoorPhysic Exit";
    internal const string LookBack = "Quest/Quest 1 - FirstOpen/Interactive LookBack";
    internal const string FirstOpen = "Quest/Quest 1 - FirstOpen/Interactive FirstOpen";
    internal const string WindowPath = "Quest/Quest 8 - Finish/Trigger Broke Window";

    internal static string S(string key) => Location8Strings.Get(key);

    public Location8Profile()
    {
        _characters = new List<CharacterDef>
        {
            new CharacterDef
            {
                Key = SmallKey,
                NameOf = () => S("t.small"),
                Present = () => SmallGo() != null,
                Feet = () => { var go = SmallGo(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
                Body = SmallGo,
                Activity = SmallActivity,
                NoTalkOf = () => S("a.no_talk"),
            },
            new CharacterDef
            {
                Key = CreatureKey,
                NameOf = () => S("t.creature"),
                Present = () => CreatureGo() != null,
                Feet = () => { var go = CreatureGo(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
                Body = CreatureGo,
                Activity = () => S("a.creature_walks"),
                NoTalkOf = () => S("a.no_talk"),
            },
        };
        Loop = new Location8Loop(this);
        Clock = new Location8Clock(this);
        Grab = new Location8Grab(this);
        Esc = new Location8Escape(this);
        Beats = new Location8Beats(this);
        _puzzles = new IPuzzle[] { Clock };
    }

    public void Reset()
    {
        O.Reset();
        _world = null;
        Loop.Reset();
        Clock.Reset();
        Grab.Reset();
        Esc.Reset();
        Beats.Reset();
        Location8Corridor.Reset();
        _enterSaid = false;
        _walkSince = -1f;
    }

    private Location8_InfinityRoom _world;

    internal Location8_InfinityRoom World
    {
        get
        {
            if (_world != null && WorldRefs.Alive(_world)) return _world;
            _world = null;
            try { _world = O.Root?.GetComponent<Location8_InfinityRoom>(); } catch { }
            return _world;
        }
    }

    internal int RoomIndex
    {
        get { try { return World?.indexRoom ?? -1; } catch { return -1; } }
    }

    internal bool CanNext
    {
        get { try { return World?.canNextIndex ?? true; } catch { return true; } }
    }

    internal ObjectInteractive Oi(string path)
    {
        var go = O.Go(path);
        if (go == null) return null;
        try { return go.GetComponent<ObjectInteractive>(); } catch { return null; }
    }

    internal bool OiLive(string path)
    {
        var oi = Oi(path);
        try { return oi != null && oi.gameObject.activeInHierarchy && oi.enabled && oi.active; } catch { return false; }
    }

    internal GameObject SmallGo()
    {
        var go = O.Go(MitaBody);
        try { return go != null && go.activeInHierarchy && SceneKind.InLocation(go) ? go : null; } catch { return null; }
    }

    internal Location8_MitaBrokeLife SmallLife
    {
        get { var go = O.Go(MitaBody); try { return go != null ? go.GetComponent<Location8_MitaBrokeLife>() : null; } catch { return null; } }
    }

    private string SmallActivity()
    {
        var go = SmallGo();
        if (go == null) return null;
        try
        {
            if (Grab.Holding) return S("a.small_holds");
            var life = SmallLife;
            var nma = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (life != null && life.enabled && nma != null && nma.enabled && nma.velocity.magnitude > 0.2f) return S("a.small_walks");
            var a = go.GetComponent<Animator>();
            string clip = null;
            try { var ci = a?.GetCurrentAnimatorClipInfo(0); if (ci != null && ci.Length > 0) clip = ci[0].clip?.name; } catch { }
            if (clip != null && clip.Contains("Sit", StringComparison.OrdinalIgnoreCase)) return S("a.small_sits");
            return S("a.small_stands");
        }
        catch { return null; }
    }

    internal GameObject CreatureGo()
    {
        var life = O.Go(SlouchLifePath);
        try
        {
            if (life == null || !life.activeInHierarchy) return null;
            var t = life.transform.Find("SlouchPosition/Slouch");
            return t != null && t.gameObject.activeInHierarchy ? t.gameObject : null;
        }
        catch { return null; }
    }

    private static readonly string[] RoomKeys = { "korytarz", "pokoj", "zakrety" };

    public string RoomOf(Vector3 p)
    {
        if (p.x >= -14.6f && p.x <= 0.2f && p.z >= -19.9f && p.z <= -8.12f) return "pokoj";
        if (p.x >= -13.6f && p.x <= -11.0f && p.z > -8.12f && p.z <= -5.6f && RoomIndex >= 1) return "pokoj";
        if (p.x >= -24.6f && p.x <= -9.6f && p.z > -8.12f && p.z <= 3.8f) return "korytarz";
        if (p.x >= -50f && p.x <= 4f && p.z >= -70f && p.z < -8f) return "zakrety";
        return null;
    }

    public RoomInfo Room(string key)
    {
        if (key == null || Array.IndexOf(RoomKeys, key) < 0) return null;
        return new RoomInfo { Key = key, Nominative = S("room." + key), Genitive = S("room." + key + ".gen"), Instrumental = S("room." + key + ".ins") };
    }

    public IReadOnlyList<DoorDef> Doors => Array.Empty<DoorDef>();

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public bool Dark
    {
        get
        {
            string room = Targets.PlayerRoom;
            if (room == "zakrety") return true;
            if (room != "pokoj") return false;
            int i = RoomIndex;
            return i >= 7 && i <= 15 && !O.Active("House/Room Infinity/Point Light A");
        }
    }

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.EndsWith("Interactive FirstOpen", StringComparison.Ordinal)) return S("oi.door");
            if (p.EndsWith("Interactive LookBack", StringComparison.Ordinal)) return S("oi.door");
            if (p.EndsWith("Interactive BackLock", StringComparison.Ordinal)) return S("oi.door_back");
            if (p.EndsWith("DoorPhysic Exit", StringComparison.Ordinal)) return S("oi.door");
            if (p.EndsWith("Quest/AlarmClock", StringComparison.Ordinal)) return S("oi.clock");
            if (p.EndsWith("Bat/Bat", StringComparison.Ordinal)) return S("oi.bat");
            if (p.Contains("TriggerKick Spider")) return S("oi.spider");
            if (p.EndsWith("Trigger Broke Window", StringComparison.Ordinal)) return S("oi.window");
            if (p.EndsWith("Interactive MitaHelp", StringComparison.Ordinal)) return S("oi.help");
            if (p.EndsWith("Interactive MitaDialogue", StringComparison.Ordinal)) return S("oi.talk");
            if (p.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("oi.cartridge");
            if (p.EndsWith("FlashMita", StringComparison.Ordinal)) return S("oi.flash");
        }
        return null;
    }

    internal const string DigitalClockPath = "House/Room Infinity/InfinityRoom/Decorations/DigitalClock";

    public string DescribeExtra(Target t)
    {
        if (t?.Path != null && t.Kind == TargetKind.Furniture && t.Path.EndsWith(DigitalClockPath, StringComparison.Ordinal))
            return Location8Strings.F("loop.digital_now", Loop.Digital());
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        string p = t.Path;
        if (p.EndsWith("Interactive FirstOpen", StringComparison.Ordinal)) return S("d.door_first");
        if (p.EndsWith("Interactive LookBack", StringComparison.Ordinal) || p.EndsWith(ExitDoor, StringComparison.Ordinal)) return S("d.door_exit");
        if (p.EndsWith("DoorPhysic Exit", StringComparison.Ordinal)) return S("d.door_finish");
        if (p.EndsWith("Interactive BackLock", StringComparison.Ordinal)) return S("d.door_back");
        if (p.EndsWith("Quest/AlarmClock", StringComparison.Ordinal)) return S("d.clock") + " " + Clock.AlarmText();
        if (p.EndsWith("Bat/Bat", StringComparison.Ordinal)) return S("d.bat");
        if (p.Contains("TriggerKick Spider")) return S("d.spider");
        if (p.EndsWith("Trigger Broke Window", StringComparison.Ordinal)) return S("d.window");
        if (p.EndsWith("Interactive MitaHelp", StringComparison.Ordinal)) return S("d.help");
        return null;
    }

    public IReadOnlyList<NoReturnPoint> NoReturnPoints => _noReturn ??= new[]
    {
        new NoReturnPoint { Id = "l8.nr_loop", Text = S("nr.loop"), Due = () => RoomIndex == 18, FlashOnly = true },
    };

    private NoReturnPoint[] _noReturn;

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        if (t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return SmallThings.SeenOnce(t, 4f, "mała rzecz");
        if (t.Path.EndsWith("FlashMita", StringComparison.Ordinal)) return SmallThings.SeenOnce(t, 3f, "mała rzecz");
        if (Targets.PlayerRoom == "korytarz")
        {
            try { var c = t.Center; return c.z > -8.6f || t.Path.EndsWith("Interactive FirstOpen", StringComparison.Ordinal); } catch { return true; }
        }
        return true;
    }

    public string ItemName(string itemObjectName) => HandItemName(itemObjectName) ?? itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string HandItemName(string objectName)
    {
        if (objectName == null) return null;
        if (objectName.Contains("FlashLight", StringComparison.OrdinalIgnoreCase)) return S("hand.flashlight");
        if (objectName.Contains("Bat", StringComparison.Ordinal)) return S("hand.bat");
        if (objectName.Contains("AlarmClock", StringComparison.Ordinal)) return S("hand.alarm_clock");
        return null;
    }

    public string SpeakerLabel(int theme) => theme == 7 ? S("t.small") : null;

    public IReadOnlyList<CharacterDef> Characters => _characters;

    public string NoMarch(Target t) => t != null && t.Key == CharacterSight.KeyOf(_characters[1]) ? S("a.no_talk") : null;

    public void AddTargets(List<Target> list)
    {
        string room = Targets.PlayerRoom;
        AddCharacter(list, _characters[0], SmallGo(), () => DescribeCharacter(_characters[0], S("d.small")));
        AddCharacter(list, _characters[1], CreatureGo(), () => DescribeCharacter(_characters[1], S("d.creature")));

        if (room == "pokoj")
        {
            var sp = O.Go("Quest/Quest 4 - LightOff/HeadCrawlerTinyLegs");
            if (sp != null && Active(sp))
            {
                var holder = new[] { PosOf(sp, new Vector3(-1.67f, 2.6f, -13.72f)) };
                list.Add(new Target
                {
                    Key = "l8:ceiling",
                    Group = TargetGroup.Things,
                    Kind = TargetKind.State,
                    Name = S("t.spider_ceiling"),
                    Go = sp,
                    Col = Col(sp),
                    Pos = () => holder[0],
                    Room = "pokoj",
                    Describe = () => S("d.spider_ceiling"),
                    Path = "(pod sufitem)",
                });
            }
            var tv = O.Go("Quest/Quest 6 - Clock/TriggerLookTelevision");
            if (tv != null && Active(tv))
            {
                list.Add(new Target
                {
                    Key = "l8:tv",
                    Group = TargetGroup.Things,
                    Kind = TargetKind.State,
                    Name = S("t.tv"),
                    Go = tv,
                    Col = Col(tv),
                    Pos = () => new Vector3(-6.12f, 1.30f, -12.90f),
                    Room = "pokoj",
                    Describe = () => S("d.tv"),
                    Path = "(telewizor)",
                });
            }
            if (Clock.Active)
            {
                list.Add(new Target
                {
                    Key = "l8:clocks",
                    Group = TargetGroup.Things,
                    Kind = TargetKind.State,
                    Name = S("t.clocks"),
                    Pos = () => new Vector3(-7.5f, 2.2f, -13.3f),
                    Room = "pokoj",
                    Surrounds = true,
                    Describe = () => S("d.clocks") + " " + Clock.RoomText(),
                    Path = "(zegary)",
                });
            }
        }

        if (room == "korytarz") AddFakeDoor(list, "l8:door_back", O.Go("House/Room Start/RoomDoorCageStatic"), "korytarz");
    }

    private static bool Active(GameObject go) { try { return go != null && go.activeInHierarchy; } catch { return false; } }

    private static Collider Col(GameObject go) { try { return go.GetComponentInChildren<Collider>(); } catch { return null; } }

    private static Vector3 PosOf(GameObject go, Vector3 fallback)
    {
        try { var c = go.GetComponentInChildren<Collider>(); return c != null ? c.bounds.center : go.transform.position; } catch { return fallback; }
    }

    private void AddFakeDoor(List<Target> list, string key, GameObject go, string room)
    {
        if (go == null || !Active(go)) return;
        list.Add(new Target
        {
            Key = key,
            Group = TargetGroup.Passages,
            Kind = TargetKind.FakeDoor,
            Name = S("oi.door_back"),
            Go = go,
            Col = Col(go),
            Room = room,
            Describe = () => S("d.door_back"),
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
        string a = null;
        try { a = def.Activity?.Invoke(); } catch { }
        return string.IsNullOrEmpty(a) ? fixedText : fixedText + " " + WalkNav.Capital(a) + ".";
    }

    public GameWayGoal GameWay(string room)
    {
        if (Esc.Chasing) return null;
        switch (room)
        {
            case "korytarz":
                if (OiLive(FirstOpen)) return DoorGoal("l8:way:first", new Vector3(-12.28f, 0f, -7.35f), new Vector3(-12.28f, 1.3f, -8.12f), FirstOpen);
                return null;
            case "pokoj":
                return LoopGoal();
            case "zakrety":
                return CorridorGoal();
        }
        return null;
    }

    private GameWayGoal DoorGoal(string key, Vector3 point, Vector3 look, string oiPath, string arrived = null) => new()
    {
        Key = key,
        Point = point,
        Radius = 0.25f,
        LookAt = look,
        ArrivedText = arrived ?? S("way.arrived_door"),
        Use = () => ThingTarget(oiPath),
    };

    internal Target ThingTarget(string path)
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Interactive && t.Path != null && t.Path.EndsWith(path, StringComparison.Ordinal));
    }

    private GameWayGoal LoopGoal()
    {
        int r = RoomIndex;
        if (O.Active("Quest/Quest 7 - MitaTakePlayer/Corridor Curve 1")) return CorridorGoal();
        if (!CanNext && O.ZoneArmed("Quest/Quest 3 - Knifes/TriggerBlood"))
        {
            Collider zone = null;
            try { zone = O.Go("Quest/Quest 3 - Knifes/TriggerBlood")?.GetComponent<Collider>(); } catch { }
            if (zone != null) return new GameWayGoal { Key = "l8:way:blood", Point = new Vector3(-12.3f, 0f, -14.2f), Zone = zone };
        }
        var sp = O.Go("Quest/Quest 4 - LightOff/HeadCrawlerTinyLegs");
        if (!CanNext && O.Active("Quest/Quest 4 - LightOff") && sp != null)
            return new GameWayGoal { Key = "l8:way:ceiling", Point = new Vector3(-3.65f, 0f, -14.3f), Radius = 0.25f, LookAt = Active(sp) ? PosOf(sp, new Vector3(-1.67f, 2.6f, -13.72f)) : new Vector3(-1.67f, 2.6f, -13.72f), ArrivedText = S("way.arrived_look") };
        var scare = ScareGoal();
        if (scare != null) return scare;
        if (OiLive("Quest/Quest 5 - Rain-Bat-Spiders/Bat/Bat"))
            return new GameWayGoal { Key = "l8:way:bat", Point = new Vector3(-5.45f, 0f, -14.8f), Radius = 0.2f, LookAt = new Vector3(-4.87f, 0.4f, -16.05f), ArrivedText = S("way.arrived_bat"), Use = () => ThingTarget("Bat/Bat") };
        if (O.ZoneArmed("Quest/Quest 5 - Rain-Bat-Spiders/TriggerBat"))
        {
            Collider zone = null;
            try { zone = O.Go("Quest/Quest 5 - Rain-Bat-Spiders/TriggerBat")?.GetComponent<Collider>(); } catch { }
            if (zone != null) return new GameWayGoal { Key = "l8:way:batzone", Point = new Vector3(-8.9f, 0f, -14.25f), Zone = zone };
        }
        var spiderGoal = SpiderGoal();
        if (spiderGoal != null) return spiderGoal;
        if (!CanNext)
        {
            var tv = O.Go("Quest/Quest 6 - Clock/TriggerLookTelevision");
            if ((tv != null && Active(tv)) || O.ZoneArmed("Quest/Quest 6 - Clock/Trigger TVActivation"))
                return new GameWayGoal { Key = "l8:way:tv", Point = new Vector3(-6.1f, 0f, -14.3f), Radius = 0.2f, LookAt = new Vector3(-6.12f, 1.30f, -12.90f), ArrivedText = S("way.arrived_tv") };
            if (O.ZoneArmed("Quest/Quest 6 - Clock/Trigger StopClock"))
            {
                Collider zone = null;
                try { zone = O.Go("Quest/Quest 6 - Clock/Trigger StopClock")?.GetComponent<Collider>(); } catch { }
                if (zone != null) return new GameWayGoal { Key = "l8:way:stopclock", Point = new Vector3(-2.3f, 0f, -18.4f), Zone = zone, ArrivedText = string.Empty };
            }
            if (OiLive("House/Room Infinity/Quest/AlarmClock"))
                return new GameWayGoal { Key = "l8:way:clock", Point = new Vector3(-5.7f, 0f, -13.75f), Radius = 0.2f, LookAt = new Vector3(-5.68f, 1.15f, -13.01f), ArrivedText = S("way.arrived_clock"), Use = () => ThingTarget("Quest/AlarmClock") };
        }
        if (OiLive(WindowPath))
            return new GameWayGoal { Key = "l8:way:window", Point = new Vector3(-9.75f, 0f, -14.7f), Radius = 0.2f, LookAt = new Vector3(-9.31f, 1.5f, -15.36f), ArrivedText = S("way.arrived_window"), Use = () => ThingTarget(WindowPath) };
        string door = OiLive(LookBack) ? LookBack : ExitDoor;
        return DoorGoal("l8:way:door", new Vector3(-2.3f, 0f, -18.9f), new Vector3(-2.28f, 1.3f, -19.43f), door);
    }

    private GameWayGoal ScareGoal()
    {
        if (!O.Active("Quest/Quest 4 - LightOff/ScreamerSpider")) return null;
        var look = O.Go("Quest/Quest 4 - LightOff/ScreamerSpider/Look");
        var fwd = O.Go("Quest/Quest 4 - LightOff/ScreamerSpider/Look Forward");
        bool lookOn = look != null && Active(look), fwdOn = fwd != null && Active(fwd);
        if (!lookOn && !fwdOn) return null;
        var feet = WorldRefs.FeetOrZero;
        if (fwdOn && (feet.x > -4.6f || !lookOn))
            return new GameWayGoal { Key = "l8:way:scare_fwd", Point = new Vector3(-2.35f, 0f, -15.6f), Radius = 0.3f, LookAt = new Vector3(-2.28f, 1.4f, -17.18f), ArrivedText = S("way.arrived_ahead") };
        return new GameWayGoal { Key = "l8:way:scare", Point = new Vector3(-6.6f, 0f, -14.3f), Radius = 0.3f, LookAt = new Vector3(-5.25f, 1.4f, -14.29f), ArrivedText = S("way.arrived_ahead") };
    }

    private GameWayGoal SpiderGoal()
    {
        (string Kick, Vector3 Point, Vector3 Look)[] spiders =
        {
            ("Quest/Quest 5 - Rain-Bat-Spiders/Spiders Wires/TriggerKick Spider1", new Vector3(-11.45f, 0f, -14.0f), new Vector3(-10.13f, 1.2f, -14.17f)),
            ("Quest/Quest 5 - Rain-Bat-Spiders/Spiders Wires/TriggerKick Spider2", new Vector3(-6.85f, 0f, -13.8f), new Vector3(-5.54f, 1.2f, -14.09f)),
            ("Quest/Quest 5 - Rain-Bat-Spiders/Spiders Wires/TriggerKick Spider3", new Vector3(-2.3f, 0f, -15.3f), new Vector3(-2.37f, 1.2f, -16.61f)),
        };
        foreach (var (kick, point, look) in spiders)
        {
            if (!OiLive(kick)) continue;
            string k = kick;
            return new GameWayGoal { Key = "l8:way:" + kick.Substring(kick.Length - 7), Point = point, Radius = 0.2f, LookAt = look, ArrivedText = S("way.arrived_spider"), Use = () => ThingTarget(k) };
        }
        return null;
    }

    private GameWayGoal CorridorGoal()
    {
        const string help = "Quest/Quest 7 - MitaTakePlayer/Corridor Curve Finish/Interactive MitaHelp";
        const string door = "Quest/Quest 7 - MitaTakePlayer/RoomFinish/DoorExit/DoorPhysic Exit";
        if (OiLive(help))
            return new GameWayGoal { Key = "l8:way:help", Point = new Vector3(-45.9f, 0f, -56.05f), Radius = 0.3f, LookAt = new Vector3(-46.68f, 0.5f, -56.03f), ArrivedText = S("way.arrived_help"), Use = () => ThingTarget("Interactive MitaHelp") };
        if (OiLive(door))
            return DoorGoal("l8:way:finish", new Vector3(-38.6f, 0f, -55.7f), new Vector3(-37.79f, 1.3f, -55.66f), door);
        var feet = WorldRefs.FeetOrZero;
        if (Location8Corridor.AtEnd(feet)) return null;
        if (!Location8Corridor.OnAxis(feet))
            return new GameWayGoal { Key = Location8Corridor.EntryKey, Point = Location8Corridor.Entry, Radius = 0.4f, LookAt = new Vector3(-2.25f, 1.3f, -20f), ArrivedText = S("way.arrived_curve") };
        return new GameWayGoal { Key = Location8Corridor.AxisKey, Point = Location8Corridor.End, Radius = 0.6f };
    }

    public bool HintOptional(Interface_KeyHint_Key h)
    {
        try
        {
            string k = h?.nameKey;
            if (k == null || !k.Equals("Shift", StringComparison.OrdinalIgnoreCase)) return false;
            if ((Esc.CreatureMode == 1 || Esc.Chasing) && !A11y.RealTime.EscapeGuide.Active) return false;
            return true;
        }
        catch { return false; }
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => Grab.IsReleaseHint(h);

    public bool QuietModeSentences => Grab.Holding;

    public bool SuppressReaction(out string reason)
    {
        if (Clock.SuppressReaction(out reason)) return true;
        if (Time.realtimeSinceStartup - Loop.LastTransitAt < 3f) { reason = "przejście drzwiami: zmiany mówi opis pokoju"; return true; }
        reason = null;
        return false;
    }

    public string PauseExitNote => S("pause.nosave");

    public string F1Lead() => Targets.PlayerRoom == "pokoj" ? Clock.F1Text() : null;

    public void CollectWorldTexts(List<WorldText> list) => Loop.CollectWorldTexts(list);

    public IReadOnlyList<IPuzzle> Puzzles => _puzzles;

    private bool _enterSaid;
    private float _walkSince = -1f;

    public void TickBeats()
    {
        if (!_enterSaid && SceneKind.Entry == LocationEntry.Chain)
        {
            string clip = null;
            try { var pm = WorldRefs.PlayerMove; var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null; clip = a?.animationStart?.name; } catch { }
            if (clip != null && clip.Contains("EnterInInfinityRoom")) { _enterSaid = true; SceneBeats.Once("l8.enter", S("b.version")); }
        }
        if (Targets.PlayerRoom == "korytarz" && Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk)
        {
            float now = Time.realtimeSinceStartup;
            if (_walkSince < 0f) _walkSince = now;
            if (now - _walkSince > 0.3f) SceneBeats.Once("l8.start", S("l8.start"));
        }
        if (Targets.PlayerRoom == "pokoj" && Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk && Loop.LastSentence != null)
            SceneBeats.Once("l8.nosave", S("b.nosave"));
        Loop.Tick();
        Clock.Tick();
        Grab.Tick();
        Beats.Tick();
        Esc.TickBeats();
    }

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => Location8Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Location8Furniture.Roots;

    public GameObject FindObject(string path) => O.Go(path);

    public A11y.RealTime.IEscapeSequence Escape => Esc;
}
#endif
