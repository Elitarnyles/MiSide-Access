using System.Text;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Gameplay;
using MiSideAccess.Game;
using MiSideAccess.Phone;
using MiSideAccess.Phone.Games;
using MiSideAccess.Screens;
using MiSideAccess.Story;
using MiSideAccess.UI;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

public static class PhoneAutopilot
{
    private static bool _init;
    private static bool _done;

    private static int _menuFrames;
    private static int _menuStage;
    private static float _menuAt;

    private static bool _sceneLogged;
    private static float _lastProgress;
    private static float _nextActionAt;
    private static float _lastTick;
    private static string _lastScreen = string.Empty;
    private static float _screenAt;
    private static readonly HashSet<string> ScreensAsked = new();
    private static readonly HashSet<string> ScreensProbed = new();
    private static readonly HashSet<string> ScreensSeen = new();
    private static string _lastDialogueKey;
    private static float _dialogueReadyAt = -1f;
    private static bool _zoomSeen;
    private static float _waitSpeechSince = -1f;

    private static int _nameStep;
    private static bool _shopMeblTried, _shopPriceTried, _furnCloseTried, _gamesRefusalTried;
    private static bool _cartDone, _chipDone, _sortDone;
    private static string _currentGame;
    private static List<(int CaseIndex, int Tile)> _chipPlan;
    private static int _chipStep;
    private static bool _sortWrongDone;
    private static bool _cheatDone;
    private static bool _earlyTestDone, _cutTestDone, _tabTestDone, _sideTestDone, _interactTestDone, _groupTestDone;
    private static bool _stoveProbed;
    private static float _goalSeenAt = float.NegativeInfinity;
    private static int _cartRotations;
    private static float _cartBlockedSince = -1f;
    private static IntPtr _cartHeldFor;

    private static int _navPresses;
    private static string _navTarget;
    private static bool _navArrow;

    private const float StateTimeout = 45f;
    private const float ActionGap = 0.8f;
    private const float NavGap = 0.12f;
    private const float SpeechWaitMax = 15f;

    private enum Act { None, Nav, Pressed }

    private static float Now => Time.realtimeSinceStartup;

    private static void Log(string kind, string text) => ModLog.Line(kind, text);

    private static bool _chain;

#if FULL
    public static void ChainTick()
    {
        if (_done) return;
        _chain = true;
        if (!_init)
        {
            _init = true;
            Log("TEST", "telefon w łańcuchu pełnej gry: klawisze moda podawane sztucznie (KEY-TEST)");
            _lastProgress = Now;
        }
        if (!SceneKind.IsFirstLocation) { _lastProgress = Now; return; }
        PhonePhase();
    }

    public static void ChainResume()
    {
        _lastProgress = Now;
        _nextActionAt = Now + 0.6f;
        _dialogueReadyAt = -1f;
    }
#endif

    public static void Tick()
    {
        if (!Settings.DevPhoneRun.Value || _done) return;
        if (Settings.DevRunCount > 1) { _done = true; ModLog.Line("TEST-FAIL", "włączone naraz dwa tryby testowe"); return; }

        if (!_init)
        {
            _init = true;
            bool before = Application.runInBackground;
            Application.runInBackground = true;
            Speech.TestSink = true;
            Log("TEST", $"start trybu testowego; runInBackground było {before}, teraz true; kursor myszy nie rusza się; klawisze moda podawane sztucznie (KEY-TEST)");
            _lastProgress = Now;
        }

        if (SceneKind.IsMenu) { MenuPhase(); return; }
        if (SceneKind.BuildIndex > SceneKind.FirstLocationIndex)
        {
            Fail($"wczytana scena [{SceneKind.BuildIndex}] dalsza niż pierwsza lokacja");
            return;
        }
        if (!SceneKind.IsFirstLocation) { _lastProgress = Now; return; }

        PhonePhase();
    }

    private static void MenuPhase()
    {
        _lastProgress = Now;
        string id = ScreenTracker.CurrentId;
        if (id == "language") { Fail("ekran wyboru języka; test zakłada, że wybór już zapisany"); return; }
        if (id != "loc:Location Menu") { _menuFrames = 0; return; }
        if (++_menuFrames < 60) return;

        var ctx = MenuModel.Build(id);
        var item = ctx?.Items.FirstOrDefault(i => i.Name == "Button NewGame");
        if (item == null) { if (_menuFrames % 120 == 0) Log("TEST-MENU", "brak pozycji Nowa gra"); return; }

        if (_menuStage == 0)
        {
            MenuInput.Select(ctx, item);
            Log("TEST-MENU", "zaznaczona Nowa gra");
            _menuStage = 1;
            _menuAt = Now;
            return;
        }
        if (_menuStage == 1 && Now - _menuAt > 0.5f)
        {
            MenuInput.Activate(ctx);
            Log("TEST-MENU", "Enter na Nowej grze (MenuInput.Activate)");
            _menuStage = 2;
            _menuAt = Now;
            return;
        }
        if (_menuStage == 2 && Now - _menuAt > 10f)
        {
            Log("TEST-MENU", $"po 10 s nadal menu ({id}); ponawiam");
            _menuStage = 0;
        }
    }

