#if FULL
using System.Globalization;
using System.Text.RegularExpressions;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location6;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location6Solver
{
    private static readonly PlanRunner R = new("scena 8");
    private static bool _built;
    private static Location6Profile Profile => SceneProfiles.Current as Location6Profile;
    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string S(string key) => Location6Strings.Get(key);

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    private static int Hint()
    {
        try { return WorldRefs.World?.indexHint ?? -1; } catch { return -1; }
    }

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        Watch();
        Judge();
        if (_seqRunning) RealTimeEarPilot.Tick();
        R.Tick();
    }

    public static void DumpState()
    {
        string extra = $"sekwencja {SequenceHost.Owns}, próba {SequenceHost.Try}, słuchacz {RealTimeEarPilot.On}/{RealTimeEarPilot.Attempt}, cel {Hint()}";
        R.DumpState(extra);
    }

    private static void Build()
    {
        R.Clear();
        if (FullPlayAutopilot.Variant("sejf")) { KeypadTest.Build8(R, DownStairs()); return; }
        bool fail1 = FullPlayAutopilot.Variant("porazka1");
        bool wait = FullPlayAutopilot.Variant("czekaj");
        bool auto = FullPlayAutopilot.Variant("automat");
        bool chain = SceneKind.Entry == LocationEntry.Chain;
        Log("TEST-STEP", $"scena 8: wejście {(chain ? "łańcuch" : "menu")}; wariant {(auto ? "automat" : fail1 ? "porazka1" : wait ? "czekaj" : "naiwny")}");
        if (!auto) { Config.Settings.SequenceAutoGuide.Value = false; Log("TEST-STEP", "scena 8: automat wyłączony na czas testu (wariant ze słuchaczem)"); }

        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 60f));
        R.Add(R.WaitFor("tryb chodzenia", () => GameplayGate.Mode == GameplayMode.Walk, 40f, soft: true));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("start"));
        R.Add(R.Do("F1 na starcie", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(1.5f));
        R.Add(R.Do("sam Shift: start", FullProbes.ShiftBegin));
        R.Add(R.Sleep(1.5f));
        R.Add(R.Do("sam Shift: koniec", FullProbes.ShiftEnd));
        R.Add(R.KeysTest("klawisze moda na starcie", new List<(string, KeyCode, KeyCode[], float)>
        {
            ("Page Down", Keys.ItemNext, Array.Empty<KeyCode>(), 0.3f),
            ("Page Up", Keys.ItemPrev, Array.Empty<KeyCode>(), 0.3f),
            ("Shift z Page Down", Keys.ItemNext, new[] { KeyCode.LeftShift }, 0.3f),
            ("Home", Keys.ItemRead, Array.Empty<KeyCode>(), 0.3f),
            ("End", Keys.ItemDescribe, Array.Empty<KeyCode>(), 0.3f),
            ("B", Keys.Where, Array.Empty<KeyCode>(), 0.3f),
            ("F2", Keys.Info2, Array.Empty<KeyCode>(), 0.7f),
            ("F3", Keys.Info3, Array.Empty<KeyCode>(), 0.7f),
            ("F4", Keys.Info4, Array.Empty<KeyCode>(), 0.7f),
        }));

        R.AddCritical(DownStairs());
        R.AddCritical(R.Go(S("t.cage"), wait: 20f));
        R.Add(R.WaitFor("zdarzenie przy klatce (po fakcie)", () => !(Profile?.Exists(Location6Profile.NearZone) ?? true), 25f, soft: true));
        R.AddCritical(R.WaitFor("cel 1", () => Hint() == 1, 180f));
        R.Add(R.WaitQuiet(25f));
        R.Add(R.Do("F4 po celu 1", () => R.Press(Keys.Info4, "F4")));
        R.Add(R.Sleep(1.5f));

        R.Add(R.Go("Kanapa narożna"));
        R.Add(R.Do("rozglądanie przy kanapie", () => R.Press(Keys.TurnBack, "rozglądanie", KeyCode.LeftShift)));
        R.Add(R.WaitFor("koniec rozglądania", () => !Look.LookingAround, 20f, soft: true));
        R.AddCritical(R.WaitFor("klucz na liście", () => R.Has(S("oi.key")), 25f));
        R.Add(R.Go(S("oi.key")));
        R.AddCritical(R.Use(S("oi.key")));
        R.Add(R.WaitFor("klucz przy sobie", () => Inventory.Items().Any(x => x.Name == S("item.key")), 15f));
        R.Add(R.Do("F3 z kluczem", () => R.Press(Keys.Info3, "F3")));
        R.Add(R.Sleep(1.2f));

        R.Add(R.Go(S("t.cage")));
        R.Add(R.Use(S("t.cage")));
        R.AddCritical(R.KeyHintE("Załóż pierścień", 150f));
        R.Add(R.WaitFor("rozmowa z postacią dostępna", () => Profile?.Active(Location6Profile.Talk) ?? false, 150f));
        R.Add(R.WaitQuiet(25f));
        R.Add(R.WaitWalk(20f));
        if (wait)
        {
            R.Add(R.Use(S("t.cage")));
            R.Add(R.WaitChoiceOpen("pierwszy raz", 20f));
            R.Add(R.Choose("temat bez ikony", () => FirstWhere((a, e) => !a && !e)));
            R.Add(R.WaitFor("rozmowa po temacie", () => !ChoiceReader.Open && (Profile?.Active(Location6Profile.Talk) ?? false) && GameplayGate.Mode == GameplayMode.Walk, 120f));
            R.Add(R.WaitQuiet(20f));
            R.Add(R.WaitWalk(20f));
            R.Add(R.Use(S("t.cage")));
            R.Add(R.WaitChoiceOpen("drugi raz", 20f));
            R.Add(R.Choose("wyjście z rozmowy", () => FirstWhere((a, e) => e)));
            R.Add(R.WaitWalk(20f));
            R.Add(R.Sleep(1.0f));
        }
        R.Add(R.Use(S("t.cage")));
        R.Add(R.WaitChoiceOpen("temat dalej", 20f));
        R.AddCritical(R.Choose("temat ze strzałką", () => FirstWhere((a, e) => a)));
        R.AddCritical(R.WaitFor("cel 2", () => Hint() == 2, 180f));
        R.Add(R.WaitQuiet(20f));

        R.Add(R.Go(S("oi.console")));
        R.AddCritical(R.Use(S("oi.console")));
        R.AddCritical(R.KeyHintE("Znajdź przycisk", 180f));
        R.AddCritical(R.HoldE("Przytrzymaj", 90f));
        R.AddCritical(R.WaitFor("sekwencja", () => SequenceHost.Owns, 90f));

        R.Add(R.Sleep(1.2f));
        var seqKeys = new List<(string, KeyCode, KeyCode[], float)>();
        if (!auto) seqKeys.Add(("Shift z Enter", Keys.Use, new[] { KeyCode.LeftShift }, 0.4f));
        seqKeys.AddRange(new List<(string, KeyCode, KeyCode[], float)>
        {
            ("lewy Alt z Home", Keys.ItemRead, new[] { KeyCode.LeftAlt }, 0.4f),
            ("G", Keys.RemoteUse, Array.Empty<KeyCode>(), 0.4f),
            ("Caps Lock", KeyCode.CapsLock, Array.Empty<KeyCode>(), 0.2f),
            ("lewy Ctrl", KeyCode.LeftControl, Array.Empty<KeyCode>(), 0.2f),
            ("F1 dwa razy", Keys.Info1, Array.Empty<KeyCode>(), 0.05f),
            ("F1 dwa razy (drugie)", Keys.Info1, Array.Empty<KeyCode>(), 0.6f),
            ("F4 w sekwencji", Keys.Info4, Array.Empty<KeyCode>(), 0.7f),
        });
        R.Add(R.KeysTest("klawisze w sekwencji", seqKeys));
        R.AddCritical(auto ? Location6AutoTest.Step(R) : SequenceStep(fail1, wait));
        R.Add(R.WaitFor("próg następnej sceny", () => SceneKind.BeyondCoverage || SceneKind.BuildIndex != SceneKind.SixthLocationIndex, 60f));
    }

    private static PlanRunner.Step DownStairs()
    {
        PlanRunner.Step inner = null;
        return new PlanRunner.Step
        {
            Name = "na dół schodów (gdy na górze)",
            Timeout = 110f,
            Init = () => inner = null,
            Run = () =>
            {
                if (inner == null)
                {
                    Targets.RefreshNow();
                    if (Targets.PlayerRoom != "schody") { Log("TEST-STEP", $"na dole już jestem (pokój {Targets.PlayerRoom})"); return PlanRunner.St.Done; }
                    inner = R.Go(S("t.stairs_down"));
                    inner.Init();
                }
                return inner.Run();
            },
        };
    }

    private static int FirstWhere(Func<bool, bool, bool> pred)
    {
        var a = ChoiceReader.Arrows;
        var e = ChoiceReader.Exits;
        for (int i = 0; i < a.Count && i < e.Count; i++) if (pred(a[i], e[i])) return i;
        return -1;
    }

    private static bool _seqRunning;
    private static bool _fallbackUsed;
    private static float _bypassAt = -1f;
    private static bool _bypassChecked;

    private static PlanRunner.Step SequenceStep(bool fail1, bool wait)
    {
        float start = 0f;
        bool guided = false, bypassed = false;
        float guidedAt = 0f;
        return new PlanRunner.Step
        {
            Name = "sekwencja (słuchacz)",
            Timeout = 660f,
            Init = () =>
            {
                start = Now;
                _seqRunning = true;
                RealTimeEarPilot.Start("sekwencja sceny 8", n =>
                {
                    if (fail1 && n == 1) return "stoj";
                    if (wait && n == 1) return "czekaj";
                    return "naiwna";
                }, A11y.Sound.ModAudio.LatencyMs);
            },
            Run = () =>
            {
                bool fallback = FullPlayAutopilot.StartLocation == 0 && RealTimeEarPilot.Attempt >= 6;
                if (fallback && !guided && SequenceHost.Current != null && !AutoGuide.Active)
                {
                    _fallbackUsed = true;
                    Log("TEST-INFO", "scena 8: automat moda jako zapas po pięciu próbach słuchacza (łańcuch)");
                    guided = true;
                    guidedAt = Now;
                    RealTimeEarPilot.Stop("zapas: automat");
                    R.Press(Keys.ItemRead, "Shift z Home: automat (zapas)", KeyCode.LeftShift);
                }
                bool free = false;
                try
                {
                    var pmf = WorldRefs.PlayerMove;
                    free = pmf != null && !pmf.animationRun && GameplayGate.Mode == GameplayMode.Walk
                           && !(SequenceHost.Current?.Failing ?? true) && !(pmf.rb != null && pmf.rb.isKinematic);
                }
                catch { free = false; }
                if (guided && _fallbackUsed && !bypassed && Now - guidedAt > 30f && SequenceHost.Owns && free)
                {
                    bypassed = true;
                    try
                    {
                        var zone = Profile?.O.Go(Location6Profile.Exit)?.GetComponent<Collider>();
                        var pm = WorldRefs.PlayerMove;
                        if (zone != null && pm != null)
                        {
                            var dest = zone.bounds.center; dest.y = zone.bounds.min.y + 0.05f;
                            pm.moveV = 0; pm.moveH = 0;
                            pm.TeleportPlayer(dest, 0f);
                            _bypassAt = Now;
                            Log("TEST-BYPASS", $"scena 8: opcja awaryjna nie wyprowadziła w 30 s; przeniesienie testu w strefę wyjścia {dest.x:F2};{dest.y:F2};{dest.z:F2}, postać wolna (warunek S8 SEQ ESCAPE niespełniony)");
                        }
                        else Log("TEST-BYPASS", "scena 8: obejście niemożliwe (brak strefy wyjścia albo postaci)");
                    }
                    catch (Exception ex) { ModLog.Call("TeleportPlayer (TEST-BYPASS scena 8)", ex); }
                }
                if (bypassed && _bypassAt > 0f && Now - _bypassAt > 0.5f && !_bypassChecked)
                {
                    _bypassChecked = true;
                    var fb = WorldRefs.FeetOrZero;
                    Log("TEST-BYPASS", $"scena 8: po przeniesieniu postać w {fb.x:F2};{fb.y:F2};{fb.z:F2}");
                }
                if (!SequenceHost.Owns || RealTimeEarPilot.Exited)
                {
                    if (!SequenceHost.Owns || Now - start > 1f)
                    {
                        _seqRunning = false;
                        RealTimeEarPilot.Stop(RealTimeEarPilot.Exited ? "wyjście usłyszane" : "koniec sekwencji");
                        Log("TEST-STEP", $"sekwencja: koniec po {Now - start:F0} s, prób słuchacza {RealTimeEarPilot.Attempt}");
                        return PlanRunner.St.Done;
                    }
                }
                if (RealTimeEarPilot.Attempt > (FullPlayAutopilot.StartLocation == 0 ? 10 : 7))
                {
                    _seqRunning = false;
                    RealTimeEarPilot.Stop("ponad 7 prób");
                    return PlanRunner.St.Failed;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private sealed class Watched
    {
        public string Name;
        public Func<bool> Armed, Fired;
        public bool WasArmed, Logged;
        public float ArmedAt = -1f;
    }

    private static readonly List<Watched> Watches = new();
    private static float _watchAt;

    private static void Watch()
    {
        var p = Profile;
        if (p == null) return;
        if (Watches.Count == 0)
        {
            Watches.Add(new Watched
            {
                Name = "spojrzenie na postać za kratami",
                Armed = () => p.Active(Location6Profile.NearZone),
                Fired = () => !p.Exists(Location6Profile.NearZone),
            });
            Watches.Add(new Watched
            {
                Name = "spojrzenie w głąb pomieszczenia (łańcuch)",
                Armed = () => p.Active(Location6Profile.ContinueScene + "/TriggerLookDown"),
                Fired = () => !p.Exists(Location6Profile.ContinueScene),
            });
        }
        if (Now - _watchAt < 0.1f) return;
        _watchAt = Now;
        foreach (var w in Watches)
        {
            if (w.Logged) continue;
            bool armed = false, fired = false;
            try { armed = w.Armed(); } catch { }
            if (armed && !w.WasArmed) { w.WasArmed = true; w.ArmedAt = Now; }
            try { fired = w.WasArmed && w.Fired(); } catch { }
            if (!fired) continue;
            w.Logged = true;
            var f = WorldRefs.FeetOrZero;
            string march = Locomotion.Active ? $"marsz w toku ({Locomotion.Mode}: {Locomotion.CurrentTarget?.Name})" : $"ostatni marsz {Locomotion.LastResult}";
            Log("TEST-LOOK", $"{w.Name}: uruchomione; akcja: {R.Action}, {Now - R.ActionAt:F1} s temu; {march}; stopy {f.x:F2};{f.y:F2};{f.z:F2}, rotX {Look.Yaw:F0}, rotY {Look.Pitch:F0}; od uzbrojenia {(w.ArmedAt > 0 ? (Now - w.ArmedAt).ToString("F1", CultureInfo.InvariantCulture) : "?")} s");
        }
    }

    private static bool _jPrevKill, _jPrevExit, _jActive;
    private static float _jPrevLose;
    private static double _jPrevT;
    private static float _jYaw, _jYawChangedAt = -1f;
    private static float _jZonesAt;

    private static int _moveProbes;

    private static string MoveState()
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null) return "brak gracza";
            sb.Append($"dontMove {pm.dontMove}, moveV {pm.moveV}, hide {pm.hide}, anim {pm.animationRun}/{pm.typeAnimation}, włączony {pm.enabled}");
            try { var rb = pm.rb; if (rb != null) sb.Append($", kinematyczny {rb.isKinematic}"); } catch { }
            sb.Append($", oś testu {TestInput.AxisNow("Vertical"):F0}, wejście testu {TestInput.Active}");
            try { sb.Append($", oś gry {UnityEngine.Input.GetAxis("Vertical"):F1}"); } catch { }
            try { sb.Append($", konsola gry {Il2Cpp.ConsoleMain.active}/{Il2Cpp.ConsoleMain.cameraFly}"); } catch { }
            if (_moveProbes++ < 6) { try { sb.Append($", graczy {UnityEngine.Object.FindObjectsOfType<Il2Cpp.PlayerMove>().Length}, id {pm.GetInstanceID()}"); } catch { } }
            var h = PlanRunner.CurrentHold();
            if (h != null) sb.Append($", przytrzymanie hold {h.hold} ready {h.ready} holdMove {h.holdMove}");
        }
        catch (Exception ex) { sb.Append(ex.GetType().Name); }
        return sb.ToString();
    }

    private static string Zones(Il2Cpp.Location6_MitaKiller k)
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            var arr = k.triggersDanger;
            if (arr == null) return "brak listy";
            for (int i = 0; i < arr.Length; i++)
            {
                var z = arr[i];
                if (z == null) continue;
                bool on = false, inside = false;
                Bounds b = default;
                try
                {
                    on = z.gameObject.activeInHierarchy;
                    inside = z.triggerActive;
                    var c = z.GetComponent<Collider>();
                    if (c != null) { on = on && c.enabled; b = c.bounds; }
                }
                catch { }
                string obb = string.Empty;
                try
                {
                    var bc = z.GetComponent<BoxCollider>();
                    if (bc != null)
                    {
                        var tr = bc.transform;
                        var cw = tr.TransformPoint(bc.center);
                        var sz = Vector3.Scale(bc.size, tr.lossyScale);
                        obb = $" [środek {cw.x:F2};{cw.z:F2}, {Mathf.Abs(sz.x):F2}×{Mathf.Abs(sz.z):F2}, kurs {tr.eulerAngles.y:F0}]";
                    }
                }
                catch { }
                sb.Append($"{i}:{(on ? "wł" : "wył")}{(inside ? "+gracz" : string.Empty)} x {b.min.x:F2}..{b.max.x:F2} z {b.min.z:F2}..{b.max.z:F2}{obb}; ");
            }
            var body = Profile?.KnifeBodyGo();
            if (body != null) { var p = body.transform.position; sb.Append($"postać {p.x:F2};{p.z:F2}"); }
        }
        catch (Exception ex) { sb.Append(ex.GetType().Name); }
        return sb.ToString();
    }
    private static float _jSampleAt;
    private static int _jAttempt;
    private static int _losBad, _losAll, _hintOk, _hintAll, _fbOk, _fbAll;
    private static float _losBadSince = -1f;
    private static Vector3 _jPrevPos;
    private static float _jPrevPosAt = -1f;

    private static void Judge()
    {
        var p = Profile;
        var k = p?.Chaser;
        if (k == null || !SequenceHost.Owns) { _jActive = false; return; }
        if (!_jActive) { _jActive = true; _jAttempt = 1; Log("TEST-JUDGE", "start sekwencji: próba 1"); }
        float lose = 0f; bool kill = false, exit = false; double t = -1;
        try { lose = k.timeLose; kill = k.killNow; exit = k.playerExit; } catch { }
        try { t = k.cutScene.time; } catch { }
        var feet = WorldRefs.FeetOrZero;
        if (_jPrevLose <= 0f && lose > 0f && !kill)
        {
            Log("TEST-JUDGE", $"zauważenie: próba {_jAttempt}, t={t:F2}, klatka {Time.frameCount}, gracz {feet.x:F2};{feet.z:F2}");
            Log("TEST-ZONES", $"przy zauważeniu: {Zones(k)}");
        }
        if (_jPrevLose > 0f && lose <= 0f && !kill && !exit) Log("TEST-JUDGE", $"koniec łaski bez porażki: próba {_jAttempt}, t={t:F2}, klatka {Time.frameCount}, gracz {feet.x:F2};{feet.z:F2}");
        if (kill && !_jPrevKill)
        {
            Log("TEST-JUDGE", $"porażka: próba {_jAttempt}, t={_jPrevT:F2}, łaska klatkę wcześniej {_jPrevLose:F2}, klatka {Time.frameCount}, gracz {feet.x:F2};{feet.z:F2}");
            Log("TEST-ZONES", $"przy porażce: {Zones(k)}");
        }
        if (!kill && _jPrevKill) { _jAttempt++; Log("TEST-JUDGE", $"powrót po porażce: próba {_jAttempt}"); }
        if (exit && !_jPrevExit) Log("TEST-JUDGE", $"wyjście: próba {_jAttempt}, t={t:F2} (okno do 68,03 s)");
        _jPrevLose = lose; _jPrevKill = kill; _jPrevExit = exit;
        if (!kill) _jPrevT = t;

        float yawNow = Look.Yaw;
        if (Mathf.Abs(Geo.Delta(yawNow, _jYaw)) > 1f) _jYawChangedAt = Now;
        _jYaw = yawNow;
        bool settled = Now - _jYawChangedAt > 0.2f;

        if (Now - _jSampleAt < 0.5f || kill) return;
        _jSampleAt = Now;
        if (Now - _jZonesAt >= 1.0f) { _jZonesAt = Now; Log("TEST-ZONES", $"t={t:F2}, gracz {feet.x:F2};{feet.z:F2}: {Zones(k)}"); }
        float speed = -1f;
        if (_jPrevPosAt > 0f) speed = new Vector2(feet.x - _jPrevPos.x, feet.z - _jPrevPos.z).magnitude / Mathf.Max(0.01f, Now - _jPrevPosAt);
        _jPrevPos = feet; _jPrevPosAt = Now;

        string hint = "-";
        var seq = SequenceHost.Current;
        var ring = p.Ring;
        bool ringPlays = false;
        try { ringPlays = ring != null && ring.play; } catch { }
        if (seq != null && seq.Marker.Shown && ringPlays)
        {
            try
            {
                var list = ring.objectsHint;
                Vector3? ball = null;
                if (list != null && list.Count > 0)
                {
                    var go = list[list.Count - 1];
                    if (go != null) ball = go.transform.position;
                }
                if (ball.HasValue)
                {
                    float d = new Vector2(ball.Value.x - feet.x, ball.Value.z - feet.z).magnitude;
                    if (d >= 0.6f && d <= 5f)
                    {
                        float aMod = Geo.Bearing(feet, SequenceHost.Aim);
                        float aBall = Geo.Bearing(feet, ball.Value);
                        float diff = Mathf.Abs(Geo.Delta(aMod, aBall));
                        _hintAll++;
                        if (diff <= 60f) _hintOk++;
                        hint = $"{diff:F0}";
                    }
                }
            }
            catch { }
        }

        string fb = "-", los = "-";
        var body = p.KnifeBodyGo();
        if (body != null)
        {
            try
            {
                var head = body.transform.Find("Armature/Hips/Spine/Chest/Neck2/Neck1/Head");
                var chest = body.transform.Find("Armature/Hips/Spine/Chest");
                var hp = head != null ? head.position : body.transform.position + Vector3.up * 1.5f;
                var cp = chest != null ? chest.position : body.transform.position + Vector3.up * 1.1f;
                var eyes = WorldRefs.Eyes ?? feet;
                float ang = Geo.Delta(Look.Yaw, Geo.Bearing(eyes, hp));
                float f = Mathf.Cos(ang * Mathf.Deg2Rad);
                float dist = new Vector2(hp.x - eyes.x, hp.z - eyes.z).magnitude;
                bool judgeLos = !Physics.Linecast(eyes, hp, Sight.Mask, QueryTriggerInteraction.Ignore) || Sight.Clear(eyes, hp, body)
                    || !Physics.Linecast(eyes, cp, Sight.Mask, QueryTriggerInteraction.Ignore) || Sight.Clear(eyes, cp, body);
                los = judgeLos ? "tak" : "nie";
                if (!settled) { fb = "po obrocie"; }
                else if (SpatialCues.ThreatSounding && dist > 1f && Mathf.Abs(f) > 0.3f)
                {
                    _fbAll++;
                    bool front = SpatialCues.LastThreatTimbre == "jasna";
                    if (front == (f > 0f)) _fbOk++;
                    fb = front == (f > 0f) ? "zgodne" : "BŁĄD";
                }
                _losAll++;
                if (settled && SpatialCues.ThreatSounding && !judgeLos)
                {
                    if (_losBadSince < 0f) _losBadSince = Now;
                    else if (Now - _losBadSince > 0.6f) { _losBad++; _losBadSince = Now; }
                }
                else _losBadSince = -1f;
            }
            catch { }
        }
        bool crouch = SequenceHost.GameHoldsCrouch();
        Log("TEST-JUDGE", $"próbka: próba {_jAttempt}, t={t:F2}, gracz {feet.x:F2};{feet.y:F2};{feet.z:F2}, prędkość {speed:F2} m/s{(crouch ? " (przysiad gry)" : string.Empty)}, łaska {lose:F2}, znak {(seq?.Marker.Shown ?? false)}/{(seq != null ? seq.Marker.Index : -1)}, różnica kierunku znaku do śladu {hint}°, cel: linia wzroku {los}, przód i tył {fb}, ton {(SpatialCues.ThreatSounding ? "gra" : "cisza")}, ruch: {MoveState()}");
    }

    private static bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

    private static double Secs(string l)
    {
        var m = Regex.Match(l, @"^(\d\d):(\d\d):(\d\d)\.(\d\d\d) ");
        if (!m.Success) return -1;
        return int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value) + int.Parse(m.Groups[4].Value) / 1000.0;
    }

    private static string Tail(string l, string after)
    {
        int i = l.IndexOf(after, StringComparison.Ordinal);
        return i < 0 ? l : l.Substring(i);
    }

    public static void Check(string[] all, string[] seg, Action<bool, string> C, bool fromPrevious)
    {
        if (FullPlayAutopilot.Variant("sejf")) { KeypadTest.Check8(all, seg, C); return; }
        int Count(string n) => seg.Count(l => l.Contains(n));
        C(seg.Length > 0, $"S8 SCENE-ENTRY [8]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;

        var goals = seg.Where(l => l.Contains(" GOAL ")).Select(l => l.Substring(l.IndexOf(" GOAL ") + 6).Split(':')[0].Trim()).Distinct().ToList();
        C(new[] { "1", "2", "3" }.All(g => goals.Contains(g)), $"S8 GOAL: ogłoszone cele {string.Join(",", goals)}");

        bool Natural(string l) => l != null && (l.Contains("akcja: marsz") || l.Contains("akcja: Enter") || l.Contains("akcja: rozglądanie") || l.Contains("marsz w toku"));
        var look1 = seg.FirstOrDefault(l => l.Contains(" TEST-LOOK spojrzenie na postać za kratami:"));
        C(Natural(look1), $"S8 LOOK 1: {(look1 == null ? "nie ruszyło" : Tail(look1, "akcja:"))}");
        if (fromPrevious)
        {
            var look2 = seg.FirstOrDefault(l => l.Contains(" TEST-LOOK spojrzenie w głąb pomieszczenia"));
            C(Natural(look2), $"S8 LOOK 2 (łańcuch): {(look2 == null ? "nie ruszyło" : Tail(look2, "akcja:"))}");
        }

        var dlg = seg.Where(l => l.Contains(" DLG3D [")).ToList();
        int needLabel = 0, labelOk = 0, lastTheme = -1;
        foreach (var l in dlg)
        {
            var m = Regex.Match(l, @" DLG3D \[\d+\] motyw (-?\d+) ");
            if (!m.Success) continue;
            int th = int.Parse(m.Groups[1].Value);
            if (th != lastTheme && (th == 2 || th == 0))
            {
                needLabel++;
                if (l.Contains(th == 2 ? ": Mita w klatce: " : ": Mita z nożem: ")) labelOk++;
            }
            lastTheme = th;
        }
        C(needLabel > 0 && labelOk == needLabel, $"S8 LABELS: kwestii przy zmianie mówiącego {needLabel}, z etykietą postaci {labelOk}");
        int bad = seg.Count(l => IsSay(l) && (l.Contains("(Clone)") || l.Contains("Brak etykiety") || Regex.IsMatch(l, @"[Ѐ-ӿ]")));
        C(bad == 0, $"S8 SAY: zdań z (Clone), cyrylicą albo bez etykiety {bad}");

        C(seg.Any(l => l.Contains(" FURN-SEEN klucz")), "S8 KEY: mała rzecz na liście dopiero po wejściu w kadr");
        C(Count("FURN-UNNAMED") == 0 && Count("MISSING-NAME") == 0 && Count("ITEM-UNNAMED") == 0, $"S8 NAMES: meble bez wpisu {Count("FURN-UNNAMED")}, rzeczy bez nazwy {Count("MISSING-NAME")}, rzeczy przy sobie bez nazwy {Count("ITEM-UNNAMED")}");
        C(Count("TEST-STEP-FAIL") == 0, $"S8 kroki testu nieudane: {Count("TEST-STEP-FAIL")}");
        C(Count(" WALK-NUDGE ") == 0, $"S8 przesunięcia przy utknięciu {Count(" WALK-NUDGE ")}");

        if (fromPrevious)
        {
            int save = Array.FindIndex(all, l => l.Contains(" SAVE ") && l.Contains("[8]") || l.Contains(" SAVE ") && l.Contains("lokacja [8]"));
            int unload = Array.FindIndex(all, l => l.Contains(" SCENE-UNLOAD [7]"));
            int anySave = Array.FindIndex(seg, l => l.Contains(" SAVE "));
            C(anySave >= 0, $"S8 SAVE: zapis gry ogłoszony w odcinku sceny ({(anySave >= 0 ? Tail(seg[anySave], "SAVE") : "brak")}); rozładowanie poprzedniej sceny w wierszu {unload}");
        }

        bool autoVariant = FullPlayAutopilot.Variant("automat");
        if (autoVariant) Location6AutoTest.Check(seg, C);
        var seqStart = seg.Where(l => l.Contains(" SEQ start:")).ToList();
        C(seqStart.Count >= 1, $"S8 SEQ: start sekwencji ({seqStart.Count})");
        var exitLine = seg.FirstOrDefault(l => l.Contains(" TEST-JUDGE wyjście:"));
        int exitTry = -1;
        if (exitLine != null) { var m = Regex.Match(exitLine, @"próba (\d+), t=([\d\.]+)"); if (m.Success) exitTry = int.Parse(m.Groups[1].Value); }
        var fails = seg.Where(l => l.Contains(" TEST-JUDGE porażka:")).ToList();
        string reasons = string.Join(", ", seg.Where(l => l.Contains(" SEQ porażka:")).Select(l => Regex.Match(l, @"powód (\S+)").Groups[1].Value));
        if (!autoVariant) C(exitTry >= 1 && exitTry <= 5, $"S8 SEQ ESCAPE: wyjście w próbie {exitTry} (porażek {fails.Count}: {reasons}); {(exitLine == null ? "brak wyjścia" : Tail(exitLine, "wyjście:"))}");

        bool alertOn = true;
        try { alertOn = Config.Settings.SpatialAlertCue.Value; } catch { }
        var seen = seg.Where(l => l.Contains(" TEST-JUDGE zauważenie:")).ToList();
        int alarmsOk = 0;
        foreach (var l in seen)
        {
            double t0 = Secs(l);
            if (seg.Any(x => x.Contains(" SND ") && x.Contains("g=rt.alarm") && Secs(x) >= t0 - 0.05 && Secs(x) <= t0 + 0.2)) alarmsOk++;
        }
        C(!alertOn || alarmsOk == seen.Count, $"S8 ALARM: zauważeń {seen.Count}, z sygnałem w 0,2 s {alarmsOk}");

        double hr = _hintAll == 0 ? 1.0 : _hintOk / (double)_hintAll;
        C(_hintAll >= 5 && hr >= 0.95, $"S8 HINT: kierunek znaku zgodny ze śladem gry (do 60°) w {_hintOk} z {_hintAll} próbek ({hr:P0})");
        C(_fbAll == 0 || _fbOk == _fbAll, $"S8 FRONT-BACK: przód i tył tonu celu zgodne w {_fbOk} z {_fbAll} próbek (powyżej 1 m)");
        C(_losBad == 0, $"S8 LOS: ton celu bez linii wzroku sędziego dłużej niż 0,6 s: {_losBad} razy (próbek {_losAll})");

        var allowed = new[] { "[f1]", "[f2]", "[f3]", "[f4]", "[walk-nav]", "[dialogue]", "[speaker]", "[rt-fail]", "[history]", "[volume]", "[choice-nav]", "[rt-auto]" };
        int graceBad = 0;
        string graceFirst = null;
        int FrameOf(string l) { var m = Regex.Match(l, @" f(\d+) "); return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : -1; }
        foreach (var l in seen)
        {
            double t0 = Secs(l);
            int i0 = Array.IndexOf(seg, l);
            string endLine = seg.Skip(i0 + 1).FirstOrDefault(x => x.Contains(" TEST-JUDGE koniec łaski") || x.Contains(" TEST-JUDGE porażka:"));
            int endFrame = endLine != null ? FrameOf(endLine) : int.MaxValue;
            double endT = endLine != null ? Secs(endLine) : t0 + 1.5;
            foreach (var x in seg)
            {
                double tx = Secs(x);
                if (tx < t0 + 0.05 || tx > endT) continue;
                if (FrameOf(x) >= endFrame - 1) continue;
                if (!x.Contains(" SAY-TEST ")) continue;
                if (allowed.Any(a => x.Contains(a))) continue;
                graceBad++; graceFirst ??= Tail(x, "SAY-TEST");
            }
        }
        C(graceBad == 0, $"S8 GRACE: zdań moda w łasce poza odpowiedziami na klawisze {graceBad}{(graceFirst != null ? ": " + graceFirst : string.Empty)}");

        int failOk = 0;
        foreach (var l in fails)
        {
            double t0 = Secs(l);
            if (seg.Any(x => x.Contains(" SAY-TEST [rt-fail]") && Secs(x) >= t0 - 0.05 && Secs(x) <= t0 + 2.8)) failOk++;
        }
        C(failOk == fails.Count, $"S8 FAIL-SAY: porażek {fails.Count}, ze zdaniem powodu przed końcem czerni {failOk}");

        int blocked = seg.Count(l => l.Contains(" SAY-TEST [walk-nav]") && l.Contains("Teraz idziesz sam"));
        int marches = 0;
        bool inSeq = false;
        foreach (var l in seg)
        {
            if (l.Contains(" SEQ start:")) inSeq = true;
            if (l.Contains(" SEQ koniec:")) inSeq = false;
            if (inSeq && Regex.IsMatch(l, @" WALK (go|pass|teleport): ")) marches++;
        }
        bool emergency = _fallbackUsed;
        if (autoVariant)
        {
            int blockedAuto = seg.Count(l => l.Contains(" SAY-TEST [walk-nav]") && (l.Contains("Teraz prowadzi automat") || l.Contains("Prowadzi automat.")));
            C(blockedAuto >= 2 && marches == 0, $"S8 BLOCK: zdań o blokadzie przy automacie {blockedAuto}, marszów moda w sekwencji {marches}");
        }
        else C(blocked >= 3 && (emergency || marches == 0), $"S8 BLOCK: zdań o samodzielnym chodzeniu {blocked}, marszów moda w sekwencji {marches}");
        C(seg.Any(l => l.Contains(" SAY-STOP") && l.Contains("Caps Lock")) && seg.Any(l => l.Contains(" SAY-STOP") && l.Contains("lewy Ctrl")), "S8 STOP: Caps Lock i lewy Ctrl uciszają mowę (SAY-STOP)");
        C(seg.Any(l => l.Contains(" SAY-TEST [f1]") && l.Contains("Impuls z dwóch tonów")), "S8 LEGEND: drugie F1 w sekwencji mówi znaczenie dźwięków");

        int rtOut = 0;
        inSeq = false;
        foreach (var l in seg)
        {
            if (l.Contains(" SEQ start:")) inSeq = true;
            if (l.Contains(" SEQ koniec:")) inSeq = false;
            if (!inSeq && l.Contains(" SND ") && l.Contains(" g=rt.") && !l.Contains("e=cisza")) rtOut++;
        }
        C(rtOut == 0, $"S8 RT: dźwięków w przestrzeni poza sekwencją {rtOut}");
        int firstTimes = seg.Count(l => l.Contains(" SEQ objaśnienie przy pierwszym dźwięku"));
        C(firstTimes >= 2, $"S8 FIRST: objaśnień dźwięków przy pierwszym razie {firstTimes}");

        int intro = Array.FindIndex(seg, l => l.Contains(" SEQ zdanie wstępu"));
        int start1 = Array.FindIndex(seg, l => l.Contains(" SEQ start: s8."));
        C(intro >= 0 && (start1 < 0 || intro < start1) && seg[intro].Contains("przed startem"), $"S8 INTRO: zdanie wstępu przed startem sekwencji ({(intro < 0 ? "brak" : Tail(seg[intro], "SEQ"))})");
        int standBad = 0;
        foreach (var l in fails)
        {
            double t0 = Secs(l);
            standBad += seg.Count(x => IsSay(x) && x.Contains(S("b.stand")) && Secs(x) >= t0 && Secs(x) <= t0 + 4.0);
        }
        C(standBad == 0, $"S8 STAND: zdań o wstaniu w 4 s po porażce {standBad}");
        int unknown = seg.Count(l => IsSay(l) && l.Contains("Nie wiem, gdzie jesteś"));
        C(unknown == 0, $"S8 ROOM: odpowiedzi „Nie wiem, gdzie jesteś” {unknown}");
        var firstTargets = seg.FirstOrDefault(l => l.Contains(" TARGETS pokój="));
        bool farSmall = firstTargets != null && (firstTargets.Contains("] Kaseta") || firstTargets.Contains("] Sejf:"));
        C(firstTargets != null && !farSmall, $"S8 SMALL: pierwsza lista bez drobnych rzeczy z daleka ({(firstTargets == null ? "brak listy" : Tail(firstTargets, "TARGETS").Substring(0, Math.Min(160, Tail(firstTargets, "TARGETS").Length)))})");
        int powt = 0;
        bool inS = false;
        foreach (var l in seg)
        {
            if (l.Contains(" SEQ start:")) inS = true;
            if (l.Contains(" SEQ koniec:")) inS = false;
            if (inS && IsSay(l) && l.Contains("(powtórka)") && (l.Contains("[scene]") || l.Contains("[rt]") || l.Contains("[world-text]"))) powt++;
        }
        C(powt == 0, $"S8 REPEAT: powtórek zdań moda w sekwencji {powt}");
        int tracks = seg.Count(l => l.Contains(" SND ") && l.Contains("g=rt.namiar e=tik"));
        ModLog.Line("TEST-INFO", $"scena [8]: tyknięć namiaru na zaznaczone przejście w sekwencji {tracks}; obejść według ciała {Count("obejście według ciała gracza")}");

        var sightNames = seg.Where(l => l.Contains(" SIGHT ")).Select(l => Tail(l, "SIGHT ").Substring(6).Split(':')[0]).Distinct().ToList();
        C(sightNames.All(n => n == "Mita w klatce" || n == "Mita z nożem" || n.StartsWith("mita_", StringComparison.Ordinal)), $"S8 SIGHT: postacie {string.Join(", ", sightNames)}");

        var speeds = seg.Where(l => l.Contains(" TEST-JUDGE próbka:") && l.Contains("(przysiad gry)")).Select(l => Regex.Match(l, @"prędkość ([\d\.]+) m/s")).Where(m => m.Success).Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Where(v => v > 0.1).ToList();
        ModLog.Line("TEST-INFO", $"scena [8]: prędkość w przysiadzie gry: {(speeds.Count == 0 ? "brak pomiaru" : $"mediana {speeds.OrderBy(v => v).ElementAt(speeds.Count / 2):F2} m/s z {speeds.Count} próbek")}; SEQ {Count(" SEQ ")}, SND rt {seg.Count(l => l.Contains(" g=rt."))}, BEAT {Count(" BEAT ")}, DLG3D {dlg.Count}");
    }
}
#endif
