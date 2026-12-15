#if FULL
using Il2Cpp;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Game;
using MiSideAccess.Scenes.House;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location6;

internal sealed class Location6Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.SixthLocationIndex;
    public bool HasWalking => true;
    public bool MultiLevelFloors => true;

    internal readonly SceneObjects O = new();
    private readonly List<CharacterDef> _characters;
    private readonly Location6Beats _beats;
    private readonly Location6Hide _hide;
    private readonly ISequence[] _sequences;

    internal const string CageBody = "Mita Future/MitaPerson Future";
    internal const string CageRoot = "Mita Future";
    internal const string Q1 = "Quests/Quest1 Start";
    internal const string Q2 = "Quests/Quest2 HideAndSeek";
    internal const string NearZone = Q1 + "/Trigger Near";
    internal const string Talk = Q1 + "/Quests";
    internal const string Key = "Act/ItemTakeKey";
    internal const string Console = "Act/Console";
    internal const string RoomWork = "Act/RoomWork";
    internal const string ContinueScene = "Act/ContinueScene";
    internal const string Exit = Q2 + "/TriggerExit";
    internal const string LampPoint = HouseNormal.H + "Basement/Boiler/LampPoint";
    internal const string Boiler = HouseNormal.H + "Basement/Boiler";
    internal const string Safe = HouseNormal.H + "Basement/Safe";

    internal static readonly Vector3 StairsTop = new(11.25f, 0f, -8.9f);
    internal static readonly Vector3 StairsBottom = new(11.27f, -3f, -15.6f);

    internal Vector3 StairsUpPoint()
    {
        var f = WorldRefs.FeetOrZero;
        bool lane = f.x >= 10.45f && f.x <= 12.1f && f.z >= -16.6f && f.z <= -8.1f;
        bool keep = _upTop && f.x >= 9.95f && f.x <= 12.55f && f.z >= -17.2f && f.z <= -14.6f;
        _upTop = lane || keep || RoomOf(f) == "schody";
        return _upTop ? StairsTop : StairsBottom;
    }

    private bool _upTop;

    internal static bool AtTopLanding(Vector3 f) => f.y > -0.45f && f.z > -9.6f && f.x >= 10.0f && f.x <= 12.6f;

    public Location6Profile()
    {
        _characters = new List<CharacterDef>
        {
            new CharacterDef
            {
                Key = "mita_klatka",
                NameOf = () => S("t.cage"),
                Present = () => CageBodyGo() != null,
                Feet = () => { var go = CageBodyGo(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
                Body = CageBodyGo,
                Activity = CageActivity,
                NoTalkOf = () => S("a.no_talk"),
                Face = CageFace,
            },
            new CharacterDef
            {
                Key = "mita_noz",
                NameOf = () => S("t.knife"),
                Present = () => KnifeBodyGo() != null,
                Feet = () => { var go = KnifeBodyGo(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } },
                Body = KnifeBodyGo,
                Activity = KnifeActivity,
                NoTalkOf = () => S("a.no_talk"),
            },
        };
        _beats = new Location6Beats(this);
        _hide = new Location6Hide(this);
        _sequences = new ISequence[] { _hide };
        Location6Keypad.Prepare(Location6Furniture.All);
    }

    internal static string S(string key) => Location6Strings.Get(key);

    internal CharacterDef CageDef => _characters[0];
    internal CharacterDef KnifeDef => _characters[1];
    internal Location6Hide Hide => _hide;
    internal Location6Beats Beats => _beats;

    public void Reset()
    {
        O.Reset();
        _talk = _give = null;
        _keySeen = false;
        _chaser = null;
        _ring = null;
        _screen = null;
        _lines.Clear();
        _linesAt = float.NegativeInfinity;
        _beats.Reset();
        _hide.Reset();
        _upTop = false;
        SmallThings.Reset();
        Location6Keypad.Reset();
    }

    private Location6_MitaKiller _chaser;
    private Location6_HintPathRing _ring;
    private Location6_ConsoleScreen _screen;

    private static T Find<T>() where T : UnityEngine.Object
    {
        try
        {
            foreach (var c in UnityEngine.Object.FindObjectsOfType<T>())
            {
                if (c == null) continue;
                var comp = c as Component;
                if (comp != null && SceneKind.InLocation(comp.gameObject)) return c;
            }
        }
        catch { }
        return null;
    }

    internal Location6_MitaKiller Chaser
    {
        get
        {
            if (_chaser != null && WorldRefs.Alive(_chaser)) return _chaser;
            _chaser = Find<Location6_MitaKiller>();
            return _chaser;
        }
    }

    internal Location6_HintPathRing Ring
    {
        get
        {
            if (_ring != null && WorldRefs.Alive(_ring)) return _ring;
            _ring = Find<Location6_HintPathRing>();
            return _ring;
        }
    }

    internal Location6_ConsoleScreen Screen
    {
        get
        {
            if (_screen != null && WorldRefs.Alive(_screen)) return _screen;
            _screen = Find<Location6_ConsoleScreen>();
            return _screen;
        }
    }

    internal bool Active(string rel) => O.Active(rel);
    internal bool Exists(string rel) => O.Exists(rel);

    internal bool LineShowing(int index)
    {
        float now = Time.realtimeSinceStartup;
        if (now - _linesAt > 0.25f)
        {
            _linesAt = now;
            _lines.Clear();
            try
            {
                foreach (var d in UnityEngine.Object.FindObjectsOfType<Dialogue_3DText>())
                    if (d != null && SceneKind.InLocation(d.gameObject)) _lines.Add(d.indexString);
            }
            catch { }
        }
        return _lines.Contains(index);
    }

    private readonly HashSet<int> _lines = new();
    private float _linesAt = float.NegativeInfinity;

    public string RoomOf(Vector3 p)
    {
        if (p.x >= 10.0f && p.x <= 12.6f && p.z >= -15.3f && p.z <= -7.0f && p.y > -2.7f && p.y < 1.8f) return "schody";
        if (p.x >= 9.6f && p.x <= 22.4f && p.z >= -20.8f && p.z <= -9.0f && p.y <= -1.0f) return "dol";
        return null;
    }

    public RoomInfo Room(string key) => key switch
    {
        "dol" => new RoomInfo { Key = key, Nominative = S("room.dol"), Genitive = S("room.dol.gen"), Instrumental = S("room.dol.ins") },
        "schody" => new RoomInfo { Key = key, Nominative = S("room.schody"), Genitive = S("room.schody.gen"), Instrumental = S("room.schody.ins") },
        _ => null,
    };

    public IReadOnlyList<DoorDef> Doors => Array.Empty<DoorDef>();

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            if (p.EndsWith(Key, StringComparison.Ordinal)) return S("oi.key");
            if (p.EndsWith(Console, StringComparison.Ordinal)) return S("oi.console");
            if (p.Contains("InteractiveMita")) return S("t.cage");
            if (p.EndsWith("Cartridge Console", StringComparison.Ordinal)) return S("oi.cartridge");
            int b = p.IndexOf("SafeDoorButton", StringComparison.Ordinal);
            if (b >= 0)
            {
                string rest = p.Substring(b + "SafeDoorButton".Length).Trim();
                if (rest.StartsWith("Back", StringComparison.Ordinal)) return S("oi.safe_back");
                string digit = new string(rest.TakeWhile(char.IsDigit).ToArray());
                if (digit.Length > 0) return Location6Strings.F("oi.safe_btn", digit);
            }
            if (p.EndsWith("SafeDoorHandle", StringComparison.Ordinal)) return S("oi.safe_handle");
            if (p.Contains("/Safe/") && p.EndsWith("/Console", StringComparison.Ordinal)) return S("oi.safe_console");
        }
        return null;
    }

    public string ItemName(string itemObjectName)
    {
        if (itemObjectName != null && itemObjectName.StartsWith("ItemKey", StringComparison.Ordinal)) return S("item.key");
        return itemObjectName;
    }

    public string HandItemName(string objectName)
    {
        if (objectName == null) return null;
        if (objectName.Contains("Ring")) return S("item.ring_hand");
        if (objectName.Contains("Console")) return S("item.console");
        return null;
    }

    public string Plural(string itemName, int n) => null;

    public string SpeakerLabel(int theme) => theme switch
    {
        2 => S("t.cage"),
        0 => S("t.knife"),
        _ => null,
    };

    public IReadOnlyList<CharacterDef> Characters => _characters;

    internal GameObject CageBodyGo()
    {
        if (!O.Active(CageBody)) return null;
        return O.Go(CageBody);
    }

    internal GameObject KnifeBodyGo()
    {
        var k = Chaser;
        if (k == null) return null;
        try
        {
            if (!k.gameObject.activeInHierarchy || k.killNow) return null;
            var m = k.mita;
            if (m == null || !m.gameObject.activeInHierarchy) return null;
            var p = m.position;
            if (p.x < 9.5f || p.x > 22.5f || p.z < -21f || p.z > -8f || p.y < -4f || p.y > 1.5f) return null;
            return m.gameObject;
        }
        catch { return null; }
    }

    private int? CageFace()
    {
        var mp = O.Comp<MitaPerson>(CageRoot);
        if (mp == null || !O.Active(CageBody)) return null;
        try
        {
            if (!mp.faceEmotion) return null;
            var anim = mp.animMita;
            if (anim == null) return null;
            return anim.GetInteger("FaceEmotion");
        }
        catch { return null; }
    }

    private string CageActivity() => _beats.CageActivity();

    private string KnifeActivity() => _hide.KnifeActivity();

    public (float Min, float Max)? CharacterApproach(Target t)
    {
        if (t != null && t.Key == CharacterSight.KeyOf(CageDef)) return (0.85f, 1.35f);
        return null;
    }

    private Target _talk, _give;

    public Target CharacterUse(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(CageDef)) return null;
        if (_give != null && _give.Usable) return _give;
        if (_talk != null && _talk.Usable) return _talk;
        return null;
    }

    public void AddTargets(List<Target> list)
    {
        _talk = _give = null;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            if (t.Kind != TargetKind.Interactive || t.Path == null || !t.Path.Contains("InteractiveMita")) continue;
            if (t.Path.Contains("InteractiveMita Key")) _give = t; else _talk = t;
            list.RemoveAt(i);
        }

        AddCharacter(list, CageDef, CageBodyGo(), () => Describe(CageDef, S("d.cage")));
        AddCharacter(list, KnifeDef, KnifeBodyGo(), () => Describe(KnifeDef, S("d.knife")));

        var feet = WorldRefs.FeetOrZero;
        string room = RoomOf(feet);
        if (room == "dol" || (room == "schody" && !AtTopLanding(feet)))
        {
            Collider exit = null;
            try { if (O.Active(Exit)) exit = O.Go(Exit)?.GetComponent<Collider>(); } catch { }
            list.Add(new Target
            {
                Key = "l6:stairs_up",
                Group = TargetGroup.Passages,
                Kind = TargetKind.Zone,
                Name = S("t.stairs_up"),
                Zone = exit,
                Pos = StairsUpPoint,
                Room = null,
                Describe = () => S("d.stairs_up"),
                Path = "(schody)",
            });
        }
        if (room == "schody")
        {
            list.Add(new Target
            {
                Key = "l6:stairs_down",
                Group = TargetGroup.Passages,
                Kind = TargetKind.Zone,
                Name = S("t.stairs_down"),
                Pos = () => StairsBottom,
                Room = null,
                Describe = () => S("d.stairs_down"),
                Path = "(schody)",
            });
        }

        if (SequenceHost.Current == _hide && _hide.Marker.Shown)
        {
            list.Add(new Target
            {
                Key = SequenceHost.MarkerKey,
                Group = TargetGroup.Passages,
                Kind = TargetKind.State,
                Name = S("t.marker"),
                Pos = SequenceHost.MarkerPoint,
                Room = null,
                Describe = () => S("d.marker"),
                Path = "(znak)",
            });
        }

        Location6Keypad.AddTargets(list);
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
            Room = RoomOf(feet) ?? "dol",
            Describe = describe,
            Path = def.Key,
        });
    }

    private static string Describe(CharacterDef def, string fixedText)
    {
        var parts = new List<string> { fixedText };
        string a = null;
        try { a = def.Activity?.Invoke(); } catch { }
        if (!string.IsNullOrEmpty(a)) parts.Add(WalkNav.Capital(a) + ".");
        string face = FaceWatcher.NowText(def);
        if (!string.IsNullOrEmpty(face)) parts.Add(face);
        return string.Join(" ", parts);
    }

    private bool _keySeen;

    public bool ThingVisible(Target t)
    {
        if (t?.Path == null) return true;
        if (t.Path.Contains("/Safe/")) return SmallThings.Near(t, 1.6f);
        if (t.Path.EndsWith("Cartridge Console", StringComparison.Ordinal)) return SmallThings.SeenOnce(t, 4f, "mała rzecz");
        if (!t.Path.EndsWith(Key, StringComparison.Ordinal)) return true;
        if (_keySeen) return true;
        try
        {
            var go = t.Go;
            if (go == null) return false;
            var p = go.transform.position;
            float dist = LampOn ? 8f : 4f;
            if (WorldTextWatcher.Readable(new WorldText { Position = p, Go = go, ReadDistance = dist }))
            {
                _keySeen = true;
                Diagnostics.ModLog.Line("FURN-SEEN", "klucz: wszedł w kadr, od teraz na liście");
            }
        }
        catch { }
        return _keySeen;
    }

    internal bool LampOn
    {
        get
        {
            var c = O.Comp<Materials_ColorAnimation>(LampPoint);
            try { return c != null && c.play; } catch { return false; }
        }
    }

    public string DescribeExtra(Target t)
    {
        if (t == null) return null;
        if (t.Kind == TargetKind.Furniture && t.Key == "f:dol.kociol" && LampOn) return S("d.lamp");
        if (t.Kind == TargetKind.Interactive && t.Path != null && t.Path.EndsWith(Key, StringComparison.Ordinal)) return S("d.key");
        return null;
    }

    public void CollectWorldTexts(List<WorldText> list)
    {
        string screen = _beats.ScreenText();
        if (screen != null)
        {
            var cam = WorldRefs.CameraT;
            Vector3 pos = WorldRefs.FeetOrZero + Vector3.up * 1.2f;
            try { if (cam != null) pos = cam.position + cam.forward * 0.4f; } catch { }
            list.Add(new WorldText
            {
                Key = "screen",
                Prefix = S("text.screen"),
                Text = screen,
                Position = pos,
                StableSeconds = 0.3f,
                ReadDistance = 3f,
                ReadDuringAnimation = true,
                ReadOnAppear = true,
            });
        }

        Location6Keypad.CollectWorldText(list);
    }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public void TickBeats()
    {
        _beats.Tick();
        Location6Keypad.Tick(this);
    }

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => Location6Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Location6Furniture.Roots;

    public GameObject FindObject(string path) => O.Go(path);

    public IReadOnlyList<ISequence> Sequences => _sequences;

    public string F1Extra() => null;

    public string F1Lead() => Location6Keypad.F1Lead();

    public bool SuppressReaction(out string reason) => Location6Keypad.SuppressReaction(out reason);
}
#endif
