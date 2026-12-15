using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.Phone.Games;
using UnityEngine;

namespace MiSideAccess.Phone;

public static class PhoneNav
{
    private static List<PhoneItem> _items = new();
    private static int _cursor;
    private static string _screen = string.Empty;
    private static string _key;
    private static string _group;

    private static float _exitArmedAt = float.NegativeInfinity;

    private const float ExitConfirmSeconds = 2f;

    public static IReadOnlyList<PhoneItem> Items => _items;
    public static int Cursor => _cursor;

    public static PhoneItem Current => _cursor >= 0 && _cursor < _items.Count ? _items[_cursor] : null;

    public static void Reset()
    {
        _items = new List<PhoneItem>();
        _cursor = 0;
        _screen = string.Empty;
        _key = null;
        _group = null;
        _exitArmedAt = float.NegativeInfinity;
    }

    public static void OnScreenChanged(string screen)
    {
        _screen = screen;
        _items = PhoneModel.Build(screen);
        _cursor = 0;
        Remember();
        _exitArmedAt = float.NegativeInfinity;
    }

    public static void Refresh()
    {
        string screen = PhoneState.Screen;
        if (screen != _screen) { OnScreenChanged(screen); return; }

        _items = PhoneModel.Build(screen);
        if (_items.Count == 0) { _cursor = 0; return; }

        int i = _key == null ? -1 : _items.FindIndex(x => x.StableKey == _key);
        if (i < 0 && _group != null) i = _items.FindIndex(x => x.Group == _group);
        if (i < 0) i = Math.Clamp(_cursor, 0, _items.Count - 1);
        _cursor = i;
        Remember();
    }

    public static void FocusGroup(string group)
    {
        Refresh();
        int i = _items.FindIndex(x => x.Group == group);
        if (i >= 0) { _cursor = i; Remember(); }
    }

    public static bool FocusKey(string key)
    {
        Refresh();
        int i = _items.FindIndex(x => x.StableKey == key);
        if (i < 0) return false;
        _cursor = i;
        Remember();
        return true;
    }

    private static void Remember()
    {
        var c = Current;
        _key = c?.StableKey;
        _group = c?.Group;
    }

    public static string Signature()
    {
        try
        {
            var items = PhoneModel.Build(PhoneState.Screen);
            return string.Join("|", items.Select(i => i.StableKey + ":" + i.Label + (i.Marked ? "*" : "")));
        }
        catch { return string.Empty; }
    }

    public static string Describe(PhoneItem it, int index, int count, bool withGroup)
    {
        if (it == null) return Strings.T("msg.phone_empty");
        var parts = new List<string>();
        string label = it.Label;
        if (withGroup && !string.IsNullOrEmpty(it.Group)) label = it.Group + ": " + label;
        parts.Add(label);
        if (it.Marked) parts.Add(Strings.T("msg.marked"));
        if (Settings.SpeakPositionInList.Value && count > 0) parts.Add(Strings.T("state.position", index + 1, count));
        return string.Join(", ", parts);
    }

    public static string DescribeCurrent(bool withGroup = false) => Describe(Current, _cursor, _items.Count, withGroup);

    public static string DescribeLong(PhoneItem it)
    {
        if (it == null) return Strings.T("msg.phone_empty");
        var parts = new List<string> { PhoneText.Cap(it.Name) };
        string d = null;
        try { d = it.Detail?.Invoke(); } catch { }
        if (!string.IsNullOrEmpty(d)) parts.Add(d);
        else if (!string.IsNullOrEmpty(it.Short)) parts.Add(it.Short);
        if (it.Marked) parts.Add(Strings.T("msg.marked"));
        var pos = it.Pos ?? PhoneText.ScreenPos(it.Go);
        if (pos != null) parts.Add(Strings.T("detail.where", PhoneText.PositionWords(pos.Value)));
        return string.Join(", ", parts) + ".";
    }

    private static bool Up => Settings.PhoneArrowsAsList.Value && Keys.Pressed(KeyCode.UpArrow);
    private static bool Down => Settings.PhoneArrowsAsList.Value && Keys.Pressed(KeyCode.DownArrow);

    private static bool Sideways => Keys.Pressed(KeyCode.LeftArrow) || Keys.Pressed(KeyCode.RightArrow)
                                 || Keys.Pressed(KeyCode.A) || Keys.Pressed(KeyCode.D);

