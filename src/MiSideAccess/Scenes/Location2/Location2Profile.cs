using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.Scenes.Location2;

internal sealed class Location2Profile : ISceneProfile
{
    private const int CutAt = 0;

    public int BuildIndex => SceneKind.SecondLocationIndex;
    public bool HasWalking => true;

    private readonly Dictionary<string, Transform> _cache = new();
    private Transform _root;
    private readonly List<DoorDef> _doors;
    private readonly List<IPuzzle> _puzzles;
    private readonly Location2Beats _beats;
    private readonly List<SpriteRenderer_TextureLanguage> _signs = new();
    private float _signsAt = float.NegativeInfinity;

    internal readonly DoorDef DoorMainBedroom, DoorBedroomToilet, DoorKitchenMain;

    internal readonly DoorDef DoorCorridorKitchen;

#if FULL
    internal const string FrontDoorPath = "House/HouseGame Tamagotchi/House/Door Exit";
#else
    internal const string FrontDoorPath = "House/HouseGame Tamagotchi/House/DoorPhysic Exit";
#endif

    internal bool FrontDoorUsable()
    {
#if FULL
        var go = Go(FrontDoorPath);
        if (go == null) return false;
        try
        {
            var oi = go.GetComponent<ObjectInteractive>();
            return oi != null && oi.enabled && oi.active;
        }
        catch { return false; }
#else
        return false;
#endif
    }

    internal bool FrontDoorTried()
    {
#if FULL
        var go = Go(FrontDoorPath);
        if (go == null) return false;
        try { return go.GetComponent<ObjectInteractive>() == null; }
        catch { return false; }
#else
        return false;
#endif
    }

    public Location2Profile()
    {
        DoorMainBedroom = new DoorDef { PathSuffix = "DoorPhysic Main-Bedroom", RoomA = "sypialnia", RoomB = "salon", Center = new Vector3(-4.148f, 0f, 0.6f), Normal = Vector3.right };
        DoorBedroomToilet = new DoorDef { PathSuffix = "DoorPhysic Bedroom-Toilet", RoomA = "łazienka", RoomB = "sypialnia", Center = new Vector3(-11.15f, 0f, 0.6f), Normal = Vector3.right };
        DoorKitchenMain = new DoorDef { PathSuffix = "DoorPhysic Kitchen-Main", RoomA = "salon", RoomB = "kuchnia", Center = new Vector3(5.152f, 0f, 0.6f), Normal = Vector3.right };
        _doors = new List<DoorDef> { DoorMainBedroom, DoorBedroomToilet, DoorKitchenMain };
#if FULL
        DoorCorridorKitchen = new DoorDef { PathSuffix = "DoorPhysic Kitchen-Corridor", RoomA = "korytarz", RoomB = "kuchnia", Center = new Vector3(5.152f, 0f, 0.6f), Normal = Vector3.right };
        _doors.Add(DoorCorridorKitchen);
#endif
        _puzzles = new List<IPuzzle> { new NeedListPuzzle(this), new ScannerPuzzle(this), new SocketsPuzzle(this) };
        _beats = new Location2Beats(this);
    }

    public void Reset()
    {
        _cache.Clear();
        _root = null;
        _signs.Clear();
        _signsAt = float.NegativeInfinity;
        _signsLogged = false;
        _signLogged.Clear();
        _portalWord = false;
#if FULL
        _letterL = null;
#endif
        _beats.Reset();
    }

    private Transform Root
    {
        get
        {
            if (_root != null && WorldRefs.Alive(_root)) return _root;
            try
            {
                var w = GlobalTag.world;
                _root = w != null ? w.transform : null;
            }
            catch { _root = null; }
            return _root;
        }
    }

    internal GameObject Go(string rel)
    {
        if (_cache.TryGetValue(rel, out var t) && t != null && WorldRefs.Alive(t)) return t.gameObject;
        var r = Root;
        if (r == null) return null;
        try { t = r.Find(rel); } catch { t = null; }
        if (t != null) _cache[rel] = t; else _cache.Remove(rel);
        return t != null ? t.gameObject : null;
    }

