#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location4;

internal sealed class Location4StayFragment : IMinigame
{
    private readonly Location4Profile _p;

    public Location4StayFragment(Location4Profile p) { _p = p; }

    public string Id => "fragment";
    private static string S(string key) => Location4Strings.Get(key);
    private static string F(string key, params object[] a) => Location4Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    internal const string Root = "Tamagotchi";
    internal const string PointPath = Root + "/Point";
    internal const string HousePath = Root + "/House";
    internal const string TvPath = Root + "/House/HouseTamagotchi/TVScreen";
    internal const string StarPath = Root + "/CameraPosition/Star";
    internal const string PhonePath = Root + "/CameraPosition/Smartphone Dream";

    internal GameObject Finish
    {
        get { var t = Tama; try { var f = t?.interfaceFinish; return f != null && WorldRefs.Alive(f) ? f : null; } catch { return null; } }
    }

    internal bool FinishShown
    {
        get { var f = Finish; try { return f != null && f.activeInHierarchy; } catch { return false; } }
    }

    public bool KeepsWalkFamily => true;
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    internal bool Marching => _march;
    internal int Nudges { get; private set; }
    internal int Waits { get; private set; }
    internal int Walls { get; private set; }
    internal float MarchedMeters { get; private set; }
    internal float SatAt { get; private set; } = -1f;
    internal float StartedAt { get; private set; } = -1f;

    public void Reset()
    {
        _tama = null;
        _tamaAt = float.NegativeInfinity;
        _sel = 0;
        StopMarch(null);
        Nudges = Waits = Walls = 0;
        MarchedMeters = 0f;
        SatAt = -1f;
        StartedAt = -1f;
        _wasWalk = false;
        _keysSince = -1f;
        _stillSince = -1f;
        _wallSaid = false;
        _afkAt = -1f;
    }

    private Location4_Tamagotchi _tama;
    private float _tamaAt = float.NegativeInfinity;

    internal Location4_Tamagotchi Tama
    {
        get
        {
            if (_tama != null && WorldRefs.Alive(_tama)) return _tama;
            _tama = null;
            if (Now - _tamaAt < 0.5f) return null;
            _tamaAt = Now;
            try { _tama = _p.O.Go(Root)?.GetComponent<Location4_Tamagotchi>(); } catch { }
            return _tama;
        }
    }

    public bool Active
    {
        get
        {
            if (!SceneKind.IsFourthLocation || !_p.StayBranch) return false;
            if (!_p.O.Active(Root)) return false;
            return Tama != null;
        }
    }

    internal bool Walking
    {
        get { var t = Tama; try { return t != null && t.canMove && t.indexAnimation == 0; } catch { return false; } }
    }

    internal bool Sat
    {
        get { var t = Tama; try { return t != null && !t.canMove && (t.finishSit > 0f || t.indexAnimation > 0); } catch { return false; } }
    }

    internal int Stage
    {
        get { var t = Tama; try { return t != null ? t.indexAnimation : -1; } catch { return -1; } }
    }

    internal Vector3? BodyPos
    {
        get
        {
            var t = Tama;
            try { var rb = t?.playerRigi; if (rb != null && WorldRefs.Alive(rb)) return rb.position; } catch { }
            return null;
        }
    }

    internal Vector3? MarkerPos
    {
        get
        {
            var go = _p.O.Go(PointPath);
            try { if (go != null && go.activeInHierarchy) return go.transform.position; } catch { }
            return null;
        }
    }

    internal Vector3? MitaPos
    {
        get
        {
            var t = Tama;
            try { var m = t?.mitaT; if (m != null && WorldRefs.Alive(m) && m.gameObject.activeInHierarchy) return m.position; } catch { }
            return null;
        }
    }

    private bool MitaWalking
    {
        get { var t = Tama; try { return t != null && t.mitaMove; } catch { return false; } }
    }

    internal static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    internal bool InFrame(Vector3 p)
    {
        try
        {
            var cam = Tama?.cameraPlayer;
            if (cam == null) return false;
            var v = cam.WorldToViewportPoint(p);
            return v.z > 0.05f && v.x > 0.03f && v.x < 0.97f && v.y > 0.03f && v.y < 0.97f;
        }
        catch { return false; }
    }

    internal static string RoomKey(float x, float z) => x > 5.2f ? (z < -3.6f ? "bedroom" : "kitchen") : x < -3.95f ? "bath" : "living";

