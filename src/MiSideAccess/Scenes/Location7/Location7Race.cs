#if FULL
using System.Diagnostics;
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location7;

internal sealed class Location7Race : IMinigame
{
    private const string Tag = "race";
    private readonly Location7Profile _p;
    private readonly Func<ArcadeMinimum> _arcade;
    private static Location7Race _cur;

    public Location7Race(Location7Profile p, Func<ArcadeMinimum> arcade) { _p = p; _arcade = arcade; }

    private static string S(string key) => Location7Strings.Get(key);

    private CarSpace_Main _main;
    private IntPtr _gamePtr;
    private float _findAt = float.NegativeInfinity;

    private CarSpace_Main Main
    {
        get
        {
            if (_main != null && WorldRefs.Alive(_main)) return _main;
            _main = null;
            float now = Time.realtimeSinceStartup;
            if (now - _findAt < 0.5f) return null;
            _findAt = now;
            try
            {
                var a = _p.Arcade;
                if (a == null || !WorldRefs.Alive(a)) return null;
                var g = a.game;
                if (g == null || !WorldRefs.Alive(g)) return null;
                var m = g.GetComponentInChildren<CarSpace_Main>(true);
                if (m != null) { _main = m; if (_gamePtr != g.Pointer) { _gamePtr = g.Pointer; Attach(m); } }
            }
            catch { }
            return _main;
        }
    }

    public string Id => "wyscig";
    public bool Active => Main != null;
    public bool KeepsWalkFamily => true;

    public bool OwnsScreen => Active;

    public string HoldSentence => S("rc.hold");
    public string Controls => S(Playing ? "rc.controls" : "rc.controls_manual");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;
    public void OnStart() { }
    public void OnStop() { }

    private static bool? _override;
    public static bool Playing => _cur != null && (_override ?? Settings.RaceAutoPlay.Value);

    private RaceTrack _track;
    private RaceDriveCore _drive;
    private RaceBossCore _bossCore;
    private Vector3[] _road;
    private Vector3[] _up;
    private double[] _s;
    private int _hint;
    private readonly Dictionary<IntPtr, int> _rivalHint = new();
    private ButtonLease _lease;
    private static bool _patched;
    private static int _scopeFrame = -1, _scope;
    private readonly Stopwatch _sw = new();
    private double _usSum, _usMax; private int _usN;

    private bool _wasPlay, _wasFinish, _wasBoss, _wasDestroyed, _saidStart, _saidWin;
    private int _hpWas = 3;
    private float _raceAt, _bossAt, _probeAt, _attachAt;
    private int _frames, _fails;
    public static int Deaths { get; private set; }
    public static int Hits { get; private set; }
    public static bool RaceFinished { get; private set; }
    public static int FinishPlace { get; private set; }
    public static int FinishCoins { get; private set; }
    public static bool BossWon { get; private set; }
    public static bool OnStartScreen { get; private set; }
    public static bool BossFight { get; private set; }
    public static bool InRace { get; private set; }
    public static int AutoFrames => _cur?._frames ?? 0;
    public static string StartSentence { get; private set; }
    public static float StartSaidAt { get; private set; } = -1f;

    private void Attach(CarSpace_Main m)
    {
        _cur = this;
        _override = null;
        _wasPlay = _wasFinish = _wasBoss = _wasDestroyed = _saidStart = _saidWin = false;
        _hpWas = 3; _frames = 0; _fails = 0; _usSum = _usMax = 0; _usN = 0;
        Deaths = Hits = 0; RaceFinished = BossWon = false; FinishPlace = FinishCoins = 0; StartSentence = null; StartSaidAt = -1f;
        _attachAt = Time.realtimeSinceStartup;
        _rivalHint.Clear();
        _hint = 0;
        BuildTrack(m);
        _lease = ButtonInputBridge.Lease(Tag, "Shift").WithAxes("Horizontal", "Vertical");
        ButtonInputBridge.EnsureInput();
        ButtonInputBridge.EnsureAxes();
        EnsurePatches();
        ModLog.Line("RACE-AUTO", $"gra z wyścigiem w automacie; automat {(Settings.RaceAutoPlay.Value ? "włączony (RaceAutoPlay)" : "wyłączony w ustawieniach (Shift z Home go włącza)")}; tor {(_track != null ? _track.Count + " punktów" : "BRAK")}");
    }

