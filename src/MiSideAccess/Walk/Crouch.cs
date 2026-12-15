using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;

namespace MiSideAccess.Walk;

public static class Crouch
{
    private static bool _modCrouched;

    public static bool ModCrouched => _modCrouched;

    public static void Reset()
    {
        _modCrouched = false;
    }

    public static void Toggle()
    {
        var pm = WorldRefs.PlayerMove;
        if (pm == null) return;
        bool can = false, need = false;
        try { can = pm.canSit; need = pm.needSit; } catch { }
        if (!can)
        {
            if (_modCrouched) { try { pm.SitNeed(false); } catch { } _modCrouched = false; }
            ModLog.Line("CROUCH", "canSit=0");
            Speech.SayVerbatim(Strings.T("walk.cannot_crouch"), "walk-nav");
            return;
        }
        bool on = !need;
        try { pm.SitNeed(on); }
        catch (Exception ex) { ModLog.Call("PlayerMove.SitNeed", ex); return; }
        _modCrouched = on;
        ModLog.Line("CROUCH", on ? "kucanie" : "wstawanie");
        Speech.SayVerbatim(Strings.T(on ? "walk.crouch_on" : "walk.crouch_off"), "walk-nav");
    }
}
