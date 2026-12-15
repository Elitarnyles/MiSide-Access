namespace MiSideAccess.Game;

public static class LocationDefer
{
    public static readonly (int Old, int New)[] Pairs = { (14, 15), (15, 16) };

    public static bool IsPair(int current, int next)
    {
        foreach (var (o, n) in Pairs) if (o == current && n == next) return true;
        return false;
    }

    public static bool Keep(int current, int next, bool oldLoaded, bool takeover) => IsPair(current, next) && oldLoaded && !takeover;
}
