using MiSideAccess.A11y;
using MiSideAccess.A11y.Sound;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Localization;
using UnityEngine;
using UnityEngine.AI;

namespace MiSideAccess.Scenes.Location4;

internal sealed class PenguinsEar
{
    private Il2Cpp.MT_GameCnowballs _g;

    private bool _prevPlay, _prevCountdown;
    private int _map, _mapsYou, _mapsMita, _mapsDraw;
    private int _prevScoreYou = -1, _prevScoreMita = -1;
    private GameObject _target;
    private bool _manual;
    private float _nextPulse, _nextBuzz, _pathAt = -1f;
    private Vector3? _corner;
    private bool _pathWarned;
    private int _collectYou, _collectMita;

    private static string S(string key) => Location4Strings.Get(key);

    private static float Now => Time.realtimeSinceStartup;

    public void Attach(Il2Cpp.MT_GameCnowballs g)
    {
        _g = g;
        _prevPlay = _prevCountdown = false;
        _map = _mapsYou = _mapsMita = _mapsDraw = 0;
        _prevScoreYou = _prevScoreMita = -1;
        _target = null;
        _manual = false;
        _nextPulse = _nextBuzz = 0f;
        _pathAt = -1f;
        _corner = null;
        _pathWarned = false;
        _collectYou = _collectMita = 0;
        ModLog.Line("TV-PENGUIN", "lodowisko na ekranie");
#if FULL
        PenguinsAuto.Attach(g);
#endif
    }

    public void Detach()
    {
        ModAudio.StopAll("koniec gry");
#if FULL
        PenguinsAuto.Detach();
#endif
        _g = null;
    }

    public bool InMap
    {
        get { try { return _g != null && _g.play; } catch { return false; } }
    }

    public int MapsYou => _mapsYou;
    public int MapsMita => _mapsMita;
    public int MapsDraw => _mapsDraw;

#if FULL
    public string Intro() => S(PenguinsAuto.On ? "p.intro" : "p.intro_manual") + (ModAudio.Failed ? " " + S("f.no_sound") : string.Empty);
#else
    public string Intro() => S("p.intro") + (ModAudio.Failed ? " " + S("f.no_sound") : string.Empty);
#endif

    public static string Legend(string gameName) => Location4Strings.F("p.legend", gameName, Settings.SoundPathCorners.Value ? S("p.legend_corner") : string.Empty)
        + " " + S("tv.volume") + (ModAudio.Failed ? " " + S("f.no_sound") : string.Empty);

    public static string SoundLegend() => S("p.sounds");

    private bool Axes(out Vector3 right, out Vector3 up, out Vector3 normal)
    {
        right = Vector3.right; up = Vector3.forward; normal = Vector3.up;
        try
        {
            normal = _g.transform.up;
            var cam = _g.cameraT;
            if (cam == null) return true;
            right = Vector3.ProjectOnPlane(cam.right, normal).normalized;
            up = Vector3.ProjectOnPlane(cam.forward + cam.up, normal).normalized;
            if (right.sqrMagnitude < 0.5f || up.sqrMagnitude < 0.5f) { right = _g.transform.right; up = _g.transform.forward; }
            return true;
        }
        catch { return false; }
    }

    private Vector3 You { get { try { return _g.playerRb.position; } catch { return Vector3.zero; } } }

    private Vector3 Mita { get { try { return _g.rbMita.position; } catch { return Vector3.zero; } } }

    private Vector2 Rel(Vector3 from, Vector3 to)
    {
        Axes(out var r, out var u, out _);
        var d = to - from;
        return new Vector2(Vector3.Dot(d, r), Vector3.Dot(d, u));
    }

    internal static float PanFor(Vector2 rel) => Mathf.Clamp(rel.x / 6f, -1f, 1f);

    internal static double HzFor(Vector2 rel, double center = 600) => center * Math.Pow(2, Mathf.Clamp(rel.y, -6f, 6f) / 6f);

    internal static float GapFor(float dist) => dist < 0.8f ? 0.06f : Mathf.Clamp(0.06f + 0.05f * dist, 0.08f, 0.5f);

    internal const double RefHz = 600;

    internal const double MitaHz = 262;

    private List<GameObject> Balls()
    {
        var list = new List<GameObject>();
        try
        {
            var bo = _g.ballsObjects;
            if (bo == null) return list;
            for (int i = 0; i < bo.Count; i++)
            {
                var b = bo[i];
                if (b != null && b.activeInHierarchy) list.Add(b);
            }
        }
        catch { }
        return list;
    }

    private static float Flat(Vector2 v) => v.magnitude;

