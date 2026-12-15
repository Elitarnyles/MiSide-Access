#if FULL
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location8;

internal static class Location8Corridor
{
    private static readonly Vector2[] Axis =
    {
        new(-2.25f, -16.00f), new(-2.25f, -17.00f), new(-2.25f, -18.00f), new(-2.25f, -19.00f), new(-2.25f, -20.00f),
        new(-1.75f, -21.00f), new(-1.00f, -21.75f), new(0.00f, -22.50f), new(1.00f, -23.00f), new(1.75f, -23.75f),
        new(2.50f, -24.50f), new(2.75f, -25.50f), new(3.00f, -26.50f), new(3.00f, -27.50f), new(2.75f, -28.50f),
        new(2.00f, -29.25f), new(1.25f, -30.00f), new(0.25f, -30.25f), new(-0.75f, -30.25f), new(-1.50f, -31.00f),
        new(-2.25f, -31.75f), new(-2.25f, -33.75f), new(-2.25f, -35.75f), new(-2.25f, -37.75f), new(-2.25f, -39.75f),
        new(-2.25f, -41.75f), new(-2.25f, -43.75f), new(-2.25f, -45.75f), new(-2.25f, -47.75f), new(-2.50f, -49.75f),
        new(-2.50f, -50.75f), new(-2.75f, -51.75f), new(-3.00f, -52.75f), new(-3.50f, -53.75f), new(-4.25f, -54.50f),
        new(-5.00f, -55.25f), new(-6.00f, -55.75f), new(-7.00f, -56.00f), new(-8.00f, -56.00f), new(-9.00f, -56.25f),
        new(-11.00f, -56.25f), new(-14.00f, -56.25f), new(-17.00f, -56.00f), new(-20.00f, -56.00f), new(-23.00f, -56.25f),
        new(-26.00f, -56.25f), new(-29.00f, -56.25f), new(-32.00f, -56.25f), new(-35.00f, -56.25f), new(-38.00f, -56.25f),
        new(-41.00f, -56.25f),
        new(-42.00f, -56.10f), new(-43.00f, -56.10f), new(-44.00f, -56.05f), new(-45.00f, -56.05f), new(-45.60f, -56.05f),
    };

    private static readonly Vector2[] Back =
    {
        new(-45.00f, -56.05f), new(-44.00f, -56.05f), new(-43.00f, -56.10f), new(-42.00f, -56.10f), new(-41.00f, -56.00f),
        new(-40.00f, -55.90f), new(-39.20f, -55.75f), new(-38.70f, -55.70f),
    };

    internal const string FinishKey = "l8:way:finish";
    internal const string FinishDoor = "Quest/Quest 7 - MitaTakePlayer/RoomFinish/DoorExit/DoorPhysic Exit";
    private static readonly Vector3 FinishPoint = new(-38.6f, 0f, -55.7f);

    private static Vector2[] _route = Axis;
    private static bool _useAtEnd;

    internal static readonly Vector3 Entry = new(-2.25f, 0f, -16.6f);

    internal const string EntryKey = "l8:way:curve_in";
    internal const string AxisKey = "l8:way:curve";

    private static bool _on, _drove, _entrySeen, _paused;
    private static int _idx;
    private static float _since, _holdSince = -1f, _stuckAt, _pausedFor;
    private static Vector3 _stuckPos;

    public static bool Active => _on;

    public static string LastEnd { get; private set; } = "-";

    private static string S(string key) => Location8Strings.Get(key);
    private static float Now => Time.realtimeSinceStartup;

    private static float D(Vector3 a, Vector2 b) => new Vector2(a.x - b.x, a.z - b.y).magnitude;

    internal static bool OnAxis(Vector3 feet)
    {
        if (feet.z > Entry.z + 0.5f) return false;
        float best = float.MaxValue;
        foreach (var p in Axis) best = Mathf.Min(best, D(feet, p));
        return best < 1.6f;
    }

    internal static Vector3 End => new(Axis[^1].x, 0f, Axis[^1].y);

    internal static bool AtEnd(Vector3 feet) => D(feet, Axis[^1]) < 1.2f;

    public static void Reset()
    {
        if (_on) Stop("reset", null);
        _entrySeen = false;
    }

    private static bool InScene => SceneKind.IsEighthLocation;