    internal static string RoomAt(Vector3 p) => S("fr.room_" + RoomKey(p.x, p.z));

    internal static string ScreenDir(Vector3 from, Vector3 to)
    {
        float right = -(to.x - from.x);
        float up = -(to.z - from.z);
        var parts = new List<string>();
        if (Mathf.Abs(right) >= 0.3f) parts.Add(F(right > 0 ? "fr.right" : "fr.left", Geo.Meters(Mathf.Abs(right))));
        if (Mathf.Abs(up) >= 0.3f) parts.Add(F(up > 0 ? "fr.up" : "fr.down", Geo.Meters(Mathf.Abs(up))));
        return parts.Count == 0 ? S("fr.here") : string.Join(S("fr.and"), parts);
    }

    private sealed class Goal
    {
        public string Name, Describe;
        public Func<Vector3?> Pos;
        public bool Marker;
    }

    private List<Goal> Items()
    {
        var list = new List<Goal>();
        if (MarkerPos.HasValue) list.Add(new Goal { Name = S("fr.t_marker"), Describe = S("fr.d_marker"), Pos = () => MarkerPos, Marker = true });
        if (MitaPos.HasValue) list.Add(new Goal { Name = S("fr.t_mita"), Describe = MitaWalking ? S("fr.d_mita_walks") : S("fr.d_mita_sits"), Pos = () => MitaPos });
        if (_p.O.Active(TvPath)) list.Add(new Goal { Name = S("fr.t_tv"), Describe = S("fr.d_tv"), Pos = () => _p.O.PosOf(TvPath, new Vector3(0.5f, 1.27f, -5.319f)) });
        return list;
    }

    private int _sel;

    private string ItemText(Goal g)
    {
        var b = BodyPos;
        var at = g.Pos();
        if (!b.HasValue || !at.HasValue) return g.Name + ".";
        return F("fr.item", g.Name, ScreenDir(b.Value, at.Value), RoomAt(at.Value));
    }

    public string HoldSentence => Walking ? S("fr.hold_walk") : S("fr.hold_scene");
    public string Controls => S("fr.controls");

    public void OnStart()
    {
        StartedAt = Now;
        var b = BodyPos;
        var m = MarkerPos;
        ModLog.Line("FRAG", FormattableString.Invariant($"start: fragment na ekranie; ciało {(b.HasValue ? $"({b.Value.x:F2}; {b.Value.z:F2})" : "-")}, znacznik {(m.HasValue ? $"({m.Value.x:F2}; {m.Value.z:F2})" : "-")}, etap {Stage}"));
        _sel = 0;
    }

    public void OnStop()
    {
        StopMarch("koniec fragmentu");
        ModLog.Line("FRAG", FormattableString.Invariant($"koniec modułu fragmentu; marszem {MarchedMeters:F1} m, popchnięć {Nudges}, czekań na Mitę {Waits}, zdań o ścianie {Walls}"));
    }

    public string Answer(int n, bool second)
    {
        var b = BodyPos;
        var m = MarkerPos;
        switch (n)
        {
            case 1:
                if (second) return Controls;
                if (!Walking) return SceneText();
                if (!b.HasValue) return S("fr.hold_walk");
                return F("fr.f1", RoomAt(b.Value), m.HasValue ? ScreenDir(b.Value, m.Value) : S("fr.no_marker"));
            case 2:
            {
                var items = Items();
                if (items.Count == 0) return SceneText();
                if (_sel >= items.Count) _sel = 0;
                return ItemText(items[_sel]);
            }
            case 3:
                return Walking ? WholeView() : SceneText();
            case 4:
                return Walking ? S("fr.f4") : S("fr.hold_scene");
        }
        return null;
    }

    private string WholeView()
    {
        var parts = new List<string> { S("fr.view") };
        var b = BodyPos;
        if (b.HasValue) parts.Add(F("fr.you", RoomAt(b.Value)));
        var mp = MitaPos;
        if (mp.HasValue && b.HasValue) parts.Add(F(MitaWalking ? "fr.mita_walks_at" : "fr.mita_sits_at", ScreenDir(b.Value, mp.Value)));
        var m = MarkerPos;
        if (m.HasValue && b.HasValue) parts.Add(F("fr.marker_at", ScreenDir(b.Value, m.Value)));
        if (_p.O.Active(TvPath)) parts.Add(S("fr.tv_on"));
        return string.Join(" ", parts);
    }

