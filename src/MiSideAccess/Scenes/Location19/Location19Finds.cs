#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Scenes.House;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location19;

internal sealed partial class Location19Profile
{
    private readonly CarrotTrackCore _carrot = new();
    private int _holdKind;
    private float _holdAt;
    private Func<Vector3?> _holdPoint;

    internal int CarrotMoves { get; private set; }
    internal bool CarrotCompleted => _carrot.Completed;
    internal int CarrotIndex => _carrot.Index;
    internal int CarrotCount => _carrot.Count;

    internal string CarrotRoom
    {
        get { var c = CarrotT(); try { return c != null ? RoomOf(c.position) : null; } catch { return null; } }
    }

    internal bool CarrotArmed
    {
        get { try { var tg = CarrotT()?.Find("TG"); return tg != null && tg.gameObject.activeInHierarchy; } catch { return false; } }
    }

    private static bool FindsOn => Config.Settings.CollectiblesOnList == null || Config.Settings.CollectiblesOnList.Value;

    private void FindsReset()
    {
        _carrot.Reset();
        _holdKind = 0;
        _holdPoint = null;
        CarrotMoves = 0;
    }

    private Transform CarrotT()
    {
        try { return Loc?.carrot; } catch { return null; }
    }

    private (int Index, int Count) CarrotState()
    {
        var l = Loc;
        if (l == null) return (-1, 0);
        try { var p = l.positionsCarrot; return (l.indexCarrotPosition, p != null ? p.Count : 0); } catch { return (-1, 0); }
    }

    private Vector3? CarrotPoint()
    {
        var c = CarrotT();
        if (c == null) return null;
        try
        {
            var tg = c.Find("TG");
            var col = tg != null ? tg.GetComponent<Collider>() : null;
            return col != null ? col.bounds.center : c.position;
        }
        catch { return null; }
    }

    private float CarrotGameDistance()
    {
        try { var me = CarrotT()?.Find("TG")?.GetComponent<Trigger_MouseEvent>(); return me != null && me.distance > 0f ? me.distance : 2f; } catch { return 2f; }
    }

    private void AddCarrot(List<Target> list)
    {
        var c = CarrotT();
        if (c == null) return;
        bool active;
        try { active = c.gameObject.activeInHierarchy; } catch { return; }
        if (!FindsOn && _carrot.Index > 0) return;
        if (!active) return;
        var go = c.gameObject;
        Vector3 at;
        try { at = c.position; } catch { return; }
        var (idx, count) = CarrotState();
        string name = FindsOn && count > 0 && idx >= 0 ? F("t.carrot_n", CarrotTrackCore.Place(idx), count) : S("t.carrot");
        list.Add(new Target
        {
            Key = "l19:carrot",
            Group = TargetGroup.Things,
            Kind = TargetKind.State,
            Name = name,
            Go = go,
            Pos = () => CarrotPoint() ?? at,
            Room = RoomOf(at),
            Describe = () => S(FindsOn ? "d.carrot_look" : "d.carrot"),
            Path = "(marchewka)",
            OnRemote = FindsOn ? CarrotLook : null,
            OnUse = FindsOn ? (shift => CarrotLook()) : null,
        });
    }

    private void CarrotLook()
    {
        var p = CarrotPoint();
        if (!p.HasValue) { Say(Localization.Strings.T("walk.not_now")); return; }
        if (Talking) { Say(F("find.talking", Label)); return; }
        if (Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Walk || !Gameplay.GameplayGate.CanTurnView(out _)) { Say(Localization.Strings.T("walk.not_now")); return; }
        bool armed = false;
        try { var tg = CarrotT()?.Find("TG"); armed = tg != null && tg.gameObject.activeInHierarchy; } catch { }
        if (!armed) { ModLog.Line("L19-FIND", "rzecz w kuchni: bryła spojrzenia gry nieczynna"); Say(S("carrot.not_now")); return; }
        var eyes = WorldRefs.Eyes ?? WorldRefs.FeetOrZero + Vector3.up * 1.6f;
        float d = Vector3.Distance(eyes, p.Value);
        float game = CarrotGameDistance();
        if (!CarrotTrackCore.CloseEnough(d, game))
        {
            ModLog.Line("L19-FIND", FormattableString.Invariant($"rzecz w kuchni: za daleko, {d:F2} m od oczu (gra liczy do {game:F1} m)"));
            Say(F("carrot.far", Geo.Meters(d)));
            return;
        }
        Look.CancelAround("rzecz w kuchni");
        Look.AimAt(p.Value);
        _holdKind = 1;
        _holdAt = Now;
        _holdPoint = CarrotPoint;
        ModLog.Line("L19-FIND", FormattableString.Invariant($"rzecz w kuchni: wzrok na nią (G), {d:F2} m od oczu, miejsce {CarrotTrackCore.Place(_carrot.Index)} z {_carrot.Count}"));
        Say(S("carrot.look"));
    }

