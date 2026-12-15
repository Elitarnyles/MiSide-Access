using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MiSideAccess.Phone;

public static class NameEntry
{
    private static bool _announced;
    private static string _lastText;
    private static bool _enterPressed;
    private static int _enterFrame;

    private static readonly Dictionary<char, char> PolishToLatin = new()
    {
        ['ą'] = 'a', ['ć'] = 'c', ['ę'] = 'e', ['ł'] = 'l', ['ń'] = 'n', ['ó'] = 'o', ['ś'] = 's', ['ź'] = 'z', ['ż'] = 'z',
        ['Ą'] = 'A', ['Ć'] = 'C', ['Ę'] = 'E', ['Ł'] = 'L', ['Ń'] = 'N', ['Ó'] = 'O', ['Ś'] = 'S', ['Ź'] = 'Z', ['Ż'] = 'Z',
    };

    public static void Reset()
    {
        _announced = false;
        _lastText = null;
        _enterPressed = false;
        _altGrPending = '\0';
    }

    public static bool KeyboardVisible
    {
        get
        {
            var k = PhoneRefs.Keyboard;
            try { return k != null && k.gameObject.activeInHierarchy; } catch { return false; }
        }
    }

    public static bool Active => GameplayGate.Mode == GameplayMode.Name;

    public static string CurrentText
    {
        get
        {
            try { return PhoneRefs.Keyboard?.inpField?.text ?? string.Empty; } catch { return string.Empty; }
        }
    }

    public static int MaxCount
    {
        get { try { return PhoneRefs.Keyboard?.maxCount ?? 16; } catch { return 16; } }
    }

    public static void Tick()
    {
        if (!Active)
        {
            if (_announced && !KeyboardVisible) FinishIfConfirmed();
            return;
        }

        var kb = PhoneRefs.Keyboard;
        if (kb == null) return;

        if (!_announced)
        {
            _announced = true;
            _lastText = CurrentText;
            ModLog.TypingName = _lastText;
            PhoneEvents.Say(Strings.T("name.prompt"), "name", interrupt: false);
            History.Add(Strings.T("name.prompt"));
            ModLog.Line("NAME", "okno imienia otwarte");
#if FULL
            if (_lastText.Length > 0) PhoneEvents.Say(Strings.T("name.prefilled", _lastText), "name", interrupt: false);
#endif
        }

        Unfocus(kb);
        ReadInput();
        WatchText();
#if FULL
        CheckNoChange();
#endif
    }

    private static char Shown(char c) => Config.Settings.AnyDevRun ? c : '*';

    private static void FinishIfConfirmed()
    {
        if (!_enterPressed) return;
        _enterPressed = false;
        string name = null;
        try { name = GlobalGame.namePlayer; } catch { }
        if (string.IsNullOrEmpty(name)) name = _lastText;
        ModLog.PlayerName = string.IsNullOrEmpty(name) ? ModLog.PlayerName : name;
        string text = Strings.T("name.confirmed", name);
        Speech.Say(text, interrupt: true, context: "name");
        History.Add(text);
        ModLog.Line("NAME", Config.Settings.AnyDevRun ? "zatwierdzone: " + name : $"zatwierdzone, znaków: {name?.Length ?? 0}");
    }

    private static void Unfocus(InputKeyboard_Main kb)
    {
        try
        {
            var field = kb.inpField;
            if (field == null || !field.isFocused) return;
            var es = EventSystem.current;
            es?.SetSelectedGameObject(null);
            field.DeactivateInputField();
            ModLog.Line("NAME", "pole imienia miało fokus; mod go zdjął, żeby litery nie szły podwójnie");
        }
        catch { }
    }

    private static readonly KeyCode[] NoTextKeys =
    {
        KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
        KeyCode.PageUp, KeyCode.PageDown, KeyCode.Delete, KeyCode.Insert,
    };

    private static readonly Dictionary<KeyCode, char> AltGrLetters = new()
    {
        [KeyCode.A] = 'a', [KeyCode.C] = 'c', [KeyCode.E] = 'e', [KeyCode.L] = 'l', [KeyCode.N] = 'n',
        [KeyCode.O] = 'o', [KeyCode.S] = 's', [KeyCode.Z] = 'z', [KeyCode.X] = 'z',
    };

    private static char _altGrPending;
    private static int _altGrFrame = -1;

    private const int AltGrWaitFrames = 2;

