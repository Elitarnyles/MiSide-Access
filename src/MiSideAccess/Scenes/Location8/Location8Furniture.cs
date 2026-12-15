#if FULL
namespace MiSideAccess.Scenes.Location8;

internal static class Location8Furniture
{
    internal const string Table = "furn.location8";

    private const string Start = "House/Room Start/InfinityRoom/Decorations/";
    private const string Loop = "House/Room Infinity/InfinityRoom/Decorations/";

    public static readonly List<(string Path, string Room)> Roots = new()
    {
        (Start.TrimEnd('/'), "korytarz"),
        (Loop.TrimEnd('/'), "pokoj"),
    };

    public static readonly List<FurnitureDef> All = Build();

    private static List<FurnitureDef> Build()
    {
        var list = new List<FurnitureDef>();
        foreach (var (root, room) in new[] { (Start, "korytarz"), (Loop, "pokoj") })
        {
            bool start = room == "korytarz";
            list.Add(F(root, room, "dywan", "LongCarpet", "Długi dywan", "dywan", start ? "Długi dywan wzdłuż korytarza; przy drzwiach krótsze dywaniki." : "Długi dywan przez cały pokój; przy drzwiach krótsze dywaniki.", "ShortCarpets", "ShortCarpets 2"));
            list.Add(F(root, room, "zegar_stojacy", "LongClocks", "Zegar stojący", "zegar stojący", "Wysoki biały zegar z wahadłem, na nim doniczka z fioletowymi kwiatami; przy zakręcie."));
            list.Add(F(root, room, "szafka", "Tumb", "Szafka z drobiazgami", "szafka",
                start ? "Niska biała szafka z szufladami; na niej lampka, przenośny telewizor, budzik, książki, kostka Rubika i kosmetyki." : "Niska biała szafka z szufladami; na niej lampka, przenośny telewizor, książki, kostka Rubika i kosmetyki.",
                start ? new[] { "TumbLamp", "Books", "AlarmClock", "CubicRubic", "MakeUp 1", "MakeUp 2", "Box 1", "PenBucket", "@House/Room Start/PortativeMonitor" }
                      : new[] { "TumbLamp", "Books", "CubicRubic", "MakeUp 1", "MakeUp 2", "Box 1", "PenBucket" }));
            list.Add(F(root, room, "zegar_scienny", "TableClocks", "Zegar na ścianie", "zegar na ścianie", "Okrągły zegar z wahadłem na ścianie nad szafką."));
            list.Add(F(root, room, "taborety", "Stool 1", "Taborety", "taborety", "Dwa taborety pod ścianą.", "Stool 2"));
            list.Add(F(root, room, "stoliki", "FlowerTable 1", "Stoliki z różami", "stoliki z różami", "Dwa małe stoliki z różami w wazonach.", "FlowerTable 2", "Roses 1", "Roses 2"));
            list.Add(F(root, room, "zegar_cyfrowy", "DigitalClock", "Zegar cyfrowy", "zegar cyfrowy", "Mały zegar cyfrowy na stoliku przy drzwiach."));
            list.Add(F(root, room, "rosliny", "Plant 1", "Rośliny", "rośliny", "Rośliny w doniczkach.", "Plant 4", "ShelvesPlant 1"));
            list.Add(F(root, room, "obrazy", "Pictures", "Obrazy", "obrazy", "Obrazy na ścianach.", "Pictures 2"));
            list.Add(F(root, room, "lampy", "Lum 1", "Lampy i żyrandole", "lampy", "Lampy na ścianach i żyrandole pod sufitem.", "Lum 2", "Lum 3", "Lum 4", "Lum 5", "Lustre 1", "Lustre 2"));
        }
        return list;
    }

    private static FurnitureDef F(string root, string room, string id, string path, string name, string shortName, string describe, params string[] parts) => new FurnitureDef
    {
        Id = room + "." + id,
        Room = room,
        Path = root + path,
        Parts = parts.Select(p => p.StartsWith("@", StringComparison.Ordinal) ? p.Substring(1) : root + p).ToArray(),
        Name = name,
        Short = shortName,
        Describe = describe,
    }.Texts(Table);
}
#endif