    private static bool Interact => Keys.Pressed(KeyCode.E) || Keys.Pressed(KeyCode.Space);

    public static readonly HashSet<string> KeyScreens = new();

    private static bool VerticalArrow => Keys.Pressed(KeyCode.UpArrow) || Keys.Pressed(KeyCode.DownArrow);

    private static bool AnyKey()
    {
        return Keys.Pressed(Keys.ItemPrev) || Keys.Pressed(Keys.ItemNext) || Keys.Pressed(Keys.ItemRead)
            || Keys.Pressed(Keys.ItemDescribe) || Keys.Pressed(Keys.Use) || Keys.Pressed(KeyCode.KeypadEnter)
            || Keys.Pressed(Keys.Where) || Keys.Pressed(Keys.Back)
            || VerticalArrow || Sideways || Interact;
    }

    public static void Tick()
    {
        if (GameplayGate.Mode != GameplayMode.Phone) return;
        PhoneActions.TickPending();

        string s = PhoneState.Screen;
        if (s == "name") return;
        if (Keys.Held(KeyCode.LeftAlt) || Keys.Held(KeyCode.LeftControl)) return;
        if (!AnyKey()) return;

        bool onlyGameKeys = !(Keys.Pressed(Keys.ItemPrev) || Keys.Pressed(Keys.ItemNext) || Keys.Pressed(Keys.ItemRead)
            || Keys.Pressed(Keys.ItemDescribe) || Keys.Pressed(Keys.Use) || Keys.Pressed(KeyCode.KeypadEnter)
            || Keys.Pressed(Keys.Where) || Keys.Pressed(Keys.Back) || VerticalArrow);
        if (onlyGameKeys && s == "main" && Sideways && !Interact)
        {
#if FULL
            bool movable = true;
            try { var tm = PhoneRefs.Tama; movable = tm == null || tm.buttonsMove; } catch { }
            if (!movable) { Say(Strings.T("msg.rooms_locked")); return; }
#endif
            return;
        }
        if (onlyGameKeys && s == "dialogue" && Interact) return;

        PhoneActions.ResetAfk();
        KeyScreens.Add(s);

        if (PhoneState.IsGame(s) && PhoneGames.HandleKey(s)) return;

        if (Keys.Pressed(Keys.Where)) { Where(); return; }

        if (!PhoneState.HasList(s))
        {
            string key = s switch
            {
                "dialogue" => "msg.dialogue_busy",
                "day" => "msg.day_busy",
                "zoom" => "msg.zoom",
                _ => "msg.wait",
            };
            Say(Strings.T(key));
            return;
        }

        Refresh();

        bool shift = Keys.ShiftHeld;
        if (Keys.Pressed(Keys.ItemPrev) || Up) { if (shift) Group(-1); else Move(-1); return; }
        if (Keys.Pressed(Keys.ItemNext) || Down) { if (shift) Group(+1); else Move(+1); return; }
        if (Keys.Pressed(Keys.ItemRead)) { SayVerbatim(DescribeCurrent(true)); return; }
        if (Keys.Pressed(Keys.ItemDescribe)) { SayVerbatim(DescribeLong(Current)); return; }
        if (Keys.Pressed(Keys.Use) || Keys.Pressed(KeyCode.KeypadEnter)) { Use(true); return; }
        if (Keys.Pressed(Keys.Back)) { Back(s); return; }

        if (Sideways && s != "main") { Say(Strings.T("msg.rooms_on_main")); return; }
        if (Interact) { Say(Strings.T("msg.enter_presses")); return; }
        if (VerticalArrow) { Say(Strings.T("msg.arrows_list_off")); return; }
    }

    public static void Move(int delta)
    {
        if (_items.Count == 0) { Say(Strings.T("msg.phone_empty")); return; }
        string oldGroup = Current?.Group;
        _cursor = (_cursor + delta + _items.Count) % _items.Count;
        Remember();
        bool withGroup = Current?.Group != oldGroup;
        Say(DescribeCurrent(withGroup), allowRepeat: true);
    }

