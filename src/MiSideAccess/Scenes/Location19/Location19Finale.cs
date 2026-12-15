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
    private static readonly string[] SwordLooks = { "TriggerLook Talk 1", "TriggerLook Talk 2", "TriggerLook Click" };
    private static readonly string[] PushLooks = { "Trigger Look", "Trigger Look Fingers", "Trigger Look NoHands" };

    private string _lookHold;
    private float _lookHoldAt, _lookAt;
    private string _lookWas;
    private float _lookArmedAt = -1f;
    private bool _cutWas, _fallSeen, _farewellFall, _levelDone, _exitSelected;
    private bool _upSeen, _crying, _specsOff, _katanaHeld;
    private float _openAt = -1f;
    private float _exitSelectAt;
    private float _swordSince = -1f;
    private string _playerClipWas, _bodyClipWas;

    private void FinaleReset()
    {
        _lookHold = null;
        _lookWas = null;
        _lookArmedAt = -1f;
        _cutWas = _fallSeen = _farewellFall = _levelDone = _exitSelected = false;
        _upSeen = _crying = _specsOff = false;
        _openAt = -1f;
        if (_katanaHeld) KatanaHeld(false);
        _exitSelectAt = 0f;
        _swordSince = -1f;
        _playerClipWas = _bodyClipWas = null;
        _vis.Clear();
        _visAt = -1f;
        _kickAt = -1f;
        _exitLogged = false;
    }

    internal (Transform T, bool Hold, string Name)? ArmedLook()
    {
        foreach (var (anim, names, hold) in new[] { (Anim.Sword, SwordLooks, false), (Anim.Push, PushLooks, true) })
        {
            if (!AnimActive(anim)) continue;
            var root = AnimRoot(anim);
            if (root == null) continue;
            foreach (var n in names)
            {
                Transform t = null;
                try { t = root.Find(n); } catch { }
                if (t == null) continue;
                try
                {
                    if (!t.gameObject.activeInHierarchy) continue;
                    var me = t.GetComponent<Trigger_MouseEvent>();
                    if (me == null || !me.enabled) continue;
                }
                catch { continue; }
                return (t, hold, n);
            }
        }
        return null;
    }

    private static Vector3? BoxCenter(Transform t)
    {
        try { var c = t.GetComponent<Collider>(); return c != null ? c.bounds.center : t.position; } catch { return null; }
    }

    private void GirlRemote()
    {
        var look = ArmedLook();
        if (look == null)
        {
            var c = _talkThing;
            if (c != null && c.Usable) { Interact.Remote(c); return; }
            Say(Localization.Strings.T("walk.remote_fail"));
            return;
        }
        var p = BoxCenter(look.Value.T);
        if (!p.HasValue) { Say(Localization.Strings.T("walk.not_now")); return; }
        if (!Gameplay.GameplayGate.CanTurnView(out _)) { Say(Localization.Strings.T("walk.not_now")); return; }
        Look.CancelAround("postać");
        Look.AimAt(p.Value);
        _lookAt = Now;
        var feet = WorldRefs.FeetOrZero;
        float d = new Vector2(p.Value.x - feet.x, p.Value.z - feet.z).magnitude;
        ModLog.Line(look.Value.Hold ? "L19-GAZE7" : "L19-GAZE6", FormattableString.Invariant($"G: wzrok na bryłę gry „{look.Value.Name}” wokół postaci, {d:F2} m{(look.Value.Hold ? ", trzymanie" : string.Empty)}"));
        if (look.Value.Hold) { _lookHold = look.Value.Name; _lookHoldAt = Now; }
        Say(look.Value.Hold ? S("gaze.girl_hold") : S("gaze.girl"));
    }

    private void LookTick()
    {
        var look = ArmedLook();
        string name = look?.Name;
        if (name != _lookWas)
        {
            if (_lookWas != null) ModLog.Line(Array.IndexOf(PushLooks, _lookWas) >= 0 ? "L19-GAZE7" : "L19-GAZE6", $"gra zareagowała na spojrzenie „{_lookWas}” (bryła zniknęła){(name != null ? $"; teraz czynna „{name}”" : string.Empty)}");
            else if (name != null) ModLog.Line(Array.IndexOf(PushLooks, name) >= 0 ? "L19-GAZE7" : "L19-GAZE6", $"gra czeka na spojrzenie: czynna bryła „{name}”");
            _lookWas = name;
            _lookArmedAt = name != null ? Now : -1f;
            Targets.MarkDirty("spojrzenie");
        }
        if (name != null && _lookArmedAt > 0f && Now - _lookArmedAt > 6f && Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk && Now - Dialogue3DReader.LastAt > 3f && !Speech.ProtectedBusy())
        {
            bool hold = Array.IndexOf(PushLooks, name) >= 0;
            bool first = name == SwordLooks[0] || name == PushLooks[0];
            string key = first ? (hold ? "s.look_wait_hold" : "s.look_wait") : (hold ? "s.look_again_hold" : "s.look_again");
            string armedName = name;
            SceneBeats.Once("l19.look." + name, S(key), valid: () => ArmedLook()?.Name == armedName, maxReturns: 1);
        }
        if (_step == 6 && !Lines.Contains(173) && name == null && Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk)
        {
            if (_swordSince < 0f) _swordSince = Now;
            else if (Now - _swordSince > 25f && !Locomotion.Active) Once("l19.sword_wait", S("s.sword_wait"));
        }
        if (_lookHold == null) return;
        if (name != _lookHold)
        {
            ModLog.Line("L19-GAZE7", FormattableString.Invariant($"trzymanie wzroku: gra zareagowała po {Now - _lookHoldAt:F1} s"));
            _lookHold = null;
            return;
        }
        if (Now - _lookHoldAt > 8f || Locomotion.Active)
        {
            ModLog.Line("L19-GAZE7", $"trzymanie wzroku przerwane ({(Locomotion.Active ? "marsz" : "8 s bez reakcji gry")})");
            _lookHold = null;
            if (!Locomotion.Active) Say(S("gaze.hold_lost"));
            return;
        }
        var p = BoxCenter(look.Value.T);
        if (!p.HasValue || !Gameplay.GameplayGate.CanTurnView(out _)) return;
        var eyes = WorldRefs.Eyes ?? WorldRefs.FeetOrZero + Vector3.up * 1.6f;
        if (Mathf.Abs(Geo.Delta(Look.Yaw, Geo.Bearing(eyes, p.Value))) > 3f) Look.AimAt(p.Value);
    }

    private int _pushTypeWas = -1;

    private void Finale67Tick(string body)
    {
        bool walk = Gameplay.GameplayGate.InWalkFamily && !Gameplay.MinigameHost.Owns;
        string room = Targets.PlayerRoom;
        if (_step == 6 && walk && room == "salon" && !Lines.Contains(176) && !SceneBeats.HasFired("l19.sword")) Once("l19.sword", Dir(WS("s.sword"), GirlAt));
        bool cut = O.Active(HouseCommon.Main + "/KatanaSwordCase/Particle Click");
        if (cut && !_cutWas && _step >= 6)
        {
            bool v = InView("cięcie");
            ModLog.Line("L19-CUT6", $"błysk przy stojaku: rzeźba na stoliku rozpada się ({(v ? "w kadrze" : "poza kadrem")})");
            float cutAt = Now;
            Important("l19.cut", Dir(S("b.cut"), O.PosOf(HouseCommon.Main + "/LivingTable/SlicedStatue", new Vector3(0.17f, 0.69f, -2.32f))), () => Now - cutAt < 8f);
        }
        _cutWas = cut;
        if (_step == 6 && body == "Drop" && BodyClipTime() >= 1.4f) Once("l19.katana_down", WS("s.katana_down"));
        KatanaTick();
        if (walk && room == "sypialnia" && GlitchPending(4)) Important("l19.bedroom_lag", S("b.bedroom_lag"), () => LagStill(4));
        if (_step == 7)
        {
            int pt = -1;
            try { pt = Loc?.pushType ?? -1; } catch { }
            if (pt != _pushTypeWas) { ModLog.Line("L19-PUSH", $"pushType {_pushTypeWas} -> {pt}"); _pushTypeWas = pt; }
            if (walk && room == "sypialnia" && !Lines.Contains(204) && !SceneBeats.HasFired("l19.push")) Once("l19.push", Dir(WS("s.push"), GirlAt));
            if (body == "Lies down") Once("l19.on_side", WS("s.on_side"));
            if (pt == 1) Once("l19.push_fingers", WS("s.push_fingers"));
            if (pt == 2 || body == "Next NoHands") Important("l19.push_nohands", WS("b.push_nohands"));
            if (body == "Fall" && !_fallSeen) { _fallSeen = true; ModLog.Line("L19-PUSH", "klip upadku"); }
            if (_fallSeen)
            {
                bool other = body != null && body != "Fall";
                float t = body == "Fall" ? BodyClipTime() : 0f;
                if (other || t >= 1.5f) Important("l19.push_fall", WS("b.push_fall"));
                if (t >= 9.3f) Once("l19.push_up", WS("s.push_up"));
                if (other || t >= 10.5f) _upSeen = true;
            }
        }
        if (_step == 7 && Lines.Contains(240) && !_levelDone)
        {
            _levelDone = true;
            try
            {
                float was = Look.Pitch;
                if (was > 20f && Gameplay.GameplayGate.CanTurnView(out _))
                {
                    var eyes = WorldRefs.Eyes ?? WorldRefs.FeetOrZero + Vector3.up * 1.6f;
                    float yaw = Look.Yaw * Mathf.Deg2Rad;
                    Look.AimAt(eyes + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 3f);
                    ModLog.Line("L19-GAZE7", FormattableString.Invariant($"po spojrzeniach wzrok na wysokość oczu (było {was:F0}°)"));
                }
            }
            catch { }
        }
    }

    private void KatanaTick()
    {
        bool held = false;
        try
        {
            var k = O.Go(HouseCommon.Main + "/KatanaSwordCase");
            var b = Body();
            held = k != null && b != null && k.transform.IsChildOf(b.transform);
        }
        catch { }
        if (held == _katanaHeld) return;
        KatanaHeld(held);
        ModLog.Line("L19-KATANA", held ? "w ręce postaci: wpis wyposażenia ukryty" : "odłożona: wpis wyposażenia znów na liście");
        Targets.MarkDirty("katana");
    }

    private void KatanaHeld(bool held)
    {
        _katanaHeld = held;
        var d = Location19Furniture.All.FirstOrDefault(x => x.Id == "salon.stojak");
        if (d != null) d.Room = held ? null : "salon";
    }

    private Transform _q3;
    private float _q3At = float.NegativeInfinity;

    internal Transform Q3
    {
        get
        {
            if (_q3 != null && WorldRefs.Alive(_q3)) return _q3;
            if (Now - _q3At < 1f) return null;
            _q3At = Now;
            _q3 = Quest("Quest 3 ");
            return _q3;
        }
    }

    internal bool FarewellActive { get { var q = Q3; try { return q != null && q.gameObject.activeInHierarchy; } catch { return false; } } }

    internal bool ExitReady
    {
        get
        {
            var q = Q3;
            try { var t = q?.Find("Interactive ExitLocation"); return t != null && t.gameObject.activeInHierarchy; } catch { return false; }
        }
    }

    private readonly List<(string Text, bool Important)> _vis = new();
    private float _visAt = -1f;

    private void Visual(string id, string text, bool important)
    {
        if (string.IsNullOrEmpty(text) || SceneBeats.HasFired(id)) return;
        if (important)
        {
            if (!SceneBeats.Important(id, text, speak: false)) return;
            text = SceneBeats.LastImportantText ?? text;
        }
        else
        {
            SceneBeats.Skip(id);
            ModLog.Line("BEAT", $"{id}: {text} (lokacja [{SceneKind.BuildIndex}], przed kwestią)");
            History.Add(text);
        }
        if (_vis.Count == 0) _visAt = Now;
        _vis.Add((text, important));
    }

    public string LinePrefix(Dialogue_3DText d, int index)
    {
        if (index == 272 && _step == 8)
        {
            if (InView("upuszcza okulary")) Visual("l19.drop", WS("s.drop"), false);
            else ModLog.Line("L19-VIEW", "upuszczenie okularów: poza kadrem, bez zdania");
        }
        if (_vis.Count == 0) return null;
        string s = string.Join(" ", _vis.Select(v => v.Text));
        ModLog.Line("L19-VIS", $"obraz przed kwestią [{index}]: {s}");
        _vis.Clear();
        _visAt = -1f;
        return s;
    }

    private void FlushVisual()
    {
        if (_vis.Count == 0 || Now - _visAt < 2f) return;
        bool imp = _vis.Any(v => v.Important);
        string text = string.Join(" ", _vis.Select(v => v.Text));
        _vis.Clear();
        _visAt = -1f;
        Speech.Track(text);
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: imp ? -1 : 1, important: imp);
    }

    private bool InView(string what)
    {
        var b = Body();
        var cam = WorldRefs.CameraT;
        if (b == null || cam == null) { ModLog.Line("L19-VIEW", $"{what}: brak postaci albo kamery"); return false; }
        try
        {
            var target = b.transform.position + Vector3.up * 0.8f;
            var to = target - cam.position;
            float ang = Vector3.Angle(cam.forward, to);
            float dist = to.magnitude;
            bool on = ang < 50f && dist < 8f;
            ModLog.Line("L19-VIEW", FormattableString.Invariant($"{what}: kąt kamery do postaci {ang:F0}°, {dist:F1} m: {(on ? "w kadrze" : "poza kadrem")}"));
            return on;
        }
        catch { return false; }
    }

    private float _kickAt = -1f;
    private Vector3 _kickCam0;
    private float _kickYaw0, _kickMaxMove, _kickMaxTurn;
    private bool _exitLogged;

    private void FarewellTick(string body, string player)
    {
        if (!FarewellActive && !ExitReady) { FlushVisual(); return; }
        if (ExitReady && !_exitSelected && Now - _exitSelectAt > 0.5f && Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk)
        {
            _exitSelectAt = Now;
            Targets.RefreshNow();
            var ex = Targets.All.FirstOrDefault(t => t.Path != null && t.Path.EndsWith("Interactive ExitLocation", StringComparison.Ordinal));
            if (ex != null)
            {
                _exitSelected = true;
                WalkNav.Select(ex);
                ModLog.Line("L19-EXIT", "wyjście czynne: drzwi wejściowe zaznaczone na liście (Enter wychodzi)");
            }
        }
        if (player != null && player != _playerClipWas && player.Contains("Player Open Normal")) { _openAt = Now; InView("drzwi"); Visual("l19.corridor", S("b.corridor"), true); }
        if (_openAt > 0f && player != null && player.Contains("Player Open Normal") && !SceneBeats.HasFired("l19.door_shut"))
        {
            float since = Now - _openAt;
            if (since > 5.2f || (since > 2f && DoorClosing()))
            {
                float shutAt = Now;
                SceneBeats.Once("l19.door_shut", WS("s.door_shut"), valid: () => Now - shutAt < 2f, maxReturns: 1);
                CharacterSight.NoteDescribed(GirlDef.Key);
            }
        }
        if (player != null && player.Contains("Player Kick") && _playerClipWas != player)
        {
            var cam = WorldRefs.CameraT;
            if (cam != null) { _kickAt = Now; _kickCam0 = cam.position; _kickYaw0 = cam.eulerAngles.y; _kickMaxMove = 0f; _kickMaxTurn = 0f; }
            bool seen = InView("kopnięcie");
            Visual("l19.kick", seen ? WS("s.kick") : S("s.kick_felt"), false);
        }
        if (_kickAt > 0f)
        {
            var cam = WorldRefs.CameraT;
            if (cam != null)
            {
                _kickMaxMove = Mathf.Max(_kickMaxMove, Vector3.Distance(cam.position, _kickCam0));
                _kickMaxTurn = Mathf.Max(_kickMaxTurn, Mathf.Abs(Mathf.DeltaAngle(cam.eulerAngles.y, _kickYaw0)));
            }
            if (Now - _kickAt > 2.5f)
            {
                ModLog.Line("L19-KICK", FormattableString.Invariant($"pomiar kopnięcia: kamera przesunięta najwyżej o {_kickMaxMove:F2} m, obrót najwyżej {_kickMaxTurn:F0}°, klip gracza teraz {player ?? "-"}, ruch zablokowany {PlayerHeld()}"));
                _kickAt = -1f;
            }
        }
        if (body != null && body != _bodyClipWas)
        {
            if (body.EndsWith(" Next Fan", StringComparison.Ordinal)) { if (InView("wachlowanie")) Visual("l19.fan", WS("s.fan"), false); }
            else if (body.EndsWith(" Show Place", StringComparison.Ordinal)) { if (InView("pokazuje dom")) Visual("l19.show", WS("s.show"), false); }
            else if (body.EndsWith(" Desciende Hands", StringComparison.Ordinal)) { if (InView("opuszcza ręce")) Once("l19.sad", WS("s.sad_seen")); }
            else if (body.EndsWith(" Fall", StringComparison.Ordinal) && body != "Fall") { _farewellFall = true; InView("upadek"); Visual("l19.fall", WS("b.fall"), true); }
            if (body.Contains(" Drop ", StringComparison.Ordinal)) _specsOff = true;
            if (body.Contains(" Cry", StringComparison.Ordinal)) _crying = _specsOff = true;
        }
        if (player != null && player != _playerClipWas)
        {
            if (player.Contains("Player HelpSit")) Once("l19.sit", S("s.sit"));
            else if (player.Contains("Player HelpStop")) { bool v = InView("wstajesz"); Once("l19.stay", (v ? WS("s.stay_seen") : S("s.stay")) + " " + S("s.exit_ready")); }
            else if (player == "Player Open" && !_exitLogged)
            {
                _exitLogged = true;
                ModLog.Line("L19-EXIT", $"Enter na wyjściu: klip gracza „Player Open”; scen rozgrywki wczytanych {SceneKind.LoadedGameplayScenes}");
            }
        }
        FlushVisual();
    }

    private bool DoorClosing()
    {
        try { var a = O.Go(HouseCommon.H + "General/RoomDoorCage Exit/Door/AudioClose")?.GetComponent<AudioSource>(); return a != null && a.isPlaying; }
        catch { return false; }
    }

    private static bool PlayerHeld()
    {
        try { var pm = WorldRefs.PlayerMove; return pm != null && pm.dontMove; } catch { return false; }
    }

    private void FinaleTick()
    {
        string body = BodyClip();
        string player = PlayerClip();
        LookTick();
        Finale67Tick(body);
        FarewellTick(body, player);
        if (body != _bodyClipWas && body != null && _step >= 6) ModLog.Line("L19-CLIP", $"postać: {body}");
        _bodyClipWas = body ?? _bodyClipWas;
        _playerClipWas = player;
    }

    private bool FarewellHold(out string sentence)
    {
        sentence = null;
        if (!FarewellActive || ExitReady) return false;
        bool held = false;
        try { var pm = WorldRefs.PlayerMove; held = pm != null && (pm.dontMove || pm.animationRun); } catch { }
        if (!held) return false;
        sentence = S("hold.farewell");
        return true;
    }
}
#endif
