using System.Text;
using Il2Cpp;
using Il2CppInterop.Runtime;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Screens;
using MiSideAccess.UI;

namespace MiSideAccess.Diagnostics;

public static class SelfTest
{
    private static readonly List<string> Failures = new();

    public static string Run(string reason)
    {
        Failures.Clear();
        var sb = new StringBuilder();
        sb.AppendLine("################ MiSide Access: autotest ################");
        sb.AppendLine($"powód: {reason}, ekran moda: {ScreenTracker.CurrentId}");

        Section(sb, "mowa i log", CheckSpeech);
        Section(sb, "obróbka tekstu", CheckText);
        Section(sb, "typy gry", CheckTypes);
        Section(sb, "klawisze", CheckKeys);
        Section(sb, "ekran", CheckScreen);

        sb.AppendLine("---- werdykt ----");
        if (Failures.Count == 0) sb.AppendLine("  wszystko w porządku");
        else
        {
            sb.AppendLine($"  problemów: {Failures.Count}");
            foreach (string f in Failures) sb.AppendLine($"    FAIL  {f}");
        }
        sb.AppendLine("#########################################################");
        ModLog.Block("SELFTEST", sb.ToString());

        return Failures.Count == 0
            ? Strings.T("msg.selftest_ok")
            : Strings.T("msg.selftest_fail", Strings.Count(Failures.Count, "msg.selftest_problem_forms"));
    }

    private static void Section(StringBuilder sb, string name, Action<StringBuilder> body)
    {
        sb.AppendLine($"---- {name} ----");
        try { body(sb); }
        catch (Exception ex)
        {
            Fail($"{name}: sekcja przerwana wyjątkiem {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}");
            sb.AppendLine($"  WYJĄTEK {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}");
        }
    }

    private static void Fail(string text) => Failures.Add(text);

    private static void Check(StringBuilder sb, bool ok, string what)
    {
        sb.AppendLine($"  {(ok ? "ok  " : "FAIL")} {what}");
        if (!ok) Fail(what);
    }

    private static void CheckSpeech(StringBuilder sb)
    {
        Check(sb, ScreenReader.Available, $"prism.dll wczytany{(ScreenReader.LoadError == null ? "" : ": " + ScreenReader.LoadError)}");
        string reader = ScreenReader.Available ? ScreenReader.DetectScreenReader() : string.Empty;
        Check(sb, !string.IsNullOrEmpty(reader) || Settings.AllowSapi.Value, $"czytnik ekranu: {(string.IsNullOrEmpty(reader) ? "brak" : reader)}");
        Check(sb, ModLog.CanWrite, $"log moda zapisywalny: {ModLog.FilePath}");
        sb.AppendLine($"  mowa moda: {(Settings.Enabled.Value ? "włączona" : "wyłączona")}");
    }

