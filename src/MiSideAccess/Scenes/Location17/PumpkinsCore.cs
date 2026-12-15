#if FULL
namespace MiSideAccess.Scenes.Location17;

internal static class PumpkinsCore
{
    internal const int Count = 5;
    internal const float HandMin = -0.225f, HandMax = 0.3f;

    internal static readonly float[] Bounds = { -0.15f, 0.01f, 0.16f, 0.25f };

    internal static float Clamp(float x) => x < HandMin ? HandMin : x > HandMax ? HandMax : x;

    internal static int IndexAt(float x, int previous)
    {
        int r = previous;
        if (Bounds[0] >= x) r = 0;
        if (x > Bounds[0] && Bounds[1] >= x) r = 1;
        if (x > Bounds[1] && Bounds[2] >= x) r = 2;
        if (x > Bounds[2] && Bounds[3] >= x) r = 3;
        if (x > Bounds[3]) r = 4;
        return r;
    }

    internal static float CenterOf(int i)
    {
        if (i < 0) i = 0;
        if (i >= Count) i = Count - 1;
        float lo = i == 0 ? HandMin : Bounds[i - 1];
        float hi = i == Count - 1 ? HandMax : Bounds[i];
        return (lo + hi) * 0.5f;
    }

    internal static int[] LeftToRight(float[] right)
    {
        var id = new int[Count];
        for (int i = 0; i < Count; i++) id[i] = i;
        if (right == null || right.Length != Count) return id;
        for (int i = 0; i < Count; i++) if (float.IsNaN(right[i])) return id;
        return id.OrderBy(i => right[i]).ThenBy(i => i).ToArray();
    }

    internal static int PosOf(int[] l2r, int index) => l2r == null ? -1 : Array.IndexOf(l2r, index);

    internal static int Step(int pos, int d, out bool edge)
    {
        edge = false;
        if (pos < 0) return d >= 0 ? 0 : Count - 1;
        int n = pos + d;
        if (n < 0) { edge = true; return 0; }
        if (n >= Count) { edge = true; return Count - 1; }
        return n;
    }

    internal enum Outcome { Lit, Wrong, WrongReset, Win, Unknown }

    internal static Outcome Judge(int before, int after, bool win)
    {
        if (win || after >= Count) return Outcome.Win;
        if (after == before + 1) return Outcome.Lit;
        if (after == 0) return before > 0 ? Outcome.WrongReset : Outcome.Wrong;
        return Outcome.Unknown;
    }

    internal static int Click(IList<int> order, int timeClick, int idx, out bool win)
    {
        win = false;
        if (order == null || timeClick < 0 || timeClick >= order.Count) return timeClick;
        if (idx != order[timeClick]) return 0;
        int t = timeClick + 1;
        if (t == Count) win = true;
        return t;
    }

    internal static int AutoNext(IList<int> order, int timeClick) =>
        order != null && timeClick >= 0 && timeClick < order.Count && timeClick < Count ? order[timeClick] : -1;

    internal static bool[] LitFrom(IList<int> order, int timeClick)
    {
        var lit = new bool[Count];
        if (order == null) return lit;
        for (int k = 0; k < timeClick && k < order.Count; k++)
        {
            int i = order[k];
            if (i >= 0 && i < Count) lit[i] = true;
        }
        return lit;
    }

    internal static List<int> LitNumbers(bool[] lit, int[] l2r)
    {
        var res = new List<int>();
        if (lit == null || l2r == null) return res;
        for (int pos = 0; pos < l2r.Length; pos++)
        {
            int i = l2r[pos];
            if (i >= 0 && i < lit.Length && lit[i]) res.Add(pos + 1);
        }
        return res;
    }

    internal static string JoinNumbers(IList<int> n, string and)
    {
        if (n == null || n.Count == 0) return string.Empty;
        if (n.Count == 1) return n[0].ToString();
        return string.Join(", ", n.Take(n.Count - 1)) + and + n[n.Count - 1];
    }
}
#endif
