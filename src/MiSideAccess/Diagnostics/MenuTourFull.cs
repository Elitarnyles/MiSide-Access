#if FULL
using System.Text;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.Screens;
using MiSideAccess.Screens.Full;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class MenuTourFull
{
    private enum St { Wait, Done }

    private sealed class Step
    {
        public string Name;
        public Func<St> Run;
        public bool Settle = true;
        public float Timeout = 45f;
        public Action OnTimeout;
        public bool Soft;
    }

    private const float ArrowGap = 0.4f;
    private const float QuestionGap = 1.1f;
    private const string MainId = "loc:Location Menu";

    private static readonly List<Step> Plan = new();
    private static int _i;
    private static float _stepAt = -1f, _nextAt;
    private static int _count;
    private static bool _built, _done, _finishing;
    private static float _quitAt = -1f;
    private static int _run = 1;

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    private static int _checksOk, _checksFail;

    private static void C(bool ok, string what)
    {
        if (ok) _checksOk++; else _checksFail++;
        Log("TEST-CHECK", (ok ? "ok   " : "FAIL ") + what);
    }

    private static bool _observed;
    private static int _firstStartAtBoot = -1;
    private static bool _sawLanguage;
    private static int _menuLoadingSeen;
    private static string _lastScreen;
    private static float _gameplayAt = -1f;
    private static int _bootEntries = -1, _bootGameEntries = -1;
    private static readonly HashSet<string> PauseScreens = new(StringComparer.Ordinal);

    private static void Observe()
    {
        if (!_observed)
        {
            _observed = true;
            try { _firstStartAtBoot = PlayerPrefs.GetInt("FirstStart", 0); } catch { }
            string r = Settings.DevMenuRun?.Value?.Trim();
            _kasety = string.Equals(r, "kasety", StringComparison.OrdinalIgnoreCase);
            _run = _kasety ? 3 : r == "2" ? 2 : 1;
            Log("TOUR", $"tryb testowy pełnej gry, {(_kasety ? "trasa kasety (stan gry gracza)" : "uruchomienie " + _run)}; PlayerPrefs FirstStart przy starcie: {_firstStartAtBoot}");
            if (_run == 1)
            {
                var names = PrefsGuard.ValueNames(out bool exists);
                _bootEntries = exists ? names.Count : 0;
                _bootGameEntries = names.Count(n => !PrefsGuard.IsUnityInternal(n));
                if (_bootEntries > 0)
                {
                    if (!PrefsGuard.Active || !PrefsGuard.ClearAllowed)
                    {
                        Fail($"pierwsze uruchomienie: gra pamięta ustawienia ({_bootEntries} wpisów), a strażnik ustawień gry nie pozwala ich ruszyć (brak pliku {PrefsGuard.FileName} albo kopii); test przerwany bez zmian", touchPrefs: false);
                        return;
                    }
                    try { PlayerPrefs.DeleteAll(); PlayerPrefs.Save(); } catch (Exception ex) { Log("PREFS", "czyszczenie: " + ex.GetType().Name); }
                    var after = PrefsGuard.ValueNames(out bool still);
                    Log("PREFS", $"przy starcie uruchomienia 1: zastane wpisy {_bootEntries} (ustawień gry {_bootGameEntries}), kopia u strażnika; po PlayerPrefs.DeleteAll klucz {(still ? $"ma wpisów {after.Count}" : "nie istnieje")}");
                    try { _firstStartAtBoot = PlayerPrefs.GetInt("FirstStart", 0); } catch { }
                }
            }
        }
        string id = ScreenTracker.CurrentId;
        if (id != _lastScreen)
        {
            _lastScreen = id;
            if (id == "language") _sawLanguage = true;
            if (id == "menu-loading") _menuLoadingSeen++;
            if (id == "gameplay" && _gameplayAt < 0f) _gameplayAt = Now;
            if (ScreenTracker.IsPause(id)) PauseScreens.Add(id);
        }
        CheckNavPending();
    }

    public static void OnQuit()
    {
        var names = PrefsGuard.ValueNames(out bool exists);
        Log("PREFS", $"przy zamykaniu gry: klucz {(exists ? $"jest, wpisów {names.Count}" : "nie istnieje")} (ustawienia zostają na następne uruchomienie testu)");
    }

    private static bool _navPending;
    private static string _navScreen;
    private static int _navFrom, _navCount, _navDelta;
    private static int _navChecked, _navWrong;

    private static IntPtr _enterTarget;
    private static int _enterHits, _enterChecked, _enterWrong, _pointerDownsAll;
    private static bool _pointerPatch;

    public static void Install(HarmonyLib.Harmony harmony)
    {
        try
        {
            var m = typeof(ButtonMouseClick).GetMethod(nameof(ButtonMouseClick.PointerDown), Type.EmptyTypes);
            harmony.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(MenuTourFull).GetMethod(nameof(AfterPointerDown), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            _pointerPatch = true;
            Log("TEST-INPUT", "licznik ButtonMouseClick.PointerDown założony (sprawdzenie podwójnych naciśnięć Enter)");
        }
        catch (Exception ex) { Log("TEST-INPUT", $"licznik PointerDown NIE wszedł: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void AfterPointerDown(ButtonMouseClick __instance)
    {
        _pointerDownsAll++;
        try { if (__instance != null && _enterTarget != IntPtr.Zero && __instance.gameObject.Pointer == _enterTarget) _enterHits++; } catch { }
    }

    private static int FocusIndex(MenuContext ctx, out int count)
    {
        count = 0;
        if (ctx == null) return -1;
        var items = ctx.Items.Where(i => i.Button != null).ToList();
        count = items.Count;
        GameObject cur = null;
        try { cur = ctx.Bmm?.caseChangeNow; } catch { }
        return cur == null ? -1 : items.FindIndex(i => i.Ptr == cur.Pointer);
    }

    private static void CheckNavPending()
    {
        if (!_navPending || !Settled()) return;
        _navPending = false;
        if (ScreenTracker.CurrentId != _navScreen) return;
        int now = FocusIndex(Ctx(), out int count);
        if (now < 0 || _navFrom < 0 || count != _navCount || count < 2) return;
        _navChecked++;
        int expected = ((_navFrom + _navDelta) % count + count) % count;
        if (now != expected)
        {
            _navWrong++;
            Log("TEST-INFO", $"strzałka {(_navDelta > 0 ? "w dół" : "w górę")} na {UiText.LogName(_navScreen)}: z pozycji {_navFrom + 1} na {now + 1}, oczekiwana {expected + 1} z {count}");
        }
    }

    private static bool BothInputs(string id) => ScreenTracker.IsMenuLike(id);

    public static void Tick()
    {
        if (!Settings.DevMenuTour.Value) return;
        if (_quitAt > 0f && Now >= _quitAt)
        {
            _quitAt = -1f;
            Log("TOUR", "Application.Quit() (tylko tryb testowy)");
            Application.Quit();
        }
        if (_done) return;
        if (Settings.DevRunCount > 1) { _done = true; return; }

        TestGuards.Tick();
        Observe();
        if (_done) return;
        if (!_built) Build();

        if (_i >= Plan.Count) { Finish(); return; }
        var s = Plan[_i];
        _curSoft = s.Soft;
        if (s.Soft && _sectionBroken)
        {
            Log("TOUR", $"krok {_i + 1} z {Plan.Count} pominięty (część przerwana): {s.Name}");
            NextStep();
            return;
        }
        if (_stepAt < 0f)
        {
            _stepAt = Now;
            _count = 0;
            Log("TOUR", $"krok {_i + 1} z {Plan.Count}: {s.Name}");
        }
        if (Now - _stepAt > s.Timeout)
        {
            if (s.OnTimeout == null) { Bad($"krok „{s.Name}” trwa ponad {s.Timeout:0} s"); if (_curSoft) NextStep(); return; }
            Log("TEST-INFO", $"krok „{s.Name}”: czas minął ({s.Timeout:0} s), test idzie dalej");
            try { s.OnTimeout(); } catch { }
            NextStep();
            return;
        }
        if (Now < _nextAt) return;
        if (s.Settle && !Settled()) return;

        St r;
        try { r = s.Run(); }
        catch (Exception ex) { Bad($"krok „{s.Name}”: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return; }
        if (r == St.Done && !_done) NextStep();
    }

    private static bool _curSoft, _sectionBroken;

    private static void Bad(string why)
    {
        if (!_curSoft) { Fail(why); return; }
        if (_sectionBroken) return;
        _sectionBroken = true;
        C(false, "część w rozgrywce przerwana: " + why);
        try { Log("TEST-INFO", $"stan przy przerwaniu: ekran moda {UiText.LogName(ScreenTracker.CurrentId)}, zaznaczenie {UiText.PathOf(Focus())}"); } catch { }
    }

    private static IEnumerable<Step> Soft(IEnumerable<Step> steps)
    {
        foreach (var s in steps) { s.Soft = true; yield return s; }
    }

    private static void NextStep()
    {
        _i++;
        _stepAt = -1f;
        _count = 0;
        _nextAt = Now + 0.3f;
        TestInput.Active = false;
    }

    private static bool Settled()
    {
        if (Keys.SyntheticPending > 0 || ScreenTracker.HasPendingPrefix) return false;
        if (ListConfirm.Pending) return false;
        if (GalleryCard.Pending) return false;
        string id = ScreenTracker.CurrentId;
        if (id == "language") return LanguageScreen.TestReady && !LanguageScreen.WaitingToAnnounce;
        if (ScreenTracker.IsMenuLike(id)) return !FocusWatcher.WaitingForLabel && FocusWatcher.LastAnnounced != IntPtr.Zero;
        if (id == "loading") return !LoadingText.WaitingToAnnounce;
        return true;
    }

    private static GameObject Focus()
    {
        try { return FocusWatcher.ActiveMenuButtons(ScreenTracker.CurrentId)?.caseChangeNow; } catch { return null; }
    }

    private static MenuContext Ctx() => MenuModel.Build(ScreenTracker.CurrentId);

    private static void Press(KeyCode k, float gap, params KeyCode[] heldWith)
    {
        string id = ScreenTracker.CurrentId;
        if (BothInputs(id) && heldWith.Length == 0)
        {
            string axis = k == KeyCode.UpArrow ? "Up" : k == KeyCode.DownArrow ? "Down" : k == KeyCode.Return ? "Submit" : null;
            if (axis != null)
            {
                TestInput.Active = true;
                TestInput.Tap(axis, ModLog.LineNo, 0);
                if (axis == "Submit")
                {
                    var f = Focus();
                    _enterTarget = f == null ? IntPtr.Zero : f.Pointer;
                    _enterHits = 0;
                }
                else
                {
                    _navFrom = FocusIndex(Ctx(), out _navCount);
                    _navScreen = id;
                    _navDelta = k == KeyCode.UpArrow ? -1 : 1;
                    _navPending = _navFrom >= 0;
                }
            }
        }
        Keys.Inject(k, null, heldWith);
        _nextAt = Now + gap;
        _count++;
    }

    private static void CheckEnterCount(string where)
    {
        if (_enterTarget == IntPtr.Zero || !_pointerPatch) { _enterTarget = IntPtr.Zero; return; }
        _enterChecked++;
        if (_enterHits != 1)
        {
            _enterWrong++;
            Log("TEST-INFO", $"Enter na pozycji {where}: przycisk naciśnięty {_enterHits} raz(y), oczekiwany 1");
        }
        _enterTarget = IntPtr.Zero;
    }

    private static void PressSilentOk(KeyCode k, float gap, string why)
    {
        Log("TOUR-SILENT-OK", why);
        Press(k, gap);
    }

    private static void GameKey(string axis, KeyCode k, bool shift, float gap)
    {
        TestInput.Active = true;
        TestInput.Tap(axis, ModLog.LineNo, 0);
        if (shift) Keys.Inject(k, null, KeyCode.LeftShift); else Keys.Inject(k);
        _nextAt = Now + gap;
        _count++;
    }

    private static Step Do(string name, Action a, bool settle = true) => new()
    {
        Name = name,
        Settle = settle,
        Run = () => { a(); return St.Done; },
    };

    private static Step WaitFor(string name, Func<bool> cond, float timeout = 45f, float stable = 0f, Action onTimeout = null, bool settle = true)
    {
        float since = -1f;
        return new Step
        {
            Name = name,
            Timeout = timeout,
            OnTimeout = onTimeout,
            Settle = settle,
            Run = () =>
            {
                if (!cond()) { since = -1f; return St.Wait; }
                if (stable <= 0f) return St.Done;
                if (since < 0f) since = Now;
                return Now - since >= stable ? St.Done : St.Wait;
            },
        };
    }

    private static Step Ask(string name, params KeyCode[] keys) => new()
    {
        Name = name,
        Run = () =>
        {
            if (_count < keys.Length) { Press(keys[_count], QuestionGap); return St.Wait; }
            return St.Done;
        },
    };

    private static void CheckSecondF2(string name)
    {
        var ctx = Ctx();
        var cur = Focus();
        var item = ctx?.ItemFor(cur) ?? new MenuItem { Go = cur, Button = cur?.GetComponent<ButtonMouseClick>() };
        string expected = cur == null ? null : ItemReader.Describe(ctx, item, true, out _, extras: true);
        string said = Speech.RecentText("f2", 5.0) ?? string.Empty;
        C(expected != null && said == expected, $"{name}: drugie szybkie F2 powtarza pozycję: {said}");
    }

    private static Step DoubleF2(string name) => new()
    {
        Name = name,
        Run = () =>
        {
            if (_count == 0) { Keys.Inject(Keys.Info2); Keys.Inject(Keys.Info2); _count = 2; _nextAt = Now + QuestionGap; return St.Wait; }
            return St.Done;
        },
    };

    private static Step Walk(string name, Func<int> count, KeyCode key = KeyCode.DownArrow, Action afterEach = null)
    {
        int n = -1;
        return new Step
        {
            Name = name,
            Timeout = 150f,
            Run = () =>
            {
                if (n < 0) { n = count(); Log("TOUR", $"{name}: {n} naciśnięć"); }
                if (_count > 0) afterEach?.Invoke();
                if (_count < n) { Press(key, ArrowGap); return St.Wait; }
                n = -1;
                return St.Done;
            },
        };
    }

    private static Step Goto(string name, Func<GameObject, bool> match, int max = 45) => new()
    {
        Name = "do pozycji: " + name,
        Timeout = 60f,
        Run = () =>
        {
            var cur = Focus();
            if (cur != null && match(cur) && FocusWatcher.LastAnnounced == cur.Pointer) return St.Done;
            if (_count >= max) { Bad($"{max} strzałek w dół i zaznaczenie nie doszło do pozycji: {name}"); return St.Wait; }
            Press(KeyCode.DownArrow, ArrowGap);
            return St.Wait;
        },
    };

    private static Step EnterOn(string name, Func<GameObject, bool> match, Func<bool> arrived, bool allowNewGame = false, float timeout = 40f, Action onTimeout = null, bool allowPhoto = false) => new()
    {
        Name = "Enter: " + name,
        Timeout = timeout,
        OnTimeout = onTimeout,
        Run = () =>
        {
            if (_count == 0)
            {
                var cur = Focus();
                if (cur == null || !match(cur)) { Bad($"Enter miał paść na pozycji: {name}, a zaznaczone jest {UiText.LogName(UiText.SafeName(cur))}"); return St.Wait; }
                string bad = Forbidden(cur, allowNewGame, allowPhoto);
                if (bad != null) { Bad($"Enter na pozycji {name} zatrzymany przed naciśnięciem: {bad}"); return St.Wait; }
                Press(KeyCode.Return, 0.5f);
                return St.Wait;
            }
            if (!arrived()) return St.Wait;
            CheckEnterCount(name);
            return St.Done;
        },
    };

    private static Step BackTo(string name, Func<bool> arrived, float timeout = 30f) => new()
    {
        Name = "Backspace: " + name,
        Timeout = timeout,
        Run = () =>
        {
            if (_count == 0) { Press(Keys.Back, 0.5f); return St.Wait; }
            return arrived() ? St.Done : St.Wait;
        },
    };

    private static bool _escapeOk;

    private static Step EscapeTo(string name, Func<bool> arrived, Func<IEnumerable<Step>> recover = null) => new()
    {
        Name = "Escape (klawisz gry): " + name,
        Timeout = 20f,
        OnTimeout = () =>
        {
            C(false, $"Escape: nie wrócił dokładnie o jeden ekran ({name}); ekran moda {UiText.LogName(ScreenTracker.CurrentId)}");
            if (recover != null) Plan.InsertRange(_i + 1, recover());
        },
        Run = () =>
        {
            if (_count == 0) { GameKey("Cancel", KeyCode.Escape, false, 0.5f); return St.Wait; }
            if (!arrived()) return St.Wait;
            _escapeOk = true;
            C(true, $"Escape (Cancel gry) wrócił o jeden ekran: {name}");
            return St.Done;
        },
    };

    private static Func<bool> Screen(string loc) => () => ScreenTracker.CurrentId == "loc:" + loc;
    private static bool IsMain() => ScreenTracker.CurrentId == MainId;
    private static Func<GameObject, bool> Named(string n) => go => UiText.SafeName(go) == n;

    private static bool IsExitItem(GameObject go)
    {
        try { return UiText.SafeName(go) == "Button" && go.transform.parent != null && go.transform.parent.name == "Button Exit"; }
        catch { return false; }
    }

    private static bool IsPersonage(GameObject go)
    {
        try { return go != null && (HasClick(go, "OpenPersonage") || go.GetComponent<Menu_CasePersonage>() != null); } catch { return false; }
    }

    private static bool Interactable(GameObject go)
    {
        try { var b = go.GetComponent<ButtonMouseClick>(); return b != null && b.interactable; } catch { return false; }
    }

    private static bool HasClick(GameObject go, string method)
    {
        try { return ItemReader.ClickMethods(go.GetComponent<ButtonMouseClick>()).Contains(method); } catch { return false; }
    }

    private static bool GalleryList()
    {
        var ctx = Ctx();
        return ctx != null && !ctx.IsOptionsList && ctx.Description == null
               && ctx.Items.Any(i => IsPersonage(i.Go) || HasClick(i.Go, "ChangeKategoryPersonages"));
    }

    private static bool GalleryView()
    {
        var ctx = Ctx();
        return ctx != null && ctx.Description != null;
    }

    private static string LabelOf(GameObject go)
    {
        var ctx = Ctx();
        var item = ctx?.ItemFor(go) ?? new MenuItem { Go = go, Button = go?.GetComponent<ButtonMouseClick>() };
        return ItemReader.Label(item, true, out _);
    }

    private static string Forbidden(GameObject go, bool allowNewGame, bool allowPhoto = false)
    {
        ButtonMouseClick btn = null;
        try { btn = go.GetComponent<ButtonMouseClick>(); } catch { }
        foreach (string m in ItemReader.ClickMethods(btn))
        {
            if (m is "ButtonFullClear" or "ButtonURL" or "ButtonContinue" or "ButtonLoadScene" or "OpenURL") return m;
            if (m == "ButtonNewGame" && !allowNewGame) return m;
            if (m is "ExitMainMenu" or "Screenshot" or "OpenFolder" or "HideInterface") return m;
            if (m == "Photomode" && !allowPhoto) return m;
        }
        try
        {
            var opt = go.GetComponent<MenuCaseOption>();
            if (opt != null && (opt.option == MenuCaseOption.TypeCaseOption.ExitGame || opt.option == MenuCaseOption.TypeCaseOption.Loadgame))
                return "MenuCaseOption " + opt.option;
        }
        catch { }
        return null;
    }

    private sealed class Visit
    {
        public string Name;
        public bool Entered, F3Ok, Returned, Labelled;
        public int Items;
        public bool Unique = true;
        public string UniqueNote = "";
    }

    private static readonly List<Visit> Visits = new();
    private static Visit _visit;

    private static Step Enter(string name, Func<GameObject, bool> match, Func<bool> arrived, float timeout = 40f) =>
        EnterOn(name, match, () =>
        {
            if (!arrived()) return false;
            _visit = new Visit { Name = name, Entered = true };
            Visits.Add(_visit);
            LogCurrent(name);
            return true;
        }, timeout: timeout);

    private static void LogCurrent(string name)
    {
        var ctx = Ctx();
        if (ctx == null) { Log("TOUR", $"{name}: brak modelu"); return; }
        int bad = 0;
        Log("TOUR", $"{name}: {MenuModel.Title(ctx, out _)} ({ctx.Items.Count} pozycji)");
        var positions = new HashSet<string>(StringComparer.Ordinal);
        int repeatedPositions = 0;
        string posPattern = @", (\d+) z " + ctx.Items.Count + "$";
        foreach (var item in ctx.Items)
        {
            string d = ItemReader.Describe(ctx, item, true, out _, extras: true);
            if (string.IsNullOrWhiteSpace(d) || d.Contains(Strings.T("msg.unlabelled")) || d.Contains("(Clone)") || UiText.HasCyrillic(d)) bad++;
            var m = System.Text.RegularExpressions.Regex.Match(d ?? string.Empty, posPattern);
            if (m.Success && !positions.Add(m.Groups[1].Value)) repeatedPositions++;
            Log("TOUR", $"  {item.LogName}: {d}");
        }
        int distinct = ctx.Items.Select(i => i.Ptr).Distinct().Count();
        if (_visit != null)
        {
            _visit.Items = ctx.Items.Count;
            _visit.Labelled = ctx.Items.Count > 0 && bad == 0;
            _visit.Unique = distinct == ctx.Items.Count && repeatedPositions == 0;
            _visit.UniqueNote = $"różnych obiektów {distinct}, powtórzonych numerów pozycji {repeatedPositions}";
        }
    }

    private static Step F3Visit() => new()
    {
        Name = "F3",
        Run = () =>
        {
            if (_count == 0) { Press(Keys.Info3, QuestionGap); return St.Wait; }
            string said = Speech.RecentText("f3", 3.0);
            if (_visit != null) _visit.F3Ok = !string.IsNullOrWhiteSpace(said) && !said.Contains(Strings.T("msg.unlabelled"));
            return St.Done;
        },
    };

    private static Step BackVisit(string name, Func<bool> arrived) => BackTo(name, () =>
    {
        if (!arrived()) return false;
        if (_visit != null) _visit.Returned = true;
        return true;
    });

    private static int ItemCount() => Ctx()?.Items.Count(i => i.Button != null) ?? 0;

    private static IEnumerable<Step> Submenu(string name, string button, Func<bool> screen, Func<bool> back, bool walk = true)
    {
        yield return Goto(button, Named(button));
        yield return Enter(name, Named(button), screen);
        yield return F3Visit();
        if (walk) yield return Walk(name + ": każda pozycja", ItemCount);
        yield return BackVisit(name, back);
    }

    private static UnityEngine.UI.Slider CurSlider(out MenuCaseOption opt)
    {
        opt = null;
        try { opt = Focus()?.GetComponent<MenuCaseOption>(); return opt?.slider; } catch { return null; }
    }

    private static float GameStep(MenuCaseOption opt)
    {
        try { return opt.sliderFloat ? opt.inputSlide : 1f; } catch { return 1f; }
    }

    private static string F(float f) => f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private static float _before;
    private static int _shiftBefore;

    private static Step SliderKey(string name, bool right, bool shift, int steps) => new()
    {
        Name = $"suwak {name}: {(shift ? "Shift z " : "")}strzałka w {(right ? "prawo" : "lewo")}",
        Run = () =>
        {
            var s = CurSlider(out var opt);
            if (s == null) { Bad($"suwak {name}: zaznaczona pozycja nie jest suwakiem"); return St.Wait; }
            if (_count == 0)
            {
                _before = s.value;
                _shiftBefore = FullMenu.ShiftSteps;
                GameKey(right ? "Right" : "Left", right ? KeyCode.RightArrow : KeyCode.LeftArrow, shift, 0.7f);
                return St.Wait;
            }
            float step = GameStep(opt);
            float expected = Math.Clamp(_before + steps * step, s.minValue, s.maxValue);
            if (s.wholeNumbers) expected = (float)Math.Round(expected);
            float v = s.value;
            bool ok = Math.Abs(v - expected) < Math.Max(step, 1e-3f) * 0.02f;
            C(ok, $"suwak {name}: {(shift ? "Shift z " : "")}strzałka w {(right ? "prawo" : "lewo")}, {F(_before)} -> {F(v)}, oczekiwane {F(expected)} (krok gry {F(step)}, {Math.Abs(steps)} {(Math.Abs(steps) == 1 ? "krok" : "kroki")})");
            if (shift) C(FullMenu.ShiftSteps > _shiftBefore || Math.Abs(expected - _before) < step * 0.5f, $"suwak {name}: Shift dołożył kroki po kroku gry");
            return St.Done;
        },
    };

    private static Step SliderDelete(string name) => new()
    {
        Name = $"suwak {name}: Delete",
        Run = () =>
        {
            var s = CurSlider(out var opt);
            if (s == null) { Bad($"suwak {name}: zaznaczona pozycja nie jest suwakiem"); return St.Wait; }
            if (_count == 0) { _before = s.value; Press(Keys.ResetDefault, 0.7f); return St.Wait; }
            float def = 0f;
            try { def = opt.defaultSlide; } catch { }
            C(Math.Abs(s.value - def) < 1e-3f, $"suwak {name}: Delete, {F(_before)} -> {F(s.value)}, wartość domyślna {F(def)}");
            return St.Done;
        },
    };

    private static Step SliderExpect(string name, Func<float, float, float, bool> cond, string what) => Do($"suwak {name}: {what}", () =>
    {
        var s = CurSlider(out var opt);
        float def = 0f;
        try { def = opt.defaultSlide; } catch { }
        float step = GameStep(opt);
        C(s != null && cond(s.value, def, step), $"suwak {name}: {what} (wartość {F(s?.value ?? float.NaN)}, domyślna {F(def)}, krok gry {F(step)})");
    });

    private static Step ToggleKey(string name, bool right) => new()
    {
        Name = $"przełącznik {name}: strzałka w {(right ? "prawo" : "lewo")}",
        Run = () =>
        {
            var go = Focus();
            MenuCaseOption opt = null;
            try { opt = go?.GetComponent<MenuCaseOption>(); } catch { }
            if (opt == null || !ItemReader.HasToggle(go, opt)) { Bad($"przełącznik {name}: zaznaczona pozycja nie jest przełącznikiem"); return St.Wait; }
            if (_count == 0)
            {
                _before = ItemReader.ToggleOn(go, opt) ? 1f : 0f;
                GameKey(right ? "Right" : "Left", right ? KeyCode.RightArrow : KeyCode.LeftArrow, false, 0.7f);
                return St.Wait;
            }
            float now = ItemReader.ToggleOn(go, opt) ? 1f : 0f;
            string said = Speech.RecentText("value", 2.0) ?? string.Empty;
            C(now != _before, $"przełącznik {name}: strzałka w {(right ? "prawo" : "lewo")} zmieniła stan ({(_before > 0 ? "włączony" : "wyłączony")} -> {(now > 0 ? "włączony" : "wyłączony")}), mod powiedział: {said}");
            return St.Done;
        },
    };

    private static UnityEngine.UI.Slider PhotoSlider(out MenuCaseOptionSwitch sw)
    {
        sw = ItemReader.Switch(Focus());
        try { return sw != null && sw.typeCase == MenuCaseOptionSwitch.TypeCaseSwitch.slider ? sw.slider : null; } catch { return null; }
    }

    private static Step PhotoSliderKey(string name, bool right, bool shift, int steps) => new()
    {
        Name = $"tryb fotograficzny, suwak {name}: {(shift ? "Shift z " : "")}strzałka w {(right ? "prawo" : "lewo")}",
        Run = () =>
        {
            var s = PhotoSlider(out _);
            if (s == null) { Bad($"tryb fotograficzny, suwak {name}: zaznaczona pozycja nie jest suwakiem"); return St.Wait; }
            if (_count == 0)
            {
                _before = s.value;
                var k = right ? KeyCode.RightArrow : KeyCode.LeftArrow;
                if (shift) Press(k, 0.7f, KeyCode.LeftShift); else Press(k, 0.7f);
                return St.Wait;
            }
            float min = s.minValue, max = s.maxValue, step = (max - min) / 20f;
            float grid = (float)Math.Round((_before - min) / step);
            float expected = Math.Clamp(min + (grid + steps) * step, min, max);
            float v = s.value;
            C(Math.Abs(v - expected) < Math.Max(step, 1e-3f) * 0.02f, $"tryb fotograficzny, suwak {name}: {(shift ? "Shift z " : "")}strzałka w {(right ? "prawo" : "lewo")}, {F(_before)} -> {F(v)}, oczekiwane {F(expected)} (krok moda {F(step)})");
            return St.Done;
        },
    };

    private static Step PhotoSliderDelete(string name) => new()
    {
        Name = $"tryb fotograficzny, suwak {name}: Delete",
        Run = () =>
        {
            var s = PhotoSlider(out var sw);
            if (s == null) { Bad($"tryb fotograficzny, suwak {name}: zaznaczona pozycja nie jest suwakiem"); return St.Wait; }
            if (_count == 0) { _before = s.value; Press(Keys.ResetDefault, 0.7f); return St.Wait; }
            float def = float.NaN;
            try { def = sw.sliderDefault; } catch { }
            C(Math.Abs(s.value - def) < 1e-3f, $"tryb fotograficzny, suwak {name}: Delete, {F(_before)} -> {F(s.value)}, wartość domyślna {F(def)}");
            return St.Done;
        },
    };

    private static int _langFlagChecked, _langFlagWrong;

    private static void CheckLangFlag()
    {
        var entries = LanguageScreen.TestEntries(LanguageScreen.TestSection);
        int idx = LanguageScreen.TestIndex;
        if (idx < 0 || idx >= entries.Count) return;
        string said = Speech.RecentText("focus", 2.0) ?? string.Empty;
        bool flag = said.Contains(Strings.T("state.community"));
        _langFlagChecked++;
        if (flag != entries[idx].Community)
        {
            _langFlagWrong++;
            Log("TEST-INFO", $"ekran języka, część {LanguageScreen.TestSection}, pozycja {idx + 1}: znaczek fanów {(entries[idx].Community ? "jest" : "brak")}, a w zdaniu moda {(flag ? "jest" : "brak")}");
        }
    }

    private static Step LangPress(string name, KeyCode k, Func<bool> done = null, int max = 1) => new()
    {
        Name = "ekran języka: " + name,
        Run = () =>
        {
            if (done != null && done()) return St.Done;
            if (_count >= max) { if (done == null) return St.Done; Fail($"ekran języka: {name} nie doszło po {max} naciśnięciach"); return St.Wait; }
            Press(k, ArrowGap);
            return St.Wait;
        },
    };

    private static string LangLabel()
    {
        var e = LanguageScreen.TestEntries(LanguageScreen.TestSection);
        int i = LanguageScreen.TestIndex;
        return i >= 0 && i < e.Count ? e[i].Label : null;
    }

    private static IEnumerable<Step> LanguageSteps()
    {
        yield return WaitFor("ekran języka", () => ScreenTracker.CurrentId == "language" && LanguageScreen.TestReady, timeout: 150f, stable: 1.5f);
        yield return Do("ekran języka: liczby pozycji", () =>
        {
            int langs = LanguageScreen.TestEntries(0).Count, voices = LanguageScreen.TestEntries(1).Count;
            int langFolders = SafeCount("Languages"), voiceFolders = SafeCount("LanguagesVoice");
            C(langs == langFolders && langs > 0, $"ekran języka: {langs} języków, folderów w Data\\Languages {langFolders}");
            C(voices == voiceFolders + 1, $"ekran języka: {voices} głosów, folderów w Data\\LanguagesVoice {voiceFolders} plus brak dubbingu");
            var start = LanguageScreen.TestEntries(1).FirstOrDefault(e => e.Selected);
            Log("TEST-INFO", $"ekran języka: na starcie zaznaczony język {LanguageScreen.TestEntries(0).FirstOrDefault(e => e.Selected).Label ?? "-"}, głos {start.Label ?? "-"}");
        });
        yield return Ask("ekran języka: F1, F2, F3", Keys.Info1, Keys.Info2, Keys.Info3);
        yield return Walk("ekran języka: każdy język", () => LanguageScreen.TestEntries(0).Count, KeyCode.DownArrow, CheckLangFlag);
        yield return LangPress("litera P do polskiego", KeyCode.P, () => LangLabel() == Strings.T("lang.Polish") && _count > 0, max: 8);
        yield return LangPress("Enter na polskim", KeyCode.Return);
        yield return Do("ekran języka: polski wybrany", () =>
            C(LanguageScreen.TestEntries(0).Any(e => e.Selected && e.Folder == "Polish"), "ekran języka: po Enter polski jest wybrany"));
        yield return LangPress("w prawo do głosów", KeyCode.RightArrow);
        yield return Walk("ekran języka: każdy głos", () => LanguageScreen.TestEntries(1).Count, KeyCode.DownArrow, CheckLangFlag);
        yield return LangPress("do polskiego dubbingu", KeyCode.DownArrow, () => LangLabel() == Strings.T("voice.Polish"), max: 20);
        yield return LangPress("Enter na polskim dubbingu", KeyCode.Return);
        yield return WaitFor("próbka głosu", () => true, timeout: 5f, stable: 2.5f);
        yield return Do("ekran języka: polski dubbing wybrany", () =>
            C(LanguageScreen.TestEntries(1).Any(e => e.Selected && e.Folder == "Polish"), "ekran języka: po Enter polski dubbing jest wybrany"));
        yield return Ask("ekran języka: F3 z napisem o tłumaczeniu fanów", Keys.Info3);
        yield return LangPress("w prawo do Kontynuuj", KeyCode.RightArrow);
        yield return Do("ekran języka: kontrola flag", () =>
        {
            C(_langFlagChecked > 0 && _langFlagWrong == 0, $"ekran języka: „{Strings.T("state.community")}” dokładnie przy pozycjach ze znaczkiem gry ({_langFlagChecked} pozycji sprawdzonych, niezgodnych {_langFlagWrong})");
            C(LanguageScreen.TestNoteSaid, "ekran języka: napis gry o tłumaczeniu fanów powiedziany (raz)");
            C(LanguageScreen.TestSection == 2, "ekran języka: kursor na Kontynuuj");
        });
        yield return LangPress("Enter na Kontynuuj", KeyCode.Return);
        yield return WaitFor("ekran ładowania", () => ScreenTracker.CurrentId == "loading", timeout: 30f, settle: false);
        yield return Ask("ładowanie: F1", Keys.Info1);
    }

    private static int SafeCount(string sub)
    {
        try { return Directory.GetDirectories(Path.Combine(LanguageNames.DataDir, sub)).Length; } catch { return -1; }
    }

    private static void Build()
    {
        _built = true;
        if (_kasety) BuildRunKasety(); else if (_run == 1) BuildRun1(); else BuildRun2();
        Log("TOUR", $"plan {(_kasety ? "trasy kasety" : "uruchomienia " + _run)}: {Plan.Count} kroków (część planu trasy kasety dochodzi w trakcie)");
    }

    private static IEnumerable<Step> MenuStart()
    {
        yield return WaitFor("menu główne", IsMain, timeout: 150f, stable: 2f);
        yield return Do("blokada osiągnięć: samosprawdzenie funkcjonalne", () =>
        {
            TestGuards.FullFunctionalCheck();
            TestInput.SelfCheck();
        });
    }

    private static IEnumerable<Step> NewGame()
    {
        yield return Goto("Nowa gra", Named("Button NewGame"));
        yield return EnterOn("Nowa gra", Named("Button NewGame"), () => ScreenTracker.CurrentId == "gameplay", allowNewGame: true, timeout: 150f);
        yield return WaitFor("zdanie startu rozgrywki", () => StartWatcher.CoverageSaid, timeout: 30f, settle: false,
            onTimeout: () => C(false, "po nowej grze zdanie startu rozgrywki nie padło w 30 s"));
        yield return Do("start rozgrywki: sprawdzenie", () =>
        {
            float dt = StartWatcher.CoverageSaidAt - _gameplayAt;
            C(StartWatcher.CoverageSaid && dt >= -1f && dt <= 20f, $"po nowej grze scena rozgrywki aktywna, zdanie startu po {dt:0.0} s od wejścia w rozgrywkę");
        }, settle: false);
        yield return Do("start rozgrywki: treść", () =>
        {
            string said = Speech.RecentText("start", 60.0) ?? string.Empty;
            C(said == Strings.T("msg.game_started"), $"po nowej grze zdanie: {said}");
        }, settle: false);
        yield return Ask("rozgrywka: F1", Keys.Info1);
        yield return Do("rozgrywka: F1 sprawdzenie", () =>
        {
            string said = Speech.RecentText("f1", 5.0) ?? string.Empty;
            C(said.Length > 0 && said != Strings.T("msg.coverage_end_full", Core.Version), $"F1 w rozgrywce (scena objęta zasięgiem): {said}");
        }, settle: false);
        yield return WaitFor("chwila w rozgrywce", () => true, timeout: 5f, stable: 2f, settle: false);
    }

    private static void BuildRun1()
    {
        Plan.AddRange(LanguageSteps());
        Plan.AddRange(MenuStart());
        Plan.Add(Do("stan po zatwierdzeniu języka", () =>
        {
            int fs = -1; string lang = null, voice = null;
            try { fs = PlayerPrefs.GetInt("FirstStart", 0); lang = PlayerPrefs.GetString("Language", ""); voice = PlayerPrefs.GetString("LanguageVoice", ""); } catch { }
            C(fs == 1 && lang == "Polish" && voice == "Polish", $"PlayerPrefs po zatwierdzeniu: FirstStart {fs}, Language {lang}, LanguageVoice {voice}");
        }));
        Plan.Add(Ask("menu główne: F1–F4", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4));
        Plan.Add(Walk("menu główne: każda pozycja", ItemCount));

        Plan.AddRange(Submenu("Wczytaj", "Button Load", Screen("Location Load"), IsMain));

        Plan.Add(Goto("galeria", Named("Button Personages")));
        Plan.Add(Enter("galeria, pierwsza kategoria", Named("Button Personages"), GalleryList));
        Plan.Add(Do("galeria: identyfikator pierwszej kategorii", () => _galleryFirst = ScreenTracker.CurrentId));
        Plan.Add(F3Visit());
        Plan.Add(Walk("galeria: każda pozycja", ItemCount));
        Plan.Add(new Step
        {
            Name = "galeria: ekran oglądania pierwszej czynnej pozycji",
            Run = () =>
            {
                var ctx = Ctx();
                var open = ctx?.Items.FirstOrDefault(i => IsPersonage(i.Go) && Interactable(i.Go));
                Log("TEST-INFO", $"galeria: pozycji czynnych {ctx?.Items.Count(i => IsPersonage(i.Go) && Interactable(i.Go)) ?? 0}, z nazwą ukrytą {ctx?.Items.Count(i => IsPersonage(i.Go) && LabelOf(i.Go) == Strings.T("ach.hidden_name")) ?? 0}");
                if (open == null) { Log("TEST-INFO", "galeria: żadna pozycja nie jest czynna, ekranu oglądania nie ma jak otworzyć"); return St.Done; }
                IntPtr target = open.Ptr;
                Func<GameObject, bool> isTarget = go => go != null && go.Pointer == target;
                Plan.InsertRange(_i + 1, new[]
                {
                    Goto("pierwsza czynna pozycja galerii", isTarget),
                    EnterOn("pierwsza czynna pozycja galerii", isTarget, GalleryView, timeout: 30f,
                        onTimeout: () => C(false, "galeria: ekran oglądania nie otworzył się w 30 s")),
                    Do("ekran oglądania: opis", () => C(FullMenu.DescriptionsSaid > 0, $"ekran oglądania: opis powiedziany sam po nazwie ekranu i zaznaczeniu ({FullMenu.DescriptionsSaid})")),
                    Ask("ekran oglądania: F3", Keys.Info3),
                    DoubleF2("ekran oglądania: F2 dwa razy"),
                    Goto("obrót w prawo", Named("Button Right")),
                    new Step { Name = "ekran oglądania: obrót", Run = () => { if (_count == 0) { PressSilentOk(KeyCode.Return, 1.5f, "obrót modelu: gra obraca, mod nic nie mówi (jak w Ubraniach dema)"); return St.Wait; } return St.Done; } },
                    BackTo("z ekranu oglądania do galerii", GalleryList),
                });
                return St.Done;
            },
        });
        Plan.Add(Goto("druga kategoria galerii", go => HasClick(go, "ChangeKategoryPersonages")));
        Plan.Add(Do("galeria: pierwsza kategoria opuszczona przełącznikiem kategorii", () =>
        {
            if (_visit != null) _visit.Returned = true;
        }));
        Plan.Add(Enter("galeria, druga kategoria", go => HasClick(go, "ChangeKategoryPersonages"), () => GalleryList() && ScreenTracker.CurrentId != _galleryFirst));
        Plan.Add(F3Visit());
        Plan.Add(Walk("galeria, druga kategoria: każda pozycja", ItemCount));
        Plan.Add(BackVisit("galeria do menu", IsMain));

        Plan.AddRange(Submenu("Ubrania", "Button Clothes", Screen("Location Clothes"), IsMain));

        Plan.Add(Goto("Ustawienia", Named("Button Settings")));
        Plan.Add(Enter("Ustawienia", Named("Button Settings"), Screen("Location MainOptions")));
        Plan.Add(Do("Ustawienia: zapamiętanie wizyty", () => _settingsVisit = _visit));
        Plan.Add(F3Visit());
        Plan.Add(Walk("Ustawienia: każda pozycja", ItemCount));
        Plan.Add(Goto("Głośność", Named("Button Volume")));
        Plan.Add(SliderExpect("Głośność", (v, d, st) => Math.Abs(v - d) < 1e-3f, "na świeżym stanie wartość domyślna"));
        Plan.Add(SliderKey("Głośność", right: false, shift: false, steps: -1));
        Plan.Add(Goto("Zacznij od zera", Named("Button Full Clear")));
        Plan.Add(Enter("Zacznij od zera", Named("Button Full Clear"), Screen("Location FullClear")));
        Plan.Add(Do("Zacznij od zera: zaznaczenie na Nie", () => C(UiText.SafeName(Focus()) == "Button No", "Zacznij od zera: zaznaczenie gry na Nie")));
        Plan.Add(F3Visit());
        Plan.Add(BackVisit("Zacznij od zera", Screen("Location MainOptions")));
        Plan.Add(Goto("Grafika", Named("Button Option Graphics")));
        Plan.Add(Enter("Grafika", Named("Button Option Graphics"), Screen("Location Options Graphics")));
        Plan.Add(F3Visit());
        Plan.Add(Walk("Grafika: każda pozycja", ItemCount));
        Plan.Add(EscapeTo("z Grafiki do Ustawień", Screen("Location MainOptions"), () => IsMain()
            ? new[] { Goto("Ustawienia", Named("Button Settings")), EnterOn("Ustawienia (powrót na trasę)", Named("Button Settings"), Screen("Location MainOptions")) }
            : Array.Empty<Step>()));
        Plan.Add(Do("Grafika: powrót", () => { if (_visit != null) _visit.Returned = _escapeOk; }));
        Plan.Add(Goto("Ustawienia gry", Named("Button Option Game")));
        Plan.Add(Enter("Ustawienia gry", Named("Button Option Game"), Screen("Location Options Game")));
        Plan.Add(F3Visit());
        Plan.Add(Walk("Ustawienia gry: każda pozycja", ItemCount));
        Plan.Add(BackVisit("Ustawienia gry", Screen("Location MainOptions")));
        Plan.Add(BackTo("Ustawienia do menu", () => { if (!IsMain()) return false; if (_settingsVisit != null) _settingsVisit.Returned = true; return true; }));

        Plan.Add(Goto("Osiągnięcia", Named("Button Achievement")));
        Plan.Add(Enter("Osiągnięcia", Named("Button Achievement"), Screen(MenuModel.AchievementsName)));
        Plan.Add(Ask("Osiągnięcia: F1–F4", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4));
        Plan.Add(Do("Osiągnięcia: F3", () => { if (_visit != null) _visit.F3Ok = !string.IsNullOrWhiteSpace(Speech.RecentText("f3", 10.0)); }));
        Plan.Add(Walk("Osiągnięcia: każdy wpis", ItemCount));
        Plan.Add(Do("Osiągnięcia: porównanie z danymi gry", CrossCheck));
        Plan.Add(BackVisit("Osiągnięcia", IsMain));

        Plan.AddRange(Submenu("Twórcy", "Button Autor", Screen(MenuModel.AuthorName), IsMain));

        Plan.Add(Goto("Język audio", Named("Button LanguageVoice")));
        Plan.Add(DoubleF2("Język audio: F2 dwa razy"));
        Plan.Add(Do("Język audio: drugie F2", () => CheckSecondF2("Język audio")));

        Plan.Add(Goto("Wyjście", IsExitItem));
        Plan.Add(Enter("Wyjście", IsExitItem, Screen("Location ExitGame")));
        Plan.Add(Do("Wyjście: zaznaczenie na Nie", () => C(UiText.SafeName(Focus()) == "Button No", "Wyjście: zaznaczenie gry na Nie")));
        Plan.Add(F3Visit());
        Plan.Add(BackVisit("Wyjście", IsMain));

        bool single = false;
        try { single = Settings.DevMenuRunLast.Value; } catch { }
        if (single)
        {
            Plan.AddRange(ResolutionConfirmFromMenu());
            Plan.AddRange(ChangeList("Język", "Button Language", Strings.T("lang.English"), () => GameRefs.GameLanguage == "English", english: true));
            Plan.AddRange(ChangeList("Język", "Button Language", Strings.T("lang.Polish"), () => GameRefs.GameLanguage == "Polish", english: false));
            Plan.AddRange(ChangeList("Język audio", "Button LanguageVoice", Strings.T("voice.English"), () => GameRefs.GameVoice == "English", english: null));
            Plan.AddRange(ChangeList("Język audio", "Button LanguageVoice", Strings.T("voice.Polish"), () => GameRefs.GameVoice == "Polish", english: null));
            Plan.Add(DoubleF2("Język audio: F2 dwa razy po zmianie"));
            Plan.Add(Do("Język audio: drugie F2 po zmianie", () => CheckSecondF2("Język audio")));
        }

        Plan.AddRange(NewGame());
        if (single) Plan.AddRange(Soft(PauseSteps()));
    }

    private static void BuildRun2()
    {
        Plan.Add(WaitFor("ładowanie", () => ScreenTracker.CurrentId == "loading" || IsMain(), timeout: 150f, settle: false));
        Plan.AddRange(MenuStart());
        Plan.Add(Do("drugie uruchomienie: stan", () =>
        {
            C(_firstStartAtBoot == 1, $"drugie uruchomienie: PlayerPrefs FirstStart przy starcie {_firstStartAtBoot}");
            C(!_sawLanguage, "drugie uruchomienie: ekranu wyboru języka nie było");
            C(GameRefs.GameLanguage == "Polish" && GameRefs.GameVoice == "Polish", $"drugie uruchomienie: język {GameRefs.GameLanguage}, głos {GameRefs.GameVoice}");
        }));

        Plan.Add(Goto("Ustawienia", Named("Button Settings")));
        Plan.Add(EnterOn("Ustawienia", Named("Button Settings"), Screen("Location MainOptions")));
        Plan.Add(Goto("Głośność", Named("Button Volume")));
        Plan.Add(SliderExpect("Głośność", (v, d, st) => Math.Abs(v - (d - st)) < 2e-3f, "zachowana z pierwszego uruchomienia (domyślna minus jeden krok)"));
        Plan.Add(SliderDelete("Głośność"));
        Plan.Add(SliderKey("Głośność", right: false, shift: false, steps: -1));
        Plan.Add(SliderKey("Głośność", right: false, shift: true, steps: -4));
        Plan.Add(SliderKey("Głośność", right: true, shift: false, steps: +1));
        Plan.Add(SliderKey("Głośność", right: true, shift: true, steps: +4));
        Plan.Add(SliderExpect("Głośność", (v, d, st) => Math.Abs(v - d) < 1e-3f, "z powrotem na wartości domyślnej"));
        Plan.Add(Goto("Ustawienia gry", Named("Button Option Game")));
        Plan.Add(EnterOn("Ustawienia gry", Named("Button Option Game"), Screen("Location Options Game")));
        Plan.Add(Goto("Napisy", Named("Button Subtiltles")));
        Plan.Add(SliderKey("Napisy", right: true, shift: false, steps: +1));
        Plan.Add(SliderKey("Napisy", right: false, shift: false, steps: -1));
        Plan.Add(Goto("Kołysanie przy chodzeniu", Named("Button HeadMove")));
        Plan.Add(ToggleKey("Kołysanie przy chodzeniu", right: true));
        Plan.Add(ToggleKey("Kołysanie przy chodzeniu", right: false));
        Plan.Add(BackTo("Ustawienia gry", Screen("Location MainOptions")));

        Plan.Add(Goto("Grafika", Named("Button Option Graphics")));
        Plan.Add(EnterOn("Grafika", Named("Button Option Graphics"), Screen("Location Options Graphics")));
        Plan.Add(Goto("Rozdzielczość", Named("Button Resolution")));
        Plan.Add(EnterOn("Rozdzielczość: lista", Named("Button Resolution"), () => ScreenTracker.CurrentId == "options-list"));
        Plan.Add(Do("Rozdzielczość: lista", () =>
        {
            int n = Ctx()?.Items.Count ?? 0;
            string said = Speech.RecentText("focus", 10.0) ?? string.Empty;
            C(n > 0 && said.Length > 0, $"Rozdzielczość: lista ma {n} pozycji; pierwsze zdanie: {said}");
            Log("TEST-INFO", $"Rozdzielczość: zaznaczona bieżąca wartość z dopiskiem „{Strings.T("state.selected")}”: {(said.Contains(Strings.T("state.selected")) ? "tak" : "nie")}");
        }));
        Plan.Add(Ask("Rozdzielczość: F3", Keys.Info3));
        Plan.AddRange(ConfirmCurrentResolution());
        Plan.Add(BackTo("Rozdzielczość: Backspace z listy", Screen("Location Options Graphics")));
        Plan.Add(BackTo("Grafika", Screen("Location MainOptions")));
        Plan.Add(BackTo("Ustawienia", IsMain));

        Plan.AddRange(ChangeList("Język", "Button Language", Strings.T("lang.English"), () => GameRefs.GameLanguage == "English", english: true));
        Plan.AddRange(ChangeList("Język", "Button Language", Strings.T("lang.Polish"), () => GameRefs.GameLanguage == "Polish", english: false));
        Plan.AddRange(ChangeList("Język audio", "Button LanguageVoice", Strings.T("voice.English"), () => GameRefs.GameVoice == "English", english: null));
        Plan.AddRange(ChangeList("Język audio", "Button LanguageVoice", Strings.T("voice.Polish"), () => GameRefs.GameVoice == "Polish", english: null));
        Plan.Add(DoubleF2("Język audio: F2 dwa razy"));
        Plan.Add(Do("Język audio: drugie F2", () => CheckSecondF2("Język audio")));

        Plan.AddRange(NewGame());
        Plan.AddRange(Soft(PauseSteps()));
    }

    private static Func<bool> PauseScreen(string loc) => () => ScreenTracker.CurrentId == "pause:" + loc;
    private static bool InPause() => ScreenTracker.IsPause(ScreenTracker.CurrentId);
    private static bool _pauseOpened, _backToGameSaid, _pauseByMethod;
    private static string _afterPhoto;

    private static IEnumerable<Step> PauseSteps()
    {
        float lastTry = -10f;
        int tries = 0;
        yield return new Step
        {
            Name = "pauza: Escape gry w rozgrywce",
            Timeout = 90f,
            Settle = false,
            Run = () =>
            {
                if (InPause())
                {
                    _pauseOpened = true;
                    Log("TEST-INFO", _pauseByMethod
                        ? $"pauza otwarta metodą gry GameController.FastMenuOpen, bo po {tries} naciśnięciach Escape gra jej w tej chwili nie otworzyła"
                        : $"pauza otwarta po {tries} naciśnięciach Escape (oś Cancel gry)");
                    C(!_pauseByMethod, _pauseByMethod
                        ? "pauza: Escape w tej chwili gry jej nie otworzył (gra na coś czeka); dalsza część sprawdza mod w pauzie otwartej metodą gry"
                        : "pauza: Escape gry w rozgrywce otworzył pauzę");
                    return St.Done;
                }
                if (Now - lastTry >= 3f && ScreenTracker.CurrentId == "gameplay")
                {
                    lastTry = Now;
                    tries++;
                    if (tries <= 15)
                    {
                        TestInput.Active = true;
                        TestInput.Tap("Cancel", ModLog.LineNo, 0);
                        Log("TEST-INFO", $"pauza: Escape gry w rozgrywce, próba {tries}");
                    }
                    else if (!_pauseByMethod)
                    {
                        _pauseByMethod = true;
                        try { GameRefs.GameController?.FastMenuOpen(); Log("TEST-INFO", "pauza: GameController.FastMenuOpen() (zapas testu)"); }
                        catch (Exception ex) { Log("TEST-INFO", "pauza: FastMenuOpen: " + ex.GetType().Name); }
                    }
                }
                return St.Wait;
            },
        };
        yield return WaitFor("pauza: nazwa i zaznaczenie", () => InPause() && FocusWatcher.LastAnnounced != IntPtr.Zero, timeout: 15f, stable: 1.5f);
        yield return Do("pauza: pierwsze zdanie", () =>
        {
            string said = Speech.RecentText("focus", 15.0) ?? string.Empty;
            C(said.StartsWith(Strings.T("screen.pause"), StringComparison.Ordinal), $"pauza: pierwsze zdanie zaczyna się nazwą ekranu: {said}");
            C(FullMenu.PauseKeyMoveCleared > 0, $"pauza: klawiatura gry w pauzie wyłączona przez mod ({FullMenu.PauseKeyMoveCleared} razy), pauzę prowadzi mod jak w demie");
            Log("TEST-INFO", $"pauza: cel z nagłówka pauzy powiedziany {PauseMenu.GoalsSaid} raz(y)");
        });
        yield return Ask("pauza: F1–F4", Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4);
        yield return Do("pauza: F1–F4 sprawdzenie", () =>
        {
            string f1 = Speech.RecentText("f1", 10.0) ?? string.Empty, f3 = Speech.RecentText("f3", 10.0) ?? string.Empty;
            C(f1.StartsWith(Strings.T("screen.pause"), StringComparison.Ordinal) && f3.Length > 0, $"pauza: F1 „{f1}”, F3 {f3.Length} znaków");
        });
        yield return Walk("pauza: każda pozycja", ItemCount);
        yield return Do("pauza: lista pozycji", () => LogPauseItems("pauza"));

        yield return Goto("pauza: Głośność", Named("Button Volume"));
        yield return SliderKey("pauza Głośność", right: false, shift: false, steps: -1);
        yield return SliderKey("pauza Głośność", right: true, shift: false, steps: +1);
        yield return Goto("pauza: Pole widzenia", Named("Button FOV"));
        yield return SliderKey("pauza Pole widzenia", right: true, shift: false, steps: +1);
        yield return SliderKey("pauza Pole widzenia", right: true, shift: true, steps: +4);
        yield return SliderDelete("pauza Pole widzenia");

        yield return Goto("pauza: Ustawienia gry", Named("Button Options Game"));
        yield return EnterOn("pauza: Ustawienia gry", Named("Button Options Game"), PauseScreen("Location Options Game"));
        yield return Ask("pauza, Ustawienia gry: F3", Keys.Info3);
        yield return Walk("pauza, Ustawienia gry: każda pozycja", ItemCount);
        yield return Do("pauza, Ustawienia gry: lista pozycji", () => LogPauseItems("pauza, Ustawienia gry"));
        yield return Goto("pauza: Napisy", Named("Button EverSub"));
        yield return SliderKey("pauza Napisy", right: true, shift: false, steps: +1);
        yield return SliderKey("pauza Napisy", right: false, shift: false, steps: -1);
        yield return Goto("pauza: Głos gracza", Named("Button VoicePlayer"));
        yield return SliderKey("pauza Głos gracza", right: true, shift: false, steps: +1);
        yield return SliderKey("pauza Głos gracza", right: false, shift: false, steps: -1);
        yield return BackTo("pauza: z Ustawień gry", PauseScreen("Location Menu"));

        yield return Goto("pauza: Grafika", Named("Button Options Graphics"));
        yield return EnterOn("pauza: Grafika", Named("Button Options Graphics"), PauseScreen("Location Options Graphics"));
        yield return Ask("pauza, Grafika: F3", Keys.Info3);
        yield return Do("pauza, Grafika: lista pozycji", () => LogPauseItems("pauza, Grafika"));
        yield return BackTo("pauza: z Grafiki", PauseScreen("Location Menu"));

        yield return Goto("pauza: Tryb fotograficzny", Named("Button Photomod"));
        yield return new Step
        {
            Name = "pauza: tryb fotograficzny dostępny?",
            Run = () =>
            {
                if (!Interactable(Focus()))
                {
                    string said = Speech.RecentText("focus", 10.0) ?? string.Empty;
                    C(said.Contains(Strings.T("state.disabled")), $"tryb fotograficzny w tej chwili gry nieczynny; mod mówi: {said}");
                    return St.Done;
                }
                Plan.InsertRange(_i + 1, Soft(PhotoSteps()));
                return St.Done;
            },
        };

        yield return new Step
        {
            Name = "pauza: Escape gry do rozgrywki",
            Timeout = 20f,
            Settle = false,
            Run = () =>
            {
                if (ScreenTracker.CurrentId == "gameplay")
                {
                    string said = Speech.RecentText("screen", 10.0) ?? string.Empty;
                    _backToGameSaid = said.StartsWith(Strings.T("msg.back_to_game"), StringComparison.Ordinal);
                    C(_backToGameSaid, $"Escape w pauzie wrócił do gry; mod powiedział: {said}");
                    return St.Done;
                }
                if (_count == 0 && InPause()) { GameKey("Cancel", KeyCode.Escape, false, 0.5f); return St.Wait; }
                return St.Wait;
            },
        };
    }

    private static IEnumerable<Step> PhotoSteps()
    {
        yield return EnterOn("pauza: Tryb fotograficzny", Named("Button Photomod"), () => ScreenTracker.CurrentId == ScreenTracker.PhotoId, timeout: 20f, allowPhoto: true);
        yield return WaitFor("tryb fotograficzny: nazwa i zaznaczenie", () => ScreenTracker.CurrentId == ScreenTracker.PhotoId && FocusWatcher.LastAnnounced != IntPtr.Zero, timeout: 15f, stable: 1.5f);
        yield return Do("tryb fotograficzny: pierwsze zdanie", () =>
        {
            string said = Speech.RecentText("focus", 15.0) ?? string.Empty;
            C(said.StartsWith(Strings.T("screen.photo"), StringComparison.Ordinal), $"tryb fotograficzny: pierwsze zdanie zaczyna się nazwą ekranu: {said}");
        });
        yield return Ask("tryb fotograficzny: F1, F3", Keys.Info1, Keys.Info3);
        yield return Walk("tryb fotograficzny: każda pozycja", ItemCount);
        yield return Do("tryb fotograficzny: lista pozycji", () => LogPauseItems("tryb fotograficzny"));
        yield return Goto("tryb fotograficzny: Jasność", Named("Button Bright"));
        yield return PhotoSliderKey("Jasność", right: true, shift: false, steps: +1);
        yield return PhotoSliderKey("Jasność", right: false, shift: true, steps: -4);
        yield return PhotoSliderDelete("Jasność");
        yield return BackTo("tryb fotograficzny: wyjście", () => ScreenTracker.CurrentId == "gameplay" || InPause(), timeout: 15f);
        yield return Do("tryb fotograficzny: po wyjściu", () =>
        {
            _afterPhoto = ScreenTracker.CurrentId;
            C(true, $"Backspace opuścił tryb fotograficzny; ekran po wyjściu: {UiText.LogName(_afterPhoto)}");
            if (_afterPhoto == "gameplay")
                Plan.InsertRange(_i + 1, Soft(new[] { ReopenPause() }));
        }, settle: false);
    }

    private static Step ReopenPause()
    {
        float lastTry = -10f;
        return new Step
        {
            Name = "pauza: ponowne otwarcie po trybie fotograficznym",
            Timeout = 30f,
            Settle = false,
            Run = () =>
            {
                if (InPause()) return St.Done;
                if (Now - lastTry >= 3f && ScreenTracker.CurrentId == "gameplay")
                {
                    lastTry = Now;
                    TestInput.Active = true;
                    TestInput.Tap("Cancel", ModLog.LineNo, 0);
                }
                return St.Wait;
            },
        };
    }

    private static void LogPauseItems(string name)
    {
        _visit = new Visit { Name = name, Entered = true, Returned = true };
        LogCurrent(name);
        _visit.F3Ok = !string.IsNullOrWhiteSpace(Speech.RecentText("f3", 60.0)) || !string.IsNullOrWhiteSpace(Speech.RecentText("focus", 60.0));
        Visits.Add(_visit);
    }

    private static int _loadingBefore;

    private static int _confirmSaidBefore, _confirmDroppedBefore, _confirmSpokenBefore;

    private static void MarkConfirm()
    {
        _confirmSaidBefore = ListConfirm.Said;
        _confirmDroppedBefore = ListConfirm.Dropped;
        _confirmSpokenBefore = Speech.SpokenCount;
    }

    private static void CheckConfirm(string name, string label, bool reload, bool voice)
    {
        int said = ListConfirm.Said - _confirmSaidBefore, dropped = ListConfirm.Dropped - _confirmDroppedBefore;
        if (reload)
        {
            C(said == 0 && dropped == 1, $"{name}: po zatwierdzeniu {label} odpowiedzią jest zdanie o zmianie języka, bez drugiego zdania (potwierdzeń {said}, pominiętych {dropped}; {ListConfirm.LastNote})");
            return;
        }
        string expected = Strings.T("hist.confirmed", label);
        string text = Speech.RecentText("value", 15.0) ?? string.Empty;
        int spoken = Speech.SpokenCount - _confirmSpokenBefore;
        C(said == 1 && dropped == 0 && text == expected && spoken == 1,
            $"{name}: po zatwierdzeniu {label} jedno zdanie: {text} (zdań od Entera {spoken}, potwierdzeń {said}, pominiętych {dropped}; {ListConfirm.LastNote})");
        if (voice) C(ListConfirm.LastAfterSample, $"{name}: zdanie padło po końcu próbki głosu ({ListConfirm.LastNote})");
    }

    private static IEnumerable<Step> ConfirmCurrentResolution()
    {
        string current = null;
        Func<GameObject, bool> isCurrent = go => current != null && LabelOf(go) == current;
        yield return Do("Rozdzielczość: bieżąca wartość", () =>
        {
            current = ItemReader.ListOriginValue;
            Log("TEST-INFO", $"Rozdzielczość: bieżąca wartość wiersza: {current ?? "brak"}");
        });
        yield return Goto("Rozdzielczość: bieżąca wartość", isCurrent, max: 40);
        yield return Do("Rozdzielczość: przed wyborem", MarkConfirm);
        yield return EnterOn("Rozdzielczość: zatwierdzenie bieżącej wartości", isCurrent, () => ScreenTracker.CurrentId == "options-list");
        yield return Do("Rozdzielczość: zdanie po zatwierdzeniu", () => CheckConfirm("Rozdzielczość", current, reload: false, voice: false));
    }

    private static IEnumerable<Step> ResolutionConfirmFromMenu()
    {
        yield return Goto("Ustawienia", Named("Button Settings"));
        yield return EnterOn("Ustawienia", Named("Button Settings"), Screen("Location MainOptions"));
        yield return Goto("Grafika", Named("Button Option Graphics"));
        yield return EnterOn("Grafika", Named("Button Option Graphics"), Screen("Location Options Graphics"));
        yield return Goto("Rozdzielczość", Named("Button Resolution"));
        yield return EnterOn("Rozdzielczość: lista", Named("Button Resolution"), () => ScreenTracker.CurrentId == "options-list");
        foreach (var s in ConfirmCurrentResolution()) yield return s;
        yield return BackTo("Rozdzielczość: Backspace z listy", Screen("Location Options Graphics"));
        yield return BackTo("Grafika", Screen("Location MainOptions"));
        yield return BackTo("Ustawienia", IsMain);
    }

    private static IEnumerable<Step> ChangeList(string name, string button, string label, Func<bool> applied, bool? english)
    {
        yield return Goto(name, Named(button));
        yield return EnterOn(name + ": lista", Named(button), () => ScreenTracker.CurrentId == "options-list");
        yield return Goto($"{name}: {label}", go => LabelOf(go) == label, max: 60);
        yield return Do($"{name}: przed wyborem", () => { _loadingBefore = _menuLoadingSeen; MarkConfirm(); });
        yield return EnterOn($"{name}: {label}", go => LabelOf(go) == label,
            () => applied() && (IsMain() || ScreenTracker.CurrentId == "options-list") && (english == null || _menuLoadingSeen > _loadingBefore), timeout: 40f);
        yield return WaitFor($"{name}: ekran po zmianie", () => IsMain() || ScreenTracker.CurrentId == "options-list", timeout: 20f, stable: 1.5f);
        yield return Do($"{name}: sprawdzenie na liście", () =>
        {
            C(applied(), $"{name}: zmienione na {label} (język {GameRefs.GameLanguage}, głos {GameRefs.GameVoice})");
            if (english != null)
            {
                string said = Speech.RecentText("focus", 10.0) ?? string.Empty;
                C(_menuLoadingSeen > _loadingBefore, $"{name}: mod czekał na tłumaczenie (stan menu-loading widziany {_menuLoadingSeen - _loadingBefore} raz)");
                bool englishTitle = said.StartsWith("Language", StringComparison.OrdinalIgnoreCase);
                bool polishTitle = said.StartsWith("Język", StringComparison.OrdinalIgnoreCase);
                C(english.Value ? englishTitle : polishTitle, $"{name}: po zmianie nazwa ekranu w nowym języku ({(english.Value ? "angielski" : "polski")}): {said}");
            }
        });
        yield return Do($"{name}: zdanie po zatwierdzeniu", () => CheckConfirm(name, label, reload: english != null, voice: english == null));
        yield return new Step
        {
            Name = $"{name}: powrót do menu",
            Run = () =>
            {
                if (IsMain()) return St.Done;
                if (_count == 0) { Press(Keys.Back, 0.6f); return St.Wait; }
                return St.Wait;
            },
        };
        yield return WaitFor($"{name}: menu", IsMain, timeout: 20f, stable: 1f);
        if (english != null)
        {
            yield return Do($"{name}: wiersz w menu", () =>
            {
                string said = Speech.RecentText("focus", 10.0) ?? string.Empty;
                bool englishLabel = said.IndexOf("Language", StringComparison.OrdinalIgnoreCase) >= 0;
                bool polishLabel = said.IndexOf("Język", StringComparison.OrdinalIgnoreCase) >= 0;
                C(english.Value ? englishLabel && !polishLabel : polishLabel, $"{name}: w menu etykieta wiersza w nowym języku ({(english.Value ? "angielski" : "polski")}): {said}");
            });
        }
    }

    private static void CrossCheck()
    {
        var ctx = MenuModel.Build("loc:" + MenuModel.AchievementsName);
        var entries = ctx?.Items.Where(i => i.Achievement).ToList() ?? new List<MenuItem>();
        Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<DataAchievementsValues> data = null;
        try
        {
            foreach (var ac in Resources.FindObjectsOfTypeAll<AchievementsController>())
            {
                var d = ac == null ? null : ac.dataAchievements;
                if (d == null || d.Length == 0) continue;
                if (data == null || d.Length == entries.Count) data = d;
            }
        }
        catch (Exception ex) { Log("TEST-INFO", "odczyt AchievementsController: " + ModLog.FirstLine(ex.Message)); }
        C(data != null && data.Length == entries.Count, $"Osiągnięcia: wpisów na ekranie {entries.Count}, w danych gry {(data == null ? "brak" : data.Length.ToString())}");
        if (data == null) return;
        int wrong = 0, hidden = 0;
        for (int i = 0; i < entries.Count && i < data.Length; i++)
        {
            bool dataGot = data[i] != null && data[i].get;
            bool? modGot = AchievementEntry.Got(entries[i].Go);
            bool h = AchievementEntry.NameHidden(entries[i].Go);
            if (h) hidden++;
            string label = AchievementEntry.Label(entries[i].Go, true, out _);
            bool ok = modGot == dataGot && (!h || label == Strings.T("ach.hidden_name"));
            if (!ok) { wrong++; Log("TEST-INFO", $"Osiągnięcia, wpis {i + 1}: dane gry {(dataGot ? "zdobyte" : "niezdobyte")}, ikona {(modGot == null ? "nieczytelna" : modGot.Value ? "zdobyte" : "niezdobyte")}, napis {(h ? "„???”" : "nazwa")}"); }
        }
        C(wrong == 0, $"Osiągnięcia: stan z ikony zgodny z polem get i „Nazwa ukryta” przy „???” we wszystkich wpisach (niezgodnych {wrong}, z nazwą ukrytą {hidden})");
    }

    private static bool _kasety;
    private static string _voiceAtBoot = string.Empty;
    private static bool _voiceModeAtBoot;
    private static readonly List<IntPtr> CardCassettes = new();
    private static int _saidBefore, _detailsBefore, _descBefore, _unchangedBefore;
    private static string _screenBefore, _firstCard;

    private static string W(string what) => string.IsNullOrEmpty(what) ? string.Empty : $" ({what})";

    private static bool OnList(bool cassettes)
    {
        GameObject want = null;
        try { var m = GameRefs.Menu; want = m == null ? null : cassettes ? m.menuPersonagesCartridge : m.menuPersonagesMita; } catch { }
        var loc = Ctx()?.Location;
        if (want == null || loc == null) return false;
        try { return loc.Pointer == want.Pointer || UiText.SafeName(loc) == UiText.SafeName(want); } catch { return false; }
    }

    private static bool OnCassettes() => GalleryList() && OnList(true);
    private static bool OnOtherList() => GalleryList() && OnList(false);

    private static string Prefix(string key) => Strings.T(key, "\u0001").Split('\u0001')[0];

    private static IEnumerable<Step> ToCassettes(string when)
    {
        yield return Goto("Postacie", Named("Button Personages"));
        yield return EnterOn($"Postacie ({when})", Named("Button Personages"), GalleryList);
        yield return Do($"kasety: która lista ({when})", () =>
        {
            bool cass = OnList(true);
            Log("TEST-INFO", $"kasety ({when}): Postacie otworzyły {(cass ? "listę kaset" : OnList(false) ? "drugą listę" : "nieznaną listę")}: {UiText.LogName(ScreenTracker.CurrentId)}");
            if (cass) return;
            Plan.InsertRange(_i + 1, new[]
            {
                Goto("przełącznik kategorii", go => HasClick(go, "ChangeKategoryPersonages")),
                EnterOn($"przełącznik kategorii do kaset ({when})", go => HasClick(go, "ChangeKategoryPersonages"), OnCassettes, timeout: 20f),
            });
        });
    }

    private static Step EnterCassette(string label, IntPtr target, string what = null) => new()
    {
        Name = $"Enter na kasecie: {label}{W(what)}",
        Timeout = 20f,
        Run = () =>
        {
            if (_count == 0)
            {
                var cur = Focus();
                if (cur == null || cur.Pointer != target) { C(false, $"kasety: Enter miał paść na {label}, a zaznaczone jest {UiText.LogName(UiText.SafeName(cur))}"); return St.Done; }
                string bad = Forbidden(cur, false);
                if (bad != null) { Bad($"Enter na kasecie {label} zatrzymany przed naciśnięciem: {bad}"); return St.Wait; }
                _saidBefore = GalleryCard.Said;
                _unchangedBefore = GalleryCard.Unchanged;
                _screenBefore = ScreenTracker.CurrentId;
                Press(KeyCode.Return, 0.5f);
                return St.Wait;
            }
            CheckEnterCount("kaseta " + label);
            var o = GalleryCard.Last;
            if (o == GalleryCard.Outcome.Card || o == GalleryCard.Outcome.LateCard)
            {
                string card = FullMenu.CardText();
                string said = Speech.RecentText("details", 3.0);
                string name = FullMenu.CardName();
                var f = Focus();
                C(o == GalleryCard.Outcome.Card, $"kasety, {label}{W(what)}: karta powiedziana {(o == GalleryCard.Outcome.Card ? "od razu po kliknięciu" : "dopiero po chwili")}");
                C(GalleryCard.Said == _saidBefore + 1 && card != null && said == card,
                    $"kasety, {label}{W(what)}: jedno zdanie z całą kartą, ten sam tekst co na karcie (na karcie {(card == null ? "nic" : Redaction.Placeholder(card))}, powiedziane {(said == null ? "nic" : Redaction.Placeholder(said))}, kart {GalleryCard.Said - _saidBefore})");
                C(f != null && FullMenu.SameName(LabelOf(f), name), $"kasety, {label}{W(what)}: nazwa na karcie „{name}” równa etykiecie pozycji");
                C(ScreenTracker.CurrentId == _screenBefore && f != null && f.Pointer == target, $"kasety, {label}{W(what)}: ekran i zaznaczenie bez zmian");
                if (!CardCassettes.Contains(target)) CardCassettes.Add(target);
            }
            else
            {
                bool moved = ScreenTracker.CurrentId != _screenBefore;
                Log("TEST-INFO", $"kasety, {label}{W(what)}: bez karty, wynik {o}, ekran {(moved ? "zmieniony (ekran oglądania)" : "bez zmian")}");
                C(o != GalleryCard.Outcome.Nothing && GalleryCard.Unchanged == _unchangedBefore, $"kasety, {label}{W(what)}: bez karty, ale z odpowiedzią (wynik {o})");
                if (moved) Plan.InsertRange(_i + 1, new[] { BackTo($"z ekranu oglądania do listy kaset ({label})", OnCassettes) });
            }
            return St.Done;
        },
    };

    private static Step EnterSeries(string label, IntPtr target, int n) => new()
    {
        Name = $"kasety: {n} Entery co 0,15 s na {label}",
        Settle = false,
        Timeout = 15f,
        Run = () =>
        {
            if (_count == 0) _saidBefore = GalleryCard.Said;
            if (_count < n)
            {
                var cur = Focus();
                if (cur == null || cur.Pointer != target) { C(false, $"kasety: seria Enterów miała paść na {label}"); _enterTarget = IntPtr.Zero; return St.Done; }
                Press(KeyCode.Return, 0.15f);
                return St.Wait;
            }
            if (GalleryCard.Pending) return St.Wait;
            _enterTarget = IntPtr.Zero;
            C(GalleryCard.Said == _saidBefore + n && GalleryCard.Last == GalleryCard.Outcome.Card,
                $"kasety, {label}: seria {n} Enterów co 0,15 s: kart powiedzianych od razu {GalleryCard.Said - _saidBefore} z {n}");
            return St.Done;
        },
    };

    private static Step EnterLocked(string label, IntPtr target) => new()
    {
        Name = "kasety: Enter na kasecie zablokowanej",
        Run = () =>
        {
            if (_count == 0)
            {
                var cur = Focus();
                if (cur == null || cur.Pointer != target) { C(false, $"kasety: Enter miał paść na kasecie zablokowanej ({label})"); return St.Done; }
                _saidBefore = GalleryCard.Said;
                Press(KeyCode.Return, 0.6f);
                return St.Wait;
            }
            string said = Speech.RecentText("focus", 3.0) ?? string.Empty;
            C(said == Strings.T("msg.unavailable") && GalleryCard.Said == _saidBefore && _enterHits == 0,
                $"kasety: Enter na kasecie zablokowanej ({label}): „{said}”, przycisk naciśnięty {_enterHits} raz(y), kart {GalleryCard.Said - _saidBefore}");
            _enterTarget = IntPtr.Zero;
            return St.Done;
        },
    };

    private static void BuildRunKasety()
    {
        Plan.AddRange(MenuStart());
        Plan.Add(Do("kasety: stan zastany", () =>
        {
            _voiceAtBoot = VoiceRefs.LanguageVoice ?? string.Empty;
            _voiceModeAtBoot = Speech.VoiceModeOn;
            Log("TEST-INFO", $"kasety: głos dubbingu zastany „{(_voiceAtBoot.Length == 0 ? "wyłączony" : _voiceAtBoot)}”, tryb mowy przy dubbingu {(_voiceModeAtBoot ? "włączony" : "wyłączony")}, VoiceLineMode {Story.VoiceWatcher.Setting}, mowa moda {(Settings.Enabled.Value ? "włączona" : "wyłączona")}");
        }));
        Plan.AddRange(ToCassettes("pierwsze wejście"));
        Plan.Add(new Step
        {
            Name = "kasety: plan na stanie gry",
            Run = () =>
            {
                var ctx = Ctx();
                if (ctx == null || !OnList(true)) { Bad("trasa kasety: lista kaset nie jest otwarta"); return St.Wait; }
                _visit = null;
                LogCurrent("kasety");
                var gallery = ctx.Items.Where(i => IsPersonage(i.Go)).ToList();
                var open = gallery.Where(i => Interactable(i.Go)).ToList();
                var locked = gallery.FirstOrDefault(i => !Interactable(i.Go));
                Log("TEST-INFO", $"kasety: pozycji galerii {gallery.Count}, odblokowanych {open.Count} ({string.Join(", ", open.Select(i => LabelOf(i.Go)))}), zablokowanych {gallery.Count - open.Count}");
                if (open.Count == 0) { Fail("trasa kasety: żadna kaseta nie jest odblokowana; na tym stanie gry nie ma czego sprawdzić"); return St.Wait; }
                var steps = new List<Step>();
                foreach (var it in open)
                {
                    IntPtr p = it.Ptr;
                    string l = LabelOf(it.Go);
                    steps.Add(Goto(l, go => go != null && go.Pointer == p));
                    steps.Add(EnterCassette(l, p, "pierwszy"));
                }
                IntPtr lp = locked?.Ptr ?? IntPtr.Zero;
                string ll = locked == null ? null : LabelOf(locked.Go);
                steps.Add(Do("kasety: dalszy plan", () => PlanAfterCards(lp, ll)));
                Plan.InsertRange(_i + 1, steps);
                return St.Done;
            },
        });
    }

    private static void PlanAfterCards(IntPtr locked, string lockedLabel)
    {
        if (CardCassettes.Count == 0) { Fail("trasa kasety: żadna odblokowana kaseta nie pokazała karty"); return; }
        IntPtr a = CardCassettes[0], z = CardCassettes[^1];
        var ctx = Ctx();
        string la = ctx?.Items.FirstOrDefault(i => i.Ptr == a) is MenuItem ia ? LabelOf(ia.Go) : "kaseta A";
        string lz = ctx?.Items.FirstOrDefault(i => i.Ptr == z) is MenuItem iz ? LabelOf(iz.Go) : "kaseta Z";
        Func<GameObject, bool> isA = go => go != null && go.Pointer == a;
        Log("TEST-INFO", $"kasety: kart {CardCassettes.Count}; kaseta A to {la}, karta na ekranie należy do {lz}");
        var s = new List<Step>();

        s.Add(new Step
        {
            Name = "kasety: strzałka w dół zaraz po karcie",
            Run = () =>
            {
                if (_count == 0) { _detailsBefore = FullMenu.DetailsRead; Log("TEST-MARK", "strzałka po karcie"); Press(KeyCode.DownArrow, ArrowGap); return St.Wait; }
                var f = Focus();
                var c2 = Ctx();
                var item = c2?.ItemFor(f) ?? new MenuItem { Go = f, Button = f?.GetComponent<ButtonMouseClick>() };
                string d = f == null || c2 == null ? string.Empty : ItemReader.Describe(c2, item, true, out _, extras: true) ?? string.Empty;
                string said = Speech.RecentText("focus", 3.0) ?? string.Empty;
                C(f != null && f.Pointer != z && !d.Contains(Strings.T("msg.details_f2")) && !said.Contains(Strings.T("msg.details_f2")),
                    $"kasety: po strzałce sąsiad kasety {lz} bez uwagi o dwóch F2: {said}");
                return St.Done;
            },
        });
        s.Add(DoubleF2("kasety: sąsiad, F2 dwa razy"));
        s.Add(Do("kasety: sąsiad, drugie F2", () =>
        {
            CheckSecondF2("kasety, sąsiad kasety z kartą");
            C(FullMenu.DetailsRead == _detailsBefore, $"kasety: dwa F2 na sąsiedzie nie czytają cudzej karty (odczytów karty {FullMenu.DetailsRead - _detailsBefore})");
        }));

        s.Add(Goto(la, isA));
        s.Add(Do($"kasety: {la} przed Enterem", () =>
        {
            var f = Focus();
            var c2 = Ctx();
            var item = c2?.ItemFor(f) ?? new MenuItem { Go = f, Button = f?.GetComponent<ButtonMouseClick>() };
            string d = f == null || c2 == null ? string.Empty : ItemReader.Describe(c2, item, true, out _, extras: true) ?? string.Empty;
            bool owner = a == z;
            C(d.Contains(Strings.T("msg.details_f2")) == owner, $"kasety, {la}: uwaga o dwóch F2 {(owner ? "jest (karta tej kasety)" : "nie ma (na ekranie karta innej kasety)")}: {d}");
        }));

        s.Add(EnterCassette(la, a, "po powrocie"));
        s.Add(Do("kasety: znacznik drugiego Entera", () => { _firstCard = FullMenu.CardText(); Log("TEST-MARK", "drugi Enter"); }));
        s.Add(EnterCassette(la, a, "drugi"));
        s.Add(Do("kasety: drugi Enter, ta sama karta", () =>
        {
            string d = Speech.RecentText("details", 3.0);
            C(_firstCard != null && d == _firstCard, $"kasety, {la}: drugi Enter czyta tę samą kartę jeszcze raz od początku ({(d == null ? "nic" : Redaction.Placeholder(d))})");
        }));
        s.Add(EnterSeries(la, a, 3));

        s.Add(Ask("kasety: F1 przy karcie", Keys.Info1));
        s.Add(Do("kasety: F1 sprawdzenie", () =>
        {
            string f1 = Speech.RecentText("f1", 5.0) ?? string.Empty;
            string n = FullMenu.CardName();
            C(n != null && f1.EndsWith(Strings.T("msg.card_open", n), StringComparison.Ordinal), $"kasety: F1 przy karcie: {f1}");
        }));
        s.Add(Ask("kasety: F2 raz", Keys.Info2));
        s.Add(Do("kasety: F2 sprawdzenie", () =>
        {
            string f2 = Speech.RecentText("f2", 5.0) ?? string.Empty;
            C(f2.Contains(Strings.T("msg.details_f2")), $"kasety, {la}: F2 z uwagą o dwóch F2: {f2}");
            _detailsBefore = FullMenu.DetailsRead;
        }));
        s.Add(DoubleF2("kasety: F2 dwa razy na kasecie z kartą"));
        s.Add(Do("kasety: dwa F2 sprawdzenie", () =>
        {
            string d = Speech.RecentText("details", 3.0);
            string card = FullMenu.CardText();
            C(FullMenu.DetailsRead == _detailsBefore + 1 && card != null && d == card, $"kasety, {la}: dwa F2 czytają kartę ({(card == null ? "karty nie ma" : Redaction.Placeholder(card))}, odczytów {FullMenu.DetailsRead - _detailsBefore})");
        }));
        s.Add(Ask("kasety: F3", Keys.Info3));
        s.Add(Do("kasety: F3 sprawdzenie", () =>
        {
            string f3 = Speech.RecentText("f3", 5.0) ?? string.Empty;
            var c2 = Ctx();
            string title = c2 == null ? string.Empty : MenuModel.Title(c2, out _).TrimEnd('.', ' ');
            string card = FullMenu.Card(out _, out bool icon);
            string expect = card == null ? null : Strings.T("f3.card", card);
            int at = expect == null ? -1 : f3.IndexOf(expect, StringComparison.Ordinal);
            C(title.Length > 0 && f3.StartsWith(title, StringComparison.Ordinal) && at > 0 && at <= title.Length + 3,
                $"kasety: F3 zaczyna się tytułem ekranu „{title}”, a zaraz po nim karta (karta od znaku {at})");
            C(!icon || f3.Contains(Strings.T("f3.card_icon")), $"kasety: F3 ze zdaniem o obrazku, gdy na karcie jest obrazek kasety (obrazek {(icon ? "jest" : "nie ten albo brak")})");
            Log("TEST-INFO", $"kasety: F3 ma {f3.Length} znaków; obrazek na karcie: {(icon ? "kaseta do konsoli" : "inny albo brak")}");
        }));

        s.Add(Ask("kasety: pomoc klawiszy", Keys.Help));
        s.Add(Do("kasety: pomoc klawiszy sprawdzenie", () =>
        {
            string h = Speech.RecentText("help", 5.0) ?? string.Empty;
            C(h.Contains(Strings.T("help.menu.move")) && h.Contains(Strings.T("help.more", Keys.Name(Keys.Help))), $"kasety: pomoc klawiszy mówi klawisze menu: {h}");
            Keys.Inject(Keys.Help); Keys.Inject(Keys.Help); Keys.Inject(Keys.Help);
        }));
        s.Add(Ask("kasety: F1 po pomocy klawiszy", Keys.Info1));
        s.Add(Do("kasety: pomoc klawiszy trzy razy sprawdzenie", () =>
        {
            string h = Speech.RecentText("help", 8.0) ?? string.Empty;
            C(h.StartsWith(Strings.T("help.all.silence"), StringComparison.Ordinal) && h.Contains(Strings.T("help.all.settings")), $"kasety: trzecie szybkie naciśnięcie mówi klawisze działające wszędzie: {h}");
        }));

        if (locked != IntPtr.Zero)
        {
            s.Add(Goto("kaseta zablokowana", go => go != null && go.Pointer == locked));
            s.Add(EnterLocked(lockedLabel, locked));
        }
        else s.Add(Do("kasety: zablokowanej nie ma", () => Log("TEST-INFO", "kasety: wszystkie kasety odblokowane; Enteru na zablokowanej nie ma jak sprawdzić")));

        s.Add(Goto(la, isA));
        s.Add(Do("kasety: głos na czas fazy", () => TestVoice.SetForMenu(_voiceAtBoot.Length == 0 ? "Polish" : string.Empty)));
        s.Add(WaitFor("kasety: tryb mowy po zmianie głosu", () => true, timeout: 5f, stable: 0.8f));
        s.Add(Do("kasety: tryb mowy w fazie", () =>
        {
            bool on = Speech.VoiceModeOn;
            Log("TEST-INFO", $"kasety: faza {(_voiceAtBoot.Length == 0 ? "z dubbingiem" : "bez dubbingu")}: głos „{VoiceRefs.LanguageVoice}”, tryb mowy przy dubbingu {(on ? "włączony" : "wyłączony")} (VoiceLineMode {Story.VoiceWatcher.Setting})");
            if (Story.VoiceWatcher.Setting != Story.VoiceWatcher.LineMode.Read) C(on != _voiceModeAtBoot, $"kasety: tryb mowy przy dubbingu zmieniony na czas fazy ({(_voiceModeAtBoot ? "włączony" : "wyłączony")} -> {(on ? "włączony" : "wyłączony")})");
            Log("TEST-MARK", "dubbing");
        }));
        s.Add(EnterCassette(la, a, _voiceAtBoot.Length == 0 ? "z dubbingiem" : "bez dubbingu"));
        s.Add(Do("kasety: głos z powrotem", () => TestVoice.Restore()));
        s.Add(WaitFor("kasety: tryb mowy po powrocie głosu", () => true, timeout: 5f, stable: 0.8f));
        s.Add(Do("kasety: tryb mowy po powrocie", () =>
            C(Speech.VoiceModeOn == _voiceModeAtBoot && (VoiceRefs.LanguageVoice ?? string.Empty) == _voiceAtBoot,
                $"kasety: głos i tryb mowy wróciły do zastanych (głos „{VoiceRefs.LanguageVoice}”, tryb {(Speech.VoiceModeOn ? "włączony" : "wyłączony")})")));

        s.Add(BackTo("kasety do menu głównego", IsMain));
        s.Add(Do("kasety: po Backspace", () =>
        {
            C(FullMenu.CardText() == null, "kasety: po Backspace karty nie ma na ekranie");
            Log("TEST-INFO", $"kasety: po Backspace mod powiedział: {Speech.RecentText("focus", 5.0) ?? Speech.RecentText("screen", 5.0) ?? "(nic w focus ani screen)"}");
        }));
        s.Add(Ask("kasety: F1 w menu głównym", Keys.Info1));
        s.Add(Do("kasety: F1 w menu głównym, sprawdzenie", () =>
        {
            string f1 = Speech.RecentText("f1", 5.0) ?? string.Empty;
            C(f1.Length > 0 && !f1.Contains(Prefix("msg.card_open")), $"kasety: F1 w menu głównym bez zdania o karcie: {f1}");
        }));

        s.AddRange(ToCassettes("drugie wejście"));
        s.Add(Goto(la, isA));
        s.Add(EnterCassette(la, a, "przed zmianą kategorii"));
        s.Add(Goto("przełącznik kategorii", go => HasClick(go, "ChangeKategoryPersonages")));
        s.Add(EnterOn("przełącznik kategorii do drugiej listy", go => HasClick(go, "ChangeKategoryPersonages"), OnOtherList, timeout: 20f));
        s.Add(Do("kasety: druga lista", () =>
        {
            string card = FullMenu.CardText();
            Log("TEST-INFO", $"kasety: po zmianie kategorii karta kasety {(card != null ? "zostaje na ekranie" : "zgasła")} (wniosek z kodu gry: zostaje)");
            string said = Speech.RecentText("focus", 5.0) ?? string.Empty;
            C(!said.Contains(Strings.T("msg.details_f2")), $"kasety: pierwsze zdanie na drugiej liście bez uwagi o dwóch F2: {said}");
        }));
        s.Add(Ask("kasety: F1 na drugiej liście", Keys.Info1));
        s.Add(Do("kasety: F1 na drugiej liście, sprawdzenie", () =>
        {
            string f1 = Speech.RecentText("f1", 5.0) ?? string.Empty;
            bool card = FullMenu.CardText() != null;
            C(f1.Length > 0 && f1.Contains(Prefix("msg.card_open")) == card, $"kasety: F1 na drugiej liście mówi o karcie dokładnie wtedy, gdy jest na ekranie (karta {(card ? "jest" : "nie ma")}): {f1}");
        }));
        s.Add(Do("kasety: pierwsza pozycja drugiej listy", () =>
        {
            var first = Ctx()?.Items.FirstOrDefault(i => IsPersonage(i.Go));
            if (first == null) { C(false, "kasety: na drugiej liście nie ma pozycji galerii"); return; }
            IntPtr p = first.Ptr;
            string lf = LabelOf(first.Go);
            Plan.InsertRange(_i + 1, new[]
            {
                Goto("pierwsza pozycja drugiej listy", go => go != null && go.Pointer == p),
                Do("kasety: pierwsza pozycja drugiej listy, opis", () =>
                {
                    var f = Focus();
                    var c2 = Ctx();
                    var item = c2?.ItemFor(f) ?? new MenuItem { Go = f, Button = f?.GetComponent<ButtonMouseClick>() };
                    string d = f == null || c2 == null ? string.Empty : ItemReader.Describe(c2, item, true, out _, extras: true) ?? string.Empty;
                    C(f != null && f.Pointer == p && !d.Contains(Strings.T("msg.details_f2")), $"kasety: pierwsza pozycja drugiej listy ({lf}) bez cudzej uwagi o dwóch F2: {d}");
                    _detailsBefore = FullMenu.DetailsRead;
                }),
                DoubleF2("kasety: pierwsza pozycja drugiej listy, F2 dwa razy"),
                Do("kasety: pierwsza pozycja drugiej listy, drugie F2", () =>
                {
                    CheckSecondF2("kasety, pierwsza pozycja drugiej listy");
                    C(FullMenu.DetailsRead == _detailsBefore, $"kasety: dwa F2 na pierwszej pozycji drugiej listy nie czytają karty kasety (odczytów {FullMenu.DetailsRead - _detailsBefore})");
                }),
            });
        }));
        s.Add(Do("kasety: profil postaci", () =>
        {
            var open = Ctx()?.Items.FirstOrDefault(i => IsPersonage(i.Go) && Interactable(i.Go));
            if (open == null) { Log("TEST-INFO", "kasety: na drugiej liście żadna pozycja nie jest czynna; profilu nie ma jak otworzyć"); return; }
            IntPtr p = open.Ptr;
            Func<GameObject, bool> isP = go => go != null && go.Pointer == p;
            Plan.InsertRange(_i + 1, new[]
            {
                Goto("czynna pozycja drugiej listy", isP),
                Do("kasety: przed profilem", () => { _descBefore = FullMenu.DescriptionsSaid; _saidBefore = GalleryCard.Said; _unchangedBefore = GalleryCard.Unchanged; }),
                EnterOn("czynna pozycja drugiej listy (profil postaci)", isP, GalleryView, timeout: 30f,
                    onTimeout: () => C(false, "kasety: ekran oglądania nie otworzył się w 30 s")),
                WaitFor("kasety: opis na ekranie oglądania", () => FullMenu.DescriptionsSaid > _descBefore, timeout: 10f,
                    onTimeout: () => C(false, "kasety: opis na ekranie oglądania nie padł w 10 s")),
                Do("kasety: profil postaci, sprawdzenie", () =>
                {
                    var o = GalleryCard.Last;
                    C(FullMenu.DescriptionsSaid > _descBefore, $"kasety: profil postaci jak dotąd: opis powiedziany sam po nazwie ekranu ({FullMenu.DescriptionsSaid - _descBefore})");
                    C(GalleryCard.Said == _saidBefore && GalleryCard.Unchanged == _unchangedBefore
                        && (o == GalleryCard.Outcome.Screen || o == GalleryCard.Outcome.Moved || o == GalleryCard.Outcome.Spoken),
                        $"kasety: przy profilu ani karta, ani „nic się nie zmieniło” (wynik {o})");
                    C(FullMenu.CardText() == null, "kasety: karta kasety zgasła przy otwarciu profilu");
                }),
                Ask("kasety: F3 na ekranie oglądania", Keys.Info3),
                Do("kasety: F3 na ekranie oglądania, sprawdzenie", () =>
                {
                    string f3 = Speech.RecentText("f3", 5.0) ?? string.Empty;
                    C(f3.Length > 0 && !f3.Contains(Prefix("f3.card")), $"kasety: F3 na ekranie oglądania bez karty kasety ({f3.Length} znaków)");
                }),
                BackTo("z ekranu oglądania do drugiej listy", OnOtherList),
            });
        }));
        s.Add(BackTo("druga lista do menu głównego", IsMain));
        Plan.InsertRange(_i + 1, s);
    }

    private static void CheckKasety(List<string> lines)
    {
        static bool IsSayLine(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");
        static double Sec(string l)
        {
            if (l.Length < 12) return double.NaN;
            return TimeSpan.TryParseExact(l[..12], @"hh\:mm\:ss\.fff", System.Globalization.CultureInfo.InvariantCulture, out var t) ? t.TotalSeconds : double.NaN;
        }
        int Mark(string what) => lines.FindIndex(l => l.EndsWith(" TEST-MARK " + what, StringComparison.Ordinal));
        int NextKey(int from, string key) => from < 0 ? -1 : lines.FindIndex(from + 1, l => l.EndsWith(" KEY-TEST " + key, StringComparison.Ordinal));
        List<string> After(int k)
        {
            var r = new List<string>();
            for (int j = k + 1; j < lines.Count && !lines[j].Contains(" KEY-TEST "); j++) r.Add(lines[j]);
            return r;
        }

        int m = Mark("strzałka po karcie"), k = NextKey(m, "DownArrow");
        if (k < 0) C(false, "kasety: w logu nie ma strzałki po karcie");
        else
        {
            var seg = After(k);
            string first = seg.FirstOrDefault(IsSayLine) ?? string.Empty;
            int details = seg.Count(l => IsSayLine(l) && l.Contains("[details]"));
            C(first.Contains("[focus] ") && !first.Contains("[focus] +") && details == 0,
                $"kasety: strzałka po karcie: pierwsze zdanie to pozycja z przerwaniem czytania karty, karta nie wraca (zdań karty po strzałce {details})");
        }

        m = Mark("drugi Enter"); k = NextKey(m, "Return");
        if (k < 0) C(false, "kasety: w logu nie ma drugiego Entera");
        else
        {
            string first = After(k).FirstOrDefault(IsSayLine) ?? string.Empty;
            C(first.Contains("[details] ") && !first.Contains("[details] +"), "kasety: drugi Enter: karta od początku, z przerwaniem poprzedniego czytania");
        }

        m = Mark("dubbing"); k = NextKey(m, "Return");
        if (k < 0) C(false, "kasety: w logu nie ma Entera w fazie z drugim stanem dubbingu");
        else
        {
            var seg = After(k);
            string say = seg.FirstOrDefault(l => IsSayLine(l) && l.Contains("[details]"));
            double dt = say == null ? double.NaN : Sec(say) - Sec(lines[k]);
            int held = seg.Count(l => (l.Contains(" SAY-VHOLD ") || l.Contains(" SAY-HOLD ")) && l.Contains("[details]"));
            C(say != null && dt >= 0 && dt <= 0.3 && held == 0,
                $"kasety: w fazie z drugim stanem dubbingu karta po {(double.IsNaN(dt) ? "brak" : dt.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture))} s od Entera, bez wstrzymania ({held})");
        }

        string unchanged = Strings.T("msg.screen_unchanged");
        int saidUnchanged = lines.Count(l => IsSayLine(l) && l.Contains(unchanged));
        C(GalleryCard.Unchanged == 0 && saidUnchanged == 0, $"kasety: „{unchanged}” ani razu (licznik {GalleryCard.Unchanged}, w logu {saidUnchanged}): po każdym Enterze karta albo ekran oglądania");
        C(GalleryCard.NameMismatch == 0, $"kasety: nazwa na karcie zawsze równa etykiecie kasety (rozbieżności {GalleryCard.NameMismatch})");
        int cards = lines.Count(l => l.Contains(" GALLERY-CARD ") && l.Contains("karta powiedziana od razu po kliknięciu"));
        Log("TEST-INFO", $"kasety: kart powiedzianych od razu po kliknięciu {cards}, wszystkich {GalleryCard.Said}; odczytów karty dwoma F2 {FullMenu.DetailsRead}");
    }

    private static void Fail(string why, bool touchPrefs = true)
    {
        if (_done) return;
        _done = true;
        Log("TEST-FAIL", why);
        try { Log("TEST-FAIL-STATE", $"krok {_i + 1}, ekran moda {UiText.LogName(ScreenTracker.CurrentId)}, zaznaczenie {UiText.PathOf(Focus())}"); } catch { }
        TestVoice.Restore();
        Check();
        if (touchPrefs) PrefsGuard.End(final: true, why: "niepowodzenie testu w uruchomieniu " + _run);
        else Log("PREFS-END", "ustawień gry test nie ruszył (strażnik bez kopii)");
        _quitAt = Now + 3f;
    }

    private static void Finish()
    {
        if (_finishing) return;
        _finishing = true;
        _done = true;
        bool last = false;
        try { last = Settings.DevMenuRunLast.Value; } catch { }
        Log("TEST-DONE", $"przegląd pełnej gry skończony, {(_kasety ? "trasa kasety" : "uruchomienie " + _run)}{(last ? " (ostatnie)" : "; gra zamknie się za 3 s")}");
        TestVoice.Restore();
        Check();
        PrefsGuard.End(final: last, why: $"koniec uruchomienia {_run}");
        _quitAt = Now + 3f;
    }

    private static void Check()
    {
        string text;
        try
        {
            using var fs = new FileStream(ModLog.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            text = sr.ReadToEnd();
        }
        catch (Exception ex) { Log("TEST-CHECK", "FAIL nie da się przeczytać logu: " + ex.Message); return; }
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        static string Body(string l, string kind)
        {
            int i = l.IndexOf(" " + kind + " ", StringComparison.Ordinal);
            return i < 0 ? string.Empty : l[(i + kind.Length + 2)..];
        }
        bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");

        C(lines.Any(l => l.Contains(" EDITION ") && l.Contains("budowa moda: pełnej gry; gra: pełnej gry")), "wydanie rozpoznane: pełna gra, zgodne z budową");
        C(TestGuards.SelfCheckOk, "blokada Steam (a): prefiksy SteamUserStats założone, samosprawdzenie StoreStats zatrzymane");
        C(TestGuards.LayerBInstalled && TestGuards.FunctionalCheckOk == true, $"blokada Steam (b): AchievementCompleted i ClearAllAchievements pomijane; samosprawdzenie strukturalne i funkcjonalne ({(TestGuards.FunctionalCheckOk == true ? "przeszło" : "NIE przeszło")})");
        C(TestGuards.LayerDInstalled && TestGuards.ForbiddenStopped == 0, $"blokada (d): kasowanie zapisów, przeglądarka, wyjście z pauzy do menu, zdjęcie i folder zdjęć zatrzymywane i niewywołane (zatrzymań {TestGuards.ForbiddenStopped})");
        C(TestGuards.SteamBlockedFromGame == 0, $"blokada Steam (c): wywołań SteamUserStats z gry {TestGuards.SteamBlockedFromGame}");
        var ach = lines.Where(l => l.Contains(" ACH-EVENT ")).ToList();
        C(ach.All(l => l.Contains("pominięte")), $"zdarzenia osiągnięć: {ach.Count}, każde pominięte przed Steam");

        C(lines.Any(l => l.Contains(" MENU-KEYS ")) && FullMenu.KeyMoveCleared > 0, $"MENU-KEYS: keyMove gry w menu wyłączone ({FullMenu.KeyMoveCleared} razy)");
        C(_navChecked > 0 && _navWrong == 0, $"strzałki w górę i w dół podane modowi i grze: zaznaczenie o jedną pozycję ({_navChecked} sprawdzonych, niezgodnych {_navWrong})");
        if (_pointerPatch) C(_enterChecked > 0 && _enterWrong == 0, $"Enter podany modowi i grze: przycisk naciśnięty raz ({_enterChecked} sprawdzonych, niezgodnych {_enterWrong}; wszystkich wywołań PointerDown {_pointerDownsAll})");
        else Log("TEST-INFO", "licznik PointerDown nie wszedł; liczby naciśnięć Enter test nie sprawdził");

        C(PrefsGuard.Active, $"strażnik ustawień gry aktywny (tryb {PrefsGuard.Mode}, uruchomienie {_run}); wynik w wierszach PREFS-END");

        if (_run == 1)
        {
            C(_bootGameEntries <= 0, $"stan przed pierwszym uruchomieniem: ustawień gry w kluczu {Math.Max(_bootGameEntries, 0)} (wszystkich wpisów {Math.Max(_bootEntries, 0)}, reszta to wpisy wewnętrzne Unity, wyczyszczone przed startem)");
            C(_firstStartAtBoot == 0 && _sawLanguage, $"pierwsze uruchomienie: FirstStart przed sceną ładowania {_firstStartAtBoot}, ekran wyboru języka był");
            C(lines.Any(l => l.Contains(" FOCUS ") && l.Contains("Location Menu/Button Continue") && l.Contains(Strings.T("state.disabled"))), "Kontynuuj na świeżym stanie: niedostępne");
        }

        if (!_kasety) CheckLoading(lines, IsSay);
        else CheckKasety(lines);

        RestOfCheck(lines, IsSay, Body);
    }

    private static void CheckLoading(List<string> lines, Func<string, bool> IsSay)
    {
        string screenW = LoadingText.LastWarningOnScreen, saidW = LoadingText.LastWarningSaid;
        bool warnSaid = saidW != null && lines.Any(l => IsSay(l) && l.Contains(saidW));
        string warnLang = LoadingText.WarningLanguage(screenW);
        bool needPl = screenW != null && warnLang != "po polsku" && GameRefs.GameLanguage == "Polish" && Settings.TranslateUntranslated.Value;
        string plLine = LoadingText.GameLine("Polish");
        bool plOk = needPl ? plLine != null && saidW != null && saidW.Contains(plLine) : saidW == screenW;
        C(LoadingText.WarningSaidCount == 1 && warnSaid && plOk,
            $"ostrzeżenie z ekranu ładowania powiedziane raz w tym uruchomieniu ({LoadingText.WarningSaidCount}); na ekranie {warnLang}; {(needPl ? (plOk ? "z polskim wierszem gry w nawiasie" : "BEZ polskiego wiersza w nawiasie") : (plOk ? "tak jak na ekranie, bez nawiasu" : "INNE niż na ekranie"))}");
        Log("TEST-INFO", $"ostrzeżenie zmieniło się na ekranie po zdaniu moda {LoadingText.WarningChanges} raz(y)");
        C(LoadingText.LoadingScreens >= 2 && LoadingText.WarningSaidCount == 1, $"przy drugim ładowaniu w tym uruchomieniu ostrzeżenie nie powtórzone (ekranów ładowania {LoadingText.LoadingScreens})");
    }

    private static void RestOfCheck(List<string> lines, Func<string, bool> IsSay, Func<string, string, string> Body)
    {
        foreach (var v in Visits)
            C(v.Entered && v.F3Ok && v.Labelled && v.Returned && v.Unique, $"trasa: {v.Name}: wejście, F3 odpowiada, {v.Items} pozycji z etykietą ({v.UniqueNote}), powrót {(v.Returned ? "jest" : "BRAK")}");

        var says = lines.Where(IsSay).ToList();
        int cyr = says.Count(l => UiText.HasCyrillic(Body(l, l.Contains(" SAY-TEST ") ? "SAY-TEST" : "SAY")));
        int clone = says.Count(l => l.Contains("(Clone)"));
        int unl = says.Count(l => l.Contains(Strings.T("msg.unlabelled")));
        C(cyr == 0 && clone == 0 && unl == 0, $"zdania moda: z cyrylicą {cyr}, z „(Clone)” {clone}, „bez etykiety” {unl}");
        C(!lines.Any(l => l.Contains("Brak etykiety")), $"ostrzeżenia „Brak etykiety”: {lines.Count(l => l.Contains("Brak etykiety"))}");
        C(!lines.Any(l => l.Contains("Brak polskiej nazwy")), $"polskie nazwy wszystkich języków i głosów gry (ostrzeżeń o brakującej nazwie {lines.Count(l => l.Contains("Brak polskiej nazwy"))})");
        var focus = lines.Where(l => l.Contains(" FOCUS ")).ToList();
        Log("TEST-INFO", $"pozycje zablokowane w zdaniach zaznaczenia: „{Strings.T("ach.hidden_name")}” {focus.Count(l => l.Contains(Strings.T("ach.hidden_name")))}, „{Strings.T("state.disabled")}” {focus.Count(l => l.Contains(Strings.T("state.disabled")))}");

        var det = says.Where(l => l.Contains("[details]")).ToList();
        C(det.All(l => l.Contains("[tekst zredagowany")), $"panele szczegółów i opisy: {det.Count} zdań, w logu tylko długość i skrót");

        var allowed = new HashSet<string>(StringComparer.Ordinal)
            { "startup", "screen", "focus", "value", "busy", "f1", "f2", "f3", "f4", "help", "details", "note", "lang-note", "loading-text", "coverage", "exit", "toggle", "dump", "self-test", "pause-goal" };
        int foreign = 0;
        foreach (var l in says)
        {
            var m = System.Text.RegularExpressions.Regex.Match(l, @" SAY(?:-TEST)? \[([^\]]+)\]");
            if (m.Success && !allowed.Contains(m.Groups[1].Value)) { foreign++; if (foreign <= 5) Log("TEST-INFO", "zdanie spoza menu: " + m.Groups[1].Value); }
        }
        C(foreign == 0 && !lines.Any(l => l.Contains(" MODE ")), $"rozgrywka dema w pełnej grze nie ruszyła: wierszy MODE {lines.Count(l => l.Contains(" MODE "))}, zdań spoza menu {foreign}");

        int keys = 0, silent = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            if (!lines[i].Contains(" KEY-TEST ")) continue;
            keys++;
            bool silentOk = false;
            for (int j = i - 1; j >= 0 && j >= i - 12 && !lines[j].Contains(" KEY-TEST "); j--)
                if (lines[j].Contains(" TOUR-SILENT-OK ")) { silentOk = true; break; }
            if (silentOk) continue;
            bool said = false;
            for (int j = i + 1; j < lines.Count && !lines[j].Contains(" KEY-TEST "); j++)
                if (IsSay(lines[j])) { said = true; break; }
            if (!said) { silent++; Log("TEST-INFO", "bez odpowiedzi: " + Body(lines[i], "KEY-TEST")); }
        }
        C(keys > 0 && silent == 0, $"po każdym naciśnięciu moda odpowiedź ({keys} naciśnięć, bez odpowiedzi {silent})");

        string confirmPrefix = Strings.T("hist.confirmed", "\u0001").Split('\u0001')[0];
        string changing = Strings.T("msg.language_changing");
        int listEnters = 0, listWrong = 0;
        for (int i = 0; i < lines.Count; i++)
        {
            if (!lines[i].Contains(" KEY-TEST Return")) continue;
            int end = i + 1;
            while (end < lines.Count && !lines[end].Contains(" KEY-TEST ")) end++;
            bool fromList = false;
            for (int j = i + 1; j < end && j <= i + 4; j++)
                if (lines[j].Contains(" HISTORY " + confirmPrefix)) { fromList = true; break; }
            if (!fromList) continue;
            listEnters++;
            int confirms = 0, reloads = 0;
            for (int j = i + 1; j < end; j++)
            {
                if (!IsSay(lines[j])) continue;
                if (lines[j].Contains(confirmPrefix)) confirms++;
                if (lines[j].Contains(changing)) reloads++;
            }
            if (confirms + reloads != 1)
            {
                listWrong++;
                Log("TEST-INFO", $"Enter na liście wyboru (wiersz logu {i + 1}): zdań „{confirmPrefix.Trim()}” {confirms}, „{changing}” {reloads}");
            }
        }
        if (listEnters > 0)
            C(listWrong == 0, $"po zatwierdzeniu pozycji listy wyboru jedno zdanie odpowiedzi ({listEnters} zatwierdzeń, niezgodnych {listWrong})");

        int real = lines.Count(l => l.Contains(" KEY ") && !l.Contains(" KEY-TEST "));
        C(real == 0, real == 0 ? "klawisze z klawiatury: żadnego (test niezakłócony)" : $"klawisze z klawiatury: {real}, test ZAKŁÓCONY");
        int stepFails = lines.Count(l => l.Contains(" STEP-FAIL "));
        C(stepFails == 0, $"błędy kroków: {stepFails}");
        Log("TEST-INFO", $"warunki: {_checksOk} spełnionych, {_checksFail} niespełnionych");
    }

    private static string _galleryFirst;
    private static Visit _settingsVisit;
}
#endif
