using MiSideAccess.Scenes.House;
using MiSideAccess.Scenes.Location2;
using MiSideAccess.Scenes.Location3;
using MiSideAccess.Scenes.Location4;
#if FULL
using MiSideAccess.Scenes.Location5;
using MiSideAccess.Scenes.Location6;
using MiSideAccess.Scenes.Location7;
using MiSideAccess.Scenes.Location8;
using MiSideAccess.Scenes.Location9;
using MiSideAccess.Scenes.Location10;
using MiSideAccess.Scenes.Location11;
using MiSideAccess.Scenes.Location12;
using MiSideAccess.Scenes.Location13;
using MiSideAccess.Scenes.Location14;
using MiSideAccess.Scenes.Location15;
using MiSideAccess.Scenes.Location16;
using MiSideAccess.Scenes.Location17;
using MiSideAccess.Scenes.Location18;
using MiSideAccess.Scenes.Location19;
using MiSideAccess.Scenes.Location20;
using MiSideAccess.Scenes.RealRoom;
using MiSideAccess.Screens.Full;
#endif

namespace MiSideAccess.Localization;

internal static class LangTables
{
    internal static void RegisterAll()
    {
        Lang.Register(Lang.CoreTable, Strings.Defaults);
        Lang.Register(Lang.HiddenTable, HiddenStrings.Table);
        Lang.Register(SettingsStrings.Table, SettingsStrings.T);

        Lang.RegisterLazy(HouseCommon.TextTable, static () => HouseCommon.RoomForms);
        Lang.Register(Location2Strings.Table, Location2Strings.T);
        Lang.Register(Location3Strings.Table, Location3Strings.T);
        Lang.Register(Location4Strings.Table, Location4Strings.T);
#if FULL
        Lang.Register(Location4Strings.FullTable, Location4Strings.Full);
        Lang.Register(Location5Strings.Table, Location5Strings.T);
        Lang.Register(Location6Strings.Table, Location6Strings.T);
        Lang.Register(Location7Strings.Table, Location7Strings.T);
        Lang.Register(Location8Strings.Table, Location8Strings.T);
        Lang.Register(Location9Strings.Table, Location9Strings.T);
        Lang.Register(Location10Strings.Table, Location10Strings.T);
        Lang.Register(Location11Strings.Table, Location11Strings.T);
        Lang.Register(Location12Strings.Table, Location12Strings.T);
        Lang.Register(Location13Strings.Table, Location13Strings.T);
        Lang.Register(Location14Strings.Table, Location14Strings.T);
        Lang.Register(Location15Strings.Table, Location15Strings.T);
        Lang.Register(Location16Strings.Table, Location16Strings.T);
        Lang.Register(Location17Strings.Table, Location17Strings.T);
        Lang.Register(Location18Strings.Table, Location18Strings.T);
        Lang.Register(Location19Strings.Table, Location19Strings.T);
        Lang.Register(GlitchText.Table, GlitchText.T);
        Lang.Register(Location20Strings.Table, Location20Strings.T);
        Lang.Register(RoomStrings.Table, RoomStrings.T);
        Lang.Register(EndingMenuStrings.Table, EndingMenuStrings.T);
#endif

        Lang.RegisterInline(Location2Furniture.Table, static () => _ = Location2Furniture.All);
        Lang.RegisterInline(Location3Furniture.Table, static () => _ = Location3Furniture.All);
        Lang.RegisterInline(Location4Furniture.Table, static () => _ = Location4Furniture.All);
#if FULL
        Lang.RegisterInline(Location5Furniture.Table, static () => _ = Location5Furniture.All);
        Lang.RegisterInline(Location6Furniture.Table, static () => _ = Location6Furniture.All);
        Lang.RegisterInline(Location7Furniture.Table, static () => _ = Location7Furniture.All);
        Lang.RegisterInline(Location7HomeFurniture.Table, static () => _ = Location7HomeFurniture.All);
        Lang.RegisterInline(Location8Furniture.Table, static () => _ = Location8Furniture.All);
        Lang.RegisterInline(Location9Furniture.Table, static () => _ = Location9Furniture.All);
        Lang.RegisterInline(Location10Furniture.Table, static () => _ = Location10Furniture.All);
        Lang.RegisterInline(Location11GhostFurniture.Table, static () => _ = Location11GhostFurniture.All);
        Lang.RegisterInline(Location12Furniture.Table, static () => _ = Location12Furniture.All);
        Lang.RegisterInline(Location13Furniture.Table, static () => _ = Location13Furniture.All);
        Lang.RegisterInline(Location14ExtraFurniture.Table, static () => _ = Location14ExtraFurniture.Build());
        Lang.RegisterInline(Location15ExtraFurniture.Table, static () => _ = Location15ExtraFurniture.Build());
        Lang.RegisterInline(Location17Furniture.Table, static () => _ = Location17Furniture.All);
        Lang.RegisterInline(Location19Furniture.Table, static () => _ = Location19Furniture.All);
        Lang.RegisterInline(RoomFurniture.Table, static () => _ = RoomFurniture.All);
#endif
    }
}
