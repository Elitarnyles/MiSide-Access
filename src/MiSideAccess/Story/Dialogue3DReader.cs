using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Story;

public static class Dialogue3DReader
{
    private const int PlayerTheme = 3;
    private const int MitaTheme = 0;
    private const float SpeakerGap = 15f;

    private static readonly HashSet<string> Seen = new();
    private static readonly Dictionary<IntPtr, int> EmptyFrames = new();
    private static float _scanAt = float.NegativeInfinity;
    private static IntPtr _nowPtr;
    private static int _memCount = -1;
    private static int _lastTheme = -1;
    private static float _lastAt = float.NegativeInfinity;

    public static string LastLine { get; private set; }

    public static int Count { get; private set; }

    public static void Reset()
    {
        Seen.Clear();
        EmptyFrames.Clear();
        Speakers.Clear();
        LabeledThemes.Clear();
        _ctxWorld = null;
        SpeakerClips.Clear();
        _scanAt = float.NegativeInfinity;
        _nowPtr = IntPtr.Zero;
        _memCount = -1;
        _lastTheme = -1;
        _lastAt = float.NegativeInfinity;
        LastLine = null;
        Count = 0;
        LastTheme = -1;
        LastAt = float.NegativeInfinity;
        ThemeCounts.Clear();
    }

    public static void Tick()
    {
        if (!SceneProfiles.CurrentHasWalking) return;
        if (_twoSpeakersPending && !A11y.RealTime.SequenceHost.Owns) SayTwoSpeakers("po sekwencji");
        var gc = WorldRefs.GameController;
        if (gc == null) return;

        IntPtr now = IntPtr.Zero;
        int mem = -1;
        try { now = gc.dialogueTextNow == null ? IntPtr.Zero : gc.dialogueTextNow.Pointer; } catch { }
        try { mem = gc.dialoguesMemory?.Count ?? -1; } catch { }
        bool changed = now != _nowPtr || mem != _memCount;
        _nowPtr = now;
        _memCount = mem;
        float t = Time.realtimeSinceStartup;
        if (!changed && SpeakerClipChanged()) changed = true;
        if (!changed && t - _scanAt < 0.25f && EmptyFrames.Count == 0) return;
        _scanAt = t;

        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<Dialogue_3DText> all;
        try { all = UnityEngine.Object.FindObjectsOfType<Dialogue_3DText>(); }
        catch { return; }
        if (all == null) return;

        foreach (var d in all)
        {
            if (d == null) continue;
            IntPtr ptr;
            string text;
            int index;
            int id;
            try { ptr = d.Pointer; text = d.textPrint; index = d.indexString; id = d.GetInstanceID(); }
            catch { continue; }
            try { _ctxWorld = WorldRefs.WorldOf(d.gameObject); } catch { _ctxWorld = null; }
            NoteSpeaker(d);

            if (string.IsNullOrWhiteSpace(text))
            {
                EmptyFrames.TryGetValue(ptr, out int n);
                EmptyFrames[ptr] = ++n;
                if (n < 3) continue;
                text = FromFile(index);
                if (string.IsNullOrWhiteSpace(text)) continue;
            }
            EmptyFrames.Remove(ptr);

            string key = id + "|" + index + "|" + text;
            if (!Seen.Add(key)) continue;
            Speak(d, text, ptr, index, id);
        }
    }

    private static readonly List<AudioSource> Speakers = new();
    private static readonly Dictionary<IntPtr, IntPtr> SpeakerClips = new();

    private static void NoteSpeaker(Dialogue_3DText d)
    {
        try
        {
            var src = d.sounds?.audioSource;
            if (src == null || Speakers.Count > 16) return;
            IntPtr p = src.Pointer;
            if (SpeakerClips.ContainsKey(p)) return;
            Speakers.Add(src);
            SpeakerClips[p] = IntPtr.Zero;
        }
        catch { }
    }

    private static bool SpeakerClipChanged()
    {
        if (Speakers.Count == 0) return false;
        try { if (string.IsNullOrEmpty(VoiceRefs.LanguageVoice)) return false; } catch { return false; }
        bool any = false;
        for (int i = Speakers.Count - 1; i >= 0; i--)
        {
            var s = Speakers[i];
            try
            {
                if (!WorldRefs.Alive(s)) { SpeakerClips.Remove(s.Pointer); Speakers.RemoveAt(i); continue; }
                if (!s.isPlaying) continue;
                var c = s.clip;
                IntPtr cp = c == null ? IntPtr.Zero : c.Pointer;
                if (SpeakerClips.TryGetValue(s.Pointer, out var was) && was == cp) continue;
                SpeakerClips[s.Pointer] = cp;
                any = true;
            }
            catch { Speakers.RemoveAt(i); }
        }
        return any;
    }

