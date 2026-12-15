using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.House;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location3;

internal sealed class Location3Beats
{
    private readonly Location3Profile _p;
    private float _t0 = -1f;
    private bool _camLogged;
    private bool _wasLook;
    private int _lookNo;
    private bool _standSeen;
    private float _ringAt = -1f;
    private bool _q3Line2Seen;
    private bool _badLine2Seen;
    private float _nextArmedAt = -1f;
    private bool _showMeetArmed;
    private float _fallAt = -1f;
    private float _approachLineAt = float.NegativeInfinity;
    private Vector3? _mitaPrev;
    private float _mitaPrevAt;
    private float _mitaSpeed;
    private float _mitaMovingSince = -1f;
    private float _ventFallAt = -1f;
    private bool _ventZoneArmed;

    public Location3Beats(Location3Profile p) { _p = p; }

    public bool Smiled { get; private set; }

    public bool SauceDone { get; private set; }

    public void Reset()
    {
        _t0 = -1f;
        _camLogged = false;
        _wasLook = false;
        _lookNo = 0;
        _standSeen = false;
        _ringAt = -1f;
        _q3Line2Seen = false;
        _badLine2Seen = false;
        _nextArmedAt = -1f;
        _showMeetArmed = false;
        _fallAt = -1f;
        _approachLineAt = float.NegativeInfinity;
        _mitaPrev = null;
        _mitaSpeed = 0f;
        _mitaMovingSince = -1f;
        _ventFallAt = -1f;
        _ventZoneArmed = false;
        _showMeetAt = -1f;
        Smiled = false;
        SauceDone = false;
#if FULL
        _specsT = null;
        _specsOnMita = false;
        _specsAwayLogged = false;
        _heartsOn = false;
        _nodSeen.Clear();
        _tv3At = -1f;
#endif
    }

    private static float Now => Time.realtimeSinceStartup;

    private static string S(string key) => Location3Strings.Get(key);

