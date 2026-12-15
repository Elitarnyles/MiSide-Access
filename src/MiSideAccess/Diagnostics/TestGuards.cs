using HarmonyLib;
using Il2Cpp;
using Il2CppSteamworks;
using MiSideAccess.Config;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class TestGuards
{
    private static bool _installed;
    private static bool _selfCheckOk;
    private static float _sweepAt = float.NegativeInfinity;

    public static int SteamBlocked { get; private set; }

    public static int SteamBlockedFromGame { get; private set; }

    public static bool SelfCheckOk => _selfCheckOk;

    public static bool Installed => _installed;

    public static void Install(HarmonyLib.Harmony harmony)
    {
        if (_installed || !Settings.AnyDevRun) return;
        _installed = true;
        int ok = 0, fail = 0;
        var t = typeof(SteamUserStats);
        var block = new HarmonyMethod(typeof(TestGuards).GetMethod(nameof(BlockBool), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic));
        foreach (var m in t.GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
        {
            if (m.ReturnType != typeof(bool)) continue;
            if (m.Name != "SetAchievement" && m.Name != "StoreStats" && m.Name != "IndicateAchievementProgress"
                && m.Name != "ClearAchievement" && m.Name != "SetStat" && m.Name != "ResetAllStats" && m.Name != "UpdateAvgRateStat") continue;
            try
            {
                harmony.Patch(m, prefix: block);
                ok++;
                ModLog.Line("TEST-ACH", $"łatka testowa na SteamUserStats.{m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name))})");
            }
            catch (Exception ex)
            {
                fail++;
                ModLog.Line("TEST-ACH", $"łatka na SteamUserStats.{m.Name} NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}");
            }
        }
#if DEMO
        try
        {
            var ac = typeof(AchievementsController).GetMethod(nameof(AchievementsController.AchievementCompleted));
            harmony.Patch(ac, postfix: new HarmonyMethod(typeof(TestGuards).GetMethod(nameof(AfterAchievement), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)),
                prefix: new HarmonyMethod(typeof(TestGuards).GetMethod(nameof(BeforeAchievement), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            ModLog.Line("TEST-ACH", "obserwacja AchievementsController.AchievementCompleted założona");
        }
        catch (Exception ex) { ModLog.Line("TEST-ACH", $"obserwacja AchievementCompleted NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
#else
        InstallFullLayers(harmony);
#endif
        ModLog.Line("TEST-ACH", $"łatki Steam: {ok} założone, {fail} nieudane");

        int before = SteamBlocked;
        _inSelf = true;
        try { SteamUserStats.StoreStats(); }
        catch (Exception ex) { ModLog.Line("TEST-ACH", $"samosprawdzenie: wyjątek {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        finally { _inSelf = false; }
        _selfCheckOk = SteamBlocked > before;
        ModLog.Line("TEST-ACH", _selfCheckOk
            ? "samosprawdzenie: StoreStats() zatrzymane przez łatkę (TEST-ACH-BLOCK), blokada działa"
            : "samosprawdzenie: łatka NIE zatrzymała StoreStats(); zostają warstwy disableSteam i obserwacji");
    }

    private static bool _inSelf;

    private static bool BlockBool(ref bool __result, System.Reflection.MethodBase __originalMethod)
    {
        SteamBlocked++;
        if (!_inSelf) SteamBlockedFromGame++;
        ModLog.Line("TEST-ACH-BLOCK", $"SteamUserStats.{__originalMethod?.Name}: zatrzymane w trybie testowym{(_inSelf ? " (samosprawdzenie)" : " (wywołanie z gry)")}");
        __result = false;
        return false;
    }

#if DEMO
    private static void BeforeAchievement(AchievementsController __instance, int x)
    {
        try
        {
            if (!__instance.disableSteam)
            {
                __instance.disableSteam = true;
                ModLog.Line("TEST-ACH", $"AchievementCompleted({x}): disableSteam było fałszem, ustawione na prawdę przed wywołaniem");
            }
        }
        catch { }
    }

    private static void AfterAchievement(AchievementsController __instance, int x)
    {
        bool dis = false;
        try { dis = __instance.disableSteam; } catch { }
        ModLog.Line("ACH-EVENT", $"osiągnięcie nr {x}, disableSteam {(dis ? 1 : 0)} (gra sprawdza je przed wywołaniem Steam); wywołań Steam z gry zatrzymanych łatką {SteamBlockedFromGame}, wszystkich zatrzymanych {SteamBlocked} (w tym samosprawdzenie)");
    }

#endif

    public static void OnScene(int buildIndex)
    {
        if (!_installed) return;
#if DEMO
        Sweep("scena [" + buildIndex + "]", force: true);
#else
        FullSceneReport(buildIndex);
#endif
    }

    public static void Tick()
    {
        if (!_installed) return;
#if DEMO
        Sweep("okresowo", force: false);
#endif
    }

#if DEMO

    private static void Sweep(string why, bool force)
    {
        float now = Time.realtimeSinceStartup;
        if (!force && now - _sweepAt < 3f) return;
        _sweepAt = now;
        try
        {
            int n = 0, changed = 0;
            foreach (var ac in Resources.FindObjectsOfTypeAll<AchievementsController>())
            {
                if (ac == null) continue;
                n++;
                if (!ac.disableSteam) { ac.disableSteam = true; changed++; }
            }
            if (force || changed > 0)
                ModLog.Line("TEST-ACH", $"{why}: kontrolerów osiągnięć {n}, disableSteam ustawione na prawdę w {changed} (pozostałe już miały)");
        }
        catch (Exception ex) { ModLog.Line("TEST-ACH", $"{why}: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }
#endif

#if FULL

    public static int AchievementSkipped { get; private set; }

    public static int ClearSkipped { get; private set; }

    public static int ForbiddenStopped { get; private set; }

    public static bool LayerBInstalled { get; private set; }

    public static bool LayerDInstalled { get; private set; }

    public static bool? FunctionalCheckOk { get; private set; }

    public const string SelfCheckAchievement = "MiSideAccess-samosprawdzenie";

    private static bool _inSelfB;

    private static System.Reflection.MethodInfo Own(string name) =>
        typeof(TestGuards).GetMethod(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);

    private static void InstallFullLayers(HarmonyLib.Harmony harmony)
    {
        int b = 0;
        System.Reflection.MethodInfo ac = null, clear = null;
        try
        {
            ac = typeof(AchievementsController).GetMethod(nameof(AchievementsController.AchievementCompleted), new[] { typeof(string) });
            harmony.Patch(ac, prefix: new HarmonyMethod(Own(nameof(SkipAchievement))));
            b++;
            ModLog.Line("TEST-ACH", "warstwa (b): AchievementsController.AchievementCompleted(string) pomijane w trybie testowym");
        }
        catch (Exception ex) { ModLog.Line("TEST-ACH", $"warstwa (b) na AchievementCompleted NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        try
        {
            clear = typeof(AchievementsController).GetMethod(nameof(AchievementsController.ClearAllAchievements), Type.EmptyTypes);
            harmony.Patch(clear, prefix: new HarmonyMethod(Own(nameof(SkipClear))));
            b++;
            ModLog.Line("TEST-ACH", "warstwa (b): AchievementsController.ClearAllAchievements pomijane w trybie testowym");
        }
        catch (Exception ex) { ModLog.Line("TEST-ACH", $"warstwa (b) na ClearAllAchievements NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }

        System.Reflection.MethodBase cc = null;
        try
        {
            cc = typeof(Achievement_cloth).GetMethod(nameof(Achievement_cloth.ClothCompleted), new[] { typeof(string) });
            harmony.Patch(cc, prefix: new HarmonyMethod(Own(nameof(SkipCloth))));
            ModLog.Line("TEST-ACH", "warstwa (b): Achievement_cloth.ClothCompleted(string) pomijane w trybie testowym");
        }
        catch (Exception ex) { ModLog.Line("TEST-ACH", $"warstwa (b) na ClothCompleted NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        ModLog.Line("TEST-ACH", HasPrefix(cc, nameof(SkipCloth))
            ? "warstwa (b): samosprawdzenie: łatka na ClothCompleted widoczna w Harmony.GetPatchInfo"
            : "warstwa (b): samosprawdzenie: łatki na ClothCompleted NIE widać w Harmony.GetPatchInfo");

        LayerBInstalled = b == 2 && HasPrefix(ac, nameof(SkipAchievement)) && HasPrefix(clear, nameof(SkipClear));
        ModLog.Line("TEST-ACH", LayerBInstalled
            ? "warstwa (b): samosprawdzenie strukturalne: obie łatki widoczne w Harmony.GetPatchInfo"
            : "warstwa (b): samosprawdzenie strukturalne NIE przeszło");

        int d = 0;
        var forbidden = new (Type Type, string Name)[]
        {
            (typeof(Il2Cpp.Menu), nameof(Il2Cpp.Menu.ButtonFullClear)),
            (typeof(Il2Cpp.Menu), nameof(Il2Cpp.Menu.ButtonURL)),
            (typeof(InterfaceFastMenu), nameof(InterfaceFastMenu.ExitMainMenu)),
            (typeof(PhotoModeMain), nameof(PhotoModeMain.Screenshot)),
            (typeof(PhotoModeMain), nameof(PhotoModeMain.OpenFolder)),
        };
        foreach (var (type, name) in forbidden)
        {
            try
            {
                var m = type.GetMethod(name);
                harmony.Patch(m, prefix: new HarmonyMethod(Own(nameof(BlockForbidden))));
                if (HasPrefix(m, nameof(BlockForbidden))) d++;
                ModLog.Line("TEST-ACH", $"warstwa (d): {type.Name}.{name} zatrzymywane w trybie testowym");
            }
            catch (Exception ex) { ModLog.Line("TEST-ACH", $"warstwa (d) na {type.Name}.{name} NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        }
        LayerDInstalled = d == forbidden.Length;
    }

    private static bool HasPrefix(System.Reflection.MethodBase m, string ownName)
    {
        if (m == null) return false;
        try
        {
            var info = HarmonyLib.Harmony.GetPatchInfo(m);
            return info != null && info.Prefixes.Any(p => p.PatchMethod != null && p.PatchMethod.DeclaringType == typeof(TestGuards) && p.PatchMethod.Name == ownName);
        }
        catch { return false; }
    }

    private static int EntryNumber(AchievementsController ac, string steamName)
    {
        try
        {
            var data = ac?.dataAchievements;
            if (data == null || steamName == null) return 0;
            for (int i = 0; i < data.Length; i++)
            {
                var v = data[i];
                if (v != null && string.Equals(v.steamAchievement, steamName, StringComparison.Ordinal)) return i + 1;
            }
        }
        catch { }
        return 0;
    }

    internal static int ClothSkipped { get; private set; }

    private static bool SkipCloth()
    {
        ClothSkipped++;
        ModLog.Line("TEST-CLOTH", $"ClothCompleted: zapis stroju pominięty w trybie testowym ({ClothSkipped}. raz)");
        return false;
    }

    private static bool SkipAchievement(AchievementsController __instance, string __0)
    {
        AchievementSkipped++;
        int n = EntryNumber(__instance, __0);
        string what = _inSelfB ? "samosprawdzenie (nazwa spoza danych gry)" : (n > 0 ? $"wpis nr {n} w dataAchievements" : "nazwa spoza danych gry");
        ModLog.Line("ACH-EVENT", $"AchievementCompleted: {what}; pominięte w trybie testowym (warstwa b, {AchievementSkipped}. raz); wywołań Steam z gry zatrzymanych łatką {SteamBlockedFromGame}");
        return false;
    }

    private static bool SkipClear()
    {
        ClearSkipped++;
        ModLog.Line("ACH-EVENT", $"ClearAllAchievements: pominięte w trybie testowym (warstwa b, {ClearSkipped}. raz)");
        return false;
    }

    private static bool BlockForbidden(System.Reflection.MethodBase __originalMethod)
    {
        ForbiddenStopped++;
        ModLog.Line("TEST-FAIL", $"test doszedł do {__originalMethod?.DeclaringType?.Name}.{__originalMethod?.Name}; wywołanie zatrzymane (warstwa d), gra niczego nie skasowała, nie zapisała ani nie otworzyła");
        return false;
    }

    public static void FullFunctionalCheck()
    {
        if (!_installed || FunctionalCheckOk != null) return;
        if (!_selfCheckOk || !LayerBInstalled)
        {
            FunctionalCheckOk = false;
            ModLog.Line("TEST-ACH", "warstwa (b): samosprawdzenie funkcjonalne pominięte, bo (a) albo samosprawdzenie strukturalne nie przeszło");
            return;
        }
        AchievementsController ac = null;
        try
        {
            foreach (var c in Resources.FindObjectsOfTypeAll<AchievementsController>())
                if (c != null && c.dataAchievements != null && c.dataAchievements.Length > 0) { ac = c; break; }
        }
        catch { }
        if (ac == null) { ModLog.Line("TEST-ACH", "warstwa (b): brak żywego AchievementsController, samosprawdzenie funkcjonalne czeka"); return; }

        int before = AchievementSkipped, steamBefore = SteamBlockedFromGame;
        _inSelfB = true;
        try { ac.AchievementCompleted(SelfCheckAchievement); }
        catch (Exception ex) { ModLog.Line("TEST-ACH", $"warstwa (b): samosprawdzenie funkcjonalne, wyjątek {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        finally { _inSelfB = false; }
        FunctionalCheckOk = AchievementSkipped == before + 1 && SteamBlockedFromGame == steamBefore;
        ModLog.Line("TEST-ACH", FunctionalCheckOk == true
            ? "warstwa (b): samosprawdzenie funkcjonalne: AchievementCompleted zatrzymane przed Steam, wywołań Steam z gry bez zmian; blokada działa"
            : $"warstwa (b): samosprawdzenie funkcjonalne NIE przeszło (pominięć {AchievementSkipped - before}, wywołań Steam z gry {SteamBlockedFromGame - steamBefore})");
    }

    private static void FullSceneReport(int buildIndex)
    {
        ModLog.Line("TEST-ACH", $"scena [{buildIndex}]: warstwa (a) {(_selfCheckOk ? "działa" : "NIE działa")}, (b) {(LayerBInstalled ? "założona" : "NIE założona")}, (d) {(LayerDInstalled ? "założona" : "NIE założona")}; pominięte osiągnięcia {AchievementSkipped}, wywołań Steam z gry {SteamBlockedFromGame}");
    }
#endif
}