    private void PickTarget(List<GameObject> balls, Vector3 you)
    {
        bool alive = _target != null && balls.Contains(_target);
        if (!alive) { _target = null; _manual = false; _corner = null; _pathAt = -1f; }
        if (_manual && alive) return;
        GameObject best = null;
        float bestD = float.MaxValue;
        foreach (var b in balls)
        {
            float d = Flat(Rel(you, b.transform.position));
            if (d < bestD) { bestD = d; best = b; }
        }
        if (best == null) return;
        if (_target == null) { _target = best; _pathAt = -1f; return; }
        float cur = Flat(Rel(you, _target.transform.position));
        if (best != _target && bestD < cur - 1.5f) { _target = best; _pathAt = -1f; _corner = null; }
    }

    private NavMeshPath _path;

    private void UpdatePath(Vector3 you, Vector3 goal)
    {
        if (!Settings.SoundPathCorners.Value) { _corner = null; return; }
        if (Now - _pathAt < 0.15f) return;
        _pathAt = Now;
        try
        {
            int mask = NavMesh.AllAreas;
            try { mask = _g.navigationMita.areaMask; } catch { }
            NavMeshHit hit;
            bool blocked = NavMesh.Raycast(you, goal, out hit, mask);
            if (!blocked) { _corner = null; return; }
            _path ??= new NavMeshPath();
            Vector3 a = you, b = goal;
            if (NavMesh.SamplePosition(you, out var ha, 1.5f, mask)) a = ha.position;
            if (NavMesh.SamplePosition(goal, out var hb, 1.5f, mask)) b = hb.position;
            if (!NavMesh.CalculatePath(a, b, mask, _path)) { NoPath("brak drogi"); return; }
            var corners = _path.corners;
            if (corners == null || corners.Length < 2) { _corner = null; return; }
            for (int i = 1; i < corners.Length; i++)
            {
                if (Vector3.Distance(corners[i], you) > 0.4f) { _corner = i < corners.Length - 1 ? corners[i] : null; return; }
            }
            _corner = null;
        }
        catch (Exception ex) { NoPath(ex.GetType().Name + " " + ModLog.FirstLine(ex.Message)); }
    }

    private void NoPath(string why)
    {
        _corner = null;
        if (_pathWarned) return;
        _pathWarned = true;
        ModLog.Line("TV-PENGUIN", "droga po siatce nawigacyjnej niedostępna (" + why + "); dźwięk wskazuje kulkę prosto");
    }

    private bool Countdown
    {
        get
        {
            try
            {
                var t = _g.textStart;
                return !_g.play && t != null && t.gameObject.activeInHierarchy && _g.countStart > 0f;
            }
            catch { return false; }
        }
    }

