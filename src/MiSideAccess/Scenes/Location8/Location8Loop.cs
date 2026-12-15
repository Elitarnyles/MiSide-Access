#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location8;

internal sealed class Location8Loop
{
    private readonly Location8Profile _p;

    public Location8Loop(Location8Profile p) { _p = p; }

    private static string S(string key) => Location8Strings.Get(key);

    private int _lastIndex = int.MinValue;
    private Vector3 _lastFeet = new(float.NaN, 0f, 0f);
    private bool _pending;
    private float _pendingAt;
    private Dictionary<string, bool> _prev;
    private int _prevWritings;
    private bool _firstSaid;
    private string _wasRoom;
    private float _smallSeenAt = float.NegativeInfinity;
    private int _sunSaid;

    public int Transits { get; private set; }

    public string LastSentence { get; private set; }

    public float LastTransitAt { get; private set; } = float.NegativeInfinity;

    public void Reset()
    {
        _lastIndex = int.MinValue;
        _lastFeet = new Vector3(float.NaN, 0f, 0f);
        _pending = false;
        _prev = null;
        _firstSaid = false;
        _wasRoom = null;
        _smallSeenAt = float.NegativeInfinity;
        _sunSaid = 0;
        Transits = 0;
        LastSentence = null;
        LastTransitAt = float.NegativeInfinity;
    }

    public void Seen(string key, bool value)
    {
        if (_prev != null) _prev[key] = value;
    }

    public string Digital()
    {
        try { var t = _p.World?.textDigitalInfo; string s = t != null ? t.text : null; return string.IsNullOrWhiteSpace(s) ? "?" : s.Trim(); }
        catch { return "?"; }
    }

    public void Tick()
    {
        string room = Targets.PlayerRoom;
        var feet = WorldRefs.FeetOrZero;
        int idx = _p.RoomIndex;
        float now = Time.realtimeSinceStartup;
        if (CharacterSight.InViewFor(Location8Profile.SmallKey) > 0f) _smallSeenAt = now;

        if (room == "pokoj" && _wasRoom == "korytarz" && !_firstSaid)
        {
            _firstSaid = true;
            _pending = true;
            _pendingAt = now;
            _prev = null;
            ModLog.Line("LOOP", $"pierwsze wejście do pokoju; numer {idx}, zegar {Digital()}");
        }
        if (room != null) _wasRoom = room;

        bool jump = false;
        if (!float.IsNaN(_lastFeet.x))
        {
            float dx = feet.x - _lastFeet.x, dz = feet.z - _lastFeet.z;
            jump = Mathf.Abs(dx + Location8EscapeData.Dx) < 1.5f && Mathf.Abs(dz + Location8EscapeData.Dz) < 1.5f;
        }
        if (jump || (idx != _lastIndex && _lastIndex != int.MinValue && idx > _lastIndex))
        {
            Transits++;
            LastTransitAt = now;
            ModLog.Line("LOOP", FormattableString.Invariant($"przejście drzwiami {Transits}: numer {_lastIndex} -> {idx}{(jump ? ", przesunięcie gracza" : string.Empty)}; gra przepuszcza dalej: {_p.CanNext}; gracz {feet.x:F2};{feet.z:F2}"));
            _pending = true;
            _pendingAt = now;
        }
        _lastFeet = feet;
        _lastIndex = idx;

        if (_pending && now - _pendingAt > 0.4f && GameplayGate.Mode == GameplayMode.Walk && !A11y.RealTime.EscapeGuide.Active)
        {
            _pending = false;
            Describe(idx);
        }
        else if (_pending && A11y.RealTime.EscapeGuide.Active && now - _pendingAt > 0.4f)
        {
            _pending = false;
            _prev = Snapshot(out _prevWritings);
            int sun = SunPhase();
            if (sun >= 0) _sunSaid = sun;
        }
    }

    private Dictionary<string, bool> Snapshot(out int writings)
    {
        bool smallExists = _p.SmallGo() != null;
        bool smallSeen = smallExists && !float.IsNegativeInfinity(_smallSeenAt) && _smallSeenAt >= LastTransitAt;
        bool smallWas = _prev != null && _prev.TryGetValue("small", out bool sw) && sw;
        var d = new Dictionary<string, bool>(StringComparer.Ordinal)
        {
            ["light"] = _p.O.Active("House/Room Infinity/Point Light A") || _p.O.Active("House/Room Infinity/Point Light B"),
            ["rain"] = _p.O.Active("Acts/Rain"),
            ["small"] = smallSeen || (smallExists && smallWas),
            ["knives"] = _p.O.Active("Quest/Quest 3 - Knifes/Knifes/Knife 1"),
            ["blood"] = _p.O.Active("Quest/Quest 3 - Knifes/Blood"),
            ["circles"] = _p.O.Active("Quest/Quest 8 - Finish/CirclesBlood"),
            ["glass"] = _p.O.Active("House/Room Infinity/InfinityRoom/WindowDoor/WindowDoorLayerPart"),
            ["cables"] = _p.O.Active("Quest/Quest 5 - Rain-Bat-Spiders/Spiders Wires"),
        };
        bool tv = false;
        try { var s = _p.O.Comp<Location8_TV>("House/Room Infinity/PortativeMonitor/Screen"); tv = s != null && s.TVWork; } catch { }
        d["tv"] = tv;
        writings = 0;
        for (int i = 1; i <= 10; i++) if (_p.O.Active("Quest/Quest 2 - StartNight/SpriteAgain/Sprite Again " + i)) writings++;
        if (_p.O.Active("Quest/Quest 2 - StartNight/Sprite U")) writings++;
        if (_p.O.Active("Quest/Quest 3 - Knifes/Sprite There")) writings++;
        return d;
    }

