#if FULL
using Il2Cpp;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location7;

internal sealed partial class Location7Profile
{
    private readonly Location7HomeBeats _home;
    private readonly Gameplay.ArcadeMinimum _arcade;
    private readonly Gameplay.IMinigame[] _minigames;
    private readonly Location7Hammer _hammerMg;
    private readonly Location7Dance _danceMg;

    internal const string MitaKey = "mita_dom";
    internal const string CapKey = "mita_czapka";

    internal static readonly HashSet<string> HomeRooms = new(StringComparer.Ordinal) { "automat", "dsyp", "dlaz", "dsalon", "dkuch" };

    private CharacterDef _mitaDef, _capDef;
    private bool _capNamed;
    private string _capName;
    private Location7_RingWork _ringWork;
    private Location34_Communication _comm;
    private Location7_HammerButton _hammer;
    private Location7_GameDance _dance;
    private MinigamesAutomate _automate;
    private float _compAt = float.NegativeInfinity;
    private Target _talkMita, _talkCap, _takeRing;

    internal CharacterDef MitaDef => _mitaDef;
    internal CharacterDef CapDef => _capDef;
    internal Location7HomeBeats Home => _home;

    private void HomeReset()
    {
        _capNamed = false;
        _capName = null;
        if (_capDef != null) _capDef.NameOf = () => S("t.cap");
        _ringWork = null;
        _comm = null;
        _hammer = null;
        _dance = null;
        _hammerMg?.Reset();
        _danceMg?.Reset();
        _automate = null;
        _compAt = float.NegativeInfinity;
        _talkMita = _talkCap = _takeRing = null;
        _greetHoldAt = -1f;
        _greetWalked = false;
        _mitaGo = _capGo = null;
        _mitaSearchAt = float.NegativeInfinity;
        _home.Reset();
    }

