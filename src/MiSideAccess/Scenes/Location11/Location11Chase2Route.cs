#if FULL
namespace MiSideAccess.Scenes.Location11;

internal static class Location11Chase2Route
{
    public static readonly (float X, float Z, float R)[] Points =
    {
        (-11.0f, -92.6f, 0.6f), (-10.0f, -95.7f, 0.6f), (-3.5f, -95.9f, 0.6f), (-3.7f, -99.5f, 0.5f), (-3.0f, -100.6f, 0.6f),
        (-1.5f, -103.0f, 0.6f), (-2.2f, -106.5f, 0.6f), (-3.4f, -108.0f, 0.5f), (-3.4f, -110.8f, 0.6f), (-12.6f, -111.1f, 0.6f),
        (-13.4f, -109.6f, 0.6f), (-16.0f, -110.0f, 0.6f), (-17.2f, -111.1f, 0.6f), (-19.6f, -111.1f, 0.6f), (-20.2f, -112.8f, 0.6f),
        (-25.0f, -112.9f, 0.6f), (-25.0f, -104.0f, 0.6f), (-18.0f, -104.0f, 0.6f), (-17.9f, -106.2f, 0.5f), (-18.0f, -108.2f, 0.5f),
        (-21.7f, -108.5f, 0.35f),
    };

    public const float SafeX = -18.06f, SafeZ = -106.62f, SafeR = 1.5f;

    public const float ExitMinX = -22.5f, ExitMaxX = -21.0f, ExitMinZ = -109.26f, ExitMaxZ = -107.76f;

    public static bool InExit(float x, float z) => x >= ExitMinX && x <= ExitMaxX && z >= ExitMinZ && z <= ExitMaxZ;

    public static readonly (float X, float Z, float HX, float HZ)[] Bridges = { (-3.55f, -98.9f, 0.40f, 0.50f), (-3.55f, -108.25f, 0.40f, 0.55f) };
}
#endif