    private static bool LightChangesAt(int idx) => idx == 3 || idx == 5;

    private int SunPhase()
    {
        try
        {
            var a = _p.O.Comp<Animator>("House/Sun");
            if (a == null) return -2;
            if (!a.isActiveAndEnabled) return -1;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            string clip = ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
            switch (clip)
            {
                case "SunStartMove 1": return 0;
                case "SunStartMove 2": return a.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.5f ? 1 : 2;
                case "SunStartMove 3": return 3;
                default: return -1;
            }
        }
        catch { return -2; }
    }

    private static readonly string[] SunKeys = { null, "loop.light_pink", "loop.light_dusk", "loop.light_night" };

    private void Describe(int idx)
    {
        var now = Snapshot(out int writings);
        string digital = Digital();
        int sun = SunPhase();
        string text;
        if (_prev == null && _firstSaid && Transits == 0)
            text = S("loop.first");
        else
        {
            var changes = new List<string>();
            if (_prev != null)
            {
                if (sun >= 0) { if (sun != _sunSaid && SunKeys[sun] != null) changes.Add(S(SunKeys[sun])); }
                else if (sun == -2 && LightChangesAt(idx)) changes.Add(S("loop.light_change"));
                Flip(changes, now, "light", "loop.light", "loop.dark");
                Flip(changes, now, "rain", "loop.rain", "loop.rain_off");
                Flip(changes, now, "tv", "loop.tv_on", "loop.tv_off");
                Flip(changes, now, "small", "loop.small_here", "loop.small_gone");
                Flip(changes, now, "knives", "loop.knives", null);
                Flip(changes, now, "blood", "loop.blood", null);
                Flip(changes, now, "circles", "loop.circles", null);
                Flip(changes, now, "glass", "loop.window_open", null);
                Flip(changes, now, "cables", "loop.cables", null);
                if (writings > _prevWritings) changes.Add(S("loop.writing"));
            }
            text = changes.Count == 0 ? S("loop.same") : Location8Strings.F("loop.changed", string.Join(", ", changes));
        }
        _prev = now;
        _prevWritings = writings;
        ModLog.Line("LOOP", $"pora dnia za oknami: faza {sun} (opisana wcześniej {_sunSaid})");
        if (sun >= 0) _sunSaid = sun;
        LastSentence = text;
        ModLog.Line("LOOP", $"opis po przejściu (numer {idx}, zegar cyfrowy {digital}): {text}");
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true);
        History.Add(text);
    }

    private void Flip(List<string> changes, Dictionary<string, bool> now, string key, string onKey, string offKey)
    {
        if (_prev == null || !_prev.TryGetValue(key, out bool was) || !now.TryGetValue(key, out bool isNow) || was == isNow) return;
        string k = isNow ? onKey : offKey;
        if (k != null) changes.Add(S(k));
    }

    public void CollectWorldTexts(List<WorldText> list)
    {
        if (Targets.PlayerRoom != "pokoj") return;
        var feet = WorldRefs.FeetOrZero;
        int count = 0;
        GameObject nearest = null;
        float best = float.MaxValue;
        for (int i = 1; i <= 10; i++)
        {
            var go = _p.O.Go("Quest/Quest 2 - StartNight/SpriteAgain/Sprite Again " + i);
            try
            {
                if (go == null || !go.activeInHierarchy) continue;
                count++;
                float d = Vector3.Distance(go.transform.position, feet);
                if (d < best) { best = d; nearest = go; }
            }
            catch { }
        }
        if (nearest != null)
        {
            var pos = nearest.transform.position;
            string where = count > 1 ? Location8Strings.F("sign.places", count) : string.Empty;
            list.Add(new WorldText { Key = "l8:again:" + _p.RoomIndex.ToString(System.Globalization.CultureInfo.InvariantCulture), Prefix = S("sign.prefix"), Text = S("sign.again") + where, Position = pos, Go = nearest, ReadDistance = 8f, StableSeconds = 1.5f });
        }
        AddSign(list, "Quest/Quest 2 - StartNight/Sprite U", "l8:u", "sign.u");
        AddSign(list, "Quest/Quest 3 - Knifes/Sprite There", "l8:there", "sign.there");
    }

    private void AddSign(List<WorldText> list, string path, string key, string textKey)
    {
        var go = _p.O.Go(path);
        try
        {
            if (go == null || !go.activeInHierarchy) return;
            list.Add(new WorldText { Key = key, Prefix = S("sign.prefix"), Text = S(textKey), Position = go.transform.position, Go = go, ReadDistance = 8f });
        }
        catch { }
    }
}
#endif