    private IEnumerable<CharacterDef> HomeCharacters()
    {
        _mitaDef = new CharacterDef
        {
            Key = MitaKey,
            NameOf = () => S("t.mita"),
            Present = () => MitaBody() != null,
            Feet = () => { var go = MitaBody(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
            Body = MitaBody,
            Activity = MitaActivity,
            NoTalkOf = () => S("a.no_talk_mita"),
            Face = () => FaceOf(MitaBody()),
        };
        _capDef = new CharacterDef
        {
            Key = CapKey,
            NameOf = () => S("t.cap"),
            Present = () => CapBody() != null,
            Feet = () => { var go = CapBody(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
            Body = CapBody,
            Activity = CapActivity,
            NoTalkOf = () => S("a.no_talk_mita"),
            Face = () => FaceOf(CapBody()),
        };
        return new[] { _mitaDef, _capDef };
    }

    private GameObject _mitaGo, _capGo;
    private float _mitaSearchAt = float.NegativeInfinity;

    private void FindBodies()
    {
        if ((_mitaGo != null && WorldRefs.Alive(_mitaGo)) && (_capGo != null && WorldRefs.Alive(_capGo))) return;
        float now = Time.realtimeSinceStartup;
        if (now - _mitaSearchAt < 1f) return;
        _mitaSearchAt = now;
        var acts = O.Go("Acts");
        if (acts == null) return;
        try
        {
            var t = acts.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c == null) continue;
                var future = c.Find("MitaPerson Future");
                if (future != null && (_mitaGo == null || !WorldRefs.Alive(_mitaGo))) _mitaGo = future.gameObject;
                var know = c.Find("MitaPerson Know");
                if (know != null && (_capGo == null || !WorldRefs.Alive(_capGo))) _capGo = know.gameObject;
            }
        }
        catch { }
    }

    private static bool InHomeBounds(Vector3 p) => p.x > -28f && p.x < -13.5f && p.z > -12f && p.z < 18.5f && p.y > -1f && p.y < 3f;

    internal GameObject MitaBody()
    {
        FindBodies();
        var go = _mitaGo;
        try { return go != null && WorldRefs.Alive(go) && go.activeInHierarchy && InHomeBounds(go.transform.position) ? go : null; } catch { return null; }
    }

    internal GameObject CapBody()
    {
        FindBodies();
        var go = _capGo;
        try { return go != null && WorldRefs.Alive(go) && go.activeInHierarchy && InHomeBounds(go.transform.position) ? go : null; } catch { return null; }
    }

    private static int? FaceOf(GameObject body)
    {
        if (body == null) return null;
        try
        {
            var mp = body.transform.parent?.GetComponent<MitaPerson>();
            if (mp == null || !mp.faceEmotion) return null;
            var anim = mp.animMita;
            if (anim == null) return null;
            return anim.GetInteger("FaceEmotion");
        }
        catch { return null; }
    }

    internal string CapLabel
    {
        get
        {
            if (!_capNamed) return S("t.cap");
            if (_capName == null)
            {
                try
                {
                    var w = WorldRefs.World;
                    string raw = w != null ? GlobalLanguage.GetString("LocationDialogue " + w.nameLocation, CapNameLine - 1) : null;
                    raw = UI.UiText.Collapse(raw ?? string.Empty).Trim().TrimEnd('.', '!', ',', ' ');
                    _capName = raw.Length > 1 && raw.Length < 20 && !UI.UiText.IsMissingTranslation(raw) && !raw.Contains(' ') ? raw : S("t.cap");
                }
                catch { _capName = S("t.cap"); }
            }
            return _capName;
        }
    }

    internal const int CapNameLine = 134;
    internal const int CapCallLine = 145;

    internal void NameCap(string why)
    {
        if (_capNamed) return;
        _capNamed = true;
        _capName = null;
        string label = CapLabel;
        if (_capDef != null) _capDef.Name = label;
        Diagnostics.ModLog.Line("DLG3D-LABEL", $"druga postać domu ma od teraz imię z gry ({why})");
        Targets.MarkDirty("imię postaci");
    }

    private Vector3? _mitaPrev, _capPrev;
    private float _mitaMovedAt = float.NegativeInfinity, _capMovedAt = float.NegativeInfinity;

    private static bool Moving(GameObject body, ref Vector3? prev, ref float movedAt)
    {
        if (body == null) return false;
        float now = Time.realtimeSinceStartup;
        try
        {
            var p = body.transform.position;
            if (prev.HasValue && new Vector2(p.x - prev.Value.x, p.z - prev.Value.z).magnitude > 0.02f) movedAt = now;
            prev = p;
        }
        catch { }
        return now - movedAt < 0.4f;
    }

    internal void TrackMoves()
    {
        var m = MitaBody();
        if (m == null) _mitaPrev = null; else Moving(m, ref _mitaPrev, ref _mitaMovedAt);
        var c = CapBody();
        if (c == null) _capPrev = null; else Moving(c, ref _capPrev, ref _capMovedAt);
    }

    private string MitaActivity()
    {
        var body = MitaBody();
        if (body == null) return null;
        if (Moving(body, ref _mitaPrev, ref _mitaMovedAt)) return S("a.mita_walks");
        var rw = RingWork;
        try { if (rw != null && rw.gameObject.activeInHierarchy && !rw.ready) return S("a.mita_works"); } catch { }
        if (QActive(2) && !QActive(3)) return S("a.mita_sits_table");
        return S("a.mita_stands");
    }

    private string CapActivity()
    {
        var body = CapBody();
        if (body == null) return null;
        var comm = Comm;
        bool follows = false;
        try { follows = comm != null && comm.play; } catch { }
        bool moving = Moving(body, ref _capPrev, ref _capMovedAt);
        if (follows) return moving ? S("a.cap_follows") : S("a.cap_stands");
        if (moving) return S("a.cap_walks");
        try
        {
            var p = body.transform.position;
            if (new Vector2(p.x + 24.93f, p.z - 7.79f).magnitude < 0.5f) return S("a.cap_sits_bed");
        }
        catch { }
        return S("a.cap_stands");
    }

    private void FindComponents()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _compAt < 3f) return;
        _compAt = now;
        if (_ringWork == null || !WorldRefs.Alive(_ringWork)) _ringWork = FindIn<Location7_RingWork>();
        if (_comm == null || !WorldRefs.Alive(_comm)) _comm = FindIn<Location34_Communication>();
        if (_hammer == null || !WorldRefs.Alive(_hammer)) _hammer = FindIn<Location7_HammerButton>();
        if (_dance == null || !WorldRefs.Alive(_dance)) _dance = FindIn<Location7_GameDance>();
        if (_automate == null || !WorldRefs.Alive(_automate)) _automate = FindIn<MinigamesAutomate>();
    }

