#if FULL
using HarmonyLib;
using MiSideAccess.Diagnostics;
using UnityEngine;

namespace MiSideAccess.Gameplay;

internal static class HandInputBridge
{
    private static HarmonyLib.Harmony _harmony;
    private static readonly Dictionary<System.Reflection.MethodBase, string> Scoped = new();
    private static readonly List<string> TagStack = new();
    private static int _depth;
    private static int _depthFrame = -1;
    private static bool _mouseOk, _btnOk, _axisOk, _xyOk, _namedOk;
    private static System.Reflection.MethodInfo _mouseGet, _btn, _btnDown, _btnUp, _axis, _gx, _gy, _nDown, _nUp;
    private static System.Reflection.MethodInfo _mousePost, _btnPost, _btnDownPost, _btnUpPost, _axisPost, _gxPost, _gyPost, _nDownPost, _nUpPost;

    public static bool InputOk { get; private set; }

    public static bool InScope => _depth > 0 && _depthFrame == Time.frameCount;

    public static bool InTag(string tag) => tag != null && InScope && TagStack.Contains(tag);

    public static Vector3? MouseScreen { get; set; }

    public static float? MouseX { get; set; }
    public static float? MouseY { get; set; }

    public static string MouseTag { get; set; }

    public static string AxisName { get; set; }
    public static float AxisValue { get; set; }

    public static string AxisName2 { get; set; }
    public static float AxisValue2 { get; set; }

    public static bool? Button { get; private set; }

    private static bool _downPending, _upPending;
    private static int _downFrame = -1, _upFrame = -1;

    public static int Reads { get; private set; }

    private static bool _readLogged;

    public static void Init(HarmonyLib.Harmony harmony) => _harmony = harmony;

    public static HarmonyLib.Harmony Harmony => _harmony;

    private static System.Reflection.MethodInfo M(string name) => typeof(HandInputBridge).GetMethod(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);

