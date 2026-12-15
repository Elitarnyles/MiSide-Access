#if FULL
using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location7;

internal sealed class Location7Herd
{
    private readonly Location7Profile _p;
    public Location7Herd(Location7Profile p) { _p = p; }

    private Location7_DoorChibi _door;
    private float _doorSearchAt = float.NegativeInfinity;
    private readonly Dictionary<IntPtr, (Vector3 Pos, float At, float MovedAt)> _motion = new();
    private int _lastCount = -1;
    private bool _nomarchSaid;

    private static readonly Vector3 SadPoint = new(-16.26f, 1.0f, -28.61f);

    public void Reset()
    {
        _door = null;
        _doorSearchAt = float.NegativeInfinity;
        _motion.Clear();
        _lastCount = -1;
    }

    private static string S(string k) => Location7Strings.Get(k);

    internal Location7_DoorChibi Door
    {
        get
        {
            if (_door != null && WorldRefs.Alive(_door)) return _door;
            _door = null;
            float now = Time.realtimeSinceStartup;
            if (now - _doorSearchAt < 1f) return null;
            _doorSearchAt = now;
            try
            {
                foreach (var d in UnityEngine.Object.FindObjectsOfType<Location7_DoorChibi>())
                    if (d != null && SceneKind.InLocation(d.gameObject)) { _door = d; break; }
            }
            catch { }
            return _door;
        }
    }

    internal string Counter()
    {
        var d = Door;
        if (d == null) return null;
        try
        {
            string now = UiText.Collapse(d.textNow?.text ?? string.Empty);
            if (now.Length == 0) now = d.chibiCountNow.ToString();
            string need = "3";
            var t = d.textNow?.transform.parent?.Find("Text Need");
            var nt = t != null ? t.GetComponent<UnityEngine.UI.Text>() : null;
            if (nt != null) { string s = UiText.Collapse(nt.text ?? string.Empty); if (s.Length > 0) need = s; }
            return Location7Strings.F("counter", now, need);
        }
        catch { return null; }
    }

    internal int Count
    {
        get { var d = Door; try { return d != null ? d.chibiCountNow : -1; } catch { return -1; } }
    }

    internal Vector3? LiftPoint
    {
        get
        {
            var d = Door;
            try { var t = d?.pointDoor; return t != null ? t.position + Vector3.up * 0.3f : (Vector3?)null; } catch { return null; }
        }
    }

    private readonly Dictionary<int, float> _seenAt = new();

    internal List<(GameObject Go, int Index, bool Sad)> SeenSmalls()
    {
        var all = Smalls();
        var eyes = WorldRefs.Eyes;
        float now = Time.realtimeSinceStartup;
        var seen = new List<(GameObject, int, bool)>();
        foreach (var s in all)
        {
            bool vis = false;
            try
            {
                var p = s.Go.transform.position;
                vis = eyes.HasValue && (Sight.Clear(eyes.Value, p + Vector3.up * 0.25f, s.Go) || Sight.Clear(eyes.Value, p + Vector3.up * 0.1f, s.Go));
            }
            catch { vis = false; }
            if (vis) _seenAt[s.Index] = now;
            if (vis || (_seenAt.TryGetValue(s.Index, out float at) && now - at < 0.8f)) seen.Add(s);
        }
        return seen;
    }

    internal List<(GameObject Go, int Index, bool Sad)> Smalls()
    {
        var list = new List<(GameObject, int, bool)>();
        var d = Door;
        if (d == null) return list;
        try
        {
            var arr = d.chibis;
            if (arr == null) return list;
            for (int i = 0; i < arr.Length; i++)
            {
                var go = arr[i];
                if (go == null || !WorldRefs.Alive(go) || !go.activeInHierarchy) continue;
                list.Add((go, i, go.name.EndsWith("Sad", StringComparison.Ordinal)));
            }
        }
        catch { }
        try
        {
            var room = _p.Back("Room ChibiPlayers");
            if (room != null && !list.Any(x => x.Item3))
                for (int i = 0; i < room.childCount; i++)
                {
                    var c = room.GetChild(i);
                    if (c != null && c.name.EndsWith(" Sad", StringComparison.Ordinal) && c.gameObject.activeInHierarchy && c.GetComponent<UnityEngine.AI.NavMeshAgent>() != null)
                        list.Add((c.gameObject, 100, true));
                }
        }
        catch { }
        return list;
    }

    private static bool Sitting(GameObject go)
    {
        try { var p = go.transform.position; return new Vector2(p.x - SadPoint.x, p.z - SadPoint.z).magnitude < 0.6f; }
        catch { return false; }
    }

    private bool Moving(GameObject go)
    {
        float now = Time.realtimeSinceStartup;
        Vector3 p;
        try { p = go.transform.position; } catch { return false; }
        var k = go.Pointer;
        if (!_motion.TryGetValue(k, out var m)) { _motion[k] = (p, now, float.NegativeInfinity); return false; }
        if (now - m.At > 0.2f)
        {
            float moved = new Vector2(p.x - m.Pos.x, p.z - m.Pos.z).magnitude;
            m = (p, now, moved > 0.05f ? now : m.MovedAt);
            _motion[k] = m;
        }
        return now - m.MovedAt < 0.5f;
    }

    internal static bool IsSmall(Target t) => t != null && t.Key != null && t.Key.StartsWith("char:ludzik", StringComparison.Ordinal);

