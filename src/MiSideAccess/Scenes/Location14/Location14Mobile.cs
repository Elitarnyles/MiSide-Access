#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.AI;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location14;

internal sealed class Location14Mobile : IMinigame
{
    private readonly Location14Profile _p;

    public Location14Mobile(Location14Profile p) { _p = p; }

    public string Id => "cialo-zdalne16";
    private static string S(string key) => Location14Strings.Get(key);
    private static string F(string key, params object[] a) => Location14Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    public string HoldSentence => S("m.hold");
    public string Controls => S("m.controls");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    internal bool Marching => _march != null;
    internal int Nudges { get; private set; }
    internal int Arrivals { get; private set; }
    internal float MarchedMeters { get; private set; }

    public void Reset()
    {
        _mm = null;
        _mmAt = float.NegativeInfinity;
        _sel = 0;
        _introSaid = false;
        _kitchenSaid = false;
        StopMarch(null, false);
        Nudges = Arrivals = 0;
        MarchedMeters = 0f;
    }

    private Location14_PlayerMobileMove _mm;
    private float _mmAt = float.NegativeInfinity;

    internal Location14_PlayerMobileMove Mm
    {
        get
        {
            if (_mm != null && WorldRefs.Alive(_mm)) return _mm;
            _mm = null;
            if (Now - _mmAt < 0.5f) return null;
            _mmAt = Now;
            try { _mm = _p.O.Go(Location14Profile.MobileBody)?.GetComponent<Location14_PlayerMobileMove>(); } catch { }
            return _mm;
        }
    }

    public bool Active
    {
        get
        {
            if (!SceneKind.IsEighteenthLocation) return false;
            var mm = Mm;
            if (mm == null) return false;
            try { return mm.gameObject.activeInHierarchy && !mm.destroySmooth; } catch { return false; }
        }
    }

    private Vector3? BodyPos
    {
        get { var mm = Mm; try { return mm != null ? mm.transform.position : (Vector3?)null; } catch { return null; } }
    }

    private float BodyYaw
    {
        get { var mm = Mm; try { return mm != null ? mm.transform.eulerAngles.y : 0f; } catch { return 0f; } }
    }

    private sealed class Goal
    {
        public string Name, Describe, Zone;
        public Vector3 Point;
        public bool Way;
    }

    private static readonly Vector3 KitchenPoint = new(-26.35f, 12f, -85.50f), SelfPoint = new(-26.50f, 12f, -87.10f);

    private Goal GameGoal()
    {
        if (_p.O.ZoneArmed(Location14Profile.ZoneNear)) return new Goal { Name = S("m.t_self"), Describe = S("m.d_self"), Zone = Location14Profile.ZoneNear, Point = SelfPoint };
        if (_p.O.ZoneArmed(Location14Profile.ZoneKitchen)) return new Goal { Name = S("m.t_kitchen"), Describe = S("m.d_kitchen"), Zone = Location14Profile.ZoneKitchen, Point = KitchenPoint };
        return null;
    }

    private List<Goal> Items()
    {
        var list = new List<Goal>();
        var g = GameGoal();
        if (g != null) list.Add(new Goal { Name = F("m.way", g.Name), Describe = g.Describe, Zone = g.Zone, Point = g.Point, Way = true });
        string from = BodyRoom();
        foreach (var d in new[] { _p.DBedMain, _p.DMainKitchen })
        {
            string to = d.OtherRoom(from);
            if (from != d.RoomA && from != d.RoomB) to = d.RoomB;
            var room = _p.Room(to);
            list.Add(new Goal { Name = S("m.door") + (room != null ? S("m.door_to") + room.Genitive : string.Empty), Describe = S("m.door_desc"), Point = d.Center });
        }
        return list;
    }

    private int _sel;

    private string BodyRoom()
    {
        var b = BodyPos;
        return b.HasValue ? _p.RoomOf(b.Value) : "sypialnia";
    }

    private string ItemText(Goal g)
    {
        var b = BodyPos;
        if (!b.HasValue) return g.Name + ".";
        int hour = Geo.HourOf(b.Value, g.Point, BodyYaw);
        float d = Location14Profile.Flat(b.Value, g.Point);
        return F("m.item", g.Name, Geo.HourAt(hour), Geo.Meters(d));
    }

    private bool _introSaid, _kitchenSaid;

    public void OnStart()
    {
        ModLog.Line("MOBILE", "chodzenie zdalne: ciało z telefonu włączone");
        _p.Shot("telefon-ekran");
        if (!_introSaid)
        {
            _introSaid = true;
            Location14Profile.Once("l16.mobile_intro", S("s.mobile_intro"));
        }
        _sel = 0;
    }

    public void OnStop()
    {
        StopMarch("koniec chodzenia zdalnego", false);
        ModLog.Line("MOBILE", $"chodzenie zdalne skończone; marszem {MarchedMeters:F1} m, popchnięć przy drzwiach {Nudges}");
    }

