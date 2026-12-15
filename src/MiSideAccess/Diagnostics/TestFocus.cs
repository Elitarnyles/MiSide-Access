using System.Runtime.InteropServices;
using MiSideAccess.Config;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class TestFocus
{
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    private static float _nextAt = -1f;
    private static float _startAt = -1f;
    private static int _fails, _returns;
    private static bool _off, _checkedTarget, _logged;
    private static uint _ownPid;

    public static int Returns => _returns;
    public static int Fails => _fails;

    public static void Tick()
    {
        if (_off) return;
        if (Settings.DevRunCount != 1 || PrefsGuard.FocusHandle == 0) { _off = true; return; }
        float now = Time.realtimeSinceStartup;
        if (_startAt < 0f) { _startAt = now; _nextAt = now + 3f; try { _ownPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id; } catch { } }
        if (!TestGraphics.Applied && now - _startAt < 12f) return;
        if (!TestGraphics.Applied)
        {
            bool windowed = true;
            try { windowed = Screen.fullScreenMode == FullScreenMode.Windowed; } catch { }
            if (!windowed) { Stop("gra na pełnym ekranie; fokus nie wraca, żeby okno gry się nie zminimalizowało"); return; }
        }
        if (now < _nextAt) return;
        _nextAt = now + 1f;
        var target = new IntPtr(PrefsGuard.FocusHandle);
        try
        {
            if (!_checkedTarget)
            {
                _checkedTarget = true;
                if (!IsWindow(target)) { Stop("zapisanego okna już nie ma"); return; }
                GetWindowThreadProcessId(target, out uint tpid);
                string name = "?";
                try { name = System.Diagnostics.Process.GetProcessById((int)tpid).ProcessName; } catch { }
                if (tpid == _ownPid || name.StartsWith("MiSide", StringComparison.OrdinalIgnoreCase)) { Stop($"zapisane okno należy do MiSide ({name})"); return; }
                ModLog.Line("FOCUS-RETURN", $"okno do oddania fokusu: uchwyt {PrefsGuard.FocusHandle}, proces {name} (skrypt: {PrefsGuard.FocusProcess})");
            }
            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == target) return;
            GetWindowThreadProcessId(fg, out uint pid);
            if (pid != _ownPid) return;
            if (!IsWindow(target)) { Stop("zapisanego okna już nie ma"); return; }
            bool called = SetForegroundWindow(target);
            var after = GetForegroundWindow();
            bool ok = after == target;
            if (ok)
            {
                _returns++;
                if (_returns <= 5) ModLog.Line("FOCUS-RETURN", $"fokus oddany oknu {PrefsGuard.FocusHandle} ({PrefsGuard.FocusProcess}) po {now - _startAt:F0} s od startu moda (raz {_returns})");
            }
            else
            {
                _fails++;
                ModLog.Line("FOCUS-RETURN", $"oddanie fokusu nie wyszło (próba {_fails} z 20): SetForegroundWindow {called}, na pierwszym planie {after.ToInt64()}");
                if (_fails >= 20) Stop("20 nieudanych prób; Les wraca Alt Tabem");
            }
        }
        catch (Exception ex) { Stop("wyjątek " + ex.GetType().Name); }
    }

    private static void Stop(string why)
    {
        _off = true;
        ModLog.Line("FOCUS-RETURN", $"koniec oddawania fokusu: {why}; oddań {_returns}, nieudanych {_fails}");
    }

    public static void Summary()
    {
        if (_logged || PrefsGuard.FocusHandle == 0) return;
        _logged = true;
        ModLog.Line("FOCUS-RETURN", $"podsumowanie: oddań fokusu {_returns}, nieudanych prób {_fails}");
    }
}