#if FULL
using System.IO.Compression;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location11;

internal sealed class Location11Chase2 : IGazeSequence
{
    private readonly Location11Profile _p;
    private readonly List<GazeMob> _mobs = new();
    private float _mobsAt = float.NegativeInfinity;
    private bool _finished, _started;
    private static GazeLayout _layout;

    public Location11Chase2(Location11Profile p) { _p = p; }

    public void Reset()
    {
        _mobs.Clear();
        _mobsAt = float.NegativeInfinity;
        _finished = false;
        _started = false;
        _first = null;
        _exitSaid = false;
    }

    public string Id => "pościg13b";

    private static string S(string key) => Location11Strings.Get(key);

    private static bool InArea(Vector3 f) => f.y > 10.5f && f.y < 16f && f.x > -32f && f.x < 3f && f.z > -119f && f.z < -89f;

    public bool Armed
    {
        get
        {
            if (Finished) return false;
            var f = WorldRefs.FeetOrZero;
            return _p.InRoom10(f) && Quest4Active;
        }
    }

    private bool Quest4Active
    {
        get { var q = _p.Quest4; try { return q != null && q.activeInHierarchy; } catch { return false; } }
    }

    internal bool Finished
    {
        get
        {
            if (_finished) return true;
            if (!_started) return false;
            bool used = false;
            try { var te = _p.Exit10; used = te != null && te.enterTime; } catch { }
            bool gone = _p.Quest4 == null || !Quest4Active;
            var f = WorldRefs.Feet;
            if (used || gone || (f.HasValue && f.Value.y > 10.5f && Location11Chase2Route.InExit(f.Value.x, f.Value.z)))
            {
                _finished = true;
                ModLog.Line("L11", $"drugi pościg skończony: {(used ? "strefa końca zużyta" : gone ? "zadanie pościgu zniszczone" : "gracz w strefie końca")}");
            }
            return _finished;
        }
    }

    internal bool Started => _started;

    public int Stage
    {
        get
        {
            if (Finished) return 3;
            if (!Armed) return 0;
            foreach (var m in Mobs)
            {
                try { if (m != null && m.active && !m.destroyed && m.gameObject.activeInHierarchy) { if (!_started) { _started = true; ModLog.Line("L11", "drugi pościg: pierwsza figura czynna (automat może ruszać)"); } return 1; } }
                catch { }
            }
            return 0;
        }
    }