    internal bool Active(string rel)
    {
        var go = Go(rel);
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    internal bool Exists(string rel) => Go(rel) != null;

    internal Vector3 PosOf(string rel, Vector3 fallback)
    {
        var go = Go(rel);
        if (go == null) return fallback;
        try
        {
            var c = go.GetComponent<Collider>();
            return c != null ? c.bounds.center : go.transform.position;
        }
        catch { return fallback; }
    }

    internal const string Table = "House/Table MehMita";
    private const string WallDoor = "House/HouseGame Tamagotchi/House/Kitchen/KitchenWallDoor";
    internal const string Corridor = "Quests/Quest 4 Corridor/Corridor";
    internal const string ScreenCanvas = "Acts/Act General/InterfaceScreen/Canvas";

    internal bool CorridorOn => Active(Corridor);

    internal float CorridorEndX()
    {
        var exit = Go(Corridor + "/CorridorExit/DoorPosition") ?? Go(Corridor + "/CorridorExit");
        try { if (exit != null && WorldRefs.Alive(exit)) return exit.transform.position.x; } catch { }
        return 5.15f;
    }

    internal bool ZoneArmed(string rel)
    {
        var go = Go(rel);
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

    private const string PortalFirst = "Quests/Quest 2 Portal/TriggerPortal";
    private const string PortalSecond = "Quests/Quest Finish/TriggerPortal";

    internal string ArmedPortal() => ZoneArmed(PortalSecond) ? PortalSecond : ZoneArmed(PortalFirst) ? PortalFirst : null;

    public string RoomOf(Vector3 p)
    {
        if (p.z > -0.7f && p.z < 1.8f && p.x > -11.15f && CorridorOn && p.x < Mathf.Max(5.15f, CorridorEndX() + 0.4f)) return "korytarz";
        if (p.x < -11.15f) return "łazienka";
        if (p.x < -4.15f) return "sypialnia";
        if (p.x < 5.15f) return "salon";
        return "kuchnia";
    }

    public RoomInfo Room(string key)
    {
        if (key == null) return null;
        string forms = Location2Strings.Get("room." + key);
        if (forms == null) return null;
        var f = forms.Split('|');
        return new RoomInfo { Key = key, Nominative = f[0], Genitive = f.Length > 1 ? f[1] : f[0], Instrumental = f.Length > 2 ? f[2] : f[0] };
    }

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom)
    {
        if (door == DoorBedroomToilet && CorridorOn) return Location2Strings.Get("t.bathroom_door");
        return null;
    }

    private static readonly string[] InteractiveKeys =
    {
        "WireButtonStart/ButtonStart", "Scanner/ButtonScanner", "GiveItems/Pencil", "GiveItems/Spoon", "GiveItems/Scrunchy",
        "ItemTake Spoon", "ItemTake Pencil", "ItemTake Bow", "Electrical panel/Door", "Scarf/Door", "Fridge/DoorDown",
        "ItemTake BataryServer", "BlockBatary 1", "BlockBatary 2", "BlockBatary 3", "BlockBatary 4",
#if FULL
        "House/Door Exit", "Quest 5/InteractiveChars",
#endif
    };

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var k in InteractiveKeys)
            if (colliderPath.EndsWith(k, StringComparison.Ordinal)) return Location2Strings.Get("oi." + k);
        if (colliderPath.Contains("Pumpkin") || componentPath.Contains("Pumpkin")) return Location2Strings.Get("oi.Pumpkin");
        return null;
    }

    public string ItemName(string itemObjectName) => Location2Strings.Get("item." + itemObjectName) ?? itemObjectName;

    public string Plural(string itemName, int n)
    {
        string polishName = itemName;
        foreach (var kv in Location2Strings.T)
        {
            if (!kv.Key.StartsWith("item.", StringComparison.Ordinal)) continue;
            if (string.Equals(Location2Strings.Get(kv.Key), itemName, StringComparison.Ordinal)) { polishName = kv.Value; break; }
        }
        string forms = Location2Strings.Get("forms." + polishName);
        if (!Lang.HasAllForms(forms)) return null;
        return Lang.Count(n, forms);
    }

    public void AddTargets(List<Target> list)
    {
        foreach (var t in list)
            if (t.Kind == TargetKind.Interactive && t.Path != null && Glows(t.Path)) t.Glows = true;

        bool table = Active(Table);
        if (table && Active(Table + "/PortativeMonitor/Screen"))
        {
            var go = Go(Table + "/PortativeMonitor/Screen");
            list.Add(State("screen", "t.screen", go, "sypialnia", worldText: "screen"));
        }
        if (Active(Table + "/Canvas3D/Text Need"))
            list.Add(State("list", "t.list", Go(Table + "/Canvas3D"), "sypialnia", describe: _puzzles.OfType<NeedListPuzzle>().First().Describe, pos: new Vector3(-7.29f, 1.39f, 2.98f)));
        if (Active("Quests/Quest 1 Start/GiveItems"))
        {
            var sc = _puzzles.OfType<ScannerPuzzle>().First();
            list.Add(State("scanner", "t.scanner", Go(Table + "/Scanner"), "sypialnia", describe: sc.Describe, pos: new Vector3(-8.5f, 1.0f, 2.15f)));
        }
        var sockets = _puzzles.OfType<SocketsPuzzle>().First();
        if (table && sockets.Active)
            list.Add(State("sockets", "t.sockets", Go(Table + "/BlockBatary 3"), "sypialnia", describe: sockets.Describe, pos: new Vector3(-7.6f, 0.9f, 2.5f)));

        string portal = ArmedPortal();
        var platformFootprint = PlatformFootprint();
        if (table && portal == null && Active(Table + "/Portal"))
        {
            var platform = State("platform", "t.platform", Go(Table + "/Portal"), "sypialnia", describe: PlatformState, pos: new Vector3(-5.58f, 0.3f, 2.42f));
            platform.Footprint = platformFootprint;
            list.Add(platform);
        }
        if (portal != null)
        {
            var zoneGo = Go(portal);
            Collider zone = null;
            try { zone = zoneGo?.GetComponent<Collider>(); } catch { }
            if (!_portalWord)
            {
                string screen = ScreenText();
                if (screen != null && screen.IndexOf("portal", StringComparison.OrdinalIgnoreCase) >= 0) _portalWord = true;
            }
            list.Add(new Target
            {
                Key = "l2:portal",
                Group = TargetGroup.Passages,
                Kind = TargetKind.Zone,
                Name = Location2Strings.Get(_portalWord ? "t.portal" : "t.portal_plain"),
                Go = zoneGo,
                Zone = zone,
                Pos = () => zone != null && WorldRefs.Alive(zone) ? zone.bounds.center : new Vector3(-5.58f, 0.71f, 2.38f),
                Room = "sypialnia",
                Describe = PlatformState,
                Path = "Quests/.../TriggerPortal",
                Footprint = platformFootprint,
            });
        }

        var chibi = Go("House/HouseGame Tamagotchi/House/Bedroom/ChibiAnita");
        if (chibi != null && chibi.activeInHierarchy && FigurineAlive(chibi))
            list.Add(State("figurine", "t.figurine", chibi, "sypialnia", describe: () => Location2Strings.Get("d.figurine")));

        if (Active("Acts/Act General/Recorder"))
            list.Add(State("recorder", "t.recorder", Go("Acts/Act General/Recorder"), "salon", describe: () => Location2Strings.Get("d.recorder")));

        if (Active("Quests/Quest 4 Corridor/MitasHand"))
            list.Add(State("hand", "t.hand", Go("Quests/Quest 4 Corridor/MitasHand"), "kuchnia", describe: () => Location2Strings.Get("d.hand"), pos: new Vector3(8.96f, 1.37f, -3.15f)));

        AddSigns(list);

        if (CorridorOn)
        {
            list.Add(new Target
            {
                Key = "l2:corridor_signs",
                Group = TargetGroup.Things,
                Kind = TargetKind.Sign,
                Name = Location2Strings.Get("t.corridor_signs"),
                Go = Go(Corridor + "/Textes"),
                Pos = () => (WorldRefs.Feet ?? Vector3.zero) + Vector3.up * 1.5f,
                Surrounds = true,
                Room = "korytarz",
                Describe = () => Location2Strings.Get("d.corridor_signs"),
            });
            var exit = Go(Corridor + "/CorridorExit/DoorPosition") ?? Go(Corridor + "/CorridorExit");
            var endDoor = DoorKitchenMain;
#if FULL
            endDoor = DoorCorridorKitchen;
            try
            {
                var dgo = Go(Corridor + "/CorridorExit/DoorPosition/DoorPhysic Kitchen-Corridor");
                if (dgo != null && WorldRefs.Alive(dgo)) endDoor.Center = new Vector3(dgo.transform.position.x, 0f, 0.6f);
            }
            catch { }
#endif
            list.Add(new Target
            {
                Key = "l2:corridor_end",
                Group = TargetGroup.Passages,
                Kind = TargetKind.Moving,
                Name = Location2Strings.Get("t.corridor_end"),
                Go = exit,
                Pos = () =>
                {
                    float x = 5f;
                    try { if (exit != null && WorldRefs.Alive(exit)) x = exit.transform.position.x; } catch { }
                    return new Vector3(x, 1.0f, 0.6f);
                },
                Door = endDoor,
                Room = "korytarz",
            });
        }
#if FULL
        list.RemoveAll(t => t.Kind == TargetKind.Door && t.Door == DoorCorridorKitchen);
        AddFullTargets(list);
#endif

        var wallDoor = Go(WallDoor);
        if (wallDoor != null && wallDoor.activeInHierarchy)
        {
            list.Add(new Target
            {
                Key = "l2:wall_door",
                Group = TargetGroup.Passages,
                Kind = TargetKind.FakeDoor,
                Name = Location2Strings.Get("t.wall_door"),
                Go = wallDoor,
                Box = new Box3(new Vector3(7.18f, 0f, 5.92f), new Vector3(8.42f, 2.71f, 6.0f)),
                Room = "kuchnia",
                Describe = () => Location2Strings.Get("d.wall_door"),
                Path = WallDoor,
            });
        }

        var front = Go(FrontDoorPath);
        if (front != null && front.activeInHierarchy && !CorridorOn && !FrontDoorUsable())
        {
            Collider fc = null;
            try { fc = front.GetComponent<Collider>(); } catch { }
            list.Add(new Target
            {
                Key = "l2:front_door",
                Group = TargetGroup.Passages,
                Kind = TargetKind.FakeDoor,
                Name = Location2Strings.Get("t.front_door"),
                Go = front,
                Col = fc,
                Room = "salon",
                Describe = () => Location2Strings.Get("d.front_door"),
            });
        }

        var girl = Go("Acts/Act General/Mita Old");
        if (girl != null && girl.activeInHierarchy)
        {
            var body = Go("Acts/Act General/Mita Old/MitaPerson Old") ?? Go(Corridor + "/CorridorExit/MitaPerson Old") ?? girl;
            Collider gc = null;
            try { gc = body.GetComponent<Collider>(); } catch { }
            Vector3 gp = gc != null ? gc.bounds.center : body.transform.position;
            string girlRoom = RoomOf(gp);
            try
            {
                var corr = Go(Corridor);
                if (CorridorOn && corr != null && body.transform.IsChildOf(corr.transform)) girlRoom = "korytarz";
            }
            catch { }
            list.Add(new Target
            {
                Key = "l2:girl",
                Group = TargetGroup.Characters,
                Kind = TargetKind.Character,
                Name = Location2Strings.Get("t.girl"),
                Go = body,
                Col = gc,
                Room = girlRoom,
                Describe = () => Location2Strings.Get("d.girl"),
            });
        }
    }

