#if FULL
namespace MiSideAccess.Scenes.Location9;

internal static class Location9Furniture
{
    internal const string Table = "furn.location9";

    private const string Room = "pokoj";
    private const string F = "World/Room/Furniture/";
    private const string W = "World/Room/Wall/";
    private const string B = "World/Room/Build/";

    public static readonly List<(string Path, string Room)> Roots = new() { (F.TrimEnd('/'), Room) };

    public static readonly List<FurnitureDef> All = new()
    {
        D("stol", B + "Table", "Stół z fabryczką", "stół z fabryczką",
            "Duży stół z miniaturową fabryczką: piec, rura, prasa i przyciski, a obok różowy pokoik dla lalek z malutkimi meblami. Stół stoi w dziurze wydartej w ścianie i podłodze; za nim gładka szara ściana z lampami. Nad stołem półka z drobiazgami, pod stołem niebieskie kable.",
            B + "DeskAndStuff", B + "Wires", B + "EnginePress", B + "Kapcha"),
        D("kanapa", F + "CornerSofa", "Narożna kanapa", "kanapa", "Narożna kanapa pod ścianą."),
        D("taboret_kaktus", F + "Kitchen Stool 2", "Taboret z kaktusem", "taboret z kaktusem", "Wysoki taboret; na siedzisku kaktus w doniczce."),
        D("taboret", F + "Kitchen Stool 3", "Taboret", "taboret", "Wysoki taboret."),
        D("rosliny", F + "Plant 1", "Rośliny w donicach", "rośliny", "Dwie duże rośliny w donicach, w rogach pokoju.", F + "Plant 2"),
        D("szafka", F + "PlinthTable", "Niska szafka z lampką", "szafka z lampką", "Niska szafka pod ścianą; na niej mała lampka.", F + "LittleLamp 1"),
        D("kij", F + "BrokenBat", "Złamany kij", "złamany kij", "Złamany kij bejsbolowy na podłodze, w dwóch kawałkach.", F + "BrokenBatSecPart"),
        D("okna", W + "Window 1", "Okna wysoko", "okna", "Duże okna w kratkę wysoko pod sufitem; wpada przez nie różowawe światło.", W + "Window 2"),
    };

    private static FurnitureDef D(string id, string path, string name, string shortName, string describe, params string[] parts) => new FurnitureDef
    {
        Id = Room + "." + id,
        Room = Room,
        Path = path,
        Parts = parts,
        Name = name,
        Short = shortName,
        Describe = describe,
    }.Texts(Table);
}
#endif
