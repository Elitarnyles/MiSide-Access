#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location11;

internal sealed class Location11Paper : IMinigame
{
    private readonly Location11Profile _p;
    private readonly PaperBoard _b = new();

    public Location11Paper(Location11Profile p) { _p = p; }

    public string Id => "układanka";
    public bool KeepsWalkFamily => true;
    public string HoldSentence => S("pz.hold");
    public string Controls => S(Location11Profile.PuzzleMode == Location11Profile.AutoMode.Never ? "pz.controls_noauto" : "pz.controls");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    private static string S(string key) => Location11Strings.Get(key);
    private static string F(string key, params object[] a) => Location11Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private int _sel = -1;
    private Vector2 _cursor;
    private bool _driving;
    private float _yaw = 180f;
    private float _askAt = -10f;
    private bool _scoped;

    private enum Op { Take, Move, Drop, Wait }
    private readonly Queue<(Op Op, int Piece, Vector2 To)> _ops = new();
    private float _opAt;
    private bool _auto;
    private int _autoTries;

    internal PaperBoard Board { get { Read(); return _b; } }
    internal int Selected => _sel;
    internal int HeldIndex => Held;
    internal Vector2 RightDir => Right;
    internal Vector2 FwdDir => Fwd;

    internal bool Solved { get; private set; }

    internal int FitsSaid { get; private set; }

    internal bool AutoUsed { get; private set; }

    public void Reset()
    {
        _sel = -1;
        _driving = false;
        _ops.Clear();
        _auto = false;
        _autoTries = 0;
        Solved = false;
        FitsSaid = 0;
        AutoUsed = false;
        _wasPlay = false;
        _startSaid = false;
    }

    private bool _wasPlay, _startSaid;

    public bool Active
    {
        get
        {
            var br = _p.BlackRoom;
            bool play = false;
            try { play = br != null && br.playPuzle; } catch { }
            if (_wasPlay && !play)
            {
                bool ready = _b.OnCount >= 5 && _b.Solved();
                if (ready && !Solved) { Solved = true; ModLog.Line("PAPER", FormattableString.Invariant($"układanka rozwiązana według gry (koniec zabawy kursorem; największy błąd względem kawałka 1: {_b.MaxError() * 1000f:F1} mm)")); }
                else if (!ready) ModLog.Line("PAPER", "zabawa kursorem skończona bez złożenia (gracz wstał od biurka)");
            }
            _wasPlay = play;
            return play;
        }
    }

    private bool Read()
    {
        var br = _p.BlackRoom;
        if (br == null) return false;
        try
        {
            var f = br.framesFound;
            if (f == null || f.Length < PaperBoard.N) return false;
            for (int i = 0; i < PaperBoard.N; i++)
            {
                var p = f[i];
                var go = p?.puzle;
                _b.On[i] = go != null && go.activeSelf && p.addedTable;
                if (go != null)
                {
                    var pos = go.transform.position;
                    _b.X[i] = pos.x; _b.Z[i] = pos.z;
                    var c = go.GetComponent<BoxCollider>();
                    if (c != null) { var s = c.size; var sc = go.transform.lossyScale; _b.W[i] = Mathf.Abs(s.x * sc.x); _b.H[i] = Mathf.Abs(s.y * sc.y); }
                }
                var full = p.positionForFull;
                _b.FX[i] = full.x; _b.FZ[i] = full.z;
            }
            return true;
        }
        catch { return false; }
    }

    private int Held
    {
        get { try { return _p.BlackRoom?.indexPuzleHold ?? -1; } catch { return -1; } }
    }

    private Vector2 Fwd => new(Mathf.Sin(_yaw * Mathf.Deg2Rad), Mathf.Cos(_yaw * Mathf.Deg2Rad));
    private Vector2 Right => new(Mathf.Cos(_yaw * Mathf.Deg2Rad), -Mathf.Sin(_yaw * Mathf.Deg2Rad));

    private string Need(float dx, float dz)
    {
        var d = new Vector2(dx, dz);
        float r = Vector2.Dot(d, Right), f = Vector2.Dot(d, Fwd);
        var parts = new List<string>();
        if (Mathf.Abs(r) >= 0.003f) parts.Add($"{Cm(Mathf.Abs(r))} {S(r > 0 ? "dir.right" : "dir.left")}");
        if (Mathf.Abs(f) >= 0.003f) parts.Add($"{Cm(Mathf.Abs(f))} {S(f > 0 ? "dir.far" : "dir.near")}");
        return string.Join(S("pz.and"), parts);
    }

