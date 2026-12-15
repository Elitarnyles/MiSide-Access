#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location8;

internal sealed class Location8Beats
{
    private readonly Location8Profile _p;

    public Location8Beats(Location8Profile p) { _p = p; }

    private static string S(string key) => Location8Strings.Get(key);

    private const string LightA = "House/Room Infinity/Point Light A";
    private const string LightB = "House/Room Infinity/Point Light B";
    private const string Ceiling = "Quest/Quest 4 - LightOff/HeadCrawlerTinyLegs";
    private const string Screamer = "Quest/Quest 4 - LightOff/ScreamerSpider";
    private static readonly string[] ScreamerHeads = { Screamer + "/HeadCrawlerTinyLegs Forward", Screamer + "/HeadCrawlerTinyLegs Back" };
    private const string BatZone = "Quest/Quest 5 - Rain-Bat-Spiders/TriggerBat";
    private const string Blood = "Quest/Quest 3 - Knifes/Blood";
    private const string Tv = "House/Room Infinity/PortativeMonitor/Screen";
    private const string TvScreen = "House/Room Infinity/PortativeMonitor/InterfaceScreen";
    private const string TvRelease = "House/Room Infinity/PortativeMonitor/InterfaceScreen/Canvas/LocationRelease";
    internal const string TvClock = "House/Room Infinity/PortativeMonitor/InterfaceScreen/Canvas/LocationClock";
    private const string ExitDoorAnim = "House/Room Infinity/DoorExit";
    private const string Curve = "Quest/Quest 7 - MitaTakePlayer/Corridor Curve 1";
    private const string Help = "Quest/Quest 7 - MitaTakePlayer/Corridor Curve Finish/Interactive MitaHelp";
    private const string FinishRoom = "Quest/Quest 7 - MitaTakePlayer/RoomFinish";
    private const string FinishDoor = FinishRoom + "/DoorExit/DoorPhysic Exit";
    private const string Glass1 = "House/Room Infinity/InfinityRoom/Windows/Glass 1";
    private const string Giant = "Quest/Quest 8 - Finish/CutScene NextScene/MitaGigant/MitaPerson Mita/Body";

    private static readonly string[] Spiders =
    {
        "Quest/Quest 5 - Rain-Bat-Spiders/Spiders Wires/TriggerKick Spider1",
        "Quest/Quest 5 - Rain-Bat-Spiders/Spiders Wires/TriggerKick Spider2",
        "Quest/Quest 5 - Rain-Bat-Spiders/Spiders Wires/TriggerKick Spider3",
    };

    private bool? _lights, _hand, _ceiling, _batZone, _blood, _tv, _screen, _release, _curve, _help, _finish, _window, _lookBack, _glass, _giant;
    private readonly bool?[] _spiders = new bool?[3];
    private bool _lightsEverOn;
    private bool _curveSeen;
    private float _releaseAt = -1f;
    private float _clipAt = float.NegativeInfinity;

    public void Reset()
    {
        _lights = _hand = _ceiling = _batZone = _blood = _tv = _screen = _release = _curve = _help = _finish = _window = _lookBack = _glass = _giant = null;
        for (int i = 0; i < _spiders.Length; i++) _spiders[i] = null;
        _lightsEverOn = false;
        _curveSeen = false;
        _releaseAt = -1f;
        _clipAt = float.NegativeInfinity;
    }

