using MiSideAccess.Game;

namespace MiSideAccess.Scenes;

public static class SceneProfiles
{
    private static readonly Dictionary<int, ISceneProfile> ByIndex = new()
    {
#if FULL
        [SceneKind.FirstLocationIndex] = new RealRoom.RoomProfile(),
#endif
        [SceneKind.SecondLocationIndex] = new Location2.Location2Profile(),
        [SceneKind.ThirdLocationIndex] = new Location3.Location3Profile(),
        [SceneKind.FourthLocationIndex] = new Location4.Location4Profile(),
#if FULL
        [SceneKind.FifthLocationIndex] = new Location5.Location5Profile(),
        [SceneKind.SixthLocationIndex] = new Location6.Location6Profile(),
        [SceneKind.SeventhLocationIndex] = new Location7.Location7Profile(),
        [SceneKind.EighthLocationIndex] = new Location8.Location8Profile(),
        [SceneKind.NinthLocationIndex] = new Location9.Location9Profile(),
        [SceneKind.TenthLocationIndex] = new Location10.Location10Profile(),
        [SceneKind.EleventhLocationIndex] = new Location11.Location11Profile(),
        [SceneKind.TwelfthLocationIndex] = new Location17.Location17Profile(),
        [SceneKind.ThirteenthLocationIndex] = new Location18.Location18Profile(),
        [SceneKind.FourteenthLocationIndex] = new Location19.Location19Profile(),
        [SceneKind.FifteenthLocationIndex] = new Location20.Location20Profile(),
        [SceneKind.SixteenthLocationIndex] = new Location12.Location12Profile(),
        [SceneKind.SeventeenthLocationIndex] = new Location13.Location13Profile(),
        [SceneKind.EighteenthLocationIndex] = new Location14.Location14Profile(),
        [SceneKind.NineteenthLocationIndex] = new Location15.Location15Profile(),
        [SceneKind.TwentiethLocationIndex] = new Location16.Location16Profile(),
#endif
    };

    public static ISceneProfile Current
    {
        get
        {
            if (!SceneKind.IsCovered) return null;
            return ByIndex.TryGetValue(SceneKind.BuildIndex, out var p) ? p : null;
        }
    }

    public static bool CurrentHasWalking
    {
        get
        {
            var p = Current;
            return p != null && p.HasWalking;
        }
    }

    public static string UntranslatedAny(string text)
    {
#if !DEMO
        return null;
#else
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { var cur = Current?.Untranslated(text); if (!string.IsNullOrEmpty(cur)) return cur; } catch { }
        foreach (var p in ByIndex.Values)
        {
            try { var s = p.Untranslated(text); if (!string.IsNullOrEmpty(s)) return s; } catch { }
        }
        return null;
#endif
    }

    public static void ResetAll()
    {
        foreach (var p in ByIndex.Values)
        {
            try { p.Reset(); } catch { }
        }
    }

    public static ISceneProfile For(int buildIndex) => ByIndex.TryGetValue(buildIndex, out var p) ? p : null;
}
