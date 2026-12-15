#if FULL
using HarmonyLib;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location11;

internal sealed partial class Location11Profile
{
    private const string PrayerZonePath = "Room 7 (Fog)/Triggers/Trigger PrayerZone";
    private const string PrayerRoomPath = "Room 7 (Fog)/Prayer Room";

    internal static readonly PrayerGuardCore PrayerGuard = new();
    private static bool _prayerPatched;
    private static IntPtr _prayerSeen;
    private static bool _prayerFramePre;

    internal static int PrayerBlocks, PrayerPasses, PrayerIgnored, OpenUrlBlocked;

    internal static string PrayerTestButton;

    private bool _prayerInputWas, _prayerFrameWas, _prayerRoomWas, _prayerBoundsLogged;
    private string _prayerText;
    private int _prayerSel = -1;

    internal Location11_PrayerRoom PrayerRoomComp()
    {
        var go = Bk(PrayerRoomPath);
        try { return go != null ? go.GetComponent<Location11_PrayerRoom>() : null; } catch { return null; }
    }

    private static bool ListOn => Config.Settings.CollectiblesOnList == null || Config.Settings.CollectiblesOnList.Value;

    private void PrayerReset()
    {
        _prayerInputWas = _prayerFrameWas = _prayerRoomWas = _prayerBoundsLogged = false;
        _prayerText = null;
        _prayerSel = -1;
        PrayerGuard.Reset();
    }

    private void PrayerTargets(List<Target> list)
    {
        if (!ListOn) return;
        var zgo = Bk(PrayerZonePath);
        if (zgo == null) return;
        Collider zc = null;
        bool zoneOn = false;
        try { zoneOn = zgo.activeInHierarchy; zc = zgo.GetComponent<Collider>(); } catch { }
        var feet = WorldRefs.FeetOrZero;
        if (!PrayerGuardCore.ZoneVisible(true, BkActive("Room 7 (Fog)"), zoneOn && zc != null, BkActive(PrayerRoomPath), feet.x, feet.y, feet.z)) return;
        Vector3 at;
        try { at = zc.bounds.center; } catch { at = new Vector3(10.2f, 6.4f, -136.5f); }
        if (!_prayerBoundsLogged)
        {
            _prayerBoundsLogged = true;
            try { var b = zc.bounds; ModLog.Line("L11-PRAYER", FormattableString.Invariant($"strefa gry: od {b.min.x:F2};{b.min.y:F2};{b.min.z:F2} do {b.max.x:F2};{b.max.y:F2};{b.max.z:F2}")); } catch { }
        }
        var point = new Vector3(at.x, 4.9f + 0.9f, at.z);
        list.Add(new Target
        {
            Key = "l11:prayer_zone",
            Group = TargetGroup.Things,
            Kind = TargetKind.Zone,
            Name = S("t.prayer_zone"),
            Zone = null,
            Pos = () => point,
            Room = null,
            Describe = () => S("d.prayer_zone"),
            Path = "(miejsce z klawiaturą)",
        });
        SceneBeats.Once("l11.prayer_zone", S("b.prayer_zone"), maxReturns: 1);
    }

    private void PrayerTick()
    {
        EnsurePrayerPatch();
        bool roomOn = BkActive(PrayerRoomPath);
        if (roomOn != _prayerRoomWas)
        {
            _prayerRoomWas = roomOn;
            ModLog.Line("L11-PRAYER", roomOn ? "pokój z klawiaturą zapalony (gracz w strefie)" : "pokój z klawiaturą zgasł (gracz wyszedł ze strefy)");
            Targets.MarkDirty("klawiatura na balkonie");
            if (roomOn && ListOn) SceneBeats.Once("l11.prayer_room", S("b.prayer_room"), maxReturns: 1);
        }
        if (!roomOn) return;
        var r = PrayerRoomComp();
        if (r == null) return;
        bool input = false, frame = false;
        float x = 0f;
        try
        {
            input = r.inputCan;
            frame = r.canChangeDiscord;
            if (input) { var t = r.textInput; if (t != null) _prayerText = t.text; }
            if (frame && r.changeCase != null) x = r.changeCase.anchoredPosition.x;
        }
        catch { }
        if (input && !_prayerInputWas)
        {
            ModLog.Line("L11-PRAYER", "gracz siedzi przy klawiaturze; gra przyjmuje klawisze");
            Say(S("b.prayer_sit"), "l11-prayer");
        }
        _prayerInputWas = input;
        if (frame && !_prayerFrameWas)
        {
            _prayerSel = PrayerGuardCore.WouldOpen(x) ? 1 : 0;
            ModLog.Line("L11-PRAYER", FormattableString.Invariant($"ramka z pytaniem o stronę; wybór x = {x:F0} ({(_prayerSel == 1 ? "otwórz" : "nie otwieraj")})"));
            string typed = string.IsNullOrEmpty(_prayerText) ? string.Empty : F("pr.typed", _prayerText.Trim()) + " ";
            SceneBeats.Important("l11.prayer_frame", typed + S("pr.frame") + " " + S(_prayerSel == 1 ? "pr.sel_open" : "pr.sel_no"), valid: () => PrayerFrameOpen());
        }
        else if (frame)
        {
            int sel = PrayerGuardCore.WouldOpen(x) ? 1 : 0;
            if (sel != _prayerSel)
            {
                _prayerSel = sel;
                ModLog.Line("L11-PRAYER", FormattableString.Invariant($"wybór w ramce: x = {x:F0} ({(sel == 1 ? "otwórz" : "nie otwieraj")})"));
                PrayerGuard.Reset();
                Speech.Say(S(sel == 1 ? "pr.sel_open" : "pr.sel_no"), interrupt: true, context: "l11-prayer", allowRepeat: true);
            }
        }
        if (!frame && _prayerFrameWas) ModLog.Line("L11-PRAYER", "ramka zamknięta");
        _prayerFrameWas = frame;
    }

