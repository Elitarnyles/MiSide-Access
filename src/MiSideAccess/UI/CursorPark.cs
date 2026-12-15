using System.Diagnostics;
using System.Runtime.InteropServices;
using Il2Cpp;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MiSideAccess.UI;

public static class CursorPark
{
    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hWnd, ref POINT p);
    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();

    public static string LastResult { get; private set; } = "jeszcze nie";

    public static void Park()
    {
        if (!Settings.ParkMouseCursor.Value) return;
        if (Settings.AnyDevRun) { LastResult = "tryb testowy: kursor nie rusza się"; return; }
        try
        {
            if (!Application.isFocused) { LastResult = "pominięte: okno bez fokusu"; return; }

            IntPtr hwnd = GetActiveWindow();
            if (hwnd == IntPtr.Zero)
            {
                try { hwnd = Process.GetCurrentProcess().MainWindowHandle; } catch { }
            }
            if (hwnd == IntPtr.Zero) { LastResult = "pominięte: brak okna"; return; }

            int w = Screen.width, h = Screen.height;
            const int m = 4;
            var candidates = new (int X, int Y)[]
            {
                (w - m, h - m), (m, h - m), (w - m, m), (m, m),
                (w / 2, h - m), (w / 2, m), (m, h / 2), (w - m, h / 2),
            };

            foreach (var (x, y) in candidates)
            {
                if (UnderButton(x, y)) continue;

                var p = new POINT { X = x, Y = h - y };
                if (!ClientToScreen(hwnd, ref p)) continue;
                SetCursorPos(p.X, p.Y);
                LastResult = $"kursor w ({x},{y}) okna, ekran ({p.X},{p.Y})";
                ModLog.Verbose("CURSOR", LastResult);
                return;
            }
            LastResult = "brak pustego miejsca";
            ModLog.Verbose("CURSOR", LastResult);
        }
        catch (Exception ex)
        {
            LastResult = "błąd: " + ex.Message;
            ModLog.Verbose("CURSOR", LastResult);
        }
    }

    public static void ParkPhone()
    {
        if (!Settings.ParkMouseCursor.Value) return;
        if (Settings.AnyDevRun) { LastResult = "tryb testowy: kursor nie rusza się"; return; }
        try
        {
            if (!Application.isFocused) { LastResult = "telefon: pominięte, okno bez fokusu"; return; }
            var mp = UnityEngine.Input.mousePosition;
            int mx = (int)mp.x, my = (int)mp.y;
            if (!UnderButton(mx, my) && !Under3D(mx, my))
            {
                LastResult = $"telefon: kursor ({mx},{my}) niczego nie trafia, zostaje";
                return;
            }

            IntPtr hwnd = GetActiveWindow();
            if (hwnd == IntPtr.Zero)
            {
                try { hwnd = Process.GetCurrentProcess().MainWindowHandle; } catch { }
            }
            if (hwnd == IntPtr.Zero) { LastResult = "telefon: brak okna"; return; }

            int w = Screen.width, h = Screen.height;
            const int m = 4;
            var candidates = new (int X, int Y)[]
            {
                (w - m, h - m), (m, h - m), (w - m, m), (m, m),
                (w / 2, h - m), (w / 2, m), (m, h / 2), (w - m, h / 2),
            };
            foreach (var (x, y) in candidates)
            {
                if (UnderButton(x, y) || Under3D(x, y)) continue;
                var p = new POINT { X = x, Y = h - y };
                if (!ClientToScreen(hwnd, ref p)) continue;
                SetCursorPos(p.X, p.Y);
                LastResult = $"telefon: kursor z ({mx},{my}) do ({x},{y}) okna";
                ModLog.Verbose("CURSOR", LastResult);
                return;
            }
            LastResult = "telefon: brak pustego miejsca";
            ModLog.Verbose("CURSOR", LastResult);
        }
        catch (Exception ex)
        {
            LastResult = "telefon, błąd: " + ex.Message;
            ModLog.Verbose("CURSOR", LastResult);
        }
    }

    private static bool Under3D(int x, int y)
    {
        try
        {
            var cam = Game.PhoneRefs.Camera;
            if (cam == null) return false;
            int mask = 513;
            try
            {
                var gc = Game.GameRefs.GameController;
                if (gc != null) mask = gc.layerMouse.value;
            }
            catch { }
            try
            {
                var tm = Game.PhoneRefs.Tama;
                if (tm != null) mask |= tm.layerChibi.value;
            }
            catch { }
            var ray = cam.ScreenPointToRay(new Vector3(x, y, 0f));
            return Physics.Raycast(ray, 100f, mask);
        }
        catch { return false; }
    }

    public static bool UnderButton(int x, int y)
    {
        try
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = new Vector2(x, y) };
            var results = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            es.RaycastAll(data, results);
            for (int i = 0; i < results.Count; i++)
            {
                var go = results[i].gameObject;
                if (go == null) continue;
                if (go.GetComponentInParent<ButtonMouseClick>() != null) return true;
                if (go.GetComponentInParent<DialogueChange_Button>() != null) return true;
            }
            return false;
        }
        catch { return false; }
    }

    public static string DescribeUnderCursor()
    {
        try
        {
            GetCursorPos(out POINT p);
            var mp = UnityEngine.Input.mousePosition;
            var es = EventSystem.current;
            if (es == null) return $"kursor ekranu ({p.X},{p.Y}), Unity ({mp.x:F0},{mp.y:F0}); brak EventSystem";
            var data = new PointerEventData(es) { position = new Vector2(mp.x, mp.y) };
            var results = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            es.RaycastAll(data, results);
            var names = new List<string>();
            for (int i = 0; i < results.Count && i < 8; i++)
            {
                var go = results[i].gameObject;
                if (go != null) names.Add(UiText.PathOf(go));
            }
            return $"kursor ekranu ({p.X},{p.Y}), Unity ({mp.x:F0},{mp.y:F0}); pod nim: {(names.Count == 0 ? "nic" : string.Join(" | ", names))}";
        }
        catch (Exception ex) { return "błąd: " + ex.Message; }
    }
}