    private static void ReadInput()
    {
        if (Keys.Held(KeyCode.LeftAlt)) return;

        if (Keys.Pressed(Keys.ItemRead)) { SayValue(); return; }
        if (Keys.Pressed(Keys.ItemDescribe)) { Speech.SayVerbatim(Strings.T("name.rules", MaxCount), "name"); return; }

        string typed = Keys.Typed;

        if (Keys.Pressed(Keys.HistoryBack) || Keys.Pressed(Keys.HistoryForward))
            typed = new string(typed.Where(ch => char.IsLetter(ch) || ch == '\b' || ch == '\r' || ch == '\n').ToArray());

        bool altGr = Keys.Held(KeyCode.RightAlt) || Keys.Held(KeyCode.AltGr);
        if (_altGrPending != '\0')
        {
            if (typed.Length > 0)
            {
                ModLog.Line("NAME", "znak z AltGr przyszedł przez inputString; zapas z kodu klawisza niepotrzebny");
                _altGrPending = '\0';
            }
            else if (Time.frameCount - _altGrFrame >= AltGrWaitFrames)
            {
                char c = _altGrPending;
                _altGrPending = '\0';
                ModLog.Line("NAME", $"AltGr z literą bez znaku w inputString; mod wpisuje {Shown(c)} z kodu klawisza");
                TypeChar(c, fromKey: true);
            }
        }
        if (typed.Length == 0 && altGr)
        {
            foreach (var pair in AltGrLetters)
            {
                if (!Keys.Pressed(pair.Key)) continue;
                _altGrPending = Keys.ShiftHeld ? char.ToUpperInvariant(pair.Value) : pair.Value;
                _altGrFrame = Time.frameCount;
                break;
            }
        }

        if (typed.Length == 0)
        {
            foreach (var k in NoTextKeys)
            {
                if (!Keys.Pressed(k)) continue;
                Speech.Say(Strings.T("name.only_letters"), context: "name");
                return;
            }
            return;
        }

        foreach (char raw in typed)
        {
#if FULL
            if (raw == '\b') { if (CurrentText.Length == 0) Speech.Say(Strings.T("name.empty"), context: "name"); else _expectChange = Time.frameCount + 4; continue; }
            if (raw == '\n' || raw == '\r')
            {
                ModLog.Line("NAME", "Enter z klawiatury");
                Enter();
                continue;
            }
            _expectChange = Time.frameCount + 4;
            _expectChar = raw;
            continue;
#else
            if (raw == '\b') { Remove(); continue; }
            if (raw == '\n' || raw == '\r')
            {
                ModLog.Line("NAME", "Enter z klawiatury");
                Enter();
                continue;
            }
            TypeChar(raw, fromKey: true);
#endif
        }
    }

#if FULL
    private static int _expectChange = -1;
    private static char _expectChar;

    private static void CheckNoChange()
    {
        if (_expectChange < 0 || Time.frameCount < _expectChange) return;
        _expectChange = -1;
        char c = _expectChar;
        _expectChar = '\0';
        if (c == '\0') return;
        if (PolishToLatin.TryGetValue(c, out char latin))
        {
            var kb = PhoneRefs.Keyboard;
            try { kb?.AddKey(latin.ToString()); ModLog.Call($"InputKeyboard_Main.AddKey {Shown(latin)} (za {Shown(c)})"); } catch (Exception ex) { ModLog.Call("InputKeyboard_Main.AddKey", ex); }
            _pendingNote = Strings.T("name.mapped", c, latin);
            return;
        }
        if (CurrentText.Length >= MaxCount) { Speech.Say(Strings.T("name.full"), context: "name"); return; }
        if (char.IsWhiteSpace(c)) Speech.Say(Strings.T("name.only_letters"), context: "name");
        else Speech.Say(Strings.T("name.not_letter"), context: "name");
    }
#endif

