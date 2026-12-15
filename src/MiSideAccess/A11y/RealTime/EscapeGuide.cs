#if FULL
using System.Globalization;
using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.A11y.RealTime;

public interface IEscapeSequence
{
    string Id { get; }

    bool Armed { get; }

    bool InPlace { get; }

    int Room { get; }

    int ChaseRoom { get; }
    int WindowRoom { get; }

    EscapeLayout Layout { get; }
    EscapeTrack Track { get; }

    int CreatureMode { get; }

    bool CreatureLive(out EscapeCreature c);

    Vector3? CreatureFeet { get; }

    bool CreatureVisible { get; }

    Vector3? CompanionFeet { get; }

    bool Grabbed { get; }
    Interface_KeyHint_Key ReleaseHint { get; }

    ObjectInteractive Door { get; }
    ObjectInteractive Window { get; }

    IReadOnlyList<Transform> GridIgnore { get; }

    string CreatureLabel { get; }

    string ChaseText(bool autoOn) => null;
}

public static class EscapeGuide
{
    private enum Mode { Off, Wait, PreStart, Follow, Transit, Grab, Failed, Done }

    private static Mode _mode = Mode.Off;
    private static IEscapeSequence _seq;
    private static bool _on, _userStopped;
    private static float Now => Time.realtimeSinceStartup;
    private static float GameNow => Time.time;
    private static string T(string key) => Strings.T(key);

    public static int Attempts { get; private set; }
    public static int Failures { get; private set; }
    public static int Reached { get; private set; }
    public static int Plans { get; private set; }
    public static int Releases { get; private set; }
    public static float MaxForecastError { get; private set; }
    public static float AttemptMinClear { get; private set; } = 9f;
    public static float LastReachedAt { get; private set; } = -1f;
    public static string LastEnd { get; private set; }

    public static Func<bool> TestHoldWindow;

    public static bool Active => _on && _seq != null && (_mode == Mode.Follow || _mode == Mode.PreStart || _mode == Mode.Transit || _mode == Mode.Grab);

    public static bool Available => _seq != null && _mode != Mode.Off && _mode != Mode.Done && (_mode != Mode.Wait || _lastCreatureMode == 1);

    public static bool On => _on;

    public static string ModeName => _mode.ToString();

    public static void Reset()
    {
        _mode = Mode.Off;
        _seq = null;
        _on = false;
        _userStopped = false;
        _grid = null;
        _gridBuild = null;
        _eg = null;
        _plan = null;
        _task = null;
        _drovePrev = false;
        _n = 0;
        _startRoom = -1;
        _gridRoomBuilt = false;
        TestHoldWindow = null;
        GoalsSaid.Clear();
    }

    private static readonly HashSet<string> GoalsSaid = new(StringComparer.Ordinal);

    public static bool GoalAlreadySaid(string text)
    {
        if (!Available || string.IsNullOrEmpty(text)) return false;
        return !GoalsSaid.Add(text);
    }

    public static bool SightAllowed(Vector3 at)
    {
        if (!Active || _seq == null) return true;
        try
        {
            var cf = _seq.CreatureFeet;
            if (cf.HasValue && Flat(at, cf.Value.x, cf.Value.z) < 0.8f) return false;
            return _plan != null && NearPath(at, _seq.Layout);
        }
        catch { return true; }
    }

    private static bool Setting()
    {
        try { return Settings.SequenceAutoGuide.Value; } catch { return true; }
    }

    private static bool ReleaseSetting()
    {
#if FULL
        try { return Settings.EscapeReleaseGrab.Value; } catch { return true; }
#else
        return true;
#endif
    }

    private static IEscapeSequence Find()
    {
        try { return SceneProfiles.Current?.Escape; } catch { return null; }
    }

    private sealed class BaseGrid
    {
        public readonly List<float> X = new(), Y = new(), Z = new();
        public readonly List<(int, int)> Edges = new();
    }

    private static BaseGrid _grid;
    private static IEnumerator<bool> _gridBuild;
    private static bool _gridRoomBuilt;
    private const float Sp = 0.25f;
    private static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Collider> _buf;

    private static bool Fits(Vector3 floor, IReadOnlyList<Transform> ignore, float r = 0.25f)
    {
        _buf ??= new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Collider>(32);
        var p1 = new Vector3(floor.x, floor.y + PathPlanner.BodyLow + r, floor.z);
        var p2 = new Vector3(floor.x, floor.y + PathPlanner.BodyHigh - r, floor.z);
        int n;
        try { n = Physics.OverlapCapsuleNonAlloc(p1, p2, r, _buf, PathPlanner.ObstacleMask, QueryTriggerInteraction.Ignore); }
        catch { return PathPlanner.BodyFits(floor, r); }
        var player = WorldRefs.PlayerObject;
        for (int i = 0; i < n; i++)
        {
            var c = _buf[i];
            if (c == null) continue;
            try
            {
                var tr = c.transform;
                if (player != null && tr.IsChildOf(player.transform)) continue;
                bool skip = false;
                if (ignore != null) foreach (var ig in ignore) if (ig != null && tr.IsChildOf(ig)) { skip = true; break; }
                if (skip) continue;
            }
            catch { continue; }
            return false;
        }
        return true;
    }

    private static double GridBudgetMs => _lastCreatureMode == 1 ? 8.0 : 2.0;

