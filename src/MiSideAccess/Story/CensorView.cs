#if FULL
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Story;

public static class CensorView
{
    public static bool Flag
    {
        get { try { return Il2Cpp.GlobalGame.censor; } catch { return false; } }
    }

    public static GameObject CoverOf(GameObject thing)
    {
        if (thing == null) return null;
        try
        {
            var t = Find(thing.transform);
            return t != null ? t.gameObject : null;
        }
        catch { return null; }
    }

    private static Transform Find(Transform root)
    {
        if (root == null) return null;
        for (int i = 0; i < root.childCount; i++)
        {
            var c = root.GetChild(i);
            if (c.name == "Pixelixation") return c;
            var d = Find(c);
            if (d != null) return d;
        }
        return null;
    }

    public static bool Covered(GameObject thing)
    {
        var c = CoverOf(thing);
        try { return c != null && c.activeInHierarchy && WorldRefs.Alive(c); } catch { return false; }
    }

    public static string Describe(GameObject thing)
    {
        if (thing == null) return "brak rzeczy";
        var c = CoverOf(thing);
        if (c == null) return "brak zasłony";
        try { return c.activeInHierarchy ? "zakryta" : "odkryta"; } catch { return "?"; }
    }
}
#endif
