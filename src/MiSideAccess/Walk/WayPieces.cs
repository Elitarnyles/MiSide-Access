namespace MiSideAccess.Walk;

public static class WayPieces
{
    public const float Spacing = 4f;
    public const float MinLast = 1.5f;
    public const float Width = 1.0f;
    public const float Rise = 0.6f;
    public const float Overlap = 1.0f;

    public readonly struct P
    {
        public readonly float X, Y, Z;
        public P(float x, float y, float z) { X = x; Y = y; Z = z; }
    }

    public static float Flat(P a, P b)
    {
        float dx = a.X - b.X, dz = a.Z - b.Z;
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    public static bool Needed(IReadOnlyList<P> path, out float chain, out float straight)
    {
        chain = 0f;
        straight = 0f;
        if (path == null || path.Count < 2) return false;
        for (int i = 1; i < path.Count; i++) chain += Flat(path[i - 1], path[i]);
        straight = Flat(path[0], path[^1]);
        float dy = MathF.Abs(path[^1].Y - path[0].Y);
        return chain > 1.5f * straight + 2f || dy > 1.5f;
    }

    public static float[] Along(IReadOnlyList<P> path)
    {
        var a = new float[path.Count];
        for (int i = 1; i < path.Count; i++) a[i] = a[i - 1] + Flat(path[i - 1], path[i]);
        return a;
    }

    public static List<int> Cuts(IReadOnlyList<P> path)
    {
        var res = new List<int>();
        if (path == null || path.Count == 0) return res;
        var along = Along(path);
        float total = along[^1];
        float last = 0f;
        for (int i = 1; i < path.Count - 1; i++)
        {
            if (along[i] - last >= Spacing && total - along[i] >= MinLast)
            {
                res.Add(i);
                last = along[i];
            }
        }
        res.Add(path.Count - 1);
        return res;
    }

    public sealed class Band
    {
        private const float C = 0.25f;
        private readonly Dictionary<long, List<float>> _cells = new();
        public int Points { get; }
        public int Cells => _cells.Count;

        private static long Key(int x, int z) => ((long)x << 32) | (uint)z;

        public Band(IReadOnlyList<P> path, int from, int to, float width = Width, float overlap = Overlap)
        {
            if (path == null || path.Count == 0) return;
            var along = Along(path);
            from = Math.Clamp(from, 0, path.Count - 1);
            to = Math.Clamp(to, from, path.Count - 1);
            int a = from, b = to;
            while (a > 0 && along[from] - along[a - 1] <= overlap) a--;
            while (b < path.Count - 1 && along[b + 1] - along[to] <= overlap) b++;
            float r = width + C * 0.7072f;
            for (int i = a; i <= b; i++)
            {
                var q = path[i];
                int x0 = (int)MathF.Floor((q.X - r) / C), x1 = (int)MathF.Ceiling((q.X + r) / C);
                int z0 = (int)MathF.Floor((q.Z - r) / C), z1 = (int)MathF.Ceiling((q.Z + r) / C);
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                    {
                        float dx = x * C - q.X, dz = z * C - q.Z;
                        if (dx * dx + dz * dz > r * r) continue;
                        long k = Key(x, z);
                        if (!_cells.TryGetValue(k, out var ys)) { ys = new List<float>(2); _cells[k] = ys; }
                        bool known = false;
                        foreach (var y in ys) if (MathF.Abs(y - q.Y) <= 0.15f) { known = true; break; }
                        if (!known) ys.Add(q.Y);
                    }
                Points++;
            }
        }

        public bool Near(float x, float y, float z)
        {
            long k = Key((int)MathF.Round(x / C), (int)MathF.Round(z / C));
            if (!_cells.TryGetValue(k, out var ys)) return false;
            foreach (var h in ys) if (MathF.Abs(h - y) <= Rise) return true;
            return false;
        }
    }
}
