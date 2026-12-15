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

namespace MiSideAccess.Scenes.Location11;

internal sealed class Location11Shooter : IMinigame, IShooterWorld
{
    private const string Tag = "shooter";
    private readonly Location11Profile _p;
    private readonly Func<ArcadeMinimum> _arcade;
    private static Location11Shooter _cur;

    public Location11Shooter(Location11Profile p, Func<ArcadeMinimum> arcade) { _p = p; _arcade = arcade; _inst = this; }

    private static Location11Shooter _inst;
    private readonly ShooterRetryFlow _flow = new();
    private bool _m23 = true, _m24 = true;
    private int _retryFails;
    public static int Attempt => _inst?._flow.Attempt ?? 0;
    public static bool Retrying => _inst != null && _inst._flow.Retrying;
    public static string RetryState => _inst?._flow.State.ToString() ?? "-";
    private static bool RetryActive(Location11Shooter me) => Settings.ArcadeShooterAutoRetry.Value && me._m24;

    public static string RetryEnterText => Retrying ? Location11Strings.F("sh.retry_enter", Attempt, ShooterRetryFlow.MaxAttempts) : null;

    private static string S(string key) => Location11Strings.Get(key);

    private Shooter_Main _main;
    private Shooter_Player _pl;
    private IntPtr _mainPtr;
    private float _findAt = float.NegativeInfinity;