    public IReadOnlyList<GazeMob> Mobs
    {
        get
        {
            float now = Time.realtimeSinceStartup;
            bool stale = _mobs.Count < 12 && now - _mobsAt > 2f;
            if (!stale) foreach (var m in _mobs) if (!WorldRefs.Alive(m)) { stale = true; break; }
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
                        if (!InArea(m.transform.position)) continue;
                        _mobs.Add(m);
                    }
                }
                catch (Exception ex) { ModLog.Verbose("L11", "figury drugiego pościgu: " + ex.Message); }
                _mobs.Sort((a, b) => { var pa = a.transform.position; var pb = b.transform.position; int c = pa.x.CompareTo(pb.x); return c != 0 ? c : pa.z.CompareTo(pb.z); });
                if (_mobs.Count > 0 && Speech.TestSink)
                    ModLog.Line("L11", "figury drugiego pościgu: " + string.Join(" ", _mobs.Select((m, i) => { var p = m.transform.position; return FormattableString.Invariant($"{i}:{p.x:F1};{p.y:F1};{p.z:F1} v{m.speedNav:F0}{(m.active ? " czynna" : "")}"); })));
            }
            return _mobs;
        }
    }

    private GazeMob _first;

    public bool SecondPartMob(GazeMob m)
    {
        try
        {
            if (_first == null || !WorldRefs.Alive(_first))
            {
                float bd = float.MaxValue;
                foreach (var x in Mobs)
                {
                    var p = x.transform.position;
                    float d = new Vector2(p.x + 11.56f, p.z + 95.25f).magnitude;
                    if (d < bd) { bd = d; _first = x; }
                }
            }
            return m != null && _first != null && m.Pointer != _first.Pointer;
        }
        catch { return false; }
    }

    public ObjectInteractive Finish => null;

    public bool EndsInZone => true;

    public int LegFor(Vector3 feet) => 0;

    public string Text(string key, bool autoOn) => key switch
    {
        "start" => S(autoOn ? "g2.start_on" : "g2.start_off"),
        "wake" => autoOn ? null : S("g2.wake_off"),
        "fail" => S(autoOn ? "g2.fail" : "g2.fail_off"),
        "finish" => S("g2.finish"),
        _ => null,
    };

    public GazeLayout Layout => _layout ??= BuildLayout();

    private static GazeLayout BuildLayout() => new()
    {
        Grid = Decode(),
        Route = Location11Chase2Route.Points,
        SecondPart = Location11Chase2Route.Points.Length,
        Forbid = null,
        SafeX = Location11Chase2Route.SafeX, SafeZ = Location11Chase2Route.SafeZ, SafeR = Location11Chase2Route.SafeR,
        TurnRate = 720f,
    };

    private static GazeGrid Decode()
    {
        var g = new GazeGrid(Location11Chase2Grid.X0, Location11Chase2Grid.Z0, Location11Chase2Grid.Cell, Location11Chase2Grid.NX, Location11Chase2Grid.NZ);
        try
        {
            var raw = Convert.FromBase64String(Location11Chase2Grid.Data);
            using var ms = new MemoryStream(raw);
            using var ds = new DeflateStream(ms, CompressionMode.Decompress);
            using var outm = new MemoryStream();
            ds.CopyTo(outm);
            var bits = outm.ToArray();
            int n = g.NX * g.NZ, cnt = 0;
            for (int k = 0; k < n && (k >> 3) < bits.Length; k++)
                if (((bits[k >> 3] >> (k & 7)) & 1) != 0) { g.Walk[k] = 1; cnt++; }
            ModLog.Line("L11", $"mapa drugiego pościgu: {g.NX}×{g.NZ} po {g.Cell} m, chodliwych {cnt} (oczekiwane {Location11Chase2Grid.Walkable})");
        }
        catch (Exception ex) { ModLog.Line("L11", $"mapa drugiego pościgu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        return g;
    }

    private bool _exitSaid;

    internal void Tick()
    {
        if (!_started) return;
        if (!_exitSaid && Finished)
        {
            _exitSaid = true;
            Story.SceneBeats.Important("l11.exit10", S("b.exit10"));

        }
    }

    internal void AddTargets(List<Target> list)
    {
        if (!_started || Finished) return;
        try
        {
            int k = 0;
            foreach (var m in Mobs)
            {
                k++;
                if (m == null || !m.active || m.stop || m.destroyed || !m.gameObject.activeInHierarchy) continue;
                var mob = m;
                var p0 = m.transform.position;
                list.Add(new Target
                {
                    Key = "fig2:" + k.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Group = TargetGroup.Characters,
                    Kind = TargetKind.Character,
                    Name = Localization.Strings.T("gaze.fig_name", k),
                    Go = m.gameObject,
                    Pos = () => { try { return mob.transform.position + Vector3.up * 1.0f; } catch { return p0; } },
                    Room = "dom10",
                    Describe = () => S("d.figure2"),
                    Path = "(figura drugiego pościgu)",
                });
            }
        }
        catch { }
    }

    internal GameWayGoal Way(Vector3 feet)
    {
        if (Finished || GazeGuide.Active) return null;
        Collider zone = null;
        try { var te = _p.Exit10; zone = te != null && te.gameObject.activeInHierarchy ? te.GetComponent<Collider>() : null; } catch { }
        if (zone == null) return null;
        return new GameWayGoal { Key = "l11:way:exit10", Point = new Vector3(-21.75f, feet.y, -108.5f), Zone = zone };
    }
}
#endif
