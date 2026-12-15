#if FULL
using System.Text.RegularExpressions;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Screens.Full;

public static class FullMenu
{
    private static IntPtr _keyMoveBmm;

    public static int KeyMoveCleared { get; private set; }

    public static void KeyMoveTick()
    {
        if (!SceneKind.IsMenu) return;
        var bmm = GameRefs.MenuButtons;
        if (bmm == null) return;
        bool on;
        try { on = bmm.keyMove; } catch { return; }
        if (!on) return;
        try { bmm.keyMove = false; } catch (Exception ex) { ModLog.Call("ButtonMouseMenu.keyMove = false", ex); return; }
        KeyMoveCleared++;
        if (bmm.Pointer != _keyMoveBmm)
        {
            _keyMoveBmm = bmm.Pointer;
            ModLog.Line("MENU-KEYS", $"keyMove gry w menu wyłączone (było włączone, {KeyMoveCleared}. raz w tym uruchomieniu): strzałki w górę i w dół oraz Enter prowadzi mod, jak w demie; Escape i strzałki w lewo i w prawo zostają przy grze");
        }
    }

    private static IntPtr _keyMovePause;

    public static int PauseKeyMoveCleared { get; private set; }

    public static void PauseKeyMoveTick(ButtonMouseMenu bmm)
    {
        if (bmm == null || !Settings.PauseArrows.Value) return;
        bool on;
        try { on = bmm.keyMove; } catch { return; }
        if (!on) return;
        try { bmm.keyMove = false; } catch (Exception ex) { ModLog.Call("ButtonMouseMenu.keyMove = false (pauza)", ex); return; }
        PauseKeyMoveCleared++;
        if (bmm.Pointer != _keyMovePause)
        {
            _keyMovePause = bmm.Pointer;
            ModLog.Line("MENU-KEYS", $"keyMove gry w pauzie wyłączone ({PauseKeyMoveCleared}. raz w tym uruchomieniu): strzałki w górę i w dół oraz Enter prowadzi mod, jak w pauzie dema; Escape i strzałki w lewo i w prawo zostają przy grze");
        }
    }

    private static ButtonMouseMenu ShiftMenu(string id)
    {
        if (SceneKind.IsMenu && ScreenTracker.IsMenuLike(id)) return GameRefs.MenuButtons;
        if (SceneKind.IsGameplay && ScreenTracker.IsMenuLike(id)) return FocusWatcher.ActiveMenuButtons(id);
        return null;
    }

    private const float SliderSteps = 20f;

    private const int ShiftMultiplier = 4;

    private static readonly HashSet<string> StepLogged = new(StringComparer.Ordinal);

    private static float GameStep(MenuCaseOption opt, UnityEngine.UI.Slider s)
    {
        try { return opt.sliderFloat ? opt.inputSlide : 1f; }
        catch { return 1f; }
    }

    public static void SliderStepTick(ButtonMouseMenu bmm)
    {
        if (bmm == null) return;
        GameObject cur = null;
        try { cur = bmm.caseChangeNow; } catch { return; }
        if (cur == null) return;
        MenuCaseOption opt = null;
        UnityEngine.UI.Slider s = null;
        try { opt = cur.GetComponent<MenuCaseOption>(); s = opt?.slider; } catch { return; }
        if (s == null) return;
        try
        {
            if (!opt.sliderFloat) return;
            float want = s.wholeNumbers ? 1f : (s.maxValue - s.minValue) / SliderSteps;
            float had = opt.inputSlide;
            if (Math.Abs(had - want) < 1e-6f) return;
            opt.inputSlide = want;
            string name = UiText.LogName(UiText.SafeName(cur));
            if (StepLogged.Add(name))
                ModLog.Line("SLIDER-STEP", $"{name}: krok gry {F(had)} -> {F(want)} (zakres {F(s.minValue)}–{F(s.maxValue)}, {(s.wholeNumbers ? "wartości całkowite" : "jedna dwudziesta zakresu")})");
        }
        catch (Exception ex) { ModLog.Call("MenuCaseOption.inputSlide", ex); }
    }

    private static IntPtr _shiftSlider;
    private static float _shiftValue = float.NaN;

    public static int ShiftSteps { get; private set; }

