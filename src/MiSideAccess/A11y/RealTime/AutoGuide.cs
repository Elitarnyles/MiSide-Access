using System.Globalization;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.AI;

namespace MiSideAccess.A11y.RealTime;

public static class AutoGuide
{
    private enum Mode { Off, Idle, PreStart, Follow, Done }

    private static Mode _mode = Mode.Off;
    private static IGuidedSequence _seq;
    private static ISequence _seqBase;
    private static bool _on;
    private static bool _userStopped;
    private static float Now => Time.realtimeSinceStartup;
    private static string T(string key) => Strings.T(key);

    public static bool Active => _on && _seq != null;

    public static bool Available => _seq != null;

    public static bool ReachedEnd { get; private set; }

    public static int Plans { get; private set; }
    public static int Replans { get; private set; }
    public static float MaxForecastError { get; private set; }
    public static float LastMargin { get; private set; } = -1f;

    public static void Reset()
    {
        _mode = Mode.Off;
        _seq = null;
        _seqBase = null;
        _on = false;
        _userStopped = false;
        _plan = null;
        _task = null;
        _preStart = null;
        ReachedEnd = false;
        _drovePrev = false;
        _graph = null;
        _clear = null;
        _flags = null;
        _neverFree = null;
        _build = null;
        _clearTask = null;
        _forecastBad = false;
        Plans = Replans = 0;
        MaxForecastError = 0f;
        LastMargin = -1f;
        _spoken.Clear();
        _introDone = false;
    }

    private static bool Setting()
    {
        try { return Settings.SequenceAutoGuide.Value; } catch { return true; }
    }

    public static void SequenceStarted(ISequence s)
    {
        _seq = s as IGuidedSequence;
        _seqBase = s;
        if (_seq == null) { _mode = Mode.Off; return; }
        _userStopped = false;
        _on = Setting();
        _mode = Mode.Idle;
        _plan = null;
        _preStart = null;
        ReachedEnd = false;
        _attemptPhrase = -2;
        _phraseAt = float.NegativeInfinity;
        _forecastBad = false;
        _lastClock = -1f;
        _prePlanned = false;
        _noPathCount = 0;
        _attemptMaxErr = 0f;
        _staticsRead = false;
        BodyReplans = 0;
        ResetAttemptBody();
        ModLog.Line("SEQ-AUTO", _on ? "automat włączony na starcie sekwencji" : "automat wyłączony w ustawieniach (Shift z Home go włącza)");
    }

    public static void SequenceStopped(string why)
    {
        if (_seq != null) ModLog.Line("SEQ-AUTO", $"koniec sekwencji ({why}); planów {Plans}, przeliczeń {Replans} (z powodu odstępu ciała {BodyReplans}), największy błąd prognozy {MaxForecastError.ToString("F2", CultureInfo.InvariantCulture)} m; najmniejszy odstęp ciała w ostatniej próbie {MinBodyNote()}");
        ZeroMoves();
        _seq = null;
        _seqBase = null;
        _on = false;
        _mode = Mode.Off;
        _plan = null;
        _preStart = null;
    }

    public static void AttemptFailed()
    {
        if (_seq == null) return;
        ZeroMoves();
        _plan = null;
        _preStart = null;
        ReachedEnd = false;
        ModLog.Line("SEQ-AUTO", $"próba skończona porażką; największy błąd prognozy w próbie {_attemptMaxErr.ToString("F2", CultureInfo.InvariantCulture)} m, najmniejszy odstęp ciała {MinBodyNote()}");
        _attemptMaxErr = 0f;
        ResetAttemptBody();
        if (Setting() && !_on) ModLog.Line("SEQ-AUTO", "po porażce automat rusza sam w następnej próbie");
        _on = Setting() || _on;
        _userStopped = false;
        _attemptPhrase = -2;
        _noPathCount = 0;
        _lastClock = -1f;
        _mode = Mode.Idle;
    }

    public static void AttemptRestarted(string why)
    {
        if (_seq == null) return;
        ModLog.Line("SEQ-AUTO", $"przebieg od nowa ({why}); największy błąd prognozy w próbie {_attemptMaxErr.ToString("F2", CultureInfo.InvariantCulture)} m, najmniejszy odstęp ciała {MinBodyNote()}");
        _attemptMaxErr = 0f;
        ResetAttemptBody();
        ZeroMoves();
        _plan = null;
        _preStart = null;
        ReachedEnd = false;
        _attemptPhrase = -2;
        _lastClock = -1f;
        _noPathCount = 0;
        _mode = Mode.Idle;
    }

    public static void Toggle()
    {
        if (_seq == null) return;
        if (_on)
        {
            _on = false;
            _userStopped = true;
            ZeroMoves();
            _plan = null;
            _preStart = null;
            _mode = Mode.Idle;
            ModLog.Line("SEQ-AUTO", "gracz zatrzymał automat (Shift z Home)");
            Say(T("rt.auto.stopped"), "rt-auto", key: true);
        }
        else
        {
            _on = true;
            _userStopped = false;
            _plan = null;
            _preStart = null;
            _mode = Mode.Idle;
            _attemptPhrase = -2;
            ModLog.Line("SEQ-AUTO", "gracz włączył automat (Shift z Home)");
            Say(T("rt.auto.started"), "rt-auto", key: true);
        }
    }

    public static string StatusText()
    {
        if (_seq == null) return null;
        if (!_on) return T("rt.auto.status_off");
        int p = SafePhase();
        if (_mode == Mode.PreStart || p < 0) return T("rt.auto.status_start");
        return p switch
        {
            GuidePhase.Wait1 or GuidePhase.Wait2 => T("rt.auto.status_wait"),
            GuidePhase.Exit => T("rt.auto.status_exit"),
            _ => T("rt.auto.status_hide"),
        };
    }

    private static bool _introDone;

    public static string IntroText() => Setting() ? T("rt.auto.intro") : null;

    private static GuideGraph _graph;
    private static GuideClearance _clear;
    private static byte[] _flags;
    private static bool[] _neverFree;
    private static GraphBuild _build;
    private static Task<GuideClearance> _clearTask;
    private static IGuidedSequence _prepared;

    public static bool Ready => _graph != null && _clear != null;