    private string SceneText()
    {
        if (FinishShown) return FinishText() ?? S("fr.hold_scene");
        if (Stage >= 1) return S("fr.scene_phone");
        return S("fr.scene_sit");
    }

    internal string FinishText()
    {
        string title = null, text = null;
        var f = Finish;
        if (f == null) return null;
        try { title = UI.UiText.NormalizeCase(f.transform.Find("Frame/TextFrame")?.GetComponent<UnityEngine.UI.Text>()?.text ?? string.Empty); } catch { }
        try { text = UI.UiText.NormalizeCase(f.transform.Find("Frame/Text")?.GetComponent<UnityEngine.UI.Text>()?.text ?? string.Empty); } catch { }
        if (string.IsNullOrEmpty(text) || UI.UiText.IsMissingTranslation(text)) return null;
        return F("fr.finish", string.IsNullOrEmpty(title) ? "-" : title, text.TrimEnd('.', '!') + (text.EndsWith("!") ? "!" : "."));
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (!Walking)
        {
            if (key == Keys.Where) return SceneText();
            return HoldSentence;
        }
        var items = Items();
        if (key == Keys.Where) { var b = BodyPos; return b.HasValue ? F("fr.where", RoomAt(b.Value)) : HoldSentence; }
        if (items.Count == 0) return HoldSentence;
        if (_sel >= items.Count) _sel = 0;
        if (key == Keys.ItemNext) { _sel = (_sel + 1) % items.Count; return ItemText(items[_sel]); }
        if (key == Keys.ItemPrev) { _sel = (_sel - 1 + items.Count) % items.Count; return ItemText(items[_sel]); }
        if (key == Keys.ItemRead)
        {
            if (!shift) return ItemText(items[_sel]);
            if (_march) { StopMarch("drugie Shift z Home"); return S("fr.stop"); }
            return StartMarch();
        }
        if (key == Keys.ItemDescribe) return items[_sel].Describe ?? ItemText(items[_sel]);
        return HoldSentence;
    }

    private bool _wasWalk;
    private float _keysSince = -1f, _stillSince = -1f, _afkAt = -1f;
    private bool _wallSaid;

    public void Tick()
    {
        bool walk = Walking;
        if (_wasWalk && !walk && SatAt < 0f && Sat)
        {
            SatAt = Now;
            var b = BodyPos; var m = MarkerPos;
            ModLog.Line("FRAG-SIT", FormattableString.Invariant($"gra posadziła postać {SatAt - StartedAt:F1} s po starcie fragmentu; odległość od znacznika {(b.HasValue && m.HasValue ? Flat(b.Value, m.Value) : -1f):F2} m; marszem {MarchedMeters:F1} m"));
            StopMarch("gra posadziła postać");
        }
        _wasWalk = walk;
        if (Config.Settings.DevWalkRun.Value && Now - _afkAt >= 5f)
        {
            _afkAt = Now;
            float afk = 0f;
            try { afk = WorldRefs.GameController?.timeAFK ?? 0f; } catch { }
            ModLog.Line("FRAG-AFK", FormattableString.Invariant($"timeAFK {afk:F1}, etap {Stage}"));
        }
        if (!walk) return;
        SceneBeats.Important("fr_intro", S("fr.intro"), valid: () => Walking, explain: false, cue: false);
        if (_march) { Watch(); return; }
        ManualTick();
    }

    private void ManualTick()
    {
        float h = 0f, v = 0f;
        try { h = UnityEngine.Input.GetAxisRaw("Horizontal"); v = UnityEngine.Input.GetAxisRaw("Vertical"); } catch { }
        bool keys = Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f;
        float speed = 0f;
        try { var rb = Tama?.playerRigi; if (rb != null) { var vel = rb.velocity; speed = new Vector2(vel.x, vel.z).magnitude; } } catch { }
        if (keys)
        {
            if (_keysSince < 0f) { _keysSince = Now; _wallSaid = false; }
            if (speed < 0.15f && Now - _keysSince > 0.2f)
            {
                if (_stillSince < 0f) _stillSince = Now;
                if (!_wallSaid && Now - _stillSince >= 0.3f)
                {
                    _wallSaid = true;
                    Walls++;
                    ModLog.Line("FRAG-WALL", "oś wciśnięta, ciało stoi 0,3 s");
                    Speech.Say(S("fr.wall"), interrupt: false, context: "walk-nav", valid: Speech.NoReturn);
                }
            }
            else { _stillSince = -1f; if (speed > 0.5f) _wallSaid = false; }
            return;
        }
        if (_keysSince >= 0f)
        {
            float held = Now - _keysSince;
            _keysSince = -1f;
            _stillSince = -1f;
            var b = BodyPos; var m = MarkerPos;
            if (held >= 0.5f && b.HasValue && m.HasValue)
                Speech.Say(F("fr.after_walk", ScreenDir(b.Value, m.Value)), interrupt: false, context: "walk-nav", valid: Speech.NoReturn);
        }
    }

