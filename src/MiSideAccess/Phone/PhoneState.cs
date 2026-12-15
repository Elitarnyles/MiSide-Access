using Il2Cpp;
using MiSideAccess.Game;
using MiSideAccess.Story;
using UnityEngine;

namespace MiSideAccess.Phone;

public static class PhoneState
{
    public static string Screen { get; private set; } = string.Empty;
    public static int Room { get; private set; } = -1;

    public static void Reset()
    {
        Screen = string.Empty;
        Room = -1;
    }

    public static void Update()
    {
        var tm = PhoneRefs.Tama;
        Screen = Detect(tm);
        try { Room = tm == null ? -1 : tm.indexRoomShow; } catch { Room = -1; }
    }

    public static bool IsGame(string s) => s != null && s.StartsWith("game:", StringComparison.Ordinal);
    public static bool IsShop(string s) => s != null && s.StartsWith("shop:", StringComparison.Ordinal);

    public static bool HasList(string s) =>
        s == "main" || s == "games" || s == "reward" || IsShop(s) || IsGame(s);

    private static bool Active(GameObject go)
    {
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    private static string Detect(Tamagotchi_Main tm)
    {
        if (tm == null) return "wait";

        if (DayCards.Showing) return "day";

        try { if (tm.animationCameraZoom) return "zoom"; } catch { }

        var dlg = PhoneRefs.Dialogue;
        try { if (dlg != null && dlg.gameObject.activeInHierarchy && dlg.enableDialogue) return "dialogue"; } catch { }

        if (NameEntry.KeyboardVisible) return "name";

        try { if (Active(tm.frameAddMoney)) return "reward"; } catch { }

        try
        {
            if (tm.playMinigame && tm.minigameNow != null) return "game:" + MinigameKind(tm.minigameNow);
        }
        catch { }

        try
        {
            var shop = tm.windowShop;
            if (shop != null && shop.open)
            {
                var root = shop.transform;
                if (Active(root.Find("BuySoup")?.gameObject)) return "shop:popup";
                if (Active(root.Find("Shop Food")?.gameObject)) return "shop:food";
                if (Active(root.Find("Shop Furniture")?.gameObject)) return "shop:furniture";
                return "shop:category";
            }
        }
        catch { }

        try
        {
            var games = tm.windowMiniGames;
            if (games != null && games.open) return "games";
        }
        catch { }

        try { if (tm.showInterface) return "main"; } catch { }

        return "wait";
    }

    public static string MinigameKind(Tamagotchi_MiniGame mg)
    {
        if (mg == null) return "unknown";
        try
        {
            var go = mg.gameObject;
            if (go.GetComponent<TamagotchiGame_Cooking>() != null) return "cooking";
            if (go.GetComponent<TamagotchiGame_Cartridge>() != null) return "cartridge";
            if (go.GetComponent<TamagotchiGame_Chip>() != null) return "chip";
            if (go.GetComponent<TamagotchiGame_Sorting>() != null) return "sorting";
        }
        catch { }
        return "unknown";
    }

    public static Tamagotchi_MiniGame Minigame
    {
        get
        {
            try
            {
                var tm = PhoneRefs.Tama;
                if (tm == null || !tm.playMinigame) return null;
                return tm.minigameNow;
            }
            catch { return null; }
        }
    }
}