    public void Tick(Action<string, string> say)
    {
        if (_g == null) return;
        bool play = InMap;
        bool countdown = Countdown;
        int sy = 0, sm = 0;
        try { sy = _g.scorePlayer; sm = _g.scoreMita; } catch { }
#if FULL
        PenguinsAuto.CountdownTick(countdown && !_prevCountdown, countdown);
#endif

        if (countdown && !_prevCountdown)
        {
            _map++;
            int n = Balls().Count;
            ModLog.Line("TV-PENGUIN", $"mapa {_map}: odliczanie, kulek {n}");
            string ms = Location4Strings.F("p.map_start", _map, Location4Strings.Count(n, "p.ball_forms"));
#if FULL
            string am = PenguinsAuto.MapSentence(_map);
            if (am != null) ms += " " + am;
#endif
            say(ms, "mapa");
        }
        if (play && !_prevPlay)
        {
            if (_map == 0) _map = 1;
            _prevScoreYou = sy;
            _prevScoreMita = sm;
            _collectYou = _collectMita = 0;
            _casts = _buzzes = 0;
            _target = null;
            _manual = false;
            _nextPulse = 0f;
            ModLog.Line("TV-PENGUIN", $"mapa {_map}: start");
        }
        if (_prevScoreYou >= 0 && sy > _prevScoreYou)
        {
            _collectYou += sy - _prevScoreYou;
            if (Settings.SoundHitCue.Value)
                ModAudio.Event("pingwiny.zbierasz", "take_you", r => Synth.TwoTones(r, 1320, 1760, 0.025), 1320, 0f, 0.6f, $"twoje {sy}");
            _corner = null;
            _pathAt = -1f;
        }
        if (_prevScoreMita >= 0 && sm > _prevScoreMita)
        {
            _collectMita += sm - _prevScoreMita;
            if (Settings.SoundHitCue.Value)
                ModAudio.Event("pingwiny.zbiera_mita", "take_mita", r => Synth.Tone(r, 220, 0.07, Wave.Sine), 220, PanFor(Rel(You, Mita)), 0.6f, $"jej {sm}");
        }
        _prevScoreYou = sy;
        _prevScoreMita = sm;

        if (!play && _prevPlay)
        {
            ModAudio.StopAll("koniec mapy");
            if (sy > sm) _mapsYou++; else if (sm > sy) _mapsMita++; else _mapsDraw++;
            ModLog.Line("TV-PENGUIN", $"mapa {_map}: koniec, kulki ty {sy}, Mita {sm}; zebranych sygnałem: twoich {_collectYou}, jej {_collectMita}; sprawdzeń ściany przy prędkości {_casts}, ostrzeżeń {_buzzes}");
            say(Location4Strings.F("p.map_end", sy, sm), "koniec mapy");
        }
        _prevPlay = play;
        _prevCountdown = countdown;
        if (!play) return;

        var you = You;
        var mita = Mita;
        var balls = Balls();
        PickTarget(balls, you);
        float now = Now;

        if (_target != null)
        {
            var goal = _target.transform.position;
            UpdatePath(you, goal);
            Vector3 aim = _corner ?? goal;
            var rel = Rel(you, aim);
            float dist = Flat(Rel(you, goal));
            if (now >= _nextPulse)
            {
                float gap = GapFor(dist);
                bool corner = _corner.HasValue;
                if (corner)
                    ModAudio.PulseShaped("pingwiny.cel", "corner", (r, q) => Synth.TwoTones(r, q, q, 0.022, Wave.Hollow), HzFor(rel), PanFor(rel), 0.6f, gap,
                        $"zakret x={rel.x:F2} y={rel.y:F2} d={dist:F2}");
                else
                    ModAudio.PulseShaped("pingwiny.cel", "ref", (r, q) => Synth.RefTone(r, RefHz, q, 0.018, 0.012, 0.03, Wave.Sine), HzFor(rel), PanFor(rel), 0.6f, gap,
                        $"kulka x={rel.x:F2} y={rel.y:F2} d={dist:F2}");
                _nextPulse = now + gap;
            }
        }

        var rm = Rel(you, mita);
        float dm = Flat(rm);
        double mhz = HzFor(rm, MitaHz) * (1 + 0.02 * Math.Sin(2 * Math.PI * 4 * now));
        float mgain = 0.07f + 0.23f * Mathf.Clamp01(1f - (dm - 1f) / 14f);
        ModAudio.Loop("pingwiny.mita", Wave.Triangle, MitaHz, mhz, PanFor(rm), mgain, $"x={rm.x:F2} y={rm.y:F2}");

        if (Settings.SoundWallCue.Value) WallWarning(you, now);
    }

