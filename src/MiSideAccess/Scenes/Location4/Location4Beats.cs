using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.House;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location4;

internal sealed class Location4Beats
{
    private readonly Location4Profile _p;
    private float _t0 = -1f;
    private bool _handsLogged;
    private bool _entryArmed, _entryFired;
    private bool _wasDark, _darkPlayer;
    private bool _wasTv, _tvOnSaid;
    private bool _wasCards, _gameStopSeen;
    private float _approachLineAt = float.NegativeInfinity;
    private Vector3? _mitaPrev;
    private float _mitaPrevAt, _mitaMovingSince = -1f;
    private int _shadowNo;
    private bool _shadowPrev;
    private string _lastRoom;
    private bool _salonSeen;
    private float _finalClickAt = -1f;

    public Location4Beats(Location4Profile p) { _p = p; }

    public void Reset()
    {
        _t0 = -1f;
        _handsLogged = false;
        _entryArmed = _entryFired = false;
        _wasDark = _darkPlayer = false;
        _wasTv = _tvOnSaid = false;
        _wasCards = _gameStopSeen = false;
        _approachLineAt = float.NegativeInfinity;
        _mitaPrev = null;
        _mitaMovingSince = -1f;
        _shadowNo = 0;
        _shadowPrev = false;
        _lastRoom = null;
        _salonSeen = false;
        _finalClickAt = -1f;
        _glasses = null;
        _glassesLooked = false;
#if FULL
        _oiAt = -1f;
        _shots.Clear();
#endif
    }

    private static float Now => Time.realtimeSinceStartup;

    private static string S(string key) => Location4Strings.Get(key);

    private bool MitaInView => CharacterSight.InView("mita");

