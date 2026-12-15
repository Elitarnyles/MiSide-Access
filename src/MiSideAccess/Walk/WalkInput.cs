using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Walk;

public static class WalkInput
{
    public static void Tick()
    {
        var mode = GameplayGate.Mode;
        if (!GameplayGate.IsWalkFamily(mode)) return;
        if (!Settings.Enabled.Value) return;
        if (Gameplay.MinigameHost.Owns) return;
#if FULL
        if (Story.TutorialWindow.OwnsKeys) return;
#endif
        bool shift = Keys.ShiftHeld;
        bool alt = Keys.LeftAltHeld;

        if (A11y.RealTime.SequenceHost.HandleKeys(shift, alt)) return;
#if FULL
        if (A11y.RealTime.EscapeGuide.HandleKeys(shift, alt)) return;
        if (A11y.RealTime.GazeGuide.HandleKeys(shift, alt)) return;
        if (mode == GameplayMode.Tetris && TetrisAuto.HandleKeys(shift, alt)) return;
#endif
        if (A11y.RealTime.HerdGuide.HandleKeys(shift, alt)) return;
#if FULL
        if (Scenes.Location8.Location8Corridor.HandleKeys(shift, alt)) return;
#endif

        if (Story.ChoiceReader.Open && ChoiceKeys(shift)) return;

        if (Keys.Pressed(Keys.ItemPrev)) { Locomotion.NoteBrowseKey(); if (shift) WalkNav.StepGroup(-1); else WalkNav.Step(-1); return; }
        if (Keys.Pressed(Keys.ItemNext)) { Locomotion.NoteBrowseKey(); if (shift) WalkNav.StepGroup(1); else WalkNav.Step(1); return; }

        if (Keys.Pressed(Keys.ItemRead))
        {
            Locomotion.NoteBrowseKey();
            if (alt) { Action(mode, "teleport", () => { var t = WalkNav.Selected; if (Confirmed("teleport", t)) Locomotion.Teleport(t); }); return; }
#if FULL
            if (shift && Guarded(WalkNav.Selected)) return;
#endif
            if (shift) { Action(mode, "marsz", () => Locomotion.Go(WalkNav.Selected), allowStop: true); return; }
            Targets.RefreshNow();
            Speech.SayVerbatim(WalkNav.ReadSelectedText(), "walk-nav");
            return;
        }

        if (Keys.Pressed(Keys.ItemDescribe))
        {
            Locomotion.NoteBrowseKey();
            if (shift) { Action(mode, "zwrot", () => Look.FaceTarget(WalkNav.Selected)); return; }
            Targets.RefreshNow();
            Speech.SayVerbatim(WalkNav.DescribeText(WalkNav.Selected), "walk-nav");
            return;
        }

        if (Keys.Pressed(Keys.Use))
        {
#if FULL
            if (shift && Scenes.Location6.Location6Keypad.Owns) { Action(mode, "Shift z Enter (klawiatura zamka)", Scenes.Location6.Location6Keypad.ShiftEnter); return; }
            var held = Collectibles.HeldTarget();
            if (held?.OnUse != null) { ModLog.Line("WALK-KEY", $"Enter: rzecz do kolekcji przy czekaniu automatu (zaznaczony był {WalkNav.Selected?.Name ?? "-"})"); WalkNav.Select(held); Action(mode, "rzecz do kolekcji przy czekaniu automatu", () => held.OnUse(shift)); return; }
            var custom = WalkNav.Selected;
            if (custom?.OnUse != null && shift && !custom.UseInPlace && custom.FlatDistance(WorldRefs.FeetOrZero) > 1.45f) { Action(mode, "marsz i użycie (profil sceny)", () => Locomotion.GoThenUse(custom)); return; }
            if (custom?.OnUse != null) { Action(mode, shift ? "Shift z Enter (profil sceny)" : "użycie (profil sceny)", () => custom.OnUse(shift)); return; }

            if (shift && Guarded(WalkNav.Selected)) return;
#endif
            if (shift) { Action(mode, "przejście", () => Locomotion.Pass(WalkNav.Selected)); return; }
            Action(mode, "użycie", () => Interact.Use(WalkNav.Selected), allowInHold: true);
            return;
        }

        if (Keys.Pressed(Keys.Where)) { Speech.SayVerbatim(WalkNav.WhereText(), "walk-nav"); return; }

        bool look = GameplayGate.LookOnly;
        if (Keys.Pressed(Keys.TurnLeft)) { Action(mode, "obrót", () => Look.TurnBy(shift ? -90f : -30f), allowInHold: look); return; }
        if (Keys.Pressed(Keys.TurnRight)) { Action(mode, "obrót", () => Look.TurnBy(shift ? 90f : 30f), allowInHold: look); return; }
        if (Keys.Pressed(Keys.TurnBack))
        {
            if (shift) Action(mode, "rozglądanie", Look.StartLookAround, allowInHold: look);
            else Action(mode, "obrót", () => Look.TurnBy(180f), allowInHold: look);
            return;
        }
        if (Keys.Pressed(Keys.Crouch)) { Action(mode, "kucanie", Crouch.Toggle); return; }
        if (Keys.Pressed(Keys.RemoteUse))
        {
#if FULL
            var heldG = Collectibles.HeldTarget();
            if (heldG?.OnUse != null) { ModLog.Line("WALK-KEY", $"G: rzecz do kolekcji przy czekaniu automatu (zaznaczony był {WalkNav.Selected?.Name ?? "-"})"); WalkNav.Select(heldG); Action(mode, "G: rzecz do kolekcji przy czekaniu automatu", () => heldG.OnUse(false)); return; }
            var rc = WalkNav.Selected;
            if (rc?.OnRemote != null) { Action(mode, "G (profil sceny)", rc.OnRemote); return; }
#endif
            Action(mode, "G", () => { var t = WalkNav.Selected; if (Confirmed("remote", t)) Interact.Remote(t); });
            return;
        }
    }

#if FULL
    private static bool Guarded(Target t)
    {
        string sentence = null;
        bool stop = false;
        try { stop = Scenes.SceneProfiles.Current?.MarchGuard(t, out sentence) ?? false; } catch { stop = false; }
        if (!stop) return false;
        ModLog.Line("WALK-KEY", "marsz: zapowiedź profilu sceny przed drogą");
        if (!string.IsNullOrEmpty(sentence)) Speech.SayVerbatim(sentence, "walk-nav");
        return true;
    }
#endif

