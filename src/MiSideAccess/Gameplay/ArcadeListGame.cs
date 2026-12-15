#if FULL
using System.Globalization;
using System.Text.RegularExpressions;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;
using L = MiSideAccess.Scenes.Location10.Location10Strings;

namespace MiSideAccess.Gameplay;

public sealed class ArcadeListGame : IMinigame
{
    private readonly Func<MinigamesAutomate> _get;

    public ArcadeListGame(Func<MinigamesAutomate> get) { _get = get; }

    public string Id => "automat-lista";
    public bool KeepsWalkFamily => true;
    public string HoldSentence => S("mm.hold");
    public string Controls => S("mm.controls");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    private static string S(string key) => L.Get(key);

    private static float Now => Time.realtimeSinceStartup;

    private ArcadeMain _main;
    private float _findAt = float.NegativeInfinity;

    internal ArcadeMain Main
    {
        get
        {
            if (_main != null && WorldRefs.Alive(_main)) return _main;
            _main = null;
            if (Now - _findAt < 0.5f) return null;
            _findAt = Now;
            try
            {
                var a = _get();
                var g = a != null && WorldRefs.Alive(a) ? a.game : null;
                if (g != null && WorldRefs.Alive(g)) _main = g.GetComponentInChildren<ArcadeMain>(true);
            }
            catch { _main = null; }
            return _main;
        }
    }

    public bool Active => Main != null;

    internal static ArcadeListGame Current { get; private set; }

    internal sealed class El
    {
        public string Key;
        public ArcadeInteractive I;
        public bool Passive;
    }

    private static readonly (string Name, string Key)[] ByName =
    {
        ("Monitor", "monitor"), ("Window", "window"), ("Button Scanner", "scanner"),
        ("ButtonCorp 1", "emo1"), ("ButtonCorp 2", "emo2"), ("ButtonCorp 3", "emo3"),
        ("ButtonCorp 6", "act1"), ("ButtonCorp 5", "act2"), ("ButtonCorp 4", "act3"),
    };

    private static readonly string[] Order = { "monitor", "window", "scanner", "tape", "pattern", "emo1", "emo2", "emo3", "act1", "act2", "act3", "lever_up", "lever_down", "box" };

    private static bool Live(ArcadeInteractive i)
    {
        try { return i != null && WorldRefs.Alive(i) && i.active && i.gameObject.activeInHierarchy; } catch { return false; }
    }

    private bool Accepts(ArcadeMain m)
    {
        try { return m != null && !m.dontCast && Time.timeScale > 0f && !MenuOpen; } catch { return false; }
    }

    private ArcadeInteractive ByObjectName(ArcadeMain m, string name)
    {
        try
        {
            var all = m.allInteractives;
            if (all == null) return null;
            for (int i = 0; i < all.Length; i++)
            {
                var x = all[i];
                if (x != null && WorldRefs.Alive(x) && x.gameObject.name == name) return x;
            }
        }
        catch { }
        return null;
    }

    internal ArcadeTape Tape
    {
        get
        {
            var m = Main;
            try { var t = m?.tapeInstance; return t != null && WorldRefs.Alive(t) && t.activeInHierarchy ? t.GetComponent<ArcadeTape>() : null; } catch { return null; }
        }
    }

    private ArcadeInteractive TapeI { get { var t = Tape; try { return t?.GetComponent<ArcadeInteractive>(); } catch { return null; } } }

    internal ArcadeBox Box
    {
        get
        {
            var m = Main;
            try { var b = m?.box; return b != null && WorldRefs.Alive(b) && b.activeInHierarchy ? b.GetComponent<ArcadeBox>() : null; } catch { return null; }
        }
    }

    private ArcadeInteractive BoxI { get { var b = Box; try { return b?.GetComponent<ArcadeInteractive>(); } catch { return null; } } }

    private ArcadeSwitch Lever { get { var m = Main; try { return m?.buttonSwitch?.GetComponent<ArcadeSwitch>(); } catch { return null; } } }

