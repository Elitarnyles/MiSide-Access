using MiSideAccess.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiSideAccess.Game;

public enum LocationEntry
{
    None,
    Chain,
    Menu,
}

public static class SceneKind
{
    public const int LogoIndex = 0;
    public const int LoadingIndex = 1;
    public const int MenuIndex = 2;
    public const int FirstGameplayIndex = 3;

    public const int FirstLocationIndex = 3;

    public const int PhoneSceneIndex = FirstLocationIndex;

    public const int SecondLocationIndex = 4;

    public const int ThirdLocationIndex = 5;

    public const int FourthLocationIndex = 6;

    public const int FifthLocationIndex = 7;

    public const int SixthLocationIndex = 8;

    public const int SeventhLocationIndex = 9;

    public const int EighthLocationIndex = 10;

#if FULL
    public const int NinthLocationIndex = 11;

    public const int TenthLocationIndex = 12;

    public const int EleventhLocationIndex = 13;

    public const int ArcadeSceneIndex = 23;

    public const int TwelfthLocationIndex = 19;

    public const int ThirteenthLocationIndex = 20;

    public const int FourteenthLocationIndex = 21;

    public const int FifteenthLocationIndex = 22;

    public const int SixteenthLocationIndex = 14;

    public const int SeventeenthLocationIndex = 15;

    public const int EighteenthLocationIndex = 16;

    public const int NineteenthLocationIndex = 17;

    public const int TwentiethLocationIndex = 18;

    public static readonly int[] CoveredOrder = { 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 19, 20, 21, 22, 14, 15, 16, 17, 18 };

    public const int ThresholdIndex = -1;

    public static readonly int[] GameOrder = { 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 19, 20, 21, 22, 14, 15, 16, 17, 18 };

    public static int NextBeyondIndex
    {
        get
        {
            int last = -1;
            for (int i = 0; i < GameOrder.Length; i++) if (IsCoveredIndex(GameOrder[i])) last = i;
            return last + 1 < GameOrder.Length ? GameOrder[last + 1] : -1;
        }
    }

    public static bool IsCoveredIndex(int buildIndex) => Array.IndexOf(CoveredOrder, buildIndex) >= 0;

    public static bool IsBeyondIndex(int buildIndex) => buildIndex >= FirstGameplayIndex && buildIndex != ArcadeSceneIndex && !IsCoveredIndex(buildIndex);
#endif

#if DEMO
    public const int LastCoveredIndex = 6;
#else
    public static int LastCoveredIndex => CoveredOrder.Max();
#endif

    public static int BuildIndex { get; private set; } = -1;

    public static int UnityActiveIndex { get; private set; } = -1;

    private static int _locationHandle;
    private static int _unityActiveHandle;
    private static IntPtr _worldGoPtr;
    private static int _worldSceneHandle, _worldSceneIndex = -1;

    public static float LocationSince { get; private set; } = -1f;

    public static int PreviousIndex { get; private set; } = -1;

    public static LocationEntry Entry { get; private set; } = LocationEntry.None;

    public static int EntryLevel { get; private set; }

    public static bool FromPreviousScene => Entry == LocationEntry.Menu && PreviousIndex >= FirstGameplayIndex && PreviousIndex != BuildIndex;

    public static bool IsLogo => BuildIndex == LogoIndex;
    public static bool IsLoading => BuildIndex == LoadingIndex;
    public static bool IsMenu => BuildIndex == MenuIndex;
    public static bool IsGameplay => BuildIndex >= FirstGameplayIndex;

    public static bool BeyondCoverage { get; private set; }

    private static bool _beyondMid;

    public static bool BeyondMid => BeyondCoverage && _beyondMid;

    public static float BeyondSince { get; private set; } = -1f;

    public static int BeyondIndex { get; private set; } = -1;

#if FULL
    public static bool IsCovered => IsCoveredIndex(BuildIndex) && !BeyondCoverage;
#else
    public static bool IsCovered => BuildIndex >= FirstLocationIndex && BuildIndex <= LastCoveredIndex && !BeyondCoverage;
#endif

#if FULL
    public static bool LocationBeyond => IsBeyondIndex(BuildIndex);
#else
    public static bool LocationBeyond => BuildIndex > LastCoveredIndex;
#endif