    public static void TypeChar(char raw, bool fromKey = false)
    {
        var kb = PhoneRefs.Keyboard;
        if (kb == null) return;
        PhoneActions.ResetAfk();

        char c = raw;
        string mappedNote = null;
        if (PolishToLatin.TryGetValue(raw, out char latin))
        {
            c = latin;
            mappedNote = Strings.T("name.mapped", raw, latin);
        }

        if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z'))
        {
            if (char.IsWhiteSpace(c)) Speech.Say(Strings.T("name.only_letters"), context: "name");
            else if (!char.IsControl(c)) Speech.Say(Strings.T("name.not_letter"), context: "name");
            return;
        }

        if (CurrentText.Length >= MaxCount)
        {
            Speech.Say(Strings.T("name.full"), context: "name");
            return;
        }

        bool wantUpper = char.IsUpper(c);
        try
        {
            if (kb.upper != wantUpper)
            {
                kb.ButtonUpper();
                ModLog.Call("InputKeyboard_Main.ButtonUpper");
            }
        }
        catch (Exception ex) { ModLog.Call("InputKeyboard_Main.ButtonUpper", ex); }

        var key = FindKey(kb, c);
        if (key == null)
        {
            ModLog.Warn($"Klawisz ekranowy dla litery {Shown(c)} nie znaleziony; mod dopisuje ją przez AddKey.");
            try { kb.AddKey(c.ToString()); ModLog.Call($"InputKeyboard_Main.AddKey {Shown(c)}"); }
            catch (Exception ex) { ModLog.Call($"InputKeyboard_Main.AddKey {Shown(c)}", ex); }
        }
        else
        {
            try { key.Click(); ModLog.Call($"InputKeyboard_Key.Click {Shown(c)}"); }
            catch (Exception ex) { ModLog.Call($"InputKeyboard_Key.Click {Shown(c)}", ex); }
        }

        _pendingNote = mappedNote;
    }

    private static string _pendingNote;

    private static InputKeyboard_Key FindKey(InputKeyboard_Main kb, char c)
    {
        try
        {
            var keys = kb.keys;
            for (int i = 0; i < keys.Length; i++)
            {
                var go = keys[i];
                if (go == null) continue;
                var k = go.GetComponent<InputKeyboard_Key>();
                string t = k?.text?.text;
                if (!string.IsNullOrEmpty(t) && t.Trim().Equals(c.ToString(), StringComparison.OrdinalIgnoreCase)) return k;
            }
        }
        catch { }
        return null;
    }

    public static void Remove()
    {
        var kb = PhoneRefs.Keyboard;
        if (kb == null) return;
        PhoneActions.ResetAfk();
        if (CurrentText.Length == 0) { Speech.Say(Strings.T("name.empty"), context: "name"); return; }
        try { kb.RemoveKey(); ModLog.Call("InputKeyboard_Main.RemoveKey"); }
        catch (Exception ex) { ModLog.Call("InputKeyboard_Main.RemoveKey", ex); }
    }

    public static void Enter()
    {
        var kb = PhoneRefs.Keyboard;
        if (kb == null) return;
        PhoneActions.ResetAfk();
        string before = CurrentText;
        _enterPressed = true;
        _enterFrame = Time.frameCount;
        try { kb.ButtonEnter(); ModLog.Call($"InputKeyboard_Main.ButtonEnter (znaków {before?.Length ?? 0})"); }
        catch (Exception ex) { ModLog.Call("InputKeyboard_Main.ButtonEnter", ex); }
        if (before.Length < 3) _enterPressed = false;
    }

    private static void SayValue()
    {
        string t = CurrentText;
        Speech.SayVerbatim(t.Length == 0 ? Strings.T("name.empty") : Strings.T("name.value", Spell(t)), "name");
    }

    private static string Spell(string t)
    {
        if (string.IsNullOrEmpty(t)) return t;
        var letters = t.Select(ch => char.IsUpper(ch) ? Strings.T("name.spell_upper", ch) : ch.ToString());
        return t + ". " + string.Join(", ", letters);
    }

    private static void WatchText()
    {
        string now = CurrentText;
        if (_lastText == null) { _lastText = now; return; }
        if (now == _lastText) return;

        string before = _lastText;
        _lastText = now;
        PhoneEvents.NoteReaction();
#if FULL
        _expectChange = -1;
        _expectChar = '\0';
#endif

        string text;
        if (now.Length == before.Length + 1 && now.StartsWith(before, StringComparison.Ordinal))
        {
            char c = now[^1];
            text = char.IsUpper(c) ? Strings.T("name.upper", c) : c.ToString();
            if (_pendingNote != null) text = _pendingNote;
        }
        else if (now.Length == before.Length - 1 && before.StartsWith(now, StringComparison.Ordinal))
        {
            text = Strings.T("name.removed", before[^1]);
        }
        else if (now.Length > before.Length && now.StartsWith(before, StringComparison.Ordinal) && now.Length >= 3 && before.Length < 3)
        {
            text = Strings.T("name.padded", now);
        }
        else
        {
            text = Strings.T("name.value", now);
        }
        _pendingNote = null;
        ModLog.TypingName = now;
        ModLog.Line("NAME", Config.Settings.AnyDevRun ? $"\"{before}\" -> \"{now}\"" : $"znaków {before?.Length ?? 0} -> {now?.Length ?? 0}");
        Speech.Say(text, interrupt: true, context: "name", allowRepeat: true);
    }
}