    private static string Dir(string text, Vector3? at)
    {
        try { return at.HasValue ? BeatDirection.Apply(text, at.Value) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private Vector3? MitaFeet()
    {
        try { var go = _p.ActiveBody(); return go != null ? go.transform.position : (Vector3?)null; } catch { return null; }
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private bool Seen(Vector3 pos, GameObject go, float dist = 8f) =>
        WorldTextWatcher.Readable(new WorldText { Position = pos, Go = go, ReadDistance = dist });

    private void MitaAct(string id, string text, bool pending, string why)
    {
        if (SceneBeats.HasFired(id)) return;
        if (MitaInView)
        {
            SceneBeats.Once(id, text);
            CharacterSight.NoteDescribed("mita");
            return;
        }
        SceneBeats.Skip(id);
        ModLog.Line("BEAT", $"{id}: poza kadrem{(pending ? ", czynność przy zobaczeniu" : string.Empty)}");
        if (pending) CharacterSight.Show("mita", null, why);
    }

    private bool MitaSeen(out string how)
    {
        how = null;
        if (MitaInView) { how = "CharacterSight"; return true; }
        if (MitaInFrame(out string proof)) { how = "rzut na kamerę, " + proof; return true; }
        return false;
    }

    private void MitaActFrame(string id, string text, string why)
    {
        if (SceneBeats.HasFired(id)) return;
        if (MitaSeen(out string how))
        {
            ModLog.Line("BEAT", $"{id}: w kadrze ({how})");
            SceneBeats.Once(id, text);
            CharacterSight.NoteDescribed("mita");
            return;
        }
        SceneBeats.Skip(id);
        ModLog.Line("BEAT", $"{id}: poza kadrem, także w rzucie na kamerę ({why})");
    }

    public void Tick()
    {
        float now = Now;
        if (_t0 < 0f) _t0 = now;
        _p.Wardrobe.Tick();
#if FULL
        if (_p.StayBranch) { Stay(); if (_p.HouseGone || _p.MiniWorld) return; }
        else if (_p.HouseGone || _p.Active(Location4Profile.BlackEnd)) { SceneBeats.Once("black_end", S("b.black_end")); if (_p.HouseGone) return; }
#else
        if (_p.HouseGone) { SceneBeats.Once("dark", S("b.dark")); return; }
#endif
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return;
        string room = Targets.PlayerRoom;
        TrackMita(now);

        Opening(now);
        ToiletSalon(room);
        Kitchen();
        Darkness(room);
        Approach(now);
        FrontDoor();
        Television(pm);
        Table();
        Wardrobe();
        Shadow();
#if FULL
        PenguinsReminder(pm);
#endif
    }

#if FULL
    private void PenguinsReminder(PlayerMove pm)
    {
        if (SceneBeats.HasFired("l4.nr_penguins") || !Walk.Collectibles.Enabled || _p.Console.PenguinsPlayed) return;
        const string cards = Location4Profile.Addon + "/Interactive Cards >>", pads = Location4Profile.Addon + "/Interactive Aihastion";
        if (!_p.Usable(cards) || !_p.Usable(pads)) return;
        var go = _p.Go(cards);
        if (go == null) return;
        float d;
        try { d = Flat(go.transform.position, WorldRefs.FeetOrZero); } catch { return; }
        if (d > 2.0f || PenguinsCloth.Has()) return;
        ModLog.Line("COL-WARN", "przypomnienie przed kartami (l4.nr_penguins): gra o strój do kolekcji przy telewizorze jeszcze niezagrana");
        SceneBeats.Once("l4.nr_penguins", S("nr.penguins"), maxReturns: 1);
    }
#endif

    private void Opening(float now)
    {
        if (!_p.Exists(Location4Profile.StartAnim)) { SceneBeats.Skip("open"); SceneBeats.Skip("hands"); return; }
        if (now - _t0 >= 0.4f) SceneBeats.Once("open", S("b.open"));
        if (!SceneBeats.HasFired("hands") && now - _t0 < 2.5f)
        {
            if (SceneBeats.HasFired("open") && HandsInView(out string proof)) { ModLog.Line("BEAT", "hands: w kadrze, " + proof); SceneBeats.Once("hands", S("b.hands"), history: false, valid: () => Now - _t0 < 5f); }
        }
        else if (!_handsLogged && now - _t0 >= 2.5f)
        {
            _handsLogged = true;
            if (!SceneBeats.HasFired("hands")) { SceneBeats.Skip("hands"); ModLog.Line("BEAT", "hands: nie było ich w kadrze, bez zdania"); }
        }
    }

    private bool HandsInView(out string proof)
    {
        proof = null;
        var go = _p.Go(Location4Profile.StartHands);
        if (go == null || !go.activeInHierarchy) return false;
        Camera cam = null;
        try { cam = WorldRefs.CameraT?.GetComponent<Camera>(); } catch { }
        if (cam == null) return false;
        try
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled) continue;
                var v = cam.WorldToViewportPoint(r.bounds.center);
                if (v.z > 0.05f && v.x > 0.05f && v.x < 0.95f && v.y > 0.05f && v.y < 0.95f)
                {
                    proof = $"{r.gameObject.name} w kadrze ({v.x:F2};{v.y:F2}, {v.z:F2} m)";
                    return true;
                }
            }
        }
        catch { }
        return false;
    }

    private void ToiletSalon(string room)
    {
        if (string.IsNullOrEmpty(room)) return;
        if (room == "salon" && !_salonSeen)
        {
            _salonSeen = true;
            if (_lastRoom == "łazienka") SceneBeats.Once("toilet_salon", S("b.toilet_salon"));
            else { SceneBeats.Skip("toilet_salon"); ModLog.Line("BEAT", $"toilet_salon: pierwszy raz w salonie nie z łazienki ({_lastRoom ?? "-"}), bez zdania"); }
        }
        _lastRoom = room;
    }

    private void Kitchen()
    {
        bool armed = _p.O.ZoneArmed(Location4Profile.EntryKitchen);
        if (armed) _entryArmed = true;
        if (_entryArmed && !armed && !_entryFired)
        {
            _entryFired = true;
            var door = _p.DoorMainKitchen.Center + Vector3.up * 1.0f;
            if (Seen(door, null, 8f)) SceneBeats.Once("kitchen_shut", S("b.kitchen_door_shut"));
            else { SceneBeats.Skip("kitchen_shut"); ModLog.Line("BEAT", "kitchen_shut: poza kadrem (słychać)"); }
            if (!SceneBeats.HasFired("turns"))
            {
                SceneBeats.Once("turns", Dir(S("b.turns"), MitaFeet()));
                CharacterSight.NoteDescribed("mita");
            }
        }
    }

