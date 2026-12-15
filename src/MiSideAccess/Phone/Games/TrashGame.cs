using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone.Games;

public static class TrashGame
{
    private static TamagotchiGame_HelpTrash _help;
    private static bool _searched;
    private static bool _gone;
    private static IntPtr _lastTaken;
    private static int _lastLeft = -1;

    public static void Reset()
    {
        _help = null;
        _searched = false;
        _gone = false;
        _lastTaken = IntPtr.Zero;
        _lastLeft = -1;
    }

    public static TamagotchiGame_HelpTrash Help
    {
        get
        {
            if (PhoneRefs.Alive(_help)) return _help;
            if (_help != null || _gone) { _help = null; _gone = true; return null; }
            if (_searched || !SceneKind.IsFirstLocation) return null;
            _searched = true;
            try
            {
                foreach (var h in Resources.FindObjectsOfTypeAll<TamagotchiGame_HelpTrash>())
                {
                    if (h == null) continue;
                    try { if (h.gameObject.scene.buildIndex != SceneKind.FirstLocationIndex) continue; } catch { continue; }
                    _help = h;
                    break;
                }
            }
            catch { _help = null; }
            ModLog.Line("TRASH", _help == null ? "zadania sprzątania w scenie brak" : "zadanie sprzątania znalezione");
            return PhoneRefs.Alive(_help) ? _help : null;
        }
    }

    public static bool IsTrash(GameObject go) => UiText.SafeName(go).StartsWith("Trash", StringComparison.Ordinal);

    public static bool OnFloor(GameObject go)
    {
        var h = Help;
        if (h == null) return true;
        try
        {
            IntPtr p = go.Pointer;
            var arr = h.trashes;
            for (int i = 0; i < arr.Length; i++)
            {
                var t = arr[i]?.tObj;
                if (t == null || t.Length == 0) continue;
                var floor = t[0];
                if (floor != null && floor.gameObject.Pointer == p) return true;
            }
            return false;
        }
        catch { return true; }
    }

    public static bool Held(GameObject go)
    {
        var h = Help;
        if (h == null) return false;
        try { var t = h.trashTake; return t != null && t.Pointer == go.Pointer; }
        catch { return false; }
    }

    public static int Left()
    {
        var h = Help;
        if (h == null) return -1;
        try
        {
            int n = 0;
            var arr = h.trashes;
            for (int i = 0; i < arr.Length; i++)
            {
                var t = arr[i]?.tObj;
                if (t != null && t.Length > 0 && t[0] != null) n++;
            }
            return n;
        }
        catch { return -1; }
    }

    public static void Tick()
    {
        var h = Help;
        if (h == null || !h.isActiveAndEnabled) { _lastLeft = -1; _lastTaken = IntPtr.Zero; return; }

        IntPtr taken = IntPtr.Zero;
        try { var t = h.trashTake; if (t != null) taken = t.Pointer; } catch { }
        int left = Left();

        if (_lastLeft >= 0 && left >= 0 && left < _lastLeft)
        {
            ModLog.Line("EVT", $"ubranie do kosza, zostało {left}");
            PhoneEvents.Say(left == 0 ? Strings.T("trash.done") : Strings.T("trash.basket", left));
        }
        else if (taken != IntPtr.Zero && taken != _lastTaken)
        {
            bool pointer = false;
            try { pointer = h.basketPointer != null && h.basketPointer.activeInHierarchy; } catch { }
            ModLog.Line("EVT", $"ubranie podniesione, strzałka nad koszem: {pointer}");
            PhoneEvents.Say(Strings.T("trash.taken"));
        }

        _lastTaken = taken;
        if (left >= 0) _lastLeft = left;
    }
}
