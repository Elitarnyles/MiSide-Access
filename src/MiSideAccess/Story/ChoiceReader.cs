using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.UI;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Story;

public static class ChoiceReader
{
    private sealed class Option
    {
        public int Index;
        public DialogueChange_Button Btn;
        public string Text;
        public bool Arrow;
        public bool Exit;
        public int Key;
    }

    private static DialogueChanger _dc;
    private static readonly List<Option> Opts = new();
    private static readonly Dictionary<int, string> TextsAtOpen = new();
    private static readonly Dictionary<int, bool> UsedAtOpen = new();
    private static int _selIndex = -1;
    private static float _scanAt = float.NegativeInfinity;
    private static float _refreshAt = float.NegativeInfinity;
    private static float _escapeAt = float.NegativeInfinity;
    private static bool _enterChosen;
    private static bool _mouseSaid;
    private static bool _hintSaid;

    public static int Opens { get; private set; }

    public static int EnterChoices { get; private set; }

    public static void Reset()
    {
        _dc = null;
        Opts.Clear();
        TextsAtOpen.Clear();
        UsedAtOpen.Clear();
        _selIndex = -1;
        _scanAt = _refreshAt = _escapeAt = float.NegativeInfinity;
        _enterChosen = false;
        _mouseSaid = false;
        Opens = 0;
        EnterChoices = 0;
    }

    private static float Now => Time.realtimeSinceStartup;

    private static bool IsOpen(DialogueChanger dc)
    {
#if FULL
        try { return dc != null && WorldRefs.Alive(dc) && dc.gameObject.activeInHierarchy && dc.play && dc.timeClose <= 0f; }
        catch { return false; }
#else
        try { return dc != null && WorldRefs.Alive(dc) && dc.gameObject.activeInHierarchy && dc.timeClose <= 0f; }
        catch { return false; }
#endif
    }

    public static bool Open
    {
        get
        {
            if (_dc != null && IsOpen(_dc)) return true;
            try
            {
                var gc = WorldRefs.GameController;
                return gc != null && IsOpen(gc.dialogueChanger);
            }
            catch { return false; }
        }
    }

    public static int Count => Opts.Count;

    public static IReadOnlyList<string> Texts => Opts.Select(o => o.Text).ToList();

    public static IReadOnlyList<int> Indexes => Opts.Select(o => o.Index).ToList();

    public static IReadOnlyList<int> KeyNumbers => Opts.Select(o => o.Key).ToList();

    public static IReadOnlyList<bool> EndsTalk => Opts.Select(o => o.Arrow || o.Exit).ToList();

    public static IReadOnlyList<bool> Arrows => Opts.Select(o => o.Arrow).ToList();
    public static IReadOnlyList<bool> Exits => Opts.Select(o => o.Exit).ToList();

    public static int SelectedPosition => Opts.FindIndex(o => o.Index == _selIndex);

    internal static void NoteTestEscape() => _escapeAt = Now;

    internal static DialogueChanger Current => _dc;

    public static void Tick()
    {
        if (!SceneProfiles.CurrentHasWalking) { if (_dc != null) Forget("scena"); return; }
        float now = Now;
        if (Keys.PressedReal(KeyCode.Escape)) _escapeAt = now;
        CheckHintHeard();

        if (_dc != null)
        {
            if (!IsOpen(_dc)) { OnClosed(); return; }
            if (now - _refreshAt >= 0.1f) Refresh();
            if (_announcePending && Opts.Count > 0)
            {
                ModLog.Line("CHOICE", $"odpowiedzi pojawiły się po otwarciu: {Opts.Count}, od góry: " + string.Join("; ", Opts.Select(o => $"[{o.Index}] {o.Text}{(o.Key > 0 ? " (klawisz " + o.Key + ")" : "")}")));
                Announce();
            }
            CheckDigits();
            CheckMouse();
            return;
        }

        DialogueChanger found = null;
        try
        {
            var gc = WorldRefs.GameController;
            var d = gc?.dialogueChanger;
            if (IsOpen(d)) found = d;
        }
        catch { }
        if (found == null && now - _scanAt >= 0.2f)
        {
            _scanAt = now;
            try
            {
                int handle = SceneKind.ActiveHandle;
                foreach (var d in UnityEngine.Object.FindObjectsOfType<DialogueChanger>())
                {
                    if (d == null) continue;
                    try { if (d.gameObject.scene.handle != handle) continue; } catch { continue; }
                    if (IsOpen(d)) { found = d; break; }
                }
            }
            catch { }
        }
        if (found != null) OnOpened(found);
    }

