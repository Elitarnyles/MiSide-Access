using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Story;

public static class VoiceWatcher
{
    public enum LineMode { Auto, Read, Speaker }

    public static LineMode Setting
    {
        get
        {
            var mode = Configured;
            return mode == LineMode.Auto && VoiceDiffersFromText ? LineMode.Read : mode;
        }
    }

    public static LineMode Configured
    {
        get
        {
            string v = string.Empty;
            try { v = (Settings.VoiceLineMode?.Value ?? "auto").Trim().ToLowerInvariant(); } catch { }
            if (v == "czytaj" || v == "read") return LineMode.Read;
            if (v == "mowiacy" || v == "mówiący" || v == "speaker") return LineMode.Speaker;
            return LineMode.Auto;
        }
    }

    public static bool VoiceDiffersFromText
    {
        get
        {
            string voice = VoiceRefs.LanguageVoice;
            if (string.IsNullOrWhiteSpace(voice) || voice.Trim() == "0") return false;
            string text = GameRefs.GameLanguage;
            if (string.IsNullOrWhiteSpace(text)) return false;
            if (voice == _diffVoice && text == _diffText) return _diffResult;
            _diffVoice = voice;
            _diffText = text;
            _diffResult = LanguageFamily(voice) != LanguageFamily(text);
            return _diffResult;
        }
    }

    private static string _diffVoice, _diffText;
    private static bool _diffResult;

    internal static string LanguageFamily(string folder)
    {
        string s = (folder ?? string.Empty).Trim().ToLowerInvariant();
        if (s.StartsWith("pt-", StringComparison.Ordinal) || s.StartsWith("portug", StringComparison.Ordinal)) return "portuguese";
        if (s.StartsWith("bel", StringComparison.Ordinal)) return "belarusian";
        if (s.Contains("russian", StringComparison.Ordinal)) return "russian";
        if (s.StartsWith("chinese", StringComparison.Ordinal)) return "chinese";
        int i = 0;
        while (i < s.Length && char.IsLetter(s[i])) i++;
        return i > 0 ? s[..i] : s;
    }

    private sealed class Watch
    {
        public string Kind;
        public int Index;
        public Func<AudioSource> Src;
        public Func<AudioClip> Clip;
        public float Deadline;
        public bool Expected;
        public bool Loaded;
        public Action OnStart;
        public Action OnMiss;
    }

    private sealed class Track
    {
        public AudioSource Src;
        public IntPtr ClipPtr;
        public float Length;
        public float Played;
        public float StartReal;
        public string Kind;
        public int Index;
    }

    private static readonly List<Watch> Watches = new();
    private static Track _track;
    private static int _modeLoggedFor = int.MinValue;

    private const float PendingSeconds = 2f;

    private const float ObserveSeconds = 3f;

    public static int Started { get; private set; }

    public static int Missed { get; private set; }

    public static void Reset()
    {
        Watches.Clear();
        Speech.VoiceAwait(false);
        if (_track != null) { ModLog.Line("VOICE-END", $"{_track.Kind} {_track.Index}: koniec sceny po {_track.Played:F2} s z {_track.Length:F2} s"); _track = null; }
        Speech.VoiceReset();
        Started = 0;
        Missed = 0;
    }

    private static float Now => Time.realtimeSinceStartup;

    public static bool Begin(string kind, int index, Func<AudioSource> src, Func<AudioClip> clip, bool expected, Action onStart, Action onMiss)
    {
        for (int i = Watches.Count - 1; i >= 0; i--)
        {
            var old = Watches[i];
            if (old.Kind != kind) continue;
            if (old.Expected) { Missed++; ModLog.Line("VOICE-MISS", $"{old.Kind} {old.Index}: zastąpiona nową kwestią, nagranie nie zagrało; treść jest w historii"); }
            Watches.RemoveAt(i);
        }
        var w = new Watch { Kind = kind, Index = index, Src = src, Clip = clip, Expected = expected, OnStart = onStart, OnMiss = onMiss, Deadline = Now + (expected ? PendingSeconds : ObserveSeconds) };
        AudioSource s = null; AudioClip c = null;
        try { s = src(); c = clip(); } catch { }
        if (c != null && VoiceRefs.Playing(s, c))
        {
            SyncAwait();
            StartTrack(w, s, c, unexpected: !expected);
            return true;
        }
        Watches.Add(w);
        if (expected)
        {
            w.Loaded = c != null;
            ModLog.Line("VOICE-PENDING", $"{kind} {index}: gra ma nagranie, {(c == null ? "jeszcze wczytuje" : "jeszcze nie gra")}; czekam najwyżej {PendingSeconds:F0} s");
        }
        SyncAwait();
        return false;
    }

