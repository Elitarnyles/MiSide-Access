#if FULL
using System.Globalization;
using System.Text.RegularExpressions;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location10;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location10Solver
{
    private static readonly PlanRunner R = new("scena 12");
    private static bool _built;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    private static float Now => Time.realtimeSinceStartup;
    private static void Log(string kind, string text) => ModLog.Line(kind, text);
    private static string L(string key) => Location10Strings.Get(key);
    private static string WayName => Strings.T("way.name");
    private static Location10Profile Profile => SceneProfiles.Current as Location10Profile;

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        R.Tick();
    }

    public static void DumpState() => R.DumpState(Game == null ? null : $"minigra {Game.Active}, czeka na kliknięcie {Game.WaitingClick}, zaznaczone {Game.Selected}, czynność {Game.Busy}");

    private static ArcadeListGame Game => Profile?.Game;

    private static bool DoorLocked(DoorDef d)
    {
        try { var c = Targets.DoorComp(d); return c == null || c.lockDoor; } catch { return true; }
    }

    private static string DoorTo(string roomKey) => "Drzwi do " + L("room." + roomKey + ".gen");

    private static void Build()
    {
        R.Clear();
        Log("TEST-STEP", $"scena 12: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}");
        R.Add(R.WaitFor("tryb chodzenia", () => GameplayGate.Mode == GameplayMode.Walk, 90f));
        R.Add(R.WaitWalk(40f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("salon"));
        R.Add(R.Do("F1", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(2f));
        R.AddCritical(R.Pass(DoorTo("sypialnia2"), wait: 15f));
        R.Add(R.WaitQuiet(8f));
        R.Add(R.TargetsReport("ciemna sypialnia"));
        R.AddCritical(R.Pass(DoorTo("salon2"), wait: 15f));
        R.Add(R.WaitQuiet(8f));
        R.Add(R.TargetsReport("ciemny salon"));
        R.AddCritical(R.Go(WayName, wait: 15f));
        R.AddCritical(R.WaitFor("drzwi w bok otwarte po rozmowie", () => !DoorLocked(Location10Profile.DSide), 150f));
        R.Add(R.WaitQuiet(20f));
        R.AddCritical(R.Pass(DoorTo("korytarz"), wait: 15f));
        R.Add(R.WaitQuiet(6f));
        R.Add(R.TargetsReport("korytarz"));
        R.AddCritical(R.Pass(DoorTo("automat"), wait: 15f));
        R.Add(R.WaitQuiet(8f));
        R.Add(R.TargetsReport("pokój z automatem"));
        R.Add(R.Go(L("oi.automat"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.automat")));
        R.AddCritical(R.WaitFor("minigra na ekranie", () => Game?.Active == true, 40f));
        R.AddCritical(MinigameStep());
        R.AddCritical(R.WaitFor("chodzenie po minigrze", () => GameplayGate.Mode == GameplayMode.Walk && Game?.Active != true, 40f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.TargetsReport("po minigrze"));
        R.AddCritical(R.Go(WayName, wait: 15f));
        R.AddCritical(R.WaitFor("rozmowa po zwrocie wzroku", () => Profile != null && Profile.O.Active(Location10Profile.LookNext), 20f));
        R.AddCritical(R.WaitFor("drzwi na schodki otwarte po rozmowie", () => !DoorLocked(Location10Profile.DUp), 180f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.Do("położenia po minigrze (diagnostyka)", Diag));
        R.Add(R.Sleep(2f));
        R.Add(R.TargetsReport("pokój z automatem przed zejściem"));
        R.AddCritical(R.Pass(WayName, wait: 15f));
        R.AddCritical(R.Pass(DoorTo("salon2"), wait: 15f));
        R.Add(R.WaitQuiet(8f));
        R.Add(R.TargetsReport("ciemny salon po minigrze"));
        R.AddCritical(R.Pass(DoorTo("sypialnia4"), wait: 15f));
        R.Add(R.WaitQuiet(8f));
        R.Add(R.TargetsReport("sypialnia"));
        R.Add(ExitStep());
        R.Add(R.WaitFor("następna scena", () => SceneKind.BuildIndex != SceneKind.TenthLocationIndex, 60f));
    }

    private static PlanRunner.Step ExitStep()
    {
        PlanRunner.Step pass = null;
        int tries = 0;
        return new PlanRunner.Step
        {
            Name = "drzwi wyjścia z sypialni (przez atak)",
            Timeout = 150f,
            Init = () => { pass = null; tries = 0; },
            Run = () =>
            {
                if (SceneKind.BuildIndex != SceneKind.TenthLocationIndex) return PlanRunner.St.Done;
                if (pass == null)
                {
                    if (GameplayGate.Mode != GameplayMode.Walk || Keys.SyntheticPending > 0) return PlanRunner.St.Running;
                    if (++tries > 4) return PlanRunner.St.Failed;
                    pass = R.Pass("key:door:" + Location10Profile.D5.PathSuffix, soft: true, wait: 10f);
                    pass.Init();
                    return PlanRunner.St.Running;
                }
                var r = pass.Run();
                if (r == PlanRunner.St.Running) return r;
                pass = null;
                return SceneKind.BuildIndex != SceneKind.TenthLocationIndex ? PlanRunner.St.Done : PlanRunner.St.Running;
            },
        };
    }

    private sealed class Proto
    {
        public int Arrival;
        public bool Red;
        public string Info;
        public bool Scanned, TapeDone;
        public readonly Dictionary<string, string> Results = new(StringComparer.Ordinal);
        public bool Decided, BoxWanted;
    }

    private static Proto _proto;
    private static int _decisions, _wrong, _tutorialClicks, _hintUses;
    private static string _want;
    private static int _presses;
    private static float _waitUntil;

    private static readonly (string Key, string Expect)[] Checks =
    {
        ("emo1", "r.love"), ("emo2", "r.sad"), ("emo3", "r.shy"), ("act1", "r.handsup"), ("act2", "r.rotate"), ("act3", "r.sit"),
    };

    private static PlanRunner.Step MinigameStep()
    {
        return new PlanRunner.Step
        {
            Name = "minigra: lista moda, decyzje tylko ze zdań moda",
            Timeout = 900f,
            Init = () => { _proto = null; _want = null; _decisions = _wrong = _tutorialClicks = _hintUses = 0; _waitUntil = 0f; },
            Run = MinigameRun,
        };
    }

    private static PlanRunner.St MinigameRun()
    {
        var g = Game;
        var p = Profile;
        if (g == null || p == null) return PlanRunner.St.Running;
        if (!g.Active)
        {
            if (p.AfterGame)
            {
                Log("TEST-MM", $"minigra skończona: decyzji {_decisions}, błędnych według wyroczni {_wrong}, przewinięć tekstu Enterem {_tutorialClicks}, elementów z samouczka {_hintUses}");
                return PlanRunner.St.Done;
            }
            return PlanRunner.St.Running;
        }
        var m = g.Main;
        if (m == null || Keys.SyntheticPending > 0 || g.Busy || Now < _waitUntil) return PlanRunner.St.Running;
        if (FullPlayAutopilot.Variant("skrot"))
        {
            int lamps = 0;
            try { lamps = m.indexLampProgress; } catch { }
            if (lamps < 4)
            {
                if (!_bypassed) Log("TEST-BYPASS", "minigra zakończona metodą gry (lampki postępu), wariant „skrot”");
                _bypassed = true;
                try { m.PregressMove(true); } catch (Exception ex) { ModLog.Call("PregressMove (TEST-BYPASS)", ex); }
            }
            _waitUntil = Now + 0.8f;
            return PlanRunner.St.Running;
        }
        bool tutorial = false;
        try { tutorial = m.tutorial; } catch { }

        if (_want != null)
        {
            if (g.Selected == _want)
            {
                R.Press(Keys.Use, "Enter: " + _want);
                _want = null;
                _waitUntil = Now + 0.6f;
                return PlanRunner.St.Running;
            }
            if (!g.Elements().Any(e => e.Key == _want) || ++_presses > 30) { Log("TEST-MM", $"element {_want} zniknął z listy przed Enterem"); _want = null; return PlanRunner.St.Running; }
            R.Press(Keys.ItemNext, "Page Down");
            return PlanRunner.St.Running;
        }

        if (g.WaitingClick)
        {
            if (!g.TutorialTextSaid && Now - _clickWaitFrom < 6f) return PlanRunner.St.Running;
            _clickWaitFrom = Now;
            _tutorialClicks++;
            R.Press(Keys.Use, "Enter: dalej w tekście");
            _waitUntil = Now + 1.5f;
            return PlanRunner.St.Running;
        }

        if (tutorial)
        {
            var hinted = ArcadeListGame.Hinted.FirstOrDefault(k => g.Elements().Any(e => e.Key == k));
            if (hinted == null) return PlanRunner.St.Running;
            _hintUses++;
            Want(hinted);
            return PlanRunner.St.Running;
        }

        if (_proto == null || _proto.Arrival != ArcadeListGame.Arrivals)
        {
            if (ArcadeListGame.Arrivals == 0) return PlanRunner.St.Running;
            if (_proto != null && !_proto.Decided) Log("TEST-MM", "prototyp odjechał przed decyzją");
            _proto = new Proto { Arrival = ArcadeListGame.Arrivals, Red = ArcadeListGame.LastArriveRed };
            _scanAt = float.NegativeInfinity;
            Log("TEST-MM", $"prototyp nr {_proto.Arrival}{(_proto.Red ? " (mod: czerwone oczy)" : string.Empty)}");
        }
        var els = g.Elements();
        bool Has(string k) => els.Any(e => e.Key == k);
        if (_proto.Decided)
        {
            if (_proto.BoxWanted && Has("box")) { _proto.BoxWanted = false; Want("box"); }
            return PlanRunner.St.Running;
        }
        if (!_proto.Scanned)
        {
            if (!Has("scanner") || ArcadeListGame.Stands < _proto.Arrival) return PlanRunner.St.Running;
            _proto.Scanned = true;
            _scanAt = Now;
            Want("scanner");
            return PlanRunner.St.Running;
        }
        if (_proto.Info == null)
        {
            if (ArcadeListGame.LastInfoAt > _scanAt && Parse(ArcadeListGame.LastInfo, out _)) _proto.Info = ArcadeListGame.LastInfo;
            else if (Now - _scanAt > 25f) { _proto.Info = string.Empty; Log("TEST-MM", "napis z wynikami skanu nie padł w 25 s"); }
            return PlanRunner.St.Running;
        }
        if (!_proto.TapeDone)
        {
            if (!Has("tape")) { if (Now - _scanAt < 20f) return PlanRunner.St.Running; _proto.TapeDone = true; Log("TEST-MM", "folii nie ma na liście"); return PlanRunner.St.Running; }
            _proto.TapeDone = true;
            _pendingCheck = "tape";
            Want("tape");
            return PlanRunner.St.Running;
        }
        if (_pendingCheck != null)
        {
            _proto.Results[_pendingCheck] = ArcadeListGame.LastResult;
            Log("TEST-MM", $"wynik {_pendingCheck}: {ArcadeListGame.LastResult}");
            _pendingCheck = null;
            _waitUntil = Now + 0.3f;
            return PlanRunner.St.Running;
        }
        foreach (var (key, _) in Checks)
        {
            if (_proto.Results.ContainsKey(key)) continue;
            if (!Has(key)) return PlanRunner.St.Running;
            _pendingCheck = key;
            Want(key);
            _waitUntil = Now + (key.StartsWith("act", StringComparison.Ordinal) ? 4.5f : 1.8f);
            return PlanRunner.St.Running;
        }
        var why = new List<string>();
        if (_proto.Red) why.Add("czerwone oczy");
        if (Parse(_proto.Info, out var nums) && (nums.V1 != nums.V2 || nums.B1 != nums.B2)) why.Add($"monitor: wersja {nums.V1}/{nums.V2}, kości {nums.B1}/{nums.B2}");
        if (_proto.Results.TryGetValue("tape", out var tr) && tr == L("r.tape_diff")) why.Add("folia");
        foreach (var (key, expect) in Checks)
            if (_proto.Results.TryGetValue(key, out var res) && res != L(expect)) why.Add($"{key}: {res}");
        bool reject = why.Count > 0;
        string lever = reject ? "lever_down" : "lever_up";
        if (!Has(lever)) return PlanRunner.St.Running;
        int bad = -1;
        try { bad = m.TestBadIndex(); } catch { }
        bool right = bad < 0 || (bad != 0) == reject;
        _decisions++;
        if (!right) _wrong++;
        Log("TEST-ORACLE", $"prototyp nr {_proto.Arrival}: decyzja {(reject ? "odrzucenie" : "przyjęcie")} ({(why.Count > 0 ? string.Join("; ", why) : "wszystko zgodne")}); wyrocznia gry: wada {bad}; {(right ? "ok" : "BŁĄD")}");
        _proto.Decided = true;
        _proto.BoxWanted = !reject;
        Want(lever);
        return PlanRunner.St.Running;
    }

    private static string _pendingCheck;
    private static bool _bypassed;

    private static void Diag()
    {
        var p = Profile;
        if (p == null) return;
        var feet = WorldRefs.FeetOrZero;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(FormattableString.Invariant($"stopy {feet.x:F2};{feet.y:F2};{feet.z:F2}; pokój moda {Targets.PlayerRoom}"));
        foreach (var path in new[] { "World/Room GameAutomate", "World/Room GameAutomate/Room", "World/Room GameAutomate/Room/GameAutomate", "World/Room GameAutomate/Room/GameAutomate/AnimationPlayer", "World/Room GameAutomate/Room/SchoolBoard", "World/Room GameAutomate/Quest", "World/Room GameAutomate/DoorCage Corridor", "World/Room GameAutomate/Corridor", Location10Profile.MitaPath, Location10Profile.LookCube })
        {
            var go = p.O.Go(path);
            if (go == null) { sb.AppendLine($"  {path}: brak"); continue; }
            var t = go.transform;
            sb.AppendLine(FormattableString.Invariant($"  {path}: {t.position.x:F2};{t.position.y:F2};{t.position.z:F2} kurs {t.eulerAngles.y:F0} aktywny {go.activeInHierarchy}"));
        }
        try
        {
            foreach (var c in Physics.OverlapSphere(feet + Vector3.up, 9f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c == null || !c.enabled) continue;
                var b = c.bounds;
                sb.AppendLine(FormattableString.Invariant($"  zderzacz {UI.UiText.PathOf(c.gameObject)}: środek {b.center.x:F2};{b.center.y:F2};{b.center.z:F2} rozmiar {b.size.x:F2};{b.size.y:F2};{b.size.z:F2}"));
            }
        }
        catch (Exception ex) { sb.AppendLine("  zderzacze: " + ex.Message); }
        ModLog.Block("TEST-DIAG", sb.ToString());
    }
    private static float _scanAt;
    private static float _sinceSpeech;
    private static float _clickWaitFrom;

    private static void Want(string key)
    {
        _want = key;
        _presses = 0;
        _sinceSpeech = Now;
    }

    private static readonly Regex VerRx = new(@"Wersja:\s*V?\s*([\d]+(?:,\d+)?)", RegexOptions.Compiled);
    private static readonly Regex BoneRx = new(@"kości:\s*(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static bool Parse(string info, out (string V1, string V2, string B1, string B2) n)
    {
        n = default;
        if (string.IsNullOrEmpty(info)) return false;
        var v = VerRx.Matches(info);
        var b = BoneRx.Matches(info);
        if (v.Count < 2 || b.Count < 2) return false;
        n = (v[0].Groups[1].Value, v[1].Groups[1].Value, b[0].Groups[1].Value, b[1].Groups[1].Value);
        return true;
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        var seg = Location7Solver.LocSegment(all, SceneKind.TenthLocationIndex);
        C(seg.Length > 0, $"S12 ENTRY [12]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        C(seg.Any(l => l.Contains(" BEAT ") && l.Contains("l10.nosave:")), "S12 NOSAVE: zdanie o braku zapisu");
        var passes = seg.Where(l => l.Contains("TEST-STEP") && l.Contains("przejście przez ")).ToList();
        int okPass = passes.Count(l => l.EndsWith(": arrived", StringComparison.Ordinal) || l.Contains(": stopped:tryb"));
        C(okPass >= 7, $"S12 DOORS: przejść udanych {okPass} z {passes.Count} (oczekiwane co najmniej 7)");
        C(seg.All(l => !l.Contains("TEST-BYPASS") || l.Contains("minigra zakończona metodą gry")), "S12 NO-BYPASS: bez obejść testu (poza wariantem „skrot” dla minigry)");
        if (seg.Any(l => l.Contains("TEST-BYPASS") && l.Contains("minigra zakończona metodą gry")))
        {
            ModLog.Line("TEST-INFO", "S12 MINIGAME: wariant „skrot”, minigra zakończona metodą gry (bez warunków minigry)");
            goto afterGame;
        }
        var mm = seg.FirstOrDefault(l => l.Contains(" TEST-MM ") && l.Contains("minigra skończona"));
        C(mm != null, $"S12 MINIGAME: {(mm != null ? Tail(mm, "TEST-MM") : "minigra nie skończyła się")}");
        var oracle = seg.Where(l => l.Contains(" TEST-ORACLE ")).ToList();
        int wrong = oracle.Count(l => l.EndsWith("BŁĄD", StringComparison.Ordinal));
        C(oracle.Count >= 3 && wrong == 0, $"S12 DECISIONS: decyzji {oracle.Count}, błędnych {wrong}");
        int clicks = seg.Count(l => l.Contains(" MM-BRIDGE ") && l.Contains("kliknięcie od moda przyjęte"));
        C(clicks >= 8, $"S12 SCROLL: przewinięć tekstu Enterem przyjętych przez grę {clicks} (oczekiwane 8)");
    afterGame:
        var look = seg.FirstOrDefault(l => l.Contains("TEST-STEP") && l.Contains("czekanie: rozmowa po zwrocie wzroku"));
        int lookFail = seg.Count(l => l.Contains("TEST-STEP-FAIL") && l.Contains("rozmowa po zwrocie wzroku"));
        C(look != null && lookFail == 0, $"S12 LOOK: zdarzenie wzroku po „Dalszej drodze” {(lookFail == 0 && look != null ? "padło" : "NIE padło")}");
        C(seg.Count(l => l.Contains(" ITEM-UNNAMED ")) == 0, $"S12 NAMES: rzeczy przy sobie bez nazwy {seg.Count(l => l.Contains(" ITEM-UNNAMED "))}");
        C(seg.Any(l => l.Contains(" BEAT ") && l.Contains("l10.attack:")), "S12 ATTACK: opis ataku");
        bool upFlash = false;
        for (int i = 1; i < seg.Length - 1 && !upFlash; i++)
        {
            if (!seg[i].Contains(" ROOM ") || !seg[i].Contains("-> sypialnia4")) continue;
            int next = Array.FindIndex(seg, i + 1, l => l.Contains(" ROOM "));
            if (next > 0 && (seg[next].Contains("-> automat") || seg[next].Contains("-> korytarz"))) upFlash = true;
        }
        C(!upFlash, $"S12 ROOM UP: pokój w drodze na piętro {(upFlash ? "mignął sypialnią na dole" : "bez sypialni na dole")}");
        int bed = Array.FindIndex(seg, l => l.Contains(" BEAT ") && l.Contains("l10.bedroom4:"));
        int atk = Array.FindIndex(seg, l => l.Contains(" BEAT ") && l.Contains("l10.attack:"));
        int d4 = Array.FindLastIndex(seg, atk >= 0 ? atk : seg.Length - 1, l => l.Contains(" ROOM ") && l.Contains("-> salon2"));
        C(bed >= 0 && (atk < 0 || bed < atk) && bed > d4, $"S12 BEDROOM: opis sypialni {(bed >= 0 ? $"w wierszu {bed}" : "BRAK")}, ostatnie wejście do ciemnego salonu przed nią {(d4 >= 0 ? $"w wierszu {d4}" : "-")}, atak {(atk >= 0 ? $"w wierszu {atk}" : "-")}");
        C(!seg.Any(l => l.Contains("SAY") && l.Contains("Nic się nie zmieniło") && l.Contains("[walk")), "S12 REACTION: bez fałszywego „Nic się nie zmieniło”");
    }

    private static string Tail(string l, string after)
    {
        int i = l.IndexOf(after, StringComparison.Ordinal);
        return i < 0 ? l : l.Substring(i);
    }
}
#endif
