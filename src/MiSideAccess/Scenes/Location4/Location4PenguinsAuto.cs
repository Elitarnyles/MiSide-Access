#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using UnityEngine;
using UnityEngine.AI;

namespace MiSideAccess.Scenes.Location4;

internal static class PenguinsAuto
{
    private static MT_GameCnowballs _g;
    private static readonly PenguinsAutoCore Core = new();
    private static readonly AgentPaths Paths = new();
    private static readonly PenguinsAutoCore.State St = new();
    private static bool _patched, _active, _played;
    private static int _scope, _scopeFrame = -1, _ax, _az;
    private static int _steps, _mapSteps, _fallbacks, _pathCalls, _pathFails, _maps;
    private static float _mapAt;

    public static bool On => Playing;

    internal static int Steps => _steps;
    internal static int Maps => _maps;
    internal static int PathFails => _pathFails;
    internal static int PathCalls => _pathCalls;

    public static void Attach(MT_GameCnowballs g)
    {
        _g = g;
        _override = null;
        _active = _played = _direct = false;
        _prepared = false; _grid = null; _cdAt = -1f; _grids = 0;
        _steps = _fallbacks = _pathCalls = _pathFails = _maps = 0;
        Core.Reset();
        Paths.Reset(g);
        EnsurePatches();
        ModLog.Line("TV-PENGUIN-AUTO", $"gra na ekranie; automat {(Settings.PenguinsAutoPlay.Value ? "włączony (PenguinsAutoPlay)" : "wyłączony w ustawieniach (Shift z Home go włącza)")}");
    }

    public static void Detach()
    {
        if (_g != null) ModLog.Line("TV-PENGUIN-AUTO", $"koniec gry: map z automatem {_maps}, kroków {_steps}, dróg {_pathCalls}, nieudanych {_pathFails}");
        _g = null;
        _active = false;
        Paths.Dispose();
    }

    public static string Toggle()
    {
        if (_g == null) return null;
        _override = !Playing;
        ModLog.Line("TV-PENGUIN-AUTO", Playing ? "gracz włączył automat (Shift z Home)" : "gracz zatrzymał automat (Shift z Home)");
        return Location4Strings.Get(Playing ? "p.auto_on" : "p.auto_off");
    }

    private static bool? _override;

    private static bool Playing => _g != null && (_override ?? Settings.PenguinsAutoPlay.Value);
    public static string MapSentence(int map) => Playing ? Location4Strings.Get(map <= 1 ? "p.auto_map1" : "p.auto_map") : null;

