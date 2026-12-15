#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;
using V2 = System.Numerics.Vector2;

namespace MiSideAccess.Scenes.Location11;

internal sealed class Location11Lines : IMinigame
{
    private readonly Location11Profile _p;

    public Location11Lines(Location11Profile p) { _p = p; }

    public string Id => "linie";
    public bool KeepsWalkFamily => true;
    public string HoldSentence => S(Mode == AutoMode.Never ? "ln.hold_noauto" : "ln.hold");
    public string Controls => F(Mode == AutoMode.Never ? "ln.controls_noauto" : "ln.controls", _grid?.N ?? 7);
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    private static string S(string key) => Location11Strings.Get(key);
    private static string F(string key, params object[] a) => Location11Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;
    private const int Levels = 3;

    private Location11_GameLinesMain _main;
    private float _findAt = float.NegativeInfinity;

    internal Location11_GameLinesMain Main
    {
        get
        {
            if (_main != null && WorldRefs.Alive(_main) && Playing(_main)) return _main;
            _main = null;
            if (Now - _findAt < 0.3f) return null;
            _findAt = Now;
            var f = WorldRefs.FeetOrZero;
            if (f.x < 8f || f.x > 34f || f.z > -110f || f.z < -142f) return null;
            for (int t = 1; t <= 2; t++)
            {
                var m = _p.LinesOf(t);
                if (m != null && Playing(m)) { _main = m; break; }
            }
            return _main;
        }
    }

    private static bool Playing(Location11_GameLinesMain m)
    {
        try { return m.play && m.gameObject.activeInHierarchy; } catch { return false; }
    }

    public bool Active => Main != null;

    internal int Terminal
    {
        get
        {
            var m = Main;
            try { return m != null && m.transform.position.y > 3f ? 2 : 1; } catch { return 1; }
        }
    }

    internal static List<Vector2> Points(Location11_GameLinesMain m, int level)
    {
        var res = new List<Vector2>();
        try
        {
            var lv = m.levelsGame[level < 0 ? m.level : level];
            var p = lv.points;
            for (int i = 0; i < p.Length; i++) res.Add(p[i]);
        }
        catch { }
        return res;
    }

    internal List<Vector2> Points(Location11_GameLinesMain m) => Points(m, -1);

    internal List<(Vector2 A, Vector2 B)> Blocks(Location11_GameLinesMain m)
    {
        var w = BlocksFromObjects(m);
        if (w != null) return w;
        return BlocksFromData(m, -1);
    }

    internal static List<(Vector2 A, Vector2 B)> BlocksFromData(Location11_GameLinesMain m, int level)
    {
        var res = new List<(Vector2, Vector2)>();
        try
        {
            var lv = m.levelsGame[level < 0 ? m.level : level];
            var b = lv.linesBlock;
            if (b == null) return res;
            for (int i = 0; i < b.Length; i++) res.Add((new Vector2(b[i].x * 2000f, b[i].y * 2000f), new Vector2(b[i].z * 2000f, b[i].w * 2000f)));
        }
        catch { }
        return res;
    }

    private int _blocksLogLevel = -1;

    internal List<(Vector2 A, Vector2 B)> BlocksFromObjects(Location11_GameLinesMain m)
    {
        try
        {
            var objs = m.linesBlock;
            if (objs == null) return null;
            int lvl = -1;
            try { lvl = m.level; } catch { }
            if (objs.Count == 0) return BlocksFromData(m, -1).Count == 0 ? new List<(Vector2, Vector2)>() : null;
            if (!ScreenMap(m, out var parent, out float scale, out var offset, out _)) return null;
            Vector2 Map(Vector3 world)
            {
                var l = parent.InverseTransformPoint(world);
                return new Vector2(l.x, l.y) * scale + offset;
            }
            var res = new List<(Vector2, Vector2)>();
            for (int i = 0; i < objs.Count; i++)
            {
                var o = objs[i];
                if (o == null || !o.activeInHierarchy) continue;
                var lr = o.GetComponent<LineRenderer>();
                if (lr == null || lr.positionCount < 2) continue;
                Vector3 a = lr.GetPosition(0), b = lr.GetPosition(1);
                if (!lr.useWorldSpace) { a = lr.transform.TransformPoint(a); b = lr.transform.TransformPoint(b); }
                res.Add((Map(a), Map(b)));
            }
            if (res.Count == 0) return null;
            if (lvl != _blocksLogLevel)
            {
                _blocksLogLevel = lvl;
                string Fmt(List<(Vector2 A, Vector2 B)> l) => string.Join("; ", l.Select(x => FormattableString.Invariant($"({x.A.x:F0},{x.A.y:F0})-({x.B.x:F0},{x.B.y:F0})")));
                ModLog.Line("LINES", FormattableString.Invariant($"przegrody poziomu {lvl + 1}: z obiektów gry {Fmt(res)}; z danych ×2000 {Fmt(BlocksFromData(m, -1))}; skala {scale:F3}"));
            }
            return res;
        }
        catch { return null; }
    }

