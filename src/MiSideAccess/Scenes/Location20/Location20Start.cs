#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location20;

internal sealed partial class Location20Profile
{
    private float _t0 = -1f, _doorAt = -1f, _viewAt = -1f;
    private int _walks, _kills, _restarts, _realRestarts;
    private bool _doorDecided, _turnDone;
    private FrameProbe.Result _bodyBest;
    private bool _bodyIn, _bodyMeasured;
    private Vector3 _cam0;
    private readonly HashSet<string> _shots = new(StringComparer.Ordinal);
    private bool _finishSeen, _collapseSeen, _stoppedSeen, _jumpSeen, _landedSeen, _arenaDoorSeen;
    private float _jumpAt = -1f, _killAt = -1f, _collapseAt = -1f;
    private string _killKind;
    internal bool RestartPending;

    internal bool StartBegun => _t0 >= 0f;

    internal bool RunStopped => _stoppedSeen;

    internal int Attempt => _walks;

    internal int Kills => _kills;

    internal int Restarts => _restarts;

    private void StartReset()
    {
        PoseReset();
        _t0 = _doorAt = _viewAt = _runAt = -1f;
        _walks = _kills = _restarts = _realRestarts = 0;
        _doorDecided = false;
        _bodyBest = default;
        _bodyIn = _bodyMeasured = false;
        _bodyThrough = 0f;
        _shots.Clear();
        _finishSeen = _collapseSeen = _stoppedSeen = _jumpSeen = _landedSeen = _arenaDoorSeen = false;
        _jumpAt = _killAt = _collapseAt = -1f;
        _killKind = null;
        RestartPending = false;
    }

    private static bool _patched;

