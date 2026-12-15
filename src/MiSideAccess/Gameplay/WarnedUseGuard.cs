#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using UnityEngine;

namespace MiSideAccess.Gameplay;

internal static class WarnedUseGuard
{
    internal const float Window = 2f;

    private static readonly WarnedUseCore Core = new(Window);

    internal static int FirstPresses { get; private set; }
    internal static int Confirms { get; private set; }
    internal static int Expiries { get; private set; }

    internal const string StoveKey = "stove", VentKey = "vent";

    internal static bool ListShown
    {
        get { return ListFields.ListShown; }
    }

    private static bool SettingOn
    {
        get { try { return Settings.ConfirmWarnedUse.Value; } catch { return true; } }
    }

    internal static bool On => SettingOn && ListShown;

    public static void Reset()
    {
        Core.Reset();
        _stove = IntPtr.Zero;
        _vent = IntPtr.Zero;
        _findAt = float.NegativeInfinity;
        Unpatch();
    }

    internal static bool Allow(string key, string name, int listLine, string via)
    {
        string row = ListRow(listLine);
        string again = via == "G" ? Strings.T("guard.again_g") : via == "Enter" ? Strings.T("guard.again_enter") : Strings.T("guard.again_key");
        string text = Strings.T("guard.first", name, row ?? Strings.T("guard.row_unknown"), again);
        float speak = 0f;
        try { speak = (float)Speech.EstimateSeconds(text); } catch { }
        float now = Time.realtimeSinceStartup;
        var v = Core.Decide(key, via, now, On, speak);
        if (v == WarnedUseCore.Verdict.Pass) return true;
        if (v == WarnedUseCore.Verdict.Confirm)
        {
            Confirms++;
            ModLog.Line("GUARD", FormattableString.Invariant($"potwierdzenie: {name} ({via}) {Core.ArmedAge:F1} s po pierwszym naciśnięciu; użycie idzie do gry"));
            return true;
        }
        if (Core.ExpiredKey != null)
        {
            Expiries++;
            ModLog.Line("GUARD", FormattableString.Invariant($"poprzednie pierwsze naciśnięcie ({Core.ExpiredKey}, {Core.ExpiredVia}) {Core.ExpiredAge:F1} s temu przedawnione albo inną drogą, nic nie użyte"));
        }
        FirstPresses++;
        ModLog.Line("GUARD", FormattableString.Invariant($"pierwsze naciśnięcie: {name} ({via}); nic nie użyte, okno do {Core.ArmedUntil - now:F1} s (zdanie około {speak:F1} s i {Window:F0} s); wiersz listy: {row ?? "(brak tekstu z gry)"}"));
        Speech.SayVerbatim(text, "walk-nav");
        return false;
    }

    internal static string ListRow(int line)
    {
        try
        {
            string s = UI.UiText.NormalizeCase(GlobalLanguage.GetString("Location 4", line - 1) ?? string.Empty).Trim().TrimEnd('.', '!', ' ');
            if (s.Length == 0 || UI.UiText.IsMissingTranslation(s) || UI.UiText.IsPrefabPlaceholder(s)) return null;
            return s;
        }
        catch { return null; }
    }

    private static IntPtr _stove, _vent;
    private static float _findAt = float.NegativeInfinity;
    private static bool _oiPatched, _tmcPatched;
    private static System.Reflection.MethodInfo _oiUpdate, _tmcUpdate, _oiPre, _tmcPre;

    internal const string VentPath = "World/Quests/Quest 4 Toilet/Animation Vent";

    internal static IntPtr VentPtr => _vent;

    public static void Tick()
    {
        bool want = On && (SceneKind.IsFirstLocation || SceneKind.IsThirdLocation);
        if (!want)
        {
            if (_stove != IntPtr.Zero || _vent != IntPtr.Zero || _oiPatched || _tmcPatched) { _stove = _vent = IntPtr.Zero; Unpatch(); }
            return;
        }
        float now = Time.realtimeSinceStartup;
        if (now - _findAt < 0.5f) return;
        _findAt = now;
        if (SceneKind.IsThirdLocation)
        {
            IntPtr v = IntPtr.Zero;
            try { var go = GameObject.Find(VentPath); var oi = go != null ? go.GetComponent<ObjectInteractive>() : null; if (oi != null) v = oi.Pointer; } catch { }
            if (v != _vent) { _vent = v; ModLog.Line("GUARD", v == IntPtr.Zero ? "rzecz w łazience zniknęła z gry" : "rzecz w łazience do użycia: ochrona pilnuje klawiszy gry (E, spacja, mysz)"); }
            if (_vent != IntPtr.Zero) EnsureOi();
        }
        else
        {
            IntPtr s = IntPtr.Zero;
            try { var t = Phone.Games.FurnitureSearch.StoveTrigger(); if (t != null && Phone.PhoneActions.TriggerUsable(t)) s = t.Pointer; } catch { }
            if (s != _stove) { _stove = s; ModLog.Line("GUARD", s == IntPtr.Zero ? "mebel w telefonie nie do kliknięcia" : "mebel w telefonie do kliknięcia: ochrona pilnuje lewego przycisku myszy"); }
            if (_stove != IntPtr.Zero) EnsureTmc();
        }
    }

