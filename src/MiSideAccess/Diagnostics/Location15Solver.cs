#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Scenes.Location13;
using MiSideAccess.Scenes.Location15;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location15Solver
{
    private static readonly PlanRunner R = new("scena 17");
    private static bool _init;
    private static PlanRunner.Step _cur;
    private static Action _then;
    private static float _curAt, _idleSince = -1f, _nextPress = -1f, _phaseAt = -1f, _sleepUntil = -1f;
    private static int _fails, _phase, _idPhase, _safePhase;
    private static string _failName;
    private static readonly Queue<string> Seq = new();

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails { get; private set; }

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string WayName => Localization.Strings.T("way.name");
    private static Location15Profile P => Location15Profile.Inst;
    private static string S(string key) => Location15Strings.Get(key);
    private static bool ManualLogin => FullPlayAutopilot.Variant("konsola-recznie17");

    public static void DumpState()
    {
        var p = P;
        R.DumpState(p == null ? null : $"część {p.Cur}; konsola: ekran {p.Console.Cur}; ekrany z numerami: aktywne {p.ScreenId.Active}, złych {p.ScreenId.Wrong}; kroki kluczowych chwil {p.KeySteps}");
    }

    private static void Begin(PlanRunner.Step s)
    {
        _cur = s;
        _curAt = Now;
        Log("TEST-STEP", "scena 17: " + s.Name);
        try { s.Init(); } catch { }
    }

    private static Location15Profile.Stage _stage = (Location15Profile.Stage)(-1);
    private static float _stageAt = -1f, _sceneAt = -1f;

    private static float StageLimit(Location15Profile.Stage s) => s switch
    {
        Location15Profile.Stage.Core => 480f,
        Location15Profile.Stage.Exit => 600f,
        Location15Profile.Stage.Day => 480f,
        _ => 300f,
    };

    private static bool StageStalled(Location15Profile.Stage cur)
    {
        if (R.Aborted) return true;
        if (_sceneAt < 0f) _sceneAt = Now;
        if (Now - _sceneAt > 2100f) { R.Abort("scena 17 trwa ponad 35 minut"); DumpState(); return true; }
        if (cur != _stage) { _stage = cur; _stageAt = Now; Log("TEST-STEP", $"scena 17: część {cur}"); return false; }
        if (Now - _stageAt <= StageLimit(cur)) return false;
        R.Abort($"część {cur} trwa ponad {StageLimit(cur):F0} s");
        DumpState();
        return true;
    }

    public static void Tick()
    {
        var p = P;
        if (p == null) return;
        if (!_init)
        {
            _init = true;
            Log("TEST-STEP", $"scena 17: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : SceneKind.FromPreviousScene ? "łańcuch Single" : "menu")}, etap {SceneKind.EntryLevel}; warianty: {(FullPlayAutopilot.Variant("pomiar17") ? "pomiar17 " : string.Empty)}{(ManualLogin ? "konsola-recznie17 " : string.Empty)}{(FullPlayAutopilot.Variant("znajdzki") ? "znajdzki " : string.Empty)}{(FullPlayAutopilot.Variant("sejf") ? "sejf" : string.Empty)}");
        }
        PatternTick();
        if (Keys.SyntheticPending > 0) return;
        if (StageStalled(p.Cur)) return;
        if (Collect)
        {
            if (p.Cur >= Location15Profile.Stage.Day && !_colDone) { _colDone = true; FullPlayAutopilot.Done("kolekcja17: sypialnia i konsola sprawdzone (część Day)"); return; }
            if (!Console18 && CollectEarly(p)) return;
        }
        if (ShortRun && p.Cur == Location15Profile.Stage.Bedroom && Now - _stageAt > 3f
            && (SceneBeats.IsHeard("l17.bedroom") || Now - _stageAt > 30f) && !Speech.ProtectedBusy())
        {
            FullPlayAutopilot.Done("scena 17 do sypialni (wariant lazienka17)");
            return;
        }
        if (_cur != null)
        {
            PlanRunner.St r;
            try { r = _cur.Run(); } catch (Exception ex) { Log("TEST-STEP-FAIL", $"{_cur.Name}: {ex.GetType().Name}"); r = PlanRunner.St.Failed; }
            if (r == PlanRunner.St.Running && Now - _curAt > _cur.Timeout) { Log("TEST-STEP", $"{_cur.Name}: przekroczony czas"); r = PlanRunner.St.Failed; }
            if (r == PlanRunner.St.Running) return;
            if (r == PlanRunner.St.Failed && !_cur.Soft) { HardFails++; Log("TEST-STEP-FAIL", _cur.Name); }
            if (r == PlanRunner.St.Failed) { _fails = _cur.Name == _failName ? _fails + 1 : 1; _failName = _cur.Name; }
            else { _fails = 0; _failName = null; }
            if (_fails >= 12) { R.Abort($"krok „{_cur.Name}” nieudany {_fails} razy pod rząd"); DumpState(); }
            _cur = null;
            _idleSince = Now;
            if (_then != null) { var t = _then; _then = null; try { t(); } catch (Exception ex) { Log("TEST-STEP-FAIL", $"krok po marszu: {ex.GetType().Name}"); } }
            return;
        }
        if (Now < _sleepUntil) { _idleSince = Now; return; }
        if (p.KeyMomentBusy)
        {
            if (_kmWaitAt < 0f) { _kmWaitAt = Now; Log("TEST-STEP", "scena 17: czekam, aż kluczowa chwila wybrzmi"); }
            if (Now - _kmWaitAt < 15f) { _idleSince = Now; return; }
        }
        else _kmWaitAt = -1f;
        if (ChoiceReader.Open) { Begin(R.Choose("okno wyboru (pierwsza odpowiedź)", () => 0)); return; }
        if (p.Console.Active) { ConsoleTick(p); _idleSince = Now; return; }
        if (p.ScreenId.Active) { ScreenIdTick(p); _idleSince = Now; return; }
        if (MinigameHost.Owns) { _idleSince = Now; return; }
        if (KeyHintWatcher.VisibleComponent("E") != null && !p.LyingAfterThrow && !Locomotion.Active && !Interact.Busy)
        {
            if (_hintSeen < 0f) _hintSeen = Now;
            if (Now - _hintSeen < 1.0f) return;
            _hintSeen = -1f;
            Begin(R.KeyHintE(string.Empty, 40f));
            return;
        }
        _hintSeen = -1f;
        if (GameplayGate.Mode != GameplayMode.Walk || Locomotion.Active || Interact.Busy) { _idleSince = Now; return; }
        if (FullPlayAutopilot.Variant("sejf") && SafeTick(p)) return;
        if (FullPlayAutopilot.Variant("znajdzki") && OptionalTick(p)) return;
        if (Collect && !Console18 && CollectTick(p)) return;
        var way = CurrentWay();
        if (way != null && !way.Key.StartsWith("l17:way:wait", StringComparison.Ordinal))
        {
            if (way.Key == _wayKey && Now - _wayAt < 4f) { if (++_wayRepeat >= 8) { R.Abort($"Dalsza droga „{way.Key}” powtarza się bez postępu"); DumpState(); return; } }
            else _wayRepeat = 0;
            _wayKey = way.Key;
            _wayAt = Now;
            if (way.Key.StartsWith("l17:way:look", StringComparison.Ordinal))
            {
                Begin(R.Go(WayName, soft: true, wait: 5f));
                _then = () => { _sleepUntil = Now + 2.5f; Log("TEST-STEP", "scena 17: wzrok na bryłę gry, czekam 2,5 s (spojrzenie)"); };
                return;
            }
            Begin(way.Door != null || way.Use != null ? R.Pass(WayName, soft: true, wait: 8f) : R.Go(WayName, soft: true, wait: 8f));
            return;
        }
        if (_idleSince < 0f) _idleSince = Now;
        if (Now - _idleSince > (p.Cur == Location15Profile.Stage.Exit ? 420f : 200f)) { R.Abort($"bez celu przez {Now - _idleSince:F0} s w części {p.Cur}"); DumpState(); }
    }

    private static float _hintSeen = -1f, _kmWaitAt = -1f;
    private static bool ShortRun => FullPlayAutopilot.Variant("lazienka17");
    private static string _wayKey;
    private static float _wayAt = -1f;
    private static int _wayRepeat;

    private static GameWayGoal CurrentWay()
    {
        Targets.RefreshNow();
        var t = Targets.All.FirstOrDefault(x => x.GameWay != null);
        return t?.GameWay;
    }

    private static void ConsoleTick(Location15Profile p)
    {
        var c = p.Console;
        if (Now < _nextPress) return;
        if (ArcadeStop19) { ArcadeStopTick(c); return; }
        if (!Arcade19 && c.ArcadeStopped && !_arcAsked) { _arcAsked = true; Log("TEST-STEP", "scena 17: automat stoi przy grze zręcznościowej, test prowadzi dalej bez gry"); AutoTwice("dalej bez gry zręcznościowej"); return; }
        if (Collect && ConsoleCollect(p, c)) return;
        if (Arcade19) { ArcadeTick(c); return; }
        if (!ManualLogin)
        {
            if (c.Cur == Location13Console.Screen.Entry && !c.AutoUsed && c.EntryReady) AutoTwice("konsola");
            return;
        }
        if (Seq.Count > 0)
        {
            if (c.Cur == Location13Console.Screen.Entry)
            {
                c.TestPress(Seq.Dequeue());
                _nextPress = Now + 0.45f;
            }
            return;
        }
        switch (_phase)
        {
            case 0:
                if (c.Cur != Location13Console.Screen.Entry || !c.EntryReady) return;
                foreach (var b in new[] { "Left", "Left", "Left", "Interactive", "Right", "Right", "Right", "Down", "Interactive", "Up", "Right", "Interactive" }) Seq.Enqueue(b);
                Log("TEST-STEP", "scena 17: logowanie ręcznie (przyciski gry przez most konsoli)");
                _phase = 1;
                _nextPress = Now + 1.5f;
                return;
            case 1:
                if (c.Cur == Location13Console.Screen.Folders || c.Cur == Location13Console.Screen.Input)
                {
                    if (_phaseAt < 0f) _phaseAt = Now;
                    if (Now - _phaseAt < 2f) return;
                    R.Press(Keys.Info1, "F1 przy konsoli");
                    _phase = 2;
                    _nextPress = Now + 3f;
                    return;
                }
                if (c.Fails >= 1 && c.Cur == Location13Console.Screen.Entry && c.EntryReady && !c.AutoUsed) { Log("TEST-STEP", "scena 17: ręczne logowanie nie wyszło, automat"); AutoTwice("konsola po nieudanym logowaniu"); _phase = 3; }
                return;
            case 2:
                R.Press(Keys.Info3, "F3 przy konsoli (kartka obok ekranu)");
                _phase = 3;
                _nextPress = Now + 2.5f;
                return;
            case 3:
                if (c.AutoUsed) return;
                AutoTwice("konsola: foldery, wersja i indeks");
                _phase = 4;
                return;
        }
    }

    private static void AutoTwice(string why)
    {
        R.Press(Keys.Use, "Shift z Enter (" + why + ")", KeyCode.LeftShift);
        Begin(R.Sleep(1.2f));
        _then = () => { R.Press(Keys.Use, "Shift z Enter drugi raz (" + why + ")", KeyCode.LeftShift); Log("TEST-STEP", "scena 17: automat na żądanie: " + why); };
        _nextPress = Now + 5f;
    }

    private static void ScreenIdTick(Location15Profile p)
    {
        var s = p.ScreenId;
        if (Now < _nextPress) return;
        switch (_idPhase)
        {
            case 0:
                if (Speech.ProtectedBusy()) return;
                R.Press(Keys.ItemNext, "Page Down: pierwszy mniejszy ekran");
                _idPhase = 1;
                _nextPress = Now + 1.5f;
                return;
            case 1:
                R.Press(Keys.ItemNext, "Page Down: drugi mniejszy ekran");
                _idPhase = 2;
                _nextPress = Now + 1.5f;
                return;
            case 2:
                {
                    string want = string.Empty;
                    try { want = s.Sid?.IDplayer ?? string.Empty; } catch { }
                    int bad = want.Length > 0 && want[0] == '1' ? 2 : 1;
                    for (int i = 0; i < 4; i++) Seq.Enqueue(((bad + 2 * i) % 10).ToString());
                    Log("TEST-STEP", "scena 17: zły numer ręcznie (cztery różne cyfry)");
                    _idPhase = 3;
                    return;
                }
            case 3:
                if (Seq.Count > 0) { TestDigit(s, Seq.Dequeue()[0] - '0'); _nextPress = Now + 0.5f; return; }
                _idPhase = 4;
                _nextPress = Now + 2.5f;
                return;
            case 4:
                R.Press(Keys.Info1, "F1: stan pola");
                _idPhase = 5;
                _nextPress = Now + 3f;
                return;
            case 5:
                TestDigit(s, 10);
                Log("TEST-STEP", "scena 17: R (czyszczenie pola), jak wybór R i E");
                _idPhase = 6;
                _nextPress = Now + 2f;
                return;
            case 6:
                AutoTwice("ekrany z numerami");
                _idPhase = 7;
                return;
        }
    }

    private static void TestDigit(Location15ScreenId s, int b)
    {
        var sid = s.Sid;
        if (sid == null) return;
        try { sid.indexChange = b; sid.ChangeUpdate(); sid.ClickButton(); Log("TEST-SIM", $"ekrany z numerami: przycisk {(b <= 9 ? b.ToString() : "R")} (jak klawisz gracza)"); }
        catch (Exception ex) { Log("TEST-SIM", $"ekrany z numerami: {ex.GetType().Name}"); }
    }

    private static List<PlanRunner.Step> _safePlan;

    private static bool SafeTick(Location15Profile p)
    {
        if (p.Cur != Location15Profile.Stage.Murder) return false;
        if (_safePhase == 0 && p.RoomOf(WorldRefs.FeetOrZero) != "dol") return false;
        if (_safePhase == 0) { _safePlan = KeypadTest.Plan17(R); Log("TEST-STEP", $"scena 17: sejf: plan {_safePlan.Count} kroków"); }
        if (_safePhase < _safePlan.Count)
        {
            var s = _safePlan[_safePhase++];
            s.Init();
            Begin(s);
            return true;
        }
        FullPlayAutopilot.Done("sejf: scena 17 sprawdzona (klawiatura zamka i blokada)");
        return true;
    }

    private static readonly HashSet<string> Taken = new(StringComparer.Ordinal);

    private static bool OptionalTick(Location15Profile p)
    {
        foreach (var name in new[] { S("oi.flash"), S("oi.cartridge") })
        {
            if (Taken.Contains(name) || !R.Has(name)) continue;
            Targets.RefreshNow();
            var t = Targets.All.FirstOrDefault(x => PlanRunner.Match(x, name));
            if (t == null || t.FlatDistance(WorldRefs.FeetOrZero) > 9f) continue;
            Taken.Add(name);
            Log("TEST-STEP", $"scena 17: rzecz nieobowiązkowa: {name}");
            Begin(R.Use(name, wait: 10f));
            return true;
        }
        return false;
    }

    private static bool Collect => FullPlayAutopilot.Variant("kolekcja17");
    private static int _colPhase, _conPhase;
    private static float _colAt = -1f;
    private static bool _colDone, _conEntered;

    private static string FlashName => Localization.Strings.T("col.flash");

    private static Target FlashTarget()
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(x => x.Kind == TargetKind.Interactive && Collectibles.IsCollectible(x) && x.Path != null && x.Path.EndsWith("FlashMita", StringComparison.Ordinal));
    }

    private static void PressG(string why)
    {
        R.Press(Keys.RemoteUse, "G: " + why);
        if (Config.Settings.ConfirmRemoteUse.Value) Keys.Inject(Keys.RemoteUse);
    }

    private static bool CollectEarly(Location15Profile p)
    {
        if (_colPhase == 2)
        {
            if (Location15Profile.PlayerClip()?.Contains("Player Take") == true || Now - _colAt > 3f)
            {
                bool take = Location15Profile.PlayerClip()?.Contains("Player Take") == true;
                var z = p.InQuest(3, "Trigger NearMita");
                Trigger_Event te = null;
                try { te = z?.GetComponent<Trigger_Event>(); } catch { }
                if (te != null && take)
                {
                    try { te.TargetEnter(); Log("TEST-SIM", "strefa przy postaci wywołana jak wejście gracza w trakcie animacji wzięcia (odtworzenie przypadku z logu Lesa)"); }
                    catch (Exception ex) { Log("TEST-SIM", $"strefa przy postaci: {ex.GetType().Name}"); }
                }
                else Log("TEST-COL", $"animacja wzięcia {(take ? "jest" : "NIE ruszyła")}; strefa {(te != null ? "znana" : "BRAK")}");
                _colPhase = 3;
                _colAt = Now;
            }
            return true;
        }
        if (_colPhase == 3)
        {
            if (Collectibles.Interruptions > 0 || Now - _colAt > 12f)
            {
                Collectibles.TestNoShield = false;
                Log("TEST-COL", $"po wywołaniu strefy: przerwań wzięcia {Collectibles.Interruptions}, zapisów {Collectibles.Saved}; ochrona znowu włączona");
                _colPhase = 4;
                _colAt = Now;
            }
            return false;
        }
        return false;
    }

    private static bool CollectTick(Location15Profile p)
    {
        switch (_colPhase)
        {
            case 0:
            {
                if (p.Cur != Location15Profile.Stage.Bedroom || !Location15Profile.Armed(p.InQuest(3, "Trigger NearMita"))) return false;
                var t = FlashTarget();
                if (t == null) { if (_colAt < 0f) { _colAt = Now; Log("TEST-COL", "strefa przy postaci uzbrojona, pendrive’a nie ma na liście"); } return false; }
                Log("TEST-COL", FormattableString.Invariant($"strefa przy postaci uzbrojona; pendrive na liście ({t.FlatDistance(WorldRefs.FeetOrZero):F2} m); G z ochroną"));
                WalkNav.Select(t);
                PressG("pendrive przy uzbrojonej strefie (ochrona)");
                _colPhase = 1;
                _colAt = Now;
                Begin(R.Sleep(3f));
                return true;
            }
            case 1:
            {
                Log("TEST-COL", $"po pierwszym G: odmów ochrony {Collectibles.Refusals}");
                var t = FlashTarget();
                if (t == null) { Log("TEST-COL", "pendrive’a nie ma na liście po odmowie"); _colPhase = 4; return false; }
                Collectibles.TestNoShield = true;
                WalkNav.Select(t);
                PressG("pendrive bez ochrony (odtworzenie przypadku z logu Lesa)");
                _colPhase = 2;
                _colAt = Now;
                return true;
            }
            case 4:
            {
                if (Now - _colAt < 2f || !p.Following) return false;
                var t = FlashTarget();
                if (t == null) return false;
                Log("TEST-COL", FormattableString.Invariant($"po scenie przy postaci: pendrive znowu na liście ({t.FlatDistance(WorldRefs.FeetOrZero):F2} m); zwykłe użycie"));
                _colPhase = 5;
                _colAt = Now;
                Begin(R.Use(FlashName, wait: 10f));
                return true;
            }
            case 5:
                if (Collectibles.Saved > 0 || Now - _colAt > 20f) { Log("TEST-COL", $"po użyciu: zapisów rzeczy do kolekcji {Collectibles.Saved}"); _colPhase = 6; }
                return Collectibles.Saved == 0 && Now - _colAt <= 20f;
        }
        return false;
    }

    private static bool Console18 => FullPlayAutopilot.Variant("konsola18");

    private static bool ConsoleCollect18(Location15Profile p, Location13Console c)
    {
        switch (_conPhase)
        {
            case 0:
                if (!c.FlashPaused) return false;
                Log("TEST-COL", "konsola: automat stoi przed wyborem wersji (pozycja z pendrive’em)");
                _conPhase = 1;
                _colAt = Now;
                return true;
            case 1:
            {
                string t = c.FlashText;
                if (t == null) { if (Now - _colAt > 15f) { Log("TEST-COL", "konsola: zdanie zatrzymania NIE padło w 15 s"); _conPhase = 2; } return true; }
                bool whole = Speech.HeardFully(t, c.FlashSince);
                if (!whole && Now - _colAt < 45f) return true;
                Log("TEST-COL", $"konsola: zdanie zatrzymania wybrzmiało w całości: {(whole ? "tak" : "NIE")}");
                R.Press(Keys.Info1, "F1 na liście folderów");
                _conPhase = 2;
                _colAt = Now;
                _nextPress = Now + 1.5f;
                return true;
            }
            case 2:
                Log("TEST-COL", $"konsola: po F1 powtórzeń zdania o pendrivie {c.F1FlashRepeats}");
                AutoTwice("konsola: drugie żądanie przy pendrivie");
                _conPhase = 3;
                _colAt = Now;
                return true;
            case 3:
                if (c.FlashTakenByAuto) { Log("TEST-COL", "konsola: pendrive wzięty przez automat, w zapisie: tak"); _conPhase = 4; return false; }
                if (Now - _colAt > 40f) { Log("TEST-COL", $"konsola: pendrive NIE wzięty przez automat w 40 s (zostaje: {p.ConsoleFlashLeft()})"); _conPhase = 4; }
                return false;
        }
        return false;
    }

    private static void CheckConsole18(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        C(Has("automat stoi przed wyborem wersji"), "S18C CON-STOP: " + (Has("automat stoi przed wyborem wersji") ? "automat stanął przy pozycji z pendrive’em" : "BRAK zatrzymania"));
        int scr = Array.FindIndex(seg, l => l.Contains(" CONSOLE-SCREEN Entry -> Folders"));
        int item = scr < 0 ? -1 : Array.FindIndex(seg, scr, l => l.Contains(" SAY-TEST [console] ") && !l.Contains("[console] Ekran:"));
        int stop = scr < 0 ? -1 : Array.FindIndex(seg, scr, l => l.Contains(" SAY-TEST ") && l.Contains("Automat stoi przed wyborem wersji"));
        C(item >= 0 && stop > item, $"S18C CON-ORDER: odczyt pozycji {(item >= 0 ? Tail(seg[item], "[console]") : "BRAK")}; zdanie zatrzymania {(stop < 0 ? "BRAK" : stop > item ? "po nim" : "PRZED nim")}");
        C(Has("zdanie zatrzymania wybrzmiało w całości: tak"), "S18C CON-WHOLE: " + (Has("zdanie zatrzymania wybrzmiało w całości: tak") ? "wybrzmiało w całości, nic go nie ucięło" : "NIE wybrzmiało w całości"));
        int f1 = stop < 0 ? -1 : Array.FindIndex(seg, stop, l => l.Contains(" KEY-TEST F1"));
        bool rep = f1 >= 0 && seg.Skip(f1).Any(l => l.Contains("F1: zdanie o pendrivie powtórzone")) && seg.Skip(f1).Any(l => l.Contains(" SAY-TEST [f1]") && l.Contains("Automat stoi przed wyborem wersji"));
        C(rep, "S18C CON-F1: " + (rep ? "F1 powtórzyło zdanie zatrzymania" : "F1 NIE powtórzyło zdania"));
        bool take = Has("automat bierze pozycję z pendrive’em sam") && Has("pendrive wzięty przez automat, w zapisie: tak") && Has("automat wziął pendrive: zapis ma go");
        C(take, "S18C CON-TAKE: " + (take ? Tail(seg.First(l => l.Contains("automat wziął pendrive: zapis ma go")), "automat wziął") : "automat NIE wziął pendrive’a"));
        bool taken = seg.Any(l => l.Contains(" SAY-TEST ") && l.Contains("Pendrive wzięty i zapisany w kolekcji"));
        C(taken, "S18C CON-TAKEN-SAY: zdanie o wzięciu " + (taken ? "padło" : "BRAK"));
        C(Has("automat konsoli skończył na ekranie potwierdzenia"), "S18C CON-DONE: " + (Has("automat konsoli skończył") ? "automat do ekranu potwierdzenia po wzięciu" : "BRAK końca konsoli"));
        C(!Has(" BEAT l17.warn_lever:"), "S18C LEVER: zdanie przy dźwigni " + (Has(" BEAT l17.warn_lever:") ? "PADŁO (pendrive nie wzięty)" : "nie padło (pendrive wzięty)"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
        C(exc == 0, $"S18C EXC: wyjątków i łatek, które nie weszły: {exc}");
        int stepFail = seg.Count(l => l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"S18C STEP-FAIL: {stepFail}");
    }

    private static bool Arcade19 => FullPlayAutopilot.Variant("o19b");
    private static int _arcPhase;
    private static float _arcAt = -1f, _arcLogAt = -100f;

    private static void ArcadeTick(Location13Console c)
    {
        if (Seq.Count > 0)
        {
            if (c.Cur == Location13Console.Screen.Entry) { c.TestPress(Seq.Dequeue()); _nextPress = Now + 0.45f; }
            return;
        }
        switch (_arcPhase)
        {
            case 0:
                if (c.Cur != Location13Console.Screen.Entry || !c.EntryReady) return;
                foreach (var b in new[] { "Left", "Left", "Left", "Interactive", "Right", "Right", "Right", "Down", "Interactive", "Up", "Right", "Interactive" }) Seq.Enqueue(b);
                Log("TEST-STEP", "o19b: logowanie przyciskami gry (bez automatu konsoli)");
                _arcPhase = 1;
                _arcAt = Now;
                _nextPress = Now + 1.5f;
                return;
            case 1:
                if (c.Cur != Location13Console.Screen.Folders)
                {
                    if (c.Fails >= 1 && c.Cur == Location13Console.Screen.Entry && c.EntryReady && Now - _arcAt > 3f) { Log("TEST-STEP", "o19b: logowanie nie wyszło, jeszcze raz"); _arcPhase = 0; }
                    return;
                }
                _arcPhase = 2;
                _arcAt = Now;
                _nextPress = Now + 2f;
                return;
            case 2:
            case 3:
            {
                int want = _arcPhase == 2 ? 33 : 12;
                int idx = c.TestFolderIndex(want);
                if (idx < 0) { if (Now - _arcAt > 30f) { R.Abort($"o19b: pozycji {want} nie ma na liście folderów"); DumpState(); } return; }
                int cur = c.TestCursor;
                if (cur != idx) { c.TestPress(cur < idx ? "Down" : "Up"); _nextPress = Now + 0.45f; return; }
                c.TestPress("Interactive");
                Log("TEST-STEP", $"o19b: Enter na pozycji folderu {want}");
                _arcPhase++;
                _arcAt = Now;
                _nextPress = Now + 1.6f;
                return;
            }
            case 4:
                if (c.Cur != Location13Console.Screen.Game) { if (Now - _arcAt > 12f) { R.Abort("o19b: gra zręcznościowa nie otworzyła się w 12 s"); DumpState(); } return; }
                Log("TEST-STEP", "o19b: gra zręcznościowa otwarta; automat gra sam");
                _arcPhase = 5;
                _arcAt = Now;
                return;
            case 5:
                if (QuadLinerAuto.Wins > 0 || Now - _arcAt > 240f)
                {
                    Log("TEST-STEP", FormattableString.Invariant($"o19b: koniec gry: wygranych {QuadLinerAuto.Wins}, przegranych {QuadLinerAuto.Losses}, po {Now - _arcAt:F0} s"));
                    _arcPhase = 6;
                    _nextPress = Now + 2.5f;
                    return;
                }
                if (Now - _arcLogAt > 20f) { _arcLogAt = Now; Log("TEST-STEP", FormattableString.Invariant($"o19b: fala {QuadLinerAuto.WaveNow} z {QuadLinerAuto.WaveCount}, przegranych {QuadLinerAuto.Losses}, {Now - _arcAt:F0} s")); }
                return;
            case 6:
                c.TestExitGame();
                _arcPhase = 7;
                _arcAt = Now;
                _nextPress = Now + 1f;
                return;
            case 7:
                if (c.Cur == Location13Console.Screen.Folders || Now - _arcAt > 10f)
                {
                    _arcPhase = 8;
                    FullPlayAutopilot.Done($"o19b: gra zręcznościowa z automatem: wygranych {QuadLinerAuto.Wins}, przegranych {QuadLinerAuto.Losses}; ekran {c.Cur}");
                }
                return;
        }
    }

    private static bool ArcadeStop19 => FullPlayAutopilot.Variant("o19h");
    private static bool _arcAsked;
    private static int _stopPhase, _stopPresses;
    private static float _stopAt = -1f;

    private static void ArcadeStopTick(Location13Console c)
    {
        switch (_stopPhase)
        {
            case 0:
                if (c.Cur != Location13Console.Screen.Entry || !c.EntryReady || c.AutoUsed) return;
                AutoTwice("o19h: automat konsoli od logowania");
                _stopPhase = 10; _stopAt = Now; _nextPress = Now + 1.3f;
                return;
            case 10:
                if (!c.AutoOn) { if (Now - _stopAt > 15f) { R.Abort("o19h: automat konsoli nie ruszył w 15 s"); DumpState(); } return; }
                _stopPhase = 11; _nextPress = Now + 0.3f;
                return;
            case 11:
                R.Press(Keys.ItemRead, $"o19h: Shift z Home (zatrzymanie automatu konsoli, ekran {c.Cur})", KeyCode.LeftShift);
                _stopPhase = 12; _nextPress = Now + 0.5f;
                return;
            case 12:
                Log("TEST-ARC", $"po Shift z Home: automat prowadzi {(c.AutoOn ? "TAK (błąd)" : "nie")}, zatrzymań klawiszem {c.KeyPauses}, ekran {c.Cur}");
                _stopPresses = c.ModPresses;
                _stopPhase = 13; _nextPress = Now + 2.5f;
                return;
            case 13:
                Log("TEST-ARC", $"w przerwie bez naciśnięć automatu: {(c.ModPresses == _stopPresses ? "tak" : $"NIE ({c.ModPresses - _stopPresses})")}");
                R.Press(Keys.ItemRead, "o19h: Shift z Home (wznowienie automatu konsoli)", KeyCode.LeftShift);
                _stopPhase = 14; _nextPress = Now + 0.5f;
                return;
            case 14:
                Log("TEST-ARC", $"po drugim Shift z Home: automat prowadzi {(c.AutoOn ? "tak" : "NIE")}, wznowień {c.KeyResumes}");
                _stopPhase = 1; _stopAt = Now;
                return;
            case 1:
                if (!c.ArcadeStopped) { if (Now - _stopAt > 40f) { R.Abort("o19h: automat nie stanął w folderach w 40 s"); DumpState(); } return; }
                Log("TEST-ARC", "automat stoi w folderach przy grze zręcznościowej");
                _stopPresses = c.ModPresses;
                _stopPhase = 2; _stopAt = Now;
                return;
            case 2:
            {
                string t = c.ArcadeText;
                if (t == null) { if (Now - _stopAt > 15f) { Log("TEST-ARC", "zdanie zatrzymania NIE padło w 15 s"); _stopPhase = 3; } return; }
                bool whole = Speech.HeardFully(t, c.ArcadeSince);
                if (!whole && Now - _stopAt < 45f) return;
                Log("TEST-ARC", $"zdanie zatrzymania wybrzmiało w całości: {(whole ? "tak" : "NIE")}; naciśnięć automatu od zatrzymania {c.ModPresses - _stopPresses}");
                R.Press(Keys.Info1, "o19h: F1 na liście folderów");
                _stopPhase = 3; _nextPress = Now + 1.5f;
                return;
            }
            case 3:
                Log("TEST-ARC", $"po F1 powtórzeń zdania o grze zręcznościowej {c.F1ArcadeRepeats}");
                _stopPhase = 4;
                FullPlayAutopilot.Done("o19h: automat stoi w folderach przy grze zręcznościowej");
                return;
        }
    }

    private static void CheckArcadeStop19(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        C(Has("TEST-ARC po Shift z Home: automat prowadzi nie") && Has("TEST-ARC w przerwie bez naciśnięć automatu: tak") && Has("automat konsoli zatrzymany (Shift z Home)"), "S19H PAUSE: " + Last(" TEST-ARC po Shift z Home") + "; " + Last(" TEST-ARC w przerwie"));
        C(Has("TEST-ARC po drugim Shift z Home: automat prowadzi tak") && Has("automat konsoli rusza (Shift z Home: wznowienie)"), "S19H RESUME: " + Last(" TEST-ARC po drugim Shift z Home"));
        int stops = seg.Count(l => l.Contains(" CONSOLE-AUTO automat stoi w folderach"));
        C(stops == 1, $"S19H STOP: zatrzymań w folderach {stops}; " + Last(" CONSOLE-AUTO automat stoi w folderach"));
        C(Has("CONSOLE-ARCADE zdanie: automat stoi w folderach przy grze zręcznościowej (z napisem folderu, po odczycie pozycji: tak)"), "S19H SAY: " + Last(" CONSOLE-ARCADE zdanie:"));
        C(Has("TEST-ARC zdanie zatrzymania wybrzmiało w całości: tak; naciśnięć automatu od zatrzymania 0"), "S19H WHOLE: " + Last(" TEST-ARC zdanie zatrzymania"));
        C(!Has("TEST-ARC po F1 powtórzeń zdania o grze zręcznościowej 0") && Has("TEST-ARC po F1 powtórzeń"), "S19H F1: " + Last(" TEST-ARC po F1"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
        C(exc == 0, $"S19H EXC: wyjątków i łatek, które nie weszły: {exc}");
    }

    private static void CheckArcade19(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        C(Has("BUTTON-BRIDGE łatki mostu przycisków: 2 z 2") && Has("BUTTON-BRIDGE zakres: QuadLinerMain.Update"), "S19B BRIDGE: " + Last(" BUTTON-BRIDGE łatki mostu"));
        C(Has("QL-AUTO gra zręcznościowa na ekranie (faza 2)") && Has("automat włączony (QuadLinerAutoPlay)"), "S19B AUTO: " + Last(" QL-AUTO gra zręcznościowa na ekranie"));
        C(Has("QL-AUTO gra ruszyła (automat: pierwsze naciśnięcie)"), "S19B START: " + (Has("QL-AUTO gra ruszyła") ? "automat ruszył grę sam" : "BRAK"));
        int ach = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 22 w"));
        C(ach >= 0, "S19B ACH: " + (ach >= 0 ? Tail(seg[ach], "ACH-EVENT") : "BRAK wpisu nr 22"));
        C(Has("QL-AUTO wygrana: wszystkie fale"), "S19B WIN: " + Last(" QL-AUTO wygrana"));
        int losses = seg.Count(l => l.Contains(" QL-AUTO przegrana w fali"));
        ModLog.Line("TEST-INFO", $"S19B LOSSES: przegranych {losses}{(losses > 0 ? ": " + string.Join(" | ", seg.Where(l => l.Contains(" QL-AUTO przegrana w fali")).Select(l => Tail(l, "przegrana")).Take(5)) : string.Empty)} (gra po przegranej zaczyna od pierwszej fali)");
        int g0 = Array.FindIndex(seg, l => l.Contains(" CONSOLE-SCREEN Folders -> Game"));
        int g1 = g0 < 0 ? -1 : Array.FindIndex(seg, g0, l => l.Contains(" CONSOLE-SCREEN Game -> "));
        int quiet = g0 < 0 ? -1 : seg.Skip(g0).Take((g1 < 0 ? seg.Length : g1) - g0).Count(l => l.Contains(" CONSOLE-KEY ") || l.Contains(" CONSOLE-AUTO "));
        C(g0 >= 0 && quiet == 0, $"S19B CONSOLE-QUIET: przycisków konsoli w czasie gry {quiet}");
        C(g1 >= 0 && seg[g1].Contains("Game -> Folders"), "S19B EXIT: " + (g1 >= 0 ? Tail(seg[g1], "CONSOLE-SCREEN") : "BRAK wyjścia z gry"));
        C(Has("QL-AUTO koniec gry zręcznościowej po"), "S19B END: " + Last(" QL-AUTO koniec gry zręcznościowej po"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł") || (l.Contains(" QL-AUTO ") && l.Contains("krok automatu:")));
        C(exc == 0, $"S19B EXC: wyjątków i łatek, które nie weszły: {exc}");
        int stepFail = seg.Count(l => l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"S19B STEP-FAIL: {stepFail}");
    }
    private static bool ConsoleCollect(Location15Profile p, Location13Console c)
    {
        if (Console18) return ConsoleCollect18(p, c);
        switch (_conPhase)
        {
            case 0:
                if (!c.FlashPaused) return false;
                Log("TEST-COL", "konsola: automat stoi przed wyborem wersji (pozycja z pendrive’em)");
                _conPhase = 1;
                _nextPress = Now + 4f;
                return true;
            case 1:
            {
                int idx = c.TestFlashIndex(out string what);
                if (idx < 0) { Log("TEST-COL", $"konsola: nie ma drogi do pozycji z pendrive’em na liście (zostaje: {p.ConsoleFlashLeft()})"); _conPhase = 3; return true; }
                int cur = c.TestCursor;
                if (cur != idx) { c.TestPress(cur < idx ? "Down" : "Up"); _nextPress = Now + 0.45f; return true; }
                c.TestPress("Interactive");
                Log("TEST-COL", $"konsola: Enter na pozycji „{what}”");
                _nextPress = Now + 1.6f;
                if (what == "folder") _conEntered = true;
                else { _conPhase = 2; _colAt = Now; }
                return true;
            }
            case 2:
                if (!p.ConsoleFlashLeft()) { Log("TEST-COL", "konsola: pozycja z pendrive’em wzięta (flaga konsoli)"); _conPhase = 3; _nextPress = Now + 2f; return true; }
                if (Now - _colAt > 8f) { Log("TEST-COL", "konsola: pozycja z pendrive’em NIE wzięta po 8 s"); _conPhase = 3; }
                return true;
            case 3:
            {
                if (_conEntered && c.Cur == Location13Console.Screen.Folders)
                {
                    int bi = c.TestBackIndex();
                    int cur = c.TestCursor;
                    if (bi >= 0 && cur != bi) { c.TestPress(cur < bi ? "Down" : "Up"); _nextPress = Now + 0.45f; return true; }
                    if (bi >= 0) { c.TestPress("Interactive"); Log("TEST-COL", "konsola: wstecz do listy głównej"); _nextPress = Now + 1.6f; }
                    _conEntered = false;
                    return true;
                }
                AutoTwice("konsola: dalej po pozycji z pendrive’em");
                _conPhase = 4;
                return true;
            }
        }
        return false;
    }

    private static void CheckCollect17(string[] all, string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string flash = Localization.Strings.T("col.flash");
        C(Has(" COL-SEEN " + flash), "S17C SEEN: " + (Has(" COL-SEEN ") ? Tail(seg.First(l => l.Contains(" COL-SEEN ")), "COL-SEEN") : "BRAK zdania o rzeczy do kolekcji na liście"));
        C(Has(" COL-SHIELD odmowa"), "S17C SHIELD: " + (Has(" COL-SHIELD odmowa") ? Tail(seg.First(l => l.Contains(" COL-SHIELD odmowa")), "COL-SHIELD") : "BRAK odmowy przy uzbrojonej strefie"));
        int brk = Array.FindIndex(seg, l => l.Contains(" COL-TAKE PRZERWANE"));
        bool said = brk >= 0 && seg.Skip(brk).Any(l => l.Contains(" SAY-TEST ") && l.Contains("Wzięcie przerwane"));
        bool back = brk >= 0 && seg.Skip(brk).Any(l => l.Contains(" TARGETS ") && l.Contains(flash));
        C(brk >= 0 && said && back, $"S17C INTERRUPT: przerwanie {(brk >= 0 ? Tail(seg[brk], "PRZERWANE") : "BRAK")}; zdanie {(said ? "tak" : "BRAK")}; rzecz znowu na liście {(back ? "tak" : "NIE")}");
        C(Has(" COL-TAKE wzięte"), "S17C TAKEN: " + (Has(" COL-TAKE wzięte") ? Tail(seg.First(l => l.Contains(" COL-TAKE wzięte")), "wzięte") : "BRAK zapisu pendrive’a po scenie"));
        C(Has("automat stoi przed wyborem wersji"), "S17C CON-STOP: " + (Has("automat stoi przed wyborem wersji") ? "automat stanął przy pozycji z pendrive’em" : "BRAK zatrzymania"));
        C(Has("zdanie zatrzymanego automatu (z napisem folderu)"), "S17C CON-SAY: " + (Has("zdanie zatrzymanego automatu (z napisem folderu)") ? "zdanie z napisem folderu z ekranu" : Has("zdanie zatrzymanego automatu") ? "zdanie z opisem zastępczym" : "BRAK zdania"));
        C(Has("pozycja z pendrive’em wzięta (flaga konsoli)"), "S17C CON-TAKEN: " + (Has("pozycja z pendrive’em wzięta") ? "wzięta przyciskami gry" : "NIE wzięta"));
        C(Has("automat konsoli skończył na ekranie potwierdzenia"), "S17C CON-DONE: " + (Has("automat konsoli skończył") ? "automat do ekranu potwierdzenia po drugim żądaniu" : "BRAK końca konsoli"));
        C(!Has(" BEAT l17.warn_lever:"), "S17C LEVER: zdanie przy dźwigni " + (Has(" BEAT l17.warn_lever:") ? "PADŁO (pendrive nie wzięty)" : "nie padło (pendrive wzięty)"));
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
        C(exc == 0, $"S17C EXC: wyjątków i łatek, które nie weszły: {exc}");
        int stepFail = seg.Count(l => l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"S17C STEP-FAIL: {stepFail}");
    }

    private static int _silentSeen = -1;
    private static bool _windowPatternDone;

    private static void PatternTick()
    {
        if (_silentSeen < 0) _silentSeen = SaveNotice.SilentCount;
        if (!_windowPatternDone && SceneKind.Entry == LocationEntry.Chain && SceneKind.LocationSince > 0f && Time.realtimeSinceStartup - SceneKind.LocationSince > 15f)
        {
            _windowPatternDone = true;
            CopyPattern("okienko17");
        }
        if (SaveNotice.SilentCount == _silentSeen) return;
        _silentSeen = SaveNotice.SilentCount;
        if (SaveNotice.LastSilentScene != SceneKind.NineteenthLocationIndex) return;
        CopyPattern("cichy17");
    }

    internal static void CopyPattern(string name)
    {
        try
        {
            string local = A11y.RealTime.FrameProbe.LocalDir;
            if (local == null) { Log("TEST-PATTERN", $"{name}: brak folderu .local (plik strażnika)"); return; }
            string dir = System.IO.Path.Combine(local, "pelna-0140-wzorce-ZAWIERA-SPOILERY", name);
            System.IO.Directory.CreateDirectory(dir);
            string save = System.IO.Path.Combine(Application.persistentDataPath, "Save");
            var list = new System.Text.StringBuilder();
            int n = 0;
            foreach (var f in System.IO.Directory.GetFiles(save))
            {
                var fn = System.IO.Path.GetFileName(f);
                bool recent = (DateTime.Now - System.IO.File.GetLastWriteTime(f)).TotalSeconds < 10;
                if (fn != "Continue" && !recent) continue;
                string dst = System.IO.Path.Combine(dir, fn);
                System.IO.File.Copy(f, dst, true);
                string sha;
                using (var h = System.Security.Cryptography.SHA256.Create()) sha = Convert.ToHexString(h.ComputeHash(System.IO.File.ReadAllBytes(dst)));
                list.Append($"{fn} {new System.IO.FileInfo(dst).Length} {sha} {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}\n");
                n++;
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "wzorzec-lista.txt"), list.ToString());
            Log("TEST-PATTERN", $"{name}: plików {n} (z Continue) w folderze wzorców");
        }
        catch (Exception ex) { Log("TEST-PATTERN", $"{name}: kopia nie wyszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static double T(string l)
    {
        try { var p = l.Substring(0, 12).Split(':', '.'); return int.Parse(p[0]) * 3600 + int.Parse(p[1]) * 60 + int.Parse(p[2]) + int.Parse(p[3]) / 1000.0; } catch { return -1; }
    }

    internal static int KeyMomentStacked(string[] seg, string id, out string first)
    {
        first = null;
        var beat = seg.FirstOrDefault(l => l.Contains(" BEAT " + id + ":"));
        if (beat == null) return -1;
        int s = beat.IndexOf(" BEAT " + id + ":", StringComparison.Ordinal) + (" BEAT " + id + ":").Length;
        int e = beat.LastIndexOf(" (lokacja", StringComparison.Ordinal);
        string text = (e > s ? beat.Substring(s, e - s) : beat.Substring(s)).Trim();
        string probe = text.Length > 40 ? text.Substring(0, 40) : text;
        int b = Array.FindIndex(seg, l => l.Contains(" SAY-TEST ") && l.Contains(probe));
        int h = Array.FindIndex(seg, l => l.Contains(" WEIGHT-HEARD " + id + ":"));
        if (b < 0 || h < 0 || h < b) return -1;
        static double Sec(string l) => l.Length >= 12 && TimeSpan.TryParse(l.Substring(0, 12), System.Globalization.CultureInfo.InvariantCulture, out var ts) ? ts.TotalSeconds : -1;
        double heardAt = Sec(seg[h]);
        int n = 0;
        for (int i = b + 1; i < h; i++)
        {
            var l = seg[i];
            if (!l.Contains(" SAY-TEST ") || l.Contains(probe) || l.Contains("(klawisz)")) continue;
            double at = Sec(l);
            if (heardAt > 0 && at > 0 && heardAt - at < 0.35) continue;
            n++;
            first ??= l.Substring(Math.Max(0, l.IndexOf(" SAY-TEST ", StringComparison.Ordinal)));
        }
        return n;
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        int index = SceneKind.NineteenthLocationIndex;
        var seg = Location7Solver.LocSegment(all, index);
        C(seg.Length > 0, $"S17 ENTRY [{index}]{(fromPrevious ? " z poprzedniej sceny (łańcuch)" : " wczytana wprost albo po Kontynuuj")}");
        if (seg.Length == 0) return;
        if (FullPlayAutopilot.Variant("sejf")) { KeypadTest.Check17(all, seg, C); return; }
        if (Arcade19) { CheckArcade19(seg, C); return; }
        if (ArcadeStop19) { CheckArcadeStop19(seg, C); return; }
        if (Collect && Console18) { CheckConsole18(seg, C); return; }
        if (Collect) { CheckCollect17(all, seg, C); return; }
        bool Has(string s) => seg.Any(l => l.Contains(s));
        int Count(string s) => seg.Count(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        bool fromCore = seg.Length > 0 && seg.Take(40).Any(l => l.Contains(" L17 wejście") && l.Contains("część Core"));
        bool full = Has(" L17-STAGE Cage -> Murder");
        bool w = FullPlayAutopilot.WeightsAll(seg, all, 30.0, out string wr);
        C(w, $"S17 WEIGHT: {wr}");
        var stages = seg.Where(l => l.Contains(" L17-STAGE ")).Select(l => Tail(l, "L17-STAGE")).ToList();
        C(Has(" L17-STAGE Day -> Exit") || Has(" L17-STAGE Core -> Day") || Has(" L17-STAGE Cage -> Murder"), "S17 STAGES: " + string.Join(" | ", stages));
        if (full)
        {
            foreach (var id in new[] { "l17.bath1", "l17.bath2", "l17.bath3" })
            {
                bool km = seg.Any(l => l.Contains(" BEAT " + id + ":") && l.Contains("kluczowa chwila"));
                bool heard = all.Any(l => l.Contains(" WEIGHT-HEARD " + id + ":"));
                int st = KeyMomentStacked(seg, id, out string firstStack);
                C(km && heard && st == 0, $"S17 KM {id}: {(km ? "kluczowa chwila" : "BRAK")}, {(heard ? "wybrzmiała" : "NIE wybrzmiała")}, inne zdania w trakcie {st}{(firstStack != null ? ": " + firstStack : string.Empty)}");
            }
            C(Has("gra zareagowała na spojrzenie"), "S17 LOOK-BODY: " + (Has("gra zareagowała na spojrzenie") ? Tail(seg.First(l => l.Contains("gra zareagowała na spojrzenie")), "L17-BEAT") : "BRAK reakcji gry"));
            bool vanish = all.Any(l => l.Contains(" WEIGHT-HEARD l17.vanish:"));
            C(vanish, "S17 VANISH: zdanie po spojrzeniu " + (vanish ? "wybrzmiało" : Has(" BEAT l17.vanish:") ? "padło, NIE wybrzmiało" : "BRAK"));
            if (ShortRun)
            {
                bool bed = all.Any(l => l.Contains(" WEIGHT-HEARD l17.bedroom:"));
                C(bed, "S17 BEDROOM: zdanie o postaci w sypialni " + (bed ? "wybrzmiało" : "BRAK"));
                _ = fromCore;
                return;
            }
            int paper = Array.FindIndex(seg, l => l.Contains(" BEAT l17.paper:"));
            int line50 = Array.FindIndex(seg, l => l.Contains(" L17-LINE wiersz [50]"));
            int take = Array.FindIndex(seg, l => l.Contains("branie pierścienia i kartki"));
            C(paper > take && take >= 0 && (line50 < 0 || paper < line50), $"S17 PAPER: wzięcie {take}, zdanie o kartce {paper}, kwestia [50] {line50} (wiersze odcinka)");
            C(Has(" BEAT l17.follow:"), "S17 FOLLOW: " + (Has(" BEAT l17.follow:") ? "zdanie o postaci idącej za graczem" : "BRAK"));
            int aside = Count(" L17 ") - Count("odsunięcie postaci");
            ModLog.Line("TEST-INFO", $"S17 ASIDE: {string.Join(" | ", seg.Where(l => l.Contains("odsunięcie postaci") || l.Contains("na drodze marszu")).Select(l => Tail(l, "L17")).Take(6))}");
            C(Has("CONSOLE-BRIDGE łatki konsoli: 5 z 5") || all.Any(l => l.Contains("CONSOLE-BRIDGE łatki konsoli: 5 z 5")), "S17 BRIDGE: łatki konsoli " + (all.Any(l => l.Contains("CONSOLE-BRIDGE łatki konsoli: 5 z 5")) ? "5 z 5" : "BRAK"));
            C(Has("automat konsoli skończył na ekranie potwierdzenia"), "S17 CONSOLE: " + (Has("automat konsoli skończył") ? "automat do ekranu potwierdzenia" : "BRAK końca konsoli") + "; pole: " + string.Join(" | ", seg.Where(l => l.Contains(" CONSOLE-FIELD ")).Select(l => Tail(l, "CONSOLE-FIELD")).TakeLast(2)));
            if (ManualLogin) C(Has("logowanie udane"), "S17 LOGIN: " + (Has("logowanie udane") ? "logowanie ręcznie udane" : "BRAK"));
            int keyNot = Count("nieodebrany przez grę");
            C(keyNot == 0, $"S17 KEYS: przycisków moda nieodebranych przez grę {keyNot}");
            C(Has("cichy zapis gry w scenie [17]: zdanie profilu sceny"), "S17 SILENT: " + (Has("cichy zapis gry w scenie [17]") ? Tail(seg.First(l => l.Contains("cichy zapis gry w scenie [17]")), "SAVE") : "BRAK"));
        }
        C(Has("numer niezgodny") && Has("numer zgodny"), $"S17 SCREENID: złych numerów {Count("numer niezgodny")}, zgodny {(Has("numer zgodny") ? "tak" : "BRAK")}, automat {(Has("automat ekranów rusza") ? "tak" : "nie")}, ekrany czytane {Count("Page Down: ")}");
        string typed = Location15Strings.F("id.typed", string.Empty)?.Split(':')[0] ?? "@@";
        string wrong = (Location15Strings.Get("id.wrong") ?? "@@").Substring(0, 20);
        int typedSaid = seg.Count(l => l.Contains(" SAY-TEST [screenid]") && l.Contains(typed + ":"));
        bool wrongSaid = seg.Any(l => l.Contains(" SAY-TEST [screenid]") && l.Contains(wrong));
        int dropped = seg.Count(l => l.Contains(" SAY-DROP ") && (l.Contains(typed + ":") || l.Contains(wrong)));
        C(typedSaid >= 4 && wrongSaid && dropped == 0, $"S17 ID-SPEECH: zdań „{typed}” {typedSaid}, „nie pasuje” {(wrongSaid ? "tak" : "BRAK")}, skasowanych {dropped}");
        int exitDoor = Array.FindIndex(seg, l => l.Contains("drzwi wejściowe otwierane (część Exit)"));
        int white = Array.FindIndex(seg, l => l.Contains(" BEAT l17.white:"));
        C(Has(" BEAT l17.wall:") && white > exitDoor && exitDoor >= 0, $"S17 DOORS: ściana {(Has(" BEAT l17.wall:") ? "tak" : "BRAK")}, białe światło {(white < 0 ? "BRAK" : white > exitDoor && exitDoor >= 0 ? "po otwarciu drzwi w części 6" : "PRZED otwarciem drzwi w części 6")}");
        foreach (var id in new[] { "l17.face1", "l17.face2" })
        {
            bool km = seg.Any(l => l.Contains(" BEAT " + id + ":") && l.Contains("kluczowa chwila"));
            bool heard = all.Any(l => l.Contains(" WEIGHT-HEARD " + id + ":"));
            C(km && heard, $"S17 KM {id}: {(km ? "kluczowa chwila" : "BRAK")}, {(heard ? "wybrzmiała" : "NIE wybrzmiała")}");
        }
        bool endSaid = Has(" BEAT l17.white_end:");
        bool endHeard = all.Any(l => l.Contains(" WEIGHT-HEARD l17.white_end:"));
        C(endSaid && endHeard, $"S17 END: biały ekran {(endSaid ? "powiedziany" : "BRAK")}, {(endHeard ? "wybrzmiał w całości" : "NIE wybrzmiał")}");

        if (full) C(all.Any(l => l.Contains("TEST-PATTERN cichy17: plików")), "S17 PATTERN: " + (all.Any(l => l.Contains("TEST-PATTERN cichy17")) ? Tail(all.First(l => l.Contains("TEST-PATTERN cichy17")), "TEST-PATTERN") : "BRAK"));
        int missing = Count(" MISSING-NAME ");
        ModLog.Line("TEST-INFO", $"S17 NAMES: rzeczy bez nazwy {missing}: {string.Join(" | ", seg.Where(l => l.Contains(" MISSING-NAME ")).Select(l => Tail(l, "MISSING-NAME")).Take(6))}");
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || l.Contains("NIE weszły") || l.Contains("NIE wszedł"));
        C(exc == 0, $"S17 EXC: wyjątków i łatek, które nie weszły: {exc}");
        _ = fromCore;
    }
}
#endif
