#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Threshold;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Gameplay;

internal static class RangeHold
{
    public static bool Enabled
    {
        get { try { return Settings.RangeEndHold.Value; } catch { return true; } }
    }

    public static bool Active { get; private set; }

    private static int _scene = -1;
    private static float _askAt = -10f, _onAt = -1f, _askEnd = -10f, _arrowSaidAt = -10f;
    private static bool _patched, _menuDone, _beyondSaid, _reassertLogged;
    private static int _menuScene = -1;

    private static float Now => Time.realtimeSinceStartup;

    private static ThresholdProfile Profile(int buildIndex) => SceneProfiles.For(buildIndex) as ThresholdProfile;

    private static void EnsurePatch()
    {
        if (_patched) return;
        var h = HandInputBridge.Harmony;
        if (h == null) return;
        _patched = true;
        try
        {
            h.Patch(typeof(Scene_Load).GetMethod(nameof(Scene_Load.SaveGame)),
                postfix: new HarmonyMethod(typeof(RangeHold).GetMethod(nameof(SavePost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            ModLog.Line("HOLD", "postfiks na zapis gry: zatrzymanie postaci na końcu zasięgu w tej samej klatce");
        }
        catch (Exception ex) { ModLog.Line("HOLD", $"postfiks na zapis gry NIE wszedł: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void SavePost(Scene_Load __instance)
    {
        try
        {
            int b = -1;
            try { b = __instance.gameObject.scene.buildIndex; } catch { }
            if (b != SceneKind.ThresholdIndex) return;
            var thr = Profile(b);
            if (thr == null || !thr.Data.HoldAfterSave) return;
            if (!Enabled) { ModLog.Line("HOLD", $"zapis gry w scenie progu [{b}]: zatrzymanie wyłączone ustawieniem RangeEndHold"); return; }
            Hold(b, "zapis gry");
        }
        catch (Exception ex) { ModLog.Line("HOLD", $"zapis gry: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void Hold(int scene, string why)
    {
        var pm = WorldRefs.PlayerMove;
        if (pm == null) { ModLog.Line("HOLD", $"{why}: brak postaci gracza"); return; }
        try
        {
            pm.dontMove = true;
            pm.moveH = 0;
            pm.moveV = 0;
        }
        catch (Exception ex) { ModLog.Call("PlayerMove.dontMove (koniec zasięgu)", ex); return; }
        try { var rb = WorldRefs.Body; if (rb != null && !rb.isKinematic) rb.velocity = Vector3.zero; } catch { }
        try { Walk.Locomotion.StopIfMarching("koniec zasięgu: mod zatrzymał postać"); } catch { }
        Active = true;
        _scene = scene;
        _onAt = Now;
        _askAt = -10f;
        _reassertLogged = false;
        var f = WorldRefs.Feet;
        ModLog.Line("HOLD-ON", FormattableString.Invariant($"{why}: mod zatrzymał postać w scenie [{scene}]; stopy {f?.x:F2};{f?.z:F2}"));
    }

    private static void Release(string why, bool say)
    {
        if (!Active) return;
        Active = false;
        try { var pm = WorldRefs.PlayerMove; if (pm != null && SceneKind.BuildIndex == _scene) pm.dontMove = false; } catch { }
        var f = WorldRefs.Feet;
        ModLog.Line("HOLD-OFF", FormattableString.Invariant($"{why}; trzymanie trwało {Now - _onAt:F1} s; stopy {f?.x:F2};{f?.z:F2}"));
        if (!say) return;
        string text = Profile(_scene)?.Data.HoldOffText;
        if (!string.IsNullOrEmpty(text)) { Speech.SayVerbatim(text, "walk-nav"); History.Add(text); }
    }

    public static void Tick()
    {
        EnsurePatch();
        int loc = SceneKind.BuildIndex;
        if (Active && (loc != _scene || SceneKind.IsMenu)) Release("zmiana sceny albo menu", say: false);
        if (loc != SceneKind.ThresholdIndex) { _menuDone = false; _menuScene = -1; _beyondSaid = false; return; }

        var thr = Profile(loc);
        if (thr == null) return;

        if (!_menuDone && _menuScene != loc)
        {
            bool menu = SceneKind.Entry == LocationEntry.Menu && !SceneKind.FromPreviousScene;
            if (!menu) { _menuDone = true; _menuScene = loc; }
            else if (GameRefs.Playing && WorldRefs.PlayerMove != null && WorldRefs.PlayerActive)
            {
                _menuDone = true;
                _menuScene = loc;
                if (thr.Data.HoldOnMenuEntry)
                {
                    if (Enabled) Hold(loc, "wejście z menu w scenę progu");
                    else ModLog.Line("HOLD", "wejście z menu w scenę progu: zatrzymanie wyłączone ustawieniem RangeEndHold");
                }
            }
        }

        BeyondWatch(thr);
        if (!Active) return;

        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm != null && !pm.dontMove)
            {
                pm.dontMove = true;
                if (!_reassertLogged) { _reassertLogged = true; ModLog.Line("HOLD-ON", "gra zdjęła blokadę ruchu; mod ją przywraca"); }
            }
        }
        catch { }

        if (!Settings.Enabled.Value) return;
        bool paused = false;
        try { paused = Time.timeScale <= 0f; } catch { }
        if (paused || Screens.ScreenTracker.CurrentId != "gameplay") return;
        if ((Keys.Pressed(KeyCode.UpArrow) || Keys.Pressed(KeyCode.DownArrow) || Keys.Pressed(KeyCode.LeftArrow) || Keys.Pressed(KeyCode.RightArrow)) && Now - _arrowSaidAt > 5f)
        {
            _arrowSaidAt = Now;
            string a = thr.Data.HoldArrowText;
            if (!string.IsNullOrEmpty(a)) { ModLog.Line("HOLD-ARROW", "strzałka w czasie trzymania: zdanie"); Speech.SayVerbatim(a, "walk-nav"); }
        }
        if (!(Keys.Pressed(Keys.ItemRead) && Keys.ShiftHeld)) return;
        bool pending = _askAt > 0f && Now <= _askEnd + 4f;
        if (pending && Now - _askAt < 1.5f) { ModLog.Line("HOLD-ASK", "drugie Shift z Home zaraz po pierwszym: pominięte (najpierw pytanie)"); return; }
        if (!pending)
        {
            _askAt = Now;
            string ask = thr.Data.HoldAskText;
            _askEnd = Now + (string.IsNullOrEmpty(ask) ? 0f : (float)Speech.EstimateSeconds(ask));
            ModLog.Line("HOLD-ASK", FormattableString.Invariant($"Shift z Home: pytanie o puszczenie postaci (drugie naciśnięcie od 1,5 s do {_askEnd - Now + 4f:F1} s)"));
            if (!string.IsNullOrEmpty(ask)) Speech.SayVerbatim(ask, "walk-nav");
            return;
        }
        _askAt = -10f;
        Release("Shift z Home dwa razy", say: true);
    }

    private static void BeyondWatch(ThresholdProfile thr)
    {
        if (_beyondSaid || thr.Data.BeyondZone == null) return;
        GameObject z = null;
        try { z = thr.FindObject(thr.Resolve(thr.Data.BeyondZone)); } catch { }
        if (z == null) return;
        bool used = false;
        try { var te = z.GetComponent<Trigger_Event>(); used = te != null && te.enterTime; } catch { }
        if (!used) return;
        _beyondSaid = true;
        var f = WorldRefs.Feet;
        ModLog.Line("BEYOND-ZONE", FormattableString.Invariant($"strefa za zapisem ruszyła: dalsza część sceny poza zasięgiem; trzymanie {(Active ? "trwało" : "nie trwało")}; stopy {f?.x:F2};{f?.z:F2}"));
        string text = thr.Data.BeyondText;
        if (!string.IsNullOrEmpty(text))
        {
            text = string.Format(text, Core.Version);
            Speech.Say(text, interrupt: true, context: "coverage", allowRepeat: true);
            History.Add(text);
        }
    }

    internal static string TestState => $"trzyma {Active}, scena {_scene}";
}
#endif
