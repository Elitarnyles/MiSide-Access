#if FULL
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

internal sealed class Location11Turret : IMinigame
{
    private readonly Location11Profile _p;

    public Location11Turret(Location11Profile p) { _p = p; }

    public string Id => "armata";
    public bool KeepsWalkFamily => true;
    public string HoldSentence => S(_on ? "tu.hold_on" : "tu.hold_off");
    public string Controls => S("tu.controls");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;
    public bool QuietRound => _on;

    private static string S(string key) => Location11Strings.Get(key);
    private static string F(string key, params object[] a) => Location11Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private Location11_Lift _lift;
    private float _liftAt = float.NegativeInfinity;

    internal Location11_Lift Lift
    {
        get
        {
            if (_lift != null && WorldRefs.Alive(_lift)) return _lift;
            _lift = null;
            if (Now - _liftAt < 1f) return null;
            _liftAt = Now;
            try
            {
                foreach (var l in Resources.FindObjectsOfTypeAll<Location11_Lift>())
                    if (l != null && l.gameObject.scene.buildIndex >= 0 && SceneKind.InLocation(l.gameObject)) { _lift = l; break; }
            }
            catch { }
            return _lift;
        }
    }

    public bool Active
    {
        get
        {
            var l = Lift;
            try { return l != null && l.turretUse; } catch { return false; }
        }
    }

    private bool _on, _userStopped, _introSaid;

    internal static int Shots { get; private set; }
    internal static int Hits { get; private set; }
    internal static int Deaths { get; private set; }
    internal static float MaxTurn { get; private set; }
    internal static int Sits { get; private set; }

    private static bool Setting()
    {
        try { return Settings.TurretAutoAim.Value; } catch { return true; }
    }

    public void OnStart()
    {
        Sits++;
        _on = Setting() && !_userStopped;
        _aimAt = Now;
        _lastShotAt = -1f;
        ModLog.Line("TURRET", $"armata: gracz siedzi (posadzeń {Sits}); automat {(_on ? "celuje" : "wyłączony")}");
        string text = _on ? (_introSaid ? S("tu.again") : S("tu.intro")) : S("tu.intro_off");
        _introSaid = true;
        Say(text);
    }

    public void OnStop()
    {
        ModLog.Line("TURRET", $"armata: koniec siedzenia; strzałów {Shots}, trafień {Hits}, porażek {Deaths}, największy obrót {MaxTurn:F0}°/s");
    }

    private static void Say(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("TURRET", $"mówi: {text}");
        Speech.Say(text, interrupt: false, context: "turret", allowRepeat: true, urgent: true);
        History.Add(text);
    }

    public void Tick() { }

    private readonly List<(Location11_LiftEnemy E, Vector3 Head, float D)> _enemies = new();

