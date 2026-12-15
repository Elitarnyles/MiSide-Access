#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using MiSideAccess.UI;
using UnityEngine;
using UnityEngine.UI;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location14;

internal sealed class Location14Pc : IMinigame
{
    private readonly Location14Profile _p;

    public Location14Pc(Location14Profile p) { _p = p; }

    public string Id => "komputer16";
    private static string S(string key) => Location14Strings.Get(key);
    private static string F(string key, params object[] a) => Location14Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    public string HoldSentence => Cur == Prog.None ? S("pc.wait") : S("pc.hold");
    public string Controls => S("pc.controls");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    internal enum Prog { None, Print, Files, Sliders, Desktop }

    internal int ModHits { get; private set; }
    internal int ModDrops { get; private set; }
    internal int ModSlides { get; private set; }
    internal int ModClicks { get; private set; }
    internal int AutoRuns { get; private set; }
    internal readonly List<string> Programs = new();
    internal bool SnakeOpened { get; private set; }
    internal bool SnakeClosed { get; private set; }
    internal bool HelloClicked { get; private set; }

    public void Reset()
    {
        _g = null;
        _gAt = float.NegativeInfinity;
        _prog = Prog.None;
        _sel = 0;
        _held = null;
        _letterWas = -1;
        _countWas = -1;
        _auto = false;
        _autoAskAt = -1f;
        _autoNext = -1f;
        _readyWas = -1;
        _focusCircle = -1;
        _snakeWas = false;
        _snakeScoreWas = -1;
        _snakeEnd = 0;
        _stopWas = false;
        _screamerAt = -1f;
        ModHits = ModDrops = ModSlides = ModClicks = AutoRuns = 0;
        Programs.Clear();
        SnakeOpened = SnakeClosed = HelloClicked = false;
        _dayIntro.Clear();
    }

    private Location14_PCGames _g;
    private float _gAt = float.NegativeInfinity;

    internal Location14_PCGames G
    {
        get
        {
            if (_g != null && WorldRefs.Alive(_g)) return _g;
            _g = null;
            if (Now - _gAt < 1f) return null;
            _gAt = Now;
            try { _g = _p.O.Go(Location14Profile.PcCanvas)?.GetComponent<Location14_PCGames>(); } catch { }
            return _g;
        }
    }

    public bool Active
    {
        get
        {
            if (!SceneKind.IsEighteenthLocation || _p.Cur != Location14Profile.Stage.Room) return false;
            var g = G;
            try { return g != null && g.gamePlay && g.gameObject.activeInHierarchy; } catch { return false; }
        }
    }

    private Prog Compute()
    {
        var g = G;
        if (g == null) return Prog.None;
        try
        {
            if (!g.gamePlay) return Prog.None;
            if (g.animationMousePlay) return Prog.None;
            int ig = g.indexGame;
            if (g.otherDayActive && g.canMouseMove && !g.animationMousePlay) return Prog.Desktop;
            if (ig == 1 && On(g.windowPrint)) return Prog.Print;
            if (ig == 2 && On(g.windowFiles)) return Prog.Files;
            if (ig == 3 && On(g.windowTree)) return Prog.Sliders;
        }
        catch { }
        return Prog.None;
    }

    private static bool On(GameObject go)
    {
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    private Prog _prog;
    internal Prog Cur => _prog;
    private int Day { get { var g = G; try { return g != null ? g.softGame : 0; } catch { return 0; } } }

    public void OnStart()
    {
        ModLog.Line("PC", $"komputer: praca przy biurku (dzień {Day})");
        if (!SceneBeats.HasFired("l16.pc_intro") && !IsLastDay) Location14Profile.Once("l16.pc_intro", S("pc.intro"));
    }

    public void OnStop()
    {
        ModLog.Line("PC", $"komputer wyłączony; trafień od moda {ModHits}, przełożeń {ModDrops}, ruchów suwaka {ModSlides}, kliknięć {ModClicks}, automatów {AutoRuns}");
        _auto = false;
        _held = null;
        SnakeAuto.Detach();
    }

    public void Tick() { }

    private bool IsLastDay { get { var g = G; try { return g != null && g.otherDayActive; } catch { return false; } } }

    public string Answer(int n, bool second)
    {
        if (n != 1 || second) return null;
        return FullScreen();
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemRead && shift && !alt && SnakeAuto.Attached) return SnakeAuto.Toggle();
        if (key == Keys.Use && shift) return AutoRequest();
        switch (_prog)
        {
            case Prog.Print:
                if (key == Keys.ItemRead || key == Keys.ItemDescribe || key == Keys.Use) return PrintLine();
                return S("pc.hold");
            case Prog.Files: return FilesKey(key);
            case Prog.Sliders: return SlidersKey(key, shift);
            case Prog.Desktop: return DesktopKey(key);
            default: return S("pc.wait");
        }
    }