    private static bool ScreenMap(Location11_GameLinesMain m, out Transform parent, out float scale, out Vector2 offset, out float z)
    {
        parent = null; scale = 1f; offset = Vector2.zero; z = 0f;
        var data = Points(m, -1);
        var objs = m.points;
        if (objs == null || objs.Count == 0 || data.Count == 0) return false;
        var g0 = objs[0];
        if (g0 == null) return false;
        var par = g0.transform.parent;
        if (par == null) return false;
        parent = par;
        Vector3 Local(int i) => par.InverseTransformPoint(objs[i].transform.position);
        var a0 = Local(0);
        z = a0.z;
        int j = -1;
        float best = 0f;
        for (int i = 1; i < Math.Min(objs.Count, data.Count); i++)
        {
            float d = (data[i] - data[0]).magnitude;
            if (d > best) { best = d; j = i; }
        }
        if (j > 0)
        {
            var aj = Local(j);
            float la = (new Vector2(aj.x, aj.y) - new Vector2(a0.x, a0.y)).magnitude;
            if (la > 1e-5f) scale = best / la;
        }
        offset = data[0] - new Vector2(a0.x, a0.y) * scale;
        return true;
    }

    private Transform _mapParent;
    private float _mapScale = 1f, _mapZ;
    private Vector2 _mapOffset;
    private int _mapKey = -1;

    internal Vector3? BoardToWorld(Location11_GameLinesMain m, V2 b)
    {
        int key = -1;
        try { key = Terminal * 100 + m.level; } catch { }
        if (_mapParent == null || key != _mapKey)
        {
            if (!ScreenMap(m, out var par, out float sc, out var off, out float z)) return null;
            _mapParent = par; _mapScale = sc; _mapOffset = off; _mapZ = z; _mapKey = key;
        }
        try
        {
            float s = Math.Abs(_mapScale) < 1e-6f ? 1f : _mapScale;
            return _mapParent.TransformPoint(new Vector3((b.X - _mapOffset.x) / s, (b.Y - _mapOffset.y) / s, _mapZ));
        }
        catch { _mapParent = null; return null; }
    }

    private static V2 V(Vector2 v) => new(v.x, v.y);

    private LinesBoard _board;
    private LinesGrid _grid;
    private int _boardKey = -1, _gridTerminal = -1;
    private bool _boardFromObjects;
    private List<int> _solution;

    internal LinesBoard CurrentBoard => _board;
    internal LinesGrid Grid => _grid;

