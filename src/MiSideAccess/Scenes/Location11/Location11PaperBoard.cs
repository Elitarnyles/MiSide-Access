#if FULL
namespace MiSideAccess.Scenes.Location11;

internal sealed class PaperBoard
{
    public const float CursorMinX = -6.06f, CursorMaxX = -5.6f, CursorMinZ = -3.64f, CursorMaxZ = -3.32f;

    public const float GameTol = 0.013f;

    public const float FitTol = 0.006f;

    public const float GapRange = 0.03f;

    public const int N = 5;

    public readonly float[] X = new float[N], Z = new float[N];

    public readonly float[] FX = new float[N], FZ = new float[N];

    public readonly bool[] On = new bool[N];

    public readonly float[] W = new float[N], H = new float[N];

    public static float ClampX(float x) => Math.Clamp(x, CursorMinX, CursorMaxX);
    public static float ClampZ(float z) => Math.Clamp(z, CursorMinZ, CursorMaxZ);

    public int OnCount
    {
        get { int n = 0; for (int i = 0; i < N; i++) if (On[i]) n++; return n; }
    }

    public bool Solved()
    {
        for (int i = 0; i < N; i++) if (!On[i]) return false;
        for (int i = 0; i < N; i++)
        {
            float dx = X[0] + FX[i] - X[i], dz = Z[0] + FZ[i] - Z[i];
            if (MathF.Sqrt(dx * dx + dz * dz) > GameTol) return false;
        }
        return true;
    }

    public float MaxError()
    {
        float m = 0f;
        for (int i = 0; i < N; i++)
        {
            if (!On[i]) continue;
            float dx = X[0] + FX[i] - X[i], dz = Z[0] + FZ[i] - Z[i];
            m = Math.Max(m, MathF.Sqrt(dx * dx + dz * dz));
        }
        return m;
    }

    public (float Dx, float Dz) NeedTo(int i, int j) => (X[j] + FX[i] - FX[j] - X[i], Z[j] + FZ[i] - FZ[j] - Z[i]);

    public float PairError(int i, int j)
    {
        var (dx, dz) = NeedTo(i, j);
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    public (int J, float Err, float Dx, float Dz) Best(int i)
    {
        int best = -1;
        float be = float.MaxValue, bx = 0f, bz = 0f;
        for (int j = 0; j < N; j++)
        {
            if (j == i || !On[j]) continue;
            var (dx, dz) = NeedTo(i, j);
            float e = MathF.Sqrt(dx * dx + dz * dz);
            if (e < be) { be = e; best = j; bx = dx; bz = dz; }
        }
        return (best, be, bx, bz);
    }

    public List<(int A, int B)> FitPairs()
    {
        var res = new List<(int, int)>();
        for (int i = 0; i < N; i++)
            for (int j = i + 1; j < N; j++)
                if (On[i] && On[j] && PairError(i, j) <= FitTol) res.Add((i, j));
        return res;
    }

    public (int Anchor, float[] TX, float[] TZ) Plan(float prefX, float prefZ)
    {
        var tx = new float[N];
        var tz = new float[N];
        float minFx = float.MaxValue, maxFx = float.MinValue, minFz = float.MaxValue, maxFz = float.MinValue;
        for (int i = 0; i < N; i++) { minFx = Math.Min(minFx, FX[i]); maxFx = Math.Max(maxFx, FX[i]); minFz = Math.Min(minFz, FZ[i]); maxFz = Math.Max(maxFz, FZ[i]); }
        float ox = Math.Clamp(prefX, CursorMinX - minFx, CursorMaxX - maxFx);
        float oz = Math.Clamp(prefZ, CursorMinZ - minFz, CursorMaxZ - maxFz);
        for (int i = 0; i < N; i++) { tx[i] = ox + FX[i]; tz[i] = oz + FZ[i]; }
        return (0, tx, tz);
    }
}
#endif
