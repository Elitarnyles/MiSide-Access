#if FULL
namespace MiSideAccess.Scenes.Location17;

internal sealed class KettleAim
{
    public const float AxisToMeters = 0.003f;

    public const float MaxAxis = 3.333f;

    public const float Gain = 0.35f;

    public const float Dead = 0.005f;

    public const float SearchAfter = 0.5f;

    private float _stuck;
    private int _k;

    public float OffX { get; private set; }
    public float OffZ { get; private set; }

    public int Searches => _k;

    public void Reset()
    {
        _stuck = 0f;
        _k = 0;
        OffX = OffZ = 0f;
    }

    public (float X, float Y) Step(float sx, float sz, float fx, float fz, bool go, float dt)
    {
        float ex = sx + OffX - fx, ez = sz + OffZ - fz;
        float d = (float)Math.Sqrt(ex * ex + ez * ez);
        if (go)
        {
            _stuck = 0f;
            if (d < 0.012f) return (0f, 0f);
            return (Clamp(ex * Gain * 0.5f / AxisToMeters, -MaxAxis, MaxAxis), Clamp(ez * Gain * 0.5f / AxisToMeters, -MaxAxis, MaxAxis));
        }
        if (d < Dead)
        {
            _stuck += dt;
            if (_stuck >= SearchAfter)
            {
                _stuck = 0f;
                _k++;
                double a = _k * 2.39996323;
                float r = Math.Min(0.05f, 0.012f * (float)Math.Sqrt(_k));
                OffX = r * (float)Math.Cos(a);
                OffZ = r * (float)Math.Sin(a);
            }
            return (0f, 0f);
        }
        _stuck = 0f;
        float ax = Clamp(ex * Gain / AxisToMeters, -MaxAxis, MaxAxis);
        float ay = Clamp(ez * Gain / AxisToMeters, -MaxAxis, MaxAxis);
        return (ax, ay);
    }

    private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
}
#endif