    public static bool HandleKeys(bool shift, bool alt)
    {
        if (!InScene) return false;
        if (_on && MoveKeyPressed()) { Stop("klawisz ruchu gracza", S("cor.stopped")); return false; }
        bool go = shift && !alt && (Input.Keys.Pressed(Input.Keys.ItemRead) || Input.Keys.Pressed(Input.Keys.Use));
        if (!go) return false;
        if (_on) { Stop("gracz (Shift z Home albo z Enter)", S("cor.stopped")); return true; }
        var t = WalkNav.Selected;
        if (t?.GameWay == null) return false;
        if (t.GameWay.Key == AxisKey) { Start("Shift z Home albo z Enter na dalszej drodze", Axis, false); return true; }
        if (t.GameWay.Key == FinishKey && Flat(WorldRefs.FeetOrZero, FinishPoint) > 1.5f)
        {
            Start("Shift z Home albo z Enter na drzwiach na końcu", Back, Input.Keys.Pressed(Input.Keys.Use));
            return true;
        }
        return false;
    }

    private static bool MoveKeyPressed()
    {
        try
        {
            return Input.Keys.PressedReal(KeyCode.UpArrow) || Input.Keys.PressedReal(KeyCode.DownArrow)
                || Input.Keys.PressedReal(KeyCode.LeftArrow) || Input.Keys.PressedReal(KeyCode.RightArrow)
                || Input.Keys.PressedReal(KeyCode.W) || Input.Keys.PressedReal(KeyCode.A)
                || Input.Keys.PressedReal(KeyCode.S) || Input.Keys.PressedReal(KeyCode.D);
        }
        catch { return false; }
    }

    private static void Start(string why, Vector2[] route, bool useAtEnd)
    {
        _route = route;
        _useAtEnd = useAtEnd;
        var feet = WorldRefs.FeetOrZero;
        int best = 0;
        float bd = float.MaxValue;
        for (int i = 0; i < route.Length; i++)
        {
            float d = D(feet, route[i]);
            if (d < bd) { bd = d; best = i; }
        }
        if (best >= route.Length - 1 && bd < 0.6f)
        {
            ModLog.Line("CORRIDOR", $"{why}: gracz już na końcu drogi; bez prowadzenia");
            Speech.Say(S("cor.end"), interrupt: true, context: "walk-result", allowRepeat: true);
            return;
        }
        if (bd > 2.0f)
        {
            ModLog.Line("CORRIDOR", FormattableString.Invariant($"{why}: gracz {feet.x:F2};{feet.z:F2} za daleko od osi ({bd:F1} m); bez prowadzenia"));
            Speech.Say(S("cor.far"), interrupt: true, context: "walk-result", allowRepeat: true);
            return;
        }
        try { Locomotion.StopIfMarching("kręty korytarz"); } catch { }
        _on = true;
        _paused = false;
        _pausedFor = 0f;
        _idx = best;
        _since = Now;
        _holdSince = -1f;
        _stuckAt = Now;
        _stuckPos = feet;
        LastEnd = "trwa";
        ModLog.Line("CORRIDOR", FormattableString.Invariant($"prowadzenie {(route == Axis ? "osią korytarza" : "do drzwi na końcu")}: {why}; gracz {feet.x:F2};{feet.z:F2}, punkt {best} z {route.Length} ({bd:F2} m){(useAtEnd ? ", na końcu użycie drzwi" : string.Empty)}"));
        Speech.Say(S("cor.start"), interrupt: true, context: "walk-nav", allowRepeat: true);
    }

    private static void Stop(string why, string say)
    {
        if (!_on) return;
        _on = false;
        Zero();
        var feet = WorldRefs.FeetOrZero;
        LastEnd = why;
        ModLog.Line("CORRIDOR", FormattableString.Invariant($"koniec prowadzenia: {why}; po {Now - _since:F1} s, punkt {_idx} z {_route.Length}, gracz {feet.x:F2};{feet.z:F2}"));
        if (say != null) Speech.Say(say, interrupt: false, context: "walk-result", allowRepeat: true);
    }

    private static void Zero()
    {
        if (!_drove) return;
        _drove = false;
        var pm = WorldRefs.PlayerMove;
        try { if (pm != null) { pm.moveV = 0; pm.moveH = 0; } } catch { }
    }

