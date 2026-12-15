using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class Interact
{
    public const float Reach = 0.95f;

    private const int WaitFrames = 15;
    private const float WaitSeconds = 0.35f;
    private static readonly (float Yaw, float Pitch)[] Offsets = { (0f, 0f), (3f, 0f), (-3f, 0f), (0f, 3f), (0f, -3f), (8f, 0f), (-8f, 0f), (0f, 8f), (0f, -8f) };
    private static Vector3 _aimCenter;

    private static Target _t;
    private static int _attempt;
    private static int _frames;
    private static float _since;

    public static bool Busy => _t != null;

    public static int Clicks { get; private set; }

    public static void Reset()
    {
        _t = null;
        LastRemotePoint = null;
        LastRemoteAt = float.NegativeInfinity;
    }

    private static void Say(string text, string context = "walk-nav") => Speech.SayVerbatim(text, context);

    public static bool SayGameHint()
    {
        string text = KeyHintWatcher.SentenceAnswer();
        if (text == null) return false;
        Say(text);
        return true;
    }

    private static Target CharacterUse(Target t, out bool said)
    {
        said = false;
        var profile = Scenes.SceneProfiles.Current;
        if (profile == null || t == null || t.Kind != TargetKind.Character) return null;
        Target use = null;
        try { use = profile.CharacterUse(t); } catch { }
        if (use != null) return use;
        bool scene = false;
        try { scene = profile.Characters.Count > 0; } catch { }
        if (!scene) return null;
        said = true;
        string text = null;
        try { text = profile.Characters.FirstOrDefault(c => Story.CharacterSight.KeyOf(c) == t.Key)?.NoTalk; } catch { }
        ModLog.Line("USE", $"{t.Name}: rozmowa teraz niemożliwa");
        Say(string.IsNullOrEmpty(text) ? Strings.T("walk.cannot_talk") : text);
        return null;
    }

    public static void Use(Target t)
    {
        if (SayGameHint()) return;
        if (t == null) { Say(Strings.T("walk.no_target")); return; }
#if FULL
        if (t.OnUse != null) { ModLog.Line("USE", $"{t.Name}: użycie przez profil sceny"); t.OnUse(false); return; }
#endif

        if (t.Kind == TargetKind.Character)
        {
            var use = CharacterUse(t, out bool said);
            if (use != null) { ModLog.Line("USE", $"{t.Name}: rozmowa ({use.Name})"); Use(use); return; }
            if (said) return;
        }

        switch (t.Kind)
        {
            case TargetKind.State:
            case TargetKind.Sign:
            case TargetKind.Character:
                Say(WalkNav.DescribeText(t));
                return;
            case TargetKind.Door:
            case TargetKind.FakeDoor:
            case TargetKind.Zone:
            case TargetKind.Moving:
                Say(Strings.T("walk.use_passage"));
                return;
            case TargetKind.Furniture:
            {
                Targets.RefreshNow();
                string moved = Furniture.MovedTo(t.Key);
                var thing = moved == null ? null : Targets.ByKey(moved);
                if (thing != null)
                {
                    WalkNav.Select(thing);
                    Use(thing);
                    return;
                }
                Say(Strings.T("walk.use_furniture"));
                return;
            }
        }

#if FULL
        if (!t.Usable && Refusal(t) is string why0) { ModLog.Line("USE", $"{t.Name}: odmowa profilu: {why0}"); Say(why0); return; }
#endif
        if (!t.Usable) { Say(Strings.T("walk.not_now")); return; }
        if (GameplayGate.Mode != GameplayMode.Walk)
        {
            Say(Strings.T("msg.hold_key", Strings.T(GameplayGate.Reason)));
            return;
        }

        var feet = WorldRefs.Feet ?? Vector3.zero;
        float d = t.FlatDistance(feet);
#if FULL
        float reach = Reach;
        try { var r = Scenes.SceneProfiles.Current?.ReachFor(t); if (r.HasValue) reach = Math.Max(Reach, r.Value); } catch { }
        if (d > reach)
#else
        if (d > Reach)
#endif
        {
            Say(Strings.T("walk.too_far", Geo.Meters(d)));
            ModLog.Line("USE", $"{t.Name}: za daleko {d:F2} m");
            return;
        }

        string stopped = Locomotion.StopNote("użycie");
        if (stopped.Length > 0) Say(stopped.Trim());
        Look.CancelAround("użycie");
        _t = t;
        _attempt = 0;
        StartAttempt();
    }

    private static void StartAttempt()
    {
        var (dy, dp) = Offsets[_attempt];
        _aimCenter = _t.Center;
        Look.AimAt(_aimCenter, dy, dp);
        _frames = 0;
        _since = Time.realtimeSinceStartup;
        ModLog.Line("USE", $"{_t.Name}: celowanie, próba {_attempt + 1} (rotX {Look.Yaw:F0}, rotY {Look.Pitch:F0})");
    }

    public static void Tick()
    {
        if (_t == null) return;
        if (GameplayGate.Mode != GameplayMode.Walk)
        {
            ModLog.Line("USE", $"{_t.Name}: przerwane, tryb {GameplayGate.Mode}");
            if (GameplayGate.Mode == GameplayMode.None) Say(Strings.T("walk.use_interrupted_plain"));
            else Say(Strings.T("walk.use_interrupted", Strings.T(GameplayGate.Reason)));
            _t = null;
            return;
        }
        if (!_t.Usable)
        {
#if FULL
            if (Refusal(_t) is string why1) { ModLog.Line("USE", $"{_t.Name}: odmowa profilu w trakcie celowania: {why1}"); Say(why1); _t = null; return; }
#endif
            Say(Strings.T("walk.not_now"));
            _t = null;
            return;
        }

        _frames++;
        var pm = WorldRefs.PlayerMove;
        if (pm == null) { _t = null; return; }

        if (IsCastOn(pm, _t))
        {
            Click(_t, remote: false);
            _t = null;
            return;
        }

        var cNow = _t.Center;
        if (Vector3.Distance(cNow, _aimCenter) > 0.01f)
        {
            _aimCenter = cNow;
            var (ty, tp) = Offsets[_attempt];
            Look.AimAt(cNow, ty, tp);
        }

        if (_frames < WaitFrames || Time.realtimeSinceStartup - _since < WaitSeconds) return;

        _attempt++;
        if (_attempt < Offsets.Length)
        {
            if (_attempt == 1) Say(Strings.T("walk.aiming"));
            StartAttempt();
            return;
        }

        Look.AimAt(_t.Center);
        Look.CastToward(_t.Center, out GameObject cast, out float castDist);
        string say = BlockSentence(_t, cast, castDist, out string why);
        ModLog.Line("USE", $"{_t.Name}: gra nie uznała celu; wzrok trafia w {(cast == null ? "nic" : UiText.PathOf(cast))} ({why})");
        Say(say);
        _t = null;
    }

    internal static string BlockSentence(Target t, GameObject cast, float castDist, out string why)
    {
        why = "brak trafienia";
        var cam = WorldRefs.CameraT;
        float tDist = 0f;
        try { if (cam != null) tDist = Vector3.Distance(cam.position, t.Center); } catch { }
        if (cast == null || (tDist > 0f && castDist > tDist - 0.05f))
        {
            if (cast != null) why = FormattableString.Invariant($"trafienie {castDist:F2} m, za celem ({tDist:F2} m): wzrok mija cel");
            return Strings.T("walk.aim_missed");
        }
        string what = null;
        try { what = Look.TargetFor(cast)?.Name; } catch { }
        if (what == null) what = Look.CharacterOwningName(cast);
        if (what == null)
        {
            string n = cast.name ?? string.Empty;
            bool wall = SightLine.IsShell(cast) || n.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0;
            what = Strings.T(wall ? "walk.wall" : "walk.obstacle");
        }
        string side = SideHint(t);
        why = FormattableString.Invariant($"trafienie {castDist:F2} m, przed celem ({tDist:F2} m): {what}{(side != null ? "; " + side : string.Empty)}");
        return Strings.T("walk.blocked_by", what) + (side != null ? " " + side : string.Empty);
    }

    private static string SideHint(Target t)
    {
        try
        {
            var cam = WorldRefs.CameraT;
            if (cam == null) return null;
            var right = cam.right; right.y = 0f;
            if (right.sqrMagnitude < 1e-4f) return null;
            right.Normalize();
            var c = t.Center;
            bool l = LineClear(cam.position - right * 0.45f, c, t), r = LineClear(cam.position + right * 0.45f, c, t);
            if (l && r) return Strings.T("walk.step_either");
            if (l) return Strings.T("walk.step_left");
            if (r) return Strings.T("walk.step_right");
        }
        catch { }
        return null;
    }

    private static bool LineClear(Vector3 from, Vector3 to, Target t)
    {
        var dir = to - from;
        float d = dir.magnitude;
        if (d < 0.05f) return true;
        var hits = Physics.RaycastAll(from, dir / d, d - 0.05f, ~0, QueryTriggerInteraction.Ignore);
        if (hits == null) return true;
        var player = WorldRefs.PlayerObject;
        foreach (var h in hits)
        {
            var col = h.collider;
            if (col == null) continue;
            try { if (player != null && col.transform.IsChildOf(player.transform)) continue; } catch { }
            try { if (t.Go != null && (col.gameObject.Pointer == t.Go.Pointer || col.transform.IsChildOf(t.Go.transform))) continue; } catch { }
            if (SightLine.IsInvisible(col)) continue;
            return false;
        }
        return true;
    }

    public static bool IsCastOn(PlayerMove pm, Target t)
    {
        try
        {
            var cast = pm.objectCastInteractive;
            if (cast == null) return false;
            var want = t.Oi?.objectInteractive ?? t.Go;
            return want != null && cast.Pointer == want.Pointer;
        }
        catch { return false; }
    }

    private static bool GameAllows(PlayerMove pm, ObjectInteractive oi, out string why)
    {
        why = null;
        try
        {
            if (!oi.active) { why = "active=0"; return false; }
            if (pm.animationRun && !oi.ignoryAnimationHand) { why = "animationRun"; return false; }
            if (pm.blockInteractive != 0) { why = "blockInteractive=" + pm.blockInteractive; return false; }
            return true;
        }
        catch (Exception ex) { why = ex.GetType().Name; return false; }
    }

    private static void Click(Target t, bool remote)
    {
        var pm = WorldRefs.PlayerMove;
        var oi = t.Oi;
        if (pm == null || oi == null) return;
        if (!GameAllows(pm, oi, out string why))
        {
            ModLog.Line(remote ? "REMOTE" : "USE", $"{t.Name}: gra nie pozwala ({why})");
            Say(Strings.T("walk.not_now"));
            return;
        }
#if FULL
        if (IsWarnedVent(oi) && !WarnedUseGuard.Allow(WarnedUseGuard.VentKey, t.Name, 4, remote ? "G" : "Enter"))
        {
            ModLog.Line(remote ? "REMOTE" : "USE", $"{t.Name}: wstrzymane, ochrona przed przypadkowym użyciem");
            return;
        }
        if (!Collectibles.AllowTake(t, remote ? "G" : "Enter")) return;
#endif
        ReactionWatcher.Before(remote ? "G" : "Enter", t);
        try
        {
            Clicks++;
            oi.Click();
            GameRefs.ResetAfk();
            ModLog.Line(remote ? "REMOTE" : "CALL", $"ObjectInteractive.Click: {t.Name}" + (Config.Settings.DevWalkRun.Value ? " | " + t.Path : string.Empty));
            Targets.MarkDirty("użycie");
        }
        catch (Exception ex)
        {
            ModLog.Call($"ObjectInteractive.Click {t.Name}", ex);
            Say(Strings.T("walk.not_now"));
        }
    }

#if FULL
    private static bool IsWarnedVent(ObjectInteractive oi)
    {
        if (!SceneKind.IsThirdLocation || oi == null) return false;
        try { return oi.gameObject.name == "Animation Vent" && oi.transform.parent != null && oi.transform.parent.name == "Quest 4 Toilet"; } catch { return false; }
    }

    public static void UseReached(Target t)
    {
        if (SayGameHint()) return;
        if (t == null) { Say(Strings.T("walk.no_target")); return; }
        if (!t.Usable) { Say(Refusal(t) ?? Strings.T("walk.not_now")); return; }
        if (GameplayGate.Mode != GameplayMode.Walk) { Say(Strings.T("msg.hold_key", Strings.T(GameplayGate.Reason))); return; }
        var pm = WorldRefs.PlayerMove;
        bool anim;
        try { anim = pm == null || pm.animationRun; } catch { anim = true; }
        if (anim) { Say(Strings.T("walk.not_now")); return; }
        string stopped = Locomotion.StopNote("użycie");
        if (stopped.Length > 0) Say(stopped.Trim());
        Look.CancelAround("użycie");
        Click(t, remote: false);
    }
#endif

    public static void Remote(Target t)
    {
        if (SayGameHint()) { ModLog.Line("REMOTE", "odmowa: gra prosi o swój klawisz"); return; }
        if (t == null) { Say(Strings.T("walk.no_target")); return; }
#if FULL
        if (t.OnRemote != null) { ModLog.Line("REMOTE", $"{t.Name}: G przez profil sceny"); t.OnRemote(); return; }
#endif
        ModLog.Line("REMOTE", $"żądanie: {t.Name} ({t.Kind})");
        var aim = t;
        if (t.Kind == TargetKind.Character)
        {
            var use = CharacterUse(t, out bool said);
            if (use != null) { ModLog.Line("REMOTE", $"{t.Name}: rozmowa ({use.Name})"); t = use; }
            else if (said) return;
        }
        if (t.Kind == TargetKind.Furniture)
        {
            Say(Strings.T("walk.use_furniture"));
            return;
        }
        if (t.Kind != TargetKind.Interactive)
        {
            Say(Strings.T("walk.remote_fail"));
            return;
        }
        var pm = WorldRefs.PlayerMove;
        bool ok = t.Usable && pm != null;
        try { ok = ok && !pm.animationRun; } catch { ok = false; }
#if FULL
        if (!t.Usable && Refusal(t) is string why2) { ModLog.Line("REMOTE", $"{t.Name}: odmowa profilu: {why2}"); Say(why2); return; }
#endif
        if (!ok) { Say(Strings.T("walk.remote_fail")); return; }
        string stopped = Locomotion.StopNote("G");
        bool face = TestFaceOverride ?? Settings.RemoteUseFacesTarget.Value;
        var feetNow = WorldRefs.Feet ?? Vector3.zero;
        if (face && !aim.Surrounds && GameplayGate.CanTurnView(out _))
        {
            Look.CancelAround("G");
            var point = Look.VisibleAimPoint(aim, feetNow, out _);
            if (Look.AimAt(point))
            {
                ModLog.Line("REMOTE", $"wzrok na cel: {aim.Name}, rotX {Look.Yaw:F0}, rotY {Look.Pitch:F0}");
                Look.StartRefine(aim, point, blockedSaid: true);
            }
        }
        else if (TestFaceOverride.HasValue) ModLog.Line("REMOTE", $"bez zwrotu wzroku (wariant testu): {aim.Name}");
        try { LastRemotePoint = aim.ClosestPoint(feetNow); LastRemoteAt = Time.realtimeSinceStartup; } catch { }
        Say(stopped + Strings.T("walk.remote", t.Name));
        Click(t, remote: true);
    }

#if FULL
    private static string Refusal(Target t)
    {
        try { var s = Scenes.SceneProfiles.Current?.UseRefusal(t); return string.IsNullOrWhiteSpace(s) ? null : s; } catch { return null; }
    }
#endif

    internal static bool? TestFaceOverride;

    public static Vector3? LastRemotePoint { get; private set; }
    public static float LastRemoteAt { get; private set; } = float.NegativeInfinity;
}
