#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location4;
using MiSideAccess.Scenes.RealRoom;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location14;

internal sealed partial class Location14Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.EighteenthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new(SceneKind.EighteenthLocationIndex);
    internal readonly RealRoomLayout RoomL = new(SceneKind.EighteenthLocationIndex);
    internal readonly Location14Mobile Mobile;
    internal readonly Location14Pc Pc;
    internal readonly Location14Monitor Monitor;
    internal readonly Location14Days Days;
    private readonly Gameplay.IMinigame[] _minigames;
    private readonly List<DoorDef> _doors;
    internal readonly DoorDef DBedMain, DMainKitchen;
    private readonly List<FurnitureDef> _furniture;
    private readonly CharacterDef _mita, _creepy;
    private readonly List<CharacterDef> _chars;

    internal static string S(string key) => Location14Strings.Get(key);
    internal static string F(string key, params object[] a) => Location14Strings.F(key, a);
    internal static float Now => Time.realtimeSinceStartup;

    internal static Location14Profile Inst { get; private set; }

    internal static readonly HouseXform X = HouseXform.Scene16;

    internal const string H = "World/Tamagotchi/HouseGameNormal Tamagotchi/HouseGame Tamagotchi/House/";
    internal const string Q1 = "Quest/Quest 1", Q2 = "Quest/Quest 2 Start", Q3 = "Quest/Quest 3 RealRoom", Q4 = "Quest/Quest 4 MonitorGameOther";
    internal const string SaveZone = Q1 + "/Trigger Save";
    internal const string Phone = "World/Tamagotchi/Smartphone";
    internal const string Cartridge = H + "Bedroom/Cartridge/Cartridge Console";
    internal const string Bedroom = H + "Bedroom";
    internal const string CoreDoor = H + "DoorPhysic Bedroom-Toilet";
    internal const string MobileBody = Q1 + "/Player Mobile";
    internal const string ZoneKitchen = Q1 + "/Trigger PlayerMobile", ZoneNear = Q1 + "/Trigger NearPlayer";
    internal const string MitaKitchen = Q1 + "/Mita KitchenAttack", MitaKitchenBody = MitaKitchen + "/MitaPerson Mita";
    internal const string Creepy = Q1 + "/CreepyMita", CreepyBody = Creepy + "/CreepyMita";
    internal const string PcCanvas = Q3 + "/CanvasDisplay";
    internal const string Hints = Q3 + "/Hints";
    internal const string BedThing = Q3 + "/AnimationsPlayer/Interactive Bed";
    internal const string Chair = "World/RealRoom/Chair/ChairPC";
    internal const string DoorRoom = "World/RealRoom/Door";
    internal const string Ramen = "World/RealRoom/Ramen/Ramen Position/RamenBusket";
    internal const string KickCanvas = "Acts/Canvas Kick", ActMita = "Acts/Mita", ActMitaBody = ActMita + "/MitaPerson Mita";

    internal const string RoomCore = "rdzen16", RoomReal = RoomFurniture.Room;
    private static readonly RoomInfo CoreInfo = Location14Strings.Room("room.rdzen", RoomCore);
    private static readonly RoomInfo RealInfo = Location14Strings.Room("room.pokoj", RoomReal);

    public Location14Profile()
    {
        Inst = this;
        var d = HouseNormal.CreateDoors();
        DBedMain = X.Door(d.MainBedroom);
        DMainKitchen = X.Door(d.MainKitchen);
        _doors = new List<DoorDef> { DBedMain, DMainKitchen };
        _furniture = Location4Furniture.All
            .Where(f => f.Room != "łazienka" && !f.Path.EndsWith("Bedroom TableGame", StringComparison.Ordinal) && !f.Path.EndsWith("Kitchen Chair 4", StringComparison.Ordinal))
            .Select(X.Furniture).ToList();
        foreach (var f in _furniture) f.Parts = f.Parts.Where(x => !x.EndsWith("Kitchen Chair 4", StringComparison.Ordinal) && !x.EndsWith("Bedroom TableGame", StringComparison.Ordinal)).ToArray();
        foreach (var f in RoomFurniture.All) if (f.Id != "pokoj.krzeslo") _furniture.Add(f);
        _furniture.AddRange(Location14ExtraFurniture.Build());
        _mita = new CharacterDef
        {
            Key = "mita16",
            NameOf = () => S("t.mita"),
            Present = () => MitaGo() != null,
            Feet = () => { var b = MitaGo(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
            Body = MitaGo,
            Activity = MitaActivity,
            NoTalkOf = () => S("a.no_talk"),
        };
        _creepy = new CharacterDef
        {
            Key = "blada16",
            NameOf = () => S("t.creepy"),
            Present = () => CreepyGo() != null,
            Feet = () => { var b = CreepyGo(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
            Body = CreepyGo,
            Activity = CreepyActivity,
            NoTalkOf = () => S("a.no_talk"),
        };
        _chars = new List<CharacterDef> { _mita, _creepy };
        Mobile = new Location14Mobile(this);
        Pc = new Location14Pc(this);
        Monitor = new Location14Monitor(this);
        Days = new Location14Days(this);
        _minigames = new Gameplay.IMinigame[] { Mobile, Pc, Monitor };
        Dialogue3DReader.LineShown += OnLine;
    }

    public void Reset()
    {
        O.Reset();
        RoomL.Reset();
        _mitaP = null; _mitaAt = float.NegativeInfinity;
        _foreignSet = false;
        _walkSince = -1f;
        _cartAt = -10f;
        Lines.Clear();
        BeatsReset();
        Mobile.Reset();
        Pc.Reset();
        Monitor.Reset();
        Days.Reset();
        if (PathPlanner.IgnoreForeignScenes) PathPlanner.IgnoreForeignScenes = false;
        try { var n = UI.UiText.Collapse(GlobalLanguage.GetString("Names", 0)); if (n.Length > 0 && !UI.UiText.IsMissingTranslation(n)) { _mita.Name = n; } } catch { }
    }

    internal bool Active(string rel) => O.Active(rel);

    internal bool Usable(string rel) => UsableGo(Go(rel));

    internal static bool UsableGo(GameObject go)
    {
        if (go == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            var oi = go.GetComponent<ObjectInteractive>();
            return oi != null && oi.active && oi.enabled;
        }
        catch { return false; }
    }

    internal GameObject Go(string rel)
    {
        if (rel == null) return null;
        if (rel.StartsWith("~/", StringComparison.Ordinal)) return RoomL.Go(rel);
        return O.Go(rel);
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

    internal static string PlayerLoopClip()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
            return a?.animationLoop?.name;
        }
        catch { return null; }
    }

    internal static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private MitaPerson _mitaP;
    private float _mitaAt = float.NegativeInfinity;

    internal MitaPerson MitaP
    {
        get
        {
            if (_mitaP != null && WorldRefs.Alive(_mitaP)) return _mitaP;
            _mitaP = null;
            if (Now - _mitaAt < 1f) return null;
            _mitaAt = Now;
            try { _mitaP = O.Go(MitaKitchen)?.GetComponent<MitaPerson>(); } catch { }
            return _mitaP;
        }
    }

    internal GameObject MitaGo()
    {
        var go = O.Go(MitaKitchenBody);
        try { return go != null && go.activeInHierarchy ? go : null; } catch { return null; }
    }

    internal GameObject CreepyGo()
    {
        var go = O.Go(CreepyBody);
        try { return go != null && go.activeInHierarchy ? go : null; } catch { return null; }
    }

    internal string MitaClip()
    {
        try
        {
            var a = MitaP?.animMita;
            if (a == null || !a.isActiveAndEnabled) return null;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            return ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
        }
        catch { return null; }
    }

    private string MitaActivity()
    {
        string clip = MitaClip() ?? string.Empty;
        if (clip.Contains("Bat") || clip.Contains("Target") || clip.Contains("Near")) return S("a.mita_bat");
        if (clip.Contains("Take")) return S("a.mita_hold");
        return null;
    }

    private string CreepyActivity()
    {
        var b = CreepyGo();
        if (b == null) return null;
        try { return Flat(b.transform.position, new Vector3(-26.33f, 12f, -85.94f)) < 0.5f ? S("a.creepy_stand") : S("a.creepy_walk"); } catch { return null; }
    }

    public IReadOnlyList<CharacterDef> Characters => _chars;

    public string SpeakerLabel(int theme) => theme == 8 ? S("t.dark") : theme == 6 ? S("t.creepy") : null;

    public string RoomOf(Vector3 p)
    {
        if (p.y < 6f) return Cur == Stage.Dark ? null : RoomReal;
        string r = X.RoomOfHouse(p);
        return r == "łazienka" ? RoomCore : r;
    }

    public RoomInfo Room(string key) => key == RoomCore ? CoreInfo : key == RoomReal ? RealInfo : HouseCommon.Room(key);

    internal static string InRoom(string key) => key switch
    {
        "salon" => S("in.salon"),
        "sypialnia" => S("in.sypialnia"),
        "kuchnia" => S("in.kuchnia"),
        RoomCore => S("in.core"),
        _ => S("in.house"),
    };

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public bool SeeThrough(Collider c)
    {
        if (c == null) return false;
        try
        {
            if (c.GetComponent<Renderer>() != null) return false;
            return c.GetComponent<Trigger_MouseEvent>() != null || c.GetComponent<ObjectInteractive>() != null || c.GetComponent<Trigger_Event>() != null;
        }
        catch { return false; }
    }

    private static readonly (string Suffix, string Key)[] RoomThings =
    {
        ("/Interactive FashUp", "FashUp"), ("/Interactive FashDown", "FashDown"), ("/Interactive Dress", "Dress"), ("/Interactive Undress", "Undress"),
        ("/Interactive Chair AfterScreamer", "ChairAfter"), ("/Interactive Chair", "Chair"), ("/RamenBusket", "Ramen"), ("/Interactive Bed", "Bed"),
    };

    internal static string RoomThingKey(string path)
    {
        if (path == null) return null;
        foreach (var (suf, key) in RoomThings) if (path.EndsWith(suf, StringComparison.Ordinal)) return key;
        return null;
    }

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.EndsWith("/Smartphone", StringComparison.Ordinal)) return S("oi.phone");
            if (p.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("oi.cartridge");
            if (p.EndsWith("DoorPhysic Bedroom-Toilet", StringComparison.Ordinal)) return S("oi.core_door");
            string k = RoomThingKey(p);
            if (k != null) return S("oi." + k);
        }
        return null;
    }

    public string DescribeExtra(Target t)
    {
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        if (t.Path.EndsWith("/Smartphone", StringComparison.Ordinal)) return S("d.phone");
        if (t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("d.cartridge");
        string k = RoomThingKey(t.Path);
        return k != null ? S("d." + k) : null;
    }

    public string ItemName(string itemObjectName) => itemObjectName;
    public string Plural(string itemName, int n) => null;
    public string HandItemName(string objectName) => null;

    public void AddTargets(List<Target> list)
    {
        foreach (var t in list)
        {
            if (t.Kind != TargetKind.Interactive || t.OnUse != null) continue;
            string k = RoomThingKey(t.Path);
            if (k != "ChairAfter" && k != "Bed" && k != "Dress" && k != "Undress") continue;
            var g = t;
            g.OnUse = shift => UseNear(g);
        }
        AddCharacter(list, _mita, MitaGo(), S("d.mita"));
        AddCharacter(list, _creepy, CreepyGo(), S("d.creepy"));
    }

    private void UseNear(Target t)
    {
        var copy = new Target { Key = t.Key, Group = t.Group, Kind = t.Kind, Name = t.Name, Go = t.Go, Col = t.Col, Oi = t.Oi, Pos = t.Pos, Room = t.Room, Path = t.Path };
        float reach = Interact.Reach;
        try { var r = ReachFor(t); if (r.HasValue) reach = Math.Max(reach, r.Value); } catch { }
        float d;
        try { d = t.FlatDistance(WorldRefs.FeetOrZero); } catch { d = 99f; }
        if (d > reach) { Interact.Use(copy); return; }
        ModLog.Line("USE", FormattableString.Invariant($"{t.Name}: rzecz dnia w zasięgu ({d:F2} m z {reach:F2}): kliknięcie gry bez celowania"));
        Interact.UseReached(copy);
    }

    private void AddCharacter(List<Target> list, CharacterDef def, GameObject body, string look)
    {
        if (body == null) return;
        Vector3 feet;
        try { feet = body.transform.position; } catch { return; }
        list.Add(new Target
        {
            Key = CharacterSight.KeyOf(def),
            Group = TargetGroup.Characters,
            Kind = TargetKind.Character,
            Name = def.Name,
            Go = body,
            Pos = () => { try { return body.transform.position + Vector3.up * 1.0f; } catch { return feet; } },
            Room = RoomOf(feet),
            Describe = () =>
            {
                string a = def.Activity?.Invoke();
                return string.IsNullOrEmpty(a) ? look : WalkNav.Capital(a) + ". " + look;
            },
            Path = def.Key,
        });
    }

    internal bool CartridgeLeft
    {
        get
        {
            if (Now - _cartAt > 1f) { _cartAt = Now; _cartLeft = CollectibleLeft(Go(Cartridge)); }
            return _cartLeft;
        }
    }

    private bool _cartLeft;
    private float _cartAt = -10f;

    internal static bool CollectibleLeft(GameObject go)
    {
        if (go == null) return false;
        try
        {
            var oi = go.GetComponent<ObjectInteractive>();
            if (oi == null || !oi.active) return false;
            FlashTaker ft = null;
            for (var tr = go.transform; tr != null && ft == null; tr = tr.parent) ft = tr.GetComponent<FlashTaker>();
            if (ft == null || string.IsNullOrEmpty(ft.save)) return true;
            return !GlobalAM.LoadDataStringExists("Flashes", ft.save);
        }
        catch { return false; }
    }

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        if (t.Path.EndsWith("DoorPhysic Bedroom-Toilet", StringComparison.Ordinal)) return false;
        if (t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return SceneBeats.HasFired("l16.cart_warn") || SmallThings.SeenOnce(t, 3f, "mała rzecz");
        return true;
    }

    public float? ReachFor(Target t)
    {
        if (t?.Path == null) return null;
        string k = RoomThingKey(t.Path);
        if (k == "Bed" || k == "Dress" || k == "Undress") return 1.1f;
        if (k == "ChairAfter") return 1.7f;
        return null;
    }

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;
    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();
    public void CollectWorldTexts(List<WorldText> list) { }
    public int CoverageCut() => 0;
    public IReadOnlyList<FurnitureDef> Furniture => _furniture;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => new List<(string, string)>
    {
        (H + "Bedroom", "sypialnia"), (H + "Main", "salon"), (H + "Kitchen", "kuchnia"), ("~/World/RealRoom Furniture", RoomReal),
    };

    public GameObject FindObject(string path) => Go(path);

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    public bool SuppressReaction(out string reason)
    {
        reason = null;
        if (Mobile.Active) { reason = "chodzenie zdalne"; return true; }
        if (Pc.Active) { reason = "komputer"; return true; }
        if (Monitor.Active) { reason = "gra na monitorze"; return true; }
        if (Cur == Stage.Room) { reason = "pętla dni (cele mówi profil)"; return true; }
        return false;
    }

    public bool QuietModeSentences => Cur >= Stage.Phone;

    public string PauseExitNote => Cur >= Stage.Dark ? S("pause.part2") : S("pause.part1");

    public string SilentSaveText => S("silent");

    public bool SilentSaveDeferred => Cur < Stage.Room;

    public string F1Lead() => Cur == Stage.Room ? Days.Lead() : null;

    internal float StageAt => _stageAt;

    internal string MitaName => _mita.Name;

    private bool _foreignSet;
    private float _walkSince = -1f;

    internal static void Say(string text, string context = "scene")
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Speech.Say(text, interrupt: false, context: context, allowRepeat: true, maxReturns: 1);
        History.Add(text);
    }
}

internal static class Location14ExtraFurniture
{
    internal const string Table = "furn.location14";

    internal static FurnitureDef[] Build() => new[]
    {
        new FurnitureDef
        {
            Id = "pokoj16.krzeslo", Room = Location14Profile.RoomReal, Path = Location14Profile.Chair, Name = "Krzesło przy biurku", Short = "krzesło",
            Describe = "Obrotowe, przy biurku z komputerem.",
            YieldTo = new[] { "Interactive Dress", "Interactive Undress", "Interactive Chair", "Interactive Chair AfterScreamer" },
        }.Texts(Table),
        new FurnitureDef
        {
            Id = "pokoj16.drzwi", Room = Location14Profile.RoomReal, Path = Location14Profile.DoorRoom + "/Door", Name = "Drzwi pokoju", Short = "drzwi",
            Describe = "Jedyne drzwi pokoju, w rogu przy komodzie.",
            YieldTo = new[] { "Interactive FashUp", "Interactive FashDown" },
        }.Texts(Table),
    };
}
#endif
