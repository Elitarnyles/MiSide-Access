#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location12;

internal sealed class Location12Freeze : IMinigame
{
    private readonly Location12Profile _p;

    public Location12Freeze(Location12Profile p) { _p = p; }

    public string Id => "zamrożenie14";
    private static string S(string key) => Location12Strings.Get(key);
    private static float Now => Time.realtimeSinceStartup;

    private float _since = -1f;

    public void Reset() { _since = -1f; }

    public bool Active
    {
        get
        {
            if (!SceneKind.IsSixteenthLocation || _p.Cur != Location12Profile.Stage.Frozen) return false;
            try { var pm = WorldRefs.PlayerMove; return pm != null && pm.dontMove; } catch { return false; }
        }
    }

    public string HoldSentence => S("frozen.hold");
    public string Controls => null;

    public void OnStart()
    {
        _since = Now;
        ModLog.Line("L12-FREEZE", "ruch zabrany po podniesieniu rzeczy; gra czeka na spojrzenie");
    }

    public void OnStop()
    {
        ModLog.Line("L12-FREEZE", FormattableString.Invariant($"ruch wrócił po {(_since > 0f ? Now - _since : 0f):F1} s"));
        _since = -1f;
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    public void Tick()
    {
        if (_since > 0f && (SceneBeats.HasFired("l12.head") || Now - _since > 3f))
            SceneBeats.Once("l12.frozen", S("s.frozen"), valid: () => _p.Cur == Location12Profile.Stage.Frozen, maxReturns: 1);
    }

    public string Answer(int n, bool second) => n == 1 ? S("frozen.f1") : null;

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.RemoteUse || (key == Keys.ItemRead && shift)) return AimHead();
        if (key == Keys.TurnLeft) { Look.TurnBy(shift ? -90f : -30f); return MinigameHost.Silent; }
        if (key == Keys.TurnRight) { Look.TurnBy(shift ? 90f : 30f); return MinigameHost.Silent; }
        if (key == Keys.TurnBack) { if (shift) Look.StartLookAround(); else Look.TurnBy(180f); return MinigameHost.Silent; }
        return HoldSentence;
    }

    private string AimHead()
    {
        var go = _p.O.Go(Location12Profile.HideHead);
        if (go == null) return HoldSentence;
        Vector3 at;
        try { at = go.transform.position; } catch { return HoldSentence; }
        Look.CancelAround("zamrożenie");
        Look.AimAt(at);
        ModLog.Line("L12-FREEZE", FormattableString.Invariant($"G: wzrok tam, gdzie gra czeka ({at.x:F2};{at.y:F2};{at.z:F2})"));
        return S("frozen.g");
    }
}
#endif