    private void Enemies(Location11_Lift l, Vector3 eye)
    {
        _enemies.Clear();
        try
        {
            var list = l.enemys;
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var g = list[i];
                if (g == null || !g.activeInHierarchy) continue;
                var e = g.GetComponent<Location11_LiftEnemy>();
                if (e == null || e.kill || e.flyLose || e.hp <= 0) continue;
                var head = HeadOf(e);
                _enemies.Add((e, head, Vector3.Distance(eye, head)));
            }
        }
        catch { }
        _enemies.Sort((a, b) => a.D.CompareTo(b.D));
    }

    private static Vector3 HeadOf(Location11_LiftEnemy e)
    {
        try
        {
            var cols = e.colliders;
            if (cols != null)
                for (int i = 0; i < cols.Length; i++)
                {
                    var c = cols[i];
                    if (c == null || c.name != "H") continue;
                    var col = c.GetComponent<Collider>();
                    return col != null ? col.bounds.center : c.transform.position;
                }
        }
        catch { }
        try { return e.transform.position; } catch { return Vector3.zero; }
    }

    private float _aimAt, _lastShotAt = -1f, _deathAt = -1f, _logAt, _diagAt;
    private bool _animLogged;
    private bool _useWas;
    private const float TurnRate = 540f;

    public void Drive()
    {
        var l = Lift;
        if (l == null) return;
        bool use = false;
        try { use = l.turretUse; } catch { }
        if (_useWas && !use)
        {
            float x = 0f;
            try { x = l.transform.position.x; } catch { }
            if (x < 300f)
            {
                Deaths++;
                _deathAt = Now;
                ModLog.Line("TURRET", FormattableString.Invariant($"PORAŻKA: stwór dopadł gracza (porażek {Deaths}, wagon x {x:F1}); strzałów {Shots}, trafień {Hits}"));
                Say(S(_on || Setting() ? "tu.fail" : "tu.fail_off"));
                if (Setting()) { _on = true; _userStopped = false; }
            }
            else
            {
                ModLog.Line("TURRET", FormattableString.Invariant($"koniec jazdy (wagon x {x:F1}); strzałów {Shots}, w głowę {Hits}, porażek {Deaths}"));
                Say(S("tu.end"));
                _deathAt = -1f;
            }
        }
        _useWas = use;
        if (!use)
        {
            if (_on && _deathAt > 0f && Now - _deathAt > 2.5f && GameplayGate.Mode == GameplayMode.Walk) PressStart(l);
            return;
        }
        if (!_on) return;
        var pm = WorldRefs.PlayerMove;
        var camT = WorldRefs.CameraT;
        if (pm == null || camT == null) return;
        bool paused = false;
        try { paused = Time.timeScale <= 0f; } catch { }
        if (paused) return;
        Vector3 eye = camT.position;
        Enemies(l, eye);
        if (_enemies.Count == 0) return;
        var target = _enemies[0];
        float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
        float step = TurnRate * dt;
        try
        {
            float y0 = pm.rotX, p0 = pm.rotY;
            float dy, dp;
            if (ShotLine(l, out var ps, out var c))
            {
                var d = target.Head - ps;
                dy = Mathf.DeltaAngle(YawOf(c), YawOf(d)) * 0.7f;
                dp = Mathf.DeltaAngle(PitchOf(c), PitchOf(d)) * 0.7f;
            }
            else
            {
                var (yaw, pitch) = Look.Toward(target.Head);
                dy = Mathf.DeltaAngle(y0, yaw);
                dp = Mathf.DeltaAngle(p0, pitch);
            }
            float mag = Mathf.Sqrt(dy * dy + dp * dp);
            float k = mag > step ? step / mag : 1f;
            float lim = 0f;
            try { lim = pm.angleHeadRotateAnimation; } catch { }
            if (lim > 1f)
            {
                float ax = pm.rotXAnim, ay = pm.rotYAnim;
                pm.rotXAnim = Mathf.Clamp(ax + dy * k, -lim, lim);
                pm.rotYAnim = Mathf.Clamp(ay + dp * k, -lim * 0.7f, lim * 0.7f);
                if (!_animLogged) { _animLogged = true; ModLog.Line("TURRET", FormattableString.Invariant($"spojrzenie w animacji siedzenia: granica {lim:F0}°")); }
            }
            else
            {
                float lo = pm.clampRotYMin, hi = pm.clampRotYMax;
                if (hi <= lo) { lo = -85f; hi = 89f; }
                pm.rotX = Geo.Norm360(y0 + dy * k);
                pm.rotY = Mathf.Clamp(p0 + dp * k, lo, hi);
            }
            float turn = mag * k / dt;
            if (turn > MaxTurn) MaxTurn = turn;
            GameRefs.ResetAfk();
        }
        catch { }
        if (Now - _lastShotAt < 0.12f) return;
        var hit = BarrelHit(l);
        if (hit == null && Speech.TestSink && Now - _diagAt > 3f)
        {
            _diagAt = Now;
            try
            {
                var ps = l.pointShot; var tt = l.targetTurret;
                float ang = ps != null && tt != null ? Vector3.Angle(tt.position - ps.position, target.Head - ps.position) : -1f;
                float rxa = 0f, rya = 0f;
                try { rxa = pm.rotXAnim; rya = pm.rotYAnim; } catch { }
                ModLog.Line("TURRET", FormattableString.Invariant($"bez trafienia: stworów {_enemies.Count}, najbliższy {target.D:F1} m, kąt linii strzału do jego głowy {ang:F1}°, spojrzenie w animacji {rxa:F0}° i {rya:F0}°, strzałów {Shots}"));
            }
            catch { }
        }
        if (hit == null) return;
        try
        {
            l.Shot();
            Shots++;
            if (hit == "H") Hits++;
            _lastShotAt = Now;
            if (Speech.TestSink && Now - _logAt > 1f) { _logAt = Now; ModLog.Line("TURRET", $"strzał w {(hit == "H" ? "głowę" : "tułów")} (strzałów {Shots}, w głowę {Hits}); stworów {_enemies.Count}, najbliższy {target.D:F1} m"); }
        }
        catch (Exception ex) { ModLog.Call("Location11_Lift.Shot", ex); }
    }

    private bool _axisLogged;

    private string BarrelHit(Location11_Lift l)
    {
        try
        {
            var ps = l.pointShot;
            var tt = l.targetTurret;
            if (ps == null || tt == null) return null;
            var dir = (tt.position - ps.position).normalized;
            if (dir.sqrMagnitude < 0.5f) return null;
            if (!_axisLogged)
            {
                _axisLogged = true;
                var cam = WorldRefs.CameraT;
                string ang = cam != null ? FormattableString.Invariant($"{Vector3.Angle(dir, cam.forward):F1}°") : "-";
                ModLog.Line("TURRET", $"linia strzału: od wylotu do punktu celowania gry; kąt do przodu kamery {ang}");
            }
            if (!Physics.Raycast(ps.position, dir, out RaycastHit h, 80f, l.layerEnemy.value, QueryTriggerInteraction.Collide)) return null;
            var c = h.collider;
            if (c == null) return null;
            string n = c.name;
            if (n != "H" && n != "B") return null;
            var e = c.GetComponentInParent<Location11_LiftEnemy>();
            if (e == null || e.kill || e.flyLose || e.hp <= 0) return null;
            return n;
        }
        catch { return null; }
    }

    private static bool ShotLine(Location11_Lift l, out Vector3 from, out Vector3 dir)
    {
        from = Vector3.zero; dir = Vector3.zero;
        try
        {
            var ps = l.pointShot; var tt = l.targetTurret;
            if (ps == null || tt == null) return false;
            from = ps.position;
            dir = tt.position - from;
            return dir.sqrMagnitude > 0.01f;
        }
        catch { return false; }
    }

    private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

    private static float PitchOf(Vector3 v) => -Mathf.Atan2(v.y, Mathf.Max(new Vector2(v.x, v.z).magnitude, 0.01f)) * Mathf.Rad2Deg;

    private float _pressAt = -1f;

    private void PressStart(Location11_Lift l)
    {
        if (Now - _pressAt < 2f) return;
        _pressAt = Now;
        try
        {
            var btn = _p.Bk("Room 8 (Train)/Game/Lift/Lift ButtonStart");
            var oi = btn != null ? btn.GetComponent<ObjectInteractive>() ?? btn.GetComponentInChildren<ObjectInteractive>() : null;
            if (oi == null || !oi.active || !oi.gameObject.activeInHierarchy) { ModLog.Line("TURRET", "przycisk startu jeszcze nieczynny"); return; }
            Look.AimAt(oi.transform.position);
            oi.Click();
            _deathAt = -1f;
            ModLog.Line("TURRET", "przycisk startu użyty jak Enter (po porażce)");
        }
        catch (Exception ex) { ModLog.Call("ObjectInteractive.Click (przycisk startu)", ex); }
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemRead && shift && !alt)
        {
            if (_on) { _on = false; _userStopped = true; ModLog.Line("TURRET", "gracz zatrzymał automat celowania"); return S("tu.stopped"); }
            _on = true; _userStopped = false; ModLog.Line("TURRET", "gracz wznowił automat celowania"); return S("tu.resumed");
        }
        return null;
    }

    public string Answer(int n, bool second)
    {
        if (n != 4 || second) return null;
        var l = Lift;
        var camT = WorldRefs.CameraT;
        if (l == null || camT == null) return null;
        Enemies(l, camT.position);
        string state = S(_on ? "tu.status_on" : "tu.status_off");
        if (_enemies.Count == 0) return state + " " + S("tu.none");
        return state + " " + F("tu.count", _enemies.Count, Geo.Meters(_enemies[0].D));
    }
}
#endif
