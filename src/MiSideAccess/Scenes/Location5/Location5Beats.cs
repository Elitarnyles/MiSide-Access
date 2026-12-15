#if FULL
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Scenes.House;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location5;

internal sealed class Location5Beats
{
    private readonly Location5Profile _p;

    public Location5Beats(Location5Profile p) { _p = p; }

    private float _t0 = -1f;
    private bool _carfWas, _flashDropped;
    private float _flashFreeAt = -1f;
    private bool _exitKitchenArmed, _nearToiletArmed, _sitArmed;
    private bool _hangedWas;
    private float _hangedSeenAt = float.NegativeInfinity;
    private bool _q2Was, _handsWas;
    private float _q2At = -1f;
    private Vector3? _knifeStart, _chair3Start;
    private bool _lookBackWas;
    private readonly HashSet<int> _chairsSeen = new();
    private int _chairsPending;
    private float _chairsLastAt = -1f;
    private bool _kitchenWasOpen;
    private float _knifeAt = -1f;
    private float _legsStillAt = -1f;
    private bool _nearKitchenWas;
    private float _nearKitchenGoneAt = -1f;
    private float _runAt = -1f;
    private bool _knifeRunSpoken;
    private bool _toiletSlamDone, _rushSaid;
    private float _glitchAt = -1f;

    internal bool KnifeTaken { get; private set; }

    internal bool KnifeRun { get; private set; }

    internal bool LockTried { get; private set; }

    public void Reset()
    {
        _t0 = -1f;
        _carfWas = _flashDropped = false;
        _flashFreeAt = -1f;
        _exitKitchenArmed = _nearToiletArmed = _sitArmed = false;
        _hangedWas = false;
        _hangedSeenAt = float.NegativeInfinity;
        _q2Was = _handsWas = false;
        _q2At = -1f;
        _knifeStart = _chair3Start = null;
        _lookBackWas = false;
        _chairsSeen.Clear();
        _chairsPending = 0;
        _chairsLastAt = -1f;
        _kitchenWasOpen = false;
        _knifeAt = -1f;
        _legsStillAt = -1f;
        _nearKitchenWas = false;
        _nearKitchenGoneAt = -1f;
        _runAt = -1f;
        _knifeRunSpoken = false;
        _toiletSlamDone = _rushSaid = false;
        _glitchAt = -1f;
        KnifeTaken = false;
        KnifeRun = false;
        LockTried = false;
        _nearToiletZone = null;
    }

    private static float Now => Time.realtimeSinceStartup;

    private static string S(string key) => Location5Strings.Get(key);

    private static bool Seen(Vector3 pos, GameObject go, float dist) =>
        WorldTextWatcher.Readable(new WorldText { Position = pos, Go = go, ReadDistance = dist });

    private bool MitaAct(string id, string text, string pendingActivity, string why, Func<bool> valid = null)
    {
        if (SceneBeats.HasFired(id)) return false;
        if (CharacterSight.InView("mita"))
        {
            SceneBeats.Once(id, text, valid: valid);
            CharacterSight.NoteDescribed("mita");
            return true;
        }
        SceneBeats.Skip(id);
        ModLog.Line("BEAT", $"{id}: poza kadrem{(pendingActivity != null ? ", czynność przy zobaczeniu: " + pendingActivity : string.Empty)}");
        if (pendingActivity != null) CharacterSight.Show("mita", pendingActivity, why);
        return false;
    }

    private void Missed(string id, string why)
    {
        if (SceneBeats.HasFired(id)) return;
        SceneBeats.Skip(id);
        ModLog.Line("BEAT", $"{id}: {why}");
    }

