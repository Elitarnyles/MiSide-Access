using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.Sound;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location4;

internal sealed class Location4Console : IMinigame
{
    private readonly Location4Profile _p;
    private readonly FightEar _fight = new();
    private readonly PenguinsEar _peng = new();

    public Location4Console(Location4Profile p) { _p = p; }

    public string Id => "telewizor";

    private bool _keysSaid, _qSaid;
    private int _prevCase = -1;
    private MonoBehaviour _game;
    private string _gameKind;
    private readonly HashSet<string> _introSaid = new();
    private bool _prevQuiet;

    private readonly Dictionary<int, (string Text, double At)> _legend = new();
    private readonly Dictionary<int, int> _legendTries = new();
    private const int LegendTries = 2;

    internal int MenuReads { get; private set; }
    internal int GamesStarted { get; private set; }
    internal int GamesEnded { get; private set; }

    internal string GameKind => ReferenceEquals(_game, null) ? null : _gameKind;

    internal bool GameOnScreen
    {
        get
        {
            if (ReferenceEquals(_game, null)) return false;
            try { return WorldRefs.Alive(_game); } catch { return false; }
        }
    }

    internal bool IntroSaid(string kind) => _introSaid.Contains(kind);

    internal FightEar Fight => _fight;
    internal PenguinsEar Penguins => _peng;

    public void Reset()
    {
        _keysSaid = _qSaid = false;
        _prevMenu = _prevLoading = false;
        _prevCase = -1;
        _prevQuiet = false;
        if (!ReferenceEquals(_game, null)) { _fight.Detach(); _peng.Detach(); }
        _game = null;
        _gameKind = null;
        _introSaid.Clear();
        _legend.Clear();
        _legendTries.Clear();
        LastMenuLine = null;
        MenuReads = GamesStarted = GamesEnded = 0;
        PenguinsPlayed = false;
    }

    internal bool PenguinsPlayed { get; private set; }

    private static string S(string key) => Location4Strings.Get(key);

    internal MinigamesTelevisionController Ctrl => _p.O.Comp<MinigamesTelevisionController>(Location4Profile.Tv);

    public bool Active
    {
        get
        {
            try
            {
                var pm = WorldRefs.PlayerMove;
                if (pm == null || !pm.animationRun) return false;
                var a = pm.scrAnimationNow;
                if (a == null) return false;
                string n = a.gameObject.name;
                return n == "AnimationPlayer Start Gamepade" || n == "AnimationPlayer Inspect Gamepade";
            }
            catch { return false; }
        }
    }

    public bool QuietRound
    {
        get
        {
            if (ReferenceEquals(_game, null)) return false;
            return _gameKind == "fight" ? _fight.InRound : _peng.InMap;
        }
    }

    public string HoldSentence => S("tv.hold");

    public string Controls
    {
        get
        {
            if (_gameKind == "fight" && !ReferenceEquals(_game, null)) return FightEar.Legend(GameName());
            if (_gameKind == "penguin" && !ReferenceEquals(_game, null)) return PenguinsEar.Legend(GameName());
            return S("tv.controls_menu");
        }
    }

    public void OnStart()
    {
#if FULL
        FightAuto.Suspend(false);
#endif
        ModLog.Line("TV", $"sesja przy telewizorze: {(MenuReads == 0 && GamesStarted == 0 ? "start" : "dalej po przerwie")}");
    }

    public void OnStop()
    {
#if FULL
        FightAuto.Suspend(true);
#endif
        ModAudio.StopAll("koniec sesji albo pauza");
        ModLog.Line("TV", $"sesja przy telewizorze: koniec albo przerwa; odczytów menu {MenuReads}, gier {GamesStarted}");
    }

    private void Say(string text, string why, bool interrupt = false, bool urgent = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        ModLog.Line("TV", $"{why}: {text}");
        Speech.Say(text, interrupt: interrupt, context: "puzzle", allowRepeat: true, maxReturns: 1, valid: () => !QuietRound, urgent: urgent);
        Dialogue3DReader.NoteNarration();
        History.Add(text);
    }

