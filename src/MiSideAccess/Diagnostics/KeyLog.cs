using MiSideAccess.Config;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class KeyLog
{
    private static readonly KeyCode[] AllKeys = Enum.GetValues(typeof(KeyCode))
        .Cast<KeyCode>()
        .Where(k => k != KeyCode.None && (int)k <= (int)KeyCode.Mouse6)
        .Distinct()
        .ToArray();

    private static bool? _focused;

    public static void Tick()
    {
        bool focused;
        try { focused = Application.isFocused; }
        catch { focused = true; }

        if (_focused != focused)
        {
            ModLog.Line("APPFOCUS", focused ? "true" : "false");
            _focused = focused;
        }

        if (!Settings.LogKeys.Value) return;

        bool any;
        try { any = UnityEngine.Input.anyKeyDown; }
        catch { return; }
        if (!any) return;

        foreach (KeyCode k in AllKeys)
        {
            bool down;
            try { down = UnityEngine.Input.GetKeyDown(k); }
            catch { continue; }
            if (!down) continue;
#if FULL
            if (Scenes.Location6.Location6Keypad.MasksDigitKeys && ((k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) || (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9)))
            {
                ModLog.Line("KEY", $"(cyfra; w tej scenie bez wartości) t={Time.realtimeSinceStartup:F2}{Modifiers()}");
                continue;
            }
#endif

            if (Phone.NameEntry.Active && !Config.Settings.AnyDevRun && ((k >= KeyCode.A && k <= KeyCode.Z) || (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9)))
            {
                ModLog.Line("KEY", $"(znak w oknie imienia, bez wartości) t={Time.realtimeSinceStartup:F2}{Modifiers()}");
                continue;
            }
            ModLog.Line("KEY", $"{k} ({(int)k}) t={Time.realtimeSinceStartup:F2}{Modifiers()}");
        }
    }

    private static string Modifiers()
    {
        try
        {
            var parts = new List<string>(4);
            if (UnityEngine.Input.GetKey(KeyCode.LeftShift) || UnityEngine.Input.GetKey(KeyCode.RightShift)) parts.Add("Shift");
            if (UnityEngine.Input.GetKey(KeyCode.LeftControl)) parts.Add("LCtrl");
            if (UnityEngine.Input.GetKey(KeyCode.RightControl)) parts.Add("RCtrl");
            if (UnityEngine.Input.GetKey(KeyCode.LeftAlt)) parts.Add("LAlt");
            if (UnityEngine.Input.GetKey(KeyCode.RightAlt)) parts.Add("RAlt");
            return parts.Count == 0 ? string.Empty : " mod=" + string.Join("+", parts);
        }
        catch { return string.Empty; }
    }
}
