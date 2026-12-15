#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location17;

internal sealed class Location17Pumpkins : IMinigame
{
    private readonly Location17Profile _p;

    public Location17Pumpkins(Location17Profile p) { _p = p; }

    public string Id => "dynie";
    private static string S(string key) => Location17Strings.Get(key);
    private static string F(string key, params object[] a) => Location17Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private const string ClothKey = "HellVamp";

    internal int Clicks { get; private set; }
    internal int LitCount { get; private set; }
    internal int Wrongs { get; private set; }
    internal int Selections { get; private set; }
    internal bool Won { get; private set; }
    internal bool AutoUsed { get; private set; }
    internal bool Was { get; private set; }
    internal bool ClothSaved { get; private set; }

    public void Reset()
    {
        _c = null;
        _cAt = float.NegativeInfinity;
        _l2r = null;
        _introSaid = false;
        _inClick = _judged = false;
        _clickIdx = -1;
        _before = 0;
        _pendingIdx = -1;
        _pendingUntil = -1f;
        _auto = false;
        _autoAskAt = -1f;
        _autoClicks = 0;
        _autoBefore = -1;
        _winSeen = false;
        _observedFrame = -1;
        _clothAt = float.NegativeInfinity;
        _clothHas = false;
        _waitSaidAt = -10f;
        Clicks = LitCount = Wrongs = Selections = 0;
        Won = AutoUsed = Was = ClothSaved = false;
    }

    private Location17_PumpkinClicker _c;
    private float _cAt = float.NegativeInfinity;

    internal Location17_PumpkinClicker Clicker
    {
        get
        {
            if (_c != null && WorldRefs.Alive(_c)) return _c;
            _c = null;
            if (Now - _cAt < 1f) return null;
            _cAt = Now;
            _c = _p.O.Comp<Location17_PumpkinClicker>(Location17Paths.PumpkinGame);
            return _c;
        }
    }

    public bool Active
    {
        get { var c = Clicker; try { return c != null && c.playGeneral; } catch { return false; } }
    }

    private bool Playing
    {
        get { var c = Clicker; try { return c != null && c.play && c.playGeneral && Time.timeScale > 0f; } catch { return false; } }
    }

    private static T Safe<T>(Func<T> f, T fallback) { try { return f(); } catch { return fallback; } }

    internal bool ClothHas(bool force = false)
    {
        if (!force && Now - _clothAt < 2f) return _clothHas;
        _clothAt = Now;
        bool has = false;
        try { has = GlobalAM.LoadDataStringExists("Clothes", ClothKey); } catch { }
        if (!has)
        {
            try
            {
                if (GlobalAM.ExistsData("Clothes"))
                {
                    var lines = GlobalAM.LoadData("Clothes");
                    if (lines != null) foreach (var l in lines) if (l != null && l.Trim() == ClothKey) { has = true; break; }
                }
            }
            catch { }
        }
        _clothHas = has;
        return has;
    }

    private float _clothAt = float.NegativeInfinity;
    private bool _clothHas;

    internal bool ForCollection
    {
        get
        {
            if (!Collectibles.Enabled) return false;
            var c = Clicker;
            if (c == null) return false;
            bool alive = Safe(() => c.interactiveMain != null && WorldRefs.Alive(c.interactiveMain), false);
            return alive && !ClothHas();
        }
    }

    internal string ListName => ForCollection ? S("oi.pumpkins_col") : S("oi.pumpkins");

    internal string Describe()
    {
        if (Collectibles.Enabled && ClothHas()) return S("d.pumpkins_done");
        return ForCollection ? S("d.pumpkins_col") : S("d.pumpkins");
    }

    public string HoldSentence => S("pz.hold");
    public string Controls => S("pz.hold") + " " + S("pz.sounds");

    public bool OwnsKeyHint(Interface_KeyHint_Key h)
    {
        if (h == null) return false;
        var c = Clicker;
        return Safe(() => c != null && c.keyCancel != null && h.Pointer == c.keyCancel.Pointer, false);
    }

    private bool _introSaid;

