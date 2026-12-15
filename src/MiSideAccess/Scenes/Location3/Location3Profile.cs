using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location2;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.Scenes.Location3;

internal sealed class Location3Profile : ISceneProfile
{
    private const int CutAt = 0;

    public int BuildIndex => SceneKind.ThirdLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    private readonly List<DoorDef> _doors;
    private readonly List<IPuzzle> _puzzles;
    private readonly List<CharacterDef> _characters;
    private readonly Location3Beats _beats;
    internal readonly CutPuzzle Cut;
    internal readonly VentPuzzle Vent;
    internal readonly LedWalk Led;

    internal readonly DoorDef DoorMainBedroom, DoorBedroomToilet, DoorKitchenMain;

    internal const string Q1 = "Quests/Quest 1 Start";
    internal const string Q2 = "Quests/Quest 2 Walking";
    internal const string Q3 = "Quests/Quest 3 Kitchen";
    internal const string Q4 = "Quests/Quest 4 Toilet";
    internal const string Q5 = "Quests/Quest 5 Kitchen";
    internal const string Q6 = "Quests/Quest 6 PlayerFall";
    internal const string Q7 = "Quests/Quest 7 BlackRoom";
    internal const string Mita = "Acts/Mita";
    internal const string MitaBody = "Acts/Mita/MitaPerson Mita";
    internal const string MitaTalk = Q2 + "/DialogueQuest Mita/InteractiveMita";
    internal const string MitaIcon = Q2 + "/DialogueQuest Mita/Icon Dialogue";
    internal const string MitaStand = "Acts/Act Addon/Mita Stand";
    internal const string Addon = "Acts/Act Addon";
    internal const string Cooking = "Acts/Act Cooking/Cooking";
    internal const string CutCarrot = Cooking + "/CutCarrot";
    internal const string LookCarrot = Q3 + "/Time StartShowCarrot/LookCarrot";
    internal const string KitchenLook = Q3 + "/Trigger MitaEnterKitchen/TriggerLook";
    internal const string SideMita = Q1 + "/TriggerSideMita";
    internal const string WalkToToilet = Q6 + "/WalkToToilet";
    internal const string FrontDoor = HouseCommon.H + "DoorExit";
    internal const string ScreenText = HouseCommon.Bedroom + "/InterfaceScreen/Canvas/LocationStart/Text Quest";
    internal const string MonitorScreen = HouseCommon.Table + "/PortativeMonitor/Screen";
    internal const string TvCanvas = "Acts/Act Addon/Animations/Television/Channels/Channel 3/Canvas";

    private Target _mitaTalk;

