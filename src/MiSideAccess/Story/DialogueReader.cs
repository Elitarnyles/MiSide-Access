using System.Text.RegularExpressions;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.Phone;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Story;

public static class DialogueReader
{
    private static IntPtr _run;
    private static int _index = -1;
    private static string _text;
    private static bool _wasEnabled;
    private static bool _hintGiven;
    private static bool _hintWaiting;
    private static bool _wasPlaying;
    private static int _earlySaidFor = -1;
    private static string _earlyText;

    public static string LastLine { get; private set; }

    public static int Index => _index;

    public static void Reset()
    {
        _run = IntPtr.Zero;
        _index = -1;
        _text = null;
        _wasEnabled = false;
        _wasPlaying = false;
        _earlySaidFor = -1;
        _earlyText = null;
        LastLine = null;
        _lastSpeaker = null;
        _hintWaiting = false;
    }

    private static readonly (string Pattern, string Key)[] Emoticons =
    {
        (@"<3", "emo.heart"),
        (@">\.<|>_<", "emo.squint"),
        (@"[:;=]-?D(?![\p{L}])", "emo.grin"),
        (@"[:=]-?[Pp](?![\p{L}])", "emo.tongue"),
        (@";-?\)", "emo.wink"),
        (@"[:=]-?\)|\^_?\^", "emo.smile"),
        (@"[:=]-?\(", "emo.sad"),
    };

    private static readonly Regex RichTag = new(@"</?(b|i|u|s|color|size|material|quad)(=[^>]*)?>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        if (Settings.ReplaceEmoticons.Value)
        {
            foreach (var (pattern, key) in Emoticons)
                s = Regex.Replace(s, pattern, " " + Strings.T(key) + " ");
            s = LoneParens(s);
        }
        s = RichTag.Replace(s, string.Empty);
        s = s.Replace("\\n", " ").Replace("\r", " ").Replace("\n", " ");
        while (s.Contains("  ")) s = s.Replace("  ", " ");
        s = s.Replace(" .", ".").Replace(" ,", ",").Replace(" !", "!").Replace(" ?", "?");
        s = s.Trim();

        if (s.Length > 0 && s.All(c => c == '.' || c == '…' || char.IsWhiteSpace(c))) return Strings.T("emo.silence");
        return s;
    }

    private static string LoneParens(string s)
    {
        int open = s.Count(c => c == '('), close = s.Count(c => c == ')');
        if (close > open)
        {
            string src = s;
            s = Regex.Replace(src, @"(?<=[\p{L}\d.!?…,\s])\)+(?=\s|$)", m =>
            {
                string head = src.Substring(0, m.Index);
                int depth = head.Count(c => c == '(') - head.Count(c => c == ')');
                return depth > 0 ? m.Value : " " + Strings.T("emo.smile");
            });
        }
        else if (open > close)
        {
            string src = s;
            s = Regex.Replace(src, @"(?<=[\p{L}\d.!?…,])\(+(?=\s*$|\s+\p{Lu})", m =>
            {
                string tail = src.Substring(m.Index + m.Length);
                return tail.Contains(')') ? m.Value : " " + Strings.T("emo.sad");
            });
        }
        return s;
    }

