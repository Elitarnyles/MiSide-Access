#if FULL
using HarmonyLib;
using MiSideAccess.Diagnostics;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Input;

internal static class GameAxisBridge
{
    private static bool _installed;
    private static bool _inStep;
    private static float _turnUntil = float.NegativeInfinity;
    private static int _mouseFrames, _moveFrames;
    private static bool _mouseLogged, _moveLogged;

    private const float TurnCredit = 0.5f;

    public static bool Installed { get; private set; }

    private static HarmonyLib.Harmony _harmony;
    private static bool _axisTried;
    private static bool _stepOk;

    public static void Install(HarmonyLib.Harmony harmony)
    {
        if (_installed) return;
        _installed = true;
        _harmony = harmony;
        try
        {
            var upd = typeof(Il2Cpp.Location1Tutorial).GetMethod(nameof(Il2Cpp.Location1Tutorial.Update));
            harmony.Patch(upd,
                prefix: new HarmonyMethod(typeof(GameAxisBridge).GetMethod(nameof(StepPre), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)),
                postfix: new HarmonyMethod(typeof(GameAxisBridge).GetMethod(nameof(StepPost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            _stepOk = true;
        }
        catch (Exception ex) { ModLog.Line("AXIS-BRIDGE", $"łatka na metodę klatki gry NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("AXIS-BRIDGE", $"łatka na metodę klatki gry: {(_stepOk ? "jest" : "brak")}; łatka na odczyt osi dopiero przy okienkach na początku gry");
    }

    public static void EnsureAxis()
    {
        if (_axisTried || _harmony == null || !_stepOk) return;
        _axisTried = true;
        try
        {
            var m = typeof(UnityEngine.Input).GetMethod("GetAxis", new[] { typeof(string) });
            _harmony.Patch(m, postfix: new HarmonyMethod(typeof(GameAxisBridge).GetMethod(nameof(AxisPost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            Installed = true;
            ModLog.Line("AXIS-BRIDGE", "łatki: 2 z 2 (oś działa tylko w jednej metodzie gry; odczyt osi założony przy okienkach)");
        }
        catch (Exception ex) { ModLog.Line("AXIS-BRIDGE", $"łatka na odczyt osi NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    public static void NoteTurn()
    {
        float now = Time.realtimeSinceStartup;
        _turnUntil = Mathf.Max(_turnUntil, now) + TurnCredit;
    }

    private static void StepPre() => _inStep = true;

    private static void StepPost() => _inStep = false;

    private static void AxisPost(string __0, ref float __result)
    {
        if (!_inStep || __0 == null) return;
        if (Mathf.Abs(__result) > 0.0001f) return;
        try
        {
            if (__0 == "Mouse X")
            {
                if (Time.realtimeSinceStartup < _turnUntil || Look.LookingAround)
                {
                    __result = 0.01f;
                    _mouseFrames++;
                    if (!_mouseLogged) { _mouseLogged = true; ModLog.Line("AXIS-BRIDGE", "obrót moda liczy się jak ruch myszą"); }
                }
            }
            else if (__0 == "Vertical")
            {
                if (Locomotion.Active)
                {
                    __result = 1f;
                    _moveFrames++;
                    if (!_moveLogged) { _moveLogged = true; ModLog.Line("AXIS-BRIDGE", "marsz moda liczy się jak klawisz ruchu"); }
                }
            }
        }
        catch { }
    }

    internal static bool InStep => _inStep;

    public static (int Mouse, int Move) Frames => (_mouseFrames, _moveFrames);
}
#endif