    public void OnStart()
    {
        Was = true;
        _l2r = null;
        _pendingIdx = -1;
        HandInputBridge.EnsureInput();
        HandInputBridge.EnsureNamed();
        HandInputBridge.CtrlGuard = true;
        ModLog.Line("PUMPKINS", $"gracz siada przy stole z dyniami (świecą {Safe(() => Clicker.timeClick, -1)} z 5; strój w zapisie: {ClothHas(force: true)})");
        string s = _introSaid ? S("pz.hold") : S(ClothHas() ? "pz.intro_done" : "pz.intro") + " " + S("pz.hold");
        _introSaid = true;
        Speech.Say(s, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
        History.Add(s);
        if (Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Always) _autoWhenReady = true;
    }

    public void OnStop()
    {
        if (_auto) ModLog.Line("PUMPKINS-AUTO", "automat dyń kończy się z wstaniem od stołu");
        _auto = false;
        _autoWhenReady = false;
        _pendingIdx = -1;
        HandInputBridge.CtrlGuard = false;
        HandInputBridge.ReleaseInput();
        ModLog.Line("PUMPKINS", $"gracz wstaje od stołu (kliknięć {Clicks}, zapaleń {LitCount}, pomyłek {Wrongs}, wygrana {Won})");
    }

    private float _waitSaidAt = -10f;

    public void Tick()
    {
        var c = Clicker;
        if (c == null) return;
        HandInputBridge.EnsureNamed();
        HandInputBridge.CtrlGuard = true;
        Observe();
        if (!Playing)
        {
            bool key = Keys.Pressed(KeyCode.LeftArrow) || Keys.Pressed(KeyCode.RightArrow) || DigitPressed() >= 0;
            if (key && Now - _waitSaidAt > 1f) { _waitSaidAt = Now; Speech.SayVerbatim(S("pz.wait_start"), "walk-nav"); }
            return;
        }
        if (_autoWhenReady) { _autoWhenReady = false; if (!_auto) Say(StartAuto("ustawienie PuzzleAutoSolve: zawsze")); }

        int d = Keys.Pressed(KeyCode.RightArrow) ? 1 : Keys.Pressed(KeyCode.LeftArrow) ? -1 : 0;
        int digit = DigitPressed();
        if (d != 0 || digit >= 0)
        {
            string text = digit >= 0 ? SelectPos(digit, "cyfra") : Step(d);
            if (!string.IsNullOrEmpty(text)) Speech.SayVerbatim(text, "walk-nav");
        }
        PendingTick(c);
        AutoTick(c);
    }

    private static int DigitPressed()
    {
        for (int n = 1; n <= PumpkinsCore.Count; n++) if (Keys.Pressed(KeyCode.Alpha0 + n)) return n - 1;
        return -1;
    }

    public string Answer(int n, bool second)
    {
        if (n == 1) return second ? Controls : State();
        if (n == 3) return S("pz.sounds");
        return null;
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.Use)
        {
            if (shift) return AutoRequest();
            if (!Playing) return S("pz.wait_start");
            if (_auto) { StopAuto("Enter gracza"); return S("pz.auto_stopped"); }
            return ClickSelected("Enter gracza") ? MinigameHost.Silent : S("pz.busy");
        }
        if (key == Keys.ItemNext) return Playing ? Step(+1) : S("pz.wait_start");
        if (key == Keys.ItemPrev) return Playing ? Step(-1) : S("pz.wait_start");
        if (key == Keys.ItemRead)
        {
            if (shift && _auto) { StopAuto("Shift z Home"); return S("pz.auto_stopped"); }
            return SelLine(Selected());
        }
        if (key == Keys.ItemDescribe) return State();
        if (key == Keys.Back) return S("pz.back");
        return HoldSentence;
    }

    private int[] _l2r;

    private int[] L2R
    {
        get
        {
            if (_l2r != null) return _l2r;
            var c = Clicker;
            var right = new float[PumpkinsCore.Count];
            for (int i = 0; i < right.Length; i++) right[i] = float.NaN;
            try
            {
                var cam = A11y.RealTime.FrameProbe.PlayerCamera();
                Transform ct = cam != null ? cam.transform : WorldRefs.CameraT;
                var arr = c?.pumpkinClick;
                if (ct != null && arr != null && arr.Length == PumpkinsCore.Count)
                    for (int i = 0; i < arr.Length; i++) if (arr[i] != null) right[i] = Vector3.Dot(arr[i].position - ct.position, ct.right);
            }
            catch { }
            _l2r = PumpkinsCore.LeftToRight(right);
            ModLog.Line("PUMPKINS", "kolejność od lewej (indeksy gry): " + string.Join(",", _l2r) + FormattableString.Invariant($"; w prawo od kamery: {string.Join(";", right.Select(v => v.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)))}"));
            return _l2r;
        }
    }

