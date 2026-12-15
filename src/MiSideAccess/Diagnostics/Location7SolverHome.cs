#if FULL
using System.Text.RegularExpressions;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location7;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static partial class Location7Solver
{
    private static string L(string key) => Location7Strings.Get(key);

    private static Location7_RingWork Ring => Profile?.RingWork;

    private static string CapName => Profile?.CapDef?.Name ?? L("t.cap");

    private static bool Listed(string name) => Targets.All.Any(t => PlanRunner.Match(t, name));

    private static void BuildFromSave()
    {
        R.Clear();
        Log("TEST-STEP", $"scena 9 (z zapisu w środku sceny, etap {SceneKind.EntryLevel}): część druga");
        if (House19) { BuildHouse19(); return; }
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.WaitFor("tryb chodzenia", () => GameplayGate.Mode == GameplayMode.Walk, 60f, soft: true));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("sypialnia po wejściu z zapisu"));
        R.Add(R.Do("F1 na starcie", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(2f));
        R.Add(R.Do("sam Shift: start", FullProbes.ShiftBegin));
        R.Add(R.Sleep(1.5f));
        R.Add(R.Do("sam Shift: koniec", FullProbes.ShiftEnd));
        R.Add(R.KeysTest("klawisze moda na starcie", new List<(string, KeyCode, KeyCode[], float)>
        {
            ("Page Down", Keys.ItemNext, Array.Empty<KeyCode>(), 0.3f),
            ("Shift z Page Down", Keys.ItemNext, new[] { KeyCode.LeftShift }, 0.3f),
            ("End", Keys.ItemDescribe, Array.Empty<KeyCode>(), 0.3f),
            ("B", Keys.Where, Array.Empty<KeyCode>(), 0.3f),
            ("F3", Keys.Info3, Array.Empty<KeyCode>(), 0.7f),
            ("Caps Lock", KeyCode.CapsLock, Array.Empty<KeyCode>(), 0.2f),
            ("lewy Ctrl", KeyCode.LeftControl, Array.Empty<KeyCode>(), 0.2f),
        }));
        BuildWaitAndLeave();
    }

    private static void BuildHome(bool fromSave)
    {
        bool extras = FullPlayAutopilot.Variant("dodatki");
        bool away = FullPlayAutopilot.Variant("odejscie");
        bool greet = FullPlayAutopilot.Variant("powitanie");
        bool greetUse = FullPlayAutopilot.Variant("powitanieG");
        Log("TEST-STEP", $"scena 9, część 2: dodatki {extras}, odejście {away}, powitanie {greet}");

        R.Add(R.WaitQuiet(20f));
        R.Add(R.TargetsReport("pokój za drzwiami z hali"));
        if (extras) R.Add(ArcadeStep());
        R.AddCritical(ApproachStep("do postaci przy toaletce", () => SceneBeats.HasFired("l7.ring_show") || (Profile != null && !Profile.NearZoneLive && Profile.QZoneUsed(2, "Trigger NearMita")), 120f));
        R.Add(R.WaitFor("znak zapytania nad postacią (zdanie moda)", () => Speech.RawEndOf(L("b.question_icon")) != null || (Profile?.QActive(2, "Dialogues/Quests") ?? false), 90f, soft: true));
        R.Add(R.WaitQuiet(20f));
        if (extras)
        {
            R.Add(TalkOpen());
            R.Add(R.Choose("temat bez strzałki", () => Pick(arrow: false, exit: false)));
            R.Add(R.WaitQuiet(90f));
            R.Add(R.WaitChoiceOpen("ponownie po temacie", 40f));
            R.Add(R.Choose("Nieważne.", () => Pick(arrow: false, exit: true)));
            R.Add(R.WaitWalk(10f));
        }
        R.Add(TalkOpen());
        R.AddCritical(R.Choose("temat ze strzałką", () => Pick(arrow: true, exit: false)));
        R.AddCritical(R.WaitFor("przejście do sypialni na liście", () => Listed(L("t.door_bedroom")), 180f));
        R.Add(R.WaitWalk(20f));
        R.Add(R.Sleep(2.5f));
        R.AddCritical(Retry("przejście do sypialni", () => R.Pass(L("t.door_bedroom"), soft: true, wait: 20f), () => Profile?.QActive(3) ?? false, 3));
        R.AddCritical(R.WaitFor("rozmowa w sypialni", () => Profile?.QActive(3) ?? false, 30f));
        R.Add(TurnTo(L("t.mita")));
        R.AddCritical(GestureStep("ręka", () => Profile?.Home?.HandSaid, () => SceneBeats.HasFired("l7.hand_hold"), 420f));
        if (away)
        {
            R.Add(R.WaitFor("koniec podania ręki", () => GameplayGate.Mode == GameplayMode.Walk, 40f, soft: true));
            R.Add(AwayStep());
            R.AddCritical(GestureStep("rzecz z palca", () => L("b.reach_ring"), () => SceneBeats.HasFired("l7.ring_given"), 240f));
        }
        else
        {
            R.AddCritical(R.WaitFor("oddanie rzeczy bez ruchu (gest i postać tuż obok)", () => SceneBeats.HasFired("l7.ring_given"), 240f));
        }
        R.AddCritical(R.WaitFor("praca nad rzeczą (ekran z kołem)", () => Profile?.RingFill.HasValue ?? false, 120f));
        R.Add(R.WaitQuiet(30f));
        if (greetUse)
        {
            R.Add(GreetUseStep());
            R.Add(R.WaitQuiet(15f));
            R.Add(R.TargetsReport("po powitaniu"));
            R.Add(R.Do("koniec wariantu powitanieG", () => FullPlayAutopilot.Done("powitanieG: Enter na drugiej postaci w czasie czekania")));
            return;
        }
        if (greet) R.Add(GreetStep());
        BuildWaitAndLeave();
    }

    private static void BuildWaitAndLeave()
    {
        bool extras = FullPlayAutopilot.Variant("dodatki");
        if (extras)
        {
            R.Add(GoRoom("dsalon"));
            R.Add(DanceStep());
            R.Add(GoRoom("dkuch"));
            R.Add(HammerStep());
            R.Add(GoRoom("dsyp"));
        }
        R.AddCritical(WaitRingStep());
        R.Add(GoRoom("dsyp"));
        R.Add(R.WaitQuiet(20f));
        R.AddCritical(TakeRingStep());
        R.AddCritical(R.WaitFor("drzwi do salonu na liście rzeczy", () => Targets.All.Any(t => t.Kind == TargetKind.Interactive && t.Name == L("oi.door_exit")), 150f));
        R.Add(R.WaitQuiet(12f));
        R.AddCritical(R.Use(L("oi.door_exit"), wait: 20f));
        R.AddCritical(R.WaitFor("następna scena", () => SceneKind.BuildIndex == SceneKind.EighthLocationIndex, 60f));
    }

    private static PlanRunner.Step Retry(string name, Func<PlanRunner.Step> make, Func<bool> done, int tries)
    {
        PlanRunner.Step cur = null;
        int n = 0;
        float waitUntil = 0f;
        return new PlanRunner.Step
        {
            Name = name + " (z powtórką)",
            Timeout = tries * 60f,
            Init = () => { n = 0; cur = null; waitUntil = 0f; },
            Run = () =>
            {
                if (done()) return PlanRunner.St.Done;
                if (PlanRunner.Now < waitUntil) return PlanRunner.St.Running;
                if (cur == null)
                {
                    if (n >= tries) return PlanRunner.St.Failed;
                    n++;
                    cur = make(); cur.Init();
                    if (n > 1) Log("TEST-STEP", $"{name}: próba {n}");
                }
                var r = cur.Run();
                if (r == PlanRunner.St.Running) return r;
                cur = null;
                waitUntil = PlanRunner.Now + 3f;
                return done() ? PlanRunner.St.Done : PlanRunner.St.Running;
            },
        };
    }

    private static int Pick(bool arrow, bool exit)
    {
        var a = ChoiceReader.Arrows;
        var e = ChoiceReader.Exits;
        for (int i = 0; i < ChoiceReader.Count; i++)
        {
            if (exit) { if (e[i]) return i; continue; }
            if (arrow ? a[i] : (!a[i] && !e[i])) return i;
        }
        return -1;
    }

    private static PlanRunner.Step TalkOpen()
    {
        PlanRunner.Step use = null, wait = null;
        int stage = 0;
        return new PlanRunner.Step
        {
            Name = "rozmowa: Enter na postaci",
            Timeout = 90f,
            Init = () => { stage = 0; use = R.Use(L("t.mita"), wait: 20f); wait = R.WaitChoiceOpen("rozmowa z postacią", 40f); use.Init(); },
            Run = () =>
            {
                if (ChoiceReader.Open && ChoiceReader.Count > 0 && stage == 0) { stage = 1; wait.Init(); }
                if (stage == 0)
                {
                    var r = use.Run();
                    if (r == PlanRunner.St.Failed) return r;
                    if (r == PlanRunner.St.Done) { stage = 1; wait.Init(); }
                    return PlanRunner.St.Running;
                }
                return wait.Run();
            },
        };
    }

    private static PlanRunner.Step ApproachStep(string name, Func<bool> done, float timeout)
    {
        int tries = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = "podejście: " + name,
            Timeout = timeout,
            Init = () => { tries = 0; at = -10f; },
            Run = () =>
            {
                if (done()) { Log("TEST-JUDGE", $"{name}: gra uznała podejście po {tries} marszach"); return PlanRunner.St.Done; }
                if (Locomotion.Active || GameplayGate.Mode != GameplayMode.Walk || PlanRunner.Now - at < 6f) return PlanRunner.St.Running;
                if (tries >= 5) return PlanRunner.St.Failed;
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => x.Name == L("t.mita"));
                if (t == null) return PlanRunner.St.Running;
                WalkNav.Select(t);
                R.Press(Keys.ItemRead, "marsz do postaci: " + name, KeyCode.LeftShift);
                tries++;
                at = PlanRunner.Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step TurnTo(string who)
    {
        int stage = 0;
        PlanRunner.Step sel = null;
        return new PlanRunner.Step
        {
            Name = "zwrot do: " + who,
            Timeout = 20f,
            Soft = true,
            Init = () => { stage = 0; sel = R.Select(who, wait: 8f, soft: true); sel.Init(); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = sel.Run();
                    if (r == PlanRunner.St.Running) return r;
                    if (r == PlanRunner.St.Failed) return r;
                    if (GameplayGate.Mode != GameplayMode.Walk && !GameplayGate.LookOnly) return PlanRunner.St.Running;
                    R.Press(Keys.ItemDescribe, "zwrot do " + who, KeyCode.LeftShift);
                    stage = 1;
                    return PlanRunner.St.Running;
                }
                return PlanRunner.St.Done;
            },
        };
    }

    private static PlanRunner.Step GestureStep(string name, Func<string> sentenceNow, Func<bool> done, float timeout)
    {
        int stage = 0, tries = 0;
        float at = 0f;
        double heardSince = 0;
        return new PlanRunner.Step
        {
            Name = "gest: " + name,
            Timeout = timeout,
            Init = () => { stage = 0; tries = 0; heardSince = Speech.Clock - 60; },
            Run = () =>
            {
                if (done()) { Log("TEST-JUDGE", $"gest {name}: gra uznała podejście (marszów {tries})"); return PlanRunner.St.Done; }
                if (stage == 0)
                {
                    string sentence = sentenceNow();
                    var end = Speech.RawEndOf(sentence, heardSince);
                    if (end == null) return PlanRunner.St.Running;
                    if (Speech.Clock < end.Value + 0.45) return PlanRunner.St.Running;
                    Log("TEST-SIM", $"gest usłyszany: {sentence}");
                    stage = 1; at = -10f;
                }
                if (Locomotion.Active || GameplayGate.Mode != GameplayMode.Walk || PlanRunner.Now - at < 5f) return PlanRunner.St.Running;
                if (tries >= 4) return PlanRunner.St.Failed;
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => x.Name == L("t.mita"));
                if (t == null) return PlanRunner.St.Running;
                WalkNav.Select(t);
                R.Press(Keys.ItemRead, "marsz do postaci po geście: " + name, KeyCode.LeftShift);
                tries++;
                at = PlanRunner.Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step AwayStep()
    {
        PlanRunner.Step go = null;
        return new PlanRunner.Step
        {
            Name = "odejście od postaci (wariant)",
            Timeout = 60f,
            Soft = true,
            Init = () =>
            {
                Targets.RefreshNow();
                var feet = WorldRefs.FeetOrZero;
                var far = Targets.InGroup(TargetGroup.Furniture).Where(t => t.FlatDistance(feet) > 1.8f && t.FlatDistance(feet) < 4.5f)
                    .OrderBy(t => t.FlatDistance(feet)).FirstOrDefault();
                go = far == null ? null : R.Go(far.Name, soft: true);
                go?.Init();
                Log("TEST-STEP", $"odejście: {(far == null ? "brak mebla 2–4,5 m" : far.Name + $" {far.FlatDistance(feet):F1} m")}");
            },
            Run = () =>
            {
                if (go == null) return PlanRunner.St.Done;
                var r = go.Run();
                if (r != PlanRunner.St.Running) Log("TEST-JUDGE", $"odejście: gracz {Fmt(WorldRefs.FeetOrZero)}, od postaci {Dist(Profile?.MitaBody()):F2} m");
                return r == PlanRunner.St.Running ? r : PlanRunner.St.Done;
            },
        };
    }

    private static float Dist(GameObject go)
    {
        if (go == null) return -1f;
        try { var p = go.transform.position; var f = WorldRefs.FeetOrZero; return new Vector2(p.x - f.x, p.z - f.z).magnitude; } catch { return -1f; }
    }

    private static PlanRunner.Step GreetUseStep()
    {
        int stage = 0;
        float at = 0f;
        PlanRunner.Step use = null;
        return new PlanRunner.Step
        {
            Name = "powitanie: Enter na drugiej postaci (wariant powitanieG)",
            Timeout = 60f,
            Soft = true,
            Init = () => { stage = 0; use = R.Use(CapName, wait: 15f); use.Init(); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = use.Run();
                    if (r == PlanRunner.St.Running) return r;
                    stage = 1; at = PlanRunner.Now;
                    return PlanRunner.St.Running;
                }
                bool greeted = false;
                try { var rw = Ring; greeted = rw != null && !rw.capWait; } catch { }
                if (greeted || PlanRunner.Now - at > 15f)
                {
                    Log("TEST-LOOK", $"powitanieG: {(greeted ? "gra uznała spojrzenie (capWait = 0)" : "BEZ powitania po Enterze")} po {PlanRunner.Now - at:F1} s; gracz {Fmt(WorldRefs.FeetOrZero)}, od postaci {Dist(Profile?.CapBody()):F2} m");
                    return PlanRunner.St.Done;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step GreetStep()
    {
        int stage = 0;
        float at = 0f;
        PlanRunner.Step go = null, turn = null;
        return new PlanRunner.Step
        {
            Name = "powitanie: zwrot do drugiej postaci (wariant)",
            Timeout = 90f,
            Soft = true,
            Init = () => { stage = 0; go = R.Go(CapName, soft: true, wait: 15f); go.Init(); },
            Run = () =>
            {
                if (stage == 0)
                {
                    var r = go.Run();
                    if (r == PlanRunner.St.Running) return r;
                    turn = TurnTo(CapName); turn.Init(); stage = 1;
                    return PlanRunner.St.Running;
                }
                if (stage == 1)
                {
                    var r = turn.Run();
                    if (r == PlanRunner.St.Running) return r;
                    stage = 2; at = PlanRunner.Now;
                    return PlanRunner.St.Running;
                }
                bool greeted = false;
                try { var rw = Ring; greeted = rw != null && !rw.capWait; } catch { }
                if (greeted || PlanRunner.Now - at > 3f)
                {
                    Log("TEST-LOOK", $"powitanie: {(greeted ? "gra uznała spojrzenie (capWait = 0)" : "BEZ powitania po zwrocie")}, akcja moda: {R.Action}; gracz {Fmt(WorldRefs.FeetOrZero)}, od postaci {Dist(Profile?.CapBody()):F2} m, rotY {Look.Pitch:F0}");
                    return PlanRunner.St.Done;
                }
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step WaitRingStep()
    {
        float at = 0f, startAt = 0f, gameT0 = 0f;
        int asks = 0;
        return new PlanRunner.Step
        {
            Name = "czekanie na koniec pracy (End na postaci co minutę)",
            Timeout = 14f * 60f,
            Init = () => { at = PlanRunner.Now; startAt = at; asks = 0; gameT0 = Time.time; Log("TEST-JUDGE", $"kółko na starcie czekania: {Profile?.RingFill?.ToString("F2") ?? "-"}"); },
            Run = () =>
            {
                bool ready = Profile?.RingReady ?? false;
                bool q5 = Profile?.QActive(5) ?? false;
                if (q5 || Listed(L("oi.ring")))
                {
                    Log("TEST-JUDGE", $"koniec pracy: gotowość {ready}, zadanie 5 {q5}, czasu gry {Time.time - gameT0:F0} s, pytań End {asks}");
                    return PlanRunner.St.Done;
                }
                if (PlanRunner.Now - at < 60f || GameplayGate.Mode != GameplayMode.Walk || Locomotion.Active) return PlanRunner.St.Running;
                at = PlanRunner.Now;
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => x.Name == L("t.mita"));
                if (t == null) { Log("TEST-STEP", "End co minutę: postaci nie ma na liście"); return PlanRunner.St.Running; }
                WalkNav.Select(t);
                R.Press(Keys.ItemDescribe, "End na postaci (stan kółka)");
                asks++;
                Log("TEST-JUDGE", $"kółko {Profile?.RingFill?.ToString("F2") ?? "-"}, czasu gry {Time.time - gameT0:F0} s");
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step TakeRingStep()
    {
        PlanRunner.Step use = null;
        int tries = 0;
        return new PlanRunner.Step
        {
            Name = "odbiór rzeczy (Enter)",
            Timeout = 120f,
            Init = () => { tries = 0; use = R.Use(L("oi.ring"), wait: 30f); use.Init(); },
            Run = () =>
            {
                if (SceneBeats.HasFired("l7.ring_take") || (!Listed(L("oi.ring")) && Listed(L("oi.door_exit"))))
                    return PlanRunner.St.Done;
                var r = use.Run();
                if (r == PlanRunner.St.Running) return r;
                if (SceneBeats.HasFired("l7.ring_take")) return PlanRunner.St.Done;
                if (++tries > 3) return PlanRunner.St.Failed;
                use = R.Use(L("oi.ring"), wait: 30f); use.Init();
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step GoRoom(string room)
    {
        PlanRunner.Step cur = null;
        int passes = 0;
        return new PlanRunner.Step
        {
            Name = "do pokoju: " + room,
            Timeout = 120f,
            Soft = true,
            Init = () => { cur = null; passes = 0; },
            Run = () =>
            {
                if (cur != null)
                {
                    var r = cur.Run();
                    if (r == PlanRunner.St.Running) return r;
                    cur = null;
                    if (r == PlanRunner.St.Failed) { Log("TEST-STEP", $"do pokoju {room}: przejście nieudane (drzwi zamknięte?)"); return PlanRunner.St.Done; }
                }
                string here = Targets.PlayerRoom;
                if (here == room) return PlanRunner.St.Done;
                if (++passes > 4 || here == null) return PlanRunner.St.Done;
                string[] order = { "dkuch", "dsalon", "dsyp", "dlaz" };
                int a = Array.IndexOf(order, here), b = Array.IndexOf(order, room);
                if (a < 0 || b < 0) return PlanRunner.St.Done;
                string next = order[a + Math.Sign(b - a)];
                cur = R.Pass("Drzwi do " + L("room." + next + ".gen"), soft: true, wait: 10f);
                cur.Init();
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step ArcadeStep() => R.ArcadeStep(L("oi.arcade"), () => Location7Strings.Get("rc.enter"));

    private static PlanRunner.Step HintKey(string key, string what, float timeout)
    {
        int stage = 0;
        float at = 0f, seen = -1f;
        return new PlanRunner.Step
        {
            Name = $"prośba gry o {key}: {what}",
            Timeout = timeout,
            Soft = true,
            Init = () => { stage = 0; seen = -1f; },
            Run = () =>
            {
                var h = KeyHintWatcher.VisibleComponent(key);
                if (stage == 0)
                {
                    if (h == null) { seen = -1f; return PlanRunner.St.Running; }
                    if (seen < 0f) seen = PlanRunner.Now;
                    string said = KeyHintWatcher.LastHint;
                    if (said != null && said.IndexOf(what, StringComparison.OrdinalIgnoreCase) < 0) said = null;
                    double? end = said == null ? null : Speech.RawEndOf(said);
                    if (end == null && PlanRunner.Now - seen < 6f) return PlanRunner.St.Running;
                    if (end == null) { Log("KEYHINT-SILENT", $"prośba gry o {key} widoczna od 6 s bez zdania moda"); end = Speech.Clock - 1.0; }
                    if (Speech.Clock < end.Value + 0.45) return PlanRunner.St.Running;
                    try { h.KeyDown(); Log("TEST-SIM", $"{key} gry (Interface_KeyHint_Key.KeyDown) 0,45 s po zdaniu moda: {said}"); R.Act("TEST-SIM " + key + ": " + what); }
                    catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown", ex); return PlanRunner.St.Failed; }
                    stage = 1; at = PlanRunner.Now;
                    return PlanRunner.St.Running;
                }
                return PlanRunner.Now - at < 1.0f ? PlanRunner.St.Running : PlanRunner.St.Done;
            },
        };
    }

    private static PlanRunner.Step DanceStep() => OptionalSequence("mata do tańca", L("oi.dance"), new Func<PlanRunner.Step>[]
    {
        () => HintKey("E", "Wybierz", 90f),
        () => R.WaitFor("utwór się skończył (prośba o decyzję)", () => KeyHintWatcher.VisibleComponent("Q") != null, 240f, soft: true),
        () => HintKey("Q", "Starczy", 30f),
        () => R.WaitFor("koniec tańca", () => { var d = Profile?.Dance; try { return d == null || !d.gameObject.activeInHierarchy || !d.enabled; } catch { return true; } }, 60f, soft: true),
    });

    private static PlanRunner.Step HammerStep() => OptionalSequence("czerwony przycisk", L("oi.button"), new Func<PlanRunner.Step>[]
    {
        () => HintKey("E", "Wiem", 90f),
        () => R.Use(L("oi.chair"), wait: 40f),
        () => R.WaitFor("koniec gry przy przycisku", () => { var h = Profile?.Hammer; try { return h == null || !h.gameObject.activeInHierarchy; } catch { return true; } }, 240f, soft: true),
    });

    private static PlanRunner.Step OptionalSequence(string name, string thing, Func<PlanRunner.Step>[] steps)
    {
        int i = -1;
        float startAt = 0f;
        PlanRunner.Step cur = null;
        return new PlanRunner.Step
        {
            Name = "rzecz nieobowiązkowa: " + name,
            Timeout = 9f * 60f,
            Soft = true,
            Init = () => { i = -1; cur = null; startAt = PlanRunner.Now; },
            Run = () =>
            {
                if (i < 0)
                {
                    if (!Listed(thing)) { Log("TEST-INFO", $"{name}: rzeczy nie ma na liście (gra jej nie pozwala użyć), pominięte"); return PlanRunner.St.Done; }
                    cur = R.Use(thing, wait: 30f); cur.Init(); i = 0;
                    return PlanRunner.St.Running;
                }
                var r = cur.Run();
                if (r == PlanRunner.St.Running) return r;
                if (i >= steps.Length) { Log("OPTIONAL-RESULT", $"{name}: koniec po {PlanRunner.Now - startAt:F0} s"); return PlanRunner.St.Done; }
                cur = steps[i](); cur.Init(); i++;
                return PlanRunner.St.Running;
            },
        };
    }

    internal static bool House19 => FullPlayAutopilot.Variant("o19c");

    private static void BuildHouse19()
    {
        Log("TEST-STEP", "o19c: przycisk w kuchni i mata do tańca (na słuch, automat na żądanie)");
        R.Add(R.WaitFor("tryb chodzenia", () => GameplayGate.Mode == GameplayMode.Walk, 90f, soft: true));
        R.Add(R.WaitQuiet(15f));
        if (!FullPlayAutopilot.Variant("mata")) BuildHammer19();
        BuildMat19();
    }

    private static void BuildHammer19()
    {
        R.Add(GoRoom("dkuch"));
        R.AddCritical(R.Use(L("oi.button"), wait: 30f));
        R.AddCritical(R.WaitFor("krzesło przy stole na liście", () => Listed(L("oi.chair")), 120f));
        R.Add(R.WaitQuiet(10f));
        R.AddCritical(R.Use(L("oi.chair"), wait: 40f));
        R.Add(HintKey("E", "Wiem", 150f));
        R.AddCritical(R.WaitFor("gra przy przycisku trwa (moduł)", () => MinigameHost.Current?.Id == "przycisk", 120f));
        if (!FullPlayAutopilot.Variant("szybko"))
        {
            R.AddCritical(R.WaitFor("pierwszy zielony znaczek bez naciskania", () => Location7Hammer.Greens >= 1, 150f));
            R.Add(R.Sleep(1.5f));
        }
        R.Add(ShiftEnterTwice("automat przycisku"));
        R.AddCritical(HammerPlay());
        R.Add(R.WaitFor("chodzenie po grze przy przycisku", () => GameplayGate.Mode == GameplayMode.Walk && MinigameHost.Current == null, 150f, soft: true));
        R.Add(R.WaitQuiet(10f));
    }

    private static void BuildMat19()
    {
        R.Add(Retry("do salonu", () => GoRoom("dsalon"), () => Targets.PlayerRoom == "dsalon", 3));
        R.AddCritical(R.Use(L("oi.dance"), wait: 30f));
        R.AddCritical(R.WaitFor("mata (moduł)", () => MinigameHost.Current?.Id == "taniec", 60f));
        R.Add(R.Sleep(1f));
        R.Add(ShiftEnterTwice("automat tańca"));
        R.AddCritical(MatPlay("utwór postaci skończony", () => Location7Dance.MitaSongs >= 1, 240f));
        R.Add(R.WaitFor("chodzenie po utworze postaci", () => GameplayGate.Mode == GameplayMode.Walk, 60f, soft: true));
        R.Add(R.WaitQuiet(8f));
        R.AddCritical(StepOnMat());
        R.AddCritical(MatPlay("utwór gracza skończony", () => Location7Dance.Songs >= 1 && !Location7Dance.PlayerTurn, 200f));
        R.Add(R.Sleep(3f));
        R.Add(R.Do("koniec testu", () => FullPlayAutopilot.Done($"o19c: przycisk (zielonych {Location7Hammer.Greens}, tonów {Location7Hammer.Tones}, naciśnięć automatu {Location7Hammer.AutoPresses}) i mata (utworów {Location7Dance.Songs}, naciśnięć automatu {Location7Dance.AutoPresses})")));
    }

    private static PlanRunner.Step HammerPlay()
    {
        float seen = -1f, at = -10f;
        int picks = 0;
        return new PlanRunner.Step
        {
            Name = "gra przy przycisku do końca (wybór siły: lekko)",
            Timeout = 360f,
            Init = () => { seen = -1f; at = -10f; picks = 0; },
            Run = () =>
            {
                var h = Profile?.Hammer;
                bool gone, over;
                try { gone = h == null || !h.gameObject.activeInHierarchy; over = gone || h.hpMita < 0 || h.hpPlayer < 0; } catch { gone = over = true; }
                if (gone || over && GameplayGate.Mode == GameplayMode.Walk) { Log("TEST-JUDGE", $"gra przy przycisku skończona; wyborów siły uderzenia {picks}"); return PlanRunner.St.Done; }
                if (PlanRunner.Now - at < 3f) return PlanRunner.St.Running;
                var hk = KeyHintWatcher.VisibleComponent("E");
                string d = null;
                try { d = hk == null ? null : KeyHintWatcher.TextFor(hk).Description; } catch { }
                if (d == null || d.IndexOf("lekko", StringComparison.OrdinalIgnoreCase) < 0) { seen = -1f; return PlanRunner.St.Running; }
                if (seen < 0f) seen = PlanRunner.Now;
                if (PlanRunner.Now - seen < 2f) return PlanRunner.St.Running;
                try { hk.KeyDown(); } catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown (siła uderzenia)", ex); return PlanRunner.St.Failed; }
                picks++;
                Log("TEST-SIM", $"E gry: {d} (wybór siły uderzenia {picks})");
                R.Act("TEST-SIM E: " + d);
                seen = -1f; at = PlanRunner.Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step MatPlay(string what, Func<bool> done, float timeout)
    {
        float seen = -1f, at = -10f;
        int presses = 0;
        return new PlanRunner.Step
        {
            Name = "mata: " + what + " (E na prośby gry)",
            Timeout = timeout,
            Init = () => { seen = -1f; at = -10f; presses = 0; },
            Run = () =>
            {
                if (done()) { Log("TEST-JUDGE", $"mata: {what}; potwierdzeń E {presses}"); return PlanRunner.St.Done; }
                if (Location7Dance.PlayerTurn || Location7Dance.MitaTurn || PlanRunner.Now - at < 3f) { seen = -1f; return PlanRunner.St.Running; }
                var hk = KeyHintWatcher.VisibleComponent("E");
                if (hk == null) { seen = -1f; return PlanRunner.St.Running; }
                if (seen < 0f) seen = PlanRunner.Now;
                if (PlanRunner.Now - seen < 2f) return PlanRunner.St.Running;
                string d = null;
                try { d = KeyHintWatcher.TextFor(hk).Description; hk.KeyDown(); } catch (Exception ex) { ModLog.Call("Interface_KeyHint_Key.KeyDown (mata)", ex); return PlanRunner.St.Failed; }
                presses++;
                Log("TEST-SIM", $"E gry na macie: {d}");
                R.Act("TEST-SIM E: " + d);
                seen = -1f; at = PlanRunner.Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step StepOnMat()
    {
        float at = -10f;
        int tries = 0;
        return new PlanRunner.Step
        {
            Name = "wejście na matę na swój utwór (rzecz do użycia i G)",
            Timeout = 60f,
            Init = () => { at = -10f; tries = 0; },
            Run = () =>
            {
                if (Location7Dance.PlayerStarting || Location7Dance.PlayerTurn || Location7Dance.Songs >= 1) { Log("TEST-JUDGE", $"mata: utwór gracza rusza (G {tries})"); return PlanRunner.St.Done; }
                if (PlanRunner.Now - at < 4f || Locomotion.Active) return PlanRunner.St.Running;
                Targets.RefreshNow();
                var t = Targets.All.FirstOrDefault(x => x.Kind == TargetKind.Interactive && x.Name == L("oi.dance"));
                if (t == null) return PlanRunner.St.Running;
                WalkNav.Select(t);
                R.Press(Keys.RemoteUse, "G na macie (swój utwór)");
                tries++;
                at = PlanRunner.Now;
                return PlanRunner.St.Running;
            },
        };
    }

    private static PlanRunner.Step ShiftEnterTwice(string what)
    {
        int stage = 0;
        float at = 0f;
        return new PlanRunner.Step
        {
            Name = "Shift z Enterem dwa razy: " + what,
            Timeout = 20f,
            Init = () => { stage = 0; at = PlanRunner.Now; },
            Run = () =>
            {
                if (stage == 0) { R.Press(Keys.Use, "Shift z Enterem (1): " + what, KeyCode.LeftShift); stage = 1; at = PlanRunner.Now; return PlanRunner.St.Running; }
                if (stage == 1 && PlanRunner.Now - at >= 1.5f) { R.Press(Keys.Use, "Shift z Enterem (2): " + what, KeyCode.LeftShift); stage = 2; at = PlanRunner.Now; return PlanRunner.St.Running; }
                return stage == 2 && PlanRunner.Now - at >= 1f ? PlanRunner.St.Done : PlanRunner.St.Running;
            },
        };
    }

    internal static void CheckHouse19(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        if (!FullPlayAutopilot.Variant("mata")) CheckHammer19(seg, C);
        CheckMat19(seg, C);
        int exc = seg.Count(l => (l.Contains(" CALL ") && l.Contains("WYJĄTEK")) || l.Contains("NIE weszła") || (l.Contains(" HAMMER ") && (l.Contains("prefiks:") || l.Contains("postfiks:"))) || (l.Contains(" DANCE ") && l.Contains("postfiks:")));
        C(exc == 0, $"S19C EXC: wyjątków i łatek, które nie weszły: {exc}");
        int stepFail = seg.Count(l => l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"S19C STEP-FAIL: {stepFail}");
    }

    private static void CheckHammer19(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        C(Has("HAMMER łatki na Location7_HammerButton.Update weszły"), "S19C HPATCH: " + Last(" HAMMER łatk"));
        C(Has("HAMMER gra przy przycisku: start (na słuch"), "S19C HSTART: " + Last(" HAMMER gra przy przycisku: start"));
        var green = seg.FirstOrDefault(l => l.Contains(" HAMMER-TONE zielony znaczek"));
        int ms = -1;
        if (green != null) { var m = Regex.Match(green, @"padł (\d+) ms wcześniej"); if (m.Success) ms = int.Parse(m.Groups[1].Value); }
        if (FullPlayAutopilot.Variant("szybko")) ModLog.Line("TEST-INFO", "S19C TONE: wariant szybko (automat od razu), ton sprawdzony w pierwszym przebiegu T-B1");
        else C(ms >= 0 && ms <= 200, "S19C TONE: " + (green != null ? Tail(green, "HAMMER-TONE") : "BRAK zielonego znaczka"));
        int toneLines = seg.Count(l => l.Contains(" HAMMER-TONE ton zielonego znaczka"));
        int ask = Array.FindIndex(seg, l => l.Contains("HAMMER Shift z Enterem dwa razy"));
        C(ask >= 0, "S19C HASK: " + (ask >= 0 ? "automat na żądanie po dwóch naciśnięciach" : "BRAK"));
        int autoPress = seg.Count(l => l.Contains(" HAMMER automat: E w"));
        int early = seg.Count(l => l.Contains(" HAMMER naciśnięcie za wcześnie"));
        C(autoPress >= 3 && early == 0, $"S19C HAUTO: naciśnięć automatu {autoPress}, za wcześnie {early}, tonów przed automatem {toneLines}");
        int achH = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 12 w"));
        C(achH >= 0, "S19C HACH: " + (achH >= 0 ? Tail(seg[achH], "ACH-EVENT") : "BRAK wpisu nr 12"));
        C(Has("HAMMER serca: gracz") && Has("postać 0"), "S19C HEARTS: " + Last(" HAMMER serca:"));
    }

    private static void CheckMat19(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        C(Has("DANCE łatka na Location7_GameDance.Update weszła"), "S19C DPATCH: " + Last(" DANCE łatk"));
        C(Has("DANCE Shift z Enterem dwa razy"), "S19C DASK: " + Last(" DANCE Shift z Enterem"));
        var res = seg.LastOrDefault(l => l.Contains(" DANCE-RESULT utwór gracza"));
        int sp = -1, sm = -2, kul = 0, traf = -1;
        if (res != null)
        {
            var m = Regex.Match(res, @"wynik gracza (-?\d+), postaci (-?\d+); kul (\d+), trafionych (\d+)");
            if (m.Success) { sp = int.Parse(m.Groups[1].Value); sm = int.Parse(m.Groups[2].Value); kul = int.Parse(m.Groups[3].Value); traf = int.Parse(m.Groups[4].Value); }
        }
        C(sp >= 0 && sp >= sm && traf == kul && kul > 0, "S19C DSCORE: " + (res != null ? Tail(res, "DANCE-RESULT") : "BRAK wyniku"));
        int achD = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 18 w"));
        C(achD >= 0, "S19C DACH: " + (achD >= 0 ? Tail(seg[achD], "ACH-EVENT") : "BRAK wpisu nr 18"));
        var mitaRes = seg.LastOrDefault(l => l.Contains(" DANCE-RESULT utwór postaci"));
        ModLog.Line("TEST-INFO", "S19C MITA: " + (mitaRes != null ? Tail(mitaRes, "DANCE-RESULT") : "brak") + "; zapowiedzi: " + string.Join(" | ", seg.Where(l => l.Contains(" DANCE-CUE ")).Select(l => Tail(l, "DANCE-CUE")).Take(3)));
    }

    internal static string[] LocSegment(string[] lines, int n)
    {
        int start = -1;
        var rx = new Regex(@" LOCATION \[(\d+)\] ");
        for (int i = 0; i < lines.Length; i++)
        {
            var m = rx.Match(lines[i]);
            if (!m.Success) continue;
            int k = int.Parse(m.Groups[1].Value);
            if (start < 0 && k == n) { start = i; continue; }
            if (start >= 0 && k != n) return lines.Skip(start).Take(i - start).ToArray();
        }
        return start < 0 ? Array.Empty<string>() : lines.Skip(start).ToArray();
    }

    public static void CheckHome(string[] all, string[] seg0, Action<bool, string> C)
    {
        var seg = LocSegment(all, SceneKind.SeventhLocationIndex);
        if (seg.Length == 0) seg = seg0;
        bool fromSave = seg.Any(l => l.Contains("scena 9 (z zapisu w środku sceny"));
        bool reachedHome = fromSave || seg.Any(l => l.Contains("koniec pierwszej części, dalej druga"));
        if (!reachedHome) { ModLog.Line("TEST-INFO", "S9H: część druga nieosiągnięta"); return; }

        int need = 0, ok = 0, last = -1;
        string bad = null;
        foreach (var l in seg.Where(l => l.Contains(" DLG3D [9] motyw ")))
        {
            var m = Regex.Match(l, @" DLG3D \[\d+\] motyw (-?\d+) indexString (\d+) ");
            if (!m.Success) continue;
            int th = int.Parse(m.Groups[1].Value);
            if (th != last && (th == 2 || th == 5))
            {
                need++;
                bool labeled = th == 2 ? l.Contains(": " + L("t.mita") + ": ") : (l.Contains(": " + L("t.cap") + ": ") || Regex.IsMatch(l, @"\d: [A-ZĄĆĘŁŃÓŚŹŻ][a-ząćęłńóśźż]+: "));
                if (labeled) ok++; else bad ??= l.Substring(Math.Max(0, l.IndexOf(" DLG3D ")));
            }
            last = th;
        }
        if (need > 0) C(ok == need, $"S9H LABELS: kwestii dwóch postaci przy zmianie mówiącego {need}, z etykietą {ok}{(bad != null ? "; pierwsza bez: " + bad : string.Empty)}");
        else C(false, "S9H LABELS: brak kwestii postaci domu");
        int beforeName = seg.TakeWhile(l => !l.Contains("indexString " + Location7Profile.CapCallLine + " ")).Count(l => l.Contains(" DLG3D [9] motyw 5 ") && !l.Contains(": " + L("t.cap") + ": ") && Regex.IsMatch(l, @"\d: [^ ]+: "));
        if (!fromSave) C(beforeName == 0, $"S9H NAME: kwestii drugiej postaci z imieniem, zanim gra je podała, {beforeName}");
        int labels = seg.Count(l => l.Contains("DLG3D-LABEL") && !l.Contains("raz w sesji"));
        C(labels <= 2, $"S9H TWO: objaśnień etykiet i nazwań {labels}");

        if (!fromSave)
        {
            C(seg.Any(l => l.Contains(" BEAT l7.ring_show:")), "S9H APPROACH-1: pokaz rzeczy po podejściu marszem moda (bez wiedzy o strefie)");
            var choice = seg.Where(l => l.Contains(" TEST-CHOICE ") && l.Contains("strzałka")).ToList();
            bool oneArrow = choice.Count > 0 && choice.All(l => { var m = Regex.Match(l, @"strzałka ([^;]+); wyjście"); return m.Success && m.Groups[1].Value.Split(',').Count(x => x.Trim() == "True") == 1; });
            C(oneArrow, $"S9H CHOICE: okien wyboru {choice.Count}, w każdym dokładnie jedna odpowiedź ze strzałką");
            C(seg.Any(l => l.Contains(" BEAT l7.reach_hand:")) || seg.Any(l => l.Contains("l7.reach_hand: poza kadrem")), "S9H GESTURE-HAND: gest ręki powiedziany");
            C(seg.Any(l => l.Contains(" BEAT l7.hand_hold:")), "S9H APPROACH-2: podanie ręki po marszu moda");
            C(seg.Any(l => l.Contains(" BEAT l7.ring_given:")), "S9H APPROACH-3: oddanie rzeczy");
            var look = seg.FirstOrDefault(l => l.Contains(" TEST-LOOK ") && l.Contains("powitanie"));
            if (look != null) C(look.Contains("capWait = 0"), "S9H GREET: " + look.Substring(look.IndexOf("TEST-LOOK")));
            var arc = seg.FirstOrDefault(l => l.Contains(" ARCADE-RESULT "));
            if (arc != null) C(arc.Contains("ARCADE-RESULT ok"), "S9H ARCADE: " + arc.Substring(arc.IndexOf("ARCADE-RESULT")));
        }
        int ringAsk = seg.Count(l => l.Contains(" SAY-TEST ") && l.Contains("Kółko na ekranie", StringComparison.OrdinalIgnoreCase));
        C(ringAsk >= 1, $"S9H RING: odpowiedzi o kółku na ekranie {ringAsk}");
        C(seg.Any(l => l.Contains(" BEAT l7.ring_take:")) || seg.Any(l => l.Contains("odbiór rzeczy")), "S9H TAKE: odbiór rzeczy");
        C(all.Any(l => l.Contains(" BEAT l7.version:") || l.Contains(" BEAT thr.enter:") || l.Contains(" BEAT l8.enter:")), "S9H DOOR: opis panelu przy przejściu");
        int noPath = seg.Count(l => l.Contains(" SAY-TEST ") && (l.Contains("Nie znajduję") || l.Contains("Stąd nie widać drogi")) && !l.Contains("Ludzik"));
        ModLog.Line("TEST-INFO", $"S9H NO-PATH: zdań „Nie znajduję…” w scenie {noPath}");
        var opt = seg.Where(l => l.Contains(" OPTIONAL-RESULT ") || (l.Contains(" TEST-INFO ") && l.Contains("pominięte"))).ToList();
        foreach (var o in opt) ModLog.Line("TEST-INFO", "S9H OPTIONAL: " + o.Substring(Math.Max(0, o.IndexOf(" ", 20))));
    }
}
#endif
