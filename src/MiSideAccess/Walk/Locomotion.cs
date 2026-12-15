using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class Locomotion
{
    private enum LegKind { Grid, Door, Fake, Zone, Moving, Settle, Route, Portal }

    private sealed class Leg
    {
        public LegKind Kind;
        public PlanGoal Goal;
        public Func<Vector3, PlanGoal> Lazy;
        public DoorDef Door;
        public string Label;
        public bool FinalReach;
        public Func<Vector3, PlanGoal> Remake;
        public Relocations.Portal Portal;
        public Vector3 Cross;
        public PlanGoal Loose;
    }

    private enum Phase { Idle, Planning, Walking, Door, Fake, Zone, Moving, Recover, Arriving, Settle, Follow, RoutePlan, Portal }

    private static readonly float[] StepDepths = { 1.4f, 1.3f, 1.2f };
    private static readonly float[] StepSides = { 0f, 0.3f, -0.3f };

    internal static float? TestStepDepth;

    private static Vector3 _settlePoint;
    private static DoorDef _settleDoor;

    private static Target _target;
    private static string _mode = string.Empty;
    private static readonly List<Leg> Legs = new();
    private static int _leg;
    private static Phase _phase = Phase.Idle;
    private static PathPlanner.Job _job;
    private static List<Vector3> _path;
    private static int _seg;
    private static bool _partial;

    private static float _startAt, _phaseAt, _progAt;
    private static Vector3 _progPos, _prevPos;
    private static float _walked;
    private static int _recoverCount, _nudges, _replans;
    private static int _recoverH, _recoverV;
    private static float _recoverUntil;
    private static Phase _afterRecover;
    private static bool _wallHit;
    private static float _doorBest;

    private static int _driveH, _driveV;
    private static float _driveYaw;
    private static bool _driving, _drovePrev, _setYaw;
    private static float _headPrev;
    private static int _steps;
    private static float _moveTime;
    private static bool _fixedLogged;
    private static float _browseKeyAt = float.NegativeInfinity;
    private static bool _graceCheck;
    private static float _arriveAt;
    private static bool _resultSaid;
    private static int _marchSerial;
    private static int _doorsHash;
    private static float _doorsAt;
    private static int _levelFrames;
    private static int _charBlocks;
    private static bool _charWait;

    private const int LevelFrames = 6;

    private const int MaxCharBlocks = 3;

    private const float LookAhead = 0.5f;
    private const float TurnFirst = 25f;
    private const float ProgressWindow = 0.6f;
    private const float ProgressMin = 0.2f;
    private const float DoorStall = 1.5f;
    private const float MaxMarch = 60f;
    private const float BrowseGrace = 0.15f;
    private const float ReachInteractive = 0.7f;
    private const float ReachState = 1.3f;

    public static bool Active => _phase != Phase.Idle;
    public static string Mode => _mode;
    public static Target CurrentTarget => _target;

    public static string LastResult { get; private set; }

    public static bool LastTeleportCut { get; private set; }

    public static void Reset()
    {
        ZeroMoves();
        _phase = Phase.Idle;
        _target = null;
        Legs.Clear();
        _job = null;
        _driving = _drovePrev = false;
        _crossStop = false;
        _crossSentence = null;
        LastResult = null;
    }

    private static float Now => Time.realtimeSinceStartup;

    public static void NoteBrowseKey()
    {
        _browseKeyAt = Now;
        _graceCheck = true;
    }

    public static void Go(Target t)
    {
        if (Active && _mode != "teleport") { Stop("walk.stopped", "drugie Shift z Home"); return; }
        Begin(t, "go");
    }

#if FULL
    private static Target _useAfter;

    public static void GoThenUse(Target t)
    {
        if (Active && _mode != "teleport") Stop(null, "nowy marsz z użyciem");
        Begin(t, "go");
        if (Active && _mode == "go") _useAfter = t;
    }
#endif

    public static void Pass(Target t)
    {
        if (t == null) { Say(Strings.T("walk.no_target")); return; }
        if (t.Group != TargetGroup.Passages) { Say(Strings.T("walk.not_passage")); return; }
        if (Active) Stop(null, "nowe przejście");
        Begin(t, "pass");
    }

    public static void Teleport(Target t)
    {
        ModLog.Line("TELEPORT", $"żądanie: {t?.Name ?? "(brak celu)"}");
        if (Active) Stop(null, "teleport");
        Begin(t, "teleport");
    }

    private static void Begin(Target t, string mode)
    {
        if (t == null) { Say(Strings.T("walk.no_target")); return; }
        if (GameplayGate.Mode != GameplayMode.Walk)
        {
            string hint = GameplayGate.HoldSentence != null ? null : KeyHintWatcher.SentenceAnswer();
            if (GameplayGate.HoldSentence != null) Say(GameplayGate.HoldSentence);
            else if (hint != null) Say(hint);
            else Say(GameplayGate.Mode == GameplayMode.Tetris ? Strings.T("msg.tetris_key") : GameplayGate.HoldKeyText());
            if (mode == "teleport") ModLog.Line("TELEPORT", $"odmowa: tryb {GameplayGate.Mode}");
            return;
        }
        var feet = WorldRefs.Feet;
        if (!feet.HasValue) { Say(Strings.T("msg.wait")); return; }

        if (t.Surrounds)
        {
            Say(Strings.T("walk.around_here", t.Name));
            if (mode == "teleport") ModLog.Line("TELEPORT", $"odmowa: {t.Name} dookoła gracza");
            LastResult = "arrived";
            return;
        }
        string noMarch = null;
        try { noMarch = SceneProfiles.Current?.NoMarch(t); } catch { }
        if (!string.IsNullOrEmpty(noMarch))
        {
            Say(noMarch);
            ModLog.Line(mode == "teleport" ? "TELEPORT" : "WALK", $"{mode} {t.Name}: odmowa profilu sceny (cel bez marszu)");
            LastResult = "fail:bez marszu";
            return;
        }
        if (mode == "teleport" && t.Kind == TargetKind.Moving)
        {
            Say(Strings.T("walk.teleport_moving"));
            ModLog.Line("TELEPORT", $"odmowa: {t.Name} ma ruchomy koniec");
            LastResult = "fail:teleport";
            return;
        }
#if FULL
        if (mode == "teleport" && Junctions.Active && !Settings.TeleportWhereLimited.Value)
        {
            Say(Strings.T("walk.teleport_limited"));
            ModLog.Line("TELEPORT", $"odmowa: {t.Name}, miejsce z ograniczonym prowadzeniem (ustawienie TeleportWhereLimited wyłączone)");
            LastResult = "fail:teleport";
            return;
        }
#endif

        Look.CancelAround("marsz");
        Interact.Reset();
        PathPlanner.ClearMarks("nowy marsz");
        _target = t;
        _mode = mode;
        _marchSerial++;
        _resultSaid = false;
        LastTeleportCut = false;
        Legs.Clear();
        if (!BuildLegs(t, mode, feet.Value, out string fail))
        {
            ModLog.Line("WALK", $"{mode} {t.Name}: {fail}");
            Say(mode == "teleport" ? Strings.T("walk.teleport_fail") : NoPath(t.Name));
            _target = null;
            return;
        }

        if ((mode == "go" || mode == "teleport") && Legs.Count == 1 && Legs[0].Kind == LegKind.Grid && Legs[0].Goal.Accept(feet.Value))
        {
            Look.AimAt(AimPoint(t, feet.Value));
            Say(Strings.T("walk.already_there", t.Name));
            ModLog.Line(mode == "teleport" ? "TELEPORT" : "WALK-END", $"{t.Name}: już na miejscu{(mode == "teleport" ? ", bez przeniesienia" : string.Empty)}");
            LastResult = "arrived";
            _target = null;
            return;
        }

        _leg = -1;
        _startAt = Now;
        _relocSerial = Relocations.Serial;
        _walked = 0f;
        _prevPos = feet.Value;
        _steps = 0;
        _moveTime = 0f;
        _nudges = 0;
        _replans = 0;
        _charBlocks = 0;
        _charWait = false;
        _following = false;
        _fixedLogged = false;
        _partial = false;
#if FULL
        _remoteReach = false;
#endif
        LastResult = null;
        _levelFrames = mode == "teleport" ? 0 : LevelFrames;
        if (_levelFrames > 0) ModLog.Line("WALK-PITCH", $"poziomowanie wzroku z rotY {Look.Pitch:F0}");
        ModLog.Line("WALK", $"{mode}: {t.Name}, etapy: {string.Join(" > ", Legs.Select(l => l.Label))}");

        if (t.GameWay != null && mode == "go") Say(Strings.T("way.going", Geo.Meters(t.FlatDistance(feet.Value))));
#if FULL
        else if (t.GameWay != null && mode == "pass") Say(Strings.T(t.GameWay.Door != null || t.GameWay.Use != null ? "way.passing_door" : "way.passing"));
#else
        else if (t.GameWay != null && mode == "pass") Say(Strings.T(t.GameWay.Door != null ? "way.passing_door" : "way.passing"));
#endif
        else if (mode == "go") Say(Strings.T("walk.going", t.Name, Geo.Meters(t.FlatDistance(feet.Value))));
        else if (mode == "pass") Say(Strings.T("walk.passing", t.Name));
        NextLeg();
    }

    private static Vector3 AimPoint(Target t, Vector3 feet) => Look.AimPointFor(t, feet);

    private static bool BuildLegs(Target t, string mode, Vector3 feet, out string fail)
    {
        fail = null;
        var profile = SceneProfiles.Current;
        string from = Targets.PlayerRoom;

        if (t.GameWay != null)
        {
            if (mode == "teleport")
            {
                Legs.Add(GridLeg(PointGoal(t.GameWay.Point, 0.3f, "dalsza droga"), "dalsza droga"));
                return true;
            }
            _routeRebuilds = 0;
            Legs.Add(new Leg { Kind = LegKind.Route, Label = "droga gry" });
            return true;
        }

        if (t.Waypoint)
        {
            var wl = GridLeg(ZoneGoal(t), "do punktu drogi");
            wl.Remake = _ => ZoneGoal(t);
            Legs.Add(wl);
            return true;
        }

        switch (t.Kind)
        {
            case TargetKind.Door:
            {
                var def = t.Door;
                if (def == null) { fail = "drzwi bez definicji"; return false; }
#if FULL
                float side = def.ApproachSide(feet, Targets.PlayerRoom);
#else
                float side = def.Side(feet);
#endif
                var approach = def.Center + def.Normal * (side >= 0f ? def.Approach : -def.Approach);
                Legs.Add(GridLeg(PointGoal(approach, 0.15f, "podejście do drzwi"), "podejście do drzwi"));
                if (mode == "pass")
                {
                    Legs.Add(new Leg { Kind = LegKind.Door, Door = def, Label = "przejście przez drzwi" });
                    Legs.Add(new Leg { Kind = LegKind.Settle, Door = def, Label = "krok w głąb" });
                }
                return true;
            }
            case TargetKind.FakeDoor:
            {
                var cp = t.ClosestPoint(feet);
                var dir = feet - cp; dir.y = 0f;
                var front = cp + (dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back) * 0.6f;
                Legs.Add(GridLeg(PointGoal(front, 0.25f, "przed drzwiami"), "przed drzwiami"));
                if (mode == "pass") Legs.Add(new Leg { Kind = LegKind.Fake, Label = "pchnięcie drzwi" });
                return true;
            }
            case TargetKind.Zone:
            {
                AddDoorChain(profile, from, t.Room);
                var zl = GridLeg(ZoneGoal(t), "do strefy");
                zl.Remake = _ => ZoneGoal(t);
                Legs.Add(zl);
                if (mode == "pass") Legs.Add(new Leg { Kind = LegKind.Zone, Label = "wejście" });
                return true;
            }
            case TargetKind.Moving:
            {
                Legs.Add(new Leg { Kind = LegKind.Moving, Label = "wzdłuż korytarza" });
                if (mode == "pass" && t.Door != null)
                {
                    Legs.Add(new Leg { Kind = LegKind.Door, Door = t.Door, Label = "przejście przez drzwi" });
                    Legs.Add(new Leg { Kind = LegKind.Settle, Door = t.Door, Label = "krok w głąb" });
                }
                return true;
            }
            case TargetKind.Furniture:
            {
                AddDoorChain(profile, from, t.Room);
                var leg = new Leg { Kind = LegKind.Grid, Label = "do mebla", FinalReach = true };
                if (Legs.Count == 0) leg.Goal = OnLevel(Furniture.ApproachGoal(t, feet), t);
                else leg.Lazy = f => OnLevel(Furniture.ApproachGoal(t, f), t);
                leg.Remake = f => OnLevel(Furniture.ApproachGoal(t, f), t);
                Legs.Add(leg);
                return true;
            }
            default:
            {
                AddDoorChain(profile, from, t.Room);
                var leg = GridLeg(ReachGoal(t), "do celu");
                leg.FinalReach = true;
                leg.Remake = _ => ReachGoal(t);
                Legs.Add(leg);
                return true;
            }
        }
    }

    private static Leg GridLeg(PlanGoal g, string label) => new() { Kind = LegKind.Grid, Goal = g, Label = label };

    private static void AddDoorChain(ISceneProfile profile, string from, string to)
    {
        if (profile == null || from == null || to == null || from == to) return;
        var prev = new Dictionary<string, (string Room, DoorDef Door)>();
        var queue = new Queue<string>();
        queue.Enqueue(from);
        prev[from] = (null, null);
        while (queue.Count > 0)
        {
            string r = queue.Dequeue();
            if (r == to) break;
            foreach (var d in profile.Doors)
            {
                string other = d.RoomA == r ? d.RoomB : d.RoomB == r ? d.RoomA : null;
                if (other == null || prev.ContainsKey(other)) continue;
                prev[other] = (r, d);
                queue.Enqueue(other);
            }
        }
        if (!prev.ContainsKey(to)) return;
        var chain = new List<(string From, DoorDef Door)>();
        string cur = to;
        while (prev[cur].Door != null) { chain.Add((prev[cur].Room, prev[cur].Door)); cur = prev[cur].Room; }
        chain.Reverse();
        foreach (var (room, door) in chain)
        {
            var approach = door.ApproachPoint(room);
            Legs.Add(GridLeg(PointGoal(approach, 0.15f, "podejście do drzwi"), "podejście do drzwi"));
            Legs.Add(new Leg { Kind = LegKind.Door, Door = door, Label = "przejście przez drzwi" });
        }
    }

    private static PlanGoal PointGoal(Vector3 p, float tol, string label) => new()
    {
        Label = label,
        Point = p,
        Radius = tol,
        Accept = c => Flat(c, p) <= tol,
    };

    internal static PlanGoal GoalFor(Target t, Vector3 feet)
    {
        switch (t.Kind)
        {
            case TargetKind.Furniture:
                return OnLevel(Furniture.ApproachGoal(t, feet), t);
            case TargetKind.Door when t.Door != null:
            {
                var d = t.Door;
#if FULL
                var ap = d.Center + d.Normal * (d.ApproachSide(feet, Targets.PlayerRoom) >= 0f ? d.Approach : -d.Approach);
#else
                var ap = d.Center + d.Normal * (d.Side(feet) >= 0f ? d.Approach : -d.Approach);
#endif
                return PointGoal(ap, 0.15f, t.Name);
            }
            default:
                return ReachGoal(t);
        }
    }

    private static PlanGoal ReachGoal(Target t)
    {
        bool interactive = t.Kind == TargetKind.Interactive;
        bool character = t.Kind == TargetKind.Character;
        float reach = interactive ? ReachInteractive : ReachState;
#if FULL
        if (interactive || t.OnUse != null)
        {
            try { var r = SceneProfiles.Current?.ReachFor(t); if (r.HasValue) reach = Math.Max(ReachInteractive, r.Value - 0.2f); } catch { }
        }
#endif
        float cMin = 0.8f, cMax = 1.3f;
        Vector3? front = null;
        if (character)
        {
            try
            {
                var ap = SceneProfiles.Current?.CharacterApproach(t);
                if (ap.HasValue) { cMin = ap.Value.Min; cMax = ap.Value.Max; reach = cMax; }
                front = SceneProfiles.Current?.CharacterFront(t);
            }
            catch { }
        }
        return OnLevel(new PlanGoal
        {
            Label = t.Name,
            Point = t.Center,
            Radius = reach,
            Accept = c =>
            {
                float d = t.FlatDistance(c);
                if (character)
                {
                    if (d < cMin || d > cMax) return false;
                    if (!front.HasValue) return true;
                    var o = t.Center;
                    var v = new Vector2(c.x - o.x, c.z - o.z);
                    var f = new Vector2(front.Value.x, front.Value.z);
                    if (v.sqrMagnitude < 0.0001f || f.sqrMagnitude < 0.0001f) return true;
                    return Vector2.Dot(v.normalized, f.normalized) >= 0.5f;
                }
                return d <= reach;
            },
            Confirm = c => Sight.Clear(c + Vector3.up * 1.55f, t.Center, t.Go),
        }, t);
    }

    internal static PlanGoal OnLevel(PlanGoal g, Target t)
    {
        if (g == null || t == null || !PathPlanner.MultiLevel) return g;
        float? fy = TargetFloor(t);
        if (!fy.HasValue) return g;
        float y = fy.Value;
        var acc = g.Accept;
        g.Accept = c => Mathf.Abs(c.y - y) <= 0.6f && acc(c);
        return g;
    }

    internal static float? TargetFloor(Target t)
    {
        try
        {
            if (t.Kind == TargetKind.Character && t.Go != null) return t.Go.transform.position.y;
            var c = t.Center;
            var hits = Physics.RaycastAll(c + Vector3.up * 0.2f, Vector3.down, 2.8f, PathPlanner.FloorMask, QueryTriggerInteraction.Ignore);
            float? best = null;
            if (hits != null)
                for (int i = 0; i < hits.Length; i++)
                {
                    var h = hits[i];
                    if (h.normal.y < 0.7f) continue;
                    if (!best.HasValue || h.point.y < best.Value) best = h.point.y;
                }
            return best;
        }
        catch { return null; }
    }

    private static PlanGoal ZoneGoal(Target t)
    {
        return OnLevel(new PlanGoal
        {
            Label = t.Name,
            Point = t.Center,
            Radius = 0.3f,
            Accept = c =>
            {
                try
                {
                    var b = t.Zone != null ? t.Zone.bounds : new Bounds(t.Center, new Vector3(0.5f, 1.2f, 0.5f));
                    var q = Geo.ClampToBox(b, c);
                    q.y = c.y;
                    return Flat(c, q) <= 0.12f;
                }
                catch { return Flat(c, t.Center) <= 0.4f; }
            },
        }, t);
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static void NextLeg()
    {
        _leg++;
        if (_leg >= Legs.Count) { Arrive(); return; }
        var leg = Legs[_leg];

        if (_mode == "teleport" && leg.Kind != LegKind.Grid)
        {
            ModLog.Line("TELEPORT", $"{_target?.Name}: już pod drzwiami, bez przeniesienia");
            Finish("arrived", Strings.T("walk.teleport_at_door", _target?.Name ?? string.Empty));
            return;
        }
        _phaseAt = Now;
        _progAt = Now;
        _progPos = WorldRefs.Feet ?? Vector3.zero;
        if (!_following) _recoverCount = 0;
        _wallHit = false;
        switch (leg.Kind)
        {
            case LegKind.Grid:
                StartPlan(leg);
                break;
            case LegKind.Door:
                _phase = Phase.Door;
                _doorBest = float.NegativeInfinity;
                _backedOff = false;
                _pendingFail = null;
                _doorSign = leg.Door.Side(WorldRefs.Feet ?? leg.Door.Center) >= 0f ? -1f : 1f;
                _crossStop = false;
                _crossSentence = null;
                try
                {
                    string to = _doorSign > 0f ? leg.Door.RoomB : leg.Door.RoomA;
                    _crossStop = SceneProfiles.Current?.CrossStopsAtWall(leg.Door, to, out _crossSentence) ?? false;
                    if (_crossStop) ModLog.Line("WALK", $"przejście do {to}: za progiem niewidzialna ściana, koniec tuż za nim");
                }
                catch { _crossStop = false; }
                PathPlanner.Bump("przejście przez drzwi");
                break;
            case LegKind.Fake:
                _phase = Phase.Fake;
                break;
            case LegKind.Zone:
                _phase = Phase.Zone;
                break;
            case LegKind.Moving:
                _phase = Phase.Moving;
                _movingEndPrev = float.NaN;
                break;
            case LegKind.Settle:
                StartSettle(leg);
                break;
            case LegKind.Route:
                _phase = Phase.RoutePlan;
                GameWay.Request(_target.GameWay, WorldRefs.Feet ?? Vector3.zero);
                break;
            case LegKind.Portal:
                _phase = Phase.Portal;
                ModLog.Line("WALK", $"dalsza droga: wejście w przejście {leg.Portal?.Name}, kierunek {Geo.Bearing(Vector3.zero, leg.Cross):F0}");
                break;
        }
    }

    private static void StartPlan(Leg leg)
    {
        var feet = WorldRefs.Feet ?? Vector3.zero;
        if (leg.Lazy != null)
        {
            leg.Goal = leg.Lazy(feet);
            leg.Lazy = null;
        }
        if (leg.Goal.Accept(feet) && (leg.Goal.Confirm == null || leg.Goal.Confirm(feet)))
        {
            NextLeg();
            return;
        }
        _job = new PathPlanner.Job(feet, leg.Goal);
        _phase = Phase.Planning;
    }

    public static void Monitor()
    {
        WatchDoors();
        if (_phase == Phase.Idle) return;
        var feet = WorldRefs.Feet;
        var pm = WorldRefs.PlayerMove;
        if (!feet.HasValue || pm == null) { Abort("brak gracza", null); return; }

        if (Relocations.Serial != _relocSerial)
        {
            _relocSerial = Relocations.Serial;
            OnRelocated(feet.Value);
            if (_phase == Phase.Idle) return;
        }

        _walked += Flat(feet.Value, _prevPos);
        _prevPos = feet.Value;

        if (_target != null && _target.Kind == TargetKind.Zone && GameplayGate.Mode == GameplayMode.Hold)
        {
            Finish("arrived", null);
            return;
        }

        if (_phase == Phase.Settle)
        {
            string why = null;
            if (GameplayGate.Mode != GameplayMode.Walk) why = "tryb " + GameplayGate.Mode;
            else if (Keys.PressedReal(KeyCode.Escape)) why = "Escape";
            else if (Now - _browseKeyAt > BrowseGrace && MoveKeyPressed()) why = "klawisz ruchu gry";
            if (why != null) { EndSettle(feet.Value, "przerwany: " + why); return; }
        }

        if (GameplayGate.Mode != GameplayMode.Walk)
        {
            var mode = GameplayGate.Mode;
            if (_mode == "teleport")
            {
                Abort("tryb " + mode, mode == GameplayMode.None ? Strings.T("walk.interrupted_escape") : Strings.T("msg.hold_key", Strings.T(GameplayGate.Reason)));
                return;
            }
            Stop(null, "tryb " + mode);
            Say(mode == GameplayMode.None ? Strings.T("walk.interrupted_escape") : Strings.T("walk.interrupted_hold", Strings.T(GameplayGate.Reason)), "walk-result", protectedResult: true);
            return;
        }

        bool graceOver = Now - _browseKeyAt > BrowseGrace;
        bool heldAfterGrace = false;
        if (graceOver && _graceCheck)
        {
            _graceCheck = false;
            heldAfterGrace = MoveKeyHeld();
        }
        if (graceOver && (MoveKeyPressed() || heldAfterGrace))
        {
            Stop(null, heldAfterGrace ? "klawisz ruchu gry trzymany od okna przeglądania" : "klawisz ruchu gry");
            Say(Strings.T("walk.interrupted_keys"), "walk-result", protectedResult: true);
            return;
        }
        if (Keys.PressedReal(KeyCode.Escape))
        {
            Stop(null, "Escape");
            Say(Strings.T("walk.interrupted_escape"), "walk-result", protectedResult: true);
            return;
        }
        if (_target != null && !_target.Alive)
        {
            Stop(null, "cel zniknął");
            Say(Strings.T("walk.target_gone"), "walk-result", protectedResult: true);
            return;
        }
        if (Now - _startAt > (_following ? MaxFollow : _target?.GameWay != null ? MaxRoute : MaxMarch))
        {
            Stop(null, "60 s");
            Say(Strings.T("walk.too_long"), "walk-result", protectedResult: true);
            return;
        }
        if (_following && FollowLost(feet.Value)) return;

        GameRefs.ResetAfk();

        switch (_phase)
        {
            case Phase.Planning: TickPlanning(feet.Value); break;
            case Phase.Walking: TickWalking(feet.Value); break;
            case Phase.Door: TickDoor(feet.Value); break;
            case Phase.Fake: TickFake(feet.Value); break;
            case Phase.Zone: TickZone(feet.Value); break;
            case Phase.Moving: TickMoving(feet.Value); break;
            case Phase.Recover: TickRecover(feet.Value); break;
            case Phase.Arriving: TickArriving(feet.Value); break;
            case Phase.Settle: TickSettle(feet.Value); break;
            case Phase.Follow: TickFollow(feet.Value); break;
            case Phase.RoutePlan: TickRoutePlan(feet.Value); break;
            case Phase.Portal: TickPortal(feet.Value); break;
        }
    }

    private static int _relocSerial;

    private static void OnRelocated(Vector3 feet)
    {
        var portal = Relocations.Last;
        if (portal == null) return;
        _prevPos = feet;
        _progPos = feet;
        _progAt = Now;
        if (_target?.GameWay != null)
        {
            bool expected = _leg >= 0 && _leg < Legs.Count && Legs[_leg].Kind == LegKind.Portal;
            ZeroMoves();
            ModLog.Line("PORTAL-MAP", $"dalsza droga: przejście {(expected ? "na trasie" : "poza trasą")} ({portal.Name}), stopy {feet.x:F2};{feet.y:F2};{feet.z:F2}");
            Speech.Say(Strings.T("way.through"), interrupt: false, context: "walk-nav", allowRepeat: true);
            if (expected) { NextLeg(); return; }
            RebuildRoute("przeniesienie poza trasą");
            return;
        }
        bool moved = false;
        if (_target?.Relocate != null)
        {
            int from = Relocations.Side(portal, Relocations.LastFrom);
            int tside = Relocations.Side(portal, _target.Center);
            if (from != 0 && tside != 0 && tside != from)
            {
                var before = _target.Center;
                try { _target.Relocate(p => Relocations.Map(portal, p)); moved = true; } catch { }
                var after = _target.Center;
                ModLog.Line("PORTAL-MAP", $"{_target.Name}: cel przeniesiony razem z graczem {before.x:F2};{before.y:F2};{before.z:F2} -> {after.x:F2};{after.y:F2};{after.z:F2}");
            }
        }
        if (_leg < 0 || _leg >= Legs.Count) return;
        var leg = Legs[_leg];
        if (leg.Kind != LegKind.Grid) { ModLog.Line("PORTAL-MAP", $"{_target?.Name}: etap {leg.Label} bez przeliczenia"); return; }
        if (leg.Remake != null)
        {
            try { leg.Goal = leg.Remake(feet); } catch { }
        }
        ModLog.Line("PORTAL-MAP", $"{_target?.Name}: trasa od nowa po przeniesieniu ({(moved ? "cel przeniesiony" : "cel na miejscu")}), etap {leg.Label}");
        _recoverCount = 0;
        _replans++;
        ZeroMoves();
        StartPlan(leg);
    }

    private const float MaxRoute = 240f;
    private static int _routeRebuilds;

    private static void TickRoutePlan(Vector3 feet)
    {
        var g = _target?.GameWay;
        if (g == null) { Abort("droga gry bez celu", null); return; }
        if (GameWay.Searching(g.Key)) return;
        var r = GameWay.Last(g.Key);
        if (r == null || !r.Found || Flat(r.From, feet) > 1.0f)
        {
            Fail(Strings.T("way.no_route"), r == null ? "brak trasy" : !r.Found ? "brak drogi gry" : "trasa z innego miejsca");
            return;
        }
        var add = new List<Leg>();
        foreach (var st in r.Stations)
        {
            bool final = st.Portal == null;
            var pieces = GameWay.Pieces(st, out string note);
            if (pieces != null)
            {
                ModLog.Line("WALK", $"dalsza droga: {note}");
                for (int i = 0; i < pieces.Count - 1; i++)
                {
                    var wp = pieces[i].Point;
                    var band = pieces[i].Band;
                    var loose = new PlanGoal
                    {
                        Label = "dalsza droga: punkt drogi",
                        Point = wp,
                        Radius = 0.5f,
                        Accept = c => Flat(c, wp) <= 0.5f && Mathf.Abs(c.y - wp.y) <= 0.5f,
                        Avoid = GameWay.InPortalZone,
                    };
                    add.Add(new Leg { Kind = LegKind.Grid, Goal = InBand(loose, band), Loose = loose, Label = "dalsza droga: punkt drogi" });
                }
            }
            PlanGoal goal;
            if (final && g.Zone != null)
            {
                var zone = g.Zone;
                goal = new PlanGoal
                {
                    Label = "dalsza droga: strefa",
                    Point = st.Point,
                    Radius = 0.3f,
                    Accept = c => { try { return GameWay.TouchesZone(zone, c, 0.1f); } catch { return Flat(c, st.Point) <= 0.3f; } },
                };
            }
            else
            {
                var pt = st.Point;
                float tol = final ? Mathf.Max(0.15f, g.Radius) : 0.3f;
                goal = new PlanGoal { Label = final ? "dalsza droga: koniec" : "dalsza droga: przed przejściem", Point = pt, Radius = tol, Accept = c => Flat(c, pt) <= tol && Mathf.Abs(c.y - pt.y) <= 0.6f };
            }
            goal.Avoid = GameWay.InPortalZone;
            var lastBand = pieces != null ? pieces[^1].Band : null;
            add.Add(new Leg
            {
                Kind = LegKind.Grid,
                Goal = lastBand != null ? InBand(goal, lastBand) : goal,
                Loose = lastBand != null ? goal : null,
                Label = final ? "dalsza droga: do celu" : "dalsza droga: do przejścia",
            });
            if (!final) add.Add(new Leg { Kind = LegKind.Portal, Portal = st.Portal, Cross = st.Cross, Label = "przejście" });
        }
        if (_mode == "pass" && g.Door != null)
        {
            add.Add(new Leg { Kind = LegKind.Door, Door = g.Door, Label = "przejście przez drzwi" });
            add.Add(new Leg { Kind = LegKind.Settle, Door = g.Door, Label = "krok w głąb" });
        }
        Legs.InsertRange(_leg + 1, add);
        ModLog.Line("WALK", $"dalsza droga: {r.Length:F1} m, przejść {r.Portals}; etapy: {string.Join(" > ", add.Select(l => l.Label))}");
        NextLeg();
    }

    private static PlanGoal InBand(PlanGoal g, WayPieces.Band band) => new PlanGoal
    {
        Label = g.Label,
        Point = g.Point,
        Radius = g.Radius,
        Accept = g.Accept,
        Confirm = g.Confirm,
        Reach = g.Reach,
        Avoid = c => GameWay.InPortalZone(c) || !band.Near(c.x, c.y, c.z),
    };

    private static void TickPortal(Vector3 feet)
    {
        if (Now - _phaseAt < 3.5f) return;
        ZeroMoves();
        if (_routeRebuilds < 2) { RebuildRoute("przejście nie przeniosło w 3,5 s"); return; }
        Fail(Strings.T("way.no_route"), "przejście nie przeniosło");
    }

    private static void RebuildRoute(string why)
    {
        _routeRebuilds++;
        ModLog.Line("WALK", $"dalsza droga od nowa ({why}), raz {_routeRebuilds}");
        if (_leg < 0) _leg = 0;
        if (_leg + 1 < Legs.Count) Legs.RemoveRange(_leg + 1, Legs.Count - _leg - 1);
        if (_leg < Legs.Count) Legs[_leg] = new Leg { Kind = LegKind.Route, Label = "droga gry od nowa" };
        else Legs.Add(new Leg { Kind = LegKind.Route, Label = "droga gry od nowa" });
        _job = null;
        ZeroMoves();
        _leg--;
        NextLeg();
    }

    private static bool MoveKeyPressed()
    {
        return Keys.PressedReal(KeyCode.UpArrow) || Keys.PressedReal(KeyCode.DownArrow)
            || Keys.PressedReal(KeyCode.LeftArrow) || Keys.PressedReal(KeyCode.RightArrow)
            || Keys.PressedReal(KeyCode.W) || Keys.PressedReal(KeyCode.A)
            || Keys.PressedReal(KeyCode.S) || Keys.PressedReal(KeyCode.D)
            || (Settings.DevWalkRun.Value && (Keys.Pressed(KeyCode.UpArrow) || Keys.Pressed(KeyCode.DownArrow) || Keys.Pressed(KeyCode.W)));
    }

    private static bool MoveKeyHeld()
    {
        try
        {
            return UnityEngine.Input.GetKey(KeyCode.UpArrow) || UnityEngine.Input.GetKey(KeyCode.DownArrow)
                || UnityEngine.Input.GetKey(KeyCode.LeftArrow) || UnityEngine.Input.GetKey(KeyCode.RightArrow)
                || UnityEngine.Input.GetKey(KeyCode.W) || UnityEngine.Input.GetKey(KeyCode.A)
                || UnityEngine.Input.GetKey(KeyCode.S) || UnityEngine.Input.GetKey(KeyCode.D);
        }
        catch { return false; }
    }

    private static void TickPlanning(Vector3 feet)
    {
        if (_job == null) { Abort("brak zadania trasy", null); return; }
        _job.Step(PathPlanner.BudgetPerFrame);
        if (PathPlanner.QueriesThisFrame >= PathPlanner.BudgetPerFrame)
            ModLog.Verbose("PERF", $"trasa: {PathPlanner.QueriesThisFrame} zapytań w klatce");
        if (!_job.Done) return;

        var r = _job.Result;
        var leg = Legs[_leg];
        ModLog.Line("WALK-PATH", $"{leg.Label} ({_target?.Name}): {(r.Success ? "pełna" : r.Partial ? "częściowa" : "brak")}, długość {r.Length:F1} m, narożników {r.Corners.Count}, {r.Seconds * 1000f:F0} ms, zapytań {r.Queries}, komórek {r.Expanded}");
        _job = null;
        if (!r.Success && leg.Loose != null && _mode != "teleport")
        {
            ModLog.Line("WALK-PATH", $"{leg.Label}: w pasie drogi gry bez pełnej trasy; jeszcze raz bez pasa");
            leg.Goal = leg.Loose;
            leg.Loose = null;
            StartPlan(leg);
            return;
        }
        if (!r.Success && !r.Partial)
        {
            Fail(_mode == "teleport" ? Strings.T("walk.teleport_fail") : NoPath(_target?.Name ?? string.Empty), "brak trasy");
            return;
        }
        _partial = !r.Success;
        if (_partial && leg.FinalReach && _target != null && r.Corners.Count > 0 && PartialIsReach(_target, leg.Goal, r.Corners[^1]))
        {
            ModLog.Line("WALK-PATH", $"trasa częściowa kończy się w zasięgu ({_target.FlatDistance(r.Corners[^1]):F2} m); dojście");
            _partial = false;
            r.Success = true;
            leg.Goal = new PlanGoal { Label = leg.Goal.Label, Point = r.Corners[^1], Radius = 0.15f, Accept = c => Flat(c, r.Corners[^1]) <= 0.15f };
        }

        if (_partial && _mode != "teleport" && _target?.GameWay != null)
        {
            if (_routeRebuilds < 2) { RebuildRoute("odcinek bez pełnej trasy"); return; }
            Fail(Strings.T("way.no_route"), "odcinek drogi gry bez pełnej trasy");
            return;
        }
        if (_partial && _mode != "teleport" && Junctions.Active)
        {
            Fail(NoPath(_target?.Name ?? string.Empty), "trasa częściowa w miejscu z ograniczonym prowadzeniem");
            return;
        }

        if (Junctions.Active && _mode != "teleport" && _target != null && !_target.Waypoint && _target.GameWay == null && (_leg == 0 || leg.FinalReach))
        {
            float range = 12f;
            try { float rr = SceneProfiles.Current?.SightRange(Targets.PlayerRoom) ?? 0f; if (rr > 0f) range = rr; } catch { }
            var eyes = WorldRefs.Eyes ?? feet + Vector3.up * 1.6f;
            if (!Junctions.RouteInView(eyes, r.Corners, range))
            {
                Fail(NoPath(_target.Name), "trasa poza widokiem w miejscu z ograniczonym prowadzeniem");
                return;
            }
        }

        if (_mode == "teleport") { DoTeleport(r.Corners, leg); return; }

        _path = r.Corners;
        _seg = 1;
        _phase = Phase.Walking;
        _phaseAt = Now;
        _progAt = Now;
        _progPos = feet;
    }

    private static bool PartialIsReach(Target t, PlanGoal goal, Vector3 end)
    {
        float d = t.FlatDistance(end);
        if (t.Kind == TargetKind.Interactive) return d <= Interact.Reach;
        if (t.Kind == TargetKind.Furniture)
        {
            float reach = goal != null && goal.Reach > 0f ? goal.Reach : 1.0f;
            return d <= reach + 0.35f && Furniture.SeesBox(t, end);
        }
#if FULL
        if (ReachRule.RemoteAccept(t.OnRemote != null || t.OnUse != null, t.GameWay != null, t.Waypoint, Junctions.Active, d, () => SightNear(t, end)))
        {
            _remoteReach = true;
            ModLog.Line("WALK-PATH", FormattableString.Invariant($"cel z użyciem z odległości: koniec trasy {d:F2} m od punktu celu, w zasięgu G ({ReachRule.RemoteReach:F1} m) i z widokiem"));
            return true;
        }
#endif
        return false;
    }

#if FULL
    private static bool _remoteReach;

    private static bool SightNear(Target t, Vector3 end)
    {
        try
        {
            var eyes = end + Vector3.up * 1.55f;
            var c = t.Center;
            var dir = c - eyes;
            float dist = dir.magnitude;
            if (dist < 0.05f) return true;
            if (!Physics.Raycast(eyes, dir / dist, out RaycastHit hit, dist, Sight.Mask, QueryTriggerInteraction.Ignore)) return true;
            return ReachRule.SightOk(dist, hit.distance);
        }
        catch { return false; }
    }
#endif

    private static void TickWalking(Vector3 feet)
    {
        var leg = Legs[_leg];
        bool accept = leg.Goal.Accept(feet) && (leg.Goal.Confirm == null || leg.Goal.Confirm(feet));
        bool atEnd = _path != null && _path.Count > 0 && Flat(feet, _path[^1]) <= 0.15f;
        if (accept || (atEnd && !_partial && leg.Goal.Accept(_path[^1])))
        {
            ZeroMoves();
            NextLeg();
            return;
        }
        if (atEnd)
        {
            ZeroMoves();
            if (_partial) { Fail(NoPath(_target?.Name ?? string.Empty), "trasa częściowa"); return; }
            NextLeg();
            return;
        }
        if (_wallHit && accept) { ZeroMoves(); NextLeg(); return; }
        CheckProgress(feet, Phase.Walking);
    }

    private static void CheckProgress(Vector3 feet, Phase resume)
    {
        if (Now - _progAt < ProgressWindow) return;
        float moved = Flat(feet, _progPos);
        _progAt = Now;
        _progPos = feet;
        if (moved >= ProgressMin && !_wallHit)
        {
            if (!_following || Now - _lastStuckAt > 2.5f) _recoverCount = 0;
            return;
        }
        StartRecover(feet, resume);
    }

    private static bool CharacterAhead(Vector3 feet, out string name, out Vector3 at, bool near = false)
    {
        name = null; at = feet;
        try
        {
            var dir = Quaternion.Euler(0f, _driveYaw, 0f) * Vector3.forward;
            if (Physics.Raycast(feet + Vector3.up * 1.0f, dir, out RaycastHit hit, 1.2f, 1 << 8, QueryTriggerInteraction.Ignore))
            {
                var t = Look.TargetFor(hit.collider.gameObject);
                if (t != null && t.Kind == TargetKind.Character)
                {
                    name = t.Name;
                    at = hit.collider.bounds.center;
                    return true;
                }
            }
            if (!near) return false;
            foreach (var c in Targets.All)
            {
                if (c == null || c.Kind != TargetKind.Character || c.Go == null) continue;
                var p = c.Go.transform.position;
                if (!CharacterNearCore.Blocks(feet.x, feet.z, _driveYaw, p.x, p.z)) continue;
                name = c.Name;
                at = p;
                ModLog.Line("WALK-CHAR", FormattableString.Invariant($"{c.Name}: bez trafienia promieniem, ale {Flat(p, feet):F2} m przed graczem (kierunek jazdy {_driveYaw:F0})"));
                return true;
            }
            return false;
        }
        catch { return false; }
    }

    private static bool WaitForCharacter(Vector3 feet, Phase resume)
    {
        if (_charBlocks >= MaxCharBlocks) return false;
        if (!CharacterAhead(feet, out string who, out Vector3 at, near: _recoverCount >= 1)) return false;
        _charBlocks++;
        ModLog.Line("WALK-CHAR", $"{who} na drodze ({_charBlocks} z {MaxCharBlocks}) w {at.x:F2};{at.z:F2}, gracz w {feet.x:F2};{feet.z:F2}");
        Say(Strings.T("walk.char_blocks", who));
#if FULL
        AskToStepAside(who, at, feet);
#endif
        if (resume == Phase.Walking) PathPlanner.MarkBlocked(at, 0.45f);
        _recoverH = _recoverV = 0;
        _recoverUntil = Now + 1.5f;
        _afterRecover = resume;
        _charWait = resume == Phase.Walking;
        _phase = Phase.Recover;
        _progAt = Now + 1.5f;
        _progPos = feet;
        return true;
    }

#if FULL
    private static Transform _asideBody;
    private static Vector3 _asideFrom;
    private static string _asideWho;

    private static void AskToStepAside(string who, Vector3 at, Vector3 feet)
    {
        _asideBody = null;
        _asideWho = null;
        try
        {
            if (Scenes.SceneProfiles.Current?.AskStepAside(who, at) == true)
            {
                var b = Targets.All.Where(t => t.Kind == TargetKind.Character && t.Go != null).OrderBy(t => Flat(t.Center, at)).FirstOrDefault();
                _asideBody = b?.Go?.transform;
                if (_asideBody != null) _asideFrom = _asideBody.position;
                _asideWho = who;
                return;
            }
        }
        catch (Exception ex) { ModLog.Verbose("WALK", "zejście z drogi (profil): " + ex.Message); }
        try
        {
            Il2Cpp.Location34_Communication comm = null;
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Il2Cpp.Location34_Communication>())
                if (c != null && SceneKind.InLocation(c.gameObject)) { comm = c; break; }
            if (comm == null || !comm.enabled || !comm.gameObject.activeInHierarchy) { ModLog.Line("WALK-CHAR", "prośby o zejście z drogi nie ma w tej scenie"); return; }
            bool canWalk = comm.mitaCanWalk;
            comm.timeMitaBlock = 1f;
            var body = Targets.All.Where(t => t.Kind == TargetKind.Character && t.Go != null)
                .OrderBy(t => Flat(t.Center, at)).FirstOrDefault();
            _asideBody = body?.Go?.transform;
            if (_asideBody != null) _asideFrom = _asideBody.position;
            _asideWho = who;
            ModLog.Line("WALK-CHAR", $"{who}: pole gry timeMitaBlock = 1, jak przy klawiszu ruchu w jej stronę (postać może chodzić: {canWalk}, rozmowa: {comm.interactiveNow})");
        }
        catch (Exception ex) { ModLog.Verbose("WALK", "zejście z drogi: " + ex.Message); }
    }

    private static void CheckSteppedAside()
    {
        if (_asideWho == null) return;
        string who = _asideWho;
        _asideWho = null;
        try
        {
            if (_asideBody == null || !WorldRefs.Alive(_asideBody)) return;
            float moved = Flat(_asideBody.position, _asideFrom);
            ModLog.Line("WALK-CHAR", $"{who}: po odczekaniu przesunięta o {moved:F2} m");
            if (moved < 0.4f) return;
            PathPlanner.ClearMarks("postać zeszła z drogi");
            Say(Strings.T("walk.char_steps_aside", who));
        }
        catch { }
    }
#endif

    private static void StartRecover(Vector3 feet, Phase resume)
    {
        if (WaitForCharacter(feet, resume)) return;
        if (_following && ++_followStucks >= 8)
        {
            ModLog.Line("WALK-FOLLOW", $"{_target?.Name}: utknięcie za postacią {_followStucks} razy w {feet.x:F2};{feet.z:F2}, koniec marszu");
            Fail(StuckText(feet), "utknięcie za postacią");
            return;
        }
        if (_following && _recoverCount >= 3) _recoverCount = 0;
        _recoverCount++;
        _wallHit = false;
        _lastStuckAt = Now;
        ModLog.Line("WALK-STUCK", $"{_target?.Name}: próba {_recoverCount} w {feet.x:F2};{feet.z:F2}");
        if (_following && _recoverCount == 1) MarkDoorLeafNear(feet);
        switch (_recoverCount)
        {
            case 1:
            case 2:
                _recoverH = _recoverCount == 1 ? 1 : -1;
                _recoverV = 0;
                _recoverUntil = Now + 0.3f;
                _afterRecover = resume;
                _phase = Phase.Recover;
                return;
            case 3:
                _recoverH = 0;
                _recoverV = -1;
                _recoverUntil = Now + 0.3f;
                _afterRecover = resume;
                _phase = Phase.Recover;
                var ahead = feet + Quaternion.Euler(0f, _driveYaw, 0f) * Vector3.forward * 0.35f;
                if (resume == Phase.Walking) PathPlanner.MarkBlocked(ahead, 0.15f);
                return;
            default:
                if (_recoverCount <= 6 && Settings.AllowNudges.Value && _nudges < 3 && TryNudge(feet)) { _progAt = Now; _progPos = WorldRefs.Feet ?? feet; _phase = resume; return; }
                Fail(StuckText(feet), "utknięcie");
                return;
        }
    }

    private static void TickRecover(Vector3 feet)
    {
        if (_pendingFail.HasValue)
        {
            if (Now < _recoverUntil && Depth(Legs[_leg].Door, feet) > -0.3f) return;
            var pf = _pendingFail.Value;
            _pendingFail = null;
            _recoverH = _recoverV = 0;
            ZeroMoves();
            ModLog.Line("WALK", $"krok w tył z progu: głębokość {Depth(Legs[_leg].Door, feet):F2} m");
            FailPlain(pf.Text, pf.Why);
            return;
        }
        if (Now < _recoverUntil) return;
#if FULL
        CheckSteppedAside();
#endif
        _recoverH = _recoverV = 0;
        _progAt = Now;
        _progPos = feet;
        if (_charWait)
        {
            _charWait = false;
            _replans++;
            StartPlan(Legs[_leg]);
            return;
        }
        if (_recoverCount >= 3 && _afterRecover == Phase.Walking)
        {
            _replans++;
            StartPlan(Legs[_leg]);
            return;
        }
        _phase = _afterRecover;
    }

    private static bool TryNudge(Vector3 feet)
    {
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return false;
        Vector3 dir = Quaternion.Euler(0f, _driveYaw, 0f) * Vector3.forward;
        foreach (float d in new[] { 0.5f, 0.35f, 0.25f })
        {
            foreach (float a in new[] { 0f, 30f, -30f, 60f, -60f })
            {
                var dest = feet + Quaternion.Euler(0f, a, 0f) * dir * d;
                if (!PathPlanner.CellFree(dest)) continue;
                if (EventZones.FirstCrossed(feet, dest, out _) != null) continue;
                if (Relocations.Crossed(feet, dest, out _) != null) continue;
                if (EventZones.InsideLookBox(dest, PathPlanner.BodyRadius, out _)) continue;
                try
                {
                    pm.moveV = 0; pm.moveH = 0;
                    pm.TeleportPlayer(dest, pm.rotX);
                    _nudges++;
                    ModLog.Line("WALK-NUDGE", $"{_target?.Name}: {feet.x:F2};{feet.z:F2} -> {dest.x:F2};{dest.z:F2} ({_nudges} z 3)");
                    return true;
                }
                catch (Exception ex) { ModLog.Verbose("WALK", "przesunięcie: " + ex.Message); return false; }
            }
        }
        return false;
    }

#if FULL
    internal static string StuckTextForTest(Vector3 feet) => StuckText(feet);
#endif

    private static string StuckText(Vector3 feet)
    {
#if FULL
        bool plain = Junctions.Active && !Settings.TeleportWhereLimited.Value;
#else
        bool plain = false;
#endif
        try
        {
            var dir = Quaternion.Euler(0f, _driveYaw, 0f) * Vector3.forward;
            if (Physics.Raycast(feet + Vector3.up * 0.8f, dir, out RaycastHit hit, 0.8f, PathPlanner.ObstacleMask | (1 << 11), QueryTriggerInteraction.Ignore))
            {
                var t = Look.TargetFor(hit.collider.gameObject);
                if (t != null) return Strings.T(plain ? "walk.stuck_plain" : "walk.stuck", t.Name);
                ModLog.Line("WALK-STUCK", "przeszkoda: " + (Settings.DevWalkRun.Value ? UiText.PathOf(hit.collider.gameObject) : "(obiekt bez nazwy)"));
            }
        }
        catch { }
        return Strings.T(plain ? "walk.stuck_unknown_plain" : "walk.stuck_unknown");
    }

    private static void TickDoor(Vector3 feet)
    {
        var leg = Legs[_leg];
        var def = leg.Door;
        float sign = DoorSign(def);
        float s = def.Side(feet) * sign;
        if (s > _doorBest + 0.05f) { _doorBest = s; _progAt = Now; }
        if (_crossStop && (s >= 0.6f || (s >= 0.2f && Now - _progAt >= 0.6f)))
        {
            ZeroMoves();
            PathPlanner.Bump("za drzwiami");
            ModLog.Line("DOOR-STEP", $"{RoomName(feet)}: kieszeń za progiem, głębokość {s:F2} m (ściana)");
            Targets.MarkDirty("przejście");
            string sentence = _crossSentence;
            _crossStop = false;
            Finish("arrived", sentence);
            return;
        }
        if (s >= 0.6f)
        {
            ZeroMoves();
            PathPlanner.Bump("za drzwiami");
            var profile = SceneProfiles.Current;
            string room = profile?.RoomOf(feet);
            var info = room == null ? null : profile.Room(room);
            if (info != null && Legs.Skip(_leg + 1).All(l => l.Kind == LegKind.Settle))
                Say(WalkNav.Capital(info.Nominative) + ".", "walk-result", protectedResult: true);
            Targets.MarkDirty("przejście");
            NextLeg();
            return;
        }
        if (Now - _progAt < DoorStall) return;

        if (WaitForCharacter(feet, Phase.Door)) return;
        var comp = Targets.DoorComp(def);
        bool locked = false;
        try { locked = comp != null && comp.lockDoor; } catch { }
        if (locked) { WalkNav.NoteLockTried(def); FailDoor(def, feet, Refusal(def, true, Strings.T("walk.door_locked")), "zamek"); return; }
        if (BlockerAhead(feet)) { FailDoor(def, feet, Refusal(def, false, Strings.T("walk.door_blocked")), "blokada"); return; }
        if (_recoverCount < 2)
        {
            _recoverCount++;
            _recoverH = _recoverCount == 1 ? 1 : -1;
            _recoverV = 0;
            _recoverUntil = Now + 0.25f;
            _afterRecover = Phase.Door;
            _phase = Phase.Recover;
            _progAt = Now;
            ModLog.Line("WALK-STUCK", $"drzwi: krok w bok {_recoverCount}");
            return;
        }
        FailDoor(def, feet, Refusal(def, true, Strings.T("walk.door_blocked")), "drzwi bez postępu");
    }

    private static bool _backedOff;
    private static (string Text, string Why)? _pendingFail;

    private static void FailDoor(DoorDef def, Vector3 feet, string text, string why)
    {
        float s = Depth(def, feet);
        if (s > -0.2f && !_backedOff)
        {
            _backedOff = true;
            _pendingFail = (text, why);
            _recoverH = 0;
            _recoverV = -1;
            _recoverUntil = Now + 1.5f;
            _afterRecover = Phase.Door;
            _phase = Phase.Recover;
            ModLog.Line("WALK", $"przejście nie wyszło w progu (głębokość {s:F2} m, {why}): krok w tył przed komunikatem");
            return;
        }
        FailPlain(text, why);
    }

    private static string Refusal(DoorDef def, bool locked, string fallback)
    {
        try
        {
            string s = SceneProfiles.Current?.DoorRefusal(def, locked);
            if (!string.IsNullOrEmpty(s)) return s;
        }
        catch { }
        return fallback;
    }

    private static float _doorSign = 1f;

    private static bool _crossStop;
    private static string _crossSentence;

    private static float DoorSign(DoorDef def) => _doorSign;

    private static bool BlockerAhead(Vector3 feet)
    {
        try
        {
            var dir = Quaternion.Euler(0f, _driveYaw, 0f) * Vector3.forward;
            if (Physics.Raycast(feet + Vector3.up * 1.0f, dir, out RaycastHit hit, 0.8f, 1 << 2, QueryTriggerInteraction.Ignore))
                return hit.collider != null && !hit.collider.isTrigger;
        }
        catch { }
        return false;
    }

    private static void StartSettle(Leg leg)
    {
        var feet = WorldRefs.Feet ?? Vector3.zero;
        var def = leg.Door;
        if (def == null) { NextLeg(); return; }
        if (Settings.DevWalkRun.Value && TestStepDepth.HasValue && TestStepDepth.Value < 0.65f)
        {
            ModLog.Line("DOOR-STEP", $"{RoomName(feet)}: pominięty w teście, głębokość {Depth(def, feet):F2} m");
            NextLeg();
            return;
        }
        var p = StepPoint(def, feet, out float planned);
        if (!p.HasValue)
        {
            ModLog.Line("DOOR-STEP", $"{RoomName(feet)}: bez kroku (brak wolnego miejsca), głębokość {Depth(def, feet):F2} m");
            NextLeg();
            return;
        }
        _settlePoint = p.Value;
        _settleDoor = def;
        _phase = Phase.Settle;
        string zone = Settings.DevWalkRun.Value ? EventZones.At(p.Value) : null;
        ModLog.Line("DOOR-STEP", $"{RoomName(feet)}: krok do {p.Value.x:F2};{p.Value.z:F2}, {planned:F1} m za progiem"
                                 + (zone != null ? $", punkt w uzbrojonej strefie {zone}" : string.Empty));
    }

    private static string RoomName(Vector3 feet)
    {
        try { return SceneProfiles.Current?.RoomOf(feet) ?? "-"; } catch { return "-"; }
    }

    private static float Depth(DoorDef def, Vector3 feet) => def.Side(feet) * _doorSign;

    private static Vector3? StepPoint(DoorDef def, Vector3 feet, out float planned)
    {
        planned = 0f;
        var profile = SceneProfiles.Current;
        string dest = null;
        try { dest = profile?.RoomOf(feet); } catch { }
        var side = new Vector3(-def.Normal.z, 0f, def.Normal.x);
        float[] depths = Settings.DevWalkRun.Value && TestStepDepth.HasValue ? new[] { TestStepDepth.Value } : StepDepths;
        PathPlanner.Sync();
        foreach (float d in depths)
        {
            foreach (float l in StepSides)
            {
                var p = def.Center + def.Normal * (_doorSign * d) + side * l;
                p.y = feet.y;
                if (!PathPlanner.CellFree(p)) continue;
                string room = null;
                try { room = profile?.RoomOf(p); } catch { }
                if (dest != null && room != dest) continue;
                if (!PathPlanner.StraightClear(feet, p)) continue;
                planned = d;
                return p;
            }
        }
        return null;
    }

    private static void TickSettle(Vector3 feet)
    {
        float d = Flat(feet, _settlePoint);
        if (d <= 0.1f) { EndSettle(feet, "na miejscu"); return; }
        if (_wallHit) { EndSettle(feet, "przeszkoda"); return; }
        if (Now - _phaseAt > 2.5f) { EndSettle(feet, "czas"); return; }
        if (Now - _progAt >= ProgressWindow)
        {
            float moved = Flat(feet, _progPos);
            _progAt = Now;
            _progPos = feet;
            if (moved < 0.1f) EndSettle(feet, "bez postępu");
        }
    }

    private static void EndSettle(Vector3 feet, string why)
    {
        ZeroMoves();
        var def = _settleDoor;
        float depth = def != null ? Depth(def, feet) : 0f;
        ModLog.Line("DOOR-STEP", $"{RoomName(feet)}: głębokość {depth:F2} m ({why})");
        _settleDoor = null;
        NextLeg();
    }

    private static void TickFake(Vector3 feet)
    {
        if (Now - _phaseAt < 1.2f) return;
        ZeroMoves();
        FailPlain(Strings.T("walk.door_fake"), "drzwi się nie otwierają");
    }

    private static void TickZone(Vector3 feet)
    {
        bool inside = false;
#if FULL
        try { inside = _target?.Zone != null && GameWay.TouchesZone(_target.Zone, feet, 0.05f); } catch { }
#else
        try { inside = _target?.Zone != null && Geo.InsideXZ(_target.Zone.bounds, feet); } catch { }
#endif
        if (Now - _phaseAt > 2.5f)
        {
            ZeroMoves();
            if (inside) FailPlain(Strings.T("walk.zone_nothing"), "strefa bez zdarzenia");
            else FailPlain(Strings.T("walk.door_blocked"), "strefa");
        }
    }

    private static void TickMoving(Vector3 feet)
    {
        var end = _target?.Center ?? feet;
        float dx = Mathf.Abs(end.x - feet.x);
        bool settled = Mathf.Abs(end.x - _movingEndPrev) < 0.02f;
        _movingEndPrev = end.x;
        if (dx <= 1.1f && settled)
        {
            ZeroMoves();
            NextLeg();
            return;
        }
        CheckProgress(feet, Phase.Moving);
    }
    private static float _movingEndPrev = float.NaN;

    private static void Arrive()
    {
        ZeroMoves();
        if (_mode == "go" && _target?.GameWay != null)
        {
            var g = _target.GameWay;
            Look.AimAt(g.LookAt ?? g.Point + Vector3.up * 1.0f);
            string said = g.ArrivedText ?? Strings.T("walk.arrived", _target.Name);
#if FULL
            said = ZoneStall(g) ?? said;
#endif
            Finish("arrived", said);
            return;
        }
#if FULL
        if (_mode == "pass" && _target?.GameWay?.Use != null)
        {
            var g = _target.GameWay;
            Look.AimAt(g.LookAt ?? g.Point + Vector3.up * 1.0f);
            Target use = null;
            try { use = g.Use(); } catch { }
            Finish("arrived", null);
            if (use == null) { Say(Strings.T("walk.not_now")); return; }
            var feetNow = WorldRefs.Feet ?? Vector3.zero;
            ModLog.Line("WALK", $"dalsza droga: użycie po dojściu: {use.Name} ({use.FlatDistance(feetNow):F2} m)");
            if (use.FlatDistance(feetNow) <= Interact.Reach) Interact.Use(use);
            else Interact.Remote(use);
            return;
        }
#endif
        if (_mode == "go" && _target != null)
        {
            var feet = WorldRefs.Feet ?? Vector3.zero;
            Look.AimAt(AimPoint(_target, feet));
            _phase = Phase.Arriving;
            _arriveAt = Now;
            return;
        }
        string text = null;
        if (!_resultSaid && _target != null)
            text = _mode == "teleport" ? Strings.T("walk.already_there", _target.Name) : Strings.T("walk.arrived", _target.Name);
#if FULL
        if (!_resultSaid && _mode == "pass" && _target?.GameWay?.ArrivedText != null && _target.GameWay.Door == null)
            text = _target.GameWay.ArrivedText.Length > 0 ? _target.GameWay.ArrivedText : null;
#endif
        Finish("arrived", text);
    }

#if FULL
    private static string _stallKey;
    private static float _stallAt = float.NegativeInfinity;
    private static Vector3 _stallPos;

    private static string ZoneStall(GameWayGoal g)
    {
        if (g?.Zone == null) return null;
        var feet = WorldRefs.Feet ?? Vector3.zero;
        bool again = _stallKey == g.Key && Now - _stallAt < 60f && Flat(feet, _stallPos) < 0.3f && _walked < 0.3f;
        _stallKey = g.Key;
        _stallAt = Now;
        _stallPos = feet;
        if (!again) return null;
        ModLog.Line("WALK", $"dalsza droga: drugie dojście do strefy {g.Key} bez ruchu; gra nie reaguje");
        return Strings.T("way.zone_stall");
    }
#endif

    private static void TickArriving(Vector3 feet)
    {
        var pm = WorldRefs.PlayerMove;
        bool usable = _target != null && _target.Kind == TargetKind.Interactive && pm != null && Interact.IsCastOn(pm, _target);
        if (!usable && Now - _arriveAt < 0.5f) return;
        if (FollowWanted()) { EnterFollow(); return; }
        string text = usable ? Strings.T("walk.arrived_usable", _target.Name) : Strings.T("walk.arrived", _target.Name);
#if FULL
        if (!usable && _remoteReach) text = Strings.T("walk.arrived_remote", _target.Name);
#endif
        Finish("arrived", text);
    }

    private static void MarkDoorLeafNear(Vector3 feet)
    {
        try
        {
            var hits = Physics.OverlapSphere(feet + Vector3.up * 0.9f, 0.7f, 1 << 11, QueryTriggerInteraction.Ignore);
            if (hits == null) return;
            int marked = 0;
            foreach (var c in hits)
            {
                if (c == null) continue;
                var b = c.bounds;
                Vector3 a, z;
                if (b.size.x >= b.size.z) { a = new Vector3(b.min.x, feet.y, b.center.z); z = new Vector3(b.max.x, feet.y, b.center.z); }
                else { a = new Vector3(b.center.x, feet.y, b.min.z); z = new Vector3(b.center.x, feet.y, b.max.z); }
                int n = Mathf.Clamp(Mathf.CeilToInt((z - a).magnitude / 0.2f), 1, 12);
                for (int i = 0; i <= n; i++) { PathPlanner.MarkBlocked(Vector3.Lerp(a, z, i / (float)n), 0.2f); marked++; }
            }
            if (marked > 0) ModLog.Line("WALK-STUCK", $"skrzydło drzwi przy utknięciu: {marked} punktów do omijania");
        }
        catch (Exception ex) { ModLog.Verbose("WALK", "skrzydło drzwi: " + ex.Message); }
    }

    private static bool _following;
    private static float _followStill, _followStartAt;
    private static Vector3 _followLast;
    private static int _followLegs, _followStucks;
    private static float _followSeenAt, _followMovedAt;
    private static float _lastStuckAt = float.NegativeInfinity;
    private static Vector3 _followMovePos;
    private static int _followLastHour = 12;

    private const float FollowLostSeconds = 1.5f;

    private static bool FollowLost(Vector3 feet)
    {
        if (_target == null || _target.Kind != TargetKind.Character) return false;
        string key = _target.Key != null && _target.Key.StartsWith("char:", StringComparison.Ordinal) ? _target.Key.Substring(5) : _target.Key;
        var c = _target.Center;
        if (Flat(c, _followMovePos) > 0.3f) { _followMovePos = c; _followMovedAt = Now; }
        bool inView = false;
        try { inView = Story.CharacterSight.InView(key); } catch { }
        if (inView)
        {
            _followSeenAt = Now;
            _followLastHour = Geo.HourOf(feet, c, Look.Yaw);
            return false;
        }
        if (Now - _followSeenAt < FollowLostSeconds || Now - _followMovedAt < 0.6f) return false;
        if (_phase == Phase.Recover || (Now - _lastStuckAt < 4f && Now - _followSeenAt < 12f)) return false;
        ModLog.Line("WALK-FOLLOW", $"{_target.Name}: poza kadrem od {Now - _followSeenAt:F1} s i stoi; koniec marszu za postacią po {Now - _followStartAt:F1} s");
        string text = Strings.T("walk.follow_lost", _target.Name, Geo.HourAt(_followLastHour));
        Finish("lost", text);
        return true;
    }

    private const float MaxFollow = 180f;

    private const float FollowStillSeconds = 2f;

    private const float FollowFar = 1.9f, FollowNear = 1.5f;

    public static bool Following => _following && _phase != Phase.Idle;

    public static float LastFollowSeconds { get; private set; }

    private static bool FollowWanted()
    {
        if (_mode != "go" || _target == null || _target.Kind != TargetKind.Character) return false;
        if (!Settings.FollowMovingCharacter.Value) return false;
        try { return SceneProfiles.Current?.FollowCharacter(_target) ?? false; } catch { return false; }
    }

    private static void EnterFollow()
    {
        if (!_following)
        {
            _following = true;
            _followStartAt = Now;
            _followLegs = 0;
            _followStucks = 0;
            _startAt = Now;
            ModLog.Line("WALK-FOLLOW", $"{_target?.Name}: marsz trzyma się za postacią, dopóki idzie");
            Say(Strings.T("walk.following", _target?.Name ?? string.Empty), "walk-result", protectedResult: true);
            _followSeenAt = Now;
            _followMovedAt = Now;
            _followMovePos = _target != null ? _target.Center : Vector3.zero;
        }
        _phase = Phase.Follow;
        _phaseAt = Now;
        _followLast = _target != null ? _target.Center : Vector3.zero;
        _followStill = Now;
        ZeroMoves();
    }

    private static void TickFollow(Vector3 feet)
    {
        if (_target == null) { Finish("arrived", null); return; }
        var c = _target.Center;
        if (Flat(c, _followLast) > 0.4f) { _followLast = c; _followStill = Now; }
        if (Now - _followStill >= FollowStillSeconds || !FollowWanted())
        {
            ModLog.Line("WALK-FOLLOW", $"{_target.Name}: koniec po {Now - _followStartAt:F1} s, odcinków {_followLegs}, postać stoi {Now - _followStill:F1} s, odległość {_target.FlatDistance(feet):F2} m");
            Finish("arrived", Strings.T("walk.arrived", _target.Name));
            return;
        }
        try { if (Now - _phaseAt > 0.3f && GameplayGate.CanTurnView(out _)) Look.AimAt(AimPoint(_target, feet)); } catch { }
        if (_target.FlatDistance(feet) <= FollowFar) return;
        _followLegs++;
        var t = _target;
        var leg = new Leg
        {
            Kind = LegKind.Grid,
            Label = "za postacią",
            Goal = new PlanGoal
            {
                Label = t.Name,
                Point = t.Center,
                Radius = FollowNear,
                Accept = p => t.FlatDistance(p) <= FollowNear,
            },
        };
        Legs.Add(leg);
        _leg = Legs.Count - 2;
        NextLeg();
    }

    private static void DoTeleport(List<Vector3> corners, Leg leg)
    {
        var pm = WorldRefs.PlayerMove;
        var feet = WorldRefs.Feet ?? Vector3.zero;
        if (pm == null || corners == null || corners.Count == 0) { Abort("teleport bez trasy", Strings.T("walk.teleport_fail")); return; }

        var dest = corners[^1];
        string reason = leg.Label;
        var viaPortal = Relocations.CrossedPath(corners, out _);
        if (viaPortal != null)
        {
            var mapped = Relocations.Map(viaPortal, dest);
            ModLog.Line("TELEPORT", $"trasa przechodzi przez strefę przeniesienia {viaPortal.Name}: koniec {dest.x:F2};{dest.z:F2} -> {mapped.x:F2};{mapped.z:F2}");
            dest = mapped;
            corners = new List<Vector3> { feet, dest };
        }
        Vector3 entry = dest;
        int seg = -1;
        var zone = viaPortal != null ? null : EventZones.FirstCrossedPath(corners, out entry, out seg);
        bool cut = false;
        if (zone != null)
        {
            var a = corners[Math.Max(0, seg - 1)];
            var b = corners[Math.Min(corners.Count - 1, Math.Max(0, seg))];
            var dir = b - a; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) { dir = entry - feet; dir.y = 0f; }
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            dest = entry;
            for (float back = 0.3f; back > 0.001f; back -= 0.05f)
            {
                var p = entry + dir * back;
                if (PathPlanner.CellFree(p)) { dest = new Vector3(p.x, entry.y, p.z); break; }
            }
            cut = true;
            ModLog.Line("TELEPORT-TRIGGER", $"zatrzymanie w strefie zdarzenia {(Settings.DevWalkRun.Value ? zone : "(strefa)")} w {dest.x:F2};{dest.z:F2}");
        }

        if (EventZones.InsideLookBox(dest, PathPlanner.BodyRadius, out string box))
        {
            var back = new List<Vector3>();
            int upto = cut ? Math.Max(0, seg - 1) : corners.Count - 2;
            back.Add(dest);
            for (int i = upto; i >= 0; i--) back.Add(corners[i]);
            Vector3? safe = null;
            for (int i = 1; i < back.Count && safe == null; i++)
            {
                var a = back[i - 1]; var b = back[i];
                float len = Flat(a, b);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.1f));
                for (int k = 1; k <= n; k++)
                {
                    var p = Vector3.Lerp(a, b, (float)k / n);
                    if (EventZones.InsideLookBox(p, PathPlanner.BodyRadius, out _)) continue;
                    if (!PathPlanner.CellFree(p)) continue;
                    safe = p;
                    break;
                }
            }
            ModLog.Line("TELEPORT", $"koniec w bryle patrzenia {(Settings.DevWalkRun.Value ? box : "(bryła)")}: {(safe.HasValue ? $"przed nią w {safe.Value.x:F2};{safe.Value.z:F2}" : "brak miejsca przed nią, zostaje")}");
            if (safe.HasValue) dest = safe.Value;
        }

        if (viaPortal != null)
        {
            try { _target?.Relocate?.Invoke(p => Relocations.Map(viaPortal, p)); } catch { }
        }
        float yaw = Geo.Bearing(dest, _target != null ? _target.Center : dest + Vector3.forward);
        try
        {
            pm.moveV = 0; pm.moveH = 0;
            pm.TeleportPlayer(dest, yaw);
            ModLog.Line("TELEPORT", $"{feet.x:F2};{feet.z:F2} -> {dest.x:F2};{dest.z:F2}, cel {_target?.Name}, powód: {reason}{(cut ? ", ucięty na strefie" : "")}{(_partial ? ", trasa częściowa" : "")}");
        }
        catch (Exception ex)
        {
            ModLog.Call("PlayerMove.TeleportPlayer", ex);
            Abort("teleport: wyjątek", Strings.T("walk.teleport_fail"));
            return;
        }
        LastTeleportCut = cut;

        string name = _target?.Name ?? string.Empty;
        bool toDoor = Legs.Skip(_leg + 1).Any(l => l.Kind == LegKind.Door);
        string text;
        if (cut) text = Strings.T("walk.teleport_cut");
        else if (toDoor) text = Strings.T("walk.teleport_door", name);
        else if (_partial && _target != null) text = Strings.T("walk.teleport_partial", name, Geo.Meters(_target.FlatDistance(dest)));
        else text = Strings.T("walk.teleported", name);
        Finish("teleport", text);
    }

    private static void Fail(string text, string why)
    {
        Finish("fail:" + why, text);
    }

    private static void FailPlain(string text, string why) => Finish("fail:" + why, text);

    private static void Abort(string why, string text) => Finish("abort:" + why, text);

    private static void Finish(string result, string text)
    {
        ZeroMoves();
        float secs = Now - _startAt;
        float sps = _moveTime > 0.5f ? _steps / _moveTime : 0f;
        ModLog.Line("WALK-END", $"{_mode} {_target?.Name}: {result}, {secs:F1} s, przebyte {_walked:F1} m, kroki {_steps} ({sps:F2}/s w ruchu {_moveTime:F1} s), przesunięcia {_nudges}, nowe trasy {_replans}");
        LastResult = result.StartsWith("arrived") ? "arrived" : result;
        _phase = Phase.Idle;
        if (_following) LastFollowSeconds = Now - _followStartAt;
        _following = false;
        _target = null;
        _job = null;
#if FULL
        var after = _useAfter;
        _useAfter = null;
        if (after != null && result.StartsWith("arrived") && after.OnUse != null)
        {
            ModLog.Line("WALK", $"po dojściu Enter na celu profilu sceny: {after.Name}");
            try { after.OnUse(false); } catch (Exception ex) { ModLog.Call("Target.OnUse po dojściu", ex); }
            return;
        }
#endif
        if (!string.IsNullOrEmpty(text)) SayResult(text);
    }


    private static void SayResult(string text, string context = "walk-result")
    {
        int serial = _marchSerial;
        float at = Time.realtimeSinceStartup;
        _resultSaid = true;
        Speech.Say(text, interrupt: false, context: context, allowRepeat: true,
            valid: () => _marchSerial == serial && ReactionWatcher.LastUseAt < at);
    }

    public static void Stop(string textKey, string why)
    {
        if (_phase == Phase.Idle) return;
        ModLog.Line("WALK", $"zatrzymanie: {why}");
        Finish("stopped:" + why, textKey == null ? null : Strings.T(textKey));
    }

    public static bool StopIfMarching(string why)
    {
        if (_phase == Phase.Idle || _mode == "teleport") return false;
        Stop(null, why);
        return true;
    }

    public static string StopNote(string why) => StopIfMarching(why) ? Strings.T("walk.stopped") + " " : string.Empty;

    private static string NoPath(string name) =>
        Junctions.Active ? Strings.T("walk.no_path_plain", name) : Strings.T("walk.no_path", name);

    private static void Say(string text, string context = "walk-nav", bool protectedResult = false)
    {
        if (protectedResult) SayResult(text, context);
        else Speech.SayVerbatim(text, context);
    }

    public static void OnRoomChanged(string prev, string room)
    {
        if (_phase == Phase.Door || _phase == Phase.Settle) return;
        var profile = SceneProfiles.Current;
#if FULL
        if (profile?.MuteRoomNames ?? false) return;
#endif
        var info = profile?.Room(room);
        if (info == null) return;
        Speech.Say(WalkNav.Capital(info.Nominative) + ".", interrupt: false, context: "walk-nav");
    }

    private static void WatchDoors()
    {
        if (Now - _doorsAt < 0.5f) return;
        _doorsAt = Now;
        int h = Targets.DoorsOpenHash();
        if (h != _doorsHash) { _doorsHash = h; PathPlanner.Bump("drzwi", clearMarks: _phase == Phase.Idle); }
    }

    private static void ZeroMoves()
    {
        _driveH = _driveV = 0;
        _recoverH = _recoverV = 0;
        _driving = false;
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return;
        try { pm.moveV = 0; pm.moveH = 0; } catch { }
    }

    public static void Drive()
    {
        var pm = WorldRefs.PlayerMove;
        bool marching = _phase == Phase.Walking || _phase == Phase.Door || _phase == Phase.Fake
                        || _phase == Phase.Zone || _phase == Phase.Moving || _phase == Phase.Recover
                        || _phase == Phase.Settle || _phase == Phase.Portal;
        if (!marching || pm == null || GameplayGate.Mode != GameplayMode.Walk)
        {
            if (_drovePrev && pm != null) { try { pm.moveV = 0; pm.moveH = 0; } catch { } }
            _drovePrev = false;
            _driving = false;
            return;
        }

        var feet = WorldRefs.Feet ?? Vector3.zero;
        ComputeDrive(pm, feet);

        try
        {
            if (_levelFrames > 0)
            {
                if (GameplayGate.CanTurnView(out _)) pm.rotY = Mathf.Lerp(pm.rotY, 0f, 1f / _levelFrames);
                _levelFrames--;
                if (_levelFrames == 0) ModLog.Line("WALK-PITCH", $"wzrok wypoziomowany, rotY {pm.rotY:F0}");
            }
            if (_setYaw) pm.rotX = Geo.Norm360(_driveYaw);
            pm.moveV = _driveV;
            pm.moveH = _driveH;
            if (_driveV != 0 || _driveH != 0)
            {
                _moveTime += Time.deltaTime;
                float head = pm.animationHeadWalkTime;
                if (head < _headPrev - 0.0001f) _steps++;
                if (head == 0f) { pm.animationHeadWalkTime = 0.001f; head = 0.001f; }
                _headPrev = head;
            }
            GameRefs.ResetAfk();
        }
        catch (Exception ex) { ModLog.Verbose("WALK", "drive: " + ex.Message); }
        _drovePrev = true;
        _driving = _driveV != 0 || _driveH != 0;
    }

    private static void ComputeDrive(PlayerMove pm, Vector3 feet)
    {
        _driveH = 0; _driveV = 0; _setYaw = false;
        if (_phase == Phase.Recover)
        {
            _driveH = _recoverH;
            _driveV = _recoverV;
            return;
        }

        Vector3 aim;
        bool wallTest = true;
        int wallMask;
        try { wallMask = pm.castMove.value; } catch { wallMask = PathPlanner.ObstacleMask; }
        switch (_phase)
        {
            case Phase.Walking:
                aim = LookAheadPoint(feet);
                break;
            case Phase.Settle:
                aim = _settlePoint;
                wallMask &= ~(1 << 11);
                break;
            case Phase.Door:
            {
                var def = Legs[_leg].Door;
                float sign = DoorSign(def);
                float along = Vector3.Dot(new Vector3(feet.x - def.Center.x, 0f, feet.z - def.Center.z), def.Normal);
                var onAxis = new Vector3(def.Center.x, feet.y, def.Center.z) + def.Normal * along;
                aim = onAxis + def.Normal * (sign * 0.6f);
                wallTest = false;
                break;
            }
            case Phase.Fake:
                aim = _target?.ClosestPoint(feet) ?? feet;
                wallTest = false;
                break;
            case Phase.Zone:
                aim = _target?.Center ?? feet;
                wallTest = false;
                break;
            case Phase.Portal:
                aim = feet + Legs[_leg].Cross * 1.0f;
                wallTest = false;
                break;
            case Phase.Moving:
            {
                var end = _target?.Center ?? feet;
                float axisZ = _target?.Door != null ? _target.Door.Center.z : end.z;
                float dir = Mathf.Sign(end.x - feet.x);
                aim = new Vector3(feet.x + dir * 0.8f, feet.y, axisZ);
                break;
            }
            default:
                return;
        }

        float desired = Geo.Bearing(feet, aim);
        float yaw = Geo.Norm360(pm.rotX);
        float err = Mathf.Abs(Geo.Delta(yaw, desired));
        _driveYaw = desired;
        float speed = 0f;
        try { var v = pm.rb.velocity; speed = new Vector2(v.x, v.z).magnitude; } catch { }

        if (err > TurnFirst)
        {
            if (speed < 0.3f) _setYaw = true;
            return;
        }
        _setYaw = true;

        if (wallTest)
        {
            try
            {
                var dir = Quaternion.Euler(0f, desired, 0f) * Vector3.forward;
                if (Physics.Raycast(feet + Vector3.up * 0.3f, dir, 0.4f, wallMask, QueryTriggerInteraction.Ignore))
                {
                    _wallHit = true;
                    return;
                }
            }
            catch { }
        }
        _driveV = 1;
    }

    private static Vector3 LookAheadPoint(Vector3 feet)
    {
        if (_path == null || _path.Count == 0) return feet;
        if (_path.Count == 1) return _path[0];
        while (_seg < _path.Count - 1)
        {
            var a = _path[_seg - 1]; var b = _path[_seg];
            var ab = b - a; ab.y = 0f;
            float len = ab.magnitude;
            float t = len < 0.001f ? 1f : Vector3.Dot(new Vector3(feet.x - a.x, 0f, feet.z - a.z), ab / len) / len;
            if (t >= 1f || Flat(feet, b) < 0.3f) _seg++;
            else break;
        }
        _seg = Math.Clamp(_seg, 1, _path.Count - 1);
        var p0 = _path[_seg - 1]; var p1 = _path[_seg];
        var seg = p1 - p0; seg.y = 0f;
        float segLen = seg.magnitude;
        float proj = segLen < 0.001f ? 0f : Mathf.Clamp(Vector3.Dot(new Vector3(feet.x - p0.x, 0f, feet.z - p0.z), seg / segLen), 0f, segLen);
        float remain = LookAhead;
        var point = p0 + (segLen < 0.001f ? Vector3.zero : seg / segLen * proj);
        int i = _seg;
        while (true)
        {
            var next = _path[i];
            float d = Flat(point, next);
            if (d >= remain || i == _path.Count - 1)
            {
                if (d < 0.001f) return next;
                var dir = next - point; dir.y = 0f;
                return point + dir.normalized * Mathf.Min(remain, d);
            }
            remain -= d;
            point = next;
            i++;
        }
    }

    public static void FixedProbe()
    {
        if (_fixedLogged || !_driving) return;
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return;
        _fixedLogged = true;
        try
        {
            var v = pm.rb.velocity;
            ModLog.Line("WALK-FIXED", $"moveV={pm.moveV} moveH={pm.moveH} rotX={pm.rotX:F0} prędkość={new Vector2(v.x, v.z).magnitude:F2} m/s speed={pm.speed:F2}");
        }
        catch { }
    }
}

