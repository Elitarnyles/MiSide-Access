using System.Text;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Screens;
using MiSideAccess.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MiSideAccess.Diagnostics;

public static class Probe
{
    public readonly record struct ScreenText(string Path, string Text, float Y);

    public static string DumpDir => Path.Combine(ModLog.BaseDir, "dumps");

    public static bool DumpCurrentScreen(string reason)
    {
        var sb = new StringBuilder();
        sb.AppendLine("================ MiSide Access: zrzut ekranu ================");
        sb.AppendLine($"powód: {reason}, czas: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

        Section(sb, "stan moda", AppendModState);
        Section(sb, "kontekst", AppendContext);
#if FULL
        if (SceneKind.IsGameplay && !SceneKind.IsCovered && !ScreenTracker.IsPause(ScreenTracker.CurrentId))
        {
            sb.AppendLine("  (pełna gra: scena rozgrywki poza zasięgiem tej wersji, zrzut bez drzewa i tekstów sceny)");
            sb.AppendLine("=============================================================");
            return WriteDump(UiText.RedactCyrillic(sb.ToString()));
        }
#endif
        Section(sb, "telefon", AppendPhone);
        Section(sb, "menu", AppendMenu);
        Section(sb, "lista wyboru", AppendOptionsList);
        Section(sb, "ekran języka", AppendLanguagePicker);
        Section(sb, "teksty na ekranie", AppendTexts);
        Section(sb, "wskaźnik", AppendPointer);
        sb.AppendLine("=============================================================");

#if FULL
        return WriteDump(UiText.RedactCyrillic(sb.ToString()));
    }

    private static bool WriteDump(string text)
    {
        text = Redaction.Apply(text);
#else
        string text = sb.ToString();
#endif
        ModLog.Block("DUMP", text);

        try
        {
            Directory.CreateDirectory(DumpDir);
            string file = Path.Combine(DumpDir, $"dump-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");
            text = ModLog.Private("DUMP", text);
            File.WriteAllText(file, text, new UTF8Encoding(false));
            try
            {
                foreach (var old in new DirectoryInfo(DumpDir).GetFiles("dump-*.txt").OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(20))
                    old.Delete();
            }
            catch { }
            ModLog.Info($"Zrzut zapisany: {file}");
            return true;
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Nie udało się zapisać pliku zrzutu: {ex.Message}");
            return false;
        }
    }

    private static void AppendModState(StringBuilder sb)
    {
        int failing = 0;
        foreach (var (name, failures, lastError) in Core.StepStates())
        {
            if (failures > 0)
            {
                failing++;
                sb.AppendLine($"  krok {name}: {failures} błędów pod rząd, ostatni: {lastError}");
            }
            else if (!string.IsNullOrEmpty(lastError))
            {
                sb.AppendLine($"  krok {name}: działa; wcześniej zawiódł ({lastError})");
            }
        }
        if (failing == 0) sb.AppendLine("  kroki klatki: wszystkie działają");

        sb.AppendLine($"  fokus: {FocusWatcher.DescribeState()}");
        sb.AppendLine($"  kolejka mowy: {Speech.QueueLength}, mowa {(Config.Settings.Enabled.Value ? "włączona" : "wyłączona")}, Prism {(Speech.Ready ? "gotowy" : "niegotowy")}, wyjście {A11y.ScreenReader.CurrentOutputName ?? "brak"}");
        sb.AppendLine($"  menu: Enter czeka na odblokowanie lub obracanie trwa: {MenuInput.HasPending}");

        var history = History.All();
        sb.AppendLine($"  historia: {history.Count} wpisów, ostatnie:");
        for (int i = Math.Max(0, history.Count - 8); i < history.Count; i++)
            sb.AppendLine($"    {i + 1}. {history[i]}");
    }

    private static string Neighbour(ButtonMouseClick b)
    {
        try { return b == null ? "-" : UiText.LogName(UiText.SafeName(b.gameObject)); }
        catch { return "?"; }
    }

    private static void Section(StringBuilder sb, string name, Action<StringBuilder> body)
    {
        sb.AppendLine();
        sb.AppendLine($"---- {name} ----");
        try { body(sb); }
        catch (Exception ex) { sb.AppendLine($"  (sekcja przerwana: {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)})"); }
    }

    private static void AppendContext(StringBuilder sb)
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        bool menuScene = scene.buildIndex <= SceneKind.MenuIndex;
        sb.AppendLine($"  scena: [{scene.buildIndex}] {(menuScene ? scene.name : "(scena rozgrywki)")}");
        sb.AppendLine($"  lokacja: [{SceneKind.BuildIndex}], aktywna scena Unity [{SceneKind.UnityActiveIndex}], wczytanych scen rozgrywki {SceneKind.LoadedGameplayScenes}, wejście {SceneKind.Entry}, etap {SceneKind.EntryLevel}");
        sb.AppendLine($"  ekran moda: {ScreenTracker.CurrentId} (poprzedni {ScreenTracker.PreviousId})");
        sb.AppendLine($"  GlobalGame.Language: {GameRefs.GameLanguage ?? "<null>"}");
        sb.AppendLine($"  GlobalGame.LanguageVoice: \"{GameRefs.GameVoice ?? "<null>"}\"");
        sb.AppendLine($"  GlobalGame.play: {GameRefs.Playing}");
        string loading = null;
        try { loading = GlobalGame.LoadingLevel; } catch { }
        sb.AppendLine($"  GlobalGame.LoadingLevel: {(string.IsNullOrEmpty(loading) ? "(puste)" : "(ustawione, nazwy nie zapisuję)")}");
        sb.AppendLine($"  timeScale: {Time.timeScale}, isFocused: {Application.isFocused}");
        sb.AppendLine($"  zapis Continue istnieje: {GameRefs.SaveExists}");
        sb.AppendLine($"  mowa moda: {(Config.Settings.Enabled.Value ? "włączona" : "wyłączona")}, czytnik: {Speech.DetectedReader ?? "brak"}");
        sb.AppendLine($"  ostatnia wypowiedź: {Speech.LastAnnouncement}");
    }

