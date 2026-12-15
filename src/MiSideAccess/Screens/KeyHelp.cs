using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Phone;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Screens;

public static class KeyHelp
{
    private static readonly List<string> First = new();
    private static readonly List<string> Rest = new();

    public static string ReadySentence() => Strings.T("msg.ready_help", Keys.Name(Keys.Help));

    private static long _secondAt = long.MinValue / 2;

    public static void Say(bool second)
    {
        long now = Environment.TickCount64;
        bool third = !second && now - _secondAt <= Keys.DoubleTapMs;
        _secondAt = second ? now : long.MinValue / 2;

        First.Clear();
        Rest.Clear();
        string place = "?";
        bool failed = false;
        try { place = Collect(); }
        catch (Exception ex) { failed = true; ModLog.Warn($"pomoc klawiszy: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        if (First.Count == 0) Line(First, failed ? "help.outside" : "help.wait");
        Line(First, "help.more", Keys.Help);

        var say = First;
        if (third || (second && Rest.Count == 0)) { Rest.Clear(); Everywhere(); say = Rest; }
        else if (second)
        {
            Rest.Insert(0, Strings.T("help.all.silence"));
            Line(Rest, "help.more_all", Keys.Help);
            say = Rest;
        }
        ModLog.Line("KEY-HELP", $"{place}{(say == First ? string.Empty : second ? ", pozostałe" : ", wszędzie")}");
        Speech.SayVerbatim(string.Join(" ", say), "help");
    }

    private static void Line(List<string> to, string key, params KeyCode[] keys)
    {
        if (keys.Contains(KeyCode.None)) return;
        Text(to, Strings.T(key, keys.Select(k => (object)Keys.Name(k)).ToArray()));
    }

    private static void Text(List<string> to, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = WalkNav.Capital(text.Trim());
        to.Add(text[^1] is '.' or '!' or '?' ? text : text + ".");
    }

    private static string Collect()
    {
        var mode = GameplayGate.Mode;
        if (mode == GameplayMode.Name)
        {
            Line(First, "name.prompt");
            Text(First, Strings.T("name.rules", NameEntry.MaxCount));
            return "imię";
        }
        if (mode == GameplayMode.Phone) return Phone();
        if (GameplayGate.IsWalkFamily(mode)) return Walk(mode);
        return Menu();
    }

    private static string Phone()
    {
        string s = PhoneState.Screen;
        Line(Rest, "help.phone.info", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4);
        Line(Rest, "help.phone.info2", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4);
        if (s == "dialogue") { Line(First, "msg.dialogue_hint"); return "telefon, rozmowa"; }
        if (!PhoneState.HasList(s)) return "telefon, " + s;

        string intro = MiSideAccess.Phone.Games.PhoneGames.Intro(s);
        if (intro != null) Text(First, intro);
        else
        {
            if (s == "game:cooking") Line(First, "help.phone.cut");
            if (s == "game:cartridge") Line(First, "help.phone.rotate");
            if (Settings.PhoneArrowsAsList.Value && s != "game:cooking") Line(First, "help.menu.move");
            else Line(First, "help.phone.move", Keys.ItemNext, Keys.ItemPrev);
            Line(First, "help.phone.use", Keys.Use);
            if (s == "main") Line(First, "help.phone.rooms");
        }
        if (s != "main") Line(First, "help.phone.back", Keys.Back);
        Rest.InsertRange(0, Two("help.phone.group", "help.phone.read"));
        return "telefon, " + s;
    }

    private static List<string> Two(string group, string read)
    {
        var l = new List<string>();
        Line(l, group, Keys.ItemNext, Keys.ItemPrev);
        Line(l, read, Keys.ItemRead, Keys.ItemDescribe);
        return l;
    }

    private static string Walk(GameplayMode mode)
    {
        if (!MinigameHost.Owns) Text(First, KeyHintWatcher.Sentence());

        if (MinigameHost.Owns)
        {
            var m = MinigameHost.Current;
            string how = m.Controls;
            Text(First, string.IsNullOrWhiteSpace(how) ? m.HoldSentence ?? Strings.T("mg.no_controls") : how);
            Line(Rest, "help.mg.info", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4);
            return "minigra " + m.Id;
        }
#if FULL
        if (Story.TutorialWindow.Open)
        {
            Line(First, "help.window.move", Keys.ItemNext, Keys.ItemPrev);
            Line(First, "help.phone.use", Keys.Use);
            Line(First, "help.window.read", Keys.ItemRead, Keys.ItemDescribe);
            return "okno gry";
        }
#endif
        Line(Rest, "help.walk.info", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4);

        if (SequenceOrAutopilot(mode, out string place)) return place;

        if (Story.ChoiceReader.Open)
        {
            Line(First, "help.choice.move", Keys.ItemNext, Keys.ItemPrev);
            Line(First, "help.choice.use", Keys.Use);
            Line(First, "help.choice.read", Keys.ItemRead, Keys.ItemDescribe);
            Text(First, Story.ChoiceReader.GameKeys());
            return "wybór odpowiedzi";
        }
#if FULL
        if (Scenes.Location6.Location6Keypad.Owns) { Text(First, Scenes.Location6.Location6Keypad.HelpText()); return "klawiatura zamka"; }
#endif
        if (mode == GameplayMode.Hold)
        {
            if (GameplayGate.HoldSentence != null) Text(First, GameplayGate.HoldSentence);
            else Text(First, Strings.T("help.hold", Strings.T(GameplayGate.Reason)));
            if (GameplayGate.LookOnly) Line(First, "help.walk.turn", Keys.TurnLeft, Keys.TurnRight, Keys.TurnBack);
            Line(First, "help.walk.browse", Keys.ItemNext, Keys.ItemPrev);
            Line(First, "help.walk.read", Keys.ItemRead, Keys.ItemDescribe);
            return "trzymanie";
        }
        return FreeWalk();
    }

    private static bool SequenceOrAutopilot(GameplayMode mode, out string place)
    {
        place = null;
        bool? on = null;
        bool asked = First.Count > 0;
        if (A11y.RealTime.SequenceHost.Owns)
        {
            place = "sekwencja";
            if (A11y.RealTime.AutoGuide.Available) on = A11y.RealTime.AutoGuide.Active;
            if (on != true) Line(First, "help.walk.game");
            Line(First, "help.sounds", Keys.Info1);
        }
#if FULL
        else if (A11y.RealTime.EscapeGuide.Available) { place = "ucieczka"; on = A11y.RealTime.EscapeGuide.On; }
        else if (A11y.RealTime.GazeGuide.Available)
        {
            place = "pościg";
            on = A11y.RealTime.GazeGuide.On;
            if (A11y.RealTime.GazeGuide.FlashHolding) { Line(First, "help.walk.use", Keys.Use); asked = true; }
        }
#endif
        else if (mode == GameplayMode.Tetris)
        {
            place = "konsola w ręku";
#if FULL
            if (TetrisAuto.Attached) on = TetrisAuto.Playing;
#endif
            if (on != true) Line(First, "help.tetris.arrows");
            Line(First, "help.tetris");
        }
        else if (A11y.RealTime.HerdGuide.Available) { place = "zaganianie"; on = A11y.RealTime.HerdGuide.Active; }
        if (place == null) return false;

        if (on == true)
        {
            if (!asked) First.Insert(0, Strings.T("help.auto.on"));
            Line(First, "help.auto.stop", Keys.ItemRead);
        }
        else if (on == false)
        {
            if (First.Count == 0) Line(First, "help.walk.game");
            Line(First, "help.auto.start", Keys.ItemRead);
        }
        return true;
    }

    private static string FreeWalk()
    {
        bool march = Locomotion.Active;
#if FULL
        march |= Scenes.Location8.Location8Corridor.Active;
#endif
        if (march) Line(First, "help.march.stop", Keys.ItemRead);

        bool target = WalkNav.Selected != null;
        if (!target) Line(First, "help.walk.browse", Keys.ItemNext, Keys.ItemPrev);
        if (!march) Line(First, "help.walk.go", Keys.ItemRead);
        Line(First, "help.walk.use", Keys.Use);
        if (target) Line(First, "help.walk.browse", Keys.ItemNext, Keys.ItemPrev);
        Line(First, "help.walk.info", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4);

        Rest.Clear();
        Line(Rest, "help.walk.pass", Keys.Use);
        Line(Rest, "help.walk.remote", Keys.RemoteUse);
        Rest.AddRange(Two("help.walk.group", "help.walk.read"));
        Line(Rest, "help.walk.turn", Keys.TurnLeft, Keys.TurnRight, Keys.TurnBack);
        Line(Rest, "help.walk.around", Keys.TurnBack);
        Line(Rest, "help.walk.face", Keys.ItemDescribe);
        Line(Rest, "help.walk.where", Keys.Where);
        if (CanCrouch()) Line(Rest, "help.walk.crouch", Keys.Crouch);
        Line(Rest, "help.walk.teleport", Keys.ItemRead);
        Line(Rest, "help.walk.info2", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4);
        Line(Rest, "help.walk.game");
        return target ? "chodzenie, cel zaznaczony" : "chodzenie";
    }

    private static bool CanCrouch()
    {
        try { return WorldRefs.PlayerMove?.canSit ?? false; } catch { return false; }
    }

    private static string Menu()
    {
        string id = ScreenTracker.CurrentId;
        if (id == "language") { Line(First, "lang.hint"); return id; }
        if (id == "logo") { Line(First, "msg.busy_logo"); return id; }
        if (id == "menu-intro") { Line(First, "screen.menu_intro"); return id; }
        if (id == "gameplay" && !SceneKind.IsCovered) { Line(First, "help.outside"); return "poza zasięgiem"; }
        if (!ScreenTracker.IsMenuLike(id)) return id;

        bool value = false, slider = false, back = false;
        try
        {
            var ctx = MenuModel.Build(id);
            back = ctx?.Back != null;
            var cur = ctx?.Bmm?.caseChangeNow;
            var opt = cur == null ? null : cur.GetComponent<Il2Cpp.MenuCaseOption>();
            slider = opt != null && opt.slider != null;
#if FULL
            value = slider || ItemReader.Switch(cur) != null;
#else
            value = slider;
#endif
        }
        catch { }
        if (value) Line(First, "help.menu.value");
        Line(First, "help.menu.move");
        Line(First, "help.menu.use");
        if (back) Line(First, "help.menu.back", Keys.Back);
        else if (ScreenTracker.IsPause(id)) Line(First, "help.menu.resume");
        if (slider) Line(Rest, "help.menu.step");
        if (slider) Line(Rest, "help.menu.default", Keys.ResetDefault);
        Line(Rest, "help.menu.info", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4);
        return id;
    }

    private static void Everywhere()
    {
        Line(Rest, "help.all.silence");
        Line(Rest, "help.all.history", Keys.HistoryBack, Keys.HistoryForward);
        Line(Rest, "help.all.toggle", Keys.ToggleSpeech);
        Line(Rest, "help.all.volume", Keys.SoundDown, Keys.SoundUp);
        Line(Rest, "help.all.diag", Keys.Dump, Keys.SelfTestKey);
        string changed = string.Join(", ", Settings.ChangedKeys().Select(c => Strings.T("help.all.changed_pair", Keys.Name(c.Was), Keys.Name(c.Now))));
        if (changed.Length > 0) Text(Rest, Strings.T("help.all.changed", changed));
        Line(Rest, "help.all.settings");
    }
}
