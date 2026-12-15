#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location13;

internal sealed partial class Location13Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.SeventeenthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new(SceneKind.SeventeenthLocationIndex);
    internal readonly SceneObjects O16 = new(SceneKind.EighteenthLocationIndex);
    internal readonly Location13Console Console;
    private readonly Gameplay.IMinigame[] _minigames;
    private readonly CharacterDef _mita;
    private readonly List<CharacterDef> _chars;

    internal static string S(string key) => Location13Strings.Get(key);
    internal static string F(string key, params object[] a) => Location13Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    internal static Location13Profile Inst { get; private set; }

    internal const string Q1 = "Quest/Quest 1", Q2 = "Quest/Quest 2", QC = "Quest/Quest Console Core";
    internal const string EnterEnd = "Quest/Continue/TriggerEnd", HitDoor = "Quest/Continue/HitDoor";
    internal const string RingPanel = "Quest/Continue/AnimationRing NextVersion/AnimationRing/Canvas/Panel/";
    internal const string Talk1 = Q1 + "/Quests/InteractiveMita", Talk2 = Q2 + "/Quests/InteractiveMita";
    internal const string CoreEnter = Q1 + "/TriggerEnter", CoreActivation = Q1 + "/TriggerCoreActivation";
    internal const string IndexNear = Q2 + "/Trigger DIalogue Index/TriggerNear";
    internal const string Pc = QC + "/InteractivePC", PcAnim = QC + "/AnimationPlayer PlayPC", ConsoleGame = QC + "/ConsoleCore Game";
    internal const string SleepCut = Q2 + "/CutScenePlayerSleep";
    internal const string Sofa = "World/CoreRoom/CornerSofa", DoorCage = "World/CoreRoom/RoomDoorCage";
    internal const string Entry = "World/CoreRoom/Core/TriggerEntry";
    internal const string CoreBody = "World/CoreRoom/Core/CoreCraneBase/CoreCrane/Core/Mita Core/Mita Core";
    internal const string Cartridge = "World/Cartridge/Cartridge Console";
    internal const string MitaRoot = "Acts/Mita Future", BlockCore = "Acts/TriggerBlock", BlockDoor = "Acts/BlockDoor";
    internal const string Door16 = "World/Tamagotchi/HouseGameNormal Tamagotchi/HouseGame Tamagotchi/House/DoorPhysic Bedroom-Toilet";

    internal const string RoomMain = "pokoj15", RoomCorr = "korytarz15";
    private static readonly RoomInfo MainInfo = Location13Strings.Room("room.pokoj", RoomMain), CorrInfo = Location13Strings.Room("room.korytarz", RoomCorr);

    public Location13Profile()
    {
        Inst = this;
        Console = new Location13Console(this);
        _minigames = new Gameplay.IMinigame[] { Console };
        _mita = new CharacterDef
        {
            Key = "mita15",
            NameOf = () => S("t.mita"),
            Present = () => MitaGo() != null,
            Feet = () => { var b = MitaGo(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
            Body = MitaGo,
            Activity = MitaActivity,
            NoTalkOf = () => S("a.no_talk"),
        };
        _chars = new List<CharacterDef> { _mita };
    }

    public void Reset()
    {
        O.Reset();
        O16.Reset();
        _mp = null; _mpAt = float.NegativeInfinity;
        _talkThing = null;
        _foreignSet = false;
        _walkSince = -1f;
        _sleepSeen = _sleepDone = false;
        _drawingSeen = false;
        _drawing = null;
        _vis.Clear();
        _visAt = -1f;
        Console.Reset();
        _enterAt = _coreAt = _coreInSince = _exitAt = _wakeAt = -1f;
        _activationSeen = _entryCrossed = _consoleOn = false;
        _clip = null;
        _ringWas = _ringNow = null;
        SmallFigureCreated = false;
        EnsureSmallFigurePatch();
        if (PathPlanner.IgnoreForeignScenes) PathPlanner.IgnoreForeignScenes = false;
        try { var n = UiText.Collapse(GlobalLanguage.GetString("Names", 0)); if (n.Length > 0 && !UiText.IsMissingTranslation(n)) _mita.Name = n; } catch { }
    }

    internal static bool SmallFigureCreated { get; private set; }

    private static bool _smallPatched;

    private static void EnsureSmallFigurePatch()
    {
        if (_smallPatched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) return;
        _smallPatched = true;
        try
        {
            var m = typeof(Il2Cpp.Location13).GetMethod(Scene13Names.SmallFigureMethod);
            h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(Location13Profile).GetMethod(nameof(SmallFigurePost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            ModLog.Line("L13", "łatka na metodę tworzącą małą postać: weszła");
        }
        catch (Exception ex) { ModLog.Line("L13", $"łatka na metodę tworzącą małą postać NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void SmallFigurePost()
    {
        try { if (SceneKind.IsSeventeenthLocation) { SmallFigureCreated = true; ModLog.Line("L13-BEAT", "gra tworzy małą postać"); } } catch { }
    }

    private MitaPerson _mp;
    private float _mpAt = float.NegativeInfinity;

    internal MitaPerson Mita
    {
        get
        {
            if (_mp != null && WorldRefs.Alive(_mp)) return _mp;
            _mp = null;
            if (Now - _mpAt < 1f) return null;
            _mpAt = Now;
            try { _mp = O.Go(MitaRoot)?.GetComponent<MitaPerson>(); } catch { }
            return _mp;
        }
    }

    internal GameObject MitaGo()
    {
        var mp = Mita;
        if (mp == null) return null;
        try
        {
            var go = mp.animMita != null ? mp.animMita.gameObject : mp.gameObject;
            return go != null && go.activeInHierarchy ? go : null;
        }
        catch { return null; }
    }

    private string MitaActivity()
    {
        var b = MitaGo();
        if (b == null) return null;
        string clip = null;
        try { var ci = Mita?.animMita?.GetCurrentAnimatorClipInfo(0); clip = ci != null && ci.Length > 0 ? ci[0].clip?.name : null; } catch { }
        if (clip != null && clip.Contains("Wall")) return S("a.mita_wall");
        return null;
    }

    public IReadOnlyList<CharacterDef> Characters => _chars;

    public string SpeakerLabel(int theme) => theme == 2 ? _mita.Name : null;

    private Target _talkThing;

    internal bool TalkUsable => _talkThing != null && _talkThing.Usable;

    public Target CharacterUse(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(_mita)) return null;
        return _talkThing != null && _talkThing.Usable ? _talkThing : null;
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

    internal bool Usable(string rel) => UsableGo(O.Go(rel));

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

    private bool _sleepSeen, _sleepDone;

    internal GameObject Door16Go()
    {
        var go = O16.Go(Door16);
        return UsableGo(go) ? go : null;
    }

    public string RoomOf(Vector3 p) => p.z < -74.75f ? RoomCorr : RoomMain;

    public RoomInfo Room(string key) => key == RoomCorr ? CorrInfo : key == RoomMain ? MainInfo : null;

    public IReadOnlyList<DoorDef> Doors => Array.Empty<DoorDef>();

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public bool MultiLevelFloors => true;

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
            if (c.GetComponent<Trigger_MouseEvent>() != null || c.GetComponent<ObjectInteractive>() != null || c.GetComponent<Trigger_Event>() != null) return true;
            var go = c.gameObject;
            return IsThis(O.Go(BlockCore), go) || IsThis(O.Go(BlockDoor), go);
        }
        catch { return false; }
    }

    private static bool IsThis(GameObject known, GameObject go) => known != null && known.Pointer == go.Pointer;

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.EndsWith("/Quests/InteractiveMita", StringComparison.Ordinal)) return S("oi.talk");
            if (p.EndsWith("/InteractivePC", StringComparison.Ordinal)) return S("oi.pc");
            if (p.EndsWith("/CornerSofa", StringComparison.Ordinal)) return S("oi.sofa");
            if (p.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("oi.cartridge");
        }
        return null;
    }

    public string DescribeExtra(Target t)
    {
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        if (t.Path.EndsWith("/InteractivePC", StringComparison.Ordinal)) return S("d.pc");
        if (t.Path.EndsWith("/CornerSofa", StringComparison.Ordinal)) return S("d.sofa");
        if (t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("d.cartridge");
        return null;
    }

    public string ItemName(string itemObjectName) => itemObjectName;
    public string Plural(string itemName, int n) => null;
    public string HandItemName(string objectName) => null;

    public void AddTargets(List<Target> list)
    {
        _talkThing = null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            if (t.Kind != TargetKind.Interactive || t.Path == null) continue;
            if (t.Path.EndsWith("/Quests/InteractiveMita", StringComparison.Ordinal)) { _talkThing = t; list.RemoveAt(i); }
        }
        AddMita(list);
        AddDrawing(list);
        AddDoor16(list);
    }

    private void AddMita(List<Target> list)
    {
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
                var parts = new List<string>();
                string a = MitaActivity();
                if (!string.IsNullOrEmpty(a)) parts.Add(WalkNav.Capital(a) + ".");
                parts.Add(S("d.mita"));
                if (_talkThing != null && _talkThing.Usable) parts.Add(S("d.talk_icon"));
                return string.Join(" ", parts);
            },
            Path = "mita15",
        });
    }

    private GameObject _drawing;
    private bool _drawingSeen;

    private void AddDrawing(List<Target> list)
    {
        if (!_drawingSeen) return;
        var go = Drawing();
        if (go == null) return;
        Vector3 at;
        try { at = go.transform.position; } catch { return; }
        list.Add(new Target
        {
            Key = "l13:drawing",
            Group = TargetGroup.Things,
            Kind = TargetKind.State,
            Name = S("t.drawing"),
            Go = go,
            Pos = () => at,
            Room = RoomMain,
            Describe = () => S("d.drawing"),
            Path = "(rysunek)",
        });
    }

    internal GameObject Drawing()
    {
        if (_drawing != null && WorldRefs.Alive(_drawing)) return _drawing;
        _drawing = null;
        try
        {
            var r = O.Go("World/CoreRoom");
            var t = r != null ? Location19.Location19Profile.FindDeep(r.transform, "DevaHint") : null;
            _drawing = t != null ? t.gameObject : null;
        }
        catch { }
        return _drawing;
    }

    private void AddDoor16(List<Target> list)
    {
        var go = Door16Go();
        if (go == null) return;
        ObjectInteractive oi = null;
        Collider col = null;
        Vector3 at;
        try { oi = go.GetComponent<ObjectInteractive>(); col = go.GetComponentInChildren<Collider>(); at = go.transform.position + Vector3.up * 1.1f; } catch { return; }
        list.Add(new Target
        {
            Key = "l13:door16",
            Group = TargetGroup.Passages,
            Kind = TargetKind.Interactive,
            Name = S("oi.door16"),
            Go = go,
            Oi = oi,
            Col = col,
            Pos = () => at,
            Room = RoomMain,
            Describe = () => S("d.door16"),
            Path = "(drzwi następnej sceny)",
        });
    }

    public float? ReachFor(Target t)
    {
        if (t?.Path == null) return null;
        if (t.Path.EndsWith("/InteractivePC", StringComparison.Ordinal) || t.Path.EndsWith("/CornerSofa", StringComparison.Ordinal) || t.Key == "l13:door16") return 1.6f;
        return null;
    }

    public bool ThingVisible(Target t)
    {
        if (t?.Path != null && t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return SmallThings.SeenOnce(t, 3f, "mała rzecz");
        return true;
    }

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;
    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();
    public void CollectWorldTexts(List<WorldText> list) { }
    public int CoverageCut() => 0;
    public IReadOnlyList<FurnitureDef> Furniture => Location13Furniture.All;
    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Array.Empty<(string, string)>();
    public GameObject FindObject(string path) => O.Go(path);
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => Console.Active;
    public bool SuppressReaction(out string reason)
    {
        reason = null;
        if (Console.Active) { reason = "konsola"; return true; }
        return false;
    }
    public bool QuietModeSentences => Console.Active;
    public string PauseExitNote => S("pause.note");

    private bool _foreignSet;
    private float _walkSince = -1f;

    internal static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
}
#endif