    internal static readonly Vector2 Mark = new(1.053f, -1.513f);

    internal static readonly Vector2[][] Routes =
    {
        new Vector2[]
        {
            new(10.65f, -8.55f), new(9.25f, -8.25f), new(8.75f, -7.85f), new(8.65f, -7.75f), new(8.55f, -7.65f), new(8.15f, -6.25f),
            new(7.85f, -5.95f), new(3.55f, -3.35f), new(1.95f, -1.75f), Mark,
        },
        new Vector2[]
        {
            new(10.55f, 0.35f), new(9.65f, 0.3f), new(8.75f, 0.25f), new(8.45f, 0.65f), new(7.95f, 1.05f), new(7.6f, 1.35f), new(6.35f, 1.35f),
            new(5.95f, 1.35f), new(5.45f, 0.85f), new(5.15f, 0.85f), new(2.25f, -1.15f), Mark,
        },
        new Vector2[]
        {
            new(10.55f, -1.15f), new(9.75f, -1.15f), new(8.45f, -0.15f), new(8.45f, 0.65f), new(7.95f, 1.05f), new(7.6f, 1.35f), new(6.35f, 1.35f),
            new(5.95f, 1.35f), new(5.45f, 0.85f), new(5.15f, 0.85f), new(2.25f, -1.15f), Mark,
        },
        new Vector2[]
        {
            new(-6.6f, 0.25f), new(-3.55f, 0.25f), new(-0.55f, -1.95f), new(-0.15f, -2.15f), new(0.35f, -2.05f), Mark,
        },
        new Vector2[]
        {
            new(6.1f, -1.0f), new(7.85f, -0.75f), new(8.45f, -0.15f), new(8.45f, 0.65f), new(7.95f, 1.05f), new(7.6f, 1.35f), new(6.35f, 1.35f),
            new(5.95f, 1.35f), new(5.45f, 0.85f), new(5.15f, 0.85f), new(2.25f, -1.15f), Mark,
        },
    };

    private static List<Vector2>[] _denseAll;
    private static float[][] _remain;

