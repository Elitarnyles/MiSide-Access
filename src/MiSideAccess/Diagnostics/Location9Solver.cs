#if FULL
using System.Text.RegularExpressions;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Scenes.Location9;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class Location9Solver
{
    private static readonly PlanRunner R = new("scena 11");
    private static bool _built;

    public static bool Aborted => R.Aborted;
    public static string AbortReason => R.AbortReason;
    public static int HardFails => R.HardFails;
    public static float PlanEndedFor => R.PlanEndedFor;

    private static string L(string key) => Location9Strings.Get(key);
    private static string WayName => Strings.T("way.name");
    private static Location9Profile Profile => SceneProfiles.Current as Location9Profile;

    public static void Tick()
    {
        if (!_built) { Build(); _built = true; }
        R.Tick();
    }

    public static void DumpState() => R.DumpState();

    private static bool Live(string name)
    {
        Targets.RefreshNow();
        return Targets.All.Any(t => TestText.Same(t.Name, name) && t.Usable);
    }

    private static void Build()
    {
        R.Clear();
        ModLog.Line("TEST-STEP", $"scena 11: wejście {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}");
        R.Add(R.WaitFor("tryb chodzenia albo trzymania", () => GameplayGate.InWalkFamily, 90f));
        R.Add(R.WaitWalk(40f));
        R.Add(R.WaitQuiet(12f));
        R.Add(R.TargetsReport("pokój z fabryczką"));
        R.Add(R.Do("F1", () => R.Press(Keys.Info1, "F1")));
        R.Add(R.Sleep(2f));
        R.AddCritical(R.Go(WayName, wait: 15f));
        R.AddCritical(R.WaitFor("malutkie meble do przeszukania", () => Live(L("oi.tumb")) && Live(L("oi.shelves")), 60f));
        R.Add(R.WaitQuiet(15f));
        R.Add(R.TargetsReport("wybór mebla"));
        R.Add(R.Go(L("oi.tumb"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.tumb")));
        R.Add(R.WaitFor("meble znów do przeszukania", () => Live(L("oi.shelves")) && Live(L("oi.scarf")), 40f));
        R.Add(R.WaitQuiet(8f));
        R.Add(R.Go(L("oi.shelves"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.shelves")));
        R.AddCritical(R.WaitFor("wózek do użycia", () => Live(L("oi.cart")), 90f));
        R.Add(R.WaitQuiet(8f));
        R.Add(R.Go(L("oi.cart"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.cart")));
        R.AddCritical(R.WaitFor("drewno do użycia", () => Live(L("oi.woods")), 60f));
        R.Add(R.WaitQuiet(6f));
        R.Add(R.Go(L("oi.woods"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.woods")));
        R.AddCritical(R.WaitFor("miech do użycia", () => Live(L("oi.blowood")), 60f));
        R.Add(R.WaitQuiet(6f));
        R.Add(R.Go(L("oi.blowood"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.blowood")));
        R.AddCritical(R.TapE("Wciśnij", 60f));
        R.AddCritical(R.WaitFor("duży przycisk do użycia (po odlewie)", () => Live(L("oi.bigbutton")), 90f));
        R.Add(R.WaitQuiet(8f));
        R.Add(R.Go(L("oi.bigbutton"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.bigbutton")));
        R.AddCritical(R.WaitFor("klucz do wzięcia", () => Live(L("oi.key")), 60f));
        R.Add(R.WaitQuiet(10f));
        R.Add(R.Go(L("oi.key"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.key")));
        R.Add(R.Sleep(3.5f));
        R.Add(R.Do("F3", () => R.Press(Keys.Info3, "F3")));
        R.AddCritical(R.WaitFor("zamek do użycia", () => Live(L("oi.lock")), 30f));
        R.Add(R.Go(L("oi.lock"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.lock")));
        R.AddCritical(R.WaitFor("drzwi do użycia", () => Live(L("oi.door")), 30f));
        R.Add(R.WaitQuiet(6f));
        R.Add(R.Go(L("oi.door"), soft: true, wait: 10f));
        R.AddCritical(R.Use(L("oi.door")));
        R.Add(R.WaitFor("następna scena", () => SceneKind.BuildIndex != SceneKind.NinthLocationIndex, 60f));
    }

    public static void Check(string[] all, Action<bool, string> C, bool fromPrevious)
    {
        var seg = Location7Solver.LocSegment(all, SceneKind.NinthLocationIndex);
        C(seg.Length > 0, $"S11 ENTRY [11]{(fromPrevious ? " z poprzedniej sceny" : " wczytana wprost")}");
        if (seg.Length == 0) return;
        int way = Array.FindIndex(seg, l => l.Contains("TEST-STEP") && l.Contains("marsz do " + WayName));
        int talk = way < 0 ? -1 : Array.FindIndex(seg, way, l => l.Contains(" DLG3D ") && l.Contains("motyw 4 "));
        TestPerf.Check(C, way >= 0 && talk >= 0 && Secs(seg[talk]) - Secs(seg[way]) < 10.0, $"S11 START: marsz do strefy {(way >= 0 ? Tail(seg[way], "marsz do") : "BRAK")}; kwestia postaci {(talk >= 0 ? $"po {Secs(seg[talk]) - Secs(seg[way]):F1} s" : "BRAK")}");
        string opt = Strings.T("hint.optional").Trim().TrimStart(',', ' ');
        var qhint = seg.FirstOrDefault(l => l.Contains(" KEYHINT ") && l.Contains(" Q"));
        C(qhint != null && qhint.Contains(opt), $"S11 Q-OPTIONAL: {(qhint != null ? Tail(qhint, "KEYHINT") : "brak prośby o Q w logu")}");
        int used = seg.Count(l => l.Contains("TEST-STEP") && l.Contains("użyte: "));
        int viaG = seg.Count(l => l.Contains("Enter nie użył:"));
        C(used >= 9, $"S11 USE: rzeczy użyte {used} (oczekiwane 9)");
        ModLog.Line("TEST-INFO", $"S11 USE: Enter nie użył (potem G) {viaG} razy");
        var far = seg.Where(l => l.Contains(" USE ") && l.Contains("za daleko")).ToList();
        C(far.Count == 0, $"S11 REACH: odmów „za daleko” {far.Count}{(far.Count > 0 ? ": " + Tail(far[0], "USE") : string.Empty)}");
        var tap = seg.FirstOrDefault(l => l.Contains(" TEST-TAP ") && l.Contains("gotowe"));
        int progress = seg.Count(l => l.Contains(" BELLOWS ") && l.Contains("postęp"));
        int ready = Array.FindIndex(seg, l => l.Contains(" BELLOWS ") && l.Contains("gotowe"));
        int start = Array.FindIndex(seg, l => l.Contains(" BELLOWS ") && l.Contains("trzyma postać"));
        int nothing = start < 0 || ready < 0 ? 0 : seg.Skip(start).Take(ready - start).Count(l => l.Contains("SAY") && l.Contains("Nic się nie zmieniło"));
        C(tap != null && progress >= 3 && ready >= 0 && nothing == 0, $"S11 BELLOWS: {(tap != null ? Tail(tap, "TEST-TAP") : "brak gotowości")}; zdań o postępie {progress}; „Nic się nie zmieniło” w trakcie {nothing}");
        var hintE = seg.FirstOrDefault(l => l.Contains(" KEYHINT ") && l.Contains(L("bellows.note").TrimStart(';', ' ')));
        C(hintE != null, $"S11 BELLOWS-NOTE: {(hintE != null ? Tail(hintE, "KEYHINT") : "brak dopisku przy prośbie o E")}");
        C(seg.Any(l => l.Contains(" BEAT ") && l.Contains("l9.cup:")), "S11 WAIT: zdanie o odlewie i czekaniu");
        var ring = all.FirstOrDefault(l => l.Contains(" BEAT ") && l.Contains("l9.ring:"));
        C(ring != null && ring.Contains("zmienia się na"), $"S11 RING: {(ring != null ? Tail(ring, "l9.ring") : "brak opisu pierścienia")}");
        int falseNothing = seg.Count(l => l.Contains("SAY") && l.Contains("Nic się nie zmieniło"));
        C(falseNothing == 0, $"S11 REACTION: „Nic się nie zmieniło” w scenie {falseNothing} razy");
        C(seg.Count(l => l.Contains(" ITEM-UNNAMED ")) == 0, $"S11 NAMES: rzeczy przy sobie bez nazwy {seg.Count(l => l.Contains(" ITEM-UNNAMED "))}");
        var label = seg.FirstOrDefault(l => l.Contains("DLG3D-LABEL") && l.Contains("malutka postać"));
        C(label != null, $"S11 LABEL: {(label != null ? Tail(label, "DLG3D-LABEL") : "etykieta postaci nie zmieniła się na imię z celu")}");
    }

    private static string Tail(string l, string after)
    {
        int i = l.IndexOf(after, StringComparison.Ordinal);
        return i < 0 ? l : l.Substring(i);
    }

    private static double Secs(string l)
    {
        var m = Regex.Match(l, @"^(\d\d):(\d\d):(\d\d)\.(\d\d\d)");
        if (!m.Success) return 0;
        return int.Parse(m.Groups[1].Value) * 3600 + int.Parse(m.Groups[2].Value) * 60 + int.Parse(m.Groups[3].Value) + int.Parse(m.Groups[4].Value) / 1000.0;
    }
}
#endif
