#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location9;

internal sealed class Location9Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.NinthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    private readonly CharacterDef _small;
    private readonly List<CharacterDef> _characters;
    internal readonly Location9Bellows Bellows;

    internal const string SmallKey = "malutka";
    internal const string TriggerStart = "Quest/QuestRoom 1/TriggerStart";
    internal const string Build = "World/Room/Build/";
    internal const string General = "Quest/General/";

    internal static string S(string key) => Location9Strings.Get(key);

    internal static string RingWas, RingNow;

    public Location9Profile()
    {
        _small = new CharacterDef
        {
            Key = SmallKey,
            NameOf = () => S("t.small"),
            Present = () => SmallGo() != null,
            Feet = () => { var go = SmallRoot(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
            Body = SmallGo,
            Activity = SmallActivity,
            NoTalkOf = () => S("a.no_talk"),
        };
        _characters = new List<CharacterDef> { _small };
        Bellows = new Location9Bellows(this);
    }

    public void Reset()
    {
        O.Reset();
        _named = false;
        _small.NameOf = () => S("t.small");
        _smallRoot = _smallBody = null;
        _nma = null;
        _anim = null;
        _searchAt = float.NegativeInfinity;
        _talk = null;
        _lastKind = null;
        _nopes = 0;
        _walkSince = -1f;
        _ringAt = float.NegativeInfinity;
        _bigLive = false;
        _keyLive = false;
        _useKeyClicked = false;
        Array.Clear(_marksWere);
        _marksGoneAt = float.NegativeInfinity;
        Bellows.Reset();
    }

    private bool _named;
    private Transform _smallRoot, _smallBody;
    private UnityEngine.AI.NavMeshAgent _nma;
    private Animator _anim;
    private float _searchAt = float.NegativeInfinity;

    private void FindSmall()
    {
        if (_smallRoot != null && WorldRefs.Alive(_smallRoot) && _smallBody != null && WorldRefs.Alive(_smallBody)) return;
        float now = Time.realtimeSinceStartup;
        if (now - _searchAt < 1f) return;
        _searchAt = now;
        var r = O.Root;
        if (r == null) return;
        try
        {
            for (int i = 0; i < r.childCount; i++)
            {
                var c = r.GetChild(i);
                var nma = c.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (nma == null) continue;
                for (int j = 0; j < c.childCount; j++)
                {
                    var b = c.GetChild(j);
                    var a = b.GetComponent<Animator>();
                    if (a == null) continue;
                    _smallRoot = c;
                    _smallBody = b;
                    _nma = nma;
                    _anim = a;
                    ModLog.Line("L9", "malutka postać znaleziona po agencie nawigacji i animatorze");
                    return;
                }
            }
        }
        catch { }
    }

    internal GameObject SmallRoot()
    {
        FindSmall();
        var t = _smallRoot;
        try { return t != null && WorldRefs.Alive(t) && t.gameObject.activeInHierarchy && SceneKind.InLocation(t.gameObject) ? t.gameObject : null; } catch { return null; }
    }

    internal GameObject SmallGo()
    {
        if (SmallRoot() == null) return null;
        var t = _smallBody;
        try { return t != null && WorldRefs.Alive(t) && t.gameObject.activeInHierarchy ? t.gameObject : null; } catch { return null; }
    }

    internal string ClipName
    {
        get
        {
            if (SmallGo() == null) return null;
            try
            {
                var a = _anim;
                if (a == null || !a.isActiveAndEnabled) return null;
                var ci = a.GetCurrentAnimatorClipInfo(0);
                if (ci == null || ci.Length == 0) return null;
                var best = ci[0];
                for (int i = 1; i < ci.Length; i++) if (ci[i].weight > best.weight) best = ci[i];
                return best.clip != null ? best.clip.name : null;
            }
            catch { return null; }
        }
    }

    private bool Walking
    {
        get
        {
            if (SmallRoot() == null) return false;
            try { return _nma != null && _nma.enabled && _nma.velocity.magnitude > 0.03f; } catch { return false; }
        }
    }

    internal static string ClipKind(string clip)
    {
        if (string.IsNullOrEmpty(clip)) return null;
        if (clip.Contains("Check")) return "search";
        if (clip.Contains("Nope") || clip.Contains("Shake")) return "nope";
        if (clip.Contains("ShowKey")) return "found";
        if (clip.Contains("OpenDoor")) return "door";
        if (clip.Contains("Cart")) return "cart";
        if (clip.Contains("PointerWood")) return "point_wood";
        if (clip.Contains("Pointer")) return "point_cart";
        if (clip.Contains("UseWood")) return "wood";
        if (clip.Contains("OpenCup")) return "cup";
        if (clip.Contains("Sit")) return "sit";
        if (clip.Contains("Button") || clip.Contains("Click")) return "button";
        if (clip.Contains("HandsUp")) return "hands";
        return null;
    }

    private string SmallActivity()
    {
        if (SmallGo() == null) return null;
        string basic;
        if (Walking) basic = S("a.small_walks");
        else
        {
            string kind = ClipKind(ClipName);
            if (kind == "point_wood" && IronInCart()) kind = "point_pipe";
            basic = kind != null ? S("a.small_" + kind) ?? S("a.small_stands") : S("a.small_stands");
        }
        if (TalkIconShown) basic += ", " + S("a.small_talk");
        return basic;
    }

    private void TickName()
    {
        if (_named) return;
        int hint = 0;
        try { var w = WorldRefs.World; hint = w != null ? w.indexHint : 0; } catch { }
        if (hint < 1) return;
        _named = true;
        _small.NameOf = () => S("t.small_named");
        ModLog.Line("DLG3D-LABEL", "malutka postać ma od teraz imię z celu gry");
        Targets.MarkDirty("imię postaci");
    }

    public string SpeakerLabel(int theme) => theme == 4 ? (_named ? S("t.small_named") : S("t.small_unnamed")) : null;

    public IReadOnlyList<CharacterDef> Characters => _characters;

    private Target _talk;

    public Target CharacterUse(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(_small)) return null;
        return _talk != null && _talk.Usable ? _talk : null;
    }

    public (float Min, float Max)? CharacterApproach(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(_small)) return null;
        return O.ZoneArmed(TriggerStart) ? (0.45f, 0.8f) : null;
    }

    public Vector3? CharacterFront(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(_small)) return null;
        return O.ZoneArmed(TriggerStart) ? Vector3.forward : null;
    }

    internal bool TalkIconShown => O.Active("Icon QuestMita") || O.Active("Quest/QuestEnding +/Icon QuestMita");

    public string RoomOf(Vector3 p) => p.x > -12.8f && p.x < -5.4f && p.z > -23.2f && p.z < -13.4f ? "pokoj" : null;

    public RoomInfo Room(string key) => key == "pokoj" ? new RoomInfo { Key = key, Nominative = S("room.pokoj"), Genitive = S("room.pokoj.gen"), Instrumental = S("room.pokoj.ins") } : null;

    public IReadOnlyList<DoorDef> Doors => Array.Empty<DoorDef>();

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.EndsWith("Build/ShelvesTumb", StringComparison.Ordinal)) return S("oi.shelves");
            if (p.EndsWith("Build/LongTumb", StringComparison.Ordinal)) return S("oi.longtumb");
            if (p.EndsWith("Build/Tumb", StringComparison.Ordinal)) return S("oi.tumb");
            if (p.EndsWith("Build/Scarf", StringComparison.Ordinal)) return S("oi.scarf");
            if (p.Contains("CartPivot")) return S("oi.cart");
            if (p.EndsWith("Build/Woods", StringComparison.Ordinal)) return S("oi.woods");
            if (p.Contains("Build/Blowood")) return S("oi.blowood");
            if (p.EndsWith("BigButton", StringComparison.Ordinal)) return S("oi.bigbutton");
            if (p.EndsWith("CageLockKey", StringComparison.Ordinal)) return S("oi.key");
            if (p.EndsWith("Interactive UseKey", StringComparison.Ordinal)) return S("oi.lock");
            if (p.EndsWith("Interactive OpenLock", StringComparison.Ordinal) || p.EndsWith("Interactive Open", StringComparison.Ordinal)) return S("oi.door");
            if (p.Contains("FlashMita")) return S("oi.flash");
            if (p.Contains("QuestEnding +")) return S("oi.talk");
        }
        return null;
    }

    private static readonly (string Suffix, string Mark)[] Minis =
    {
        ("Build/Tumb", "ExclamationMark Tumb"),
        ("Build/Scarf", "ExclamationMark Scarf"),
        ("Build/LongTumb", "ExclamationMark LongTumb"),
        ("Build/ShelvesTumb", "ExclamationMark Shelves"),
    };

    private bool MarkShown(string mark)
    {
        string rel = "Quest/QuestRoom 1/" + mark;
        if (!O.Active(rel)) return false;
        var em = O.Go(rel + "/Exclamation mark");
        try { return em == null || em.activeInHierarchy; } catch { return true; }
    }

    public string DescribeExtra(Target t)
    {
        if (t?.Path == null || t.Kind != TargetKind.Interactive) return null;
        string p = t.Path;
        foreach (var (suffix, mark) in Minis)
            if (p.EndsWith(suffix, StringComparison.Ordinal)) return S("d.mini") + (MarkShown(mark) ? " " + S("d.mark") : string.Empty);
        if (p.Contains("CartPivot")) return S("d.cart");
        if (p.EndsWith("Build/Woods", StringComparison.Ordinal)) return S("d.woods");
        if (p.Contains("Build/Blowood")) return S("d.blowood");
        if (p.EndsWith("BigButton", StringComparison.Ordinal)) return S("d.bigbutton");
        if (p.EndsWith("CageLockKey", StringComparison.Ordinal)) return S("d.key");
        if (p.EndsWith("Interactive UseKey", StringComparison.Ordinal)) return S("d.lock");
        if (p.EndsWith("Interactive OpenLock", StringComparison.Ordinal) || p.EndsWith("Interactive Open", StringComparison.Ordinal)) return S("d.door");
        return null;
    }

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        if (t.Path.Contains("FlashMita")) return SmallThings.SeenOnce(t, 3f, "mała rzecz");
        return true;
    }

    public IReadOnlyList<NoReturnPoint> NoReturnPoints => _noReturn ??= new[]
    {
        new NoReturnPoint
        {
            Id = "l9.nr_exit", Text = S("nr.exit"),
            Due = () =>
            {
                if (!OiLive(General + "Interactive Open") || OiLive(General + "Interactive UseKey")) return false;
                var d = O.Go("DoorExit");
                if (d == null) return false;
                var f = WorldRefs.FeetOrZero;
                var p = d.transform.position;
                float dx = f.x - p.x, dz = f.z - p.z;
                return dx * dx + dz * dz < 2.5f * 2.5f;
            },
        },
    };

    private NoReturnPoint[] _noReturn;

    public float? ReachFor(Target t)
    {
        var oi = t?.Oi;
        if (oi == null) return null;
        try
        {
            float df = oi.distanceFloor;
            if (df <= 1.05f) return null;
            return Mathf.Min(df - 0.1f, 1.4f);
        }
        catch { return null; }
    }

    public string ItemName(string itemObjectName) => itemObjectName != null && itemObjectName.Contains("Key") ? S("item.key") : itemObjectName;

    public string HandItemName(string objectName) => objectName != null && objectName.Contains("Key") ? S("item.key") : null;

    public string Plural(string itemName, int n) => null;

    public void AddTargets(List<Target> list)
    {
        _talk = null;
        bool doorThing = false;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            if (t.Kind != TargetKind.Interactive || t.Path == null) continue;
            if (t.Path.Contains("QuestEnding +")) { _talk = t; list.RemoveAt(i); continue; }
            if (t.Path.EndsWith("Interactive OpenLock", StringComparison.Ordinal) || t.Path.EndsWith("Interactive Open", StringComparison.Ordinal)) doorThing = true;
        }

        var body = SmallGo();
        if (body != null)
        {
            var root = SmallRoot();
            Vector3 feet = Vector3.zero;
            try { feet = root.transform.position; } catch { }
            list.Add(new Target
            {
                Key = CharacterSight.KeyOf(_small),
                Group = TargetGroup.Characters,
                Kind = TargetKind.Character,
                Name = _small.Name,
                Go = body,
                Pos = () => { try { return SmallRoot().transform.position + Vector3.up * 0.15f; } catch { return feet; } },
                Room = "pokoj",
                Describe = () =>
                {
                    string a = null;
                    try { a = SmallActivity(); } catch { }
                    return string.IsNullOrEmpty(a) ? S("d.small") : S("d.small") + " " + WalkNav.Capital(a) + ".";
                },
                Path = _small.Key,
            });
        }

        if (!doorThing)
        {
            var door = O.Go("DoorExit");
            bool on = false;
            try { on = door != null && door.activeInHierarchy; } catch { }
            if (on)
            {
                Collider col = null;
                try { col = door.GetComponentInChildren<Collider>(); } catch { }
                list.Add(new Target
                {
                    Key = "l9:door",
                    Group = TargetGroup.Passages,
                    Kind = TargetKind.FakeDoor,
                    Name = S("oi.door"),
                    Go = door,
                    Col = col,
                    Pos = () => new Vector3(-7.28f, 1.1f, -22.2f),
                    Room = "pokoj",
                    Describe = () => S("d.door_locked"),
                    Path = "(drzwi bez przejścia)",
                });
            }
        }
    }

    public GameWayGoal GameWay(string room)
    {
        if (room != "pokoj" || !O.ZoneArmed(TriggerStart)) return null;
        Collider zone = null;
        try { zone = O.Go(TriggerStart)?.GetComponent<Collider>(); } catch { }
        if (zone == null) return null;
        return new GameWayGoal { Key = "l9:way:start", Point = new Vector3(-9.6f, 0f, -20.7f), Zone = zone, LookAt = new Vector3(-8.84f, 0.9f, -21.4f) };
    }

    public bool HintOptional(Interface_KeyHint_Key h)
    {
        try { string k = h?.nameKey; return k != null && k.Equals("Q", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    public string HintNote(Interface_KeyHint_Key h) => Bellows.IsHint(h) ? S("bellows.note") : null;

    public bool SuppressReaction(out string reason)
    {
        if (Bellows.Holding) { reason = "miech: każde E to dmuchnięcie"; return true; }
        float now = Time.realtimeSinceStartup;
        bool miniUsed = false;
        try
        {
            var sel = Walk.WalkNav.Selected;
            miniUsed = sel?.Path != null && Minis.Any(m => sel.Path.EndsWith(m.Suffix, StringComparison.Ordinal)) && now - Walk.ReactionWatcher.LastUseAt < 6f;
        }
        catch { }
        float since = Math.Min(now - _marksGoneAt, miniUsed ? 0f : float.MaxValue);
        if (miniUsed || since < 5f || (since < 15f && (Walking || ClipKind(ClipName) == "search")))
        {
            reason = "wybór mebla: postać idzie do niego albo w nim szuka (opis zdarzenia mówi, co widać)";
            return true;
        }
        reason = null;
        return false;
    }

    private readonly bool[] _marksWere = new bool[4];
    private float _marksGoneAt = float.NegativeInfinity;

    private void TickMarks(float now)
    {
        for (int i = 0; i < Minis.Length && i < _marksWere.Length; i++)
        {
            bool on = MarkShown(Minis[i].Mark);
            if (_marksWere[i] && !on) { _marksGoneAt = now; ModLog.Line("L9", $"wykrzyknik zgasł ({i + 1} z {Minis.Length}): gra przyjęła wybór mebla"); }
            _marksWere[i] = on;
        }
    }

    private string _lastKind;
    private int _nopes;
    private float _walkSince = -1f;
    private float _ringAt = float.NegativeInfinity;
    private bool _bigLive, _keyLive, _useKeyClicked;

    private static string Dir(string text, GameObject go)
    {
        try { return go != null ? BeatDirection.Apply(text, go.transform.position) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private bool IronInCart()
    {
        var cart = O.Go(Build + "CartPivot/Cart");
        if (cart == null) return false;
        try
        {
            if (!cart.activeInHierarchy) return false;
            var t = cart.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c != null && c.name.StartsWith("Ingot", StringComparison.Ordinal) && c.gameObject.activeInHierarchy) return true;
            }
        }
        catch { }
        return false;
    }

    private static bool PlayerDoes(string part)
    {
        if (PlayerClipContains(part)) return true;
        try
        {
            var a = WorldRefs.PlayerMove?.animPerson;
            if (a == null || !a.isActiveAndEnabled) return false;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            string clip = ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
            return clip != null && clip.Contains(part);
        }
        catch { return false; }
    }

    internal bool OiLive(string path)
    {
        var go = O.Go(path);
        if (go == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            foreach (var oi in go.GetComponents<ObjectInteractive>()) if (oi != null && oi.enabled && oi.active) return true;
            return false;
        }
        catch { return false; }
    }

    public void TickBeats()
    {
        float now = Time.realtimeSinceStartup;
        TickName();
        Bellows.Tick();
        TickRing(now);
        TickMarks(now);

        if (Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk)
        {
            if (_walkSince < 0f) _walkSince = now;
            if (now - _walkSince > 0.5f) SceneBeats.Once("l9.start", S("b.start"));
        }

        if (MarkShown("ExclamationMark Tumb") || MarkShown("ExclamationMark Shelves")) SceneBeats.Once("l9.marks", S("b.marks"));

        string clip = ClipName;
        string kind = ClipKind(clip);
        if (kind != _lastKind)
        {
            _lastKind = kind;
            switch (kind)
            {
                case "search": SceneBeats.Once("l9.search." + clip, S("b.search")); break;
                case "nope": SceneBeats.Once("l9.nope." + (++_nopes), S("b.nope")); break;
                case "found": SceneBeats.Once("l9.found", S("b.found")); break;
                case "door": SceneBeats.Once("l9.door", S("b.door")); break;
                case "cart": SceneBeats.Once("l9.cart", Dir(S("b.cart"), SmallRoot())); break;
                case "wood": SceneBeats.Once("l9.wood", S("b.wood")); break;
                case "sit": SceneBeats.Once("l9.sit", S("b.sit")); break;
                case "cup": SceneBeats.Once("l9.cup", Dir(S("b.cup"), O.Go(Build + "CageLockKey"))); break;
                case "button": SceneBeats.Once("l9.button", S("b.button")); break;
            }
            if (kind != null) ModLog.Verbose("L9", $"postać: klip {clip} ({kind})");
        }

        if (!SceneBeats.HasFired("l9.pour") && PlayerDoes("TakeCart")) SceneBeats.Once("l9.pour", S("b.pour"));
        if (!SceneBeats.HasFired("l9.take_woods") && PlayerDoes("TakeWoods")) SceneBeats.Once("l9.take_woods", S("b.take_woods"));

        bool big = OiLive(Build + "Table/BigButton");
        if (_bigLive && !big) SceneBeats.Once("l9.press", S("b.press"));
        _bigLive = big;
        bool key = OiLive(Build + "CageLockKey");
        if (key && !_keyLive) SceneBeats.Once("l9.key", S("b.key"));
        _keyLive = key;
        if (TalkIconShown) SceneBeats.Once("l9.talk_icon", S("b.talk_icon"));
        if (OiLive(General + "Interactive Open") && !OiLive(General + "Interactive UseKey")) SceneBeats.Once("l9.unlock", S("b.unlock"));
    }

    private void TickRing(float now)
    {
        if (now - _ringAt < 3f) return;
        _ringAt = now;
        string was = ReadText(General + "AnimationRing NextVersion/AnimationRing/Canvas/Panel/VersionWas/Text");
        string nw = ReadText(General + "AnimationRing NextVersion/AnimationRing/Canvas/Panel/VersionNow/Text");
        if (!string.IsNullOrEmpty(was)) RingWas = was;
        if (!string.IsNullOrEmpty(nw)) RingNow = nw;
    }

    private string ReadText(string rel)
    {
        try { var tx = O.Comp<UnityEngine.UI.Text>(rel); return tx != null ? UiText.Collapse(tx.text ?? string.Empty) : null; } catch { return null; }
    }

    internal static string RingSentence() =>
        !string.IsNullOrEmpty(RingWas) && !string.IsNullOrEmpty(RingNow) ? Location9Strings.F("b.ring", RingWas, RingNow) : S("b.ring_plain");

    public void CarryOverBeats()
    {
        if (SceneBeats.HasFired("l9.ring")) return;
        if (PlayerClipContains("EnterInInfinityRoom")) SceneBeats.Once("l9.ring", RingSentence());
    }

    internal static bool PlayerClipContains(string part)
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
            string clip = a?.animationStart?.name;
            return clip != null && clip.Contains(part);
        }
        catch { return false; }
    }

    public void CollectWorldTexts(List<WorldText> list) { }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => Location9Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Location9Furniture.Roots;

    public GameObject FindObject(string path) => O.Go(path);
}
#endif
