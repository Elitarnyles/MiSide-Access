using MiSideAccess.Diagnostics;

namespace MiSideAccess.Phone.Games;

public static class PhoneGames
{
    public static void Reset()
    {
        TrashGame.Reset();
        CookingGame.Reset();
        CartridgeGame.Reset();
        ChipGame.Reset();
        SortingGame.Reset();
#if FULL
        FurnitureSearch.Reset();
#endif
    }

    public static void OnEnter(string screen)
    {
        switch (screen)
        {
            case "game:cooking": CookingGame.Reset(); break;
            case "game:cartridge": CartridgeGame.Reset(); break;
            case "game:chip": ChipGame.Reset(); break;
            case "game:sorting": SortingGame.Reset(); break;
        }
    }

    public static void BuildItems(string screen, List<PhoneItem> list)
    {
        switch (screen)
        {
            case "game:cooking": CookingGame.BuildItems(list); break;
            case "game:cartridge": CartridgeGame.BuildItems(list); break;
            case "game:chip": ChipGame.BuildItems(list); break;
            case "game:sorting": SortingGame.BuildItems(list); break;
        }
    }

    public static string Intro(string screen)
    {
        try
        {
            if (screen == "game:chip") return ChipGame.Intro();
        }
        catch (Exception ex) { ModLog.Verbose("PHONE", "wstęp minigry: " + ex.Message); }
        return null;
    }

    public static bool OwnsCursor(string screen) => screen == "game:chip";

    public static bool HandleKey(string screen)
    {
        switch (screen)
        {
            case "game:chip": return ChipGame.HandleKey();
            case "game:cooking": return CookingGame.HandleKey();
            case "game:cartridge": return CartridgeGame.HandleKey();
        }
        return false;
    }

    public static void TickStep()
    {
        if (Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Phone) return;
        Tick(PhoneState.Screen);
    }

    public static void Tick(string screen)
    {
        TrashGame.Tick();
#if FULL
        FurnitureSearch.Tick();
#endif
        switch (screen)
        {
            case "game:cooking": CookingGame.Tick(); break;
            case "game:cartridge": CartridgeGame.Tick(); break;
            case "game:sorting": SortingGame.Tick(); break;
        }
    }
}