    private LinesBoard Board(Location11_GameLinesMain m)
    {
        int level = 0;
        try { level = m.level; } catch { }
        int key = Terminal * 100 + level;
        if (_board != null && key == _boardKey && _boardFromObjects) return _board;
        var objs = BlocksFromObjects(m);
        if (_board != null && key == _boardKey && objs == null) return _board;
        var pts = Points(m).Select(V).ToList();
        if (pts.Count == 0) return _board;
        var blocks = (objs ?? BlocksFromData(m, -1)).Select(x => (V(x.A), V(x.B))).ToList();
        _board = new LinesBoard(pts, blocks);
        _boardKey = key;
        _boardFromObjects = objs != null;
        _solution = null;
        if (_grid == null || _gridTerminal != Terminal)
        {
            var all = new List<(V2[], (V2, V2)[])>();
            try
            {
                for (int l = 0; l < m.levelsGame.Length; l++)
                    all.Add((Points(m, l).Select(V).ToArray(), BlocksFromData(m, l).Select(x => (V(x.A), V(x.B))).ToArray()));
            }
            catch { }
            if (all.Count == 0) all.Add((_board.P, _board.Blocks));
            _grid = new LinesGrid(LinesGrid.ChooseN(all));
            _gridTerminal = Terminal;
            ModLog.Line("LINES", $"terminal {Terminal}: siatka {_grid.N} na {_grid.N}");
        }
        ModLog.Line("LINES", $"plansza poziomu {level + 1}: punktów {_board.Count}, przegród {_board.Blocks.Length} ({(_boardFromObjects ? "z obiektów gry" : "z danych poziomu")})");
        return _board;
    }

    internal static bool LineOn(Location11_GameLinesMain m)
    {
        try { return m.hold; } catch { return false; }
    }

    internal List<bool> Taken(Location11_GameLinesMain m)
    {
        var res = new List<bool>();
        try
        {
            var t = m.pointsTake;
            for (int i = 0; i < t.Count; i++) res.Add(t[i]);
            if (res.Count > 0 && m.hold) res[0] = true;
        }
        catch { }
        return res;
    }

    private static bool AllTaken(Location11_GameLinesMain m)
    {
        try
        {
            var t = m.pointsTake;
            if (t == null || t.Count < 2) return false;
            for (int i = 1; i < t.Count; i++) if (!t[i]) return false;
            return true;
        }
        catch { return false; }
    }

    private readonly List<int> _tracked = new();

    internal List<int> GamePath(Location11_GameLinesMain m)
    {
        var res = new List<int>();
        if (!LineOn(m)) { _tracked.Clear(); return res; }
        int last = -1;
        try { last = m.pointLastTake; } catch { }
        if (_tracked.Count == 0) _tracked.Add(0);
        if (last >= 0 && !_tracked.Contains(last)) _tracked.Add(last);
        try
        {
            var objs = m.points;
            var lr = m.lineRenderer;
            int count = lr.positionCount;
            var pw = new List<Vector3>();
            for (int i = 0; i < objs.Count; i++) pw.Add(objs[i] != null ? objs[i].transform.position : new Vector3(1e6f, 1e6f, 1e6f));
            for (int k = 0; k < count - 1; k++)
            {
                var p = lr.GetPosition(k);
                int best = -1;
                float bd = 0.003f;
                for (int i = 0; i < pw.Count; i++)
                {
                    float d = Vector3.Distance(p, pw[i]);
                    if (d < bd) { bd = d; best = i; }
                }
                if (best >= 0 && !res.Contains(best)) res.Add(best);
            }
            if (last >= 0 && !res.Contains(last)) res.Add(last);
            var taken = Taken(m);
            int n = taken.Count(x => x);
            if (res.Count == n && res.Count > 0 && res[0] == 0 && res.All(i => i < taken.Count && taken[i])) return res;
        }
        catch { }
        return new List<int>(_tracked);
    }

    private sealed class GameView : ILinesGame
    {
        public Location11_GameLinesMain M;
        public Location11Lines L;

        public bool Hold { get { try { return M.hold; } catch { return false; } } }
        public bool Blocked { get { try { return M.blockNow; } catch { return false; } } }
        public int Last { get { try { return M.pointLastTake; } catch { return -1; } } }

        public bool IsTaken(int i)
        {
            try
            {
                if (i == 0) return M.hold;
                var t = M.pointsTake;
                return i > 0 && i < t.Count && t[i];
            }
            catch { return false; }
        }

        public bool Pause { get { try { return M.timeNext > 0f || !M.play; } catch { return true; } } }
        public bool Button => LinesInputBridge.Held;

        public void Cursor(V2 board)
        {
            var w = L.BoardToWorld(M, board);
            if (!w.HasValue) return;
            LinesInputBridge.Driving = true;
            LinesInputBridge.CursorWorld = w.Value;
        }

        public void Press()
        {
            LinesInputBridge.Press();
            ModLog.Line("LINES", "przycisk w dół");
        }

