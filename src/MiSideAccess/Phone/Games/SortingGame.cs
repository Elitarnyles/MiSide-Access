using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone.Games;

public static class SortingGame
{
    private static IntPtr _lastTaken;
    private static IntPtr _watchItem;
    private static float _watchSince;
    private static bool _seenAnim;

    public static void Reset()
    {
        _lastTaken = IntPtr.Zero;
        _watchItem = IntPtr.Zero;
        _seenAnim = false;
    }

    private static TamagotchiGame_Sorting Game
    {
        get
        {
            var mg = PhoneState.Minigame;
            if (mg == null) return null;
            try { return mg.GetComponent<TamagotchiGame_Sorting>(); } catch { return null; }
        }
    }

    private static string MeshName(GameObject go)
    {
        try
        {
            var mf = go.GetComponent<MeshFilter>();
            var m = mf?.sharedMesh;
            if (m != null) return m.name ?? string.Empty;
        }
        catch { }
        try
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf?.sharedMesh;
                if (m != null && !string.IsNullOrEmpty(m.name)) return m.name;
            }
        }
        catch { }
        return string.Empty;
    }

    public static string FigureName(GameObject go)
    {
        string mesh = MeshName(go);
        foreach (char d in new[] { '1', '2', '3' })
            if (mesh.IndexOf("Figure", StringComparison.OrdinalIgnoreCase) >= 0 && mesh.IndexOf(d) >= 0)
                return Strings.T("sort.figure." + d);
        ModLog.Verbose("SORT", $"figura o nieznanej siatce: \"{mesh}\"");
        return Strings.T("sort.figure");
    }

    public static string BoxName(GameObject go, int index)
    {
        string mesh = MeshName(go).ToLowerInvariant();
        string color = mesh.Contains("red") ? "red" : mesh.Contains("green") ? "green" : mesh.Contains("blue") ? "blue" : null;
        if (color == null)
        {
            color = index switch { 0 => "red", 1 => "green", _ => "blue" };
            ModLog.Verbose("SORT", $"pudełko o nieznanej siatce: \"{mesh}\", kolor z numeru");
        }
        return Strings.T("sort.box", Strings.T("sort.box." + color));
    }

    private static List<(GameObject Go, TamagotchiGame_Sorting_ItemAnimation Anim)> Figures(TamagotchiGame_Sorting s)
    {
        var list = new List<(GameObject, TamagotchiGame_Sorting_ItemAnimation)>();
        try
        {
            var items = s.items;
            for (int i = 0; i < items.Length; i++)
            {
                var a = items[i];
                var go = a?.item;
                if (go == null) continue;
                list.Add((go, a));
            }
        }
        catch { }
        return list;
    }

    public static int Left(TamagotchiGame_Sorting s)
    {
        int n = 0;
        foreach (var (_, a) in Figures(s))
        {
            try { if (!a.right) n++; } catch { }
        }
        return n;
    }

    public static void BuildItems(List<PhoneItem> list)
    {
        var s = Game;
        if (s == null) return;
        string gFig = Strings.T("phone.group.figures");
        string gBox = Strings.T("phone.group.boxes");

        GameObject taken = null;
        try { taken = s.itemTake; } catch { }

        var figs = new List<PhoneItem>();
        foreach (var (go, a) in Figures(s))
        {
            bool right = false;
            try { right = a.right; } catch { }
            if (right) continue;
            var t = go.GetComponent<Trigger_MouseClick>();
            bool held = taken != null && taken.Pointer == go.Pointer;
            if (!held && !PhoneActions.TriggerUsable(t)) continue;
            figs.Add(new PhoneItem
            {
                Go = go,
                Kind = PhoneItemKind.Trigger,
                Trigger = t,
                Name = FigureName(go),
                Short = held ? Strings.T("sort.held") : null,
                Group = gFig,
                Pos = PhoneText.ScreenPos(go),
            });
        }
        figs.Sort((a, b) => (a.Pos?.x ?? 0f).CompareTo(b.Pos?.x ?? 0f));
        list.AddRange(figs);

        var boxes = new List<PhoneItem>();
        GameObject[] gos;
        try { gos = new[] { s.box1, s.box2, s.box3 }; } catch { gos = Array.Empty<GameObject>(); }
        for (int i = 0; i < gos.Length; i++)
        {
            var go = gos[i];
            if (go == null) continue;
            boxes.Add(new PhoneItem
            {
                Go = go,
                Kind = PhoneItemKind.Trigger,
                Trigger = go.GetComponent<Trigger_MouseClick>(),
                Name = BoxName(go, i),
                Group = gBox,
                Pos = PhoneText.ScreenPos(go),
            });
        }
        boxes.Sort((a, b) => (a.Pos?.x ?? 0f).CompareTo(b.Pos?.x ?? 0f));
        list.AddRange(boxes);
    }

    public static void Tick()
    {
        var s = Game;
        if (s == null) return;
        try
        {
            var taken = s.itemTake;
            IntPtr tp = taken == null ? IntPtr.Zero : taken.Pointer;

            if (tp != IntPtr.Zero && tp != _lastTaken)
            {
                PhoneEvents.Say(Strings.T("sort.taken", FigureName(taken)));
                PhoneNav.FocusGroup(Strings.T("phone.group.boxes"));
            }
            else if (tp == IntPtr.Zero && _lastTaken != IntPtr.Zero)
            {
                _watchItem = _lastTaken;
                _watchSince = Time.realtimeSinceStartup;
                _seenAnim = false;
                PhoneEvents.NoteReaction();
            }
            _lastTaken = tp;

            if (_watchItem != IntPtr.Zero) WatchDrop(s);
        }
        catch (Exception ex) { ModLog.Verbose("SORT", ex.Message); }
    }

    private static void WatchDrop(TamagotchiGame_Sorting s)
    {
        foreach (var (go, a) in Figures(s))
        {
            if (go.Pointer != _watchItem) continue;
            bool play = a.animationPlay, right = a.right, stop = a.stopAnimaiton;
            float t = a.timeAnimation;
            if (play) _seenAnim = true;

            if (right && !play && _seenAnim)
            {
                _watchItem = IntPtr.Zero;
                int left = Left(s);
                ModLog.Line("EVT", $"sortowanie: trafiona, zostało {left}");
                if (left > 0) PhoneEvents.Say(Strings.T("sort.hit", left));
                PhoneNav.FocusGroup(Strings.T("phone.group.figures"));
                return;
            }
            if (!right && stop && t >= 1f)
            {
                _watchItem = IntPtr.Zero;
                ModLog.Line("EVT", "sortowanie: odbita, wraca na stos");
                PhoneEvents.Say(Strings.T("sort.bounced"));
                PhoneNav.FocusGroup(Strings.T("phone.group.figures"));
                return;
            }
            if (Time.realtimeSinceStartup - _watchSince > 4f)
            {
                _watchItem = IntPtr.Zero;
                ModLog.Line("EVT", $"sortowanie: wynik nieustalony (play={play} right={right} stop={stop} t={t:F2})");
            }
            return;
        }
        _watchItem = IntPtr.Zero;
    }
}
