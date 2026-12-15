#if FULL
using System.IO.Compression;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Scenes.Location11;

internal sealed class Location11Chase : IGazeSequence
{
    private readonly Location11Profile _p;
    private readonly List<GazeMob> _mobs = new();
    private float _mobsAt = float.NegativeInfinity;
    private bool _dryStarted, _finished;
    private static GazeLayout _layout;

    public Location11Chase(Location11Profile p) { _p = p; }

    public void Reset()
    {
        _mobs.Clear();
        _mobsAt = float.NegativeInfinity;
        _dryStarted = false;
        _finished = false;
        _secondDryLogged = false;
    }

    public string Id => "pościg13";

    private static string S(string key) => Location11Strings.Get(key);

    internal static bool InArea(Vector3 f) => f.x > -31f && f.x < 36f && f.z > -113f && f.z < -46f && f.y < 2f;

    internal static bool OnGallery(Vector3 f) => f.y > -1.5f && f.x > 1.5f && f.x < 21f && f.z < -78f && f.z > -98f;

    public bool Armed
    {
        get
        {
            if (Finished) return false;
            var f = WorldRefs.FeetOrZero;
            return InArea(f) && !OnGallery(f);
        }
    }

    public int Stage
    {
        get
        {
            if (Finished) return 3;
            var f = WorldRefs.FeetOrZero;
            if (!InArea(f)) return 0;
            WatchSecondDry();
            if (f.y < -1.0f) return 2;
            if (_dryStarted) return 1;
            foreach (var m in Mobs)
            {
                try
                {
                    if (m != null && !SecondPartMob(m) && m.active && !m.stop && m.gameObject.activeInHierarchy)
                    {
                        _dryStarted = true;
                        ModLog.Line("L11", "pościg: pierwsza figura czynna");
                        return 1;
                    }
                }
                catch { }
            }
            return 0;
        }
    }

    private bool _secondDryLogged;

    internal bool SecondDryWoke => _secondDryLogged;

    private void WatchSecondDry()
    {
        if (_secondDryLogged) return;
        int n = 0;
        foreach (var m in _mobs)
        {
            try { if (m != null && !SecondPartMob(m) && m.active && m.gameObject.activeInHierarchy) n++; } catch { }
        }
        if (n >= 2) { _secondDryLogged = true; ModLog.Line("L11", "DRUGA FIGURA części suchej obudzona"); }
    }

    internal bool Started => _dryStarted;

    internal bool Finished
    {
        get
        {
            if (!_finished && _dryStarted)
            {
                var fq = WorldRefs.Feet;
                if (fq.HasValue)
                {
                    var f = fq.Value;
                    if (OnGallery(f) || !InArea(f)) { _finished = true; ModLog.Line("L11", FormattableString.Invariant($"pościg skończony: gracz {f.x:F2};{f.y:F2};{f.z:F2}")); }
                }
            }
            return _finished;
        }
    }

    public IReadOnlyList<GazeMob> Mobs
    {
        get
        {
            float now = Time.realtimeSinceStartup;
            bool stale = _mobs.Count < 8 && now - _mobsAt > 2f;
            if (!stale)
            {
                foreach (var m in _mobs) if (!WorldRefs.Alive(m)) { stale = true; break; }
            }
            if (stale)
            {
                _mobsAt = now;
                _mobs.Clear();
                try
                {
                    foreach (var m in Resources.FindObjectsOfTypeAll<GazeMob>())
                    {
                        if (m == null) continue;
                        var go = m.gameObject;
                        if (go == null || go.scene.buildIndex < 0 || !SceneKind.InLocation(go)) continue;
                        var pos = m.transform.position;
                        if (!InArea(pos)) continue;
                        _mobs.Add(m);
                    }
                }
                catch (Exception ex) { ModLog.Verbose("L11", "figury: " + ex.Message); }
                _mobs.Sort((a, b) =>
                {
                    int c = SecondPartMob(a).CompareTo(SecondPartMob(b));
                    if (c != 0) return c;
                    var pa = a.transform.position; var pb = b.transform.position;
                    c = pa.x.CompareTo(pb.x);
                    return c != 0 ? c : pa.z.CompareTo(pb.z);
                });
                if (_mobs.Count > 0 && Speech.TestSink)
                    ModLog.Line("L11", "figury pościgu: " + string.Join(" ", _mobs.Select((m, i) => { var p = m.transform.position; return FormattableString.Invariant($"{i}:{p.x:F1};{p.y:F1};{p.z:F1} v{m.speedNav:F0}{(m.active ? " czynna" : "")}"); })));
            }
            return _mobs;
        }
    }