    private static string Cm(float m)
    {
        float cm = Mathf.Round(m * 200f) / 2f;
        if (cm < 0.5f) cm = 0.5f;
        return Strings.T("unit.cm", Lang.Num(cm.ToString(cm % 1f == 0f ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture)));
    }

    private string Where(int i)
    {
        float cx = (PaperBoard.CursorMinX + PaperBoard.CursorMaxX) * 0.5f, cz = (PaperBoard.CursorMinZ + PaperBoard.CursorMaxZ) * 0.5f;
        var d = new Vector2(_b.X[i] - cx, _b.Z[i] - cz);
        float r = Vector2.Dot(d, Right), f = Vector2.Dot(d, Fwd);
        string side = r > 0.04f ? S("pos.right") : r < -0.04f ? S("pos.left") : S("pos.center");
        string depth = f > 0.03f ? S("pos.far") : f < -0.03f ? S("pos.near") : null;
        return depth == null ? side : $"{side}, {depth}";
    }

    private string Piece(int i) => F("pz.piece", i + 1, Mathf.RoundToInt(_b.W[i] * 100f), Mathf.RoundToInt(_b.H[i] * 100f), Held == i ? S("pz.held") : Where(i));

    public void OnStart()
    {
        _ops.Clear();
        _auto = false;
        _driving = false;
        _sel = -1;
        try { _yaw = Mathf.Round(Look.Yaw / 90f) * 90f; } catch { _yaw = 180f; }
        EnsureBridge();
        Read();
        ModLog.Line("PAPER", FormattableString.Invariant($"start: na blacie {_b.OnCount} z 5; patrzenie {_yaw:F0}°; kawałki {string.Join(" ", Enumerable.Range(0, 5).Select(i => $"{i + 1}:{_b.X[i]:F3};{_b.Z[i]:F3}{(_b.On[i] ? "" : " (brak)")}"))}; pełne {string.Join(" ", Enumerable.Range(0, 5).Select(i => $"{_b.FX[i]:F4};{_b.FZ[i]:F4}"))}"));
        if (!_startSaid)
        {
            _startSaid = true;
            var on = Enumerable.Range(0, 5).Where(i => _b.On[i]).Select(i => Piece(i)).ToList();
            string text = _b.OnCount < 5 ? F("pz.missing", _b.OnCount) + " " + F("pz.start", string.Join("; ", on)) : F("pz.start", string.Join("; ", on));
            Speech.Say(text, interrupt: false, context: "pz", allowRepeat: true);
            A11y.History.Add(text);
        }
        if (Location11Profile.PuzzleMode == Location11Profile.AutoMode.Always && _b.OnCount >= 5)
        {
            string go = StartAuto("ustawienie PuzzleAutoSolve: zawsze");
            if (!string.IsNullOrEmpty(go)) Speech.Say(go, interrupt: false, context: "pz", allowRepeat: true);
        }

    }

    public void OnStop()
    {
        _ops.Clear();
        _auto = false;
        _driving = false;
        HandInputBridge.MouseScreen = null;
        HandInputBridge.ReleaseInput();
    }

    private void EnsureBridge()
    {
        if (!_scoped)
        {
            _scoped = HandInputBridge.Scope(typeof(Location11_BlackRoom).GetMethod(nameof(Location11_BlackRoom.Update)), "układanka przy biurku (metoda klatki pokoju)");
        }
        HandInputBridge.EnsureInput();
    }

    private void SetCursor(Vector2 world)
    {
        _cursor = world;
        try
        {
            var cam = Camera.main;
            if (cam == null) return;
            var s = cam.WorldToScreenPoint(new Vector3(world.x, 0.907f, world.y));
            HandInputBridge.MouseScreen = new Vector3(s.x, s.y, 0f);
        }
        catch { }
    }

    private void Take(int i)
    {
        var br = _p.BlackRoom;
        if (br == null) return;
        Read();
        SetCursor(new Vector2(_b.X[i], _b.Z[i]));
        _driving = true;
        try { HandInputBridge.Manual(() => br.PuzleTake(i)); }
        catch (Exception ex) { ModLog.Call("Location11_BlackRoom.PuzleTake", ex); return; }
        SetCursor(new Vector2(PaperBoard.ClampX(_b.X[i]), PaperBoard.ClampZ(_b.Z[i])));
        ModLog.Line("PAPER", FormattableString.Invariant($"wzięcie kawałka {i + 1} metodą gry (kursor {_cursor.x:F3};{_cursor.y:F3}); w ręce według gry: {Held + 1}"));
    }