    private static T FindIn<T>() where T : Component
    {
        try
        {
            foreach (var c in Resources.FindObjectsOfTypeAll<T>())
                if (c != null && SceneKind.InLocation(c.gameObject) && c.gameObject.scene.buildIndex >= 0) return c;
        }
        catch { }
        return null;
    }

    internal Location7_RingWork RingWork { get { FindComponents(); return _ringWork; } }
    internal Location34_Communication Comm { get { FindComponents(); return _comm; } }
    internal Location7_HammerButton Hammer { get { FindComponents(); return _hammer; } }
    internal Location7_GameDance Dance { get { FindComponents(); return _dance; } }
    internal MinigamesAutomate Arcade { get { FindComponents(); return _automate; } }

    internal float? RingFill
    {
        get
        {
            var rw = RingWork;
            try
            {
                if (rw == null || !rw.gameObject.activeInHierarchy) return null;
                var img = rw.loadCircle;
                return img != null ? img.fillAmount : null;
            }
            catch { return null; }
        }
    }

    internal bool RingReady { get { var rw = RingWork; try { return rw != null && rw.ready; } catch { return false; } } }

    internal static bool ZoneLive(GameObject go)
    {
        if (go == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            var col = go.GetComponent<Collider>();
            if (col != null && !col.enabled) return false;
            var te = go.GetComponent<Trigger_Event>();
            if (te == null) return true;
            if (!te.enabled) return false;
            return te.loop || !te.enterTime;
        }
        catch { return false; }
    }