    public static void LateSliderShift()
    {
        var bmm = ShiftMenu(ScreenTracker.CurrentId);
        if (bmm == null) { _shiftSlider = IntPtr.Zero; return; }
        GameObject cur = null;
        MenuCaseOption opt = null;
        UnityEngine.UI.Slider s = null;
        try { cur = bmm?.caseChangeNow; opt = cur?.GetComponent<MenuCaseOption>(); s = opt?.slider; } catch { }
        if (s == null) { _shiftSlider = IntPtr.Zero; _shiftValue = float.NaN; return; }

        float v;
        try { v = s.value; } catch { return; }
        int dir = Keys.Pressed(KeyCode.LeftArrow) ? -1 : Keys.Pressed(KeyCode.RightArrow) ? +1 : 0;
        if (dir != 0 && s.Pointer == _shiftSlider && !float.IsNaN(_shiftValue))
        {
            float step = Math.Max(GameStep(opt, s), 1e-4f);
            if (Keys.ShiftHeld)
            {
                try
                {
                    float min = s.minValue, max = s.maxValue;
                    float target = Math.Clamp(_shiftValue + dir * ShiftMultiplier * step, min, max);
                    if (s.wholeNumbers) target = (float)Math.Round(target);
                    if (Math.Abs(v - target) > step * 0.01f)
                    {
                        s.value = target;
                        ShiftSteps++;
                        ModLog.Call($"Slider.value ze Shiftem {F(_shiftValue)} -> {F(target)} (gra przesunęła do {F(v)})");
                        v = s.value;
                    }
                }
                catch (Exception ex) { ModLog.Call("Slider.value ze Shiftem", ex); }
            }
            if (Math.Abs(v - _shiftValue) < step * 0.01f)
            {
                FocusWatcher.Reannounce();
            }
        }
        _shiftSlider = s.Pointer;
        _shiftValue = v;
    }

    private static string F(float f) => f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private const string CardIconSprite = "CartidgeDescription";

    private static readonly Regex Link = new(@"\s*-?\s*https?://\S+", RegexOptions.Compiled);

    public static bool IsGalleryItem(ButtonMouseClick btn) =>
        btn != null && ItemReader.ClickMethods(btn).Contains("OpenPersonage");

    private static MenuPersonage Personage()
    {
        try { return GameRefs.Menu?.GetComponent<MenuPersonage>(); } catch { return null; }
    }

    public static string CardText() => Card(out _, out _);

    public static string CardName() { Card(out string n, out _); return n; }

    public static GameObject CardObject()
    {
        if (CardText() == null) return null;
        try { return Personage()?.imageBackground?.gameObject; } catch { return null; }
    }

    internal static string Card(out string name, out bool cartridgeIcon)
    {
        name = null;
        cartridgeIcon = false;
        if (!SceneKind.IsMenu) return null;
        var mp = Personage();
        if (mp == null) return null;
        try
        {
            if (mp.closeAlphaDescription) return null;
            var bg = mp.imageBackground;
            if (bg == null || !bg.gameObject.activeInHierarchy) return null;
            name = CardPart(mp.textName?.text);
            if (name != null) name = UiText.SpeakRatio(name);
            string desc = CardPart(mp.textDescription?.text);
            try
            {
                var icon = mp.iconDescription;
                cartridgeIcon = icon != null && icon.gameObject.activeInHierarchy && icon.sprite != null && icon.sprite.name == CardIconSprite;
            }
            catch { }
            if (name == null && desc == null) return null;
            if (desc != null) Redaction.Register(desc);
            string all = Questions.Sentences(new[] { name, desc }.Where(s => s != null));
            Redaction.Register(all);
            return all;
        }
        catch { name = null; cartridgeIcon = false; return null; }
    }

    private static string CardPart(string raw)
    {
        string s = UiText.Collapse(Link.Replace(raw ?? string.Empty, " "));
        if (s.Length == 0 || s == "NAME" || s == "TEXT" || s == "Description") return null;
        if (UiText.IsPrefabPlaceholder(s) || UiText.IsMissingTranslation(s)) return null;
        return UiText.NormalizeCase(s);
    }

    internal static bool CardJustWritten()
    {
        var mp = Personage();
        if (mp == null) return false;
        try
        {
            var t = mp.textName;
            return t != null && t.color.a < 0.05f;
        }
        catch { return false; }
    }