    internal static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) return;
        _patched = true;
        var t = typeof(Location20_RunCorridor);
        var bf = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        HarmonyMethod Post(string name) => new(typeof(Location20Profile).GetMethod(name, bf));
        int ok = 0;
        void P(string method, string post)
        {
            try { h.Patch(t.GetMethod(method), postfix: Post(post)); ok++; }
            catch (Exception ex) { ModLog.Line("L20", $"łatka {method} NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        }
        P(nameof(Location20_RunCorridor.PlayWalk), nameof(PlayWalkPost));
        P(nameof(Location20_RunCorridor.DestroyDoor), nameof(DestroyDoorPost));
        P(nameof(Location20_RunCorridor.PlayRun), nameof(PlayRunPost));
        P(nameof(Location20_RunCorridor.MitaFollowPlayer), nameof(FollowPost));
        P(nameof(Location20_RunCorridor.RestartGame), nameof(RestartPost));
        P(nameof(Location20_RunCorridor.StartEnd), nameof(EndPost));
        P(nameof(Location20_RunCorridor.StartSlow), nameof(SlowPost));
        P(nameof(Location20_RunCorridor.Damage), nameof(DamagePost));
        P(nameof(Location20_RunCorridor.KeyDownChangeRotate), nameof(TurnKeyPost));
        P(nameof(Location20_RunCorridor.KeyDownObstacle), nameof(ObstacleKeyPost));
        try
        {
            HandInputBridge.Scope(t.GetMethod(nameof(Location20_RunCorridor.Update)), "ucieczka korytarzami (metoda klatki)", "run");
            h.Patch(t.GetMethod(nameof(Location20_RunCorridor.Update)), prefix: new HarmonyMethod(typeof(Location20Profile).GetMethod(nameof(RunUpdatePre), bf)), postfix: Post(nameof(RunUpdatePost)));
            h.Patch(t.GetMethod(nameof(Location20_RunCorridor.CreateGeneration)), prefix: new HarmonyMethod(typeof(Location20Profile).GetMethod(nameof(GenerationPre), bf)));
            ok += 2;
        }
        catch (Exception ex) { ModLog.Line("L20", $"łatki klatki ucieczki NIE weszły: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("L20", $"łatki sceny 22 (ucieczka): {ok} z 12");
        Location20Arena.EnsurePatches(h);
    }

    private static bool Mine(Location20_RunCorridor rc)
    {
        var p = Inst;
        if (p == null || rc == null || SceneKind.BuildIndex != SceneKind.FifteenthLocationIndex) return false;
        var mine = p.RC;
        try { return mine != null && mine.Pointer == rc.Pointer; } catch { return false; }
    }

    private static void PlayWalkPost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.OnPlayWalk(); } catch (Exception ex) { ModLog.Line("L20", $"PlayWalk: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }
    private static void DestroyDoorPost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.OnDestroyDoor(); } catch (Exception ex) { ModLog.Line("L20", $"DestroyDoor: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }
    private static void PlayRunPost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.OnPlayRun(); } catch (Exception ex) { ModLog.Line("L20", $"PlayRun: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }
    private static void FollowPost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) ModLog.Line("L20-START", FormattableString.Invariant($"pościg rusza (MitaFollowPlayer) {Inst.Rel()}")); } catch { } }
    private static void RestartPost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.OnRestart(); } catch (Exception ex) { ModLog.Line("L20", $"RestartGame: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }
    private static void EndPost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.OnKill("End"); } catch { } }
    private static void SlowPost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.OnKill("Slow"); } catch { } }
    private static void DamagePost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.Run.OnDamage(__instance); } catch { } }
    private static void TurnKeyPost(Location20_RunCorridor __instance, bool __0) { try { if (Mine(__instance)) Inst.Run.OnTurnKey(__instance, __0); } catch { } }
    private static void ObstacleKeyPost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.Run.OnObstacleKey(__instance); } catch { } }
    private static void RunUpdatePre(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.Run.Prefix(__instance); } catch (Exception ex) { ModLog.Line("RUN", $"decyzja: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }
    private static void RunUpdatePost(Location20_RunCorridor __instance) { try { if (Mine(__instance)) Inst.Run.Postfix(__instance); } catch (Exception ex) { ModLog.Line("RUN", $"prośby: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); } }

    private static bool GenerationPre(Location20_RunCorridor __instance)
    {
        try { if (Mine(__instance)) return Inst.Run.GenerationAllowed(__instance); } catch { }
        return true;
    }

    private string Rel() => _t0 >= 0f ? FormattableString.Invariant($"T+{Now - _t0:F2} s") : "przed T";

    private bool Full => _walks <= 1;

    private void OnPlayWalk()
    {
        _walks++;
        _t0 = Now;
        _doorAt = -1f;
        _doorDecided = false;
        _turnDone = false;
        _bodyBest = default;
        _bodyIn = _bodyMeasured = false;
        _bodyThrough = 0f;
        _viewAt = -1f;
        PoseReset();
        var cam = WorldRefs.CameraT;
        try { _cam0 = cam != null ? cam.position : WorldRefs.FeetOrZero; } catch { _cam0 = Vector3.zero; }
        var f = WorldRefs.FeetOrZero;
        int hp = -1;
        try { hp = RC?.health ?? -1; } catch { }
        ModLog.Line("L20-START", FormattableString.Invariant($"próba {_walks} (T): gra przejmuje postać; stopy {f.x:F2};{f.z:F2}; zdrowie {hp}; zasłona: piła {CensorView.Describe(Saw())}, ciało {CensorView.Describe(Body())}, ustawienie gry {(CensorView.Flag ? "włączone" : "wyłączone")}"));
        int w = _walks;
        if (Full) SceneBeats.Important("l20.saw", S("b.saw"), valid: () => _walks == w && _doorAt < 0f, maxReturns: 2, explain: false, preempt: true);
        else SceneBeats.Important("l20.saw.r" + _walks, S("b.saw_short"), valid: () => _walks == w && _doorAt < 0f, maxReturns: 1, explain: false, preempt: true);
        GameplayGate.MarkHoldAnnounced();
        Targets.MarkDirty("ważna chwila");
    }

    private void OnDestroyDoor()
    {
        _doorAt = Now;
        ModLog.Line("L20-DOOR", $"drzwi domu rozbite (DestroyDoor) {Rel()}; {ViewLine()}");
    }

    private float _runAt = -1f;

    private void OnPlayRun()
    {
        if (_doorAt >= 0f && !_doorDecided) DecideDoor("start biegu");
        _runAt = Now;
        ModLog.Line("L20-START", $"bieg rusza (PlayRun) {Rel()}");
        int w = _walks;
        float at = _runAt;
        if (Full && SceneBeats.KeyMomentUnheard())
        {
            string say = S("b.run") + (Run.AutoOn ? " " + S("run.auto_tail") : string.Empty);
            SceneBeats.Important("l20.run", say, valid: () => _walks == w && Now - at < 40f, maxReturns: 1, explain: false, cue: false);
            Run.SkipAutoNoteOnce = Run.AutoOn;
            ModLog.Line("L20-START", "bieg w oknie kluczowej chwili: krótkie zdanie z automatem, bez dzwonka i bez osobnego zdania o automacie");
        }
        else if (Full) SceneBeats.Important("l20.run", S("b.run"), valid: () => _walks == w && Now - at < 20f, maxReturns: 1, explain: false);
        else SceneBeats.Important("l20.run.r" + _walks, S("b.run_short"), valid: () => _walks == w && Now - at < 20f, maxReturns: 1, explain: false);
        Run.OnRunStart(Full);
    }

    private void OnRestart()
    {
        _restarts++;
        _t0 = -1f;
        _doorAt = -1f;
        _killAt = -1f;
        bool test = RestartPending;
        RestartPending = false;
        ModLog.Line("RUN-RESTART", $"powrót gry nr {_restarts} (RestartGame){(test ? ", seria testowa (koniec biegu zamieniony na powrót)" : string.Empty)}; porażek {_kills}");
        Run.OnRestart();
        if (test) return;
        _realRestarts++;
        int w = _walks;
        if (_realRestarts == 1) SceneBeats.Important("l20.restart", S("run.restart"), valid: () => _walks == w, maxReturns: 1);
        else SceneBeats.Once("l20.restart." + _realRestarts, S("run.restart_short"), valid: () => _walks == w, maxReturns: 1);
        Targets.MarkDirty("powrót gry");
    }

    private void OnKill(string kind)
    {
        _kills++;
        _killAt = Now;
        _killKind = kind;
        Run.OnKill(kind);
        var mita = MitaChest();
        var cam = WorldRefs.CameraT;
        string ang = "-";
        try { if (mita.HasValue && cam != null) ang = FormattableString.Invariant($"{Vector3.Angle(cam.forward, mita.Value - cam.position):F0}°"); } catch { }
        ModLog.Line("RUN-KILL", $"porażka {_kills}: Kill {kind}; automat {(Run.AutoOn ? "prowadził" : "zatrzymany")}");
        ModLog.Line("L20-KILL-VIEW", $"kąt kamery do piersi Mity {ang}; zasłona piły {CensorView.Describe(Saw())}");
        string text = _kills == 1 ? S(kind == "End" ? "run.kill_end" : "run.kill_slow") : S("run.kill_short");
        int r = _restarts;
        if (_kills == 1) SceneBeats.Important("l20.kill.1", text, valid: () => _restarts == r, maxReturns: 1, explain: false, preempt: true);
        else SceneBeats.Once("l20.kill." + _kills, text, valid: () => _restarts == r, maxReturns: 1);
        Shot("zabicie-" + _kills + "-0");
    }

    private void StartTick()
    {
        float now = Now;
        if (RestartPending)
        {
            var rc = RC;
            if (rc != null)
            {
                try { rc.RestartGame(); } catch (Exception ex) { ModLog.Line("RUN-RESTART", $"seria testowa: RestartGame nie wyszło: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); RestartPending = false; }
            }
        }
        if (_killAt >= 0f)
        {
            if (now - _killAt > 0.6f) Shot("zabicie-" + _kills + "-06");
            if (now - _killAt > 1.4f) Shot("zabicie-" + _kills + "-14");
        }
        if (_t0 < 0f) return;
        float t = now - _t0;
        float step = Full ? 0.1f : 0.5f;
        if (t <= 9.2f && (_viewAt < 0f || now - _viewAt >= step))
        {
            _viewAt = now;
            ModLog.Line("L20-VIEW", FormattableString.Invariant($"T+{t:F2} {ViewLine()}"));
        }
        if (Full)
        {
            foreach (var at in new[] { 0.5f, 2.6f, 4.0f, 5.6f, 6.0f, 6.4f, 6.8f, 7.0f, 7.2f, 7.6f, 8.5f })
                if (t >= at) Shot(FormattableString.Invariant($"start-T{at:F1}"));
            PoseTick(t);
        }
        if (!_turnDone && t >= 1.5f && t < 5.4f)
        {
            float ang = DoorAngle();
            if (ang < 45f)
            {
                _turnDone = true;
                ModLog.Line("L20-VIEW", FormattableString.Invariant($"obrót do drzwi T+{t:F2}: kąt kamery do drzwi {ang:F0}°"));
            }
        }
        if (_doorAt >= 0f && !_doorDecided)
        {
            float since = now - _doorAt;
            if (since >= 0.15f) MeasureBody();
            if (since >= 0.6f) DecideDoor("0,6 s po rozbiciu drzwi");
        }
        RunLookTick(now);
    }

    private void RunLookTick(float now)
    {
        if (_runAt < 0f || now - _runAt < LookAfter || !Full || SceneBeats.HasFired("l20.look")) return;
        if (!LookValid() || !Run.AutoOn) return;
        if (Speech.QueueLength > 0 || Speech.ProtectedBusy() || Speech.RawQuietAt > Speech.Clock) return;
        SceneBeats.Once("l20.look", S("run.look"), valid: LookValid, maxReturns: 0);
    }

    private bool LookValid() => Run.Active && _killAt < 0f && !_finishSeen && !_collapseSeen;

    private const float LookAfter = 14f;

    internal const float BodyMinVisible = 0.2f, BodyMinHeight = 0.02f, BodyMinThrough = 0.5f;

    private float _bodyThrough;

    private void MeasureBody()
    {
        var b = Body();
        var cam = FrameProbe.PlayerCamera();
        if (b == null || cam == null) return;
        var m = MeasureBodyNow();
        _bodyMeasured = true;
        if (!m.Valid) return;
        float through = m.Body.Points > 0 ? (m.Body.Points - m.Body.Outside - m.Body.ByWorld) / (float)m.Body.Points : 0f;
        _bodyThrough = Mathf.Max(_bodyThrough, through);
        if (m.BodyIn) _bodyIn = true;
        if (!_bodyBest.Valid || m.Body.Visible > _bodyBest.Visible) _bodyBest = m.Body;
        if (m.PoolVisible > _poolBest) _poolBest = m.PoolVisible;
    }

    private struct BodyMeasure
    {
        public bool Valid, BodyIn, PoolIn;
        public FrameProbe.Result Body, Pool;
        public float PoolVisible;
        public Dictionary<string, int> ByGroup;
        public string Note;
    }

    internal const float BodyMinVisibleKm = 0.25f, PoolMinVisible = 0.3f;

    private BodyMeasure MeasureBodyNow()
    {
        var res = new BodyMeasure { ByGroup = new Dictionary<string, int>(StringComparer.Ordinal) };
        var b = Body();
        var cam = FrameProbe.PlayerCamera();
        if (b == null || cam == null) return res;
        var (bodyPts, poolPts, note) = FrameProbe.SubmeshPoints(b, BodyFallback, PoolFallback);
        res.Note = note;
        if (bodyPts.Count == 0) return res;
        var occ = MitaOccluders();
        var ap = _doorAt > 0f ? DoorOpening : null;
        res.Body = FrameProbe.MeasurePoints(cam, bodyPts, b, occ, ap, res.ByGroup);
        var poolGroups = new Dictionary<string, int>(StringComparer.Ordinal);
        res.Pool = poolPts.Count > 0 ? FrameProbe.MeasurePoints(cam, poolPts, b, occ, ap, poolGroups) : default;
        res.PoolVisible = res.Pool.Valid ? res.Pool.Visible : 0f;
        res.Valid = res.Body.Valid;
        res.BodyIn = res.Body.InFrustum && res.Body.Height >= BodyMinHeight && res.Body.Visible >= BodyMinVisibleKm;
        res.PoolIn = res.BodyIn && (poolPts.Count > 0 || res.PoolVisible >= PoolMinVisible);
        return res;
    }

    private static readonly Bounds BodyFallback = new(new Vector3(-0.0415f, 0.130f, 0.203f), new Vector3(0.981f, 1.634f, 0.462f));
    private static readonly Bounds PoolFallback = new(new Vector3(0.0839f, 0.1863f, 0.0948f), new Vector3(1.7912f, 1.7912f, 0.1864f));

    private float _poolBest;

    private enum Pose { Unknown, Kneel, Stand }

    private bool _kneelSeen, _standDone, _poseEnd, _step1Kneel;
    private float _standSince = -1f, _poseLogAt = -1f;
    private Pose _poseAtDecision;

    private void PoseReset()
    {
        _kneelSeen = _standDone = _poseEnd = _step1Kneel = false;
        _standSince = _poseLogAt = -1f;
        _poseAtDecision = Pose.Unknown;
        _poolBest = 0f;
    }

    private Pose ReadPose(out float headY, out float hipsY, out string state, out string face)
    {
        headY = hipsY = -1f;
        state = face = "-";
        var a = MitaAnimator();
        if (a == null) return Pose.Unknown;
        var head = FrameProbe.Bone(a, HumanBodyBones.Head, "Head", true);
        var hips = FrameProbe.Bone(a, HumanBodyBones.Hips, "Hips", true);
        try { if (head != null) headY = head.position.y; if (hips != null) hipsY = hips.position.y; } catch { }
        Pose byState = Pose.Unknown;
        try
        {
            var st = a.GetCurrentAnimatorStateInfo(0);
            if (st.IsName("Mita Desrtoy Door")) { state = FormattableString.Invariant($"wyważanie {st.normalizedTime:F2}"); byState = st.normalizedTime < 0.85f ? Pose.Kneel : Pose.Unknown; }
            else if (st.IsName("Mita Idle")) { state = "spoczynek"; byState = Pose.Stand; }
            else if (st.IsName("Mita run")) { state = "bieg"; byState = Pose.Stand; }
            else state = st.shortNameHash.ToString();
            if (a.IsInTransition(0)) state += " (przejście)";
            face = Smiling(a) ? "uśmiech" : "inna";
        }
        catch { }
        if (headY >= 0f && headY < 1.20f || hipsY >= 0f && hipsY < 0.70f) return Pose.Kneel;
        if (headY >= 1.40f && hipsY >= 0.85f) return Pose.Stand;
        if (headY < 0f && hipsY < 0f) return byState;
        return Pose.Unknown;
    }

    private static bool Smiling(Animator a)
    {
        try
        {
            for (int l = 1; l < a.layerCount; l++)
            {
                var st = a.GetCurrentAnimatorStateInfo(l);
                if (st.IsName("Mita E-SmileStrange") || st.IsName("Mita E-Smile") || st.IsName("Mita E-SmileHappy")) return true;
            }
        }
        catch { }
        return false;
    }

    private bool SawDripping()
    {
        var saw = Saw();
        if (saw == null) return false;
        try
        {
            foreach (var ps in saw.GetComponentsInChildren<ParticleSystem>(false))
            {
                if (ps == null || !ps.gameObject.name.StartsWith("Blood", StringComparison.Ordinal)) continue;
                if (ps.isPlaying || ps.particleCount > 0) return true;
            }
        }
        catch { }
        return false;
    }

    private string GirlIns
    {
        get
        {
            string n = GirlName;
            if (Lang.IsPolish && n != null && n.Length > 1 && n.EndsWith("a", StringComparison.Ordinal) && char.IsUpper(n[0])) return n.Substring(0, n.Length - 1) + "ą";
            return n;
        }
    }

    private string BonesLine()
    {
        var a = MitaAnimator();
        if (a == null) return "brak animatora";
        var parts = new List<string>();
        foreach (var (h, n) in new[] { (HumanBodyBones.Head, "Head"), (HumanBodyBones.Chest, "Chest"), (HumanBodyBones.Hips, "Hips"), (HumanBodyBones.LeftLowerLeg, "Left knee"), (HumanBodyBones.RightLowerLeg, "Right knee"), (HumanBodyBones.LeftFoot, "Left ankle"), (HumanBodyBones.RightFoot, "Right ankle"), (HumanBodyBones.LeftHand, "Left wrist"), (HumanBodyBones.RightHand, "Right wrist") })
        {
            var t = FrameProbe.Bone(a, h, n, true);
            try { parts.Add(t != null ? FormattableString.Invariant($"{n} {t.position.x:F2};{t.position.y:F2};{t.position.z:F2}") : n + " -"); } catch { parts.Add(n + " ?"); }
        }
        bool human = false;
        try { human = a.isHuman; } catch { }
        return $"isHuman {human}; " + string.Join(", ", parts);
    }

    private string MeasureLine(BodyMeasure m) => !m.Valid
        ? "pomiar: brak (" + (m.Note ?? "-") + ")"
        : FormattableString.Invariant($"ciało {m.Body.Visible * 100f:F0}% ({m.Body.Points - m.Body.Outside - m.Body.ByWorld - m.Body.ByCharacter}/{m.Body.Points}), kałuża {m.PoolVisible * 100f:F0}%, rzut {m.Body.Height * 100f:F1}%; zasłania: {string.Join(", ", m.ByGroup.Select(kv => kv.Key + " " + kv.Value))}; {m.Note}");

    private void PoseTick(float t)
    {
        if (_doorAt < 0f || _poseEnd) return;
        float ang = DoorAngle();
        if (t > 8.5f || (ang > 50f && t > 6.0f)) { _poseEnd = true; ModLog.Line("L20-POSE", FormattableString.Invariant($"koniec obserwacji T+{t:F2}: kąt kamery do drzwi {ang:F0}°{(_standDone ? string.Empty : ", krok 2 nie padł")}")); return; }
        var pose = ReadPose(out float hy, out float py, out string st, out string face);
        if (_poseLogAt < 0f || Now - _poseLogAt >= 0.1f)
        {
            _poseLogAt = Now;
            var m = MeasureBodyNow();
            ModLog.Line("L20-POSE", FormattableString.Invariant($"T+{t:F2} {pose}: głowa {hy:F2} m, biodra {py:F2} m, stan {st}, twarz {face}, krew z ostrza {(SawDripping() ? "tak" : "nie")}; {MeasureLine(m)}; kąt do drzwi {ang:F0}°"));
        }
        if (pose == Pose.Kneel) _kneelSeen = true;
        if (_standDone) return;
        if (pose != Pose.Stand) { _standSince = -1f; return; }
        if (_standSince < 0f) { _standSince = Now; return; }
        if (Now - _standSince < 0.1f || !_doorDecided) return;
        _standDone = true;
        if (!_step1Kneel) { ModLog.Line("L20-POSE", "postać stoi, a krok 1 nie mówił o klęczeniu: krok 2 nie pada"); return; }
        if (ang > 50f) { ModLog.Line("L20-POSE", "kamera już odwrócona: krok 2 nie pada"); return; }
        var mm = MeasureBodyNow();
        ModLog.Line("L20-BONES", "krok 2: " + BonesLine());
        if (!mm.BodyIn) { ModLog.Line("L20-POSE", "ciało poza kadrem przy wstaniu: krok 2 nie pada; " + MeasureLine(mm)); return; }
        bool bodyCovered = CensorView.Covered(Body());
        bool smile = face == "uśmiech";
        string text = bodyCovered ? S("b.stand_censor")
            : !mm.PoolIn ? F(smile ? "b.stand_nopool" : "b.stand_nopool_nosmile", GirlIns, GirlName)
            : smile ? F("b.stand", GirlIns, GirlName)
            : F("b.stand_nosmile", GirlIns, GirlName);
        ModLog.Line("L20-POSE", $"krok 2: wariant {(bodyCovered ? "zasłona" : !mm.PoolIn ? "bez kałuży" : "z kałużą")}, twarz {face}");
        int w = _walks;
        float at = Now;
        ModLog.Line("L20-POSE", FormattableString.Invariant($"krok 2 (wstaje) T+{t:F2}: {MeasureLine(mm)}"));
        SceneBeats.Important("l20.stand", text, valid: () => _walks == w && Now - at < 45f, maxReturns: 1, explain: false, keyMoment: true, cue: false);
        Shot("wstaje-zdanie");
    }

    private void DecideDoor(string why)
    {
        if (_doorDecided) return;
        if (!_bodyMeasured) MeasureBody();
        _doorDecided = true;
        var door = DoorView();
        bool sawCovered = CensorView.Covered(Saw());
        bool bodyCovered = CensorView.Covered(Body());
        bool doorSeen = door.Valid && door.InFrustum && door.Angle < 50f;
        ModLog.Line("L20-BODY", FormattableString.Invariant($"decyzja ({why}) {Rel()}: ciało {(_bodyIn ? "W KADRZE" : "poza kadrem")}, przez otwór najwyżej {_bodyThrough * 100f:F0}% punktów, najlepszy pomiar: {_bodyBest}; drzwi: {door}; zasłona piły {(sawCovered ? "tak" : "nie")}, ciała {(bodyCovered ? "tak" : "nie")}"));
        string text;
        int w = _walks;
        float at = Now;
        Func<bool> valid = () => _walks == w && Now - at < 25f;
        if (Full)
        {
            var pose = ReadPose(out float hy, out float py, out string st, out string face);
            _poseAtDecision = pose;
            bool drip = SawDripping();
            var mm = MeasureBodyNow();
            bool bodyIn = _bodyIn || mm.BodyIn;
            ModLog.Line("L20-OCC", OccLine(mm));
            ModLog.Line("L20-BONES", "krok 1: " + BonesLine());
            ModLog.Line("L20-POSE", FormattableString.Invariant($"krok 1 ({why}): {pose}, głowa {hy:F2} m, biodra {py:F2} m, stan {st}, twarz {face}, krew z ostrza {(drip ? "tak" : "nie")}; {MeasureLine(mm)}"));
            if (!doorSeen) text = S("b.door_back");
            else if (pose == Pose.Stand)
                text = !bodyIn ? S("b.door_stand_nobody") : bodyCovered ? S("b.door_stand_censor") : F(mm.PoolIn || _bodyIn ? "b.door_stand" : "b.door_stand_nopool", GirlIns, GirlName);
            else
            {
                _step1Kneel = true;
                if (!bodyIn) text = S(drip ? "b.door_kneel_nobody" : "b.door_kneel_nobody_dry");
                else if (bodyCovered) text = S("b.door_kneel_censor_body");
                else if (sawCovered) text = F("b.door_kneel_censor_saw", GirlIns, GirlName);
                else text = F(drip ? "b.door_kneel" : "b.door_kneel_dry", GirlIns, GirlName);
            }
            float at45 = Now;
            SceneBeats.Important("l20.door", text, valid: () => _walks == w && Now - at45 < 45f, maxReturns: 1, explain: false, preempt: true, keyMoment: true);
        }
        else
        {
            text = doorSeen ? S(sawCovered ? "b.door_short_censor" : "b.door_short") : S("b.door_back");
            if (doorSeen && _bodyIn) text += " " + F("b.body_short", GirlName);
            SceneBeats.Important("l20.door.r" + _walks, text, valid: valid, maxReturns: 1, explain: false, preempt: true);
        }
        Shot("drzwi-zdanie");
    }

    private void StartLinePrefix(int index)
    {
        if (index != 2 || _doorAt < 0f || _doorDecided) return;
        MeasureBody();
        DecideDoor("kwestia [2]");
    }

    internal GameObject Body()
    {
        var q = Q1;
        if (q == null) return null;
        try
        {
            for (int i = 0; i < q.childCount; i++)
            {
                var c = q.GetChild(i);
                if (c != null && c.name.EndsWith(" Dead", StringComparison.Ordinal) && c.GetComponent<Renderer>() != null) return c.gameObject;
            }
        }
        catch { }
        return null;
    }

    internal Transform MitaT()
    {
        try { var rc = RC; return rc != null ? rc.mita : null; } catch { return null; }
    }

    private Animator MitaAnimator()
    {
        var m = MitaT();
        try { return m != null ? m.GetComponentInChildren<Animator>() : null; } catch { return null; }
    }

    private Vector3? MitaChest()
    {
        var a = MitaAnimator();
        var c = FrameProbe.FindDeep(a != null ? a.transform : MitaT(), "Chest");
        try { return c != null ? c.position : (Vector3?)null; } catch { return null; }
    }

    internal GameObject Saw()
    {
        var m = MitaT();
        var s = FrameProbe.FindDeep(m, "Chainsaw");
        try { return s != null ? s.gameObject : null; } catch { return null; }
    }

    private List<FrameProbe.Occluder> MitaOccluders()
    {
        var list = new List<FrameProbe.Occluder>();
        try
        {
            var m = MitaT();
            if (m == null || !m.gameObject.activeInHierarchy) return list;
            list.AddRange(FrameProbe.BodyOf(MitaAnimator(), FrameProbe.BodyOpts.Slim));
            list.AddRange(FrameProbe.MeshObbs(Saw(), "piła"));
        }
        catch { }
        return list;
    }

    private string OccLine(BodyMeasure m)
    {
        var all = FrameProbe.RendererBounds(Saw());
        var mesh = FrameProbe.MeshBoundsOnly(Saw());
        string Sz(Bounds? b) => b.HasValue ? FormattableString.Invariant($"{b.Value.size.x:F2}×{b.Value.size.y:F2}×{b.Value.size.z:F2}") : "-";
        var a = MitaAnimator();
        var head = FrameProbe.Bone(a, HumanBodyBones.Head, "Head", true);
        float hy = -1f;
        try { if (head != null) hy = head.position.y; } catch { }
        string broken = hy >= 0f && hy < 0.3f ? " (POMIAR POSTACI ZEPSUTY: głowa przy podłodze)" : string.Empty;
        return FormattableString.Invariant($"pudło piły ze wszystkich rendererów {Sz(all)}, z samych siatek {Sz(mesh)}; kość głowy {hy:F2} m{broken}; {MeasureLine(m)}");
    }

    private static float DoorAngle()
    {
        var cam = FrameProbe.PlayerCamera();
        var t = cam != null ? cam.transform : WorldRefs.CameraT;
        try { return t != null ? Vector3.Angle(t.forward, new Vector3(0.52f, 1.1f, 4.73f) - t.position) : 180f; } catch { return 180f; }
    }

    private static Bounds? DoorOpening => new Bounds(new Vector3(0.52f, 1.1f, 4.73f), new Vector3(1.0f, 2.2f, 0.1f));

    private FrameProbe.Result DoorView()
    {
        var cam = FrameProbe.PlayerCamera();
        return FrameProbe.Measure(cam, DoorOpening.Value, Child(Q1, "Start/Main House/RoomDoorCage Exit")?.gameObject, null);
    }

    private string ViewLine()
    {
        var camC = FrameProbe.PlayerCamera();
        var cam = camC != null ? camC.transform : WorldRefs.CameraT;
        if (cam == null) return "brak kamery";
        try
        {
            var p = cam.position;
            var e = cam.eulerAngles;
            string Ang(Vector3? target) => target.HasValue ? FormattableString.Invariant($"{Vector3.Angle(cam.forward, target.Value - p):F0}°") : "-";
            var body = Body();
            var bb = FrameProbe.RendererBounds(body);
            string bodyRes = "-";
            if (bb.HasValue && camC != null) bodyRes = FrameProbe.Measure(camC, bb.Value, body, MitaOccluders(), grid: 5, aperture: _doorAt > 0f ? DoorOpening : null).ToString();
            return FormattableString.Invariant($"kamera {p.x:F2};{p.y:F2};{p.z:F2} yaw {e.y:F0} pitch {e.x:F0} fov {(camC != null ? camC.fieldOfView : 0f):F0}; kąt do drzwi {Ang(new Vector3(0.52f, 1.1f, 4.73f))}, do piersi Mity {Ang(MitaChest())}, do ciała {Ang(bb?.center)}; ciało: {bodyRes}; klip gracza {PlayerClip() ?? "-"}");
        }
        catch (Exception ex) { return "pomiar: " + ex.GetType().Name; }
    }

    internal void Shot(string name)
    {
        if (!_shots.Add(name)) return;
        FrameProbe.Shot(name);
    }

    private void RunEndTick()
    {
        var rc = RC;
        bool finish = false, destroy = false, run = false;
        if (rc != null)
        {
            try { finish = rc.finish; destroy = rc.startDestroy; run = rc.run; } catch { }
        }
        if (finish && !_finishSeen)
        {
            _finishSeen = true;
            ModLog.Line("RUN-FINISH", $"koniec biegu według gry (finish): korytarz przesunięty do prawdziwego; {Run.Summary()}");
        }
        if (destroy && !_collapseSeen)
        {
            _collapseSeen = true;
            _collapseAt = Now;
            ModLog.Line("RUN-FINISH", $"z > 45: zawalanie korytarza; {ViewLine()}");
            SceneBeats.Important("l20.collapse", S("run.collapse"), valid: () => !_jumpSeen, maxReturns: 1);
            Shot("koniec-zawalenie-0");
        }
        if (_collapseSeen && Now - _collapseAt > 1f) Shot("koniec-zawalenie-1");
        if (_collapseSeen && Now - _collapseAt > 2f) Shot("koniec-zawalenie-2");
        if (_finishSeen && !run && !_stoppedSeen && rc != null)
        {
            _stoppedSeen = true;
            var f = WorldRefs.FeetOrZero;
            ModLog.Line("RUN-FINISH", FormattableString.Invariant($"z > 49: bieg stop; stopy {f.x:F2};{f.z:F2}"));
            SceneBeats.Once("l20.stopped", S("run.stopped"));
            Shot("koniec-stop");
            Targets.MarkDirty("koniec ucieczki");
        }
        string clip = PlayerClip();
        if (_stoppedSeen && !_jumpSeen && clip == "Player Jump")
        {
            _jumpSeen = true;
            _jumpAt = Now;
            ModLog.Line("RUN-FINISH", "skok w dół (Player Jump)");
            SceneBeats.Once("l20.jump", S("run.jump"), maxReturns: 1);
        }
        if (_jumpSeen && !_landedSeen && Now - _jumpAt > 1.5f && clip != "Player Jump")
        {
            _landedSeen = true;
            var f = WorldRefs.FeetOrZero;
            ModLog.Line("RUN-FINISH", FormattableString.Invariant($"lądowanie: stopy {f.x:F2};{f.y:F2};{f.z:F2}; grupa ucieczki {(RC == null ? "zniszczona" : "jest")}"));
            SceneBeats.Once("l20.landed", S("run.landed"));
            Shot("po-ladowaniu");
            Targets.MarkDirty("lądowanie");
        }
        if (!_arenaDoorSeen && clip == "Player JustOpenDoor")
        {
            _arenaDoorSeen = true;
            ModLog.Line("L20", "drzwi z kraty przed areną otwarte (Player JustOpenDoor)");
            SceneBeats.Once("l20.arena_door", S("a.door_open"), maxReturns: 1);
            Shot("drzwi-areny");
        }
    }
}
#endif
