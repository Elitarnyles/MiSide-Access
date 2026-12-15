#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.RealRoom;

internal sealed class RoomProfile : ISceneProfile
{
    public int BuildIndex => SceneKind.FirstLocationIndex;
    public bool HasWalking => true;

    private readonly Dictionary<string, Transform> _cache = new();
    private Transform _world;
    private Transform _room;
    private int _roomTriedAt = int.MinValue / 2;
    private readonly RoomBeats _beats;
    private readonly List<DoorDef> _doors = new();
    private readonly List<IPuzzle> _puzzles = new();

    public RoomProfile() { _beats = new RoomBeats(this); }

    public void Reset()
    {
        _cache.Clear();
        _world = null;
        _room = null;
        _roomTriedAt = int.MinValue / 2;
        _beats.Reset();
    }

    private Transform WorldRoot
    {
        get
        {
            if (_world != null && WorldRefs.Alive(_world)) return _world;
            try { var w = GlobalTag.world; _world = w != null ? w.transform : null; } catch { _world = null; }
            return _world;
        }
    }

    internal Transform RoomRoot
    {
        get
        {
            if (_room != null && WorldRefs.Alive(_room)) return _room;
            if (Time.frameCount - _roomTriedAt < 30) return null;
            _roomTriedAt = Time.frameCount;
            int handle = SceneKind.ActiveHandle;
            try
            {
                foreach (var g in Resources.FindObjectsOfTypeAll<ObjectInteractiveGroup>())
                {
                    if (g == null) continue;
                    try { if (g.gameObject.scene.handle != handle) continue; } catch { continue; }
                    var p = g.transform.parent;
                    if (p != null) { _room = p; break; }
                }
                if (_room == null)
                {
                    foreach (var t in Resources.FindObjectsOfTypeAll<RealRoom_Time>())
                    {
                        if (t == null) continue;
                        try { if (t.gameObject.scene.handle != handle) continue; } catch { continue; }
                        var p = t.transform.parent;
                        if (p != null) { _room = p; break; }
                    }
                }
            }
            catch (Exception ex) { ModLog.Verbose("ROOM", "korzeń pokoju: " + ex.Message); }
            if (_room != null) ModLog.Line("ROOM", "korzeń pokoju znaleziony po komponentach");
            return _room;
        }
    }

    internal bool RoomActive
    {
        get { var r = RoomRoot; try { return r != null && r.gameObject.activeInHierarchy; } catch { return false; } }
    }

    internal GameObject Go(string rel)
    {
        if (string.IsNullOrEmpty(rel)) return null;
        if (_cache.TryGetValue(rel, out var t) && t != null && WorldRefs.Alive(t)) return t.gameObject;
        Transform root;
        string path = rel;
        if (rel.StartsWith("~/", StringComparison.Ordinal)) { root = RoomRoot; path = rel.Substring(2); }
        else root = WorldRoot;
        if (root == null) return null;
        try { t = root.Find(path); } catch { t = null; }
        if (t != null) _cache[rel] = t; else _cache.Remove(rel);
        return t != null ? t.gameObject : null;
    }