    private static World _ctxWorld;

    private static string FromFile(int index)
    {
        try
        {
            var w = _ctxWorld ?? WorldRefs.World;
            if (w == null || index < 1) return null;
            string s = GlobalLanguage.GetString("LocationDialogue " + w.nameLocation, index - 1);
            return LikeGame(s);
        }
        catch { return null; }
    }

    internal static string FileLine(int index)
    {
        string s = UiText.Collapse(FromFile(index) ?? string.Empty).TrimEnd('~', ' ');
        return s.Length == 0 || UiText.IsMissingTranslation(s) ? null : s;
    }

    private static string LikeGame(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        int c = s.IndexOf(" //", StringComparison.Ordinal);
        if (c > 0) s = s.Substring(0, c);
        string name = null;
        try { name = GlobalGame.namePlayer; } catch { }
        if (!string.IsNullOrEmpty(name)) ModLog.PlayerName = name;
        if (!string.IsNullOrEmpty(name)) s = s.Replace("[player]", name).Replace("[Player]", name).Replace("<name>", name);
#if FULL
        if (!string.IsNullOrEmpty(name)) s = s.Replace("[p]", name);
#endif
        foreach (var m in new[] { ":)", ":(", ";)", ";(", ")", "(" }) s = s.Replace(m, string.Empty);
        return s;
    }

    private static string EnglishLine(int index)
    {
        try
        {
            var w = _ctxWorld ?? WorldRefs.World;
            if (w == null || index < 1) return null;
            string dir = Path.GetDirectoryName(Application.dataPath);
            string path = Path.Combine(dir ?? string.Empty, "Data", "Languages", "English", "LocationDialogue " + w.nameLocation + ".txt");
            if (!File.Exists(path)) return null;
            var lines = File.ReadAllLines(path);
            if (index - 1 >= lines.Length) return null;
            string s = LikeGame(lines[index - 1]);
            s = UiText.Collapse(s ?? string.Empty);
            return s.Length == 0 ? null : s;
        }
        catch { return null; }
    }

    public static string PlayerLabel()
    {
        try
        {
            string s = UiText.Collapse(GlobalLanguage.GetString("Names", 1));
            if (s.Length > 0 && !UiText.IsMissingTranslation(s) && !UiText.IsPrefabPlaceholder(s)) return s;
        }
        catch { }
        return Strings.T("dlg.player_label");
    }

    public static string SpeakerName(int theme)
    {
        if (theme == PlayerTheme) return PlayerLabel();
        string p = null;
        try { p = SceneProfiles.Current?.SpeakerLabel(theme); } catch { }
        if (!string.IsNullOrEmpty(p)) return p;
        return theme == MitaTheme ? MitaLabel() : null;
    }

    private static readonly Dictionary<int, string> LabeledThemes = new();
    private static bool _twoSpeakersSaid;

    private static void NoteSecondSpeaker(int theme, string who)
    {
        string profileLabel = null;
        try { profileLabel = SceneProfiles.Current?.SpeakerLabel(theme); } catch { }
        if (string.IsNullOrEmpty(profileLabel)) return;
        if (LabeledThemes.ContainsKey(theme)) { LabeledThemes[theme] = who; return; }
        bool other = LabeledThemes.Any(kv => kv.Key != theme && kv.Value != who && FirstWord(kv.Value) == FirstWord(who));
        LabeledThemes[theme] = who;
        if (!other || _twoSpeakersSaid) return;
        _twoSpeakersSaid = true;
        ModLog.Line("DLG3D-LABEL", $"druga postać z etykietą (motyw {theme}): objaśnienie raz w sesji");
        if (A11y.RealTime.SequenceHost.Owns) { _twoSpeakersPending = true; ModLog.Line("DLG3D-LABEL", "objaśnienie czeka do końca sekwencji"); return; }
        SayTwoSpeakers("od razu");
    }

    private static bool _twoSpeakersPending;

    private static void SayTwoSpeakers(string when)
    {
        _twoSpeakersPending = false;
        string text = Strings.T("dlg.two_speakers");
        ModLog.Line("DLG3D-LABEL", $"objaśnienie dwóch mówiących ({when})");
        Speech.Say(text, interrupt: false, context: "dialogue-hint", allowRepeat: true, maxReturns: 1);
        History.Add(text);
    }

    private static string FirstWord(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        int i = s.IndexOf(' ');
        return (i < 0 ? s : s.Substring(0, i)).ToLowerInvariant();
    }