    private static IEnumerator<bool> BuildGrid(IEscapeSequence s)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var lay = s.Layout;
        var ignore = s.GridIgnore;
        var g = new BaseGrid();
        int nx = (int)Math.Floor((lay.MaxX - lay.MinX) / Sp) + 1, nz = (int)Math.Floor((lay.MaxZ - lay.MinZ) / Sp) + 1;
        var idx = new int[nx * nz];
        for (int i = 0; i < idx.Length; i++) idx[i] = -1;
        int queries = 0, frames = 1;
        double work = 0;
        float floorY = WorldRefs.FeetOrZero.y;
        try { Physics.SyncTransforms(); } catch { }
        var budget = System.Diagnostics.Stopwatch.StartNew();
        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                float x = lay.MinX + ix * Sp, z = lay.MinZ + iz * Sp;
                var f = PathPlanner.FloorAt(x, z, floorY);
                queries++;
                if (f.HasValue)
                {
                    queries++;
                    if (Fits(new Vector3(x, f.Value, z), ignore))
                    {
                        idx[ix * nz + iz] = g.X.Count;
                        g.X.Add(x); g.Y.Add(f.Value); g.Z.Add(z);
                    }
                }
                if (budget.Elapsed.TotalMilliseconds > GridBudgetMs) { work += budget.Elapsed.TotalMilliseconds; frames++; yield return true; budget.Restart(); }
            }
        }
        for (int ix = 0; ix < nx; ix++)
            for (int iz = 0; iz < nz; iz++)
            {
                int a = idx[ix * nz + iz];
                if (a < 0) continue;
                foreach (var (dx, dz) in new[] { (1, 0), (0, 1), (1, 1), (1, -1) })
                {
                    int jx = ix + dx, jz = iz + dz;
                    if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                    int b = idx[jx * nz + jz];
                    if (b < 0 || Math.Abs(g.Y[a] - g.Y[b]) > 0.3f) continue;
                    var mid = new Vector3((g.X[a] + g.X[b]) * 0.5f, (g.Y[a] + g.Y[b]) * 0.5f, (g.Z[a] + g.Z[b]) * 0.5f);
                    queries++;
                    if (dx != 0 && dz != 0 && !Fits(mid, ignore, 0.24f)) continue;
                    g.Edges.Add((a, b));
                    if (budget.Elapsed.TotalMilliseconds > GridBudgetMs) { work += budget.Elapsed.TotalMilliseconds; frames++; yield return true; budget.Restart(); }
                }
            }
        work += budget.Elapsed.TotalMilliseconds;
        _grid = g;
        ModLog.Line("SEQ-ESC", FormattableString.Invariant($"siatka pokoju gotowa: {g.X.Count} węzłów, {g.Edges.Count} krawędzi, {queries} zapytań, pracy {work:F0} ms, razem {sw.Elapsed.TotalMilliseconds:F0} ms w {frames} klatkach; prostokąt {lay.MinX:F1}..{lay.MaxX:F1} × {lay.MinZ:F1}..{lay.MaxZ:F1}"));
        if (Speech.TestSink) DumpGrid(g);
    }

    private static void DumpGrid(BaseGrid g)
    {
        try
        {
            string dir = Path.Combine(ModLog.BaseDir, "dumps");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"dump-ucieczka-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");
            var adj = new List<int>[g.X.Count];
            for (int i = 0; i < adj.Length; i++) adj[i] = new List<int>();
            foreach (var (a, b) in g.Edges) { adj[a].Add(b); adj[b].Add(a); }
            using var w = new StreamWriter(path);
            w.WriteLine($"# siatka pokoju ucieczki: {g.X.Count} węzłów, odstęp {Sp}");
            for (int i = 0; i < g.X.Count; i++)
                w.WriteLine(FormattableString.Invariant($"{i} {g.X[i]:F3} {g.Y[i]:F3} {g.Z[i]:F3} 0 :{string.Concat(adj[i].Select(j => " " + j.ToString(CultureInfo.InvariantCulture)))}"));
            ModLog.Line("SEQ-ESC", $"siatka zapisana do zrzutu {Path.GetFileName(path)}");
        }
        catch (Exception ex) { ModLog.Line("SEQ-ESC", $"zrzut siatki: {ex.GetType().Name}"); }
    }

    private static EscapeGraph _eg;
    private static int _egWindowCopy = -1;
    private static float _planSpeed = 2.3f;
    private static float _measRun = -1f;

    private static bool EnsureGraph(IEscapeSequence s, int windowCopy)
    {
        if (_grid == null) return false;
        if (_eg != null && _egWindowCopy == windowCopy && Math.Abs(_eg.PlanSpeed - _planSpeed) < 0.01f) return true;
        if (_task != null) return _eg != null && _egWindowCopy == windowCopy;
        _eg = EscapeGraph.Build(_grid.X, _grid.Y, _grid.Z, _grid.Edges, s.Layout, windowCopy, _planSpeed, Sp);
        _egWindowCopy = windowCopy;
        ModLog.Line("SEQ-ESC", FormattableString.Invariant($"graf ucieczki: okno w kopii {windowCopy}, węzłów {_eg.G.Count}, przy oknie {_eg.Goals}, przy drzwiach {_eg.DoorNodes.Count}, po animacji drzwi {(_eg.ArriveNode >= 0 ? $"{_eg.G.X[_eg.ArriveNode]:F2};{_eg.G.Z[_eg.ArriveNode]:F2}" : "-")}, prędkość planu {_planSpeed:F2} m/s"));
        return true;
    }

    private static int _n;
    private static int _startRoom = -1;
    private static int _lastCreatureMode = -1;
    private static float _attemptAt;
    private static bool _introSaid;

    public static void Tick()
    {
        var s = Find();
        bool armed = false;
        try { armed = s != null && s.Armed; } catch { }
        if (!armed)
        {
            if (_seq != null) Stop("koniec miejsca ucieczki");
            return;
        }
        if (_seq != s) { _seq = s; _mode = Mode.Wait; _lastCreatureMode = -1; _on = Setting() && !_userStopped; ModLog.Line("SEQ-ESC", $"miejsce ucieczki: {s.Id}; automat {(_on ? "włączony" : "wyłączony w ustawieniach (Shift z Home go włącza)")}"); }

        bool inPlace = false;
        try { inPlace = s.InPlace; } catch { }
        if (_grid == null && inPlace)
        {
            _gridBuild ??= BuildGrid(s);
            try { if (!_gridBuild.MoveNext()) _gridBuild = null; }
            catch (Exception ex) { ModLog.Line("SEQ-ESC", $"siatka: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); _gridBuild = null; _grid = null; }
        }

        int cm = 0;
        try { cm = s.CreatureMode; } catch { }
        int room = -1;
        try { room = s.Room; } catch { }
        if (cm != _lastCreatureMode)
        {
            int prev = _lastCreatureMode;
            _lastCreatureMode = cm;
            OnCreatureMode(s, prev, cm, room);
        }
        if (_mode == Mode.Follow || _mode == Mode.Transit || _mode == Mode.Grab || _mode == Mode.PreStart) Speech.SequenceOwns = true;

        switch (_mode)
        {
            case Mode.Follow:
            case Mode.Transit:
            case Mode.Grab:
                TickChase(s, room);
                break;
            case Mode.PreStart:
                TickPreStart(s, room);
                break;
        }
        PollTask();
    }

    private static void OnCreatureMode(IEscapeSequence s, int prev, int cm, int room)
    {
        ModLog.Line("SEQ-ESC", $"ścigający: stan {prev} -> {cm} (pokój {room}, tryb automatu {_mode})");
        switch (cm)
        {
            case 1:
                StartChase(s, room);
                break;
            case 2:
                Failures++;
                LastEnd = "porażka";
                if (Setting() && !_on) ModLog.Line("SEQ-ESC", "po porażce automat rusza sam w następnej próbie");
                if (Setting()) { _on = true; _userStopped = false; }
                ModLog.Line("SEQ-ESC", FormattableString.Invariant($"PORAŻKA w próbie {Attempts} po {GameNow - _attemptAt:F2} s; najmniejszy odstęp ciała {AttemptMinClear:F2} m; przejść drzwiami {_n}"));
                ZeroMoves();
                _plan = null;
                _mode = Mode.Failed;
                break;
            case 0:
                if (prev == 2 || prev == 1)
                {
                    _plan = null;
                    _n = 0;
                    if (prev == 2 && Setting()) { _on = true; _userStopped = false; }
                    if (!_on && Setting() && !_userStopped) _on = true;
                    if (_on) { _mode = Mode.PreStart; _preStart = null; _preAt = Now; ModLog.Line("SEQ-ESC", "gra czeka na krok w pas startu; automat rusza sam"); }
                    else _mode = Mode.Wait;
                }
                break;
            case 3:
                if (_mode != Mode.Done) { _mode = Mode.Done; ZeroMoves(); ModLog.Line("SEQ-ESC", $"koniec ucieczki według gry; prób {Attempts}, porażek {Failures}, dojść do okna {Reached}"); }
                break;
        }
    }

    private static void StartChase(IEscapeSequence s, int room)
    {
        Attempts++;
        _attemptAt = GameNow;
        _startRoom = room;
        _n = 0;
        _plan = null;
        AttemptMinClear = 9f;
        _attemptMaxErr = 0f;
        _grabSaid = false;
        _windowClicked = false;
        int windowCopy = room >= s.WindowRoom ? 0 : 1;
        string chase = null;
        if (!_on)
        {
            _mode = Mode.Wait;
            ModLog.Line("SEQ-ESC", $"pościg ruszył w pokoju {room} (próba {Attempts}); automat wyłączony");
            try { chase = s.ChaseText(false); } catch { }
            Say(chase, "esc-auto");
            return;
        }
        try { Locomotion.StopIfMarching("automat ucieczki"); } catch { }
        _mode = Mode.Follow;
        EnsureGraph(s, windowCopy);
        ModLog.Line("SEQ-ESC", $"pościg ruszył w pokoju {room} (próba {Attempts}); okno w kopii {windowCopy}; liczę drogę");
        RequestReplan("start pościgu");
        if (!_introSaid)
        {
            _introSaid = true;
            try { chase = s.ChaseText(true); } catch { }
            Say(string.IsNullOrEmpty(chase) ? T("esc.intro") : chase + " " + T("esc.intro"), "esc-auto");
        }
        else Say(T("esc.start"), "esc-auto");
    }

    private static void Stop(string why)
    {
        ModLog.Line("SEQ-ESC", $"koniec: {why}; prób {Attempts}, porażek {Failures}, dojść do okna {Reached}, planów {Plans}, uwolnień {Releases}, największy błąd prognozy {MaxForecastError:F2} m");
        ZeroMoves();
        _seq = null;
        _mode = Mode.Off;
        _plan = null;
    }

    private static List<int> _preStart;
    private static int _preIdx;
    private static float _preAt;

    private static void TickPreStart(IEscapeSequence s, int room)
    {
        if (!_on) return;
        if (_preStart != null || Now - _preAt < 0.6f) return;
        int windowCopy = room >= s.WindowRoom ? 0 : 1;
        if (!EnsureGraph(s, windowCopy)) return;
        var g = _eg.G;
        var lay = s.Layout;
        var feet = WorldRefs.FeetOrZero;
        int start = _eg.Nearest(feet.x, feet.z, 1.2f, 0);
        int goal = _eg.Nearest(lay.StartX, lay.StartZ, 1.0f, 0);
        if (start < 0 || goal < 0) { ModLog.Line("SEQ-ESC", "pas startu: brak węzła przy graczu albo przy pasie"); _preAt = Now; return; }
        _preStart = GuidePlanner.StaticPath(g, start, n => _eg.CopyOf(n) == 0, n => n == goal);
        _preIdx = 0;
        ModLog.Line("SEQ-ESC", FormattableString.Invariant($"pas startu: droga {_preStart.Count} węzłów od {feet.x:F2};{feet.z:F2} do {g.X[goal]:F2};{g.Z[goal]:F2}"));
        if (_preStart.Count == 0) { _preStart = null; _preAt = Now + 1f; }
    }

    private static GuidePlan _plan;
    private static float _epoch;
    private static float[] _cum;
    private static int _seg;
    private static float _sP;
    private static Task<(GuidePlan Plan, string Note, double Ms)> _task;
    private static float _taskEpoch, _taskT0;
    private static int _taskAttempt;
    private static float _errLogAt;
    private static string _taskWhy, _replanWhy;
    private static float _nextPeriodicAt, _retryAt;
    private static float _lagSince = -1f;
    private static float _attemptMaxErr;
    private static float _checkAt;
    private static float _taskMsEma = 60f;
    private static bool _grabSaid, _windowClicked;
    private static float _grabSeenAt = -1f, _releasedAt = -1f;
    private static Vector3 _companionPlanned = new(float.NaN, 0f, float.NaN);
    private static int _noPath;

    private static float PlanTime => GameNow - _epoch;

    private static void RequestReplan(string why) { if (_replanWhy == null) _replanWhy = why; }

    private static void TickChase(IEscapeSequence s, int room)
    {
        if (!_on) return;
        int n = Math.Max(0, room - _startRoom);
        if (n != _n)
        {
            ModLog.Line("SEQ-ESC", $"przejście drzwiami: pokój {room}, przejść {n}");
            _n = n;
            _arrivedLogged = false;
        }
        bool grabbed = false;
        try { grabbed = s.Grabbed; } catch { }
        if (grabbed)
        {
            if (_mode != Mode.Grab) { _mode = Mode.Grab; _grabSeenAt = -1f; ZeroMoves(); ModLog.Line("SEQ-ESC", FormattableString.Invariant($"chwyt w chwili {PlanTime:F2} s planu")); }
            Interface_KeyHint_Key h = null;
            try { h = s.ReleaseHint; } catch { }
            if (h != null && KeyHintWatcher.VisibleNow(h))
            {
                if (_grabSeenAt < 0f) _grabSeenAt = Now;
                if (ReleaseSetting() && Now - _grabSeenAt > 0.25f && _releasedAt < _grabSeenAt)
                {
                    if (PressRelease(h, "EscapeReleaseGrab")) { Releases++; _releasedAt = Now; if (!_grabSaid) { _grabSaid = true; Say(T("esc.release"), "esc-auto"); } }
                }
            }
            return;
        }
        if (_mode == Mode.Grab)
        {
            if (GameplayGate.Mode != GameplayMode.Walk) return;
            _mode = Mode.Follow;
            _plan = null;
            RequestReplan("po chwycie");
        }
        if (_mode == Mode.Transit)
        {
            if (GameplayGate.Mode != GameplayMode.Walk || Now - _transitAt < 0.3f) return;
            _mode = Mode.Follow;
            var feet = WorldRefs.FeetOrZero;
            var u = Unrolled(feet, s.Layout);
            float d = _eg.ArriveNode >= 0 ? Flat(u, _eg.G.X[_eg.ArriveNode], _eg.G.Z[_eg.ArriveNode]) : -1f;
            ModLog.Line("SEQ-ESC", FormattableString.Invariant($"po animacji drzwi: gracz w świecie {feet.x:F2};{feet.z:F2}, w układzie rozwiniętym {u.x:F2};{u.z:F2}; od węzła po animacji {d:F2} m; chwila planu {PlanTime:F2} s (plan zakładał dojście o {_transitArrive:F2} s)"));
            if (d > 0.35f || PlanTime > _transitArrive + 0.4f) { _plan = null; RequestReplan("po przejściu drzwiami"); }
        }
        if (GameplayGate.Mode != GameplayMode.Walk) return;

        CheckForecast(s);
        TrackClearance(s);
        Vector3? comp = null;
        try { comp = s.CompanionFeet; } catch { }
        if (comp.HasValue && _plan != null && (float.IsNaN(_companionPlanned.x) || Flat(comp.Value, _companionPlanned.x, _companionPlanned.z) > 0.3f) && NearPath(comp.Value, s.Layout))
            RequestReplan("inna postać na drodze");
        if (_plan != null && _replanWhy == null && Now >= _nextPeriodicAt) RequestReplan("co 2,5 s");
        if (_task == null && _replanWhy != null && Now >= _retryAt) StartSearch(s, _replanWhy);
    }

    internal static bool PressRelease(Interface_KeyHint_Key h, string why)
    {
        try
        {
            h.KeyDown();
            ModLog.Line("SEQ-ESC", $"uwolnienie z chwytu: prośba gry o klawisz naciśnięta ({why})");
            return true;
        }
        catch (Exception ex) { ModLog.Call($"Interface_KeyHint_Key.KeyDown ({why})", ex); return false; }
    }

    private static bool NearPath(Vector3 compWorld, EscapeLayout lay)
    {
        if (_plan == null || _eg == null) return false;
        var u = new Vector3(compWorld.x + _n * lay.Dx, 0f, compWorld.z + _n * lay.Dz);
        foreach (var st in _plan.Steps)
            if (Flat(u, _eg.G.X[st.Node], _eg.G.Z[st.Node]) < 0.8f) return true;
        return false;
    }

    private static Vector3 Unrolled(Vector3 world, EscapeLayout lay) => new(world.x + _n * lay.Dx, world.y, world.z + _n * lay.Dz);

    private static void StartSearch(IEscapeSequence s, string why)
    {
        _replanWhy = null;
        _nextPeriodicAt = Now + 2.5f;
        if (!s.CreatureLive(out var live)) { ModLog.Line("SEQ-ESC", "stan ścigającego nieczytelny; czekam"); _replanWhy = why; _retryAt = Now + 0.3f; return; }
        var lay = s.Layout;
        int windowCopy = (_startRoom >= s.WindowRoom ? 0 : 1);
        if (!EnsureGraph(s, windowCopy)) { _replanWhy = why; _retryAt = Now + 0.3f; return; }
        live.RootX += _n * lay.Dx;
        live.RootZ += _n * lay.Dz;
        float epoch = GameNow;
        float latency = Math.Clamp(_taskMsEma * 1.6f / 1000f + 0.06f, 0.1f, 0.5f);
        var feet = WorldRefs.FeetOrZero;
        var u = Unrolled(feet, lay);
        var from = u;
        if (_plan != null && _cum != null)
        {
            float tOld = epoch - _epoch;
            var onPath = PointAt(_sP);
            if (Flat(u, onPath.x, onPath.z) < 0.3f && ArcAt(tOld) - _sP < 0.3f) from = PointAt(Math.Max(_sP, ArcAt(tOld + latency)));
        }
        int copy = _n >= 1 ? 1 : 0;
        int start = _eg.Nearest(from.x, from.z, 0.45f, copy);
        if (start < 0) start = _eg.Nearest(u.x, u.z, 0.6f, copy);
        if (start < 0) start = _eg.Nearest(u.x, u.z, 1.2f, -1);
        if (start < 0) { ModLog.Line("SEQ-ESC", FormattableString.Invariant($"brak węzła przy graczu ({u.x:F2};{u.z:F2}); czekam")); _replanWhy = why; _retryAt = Now + 0.3f; return; }
        bool[] off = null;
        Vector3? comp = null;
        try { comp = s.CompanionFeet; } catch { }
        if (comp.HasValue)
        {
            var cu = Unrolled(comp.Value, lay);
            off = new bool[_eg.G.Count];
            int cnt = 0;
            for (int i = 0; i < off.Length; i++) if (Flat(cu, _eg.G.X[i], _eg.G.Z[i]) < 0.5f) { off[i] = true; cnt++; }
            _companionPlanned = comp.Value;
            if (cnt == 0) off = null;
        }
        else _companionPlanned = new Vector3(float.NaN, 0f, float.NaN);
        var eg = _eg;
        var tr = s.Track;
        float speed = _planSpeed;
        float deadline = lay.Deadline, horizon = lay.Horizon;
        _taskEpoch = epoch;
        _taskT0 = latency;
        _taskWhy = why;
        _taskAttempt = Attempts;
        _task = Task.Run(() =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var f = new EscapeForecast(tr, live, horizon);
            var c = EscapePlanner.Clearance(eg, f);
            var p = EscapePlanner.Plan(eg, c, start, latency, speed, deadline, off, out string note);
            return (p, note, sw.Elapsed.TotalMilliseconds);
        });
        ModLog.Line("SEQ-ESC", FormattableString.Invariant($"liczę drogę ({why}): węzeł {start} ({eg.G.X[start]:F2};{eg.G.Z[start]:F2}, kopia {eg.CopyOf(start)}), gracz {u.x:F2};{u.z:F2} (świat {feet.x:F2};{feet.z:F2}), ścigający {live}, prędkość {speed:F2} m/s, opóźnienie {latency:F2} s{(off != null ? ", inna postać na drodze" : string.Empty)}"));
    }

    private static void PollTask()
    {
        if (_task == null || !_task.IsCompleted) return;
        var task = _task;
        _task = null;
        if (task.IsFaulted) { ModLog.Line("SEQ-ESC", $"szukanie drogi: błąd {task.Exception?.InnerException?.GetType().Name} {ModLog.FirstLine(task.Exception?.InnerException?.Message)}"); _retryAt = Now + 0.5f; RequestReplan("błąd szukania"); return; }
        var (p, note, ms) = task.Result;
        _taskMsEma = _taskMsEma * 0.7f + (float)ms * 0.3f;
        if (_mode != Mode.Follow) return;
        if (_taskAttempt != Attempts) { ModLog.Line("SEQ-ESC", "plan z poprzedniej próby pominięty"); RequestReplan("nowa próba"); return; }
        if (p == null || !p.Ok)
        {
            _noPath++;
            ModLog.Line("SEQ-ESC", $"brak drogi bez dotknięcia ({p?.Why}); szukam dalej (raz {_noPath})");
            if (_noPath == 3) Say(T("esc.searching"), "esc-auto");
            RequestReplan("brak drogi, ponownie");
            _retryAt = Now + 0.3f;
            return;
        }
        _noPath = 0;
        Adopt(p, _taskEpoch, note, ms);
    }

    private static void Adopt(GuidePlan p, float epoch, string note, double ms)
    {
        _plan = p;
        _epoch = epoch;
        Plans++;
        int n = p.Steps.Count;
        _cum = new float[n];
        var g = _eg.G;
        for (int i = 1; i < n; i++)
        {
            int a = p.Steps[i - 1].Node, b = p.Steps[i].Node;
            _cum[i] = _cum[i - 1] + (_eg.IsDoorEdge(a, b) ? 0f : (float)Math.Sqrt((g.X[b] - g.X[a]) * (g.X[b] - g.X[a]) + (g.Z[b] - g.Z[a]) * (g.Z[b] - g.Z[a])));
        }
        _seg = 0;
        _sP = 0f;
        _lagSince = -1f;
        _stuckAt = Now;
        _stuckPos = WorldRefs.FeetOrZero;
        ModLog.Line("SEQ-ESC", $"plan ({_taskWhy}): liczony {ms:F0} ms, {EscapePlanner.Describe(_eg, p)}{(note != null ? "; " + note : string.Empty)}");
    }

    private static void CheckForecast(IEscapeSequence s)
    {
        if (_plan == null || Now - _checkAt < 0.25f) return;
        _checkAt = Now;
        Vector3? cf = null;
        try { cf = s.CreatureFeet; } catch { }
        if (!cf.HasValue || !s.CreatureLive(out var live)) return;
        var tr = s.Track;
        var (x, z, _) = tr.At(live.Local);
        float err = Flat(cf.Value, x + live.RootX, z + live.RootZ);
        if (err > _attemptMaxErr) _attemptMaxErr = err;
        if (err > MaxForecastError) MaxForecastError = err;
        if ((Speech.TestSink && Now - _errLogAt > 2f) || (err > 0.5f && Settings.VerboseLogging.Value && Now - _errLogAt > 1f))
        {
            _errLogAt = Now;
            var feet = WorldRefs.FeetOrZero;
            ModLog.Line("SEQ-ESC", FormattableString.Invariant($"tor a gra: różnica {err:F2} m (oś {live.Local:F2} s, do końca cyklu {live.Timer:F2} s, przestój {live.Pause:F2} s, korzeń {live.RootX:F2};{live.RootZ:F2}, ścigający {cf.Value.x:F2};{cf.Value.z:F2}); gracz {feet.x:F2};{feet.z:F2}, chwila planu {PlanTime:F2} s, bieg {_measRun:F2} m/s"));
        }
    }

    private static void TrackClearance(IEscapeSequence s)
    {
        if (!s.CreatureLive(out var live)) return;
        var feet = WorldRefs.FeetOrZero;
        var box = s.Track.BoxAt(live.Local, live.RootX, live.RootZ);
        float c = box.Distance(feet.x, feet.z) - 0.25f;
        if (c < AttemptMinClear) AttemptMinClear = c;
    }

    private static void Say(string text, string context, bool key = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("SEQ-ESC", $"mówi: {text}");
        if (key) Speech.SayVerbatim(text, context);
        else Speech.Say(text, interrupt: false, context: context, allowRepeat: true, urgent: true);
        History.Add(text);
    }

    private static bool _drovePrev;
    private static float _sitLogAt = float.NegativeInfinity;

    public static int SitCleared { get; private set; }
    private static float _stuckAt;
    private static Vector3 _stuckPos;
    private static float _transitAt, _transitArrive;
    private static bool _arrivedLogged;
    private static float _aimAt = -1f;
    private static string _aimWhat;

    private static void ZeroMoves()
    {
        if (!_drovePrev) return;
        _drovePrev = false;
        var pm = WorldRefs.PlayerMove;
        try { if (pm != null) { pm.moveV = 0; pm.moveH = 0; } } catch { }
    }

    private static float Flat(Vector3 a, float x, float z)
    {
        float dx = a.x - x, dz = a.z - z;
        return (float)Math.Sqrt(dx * dx + dz * dz);
    }

    public static void Drive()
    {
        var pm = WorldRefs.PlayerMove;
        var s = _seq;
        if (!_on || s == null || pm == null || GameplayGate.Mode != GameplayMode.Walk || (_mode != Mode.Follow && _mode != Mode.PreStart))
        {
            ZeroMoves();
            return;
        }
        var feet = WorldRefs.FeetOrZero;
        Vector3? aim = null;
        bool go = false;
        if (_mode == Mode.PreStart) (aim, go) = PreStartCommand(feet);
        else if (_plan != null) (aim, go) = FollowCommand(s, pm, feet);

        try
        {
            if (aim.HasValue && go) pm.rotX = Geo.Norm360(Geo.Bearing(feet, aim.Value));
            pm.moveV = go ? 1 : 0;
            pm.moveH = 0;
            if (go && pm.animationHeadWalkTime == 0f) pm.animationHeadWalkTime = 0.001f;
            if (go && pm.needSit)
            {
                pm.SitNeed(false);
                if (Now - _sitLogAt > 2f) { _sitLogAt = Now; SitCleared++; ModLog.Line("SEQ-ESC", "kucanie z klawisza gry zdjęte: automat prowadzi"); }
            }
            if (go && _mode == Mode.Follow && (pm.needRun || pm.canRun)) { pm.speed = 1.5f; pm.speedAnim = 2f; }
            GameRefs.ResetAfk();
            if (go && _mode == Mode.Follow)
            {
                var v = pm.rb != null ? pm.rb.velocity : Vector3.zero;
                float sp = new Vector2(v.x, v.z).magnitude;
                if (sp > 1.0f) _measRun = _measRun < 0f ? sp : _measRun + (sp - _measRun) * 0.05f;
            }
        }
        catch (Exception ex) { ModLog.Verbose("SEQ-ESC", "drive: " + ex.Message); }
        _drovePrev = true;

        if (go)
        {
            if (Flat(feet, _stuckPos.x, _stuckPos.z) > 0.15f) { _stuckPos = feet; _stuckAt = Now; }
            else if (Now - _stuckAt > 0.8f)
            {
                _stuckAt = Now;
                _stuckPos = feet;
                ModLog.Line("SEQ-ESC", FormattableString.Invariant($"utknięcie w {feet.x:F2};{feet.z:F2} ({_mode}); droga od nowa"));
                if (_mode == Mode.PreStart) _preStart = null; else { _plan = null; RequestReplan("utknięcie"); }
            }
        }
        else { _stuckAt = Now; _stuckPos = feet; }
    }

    private static (Vector3?, bool) PreStartCommand(Vector3 feet)
    {
        if (_preStart == null || _eg == null) return (null, false);
        var g = _eg.G;
        while (_preIdx < _preStart.Count - 1 && Flat(feet, g.X[_preStart[_preIdx]], g.Z[_preStart[_preIdx]]) < 0.3f) _preIdx++;
        int t = _preStart[Math.Min(_preIdx, _preStart.Count - 1)];
        var p = new Vector3(g.X[t], g.Y[t], g.Z[t]);
        if (_preIdx >= _preStart.Count - 1 && Flat(feet, p.x, p.z) < 0.12f) return (null, false);
        return (p, true);
    }

    private static float ArcAt(float t)
    {
        var st = _plan.Steps;
        if (t <= st[0].Depart) return 0f;
        for (int i = 0; i < st.Count - 1; i++)
        {
            if (t <= st[i].Depart) return _cum[i];
            if (t < st[i + 1].Arrive)
            {
                float f = (t - st[i].Depart) / Math.Max(1e-4f, st[i + 1].Arrive - st[i].Depart);
                return _cum[i] + f * (_cum[i + 1] - _cum[i]);
            }
        }
        return _cum[^1];
    }

    private static Vector3 PointAt(float sArc)
    {
        var st = _plan.Steps;
        var g = _eg.G;
        for (int i = 0; i < st.Count - 1; i++)
        {
            if (sArc <= _cum[i + 1] && _cum[i + 1] > _cum[i])
            {
                int a = st[i].Node, b = st[i + 1].Node;
                float f = Math.Clamp((sArc - _cum[i]) / Math.Max(1e-4f, _cum[i + 1] - _cum[i]), 0f, 1f);
                return new Vector3(g.X[a] + f * (g.X[b] - g.X[a]), g.Y[a], g.Z[a] + f * (g.Z[b] - g.Z[a]));
            }
            if (sArc <= _cum[i + 1]) { int a = st[i + 1].Node; return new Vector3(g.X[a], g.Y[a], g.Z[a]); }
        }
        int l = st[^1].Node;
        return new Vector3(g.X[l], g.Y[l], g.Z[l]);
    }

    private static (Vector3?, bool) FollowCommand(IEscapeSequence s, PlayerMove pm, Vector3 feetWorld)
    {
        var st = _plan.Steps;
        var g = _eg.G;
        var lay = s.Layout;
        var feet = Unrolled(feetWorld, lay);
        float t = PlanTime;
        while (_seg < st.Count - 1)
        {
            int a = st[_seg].Node, b = st[_seg + 1].Node;
            if (_eg.IsDoorEdge(a, b))
            {
                if (_eg.CopyOf(_eg.Nearest(feet.x, feet.z, 2f)) == 1) { _seg++; _sP = _cum[_seg]; continue; }
                float toDoor = Flat(feet, g.X[a], g.Z[a]);
                if (toDoor > 0.2f) return (ToWorld(new Vector3(g.X[a], g.Y[a], g.Z[a]), lay), true);
                if (t < st[_seg].Depart - 0.05f) return (null, false);
                ClickDoor(s, pm, st[_seg + 1].Arrive);
                return (null, false);
            }
            float L = _cum[_seg + 1] - _cum[_seg];
            if (L < 1e-4f) { _seg++; continue; }
            float ux = g.X[b] - g.X[a], uz = g.Z[b] - g.Z[a];
            float u = ((feet.x - g.X[a]) * ux + (feet.z - g.Z[a]) * uz) / (L * L);
            float sF0 = ArcAt(t + 0.12f);
            bool nearNext = Flat(feet, g.X[b], g.Z[b]) < 0.15f;
            if (u >= 1f || (nearNext && _cum[_seg + 1] <= sF0 + 1e-3f)) { _seg++; continue; }
            _sP = _cum[_seg] + Math.Clamp(u, 0f, 1f) * L;
            break;
        }
        if (_seg >= st.Count - 1) _sP = _cum[^1];
        float sNow = ArcAt(t), sF = ArcAt(t + 0.12f);
        var onPath = PointAt(_sP);
        float lateral = Flat(feet, onPath.x, onPath.z);
        float lag = sNow - _sP;
        if (_task == null && _replanWhy == null)
        {
            if (lag > 0.45f) { if (_lagSince < 0f) _lagSince = Now; } else _lagSince = -1f;
            if (lag > 0.8f || (_lagSince > 0f && Now - _lagSince > 0.5f)) { _lagSince = -1f; RequestReplan(FormattableString.Invariant($"spóźnienie {lag:F2} m")); }
            else if (lateral > 0.45f) RequestReplan(FormattableString.Invariant($"zboczenie {lateral:F2} m"));
        }
        int last = st[^1].Node;
        if (_seg >= st.Count - 1 && Flat(feet, g.X[last], g.Z[last]) < 0.25f)
        {
            ClickWindow(s, pm);
            return (null, false);
        }
        if (_sP >= sF - 0.03f)
        {
            if (lateral > 0.25f) return (ToWorld(onPath, lay), true);
            return (null, false);
        }
        var carrot = PointAt(Math.Min(_sP + 0.35f, sF + 0.05f));
        if (Flat(feet, carrot.x, carrot.z) < 0.04f) return (null, false);
        return (ToWorld(carrot, lay), true);
    }

    private static Vector3 ToWorld(Vector3 u, EscapeLayout lay) => new(u.x - _n * lay.Dx, u.y, u.z - _n * lay.Dz);

    private static bool GameAllows(PlayerMove pm, ObjectInteractive oi, out string why)
    {
        why = null;
        try
        {
            if (oi == null) { why = "brak"; return false; }
            if (!oi.active) { why = "active=0"; return false; }
            if (!oi.gameObject.activeInHierarchy) { why = "obiekt nieaktywny"; return false; }
            if (pm.animationRun && !oi.ignoryAnimationHand) { why = "animationRun"; return false; }
            if (pm.blockInteractive != 0) { why = "blockInteractive=" + pm.blockInteractive; return false; }
            return true;
        }
        catch (Exception ex) { why = ex.GetType().Name; return false; }
    }

    private static Vector3 CenterOf(ObjectInteractive oi)
    {
        try
        {
            var go = oi.objectInteractive ?? oi.gameObject;
            var c = go.GetComponent<Collider>();
            return c != null ? c.bounds.center : go.transform.position + Vector3.up * 1.2f;
        }
        catch { return WorldRefs.FeetOrZero + Vector3.up * 1.5f; }
    }

    private static bool AimAndClick(PlayerMove pm, ObjectInteractive oi, string what)
    {
        if (oi == null) return false;
        var c = CenterOf(oi);
        if (_aimWhat != what) { _aimWhat = what; _aimAt = Now; }
        Look.AimAt(c);
        bool cast = false;
        try { var want = oi.objectInteractive ?? oi.gameObject; cast = pm.objectCastInteractive != null && want != null && pm.objectCastInteractive.Pointer == want.Pointer; } catch { }
        if (!cast && Now - _aimAt < 0.25f) return false;
        if (!GameAllows(pm, oi, out string why))
        {
            if (Now - _aimAt > 1.5f) { _aimAt = Now; ModLog.Line("SEQ-ESC", $"{what}: gra nie pozwala ({why})"); }
            return false;
        }
        try
        {
            oi.Click();
            GameRefs.ResetAfk();
            ModLog.Line("SEQ-ESC", FormattableString.Invariant($"{what}: ObjectInteractive.Click po zwrocie wzroku ({(cast ? "wzrok gry na celu" : "bez trafienia wzroku gry")}), chwila planu {PlanTime:F2} s"));
            _aimWhat = null;
            return true;
        }
        catch (Exception ex) { ModLog.Call($"ObjectInteractive.Click ({what})", ex); return false; }
    }

    private static void ClickDoor(IEscapeSequence s, PlayerMove pm, float arrive)
    {
        ObjectInteractive door = null;
        try { door = s.Door; } catch { }
        if (door == null) { if (Now - _aimAt > 1.5f) { _aimAt = Now; ModLog.Line("SEQ-ESC", "drzwi wyjścia nieczynne; czekam przy nich"); } return; }
        if (!AimAndClick(pm, door, "drzwi wyjścia")) return;
        _mode = Mode.Transit;
        _transitAt = Now;
        _transitArrive = arrive;
        Say(T("esc.door"), "esc-auto");
    }

    private static void ClickWindow(IEscapeSequence s, PlayerMove pm)
    {
        if (_windowClicked) return;
        bool hold = false;
        try { hold = TestHoldWindow?.Invoke() ?? false; } catch { }
        if (hold)
        {
            _windowClicked = true;
            Reached++;
            LastReachedAt = GameNow - _attemptAt;
            LastEnd = "okno";
            var feet = WorldRefs.FeetOrZero;
            ModLog.Line("SEQ-ESC", FormattableString.Invariant($"DOJŚCIE do okna w próbie {Attempts} po {LastReachedAt:F2} s (test: okno nie klikane); najmniejszy odstęp ciała {AttemptMinClear:F2} m, największy błąd toru {_attemptMaxErr:F2} m, gracz {feet.x:F2};{feet.z:F2}"));
            ZeroMoves();
            _plan = null;
            _mode = Mode.Wait;
            return;
        }
        ObjectInteractive w = null;
        try { w = s.Window; } catch { }
        if (w == null) { if (Now - _aimAt > 1.5f) { _aimAt = Now; ModLog.Line("SEQ-ESC", "okno nieczynne; czekam przy nim"); } return; }
        if (!AimAndClick(pm, w, "okno")) return;
        _windowClicked = true;
        Reached++;
        LastReachedAt = GameNow - _attemptAt;
        LastEnd = "okno";
        ModLog.Line("SEQ-ESC", FormattableString.Invariant($"DOJŚCIE do okna w próbie {Attempts} po {LastReachedAt:F2} s; okno kliknięte; najmniejszy odstęp ciała {AttemptMinClear:F2} m, największy błąd toru {_attemptMaxErr:F2} m, zmierzony bieg {_measRun:F2} m/s"));
        _mode = Mode.Done;
    }

    public static bool HandleKeys(bool shift, bool alt)
    {
        if (!Available) return false;
        if (Input.Keys.Pressed(Input.Keys.ItemRead) && shift && !alt) { Toggle(); return true; }
        if (!_on || !Active) return false;
        Func<KeyCode, bool> K = Input.Keys.Pressed;
        bool action = (K(Input.Keys.ItemRead) && (alt || shift)) || K(Input.Keys.Use) || K(Input.Keys.RemoteUse) || K(Input.Keys.Crouch)
            || K(Input.Keys.TurnLeft) || K(Input.Keys.TurnRight) || K(Input.Keys.TurnBack) || (K(Input.Keys.ItemDescribe) && shift);
        if (action)
        {
            ModLog.Line("WALK-KEY", "działanie w czasie ucieczki: automat prowadzi");
            Speech.SayVerbatim(T("esc.blocked"), "walk-nav");
            return true;
        }
        return false;
    }

    public static void Toggle()
    {
        if (!Available) return;
        if (_on)
        {
            _on = false;
            _userStopped = true;
            ZeroMoves();
            ModLog.Line("SEQ-ESC", "gracz zatrzymał automat (Shift z Home)");
            Say(T("esc.stopped"), "esc-auto", key: true);
        }
        else
        {
            _on = true;
            _userStopped = false;
            int cm = 0;
            try { cm = _seq.CreatureMode; } catch { }
            if (cm == 1) { _mode = Mode.Follow; _plan = null; RequestReplan("gracz wznowił automat"); }
            else if (cm == 0) { _mode = Mode.PreStart; _preStart = null; _preAt = Now; }
            ModLog.Line("SEQ-ESC", "gracz wznowił automat (Shift z Home)");
            Say(T("esc.resumed"), "esc-auto", key: true);
        }
    }

    public static bool Answer(int n, bool second)
    {
        if (n != 4 || second || !Available || !GameplayGate.InWalkFamily) return false;
        var parts = new List<string>();
        string goal = Story.GoalWatcher.Current();
        if (!string.IsNullOrEmpty(goal)) parts.Add(goal);
        parts.Add(T(_on ? (_mode == Mode.PreStart ? "esc.status_start" : "esc.status_on") : "esc.status_off"));
        try
        {
            var cf = _seq.CreatureFeet;
            if (cf.HasValue && _seq.CreatureVisible)
            {
                var feet = WorldRefs.FeetOrZero;
                parts.Add(Strings.T("esc.status_creature", _seq.CreatureLabel ?? T("rt.threat_generic"), Geo.Meters(Flat(feet, cf.Value.x, cf.Value.z)), Geo.HourAt(Geo.HourOf(feet, cf.Value, Look.Yaw))));
            }
        }
        catch { }
        Speech.SayVerbatim(string.Join(" ", parts), "f4");
        return true;
    }
}
#endif