    private static void PhonePhase()
    {
        if (!_sceneLogged && GameRefs.Playing) LogScene();

        if (Now - _lastTick > 10f)
        {
            _lastTick = Now;
            float afk = -1;
            try { afk = GameRefs.GameController?.timeAFK ?? -1; } catch { }
            int hint = -1;
            try { hint = PhoneRefs.World?.indexHint ?? -1; } catch { }
            Log("TEST-TICK", $"ekran={PhoneState.Screen} timeAFK={afk:F1} monety={PhoneModel.Money()} energia={PhoneModel.Energy()} indexHint={hint} tryb={GameplayGate.Mode}");
        }

        if (Now - _lastProgress > StateTimeout)
        {
            Fail($"brak postępu przez {StateTimeout:F0} s na ekranie {PhoneState.Screen}");
            return;
        }

        if (GameplayGate.Mode == GameplayMode.None) return;

        string s = PhoneState.Screen;
        if (s != _lastScreen)
        {
            _lastScreen = s;
            _screenAt = Now;
            ScreensSeen.Add(s);
            _navTarget = null;
            _navPresses = 0;
            Progress();
            OnNewScreen(s);
            _nextActionAt = Now + 0.6f;
            return;
        }

        if (Keys.SyntheticPending > 0) return;

        if (!_cutTestDone && GoalWatcher.LastAt > _goalSeenAt && PhoneState.HasList(s) && Now - GoalWatcher.LastAt < 0.5f)
        {
            _cutTestDone = true;
            _goalSeenAt = GoalWatcher.LastAt;
            Log("TEST-STEP", "celowe przerwanie nowego celu klawiszem Page Down (oczekiwane: SAY-CUT i powtórka celu)");
            Keys.Inject(KeyCode.PageDown);
            return;
        }

        if (s == "zoom") { _zoomSeen = true; Progress(); return; }
        if (s == "day" || s == "wait") { AskIfQuiet(s); return; }
        if (s == "dialogue") { DialogueStep(); return; }
        if (Now < _nextActionAt) return;
        if (Speech.VoiceModeOn && Speech.Clock < Speech.RawQuietAt + 0.45) return;

        if (Speech.ProtectedBusy())
        {
            if (_waitSpeechSince < 0f) _waitSpeechSince = Now;
            if (Now - _waitSpeechSince < SpeechWaitMax) return;
            Log("TEST-WAIT", $"chroniona wypowiedź trwa dłużej niż {SpeechWaitMax:F0} s; test idzie dalej");
        }
        _waitSpeechSince = -1f;

        if (AskIfQuiet(s)) return;
        if (ProbeScreen(s)) return;

        Act act = s switch
        {
            "name" => NameStep(),
            "main" => MainStep(),
            "shop:category" => ShopCategoryStep(),
            "shop:food" => ShopFoodStep(),
            "shop:furniture" => ShopFurnitureStep(),
            "shop:popup" => Use(PhoneNav.Items.FirstOrDefault()),
            "games" => GamesStep(),
            "reward" => RewardStep(),
            "game:cooking" => CookingStep(),
            "game:cartridge" => CartridgeStep(),
            "game:chip" => ChipStep(),
            "game:sorting" => SortingStep(),
            _ => Act.None,
        };
        if (act == Act.Pressed) { Progress(); _nextActionAt = Now + ActionGap; }
        else if (act == Act.Nav) { Progress(); _nextActionAt = Now + NavGap; }
    }

    private static void Progress() => _lastProgress = Now;

