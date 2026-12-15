using System.Globalization;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Localization;
using UnityEngine;

namespace MiSideAccess.A11y.Sound;

public static class ModAudio
{
    private sealed class Voice
    {
        public string Name;
        public AudioSource Src;
        public AudioSource LoopSrc;
        public bool Looping;
        public string LoopKey;
        public double LoopBaseHz;
        public float LastRefresh;
        public float LogPan = float.NaN, LogHz = float.NaN, LogVol = float.NaN, LogAt;
        public int Probes;
        public bool Fading;
        public float FadeAt, FadeFrom;
        public float RampAt = float.NegativeInfinity;
    }

    private const float FadeSeconds = 0.04f;

    private static bool _initTried;
    private static GameObject _go;
    private static int _rate = 48000;
    private static readonly Dictionary<string, Voice> Voices = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, AudioClip> Clips = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, double> ClipHz = new(StringComparer.Ordinal);

    private const int MaxSources = 12;

    private const float KeepAlive = 0.25f;

    public static bool Available { get; private set; }

    public static bool Failed { get; private set; }

    public static int LatencyMs { get; private set; }

    public static int SndCount { get; private set; }

    private static float Now => Time.realtimeSinceStartup;

    private static string F(double v, string fmt = "F2") => v.ToString(fmt, CultureInfo.InvariantCulture);

    public static float Master
    {
        get
        {
            if (TestMuted && !TestListenerSilenced) return 0f;
            int v = 70;
            try { v = Settings.SoundVolume.Value; } catch { }
            return Mathf.Clamp(v, 0, 100) / 100f;
        }
    }

    public static bool TestListenerSilenced
    {
        get { try { return Settings.AnyDevRun && TestMute.Wanted; } catch { return false; } }
    }

    public static bool TestMuted
    {
        get { try { return Settings.AnyDevRun; } catch { return false; } }
    }