    private static bool ChoiceKeys(bool shift)
    {
        if (Keys.Pressed(Keys.ItemPrev)) { Story.ChoiceReader.Move(-1); return true; }
        if (Keys.Pressed(Keys.ItemNext)) { Story.ChoiceReader.Move(1); return true; }
        if (Keys.Pressed(Keys.ItemRead))
        {
            if (shift || Keys.LeftAltHeld) { Waiting("marsz"); return true; }
            Story.ChoiceReader.Repeat();
            return true;
        }
        if (Keys.Pressed(Keys.ItemDescribe))
        {
            if (shift) { Waiting("zwrot"); return true; }
            Story.ChoiceReader.ReadAll();
            return true;
        }
        if (Keys.Pressed(Keys.Use))
        {
            if (shift) { Waiting("przejście"); return true; }
            Story.ChoiceReader.Choose();
            return true;
        }
        if (Keys.Pressed(Keys.Where)) { Speech.SayVerbatim(WalkNav.WhereText(), "walk-nav"); return true; }
        if (Keys.Pressed(Keys.TurnLeft) || Keys.Pressed(Keys.TurnRight)
            || Keys.Pressed(Keys.TurnBack) || Keys.Pressed(Keys.Crouch) || Keys.Pressed(Keys.RemoteUse))
        {
            Waiting("klawisz chodzenia");
            return true;
        }
        return false;
    }

    private static void Waiting(string what)
    {
        ModLog.Line("WALK-KEY", $"{what}: okno wyboru");
        Speech.SayVerbatim(Strings.T("choice.waiting"), "walk-nav");
    }

    private static string _confirmKind;
    private static string _confirmKey;
    private static float _confirmAt = float.NegativeInfinity;
    private const float ConfirmWindow = 2f;