    private int Num(int index) => PumpkinsCore.PosOf(L2R, index) + 1;

    private int Selected()
    {
        if (_pendingIdx >= 0) return _pendingIdx;
        if (_selIdx >= 0 && Now - _selAt < 0.3f) return _selIdx;
        var c = Clicker;
        return Safe(() => c.pumpkinChange, -1);
    }

    private int _selIdx = -1;
    private float _selAt = -1f;

    private bool[] Lit()
    {
        var c = Clicker;
        var lit = new bool[PumpkinsCore.Count];
        bool read = false;
        try
        {
            var anim = c?.pumpkinAnim;
            if (anim != null && anim.Length == PumpkinsCore.Count)
            {
                for (int i = 0; i < anim.Length; i++) if (anim[i] != null) lit[i] = anim[i].GetBool("lg");
                read = true;
            }
        }
        catch { read = false; }
        if (read) return lit;
        return PumpkinsCore.LitFrom(Order(), Safe(() => c.timeClick, 0));
    }

    private List<int> Order()
    {
        var c = Clicker;
        var res = new List<int>();
        try
        {
            var o = c?.orderClick;
            if (o != null) for (int i = 0; i < o.Count; i++) res.Add(o[i]);
        }
        catch { }
        return res;
    }

    internal List<int> TestOrder() => Order();
    internal int TestTimeClick => Safe(() => Clicker.timeClick, -1);
    internal bool TestPlaying => Playing;
    internal bool TestBusy => InClickAnim || _pendingIdx >= 0 || _inClick;
    internal bool TestAuto => _auto;
    internal bool TestWin => Safe(() => Clicker.win, false);
    internal int TestSelected => Selected();
    internal int TestNum(int index) => Num(index);

    private string SelLine(int index)
    {
        if (index < 0) return S("pz.none");
        bool lit = false;
        var l = Lit();
        if (index < l.Length) lit = l[index];
        return F(lit ? "pz.sel_lit" : "pz.sel", Num(index));
    }

    private string State()
    {
        var c = Clicker;
        if (c == null) return S("pz.none");
        var nums = PumpkinsCore.LitNumbers(Lit(), L2R);
        int sel = Selected();
        string where = sel >= 0 ? F("pz.hand", Num(sel)) : string.Empty;
        if (nums.Count == 0) return (S("pz.state_none") + " " + where).Trim();
        string list = PumpkinsCore.JoinNumbers(nums, S("pz.and"));
        return (F(nums.Count == 1 ? "pz.state1" : "pz.state", nums.Count, list) + " " + where).Trim();
    }

    private bool InClickAnim
    {
        get { var c = Clicker; return Safe(() => c.animationClick > 0f, false); }
    }

    private string Step(int d)
    {
        if (InClickAnim || _pendingIdx >= 0) return S("pz.busy");
        int pos = PumpkinsCore.PosOf(L2R, Selected());
        int np = PumpkinsCore.Step(pos, d, out bool edge);
        if (edge) return F(d < 0 ? "pz.edge_left" : "pz.edge_right", np + 1);
        return SelectPos(np, d > 0 ? "strzałka w prawo" : "strzałka w lewo");
    }

    private string SelectPos(int pos, string why)
    {
        if (InClickAnim || _pendingIdx >= 0) return S("pz.busy");
        var l2r = L2R;
        if (pos < 0 || pos >= l2r.Length) return S("pz.none");
        int idx = l2r[pos];
        if (!SetHand(idx, why)) return S("pz.none");
        Selections++;
        return SelLine(idx);
    }