    private static void AppendPhone(StringBuilder sb)
    {
        sb.AppendLine($"  tryb: {Gameplay.GameplayGate.Mode}");
        if (!SceneKind.IsFirstLocation) { sb.AppendLine("  (poza pierwszą lokacją)"); return; }
        var tm = PhoneRefs.Tama;
        sb.AppendLine($"  ekran: {Phone.PhoneState.Screen}, pokój: {Phone.PhoneState.Room}, monety: {Phone.PhoneModel.Money()}, energia: {Phone.PhoneModel.Energy()}");
        if (tm != null)
        {
            try { sb.AppendLine($"  play={tm.play} showInterface={tm.showInterface} sklep={tm.showButtonShop} minigry={tm.showButtonGames} playMinigame={tm.playMinigame} minigra={UiText.PathOf(tm.minigameNow?.gameObject)}"); } catch { }
        }
        var st = Story.DialogueReader.State();
        sb.AppendLine($"  rozmowa: otwarta={st.Open} wypisuje={st.Typing} kwestia {st.Index + 1} z {st.Count}");
        sb.AppendLine($"  ostatnia kwestia: {Story.DialogueReader.LastLine}");
        sb.AppendLine($"  plansza dnia: {Story.DayCards.LastDay}, na ekranie: {Story.DayCards.Showing}");
        try { var w = PhoneRefs.World; sb.AppendLine($"  cel: indexHint={w?.indexHint} showHint={w?.showHint}"); } catch { }
        Phone.PhoneNav.Refresh();
        var items = Phone.PhoneNav.Items;
        sb.AppendLine($"  pozycje: {items.Count}, kursor: {Phone.PhoneNav.Cursor + 1}");
        foreach (var it in items)
        {
            string detail = null;
            try { detail = it.Detail?.Invoke(); } catch { }
            sb.AppendLine($"    [{it.Group}] {it.Label}{(it.Marked ? ", strzałka gry" : "")} | {detail} | {it.LogName}");
        }
        if (tm != null)
            foreach (var (m, owner) in Phone.PhoneModel.ActiveMarkers(tm))
                sb.AppendLine($"  znacznik: {UiText.PathOf(m)} (właściciel {UiText.PathOf(owner)})");
    }

