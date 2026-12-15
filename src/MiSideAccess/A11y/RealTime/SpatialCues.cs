using System.Globalization;
using MiSideAccess.A11y.Sound;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.A11y.RealTime;

public static class SpatialCues
{
    private static string F2(float v) => (v >= 0 ? "+" : "") + v.ToString("F2", CultureInfo.InvariantCulture);
    private static string F(float v, string fmt = "F2") => v.ToString(fmt, CultureInfo.InvariantCulture);

    private static float Now => Time.realtimeSinceStartup;

    private static readonly HashSet<string> Heard = new(StringComparer.Ordinal);

    public static event Action<string, string> FirstTime;

    private static void Mark(string channel, string label = null)
    {
        if (!Heard.Add(channel)) return;
        try { FirstTime?.Invoke(channel, label); } catch { }
    }

    public static bool WasHeard(string channel) => Heard.Contains(channel);

    public static bool Enabled
    {
        get { try { return Settings.SpatialSounds.Value; } catch { return true; } }
    }

    private static float Nominal(float gain) => gain * ModAudio.NominalMaster;

    private static float _nextPulseAt = float.NegativeInfinity;
    private static bool _markerOn;

    public static float MarkerGap(float pathLength) => Mathf.Clamp(0.10f + 0.06f * pathLength, 0.25f, 0.8f);

    public static void MarkerTick(bool on, Vector3 aim, float pathLength, string id)
    {
        if (!on || !Enabled)
        {
            if (_markerOn) ModLog.Line("SEQ", "znak drogi: impulsy milkną");
            _markerOn = false;
            return;
        }
        float now = Now;
        if (!_markerOn) { _markerOn = true; _nextPulseAt = now; }
        if (now < _nextPulseAt) return;
        float gap = MarkerGap(pathLength);
        _nextPulseAt = now + gap;
        var r = SpatialFrame.Rel(aim);
        float f = r.Front;
        double q = 600.0 * Math.Pow(2.0, f);
        float gain = 0.55f;
        ModAudio.PulseShaped("rt.droga", "rt.droga", (rate, hz) => Synth.RefTone(rate, 600, hz, 0.018, 0.012, 0.030, Wave.Sine), q, r.Pan, gain, gap, silentLog: true);
        ModAudio.SndLine("rt.droga", "impuls", $"pan={F2(r.Pan)} rel={r.RelWord} barwa=jasna gap={F(gap)} vol={F(Nominal(gain))} puls=0 | x_a={F(r.Angle, "F0")} x_d={F(r.Distance)} x_len={F(pathLength)} x_id={id}");
        Mark("rt.droga");
    }

    public static void Arrival(string id)
    {
        _markerOn = false;
        if (!Enabled) return;
        float gain = 0.6f;
        ModAudio.Event("rt.dojscie", "rt.dojscie", rate => Synth.TwoTones(rate, 784, 1047, 0.09, Wave.Sine), 784, 0f, gain, silentLog: true);
        ModAudio.SndLine("rt.dojscie", "dojscie", $"pan=+0.00 rel=rowno barwa=jasna gap=0.00 vol={F(Nominal(gain))} puls=0 | x_id={id}");
        Mark("rt.dojscie");
    }

    private const string CelFront = "rt.cel.przod", CelBack = "rt.cel.tyl";
    private static bool _celOn;
    private static float _celFadeFrom = -1f;
    private static float _celLastGain;
    private static float _celPan, _celHz;
    private static bool _celPulse;
    private static string _celLogRel, _celLogTimbre;
    private static float _celLogVol = -1f, _celLogPan = -9f, _celLogAt;
    private static bool _celLogPulse;
    private const float CelFade = 0.2f;

    public static float ThreatGain(float d) => Mathf.Clamp(0.06f + 0.32f * (1f - (d - 1f) / 11f), 0.06f, 0.38f);

