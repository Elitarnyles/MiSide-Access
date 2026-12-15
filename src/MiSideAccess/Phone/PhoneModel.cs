using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Phone.Games;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone;

public static class PhoneModel
{
    private const float MarkerAttachDistance = 0.12f;

    public static List<PhoneItem> Build(string screen)
    {
        var list = new List<PhoneItem>();
        var tm = PhoneRefs.Tama;
        if (tm == null || string.IsNullOrEmpty(screen)) return list;

        try
        {
            switch (screen)
            {
                case "main": BuildMain(tm, list); break;
                case "games": BuildWindow(tm.windowMiniGames?.gameObject, list, null); AddCloseWindow(tm, list); break;
                case "shop:category": BuildWindow(tm.windowShop?.transform.Find("Shop Change")?.gameObject, list, null); AddCloseWindow(tm, list); break;
                case "shop:food": BuildWindow(tm.windowShop?.transform.Find("Shop Food")?.gameObject, list, null); AddCloseWindow(tm, list); break;
                case "shop:furniture": BuildWindow(tm.windowShop?.transform.Find("Shop Furniture")?.gameObject, list, null); AddCloseWindow(tm, list); break;
                case "shop:popup": BuildPopup(tm, list); break;
                case "reward": BuildWindow(tm.frameAddMoney, list, null); break;
                default:
                    if (PhoneState.IsGame(screen)) PhoneGames.BuildItems(screen, list);
                    break;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose("PHONE", $"budowa listy {screen}: {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}");
        }

        AttachMarkers(tm, list);
        return list;
    }

    private static void BuildMain(Tamagotchi_Main tm, List<PhoneItem> list)
    {
        string gButtons = Strings.T("phone.group.buttons");
        string gRoom = Strings.T("phone.group.room");

        var life = tm.transform.Find("Life");
        if (life != null)
        {
            if (tm.showButtonShop) AddButton(list, life.Find("ButtonShop")?.gameObject, gButtons);
            if (tm.showButtonGames) AddButton(list, life.Find("ButtonGame")?.gameObject, gButtons);
        }
        var gift = tm.transform.Find("Gift");
        if (gift != null && gift.gameObject.activeInHierarchy)
            AddButton(list, gift.Find("ButtonGame")?.gameObject, gButtons);

        var room = new List<PhoneItem>();
        foreach (var it in RoomItems(tm, tm.indexRoomShow)) { it.Group = gRoom; room.Add(it); }
#if FULL
        FurnitureSearch.AddOpened(tm, tm.indexRoomShow, room, gRoom);
#endif
        room.Sort((a, b) => (a.Pos?.x ?? 0f).CompareTo(b.Pos?.x ?? 0f));
        list.AddRange(room);
    }

    public static List<PhoneItem> RoomItems(Tamagotchi_Main tm, int roomIndex)
    {
        var result = new List<PhoneItem>();
        foreach (var t in PhoneRefs.AllTriggers())
        {
            if (!PhoneActions.TriggerUsable(t)) continue;
            GameObject go;
            try { go = t.gameObject; } catch { continue; }
            if (IsMinigameObject(go)) continue;
            if (TrashGame.IsTrash(go) && !TrashGame.OnFloor(go)) continue;

            int r = PhoneText.RoomOf(tm, go.transform.position);
#if FULL
            if (Games.FurnitureSearch.NameOf(go) != null && roomIndex == tm.indexRoomShow)
            {
                var sp = PhoneText.ScreenPos(go);
                if (sp == null || sp.Value.x < 0.02f || sp.Value.x > 0.98f || sp.Value.y < 0.02f || sp.Value.y > 0.98f) continue;
            }
            else
#endif
            if (r != roomIndex) continue;

            var item = new PhoneItem
            {
                Go = go,
                Kind = PhoneItemKind.Trigger,
                Trigger = t,
                Name = HouseObjectName(go),
                Pos = PhoneText.ScreenPos(go),
            };
            if (TrashGame.IsTrash(go) && TrashGame.Held(go)) item.Short = Strings.T("trash.held");
#if FULL
            if (FurnitureSearch.Framed(go)) item.Short = Scenes.RealRoom.RoomStrings.Get("ff.frame");
#endif
            result.Add(item);
        }
        return result;
    }

    public static bool IsMinigameObject(GameObject go)
    {
        try { return go.GetComponentInParent<Tamagotchi_MiniGame>(true) != null; }
        catch { return false; }
    }

    public static string HouseObjectName(GameObject go)
    {
        string n = UiText.SafeName(go);
        if (n.StartsWith("Trash", StringComparison.Ordinal)) return Strings.T("phone.obj.Trash");
        if (n == "Basket") return Strings.T("phone.obj.Basket");
        if (n == "Food") return PhoneText.Ui(22, "phone.obj.Food");
        if (n == "Squa" || n == "PlaceForScarf") return Strings.T("phone.obj.Squa");
#if FULL
        string furniture = FurnitureSearch.NameOf(go);
        if (furniture != null) return furniture;
#endif
        ModLog.Verbose("PHONE", "rzecz bez nazwy w słowniku: " + UiText.PathOf(go));
        return Strings.T("phone.obj.unknown");
    }

    private static void BuildWindow(GameObject root, List<PhoneItem> list, string group)
    {
        if (root == null || !root.activeInHierarchy) return;
        var items = new List<PhoneItem>();
        foreach (var b in root.GetComponentsInChildren<ButtonMouseClick>(false))
        {
            if (b == null) continue;
            try { if (!b.enabled || !b.gameObject.activeInHierarchy) continue; } catch { continue; }
            var item = MakeButtonItem(b, group);
            if (item != null) items.Add(item);
        }
        SortUi(items);
        var back = items.Where(i => UiText.SafeName(i.Go?.transform.parent?.gameObject) == "FrameBack").ToList();
        items.RemoveAll(i => back.Contains(i));
        list.AddRange(items);
        list.AddRange(back);
    }

    private static void AddCloseWindow(Tamagotchi_Main tm, List<PhoneItem> list)
    {
        try
        {
            var go = tm.buttonCloseWindows;
            if (go != null && go.activeInHierarchy) AddButton(list, go, null);
        }
        catch { }
    }

    private static void BuildPopup(Tamagotchi_Main tm, List<PhoneItem> list)
    {
        var popup = tm.windowShop?.transform.Find("BuySoup");
        if (popup == null) return;
        UnityEngine.UI.Button ub = null;
        try { ub = popup.GetComponent<UnityEngine.UI.Button>(); } catch { }
        if (ub == null) return;
        list.Add(new PhoneItem
        {
            Go = popup.gameObject,
            Kind = PhoneItemKind.UnityButton,
            UButton = ub,
            Name = Strings.T("phone.btn.popup_close"),
            Pos = PhoneText.ScreenPos(popup.gameObject),
        });
    }

    public static string PopupText(Tamagotchi_Main tm)
    {
        try
        {
            var popup = tm.windowShop?.transform.Find("BuySoup");
            if (popup == null) return null;
            string a = PhoneText.Localized(popup.Find("Text Buy")?.gameObject, false);
            string b = PhoneText.Localized(popup.Find("Text BuyItem")?.gameObject, false);
            if (a == null && b == null) return null;
            if (a == null) return b;
            if (b == null) return a;
            return a + ": " + b;
        }
        catch { return null; }
    }

    private static void AddButton(List<PhoneItem> list, GameObject go, string group)
    {
        if (go == null) return;
        ButtonMouseClick b = null;
        try { b = go.GetComponent<ButtonMouseClick>(); } catch { }
        if (b == null) return;
        try { if (!go.activeInHierarchy) return; } catch { return; }
        var item = MakeButtonItem(b, group);
        if (item != null) list.Add(item);
    }

    private static PhoneItem MakeButtonItem(ButtonMouseClick b, string group)
    {
        var go = b.gameObject;
        var item = new PhoneItem
        {
            Go = go,
            Kind = PhoneItemKind.UiButton,
            Button = b,
            Group = group,
            Pos = PhoneText.ScreenPos(go),
        };

        Tamagotchi_BuyCase buy = null;
        Tamagotchi_MiniGameCase game = null;
        try { buy = go.GetComponent<Tamagotchi_BuyCase>(); } catch { }
        try { game = go.GetComponent<Tamagotchi_MiniGameCase>(); } catch { }

        if (buy != null)
        {
            item.Name = CaseName(go);
            int price = 0;
            bool closed = false;
            try { price = buy.money; closed = buy.close; } catch { }
            item.Short = Strings.Count(price, "msg.coins_forms");
            LogLook(go, closed ? "towar zamknięty" : "towar");
            item.Detail = () =>
            {
                string p = Strings.T("detail.price", Strings.Count(price, "msg.coins_forms"));
                if (closed) return p;
                int money = Money();
                return p + ", " + Strings.T(money >= price ? "detail.price_ok" : "detail.price_low");
            };
            return item;
        }

        if (game != null)
        {
            item.Name = CaseName(go);
            int cost = 0;
            try { cost = game.energy; } catch { }
            item.Short = Strings.T("detail.energy", cost);
            item.Detail = () =>
            {
                int energy = Energy();
                return Strings.T("detail.energy", cost) + ", " + Strings.T(energy >= cost ? "detail.energy_ok" : "detail.energy_low");
            };
            return item;
        }

        item.Name = ButtonLabel(go);
        if (UiText.PathOf(go).Contains("/Shop Change/", StringComparison.Ordinal))
            LogLook(go, IsDeadCategory(b) ? "kategoria nieczynna" : "kategoria czynna");
        return item;
    }

    private static bool IsDeadCategory(ButtonMouseClick b)
    {
        try
        {
            var go = b.gameObject;
            if (!UiText.PathOf(go).Contains("/Shop Change/", StringComparison.Ordinal)) return false;
            var ev = b.eventClick;
            if (ev == null) return false;
            int n = ev.GetPersistentEventCount();
            if (n == 0) return false;
            for (int i = 0; i < n; i++)
                if (ev.GetPersistentMethodName(i) != "Play") return false;
            return true;
        }
        catch { return false; }
    }

    private static readonly HashSet<IntPtr> LookLogged = new();

    private static void LogLook(GameObject go, string what)
    {
        try
        {
            if (!LookLogged.Add(go.Pointer)) return;
            var img = go.GetComponent<UnityEngine.UI.Image>();
            var icon = go.transform.Find("Icon")?.GetComponent<UnityEngine.UI.Image>();
            string C(Color c) => $"({c.r:F2},{c.g:F2},{c.b:F2},{c.a:F2})";
            ModLog.Verbose("LOOK", $"{what}: {UiText.PathOf(go)} obrazek={PhoneText.IconSprite(go)} "
                + $"tło={(img == null ? "-" : C(img.color))} ikona={(icon == null ? "-" : C(icon.color))}");
        }
        catch { }
    }

    private static readonly HashSet<string> UnknownIcons = new();

    private static string CaseName(GameObject go)
    {
        string category = null;
        try { category = PhoneText.Localized(go.transform.parent.Find("Text")?.gameObject, false); } catch { }
        string icon = PhoneText.IconName(go);
        if (icon == null)
        {
            string n = UiText.SafeName(go);
            string sprite = PhoneText.IconSprite(go) ?? "(brak)";
            if (UnknownIcons.Add(sprite)) ModLog.Verbose("PHONE", $"ikona bez nazwy: {sprite} na {UiText.PathOf(go)}");
            icon = n.StartsWith("Game ", StringComparison.Ordinal)
                ? Strings.T("phone.case_number", n.Substring(5))
                : Strings.T("phone.btn.unknown");
        }
        return category == null ? icon : category + ": " + icon;
    }

    public static string ButtonLabel(GameObject go)
    {
        string n = UiText.SafeName(go);
        string parent = string.Empty;
        try { parent = UiText.SafeName(go.transform.parent?.gameObject); } catch { }

        if (n == "ButtonShop") return PhoneText.Ui(1, "phone.screen.shop");
        if (n == "ButtonGame" && parent == "Life") return PhoneText.Ui(30, "phone.screen.games");
        if (parent == "Gift") return Strings.T("phone.btn.gift");
        if (n == "ButtonBackWindowButtons") return Strings.T("phone.btn.close_window");
        if (n == "ButtonCloseMiniGame") return Strings.T("phone.btn.close_game");
        if (parent == "FrameBack") return PhoneText.Ui(20, "msg.unlabelled");
        if (parent == "AddMoney") return Strings.T("phone.btn.reward_close");

        string label = PhoneText.Localized(go) ?? PhoneText.IconName(go) ?? PhoneText.ChildText(go);
        if (!string.IsNullOrEmpty(label)) return label;

        ModLog.Verbose("PHONE", $"przycisk bez etykiety: {UiText.PathOf(go)} (obrazek {PhoneText.IconSprite(go)})");
        return Strings.T("phone.btn.unknown");
    }

    public static void SortUi(List<PhoneItem> items)
    {
        items.Sort((a, b) =>
        {
            var pa = a.Pos ?? new Vector2(0.5f, 0.5f);
            var pb = b.Pos ?? new Vector2(0.5f, 0.5f);
            if (Math.Abs(pa.y - pb.y) > 0.04f) return pb.y.CompareTo(pa.y);
            return pa.x.CompareTo(pb.x);
        });
    }

    public static int Money()
    {
        try { return PhoneRefs.Tama?.money ?? 0; } catch { return 0; }
    }

    public static int Energy()
    {
        try { return PhoneRefs.Tama?.energy ?? 0; } catch { return 0; }
    }

    private static readonly List<GameObject> UiMarkers = new();
    private static IntPtr _uiMarkersFor;

    public static List<(GameObject Marker, GameObject Owner)> ActiveMarkers(Tamagotchi_Main tm)
    {
        var result = new List<(GameObject, GameObject)>();
        if (tm == null) return result;

        try
        {
            IntPtr ptr = tm.Pointer;
            if (ptr != _uiMarkersFor || UiMarkers.Any(m => !PhoneRefs.Alive(m)))
            {
                _uiMarkersFor = ptr;
                UiMarkers.Clear();
                foreach (var tr in tm.GetComponentsInChildren<Transform>(true))
                {
                    string n = UiText.SafeName(tr.gameObject);
                    if (n.StartsWith("IconTarget", StringComparison.Ordinal) || n == "PointerButton")
                        UiMarkers.Add(tr.gameObject);
                }
            }
            foreach (var m in UiMarkers)
                if (PhoneRefs.Alive(m) && m.activeInHierarchy) result.Add((m, null));
        }
        catch { }

        RefreshPointerChildren();
        foreach (var (owner, pointer) in PointerChildren)
        {
            try
            {
                if (!PhoneRefs.Alive(pointer) || !PhoneRefs.Alive(owner)) continue;
                if (pointer.activeInHierarchy && owner.activeInHierarchy) result.Add((pointer, owner));
            }
            catch { }
        }

        return result;
    }

    private static readonly List<(GameObject Owner, GameObject Pointer)> PointerChildren = new();
    private static int _pointerChildrenVersion = -1;

    private static void RefreshPointerChildren()
    {
        var triggers = PhoneRefs.AllTriggers();
        if (_pointerChildrenVersion == PhoneRefs.TriggersVersion) return;
        _pointerChildrenVersion = PhoneRefs.TriggersVersion;
        PointerChildren.Clear();
        foreach (var t in triggers)
        {
            try
            {
                var go = t.gameObject;
                var p = go.transform.Find("Pointer");
                if (p != null) PointerChildren.Add((go, p.gameObject));
            }
            catch { }
        }
    }

    private static void AttachMarkers(Tamagotchi_Main tm, List<PhoneItem> items)
    {
        if (items.Count == 0) return;
        foreach (var (marker, owner) in ActiveMarkers(tm))
        {
            var target = MarkerTarget(marker, owner, items);
            if (target != null) target.Marked = true;
        }
    }

    public static PhoneItem MarkerTarget(GameObject marker, GameObject owner, IReadOnlyList<PhoneItem> items)
    {
        if (owner != null)
        {
            IntPtr op;
            try { op = owner.Pointer; } catch { return null; }
            return items.FirstOrDefault(i => i.Ptr == op);
        }

        var mp = PhoneText.ScreenPos(marker);
        if (mp == null) return null;
        PhoneItem target = null;
        float best = MarkerAttachDistance;
        foreach (var it in items)
        {
            if (it.Pos == null) continue;
            float d = Vector2.Distance(mp.Value, it.Pos.Value);
            if (d < best) { best = d; target = it; }
        }
        return target;
    }
}
