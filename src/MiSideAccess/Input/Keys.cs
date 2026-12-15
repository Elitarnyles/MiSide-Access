using MelonLoader;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Screens;
using UnityEngine;

namespace MiSideAccess.Input;

public static class Keys
{
    public static KeyCode Help, Info1, Info2, Info3, Info4, Dump, SelfTestKey, HistoryBack, HistoryForward,
        ToggleSpeech, Silence, Back, ResetDefault, ItemPrev, ItemNext, ItemRead, ItemDescribe, Use, Where,
        TurnLeft, TurnRight, TurnBack, Crouch, RemoteUse, SoundDown, SoundUp;

    public const long DoubleTapMs = 500;

    private static KeyCode _lastInfo = KeyCode.None;
    private static long _lastInfoAt = long.MinValue / 2;

    public static void Rebind()
    {
        Help = Settings.ParseKey(Settings.KeyHelp);
        Info1 = Settings.ParseKey(Settings.KeyInfo1);
        Info2 = Settings.ParseKey(Settings.KeyInfo2);
        Info3 = Settings.ParseKey(Settings.KeyInfo3);
        Info4 = Settings.ParseKey(Settings.KeyInfo4);
        Dump = Settings.ParseKey(Settings.KeyDump);
        SelfTestKey = Settings.ParseKey(Settings.KeySelfTest);
        HistoryBack = Settings.ParseKey(Settings.KeyHistoryBack);
        HistoryForward = Settings.ParseKey(Settings.KeyHistoryForward);
        ToggleSpeech = Settings.ParseKey(Settings.KeyToggleSpeech);
        Silence = Settings.ParseKey(Settings.KeySilence);
        Back = Settings.ParseKey(Settings.KeyBack);
        ResetDefault = Settings.ParseKey(Settings.KeyResetDefault);
        ItemPrev = Settings.ParseKey(Settings.KeyItemPrev);
        ItemNext = Settings.ParseKey(Settings.KeyItemNext);
        ItemRead = Settings.ParseKey(Settings.KeyItemRead);
        ItemDescribe = Settings.ParseKey(Settings.KeyItemDescribe);
        Use = Settings.ParseKey(Settings.KeyUse);
        Where = Settings.ParseKey(Settings.KeyWhere);
        TurnLeft = Settings.ParseKey(Settings.KeyTurnLeft);
        TurnRight = Settings.ParseKey(Settings.KeyTurnRight);
        TurnBack = Settings.ParseKey(Settings.KeyTurnBack);
        Crouch = Settings.ParseKey(Settings.KeyCrouch);
        RemoteUse = Settings.ParseKey(Settings.KeyRemoteUse);
        SoundDown = Settings.ParseKey(Settings.KeySoundDown);
        SoundUp = Settings.ParseKey(Settings.KeySoundUp);
    }

    private static bool SecondTap(KeyCode key)
    {
        long now = Environment.TickCount64;
        bool second = key == _lastInfo && now - _lastInfoAt <= DoubleTapMs;
        if (second) { _lastInfo = KeyCode.None; _lastInfoAt = long.MinValue / 2; }
        else { _lastInfo = key; _lastInfoAt = now; }
        return second;
    }

    public static string Name(KeyCode k)
    {
        string id = k.ToString();
        if (Strings.TryGet("keyname." + id, out string name)) return name;
        if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return id.Substring("Alpha".Length);
        return k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9 ? Strings.T("keyname.keypad", id.Substring("Keypad".Length)) : id;
    }

    private static bool AnyModKeyInGameplay(Gameplay.GameplayMode mode)
    {
        bool common = Pressed(Help) || Pressed(Info1) || Pressed(Info2) || Pressed(Info3) || Pressed(Info4)
            || Pressed(HistoryBack) || Pressed(HistoryForward)
            || Pressed(ItemPrev) || Pressed(ItemNext) || Pressed(ItemRead) || Pressed(ItemDescribe)
            || Pressed(Use) || Pressed(Where);
        if (common) return true;
        if (Gameplay.MinigameHost.Owns && (Pressed(KeyCode.UpArrow) || Pressed(KeyCode.DownArrow) || Pressed(KeyCode.LeftArrow) || Pressed(KeyCode.RightArrow) || Pressed(KeyCode.Backspace)))
            return true;
#if FULL
        if (Scenes.Location6.Location6Keypad.Owns && (Pressed(KeyCode.Backspace) || Enumerable.Range(0, 10).Any(n => Pressed(KeyCode.Alpha0 + n))))
            return true;
#endif
        if (Gameplay.GameplayGate.IsWalkFamily(mode))
            return Pressed(TurnLeft) || Pressed(TurnRight) || Pressed(TurnBack) || Pressed(Crouch) || Pressed(RemoteUse);
        return Pressed(Back) || Pressed(KeyCode.UpArrow) || Pressed(KeyCode.DownArrow);
    }