    private static void Forget(string why)
    {
        ModLog.Line("CHOICE", "okno porzucone: " + why);
        _dc = null;
        Opts.Clear();
    }

    private static void Refresh()
    {
        _refreshAt = Now;
        Opts.Clear();
        if (_dc == null) return;
        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<DialogueChangerCase> cases;
        try { cases = _dc.buttons; } catch { return; }
        if (cases == null) return;
        string loc = null;
        try { loc = WorldRefs.World?.nameLocation; } catch { }
        string file = "LocationDialogue " + loc;
#if FULL
        try { string fq = _dc.fileQuest; if (!string.IsNullOrWhiteSpace(fq)) file = fq; } catch { }
#endif
        for (int i = 0; i < cases.Length; i++)
        {
            DialogueChangerCase c;
            try { c = cases[i]; } catch { continue; }
            if (c == null) continue;
            try
            {
                var go = c.button;
                if (go == null || !WorldRefs.Alive(go) || !go.activeInHierarchy) continue;
                if (c.oneTimeUse) continue;
                var btn = go.GetComponent<DialogueChange_Button>();
                if (btn == null || btn.destroyMe || btn.hide) continue;
                string text = null;
                try { text = UiText.Collapse(btn.txt?.text ?? string.Empty); } catch { }
                if (string.IsNullOrWhiteSpace(text) || UiText.IsPrefabPlaceholder(text))
                {
                    try { text = UiText.Collapse(GameText.Line(file, c.stringFile - 1) ?? string.Empty); } catch { }
                }
                text = Clean(text);
                if (string.IsNullOrEmpty(text)) continue;
                int index;
                try { index = btn.indexButton; } catch { index = i; }
                bool arrow = false;
                try { arrow = c.iconButton != null; } catch { }
                try { if (c.exitButton) arrow = false; } catch { }
                int key = 0;
#if FULL
                try
                {
                    string k = UiText.Collapse(btn.txtKey?.text ?? string.Empty);
                    var digits = new string(k.Where(char.IsDigit).ToArray());
                    if (digits.Length > 0 && btn.txtKey.gameObject.activeInHierarchy) int.TryParse(digits, out key);
                }
                catch { key = 0; }
#endif
                Opts.Add(new Option { Index = index, Btn = btn, Text = text, Arrow = arrow, Exit = c.exitButton, Key = key });
            }
            catch { }
        }
        if (Opts.Count > 0 && Opts.All(o => o.Key > 0)) Opts.Sort((a, b) => a.Key.CompareTo(b.Key));
        else Opts.Sort((a, b) => b.Index.CompareTo(a.Index));
        if (Opts.Count > 0 && !Opts.Any(o => o.Index == _selIndex)) _selIndex = Opts[0].Index;
    }

    private static string Clean(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        int c = s.IndexOf(" //", StringComparison.Ordinal);
        if (c > 0) s = s.Substring(0, c);
        s = DialogueReader.Clean(s).Trim();
        return UiText.NormalizeCase(s);
    }

    private static Option Selected => Opts.FirstOrDefault(o => o.Index == _selIndex) ?? Opts.FirstOrDefault();

    private static string Arrow(Option o) => o.Arrow ? Strings.T("choice.arrow") : string.Empty;

