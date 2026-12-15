using System.Globalization;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.A11y.RealTime;

public static class SequenceHost
{
    private static ISequence _active;
    private static int _tries;
    private static float _startAt;
    private static bool _blockSaid;
    private static bool _introSaid;
    private static bool _subscribed;

    public static ISequence Current => _active;

    public static bool Owns => _active != null;

    public static int Try => _tries;

    private static float Now => Time.realtimeSinceStartup;

    private static string T(string key) => Strings.T(key);

    public static void Reset()
    {
        if (_active != null) Stop("reset");
        _active = null;
        _tries = 0;
        _beatAt = float.NegativeInfinity;
        _pendingBeat = null;
        _alarmExplainPending = false;
        _armedSeen = false;
        Speech.QuietSequence = false;
        Speech.SequenceOwns = false;
        _reroute = null;
        _rerouteJob = null;
        AutoGuide.Reset();
    }

    private static ISequence Find(out ISequence armed)
    {
        armed = null;
        IReadOnlyList<ISequence> list = null;
        try { list = SceneProfiles.Current?.Sequences; } catch { }
        if (list == null) return null;
        foreach (var s in list)
        {
            try
            {
                if (s.Active) return s;
                if (armed == null && s.Armed) armed = s;
            }
            catch { }
        }
        return null;
    }