    private void Darkness(string room)
    {
        bool dark = _p.LoadingDark;
        if (dark && room == "ciemnosc") _darkPlayer = true;
        if (_wasDark && !dark && !_p.HouseGone)
        {
            bool doorOpen = false;
            try { var c = Targets.DoorComp(_p.DoorMainKitchen); doorOpen = c != null && Mathf.Abs(c.angleNow) > 5f; } catch { }
            if (_darkPlayer || doorOpen) SceneBeats.Once("salon_back", S("b.salon_back"));
            else { SceneBeats.Skip("salon_back"); ModLog.Line("BEAT", "salon_back: gracz tego nie widzi"); }
        }
        _wasDark = dark;
    }

    private void TrackMita(float now)
    {
        Vector3? f = null;
        try { var go = _p.ActiveBody(); if (go != null) f = go.transform.position; } catch { }
        if (!f.HasValue) { _mitaPrev = null; _mitaMovingSince = -1f; return; }
        if (!_mitaPrev.HasValue) { _mitaPrev = f; _mitaPrevAt = now; return; }
        float dt = now - _mitaPrevAt;
        if (dt < 0.25f) return;
        float d = Flat(f.Value, _mitaPrev.Value);
        float speed = d > 1.5f ? 0f : d / dt;
        _mitaPrev = f;
        _mitaPrevAt = now;
        if (speed > 0.3f) { if (_mitaMovingSince < 0f) _mitaMovingSince = now; }
        else _mitaMovingSince = -1f;
    }

    private bool MitaWalkingFor(float s) => _mitaMovingSince >= 0f && Now - _mitaMovingSince >= s;

    private void Approach(float now)
    {
        if (!_p.Exists(Location4Profile.Addon) || _p.AtTable) return;
        float used = ReactionWatcher.LastUseAt;
        float last = Dialogue3DReader.LastAt;
        if (used > _approachLineAt && Dialogue3DReader.LastTheme == 3 && last >= used && now - last >= 1.5f && MitaWalkingFor(0.3f))
        {
            Vector3? f = null;
            try { var go = _p.ActiveBody(); if (go != null) f = go.transform.position; } catch { }
            if (f.HasValue && Flat(f.Value, WorldRefs.FeetOrZero) > 1.3f)
            {
                _approachLineAt = used;
                ModLog.Line("BEAT", "approach: po użyciu rzeczy i kwestii gracza postać podchodzi");
                SceneBeats.Once("approach" + used.ToString("F1"), S("b.approaches"), history: false, valid: () => MitaWalkingFor(0f));
            }
        }
    }

    private void FrontDoor()
    {
        if (SceneBeats.HasFired("front_open") || !_p.Active(Location4Profile.TextError)) return;
        var go = _p.Go(Location4Profile.TextError);
        Vector3 pos = new(1.88f, 1.5f, 7.79f);
        try { var r = go.GetComponentInChildren<Renderer>(); if (r != null) pos = r.bounds.center; } catch { }
        if (InView(pos, 10f)) SceneBeats.Once("front_open", S("b.front_open"));
    }

    private static bool InView(Vector3 pos, float maxDist)
    {
        var eyes = WorldRefs.Eyes;
        var cam = WorldRefs.CameraT;
        if (!eyes.HasValue || cam == null) return false;
        var d = pos - eyes.Value;
        if (d.magnitude > maxDist) return false;
        try { return Vector3.Angle(cam.forward, d) <= 45f; } catch { return false; }
    }

    private void Television(PlayerMove pm)
    {
        bool tv = _p.Console.Active;
        if (tv && !_wasTv) { SceneBeats.Once("tv_sit", S("b.tv_sit"), history: false); _tvOnSaid = false; }
        if (tv && !_tvOnSaid)
        {
            bool on = false;
            try { var c = _p.Console.Ctrl; on = c != null && (c.screenStarting != null && c.screenStarting.activeInHierarchy || c.screenMenu != null && c.screenMenu.activeInHierarchy); } catch { }
            if (on) { _tvOnSaid = true; SceneBeats.Once("tv_mita", S("b.tv_mita")); }
        }
        if (!tv && _wasTv)
        {
            bool stop = false;
            try { stop = pm.scrAnimationNow != null && pm.scrAnimationNow.gameObject.name == "AnimationPlayer Stop Gamepade"; } catch { }
            if (stop) SceneBeats.Once("tv_off", S("b.tv_off"), history: false);
        }
        _wasTv = tv;
    }