    private static void LogScene()
    {
        _sceneLogged = true;
        var sb = new StringBuilder();
        try
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            sb.Append($"buildIndex={scene.buildIndex}");
            var player = GlobalTag.player;
            bool active = player != null && player.activeSelf;
            sb.Append($" player.activeSelf={active}");
            bool pmEnabled = false;
            try { var pm = player?.GetComponent<PlayerMove>(); pmEnabled = pm != null && pm.enabled; } catch { }
            sb.Append($" PlayerMove.enabled={pmEnabled}");
            bool found = false;
            try
            {
                var probes = new List<Vector3> { Vector3.zero };
                try { probes.Add(PhoneRefs.Tama.objectHouse.transform.position); } catch { }
                try { probes.Add(player.transform.position); } catch { }
                foreach (var p in probes)
                    if (UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit _, 1000f, -1)) { found = true; break; }
            }
            catch (Exception ex) { sb.Append($" (NavMesh: {ex.GetType().Name})"); }
            sb.Append($" NavMesh.próbka={found}");
            sb.Append($" tryb={GameplayGate.Mode}");
            var roots = scene.GetRootGameObjects();
            sb.Append(" korzenie=" + string.Join(",", roots.Select(r => r.name)));
        }
        catch (Exception ex) { sb.Append(" wyjątek: " + ex.Message); }
        Log("TEST-SCENE", sb.ToString());
    }

    private static void OnNewScreen(string s)
    {
        PhoneNav.Refresh();
        var items = PhoneNav.Items;
        Log("TEST-SCREEN", $"{s}: {items.Count} pozycji");
        foreach (var it in items)
        {
            string detail = null;
            try { detail = it.Detail?.Invoke(); } catch { }
            string pos = it.Pos == null ? "?" : $"{it.Pos.Value.x:F2},{it.Pos.Value.y:F2}";
            Log("PHONE-ITEMS", $"[{it.Group}] {it.Label} | {detail} | strzałka={it.Marked} | ekran={pos} | {it.LogName}");
        }
        if (s.StartsWith("game:")) _currentGame = s;
        if (s == "reward" && _currentGame != null)
        {
            if (_currentGame == "game:cartridge") _cartDone = true;
            if (_currentGame == "game:chip") _chipDone = true;
            if (_currentGame == "game:sorting") _sortDone = true;
            Log("TEST-STEP", $"nagroda po {_currentGame}: {PhoneEvents.RewardAmount(PhoneRefs.Tama)}");
        }
    }

    private static bool AskIfQuiet(string s)
    {
        if (ScreensAsked.Contains(s) || Speech.ProtectedBusy()) return false;
        ScreensAsked.Add(s);
        Log("TEST-ASK", $"pytania F1–F4 na ekranie {s}, każde dwa razy szybko");
        foreach (var k in new[] { Keys.Info1, Keys.Info2, Keys.Info3, Keys.Info4 })
        {
            Keys.Inject(k);
            Keys.Inject(k);
        }
        return true;
    }

    private static bool ProbeScreen(string s)
    {
        if (!PhoneState.HasList(s) || !ScreensProbed.Add(s)) return false;
        Log("TEST-ASK", $"Home, End i B na ekranie {s}");
        Keys.Inject(Keys.ItemRead);
        Keys.Inject(Keys.ItemDescribe);
        Keys.Inject(Keys.Where);
        if (!_sideTestDone && PhoneState.IsShop(s))
        {
            _sideTestDone = true;
            Log("TEST-STEP", "strzałka w prawo poza ekranem głównym (oczekiwane: Pokoje przełączasz na ekranie głównym)");
            Keys.Inject(KeyCode.RightArrow);
        }
        return true;
    }

    private static void DialogueStep()
    {
        var st = DialogueReader.State();
        if (!st.Open) return;
        string key = $"{st.Index}/{st.Count}/{DialogueReader.LastLine}";
        if (key != _lastDialogueKey) { _lastDialogueKey = key; _dialogueReadyAt = -1f; Progress(); }
        if (st.Typing)
        {
            if (!_earlyTestDone)
            {
                _earlyTestDone = true;
                Log("TEST-STEP", "spacja w trakcie wypisywania kwestii (oczekiwane: Gra jeszcze pisze)");
                Keys.Inject(KeyCode.Space, " ");
            }
            _dialogueReadyAt = -1f;
            return;
        }
        if (_dialogueReadyAt < 0f) { _dialogueReadyAt = Now + 0.35f; return; }
        if (Now < _dialogueReadyAt) return;
        if (Speech.VoiceBusy && Now - _dialogueReadyAt < 8f) return;
        if (!ScreensAsked.Contains("dialogue"))
        {
            AskIfQuiet("dialogue");
            return;
        }

        if (_zoomSeen && st.Last && !_chain)
        {
            Done();
            return;
        }
        var d = PhoneRefs.Dialogue;
        try { d.KeyNextDialogue(); Log("TEST-STEP", $"rozmowa: dalej po kwestii {st.Index + 1} z {st.Count} (KeyNextDialogue, jak spacja gry)"); }
        catch (Exception ex) { Log("TEST-STEP", "rozmowa: KeyNextDialogue wyjątek " + ex.Message); }
        _dialogueReadyAt = Now + 1f;
        Progress();
    }

    private static Act NameStep()
    {
#if FULL
        return NameStepFull();
#endif
        var shift = new[] { KeyCode.LeftShift };
        var altGr = new[] { KeyCode.RightAlt, KeyCode.LeftControl };
        switch (_nameStep)
        {
            case 0: Keys.Inject(KeyCode.T, "t"); break;
            case 1: Keys.Inject(KeyCode.E, "e"); break;
            case 2: Keys.Inject(KeyCode.Return, "\r"); break;
            case 3: case 4: case 5: Keys.Inject(KeyCode.Backspace, "\b"); break;
            case 6: Keys.Inject(KeyCode.T, "T", shift); break;
            case 7: Keys.Inject(KeyCode.E, "e"); break;
            case 8: Keys.Inject(KeyCode.S, "s"); break;
            case 9: Keys.Inject(KeyCode.L, "ł", altGr); break;
            case 10: Log("TEST-STEP", "imię: AltGr z L bez znaku (oczekiwane: litera z kodu klawisza)"); Keys.Inject(KeyCode.L, null, altGr); break;
            case 11: Log("TEST-STEP", "imię: nawias kwadratowy (oczekiwane: historia, bez komunikatu o literach)"); Keys.Inject(KeyCode.LeftBracket, "["); break;
            case 12: Keys.Inject(KeyCode.Space, " "); break;
            case 13: Keys.Inject(Keys.ItemRead); break;
            case 14: Keys.Inject(Keys.ItemDescribe); break;
            case 15: Keys.Inject(KeyCode.UpArrow); break;
            case 16: Keys.Inject(KeyCode.Return, "\r"); break;
            default: return Act.None;
        }
        Log("TEST-STEP", $"imię krok {_nameStep}: pole przed klawiszem \"{NameEntry.CurrentText}\"");
        _nameStep++;
        return Act.Pressed;
    }

#if FULL
    private static int _nameFullStep;
    private static int _nameClearLeft = -1;

    private static Act NameStepFull()
    {
        var kb = PhoneRefs.Keyboard;
        if (kb == null) return Act.None;
        string cur = NameEntry.CurrentText;
        if (_nameFullStep == 0 && cur.Length == 0 && Now - _screenAt < 4f) return Act.None;
        if (_nameFullStep == 0) { Keys.Inject(Keys.ItemRead); _nameFullStep = 1; Log("TEST-STEP", $"imię (pełna gra): pole przed testem \"{cur}\""); return Act.Pressed; }
        if (_nameFullStep == 1)
        {
            if (cur.Length > 0)
            {
                Keys.Inject(KeyCode.Backspace, "\b");
                MelonLoader.MelonCoroutines.Start(SimNext(() => { kb.RemoveKey(); return "RemoveKey (Backspace gry)"; }));
                return Act.Nav;
            }
            _nameFullStep = 2;
        }
        string plan = "Tesł";
        int i = _nameFullStep - 2;
        if (i < plan.Length)
        {
            char c = plan[i];
            var shift = new[] { KeyCode.LeftShift };
            var altGr = new[] { KeyCode.RightAlt, KeyCode.LeftControl };
            KeyCode code = c == 'ł' ? KeyCode.L : (KeyCode)Enum.Parse(typeof(KeyCode), char.ToUpperInvariant(c).ToString());
            Keys.Inject(code, c.ToString(), char.IsUpper(c) ? shift : c == 'ł' ? altGr : Array.Empty<KeyCode>());
            MelonLoader.MelonCoroutines.Start(SimNext(() => { kb.AddKey(c.ToString()); return $"AddKey {c} (gra dopisuje inputString)"; }));
            _nameFullStep++;
            return Act.Pressed;
        }
        if (i == plan.Length) { Keys.Inject(KeyCode.Return, "\r"); _nameFullStep++; Log("TEST-STEP", $"imię (pełna gra): Enter przy polu \"{cur}\""); return Act.Pressed; }
        return Act.None;
    }

    private static System.Collections.IEnumerator SimNext(Func<string> act)
    {
        yield return null;
        try { string what = act(); Log("TEST-SIM", "okno imienia: " + what); }
        catch (Exception ex) { Log("TEST-SIM", "okno imienia: wyjątek " + ex.Message); }
    }