    public static bool IsFirstLocation => BuildIndex == FirstLocationIndex && IsCovered;
    public static bool IsPhoneScene => IsFirstLocation;
    public static bool IsSecondLocation => BuildIndex == SecondLocationIndex && IsCovered;
    public static bool IsThirdLocation => BuildIndex == ThirdLocationIndex && IsCovered;
    public static bool IsFourthLocation => BuildIndex == FourthLocationIndex && IsCovered;
    public static bool IsFifthLocation => BuildIndex == FifthLocationIndex && IsCovered;
    public static bool IsSixthLocation => BuildIndex == SixthLocationIndex && IsCovered;
    public static bool IsSeventhLocation => BuildIndex == SeventhLocationIndex && IsCovered;
    public static bool IsEighthLocation => BuildIndex == EighthLocationIndex && IsCovered;
#if FULL
    public static bool IsNinthLocation => BuildIndex == NinthLocationIndex && IsCovered;
    public static bool IsTenthLocation => BuildIndex == TenthLocationIndex && IsCovered;
    public static bool IsEleventhLocation => BuildIndex == EleventhLocationIndex && IsCovered;
    public static bool IsTwelfthLocation => BuildIndex == TwelfthLocationIndex && IsCovered;
    public static bool IsThirteenthLocation => BuildIndex == ThirteenthLocationIndex && IsCovered;
    public static bool IsFourteenthLocation => BuildIndex == FourteenthLocationIndex && IsCovered;
    public static bool IsFifteenthLocation => BuildIndex == FifteenthLocationIndex && IsCovered;
    public static bool IsSixteenthLocation => BuildIndex == SixteenthLocationIndex && IsCovered;
    public static bool IsSeventeenthLocation => BuildIndex == SeventeenthLocationIndex && IsCovered;
    public static bool IsEighteenthLocation => BuildIndex == EighteenthLocationIndex && IsCovered;
    public static bool IsNineteenthLocation => BuildIndex == NineteenthLocationIndex && IsCovered;
    public static bool IsTwentiethLocation => BuildIndex == TwentiethLocationIndex && IsCovered;
#endif

    public static void OnScene(int buildIndex) => Refresh();

    public static void OnSceneInitialized(int buildIndex)
    {
#if FULL
        if (buildIndex == ArcadeSceneIndex)
        {
            ModLog.Line("SCENE", $"[{buildIndex}] scena minigry automatu, wczytana dodatkowo: lokacja i zasięg bez zmian");
            Refresh();
            return;
        }
        if (IsBeyondIndex(buildIndex))
        {
            if (!BeyondCoverage) ModLog.Line("SCENE", $"[{buildIndex}] za zasięgiem wersji {Core.Version}: profile scen wyłączone");
            BeyondCoverage = true;
            BeyondIndex = buildIndex;
            try { BeyondSince = UnityEngine.Time.realtimeSinceStartup; } catch { BeyondSince = 0f; }
            Refresh();
            return;
        }
        if (buildIndex > MenuIndex && BeyondCoverage && _beyondMid && BeyondIndex == buildIndex) { Refresh(); return; }
        if (buildIndex <= MenuIndex || (IsCoveredIndex(buildIndex) && OnlyGameplayScene(buildIndex)))
        {
            if (BeyondCoverage) ModLog.Line("SCENE", $"[{buildIndex}] zasięg wersji znów obejmuje bieżącą scenę");
            BeyondCoverage = false;
            _beyondMid = false;
            BeyondIndex = -1;
            BeyondSince = -1f;
        }
#endif
        Refresh();
    }

    public static void MarkBeyond(int buildIndex, string why)
    {
        if (BeyondCoverage) return;
        BeyondCoverage = true;
        _beyondMid = true;
        BeyondIndex = buildIndex;
        try { BeyondSince = Time.realtimeSinceStartup; } catch { BeyondSince = 0f; }
        ModLog.Line("SCENE", $"[{buildIndex}] koniec zasięgu wersji {Core.Version} w środku sceny ({why}): profile scen wyłączone");
    }