    private readonly HashSet<string> _dayIntro = new(StringComparer.Ordinal);
    private int _letterWas = -1, _countWas = -1, _readyWas = -1;

    internal void Watch()
    {
        var g = G;
        if (g == null) return;
        ScreamerTick(g);
        var p = Compute();
        if (p != _prog)
        {
            ModLog.Line("PC-PROG", $"{_prog} -> {p} (dzień {Day})");
            _prog = p;
            _sel = 0;
            _held = null;
            _letterWas = _countWas = _readyWas = -1;
            _focusCircle = -1;
            if (p != Prog.None) { Programs.Add(p + "@" + Day); OnProgram(g, p); }
            if ((p == Prog.Print || p == Prog.Files || p == Prog.Sliders) && !_auto && Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Always)
                Say(StartAuto("ustawienie PuzzleAutoSolve: zawsze"));
        }
        try
        {
            switch (_prog)
            {
                case Prog.Print:
                {
                    int idx = g.indexKeyPrintNeed, cnt = g.countNeedText;
                    if (cnt != _countWas || idx != _letterWas)
                    {
                        bool first = _countWas < 0;
                        _countWas = cnt; _letterWas = idx;
                        if (!first && cnt > 0) Fast(S("pc.key" + Math.Clamp(idx, 0, 3)));
                    }
                    break;
                }
                case Prog.Sliders:
                {
                    int ready = CirclesReady(g);
                    if (_readyWas >= 0 && ready > _readyWas) ModLog.Line("PC-CIRCLE", $"kół gotowych {ready} z {Circles(g).Count}");
                    _readyWas = ready;
                    break;
                }
                case Prog.Desktop: DesktopWatch(g); break;
            }
        }
        catch (Exception ex) { ModLog.Verbose("PC", "watch: " + ex.Message); }
        AutoTick(g);
    }

    private void OnProgram(Location14_PCGames g, Prog p)
    {
        bool full = Day <= 1 && _dayIntro.Add(p.ToString());
        if (Day <= 1 || p == Prog.Desktop) _p.Shot("pc-" + p.ToString().ToLowerInvariant());
        string text = null;
        try
        {
            switch (p)
            {
                case Prog.Print:
                {
                    int cnt = g.countNeedText;
                    string letter = S("pc.key" + Math.Clamp(g.indexKeyPrintNeed, 0, 3));
                    text = (full ? F("pc.print_intro", cnt) : F("pc.print_short", cnt)) + " " + letter;
                    break;
                }
                case Prog.Files:
                {
                    var files = Files(g);
                    text = full ? F("pc.files_intro", PlikiForm(files.Count)) : F("pc.files_short", PlikiForm(files.Count));
                    if (files.Count > 0 && files.All(f => f.Good)) { text += " " + S("pc.files_ok"); ModLog.Line("PC-FILES", "wszystkie pliki dobrze od startu"); }
                    break;
                }
                case Prog.Sliders:
                {
                    var cs = Circles(g);
                    int todo = cs.Count(c => !c.Ready);
                    text = full ? F("pc.sliders_intro", KolaForm(todo)) : F("pc.sliders_short", KolaForm(todo));
                    break;
                }
                case Prog.Desktop:
                    text = S("pc.free");
                    break;
            }
        }
        catch { }
        if (text != null) Say(text);
    }

