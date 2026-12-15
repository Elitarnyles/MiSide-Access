#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location3;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location12;

internal sealed partial class Location12Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.SixteenthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new(SceneKind.SixteenthLocationIndex);
    internal readonly Location12Chase Chase;
    internal readonly Location12Freeze Freeze;
    private readonly Gameplay.IMinigame[] _minigames;
    private readonly List<DoorDef> _doors;
    internal readonly DoorDef DBedCorr, DBedMain, DMainKitchen;
    private readonly IReadOnlyList<FurnitureDef> _furniture;
    private readonly CharacterDef _girl;
    private readonly List<CharacterDef> _chars;

    internal static string S(string key) => Location12Strings.Get(key);
    internal static string F(string key, params object[] a) => Location12Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    internal static Location12Profile Inst { get; private set; }

    internal static readonly HouseXform X = HouseXform.Scene14;

    internal const string H = "World/HouseGame Tamagotchi/House/";
    internal const string Q1 = "Quest/Quest 1", Q2 = "Quest/Quest 2", Q3 = "Quest/Quest 3";
    internal const string EnterCutscene = Q1 + "/Trigger EnterCutscene";
    internal const string HideAnim = Q1 + "/AnimationPlayer Hide";
    internal const string KitchenEffect = Q2 + "/TP/KitchenEffect";
    internal const string LookKitchen = KitchenEffect + "/Trigger RoomKitchen/Trigger Look";
    internal const string LookBedroom = KitchenEffect + "/Trigger RoomBedroom/Trigger Look";
    internal const string LookTp = Q2 + "/TP/LookTP";
    internal const string ExitKitchen = Q2 + "/Trigger ExitKitchen";
    internal const string LongNeck = Q2 + "/CreepyMita LongNeck";
    internal const string LongNeckHead = LongNeck + "/Armature/Head";
    internal const string Teddy = Q2 + "/TeddyBear Find";
    internal const string TeddyAnim = Q2 + "/AnimationPlayer FoundTaddy";
    internal const string GiveTeddy = Q3 + "/Interactive CreepyMita Teddy";
    internal const string GiveAnim = Q3 + "/AnimationPlayer GiveTeddy";
    internal const string TalkThing = Q3 + "/Quests/InteractiveMita";
    internal const string Icon = Q3 + "/Quests/Icon QuestMita";
    internal const string Run = Q3 + "/Run";
    internal const string Band1 = Run + "/Trigger First Teleport", Band2 = Run + "/Trigger Second Teleport", Band3 = Run + "/Trigger Again Last";
    internal const string StartKill = Q3 + "/TimeAniation StartKill";
    internal const string EndZone = "World/Corriror/Corridor/TriggerEnd";
    internal const string Corridor = "World/Corriror";
    internal const string ExitDoor = H + "DoorPhysic Exit";
    internal const string Flash = H + "Kitchen/FlashMita/FlashMita";
    internal const string Cartridge = H + "Bedroom/Cartridge/Cartridge Console";

    internal const string GirlRoot = "Acts/CreepyMita", GirlBody = "Acts/CreepyMita/CreepyMita";
    internal const string Knife = GirlBody + "/Armature/Hips/Spine/Chest/Left shoulder/Left arm/Left elbow/Left wrist/Left item/Knife";
    internal const string HideHead = "Acts/Hide HeadLong";
    internal const string Kick = "Acts/Spiders/Trigger Kick", EnterRun = "Acts/Spiders/Trigger EnterRun", Spiders = "Acts/Spiders";

    internal static readonly Vector3 ChairAt = new(-30.77f, 12f, -105.31f), GiveStand = new(-30.52f, 12f, -105.31f);
    internal static readonly Vector3 TeddyStand = new(-31.35f, 12f, -92.65f);

    internal const string RoomCorr = "korytarz14";
    private static readonly RoomInfo CorrInfo = Location12Strings.Room("room.korytarz", RoomCorr);

    public Location12Profile()
    {
        Inst = this;
        var d = HouseCommon.CreateDoors();
        DBedMain = X.Door(d.MainBedroom);
        DMainKitchen = X.Door(d.KitchenMain);
        DBedCorr = X.Door(d.BedroomToilet);
        DBedCorr.RoomA = RoomCorr;
        _doors = new List<DoorDef> { DBedCorr, DBedMain, DMainKitchen };
        _furniture = Location12Furniture.All;
        _girl = new CharacterDef
        {
            Key = "postac14",
            NameOf = () => S("t.girl"),
            Present = () => GirlGo() != null,
            Feet = () => { var b = GirlGo(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
            Body = GirlGo,
            Activity = GirlActivity,
            NoTalkOf = () => S("a.no_talk"),
        };
        _chars = new List<CharacterDef> { _girl };
        Chase = new Location12Chase(this);
        Freeze = new Location12Freeze(this);
        _minigames = new Gameplay.IMinigame[] { Chase, Freeze };
        Dialogue3DReader.LineShown += OnLine;
    }

    public void Reset()
    {
        O.Reset();
        _loc = null; _locAt = float.NegativeInfinity;
        _girlP = null; _girlAt = float.NegativeInfinity;
        _named = false;
        _girl.NameOf = () => S("t.girl");
        _talkThing = null; _giveThing = null;
        _foreignSet = false;
        _enteredAt = Now;
        Lines.Clear();
        BeatsReset();
        Chase.Reset();
        Freeze.Reset();
        if (PathPlanner.IgnoreForeignScenes) PathPlanner.IgnoreForeignScenes = false;
    }

    private Il2Cpp.Location12 _loc;
    private float _locAt = float.NegativeInfinity;

    internal Il2Cpp.Location12 Loc
    {
        get
        {
            if (_loc != null && WorldRefs.Alive(_loc)) return _loc;
            _loc = null;
            if (Now - _locAt < 1f) return null;
            _locAt = Now;
            try { var r = O.Root; if (r != null) _loc = r.GetComponent<Il2Cpp.Location12>(); } catch { }
            return _loc;
        }
    }

    private MitaPerson _girlP;
    private float _girlAt = float.NegativeInfinity;

    internal MitaPerson GirlPerson
    {
        get
        {
            if (_girlP != null && WorldRefs.Alive(_girlP)) return _girlP;
            _girlP = null;
            if (Now - _girlAt < 1f) return null;
            _girlAt = Now;
            try { _girlP = O.Go(GirlRoot)?.GetComponent<MitaPerson>(); } catch { }
            return _girlP;
        }
    }

    internal GameObject GirlGo()
    {
        var go = O.Go(GirlBody);
        try { return go != null && go.activeInHierarchy ? go : null; } catch { return null; }
    }

    internal Vector3? GirlPos()
    {
        var go = GirlGo();
        try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; }
    }

    internal string GirlClip()
    {
        try
        {
            var a = GirlPerson?.animMita;
            if (a == null || !a.isActiveAndEnabled) return null;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            return ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
        }
        catch { return null; }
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

    internal bool Active(string rel) => O.Active(rel);

    internal bool ActiveTop(string path)
    {
        var go = O.Go(path);
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    internal bool Usable(string rel)
    {
        var go = O.Go(rel);
        if (go == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            var oi = go.GetComponent<ObjectInteractive>();
            return oi != null && oi.active && oi.enabled;
        }
        catch { return false; }
    }

    internal static bool ZoneUsed(GameObject go)
    {
        try
        {
            var te = go?.GetComponent<Trigger_Event>();
            return te != null && te.enterTime;
        }
        catch { return false; }
    }

    public string RoomOf(Vector3 p)
    {
        if (p.y < 10f || p.y > 17f) return "salon";
        if (p.z > -91.12f) return RoomCorr;
        string r = X.RoomOfHouse(p);
        return r == "łazienka" ? RoomCorr : r;
    }

    public RoomInfo Room(string key) => key == RoomCorr ? CorrInfo : HouseCommon.Room(key);

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public string DoorRefusal(DoorDef door, bool locked)
    {
        if (door == DBedCorr && locked) return S("door.corridor_locked");
        return null;
    }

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
            if (p.EndsWith("/TeddyBear Find", StringComparison.Ordinal)) return S("oi.teddy");
            if (p.EndsWith("/DoorPhysic Exit", StringComparison.Ordinal)) return S("oi.exit_door");
            if (p.EndsWith("FlashMita", StringComparison.Ordinal)) return S("oi.flash");
            if (p.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("oi.cartridge");
            if (p.EndsWith("/Interactive CreepyMita Teddy", StringComparison.Ordinal)) return S("oi.give");
            if (p.EndsWith("/Quests/InteractiveMita", StringComparison.Ordinal)) return S("oi.talk");
        }
        return null;
    }

    public string DescribeExtra(Target t)
    {
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        if (t.Path.EndsWith("/TeddyBear Find", StringComparison.Ordinal)) return S("d.teddy");
        if (t.Path.EndsWith("/DoorPhysic Exit", StringComparison.Ordinal)) return S("d.exit_door");
        if (t.Path.EndsWith("FlashMita", StringComparison.Ordinal)) return S("d.flash");
        if (t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("d.cartridge");
        return null;
    }

    public string ItemName(string itemObjectName) => itemObjectName == "ItemTeddy" ? S("item.teddy") : itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string HandItemName(string objectName) => null;

    public IReadOnlyList<CharacterDef> Characters => _chars;
    internal CharacterDef GirlDef => _girl;

    internal const int GirlTheme = 6;

    internal const int NameLine = 27;

    private bool _named;

    internal string Label => S(_named ? "t.girl_named" : "t.girl");

    public string SpeakerLabel(int theme) => theme == GirlTheme ? Label : null;

    private bool _distortNoted, _distortPending;

    public string SpokenLine(int theme, string say, int index)
    {
        if (theme != GirlTheme || string.IsNullOrEmpty(say)) return null;
        string norm = GameRefs.LanguageIsPolish ? Destylize(say) : PlainFromFile(say, index);
        if (norm == null || norm == say) return null;
        if (!_distortNoted)
        {
            _distortNoted = _distortPending = true;
        }
        return norm;
    }

    private static string PlainFromFile(string say, int index)
    {
        string s = Dialogue3DReader.FileLine(index);
        return s != null && Collapse(s).Equals(Collapse(say), StringComparison.OrdinalIgnoreCase) ? s : null;
    }

    internal static string Destylize(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        bool shout = true, anyLetter = false;
        foreach (char ch in s) { if (!char.IsLetter(ch)) continue; anyLetter = true; if (!char.IsUpper(ch)) { shout = false; break; } }
        if (!anyLetter) return s;
        var sb = new System.Text.StringBuilder(s.Length);
        int i = 0;
        while (i < s.Length)
        {
            if (!char.IsLetter(s[i])) { sb.Append(s[i]); i++; continue; }
            int j = i;
            while (j < s.Length && char.IsLetter(s[j])) j++;
            sb.Append(DestylizeWord(s.Substring(i, j - i), shout));
            i = j;
        }
        return sb.ToString();
    }

    private static readonly string[] LegitDoubles = { "inny", "inna", "inne", "innej", "innego", "innym", "innych", "innymi", "lekko", "oddaj", "oddam", "oddać", "oddał", "oddała" };

    private static string Collapse(string w)
    {
        var c = new System.Text.StringBuilder(w.Length);
        for (int k = 0; k < w.Length; k++)
        {
            if (k > 0 && char.ToLowerInvariant(w[k]) == char.ToLowerInvariant(w[k - 1])) continue;
            c.Append(w[k]);
        }
        return c.ToString();
    }

    private static string DestylizeWord(string w, bool shout)
    {
        if (w.Length < 2) return w;
        int firstRunEnd = 0;
        while (firstRunEnd + 1 < w.Length && char.ToLowerInvariant(w[firstRunEnd + 1]) == char.ToLowerInvariant(w[0])) firstRunEnd++;
        string r = Collapse(w);
        string low = r.ToLowerInvariant();
        foreach (var legit in LegitDoubles) if (Collapse(legit) == low) { r = legit; break; }
        if (shout) return r.ToUpperInvariant();
        char first = char.IsUpper(w[firstRunEnd]) ? char.ToUpperInvariant(r[0]) : char.ToLowerInvariant(r[0]);
        return first + r.Substring(1).ToLowerInvariant();
    }

    internal readonly HashSet<int> Lines = new();

    private void OnLine(int scene, int index, int theme, bool background)
    {
        if (scene != BuildIndex) return;
        Lines.Add(index);
        if (index == NameLine && !_named)
        {
            _named = true;
            _girl.NameOf = () => S("t.girl_named");
            ModLog.Line("DLG3D-LABEL", "postać sceny 14 ma od teraz etykietę z imieniem, które sama podała (kwestia [27])");
            Targets.MarkDirty("imię postaci");
        }
        if (index == 10 || index == 16 || index == 68) ModLog.Line("L12-LINE", $"wiersz [{index}]");
    }

    private string GirlActivity()
    {
        if (GirlGo() == null) return null;
        if (Chase.Hunting) return S("a.chase");
        string clip = GirlClip() ?? string.Empty;
        if (ActiveQ3 && !Chase.Hunting && ActiveTop(Knife)) return S("a.chair_knife");
        if (ActiveQ3) return S("a.chair");
        if (InDoorway) return S("a.door");
        if (clip.Contains("Sit")) return S("a.sits_floor");
        return null;
    }

    private bool ActiveQ3 => Active(Q3);

    internal bool InDoorway
    {
        get
        {
            var p = GirlPos();
            if (!p.HasValue) return false;
            var v = p.Value;
            return (Flat(v, new Vector3(-27.63f, 12f, -107.42f)) < 0.4f) || (Flat(v, new Vector3(-27.63f, 12f, -98.17f)) < 0.4f);
        }
    }

    private string GirlDescribe()
    {
        var parts = new List<string>();
        string a = GirlActivity();
        if (!string.IsNullOrEmpty(a)) parts.Add(WalkNav.Capital(a) + ".");
        parts.Add(S("d.girl"));
        if (_giveThing != null && _giveThing.Usable) parts.Add(S("d.give"));
        else if (_talkThing != null && _talkThing.Usable && IconShown) parts.Add(S("d.talk_icon"));
        return string.Join(" ", parts);
    }

    private bool IconShown
    {
        get
        {
            try { var go = O.Go(Icon); return go != null && go.activeInHierarchy; } catch { return false; }
        }
    }

    private Target _talkThing, _giveThing;

    public Target CharacterUse(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(_girl)) return null;
        if (_giveThing != null && _giveThing.Usable) return _giveThing;
        if (_talkThing != null && _talkThing.Usable) return _talkThing;
        return null;
    }

    public Vector3? CharacterFront(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(_girl) || !ActiveQ3) return null;
        return Vector3.right;
    }

    public (float Min, float Max)? CharacterApproach(Target t) => t != null && t.Key == CharacterSight.KeyOf(_girl) && ActiveQ3 ? (0.6f, 0.9f) : null;

    public void AddTargets(List<Target> list)
    {
        _talkThing = null;
        _giveThing = null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            if (t.Kind != TargetKind.Interactive || t.Path == null) continue;
            if (t.Path.EndsWith("/Quests/InteractiveMita", StringComparison.Ordinal)) { _talkThing = t; list.RemoveAt(i); continue; }
            if (t.Path.EndsWith("/Interactive CreepyMita Teddy", StringComparison.Ordinal))
            {
                var g = t;
                g.OnUse = shift => Interact.Remote(new Target { Key = g.Key, Group = g.Group, Kind = g.Kind, Name = g.Name, Go = g.Go, Col = g.Col, Oi = g.Oi, Pos = g.Pos, Room = g.Room, Path = g.Path });
                _giveThing = g;
                list.RemoveAt(i);
                continue;
            }
        }
        AddGirl(list);
    }

    private void AddGirl(List<Target> list)
    {
        var body = GirlGo();
        if (body == null) return;
        Vector3 feet;
        try { feet = body.transform.position; } catch { return; }
        list.Add(new Target
        {
            Key = CharacterSight.KeyOf(_girl),
            Group = TargetGroup.Characters,
            Kind = TargetKind.Character,
            Name = _girl.Name,
            Go = body,
            Pos = () => { try { return body.transform.position + Vector3.up * 0.9f; } catch { return feet; } },
            Room = RoomOf(feet),
            Describe = GirlDescribe,
            Path = "postac14",
            OnRemote = LookTpArmed() != null ? LookAtDoorFigure : null,
        });
    }

    public float? ReachFor(Target t)
    {
        if (t?.Path == null) return null;
        if (t.Path.EndsWith("/TeddyBear Find", StringComparison.Ordinal) || t.Path.EndsWith("/Interactive CreepyMita Teddy", StringComparison.Ordinal)
            || t.Path.EndsWith("/Quests/InteractiveMita", StringComparison.Ordinal)) return 1.5f;
        return null;
    }

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        if (t.Path.EndsWith("FlashMita", StringComparison.Ordinal) || t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal))
            return SmallThings.SeenOnce(t, 3f, "mała rzecz");
        return true;
    }

    public IReadOnlyList<NoReturnPoint> NoReturnPoints => _noReturn ??= new[]
    {
        new NoReturnPoint { Id = "l12.nr_bed", Text = S("nr.chase_bed"), Covers = r => r == "sypialnia", Due = () => Cur == Stage.Give || Cur == Stage.Questions },
        new NoReturnPoint { Id = "l12.nr_kitchen", Text = S("nr.chase_kitchen"), Covers = r => r == "kuchnia", Due = () => Cur == Stage.Give || Cur == Stage.Questions },
    };

    private NoReturnPoint[] _noReturn;

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public void CollectWorldTexts(List<WorldText> list) { }

    public int CoverageCut() => 0;

    public IReadOnlyList<FurnitureDef> Furniture => _furniture;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => new List<(string, string)>
    {
        (H + "Bedroom", "sypialnia"), (H + "Main", "salon"), (H + "Kitchen", "kuchnia"),
    };

    public GameObject FindObject(string path) => O.Go(path);

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => Chase.OwnsHint(h);

    public bool SuppressReaction(out string reason)
    {
        reason = null;
        if (Chase.Active) { reason = "pościg"; return true; }
        if (Freeze.Active) { reason = "zamrożenie ruchu"; return true; }
        return false;
    }

    public bool QuietModeSentences => Chase.Active || Freeze.Active || HideRunning;

    public bool MuteRoomNames => Chase.Active && Chase.AutoOn;

    private float _enteredAt = -1f;

    public string PauseExitNote => S("pause.restart");

    private bool _foreignSet;

    internal static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    internal static void Say(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Speech.SayVerbatim(text, "walk-nav");
    }
}
#endif