        public void Release()
        {
            if (!LinesInputBridge.Driving)
            {
                int last = Last;
                var b = L._board;
                if (b != null && last >= 0 && last < b.Count) Cursor(b.P[last]);
            }
            bool held = LinesInputBridge.Held;
            LinesInputBridge.ForceRelease();
            ModLog.Line("LINES", held ? "przycisk w górę" : "przycisk w górę (mod go nie trzymał, a linia gry trwa)");
        }
    }

    private readonly LinesDriver _drv = new();
    private readonly GameView _view = new();
    private int _gc, _gr;
    private int _level = -1;
    private bool _levelDone, _wasHold;
    private string _seq;
    private int _userTarget = -1;
    private List<int> _pathBefore = new();
    private float _expectGone;
    private float _autoAskAt = -10f, _autoCheckAt = -1f;
    private int _autoTries, _autoLevel = -1;

    private const float AutoConfirmWindow = 10f;

    private IntPtr _suspendedOn;

    internal int Moves { get; private set; }
    internal int AutoSolved { get; private set; }
    internal int Undos { get; private set; }
    internal int Returns { get; private set; }
    internal int LevelIndex => _level;
    internal bool LevelDone => _levelDone;
    internal bool DriverBusy => _drv.Busy;
    internal bool CursorMoving => _drv.Busy;
    internal (int C, int R) GridCursor => (_gc, _gr);

    internal int Selected
    {
        get
        {
            if (_board == null || _grid == null) return -1;
            for (int i = 0; i < _board.Count; i++) if (_grid.CellOf(_board.P[i]) == (_gc, _gr)) return i;
            return -1;
        }
    }

    internal enum AutoMode { OnDemand, Always, Never }

    internal static AutoMode Mode
    {
        get
        {
            string v;
            try { v = Settings.LinesAutoSolve?.Value ?? string.Empty; } catch { v = string.Empty; }
            v = new string(v.Trim().ToLowerInvariant().Where(char.IsLetter).ToArray()).Replace('ż', 'z').Replace('ą', 'a').Replace('ę', 'e');
            if (v is "zawsze" or "always") return AutoMode.Always;
            if (v is "nigdy" or "never" or "wylaczony" or "off") return AutoMode.Never;
            return AutoMode.OnDemand;
        }
    }

    public void OnStart()
    {
        _level = -1;
        _levelDone = false;
        _wasHold = false;
        _seq = null;
        _drv.Clear();
        _drv.Events.Clear();
        _tracked.Clear();
        _autoTries = 0;
        _autoLevel = -1;
        _autoCheckAt = -1f;
        _mapParent = null;
        _board = null;
        _boardKey = -1;
        LinesInputBridge.EnsureInput();
        ModLog.Line("LINES", $"terminal {Terminal}: łamigłówka na ekranie; automat: {Mode}");
    }

    public void OnStop()
    {
        _drv.Clear();
        var m = _main;
        bool alive = false, line = false;
        try { alive = m != null && WorldRefs.Alive(m) && Playing(m); line = alive && LineOn(m); } catch { }
        if (alive && (line || LinesInputBridge.Held))
        {
            try { _suspendedOn = m.Pointer; } catch { _suspendedOn = IntPtr.Zero; }
            ModLog.Line("LINES", $"łamigłówka przerwana, terminal na ekranie: linia według gry {(line ? "trwa" : "nie trwa")}; przycisk moda {(LinesInputBridge.Held ? "wciśnięty" : "puszczony")} i kursor moda zostają do powrotu");
            return;
        }
        _suspendedOn = alive ? SafePtr(m) : IntPtr.Zero;
        LinesInputBridge.ReleaseInput();
        _grid = null;
        _gridTerminal = -1;
        ModLog.Line("LINES", "łamigłówka zamknięta");
    }

    private static IntPtr SafePtr(Location11_GameLinesMain m)
    {
        try { return m.Pointer; } catch { return IntPtr.Zero; }
    }

