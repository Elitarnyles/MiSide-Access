#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location14;

internal sealed class Location14Days
{
    private readonly Location14Profile _p;

    public Location14Days(Location14Profile p) { _p = p; }

    private static string S(string key) => Location14Strings.Get(key);
    private static string F(string key, params object[] a) => Location14Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private Location14_Days _c;
    private float _cAt = float.NegativeInfinity;

    internal Location14_Days Comp
    {
        get
        {
            if (_c != null && WorldRefs.Alive(_c)) return _c;
            _c = null;
            if (Now - _cAt < 1f) return null;
            _cAt = Now;
            try { _c = _p.O.Go(Location14Profile.Q3)?.GetComponent<Location14_Days>(); } catch { }
            return _c;
        }
    }

    internal int Day { get { var c = Comp; try { return c != null ? c.days : -1; } catch { return -1; } } }
    internal int Step { get { var c = Comp; try { return c != null ? c.indexEventDay : -1; } catch { return -1; } } }
    internal bool Skipping { get { var c = Comp; try { return c != null && c.playAnimationSkipDays; } catch { return false; } } }
    internal string Icon => _icon;
    internal int GoalsSaid { get; private set; }

    public void Reset()
    {
        _c = null;
        _cAt = float.NegativeInfinity;
        _dayWas = -1;
        _icon = null;
        _skipWas = false;
        _blackWas = false;
        _roomAt = -1f;
        GoalsSaid = 0;
        _logAt = -1f;
    }

    private static readonly Dictionary<string, (string Thing, Vector3 Stand, string Goal)> Goals = new(StringComparer.Ordinal)
    {
        ["WashUp"] = (Location14Profile.DoorRoom + "/Door/Handler/Interactive FashUp", new Vector3(0.15f, 0f, -0.30f), "g.wash_up"),
        ["Dress"] = (Location14Profile.Chair + "/Interactive Dress", new Vector3(-3.55f, 0f, -2.85f), "g.dress"),
        ["Ramen"] = (Location14Profile.Ramen, new Vector3(-2.25f, 0f, -3.60f), "g.ramen"),
        ["Chair"] = (Location14Profile.Chair + "/Interactive Chair", new Vector3(-2.70f, 0f, -3.60f), "g.chair"),
        ["Undress"] = (Location14Profile.Chair + "/Interactive Undress", new Vector3(-3.55f, 0f, -2.85f), "g.undress"),
        ["WashDown"] = (Location14Profile.DoorRoom + "/Door/Handler/Interactive FashDown", new Vector3(0.15f, 0f, -0.30f), "g.wash_down"),
        ["Bed"] = (Location14Profile.BedThing, new Vector3(-0.40f, 0f, -3.30f), "g.bed"),
    };

    private string ActiveIcon()
    {
        var c = Comp;
        if (c == null) return null;
        try
        {
            var arr = c.objectsHint;
            if (arr == null) return null;
            for (int i = 0; i < arr.Length; i++)
            {
                var go = arr[i];
                if (go == null || !go.activeInHierarchy) continue;
                var ui = go.GetComponent<UI_LookOnCamera>();
                if (ui != null && ui.hide) continue;
                string n = go.name ?? string.Empty;
                int k = n.IndexOf("IconQuest ", StringComparison.Ordinal);
                if (k < 0) continue;
                string key = n.Substring(k + 10).Trim();
                if (Goals.ContainsKey(key)) return key;
            }
        }
        catch { }
        return null;
    }

    internal string GoalName(string icon) => icon != null && Goals.TryGetValue(icon, out var g) ? S(g.Goal) : null;

    internal Vector3? GoalStand
    {
        get
        {
            if (_icon != null && Goals.TryGetValue(_icon, out var g)) return g.Stand;
            if (Location14Profile.UsableGo(_p.Go(Location14Profile.Chair + "/Interactive Chair AfterScreamer"))) return new Vector3(-2.70f, 0f, -3.60f);
            return null;
        }
    }