    public Location3Profile()
    {
        var d = HouseCommon.CreateDoors();
        DoorMainBedroom = d.MainBedroom;
        DoorBedroomToilet = d.BedroomToilet;
        DoorKitchenMain = d.KitchenMain;
        _doors = new List<DoorDef> { DoorMainBedroom, DoorBedroomToilet, DoorKitchenMain };
        Cut = new CutPuzzle(this);
        Vent = new VentPuzzle(this);
        Led = new LedWalk(this);
        _puzzles = new List<IPuzzle> { Cut, Vent };
        _characters = new List<CharacterDef>
        {
            new CharacterDef
            {
                Key = "mita",
                NameOf = () => S("t.mita"),
                Present = () => O.Active(MitaBody),
                Feet = () =>
                {
                    var go = O.Go(MitaBody);
                    try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; }
                },
                Body = () => O.Go(MitaBody),
                Activity = MitaActivity,
                NoTalkOf = () => S("a.no_talk"),
                Face = MitaFace,
            },
        };
        _beats = new Location3Beats(this);
    }

    private static string S(string key) => Location3Strings.Get(key);

    public void Reset()
    {
        O.Reset();
        _mitaTalk = null;
        _faceDiag = false;
        _faceDiag2 = false;
        _faceOffReads = 0;
        _mitaPerson = null;
        Cut.Reset();
        Vent.Reset();
        Led.Reset();
        _beats.Reset();
    }

    internal bool Active(string rel) => O.Active(rel);
    internal bool Exists(string rel) => O.Exists(rel);
    internal GameObject Go(string rel) => O.Go(rel);

    internal bool Dark => O.Active(Q7) || (O.Exists("House") && !O.ActiveSelf("House"));

    public string RoomOf(Vector3 p) => Dark ? "ciemnosc" : HouseCommon.RoomOfHouse(p);

    public RoomInfo Room(string key)
    {
        if (key == "ciemnosc") return HouseCommon.Forms(key, S("room.ciemnosc"));
        return HouseCommon.Room(key);
    }

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public string WhereOverride(string room) => room == "ciemnosc" ? S("where.dark") : null;

    public string F1Override() => Dark ? S("f1.dark") : null;

    private static readonly string[] InteractiveKeys =
    {
        "Interactive Electro", "Interactive Television", "Interactive Books", "Interactive OldTV", "Interactive HandlerExit",
        "Interactive Mirror", "Interactive Umbr", "Interactive Ring", "Interactive Smartphone", "Interactive Glasses",
        "Interactive Scanner", "Interactive PC", "Interactive PortativeMonitor", "Interactive AddCloth", "Interactive Anita",
        "Kitchen CutBoard", "Scissors Item", "Bathroom Vents/VentsCap", "Kitchen Chair 4",
    };

    public string InteractiveName(string colliderPath, string componentPath)
    {
        if (colliderPath.Contains("InteractiveMita") || componentPath.Contains("InteractiveMita")) return S("oi.InteractiveMita");
        foreach (var k in InteractiveKeys)
            if (colliderPath.EndsWith(k, StringComparison.Ordinal)) return S("oi." + k);
        return null;
    }

    public string ItemName(string itemObjectName) => Location3Strings.Get("item." + itemObjectName) ?? itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string Untranslated(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (!Localization.Lang.UntranslatedAllowed) return null;
        string k = text.Trim().TrimEnd('.', '!');
        return Location3Strings.Get("untr." + k);
    }

    public IReadOnlyList<CharacterDef> Characters => _characters;

    internal CharacterDef MitaDef => _characters[0];

    internal bool MitaTalkable
    {
        get
        {
            var go = O.Go(MitaTalk);
            if (go == null) return false;
            try
            {
                if (!go.activeInHierarchy) return false;
                var oi = go.GetComponent<ObjectInteractive>();
                return oi != null && oi.enabled && oi.active;
            }
            catch { return false; }
        }
    }

    private string MitaActivity()
    {
        if (!O.Active(MitaBody)) return null;
        if (O.Active(Q6))
        {
            if (O.Active(WalkToToilet)) return S("a.leads");
            return Led.Finished ? S("a.mirror") : S("a.kneels");
        }
        if (O.Active(Q5))
        {
            if (_beats.ShowingMeet) return S("a.show_meet");
            if (_beats.Smiled) return S("a.smiles");
            if (_beats.SauceDone) return S("a.eating");
            return S("a.at_table");
        }
        if (O.Active(Q4)) return S("a.cooking");
        if (O.Active(Q3))
        {
            if (O.Exists(KitchenLook)) return S("a.kitchen_door");
            if (O.Active(LookCarrot)) return S("a.shows_carrot");
            return S("a.cooking");
        }
        if (O.Active(Q2)) return O.Exists(MitaStand) ? S("a.sits_pc") : S("a.follows");
        if (O.Active(Q1))
        {
            if (O.Active(Q1 + "/Times/Time GoToSit")) return S("a.walks_to_desk");
            if (O.Active(Q1 + "/Times/Time MitaRotateToMeh")) return S("a.points_device");
            if (O.Exists(SideMita)) return S("a.looks_at_you");
            return S("a.talks");
        }
        return null;
    }

    private string MitaDescribe()
    {
        var parts = new List<string>();
        string a = MitaActivity();
        if (!string.IsNullOrEmpty(a)) parts.Add(WalkNav.Capital(a) + ".");
        string face = FaceWatcher.NowText(MitaDef);
        if (!string.IsNullOrEmpty(face)) parts.Add(face);
        if (MitaTalkable && O.Active(MitaIcon)) parts.Add(S("d.question_icon"));
        return string.Join(" ", parts);
    }

    private int? MitaFace()
    {
        var mp = O.Comp<MitaPerson>(Mita);
        if (mp == null)
        {
            try { if (_mitaPerson != null && WorldRefs.Alive(_mitaPerson)) mp = _mitaPerson; } catch { }
            if (mp == null) { try { mp = O.Go(MitaBody)?.transform.parent?.GetComponent<MitaPerson>(); } catch { } }
            if (mp == null) { try { mp = UnityEngine.Object.FindObjectOfType<MitaPerson>(); } catch { } }
            _mitaPerson = mp;
        }
        if (mp == null) { FaceDiag("brak MitaPerson na " + Mita); return null; }
        bool on;
        try { on = mp.faceEmotion; }
        catch (Exception ex) { FaceDiag("faceEmotion: " + ex.GetType().Name + " " + ModLog.FirstLine(ex.Message)); return null; }
        if (!on)
        {
            _faceOffReads++;
            if (_faceOffReads == 400) FaceDiag2("faceEmotion wciąż fałsz po 400 odczytach (około minuty z postacią w świecie)");
            return null;
        }
        Animator anim = null;
        try { anim = mp.animMita; } catch { }
        if (anim == null) { try { anim = mp.GetComponentInChildren<Animator>(); } catch { } }
        if (anim == null) { FaceDiag("brak animatora postaci"); return null; }
        try
        {
            int v = anim.GetInteger("FaceEmotion");
            FaceDiag($"odczyt po nazwie działa: FaceEmotion {v}");
            return v;
        }
        catch (Exception ex) { FaceDiag("GetInteger(nazwa): " + ex.GetType().Name + " " + ModLog.FirstLine(ex.Message)); }
        try
        {
            if (_faceHash == 0) _faceHash = Animator.StringToHash("FaceEmotion");
            return anim.GetInteger(_faceHash);
        }
        catch (Exception ex) { FaceDiag2("GetInteger(skrót): " + ex.GetType().Name + " " + ModLog.FirstLine(ex.Message)); return null; }
    }

    private int _faceHash;
    private bool _faceDiag2;
    private int _faceOffReads;
    private MitaPerson _mitaPerson;

    private void FaceDiag2(string text)
    {
        if (_faceDiag2) return;
        _faceDiag2 = true;
        ModLog.Line("FACE-READ", text);
    }

    private bool _faceDiag;

    private void FaceDiag(string text)
    {
        if (_faceDiag) return;
        _faceDiag = true;
        ModLog.Line("FACE-READ", text);
    }

    public Target CharacterUse(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(MitaDef)) return null;
        var talk = _mitaTalk;
        if (talk == null || !talk.Usable) return null;
        return talk;
    }

    public void AddTargets(List<Target> list)
    {
        _mitaTalk = null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            if (t.Kind == TargetKind.Interactive && t.Path != null && t.Path.Contains("InteractiveMita"))
            {
                _mitaTalk = t;
                list.RemoveAt(i);
            }
        }

        bool boardThing = false;
        foreach (var t in list)
        {
            if (t.Kind != TargetKind.Interactive || t.Path == null) continue;
            if (Glows(t.Path)) t.Glows = true;
            if (t.Path.EndsWith("Interactive PortativeMonitor", StringComparison.Ordinal)) t.WorldTextKey = "screen";
            if (t.Path.EndsWith("Kitchen CutBoard", StringComparison.Ordinal)) boardThing = true;
        }

        var body = O.Go(MitaBody);
        if (body != null && O.Active(MitaBody))
        {
            Collider col = null;
            try { col = body.GetComponent<Collider>(); } catch { }
            Vector3 feet = Vector3.zero;
            try { feet = body.transform.position; } catch { }
            list.Add(new Target
            {
                Key = CharacterSight.KeyOf(MitaDef),
                Group = TargetGroup.Characters,
                Kind = TargetKind.Character,
                Name = MitaDef.Name,
                Go = body,
                Col = col,
                Room = RoomOf(feet),
                Describe = MitaDescribe,
                Path = MitaBody,
            });
        }

        if (!list.Any(t => t.WorldTextKey == "screen") && !O.Active(Addon + "/Interactives/Комната Миты/Interactive PortativeMonitor")
            && O.Active(MonitorScreen) && O.Active(ScreenText))
        {
            var go = O.Go(MonitorScreen);
            list.Add(new Target
            {
                Key = "l3:screen",
                Group = TargetGroup.Things,
                Kind = TargetKind.State,
                Name = S("t.screen"),
                Go = go,
                Pos = () => O.PosOf(MonitorScreen, new Vector3(-8.53f, 1.18f, 2.76f)),
                Room = "sypialnia",
                WorldTextKey = "screen",
            });
        }

        if (!boardThing && O.Active(Cooking) && O.Exists(CutCarrot))
        {
            var board = O.Go(HouseCommon.Kitchen + "/Kitchen CutBoard");
            list.Add(new Target
            {
                Key = "l3:board",
                Group = TargetGroup.Things,
                Kind = TargetKind.State,
                Name = S("t.board"),
                Go = board,
                Pos = () => O.PosOf(HouseCommon.Kitchen + "/Kitchen CutBoard", new Vector3(7.30f, 0.95f, -2.17f)),
                Room = "kuchnia",
                Describe = () => Cut.Describe(),
                Path = "Kitchen CutBoard",
            });
        }

        if (Vent.Opened && Vent.StackVisible)
        {
            var root = Vent.StackObject;
            list.Add(new Target
            {
                Key = "l3:cartridges",
                Group = TargetGroup.Things,
                Kind = TargetKind.Sign,
                Name = S("t.cartridges"),
                Go = root,
                Pos = () => new Vector3(-12.42f, 0.35f, 2.45f),
                Room = "łazienka",
                Describe = () => Vent.Describe(),
            });
        }

        var wallDoor = O.Go(HouseCommon.WallDoor);
        if (wallDoor != null && wallDoor.activeInHierarchy)
        {
            list.Add(new Target
            {
                Key = "l3:wall_door",
                Group = TargetGroup.Passages,
                Kind = TargetKind.FakeDoor,
                Name = S("t.wall_door"),
                Go = wallDoor,
                Box = HouseCommon.WallDoorBox,
                Room = "kuchnia",
                Describe = () => S("d.wall_door"),
                Path = HouseCommon.WallDoor,
            });
        }

        var front = O.Go(FrontDoor);
        if (front != null && front.activeInHierarchy)
        {
            Collider fc = null;
            try { fc = front.GetComponent<Collider>(); } catch { }
            list.Add(new Target
            {
                Key = "l3:front_door",
                Group = TargetGroup.Passages,
                Kind = TargetKind.FakeDoor,
                Name = S("t.front_door"),
                Go = front,
                Col = fc,
                Room = "salon",
                Describe = () => S("d.front_door"),
                Path = FrontDoor,
            });
        }
    }

    internal bool Glows(string path) =>
        (path.EndsWith("Interactive Ring", StringComparison.Ordinal) && O.Active("Acts/Act General/Ring/Particle Blink"))
        || (path.EndsWith("Scissors Item", StringComparison.Ordinal) && O.Active(ScissorsSparks));