    private bool PrayerFrameOpen()
    {
        var r = PrayerRoomComp();
        try { return r != null && r.canChangeDiscord; } catch { return false; }
    }

    private static void EnsurePrayerPatch()
    {
        if (_prayerPatched) return;
        var hy = HandInputBridge.Harmony;
        if (hy == null) return;
        _prayerPatched = true;
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        try
        {
            hy.Patch(typeof(Location11_PrayerRoom).GetMethod("Update"), prefix: new HarmonyMethod(typeof(Location11Profile).GetMethod(nameof(PrayerPre), flags)), postfix: new HarmonyMethod(typeof(Location11Profile).GetMethod(nameof(PrayerPost), flags)));
            ModLog.Line("L11-PRAYER", "łatki na Location11_PrayerRoom.Update weszły (ochrona pierwszego E)");
        }
        catch (Exception ex) { ModLog.Line("L11-PRAYER", $"łatka na Location11_PrayerRoom.Update NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        if (TestGuards.Installed)
        {
            try
            {
                hy.Patch(typeof(Application).GetMethod("OpenURL", new[] { typeof(string) }), prefix: new HarmonyMethod(typeof(Location11Profile).GetMethod(nameof(OpenUrlPre), flags)));
                ModLog.Line("L11-PRAYER", "tryb testowy: blokada Application.OpenURL weszła");
            }
            catch (Exception ex) { ModLog.Line("L11-PRAYER", $"tryb testowy: blokada Application.OpenURL NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        }
    }

    internal static bool PrayerPatchOk => _prayerPatched;

    private static bool _prayerEntered;

    private static bool PrayerPre(Location11_PrayerRoom __instance)
    {
        _prayerEntered = false;
        try
        {
            if (__instance == null) return true;
            if (__instance.Pointer != _prayerSeen) { _prayerSeen = __instance.Pointer; PrayerGuard.Reset(); _prayerFramePre = false; }
            bool frameNow = __instance.canChangeDiscord;
            if (!frameNow) { _prayerFramePre = false; return true; }
            if (!_prayerFramePre) { _prayerFramePre = true; PrayerGuard.FrameOpened(Time.realtimeSinceStartup); }
            if (Time.timeScale <= 0f) return true;
            string tb = PrayerTestButton;
            if (tb != null && TestGuards.Installed && ButtonInputBridge.EnsureInput())
            {
                PrayerTestButton = null;
                ButtonInputBridge.Lease("prayer-test", "Right", "Left", "Interactive").Set(Time.frameCount, null, new[] { tb });
                ButtonInputBridge.Enter("prayer-test");
                _prayerEntered = true;
                ModLog.Line("L11-PRAYER", $"test: przycisk {tb} w tej klatce");
            }
            if (!UnityEngine.Input.GetButtonDown("Interactive")) return true;
            float x = __instance.changeCase != null ? __instance.changeCase.anchoredPosition.x : 0f;
            bool open = PrayerGuardCore.WouldOpen(x);
            string guard = S("pr.guard");
            float speak = 0f;
            try { speak = (float)Speech.EstimateSeconds(guard); } catch { }
            var v = PrayerGuard.Decide(open, Time.realtimeSinceStartup, speak);
            if (v == PrayerGuardCore.Verdict.Ignored)
            {
                PrayerIgnored++;
                ModLog.Line("L11-PRAYER", "E przy wyborze strony pominięte (pierwsza sekunda ramki, w trakcie ostrzeżenia albo seria bez przerwy)");
                return false;
            }
            if (v == PrayerGuardCore.Verdict.First)
            {
                PrayerBlocks++;
                ModLog.Line("L11-PRAYER", FormattableString.Invariant($"pierwsze E przy wyborze strony: zatrzymane; okno po zdaniu około {speak:F1} s"));
                Speech.Say(guard, interrupt: true, context: "l11-prayer", allowRepeat: true);
                return false;
            }
            if (!open) { ModLog.Line("L11-PRAYER", "E przy wyborze bez strony: gra zamyka ramkę"); return true; }
            PrayerPasses++;
            if (TestGuards.Installed)
            {
                ModLog.Line("L11-PRAYER", "drugie E w oknie przeszłoby do gry; w trybie testowym zatrzymane");
                return false;
            }
            ModLog.Line("L11-PRAYER", "drugie E w oknie: gra otwiera stronę na prośbę gracza");
            return true;
        }
        catch { return true; }
    }

    private static void PrayerPost()
    {
        if (!_prayerEntered) return;
        _prayerEntered = false;
        ButtonInputBridge.Exit();
    }

    private static bool OpenUrlPre()
    {
        OpenUrlBlocked++;
        ModLog.Line("L11-PRAYER", "tryb testowy: Application.OpenURL zablokowane");
        return false;
    }
}
#endif
