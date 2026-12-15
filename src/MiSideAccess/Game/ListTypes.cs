#if FULL
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.Game;

internal static class ListFields
{
    public static bool ListShown
    {
        get { try { return GlobalGame.showHintPeacemode; } catch { return false; } }
    }

    public static void TestSetListShown(bool v) => GlobalGame.showHintPeacemode = v;

    public static GameObject ListNote(this InterfaceFastMenu m) => m.PeacemodeNote;

    public static Il2CppReferenceArray<Image> ListMarks(this InterfaceFastMenu m) => m.peacemodeNotes;

    public static Sprite ListReady(this InterfaceFastMenu m) => m.peacemodeIconReady;
}
#endif
