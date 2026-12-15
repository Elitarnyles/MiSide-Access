using System.Globalization;
using HarmonyLib;
using MiSideAccess.Config;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

internal static class TestInput
{
    private static bool _installed, _checked, _selfOk, _fallback;
    private static HarmonyLib.Harmony _harmony;

    public static bool Active { get; set; }

    public static bool SelfOk => _selfOk;

    public static bool Fallback => _fallback;

    private static readonly HashSet<string> Names = new(StringComparer.Ordinal)
#if FULL
        { "Left", "Right", "Up", "Down", "Interactive", "Horizontal", "Vertical", "Cancel", "Submit", "MouseClick", "Slider", "Shift", "Sit", "Mouse X", "Mouse Y", "Space" };
#else
        { "Left", "Right", "Up", "Down", "Interactive", "Horizontal", "Vertical" };
#endif

    private sealed class Button
    {
        public int From = int.MaxValue;
        public int Until = int.MinValue;
        public bool Held;
    }

    private static readonly Dictionary<string, Button> Buttons = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, float> Axes = new(StringComparer.Ordinal);

    public static int SimCount { get; private set; }

    private static int Frame => Time.frameCount;

    public static void Install(HarmonyLib.Harmony harmony)
    {
#if FULL
        if (_installed || !(Settings.DevMenuTour.Value || Settings.DevWalkRun.Value || Settings.DevPhoneRun.Value)) return;
#else
        if (_installed || !Settings.DevWalkRun.Value) return;
#endif
        _installed = true;
        _harmony = harmony;
        var t = typeof(UnityEngine.Input);
        int ok = 0;
        foreach (var (name, post) in new[] { ("GetButton", nameof(ButtonPost)), ("GetButtonDown", nameof(DownPost)), ("GetButtonUp", nameof(UpPost)), ("GetAxis", nameof(AxisPost)), ("GetAxisRaw", nameof(AxisPost)) })
        {
            try
            {
                var m = t.GetMethod(name, new[] { typeof(string) });
                if (m == null) { ModLog.Line("TEST-INPUT", $"brak metody Input.{name}(string)"); continue; }
                harmony.Patch(m, postfix: new HarmonyMethod(typeof(TestInput).GetMethod(post, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
                ok++;
            }
            catch (Exception ex) { ModLog.Line("TEST-INPUT", $"łatka na Input.{name} NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        }
        ModLog.Line("TEST-INPUT", $"łatki odczytu osi wejścia: {ok} z 5 (działają tylko w trakcie gry na telewizorze)");

        int okKeys = 0;
        foreach (var (name, pre) in new[] { ("GetKeyString", nameof(KeyPre)), ("GetKeyDownString", nameof(KeyDownPre)), ("GetKeyUpString", nameof(KeyUpPre)) })
        {
            try
            {
                var m = AccessTools.Method(t, name, new[] { typeof(string) });
                if (m == null) { ModLog.Line("TEST-INPUT", $"brak metody Input.{name}(string)"); continue; }
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(TestInput).GetMethod(pre, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
                okKeys++;
            }
            catch (Exception ex) { ModLog.Line("TEST-INPUT", $"łatka na Input.{name} NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        }
        ModLog.Line("TEST-INPUT", $"łatki klawiszy po nazwie: {okKeys} z 3");

        _blockReal = Settings.DevWalkRun.Value;
        if (_blockReal) ModLog.Line("TEST-INPUT", "prawdziwa klawiatura odcięta od ruchu, użycia i Escape gry (wiersze TEST-REAL-CUT); klawisze moda działają jak zawsze");
    }

    private static bool _blockReal;
    private static int _realCut;
    private static float _realCutLogAt = float.NegativeInfinity;

    private static readonly HashSet<string> BlockNames = new(StringComparer.Ordinal) { "Horizontal", "Vertical", "Interactive", "Shift", "MouseClick", "Cancel", "Submit", "Left", "Right", "Up", "Down", "Jump" };

    public static int RealCut => _realCut;

    private static bool Blocks(string name)
    {
        if (!_blockReal || name == null || !BlockNames.Contains(name)) return false;
#if FULL
        if (MiSideAccess.Input.GameAxisBridge.InStep) return false;
#endif
        return true;
    }

    private static void NoteCut(string name)
    {
        _realCut++;
        float now = Time.realtimeSinceStartup;
        if (now - _realCutLogAt < 1f) return;
        _realCutLogAt = now;
        ModLog.Line("TEST-REAL-CUT", $"prawdziwe wejście „{name}” odcięte od gry (razem {_realCut})");
    }

    private static readonly Dictionary<string, Button> NamedKeys = new(StringComparer.OrdinalIgnoreCase);

    public static void KeyHold(string key, bool held, long cause, double causeAge)
    {
        if (string.IsNullOrEmpty(key)) return;
        if (!NamedKeys.TryGetValue(key, out var b)) { b = new Button(); NamedKeys[key] = b; }
        if (b.Held == held) return;
        b.Held = held;
        if (held) { b.From = Frame + 1; b.Until = int.MaxValue; }
        else b.Until = Frame;
        Sim($"klawisz {key} {(held ? "wciśnięty" : "puszczony")}", cause, causeAge);
    }

    private static bool KeyPre(string __0, ref bool __result)
    {
        if (!Active || __0 == null || !NamedKeys.TryGetValue(__0, out var b)) return true;
        if (Frame >= b.From && Frame <= b.Until) { __result = true; return false; }
        return true;
    }

    private static bool KeyDownPre(string __0, ref bool __result)
    {
        if (!Active || __0 == null || !NamedKeys.TryGetValue(__0, out var b)) return true;
        if (Frame == b.From) { __result = true; return false; }
        return true;
    }

    private static bool KeyUpPre(string __0, ref bool __result)
    {
        if (!Active || __0 == null || !NamedKeys.TryGetValue(__0, out var b)) return true;
        if (b.Until != int.MaxValue && Frame == b.Until + 1) { __result = true; return false; }
        return true;
    }

    public static void SelfCheck()
    {
        if (!_installed || _checked) return;
        _checked = true;
        bool was = Active;
        try
        {
            Active = true;
            var b = Btn("Left");
            b.From = Frame; b.Until = Frame; b.Held = true;
            Axes["Horizontal"] = -1f;
            bool held = UnityEngine.Input.GetButton("Left");
            bool down = UnityEngine.Input.GetButtonDown("Left");
            float axis = UnityEngine.Input.GetAxis("Horizontal");
            _selfOk = held && down && axis < -0.5f;
            ModLog.Line("TEST-INPUT", $"samosprawdzenie: GetButton {held}, GetButtonDown {down}, GetAxis {axis.ToString("F1", CultureInfo.InvariantCulture)}: {(_selfOk ? "łatka działa" : "łatka NIE działa, włączam drogę zapasową przez klatkę gier")}");
        }
        catch (Exception ex)
        {
            _selfOk = false;
            ModLog.Line("TEST-INPUT", $"samosprawdzenie: wyjątek {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}; włączam drogę zapasową przez klatkę gier");
        }
        finally
        {
            Buttons.Clear();
            Axes.Clear();
            Active = was;
        }
        if (!_selfOk) EnableFallback("samosprawdzenie");
    }

    public static void EnableFallback(string why)
    {
        if (_fallback || _harmony == null) return;
        _fallback = true;
        try
        {
            _harmony.Patch(typeof(Il2Cpp.Location4Fight).GetMethod(nameof(Il2Cpp.Location4Fight.Update)),
                postfix: new HarmonyMethod(typeof(TestInput).GetMethod(nameof(FightPost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            _harmony.Patch(typeof(Il2Cpp.MT_GameCnowballs).GetMethod(nameof(Il2Cpp.MT_GameCnowballs.FixedUpdate)),
                postfix: new HarmonyMethod(typeof(TestInput).GetMethod(nameof(PenguinPost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            ModLog.Line("TEST-INPUT", $"droga zapasowa włączona ({why}): postfiksy na klatce gier na telewizorze");
        }
        catch (Exception ex) { ModLog.Line("TEST-INPUT", $"droga zapasowa NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static Button Btn(string name)
    {
        if (!Buttons.TryGetValue(name, out var b)) { b = new Button(); Buttons[name] = b; }
        return b;
    }

    private static void Sim(string what, long cause, double causeAge)
    {
        SimCount++;
        ModLog.Line("TEST-SIM", $"wejście: {what}; przyczyna: wiersz {cause}, {causeAge.ToString("F2", CultureInfo.InvariantCulture)} s po nim");
    }

    public static void Hold(string name, bool held, long cause, double causeAge)
    {
        if (!Names.Contains(name)) return;
        var b = Btn(name);
        if (b.Held == held) return;
        b.Held = held;
        if (held) { b.From = Frame + 1; b.Until = int.MaxValue; }
        else b.Until = Frame;
        Sim($"{name} {(held ? "wciśnięte" : "puszczone")}", cause, causeAge);
    }

    public static void Tap(string name, long cause, double causeAge)
    {
        if (!Names.Contains(name)) return;
        var b = Btn(name);
        b.Held = false;
        b.From = Frame + 1;
        b.Until = Frame + 1;
        Sim($"{name} naciśnięte raz", cause, causeAge);
    }

    public static void Axis(string name, float value, long cause, double causeAge)
    {
        if (!Names.Contains(name)) return;
        Axes.TryGetValue(name, out float old);
        if (Mathf.Approximately(old, value)) return;
        Axes[name] = value;
        Sim($"{name} {value.ToString("+0;-0;0", CultureInfo.InvariantCulture)}", cause, causeAge);
    }

    public static void ReleaseAll(long cause, double causeAge)
    {
        foreach (var kv in Buttons) if (kv.Value.Held) Hold(kv.Key, false, cause, causeAge);
        foreach (var k in Axes.Keys.ToList()) Axis(k, 0f, cause, causeAge);
    }

    internal static bool HeldNow(string name) => Buttons.TryGetValue(name, out var b) && Frame >= b.From && Frame <= b.Until;
    private static bool DownNow(string name) => Buttons.TryGetValue(name, out var b) && Frame == b.From;
    private static bool UpNow(string name) => Buttons.TryGetValue(name, out var b) && b.Until != int.MaxValue && Frame == b.Until + 1;
    internal static float AxisNow(string name) => Axes.TryGetValue(name, out float v) ? v : 0f;

    private static void ButtonPost(string __0, ref bool __result)
    {
        if (__0 == null) return;
        bool test = Active && HeldNow(__0);
        if (Blocks(__0)) { if (__result && !test) NoteCut(__0); __result = test; return; }
        if (!Active || __result) return;
        if (test) __result = true;
    }

    private static void DownPost(string __0, ref bool __result)
    {
        if (__0 == null) return;
        bool test = Active && DownNow(__0);
        if (Blocks(__0)) { if (__result && !test) NoteCut(__0); __result = test; return; }
        if (!Active || __result) return;
        if (test) __result = true;
    }

    private static void UpPost(string __0, ref bool __result)
    {
        if (__0 == null) return;
        bool test = Active && UpNow(__0);
        if (Blocks(__0)) { __result = test; return; }
        if (!Active || __result) return;
        if (test) __result = true;
    }

    private static void AxisPost(string __0, ref float __result)
    {
        if (__0 == null) return;
        if (Blocks(__0))
        {
            float tv = Active ? AxisNow(__0) : 0f;
            if (Mathf.Abs(__result) > 0.01f && tv == 0f) NoteCut(__0);
            __result = tv;
            return;
        }
        if (!Active) return;
        float v = AxisNow(__0);
        if (v != 0f && Mathf.Abs(__result) < 0.01f) __result = v;
    }

    private static void FightPost(Il2Cpp.Location4Fight __instance)
    {
        if (!Active || !_fallback) return;
        try
        {
            if (!__instance.play) return;
            var p = __instance.playerMain;
            int dir = (HeldNow("Right") ? 1 : 0) - (HeldNow("Left") ? 1 : 0);
            if (dir != 0) p.Move(dir);
            if (DownNow("Down")) p.Sit(true);
            if (UpNow("Down")) p.Sit(false);
            if (DownNow("Up")) p.Jump();
            if (DownNow("Interactive")) p.Kick();
        }
        catch { }
    }

    private static void PenguinPost(Il2Cpp.MT_GameCnowballs __instance)
    {
        if (!Active || !_fallback) return;
        try
        {
            if (!__instance.play) return;
            float h = AxisNow("Horizontal"), v = AxisNow("Vertical");
            if (h == 0f && v == 0f) return;
            var rb = __instance.playerRb;
            float k = 8f * Time.fixedDeltaTime;
            rb.velocity = rb.velocity + new Vector3(h * k, 0f, v * k);
        }
        catch { }
    }
}