    private void Drop()
    {
        var br = _p.BlackRoom;
        int h = Held;
        if (br == null || h < 0) return;
        try { HandInputBridge.Manual(() => br.PuzleDrop()); }
        catch (Exception ex) { ModLog.Call("Location11_BlackRoom.PuzleDrop", ex); }
        Read();
        ModLog.Line("PAPER", FormattableString.Invariant($"położenie kawałka {h + 1} metodą gry w {_b.X[h]:F4};{_b.Z[h]:F4}; największy błąd względem kawałka 1: {_b.MaxError() * 1000f:F1} mm"));
    }

    private Vector2 Grip
    {
        get { try { var a = _p.BlackRoom.positionMouseAdd; return new Vector2(a.x, a.z); } catch { return Vector2.zero; } }
    }

    public void Tick()
    {
        if (!Read()) return;
        LateFit();
        if (_ops.Count > 0) { AutoTick(); return; }
        int h = Held;
        if (h < 0) return;
        int dr = 0, df = 0;
        if (Keys.Pressed(KeyCode.UpArrow)) df = 1;
        else if (Keys.Pressed(KeyCode.DownArrow)) df = -1;
        else if (Keys.Pressed(KeyCode.RightArrow)) dr = 1;
        else if (Keys.Pressed(KeyCode.LeftArrow)) dr = -1;
        if (dr == 0 && df == 0) return;
        float step = Keys.ShiftHeld ? 0.02f : 0.005f;
        var move = (Right * dr + Fwd * df) * step;
        var want = _cursor + move;
        var clamped = new Vector2(PaperBoard.ClampX(want.x), PaperBoard.ClampZ(want.y));
        if ((clamped - _cursor).magnitude < 0.0005f) { Speech.SayVerbatim(S("pz.edge"), "walk-nav"); return; }
        SetCursor(clamped);
        ModLog.Line("PAPER", FormattableString.Invariant($"strzałka: kawałek {h + 1}, kursor {_cursor.x:F3};{_cursor.y:F3}"));
        _pendingFit = h;
        _pendingAt = Now + 0.12f;
    }

    private int _pendingFit = -1;
    private float _pendingAt;

    internal void LateFit()
    {
        if (_pendingFit < 0 || Now < _pendingAt) return;
        int i = _pendingFit;
        _pendingFit = -1;
        Read();
        Speech.SayVerbatim(FitText(i, moved: true), "walk-nav");
    }

    private string FitText(int i, bool moved)
    {
        var (j, err, dx, dz) = _b.Best(i);
        if (j < 0) return moved ? Where(i) + "." : null;
        if (err <= PaperBoard.FitTol)
        {
            FitsSaid++;
            ModLog.Line
("PAPER", FormattableString.Invariant($"pasuje: kawałek {i + 1} do {j + 1} (błąd pary {err * 1000f:F1} mm)"));
            return F("pz.fits", j + 1);
        }
        if (err <= PaperBoard.GapRange) return F("pz.gap", j + 1, Need(dx, dz));
        return Where(i) + ".";
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (!Read()) return S("pz.wait");
        if (key == Keys.ItemNext || key == Keys.ItemPrev)
        {
            var on = Enumerable.Range(0, 5).Where(i => _b.On[i]).ToList();
            if (on.Count == 0) return S("pz.wait");
            int k = on.IndexOf(_sel);
            k = key == Keys.ItemNext ? (k + 1) % on.Count : (k <= 0 ? on.Count - 1 : k - 1);
            _sel = on[k];
            return F("pz.select", Piece(_sel));
        }
        if (key == Keys.ItemRead)
        {
            if (_sel < 0) return S("pz.no_piece");
            return F("pz.select", Piece(_sel)) + " " + (FitText(_sel, moved: false) ?? string.Empty);
        }
        if (key == Keys.ItemDescribe) return Answer(1, false);
        if (key == Keys.Use)
        {
            if (shift) return AutoKey();
            if (_ops.Count > 0) return S("pz.busy");
            int h = Held;
            if (h >= 0)
            {
                Drop();
                string fit = FitText(h, moved: false);
                return F("pz.drop", h + 1) + (fit != null ? " " + fit : string.Empty);
            }
            if (_sel < 0 || !_b.On[_sel]) return S("pz.no_piece");
            Take(_sel);
            return F("pz.take", _sel + 1);
        }
        return null;
    }

