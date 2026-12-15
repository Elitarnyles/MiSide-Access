#if FULL
using HarmonyLib;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using UnityEngine;

namespace MiSideAccess.Gameplay;

internal static class ArcadeClickBridge
{
    private static HarmonyLib.Harmony _harmony;
    private static bool _installed, _stepOk;
    private static bool _inUpdate;
    private static bool _pending;
    private static int _consumedFrame = -1;
    private static float _pendingAt;
    private static System.Reflection.MethodInfo _downMethod, _downPost;

    public static bool InputOk { get; private set; }

    public static int Clicks { get; private set; }

    public static int Blocked { get; private set; }

    private static bool CtrlClickAllowed
    {
        get { try { return Settings.ArcadeCtrlClick.Value; } catch { return false; } }
    }

    private static bool CtrlOrigin()
    {
        try { return UnityEngine.Input.GetKey(KeyCode.LeftControl) && !UnityEngine.Input.GetMouseButton(0); }
        catch { return false; }
    }

    public static void Install(HarmonyLib.Harmony harmony)
    {
        if (_installed) return;
        _installed = true;
        _harmony = harmony;
        try
        {
            var upd = typeof(ArcadeMain).GetMethod(nameof(ArcadeMain.Update));
            harmony.Patch(upd,
                prefix: new HarmonyMethod(typeof(ArcadeClickBridge).GetMethod(nameof(UpdatePre), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)),
                postfix: new HarmonyMethod(typeof(ArcadeClickBridge).GetMethod(nameof(UpdatePost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            _stepOk = true;
        }
        catch (Exception ex) { ModLog.Line("MM-BRIDGE", $"łatka na metodę klatki minigry NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("MM-BRIDGE", $"łatka na metodę klatki minigry: {(_stepOk ? "jest" : "brak")}; łatka na odczyt przycisku dopiero przy minigrze");
    }

    public static void EnsureInput()
    {
        if (InputOk || _harmony == null || !_stepOk) return;
        try
        {
            _downMethod ??= typeof(UnityEngine.Input).GetMethod("GetButtonDown", new[] { typeof(string) });
            _downPost ??= typeof(ArcadeClickBridge).GetMethod(nameof(DownPost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            _harmony.Patch(_downMethod, postfix: new HarmonyMethod(_downPost));
            InputOk = true;
        }
        catch (Exception ex) { ModLog.Line("MM-BRIDGE", $"łatka na odczyt przycisku NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("MM-BRIDGE", $"łatka na odczyt przycisku: {(InputOk ? "założona" : "brak (Enter nie przewija tekstu)")}; lewy Ctrl {(CtrlClickAllowed ? "klika jak w grze (ArcadeCtrlClick)" : "nie klika")}");
    }

    public static void ReleaseInput()
    {
        _pending = false;
        if (!InputOk || _harmony == null || _downMethod == null || _downPost == null) return;
        try
        {
            _harmony.Unpatch(_downMethod, _downPost);
            InputOk = false;
            ModLog.Line("MM-BRIDGE", "łatka na odczyt przycisku zdjęta (minigra zamknięta)");
        }
        catch (Exception ex) { ModLog.Line("MM-BRIDGE", $"zdjęcie łatki na odczyt przycisku nie wyszło: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    public static bool RequestClick()
    {
        if (!InputOk) return false;
        _pending = true;
        _pendingAt = Time.realtimeSinceStartup;
        return true;
    }

    private static void UpdatePre(ArcadeMain __instance)
    {
        _inUpdate = true;
        if (_pending && Time.realtimeSinceStartup - _pendingAt > 1f) _pending = false;
        bool zero = _pending || (!InputOk && !CtrlClickAllowed && CtrlOrigin());
        if (!zero) return;
        try
        {
            if (__instance != null && __instance.objectCast != null)
            {
                __instance.objectCast = null;
                if (!_pending) Blocked++;
            }
        }
        catch { }
    }

    private static void UpdatePost()
    {
        _inUpdate = false;
        if (_consumedFrame == Time.frameCount && _pending)
        {
            _pending = false;
            Clicks++;
            ModLog.Line("MM-BRIDGE", $"kliknięcie od moda przyjęte przez minigrę (razem {Clicks})");
        }
    }

    private static int _blockLogFrame = -1;

    private static void DownPost(string __0, ref bool __result)
    {
        if (!_inUpdate || __0 != "MouseClick") return;
        if (__result && !_pending && !CtrlClickAllowed && CtrlOrigin())
        {
            __result = false;
            if (_blockLogFrame != Time.frameCount) { _blockLogFrame = Time.frameCount; Blocked++; ModLog.Line("MM-BRIDGE", $"kliknięcie z lewego Ctrl zatrzymane (razem {Blocked}); mysz działa jak w grze"); }
            return;
        }
        if (!_pending || __result) return;
        __result = true;
        _consumedFrame = Time.frameCount;
    }
}
#endif