    private bool SetHand(int idx, string why)
    {
        var c = Clicker;
        if (c == null || idx < 0 || idx >= PumpkinsCore.Count) return false;
        try
        {
            var h = c.handPivot;
            if (h == null) return false;
            var lp = h.localPosition;
            h.localPosition = new Vector3(PumpkinsCore.CenterOf(idx), lp.y, lp.z);
            _selIdx = idx;
            _selAt = Now;
            ModLog.Line("PUMPKINS-KEY", FormattableString.Invariant($"{why}: ręka nad dynią gry {idx} (od lewej {Num(idx)}), X {lp.x:F3} → {PumpkinsCore.CenterOf(idx):F3}"));
            return true;
        }
        catch (Exception ex) { ModLog.Line("PUMPKINS-KEY", $"{why}: ręka: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return false; }
    }

    private int _pendingIdx = -1;
    private float _pendingUntil = -1f;
    private string _pendingWhy;

    private bool ClickSelected(string why) => ClickIndex(Selected(), why);

    private bool ClickIndex(int idx, string why)
    {
        if (!Playing || InClickAnim || _pendingIdx >= 0) return false;
        if (idx < 0) idx = Safe(() => Clicker.pumpkinChange, -1);
        if (idx < 0 || !SetHand(idx, why)) return false;
        _pendingIdx = idx;
        _pendingUntil = Now + 1f;
        _pendingWhy = why;
        return true;
    }

    private void PendingTick(Location17_PumpkinClicker c)
    {
        if (_pendingIdx < 0) return;
        if (_inClick)
        {
            ModLog.Line("PUMPKINS-KEY", $"{_pendingWhy}: gra kliknęła sama (mysz) przed kliknięciem moda; kliknięcie moda pominięte");
            _pendingIdx = -1;
            return;
        }
        int now = Safe(() => c.pumpkinChangeNow, -2);
        if (now == _pendingIdx && !InClickAnim)
        {
            int idx = _pendingIdx;
            _pendingIdx = -1;
            try
            {
                c.Click();
                ModLog.Line("PUMPKINS-KEY", $"{_pendingWhy}: kliknięcie dyni gry {idx} (od lewej {Num(idx)}) metodą gry Click");
            }
            catch (Exception ex) { ModLog.Line("PUMPKINS-KEY", $"{_pendingWhy}: Click: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
            return;
        }
        if (Now > _pendingUntil)
        {
            ModLog.Line("PUMPKINS-KEY", $"{_pendingWhy}: gra nie przepisała dyni {_pendingIdx} w 1 s (pumpkinChangeNow {now}); bez kliknięcia");
            _pendingIdx = -1;
            if (_auto) StopAuto("ręka nie dotarła");
            Say(S("pz.click_failed"));
        }
    }

    private bool _inClick, _judged;
    private int _clickIdx = -1, _before;
    private int _observedFrame = -1;
    private bool _winSeen;

    private void Observe()
    {
        if (_observedFrame == Time.frameCount) return;
        _observedFrame = Time.frameCount;
        var c = Clicker;
        if (c == null) return;
        float ac = Safe(() => c.animationClick, 0f);
        if (!_inClick && ac > 0f)
        {
            _inClick = true;
            _judged = false;
            _clickIdx = Safe(() => c.pumpkinChangeNow, -1);
            _before = Safe(() => c.timeClick, 0);
            Clicks++;
        }
        if (_inClick && !_judged && Safe(() => c.timeCheckLogic, 1f) <= 0f)
        {
            _judged = true;
            int after = Safe(() => c.timeClick, -1);
            bool win = Safe(() => c.win, false);
            var res = PumpkinsCore.Judge(_before, after, win);
            ModLog.Line("PUMPKINS", $"kliknięcie dyni gry {_clickIdx} (od lewej {Num(_clickIdx)}): {res}; świecą {_before} → {after} z 5{(_auto ? " (automat)" : string.Empty)}");
            int n = Num(_clickIdx);
            string text = null;
            switch (res)
            {
                case PumpkinsCore.Outcome.Lit: LitCount++; text = F(after == 1 ? "pz.yes1" : "pz.yes", n, after); break;
                case PumpkinsCore.Outcome.Win: LitCount++; text = F("pz.five", n); break;
                case PumpkinsCore.Outcome.WrongReset: Wrongs++; text = F("pz.no_all", n); break;
                case PumpkinsCore.Outcome.Wrong: Wrongs++; text = F("pz.no", n); break;
            }
            if (text != null && (!_auto || res == PumpkinsCore.Outcome.Win)) Say(text);
        }
        if (_inClick && ac <= 0f) _inClick = false;
    }

    internal void Watch()
    {
        Observe();
        var c = Clicker;
        if (!_winSeen && c != null && Safe(() => c.win, false) && !Safe(() => c.playGeneral, true))
        {
            _winSeen = true;
            Won = true;
            ClothSaved = ClothHas(force: true);
            ModLog.Line("PUMPKINS", $"wygrana według gry: gra podniosła gracza od stołu; strój w zapisie strojów: {(ClothSaved ? "tak" : "NIE")}");
            SceneBeats.Important("l17.pz_win", S(ClothSaved ? "pz.win" : "pz.win_unsure"));
        }
        if (!Collectibles.Enabled || !GameplayGate.InWalkFamily) return;
        if (!ForCollection) return;
        SeenTick();
        if (!SceneBeats.HasFired("l17.nr_pumpkins") && NoReturnDue)
        {
            ModLog.Line("COL-WARN", "przypomnienie przed miejscem bez powrotu (l17.nr_pumpkins): gra o strój do kolekcji niewygrana");
            SceneBeats.Once("l17.nr_pumpkins", S("nr.pumpkins"), maxReturns: 1);
        }
    }

    internal bool NoReturnDue => (_p.Usable(Location17Paths.Button) || _p.Usable(Location17Paths.ButtonMoved)) && _p.PassageOpen;

    private void SeenTick()
    {
        if (SceneBeats.HasFired("l17.pz_seen") || Active) return;
        Target t = null;
        foreach (var x in Targets.All)
            if (x.Kind == TargetKind.Interactive && x.Path != null && x.Path.EndsWith(Location17Paths.Pumpkins, StringComparison.Ordinal)) { t = x; break; }
        if (t == null) return;
        var feet = WorldRefs.FeetOrZero;
        string text;
        try { text = F("pz.seen", Geo.Meters(t.FlatDistance(feet)), Geo.HourAt(Geo.HourOf(feet, t.Center, Look.Yaw))); }
        catch { text = F("pz.seen", string.Empty, string.Empty); }
        ModLog.Line("COL-SEEN", $"gra o strój do kolekcji na liście w pomieszczeniu {Targets.PlayerRoom ?? "-"}");
        SceneBeats.Once("l17.pz_seen", text, maxReturns: 1);
    }

    private static void Say(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Speech.Say(text, interrupt: true, context: "pumpkins", allowRepeat: true, maxReturns: 0);
        History.Add(text);
    }

    private bool _auto, _autoWhenReady;
    private float _autoAskAt = -1f;
    private int _autoClicks, _autoBefore = -1;

    private string AutoRequest()
    {
        if (Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Never) return S("pz.auto_never");
        if (!Playing) return S("pz.wait_start");
        if (_auto) return S("pz.auto_running");
        if (_autoAskAt > 0f && Now - _autoAskAt < 10f)
        {
            _autoAskAt = -1f;
            return StartAuto("Shift z Enterem dwa razy");
        }
        _autoAskAt = Now;
        ModLog.Line("PUMPKINS-AUTO", "pierwsze Shift z Enterem: czekam na drugie (10 s)");
        return S("pz.auto_ask");
    }

    internal string StartAuto(string why)
    {
        _auto = true;
        AutoUsed = true;
        _autoClicks = 0;
        _autoBefore = -1;
        ModLog.Line("PUMPKINS-AUTO", $"automat dyń rusza ({why}); świecą {TestTimeClick} z 5");
        return S("pz.auto_go");
    }

    private void StopAuto(string why)
    {
        if (!_auto) return;
        _auto = false;
        ModLog.Line("PUMPKINS-AUTO", $"automat dyń zatrzymany ({why})");
    }

    private void AutoTick(Location17_PumpkinClicker c)
    {
        if (!_auto || !Playing || _inClick || InClickAnim || _pendingIdx >= 0) return;
        if (Safe(() => c.win, false)) { _auto = false; return; }
        int t = Safe(() => c.timeClick, -1);
        if ((_autoBefore >= 0 && t != _autoBefore + 1) || _autoClicks >= 12)
        {
            StopAuto($"licznik gry {t} po kliknięciu przy {_autoBefore}, kliknięć {_autoClicks}");
            Say(S("pz.auto_failed"));
            return;
        }
        int next = PumpkinsCore.AutoNext(Order(), t);
        if (next < 0) { StopAuto($"brak następnej dyni w kolejności gry (licznik {t})"); Say(S("pz.auto_failed")); return; }
        if (ClickIndex(next, "automat"))
        {
            _autoClicks++;
            _autoBefore = t;
        }
    }
}
#endif