    public static void Tick()
    {
        if (!_subscribed) { _subscribed = true; SpatialCues.FirstTime += OnFirstSound; }
        PrepareGuide();
        var s = Find(out var armed);
        if (s == null && armed != null) Arm(armed);
        if (s != _active)
        {
            if (_active != null) Stop("koniec");
            if (s != null) Start(s);
        }
        Speech.SequenceOwns = _active != null;
        if (_active == null) { Speech.QuietSequence = false; return; }
        try { _active.Tick(); }
        catch (Exception ex) { ModLog.Line("SEQ", $"{_active.Id} Tick: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }

        bool walk = GameplayGate.InWalkFamily;
        string id = _active.Id;
        float clock = SafeClock();

        bool seen = _active.TakeSeen();
        bool seenNow = false;
        try { seenNow = _active.SeenNow; } catch { }
        Speech.QuietSequence = walk && (seenNow || seen);
        if (seen)
        {
            ModLog.Line("SEQ", $"zauważenie: próba {_tries}, czas {clock:F2} s");
            if (walk) SpatialCues.Alarm(id);
        }

        if (_active.TakeFailure(out string sentence, out string why))
        {
            SpatialCues.StopAll("porażka");
            AutoGuide.AttemptFailed();
            Speech.DropSequenceHeld("porażka w sekwencji");
            _pendingBeat = null;
            ModLog.Line("SEQ", $"porażka: próba {_tries}, czas {clock:F2} s, powód {why}");
            if (!string.IsNullOrEmpty(sentence))
            {
                Speech.Say(sentence, interrupt: true, context: "rt-fail", allowRepeat: true, urgent: true);
                History.Add(sentence);
            }
            ExplainAlarmIfPending("po porażce");
            _retryPending = true;
            _reroute = null;
            _rerouteJob = null;
        }
        else if (_alarmExplainPending && !seenNow && !seen) ExplainAlarmIfPending("po łasce");

        if (_retryPending && !_active.Failing && _active.Marker.Shown)
        {
            _retryPending = false;
            _tries++;
            _startAt = Now;
            ModLog.Line("SEQ", $"start: próba {_tries} (po porażce), czas {SafeClock():F2} s");
        }

        if (_active.TakeArrival())
        {
            ModLog.Line("SEQ", $"dojście: próba {_tries}, czas {clock:F2} s");
            if (walk) SpatialCues.Arrival(id);
            _reroute = null;
            _rerouteJob = null;
        }

        if (_active.TakeExit())
        {
            ModLog.Line("SEQ", $"wyjście: próba {_tries}, czas {clock:F2} s");
            SpatialCues.StopAll("wyjście");
        }

        BeatTick();
        AutoGuide.Tick();
    }

    private static void PrepareGuide()
    {
        IReadOnlyList<ISequence> list = null;
        try { list = SceneProfiles.Current?.Sequences; } catch { }
        if (list == null || !GameplayGate.InWalkFamily) return;
        foreach (var q in list)
        {
            if (q is IGuidedSequence g)
            {
                try { AutoGuide.Prepare(g); }
                catch (Exception ex) { ModLog.Line("SEQ-AUTO", $"przygotowanie: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
                return;
            }
        }
    }

    private static bool _retryPending;

    private static float SafeClock()
    {
        try { return _active?.Clock ?? -1f; } catch { return -1f; }
    }

    private static bool _armedSeen;

    private static void Arm(ISequence s)
    {
        if (_armedSeen) return;
        _armedSeen = true;
        ModLog.Line("SEQ", $"zapowiedź: {s.Id}");
        SayIntro("przed startem", s);
    }

    private static void SayIntro(string when, ISequence s)
    {
        if (_introSaid) return;
        _introSaid = true;
        string intro = (s is IGuidedSequence ? AutoGuide.IntroText() : null) ?? T("rt.intro");
        ModLog.Line("SEQ", $"zdanie wstępu ({when})");
        Speech.Say(intro, interrupt: false, context: "rt", allowRepeat: true, urgent: true);
        History.Add(intro);
    }

    private static void Start(ISequence s)
    {
        _active = s;
        _tries = 1;
        _startAt = Now;
        _retryPending = false;
        _reroute = null;
        _rerouteJob = null;
        ModLog.Line("SEQ", $"start: {s.Id}, próba 1");
        try { Locomotion.StopIfMarching("sekwencja"); } catch { }
        SayIntro("na starcie", s);
        AutoGuide.SequenceStarted(s);
    }

    private static void Stop(string why)
    {
        var s = _active;
        _active = null;
        Speech.QuietSequence = false;
        Speech.SequenceOwns = false;
        SpatialCues.StopAll(why);
        AutoGuide.SequenceStopped(why);
        if (s != null) ModLog.Line("SEQ", $"koniec: {s.Id} ({why}), prób {_tries}");
    }

    private static bool _alarmExplainPending;

    private static void OnFirstSound(string channel, string label)
    {
        if (channel == "rt.alarm") { _alarmExplainPending = true; ModLog.Line("SEQ", "objaśnienie sygnału zauważenia czeka do końca łaski"); return; }
        string key = channel switch
        {
            "rt.droga" => _introSaid ? null : "rt.first_marker",
            "rt.dojscie" => "rt.first_arrival",
            "rt.cel" => "rt.first_threat",
            "rt.przeszkoda" => "rt.first_obstacle",
            _ => null,
        };
        if (key == null) return;
        string text = Strings.T(key, label ?? T("rt.threat_generic"));
        ModLog.Line("SEQ", $"objaśnienie przy pierwszym dźwięku {channel}");
        Speech.Say(text, interrupt: false, context: "rt", allowRepeat: true, urgent: true);
        History.Add(text);
    }

    private static void ExplainAlarmIfPending(string when)
    {
        if (!_alarmExplainPending) return;
        _alarmExplainPending = false;
        string text = T("rt.first_alarm");
        ModLog.Line("SEQ", $"objaśnienie sygnału zauważenia ({when})");
        Speech.Say(text, interrupt: false, context: "rt", allowRepeat: true, urgent: true);
        History.Add(text);
    }

    private static float _beatAt = float.NegativeInfinity;
    private static (string Id, string Text, float At)? _pendingBeat;
    private const float BeatSpacing = 4f;

    public static bool Beat(string id, string text, bool priority = false)
    {
        if (Story.SceneBeats.HasFired(id)) return false;
        float now = Now;
        if (priority || (now - _beatAt >= BeatSpacing && _pendingBeat == null))
        {
            if (priority && _pendingBeat != null) { ModLog.Line("BEAT", $"{_pendingBeat.Value.Id}: ustępuje ważniejszemu zdaniu, przepada"); _pendingBeat = null; }
            _beatAt = now;
            return Story.SceneBeats.Once(id, text, history: false);
        }
        if (_pendingBeat == null) { _pendingBeat = (id, text, now); Story.SceneBeats.Skip(id); return true; }
        return false;
    }

    private static void BeatTick()
    {
        if (_pendingBeat == null) return;
        float now = Now;
        var (id, text, at) = _pendingBeat.Value;
        if (now - at > 3f) { _pendingBeat = null; ModLog.Line("BEAT", $"{id}: w sekwencji za gęsto, przepada: {text}"); return; }
        if (now - _beatAt < BeatSpacing) return;
        _pendingBeat = null;
        _beatAt = now;
        ModLog.Line("BEAT", $"{id}: {text} (lokacja [{SceneKind.BuildIndex}], po odczekaniu)");
        if (!Settings.SpeakSceneBeats.Value) return;
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true);
    }

    private static SeqThreat _visThreat;
    private static float _visAt = float.NegativeInfinity;
    private static bool _visVal;

    private static readonly List<Vector3> Corners = new();
    private static float _pathAt = float.NegativeInfinity;
    private static Vector3 _aim;
    private static float _pathLen;
    private static int _pathIndex = -1;
    private static string _pathSource = "-";

    private static List<Vector3> _reroute;
    private static PathPlanner.Job _rerouteJob;
    private static float _rerouteUntil;
    private static int _rerouteIndex = -1;
    private static float _stuckSince = -1f;
    private static Vector3 _stuckPos;

    public static Vector3 Aim => _aim;

    public static void Cues()
    {
        var s = _active;
        if (s == null) return;
        bool walk = GameplayGate.InWalkFamily;
        bool paused = false;
        try { paused = Time.timeScale <= 0f; } catch { }
        bool failing = false;
        try { failing = s.Failing; } catch { }
        if (!walk || paused || failing)
        {
            SpatialCues.StopAll(failing ? "porażka" : "pauza albo trzymanie");
            return;
        }

        SeqMarker m = default;
        try { m = s.Marker; } catch { }
        if (m.Shown)
        {
            UpdateAim(s, m);
            SpatialCues.MarkerTick(true, _aim, _pathLen, m.Index.ToString(CultureInfo.InvariantCulture));
        }
        else SpatialCues.MarkerTick(false, Vector3.zero, 0f, "-");

        SeqThreat best = null;
        float bestD = float.MaxValue;
        IReadOnlyList<SeqThreat> threats = null;
        try { threats = s.Threats; } catch { }
        var ear = SpatialFrame.Ear;
        if (threats != null)
            foreach (var t in threats)
            {
                if (t == null) continue;
                float d = (t.Feet - ear).sqrMagnitude;
                if (d < bestD) { bestD = d; best = t; }
            }
        float tNow = Now;
        if (best != _visThreat || tNow - _visAt >= 0.1f)
        {
            _visThreat = best;
            _visAt = tNow;
            _visVal = best != null && Visible(best);
        }
        bool visible = best != null && _visVal;
        bool facing = best != null && SpatialFrame.Facing(best.Feet, best.Forward, ear, 30f);
        SpatialCues.ThreatTick(best, visible, facing);

        SpatialCues.ObstacleTick();
    }

    private static bool StuckPressing(Vector3 feet)
    {
        int mv = 0, mh = 0;
        try { var pm = WorldRefs.PlayerMove; if (pm != null) { mv = pm.moveV; mh = pm.moveH; } } catch { }
        float now = Now;
        if (mv == 0 && mh == 0) { _stuckSince = -1f; return false; }
        if (_stuckSince < 0f || Flat(feet, _stuckPos) > 0.2f) { _stuckSince = now; _stuckPos = feet; return false; }
        return now - _stuckSince > 0.6f;
    }

    private static void UpdateAim(ISequence s, SeqMarker m)
    {
        var feet = WorldRefs.FeetOrZero;
        bool along = true;
        try { along = Settings.SpatialPathTurns.Value; } catch { }
        float now = Now;
        if (!along)
        {
            _aim = m.Target;
            _pathLen = Flat(feet, m.Target);
            _pathSource = "prosto";
            return;
        }

        if (_rerouteJob != null)
        {
            try { _rerouteJob.Step(PathPlanner.BudgetPerFrame); } catch { _rerouteJob = null; }
            if (_rerouteJob != null && _rerouteJob.Done)
            {
                var r = _rerouteJob.Result;
                _rerouteJob = null;
                if ((r.Success || r.Partial) && r.Corners.Count > 0)
                {
                    _reroute = new List<Vector3>(r.Corners);
                    _rerouteUntil = now + 4f;
                    ModLog.Line("SEQ", $"znak drogi: obejście według ciała gracza, narożników {r.Corners.Count}, długość {r.Length:F1} m");
                }
            }
        }
        if (_reroute != null && (now > _rerouteUntil || _rerouteIndex != m.Index)) _reroute = null;
        if (_reroute == null && _rerouteJob == null && !AutoGuide.Active && StuckPressing(feet))
        {
            _stuckSince = -1f;
            _rerouteIndex = m.Index;
            try
            {
                _rerouteJob = new PathPlanner.Job(feet, new PlanGoal { Label = "znak drogi", Point = m.Target, Radius = 0.5f, Accept = c => Flat(c, m.Target) <= 0.5f });
                ModLog.Line("SEQ", $"znak drogi: gracz naciska ruch i stoi w {feet.x:F2};{feet.z:F2}; liczę obejście");
            }
            catch { _rerouteJob = null; }
        }

        if (_reroute != null)
        {
            Corners.Clear();
            Corners.AddRange(_reroute);
            _pathSource = "obejście";
        }
        else if (now - _pathAt >= 0.25f || _pathIndex != m.Index)
        {
            _pathAt = now;
            _pathIndex = m.Index;
            Corners.Clear();
            bool ok = false;
            try { ok = s.MarkerPath(feet, Corners); } catch { ok = false; }
            if (!ok || Corners.Count == 0)
            {
                Corners.Clear();
                Corners.Add(m.Target);
                _pathSource = "prosto (bez drogi)";
            }
            else _pathSource = "droga gry";
        }
        else { _pathLen = Remaining(feet); return; }

        _aim = Corners[^1];
        foreach (var c in Corners)
        {
            if (Flat(feet, c) >= 0.8f) { _aim = c; break; }
        }
        _pathLen = Remaining(feet);
    }

    private static float Remaining(Vector3 feet)
    {
        if (Corners.Count == 0) return 0f;
        float len = 0f;
        var prev = feet;
        bool started = false;
        for (int i = 0; i < Corners.Count; i++)
        {
            var c = Corners[i];
            if (!started && Flat(feet, c) < 0.8f && i < Corners.Count - 1) continue;
            started = true;
            len += Flat(prev, c);
            prev = c;
        }
        return len;
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public static bool Visible(SeqThreat t)
    {
        bool walls = false;
        try { walls = Settings.SpatialThroughWalls.Value; } catch { }
        if (walls) return true;
        var eyes = WorldRefs.Eyes;
        if (!eyes.HasValue) return false;
        return Sight.Clear(eyes.Value, t.Head, t.Body) || Sight.Clear(eyes.Value, t.Chest, t.Body);
    }

    public static bool AllowsTrack(Target sel)
    {
        var s = _active;
        if (s == null || sel == null) return false;
        if (sel.Group != TargetGroup.Passages || IsMarkerTarget(sel)) return false;
        try
        {
            if (s.Failing || s.SeenNow) return false;
            if (s.Marker.Shown) return false;
        }
        catch { return false; }
        return true;
    }

    public static bool HandleKeys(bool shift, bool alt)
    {
        if (_active == null) return false;
        if (Input.Keys.Pressed(Input.Keys.ItemRead) && (shift || alt))
        {
            if (shift && !alt && AutoGuide.Available) { AutoGuide.Toggle(); return true; }
            Blocked(alt ? "teleport" : "marsz");
            return true;
        }
        if (Input.Keys.Pressed(Input.Keys.Use) && shift) { Blocked("przejście"); return true; }
        if (Input.Keys.Pressed(Input.Keys.RemoteUse)) { Blocked("G"); return true; }
        if (Input.Keys.Pressed(Input.Keys.Crouch) && GameHoldsCrouch())
        {
            ModLog.Line("WALK-KEY", "kucanie: gra trzyma przysiad");
            Speech.SayVerbatim(T("rt.crouch_held"), "walk-nav");
            return true;
        }
        return false;
    }

    private static void Blocked(string what)
    {
        bool auto = AutoGuide.Active;
        ModLog.Line("WALK-KEY", $"{what}: sekwencja, {(auto ? "prowadzi automat" : "gracz idzie sam")}");
        string text = auto ? (_blockAutoSaid ? T("rt.blocked_auto_short") : T("rt.blocked_auto")) : (_blockSaid ? T("rt.blocked_short") : T("rt.blocked"));
        if (auto) _blockAutoSaid = true; else _blockSaid = true;
        Speech.SayVerbatim(text, "walk-nav");
    }

    private static bool _blockAutoSaid;

    public static bool GameHoldsCrouch()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            return pm != null && pm.needSit && !Crouch.ModCrouched;
        }
        catch { return false; }
    }

    public static string Posture()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null) return null;
            return pm.needSit ? T("rt.posture_crouch") : T("rt.posture_stand");
        }
        catch { return null; }
    }

    public static bool Answer(int n, bool second)
    {
        var s = _active;
        if (s == null || !GameplayGate.InWalkFamily) return false;
        string text;
        try
        {
            text = n switch
            {
                1 => second ? Legend() : Where(s),
                3 => Have(second),
                4 => second ? (s.Activities() ?? T("rt.nobody")) : Goal(s),
                _ => null,
            };
        }
        catch (Exception ex) { ModLog.Line("SEQ", $"F{n}: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); text = null; }
        if (text == null) return false;
        Speech.SayVerbatim(text, "f" + n);
        return true;
    }

    public static string Legend() => T("rt.legend");

    private static string Where(ISequence s)
    {
        var parts = new List<string>();
        var feet = WorldRefs.FeetOrZero;
        var m = s.Marker;
        if (m.Shown)
        {
            var r = SpatialFrame.Rel(_pathIndex == m.Index && _aim != Vector3.zero ? _aim : m.Target);
            parts.Add(Strings.T("rt.f1_marker", s.MarkerLabel, Geo.HourAt(r.Hour), Geo.Meters(r.Distance)));
        }
        else parts.Add(Strings.T("rt.f1_no_marker", s.MarkerLabel));
        var threats = s.Threats;
        if (threats != null)
            foreach (var t in threats)
            {
                if (t == null || !Visible(t)) continue;
                var r = SpatialFrame.Rel(t.Feet);
                bool facing = SpatialFrame.Facing(t.Feet, t.Forward, SpatialFrame.Ear, 30f);
                parts.Add(Strings.T("rt.f1_threat", t.Label, Geo.HourAt(r.Hour), Geo.Meters(r.Distance), T(facing ? "rt.facing" : "rt.turned")));
            }
        Targets.RefreshNow();
        var pass = Targets.InGroup(TargetGroup.Passages).Where(t => !IsMarkerTarget(t)).OrderBy(t => t.FlatDistance(feet)).FirstOrDefault();
        if (pass != null) parts.Add(Strings.T("rt.f1_passage", pass.Name, Geo.HourAt(WalkNav.HourOf(pass)), Geo.Meters(pass.FlatDistance(feet))));
        return string.Join(" ", parts);
    }

    private static string Have(bool second)
    {
        if (second) return null;
        string items = Inventory.Spoken();
        string head = items == null ? T("walk.f3_nothing") : Strings.T("walk.f3_items", items);
        string posture = Posture();
        return posture == null ? head : head + " " + posture;
    }

    private static string Goal(ISequence s)
    {
        string goal = Story.GoalWatcher.Current();
        var m = s.Marker;
        string marker;
        if (m.Shown)
        {
            var r = SpatialFrame.Rel(m.Target);
            marker = Strings.T("rt.f4_marker", s.MarkerLabel, Geo.HourAt(r.Hour), Geo.Meters(r.Distance));
        }
        else marker = Strings.T("rt.f1_no_marker", s.MarkerLabel);
        string auto = AutoGuide.StatusText();
        return goal + " " + marker + (auto != null ? " " + auto : string.Empty);
    }

    public const string MarkerKey = "rt:znak";

    public static bool IsMarkerTarget(Target t) => t != null && t.Key == MarkerKey;

    public static Vector3 MarkerPoint()
    {
        var s = _active;
        if (s == null) return Vector3.zero;
        var m = s.Marker;
        if (!m.Shown) return m.Target;
        return _pathIndex == m.Index && _aim != Vector3.zero ? _aim : m.Target;
    }

    public static void Drive() => AutoGuide.Drive();

    public static string PathSource => _pathSource;
}
