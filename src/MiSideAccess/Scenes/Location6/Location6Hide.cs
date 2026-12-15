#if FULL
using Il2Cpp;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using UnityEngine;
using UnityEngine.AI;

namespace MiSideAccess.Scenes.Location6;

internal sealed class Location6Hide : ISequence, IGuidedSequence
{
    private readonly Location6Profile _p;

    public Location6Hide(Location6Profile p) { _p = p; }

    public string Id => "s8.ukrycie";

    private static string S(string key) => Location6Strings.Get(key);
    private static float Now => Time.realtimeSinceStartup;

    private bool _prevKill, _prevPlay, _prevExit;
    private float _prevTimeLose;
    private int _prevIndex = -1;
    private float _killEndAt = float.NegativeInfinity;
    private bool _seenEdge, _arrivalEdge, _exitEdge, _failEdge;
    private string _failSentence, _failWhy;
    private bool _exitTaken;
    private int _attempt;
    private float _attemptAt = -1f;
    private bool _knifeHidden;
    private bool _crouchSaid, _standSaid;
    private float _clock = -1f;
    private bool _settling;
    private int _settleIdx = -1;
    private Vector3 _settlePoint;
    private float _settleBest, _settleBestAt, _settleStartAt;

    private static float Flat(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private Vector3? DeepPoint(Location6_HintPathRing ring, int index)
    {
        try
        {
            var arr = ring?.targetsMove;
            if (arr == null || index < 0 || index >= arr.Length || arr[index] == null) return null;
            var c = arr[index].position;
            var feet = WorldRefs.FeetOrZero;
            c.y = feet.y;
            var ex = ring.objectExampleHint;
            var agent = ex != null ? ex.GetComponent<NavMeshAgent>() : null;
            int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
            if (NavMesh.SamplePosition(c, out NavMeshHit hit, 1.0f, areaMask)) c = hit.position;
            if (Flat(feet, c) <= 0.5f) return null;
            return c;
        }
        catch { return null; }
    }

    public void Reset()
    {
        _layout = null;
        _layoutTried = -10f;
        _prevKill = _prevPlay = _prevExit = false;
        _prevTimeLose = 0f;
        _prevIndex = -1;
        _killEndAt = float.NegativeInfinity;
        _seenEdge = _arrivalEdge = _exitEdge = _failEdge = false;
        _failSentence = _failWhy = null;
        _exitTaken = false;
        _attempt = 0;
        _attemptAt = -1f;
        _knifeHidden = false;
        _crouchSaid = _standSaid = false;
        _clock = -1f;
        _seenFrame = -1;
        _settling = false;
        _settleIdx = -1;
        ResetKnifeMotion();
    }

    internal bool Running
    {
        get
        {
            if (!_p.Active(Location6Profile.Q2)) return false;
            var k = _p.Chaser;
            if (k == null) return false;
            try { if (!k.gameObject.activeInHierarchy) return false; } catch { return false; }
            return !_exitTaken;
        }
    }

    public bool Active => Running;

    public bool Armed
    {
        get
        {
            if (Running || _exitTaken) return false;
            try { return (WorldRefs.World?.indexHint ?? -1) == 3; } catch { return false; }
        }
    }

    public float Clock => _prevKill ? _failClock : _clock;

    private float _failClock;

    public bool Failing
    {
        get
        {
            var k = _p.Chaser;
            bool kill = false;
            try { kill = k != null && k.killNow; } catch { }
            return kill || Now - _killEndAt < 0.7f;
        }
    }

    public string MarkerLabel => S("t.marker");

    internal int SeenFrameNo => _seenFrame;
    private int _seenFrame = -1;

    public void Tick()
    {
        var k = _p.Chaser;
        var ring = _p.Ring;
        if (k == null) return;
        float timeLose = 0f;
        bool kill = false, exit = false;
        double t = -1;
        try { timeLose = k.timeLose; kill = k.killNow; exit = k.playerExit; } catch { }
        try { var d = k.cutScene; if (d != null) t = d.time; } catch { }
        float prevClock = _clock;
        _clock = (float)t;

        if (_prevTimeLose <= 0f && timeLose > 0f && !kill && !exit) { _seenEdge = true; _seenFrame = Time.frameCount; }

        if (kill && !_prevKill)
        {
            _failEdge = true;
            _failClock = Mathf.Max(prevClock, 0f);
            if (_failClock >= 67.9f) { _failWhy = "czas"; _failSentence = S("fail.time"); }
            else if (_prevTimeLose > 0f && timeLose <= 0.0001f) { _failWhy = "laska"; _failSentence = S("fail.seen"); }
            else { _failWhy = "blisko"; _failSentence = S("fail.near"); }
            _knifeHidden = false;
            _standSaid = true;
        }
        if (!kill && _prevKill) _killEndAt = Now;

        bool play = false;
        int index = -1;
        try { if (ring != null) { play = ring.play; index = ring.indexTarget; } } catch { }
        if (_prevPlay && !play && !kill && !_prevKill && index == _prevIndex)
        {
            var deep = DeepPoint(ring, index);
            if (deep.HasValue)
            {
                _settling = true; _settleIdx = index; _settlePoint = deep.Value;
                _settleBest = float.MaxValue; _settleBestAt = Now; _settleStartAt = Now;
                var f0 = WorldRefs.FeetOrZero;
                ModLog.Line("SEQ", $"znak gaśnie na skraju miejsca {index + 1} (gracz {f0.x:F2};{f0.z:F2}); dojście w głębi, w {deep.Value.x:F2};{deep.Value.z:F2}, {Flat(f0, deep.Value):F2} m dalej");
            }
            else _arrivalEdge = true;
        }
        if (_settling)
        {
            if (kill || play || index != _settleIdx) _settling = false;
            else
            {
                float d = Flat(WorldRefs.FeetOrZero, _settlePoint);
                if (d < _settleBest - 0.1f) { _settleBest = d; _settleBestAt = Now; }
                if (d <= 0.5f || (d <= 1.2f && Now - _settleBestAt > 2.0f) || Now - _settleStartAt > 3.0f)
                {
                    _settling = false;
                    _arrivalEdge = true;
                    ModLog.Line("SEQ", $"dojście w głębi miejsca {index + 1}: {d:F2} m od środka{(Now - _settleStartAt > 3.0f ? " (po 3 s od zgaśnięcia znaku)" : string.Empty)}");
                }
            }
        }
        if (play && !_prevPlay && index == 0) { _attempt++; _attemptAt = Now; _crouchSaid = _standSaid = false; ResetKnifeMotion(); }

        if (exit && !_prevExit)
        {
            _exitEdge = true;
            SceneBeats.Once("exit", S("b.exit"));
        }

        _prevTimeLose = timeLose;
        _prevKill = kill;
        _prevPlay = play;
        _prevIndex = index;
        _prevExit = exit;

        Beats(kill);
    }

    public bool TakeSeen() { bool b = _seenEdge; _seenEdge = false; return b; }

    public bool SeenNow
    {
        get
        {
            var k = _p.Chaser;
            try { return k != null && k.timeLose > 0f && !k.killNow && !k.playerExit; } catch { return false; }
        }
    }

    public bool TakeFailure(out string sentence, out string why)
    {
        sentence = _failSentence;
        why = _failWhy;
        bool b = _failEdge;
        _failEdge = false;
        return b;
    }

    public bool TakeArrival() { bool b = _arrivalEdge; _arrivalEdge = false; return b; }

    public bool TakeExit()
    {
        bool b = _exitEdge;
        _exitEdge = false;
        if (b) _exitTaken = true;
        return b;
    }

    public SeqMarker Marker
    {
        get
        {
            var ring = _p.Ring;
            var m = new SeqMarker();
            if (ring == null) return m;
            try
            {
                bool kill = _p.Chaser?.killNow ?? false;
                bool settle = _settling && !ring.play;
                m.Shown = (ring.play || settle) && !kill;
                m.Index = ring.indexTarget;
                var arr = ring.targetsMove;
                if (settle) m.Target = _settlePoint;
                else if (arr != null && m.Index >= 0 && m.Index < arr.Length && arr[m.Index] != null) m.Target = arr[m.Index].position;
                else m.Shown = false;
            }
            catch { m.Shown = false; }
            return m;
        }
    }

    private NavMeshPath _path;
    private bool _calcFailed;
    private string _pathLog;

    public bool MarkerPath(Vector3 from, List<Vector3> corners)
    {
        var ring = _p.Ring;
        if (ring == null) return false;
        var m = Marker;
        if (!m.Shown) return false;
        if (!_calcFailed)
        {
            try
            {
                var ex = ring.objectExampleHint;
                var agent = ex != null ? ex.GetComponent<NavMeshAgent>() : null;
                int areaMask = agent != null ? agent.areaMask : NavMesh.AllAreas;
                Vector3 src = from;
                if (NavMesh.SamplePosition(from, out NavMeshHit hit, 1.5f, areaMask)) src = hit.position;
                _path ??= new NavMeshPath();
                if (NavMesh.CalculatePath(src, m.Target, areaMask, _path))
                {
                    var arr = _path.corners;
                    if (arr != null && arr.Length > 0)
                    {
                        int moved = 0;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            var c = arr[i];
                            if (i > 0 && i < arr.Length - 1) { var o = OffEdge(c, areaMask); if ((o - c).sqrMagnitude > 1e-4f) moved++; c = o; }
                            corners.Add(c);
                        }
                        LogOnce($"droga gry: NavMesh.CalculatePath z maską obszarów śladu{(moved > 0 ? ", narożniki odsunięte od przeszkód na szerokość ciała" : string.Empty)}");
                        return true;
                    }
                }
            }
            catch (Exception e)
            {
                _calcFailed = true;
                ModLog.Line("SEQ", $"droga gry: NavMesh.CalculatePath nieczynne ({e.GetType().Name}); zapas: kierunek najmłodszego śladu");
            }
        }
        try
        {
            var list = ring.objectsHint;
            if (list != null && list.Count > 0)
            {
                var go = list[list.Count - 1];
                var agent = go != null ? go.GetComponent<NavMeshAgent>() : null;
                if (agent != null && agent.hasPath)
                {
                    corners.Add(agent.steeringTarget);
                    corners.Add(m.Target);
                    LogOnce("droga gry: narożnik najmłodszego śladu");
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    private const float CornerClearance = Walk.PathPlanner.BodyRadius + 0.15f;

    private static Vector3 OffEdge(Vector3 c, int areaMask)
    {
        try
        {
            if (!NavMesh.FindClosestEdge(c, out NavMeshHit e, areaMask)) return c;
            if (e.distance >= CornerClearance) return c;
            var away = c - e.position;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) { away = e.normal; away.y = 0f; }
            if (away.sqrMagnitude < 1e-4f) return c;
            away.Normalize();
            var moved = c + away * (CornerClearance - e.distance);
            if (NavMesh.SamplePosition(moved, out NavMeshHit h, 0.2f, areaMask) && Flat(h.position, moved) < 0.1f) return h.position;
            return c;
        }
        catch { return c; }
    }

    private void LogOnce(string what)
    {
        if (_pathLog == what) return;
        _pathLog = what;
        ModLog.Line("SEQ", what);
    }

    private readonly List<SeqThreat> _threats = new();
    private readonly SeqThreat _knife = new() { Key = "mita_noz" };

    public IReadOnlyList<SeqThreat> Threats
    {
        get
        {
            _threats.Clear();
            var body = _p.KnifeBodyGo();
            if (body == null) return _threats;
            try
            {
                var tr = body.transform;
                _knife.Label = S("t.knife");
                _knife.Body = body;
                _knife.Feet = tr.position;
                var head = tr.Find("Armature/Hips/Spine/Chest/Neck2/Neck1/Head");
                var chest = tr.Find("Armature/Hips/Spine/Chest");
                _knife.Head = head != null ? head.position : tr.position + Vector3.up * 1.5f;
                _knife.Chest = chest != null ? chest.position : tr.position + Vector3.up * 1.1f;
                _knife.Forward = tr.forward;
                _threats.Add(_knife);
            }
            catch { }
            return _threats;
        }
    }

    internal string KnifeActivity()
    {
        float c = _clock;
        if (c < 0f) return null;
        if (c < 8.43f) return S("a.k_runs_down");
        if (c < 12.56f) return S("a.k_checks");
        if (c < 15.27f) return S("a.k_walks");
        if (c < 35f) return S("a.k_talks");
        if (c < 44.63f) return S("a.k_walks");
        if (c < 61.93f) return S("a.k_looks");
        return S("a.k_runs");
    }

    public string Activities()
    {
        var parts = new List<string>();
        if (CharacterSight.InView("mita_noz") || (_p.KnifeBodyGo() != null && A11y.RealTime.SequenceHost.Visible(Threats.FirstOrDefault() ?? _knife)))
        {
            string a = KnifeActivity();
            if (a != null) parts.Add($"{S("t.knife")}: {a}.");
        }
        if (CharacterSight.InView("mita_klatka"))
        {
            string a = _p.Beats.CageActivity();
            if (a != null) parts.Add($"{S("t.cage")}: {a}.");
        }
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    private GuideLayout _layout;
    private float _layoutTried = -10f;
    private readonly Location6Track.Forecast _forecast = new();

    private static GuideBox? BoxOf(GameObject go)
    {
        if (go == null) return null;
        try
        {
            var bc = go.GetComponent<BoxCollider>() ?? go.GetComponentInChildren<BoxCollider>(true);
            if (bc == null) return null;
            var tr = bc.transform;
            var c = tr.TransformPoint(bc.center);
            var sz = Vector3.Scale(bc.size, tr.lossyScale);
            return GuideBox.Make(c.x, c.z, tr.eulerAngles.y, Mathf.Abs(sz.x), Mathf.Abs(sz.z));
        }
        catch { return null; }
    }

    private GameObject TriggerNamed(string name) => _p.O.Go(Location6Profile.Q2 + "/" + name);

    public GuideLayout Layout
    {
        get
        {
            if (_layout != null) return _layout;
            if (Time.realtimeSinceStartup - _layoutTried < 1f) return null;
            _layoutTried = Time.realtimeSinceStartup;
            var h1 = BoxOf(_p.O.Go(Location6Profile.Q2 + "/PathHint/PlaceHide 1"));
            var h2 = BoxOf(_p.O.Go(Location6Profile.Q2 + "/PathHint/PlaceHide 2"));
            var h3 = BoxOf(_p.O.Go(Location6Profile.Q2 + "/PathHint/PlaceHide 3"));
            var ex = BoxOf(_p.O.Go(Location6Profile.Exit));
            var sit = BoxOf(TriggerNamed("TriggerSitStart"));
            var start = BoxOf(TriggerNamed("TriggerStartAttack"));
            var stand = BoxOf(TriggerNamed("TriggerStandup"));
            if (!h1.HasValue || !h2.HasValue || !h3.HasValue || !ex.HasValue || !sit.HasValue || !start.HasValue || !stand.HasValue)
            {
                ModLog.Line("SEQ-AUTO", $"miejsca sekwencji niepełne: kryjówki {h1.HasValue}/{h2.HasValue}/{h3.HasValue}, wyjście {ex.HasValue}, pasy {sit.HasValue}/{start.HasValue}/{stand.HasValue}");
                return null;
            }
            _layout = new GuideLayout
            {
                Hide1 = h1.Value, Hide2 = h2.Value, Hide3 = h3.Value, Exit = ex.Value, Sit = sit.Value, Start = start.Value, Stand = stand.Value,
                Switch1 = Location6Track.Switch1, Switch2 = Location6Track.Switch2, StandFrom = Location6Track.StandFrom, KillAt = Location6Track.KillAt,
                MinX = 9.9f, MaxX = 22.1f, MinZ = -21.0f, MaxZ = -7.6f,
                MinY = -3.1f, MaxY = 0.5f,
                ExitMinY = -0.5f,
            };
            ModLog.Line("SEQ-AUTO", $"miejsca sekwencji: kryjówki {h1.Value} | {h2.Value} | {h3.Value}; wyjście {ex.Value}; przysiad {sit.Value}; start {start.Value}; wstawanie {stand.Value}");
            return _layout;
        }
    }

    public IGuideForecast Forecast => _forecast;

    public bool TimelineRunning
    {
        get
        {
            if (!Running) return false;
            var k = _p.Chaser;
            try
            {
                if (k.killNow || k.playerExit) return false;
                var d = k.cutScene;
                return d != null && d.state == UnityEngine.Playables.PlayState.Playing;
            }
            catch { return false; }
        }
    }

    public bool AwaitingStart
    {
        get
        {
            if (!Running || TimelineRunning) return false;
            var k = _p.Chaser;
            var ring = _p.Ring;
            try
            {
                if (k.killNow || k.playerExit) return false;
                if (ring != null && ring.play) return false;
                var st = TriggerNamed("TriggerStartAttack");
                return st != null && st.activeInHierarchy;
            }
            catch { return false; }
        }
    }

    public float GraceLeft
    {
        get { try { var k = _p.Chaser; return k != null ? Mathf.Max(0f, k.timeLose) : 0f; } catch { return 0f; } }
    }

    public int GamePhase
    {
        get
        {
            var ring = _p.Ring;
            if (ring == null || !TimelineRunning) return -1;
            try
            {
                int idx = ring.indexTarget;
                bool play = ring.play;
                return idx switch
                {
                    0 => play ? GuidePhase.Go1 : GuidePhase.Wait1,
                    1 => play ? GuidePhase.Go2 : GuidePhase.Wait2,
                    _ => play ? GuidePhase.Go3 : GuidePhase.Exit,
                };
            }
            catch { return -1; }
        }
    }

    public int GamePosture
    {
        get
        {
            try
            {
                var pm = WorldRefs.PlayerMove;
                if (pm != null && pm.needSit) return 1;
                var sit = TriggerNamed("TriggerSitStart");
                return sit != null && sit.activeInHierarchy ? 0 : 2;
            }
            catch { return 0; }
        }
    }

    public void LiveZones(List<GuideBox> list)
    {
        var k = _p.Chaser;
        try
        {
            var arr = k?.triggersDanger;
            if (arr == null) return;
            for (int n = 1; n <= 3; n++)
            {
                for (int i = 0; i < arr.Length; i++)
                {
                    var z = arr[i];
                    if (z == null || z.gameObject.name != "TriggerDanger " + n) continue;
                    var b = BoxOf(z.gameObject);
                    if (b.HasValue) list.Add(b.Value);
                }
            }
        }
        catch { }
    }

    public void StaticZones(List<GuideBox> list)
    {
        try
        {
            var q = _p.O.Go(Location6Profile.Q2);
            if (q == null) return;
            var tr = q.transform;
            for (int i = 0; i < tr.childCount; i++)
            {
                var z = tr.GetChild(i).Find("TriggerKill");
                if (z == null) continue;
                var b = BoxOf(z.gameObject);
                if (b.HasValue) list.Add(b.Value);
                return;
            }
        }
        catch { }
    }

    public GuideBox ForecastZone(float t, int zone) => Location6Track.ZoneAt(t, zone);

    private Vector3? _kRest;
    private Vector3 _kPrev;
    private float _kPrevAt = -1f, _kSpeed;

    private void ResetKnifeMotion()
    {
        _kRest = null;
        _kPrevAt = -1f;
        _kSpeed = 0f;
    }

    private static string Dir(string text, Vector3? at)
    {
        try { return at.HasValue ? BeatDirection.Apply(text, at.Value) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private static float AngleTo(Vector3 dir, Vector3 from, Vector3 to)
    {
        var a = new Vector2(dir.x, dir.z);
        var b = new Vector2(to.x - from.x, to.z - from.z);
        if (a.sqrMagnitude < 1e-4f || b.sqrMagnitude < 1e-4f) return 180f;
        return Vector2.Angle(a, b);
    }

    private void Beats(bool kill)
    {
        if (!Running || kill || _attempt <= 0) return;
        float c = _clock;
        string n = "." + _attempt;
        float now = Now;

        if (!_knifeHidden && CharacterSight.SpokenSince("mita_noz", _attemptAt))
        {
            _knifeHidden = true;
            CharacterSight.Hide("mita_noz", 75f, "w sekwencji mówi o niej ton");
        }

        var body = _p.KnifeBodyGo();
        Vector3? kpos = null;
        Vector3 kfwd = Vector3.zero;
        try { if (body != null) { kpos = body.transform.position; kfwd = body.transform.forward; } } catch { kpos = null; }
        if (!kpos.HasValue) { _kPrevAt = -1f; _kSpeed = 0f; }
        else if (_kPrevAt < 0f) { _kPrev = kpos.Value; _kPrevAt = now; _kSpeed = 0f; }
        else if (now - _kPrevAt >= 0.2f) { _kSpeed = Flat(kpos.Value, _kPrev) / (now - _kPrevAt); _kPrev = kpos.Value; _kPrevAt = now; }

        if (kpos.HasValue && c < 8.43f && kpos.Value.y > -0.6f && !SceneBeats.HasFired("s8.door_top" + n))
            SequenceHost.Beat("s8.door_top" + n, Dir(S("b.door_top"), kpos), priority: true);

        bool knife = body != null && SequenceHost.Visible(Threats.FirstOrDefault() ?? _knife);
        if (c >= 15.73f && c < 33f && knife && !SceneBeats.HasFired("s8.k_talk" + n)) SequenceHost.Beat("s8.k_talk" + n, Dir(S("b.k_talk"), kpos));
        if (kpos.HasValue && c >= 34f && c < 44f && !SceneBeats.HasFired("s8.k_leaves" + n))
        {
            if (!_kRest.HasValue) _kRest = kpos.Value;
            else if (c >= 35f)
            {
                float moved = Flat(kpos.Value, _kRest.Value);
                if (moved >= 0.3f || c >= 37f)
                {
                    bool toYou = moved >= 0.3f && AngleTo(kpos.Value - _kRest.Value, kpos.Value, WorldRefs.FeetOrZero) <= 30f;
                    SequenceHost.Beat("s8.k_leaves" + n, Dir(S(toYou ? "b.k_leaves_you" : "b.k_leaves"), kpos));
                }
            }
        }
        if (kpos.HasValue && _kSpeed > 0.5f && !SeenNow && !SceneBeats.HasFired("s8.k_pass" + n))
        {
            var me = WorldRefs.FeetOrZero;
            if (Flat(kpos.Value, me) < 2.5f && Mathf.Abs(kpos.Value.y - me.y) < 1.0f && AngleTo(kfwd, kpos.Value, me) > 35f)
                SequenceHost.Beat("s8.k_pass" + n, Dir(S("b.k_pass"), kpos));
        }
        if (c >= 45f && c < 61.5f && knife && !SceneBeats.HasFired("s8.k_looks" + n)) SequenceHost.Beat("s8.k_looks" + n, Dir(S("b.k_looks"), kpos));
        if (c >= 62f && knife && !SceneBeats.HasFired("s8.k_back" + n)) SequenceHost.Beat("s8.k_back" + n, Dir(S("b.k_back"), kpos));
        if (c >= 44.02f && CharacterSight.InView("mita_klatka")) SequenceHost.Beat("s8.cage_looks" + n, S("b.cage_looks"));

        if (!_crouchSaid && SequenceHost.GameHoldsCrouch())
        {
            _crouchSaid = true;
            SequenceHost.Beat("s8.crouch" + n, S("b.crouch"));
        }
        if (_crouchSaid && !_standSaid && !SequenceHost.GameHoldsCrouch() && Now - _killEndAt > 1.0f)
        {
            _standSaid = true;
            SequenceHost.Beat("s8.stand" + n, S("b.stand"), priority: true);
        }
    }
}
#endif
