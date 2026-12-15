using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class Targets
{
    private sealed class InteractiveGroup
    {
        public string Key;
        public GameObject Go;
        public Collider Col;
        public string Name;
        public string Room;
        public string Path;
        public readonly List<ObjectInteractive> Components = new();
#if FULL
        public Vector3? LastCenter;
#endif
    }

    private static readonly List<InteractiveGroup> Groups = new();
    private static readonly List<(ObjectDoor Comp, DoorDef Def, string Path)> DoorComps = new();
    private static readonly List<Target> Visible = new();
    private static readonly HashSet<string> MissingLogged = new();

    private static float _fullAt = float.NegativeInfinity;
    private static float _filterAt = float.NegativeInfinity;
    private static float _hashAt = float.NegativeInfinity;
    private static float _roomAt = float.NegativeInfinity;
    private static int _questsHash;
    private static bool _dirty = true;
    private static string _dirtyWhy = "start";

    public static int Version { get; private set; }

    public static string PlayerRoom { get; private set; }

    private static readonly HashSet<string> Visited = new();

    private const float FullPeriod = 5f;
    private const float FilterPeriod = 0.5f;
    private const float HashPeriod = 0.5f;
    private const float RoomPeriod = 0.25f;

    public static void Reset()
    {
        Groups.Clear();
        DoorComps.Clear();
        Visible.Clear();
        MissingLogged.Clear();
        Visited.Clear();
        _fullAt = _filterAt = _hashAt = _roomAt = float.NegativeInfinity;
        _questsHash = 0;
        _dirty = true;
        _dirtyWhy = "reset";
        PlayerRoom = null;
        Furniture.Reset();
        Version++;
    }

    public static void MarkDirty(string why)
    {
        _dirty = true;
        _dirtyWhy = why;
    }

    public static IReadOnlyList<Target> All => Visible;

    public static IEnumerable<Target> InGroup(TargetGroup g) => Visible.Where(t => t.Group == g);

    public static Target ByKey(string key) => key == null ? null : Visible.FirstOrDefault(t => t.Key == key);

    private static float Now => Time.realtimeSinceStartup;

    public static void Tick()
    {
        var profile = SceneProfiles.Current;
        if (profile == null || !profile.HasWalking) return;
        if (!GameplayGate.InWalkFamily) return;

        float now = Now;
        if (now - _roomAt >= RoomPeriod)
        {
            _roomAt = now;
            UpdateRoom(profile);
        }

        if (now - _hashAt >= HashPeriod)
        {
            _hashAt = now;
            int h = QuestsHash();
            if (h != _questsHash)
            {
                if (_questsHash != 0)
                {
                    MarkDirty("World/Quests");
                    PathPlanner.Bump("etap sceny", clearMarks: true);
                }
                _questsHash = h;
            }
        }

        if (_dirty || now - _fullAt >= FullPeriod)
        {
            string why = _dirty ? _dirtyWhy : "czas";
            _dirty = false;
            _fullAt = now;
            FullScan(profile, why);
            _filterAt = now;
            Rebuild(profile);
            return;
        }

        if (now - _filterAt >= FilterPeriod)
        {
            _filterAt = now;
            Rebuild(profile);
        }
    }

    public static void RefreshNow()
    {
        var profile = SceneProfiles.Current;
        if (profile == null) return;
        UpdateRoom(profile);
        Rebuild(profile);
    }

    private static void UpdateRoom(ISceneProfile profile)
    {
        var feet = WorldRefs.Feet;
        if (!feet.HasValue) return;
        string room = null;
        try { room = profile.RoomOf(feet.Value); } catch { }
        if (room == PlayerRoom) return;
        string prev = PlayerRoom;
        PlayerRoom = room;
        if (room != null) Visited.Add(room);
        ModLog.Line("ROOM", $"{prev ?? "-"} -> {room ?? "-"}");
        MarkDirty("pokój");
        if (prev != null && room != null) Locomotion.OnRoomChanged(prev, room);
    }

    public static bool WasIn(string room) => room != null && Visited.Contains(room);

    private static int QuestsHash()
    {
        try
        {
            var w = WorldRefs.World;
            if (w == null) return 0;
            var q = w.transform.Find("Quests");
            if (q == null) return 0;
            int h = 17;
            for (int i = 0; i < q.childCount; i++)
            {
                var c = q.GetChild(i);
                h = h * 31 + (c.gameObject.activeSelf ? 1 : 0) + i * 7;
                for (int j = 0; j < c.childCount && j < 64; j++)
                    h = h * 31 + (c.GetChild(j).gameObject.activeSelf ? 1 : 0);
            }
            var acts = w.transform.Find("Acts");
            if (acts != null)
                for (int i = 0; i < acts.childCount; i++)
                    h = h * 31 + (acts.GetChild(i).gameObject.activeSelf ? 3 : 2) + i * 11;
            return h == 0 ? 1 : h;
        }
        catch { return 0; }
    }

    private static bool InActiveScene(GameObject go, int handle)
    {
        try { return go != null && go.scene.handle == handle; }
        catch { return false; }
    }

    private static void FullScan(ISceneProfile profile, string why)
    {
        int handle = SceneKind.ActiveHandle;
        Groups.Clear();
        DoorComps.Clear();
        var byKey = new Dictionary<IntPtr, InteractiveGroup>();
        int count = 0;
        try
        {
            foreach (var oi in Resources.FindObjectsOfTypeAll<ObjectInteractive>())
            {
                if (oi == null) continue;
                GameObject own;
                try { own = oi.gameObject; } catch { continue; }
                if (!InActiveScene(own, handle)) continue;
                GameObject target = null;
                try { target = oi.objectInteractive; } catch { }
                if (target == null) target = own;
                IntPtr key = target.Pointer;
                if (!byKey.TryGetValue(key, out var g))
                {
                    g = new InteractiveGroup { Go = target, Key = "oi:" + key.ToString("x") };
                    try { g.Col = target.GetComponent<Collider>() ?? target.GetComponentInChildren<Collider>(true); } catch { }
                    string colPath = UiText.PathOf(target);
                    string compPath = UiText.PathOf(own);
                    g.Path = colPath;
                    string name = null;
                    try { name = profile.InteractiveName(colPath, compPath); } catch { }
                    if (string.IsNullOrEmpty(name))
                    {
                        name = Strings.T("walk.generic_thing");
                        if (MissingLogged.Add(colPath))
                            ModLog.Line("MISSING-NAME", Settings.DevWalkRun.Value ? colPath + " | " + compPath : "(rzecz bez nazwy w profilu)");
                    }
                    g.Name = name;
                    try { g.Room = profile.RoomOf(g.Col != null ? g.Col.bounds.center : target.transform.position); } catch { }
                    byKey[key] = g;
                    Groups.Add(g);
                }
                g.Components.Add(oi);
                count++;
            }
        }
        catch (Exception ex) { ModLog.Verbose("TARGETS", "ObjectInteractive: " + ex.Message); }

        try
        {
            foreach (var d in Resources.FindObjectsOfTypeAll<ObjectDoor>())
            {
                if (d == null) continue;
                GameObject go;
                try { go = d.gameObject; } catch { continue; }
                if (!InActiveScene(go, handle)) continue;
                string path = UiText.PathOf(go);
                var def = profile.Doors.FirstOrDefault(x => path.EndsWith(x.PathSuffix, StringComparison.Ordinal));
                if (def == null) continue;
                DoorComps.Add((d, def, path));
            }
        }
        catch (Exception ex) { ModLog.Verbose("TARGETS", "ObjectDoor: " + ex.Message); }

        try { Furniture.Scan(profile); }
        catch (Exception ex) { ModLog.Verbose("TARGETS", "wyposażenie: " + ex.Message); }

        ModLog.Verbose("TARGETS", $"przegląd ({why}): komponentów użycia {count}, rzeczy {Groups.Count}, drzwi {DoorComps.Count}");
    }

    private static void Rebuild(ISceneProfile profile)
    {
        var list = new List<Target>();
        var feet = WorldRefs.Feet ?? Vector3.zero;
        var eyes = WorldRefs.Eyes ?? feet + Vector3.up * 1.6f;
        string room = PlayerRoom;
#if FULL
        try { Collectibles.Prepare(); } catch { }
#endif

        foreach (var g in Groups)
        {
            if (!WorldRefs.Alive(g.Go)) continue;
            ObjectInteractive live = null;
            bool frozen = false;
            try
            {
                if (g.Go.activeInHierarchy)
                    foreach (var oi in g.Components)
                    {
                        if (!WorldRefs.Alive(oi)) continue;
                        if (!oi.enabled || !oi.gameObject.activeInHierarchy || !oi.active) continue;
                        live = oi;
                        break;
                    }
#if FULL
                if (live == null && g.LastCenter.HasValue)
                {
                    try { frozen = profile.KeepFrozen(g.Go); } catch { frozen = false; }
                    if (!frozen)
                        foreach (var oi in g.Components)
                        {
                            try { if (WorldRefs.Alive(oi) && profile.KeepFrozen(oi.gameObject)) { frozen = true; break; } } catch { }
                        }
                }
#endif
            }
            catch { continue; }
            if (live == null && !frozen) continue;
#if FULL
            if (live != null)
            {
                try { g.LastCenter = g.Col != null && g.Col.enabled && g.Go.activeInHierarchy ? g.Col.bounds.center : g.Go.transform.position; } catch { }
            }
            else
            {
                foreach (var oi in g.Components) { if (WorldRefs.Alive(oi)) { live = oi; break; } }
                if (live == null) continue;
            }
            var lastCenter = g.LastCenter ?? Vector3.zero;
#endif

            var t = new Target
            {
                Key = g.Key,
                Group = TargetGroup.Things,
                Kind = TargetKind.Interactive,
                Name = g.Name,
                Go = g.Go,
                Col = g.Col,
                Oi = live,
                Room = g.Room,
                Path = g.Path,
            };
#if FULL
            if (frozen) t.Pos = () => lastCenter;
            try { Collectibles.Decorate(t); } catch { }
#endif
            list.Add(t);
        }

        foreach (var (comp, def, path) in DoorComps)
        {
            if (!WorldRefs.Alive(comp)) continue;
            try { if (!comp.gameObject.activeInHierarchy) continue; } catch { continue; }
            if (room != null && room != def.RoomA && room != def.RoomB) continue;
            string from = room ?? def.RoomA;
            string to = def.OtherRoom(from);
            var t = new Target
            {
                Key = "door:" + def.PathSuffix,
                Group = TargetGroup.Passages,
                Kind = TargetKind.Door,
                Name = profile.DoorLabel(def, from) ?? DoorName(profile, to),
                Go = comp.gameObject,
                Door = def,
                DoorComp = comp,
                Pos = () => def.Center + Vector3.up * 1.0f,
                Room = from,
                Path = path,
            };
            list.Add(t);
        }

        try { profile.AddTargets(list); }
        catch (Exception ex) { ModLog.Verbose("TARGETS", "profil: " + ex.Message); }

        try { Junctions.AddTargets(list, profile, room); }
        catch (Exception ex) { ModLog.Verbose("TARGETS", "rozgałęzienia: " + ex.Message); }

        try { GameWay.AddTargets(list, profile, room); }
        catch (Exception ex) { ModLog.Verbose("TARGETS", "dalsza droga: " + ex.Message); }

        try { Furniture.AddTargets(list, room); }
        catch (Exception ex) { ModLog.Verbose("TARGETS", "wyposażenie: " + ex.Message); }

        var visible = new List<Target>(list.Count);
        bool dark = Darkness.Active;
        foreach (var t in list)
        {
#if FULL
            bool col = false;
            try { col = Collectibles.Shown(t); } catch { }
            if (col)
            {
                bool? same = CollectiblesCore.SameRoom(Collectibles.RoomOf(t), room);
                if (same == false) continue;
                if (same == null && !Perceived(t, room, eyes)) continue;
                visible.Add(t);
                continue;
            }
#endif
            if (!Perceived(t, room, eyes)) continue;
            if (t.Kind == TargetKind.Interactive)
            {
                bool show = true;
                try { show = profile.ThingVisible(t); } catch { }
                if (!show) continue;
            }
#if FULL
            if (dark && t.GameWay == null && t.Kind != TargetKind.Door && t.Kind != TargetKind.FakeDoor && !Darkness.SeesTarget(t)) continue;
#else
            if (dark && t.Kind != TargetKind.Door && t.Kind != TargetKind.FakeDoor && !Darkness.SeesTarget(t)) continue;
#endif
            visible.Add(t);
        }

        visible.Sort((a, b) =>
        {
            int g = a.Group.CompareTo(b.Group);
            if (g != 0) return g;
            int n = PolishOrder.Compare(a.Name, b.Name);
            if (n != 0) return n;
            return a.FlatDistance(feet).CompareTo(b.FlatDistance(feet));
        });

        if (!SameList(visible))
        {
            Visible.Clear();
            Visible.AddRange(visible);
            Version++;
            if (Settings.VerboseLogging.Value)
            {
                int furniture = Visible.Count(x => x.Group == TargetGroup.Furniture);
                ModLog.Line("TARGETS", $"pokój={room ?? "-"}: "
                    + string.Join("; ", Visible.Where(x => x.Group != TargetGroup.Furniture).Select(x => $"[{(int)x.Group}] {x.Name}"))
                    + $"; wyposażenie: {furniture}");
            }
        }
        else
        {
            for (int i = 0; i < visible.Count; i++) Visible[i] = visible[i];
        }
    }

    private static bool SameList(List<Target> other)
    {
        if (other.Count != Visible.Count) return false;
        for (int i = 0; i < other.Count; i++)
            if (other[i].Key != Visible[i].Key || other[i].Name != Visible[i].Name) return false;
        return true;
    }

    public static string DoorName(ISceneProfile profile, string toRoom)
    {
        var info = profile.Room(toRoom);
        if (info == null) return Strings.T("walk.door_generic");
        if (!Settings.DoorNamesFromStart.Value && !WasIn(toRoom)) return Strings.T("walk.door_generic");
        return Strings.T("walk.door_to", info.Genitive);
    }

    private static bool Perceived(Target t, string room, Vector3 eyes)
    {
        if (t.Waypoint || t.GameWay != null) return true;
        float range = 0f;
        try { range = SceneProfiles.Current?.SightRange(room) ?? 0f; } catch { }
        if (range > 0f) return SightLine.Sees(eyes, t, range);
        if (t.Kind == TargetKind.Door) return true;
        if (t.Kind == TargetKind.Furniture) return t.Room == room;
        if (t.Kind == TargetKind.FakeDoor) return t.Room == null || room == null || t.Room == room;
        if (room == null && SceneKind.BuildIndex >= SceneKind.SixthLocationIndex && t.Kind != TargetKind.Door && t.Kind != TargetKind.Zone && t.Kind != TargetKind.State)
            return Sight.Clear(eyes, t.Center, t.Go);
        if (t.Room == null || room == null) return true;
        if (t.Room == room) return true;
        if (DoorComps.Count == 0) return Sight.Clear(eyes, t.Center, t.Go);

        var door = DoorComps.FirstOrDefault(d =>
            (d.Def.RoomA == room && d.Def.RoomB == t.Room) || (d.Def.RoomB == room && d.Def.RoomA == t.Room));
        if (door.Comp == null || !WorldRefs.Alive(door.Comp)) return false;
        bool open;
        try { open = Mathf.Abs(door.Comp.angleNow) > 5f; } catch { open = false; }
        if (!open) return false;
        return Sight.Clear(eyes, t.Center, t.Go);
    }

    public static HashSet<string> PresentThingKeys()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in Groups)
        {
            try { if (WorldRefs.Alive(g.Go) && g.Go.activeInHierarchy) set.Add(g.Key); }
            catch { }
        }
        return set;
    }

    public static (ObjectDoor Comp, DoorDef Def) DoorBetween(string a, string b)
    {
        foreach (var d in DoorComps)
            if ((d.Def.RoomA == a && d.Def.RoomB == b) || (d.Def.RoomA == b && d.Def.RoomB == a))
                return (d.Comp, d.Def);
        return (null, null);
    }

    public static int DoorsOpenHash()
    {
        int h = 17;
        foreach (var d in DoorComps)
        {
            try { h = h * 31 + (WorldRefs.Alive(d.Comp) && d.Comp.open ? 1 : 0) + (WorldRefs.Alive(d.Comp) && d.Comp.gameObject.activeInHierarchy ? 2 : 0); }
            catch { }
        }
        return h;
    }

    public static ObjectDoor DoorComp(DoorDef def)
    {
        foreach (var d in DoorComps) if (d.Def == def) return d.Comp;
        return null;
    }
}