    public bool SecondPartMob(GazeMob m)
    {
        try { return m != null && m.speedNav > 3.5f; } catch { return false; }
    }

    public ObjectInteractive Finish
    {
        get
        {
            var go = _p.Bk("Room 5/Ladder");
            if (go == null) return null;
            try { return go.GetComponent<ObjectInteractive>() ?? go.GetComponentInChildren<ObjectInteractive>(); } catch { return null; }
        }
    }

    public int LegFor(Vector3 feet) => feet.y < -1.0f ? Layout.SecondPart : 0;

    public string Text(string key, bool autoOn) => key switch
    {
        "start" => S(autoOn ? "g.start_on" : "g.start_off"),
        "wake" => S(autoOn ? "g.wake_on" : "g.wake_off"),
        "fail" => S(autoOn ? "g.fail" : "g.fail_off"),
        "finish" => S("g.finish"),
        "flash_hold" => S("g.flash_hold"),
        "flash_go" => S("g.flash_go"),
        "flash_skip" => S("g.flash_skip"),
        "flash_unsafe" => S("g.flash_unsafe"),
        _ => null,
    };

    public GazeLayout Layout => _layout ??= BuildLayout();

    private static GazeLayout BuildLayout()
    {
        var g = Decode();
        return new GazeLayout
        {
            Grid = g,
            Route = new (float, float, float)[]
            {
                (-27.0f, -62.4f, 0.6f), (-27.0f, -73.5f, 0.6f), (-27.0f, -86.3f, 0.6f), (-19.6f, -88.2f, 0.4f),
                (-10.6f, -62.0f, 0.6f), (18.5f, -60.6f, 0.6f), (18.5f, -88.1f, 0.5f), (12.5f, -88.1f, 0.9f),
            },
            SecondPart = 4,
            Forbid = (x, z) => x > -21.6f && x < -13.3f && z > -70.9f && z < -64.6f,
            SafeX = 11.0f, SafeZ = -88.1f, SafeR = 2.9f,
            TurnRate = 720f,
        };
    }

    private static GazeGrid Decode()
    {
        var g = new GazeGrid(Location11ChaseGrid.X0, Location11ChaseGrid.Z0, Location11ChaseGrid.Cell, Location11ChaseGrid.NX, Location11ChaseGrid.NZ);
        try
        {
            var raw = Convert.FromBase64String(Location11ChaseGrid.Data);
            using var ms = new MemoryStream(raw);
            using var ds = new DeflateStream(ms, CompressionMode.Decompress);
            using var outm = new MemoryStream();
            ds.CopyTo(outm);
            var bits = outm.ToArray();
            int n = g.NX * g.NZ, cnt = 0;
            for (int k = 0; k < n && (k >> 3) < bits.Length; k++)
            {
                if (((bits[k >> 3] >> (k & 7)) & 1) != 0) { g.Walk[k] = 1; cnt++; }
            }
            ModLog.Line("L11", $"mapa pościgu: {g.NX}×{g.NZ} po {g.Cell} m, chodliwych {cnt} (oczekiwane {Location11ChaseGrid.Walkable})");
        }
        catch (Exception ex) { ModLog.Line("L11", $"mapa pościgu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        return g;
    }
}
#endif
