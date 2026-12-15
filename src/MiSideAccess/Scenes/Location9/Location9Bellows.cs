#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Scenes.Location9;

internal sealed class Location9Bellows
{
    private readonly Location9Profile _p;

    public Location9Bellows(Location9Profile p) { _p = p; }

    private int _saidStep;
    private int _pendingStep;
    private float _saidAt = float.NegativeInfinity;
    private bool _readySaid;
    private bool _wasHolding;

    internal static int ProgressSaid { get; private set; }

    public void Reset()
    {
        _saidStep = 0;
        _pendingStep = 0;
        _saidAt = float.NegativeInfinity;
        _readySaid = false;
        _wasHolding = false;
        ProgressSaid = 0;
    }

    private static string S(string key) => Location9Strings.Get(key);

    internal static ObjectAnimationPlayerHold CurrentTap()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null || !pm.animationRun) return null;
            var now = pm.scrAnimationNow;
            if (now == null) return null;
            var h = now.gameObject.GetComponent<ObjectAnimationPlayerHold>();
            if (h == null || h.hold) return null;
            return h;
        }
        catch { return null; }
    }

    public bool Holding
    {
        get
        {
            var h = CurrentTap();
            try { return h != null && !h.ready && WorldRefs.PlayerMove.animationLoopRun; } catch { return false; }
        }
    }

    public bool IsHint(Interface_KeyHint_Key h)
    {
        try { return h != null && h.gameObject.name == "3D HintKey Blowdown"; } catch { return false; }
    }

    public void Tick()
    {
        var h = CurrentTap();
        if (h == null) { _wasHolding = false; return; }
        float p = 0f;
        bool ready = false;
        try { p = Mathf.Clamp01(h.animationTimeHoldNow); ready = h.ready || p >= 0.999f; } catch { }
        if (!_wasHolding) { _wasHolding = true; ModLog.Line("BELLOWS", "gra trzyma postać przy miechu (stukanie E)"); }
        float now = Time.realtimeSinceStartup;
        if (ready)
        {
            if (_readySaid) return;
            _readySaid = true;
            ModLog.Line("BELLOWS", $"gotowe; zdań o postępie {ProgressSaid}");
            Say(S("bellows.ready"));
            return;
        }
        int step = Mathf.FloorToInt(p * 10f + 0.001f);
        if (step > _pendingStep) _pendingStep = step;
        if (_pendingStep > _saidStep && _pendingStep < 10 && now - _saidAt >= 0.7f)
        {
            _saidStep = _pendingStep;
            _saidAt = now;
            ProgressSaid++;
            ModLog.Line("BELLOWS", $"postęp {p:F2}");
            Say(Location9Strings.F("bellows.progress", _saidStep * 10));
        }
    }

    private static void Say(string text)
    {
        Speech.Say(text, interrupt: true, context: "bellows", allowRepeat: true, valid: Speech.NoReturn);
    }
}
#endif