    private (Transform Root, Transform Look) Figure()
    {
        var b = O.Go(HouseCommon.Bedroom);
        if (b == null) return (null, null);
        try
        {
            var t = b.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c == null || !c.name.EndsWith(" Pretend", StringComparison.Ordinal)) continue;
                return (c, c.Find("Trigger Look"));
            }
        }
        catch { }
        return (null, null);
    }

    private bool FigureArmed(out Transform look)
    {
        var (root, l) = Figure();
        look = l;
        if (root == null || l == null) return false;
        try
        {
            var me = l.GetComponent<Trigger_MouseEvent>();
            return FigureCore.Visible(true, root.gameObject.activeInHierarchy, l.gameObject.activeInHierarchy, me != null && me.enabled);
        }
        catch { return false; }
    }

    private void AddFigure(List<Target> list)
    {
        if (!FindsOn || !FigureArmed(out var look)) return;
        var lt = look;
        Vector3 at;
        try { at = BoxCenterOf(lt) ?? lt.position; } catch { return; }
        list.Add(new Target
        {
            Key = "l19:figure",
            Group = TargetGroup.Things,
            Kind = TargetKind.State,
            Name = S("t.figure"),
            Go = lt.gameObject,
            Pos = () => BoxCenterOf(lt) ?? at,
            Room = "sypialnia",
            Describe = () => S("d.figure"),
            Path = "(figurka)",
            OnRemote = FigureLook,
            OnUse = shift => FigureLook(),
        });
        if (Glitch.Ready(4)) SceneBeats.Once("l19.figure", S("b.figure"), maxReturns: 1);
    }

    private static Vector3? BoxCenterOf(Transform t)
    {
        try { var c = t.GetComponent<Collider>(); return c != null ? c.bounds.center : t.position; } catch { return null; }
    }

    private void FigureLook()
    {
        if (!FigureArmed(out var look)) { Say(Localization.Strings.T("walk.not_now")); return; }
        if (Talking) { Say(F("find.talking", Label)); return; }
        if (Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Walk || !Gameplay.GameplayGate.CanTurnView(out _)) { Say(Localization.Strings.T("walk.not_now")); return; }
        var p = BoxCenterOf(look);
        if (!p.HasValue) return;
        float game = 0f;
        try { game = look.GetComponent<Trigger_MouseEvent>()?.distance ?? 0f; } catch { }
        var eyes = WorldRefs.Eyes ?? WorldRefs.FeetOrZero + Vector3.up * 1.6f;
        float d = Vector3.Distance(eyes, p.Value);
        if (game > 0f && !CarrotTrackCore.CloseEnough(d, game))
        {
            ModLog.Line("L19-FIND", FormattableString.Invariant($"figurka: za daleko, {d:F2} m od oczu (gra liczy do {game:F1} m)"));
            Say(F("figure.far", Geo.Meters(d)));
            return;
        }
        Look.CancelAround("figurka");
        Look.AimAt(p.Value);
        _holdKind = 2;
        _holdAt = Now;
        var lt = look;
        _holdPoint = () => BoxCenterOf(lt);
        ModLog.Line("L19-FIND", FormattableString.Invariant($"figurka: wzrok na nią (G), {d:F2} m od oczu, trzymanie"));
        Say(S("figure.look"));
    }

    private void FindsTick()
    {
        var c = CarrotT();
        if (c != null)
        {
            bool active = false;
            try { active = c.gameObject.activeInHierarchy; } catch { }
            var (idx, count) = CarrotState();
            var ev = _carrot.Step(idx, count, active);
            if (ev != CarrotTrackCore.Ev.None) Targets.MarkDirty("rzecz w kuchni");
            if (ev == CarrotTrackCore.Ev.First)
            {
                Vector3 at0 = Vector3.zero;
                try { at0 = c.position; } catch { }
                ModLog.Line("L19-FIND", FormattableString.Invariant($"rzecz w kuchni: pierwszy stan, indeks {idx}, miejsc {count}, czynna {active}, pokój {RoomOf(at0)}, {at0.x:F2};{at0.y:F2};{at0.z:F2}"));
            }
            if (ev == CarrotTrackCore.Ev.Moved || ev == CarrotTrackCore.Ev.Completed)
            {
                CarrotMoves++;
                Vector3 at = Vector3.zero;
                try { at = c.position; } catch { }
                string room = RoomOf(at);
                string roomName = HouseCommon.Room(room)?.Nominative ?? room;
                ModLog.Line("L19-FIND", FormattableString.Invariant($"rzecz w kuchni przeniesiona: miejsce {CarrotTrackCore.Place(idx)} z {count}, pokój {room}, {at.x:F2};{at.y:F2};{at.z:F2}{(ev == CarrotTrackCore.Ev.Completed ? "; obeszła wszystkie miejsca" : string.Empty)}"));
                if (FindsOn)
                {
                    if (ev == CarrotTrackCore.Ev.Completed) SceneBeats.Important("l19.carrot_done", S("carrot.done"));
                    else Say(F("carrot.moved", roomName, CarrotTrackCore.Place(idx), count) + (room != Targets.PlayerRoom ? " " + S("carrot.go_room") : string.Empty));
                }
                if (_holdKind == 1) _holdKind = 0;
            }
            else if (ev == CarrotTrackCore.Ev.Hidden && FindsOn)
            {
                ModLog.Line("L19-FIND", "rzecz w kuchni zniknęła (rozmowa)");
                if (Talking) Say(S("carrot.hidden"));
            }
        }
        if (_holdKind == 0) return;
        if (_holdKind == 1)
        {
            float anim = 1f;
            try { anim = Loc != null ? Loc.timeAnimationCarrot : 1f; } catch { }
            if (anim < 1f)
            {
                ModLog.Line("L19-FIND", FormattableString.Invariant($"rzecz w kuchni: gra przyjęła spojrzenie po {Now - _holdAt:F1} s (animacja przeniesienia)"));
                _holdKind = 0;
                return;
            }
        }
        if (_holdKind == 2 && !FigureArmed(out _))
        {
            ModLog.Line("L19-FIND", FormattableString.Invariant($"figurka: gra przyjęła spojrzenie po {Now - _holdAt:F1} s"));
            _holdKind = 0;
            Say(S("figure.done"));
            return;
        }
        float limit = _holdKind == 2 ? FigureCore.GiveUp : 3f;
        if (Now - _holdAt > limit || Locomotion.Active || Talking)
        {
            string what = _holdKind == 2 ? "figurka" : "rzecz w kuchni";
            ModLog.Line("L19-FIND", $"{what}: trzymanie wzroku przerwane ({(Locomotion.Active ? "marsz" : Talking ? "rozmowa" : "bez reakcji gry")})");
            _holdKind = 0;
            if (!Locomotion.Active && !Talking) Say(S("gaze.hold_lost"));
            return;
        }
        var p = _holdPoint?.Invoke();
        if (!p.HasValue || !Gameplay.GameplayGate.CanTurnView(out _)) return;
        var eyes = WorldRefs.Eyes ?? WorldRefs.FeetOrZero + Vector3.up * 1.6f;
        if (Mathf.Abs(Geo.Delta(Look.Yaw, Geo.Bearing(eyes, p.Value))) > 3f) Look.AimAt(p.Value);
    }
}
#endif