public static class EventZones
{
    private const float CacheSeconds = 0.3f;

    private static List<(Collider Col, string Name)> _zones;
    private static float _zonesAt = float.NegativeInfinity;
    private static List<(Collider Col, string Name)> _boxes;
    private static float _boxesAt = float.NegativeInfinity;

    private static List<(Collider Col, string Name)> All()
    {
        float now = Time.realtimeSinceStartup;
        if (_zones != null && now - _zonesAt < CacheSeconds && now >= _zonesAt) return _zones;
        var list = new List<(Collider, string)>();
        var profile = SceneProfiles.Current;
        try
        {
            foreach (var te in UnityEngine.Object.FindObjectsOfType<Trigger_Event>())
            {
                if (te == null || !te.enabled) continue;
                if (!SceneKind.InLocation(te.gameObject)) continue;
                if (!te.loop && te.enterTime) continue;
                var c = te.GetComponent<Collider>();
                if (c == null || !c.enabled) continue;
                bool bookkeeping = false;
                try { bookkeeping = profile != null && profile.IsBookkeepingZone(c); } catch { }
                if (bookkeeping) continue;
                list.Add((c, Settings.DevWalkRun.Value ? UiText.PathOf(te.gameObject) : "strefa"));
            }
        }
        catch { }
        _zones = list;
        _zonesAt = now;
        return list;
    }