    private static string Dir(string text, GameObject go)
    {
        try { return go != null ? BeatDirection.Apply(text, go.transform.position) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private string ClipOf(string path)
    {
        try
        {
            var a = _p.O.Comp<Animator>(path);
            if (a == null || !a.isActiveAndEnabled) return null;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            return ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
        }
        catch { return null; }
    }

    private static bool Flip(ref bool? was, bool now, bool to)
    {
        bool hit = was.HasValue && was.Value != now && now == to;
        was = now;
        return hit;
    }

    private string RoomKey => _p.RoomIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private void Beat(string id, string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        SceneBeats.Once(id, text);
    }

    public void Tick()
    {
        string room = Targets.PlayerRoom;
        bool inLoop = room == "pokoj" || room == "zakrety";

        bool lights = _p.O.Active(LightA) || _p.O.Active(LightB);
        bool? wasLights = _lights;
        if (Flip(ref _lights, lights, false) && inLoop)
        {
            if (!SceneBeats.HasFired("l8.window_crash")) Beat("l8.dark." + RoomKey, S("b.dark"));
            _p.Loop.Seen("light", false);
        }
        if (wasLights.HasValue && !wasLights.Value && lights && inLoop)
        {
            Beat("l8.light." + RoomKey, S(_lightsEverOn ? "b.light_back" : "b.light_on"));
            _p.Loop.Seen("light", true);
        }
        if (lights) _lightsEverOn = true;

        bool hand = false;
        try { hand = Darkness.HandLight(); } catch { }
        if (Flip(ref _hand, hand, true) && inLoop) Beat("l8.flashlight." + RoomKey, S("b.flashlight"));

        bool ceiling = _p.O.Active(Ceiling);
        if (Flip(ref _ceiling, ceiling, false) && room == "pokoj") Beat("l8.ceiling_gone", S("b.spider_gone"));

        float now = Time.realtimeSinceStartup;
        bool clips = now - _clipAt >= 0.1f;
        if (clips) _clipAt = now;

        if (clips && room == "pokoj" && !SceneBeats.HasFired("l8.screamer") && _p.O.Active(Screamer))
            foreach (var h in ScreamerHeads)
                if (ClipOf(h) == "SpiderScreamer") { Beat("l8.screamer", S("b.screamer")); break; }

        bool blood = _p.O.Active(Blood);
        if (Flip(ref _blood, blood, true) && room == "pokoj") { Beat("l8.blood", S("b.blood")); _p.Loop.Seen("blood", true); }

        bool batZone = _p.O.ZoneArmed(BatZone);
        if (Flip(ref _batZone, batZone, false) && room == "pokoj") { Beat("l8.bat_fall", S("b.bat_fall")); _p.Loop.Seen("glass", true); }

        for (int i = 0; i < Spiders.Length; i++)
            if (Flip(ref _spiders[i], _p.OiLive(Spiders[i]), false) && room == "pokoj") Beat("l8.kick." + (i + 1), S("b.kick"));

        bool tv = false;
        try { var sc = _p.O.Comp<Location8_TV>(Tv); tv = sc != null && sc.TVWork; } catch { }
        bool? wasTv = _tv;
        if (Flip(ref _tv, tv, true) && room == "pokoj") { Beat("l8.tv_on." + RoomKey, Dir(S("b.tv_on"), _p.O.Go(Tv))); _p.Loop.Seen("tv", true); }
        else if (wasTv.HasValue && wasTv.Value && !tv && room == "pokoj") { Beat("l8.tv_off." + RoomKey, Dir(S("b.tv_off"), _p.O.Go(Tv))); _p.Loop.Seen("tv", false); }
        bool screen = _p.O.Active(TvScreen) && _p.O.Active(TvClock);
        if (Flip(ref _screen, screen, true) && room == "pokoj" && !_p.Clock.Active) Beat("l8.tv_screen", WithTexts(S("b.tv_screen"), TvClock));
        bool release = _p.O.Active(TvRelease);
        if (Flip(ref _release, release, true) && room == "pokoj") { Beat("l8.tv_release", WithTexts(S("b.tv_release"), TvRelease)); _releaseAt = now; }

        if (clips && _releaseAt >= 0f && now - _releaseAt < 10f && room == "pokoj" && !SceneBeats.HasFired("l8.small_door") && ClipOf(ExitDoorAnim) == "DoorExit MitaClose")
            Beat("l8.small_door", Dir(S("b.small_door"), _p.O.Go(Location8Profile.ExitDoor)));

        if (clips && room == "pokoj" && _p.Grab.Count >= 1 && !SceneBeats.HasFired("l8.red_light") && ClipOf(LightA) == "LightRed")
            Beat("l8.red_light", S("b.red_light"));

        bool curve = _p.O.Active(Curve);
        if (Flip(ref _curve, curve, true)) _curveSeen = true;
        if (curve && _curveSeen && !SceneBeats.HasFired("l8.corridor") && !_p.Grab.Holding && (hand || room == "zakrety"))
            Beat("l8.corridor", S("b.corridor"));

        if (Flip(ref _help, _p.OiLive(Help), false) && room == "zakrety") Beat("l8.help", S("b.help"));
        if (Flip(ref _finish, _p.O.Active(FinishRoom), true)) Beat("l8.back", Dir(S("b.back"), _p.O.Go(FinishDoor)));

        if (Flip(ref _lookBack, _p.OiLive(Location8Profile.LookBack), false) && room == "pokoj") Beat("l8.look_back." + RoomKey, S("b.look_back"));
        if (Flip(ref _window, _p.OiLive(Location8Profile.WindowPath), false)) Beat("l8.window", S("b.window_push"));
        if (Flip(ref _glass, _p.O.Active(Glass1), false) && SceneBeats.HasFired("l8.window")) Beat("l8.window_crash", S("b.window_broke"));
        if (Flip(ref _giant, _p.O.Active(Giant), true)) Beat("l8.giant", S("b.giant"));
    }

    internal string WithTexts(string text, string path)
    {
        try
        {
            var go = _p.O.Go(path);
            if (go == null) return text;
            var parts = new List<string>();
            foreach (var t in go.GetComponentsInChildren<UnityEngine.UI.Text>(false))
            {
                if (t == null || !t.enabled) continue;
                string s = UI.UiText.Collapse(t.text ?? string.Empty);
                if (s.Length > 0 && !UI.UiText.IsMissingTranslation(s)) parts.Add(s);
            }
            ModLog.Line("L8", $"napisy na ekranie telewizora ({path}): {(parts.Count == 0 ? "brak" : string.Join(" / ", parts))}");
            if (parts.Count == 0) return text;
            var joined = new System.Text.StringBuilder(parts[0]);
            for (int i = 1; i < parts.Count; i++) joined.Append(EndsSentence(parts[i - 1]) ? " " : ". ").Append(parts[i]);
            string said = Location8Strings.F("b.tv_text", text, joined.ToString());
            if (EndsSentence(parts[parts.Count - 1]) && said.EndsWith(".", StringComparison.Ordinal) && said.Length > 1 && EndsSentence(said.Substring(0, said.Length - 1)))
                said = said.Substring(0, said.Length - 1);
            return said;
        }
        catch { return text; }
    }

    private static bool EndsSentence(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        char c = s[s.Length - 1];
        return c == '.' || c == '!' || c == '?' || c == '…';
    }
}
#endif
