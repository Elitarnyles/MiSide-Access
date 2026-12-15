using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class Look
{
    private static bool _around;
    private static int _aroundStep;
    private static int _aroundWait;
    private static float _aroundYaw0, _aroundPitch0;
    private static readonly List<string> AroundSeen = new();
    private static readonly HashSet<IntPtr> AroundSeenPtr = new();

    private static readonly float[] AroundPitches = { 20f, 0f, -30f };
    private const int AroundWaitFrames = 6;

    public static void Reset()
    {
        _around = false;
        _refineT = null;
        _refinePts = null;
        AroundSeen.Clear();
        AroundSeenPtr.Clear();
    }

    public static float Yaw
    {
        get
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null) return 0f;
            try { return Geo.Norm360(pm.rotX); } catch { return 0f; }
        }
    }

    public static float Pitch
    {
        get
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null) return 0f;
            try { return pm.rotY; } catch { return 0f; }
        }
    }

    public static bool Set(float yaw, float pitch, bool force = false)
    {
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return false;
        if (!force && !GameplayGate.CanTurnView(out _)) return false;
        try
        {
            float lo = pm.clampRotYMin, hi = pm.clampRotYMax;
            if (hi <= lo) { lo = -85f; hi = 89f; }
            pm.rotX = Geo.Norm360(yaw);
            pm.rotY = Mathf.Clamp(pitch, lo, hi);
            GameRefs.ResetAfk();
            return true;
        }
        catch (Exception ex)
        {
            ModLog.Verbose("LOOK", ex.Message);
            return false;
        }
    }

    public static (float Yaw, float Pitch) Toward(Vector3 point)
    {
        var eyes = WorldRefs.Eyes ?? Vector3.zero;
        var d = point - eyes;
        float flat = new Vector2(d.x, d.z).magnitude;
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(d.y, Mathf.Max(flat, 0.01f)) * Mathf.Rad2Deg;
        return (Geo.Norm360(yaw), pitch);
    }

    public static Vector3 AimPointFor(Target t, Vector3 feet)
    {
        if (t.Kind == TargetKind.Character && t.Col != null && WorldRefs.Alive(t.Col))
        {
            try
            {
                var b = t.Col.bounds;
                var c = b.center;
                float bottom = c.y - b.extents.y;
                float h = Mathf.Min(1.2f, b.extents.y * 2f * 0.7f);
                return new Vector3(c.x, bottom + h, c.z);
            }
            catch { }
        }
        if (t.Kind == TargetKind.Interactive || t.Kind == TargetKind.State || t.Kind == TargetKind.Sign || t.Kind == TargetKind.Character
            || t.Kind == TargetKind.Furniture)
            return t.Center;
        var p = t.ClosestPoint(feet);
        var eyes = WorldRefs.Eyes ?? feet + Vector3.up * 1.6f;
        p.y = eyes.y;
        return p;
    }

    public static bool AimAt(Vector3 point, float yawOffset = 0f, float pitchOffset = 0f)
    {
        var (yaw, pitch) = Toward(point);
        return Set(yaw + yawOffset, pitch + pitchOffset);
    }

    public static void TurnBy(float degrees)
    {
        if (!GameplayGate.CanTurnView(out string why))
        {
            Speech.SayVerbatim(Strings.T(why == "gate.look" || why == "gate.view_held" ? "walk.view_held" : "msg.hold_key", Strings.T(why)), "walk-nav");
            return;
        }
        string stopped = Locomotion.StopNote("obrót");
        CancelAround("obrót");
        CancelRefine("obrót");
        float yaw = Yaw + degrees;
        Set(yaw, 0f);
        ModLog.Line("TURN", $"{degrees:+0;-0} -> rotX {Geo.Norm360(yaw):F0}");
#if FULL
        MiSideAccess.Input.GameAxisBridge.NoteTurn();
#endif
        string text = Strings.T("walk.turned");
        if (Settings.SpeakAheadAfterTurn.Value) text = AheadText(Geo.Norm360(yaw));
        Speech.SayVerbatim(stopped + text, "walk-nav");
    }

    public static void FaceTarget(Target t)
    {
        if (t == null) { Speech.SayVerbatim(Strings.T("walk.no_target"), "walk-nav"); return; }
        if (!GameplayGate.CanTurnView(out string why))
        {
            Speech.SayVerbatim(Strings.T("walk.view_held"), "walk-nav");
            return;
        }
        if (t.Surrounds) { Speech.SayVerbatim(Strings.T("walk.around_here", t.Name), "walk-nav"); return; }
        string stopped = Locomotion.StopNote("zwrot");
        CancelAround("zwrot");
        var feet = WorldRefs.Feet ?? Vector3.zero;
        var aim = VisibleAimPoint(t, feet, out string occluder);
        AimAt(aim);
        ModLog.Line("FACE", $"{t.Name}: rotX {Yaw:F0}, rotY {Pitch:F0}{(occluder != null ? ", zasłania: " + occluder : string.Empty)}");
        Speech.SayVerbatim(stopped + (occluder != null ? Strings.T("walk.face_blocked", t.Name, occluder) : Strings.T("walk.face_target", t.Name)), "walk-nav");
        StartRefine(t, aim, occluder != null);
    }

    private static Target _refineT;
    private static List<Vector3> _refinePts;
    private static int _refineIdx;
    private static int _refineWait;
    private static bool _refineSaid;

    private const int RefineFrames = 12;

    public static void StartRefine(Target t, Vector3 aimed, bool blockedSaid)
    {
        CancelRefine(null);
        if (t == null || t.Kind == TargetKind.Character) return;
        var eyes = WorldRefs.Eyes;
        var box = BoundsOf(t);
        if (!eyes.HasValue || !box.HasValue) return;
        _refineT = t;
        _refinePts = CandidatePoints(box.Value, eyes.Value, aimed);
        _refineIdx = -1;
        _refineWait = RefineFrames;
        _refineSaid = blockedSaid;
    }

    public static void CancelRefine(string why)
    {
        if (_refineT == null) return;
        if (why != null) ModLog.Line("FACE-REFINE", $"{_refineT.Name}: przerwane ({why})");
        _refineT = null;
        _refinePts = null;
    }

    private static List<Vector3> CandidatePoints(Box3 b, Vector3 eyes, Vector3 aimed)
    {
        var c = b.Center;
        var s = b.Size * 0.5f * 0.8f;
        var list = new List<Vector3>
        {
            c + new Vector3(s.x, 0f, 0f), c - new Vector3(s.x, 0f, 0f),
            c + new Vector3(0f, 0f, s.z), c - new Vector3(0f, 0f, s.z),
            c + new Vector3(0f, s.y, 0f),
            c + new Vector3(s.x, s.y, s.z), c + new Vector3(-s.x, s.y, s.z),
            c + new Vector3(s.x, s.y, -s.z), c + new Vector3(-s.x, s.y, -s.z),
            c + new Vector3(s.x * 0.5f, s.y, 0f), c - new Vector3(s.x * 0.5f, -s.y, 0f),
            c + new Vector3(0f, s.y, s.z * 0.5f), c + new Vector3(0f, s.y, -s.z * 0.5f),
        };
        var d0 = aimed - eyes;
        return list.Where(q => (q - aimed).sqrMagnitude > 0.0025f).OrderBy(q => Vector3.Angle(d0, q - eyes)).ToList();
    }

    private static string CharacterInCenter()
    {
        GameObject g = null;
        try { g = WorldRefs.PlayerMove?.objectCast; } catch { }
        try
        {
            var pm = WorldRefs.PlayerMove;
            var cam = WorldRefs.CameraT;
            if (g != null && pm != null && cam != null && _refineT != null
                && pm.hit.distance > Vector3.Distance(cam.position, _refineT.Center) - 0.1f) g = null;
        }
        catch { }
        if (g != null)
        {
            var ct = TargetFor(g);
            if (ct != null && ct.Kind == TargetKind.Character) return ct.Name;
            string own = CharacterOwning(g);
            if (own != null) return own;
        }
        if (OwnCast(out GameObject cast, out float castDist) && cast != null)
        {
            try
            {
                var cam = WorldRefs.CameraT;
                if (_refineT != null && cam != null && castDist > Vector3.Distance(cam.position, _refineT.Center) - 0.1f) return null;
            }
            catch { }
            var ct = TargetFor(cast);
            if (ct != null && ct.Kind == TargetKind.Character) return ct.Name;
            return CharacterOwning(cast);
        }
        return null;
    }

    private static void RefineStep()
    {
        if (_refineT == null) return;
        if (Locomotion.Active || _around) { CancelRefine("marsz albo rozglądanie"); return; }
        if (!GameplayGate.CanTurnView(out _)) { CancelRefine("gra trzyma wzrok"); return; }
        if (--_refineWait > 0) return;
        string who = CharacterInCenter();
        if (who == null)
        {
            if (_refineIdx >= 0) ModLog.Line("FACE-REFINE", $"{_refineT.Name}: wzrok mija postać po {_refineIdx + 1} poprawkach, rotX {Yaw:F0}, rotY {Pitch:F0}");
            _refineT = null;
            return;
        }
        _refineIdx++;
        if (_refinePts == null || _refineIdx >= _refinePts.Count)
        {
            ModLog.Line("FACE-REFINE", $"{_refineT.Name}: każdy punkt zasłania {who}");
            if (!_refineSaid) Speech.Say(Strings.T("walk.blocked_by", who), interrupt: false, context: "walk-nav", allowRepeat: true);
            _refineT = null;
            return;
        }
        var q = _refinePts[_refineIdx];
        AimAt(q);
        ModLog.Line("FACE-REFINE", $"{_refineT.Name}: promień trafia w {who}; wzrok na {q.x:F2};{q.y:F2};{q.z:F2} ({_refineIdx + 1} z {_refinePts.Count})");
        _refineWait = RefineFrames;
    }

    public static Vector3 VisibleAimPoint(Target t, Vector3 feet, out string occluder)
    {
        occluder = null;
        var p0 = AimPointFor(t, feet);
        if (t == null || t.Kind == TargetKind.Character) return p0;
        var eyes = WorldRefs.Eyes;
        if (!eyes.HasValue) return p0;
        string who = CharacterBlocking(eyes.Value, p0);
        if (who == null) return p0;

        var box = BoundsOf(t);
        if (box.HasValue)
        {
            var b = box.Value;
            var c = b.Center;
            var s = b.Size * 0.5f * 0.8f;
            var candidates = new List<Vector3>
            {
                c + new Vector3(s.x, 0f, 0f), c - new Vector3(s.x, 0f, 0f),
                c + new Vector3(0f, 0f, s.z), c - new Vector3(0f, 0f, s.z),
                c + new Vector3(0f, s.y, 0f),
                c + new Vector3(s.x, s.y, s.z), c + new Vector3(-s.x, s.y, s.z),
                c + new Vector3(s.x, s.y, -s.z), c + new Vector3(-s.x, s.y, -s.z),
            };
            var d0 = p0 - eyes.Value;
            foreach (var q in candidates.OrderBy(q => Vector3.Angle(d0, q - eyes.Value)))
            {
                if (CharacterBlocking(eyes.Value, q) != null) continue;
                ModLog.Line("FACE-AROUND", $"{t.Name}: środek zasłania {who}; wzrok na widoczny brzeg {q.x:F2};{q.y:F2};{q.z:F2}");
                return q;
            }
        }
        ModLog.Line("FACE-AROUND", $"{t.Name}: cały cel za postacią {who}");
        occluder = who;
        return p0;
    }

    private static Box3? BoundsOf(Target t)
    {
        try
        {
            if (t.Box.HasValue) return t.Box;
            if (t.Col != null && WorldRefs.Alive(t.Col)) return Geo.BoxOf(t.Col.bounds);
            if (t.Go != null && WorldRefs.Alive(t.Go))
            {
                Box3? box = null;
                foreach (var r in t.Go.GetComponentsInChildren<Renderer>(false))
                {
                    if (r == null || !r.enabled) continue;
                    var b = Geo.BoxOf(r.bounds);
                    var sz = b.Size;
                    if (sz.x > 3f || sz.z > 3f || sz.y > 3f) continue;
                    box = box.HasValue ? box.Value.Union(b) : b;
                }
                return box;
            }
        }
        catch { }
        return null;
    }

    public static string CharacterBlocking(Vector3 eyes, Vector3 point)
    {
        try
        {
            var dir = point - eyes;
            float dist = dir.magnitude;
            if (dist < 0.1f) return null;
            var hits = Physics.RaycastAll(eyes, dir / dist, dist - 0.1f, 1 << 8, QueryTriggerInteraction.Collide);
            if (hits == null) return null;
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                var ct = TargetFor(col.gameObject);
                if (ct != null && ct.Kind == TargetKind.Character) return ct.Name;
                string name = CharacterOwning(col.gameObject);
                if (name != null) return name;
            }
        }
        catch { }
        return null;
    }

    internal static string CharacterOwningName(GameObject go) => go == null ? null : CharacterOwning(go);

    private static string CharacterOwning(GameObject go)
    {
        var profile = SceneProfiles.Current;
        if (profile == null || go == null) return null;
        try
        {
            foreach (var d in profile.Characters)
            {
                GameObject body = null;
                try { body = d.Body?.Invoke(); } catch { }
                if (body == null) continue;
                if (go.Pointer == body.Pointer || go.transform.IsChildOf(body.transform)) return d.Name;
                var parent = body.transform.parent;
                if (parent != null && go.transform.IsChildOf(parent)) return d.Name;
            }
        }
        catch { }
        return null;
    }

    public static string AheadText(float yaw)
    {
        var feet = WorldRefs.Feet ?? Vector3.zero;
        Target best = null;
        float bestD = float.MaxValue;
        foreach (var t in Targets.All)
        {
            if (t.Surrounds) continue;
            var p = t.ClosestPoint(feet);
            float d = new Vector2(p.x - feet.x, p.z - feet.z).magnitude;
            float rel = Mathf.Abs(Geo.Delta(yaw, Geo.Bearing(feet, d < 0.05f ? t.Center : p)));
            if (rel <= 15f && d < bestD) { best = t; bestD = d; }
        }

        float wall = WallDistance(yaw, out GameObject hitGo);
        if (best != null && (wall < 0f || bestD <= wall + 0.3f))
            return Strings.T("walk.facing", best.Name + ", " + Geo.Meters(bestD));
        if (wall >= 0f)
        {
            var ht = TargetFor(hitGo);
            if (ht != null && !ht.Surrounds) return Strings.T("walk.facing", ht.Name + ", " + Geo.Meters(wall));
            string surface = SurfaceName(hitGo);
            if (surface != null) return Strings.T("walk.facing_named", surface, Geo.Meters(wall));
#if FULL
            string thing = ProfileThingName(hitGo);
            if (thing != null) return Strings.T("walk.facing", thing + ", " + Geo.Meters(wall));
#endif
            if (Settings.DevWalkRun.Value && hitGo != null)
                ModLog.Line("AHEAD-UNNAMED", $"{UI.UiText.PathOf(hitGo)} {wall:F2} m");
            return Strings.T("walk.facing_wall", Geo.Meters(wall));
        }
        return Strings.T("walk.facing_open");
    }