    private static void AppendMenu(StringBuilder sb)
    {
        var menu = GameRefs.Menu;
        if (menu != null)
        {
            sb.AppendLine($"  Menu.skiped: {menu.skiped}");
            sb.AppendLine($"  Menu.objectLocationLast: {UiText.PathOf(menu.objectLocationLast)}");
        }

        string id = ScreenTracker.CurrentId;
        var bmm = FocusWatcher.ActiveMenuButtons(id);
        if (bmm != null)
        {
            sb.AppendLine($"  ButtonMouseMenu: {UiText.PathOf(bmm.gameObject)}");
            sb.AppendLine($"    keyMove: {bmm.keyMove}");
            sb.AppendLine($"    caseChangeNow: {UiText.PathOf(bmm.caseChangeNow)}");
            sb.AppendLine($"    buttonBack: {(bmm.buttonBack == null ? "<null>" : UiText.PathOf(bmm.buttonBack.gameObject))}");
        }

        var ctx = MenuModel.Build(id);
        if (ctx == null) { sb.AppendLine("  (na tym ekranie nie ma menu)"); return; }

        sb.AppendLine($"  lokacja: {UiText.PathOf(ctx.Location)}");
        sb.AppendLine($"  tytuł: {MenuModel.Title(ctx, out bool ready)} (gotowy: {ready})");
        sb.AppendLine($"  wstecz: {(ctx.Back == null ? "<brak>" : UiText.PathOf(ctx.Back.gameObject))}");
        if (!string.IsNullOrEmpty(ctx.Note)) sb.AppendLine($"  uwaga: {ctx.Note}");

        for (int i = 0; i < ctx.Items.Count; i++)
        {
            var item = ctx.Items[i];
            var go = item.Go;
            var btn = item.Button;
            sb.AppendLine($"  [{i + 1}] {UiText.PathOf(go)}");
            if (btn != null)
            {
                sb.AppendLine($"      active={go.activeInHierarchy} interactable={btn.interactable} lockButton={btn.lockButton} changeNow={btn.changeNow} menuButton==null={btn.menuButton == null}");
                sb.AppendLine($"      sąsiedzi: góra={Neighbour(btn.changeUp)} dół={Neighbour(btn.changeDown)} lewo={Neighbour(btn.changeLeft)} prawo={Neighbour(btn.changeRight)}");
                var methods = ItemReader.ClickMethods(btn);
                if (methods.Count > 0) sb.AppendLine($"      eventClick: {string.Join(", ", methods)}");
            }

            string raw = ItemReader.RawText(item);
            sb.AppendLine($"      tekst surowy: \"{raw}\" -> \"{UiText.NormalizeCase(raw ?? string.Empty)}\"");
            if (item.ListIndex >= 0) sb.AppendLine($"      lista: indeks {item.ListIndex}, value_string \"{item.ListValue}\", buttonText \"{item.ListText}\"");

            var opt = go.GetComponent<MenuCaseOption>();
            if (opt != null)
            {
                sb.AppendLine($"      MenuCaseOption: {opt.option}");
                var slider = opt.slider;
                if (slider != null)
                    sb.AppendLine($"      suwak: min={slider.minValue} max={slider.maxValue} value={slider.value} całkowity={slider.wholeNumbers} textSlider=\"{(opt.textSlider == null ? "<null>" : opt.textSlider.text)}\"");
                if (ItemReader.HasToggle(go, opt))
                {
                    string sprite = "<brak>";
                    try
                    {
                        var img = opt.toggleImg?.GetComponent<UnityEngine.UI.Image>();
                        sprite = img?.sprite == null ? "<null>" : img.sprite.name;
                    }
                    catch { }
                    string y = opt.spriteToggleY == null ? "<null>" : opt.spriteToggleY.name;
                    string n = opt.spriteToggleN == null ? "<null>" : opt.spriteToggleN.name;
                    sb.AppendLine($"      przełącznik: sprite={sprite} (tak={y}, nie={n}) toggleActive={opt.toggleActive} -> {(ItemReader.ToggleOn(go, opt) ? "włączony" : "wyłączony")}");
                }
            }

            var next = go.GetComponent<MenuNextLocation>();
            if (next != null)
                sb.AppendLine($"      MenuNextLocation: next={UiText.LogName(UiText.SafeName(next.nextLocation))} changeCase={UiText.LogName(UiText.SafeName(next.changeCase))}");

            string sentence = ItemReader.Describe(ctx, item, true, out _, extras: true);
            sb.AppendLine($"      mod mówi: {sentence}");
            string label = ItemReader.Label(item, true, out _);
            sb.AppendLine($"      ui.{item.LogName} = {label}");
        }

        foreach (var info in ctx.InfoTexts)
            sb.AppendLine($"  tekst: {UiText.PathOf(info)}");
    }

