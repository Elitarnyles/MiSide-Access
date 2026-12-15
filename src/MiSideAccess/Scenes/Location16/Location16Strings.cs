#if FULL
namespace MiSideAccess.Scenes.Location16;

internal static class Location16Strings
{
    internal const string Table = "location16";

    internal static readonly Dictionary<string, string> T = new(StringComparer.Ordinal)
    {
        ["room.pokoj"] = "pokój|pokoju|pokojem",

        ["b.enter"] = "Budzisz się z głową na biurku, w swoim pokoju. Rozglądasz się; zegar na półce pokazuje osiemnastą dwadzieścia.",
        ["s.phone"] = "Bierzesz z biurka telefon. Na dole ekranu, wśród innych ikon, jest ikona tej gry z twarzą Mity.",
        ["b.delete"] = "Przytrzymujesz palcem ikonę gry i naciskasz kosz. Ikona się kręci, maleje i znika.",
        ["b.drop"] = "Odkładasz telefon na biurko, ekranem w dół.",
        ["b.slow"] = "Wszystko zwalnia, jakby czas się zatrzymywał.",
        ["b.last"] = "Obraz zastyga. Gra się kończy i przenosi cię do menu.",

        ["f1.wake"] = "Twój pokój. Budzisz się; gra prowadzi postać.",
        ["f1.wait"] = "Twój pokój, osiemnasta dwadzieścia. Trzymasz telefon; gra czeka na klawisz E: {0}.",
        ["f1.wait_plain"] = "Twój pokój, osiemnasta dwadzieścia. Trzymasz telefon; gra czeka na klawisz E.",
        ["f1.delete"] = "Twój pokój. Usuwasz grę z telefonu; gra prowadzi postać.",
        ["f1.slow"] = "Twój pokój. Wszystko zwalnia; za chwilę gra przejdzie do menu.",
        ["pause.note"] = "Ta scena niczego nie zapisuje.",
    };

    public static string Get(string key) => Localization.Lang.Lookup(Table, key, T);

    public static string F(string key, params object[] a)
    {
        string s = Get(key);
        if (s == null) return null;
        try { return string.Format(s, a); } catch { return s; }
    }

    public static RoomInfo Room(string key, string roomKey)
    {
        var p = (Get(key) ?? roomKey).Split('|');
        return new RoomInfo { Key = roomKey, Nominative = p[0], Genitive = p.Length > 1 ? p[1] : p[0], Instrumental = p.Length > 2 ? p[2] : p[0] };
    }
}
#endif
