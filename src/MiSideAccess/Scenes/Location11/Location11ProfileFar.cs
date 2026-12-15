#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location11;

internal sealed partial class Location11Profile
{
    internal Location11Lines Lines;
    internal Location11Turret Turret;
    internal Location11Shooter Shooter;
    private Gameplay.ArcadeMinimum _arcade;
    private Gameplay.IMinigame[] _minigames;

    private void FarInit()
    {
        Lines = new Location11Lines(this);
        Turret = new Location11Turret(this);
        Shooter = new Location11Shooter(this, () => _arcade);
        _arcade = new Gameplay.ArcadeMinimum(() => Automate, () => Location11Shooter.RetryEnterText ?? S(Location11Shooter.WillPlay ? "arc.shooter_enter" : "arc.shooter_enter_manual"), () => Shooter.OwnsScreen, null,
            () => S("arc.exit"));
        GhostInit();
        _minigames = new Gameplay.IMinigame[] { Lines, Turret, Shooter, _arcade, Paper, Glue };
    }

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;

    private void FarReset()
    {
        _automate = null;
        _automateAt = float.NegativeInfinity;
        _shifted = false;
        _hasLast = false;
        _ghostSeen = false;
        _ghostUsedAt = -1f;
        _ghostDone = false;
        _contBase = DateTime.MinValue;
        _saveBase = DateTime.MinValue;
        _sw1At = _sw2At = -1f;
        _sw1Said = _sw2Said = _door2Said = _fridgeSaid = false;
        _fridgeAt = -1f;
        _liftX = float.NaN;
        _liftMoving = false;
        _liftStillSince = -1f;
        _buttonSaid = false;
        _guardAt = float.NegativeInfinity;
        _picturePending = false;
        _d9Fitted = false;
        _d10Fitted = false;
        _linesMain[1] = _linesMain[2] = null;
        _t1Logged = _t2Logged = _prayerLogged = false;
        _doorProbes = 0;
        _doorProbeAt = -1f;
        _saveBaseSet = false;
        _liftStoppedAt = -1f;
        _talkSeenAt = float.NegativeInfinity;
        _planeSaid = false;
        _exitLogged = false;
        PathPlanner.ExtraBlockers.Clear();
        _fallen = null;
        _fallenLast = new Vector3(float.NaN, 0f, 0f);
        PrayerReset();
        GhostReset();
        Shooter?.Reset();
        Shooter?.ResetRoom();
        _platformRemind = null;
    }

    public static void LateTick()
    {
        if (SceneProfiles.Current is not Location11Profile p) return;
        try { p.Turret.Drive(); } catch (Exception ex) { ModLog.Verbose("TURRET", "drive: " + ex.Message); }
    }

    private MinigamesAutomate _automate;
    private float _automateAt = float.NegativeInfinity;

    internal MinigamesAutomate Automate
    {
        get
        {
            if (_automate != null && WorldRefs.Alive(_automate)) return _automate;
            float now = Time.realtimeSinceStartup;
            if (now - _automateAt < 2f) return null;
            _automateAt = now;
            _automate = O.Comp<MinigamesAutomate>("Acts/GameAutomate");
            if (_automate == null)
            {
                try
                {
                    foreach (var c in Resources.FindObjectsOfTypeAll<MinigamesAutomate>())
                        if (c != null && SceneKind.InLocation(c.gameObject) && c.gameObject.scene.buildIndex >= 0) { _automate = c; break; }
                }
                catch { }
            }
            return _automate;
        }
    }

    private bool _shifted;

    private string FarRoomFirst(Vector3 p)
    {
        if (_shifted && Mathf.Abs(p.x) < 9f && Mathf.Abs(p.z) < 9f && p.y > -1.5f && p.y < 4f) return p.x < D9.Center.x ? "czarny" : "pokoj9b";
        if (InWagon(p)) return "wagon";
        return null;
    }

    private string FarRoom(Vector3 p)
    {
        if (p.y < -1.5f || p.y > 9f) return null;
        if (PrayerGuardCore.Balcony(p.x, p.y, p.z)) return "pietro";
        if (p.x > 10f && p.x < 45f && p.z <= -106.1f && p.z > -142f)
        {
            bool house = p.x > 13f && p.x < 32f && p.z < -119.5f && p.z > -137.5f;
            if (house && p.y > 3f) return "pietro";
            return house ? "dom" : "mgla";
        }
        if (p.x >= 45f && p.x < 88f && p.z < -100f && p.z > -135f) return "most";
        if (p.x >= 88f && p.x < 99.5f && p.z < -105f && p.z > -130f) return "tunel";
        if (p.x >= 99.5f && p.x < 125f && p.z < -100f && p.z > -130f) return "stacja";
        if (p.x >= 125f && p.x < 355f) return "trasa";
        if (p.x >= 355f && p.x < 380.5f && p.z < -105f && p.z > -130f) return "peron";
        if (p.x >= 380.5f && p.x < 392f && p.z < -110f && p.z > -126f) return "obraz";
        return null;
    }

