#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location13;
using MiSideAccess.Scenes.Location4;
using MiSideAccess.Scenes.Location6;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location15;

internal sealed partial class Location15Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.NineteenthLocationIndex;
    public bool HasWalking => true;
    public bool MultiLevelFloors => true;

    internal readonly SceneObjects O = new(SceneKind.NineteenthLocationIndex);
    internal readonly Location13Console Console;
    internal readonly Location15ScreenId ScreenId;
    private readonly Gameplay.IMinigame[] _minigames;
    private readonly List<DoorDef> _doors;
    internal readonly DoorDef DToiletMain, DMainKitchen, DMainBedroom, DCage;
    private readonly List<FurnitureDef> _furniture;
    private readonly List<(string Path, string Room)> _roots;
    private readonly CharacterDef _mita;
    private readonly List<CharacterDef> _chars;

    internal static string S(string key) => Location15Strings.Get(key);
    internal static string F(string key, params object[] a) => Location15Strings.F(key, a);
    internal static float Now => Time.realtimeSinceStartup;

    internal static Location15Profile Inst { get; private set; }

    internal const string H = HouseNormal.H;
    internal const string Basement = H + "Basement/";
    internal const string CageDoorPath = Basement + "Cage/CageDoor";
    internal const string Safe = Basement + "Safe";
    internal const string Flash = H + "Bedroom/FlashMita/FlashMita";
    internal const string Cartridge = Basement + "Table MehMita/Cartridge/Cartridge Console";
    internal const string CoreRoom = "House/CoreRoom";
    internal const string FrontLeaf = H + "DoorI Exit";
    internal const string ActMita = "Acts/Mita/MitaPerson Mita";

    internal const string RoomCage = "klatka17", RoomVest = "przedsionek17", RoomCore = "rdzen17";
    private static readonly RoomInfo CageInfo = Location15Strings.Room("room.klatka", RoomCage);
    private static readonly RoomInfo VestInfo = Location15Strings.Room("room.przedsionek", RoomVest);
    private static readonly RoomInfo CoreInfo = Location15Strings.Room("room.rdzen", RoomCore);

    public Location15Profile()
    {
        Inst = this;
        var d = HouseNormal.CreateDoors();
        DToiletMain = d.ToiletMain;
        DMainKitchen = d.MainKitchen;
        DMainBedroom = d.MainBedroom;
        _doors = new List<DoorDef> { DToiletMain, DMainKitchen, DMainBedroom };
        DCage = new DoorDef { PathSuffix = "CageDoor", RoomA = RoomCage, RoomB = "dol", Center = new Vector3(11.85f, -3f, -10.64f), Normal = Vector3.right };
        _furniture = Location4Furniture.All.ToList();
        _furniture.AddRange(Location6Furniture.All);
        foreach (var d15 in Location15ExtraFurniture.Build())
        {
            int at = _furniture.FindIndex(f => f.Id == d15.Id);
            if (at >= 0) _furniture[at] = d15; else _furniture.Add(d15);
        }
        _furniture.RemoveAll(f => f.Id == "dol.kartony_klatka");
        _roots = HouseNormal.RoomRoots.Concat(Location6Furniture.Roots).ToList();
        _mita = new CharacterDef
        {
            Key = "mita17",
            NameOf = () => S("t.mita"),
            Present = () => MitaGo() != null,
            Feet = () => { var b = MitaGo(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
            Body = MitaGo,
            Activity = MitaActivity,
            NoTalkOf = () => S("a.no_talk"),
        };
        _chars = new List<CharacterDef> { _mita };
        Console = new Location13Console(new ConsoleHost
        {
            SceneIndex = SceneKind.NineteenthLocationIndex,
            Id = "konsola17",
            FindMain = FindConsole,
            Seat = ConsoleSeat,
            Paper = () => ConsoleSeat() != null || Console?.Active == true ? S("c.paper") : null,
            FlashLeft = ConsoleFlashLeft,
            ArcadeAchievement = "ACHI_logB",
        });
        ScreenId = new Location15ScreenId(this);
        _minigames = new Gameplay.IMinigame[] { Console, ScreenId };
        Location6Keypad.Prepare(_furniture);
        Dialogue3DReader.LineShown += OnLine;
    }

    public void Reset()
    {
        O.Reset();
        _quests.Clear();
        _questsAt = -1f;
        _console = null;
        _consoleAt = float.NegativeInfinity;
        _follow = null;
        _followAt = float.NegativeInfinity;
        Console.Reset();
        ScreenId.Reset();
        BeatsReset();
        SmallThings.Reset();
        Location6Keypad.Reset();
        try { var n = UiText.Collapse(GlobalLanguage.GetString("Names", 0)); if (n.Length > 0 && !UiText.IsMissingTranslation(n)) _mita.Name = n; } catch { }
    }

    internal GameObject Go(string rel) => rel == null ? null : O.Go(rel);

    internal bool Active(string rel) { var g = Go(rel); try { return g != null && g.activeInHierarchy; } catch { return false; } }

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

    private readonly Dictionary<int, Transform> _quests = new();
    private float _questsAt = -1f;

    internal Transform Quest(int n)
    {
        if (_quests.TryGetValue(n, out var t) && t != null && WorldRefs.Alive(t)) return t;
        if (Now - _questsAt < 0.5f && _quests.ContainsKey(n)) return null;
        _questsAt = Now;
        _quests.Clear();
        var root = O.Go("Quest");
        if (root == null) return null;
        try
        {
            var r = root.transform;
            for (int i = 0; i < r.childCount; i++)
            {
                var c = r.GetChild(i);
                if (c == null || !c.name.StartsWith("Quest ", StringComparison.Ordinal)) continue;
                var num = new string(c.name.Substring(6).TakeWhile(char.IsDigit).ToArray());
                if (int.TryParse(num, out int k)) _quests[k] = c;
            }
        }
        catch { }
        return _quests.TryGetValue(n, out t) ? t : null;
    }

    internal bool QuestActive(int n) { var q = Quest(n); try { return q != null && q.gameObject.activeInHierarchy; } catch { return false; } }

    internal GameObject InQuest(int n, string rel)
    {
        var q = Quest(n);
        try { var t = q != null ? q.Find(rel) : null; return t != null ? t.gameObject : null; } catch { return null; }
    }

    internal static bool On(GameObject go) { try { return go != null && go.activeInHierarchy; } catch { return false; } }

    internal static bool Armed(GameObject go)
    {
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

    private GamesCore_Main _console;
    private float _consoleAt = float.NegativeInfinity;

    private GamesCore_Main FindConsole()
    {
        if (_console != null && WorldRefs.Alive(_console)) return _console;
        _console = null;
        if (Now - _consoleAt < 1f) return null;
        _consoleAt = Now;
        try
        {
            foreach (var c in Resources.FindObjectsOfTypeAll<GamesCore_Main>())
                if (c != null && c.gameObject.scene.buildIndex == SceneKind.NineteenthLocationIndex) { _console = c; break; }
        }
        catch { }
        return _console;
    }

    internal ObjectInteractive ConsoleSeat()
    {
        var q = Quest(4);
        if (q == null) return null;
        try
        {
            foreach (var oi in q.GetComponentsInChildren<ObjectInteractive>(false))
                if (oi != null && oi.gameObject.name == "InteractivePC" && UsableGo(oi.gameObject)) return oi;
        }
        catch { }
        return null;
    }

    internal GameObject Lever()
    {
        var q = Quest(4);
        if (q == null) return null;
        try
        {
            foreach (var oi in q.GetComponentsInChildren<ObjectInteractive>(false))
            {
                if (oi == null || oi.gameObject.name != "Interactive") continue;
                var p = oi.transform.parent;
                if (p != null && p.name.StartsWith("AnimationPlayer ", StringComparison.Ordinal) && UsableGo(oi.gameObject)) return oi.gameObject;
            }
        }
        catch { }
        return null;
    }

    internal GameObject BasementPc()
    {
        var g = InQuest(5, "InteractivePC");
        return UsableGo(g) ? g : null;
    }

    internal GameObject FrontDoor()
    {
        var q6 = InQuest(6, "Interactive DoorI JustOpenDoor Last");
        if (UsableGo(q6)) return q6;
        var q5 = InQuest(5, "Interactive DoorI JustOpenDoor");
        return UsableGo(q5) ? q5 : null;
    }

    internal GameObject MitaGo()
    {
        GameObject g = null;
        switch (Cur)
        {
            case Stage.Cage: g = InQuest(1, "Mita Future/MitaPerson Future"); break;
            case Stage.Murder: g = InQuest(2, "Mita/MitaPerson Mita"); break;
            case Stage.Bedroom:
            case Stage.Core: g = InQuest(3, "Mita Future/MitaPerson Future"); break;
            case Stage.Day:
            case Stage.Exit: g = Go(ActMita); break;
        }
        return On(g) ? g : null;
    }

    private Location15_MitaKind_Follow _follow;
    private float _followAt = float.NegativeInfinity;

    internal Location15_MitaKind_Follow Follow
    {
        get
        {
            if (_follow != null && WorldRefs.Alive(_follow)) return _follow;
            _follow = null;
            if (Now - _followAt < 1f) return null;
            _followAt = Now;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<Location15_MitaKind_Follow>())
                    if (c != null && c.gameObject.scene.buildIndex == SceneKind.NineteenthLocationIndex) { _follow = c; break; }
            }
            catch { }
            return _follow;
        }
    }

    internal bool Following
    {
        get
        {
            var f = Follow;
            try { return f != null && f.isActiveAndEnabled && f.follow; } catch { return false; }
        }
    }

    internal string MitaClip() => ClipOf(MitaGo());

    internal static string ClipOf(GameObject go)
    {
        if (go == null) return null;
        try
        {
            var a = go.GetComponentInChildren<Animator>();
            if (a == null || !a.isActiveAndEnabled) return null;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            return ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
        }
        catch { return null; }
    }

    private string MitaActivity()
    {
        var b = MitaGo();
        if (b == null) return null;
        string clip = MitaClip() ?? string.Empty;
        switch (Cur)
        {
            case Stage.Cage: return S("a.cage");
            case Stage.Bedroom:
            case Stage.Core:
                if (clip.Contains("Sit")) return Cur == Stage.Core ? S("a.sit") : S("a.sit_bed");
                if (Following) return S("a.follow");
                return S("a.stand");
            case Stage.Day:
                return clip.Contains("Sit") || clip.Contains("Tea") || clip.Contains("Drink") ? S("a.kitchen") : S("a.stand");
        }
        return null;
    }

    private string MitaLook() => Cur is Stage.Murder or Stage.Day or Stage.Exit ? (_faceDone ? null : S("d.mita_day")) : S("d.mita");

    public IReadOnlyList<CharacterDef> Characters => _chars;

    public string SpeakerLabel(int theme) => null;

    private float _asideUntil = -1f, _asideCheckAt = -1f;
    private bool _asideScoped;
    private Vector3 _asideFrom;

    public bool AskStepAside(string who, Vector3 at)
    {
        float dist = Flat(WorldRefs.FeetOrZero, at);
        if (dist > 0.9f) { ModLog.Line("L17", FormattableString.Invariant($"{who} na drodze marszu {dist:F2} m od gracza: za daleko, żeby gra ją odsunęła (do 0,9 m); bez prośby")); return false; }
        if (Cur >= Stage.Day) return false;
        var f = Follow;
        if (f == null) return false;
        try
        {
            if (!_asideScoped) _asideScoped = HandInputBridge.Scope(typeof(Location15_MitaKind_Follow).GetMethod(nameof(Location15_MitaKind_Follow.FixedUpdate)), "postać idąca za graczem w scenie 17 (metoda fizyki)");
            try { Look.AimAt(at + Vector3.up * 1.2f); } catch { }
            HandInputBridge.EnsureInput();
            HandInputBridge.AxisName = "Vertical";
            HandInputBridge.AxisValue = 1f;
            _asideUntil = Now + 0.5f;
            _asideCheckAt = Now + 1.0f;
            try { var b = MitaGo(); _asideFrom = b != null ? b.transform.position : at; } catch { _asideFrom = at; }
            ModLog.Line("L17", FormattableString.Invariant($"{who} na drodze marszu {dist:F2} m od gracza: wzrok na postać i oś ruchu w przód w zakresie metody gry przez 0,5 s"));
            return true;
        }
        catch (Exception ex) { ModLog.Call("Location15_MitaKind_Follow (zejście z drogi)", ex); return false; }
    }

    private void AsideTick()
    {
        if (_asideCheckAt > 0f && Now >= _asideCheckAt)
        {
            _asideCheckAt = -1f;
            float moved = -1f;
            try { var b = MitaGo(); if (b != null) moved = Flat(b.transform.position, _asideFrom); } catch { }
            ModLog.Line("L17", FormattableString.Invariant($"odsunięcie postaci: po 1 s przesunięta o {moved:F2} m ({(moved >= 0.3f ? "zeszła z drogi" : "nie ruszyła")})"));
        }
        if (_asideUntil < 0f || Now < _asideUntil) return;
        _asideUntil = -1f;
        if (HandInputBridge.AxisName == "Vertical")
        {
            HandInputBridge.AxisName = null;
            HandInputBridge.ReleaseInput();
        }
    }

    public string RoomOf(Vector3 p)
    {
        if (p.y < -2.4f && p.x >= 9.4f && p.x < 11.85f && p.z >= -11.4f && p.z <= -9.0f) return RoomCage;
        if (p.x >= 10.0f && p.x <= 12.6f && p.z >= -15.3f && p.z <= -7.0f && p.y > -2.7f && p.y < 1.8f)
            return p.y > -0.35f && p.z > -9.4f ? "sypialnia" : "schody";
        if (p.x >= 9.6f && p.x <= 22.4f && p.z >= -20.8f && p.z <= -9.0f && p.y <= -1.0f) return "dol";
        if (p.z > 4.95f && p.x > -4f && p.x < 5f) return Cur == Stage.Exit ? "salon" : p.z < 8.2f ? RoomVest : RoomCore;
        return HouseNormal.RoomOfHouse(p);
    }

    public RoomInfo Room(string key) => key switch
    {
        RoomCage => CageInfo,
        RoomVest => VestInfo,
        RoomCore => CoreInfo,
        "dol" => new RoomInfo { Key = key, Nominative = Location6Strings.Get("room.dol"), Genitive = Location6Strings.Get("room.dol.gen"), Instrumental = Location6Strings.Get("room.dol.ins") },
        "schody" => new RoomInfo { Key = key, Nominative = Location6Strings.Get("room.schody"), Genitive = Location6Strings.Get("room.schody.gen"), Instrumental = Location6Strings.Get("room.schody.ins") },
        _ => HouseCommon.Room(key),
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

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.EndsWith("FlashMita", StringComparison.Ordinal)) return S("oi.flash");
            if (p.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("oi.cartridge");
            if (p.Contains("/Basement/") && p.EndsWith("/InteractivePC", StringComparison.Ordinal)) return S("oi.pc");
            if (p.EndsWith("/InteractivePC", StringComparison.Ordinal))
                return p.Contains("Quest 5") ? S("oi.pc") : S("oi.console");
            if (p.Contains("Interactive DoorI JustOpenDoor")) return S("oi.front");
            if (p.EndsWith("/Interactive", StringComparison.Ordinal) && p.Contains("/AnimationPlayer ")) return S("oi.lever");
            int b = p.IndexOf("SafeDoorButton", StringComparison.Ordinal);
            if (b >= 0)
            {
                string rest = p.Substring(b + "SafeDoorButton".Length).Trim();
                if (rest.StartsWith("Back", StringComparison.Ordinal)) return Location6Strings.Get("oi.safe_back");
                string digit = new string(rest.TakeWhile(char.IsDigit).ToArray());
                if (digit.Length > 0) return Location6Strings.F("oi.safe_btn", digit);
            }
            if (p.EndsWith("SafeDoorHandle", StringComparison.Ordinal)) return Location6Strings.Get("oi.safe_handle");
            if (p.Contains("/Safe/") && p.EndsWith("/Console", StringComparison.Ordinal)) return Location6Strings.Get("oi.safe_console");
            if (p.Contains("WardrobeDoor")) return S("oi.wardrobe");
        }
        return null;
    }

    public string DescribeExtra(Target t)
    {
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        if (t.Path.EndsWith("FlashMita", StringComparison.Ordinal)) return S("d.flash");
        if (t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("d.cartridge");
        if (t.Path.Contains("Interactive DoorI JustOpenDoor")) return S("d.front");
        if (t.Path.EndsWith("/InteractivePC", StringComparison.Ordinal)) return t.Path.Contains("Quest 5") ? S("d.pc") : S("d.console");
        if (t.Path.EndsWith("/Interactive", StringComparison.Ordinal) && t.Path.Contains("/AnimationPlayer ")) return S("d.lever");
        return null;
    }

    public string ItemName(string itemObjectName)
    {
        if (itemObjectName != null && itemObjectName.Contains("Paper")) return S("item.paper");
        return itemObjectName;
    }

    public string Plural(string itemName, int n) => null;

    public string HandItemName(string objectName)
    {
        if (objectName == null) return null;
        if (objectName.Contains("Paper")) return S("item.paper");
        if (objectName.Contains("Ring")) return S("item.ring");
        return null;
    }

    public void AddTargets(List<Target> list)
    {
        Location6Keypad.AddTargets(list);
        var body = MitaGo();
        if (body == null) return;
        Vector3 feet;
        try { feet = body.transform.position; } catch { return; }
        list.Add(new Target
        {
            Key = CharacterSight.KeyOf(_mita),
            Group = TargetGroup.Characters,
            Kind = TargetKind.Character,
            Name = _mita.Name,
            Go = body,
            Pos = () => { try { return body.transform.position + Vector3.up * 1.0f; } catch { return feet; } },
            Room = RoomOf(feet),
            Describe = () =>
            {
                string a = MitaActivity(), look = MitaLook();
                if (string.IsNullOrEmpty(a)) return look;
                return look == null ? WalkNav.Capital(a) + "." : WalkNav.Capital(a) + ". " + look;
            },
            Path = _mita.Key,
        });
    }

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        if (t.Path.Contains("/Safe/")) return SmallThings.Near(t, 1.6f);
        if (t.Path.EndsWith("FlashMita", StringComparison.Ordinal) || t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return SmallThings.SeenOnce(t, 4f, "mała rzecz");
        return true;
    }

    public float? ReachFor(Target t)
    {
        if (t?.Path == null) return null;
        if (t.Path.EndsWith("/InteractivePC", StringComparison.Ordinal) || t.Path.Contains("Interactive DoorI JustOpenDoor")) return 1.6f;
        if (t.Path.EndsWith("/Interactive", StringComparison.Ordinal) && t.Path.Contains("/AnimationPlayer ")) return 1.7f;
        return null;
    }

    public void CollectWorldTexts(List<WorldText> list)
    {
        Location6Keypad.CollectWorldText(list);
    }

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;
    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();
    public int CoverageCut() => 0;
    public IReadOnlyList<FurnitureDef> Furniture => _furniture;
    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => _roots;
    public GameObject FindObject(string path) => Go(path);

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => Console.Active || ScreenId.Active || LyingAfterThrow;

    public bool SuppressReaction(out string reason)
    {
        reason = null;
        if (Console.Active) { reason = "konsola"; return true; }
        if (ScreenId.Active) { reason = "ekrany z numerami"; return true; }
        if (Location6Keypad.SuppressReaction(out reason)) return true;
        return false;
    }

    public string F1Lead() => Location6Keypad.F1Lead();

    public bool QuietModeSentences => Console.Active || ScreenId.Active || Cur == Stage.Exit || KeyMomentBusy || (Cur == Stage.Murder && _openAt > 0f && Now - _openAt < 3f);

    public string PauseExitNote => Cur >= Stage.Day || _resumed
        || (SaveNotice.LastSilentScene == SceneKind.NineteenthLocationIndex && SaveNotice.SilentAt >= SceneKind.LocationSince)
        ? S("pause.part2") : S("pause.part1");

    public string SilentSaveText => S("silent");

    public bool SilentSaveDeferred => Cur < Stage.Day;
}