    private static string Dir(string text, Vector3? at)
    {
        try { return at.HasValue ? BeatDirection.Apply(text, at.Value) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private void OffFrame(string id, string text, Vector3 at, string why)
    {
        if (SceneBeats.HasFired(id)) return;
        string label = null;
        try { label = BeatDirection.Label(at); } catch { }
        if (label == null) { Missed(id, why + ", w kadrze, ale niewidoczne"); return; }
        ModLog.Line("BEAT", $"{id}: poza kadrem, z kierunkiem ({label})");
        SceneBeats.Once(id, BeatDirection.Apply(text, at));
    }

    private static bool InFrame(Vector3 p)
    {
        try
        {
            var cam = MiSideAccess.A11y.RealTime.FrameProbe.PlayerCamera();
            if (cam == null) return false;
            var v = cam.WorldToViewportPoint(p);
            return v.z > 0.05f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f;
        }
        catch { return false; }
    }

    private static bool ClosedDoorSeen(Vector3 at, DoorDef d, float dist)
    {
        var eyes = WorldRefs.Eyes;
        if (!eyes.HasValue || (at - eyes.Value).magnitude > dist || !InFrame(at)) return false;
        GameObject go = null;
        try { go = Targets.DoorComp(d)?.gameObject; } catch { }
        return !Darkness.Active || Darkness.Sees(at, go);
    }

    private static bool AtArmLength(Vector3 p)
    {
        var eyes = WorldRefs.Eyes;
        return eyes.HasValue && new Vector2(p.x - eyes.Value.x, p.z - eyes.Value.z).magnitude < 1.2f;
    }

    private float MitaDistance()
    {
        try
        {
            var go = _p.MitaBody();
            if (go == null) return float.PositiveInfinity;
            var f = go.transform.position;
            var me = WorldRefs.FeetOrZero;
            return new Vector2(f.x - me.x, f.z - me.z).magnitude;
        }
        catch { return float.PositiveInfinity; }
    }

    private static string AnimNow()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null || !pm.animationRun) return null;
            return pm.scrAnimationNow?.gameObject.name;
        }
        catch { return null; }
    }

    private static Vector3 DoorPoint(DoorDef d) => d.Center + Vector3.up * 1.2f;

    public void Tick()
    {
        float now = Now;
        if (_t0 < 0f) _t0 = now;
        string anim = AnimNow();

        if (now - _t0 >= 0.4f && now - _t0 < 15f && _p.QExists(1, Location5Profile.Screen)) SceneBeats.Once("open", S("b.open"));
        if (SceneBeats.HasFired("open") && Darkness.Active) SceneBeats.Once("dark_note", S("b.dark_note"));

        Bedroom(anim);
        Radio(anim);
        Flashlight(anim);
        Chairs();
        Toilet();
        Trap(now);
        Knife();
        Corner(now);
        Legs(now);
        if (anim == "AnimationPlayer OpenDoor") SceneBeats.Once("unlock", S("b.unlock"));
    }

    internal void CarryOver()
    {
        if (AnimNow() == "AnimationPlayer OpenDoor") SceneBeats.Once("unlock", S("b.unlock"));
    }

    private void Bedroom(string anim)
    {
        if (_p.QActive(1, "TimeCloseDoorToilet")) MitaAct("mita_hide", S("b.mita_hide"), null, "chowa się");

        bool carf = _p.Active(Location5Profile.OpenCarf);
        if (carf && !_carfWas)
        {
            if (Seen(new Vector3(11.24f, 1.4f, -8.1f), null, 6f)) SceneBeats.Once("wardrobe_open", S("b.wardrobe_open"));
            else Missed("wardrobe_open", "szafa otwarta poza kadrem");
        }
        _carfWas = carf;

        if (anim == "AnimationPlayer OpenDoorLock")
        {
            LockTried = true;
            SceneBeats.After("door_locked", true, 1.0f, () => S("b.door_locked"));
        }
    }

    private void Radio(string anim)
    {
        SceneBeats.After("radio", anim == "AnimationPlayer RadioOff", 0.5f, () => S("b.radio"));
    }

    private void Flashlight(string anim)
    {
        var hand = _p.Q(1, Location5Profile.HandFlash);
        bool handOn = false;
        try { handOn = hand != null && hand.activeInHierarchy; } catch { }
        if (handOn && !SceneBeats.HasFired("hand"))
        {
            var pos = Location5Profile.RendererCenter(hand, new Vector3(13.78f, 0.9f, 4.02f));
            if (Seen(pos, hand, 12f)) SceneBeats.Once("hand", S("b.hand"));
        }

        if (!_flashDropped)
        {
            var flash = _p.Q(1, Location5Profile.Flash) ?? _p.Q(1, "FlashPosition/Flash");
            bool rest = false;
            try { rest = _p.FlashFree(flash); } catch { }
            if (rest)
            {
                float now = Time.realtimeSinceStartup;
                if (_flashFreeAt < 0f) _flashFreeAt = now;
                if (Seen(flash.transform.position + Vector3.up * 0.15f, flash, 12f)) { _flashDropped = true; SceneBeats.Once("hand_drop", S("b.hand_drop"), valid: () => !SceneBeats.HasFired("flash")); }
                else if (now - _flashFreeAt > 1.5f) { _flashDropped = true; Missed("hand_drop", "dłoń odkłada latarkę poza kadrem"); }
            }
        }

        string item = null;
        try { item = WorldRefs.PlayerMove?.item?.name; } catch { }
        if (item != null && item.StartsWith("ItemFlashLight", StringComparison.Ordinal)) SceneBeats.Once("flash", S("b.flash"), valid: () => !SceneBeats.HasFired("chair_moves"));

        var chair = _p.O.Go(HouseNormal.H + "Kitchen/Kitchen Chair 3");
        if (chair != null && !SceneBeats.HasFired("chair_moves"))
        {
            try
            {
                var p = chair.transform.position;
                _chair3Start ??= p;
                if ((p - _chair3Start.Value).magnitude > 0.15f)
                {
                    if (Seen(p + Vector3.up * 0.5f, chair, 10f)) SceneBeats.Once("chair_moves", S("b.chair_moves"));
                    else OffFrame("chair_moves", S("b.chair_moves"), p + Vector3.up * 0.5f, "krzesło rusza poza kadrem (słychać)");
                }
            }
            catch { }
        }
    }

    private void Chairs()
    {
        var chairs = _p.ChairPositions();
        bool any = false;
        float now = Now;
        foreach (var (slot, pos) in chairs)
        {
            if (!_chairsSeen.Add(slot)) continue;
            any = true;
            if (_chairsSeen.Count == 1)
            {
                var feet = WorldRefs.FeetOrZero;
                float dist = new Vector2(pos.x - feet.x, pos.z - feet.z).magnitude;
                int hour = Geo.HourOf(feet, pos, Look.Yaw);
                string text = dist < 1.2f ? Location5Strings.F("b.chair_falls_near", Geo.HourAt(hour)) : Location5Strings.F("b.chair_falls_at", Geo.Meters(dist), Geo.HourAt(hour));
                SceneBeats.Once("chair_falls" + slot, text, history: false);
            }
            else
            {
                _chairsPending++;
                _chairsLastAt = now;
            }
        }
        if (_chairsPending > 0 && now - _chairsLastAt >= 1.5f)
        {
            int n = _chairsPending;
            _chairsPending = 0;
            string text = n == 1 ? S("b.chair_falls_more1")
                : Location5Strings.F(n <= 4 ? "b.chair_falls_more_few" : "b.chair_falls_more_many", n);
            SceneBeats.Once("chair_falls_more" + _chairsSeen.Count, text, history: false);
        }
        if (any) PathPlanner.Bump("krzesło na podłodze", clearMarks: true);
    }

    private Transform _nearToiletZone;

    private bool NearToiletArmed()
    {
        if (_nearToiletZone == null || !WorldRefs.Alive(_nearToiletZone))
            _nearToiletZone = Location5Profile.FindDeep(_p.Quest(1), c => c.name.StartsWith("TriggerNearToilet (", StringComparison.Ordinal), 1);
        var z = _nearToiletZone;
        if (z == null) return false;
        try
        {
            if (!z.gameObject.activeInHierarchy) return false;
            var te = z.GetComponent<Il2Cpp.Trigger_Event>();
            return te == null || (te.enabled && (te.loop || !te.enterTime));
        }
        catch { return false; }
    }

    private void Toilet()
    {
        var door = DoorPoint(_p.DoorToiletMain);
        bool exitArmed = _p.QZoneArmed(1, "TriggerExitkitchen");
        if (_exitKitchenArmed && !exitArmed)
        {
            if (Seen(door, null, 14f)) SceneBeats.Once("toilet_open", S("b.toilet_open"));
            else OffFrame("toilet_open", S("b.toilet_open"), door, "drzwi łazienki otwierają się poza kadrem");
        }
        _exitKitchenArmed |= exitArmed;

        var hanged = _p.Hanged();
        bool hangedOn = false;
        try { hangedOn = hanged != null && hanged.activeInHierarchy; } catch { }
        if (hangedOn)
        {
            var c = Location5Profile.RendererCenter(hanged, new Vector3(-5.63f, 1.2f, 0.78f));
            if (Seen(c, hanged, 14f)) { _hangedSeenAt = Now; SceneBeats.Once("hanged", S("b.hanged")); }
        }
        bool nearArmed = NearToiletArmed();
        if (_hangedWas && !hangedOn && nearArmed && !SceneBeats.HasFired("hanged_rush"))
        {
            if (Now - _hangedSeenAt < 2f) { _rushSaid = true; SceneBeats.Once("hanged_rush", S("b.hanged_rush")); }
            else Missed("hanged_rush", "ciało znika poza kadrem");
        }
        _hangedWas = hangedOn;

        if (_nearToiletArmed && !nearArmed && !SceneBeats.HasFired("toilet_slam"))
        {
            _toiletSlamDone = true;
            if (Seen(door, null, 10f)) SceneBeats.Once("toilet_slam", S("b.toilet_slam"));
            else Missed("toilet_slam", "drzwi łazienki trzaskają poza kadrem (słychać)");
        }
        _nearToiletArmed |= nearArmed;

        if (_toiletSlamDone && !hangedOn && SceneBeats.HasFired("hanged") && !_rushSaid && !SceneBeats.HasFired("hanged_gone")
            && (_q2At < 0f || Now - _q2At < 2f) && Seen(new Vector3(-5.63f, 1.2f, 0.78f), null, 6f))
            SceneBeats.Once("hanged_gone", S("b.hanged_gone"));
    }

    private void Trap(float now)
    {
        bool q2 = _p.QActive(2);
        if (q2 && !_q2Was)
        {
            _q2At = now;
            SceneBeats.Once("trap_push", S("b.trap_push"));
        }
        _q2Was |= q2;
        if (!q2 || _q2At < 0f) return;
        float t = now - _q2At;
        var door = DoorPoint(_p.DoorToiletMain);

        if (t >= 2f && t < 16.5f && _p.QActive(2, Location5Profile.StrangeBody) && !SceneBeats.HasFired("mirror")
            && _p.StrangeBodyShown() && _p.MirrorInView(out float md, out float ma))
        {
            var feet = WorldRefs.FeetOrZero;
            Vector3 at = feet;
            try { at = _p.Q(2, Location5Profile.StrangeBody).transform.position; } catch { }
            int hour = Geo.HourOf(feet, at, Look.Yaw);
            string where = hour >= 5 && hour <= 7 ? S("b.mirror_behind") : Location5Strings.F("b.mirror_at", Geo.HourAt(hour));
            ModLog.Line("BEAT", $"mirror: lustro w kadrze, {md:F1} m, kąt {ma:F0}; odbicie na godzinie {hour}");
            SceneBeats.Once("mirror", Location5Strings.F("b.mirror", where),
                valid: () => !SceneBeats.HasFired("trap_dark") && _p.MirrorInView(out _, out _));
        }
        if (t >= 9.2f) SceneBeats.Once("trap_dark", S("b.trap_dark"), history: false);
        if (t >= 15.1f && t < 16.5f && !SceneBeats.HasFired("mirror_break"))
        {
            var mirror = _p.O.Go(Location5Profile.Mirror);
            if (mirror != null)
            {
                Vector3? mp = null;
                try { mp = mirror.transform.position; } catch { }
                if (mp.HasValue && Seen(mp.Value, mirror, 6f)) SceneBeats.Once("mirror_break", S("b.mirror_break"));
                else if (mp.HasValue)
                {
                    string label = null;
                    try { label = BeatDirection.Label(mp.Value); } catch { }
                    ModLog.Line("BEAT", $"mirror_break: lustra nie widać ({(label ?? "w kadrze, w ciemności")}), słychać pęknięcie");
                    SceneBeats.Once("mirror_break", Dir(S("b.mirror_break"), mp));
                }
            }
        }
        if (t >= 16.5f) Missed("mirror_break", "lustra nie ma w świecie");

        bool hands = _p.QActive(2, "HandsDoor");
        if (hands && !SceneBeats.HasFired("hands") && Seen(door, null, 6f)) SceneBeats.Once("hands", S("b.hands"));
        var fingers = _p.FingersGroup();
        bool cut = false;
        try
        {
            if (fingers != null)
                for (int i = 0; i < fingers.childCount && !cut; i++) cut = fingers.GetChild(i).gameObject.activeInHierarchy;
        }
        catch { }
        if (cut && !SceneBeats.HasFired("slam") && Seen(door, null, 6f))
            SceneBeats.Once("slam", _p.Active(Location5Profile.Pixel) ? S("b.slam_pixel") : S("b.slam"));
        if (_handsWas && !hands)
        {
            if (SceneBeats.HasFired("hands") || SceneBeats.HasFired("slam"))
                SceneBeats.Once("hands_gone", Dir(S("b.hands_gone"), AtArmLength(door) ? (Vector3?)null : door));
            else Missed("hands_gone", "dłonie znikają, a zdania o nich nie było");
        }
        _handsWas |= hands;
    }

    private void Knife()
    {
        if (!KnifeTaken)
        {
            float now = Now;
            bool armed = _p.QZoneArmed(2, "TriggerNearKitchen");
            if (_nearKitchenWas && !armed && _nearKitchenGoneAt < 0f) _nearKitchenGoneAt = now;
            _nearKitchenWas |= armed;
            string how = null;
            var knife = _p.Q(2, "Knife");
            try
            {
                if (knife != null)
                {
                    var par = knife.transform.parent;
                    if (par != null && par.name == "RightItem") how = "nóż w ręce postaci";
                    var p = knife.transform.position;
                    _knifeStart ??= p;
                    if (how == null && (p - _knifeStart.Value).magnitude > 0.3f) how = "nóż przesunięty";
                }
            }
            catch { }
            if (how == null && _nearKitchenGoneAt > 0f && now - _nearKitchenGoneAt > 0.8f) how = "strefa przy kuchni zużyta";
            if (how != null)
            {
                KnifeTaken = true;
                _knifeAt = now;
                float dist = MitaDistance();
                ModLog.Line("BEAT", FormattableString.Invariant($"knife: wykryte ({how}), postać {dist:F1} m"));
                MitaAct("knife", dist < 5f ? S("b.knife") : S("b.knife_far"), null, "bierze nóż");
            }
        }

        if (KnifeTaken && !SceneBeats.HasFired("kitchen_shut"))
        {
            float ang = -1f;
            try { var c = Targets.DoorComp(_p.DoorMainKitchen); if (c != null) ang = Mathf.Abs(c.angleNow); } catch { }
            if (ang > 15f) _kitchenWasOpen = true;
            if (_knifeAt >= 0f && Now - _knifeAt > 6f) Missed("kitchen_shut", "drzwi kuchni nie zamknęły się w 6 s po wzięciu noża");
            else if (_kitchenWasOpen && ang >= 0f && ang < 3f)
            {
                var at = DoorPoint(_p.DoorMainKitchen);
                if (ClosedDoorSeen(at, _p.DoorMainKitchen, 14f)) SceneBeats.Once("kitchen_shut", S("b.kitchen_shut"));
                else OffFrame("kitchen_shut", S("b.kitchen_shut"), at, "drzwi kuchni zamykają się poza kadrem (słychać)");
            }
        }
    }

    private void Corner(float now)
    {
        bool sitArmed = _p.QZoneArmed(3, "TriggerMitaSit");
        if (_sitArmed && !sitArmed) MitaAct("sit_move", S("b.sit_move"), null, "porusza się", valid: () => _p.MitaSitting);
        _sitArmed |= sitArmed;

        bool lookBack = _p.QExists(3, "TriggerLookBack");
        if (_lookBackWas && !lookBack && _p.QExists(3) && !SceneBeats.HasFired("knife_run"))
        {
            KnifeRun = true;
            _runAt = now;
            _knifeRunSpoken = MitaAct("knife_run", S("b.knife_run"), S("a.knife_run"), "biegnie z nożem", valid: () => KnifeRun);
            if (_knifeRunSpoken) FaceWatcher.NoteSaid("mita", "upiorna twarz w biegu");
        }
        _lookBackWas |= lookBack;

        if (_p.QActive(4) && _lookBackWas && !SceneBeats.HasFired("glitch"))
        {
            KnifeRun = false;
            _glitchAt = now;
            bool known = _knifeRunSpoken || CharacterSight.SpokenSince("mita", _runAt);
            SceneBeats.Once("glitch", known ? S("b.glitch") : S("b.glitch_only"));
            CharacterSight.Hide("mita", 2f, "zakłócenia obrazu, postać znika");
        }
    }

    private void Legs(float now)
    {
        if (!SceneBeats.HasFired("dots") && _p.QActive(4, "AlphaDistance 1") && (_glitchAt < 0f || now - _glitchAt >= 2f))
        {
            var dot = _p.Q(4, "AlphaDistance 1");
            var eyes = WorldRefs.Eyes;
            var cam = WorldRefs.CameraT;
            try
            {
                if (dot != null && eyes.HasValue && cam != null)
                {
                    var p = dot.transform.position;
                    float dist = (p - eyes.Value).magnitude;
                    if (dist >= 5f && dist <= 19f && InFrame(p) && Sight.Clear(eyes.Value, p, dot))
                        SceneBeats.Once("dots", S("b.dots"));
                }
            }
            catch { }
        }

        if (_p.LegsAtEnd && !_p.LegsMoving)
        {
            if (_legsStillAt < 0f) _legsStillAt = now;
            if (now - _legsStillAt > 1f && !SceneBeats.HasFired("kick") && CharacterSight.InView("legs")) SceneBeats.Once("kick", S("b.kick"));
        }
        else _legsStillAt = -1f;

        if (!SceneBeats.HasFired("key") && _p.QActive(4, Location5Profile.Key))
        {
            var key = _p.Q(4, Location5Profile.Key);
            try { if (key != null && Seen(key.transform.position, key, 8f)) SceneBeats.Once("key", Dir(S("b.key"), key.transform.position)); } catch { }
        }
    }
}
#endif