    public static List<(Collider Col, string Name)> LookBoxes()
    {
        float now = Time.realtimeSinceStartup;
        if (_boxes != null && now - _boxesAt < CacheSeconds && now >= _boxesAt) return _boxes;
        var list = new List<(Collider, string)>();
        try
        {
            foreach (var tm in UnityEngine.Object.FindObjectsOfType<Trigger_MouseEvent>())
            {
                if (tm == null || !tm.enabled || !tm.gameObject.activeInHierarchy) continue;
                if (!SceneKind.InLocation(tm.gameObject)) continue;
                var c = tm.GetComponent<Collider>();
                if (c == null || !c.enabled) continue;
                list.Add((c, Settings.DevWalkRun.Value ? UiText.PathOf(tm.gameObject) : "bryła"));
            }
        }
        catch { }
        _boxes = list;
        _boxesAt = now;
        return list;
    }

    public static void Reset()
    {
        _zones = null;
        _boxes = null;
        _zonesAt = _boxesAt = float.NegativeInfinity;
    }

    public static string FirstCrossed(Vector3 a, Vector3 b, out Vector3 entry)
    {
        entry = b;
        var feet = WorldRefs.Feet ?? a;
        string best = null;
        float bestT = float.MaxValue;
        foreach (var (col, name) in All())
        {
            Bounds bd;
            try { bd = col.bounds; } catch { continue; }
            if (Geo.InsideXZ(bd, feet)) continue;
            float t = Geo.SegmentEntersXZ(bd, a, b);
            if (t >= 0f && t < bestT)
            {
                bestT = t;
                best = name;
                entry = a + (b - a) * t;
            }
        }
        return best;
    }

