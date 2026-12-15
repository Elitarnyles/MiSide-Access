#if FULL
namespace MiSideAccess.Scenes.Location18;

internal static class Location18Board
{
    public static readonly int[][] Lines =
    {
        new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6, 7, 8 },
        new[] { 0, 3, 6 }, new[] { 1, 4, 7 }, new[] { 2, 5, 8 },
        new[] { 0, 4, 8 }, new[] { 2, 4, 6 },
    };

    public static int Row(int i) => i / 3 + 1;
    public static int Col(int i) => i % 3 + 1;

    public static int Completes(int[] c, int who)
    {
        foreach (var l in Lines)
        {
            int mine = 0, empty = -1, n = 0;
            foreach (int i in l)
            {
                if (c[i] == who) mine++;
                else if (c[i] == 0) { empty = i; n++; }
            }
            if (mine == 2 && n == 1) return empty;
        }
        return -1;
    }

    public static int Choose(int[] c)
    {
        int w = Completes(c, 2);
        if (w >= 0) return w;
        int b = Completes(c, 1);
        if (b >= 0) return b;
        if (c[4] == 0) return 4;
        foreach (int i in new[] { 0, 2, 6, 8 }) if (c[i] == 0) return i;
        for (int i = 0; i < 9; i++) if (c[i] == 0) return i;
        return -1;
    }

    public static bool GameEnds(int[] c, int moved, int step)
    {
        if (step >= 8) return true;
        int other = moved == 2 ? 1 : 2;
        return Completes(c, other) >= 0;
    }
}
#endif