    private void Table()
    {
        bool sit = false;
        try { var a = WorldRefs.PlayerMove?.scrAnimationNow; sit = a != null && a.gameObject.name == "AnimationSit"; } catch { }
        if (sit && !_wasCards) SceneBeats.Once("cards_sit", S("b.cards_sit"));
        _wasCards = _wasCards || sit;
        var g = _p.Cards.Game;
        bool stop = false;
        try { stop = g != null && g.gameStop; } catch { }
        if (stop && !_gameStopSeen)
        {
            _gameStopSeen = true;
            SceneBeats.Once("cards_down", S("b.cards_down"));
        }
        if (_gameStopSeen && _p.Active(Location4Profile.Q1 + "/Times/Time MitaLook On Scarf"))
            MitaAct("look_wardrobe", S("b.mita_turns_wardrobe"), pending: false, why: "odwraca głowę");
    }

    private void Shadow()
    {
        bool shadow = _p.FaceLayerNow() == 2;
        if (shadow && !_shadowPrev)
        {
            _shadowNo++;
            string id = "shadow" + _shadowNo;
            var f = _p.ActiveBody()?.transform.position;
            bool near = f.HasValue && Flat(f.Value, WorldRefs.FeetOrZero) <= 6f;
            if (_p.Active(Location4Profile.FinalClick)) { SceneBeats.Skip(id); ModLog.Line("BEAT", $"{id}: cień razem z gestem na końcu, opisze go raise_hand"); }
            else if (near && MitaSeen(out string how)) { ModLog.Line("BEAT", $"{id}: w kadrze ({how})"); SceneBeats.Once(id, S("b.shadow")); }
            else { SceneBeats.Skip(id); ModLog.Line("BEAT", $"{id}: cień na twarzy poza kadrem"); }
        }
        _shadowPrev = shadow;
    }

    private Transform _glasses;
    private bool _glassesLooked;

    private bool GlassesOn()
    {
        try
        {
            if (!_glassesLooked)
            {
                _glassesLooked = true;
                var body = _p.Go(Location4Profile.MitaBody);
                if (body != null)
                    foreach (var t in body.GetComponentsInChildren<Transform>(true))
                        if (t != null && t.name == "Mita'sGlasses") { _glasses = t; break; }
            }
            return _glasses != null && WorldRefs.Alive(_glasses) && _glasses.gameObject.activeInHierarchy;
        }
        catch { return false; }
    }

    private const float RaiseHandDelay = 0.7f;

    private void Wardrobe()
    {
        var h = _p.Wardrobe.Hold;
        bool ready = false;
        try { ready = h != null && h.ready; } catch { }
        if (ready && !SceneBeats.HasFired("wardrobe_slam"))
        {
            SceneBeats.Once("wardrobe_slam", S("b.wardrobe_slam"));
            CharacterSight.NoteDescribed("mita");
        }
        if (_p.Active(Location4Profile.Q2 + "/Times/AnimationMita UndressGlasses") && !SceneBeats.HasFired("glasses_off"))
        {
            if (GlassesOn()) MitaActFrame("glasses_off", S("b.glasses_off"), why: "zdejmuje okulary");
            else { SceneBeats.Skip("glasses_off"); ModLog.Line("BEAT", "glasses_off: postać nie nosi okularów"); }
        }
        if (_p.Active(Location4Profile.FinalClick) && _finalClickAt < 0f) _finalClickAt = Now;
        if (_finalClickAt >= 0f && Now - _finalClickAt >= RaiseHandDelay && !SceneBeats.HasFired("raise_hand"))
        {
            if (SceneBeats.HasFired("black_end")) { SceneBeats.Skip("raise_hand"); ModLog.Line("BEAT", "raise_hand: obraz już zgasł, bez zdania"); }
            else MitaActFrame("raise_hand", S("b.raise_hand"), why: "gest");
        }
    }

    private bool MitaInFrame(out string proof)
    {
        proof = null;
        var body = _p.ActiveBody();
        if (body == null) return false;
        Camera cam = null;
        try { cam = WorldRefs.CameraT?.GetComponent<Camera>(); } catch { }
        if (cam == null) return false;
        try
        {
            foreach (var r in body.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled) continue;
                var v = cam.WorldToViewportPoint(r.bounds.center);
                if (v.z > 0.05f && v.x > 0.02f && v.x < 0.98f && v.y > 0.02f && v.y < 0.98f) { proof = $"{r.gameObject.name} ({v.x:F2};{v.y:F2}, {v.z:F2} m)"; return true; }
            }
        }
        catch { }
        return false;
    }

