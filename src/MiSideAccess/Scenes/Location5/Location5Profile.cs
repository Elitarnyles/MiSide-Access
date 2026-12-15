#if FULL
using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Scenes.House;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location5;

internal sealed class Location5Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.FifthLocationIndex;
    public bool HasWalking => true;
    public bool Dark => true;

    internal readonly SceneObjects O = new();
    private readonly List<DoorDef> _doors;
    private readonly List<CharacterDef> _characters;
    private readonly Location5Beats _beats;

    internal readonly DoorDef DoorToiletMain, DoorMainKitchen, DoorMainBedroom;

    internal const string ActsMita = "Acts/Mita";
    internal const string ActsMitaBody = ActsMita + "/MitaPerson Mita";
    internal const string Scarf = "Acts/Interactive Scarf";
    internal const string SpritePlay = "Acts/Sprite Play";
    internal const string OpenCarf = "Acts/OpenCarf";
    internal const string LockDoor = OpenCarf + "/Interactive OpenLockDoor";
    internal const string OpenDoor = OpenCarf + "/Interactive OpenDoor";
    internal const string Chairs = "Acts/Chairs Stop";
    internal const string Pixel = "Acts/Pixelixation";
    internal const string Radio = HouseNormal.H + "Bedroom/Recorder";
    internal const string Mirror = HouseNormal.H + "Toilet/MirrorToilet";
    internal const string BasementFrame = HouseNormal.H + "General/BasementDoorFrame";
    internal const string FrontDoor = HouseNormal.H + "DoorPhysic Exit";

    internal const string Screen = "Canvas/Screen";
    internal const string HandFlash = "HandFlash Light";
    internal const string Flash = HandFlash + "/Armature/Left arm/Left elbow/Left wrist/Left item/Flash";
    internal const string StrangeBody = "Mita/MitaPerson Mita";
    internal const string SitBody = "Mita SitAngle/MitaPerson Mita";
    internal const string LegsRunRoot = "LegsRun/PositionLegs";
    internal const string Key = "ItemTake Key";

    public Location5Profile()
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
                Present = () => MitaBody() != null,
                Feet = () => { var go = MitaBody(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
                Body = MitaBody,
                Activity = MitaActivity,
                NoTalkOf = () => S("a.no_talk"),
                Face = MitaFace,
            },
            new CharacterDef
            {
                Key = "legs",
                NameOf = () => S("t.legs"),
                Present = () => LegsBody() != null,
                Feet = () => { var go = LegsBody(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
                Body = LegsBody,
                Activity = LegsActivity,
                NoTalkOf = () => S("a.no_talk_legs"),
            },
        };
        _beats = new Location5Beats(this);
    }

    internal static string S(string key) => Location5Strings.Get(key);

    public void Reset()
    {
        O.Reset();
        _qcache.Clear();
        _quests.Clear();
        _hangedBody = null;
        _legs = null;
        _afraid = null;
        _fingers = null;
        _legsPrev = null;
        _legsMovingAt = float.NegativeInfinity;
        _textsSeen.Clear();
        _beats.Reset();
    }

    internal bool Active(string rel) => O.Active(rel);
    internal bool Exists(string rel) => O.Exists(rel);

    private readonly Dictionary<int, Transform> _quests = new();
    private readonly Dictionary<string, Transform> _qcache = new(StringComparer.Ordinal);

    internal Transform Quest(int n)
    {
        if (_quests.TryGetValue(n, out var t) && t != null && WorldRefs.Alive(t)) return t;
        _quests.Remove(n);
        var root = O.Root;
        if (root == null) return null;
        try
        {
            var qs = root.Find("Quests");
            if (qs == null) return null;
            string prefix = "Quest " + n + " ";
            for (int i = 0; i < qs.childCount; i++)
            {
                var c = qs.GetChild(i);
                if (c != null && c.name.StartsWith(prefix, StringComparison.Ordinal)) { _quests[n] = c; return c; }
            }
        }
        catch { }
        return null;
    }

    internal GameObject Q(int n, string rel)
    {
        string key = n + "|" + rel;
        if (_qcache.TryGetValue(key, out var t) && t != null && WorldRefs.Alive(t)) return t.gameObject;
        _qcache.Remove(key);
        var q = Quest(n);
        if (q == null) return null;
        Transform r = null;
        try { r = string.IsNullOrEmpty(rel) ? q : q.Find(rel); } catch { }
        if (r == null) return null;
        _qcache[key] = r;
        return r.gameObject;
    }

    internal bool QActive(int n, string rel = null)
    {
        var go = Q(n, rel);
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    internal bool QExists(int n, string rel = null) => Q(n, rel) != null;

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

    internal static Transform FindDeep(Transform root, Func<Transform, bool> pred, int depth = 4)
    {
        if (root == null || depth < 0) return null;
        try
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c == null) continue;
                if (pred(c)) return c;
                var r = FindDeep(c, pred, depth - 1);
                if (r != null) return r;
            }
        }
        catch { }
        return null;
    }

    private Transform _hangedBody, _legs, _afraid, _fingers;

    internal GameObject Hanged()
    {
        if (_hangedBody != null && WorldRefs.Alive(_hangedBody)) return _hangedBody.gameObject;
        _hangedBody = FindDeep(Quest(1), c =>
        {
            try
            {
                if (c.GetComponent<Animator>() == null || c.GetComponent<AudioSource>() == null) return false;
                var p = c.position;
                return new Vector2(p.x + 5.63f, p.z - 0.78f).magnitude < 1.2f;
            }
            catch { return false; }
        }, 2);
        return _hangedBody != null ? _hangedBody.gameObject : null;
    }

    internal GameObject LegsLead()
    {
        if (_legs != null && WorldRefs.Alive(_legs)) return _legs.gameObject;
        _legs = FindDeep(Quest(4), c => { try { return c.GetComponent<UnityEngine.AI.NavMeshAgent>() != null; } catch { return false; } }, 1);
        return _legs != null ? _legs.gameObject : null;
    }

    internal GameObject LegsRun()
    {
        var root = Q(3, LegsRunRoot);
        if (root == null) return null;
        try { return root.transform.childCount > 0 ? root.transform.GetChild(0).gameObject : null; } catch { return null; }
    }

    internal Transform AfraidGroup()
    {
        if (_afraid != null && WorldRefs.Alive(_afraid)) return _afraid;
        _afraid = FindDeep(Quest(2), c => c.name == "Are you afraid", 2);
        return _afraid;
    }

    internal Transform FingersGroup()
    {
        if (_fingers != null && WorldRefs.Alive(_fingers)) return _fingers;
        _fingers = FindDeep(Quest(2), c => c.name == "Fingers", 2);
        return _fingers;
    }

    public string RoomOf(Vector3 p) => HouseNormal.RoomOfHouse(p);

    public RoomInfo Room(string key) => HouseCommon.Room(key);

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public string DoorRefusal(DoorDef door, bool locked) => locked ? S("door.held") : S("door.wall");

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.EndsWith("/Recorder", StringComparison.Ordinal)) return S("oi.radio");
            if (IsFlashPath(p)) return S("oi.flash");
            if (p.EndsWith("Interactive Scarf", StringComparison.Ordinal)) return S("oi.scarf");
            if (p.EndsWith("Interactive OpenLockDoor", StringComparison.Ordinal) || p.EndsWith("Interactive OpenDoor", StringComparison.Ordinal)) return S("oi.door");
            if (p.EndsWith("ItemTake Key", StringComparison.Ordinal)) return S("oi.key");
        }
        return null;
    }

    public string ItemName(string itemObjectName)
    {
        if (itemObjectName != null && itemObjectName.StartsWith("ItemKey", StringComparison.Ordinal)) return S("item.key");
        return itemObjectName;
    }

    public string HandItemName(string objectName) =>
        objectName != null && objectName.StartsWith("ItemFlashLight", StringComparison.Ordinal) ? S("item.flash") : null;

    public string Plural(string itemName, int n) => null;

    internal static bool IsFlashPath(string p) =>
        p != null && (p.EndsWith("/Left item/Flash", StringComparison.Ordinal) || p.EndsWith("/FlashPosition/Flash", StringComparison.Ordinal));

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null || !IsFlashPath(t.Path)) return true;
        return FlashFree(t.Go);
    }

    internal bool FlashFree(GameObject flash)
    {
        try
        {
            if (flash == null || !flash.activeInHierarchy) return false;
            var hand = Q(1, HandFlash);
            if (hand == null || !hand.activeInHierarchy) return true;
            return !flash.transform.IsChildOf(hand.transform);
        }
        catch { return false; }
    }

    public IReadOnlyList<CharacterDef> Characters => _characters;

    internal CharacterDef MitaDef => _characters[0];
    internal CharacterDef LegsDef => _characters[1];

    internal GameObject SitBodyGo() => QActive(3, SitBody) ? Q(3, SitBody) : null;

    internal GameObject MitaBody()
    {
        var sit = SitBodyGo();
        if (sit != null) return sit;
        if (!O.Active(ActsMitaBody)) return null;
        var go = O.Go(ActsMitaBody);
        try
        {
            var p = go.transform.position;
            if (p.x < -8.5f || p.x > 15f || p.z < -9.5f || p.z > 6f) return null;
        }
        catch { return null; }
        return go;
    }

    internal bool MitaSitting => SitBodyGo() != null;

    private string MitaActivity()
    {
        var go = MitaBody();
        if (go == null) return null;
        if (MitaSitting) return S("a.sits");
        Vector3 p;
        try { p = go.transform.position; } catch { return null; }
        if (p.x < -3.5f) return S("a.door");
        if (_beats.KnifeRun) return S("a.knife_run");
        if (_beats.KnifeTaken) return S("a.knife");
        if (RoomOf(p) == "kuchnia") return S("a.table");
        return null;
    }

    private int? MitaFace()
    {
        if (MitaSitting) return null;
        var mp = O.Comp<MitaPerson>(ActsMita);
        if (mp == null || !O.Active(ActsMitaBody)) return null;
        try
        {
            if (!mp.faceEmotion) return null;
            var anim = mp.animMita;
            if (anim == null) return null;
            return anim.GetInteger("FaceEmotion");
        }
        catch { return null; }
    }

    internal GameObject LegsBody()
    {
        var lead = LegsLead();
        try { if (lead != null && lead.activeInHierarchy) return lead; } catch { }
        var run = LegsRun();
        try { if (run != null && run.activeInHierarchy) return run; } catch { }
        return null;
    }

    private Vector3? _legsPrev;
    private float _legsPrevAt, _legsMovingAt = float.NegativeInfinity;

    internal bool LegsMoving
    {
        get
        {
            var go = LegsBody();
            if (go == null) { _legsPrev = null; return false; }
            float now = Time.realtimeSinceStartup;
            Vector3 p;
            try { p = go.transform.position; } catch { return false; }
            if (!_legsPrev.HasValue || now - _legsPrevAt > 0.25f)
            {
                if (_legsPrev.HasValue && new Vector2(p.x - _legsPrev.Value.x, p.z - _legsPrev.Value.z).magnitude > 0.05f) _legsMovingAt = now;
                _legsPrev = p;
                _legsPrevAt = now;
            }
            return now - _legsMovingAt < 0.6f;
        }
    }

    internal bool LegsAtEnd
    {
        get
        {
            var go = LegsLead();
            if (go == null) return false;
            try
            {
                var p = go.transform.position;
                return new Vector2(p.x - 9.16f, p.z + 2.19f).magnitude < 0.45f;
            }
            catch { return false; }
        }
    }

    internal bool LegsAtStart
    {
        get
        {
            var go = LegsLead();
            if (go == null) return false;
            try
            {
                var p = go.transform.position;
                return new Vector2(p.x + 3.69f, p.z + 0.21f).magnitude < 0.5f;
            }
            catch { return false; }
        }
    }

    private string LegsActivity()
    {
        var go = LegsBody();
        if (go == null) return null;
        var runGo = LegsRun();
        bool run = runGo != null && go.Pointer == runGo.Pointer;
        if (run) return S("a.runs");
        if (LegsAtEnd && !LegsMoving) return S("a.kicks");
        if (LegsMoving) return S("a.walks");
        return LegsAtStart ? S("a.stands_radio") : S("a.stands");
    }

    public bool FollowCharacter(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(LegsDef)) return false;
        return LegsLead() != null && !LegsAtEnd;
    }

    public (float Min, float Max)? CharacterApproach(Target t)
    {
        if (t != null && t.Key == CharacterSight.KeyOf(MitaDef) && MitaSitting) return (0.35f, 0.85f);
        return null;
    }

    public void AddTargets(List<Target> list)
    {
        AddCharacter(list, MitaDef, MitaBody(), MitaDescribe);
        AddCharacter(list, LegsDef, LegsBody(), () => S("d.legs") + (LegsActivity() is string a ? " " + WalkNav.Capital(a) + "." : string.Empty));

        var wallDoor = O.Go(HouseNormal.WallDoor);
        if (wallDoor != null && O.Active(HouseNormal.WallDoor))
        {
            list.Add(new Target
            {
                Key = "l5:wall_door",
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

        var front = O.Go(FrontDoor);
        if (front != null && O.Active(FrontDoor))
        {
            Collider fc = null;
            try { fc = front.GetComponent<Collider>(); } catch { }
            list.Add(new Target
            {
                Key = "l5:front_door",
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

        if (O.Active(OpenCarf) && !O.Active(LockDoor) && !O.Active(OpenDoor))
        {
            var door = O.Go(BasementFrame + "/BasementDoor");
            if (door != null)
            {
                Collider dc = null;
                try { dc = door.GetComponent<Collider>(); } catch { }
                list.Add(new Target
                {
                    Key = "l5:wardrobe_door",
                    Group = TargetGroup.Passages,
                    Kind = TargetKind.FakeDoor,
                    Name = S("oi.door"),
                    Go = door,
                    Col = dc,
                    Room = "sypialnia",
                    Describe = () => _beats.LockTried ? S("d.door_locked") : S("d.door"),
                    Path = BasementFrame,
                });
            }
        }

        var hanged = Hanged();
        try
        {
            if (hanged != null && hanged.activeInHierarchy)
            {
                var r = hanged.GetComponentInChildren<Renderer>();
                var c = r != null ? r.bounds.center : hanged.transform.position;
                list.Add(new Target
                {
                    Key = "l5:hanged",
                    Group = TargetGroup.Things,
                    Kind = TargetKind.State,
                    Name = S("f.hanged"),
                    Go = hanged,
                    Pos = () => c,
                    Room = "łazienka",
                    Describe = () => S("f.hanged_d"),
                    Path = "(ciało)",
                });
            }
        }
        catch { }

        int n = ChairsDown(out Vector3 chairsCenter, out GameObject chairGo);
        if (n > 0)
        {
            list.Add(new Target
            {
                Key = "l5:chairs",
                Group = TargetGroup.Things,
                Kind = TargetKind.State,
                Name = S("f.chairs") + (n > 1 ? $" ({n})" : string.Empty),
                Go = chairGo,
                Pos = () => chairsCenter,
                Room = "salon",
                Describe = () => S("f.chairs_d"),
                Path = Chairs,
            });
        }
    }

    private void AddCharacter(List<Target> list, CharacterDef def, GameObject body, Func<string> describe)
    {
        if (body == null) return;
        Collider col = null;
        try { col = body.GetComponent<Collider>(); } catch { }
        Vector3 feet = Vector3.zero;
        try { feet = body.transform.position; } catch { }
        list.Add(new Target
        {
            Key = CharacterSight.KeyOf(def),
            Group = TargetGroup.Characters,
            Kind = TargetKind.Character,
            Name = def.Name,
            Go = body,
            Col = col,
            Room = RoomOf(feet),
            Describe = describe,
            Path = def.Key,
        });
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

    internal int ChairsDown(out Vector3 center, out GameObject any)
    {
        center = Vector3.zero;
        any = null;
        var chairs = FallenChairs();
        try
        {
            foreach (var chair in chairs)
            {
                center += chair.position + Vector3.up * 0.4f;
                any ??= chair.gameObject;
            }
        }
        catch { }
        if (chairs.Count > 0) center /= chairs.Count;
        return chairs.Count;
    }

    internal List<(int Slot, Vector3 Pos)> ChairPositions()
    {
        var list = new List<(int, Vector3)>();
        foreach (var chair in FallenChairs())
        {
            try { list.Add((ChairSlot(chair), chair.position)); } catch { }
        }
        return list;
    }

    private static readonly Vector2[] ChairSlots =
    {
        new(1.27f, 2.04f), new(0.89f, 2.61f), new(1.10f, 3.68f), new(-0.57f, 1.99f), new(0.89f, 3.16f), new(-0.72f, 2.90f), new(-0.16f, 2.57f),
    };

    private static int ChairSlot(Transform chair)
    {
        var p = chair.position;
        for (int i = 0; i < ChairSlots.Length; i++)
            if (new Vector2(p.x - ChairSlots[i].x, p.z - ChairSlots[i].y).magnitude < 0.25f) return i + 1;
        try { return chair.gameObject.GetInstanceID(); } catch { return 0; }
    }

    private List<Transform> FallenChairs()
    {
        var list = new List<Transform>();
        var root = O.Go(Chairs);
        if (root == null) return list;
        try
        {
            if (!root.activeInHierarchy) return list;
            var t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c == null) continue;
                if (c.name.StartsWith("Kitchen Chair", StringComparison.Ordinal))
                {
                    if (c.gameObject.activeInHierarchy) list.Add(c);
                    continue;
                }
                for (int j = 0; j < c.childCount; j++)
                {
                    var k = c.GetChild(j);
                    if (k != null && k.gameObject.activeInHierarchy && k.name.StartsWith("Kitchen Chair", StringComparison.Ordinal)) list.Add(k);
                }
            }
        }
        catch { }
        return list;
    }

    public string DescribeExtra(Target t)
    {
        if (t == null) return null;
        if (t.Kind == TargetKind.Furniture && t.Key == "f:sypialnia.szafa" && O.Active(OpenCarf)) return S("d.wardrobe_open");
        if (t.Kind != TargetKind.Interactive) return null;
        if (t.Path != null && t.Path.EndsWith("Interactive OpenLockDoor", StringComparison.Ordinal) && _beats.LockTried) return S("d.door_locked");
        string caption = Caption(t.Go);
        return string.IsNullOrEmpty(caption) ? null : Location5Strings.F("d.caption", caption);
    }

    private static string Caption(GameObject go)
    {
        if (go == null) return null;
        try
        {
            var info = go.GetComponentInChildren<ObjectInteractive_CaseInfo>(true);
            if (info == null) return null;
            string s = UiText.Collapse(info.text?.text ?? string.Empty);
            if (s.Length == 0 && info.indexString >= 0)
                s = UiText.Collapse(GameText.Line("LocationHintKey Location General", info.indexString) ?? string.Empty);
            if (s.Length == 0 || UiText.IsMissingTranslation(s) || UiText.IsPrefabPlaceholder(s)) return null;
            return s;
        }
        catch { return null; }
    }

    public string F1Extra()
    {
        if (!Darkness.Active || Darkness.PlayerInRoomLight()) return null;
        var feet = WorldRefs.FeetOrZero;
        var lamps = Darkness.VisibleLamps(2);
        string text = Darkness.HandLight() ? S("f1.dark_hand") : S("f1.dark");
        for (int i = 0; i < lamps.Count; i++)
        {
            var (pos, dist) = lamps[i];
            string where = Location5Strings.Get("loc." + (RoomOf(pos) ?? string.Empty)) ?? string.Empty;
            string hour = Geo.HourAt(Geo.HourOf(feet, pos, Look.Yaw));
            text += " " + (i == 0
                ? Location5Strings.F("f1.light", where, hour, Geo.Meters(dist)).Replace("  ", " ")
                : Location5Strings.F("f1.light_and", where, hour, Geo.Meters(dist)).Trim());
        }
        return text;
    }

    public string HeardOnly(Dialogue_3DText d, int index, string line)
    {
        if (d == null) return null;
        bool noSubs = false;
        try { noSubs = d.dontSubtitles; } catch { }
        if (!noSubs) return null;
        if (TextVisible(d)) return null;
        var feet = WorldRefs.FeetOrZero;
        Vector3 src = feet;
        try { var s = d.sounds?.audioSource; if (s != null) src = s.transform.position; } catch { }
        string hour = Geo.HourAt(Geo.HourOf(feet, src, Look.Yaw));
        int theme = -1;
        try { theme = (int)d.themeDialogue; } catch { }
        return Location5Strings.F(theme == 0 ? "heard.mita" : "heard.someone", hour);
    }

    private static bool TextVisible(Dialogue_3DText d)
    {
        var eyes = WorldRefs.Eyes;
        var cam = WorldRefs.CameraT;
        if (!eyes.HasValue || cam == null) return false;
        Vector3 p;
        try
        {
            var vis = d.transform.Find("Vis");
            var r = vis != null ? vis.GetComponent<Renderer>() : null;
            p = r != null ? r.bounds.center : d.transform.position;
        }
        catch { return false; }
        var dir = p - eyes.Value;
        float dist = dir.magnitude;
        if (dist > 10f) return false;
        try { if (Vector3.Angle(cam.forward, dir) > 50f) return false; } catch { return false; }
        return Sight.Clear(eyes.Value, p, d.gameObject);
    }

    public void CollectWorldTexts(List<WorldText> list)
    {
        var play = O.Go(SpritePlay);
        if (play != null && O.Active(SpritePlay))
        {
            list.Add(new WorldText
            {
                Key = "play",
                Prefix = S("text.play"),
                Text = S("text.play_t"),
                Position = RendererCenter(play, new Vector3(11.25f, 1.21f, -8.53f)),
                Go = play,
                StableSeconds = 0.3f,
                ReadDistance = 6f,
            });
        }

        var afraid = AfraidGroup();
        var afraidOn = ActiveChildren(afraid);
        if (afraidOn.Count > 0)
        {
            var center = Vector3.zero;
            foreach (var c in afraidOn) center += c.position;
            center /= afraidOn.Count;
            list.Add(new WorldText
            {
                Key = "afraid",
                Prefix = S("text.afraid"),
                Text = Counted(S("text.afraid_t"), SeenCount("afraid", afraidOn, 8f)),
                Position = center,
                Go = afraid.gameObject,
                StableSeconds = 0.7f,
                ReadDistance = 8f,
                ReadDuringAnimation = true,
                CustomVisible = () => AnyReadable(afraidOn, 8f),
            });
        }

        var find = Q(3, "Text FindMe");
        var findOn = ActiveChildren(find != null ? find.transform : null);
        foreach (var room in new[] { "salon", "sypialnia" })
        {
            var mine = findOn.Where(c => RoomOf(c.position) == room).ToList();
            if (mine.Count == 0) continue;
            var feet = WorldRefs.FeetOrZero;
            var near = mine.OrderBy(c => (c.position - feet).sqrMagnitude).First();
            list.Add(new WorldText
            {
                Key = "find:" + room,
                Prefix = S("text.find"),
                Text = Counted(S("text.find_t"), SeenCount("find:" + room, mine, 8f)),
                Position = near.position,
                Go = near.gameObject,
                StableSeconds = 0.3f,
                ReadDistance = 8f,
                CustomVisible = () => AnyReadable(mine, 8f),
            });
        }
    }

    private readonly Dictionary<string, int> _textsSeen = new(StringComparer.Ordinal);

    private int SeenCount(string key, List<Transform> items, float dist)
    {
        int now = 0;
        foreach (var c in items)
        {
            try
            {
                if (c == null || !WorldRefs.Alive(c)) continue;
                if (WorldTextWatcher.Readable(new WorldText { Position = c.position, Go = c.gameObject, ReadDistance = dist })) now++;
            }
            catch { }
        }
        _textsSeen.TryGetValue(key, out int seen);
        if (now > seen) { seen = now; _textsSeen[key] = seen; }
        return seen;
    }

    private static string Counted(string text, int n)
    {
        if (n <= 1 || !Settings.SameTextsOnce.Value) return text;
        return Location5Strings.F("text.count", text, n);
    }

    private static List<Transform> ActiveChildren(Transform root)
    {
        var list = new List<Transform>();
        if (root == null) return list;
        try
        {
            if (!root.gameObject.activeInHierarchy) return list;
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c != null && c.gameObject.activeInHierarchy) list.Add(c);
            }
        }
        catch { }
        return list;
    }

    private static bool AnyReadable(List<Transform> items, float dist)
    {
        foreach (var c in items)
        {
            try
            {
                if (c == null || !WorldRefs.Alive(c)) continue;
                if (WorldTextWatcher.Readable(new WorldText { Position = c.position, Go = c.gameObject, ReadDistance = dist })) return true;
            }
            catch { }
        }
        return false;
    }

    internal static Vector3 RendererCenter(GameObject go, Vector3 fallback)
    {
        try
        {
            var r = go.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : go.transform.position;
        }
        catch { return fallback; }
    }

    internal bool MirrorInView(out float dist, out float angle)
    {
        dist = -1f; angle = -1f;
        var go = O.Go(Mirror);
        var eyes = WorldRefs.Eyes;
        var cam = WorldRefs.CameraT;
        if (go == null || !eyes.HasValue || cam == null) return false;
        Vector3 p;
        try { p = go.transform.position; } catch { return false; }
        var d = p - eyes.Value;
        dist = d.magnitude;
        try { angle = Vector3.Angle(cam.forward, d); } catch { return false; }
        if (dist > 4f) return false;
        if (angle > 40f)
        {
            Vector3 f, h = d;
            try { f = cam.forward; } catch { return false; }
            f.y = 0f; h.y = 0f;
            if (dist > 1.6f || f.sqrMagnitude < 1e-6f || h.sqrMagnitude < 1e-6f || Vector3.Angle(f, h) > 35f) return false;
        }
        if (eyes.Value.z < p.z + 0.1f) return false;
        return Sight.Clear(eyes.Value, p, go);
    }

    internal bool StrangeBodyShown()
    {
        var body = Q(2, StrangeBody + "/Body");
        if (body == null) return false;
        try
        {
            if (!body.activeInHierarchy) return false;
            var r = body.GetComponent<Renderer>();
            return r != null && r.enabled;
        }
        catch { return false; }
    }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public void TickBeats() => _beats.Tick();

    public void CarryOverBeats() => _beats.CarryOver();

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public bool IsBookkeepingZone(Collider c)
    {
        try { return c != null && c.gameObject.name.StartsWith("TriggerRoom ", StringComparison.Ordinal); }
        catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => Location5Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Location5Furniture.Roots;

    public GameObject FindObject(string path)
    {
        var go = O.Go(path);
        if (go != null) return go;
        if (path != null && path.EndsWith("/Bedroom Wardrobe", StringComparison.Ordinal)) return O.Go(Location5Furniture.WardrobeMoved);
        return null;
    }
}
#endif
