using Il2Cpp;
using MiSideAccess.Diagnostics;
using UnityEngine;

namespace MiSideAccess.Game;

public static class VoiceRefs
{
    public static string LanguageVoice
    {
        get { try { return GlobalGame.LanguageVoice ?? string.Empty; } catch { return string.Empty; } }
    }

    public static float VolumeVoice
    {
        get
        {
#if FULL
            try { return GlobalGame.volumeVoice; } catch { return 1f; }
#else
            return 1f;
#endif
        }
    }

    public static bool PlayerVoiceEnabled
    {
        get
        {
#if FULL
            try { return GlobalGame.voicePlayerX; } catch { return true; }
#else
            return true;
#endif
        }
    }

    public static bool FolderMissing(World w)
    {
        if (w == null) return true;
#if FULL
        try { return w.folderNotExists; } catch { return true; }
#else
        try
        {
            if (w.soundsVoice != null) return false;
            string v = LanguageVoice;
            string loc = LocationOf(w);
            return string.IsNullOrEmpty(v) || string.IsNullOrEmpty(loc) || Files(v, loc).Count == 0;
        }
        catch { return true; }
#endif
    }

    public static string LocationOf(World w)
    {
        try { return w?.nameLocation; } catch { return null; }
    }

    private static string DataDir
    {
        get
        {
            string d = null;
            try { d = GlobalGame.dataFiles; } catch { }
            if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) return d;
            try { return Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, "Data"); } catch { return null; }
        }
    }

    private static readonly Dictionary<string, HashSet<int>> FileCache = new(StringComparer.Ordinal);

    public static HashSet<int> Files(string voice, string location)
    {
        if (string.IsNullOrEmpty(voice) || string.IsNullOrEmpty(location)) return new HashSet<int>();
        string key = voice + "|" + location;
        if (FileCache.TryGetValue(key, out var set)) return set;
        set = new HashSet<int>();
        try
        {
            string dir = Path.Combine(DataDir ?? string.Empty, "LanguagesVoice", voice, "LocationDialogue " + location);
            if (Directory.Exists(dir))
                foreach (var f in Directory.GetFiles(dir, "*.ogg"))
                    if (int.TryParse(Path.GetFileNameWithoutExtension(f), out int n)) set.Add(n);
        }
        catch (Exception ex) { ModLog.Verbose("VOICE", "pliki nagrań: " + ex.Message); }
        FileCache[key] = set;
        return set;
    }

    public static bool HasRecording(World w, int index)
    {
        string v = LanguageVoice;
        if (string.IsNullOrEmpty(v) || w == null || index < 1) return false;
        try
        {
            var list = w.soundsVoice;
            if (list != null && index < list.Count && list[index] != null) return true;
        }
        catch { }
        return Files(v, LocationOf(w)).Contains(index);
    }

    public static AudioSource SourceOf(Dialogue_3DText d)
    {
        try { return d?.sounds?.audioSource; } catch { return null; }
    }

    public static World WorldOf(Dialogue_3DText d)
    {
        try { var w = d?.sounds?.wrld; if (w != null) return w; } catch { }
        try { if (d != null) return WorldRefs.WorldOf(d.gameObject); } catch { }
        return WorldRefs.World;
    }

    public static AudioClip ClipOf(Dialogue_3DText d)
    {
        try { return d?.audioVoice; } catch { return null; }
    }

    public static bool WillBeVoiced(Dialogue_3DText d, int index, out string why)
    {
        why = null;
        string v = LanguageVoice;
        if (string.IsNullOrEmpty(v)) { why = "głos wyłączony"; return false; }
        var w = WorldOf(d);
        if (w == null) { why = "brak świata"; return false; }
        if (FolderMissing(w)) { why = "brak folderu lokacji w głosie"; return false; }
#if FULL
        if (VolumeVoice <= 0.001f) { why = "głośność dubbingu zero"; return false; }
        try { if (d.dontVoice) { why = "kwestia bez głosu"; return false; } } catch { }
        try
        {
            var ad = d.sounds?.GetComponent<AudioDialogue>();
            if (ad != null && ad.personNotVoice) { why = "mówiący bez głosu"; return false; }
        }
        catch { }
#endif
        var src = SourceOf(d);
        if (src == null) { why = "brak źródła dźwięku"; return false; }
        try
        {
            if (!src.isActiveAndEnabled) { why = "źródło wyłączone (głos gracza wyłączony?)"; return false; }
            if (src.mute || src.volume <= 0.001f) { why = "źródło wyciszone"; return false; }
        }
        catch { }
        if (!HasRecording(w, index)) { why = "brak pliku nagrania"; return false; }
        return true;
    }

    public static bool HasFile(Dialogue_3DText d, int index)
    {
        var w = WorldOf(d);
        return w != null && !string.IsNullOrEmpty(LanguageVoice) && HasRecording(w, index);
    }

    public static bool Playing(AudioSource src, AudioClip clip)
    {
        if (src == null || clip == null) return false;
        try
        {
            if (!src.isPlaying) return false;
            var c = src.clip;
            return c != null && c.Pointer == clip.Pointer;
        }
        catch { return false; }
    }

    public static int PhoneIndex(Tamagotchi_Dialogue d)
    {
        try
        {
            var run = d?.dialogueRun;
            int i = d.dialogueIndex;
            var arr = run?.dialogue;
            if (arr == null || i < 0 || i >= arr.Length) return -1;
            return arr[i].indexString;
        }
        catch { return -1; }
    }

    public static bool WillBeVoicedPhone(Tamagotchi_Dialogue d, int index, out string why)
    {
        why = null;
        string v = LanguageVoice;
        if (string.IsNullOrEmpty(v)) { why = "głos wyłączony"; return false; }
        var w = PhoneRefs.World ?? WorldRefs.World;
        if (w == null) { why = "brak świata"; return false; }
        if (FolderMissing(w)) { why = "brak folderu lokacji w głosie"; return false; }
#if FULL
        if (VolumeVoice <= 0.001f) { why = "głośność dubbingu zero"; return false; }
#endif
        AudioSource src = null;
        try { src = d?.audioSpeak; } catch { }
        if (src == null) { why = "brak źródła dźwięku"; return false; }
        try
        {
            if (!src.isActiveAndEnabled) { why = "źródło wyłączone"; return false; }
            if (src.mute || src.volume <= 0.001f) { why = "źródło wyciszone"; return false; }
        }
        catch { }
        if (!HasRecording(w, index)) { why = "brak pliku nagrania"; return false; }
        return true;
    }

    public static bool HasFilePhone(int index)
    {
        var w = PhoneRefs.World ?? WorldRefs.World;
        return w != null && !string.IsNullOrEmpty(LanguageVoice) && HasRecording(w, index);
    }

    public static string Describe(World w)
    {
        string v = LanguageVoice;
        string loc = LocationOf(w);
        int files = string.IsNullOrEmpty(v) || string.IsNullOrEmpty(loc) ? 0 : Files(v, loc).Count;
        bool ready = false;
        try { ready = w != null && w.voiceLoadReady; } catch { }
        return $"głos „{(string.IsNullOrEmpty(v) ? "wyłączony" : v)}”, folder lokacji {(w == null ? "?" : FolderMissing(w) ? "brak" : "jest")}, plików {files}, wczytane {ready}, głośność {VolumeVoice:F2}, głos gracza {(PlayerVoiceEnabled ? "włączony" : "wyłączony")}";
    }
}