    public static void OnSceneUnloaded(int buildIndex)
    {
        if (_worldSceneIndex == buildIndex) { _worldGoPtr = IntPtr.Zero; _worldSceneHandle = 0; _worldSceneIndex = -1; }
        Refresh();
    }

    private static bool OnlyGameplayScene(int buildIndex)
    {
        try
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                if (s.buildIndex >= FirstGameplayIndex && s.buildIndex != buildIndex) return false;
            }
        }
        catch { }
        return true;
    }

    public static int LoadedGameplayScenes
    {
        get
        {
            int n = 0;
            try
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var s = SceneManager.GetSceneAt(i);
                    if (s.isLoaded && s.buildIndex >= FirstGameplayIndex) n++;
                }
            }
            catch { }
            return n;
        }
    }

    public static void Tick() => Refresh();

    private static bool TryWorldScene(out int index, out int handle)
    {
        index = -1; handle = 0;
        GameObject go = null;
        try { go = Il2Cpp.GlobalTag.world; } catch { }
        IntPtr ptr = IntPtr.Zero;
        try { if (go != null && !go.WasCollected) ptr = go.Pointer; } catch { ptr = IntPtr.Zero; }
        if (ptr == IntPtr.Zero) { _worldGoPtr = IntPtr.Zero; return false; }
        if (ptr != _worldGoPtr)
        {
            _worldGoPtr = ptr;
            _worldSceneHandle = 0;
            _worldSceneIndex = -1;
            try
            {
                var s = go.scene;
                if (s.isLoaded) { _worldSceneHandle = s.handle; _worldSceneIndex = s.buildIndex; }
            }
            catch { }
        }
        if (_worldSceneIndex < FirstGameplayIndex) return false;
        index = _worldSceneIndex;
        handle = _worldSceneHandle;
        return true;
    }

    private static void Refresh()
    {
        int active, activeHandle;
        try
        {
            var s = SceneManager.GetActiveScene();
            active = s.buildIndex;
            activeHandle = s.handle;
        }
        catch { return;  }
        UnityActiveIndex = active;
        _unityActiveHandle = activeHandle;

        int index = active, handle = activeHandle;
        if (active >= FirstGameplayIndex && TryWorldScene(out int wIndex, out int wHandle))
        {
            index = wIndex;
            handle = wHandle;
#if FULL
            if (Defer(wIndex, wHandle)) { index = BuildIndex; handle = _locationHandle; }
#endif
        }

        if (handle != _locationHandle)
        {
            int prev = BuildIndex;
            _locationHandle = handle;
            BuildIndex = index;
            if (index >= FirstGameplayIndex) OnLocationChanged(prev, index, active);
            else { Entry = LocationEntry.None; EntryLevel = 0; }
            return;
        }
        BuildIndex = index;
    }

