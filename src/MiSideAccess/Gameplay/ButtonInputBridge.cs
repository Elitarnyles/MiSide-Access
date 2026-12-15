#if FULL
using HarmonyLib;
using MiSideAccess.Diagnostics;
using UnityEngine;

namespace MiSideAccess.Gameplay;

internal static class ButtonInputBridge
{
    private static bool _patched, _ok;
    private static readonly List<string> Stack = new();
    private static int _stackFrame = -1;
    private static readonly Dictionary<string, ButtonLease> Leases = new(StringComparer.Ordinal);
    private static int _lastHitFrame = -1;

    public static int Frames { get; private set; }

    public static int Downs { get; private set; }

    public static bool Ready => _ok;

    public static bool EnsureInput()
    {
        if (_patched) return _ok;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("BUTTON-BRIDGE", "brak Harmony: most przycisków nie wejdzie"); return false; }
        _patched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        int ok = 0;
        try
        {
            var gbd = typeof(UnityEngine.Input).GetMethod("GetButtonDown", new[] { typeof(string) });
            h.Patch(gbd, postfix: new HarmonyMethod(typeof(ButtonInputBridge).GetMethod(nameof(DownPost), flags)) { priority = Priority.Low });
            ok++;
        }
        catch (Exception ex) { ModLog.Line("BUTTON-BRIDGE", $"łatka na Input.GetButtonDown NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try
        {
            var gb = typeof(UnityEngine.Input).GetMethod("GetButton", new[] { typeof(string) });
            h.Patch(gb, postfix: new HarmonyMethod(typeof(ButtonInputBridge).GetMethod(nameof(HeldPost), flags)) { priority = Priority.Low });
            ok++;
        }
        catch (Exception ex) { ModLog.Line("BUTTON-BRIDGE", $"łatka na Input.GetButton NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        _ok = ok == 2;
        ModLog.Line("BUTTON-BRIDGE", $"łatki mostu przycisków: {ok} z 2 (Input.GetButtonDown i Input.GetButton, tylko w zakresie metody klatki minigry)");
        return _ok;
    }

    private static bool _axesPatched, _axesOk;

    public static bool EnsureAxes()
    {
        if (_axesPatched) return _axesOk;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("BUTTON-BRIDGE", "brak Harmony: osie mostu nie wejdą"); return false; }
        _axesPatched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        try
        {
            var ga = typeof(UnityEngine.Input).GetMethod("GetAxis", new[] { typeof(string) });
            h.Patch(ga, postfix: new HarmonyMethod(typeof(ButtonInputBridge).GetMethod(nameof(AxisPost), flags)) { priority = Priority.Low });
            _axesOk = true;
        }
        catch (Exception ex) { ModLog.Line("BUTTON-BRIDGE", $"łatka na Input.GetAxis NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("BUTTON-BRIDGE", $"łatka osi mostu: {(_axesOk ? "jest" : "BRAK")} (Input.GetAxis, tylko w zakresie metody klatki minigry)");
        return _axesOk;
    }

    private static bool _upsPatched, _upsOk;

    public static bool EnsureUps()
    {
        if (_upsPatched) return _upsOk;
        var h = HandInputBridge.Harmony;
        if (h == null) { ModLog.Line("BUTTON-BRIDGE", "brak Harmony: puszczenia mostu nie wejdą"); return false; }
        _upsPatched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        try
        {
            var gbu = typeof(UnityEngine.Input).GetMethod("GetButtonUp", new[] { typeof(string) });
            h.Patch(gbu, postfix: new HarmonyMethod(typeof(ButtonInputBridge).GetMethod(nameof(UpPost), flags)) { priority = Priority.Low });
            _upsOk = true;
        }
        catch (Exception ex) { ModLog.Line("BUTTON-BRIDGE", $"łatka na Input.GetButtonUp NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("BUTTON-BRIDGE", $"łatka puszczeń mostu: {(_upsOk ? "jest" : "BRAK")} (Input.GetButtonUp, tylko w zakresie metody klatki minigry)");
        return _upsOk;
    }

    private static void UpPost(string __0, ref bool __result)
    {
        var r = Current()?.UpResult(__0, Time.frameCount);
        if (r.HasValue) __result = r.Value;
    }

    private static void AxisPost(string __0, ref float __result)
    {
        var l = Current();
        if (l == null) return;
        int f = Time.frameCount;
        var r = l.AxisResult(__0, f);
        if (!r.HasValue) return;
        __result = r.Value;
        if (_lastHitFrame != f) { _lastHitFrame = f; Frames++; }
    }

    public static ButtonLease Lease(string tag, params string[] buttons)
    {
        if (!Leases.TryGetValue(tag, out var l)) { l = new ButtonLease(tag, buttons); Leases[tag] = l; }
        return l;
    }

    public static void Enter(string tag)
    {
        int f = Time.frameCount;
        if (_stackFrame != f) { Stack.Clear(); _stackFrame = f; }
        Stack.Add(tag);
    }

    public static void Exit()
    {
        if (_stackFrame == Time.frameCount && Stack.Count > 0) Stack.RemoveAt(Stack.Count - 1);
    }

    private static ButtonLease Current()
    {
        if (_stackFrame != Time.frameCount || Stack.Count == 0) return null;
        return Leases.TryGetValue(Stack[Stack.Count - 1], out var l) ? l : null;
    }

    public static bool Decides(string button)
    {
        var l = Current();
        return l != null && l.Result(button, false, Time.frameCount).HasValue;
    }

    private static void DownPost(string __0, ref bool __result) => Apply(__0, true, ref __result);

    private static void HeldPost(string __0, ref bool __result) => Apply(__0, false, ref __result);

    private static void Apply(string button, bool down, ref bool result)
    {
        var l = Current();
        if (l == null) return;
        int f = Time.frameCount;
        var r = l.Result(button, down, f);
        if (!r.HasValue) return;
        result = r.Value;
        if (_lastHitFrame != f) { _lastHitFrame = f; Frames++; }
        if (down && r.Value) Downs++;
    }
}
#endif