    private Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        try
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == name) return c;
                var d = FindDeep(c, name);
                if (d != null) return d;
            }
        }
        catch { }
        return null;
    }

    private readonly List<Transform> _handZones = new();
    private Transform _handQ3;

    private void HandZones(out GameObject hand, out GameObject ring)
    {
        hand = ring = null;
        var q3 = Quest(3);
        if (q3 == null) return;
        if (_handQ3 != q3) { _handQ3 = q3; _handZones.Clear(); Collect(q3, "Trigger HandHold", _handZones); }
        foreach (var z in _handZones)
        {
            if (z == null || !WorldRefs.Alive(z)) continue;
            try
            {
                var bc = z.GetComponent<BoxCollider>();
                if (bc == null) continue;
                if (bc.size.x < 1f) ring = z.gameObject; else hand = z.gameObject;
            }
            catch { }
        }
    }

    private static void Collect(Transform root, string name, List<Transform> into)
    {
        try
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == name) into.Add(c);
                Collect(c, name, into);
            }
        }
        catch { }
    }

    internal bool QuestionIconShown
    {
        get
        {
            var t = FindDeep(Quest(2), "Icon QuestMita");
            try { return t != null && t.gameObject.activeInHierarchy; } catch { return false; }
        }
    }

    internal bool HandZoneLive { get { HandZones(out var h, out _); return ZoneLive(h); } }
    internal bool RingZoneLive { get { HandZones(out _, out var r); return ZoneLive(r); } }
    internal bool NearZoneLive => ZoneLive(Q(2, "Trigger NearMita"));

    public (float Min, float Max)? CharacterApproach(Target t)
    {
        if (t == null || _mitaDef == null || t.Key != CharacterSight.KeyOf(_mitaDef)) return null;
        if (RingZoneLive) return (0.45f, 0.75f);
        if (HandZoneLive) return (0.5f, 0.85f);
        if (NearZoneLive) return (0.6f, 1.0f);
        return null;
    }

    public Vector3? CharacterFront(Target t)
    {
        if (t == null || _mitaDef == null || t.Key != CharacterSight.KeyOf(_mitaDef)) return null;
        if (!RingZoneLive) return null;
        return Quaternion.Euler(0f, 140f, 0f) * Vector3.forward;
    }

    public Target CharacterUse(Target t)
    {
        if (t == null) return null;
        if (_mitaDef != null && t.Key == CharacterSight.KeyOf(_mitaDef))
        {
            if (_takeRing != null && _takeRing.Usable) return _takeRing;
            if (_talkMita != null && _talkMita.Usable) return _talkMita;
            return null;
        }
        if (_capDef != null && t.Key == CharacterSight.KeyOf(_capDef))
            return _talkCap != null && _talkCap.Usable ? _talkCap : null;
        return null;
    }

    public string HandItemName(string objectName)
    {
        if (objectName == null) return null;
        if (objectName.Contains("Ring")) return S("item.ring");
        if (objectName.Contains("Console")) return S("item.console");
        return null;
    }

    public bool IsBookkeepingZone(Collider c)
    {
        try { return c != null && c.name.StartsWith("TriggerRoom ", StringComparison.Ordinal); } catch { return false; }
    }

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;

    public bool SeeThrough(Collider c)
    {
        if (c == null) return false;
        try { return c.GetComponent<Renderer>() == null && c.GetComponent<ObjectInteractive>() != null; } catch { return false; }
    }

    private string HomeRoomOf(Vector3 p)
    {
        if (p.x > -13.8f || p.x < -27.5f || p.y < -1f || p.y > 4f || p.z < -11.6f || p.z > 18.2f) return null;
        if (p.z > 10.2f) return EndingRoomExists ? "automat" : "dlaz";
        if (p.z > 3.22f) return "dsyp";
        if (p.z > -6.09f) return "dsalon";
        return "dkuch";
    }

    internal bool EndingRoomExists
    {
        get
        {
            var t = Back("Room Ending");
            try { return t != null && WorldRefs.Alive(t); } catch { return false; }
        }
    }

    internal bool BedroomOpen => O.Active("House/Bedroom/Bedroom");

    private static readonly DoorDef InRoomDoor = new() { PathSuffix = "(drzwi obok toaletki)", RoomA = "dsyp", RoomB = "automat", Center = new Vector3(-22.29f, 0f, 10.2f), Normal = Vector3.forward };

    private string HomeDoorLabel(DoorDef door, string fromRoom)
    {
        if (door != null && door.RoomA == "automat" && fromRoom == "hala" && !Targets.WasIn("automat")) return S("t.door_room");
        return null;
    }

    private static string HomeName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.Contains("InteractiveMita")) return S("t.mita");
            if (p.Contains("Interactive Cap/")) return S("t.cap");
            if (p.Contains("Interactive TakeRing")) return S("oi.ring");
            if (p.Contains("Door Exit Next Scene")) return S("oi.door_exit");
            if (p.Contains("Interactive MitaRing")) return S("oi.ring_screen");
            if (p.Contains("ButtonHammer") && p.Contains("Interactive Sit")) return S("oi.chair");
            if (p.Contains("Interactive JustSit") || p.EndsWith("/Interactive Sit", StringComparison.Ordinal)) return S("oi.armchair");
            if (p.Contains("Interactive ButtonHummer")) return S("oi.button");
            if (p.Contains("Interactive Dance")) return S("oi.dance");
            if (p.Contains("Interactive Book")) return S("oi.books");
            if (p.Contains("Interactive PhotoCat")) return S("oi.photo_cat");
            if (p.Contains("Interactive Photos")) return S("oi.photos");
            if (p.Contains("Interactive Cutboard")) return S("oi.boards");
            if (p.Contains("Interactive Fruits")) return S("oi.apples");
            if (p.Contains("Interactive Carrot")) return S("oi.top_cupboard");
            if (p.Contains("Interactive TV")) return S("oi.remote");
            if (p.Contains("Interactive Door")) return S("oi.front_door");
            if (p.Contains("FlashMita")) return S("oi.flash");
            if (p.Contains("Guitar")) return S("oi.guitar");
        }
        return null;
    }

    private void AddHomeTargets(List<Target> list, string room)
    {
        _talkMita = _talkCap = null;
        _takeRing = null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            if (t.Kind != TargetKind.Interactive || t.Path == null) continue;
            if (t.Path.Contains("InteractiveMita")) { _talkMita = t; list.RemoveAt(i); continue; }
            if (t.Path.Contains("Interactive Cap/")) { _talkCap = t; list.RemoveAt(i); continue; }
            if (t.Path.Contains("Interactive TakeRing")) _takeRing = t;
            if (t.Path.Contains("Door Exit Next Scene")) t.Room = "dsyp";
        }

        if (_mitaDef != null) AddCharacter(list, _mitaDef, MitaBody(), () => DescribeCharacter(_mitaDef, S("d.mita")), head: false);
        if (_capDef != null) AddCharacter(list, _capDef, CapBody(), () => DescribeCharacter(_capDef, S("d.cap")), head: true);

        if (EndingRoomExists && (room == "automat" || room == "dsyp"))
        {
            if (!BedroomOpen)
            {
                if (room == "automat") AddFakeDoor(list, "l7:door_inroom", O.Go("House/Bedroom/Door InRoom"), "automat", "d.door_closed");
            }
            else
            {
                bool fromRoom = room == "automat";
                list.Add(new Target
                {
                    Key = fromRoom ? "l7:to_bedroom" : "l7:to_ending",
                    Group = TargetGroup.Passages,
                    Kind = TargetKind.Door,
                    Door = InRoomDoor,
                    Name = fromRoom ? S("t.door_bedroom") : S("t.door_to") + S("room.automat.gen"),
                    Pos = () => InRoomDoor.Center + Vector3.up * 1.0f,
                    Room = room,
                    Describe = () => S("d.door_bedroom"),
                    Path = "(drzwi obok toaletki)",
                });
            }
        }

        if (room == "dsalon" && !list.Any(t => t.Kind == TargetKind.Interactive && t.Path != null && t.Path.Contains("Interactive Door")))
            AddFakeDoor(list, "l7:door_front", Q(4, "House/Main/RoomDoorCage Exit"), "dsalon", "d.door_fake");
    }

    private void AddCharacter(List<Target> list, CharacterDef def, GameObject body, Func<string> describe, bool head)
    {
        if (body == null) return;
        Collider col = null;
        try { col = body.GetComponentInChildren<Collider>(); if (col != null && (!col.enabled || col.isTrigger)) col = null; } catch { }
        Vector3 feet = Vector3.zero;
        try { feet = body.transform.position; } catch { }
        float up = head ? 1.2f : 1.0f;
        list.Add(new Target
        {
            Key = CharacterSight.KeyOf(def),
            Group = TargetGroup.Characters,
            Kind = TargetKind.Character,
            Name = def.Name,
            Go = body,
            Col = head ? null : col,
            Pos = () => { try { return body.transform.position + Vector3.up * up; } catch { return feet; } },
            Room = RoomOf(feet),
            Describe = describe,
            Path = def.Key,
            OnRemote = def == _capDef && GreetPending ? GreetFromList : null,
            OnUse = def == _capDef && GreetPending ? (_ => GreetFromList()) : null,
        });
    }

    private const float GreetHoldLimit = 3f;
    private float _greetHoldAt = -1f;
    private bool _greetWalked;

    private Transform GreetRoot()
    {
        var q = Quest(4);
        try { return q != null ? q.Find("Диалоги/Привет!") : null; } catch { return null; }
    }

    private Transform GreetChild(string name)
    {
        var r = GreetRoot();
        try { return r != null ? r.Find(name) : null; } catch { return null; }
    }

    internal bool GreetPending
    {
        get
        {
            var root = GreetRoot();
            var rw = RingWork;
            try { return root != null && root.gameObject.activeInHierarchy && rw != null && rw.gameObject.activeInHierarchy && rw.capWait && !rw.ready; }
            catch { return false; }
        }
    }

    private Vector3? GreetLookPoint()
    {
        var t = GreetChild("LookMita");
        if (t == null) return null;
        try
        {
            var b = t.GetComponent<BoxCollider>();
            return b != null ? t.TransformPoint(b.center) : t.position;
        }
        catch { return null; }
    }

    private bool InGreetZone(Vector3 feet)
    {
        var z = GreetChild("Trigger Игрок должен быть рядом");
        if (z == null) return false;
        try
        {
            var b = z.GetComponent<BoxCollider>();
            if (b == null) return false;
            var lp = z.InverseTransformPoint(feet) - b.center;
            return Mathf.Abs(lp.x) <= b.size.x * 0.5f && Mathf.Abs(lp.z) <= b.size.z * 0.5f;
        }
        catch { return false; }
    }

    private Vector3? GreetZoneFloor()
    {
        var z = GreetChild("Trigger Игрок должен быть рядом");
        if (z == null) return null;
        try
        {
            var b = z.GetComponent<BoxCollider>();
            var c = b != null ? z.TransformPoint(b.center) : z.position;
            return new Vector3(c.x, WorldRefs.FeetOrZero.y, c.z);
        }
        catch { return null; }
    }

    private Target CapTarget()
    {
        if (_capDef == null) return null;
        string key = CharacterSight.KeyOf(_capDef);
        try { return Targets.All.FirstOrDefault(t => t.Key == key); } catch { return null; }
    }

    private void GreetFromList()
    {
        if (!GreetPending) { A11y.Speech.SayVerbatim(S("a.no_talk_mita"), "walk-nav"); return; }
        if (Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Walk || !Gameplay.GameplayGate.CanTurnView(out _))
        {
            A11y.Speech.SayVerbatim(Strings.T("walk.not_now"), "walk-nav");
            return;
        }
        var feet = WorldRefs.FeetOrZero;
        if (!InGreetZone(feet))
        {
            var cap = CapTarget();
            if (_greetWalked || cap == null)
            {
                _greetWalked = false;
                Diagnostics.ModLog.Line("L7-GREET", FormattableString.Invariant($"poza strefą obok postaci po marszu, stopy {feet.x:F2};{feet.z:F2}"));
                A11y.Speech.SayVerbatim(S("cap.greet_far"), "walk-nav");
                return;
            }
            _greetWalked = true;
            Diagnostics.ModLog.Line("L7-GREET", FormattableString.Invariant($"poza strefą obok postaci (stopy {feet.x:F2};{feet.z:F2}): marsz do niej, potem spojrzenie"));
            Locomotion.GoThenUse(cap);
            return;
        }
        _greetWalked = false;
        var p = GreetLookPoint();
        if (!p.HasValue) { A11y.Speech.SayVerbatim(S("a.no_talk_mita"), "walk-nav"); return; }
        Look.CancelAround("powitanie");
        Look.AimAt(p.Value);
        _greetHoldAt = Time.realtimeSinceStartup;
        Diagnostics.ModLog.Line("L7-GREET", FormattableString.Invariant($"wzrok na bryłę powitania {p.Value.x:F2};{p.Value.y:F2};{p.Value.z:F2}, stopy {feet.x:F2};{feet.z:F2}, trzymanie"));
        A11y.Speech.SayVerbatim(S("cap.greet_look"), "walk-nav");
    }

    private void GreetTick()
    {
        if (_greetHoldAt < 0f) return;
        float held = Time.realtimeSinceStartup - _greetHoldAt;
        bool greeted = false;
        var rw = RingWork;
        try { greeted = rw != null && !rw.capWait; } catch { }
        if (greeted)
        {
            Diagnostics.ModLog.Line("L7-GREET", FormattableString.Invariant($"gra przyjęła spojrzenie po {held:F1} s"));
            _greetHoldAt = -1f;
            Targets.MarkDirty("powitanie");
            return;
        }
        if (held > GreetHoldLimit || Locomotion.Active)
        {
            Diagnostics.ModLog.Line("L7-GREET", $"trzymanie wzroku przerwane ({(Locomotion.Active ? "marsz" : "bez reakcji gry")})");
            _greetHoldAt = -1f;
            if (!Locomotion.Active) A11y.Speech.SayVerbatim(S("cap.greet_lost"), "walk-nav");
            return;
        }
        var p = GreetLookPoint();
        if (!p.HasValue || !Gameplay.GameplayGate.CanTurnView(out _)) return;
        var eyes = WorldRefs.Eyes ?? WorldRefs.FeetOrZero + Vector3.up * 1.6f;
        if (Mathf.Abs(Geo.Delta(Look.Yaw, Geo.Bearing(eyes, p.Value))) > 3f) Look.AimAt(p.Value);
    }

    internal GameWayGoal GreetWay()
    {
        if (!GreetPending) return null;
        var floor = GreetZoneFloor();
        var look = GreetLookPoint();
        if (!floor.HasValue || !look.HasValue) return null;
        return new GameWayGoal
        {
            Key = "l7:way:greet",
            Point = floor.Value,
            Radius = 0.6f,
            LookAt = look.Value,
            ArrivedText = S("way.arrived_greet"),
            Use = CapTarget,
        };
    }

    private string HomeDescribeExtra(Target t)
    {
        if (t == null) return null;
        bool mita = _mitaDef != null && t.Key == CharacterSight.KeyOf(_mitaDef);
        bool screen = t.Kind == TargetKind.Interactive && t.Path != null && t.Path.Contains("Interactive MitaRing");
        if (!mita && !screen) return null;
        var f = RingFill;
        if (!f.HasValue) return null;
        if (RingReady || f.Value >= 0.999f) return S("ring.full");
        string q = f.Value < 0.125f ? "ring.q0" : f.Value < 0.375f ? "ring.q1" : f.Value < 0.625f ? "ring.q2" : f.Value < 0.875f ? "ring.q3" : "ring.q4";
        return Location7Strings.F("ring.progress", S(q));
    }

    private string HomeNoMarch(Target t)
    {
        try
        {
            var q2 = Quest(2);
            if (q2 != null)
                for (int i = 0; i < q2.childCount; i++)
                {
                    var c = q2.GetChild(i);
                    if (c != null && c.name.StartsWith("Отодвигает", StringComparison.Ordinal) && c.gameObject.activeInHierarchy && !BedroomOpen) return S("a.mita_to_door");
                }
        }
        catch { }
        if (t != null && t.Kind == TargetKind.Door && t.Door != null && (t.Door.RoomA == "dkuch" || t.Door.RoomB == "dkuch") && Targets.PlayerRoom == "dkuch" && HammerBlocks)
            return S("mg.hammer_blocked");
        return null;
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => Gameplay.MinigameHost.OwnsKeyHint(h);

    public string DoorRefusal(DoorDef door, bool locked)
    {
        if (!locked || door == null) return null;
        if (door.RoomA != "dsalon" && door.RoomB != "dsalon") return null;
        var d = Dance;
        bool on = false;
        try { on = d != null && d.gameObject.activeInHierarchy && d.enabled; } catch { }
        return on ? S("mg.dance_doors") : null;
    }

    internal bool HammerBlocks
    {
        get
        {
            var h = Hammer;
            if (h == null) return false;
            try
            {
                var b = h.transform.parent?.Find("BlockBack") ?? h.transform.Find("BlockBack");
                return b != null && b.gameObject.activeInHierarchy;
            }
            catch { return false; }
        }
    }
}
#endif
