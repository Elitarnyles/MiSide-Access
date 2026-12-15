using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location2;

internal sealed class Location2Beats
{
    private readonly Location2Profile _p;
    private float _t0 = -1f;
    private bool _sitting;
    private bool _camLogged;
    private float _portalAt = -1f;
    private int _portalNo;
    private float _lockAt = -1f;
    private float _corridorAt = -1f;
    private bool _wasLook;
    private int _lookNo;
    private bool _takTakSeen;
    private bool _handSeen;
    private bool _animSeen;
    private float _walkSince = -1f;
    private float _animAt = -1f;
    private int _animFrame;
    private float _h0 = -1f;
    private float _hPrev = -1f;

    public Location2Beats(Location2Profile p) { _p = p; }

    public void Reset()
    {
        _t0 = -1f;
        _sitting = false;
        _camLogged = false;
        _portalAt = -1f;
        _portalNo = 0;
        _lockAt = -1f;
        _corridorAt = -1f;
        _wasLook = false;
        _lookNo = 0;
        _takTakSeen = false;
        _handSeen = false;
        _animSeen = false;
        _walkSince = -1f;
        _animAt = -1f;
        _animFrame = 0;
        _h0 = -1f;
        _hPrev = -1f;
#if FULL
        _frontUsable = false;
        _lettersUp = false;
        _charsSeen = false;
#endif
    }

    private static float Now => Time.realtimeSinceStartup;

    private static string S(string key) => Location2Strings.Get(key);

