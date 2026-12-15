using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Phone.Games;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone;

public static class PhoneEvents
{
    private static string _screen = string.Empty;
    private static int _room = -1;
    private static int _reactions;

    private static bool _expecting;
    private static float _expectSince;
    private static int _expectReactions;
    private static string _expectSig;
    private static string _expectWhat;
    private static string _expectKey;
    private static string _expectName;
    private static string _expectObject;

    private static readonly HashSet<string> RoomKeys = new();
    private static int _roomScanAt;
    private static string _screenFirstKey;
    private static string _screenFirstName;

    private const int RoomScanFrames = 10;

    private static string _buyName;
    private static int _buyPrice;
    private static float _buyAt = float.NegativeInfinity;
    private const float BuyWindowSeconds = 2f;

    private const float ReactionSeconds = 0.5f;

    private static int _money = int.MinValue, _energy = int.MinValue;
    private static int _spokenMoney = int.MinValue, _spokenEnergy = int.MinValue;
    private static float _statsChangedAt = float.NegativeInfinity;
    private static bool _statsPending;

    private const float StatsDebounce = 0.6f;

    private static bool _shopShown, _gamesShown, _giftShown;
    private static readonly HashSet<IntPtr> Markers = new();
    private static readonly Dictionary<IntPtr, float> RedTimes = new();
    private static bool _initialized;

    public static void Reset()
    {
        _screen = string.Empty;
        _room = -1;
        _expecting = false;
        _money = _energy = _spokenMoney = _spokenEnergy = int.MinValue;
        _statsPending = false;
        _shopShown = _gamesShown = _giftShown = false;
        Markers.Clear();
        RedTimes.Clear();
        _initialized = false;
        _buyName = null;
        _buyAt = float.NegativeInfinity;
    }

    public static void OnGoalChanged()
    {
        PhoneRefs.AllTriggers(forceRefresh: true);
        _roomScanAt = int.MinValue / 2;
    }

    public static string LastScreen => _screen;

    public static void NoteReaction() => _reactions++;

    public static void Say(string text, string context = "phone-event", bool interrupt = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        NoteReaction();
        Speech.Say(text, interrupt: interrupt, context: context, allowRepeat: true);
    }

    public static void ExpectReaction(PhoneItem item)
    {
        _expecting = true;
        _expectSince = Time.realtimeSinceStartup;
        _expectReactions = _reactions;
        _expectSig = PhoneNav.Signature();
        _expectWhat = item?.LogName ?? "?";
        _expectKey = item?.StableKey;
        _expectName = item?.Name;
        _expectObject = item?.Go == null ? null : UiText.SafeName(item.Go);

        _buyName = null;
        try
        {
            var buy = item?.Go == null ? null : item.Go.GetComponent<Tamagotchi_BuyCase>();
            if (buy != null && !buy.close)
            {
                _buyName = (item.Name ?? string.Empty).Replace(": ", ", ");
                _buyPrice = buy.money;
                _buyAt = Time.realtimeSinceStartup;
            }
        }
        catch { _buyName = null; }
    }

    public static void Tick()
    {
        var mode = GameplayGate.Mode;
        if (mode != GameplayMode.Phone && mode != GameplayMode.Name) return;

        var tm = PhoneRefs.Tama;
        if (tm == null) return;

        PhoneState.Update();
        string s = PhoneState.Screen;

        if (!_initialized)
        {
            _initialized = true;
            InitBaseline(tm);
        }

        _screenFirstKey = null;
        _screenFirstName = null;
        if (s != _screen)
        {
            string prev = _screen;
            _screen = s;
            NoteReaction();
            PhoneRefs.AllTriggers(forceRefresh: true);
            OnScreen(tm, prev, s);
            BaselineRoom(tm);
        }
        else if (s == "main" && PhoneState.Room != _room)
        {
            NoteReaction();
            Say(RoomAnnouncement(tm, PhoneState.Room), "phone-room", interrupt: true);
            PhoneNav.Refresh();
            BaselineRoom(tm);
        }
        else if (s == "main") WatchRoomItems(tm);
        _room = PhoneState.Room;

        WatchButtons(tm, s);
        WatchMarkers(tm, s);
        WatchRefusals(tm, s);
        WatchStats(tm);
        CheckReaction();
    }

    private static void InitBaseline(Tamagotchi_Main tm)
    {
        try
        {
            _money = _spokenMoney = tm.money;
            _energy = _spokenEnergy = tm.energy;
            _shopShown = tm.showButtonShop;
            _gamesShown = tm.showButtonGames;
            _giftShown = GiftVisible(tm);
            foreach (var (m, _) in PhoneModel.ActiveMarkers(tm)) Markers.Add(m.Pointer);
        }
        catch { }
        _screen = string.Empty;
        _room = PhoneState.Room;
        ModLog.Line("PHONE", $"start: monety={_money} energia={_energy} pokój={_room}");
    }

