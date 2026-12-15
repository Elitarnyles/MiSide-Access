using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class TestVoice
{
    private static bool _captured;
    private static string _original;

    public static string Wanted
    {
        get
        {
            if (!Settings.AnyDevRun) return null;
            string v = (Settings.DevVoice?.Value ?? string.Empty).Trim();
            if (v.Length == 0) return null;
            if (string.Equals(v, "wylaczony", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "wyłączony", StringComparison.OrdinalIgnoreCase)) return string.Empty;
            return v;
        }
    }

    public static void OnSceneLoaded(int buildIndex)
    {
        SetLanguage(buildIndex);
        string want = Wanted;
        if (want == null || buildIndex < SceneKind.FirstGameplayIndex) return;
        string now = null;
        try { now = GlobalGame.LanguageVoice; } catch { }
        if (!_captured) { _captured = true; _original = now ?? string.Empty; }
        if (now == want) { ModLog.Line("TEST-VOICE-SET", $"scena [{buildIndex}]: głos już „{(want.Length == 0 ? "wyłączony" : want)}”"); return; }
        try { GlobalGame.LanguageVoice = want; }
        catch (Exception ex) { ModLog.Line("TEST-VOICE-SET", "nie wyszło: " + ModLog.FirstLine(ex.Message)); return; }
        ModLog.Line("TEST-VOICE-SET", $"scena [{buildIndex}]: głos „{(string.IsNullOrEmpty(now) ? "wyłączony" : now)}” -> „{(want.Length == 0 ? "wyłączony" : want)}” (tylko pole w pamięci procesu, bez PlayerPrefs)");
    }

    public static void SetForMenu(string want)
    {
        if (!Settings.AnyDevRun || want == null) return;
        string now = null;
        try { now = GlobalGame.LanguageVoice; } catch { }
        if (!_captured) { _captured = true; _original = now ?? string.Empty; }
        try { GlobalGame.LanguageVoice = want; }
        catch (Exception ex) { ModLog.Line("TEST-VOICE-SET", "menu: nie wyszło: " + ModLog.FirstLine(ex.Message)); return; }
        ModLog.Line("TEST-VOICE-SET", $"menu: głos „{(string.IsNullOrEmpty(now) ? "wyłączony" : now)}” -> „{(want.Length == 0 ? "wyłączony" : want)}” (tylko pole w pamięci procesu, bez PlayerPrefs)");
    }

    public static void Restore()
    {
        RestoreLanguage();
        if (!_captured) return;
        string now = null;
        try { now = GlobalGame.LanguageVoice; } catch { }
        try { GlobalGame.LanguageVoice = _original; } catch { }
        ModLog.Line("TEST-VOICE-SET", $"koniec testu: głos „{(string.IsNullOrEmpty(now) ? "wyłączony" : now)}” -> zastany „{(string.IsNullOrEmpty(_original) ? "wyłączony" : _original)}”");
        _captured = false;
    }

    private static string _originalLanguage;
    private static bool _menuSeen;

    private static void SetLanguage(int buildIndex)
    {
        string want = Settings.AnyDevRun ? (Settings.DevLanguage?.Value ?? string.Empty).Trim() : string.Empty;
        if (want.Length == 0) return;
        if (buildIndex == 2) _menuSeen = true;
        if (buildIndex < SceneKind.FirstGameplayIndex && !(buildIndex == 1 && _menuSeen)) return;
        try
        {
            string now = GlobalGame.Language;
            int files = ReloadTexts(want);
            if (now != want) _originalLanguage ??= now ?? string.Empty;
            GlobalGame.Language = want;
            ModLog.Line("TEST-LANG-SET", $"scena [{buildIndex}]: język gry „{now}” -> „{want}” (tylko pamięć procesu, bez PlayerPrefs; plików napisów {files} z {GlobalLanguage.languageText?.Count ?? 0})");
        }
        catch (Exception ex) { ModLog.Line("TEST-LANG-SET", "nie wyszło: " + ModLog.FirstLine(ex.Message)); }
    }

    private static int ReloadTexts(string language)
    {
        int n = 0;
        var list = GlobalLanguage.languageText;
        if (list == null) return 0;
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            string path = Path.Combine(Localization.LanguageNames.DataDir, "Languages", language, e.name + ".txt");
            if (!File.Exists(path)) continue;
            e.strings = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStringArray(File.ReadAllLines(path));
            n++;
        }
        return n;
    }

    private static void RestoreLanguage()
    {
        if (_originalLanguage == null) return;
        try { GlobalGame.Language = _originalLanguage; } catch { }
        ModLog.Line("TEST-LANG-SET", $"koniec testu: język gry z powrotem „{_originalLanguage}”");
        _originalLanguage = null;
    }
}