    private void BuildTrack(CarSpace_Main m)
    {
        _track = null;
        try
        {
            var vr = m.vectorRoad;
            int n = vr?.Count ?? 0;
            if (n != RaceTrackData.Count) { ModLog.Line("RACE-AUTO", $"punktów toru gry {n}, danych moda {RaceTrackData.Count}: automat wyścigu nie pojedzie (walka tak)"); return; }
            var raw = Convert.FromBase64String(RaceTrackData.Packed);
            _road = new Vector3[n]; _up = new Vector3[n]; _s = new double[n];
            var kap = new double[n]; var wl = new double[n]; var wr = new double[n]; var line = new double[n];
            for (int i = 0; i < n; i++)
            {
                _road[i] = vr[i];
                int o = i * 28;
                _up[i] = new Vector3(BitConverter.ToSingle(raw, o), BitConverter.ToSingle(raw, o + 4), BitConverter.ToSingle(raw, o + 8));
                wl[i] = BitConverter.ToSingle(raw, o + 12); wr[i] = BitConverter.ToSingle(raw, o + 16);
                line[i] = BitConverter.ToSingle(raw, o + 20); kap[i] = BitConverter.ToSingle(raw, o + 24);
                if (i > 0) _s[i] = _s[i - 1] + Vector3.Distance(_road[i], _road[i - 1]);
            }
            var coins = RaceTrackData.Coins.Select(c => ((double)c.S, (double)c.D)).ToArray();
            _track = new RaceTrack(_s, kap, wl, wr, line, coins, _s[RaceTrackData.FinishIndex]);
            _drive = new RaceDriveCore(_track);
            _bossCore = new RaceBossCore();
        }
        catch (Exception ex) { ModLog.Line("RACE-AUTO", $"tor: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); _track = null; }
        _bossCore ??= new RaceBossCore();
    }

    private static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("RACE-AUTO", "brak Harmony: automat nie wejdzie"); return; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        int ok = 0;
        try
        {
            h.Patch(typeof(CarSpace_Player).GetMethod("Update"), prefix: new HarmonyMethod(typeof(Location7Race).GetMethod(nameof(PlayerPre), flags)), postfix: new HarmonyMethod(typeof(Location7Race).GetMethod(nameof(PlayerPost), flags)));
            ok++;
            ModLog.Line("BUTTON-BRIDGE", "zakres: CarSpace_Player.Update (znacznik race)");
        }
        catch (Exception ex) { ModLog.Line("RACE-AUTO", $"łatka na CarSpace_Player.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try
        {
            h.Patch(typeof(CarSpace_Main).GetMethod("Update"), prefix: new HarmonyMethod(typeof(Location7Race).GetMethod(nameof(MainPre), flags)), postfix: new HarmonyMethod(typeof(Location7Race).GetMethod(nameof(MainPost), flags)));
            var ak = typeof(UnityEngine.Input).GetProperty("anyKeyDown").GetGetMethod();
            h.Patch(ak, postfix: new HarmonyMethod(typeof(Location7Race).GetMethod(nameof(AnyKeyPost), flags)) { priority = Priority.Last });
            ok++;
        }
        catch (Exception ex) { ModLog.Line("RACE-AUTO", $"łatka ekranu startu NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("RACE-AUTO", $"łatki automatu wyścigu: {ok} z 2 (metoda klatki auta gracza; ekran startu z osłoną lewego Ctrl)");
    }

    private static int _kick;
    public static int CtrlBlocked { get; private set; }
    public static int ModKeyBlocked { get; private set; }

    private static bool ModKeyDown()
    {
        foreach (var k in new[] { Keys.Help, Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4, Keys.HistoryBack, Keys.HistoryForward,
                                  Keys.ItemPrev, Keys.ItemNext, Keys.ItemRead, Keys.ItemDescribe, Keys.Where })
            if (k != KeyCode.None && UnityEngine.Input.GetKeyDown(k)) return true;
        return UnityEngine.Input.GetKeyDown(KeyCode.LeftShift) || UnityEngine.Input.GetKeyDown(KeyCode.RightShift) || UnityEngine.Input.GetKeyDown(KeyCode.RightControl);
    }

    internal static void TestKick() { _kick = 1; ModLog.Line("RACE-AUTO", "test: naciśnięcie klawisza na ekranie startu (Input.anyKeyDown w zakresie CarSpace_Main.Update)"); }

    private static void MainPre()
    {
        int f = Time.frameCount;
        if (_scopeFrame != f) { _scope = 0; _scopeFrame = f; }
        _scope++;
    }

    private static void MainPost() { if (_scope > 0) _scope--; }

    private static void AnyKeyPost(ref bool __result)
    {
        if (_scopeFrame != Time.frameCount || _scope <= 0) return;
        if (_kick > 0) { _kick = 0; __result = true; return; }
        if (!__result) return;
        try
        {
            if (UnityEngine.Input.GetKeyDown(KeyCode.Return) || UnityEngine.Input.GetKeyDown(KeyCode.KeypadEnter) || UnityEngine.Input.GetKeyDown(KeyCode.Space)) return;
            if (UnityEngine.Input.GetKeyDown(KeyCode.LeftControl))
            {
                __result = false;
                if (CtrlBlocked++ < 5) ModLog.Line("RACE-AUTO", "lewy Ctrl na ekranie startu: gra go nie widzi (nie rusza wyścigu)");
            }
            else if (ModKeyDown())
            {
                __result = false;
                if (ModKeyBlocked++ < 5) ModLog.Line("RACE-AUTO", "klawisz moda na ekranie startu: gra go nie widzi (nie rusza wyścigu)");
            }
        }
        catch { }
    }

    private static void PlayerPost() => ButtonInputBridge.Exit();

    private static void PlayerPre(CarSpace_Player __instance)
    {
        ButtonInputBridge.Enter(Tag);
        var me = _cur;
        if (me == null) return;
        try { me.Step(__instance); }
        catch (Exception ex) { if (me._fails++ < 3) ModLog.Line("RACE-AUTO", $"krok automatu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private void Step(CarSpace_Player pl)
    {
        var m = _main;
        if (m == null || pl == null || !WorldRefs.Alive(m)) return;
        var car = pl.carController;
        if (car == null) return;
        float now = Time.realtimeSinceStartup;
        Watch(m, pl, car, now);
        if (!Playing || Time.timeScale <= 0f || _lease == null) return;
        if (!pl.play) return;
        int f = Time.frameCount;
        int h; bool shift; string why;
        _sw.Restart();
        if (m.boss) { var o = BossFrame(m, pl, car); h = o.Horizontal; shift = o.Shift; why = o.Why; }
        else if (!m.finish && _track != null) { var o = RaceFrame(m, pl, car); h = o.Horizontal; shift = o.Shift; why = o.Why; }
        else return;
        _sw.Stop();
        double us = _sw.Elapsed.TotalMilliseconds * 1000.0; _usSum += us; _usN++; if (us > _usMax) _usMax = us;
        _lease.Set(f, null, shift ? new[] { "Shift" } : null);
        _lease.SetAxes(f, new[] { ("Horizontal", (float)h), ("Vertical", 1f) });
        _frames++;
        _lastWhy = why;
    }

    private string _lastWhy = "-";

    private RaceCarModel Model(CarSpace_Car car) => new RaceCarModel { SpeedMax = car.speedMax, SpeedRotate = car.speedRotate, Accel = ModelAccel, Drag = ModelDrag };

    internal static double ModelAccel = 0.5, ModelDrag = 2.0;

    private readonly RaceDriveCore.Input _rin = new();
    private readonly RaceBossCore.Input _bin = new();

    private RaceCarState TrackState(Vector3 pos, Vector3 fwd, Vector3 vel, ref int hint, double sf, double fn)
    {
        int n = _road.Length;
        int best = hint; float bd = float.MaxValue;
        int lo = Math.Max(0, hint - 8), hi = Math.Min(n - 1, hint + 16);
        if (hint <= 0 || hint >= n) { lo = 0; hi = n - 1; }
        for (int i = lo; i <= hi; i++) { float d = (pos - _road[i]).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
        hint = best;
        int a = Math.Max(0, best - 1), b = Math.Min(n - 1, best + 1);
        Vector3 t = (_road[b] - _road[a]).normalized;
        Vector3 up = _up[best];
        Vector3 r = Vector3.Cross(up, t).normalized;
        Vector3 dp = pos - _road[best];
        double s = _s[best] + Vector3.Dot(dp, t);
        double d2 = Vector3.Dot(dp, r);
        double psi = Math.Atan2(Vector3.Dot(fwd, r), Vector3.Dot(fwd, t));
        return new RaceCarState { S = s, D = d2, Psi = psi, Vt = Vector3.Dot(vel, t), Vr = Vector3.Dot(vel, r), Sf = sf, Fn = fn };
    }

    private RaceDriveCore.Output RaceFrame(CarSpace_Main m, CarSpace_Player pl, CarSpace_Car car)
    {
        var tr = car.car;
        var rb = car.physicCar;
        _drive.Model = Model(car);
        _rin.Car = TrackState(tr.position, tr.forward, rb != null ? rb.velocity : Vector3.zero, ref _hint, car.speedForward, car.forceNitro);
        _rin.Rivals.Clear();
        var en = m.enemys;
        if (en != null)
            for (int i = 0; i < en.Length; i++)
            {
                var e = en[i]?.carEnemy;
                if (e == null || e.car == null) continue;
                var ep = e.car.position;
                if (!_rivalHint.TryGetValue(e.Pointer, out int eh)) eh = 0;
                var es = TrackState(ep, e.car.forward, e.physicCar != null ? e.physicCar.velocity : Vector3.zero, ref eh, e.speedForward, 1);
                _rivalHint[e.Pointer] = eh;
                _rin.Rivals.Add(new RaceDriveCore.Rival { S = es.S, D = es.D, V = es.Vt });
            }
        _rin.NitroReady = pl.nitro <= 0f && car.forceNitro <= 1f && pl.nitroCan;
        _rin.Carry = car.timeRotate != 0 ? Math.Sign(car.timeRotate) : 0;
        _rin.FrameDt = Math.Max(0.004, Time.deltaTime);
        return _drive.Frame(_rin);
    }

    private readonly Dictionary<IntPtr, (CarSpace_Roket R, CarSpace_Crystall C)> _inf = new();

    private RaceBossCore.Output BossFrame(CarSpace_Main m, CarSpace_Player pl, CarSpace_Car car)
    {
        var tr = car.car;
        var rb = car.physicCar;
        _bossCore.Model = Model(car);
        var p = tr.position; var fw = tr.forward; var v = rb != null ? rb.velocity : Vector3.zero;
        _bin.Car = new RaceCarState { S = p.z, D = p.x, Psi = Math.Atan2(fw.x, fw.z), Vt = v.z, Vr = v.x, Sf = car.speedForward, Fn = car.forceNitro };
        var boss = m.bossEnemy;
        _bin.Attack = boss != null ? boss.indexAttack : 0;
        _bin.AttackOn = boss != null && boss.attack;
        _bin.LaserShots = boss != null ? boss.laserCountShoot : 0;
        _bin.LaserLane = boss != null ? boss.laserIndexAttack : 1;
        _bin.LaserTime = boss != null ? boss.laserTimeShoot : 0;
        _bin.Rockets.Clear(); _bin.Crystals.Clear();
        var list = m.objectsInfinity;
        if (_inf.Count > 400) _inf.Clear();
        if (list != null)
            for (int i = 0; i < list.Count; i++)
            {
                var go = list[i];
                if (go == null || !go.activeInHierarchy) continue;
                if (!_inf.TryGetValue(go.Pointer, out var pair)) { pair = (go.GetComponent<CarSpace_Roket>(), go.GetComponent<CarSpace_Crystall>()); _inf[go.Pointer] = pair; }
                if (pair.R != null)
                {
                    var pf = pair.R.placeFinish;
                    double dz = pf != null ? pf.transform.position.z - p.z : pair.R.distance;
                    _bin.Rockets.Add(new RaceBossCore.Rocket { X = pair.R.posX, Dz = dz });
                }
                else if (pair.C != null)
                {
                    var cp = go.transform.position;
                    _bin.Crystals.Add(new RaceBossCore.Crystal { X = cp.x, Dz = cp.z - p.z });
                }
            }
        var sc = m.scanner;
        _bin.Drone = sc != null && sc.indexAnimation == 3;
        if (sc != null)
        {
            var sp = sc.transform.position;
            _bin.DroneX = sp.x; _bin.DroneDz = sp.z - p.z;
            _bin.DroneTargetX = sc.sidePositionMoveSide; _bin.DroneMove = sc.timeAnimationMoveSide;
        }
        _bin.NitroReady = pl.nitro <= 0f && car.forceNitro <= 1f && pl.nitroCan;
        _bin.Carry = car.timeRotate != 0 ? Math.Sign(car.timeRotate) : 0;
        _bin.FrameDt = Math.Max(0.004, Time.deltaTime);
        return _bossCore.Frame(_bin);
    }

    private void Watch(CarSpace_Main m, CarSpace_Player pl, CarSpace_Car car, float now)
    {
        bool boss = m.boss, finish = m.finish, play = pl.play;
        OnStartScreen = !play && !finish && !boss && m.anyKey;
        InRace = play && !finish && !boss;
        BossFight = boss;
        if (OnStartScreen && !_saidStart && now - _attachAt > 0.6f)
        {
            _saidStart = true;
            StartSentence = S(Playing ? "rc.start" : "rc.start_manual");
            StartSaidAt = now;
            ModLog.Line("RACE-AUTO", "ekran startu wyścigu: zdanie moda");
            Speech.Say(StartSentence, interrupt: false, context: "scene", allowRepeat: true, valid: () => OnStartScreen, maxReturns: 1);
        }
        if (InRace && !_wasPlay)
        {
            _raceAt = now;
            ModLog.Line("RACE-AUTO", $"start wyścigu: {(Playing ? "automat jedzie" : "prowadzi gracz")}; klatek na sekundę około {1f / Math.Max(0.001f, Time.smoothDeltaTime):F0}");
            if (Playing) Speech.Say(S("rc.go"), interrupt: false, context: "scene", allowRepeat: true);
        }
        _wasPlay = InRace;
        if (finish && !_wasFinish && !boss)
        {
            RaceFinished = true;
            FinishPlace = m.placeInRacing; FinishCoins = m.money;
            ModLog.Line("RACE-AUTO", FormattableString.Invariant($"meta: miejsce {FinishPlace}, monety {FinishCoins} z {m.positionsMoney?.Count ?? 0}, czas {now - _raceAt:F1} s; nitro {_drive?.Nitros ?? 0}, omijań {_drive?.Avoids ?? 0}, klatek automatu {_frames}, planów średnio {(_usN > 0 ? _usSum / _usN : 0):F0} µs, najdłuższy {_usMax:F0} µs"));
            Speech.Say(Location7Strings.F("rc.finish", FinishPlace, FinishCoins), interrupt: false, context: "scene", allowRepeat: true);
        }
        _wasFinish = finish;
        if (boss && !_wasBoss)
        {
            _bossAt = now; _hpWas = m.hpBoss;
            ModLog.Line("RACE-AUTO", $"walka: start; życie bossa {m.hpBoss}; automat {(Playing ? "gra" : "stoi")}");
            Speech.Say(S(Playing ? "rc.boss" : "rc.boss_manual"), interrupt: false, context: "scene", allowRepeat: true);
        }
        _wasBoss = boss;
        if (boss)
        {
            bool dead = car.destroyed;
            if (dead && !_wasDestroyed)
            {
                Deaths++;
                var bs = m.bossEnemy;
                ModLog.Line("RACE-AUTO", FormattableString.Invariant($"walka: rozbite ({Deaths}. raz) po {now - _bossAt:F0} s; atak {bs?.indexAttack}, x auta {car.car.position.x:F1}, cel {_lastWhy}"));
                Speech.Say(S("rc.crash"), interrupt: false, context: "scene", allowRepeat: true);
            }
            _wasDestroyed = dead;
            int hp = m.hpBoss;
            if (hp < _hpWas)
            {
                Hits++;
                ModLog.Line("RACE-AUTO", FormattableString.Invariant($"walka: trafienie, bossowi zostało {hp} po {now - _bossAt:F0} s"));
            }
            if (hp <= 0 && !_saidWin)
            {
                _saidWin = true; BossWon = true;
                ModLog.Line("RACE-AUTO", FormattableString.Invariant($"walka: boss pokonany po {now - _bossAt:F0} s; rozbić {Deaths}, trafień {Hits}, nitro {_bossCore?.Nitros ?? 0}, klatek automatu {_frames}"));
                Speech.Say(S("rc.win"), interrupt: false, context: "scene", allowRepeat: true);
            }
            _hpWas = hp;
        }
        if (TestGuards.LayerBInstalled && now - _probeAt >= 0.5f && (InRace || boss))
        {
            _probeAt = now;
            Probe(m, pl, car);
        }
    }

    private void Probe(CarSpace_Main m, CarSpace_Player pl, CarSpace_Car car)
    {
        try
        {
            var p = car.car.position;
            var v = car.physicCar != null ? car.physicCar.velocity : Vector3.zero;
            if (!m.boss && _track != null)
            {
                var st = _rin.Car;
                string rivals = string.Join(" ", _rin.Rivals.Select(r => FormattableString.Invariant($"{r.S:F0}/{r.D:F1}/{r.V:F0}")));
                ModLog.Line("RACE-PROBE", FormattableString.Invariant($"t {Time.realtimeSinceStartup - _raceAt:F1} s {st.S:F1} d {st.D:F2} cel {_drive.Target(st.S):F2} psi {st.Psi * 57.3:F0} v {v.magnitude:F1} vt {st.Vt:F1} vr {st.Vr:F1} sf {car.speedForward:F0} fn {car.forceNitro:F2} nitro {pl.nitro:F2} miejsce {m.placeInRacing} monety {m.money} {_lastWhy} dt {Time.deltaTime * 1000:F0} ms; wrogowie {rivals}"));
            }
            else if (m.boss)
            {
                var b = m.bossEnemy;
                var sc = m.scanner;
                string rk = string.Join(" ", _bin.Rockets.Select(r => FormattableString.Invariant($"{r.X:F1}@{r.Dz:F0}")));
                string cr = string.Join(" ", _bin.Crystals.Select(c => FormattableString.Invariant($"{c.X:F1}@{c.Dz:F0}")));
                ModLog.Line("RACE-PROBE", FormattableString.Invariant($"walka t {Time.realtimeSinceStartup - _bossAt:F1} x {p.x:F2} z {p.z:F0} v {v.magnitude:F1} vz {v.z:F1} vx {v.x:F1} psi {Math.Atan2(car.car.forward.x, car.car.forward.z) * 57.3:F0} atak {b?.indexAttack} {(b != null && b.attack ? "trwa" : "czeka")} pas {b?.laserIndexAttack} strzały {b?.laserCountShoot} czas {b?.laserTimeShoot:F2} życie {m.hpBoss} rakiety [{rk}] kryształy [{cr}] robot {sc?.indexAnimation} x {(sc != null ? sc.transform.position.x : 0):F1} dz {(sc != null ? sc.transform.position.z - p.z : 0):F0} cel {sc?.sidePositionMoveSide:F1} nitro {pl.nitro:F2}/{(pl.nitroCan ? "może" : "nie")} {_lastWhy} dt {Time.deltaTime * 1000:F0} ms"));
            }
        }
        catch (Exception ex) { ModLog.Verbose("RACE-PROBE", ex.Message); }
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemRead && shift && !alt)
        {
            _override = !Playing;
            _drive?.Reset(); _bossCore?.Reset();
            ModLog.Line("RACE-AUTO", Playing ? "gracz włączył automat (Shift z Home)" : "gracz zatrzymał automat (Shift z Home)");
            return S(Playing ? "rc.auto_on" : "rc.auto_off");
        }
        if (key == Keys.Use && OnStartScreen) return MinigameHost.Silent;
        try { return _arcade()?.OnModKey(key, shift, alt); } catch { return null; }
    }

    public void Tick() { }

    public string Answer(int n, bool second)
    {
        var m = Main;
        if (n == 1 && !second && m != null)
        {
            string who = S(Playing ? "rc.state_auto" : "rc.state_manual");
            try
            {
                if (ArcadeFastMenuOpen()) return _arcade()?.Answer(n, second);
                if (m.boss) return Location7Strings.F("rc.f1_boss", Math.Max(0, m.hpBoss), who);
                if (OnStartScreen) return Location7Strings.F("rc.f1_wait", who);
                return Location7Strings.F("rc.f1_race", m.placeInRacing, m.money, who);
            }
            catch { }
        }
        if (n == 1 && second) return Controls;
        try { return _arcade()?.Answer(n, second); } catch { return null; }
    }

    private static bool ArcadeFastMenuOpen()
    {
        try { foreach (var f in UnityEngine.Object.FindObjectsOfType<MinigamesFastMenu>()) if (f != null && f.gameObject.activeInHierarchy && f.enabled) return true; } catch { }
        return false;
    }

    public void Reset()
    {
        if (_cur == this && _main != null) ModLog.Line("RACE-AUTO", $"koniec gry w automacie: wyścig {(RaceFinished ? $"miejsce {FinishPlace}, monety {FinishCoins}" : "bez mety")}; walka {(BossWon ? "wygrana" : "bez wygranej")}, rozbić {Deaths}, trafień {Hits}");
        _main = null; _gamePtr = IntPtr.Zero;
        if (_cur == this) _cur = null;
    }

    public void Poll()
    {
        if (_cur != this) { if (Active) { } return; }
        bool alive = false;
        try { var a = _p.Arcade; alive = a != null && WorldRefs.Alive(a) && a.game != null && WorldRefs.Alive(a.game) && _main != null && WorldRefs.Alive(_main); } catch { }
        if (!alive) Reset();
    }

    private bool _reminded;
    private float _remindCheckAt = float.NegativeInfinity;

    public void RoomTick()
    {
        if (_reminded || !Settings.CollectiblesOnList.Value) return;
        if (Targets.PlayerRoom != "automat") return;
        float now = Time.realtimeSinceStartup;
        if (now - _remindCheckAt < 1f) return;
        _remindCheckAt = now;
        try { var a = _p.Arcade; if (a == null || !WorldRefs.Alive(a) || a.interactive == null) return; } catch { return; }
        _reminded = true;
        int missing = MissingInSave();
        ModLog.Line("RACE-AUTO", $"pokój z automatem do gier: brak w zapisie {missing} z 2 osiągnięć tej gry{(missing > 0 ? "; przypomnienie" : "")}");
        if (missing > 0) Speech.Say(S("rc.remind"), interrupt: false, context: "scene", allowRepeat: true);
    }

    public void ResetRoom() { _reminded = false; }

    private static int MissingInSave()
    {
        try
        {
            foreach (var ac in Resources.FindObjectsOfTypeAll<AchievementsController>())
            {
                var data = ac?.dataAchievements;
                if (data == null || data.Length < 16) continue;
                int miss = 0;
                foreach (int nr in new[] { 11, 16 })
                {
                    var id = data[nr - 1]?.steamAchievement;
                    if (string.IsNullOrEmpty(id) || !GlobalAM.ExistsData("Achi " + id)) miss++;
                }
                return miss;
            }
        }
        catch { }
        return -1;
    }
}
#endif
