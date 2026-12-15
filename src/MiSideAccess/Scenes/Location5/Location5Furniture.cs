#if FULL
using MiSideAccess.Scenes.Location4;

namespace MiSideAccess.Scenes.Location5;

internal static class Location5Furniture
{
    internal const string Table = "furn.location5";

    private const string H = Location4Furniture.H;
    private const string B = H + "Bedroom/", M = H + "Main/", K = H + "Kitchen/";

    public const string WardrobeMoved = "House/Bedroom Wardrobe";

    public static IReadOnlyList<(string Path, string Room)> Roots => Location4Furniture.Roots;

    public static readonly IReadOnlyList<FurnitureDef> All = Build();

    private static FurnitureDef Clone(FurnitureDef d) => new()
    {
        Id = d.Id,
        Room = d.Room,
        Path = d.Path,
        Parts = d.Parts.ToArray(),
        Name = d.Name,
        Short = d.Short,
        Describe = d.Describe,
        NameRef = d.NameRef,
        ShortRef = d.ShortRef,
        DescribeRef = d.DescribeRef,
        Min = d.Min,
        Max = d.Max,
        YieldTo = d.YieldTo.ToArray(),
        NeedsSight = d.NeedsSight,
    };

    private static List<FurnitureDef> Build()
    {
        var list = new List<FurnitureDef>();
        foreach (var src in Location4Furniture.All)
        {
            var d = Clone(src);
            switch (d.Id)
            {
                case "sypialnia.dluga_szafka":
                    d.Parts = d.Parts.Where(p => !p.EndsWith("/Recorder", StringComparison.Ordinal)).ToArray();
                    d.Describe = "Pod ścianą z drzwiami, naprzeciw łóżka. Stoi na niej wazon z różami, nad nią półka z książkami, a wyżej zegar.";
                    d.YieldTo = Array.Empty<string>();
                    break;
                case "sypialnia.stolik_karty":
                    d.Name = "Niski stolik";
                    d.Describe = "Kwadratowy, na dywanie, między długą komodą a ławką w nogach łóżka.";
                    d.YieldTo = Array.Empty<string>();
                    break;
                case "sypialnia.lustro":
                    d.Describe = "Wysokie, pod ścianą z oknem, między szafką nocną a szafą.";
                    d.YieldTo = Array.Empty<string>();
                    break;
                case "sypialnia.szafa":
                    d.YieldTo = new[] { "Acts/Interactive Scarf" };
                    break;
                case "salon.komoda":
                    d.Describe = "Między regałem a drzwiami do łazienki. Stoi na niej radio, wyżej półka z rośliną, obok obrazki.";
                    break;
                case "kuchnia.stol":
                    d.Name = "Stół z trzema krzesłami";
                    d.Describe = "Kuchenny, nakryty różowym obrusem, z solniczką, na środku bliższej części kuchni. Wokół trzy krzesła.";
                    d.Parts = d.Parts.Where(p => !p.EndsWith("Kitchen Chair 4", StringComparison.Ordinal)).ToArray();
                    break;
                case "kuchnia.zlew":
                    d.Parts = d.Parts.Where(p => !p.EndsWith("KitchenHeadSetSinkCap", StringComparison.Ordinal)).ToArray();
                    break;
            }
            list.Add(d);
        }
        foreach (var d in list) d.Texts(Table);
        return list;
    }
}
#endif