    public static void ThreatTick(SeqThreat t, bool visible, bool facing)
    {
        if (!Enabled) { ThreatStop("wyłączone"); return; }
        float now = Now;
        if (t == null || !visible)
        {
            if (!_celOn) return;
            if (_celFadeFrom < 0f) _celFadeFrom = now;
            float k = Mathf.Clamp01((now - _celFadeFrom) / CelFade);
            if (k >= 1f) { ThreatStop(t == null ? "cel zniknął" : "poza linią wzroku"); return; }
            float g = _celLastGain * (1f - k);
            var fw = _celPulse ? Wave.TrianglePulse : Wave.Triangle;
            var bw = _celPulse ? Wave.MuffledPulse : Wave.Muffled;
            ModAudio.Loop(CelFront, fw, 220, _celHz, _celPan, g * _wf, silentLog: true);
            ModAudio.Loop(CelBack, bw, 220, _celHz, _celPan, g * _wb, silentLog: true);
            return;
        }
        _celFadeFrom = -1f;
        var r = SpatialFrame.Rel(t.Head);
        float f = r.Front;
        float hz = 220f * Mathf.Pow(2f, 0.5f * f);
        _wf = Mathf.Sqrt(Mathf.Max(0f, (1f + f) / 2f));
        _wb = Mathf.Sqrt(Mathf.Max(0f, (1f - f) / 2f));
        float gain = ThreatGain(r.Distance);
        _celLastGain = gain;
        _celPan = r.Pan;
        _celHz = hz;
        _celPulse = facing;
        var front = facing ? Wave.TrianglePulse : Wave.Triangle;
        var back = facing ? Wave.MuffledPulse : Wave.Muffled;
        ModAudio.Loop(CelFront, front, 220, hz, r.Pan, gain * _wf, silentLog: true);
        ModAudio.Loop(CelBack, back, 220, hz, r.Pan, gain * _wb, silentLog: true);
        bool first = !_celOn;
        _celOn = true;
        float vol = Nominal(gain);
        bool changed = first || r.RelWord != _celLogRel || r.Timbre != _celLogTimbre || facing != _celLogPulse
            || Mathf.Abs(vol - _celLogVol) >= 0.03f || Mathf.Abs(r.Pan - _celLogPan) >= 0.12f;
        if (changed || now - _celLogAt >= 1f)
        {
            _celLogRel = r.RelWord; _celLogTimbre = r.Timbre; _celLogPulse = facing; _celLogVol = vol; _celLogPan = r.Pan; _celLogAt = now;
            ModAudio.SndLine("rt.cel", "ciagly", $"pan={F2(r.Pan)} rel={r.RelWord} barwa={r.Timbre} gap=0.00 vol={F(vol)} puls={(facing ? 1 : 0)} | x_a={F(r.Angle, "F0")} x_d={F(r.Distance)} x_id={t.Key}");
        }
        Mark("rt.cel", t.Label);
    }

    private static float _wf = 1f, _wb;

    public static void ThreatStop(string why)
    {
        if (!_celOn) return;
        _celOn = false;
        _celFadeFrom = -1f;
        ModAudio.Stop(CelFront, why, silentLog: true);
        ModAudio.Stop(CelBack, why, silentLog: true);
        ModAudio.SndLine("rt.cel", "cisza", $"pan=+0.00 rel=rowno barwa=jasna gap=0.00 vol=0.00 puls=0 | x_why={why.Replace(' ', '_')}");
    }

    public static bool ThreatSounding => _celOn;

    public static string LastThreatTimbre => _celLogTimbre;

    public static void Alarm(string id)
    {
        if (!Enabled) return;
        bool on = true;
        try { on = Settings.SpatialAlertCue.Value; } catch { }
        if (!on) { ModLog.Line("SEQ", "zauważenie: sygnał wyłączony ustawieniem"); return; }
        float gain = 0.8f;
        ModAudio.Event("rt.alarm", "rt.alarm", rate => Synth.TwoTones(rate, 1568, 1175, 0.07, Wave.Hollow), 1568, 0f, gain, silentLog: true);
        ModAudio.SndLine("rt.alarm", "alarm", $"pan=+0.00 rel=rowno barwa=jasna gap=0.00 vol={F(Nominal(gain))} puls=0 | x_id={id}");
        Mark("rt.alarm");
    }