    private static void AppendOptionsList(StringBuilder sb)
    {
        GameObject root = null;
        var menu = GameRefs.Menu;
        if (menu != null) root = menu.gameObject;
        root ??= GameRefs.PauseObject;
        var list = GameRefs.FindOptionsList(root);
        if (list == null) { sb.AppendLine("  (lista wyboru nieaktywna)"); return; }

        sb.AppendLine($"  {UiText.PathOf(list.gameObject)}");
        sb.AppendLine($"  indexChangeNow: {list.indexChangeNow}");
        var cases = list.casesButton;
        if (cases != null)
            for (int i = 0; i < cases.Count; i++)
                sb.AppendLine($"  casesButton[{i}]: buttonText=\"{cases[i]?.buttonText}\" value_string=\"{cases[i]?.value_string}\" value_int={cases[i]?.value_int}");
        var now = list.buttonsNow;
        sb.AppendLine($"  buttonsNow: {now?.Count ?? 0}");
        sb.AppendLine($"  wartość wiersza, z którego otwarto listę: {ItemReader.ListOriginValue}");
    }

    private static void AppendLanguagePicker(StringBuilder sb)
    {
        var picker = GameRefs.LanguagePicker;
        if (picker == null) { sb.AppendLine("  (ekran języka nieaktywny)"); return; }

        var langs = picker.languages;
        var cases = picker.caseLangauge;
        sb.AppendLine($"  languages: {langs?.Length ?? 0}, caseLangauge: {cases?.Count ?? 0}");
        if (cases != null)
        {
            for (int i = 0; i < cases.Count; i++)
            {
                var go = cases[i];
                var btn = go?.GetComponent<ChangeLanguageStartButton>();
                int idx = btn?.index ?? -1;
                string folder = langs != null && idx >= 0 && idx < langs.Length ? langs[idx] : "<poza tablicą>";
                string text = UiText.ChildText(go, "Text");
                sb.AppendLine($"  język {i + 1}: index={idx} typeButton={btn?.typeButton} folder=\"{folder}\" polski=\"{LanguageNames.SpeakLanguage(folder, text)}\"");
            }
        }

        var voices = picker.voices;
        var vcases = picker.caseVoice;
        sb.AppendLine($"  voices: {voices?.Length ?? 0}, caseVoice: {vcases?.Count ?? 0}");
        if (voices != null)
            for (int i = 0; i < voices.Length; i++) sb.AppendLine($"  voices[{i}] = \"{voices[i]}\"");
        if (vcases != null)
        {
            for (int i = 0; i < vcases.Count; i++)
            {
                var go = vcases[i];
                var btn = go?.GetComponent<ChangeLanguageStartButton>();
                int idx = btn?.index ?? -1;
                string folder = voices != null && idx >= 0 && idx < voices.Length ? voices[idx] : "";
                string text = UiText.ChildText(go, "Text");
                sb.AppendLine($"  głos {i + 1}: index={idx} typeButton={btn?.typeButton} folder=\"{folder}\" tekst=\"{text}\" polski=\"{LanguageNames.SpeakVoice(folder, text)}\"");
            }
        }

        var apply = picker.transform.Find("Button Apply");
        sb.AppendLine($"  Button Apply: {(apply == null ? "<brak>" : "jest, typeButton=" + apply.GetComponent<ChangeLanguageStartButton>()?.typeButton)}");
    }

    public static List<ScreenText> ActiveTexts(int max)
    {
        var list = new List<ScreenText>();
        try
        {
            var all = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Text>();
            foreach (var t in all)
            {
                if (t == null || !t.isActiveAndEnabled) continue;
                string s = UiText.Collapse(t.text);
                if (s.Length == 0) continue;
                float y = 0f;
                try { y = t.rectTransform.position.y; } catch { }
                list.Add(new ScreenText(UiText.PathOf(t.gameObject), s, y));
            }
        }
        catch { }
        return list.OrderByDescending(x => x.Y).Take(max).ToList();
    }

    private static void AppendTexts(StringBuilder sb)
    {
        var texts = ActiveTexts(300);

        if (SceneKind.IsGameplay)
        {
            texts = texts.Where(t => t.Path.Contains("FastMenu/")
                                  && !t.Path.Contains("/FrameHint")
                                  && !t.Path.Contains("/Scroll View Dialogue")).ToList();
            sb.AppendLine("  (rozgrywka: tylko napisy menu pauzy)");
        }

        sb.AppendLine($"  {texts.Count} napisów");
        foreach (var t in texts)
            sb.AppendLine($"  y={t.Y:F0} {t.Path}: \"{t.Text}\"");
    }

    private static void AppendPointer(StringBuilder sb)
    {
        var es = EventSystem.current;
        sb.AppendLine($"  EventSystem.currentSelectedGameObject: {(es == null ? "<brak EventSystem>" : UiText.PathOf(es.currentSelectedGameObject))}");
        sb.AppendLine($"  {CursorPark.DescribeUnderCursor()}");
        sb.AppendLine($"  ostatnie odsunięcie kursora: {CursorPark.LastResult}");
    }
}
