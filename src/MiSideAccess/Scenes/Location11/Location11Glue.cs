#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location11;

internal sealed class Location11Glue : IMinigame
{
    private readonly Location11Profile _p;
    private readonly GlueDriver _d = new();

    public Location11Glue(Location11Profile p) { _p = p; }

    public string Id => "klejenie";
    public bool KeepsWalkFamily => true;
    public string HoldSentence => S("gl.hold");
    public string Controls => S("gl.controls");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    private static string S(string key) => Location11Strings.Get(key);
    private static string F(string key, params object[] a) => Location11Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    private bool _driving, _scoped, _wasWork, _built;
    private float _startAt, _sayAt, _lastAt;
    private int _lastGlued = -1, _total;
    private readonly List<bool> _glued = new();

    internal bool Finished { get; private set; }

    internal int GluedCount => _lastGlued;
    internal float Seconds { get; private set; }

    public void Reset()
    {
        _driving = false;
        _wasWork = false;
        _built = false;
        Finished = false;
        _lastGlued = -1;
        _holdSaid = false;
        _d.Reset();
    }

    private bool Work
    {
        get { try { var b = _p.BlackRoom; return b != null && b.glueWork; } catch { return false; } }
    }

    public bool Active
    {
        get
        {
            bool w = Work;
            if (_wasWork && !w && !Finished)
            {
                Finished = true;
                Seconds = _startAt > 0f ? Now - _startAt : -1f;
                ModLog.Line("GLUE", FormattableString.Invariant($"klejenie skończone według gry (glueWork zgaszone); sklejonych przy ostatnim odczycie {_lastGlued} z {_total}; {(_startAt > 0f ? $"{Seconds:F1} s od Entera" : "bez prowadzenia moda")}"));
                HandInputBridge.MouseX = HandInputBridge.MouseY = null;
                HandInputBridge.ReleaseInput();
                _driving = false;
            }
            _wasWork = w;
            return w;
        }
    }

    public void OnStart()
    {
        if (!_scoped) _scoped = HandInputBridge.Scope(typeof(Location11_BlackRoom).GetMethod(nameof(Location11_BlackRoom.LateUpdate)), "klejenie (metoda klatki pokoju po Update)");
        BuildLines();
        ModLog.Line("GLUE", $"start: szwów {_d.Lines.Count}, punktów {_total}");
        if (!_holdSaid)
        {
            _holdSaid = true;
            Speech.Say(S("gl.hold"), interrupt: false, context: "gl", allowRepeat: true);
        }
    }

    private bool _holdSaid;


    public void OnStop()
    {
        _driving = false;
        HandInputBridge.MouseX = HandInputBridge.MouseY = null;
        HandInputBridge.ReleaseInput();
    }

    private void BuildLines()
    {
        _d.Lines.Clear();
        _total = 0;
        try
        {
            var lines = _p.BlackRoom?.linesForGlue;
            if (lines == null) return;
            for (int l = 0; l < lines.Length; l++)
            {
                var lr = lines[l];
                var pts = new List<(float X, float Z)>();
                if (lr != null)
                {
                    var o = lr.transform.position;
                    for (int k = 0; k < lr.positionCount; k++) { var p = lr.GetPosition(k); pts.Add((o.x + p.x, o.z + p.z)); }
                }
                _d.Lines.Add(pts);
                _total += pts.Count;
            }
            _d.Build();
            _built = true;
        }
        catch (Exception ex) { ModLog.Line("GLUE", $"szwy: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private int ReadGlued()
    {
        _glued.Clear();
        int n = 0;
        try
        {
            var lines = _p.BlackRoom?.linesForGlue;
            if (lines == null) return _lastGlued;
            for (int l = 0; l < lines.Length; l++)
            {
                var lr = lines[l];
                int cnt = l < _d.Lines.Count ? _d.Lines[l].Count : 0;
                for (int k = 0; k < cnt; k++)
                {
                    bool g = lr != null && Mathf.Abs(lr.GetPosition(k).y + 0.02f) < 0.0001f;
                    _glued.Add(g);
                    if (g) n++;
                }
            }
        }
        catch { return _lastGlued; }
        return n;
    }

    public void Tick()
    {
        if (!_built) BuildLines();
        int glued = ReadGlued();
        if (glued != _lastGlued) { _lastGlued = glued; _lastAt = Now; }
        if (!_driving) { HandInputBridge.MouseX = HandInputBridge.MouseY = null; return; }
        var b = _p.BlackRoom;
        if (b == null) return;
        float speed = 0f;
        try { speed = b.speedMouse; } catch { }
        if (speed < 95f) { HandInputBridge.MouseX = HandInputBridge.MouseY = 0f; return; }
        Vector3 cur, tip;
        try { cur = b.positionMouse; tip = b.pointNeedleGlue.position; }
        catch { return; }
        float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
        var (dx, dz) = _d.Step(cur.x, cur.z, tip.x, tip.z, _glued, dt);
        HandInputBridge.MouseX = -dx;
        HandInputBridge.MouseY = -dz;
        if (Now - _sayAt > 4f && glued > 0)
        {
            _sayAt = Now;
            Speech.Say(F("gl.progress", glued, _total, Math.Max(0, _total - 9)), interrupt: false, context: "gl", allowRepeat: true);
        }
        if (Now - _traceAt > 1f) { _traceAt = Now; ModLog.Line("GLUE", FormattableString.Invariant($"t {Now - _startAt:F1} kursor {cur.x:F4};{cur.z:F4} czubek {tip.x:F4};{tip.z:F4} sklejone {glued}/{_total} faza {_d.Phase}")); }
        if (_d.Done)
        {
            _driving = false;
            HandInputBridge.MouseX = HandInputBridge.MouseY = null;
            ModLog.Line("GLUE", $"prowadzenie: koniec drogi pędzla; sklejonych {glued} z {_total}");
            if (Work) Speech.SayVerbatim(S("gl.stuck"), "walk-nav");
        }
    }

    private float _traceAt;

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key != Keys.Use) return null;
        if (!Work) return S("gl.wait");
        if (_driving) return S("gl.busy");
        if (!_scoped) return S("gl.wait");
        HandInputBridge.EnsureInput();
        BuildLines();
        _d.Reset();
        _driving = true;
        if (_startAt <= 0f) _startAt = Now;
        _sayAt = Now;
        ModLog.Line("GLUE", "Enter: mod prowadzi pędzel po szwach");
        return S("gl.go");
    }

    public string Answer(int n, bool second)
    {
        if (n == 4 && !second || n == 3) return F("gl.progress", Math.Max(0, _lastGlued), _total, Math.Max(0, _total - 9));
        if (n == 1 && second) return Controls;
        return null;
    }
}
#endif