    internal List<El> Elements()
    {
        var list = new List<El>();
        var m = Main;
        if (m == null || !Accepts(m)) return list;
        var map = new Dictionary<string, El>(StringComparer.Ordinal);
        foreach (var (name, key) in ByName)
        {
            var i = ByObjectName(m, name);
            if (Live(i)) map[key] = new El { Key = key, I = i };
        }
        var ti = TapeI;
        var tape = Tape;
        bool tapeLive = false;
        try { tapeLive = tape != null && Live(ti) && !tape.positionFinish && !tape.hold; } catch { }
        if (tapeLive) map["tape"] = new El { Key = "tape", I = ti };
        try { if (m.tapeExample != null && m.tapeExample.activeInHierarchy) map["pattern"] = new El { Key = "pattern", Passive = true }; } catch { }
        ArcadeInteractive sw = null;
        try { sw = m.buttonSwitch; } catch { }
        if (Live(sw))
        {
            map["lever_up"] = new El { Key = "lever_up", I = sw };
            bool tut = false;
            try { tut = m.tutorial; } catch { }
            if (!tut) map["lever_down"] = new El { Key = "lever_down", I = sw };
        }
        var bi = BoxI;
        var box = Box;
        bool boxLive = false;
        try { boxLive = box != null && Live(bi) && !box.hold; } catch { }
        if (boxLive) map["box"] = new El { Key = "box", I = bi };
        foreach (var k in Order) if (map.TryGetValue(k, out var e)) list.Add(e);
        return list;
    }

    private static string NameOf(string key) => S("el." + key) ?? key;

    internal bool WaitingClick
    {
        get
        {
            var m = Main;
            if (m == null) return false;
            try
            {
                if (!m.tutorial || m.timeTutorial > 0f || Time.timeScale <= 0f) return false;
                int step = m.stepTutorial, sub = m.stepSubTutorial;
                return (step == 1 && sub >= 1 && sub <= 3) || (step == 3 && sub >= 1 && sub <= 2) || (step == 5 && sub == 1) || (step == 10 && sub >= 1 && sub <= 2);
            }
            catch { return false; }
        }
    }

    private bool ProtoShown(ArcadeMain m)
    {
        try { var a = m.FigureAnimator(); return a != null && a.gameObject.activeInHierarchy; } catch { return false; }
    }

    private bool RedEyes(ArcadeMain m)
    {
        try
        {
            var arr = m.angryObjects;
            if (arr == null) return false;
            for (int i = 0; i < arr.Length; i++) if (arr[i] != null && arr[i].activeInHierarchy) return true;
        }
        catch { }
        return false;
    }

    private bool MitaShown(ArcadeMain m)
    {
        try { var a = m.animMita; return a != null && a.gameObject.activeInHierarchy; } catch { return false; }
    }

    private int Lamps(ArcadeMain m) { try { return m.indexLampProgress; } catch { return 0; } }

    private static readonly Regex Tags = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex Dashes = new(@"(-\s*){3,}", RegexOptions.Compiled);
    private static readonly Regex Num = new(@"\d+[.,]\d+", RegexOptions.Compiled);

    internal static string Clean(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        string s = Tags.Replace(raw, string.Empty);
        s = Dashes.Replace(s, "\n");
        s = Num.Replace(s, mm =>
        {
            string v = mm.Value.Replace(',', '.');
            if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return mm.Value;
            return Lang.Num(Math.Round(d, 2).ToString("0.00", CultureInfo.InvariantCulture));
        });
        var parts = s.Split('\n').Select(p => UiText.Collapse(p)).Where(p => p.Length > 0).ToList();
        var sb = new System.Text.StringBuilder();
        foreach (var p in parts)
        {
            if (sb.Length > 0) sb.Append(sb[sb.Length - 1] is '.' or '!' or '?' or ':' ? " " : ". ");
            sb.Append(p);
        }
        return sb.ToString();
    }

    private static string TextOf(UnityEngine.UI.Text t)
    {
        try { return t != null && WorldRefs.Alive(t) && t.gameObject.activeInHierarchy && t.enabled ? Clean(t.text) : string.Empty; } catch { return string.Empty; }
    }

    internal string MonitorText()
    {
        var m = Main;
        if (m == null) return string.Empty;
        string tip = string.Empty, info = string.Empty;
        try { tip = TextOf(m.textMonitorTip); } catch { }
        try { info = TextOf(m.textInfo); } catch { }
        return string.Join(" ", new[] { tip, info }.Where(x => x.Length > 0));
    }

    private static bool MenuOpen
    {
        get
        {
            try
            {
                foreach (var f in UnityEngine.Object.FindObjectsOfType<MinigamesFastMenu>())
                    if (f != null && f.gameObject.activeInHierarchy && f.enabled) return true;
            }
            catch { }
            return false;
        }
    }

