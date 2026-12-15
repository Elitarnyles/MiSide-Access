#if FULL
using System.Globalization;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location8;

internal sealed class Location8Clock : IPuzzle
{
    private readonly Location8Profile _p;

    public Location8Clock(Location8Profile p) { _p = p; }

    private static string S(string key) => Location8Strings.Get(key);

    private const string QuestPath = "Quest/Quest 6 - Clock";

    public string Id => "l8.zegary";

    public bool Active => _p.O.Active(QuestPath);

    private Location8_Clock C => _p.O.Comp<Location8_Clock>(QuestPath);

    private bool _wasRunning, _wasHolding, _roomSaid, _spinSaid;
    private bool _dropPending;
    private float _dropAt;
    private string _lastAlarm;
    private float _alarmSaidAt = float.NegativeInfinity;
    private float _logAt;

    public string RoomSaid { get; private set; }

    public string AlarmSaid { get; private set; }

    public void Reset()
    {
        _wasRunning = false;
        _wasHolding = false;
        _roomSaid = false;
        _spinSaid = false;
        _dropPending = false;
        RoomSaid = null;
        AlarmSaid = null;
        _lastAlarm = null;
        _alarmSaidAt = float.NegativeInfinity;
    }

    public bool Holding
    {
        get { try { var c = C; return c != null && c.playerCanMoveClock; } catch { return false; } }
    }

    public bool RoomRunning
    {
        get { try { var c = C; return c != null && c.playOtherClock; } catch { return false; } }
    }

    public bool Won
    {
        get { try { var c = C; return c != null && c.win; } catch { return false; } }
    }

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

    internal static string HourHand(float dial)
    {
        dial %= 12f;
        if (dial < 0f) dial += 12f;
        int lo = (int)Math.Floor(dial);
        float frac = dial - lo;
        int a = lo == 0 ? 12 : lo, b = lo + 1;
        if (frac < 0.125f) return Location8Strings.F("clk.on", Num(a));
        if (frac > 0.875f) return Location8Strings.F("clk.on", Num(b));
        if (Math.Abs(frac - 0.5f) < 0.125f) return Location8Strings.F("clk.half", Num(a), Num(b));
        return Location8Strings.F("clk.between_near", Num(a), Num(b), Num(frac < 0.5f ? a : b));
    }

    internal static string MinuteHand(float dial)
    {
        dial %= 12f;
        if (dial < 0f) dial += 12f;
        int n = (int)Math.Round(dial);
        if (n == 0) n = 12;
        if (n > 12) n -= 12;
        return Location8Strings.F("clk.on", Num(n));
    }

    internal static string Reading(float time, float minuteTurns)
    {
        float t = time - (float)Math.Floor(time);
        float hour = t * 12f;
        float minute = t * minuteTurns;
        minute -= (float)Math.Floor(minute);
        return Location8Strings.F("clk.hands", HourHand(hour), MinuteHand(minute * 12f));
    }

    public string AlarmText()
    {
        try { var c = C; return c == null ? string.Empty : Location8Strings.F("clk.alarm", Reading(c.timeClock, 24f)); }
        catch { return string.Empty; }
    }

    public string RoomText()
    {
        try
        {
            var c = C;
            if (c == null) return string.Empty;
            if (c.win) return S("clk.room_won");
            if (c.playOtherClock) return S("clk.room_run");
            if (c.playGame) return Location8Strings.F("clk.room_now", Reading(c.timeOtherClock, 12f));
            return S("clk.room_normal");
        }
        catch { return string.Empty; }
    }

    public string F1Text()
    {
        try
        {
            var c = C;
            if (c == null || !Active || c.win) return null;
            if (c.playOtherClock) return S("clk.room_run");
            if (!c.playGame) return null;
            string t = Location8Strings.F("clk.room_now", Reading(c.timeOtherClock, 12f));
            if (c.playerCanMoveClock) t += " " + Location8Strings.F("clk.alarm", Reading(c.timeClock, 24f));
            return t;
        }
        catch { return null; }
    }

    private void Notice(string id, string text, string beatId)
    {
        bool played = A11y.RealTime.SpatialCues.Notice(id, out bool first);
        if (beatId != null) SceneBeats.Once(beatId, text);
        else Say(text, "scene");
        if (played && first)
        {
            string ex = Localization.Strings.T("rt.first_notice");
            Speech.Say(ex, interrupt: false, context: "scene", allowRepeat: true);
            History.Add(ex);
            ModLog.Line("CLOCK", "objaśnienie dzwonka (pierwszy raz)");
        }
    }