#if FULL
    internal const string TableStart = Table + "/Canvas3D/Start";
    internal const string FridgeDoorUp = "House/HouseGame Tamagotchi/House/Kitchen/Fridge/DoorUp";

    private void AddFullTargets(List<Target> list)
    {
        if (Active(TableStart) && !Active(Table + "/Canvas3D/Text Need"))
            list.Add(State("table_sign", "t.table_sign", Go(Table + "/Canvas3D"), "sypialnia", describe: () => TableStartText(), worldText: "table_start", pos: new Vector3(-7.29f, 1.39f, 2.98f)));
    }

    internal string TableStartText()
    {
        try { var tx = Go(TableStart)?.GetComponent<Text>(); return tx == null ? null : TextOf(tx); } catch { return null; }
    }

    internal string FridgeLetters()
    {
        var door = Go(FridgeDoorUp);
        if (door == null) return null;
        var letters = new List<(string L, float Y, float Z)>();
        try
        {
            foreach (var c in door.GetComponentsInChildren<Transform>(false))
            {
                if (c == null) continue;
                string n = c.name;
                if (!n.StartsWith("ToyChar", StringComparison.Ordinal) || n.EndsWith(" Pos", StringComparison.Ordinal)) continue;
                var p = c.position;
                if (p.y < 1.0f) continue;
                letters.Add((n.Substring(n.Length - 1), p.y, p.z));
            }
        }
        catch { return null; }
        if (letters.Count == 0) return null;
        letters.Sort((a, b) => b.Y.CompareTo(a.Y));
        var rows = new List<List<(string L, float Y, float Z)>>();
        foreach (var x in letters)
        {
            var row = rows.LastOrDefault();
            if (row != null && Math.Abs(row[0].Y - x.Y) < 0.04f) row.Add(x);
            else rows.Add(new List<(string, float, float)> { x });
        }
        return string.Join(" ", rows.Select(r => string.Concat(r.OrderByDescending(x => x.Z).Select(x => x.L))));
    }

    private Transform _letterL;

    internal bool FridgeLettersFallen()
    {
        try
        {
            if (_letterL == null || !WorldRefs.Alive(_letterL))
            {
                _letterL = null;
                var go = Go(FridgeDoorUp + "/ToyChar L");
                if (go != null) _letterL = go.transform;
            }
            return _letterL != null && _letterL.gameObject.activeInHierarchy && _letterL.position.y < 0.6f;
        }
        catch { return false; }
    }
