#if FULL
namespace MiSideAccess.Scenes.Location13;

internal static class Location13Furniture
{
    internal const string Table = "furn.location13";

    private const string R = "World/CoreRoom/Core/Passage Room/Room/";

    public static readonly IReadOnlyList<FurnitureDef> All = new List<FurnitureDef>
    {
        F("szafa", "Bedroom Wardrobe", "Szafa", "szafa", "Wysoka, dwudrzwiowa, po lewej od drzwi, patrząc na nie z pokoju."),
        F("roslina", "Plant 6", "Wysoka roślina w rogu", "wysoka roślina", "W doniczce, między szafą a drzwiami."),
        F("lustro", "Bedroom Mirror", "Lustro stojące", "lustro stojące", "Wysokie, oparte o ścianę między drzwiami a kanapą."),
        F("kanistry", "Canister 2 (1)", "Kanistry", "kanistry", "Dwa niebieskie, a na nich czerwona skrzynka z narzędziami; między kanapą a wejściem do rdzenia.", "Canister 2", "ToolCase"),
        F("kosz", "BedroomBasket", "Kosz przy szafie", "kosz", "Wysoki, na podłodze, między szafą a wejściem do rdzenia."),
    };

    private static FurnitureDef F(string id, string path, string name, string shortName, string describe, params string[] parts) => new FurnitureDef
    {
        Id = Location13Profile.RoomMain + "." + id,
        Room = Location13Profile.RoomMain,
        Path = R + path,
        Name = name,
        Short = shortName,
        Describe = describe,
        Parts = parts.Select(p => R + p).ToArray(),
    }.Texts(Table);
}
#endif