    private static void SyncAwait() => Speech.VoiceAwait(Watches.Any(x => x.Expected));

    public static void Tick()
    {
        LogModeOnce();
        bool paused = Paused();

        if (_track != null) TickTrack(paused);

        if (Watches.Count == 0) return;
        float now = Now;
        for (int i = Watches.Count - 1; i >= 0; i--)
        {
            var w = Watches[i];
            AudioSource s = null; AudioClip c = null;
            try { s = w.Src(); c = w.Clip(); } catch { }
            if (w.Expected && !w.Loaded && c != null)
            {
                w.Loaded = true;
                ModLog.Line("VOICE-LOADED", $"{w.Kind} {w.Index}: nagranie wczytane ({c.length:F2} s)");
            }
            if (c != null && VoiceRefs.Playing(s, c))
            {
                Watches.RemoveAt(i);
                SyncAwait();
                StartTrack(w, s, c, unexpected: !w.Expected);
                continue;
            }
            if (paused) { w.Deadline += Time.unscaledDeltaTime; continue; }
            if (now < w.Deadline) continue;
            Watches.RemoveAt(i);
            if (!w.Expected) continue;
            Missed++;
            SyncAwait();
            ModLog.Line("VOICE-MISS", $"{w.Kind} {w.Index}: gra zapowiadała nagranie, ale po {PendingSeconds:F0} s nie gra; mod mówi treść");
            try { w.OnMiss?.Invoke(); } catch (Exception ex) { ModLog.Verbose("VOICE", "treść po braku nagrania: " + ex.Message); }
        }
    }

    private static void StartTrack(Watch w, AudioSource s, AudioClip c, bool unexpected)
    {
        if (_track != null)
        {
            ModLog.Line("VOICE-END", $"{_track.Kind} {_track.Index}: następne nagranie po {_track.Played:F2} s z {_track.Length:F2} s");
            _track = null;
        }
        float len = 0f;
        try { len = c.length; } catch { }
        _track = new Track { Src = s, ClipPtr = c.Pointer, Length = len, Played = 0f, StartReal = Now, Kind = w.Kind, Index = w.Index };
        Started++;
        if (unexpected)
        {
            ModLog.Line("VOICE-UNEXPECTED", $"{w.Kind} {w.Index}: gra zagrała nagranie kwestii, którą mod przeczytał ({len:F2} s); treść już padła");
            Speech.VoiceStarted($"{w.Kind} {w.Index}", cut: false);
            return;
        }
        ModLog.Line("VOICE-START", $"{w.Kind} {w.Index}: nagranie {len:F2} s");
        Speech.VoiceStarted($"{w.Kind} {w.Index}", cut: true);
        try { w.OnStart?.Invoke(); } catch (Exception ex) { ModLog.Verbose("VOICE", "imię przy nagraniu: " + ex.Message); }
        Speech.FlushVoiceResend();
    }

    private static void TickTrack(bool paused)
    {
        var t = _track;
        string why = null;
        if (!WorldRefs.Alive(t.Src)) why = "źródło zniknęło";
        else if (paused) return;
        else
        {
            t.Played += Time.unscaledDeltaTime;
            try
            {
                var c = t.Src.clip;
                if (c == null || c.Pointer != t.ClipPtr) why = "gra podmieniła klip";
                else if (!t.Src.isPlaying) why = "koniec";
            }
            catch { why = "źródło niedostępne"; }
            if (why == null && t.Played > t.Length + 3f) why = "bezpiecznik: dłużej niż klip i 3 s";
        }
        if (why == null) return;
        ModLog.Line("VOICE-END", $"{t.Kind} {t.Index}: {why}; grało {t.Played:F2} s, klip {t.Length:F2} s");
        _track = null;
        Speech.VoiceEnded();
    }

    private static bool Paused()
    {
        try
        {
            var gc = GameRefs.GameController;
            if (gc != null && gc.isPaused) return true;
        }
        catch { }
        try { return Time.timeScale <= 0f; } catch { return false; }
    }

    private static void LogModeOnce()
    {
        int h = SceneKind.ActiveHandle;
        if (h == _modeLoggedFor || !SceneKind.IsGameplay) return;
        var w = WorldRefs.World;
        if (w == null) return;
        _modeLoggedFor = h;
        string mode = Setting switch { LineMode.Read => "czytaj", LineMode.Speaker => "mowiacy", _ => "auto" };
        if (Configured == LineMode.Auto && Setting == LineMode.Read) mode = "auto, czyta treść: głos w innym języku niż tekst gry";
        ModLog.Line("VOICE-MODE", $"scena [{SceneKind.BuildIndex}]: tryb {mode}; {VoiceRefs.Describe(w)}");
    }

    public static bool Playing => _track != null;
}