#endif

    private static Act Use(PhoneItem item)
    {
        if (item == null) return Act.None;
        PhoneNav.Refresh();
        var items = PhoneNav.Items;
        int n = items.Count;
        int target = -1;
        for (int i = 0; i < n; i++) if (items[i].StableKey == item.StableKey) { target = i; break; }
        if (target < 0) return Act.None;

        if (_navTarget != item.StableKey) { _navTarget = item.StableKey; _navPresses = 0; }
        int cur = PhoneNav.Cursor;
        if (cur == target)
        {
            Log("TEST-STEP", $"Enter na: {item.Label} ({item.LogName}) po {_navPresses} klawiszach ruchu");
            Keys.Inject(Keys.Use);
            _navTarget = null;
            return Act.Pressed;
        }
        if (++_navPresses > 40)
        {
            Log("TEST-NAV", $"kursor nie doszedł do {item.LogName} po 40 klawiszach; zaznaczenie i Enter bez klawiszy ruchu");
            PhoneNav.FocusKey(item.StableKey);
            Keys.Inject(Keys.Use);
            _navTarget = null;
            return Act.Pressed;
        }
        int down = (target - cur + n) % n, up = (cur - target + n) % n;
        _navArrow = !_navArrow;
        KeyCode key = down <= up
            ? (_navArrow ? KeyCode.DownArrow : Keys.ItemNext)
            : (_navArrow ? KeyCode.UpArrow : Keys.ItemPrev);
        Keys.Inject(key);
        return Act.Nav;
    }

    private static PhoneItem Find(Func<PhoneItem, bool> pred)
    {
        PhoneNav.Refresh();
        return PhoneNav.Items.FirstOrDefault(pred);
    }

    private static string Name(PhoneItem i) => UiText.SafeName(i.Go);
    private static string Parent(PhoneItem i) { try { return UiText.SafeName(i.Go.transform.parent.gameObject); } catch { return ""; } }

    private static Act GoRoom(int room)
    {
        var tm = PhoneRefs.Tama;
        if (tm == null || PhoneState.Room == room) return Act.None;
        try
        {
            var b = tm.buttonRight.GetComponent<ButtonMouseClick>();
            b.PointerDown();
            Log("TEST-STEP", $"pokój: w prawo przyciskiem gry (cel {room}, teraz {PhoneState.Room})");
            return Act.Pressed;
        }
        catch (Exception ex) { Log("TEST-STEP", "pokój: wyjątek " + ex.Message); return Act.None; }
    }

    private static int RoomWith(Func<GameObject, bool> pred)
    {
        var tm = PhoneRefs.Tama;
        if (tm == null) return -1;
        foreach (var t in PhoneRefs.AllTriggers())
        {
            if (!PhoneActions.TriggerUsable(t)) continue;
            var go = t.gameObject;
            if (PhoneModel.IsMinigameObject(go) || !pred(go)) continue;
            if (TrashGame.IsTrash(go) && !TrashGame.OnFloor(go)) continue;
            return PhoneText.RoomOf(tm, go.transform.position);
        }
        return -1;
    }

    private static int _ffRoomTries;
    private static int _ffDir = 1;
    private static int _ffLastRoom = -99;

    private static Act GoRoomDir(int dir)
    {
        var tm = PhoneRefs.Tama;
        if (tm == null) return Act.None;
        try
        {
            var go = dir > 0 ? tm.buttonRight : tm.buttonLeft;
            go.GetComponent<ButtonMouseClick>().PointerDown();
            Log("TEST-STEP", $"pokój: {(dir > 0 ? "w prawo" : "w lewo")} przyciskiem gry (teraz {PhoneState.Room})");
            return Act.Pressed;
        }
        catch (Exception ex) { Log("TEST-STEP", "pokój: wyjątek " + ex.Message); return Act.None; }
    }

    private static Act MainStep()
    {
        var tm = PhoneRefs.Tama;
        if (tm == null) return Act.None;

        string gRoom = MiSideAccess.Localization.Strings.T("phone.group.room");
        PhoneNav.Refresh();
        if (Now - _screenAt < 1.5f && !PhoneNav.Items.Any(i => i.Group == gRoom)) return Act.None;

        if (!_tabTestDone && GoalWatcher.LastText != null)
        {
            _tabTestDone = true;
            Log("TEST-STEP", "Tab w telefonie (oczekiwane: cel w kontekście hint-tab)");
            Keys.Inject(KeyCode.Tab);
            return Act.Pressed;
        }
        if (!_interactTestDone)
        {
            _interactTestDone = true;
            Log("TEST-STEP", "E na ekranie głównym (oczekiwane: Enter naciska pozycję)");
            Keys.Inject(KeyCode.E, "e");
            return Act.Pressed;
        }
        if (!_groupTestDone && PhoneNav.Items.Select(i => i.Group).Distinct().Count() > 1)
        {
            _groupTestDone = true;
            Log("TEST-STEP", "Shift z Page Down, potem Shift ze strzałką w dół (zmiana grupy)");
            Keys.Inject(Keys.ItemNext, null, KeyCode.LeftShift);
            Keys.Inject(KeyCode.DownArrow, null, KeyCode.LeftShift);
            return Act.Pressed;
        }

        var gift = Find(i => Parent(i) == "Gift");
        if (gift != null) return Use(gift);
#if FULL
        bool zostan = FullPlayAutopilot.Variant("zostan");
        if (FurnitureSearch.Clickable().Count(g => !zostan || UiText.SafeName(g) != FurnitureSearch.StoveObject) > 0)
        {
            string framed = MiSideAccess.Scenes.RealRoom.RoomStrings.Get("ff.frame");
            var ff = PhoneNav.Items.Where(i => i.Kind == PhoneItemKind.Trigger && FurnitureSearch.NameOf(i.Go) != null).ToList();
            if (zostan)
            {
                var stove = ff.FirstOrDefault(i => FurnitureSearch.IsStove(i.Trigger));
                if (stove != null && !_stoveProbed && MiSideAccess.Gameplay.WarnedUseGuard.On)
                {
                    var a = Use(stove);
                    if (a == Act.Pressed) { _stoveProbed = true; Log("TEST-STEP", "zostan: jeden Enter na meblu z ostrzeżeniem gry (sprawdzenie ochrony), bez drugiego"); }
                    return a;
                }
                ff = ff.Where(i => !FurnitureSearch.IsStove(i.Trigger)).ToList();
            }
            var pick = ff.FirstOrDefault(i => i.Short == framed) ?? ff.FirstOrDefault();
            if (pick != null) { _ffRoomTries = 0; return Use(pick); }
            if (++_ffRoomTries > 10) { Fail("szukanie w meblach: w żadnym pokoju nie ma mebla do kliknięcia"); return Act.None; }
            if (_ffLastRoom == PhoneState.Room && _ffRoomTries > 1) _ffDir = -_ffDir;
            _ffLastRoom = PhoneState.Room;
            return GoRoomDir(_ffDir);
        }
#endif

        bool held = false;
        try
        {
            var help = TrashGame.Help;
            if (help != null && help.trashTake != null && TrashGame.OnFloor(help.trashTake)) held = true;
        }
        catch { }
        if (held)
        {
            int br = RoomWith(go => UiText.SafeName(go) == "Basket");
            if (br >= 0 && PhoneState.Room != br) return GoRoom(br);
            var basket = Find(i => Name(i) == "Basket");
            if (basket != null) return Use(basket);
        }
        else
        {
            int tr = RoomWith(TrashGame.IsTrash);
            if (tr >= 0)
            {
                if (PhoneState.Room != tr) return GoRoom(tr);
                var trash = Find(i => TrashGame.IsTrash(i.Go));
                if (trash != null) return Use(trash);
            }
        }

        foreach (string target in new[] { "Squa", "Food" })
        {
            int r = RoomWith(go => UiText.SafeName(go) == target);
            if (r < 0) continue;
            if (PhoneState.Room != r) return GoRoom(r);
            var it = Find(i => Name(i) == target);
            if (it != null) return Use(it);
        }

        var games = Find(i => Name(i) == "ButtonGame" && Parent(i) == "Life");
        var shop = Find(i => Name(i) == "ButtonShop");
        if (games != null) return Use(games);
        if (shop != null) return Use(shop);
        return Act.None;
    }

    private static Act ShopCategoryStep()
    {
        var food = Find(i => Name(i) == "Button 1" && i.Go.activeInHierarchy);
        var furnActive = Find(i => Name(i) == "Button 2 Active");
        if (furnActive != null) return Use(furnActive);
        if (!_shopMeblTried)
        {
            var mebl = Find(i => Name(i) == "Button 2");
            if (mebl != null)
            {
                var r = Use(mebl);
                if (r == Act.Pressed) { _shopMeblTried = true; Log("TEST-STEP", "próba: kategoria, pod którą gra nie ma okna (oczekiwane: Nic się nie dzieje)"); }
                return r;
            }
            _shopMeblTried = true;
        }
        if (food != null) return Use(food);
        return Use(Find(i => Name(i) == "ButtonBackWindowButtons"));
    }

    private static Act ShopFoodStep()
    {
        if (!_shopPriceTried)
        {
            var dear = Find(i => Name(i) == "Game 2" && Parent(i) == "FrameKategory 1");
            if (dear != null)
            {
                var r = Use(dear);
                if (r == Act.Pressed) { _shopPriceTried = true; Log("TEST-STEP", "próba: towar droższy niż monety (oczekiwane: Za mało monet)"); }
                return r;
            }
            _shopPriceTried = true;
        }
        var soup = Find(i => Name(i) == "Game 1" && Parent(i) == "FrameKategory 1");
        return Use(soup);
    }

    private static Act ShopFurnitureStep()
    {
        if (!_furnCloseTried)
        {
            var closed = Find(i => Name(i) == "Game 1" && Parent(i) == "FrameKategory 1");
            if (closed != null)
            {
                var r = Use(closed);
                if (r == Act.Pressed) { _furnCloseTried = true; Log("TEST-STEP", "próba: towar zamknięty (oczekiwane: Nic się nie dzieje)"); }
                return r;
            }
            _furnCloseTried = true;
        }
        var tv = Find(i => Name(i) == "Game 3" && Parent(i) == "FrameKategory 1");
        return Use(tv);
    }

    private static Act GamesStep()
    {
        if (!_gamesRefusalTried)
        {
            var dead = Find(i => Name(i) == "Game 3" && Parent(i) == "FrameKategory 1");
            if (dead != null)
            {
                var r = Use(dead);
                if (r == Act.Pressed) { _gamesRefusalTried = true; Log("TEST-STEP", "próba: minigra droższa niż energia (oczekiwane: Za mało energii)"); }
                return r;
            }
            _gamesRefusalTried = true;
        }
        if (!_cartDone) return Use(Find(i => Name(i) == "Game 1" && Parent(i) == "FrameKategory 1"));
        if (!_chipDone) return Use(Find(i => Name(i) == "Game 2" && Parent(i) == "FrameKategory 1"));
        if (!_sortDone)
        {
            var tm = PhoneRefs.Tama;
            if (!_cheatDone && tm != null && tm.energy < 14)
            {
                _cheatDone = true;
                int before = tm.energy;
                tm.energy = 14;
                Log("TEST-CHEAT", $"energia {before} -> 14, żeby test objął wszystkie minigry (tylko DevPhoneRun)");
                return Act.Pressed;
            }
            return Use(Find(i => Name(i) == "Game 1" && Parent(i) == "FrameKategory 2"));
        }
        return Use(Find(i => Name(i) == "ButtonBackWindowButtons"));
    }

    private static Act RewardStep() => Use(Find(i => true));

    private static Act CookingStep()
    {
        var mg = PhoneState.Minigame;
        var c = mg?.GetComponent<TamagotchiGame_Cooking>();
        if (c == null) return Act.None;
        if (c.foodTakeNow == null)
        {
            var food = Find(i => i.Kind == PhoneItemKind.Trigger && PhoneActions.TriggerUsable(i.Trigger));
            return Use(food);
        }
        if (c.canCut && !c.cutBack)
        {
            Log("TEST-STEP", $"krojenie: strzałka w dół (indexCut={c.indexCut})");
            Keys.Inject(KeyCode.DownArrow);
            return Act.Pressed;
        }
        return Act.None;
    }

    private static Act CartridgeStep()
    {
        var mg = PhoneState.Minigame;
        var c = mg?.GetComponent<TamagotchiGame_Cartridge>();
        if (c == null) return Act.None;
        PhoneNav.Refresh();
        var items = PhoneNav.Items;
        string gParts = MiSideAccess.Localization.Strings.T("phone.group.parts");

        var sw = items.FirstOrDefault(i => Name(i) == "InteractiveSwitch");
        if (sw != null && PhoneActions.TriggerUsable(sw.Trigger)) return Use(sw);

        GameObject held = null;
        try { held = c.takeCassette; } catch { }
        if (held != null)
        {
            if (held.Pointer != _cartHeldFor) { _cartHeldFor = held.Pointer; _cartRotations = 0; }
            if (CartridgeGame.ViewPending) return Act.None;
            var part = items.FirstOrDefault(i => i.Group == gParts && PhoneActions.TriggerUsable(i.Trigger));
            if (part != null) { _cartBlockedSince = -1f; return Use(part); }
            if (items.Any(i => i.Group == gParts))
            {
                if (_cartBlockedSince < 0f) _cartBlockedSince = Now;
                if (Now - _cartBlockedSince < 1.5f) return Act.None;
            }
            _cartBlockedSince = -1f;

            if (++_cartRotations > 4) { Fail("kartridż: po pełnym obrocie nie widać żadnej części"); return Act.None; }
            Log("TEST-STEP", $"kartridż: nie widać części, strzałka w prawo (obrót {_cartRotations})");
            Keys.Inject(KeyCode.RightArrow);
            return Act.Pressed;
        }

        var cart = items.FirstOrDefault(i => Name(i).StartsWith("Cartridge") && string.IsNullOrEmpty(i.Short) && PhoneActions.TriggerUsable(i.Trigger));
        return Use(cart);
    }

    private static Act ChipStep()
    {
        var mg = PhoneState.Minigame;
        var c = mg?.GetComponent<TamagotchiGame_Chip>();
        if (c == null) return Act.None;
        if (_chipPlan == null)
        {
            _chipPlan = TestSolvers.Chip(c, out string log);
            _chipStep = 0;
            Log("TEST-CHIP", $"plan ({_chipPlan.Count} pól): {log}");
            Log("TEST-CHIP", "plansza według moda: " + ChipGame.Board());
            if (_chipPlan.Count == 0) { Fail("obwód: brak planu"); return Act.None; }
        }
        if (_chipStep >= _chipPlan.Count) return Act.None;
        var (ci, ti) = _chipPlan[_chipStep];

        int sel = ChipGame.SelectedTileIndex;
        if (sel != ti)
        {
            const int count = 6;
            int down = sel < 0 ? ti + 1 : (ti - sel + count) % count;
            int up = sel < 0 ? count - ti : (sel - ti + count) % count;
            Keys.Inject(down <= up ? Keys.ItemNext : Keys.ItemPrev);
            return Act.Nav;
        }

        var (row, col) = ChipGame.CellOf(ci);
        var (cr, cc) = ChipGame.CursorCell;
        if (row < 0) { Fail("obwód: pole planu poza planszą"); return Act.None; }
        if (cr != row) { Keys.Inject(cr < row ? KeyCode.DownArrow : KeyCode.UpArrow); return Act.Nav; }
        if (cc != col) { Keys.Inject(cc < col ? KeyCode.RightArrow : KeyCode.LeftArrow); return Act.Nav; }

        Keys.Inject(Keys.Use);
        Log("TEST-STEP", $"obwód: Enter na rząd {row + 1}, kolumna {col + 1} (Changer {ci + 1}), płytka {ti + 1}");
        _chipStep++;
        if (_chipStep >= _chipPlan.Count) Log("TEST-CHIP", "ostatnie pole planu położone");
        return Act.Pressed;
    }

    private static float _sortWaitUntil;

    private static Act SortingStep()
    {
        var mg = PhoneState.Minigame;
        var s = mg?.GetComponent<TamagotchiGame_Sorting>();
        if (s == null || Now < _sortWaitUntil) return Act.None;
        PhoneNav.Refresh();
        var items = PhoneNav.Items;
        var taken = s.itemTake;
        if (taken == null)
        {
            var fig = items.FirstOrDefault(i => i.Group == MiSideAccess.Localization.Strings.T("phone.group.figures") && PhoneActions.TriggerUsable(i.Trigger));
            return Use(fig);
        }
        int type = -1;
        try { type = taken.GetComponent<TamagotchiGame_Sorting_Item>().typeItem; } catch { }
        if (type < 0) return Act.None;
        int box = type;
        if (!_sortWrongDone) box = (type + 1) % 3;
        var target = new[] { s.box1, s.box2, s.box3 }[box];
        var item = items.FirstOrDefault(i => i.Ptr == target.Pointer);
        var r = Use(item);
        if (r == Act.Pressed)
        {
            if (!_sortWrongDone) { _sortWrongDone = true; Log("TEST-STEP", "sortowanie: celowo złe pudełko (oczekiwane: odbicie)"); }
            _sortWaitUntil = Now + 2.0f;
        }
        return r;
    }

    private static void Fail(string why)
    {
#if FULL
        if (_chain) { _done = true; Log("TEST-STEP-FAIL", "telefon: " + why); FullPlayAutopilot.Fail("telefon: " + why); return; }
#endif
        _done = true;
        Log("TEST-FAIL", why);
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"ekran={PhoneState.Screen} pokój={PhoneState.Room} tryb={GameplayGate.Mode} scena={SceneKind.BuildIndex} ekran moda={ScreenTracker.CurrentId}");
            foreach (var it in PhoneNav.Items) sb.AppendLine($"  [{it.Group}] {it.Label} | {it.LogName}");
            ModLog.Block("TEST-FAIL-STATE", sb.ToString());
        }
        catch { }
        Probe.DumpCurrentScreen("TEST-FAIL");
        Check();
        PrefsGuard.End(final: true, why: "niepowodzenie testu gry w telefonie");
    }

    private static void Done()
    {
        _done = true;
        Log("TEST-DONE", "zatrzymanie przed ostatnią kwestią ostatniej rozmowy; następna scena się nie wczyta");
        Check();
        PrefsGuard.End(final: true, why: "koniec testu gry w telefonie");
    }

