#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.Diagnostics;
using UnityEngine;

namespace MiSideAccess.Gameplay;

internal static class LinesInputBridge
{
    private static HarmonyLib.Harmony _harmony;
    private static bool _installed, _stepOk;
    private static bool _inFixed, _inUpdate, _mouseOk;
    private static System.Reflection.MethodInfo _mouseGet, _btn, _btnDown, _btnUp;
    private static System.Reflection.MethodInfo _mousePost, _btnPost, _btnDownPost, _btnUpPost;

    public static bool InputOk { get; private set; }

    public static bool Driving { get; set; }

    public static Vector3 CursorWorld { get; set; }

    public static bool Held { get; private set; }

    private static bool _downPending, _upPending;
    private static int _downFrame = -1, _upFrame = -1;

    public static int Blocked { get; private set; }

    public static void Install(HarmonyLib.Harmony harmony)
    {
        if (_installed) return;
        _installed = true;
        _harmony = harmony;
        try
        {
            var t = typeof(Location11_GameLinesMain);
            harmony.Patch(t.GetMethod(nameof(Location11_GameLinesMain.FixedUpdate)),
                prefix: new HarmonyMethod(typeof(LinesInputBridge).GetMethod(nameof(FixedPre), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)),
                postfix: new HarmonyMethod(typeof(LinesInputBridge).GetMethod(nameof(FixedPost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            harmony.Patch(t.GetMethod(nameof(Location11_GameLinesMain.Update)),
                prefix: new HarmonyMethod(typeof(LinesInputBridge).GetMethod(nameof(UpdatePre), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)),
                postfix: new HarmonyMethod(typeof(LinesInputBridge).GetMethod(nameof(UpdatePost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            _stepOk = true;
        }
        catch (Exception ex) { ModLog.Line("LINES-BRIDGE", $"łatka na metody klatki łamigłówki NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("LINES-BRIDGE", $"łatka na metody klatki łamigłówki: {(_stepOk ? "jest" : "brak")}; łatki na odczyt wejścia dopiero przy łamigłówce");
    }

    private static System.Reflection.MethodInfo M(string name) => typeof(LinesInputBridge).GetMethod(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);

    public static void EnsureInput()
    {
        if (InputOk || _harmony == null || !_stepOk) return;
        try
        {
            var it = typeof(UnityEngine.Input);
            _mouseGet ??= it.GetProperty("mousePosition")?.GetGetMethod();
            _btn ??= it.GetMethod("GetButton", new[] { typeof(string) });
            _btnDown ??= it.GetMethod("GetButtonDown", new[] { typeof(string) });
            _btnUp ??= it.GetMethod("GetButtonUp", new[] { typeof(string) });
            _mousePost ??= M(nameof(MousePost));
            _btnPost ??= M(nameof(BtnPost));
            _btnDownPost ??= M(nameof(BtnDownPost));
            _btnUpPost ??= M(nameof(BtnUpPost));
            try { _harmony.Patch(_mouseGet, postfix: new HarmonyMethod(_mousePost)); _mouseOk = true; }
            catch (Exception ex) { ModLog.Line("LINES-BRIDGE", $"łatka na położenie myszy NIE weszła ({ex.GetType().Name}); zapas: punkt kursora wpisany po kroku fizyki łamigłówki"); }
            _harmony.Patch(_btn, postfix: new HarmonyMethod(_btnPost));
            _harmony.Patch(_btnDown, postfix: new HarmonyMethod(_btnDownPost));
            _harmony.Patch(_btnUp, postfix: new HarmonyMethod(_btnUpPost));
            InputOk = true;
        }
        catch (Exception ex) { ModLog.Line("LINES-BRIDGE", $"łatki na odczyt wejścia NIE weszły: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("LINES-BRIDGE", $"łatki na odczyt kursora i przycisku: {(InputOk ? "założone" : "brak (mod nie poprowadzi linii)")}");
    }

    public static void ReleaseInput()
    {
        Driving = false;
        Held = false;
        _downPending = _upPending = false;
        if (!InputOk || _harmony == null) return;
        try
        {
            if (_mouseOk) _harmony.Unpatch(_mouseGet, _mousePost);
            _mouseOk = false;
            _harmony.Unpatch(_btn, _btnPost);
            _harmony.Unpatch(_btnDown, _btnDownPost);
            _harmony.Unpatch(_btnUp, _btnUpPost);
            InputOk = false;
            ModLog.Line("LINES-BRIDGE", "łatki na odczyt wejścia zdjęte (łamigłówka zamknięta)");
        }
        catch (Exception ex) { ModLog.Line("LINES-BRIDGE", $"zdjęcie łatek nie wyszło: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    public static void Press()
    {
        Held = true;
        _downPending = true;
        _upPending = false;
    }

    public static void Release()
    {
        if (!Held) return;
        Held = false;
        _upPending = true;
        _downPending = false;
    }

    public static void ForceRelease()
    {
        Held = false;
        _upPending = true;
        _downPending = false;
        Driving = true;
    }

    public static void Adopt()
    {
        Held = true;
        _downPending = false;
        _upPending = false;
    }

    public static void ResetState()
    {
        Driving = false;
        Held = false;
        _downPending = _upPending = false;
    }

    internal static void TestDrop()
    {
        Driving = false;
        Held = false;
        _downPending = _upPending = false;
        ModLog.Line("LINES-BRIDGE", "test: przycisk i kursor moda zgubione (stan po pauzie w pierwszym wydaniu 0.10.1)");
    }

    private static bool CtrlOrigin()
    {
        try
        {
            bool ctrl = UnityEngine.Input.GetKey(KeyCode.LeftControl) || UnityEngine.Input.GetKeyUp(KeyCode.LeftControl);
            bool mouse = UnityEngine.Input.GetMouseButton(0) || UnityEngine.Input.GetMouseButtonUp(0);
            return ctrl && !mouse;
        }
        catch { return false; }
    }

    private static void FixedPre() => _inFixed = true;

    private static void ApplyCursor(Location11_GameLinesMain inst)
    {
        if (!Driving || inst == null) return;
        try
        {
            var w = CursorWorld;
            var tp = inst.transform.position;
            switch ((int)inst.axisGame)
            {
                case 0: w.x = tp.x; break;
                case 1: w.y = tp.y; break;
                default: w.z = tp.z; break;
            }
            inst.positionMouseFix = w;
            inst.positionMouse = CursorWorld;
            if (!_exactLogged) { _exactLogged = true; ModLog.Line("LINES-BRIDGE", $"kursor dokładny: punkt kursora wpisywany grze przed jej klatką (oś {(int)inst.axisGame})"); }
        }
        catch { }
    }

    private static bool _exactLogged;

    private static void FixedPost(Location11_GameLinesMain __instance)
    {
        _inFixed = false;
        ApplyCursor(__instance);
    }

    private static void UpdatePre(Location11_GameLinesMain __instance)
    {
        _inUpdate = true;
        ApplyCursor(__instance);
    }

    private static void UpdatePost()
    {
        _inUpdate = false;
        if (_downFrame == Time.frameCount) _downPending = false;
        if (_upFrame == Time.frameCount) _upPending = false;
    }

    private static void MousePost(ref Vector3 __result)
    {
        if (!_inFixed || !Driving) return;
        try
        {
            var cam = Camera.main;
            if (cam == null) return;
            var s = cam.WorldToScreenPoint(CursorWorld);
            __result = new Vector3(s.x, s.y, 0f);
        }
        catch { }
    }

    private static int _blockLogFrame = -1;

    private static bool Ours(string name) => (_inUpdate || _inFixed) && name == "MouseClick";

    private static void Block(ref bool result)
    {
        if (!result) return;
        result = false;
        if (_blockLogFrame != Time.frameCount) { _blockLogFrame = Time.frameCount; Blocked++; if (Blocked <= 5 || Blocked % 50 == 0) ModLog.Line("LINES-BRIDGE", $"przycisk z lewego Ctrl zatrzymany (razem {Blocked})"); }
    }

    private static void BtnPost(string __0, ref bool __result)
    {
        if (!Ours(__0)) return;
        if (Driving) { __result = Held; return; }
        if (CtrlOrigin()) Block(ref __result);
    }

    private static void BtnDownPost(string __0, ref bool __result)
    {
        if (!Ours(__0)) return;
        if (Driving)
        {
            __result = _downPending;
            if (_downPending && _inUpdate) _downFrame = Time.frameCount;
            return;
        }
        if (CtrlOrigin()) Block(ref __result);
    }

    private static void BtnUpPost(string __0, ref bool __result)
    {
        if (!Ours(__0)) return;
        if (Driving)
        {
            __result = _upPending;
            if (_upPending && _inUpdate) _upFrame = Time.frameCount;
            return;
        }
        if (CtrlOrigin()) Block(ref __result);
    }
}
#endif