    private static bool Confirmed(string kind, Target t)
    {
        if (t == null) return true;
        if (kind == "teleport" && !Settings.ConfirmEmergencyKeys.Value) return true;
        if (kind == "remote" && !Settings.ConfirmRemoteUse.Value) return true;
        if (kind == "teleport" && (t.Surrounds || t.Kind == TargetKind.Moving)) return true;
        if (kind == "remote" && t.Kind != TargetKind.Interactive) return true;
        float now = Time.realtimeSinceStartup;
        if (_confirmKind == kind && _confirmKey == t.Key && now - _confirmAt <= ConfirmWindow)
        {
            _confirmKind = null;
            return true;
        }
        _confirmKind = kind;
        _confirmKey = t.Key;
        _confirmAt = now;
        ModLog.Line(kind == "teleport" ? "TELEPORT" : "REMOTE", $"pytanie o potwierdzenie: {t.Name}");
        Speech.SayVerbatim(Strings.T(kind == "teleport" ? "walk.confirm_teleport" : "walk.confirm_remote", t.Name), "walk-nav");
        return false;
    }

    private static void Action(GameplayMode mode, string what, Action run, bool allowStop = false, bool allowInHold = false)
    {
        if (allowStop && Locomotion.Active) { run(); return; }
        if (mode == GameplayMode.Tetris)
        {
            ModLog.Line("WALK-KEY", $"{what}: konsola w ręku");
            Speech.SayVerbatim(Strings.T("msg.tetris_key"), "walk-nav");
            return;
        }
        if (mode == GameplayMode.Hold && !allowInHold)
        {
            ModLog.Line("WALK-KEY", $"{what}: trzymanie ({GameplayGate.Reason})");
            if (GameplayGate.HoldSentence != null) { Speech.SayVerbatim(GameplayGate.HoldSentence, "walk-nav"); return; }
            if (Interact.SayGameHint()) return;
            Speech.SayVerbatim(GameplayGate.HoldKeyText(), "walk-nav");
            return;
        }
        run();
    }
}

public static class WalkQuestions
{
    private static void Say(string text, string ctx)
    {
        if (string.IsNullOrWhiteSpace(text)) text = Strings.T("msg.wait");
        Speech.SayVerbatim(text, ctx);
    }

    public static void F1(bool second)
    {
        if (!second && Story.ChoiceReader.Open) { Say(Story.ChoiceReader.F1Text(), "f1"); return; }
#if FULL
        if (!second && Story.TutorialWindow.Open) { Say(Story.TutorialWindow.F1Text(), "f1"); return; }
#endif
        string dark = null;
        try { dark = Scenes.SceneProfiles.Current?.F1Override(); } catch { }
        if (!second && !string.IsNullOrEmpty(dark)) { Say(dark, "f1"); return; }
        Targets.RefreshNow();
        var feet = WorldRefs.FeetOrZero;
        if (second)
        {
            string ways = null;
            try { ways = Junctions.ExitsText(); } catch { }
            if (!string.IsNullOrEmpty(ways)) { Say(ways, "f1"); return; }
            var passages = Targets.InGroup(TargetGroup.Passages)
                .Select(t => Brief(t, feet))
                .ToList();
            Say(passages.Count == 0 ? Strings.T("walk.f1_no_passages") : Strings.T("walk.f1_passages", string.Join("; ", passages)), "f1");
            return;
        }
        var parts = new List<string> { WalkNav.WhereText() };
#if FULL
        string weight = null;
        try { weight = Story.SceneBeats.UnheardWeight(); } catch { }
        if (!string.IsNullOrEmpty(weight)) parts.Insert(0, weight);
        string lead = null;

        try { lead = Scenes.SceneProfiles.Current?.F1Lead(); } catch { }
        if (!string.IsNullOrEmpty(lead)) parts.Add(lead);
#endif
        parts.Add(Look.AheadText(Look.Yaw));
        var near = Targets.All
            .Where(t => !t.Surrounds && t.Group != TargetGroup.Furniture)
            .OrderBy(t => t.FlatDistance(feet))
            .Take(3)
            .Select(t => Brief(t, feet))
            .ToList();
        if (near.Count > 0) parts.Add(Strings.T("walk.f1_nearest", string.Join("; ", near)));
        else parts.Add(Strings.T("walk.no_targets"));
        string furniture = Furniture.F1Text(feet);
        if (!string.IsNullOrEmpty(furniture)) parts.Add(furniture);
        string extra = null;
        try { extra = Scenes.SceneProfiles.Current?.F1Extra(); } catch { }
        if (!string.IsNullOrEmpty(extra)) parts.Add(extra);
        Say(string.Join(" ", parts), "f1");
    }