    public string Answer(int n, bool second)
    {
        if (n != 1 || second) return null;
        var g = GameGoal();
        string where = Location14Profile.InRoom(BodyRoom());
        if (g == null) return F("m.f1_nogoal", where);
        var b = BodyPos;
        if (!b.HasValue) return F("m.f1_nogoal", where);
        return F("m.f1", where, Lang.Lower(g.Name), Geo.HourAt(Geo.HourOf(b.Value, g.Point, BodyYaw)) + ", " + Geo.Meters(Location14Profile.Flat(b.Value, g.Point)));
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        var items = Items();
        if (items.Count == 0) return HoldSentence;
        if (_sel >= items.Count) _sel = 0;
        if (key == Keys.ItemNext) { _sel = (_sel + 1) % items.Count; return ItemText(items[_sel]); }
        if (key == Keys.ItemPrev) { _sel = (_sel - 1 + items.Count) % items.Count; return ItemText(items[_sel]); }
        if (key == Keys.ItemRead)
        {
            if (!shift) return ItemText(items[_sel]);
            if (_march != null) { StopMarch("drugie Shift z Home", false); return S("m.stop"); }
            return StartMarch(items[_sel]);
        }
        if (key == Keys.ItemDescribe) return items[_sel].Describe ?? ItemText(items[_sel]);
        if (key == Keys.Where) return F("m.where", Location14Profile.InRoom(BodyRoom()));
        return HoldSentence;
    }

    private Goal _march;
    private readonly List<Vector3> _corners = new();
    private float _pathAt, _progAt, _startAt;
    private Vector3 _progFrom, _lastPos;
    private int _nudgesHere;
    private bool _scoped;

    internal string TestMarch()
    {
        var items = Items();
        if (items.Count == 0 || !items[0].Way) return null;
        _sel = 0;
        return StartMarch(items[0]);
    }

    private string StartMarch(Goal g)
    {
        var mm = Mm;
        if (mm == null) return HoldSentence;
        if (!EnsureScope()) return S("m.no_path");
        _march = g;
        _corners.Clear();
        _pathAt = -10f;
        _progAt = _startAt = Now;
        _progFrom = _lastPos = BodyPos ?? Vector3.zero;
        _nudgesHere = 0;
        ModLog.Line("MOBILE", $"marsz ciała z telefonu: {g.Name}");
        return F("m.go", g.Name);
    }

    private bool EnsureScope()
    {
        if (_scoped) { HandInputBridge.EnsureInput(); return true; }
        try
        {
            var m = typeof(Location14_PlayerMobileMove).GetMethod(nameof(Location14_PlayerMobileMove.Update));
            _scoped = HandInputBridge.Scope(m, "ciało z telefonu (oś ruchu w przód)", "mobile16");
        }
        catch (Exception ex) { ModLog.Line("MOBILE", $"zakres metody klatki ciała NIE wszedł: {ex.GetType().Name}"); }
        HandInputBridge.EnsureInput();
        return _scoped;
    }

    private void StopMarch(string why, bool arrived)
    {
        if (_march == null) return;
        _march = null;
        HandInputBridge.AxisName = null;
        HandInputBridge.AxisName2 = null;
        HandInputBridge.ReleaseInput();
        if (why != null) ModLog.Line("MOBILE", FormattableString.Invariant($"marsz skończony ({why}){(arrived ? ", na miejscu" : string.Empty)}"));
    }