    internal bool Active(string rel)
    {
        var go = Go(rel);
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    public string RoomOf(Vector3 p) => RoomFurniture.Room;

    public RoomInfo Room(string key)
    {
        if (key == null) return null;
        string forms = RoomStrings.Get("room." + key);
        if (forms == null) return null;
        var f = forms.Split('|');
        return new RoomInfo { Key = key, Nominative = f[0], Genitive = f.Length > 1 ? f[1] : f[0], Instrumental = f.Length > 2 ? f[2] : f[0] };
    }

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    private static readonly string[] InteractiveKeys =
    {
        "Interactive TShip Tutorial", "Interactive Mobile", "Interactive PC", "Interactive Air", "Interactive TShip",
        "Interactive PhotoMe", "Interactive PhotoTeam", "Interactive Trash", "Interactive Cubik", "Interactive PhotoCat",
    };

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var k in InteractiveKeys)
            if (colliderPath.EndsWith("/" + k, StringComparison.Ordinal) || componentPath.EndsWith("/" + k, StringComparison.Ordinal))
                return RoomStrings.Get("oi." + k);
        return null;
    }

    public string ItemName(string itemObjectName) => itemObjectName;

    public string Plural(string itemName, int n) => null;

    internal const string DoorPath = "~/World/RealRoom Furniture/Door";

    public void AddTargets(List<Target> list)
    {
        if (!RoomActive) return;
        var door = Go(DoorPath);
        if (door != null && door.activeInHierarchy)
        {
            Collider dc = null;
            try { dc = door.GetComponent<Collider>(); } catch { }
            list.Add(new Target
            {
                Key = "rr:door",
                Group = TargetGroup.Passages,
                Kind = TargetKind.FakeDoor,
                Name = RoomStrings.Get("t.door"),
                Go = door,
                Col = dc,
                Box = dc == null ? new Box3(new Vector3(0.034f, 0.001f, 0.057f), new Vector3(1.081f, 2.237f, 0.155f)) : (Box3?)null,
                Room = RoomFurniture.Room,
                Describe = () => RoomStrings.Get("d.door"),
                Path = DoorPath,
            });
        }
    }

    public string DescribeExtra(Target t)
    {
        if (t?.Key == Walk.Furniture.KeyOf(RoomFurniture.All.First(f => f.Id == "pokoj.polka_biurko")))
        {
            string time = ClockText();
            if (!string.IsNullOrEmpty(time)) return string.Format(RoomStrings.Get("d.clock_time"), time);
        }
        return null;
    }

    internal string ClockText()
    {
        try
        {
            var go = Go("~/World/RealRoom Furniture/DigitalClock/DigitalTime/Time");
            var tx = go?.GetComponent<UnityEngine.UI.Text>();
            string s = UiText.Collapse(tx?.text ?? string.Empty);
            return s.Length == 0 ? null : s;
        }
        catch { return null; }
    }

    public void CollectWorldTexts(List<WorldText> list)
    {
        if (!RoomActive) return;
        var canvas = Go("~/Smartphone/Canvas");
        if (canvas != null && canvas.activeInHierarchy && _beats.PhoneScreenLit)
        {
            string text = ScreenText(canvas);
            if (!string.IsNullOrEmpty(text))
            {
                var phone = Go("~/Smartphone");
                Vector3 pos = phone != null ? phone.transform.position : new Vector3(-1.9f, 0.92f, -4.1f);
                list.Add(new WorldText
                {
                    Key = "phone-screen",
                    Prefix = RoomStrings.Get("text.phone_screen"),
                    Text = text,
                    Position = pos,
                    Go = phone,
                    StableSeconds = 0.5f,
                    ReadDistance = 2.5f,
                    ReadDuringAnimation = true,
                });
            }
        }

        var hint = Story.TutorialWindow.UseHintObject;
        if (hint != null)
        {
            string t = Story.TutorialWindow.UseHintText();
            if (!string.IsNullOrEmpty(t))
            {
                Vector3 pos = new Vector3(0.2f, 0.7f, -3.7f);
                try
                {
                    var shirt = Go("~/Interactives/Interactive TShip Tutorial");
                    var c = shirt?.GetComponent<Collider>();
                    if (c != null) pos = c.bounds.center + Vector3.up * 0.3f;
                }
                catch { }
                list.Add(new WorldText
                {
                    Key = "use-hint",
                    Prefix = RoomStrings.Get("w.text_prefix"),
                    Text = t,
                    Position = pos,
                    Go = hint,
                    StableSeconds = 0.3f,
                    ReadDistance = 8f,
                });
            }
        }
    }

    internal static string ScreenText(GameObject canvas)
    {
        var parts = new List<string>();
        try
        {
            foreach (var t in canvas.GetComponentsInChildren<UnityEngine.UI.Text>(false))
            {
                if (t == null || !t.enabled) continue;
                try { if (t.color.a < 0.05f) continue; } catch { }
                string s = null;
                try
                {
                    var loc = t.GetComponent<Localization_UIText>();
                    if (loc != null) s = GameText.Of(loc);
                }
                catch { }
                if (string.IsNullOrWhiteSpace(s) || UiText.IsMissingTranslation(s)) { try { s = t.text; } catch { s = null; } }
                s = UiText.Collapse(s ?? string.Empty);
                if (s.Length == 0 || UiText.IsPrefabPlaceholder(s)) continue;
                if (System.Text.RegularExpressions.Regex.IsMatch(s, @"^\d{1,2}:\d{2}$")) continue;
                if (!parts.Contains(s)) parts.Add(s);
            }
        }
        catch { }
        return parts.Count == 0 ? null : Screens.Questions.Sentences(parts);
    }

    public IReadOnlyList<IPuzzle> Puzzles => _puzzles;

    public void TickBeats() => _beats.Tick();

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public IReadOnlyList<FurnitureDef> Furniture => RoomFurniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => RoomFurniture.Roots;

    public GameObject FindObject(string path) => Go(path);

    public bool HoldOverride(out string reasonKey, out string sentence)
    {
        reasonKey = null;
        sentence = null;
        if (!Story.TutorialWindow.Open) return false;
        reasonKey = "gate.window";
        sentence = RoomStrings.Get("w.waiting");
        return true;
    }
}
#endif