    private static string Brief(Target t, Vector3 feet) =>
        $"{t.Name}, {Geo.Meters(t.FlatDistance(feet))}, {Geo.HourAt(WalkNav.HourOf(t))}";

    public static void F2(bool second)
    {
        if (Story.ChoiceReader.Open)
        {
            Say(second ? Story.ChoiceReader.AllText() : Story.ChoiceReader.SelectedText(), "f2");
            return;
        }
        if (second)
        {
            string hints = Walk.KeyHintWatcher.AllVisibleText();
            Say(hints == null ? Strings.T("walk.f2_no_hints") : Strings.T("walk.f2_hints", hints), "f2");
            return;
        }
        var pm = Game.WorldRefs.PlayerMove;
        if (pm == null) { Say(Strings.T("msg.wait"), "f2"); return; }
        Targets.RefreshNow();
        Look.OwnCast(out GameObject cast, out float dist);
        if (cast == null) { Say(Strings.T("walk.f2_void"), "f2"); return; }
        if (Darkness.Active)
        {
            var gp = Look.GazePoint(dist);
            if (gp.HasValue && !Darkness.Sees(gp.Value, cast)) { Say(Strings.T("walk.f2_dark"), "f2"); return; }
        }
        var t = Look.TargetFor(cast, Look.GazePoint(dist));
        if (t == null)
        {
            string surface = Look.SurfaceName(cast, accusative: true);
            if (surface != null) { Say(Strings.T("walk.f2_surface", surface, Geo.Meters(dist)), "f2"); return; }
#if FULL
            string thing = Look.ProfileThingName(cast);
            if (thing != null) { Say(Strings.T("walk.f2_cast", thing, Geo.Meters(dist)), "f2"); return; }
#endif
            if (Settings.DevWalkRun.Value) ModLog.Line("F2-UNNAMED", $"{UI.UiText.PathOf(cast)} {dist:F2} m");
            Say(Strings.T("walk.f2_nothing", Geo.Meters(dist)), "f2");
            return;
        }
        bool usable = t.Kind == TargetKind.Interactive && Interact.IsCastOn(pm, t);
        Say(Strings.T(usable ? "walk.f2_cast_usable" : "walk.f2_cast", t.Name, Geo.Meters(dist)), "f2");
    }

    public static void F3(bool second)
    {
        if (GameplayGate.Mode == GameplayMode.Tetris && !second)
        {
            Say(Strings.T("walk.tetris_score", TetrisWatch.Score()), "f3");
            return;
        }
        if (second)
        {
            Say(GameplayGate.Mode == GameplayMode.Walk
                ? Strings.T("msg.state_free")
                : Strings.T("msg.state_held", Strings.T(GameplayGate.Reason)), "f3");
            return;
        }
        string items = Inventory.Spoken();
        Say(items == null ? Strings.T("walk.f3_nothing") : Strings.T("walk.f3_items", items), "f3");
    }

    public static void F4(bool second)
    {
        if (!second && Story.ChoiceReader.Open)
        {
            string last = Story.Dialogue3DReader.LastLine;
            Say(last == null ? Strings.T("msg.no_line") : Strings.T("msg.last_line", last), "f4");
            return;
        }
        if (!second) { Say(Story.GoalWatcher.Current(), "f4"); return; }
        string hint = KeyHintWatcher.LastHint ?? Story.HintScreenWatcher.LastText;
        string text = Story.WorldTextWatcher.LastText;
        if (hint != null) Say(Strings.T("walk.f4_last_hint", hint), "f4");
        else if (text != null) Say(Strings.T("walk.f4_last_text", text), "f4");
        else Say(Strings.T("walk.f4_none"), "f4");
    }
}