    private static bool Quiet(string screen) =>
        string.IsNullOrEmpty(screen) || screen is "dialogue" or "day" or "wait" or "zoom" or "name";

    private static void OnScreen(Tamagotchi_Main tm, string prev, string s)
    {
        ModLog.Line("PHONE-SCREEN", $"{(prev.Length == 0 ? "-" : prev)} -> {s}");

#if FULL
        if (s == "zoom") { Say(Scenes.RealRoom.RoomStrings.Get("b.zoom_mita"), "phone"); return; }
#else
        if (s == "zoom") { Say(Strings.T("msg.zoom"), "phone"); return; }
#endif
        if (!PhoneState.HasList(s)) { PhoneNav.OnScreenChanged(s); return; }

        if (PhoneState.IsGame(s)) PhoneGames.OnEnter(s);
        PhoneNav.OnScreenChanged(s);
        if (!PhoneGames.OwnsCursor(s))
        {
            _screenFirstKey = PhoneNav.Current?.StableKey;
            _screenFirstName = PhoneNav.Current?.Name;
        }
        string text = ScreenAnnouncement(tm, s);

        bool interrupt = !Quiet(prev);
        string sig = PhoneNav.Signature();
        Speech.Say(text, interrupt: interrupt, context: "phone", allowRepeat: true, holdKey: "phone-screen",
            valid: () => PhoneState.Screen == s && PhoneNav.Signature() == sig);

        if (!Settings.AnyDevRun) CursorPark.ParkPhone();
    }

    public static string ScreenAnnouncement(Tamagotchi_Main tm, string s)
    {
        var parts = new List<string>();
        string name = PhoneNav.ScreenName(s);

        switch (s)
        {
            case "main":
                parts.Add(name + ", " + PhoneText.RoomName(PhoneState.Room) + ".");
                break;
            case "reward":
                parts.Add(Strings.T("msg.reward", RewardAmount(tm)));
                return string.Join(" ", parts);
            case "games":
                parts.Add(name + ". " + Strings.T("msg.energy", PhoneModel.Energy()));
                break;
            case "shop:popup":
                parts.Add(name + ".");
                string p = PhoneModel.PopupText(tm);
                if (!string.IsNullOrEmpty(p)) parts.Add(p + ".");
                break;
            default:
                parts.Add(name + ".");
                if (PhoneState.IsGame(s))
                {
                    string intro = PhoneGames.Intro(s);
                    if (!string.IsNullOrEmpty(intro)) parts.Add(intro);
                }
                break;
        }

        if (PhoneNav.Items.Count > 0 && !PhoneGames.OwnsCursor(s)) parts.Add(PhoneNav.DescribeCurrent(true) + ".");
        return string.Join(" ", parts);
    }

    public static string RewardAmount(Tamagotchi_Main tm)
    {
        try
        {
            var t = tm.frameAddMoney?.transform.Find("TextCount")?.GetComponent<UnityEngine.UI.Text>();
            string s = UiText.Collapse(t?.text ?? string.Empty).TrimStart('+').Trim();
            return s.Length == 0 ? "?" : s;
        }
        catch { return "?"; }
    }

    public static string RoomAnnouncement(Tamagotchi_Main tm, int room)
    {
        var items = PhoneModel.RoomItems(tm, room);
        items.Sort((a, b) => (a.Pos?.x ?? 0f).CompareTo(b.Pos?.x ?? 0f));
        foreach (var (m, owner) in PhoneModel.ActiveMarkers(tm))
        {
            var t = PhoneModel.MarkerTarget(m, owner, items);
            if (t != null) t.Marked = true;
        }
        string what;
        if (items.Count == 0) what = Strings.T("msg.room_nothing");
        else if (items.Count <= 3) what = string.Join(", ", items.Select(i => i.Marked ? i.Label + ", " + Strings.T("msg.marked") : i.Label));
        else what = Strings.T("msg.room_count", Strings.Count(items.Count, "msg.items_forms"));

        string text = PhoneText.Cap(PhoneText.RoomName(room)) + ". " + PhoneText.Cap(what) + ".";
        if (MitaRoom(tm) == room) text += " " + Strings.T("msg.mita_here");
        return text;
    }

    public static int MitaRoom(Tamagotchi_Main tm)
    {
        try
        {
            var m = tm.chibiMita;
            if (m == null || !m.activeInHierarchy) return -1;
            return PhoneText.RoomOf(tm, m.transform.position);
        }
        catch { return -1; }
    }