    private static void Init()
    {
        _initTried = true;
        try
        {
            _rate = AudioSettings.outputSampleRate;
            if (_rate <= 0) _rate = 48000;
            int buf = 0, num = 0;
            try { AudioSettings.GetDSPBufferSize(out buf, out num); } catch (Exception ex) { ModLog.Line("AUDIO", $"GetDSPBufferSize: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
            LatencyMs = buf > 0 && num > 0 ? (int)Math.Round(1000.0 * buf * num / _rate) : -1;

            _go = new GameObject("MiSideAccess Sounds");
            UnityEngine.Object.DontDestroyOnLoad(_go);
            _go.hideFlags = HideFlags.HideAndDontSave;

            var probe = ClipFor("probe", () => Synth.Tone(_rate, 440, 0.02, Wave.Sine), 440);
            var src = NewSource("probe");
            src.clip = probe;
            src.Stop();
            Available = probe != null && src != null;
            if (TestMuted) ModLog.Line("TEST-MUTE-MOD", TestListenerSilenced
                ? "tryb testowy: dźwięki moda grają z prawdziwą głośnością przez wyciszonego słuchacza gry (w słuchawkach cisza); energia mierzona na źródle (SND-AUDIBLE); wiersze SND zostają"
                : "tryb testowy: dźwięki moda grają z głośnością 0 (słuchacz gry nie jest wyciszony); wiersze SND zostają (słuchacz testu czyta je z logu)");
            ModLog.Line("AUDIO", $"częstotliwość {_rate} Hz, bufor DSP {buf} próbek × {num}, szacunek opóźnienia Unity {(LatencyMs < 0 ? "nieznany" : LatencyMs + " ms")} plus do jednej klatki odczytu; "
                + $"samosprawdzenie: AudioClip.Create i SetData działają, AudioSource gotowe; głośność moda {Settings.SoundVolume.Value}");
        }
        catch (Exception ex)
        {
            Available = false;
            Failed = true;
            ModLog.Line("AUDIO", $"dźwięki moda WYŁĄCZONE, API dźwięku zawiodło: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
        }
    }

    private static AudioSource NewSource(string name)
    {
        var src = _go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.spatialize = false;
        src.dopplerLevel = 0f;
        src.priority = 0;
        src.bypassEffects = true;
        src.bypassListenerEffects = true;
        src.bypassReverbZones = true;
        src.ignoreListenerVolume = !TestListenerSilenced;
        src.outputAudioMixerGroup = null;
        src.loop = false;
        src.volume = 0f;
        return src;
    }

    private static AudioClip ClipFor(string key, Func<float[]> make, double hz)
    {
        if (Clips.TryGetValue(key, out var c) && c != null) return c;
        var data = make();
        var clip = AudioClip.Create("MiSideAccess " + key, data.Length, 1, _rate, false);
        clip.SetData(new Il2CppStructArray<float>(data), 0);
        clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
        Clips[key] = clip;
        ClipHz[key] = hz;
        return clip;
    }

    private static Voice VoiceFor(string name)
    {
        if (Voices.TryGetValue(name, out var v) && v.Src != null) return v;
        if (v == null)
        {
            if (Voices.Count >= MaxSources)
            {
                var old = Voices.Values.Where(x => !x.Looping && !x.Fading).OrderBy(x => x.LastRefresh).FirstOrDefault();
                if (old == null) return null;
                Voices.Remove(old.Name);
                try { if (old.LoopSrc != null) { old.LoopSrc.Stop(); old.LoopSrc.loop = false; } } catch { }
                v = new Voice { Name = name, Src = old.Src, LoopSrc = old.LoopSrc };
                Voices[name] = v;
                return v;
            }
            v = new Voice { Name = name };
            Voices[name] = v;
        }
        v.Src = NewSource(name);
        return v;
    }

    private static AudioSource LoopSource(Voice v)
    {
        if (v.LoopSrc == null) v.LoopSrc = NewSource(v.Name + " ciągły");
        return v.LoopSrc;
    }

    private static bool Ready()
    {
        if (!_initTried) Init();
        if (!Available) return false;
        if (_go == null)
        {
            ModLog.Line("AUDIO", "obiekt dźwięków moda zniknął; tworzę go od nowa");
            Voices.Clear();
            Clips.Clear();
            _initTried = false;
            Init();
            if (!Available) return false;
        }
        return true;
    }

    public static void Loop(string voice, Wave wave, double baseHz, double hz, float pan, float gain, string note = null, bool silentLog = false)
    {
        if (!Ready()) return;
        try
        {
            var v = VoiceFor(voice);
            if (v == null) return;
            string key = $"loop:{wave}:{baseHz:F0}";
            var src = LoopSource(v);
            if (v.Fading && v.LoopKey == key)
            {
                v.Fading = false;
                v.Looping = true;
                v.RampAt = Now;
                v.LogPan = v.LogHz = v.LogVol = float.NaN;
            }
            else if (!v.Looping || v.LoopKey != key)
            {
                double actual = baseHz;
                var clip = ClipFor(key, () => Synth.Loop(_rate, baseHz, wave, out actual), baseHz);
                if (ClipHz.TryGetValue(key, out double known) && known > 0 && Math.Abs(actual - baseHz) < 1e-9) actual = known;
                ClipHz[key] = actual;
                v.LoopBaseHz = actual;
                src.Stop();
                src.clip = clip;
                src.loop = true;
                v.Looping = true;
                v.Fading = false;
                v.LoopKey = key;
                v.RampAt = Now;
                v.LogPan = v.LogHz = v.LogVol = float.NaN;
                Apply(src, pan, (float)(hz / v.LoopBaseHz), gain * 0.2f);
                src.Play();
                Probe(v, src, clip);
            }
            float ramp = Mathf.Clamp01((Now - v.RampAt) / FadeSeconds);
            Apply(src, pan, (float)(hz / v.LoopBaseHz), gain * Mathf.Lerp(0.2f, 1f, ramp));
            v.LastRefresh = Now;
            float vol = gain * Master;
            bool changed = float.IsNaN(v.LogPan) || Math.Abs(pan - v.LogPan) >= 0.05f
                || Math.Abs(Math.Log(hz / v.LogHz, 2) * 12) >= 0.5 || Math.Abs(vol - v.LogVol) >= Math.Max(0.05f, 0.15f * v.LogVol);
            if (!silentLog && (changed || Now - v.LogAt >= 1f))
            {
                v.LogPan = pan; v.LogHz = (float)hz; v.LogVol = vol; v.LogAt = Now;
                Snd(voice, "ciagly", pan, hz, -1, vol, note);
            }
        }
        catch (Exception ex) { Fault("Loop " + voice, ex); }
    }

    public static void Stop(string voice, string why = null, bool silentLog = false)
    {
        if (!Voices.TryGetValue(voice, out var v) || !v.Looping) return;
        v.Looping = false;
        v.Fading = true;
        v.FadeAt = Now;
        try { v.FadeFrom = v.LoopSrc != null ? v.LoopSrc.volume : 0f; } catch { v.FadeFrom = 0f; }
        if (!silentLog) Snd(voice, "cisza", 0, 0, -1, 0, why);
    }

    public static bool IsLooping(string voice) => Voices.TryGetValue(voice, out var v) && v.Looping;

    public static float NominalMaster
    {
        get
        {
            int v = 70;
            try { v = Settings.SoundVolume.Value; } catch { }
            return Mathf.Clamp(v, 0, 100) / 100f;
        }
    }

    public static void SndLine(string voice, string kind, string fields)
    {
        SndCount++;
        ModLog.Line("SND", $"t={F(Now, "F3")} g={voice} e={kind} {fields}");
    }

    private static void FadeTick(Voice v, float now)
    {
        if (!v.Fading) return;
        try
        {
            var src = v.LoopSrc;
            float k = (now - v.FadeAt) / FadeSeconds;
            if (src == null || k >= 1f)
            {
                if (src != null) { src.Stop(); src.loop = false; src.volume = 0f; }
                v.Fading = false;
                v.LoopKey = null;
                return;
            }
            src.volume = v.FadeFrom * (1f - k);
        }
        catch { v.Fading = false; v.LoopKey = null; }
    }

    public static void StopAll(string why)
    {
        foreach (var name in Voices.Keys.ToList()) Stop(name, why);
    }

    public static void Pulse(string voice, Wave wave, double hz, double seconds, float pan, float gain, float gap, string note = null)
    {
        if (!Ready()) return;
        try
        {
            var v = VoiceFor(voice);
            if (v == null) return;
            if (v.Looping) Stop(voice, "impuls");
            double q = Semitone(hz);
            int ms = (int)Math.Round(seconds * 1000);
            var clip = ClipFor($"pulse:{wave}:{q:F1}:{ms}", () => Synth.Tone(_rate, q, seconds, wave), q);
            var src = v.Src;
            Apply(src, pan, 1f, gain);
            src.PlayOneShot(clip, 1f);
            v.LastRefresh = Now;
            Snd(voice, "impuls", pan, q, gap, gain * Master, note);
            Probe(v, src, clip);
        }
        catch (Exception ex) { Fault("Pulse " + voice, ex); }
    }

    public static void PulseShaped(string voice, string key, Func<int, double, float[]> make, double hz, float pan, float gain, float gap, string note = null, bool silentLog = false)
    {
        if (!Ready()) return;
        try
        {
            var v = VoiceFor(voice);
            if (v == null) return;
            if (v.Looping) Stop(voice, "impuls");
            double q = Semitone(hz);
            var clip = ClipFor($"shaped:{key}:{q:F1}", () => make(_rate, q), q);
            var src = v.Src;
            Apply(src, pan, 1f, gain);
            src.PlayOneShot(clip, 1f);
            v.LastRefresh = Now;
            if (!silentLog) Snd(voice, "impuls", pan, q, gap, gain * Master, note);
            Probe(v, src, clip);
        }
        catch (Exception ex) { Fault("PulseShaped " + voice, ex); }
    }

    public static void Event(string voice, string key, Func<int, float[]> make, double hz, float pan, float gain, string note = null, bool silentLog = false)
    {
        if (!Ready()) return;
        try
        {
            var v = VoiceFor(voice);
            if (v == null) return;
            var clip = ClipFor("event:" + key, () => make(_rate), hz);
            var src = v.Src;
            Apply(src, pan, 1f, gain);
            src.PlayOneShot(clip, 1f);
            v.LastRefresh = Now;
            if (!silentLog) Snd(voice, "zdarzenie", pan, hz, -1, gain * Master, note);
            Probe(v, src, clip);
        }
        catch (Exception ex) { Fault("Event " + voice, ex); }
    }

    private static void Apply(AudioSource src, float pan, float pitch, float gain)
    {
        src.panStereo = Mathf.Clamp(pan, -1f, 1f);
        src.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
        src.volume = Mathf.Clamp01(gain * Master);
    }

    private static double Semitone(double hz)
    {
        if (hz <= 0) return hz;
        double n = Math.Round(12 * Math.Log(hz / 440.0, 2));
        return 440.0 * Math.Pow(2, n / 12.0);
    }

    private static int _faults;

    private static void Fault(string what, Exception ex)
    {
        if (++_faults <= 3) ModLog.Line("AUDIO", $"{what}: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
        if (_faults == 20)
        {
            Available = false;
            Failed = true;
            ModLog.Line("AUDIO", "dźwięki moda WYŁĄCZONE po powtarzających się błędach API dźwięku");
        }
    }

    private static void Snd(string voice, string kind, float pan, double hz, float gap, float vol, string note)
    {
        SndCount++;
        string g = gap >= 0 ? " gap=" + F(gap) : string.Empty;
        string n = string.IsNullOrEmpty(note) ? string.Empty : " " + note;
        ModLog.Line("SND", $"t={F(Now, "F3")} g={voice} e={kind} pan={(pan >= 0 ? "+" : "")}{F(pan)} hz={F(hz, "F0")}{g} vol={F(vol)}{n}");
    }

    public static void Tick()
    {
        if (!_initTried) Init();
        if (!Available) return;
        float now = Now;
        foreach (var v in Voices.Values.ToList())
        {
            if (v.Looping && now - v.LastRefresh > KeepAlive) Stop(v.Name, "bez odświeżenia");
            FadeTick(v, now);
        }
        if (_probe != null) ProbeTick();
    }

    public static void ChangeVolume(int delta)
    {
        int v = 70;
        try { v = Settings.SoundVolume.Value; } catch { }
        int nv = Math.Clamp(v + delta, 0, 100);
        try { Settings.SoundVolume.Value = nv; MelonPreferences.Save(); } catch { }
        string text = nv == 0 ? Strings.T("snd.volume_zero") : Strings.T("snd.volume", nv);
        if (Failed) text += " " + Strings.T("snd.unavailable");
        ModLog.Line("SND-VOLUME", $"{v} -> {nv}");
        Speech.SayVerbatim(text, "volume");
        Story.Dialogue3DReader.NoteNarration();
        if (nv > 0) Event("glosnosc", "volume_sample", r => Synth.Tone(r, 660, 0.12, Wave.Sine, 0.005, 0.03), 660, 0f, 0.6f, $"próbka głośności {nv}");
    }

    private sealed class ProbeState
    {
        public Voice V;
        public AudioSource Src;
        public float At;
        public double ListenerBefore;
        public bool Tiny;
    }


    private static ProbeState _probe;
    private static Il2CppStructArray<float> _probeBuf;
    private static int _probesDone;

    private static void Probe(Voice v, AudioSource src, AudioClip clip = null)
    {
        if (!Settings.AnyDevRun || _probe != null || _probesDone >= 40 || v.Probes >= 1 || src == null) return;
        if (TestMuted && !TestListenerSilenced)
        {
            if (_probesDone == 0) ModLog.Line("SND-AUDIBLE", $"g={v.Name}: pomiar pominięty, dźwięki moda wyciszone w teście (TEST-MUTE-MOD)");
            _probesDone = 40;
            return;
        }
        v.Probes++;
        if (TestListenerSilenced)
        {
            if (clip == null) { try { clip = src.clip; } catch { } }
            if (clip == null) return;
            double crms = -1;
            float vol = -1f;
            try
            {
                int n = Math.Min(clip.samples * Math.Max(1, clip.channels), 96000);
                var data = new Il2CppStructArray<float>(n);
                clip.GetData(data, 0);
                crms = BufRms(data);
            }
            catch { }
            try { vol = src.volume; } catch { }
            _probesDone++;
            bool ok = crms > 1e-4 && vol > 0f;
            ModLog.Line("SND-AUDIBLE", ok
                ? $"g={v.Name}: energia w klipie rms {F(crms, "F4")}, głośność źródła moda {F(vol, "F2")} (słuchacz gry wyciszony w teście: wyjścia nie mierzę; słyszalność sprawdza ucho)"
                : $"g={v.Name}: BRAK energii w klipie (rms {F(crms, "F4")}) albo głośność źródła zero ({F(vol, "F2")})");
            return;
        }
        _probe = new ProbeState { V = v, Src = src, At = Now, ListenerBefore = ListenerRms() };
    }

    private static double ListenerRms()
    {
        try
        {
            _probeBuf ??= new Il2CppStructArray<float>(512);
            double best = 0;
            for (int ch = 0; ch < 2; ch++)
            {
                AudioListener.GetOutputData(_probeBuf, ch);
                best = Math.Max(best, BufRms(_probeBuf));
            }
            return best;
        }
        catch { return -1; }
    }

    private static double BufRms(Il2CppStructArray<float> buf)
    {
        double s = 0;
        for (int i = 0; i < buf.Length; i++) s += buf[i] * (double)buf[i];
        return Math.Sqrt(s / buf.Length);
    }

    private static void ProbeTick()
    {
        var p = _probe;
        float dt = Now - p.At;
        double rms = -1;
        try
        {
            var buf = new Il2CppStructArray<float>(256);
            rms = 0;
            for (int ch = 0; ch < 2; ch++)
            {
                p.Src.GetOutputData(buf, ch);
                rms = Math.Max(rms, BufRms(buf));
            }
        }
        catch (Exception ex)
        {
            ModLog.Line("SND-AUDIBLE", $"g={p.V.Name}: pomiar nieczynny: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
            _probe = null;
            _probesDone++;
            return;
        }
        if (rms > (p.Tiny ? 1e-8 : 1e-4))
        {
            double after = ListenerRms();
            ModLog.Line("SND-AUDIBLE", $"g={p.V.Name}: energia na wyjściu źródła po {dt * 1000:F0} ms (rms {(p.Tiny ? rms.ToString("E2", CultureInfo.InvariantCulture) + " przy głośności pomiaru −80 dB" : F(rms, "F4"))}); wyjście słuchacza rms przed {F(p.ListenerBefore, "F4")}, po {F(after, "F4")}");
            _probe = null;
            _probesDone++;
            return;
        }
        if (dt > 0.5f)
        {
            ModLog.Line("SND-AUDIBLE", $"g={p.V.Name}: BRAK energii na wyjściu źródła po {dt * 1000:F0} ms");
            _probe = null;
            _probesDone++;
        }
    }
}