    private static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("TV-PENGUIN-AUTO", "brak Harmony: automat nie wejdzie"); return; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        int ok = 0;
        try
        {
            h.Patch(typeof(MT_GameCnowballs).GetMethod("FixedUpdate"), prefix: new HarmonyMethod(typeof(PenguinsAuto).GetMethod(nameof(FixedPre), flags)), postfix: new HarmonyMethod(typeof(PenguinsAuto).GetMethod(nameof(FixedPost), flags)));
            ok++;
        }
        catch (Exception ex) { ModLog.Line("TV-PENGUIN-AUTO", $"łatka na FixedUpdate NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try
        {
            h.Patch(typeof(MT_GameCnowballs).GetMethod("Update"), prefix: new HarmonyMethod(typeof(PenguinsAuto).GetMethod(nameof(ScopeIn), flags)), postfix: new HarmonyMethod(typeof(PenguinsAuto).GetMethod(nameof(ScopeOut), flags)));
            ok++;
        }
        catch (Exception ex) { ModLog.Line("TV-PENGUIN-AUTO", $"łatka na Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try
        {
            var ga = typeof(UnityEngine.Input).GetMethod("GetAxis", new[] { typeof(string) });
            h.Patch(ga, postfix: new HarmonyMethod(typeof(PenguinsAuto).GetMethod(nameof(AxisPost), flags)));
            ok++;
        }
        catch (Exception ex) { ModLog.Line("TV-PENGUIN-AUTO", $"łatka na Input.GetAxis NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("TV-PENGUIN-AUTO", $"łatki automatu: {ok} z 3 (zakres metod klatki gry i odczyt osi)");
    }

    private static void ScopeIn()
    {
        int f = Time.frameCount;
        if (_scopeFrame != f) { _scope = 0; _scopeFrame = f; }
        _scope++;
    }

    private static void ScopeOut() { if (_scope > 0) _scope--; }

    private static void AxisPost(string __0, ref float __result)
    {
        if (!_active || _scope <= 0 || _scopeFrame != Time.frameCount) return;
        if (__0 == "Horizontal") { __result = _direct ? 0f : _ax; _axisHits++; }
        else if (__0 == "Vertical") { __result = _direct ? 0f : _az; _axisHits++; }
    }

    private static readonly Dictionary<int, int> Ids = new();
    private static int _axisHits, _nonZero;
    private static bool _direct;

    private static void FixedPost()
    {
        ScopeOut();
        if (!_active || !_direct || _g == null) return;
        try
        {
            var rb = _g.playerRb;
            float k = 8f * Time.fixedDeltaTime;
            rb.velocity = rb.velocity + new Vector3(_ax * k, 0f, _az * k);
        }
        catch { }
    }

    private static void FixedPre(MT_GameCnowballs __instance)
    {
        ScopeIn();
        try
        {
            if (_g == null || __instance == null || __instance.Pointer != _g.Pointer) { _active = false; return; }
            bool play = false;
            try { play = _g.play; } catch { }
            if (!play || !Playing) { if (_active) MapOver(); _active = false; return; }
            bool first = !_active;
            if (!_active)
            {
                _active = true; _mapAt = Time.realtimeSinceStartup; _maps++; Core.Reset(); Core.Dt = Time.fixedDeltaTime; _mapSteps = _nonZero = _axisHits = 0; _played = true;
                if (!_prepared || !IdsMatch()) Prepare("start mapy");
                ModLog.Line("TV-PENGUIN-AUTO", FormattableString.Invariant($"mapa {_maps}: automat gra (krok fizyki {Time.fixedDeltaTime:F4} s; drogi: {(_grid != null ? "kratka z promieni fizyki" : "siatka nawigacji, zapas")})"));
            }
            Fill();
            if (first) TraceBalls();
            var (x, z) = Core.Step(St, _grid != null ? _grid : Paths);
            _ax = x; _az = z;
            _steps++; _mapSteps++;
            if (x != 0 || z != 0) _nonZero++;
            if (!_direct && _nonZero > 15 && _axisHits == 0) { _direct = true; ModLog.Line("TV-PENGUIN-AUTO", "gra nie czyta osi przez łatkę: automat daje tę samą siłę wprost na ciało pingwina"); }
            if (_mapSteps % 15 == 0) Trace(x, z);
            if (_mapSteps == 30) ModLog.Line("TV-PENGUIN-AUTO", $"mapa {_maps}: po 30 krokach cel {Core.Target}, następny {Core.NextTarget}, kulek {St.Balls.Count}, osie {x} {z}, kroków z ruchem {_nonZero}, odczytów osi {_axisHits}");
        }
        catch (Exception ex)
        {
            _active = false;
            if (_fallbacks++ < 3) ModLog.Line("TV-PENGUIN-AUTO", $"krok automatu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
        }
    }

    private static void Trace(int x, int z)
    {
        ModLog.Line("TV-PENGUIN-TRACE", FormattableString.Invariant($"k{_mapSteps} ty {St.P} v {St.PV} Mita {St.M} cel {Core.Target} celowanie {Core.LastAim}{(Core.LastDirect ? " (kulka)" : " (zakręt)")} osie {x} {z} kulek {St.Balls.Count} zablokowań {Core.Stucks}"));
    }

    private static void TraceBalls()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var b in St.Balls) sb.Append(FormattableString.Invariant($" {b.Id}:{b.P}"));
        string g = "?";
        try { var t = _g.transform; g = FormattableString.Invariant($"{t.position.x:F2};{t.position.y:F2};{t.position.z:F2} obrót {t.eulerAngles.y:F0}"); } catch { }
        ModLog.Line("TV-PENGUIN-TRACE", $"mapa {_maps}: gra w {g}; kulki{sb}");
    }

    private static void MapOver()
    {
        ModLog.Line("TV-PENGUIN-AUTO", FormattableString.Invariant($"mapa {_maps}: automat skończył po {Time.realtimeSinceStartup - _mapAt:F1} s; kroków {_mapSteps}, z ruchem {_nonZero}, odczytów osi {_axisHits}, siła wprost: {(_direct ? "tak" : "nie")}; zablokowań celu {Core.Stucks}; planów {Core.Plans}, drogi: {(_grid != null ? $"kratka, pól {_grid.Fields}" : "siatka nawigacji")}, wywołań siatki {_pathCalls}, nieudanych {_pathFails}"));
        _prepared = false; _grid = null; _cdAt = -1f;
    }

    private const float GridCell = 0.1f, GridInfl = 0.30f;
    private static PenguinsGrid _grid;
    private static bool _prepared;
    private static float _cdAt = -1f;
    private static int _grids;

    internal static int Grids => _grids;

    public static void CountdownTick(bool starting, bool countdown)
    {
        if (_g == null) return;
        float now = Time.realtimeSinceStartup;
        if (starting && !_active) { _prepared = false; _grid = null; _cdAt = now; }
        if (!countdown || !Playing || _active || _prepared || _cdAt < 0f) return;
        if (now - _cdAt >= 0.4f) Prepare("odliczanie");
    }

    private static bool IdsMatch()
    {
        if (Ids.Count == 0) return false;
        try
        {
            var bo = _g.ballsObjects;
            if (bo == null) return false;
            for (int i = 0; i < bo.Count; i++)
            {
                var b = bo[i];
                if (b != null && b.activeInHierarchy && !Ids.ContainsKey(b.GetInstanceID())) return false;
            }
            return true;
        }
        catch { return false; }
    }

    private static void Prepare(string why)
    {
        _prepared = true;
        _grid = null;
        Ids.Clear();
        try { Fill(); } catch (Exception ex) { ModLog.Line("TV-PENGUIN-AUTO", $"kratka ({why}): stanu gry nie da się odczytać: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return; }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try { _grid = BuildGrid(why, sw); }
        catch (Exception ex) { _grid = null; ModLog.Line("TV-PENGUIN-AUTO", $"kratka ({why}) NIE powstała: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}; drogi z siatki nawigacji"); }
        if (_grid != null) _grids++;
    }

    private static PenguinsGrid BuildGrid(string why, System.Diagnostics.Stopwatch sw)
    {
        var t = _g.transform;
        var prb = _g.playerRb;
        float y = prb.position.y + 0.5f;
        float minx = float.MaxValue, maxx = float.MinValue, minz = float.MaxValue, maxz = float.MinValue;
        foreach (var (lx, lz) in new[] { (-11f, -7f), (11f, -7f), (11f, 7f), (-11f, 7f) })
        {
            var w = t.TransformPoint(new Vector3(lx, 0f, lz));
            minx = Mathf.Min(minx, w.x); maxx = Mathf.Max(maxx, w.x); minz = Mathf.Min(minz, w.z); maxz = Mathf.Max(maxz, w.z);
        }
        float x0 = minx, z0 = minz;
        int nx = (int)Mathf.Ceil((maxx - minx) / GridCell) + 1, nz = (int)Mathf.Ceil((maxz - minz) / GridCell) + 1;
        if (nx < 50 || nz < 50 || nx > 400 || nz > 400) throw new InvalidOperationException($"kratka {nx} na {nz} poza zakresem");
        var balls = new HashSet<IntPtr>();
        var bo = _g.ballsObjects;
        if (bo != null) for (int i = 0; i < bo.Count; i++) { var b = bo[i]; if (b != null) balls.Add(b.Pointer); }
        var wall = new Dictionary<IntPtr, bool>();
        var names = new List<string>();
        var pts = new List<V2>(8192);
        int casts = 0;
        float lenX = (nx - 1) * GridCell, lenZ = (nz - 1) * GridCell;
        for (int j = 0; j < nz; j++)
        {
            float z = z0 + j * GridCell;
            Sweep(new Vector3(x0 - 0.5f, y, z), Vector3.right, lenX + 1f, pts, wall, names, balls, ref casts);
            Sweep(new Vector3(x0 + lenX + 0.5f, y, z), Vector3.left, lenX + 1f, pts, wall, names, balls, ref casts);
            if (sw.ElapsedMilliseconds > 2500) throw new TimeoutException("promienie dłużej niż 2,5 s");
        }
        for (int i = 0; i < nx; i++)
        {
            float x = x0 + i * GridCell;
            Sweep(new Vector3(x, y, z0 - 0.5f), Vector3.forward, lenZ + 1f, pts, wall, names, balls, ref casts);
            Sweep(new Vector3(x, y, z0 + lenZ + 0.5f), Vector3.back, lenZ + 1f, pts, wall, names, balls, ref casts);
            if (sw.ElapsedMilliseconds > 2500) throw new TimeoutException("promienie dłużej niż 2,5 s");
        }
        long rayMs = sw.ElapsedMilliseconds;
        var ballPos = new V2[Ids.Count];
        foreach (var kv in Paths.Balls) if (kv.Key >= 0 && kv.Key < ballPos.Length) ballPos[kv.Key] = new V2(kv.Value.x, kv.Value.z);
        var grid = new PenguinsGrid(x0, z0, nx, nz, GridCell, PenguinsGrid.FromPoints(pts, GridInfl, x0, z0, nx, nz, GridCell), ballPos);
        int reach = 0, onBlock = 0;
        for (int k = 0; k < ballPos.Length; k++) { if (grid.Reachable(St.P, k)) reach++; if (grid.Blocked(ballPos[k])) onBlock++; }
        int blocked = grid.Block.Count(b => b);
        bool youFree = !grid.Blocked(St.P), mitaFree = !grid.Blocked(St.M);
        bool ok = pts.Count >= 100 && ballPos.Length > 0 && reach * 10 >= ballPos.Length * 9;
        ModLog.Line("TV-PENGUIN-AUTO", FormattableString.Invariant($"kratka ({why}): {nx} na {nz} co {GridCell:F1} m, obrys {GridInfl:F2} m, wysokość {y:F2}; promieni {casts}, punktów ścian {pts.Count}, zderzaczy ścian {names.Count} ({string.Join(", ", names.Take(8))}); zajętych komórek {blocked}; kulek {ballPos.Length}, osiągalnych {reach}, na zajętym {onBlock}; ty na wolnym: {(youFree ? "tak" : "nie")}, Mita: {(mitaFree ? "tak" : "nie")}; promienie {rayMs} ms, razem {sw.ElapsedMilliseconds} ms; {(ok ? "przyjęta" : "ODRZUCONA, drogi z siatki nawigacji")}"));
        if (TestGuards.Installed) DumpGrid(t, y, pts, ballPos);
        return ok ? grid : null;
    }

    private static void Sweep(Vector3 origin, Vector3 dir, float len, List<V2> pts, Dictionary<IntPtr, bool> wall, List<string> names, HashSet<IntPtr> balls, ref int casts)
    {
        float done = 0f;
        for (int guard = 0; guard < 60 && done < len; guard++)
        {
            casts++;
            var hits = Physics.RaycastAll(origin + dir * done, dir, len - done, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return;
            float nearest = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.distance < nearest) nearest = h.distance;
                Collider c = null;
                try { c = h.collider; } catch { }
                if (c == null) continue;
                if (!wall.TryGetValue(c.Pointer, out bool isWall))
                {
                    isWall = true;
                    try { if (c.attachedRigidbody != null) isWall = false; } catch { }
                    try
                    {
                        var go = c.gameObject;
                        if (balls.Contains(go.Pointer)) isWall = false;
                        else { var par = go.transform.parent; if (par != null && balls.Contains(par.gameObject.Pointer)) isWall = false; }
                        if (isWall) names.Add(go.name);
                    }
                    catch { }
                    wall[c.Pointer] = isWall;
                }
                if (!isWall) continue;
                var p = h.point;
                pts.Add(new V2(p.x, p.z));
            }
            if (nearest == float.MaxValue) return;
            done += nearest + 0.02f;
        }
    }

    private static void DumpGrid(Transform t, float y, List<V2> pts, V2[] balls)
    {
        try
        {
            string fn = System.IO.Path.Combine(ModLog.LogDir, $"penguin-grid-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}-{_grids + 1}.txt");
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(FormattableString.Invariant($"# punkty ścian w układzie gry (x z); gra w {t.position.x:F3};{t.position.y:F3};{t.position.z:F3}, obrót {t.eulerAngles.y:F1}"));
            foreach (var b in balls) { var l = t.InverseTransformPoint(new Vector3(b.X, y, b.Z)); sb.AppendLine(FormattableString.Invariant($"# kulka {l.x:F3} {l.z:F3}")); }
            foreach (var p in pts) { var l = t.InverseTransformPoint(new Vector3(p.X, y, p.Z)); sb.AppendLine(FormattableString.Invariant($"{l.x:F3} {l.z:F3}")); }
            System.IO.File.WriteAllText(fn, sb.ToString());
            ModLog.Line("TV-PENGUIN-AUTO", $"kratka: punkty ścian zapisane do {System.IO.Path.GetFileName(fn)}");
        }
        catch (Exception ex) { ModLog.Line("TV-PENGUIN-AUTO", $"kratka: zapis punktów nie wyszedł: {ex.GetType().Name}"); }
    }

    private static V2 Flat(Vector3 v) => new(v.x, v.z);

    private static void Fill()
    {
        var prb = _g.playerRb;
        var mrb = _g.rbMita;
        St.P = Flat(prb.position); St.PV = Flat(prb.velocity);
        St.M = Flat(mrb.position); St.MV = Flat(mrb.velocity);
        St.Balls.Clear();
        Paths.Balls.Clear();
        var bo = _g.ballsObjects;
        if (bo != null)
            for (int i = 0; i < bo.Count; i++)
            {
                var b = bo[i];
                if (b == null || !b.activeInHierarchy) continue;
                int inst = b.GetInstanceID();
                if (!Ids.TryGetValue(inst, out int id)) { id = Ids.Count; Ids[inst] = id; }
                var p = b.transform.position;
                St.Balls.Add(new PenguinsAutoCore.Ball { Id = id, P = Flat(p) });
                Paths.Balls[id] = p;
            }
        Paths.Y = prb.position.y;
        St.MitaTarget = -1;
        try
        {
            var d = Flat(_g.navigationMita.destination);
            float best = 0.6f;
            foreach (var b in St.Balls) { float l = (b.P - d).Len; if (l < best) { best = l; St.MitaTarget = b.Id; } }
        }
        catch { }
    }

    private sealed class AgentPaths : IPenguinPaths
    {
        public readonly Dictionary<int, Vector3> Balls = new();
        public float Y;
        private GameObject _go;
        private NavMeshAgent _agent;
        private NavMeshPath _path;
        private bool _broken;

        public void Reset(MT_GameCnowballs g)
        {
            Dispose();
            _broken = false;
            try
            {
                _go = new GameObject("MiSideAccess penguin paths");
                UnityEngine.Object.DontDestroyOnLoad(_go);
                _go.transform.position = g.playerRb.position;
                _agent = _go.AddComponent<NavMeshAgent>();
                _agent.agentTypeID = g.navigationMita.agentTypeID;
                try { _agent.speed = 0f; } catch { }
                _path = new NavMeshPath();
                ModLog.Line("TV-PENGUIN-AUTO", $"agent dróg: typ {_agent.agentTypeID}, na siatce: {SafeOnMesh()}");
            }
            catch (Exception ex) { _broken = true; ModLog.Line("TV-PENGUIN-AUTO", $"agent dróg NIE powstał: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}; drogi prosto"); }
        }

        private string SafeOnMesh() { try { return _agent.isOnNavMesh ? "tak" : "nie"; } catch { return "?"; } }

        public void Dispose()
        {
            try { if (_go != null) UnityEngine.Object.Destroy(_go); } catch { }
            _go = null; _agent = null;
        }

        private bool Calc(Vector3 from, Vector3 to, out float length, out V2 first)
        {
            length = new V2(to.x - from.x, to.z - from.z).Len;
            first = new V2(to.x, to.z);
            if (_broken || _agent == null) return false;
            _pathCalls++;
            try
            {
                if (!_agent.Warp(new Vector3(from.x, Y, from.z))) { _pathFails++; return false; }
                if (!_agent.CalculatePath(new Vector3(to.x, Y, to.z), _path)) { _pathFails++; return false; }
                var c = _path.corners;
                if (c == null || c.Length < 2) { _pathFails++; return false; }
                float len = new V2(c[0].x - from.x, c[0].z - from.z).Len;
                for (int i = 1; i < c.Length; i++) len += new V2(c[i].x - c[i - 1].x, c[i].z - c[i - 1].z).Len;
                length = len;
                int k = 1;
                while (k < c.Length - 1 && new V2(c[k].x - from.x, c[k].z - from.z).Len < 0.05f) k++;
                first = k == c.Length - 1 ? new V2(to.x, to.z) : new V2(c[k].x, c[k].z);
                return true;
            }
            catch (Exception ex)
            {
                _pathFails++;
                if (_pathFails <= 3) ModLog.Line("TV-PENGUIN-AUTO", $"droga: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
                if (_pathFails > 50 && _pathFails * 2 > _pathCalls) { _broken = true; ModLog.Line("TV-PENGUIN-AUTO", "drogi po siatce nie działają: dalej prosto"); }
                return false;
            }
        }

        public bool ToBall(V2 from, int ball, out float length, out V2 first)
        {
            if (!Balls.TryGetValue(ball, out var to)) { length = 0f; first = from; return false; }
            return Calc(new Vector3(from.X, Y, from.Z), to, out length, out first);
        }

        public float BallToBall(int a, int b)
        {
            if (!Balls.TryGetValue(a, out var pa) || !Balls.TryGetValue(b, out var pb)) return 0f;
            Calc(pa, pb, out float len, out _);
            return len;
        }
    }
}

internal static class PenguinsCloth
{
    private const string ClothKey = "Chirfns";
    private static float _at = float.NegativeInfinity;
    private static bool _has;

    public static bool Has(bool force = false)
    {
        float now = Time.realtimeSinceStartup;
        if (!force && now - _at < 2f) return _has;
        _at = now;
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
        _has = has;
        return has;
    }
}
#endif