    private static bool GiftVisible(Tamagotchi_Main tm)
    {
        try
        {
            var g = tm.transform.Find("Gift");
            return g != null && g.gameObject.activeInHierarchy;
        }
        catch { return false; }
    }

    private static readonly HashSet<IntPtr> AnnouncedButtons = new();

    private static void WatchButtons(Tamagotchi_Main tm, string s)
    {
        AnnouncedButtons.Clear();
        bool shop = false, games = false, gift = false;
        try { shop = tm.showButtonShop; games = tm.showButtonGames; } catch { }
        gift = GiftVisible(tm);

        var life = tm.transform.Find("Life");
        if (shop && !_shopShown) NewButton(tm, life?.Find("ButtonShop")?.gameObject);
        if (games && !_gamesShown) NewButton(tm, life?.Find("ButtonGame")?.gameObject);
        if (gift && !_giftShown) NewButton(tm, tm.transform.Find("Gift/ButtonGame")?.gameObject);

        _shopShown = shop; _gamesShown = games; _giftShown = gift;
    }

    private static void NewButton(Tamagotchi_Main tm, GameObject go)
    {
        if (go == null) return;
        string name = PhoneModel.ButtonLabel(go);
        bool marked = false;
        try
        {
            var items = new List<PhoneItem> { new PhoneItem { Go = go, Name = name, Pos = PhoneText.ScreenPos(go) } };
            foreach (var (m, owner) in PhoneModel.ActiveMarkers(tm))
                if (PhoneModel.MarkerTarget(m, owner, items) != null) marked = true;
            AnnouncedButtons.Add(go.Pointer);
        }
        catch { }
        ModLog.Line("EVT", "nowy przycisk " + UiText.PathOf(go));
        string key = null;
        try { key = go.Pointer.ToString(); } catch { }
        if (key != null && key == _screenFirstKey)
        {
            ModLog.Verbose("EVT", "nowy przycisk już w zdaniu ekranu; bez powtórki");
            NoteReaction();
            PhoneNav.Refresh();
            return;
        }
        string text = Strings.T("msg.new_button", marked ? name + ", " + Strings.T("msg.marked") : name);
        Say(text);
        PhoneNav.Refresh();
    }

    private static void WatchMarkers(Tamagotchi_Main tm, string s)
    {
        var active = PhoneModel.ActiveMarkers(tm);
        var now = new HashSet<IntPtr>();
        var fresh = new List<(GameObject, GameObject)>();
        foreach (var (m, owner) in active)
        {
            IntPtr p;
            try { p = m.Pointer; } catch { continue; }
            now.Add(p);
            if (!Markers.Contains(p)) fresh.Add((m, owner));
        }
        Markers.Clear();
        foreach (var p in now) Markers.Add(p);
        if (fresh.Count == 0 || !PhoneState.HasList(s)) return;

        var items = PhoneModel.Build(s);
        var names = new List<string>();
        foreach (var (m, owner) in fresh)
        {
            var target = PhoneModel.MarkerTarget(m, owner, items);
            ModLog.Line("MARK", $"{UiText.PathOf(m)} -> {(target == null ? "(poza ekranem)" : target.LogName)}");
            if (target == null) continue;
            if (AnnouncedButtons.Contains(target.Ptr)) continue;
            if (_screenFirstKey != null && target.StableKey == _screenFirstKey) continue;
            if (_screenFirstName != null && target.Name == _screenFirstName) continue;
            if (UiText.SafeName(target.Go) == "Basket") continue;
            if (s == "game:cartridge" && UiText.SafeName(target.Go).StartsWith("Bolt", StringComparison.Ordinal)) continue;
            names.Add(target.Name);
        }
        if (names.Count == 0) return;

        var grouped = names.GroupBy(n => n).Select(g => g.Count() == 1 ? g.Key : Strings.T("msg.marker_count", g.Key, Strings.Count(g.Count(), "msg.marker_forms")));
        Say(Strings.T("msg.markers_new", string.Join(", ", grouped)));
    }

    private static void BaselineRoom(Tamagotchi_Main tm)
    {
        RoomKeys.Clear();
        if (_screen != "main") return;
        foreach (var it in PhoneModel.RoomItems(tm, PhoneState.Room)) RoomKeys.Add(it.StableKey);
        _roomScanAt = Time.frameCount;
    }

