#if FULL
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location20;

internal sealed partial class Location20Profile
{
    private float _ventAt = -1f;
    private bool _ventExitSaid, _illusionLogged;

    private static float _ringSaidAt = -100f;

    private static float _ringClipAt = -100f;

    private const float RingDelay = 2.5f;

    private void VentReset()
    {
        _ventAt = -1f;
        _ventExitSaid = _illusionLogged = false;
    }

    internal bool VentIntro => _ventAt > 0f && Now - _ventAt < 4f;

    private void VentTick()
    {
        var q4 = Q4;
        if (!ActiveT(q4)) return;
        var feet = WorldRefs.FeetOrZero;
        if (_ventAt < 0f && feet.y > 8f)
        {
            _ventAt = Now;
            ModLog.Line("L20-VENT", FormattableString.Invariant($"przewód: start, stopy {feet.x:F2};{feet.y:F2};{feet.z:F2}; przysiad wymuszony {NeedSit()}"));
            SceneBeats.Important("l20.vent", S("b.vent"), valid: () => _ventAt > 0f && !_ventExitSaid, explain: false, preempt: true);
            Shot("przewod-start");
            Targets.MarkDirty("przewód");
        }
        if (_ventAt > 0f && Now - _ventAt > 3.5f) SceneBeats.Once("l20.vent_way", S("s.vent_way"), maxReturns: 1);
        if (!_illusionLogged && Used(Child(q4, "Ventilation/TriggerIllusion")))
        {
            _illusionLogged = true;
            ModLog.Line("L20-VENT", "strefa złudzenia przy końcu przewodu zużyta");
            SceneBeats.Once("l20.vent_wall", S("s.vent_wall"), valid: () => !_ventExitSaid, maxReturns: 0);
            Shot("przewod-zludzenie-0");
        }
        if (!_ventExitSaid && Used(Child(q4, "TriggerExitVentilation")))
        {
            _ventExitSaid = true;
            ModLog.Line("L20-VENT", $"wyjście z przewodu; przysiad wymuszony {NeedSit()}");
            SceneBeats.Once("l20.vent_exit", S("s.vent_exit"));
            Shot("przewod-wyjscie");
            Targets.MarkDirty("wyjście z przewodu");
        }
        RingTick();
    }

    private void RingTick()
    {
        if (Now - _ringSaidAt < 15f) return;
        string clip = PlayerClip();
        if (clip == null || !clip.Contains("EnterInInfinityRoom")) return;
        if (Now - _ringClipAt > 15f)
        {
            _ringClipAt = Now;
            ModLog.Line("L20-VENT", $"drzwi na końcu przewodu: animacja przejścia; scen rozgrywki wczytanych {SceneKind.LoadedGameplayScenes}");
            Shot("pierscien-0");
        }
        if (Now - _ringClipAt < RingDelay) return;
        _ringSaidAt = Now;
        SceneBeats.Important("l20.ring", S("b.ring"));
    }

    private void VentCarry()
    {
        try { RingTick(); } catch { }
    }

    private static bool NeedSit()
    {
        try { var pm = WorldRefs.PlayerMove; return pm != null && pm.needSit; } catch { return false; }
    }
}
#endif