    private static string PlikiForm(int n) => Lang.Count(n, Location14Strings.Get("pc.files_forms"));
    private static string KolaForm(int n) => Lang.Count(n, Location14Strings.Get("pc.sliders_forms"));

    private static void Say(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Speech.Say(text, interrupt: false, context: "pc", allowRepeat: true, maxReturns: 1);
        History.Add(text);
    }

    private static void Fast(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Speech.Say(text, interrupt: true, context: "pc-fast", allowRepeat: true, maxReturns: 0);
    }

    private string FullScreen()
    {
        var g = G;
        if (g == null) return S("pc.hold");
        switch (_prog)
        {
            case Prog.Print: return PrintLine();
            case Prog.Files:
            {
                var files = Files(g);
                int bad = files.Count(f => !f.Good);
                string s = F("pc.files_short", PlikiForm(files.Count)) + " ";
                s += bad == 0 ? S("pc.files_ok") : F("pc.files_bad", bad) + " " + string.Join(" ", Windows(g).Select(w => WindowText(g, w)));
                return s;
            }
            case Prog.Sliders:
            {
                var parts = new List<string>();
                foreach (var (name, sl) in Sliders(g)) parts.Add(F("pc.slider", name, Pct(sl)));
                var cs = Circles(g);
                for (int i = 0; i < cs.Count; i++) parts.Add(CircleText(g, i, cs[i], null));
                return string.Join(" ", parts);
            }
            case Prog.Desktop:
            {
                var items = DesktopItems(g);
                string stop = StopText();
                return (stop != null ? stop + " " : string.Empty) + string.Join("; ", items.Select(i => i.Name)) + ".";
            }
            default: return S("pc.wait");
        }
    }

    private string PrintLine()
    {
        var g = G;
        if (g == null) return S("pc.hold");
        try { return F("pc.print_left", S("pc.key" + Math.Clamp(g.indexKeyPrintNeed, 0, 3)), g.countNeedText); } catch { return S("pc.hold"); }
    }

    private sealed class FileItem { public GameObject Go; public int Color; public int Window; public bool Good; }

    private static readonly int[] WindowColor = { -1, 0, 3, 1, 2 };

    private static Il2CppSystem.Collections.Generic.List<GameObject> ListOf(Location14_PCGames g, int w) => w switch
    {
        1 => g.filesRed,
        2 => g.filesYellow,
        3 => g.filesGreen,
        4 => g.filesBlue,
        _ => null,
    };

    private List<FileItem> Files(Location14_PCGames g)
    {
        var res = new List<FileItem>();
        foreach (int w in new[] { 1, 4, 2, 3 })
        {
            var list = ListOf(g, w);
            if (list == null) continue;
            for (int i = 0; i < list.Count; i++)
            {
                var go = list[i];
                if (go == null) continue;
                int color = -1;
                try { color = go.GetComponent<Location14_PCFiles>()?.indexColor ?? -1; } catch { }
                res.Add(new FileItem { Go = go, Color = color, Window = w, Good = color == WindowColor[w] });
            }
        }
        return res;
    }

    private static int[] Windows(Location14_PCGames g) => new[] { 1, 4, 2, 3 };

    private string WindowText(Location14_PCGames g, int w)
    {
        var files = Files(g).Where(f => f.Window == w).ToList();
        return F("pc.window", S("pc.w" + w), F("pc.window_files", files.Count, files.Count(f => !f.Good)));
    }

    private string FileText(FileItem f) => F("pc.file", S("pc.c" + Math.Clamp(f.Color, 0, 3)), S("pc.w" + f.Window), S(f.Good ? "pc.file_good" : "pc.file_bad"));

    private GameObject _held;
    private int _sel;