    private static void WatchRoomItems(Tamagotchi_Main tm)
    {
        if (Time.frameCount - _roomScanAt < RoomScanFrames) return;
        _roomScanAt = Time.frameCount;
        var items = PhoneModel.RoomItems(tm, PhoneState.Room);
        var fresh = items.Where(i => !RoomKeys.Contains(i.StableKey)).ToList();
        RoomKeys.Clear();
        foreach (var it in items) RoomKeys.Add(it.StableKey);
        if (fresh.Count == 0) return;
        foreach (var it in fresh) ModLog.Line("EVT", "nowa rzecz w pokoju: " + it.LogName);
        Say(Strings.T("msg.room_new", string.Join(", ", fresh.Select(i => i.Name))));
        PhoneNav.Refresh();
    }

    private static void WatchRefusals(Tamagotchi_Main tm, string s)
    {
        if (!PhoneState.IsShop(s) && s != "games") { RedTimes.Clear(); return; }
        try
        {
            if (PhoneState.IsShop(s))
            {
                foreach (var c in tm.windowShop.GetComponentsInChildren<Tamagotchi_BuyCase>(false))
                    CheckRed(c.Pointer, c.timeRed, "msg.not_enough_money", c.gameObject);
            }
            else
            {
                foreach (var c in tm.windowMiniGames.GetComponentsInChildren<Tamagotchi_MiniGameCase>(false))
                    CheckRed(c.Pointer, c.timeRed, "msg.not_enough_energy", c.gameObject);
            }
        }
        catch { }
    }

    private static void CheckRed(IntPtr p, float timeRed, string key, GameObject go)
    {
        RedTimes.TryGetValue(p, out float last);
        RedTimes[p] = timeRed;
        if (timeRed > last + 0.1f && timeRed > 0.3f)
        {
            ModLog.Line("EVT", $"odmowa: {UiText.PathOf(go)}");
            Say(Strings.T(key), interrupt: true);
        }
    }

    private static void WatchStats(Tamagotchi_Main tm)
    {
        int money, energy;
        try { money = tm.money; energy = tm.energy; } catch { return; }

        float now = Time.realtimeSinceStartup;
        if (money != _money || energy != _energy)
        {
            if (_money != int.MinValue) NoteReaction();
            ModLog.Line("EVT", $"monety {_money} -> {money}, energia {_energy} -> {energy}");
            _money = money; _energy = energy;
            _statsChangedAt = now;
            _statsPending = true;
        }

        if (!_statsPending || now - _statsChangedAt < StatsDebounce) return;
        _statsPending = false;

        bool m = money != _spokenMoney, e = energy != _spokenEnergy;
        int drop = _spokenMoney == int.MinValue ? 0 : _spokenMoney - money;
        _spokenMoney = money; _spokenEnergy = energy;
        string text = m && e ? Strings.T("msg.stats", money, energy)
                    : m ? Strings.T("msg.money", money)
                    : e ? Strings.T("msg.energy", energy) : null;

        if (_buyName != null && now - _buyAt < BuyWindowSeconds && drop == _buyPrice && drop > 0)
        {
            if (PhoneState.Screen != "shop:popup")
            {
                ModLog.Line("EVT", $"zakup: {_buyName} za {_buyPrice}");
                text = Strings.T("msg.bought", _buyName) + (text == null ? "" : " " + text);
            }
            _buyName = null;
        }
        if (text != null) Speech.Say(text, interrupt: false, context: "stats", allowRepeat: true, holdKey: "stats");
    }

    private static void CheckReaction()
    {
        if (!_expecting) return;
        if (_reactions != _expectReactions) { _expecting = false; return; }
        if (Time.realtimeSinceStartup - _expectSince < ReactionSeconds) return;
        _expecting = false;

        string sig = PhoneNav.Signature();
        if (sig != _expectSig)
        {
            ModLog.Line("EVT", $"po {_expectWhat}: zmiana listy bez zdarzenia");
            PhoneNav.Refresh();
            bool gone = _expectKey != null && PhoneNav.Items.All(i => i.StableKey != _expectKey);
            string text;
            if (gone && Strings.TryGet("phone.done." + _expectObject, out string special)) text = special;
            else if (gone) text = Strings.T("msg.item_gone", PhoneText.Cap(_expectName ?? Strings.T("phone.obj.unknown")));
            else if (PhoneNav.Items.Count == 0) return;
            else text = PhoneNav.DescribeCurrent(true);
            Speech.Say(text, interrupt: false, context: "phone-nav", allowRepeat: true);
            return;
        }
        ModLog.Line("EVT", $"po {_expectWhat}: brak reakcji gry");
        Speech.Say(Strings.T("msg.nothing_happens"), interrupt: false, context: "phone-event", allowRepeat: true);
    }
}