#if FULL
    public static void ChainCheck(string[] lines, Action<bool, string> C)
    {
        int Count(string needle) => lines.Count(l => l.Contains(needle));
        bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");
        int Said(string needle) => lines.Count(l => IsSay(l) && l.Contains(needle));
        var days = lines.Where(l => l.Contains(" DAY ") && !l.Contains("plansz dni")).Select(l => l.Substring(l.IndexOf(" DAY ", StringComparison.Ordinal) + 5).Trim()).ToList();
        C(days.Count == 7 && days.Distinct().Count() == 7, $"plansze dni: {days.Count} ({string.Join(", ", days)}), oczekiwane 7");
        C(days.All(d => !d.Contains("[0]")) && Said("[0]") == 0, "plansze dni bez dosłownego „[0]”");
        C(Count("DLG-MISSING") == 0 && Count(" DLG ") > 40, $"kwestie w telefonie: {Count(" DLG ")}, bez tekstu {Count("DLG-MISSING")}");
        var conf = lines.LastOrDefault(l => l.Contains(" NAME zatwierdzone: "));
        string name = conf == null ? null : conf.Substring(conf.IndexOf("zatwierdzone: ", StringComparison.Ordinal) + 14).Trim();
        C(name == "Tesl" || name == "Tesł", $"imię (pełna gra, gra sama dopisuje litery): zatwierdzone „{name}”, oczekiwane „Tesl” albo „Tesł”, bez podwójnych liter");
        C(name != "Tesl" || Said("ł zamienione na l") > 0, "imię: polska litera, której gra nie przyjęła, zamieniona na łacińską");
        foreach (string sc in new[] { "game:cooking", "game:cartridge", "game:chip", "game:sorting" })
            C(lines.Any(l => l.Contains("PHONE-SCREEN") && l.TrimEnd().EndsWith("-> " + sc)), "minigra w telefonie: " + sc);
        C(lines.Any(l => l.Contains("nagroda po game:cartridge")), "kartridże ukończone (obrót strzałkami)");
        C(Count("CART-VIEW") >= 3, $"kartridże: zdania o widocznych częściach ({Count("CART-VIEW")})");
        var ff = lines.Where(l => l.Contains(" FURN-SEARCH w środku")).ToList();
        C(ff.Count >= 2 && ff.Any(l => l.Contains(MiSideAccess.Scenes.RealRoom.RoomStrings.Get("ff.brush"))), $"szukanie w meblach: otwartych {ff.Count}, szczotka znaleziona {ff.Any(l => l.Contains(MiSideAccess.Scenes.RealRoom.RoomStrings.Get("ff.brush")))}");
        int lost = WalkAutopilot.Segment(lines, SceneKind.FirstLocationIndex).Count(l => l.Contains("SAY-LOST"));
        C(lost == 0, $"porzucone chronione wypowiedzi w pierwszej lokacji: {lost}");
        C(Count("COOK-FALLBACK") == 0, $"zapasowe Cut(): {Count("COOK-FALLBACK")}");
    }