public static class Sight
{
    public const int Mask = (1 << 0) | (1 << 11);

    public static bool Clear(Vector3 from, Vector3 to, GameObject self)
    {
        try
        {
            var dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.05f) return true;
            if (!Physics.Raycast(from, dir / dist, out RaycastHit hit, dist, Mask, QueryTriggerInteraction.Ignore)) return true;
            var col = hit.collider;
            if (col == null) return true;
            if (SeeThrough(col))
            {
                var raw = Physics.RaycastAll(from, dir / dist, dist, Mask, QueryTriggerInteraction.Ignore);
                if (raw == null) return true;
                var hits = new List<RaycastHit>(raw.Length);
                foreach (var h0 in raw) hits.Add(h0);
                hits.Sort((a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits)
                {
                    if (h.collider == null || SeeThrough(h.collider)) continue;
                    return Judge(h, self, dist);
                }
                return true;
            }
            return Judge(hit, self, dist);
        }
        catch { return true; }
    }

    private static bool SeeThrough(Collider c)
    {
        try { return Scenes.SceneProfiles.Current?.SeeThrough(c) ?? false; } catch { return false; }
    }

    private static bool Judge(RaycastHit hit, GameObject self, float dist)
    {
        try
        {
            var col = hit.collider;
            if (col == null) return true;
            if (self != null)
            {
                var hgo = col.gameObject;
                if (hgo.Pointer == self.Pointer) return true;
                if (hgo.transform.IsChildOf(self.transform)) return true;
                bool shell = SceneKind.BuildIndex >= SceneKind.SeventhLocationIndex && SightLine.IsShell(hgo);
                if (self.transform.IsChildOf(hgo.transform) && !shell) return true;
            }
            return hit.distance >= dist - 0.25f;
        }
        catch { return true; }
    }
}

public static class PolishOrder
{
    private const string Alphabet = "aąbcćdeęfghijklłmnńoóprsśtuvwxyzźżq";

    private static int Rank(char c)
    {
        c = char.ToLowerInvariant(c);
        int i = Alphabet.IndexOf(c);
        if (i >= 0) return 1000 + i;
        if (char.IsDigit(c)) return 500 + (c - '0');
        return c;
    }

    public static int Compare(string a, string b)
    {
        a ??= string.Empty; b ??= string.Empty;
        int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i < n; i++)
        {
            int d = Rank(a[i]).CompareTo(Rank(b[i]));
            if (d != 0) return d;
        }
        return a.Length.CompareTo(b.Length);
    }
}