    internal GameWayGoal WayGoal()
    {
        string icon = _icon ?? ActiveIcon();
        if (icon != null && Goals.TryGetValue(icon, out var g) && Location14Profile.UsableGo(_p.Go(g.Thing)))
        {
            var thing = _p.Go(g.Thing);
            Vector3 look;
            try { var col = thing.GetComponent<Collider>(); look = col != null ? col.bounds.center : thing.transform.position; } catch { look = g.Stand + Vector3.up; }
            return new GameWayGoal
            {
                Key = "l16:way:day:" + icon,
                Point = g.Stand,
                Radius = 0.3f,
                LookAt = look,
                Use = () => _p.FindByGo(_p.Go(g.Thing)),
                ArrivedText = S("way.arrived_thing"),
            };
        }
        string after = Location14Profile.Chair + "/Interactive Chair AfterScreamer";
        if (Location14Profile.UsableGo(_p.Go(after)))
        {
            return new GameWayGoal
            {
                Key = "l16:way:chair_after",
                Point = new Vector3(-2.70f, 0f, -3.60f),
                Radius = 0.3f,
                LookAt = new Vector3(-3.23f, 0.6f, -3.38f),
                Use = () => _p.FindByGo(_p.Go(after)),
                ArrivedText = S("way.arrived_thing"),
            };
        }
        var feet = WorldRefs.FeetOrZero;
        return new GameWayGoal { Key = "l16:way:day:wait", Point = feet, Radius = 5f, LookAt = feet + Vector3.up * 1.5f + Vector3.back, ArrivedText = S("way.wait_game") };
    }

    internal string Lead()
    {
        int day = Day;
        if (day < 1) return null;
        string g = GoalName(_icon);
        return g != null ? F("day_goal", day, g) : F("day", day);
    }

    private int _dayWas = -1;
    private string _icon;
    private bool _skipWas, _blackWas;
    private float _roomAt = -1f, _logAt = -1f;

    internal void Tick()
    {
        var c = Comp;
        if (c == null) return;
        int day; bool skip, black; float speed; int step;
        try { day = c.days; skip = c.playAnimationSkipDays; black = c.black; speed = c.speedDay; step = c.indexEventDay; } catch { return; }
        if (_roomAt < 0f)
        {
            _roomAt = Now;
            _p.Weight("l16.room", S("b.room"), () => _p.Cur == Location14Profile.Stage.Room && Now - _roomAt < 40f, "pokoj-przebudzenie", preempt: true);
            if (SaveNotice.LastSilentScene == _p.BuildIndex && SaveNotice.SilentAt > 0f && Now - SaveNotice.SilentAt < 120f)
                Location14Profile.Once("l16.silent", S("silent"));
        }
        if (day == 1 && step >= 1 && !skip) SceneBeats.Once("l16.wake", S("b.wake"), valid: () => Day == 1 && Step <= 2, maxReturns: 1);
        if (GameplayGate.Mode == GameplayMode.Walk && day >= 1) Location14Profile.Once("l16.room_full", S("s.room_full"));
        if (Now - _logAt > 5f || (day != _dayWas && (!skip || Now - _logAt > 1f)))
        {
            _logAt = Now;
            ModLog.Line("L16-DAY", FormattableString.Invariant($"dzień {day}, krok {step}, tempo {speed:F1}, przewijanie {skip}, cel {_icon ?? "-"}"));
        }
        if (day != _dayWas)
        {
            int was = _dayWas;
            _dayWas = day;
            if (was >= 1 && day >= 2 && day <= 5)
            {
                int d0 = day;
                SceneBeats.Important("l16.day" + day, F("day", day), valid: () => Day == d0, maxReturns: 1, explain: false, cue: false);
                if (day == 2) Location14Profile.Once("l16.speed", S("b.speed"));
                if (day == 4) _p.Weight("l16.short", S("b.short"), () => Day == 4);
            }
            if (day >= 900) _p.Weight("l16.last_day", S("b.last_day"), () => Day >= 900 && Now - _roomAt > 0f, "dzien-999");
        }
        if (skip && !_skipWas) _p.Weight("l16.skip", S("b.skip"), () => Skipping, "przewijanie");
        _skipWas = skip;
        if (skip)
        {
            int n = day;
            if (n >= 100) Location14Profile.Once("l16.skip100", F("s.skip_count", n));
            if (n >= 500) Location14Profile.Once("l16.skip500", F("s.skip_count", n));
        }
        _blackWas = black;
        string icon = skip ? null : ActiveIcon();
        if (icon != _icon)
        {
            _icon = icon;
            Targets.MarkDirty("cel dnia");
            try { Walk.GameWay.Reset(); } catch { }
            if (icon != null)
            {
                GoalsSaid++;
                string g = GoalName(icon);
                ModLog.Line("L16-GOAL", $"dzień {day}: cel {icon}");
                if (day == 1 && icon == "Dress") Location14Profile.Once("l16.blackout", S("s.blackout"));
                if (day == 1 && icon == "WashDown") Location14Profile.Once("l16.evening", S("s.evening"));
                if (day >= 2 && day <= 5 && !SceneBeats.HasFired("l16.trash"))
                {
                    _p.Shot("dzien-" + day + "-cel");
                    SceneBeats.Once("l16.trash", S("b.trash"), valid: () => Day >= 2 && Day <= 5, maxReturns: 1);
                }
                Speech.Say(F("goal", g), interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1, valid: () => _icon == icon);
                History.Add(F("goal", g));
            }
        }
    }


}
#endif
