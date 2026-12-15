using System.Globalization;
using MiSideAccess.A11y.Sound;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.A11y.RealTime;

public static class TrackCue
{
    private static string F2(float v) => (v >= 0 ? "+" : "") + v.ToString("F2", CultureInfo.InvariantCulture);
    private static string F(float v, string fmt = "F2") => v.ToString(fmt, CultureInfo.InvariantCulture);

    private static string _key;
    private static float _nextAt = float.NegativeInfinity;
    private static bool _explained;

    private const double RefHz = 900.0;

    public static string Tracking => _key;

    public static void Reset()
    {
        _key = null;
        _nextAt = float.NegativeInfinity;
    }

    public static float Gap(float d) => Mathf.Clamp(0.15f + 0.06f * d, 0.15f, 0.6f);

    private static void Stop(string why)
    {
        if (_key == null) return;
        ModAudio.SndLine("rt.namiar", "cisza", $"pan=+0.00 rel=rowno barwa=jasna gap=0.00 vol=0.00 puls=0 | x_why={why.Replace(' ', '_')}");
        _key = null;
    }

    public static void Tick()
    {
        var profile = SceneProfiles.Current;
        if (profile == null || !profile.HasWalking || !GameplayGate.InWalkFamily || MinigameHost.Owns) { Stop("poza chodzeniem"); return; }
        if (!SpatialCues.Enabled) { Stop("wyłączone"); return; }
        Target sel = null;
        try { sel = Targets.ByKey(WalkNav.SelectedKey); } catch { }
        bool want = false;
        if (SequenceHost.Owns) want = SequenceHost.AllowsTrack(sel);
        else { try { want = sel != null && profile.TrackTarget(sel); } catch { } }
        if (!want) { Stop(sel == null ? "brak zaznaczenia" : SequenceHost.Owns ? "sekwencja: znak drogi albo zaznaczenie bez namiaru" : "zaznaczenie bez namiaru"); return; }

        float now = Time.realtimeSinceStartup;
        if (_key != sel.Key) { _key = sel.Key; _nextAt = now; }
        if (now < _nextAt) return;
        var p = sel.Center;
        var r = SpatialFrame.Rel(p);
        float gap = Gap(r.Distance);
        _nextAt = now + gap;
        float f = r.Front;
        double hz = RefHz * Math.Pow(2.0, 0.5 * f);
        bool front = f >= 0f;
        float gain = 0.45f;
        ModAudio.PulseShaped("rt.namiar", front ? "rt.namiar.przod" : "rt.namiar.tyl",
            (rate, q) => Synth.RefTone(rate, RefHz, q, 0.014, 0.008, 0.026, front ? Wave.Triangle : Wave.Sine), hz, r.Pan, gain, gap, silentLog: true);
        ModAudio.SndLine("rt.namiar", "tik", $"pan={F2(r.Pan)} rel={r.RelWord} barwa={r.Timbre} gap={F(gap)} vol={F(gain * ModAudio.NominalMaster)} puls=0 | x_a={F(r.Angle, "F0")} x_d={F(r.Distance)} x_id={sel.Key}");
        bool inAction = SequenceHost.Owns;
        if (!_explained && !(inAction && _explainedShort))
        {
            string label = string.IsNullOrEmpty(sel.Name) ? Strings.T("rt.track_generic") : Lang.LowerFirst(sel.Name);
            string text;
            if (inAction) { _explainedShort = true; text = Strings.T("rt.first_track_short", label); }
            else { _explained = true; text = Strings.T("rt.first_track", label); }
            ModLog.Line("SEQ", $"objaśnienie przy pierwszym dźwięku rt.namiar{(inAction ? " (krótkie, w sekwencji)" : string.Empty)}");
            Speech.Say(text, interrupt: false, context: "rt", allowRepeat: true, urgent: true);
            History.Add(text);
        }
    }

    private static bool _explainedShort;
}