#if FULL

    private static string PlayerAnimation()
    {
        try { var a = WorldRefs.PlayerMove?.scrAnimationNow; return a != null ? a.gameObject.name : null; } catch { return null; }
    }

    private void StayAct(string id, string text)
    {
        if (SceneBeats.HasFired(id)) return;
        if (MitaInFrame(out string proof)) { ModLog.Line("BEAT", $"{id}: w kadrze, {proof}"); SceneBeats.Once(id, text); CharacterSight.NoteDescribed("mita"); }
        else { SceneBeats.Skip(id); ModLog.Line("BEAT", $"{id}: poza kadrem (rzut na kamerę)"); }
    }

    private readonly HashSet<string> _shots = new();

    private void Shot(string name)
    {
        if (!_shots.Add(name)) return;
        A11y.RealTime.FrameProbe.Shot(name);
    }

    private float _oiAt = -1f;

    private const float JumpDelay = 1.4f;

    private void Stay()
    {
        const string Q2 = Location4Profile.Q2;
        if (!_p.HouseGone)
        {
            if (_p.Active(Q2 + "/Times/AnimationMita Oi") && _oiAt < 0f) _oiAt = Now;
            if (_oiAt >= 0f && Now - _oiAt >= JumpDelay) { StayAct("stay_jump", S("b.stay_jump")); Shot("zostan-1-zaskoczenie"); }
            if (_p.Active(Q2 + "/Times/AnimationMita TakeHand") || PlayerAnimation() == "AnimationPlayer MitaTakeHand") { StayAct("stay_hand", S("b.stay_hand")); Shot("zostan-1-reka"); }
            if (SceneBeats.HasFired("stay_hand") && _p.FaceLayerNow() == 1 && !SceneBeats.HasFired("stay_blush"))
            {
                StayAct("stay_blush", S("b.stay_blush"));
                FaceWatcher.NoteSaid("mita", Localization.Strings.T("face.7"));
            }
            if (_p.Active(Q2 + "/Times/AnimationMita ClickClick")) { StayAct("stay_click", S("b.stay_click")); Shot("zostan-1-pstrykniecie"); }
        }
        if (_p.Active(Location4StayFragment.Root))
        {
            if (SceneBeats.Important("stay_change", S("b.stay_change"), keyMoment: true, preempt: true, explain: false))
            {
                ModLog.Line("STAY", "kluczowa chwila: przemiana");
                Shot("zostan-2-przemiana");
            }
        }
        var c = _p.Fragment;
        if (!c.Active) return;
        if (c.Walking && _p.Active(Location4StayFragment.TvPath) && !SceneBeats.HasFired("fr_tv") && c.InFrame(_p.O.PosOf(Location4StayFragment.TvPath, new Vector3(0.5f, 1.27f, -5.319f))))
        { SceneBeats.Once("fr_tv", S("fr.b_tv")); Shot("zostan-3-telewizor"); }
        if (c.Sat) { SceneBeats.Once("fr_sit", S("fr.b_sit")); Shot("zostan-3-siadasz"); }
        int stage = c.Stage;
        if (stage >= 1 && _p.Active(Location4StayFragment.PhonePath))
        {
            if (SceneBeats.Important("fr_phone", S("fr.b_phone"), explain: false)) Shot("zostan-4-telefon");
        }
        if (stage >= 1 && SceneBeats.HasFired("fr_phone") && !_p.Exists(Location4StayFragment.HousePath))
        {
            if (SceneBeats.Important("fr_phone_away", S("fr.b_phone_away"), explain: false, cue: false)) Shot("zostan-4-znika");
        }
        if (_p.Active(Location4StayFragment.StarPath)) { SceneBeats.Once("fr_star", S("fr.b_star")); Shot("zostan-4-gwiazdka"); }
        if (c.FinishShown)
        {
            string f = c.FinishText();
            if (f != null && SceneBeats.Important("fr_finish", f + " " + S("fr.b_finish_tail"), explain: false)) Shot("zostan-4-okienko");
        }
    }
#endif
}