    private static void CheckText(StringBuilder sb)
    {
        bool ok = UiText.SelfCheck(out string detail);
        Check(sb, ok, $"NormalizeCase i SpeakRatio: {detail}");

        string slider = null;
        bool sliderOk;
        try
        {
            slider = Math.Round(0.756f, 2).ToString(System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
            sliderOk = slider == "0,76";
        }
        catch { sliderOk = false; }
        Check(sb, sliderOk, $"liczba z przecinkiem dla suwaka: \"{slider}\"");

        sb.AppendLine($"  język gry pisany cyrylicą: {GameRefs.LanguageUsesCyrillic}");

        var meterCases = new (float Meters, string Expected)[]
        {
            (2.4f, $"2{Lang.Decimal}4 {Strings.T("unit.meter_fraction")}"),
            (1f, Strings.Count(1, "unit.meter_forms")),
            (3f, Strings.Count(3, "unit.meter_forms")),
            (12.3f, Strings.Count(12, "unit.meter_forms")),
            (0.5f, $"0{Lang.Decimal}5 {Strings.T("unit.meter_fraction")}"),
            (22f, Strings.Count(22, "unit.meter_forms")),
        };
        foreach (var (m, expected) in meterCases)
        {
            string got = Strings.Meters(m);
            Check(sb, got == expected, $"odległość {m.ToString(System.Globalization.CultureInfo.InvariantCulture)}: \"{got}\", oczekiwano \"{expected}\"");
        }

        string shop = null;
        try { shop = GlobalLanguage.GetString("Location 1", 0); } catch { }
        sb.AppendLine($"  GlobalLanguage.GetString(\"Location 1\", 0): \"{shop}\"");
        if (string.Equals(GameRefs.GameLanguage, "Polish", StringComparison.OrdinalIgnoreCase))
            Check(sb, shop == "Sklep", "etykieta sklepu z pliku gry po polsku");

        string clean = Story.DialogueReader.Clean("Ok <3 tak >.< i :) nie mogę(");
        sb.AppendLine($"  uśmieszki: \"{clean}\"");
        if (Settings.ReplaceEmoticons.Value)
            Check(sb, !clean.Contains('<') && !clean.Contains('>') && clean.EndsWith(Strings.T("emo.sad")), "uśmieszki zamienione, tekst po znaku < nie ginie");
    }

    private static void CheckTypes(StringBuilder sb)
    {
        void Type<T>(string name) where T : Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase
        {
            bool ok;
            try { ok = Il2CppType.Of<T>() != null; }
            catch { ok = false; }
            Check(sb, ok, $"typ {name}");
        }

        Type<Il2Cpp.Menu>("Menu");
        Type<ButtonMouseMenu>("ButtonMouseMenu");
        Type<ButtonMouseClick>("ButtonMouseClick");
        Type<MenuLocation>("MenuLocation");
        Type<MenuCaseOption>("MenuCaseOption");
        Type<MenuNextLocation>("MenuNextLocation");
        Type<Interface_ChangeScreenButton>("Interface_ChangeScreenButton");
        Type<ChangeLanguageStart>("ChangeLanguageStart");
        Type<ChangeLanguageStartButton>("ChangeLanguageStartButton");
        Type<SceneLoading>("SceneLoading");
        Type<GameController>("GameController");
        Type<InterfaceFastMenu>("InterfaceFastMenu");
        Type<Tamagotchi_Main>("Tamagotchi_Main");
        Type<Tamagotchi_Dialogue>("Tamagotchi_Dialogue");
        Type<Tamagotchi_BuyCase>("Tamagotchi_BuyCase");
        Type<Tamagotchi_MiniGameCase>("Tamagotchi_MiniGameCase");
        Type<Trigger_MouseClick>("Trigger_MouseClick");
        Type<InputKeyboard_Main>("InputKeyboard_Main");
        Type<TamagotchiGame_Cooking>("TamagotchiGame_Cooking");
        Type<TamagotchiGame_Cartridge>("TamagotchiGame_Cartridge");
        Type<TamagotchiGame_Chip>("TamagotchiGame_Chip");
        Type<TamagotchiGame_Sorting>("TamagotchiGame_Sorting");
        Type<TamagotchiGame_HelpTrash>("TamagotchiGame_HelpTrash");
        Type<World>("World");
        Type<Location1Main>("Location1Main");

        string lang = null;
        bool ok = true;
        try { lang = GlobalGame.Language; } catch { ok = false; }
        Check(sb, ok, $"odczyt GlobalGame.Language: \"{lang}\"");
    }

    private static void CheckKeys(StringBuilder sb)
    {
        var all = new (string Name, UnityEngine.KeyCode Key)[]
        {
            ("pomoc", Input.Keys.Help), ("F1", Input.Keys.Info1), ("F2", Input.Keys.Info2), ("F3", Input.Keys.Info3), ("F4", Input.Keys.Info4),
            ("zrzut", Input.Keys.Dump), ("autotest", Input.Keys.SelfTestKey),
            ("historia wstecz", Input.Keys.HistoryBack), ("historia naprzód", Input.Keys.HistoryForward),
            ("mowa", Input.Keys.ToggleSpeech), ("cisza", Input.Keys.Silence),
            ("wstecz", Input.Keys.Back), ("wartość domyślna", Input.Keys.ResetDefault),
        };
        foreach (var (name, key) in all)
            Check(sb, key != UnityEngine.KeyCode.None, $"klawisz {name}: {key}");
    }

    private static void CheckScreen(StringBuilder sb)
    {
        string id = ScreenTracker.CurrentId;
        sb.AppendLine($"  ekran: {id}");

        if (id == "language") { CheckLanguage(sb); return; }
        if (!ScreenTracker.IsMenuLike(id)) { sb.AppendLine("  (na tym ekranie nie ma czego sprawdzać)"); return; }

        var ctx = MenuModel.Build(id);
        Check(sb, ctx != null, "model menu zbudowany");
        if (ctx == null) return;

        Check(sb, ctx.Bmm != null, "ButtonMouseMenu znaleziony");
        if (ctx.Bmm != null)
        {
            Check(sb, !ctx.Bmm.keyMove, "keyMove wyłączone (strzałki i Enter należą do moda)");
            var cur = ctx.Bmm.caseChangeNow;
            Check(sb, cur != null && ctx.IndexOf(cur.Pointer) >= 0, $"zaznaczenie wskazuje pozycję z listy: {UiText.PathOf(cur)}");
        }

        Check(sb, ctx.Items.Count > 0, $"pozycji: {ctx.Items.Count}");
        foreach (var item in ctx.Items)
        {
            string raw = ItemReader.RawText(item);
            string label = ItemReader.Label(item, true, out _);
            bool allCaps = label.Length > 2 && label.Any(char.IsUpper) && !label.Any(char.IsLower);
            bool bad = UiText.IsPrefabPlaceholder(label) || label.Contains("???") || allCaps;
            Check(sb, !bad, $"etykieta {item.LogName}: \"{label}\" (surowo \"{raw}\")");
        }
    }

    private static void CheckLanguage(StringBuilder sb)
    {
        var picker = GameRefs.LanguagePicker;
        Check(sb, picker != null, "ChangeLanguageStart aktywny");
        if (picker == null) return;

        int langs = picker.languages?.Length ?? 0;
        int cases = picker.caseLangauge?.Count ?? 0;
        Check(sb, langs == cases && langs > 0, $"języki: languages={langs}, caseLangauge={cases}");

        var langArr = picker.languages;
        if (langArr != null)
            for (int i = 0; i < langArr.Length; i++)
                Check(sb, LanguageNames.LanguageFromFolder(langArr[i]) != null, $"polska nazwa dla \"{langArr[i]}\"");

        Check(sb, picker.transform.Find("Button Apply") != null, "przycisk Kontynuuj (Button Apply) znaleziony");
        sb.AppendLine($"  głosy: voices={picker.voices?.Length ?? 0}, caseVoice={picker.caseVoice?.Count ?? 0}");
    }
}