    internal void Watch()
    {
        if (!_kitchenSaid && _p.O.Exists(Location14Profile.ZoneKitchen) && Used(Location14Profile.ZoneKitchen))
        {
            _kitchenSaid = true;
            Arrivals++;
            if (_march != null && _march.Zone == Location14Profile.ZoneKitchen) StopMarch("strefa przy kuchni", true);
            _p.Shot("cialo-kuchnia");
            _p.Weight("l16.kitchen_seen", S("b.kitchen_seen"), () => _p.Cur == Location14Profile.Stage.Mobile);
            SceneBeats.Once("l16.self_next", S("s.self_next"), valid: () => _p.Cur == Location14Profile.Stage.Mobile, maxReturns: 1);
        }
        if (_march == null) return;
        var mm = Mm;
        if (mm == null || !Active) { StopMarch("ciało zniknęło", false); return; }
        if (_march.Zone != null && (Used(_march.Zone) || !_p.O.Active(_march.Zone)))
        {
            Arrivals++;
            StopMarch("strefa gry zużyta", true);
            return;
        }
        try
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.UpArrow) || UnityEngine.Input.GetKeyDown(KeyCode.DownArrow) || UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow) || UnityEngine.Input.GetKeyDown(KeyCode.RightArrow)
                || UnityEngine.Input.GetKeyDown(KeyCode.W) || UnityEngine.Input.GetKeyDown(KeyCode.S) || UnityEngine.Input.GetKeyDown(KeyCode.A) || UnityEngine.Input.GetKeyDown(KeyCode.D))
            {
                StopMarch("gracz idzie sam", false);
                Location14Profile.Say(S("m.stop"), "walk-nav");
                return;
            }
        }
        catch { }
        bool play = false;
        try { play = mm.play; } catch { }
        if (!play) { HandInputBridge.AxisName = null; HandInputBridge.AxisName2 = null; return; }
        var pos = BodyPos ?? Vector3.zero;
        var floor = new Vector3(pos.x, 12f, pos.z);
        MarchedMeters += Location14Profile.Flat(pos, _lastPos);
        _lastPos = pos;
        if (_march.Zone == null && Location14Profile.Flat(pos, _march.Point) < 0.3f) { Arrivals++; StopMarch("na miejscu", true); Location14Profile.Say(S("m.arrived"), "walk-nav"); return; }
        if (Now - _pathAt > 0.5f || _corners.Count == 0)
        {
            _pathAt = Now;
            if (!Path(floor, _march.Point))
            {
                ModLog.Line("MOBILE", FormattableString.Invariant($"brak drogi z ({pos.x:F2}; {pos.z:F2}) do ({_march.Point.x:F2}; {_march.Point.z:F2})"));
                StopMarch("brak drogi", false);
                Location14Profile.Say(S("m.no_path"), "walk-nav");
                return;
            }
        }
        Vector3 next = _march.Point;
        foreach (var c in _corners) { if (Location14Profile.Flat(c, pos) > 0.35f) { next = c; break; } }
        var dir = new Vector3(next.x - pos.x, 0f, next.z - pos.z);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
        float want = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        if (want < 0f) want += 360f;
        try { mm.rotBody = want; } catch { }
        float diff = Mathf.Abs(Mathf.DeltaAngle(BodyYaw, want));
        HandInputBridge.AxisName = "Vertical";
        HandInputBridge.AxisValue = diff < 40f ? 1f : 0f;
        HandInputBridge.AxisName2 = "Horizontal";
        HandInputBridge.AxisValue2 = 0f;
        if (Now - _progAt >= 1.5f)
        {
            float moved = Location14Profile.Flat(pos, _progFrom);
            ModLog.Verbose("MOBILE", FormattableString.Invariant($"ciało ({pos.x:F2}; {pos.z:F2}), przez 1,5 s {moved:F2} m, kąt do drogi {diff:F0}°, odczytów osi {HandInputBridge.Reads}"));
            _progAt = Now;
            _progFrom = pos;
            if (moved < 0.15f && diff < 40f)
            {
                _nudgesHere++;
                Nudge(mm, pos, dir.normalized);
                if (_nudgesHere > 6) { StopMarch("utknęło", false); Location14Profile.Say(S("m.stuck"), "walk-nav"); }
            }
            else _nudgesHere = 0;
        }
        if (Now - _startAt > 60f) { StopMarch("ponad 60 s marszu", false); Location14Profile.Say(S("m.stuck"), "walk-nav"); }
    }

    private void Nudge(Location14_PlayerMobileMove mm, Vector3 pos, Vector3 dir)
    {
        string door = "-";
        float best = 99f;
        foreach (var d in new[] { _p.DBedMain, _p.DMainKitchen })
        {
            float dd = Location14Profile.Flat(pos, d.Center);
            if (dd < best) { best = dd; door = d.PathSuffix; }
        }
        Nudges++;
        try
        {
            var rb = mm.rb;
            var to = pos + dir * 0.3f;
            if (rb != null) rb.MovePosition(to); else mm.transform.position = to;
        }
        catch { }
        ModLog.Line("MOBILE-DOOR", FormattableString.Invariant($"bez postępu 1,5 s: krok ciała 0,3 m w stronę drogi (drzwi {door} {best:F2} m od ciała; razem {Nudges})"));
    }

    private bool Path(Vector3 from, Vector3 to)
    {
        _corners.Clear();
        try
        {
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, 1.0f, NavMesh.AllAreas)) return false;
            if (!NavMesh.SamplePosition(to, out NavMeshHit b, 1.0f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)) return false;
            var c = path.corners;
            if (c == null || c.Length == 0) return false;
            for (int i = 0; i < c.Length; i++) _corners.Add(c[i]);
            _corners.Add(to);
            return true;
        }
        catch (Exception ex) { ModLog.Verbose("MOBILE", "droga: " + ex.Message); return false; }
    }

    private bool Used(string zone)
    {
        var go = _p.O.Go(zone);
        if (go == null) return false;
        try { var te = go.GetComponent<Trigger_Event>(); return te != null && te.enterTime; } catch { return false; }
    }

    public void Tick() => Watch();
}
#endif