    public static bool Pressed(KeyCode k)
    {
        if (k == KeyCode.None) return false;
        if (SynthDown.Contains(k)) return true;
        try { return UnityEngine.Input.GetKeyDown(k); }
        catch { return false; }
    }

    public static bool Held(KeyCode k)
    {
        if (k == KeyCode.None) return false;
        if (SynthHeld.Contains(k)) return true;
        try { return UnityEngine.Input.GetKey(k); }
        catch { return false; }
    }

    public static bool ShiftHeld => Held(KeyCode.LeftShift) || Held(KeyCode.RightShift);

    public static KeyCode ShiftKey => KeyCode.LeftShift;

    public static bool LeftAltHeld => Held(KeyCode.LeftAlt);

    public static string Typed
    {
        get
        {
            string real;
            try { real = UnityEngine.Input.inputString ?? string.Empty; } catch { real = string.Empty; }
            return _synthTyped.Length == 0 ? real : real + _synthTyped;
        }
    }

    public static bool GamePressed(KeyCode k) => PressedReal(k) || SynthGame.Contains(k);

    public static void InjectGame(KeyCode k)
    {
        if (!Settings.AnyDevRun) return;
        SynthGameQueue.Enqueue(k);
    }

    private static readonly Queue<KeyCode> SynthGameQueue = new();
    private static readonly HashSet<KeyCode> SynthGame = new();

    public static bool PressedReal(KeyCode k)
    {
        if (k == KeyCode.None) return false;
        try { return UnityEngine.Input.GetKeyDown(k); }
        catch { return false; }
    }

    private readonly record struct Synthetic(KeyCode Key, KeyCode[] HeldWith, string Typed);

    private static readonly Queue<Synthetic> SynthQueue = new();
    private static readonly HashSet<KeyCode> SynthDown = new();
    private static readonly HashSet<KeyCode> SynthHeld = new();
    private static string _synthTyped = string.Empty;

    public static bool SyntheticNow { get; private set; }

    public static int SyntheticPending => SynthQueue.Count;

    public static void Inject(KeyCode key, string typed = null, params KeyCode[] heldWith)
    {
        if (!Settings.AnyDevRun) return;
        SynthQueue.Enqueue(new Synthetic(key, heldWith ?? Array.Empty<KeyCode>(), typed ?? string.Empty));
    }

    public static void BeginFrame()
    {
        SynthDown.Clear();
        SynthHeld.Clear();
        SynthGame.Clear();
        if (SynthGameQueue.Count > 0)
        {
            var g = SynthGameQueue.Dequeue();
            SynthGame.Add(g);
            ModLog.Line("KEY-TEST", $"klawisz gry {g} (tylko obserwacja moda)");
        }
        _synthTyped = string.Empty;
        SyntheticNow = false;
        if (SynthQueue.Count == 0) return;

        var s = SynthQueue.Dequeue();
        SyntheticNow = true;
        if (s.Key != KeyCode.None) { SynthDown.Add(s.Key); SynthHeld.Add(s.Key); }
        foreach (var h in s.HeldWith) SynthHeld.Add(h);
        _synthTyped = s.Typed;
        string typed = s.Typed.Length == 0 ? "" : " znaki=\"" + s.Typed.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\b", "\\b") + "\"";
        string held = s.HeldWith.Length == 0 ? "" : " z " + string.Join("+", s.HeldWith);
        ModLog.Line("KEY-TEST", $"{s.Key}{held}{typed}");
    }

    private static readonly KeyCode[] GameActionKeys =
    {
        KeyCode.E, KeyCode.Space, KeyCode.Q, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Escape, KeyCode.Tab, KeyCode.Backspace,
        KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9,
#if FULL
        KeyCode.Alpha0,
#endif
    };