public static class TestMute
{
    private static bool _logged;
    private static bool _installed;
    private static int _blocked;

    public static bool Wanted
    {
        get
        {
            if (!Settings.AnyDevRun) return false;
            if (Edition.IsFull) return true;
            return TestVoice.Wanted != null;
        }
    }

    public static bool Patched { get; private set; }

    public static void Install(HarmonyLib.Harmony harmony)
    {
        if (_installed) return;
        _installed = true;
        try
        {
            var setter = typeof(AudioListener).GetProperty(nameof(AudioListener.volume))?.GetSetMethod();
            if (setter == null) { ModLog.Line("TEST-MUTE", "brak metody zapisu głośności słuchacza; zostaje wyciszenie co klatkę"); return; }
            harmony.Patch(setter, prefix: new HarmonyLib.HarmonyMethod(typeof(TestMute).GetMethod(nameof(VolumePre), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            Patched = true;
            ModLog.Line("TEST-MUTE", "tryb testowy: łatka na zapisie głośności słuchacza (każda wartość gry to zero)");
        }
        catch (Exception ex) { ModLog.Line("TEST-MUTE", $"łatka na zapisie głośności NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}; zostaje wyciszenie co klatkę"); }
    }

    private static void VolumePre(ref float __0)
    {
        if (!Wanted) return;
        if (__0 > 0f) _blocked++;
        __0 = 0f;
    }

    public static int Blocked => _blocked;

    public static void Late()
    {
        if (!Wanted) return;
        try { AudioListener.volume = 0f; } catch { return; }
        ExtraOnLocation();
        if (_logged) return;
        _logged = true;
        ModLog.Line("TEST-MUTE", $"tryb testowy: dźwięk gry wyciszony (AudioListener.volume = 0 co klatkę{(Patched ? " i łatka na każdym zapisie gry" : ", bez łatki")}){(MiSideAccess.A11y.Sound.ModAudio.TestListenerSilenced ? "; dźwięki moda idą przez to samo wyciszenie (TEST-MUTE-MOD)" : "; dźwięki moda go pomijają")}");
    }

    private static float _extraFor = -2f;

    private static void ExtraOnLocation()
    {
        float since = SceneKind.LocationSince;
        if (since == _extraFor || !SceneKind.IsGameplay) return;
        if (WorldRefs.World == null && Time.realtimeSinceStartup - since < 3f) return;
        _extraFor = since;
        int extra = 0;
        try
        {
            foreach (var s in UnityEngine.Object.FindObjectsOfType<AudioSource>())
            {
                if (s == null) continue;
                bool own = false;
                try { own = s.gameObject.name.StartsWith("MiSideAccess", StringComparison.Ordinal); } catch { }
                if (own) continue;
                bool ignore = false;
                try { ignore = s.ignoreListenerVolume; } catch { }
                if (!ignore) continue;
                extra++;
                try { s.mute = true; } catch { }
            }
        }
        catch { }
        int video = 0;
        try
        {
            foreach (var v in UnityEngine.Object.FindObjectsOfType<UnityEngine.Video.VideoPlayer>())
            {
                if (v == null) continue;
                video++;
                try { for (ushort t = 0; t < 4; t++) v.SetDirectAudioMute(t, true); } catch { }
            }
        }
        catch { }
        ModLog.Line("TEST-MUTE-EXTRA", $"lokacja [{SceneKind.BuildIndex}]: źródeł dźwięku poza głośnością słuchacza (spoza moda) {extra}, odtwarzaczy filmów {video}; wyciszone");
        try
        {
            var sl = WorldRefs.World?.GetComponent<Scene_Load>();
            if (sl == null) { ModLog.Line("TEST-CHAIN", $"lokacja [{SceneKind.BuildIndex}] z [{SceneKind.PreviousIndex}]: brak Scene_Load"); return; }
            string load = string.Empty;
#if FULL
            load = $", loading {sl.loading}, loadFinish {sl.loadFinish}";
#endif
            ModLog.Line("TEST-CHAIN", $"lokacja [{SceneKind.BuildIndex}] z [{SceneKind.PreviousIndex}], wejście {SceneKind.Entry}, etap {SceneKind.EntryLevel}; Scene_Load: modeLoad {(int)sl.modeLoad}, nextOnReadyProgress {sl.nextOnReadyProgress}{load}; aktywna scena Unity [{SceneKind.UnityActiveIndex}], wczytanych scen rozgrywki {SceneKind.LoadedGameplayScenes}");
        }
        catch (Exception ex) { ModLog.Line("TEST-CHAIN", "odczyt Scene_Load: " + ModLog.FirstLine(ex.Message)); }
    }
}

public static class TestVoiceObserver
{
    private sealed class Play
    {
        public AudioSource Src;
        public IntPtr Clip;
        public float Length;
        public float Start;
        public string What;
    }

    private static readonly Dictionary<IntPtr, Play> Playing = new();
    private static float _scanAt = float.NegativeInfinity;
    private static readonly List<(AudioSource Src, AudioClip Clip, string What)> Candidates = new();

    public static void Tick()
    {
        if (!Settings.AnyDevRun || !SceneKind.IsGameplay) return;
        float now = Time.realtimeSinceStartup;
        if (now - _scanAt >= 0.1f)
        {
            _scanAt = now;
            Candidates.Clear();
            try
            {
                foreach (var d in UnityEngine.Object.FindObjectsOfType<Dialogue_3DText>())
                {
                    if (d == null) continue;
                    AudioClip c = null; AudioSource s = null; int idx = -1;
                    try { c = d.audioVoice; s = d.sounds?.audioSource; idx = d.indexString; } catch { }
                    if (c != null && s != null) Candidates.Add((s, c, "3d " + idx));
                }
            }
            catch { }
            try
            {
                var td = PhoneRefs.Dialogue;
                if (td != null && td.audioVoice != null && td.audioSpeak != null) Candidates.Add((td.audioSpeak, td.audioVoice, "telefon " + VoiceRefs.PhoneIndex(td)));
            }
            catch { }
        }

        foreach (var (s, c, what) in Candidates)
        {
            if (!WorldRefs.Alive(s) || !WorldRefs.Alive(c)) continue;
            IntPtr sp;
            try { sp = s.Pointer; } catch { continue; }
            if (Playing.ContainsKey(sp)) continue;
            if (!VoiceRefs.Playing(s, c)) continue;
            float len = 0f;
            try { len = c.length; } catch { }
            Playing[sp] = new Play { Src = s, Clip = c.Pointer, Length = len, Start = now, What = what };
            ModLog.Line("TEST-VOICE", $"start {what}: klip {len.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} s");
        }

        if (Playing.Count == 0) return;
        bool paused = false;
        try { var gc = GameRefs.GameController; paused = gc != null && gc.isPaused; } catch { }
        foreach (var kv in Playing.ToList())
        {
            var p = kv.Value;
            string why = null;
            if (!WorldRefs.Alive(p.Src)) why = "źródło zniknęło";
            else if (!paused)
            {
                try
                {
                    var c = p.Src.clip;
                    if (c == null || c.Pointer != p.Clip) why = "inny klip";
                    else if (!p.Src.isPlaying) why = "koniec";
                }
                catch { why = "błąd odczytu"; }
            }
            if (why == null) continue;
            Playing.Remove(kv.Key);
            float dt = now - p.Start;
            ModLog.Line("TEST-VOICE", $"stop {p.What}: {why}, trwało {dt.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} s, klip {p.Length.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} s");
        }
    }
}
