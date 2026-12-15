#if FULL
global using ArcadeMain = Il2Cpp.MakeManeken_Main;
global using ArcadeInteractive = Il2Cpp.MakeManeken_Interactive;
global using ArcadeTape = Il2Cpp.MakeManeken_Tape;
global using ArcadeBox = Il2Cpp.MakeManeken_Box;
global using ArcadeSwitch = Il2Cpp.MakeManeken_Switch;

namespace MiSideAccess.Game;

internal static class ArcadeFields
{
    public static UnityEngine.Animator FigureAnimator(this ArcadeMain m) => m.animManeken;

    public static float FigureArriveLeft(this ArcadeMain m) => m.timeManekenThere;

    public static int TestBadIndex(this ArcadeMain m) => m.indexBedManeken;
}
#endif