    internal static List<Vector2> DenseOf(int r)
    {
        if (_denseAll == null)
        {
            var all = new List<Vector2>[Routes.Length];
            var rems = new float[Routes.Length][];
            for (int k = 0; k < Routes.Length; k++)
            {
                var route = Routes[k];
                var d = new List<Vector2> { route[0] };
                for (int i = 1; i < route.Length; i++)
                {
                    var a = route[i - 1]; var b = route[i];
                    int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 0.25f));
                    for (int s = 1; s <= n; s++) d.Add(Vector2.Lerp(a, b, s / (float)n));
                }
                var rem = new float[d.Count];
                for (int i = d.Count - 2; i >= 0; i--) rem[i] = rem[i + 1] + Vector2.Distance(d[i], d[i + 1]);
                all[k] = d;
                rems[k] = rem;
            }
            _remain = rems;
            _denseAll = all;
        }
        return _denseAll[r];
    }

    private List<Vector2> Dense => DenseOf(_route);

    private bool _march, _scoped;
    private int _route;
    private float _startAt, _progAt, _pickAt, _sideUntil;
    private Vector3 _progFrom, _lastPos;
    private Vector2 _next;
    private int _idx, _sideTries;
    private Vector2 _sideDir;
    private bool _waiting;
    private float _waitLogAt = float.NegativeInfinity;

    internal string TestMarch() => _march ? null : StartMarch();

    private string StartMarch()
    {
        var b = BodyPos;
        if (!b.HasValue || !MarkerPos.HasValue) return HoldSentence;
        if (!EnsureScope()) return S("fr.no_path");
        _march = true;
        _startAt = _progAt = _pickAt = Now;
        _progFrom = _lastPos = b.Value;
        PickRoute(b.Value, out _route, out int j, out int checks);
        _idx = Mathf.Max(0, j - 1);
        _next = Dense[Mathf.Min(j, Dense.Count - 1)];
        _sideUntil = -1f;
        _sideTries = 0;
        _waiting = false;
        ModLog.Line("FRAG-MARCH", FormattableString.Invariant($"start z ({b.Value.x:F2}; {b.Value.z:F2}), {RoomKey(b.Value.x, b.Value.z)}; droga {_route}, punkt nr {j} z {Dense.Count} ({_next.x:F2}; {_next.y:F2}), sprawdzeń widoczności {checks}"));
        return S("fr.go");
    }

    private void PickRoute(Vector3 body, out int route, out int index, out int checks)
    {
        var here = new Vector2(body.x, body.z);
        var cands = new List<(float Cost, int R, int J)>();
        for (int r = 0; r < Routes.Length; r++)
        {
            var d = DenseOf(r);
            var rem = _remain[r];
            for (int j = 0; j < d.Count; j++) cands.Add((Vector2.Distance(here, d[j]) + rem[j], r, j));
        }
        cands.Sort((a, b) => a.Cost.CompareTo(b.Cost));
        checks = 0;
        foreach (var c in cands)
        {
            if (++checks > 400) break;
            if (Clear(body, DenseOf(c.R)[c.J])) { route = c.R; index = c.J; return; }
        }
        route = 0;
        index = NearestIndex(DenseOf(0), body);
    }

    private bool EnsureScope()
    {
        if (_scoped) { HandInputBridge.EnsureInput(); return true; }
        try
        {
            var m = typeof(Location4_Tamagotchi).GetMethod(nameof(Location4_Tamagotchi.Update));
            _scoped = HandInputBridge.Scope(m, "fragment (osie ruchu małej postaci)", "fragment");
        }
        catch (Exception ex) { ModLog.Line("FRAG-MARCH", $"zakres metody klatki fragmentu NIE wszedł: {ex.GetType().Name}"); }
        HandInputBridge.EnsureInput();
        return _scoped;
    }

    private void StopMarch(string why)
    {
        if (!_march) return;
        _march = false;
        HandInputBridge.AxisName = null;
        HandInputBridge.AxisName2 = null;
        HandInputBridge.ReleaseInput();
        if (why != null) ModLog.Line("FRAG-MARCH", FormattableString.Invariant($"koniec marszu ({why}) po {Now - _startAt:F1} s, {MarchedMeters:F1} m"));
    }

    private static int NearestIndex(List<Vector2> d, Vector3 p)
    {
        int best = 0; float bd = float.MaxValue;
        for (int i = 0; i < d.Count; i++)
        {
            float dd = (d[i] - new Vector2(p.x, p.z)).sqrMagnitude;
            if (dd < bd) { bd = dd; best = i; }
        }
        return best;
    }

    internal static float SegDist(Vector2 a, Vector2 b, Vector2 p)
    {
        var ab = b - a;
        float l2 = ab.sqrMagnitude;
        float t = l2 < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
        return Vector2.Distance(a + ab * t, p);
    }

    private bool Clear(Vector3 from, Vector2 to)
    {
        var mp = MitaPos;
        if (mp.HasValue)
        {
            var f2 = new Vector2(from.x, from.z);
            var m2 = new Vector2(mp.Value.x, mp.Value.z);
            if (Vector2.Distance(f2, m2) >= 0.8f && SegDist(f2, to, m2) < 0.75f) return false;
        }
        var a = new Vector3(from.x, from.y + 0.3f, from.z);
        var b = new Vector3(to.x, a.y, to.y);
        var dir = b - a;
        float dist = dir.magnitude;
        if (dist < 0.05f) return true;
        var house = _p.O.Go(HousePath);
        if (house == null) return true;
        try
        {
            var hits = Physics.SphereCastAll(a, 0.3f, dir / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            if (hits == null) return true;
            foreach (var h in hits)
            {
                if (h.collider == null || h.distance <= 0.001f) continue;
                if (h.collider.transform.IsChildOf(house.transform)) return false;
            }
            return true;
        }
        catch { return true; }
    }

    private void Watch()
    {
        var b = BodyPos;
        var m = MarkerPos;
        if (!b.HasValue || !m.HasValue) { StopMarch("brak ciała albo znacznika"); return; }
        var pos = b.Value;
        try
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.UpArrow) || UnityEngine.Input.GetKeyDown(KeyCode.DownArrow) || UnityEngine.Input.GetKeyDown(KeyCode.LeftArrow) || UnityEngine.Input.GetKeyDown(KeyCode.RightArrow)
                || UnityEngine.Input.GetKeyDown(KeyCode.W) || UnityEngine.Input.GetKeyDown(KeyCode.S) || UnityEngine.Input.GetKeyDown(KeyCode.A) || UnityEngine.Input.GetKeyDown(KeyCode.D))
            {
                StopMarch("gracz idzie sam");
                Speech.SayVerbatim(S("fr.stop"), "walk-nav");
                return;
            }
        }
        catch { }
        MarchedMeters += Flat(pos, _lastPos);
        _lastPos = pos;
        if (Now - _startAt > 60f) { StopMarch("ponad 60 s marszu"); Speech.SayVerbatim(S("fr.stuck"), "walk-nav"); return; }

        if (Now - _pickAt >= 0.25f)
        {
            _pickAt = Now;
            var d = Dense;
            int near = NearestIndex(d, pos);
            if (near > _idx) _idx = near;
            int pick = -1;
            for (int j = Mathf.Min(d.Count - 1, _idx + 40); j > _idx; j--)
                if (Clear(pos, d[j])) { pick = j; break; }
            if (pick < 0) pick = Mathf.Min(_idx + 1, d.Count - 1);
            _next = d[pick];
        }

        Vector2 here = new(pos.x, pos.z);
        Vector2 dir = _next - here;
        if (dir.sqrMagnitude < 0.0004f) dir = new Vector2(m.Value.x, m.Value.z) - here;
        dir.Normalize();
        var mp = MitaPos;
        bool block = false;
        if (mp.HasValue && MitaWalking)
        {
            Vector2 tm = new Vector2(mp.Value.x, mp.Value.z) - here;
            block = tm.magnitude < 1.2f && Vector2.Dot(tm.normalized, dir) > 0.3f;
        }
        if (block != _waiting)
        {
            _waiting = block;
            if (block)
            {
                Waits++;
                if (Now - _waitLogAt > 3f) { _waitLogAt = Now; ModLog.Line("FRAG-MARCH", FormattableString.Invariant($"Mita {Vector2.Distance(new Vector2(mp.Value.x, mp.Value.z), here):F2} m przed postacią: czekam (razem {Waits})")); }
            }
        }
        Vector2 go = block ? Vector2.zero : (Now < _sideUntil ? _sideDir : dir);
        HandInputBridge.AxisName = "Horizontal";
        HandInputBridge.AxisValue = -go.x;
        HandInputBridge.AxisName2 = "Vertical";
        HandInputBridge.AxisValue2 = -go.y;

        if (block) { _progAt = Now; _progFrom = pos; return; }
        if (Now - _progAt >= 1.5f)
        {
            float moved = Flat(pos, _progFrom);
            _progAt = Now;
            _progFrom = pos;
            if (moved < 0.15f)
            {
                _sideTries++;
                if (_sideTries <= 3)
                {
                    _sideDir = (_sideTries % 2 == 1 ? new Vector2(-dir.y, dir.x) : new Vector2(dir.y, -dir.x));
                    _sideUntil = Now + 0.4f;
                    ModLog.Line("FRAG-MARCH", FormattableString.Invariant($"bez postępu 1,5 s w ({pos.x:F2}; {pos.z:F2}): krok w bok, próba {_sideTries}"));
                }
                else
                {
                    Nudges++;
                    try
                    {
                        var rb = Tama?.playerRigi;
                        var to = pos + new Vector3(dir.x, 0f, dir.y) * 0.3f;
                        if (rb != null) rb.MovePosition(to);
                    }
                    catch { }
                    ModLog.Line("FRAG-NUDGE", FormattableString.Invariant($"bez postępu po trzech krokach w bok: ciało przesunięte o 0,3 m w stronę drogi (razem {Nudges})"));
                    _sideTries = 0;
                }
            }
            else _sideTries = 0;
        }
    }
}
#endif
