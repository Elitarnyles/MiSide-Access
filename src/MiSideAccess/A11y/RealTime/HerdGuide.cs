using System.Globalization;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.AI;

namespace MiSideAccess.A11y.RealTime;

public interface IHerdSequence
{
    string Id { get; }

    bool Active { get; }

    int Need { get; }

    int Count { get; }

    Vector3 GoalPoint { get; }
    float GoalRadius { get; }

    float FleeRadius { get; }

    void Agents(List<HerdAgent> list);

    Rect Area { get; }
    float FloorY { get; }

    int AreaMask { get; }

    string IntroText { get; }
    string RemainingText(int left);
    string DoneText { get; }
}

public static class HerdGuide
{
    private static IHerdSequence _seq;
    private static bool _on, _done, _introSaid, _userStopped;
    private static HerdGrid _grid;
    private static IEnumerator<bool> _build;
    private static readonly HerdPlanner Planner = new();
    private static readonly List<HerdAgent> AgentsNow = new();
    private static int _lastCount = -1;
    private static int _doneNeed = -1;
    private static float _startAt, _aimX, _aimZ;
    private static bool _go, _drovePrev;
    private static float _stuckAt;
    private static Vector3 _stuckPos;
    private static float _logAt;
    private static string _lastMode;
    private static float Now => Time.realtimeSinceStartup;
    private static string T(string key) => Strings.T(key);

    public static int? TestNeed;

    public static bool Available => _seq != null && !_done;

    public static bool Active => Available && _on;

    public static float LastSeconds { get; private set; } = -1f;
    public static int Switches => Planner.Switches;
    public static int DeadPoints => Planner.DeadPoints;
    public static HerdGrid Grid => _grid;

    public static void Reset()
    {
        if (_seq != null) Stop("reset");
        _seq = null;
        _grid = null;
        _build = null;
        _done = false;
        _doneNeed = -1;
        _lastCount = -1;
        _userStopped = false;
        TestNeed = null;
        Planner.Reset();
    }

    private static bool Setting()
    {
        try { return Settings.SequenceAutoGuide.Value; } catch { return true; }
    }

    private static int Need => TestNeed ?? (_seq?.Need ?? 3);

    private static IHerdSequence Find()
    {
        try { return SceneProfiles.Current?.Herding; } catch { return null; }
    }