    private static string Dir(string text, GameObject go)
    {
        try { return go != null ? BeatDirection.Apply(text, go.transform.position) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private bool Seen(Vector3 pos, GameObject go, float dist = 8f) =>
        WorldTextWatcher.Readable(new WorldText { Position = pos, Go = go, ReadDistance = dist });

    public void Tick()
    {
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return;
        float now = Now;
        if (_t0 < 0f) _t0 = now;
        var feet = WorldRefs.FeetOrZero;
        string room = Targets.PlayerRoom ?? _p.RoomOf(feet);
        bool animation = false, dontMove = false;
        try { animation = pm.animationRun; dontMove = pm.dontMove; } catch { }

        Opening(now, animation);
        Looks(pm);

        if (!SceneBeats.HasFired("arrow") && GameplayGate.Mode == GameplayMode.Walk && _p.Active("Quests/Quest 1 Start/PointerDoor")
            && Seen(new Vector3(-3.74f, 1.34f, 0.96f), _p.Go("Quests/Quest 1 Start/PointerDoor")))
            SceneBeats.Once("arrow", S("b.arrow"));

        if (_p.Active("Quests/Quest 1 Start/GiveItems")) SceneBeats.Once("outlines", S("b.outlines"));

        if (_p.Active(Location2Profile.Table + "/Portal/PortalStack/ParticleCircle"))
            SceneBeats.Once(_p.Active("Quests/Quest Finish") ? "platform2" : "platform1", Dir(S("b.platform_alive"), _p.Go(Location2Profile.Table + "/Portal/PortalStack/ParticleCircle")));

        Portals(now, dontMove, feet);

        var chibi = _p.Go("House/HouseGame Tamagotchi/House/Bedroom/ChibiAnita");
        if (!SceneBeats.HasFired("figurine") && chibi != null && room == "sypialnia")
        {
            bool alive = false;
            try { var a = chibi.GetComponent<AnitaStatLife>(); alive = a != null && a.enabled && chibi.activeInHierarchy; } catch { }
            if (alive && Seen(chibi.transform.position, chibi)) SceneBeats.Once("figurine", S("b.figurine"));
        }

        Electrical(now);
        Bathroom(now, room);
        CorridorAndKitchen(now, room, feet);

        if (_p.Active("Acts/Act General/Recorder") && room == "salon" && Seen(new Vector3(1.53f, 0.8f, -3.69f), _p.Go("Acts/Act General/Recorder")))
            SceneBeats.Once("recorder", BeatDirection.Apply(S("b.recorder"), new Vector3(1.53f, 0.8f, -3.69f)));
        if (_p.Active("Quests/Quest 5/Flys")) SceneBeats.Once("flies", S("b.flies"));
#if FULL
        FullBeats(room, feet);
#endif
    }

#if FULL
    private bool _frontUsable;
    private bool _lettersUp;
    private bool _charsSeen;

    private void FullBeats(string room, Vector3 feet)
    {
        bool usable = _p.FrontDoorUsable();
        if (usable) _frontUsable = true;
        else if (_frontUsable && _p.FrontDoorTried()) SceneBeats.Once("front_try", S("b.front_try"));

        bool fallen = _p.FridgeLettersFallen();
        if (!fallen && _p.FridgeLetters() != null) _lettersUp = true;
        if (fallen && _lettersUp && !SceneBeats.HasFired("letters_fall") && !SceneBeats.HasFired("letters_fall_sound"))
        {
            var door = _p.Go(Location2Profile.FridgeDoorUp);
            var at = new Vector3(9.4f, 0.1f, -1.35f);
            if (room == "kuchnia" && Seen(new Vector3(9.53f, 1.2f, -1.33f), door, 6f))
            {
                if (MiSideAccess.Game.ListFields.ListShown) SceneBeats.Important("letters_fall", S("b.letters_fall"), valid: LettersOnFloor, explain: false, keyMoment: true);
                else SceneBeats.Once("letters_fall", S("b.letters_fall"));
            }
            else
            {
                SceneBeats.Skip("letters_fall");
                string hour = Geo.HourAt(Geo.HourOf(feet, at, Look.Yaw));
                SceneBeats.Once("letters_fall_sound", Location2Strings.F("b.letters_fall_sound", hour), history: false, valid: A11y.Speech.NoReturn);
            }
        }
        bool charsUsable = CharsUsable();
        if (charsUsable) _charsSeen = true;
        if (charsUsable && MiSideAccess.Game.ListFields.ListShown && SceneBeats.HasFired("letters_fall_sound") && room == "kuchnia" && Seen(new Vector3(9.4f, 0.2f, -1.35f), _p.Go("Quests/Quest 5/InteractiveChars"), 6f))
            SceneBeats.Important("letters_floor", S("b.letters_floor"), valid: LettersOnFloor, explain: false, keyMoment: true);
        if (_charsSeen && !charsUsable && !fallen && (_p.FridgeLetters() ?? string.Empty).Contains("LOVE"))
            SceneBeats.Once("letters_back", S("b.letters_back"));
    }

    private bool CharsUsable()
    {
        try
        {
            var go = _p.Go("Quests/Quest 5/InteractiveChars");
            var oi = go != null && go.activeInHierarchy ? go.GetComponent<ObjectInteractive>() : null;
            return oi != null && oi.enabled && oi.active;
        }
        catch { return false; }
    }

    internal bool LettersOnFloor() => LettersOnFloorRule(CharsUsable(), _charsSeen, _p.FridgeLettersFallen());

    internal static bool LettersOnFloorRule(bool usable, bool usableSeen, bool fallen) => usable || (!usableSeen && fallen);
#endif

    private void Opening(float now, bool animation)
    {
        if (SceneBeats.HasFired("open3")) return;
        if (animation) _animSeen = true;
        if (!animation)
        {
            bool walking = GameplayGate.Mode == GameplayMode.Walk;
            if (!walking) _walkSince = -1f;
            else if (_walkSince < 0f) _walkSince = now;
            if (_animSeen || (walking && now - _walkSince >= 3f))
            {
                SceneBeats.Skip("open1"); SceneBeats.Skip("open2"); SceneBeats.Skip("open3");
                if (!_camLogged)
                {
                    _camLogged = true;
                    ModLog.Line("CAM-Y", $"wysokość kamery nad stopami bez animacji otwarcia: {CameraHeight():F2} m, opisy otwarcia pominięte");
                }
            }
            return;
        }
        if (!_camLogged && !OpeningHeightSettled(now)) return;
        float t = now - _t0;
        if (t >= 0.3f) SceneBeats.Once("open1", string.Format(S("b.open_1"), _sitting ? S("b.open_1_sit") : string.Empty));
        if (t >= 3.8f) SceneBeats.Once("open2", S("b.open_2"));
        if (t >= 6.5f) SceneBeats.Once("open3", string.Format(S("b.open_3"), _sitting ? S("b.open_3_sit") : string.Empty));
    }

    private static float CameraHeight()
    {
        var cam = WorldRefs.Eyes;
        return cam.HasValue ? cam.Value.y - WorldRefs.FeetOrZero.y : -1f;
    }

    private bool OpeningHeightSettled(float now)
    {
        float h = CameraHeight();
        int frame = Time.frameCount;
        if (_animAt < 0f)
        {
            _animAt = now;
            _animFrame = frame;
            _h0 = h;
            _hPrev = h;
            return false;
        }
        bool cut = h > 0f && _h0 > 0f && Mathf.Abs(h - _h0) > 0.05f && Mathf.Abs(h - _hPrev) < 0.02f;
        bool late = now - _animAt >= 0.5f && frame - _animFrame >= 10;
        _hPrev = h;
        if (!cut && !late) return false;
        _camLogged = true;
        _sitting = h > 0f && h < 1.3f;
        ModLog.Line("CAM-Y", $"wysokość kamery nad stopami po ustawieniu przez animację otwarcia: {h:F2} m (w pierwszej klatce animacji {_h0:F2} m, "
            + $"{(cut ? "po cięciu kamery" : "bez cięcia")}, po {now - _animAt:F2} s i {frame - _animFrame} klatkach), siedzi={_sitting}");
        return true;
    }

    private void Looks(PlayerMove pm)
    {
        bool look = GameplayGate.Mode == GameplayMode.Hold && GameplayGate.Reason == "gate.look";
        if (look && !_wasLook)
        {
            _lookNo++;
            Vector3 at = Vector3.zero;
            try { at = pm.lookTarget != null ? pm.lookTarget.position : Vector3.zero; } catch { }
            var screen = _p.PosOf(Location2Profile.Table + "/PortativeMonitor/Screen", new Vector3(-8.53f, 1.18f, 2.76f));
            var scanner = new Vector3(-8.5f, 1.0f, 2.15f);
            string key = Vector3.Distance(at, screen) < 0.6f ? "b.look_screen"
                       : Vector3.Distance(at, scanner) < 0.6f ? "b.look_scanner" : "b.look_other";
            if (at == Vector3.zero) key = "b.look_other";
            SceneBeats.Once("look" + _lookNo, S(key), history: false,
                valid: () => GameplayGate.Mode == GameplayMode.Hold && GameplayGate.Reason == "gate.look");
            GameplayGate.MarkHoldAnnounced();
        }
        _wasLook = look;
    }

    private void Portals(float now, bool dontMove, Vector3 feet)
    {
        bool near = Mathf.Abs(feet.x + 5.58f) < 1.0f && Mathf.Abs(feet.z - 2.38f) < 1.0f;
        if (_portalAt < 0f && dontMove && near && (_p.Active("Quests/Quest 2 Portal/TriggerPortal") || _p.Active("Quests/Quest Finish/TriggerPortal")))
        {
            _portalAt = now;
            _portalNo = _p.Active("Quests/Quest Finish") ? 2 : 1;
            GameplayGate.MarkHoldAnnounced();
        }
        if (_portalAt < 0f) return;
        float t = now - _portalAt;
        if (_portalNo == 1)
        {
            SceneBeats.Once("p1in", S("b.portal_in"));
            if (t >= 3f) SceneBeats.Once("p1hands", S("b.portal_hands"));
            if (t >= 9f)
            {
                if (_p.Active("Acts/Act General/Mita Old") || t >= 9.6f) SceneBeats.Once("p1dark", S("b.portal_dark_plain"));
            }
            if (_p.Active("Quests/Quest 3"))
            {
                SceneBeats.Once("p1light", S("b.light_back"));
                _portalAt = -1f;
            }
        }
        else
        {
            SceneBeats.Once("p2in", S("b.portal2_in"));
            if (t >= 3f) SceneBeats.Once("p2hands", S("b.portal2_hands"));
            if (t >= 4f) SceneBeats.Once("p2bright", S("b.portal2_bright"));
            if (t >= 9f) SceneBeats.Once("p2dark", S("b.portal2_dark"));
        }
    }

    private void Electrical(float now)
    {
        if (!_p.Active("Quests/Quest 3")) return;
        if (!_p.Exists("Quests/Quest 3/Interactive Electrical")) SceneBeats.Once("panel_open", S("b.panel_open"));
        if (SceneBeats.HasFired("panel_open") && _p.Active(Location2Profile.ScreenCanvas + "/LocationReq"))
            SceneBeats.Once("panel_light", S("b.panel_light"));
    }

    private void Bathroom(float now, string room)
    {
        bool tak = _p.Active("Quests/Quest 3/TriggerStopDoorTakTak");
        if (tak) _takTakSeen = true;
        SceneBeats.After("door_shakes", tak && (room == "sypialnia" || room == "łazienka"), 3f, () => S("b.door_shakes"));
        if (_takTakSeen && !tak && SceneBeats.HasFired("door_shakes")) SceneBeats.Once("door_still", S("b.door_still"));

        bool locked = false;
        try
        {
            var door = _p.Go("House/HouseGame Tamagotchi/House/DoorPhysic Bedroom-Toilet")?.GetComponent<ObjectDoor>();
            locked = door != null && door.lockDoor;
        }
        catch { }
        if (locked && _lockAt < 0f) _lockAt = now;
        if (locked && room == "łazienka") SceneBeats.Once("door_shut", S("b.door_shut"));
        if (_lockAt > 0f && now - _lockAt >= 2.1f && room == "łazienka") SceneBeats.Once("toilet_light", S("b.toilet_light"));
        if (_p.Active("Quests/Quest 3/Interactive ScarfBatary") && room == "łazienka") SceneBeats.Once("cabinet", Dir(S("b.cabinet_open"), _p.Go("Quests/Quest 3/Interactive ScarfBatary")));
    }

    private void CorridorAndKitchen(float now, string room, Vector3 feet)
    {
        bool corridor = _p.CorridorOn;
        if (corridor && _corridorAt < 0f) _corridorAt = now;
        if (corridor && now - _corridorAt >= 0.6f && room == "łazienka") SceneBeats.Once("door_ajar", S("b.door_ajar"));
        if (corridor && room == "korytarz")
        {
            SceneBeats.Once("corridor", S("b.corridor"));
            if (_p.Active("Acts/Act General/Mita Old")) SceneBeats.Once("corridor_girl", Dir(S("b.corridor_girl"), _p.Go("Acts/Act General/Mita Old")));
            if (SceneBeats.HasFired("corridor_girl") && !_p.Active("Acts/Act General/Mita Old")) SceneBeats.Once("corridor_hide", S("b.corridor_hide"));
            if (feet.x >= -1f) SceneBeats.Once("corridor_end", S("b.corridor_end"));
        }

        var hand = _p.Go("Quests/Quest 4 Corridor/MitasHand");
        if (hand != null && hand.activeInHierarchy && room == "kuchnia" && Seen(new Vector3(8.96f, 1.37f, -3.15f), hand))
        {
            _handSeen = true;
            SceneBeats.Once("hand", BeatDirection.Apply(S("b.hand"), hand.transform.position));
        }
        if (_handSeen && (hand == null || !hand.activeInHierarchy)) SceneBeats.Once("hand_gone", S("b.hand_gone"));
    }
}
