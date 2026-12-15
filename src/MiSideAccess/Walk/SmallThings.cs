using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Scenes;
using MiSideAccess.Story;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class SmallThings
{
    private static readonly HashSet<string> Seen = new(StringComparer.Ordinal);

    public static void Reset() => Seen.Clear();

    public static bool SeenOnce(Target t, float dist, string what)
    {
        if (t == null) return false;
        if (Seen.Contains(t.Key)) return true;
        try
        {
            var go = t.Go;
            if (go == null) return false;
            Vector3 p = t.Col != null ? t.Col.bounds.center : go.transform.position;
            if (WorldTextWatcher.Readable(new WorldText { Position = p, Go = go, ReadDistance = dist }))
            {
                Seen.Add(t.Key);
                ModLog.Line("FURN-SEEN", $"{what}: weszła w kadr, od teraz na liście");
                return true;
            }
        }
        catch { }
        return false;
    }

    public static bool Near(Target t, float dist = 1.6f)
    {
        if (t == null) return false;
        try { return t.FlatDistance(WorldRefs.FeetOrZero) <= dist; } catch { return false; }
    }
}