    private string _sel;
    private readonly Dictionary<string, (string Text, float Since, string Said)> _texts = new(StringComparer.Ordinal);
    private int _lamps = -1;
    private bool _proto, _mita, _boxShown;
    private string _hints = string.Empty;
    private float _scanAt;

    private string _act;
    private int _stage;
    private float _actAt;
    private int _actFrame;

    internal static string LastResult { get; private set; }
    internal static int Actions { get; private set; }
    internal static string LastInfo { get; private set; }
    internal static float LastInfoAt { get; private set; } = float.NegativeInfinity;
    internal static int Arrivals { get; private set; }
    internal static int Stands { get; private set; }
    internal static bool LastArriveRed { get; private set; }
    internal static List<string> Hinted { get; private set; } = new();

    public void OnStart()
    {
        Current = this;
        _sel = null;
        _texts.Clear();
        _lamps = -1;
        _proto = _mita = _boxShown = false;
        _hints = string.Empty;
        _act = null;
        ArcadeClickBridge.EnsureInput();
        ModLog.Line("MM", "minigra na ekranie: lista elementów z klawiatury");
        string text = S("mm.enter");
        Speech.Say(text, interrupt: false, context: "minigame", allowRepeat: true, maxReturns: 1, valid: () => Active);
        History.Add(text);
    }

    public void OnStop()
    {
        if (Current == this) Current = null;
        _act = null;
        ModLog.Line("MM", $"minigra zamknięta; kliknięć od moda {ArcadeClickBridge.Clicks}, zatrzymanych kliknięć z lewego Ctrl {ArcadeClickBridge.Blocked}");
        ArcadeClickBridge.ReleaseInput();
    }

    public void Tick()
    {
        var m = Main;
        if (m == null) return;
        TickAction(m);
        if (Now - _scanAt < 0.15f) return;
        _scanAt = Now;
        TickTexts(m);
        TickScene(m);
        if (Config.Settings.DevWalkRun.Value) DumpTexts(m);
    }

    private readonly Dictionary<IntPtr, string> _dumped = new();
    private float _dumpAt = float.NegativeInfinity;

    private void DumpTexts(ArcadeMain m)
    {
        if (Now - _dumpAt < 0.5f) return;
        _dumpAt = Now;
        try
        {
            var root = m.transform.root;
            foreach (var t in root.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (t == null) continue;
                string raw = t.text ?? string.Empty;
                bool on = t.enabled && t.gameObject.activeInHierarchy;
                string sig = (on ? "on " : "off ") + raw;
                if (_dumped.TryGetValue(t.Pointer, out var was) && was == sig) continue;
                _dumped[t.Pointer] = sig;
                if (raw.Length == 0) continue;
                string role = t.Pointer == m.textInfo?.Pointer ? "textInfo" : t.Pointer == m.textMonitorTip?.Pointer ? "textMonitorTip" : t.Pointer == m.textSpeak?.Pointer ? "textSpeak" : t.Pointer == m.textTip?.Pointer ? "textTip" : t.gameObject.name;
                ModLog.Line("MM-TEXT", $"{role} ({(on ? "widoczny" : "ukryty")}): {raw.Replace("\n", " / ").Replace("\r", string.Empty)}");
            }
        }
        catch (Exception ex) { ModLog.Verbose("MM-TEXT", ex.Message); }
    }