    private static HarmonyLib.Harmony H => HandInputBridge.Harmony;

    private static System.Reflection.MethodInfo M(string name) => typeof(WarnedUseGuard).GetMethod(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);

    private static void EnsureOi()
    {
        if (_oiPatched || H == null) return;
        try
        {
            _oiUpdate ??= typeof(ObjectInteractive).GetMethod(nameof(ObjectInteractive.Update));
            _oiPre ??= M(nameof(OiPrefix));
            H.Patch(_oiUpdate, prefix: new HarmonyMethod(_oiPre));
            _oiPatched = true;
            ModLog.Line("GUARD", "łatka na ObjectInteractive.Update założona");
        }
        catch (Exception ex) { _oiPatched = true; ModLog.Line("GUARD", $"łatka na ObjectInteractive.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void EnsureTmc()
    {
        if (_tmcPatched || H == null) return;
        try
        {
            _tmcUpdate ??= typeof(Trigger_MouseClick).GetMethod(nameof(Trigger_MouseClick.Update));
            _tmcPre ??= M(nameof(TmcPrefix));
            H.Patch(_tmcUpdate, prefix: new HarmonyMethod(_tmcPre));
            _tmcPatched = true;
            ModLog.Line("GUARD", "łatka na Trigger_MouseClick.Update założona");
        }
        catch (Exception ex) { _tmcPatched = true; ModLog.Line("GUARD", $"łatka na Trigger_MouseClick.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Unpatch()
    {
        if (H == null) return;
        try { if (_oiPatched && _oiUpdate != null && _oiPre != null) { H.Unpatch(_oiUpdate, _oiPre); ModLog.Line("GUARD", "łatka na ObjectInteractive.Update zdjęta"); } } catch { }
        try { if (_tmcPatched && _tmcUpdate != null && _tmcPre != null) { H.Unpatch(_tmcUpdate, _tmcPre); ModLog.Line("GUARD", "łatka na Trigger_MouseClick.Update zdjęta"); } } catch { }
        _oiPatched = _tmcPatched = false;
    }

    private static int _oiFrame = -1, _tmcFrame = -1;
    private static bool _oiSkip, _tmcSkip;

    private static bool OiPrefix(ObjectInteractive __instance)
    {
        try
        {
            if (_vent == IntPtr.Zero || __instance == null || __instance.Pointer != _vent) return true;
            int f = Time.frameCount;
            if (_oiFrame == f) return !_oiSkip;
            _oiFrame = f;
            _oiSkip = false;
            if (!(UnityEngine.Input.GetButtonDown("Interactive") || UnityEngine.Input.GetMouseButtonDown(0))) return true;
            var pm = WorldRefs.PlayerMove;
            if (pm == null || !__instance.active) return true;
            var cast = pm.objectCastInteractive;
            var want = __instance.objectInteractive;
            if (cast == null || want == null || cast.Pointer != want.Pointer) return true;
            if (pm.blockInteractive != 0) return true;
            bool anim = false;
            try { anim = pm.animationRun && !__instance.ignoryAnimationHand; } catch { anim = false; }
            if (anim) return true;
            string name = Scenes.Location3.Location3Strings.Get("oi.Bathroom Vents/VentsCap") ?? "Kratka";
            if (Allow(VentKey, name, 4, "klawisz gry")) return true;
            _oiSkip = true;
            return false;
        }
        catch { return true; }
    }

    private static bool TmcPrefix(Trigger_MouseClick __instance)
    {
        try
        {
            if (_stove == IntPtr.Zero || __instance == null || __instance.Pointer != _stove) return true;
            int f = Time.frameCount;
            if (_tmcFrame == f) return !_tmcSkip;
            _tmcFrame = f;
            _tmcSkip = false;
            if (!UnityEngine.Input.GetMouseButtonDown(0)) return true;
            if (!__instance.active) return true;
            bool hit;
            try
            {
                var go = __instance.gameObject;
                GameObject cast = __instance.mouseInterface ? __instance.scrgc?.objectCast : __instance.scrpm?.objectCast;
                hit = cast != null && go != null && cast.Pointer == go.Pointer;
            }
            catch { hit = __instance.mouse; }
            if (!hit) return true;
            if (Allow(StoveKey, StoveName, 6, "klawisz gry")) return true;
            _tmcSkip = true;
            return false;
        }
        catch { return true; }
    }

    internal static string StoveName => Scenes.RealRoom.RoomStrings.Get("ff.KitchenTumb 1") ?? "Mebel";
}
#endif