    public static void Tick()
    {
        if (!SceneKind.IsFirstLocation) return;
        if (GameplayGate.Mode != GameplayMode.Phone && GameplayGate.Mode != GameplayMode.Name) Speech.VoiceConversation(false);
        var d = PhoneRefs.Dialogue;
        if (d == null) return;

        bool enabled, playing;
        Tamagotchi_Dialogue_Mob run;
        int index;
        string need;
        try
        {
            enabled = d.gameObject.activeInHierarchy && d.enableDialogue;
            playing = d.play;
            run = d.dialogueRun;
            index = d.dialogueIndex;
            need = d.stringDialogueNeed;
        }
        catch { return; }

        if (!enabled)
        {
            if (_wasEnabled) ModLog.Line("DLG-END", $"koniec rozmowy po kwestii {_index}");
            _wasEnabled = false;
            Speech.VoiceConversation(false);
            return;
        }

        if (!_wasEnabled) _run = IntPtr.Zero;
        _wasEnabled = true;

        if (GameplayGate.Mode == GameplayMode.Phone && playing && (Keys.Pressed(KeyCode.E) || Keys.Pressed(KeyCode.Space)))
        {
            ModLog.Line("DLG-EARLY", $"klawisz dalej w trakcie wypisywania kwestii {index}; gra go pomija");
            if (_earlySaidFor != index || _earlyText != need)
            {
                _earlySaidFor = index;
                _earlyText = need;
                Speech.Say(Strings.T("msg.dialogue_typing"), interrupt: false, context: "dialogue-hint", allowRepeat: true);
            }
        }

        if (_wasPlaying && !playing && Settings.SpeakDialogueReady.Value)
        {
            IntPtr readyRun = run == null ? IntPtr.Zero : run.Pointer;
            int readyIndex = index;
            Speech.Say(Strings.T("msg.dialogue_ready"), interrupt: false, context: "dialogue-ready", allowRepeat: true,
                valid: () => { var st = State(); return st.Open && !st.Typing && st.Index == readyIndex && _run == readyRun; });
        }
        _wasPlaying = playing;

        if (_hintWaiting && !Speech.VoiceBusy)
        {
            _hintWaiting = false;
            Speech.Say(Strings.T("msg.dialogue_hint"), interrupt: false, context: "dialogue-hint", urgent: true);
        }

        IntPtr runPtr = run == null ? IntPtr.Zero : run.Pointer;
        if (runPtr == _run && index == _index && need == _text) return;

        bool newConversation = runPtr != _run;
        bool interrupt = !newConversation && _index >= 0 && index != _index;
        _run = runPtr;
        _index = index;
        _text = need;

        string line = Clean(need);
        int count = -1;
        try { count = run?.dialogue?.Length ?? -1; } catch { }
        if (line.Length == 0 || UiText.IsMissingTranslation(line))
        {
            ModLog.Line("DLG-MISSING", $"kwestia {index + 1} z {count}: brak tekstu (\"{need}\")");
            return;
        }

        string speaker = null;
        try { speaker = UiText.Collapse(d.textName?.text ?? string.Empty); } catch { }
        if (string.IsNullOrEmpty(speaker) || UiText.IsPrefabPlaceholder(speaker)) speaker = null;

        bool sayName = speaker != null && (Settings.SpeakerNameEveryLine.Value || newConversation || index == 0);
        string spoken = sayName ? Strings.T("msg.speaker_line", speaker, line) : line;

        ModLog.Line("DLG", $"kwestia {index + 1} z {count}: {spoken}");
        LastLine = speaker == null ? line : Strings.T("msg.speaker_line", speaker, line);
        bool sameSpeaker = speaker != null && speaker == _lastSpeaker;
        _lastSpeaker = speaker;
        bool voiced = PhoneVoiceLine(d, speaker, sameSpeaker, spoken, interrupt);
        if (!voiced)
            Speech.Say(spoken, interrupt: interrupt, context: "dialogue", allowRepeat: true);
        History.Add(LastLine);
        PhoneEvents.NoteReaction();

        if (!_hintGiven && Settings.SpeakHints.Value)
        {
            _hintGiven = true;
            if (voiced && Speech.VoiceBusy) _hintWaiting = true;
            else Speech.Say(Strings.T("msg.dialogue_hint"), interrupt: false, context: "dialogue-hint");
        }
    }

    private static string _lastSpeaker;

    private static bool PhoneVoiceLine(Tamagotchi_Dialogue d, string speaker, bool sameSpeaker, string spoken, bool interrupt)
    {
        if (string.IsNullOrEmpty(VoiceRefs.LanguageVoice)) return false;
        int idx = VoiceRefs.PhoneIndex(d);
        if (idx < 1) return false;
        var mode = VoiceWatcher.Setting;
        Func<AudioSource> src = () => { try { return d.audioSpeak; } catch { return null; } };
        Func<AudioClip> clip = () => { try { return d.audioVoice; } catch { return null; } };
        string why = null;
        bool willPlay = mode != VoiceWatcher.LineMode.Read && VoiceRefs.WillBeVoicedPhone(d, idx, out why);
        bool fileOnly = !willPlay && mode == VoiceWatcher.LineMode.Speaker && VoiceRefs.HasFilePhone(idx);
        if (!willPlay && !fileOnly)
        {
            ModLog.Line("DLG-VOICE", $"wiersz {idx}: czytam ({(mode == VoiceWatcher.LineMode.Read ? "tryb czytaj" : why)})");
            VoiceWatcher.Begin("telefon", idx, src, clip, expected: false, null, null);
            return false;
        }
        string label = Dialogue3DReader.VoicedLabel(speaker, sameSpeaker);
        void SayLabel()
        {
            if (string.IsNullOrEmpty(label)) { ModLog.Line("DLG-VOICE", $"wiersz {idx}: bez imienia"); return; }
            Speech.Say(label, interrupt: false, context: "speaker", allowRepeat: true, valid: Speech.NoReturn);
        }
        if (fileOnly)
        {
            ModLog.Line("DLG-VOICE", $"wiersz {idx}: tryb mowiacy, plik jest ({why}); samo imię");
            SayLabel();
            VoiceWatcher.Begin("telefon", idx, src, clip, expected: false, null, null);
            return true;
        }
        ModLog.Line("DLG-VOICE", $"wiersz {idx}: nagranie aktora; imię „{label ?? "-"}”, treść w historii");
        Speech.VoiceConversation(true);
        bool readOnMiss = mode == VoiceWatcher.LineMode.Auto;
        VoiceWatcher.Begin("telefon", idx, src, clip, expected: true,
            onStart: SayLabel,
            onMiss: () =>
            {
                if (readOnMiss) Speech.Say(spoken, interrupt: false, context: "dialogue", allowRepeat: true);
                else SayLabel();
            });
        return true;
    }

    public static (bool Open, bool Typing, bool Last, int Index, int Count) State()
    {
        var d = PhoneRefs.Dialogue;
        if (d == null) return (false, false, false, -1, -1);
        try
        {
            bool open = d.gameObject.activeInHierarchy && d.enableDialogue;
            int count = d.dialogueRun?.dialogue?.Length ?? -1;
            int idx = d.dialogueIndex;
            return (open, d.play, count > 0 && idx == count - 1, idx, count);
        }
        catch { return (false, false, false, -1, -1); }
    }
}