    private static string MitaLabel()
    {
        try
        {
            string s = UiText.Collapse(GlobalLanguage.GetString("Names", 0));
            if (s.Length > 0 && !UiText.IsMissingTranslation(s) && !UiText.IsPrefabPlaceholder(s)) return s;
        }
        catch { }
        return null;
    }

    private static void Speak(Dialogue_3DText d, string raw, IntPtr ptr, int index, int id)
    {
        int theme = -1;
        try { theme = (int)d.themeDialogue; } catch { }
        string line = DialogueReader.Clean(raw);
        if (line.Length == 0)
        {
            ModLog.Line("DLG3D-MISSING", $"motyw {theme} indexString {index}: brak tekstu");
            return;
        }

        string say = line;
        if (UiText.IsMissingTranslation(line))
        {
            say = Strings.T("dlg.question_marks");
            if (Config.Settings.ReadUntranslatedOriginal.Value)
            {
                string en = EnglishLine(index);
                if (!string.IsNullOrEmpty(en)) say = Strings.T("dlg.original", say, en);
            }
        }
        else if (line.Contains("???")) say = NameMarks(line, index);
        else if (Config.Settings.TranslateUntranslated.Value && Lang.UntranslatedAllowed)
        {
            string tr = null;
            try { tr = SceneProfiles.Current?.UntranslatedSpeech(line); } catch { }
            if (!string.IsNullOrEmpty(tr)) say = tr;
        }
        say = say.TrimEnd('~', ' ');
        if (say.Length == 0) say = line;
#if FULL
        try
        {
            int th = -1;
            try { th = (int)d.themeDialogue; } catch { }
            string alt = SceneProfiles.Current?.SpokenLine(th, say, index);
            if (!string.IsNullOrWhiteSpace(alt) && alt != say) { ModLog.Line("DLG3D-SPOKEN", $"indexString {index}: do mowy: {alt}"); say = alt; }
        }
        catch { }
#endif

        float now = Time.realtimeSinceStartup;
#if FULL
        bool bg = false;
        try { bg = SceneProfiles.Current?.BackgroundLine(d) ?? false; } catch { bg = false; }
        if (bg && ChatterMode != Chatter.Thread) { SpeakBackground(d, theme, index, id, ptr, line, say, now); return; }
#endif
        string label = null;
        string who = SpeakerName(theme);
        bool sameSpeaker = _lastTheme == theme;
        if (theme == PlayerTheme) label = who;
        else if (who != null)
        {
            if (_lastTheme != theme || now - _lastAt > SpeakerGap || Config.Settings.SpeakerNameEveryLine.Value) label = who;
            NoteSecondSpeaker(theme, who);
        }
        _lastTheme = theme;
        _lastAt = now;
        LastTheme = theme;
        LastAt = now;
        ThemeCounts.TryGetValue(theme, out int tc);
        ThemeCounts[theme] = tc + 1;

        string logged = label == null ? line : Strings.T("msg.speaker_line", label, line);
        string spoken = label == null ? say : Strings.T("msg.speaker_line", label, say);
        LastLine = spoken;
        Count++;
        int serial = ++_serial;
        int dScene = -1;
        try { dScene = d.gameObject.scene.buildIndex; } catch { }
        ModLog.Line("DLG3D", $"[{dScene}] motyw {theme} indexString {index} id {ptr.ToString("x")} nr {id}: {logged}");
#if FULL
        NotifyLine(dScene, index, theme, false);
        _lastWasBg = false;
        string pre = null;
        bool preWeight = false;
        try { pre = SceneProfiles.Current?.LinePrefix(d, index); } catch { pre = null; }
        if (!string.IsNullOrWhiteSpace(pre))
        {
            pre = pre.Trim();
            preWeight = SceneBeats.ContainsWeight(pre);
            if (DubbingOn()) { Speech.Say(pre, interrupt: false, context: "scene", allowRepeat: true, important: preWeight, maxReturns: preWeight ? -1 : 1); pre = null; }
            else if (label == null && who != null) spoken = Strings.T("msg.speaker_line", who, say);
        }
        else pre = null;
#else
        string pre = null;
        bool preWeight = false;
#endif

        string heard = null;
        try { heard = SceneProfiles.Current?.HeardOnly(d, index, line); } catch { }
        if (!string.IsNullOrEmpty(heard))
        {
            ModLog.Line("DLG3D-HEARD", $"indexString {index}: napisu nie widać, mowa: {heard}");
            LastLine = heard;
            Speech.Say(heard, interrupt: false, context: "dialogue", allowRepeat: true, valid: () => _serial == serial, maxReturns: 1);
            History.Add(heard);
            return;
        }

        if (VoiceLine(d, index, theme, who, sameSpeaker, line, say, spoken, serial)) return;

        if (pre != null && preWeight) Speech.Say(pre + " " + spoken, interrupt: false, context: "dialogue", allowRepeat: true, important: true);
        else Speech.Say(pre != null ? pre + " " + spoken : spoken, interrupt: false, context: "dialogue", allowRepeat: true, valid: () => _serial == serial, maxReturns: 1);
        History.Add(spoken);
    }

#if FULL