#endif

    private static void Check()
    {
        string text;
        try
        {
            using var fs = new FileStream(ModLog.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            text = sr.ReadToEnd();
        }
        catch (Exception ex) { Log("TEST-CHECK", "nie da się przeczytać logu: " + ex.Message); return; }

        var lines = text.Split('\n');
        int Count(string needle) => lines.Count(l => l.Contains(needle));
        bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");
        int Said(string needle) => lines.Count(l => IsSay(l) && l.Contains(needle));
        void C(bool ok, string what) => Log("TEST-CHECK", (ok ? "ok   " : "FAIL ") + what);

        C(lines.Any(l => l.Contains("TEST-SCENE") && l.Contains("player.activeSelf=False") && l.Contains("NavMesh.próbka=False")), "gracz wyłączony i brak siatki nawigacyjnej");
        int days = lines.Count(l => l.Contains(" DAY ") && !l.Contains("plansz dni"));
        C(days == 6, $"plansze dni: {days} z 6, każda raz");
        C(Count("DLG-MISSING") == 0, $"kwestie bez tekstu: {Count("DLG-MISSING")}");
        C(Count(" DLG ") > 30, $"kwestie powiedziane: {Count(" DLG ")}");
        var goals = lines.Where(l => l.Contains(" GOAL ")).Select(l => l.Substring(l.IndexOf(" GOAL ") + 6).Split(':')[0].Trim()).ToList();
        C(goals.Count >= 7 && !goals.Contains("1"), $"cele: {string.Join(",", goals)}");
        var listScreens = new[] { "main", "shop:category", "shop:food", "shop:popup", "shop:furniture", "games", "game:cooking", "game:cartridge", "game:chip", "game:sorting", "reward" };
        foreach (string sc in listScreens.Concat(new[] { "zoom", "name" }))
            C(lines.Any(l => l.Contains("PHONE-SCREEN") && l.TrimEnd().EndsWith("-> " + sc)), "ekran " + sc);
        C(Said("Za mało monet") > 0, "odmowa: za mało monet");
        C(Said("Za mało energii") > 0, "odmowa: za mało energii");
        C(Said("Nic się nie dzieje") > 0, "odmowa: nic się nie dzieje");
        foreach (string r in new[] { "150", "200", "250" }) C(Said("Nagroda: " + r) > 0, "nagroda " + r);
        C(Said("Cięcie. Zostało") >= 18, $"cięcia: {Said("Cięcie. Zostało")}");
        C(Said("Odbiła się") > 0, "sortowanie: odbicie");
        C(Count("STEP-FAIL") == 0, $"błędy kroków: {Count("STEP-FAIL")}");
        C(!lines.Any(l => l.Contains("SCENE [4]")), "brak sceny 4");
        C(Count("COOK-FALLBACK") == 0, $"zapasowe Cut(): {Count("COOK-FALLBACK")}");

        C(Count("KEY-TEST") > 100, $"sztuczne naciśnięcia: {Count("KEY-TEST")}");
        var missing = listScreens.Where(sc => ScreensSeen.Contains(sc) && !PhoneNav.KeyScreens.Contains(sc)).ToList();
        C(missing.Count == 0, "obsługa klawiszy telefonu na każdym ekranie z listą" + (missing.Count == 0 ? "" : ": brak " + string.Join(", ", missing)));
        C(Said("wielka T") > 0, "imię: Shift z literą daje wielką literę");
        C(Said("ł zamienione na l") > 0, "imię: ł zamienione na l");
        C(Count("NAME Enter z klawiatury") >= 2, $"imię: Enter jako znak \\r ({Count("NAME Enter z klawiatury")})");
        C(Count("AltGr z literą bez znaku") >= 1, "imię: AltGr z literą bez znaku w inputString");
        C(Said("Tylko litery od a do z") == 0, "imię: nawias kwadratowy nie daje komunikatu o literach");
        C(Said("Tylko litery, Backspace i Enter") >= 2, $"imię: spacja i strzałka mówią, co działa ({Said("Tylko litery, Backspace i Enter")})");
        C(Said("T wielka, e, s, l, l") > 0, "imię: Home literuje");
        C(Count("NAME zatwierdzone: Tesll") > 0, "imię zatwierdzone: Tesll");

        C(Said("Gra jeszcze pisze") > 0, "spacja za wcześnie: Gra jeszcze pisze");
        C(Said("Nowe w pokoju") > 0, "nowa rzecz w pokoju ogłoszona");
        C(Count("SAY-CUT [goal]") > 0 && lines.Any(l => IsSay(l) && l.Contains("[goal]") && l.Contains("(powtórka)")), "cel przerwany klawiszem wraca po odpowiedzi");
        C(Count("SAY-LOST") == 0, $"porzucone chronione wypowiedzi: {Count("SAY-LOST")}");
        C(lines.Any(l => IsSay(l) && l.Contains("[hint-tab]")), "Tab w telefonie mówi cel");
        C(Said("Pokoje przełączasz na ekranie głównym") > 0, "strzałka w bok poza ekranem głównym");
        C(Said("Enter naciska pozycję") > 0, "E poza rozmową");
        C(Said("Kupiono") > 0, "zakup mebla potwierdzony");
        C(Count("LOOK kategoria nieczynna") > 0 && !lines.Any(l => l.Contains("PHONE-ITEMS") && l.Contains("nieczynne")), "kategorie nieczynne: wygląd w logu, bez dopisku, bo gra rysuje je jak czynne");
        C(!lines.Any(l => l.Contains("PHONE-ITEMS") && l.Contains("Shop Furniture/FrameKategory 1/Game 1") && l.Contains("stać cię")), "towar zamknięty bez »stać cię«");
        C(Count("ikona bez nazwy") == 0, $"ikony bez nazwy: {Count("ikona bez nazwy")}");
        C(Count("CART-VIEW") >= 3 && Said("Widać:") >= 3, $"kartridże: zdanie o widocznych częściach ({Count("CART-VIEW")}); obrotów: {Count("obrót kartridża")}");
    }
}