#endif

    private Target State(string id, string nameKey, GameObject go, string room, Func<string> describe = null, string worldText = null, Vector3? pos = null)
    {
        Collider c = null;
        try { c = go?.GetComponent<Collider>(); } catch { }
        var fixedPos = pos;
        return new Target
        {
            Key = "l2:" + id,
            Group = TargetGroup.Things,
            Kind = TargetKind.State,
            Name = Location2Strings.Get(nameKey),
            Go = go,
            Col = fixedPos.HasValue ? null : c,
            Pos = fixedPos.HasValue ? () => fixedPos.Value : null,
            Room = room,
            Describe = describe,
            WorldTextKey = worldText,
        };
    }

    private static bool FigurineAlive(GameObject chibi)
    {
        try
        {
            var a = chibi.GetComponent<AnitaStatLife>();
            return a != null && a.enabled;
        }
        catch { return false; }
    }

    internal Box3? PlatformFootprint()
    {
        try
        {
            var go = Go(Table + "/Portal");
            if (go == null || !go.activeInHierarchy) return null;
            var c = go.GetComponent<Collider>();
            if (c == null || !c.enabled) return null;
            var b = Geo.BoxOf(c.bounds);
            var s = b.Size;
            return s.x > 0.1f && s.z > 0.1f && s.x < 3f && s.z < 3f ? b : null;
        }
        catch { return null; }
    }

    private string PlatformState()
    {
        return Active(Table + "/Portal/PortalStack/ParticleCircle") ? Location2Strings.Get("d.platform_alive") : Location2Strings.Get("d.platform_still");
    }

    private void RefreshSigns()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _signsAt < 3f && _signs.Count > 0) return;
        _signsAt = now;
        _signs.Clear();
        int handle = SceneKind.ActiveHandle;
        try
        {
            foreach (var s in Resources.FindObjectsOfTypeAll<SpriteRenderer_TextureLanguage>())
            {
                if (s == null) continue;
                try { if (s.gameObject.scene.handle != handle) continue; } catch { continue; }
                _signs.Add(s);
            }
        }
        catch (Exception ex) { ModLog.Verbose("SIGNS", ex.Message); }
        if (!_signsLogged && Settings.DevWalkRun.Value)
        {
            _signsLogged = true;
            var sb = new System.Text.StringBuilder();
            sb.Append($"napisów-obrazków w scenie: {_signs.Count}");
            foreach (var sg in _signs.Take(8))
            {
                try
                {
                    var go = sg.gameObject;
                    var sr = go.GetComponent<SpriteRenderer>();
                    sb.Append($"; {sg.nameTexture} aktywny={go.activeInHierarchy} renderer={(sr == null ? "brak" : sr.enabled + " alfa " + sr.color.a.ToString("F2"))}");
                }
                catch (Exception ex) { sb.Append("; błąd " + ex.GetType().Name); }
            }
            ModLog.Line("SIGNS", sb.ToString());
        }
    }
    private bool _signsLogged;
    private readonly HashSet<string> _signLogged = new();
    private bool _portalWord;

    private static readonly (string Path, string Texture)[] KnownSigns =
    {
        ("Acts/Act 1/Sprite WeTogether", "Hello"),
        ("Acts/Act 2/Sprite WhoAreYou", "WhoAreYou"),
        ("Quests/Quest 3/Sprite Cysm", "Dys"),
        ("Quests/Quest 3/Sprite Play", "Play"),
    };

    private IEnumerable<(GameObject Go, string Path, string Text)> VisibleSigns()
    {
        RefreshSigns();
        var seen = new HashSet<IntPtr>();
        foreach (var (rel, tex) in KnownSigns)
        {
            var go = Go(rel);
            if (go == null) continue;
            bool show;
            try
            {
                var sr = go.GetComponent<SpriteRenderer>();
                show = go.activeInHierarchy && (sr == null || sr.enabled);
                if (go.activeInHierarchy && Settings.DevWalkRun.Value && _signLogged.Add(rel))
                    ModLog.Line("SIGNS", $"{tex}: aktywny, renderer {(sr == null ? "brak" : (sr.enabled ? "włączony" : "wyłączony") + ", alfa " + sr.color.a.ToString("F2"))}");
            }
            catch (Exception ex) { ModLog.Verbose("SIGNS", rel + ": " + ex.Message); continue; }
            seen.Add(go.Pointer);
            if (show) yield return (go, UiText.PathOf(go), SignText(tex));
        }
        foreach (var s in _signs)
        {
            try { if (!WorldRefs.Alive(s) || seen.Contains(s.gameObject.Pointer)) continue; } catch { continue; }
            if (!WorldRefs.Alive(s)) continue;
            GameObject go;
            string name;
            try
            {
                go = s.gameObject;
                if (!go.activeInHierarchy) continue;
                name = s.nameTexture;
                var sr = go.GetComponent<SpriteRenderer>();
                if (sr != null && (!sr.enabled || sr.color.a < 0.2f)) continue;
            }
            catch { continue; }
            string path = UiText.PathOf(go);
            if (path.Contains("Corridor/Textes")) continue;
            yield return (go, path, SignText(name));
        }
    }

    internal static string SignText(string textureName)
    {
        string game = GameRefs.GameLanguage;
        bool known = string.Equals(game, "Polish", StringComparison.OrdinalIgnoreCase)
                     || (Lang.Code == Lang.En && string.Equals(game, "English", StringComparison.OrdinalIgnoreCase));
        string t = Location2Strings.Get("sign." + textureName);
        if (t == null) return Location2Strings.Get("sign.handwritten");
        return known ? t : Location2Strings.Get("sign.handwritten");
    }

    private void AddSigns(List<Target> list)
    {
        foreach (var (go, path, text) in VisibleSigns())
        {
            Vector3 p;
            try { p = go.transform.position; } catch { continue; }
            list.Add(new Target
            {
                Key = "l2:sign:" + path,
                Group = TargetGroup.Things,
                Kind = TargetKind.Sign,
                Name = Location2Strings.Get("t.sign"),
                Go = go,
                Pos = () => p,
                Room = RoomOf(p),
                WorldTextKey = "sign:" + path,
                Path = path,
            });
        }
    }

    public void CollectWorldTexts(List<WorldText> list)
    {
        if (Active(Table))
        {
            string screen = ScreenText();
            var go = Go(Table + "/PortativeMonitor/Screen");
            list.Add(new WorldText
            {
                Key = "screen",
                Prefix = Location2Strings.Get("text.screen"),
                Text = screen,
                Position = PosOf(Table + "/PortativeMonitor/Screen", new Vector3(-8.53f, 1.18f, 2.76f)),
                Go = go,
                StableSeconds = 0.6f,
                ReadDistance = 6f,
            });
        }

        if (Active(Table + "/Canvas3D/Text Need"))
        {
            list.Add(new WorldText
            {
                Key = "list",
                Prefix = Location2Strings.Get("text.list"),
                Text = _puzzles.OfType<NeedListPuzzle>().First().Text(),
                Position = new Vector3(-7.29f, 1.39f, 2.98f),
                Go = Go(Table + "/Canvas3D"),
                StableSeconds = 0.3f,
                ReadDistance = 6f,
            });
        }

#if FULL
        if (Active(TableStart) && !Active(Table + "/Canvas3D/Text Need"))
        {
            string start = TableStartText();
            if (!string.IsNullOrEmpty(start))
                list.Add(new WorldText
                {
                    Key = "table_start",
                    Prefix = Location2Strings.Get("text.table_sign"),
                    Text = start,
                    Position = new Vector3(-7.29f, 1.39f, 2.98f),
                    Go = Go(Table + "/Canvas3D"),
                    StableSeconds = 0.3f,
                    ReadDistance = 6f,
                });
        }
        string letters = FridgeLetters();
        if (!string.IsNullOrEmpty(letters))
            list.Add(new WorldText
            {
                Key = "fridge_letters",
                Prefix = Location2Strings.Get("text.fridge_letters"),
                Text = letters,
                Position = new Vector3(9.53f, 1.73f, -1.33f),
                Go = Go(FridgeDoorUp),
                StableSeconds = 0.3f,
                ReadDistance = 3.5f,
            });
#endif

        const string panel = "House/HouseGame Tamagotchi/House/Main/Electrical panel/Canvas";
        if (Active(panel))
        {
            string low = null;
            try { low = UiText.Collapse(Go(panel + "/Text")?.GetComponent<Text>()?.text ?? string.Empty); } catch { }
            if (!string.IsNullOrEmpty(low))
                list.Add(new WorldText
                {
                    Key = "display",
                    Prefix = Location2Strings.Get("text.display"),
                    Text = low,
                    Position = new Vector3(1.39f, 1.40f, 4.46f),
                    Go = Go("House/HouseGame Tamagotchi/House/Main/Electrical panel"),
                    ReadDistance = 4f,
                });
        }

        foreach (var (signGo, path, text) in VisibleSigns())
        {
            Vector3 p;
            try { p = signGo.transform.position; } catch { continue; }
            list.Add(new WorldText
            {
                Key = "sign:" + path,
                Prefix = Location2Strings.Get("text.sign"),
                Text = text,
                Position = p,
                Go = signGo,
                StableSeconds = 0.2f,
            });
        }
    }

    internal string ScreenText()
    {
        var canvas = Go(ScreenCanvas);
        if (canvas == null) return null;
        var parts = new List<(int Order, string Name, string Text)>();
        try
        {
            if (!canvas.activeInHierarchy) return null;
            var tr = canvas.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                var panel = tr.GetChild(i);
                if (!panel.gameObject.activeInHierarchy || !panel.name.StartsWith("Location", StringComparison.Ordinal)) continue;
                foreach (var t in panel.GetComponentsInChildren<Text>(false))
                {
                    if (t == null || !t.enabled) continue;
                    string s = TextOf(t);
                    if (string.IsNullOrWhiteSpace(s)) continue;
                    parts.Add((Order(t.gameObject.name, t.transform.parent?.name), t.gameObject.name, s));
                }
            }
        }
        catch (Exception ex) { ModLog.Verbose("SCREEN", ex.Message); return null; }
        if (parts.Count == 0) return null;
        parts.Sort((a, b) => a.Order.CompareTo(b.Order));

        var outParts = new List<string>();
        for (int i = 0; i < parts.Count; i++)
        {
            string s = parts[i].Text;
            if (parts[i].Name == "Text Version" && i + 1 < parts.Count && parts[i + 1].Name == "Text Number")
            {
                s = s + " " + parts[i + 1].Text;
                i++;
            }
            outParts.Add(s);
        }
        var sb = new System.Text.StringBuilder();
        foreach (var part in outParts)
        {
            string q = part.Trim();
            if (q.Length == 0) continue;
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(q);
            char last = q[q.Length - 1];
            if (last != '.' && last != '!' && last != '?') sb.Append('.');
        }
        return sb.ToString();
    }

    private static int Order(string name, string parent)
    {
        switch (name)
        {
            case "Text Error": case "Text Ready": case "Text Start": return 0;
            case "Text Quest": case "Text Loading": case "Text Quest 2": case "Text Quest NoFound": case "Text Quest Found": return 10;
            case "Text Number NoFound": case "Text Number Found": return 11;
            case "Text Version": return 20;
            case "Text Number": return 21;
            case "Text NEED": case "Text Need": return 30;
        }
        if (name.EndsWith("/4", StringComparison.Ordinal) || name.Contains("/4")) return 40;
        return 50;
    }

    internal static string TextOf(Text t)
    {
        string s = null;
        try
        {
            var loc = t.GetComponent<Localization_UIText>();
            if (loc != null && !string.IsNullOrEmpty(loc.NameFile))
                s = GameText.Of(loc);
        }
        catch { }
        if (string.IsNullOrWhiteSpace(s) || UiText.IsMissingTranslation(s))
        {
            try { s = t.text; } catch { s = null; }
        }
        s = UiText.Collapse(Story.DialogueReader.Clean(s ?? string.Empty));
        if (s.Length == 0 || UiText.IsPrefabPlaceholder(s)) return null;
        return UiText.NormalizeCase(s);
    }

    public string DescribeExtra(Target t)
    {
        string p = t.Path ?? string.Empty;
        if (t.Kind == TargetKind.Interactive)
        {
            if (p.EndsWith("WireButtonStart/ButtonStart"))
                return ButtonWaiting("Interactive ButtonMeh") ? Location2Strings.Get("d.button_waiting") : Location2Strings.Get("d.button_idle");
            if (p.EndsWith("Scanner/ButtonScanner"))
                return ButtonWaiting("Interactive Scanned Good") || Active("Quests/Quest 1 Start/Interactive Scanned Bed")
                    ? Location2Strings.Get("d.button_waiting") : Location2Strings.Get("d.button_idle");
            if (p.EndsWith("ItemTake Spoon") && HintGlows("Spoon")) return Location2Strings.Get("d.glows");
            if (p.EndsWith("ItemTake Pencil") && HintGlows("Pencil")) return Location2Strings.Get("d.glows");
            if (p.EndsWith("ItemTake Bow") && HintGlows("Bow")) return Location2Strings.Get("d.glows");
            if (p.EndsWith("ItemTake BataryServer")) return Location2Strings.Get("d.battery_glow");
            if (p.EndsWith("Electrical panel/Door") && Active("House/HouseGame Tamagotchi/House/Main/Electrical panel/Canvas")) return Location2Strings.Get("d.panel_low");
            if (p.EndsWith("Fridge/DoorDown") && Active("Quests/Quest 5/Flys")) return Location2Strings.Get("d.flies");
            for (int i = 1; i <= 4; i++)
                if (p.EndsWith("BlockBatary " + i)) return _puzzles.OfType<SocketsPuzzle>().First().SocketState(i);
        }
        if (t.Kind == TargetKind.Door && t.Door == DoorMainBedroom && Active("Quests/Quest 1 Start/PointerDoor"))
            return Location2Strings.Get("d.door_arrow");
        return null;
    }

    private bool ButtonWaiting(string interactiveName)
    {
        foreach (var q in new[] { "Quests/Quest 1 Start/", "Quests/Quest 2 Portal/", "Quests/Quest Finish/" })
            if (Active(q + interactiveName + "/Audio ButtonWait")) return true;
        return false;
    }

    internal bool Glows(string path) =>
        (path.EndsWith("ItemTake Spoon") && HintGlows("Spoon"))
        || (path.EndsWith("ItemTake Pencil") && HintGlows("Pencil"))
        || (path.EndsWith("ItemTake Bow") && HintGlows("Bow"))
        || path.EndsWith("ItemTake BataryServer");

    private bool HintGlows(string item)
    {
#if FULL
        string rel = "Acts/Act 1/Item" + item + "/HintItem " + item;
        if (!Active(rel)) return false;
        try
        {
            var ps = Go(rel)?.GetComponent<ParticleSystem>();
            return ps == null || ps.isPlaying;
        }
        catch { return true; }
#else
        return Active("Acts/Act 1/HintItem " + item);
#endif
    }

    public IReadOnlyList<IPuzzle> Puzzles => _puzzles;

    public void TickBeats() => _beats.Tick();

    public int CoverageCut()
    {
        if (CutAt == 1 && Active("Quests/Quest 3")) return 1;
        if (CutAt == 2 && Active("Quests/Quest 4 Corridor")) return 2;
        return 0;
    }

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => Location2Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Location2Furniture.Roots;

    public GameObject FindObject(string path) => Go(path);
}
