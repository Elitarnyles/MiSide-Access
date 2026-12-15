#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.House;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiSideAccess.Scenes.Location17;

internal sealed class Location17Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.TwelfthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    internal readonly Location17Kettle Kettle;
    internal readonly Location17Lever Lever;
    internal readonly Location17Pumpkins Pumpkins;
    private readonly Gameplay.IMinigame[] _minigames;
    private readonly List<DoorDef> _doors;
    internal readonly DoorDef DBedToilet, DBedMain, DMainKitchen, DExit;
    private readonly CharacterDef _mitaDef;
    private readonly List<CharacterDef> _chars;

    internal static string S(string key) => Location17Strings.Get(key);
    private static string F(string key, params object[] a) => Location17Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    public Location17Profile()
    {
        var d = HouseCommon.CreateDoors();
        DBedMain = HouseXform.Scene19.Door(d.MainBedroom);
        DBedToilet = HouseXform.Scene19.Door(d.BedroomToilet);
        DMainKitchen = HouseXform.Scene19.Door(d.KitchenMain);
        DExit = new DoorDef { PathSuffix = "DoorCage Exit/DoorPhysic", RoomA = "salon", RoomB = "dzwignie", Center = new Vector3(-33.72f, 12f, -112.8f), Normal = Vector3.back };
        _doors = new List<DoorDef> { DBedToilet, DBedMain, DMainKitchen, DExit };
        Kettle = new Location17Kettle(this);
        Lever = new Location17Lever(this);
        Pumpkins = new Location17Pumpkins(this);
        _minigames = new Gameplay.IMinigame[] { Kettle, Lever, Pumpkins };
        _mitaDef = new CharacterDef
        {
            Key = "mita",
            NameOf = () => S("t.mita"),
            Present = () => MitaBody() != null,
            Feet = () => { var b = MitaBody(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
            Body = MitaBody,
            Activity = MitaActivity,
            NoTalkOf = () => S("a.no_talk"),
        };
        _chars = new List<CharacterDef> { _mitaDef };
    }

    public void Reset()
    {
        O.Reset();
        Kettle.Reset();
        Lever.Reset();
        Pumpkins.Reset();
        _mp = null;
        _mpAt = float.NegativeInfinity;
        _mitaUse = null;
        _walkSince = -1f;
        _scenesLogged = 0;
        _scenesAt = -1f;
        _asideUntil = -1f;
        _asideScoped = false;
        _exitSeen = false;
        _playerClip = _mitaClip = null;
        _mitaClipAt = float.NegativeInfinity;
        _wakeupSeen = false;
        _rooms = null;
        _leverZoneDone = false;
        _openSeen = _passageOpen = false;
        _wonAt = -1f;
        _thresholdBand = true;
        _enteredAt = Now;
        _asideCheckAt = -1f;
        PathPlanner.IgnoreForeignScenes = false;
    }

    internal bool Active(string rel) => O.Active(rel);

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

    private MitaPerson _mp;
    private float _mpAt = float.NegativeInfinity;

    internal MitaPerson MitaP
    {
        get
        {
            if (_mp != null && WorldRefs.Alive(_mp)) return _mp;
            _mp = null;
            if (Now - _mpAt < 1f) return null;
            _mpAt = Now;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<MitaPerson>())
                    if (c != null && c.gameObject.scene.buildIndex == BuildIndex) { _mp = c; break; }
            }
            catch { }
            return _mp;
        }
    }

    internal GameObject MitaBody()
    {
        var mp = MitaP;
        if (mp == null) return null;
        try
        {
            var go = mp.animMita != null ? mp.animMita.gameObject : mp.gameObject;
            return go.activeInHierarchy ? go : null;
        }
        catch { return null; }
    }

    internal bool Q2 => O.Active(Location17Paths.Q2);

    private static readonly Vector3 Shutter = new(-33.67f, 13.5f, -120.0f);

    private Animator _rooms;
    private bool _openSeen, _passageOpen;
    private float _wonAt = -1f;

    private Animator RoomsAnim
    {
        get
        {
            if (_rooms == null || !WorldRefs.Alive(_rooms)) _rooms = O.Comp<Animator>(Location17Paths.Rooms) ?? O.Comp<Animator>(Location17Paths.RoomsMoved);
            return _rooms;
        }
    }

    private bool RoomsIn(string state)
    {
        try
        {
            var a = RoomsAnim;
            if (a == null || !a.isActiveAndEnabled) return false;
            return a.GetCurrentAnimatorStateInfo(0).IsName(state) || (a.IsInTransition(0) && a.GetNextAnimatorStateInfo(0).IsName(state));
        }
        catch { return false; }
    }

    internal bool PassageOpen
    {
        get
        {
            if (_passageOpen) return true;
            if (!Lever.Won) return false;
            if (_wonAt < 0f) _wonAt = Now;
            try
            {
                var rooms = RoomsAnim;
                if (rooms != null)
                {
                    var st = rooms.GetCurrentAnimatorStateInfo(0);
                    bool opening = st.IsName("DoorMitaOpen");
                    if (opening) _openSeen = true;
                    if (_openSeen && (!opening || st.normalizedTime >= 0.99f)) _passageOpen = true;
                }
            }
            catch { }
            if (!_passageOpen && Now - _wonAt > 25f) _passageOpen = true;
            if (_passageOpen) ModLog.Line("L17", FormattableString.Invariant($"przejście za dźwigniami otwarte według {(_openSeen ? "animatora mechanizmu" : "czasu (25 s po wygranej)")}, {Now - _wonAt:F1} s po wygranej"));
            return _passageOpen;
        }
    }

    private static string PlayerClip()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
            return a?.animationStart?.name;
        }
        catch { return null; }
    }

    internal bool ExitAnim => PlayerClip()?.Contains("Next 2D") ?? false;

    private string _playerClip;
    private float _playerClipAt;

    private bool PlayerDoes(string clip, float after) => _playerClip == clip && Time.time - _playerClipAt >= after;

    private void PlayerClipTick()
    {
        string n = PlayerClip();
        if (n == _playerClip) return;
        _playerClip = n;
        _playerClipAt = Time.time;
    }

    private string _mitaClip;
    private float _mitaClipAt = float.NegativeInfinity;
    private bool _wakeupSeen;

    private string MitaClip
    {
        get
        {
            if (Now - _mitaClipAt < 0.1f) return _mitaClip;
            _mitaClipAt = Now;
            _mitaClip = null;
            try
            {
                var a = MitaP?.animMita;
                if (a == null || !a.isActiveAndEnabled) return null;
                var ci = a.IsInTransition(0) ? a.GetNextAnimatorClipInfo(0) : a.GetCurrentAnimatorClipInfo(0);
                _mitaClip = ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
            }
            catch { }
            return _mitaClip;
        }
    }

    private Location17_Teapot _teapot;

    private float BoilLeft
    {
        get
        {
            try
            {
                if (_teapot == null || !WorldRefs.Alive(_teapot)) _teapot = O.Comp<Location17_Teapot>(Location17Paths.TeapotObject);
                return _teapot != null ? _teapot.timeHot : -1f;
            }
            catch { return -1f; }
        }
    }

    public string RoomOf(Vector3 p)
    {
        if (p.y < 10f || p.y > 17f) return "dom";
        if (p.z < -112.75f && p.x > -39f && p.x < -28.5f) return p.z < -120.2f ? "przejscie" : "dzwignie";
        if (_thresholdBand && InThresholdBand(p)) return "sypialnia";
        return HouseXform.Scene19.RoomOfHouse(p);
    }

    private bool _thresholdBand = true;
    private float _enteredAt = -1f;

    internal static bool InThresholdBand(Vector3 p) => p.x > -21.99f && p.x < -21.19f && p.z > -109.6f && p.z < -107.4f;

    private void ThresholdBandTick()
    {
        if (!_thresholdBand) return;
        var f = WorldRefs.Feet;
        if (!f.HasValue) return;
        var p = f.Value;
        if (p.y < 10f || p.y > 17f) return;
        if (p.x >= -21.19f || p.x < -22.5f)
        {
            _thresholdBand = false;
            ModLog.Line("L17", FormattableString.Invariant($"pas progu łazienki wyłączony: gracz w {p.x:F2};{p.z:F2} ({(p.x >= -21.19f ? "głębiej w łazience" : "w głębi sypialni")})"));
        }
    }

    public RoomInfo Room(string key)
    {
        if (key == "dzwignie" || key == "przejscie" || key == "dom") return HouseCommon.Forms(key, S("room." + key));
        return HouseCommon.Room(key);
    }

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    private static bool Ends(string p, string rel)
    {
        if (p == null || rel == null) return false;
        string tail = LatinTail(rel);
        return tail.Length > 0 && (p.EndsWith("/" + tail, StringComparison.Ordinal) || p == tail);
    }

    private static readonly Dictionary<string, string> Tails = new(StringComparer.Ordinal);

    private static string LatinTail(string rel)
    {
        if (Tails.TryGetValue(rel, out var t)) return t;
        var parts = rel.Split('/');
        int i = parts.Length;
        while (i > 0 && parts[i - 1].All(ch => ch < 0x400)) i--;
        t = string.Join("/", parts.Skip(i));
        Tails[rel] = t;
        return t;
    }

    private bool Matches(Target t, string rel)
    {
        if (t == null) return false;
        var go = O.Go(rel);
        if (go == null) return false;
        try
        {
            if (t.Go != null && t.Go.Pointer == go.Pointer) return true;
            if (t.Oi != null && t.Oi.gameObject.Pointer == go.Pointer) return true;
            if (t.Col != null && t.Col.gameObject.Pointer == go.Pointer) return true;
        }
        catch { }
        return false;
    }

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (Ends(p, Location17Paths.LeverLeftFirst) || Ends(p, Location17Paths.LeverLeftAgain) || Ends(p, Location17Paths.LeverWith)) return S("oi.lever_left");
            if (Ends(p, Location17Paths.LeverRightFirst) || Ends(p, Location17Paths.LeverRightAgain)) return S("oi.lever_right");
            if (Ends(p, Location17Paths.Teapot)) return S("oi.teapot");
            if (Ends(p, Location17Paths.Coffee)) return S("oi.coffee");
            if (Ends(p, Location17Paths.TeapotUse)) return S("oi.teapot_use");
            if (Ends(p, Location17Paths.Spoon)) return S("oi.spoon");
            if (Ends(p, Location17Paths.MoreCoffee)) return S("oi.more_coffee");
            if (Ends(p, Location17Paths.Button) || Ends(p, Location17Paths.ButtonMoved)) return S("oi.button");
            if (Ends(p, Location17Paths.Pumpkins)) return Pumpkins.ListName;
            if (Ends(p, Location17Paths.Duck)) return S("oi.duck");
            if (Ends(p, Location17Paths.FlashMita)) return S("oi.flash");
            if (IsMitaUse(p)) return S("t.mita");
        }
        return null;
    }

    private static bool IsMitaUse(string p) => p != null && (p.Contains("Interactive TrySleep") || p.EndsWith("Interactive WakeUp", StringComparison.Ordinal) || p.EndsWith("Interactive TryWake", StringComparison.Ordinal));

    public string DescribeExtra(Target t)
    {
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        var p = t.Path;
        if (Ends(p, Location17Paths.LeverLeftFirst) || Ends(p, Location17Paths.LeverRightFirst)) return S("d.lever_first");
        if (Ends(p, Location17Paths.LeverLeftAgain) || Ends(p, Location17Paths.LeverRightAgain)) return S("d.lever_again");
        if (Ends(p, Location17Paths.LeverWith)) return S("d.lever_with");
        if (Ends(p, Location17Paths.Teapot)) return S("d.teapot");
        if (Ends(p, Location17Paths.Coffee)) return S("d.coffee");
        if (Ends(p, Location17Paths.TeapotUse)) return S("d.teapot_use");
        if (Ends(p, Location17Paths.Spoon)) return S("d.spoon");
        if (Ends(p, Location17Paths.MoreCoffeeDesk)) return S("d.more_coffee");
        if (Ends(p, Location17Paths.Button) || Ends(p, Location17Paths.ButtonMoved)) return S("d.button");
        if (Ends(p, Location17Paths.Pumpkins)) return Pumpkins.Describe();
        if (Ends(p, Location17Paths.Duck)) return S("d.duck");
        if (Ends(p, Location17Paths.FlashMita)) return S("d.flash");
        return null;
    }

    public string ItemName(string itemObjectName) => itemObjectName == "ItemCofee" ? S("item.coffee") : itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string SpeakerLabel(int theme) => theme == 11 ? S("t.mita") : null;

    public IReadOnlyList<CharacterDef> Characters => _chars;

    internal CharacterDef MitaDef => _mitaDef;

    private string MitaActivity()
    {
        if (MitaBody() == null) return null;
        if (Q2)
        {
            if (Usable(Location17Paths.WakeFallR) || Usable(Location17Paths.WakeFallL)) return S("a.floor");
            if (Usable(Location17Paths.WakeStand)) return S("a.stands_sleeps");
            if (O.Active(Location17Paths.WakeArmchair)) return S("a.armchair");
            if (Lever.Won) return S(MitaClip is "Mita Start Sit" or "Mita Sit Idle" ? "a.armchair" : MitaClip == "Mita Walk" ? "a.walks" : "a.at_lever");
            if (Usable(Location17Paths.LeverWith) || Lever.Active) return S("a.at_lever");
            return S("a.follows");
        }
        if (Usable(Location17Paths.WakeChair)) return S("a.chair_sleeps");
        if (O.Active(Location17Paths.GiveRoot) && !Usable(Location17Paths.GiveCoffee)) return S("a.talks");
        return S("a.sleeps_bed");
    }

    private Target _mitaUse;

    private static readonly string[] MitaUseOrder =
    {
        Location17Paths.WakeFallR, Location17Paths.WakeFallL, Location17Paths.WakeStand, Location17Paths.WakeChair, Location17Paths.GiveCoffee,
        Location17Paths.WakeBed, Location17Paths.WakeArmchair,
    };

    public Target CharacterUse(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(_mitaDef)) return null;
        var use = _mitaUse;
        return use != null && use.Alive ? use : null;
    }

    private Target MitaTarget()
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(t => t.Key == CharacterSight.KeyOf(_mitaDef)) ?? _mitaUse;
    }

    public void AddTargets(List<Target> list)
    {
        Target best = null;
        int bestRank = int.MaxValue;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            if (t.Kind != TargetKind.Interactive || !IsMitaUse(t.Path)) continue;
            list.RemoveAt(i);
            int rank = Array.FindIndex(MitaUseOrder, r => Matches(t, r));
            if (rank < 0) rank = 50;
            if (rank < bestRank) { bestRank = rank; best = t; }
        }
        _mitaUse = best;

        var body = MitaBody();
        if (body != null)
        {
            Collider col = null;
            try { foreach (var c in body.GetComponentsInChildren<Collider>()) if (c != null && !c.isTrigger) { col = c; break; } } catch { }
            Vector3 feet = Vector3.zero;
            try { feet = body.transform.position; } catch { }
            var b = body;
            list.Add(new Target
            {
                Key = CharacterSight.KeyOf(_mitaDef),
                Group = TargetGroup.Characters,
                Kind = TargetKind.Character,
                Name = _mitaDef.Name,
                Go = body,
                Col = col,
                Pos = () => { try { return b.transform.position + Vector3.up * 1.0f; } catch { return feet; } },
                Room = RoomOf(feet),
                Describe = () =>
                {
                    string a = MitaActivity();
                    return string.IsNullOrEmpty(a) ? S("d.mita") : S("d.mita") + " " + WalkNav.Capital(a) + ".";
                },
                Path = "(postać)",
            });
        }
    }

    public bool ThingVisible(Target t)
    {
        if (t?.Path != null && t.Path.EndsWith("FlashMita", StringComparison.Ordinal)) return SmallThings.SeenOnce(t, 3f, "mała rzecz");
        return true;
    }

    public IReadOnlyList<NoReturnPoint> NoReturnPoints => _noReturn ??= new[]
    {
        new NoReturnPoint { Id = "l17.nr_wake", Text = S("nr.wake"), Due = () => Usable(Location17Paths.WakeChair), FlashOnly = true },
    };

    private NoReturnPoint[] _noReturn;

    private static readonly (string A, string B)[] Links = { ("łazienka", "sypialnia"), ("sypialnia", "salon"), ("salon", "kuchnia"), ("salon", "dzwignie"), ("dzwignie", "przejscie") };

    private DoorDef DoorBetween(string a, string b)
    {
        foreach (var d in _doors)
            if ((d.RoomA == a && d.RoomB == b) || (d.RoomA == b && d.RoomB == a)) return d;
        return null;
    }

    private static string NextRoom(string from, string to)
    {
        var prev = new Dictionary<string, string> { [from] = null };
        var q = new Queue<string>();
        q.Enqueue(from);
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            if (c == to) break;
            foreach (var (a, b) in Links)
            {
                string n = a == c ? b : b == c ? a : null;
                if (n == null || prev.ContainsKey(n)) continue;
                prev[n] = c;
                q.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(to)) return null;
        string cur = to;
        while (prev[cur] != null && prev[cur] != from) cur = prev[cur];
        return cur;
    }

    private bool Locked(DoorDef d)
    {
        try { var c = Targets.DoorComp(d); return c != null && c.lockDoor; } catch { return false; }
    }

    private static GameWayGoal Wait(string key, string text, Vector3? lookAt = null)
    {
        var feet = WorldRefs.FeetOrZero;
        Vector3 look;
        if (lookAt.HasValue) look = lookAt.Value;
        else
        {
            float yaw = Look.Yaw * Mathf.Deg2Rad;
            look = feet + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 3f + Vector3.up * 1.5f;
        }
        return new GameWayGoal { Key = key, Point = feet, Radius = 5f, LookAt = look, ArrivedText = text };
    }

    internal static bool IsWaitKey(string key) => key != null && key.StartsWith("l17:way:wait", StringComparison.Ordinal);

    private GameWayGoal Toward(string want, string room, Func<GameWayGoal> final)
    {
        if (room == null || room == want || room == "dom") return final();
        if (room == "łazienka" && want != "łazienka" && InThresholdBand(WorldRefs.FeetOrZero)) room = "sypialnia";
        if (room == want) return final();
        string next = NextRoom(room, want);
        if (next == null) return final();
        var door = DoorBetween(room, next);
        if (door == null) return final();
        if (Locked(door)) return Wait("l17:way:wait_locked", S("way.wait_locked"), door.Center + Vector3.up * 1.2f);
        return new GameWayGoal { Key = "l17:way:door:" + door.PathSuffix, Point = door.ApproachPoint(room), Radius = 0.3f, Door = door, LookAt = door.Center + Vector3.up * 1.2f, ArrivedText = S("way.arrived_door") };
    }

    private Target FindTarget(string rel)
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Interactive && Matches(t, rel))
            ?? Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Interactive && Ends(t.Path, rel));
    }

    private static readonly (string Rel, Vector3 Stand)[] Stands =
    {
        (Location17Paths.Teapot, new Vector3(-40.99f, 12f, -106.43f)),
        (Location17Paths.Coffee, new Vector3(-40.99f, 12f, -106.43f)),
        (Location17Paths.TeapotUse, new Vector3(-40.99f, 12f, -106.43f)),
        (Location17Paths.Spoon, new Vector3(-40.99f, 12f, -106.43f)),
        (Location17Paths.LeverLeftFirst, new Vector3(-31.68f, 12f, -119.0f)),
        (Location17Paths.LeverRightFirst, new Vector3(-35.68f, 12f, -119.0f)),
        (Location17Paths.LeverWith, new Vector3(-31.68f, 12f, -119.0f)),
        (Location17Paths.Button, new Vector3(-33.67f, 12f, -123.6f)),
        (Location17Paths.ButtonMoved, new Vector3(-33.67f, 12f, -123.6f)),
    };

    private static Vector3 Toward(Vector3 obj, float dist)
    {
        var feet = WorldRefs.FeetOrZero;
        var d = new Vector3(feet.x - obj.x, 0f, feet.z - obj.z);
        if (d.sqrMagnitude < 0.0001f) return new Vector3(obj.x, feet.y, obj.z);
        d.Normalize();
        return new Vector3(obj.x + d.x * dist, feet.y, obj.z + d.z * dist);
    }

    private GameWayGoal UseGoal(string key, string rel, float radius = 0.6f)
    {
        var at = O.PosOf(rel, Vector3.zero);
        Vector3 point = Toward(at, 0.75f);
        foreach (var (r, s) in Stands) if (r == rel) { point = s; break; }
        return new GameWayGoal { Key = key, Point = point, Radius = radius, LookAt = at, Use = () => FindTarget(rel), ArrivedText = S("way.arrived_use") };
    }

    private GameWayGoal MitaGoal(string key)
    {
        var b = MitaBody();
        var feet = WorldRefs.FeetOrZero;
        Vector3 p = feet;
        try { if (b != null) p = b.transform.position; } catch { }
        return new GameWayGoal { Key = key, Point = Toward(p, 0.85f), Radius = 0.6f, LookAt = p + Vector3.up * 1.0f, Use = MitaTarget, ArrivedText = S("way.arrived_mita") };
    }

    private GameWayGoal ZoneGoal(string key, string rel)
    {
        if (!O.ZoneArmed(rel)) return null;
        Collider zone = null;
        try { zone = O.Go(rel)?.GetComponent<Collider>(); } catch { }
        if (zone == null) return null;
        Vector3 c;
        try { c = zone.bounds.center; } catch { return null; }
        return new GameWayGoal { Key = key, Point = new Vector3(c.x, 12f, c.z), Zone = zone, ArrivedText = S("way.arrived_zone") };
    }

    public GameWayGoal GameWay(string room)
    {
        var feet = WorldRefs.FeetOrZero;
        if (ExitAnim) return Wait("l17:way:wait_exit", S("way.wait_exit"));
        bool held = false;
        try { var pm = WorldRefs.PlayerMove; held = pm != null && pm.animationRun; } catch { }
        if (held || Kettle.Active) return Wait("l17:way:wait_game", S("way.wait_game"));

        var exit = ZoneGoal("l17:way:exit", Location17Paths.ZoneExit);
        if (exit != null) return Toward("dzwignie", room, () => exit);
        string button = Usable(Location17Paths.Button) ? Location17Paths.Button : Usable(Location17Paths.ButtonMoved) ? Location17Paths.ButtonMoved : null;
        if (button != null && (PassageOpen || !Lever.Won)) return Toward("dzwignie", room, () => UseGoal("l17:way:button", button, 0.6f));
        if (Lever.Won) return Wait("l17:way:wait_mechanism", S("way.wait_mechanism"), Shutter);
        if (Lever.Active) return Wait("l17:way:wait_count", S("way.wait_count"), new Vector3(-33.67f, 15.2f, -119.87f));
        if (Usable(Location17Paths.LeverWith)) return Toward("dzwignie", room, () => UseGoal("l17:way:lever_with", Location17Paths.LeverWith, 0.6f));
        if (Q2)
        {
            var lv = _leverZoneDone ? null : ZoneGoal("l17:way:zone_levers", Location17Paths.ZoneLevers);
            if (lv != null && !O.ZoneArmed(Location17Paths.ZoneSleep) && !ZoneFallArmed) return Toward("dzwignie", room, () => lv);
            if (Usable(Location17Paths.WakeStand)) return Toward("dzwignie", room, () => MitaGoal("l17:way:wake_stand"));
            var sl = ZoneGoal("l17:way:zone_sleep", Location17Paths.ZoneSleep);
            if (sl != null && !ZoneFallArmed) return Toward("dzwignie", room, () => sl);
            if (Usable(Location17Paths.WakeFallR) || Usable(Location17Paths.WakeFallL)) return Toward("salon", room, () => MitaGoal("l17:way:wake_fall"));
            if (ZoneFallArmed)
            {
                var r = ZoneGoal("l17:way:zone_fall", Location17Paths.ZoneFallR);
                var l = ZoneGoal("l17:way:zone_fall", Location17Paths.ZoneFallL);
                GameWayGoal z = r == null ? l : l == null ? r : (Flat(r.Point, feet) <= Flat(l.Point, feet) ? r : l);
                if (z != null) return Toward("salon", room, () => z);
            }
            if (lv != null) return Toward("dzwignie", room, () => lv);
            return Wait("l17:way:wait_mita", S("way.wait_mita"), MitaBody() != null ? MitaBody().transform.position + Vector3.up * 1.3f : (Vector3?)null);
        }
        if (Usable(Location17Paths.WakeChair)) return Toward("sypialnia", room, () => MitaGoal("l17:way:wake_chair"));
        if (Usable(Location17Paths.GiveCoffee)) return Toward("sypialnia", room, () => MitaGoal("l17:way:give"));
        if (O.Active(Location17Paths.GiveRoot)) return Wait("l17:way:wait_talk", S("way.wait_talk"), MitaBody() != null ? MitaBody().transform.position + Vector3.up * 1.3f : (Vector3?)null);
        if (O.Active(Location17Paths.CoffeeRoot))
        {
            if (Usable(Location17Paths.Spoon)) return Toward("kuchnia", room, () => UseGoal("l17:way:spoon", Location17Paths.Spoon, 0.8f));
            if (Usable(Location17Paths.TeapotUse)) return Toward("kuchnia", room, () => UseGoal("l17:way:teapot_use", Location17Paths.TeapotUse, 0.8f));
            if (Usable(Location17Paths.Coffee)) return Toward("kuchnia", room, () => UseGoal("l17:way:coffee", Location17Paths.Coffee, 0.8f));
            if (Usable(Location17Paths.Teapot)) return Toward("kuchnia", room, () => UseGoal("l17:way:teapot", Location17Paths.Teapot, 0.8f));
            if (O.Active(Location17Paths.CanUseTeapot))
            {
                float left = BoilLeft;
                if (left > 0f) return Toward("kuchnia", room, () => Wait("l17:way:wait_boil", F("way.wait_boil", Mathf.Max(1, Mathf.CeilToInt(left))), O.PosOf(Location17Paths.TeapotObject, new Vector3(-40.7f, 13.0f, -105.7f))));
            }
            return Wait("l17:way:wait_game", S("way.wait_game"));
        }
        if (O.Active(Location17Paths.WakeBedRoot))
        {
            if (Usable(Location17Paths.WakeBed)) return Toward("sypialnia", room, () => MitaGoal("l17:way:wake_bed"));
            return Wait("l17:way:wait_talk", S("way.wait_talk"), MitaBody() != null ? MitaBody().transform.position + Vector3.up * 0.8f : (Vector3?)null);
        }
        bool lf = Usable(Location17Paths.LeverLeftFirst), rf = Usable(Location17Paths.LeverRightFirst);
        if (lf || rf)
        {
            string rel = !rf ? Location17Paths.LeverLeftFirst : !lf ? Location17Paths.LeverRightFirst
                : Flat(O.PosOf(Location17Paths.LeverLeftFirst, Vector3.zero), feet) <= Flat(O.PosOf(Location17Paths.LeverRightFirst, Vector3.zero), feet) ? Location17Paths.LeverLeftFirst : Location17Paths.LeverRightFirst;
            return Toward("dzwignie", room, () => UseGoal("l17:way:lever_first", rel, 0.6f));
        }
        if (O.Active(Location17Paths.Q1) || Q2) return Wait("l17:way:wait_game", S("way.wait_game"));
        return null;
    }

    private bool ZoneFallArmed => O.ZoneArmed(Location17Paths.ZoneFallR) || O.ZoneArmed(Location17Paths.ZoneFallL);

    private bool _leverZoneDone;

    private void LeverZoneTick()
    {
        if (_leverZoneDone || !Q2) return;
        var z = O.Go(Location17Paths.ZoneLevers);
        Collider c = null;
        try { c = z != null && z.activeInHierarchy ? z.GetComponent<Collider>() : null; } catch { }
        if (c == null) return;
        try
        {
            var f = WorldRefs.FeetOrZero + Vector3.up * 0.3f;
            if ((c.ClosestPoint(f) - f).sqrMagnitude < 0.0025f) { _leverZoneDone = true; ModLog.Line("L17", "gracz w strefie sali z dźwigniami: dalej czekanie na postać"); }
        }
        catch { }
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private float _asideUntil = -1f;
    private bool _asideScoped;

    public bool AskStepAside(string who, Vector3 at)
    {
        var feetNow = WorldRefs.FeetOrZero;
        float dist = Flat(feetNow, at);
        if (dist > 0.9f) { ModLog.Line("L17", FormattableString.Invariant($"{who} na drodze marszu {dist:F2} m od gracza: za daleko, żeby gra ją odsunęła (do 0,9 m); bez prośby")); return false; }
        Location17_MitaWalk w = null;
        try
        {
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Location17_MitaWalk>())
                if (c != null && SceneKind.InLocation(c.gameObject)) { w = c; break; }
        }
        catch { }
        if (w == null) return false;
        try
        {
            if (!_asideScoped) _asideScoped = HandInputBridge.Scope(typeof(Location17_MitaWalk).GetMethod(nameof(Location17_MitaWalk.FixedUpdate)), "postać idąca za graczem (metoda fizyki prowadzenia)");
            try { Look.AimAt(at + Vector3.up * 0.2f); } catch { }
            HandInputBridge.EnsureInput();
            HandInputBridge.AxisName = "Vertical";
            HandInputBridge.AxisValue = 1f;
            _asideUntil = Now + 0.5f;
            _asideCheckAt = Now + 1.0f;
            try { var b = MitaBody(); _asideFrom = b != null ? b.transform.position : at; } catch { _asideFrom = at; }
            ModLog.Line("L17", FormattableString.Invariant($"{who} na drodze marszu {dist:F2} m od gracza: wzrok na postać i oś ruchu w przód w zakresie metody gry przez 0,5 s (postać może chodzić: {w.mitaCanWalk})"));
            return true;
        }
        catch (Exception ex) { ModLog.Call("Location17_MitaWalk (zejście z drogi)", ex); return false; }
    }

    private float _asideCheckAt = -1f;
    private Vector3 _asideFrom;

    private void AsideTick()
    {
        if (_asideCheckAt > 0f && Now >= _asideCheckAt)
        {
            _asideCheckAt = -1f;
            float moved = -1f;
            try { var b = MitaBody(); if (b != null) moved = Flat(b.transform.position, _asideFrom); } catch { }
            ModLog.Line("L17", FormattableString.Invariant($"odsunięcie postaci: po 1 s przesunięta o {moved:F2} m ({(moved >= 0.3f ? "zeszła z drogi" : "nie ruszyła")})"));
        }
        if (_asideUntil < 0f || Now < _asideUntil) return;
        _asideUntil = -1f;
        if (HandInputBridge.AxisName == "Vertical")
        {
            HandInputBridge.AxisName = null;
            if (!Kettle.Active && !Pumpkins.Active) HandInputBridge.ReleaseInput();
        }
    }

    private float _walkSince = -1f;
    private int _scenesLogged;
    private float _scenesAt = -1f;
    private bool _exitSeen;

    private static void Place(string id, string text) => SceneBeats.Once(id, text, maxReturns: 1);

    private static bool Due(string id) => !SceneBeats.HasFired(id);

    private static string Dir(string text, Vector3? at) => BeatDirection.Apply(text, at ?? default, noDirection: !at.HasValue);

    private Vector3? MitaAt => _mitaDef.Feet();

    private static void Important(string id, string text)
    {
        SceneBeats.Important(id, text);
    }

    private void LogScenes(string when)
    {
        var parts = new List<string>();
        bool foreign = false;
        try
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                parts.Add($"[{s.buildIndex}]{(s.isLoaded ? string.Empty : " (ładuje się)")}");
                if (s.isLoaded && s.buildIndex >= SceneKind.FirstGameplayIndex && s.buildIndex != BuildIndex && s.buildIndex != SceneKind.ThirteenthLocationIndex) foreign = true;
            }
        }
        catch { }
        ModLog.Line("L17-SCENES", $"{when}: scen {parts.Count}: {string.Join(" ", parts)}; inna scena rozgrywki wczytana: {foreign}; zderzacze innej sceny pomijane: {PathPlanner.IgnoreForeignScenes || foreign}");
        if (foreign && !PathPlanner.IgnoreForeignScenes)
        {
            PathPlanner.IgnoreForeignScenes = true;
            try { PathPlanner.Reset(); } catch { }
            ModLog.Line("L17-SCENES", "zderzacze innej sceny rozgrywki nie zasłaniają drogi (obronnie)");
        }
    }

    public void TickBeats()
    {
        float now = Now;
        AsideTick();
        PlayerClipTick();
        Pumpkins.Watch();
        LeverZoneTick();
        ThresholdBandTick();
        if (_scenesLogged == 0) { _scenesLogged = 1; _scenesAt = now; LogScenes("wejście"); }
        else if (_scenesLogged == 1 && now - _scenesAt > 12f) { _scenesLogged = 2; LogScenes("12 s po wejściu"); }
        else if (_scenesLogged == 2 && now - _scenesAt > 40f) { _scenesLogged = 3; LogScenes("40 s po wejściu"); }

        if (ExitAnim)
        {
            if (!_exitSeen) { _exitSeen = true; ModLog.Line("L17", "wyjście: animacja przejścia do następnej sceny"); }
            Important("l17.exit", S("b.exit"));
            return;
        }
        bool walk = GameplayGate.Mode == GameplayMode.Walk;
        if (walk && _walkSince < 0f) _walkSince = now;
        if (_walkSince >= 0f && now - _walkSince > 0.5f) Place("l17.start", S("b.start"));
        string room = Targets.PlayerRoom;
        if (room == "dzwignie" && !Q2) Place("l17.lever_room", S("b.lever_room"));
        if (PlayerDoes("Player Use Switch Left", 1f) || PlayerDoes("Player Use Switch Right", 1f)
            || (!O.Exists(Location17Paths.LeverLeftFirst) && !O.Exists(Location17Paths.LeverRightFirst) && O.Exists(Location17Paths.LeversFirstRoot)))
            Place("l17.lever_alone", S("b.lever_alone"));
        bool giving = O.Active(Location17Paths.GiveRoot);
        if (!giving && PlayerDoes("Player Try", 3f)) Place("l17.mita_peeks", S("b.mita_peeks"));
        if (room == "kuchnia") Place("l17.coffee_boxes", S("b.coffee_boxes"));
        if (PlayerDoes("Player Move Things", 7f)) Place("l17.make_coffee", S("b.make_coffee"));
        if (Usable(Location17Paths.TeapotUse)) Place("l17.boiled", S("b.boiled"));
        if (giving && PlayerDoes("Player Try", 8f)) Place("l17.mita_coffee", S("b.mita_coffee"));
        if (giving && Due("l17.mita_stretches") && MitaClip == "Mita Warmup") Place("l17.mita_stretches", S("b.mita_stretches"));
        if (Due("l17.mita_chair") && Usable(Location17Paths.WakeChair)) Place("l17.mita_chair", Dir(S("b.mita_chair"), MitaAt));
        if (Q2) Place("l17.mita_up", S("b.mita_up"));
        if (Due("l17.mita_falls"))
        {
            string fall = Usable(Location17Paths.WakeFallR) ? Location17Paths.WakeFallR : Usable(Location17Paths.WakeFallL) ? Location17Paths.WakeFallL : null;
            if (fall != null) Important("l17.mita_falls", Dir(S("b.mita_falls"), O.PosOf(fall, WorldRefs.FeetOrZero)));
        }
        if (Q2 && Due("l17.mita_gets_up"))
        {
            if (MitaClip == "Mita Wakeup") _wakeupSeen = true;
            else if (_wakeupSeen && MitaClip != null) Place("l17.mita_gets_up", S("b.mita_gets_up"));
        }
        if (Due("l17.mita_stands") && Usable(Location17Paths.WakeStand)) Important("l17.mita_stands", Dir(S("b.mita_stands"), MitaAt));
        if (Usable(Location17Paths.LeverWith)) Place("l17.mita_lever", S("b.mita_lever"));
        if (Lever.Won)
        {
            if (_wonAt < 0f) _wonAt = now;
            if (Due("l17.lever_win") && (RoomsIn("DoorMitaStart") || now - _wonAt > 1.5f)) Important("l17.lever_win", Dir(S("b.lever_win"), Shutter));
            if (Due("l17.mita_shutter") && RoomsIn("DoorMitaOpen")) Place("l17.mita_shutter", Dir(S("b.mita_shutter"), Shutter));
            if (Due("l17.mita_armchair") && MitaClip == "Mita Start Sit") Place("l17.mita_armchair", Dir(S("b.mita_armchair"), MitaAt));
        }
        if ((Usable(Location17Paths.Button) || Usable(Location17Paths.ButtonMoved)) && PassageOpen && !SceneBeats.HasFired("l17.passage_open"))
        {
            try { PathPlanner.Reset(); } catch { }
            try { Walk.GameWay.Reset(); } catch { }
            ModLog.Line("L17", "przejście za dźwigniami otwarte: kratownica i dalsza droga od nowa");
            Important("l17.passage_open", Dir(S("b.passage_open"), Shutter));
        }
        if (PlayerDoes("Button2DAction", 1.4f) || O.ZoneArmed(Location17Paths.ZoneExit)) Place("l17.wires", S("b.wires"));
        if (Q2 && !Lever.Won && MitaActivity() == S("a.follows"))
        {
            var b = MitaBody();
            try { if (b != null && Flat(b.transform.position, WorldRefs.FeetOrZero) > 5f) Place("l17.left_behind", S("b.left_behind")); } catch { }
        }
    }

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => Location17Lever.IsLeverHint(h);

    public bool SuppressReaction(out string reason)
    {
        reason = null;
        if (Kettle.Active) { reason = "czajnik albo mieszanie"; return true; }
        if (Lever.Active) { reason = "dźwignie z postacią"; return true; }
        if (ExitAnim) { reason = "wyjście do następnej sceny"; return true; }
        return false;
    }

    public bool QuietModeSentences => ExitAnim || Lever.Active;

    public string PauseExitNote => SaveNotice.FileSavedAt >= 0f || SaveNotice.SavedAt >= _enteredAt && _enteredAt > 0f ? S("pause.restart") : S("pause.before_save");


    public void CollectWorldTexts(List<WorldText> list) { }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => Location17Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => HouseCommon.RoomRoots;

    public GameObject FindObject(string path) => O.Go(path);
}
#endif