    internal enum Chatter { Background, HistoryOnly, Thread }

    private static bool DubbingOn()
    {
        try { return !string.IsNullOrEmpty(VoiceRefs.LanguageVoice) && VoiceWatcher.Setting != VoiceWatcher.LineMode.Read; } catch { return false; }
    }

    internal static Chatter ChatterMode
    {
        get
        {
            string v;
            try { v = Config.Settings.BackgroundChatter?.Value ?? string.Empty; } catch { v = string.Empty; }
            v = v.Trim().ToLowerInvariant().Replace('ą', 'a').Replace('ę', 'e').Replace('ł', 'l').Replace('ó', 'o').Replace('ś', 's').Replace('ż', 'z').Replace('ź', 'z').Replace('ć', 'c').Replace('ń', 'n');
            if (v.Contains("histor")) return Chatter.HistoryOnly;
            if (v.Contains("watek") || v.Contains("thread")) return Chatter.Thread;
            return Chatter.Background;
        }
    }

    internal static event Action<int, int, int, bool> LineShown;

    private static void NotifyLine(int scene, int index, int theme, bool background)
    {
        var h = LineShown;
        if (h == null) return;
        try { h(scene, index, theme, background); } catch (Exception ex) { ModLog.Line("DLG3D", $"LineShown: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static bool _lastWasBg;
    private static int _lastBgTheme = -1;
    private static float _lastBgAt = float.NegativeInfinity;

    internal static float LastBackgroundAt => _lastBgAt;

    internal static int BackgroundLines { get; private set; }

    private static void SpeakBackground(Dialogue_3DText d, int theme, int index, int id, IntPtr ptr, string line, string say, float now)
    {
        BackgroundLines++;
        string who = SpeakerName(theme);
        bool chainStart = !(_lastWasBg && _lastBgTheme == theme && now - _lastBgAt < 8f);
        _lastWasBg = true;
        _lastBgTheme = theme;
        _lastBgAt = now;
        _lastTheme = -2;
        string label = who == null ? Strings.T("dlg.bg_label_anon") : Strings.T("dlg.bg_label", who);
        string full = Strings.T("msg.speaker_line", label, line);
        string spoken = chainStart ? Strings.T("msg.speaker_line", label, say) : say;
        int dScene = -1;
        try { dScene = d.gameObject.scene.buildIndex; } catch { }
        ModLog.Line("DLG3D", $"[{dScene}] motyw {theme} indexString {index} id {ptr.ToString("x")} nr {id} (w tle): {full}");
        NotifyLine(dScene, index, theme, true);
        History.Add(full);
        var mode = ChatterMode;
        bool voiced = false;
        try
        {
            if (!string.IsNullOrEmpty(VoiceRefs.LanguageVoice) && VoiceWatcher.Setting != VoiceWatcher.LineMode.Read && VoiceRefs.WillBeVoiced(d, index, out _))
            {
                voiced = true;
                VoiceWatcher.Begin("3d", index, () => VoiceRefs.SourceOf(d), () => VoiceRefs.ClipOf(d), expected: true, onStart: null, onMiss: null);
            }
        }
        catch { voiced = false; }
        if (voiced) { ModLog.Line("SAY-BG-HIST", $"[chatter] nagranie aktora, mod milczy (w historii): {full}"); return; }
        if (mode == Chatter.HistoryOnly) { ModLog.Line("SAY-BG-HIST", $"[chatter] ustawienie „tylko historia”: {full}"); return; }
        Speech.Say(spoken, interrupt: false, context: "chatter", allowRepeat: true, background: true);
    }
#endif

    private static bool VoiceLine(Dialogue_3DText d, int index, int theme, string who, bool sameSpeaker, string line, string say, string spoken, int serial)
    {
        var mode = VoiceWatcher.Setting;
        bool voiceOn = !string.IsNullOrEmpty(VoiceRefs.LanguageVoice);
        if (!voiceOn) return false;
        Func<AudioSource> src = () => VoiceRefs.SourceOf(d);
        Func<AudioClip> clip = () => VoiceRefs.ClipOf(d);
        string why = null;
        bool willPlay = mode != VoiceWatcher.LineMode.Read && VoiceRefs.WillBeVoiced(d, index, out why);
        bool fileOnly = !willPlay && mode == VoiceWatcher.LineMode.Speaker && VoiceRefs.HasFile(d, index);
        if (!willPlay && !fileOnly)
        {
            ModLog.Line("DLG3D-VOICE", $"indexString {index}: czytam ({(mode == VoiceWatcher.LineMode.Read ? "tryb czytaj" : why)})");
            VoiceWatcher.Begin("3d", index, src, clip, expected: false, null, null);
            return false;
        }

        string full = who == null ? line : Strings.T("msg.speaker_line", who, line);
        LastLine = full;
        History.Add(full);
        string labelText = VoicedLabel(who, sameSpeaker);
        void SayLabel()
        {
            if (string.IsNullOrEmpty(labelText)) { ModLog.Line("DLG3D-VOICE", $"indexString {index}: bez imienia (ustawienie albo nieznany mówiący)"); return; }
            Speech.Say(labelText, interrupt: false, context: "speaker", allowRepeat: true, valid: Speech.NoReturn);
        }
        if (fileOnly)
        {
            ModLog.Line("DLG3D-VOICE", $"indexString {index}: tryb mowiacy, plik jest ({why}); samo imię");
            SayLabel();
            VoiceWatcher.Begin("3d", index, src, clip, expected: false, null, null);
            return true;
        }
        ModLog.Line("DLG3D-VOICE", $"indexString {index}: nagranie aktora; imię „{labelText ?? "-"}”, treść w historii");
        bool readOnMiss = mode == VoiceWatcher.LineMode.Auto;
        VoiceWatcher.Begin("3d", index, src, clip, expected: true,
            onStart: SayLabel,
            onMiss: () =>
            {
                if (readOnMiss) Speech.Say(spoken, interrupt: false, context: "dialogue", allowRepeat: true, valid: () => _serial == serial, maxReturns: 1);
                else SayLabel();
            });
        return true;
    }

    internal static string VoicedLabel(string who, bool sameSpeaker)
    {
        if (string.IsNullOrEmpty(who)) return null;
        string v = "kazda";
        try { v = (Config.Settings.VoicedSpeakerName?.Value ?? "kazda").Trim().ToLowerInvariant(); } catch { }
        if (v is "nigdy" or "never") return null;
        if (v is "zmiana" or "change" && sameSpeaker) return null;
        return who;
    }

    private static string NameMarks(string line, int index)
    {
        bool name = false;
        try
        {
            var w = _ctxWorld ?? WorldRefs.World;
            if (w != null && index >= 1)
            {
                string raw = GlobalLanguage.GetString("LocationDialogue " + w.nameLocation, index - 1) ?? string.Empty;
                name = raw.Contains("[player]") || raw.Contains("[Player]") || raw.Contains("<name>") || raw.Contains("[p]");
            }
        }
        catch { }
#if FULL
        if (!name)
        {
            string q = System.Text.RegularExpressions.Regex.Replace(line, @"(?<=[\p{L}\p{N}])\?{3}", "?");
            if (!q.Contains("???")) return q;
        }
#endif
        string words = name ? Strings.T("dlg.name_marks") : Strings.T("dlg.question_marks_inline");
        string s = System.Text.RegularExpressions.Regex.Replace(line, @"\s*\?{3}(?=[\p{L}\p{N}])", " " + words + " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\s*\?{3}", " " + words);
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();
        if (s.Length > 0 && char.IsLower(s[0]) && line.TrimStart().StartsWith("???", StringComparison.Ordinal))
            s = char.ToUpperInvariant(s[0]) + s.Substring(1);
        return s;
    }

    public static void NotePlayerLine()
    {
        _lastTheme = PlayerTheme;
        _lastAt = Time.realtimeSinceStartup;
        _serial++;
    }

    private static int _serial;

    public static void NoteNarration()
    {
        try { if (!Gameplay.MinigameHost.Owns) return; } catch { return; }
        if (_lastTheme == MitaTheme) _narrationResets++;
        _lastTheme = -1;
    }

    private static int _narrationResets;

    public static int NarrationResets => _narrationResets;

    private static readonly Dictionary<int, int> ThemeCounts = new();

    public static int CountOf(int theme) => ThemeCounts.TryGetValue(theme, out int n) ? n : 0;

    public static int LastTheme { get; private set; } = -1;

    public static float LastAt { get; private set; } = float.NegativeInfinity;
}
