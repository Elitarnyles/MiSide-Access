using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class WalkNav
{
    private static string _selKey;
    private static int _selIndex;
    private static TargetGroup _group = TargetGroup.Things;

    public static TargetGroup Group => _group;

    public static string SelectedKey => _selKey;

    public static void Reset()
    {
        _selKey = null;
        _selIndex = 0;
        _group = TargetGroup.Things;
        LastReadKey = null;
        LockTried.Clear();
    }

    private static readonly HashSet<DoorDef> LockTried = new();

    public static void NoteLockTried(DoorDef d)
    {
        if (d != null) LockTried.Add(d);
    }

    private static List<Target> GroupList(TargetGroup g) => Targets.InGroup(g).ToList();

    public static Target Selected
    {
        get
        {
            var list = GroupList(_group);
            var t = list.FirstOrDefault(x => x.Key == _selKey);
            if (t != null) { _selIndex = list.IndexOf(t); return t; }
            string moved = Furniture.MovedTo(_selKey);
            var thing = moved == null ? null : Targets.ByKey(moved);
            if (thing != null)
            {
                _group = thing.Group;
                _selKey = thing.Key;
                _selIndex = Math.Max(0, GroupList(_group).FindIndex(x => x.Key == thing.Key));
                return thing;
            }
            if (list.Count == 0) return null;
            _selIndex = Math.Clamp(_selIndex, 0, list.Count - 1);
            t = list[_selIndex];
            _selKey = t.Key;
            return t;
        }
    }

    public static void Select(Target t)
    {
        if (t == null) return;
        _group = t.Group;
        _selKey = t.Key;
        var list = GroupList(_group);
        _selIndex = Math.Max(0, list.FindIndex(x => x.Key == t.Key));
    }

    internal static string LastReadKey { get; private set; }

    public static void Step(int dir)
    {
        Targets.RefreshNow();
        var before = _group;
        var cur = Selected;
        var list = GroupList(_group);
        if (list.Count == 0)
        {
            Say(Strings.T("walk.group_empty", GroupName(_group)));
            return;
        }
        int i = cur == null ? -1 : list.FindIndex(x => x.Key == cur.Key);
        if (_group != before && i >= 0)
        {
            _selIndex = i;
            _selKey = cur.Key;
            LastReadKey = cur.Key;
            Say(GroupHead(_group, list.Count) + " " + ReadText(cur));
            return;
        }
        i = i < 0 ? (dir > 0 ? 0 : list.Count - 1) : (i + dir + list.Count) % list.Count;
        _selIndex = i;
        _selKey = list[i].Key;
        LastReadKey = _selKey;
        Say(ReadText(list[i]));
    }

    public static string ReadSelectedText()
    {
        var before = _group;
        var t = Selected;
        if (t == null || _group == before) return ReadText(t);
        return GroupHead(_group, GroupList(_group).Count) + " " + ReadText(t);
    }

    private static string GroupHead(TargetGroup g, int count) =>
        Strings.T("walk.group_line", GroupName(g), Strings.Count(count, "walk.target_forms"));

    public static void StepGroup(int dir)
    {
        Targets.RefreshNow();
        int g = ((int)_group + dir + TargetGroups.Count) % TargetGroups.Count;
        _group = (TargetGroup)g;
        var list = GroupList(_group);
        _selIndex = 0;
        _selKey = list.Count > 0 ? list[0].Key : null;
        LastReadKey = _selKey;
        if (list.Count == 0)
        {
            Say(Strings.T("walk.group_empty", GroupName(_group)));
            return;
        }
        Say(GroupHead(_group, list.Count) + " " + ReadText(list[0]));
    }

    public static string GroupName(TargetGroup g) => Strings.T("walk.group." + (int)g);

    private static void Say(string text) => Speech.SayVerbatim(text, "walk-nav");

    public static string ReadText(Target t)
    {
        if (t == null) return Strings.T("walk.no_target");
        var feet = WorldRefs.Feet ?? Vector3.zero;
        var list = GroupList(t.Group);
        int i = list.FindIndex(x => x.Key == t.Key);
        int n = list.Count;
        string pos = i >= 0 ? Strings.T("state.position", i + 1, n) : string.Empty;
        if (t.Surrounds) return Strings.T("walk.target_around", t.Name, pos, t.Glows ? Strings.T("walk.glows") : string.Empty);
        string dist = Geo.Meters(t.FlatDistance(feet));
        string hour = Geo.HourText(HourOf(t));
        string extra = HeightNote(t, feet) + (t.Glows ? Strings.T("walk.glows") : string.Empty);
        return Strings.T("walk.target", t.Name, pos, dist, hour, extra);
    }

    public static int HourOf(Target t)
    {
        var feet = WorldRefs.Feet ?? Vector3.zero;
        float yaw = Look.Yaw;
        var p = t.ClosestPoint(feet);
        if ((new Vector2(p.x - feet.x, p.z - feet.z)).sqrMagnitude < 0.0025f) p = t.Center;
        return Geo.HourOf(feet, p, yaw);
    }

    private static string HeightNote(Target t, Vector3 feet)
    {
        if (t.Kind == TargetKind.Door || t.Kind == TargetKind.FakeDoor || t.Kind == TargetKind.Moving || t.Kind == TargetKind.Zone) return string.Empty;
        float h = t.Center.y - feet.y;
        if (h < 0.5f && t.Kind != TargetKind.Furniture) return Strings.T("walk.low");
        if (h > 1.9f) return Strings.T("walk.high");
        return string.Empty;
    }

    public static string DescribeText(Target t)
    {
        if (t == null) return Strings.T("walk.no_target");
        var parts = new List<string> { t.Name + "." };
        try
        {
            string d = t.Describe?.Invoke();
            if (!string.IsNullOrWhiteSpace(d)) parts.Add(d);
        }
        catch { }
        try
        {
            string extra = SceneProfiles.Current?.DescribeExtra(t);
            if (!string.IsNullOrWhiteSpace(extra)) parts.Add(extra);
        }
        catch { }
        if (t.WorldTextKey != null)
        {
            string text = Story.WorldTextWatcher.CurrentText(t.WorldTextKey);
            if (!string.IsNullOrEmpty(text)) parts.Add(text);
        }

        var feet = WorldRefs.Feet ?? Vector3.zero;
        switch (t.Kind)
        {
            case TargetKind.Interactive:
                float d = t.FlatDistance(feet);
                parts.Add(d <= Interact.Reach ? Strings.T("walk.desc_reach") : Strings.T("walk.desc_far", Geo.Meters(d)));
                break;
            case TargetKind.Door:
                parts.Add(DoorState(t));
                break;
            case TargetKind.FakeDoor:
                break;
        }
        return string.Join(" ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    public static string DoorState(Target t)
    {
        try
        {
            var c = t.DoorComp;
            if (c == null || !WorldRefs.Alive(c)) return string.Empty;
            if (!c.lockDoor && t.Door != null) LockTried.Remove(t.Door);
            if (c.lockDoor && t.Door != null && LockTried.Contains(t.Door)) return Strings.T("walk.desc_locked");
            return Mathf.Abs(c.angleNow) > 5f ? Strings.T("walk.desc_door_open") : Strings.T("walk.desc_door_closed");
        }
        catch { return string.Empty; }
    }

    public static string WhereText()
    {
        var profile = SceneProfiles.Current;
        var feet = WorldRefs.Feet;
        if (profile == null || !feet.HasValue) return Strings.T("walk.unknown_place");

        string place = Targets.PlayerRoom ?? profile.RoomOf(feet.Value);
        string special = null;
        try { special = profile.WhereOverride(place); } catch { }
        if (!string.IsNullOrEmpty(special)) return special;

        foreach (var d in profile.Doors)
        {
            float side = d.Side(feet.Value);
            var along = feet.Value - d.Center;
            along.y = 0f;
            var lateral = along - d.Normal * Vector3.Dot(along, d.Normal);
            if (Mathf.Abs(side) < 0.4f && lateral.magnitude < 0.7f)
            {
                var a = profile.Room(d.RoomA); var b = profile.Room(d.RoomB);
                if (a != null && b != null) return Strings.T("walk.where_door", a.Instrumental, b.Instrumental);
            }
        }

        string room = Targets.PlayerRoom ?? profile.RoomOf(feet.Value);
        var info = profile.Room(room);
        if (info == null) return Strings.T("walk.unknown_place");
        return Strings.T("walk.where_room", Capital(info.Nominative));
    }

    public static string Capital(string s) =>
        string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
}
