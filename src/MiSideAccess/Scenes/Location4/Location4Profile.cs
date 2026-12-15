using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location2;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.Scenes.Location4;

internal sealed class Location4Profile : ISceneProfile
{
    private const int CutAt = 0;

    public int BuildIndex => SceneKind.FourthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    private readonly List<DoorDef> _doors;
    private readonly List<CharacterDef> _characters;
    private readonly List<IMinigame> _minigames;
    private readonly Location4Beats _beats;
    internal readonly Location4Cards Cards;
    internal readonly Location4Console Console;
    internal readonly Location4Wardrobe Wardrobe;

    internal readonly DoorDef DoorToiletMain, DoorMainKitchen, DoorMainBedroom;

    internal const string Q1 = "Quests/Quest 1";
    internal const string Q2 = "Quests/Quest 2 OpenScarf";
    internal const string Mita = "General/Mita";
    internal const string MitaBody = Mita + "/MitaPerson Mita";
    internal const string GameCard = Q1 + "/Game Card";
    internal const string MitaGame = GameCard + "/MitaGame";
    internal const string MitaGameBody = MitaGame + "/MitaPerson Mita";
    internal const string StartAnim = Q1 + "/Animation Start";
    internal const string StartHands = StartAnim + "/Mita Stop InToilet";
    internal const string EntryKitchen = Q1 + "/Trigger Entry Kitchen";
    internal const string Loading = Q1 + "/Loading";
    internal const string LoadingTrigger = Loading + "/Trigger";
    internal const string LoadingCanvas = Loading + "/Canvas Loading";
    internal const string LoadingText = LoadingCanvas + "/Frame/Text";
    internal const string Addon = Q1 + "/Addon";
    internal const string Aihastion = Q1 + "/Game Aihastion";
    internal const string Tv = HouseNormal.Main + "/TV/GameTelevision";
    internal const string TextError = "General/Addon/DoorExit/TextError";
    internal const string ChangeSide = Q2 + "/Change Side";
    internal const string HoldScarf = Q2 + "/AnimationPlayer HoldOpenScarf";
    internal const string FinalClick = "Quests/AnimationMita Final (Click)";

    public Location4Profile()
    {
        var d = HouseNormal.CreateDoors();
        DoorToiletMain = d.ToiletMain;
        DoorMainKitchen = d.MainKitchen;
        DoorMainBedroom = d.MainBedroom;
        _doors = new List<DoorDef> { DoorToiletMain, DoorMainKitchen, DoorMainBedroom };
        _characters = new List<CharacterDef>
        {
            new CharacterDef
            {
                Key = "mita",
                NameOf = () => S("t.mita"),
                Present = () => ActiveBody() != null,
                Feet = () =>
                {
                    var go = ActiveBody();
                    try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; }
                },
                Body = ActiveBody,
                Activity = MitaActivity,
                NoTalkOf = () => S("a.no_talk"),
                Face = MitaFace,
            },
        };
        Cards = new Location4Cards(this);
        Console = new Location4Console(this);
        Wardrobe = new Location4Wardrobe(this);
#if FULL
        Fragment = new Location4StayFragment(this);
        _minigames = new List<IMinigame> { Cards, Console, Fragment };
#else
        _minigames = new List<IMinigame> { Cards, Console };
#endif
        _beats = new Location4Beats(this);
    }

    internal static string S(string key) => Location4Strings.Get(key);

    public void Reset()
    {
        O.Reset();
        _loadingSeen = false;
        _faceDiag = false;
        Cards.Reset();
        Console.Reset();
        Wardrobe.Reset();
#if FULL
        Fragment.Reset();
        _stay = false;
#endif
        _beats.Reset();
    }

#if FULL
    internal readonly Location4StayFragment Fragment;

    private bool _stay;

    internal bool StayBranch
    {
        get
        {
            if (_stay) return true;
            if (O.Active(Q2 + "/Times/AnimationMita Oi") || O.Active(Location4StayFragment.Root))
            {
                _stay = true;
                ModLog.Line("STAY", "gałąź po wyborze przy szafie rozpoznana");
                Screens.Full.EndingMenu.NoteStayBranch();
            }
            return _stay;
        }
    }

    internal bool MiniWorld => StayBranch && O.Active(Location4StayFragment.Root);