    public static void Drive()
    {
        if (!InScene) { if (_on) Stop("koniec sceny", null); return; }
        if (!_on)
        {
            try
            {
                if (Locomotion.Active && Locomotion.CurrentTarget?.GameWay?.Key == EntryKey) _entrySeen = true;
                else if (_entrySeen && !Locomotion.Active)
                {
                    _entrySeen = false;
                    var feet0 = WorldRefs.FeetOrZero;
                    if (GameplayGate.Mode == GameplayMode.Walk && Locomotion.LastResult == "arrived" && Flat(feet0, Entry) < 1.0f)
                        Start("po dojściu do wejścia", Axis, false);
                }
            }
            catch { }
            return;
        }
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return;
        if (GameplayGate.Mode != GameplayMode.Walk)
        {
            Zero();
            if (_holdSince < 0f) _holdSince = Now;
            float held = Now - _holdSince;
            if (held > 1.0f && !_paused) { _paused = true; ModLog.Line("CORRIDOR", $"gra przejęła postać ({GameplayGate.Reason}); prowadzenie czeka, aż puści"); }
            if (held > 30f) Stop("gra trzyma postać ponad 30 s", S("cor.held"));
            return;
        }
        if (_holdSince >= 0f)
        {
            float held = Now - _holdSince;
            _pausedFor += held;
            _stuckAt = Now;
            _stuckPos = WorldRefs.FeetOrZero;
            if (_paused)
            {
                _paused = false;
                ModLog.Line("CORRIDOR", FormattableString.Invariant($"gra puściła po {held:F1} s; prowadzenie dalej"));
                Speech.Say(S("cor.resume"), interrupt: false, context: "walk-nav", allowRepeat: true);
            }
        }
        _holdSince = -1f;
        var feet = WorldRefs.FeetOrZero;
        var R = _route;
        for (int j = _idx + 1; j < Mathf.Min(R.Length, _idx + 5); j++)
            if (D(feet, R[j]) < D(feet, R[_idx])) _idx = j;
        while (_idx < R.Length - 1 && D(feet, R[_idx]) < 0.8f) _idx++;
        if (_idx >= R.Length - 1 && D(feet, R[^1]) < (R == Axis ? 0.6f : 0.35f))
        {
            if (R == Axis) { Stop("koniec osi", S("cor.end")); return; }
            Stop("przy drzwiach na końcu", _useAtEnd ? null : S("way.arrived_door"));
            if (_useAtEnd) UseFinishDoor();
            return;
        }
        if (Now - _since - _pausedFor > 150f) { Stop("ponad 150 s", S("cor.stuck")); return; }
        var aim = new Vector3(R[_idx].x, feet.y, R[_idx].y);
        try
        {
            pm.rotX = Geo.Norm360(Geo.Bearing(feet, aim));
            pm.moveV = 1;
            pm.moveH = 0;
            if (pm.animationHeadWalkTime == 0f) pm.animationHeadWalkTime = 0.001f;
            if (pm.needRun) { pm.speed = 1.5f; pm.speedAnim = 2f; }
            GameRefs.ResetAfk();
        }
        catch (Exception ex) { ModLog.Verbose("CORRIDOR", "drive: " + ex.Message); }
        _drove = true;
        if (Flat(feet, _stuckPos) > 0.2f) { _stuckPos = feet; _stuckAt = Now; }
        else if (Now - _stuckAt > 2.5f) { LogBlockers(feet, aim); Stop(FormattableString.Invariant($"utknięcie w {feet.x:F2};{feet.z:F2}"), S("cor.stuck")); }
    }

    private static void LogBlockers(Vector3 feet, Vector3 aim)
    {
        try
        {
            var dir = new Vector3(aim.x - feet.x, 0f, aim.z - feet.z);
            if (dir.sqrMagnitude < 1e-4f) return;
            var p = feet + dir.normalized * 0.5f;
            var hits = Physics.OverlapCapsule(p + Vector3.up * 0.55f, p + Vector3.up * 1.5f, 0.25f, ~0, QueryTriggerInteraction.Ignore);
            var names = new List<string>();
            var player = WorldRefs.PlayerObject;
            foreach (var c in hits)
            {
                if (c == null) continue;
                if (player != null && c.transform.IsChildOf(player.transform)) continue;
                names.Add($"{UI.UiText.PathOf(c.gameObject)} (warstwa {c.gameObject.layer})");
            }
            var floor = PathPlanner.FloorAt(p.x, p.z, feet.y);
            ModLog.Line("CORRIDOR", FormattableString.Invariant($"przed graczem {p.x:F2};{p.z:F2}: podłoga {(floor.HasValue ? floor.Value.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) : "brak")}; zderzacze: {(names.Count == 0 ? "żadne" : string.Join("; ", names))}"));
        }
        catch (Exception ex) { ModLog.Line("CORRIDOR", "przeszkody: " + ex.GetType().Name); }
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static void UseFinishDoor()
    {
        try
        {
            var p = SceneProfiles.Current as Location8Profile;
            var t = p?.ThingTarget(FinishDoor);
            if (t == null) { ModLog.Line("CORRIDOR", "drzwi na końcu: brak celu na liście"); return; }
            var feet = WorldRefs.FeetOrZero;
            if (t.FlatDistance(feet) <= Interact.Reach) Interact.Use(t); else Interact.Remote(t);
            ModLog.Line("CORRIDOR", FormattableString.Invariant($"drzwi na końcu: użycie z {t.FlatDistance(feet):F2} m"));
        }
        catch (Exception ex) { ModLog.Line("CORRIDOR", "drzwi na końcu: " + ex.GetType().Name); }
    }
}
#endif