    public void Tick()
    {
        var m = Main;
        if (m == null) return;
        _view.M = m;
        _view.L = this;
        int level = 0;
        try { level = m.level; } catch { }
        if (level != _level) OnLevel(m, level);
        var board = Board(m);
        if (board == null || board.Count == 0) return;
        _drv.Tick(_view, board, Now);
        HandleEvents(m, board);
        Watch(m, board);
        Navigate(m, board);
        Automat(m, board);
    }

    private void OnLevel(Location11_GameLinesMain m, int level)
    {
        bool first = _level < 0;
        if (!first && !_levelDone) Say(F("ln.level_done", _level + 1), "ln-result");
        _level = level;
        _levelDone = false;
        _seq = null;
        _autoTries = 0;
        _autoCheckAt = -1f;
        _autoAskAt = -10f;
        _drv.Clear();
        _tracked.Clear();
        if (!first && LinesInputBridge.Held) LinesInputBridge.Release();
        var board = Board(m);
        bool resumed = first && _suspendedOn != IntPtr.Zero && _suspendedOn == SafePtr(m);
        if (first) _suspendedOn = IntPtr.Zero;
        string taken = first ? TakeOver(m, board) : null;
        if (board == null || _grid == null) return;
        bool auto = Mode == AutoMode.Always;
        if (taken != null)
        {
            var path = GamePath(m);
            int end = path.Count > 0 ? path[path.Count - 1] : 0;
            (_gc, _gr) = _grid.CellOf(board.P[end]);
            Say(auto ? LinesText.Level(board, _grid, level, Levels, false, true) : F("ln.resumed", level + 1, Levels, LinesText.Nums(path), end + 1, LinesText.Next(board, path)), "ln-level");
            return;
        }
        (_gc, _gr) = _grid.CellOf(board.P[0]);
        if (resumed && !auto) { Say(F("ln.resumed_off", level + 1, Levels, board.Count), "ln-level"); return; }
        Say(LinesText.Level(board, _grid, level, Levels, first, auto, Mode != AutoMode.Never), "ln-level");
    }

    private string TakeOver(Location11_GameLinesMain m, LinesBoard board)
    {
        if (!LineOn(m))
        {
            if (LinesInputBridge.Held || LinesInputBridge.Driving)
            {
                LinesInputBridge.ResetState();
                ModLog.Line("LINES", "wejście do łamigłówki: linia nie trwa; stan przycisku i kursora moda wyzerowany");
            }
            return null;
        }
        int last = _view.Last;
        bool held = LinesInputBridge.Held;
        LinesInputBridge.Adopt();
        if (board != null && last >= 0 && last < board.Count) _view.Cursor(board.P[last]);
        else LinesInputBridge.Driving = true;
        ModLog.Line("LINES", $"wejście do łamigłówki: linia według gry trwa (koniec w punkcie {last + 1}); mod ją przejmuje: przycisk {(held ? "był wciśnięty" : "wciśnięty bez nowego naciśnięcia")}, kursor na końcu linii");
        return "linia";
    }

    internal string LastLevelText { get; private set; }