    private string AutoKey()
    {
        if (Location11Profile.PuzzleMode == Location11Profile.AutoMode.Never) return S("pz.auto_off");
        if (_ops.Count > 0) return S("pz.busy");
        if (_b.OnCount < 5) return S("pz.auto_need");
        if (Now - _askAt > 10f) { _askAt = Now; ModLog.Line("PAPER", "Shift z Enterem: pytanie o automat"); return S("pz.auto_ask"); }
        _askAt = -10f;
        return StartAuto("Shift z Enterem, potwierdzone");
    }

    private string StartAuto(string why)
    {
        var br = _p.BlackRoom;
        if (br == null) return S("pz.wait");
        if (Held >= 0) Drop();
        Read();
        float px = _b.X[0], pz = _b.Z[0];
        try { var o = br.framesFound[0].originalForGlue; if (o != null) { px = o.position.x; pz = o.position.z; } } catch { }
        var (_, tx, tz) = _b.Plan(px, pz);
        _ops.Clear();
        for (int i = 0; i < PaperBoard.N; i++)
        {
            float e = new Vector2(_b.X[i] - tx[i], _b.Z[i] - tz[i]).magnitude;
            if (e < 0.0008f) continue;
            _ops.Enqueue((Op.Take, i, Vector2.zero));
            _ops.Enqueue((Op.Move, i, new Vector2(tx[i], tz[i])));
            _ops.Enqueue((Op.Drop, i, Vector2.zero));
        }
        _ops.Enqueue((Op.Wait, -1, Vector2.zero));
        _opAt = Now;
        _auto = true;
        AutoUsed = true;
        _autoTries++;
        ModLog.Line("PAPER", FormattableString.Invariant($"automat rusza ({why}), próba {_autoTries}: kroków {_ops.Count}; cele {string.Join(" ", Enumerable.Range(0, 5).Select(i => $"{i + 1}:{tx[i]:F4};{tz[i]:F4}"))}"));
        return S("pz.auto_go");
    }

    private void AutoTick()
    {
        var (op, i, to) = _ops.Peek();
        switch (op)
        {
            case Op.Take:
                Take(i);
                _ops.Dequeue();
                _opAt = Now;
                return;
            case Op.Move:
            {
                if (Now - _opAt < 0.08f) return;
                var goal = to - Grip;
                goal = new Vector2(PaperBoard.ClampX(goal.x), PaperBoard.ClampZ(goal.y));
                var d = goal - _cursor;
                if (d.magnitude > 0.015f) d = d.normalized * 0.015f;
                SetCursor(_cursor + d);
                float err = new Vector2(_b.X[i] - to.x, _b.Z[i] - to.y).magnitude;
                if (err < 0.0004f || (d.magnitude < 0.0001f && Now - _opAt > 1.5f)) { _ops.Dequeue(); _opAt = Now; }
                if (Now - _opAt > 4f) { ModLog.Line("PAPER", FormattableString.Invariant($"automat: kawałek {i + 1} nie doszedł (błąd {err * 1000f:F1} mm)")); _ops.Dequeue(); _opAt = Now; }
                return;
            }
            case Op.Drop:
                if (Now - _opAt < 0.1f) return;
                Drop();
                _ops.Dequeue();
                _opAt = Now;
                return;
            case Op.Wait:
                if (Now - _opAt < 0.6f) return;
                _ops.Dequeue();
                _auto = false;
                bool play = false;
                try { play = _p.BlackRoom.playPuzle; } catch { }
                ModLog.Line("PAPER", FormattableString.Invariant($"automat: koniec kroków; zabawa kursorem {(play ? "TRWA" : "skończona")}; największy błąd względem kawałka 1: {_b.MaxError() * 1000f:F1} mm"));
                if (play && _autoTries < 2) { StartAuto("druga próba"); return; }
                if (play) Speech.SayVerbatim(S("pz.auto_fail"), "walk-nav");
                return;
        }
    }

    public string Answer(int n, bool second)
    {
        if (!Read()) return S("pz.wait");
        switch (n)
        {
            case 1:
                if (second) return Controls;
                return F("pz.start", string.Join("; ", Enumerable.Range(0, 5).Where(i => _b.On[i]).Select(Piece))) + (_b.OnCount < 5 ? " " + F("pz.missing", _b.OnCount) : string.Empty);
            case 3:
            case 4:
            {
                var pairs = _b.FitPairs();
                string fits = pairs.Count == 0 ? S("pz.fit_none") : F("pz.fit_list", string.Join(", ", pairs.Select(x => F("pz.pair", x.A + 1, x.B + 1))));
                return n == 4 && !second ? (_auto ? S("pz.auto_go") + " " : string.Empty) + fits : fits;
            }
        }
        return null;
    }
}
#endif