#endif

    internal bool Active(string rel) => O.Active(rel);
    internal bool Exists(string rel) => O.Exists(rel);
    internal GameObject Go(string rel) => O.Go(rel);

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

    internal bool HouseGone => O.Root != null && O.Go("House") == null;

    internal bool LoadingDark => O.Active(Loading) && !O.Active(HouseNormal.Main);

    public string RoomOf(Vector3 p)
    {
#if FULL
        if (HouseGone && StayBranch) return "fragment";
#endif
        if (HouseGone) return "ciemnosc";
        string r = HouseNormal.RoomOfHouse(p);
        if (r == "salon" && LoadingDark) return "ciemnosc";
        return r;
    }

    public RoomInfo Room(string key)
    {
        if (key == "ciemnosc") return HouseCommon.Forms(key, S("room.ciemnosc"));
#if FULL
        if (key == "fragment") return HouseCommon.Forms(key, S("room.fragment"));
#endif
        return HouseCommon.Room(key);
    }

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public string WhereOverride(string room)
    {
#if FULL
        if (room == "fragment") return S("fr.hold_scene");
#endif
        return room == "ciemnosc" ? S(HouseGone ? "where.dark_end" : "where.dark") : null;
    }

    public string F1Override()
    {
#if FULL
        if (HouseGone && StayBranch) return S("fr.hold_scene");
#endif
        var feet = WorldRefs.Feet;
        if (!feet.HasValue || RoomOf(feet.Value) != "ciemnosc") return null;
        if (HouseGone) return S("f1.dark_end");
        int hour = Geo.HourOf(feet.Value, DoorMainKitchen.Center, Look.Yaw);
        string text = Location4Strings.F("f1.dark", Geo.HourAt(hour));
        string sign = LoadingTextNow()?.TrimEnd('.', '…', ' ');
        if (!string.IsNullOrEmpty(sign) && LoadingVisible()) text += Location4Strings.F("f1.dark_text", sign);
        return text;
    }

    public bool CrossStopsAtWall(DoorDef door, string toRoom, out string sentence)
    {
        sentence = null;
        if (door != DoorMainKitchen || toRoom != "salon" || !LoadingDark) return false;
        sentence = S("cross.dark");
        return true;
    }

    private static readonly string[] InteractiveKeys =
    {
        "Interactive Cards >>", "Interactive Aihastion", "Interactive DoorExit", "Interactive Portal", "Interactive BlueShoes",
        "Interactive MirrorBedroom", "Interactive WallClock", "Interactive PhotoMita", "Interactive Scarf",
    };

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var k in InteractiveKeys)
            if (colliderPath.EndsWith(k, StringComparison.Ordinal) || componentPath.EndsWith(k, StringComparison.Ordinal)) return S("oi." + k);
        return null;
    }

    public string ItemName(string itemObjectName) => itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string Untranslated(string text)
    {
        if (!Settings.TranslateUntranslated.Value) return null;
        if (!Localization.Lang.UntranslatedAllowed) return null;
        return Location4Strings.Untranslated(text);
    }

    public string UntranslatedSpeech(string text)
    {
        string both = Untranslated(text);
        if (string.IsNullOrEmpty(both) || !Console.GameOnScreen) return both;
        return Location4Strings.TranslationOnly(both) ?? both;
    }

    internal const string HintDeny = Q2 + "/3D HintKey N";
    internal const string HintYes = Q2 + "/3D HintKey Y";
    internal const string Board = Q2 + "/HelpY";
    internal const string BlackEnd = "General/CanvasBlackScreen Finish";

    public string HintNote(Interface_KeyHint_Key h)
    {
        if (h == null || !O.Active(ChangeSide)) return null;
        try
        {
            var deny = O.Go(HintDeny);
            if (deny != null && h.gameObject.Pointer == deny.Pointer)
            {
#if FULL
                bool shakes = false;
                try { shakes = Wardrobe.Choice?.lockYes == true; } catch { }
                return shakes ? S("hint.shakes") : null;
#else
                return S("hint.shakes");
#endif
            }
#if FULL
            var yes = O.Go(HintYes);
            if (yes != null && h.gameObject.Pointer == yes.Pointer && Wardrobe.LockShown) return S("hint.locked");
#endif
            return null;
        }
        catch { return null; }
    }

    public IReadOnlyList<CharacterDef> Characters => _characters;

    internal CharacterDef MitaDef => _characters[0];

    internal GameObject ActiveBody()
    {
        if (HouseGone) return null;
        if (O.Active(MitaGameBody)) return O.Go(MitaGameBody);
        if (!O.Active(MitaBody)) return null;
        var go = O.Go(MitaBody);
        try
        {
            string room = HouseNormal.RoomOfHouse(go.transform.position);
            string root = HouseNormal.RootOf(room);
            if (root != null && !O.Active(root)) return null;
        }
        catch { return null; }
        return go;
    }

    internal bool AtTable => O.Active(MitaGameBody);

    private bool _loadingSeen;

    private string MitaActivity()
    {
        if (ActiveBody() == null) return null;
        if (AtTable) return S("a.cards");
        if (O.Active(Q2) && !O.Exists(Q1)) return S("a.wardrobe");
        if (Console.Active) return S("a.tv");
        if (LoadingDark) _loadingSeen = true;
        if (O.ZoneArmed(EntryKitchen)) return S("a.stove");
        if (!_loadingSeen || LoadingDark) return S("a.looks_at_you");
        return S("a.follows");
    }

    internal MitaPerson ActivePerson()
    {
        if (O.Active(MitaGameBody)) return O.Comp<MitaPerson>(MitaGame);
        if (O.Active(MitaBody)) return O.Comp<MitaPerson>(Mita);
        return null;
    }

    private int? MitaFace()
    {
        var mp = ActivePerson();
        if (mp == null) return null;
        bool on;
        try { on = mp.faceEmotion; }
        catch (Exception ex) { FaceDiag("faceEmotion: " + ex.GetType().Name); return null; }
        if (!on) return null;
        Animator anim = null;
        try { anim = mp.animMita; } catch { }
        if (anim == null) { try { anim = mp.GetComponentInChildren<Animator>(); } catch { } }
        if (anim == null) { FaceDiag("brak animatora postaci"); return null; }
        try
        {
            int v = anim.GetInteger("FaceEmotion");
            FaceDiag("odczyt po nazwie działa: FaceEmotion " + v);
            return v;
        }
        catch (Exception ex) { FaceDiag("GetInteger: " + ex.GetType().Name); return null; }
    }

    internal int FaceLayerNow()
    {
        var mp = ActivePerson();
        if (mp == null) return -1;
        try { return mp.indexTextureFaceLayerNow; } catch { return -1; }
    }

    private bool _faceDiag;

    private void FaceDiag(string text)
    {
        if (_faceDiag) return;
        _faceDiag = true;
        ModLog.Line("FACE-READ", text);
    }

    public void AddTargets(List<Target> list)
    {
        var body = ActiveBody();
        if (body != null)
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
                Path = AtTable ? MitaGameBody : MitaBody,
            });
        }

        var wallDoor = O.Go(HouseNormal.WallDoor);
        if (wallDoor != null && O.Active(HouseNormal.WallDoor))
        {
            list.Add(new Target
            {
                Key = "l4:wall_door",
                Group = TargetGroup.Passages,
                Kind = TargetKind.FakeDoor,
                Name = S("t.wall_door"),
                Go = wallDoor,
                Box = HouseNormal.WallDoorBox,
                Room = "kuchnia",
                Describe = () => S("d.wall_door"),
                Path = HouseNormal.WallDoor,
            });
        }

        var front = O.Go(HouseNormal.FrontDoor);
        if (front != null && O.Active(HouseNormal.FrontDoor))
        {
            Collider fc = null;
            try { fc = front.GetComponent<Collider>(); } catch { }
            list.Add(new Target
            {
                Key = "l4:front_door",
                Group = TargetGroup.Passages,
                Kind = TargetKind.FakeDoor,
                Name = S("t.front_door"),
                Go = front,
                Col = fc,
                Room = "salon",
                Describe = () => O.Active(TextError) ? S("d.front_door_open") : S("d.front_door"),
                Path = HouseNormal.FrontDoor,
            });
        }

        if (LoadingDark && O.Active(LoadingText))
        {
            var go = O.Go(LoadingCanvas);
            list.Add(new Target
            {
                Key = "l4:loading",
                Group = TargetGroup.Things,
                Kind = TargetKind.Sign,
                Name = S("t.loading"),
                Go = go,
                Pos = LoadingPos,
                Room = "ciemnosc",
                Describe = () => S("d.loading"),
                WorldTextKey = "loading",
            });
        }
    }

    private string MitaDescribe()
    {
        var parts = new List<string>();
        string a = MitaActivity();
        if (!string.IsNullOrEmpty(a)) parts.Add(WalkNav.Capital(a) + ".");
        string face = FaceWatcher.NowText(MitaDef);
        if (!string.IsNullOrEmpty(face)) parts.Add(face);
        return string.Join(" ", parts);
    }

    public string DescribeExtra(Target t)
    {
        if (t.Kind != TargetKind.Interactive) return null;
        string caption = Caption(t.Go);
        return string.IsNullOrEmpty(caption) ? null : Location4Strings.F("d.caption", caption);
    }

    internal string Caption(GameObject go)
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

    private Vector3 LoadingPos() => O.PosOf(LoadingText, new Vector3(0.51f, 1.61f, 0.35f));

    internal string LoadingTextNow()
    {
        if (!O.Active(LoadingText)) return null;
        try { var tx = O.Go(LoadingText)?.GetComponent<Text>(); return tx == null ? null : Location2Profile.TextOf(tx); }
        catch { return null; }
    }

    internal bool LoadingVisible()
    {
        var eyes = WorldRefs.Eyes;
        var cam = WorldRefs.CameraT;
        if (!eyes.HasValue || cam == null) return false;
        var pos = LoadingPos();
        var d = pos - eyes.Value;
        float dist = d.magnitude;
        if (dist > 9f || dist < 0.05f) return false;
        float maxAngle = dist < 3f ? 100f : 60f;
        try { if (Vector3.Angle(cam.forward, d) > maxAngle) return false; } catch { return false; }
        try
        {
            var loading = O.Go(Loading);
            var hits = Physics.RaycastAll(eyes.Value, d / dist, dist, Sight.Mask, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c == null) continue;
                if (loading != null && c.transform.IsChildOf(loading.transform)) continue;
                return false;
            }
            return true;
        }
        catch { return false; }
    }

    public void CollectWorldTexts(List<WorldText> list)
    {
        string loading = LoadingTextNow();
        if (!string.IsNullOrEmpty(loading))
        {
            list.Add(new WorldText
            {
                Key = "loading",
                Prefix = S("text.loading"),
                Text = loading,
                Position = LoadingPos(),
                Go = O.Go(LoadingCanvas),
                StableSeconds = 0.3f,
                ReadDistance = 9f,
                CustomVisible = LoadingVisible,
            });
        }
#if FULL
        string board = Wardrobe.BoardText();
        if (!string.IsNullOrEmpty(board))
        {
            list.Add(new WorldText
            {
                Key = "board",
                Prefix = S("text.board"),
                Text = board,
                Position = O.PosOf(Board + "/CaseKey", new Vector3(10.62f, 1.46f, -7.49f)),
                Go = O.Go(Board),
                StableSeconds = 0.5f,
                ReadDistance = 5f,
                ReadDuringAnimation = true,
            });
        }
#endif
    }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public void TickBeats() => _beats.Tick();

    public int CoverageCut()
    {
        if (CutAt == 1 && O.Active(MitaGameBody)) return 1;
        if (CutAt == 2 && O.Active(Q2)) return 2;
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
        if (Wardrobe.Holding) { reasonKey = "gate.game_keys"; sentence = Wardrobe.HoldSentence(); return true; }
        if (Wardrobe.ChoiceOpen) { reasonKey = "gate.game_keys"; sentence = Wardrobe.ChoiceSentence(); return true; }
        foreach (var m in _minigames)
            if (m.Active) { reasonKey = "gate.minigame"; sentence = m.HoldSentence; return true; }
        return false;
    }

    public bool SuppressReaction(out string reason)
    {
        reason = null;
        if (Cards.Active) { reason = "minigra przy stoliku"; return true; }
        if (Console.Active) { reason = "minigra przy telewizorze"; return true; }
        if (Wardrobe.Holding) { reason = "szafa"; return true; }
        if (Wardrobe.ChoiceOpen) { reason = "wybór klawiszem gry"; return true; }
        return false;
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => MinigameHost.OwnsKeyHint(h);

    public string LockedHintNote => S("hint.locked");

    public IReadOnlyList<IMinigame> Minigames => _minigames;

    public IReadOnlyList<FurnitureDef> Furniture => Location4Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Location4Furniture.Roots;

    public GameObject FindObject(string path) => O.Go(path);
}
