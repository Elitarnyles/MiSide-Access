#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Scenes.RealRoom;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone.Games;

public static class FurnitureSearch
{
    private static TamagotchiGame_FindFurniture _game;
    private static bool _searched;
    private static readonly HashSet<IntPtr> Opened = new();
    private static readonly Dictionary<IntPtr, float> Pending = new();
    private static readonly List<GameObject> Furnitures = new();

    public static void Reset()
    {
        _game = null;
        _searched = false;
        Opened.Clear();
        Pending.Clear();
        Furnitures.Clear();
    }

    private static TamagotchiGame_FindFurniture Game
    {
        get
        {
            if (PhoneRefs.Alive(_game)) return _game;
            if (_searched || !SceneKind.IsFirstLocation) return null;
            _searched = true;
            try
            {
                foreach (var g in Resources.FindObjectsOfTypeAll<TamagotchiGame_FindFurniture>())
                {
                    if (g == null) continue;
                    try { if (g.gameObject.scene.handle != SceneKind.ActiveHandle) continue; } catch { continue; }
                    _game = g;
                    break;
                }
                if (_game != null)
                {
                    var arr = _game.furnitures;
                    if (arr != null)
                        for (int i = 0; i < arr.Length; i++)
                        {
                            try { var f = arr[i]?.furniture; if (f != null) Furnitures.Add(f); } catch { }
                        }
                }
            }
            catch { }
            ModLog.Line("FURN-SEARCH", _game == null ? "szukania w meblach w scenie brak" : $"szukanie w meblach: mebli {Furnitures.Count}");
            return PhoneRefs.Alive(_game) ? _game : null;
        }
    }

    public static string NameOf(GameObject go)
    {
        if (go == null) return null;
        string n = UiText.SafeName(go);
        string parent = null;
        try { parent = UiText.SafeName(go.transform.parent?.gameObject); } catch { }
        if (parent != "Furnitures") return null;
        return RoomStrings.Get("ff." + n);
    }

    internal const string StoveObject = "KitchenTumb 1";

    internal static bool IsStove(Trigger_MouseClick t)
    {
        try { return t != null && UiText.SafeName(t.gameObject) == StoveObject && UiText.SafeName(t.transform.parent?.gameObject) == "Furnitures"; }
        catch { return false; }
    }

    internal static Trigger_MouseClick StoveTrigger()
    {
        if (Game == null) return null;
        foreach (var f in Furnitures)
        {
            try
            {
                if (!PhoneRefs.Alive(f) || UiText.SafeName(f) != StoveObject) continue;
                return f.GetComponent<Trigger_MouseClick>();
            }
            catch { }
        }
        return null;
    }

    public static bool Framed(GameObject go)
    {
        var g = Game;
        if (g == null || go == null) return false;
        try
        {
            var arr = g.furnitures;
            for (int i = 0; i < arr.Length; i++)
            {
                var o = arr[i];
                if (o == null || o.furniture == null || o.furniture.Pointer != go.Pointer) continue;
                var fh = o.frameHint;
                if (fh == null || !fh.gameObject.activeInHierarchy) return false;
                var img = fh.GetComponent<UnityEngine.UI.Image>();
                return img == null || img.color.a > 0.1f;
            }
        }
        catch { }
        return false;
    }

    public static void AddOpened(Tamagotchi_Main tm, int room, List<PhoneItem> list, string group)
    {
        if (Game == null) return;
        foreach (var f in Furnitures)
        {
            if (!PhoneRefs.Alive(f)) continue;
            IntPtr p;
            try { p = f.Pointer; } catch { continue; }
            if (!Opened.Contains(p)) continue;
            try { if (!f.activeInHierarchy) continue; } catch { continue; }
            if (PhoneText.RoomOf(tm, f.transform.position) != room) continue;
            string name = NameOf(f);
            if (name == null) continue;
            list.Add(new PhoneItem
            {
                Go = f,
                Kind = PhoneItemKind.Virtual,
                Name = name,
                Short = RoomStrings.Get("ff.opened"),
                Group = group,
                Pos = PhoneText.ScreenPos(f),
                Activate = () => A11y.Speech.Say(RoomStrings.Get("ff.locked"), context: "phone-nav", allowRepeat: true),
                Key = "ff:" + p.ToString("x"),
            });
        }
    }

    public static void Tick()
    {
        var g = Game;
        if (g == null) return;
        float now = Time.realtimeSinceStartup;
        foreach (var f in Furnitures)
        {
            if (ReferenceEquals(f, null) || !PhoneRefs.Alive(f)) continue;
            IntPtr p;
            try { p = f.Pointer; } catch { continue; }
            if (Opened.Contains(p)) continue;
            bool clicked = false;
            try
            {
                var t = f.GetComponent<Trigger_MouseClick>();
                var an = f.GetComponent<Animator>();
                clicked = t == null && an != null && an.enabled;
            }
            catch { }
            if (!clicked) continue;
            Opened.Add(p);
            Pending[p] = now;
            PhoneEvents.Say(string.Format(RoomStrings.Get("ff.searching"), NameOf(f) ?? "?"));
            ModLog.Line("FURN-SEARCH", $"otwarty mebel {UiText.SafeName(f)}");
        }
        foreach (var kv in Pending.ToList())
        {
            if (now - kv.Value < 0.9f) continue;
            Pending.Remove(kv.Key);
            var f = Furnitures.FirstOrDefault(x => PhoneRefs.Alive(x) && x.Pointer == kv.Key);
            if (f == null) continue;
            string what = Content(f);
            ModLog.Line("FURN-SEARCH", $"w środku {UiText.SafeName(f)}: {what}");
            PhoneEvents.Say(what);
        }
    }

    private static string Content(GameObject f)
    {
        try
        {
            for (int i = 0; i < f.transform.childCount; i++)
            {
                var c = f.transform.GetChild(i).gameObject;
                string n = UiText.SafeName(c);
                if (n == "Find") continue;
                if (n.StartsWith("Coins", StringComparison.Ordinal)) return RoomStrings.Get("ff.coins");
                if (n.StartsWith("BathDuck", StringComparison.Ordinal)) return RoomStrings.Get("ff.duck");
                if (n.StartsWith("Knife", StringComparison.Ordinal)) return RoomStrings.Get("ff.knife");
                if (n.StartsWith("HallTumbes", StringComparison.Ordinal)) return RoomStrings.Get("ff.tumbes");
                if (n.StartsWith("Chainsaw", StringComparison.Ordinal)) return RoomStrings.Get("ff.saw");
                if (n.StartsWith("Hairbrush", StringComparison.Ordinal)) return RoomStrings.Get("ff.brush");
            }
        }
        catch { }
        return RoomStrings.Get("ff.empty");
    }

    public static List<GameObject> Clickable()
    {
        var list = new List<GameObject>();
        if (Game == null) return list;
        foreach (var f in Furnitures)
        {
            if (!PhoneRefs.Alive(f)) continue;
            try { var t = f.GetComponent<Trigger_MouseClick>(); if (t != null && PhoneActions.TriggerUsable(t)) list.Add(f); } catch { }
        }
        return list;
    }
}
#endif
