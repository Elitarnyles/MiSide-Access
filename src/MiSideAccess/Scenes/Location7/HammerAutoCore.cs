#if FULL
namespace MiSideAccess.Scenes.Location7;

internal static class HammerAutoCore
{
    internal const float MitaMin = 0.3f, MitaMax = 0.8f;

    internal const float Idle = -0.2f;

    internal const float Margin = 0.0005f;

    internal static bool SignThisFrame(int timeTimer, float mili, float dt) => timeTimer == 1 && mili > 0f && mili - dt <= 0f;

    internal static bool PressInPrefix(bool green, int timeTimer, float mili, float dt) =>
        green && timeTimer == 1 && mili > 0f && mili - dt <= -Margin;

    internal static bool PressInPostfix(bool green, int timeTimer, float mili, float reaction, bool want) =>
        green && timeTimer == 0 && mili == 0f && reaction > 0f && !want;

    internal static bool ToneNow(bool green, int timeTimer, float mili, float dt, float lead) =>
        green && timeTimer == 1 && mili > 0f && mili - dt <= lead;

    internal static int Hearts(int hp) => hp < 0 ? 0 : hp + 1;
}
#endif