    private void Say(string text, string context)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (context == "ln-level") LastLevelText = text;
        ModLog.Line("LINES", $"mówi: {text}");
        Speech.Say(text, interrupt: false, context: context, allowRepeat: true);
        History.Add(text);
    }

    private void SayNav(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("LINES", $"mapa: {text}");
        Speech.SayVerbatim(text, "walk-nav");
        Story.Dialogue3DReader.NoteNarration();
    }

    private static bool CrossHint()
    {
        try { return Settings.LinesCrossHint.Value; } catch { return true; }
    }

    private string NextText(LinesBoard b, Location11_GameLinesMain m) => LinesText.Next(b, GamePath(m));

    private void HandleEvents(Location11_GameLinesMain m, LinesBoard b)
    {
        if (_drv.Events.Count == 0) return;
        var evs = _drv.Events.ToList();
        _drv.Events.Clear();
        foreach (var e in evs)
        {
            ModLog.Line("LINES", $"kierowca: {e.E}{(e.Point >= 0 ? " " + (e.Point + 1) : string.Empty)}{(e.Why != null ? " (" + e.Why + ")" : string.Empty)}; ciąg {_seq ?? "-"}");
            switch (e.E)
            {
                case LinesDriver.Ev.Started:
                    if (_seq == "user") Say(F("ln.started", NextText(b, m)), "ln-result");
                    break;
                case LinesDriver.Ev.Taken:
                    try
                    {
                        var pw = m.points[e.Point].transform.position;
                        ModLog.Line("LINES", FormattableString.Invariant($"punkt {e.Point + 1} złapany według gry; kursor gry {Vector3.Distance(m.positionMouseFix, pw):F4} m od punktu"));
                    }
                    catch { }
                    if (_seq != "user") break;
                    if (AllTaken(m)) break;
                    var path = GamePath(m);
                    if (e.Point != _userTarget) Say(F("ln.taken_way", e.Point + 1), "ln-result");
                    else Say(F("ln.taken", e.Point + 1, path.Count, b.Count, LinesText.Next(b, path)), "ln-result");
                    break;
                case LinesDriver.Ev.Blocked:
                    Returns++;
                    if (_seq == "auto") { AutoFailed("przeszkoda na drodze automatu"); break; }
                    int end = _view.Last;
                    var check = b.Check(_pathBefore, e.Point, out _);
                    Say(F(check == LinesBoard.Move.Self ? "ln.blocked_self" : "ln.blocked", end + 1), "ln-result");
                    break;
                case LinesDriver.Ev.Released:
                    if (_seq == "clear") { Say(S("ln.cleared"), "ln-result"); _seq = null; }
                    break;
                case LinesDriver.Ev.Stuck:
                    if (_seq == "auto") { AutoFailed(e.Why); break; }
                    Say(S("ln.stuck"), "ln-result");
                    _seq = null;
                    break;
                case LinesDriver.Ev.Finished:
                    if (_seq == "undo")
                    {
                        var p = GamePath(m);
                        Undos++;
                        Say(F("ln.undone", (p.Count > 0 ? p[p.Count - 1] : 0) + 1, LinesText.Next(b, p)), "ln-result");
                        _seq = null;
                    }
                    else if (_seq == "auto") _autoCheckAt = Now + 0.6f;
                    else if (_seq == "user") _seq = null;
                    break;
            }
        }
    }

    private void Watch(Location11_GameLinesMain m, LinesBoard b)
    {
        bool hold = LineOn(m);
        if (!_levelDone && AllTaken(m))
        {
            _levelDone = true;
            bool last = _level >= Levels - 1;
            bool auto = _seq == "auto";
            if (auto) AutoSolved++;
            ModLog.Line("LINES", $"poziom {_level + 1} ukończony według gry ({(auto ? "automat" : "gracz")})");
            Say(F(auto ? (last ? "ln.auto_done_last" : "ln.auto_done") : (last ? "ln.all_done" : "ln.level_done"), _level + 1), "ln-result");
            _seq = null;
            _autoCheckAt = -1f;
        }
        if (_wasHold && !hold && !_levelDone && !_drv.Busy && Now > _expectGone)
        {
            ModLog.Line("LINES", "linia zgasła (nie z ruchu moda)");
            Say(S("ln.line_gone"), "ln-result");
        }
        _wasHold = hold;
        GamePath(m);
    }

    private void Navigate(Location11_GameLinesMain m, LinesBoard b)
    {
        if (_grid == null || !Settings.Enabled.Value) return;
        bool shift = Keys.ShiftHeld;
        int dc = 0, dr = 0;
        if (Keys.Pressed(KeyCode.UpArrow)) dr = -1;
        else if (Keys.Pressed(KeyCode.DownArrow)) dr = 1;
        else if (Keys.Pressed(KeyCode.LeftArrow)) dc = -1;
        else if (Keys.Pressed(KeyCode.RightArrow)) dc = 1;
        if (dc != 0 || dr != 0)
        {
            if (shift)
            {
                for (int k = 1; k < _grid.N; k++)
                {
                    int c = _gc + dc * k, r = _gr + dr * k;
                    if (c < 0 || r < 0 || c >= _grid.N || r >= _grid.N) break;
                    if (Enumerable.Range(0, b.Count).Any(i => _grid.CellOf(b.P[i]) == (c, r)))
                    {
                        _gc = c; _gr = r;
                        SayNav(CellNow(m, b));
                        return;
                    }
                }
                SayNav(S(dr != 0 ? "ln.no_point_col" : "ln.no_point_row"));
                return;
            }
            int nc = _gc + dc, nr = _gr + dr;
            if (nc < 0 || nr < 0 || nc >= _grid.N || nr >= _grid.N) { SayNav(S("ln.edge")); return; }
            _gc = nc; _gr = nr;
            SayNav(CellNow(m, b));
            return;
        }
        if (Keys.Pressed(KeyCode.Backspace))
        {
            string r = shift ? ClearLine(m) : Undo(m, b);
            SayNav(r);
        }
    }

    private string CellNow(Location11_GameLinesMain m, LinesBoard b) =>
        LinesText.Cell(b, _grid, _gc, _gr, GamePath(m), LineOn(m), CrossHint());

    private string Undo(Location11_GameLinesMain m, LinesBoard b)
    {
        if (_drv.Busy) return S(_seq == "auto" ? "ln.auto_busy" : "ln.busy");
        var path = GamePath(m);
        if (!LineOn(m) || path.Count <= 1) return S("ln.undo_none");
        var target = path.Take(path.Count - 1).ToList();
        _seq = "undo";
        _expectGone = Now + 5f;
        _drv.Enqueue("cofnięcie", true, LinesDriver.Redraw(target, 0.08f));
        ModLog.Line("LINES", $"Backspace: cofnięcie ostatniego odcinka; linia {LinesText.Nums(path)} -> {LinesText.Nums(target)}");
        return S("ln.undo");
    }

    private string ClearLine(Location11_GameLinesMain m)
    {
        if (_drv.Busy && _seq == "auto") return S("ln.auto_busy");
        if (!LineOn(m) && !LinesInputBridge.Held) return S("ln.not_holding");
        _drv.Clear();
        _seq = "clear";
        _expectGone = Now + 3f;
        _drv.Enqueue("kasowanie", true, new[] { new LinesDriver.Op(LinesDriver.Kind.Release) });
        ModLog.Line("LINES", "Shift z Backspace: kasowanie linii");
        return S("ln.clear");
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        var m = Main;
        if (m == null) return null;
        var b = Board(m);
        if (b == null || b.Count == 0 || _grid == null) return S("ln.wait");
        if (key == Keys.ItemNext || key == Keys.ItemPrev)
        {
            int sel = Selected;
            int n = b.Count;
            int next = sel < 0 ? (key == Keys.ItemNext ? 0 : n - 1) : (sel + (key == Keys.ItemNext ? 1 : -1) + n) % n;
            (_gc, _gr) = _grid.CellOf(b.P[next]);
            return CellNow(m, b);
        }
        if (key == Keys.ItemRead) return CellNow(m, b);
        if (key == Keys.ItemDescribe) return LinesText.Board(b, _grid, _level, Levels, GamePath(m), LineOn(m));
        if (key == Keys.Use)
        {
            if (shift) return AutoKey(m, b);
            return Enter(m, b);
        }
        return null;
    }

    private string Enter(Location11_GameLinesMain m, LinesBoard b)
    {
        if (!LinesInputBridge.InputOk) return S("ln.no_bridge");
        if (_drv.Busy) return S(_seq == "auto" ? "ln.auto_busy" : "ln.busy");
        if (_levelDone) return F("ln.level_done", _level + 1);
        if (!LineOn(m))
        {
            _seq = "user";
            _userTarget = 0;
            _drv.Enqueue("start", false, new[] { new LinesDriver.Op(LinesDriver.Kind.Release), new LinesDriver.Op(LinesDriver.Kind.Start) });
            ModLog.Line("LINES", "Enter: start linii na punkcie 1");
            Moves++;
            return S("ln.start");
        }
        int sel = Selected;
        if (sel < 0) return S("ln.not_point");
        var path = GamePath(m);
        if (path.Count > 0 && path[path.Count - 1] == sel) return S("ln.is_end");
        if (path.Contains(sel)) return F("ln.already", sel + 1);
        _seq = "user";
        _userTarget = sel;
        _pathBefore = path;
        float dist = path.Count > 0 ? V2.Distance(b.P[path[path.Count - 1]], b.P[sel]) : 300f;
        _drv.Enqueue("ruch", false, new[] { new LinesDriver.Op(LinesDriver.Kind.Move, sel, Math.Clamp(dist * 0.001f, 0.15f, 0.4f)) });
        var verdict = b.Check(path, sel, out int over);
        ModLog.Line("LINES", $"Enter: linia do punktu {sel + 1} (reguła moda: {verdict}{(over >= 0 ? ", przez " + (over + 1) : string.Empty)}); linia {LinesText.Nums(path)}");
        Moves++;
        return F("ln.to", sel + 1);
    }

    private string AutoKey(Location11_GameLinesMain m, LinesBoard b)
    {
        if (Mode == AutoMode.Never) return S("ln.auto_off");
        if (_drv.Busy && _seq == "auto") return S("ln.auto_busy");
        if (_levelDone) return F("ln.level_done", _level + 1);
        if (Now - _autoAskAt > AutoConfirmWindow)
        {
            _autoAskAt = Now;
            ModLog.Line("LINES", "Shift z Enterem: pytanie o automat");
            return S("ln.auto_ask");
        }
        _autoAskAt = -10f;
        _autoTries = 0;
        return StartAuto(m, b, "Shift z Enterem, potwierdzone");
    }

    private string StartAuto(Location11_GameLinesMain m, LinesBoard b, string why)
    {
        if (_solution == null)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _solution = b.Solve();
            ModLog.Line("LINES", FormattableString.Invariant($"automat: rozwiązanie {(_solution == null ? "BRAK" : "jest")}, zapas {b.SolvedClear:F0}, węzłów {b.Nodes}, {sw.Elapsed.TotalMilliseconds:F0} ms"));
        }
        _autoLevel = _level;
        if (_solution == null) { _seq = null; return S("ln.auto_none"); }
        _autoTries++;
        _seq = "auto";
        _expectGone = Now + 30f;
        _autoCheckAt = -1f;
        _drv.Clear();
        _drv.Enqueue("automat", true, LinesDriver.Redraw(_solution, _autoTries > 1 ? 0.45f : 0.25f));
        ModLog.Line("LINES", $"automat rusza ({why}), próba {_autoTries}, poziom {_level + 1}");
        return S("ln.auto_go");
    }

    private void AutoFailed(string why)
    {
        ModLog.Line("LINES", $"automat: próba {_autoTries} nieudana ({why})");
        var m = Main;
        var b = m != null ? Board(m) : null;
        if (_autoTries < 2 && m != null && b != null) { StartAuto(m, b, "druga próba, wolniej"); return; }
        _drv.Clear();
        _seq = null;
        _autoCheckAt = -1f;
        Say(S("ln.auto_fail"), "ln-result");
    }

    private void Automat(Location11_GameLinesMain m, LinesBoard b)
    {
        if (_autoCheckAt > 0f && Now > _autoCheckAt && _seq == "auto" && !_levelDone)
        {
            _autoCheckAt = -1f;
            AutoFailed("rysowanie skończone, a gra nie uznała poziomu");
        }
        if (Mode != AutoMode.Always || _levelDone || _autoLevel == _level || _drv.Busy) return;
        if (_view.Pause) return;
        string r = StartAuto(m, b, "ustawienie LinesAutoSolve: zawsze");
        if (r == S("ln.auto_none")) Say(r, "ln-result");
    }

    public string Answer(int n, bool second)
    {
        var m = Main;
        if (m == null) return null;
        var b = Board(m);
        if (b == null || _grid == null) return S("ln.wait");
        var path = GamePath(m);
        bool on = LineOn(m);
        return n switch
        {
            1 => second ? Controls : LinesText.Board(b, _grid, _level, Levels, path, on),
            3 => LinesText.Status(b, _level, Levels, path, on),
            4 => second ? null : (_drv.Busy && _seq == "auto" ? S("ln.auto_go") + " " : string.Empty) + LinesText.Status(b, _level, Levels, path, on),
            _ => null,
        };
    }
}
#endif