    private static bool PlayerKeyNow()
    {
        bool any = SyntheticNow;
        if (!any) { try { any = UnityEngine.Input.anyKeyDown; } catch { any = false; } }
        if (!any) return false;
        foreach (var k in new[] { Help, Info1, Info2, Info3, Info4, Dump, SelfTestKey, HistoryBack, HistoryForward, ToggleSpeech, Back, ResetDefault,
                                  ItemPrev, ItemNext, ItemRead, ItemDescribe, Use, Where, TurnLeft, TurnRight, TurnBack, Crouch, RemoteUse, SoundDown, SoundUp })
            if (Pressed(k)) return true;
        foreach (var k in GameActionKeys) if (Pressed(k)) return true;
        if (!Gameplay.GameplayGate.InWalkFamily || Gameplay.MinigameHost.Owns)
            foreach (var k in new[] { KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow })
                if (Pressed(k)) return true;
        if (Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Name && Typed.Length > 0) return true;
        return false;
    }

    public static void Update()
    {
        if (PlayerKeyNow()) Speech.NoteKey();

        if (SceneKind.IsGameplay)
        {
            if (Pressed(KeyCode.LeftControl)) Speech.DropReturns("lewy Ctrl");
            else if (Pressed(KeyCode.RightControl)) Speech.DropReturns("prawy Ctrl");
            else if (Pressed(KeyCode.CapsLock)) Speech.DropReturns("Caps Lock");
        }

        if (Held(KeyCode.LeftAlt) && Pressed(ToggleSpeech))
        {
            bool on = !Settings.Enabled.Value;
            if (!on) Speech.SayNow(Strings.T("msg.speech_off"), "toggle", force: true);
            Settings.Enabled.Value = on;
            MelonPreferences.Save();
            if (on) Speech.SayVerbatim(Strings.T("msg.speech_on"), "toggle");
            ModLog.Info($"Mowa moda {(on ? "włączona" : "wyłączona")}.");
            return;
        }

        if (Pressed(Dump))
        {
            bool saved = Probe.DumpCurrentScreen("klawisz");
            Speech.SayVerbatim(Strings.T(saved ? "msg.dump_written" : "msg.dump_log_only"), "dump");
            return;
        }

        if (Pressed(SelfTestKey))
        {
            string verdict = SelfTest.Run("klawisz");
            Speech.SayVerbatim(verdict, "self-test");
            return;
        }

        if (!Settings.Enabled.Value) return;

        if (Held(KeyCode.LeftAlt) && Pressed(SoundDown)) { A11y.Sound.ModAudio.ChangeVolume(-10); return; }
        if (Held(KeyCode.LeftAlt) && Pressed(SoundUp)) { A11y.Sound.ModAudio.ChangeVolume(10); return; }

        var mode = Gameplay.GameplayGate.Mode;
        if (mode != Gameplay.GameplayMode.None && AnyModKeyInGameplay(mode))
            GameRefs.ResetAfk();

        if (Pressed(HistoryBack))
        {
            if (ShiftHeld) History.First(); else History.Previous();
            return;
        }

        if (Pressed(HistoryForward))
        {
            if (ShiftHeld) History.Last(); else History.Next();
            return;
        }

        bool silence = Pressed(Silence) || Pressed(KeyCode.RightControl);
        if (!SceneKind.IsGameplay && (silence || Pressed(KeyCode.CapsLock)) && Speech.KeyMomentWindow)
        {
            Speech.DropReturns(silence ? "Ctrl (menu)" : "Caps Lock (menu)");
            return;
        }

        if (!SceneKind.IsGameplay && silence)
        {
            Speech.Silence();
            return;
        }

        if (Pressed(Info1)) { Questions.Where(SecondTap(Info1)); return; }
        if (Pressed(Info2)) { Questions.Focused(SecondTap(Info2)); return; }
        if (Pressed(Info3)) { Questions.WholeScreen(SecondTap(Info3)); return; }
        if (Pressed(Info4)) { Questions.GameState(SecondTap(Info4)); return; }
        if (Pressed(Help)) { KeyHelp.Say(SecondTap(Help)); return; }
    }
}