#if FULL
    private static int _deferFrom = -1, _deferTo = -1;
    private static float _deferSince = -1f;

    public static bool Deferring => _deferTo >= 0;

    private static bool Defer(int wIndex, int wHandle)
    {
        if (wHandle == _locationHandle || _locationHandle == 0 || !LocationDefer.IsPair(BuildIndex, wIndex))
        {
            if (_deferTo >= 0) EndDefer(wIndex, "świat gry wrócił do sceny lokacji albo para się zmieniła");
            return false;
        }
        bool oldLoaded = HandleLoaded(_locationHandle);
        string why = null;
        bool take = oldLoaded && Takeover(wIndex, out why);
        bool keep = LocationDefer.Keep(BuildIndex, wIndex, oldLoaded, take);
        if (keep)
        {
            if (_deferTo != wIndex)
            {
                _deferFrom = BuildIndex;
                _deferTo = wIndex;
                try { _deferSince = Time.realtimeSinceStartup; } catch { _deferSince = 0f; }
                ModLog.Line("LOCATION-DEFER", $"[{BuildIndex}] zostaje lokacją, choć gra aktywowała już [{wIndex}]: przejęcie dopiero przy wejściu gracza do nowej sceny albo po rozładowaniu starej");
            }
            return true;
        }
        if (_deferTo >= 0) EndDefer(wIndex, take ? why : "stara scena rozładowana");
        return false;
    }

    private static void EndDefer(int wIndex, string why)
    {
        float since = 0f;
        try { since = Time.realtimeSinceStartup - _deferSince; } catch { }
        ModLog.Line("LOCATION-DEFER", FormattableString.Invariant($"[{_deferTo}] przejmuje lokację po [{_deferFrom}] ({why}) po {since:F1} s odroczenia"));
        _deferFrom = _deferTo = -1;
        _deferSince = -1f;
    }

    private static bool HandleLoaded(int handle)
    {
        try
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.handle == handle) return s.isLoaded;
            }
        }
        catch { return true; }
        return false;
    }

    private static bool Takeover(int newIndex, out string why)
    {
        why = null;
        try
        {
            var pm = WorldRefs.PlayerMove;
            var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
            if (a != null && a.gameObject.scene.buildIndex == newIndex)
            {
                why = "gra prowadzi gracza animacją z obiektu nowej sceny";
                return true;
            }
        }
        catch { }
        try
        {
            var w = Il2Cpp.GlobalTag.world;
            var t = w != null ? w.transform.Find("Quest/Continue/TriggerEnd") : null;
            var te = t != null ? t.GetComponent<Il2Cpp.Trigger_Event>() : null;
            if (te != null && te.enterTime)
            {
                why = "strefa wejścia nowej sceny zużyta";
                return true;
            }
        }
        catch { }
        return false;
    }
#endif

    private static void OnLocationChanged(int prev, int now, int active)
    {
        PreviousIndex = prev;
        try { LocationSince = Time.realtimeSinceStartup; } catch { LocationSince = 0f; }
        int loaded = LoadedGameplayScenes;
        Entry = loaded > 1 ? LocationEntry.Chain : LocationEntry.Menu;
        EntryLevel = 0;
#if FULL
        if (Entry == LocationEntry.Menu) { try { EntryLevel = Il2Cpp.GlobalGame.levelLoad; } catch { EntryLevel = 0; } }
#endif
        ModLog.Line("LOCATION", $"[{now}] z [{prev}]; aktywna scena Unity [{active}]; wczytanych scen rozgrywki {loaded}; wejście: {(Entry == LocationEntry.Chain ? "łańcuch" : "menu")}{(FromPreviousScene ? " (łańcuch Single: z poprzedniej sceny rozgrywki)" : string.Empty)}{(EntryLevel != 0 ? $", etap {EntryLevel}" : string.Empty)}");
#if FULL
        if (Entry == LocationEntry.Menu && !FromPreviousScene && Scenes.SceneProfiles.For(now) is Scenes.Threshold.ThresholdProfile)
            MarkBeyond(now, "wejście z menu w scenę progu");
        else if (Entry == LocationEntry.Menu && !FromPreviousScene && Scenes.SceneProfiles.For(now) is Scenes.ISceneProfile p && p.BeyondOnMenuEntry(EntryLevel))
            MarkBeyond(now, $"wejście z menu w etap {EntryLevel} za końcem zasięgu");
#endif
    }

    public static int ActiveHandle
    {
        get
        {
            if (_locationHandle != 0) return _locationHandle;
            try { return SceneManager.GetActiveScene().handle; }
            catch { return 0; }
        }
    }

    public static int UnityActiveHandle
    {
        get
        {
            if (_unityActiveHandle != 0) return _unityActiveHandle;
            try { return SceneManager.GetActiveScene().handle; }
            catch { return 0; }
        }
    }

    public static bool InLocation(GameObject go)
    {
        if (go == null) return false;
        try
        {
            var s = go.scene;
            if (s.buildIndex < 0) return true;
            return s.handle == ActiveHandle;
        }
        catch { return false; }
    }
}