    private string FilesKey(KeyCode key)
    {
        var g = G;
        if (g == null) return S("pc.hold");
        if (_held != null)
        {
            var ws = Windows(g);
            if (_sel >= ws.Length) _sel = 0;
            if (key == Keys.ItemNext) { _sel = (_sel + 1) % ws.Length; return WindowText(g, ws[_sel]); }
            if (key == Keys.ItemPrev) { _sel = (_sel - 1 + ws.Length) % ws.Length; return WindowText(g, ws[_sel]); }
            if (key == Keys.ItemRead || key == Keys.ItemDescribe) return WindowText(g, ws[_sel]);
            if (key == Keys.Use) return Drop(g, _held, ws[_sel], "Enter gracza");
            return S("pc.hold");
        }
        var files = Files(g);
        if (files.Count == 0) return S("pc.wait");
        if (_sel >= files.Count) _sel = 0;
        if (key == Keys.ItemNext) { _sel = (_sel + 1) % files.Count; return FileText(files[_sel]); }
        if (key == Keys.ItemPrev) { _sel = (_sel - 1 + files.Count) % files.Count; return FileText(files[_sel]); }
        if (key == Keys.ItemRead || key == Keys.ItemDescribe) return FileText(files[_sel]);
        if (key == Keys.Use)
        {
            var f = files[_sel];
            try { g.FileHold(f.Go); } catch (Exception ex) { ModLog.Line("PC-FILES", $"FileHold: {ex.GetType().Name}"); return S("pc.hold"); }
            _held = f.Go;
            var ws = Windows(g);
            _sel = Array.IndexOf(ws, f.Window);
            if (_sel < 0) _sel = 0;
            ModLog.Line("PC-FILES", $"wzięty plik koloru {f.Color} z okna {f.Window}");
            return F("pc.file_held", S("pc.c" + Math.Clamp(f.Color, 0, 3)));
        }
        return S("pc.hold");
    }