    public static void Group(int delta)
    {
        if (_items.Count == 0) { Say(Strings.T("msg.phone_empty")); return; }
        var groups = _items.Select(i => i.Group).Distinct().ToList();
        if (groups.Count <= 1)
        {
            _cursor = 0;
            Remember();
            Say(DescribeCurrent(true), allowRepeat: true);
            return;
        }
        int g = groups.IndexOf(Current?.Group);
        g = (g + delta + groups.Count) % groups.Count;
        _cursor = _items.FindIndex(i => i.Group == groups[g]);
        if (_cursor < 0) _cursor = 0;
        Remember();
        Say(DescribeCurrent(true), allowRepeat: true);
    }

    public static void Use(bool fromKey)
    {
        var c = Current;
        if (c == null) { Say(Strings.T("msg.phone_empty")); return; }
        PhoneActions.Activate(c, fromKey);
    }

    public static void Back(string s)
    {
        var tm = PhoneRefs.Tama;
        if (tm == null) return;

        try
        {
            switch (s)
            {
                case "shop:food":
                case "shop:furniture":
                {
                    var sub = tm.windowShop.transform.Find(s == "shop:food" ? "Shop Food" : "Shop Furniture");
                    var back = sub?.Find("FrameBack/Button");
                    if (back != null && PhoneActions.PressButton(back.gameObject, PhoneText.Ui(20, "msg.unlabelled"))) return;
                    break;
                }
                case "shop:category":
                case "games":
                    if (PhoneActions.PressButton(tm.buttonCloseWindows, Strings.T("phone.btn.close_window"))) return;
                    break;
                case "shop:popup":
                case "reward":
                    Use(false);
                    return;
                case "main":
                    Say(Strings.T("msg.no_back"));
                    return;
            }

            if (PhoneState.IsGame(s))
            {
                var mg = PhoneState.Minigame;
                bool dontExit = false;
                try { dontExit = mg != null && mg.dontExit; } catch { }
                if (dontExit) { Say(Strings.T("msg.cannot_exit")); return; }

                float now = Time.realtimeSinceStartup;
                if (Settings.MinigameExitDoubleBackspace.Value && now - _exitArmedAt > ExitConfirmSeconds)
                {
                    _exitArmedAt = now;
                    Say(Strings.T("msg.exit_confirm"));
                    return;
                }
                _exitArmedAt = float.NegativeInfinity;
                if (PhoneActions.PressButton(tm.buttonCloseMiniGame, Strings.T("phone.btn.close_game"))) return;
            }
        }
        catch (Exception ex) { ModLog.Verbose("NAV", "wstecz: " + ex.Message); }

        Say(Strings.T("msg.nothing_happens"));
    }

    public static void Where() => SayVerbatim(WhereText());

    public static string WhereText()
    {
        string s = PhoneState.Screen;
        string screen = ScreenName(s);
        if (s == "main") return Strings.T("msg.where_phone_room", screen, PhoneText.RoomName(PhoneState.Room));
        return Strings.T("msg.where_phone", screen);
    }

    public static string ScreenName(string s)
    {
        switch (s)
        {
            case "main": return Strings.T("phone.screen.main");
            case "games": return PhoneText.Ui(30, "phone.screen.games");
            case "shop:category": return PhoneText.Ui(1, "phone.screen.shop") + ", " + PhoneText.Ui(2, "phone.screen.shop_category");
            case "shop:food": return PhoneText.Ui(1, "phone.screen.shop") + ", " + PhoneText.Ui(3, "phone.screen.shop");
            case "shop:furniture": return PhoneText.Ui(1, "phone.screen.shop") + ", " + PhoneText.Ui(4, "phone.screen.shop");
            case "shop:popup": return Strings.T("phone.screen.popup");
            case "reward": return Strings.T("phone.screen.reward");
            case "dialogue": return Strings.T("phone.screen.dialogue");
            case "day": return Strings.T("phone.screen.day");
            case "zoom": return Strings.T("phone.screen.zoom");
            case "name": return Strings.T("phone.screen.name");
            case "wait": return Strings.T("phone.screen.wait");
        }
        if (PhoneState.IsGame(s))
        {
            string key = "phone.screen." + s.Replace(':', '.');
            return Strings.Has(key) ? Strings.T(key) : Strings.T("phone.screen.game.unknown");
        }
        return Strings.T("phone.screen.wait");
    }

    private static void Say(string text, bool allowRepeat = false) =>
        Speech.Say(text, interrupt: true, context: "phone-nav", allowRepeat: allowRepeat);

    private static void SayVerbatim(string text) => Speech.SayVerbatim(text, "phone-nav");
}