internal static class Location15ExtraFurniture
{
    internal const string Table = "furn.location15";

    private const string Basement = Location15Profile.Basement;

    internal static FurnitureDef[] Build()
    {
        var wardrobe = Copy(Location4Furniture.All, "sypialnia.szafa");
        wardrobe.Path = Location5.Location5Furniture.WardrobeMoved;
        wardrobe.Describe = "Wysoka, dwudrzwiowa, w rogu przy oknie. Na jej boku wisi szkolny mundurek, a w środku jest przejście na schody do piwnicy.";
        var boxes = Copy(Location6Furniture.All, "dol.kartony");
        boxes.Path = Basement + "CardboardBox2 Rep";
        boxes.Parts = new[] { "CardboardBox2 2 Rep", "CardboardBox2 3 Rep", "CardboardBox2 4 Rep", "CardboardBox2 6 Rep", "CardboardBox1 3 Rep", "CardboardBox3 6 Rep" }
            .Select(p => Basement + p).ToArray();
        var cage = Copy(Location6Furniture.All, "dol.klatka");
        cage.Parts = cage.Parts.Append(Basement + "CardboardBox1 7").ToArray();
        return new[]
        {
            new FurnitureDef { Id = "dol17.monitory", Room = "dol", Path = Basement + "Monitors", Name = "Ściana monitorów", Short = "ściana monitorów", Describe = "Metalowy regał zastawiony monitorami; pośrodku duży komputer z klawiaturą, przed nim czerwony stołek." }.Texts(Table),
            new FurnitureDef { Id = "dol17.biurko", Room = "dol", Path = Basement + "DetectiveDesk", Name = "Tablica", Short = "tablica", Describe = "Pusta, niebieska, w metalowej ramie. Stoi na siedzisku, oparta o regał przy schodach." }.Texts(Table),
            new FurnitureDef { Id = "dol17.stol", Room = "dol", Path = Basement + "Table MehMita", Name = "Stół z akumulatorami", Short = "stół", Describe = "Zastawiony sprzętem: mały monitor, klawiatura, szklany walec z cewką. Pod spodem akumulatory ze świecącymi lampkami; grube kable biegną do okrągłej czerwonej obręczy na podłodze.", YieldTo = new[] { "Cartridge Console" } }.Texts(Table),
            wardrobe.Texts(Table),
            boxes.Texts(Table),
            cage.Texts(Table),
        };
    }

    private static FurnitureDef Copy(IReadOnlyList<FurnitureDef> from, string id)
    {
        var d = from.First(f => f.Id == id);
        return new FurnitureDef
        {
            Id = d.Id, Room = d.Room, Path = d.Path, Parts = d.Parts, Name = d.Name, Short = d.Short, Describe = d.Describe,
            NameRef = d.NameRef, ShortRef = d.ShortRef, DescribeRef = d.DescribeRef,
            Min = d.Min, Max = d.Max, YieldTo = d.YieldTo, NeedsSight = d.NeedsSight,
        };
    }
}
#endif