    public static bool Scope(System.Reflection.MethodBase m, string what, string tag = null)
    {
        if (m == null || _harmony == null) return false;
        if (Scoped.ContainsKey(m)) return true;
        try
        {
            _harmony.Patch(m, prefix: new HarmonyMethod(M(nameof(In))), postfix: new HarmonyMethod(M(nameof(Out))));
            Scoped[m] = tag ?? string.Empty;
            ModLog.Line("HAND-BRIDGE", $"zakres: {what}{(tag != null ? $" (znacznik {tag})" : string.Empty)} (łatka na metodę klatki gry)");
            return true;
        }
        catch (Exception ex) { ModLog.Line("HAND-BRIDGE", $"zakres {what} NIE wszedł: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return false; }
    }

    private static void In(System.Reflection.MethodBase __originalMethod)
    {
        int f = Time.frameCount;
        if (_depthFrame != f) { _depth = 0; TagStack.Clear(); _depthFrame = f; }
        _depth++;
        string tag = null;
        if (__originalMethod != null) Scoped.TryGetValue(__originalMethod, out tag);
        TagStack.Add(tag ?? string.Empty);
    }

    private static void Out(System.Reflection.MethodBase __originalMethod)
    {
        if (_depth > 0) _depth--;
        if (TagStack.Count > 0) TagStack.RemoveAt(TagStack.Count - 1);
        if (_depth > 0) return;
        if (_downFrame == Time.frameCount) _downPending = false;
        if (_upFrame == Time.frameCount) _upPending = false;
    }

    public static void Manual(Action a)
    {
        int f = Time.frameCount;
        if (_depthFrame != f) { _depth = 0; TagStack.Clear(); _depthFrame = f; }
        _depth++;
        TagStack.Add("manual");
        try { a(); }
        finally
        {
            if (_depth > 0) _depth--;
            if (TagStack.Count > 0) TagStack.RemoveAt(TagStack.Count - 1);
        }
    }

    public static void EnsureInput()
    {
        if (InputOk || _harmony == null) return;
        int ok = 0;
        try
        {
            var it = typeof(UnityEngine.Input);
            _mouseGet ??= it.GetProperty("mousePosition")?.GetGetMethod();
            _btn ??= it.GetMethod("GetMouseButton", new[] { typeof(int) });
            _btnDown ??= it.GetMethod("GetMouseButtonDown", new[] { typeof(int) });
            _btnUp ??= it.GetMethod("GetMouseButtonUp", new[] { typeof(int) });
            _axis ??= it.GetMethod("GetAxis", new[] { typeof(string) });
            _gx ??= typeof(Il2Cpp.GlobalGame).GetMethod(nameof(Il2Cpp.GlobalGame.GetMouseX));
            _gy ??= typeof(Il2Cpp.GlobalGame).GetMethod(nameof(Il2Cpp.GlobalGame.GetMouseY));
            _mousePost ??= M(nameof(MousePost));
            _btnPost ??= M(nameof(BtnPost));
            _btnDownPost ??= M(nameof(BtnDownPost));
            _btnUpPost ??= M(nameof(BtnUpPost));
            _axisPost ??= M(nameof(AxisPost));
            _gxPost ??= M(nameof(GxPost));
            _gyPost ??= M(nameof(GyPost));
            try { _harmony.Patch(_mouseGet, postfix: new HarmonyMethod(_mousePost)); _mouseOk = true; ok++; } catch (Exception ex) { ModLog.Line("HAND-BRIDGE", $"łatka na położenie myszy NIE weszła ({ex.GetType().Name})"); }
            try
            {
                _harmony.Patch(_btn, postfix: new HarmonyMethod(_btnPost));
                _harmony.Patch(_btnDown, postfix: new HarmonyMethod(_btnDownPost));
                _harmony.Patch(_btnUp, postfix: new HarmonyMethod(_btnUpPost));
                _btnOk = true; ok++;
            }
            catch (Exception ex) { ModLog.Line("HAND-BRIDGE", $"łatki na przycisk myszy NIE weszły ({ex.GetType().Name})"); }
            try { _harmony.Patch(_axis, postfix: new HarmonyMethod(_axisPost)); _axisOk = true; ok++; } catch (Exception ex) { ModLog.Line("HAND-BRIDGE", $"łatka na oś NIE weszła ({ex.GetType().Name})"); }
            try
            {
                _harmony.Patch(_gx, postfix: new HarmonyMethod(_gxPost));
                _harmony.Patch(_gy, postfix: new HarmonyMethod(_gyPost));
                _xyOk = true; ok++;
            }
            catch (Exception ex) { ModLog.Line("HAND-BRIDGE", $"łatki na ruch myszy gry NIE weszły ({ex.GetType().Name})"); }
            InputOk = ok > 0;
        }
        catch (Exception ex) { ModLog.Line("HAND-BRIDGE", $"łatki na odczyt wejścia NIE weszły: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("HAND-BRIDGE", $"łatki na odczyt wejścia: kursor {(_mouseOk ? "jest" : "brak")}, przycisk {(_btnOk ? "jest" : "brak")}, oś {(_axisOk ? "jest" : "brak")}, ruch myszy gry {(_xyOk ? "jest" : "brak")}");
    }

    public static void ReleaseInput()
    {
        MouseScreen = null;
        MouseX = MouseY = null;
        MouseTag = null;
        AxisName = null;
        AxisName2 = null;
        Button = null;
        _downPending = _upPending = false;
        _readLogged = false;
        ReleaseNamed();
        if (!InputOk || _harmony == null) return;
        try
        {
            if (_mouseOk) _harmony.Unpatch(_mouseGet, _mousePost);
            if (_btnOk) { _harmony.Unpatch(_btn, _btnPost); _harmony.Unpatch(_btnDown, _btnDownPost); _harmony.Unpatch(_btnUp, _btnUpPost); }
            if (_axisOk) _harmony.Unpatch(_axis, _axisPost);
            if (_xyOk) { _harmony.Unpatch(_gx, _gxPost); _harmony.Unpatch(_gy, _gyPost); }
            _mouseOk = _btnOk = _axisOk = _xyOk = false;
            InputOk = false;
            ModLog.Line("HAND-BRIDGE", "łatki na odczyt wejścia zdjęte");
        }
        catch (Exception ex) { ModLog.Line("HAND-BRIDGE", $"zdjęcie łatek nie wyszło: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    public static void Press()
    {
        Button = true;
        _downPending = true;
        _upPending = false;
    }

    public static void Release()
    {
        if (Button != true) return;
        Button = false;
        _upPending = true;
        _downPending = false;
    }

    public static void ButtonToGame()
    {
        Button = null;
        _downPending = _upPending = false;
    }

    private static void Read(string what)
    {
        Reads++;
        if (_readLogged) return;
        _readLogged = true;
        ModLog.Line("HAND-BRIDGE", $"gra czyta w zakresie wartość moda: {what}");
    }

    private static void MousePost(ref Vector3 __result)
    {
        if (!InScope || !MouseScreen.HasValue) return;
        __result = MouseScreen.Value;
        Read("położenie kursora");
    }

    private static void BtnPost(int __0, ref bool __result)
    {
        if (!InScope || __0 != 0 || !Button.HasValue) return;
        __result = Button.Value;
    }

    private static void BtnDownPost(int __0, ref bool __result)
    {
        if (!InScope || __0 != 0 || !Button.HasValue) return;
        __result = _downPending;
        if (_downPending) { _downFrame = Time.frameCount; Read("naciśnięcie przycisku"); }
    }

    private static void BtnUpPost(int __0, ref bool __result)
    {
        if (!InScope || __0 != 0 || !Button.HasValue) return;
        __result = _upPending;
        if (_upPending) { _upFrame = Time.frameCount; Read("puszczenie przycisku"); }
    }

    private static void AxisPost(string __0, ref float __result)
    {
        if (!InScope || __0 == null) return;
        if (AxisName != null && __0 == AxisName) { __result = AxisValue; Read("oś " + AxisName); return; }
        if (AxisName2 != null && __0 == AxisName2) { __result = AxisValue2; Read("oś " + AxisName2); }
    }

    private static bool MouseHere => InScope && (MouseTag == null || TagStack.Contains(MouseTag));

    private static void GxPost(ref float __result)
    {
        if (!MouseX.HasValue || !MouseHere) return;
        __result = MouseX.Value;
        Read("ruch myszy");
    }

    private static void GyPost(ref float __result)
    {
        if (!MouseY.HasValue || !MouseHere) return;
        __result = MouseY.Value;
    }

    public static bool CtrlGuard { get; set; }

    internal static bool TestCtrl { get; set; }

    public static int CtrlBlocked { get; private set; }

    public static int NamedEdges { get; private set; }

    private static string _namedDownTag, _namedUpTag;
    private static float _namedDownAt, _namedUpAt;
    private static int _ctrlLogFrame = -1;

    public static void EnsureNamed()
    {
        if (_namedOk || _harmony == null) return;
        try
        {
            var it = typeof(UnityEngine.Input);
            _nDown ??= it.GetMethod("GetButtonDown", new[] { typeof(string) });
            _nUp ??= it.GetMethod("GetButtonUp", new[] { typeof(string) });
            _nDownPost ??= M(nameof(NamedDownPost));
            _nUpPost ??= M(nameof(NamedUpPost));
            _harmony.Patch(_nDown, postfix: new HarmonyMethod(_nDownPost) { priority = Priority.Last });
            _harmony.Patch(_nUp, postfix: new HarmonyMethod(_nUpPost) { priority = Priority.Last });
            _namedOk = true;
        }
        catch (Exception ex) { ModLog.Line("HAND-BRIDGE", $"łatki na przycisk „MouseClick” NIE weszły: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("HAND-BRIDGE", $"łatki na przycisk „MouseClick”: {(_namedOk ? "są" : "brak")}; lewy Ctrl {(CtrlClickAllowed ? "klika jak w grze (ArcadeCtrlClick)" : "nie klika w minigrze")}");
    }

    public static void ReleaseNamed()
    {
        CtrlGuard = false;
        _namedDownTag = _namedUpTag = null;
        if (!_namedOk || _harmony == null) return;
        try
        {
            _harmony.Unpatch(_nDown, _nDownPost);
            _harmony.Unpatch(_nUp, _nUpPost);
            _namedOk = false;
            ModLog.Line("HAND-BRIDGE", "łatki na przycisk „MouseClick” zdjęte");
        }
        catch (Exception ex) { ModLog.Line("HAND-BRIDGE", $"zdjęcie łatek na przycisk „MouseClick” nie wyszło: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    public static void NamedDown(string tag) { _namedDownTag = tag; _namedDownAt = Time.realtimeSinceStartup; }

    public static void NamedUp(string tag) { _namedUpTag = tag; _namedUpAt = Time.realtimeSinceStartup; }

    public static bool NamedPending => _namedDownTag != null || _namedUpTag != null;

    public static void NamedCancel()
    {
        if (_namedDownTag == null && _namedUpTag == null) return;
        ModLog.Line("HAND-BRIDGE", $"zbocze od moda nieodebrane w dwóch klatkach przepadło ({_namedDownTag ?? _namedUpTag})");
        _namedDownTag = _namedUpTag = null;
    }

    private static bool CtrlClickAllowed
    {
        get { try { return Config.Settings.ArcadeCtrlClick.Value; } catch { return false; } }
    }

    private static bool CtrlOrigin(bool up)
    {
        try
        {
            if (UnityEngine.Input.GetMouseButton(0) || UnityEngine.Input.GetMouseButtonDown(0) || UnityEngine.Input.GetMouseButtonUp(0)) return false;
            if (TestCtrl) return true;
            return UnityEngine.Input.GetKey(KeyCode.LeftControl) || (up && UnityEngine.Input.GetKeyUp(KeyCode.LeftControl)) || UnityEngine.Input.GetKeyDown(KeyCode.LeftControl);
        }
        catch { return false; }
    }

    private static void NamedDownPost(string __0, ref bool __result)
    {
        if (__0 != "MouseClick") return;
        if (__result && CtrlGuard && !CtrlClickAllowed && !ButtonInputBridge.Decides(__0) && CtrlOrigin(up: false)) { __result = false; CtrlLog("naciśnięcie"); return; }
        if (_namedDownTag == null) return;
        if (Time.realtimeSinceStartup - _namedDownAt > 1f) { ModLog.Line("HAND-BRIDGE", $"naciśnięcie od moda przepadło po 1 s (metoda {_namedDownTag} nie ruszyła)"); _namedDownTag = null; return; }
        if (!InTag(_namedDownTag)) return;
        __result = true;
        _namedDownTag = null;
        NamedEdges++;
        Read("naciśnięcie „MouseClick”");
    }

    private static void NamedUpPost(string __0, ref bool __result)
    {
        if (__0 != "MouseClick") return;
        if (__result && CtrlGuard && !CtrlClickAllowed && !ButtonInputBridge.Decides(__0) && CtrlOrigin(up: true)) { __result = false; CtrlLog("puszczenie"); return; }
        if (_namedUpTag == null) return;
        if (Time.realtimeSinceStartup - _namedUpAt > 1f) { ModLog.Line("HAND-BRIDGE", $"puszczenie od moda przepadło po 1 s (metoda {_namedUpTag} nie ruszyła)"); _namedUpTag = null; return; }
        if (!InTag(_namedUpTag)) return;
        __result = true;
        _namedUpTag = null;
        NamedEdges++;
        Read("puszczenie „MouseClick”");
    }

    private static void CtrlLog(string what)
    {
        if (_ctrlLogFrame == Time.frameCount) return;
        _ctrlLogFrame = Time.frameCount;
        CtrlBlocked++;
        ModLog.Line("HAND-BRIDGE", $"CTRL-BLOCK: {what} „MouseClick” z lewego Ctrl zatrzymane (razem {CtrlBlocked}){(TestCtrl ? " (Ctrl testu)" : string.Empty)}; mysz działa jak w grze");
    }
}
#endif