    internal string Activity(GameObject go, bool sad)
    {
        if (sad && Sitting(go)) return S("a.small_sits");
        return Moving(go) ? S("a.small_runs") : S("a.small_stands");
    }

    public void AddTargets(List<Target> list, string room)
    {
        if (room != "kartony") return;
        var feet = WorldRefs.FeetOrZero;
        foreach (var (go, idx, sad) in SeenSmalls())
        {
            var g = go;
            bool sits = sad && Sitting(go);
            list.Add(new Target
            {
                Key = "char:ludzik:" + idx,
                Group = TargetGroup.Characters,
                Kind = TargetKind.Character,
                Name = sits ? S("t.small_sit") : S("t.small"),
                Go = g,
                Pos = () => { try { return g.transform.position + Vector3.up * 0.2f; } catch { return Vector3.zero; } },
                Room = "kartony",
                Describe = () => DescribeSmall(g, sad),
                Path = "(ludzik)",
            });
        }
        var lp = LiftPoint;
        if (lp.HasValue && Door != null)
        {
            var go = Door.gameObject;
            list.Add(new Target
            {
                Key = "l7:lift",
                Group = TargetGroup.Things,
                Kind = TargetKind.State,
                Name = S("t.lift"),
                Go = go,
                Pos = () => LiftPoint ?? lp.Value,
                Room = "kartony",
                Describe = () => Location7Strings.F("d.lift", Counter() ?? "?"),
                Path = "(drzwiczki)",
            });
        }
    }

    private string DescribeSmall(GameObject go, bool sad)
    {
        var parts = new List<string>();
        string a = Activity(go, sad);
        if (!string.IsNullOrEmpty(a)) parts.Add(WalkNav.Capital(a) + ".");
        var lp = LiftPoint;
        if (lp.HasValue)
        {
            var feet = WorldRefs.FeetOrZero;
            float d = new Vector2(lp.Value.x - feet.x, lp.Value.z - feet.z).magnitude;
            parts.Add(Location7Strings.F("d.small_door", Geo.Meters(d), Geo.HourAt(Geo.HourOf(feet, lp.Value, Look.Yaw))));
        }
        return string.Join(" ", parts);
    }

    public string NoMarch(Target t)
    {
        if (!IsSmall(t)) return null;
        if (_nomarchSaid) return S("small.nomarch_short");
        _nomarchSaid = true;
        return S("small.nomarch");
    }

    public string F1()
    {
        if (Targets.PlayerRoom != "kartony") return null;
        var smalls = SeenSmalls();
        if (smalls.Count == 0 && Count < 0) return null;
        var feet = WorldRefs.FeetOrZero;
        float yaw = Look.Yaw;
        var parts = new List<string> { WalkNav.WhereText() };
        if (smalls.Count == 0) parts.Add(S("f1.herd_none"));
        else
        {
            var near = smalls.Select(s => s.Go).OrderBy(g => { try { var p = g.transform.position; return new Vector2(p.x - feet.x, p.z - feet.z).magnitude; } catch { return 99f; } }).First();
            var np = near.transform.position;
            parts.Add(Location7Strings.F("f1.herd", smalls.Count, Geo.Meters(new Vector2(np.x - feet.x, np.z - feet.z).magnitude), Geo.HourAt(Geo.HourOf(feet, np, yaw))));
        }
        var lp = LiftPoint;
        if (lp.HasValue)
            parts.Add(Location7Strings.F("f1.lift", Geo.Meters(new Vector2(lp.Value.x - feet.x, lp.Value.z - feet.z).magnitude), Geo.HourAt(Geo.HourOf(feet, lp.Value, yaw)), Counter() ?? "?"));
        return string.Join(" ", parts);
    }

    public void Tick()
    {
        int n = Count;
        if (n < 0) return;
        if (_lastCount < 0) { _lastCount = n; return; }
        if (n == _lastCount) return;
        _lastCount = n;
        if (A11y.RealTime.HerdGuide.Active)
        {
            SceneBeats.Skip("l7.count." + n);
            ModLog.Line("BEAT", $"l7.count.{n}: licznik mówi automat zaganiania");
            return;
        }
        string c = Counter() ?? n.ToString();
        SceneBeats.Once("l7.count." + n, Location7Strings.F("b.lift_count", c));
    }

    public void CollectWorldTexts(List<WorldText> list)
    {
        if (!Settings.ReadOverheadTexts.Value) return;
        if (Targets.PlayerRoom != "kartony") return;
        try
        {
            foreach (var ct in UnityEngine.Object.FindObjectsOfType<Location7_ChibiText>())
            {
                if (ct == null || !ct.gameObject.activeInHierarchy || !SceneKind.InLocation(ct.gameObject)) continue;
                string a = UiText.Collapse(ct.textA?.text ?? string.Empty);
                string b = UiText.Collapse(ct.textB?.text ?? string.Empty);
                string text = a.Length > 0 ? a : b;
                if (b.Length > 0 && a.Length > 0 && b != a) text = a + " " + b;
                if (text.Length == 0) continue;
                list.Add(new WorldText
                {
                    Key = "small:" + ct.GetInstanceID(),
                    Prefix = S("text.small"),
                    Text = text,
                    Position = ct.transform.position,
                    Go = ct.gameObject,
                    StableSeconds = 0.25f,
                    ReadDistance = 8f,
                    Chatter = true,
                });
            }
        }
        catch (Exception ex) { ModLog.Verbose("L7", "napisy nad ludzikami: " + ex.Message); }
    }
}
#endif