    private string Drop(Location14_PCGames g, GameObject file, int window, string why)
    {
        int color = -1;
        try { color = file.GetComponent<Location14_PCFiles>()?.indexColor ?? -1; } catch { }
        try
        {
            if (g.animationMousePlay) { _held = null; return S("pc.wait"); }
            if (g.fileHold == null || g.fileHold.Pointer != file.Pointer) g.FileHold(file);
            g.windowFileChange = window;
            g.FileUnhold();
            try { g.SoundPlay(g.soundFileDrop); } catch { }
        }
        catch (Exception ex) { ModLog.Line("PC-FILES", $"FileUnhold: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return S("pc.hold"); }
        _held = null;
        _sel = 0;
        ModDrops++;
        ModLog.Line("PC-FILES", $"{why}: plik koloru {color} do okna {window}");
        return F("pc.dropped", S("pc.c" + Math.Clamp(color, 0, 3)), S("pc.w" + window));
    }

    private sealed class Circle { public Location14_PCTreeSphere C; public bool Ready; }

    private static List<(string Name, Slider S)> Sliders(Location14_PCGames g)
    {
        var res = new List<(string, Slider)>();
        try
        {
            if (g.treeSliderComponentX != null) res.Add(("X", g.treeSliderComponentX));
            if (g.treeSliderComponentY != null) res.Add(("Y", g.treeSliderComponentY));
            if (g.treeSliderComponentZ != null) res.Add(("Z", g.treeSliderComponentZ));
        }
        catch { }
        return res;
    }

    private static List<Circle> Circles(Location14_PCGames g)
    {
        var res = new List<Circle>();
        try
        {
            var arr = g.circles;
            if (arr == null) return res;
            for (int i = 0; i < arr.Length; i++)
            {
                var go = arr[i];
                var c = go != null ? go.GetComponent<Location14_PCTreeSphere>() : null;
                if (c == null) continue;
                res.Add(new Circle { C = c, Ready = c.ready });
            }
        }
        catch { }
        return res;
    }

    private static int CirclesReady(Location14_PCGames g) => Circles(g).Count(c => c.Ready);

    private static int Pct(Slider s) { try { return Mathf.RoundToInt(s.value * 100f); } catch { return 0; } }

    private static float Value(Slider s) { try { return s.value; } catch { return 0f; } }

    internal static bool AxisFits(float slider, float circle) => Mathf.Abs(slider - circle) <= 0.4f + 1e-4f;

    private string CircleText(Location14_PCGames g, int i, Circle c, (string Axis, float Before)? moved)
    {
        if (c.Ready) return F("pc.circle_ready", i + 1);
        var sl = Sliders(g);
        float[] v = { 0f, 0f, 0f };
        try { v[0] = c.C.x; v[1] = c.C.y; v[2] = c.C.z; } catch { }
        bool all = true;
        var parts = new List<string>();
        for (int k = 0; k < 3 && k < sl.Count; k++)
        {
            float s = Value(sl[k].S);
            bool fit = AxisFits(s, v[k]);
            all &= fit;
            string ax = sl[k].Name;
            if (!fit && moved.HasValue && moved.Value.Axis == ax)
            {
                float before = Mathf.Abs(moved.Value.Before - v[k]), now = Mathf.Abs(s - v[k]);
                parts.Add(F(now < before ? "pc.axis_closer" : "pc.axis_farther", ax));
            }
            else parts.Add(F(fit ? "pc.axis_ok" : "pc.axis_no", ax));
        }
        if (all) return F("pc.circle_fit", i + 1);
        return F("pc.circle_axes", i + 1, string.Join(", ", parts));
    }

    private int _focusCircle = -1;

    private string SlidersKey(KeyCode key, bool shift)
    {
        var g = G;
        if (g == null) return S("pc.hold");
        var sl = Sliders(g);
        var cs = Circles(g);
        int n = sl.Count + cs.Count;
        if (n == 0) return S("pc.wait");
        if (_sel >= n) _sel = 0;
        string ItemText(int i)
        {
            if (i < sl.Count) return F("pc.slider", sl[i].Name, Pct(sl[i].S));
            int ci = i - sl.Count;
            _focusCircle = ci;
            return CircleText(g, ci, cs[ci], null);
        }
        if (key == Keys.ItemNext) { _sel = (_sel + 1) % n; return ItemText(_sel); }
        if (key == Keys.ItemPrev) { _sel = (_sel - 1 + n) % n; return ItemText(_sel); }
        if (key == Keys.ItemRead || key == Keys.ItemDescribe) return ItemText(_sel);
        if (key == Keys.TurnLeft || key == Keys.TurnRight)
        {
            if (_sel >= sl.Count) return S("pc.no_slider");
            var s = sl[_sel];
            float step = (shift ? 0.01f : 0.05f) * (key == Keys.TurnRight ? 1f : -1f);
            float before = Value(s.S);
            float now = Mathf.Clamp01(Mathf.Round((before + step) * 100f) / 100f);
            SetSlider(s.S, now, "klawisz gracza");
            string res = F("pc.slider", s.Name, Mathf.RoundToInt(now * 100f));
            if (_focusCircle >= 0 && _focusCircle < cs.Count)
            {
                var c = Circles(g)[_focusCircle];
                res += " " + CircleText(g, _focusCircle, c, (s.Name, before));
            }
            return res;
        }
        if (key == Keys.Use)
        {
            if (_sel < sl.Count) return F("pc.slider", sl[_sel].Name, Pct(sl[_sel].S));
            int ci = _sel - sl.Count;
            return ClickCircle(cs[ci], ci, "Enter gracza");
        }
        return S("pc.hold");
    }

    private void SetSlider(Slider s, float v, string why)
    {
        try { s.value = v; ModSlides++; } catch (Exception ex) { ModLog.Line("PC-SLIDER", $"suwak: {ex.GetType().Name}"); }
        ModLog.Line("PC-SLIDER", FormattableString.Invariant($"{why}: suwak na {v:F2}"));
    }

    private string ClickCircle(Circle c, int i, string why)
    {
        if (c.Ready) return F("pc.circle_ready", i + 1);
        bool ready = false;
        try { c.C.OnPointerDown(null); ready = c.C.ready; } catch (Exception ex) { ModLog.Line("PC-CIRCLE", $"kliknięcie koła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModClicks++;
        ModLog.Line("PC-CIRCLE", $"{why}: koło {i + 1} kliknięte, gotowe {ready}");
        return F(ready ? "pc.circle_done" : "pc.circle_not", i + 1);
    }

    private sealed class DeskItem { public string Name; public Button B; public string Kind; }

    private List<DeskItem> DesktopItems(Location14_PCGames g)
    {
        var res = new List<DeskItem>();
        var canvas = _p.O.Go(Location14Profile.PcCanvas);
        if (canvas == null) return res;
        foreach (var win in new[] { "DontWork", "GameSnaker", "GameSecret" })
        {
            var close = canvas.transform.Find(win + "/Window/CloseWindow");
            if (close == null || !close.gameObject.activeInHierarchy) continue;
            var b = close.GetComponent<Button>();
            if (b == null || !b.interactable) continue;
            res.Add(new DeskItem { Name = F("pc.close", WindowTitle(canvas.transform.Find(win + "/Window"))).Trim(), B = b, Kind = "close:" + win });
        }
        var state = new System.Text.StringBuilder();
        bool snake = false;
        try { snake = g.snakerGame != null && g.snakerGame.gameObject.activeInHierarchy; } catch { }
        foreach (var icon in new[] { "Icon HelloGame", "Icon GamePrint", "Icon GameFiles", "Icon Sliders", "Icon GameSnaker" })
        {
            var t = canvas.transform.Find(icon);
            bool active = t != null && t.gameObject.activeInHierarchy;
            Button b = null;
            try { b = t?.GetComponent<Button>(); } catch { }
            bool inter = false, en = false;
            try { inter = b != null && b.interactable; en = b != null && b.enabled; } catch { }
            state.Append(icon).Append(active ? " czynna" : " ukryta").Append(b == null ? ", bez przycisku" : (inter ? ", klikalna" : ", nieklikalna") + (en ? "" : ", wyłączona")).Append("; ");
            if (!active || b == null) continue;
            if (snake && !(inter && en)) continue;
            string name = TextOf(t.Find("Text")) ?? icon;
            res.Add(new DeskItem { Name = F("pc.icon", name), B = b, Kind = icon });
        }
        string st = state.ToString();
        if (st != _deskStateWas) { _deskStateWas = st; ModLog.Line("PC-DESK-ICONS", st); }
        return res;
    }

    private string _deskStateWas;

    private static string TextOf(Transform t)
    {
        if (t == null) return null;
        try
        {
            var tx = t.GetComponent<Text>();
            string s = tx != null ? UiText.Collapse(Location2.Location2Profile.TextOf(tx) ?? string.Empty) : string.Empty;
            return s.Length == 0 ? null : s;
        }
        catch { return null; }
    }

    private static string WindowTitle(Transform win)
    {
        if (win == null) return string.Empty;
        string t = TextOf(win.Find("Text"));
        if (t != null) return t;
        string name = win.parent?.name;
        string icon = name == "GameSnaker" ? "Icon GameSnaker" : name == "GameSecret" ? "Icon HelloGame" : null;
        var root = win.parent?.parent;
        if (icon != null && root != null) return TextOf(root.Find(icon + "/Text")) ?? string.Empty;
        return string.Empty;
    }

    private string StopText()
    {
        var canvas = _p.O.Go(Location14Profile.PcCanvas);
        var w = canvas?.transform.Find("DontWork/Window");
        if (w == null || !w.gameObject.activeInHierarchy) return null;
        string title = TextOf(w.Find("Text")) ?? "STOP!", talk = TextOf(w.Find("Text Talk")) ?? string.Empty;
        if (talk.Length == 0 || string.Equals(talk.Trim(), title.Trim(), StringComparison.OrdinalIgnoreCase)) return F("pc.stop_same", title);
        return F("pc.stop_window", title, talk);
    }

    private string DesktopKey(KeyCode key)
    {
        var g = G;
        if (g == null) return S("pc.hold");
        var items = DesktopItems(g);
        if (items.Count == 0) return S("pc.wait");
        if (_sel >= items.Count) _sel = 0;
        if (key == Keys.ItemNext) { _sel = (_sel + 1) % items.Count; return items[_sel].Name + "."; }
        if (key == Keys.ItemPrev) { _sel = (_sel - 1 + items.Count) % items.Count; return items[_sel].Name + "."; }
        if (key == Keys.ItemRead || key == Keys.ItemDescribe) return items[_sel].Name + ".";
        if (key == Keys.Use) return ClickDesk(items[_sel], "Enter gracza");
        return S("pc.hold");
    }

    private string ClickDesk(DeskItem it, string why)
    {
        try { it.B.onClick.Invoke(); } catch (Exception ex) { ModLog.Line("PC-DESK", $"kliknięcie: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return S("pc.hold"); }
        ModClicks++;
        if (it.Kind == "Icon HelloGame") HelloClicked = true;
        ModLog.Line("PC-DESK", $"{why}: kliknięte {it.Kind}");
        _sel = 0;
        return MinigameHost.Silent;
    }

    private bool _snakeWas, _stopWas;
    private int _snakeScoreWas = -1, _snakeEnd;

    internal int TestSnakeScore => _snakeScoreWas;
    internal int TestSnakeEnd => _snakeEnd;

    private void DesktopWatch(Location14_PCGames g)
    {
        bool stop = StopText() != null;
        if (stop && !_stopWas) Say(StopText());
        _stopWas = stop;
        Location14_PCSnaker sn = null;
        try { sn = g.snakerGame; } catch { }
        bool open = false;
        try { open = sn != null && sn.gameObject.activeInHierarchy; } catch { }
        if (open && !_snakeWas)
        {
            SnakeOpened = true;
            ModLog.Line("PC-SNAKE", "wąż otwarty");
            SnakeAuto.Attach(sn);
            Say(SnakeAuto.Intro());
            _snakeScoreWas = -1;
            _snakeEnd = 0;
        }
        if (!open && _snakeWas)
        {
            SnakeClosed = true;
            int sc = _snakeScoreWas < 0 ? 0 : _snakeScoreWas;
            ModLog.Line("PC-SNAKE", $"wąż zamknięty, wynik {sc}");
            SnakeAuto.Detach();
            Say(F("pc.snake_exit", sc));
        }
        _snakeWas = open;
        if (!open || sn == null) return;
        int score = 0; bool lose = false, win = false;
        try { score = sn.score; lose = sn.lose != null && sn.lose.activeInHierarchy; win = sn.win != null && sn.win.activeInHierarchy; } catch { }
        _snakeScoreWas = score;
        int end = win ? 2 : lose ? 1 : 0;
        if (end != _snakeEnd)
        {
            _snakeEnd = end;
            if (end == 1) { ModLog.Line("PC-SNAKE", $"przegrana, wynik {score}"); Say(F("pc.snake_lose", score)); }
            if (end == 2) { ModLog.Line("PC-SNAKE", $"wygrana, wynik {score}"); Say(F("pc.snake_win", score)); }
        }
    }

    private float _screamerAt = -1f;

    private void ScreamerTick(Location14_PCGames g)
    {
        string clip = Location14Profile.PlayerClip();
        if (clip == null || !clip.Contains("Screamer") || clip.Contains("Back")) return;
        if (_screamerAt < 0f) { _screamerAt = Now; ModLog.Line("L16-BEAT", "straszak: animacja gracza rusza"); }
        float t = Now - _screamerAt;
        if (t >= 0.25f) _p.Shot("straszak-0.3");
        if (t >= 0.9f) _p.Shot("straszak-0.9");
        if (t >= 2.5f) _p.Shot("straszak-2.5");
        if (t >= 4.0f) _p.Shot("straszak-4.0");
        float at = _screamerAt;
        _p.Weight("l16.screamer", S("b.screamer"), () => Now - at < 40f, maxReturns: 1, preempt: true, keyMoment: true, explain: false);
    }

    private bool _auto;
    private float _autoAskAt = -1f, _autoNext = -1f;
    private Prog _autoProg;

    internal string TestAuto(string why) => StartAuto(why);

    private string AutoRequest()
    {
        if (Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Never) return S("pc.auto_never");
        if (_prog == Prog.None || _prog == Prog.Desktop) return S("pc.auto_none");
        if (_autoAskAt > 0f && Now - _autoAskAt < 10f)
        {
            _autoAskAt = -1f;
            return StartAuto("Shift z Enterem dwa razy");
        }
        _autoAskAt = Now;
        ModLog.Line("PC-AUTO", "pierwsze Shift z Enterem: czekam na drugie (10 s)");
        return S("pc.auto_ask");
    }

    private string StartAuto(string why)
    {
        if (_prog == Prog.None || _prog == Prog.Desktop) return S("pc.auto_none");
        _auto = true;
        _autoProg = _prog;
        _autoNext = Now + 0.3f;
        AutoRuns++;
        ModLog.Line("PC-AUTO", $"automat programu rusza ({why}): {_prog}, dzień {Day}");
        return S("pc.auto_go");
    }

    private void AutoTick(Location14_PCGames g)
    {
        if (!_auto) return;
        if (_prog != _autoProg) { _auto = false; ModLog.Line("PC-AUTO", $"automat skończył program {_autoProg}"); return; }
        if (Now < _autoNext) return;
        try
        {
            switch (_prog)
            {
                case Prog.Print:
                    if (g.countNeedText <= 0 || g.animationMousePlay) return;
                    g.ClickKey();
                    try { g.audioKeySpray?.RandomPlayPitch(); } catch { }
                    ModHits++;
                    _autoNext = Now + 0.3f;
                    return;
                case Prog.Files:
                {
                    if (g.animationMousePlay) return;
                    var files = Files(g);
                    var bad = files.FirstOrDefault(f => !f.Good);
                    if (bad != null)
                    {
                        int w = Array.IndexOf(WindowColor, bad.Color);
                        if (w > 0) { Drop(g, bad.Go, w, "automat"); _autoNext = Now + 0.45f; return; }
                    }
                    else if (files.Count > 0)
                    {
                        Drop(g, files[0].Go, files[0].Window, "automat (wszystko dobrze od startu, jedno przełożenie)");
                        _autoNext = Now + 1.5f;
                    }
                    return;
                }
                case Prog.Sliders:
                {
                    var cs = Circles(g);
                    var sl = Sliders(g);
                    int i = cs.FindIndex(c => !c.Ready);
                    if (i < 0 || sl.Count < 3) { _autoNext = Now + 0.5f; return; }
                    var c = cs[i];
                    SetSlider(sl[0].S, c.C.x, "automat");
                    SetSlider(sl[1].S, c.C.y, "automat");
                    SetSlider(sl[2].S, c.C.z, "automat");
                    ClickCircle(c, i, "automat");
                    _autoNext = Now + 0.5f;
                    return;
                }
            }
        }
        catch (Exception ex) { ModLog.Line("PC-AUTO", $"krok automatu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); _autoNext = Now + 1f; }
    }

    internal int TestLetter { get { var g = G; try { return g != null && _prog == Prog.Print && !g.animationMousePlay && g.countNeedText > 0 ? g.indexKeyPrintNeed : -1; } catch { return -1; } } }

    internal (int File, int Window) TestBadFile()
    {
        var g = G;
        if (g == null || _prog != Prog.Files) return (-1, -1);
        var files = Files(g);
        for (int i = 0; i < files.Count; i++)
            if (!files[i].Good) return (i, Array.IndexOf(WindowColor, files[i].Color));
        return files.Count > 0 ? (0, files[0].Window) : (-1, -1);
    }

    internal List<(float X, float Y, float Z, bool Ready)> TestCircles()
    {
        var g = G;
        var res = new List<(float, float, float, bool)>();
        if (g == null) return res;
        foreach (var c in Circles(g)) { try { res.Add((c.C.x, c.C.y, c.C.z, c.Ready)); } catch { } }
        return res;
    }

    internal float[] TestSliderValues()
    {
        var g = G;
        if (g == null) return Array.Empty<float>();
        return Sliders(g).Select(s => Value(s.S)).ToArray();
    }

    internal List<string> TestDesktopNames() { var g = G; return g == null ? new List<string>() : DesktopItems(g).Select(i => i.Name).ToList(); }

    internal bool TestStopOpen => StopText() != null;

    internal int TestSelected => _sel;
    internal bool TestHolding => _held != null;
    internal int TestWindowIndex(int window) => Array.IndexOf(Windows(G), window);
}
#endif