    private static string WithArrow(Option o)
    {
        string t = (o.Text ?? string.Empty).Trim();
        if (!o.Arrow) return t;
        if (t.EndsWith(".", StringComparison.Ordinal) && !t.EndsWith("..", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 1);
        return t + Arrow(o);
    }

    private static string ItemText(Option o)
    {
        int pos = Opts.IndexOf(o);
        return Strings.T("choice.item", Spoken(o), pos + 1, Opts.Count);
    }

    private static string Spoken(Option o)
    {
        string s = Keyed(o, WithArrow(o).Trim());
        char last = s.Length > 0 ? s[s.Length - 1] : ' ';
        return last == '?' || last == '!' || last == '.' ? s : s + ",";
    }

    private static string Sentence(Option o) => EndMark(Keyed(o, WithArrow(o)));

    private static string Keyed(Option o, string s) => o.Key > 0 ? Strings.T("choice.keyed", o.Key, s.Trim()) : s;

    private static string EndMark(string s)
    {
        s = (s ?? string.Empty).Trim();
        char last = s.Length > 0 ? s[s.Length - 1] : ' ';
        return last == '?' || last == '!' || last == '.' ? s : s + ".";
    }

    private static void OnOpened(DialogueChanger dc)
    {
        _dc = dc;
        Opens++;
        _enterChosen = false;
        _mouseSaid = false;
        _selIndex = -1;
        Refresh();
        TextsAtOpen.Clear();
        UsedAtOpen.Clear();
        try
        {
            var cases = dc.buttons;
            for (int i = 0; cases != null && i < cases.Length; i++)
            {
                try { UsedAtOpen[i] = cases[i].oneTimeUse; } catch { }
            }
        }
        catch { }
        foreach (var o in Opts) TextsAtOpen[o.Index] = o.Text;

        string path = string.Empty;
        try { path = Settings.DevWalkRun.Value ? " | " + UiText.PathOf(dc.gameObject) : string.Empty; } catch { }
        ModLog.Line("CHOICE", $"otwarcie {Opens}: {Opts.Count} odpowiedzi, od góry: "
            + string.Join("; ", Opts.Select(o => $"[{o.Index}] {o.Text}{(o.Arrow ? " (strzałka)" : "")}{(o.Exit ? " (wyjście)" : "")}{(o.Key > 0 ? " (klawisz " + o.Key + ")" : "")}")) + path);

        GameplayGate.MarkHoldAnnounced();
        _announcePending = Opts.Count == 0;
        if (Opts.Count == 0) return;
        Announce();
    }

    private static bool _announcePending;

    private static void Announce()
    {
        _announcePending = false;
        foreach (var o in Opts) TextsAtOpen[o.Index] = o.Text;
        var first = Opts[0];
        _selIndex = first.Index;
        Highlight(null, first);
        string text = Strings.T("choice.open", Strings.Count(Opts.Count, "choice.forms"), Opts.Count, Sentence(first));
        Speech.Say(text, interrupt: false, context: "choice", allowRepeat: true, valid: () => Open);
        if (!_hintSaid && Settings.SpeakHints.Value)
        {
            string hint = HintText();
            _hintText = hint;
            Speech.Track(hint);
            _hintQueuedAt = Speech.Clock;
            _hintPending = true;
            Speech.Say(hint, interrupt: false, context: "choice", allowRepeat: true, valid: () => Open);
        }
        CursorPark.Park();
    }

    public static string GameKeys()
    {
#if FULL
        string esc = EscapeSentence(), digits = Opts.Any(o => o.Key > 0) ? Strings.T("choice.digits") : null;
        return esc == null ? digits : digits == null ? esc : esc + " " + digits;
#else
        return Strings.T("help.choice.escape");
#endif
    }

    private static string HintText()
    {
#if FULL
        string game = GameKeys();
        return game == null ? Strings.T("choice.hint_full") : Strings.T("choice.hint_full") + " " + game;
#else
        return Strings.T("choice.hint");
#endif
    }

    private static string EscapeSentence()
    {
        var o = Opts.FirstOrDefault(x => x.Exit) ?? Opts.FirstOrDefault(x => x.Index == 0);
        return o == null ? null : Strings.T("choice.escape", EndMark(o.Text.TrimEnd('.')));
    }

    private static bool _hintPending;
    private static double _hintQueuedAt;
    private static string _hintText;

    private static void CheckHintHeard()
    {
        if (!_hintPending) return;
        if (!Speech.Heard(_hintText ?? Strings.T("choice.hint"), _hintQueuedAt - 0.05)) return;
        _hintPending = false;
        _hintSaid = true;
        ModLog.Line("CHOICE", "podpowiedź klawiszy wyboru wybrzmiała");
    }

    private static void OnClosed()
    {
        var dc = _dc;
        string chosen = null, how = null;
        if (!_enterChosen && !_mouseSaid)
        {
            try
            {
                var cases = dc.buttons;
                for (int i = 0; cases != null && i < cases.Length && chosen == null; i++)
                {
                    var c = cases[i];
                    if (c == null) continue;
                    bool was = UsedAtOpen.TryGetValue(i, out bool u) && u;
                    if (!was && c.oneTimeUse) { chosen = TextAt(c, i); how = "zużycie przycisku"; }
                }
                if (chosen == null && Now - _escapeAt < 2f)
                {
                    int exit = -1;
                    for (int i = 0; cases != null && i < cases.Length; i++)
                        if (cases[i] != null && cases[i].exitButton) { exit = i; break; }
                    int pick = exit >= 0 ? exit : 0;
                    if (cases != null && pick < cases.Length) { chosen = TextAt(cases[pick], pick); how = "Escape"; }
                }
            }
            catch { }
            if (chosen != null)
            {
                string text = Strings.T("choice.chosen", EndMark(chosen));
                ModLog.Line("CHOICE", $"wybrano bez Entera moda ({how}): {chosen}");
                Dialogue3DReader.NotePlayerLine();
                SayEcho(text, interrupt: false);
                History.Add(text);
            }
            else
            {
                ModLog.Line("CHOICE", "zamknięte bez wyboru");
                Speech.Say(Strings.T("choice.closed"), interrupt: false, context: "choice", allowRepeat: true);
            }
        }
        else ModLog.Line("CHOICE", "zamknięte po wyborze");
        _dc = null;
        Opts.Clear();
    }

    private static string TextAt(DialogueChangerCase c, int i)
    {
        int index = i;
        try { var b = c.button?.GetComponent<DialogueChange_Button>(); if (b != null) index = b.indexButton; } catch { }
        if (TextsAtOpen.TryGetValue(index, out var t)) return t;
        try
        {
            var b = c.button?.GetComponent<DialogueChange_Button>();
            string s = Clean(UiText.Collapse(b?.txt?.text ?? string.Empty));
            if (!string.IsNullOrEmpty(s)) return s;
        }
        catch { }
        return Strings.T("walk.something");
    }

    private static void CheckDigits()
    {
        if (_enterChosen || _mouseSaid || !Opts.Any(o => o.Key > 0)) return;
        for (int n = 1; n <= 9; n++)
        {
            if (!Keys.PressedReal(KeyCode.Alpha0 + n) && !Keys.PressedReal(KeyCode.Keypad0 + n)) continue;
            var o = Opts.FirstOrDefault(x => x.Key == n);
            if (o == null) return;
            _enterChosen = true;
            GameRefs.ResetAfk();
            string text = Strings.T("msg.speaker_line", Dialogue3DReader.PlayerLabel(), o.Text);
            ModLog.Line("CHOICE", $"wybór cyfrą gry {n}: [{o.Index}] {o.Text}");
            Dialogue3DReader.NotePlayerLine();
            SayEcho(text, interrupt: true);
            History.Add(text);
            return;
        }
    }

    private static void CheckMouse()
    {
        if (_enterChosen || _mouseSaid) return;
        foreach (var o in Opts)
        {
            bool click = false;
            try { click = o.Btn != null && o.Btn.click; } catch { }
            if (!click) continue;
            _mouseSaid = true;
            string text = Strings.T("choice.chosen", EndMark(o.Text));
            ModLog.Line("CHOICE", "wybrano myszą: " + o.Text);
            Dialogue3DReader.NotePlayerLine();
            SayEcho(text, interrupt: false);
            History.Add(text);
            return;
        }
    }

    private static void Highlight(Option from, Option to)
    {
        try { if (from?.Btn != null && WorldRefs.Alive(from.Btn)) from.Btn.OnPointerExit(null); }
        catch (Exception ex) { ModLog.Verbose("CHOICE", "OnPointerExit: " + ex.Message); }
        try { if (to?.Btn != null && WorldRefs.Alive(to.Btn)) to.Btn.OnPointerEnter(null); }
        catch (Exception ex) { ModLog.Verbose("CHOICE", "OnPointerEnter: " + ex.Message); }
    }

    private static void Say(string text) => Speech.SayVerbatim(text, "choice-nav");

    public static void Move(int dir)
    {
        Refresh();
        if (Opts.Count == 0) { Say(Strings.T("choice.none")); return; }
        var cur = Selected;
        int pos = Opts.IndexOf(cur);
        int next = pos + dir;
        if (next < 0) { Say(Strings.T("choice.first") + " " + ItemText(cur)); return; }
        if (next >= Opts.Count) { Say(Strings.T("choice.last") + " " + ItemText(cur)); return; }
        var to = Opts[next];
        Highlight(cur, to);
        _selIndex = to.Index;
        ModLog.Line("CHOICE", $"zaznaczenie {next + 1} z {Opts.Count}: [{to.Index}] {to.Text}");
        Say(ItemText(to));
    }

    public static void Repeat()
    {
        Refresh();
        var cur = Selected;
        Say(cur == null ? Strings.T("choice.none") : ItemText(cur));
    }

    public static void ReadAll() => Say(AllText());

    public static string AllText()
    {
        Refresh();
        if (Opts.Count == 0) return Strings.T("choice.none");
        var parts = Opts.Select((o, i) => Strings.T("choice.all_item", o.Key > 0 ? o.Key : i + 1, WithArrow(o).Trim()));
        return Strings.T("choice.all", string.Join("; ", parts));
    }

    public static string F1Text()
    {
        Refresh();
        var cur = Selected;
        if (cur == null) return Strings.T("choice.none");
#if FULL
        string f1 = Strings.T("choice.f1_full", Strings.Count(Opts.Count, "choice.forms"), WithArrow(cur).Trim().TrimEnd('.'));
        string esc = EscapeSentence();
        if (esc != null) f1 += " " + esc;
        if (Opts.Any(o => o.Key > 0)) f1 += " " + Strings.T("choice.digits");
        return f1;
#else
        return Strings.T("choice.f1", Strings.Count(Opts.Count, "choice.forms"), WithArrow(cur).Trim().TrimEnd('.'));
#endif
    }

    public static string SelectedText()
    {
        Refresh();
        var cur = Selected;
        return cur == null ? Strings.T("choice.none") : ItemText(cur);
    }

    public static void Choose()
    {
        Refresh();
        var o = Selected;
        if (o == null || _dc == null) { Say(Strings.T("choice.none")); return; }
        int pos = Opts.IndexOf(o) + 1, n = Opts.Count;
        string via = "OnPointerDown";
        try { o.Btn.OnPointerDown(null); }
        catch (Exception ex)
        {
            ModLog.Call("DialogueChange_Button.OnPointerDown", ex);
            via = "ClickButton";
            try { _dc.ClickButton(o.Index); }
            catch (Exception ex2) { ModLog.Call("DialogueChanger.ClickButton", ex2); Say(Strings.T("choice.none")); return; }
        }
        _enterChosen = true;
        EnterChoices++;
        GameRefs.ResetAfk();
        string label = Dialogue3DReader.PlayerLabel();
        string text = Strings.T("msg.speaker_line", label, o.Text);
        ModLog.Line("CHOICE", $"wybór Enterem ({via}): {pos} z {n}: [{o.Index}] {o.Text}");
        Dialogue3DReader.NotePlayerLine();
        SayEcho(text, interrupt: true);
        History.Add(text);
    }

    private static void SayEcho(string text, bool interrupt)
    {
        if (Speech.VoiceModeOn) Speech.Say(text, interrupt: interrupt, context: "choice", allowRepeat: true, valid: Speech.NoReturn, maxReturns: 0, voiceCut: true);
        else Speech.Say(text, interrupt: interrupt, context: "choice", allowRepeat: true);
    }
}
