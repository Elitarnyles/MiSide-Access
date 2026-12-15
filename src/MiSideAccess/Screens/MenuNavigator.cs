using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using UnityEngine;

namespace MiSideAccess.Screens;

public static class MenuNavigator
{
    private static bool _keyMoveLogged;

    public static void Tick()
    {
        string id = ScreenTracker.CurrentId;

#if FULL
        Full.FullMenu.KeyMoveTick();

        if (id == "menu-loading")
        {
            if (Keys.Pressed(KeyCode.UpArrow) || Keys.Pressed(KeyCode.DownArrow) || Keys.Pressed(KeyCode.Return))
                Speech.Say(Strings.T("msg.language_changing"), context: "busy");
            return;
        }
#endif

#if FULL
        if (id == ScreenTracker.EndingId)
        {
            if (Keys.Pressed(KeyCode.UpArrow) || Keys.Pressed(KeyCode.DownArrow) || Keys.Pressed(KeyCode.Return) || Keys.Pressed(KeyCode.KeypadEnter)
                || Keys.Pressed(KeyCode.LeftArrow) || Keys.Pressed(KeyCode.RightArrow) || Keys.Pressed(KeyCode.Backspace) || Keys.Pressed(KeyCode.Escape)
                || Keys.Pressed(KeyCode.PageUp) || Keys.Pressed(KeyCode.PageDown) || Keys.Pressed(KeyCode.Home) || Keys.Pressed(KeyCode.End) || Keys.Pressed(KeyCode.Space))
                Speech.Say(Full.EndingMenu.BusyText, context: "busy");
            return;
        }
#endif

        if (id is "logo" or "loading" or "menu-intro" or "starting")
        {
            if (Keys.Pressed(KeyCode.UpArrow) || Keys.Pressed(KeyCode.DownArrow) || Keys.Pressed(KeyCode.Return))
            {
                string key = id switch
                {
                    "logo" => "msg.busy_logo",
                    "menu-intro" => "msg.menu_opening",
                    "starting" => "msg.busy_starting",
                    _ => "msg.busy_loading",
                };
                Speech.Say(Strings.T(key), context: "busy");
            }
            return;
        }

        if (!SceneKind.IsMenu) return;
        if (!(id.StartsWith("loc:", StringComparison.Ordinal) || id == "options-list")) return;

        var menu = GameRefs.Menu;
        if (menu == null) return;
        try { if (!menu.skiped) return; } catch { return; }

        var bmm = GameRefs.MenuButtons;
        if (bmm == null) return;

        bool keyMove = false;
        try { keyMove = bmm.keyMove; } catch { }
        if (keyMove)
        {
            if (!_keyMoveLogged)
            {
                _keyMoveLogged = true;
                ModLog.Warn("ButtonMouseMenu.keyMove jest włączone: gra sama obsługuje strzałki i Enter w menu. Mod je oddaje.");
            }
            return;
        }

        MenuInput.FineSliderTick(bmm);
#if FULL
        Full.FullMenu.SliderStepTick(bmm);
#endif

        if (!AnyMenuKey()) return;
#if FULL
        if ((Keys.Pressed(KeyCode.Return) || Keys.Pressed(KeyCode.KeypadEnter)) && Full.EndingMenu.EnterOnMuted()) return;
#endif

        var ctx = MenuModel.Build(id);
        MenuInput.Handle(ctx);
    }

    internal static bool AnyMenuKey()
    {
        return Keys.Pressed(KeyCode.UpArrow) || Keys.Pressed(KeyCode.DownArrow)
            || Keys.Pressed(KeyCode.LeftArrow) || Keys.Pressed(KeyCode.RightArrow)
            || Keys.Pressed(KeyCode.Return) || Keys.Pressed(KeyCode.KeypadEnter)
            || Keys.Pressed(Keys.Back) || Keys.Pressed(Keys.ResetDefault)
            || MenuInput.HasPending;
    }
}