    private Shooter_Main Main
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
                var a = _p.Automate;
                if (a == null || !WorldRefs.Alive(a)) return null;
                if (!(a.loading || (a.game != null && WorldRefs.Alive(a.game)))) return null;
                Shooter_Main m = null;
                if (a.game != null && WorldRefs.Alive(a.game)) m = a.game.GetComponentInChildren<Shooter_Main>(true);
                if (m == null) m = UnityEngine.Object.FindObjectOfType<Shooter_Main>();
                if (m != null) { _main = m; if (_mainPtr != m.Pointer) { _mainPtr = m.Pointer; Attach(m); } }
            }
            catch { }
            return _main;
        }
    }

    public string Id => "strzelanka";
    public bool Active => Main != null;
    public bool KeepsWalkFamily => true;

    public bool OwnsScreen { get { var m = Main; try { return m != null && !m.finish; } catch { return false; } } }

    public string HoldSentence => S("sh.hold");
    public string Controls => S(WillPlay ? "sh.controls" : "sh.controls_manual");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;
    public void OnStart() { }
    public void OnStop() { }

    public static bool WillPlay => _inst?._flow.Will(Settings.ArcadeShooterAutoPlay.Value) ?? Settings.ArcadeShooterAutoPlay.Value;
    public static bool Playing => _cur != null && WillPlay;

    private readonly ShooterAutoCore _core = new();
    private readonly ShooterAutoCore.Input _in = new();
    private ButtonLease _lease;
    private static bool _patched;
    private static int _scopeFrame = -1, _scope;
    private readonly Stopwatch _sw = new();
    private double _usSum, _usMax; private int _usN;
    private int _mask = 4097;

    private bool _wasGame, _wasFinish, _wasDeath, _saidStart, _saidResult;
    private int _waveWas = -1;
    private float _gameAt, _probeAt, _attachAt, _countWas;
    private int _frames, _fails, _hitsTaken;
    public static int Deaths { get; private set; }
    public static int HitsTaken { get; private set; }
    public static bool Won { get; private set; }
    public static float WonDamage { get; private set; }
    public static bool OnStartScreen { get; private set; }
    public static bool OnResultScreen { get; private set; }
    public static bool InGame { get; private set; }
    public static int Wave { get; private set; }
    public static int AutoFrames => _cur?._frames ?? 0;
    public static string StartSentence { get; private set; }
    public static string ResultSentence { get; private set; }

    private void Attach(Shooter_Main m)
    {
        _cur = this;
        OnStartScreen = OnResultScreen = InGame = false;
        _wasGame = _wasFinish = _wasDeath = _saidStart = _saidResult = false;
        _waveWas = -1; _frames = 0; _fails = 0; _usSum = _usMax = 0; _usN = 0; _hitsTaken = 0; _countWas = 0f;
        Deaths = HitsTaken = 0; Won = false; WonDamage = 0f; Wave = 0; StartSentence = ResultSentence = null;
        _attachAt = Time.realtimeSinceStartup;
        var miss = MissingEach();
        _m23 = miss.M23; _m24 = miss.M24;
        bool retry = _flow.Retrying;
        _flow.Attached(_attachAt);
        _core.Reset(); _core.Gain = 0; _core.GainSamples = 0; _core.HasAnchor = false; _core.Shots = 0; _core.Probes = 0;
        _ids.Clear(); _parts.Clear(); _lastPos.Clear();
        _pl = null;
        try { _pl = m.GetComponentInChildren<Shooter_Player>(true) ?? UnityEngine.Object.FindObjectOfType<Shooter_Player>(); } catch { }
        try { if (_pl != null) _mask = _pl.layerShoot.value; } catch { }
        _lease = ButtonInputBridge.Lease(Tag, "MouseClick", "Jump").WithAxes("Mouse X", "Mouse Y", "Horizontal", "Vertical");
        ButtonInputBridge.EnsureInput();
        ButtonInputBridge.EnsureAxes();
        HandInputBridge.EnsureNamed();
        HandInputBridge.CtrlGuard = true;
        EnsurePatches();
        ModLog.Line("SHOOT-AUTO", $"gra ze strzelanką w automacie; automat {(Settings.ArcadeShooterAutoPlay.Value ? "włączony (ArcadeShooterAutoPlay)" : "wyłączony w ustawieniach (Shift z Home go włącza)")}; gracz {(_pl != null ? "jest" : "BRAK")}, maska strzału {_mask}; lewy Ctrl nie strzela");
        ModLog.Line("SHOOT-RETRY", $"podejście {_flow.Attempt} z {ShooterRetryFlow.MaxAttempts}{(retry ? " (powtórka automatu)" : " (gracz usiadł)")}; w zapisie brak: {(_m23 ? "pierwszego" : "-")}, {(_m24 ? "bez trafienia" : "-")}; powtórki {(Settings.ArcadeShooterAutoRetry.Value ? "włączone" : "wyłączone (ArcadeShooterAutoRetry)")}");
    }

    private static void EnsurePatches()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("SHOOT-AUTO", "brak Harmony: automat nie wejdzie"); return; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        int ok = 0;
        try
        {
            h.Patch(typeof(Shooter_Player).GetMethod("Update"), prefix: new HarmonyMethod(typeof(Location11Shooter).GetMethod(nameof(PlayerPre), flags)), postfix: new HarmonyMethod(typeof(Location11Shooter).GetMethod(nameof(PlayerPost), flags)));
            ok++;
            ModLog.Line("BUTTON-BRIDGE", "zakres: Shooter_Player.Update (znacznik shooter)");
        }
        catch (Exception ex) { ModLog.Line("SHOOT-AUTO", $"łatka na Shooter_Player.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try
        {
            h.Patch(typeof(Shooter_Main).GetMethod("Update"), prefix: new HarmonyMethod(typeof(Location11Shooter).GetMethod(nameof(MainPre), flags)), postfix: new HarmonyMethod(typeof(Location11Shooter).GetMethod(nameof(MainPost), flags)));
            var ak = typeof(UnityEngine.Input).GetProperty("anyKeyDown").GetGetMethod();
            h.Patch(ak, postfix: new HarmonyMethod(typeof(Location11Shooter).GetMethod(nameof(AnyKeyPost), flags)) { priority = Priority.Last });
            ok++;
        }
        catch (Exception ex) { ModLog.Line("SHOOT-AUTO", $"łatka ekranu wstępu NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("SHOOT-AUTO", $"łatki automatu strzelanki: {ok} z 2 (metoda klatki gracza; ekran wstępu i wyniku z osłoną lewego Ctrl i klawiszy moda)");
    }

    private static int _kick;
    public static int CtrlBlocked { get; private set; }
    public static int ModKeyBlocked { get; private set; }

    private static bool ModKeyDown()
    {
        foreach (var k in new[] { Keys.Help, Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4, Keys.Dump, Keys.SelfTestKey, Keys.HistoryBack, Keys.HistoryForward,
                                  Keys.ToggleSpeech, Keys.Back, Keys.ResetDefault, Keys.ItemPrev, Keys.ItemNext, Keys.ItemRead, Keys.ItemDescribe,
                                  Keys.Where, Keys.TurnLeft, Keys.TurnRight, Keys.TurnBack, Keys.Crouch, Keys.RemoteUse, Keys.SoundDown, Keys.SoundUp })
            if (k != KeyCode.None && k != Keys.Use && UnityEngine.Input.GetKeyDown(k)) return true;
        return UnityEngine.Input.GetKeyDown(KeyCode.LeftShift) || UnityEngine.Input.GetKeyDown(KeyCode.RightShift) || UnityEngine.Input.GetKeyDown(KeyCode.RightControl)
            || UnityEngine.Input.GetKey(KeyCode.LeftAlt);
    }

    internal static void TestKick(string where) { _kick = 1; ModLog.Line("SHOOT-AUTO", $"test: naciśnięcie klawisza na ekranie {where} (Input.anyKeyDown w zakresie Shooter_Main.Update)"); }

    private static void MainPre()
    {
        int f = Time.frameCount;
        if (_scopeFrame != f) { _scope = 0; _scopeFrame = f; }
        _scope++;
        var me = _cur;
        if (me != null && me._main != null && me._pl != null && me._watchFrame != f)
        {
            me._watchFrame = f;
            try { me.Watch(me._main, me._pl, Time.realtimeSinceStartup); } catch (Exception ex) { if (me._fails++ < 3) ModLog.Line("SHOOT-AUTO", $"krok obserwacji: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        }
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
                if (CtrlBlocked++ < 5) ModLog.Line("SHOOT-AUTO", "lewy Ctrl na ekranie strzelanki: gra go nie widzi (nie zaczyna i nie kończy rundy)");
            }
            else if (ModKeyDown())
            {
                __result = false;
                if (ModKeyBlocked++ < 5) ModLog.Line("SHOOT-AUTO", "klawisz moda na ekranie strzelanki: gra go nie widzi (nie zaczyna i nie kończy rundy)");
            }
        }
        catch { }
    }

    private static void PlayerPost() => ButtonInputBridge.Exit();

    private static void PlayerPre(Shooter_Player __instance)
    {
        ButtonInputBridge.Enter(Tag);
        var me = _cur;
        if (me == null) return;
        try { me.Step(__instance); }
        catch (Exception ex) { if (me._fails++ < 3) ModLog.Line("SHOOT-AUTO", $"krok automatu: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private string _lastWhy = "-";
    private int _watchFrame = -1;

    private void Step(Shooter_Player pl)
    {
        var m = _main;
        if (m == null || pl == null || !WorldRefs.Alive(m)) return;
        _pl = pl;
        float now = Time.realtimeSinceStartup;
        int wf = Time.frameCount;
        if (_watchFrame != wf) { _watchFrame = wf; Watch(m, pl, now); }
        if (!Playing || Time.timeScale <= 0f || _lease == null) return;
        if (!m.game || m.finish || pl.death || pl.win) return;
        int f = Time.frameCount;
        _sw.Restart();
        var o = Decide(m, pl);
        _sw.Stop();
        double us = _sw.Elapsed.TotalMilliseconds * 1000.0; _usSum += us; _usN++; if (us > _usMax) _usMax = us;
        _lease.Set(f, null, o.Click ? new[] { "MouseClick" } : null);
        _lease.SetAxes(f, new[] { ("Mouse X", (float)o.MouseX), ("Mouse Y", (float)o.MouseY), ("Horizontal", (float)o.Horizontal), ("Vertical", (float)o.Vertical) });
        _frames++;
        _lastWhy = o.Why;
    }

    private readonly Dictionary<IntPtr, int> _ids = new();
    private readonly Dictionary<IntPtr, (Shooter_Enemy E, Collider Head, Collider Body, Collider Legs)> _parts = new();
    private readonly Dictionary<int, (Vector3 P, float T)> _lastPos = new();
    private int _nextId;
    public int Visible { get; private set; }

    private int IdOf(Shooter_Enemy e)
    {
        if (!_ids.TryGetValue(e.Pointer, out int id)) { id = ++_nextId; _ids[e.Pointer] = id; }
        return id;
    }

    private ShooterAutoCore.Output Decide(Shooter_Main m, Shooter_Player pl)
    {
        var head = pl.head;
        _in.Eye = V(head.position);
        _in.Feet = V(pl.transform.position);
        Vector3 rv = Vector3.zero; try { if (pl.rb != null) rv = pl.rb.velocity; } catch { }
        _in.Vel = V(rv);
        _in.RotX = pl.rotX; _in.RotY = pl.rotY;
        var nz = pl.rotNoise; _in.NoiseX = nz.x; _in.NoiseY = nz.y;
        _in.ParentYaw = head.parent != null ? head.parent.eulerAngles.y : 0f;
        _in.CanRotate = pl.timeCameraFreeze <= 0f;
        _in.ShotReady = pl.timeShot - Time.deltaTime <= 0f;
        _in.Dt = Math.Max(0.004, Time.deltaTime);
        _in.World = this;
        _in.Enemies.Clear();
        float now = Time.time;
        var list = m.enemys;
        if (list != null)
            for (int i = 0; i < list.Count; i++)
            {
                var go = list[i];
                if (go == null || !go.activeInHierarchy) continue;
                if (!_parts.TryGetValue(go.Pointer, out var pr) || pr.E == null || !WorldRefs.Alive(pr.E) || pr.E.gameObject.Pointer != go.Pointer) { pr = PartsOf(go); _parts[go.Pointer] = pr; }
                var e = pr.E;
                if (e == null || e.health <= 0f) continue;
                int id = IdOf(e);
                var p = go.transform.position;
                var vel = Vector3.zero;
                if (_lastPos.TryGetValue(id, out var lp) && now - lp.T > 1e-3f && now - lp.T < 0.5f) vel = (p - lp.P) / (now - lp.T);
                _lastPos[id] = (p, now);
                var aims = new List<SV>(4);
                if (pr.Head != null) { var c = pr.Head.bounds.center; aims.Add(V(c)); aims.Add(V(c + Vector3.up * 0.15f)); }
                if (pr.Body != null) aims.Add(V(pr.Body.bounds.center));
                if (pr.Legs != null) aims.Add(V(pr.Legs.bounds.center));
                if (aims.Count == 0) aims.Add(V(p + Vector3.up * 1.3f));
                _in.Enemies.Add(new ShooterAutoCore.Enemy { Id = id, Kind = (ShooterKind)(int)e.typeEnemy, Feet = V(p), Vel = V(vel), Aim = aims.ToArray(), Aggressive = e.agressive, Health = e.health, Shield = e.shield });
            }
        var o = _core.Frame(_in);
        Visible = o.Target >= 0 ? 1 : 0;
        return o;
    }

    private static (Shooter_Enemy, Collider, Collider, Collider) PartsOf(GameObject go)
    {
        Shooter_Enemy e = null; Collider head = null, body = null, legs = null;
        try
        {
            e = go.GetComponent<Shooter_Enemy>() ?? go.GetComponentInChildren<Shooter_Enemy>(true);
            foreach (var d in go.GetComponentsInChildren<Shooter_Damager>(true))
            {
                if (d == null) continue;
                var c = d.GetComponent<Collider>();
                if (c == null) continue;
                string n = d.gameObject.name ?? string.Empty;
                if (d.isHead) head = c;
                else if (n.Contains("Body")) body = c;
                else if (n.Contains("Legs")) legs = c;
            }
        }
        catch { }
        return (e, head, body, legs);
    }

    private static SV V(Vector3 v) => new(v.x, v.y, v.z);

    public ShotHit Shot(SV eye, SV dir)
    {
        var o = new Vector3((float)eye.X, (float)eye.Y, (float)eye.Z);
        var d = new Vector3((float)dir.X, (float)dir.Y, (float)dir.Z);
        try
        {
            if (Physics.SphereCast(o, 0.5f, d, out RaycastHit h, 100f, _mask) && h.collider != null)
            {
                var dm = h.collider.GetComponent<Shooter_Damager>();
                if (dm != null) return Of(dm);
            }
            if (Physics.Raycast(o, d, out RaycastHit h2, 100f, _mask) && h2.collider != null)
            {
                var dm = h2.collider.GetComponent<Shooter_Damager>();
                if (dm != null) return Of(dm);
            }
        }
        catch { }
        return ShotHit.Miss;
    }

    private ShotHit Of(Shooter_Damager dm)
    {
        var e = dm.enemy;
        if (e == null) return ShotHit.Miss;
        return new ShotHit { Target = IdOf(e), Head = dm.isHead, Mult = dm.multiple, Shield = (dm.gameObject.name ?? "") == "Shield" };
    }

    private void Watch(Shooter_Main m, Shooter_Player pl, float now)
    {
        bool game = m.game, finish = m.finish, anykey = m.anykey;
        OnStartScreen = !game && !finish && anykey;
        OnResultScreen = finish && anykey;
        InGame = game && !finish;
        Wave = m.indexWave + 1;
        if (OnStartScreen && !_saidStart && _flow.Retrying)
        {
            _saidStart = true;
            ModLog.Line("SHOOT-AUTO", $"ekran wstępu strzelanki w powtórce (podejście {_flow.Attempt}): bez zdania wstępu, klawisz daje automat");
        }
        if (OnStartScreen && !_saidStart && now - _attachAt > 0.6f)
        {
            _saidStart = true;
            StartSentence = S(Playing ? "sh.start" : "sh.start_manual") + (Playing && RetryActive(this) ? " " + S("sh.start_retry") : string.Empty);
            ModLog.Line("SHOOT-AUTO", "ekran wstępu strzelanki: zdanie moda");
            Speech.Say(StartSentence, interrupt: false, context: "scene", allowRepeat: true, valid: () => OnStartScreen, maxReturns: 1);
        }
        if (InGame && !_wasGame)
        {
            _gameAt = now;
            _kick = 0;
            ModLog.Line("SHOOT-AUTO", $"start gry: {(Playing ? "automat gra" : "gra gracz")}, podejście {_flow.Attempt}; klatek na sekundę około {1f / Math.Max(0.001f, Time.smoothDeltaTime):F0}");
            if (Playing) Speech.Say(S("sh.go"), interrupt: false, context: "scene", allowRepeat: true);
        }
        _wasGame = InGame;
        if (InGame && m.indexWave != _waveWas)
        {
            _waveWas = m.indexWave;
            ModLog.Line("SHOOT-AUTO", FormattableString.Invariant($"fala {m.indexWave + 1} z 3 po {now - _gameAt:F0} s; śmierci {Deaths}, trafień {HitsTaken}, licznik obrażeń {m.countDamage:F1}"));
        }
        float cd = m.countDamage;
        if (cd > _countWas + 0.01f)
        {
            bool lava = cd - _countWas < 5f;
            if (!lava || _hitsTaken == 0 || now - _lavaAt > 1f) { _hitsTaken++; HitsTaken = _hitsTaken; }
            if (lava) _lavaAt = now;
            ModLog.Line("SHOOT-AUTO", FormattableString.Invariant($"trafienie gracza ({(lava ? "lawa" : "cios albo pocisk albo bąbel")}): +{cd - _countWas:F1}, licznik {cd:F1}, życie {pl.health:F0}, fala {m.indexWave + 1}, cel {_lastWhy}; {HitContext(m, pl)}"));
            _countWas = cd;
        }
        bool death = pl.death;
        if (death && !_wasDeath && InGame)
        {
            Deaths++;
            ModLog.Line("SHOOT-AUTO", FormattableString.Invariant($"postać padła ({Deaths}. raz) po {now - _gameAt:F0} s, fala {m.indexWave + 1}; licznik obrażeń {m.countDamage:F1}"));
            Speech.Say(S("sh.death"), interrupt: false, context: "scene", allowRepeat: true);
        }
        _wasDeath = death;
        if (finish && !_wasFinish)
        {
            Won = true; WonDamage = m.countDamage;
            ModLog.Line("SHOOT-AUTO", FormattableString.Invariant($"wygrana po {now - _gameAt:F0} s: licznik obrażeń {m.countDamage:F1} ({(Math.Floor(m.countDamage) == 0 ? "bez trafienia" : "z trafieniem")}), trafień {HitsTaken}, śmierci {Deaths}, strzałów gry {m.countShot}, w głowę {m.countShotHead}; strzałów automatu {_core.Shots}, czułość {_core.Gain:F3} ({_core.GainSamples} pomiarów), klatek automatu {_frames}, decyzji średnio {(_usN > 0 ? _usSum / _usN : 0):F0} µs, najdłuższa {_usMax:F0} µs"));
            Speech.Say(Math.Floor(m.countDamage) == 0 ? S("sh.win_clean") : Location11Strings.F("sh.win", HitsTaken), interrupt: false, context: "scene", allowRepeat: true);
        }
        _wasFinish = finish;
        if (OnResultScreen && !_saidResult)
        {
            _saidResult = true;
            ResultSentence = S("sh.result");
            ModLog.Line("SHOOT-AUTO", "ekran wyniku strzelanki: zdanie moda");
            Speech.Say(ResultSentence, interrupt: false, context: "scene", allowRepeat: true, valid: () => OnResultScreen, maxReturns: 1);
        }
        if (TestGuards.LayerBInstalled && now - _probeAt >= 0.5f && InGame)
        {
            _probeAt = now;
            Probe(m, pl, now);
        }
    }

    private float _lavaAt = float.NegativeInfinity;

    private string HitContext(Shooter_Main m, Shooter_Player pl)
    {
        try
        {
            var p = pl.transform.position;
            string near = "brak"; float bd = float.MaxValue;
            var en = m.enemys;
            if (en != null)
                for (int i = 0; i < en.Count; i++)
                {
                    var go = en[i];
                    if (go == null || !go.activeInHierarchy) continue;
                    var q = go.transform.position; float d = new Vector2(q.x - p.x, q.z - p.z).magnitude;
                    if (d < bd && _parts.TryGetValue(go.Pointer, out var pr) && pr.E != null) { bd = d; near = FormattableString.Invariant($"{(ShooterKind)(int)pr.E.typeEnemy} {d:F1} m (wysokość {q.y - p.y:F1})"); }
                }
            int bullets = 0; float bb = float.MaxValue;
            foreach (var b in UnityEngine.Object.FindObjectsOfType<Shooter_BulletEnemy>()) { if (b == null) continue; bullets++; bb = Math.Min(bb, Vector3.Distance(b.transform.position, pl.head.position)); }
            return FormattableString.Invariant($"najbliżej {near}, pocisków w locie {bullets}{(bullets > 0 ? FormattableString.Invariant($" (najbliższy {bb:F1} m od oka)") : string.Empty)}");
        }
        catch { return "bez kontekstu"; }
    }

    private void Probe(Shooter_Main m, Shooter_Player pl, float now)
    {
        try
        {
            var p = pl.transform.position;
            var v = pl.rb != null ? pl.rb.velocity : Vector3.zero;
            int alive = 0, aggr = 0;
            var en = m.enemys;
            if (en != null) for (int i = 0; i < en.Count; i++) { var go = en[i]; if (go == null || !go.activeInHierarchy) continue; alive++; if (_parts.TryGetValue(go.Pointer, out var pr) && pr.E != null && pr.E.agressive) aggr++; }
            float py = pl.head.parent != null ? pl.head.parent.eulerAngles.y : 0f;
            var nz = pl.rotNoise;
            var md = ShooterAutoCore.Dir(pl.rotX + nz.x, pl.rotY + nz.y, py); var fw = pl.head.forward;
            double ang = Math.Acos(Math.Max(-1, Math.Min(1, md.X * fw.x + md.Y * fw.y + md.Z * fw.z))) * 180.0 / Math.PI;
            ModLog.Line("SHOOT-PROBE", FormattableString.Invariant($"t {now - _gameAt:F1} kąt {ang:F1} drganie {nz.x:F1};{nz.y:F1} fala {m.indexWave + 1} zabitych {m.countKills} na arenie {alive} (agresywnych {aggr}) gracz {p.x:F2};{p.y:F2};{p.z:F2} v {v.magnitude:F1} życie {pl.health:F0} obrażenia {m.countDamage:F1} rotX {pl.rotX:F1} rotY {pl.rotY:F1} rodzic {(pl.head.parent != null ? pl.head.parent.eulerAngles.y : 0):F0} czułość {_core.Gain:F3} strzały {m.countShot}/{m.countShotHead} cel {_lastWhy} dt {Time.deltaTime * 1000:F0} ms"));
        }
        catch (Exception ex) { ModLog.Verbose("SHOOT-PROBE", ex.Message); }
        try
        {
            var sb = new System.Text.StringBuilder();
            var en = m.enemys;
            if (en != null)
                for (int i = 0; i < en.Count; i++)
                {
                    var go = en[i];
                    if (go == null || !go.activeInHierarchy || !_parts.TryGetValue(go.Pointer, out var pr) || pr.E == null) continue;
                    var q = go.transform.position;
                    sb.Append(FormattableString.Invariant($" {IdOf(pr.E)}:{(int)pr.E.typeEnemy}@{q.x:F1};{q.y:F1};{q.z:F1}{(pr.E.agressive ? "!" : "")}/{pr.E.health:F0}/{pr.E.shield}"));
                }
            int nb = 0;
            foreach (var b in UnityEngine.Object.FindObjectsOfType<Shooter_BulletEnemy>())
            {
                if (b == null) continue;
                var q = b.transform.position;
                if (nb++ < 6) sb.Append(FormattableString.Invariant($" p@{q.x:F1};{q.y:F1};{q.z:F1}"));
            }
            ModLog.Line("SHOOT-PROBE-EN", FormattableString.Invariant($"t {now - _gameAt:F1}{sb}"));
        }
        catch (Exception ex) { ModLog.Verbose("SHOOT-PROBE", ex.Message); }
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemRead && shift && !alt)
        {
            _flow.Toggle(Settings.ArcadeShooterAutoPlay.Value);
            _core.Reset();
            ModLog.Line("SHOOT-AUTO", WillPlay ? "gracz włączył automat (Shift z Home)" : "gracz zatrzymał automat (Shift z Home)");
            return S(WillPlay ? "sh.auto_on" : "sh.auto_off");
        }
        if (key == Keys.Use && (OnStartScreen || OnResultScreen)) return MinigameHost.Silent;
        try { return _arcade()?.OnModKey(key, shift, alt); } catch { return null; }
    }

    public void Tick() { }

    public string Answer(int n, bool second)
    {
        var m = Main;
        if (n == 1 && !second && m != null)
        {
            string who = S(Playing ? "sh.state_auto" : "sh.state_manual");
            try
            {
                if (ArcadeFastMenuOpen()) return _arcade()?.Answer(n, second);
                if (OnResultScreen || m.finish) return S("sh.f1_result");
                string attempt = _flow.Attempt > 1 || (Playing && RetryActive(this))
                    ? " " + Location11Strings.F("sh.f1_attempt", Math.Max(1, _flow.Attempt), ShooterRetryFlow.MaxAttempts) : "";
                if (!m.game) return Location11Strings.F("sh.f1_wait", who) + attempt;
                int size = 0;
                try { var w = m.waves; if (w != null && m.indexWave < w.Count) size = w[m.indexWave].enemys.Count; } catch { }
                return Location11Strings.F("sh.f1", m.indexWave + 1, Math.Max(0, size - m.countKills), size, HitsTaken, who) + attempt;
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
        if (_cur == this && _main != null)
            ModLog.Line("SHOOT-AUTO", $"koniec gry w automacie: {(Won ? FormattableString.Invariant($"wygrana, licznik obrażeń {WonDamage:F1}") : "bez wygranej")}, fala {Wave}, trafień {HitsTaken}, śmierci {Deaths}, klatek automatu {_frames}");
        if (_cur == this) { HandInputBridge.CtrlGuard = false; _cur = null; }
        _main = null; _mainPtr = IntPtr.Zero; _pl = null;
        OnStartScreen = OnResultScreen = InGame = false;
        _flow.GameGone();
    }

    public void Poll()
    {
        if (_cur == this)
        {
            bool alive = false;
            try { alive = _main != null && WorldRefs.Alive(_main); } catch { }
            if (!alive) Reset();
        }
        try { RetryTick(); }
        catch (Exception ex) { if (_retryFails++ < 3) ModLog.Line("SHOOT-RETRY", $"krok powtórki: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private readonly ShooterRetryFlow.In _fin = new();

    private void RetryTick()
    {
        var st = _flow.State;
        if (st == ShooterRetryFlow.St.Idle || st == ShooterRetryFlow.St.Stopped) return;
        bool game = _cur == this && _main != null;
        float cd = 0f; bool fin = false, g = false, ak = false;
        if (game) { try { cd = _main.countDamage; fin = _main.finish; g = _main.game; ak = _main.anykey; } catch { game = false; } }
        _fin.Now = Time.realtimeSinceStartup;
        _fin.Game = game;
        _fin.StartScreen = game && !g && !fin && ak;
        _fin.InGame = game && g && !fin;
        _fin.Finished = game && fin;
        _fin.CountDamage = cd;
        _fin.Auto = WillPlay;
        _fin.RetryOn = Settings.ArcadeShooterAutoRetry.Value;
        _fin.Miss23 = _m23; _fin.Miss24 = _m24;
        _fin.WalkFree = st == ShooterRetryFlow.St.WaitWalk && WalkFree(out _);
        _fin.Clickable = st == ShooterRetryFlow.St.WaitWalk && AutomateOi() != null;
        var a = _flow.Step(_fin);
        if (a == ShooterRetryFlow.Act.None) { if (_flow.State != st) ModLog.Line("SHOOT-RETRY", $"stan {st} → {_flow.State}"); return; }
        int max = ShooterRetryFlow.MaxAttempts;
        switch (a)
        {
            case ShooterRetryFlow.Act.HitRetry:
                ModLog.Line("SHOOT-RETRY", FormattableString.Invariant($"trafienie w podejściu {_flow.Attempt} z {max} (licznik obrażeń {cd:F1}): wyjście z gry tak jak pozycja Wyjście menu (MinigamesController.ExitGame), potem od nowa"));
                Speech.Say(S("sh.hit_retry"), interrupt: false, context: "scene", allowRepeat: true);
                if (!ExitGame()) ModLog.Line("SHOOT-RETRY", "wyjście: brak czynnego MinigamesController");
                break;
            case ShooterRetryFlow.Act.HitGiveUp:
                ModLog.Line("SHOOT-RETRY", FormattableString.Invariant($"trafienie w ostatnim podejściu {_flow.Attempt} z {max}; pierwsze osiągnięcie tej gry już jest, więc wyjście bez wygranej (automat do gier zostaje)"));
                Speech.Say(S("sh.hit_giveup"), interrupt: false, context: "scene", allowRepeat: true);
                if (!ExitGame()) ModLog.Line("SHOOT-RETRY", "wyjście: brak czynnego MinigamesController");
                break;
            case ShooterRetryFlow.Act.HitKeep:
                ModLog.Line("SHOOT-RETRY", FormattableString.Invariant($"trafienie w podejściu {_flow.Attempt} z {max}: automat gra do zwykłej wygranej ({(Settings.ArcadeShooterAutoRetry.Value ? "ostatnie podejście, pierwszego osiągnięcia brak" : "powtórki wyłączone")})"));
                Speech.Say(S("sh.hit_keep"), interrupt: false, context: "scene", allowRepeat: true);
                break;
            case ShooterRetryFlow.Act.HitManual:
                ModLog.Line("SHOOT-RETRY", "trafienie w grze ręcznej: zdanie, jak zacząć od nowa");
                Speech.Say(S("sh.hit_manual"), interrupt: false, context: "scene", allowRepeat: true);
                break;
            case ShooterRetryFlow.Act.Click:
                ClickAutomate();
                break;
            case ShooterRetryFlow.Act.Kick:
                _kick = 1;
                ModLog.Line("SHOOT-RETRY", $"ekran wstępu w podejściu {_flow.Attempt}: klawisz od automatu (Input.anyKeyDown w zakresie Shooter_Main.Update)");
                break;
            case ShooterRetryFlow.Act.Stuck:
            {
                string step = _flow.StuckAt switch { "wyjście" => S("sh.step_exit"), "wstawanie" => S("sh.step_stand"), "ładowanie" => S("sh.step_load"), _ => S("sh.step_start") };
                bool walk = WalkFree(out string why);
                ModLog.Line("SHOOT-RETRY", $"powtórka stanęła: krok {_flow.StuckAt} (limit czasu); chodzenie {(walk ? "wolne" : "zajęte: " + why)}, automat do gier {(AutomateOi() != null ? "czynny" : "nieczynny")}");
                Speech.Say(Location11Strings.F("sh.retry_stuck", step), interrupt: false, context: "scene", allowRepeat: true);
                break;
            }
        }
    }

    private ObjectInteractive AutomateOi()
    {
        try
        {
            var a = _p.Automate;
            if (a == null || !WorldRefs.Alive(a) || a.interactive == null || !WorldRefs.Alive(a.interactive)) return null;
            var oi = a.interactive.GetComponent<ObjectInteractive>();
            return oi != null && oi.active ? oi : null;
        }
        catch { return null; }
    }

    private static bool WalkFree(out string why)
    {
        why = null;
        if (ArcadeMinimum.Running) { why = "automat do gier pracuje"; return false; }
        if (GameplayGate.Mode != GameplayMode.Walk) { why = "tryb " + GameplayGate.Mode; return false; }
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null) { why = "brak postaci"; return false; }
            if (pm.animationRun) { why = "animacja postaci"; return false; }
            if (pm.blockInteractive != 0) { why = "blokada użycia " + pm.blockInteractive; return false; }
            return true;
        }
        catch (Exception ex) { why = ex.GetType().Name; return false; }
    }

    private void ClickAutomate()
    {
        var oi = AutomateOi();
        if (oi == null) { ModLog.Line("SHOOT-RETRY", "kliknięcie: automat do gier nieczynny"); return; }
        try
        {
            Locomotion.StopNote("powtórka strzelanki");
            oi.Click();
            GameRefs.ResetAfk();
            ModLog.Line("SHOOT-RETRY", $"podejście {_flow.Attempt} z {ShooterRetryFlow.MaxAttempts}: ObjectInteractive.Click na automacie do gier (jak G moda)");
        }
        catch (Exception ex) { ModLog.Call("ObjectInteractive.Click (powtórka strzelanki)", ex); }
    }

    private static bool ExitGame()
    {
        try
        {
            foreach (var mc in UnityEngine.Object.FindObjectsOfType<MinigamesController>())
                if (mc != null && mc.gameObject.activeInHierarchy) { mc.ExitGame(); return true; }
        }
        catch (Exception ex) { ModLog.Call("MinigamesController.ExitGame (powtórka strzelanki)", ex); }
        return false;
    }

    internal static void TestStopRetry(string why) { if (_inst == null) return; _inst._flow.Reset(); ModLog.Line("SHOOT-RETRY", "test: powtórki zatrzymane (" + why + ")"); }

    public bool NeedsReminder()
    {
        if (!Settings.CollectiblesOnList.Value) return false;
        try { var a = _p.Automate; if (a == null || !WorldRefs.Alive(a) || a.interactive == null || !WorldRefs.Alive(a.interactive)) return false; } catch { return false; }
        int miss = MissingInSave();
        ModLog.Line("SHOOT-AUTO", $"automat do gier na peronie: brak w zapisie {miss} z 2 osiągnięć tej gry");
        return miss > 0;
    }

    private float _guardAt = float.NegativeInfinity;
    private bool _guardNeed, _guardChecked;

    public bool MarchGuard(string key, out string sentence)
    {
        sentence = null;
        if (key != "l11:way:picture") return false;
        if (!_guardChecked) { _guardChecked = true; _guardNeed = NeedsReminder(); }
        if (!_guardNeed) return false;
        try { var a = _p.Automate; if (a == null || a.interactive == null || !WorldRefs.Alive(a.interactive)) return false; } catch { return false; }
        float now = Time.realtimeSinceStartup;
        if (now - _guardAt < 8f) { ModLog.Line("SHOOT-AUTO", "strażnik automatu do gier: drugie naciśnięcie w 8 s, idę do obrazu"); _guardAt = float.NegativeInfinity; return false; }
        _guardAt = now;
        sentence = S("sh.guard");
        ModLog.Line("SHOOT-AUTO", "strażnik automatu do gier: „Dalsza droga” prowadzi do obrazu, a automat jeszcze stoi; pierwsze naciśnięcie tylko ostrzega");
        return true;
    }

    public void ResetRoom() { _guardChecked = false; _guardAt = float.NegativeInfinity; _flow.Reset(); }

    private static (bool M23, bool M24) MissingEach()
    {
        try
        {
            foreach (var ac in Resources.FindObjectsOfTypeAll<AchievementsController>())
            {
                var data = ac?.dataAchievements;
                if (data == null || data.Length < 24) continue;
                bool Miss(int nr) { var id = data[nr - 1]?.steamAchievement; return string.IsNullOrEmpty(id) || !GlobalAM.ExistsData("Achi " + id); }
                return (Miss(23), Miss(24));
            }
        }
        catch { }
        return (true, true);
    }

    private static int MissingInSave()
    {
        try
        {
            foreach (var ac in Resources.FindObjectsOfTypeAll<AchievementsController>())
            {
                var data = ac?.dataAchievements;
                if (data == null || data.Length < 24) continue;
                int miss = 0;
                foreach (int nr in new[] { 23, 24 })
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