#if FULL
    internal static string ProfileThingName(GameObject go)
    {
        var prof = Scenes.SceneProfiles.Current;
        if (prof == null || go == null) return null;
        try
        {
            var tr = go.transform;
            for (int i = 0; i < 4 && tr != null; i++, tr = tr.parent)
            {
                string p = UI.UiText.PathOf(tr.gameObject);
                string n = prof.InteractiveName(p, p);
                if (!string.IsNullOrEmpty(n)) return n;
            }
        }
        catch { }
        return null;
    }
#endif

    public static string SurfaceName(GameObject go, bool accusative = false)
    {
        if (go == null) return null;
        try
        {
            if (Game.SceneKind.BuildIndex >= Game.SceneKind.SeventhLocationIndex && SightLine.IsInvisible(go))
                return go == _lastHitGo && _lastHitDrop ? Strings.T(accusative ? "walk.surface_edge_acc" : "walk.surface_edge") : null;
            string n = go.name ?? string.Empty;
            if (n.StartsWith("Wall", StringComparison.Ordinal) && !n.StartsWith("WallClocks", StringComparison.Ordinal))
                return Strings.T(accusative ? "walk.surface_wall_acc" : "walk.surface_wall");
            if (n.StartsWith("Floor", StringComparison.Ordinal) && !n.StartsWith("FloorLamp", StringComparison.Ordinal))
                return Strings.T(accusative ? "walk.surface_floor_acc" : "walk.surface_floor");
        }
        catch { }
        return null;
    }

    public static float WallDistance(float yaw) => WallDistance(yaw, out _);

    public static float WallDistance(float yaw, out GameObject hitGo)
    {
        hitGo = null;
        try
        {
            var feet = WorldRefs.Feet ?? Vector3.zero;
            var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var origin = feet + Vector3.up * 1.2f;
            var hits = Physics.RaycastAll(origin, dir, 8f, Sight.Mask, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return -1f;
            var sorted = new List<RaycastHit>();
            for (int i = 0; i < hits.Length; i++) sorted.Add(hits[i]);
            sorted.Sort((a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in sorted)
            {
                GameObject g = null;
                try { g = hit.collider != null ? hit.collider.gameObject : null; } catch { }
                if (g == null) continue;
                if (InvisibleFlat(g, hit.point, dir, feet.y, out bool drop)) continue;
                hitGo = g;
                NoteHit(g, drop);
                return hit.distance;
            }
        }
        catch { }
        return -1f;
    }

    private static GameObject _lastHitGo;
    private static bool _lastHitDrop;

    private static void NoteHit(GameObject g, bool drop) { _lastHitGo = g; _lastHitDrop = drop; }

    private static bool InvisibleFlat(GameObject g, Vector3 point, Vector3 dir, float feetY, out bool drop)
    {
        drop = false;
        try
        {
            if (Game.SceneKind.BuildIndex < Game.SceneKind.SeventhLocationIndex || !SightLine.IsInvisible(g)) return false;
            var flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude < 1e-4f) return false;
            flat.Normalize();
            var from = new Vector3(point.x, feetY + 0.5f, point.z) + flat * 0.35f;
            drop = !Physics.Raycast(from, Vector3.down, out RaycastHit h, 3f, PathPlanner.FloorMask, QueryTriggerInteraction.Ignore) || h.point.y < feetY - 0.5f;
            return !drop;
        }
        catch { return false; }
    }

    public static void StartLookAround()
    {
        if (!GameplayGate.CanTurnView(out _))
        {
            Speech.SayVerbatim(Strings.T("walk.view_held"), "walk-nav");
            return;
        }
        string stopped = Locomotion.StopNote("rozglądanie");
        CancelRefine("rozglądanie");
        _around = true;
        _aroundStep = 0;
        _aroundWait = 0;
        _aroundYaw0 = Yaw;
        _aroundPitch0 = Pitch;
        AroundSeen.Clear();
        AroundSeenPtr.Clear();
        Speech.SayVerbatim(stopped + Strings.T("walk.look_around"), "walk-nav");
        ModLog.Line("LOOK-AROUND", "start");
    }

    public static bool LookingAround => _around;

    public static void CancelAround(string why)
    {
        if (!_around) return;
        _around = false;
        ModLog.Line("LOOK-AROUND", "przerwane: " + why);
    }

    public static void Tick()
    {
        RefineStep();
        if (!_around) return;
        if (GameplayGate.Mode != GameplayMode.Walk && !GameplayGate.LookOnly)
        {
            _around = false;
            ModLog.Line("LOOK-AROUND", "przerwane zmianą trybu");
            return;
        }

        if (_aroundWait > 0)
        {
            _aroundWait--;
            if (_aroundWait == 0) Collect();
            return;
        }

        int total = 8 * AroundPitches.Length;
        if (_aroundStep >= total)
        {
            _around = false;
            Set(_aroundYaw0, _aroundPitch0);
            string text = AroundSeen.Count == 0
                ? Strings.T("walk.look_around_none")
                : Strings.T("walk.look_around_result", string.Join(", ", AroundSeen));
            ModLog.Line("LOOK-AROUND", text);
            Speech.Say(text, interrupt: false, context: "walk-nav", allowRepeat: true);
            return;
        }

        int dirIndex = _aroundStep / AroundPitches.Length;
        float pitch = AroundPitches[_aroundStep % AroundPitches.Length];
        Set(_aroundYaw0 + dirIndex * 45f, pitch);
        _aroundStep++;
        _aroundWait = AroundWaitFrames;
    }

    private static void Collect()
    {
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return;
        var feet = WorldRefs.Feet ?? Vector3.zero;

        foreach (var name in Story.CharacterSight.InViewNow(0.6f))
        {
            var ct = Targets.All.FirstOrDefault(x => x.Kind == TargetKind.Character && x.Name == name);
            if (ct == null) continue;
            int ch = Geo.HourOf(feet, ct.Center, _aroundYaw0);
            if (!AroundSeen.Any(s => s.StartsWith(name + ",", StringComparison.Ordinal))) AroundSeen.Add(name + ", " + Geo.HourAt(ch));
        }

        try
        {
            var cam = WorldRefs.CameraT;
            if (cam != null && Game.SceneKind.BuildIndex >= Game.SceneKind.SixthLocationIndex)
                foreach (var t0 in Targets.All)
                {
                    if (t0.Kind != TargetKind.Interactive || t0.Surrounds) continue;
                    var c = t0.Center;
                    var d = c - cam.position;
                    if (d.magnitude > 10f || Vector3.Angle(cam.forward, d) > 22f) continue;
                    if (!Sight.Clear(cam.position, c, t0.Go)) continue;
                    if (AroundSeen.Any(s => s.StartsWith(t0.Name + ",", StringComparison.Ordinal))) continue;
                    AroundSeen.Add(t0.Name + ", " + Geo.HourAt(Geo.HourOf(feet, c, _aroundYaw0)));
                }
        }
        catch { }

        OwnCast(out GameObject cast, out _);
        if (cast == null) return;
        var t = TargetFor(cast);
        if (t == null || t.Kind == TargetKind.Furniture) return;
        if (!AroundSeenPtr.Add(cast.Pointer)) return;
        var p = t.ClosestPoint(feet);
        if (new Vector2(p.x - feet.x, p.z - feet.z).sqrMagnitude < 0.0025f) p = t.Center;
        int hour = Geo.HourOf(feet, p, _aroundYaw0);
        string entry = t.Name + ", " + Geo.HourAt(hour);
        if (!AroundSeen.Any(s => s.StartsWith(t.Name + ",", StringComparison.Ordinal))) AroundSeen.Add(entry);
    }

    public const int OwnMask = (1 << 0) | (1 << 8) | (1 << 11);

    public static bool OwnCast(out GameObject go, out float distance)
    {
        go = null;
        distance = 0f;
        var cam = WorldRefs.CameraT;
        if (cam == null) return false;
        return CastAlong(cam.forward, out go, out distance);
    }

    public static bool CastToward(Vector3 point, out GameObject go, out float distance)
    {
        go = null;
        distance = 0f;
        var cam = WorldRefs.CameraT;
        if (cam == null) return false;
        var dir = point - cam.position;
        if (dir.sqrMagnitude < 1e-6f) return false;
        return CastAlong(dir.normalized, out go, out distance);
    }

    private static bool CastAlong(Vector3 dir, out GameObject go, out float distance)
    {
        go = null;
        distance = 0f;
        try
        {
            var cam = WorldRefs.CameraT;
            if (cam == null) return false;
            var hits = Physics.RaycastAll(cam.position, dir, 50f, OwnMask, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0) return false;
            var sorted = new List<RaycastHit>();
            for (int i = 0; i < hits.Length; i++) sorted.Add(hits[i]);
            sorted.Sort((a, b) => a.distance.CompareTo(b.distance));
            var player = WorldRefs.PlayerObject;
            foreach (var hit in sorted)
            {
                var col = hit.collider;
                if (col == null) continue;
                var g = col.gameObject;
                if (player != null && (g.Pointer == player.Pointer || g.transform.IsChildOf(player.transform))) continue;
                if (col.isTrigger)
                {
                    var t = TargetFor(g);
                    if (t == null || t.Kind == TargetKind.Furniture) continue;
                }
                var feetY = (WorldRefs.Feet ?? cam.position).y;
                if (InvisibleFlat(g, hit.point, dir, feetY, out bool drop)) continue;
                NoteHit(g, drop);
                go = g;
                distance = hit.distance;
                return true;
            }
            return false;
        }
        catch { return false; }
    }

    public static Target TargetFor(GameObject go, Vector3? point = null)
    {
        if (go == null) return null;
        Target furniture = null;
        float furnitureD = float.MaxValue;
        foreach (var t in Targets.All)
        {
            try
            {
                if (t.Kind == TargetKind.Furniture)
                {
                    if (!Furniture.Owns(t, go)) continue;
                    float d = point.HasValue && t.Box.HasValue ? DistanceToBox(t.Box.Value, point.Value) : 0f;
                    if (furniture == null || d < furnitureD) { furniture = t; furnitureD = d; }
                    continue;
                }
                if (t.Go == null) continue;
                if (t.Go.Pointer == go.Pointer) return t;
                if (go.transform.IsChildOf(t.Go.transform)) return t;
                if (t.Col != null && t.Col.gameObject.Pointer == go.Pointer) return t;
            }
            catch { }
        }
        return furniture;
    }

    private static float DistanceToBox(Box3 b, Vector3 p) => Vector3.Distance(b.Clamp(p), p);

    public static Vector3? GazePoint(float distance)
    {
        try
        {
            var cam = WorldRefs.CameraT;
            if (cam == null || distance <= 0f) return null;
            return cam.position + cam.forward * distance;
        }
        catch { return null; }
    }
}