    public void Tick()
    {
        var c = C;
        if (c == null || !Active) return;
        float now = Time.realtimeSinceStartup;
        bool running, holding;
        try { running = c.playOtherClock; holding = c.playerCanMoveClock; } catch { return; }

        if (running && !_wasRunning && !_spinSaid)
        {
            _spinSaid = true;
            LogHands("zegary wirują");
            Notice("l8.clocks_spin", _p.Beats.WithTexts(S("clk.spin"), Location8Beats.TvClock), "l8.tv_screen");
        }

        if (_wasRunning && !running && !_roomSaid)
        {
            _roomSaid = true;
            RoomSaid = Reading(c.timeOtherClock, 12f);
            SceneBeats.Skip("l8.light." + _p.RoomIndex.ToString(CultureInfo.InvariantCulture));
            _p.Loop.Seen("light", true);
            LogHands("zegary stanęły");
            Notice("l8.clocks_stop", Location8Strings.F("clk.stop", RoomSaid), null);
        }
        _wasRunning = running;

        if (holding && !_wasHolding)
        {
            _lastAlarm = Reading(c.timeClock, 24f);
            AlarmSaid = _lastAlarm;
            _alarmSaidAt = now;
            string roomText;
            bool standing = false;
            try { standing = !c.win && !c.playOtherClock && c.playGame; } catch { }
            if (standing)
            {
                string room = Reading(c.timeOtherClock, 12f);
                if (RoomSaid == null) RoomSaid = room;
                roomText = Location8Strings.F("clk.take", _lastAlarm, room);
            }
            else roomText = Location8Strings.F("clk.take_only", _lastAlarm) + " " + RoomText();
            Say(roomText.Trim(), "puzzle");
            LogHands("budzik w ręce");
        }
        else if (holding)
        {
            string r = Reading(c.timeClock, 24f);
            if (r != _lastAlarm && now - _alarmSaidAt >= 0.5f)
            {
                _lastAlarm = r;
                AlarmSaid = r;
                _alarmSaidAt = now;
                ModLog.Line("CLOCK", FormattableString.Invariant($"budzik: {r} (czas {c.timeClock:F3})"));
                Speech.Say(Location8Strings.F("clk.alarm_short", r), interrupt: true, context: "clock", allowRepeat: true);
            }
            if (now - _logAt > 3f) { _logAt = now; LogHands("obracanie"); }
        }
        else if (_wasHolding)
        {
            _dropPending = true;
            _dropAt = now;
            ModLog.Line("CLOCK", FormattableString.Invariant($"budzik odłożony: budzik {c.timeClock:F3}, zegary {c.timeOtherClock:F3}"));
        }
        _wasHolding = holding;

        if (_dropPending && now - _dropAt > 1.2f)
        {
            _dropPending = false;
            bool won = false;
            try { won = c.win; } catch { }
            ModLog.Line("CLOCK", $"wynik według gry: {(won ? "wygrana" : "bez zmian")}");
            Say(S(won ? "clk.win" : "clk.lose"), "scene");
        }
    }

    private void LogHands(string why)
    {
        try
        {
            var c = C;
            string Ang(Transform t) => t == null ? "-" : FormattableString.Invariant($"{t.localEulerAngles.x:F0}/{t.localEulerAngles.y:F0}/{t.localEulerAngles.z:F0}");
            ModLog.Line("CLOCK", FormattableString.Invariant($"{why}: budzik czas {c.timeClock:F3} (godzinowa {c.timeClock * 360f % 360f:F0}°), siatki: godzinowa {Ang(c.clockHour)}, minutowa {Ang(c.clockMinute)}; zegary czas {c.timeOtherClock:F3}"));
        }
        catch { }
    }

    private static void Say(string text, string context)
    {
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("CLOCK", "mówi: " + text);
        Speech.Say(text, interrupt: false, context: context, allowRepeat: true);
        History.Add(text);
    }

    public bool SuppressReaction(out string reason)
    {
        reason = null;
        if (!Holding) return false;
        reason = "budzik w ręce";
        return true;
    }

    public IReadOnlyList<(string Key, string State)> Snapshot()
    {
        var c = C;
        if (c == null) return Array.Empty<(string, string)>();
        try { return new[] { ("budzik", Reading(c.timeClock, 24f)), ("zegary", c.playOtherClock ? S("clk.running") : Reading(c.timeOtherClock, 12f)) }; }
        catch { return Array.Empty<(string, string)>(); }
    }

    public List<string> Diff(IReadOnlyList<(string Key, string State)> before, IReadOnlyList<(string Key, string State)> after)
    {
        var res = new List<string>();
        for (int i = 0; i < after.Count && i < before.Count; i++)
            if (before[i].State != after[i].State) res.Add(after[i].Key == "budzik" ? Location8Strings.F("clk.alarm", after[i].State) : Location8Strings.F("clk.room_now", after[i].State));
        return res;
    }

    public string Describe() => RoomText() + " " + AlarmText();
}
#endif