    private void Say(string text, string why)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        ModLog.Line("MM", $"{why}: {text}");
        Speech.Say(text, interrupt: false, context: "minigame", allowRepeat: true);
        History.Add(text);
    }

    private void TickTexts(ArcadeMain m)
    {
        UnityEngine.UI.Text speak = null, tip = null, info = null;
        bool frame = false;
        try { speak = m.textSpeak; tip = m.textMonitorTip; info = m.textInfo; frame = m.showDialogue; } catch { }
        Watch("speak", frame ? TextOf(speak) : string.Empty, 0.5f, t => S("mm.speak") is { } f ? string.Format(f, t) + (WaitingClick ? " " + S("mm.click_more") : string.Empty) : t);
        Watch("tip", TextOf(tip), 0.6f, t => L.F("mm.monitor", t) + (WaitingClick ? " " + S("mm.click_more") : string.Empty));
        Watch("info", TextOf(info), 0.9f, t => { LastInfo = t; LastInfoAt = Now; return L.F("mm.monitor", t); });
    }

    private void Watch(string key, string text, float stable, Func<string, string> say)
    {
        if (!_texts.TryGetValue(key, out var e)) e = (string.Empty, Now, string.Empty);
        if (text != e.Text) { _texts[key] = (text, Now, e.Said); return; }
        if (text.Length == 0 || text == e.Said || Now - e.Since < stable) return;
        _texts[key] = (text, e.Since, text);
        Say(say(text), "napis " + key);
    }

    private void TickScene(ArcadeMain m)
    {
        bool proto = ProtoShown(m);
        if (proto && !_proto)
        {
            bool red = RedEyes(m);
            Arrivals++;
            LastArriveRed = red;
            Say(S("mm.arrive") + (red ? " " + S("mm.red") : string.Empty), "prototyp");
        }
        _proto = proto;
        float there = 0f;
        try { there = m.FigureArriveLeft(); } catch { }
        if (proto && there <= 0f && Stands < Arrivals) { Stands = Arrivals; Say(S("mm.stands"), "prototyp stoi"); }
        bool mita = MitaShown(m);
        if (mita && !_mita) Say(S("r.dressed"), "postać za oknem");
        _mita = mita;
        bool boxShown = false;
        try { boxShown = Box != null && Live(BoxI); } catch { }
        if (boxShown && !_boxShown) Say(S("r.box_falls"), "pudło");
        _boxShown = boxShown;
        int lamps = Lamps(m);
        if (_lamps >= 0 && lamps != _lamps) Say(L.F(lamps > _lamps ? "mm.lamp_up" : "mm.lamp_down", lamps), "lampki");
        _lamps = lamps;
        var hinted = new List<string>();
        foreach (var e in Elements())
        {
            try { if (e.I != null && e.I.hint) hinted.Add(e.Key); } catch { }
        }
        Hinted = hinted.Distinct().ToList();
        if (_act != null) return;
        string hk = string.Join(",", Hinted);
        if (hk != _hints)
        {
            var was = new HashSet<string>(_hints.Split(',', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
            _hints = hk;
            var fresh = Hinted.Where(k => !was.Contains(k)).ToList();
            if (fresh.Count > 0) Say(L.F("mm.pulse", string.Join(", ", fresh.Select(k => Lang.Lower(NameOf(k))))), "pulsuje");
        }
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        var m = Main;
        if (m == null) return null;
        if (MenuOpen) return S("mm.menu_open");
        if (key == Keys.Use)
        {
            if (WaitingClick)
            {
                if (ArcadeClickBridge.RequestClick()) { ModLog.Line("MM", "Enter: przewinięcie tekstu"); return S("mm.next"); }
                return S("mm.click_more");
            }
            return Use(m);
        }
        var list = Elements();
        if (key == Keys.ItemNext || key == Keys.ItemPrev)
        {
            if (list.Count == 0) return WaitingClick ? S("mm.click_more") : S("mm.none");
            int i = list.FindIndex(e => e.Key == _sel);
            i = i < 0 ? 0 : (i + (key == Keys.ItemNext ? 1 : -1) + list.Count) % list.Count;
            _sel = list[i].Key;
            return L.F("mm.item", NameOf(_sel), i + 1, list.Count);
        }
        if (key == Keys.ItemRead)
        {
            if (_sel == null) return list.Count == 0 ? S("mm.none") : L.F("mm.item", NameOf(list[0].Key), 1, list.Count);
            bool live = list.Any(e => e.Key == _sel);
            return live ? NameOf(_sel) : L.F("mm.not_now", NameOf(_sel));
        }
        if (key == Keys.ItemDescribe)
        {
            if (_sel == null) return S("mm.none");
            string d = S("eld." + _sel) ?? NameOf(_sel);
            if (_sel == "tape") d += " " + S("mm.view_tape_desk");
            return d;
        }
        return null;
    }

    private string Use(ArcadeMain m)
    {
        var list = Elements();
        if (_sel == null && list.Count > 0) _sel = list[0].Key;
        if (_sel == null) return S("mm.none");
        var e = list.FirstOrDefault(x => x.Key == _sel);
        if (e == null) return L.F("mm.not_now", NameOf(_sel));
        if (e.Passive) return S("eld." + e.Key);
        if (_act != null) return S("mm.busy");
        Actions++;
        _act = e.Key;
        _stage = 0;
        _actAt = Now;
        _actFrame = Time.frameCount;
        ModLog.Line("MM", $"Enter: {e.Key}");
        _moveBefore = MoveNow(m)?.Hash ?? 0;
        try { e.I.Click(); }
        catch (Exception ex) { ModLog.Call("ArcadeInteractive.Click", ex); _act = null; return S("mm.no_reaction"); }
        return e.Key switch
        {
            "scanner" => S(Stands >= Arrivals && Arrivals > 0 ? "r.scan" : "r.scan_empty"),
            _ => null,
        } ?? NameOf(e.Key) + ".";
    }

    private void TickAction(ArcadeMain m)
    {
        if (_act == null) return;
        if (Time.frameCount == _actFrame) return;
        float age = Now - _actAt;
        try
        {
            switch (_act)
            {
                case "tape": TapeStep(m, age); break;
                case "lever_up": case "lever_down": LeverStep(m, age, _act == "lever_up"); break;
                case "box": BoxStep(m, age); break;
                case "monitor": case "window":
                    if (age < 0.3f) return;
                    int pos = 0;
                    try { pos = m.positionCamera; } catch { }
                    Finish(S(pos == 0 ? "r.zoom_out" : "r.zoom_in"));
                    break;
                case "scanner":
                    Finish(null);
                    break;
                case "emo1": case "emo2": case "emo3": EmotionStep(m, age); break;
                case "act1": case "act2": case "act3": MoveStep(m, age); break;
                default: Finish(null); break;
            }
        }
        catch (Exception ex) { ModLog.Call("minigra: czynność " + _act, ex); Finish(S("mm.no_reaction")); }
    }

    private void Finish(string result)
    {
        LastResult = result;
        ModLog.Line("MM", $"skutek {_act}: {result ?? "(bez zdania)"}");
        _act = null;
        if (!string.IsNullOrEmpty(result)) Say(result, "skutek");
    }

    private void TapeStep(ArcadeMain m, float age)
    {
        var tape = Tape;
        if (tape == null) { Finish(S("mm.no_reaction")); return; }
        if (_stage == 0)
        {
            bool hold = false;
            try { hold = tape.hold; } catch { }
            if (!hold) { if (age > 0.6f) Finish(S("mm.no_reaction")); return; }
            var t = tape.transform;
            var p = t.localPosition;
            t.localPosition = new Vector3(0f, p.y, 7.0f);
            _stage = 1;
            _actFrame = Time.frameCount;
            return;
        }
        if (_stage == 1)
        {
            tape.DropTape();
            _stage = 2;
            _actAt = Now;
            return;
        }
        if (Now - _actAt < 0.4f) return;
        bool on = false;
        try { on = tape.positionFinish; } catch { }
        if (!on) { Finish(S("r.tape_back")); return; }
        Finish(S(TapeMatches(m, tape) ? "r.tape_match" : "r.tape_diff"));
    }

    private static bool TapeMatches(ArcadeMain m, ArcadeTape tape)
    {
        string name = null;
        try { name = tape.rend?.material?.mainTexture?.name; } catch { }
        if (string.IsNullOrEmpty(name)) return true;
        try
        {
            var arr = m.tapeTextures;
            if (arr != null)
                for (int i = 0; i < arr.Length; i++)
                    if (arr[i] != null && arr[i].name == name) return false;
        }
        catch { }
        return true;
    }

    private void LeverStep(ArcadeMain m, float age, bool up)
    {
        var sw = Lever;
        if (sw == null) { Finish(S("r.lever_fail")); return; }
        bool held = false;
        try { held = sw.switchHold; } catch { }
        if (_stage == 0)
        {
            if (!held) { if (age > 0.6f) Finish(S("r.lever_fail")); return; }
            var t = sw.transform;
            var p = t.localPosition;
            t.localPosition = new Vector3(p.x, up ? 2.06f : 0.82f, p.z);
            _stage = 1;
            _actAt = Now;
            return;
        }
        if (!held) { Finish(S(up ? "r.lever_up" : "r.lever_down")); return; }
        if (Now - _actAt < 1.0f) return;
        try { sw.DropSwitch(); } catch { }
        Finish(S("r.lever_fail"));
    }

    private void BoxStep(ArcadeMain m, float age)
    {
        var box = Box;
        if (box == null) { Finish(S("r.box_ok")); return; }
        if (_stage == 0)
        {
            bool hold = false;
            try { hold = box.hold; } catch { }
            if (!hold) { if (age > 0.6f) Finish(S("mm.no_reaction")); return; }
            var t = box.transform;
            var p = t.localPosition;
            t.localPosition = new Vector3(0.1f, 1.55f, p.z);
            _stage = 1;
            _actFrame = Time.frameCount;
            return;
        }
        if (_stage == 1)
        {
            box.DropBox();
            _stage = 2;
            _actAt = Now;
            return;
        }
        if (Now - _actAt < 0.5f) return;
        bool again = false;
        try { again = Box != null && Live(BoxI) && !Box.hold; } catch { }
        Finish(S(again ? "r.box_fail" : "r.box_ok"));
    }

    private void EmotionStep(ArcadeMain m, float age)
    {
        string seen = null;
        try
        {
            var arr = m.particlesEmotions;
            if (arr != null)
                for (int i = 0; i < arr.Length; i++)
                {
                    var ps = arr[i];
                    if (ps == null || !ps.isPlaying) continue;
                    if (ps.time > age + 0.15f) continue;
                    string n = ps.gameObject.name;
                    if (n.Contains("Love")) seen = "r.love";
                    else if (n.Contains("Sad")) seen = "r.sad";
                    else if (n.Contains("Shy")) seen = "r.shy";
                    if (seen != null) break;
                }
        }
        catch { }
        if (seen != null && age > 0.15f) { Finish(S(seen)); return; }
        if (age > 1.6f) Finish(S("mm.no_reaction"));
    }

    private static readonly (string State, string Key)[] Moves = { ("1 HandsUp", "r.handsup"), ("2 Rotate", "r.rotate"), ("3 Sit", "r.sit") };

    private static (string Key, int Hash)? MoveNow(ArcadeMain m)
    {
        try
        {
            var a = m.FigureAnimator();
            if (a == null || !a.isActiveAndEnabled) return null;
            var next = a.GetNextAnimatorStateInfo(0);
            var cur = a.GetCurrentAnimatorStateInfo(0);
            foreach (var info in a.IsInTransition(0) ? new[] { next, cur } : new[] { cur })
                foreach (var (state, key) in Moves)
                    if (info.IsName(state)) return (key, info.fullPathHash);
        }
        catch { }
        return null;
    }

    private int _moveBefore;

    private void MoveStep(ArcadeMain m, float age)
    {
        if (age < 0.35f) return;
        var now = MoveNow(m);
        if (now.HasValue && (now.Value.Hash != _moveBefore || age > 1.2f)) { Finish(S(now.Value.Key)); return; }
        if (age > 1.8f) Finish(S("mm.no_reaction"));
    }

    public string Answer(int n, bool second)
    {
        var m = Main;
        if (m == null) return null;
        if (n == 1 && second) return Controls;
        if (n == 1) return View(m);
        if (n == 4)
        {
            string s = L.F("mm.lamps", Lamps(m));
            bool tut = false;
            try { tut = m.tutorial; } catch { }
            if (tut) s += " " + S("mm.tutorial");
            return second ? s + " " + Story.GoalWatcher.Current() : s;
        }
        return null;
    }

    private string View(ArcadeMain m)
    {
        var parts = new List<string>();
        if (ProtoShown(m)) parts.Add(S(RedEyes(m) ? "mm.view_red" : "mm.view_proto"));
        else if (MitaShown(m)) parts.Add(S("mm.view_mita"));
        else parts.Add(S("mm.view_empty"));
        string mon = MonitorText();
        parts.Add(mon.Length > 0 ? L.F("mm.view_monitor", mon) : S("mm.view_monitor_empty"));
        var tape = Tape;
        try { if (tape != null) parts.Add(S(tape.positionFinish ? "mm.view_tape_on" : "mm.view_tape_desk")); } catch { }
        if (Box != null && Live(BoxI)) parts.Add(S("mm.view_box"));
        parts.Add(L.F("mm.lamps", Lamps(m)));
        string speak = string.Empty;
        try { if (m.showDialogue) speak = TextOf(m.textSpeak); } catch { }
        if (speak.Length > 0) parts.Add(speak + (WaitingClick ? " " + S("mm.click_more") : string.Empty));
        return string.Join(" ", parts);
    }

    internal bool Select(string key)
    {
        if (!Elements().Any(e => e.Key == key)) return false;
        _sel = key;
        return true;
    }

    internal bool Busy => _act != null;

    internal bool TutorialTextSaid
    {
        get
        {
            var m = Main;
            if (m == null) return true;
            string cur = string.Empty;
            try { cur = TextOf(m.textTip); } catch { }
            if (cur.Length == 0) return true;
            return _texts.Values.Any(v => v.Said == cur);
        }
    }
    internal string Selected => _sel;
}
#endif