    internal bool InWagon(Vector3 p)
    {
        var l = Turret?.Lift;
        if (l == null) return false;
        try
        {
            var w = l.transform.position;
            return WagonBox(p.x - w.x, p.z - w.z) && Mathf.Abs(p.y - w.y) < 2.5f;
        }
        catch { return false; }
    }

    internal static bool WagonBox(float dx, float dz) => Mathf.Abs(dx) < 4.1f && dz > -1.62f && dz < 1.7f;

    private string FarName(string p)
    {
        if (p.Contains("GameLines 1/AnimationPlayer") || p.Contains("GameLines 2/AnimationPlayer")) return S("oi.terminal");
        if (p.Contains("Switch 1/SwitchBlock 1") || p.Contains("House/SwitchBlock 1")) return S("oi.switch");
        if (p.Contains("InteractiveDont")) return S("oi.switch");
        if (p.Contains("Lift ButtonStart")) return S("oi.lift_button");
        if (p.Contains("Acts/GameAutomate")) return S("oi.arcade");
        if (p.Contains("Prayer Room") || p.Contains("Keyboard")) return S("oi.prayer");
        return null;
    }

    private string FarDescribe(Target t)
    {
        var p = t.Path;
        if (p.Contains("GameLines")) return S("d.terminal");
        if (p.Contains("SwitchBlock") || p.Contains("InteractiveDont")) return S("d.switch");
        if (p.Contains("Lift ButtonStart")) return S("d.lift_button");
        if (p.Contains("Acts/GameAutomate")) return S("d.arcade") + " " + S("d.arcade_gone");
        if (p.Contains("Prayer Room") || p.Contains("Keyboard")) return S("d.prayer");
        return null;
    }

    private bool FarVisible(Target t)
    {
        var p = t.Path;
        if (p.Contains("Acts/GameAutomate")) return BkActive("Room 9 (Picture)") && WorldRefs.FeetOrZero.x > 355f;
        return true;
    }

    private static readonly Vector3 PicturePoint = new(384.15f, 0f, -117.7f);
    private static readonly Vector3 PictureCenter = new(385.0f, 1.6f, -117.7f);

    private readonly Location11_GameLinesMain[] _linesMain = new Location11_GameLinesMain[3];

    internal Location11_GameLinesMain LinesOf(int terminal)
    {
        var c = _linesMain[terminal];
        if (c != null && WorldRefs.Alive(c)) return c;
        try
        {
            foreach (var m in Resources.FindObjectsOfTypeAll<Location11_GameLinesMain>())
            {
                if (m == null || m.gameObject.scene.buildIndex < 0 || !SceneKind.InLocation(m.gameObject)) continue;
                int t = m.transform.position.y > 3f ? 2 : 1;
                _linesMain[t] = m;
            }
        }
        catch { }
        return _linesMain[terminal];
    }

    private static bool Finished(Location11_GameLinesMain m)
    {
        try { return m != null && m.finish; } catch { return false; }
    }

    internal bool Usable(string tail)
    {
        var go = Bk(tail);
        if (go == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            var oi = go.GetComponent<ObjectInteractive>() ?? go.GetComponentInChildren<ObjectInteractive>();
            return oi != null && oi.active && oi.gameObject.activeInHierarchy;
        }
        catch { return false; }
    }

