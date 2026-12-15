using System;
using System.Collections.Generic;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class LookBoxGuard
{
    private const float Period = 0.25f;
    private const float InsideDelay = 0.6f;
    private const float CacheSeconds = 1f;
    private const float MaxMove = 1.5f;

    private static float _tickAt = float.NegativeInfinity;
    private static float _cacheAt = float.NegativeInfinity;
    private static readonly List<Collider> Boxes = new();
    private static float _insideSince = float.NegativeInfinity;
    private static float _quietUntil = float.NegativeInfinity;

    public static int Moves { get; private set; }

    public static void Reset()
    {
        Boxes.Clear();
        _cacheAt = float.NegativeInfinity;
        _insideSince = float.NegativeInfinity;
        _quietUntil = float.NegativeInfinity;
        Moves = 0;
    }

    public static void Tick()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _tickAt < Period) return;
        _tickAt = now;
        if (!Settings.AllowNudges.Value || GameplayGate.Mode != GameplayMode.Walk || Locomotion.Active)
        {
            _insideSince = float.NegativeInfinity;
            return;
        }
        var feet = WorldRefs.Feet;
        var cam = WorldRefs.CameraT;
        if (feet == null || cam == null) { _insideSince = float.NegativeInfinity; return; }
        if (now - _cacheAt > CacheSeconds) Refresh(now);
        var box = InsideAny(feet.Value, cam.position);
        if (box == null) { _insideSince = float.NegativeInfinity; return; }
        if (float.IsNegativeInfinity(_insideSince)) { _insideSince = now; return; }
        if (now - _insideSince < InsideDelay || now < _quietUntil) return;
        _insideSince = float.NegativeInfinity;
        MoveOut(feet.Value, box, now);
    }

    private static void Refresh(float now)
    {
        _cacheAt = now;
        Boxes.Clear();
        try
        {
            foreach (var (c, _) in EventZones.LookBoxes())
            {
                try { if (c != null && !c.isTrigger) Boxes.Add(c); } catch { }
            }
        }
        catch (Exception ex) { ModLog.Verbose("LOOKBOX", "przegląd: " + ex.Message); }
    }

    private static bool Live(Collider c)
    {
        try { return c != null && c.enabled && c.gameObject.activeInHierarchy; }
        catch { return false; }
    }

    private static bool Contains(Collider c, Vector3 p, float margin)
    {
        try
        {
            var q = c.ClosestPoint(p);
            return (q - p).sqrMagnitude <= margin * margin + 1e-6f;
        }
        catch { return false; }
    }

    private static Collider InsideAny(Vector3 feet, Vector3 eye)
    {
        foreach (var c in Boxes)
        {
            if (!Live(c)) continue;
            if (Contains(c, eye, 0f) || Contains(c, feet + Vector3.up * 0.9f, 0f)) return c;
        }
        return null;
    }

    private static bool ClearOfBoxes(Vector3 p)
    {
        float r = PathPlanner.BodyRadius + 0.05f;
        foreach (var c in Boxes)
        {
            if (!Live(c)) continue;
            if (Contains(c, p + Vector3.up * 0.5f, r) || Contains(c, p + Vector3.up * 1.0f, r) || Contains(c, p + Vector3.up * 1.6f, r))
                return false;
        }
        return true;
    }

    private static bool ClearOfCharacters(Vector3 p)
    {
        var profile = SceneProfiles.Current;
        if (profile == null) return true;
        foreach (var d in profile.Characters)
        {
            try
            {
                if (!d.Present()) continue;
                var f = d.Feet();
                if (f == null) continue;
                if (new Vector2(f.Value.x - p.x, f.Value.z - p.z).magnitude < 0.6f) return false;
            }
            catch { }
        }
        return true;
    }

    internal static string DryFrom(Vector3 feet)
    {
        EventZones.Reset();
        Refresh(Time.realtimeSinceStartup);
        var box = InsideAny(feet, feet + Vector3.up * 1.6f);
        if (box == null) return null;
        var dest = FindExit(feet, box, Time.realtimeSinceStartup, out float yaw, out string why);
        if (!dest.HasValue) return "brak miejsca";
        float moved = new Vector2(dest.Value.x - feet.x, dest.Value.z - feet.z).magnitude;
        return $"{feet.x:F2};{feet.z:F2} -> {dest.Value.x:F2};{dest.Value.z:F2}, {moved:F2} m, kierunek {yaw:F0} ({why})";
    }

    private static void MoveOut(Vector3 feet, Collider box, float now)
    {
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return;
        string name = Settings.DevWalkRun.Value ? UiText.PathOf(box.gameObject) : "bryła";
        var dest = FindExit(feet, box, now, out float yaw, out string why);
        if (!dest.HasValue)
        {
            _quietUntil = now + 10f;
            ModLog.Line("LOOKBOX-STUCK", $"{name}: brak wolnego miejsca do {MaxMove:F1} m od {feet.x:F2};{feet.z:F2}");
            return;
        }
        try
        {
            pm.moveV = 0; pm.moveH = 0;
            pm.TeleportPlayer(dest.Value, pm.rotX);
            Moves++;
            float moved = new Vector2(dest.Value.x - feet.x, dest.Value.z - feet.z).magnitude;
            ModLog.Line("LOOKBOX-OUT", $"{name}: {feet.x:F2};{feet.z:F2} -> {dest.Value.x:F2};{dest.Value.z:F2}, {moved:F2} m, kierunek {yaw:F0} ({why}), rotX {Look.Yaw:F0}");
            Speech.Say(Strings.T("walk.lookbox_out", Strings.Meters(moved)), interrupt: false, context: "walk-result", allowRepeat: true);
            PathPlanner.Bump("wyjście z bryły");
        }
        catch (Exception ex) { ModLog.Verbose("LOOKBOX", "przesunięcie: " + ex.Message); }
    }

    private static Vector3? FindExit(Vector3 feet, Collider box, float now, out float yawOut, out string why)
    {
        yawOut = 0f;
        var profile = SceneProfiles.Current;
        string room = profile?.RoomOf(feet);
        Vector3 away;
        why = "od środka";
        try { away = feet - box.bounds.center; } catch { away = Vector3.forward; }
        var used = Interact.LastRemotePoint;
        if (used.HasValue && now - Interact.LastRemoteAt < 8f)
        {
            var toUsed = used.Value - feet;
            toUsed.y = 0f;
            if (toUsed.sqrMagnitude > 0.04f) { away = toUsed; why = "ku rzeczy użytej z daleka"; }
        }
        away.y = 0f;
        float awayYaw = away.sqrMagnitude < 1e-4f ? 0f : Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
        for (float d = 0.3f; d <= MaxMove + 0.01f; d += 0.1f)
        {
            for (int k = 0; k < 24; k++)
            {
                float off = (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * 15f;
                var dir = Quaternion.Euler(0f, awayYaw + off, 0f) * Vector3.forward;
                var dest = feet + dir * d;
                if (!PathPlanner.CellFree(dest)) continue;
                if (!ClearOfBoxes(dest)) continue;
                if (!ClearOfCharacters(dest)) continue;
                if (room != null && profile.RoomOf(dest) != room) continue;
                if (EventZones.FirstCrossed(feet, dest, out _) != null) continue;
                yawOut = (awayYaw + off + 360f) % 360f;
                return dest;
            }
        }
        return null;
    }
}