    private static string Dir(string text, GameObject go)
    {
        try { return go != null ? BeatDirection.Apply(text, go.transform.position) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private static string Dir(string text, Vector3? at)
    {
        try { return at.HasValue ? BeatDirection.Apply(text, at.Value) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private bool Seen(Vector3 pos, GameObject go, float dist = 8f) =>
        WorldTextWatcher.Readable(new WorldText { Position = pos, Go = go, ReadDistance = dist });

    private bool MitaInView => CharacterSight.InView("mita");

    private Vector3? MitaFeet()
    {
        var go = _p.Go(Location3Profile.MitaBody);
        try { return go != null && go.activeInHierarchy ? go.transform.position : (Vector3?)null; } catch { return null; }
    }

    private static string HourOf(Vector3 at) => Geo.HourAt(Geo.HourOf(WorldRefs.FeetOrZero, at, Look.Yaw));

    private const float HearDistance = 10f;

    private void MitaAct(string id, Func<string> inView, string soundKey, bool pending, string why)
    {
        if (SceneBeats.HasFired(id)) return;
        if (MitaInView)
        {
            SceneBeats.Once(id, inView());
            CharacterSight.NoteDescribed("mita");
            return;
        }
        SceneBeats.Skip(id);
        var f = MitaFeet();
        bool heard = soundKey != null && f.HasValue && Flat(f.Value, WorldRefs.FeetOrZero) <= HearDistance;
        ModLog.Line("BEAT", $"{id}: poza kadrem{(heard ? ", słychać" : string.Empty)}{(pending ? ", czynność przy zobaczeniu" : string.Empty)}");
        if (heard) SceneBeats.Once(id + "_sound", Location3Strings.F(soundKey, HourOf(f.Value)), history: false, valid: A11y.Speech.NoReturn);
        if (pending) CharacterSight.Show("mita", null, why);
    }

    public bool ShowingMeet => _showMeetAt > 0f && Now - _showMeetAt < 15f;
    private float _showMeetAt = -1f;

    public void Tick()
    {
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return;
        float now = Now;
        if (_t0 < 0f) _t0 = now;
        var feet = WorldRefs.FeetOrZero;
        string room = Targets.PlayerRoom ?? _p.RoomOf(feet);
        TrackMita(now);

        Opening(now);
        Looks(pm, now);
        Greeting(room);
        Bedroom(room);
        Standing();
        Addon(now, room);
        Kitchen(now, room);
        Bathroom(now);
        Dinner(now, room);
        Fall(now);
        if (_p.Active(Location3Profile.Q7)) SceneBeats.Once("dark", S("b.dark"));
        Ducks(room);
#if FULL
        FullBeats();
#endif

        _p.Cut.Tick();
        _p.Vent.Tick();
        _p.Led.Tick();
    }

    private void TrackMita(float now)
    {
        var f = MitaFeet();
        if (!f.HasValue) { _mitaPrev = null; _mitaSpeed = 0f; _mitaMovingSince = -1f; return; }
        if (!_mitaPrev.HasValue) { _mitaPrev = f; _mitaPrevAt = now; return; }
        float dt = now - _mitaPrevAt;
        if (dt < 0.25f) return;
        var a = f.Value; var b = _mitaPrev.Value;
        float d = new Vector2(a.x - b.x, a.z - b.z).magnitude;
        _mitaSpeed = d > 1.5f ? 0f : d / dt;
        _mitaPrev = f;
        _mitaPrevAt = now;
        if (_mitaSpeed > 0.3f) { if (_mitaMovingSince < 0f) _mitaMovingSince = now; }
        else _mitaMovingSince = -1f;
    }

    private bool MitaWalkingFor(float seconds) => _mitaMovingSince >= 0f && Now - _mitaMovingSince >= seconds;

    private void Opening(float now)
    {
        if (!_camLogged && now - _t0 > 0.2f)
        {
            _camLogged = true;
            var cam = WorldRefs.Eyes;
            var f = WorldRefs.FeetOrZero;
            ModLog.Line("CAM-Y", $"wysokość kamery nad stopami na starcie: {(cam.HasValue ? cam.Value.y - f.y : -1f):F2} m");
        }
        if (!_p.Active(Location3Profile.Q1)) { SceneBeats.Skip("open"); SceneBeats.Skip("noise"); return; }
        if (now - _t0 >= 0.3f) SceneBeats.Once("open", S("b.open"));
        if (now - _t0 >= 0.6f) SceneBeats.Once("noise", S("b.noise"), history: false, valid: () => Now - _t0 < 4f);
    }

    private void Looks(PlayerMove pm, float now)
    {
        bool look = GameplayGate.Mode == GameplayMode.Hold && GameplayGate.Reason == "gate.look";
        if (look && !_wasLook)
        {
            _lookNo++;
            if ((_ventFallAt > 0f && now - _ventFallAt < 2f) || ChoiceReader.Open)
            {
                GameplayGate.MarkHoldAnnounced();
                ModLog.Line("BEAT", $"look{_lookNo}: obrót wzroku opisany gdzie indziej");
            }
        }
        _wasLook = look;
    }

    private void Greeting(string room)
    {
        if (!_p.Active(Location3Profile.Q1)) return;
        if (!SceneBeats.HasFired("hello"))
        {
            var mv = _p.O.Comp<Mesh_VisibleEvents>(Location3Profile.Q1 + "/Times/Time MitaHello");
            bool used = false;
            try { used = mv != null && mv.enterUse; } catch { }
            if (used) SceneBeats.Once("hello", S("b.hello"));
        }
        if (_p.Active(Location3Profile.Q1 + "/Times/Time MitaRotateToMeh"))
        {
            MitaAct("points", () =>
            {
                var device = _p.O.PosOf(Location3Profile.MonitorScreen, new Vector3(-8.53f, 1.18f, 2.76f));
                return Location3Strings.F("b.points_device", HourOf(device));
            }, null, pending: true, why: "gest");
        }
        if (_p.Active(Location3Profile.Q1 + "/Times/Time GoToSit"))
            MitaAct("gosit", () => S("b.goes_sit"), "b.goes_sit_sound", pending: true, why: "idzie do biurka");
    }

    private void Bedroom(string room)
    {
        if (!_p.Active(Location3Profile.Q2)) return;
        if (_p.MitaTalkable && _p.Active(Location3Profile.MitaIcon) && MitaInView)
            SceneBeats.Once("icon", S("b.question_icon"));
        if (_p.Active(Location3Profile.Q2 + "/Time MitaYawns/Time MitaYawnsPlay"))
            MitaAct("yawn", () => S("b.yawn"), "b.yawn_sound", pending: false, why: "ziewa");
        if (_p.Active(Location3Profile.Q2 + "/Canvas TalkStory"))
            SceneBeats.Once("talkstory", S("b.talk_story"), history: false);
    }

    private void Standing()
    {
        if (!_p.Active(Location3Profile.Q2)) return;
        bool stand = _p.Exists(Location3Profile.MitaStand);
        if (stand) { _standSeen = true; return; }
        if (!_standSeen || SceneBeats.HasFired("stands")) return;
        SceneBeats.Once("stands", Dir(S("b.stands"), MitaFeet()));
        CharacterSight.NoteDescribed("mita");
        _approachLineAt = Mathf.Max(_approachLineAt, ReactionWatcher.LastUseAt);
    }

    private void Addon(float now, string room)
    {
        const string tv = Location3Profile.Addon + "/Animations/Television/Channels/Channel ";
        if (room == "salon")
        {
            if (_p.Active(tv + "1")) SceneBeats.Once("tv1", S("b.tv1"));
            if (_p.Active(tv + "2")) SceneBeats.Once("tv2", S("b.tv2"));
            if (_p.Active(tv + "3")) SceneBeats.Once("tv3", S("b.tv3"));
            if (_p.Active(Location3Profile.Addon + "/Animations/Smartphone/Smartphone/Canvas")) SceneBeats.Once("photo", S("b.photo"));
#if FULL
            if (_p.Active(tv + "0")) SceneBeats.Once("tv_on", S("b.tv_on"));
            if (!_p.Active(tv + "3")) _tv3At = -1f;
            else if (_tv3At < 0f) _tv3At = now;
            if (_tv3At >= 0f && now - _tv3At >= 4f) SceneBeats.Once("tv3_fall", S("b.tv3_fall"), maxReturns: 0);
            if (_p.Active(tv + "3/Mita")) SceneBeats.Once("juice_tv", S("b.juice_from_tv"));
#endif
        }
        if (room == "łazienka" && !SceneBeats.HasFired("mirror") && _p.Active(Location3Profile.Addon + "/Animations/Mirror") && _p.Active(HouseCommon.Toilet + "/MirrorToilet"))
            SceneBeats.Once("mirror", Dir(S("b.mirror"), _p.Go(HouseCommon.Toilet + "/MirrorToilet")));
#if FULL
        SpecsFull();
#else
        if (_p.Active(Location3Profile.Addon + "/Dialogues/Dialogue Mita/Dialogue Glasses/DMita 5 Y"))
            SceneBeats.Once("glasses", S("b.glasses"));
#endif

        if (_p.Active(Location3Profile.Q2) && !_p.Exists(Location3Profile.MitaStand))
        {
            float used = ReactionWatcher.LastUseAt;
            float last = Dialogue3DReader.LastAt;
            if (used > _approachLineAt && Dialogue3DReader.LastTheme == 3 && last >= used && now - last >= 1.5f && MitaWalkingFor(0.3f))
            {
                var f = MitaFeet();
                if (f.HasValue && Flat(f.Value, WorldRefs.FeetOrZero) > 1.3f)
                {
                    _approachLineAt = used;
                    ModLog.Line("BEAT", "approach: po użyciu rzeczy i kwestii gracza postać podchodzi");
                    SceneBeats.Once("approach" + used.ToString("F1"), S("b.approaches"), history: false, valid: () => MitaWalkingFor(0f));
                }
            }
        }
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private void Kitchen(float now, string room)
    {
        if (!_p.Active(Location3Profile.Q3)) return;
        if (_ringAt < 0f) _ringAt = now;

        if (!SceneBeats.HasFired("doorsound") && now - _ringAt < 4f)
        {
            var src = _p.O.Comp<AudioSource>(HouseCommon.H + "DoorPhysic Kitchen-Main/Handler");
            bool playing = false;
            try { playing = src != null && src.isPlaying; } catch { }
            if (playing)
            {
                ModLog.Line("BEAT", "doorsound: dźwięk drzwi kuchni gra");
                SceneBeats.Once("doorsound", Location3Strings.F("b.kitchen_door_sound", HourOf(new Vector3(5.15f, 1.0f, 0.6f))), history: false);
            }
        }

        if (_p.Active(Location3Profile.Q3 + "/Time MitaEnterKitchen"))
            MitaAct("enter", () => S("b.enters_kitchen"), "b.enters_kitchen_sound", pending: true, why: "weszła do kuchni");

        if (_p.Active(Location3Profile.Cooking) && room == "kuchnia"
            && Seen(new Vector3(7.0f, 0.95f, -2.3f), _p.Go(HouseCommon.Kitchen + "/Kitchen CutBoard")))
            SceneBeats.Once("cookset", S("b.cooking_set"));

        if (_p.Active(Location3Profile.Q3 + "/3D Text 2")) _q3Line2Seen = true;
        if (_q3Line2Seen && !_p.Exists(Location3Profile.Q3 + "/3D Text 2") && !SceneBeats.HasFired("tostove")
            && !_p.Active(Location3Profile.LookCarrot) && MitaWalkingFor(0.4f))
        {
            var f = MitaFeet();
            if (f.HasValue) MitaAct("tostove", () => Location3Strings.F("b.to_stove", HourOf(f.Value)), "b.steps_sound", pending: false, why: "idzie");
        }

        if (_p.Active(Location3Profile.LookCarrot))
        {
            if (!SceneBeats.HasFired("carrot"))
            {
                var board = _p.O.PosOf(HouseCommon.Kitchen + "/Kitchen CutBoard", new Vector3(7.0f, 0.95f, -2.3f));
                SceneBeats.Once("carrot", Dir(S("b.shows_carrot"), board));
                CharacterSight.NoteDescribed("mita");
            }
            else if (CharacterSight.InViewFor("mita") >= 12f && !CharacterSight.IsPending("mita"))
                SceneBeats.Once("carrot2", S("b.still_carrot"), history: false, valid: () => _p.Active(Location3Profile.LookCarrot));
        }
    }

    private void Bathroom(float now)
    {
        if (!_p.Active(Location3Profile.Q4)) return;
        bool zone = _p.O.ZoneArmed(Location3Profile.Q4 + "/TriggerVentil");
        if (zone) _ventZoneArmed = true;
        bool fell = (_ventZoneArmed && !zone) || _p.Active(Location3Profile.Q4 + "/Animation Vent");
        if (fell && !SceneBeats.HasFired("ventfall"))
        {
            _ventFallAt = now;
            SceneBeats.Once("ventfall", S("b.vent_falls"));
            GameplayGate.MarkHoldAnnounced();
        }
#if FULL
        if (PlayerClip() == "Player CloseVentil") SceneBeats.Once("vent_close", S("b.vent_close"));
#endif
    }

    private void Dinner(float now, string room)
    {
        if (!_p.Active(Location3Profile.Q5)) return;

        const string meet = Location3Profile.Q5 + "/MitaShowMeet/Trigger Enter Kitchen";
        bool armed = _p.O.ZoneArmed(meet);
        if (armed) _showMeetArmed = true;
        else if (_showMeetArmed && !SceneBeats.HasFired("showmeet"))
        {
            _showMeetAt = now;
            MitaAct("showmeet", () => S("b.show_meet"), null, pending: true, why: "gest");
        }
#if FULL
        if (PlayerClip() == "Player StartSit") SceneBeats.Once("food", S("b.food"));
#endif

        if (_p.Active("CutScenes/Animaiton Sous And Scissors")) { SauceDone = true; SceneBeats.Once("sauce", S("b.sauce")); }
        if (_p.Active(Location3Profile.Q5 + "/CanvasEat")) SceneBeats.Once("eat", S("b.eat"));
        if (_p.O.ZoneArmed(Location3Profile.Q5 + "/TriggerDrop Plate")) SceneBeats.Once("standplate", S("b.stand_plate"));

        bool next = _p.O.ZoneArmed(Location3Profile.Q5 + "/TriggerNext Quest");
        if (next)
        {
            if (_nextArmedAt < 0f) _nextArmedAt = now;
            SceneBeats.Once("dropplate", S("b.drop_plate"));
            const string bad2 = Location3Profile.Q5 + "/Dialogue Player Bad/DPlayer 2";
            if (_p.Active(bad2)) _badLine2Seen = true;
            bool linesDone = (_badLine2Seen && !_p.Exists(bad2)) || now - _nextArmedAt >= 10f;
            if (linesDone && !SceneBeats.HasFired("smile"))
            {
                Smiled = true;
                SceneBeats.Once("smile", Dir(S("b.smiles"), MitaFeet()));
                CharacterSight.NoteDescribed("mita");
            }
        }
    }

    private void Fall(float now)
    {
        if (!_p.Active(Location3Profile.Q6)) return;
        if (_fallAt < 0f) _fallAt = now;
        SceneBeats.Once("fall", S("b.fall"));
        if (now - _fallAt >= 3.6f && _p.Active(Location3Profile.MitaBody) && SceneBeats.Once("kneel", S("b.kneels")))
            CharacterSight.NoteDescribed("mita");
#if FULL
        string clip = PlayerClip();
        SceneBeats.After("mirror_stand", clip == "Player StandMirror", 1.1f, () => S("b.mirror_stand"));
        if (clip == "Player EatPils") SceneBeats.Once("pills", S("b.pills"));
#endif
    }

#if FULL

    private Transform _specsT;
    private bool _specsOnMita;
    private bool _specsAwayLogged;
    private bool _heartsOn;
    private readonly HashSet<string> _nodSeen = new();
    private float _tv3At = -1f;

    private static string PlayerClip()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
            return a?.animationStart?.name;
        }
        catch { return null; }
    }

    private static readonly string[] NodLines =
    {
        Location3Profile.Q1 + "/3D Text 9",
        Location3Profile.Q5 + "/Dialogue Before Eat/Dialogue 1/Mita 4",
        Location3Profile.Q5 + "/Dialogue Before Eat/Dialogue 4/Player 7",
        Location3Profile.Addon + "/Dialogues/Dialogue Mita/Dialogue AddCloth/DMita 5",
        Location3Profile.Addon + "/Dialogues/Dialogue Mita/Dialogue Exit/DMita 2",
        Location3Profile.Addon + "/Dialogues/Dialogue Player/Dialogue Monitor/DPlayer 2",
        Location3Profile.Addon + "/Dialogues/Dialogue Player/Dialogue PC/DPlayer 2",
        Location3Profile.Addon + "/Dialogues/Dialogue Player/Dialogue Smartphone/DPlayer 12",
    };

    private const string WindowsTurn = Location3Profile.Q5 + "/Times/Mita Поварачивается на окна";
    private const string SaucePlayer = "CutScenes/Animaiton Sous And Scissors Player";
    private const string HeartsView = "Acts/HeartNeon Effect";
    private const string HeartsEye = Location3Profile.MitaBody + "/Armature/Hips/Spine/Chest/Neck2/Neck1/Head/Left Eye/HeartNeon";

    private Transform SpecsT()
    {
        try { if (_specsT != null && WorldRefs.Alive(_specsT)) return _specsT; } catch { }
        _specsT = FindSpecs(_p.Go(SpecsAct)) ?? FindSpecs(_p.Go(Location3Profile.Mita));
        return _specsT;
    }

    private const string SpecsAct = "Acts/Act General/Mita TakeGlasses";
    private const string SpecsHome = SpecsAct + "/Position Glasses";

    private static Transform FindSpecs(GameObject root)
    {
        if (root == null) return null;
        try
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name.EndsWith("sGlasses", StringComparison.Ordinal)) return t;
        }
        catch { }
        return null;
    }

    private void SpecsFull()
    {
        var g = SpecsT();
        var mita = _p.Go(Location3Profile.Mita);
        if (g == null || mita == null) return;
        bool on, home;
        try
        {
            if (!g.gameObject.activeInHierarchy || !mita.activeInHierarchy) return;
            on = g.IsChildOf(mita.transform);
            var h = _p.Go(SpecsHome);
            home = h != null && g.IsChildOf(h.transform);
        }
        catch { return; }
        if (on && !_specsOnMita) MitaAct("specs_on", () => S("b.specs_take"), "b.specs_sound", pending: false, why: "okulary");
        if (!on && _specsOnMita && !home)
        {
            if (!_specsAwayLogged)
            {
                _specsAwayLogged = true;
                string parent;
                try { parent = g.parent != null ? g.parent.name : "brak"; } catch { parent = "?"; }
                ModLog.Line("BEAT", $"specs_off: okulary poza postacią, nie na komodzie (rodzic {parent}), zdanie czeka");
            }
            return;
        }
        if (!on && _specsOnMita) MitaAct("specs_off", () => S("b.specs_drop"), "b.specs_sound", pending: false, why: "okulary");
        _specsOnMita = on;
    }

    private void FullBeats()
    {
        foreach (var path in NodLines)
        {
            if (_p.Active(path)) { _nodSeen.Add(path); continue; }
            if (!_nodSeen.Contains(path)) continue;
            _nodSeen.Remove(path);
            string id = "nod:" + path;
            if (SceneBeats.HasFired(id)) continue;
            if (MitaInView) { SceneBeats.Once(id, S("b.nod"), history: false, valid: A11y.Speech.NoReturn); CharacterSight.NoteDescribed("mita"); }
            else { SceneBeats.Skip(id); ModLog.Line("BEAT", id + ": poza kadrem"); }
        }

        if (_p.Active(WindowsTurn)) MitaAct("windows", () => S("b.turns_windows"), null, pending: false, why: "okna");

        if (_p.Active(SaucePlayer)) SceneBeats.Once("sauce_player", S("b.sauce_player"));

        bool hearts = _p.Active(HeartsView);
        if (hearts)
        {
            try { var ps = _p.Go(HeartsView + "/HeartNeon")?.GetComponent<ParticleSystem>(); if (ps != null && !ps.isPlaying && _heartsOn) hearts = false; } catch { }
        }
        if (hearts && !_heartsOn) SceneBeats.Once("hearts", S("b.hearts"));
        if (hearts && _p.Active(HeartsEye) && MitaInView) SceneBeats.Once("hearts_eyes", S("b.hearts_eyes"));
        if (!hearts && _heartsOn) SceneBeats.Once("hearts_gone", S("b.hearts_gone"));
        _heartsOn = hearts;
    }
#endif

    private void Ducks(string room)
    {
        const string duck = HouseCommon.Kitchen + "/BathDuck 2";
        if (room == "kuchnia" && _p.Active(duck) && Seen(new Vector3(6.84f, 2.75f, -2.43f), _p.Go(duck)))
            SceneBeats.Once("duck2", S("b.duck_kitchen"));
    }
}