    private void SayNav(string text, string why)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        ModLog.Line("TV", $"{why}: {text}");
        Speech.Say(text, interrupt: true, context: "tv-nav", allowRepeat: true);
        Dialogue3DReader.NoteNarration();
        History.Add(text);
    }

    private string LegendFor(int idx)
    {
        string name = GameNameAt(idx);
        string kind = GameKindAt(idx);
        if (kind == "fight") return FightEar.Legend(name);
        if (kind == "penguin") return PenguinsEar.Legend(name);
        return null;
    }

    private string GameKindAt(int idx)
    {
        try
        {
            string res = Ctrl.games[idx].nameResource ?? string.Empty;
            if (res.IndexOf("Fight", StringComparison.OrdinalIgnoreCase) >= 0) return "fight";
            if (res.IndexOf("Pinguin", StringComparison.OrdinalIgnoreCase) >= 0 || res.IndexOf("Cnowball", StringComparison.OrdinalIgnoreCase) >= 0) return "penguin";
        }
        catch { }
        return null;
    }

    private bool LegendHeard(int idx) => _legend.TryGetValue(idx, out var l) && Speech.HeardFully(l.Text, l.At);

    private void OfferLegend(int idx)
    {
        if (idx < 0 || LegendHeard(idx)) return;
        _legendTries.TryGetValue(idx, out int tries);
        if (tries >= LegendTries) return;
        string text = LegendFor(idx);
        if (string.IsNullOrEmpty(text)) return;
        _legendTries[idx] = tries + 1;
        _legend[idx] = (text, Speech.Clock);
        Speech.Track(text);
        ModLog.Line("TV", $"objaśnienie gry {idx + 1} (próba {tries + 1}): {text}");
        Speech.Say(text, interrupt: false, context: "tv-legend", allowRepeat: true,
            valid: () => { try { return Ctrl != null && Ctrl.indexCaseChange == idx && ReferenceEquals(_game, null); } catch { return false; } });
        Dialogue3DReader.NoteNarration();
        History.Add(text);
    }

    internal bool LegendDone(int idx) => LegendHeard(idx);

    internal string LastMenuLine { get; private set; }

    private static string Translate(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return SceneProfiles.Current?.Untranslated(s) ?? s;
    }

    internal string GameName()
    {
        var c = Ctrl;
        string s = null;
        try { int i = c.indexCaseChange; if (i >= 0 && i < GameCount) { string n = GameNameAt(i); if (n != "?") return n; } } catch { }
        try { s = UiText.Collapse(c?.nameGame?.text ?? string.Empty); } catch { }
        if (string.IsNullOrEmpty(s))
        {
            try
            {
                var g = c.games[c.indexCaseChange];
                s = UiText.Collapse(GlobalLanguage.GetString("TelevisionGames", g.indexStringNameGame - 1));
            }
            catch { }
        }
        return Translate(s);
    }

    private string GameNameAt(int i)
    {
        try
        {
            var g = Ctrl.games[i];
            return Translate(UiText.Collapse(GlobalLanguage.GetString("TelevisionGames", g.indexStringNameGame - 1)));
        }
        catch { return "?"; }
    }

    private int GameCount { get { try { return Ctrl.games.Length; } catch { return 0; } } }

    private bool MenuVisible
    {
        get
        {
            var c = Ctrl;
            if (c == null) return false;
            try { return c.screenMenu != null && c.screenMenu.activeInHierarchy && c.menuActive; } catch { return false; }
        }
    }

    private Interface_KeyHint_Key[] MenuKeys
    {
        get
        {
            try { return Ctrl.keysMenu.ToArray(); } catch { return Array.Empty<Interface_KeyHint_Key>(); }
        }
    }

    private Interface_KeyHint_Key VisibleKey(string key)
    {
        foreach (var h in MenuKeys)
        {
            if (h == null || !KeyHintWatcher.VisibleNow(h)) continue;
            var (k, _) = KeyHintWatcher.TextFor(h);
            if (k == key) return h;
        }
        return null;
    }

    internal Interface_KeyHint_Key MenuKey(string key) => VisibleKey(key);

    private string KeyDesc(string key)
    {
        var h = VisibleKey(key);
        return h == null ? null : KeyHintWatcher.TextFor(h).Description;
    }

    private bool _prevMenu, _prevLoading;
    private float _searchAt = float.NegativeInfinity;

    private float _adAt = float.NegativeInfinity;

    public void Tick()
    {
        var c = Ctrl;
        if (c == null) return;
        if (MiSideAccess.Input.Keys.GamePressed(KeyCode.A) || MiSideAccess.Input.Keys.GamePressed(KeyCode.D)) _adAt = Time.realtimeSinceStartup;
        TrackGame();
        if (!ReferenceEquals(_game, null))
        {
            if (_gameKind == "fight") _fight.Tick((t, w) => Say(t, w));
            else _peng.Tick((t, w) => Say(t, w));
        }
        RoundStart();

        bool menu = MenuVisible && ReferenceEquals(_game, null);
        bool loading = LoadingVisible;
        int idx = -1;
        try { idx = c.indexCaseChange; } catch { }
        var parts = new List<string>();
        bool nav = false, legend = false, named = false;

        if (menu)
        {
            if (!_prevMenu)
            {
                MenuReads++;
                parts.Add(Location4Strings.F("tv.menu", GameName(), idx + 1, GameCount));
                named = true;
                legend = _keysSaid;
            }
            else if (idx != _prevCase && _prevCase >= 0)
            {
                MenuReads++;
                parts.Add(Location4Strings.F("tv.case", GameName(), idx + 1, GameCount));
                named = true;
                nav = Time.realtimeSinceStartup - _adAt < 1f;
                legend = true;
            }
            string e = KeyDesc("E");
            if (!_keysSaid && e != null) { _keysSaid = true; parts.Add(Location4Strings.F("tv.menu_keys", e)); legend = true; }
            string q = KeyDesc("Q");
            if (!_qSaid && q != null) { _qSaid = true; parts.Add(Location4Strings.F("tv.menu_keys_q", q).Trim()); }
            _prevCase = idx;
        }
        if (loading && !_prevLoading) parts.Add(S("tv.loading"));
        if (parts.Count > 0)
        {
            string text = string.Join(" ", parts);
            if (nav) SayNav(text, "menu");
            else Say(text, menu ? "menu" : "ekran");
            if (menu && named) LastMenuLine = text;
        }
        if (menu && legend) OfferLegend(idx);
        _prevMenu = menu;
        _prevLoading = loading;
    }

    private bool LoadingVisible
    {
        get { try { return Ctrl.screenLoading != null && Ctrl.screenLoading.activeInHierarchy; } catch { return false; } }
    }

    private void RoundStart()
    {
        bool quiet = QuietRound;
        if (quiet && !_prevQuiet)
        {
            var left = Speech.Sounding();
            double all = 0, own = 0;
            string last = null;
            foreach (var (ctx, text, l) in left)
            {
                if (IsKeyAnswer(ctx)) continue;
                if (l > all) { all = l; last = $"[{ctx}] {text}"; }
                if (ctx == "puzzle" || ctx == "tv-nav" || ctx == "tv-legend") own = Math.Max(own, l);
            }
            ModLog.Line("SAY-BACKLOG", $"start rundy ({_gameKind}): mowa sama z siebie według szacunku kończy się za {all.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)} s, zdania moda o telewizorze za {own.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)} s{(last == null ? string.Empty : "; ostatnia: " + last)}");
            if (own > 1.0) Speech.CutReader("start rundy");
#if FULL
            if (_gameKind == "fight") FightAuto.SayRound(_fight.WinsYou + _fight.WinsMita + 1);
#endif
        }
        _prevQuiet = quiet;
    }

    internal static bool IsKeyAnswer(string ctx) => ctx == "f1" || ctx == "f2" || ctx == "f3" || ctx == "f4" || ctx == "help" || ctx == "walk-nav" || ctx == "volume";

    private void TrackGame()
    {
        if (!ReferenceEquals(_game, null))
        {
            if (WorldRefs.Alive(_game)) return;
            GamesEnded++;
            string end;
            if (_gameKind == "fight")
            {
                end = Location4Strings.F("tv.fight_end", _fight.WinsYou, _fight.WinsMita);
                _fight.Detach();
            }
            else
            {
                end = Location4Strings.F("tv.penguin_end", _peng.MapsYou, _peng.MapsMita, _peng.MapsDraw > 0 ? Location4Strings.F("tv.draws", _peng.MapsDraw) : string.Empty);
#if FULL
                if (_peng.MapsYou < 2 && Collectibles.Enabled && !PenguinsCloth.Has(force: true))
                {
                    end += " " + S("tv.penguin_cloth_retry");
                    ModLog.Line("COL-WARN", $"gra z kulkami bez dwóch wygranych (wygranych {_peng.MapsYou}), stroju w zapisie brak: zdanie o ponownym wczytaniu");
                }
#endif
                _peng.Detach();
            }
            ModLog.Line("TV", $"gra zniknęła z ekranu: {_gameKind}");
            _game = null;
            _prevCase = -1;
            Say(end, "koniec gry");
            return;
        }
        if (Time.realtimeSinceStartup - _searchAt < 0.1f) return;
        _searchAt = Time.realtimeSinceStartup;
        Location4Fight fight = null;
        MT_GameCnowballs peng = null;
        try { fight = UnityEngine.Object.FindObjectOfType<Location4Fight>(); } catch { }
        if (fight == null) { try { peng = UnityEngine.Object.FindObjectOfType<MT_GameCnowballs>(); } catch { } }
        if (fight == null && peng == null) return;
        _game = fight != null ? fight : peng;
        _gameKind = fight != null ? "fight" : "penguin";
        GamesStarted++;
        if (peng != null) PenguinsPlayed = true;
        if (fight != null) _fight.Attach(fight); else _peng.Attach(peng);
        ModLog.Line("TV", $"gra na ekranie: {_gameKind}");
        if (!_introSaid.Add(_gameKind)) return;
        bool legendSounding = Speech.Sounding().Any(x => x.Context == "tv-legend");
        string intro = _gameKind == "fight" ? _fight.Intro() : _peng.Intro();
        Say(intro, "start gry", interrupt: legendSounding, urgent: true);
    }

    public string Answer(int n, bool second)
    {
        if (!ReferenceEquals(_game, null) && WorldRefs.Alive(_game))
        {
            return _gameKind == "fight"
                ? _fight.Answer(n, second, HintsText, GameName())
                : _peng.Answer(n, second, HintsText, GameName());
        }
        if (!MenuVisible) return LoadingVisible ? S("tv.loading") : (MenuReads > 0 ? S("tv.game_wait") : S("tv.wait"));
        int idx = -1;
        try { idx = Ctrl.indexCaseChange; } catch { }
        switch (n)
        {
            case 1: return second ? S("tv.controls_menu") + " " + (LegendFor(idx) ?? string.Empty) : Location4Strings.F("tv.f1_menu", GameName(), idx + 1, GameCount);
            case 2: return second ? HintsText() : Location4Strings.F("tv.case", GameName(), idx + 1, GameCount);
            case 3:
                if (second) return S("tv.hold");
                {
                    var names = new List<string>();
                    for (int i = 0; i < GameCount; i++) names.Add(GameNameAt(i));
                    return Location4Strings.F("tv.f3_menu", string.Join("; ", names));
                }
            case 4:
                if (second) return null;
                return Location4Strings.F("tv.f4_menu", Location4Strings.Count(GameCount, "tv.game_forms"));
        }
        return null;
    }

    private string HintsText()
    {
        var parts = new List<string>();
        foreach (var h in MenuKeys)
        {
            if (h == null || !KeyHintWatcher.VisibleNow(h)) continue;
            var (k, d) = KeyHintWatcher.TextFor(h);
            parts.Add(Localization.Strings.T("walk.hint_pair", k, d));
        }
        string other = KeyHintWatcher.AllVisibleText();
        if (!string.IsNullOrEmpty(other)) parts.Add(other);
        return parts.Count == 0 ? Localization.Strings.T("walk.f2_no_hints") : Localization.Strings.T("walk.f2_hints", string.Join(", ", parts));
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
#if FULL
        if (_gameKind == "penguin" && !ReferenceEquals(_game, null) && WorldRefs.Alive(_game) && shift && !alt && key == MiSideAccess.Input.Keys.ItemRead)
            return PenguinsAuto.Toggle();
        if (_gameKind == "fight" && !ReferenceEquals(_game, null) && WorldRefs.Alive(_game) && shift && !alt && key == MiSideAccess.Input.Keys.ItemRead)
            return FightAuto.Toggle();
#endif
        if (_gameKind == "penguin" && !ReferenceEquals(_game, null) && WorldRefs.Alive(_game) && !shift && !alt)
            return _peng.OnModKey(key, k => k == key);
        return null;
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h)
    {
        if (h == null) return false;
        foreach (var k in MenuKeys)
            if (k != null && k.Pointer == h.Pointer) return true;
        try
        {
            var c = Ctrl;
            if (c != null && h.transform.IsChildOf(c.transform.parent)) return true;
            string path = UiText.PathOf(h.gameObject);
            return path.Contains("/TV/");
        }
        catch { return false; }
    }
}