    internal static bool SameName(string label, string cardName) =>
        !string.IsNullOrEmpty(label) && !string.IsNullOrEmpty(cardName)
        && string.Equals(label.Trim().TrimEnd('.'), cardName.Trim().TrimEnd('.'), StringComparison.OrdinalIgnoreCase);

    public static string DetailsFor(GameObject item)
    {
        if (item == null || !SceneKind.IsMenu) return null;
        ButtonMouseClick btn = null;
        try { btn = item.GetComponent<ButtonMouseClick>(); } catch { }
        if (!IsGalleryItem(btn)) return null;
        string text = Card(out string name, out _);
        if (text == null || name == null) return null;
        string label = ItemReader.Label(new MenuItem { Go = item, Button = btn }, true, out _);
        return SameName(label, name) ? text : null;
    }

    public static string CardForWholeScreen()
    {
        string card = Card(out _, out bool icon);
        if (card == null) return null;
        var parts = new List<string> { Strings.T("f3.card", card) };
        if (icon) parts.Add(Strings.T("f3.card_icon"));
        return Questions.Sentences(parts);
    }

    public static int DetailsRead { get; private set; }

    public static void SayDetails(GameObject cur)
    {
        string text = DetailsFor(cur);
        if (text == null) return;
        DetailsRead++;
        Speech.SayVerbatim(text, "details");
        ModLog.Line("DETAILS", $"karta kasety przeczytana na żądanie ({DetailsRead}. raz), {Redaction.Placeholder(text)}");
    }

    private static string _notesScreen;
    private static bool _addonSaid;
    private static bool _descriptionSaid;

    public static int DescriptionsSaid { get; private set; }

    public static void NotesTick()
    {
        string id = ScreenTracker.CurrentId;
        if (id != _notesScreen)
        {
            _notesScreen = id;
            _addonSaid = false;
            _descriptionSaid = false;
        }
        if (!SceneKind.IsMenu || !ScreenTracker.IsMenuLike(id)) return;
        if (FocusWatcher.WaitingForLabel || ScreenTracker.HasPendingPrefix || FocusWatcher.LastAnnounced == IntPtr.Zero) return;
        if (Time.frameCount % 5 != 0) return;

        var ctx = MenuModel.Build(id);
        if (ctx == null) return;

        if (ctx.IsOptionsList && !_addonSaid)
        {
            var addon = ctx.Location.transform.Find("TextAddon");
            string t = null;
            try { if (addon != null && addon.gameObject.activeInHierarchy) t = UiText.Collapse(UiText.OwnText(addon.gameObject)); } catch { }
            if (!string.IsNullOrEmpty(t) && !UiText.IsPrefabPlaceholder(t) && !UiText.IsMissingTranslation(t))
            {
                _addonSaid = true;
                Speech.Say(UiText.NormalizeCase(t), interrupt: false, context: "lang-note");
                ModLog.Line("LANG-NOTE", "napis o tłumaczeniu fanów na liście wyboru powiedziany (raz na otwarcie listy)");
            }
        }

        if (ctx.Description != null && !_descriptionSaid)
        {
            string d = DescriptionText(ctx.Description);
            if (d != null)
            {
                _descriptionSaid = true;
                DescriptionsSaid++;
                Speech.Say(d, interrupt: false, context: "details");
                ModLog.Line("DETAILS", $"opis na ekranie oglądania powiedziany sam, {Redaction.Placeholder(d)}");
            }
        }
    }

    public static string DescriptionText(GameObject block)
    {
        if (block == null) return null;
        try
        {
            var parts = new List<string>();
            foreach (var t in block.GetComponentsInChildren<UnityEngine.UI.Text>(false))
            {
                string s = UiText.Collapse(t?.text ?? string.Empty);
                if (s.Length == 0 || UiText.IsPrefabPlaceholder(s) || UiText.IsMissingTranslation(s)) continue;
                parts.Add(UiText.NormalizeCase(s));
            }
            if (parts.Count == 0) return null;
            string all = Questions.Sentences(parts);
            Redaction.Register(all);
            return all;
        }
        catch { return null; }
    }
}
#endif