#if FULL
    internal const string ScissorsSparks = "Acts/Act General/Scissors/HintItem Scissors";
#else
    internal const string ScissorsSparks = "Acts/Act General/HintItem Scissors";
#endif

    public string DescribeExtra(Target t)
    {
        if (t.Kind != TargetKind.Interactive) return null;
        var parts = new List<string>();
        string p = t.Path ?? string.Empty;
        if (Glows(p)) parts.Add(S("d.glows"));
        if (p.EndsWith("Kitchen CutBoard", StringComparison.Ordinal)) parts.Add(Cut.Describe());
        string caption = Caption(t.Go);
        if (!string.IsNullOrEmpty(caption)) parts.Add(Location3Strings.F("d.caption", caption));
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    private string Caption(GameObject go)
    {
        if (go == null) return null;
        try
        {
            var info = go.GetComponentInChildren<ObjectInteractive_CaseInfo>(true);
            if (info == null) return null;
            string s = UiText.Collapse(info.text?.text ?? string.Empty);
            if (s.Length == 0 && info.indexString >= 0)
                s = UiText.Collapse(GlobalLanguage.GetString("LocationHintKey Location General", info.indexString - 1));
            if (s.Length == 0 || UiText.IsMissingTranslation(s) || UiText.IsPrefabPlaceholder(s)) return null;
            return Untranslated(s) ?? s;
        }
        catch { return null; }
    }

    public void CollectWorldTexts(List<WorldText> list)
    {
        if (O.Active(ScreenText))
        {
            string screen = null;
            try { var tx = O.Go(ScreenText)?.GetComponent<Text>(); if (tx != null) screen = Location2Profile.TextOf(tx); } catch { }
            if (!string.IsNullOrEmpty(screen))
                list.Add(new WorldText
                {
                    Key = "screen",
                    Prefix = S("text.screen"),
                    Text = screen,
                    Position = O.PosOf(MonitorScreen, new Vector3(-8.53f, 1.18f, 2.76f)),
                    Go = O.Go(MonitorScreen),
                    StableSeconds = 0.6f,
                    ReadDistance = 6f,
                });
        }

        for (int i = 1; i <= 2; i++)
        {
            string rel = TvCanvas + "/Text " + i;
            if (!O.Active(rel)) continue;
            string s = null;
            try { var tx = O.Go(rel)?.GetComponent<Text>(); if (tx != null) s = Location2Profile.TextOf(tx); } catch { }
            if (string.IsNullOrEmpty(s)) continue;
            list.Add(new WorldText
            {
                Key = "tv" + i,
                Prefix = S("text.tv"),
                Text = s,
                Position = new Vector3(0.5f, 1.28f, -3.45f),
                Go = O.Go(HouseCommon.Main + "/TV"),
                StableSeconds = 0.3f,
                ReadDistance = 8f,
                ReadDuringAnimation = true,
                ReadOnAppear = true,
            });
        }
    }

    public IReadOnlyList<IPuzzle> Puzzles => _puzzles;

    public void TickBeats() => _beats.Tick();

    public int CoverageCut()
    {
        if (CutAt == 1 && O.Active(Q3)) return 1;
        if (CutAt == 2 && O.Active(Q6)) return 2;
        return 0;
    }

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public bool IsBookkeepingZone(Collider c)
    {
        try { return c != null && c.gameObject.name.StartsWith("TriggerRoom ", StringComparison.Ordinal); }
        catch { return false; }
    }

    public bool HoldOverride(out string reasonKey, out string sentence)
    {
        reasonKey = null;
        sentence = null;
        if (Cut.Playing) { reasonKey = "gate.game_keys"; sentence = Cut.HoldSentence(); return true; }
        if (Led.Walking) { reasonKey = "gate.game_keys"; sentence = S("led.hold"); return true; }
        return false;
    }

    public IReadOnlyList<FurnitureDef> Furniture => Location3Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Location3Furniture.Roots;

    public GameObject FindObject(string path)
    {
        var go = O.Go(path);
        if (go == null && path == Location3Furniture.VentsPath) go = O.Go(Location3Furniture.VentsMovedPath);
        return go;
    }
}