    public static string At(Vector3 p)
    {
        foreach (var (col, name) in All())
        {
#if FULL
            try { if (GameWay.TouchesZone(col, p, 0f)) return name; }
#else
            try { if (Geo.InsideXZ(col.bounds, p)) return name; }
#endif
            catch { }
        }
        return null;
    }

    public static bool InsideLookBox(Vector3 p, float margin, out string name)
    {
        name = null;
        try
        {
            foreach (var (c, n) in LookBoxes())
            {
                if (c == null || !WorldRefs.Alive(c) || !c.enabled) continue;
                var b = c.bounds;
                var ctr = b.center; var e = b.extents;
                if (ctr.y - e.y > p.y + 1.0f) continue;
                bool inside;
                if (Target.ClosestPointSupported(c))
                {
                    var q = new Vector3(p.x, Mathf.Clamp(p.y + 1.0f, ctr.y - e.y, ctr.y + e.y), p.z);
                    var cp = c.ClosestPoint(q);
                    inside = new Vector2(cp.x - q.x, cp.z - q.z).sqrMagnitude <= margin * margin + 1e-6f;
                }
                else inside = Mathf.Abs(p.x - ctr.x) <= e.x + margin && Mathf.Abs(p.z - ctr.z) <= e.z + margin;
                if (inside) { name = n; return true; }
            }
        }
        catch { }
        return false;
    }

    public static string FirstCrossedPath(List<Vector3> corners, out Vector3 entry, out int segment)
    {
        entry = corners.Count > 0 ? corners[^1] : Vector3.zero;
        segment = -1;
        for (int i = 1; i < corners.Count; i++)
        {
            string z = FirstCrossed(corners[i - 1], corners[i], out Vector3 e);
            if (z != null) { entry = e; segment = i; return z; }
        }
        return null;
    }
}