    public static void Prepare(IGuidedSequence s)
    {
        if (s == null) return;
        if (_prepared != s) { _prepared = s; _graph = null; _clear = null; _flags = null; _neverFree = null; _build = null; _clearTask = null; }
        if (_graph == null)
        {
            var lay = s.Layout;
            if (lay == null) return;
            _build ??= new GraphBuild(lay, relax: false);
            if (!_build.Step(2.5)) return;
            var built = _build.Graph;
            var bf = MakeFlags(built, lay, 0.35f);
            int lowCount = _build.LowFail.Count(v => v);
            built.NodeOff = (bool[])_build.LowFail.Clone();
            string lowNote = $"przy niskich przeszkodach wyłączone {lowCount}";
            Connectivity(built, bf, lay, out bool lowOk);
            if (!lowOk)
            {
                for (int i = 0; i < built.Count; i++)
                {
                    if (!built.NodeOff[i]) continue;
                    for (int j = 0; j < built.Count; j++)
                        if (built.Y[j] > lay.MinY + 0.35f && built.Y[j] < lay.ExitMinY - 0.05f && Math.Abs(built.X[j] - built.X[i]) < 0.8f && Math.Abs(built.Z[j] - built.Z[i]) < 0.8f) { built.NodeOff[i] = false; break; }
                }
                Connectivity(built, bf, lay, out lowOk);
                lowNote += lowOk ? ", przy pochyłości włączone z powrotem" : ", wszystkie włączone z powrotem (bez nich miejsca nieosiągalne)";
                if (!lowOk) built.NodeOff = null;
            }
            string conn = Connectivity(built, bf, lay, out bool exitOk) + "; " + lowNote;
            ModLog.Line("SEQ-AUTO", $"siatka węzłów gotowa{(_build.Relaxed ? " (pochyłości z samej siatki nawigacji)" : string.Empty)}: {built.Count} węzłów, {built.AdjTo.Length} krawędzi, {_build.Queries} zapytań, {_build.Ms:F0} ms w {_build.Frames} klatkach; {_build.Report}");
            ModLog.Line("SEQ-AUTO", "siatka: " + conn);
            if (!exitOk && !_build.Relaxed) { _build = new GraphBuild(lay, relax: true); return; }
            _graph = built;
            _flags = bf;
            var g = _graph;
            var f = s.Forecast;
            var statics = new List<GuideBox>();
            try { s.StaticZones(statics); } catch { }
            var st = statics.ToArray();
            var nf = new bool[g.Count];
            for (int i = 0; i < g.Count; i++) foreach (var b in st) if (b.Distance(g.X[i], g.Z[i]) < BodyRadius + 0.3f) nf[i] = true;
            _neverFree = nf;
            _clearTask = Task.Run(() =>
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var c = GuideClearance.Build(g, f, st, BodyRadius);
                _clearMs = sw.Elapsed.TotalMilliseconds;
                return c;
            });
            if (Speech.TestSink) DumpGraph(g, _flags);
        }
        if (_clear == null && _clearTask != null && _clearTask.IsCompleted)
        {
            if (_clearTask.IsFaulted) { ModLog.Line("SEQ-AUTO", $"odstępy: błąd {_clearTask.Exception?.InnerException?.GetType().Name} {ModLog.FirstLine(_clearTask.Exception?.InnerException?.Message)}"); _clearTask = null; return; }
            _clear = _clearTask.Result;
            _clearTask = null;
            ModLog.Line("SEQ-AUTO", $"odstępy od stref policzone: {_clear.Nodes} węzłów × {_clear.Samples} chwil, {_clearMs:F0} ms w osobnym wątku");
            var wg = _graph; var wc = _clear; var wf = _flags; var wl = s.Layout;
            int ws = 0;
            for (int i = 0; i < wg.Count; i++) if ((wf[i] & GuideFlag.Hide1) != 0) { ws = i; break; }
            _warm = Task.Run(() =>
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var m = new GuideMission { T0 = 0.1f, Start = ws, Phase = GuidePhase.Go1, Flags = wf, Switch1 = wl.Switch1, Switch2 = wl.Switch2, StandFrom = wl.StandFrom, Deadline = wl.KillAt - 1.2f, SpeedStand = _speedStand, SpeedCrouch = _speedCrouch, Inflate = 0.19f };
                var p = GuidePlanner.SearchBest(wg, wc, m, Margins, out _);
                return FormattableString.Invariant($"rozgrzewka planisty: {sw.Elapsed.TotalMilliseconds:F0} ms, plan próbny {(p != null && p.Ok ? $"jest, wyjście o {p.EndTime:F1} s" : "brak")}");
            });
        }
        if (_warm != null && _warm.IsCompleted)
        {
            ModLog.Line("SEQ-AUTO", _warm.IsFaulted ? $"rozgrzewka planisty: błąd {_warm.Exception?.InnerException?.GetType().Name}" : _warm.Result);
            _warm = null;
        }
    }

    private static Task<string> _warm;

    private static double _clearMs;

    public static void ForgetGraph(string why)
    {
        if (_seq != null || (_graph == null && _build == null)) return;
        _graph = null;
        _clear = null;
        _flags = null;
        _neverFree = null;
        _build = null;
        _clearTask = null;
        _prepared = null;
        ModLog.Line("SEQ-AUTO", $"siatka węzłów od nowa ({why})");
    }

    private const float BodyRadius = 0.3f;

    private static byte[] MakeFlags(GuideGraph g, GuideLayout lay, float waitExp)
    {
        var f = new byte[g.Count];
        for (int i = 0; i < g.Count; i++)
        {
            float x = g.X[i], z = g.Z[i], y = g.Y[i];
            bool floor = y < lay.ExitMinY - 0.6f;
            if (floor && lay.Hide1.Contains(x, z, 0.15f)) f[i] |= GuideFlag.Hide1;
            if (floor && lay.Hide2.Contains(x, z, 0.15f)) f[i] |= GuideFlag.Hide2;
            if (floor && lay.Hide3.Contains(x, z, 0.15f)) f[i] |= GuideFlag.Hide3;
            if (y >= lay.ExitMinY - 0.3f && lay.Exit.Contains(x, z, 0.1f)) f[i] |= GuideFlag.Exit;
            if (lay.Sit.Contains(x, z, -0.25f)) f[i] |= GuideFlag.Sit;
            if (lay.Stand.Contains(x, z, -0.25f)) f[i] |= GuideFlag.Stand;
            if (floor && lay.Hide1.Contains(x, z, -waitExp)) f[i] |= GuideFlag.Wait1;
            if (floor && lay.Hide2.Contains(x, z, -waitExp)) f[i] |= GuideFlag.Wait2;
        }
        return f;
    }

    private static string Connectivity(GuideGraph g, byte[] f, GuideLayout lay, out bool exitOk)
    {
        int Count(byte bit) { int n = 0; for (int i = 0; i < g.Count; i++) if ((f[i] & bit) != 0) n++; return n; }
        int start = -1;
        for (int i = 0; i < g.Count && start < 0; i++) if ((f[i] & GuideFlag.Hide1) != 0 && !(g.NodeOff != null && g.NodeOff[i])) start = i;
        var seen = new bool[g.Count];
        if (start >= 0)
        {
            var q = new Queue<int>();
            q.Enqueue(start); seen[start] = true;
            while (q.Count > 0)
            {
                int n = q.Dequeue();
                for (int e = g.AdjStart[n]; e < g.AdjStart[n + 1]; e++) { int v = g.AdjTo[e]; if (g.NodeOff != null && g.NodeOff[v]) continue; if (!seen[v]) { seen[v] = true; q.Enqueue(v); } }
            }
        }
        bool Reach(byte bit) { for (int i = 0; i < g.Count; i++) if ((f[i] & bit) != 0 && seen[i]) return true; return false; }
        int startBox = 0;
        for (int i = 0; i < g.Count; i++) if (lay.Start.Contains(g.X[i], g.Z[i], 0.1f) && seen[i]) startBox++;
        int stairs = 0;
        for (int i = 0; i < g.Count; i++) if (g.Y[i] > lay.MinY + 0.3f && g.Y[i] < lay.ExitMinY - 0.1f) stairs++;
        exitOk = Reach(GuideFlag.Exit) && Reach(GuideFlag.Hide2) && Reach(GuideFlag.Hide3);
        return $"węzłów w kryjówkach {Count(GuideFlag.Hide1)}/{Count(GuideFlag.Hide2)}/{Count(GuideFlag.Hide3)}, w wyjściu {Count(GuideFlag.Exit)}, na pochyłości {stairs}; z pierwszej kryjówki osiągalne: druga {Reach(GuideFlag.Hide2)}, trzecia {Reach(GuideFlag.Hide3)}, wyjście {Reach(GuideFlag.Exit)}, pas startu {startBox} węzłów";
    }

    private static void DumpGraph(GuideGraph g, byte[] flags)
    {
        try
        {
            string dir = Path.Combine(ModLog.BaseDir, "dumps");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"dump-siatka-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");
            using var w = new StreamWriter(path);
            w.WriteLine($"# siatka automatu: {g.Count} węzłów, odstęp {g.Spacing}");
            for (int i = 0; i < g.Count; i++)
            {
                w.Write(FormattableString.Invariant($"{i} {g.X[i]:F3} {g.Y[i]:F3} {g.Z[i]:F3} {flags[i] | (g.NodeOff != null && g.NodeOff[i] ? 256 : 0)} :"));
                for (int e = g.AdjStart[i]; e < g.AdjStart[i + 1]; e++) w.Write(" " + g.AdjTo[e].ToString(CultureInfo.InvariantCulture));
                w.WriteLine();
            }
            ModLog.Line("SEQ-AUTO", $"siatka zapisana do zrzutu {Path.GetFileName(path)}");
        }
        catch (Exception ex) { ModLog.Line("SEQ-AUTO", $"zrzut siatki: {ex.GetType().Name}"); }
    }

    private sealed class GraphBuild
    {
        private readonly GuideLayout _lay;
        private readonly float _sp = 0.25f;
        private readonly int _nx, _nz;
        private int _col;
        private readonly List<float> _x = new(), _y = new(), _z = new();
        private readonly List<bool> _low = new();
        public bool[] LowFail;
        private readonly List<int>[] _byCol;
        private int _edgeNode = -1;
        private readonly List<int>[] _adj;
        private List<int>[] _adjOut;
        public GuideGraph Graph;
        public int Queries, Frames;
        public double Ms;
        public string Report = string.Empty;
        private int _rejNav, _rejBody, _rejEdge;
        private readonly Dictionary<int, List<float>> _rejected = new();

        public readonly bool Relaxed;

        public GraphBuild(GuideLayout lay, bool relax)
        {
            _lay = lay;
            Relaxed = relax;
            _nx = (int)Math.Floor((lay.MaxX - lay.MinX) / _sp) + 1;
            _nz = (int)Math.Floor((lay.MaxZ - lay.MinZ) / _sp) + 1;
            _byCol = new List<int>[_nx * _nz];
            int move = 0;
            try { var pm = WorldRefs.PlayerMove; if (pm != null) move = pm.castMove.value; } catch { }
            _lowMask = PathPlanner.ObstacleMask | move;
        }

        private readonly int _lowMask;

        public bool Step(double budgetMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Frames++;
            if (_col == 0 && _x.Count == 0) { try { Physics.SyncTransforms(); } catch { } }
            while (_col < _nx * _nz)
            {
                if (sw.Elapsed.TotalMilliseconds > budgetMs) { Ms += sw.Elapsed.TotalMilliseconds; return false; }
                int ix = _col / _nz, iz = _col % _nz;
                float x = _lay.MinX + ix * _sp, z = _lay.MinZ + iz * _sp;
                for (float lv = _lay.MinY; lv <= _lay.MaxY + 1e-3f; lv += 0.2f)
                {
                    Queries++;
                    NavMeshHit hit;
                    bool ok;
                    try { ok = NavMesh.SamplePosition(new Vector3(x, lv, z), out hit, 0.3f, NavMesh.AllAreas); }
                    catch { ok = false; hit = default; }
                    if (!ok) continue;
                    var hp = hit.position;
                    if (Math.Abs(hp.x - x) > 0.12f || Math.Abs(hp.z - z) > 0.12f) { _rejNav++; continue; }
                    float y = hp.y;
                    var list = _byCol[_col];
                    if (list != null && list.Any(n => Math.Abs(_y[n] - y) < 0.35f)) continue;
                    if (_rejected.TryGetValue(_col, out var rj) && rj.Any(ry => Math.Abs(ry - y) < 0.35f)) continue;
                    Queries++;
                    try
                    {
                        if (Physics.Raycast(new Vector3(x, y + 0.6f, z), Vector3.down, out RaycastHit fh, 1.2f, PathPlanner.FloorMask, QueryTriggerInteraction.Ignore)
                            && Math.Abs(fh.point.y - y) < 0.4f) y = fh.point.y;
                    }
                    catch { }
                    Queries += 3;
                    bool edgeOk = true;
                    try { if (NavMesh.FindClosestEdge(hp, out NavMeshHit e, NavMesh.AllAreas) && e.distance < 0.05f) edgeOk = false; } catch { }
                    bool slopeNode = y > _lay.MinY + 0.35f && y < _lay.ExitMinY - 0.05f;
                    bool fits = edgeOk && ((Relaxed && slopeNode) || PathPlanner.BodyFits(new Vector3(x, y, z), 0.25f) || PathPlanner.BodyFits(new Vector3(x, y + 0.08f, z), 0.18f));
                    if (!fits) { _rejBody++; (_rejected.TryGetValue(_col, out var l2) ? l2 : _rejected[_col] = new List<float>()).Add(y); continue; }
                    bool low = slopeNode || PathPlanner.BodyFits(new Vector3(x, y - PathPlanner.BodyLow + 0.12f, z), 0.25f, _lowMask);
                    Queries++;
                    (_byCol[_col] ??= new List<int>()).Add(_x.Count);
                    _x.Add(x); _y.Add(y); _z.Add(z); _low.Add(low);
                }
                _col++;
            }
            if (_edgeNode < 0) { _edgeNode = 0; _adjOut = new List<int>[_x.Count]; }
            while (_edgeNode < _x.Count)
            {
                if (sw.Elapsed.TotalMilliseconds > budgetMs) { Ms += sw.Elapsed.TotalMilliseconds; return false; }
                int n = _edgeNode++;
                int ix = (int)Math.Round((_x[n] - _lay.MinX) / _sp), iz = (int)Math.Round((_z[n] - _lay.MinZ) / _sp);
                var outs = _adjOut[n] ??= new List<int>(8);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int jx = ix + dx, jz = iz + dz;
                        if (jx < 0 || jz < 0 || jx >= _nx || jz >= _nz) continue;
                        var col = _byCol[jx * _nz + jz];
                        if (col == null) continue;
                        foreach (int m in col)
                        {
                            if (m < n) { if (_adjOut[m] != null && _adjOut[m].Contains(n)) outs.Add(m); continue; }
                            if (Math.Abs(_y[m] - _y[n]) > 0.35f) continue;
                            var a = new Vector3(_x[n], _y[n], _z[n]);
                            var b = new Vector3(_x[m], _y[m], _z[m]);
                            Queries += 2;
                            bool clear;
                            bool slope = Math.Abs(b.y - a.y) > 0.06f;
                            try { clear = !NavMesh.Raycast(a, b, out _, NavMesh.AllAreas) && (slope || PathPlanner.StraightClear(a, b)); }
                            catch { clear = false; }
                            if (clear) outs.Add(m); else _rejEdge++;
                        }
                    }
            }
            int count = _x.Count;
            var g = new GuideGraph { Count = count, X = _x.ToArray(), Y = _y.ToArray(), Z = _z.ToArray(), Spacing = _sp, AdjStart = new int[count + 1] };
            var to = new List<int>(count * 8);
            var len = new List<float>(count * 8);
            for (int i = 0; i < count; i++)
            {
                g.AdjStart[i] = to.Count;
                foreach (int m in _adjOut[i])
                {
                    to.Add(m);
                    float ddx = g.X[m] - g.X[i], ddy = g.Y[m] - g.Y[i], ddz = g.Z[m] - g.Z[i];
                    len.Add((float)Math.Sqrt(ddx * ddx + ddy * ddy + ddz * ddz));
                }
            }
            g.AdjStart[count] = to.Count;
            g.AdjTo = to.ToArray();
            g.AdjLen = len.ToArray();
            g.AdjBlocked = new bool[g.AdjTo.Length];
            LowFail = _low.Select(v => !v).ToArray();
            Graph = g;
            Ms += sw.Elapsed.TotalMilliseconds;
            Report = $"odrzucone: poza siatką gry {_rejNav}, ciało albo krawędź {_rejBody}, krawędzie {_rejEdge}; maska niskich przeszkód {_lowMask}";
            return true;
        }
    }

    private static GuidePlan _plan;
    private static float[] _cum;
    private static int _seg;
    private static float _sP;
    private static Task<(GuidePlan Plan, string Note)> _task;
    private static float _taskT0;
    private static string _taskWhy;
    private static float _nextPeriodicAt;
    private static float _retryAt;
    private static bool _forecastBad;
    private static float _forecastBadSince = -1f;
    private static float _attemptMaxErr;
    private static float _checkAt;
    private static List<int> _preStart;
    private static int _preIdx;
    private static string _replanWhy;
    private static float _mismatchSince = -1f;
    private static float _lastClock = -1f;
    private static bool _prePlanned;

    public static void Tick()
    {
        var s = _seq;
        if (s == null) return;
        Prepare(s);
        if (!_on) { _mode = Mode.Idle; return; }
        bool failing = false;
        try { failing = _seqBase.Failing; } catch { }
        if (failing) { _plan = null; _preStart = null; _mode = Mode.Idle; return; }

        bool running = false, awaiting = false;
        try { running = s.TimelineRunning; awaiting = s.AwaitingStart; } catch { }

        if (running)
        {
            if (_mode == Mode.PreStart) { ModLog.Line("SEQ-AUTO", $"gra zaczęła przebieg (czas {Clock():F2} s); liczę drogę"); _preStart = null; }
            if (_mode != Mode.Follow && _mode != Mode.Done)
            {
                _mode = Mode.Follow;
                bool keep = _plan != null && _plan.Steps.Count > 0 && Flat(WorldRefs.FeetOrZero, _graph.X[_plan.Steps[0].Node], _graph.Z[_plan.Steps[0].Node]) < 0.45f && Clock() < 0.3f;
                if (keep) ModLog.Line("SEQ-AUTO", "gra zaczęła przebieg; plan policzony przed startem zostaje");
                else if (_task == null) RequestReplan("start przebiegu");
            }
            float tc = Clock();
            if (tc >= 0f && _lastClock >= 0f && tc < _lastClock - 0.3f) { ModLog.Line("SEQ-AUTO", $"czas przebiegu cofnął się z {_lastClock:F2} do {tc:F2} s"); _plan = null; RequestReplan("czas przebiegu od nowa"); }
            _lastClock = tc;
            CheckForecast(s);
            PollTask();
            if (_mode == Mode.Follow && _plan != null && Ready) BodyCheck(s, WorldRefs.FeetOrZero, tc);
            Speak(s);
            if (_mode == Mode.Follow && Ready && _task == null)
            {
                if (_replanWhy == null && _plan != null && !ReachedEnd)
                {
                    int gp = SafePhase();
                    int pp = PlanPhaseAt(Clock());
                    bool differ = gp >= 0 && pp >= 0 && gp != pp && !Compatible(pp, gp);
                    if (!differ) _mismatchSince = -1f;
                    else if (_mismatchSince < 0f) _mismatchSince = Now;
                    else if (Now - _mismatchSince > 0.5f) { _mismatchSince = -1f; RequestReplan($"etap gry {GuidePhase.Name(gp)}, plan {GuidePhase.Name(pp)}"); }
                }
                if (_replanWhy != null && Now >= _retryAt) StartSearch(s, _replanWhy);
            }
        }
        else if (awaiting)
        {
            if (_mode != Mode.PreStart) { _mode = Mode.PreStart; _plan = null; _preStart = null; }
            if (_preStart == null && Ready) BuildPreStart(s);
        }
        else
        {
            _mode = Mode.Idle;
            PollTask();
            if (Ready && _task == null && _plan == null && !_prePlanned)
            {
                _prePlanned = true;
                StartSearch(s, "przed startem przebiegu", atZero: true);
            }
        }
    }

    private static bool Compatible(int plan, int game) =>
        (plan == GuidePhase.Go1 && game == GuidePhase.Wait1) || (plan == GuidePhase.Wait1 && game == GuidePhase.Go1)
        || (plan == GuidePhase.Go2 && game == GuidePhase.Wait2) || (plan == GuidePhase.Wait2 && game == GuidePhase.Go2)
        || (plan == GuidePhase.Go3 && game == GuidePhase.Exit) || (plan == GuidePhase.Exit && game == GuidePhase.Go3);

    private static float Clock()
    {
        try { return _seqBase?.Clock ?? -1f; } catch { return -1f; }
    }

    private static int SafePhase()
    {
        try { return _seq?.GamePhase ?? -1; } catch { return -1; }
    }

    private static void RequestReplan(string why)
    {
        if (_replanWhy == null) _replanWhy = why;
    }

    private static readonly List<GuideBox> LiveBuf = new();

    private static void CheckForecast(IGuidedSequence s)
    {
        if (Now - _checkAt < 0.25f) return;
        _checkAt = Now;
        float t = Clock();
        if (t < 0.7f) return;
        LiveBuf.Clear();
        try { s.LiveZones(LiveBuf); } catch { return; }
        float worst = 0f;
        for (int i = 0; i < LiveBuf.Count; i++)
        {
            var live = LiveBuf[i];
            try
            {
                var fa = s.ForecastZone(t - 0.05f, i);
                var fb = s.ForecastZone(t + 0.05f, i);
                if (Math.Abs(fa.Cx - fb.Cx) + Math.Abs(fa.Cz - fb.Cz) + Math.Abs(fa.Hx - fb.Hx) + Math.Abs(fa.Hz - fb.Hz) > 0.3f) continue;
            }
            catch { continue; }
            float best = float.MaxValue;
            for (int d = -1; d <= 1; d++)
            {
                GuideBox f;
                try { f = s.ForecastZone(t + d * 0.035f, i); } catch { continue; }
                float e = (float)Math.Sqrt((f.Cx - live.Cx) * (f.Cx - live.Cx) + (f.Cz - live.Cz) * (f.Cz - live.Cz)) + Math.Abs(f.Hx - live.Hx) + Math.Abs(f.Hz - live.Hz);
                if (e < best) best = e;
            }
            if (best < float.MaxValue && best > worst) worst = best;
        }
        if (worst > _attemptMaxErr) _attemptMaxErr = worst;
        if (worst > MaxForecastError) MaxForecastError = worst;
        if (worst > 0.35f)
        {
            if (_forecastBadSince < 0f) _forecastBadSince = Now;
            else if (!_forecastBad && Now - _forecastBadSince > 0.5f)
            {
                _forecastBad = true;
                ModLog.Line("SEQ-AUTO", $"prognoza stref rozjechana z grą o {worst:F2} m w chwili {t:F2} s; zapas większy o ten błąd");
                RequestReplan("rozjazd prognozy");
            }
        }
        else _forecastBadSince = -1f;
    }

    private static readonly GuideBox[] BodyBuf = new GuideBox[64];
    private static readonly List<GuideBox> StaticBuf = new();
    private static bool _staticsRead;
    private static float _bodyAt;
    private static float _bodyQuietUntil;
    private static bool _replanFromBody;
    private static float _attemptMinBody = 9f, _attemptMinBodyT = -1f;

    public static float AttemptMinBody => _attemptMinBody;

    public static int BodyReplans { get; private set; }

    private static string MinBodyNote() => _attemptMinBody >= 8.9f ? "bez pomiaru" : FormattableString.Invariant($"{_attemptMinBody:F2} m w chwili {_attemptMinBodyT:F2} s");

    private static void ResetAttemptBody()
    {
        _attemptMinBody = 9f;
        _attemptMinBodyT = -1f;
        _bodyQuietUntil = 0f;
        _replanFromBody = false;
    }

    private static float ClearAt(IGuideForecast f, float px, float pz, float t)
    {
        int s = (int)Math.Floor(t / f.Step);
        if (s < 0) s = 0;
        if (s >= f.Samples) s = f.Samples - 1;
        int n = f.ZonesAt(s, BodyBuf);
        float best = 9f;
        for (int k = 0; k < n; k++) { float d = BodyBuf[k].Distance(px, pz); if (d < best) best = d; }
        foreach (var b in StaticBuf) { float d = b.Distance(px, pz); if (d < best) best = d; }
        return best - BodyRadius;
    }

    private static void BodyCheck(IGuidedSequence s, Vector3 feet, float t)
    {
        if (t < 0f || Now - _bodyAt < 0.1f) return;
        _bodyAt = Now;
        IGuideForecast f;
        try { f = s.Forecast; } catch { return; }
        if (f == null || _plan == null || _cum == null || _plan.Steps.Count == 0) return;
        if (!_staticsRead) { _staticsRead = true; StaticBuf.Clear(); try { s.StaticZones(StaticBuf); } catch { } }
        float here = ClearAt(f, feet.x, feet.z, t);
        if (here < _attemptMinBody) { _attemptMinBody = here; _attemptMinBodyT = t; }
        if (ReachedEnd || _task != null || _replanWhy != null || Now < _bodyQuietUntil) return;
        float grace = 0f;
        try { grace = s.GraceLeft; } catch { }
        if (grace > 0f) return;
        var onPath = PointAt(_sP);
        float ox = feet.x - onPath.x, oz = feet.z - onPath.z;
        float lag = Math.Max(0f, ArcAt(t) - _sP);
        float body = 9f, plan = 9f, at = t;
        for (int k = 0; k <= 6; k++)
        {
            float tk = t + 0.1f * k;
            float sk = ArcAt(tk);
            var pp = PointAt(sk);
            var bp = PointAt(Math.Max(0f, sk - lag));
            float cb = ClearAt(f, bp.x + ox, bp.z + oz, tk);
            float cp = ClearAt(f, pp.x, pp.z, tk);
            if (cb < body) { body = cb; at = tk; }
            if (cp < plan) plan = cp;
        }
        float need = Math.Clamp(0.5f * _plan.Margin, 0.02f, 0.08f);
        if (body < need && body < plan - 0.04f)
        {
            _bodyQuietUntil = Now + 0.6f;
            _replanFromBody = true;
            BodyReplans++;
            RequestReplan(FormattableString.Invariant($"odstęp ciała {body:F2} m w chwili {at:F2} s (plan {plan:F2} m, spóźnienie {lag:F2} m, zboczenie {Math.Sqrt(ox * ox + oz * oz):F2} m)"));
        }
    }

    private static readonly float[] Margins = { 0.5f, 0.38f, 0.26f, 0.16f, 0.08f, 0.03f };
    private static float _speedStand = 1.5f, _speedCrouch = 0.95f;
    private static float _measStand = -1f, _measCrouch = -1f;
    private static float _planVs = 1.5f, _planVc = 1.0f;
    private static double _lastTaskMs;
    private static float _taskMsEma = 80f;
    private static bool _holdForPlan;

    private static void StartSearch(IGuidedSequence s, string why, bool atZero = false)
    {
        _replanWhy = null;
        _nextPeriodicAt = Now + 3f;
        var feet = WorldRefs.FeetOrZero;
        float t = atZero ? 0f : Clock();
        if (t < 0f) return;
        float latency = atZero ? 0.05f : Math.Clamp(_taskMsEma * 1.6f / 1000f + 0.08f, 0.12f, 0.6f);
        float t0 = t + latency;
        _holdForPlan = false;
        var from = feet;
        bool fromBody = _replanFromBody;
        _replanFromBody = false;
        if (fromBody) _holdForPlan = true;
        else if (_plan != null && _cum != null && !ReachedEnd)
        {
            var onPath = PointAt(_sP);
            float lateral = Flat(feet, onPath.x, onPath.z);
            float lag = ArcAt(t) - _sP;
            if (lateral < 0.3f && lag < 0.3f) from = PointAt(Math.Max(_sP, ArcAt(t0)));
            else _holdForPlan = true;
        }
        else _holdForPlan = true;
        int start = _graph.Nearest(from.x, from.y, from.z, 0.45f);
        if (start < 0) start = _graph.Nearest(feet.x, feet.y, feet.z, 0.45f);
        if (start < 0) start = _graph.Nearest(feet.x, feet.y, feet.z, 1.2f);
        if (start < 0) { ModLog.Line("SEQ-AUTO", $"brak węzła przy graczu ({feet.x:F2};{feet.y:F2};{feet.z:F2}); czekam"); _replanWhy = why; _retryAt = Now + 0.5f; return; }
        int phase = SafePhase();
        if (phase < 0) phase = GuidePhase.Go1;
        int posture = 0;
        try { posture = s.GamePosture; } catch { }
        float grace = 0f;
        try { grace = s.GraceLeft; } catch { }
        var lay = s.Layout;
        float extra = _forecastBad ? Math.Min(0.6f, MaxForecastError) : 0f;
        float vs = _speedStand, vc = _speedCrouch;
        _planVs = vs;
        _planVc = vc;
        var g = _graph;
        var c = _clear;
        var flagsNear = _flags;
        var neverFree = _neverFree;
        GuideMission Mission(float margin, byte[] flags, float freeUntil) => new GuideMission
        {
            T0 = t0,
            Start = start,
            Phase = phase,
            Posture = posture,
            FreeUntil = freeUntil,
            Margin = margin,
            Inflate = 0.19f,
            SpeedStand = vs,
            SpeedCrouch = vc,
            Switch1 = lay.Switch1,
            Switch2 = lay.Switch2,
            StandFrom = lay.StandFrom,
            Deadline = lay.KillAt - 1.2f,
            Flags = flags,
            NeverFree = neverFree,
        };
        float freeGrace = grace > 0.05f ? t + grace - 0.3f : -1f;
        _taskT0 = t0;
        _taskWhy = why;
        Replans += Plans > 0 ? 1 : 0;
        var levels = Margins.Select(v => v + extra).ToArray();
        _task = Task.Run(() =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = Plan();
            _lastTaskMs = sw.Elapsed.TotalMilliseconds;
            return r;
        });
        (GuidePlan, string) Plan()
        {
            var p = GuidePlanner.SearchBest(g, c, Mission(levels[0], flagsNear, freeGrace), levels, out string note);
            if (p != null && p.Ok) return (p, note);
            var wide = MakeFlagsCopy(flagsNear, g, lay, 0.9f);
            p = GuidePlanner.SearchBest(g, c, Mission(levels[0], wide, freeGrace), levels, out note);
            if (p != null && p.Ok) return (p, "szersze czekanie przy kryjówce" + (note != null ? "; " + note : string.Empty));
            var last = GuidePlanner.Search(g, c, Mission(0.03f, wide, Math.Max(freeGrace, t0 + 1.2f)));
            if (last.Ok) return (last, "z jedną łaską");
            if (freeGrace < 0f)
            {
                for (float tg = t0 + 0.4f; tg <= Math.Min(t0 + 8f, lay.KillAt - 2.5f); tg += 0.4f)
                {
                    var mg = Mission(0.03f, wide, tg + 1.1f);
                    mg.FreeFrom = tg;
                    var pg = GuidePlanner.Search(g, c, mg);
                    if (pg.Ok) return (pg, FormattableString.Invariant($"z jedną łaską od chwili {tg:F1} s"));
                }
            }
            return (last, null);
        }
        ModLog.Line("SEQ-AUTO", $"liczę drogę ({why}): czas {t0:F2} s (teraz {t:F2}), węzeł {start} ({g.X[start]:F2};{g.Y[start]:F2};{g.Z[start]:F2}), etap {GuidePhase.Name(phase)}, postawa {posture}, łaska {grace:F2}, prędkość {vs:F2}/{vc:F2} m/s{(extra > 0 ? $", zapas +{extra:F2}" : string.Empty)}");
    }

    private static byte[] MakeFlagsCopy(byte[] src, GuideGraph g, GuideLayout lay, float waitExp)
    {
        var f = (byte[])src.Clone();
        for (int i = 0; i < g.Count; i++)
        {
            bool floor = g.Y[i] < lay.ExitMinY - 0.6f;
            if (floor && lay.Hide1.Contains(g.X[i], g.Z[i], -waitExp)) f[i] |= GuideFlag.Wait1;
            if (floor && lay.Hide2.Contains(g.X[i], g.Z[i], -waitExp)) f[i] |= GuideFlag.Wait2;
        }
        return f;
    }

    private static int _noPathCount;

    private static void PollTask()
    {
        if (_task == null || !_task.IsCompleted) return;
        var task = _task;
        _task = null;
        if (task.IsFaulted) { ModLog.Line("SEQ-AUTO", $"szukanie drogi: błąd {task.Exception?.InnerException?.GetType().Name} {ModLog.FirstLine(task.Exception?.InnerException?.Message)}"); _nextPeriodicAt = Now + 1f; return; }
        var (p, note) = task.Result;
        _taskMsEma = _taskMsEma <= 0 ? (float)_lastTaskMs : _taskMsEma * 0.7f + (float)_lastTaskMs * 0.3f;
        _holdForPlan = false;
        if (p == null || !p.Ok)
        {
            int unblocked = 0;
            if (_graph.AdjBlocked != null) for (int e = 0; e < _graph.AdjBlocked.Length; e++) if (_graph.AdjBlocked[e]) { _graph.AdjBlocked[e] = false; unblocked++; }
            _noPathCount++;
            ModLog.Line("SEQ-AUTO", $"brak drogi bez zauważenia ({p?.Why}); {(unblocked > 0 ? $"włączam z powrotem {unblocked} krawędzi i " : string.Empty)}szukam dalej (raz {_noPathCount})");
            if (_noPathCount == 3) Say(T("rt.auto.searching"), "rt-auto");
            _plan = null;
            _holdForPlan = true;
            RequestReplan("brak drogi, ponownie");
            _retryAt = Now + (unblocked > 0 ? 0f : 0.5f);
            return;
        }
        _noPathCount = 0;
        float now = Math.Max(0f, Clock());
        if (_taskT0 > now + 1.0f || _taskT0 < now - 1.5f) { ModLog.Line("SEQ-AUTO", $"plan na chwilę {_taskT0:F2} s, a teraz {now:F2} s; liczę od nowa"); RequestReplan("plan nieaktualny w czasie"); return; }
        var feet = WorldRefs.FeetOrZero;
        int sn = p.Steps[0].Node;
        float d0 = Flat(feet, _graph.X[sn], _graph.Z[sn]);
        if (d0 > 0.9f) { ModLog.Line("SEQ-AUTO", $"plan nieaktualny (gracz {d0:F2} m od startu planu); liczę od nowa"); RequestReplan("gracz odszedł od startu planu"); return; }
        Adopt(p, note);
    }

    private static void Adopt(GuidePlan p, string note)
    {
        _plan = p;
        _bodyQuietUntil = Math.Max(_bodyQuietUntil, Now + 0.15f);
        Plans++;
        LastMargin = p.Margin;
        ReachedEnd = false;
        int n = p.Steps.Count;
        _cum = new float[n];
        for (int i = 1; i < n; i++)
        {
            int a = p.Steps[i - 1].Node, b = p.Steps[i].Node;
            _cum[i] = _cum[i - 1] + (float)Math.Sqrt((_graph.X[b] - _graph.X[a]) * (_graph.X[b] - _graph.X[a]) + (_graph.Z[b] - _graph.Z[a]) * (_graph.Z[b] - _graph.Z[a]));
        }
        _seg = 0;
        _sP = 0f;
        _stuckAt = Now;
        _stuckPos = WorldRefs.FeetOrZero;
        var sb = new System.Text.StringBuilder();
        int lastPhase = -1;
        foreach (var st in p.Steps)
        {
            if (st.Phase == lastPhase && st.Depart - st.Arrive < 1.5f) continue;
            lastPhase = st.Phase;
            sb.Append(FormattableString.Invariant($" [{st.Arrive:F1}-{st.Depart:F1} {_graph.X[st.Node]:F1};{_graph.Z[st.Node]:F1} {GuidePhase.Name(st.Phase)}]"));
            if (sb.Length > 700) { sb.Append(" …"); break; }
        }
        ModLog.Line("SEQ-AUTO", $"plan ({_taskWhy}): liczony {_lastTaskMs:F0} ms, zapas {p.Margin:F2} m, pominięte kryjówki {p.Skips}, wyjście o {p.EndTime:F2} s, kroków {n}, {p.Ms:F0} ms, stanów {p.Expanded}{(note != null ? ", " + note : string.Empty)};{sb}");
    }

    private static void BuildPreStart(IGuidedSequence s)
    {
        var lay = s.Layout;
        var stale = new List<GuideBox>();
        try { s.LiveZones(stale); } catch { }
        var g = _graph;
        var feet = WorldRefs.FeetOrZero;
        int start = g.Nearest(feet.x, feet.y, feet.z, 1.2f);
        if (start < 0) { ModLog.Line("SEQ-AUTO", "pas startu: brak węzła przy graczu"); return; }
        float StaleClear(int n)
        {
            float best = 9f;
            foreach (var b in stale) best = Math.Min(best, b.Distance(g.X[n], g.Z[n]));
            return best - BodyRadius;
        }
        float EarlyClear(int n)
        {
            float best = 9f;
            for (int k = 0; k <= 30 && k < _clear.Samples; k++) best = Math.Min(best, _clear.At(n, k));
            return best;
        }
        bool InStart(int n, float inset) => lay.Start.Contains(g.X[n], g.Z[n], inset);
        foreach (float m in new[] { 0.45f, 0.3f, 0.15f, 0.0f, -9f })
        {
            var path = GuidePlanner.StaticPath(g, start,
                n => !InStart(n, -0.4f) || (m < -1f || StaleClear(n) >= m),
                n => InStart(n, 0.1f) && (m < -1f || (StaleClear(n) >= m + 0.2f && EarlyClear(n) >= m + 0.2f)));
            if (path.Count == 0) continue;
            _preStart = path;
            _preIdx = 0;
            int goal = path[^1];
            ModLog.Line("SEQ-AUTO", $"pas startu: wejście w {g.X[goal]:F2};{g.Z[goal]:F2}, {path.Count} węzłów, zapas od stref zostawionych przez grę {(m < -1f ? "żaden (nie ma miejsca wolnego od nich)" : m.ToString("F2", CultureInfo.InvariantCulture) + " m")}");
            return;
        }
        ModLog.Line("SEQ-AUTO", "pas startu: brak drogi");
    }

    private static readonly HashSet<string> _spoken = new();
    private static int _attemptPhrase = -2;
    private static float _phraseAt = float.NegativeInfinity;
    private static bool _waitSaid;
    private static float _stillSince = -1f;

    private static void Say(string text, string context, bool key = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("SEQ-AUTO", $"mówi: {text}");
        if (key) Speech.SayVerbatim(text, context);
        else Speech.Say(text, interrupt: false, context: context, allowRepeat: true, urgent: true);
        History.Add(text);
        _phraseAt = Now;
    }

    private static void Speak(IGuidedSequence s)
    {
        if (_plan == null) return;
        int gp = SafePhase();
        if (gp < 0) return;
        if (gp != _attemptPhrase)
        {
            int prev = _attemptPhrase;
            _attemptPhrase = gp;
            string key = gp switch
            {
                GuidePhase.Go1 => "rt.auto.to_hide",
                GuidePhase.Wait1 or GuidePhase.Wait2 => "rt.auto.wait",
                GuidePhase.Go2 or GuidePhase.Go3 => prev == -2 ? "rt.auto.to_hide" : "rt.auto.next",
                GuidePhase.Exit => null,
                _ => null,
            };
            _waitSaid = gp == GuidePhase.Wait1 || gp == GuidePhase.Wait2;
            _exitSaid = false;
            if (key != null) Say(T(key), "rt-auto");
        }
        if (gp == GuidePhase.Exit && !_exitSaid)
        {
            if (_moving) { _exitSaid = true; Say(T("rt.auto.exit"), "rt-auto"); }
            else if (!_waitSaid && Now - _phraseAt > 1.2f && _stillFor > 1.2f) { _waitSaid = true; Say(T("rt.auto.wait"), "rt-auto"); }
        }
    }

    private static bool _exitSaid;

    private static bool _drovePrev;
    private static float _lagSince = -1f;
    private static bool _moving;
    private static float _stillFor;
    private static float _stuckAt;
    private static Vector3 _stuckPos;

    private static void ZeroMoves()
    {
        if (!_drovePrev) return;
        _drovePrev = false;
        _moving = false;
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
        if (!_on || _seq == null || pm == null || GameplayGate.Mode != GameplayMode.Walk)
        {
            ZeroMoves();
            return;
        }
        bool failing = false;
        try { failing = _seqBase.Failing; } catch { }
        if (failing) { ZeroMoves(); return; }

        var feet = WorldRefs.FeetOrZero;
        Vector3? aim = null;
        bool go = false;
        if (_mode == Mode.PreStart && _preStart != null) (aim, go) = PreStartCommand(feet);
        else if (_mode == Mode.Follow && _plan != null && !(_holdForPlan && _task != null)) (aim, go) = FollowCommand(feet);

        float dt = Math.Max(0.001f, Time.deltaTime);
        try
        {
            if (aim.HasValue)
            {
                float desired = Geo.Bearing(feet, aim.Value);
                pm.rotX = Geo.Norm360(desired);
            }
            pm.moveV = go ? 1 : 0;
            pm.moveH = 0;
            if (go && pm.animationHeadWalkTime == 0f) pm.animationHeadWalkTime = 0.001f;
            GameRefs.ResetAfk();
            if (go)
            {
                var v = pm.rb != null ? pm.rb.velocity : Vector3.zero;
                float sp = new Vector2(v.x, v.z).magnitude;
                if (sp > 0.3f)
                {
                    bool crouch = false;
                    try { crouch = pm.needSit; } catch { }
                    if (crouch) _measCrouch = _measCrouch < 0f ? sp : _measCrouch + (sp - _measCrouch) * 0.05f;
                    else _measStand = _measStand < 0f ? sp : _measStand + (sp - _measStand) * 0.05f;
                }
            }
        }
        catch (Exception ex) { ModLog.Verbose("SEQ-AUTO", "drive: " + ex.Message); }
        _drovePrev = true;
        _moving = go;
        _stillFor = go ? 0f : _stillFor + dt;

        if (go)
        {
            if (Flat(feet, _stuckPos.x, _stuckPos.z) > 0.15f) { _stuckPos = feet; _stuckAt = Now; }
            else if (Now - _stuckAt > 0.8f)
            {
                _stuckAt = Now;
                _stuckPos = feet;
                BlockAhead(feet);
            }
        }
        else { _stuckAt = Now; _stuckPos = feet; }
    }

    private static (Vector3?, bool) PreStartCommand(Vector3 feet)
    {
        var g = _graph;
        while (_preIdx < _preStart.Count - 1)
        {
            int n = _preStart[_preIdx];
            if (Flat(feet, g.X[n], g.Z[n]) < 0.3f) _preIdx++;
            else break;
        }
        int target = _preStart[Math.Min(_preIdx, _preStart.Count - 1)];
        var p = new Vector3(g.X[target], g.Y[target], g.Z[target]);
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

    private static Vector3 PointAt(float s)
    {
        var st = _plan.Steps;
        var g = _graph;
        for (int i = 0; i < st.Count - 1; i++)
        {
            if (s <= _cum[i + 1])
            {
                int a = st[i].Node, b = st[i + 1].Node;
                float f = (s - _cum[i]) / Math.Max(1e-4f, _cum[i + 1] - _cum[i]);
                f = Math.Clamp(f, 0f, 1f);
                return new Vector3(g.X[a] + f * (g.X[b] - g.X[a]), g.Y[a] + f * (g.Y[b] - g.Y[a]), g.Z[a] + f * (g.Z[b] - g.Z[a]));
            }
        }
        int l = st[^1].Node;
        return new Vector3(g.X[l], g.Y[l], g.Z[l]);
    }

    private static int PlanPhaseAt(float t)
    {
        if (_plan == null) return -1;
        var st = _plan.Steps;
        int p = st[0].Phase;
        foreach (var s in st) { if (s.Arrive > t) break; p = s.Phase; }
        return p;
    }

    private static (Vector3?, bool) FollowCommand(Vector3 feet)
    {
        var st = _plan.Steps;
        var g = _graph;
        float t = Clock();
        if (t < 0f) return (null, false);
        float sNow = ArcAt(t);
        float sF = ArcAt(t + 0.12f);
        while (_seg < st.Count - 1)
        {
            int a = st[_seg].Node, b = st[_seg + 1].Node;
            float L = _cum[_seg + 1] - _cum[_seg];
            if (L < 1e-4f) { _seg++; continue; }
            float ux = g.X[b] - g.X[a], uz = g.Z[b] - g.Z[a];
            float u = ((feet.x - g.X[a]) * ux + (feet.z - g.Z[a]) * uz) / (L * L);
            bool nearNext = Flat(feet, g.X[b], g.Z[b]) < 0.15f;
            if (u >= 1f || (nearNext && _cum[_seg + 1] <= sF + 1e-3f)) { _seg++; continue; }
            _sP = _cum[_seg] + Math.Clamp(u, 0f, 1f) * L;
            break;
        }
        if (_seg >= st.Count - 1) _sP = _cum[^1];

        var onPath = PointAt(_sP);
        float lateral = Flat(feet, onPath.x, onPath.z);
        float lag = sNow - _sP;
        if (_task == null && _replanWhy == null && !ReachedEnd)
        {
            if (lag > 0.45f) { if (_lagSince < 0f) _lagSince = Now; } else _lagSince = -1f;
            if (lag > 0.8f || (_lagSince > 0f && Now - _lagSince > 0.5f)) { _lagSince = -1f; RequestReplan($"spóźnienie {lag:F2} m"); }
            else if (lateral > 0.45f) RequestReplan($"zboczenie {lateral:F2} m");
        }

        int last = st[^1].Node;
        bool feetInExit = false;
        try { var lay = _seq?.Layout; feetInExit = lay != null && lay.Exit.Contains(feet.x, feet.z, 0.05f) && feet.y >= lay.ExitMinY - 0.3f; } catch { }
        float toLast = Flat(feet, g.X[last], g.Z[last]);
        if (t >= st[^1].Arrive && (toLast < 0.1f || (feetInExit && toLast < 0.35f)))
        {
            if (!ReachedEnd) { ReachedEnd = true; ModLog.Line("SEQ-AUTO", $"koniec planu: postać w miejscu wyjścia ({feet.x:F2};{feet.y:F2};{feet.z:F2}), czas {t:F2} s"); }
            return (null, false);
        }

        if (_sP >= sF - 0.03f)
        {
            if (lateral > 0.25f) return (onPath, true);
            return (null, false);
        }
        var carrot = PointAt(Math.Min(_sP + 0.35f, sF + 0.05f));
        if (Flat(feet, carrot.x, carrot.z) < 0.04f) return (null, false);
        return (carrot, true);
    }

    private static void BlockAhead(Vector3 feet)
    {
        if (_mode == Mode.PreStart && _preStart != null)
        {
            ModLog.Line("SEQ-AUTO", $"utknięcie przed pasem startu w {feet.x:F2};{feet.z:F2}; droga od nowa");
            _preStart = null;
            return;
        }
        if (_plan == null || _task != null) return;
        var st = _plan.Steps;
        int i = Math.Min(_seg, st.Count - 2);
        if (i < 0) return;
        int a = st[i].Node, b = st[i + 1].Node;
        if (Flat(feet, _graph.X[b], _graph.Z[b]) < 0.12f && i + 2 < st.Count) b = st[i + 2].Node;
        int blocked = 0;
        for (int n = 0; n < _graph.Count; n++)
            for (int e = _graph.AdjStart[n]; e < _graph.AdjStart[n + 1]; e++)
                if (_graph.AdjTo[e] == b && !_graph.AdjBlocked[e]) { _graph.AdjBlocked[e] = true; blocked++; }
        ModLog.Line("SEQ-AUTO", $"utknięcie w {feet.x:F2};{feet.z:F2} w drodze do węzła {b} ({_graph.X[b]:F2};{_graph.Z[b]:F2}); węzeł wyłączony ({blocked} krawędzi), droga od nowa");
        RequestReplan("utknięcie");
    }
}