    private void WallWarning(Vector3 you, float now)
    {
        if (now < _nextBuzz) return;
        Vector3 vel;
        try { vel = _g.playerRb.velocity; } catch { return; }
        Axes(out _, out _, out var n);
        vel = Vector3.ProjectOnPlane(vel, n);
        float speed = vel.magnitude;
        if (speed < 2f) return;
        try
        {
            var dir = vel / speed;
            _casts++;
            var side = Vector3.Cross(n, dir).normalized * 0.25f;
            float best = float.MaxValue;
            Vector3 point = Vector3.zero;
            foreach (var off in new[] { Vector3.zero, side, -side })
            {
                var hits = Physics.RaycastAll(you + n * 0.5f + off, dir, speed * 0.6f + 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++)
                {
                    var h = hits[i];
                    Collider c = null;
                    try { c = h.collider; } catch { }
                    if (c == null) continue;
                    Rigidbody rb = null;
                    try { rb = c.attachedRigidbody; } catch { }
                    if (rb != null) continue;
                    float dist = h.distance - 0.25f;
                    if (dist < best) { best = Mathf.Max(0.01f, dist); point = h.point; }
                }
            }
            if (best == float.MaxValue) return;
            _buzzes++;
            float tti = best / speed;
            var rel = Rel(you, point);
            float gap = Mathf.Clamp(tti * 0.5f, 0.08f, 0.3f);
            float gain = 0.3f + 0.3f * Mathf.Clamp01(1f - tti / 0.6f);
            ModAudio.Pulse("pingwiny.sciana", Wave.Rumble, 160, 0.06, PanFor(rel), gain, gap, $"zderzenie za {tti:F2} s");
            _nextBuzz = now + gap;
        }
        catch (Exception ex)
        {
            if (!_castWarned) { _castWarned = true; ModLog.Line("TV-PENGUIN", $"ostrzeżenie przed ścianą: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        }
    }

    private int _casts, _buzzes;
    private bool _castWarned;

    private string Where(Vector2 rel)
    {
        float ax = Mathf.Abs(rel.x), ay = Mathf.Abs(rel.y);
        if (rel.magnitude < 0.5f) return S("p.here");
        var parts = new List<string>();
        if (ax >= 0.25f) parts.Add(Strings.Meters(ax) + " " + S(rel.x >= 0 ? "p.dir_right" : "p.dir_left"));
        if (ay >= 0.25f) parts.Add(Strings.Meters(ay) + " " + S(rel.y >= 0 ? "p.dir_up" : "p.dir_down"));
        return string.Join(S("p.and"), parts);
    }

    public string OnModKey(KeyCode key, Func<KeyCode, bool> isKey)
    {
        if (_g == null) return null;
        var you = You;
        var balls = Balls().OrderBy(b => Flat(Rel(you, b.transform.position))).ToList();
        if (balls.Count == 0) return S("p.target_none");
        if (isKey(MiSideAccess.Input.Keys.ItemRead))
        {
            _manual = false;
            _target = null;
            PickTarget(balls, you);
            return S("p.auto") + " " + TargetText();
        }
        if (!isKey(MiSideAccess.Input.Keys.ItemNext) && !isKey(MiSideAccess.Input.Keys.ItemPrev)) return null;
        int idx = _target != null ? balls.IndexOf(_target) : -1;
        idx = isKey(MiSideAccess.Input.Keys.ItemNext) ? idx + 1 : idx - 1;
        if (idx < 0) idx = balls.Count - 1;
        if (idx >= balls.Count) idx = 0;
        _target = balls[idx];
        _manual = true;
        _corner = null;
        _pathAt = -1f;
        _nextPulse = 0f;
        ModLog.Line("TV-PENGUIN", $"cel wybrany klawiszem: {idx + 1} z {balls.Count}");
        return Location4Strings.F("p.pick", idx + 1, balls.Count, Where(Rel(you, _target.transform.position)));
    }

    private string MitaMotion()
    {
        try
        {
            Axes(out var r, out var u, out _);
            var vel = _g.rbMita.velocity;
            var v2 = new Vector2(Vector3.Dot(vel, r), Vector3.Dot(vel, u));
            if (v2.magnitude < 1f) return S("p.mita_still");
            var parts = new List<string>();
            if (Mathf.Abs(v2.x) >= 0.4f * v2.magnitude) parts.Add(S(v2.x >= 0 ? "p.dir_right" : "p.dir_left"));
            if (Mathf.Abs(v2.y) >= 0.4f * v2.magnitude) parts.Add(S(v2.y >= 0 ? "p.dir_up" : "p.dir_down"));
            return Location4Strings.F("p.mita_moves", string.Join(S("p.and"), parts));
        }
        catch { return string.Empty; }
    }

    private string Overview()
    {
        var balls = Balls();
        if (balls.Count == 0) return S("p.target_none");
        var you = You;
        int ru = 0, rd = 0, lu = 0, ld = 0;
        foreach (var b in balls)
        {
            var rel = Rel(you, b.transform.position);
            if (rel.x >= 0) { if (rel.y >= 0) ru++; else rd++; }
            else { if (rel.y >= 0) lu++; else ld++; }
        }
        return Location4Strings.F("p.overview", ru, rd, lu, ld);
    }

    private string TargetText()
    {
        var balls = Balls();
        if (_target == null || !balls.Contains(_target)) return balls.Count == 0 ? S("p.target_none") : S("p.no_target");
        return Location4Strings.F("p.target", Where(Rel(You, _target.transform.position)), balls.Count);
    }

    public string Answer(int n, bool second, Func<string> hints, string gameName)
    {
        if (_g == null) return null;
        int sy = 0, sm = 0;
        try { sy = _g.scorePlayer; sm = _g.scoreMita; } catch { }
        int left = Balls().Count;
        string pause = InMap ? string.Empty : " " + S("p.break");
        switch (n)
        {
            case 1: return second ? (InMap ? SoundLegend() : Legend(gameName)) : TargetText() + pause;
            case 2: return second ? hints() : Location4Strings.F("p.mita", Where(Rel(You, Mita)), MitaMotion());
            case 3: return second ? Overview() : Location4Strings.F("p.state", sy, sm, left);
            case 4: return second ? null : Location4Strings.F("p.goal", Math.Max(1, _map)) + " " + Location4Strings.F("p.maps", _mapsYou, _mapsMita);
        }
        return null;
    }
}
