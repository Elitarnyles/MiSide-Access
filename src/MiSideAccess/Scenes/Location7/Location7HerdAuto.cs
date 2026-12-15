#if FULL
using Il2Cpp;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Game;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location7;

internal sealed class Location7HerdAuto : IHerdSequence
{
    private readonly Location7Profile _p;
    public Location7HerdAuto(Location7Profile p) { _p = p; }

    private static string S(string k) => Location7Strings.Get(k);

    public string Id => "l7-zaganianie";

    public bool Active
    {
        get
        {
            if (Targets.PlayerRoom != "kartony") return false;
            var d = _p.Herd.Door;
            if (d == null) return false;
            foreach (var c in Smalls())
                if (Herdable(c)) return true;
            return false;
        }
    }

    public int Need => 3;

    public int Count => _p.Herd.Count;

    private Vector3? _goal;

    public Vector3 GoalPoint
    {
        get
        {
            if (_goal.HasValue) return _goal.Value;
            try { var t = _p.Herd.Door?.pointDoor; if (t != null) { _goal = t.position; return _goal.Value; } } catch { }
            return new Vector3(-6.69f, 1.0f, -32.39f);
        }
    }

    public float GoalRadius => 1.5f;

    public float FleeRadius => 0.85f;

    public Rect Area
    {
        get
        {
            try
            {
                var room = _p.Back("Room ChibiPlayers");
                var col = room != null ? room.GetComponent<Collider>() : null;
                if (col != null)
                {
                    var b = col.bounds;
                    if (b.size.x > 4f && b.size.z > 4f && b.size.x < 20f && b.size.z < 20f)
                        return Rect.MinMaxRect(b.min.x - 0.3f, b.min.z - 0.3f, b.max.x + 0.3f, b.max.z + 0.3f);
                }
            }
            catch { }
            return Rect.MinMaxRect(-16.8f, -36.0f, -6.6f, -28.2f);
        }
    }

    public float FloorY => WorldRefs.FeetOrZero.y;

    public int AreaMask
    {
        get
        {
            foreach (var c in Smalls())
            {
                try { var a = c.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (a != null) return a.areaMask; } catch { }
            }
            return UnityEngine.AI.NavMesh.AllAreas;
        }
    }

    private readonly List<GameObject> _smalls = new();
    private float _smallsAt = float.NegativeInfinity;

    private List<GameObject> Smalls()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _smallsAt < 0.5f) { _smalls.RemoveAll(c => c == null || !WorldRefs.Alive(c)); return _smalls; }
        _smallsAt = now;
        _smalls.Clear();
        var d = _p.Herd.Door;
        if (d == null) return _smalls;
        try
        {
            var arr = d.chibis;
            if (arr == null) return _smalls;
            for (int i = 0; i < arr.Length; i++)
            {
                var go = arr[i];
                if (go != null && WorldRefs.Alive(go)) _smalls.Add(go);
            }
        }
        catch { }
        return _smalls;
    }

    private static bool Herdable(GameObject go)
    {
        try
        {
            if (go == null || !WorldRefs.Alive(go) || !go.activeInHierarchy) return false;
            if (go.name.EndsWith("Sad", StringComparison.Ordinal)) return false;
            var a = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
            return a != null && a.enabled;
        }
        catch { return false; }
    }

    public void Agents(List<HerdAgent> list)
    {
        foreach (var go in Smalls())
        {
            if (!Herdable(go)) continue;
            try
            {
                var p = go.transform.position;
                list.Add(new HerdAgent { Id = go.GetInstanceID(), X = p.x, Z = p.z, Busy = false });
            }
            catch { }
        }
    }

    public string IntroText => S("herd.intro");

    public string RemainingText(int left) => left switch
    {
        <= 0 => S("herd.done"),
        1 => S("herd.left1"),
        2 => S("herd.left2"),
        3 => S("herd.left3"),
        4 => S("herd.left4"),
        _ => Location7Strings.F("herd.leftn", left),
    };

    public string DoneText => S("herd.done");
}
#endif