    public static bool Notice(string id, out bool first)
    {
        first = false;
        bool on = true;
#if FULL
        try { on = Settings.SpatialNoticeCue.Value; } catch { }
        if (!on) { ModLog.Line("SND-OFF", $"rt.uwaga {id}: dzwonek wyłączony ustawieniem SpatialNoticeCue; tylko zdanie"); return false; }
#else
        try { on = Settings.SpatialAlertCue.Value; } catch { }
        if (!on) { ModLog.Line("SND-OFF", $"rt.uwaga {id}: dzwonek wyłączony ustawieniem SpatialAlertCue; tylko zdanie"); return false; }
#endif
        float gain = 0.8f;
        ModAudio.Event("rt.uwaga", "rt.uwaga", rate => Synth.Bell(rate), 1319, 0f, gain, silentLog: true);
        ModAudio.SndLine("rt.uwaga", "dzwonek", $"pan=+0.00 rel=rowno barwa=jasna gap=0.00 vol={F(Nominal(gain))} puls=0 | x_id={id}");
        first = Heard.Add("rt.uwaga");
        return true;
    }

    private static float _thumpAt = float.NegativeInfinity;

    private static float _obstacleCheckAt = float.NegativeInfinity;

    public static void ObstacleTick()
    {
        if (!Enabled) return;
        bool wall = true;
        try { wall = Settings.SoundWallCue.Value; } catch { }
        if (!wall) return;
        float now = Now;
        if (now - _thumpAt < 0.3f) return;
        if (now - _obstacleCheckAt < 0.05f) return;
        _obstacleCheckAt = now;
        var pm = WorldRefs.PlayerMove;
        var feet = WorldRefs.Feet;
        if (pm == null || !feet.HasValue) return;
        Vector3 v;
        try { v = pm.rb.velocity; } catch { return; }
        v.y = 0f;
        float speed = v.magnitude;
        Vector3 dir;
        if (speed >= 0.25f) dir = v / speed;
        else
        {
            int mv = 0, mh = 0;
            float yaw = 0f;
            try { mv = pm.moveV; mh = pm.moveH; yaw = pm.rotX; } catch { return; }
            if (mv == 0 && mh == 0) return;
            float rad = yaw * Mathf.Deg2Rad;
            var fwd = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            var right = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
            dir = fwd * mv + right * mh;
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();
        }
        var side = new Vector3(dir.z, 0f, -dir.x);
        var player = WorldRefs.PlayerObject;
        float best = float.MaxValue;
        Vector3 hitAt = Vector3.zero;
        for (int i = -1; i <= 1; i++)
        {
            var o = feet.Value + Vector3.up * 0.3f + side * (0.2f * i);
            RaycastHit[] hits;
            try { hits = Physics.RaycastAll(o, dir, 0.5f + Walk.PathPlanner.BodyRadius, Walk.PathPlanner.ObstacleMask, QueryTriggerInteraction.Ignore); }
            catch { return; }
            if (hits == null) continue;
            for (int j = 0; j < hits.Length; j++)
            {
                var h = hits[j];
                var c = h.collider;
                if (c == null) continue;
                try
                {
                    if (player != null && c.transform.IsChildOf(player.transform)) continue;
                    if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                }
                catch { continue; }
                if (h.distance < best) { best = h.distance; hitAt = h.point; }
            }
        }
        if (best > 0.5f + Walk.PathPlanner.BodyRadius) return;
        _thumpAt = now;
        var r = SpatialFrame.Rel(hitAt);
        float gain = 0.7f;
        ModAudio.Event("rt.przeszkoda", "rt.stuk", rate => Synth.Thump(rate), 180, r.Pan, gain, silentLog: true);
        ModAudio.SndLine("rt.przeszkoda", "stuk", $"pan={F2(r.Pan)} rel={r.RelWord} barwa=stlumiona gap=0.30 vol={F(Nominal(gain))} puls=0 | x_a={F(r.Angle, "F0")} x_d={F(best)}");
        Mark("rt.przeszkoda");
    }

    public static void StopAll(string why)
    {
        if (_markerOn) ModLog.Line("SEQ", $"znak drogi: impulsy milkną ({why})");
        _markerOn = false;
        ThreatStop(why);
    }
}
