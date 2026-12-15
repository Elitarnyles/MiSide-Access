namespace MiSideAccess.Walk;

internal static class ReachRule
{
    public const float RemoteReach = 1.6f;

    public const float WallDepth = 0.6f;

    public static bool RemoteAccept(bool remoteUse, bool gameWay, bool waypoint, bool limitedGuidance, float distance, Func<bool> sight)
    {
        if (!remoteUse || gameWay || waypoint || limitedGuidance) return false;
        if (distance > RemoteReach) return false;
        return sight == null || sight();
    }

    public static bool SightOk(float dist, float hit) => hit >= dist - WallDepth;
}