    public static void Tick()
    {
        var s = Find();
        bool active = false;
        try { active = s != null && s.Active; } catch { }
        if (!active || !GameplayGate.InWalkFamily)
        {
            if (_seq != null && !active) Stop("koniec miejsca");
            return;
        }
        int count = SafeCount(s);
        if (_seq == null)
        {
            if (count >= (TestNeed ?? s.Need) || _doneNeed == (TestNeed ?? s.Need)) return;
            Start(s);
        }
        if (_build != null) StepBuild();

        if (count != _lastCount)
        {
            int prev = _lastCount;
            _lastCount = count;
            if (prev >= 0 && count > prev)
            {
                ModLog.Line("HERD-AUTO", FormattableString.Invariant($"licznik {count} z {Need} po {Now - _startAt:F1} s"));
                if (count >= Need) { Finish(); return; }
                if (_on) Say(_seq.RemainingText(Need - count), "herd-auto");
            }
        }
        if (_done || !_on || _grid == null || _grid.Dist == null) { _go = false; return; }
        if (GameplayGate.Mode != GameplayMode.Walk) { _go = false; return; }

        AgentsNow.Clear();
        try { _seq.Agents(AgentsNow); } catch (Exception ex) { ModLog.Verbose("HERD-AUTO", "postacie: " + ex.Message); }
        var feet = WorldRefs.FeetOrZero;
        try { Planner.Step(Now, feet.x, feet.z, AgentsNow); }
        catch (Exception ex) { ModLog.Line("HERD-AUTO", $"decyzja: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); Planner.Go = false; }
        if (Planner.Note != null) { ModLog.Line("HERD-AUTO", Planner.Note); Planner.Note = null; }
        _aimX = Planner.AimX; _aimZ = Planner.AimZ; _go = Planner.Go;
        if (Planner.Mode != _lastMode || Now - _logAt > 3f)
        {
            _lastMode = Planner.Mode;
            _logAt = Now;
            if (Settings.DevWalkRun.Value || Settings.VerboseLogging.Value)
                ModLog.Line("HERD-AUTO", FormattableString.Invariant($"{Planner.ModeNote}; gracz {feet.x:F2};{feet.z:F2}, cel ruchu {_aimX:F2};{_aimZ:F2}, idzie {_go}; postaci {AgentsNow.Count}: {string.Join(", ", AgentsNow.Select(a => $"{a.Id}:{a.X:F1};{a.Z:F1}{(a.Busy ? "*" : string.Empty)} ({_grid.DistAt(a.X, a.Z):F1} m)"))}"));
        }
    }

    private static int SafeCount(IHerdSequence s)
    {
        try { return s.Count; } catch { return -1; }
    }

    private static void Start(IHerdSequence s)
    {
        _seq = s;
        _done = false;
        _on = Setting() && !_userStopped;
        _startAt = Now;
        _lastCount = SafeCount(s);
        _go = false;
        Planner.Reset();
        if (_grid == null) _build = BuildGrid(s);
        ModLog.Line("HERD-AUTO", $"start: {s.Id}, licznik {_lastCount} z {Need}, automat {(_on ? "włączony" : "wyłączony w ustawieniach (Shift z Home go włącza)")}");
        try { Locomotion.StopIfMarching("automat zaganiania"); } catch { }
        if (!_on) return;
        if (!_introSaid) { _introSaid = true; Say(s.IntroText ?? T("herd.start"), "herd-auto"); }
        else Say(T("herd.start"), "herd-auto");
    }

    private static void Stop(string why)
    {
        ModLog.Line("HERD-AUTO", $"koniec: {_seq?.Id} ({why}); zmian postaci {Planner.Switches}, martwych punktów {Planner.DeadPoints}");
        ZeroMoves();
        _seq = null;
        _on = false;
        _go = false;
    }

    private static void Finish()
    {
        _done = true;
        _doneNeed = Need;
        LastSeconds = Now - _startAt;
        ZeroMoves();
        _go = false;
        ModLog.Line("HERD-AUTO", FormattableString.Invariant($"komplet: licznik {_lastCount} z {Need} po {LastSeconds:F1} s; zmian postaci {Planner.Switches}, martwych punktów {Planner.DeadPoints}"));
        if (_on) Say(_seq.DoneText, "herd-auto");
        _seq = null;
        _on = false;
    }

    public static void TestRestart(int need)
    {
        TestNeed = need;
        _userStopped = false;
        _done = false;
        _doneNeed = -1;
        _seq = null;
        ModLog.Line("TEST-RESET", $"zaganianie: automat zagania dalej do {need} w liczniku gry (postacie, które zostały)");
    }

    private static void Say(string text, string context, bool key = false)
    {
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("HERD-AUTO", $"mówi: {text}");
        if (key) Speech.SayVerbatim(text, context);
        else Speech.Say(text, interrupt: false, context: context, allowRepeat: true);
        History.Add(text);
    }

    private static void StepBuild()
    {
        bool more;
        try { more = _build.MoveNext(); }
        catch (Exception ex) { ModLog.Line("HERD-AUTO", $"siatka: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); more = false; _grid = null; }
        if (!more) _build = null;
    }

    private static IEnumerator<bool> BuildGrid(IHerdSequence s)
    {
        var t0 = Now;
        var a = s.Area;
        float fy = s.FloorY;
        int mask = s.AreaMask;
        var g = HerdGrid.Make(a.xMin, a.yMin, a.xMax, a.yMax, 0.1f);
        int done = 0;
        PathPlanner.Sync();
        for (int iz = 0; iz < g.NZ; iz++)
        {
            for (int ix = 0; ix < g.NX; ix++)
            {
                float x = g.CX(ix), z = g.CZ(iz);
                var f = PathPlanner.FloorAt(x, z, fy);
                if (f.HasValue && PathPlanner.BodyFits(new Vector3(x, f.Value, z), PathPlanner.BodyRadius)) g.Player[g.Idx(ix, iz)] = 1;
                try
                {
                    if (NavMesh.SamplePosition(new Vector3(x, fy + 0.05f, z), out NavMeshHit hit, 0.3f, mask)
                        && Mathf.Abs(hit.position.y - fy) < 0.3f && new Vector2(hit.position.x - x, hit.position.z - z).magnitude < 0.06f)
                        g.Small[g.Idx(ix, iz)] = 1;
                }
                catch { }
                if (++done % 350 == 0) yield return true;
            }
        }
        var feet = WorldRefs.FeetOrZero;
        int sx = g.IX(feet.x), sz = g.IZ(feet.z);
        var keep = new bool[g.NX * g.NZ];
        var q = new Queue<int>();
        for (int r = 0; r <= 4 && q.Count == 0; r++)
            for (int dz = -r; dz <= r && q.Count == 0; dz++)
                for (int dx = -r; dx <= r && q.Count == 0; dx++)
                    if (g.In(sx + dx, sz + dz) && g.Player[g.Idx(sx + dx, sz + dz)] != 0) { keep[g.Idx(sx + dx, sz + dz)] = true; q.Enqueue(g.Idx(sx + dx, sz + dz)); }
        while (q.Count > 0)
        {
            int i = q.Dequeue();
            int ix = i % g.NX, iz = i / g.NX;
            for (int k = 0; k < 4; k++)
            {
                int jx = ix + (k == 0 ? 1 : k == 1 ? -1 : 0), jz = iz + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (!g.In(jx, jz)) continue;
                int j = g.Idx(jx, jz);
                if (keep[j] || g.Player[j] == 0) continue;
                keep[j] = true;
                q.Enqueue(j);
            }
        }
        int player = 0, small = 0;
        for (int i = 0; i < keep.Length; i++)
        {
            if (!keep[i]) g.Player[i] = 0;
            player += g.Player[i];
            small += g.Small[i];
        }
        yield return true;
        var goal = s.GoalPoint;
        float dy = goal.y - fy;
        float flatR = Mathf.Sqrt(Mathf.Max(0.01f, s.GoalRadius * s.GoalRadius - dy * dy)) - 0.05f;
        g.ComputeDist(goal.x, goal.z, flatR);
        _grid = g;
        Planner.G = g;
        Planner.FleeR = s.FleeRadius;
        int reach = 0;
        for (int i = 0; i < g.Dist.Length; i++) if (!float.IsPositiveInfinity(g.Dist[i])) reach++;
        ModLog.Line("HERD-AUTO", FormattableString.Invariant($"siatka gotowa w {Now - t0:F1} s: {g.NX}×{g.NZ} komórek, gracz {player}, małe postacie {small}, z drogą do celu {reach}; cel {goal.x:F2};{goal.y:F2};{goal.z:F2}, promień {s.GoalRadius:F2} (w poziomie {flatR:F2}), podłoga {fy:F2}"));
        if (Settings.DevWalkRun.Value) Dump(g);
    }

    private static void Dump(HerdGrid g)
    {
        try
        {
            string dir = Path.Combine(ModLog.BaseDir, "dumps");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"dump-zaganianie-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");
            File.WriteAllText(path, g.Serialize());
            ModLog.Line("HERD-AUTO", $"siatka zapisana do zrzutu {Path.GetFileName(path)}");
        }
        catch (Exception ex) { ModLog.Line("HERD-AUTO", "zrzut siatki: " + ex.Message); }
    }

    private static void ZeroMoves()
    {
        if (!_drovePrev) return;
        _drovePrev = false;
        var pm = WorldRefs.PlayerMove;
        try { if (pm != null) { pm.moveV = 0; pm.moveH = 0; } } catch { }
    }

    public static void Drive()
    {
        var pm = WorldRefs.PlayerMove;
        if (!Active || pm == null || GameplayGate.Mode != GameplayMode.Walk || _grid == null)
        {
            ZeroMoves();
            return;
        }
        var feet = WorldRefs.FeetOrZero;
        try
        {
            if (_go)
            {
                float desired = Geo.Bearing(feet, new Vector3(_aimX, feet.y, _aimZ));
                pm.rotX = Geo.Norm360(desired);
            }
            pm.moveV = _go ? 1 : 0;
            pm.moveH = 0;
            if (_go && pm.animationHeadWalkTime == 0f) pm.animationHeadWalkTime = 0.001f;
            GameRefs.ResetAfk();
        }
        catch (Exception ex) { ModLog.Verbose("HERD-AUTO", "drive: " + ex.Message); }
        _drovePrev = true;

        if (_go)
        {
            if (new Vector2(feet.x - _stuckPos.x, feet.z - _stuckPos.z).magnitude > 0.15f) { _stuckPos = feet; _stuckAt = Now; }
            else if (Now - _stuckAt > 1.0f)
            {
                _stuckAt = Now;
                ModLog.Line("HERD-AUTO", FormattableString.Invariant($"utknięcie w {feet.x:F2};{feet.z:F2} w drodze do {_aimX:F2};{_aimZ:F2} ({Planner.ModeNote})"));
            }
        }
        else { _stuckAt = Now; _stuckPos = feet; }
    }

    public static bool HandleKeys(bool shift, bool alt)
    {
        if (!Available) return false;
        if (Input.Keys.Pressed(Input.Keys.ItemRead) && shift && !alt) { Toggle(); return true; }
        if (!_on) return false;
        if ((Input.Keys.Pressed(Input.Keys.ItemRead) && alt) || (Input.Keys.Pressed(Input.Keys.Use) && shift) || Input.Keys.Pressed(Input.Keys.RemoteUse))
        {
            ModLog.Line("WALK-KEY", "działanie w czasie zaganiania: automat prowadzi");
            Speech.SayVerbatim(T("herd.blocked"), "walk-nav");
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
            _go = false;
            ModLog.Line("HERD-AUTO", "gracz zatrzymał automat (Shift z Home)");
            Say(T("herd.stopped"), "herd-auto", key: true);
        }
        else
        {
            _on = true;
            _userStopped = false;
            Planner.Reset();
            Planner.G = _grid;
            if (_grid == null && _build == null) _build = BuildGrid(_seq);
            try { Locomotion.StopIfMarching("automat zaganiania"); } catch { }
            ModLog.Line("HERD-AUTO", "gracz włączył automat (Shift z Home)");
            Say(T("herd.start"), "herd-auto", key: true);
        }
    }

    public static bool Answer(int n, bool second)
    {
        if (n != 4 || second || !Available || !GameplayGate.InWalkFamily) return false;
        int left = Math.Max(0, Need - Math.Max(0, SafeCount(_seq)));
        string text = Story.GoalWatcher.Current() + " " + _seq.RemainingText(left) + " " + T(_on ? "herd.status_on" : "herd.status_off");
        Speech.SayVerbatim(text, "f4");
        return true;
    }
}
