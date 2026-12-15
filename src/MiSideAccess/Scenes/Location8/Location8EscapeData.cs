#if FULL
using MiSideAccess.A11y.RealTime;

namespace MiSideAccess.Scenes.Location8;

internal static class Location8EscapeData
{
    internal const float Dx = 10f, Dz = -11.333333f;

    internal static EscapeTrack Track() => new()
    {
        Step = Location8TrackData.Step,
        Cycle = Location8TrackData.Cycle,
        Dx = Dx,
        Dz = Dz,
        X = Location8TrackData.X,
        Z = Location8TrackData.Z,
        Yaw = Location8TrackData.Yaw,
        Box = 3f,
    };

    internal static EscapeLayout Layout() => new()
    {
        Dx = Dx,
        Dz = Dz,
        MinX = -14.2f, MaxX = -0.2f, MinZ = -19.8f, MaxZ = -8.0f,
        DoorX0 = -2.80f, DoorX1 = -1.78f, DoorZ0 = -19.52f, DoorZ1 = -19.41f, DoorReach = 0.85f, DoorMaxZ = -18.4f,
        ArriveX = -12.27f, ArriveZ = -8.7f,
        DoorTime = 2.633f, ClickLatency = 0.35f,
        WindowX0 = -9.91f, WindowX1 = -8.71f, WindowZ0 = -15.46f, WindowZ1 = -15.26f, WindowReach = 0.85f,
        StartX = -12.30f, StartZ = -14.63f,
        RestartX = -12.30f, RestartZ = -9.22f,
        WindowCompanionX = -9.056f, WindowCompanionZ = -14.818f,
        Deadline = 44f, Horizon = 46f,
    };

    internal const int ChaseRoom = 19, WindowRoom = 20;
}
#endif