    private Target FindTarget(string pathPart)
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Interactive && t.Path != null && t.Path.Contains(pathPart));
    }

    private Vector3 PosOf(string tail, Vector3 fallback)
    {
        var go = Bk(tail);
        if (go == null) return fallback;
        try { var c = go.GetComponentInChildren<Collider>(); return c != null ? c.bounds.center : go.transform.position; } catch { return fallback; }
    }

    private GameWayGoal UseGoal(string key, string tail, Vector3 fallback, string pathPart, float radius = 1.0f, float? floorY = null, string arrived = null)
    {
        var at = PosOf(tail, fallback);
        return new GameWayGoal { Key = key, Point = new Vector3(at.x, floorY ?? WorldRefs.FeetOrZero.y, at.z), Radius = radius, LookAt = at, Use = () => FindTarget(pathPart), ArrivedText = arrived };
    }

    private GameWayGoal ZoneGoal(string key, string tail, Vector3 point, string arrived = null)
    {
        var z = Bk(tail);
        Collider zone = null;
        try { zone = z != null && z.activeInHierarchy ? z.GetComponent<Collider>() : null; } catch { }
        if (zone == null) return null;
        try { var te = z.GetComponent<Trigger_Event>(); if (te != null && !te.loop && te.enterTime) return null; } catch { }
        return new GameWayGoal { Key = key, Point = point, Zone = zone, ArrivedText = arrived };
    }

    private static GameWayGoal WaitGoal(string key, string text, Vector3? lookAt)
    {
        var feet = WorldRefs.FeetOrZero;
        Vector3 look;
        if (lookAt.HasValue) look = lookAt.Value;
        else
        {
            float yaw = Look.Yaw * Mathf.Deg2Rad;
            look = feet + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 3f + Vector3.up * 1.5f;
        }
        return new GameWayGoal { Key = key, Point = feet, Radius = 5f, LookAt = look, ArrivedText = text };
    }

    internal static bool IsWaitKey(string key) => key != null && key.StartsWith("l11:way:wait", StringComparison.Ordinal);

    private Vector3? LiftLook()
    {
        try { var l = Turret.Lift; return l != null ? l.transform.position + Vector3.up * 1.5f : (Vector3?)null; } catch { return null; }
    }

    private GameWayGoal FarWay(string room, Vector3 feet)
    {
        float now = Time.realtimeSinceStartup;
        string stage = S("way.stage");
        switch (room)
        {
            case "mgla":
            case "dom":
            case "pietro":
            case "wyjscie6":
            {
                var t1 = LinesOf(1);
                if (t1 != null && !Finished(t1)) return UseGoal("l11:way:t1", "Room 7 (Fog)/House/Switch 1/GameLines 1/AnimationPlayer/Interactive", new Vector3(21.8f, 0.6f, -131.7f), "GameLines 1/AnimationPlayer", floorY: 0.1f, arrived: S("way.arrived_terminal"));
                if (Usable("Room 7 (Fog)/House/Switch 1/SwitchBlock 1")) return UseGoal("l11:way:s1", "Room 7 (Fog)/House/Switch 1/SwitchBlock 1", new Vector3(20.2f, 0.6f, -131.8f), "Switch 1/SwitchBlock 1", floorY: 0.1f, arrived: S("way.arrived_switch"));
                if (_sw1At > 0f && now - _sw1At < 5f) return WaitGoal("l11:way:wait_door1", S("way.wait_door"), new Vector3(24.2f, 1.4f, -120.3f));
                var t2 = LinesOf(2);
                if (t2 != null && !Finished(t2)) return UseGoal("l11:way:t2", "Room 7 (Fog)/House/Switch 2/GameLines 2/AnimationPlayer/Interactive", new Vector3(16.4f, 5.4f, -132.5f), "GameLines 2/AnimationPlayer", floorY: 4.9f, arrived: S("way.arrived_terminal"));
                if (Usable("Room 7 (Fog)/House/SwitchBlock 1")) return UseGoal("l11:way:s2", "Room 7 (Fog)/House/SwitchBlock 1", new Vector3(16.6f, 5.4f, -130.9f), "House/SwitchBlock 1", floorY: 4.9f, arrived: S("way.arrived_switch"));
                if (_sw2At > 0f && now - _sw2At < 5f) return WaitGoal("l11:way:wait_door2", S("way.wait_door"), new Vector3(30.6f, 1.4f, -124.6f));
                return ZoneGoal("l11:way:fogout", "Room 7 (Fog)/Triggers/Trigger DestroyMita", new Vector3(38.5f, 0f, -122.8f), stage)
                    ?? new GameWayGoal { Key = "l11:way:bridge0", Point = new Vector3(50f, 0.1f, -121.0f), Radius = 2.5f, ArrivedText = stage };
            }
            case "most":
            {
                foreach (var x in new[] { 60f, 74.6f, 88.5f })
                    if (feet.x < x - 3.5f) return new GameWayGoal { Key = "l11:way:bridge" + x.ToString("F0", System.Globalization.CultureInfo.InvariantCulture), Point = new Vector3(x, feet.y, -117.7f), Radius = 3.2f, ArrivedText = stage };
                return new GameWayGoal { Key = "l11:way:tunnel", Point = new Vector3(93f, feet.y, -117.7f), Radius = 2.0f, ArrivedText = stage };
            }
            case "tunel":
                return ZoneGoal("l11:way:liftstart", "Room 8 (Train)/Triggers/Trigger LiftStart", new Vector3(98.0f, 0f, -117.6f), stage)
                    ?? ZoneGoal("l11:way:q3", "Room 7 (Fog)/Triggers/Trigger Enter Quest 3", new Vector3(108.2f, 0f, -115.3f), stage)
                    ?? new GameWayGoal { Key = "l11:way:station", Point = new Vector3(106f, feet.y, -117.0f), Radius = 1.2f, ArrivedText = stage };
            case "stacja":
            {
                var q3 = ZoneGoal("l11:way:q3", "Room 7 (Fog)/Triggers/Trigger Enter Quest 3", new Vector3(108.2f, 0f, -115.3f), stage);
                if (q3 != null) return q3;
                if (_liftMoving) return WaitGoal("l11:way:wait_lift", S("way.wait_lift"), LiftLook());
                if (_liftStoppedAt > 0f && now - _liftStoppedAt < 3f) return WaitGoal("l11:way:wait_lift_door", S("way.wait_lift_door"), LiftLook());
                var first = ZoneGoal("l11:way:wagon", "Room 8 (Train)/Game/Lift/TriggerFirstEnter", Vector3.zero);
                if (first != null)
                {
                    try { first.Point = first.Zone.bounds.center; first.Point.y = feet.y; } catch { }
                    return first;
                }
                if (Turret.Lift != null)
                {
                    var w = Turret.Lift.transform.position;
                    if (w.x < 130f) return new GameWayGoal { Key = "l11:way:wagon2", Point = new Vector3(w.x, feet.y, w.z), Radius = 0.8f };
                }
                return WaitGoal("l11:way:wait_lift", S("way.wait_lift"), LiftLook());
            }
            case "wagon":
            {
                if (Turret.Active) return null;
                if (Usable("Room 8 (Train)/Game/Lift/Lift ButtonStart"))
                    return UseGoal("l11:way:button", "Room 8 (Train)/Game/Lift/Lift ButtonStart", new Vector3(140.0f, 1.2f, -113.1f), "Lift ButtonStart", radius: 0.9f, arrived: S("way.arrived_button"));
                float lx = 0f;
                try { lx = Turret.Lift != null ? Turret.Lift.transform.position.x : 0f; } catch { }
                if (lx < 300f) return _liftMoving ? null : WaitGoal("l11:way:wait_radio", S("way.wait_radio"), null);
                if (_liftMoving) return WaitGoal("l11:way:wait_lift_end", S("way.wait_lift_end"), null);
                return WagonExit(feet) ?? (BkActive("Room 9 (Picture)/R9 Picture/Picture") ? PictureGoal(feet) : null);
            }
            case "peron":
            case "obraz":
                return BkActive("Room 9 (Picture)/R9 Picture/Picture") ? PictureGoal(feet) : null;
            case "pokoj9b":
                FitD9();
                return new GameWayGoal { Key = "l11:way:d9", Point = D9.Center - D9.Normal * D9.Approach, Radius = 0.3f, Door = D9, ArrivedText = S("way.arrived_door") };
            case "czarny":
                return RootZoneGoal("l11:way:ghost", GhostZone, new Vector3(-1.7f, 0f, -0.9f));
        }
        return null;
    }

    internal static readonly DoorDef D9 = new() { PathSuffix = "WorldRoom/DoorCage Start/DoorPhysic", RoomA = "pokoj9b", RoomB = "czarny", Center = new Vector3(-0.1f, 0f, 0f), Normal = Vector3.left };

    internal static readonly DoorDef D10 = new() { PathSuffix = "WorldRoom/DoorCage End/DoorPhysic", RoomA = "pokoj9b", RoomB = "czarny", Center = new Vector3(-7.12f, 0f, 0f), Normal = Vector3.right };

    private bool _d9Fitted, _d10Fitted;

    private void FitD10()
    {
        if (_d10Fitted) return;
        var cage = O.Go("Quest/Quest 3 Ghost/WorldRoom/DoorCage End");
        if (cage == null) return;
        _d10Fitted = true;
        try
        {
            var p = cage.transform.position;
            D10.Center = new Vector3(p.x, p.y, p.z);
            ModLog.Line("L11", FormattableString.Invariant($"drugie drzwi pokoju z pętlą: środek {p.x:F2};{p.y:F2};{p.z:F2} (z gry)"));
        }
        catch { }
    }

    private void FitD9()
    {
        FitD10();
        if (_d9Fitted) return;
        var cage = O.Go("Quest/Quest 3 Ghost/WorldRoom/DoorCage Start");
        if (cage == null) return;
        _d9Fitted = true;
        try
        {
            var p = cage.transform.position;
            D9.Center = new Vector3(p.x, p.y, p.z);
            ModLog.Line("L11", FormattableString.Invariant($"drzwi za plecami po przeniesieniu: środek {p.x:F2};{p.y:F2};{p.z:F2} (z gry)"));
        }
        catch { }
    }

    private bool _exitLogged;

    private GameWayGoal WagonExit(Vector3 feet)
    {
        var lift = Turret.Lift;
        if (lift == null) return null;
        try
        {
            var w = lift.transform.position;
            var zone = Bk("Room 8 (Train)/Trigger CloseLift");
            var to = zone != null ? zone.transform.position : new Vector3(367.2f, 0f, -117.2f);
            var n = new Vector3(0f, 0f, Mathf.Sign(to.z - w.z));
            var def = new DoorDef { RoomA = "wagon", RoomB = "peron", Center = new Vector3(w.x, feet.y, w.z + n.z * 1.1f), Normal = n, Approach = 0.7f };
            float side = def.Side(feet);
            if (!_exitLogged)
            {
                _exitLogged = true;
                ModLog.Line("L11", FormattableString.Invariant($"wyjście z wagonu: płaszczyzna drzwi {def.Center.x:F2};{def.Center.z:F2}, kierunek {n.z:F0}, wagon {w.x:F2};{w.z:F2}, gracz {feet.x:F2};{feet.z:F2}, strona {side:F2}"));
            }
            if (side > 0.2f) return null;
            return new GameWayGoal { Key = "l11:way:wagon_exit", Point = feet, Radius = 0.6f, Door = def, LookAt = def.Center + n * 2f + Vector3.up * 1.4f, ArrivedText = S("way.arrived_wagon_door") };
        }
        catch { return null; }
    }

    private GameWayGoal PictureGoal(Vector3 feet) => new()
    {
        Key = "l11:way:picture",
        Point = new Vector3(PicturePoint.x, feet.y, PicturePoint.z),
        Radius = 0.3f,
        LookAt = PictureCenter,
        ArrivedText = S("b.look_wait"),
    };

    private GameWayGoal RootZoneGoal(string key, string tail, Vector3 point)
    {
        var z = O.Go(tail);
        Collider zone = null;
        try { zone = z != null && z.activeInHierarchy ? z.GetComponent<Collider>() : null; } catch { }
        if (zone == null) return null;
        return new GameWayGoal { Key = key, Point = point, Zone = zone };
    }

    private GameObject _fallen;
    private Vector3 _fallenLast = new(float.NaN, 0f, 0f);

    private void FallenBlock()
    {
        var go = Bk("Room 7 (Fog)/Fridge/Fridge");
        if (go == null) return;
        try
        {
            if (_fallen != go)
            {
                _fallen = go;
                PathPlanner.ExtraBlockers.Clear();
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                    if (c != null && !c.isTrigger) PathPlanner.ExtraBlockers.Add(c);
                ModLog.Line("L11", $"przeszkoda po drugim przełączniku: zderzaczy {PathPlanner.ExtraBlockers.Count} dodanych do przeszkód drogi");
                PathPlanner.Bump("przeszkoda po drugim przełączniku", clearMarks: true);
            }
            var p = go.transform.position;
            if (float.IsNaN(_fallenLast.x) || (p - _fallenLast).sqrMagnitude > 0.0025f)
            {
                _fallenLast = p;
                PathPlanner.Bump("przeszkoda po drugim przełączniku w ruchu");
            }
        }
        catch { }
    }

    private float _guardAt = float.NegativeInfinity;

    private float _talkSeenAt = float.NegativeInfinity;
    private float _talkScanAt = float.NegativeInfinity;

    private bool TalkOn
    {
        get
        {
            ScanTalk();
            return Time.realtimeSinceStartup - _talkSeenAt < 3f && O.Active("Dialogues/Dialogue Fog Hello");
        }
    }

    private void ScanTalk()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _talkScanAt < 0.25f) return;
        _talkScanAt = now;
        var d = O.Go("Dialogues/Dialogue Fog Hello");
        if (d == null) return;
        try
        {
            if (!d.activeInHierarchy) return;
            var tr = d.transform;
            for (int i = 0; i < tr.childCount; i++)
                if (tr.GetChild(i).gameObject.activeSelf) { _talkSeenAt = now; return; }
        }
        catch { }
    }

    public bool MarchGuard(Target t, out string sentence)
    {
        sentence = null;
        if (t?.GameWay == null || Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Walk) return false;
        string room = Targets.PlayerRoom;
        if ((room == "wagon" || room == "peron" || room == "obraz") && Shooter != null && Shooter.MarchGuard(t.GameWay.Key, out sentence)) return true;
        if (room != "pietro" && room != "dom" && room != "mgla") return false;
        if (!TalkOn) return false;
        float now = Time.realtimeSinceStartup;
        if (now - _guardAt < 8f) { ModLog.Line("L11", $"strażnik rozmowy: drugie naciśnięcie w 8 s, idę ({t.GameWay.Key})"); _guardAt = float.NegativeInfinity; return false; }
        _guardAt = now;
        sentence = S("g.talk_guard");
        ModLog.Line("L11", $"strażnik rozmowy: rozmowa trwa, a „Dalsza droga” ({t.GameWay.Key}) prowadzi stąd; pierwsze naciśnięcie tylko ostrzega");
        return true;
    }

    private bool _hasLast;
    private Vector3 _lastFeet;
    private bool _picturePending;

    private void FarTick(string room, float now)
    {
        var feet = WorldRefs.FeetOrZero;
        if (_hasLast && !_shifted && Vector3.Distance(feet, _lastFeet) > 50f && _lastFeet.x > 370f && Mathf.Abs(feet.x) < 12f)
        {
            _shifted = true;
            ModLog.Line("L11", FormattableString.Invariant($"przeniesienie po obrazie: z {_lastFeet.x:F1};{_lastFeet.z:F1} do {feet.x:F1};{feet.z:F1}"));
            try { Targets.RefreshNow(); } catch { }
            try { PathPlanner.Reset(); } catch { }
            try { Walk.GameWay.Reset(); } catch { }
            SceneBeats.Important("l11.shift", S("b.shift"));

        }
        _lastFeet = feet;
        _hasLast = true;
        try { Shooter?.Poll(); } catch { }
        SilentSaveTick(now);
        GhostTick(room, now);
        if (Chase.Finished)
        {
            ScanTalk();
            EventTick(now);
            PrayerTick();
        }
    }

    private bool _ghostSeen, _ghostDone, _saveBaseSet;

    internal bool SilentSaved => _ghostDone;
    private float _ghostUsedAt = -1f;
    private DateTime _contBase = DateTime.MinValue, _saveBase = DateTime.MinValue;
    private const string GhostZone = "Quest/Quest 3 Ghost/Game/TriggerEnter First";

    private static DateTime WriteTime(string name)
    {
        try
        {
            var p = System.IO.Path.Combine(Application.persistentDataPath, "Save", name);
            return System.IO.File.Exists(p) ? System.IO.File.GetLastWriteTimeUtc(p) : DateTime.MinValue;
        }
        catch { return DateTime.MinValue; }
    }

    private static string SilentName()
    {
        try
        {
            var sl = WorldRefs.World?.GetComponent<Scene_Load>();
            var arr = sl?.nameLevelSaves;
            return arr != null && arr.Length > 0 ? arr[0] : null;
        }
        catch { return null; }
    }

    private static string ContinueFifth()
    {
        try
        {
            var p = System.IO.Path.Combine(Application.persistentDataPath, "Save", "Continue");
            if (!System.IO.File.Exists(p)) return null;
            var lines = System.IO.File.ReadAllText(p).Replace("\r", string.Empty).Split('\n');
            return lines.Length >= 5 ? lines[4].Trim() : null;
        }
        catch { return null; }
    }

    private void SilentSaveTick(float now)
    {
        if (_ghostDone || SceneKind.BeyondCoverage) return;
        string name = SilentName();
        if (_contBase == DateTime.MinValue) _contBase = WriteTime("Continue");
        if (!_saveBaseSet && name != null) { _saveBase = WriteTime(name); _saveBaseSet = true; }
        var z = O.Go(GhostZone);
        bool used = false;
        if (z != null)
        {
            try { if (z.activeInHierarchy) _ghostSeen = true; var te = z.GetComponent<Trigger_Event>(); used = te != null && te.enterTime; } catch { }
        }
        else if (_ghostSeen) used = true;
        if (!used) return;
        if (_ghostUsedAt < 0f) { _ghostUsedAt = now; ModLog.Line("L11", "strefa cichego zapisu zużyta"); }
        bool file = false;
        string how = null;
        if (name != null)
        {
            var c = WriteTime("Continue");
            if (c != _contBase && ContinueFifth() == name) { file = true; how = "plik Continue z nazwą cichego zapisu"; }
            var s = WriteTime(name);
            if (!file && s != _saveBase && s != DateTime.MinValue) { file = true; how = "nowy plik cichego zapisu"; }
        }
        if (!file && now - _ghostUsedAt < 2f) return;
        _ghostDone = true;
        ModLog.Line("L11", $"cichy zapis: {(file ? how : "sama strefa (pliku po 2 s nie było; zapis NIEPOTWIERDZONY plikiem)")}");
        ModLog.Line("SAVE", "gra zapisała postęp (cichy zapis na progu pokoju z pętlą; zasięg trwa dalej)");
        string text = Localization.Strings.T("msg.saved");
        Speech.Say(text, interrupt: true, context: "scene", allowRepeat: true, urgent: true);
        History.Add(text);
    }

    private float _sw1At = -1f, _sw2At = -1f;
    private bool _sw1Said, _sw2Said, _buttonSaid, _liftMoving;
    private float _liftX = float.NaN, _liftStillSince = -1f, _liftStoppedAt = -1f;
    private bool _sw1Was = true, _sw2Was = true;

    private bool _t1Logged, _t2Logged, _prayerLogged;
    private int _doorProbes;

    internal int DoorProbes => _doorProbes;
    private float _doorProbeAt = -1f;

    private void DoorProbe(float now)
    {
        if (_doorProbes >= 3 || Usable("Room 6 (City)/R6 Door") || !BkActive("Room 7 (Fog)")) return;
        if (_doorProbeAt < 0f) { _doorProbeAt = now + 1f; return; }
        if (now < _doorProbeAt) return;
        _doorProbeAt = now + 3f;
        _doorProbes++;
        var sb = new System.Text.StringBuilder();
        sb.Append($"otwór za przedsionkiem, próba {_doorProbes}:");
        var buf = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Collider>(16);
        foreach (var (x, z) in new[] { (29.7f, -105.6f), (29.7f, -105.85f), (29.7f, -106.1f), (29.3f, -105.85f), (30.1f, -105.85f), (29.7f, -106.6f) })
        {
            sb.Append(FormattableString.Invariant($" | {x:F1};{z:F2}:"));
            try
            {
                float? fy = PathPlanner.FloorAt(x, z, 0.1f);
                sb.Append(fy.HasValue ? FormattableString.Invariant($" podłoga {fy.Value:F2}") : " bez podłogi");
                var p1 = new Vector3(x, 0.1f + PathPlanner.BodyLow + 0.22f, z);
                var p2 = new Vector3(x, 0.1f + PathPlanner.BodyHigh - 0.22f, z);
                int n = Physics.OverlapCapsuleNonAlloc(p1, p2, 0.22f, buf, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = buf[i];
                    if (c == null) continue;
                    var b = c.bounds;
                    sb.Append(FormattableString.Invariant($" [{c.gameObject.name} w {c.transform.parent?.name ?? "-"} L{c.gameObject.layer} {(c.enabled ? "wł" : "wył")} x {b.min.x:F2}..{b.max.x:F2} z {b.min.z:F2}..{b.max.z:F2}]"));
                }
            }
            catch (Exception ex) { sb.Append(" " + ex.GetType().Name); }
        }
        var door = Bk("Room 6 (City)/R6 Door");
        try { sb.Append($" | drzwi: {(door == null ? "brak" : door.activeInHierarchy ? "aktywne" : "nieaktywne")}"); } catch { }
        ModLog.Line("L11-PROBE", sb.ToString());
    }

    private void EventTick(float now)
    {
        DoorProbe(now);
        if (!_t1Logged && Finished(LinesOf(1))) { _t1Logged = true; ModLog.Line("L11", "łamigłówka terminala 1 rozwiązana (według gry)"); }
        if (!_t2Logged && Finished(LinesOf(2))) { _t2Logged = true; ModLog.Line("L11", "łamigłówka terminala 2 rozwiązana (według gry)"); }
        if (!_prayerLogged)
        {
            try
            {
                var pz = Bk("Room 7 (Fog)/Triggers/Trigger PrayerZone")?.GetComponent<Trigger_Event>();
                if (pz != null && pz.enterTime) { _prayerLogged = true; ModLog.Line("L11", "STREFA rzeczy nieobowiązkowej na balkonie: gracz wszedł"); }
            }
            catch { }
        }
        bool sw1 = Usable("Room 7 (Fog)/House/Switch 1/SwitchBlock 1");
        if (_sw1Was && !sw1 && Finished(LinesOf(1)) && _sw1At < 0f) _sw1At = now;
        _sw1Was = sw1;
        if (_sw1At > 0f && !_sw1Said && (ElectroOpen(1) || now - _sw1At > 4f)) { _sw1Said = true; Event("l11.door1", S("b.door1")); }
        bool sw2 = Usable("Room 7 (Fog)/House/SwitchBlock 1");
        if (_sw2Was && !sw2 && Finished(LinesOf(2)) && _sw2At < 0f) _sw2At = now;
        _sw2Was = sw2;
        if (_sw2At > 0f && !_door2Said && (ElectroOpen(2) || now - _sw2At > 4.5f)) { _door2Said = true; Event("l11.door2", S("b.door2")); }
        if (_sw2At > 0f && !_sw2Said && BkActive("Room 7 (Fog)/Fridge")) { _sw2Said = true; _fridgeAt = now; }
        if (_fridgeAt > 0f && !_fridgeSaid && now - _fridgeAt > 4.6f) { _fridgeSaid = true; Event("l11.fridge", S("b.fridge")); }
        if (_sw2Said) FallenBlock();
        if (!_planeSaid && _sw2Said && (BkActive("Room 7 (Fog)/MonsterPlane") || ZoneUsed("Room 7 (Fog)/Triggers/Trigger DestroyMita")))
        {
            _planeSaid = true;
            ModLog.Line("L11", "strefa przy wyjściu z mgły: przelot i długi dźwięk");
            Event("l11.plane", Dir(S("b.plane"), PlanePoint()));
        }
        var l = Turret.Lift;
        if (l != null)
        {
            float x = float.NaN;
            try { x = l.transform.position.x; } catch { }
            if (!float.IsNaN(x))
            {
                bool moving = !float.IsNaN(_liftX) && Mathf.Abs(x - _liftX) > 0.004f;
                if (moving) { _liftStillSince = -1f; if (!_liftMoving) { _liftMoving = true; ModLog.Line("L11", FormattableString.Invariant($"wagon rusza (x {x:F1})")); if (x < 200f && InWagon(WorldRefs.FeetOrZero)) Event("l11.ride", S("b.ride")); } }
                else if (_liftMoving)
                {
                    if (_liftStillSince < 0f) _liftStillSince = now;
                    else if (now - _liftStillSince > 0.6f)
                    {
                        _liftMoving = false;
                        _liftStoppedAt = now;
                        ModLog.Line("L11", FormattableString.Invariant($"wagon stanął (x {x:F1})"));
                        if (x < 200f) Event("l11.lift_arrive", S("b.lift_arrive"));
                        else Event("l11.lift_end", S("b.lift_end"));
                    }
                }
                _liftX = x;
            }
        }
        if (!_buttonSaid && Usable("Room 8 (Train)/Game/Lift/Lift ButtonStart") && InWagon(WorldRefs.FeetOrZero))
        {
            _buttonSaid = true;
            Event("l11.button", S("b.button"));
        }
    }

    private bool _planeSaid;
    private bool _door2Said, _fridgeSaid;
    private float _fridgeAt = -1f;

    private bool ElectroOpen(int no)
    {
        var go = Bk("Room 7 (Fog)/House/ElectroDoor " + (no == 1 ? "1" : "2"));
        if (go == null) return false;
        try { var c = go.GetComponentInChildren<BoxCollider>(true); return c != null && !c.enabled; } catch { return false; }
    }

    private Vector3 PlanePoint()
    {
        var feet = WorldRefs.FeetOrZero;
        try
        {
            var r = Bk("Room 7 (Fog)/MonsterPlane/MonsterPlane/Body")?.GetComponent<Renderer>();
            if (r != null)
            {
                var c = r.bounds.center;
                if (c.x > -20f && c.x < 90f && c.z > -180f && c.z < -135f) return c;
            }
        }
        catch { }
        return new Vector3(20f, feet.y, -157f);
    }

    private static string Dir(string text, Vector3? at)
    {
        try { return at.HasValue ? BeatDirection.Apply(text, at.Value) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private bool ZoneUsed(string tail)
    {
        var z = Bk(tail);
        if (z == null) return false;
        try { var te = z.GetComponent<Trigger_Event>(); return te != null && te.enterTime; } catch { return false; }
    }

    private static void Event(string id, string text)
    {
        if (SceneBeats.HasFired(id)) return;
        SceneBeats.Once(id, text, maxReturns: 1);
    }

    private static void Place(string id, string text) => SceneBeats.Once(id, text, maxReturns: 1);

    private bool? _platformRemind;

    private void FarBeats(string room, float now)
    {
        if (room == "mgla" || room == "dom") Place("l11.fog", S("b.fog"));
        if (room == "dom") Place("l11.house", S("b.house"));
        if (room == "pietro") Place("l11.upper", S("b.upper"));
        if (room == "most")
        {
            Place("l11.bridge", S("b.bridge"));
            if (WorldRefs.FeetOrZero.x > 60f) Place("l11.bridge2", S("b.bridge2"));
        }
        if (room == "tunel") Place("l11.station", S("b.station"));
        if (room == "stacja") Place("l11.station2", S("b.station2"));
        if (room == "wagon") Place("l11.wagon", S("b.wagon"));
        if (room == "peron")
        {
            _platformRemind ??= Shooter != null && Shooter.NeedsReminder();
            Place("l11.platform", S("b.platform") + (_platformRemind.Value ? " " + S("sh.remind") : string.Empty));
        }
        if (room == "obraz") Place("l11.picture_room", S("b.picture_room"));
    }
}
#endif
