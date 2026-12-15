using System;

namespace MiSideAccess.Walk;

internal static class CharacterNearCore
{
    public const float MaxDist = 0.9f;

    public static bool Blocks(float px, float pz, float yawDeg, float cx, float cz)
    {
        float dx = cx - px, dz = cz - pz;
        float d = (float)Math.Sqrt(dx * dx + dz * dz);
        if (d > MaxDist) return false;
        if (d < 0.05f) return true;
        double r = yawDeg * Math.PI / 180.0;
        float fx = (float)Math.Sin(r), fz = (float)Math.Cos(r);
        return (dx * fx + dz * fz) / d >= 0f;
    }
}