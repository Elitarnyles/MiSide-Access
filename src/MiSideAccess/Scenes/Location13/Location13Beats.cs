#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location13;

internal sealed partial class Location13Profile
{
    internal enum Stage { Enter, Talk1, CoreEnter, Activation, Console, Index, Talk2, MitaExit, Sofa, Sleep, Door }

    internal Stage Cur { get; private set; } = Stage.Enter;
    private float _stageAt;
    private bool _activationSeen, _entryCrossed;

    private Stage ComputeStage()
    {
        string clip = PlayerClip();
        if (clip != null && clip.Contains("SitSleep")) { _sleepSeen = true; return Stage.Sleep; }
        if (_sleepSeen) { _sleepDone = true; return Stage.Door; }
        if (Usable(Sofa)) return Stage.Sofa;
        if (Active(Q2))
        {
            if (O.ZoneArmed(IndexNear)) return Stage.Index;
            if (O.Exists(Talk2) && Active(Q2 + "/Quests")) return Stage.Talk2;
            return Stage.MitaExit;
        }
        if (Console.Active) return Stage.Console;
        if (Active(Q1))
        {
            if (O.Go(BlockCore) != null) return Stage.Talk1;
            if (O.ZoneArmed(CoreEnter)) return Stage.CoreEnter;
            if (O.ZoneArmed(CoreActivation)) return Stage.Activation;
            return Stage.Console;
        }
        return Stage.Enter;
    }

    private void StageTick()
    {
        var s = ComputeStage();
        if (s == Cur) return;
        ModLog.Line("L13-STAGE", FormattableString.Invariant($"{Cur} -> {s} po {Now - _stageAt:F1} s"));
        Cur = s;
        _stageAt = Now;
        Targets.MarkDirty("etap sceny");
        try { Walk.GameWay.Reset(); } catch { }
    }

    private float _viewLogAt = -1f;

    internal bool InFrame(GameObject go, string tag)
    {
        if (go == null) return false;
        var b = FrameProbe.BoneBounds(go) ?? FrameProbe.RendererBounds(go);
        if (!b.HasValue) return false;
        var cam = FrameProbe.PlayerCamera();
        if (cam == null) return false;
        var r = FrameProbe.Measure(cam, b.Value, go);
        bool ok = r.Valid && r.InFrustum && r.Height >= 0.03f && (r.Visible >= 0.3f || r.VisibleInImage >= 0.5f);
        if (tag != null && Now - _viewLogAt > 0.5f)
        {
            _viewLogAt = Now;
            ModLog.Line("L13-VIEW", $"{tag}: {(ok ? "W KADRZE" : "poza kadrem")}; {r}");
        }
        return ok;
    }

    private static void Place(string id, string text) => SceneBeats.Once(id, text, maxReturns: 1);

    private static string Dir(string text, GameObject go)
    {
        try { return go != null ? BeatDirection.Apply(text, go.transform.position) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private string _clip;
    private float _clipAt;

    private void ClipTick(string clip)
    {
        if (clip == _clip) return;
        _clip = clip;
        _clipAt = Time.time;
    }

    private float ClipTime => Time.time - _clipAt;

    private UnityEngine.UI.Text _ringWas, _ringNow;

    private static string RingText(UnityEngine.UI.Text tx)
    {
        try { return tx != null && WorldRefs.Alive(tx) ? UiText.Collapse(tx.text ?? string.Empty) : null; } catch { return null; }
    }

    private string RingSentence()
    {
        string was = RingText(_ringWas), now = RingText(_ringNow);
        return !string.IsNullOrEmpty(was) && !string.IsNullOrEmpty(now) ? F("b.ring", was, now) : S("b.ring_plain");
    }

    private string CoreClip()
    {
        try { var ci = O.Comp<Animator>(CoreBody)?.GetCurrentAnimatorClipInfo(0); return ci != null && ci.Length > 0 ? ci[0].clip?.name : null; } catch { return null; }
    }

    private static bool Weight(string id, string text, Func<bool> valid, string shot = null, int maxReturns = 1)
    {
        if (!SceneBeats.Important(id, text, valid: valid, maxReturns: maxReturns)) return false;
        if (shot != null) FrameProbe.Shot(shot);
        return true;
    }

    private void BeatsTick()
    {
        string clip = PlayerClip();
        ClipTick(clip);
        if (clip != null && clip.Contains("Player Help"))
        {
            if (_enterAt < 0f)
            {
                _enterAt = Now;
                _ringWas = O.Comp<UnityEngine.UI.Text>(RingPanel + "VersionWas/Text");
                _ringNow = O.Comp<UnityEngine.UI.Text>(RingPanel + "VersionNow/Text");
            }
            if (Weight("l13.enter", S("b.enter"), () => Now - _enterAt < 15f, "wejscie-15")) CharacterSight.Mute(_mita.Key, true, "wciągnięcie do pokoju");
            if (Active(HitDoor)) Place("l13.hit_door", S("b.hit_door"));
            if (ClipTime >= 5f && !SceneBeats.HasFired("l13.ring")) Place("l13.ring", RingSentence());
        }
        else if (_enterAt >= 0f && GameplayGate.Mode == GameplayMode.Walk) CharacterSight.Mute(_mita.Key, false, "gracz odzyskał ruch");
        if (!_foreignSet && SceneKind.LoadedGameplayScenes > 1)
        {
            _foreignSet = true;
            PathPlanner.IgnoreForeignScenes = true;
            try { PathPlanner.Reset(); } catch { }
            ModLog.Line("L13", "inna scena rozgrywki wczytana obok: jej zderzacze nie zasłaniają drogi");
        }
        if (GameplayGate.Mode == GameplayMode.Walk && Cur == Stage.Talk1)
        {
            if (_walkSince < 0f) _walkSince = Now;
            if (Now - _walkSince > 0.5f && SceneBeats.Once("l13.room", S("s.room"), maxReturns: 2)) CharacterSight.NoteDescribed(_mita.Key);
        }
        var feet = WorldRefs.FeetOrZero;
        if (!_entryCrossed && Active(Q1) && O.Go(BlockCore) == null && feet.z > -71.5f)
        {
            _entryCrossed = true;
            Place("l13.entry", S("b.entry"));
        }
        if (O.ZoneArmed(CoreActivation)) _activationSeen = true;
        else if (_activationSeen && _coreAt < 0f && Active(Q1))
        {
            _coreAt = Now;
            if (!Console.Active) Weight("l13.core", Dir(S("b.core"), O.Go(CoreBody)), () => !Console.Active && Now - _coreAt < 10f, "rdzen");
        }
        if (Cur >= Stage.Console && !SceneBeats.HasFired("l13.core_seen") && !Console.Active && GameplayGate.Mode == GameplayMode.Walk && CoreClip() == "Sit Look")
        {
            var core = O.Go(CoreBody);
            bool inF = core != null && InFrame(core, "postać w komorze");
            if (inF) { if (_coreInSince < 0f) _coreInSince = Now; }
            else _coreInSince = -1f;
            if (_coreInSince >= 0f && Now - _coreInSince > 0.3f)
            {
                float at = Now;
                Weight("l13.core_seen", Dir(S("b.core_seen"), core), () => Now - at < 30f, "rdzen-pozniej");
            }
        }
        if (Console.Active) _consoleOn = true;
        else if (_consoleOn) { _consoleOn = false; CharacterSight.NoteDescribed(_mita.Key); }
        if (!_drawingSeen)
        {
            var d = Drawing();
            string why = d == null ? null : DrawingNoticed(d, feet);
            if (why != null)
            {
                _drawingSeen = true;
                ModLog.Line("L13-BEAT", $"rysunek przy monitorze na liście od teraz ({why})");
                Place("l13.drawing", Dir(S("b.drawing"), d));
                FrameProbe.Shot("rysunek");
                Targets.MarkDirty("rysunek");
            }
        }
        string mclip = null;
        try { var ci = Mita?.animMita?.GetCurrentAnimatorClipInfo(0); mclip = ci != null && ci.Length > 0 ? ci[0].clip?.name : null; } catch { }
        if (mclip != null && mclip.Contains("ExitDoor"))
        {
            if (_exitAt < 0f) _exitAt = Now;
            Weight("l13.mita_exit", S("b.mita_exit"), () => Now - _exitAt < 20f, "wyjscie-mity");
        }
        if (Cur == Stage.Sleep)
        {
            Place("l13.sit", S("b.sit"));
            if (ClipTime >= 5.9f) Weight("l13.sleep", S("b.sleep"), () => Cur == Stage.Sleep && !SceneBeats.HasFired("l13.wake"), "sen");
        }
        if ((Cur == Stage.Sleep && ClipTime >= 7.8f) || Cur == Stage.Door)
        {
            if (_wakeAt < 0f) _wakeAt = Now;
            Weight("l13.wake", S("b.wake"), () => Cur >= Stage.Sleep && Now - _wakeAt < 30f, "przebudzenie");
        }
        if (Cur == Stage.Door && GameplayGate.Mode == GameplayMode.Walk && !SceneBeats.HasFired("l13.door_ajar") && Door16Go() != null)
            Place("l13.door_ajar", BeatDirection.Apply(S("b.door_ajar"), new Vector3(-27.65f, 13f, -74.81f)));
        if (SmallFigureCreated) Place("l13.small_figure", S("s.small_figure"));
        if (!SceneBeats.HasFired("l13.zoom") && !Console.Active && SceneKind.IsSeventeenthLocation)
        {
            float fov = 70f;
            try { var cam = FrameProbe.PlayerCamera(); if (cam != null) fov = cam.fieldOfView; } catch { }
            if (fov < 45f) Place("l13.zoom", S("s.zoom"));
        }
    }

    private float _enterAt = -1f, _coreAt = -1f, _coreInSince = -1f, _exitAt = -1f, _wakeAt = -1f;
    private bool _consoleOn;

    private string DrawingNoticed(GameObject d, Vector3 feet)
    {
        Vector3 at;
        try { at = d.transform.position; } catch { return null; }
        float dist = Flat(at, feet);
        if (Console.Fails >= 2 && dist < 12f) return "po drugim nieudanym logowaniu gra każe się rozejrzeć";
        if (dist > 7f) return null;
        var cam = FrameProbe.PlayerCamera();
        var b = FrameProbe.RendererBounds(d);
        if (cam == null || !b.HasValue) return null;
        var r = FrameProbe.Measure(cam, b.Value, d);
        if (r.Valid && r.InFrustum && r.Angle < 35f && r.Visible >= 0.5f && r.Height >= 0.01f) return "w kadrze, reguła płaskiej rzeczy";
        if (feet.y > 12.4f)
        {
            try { if (FrameProbe.ClearLine(cam.transform.position, b.Value.center + Vector3.up * 0.05f, d)) return "na podeście albo rampie, wolny promień od oka"; } catch { }
        }
        return null;
    }

    private static GameWayGoal Wait(string key, string text)
    {
        var feet = WorldRefs.FeetOrZero;
        float yaw = Look.Yaw * Mathf.Deg2Rad;
        var look = feet + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 3f + Vector3.up * 1.5f;
        return new GameWayGoal { Key = key, Point = feet, Radius = 5f, LookAt = look, ArrivedText = text };
    }

    private GameWayGoal ZoneGoal(string key, string rel, Vector3 point)
    {
        if (!O.ZoneArmed(rel)) return null;
        Collider zone = null;
        try { zone = O.Go(rel)?.GetComponent<Collider>(); } catch { }
        if (zone == null) return null;
        return new GameWayGoal { Key = key, Point = point, Zone = zone, ArrivedText = S("way.arrived_zone") };
    }

    private Target FindByGo(GameObject go)
    {
        if (go == null) return null;
        Targets.RefreshNow();
        foreach (var t in Targets.All)
        {
            try
            {
                if (t.Kind != TargetKind.Interactive) continue;
                if ((t.Go != null && t.Go.Pointer == go.Pointer) || (t.Oi != null && t.Oi.gameObject.Pointer == go.Pointer)) return t;
            }
            catch { }
        }
        return null;
    }

    private GameWayGoal MitaGoal(string key)
    {
        var b = MitaGo();
        if (b == null || _talkThing == null || !_talkThing.Usable) return Wait("l13:way:wait_talk", S("way.wait_talk"));
        var feet = WorldRefs.FeetOrZero;
        Vector3 p;
        try { p = b.transform.position; } catch { return null; }
        var d = new Vector3(feet.x - p.x, 0f, feet.z - p.z);
        if (d.sqrMagnitude < 0.01f) d = Vector3.back;
        d.Normalize();
        var stand = new Vector3(p.x + d.x * 0.85f, feet.y, p.z + d.z * 0.85f);
        return new GameWayGoal { Key = key, Point = stand, Radius = 0.45f, LookAt = p + Vector3.up * 1.3f, Use = () => _talkThing, ArrivedText = S("way.arrived_mita") };
    }

    public GameWayGoal GameWay(string room)
    {
        if (ChoiceReader.Open || Console.Active) return null;
        switch (Cur)
        {
            case Stage.Enter:
            case Stage.Sleep:
            case Stage.MitaExit:
                return Wait("l13:way:wait_game", S("way.wait_game"));
            case Stage.Talk1:
                return MitaGoal("l13:way:talk1");
            case Stage.CoreEnter:
                return ZoneGoal("l13:way:core", CoreEnter, new Vector3(-27.67f, 12f, -68.48f));
            case Stage.Activation:
                return ZoneGoal("l13:way:ramp", CoreActivation, new Vector3(-27.67f, 12.6f, -64.07f));
            case Stage.Console:
                if (!Usable(Pc)) return Wait("l13:way:wait_game", S("way.wait_game"));
                return new GameWayGoal
                {
                    Key = "l13:way:pc",
                    Point = new Vector3(-27.74f, 13.03f, -60.8f),
                    Radius = 0.4f,
                    LookAt = new Vector3(-27.73f, 14.38f, -59.78f),
                    Use = () => FindByGo(O.Go(Pc)),
                    ArrivedText = S("way.arrived_pc"),
                };
            case Stage.Index:
                return ZoneGoal("l13:way:index", IndexNear, new Vector3(-27.67f, 12f, -70.87f));
            case Stage.Talk2:
                return MitaGoal("l13:way:talk2");
            case Stage.Sofa:
                return new GameWayGoal
                {
                    Key = "l13:way:sofa",
                    Point = new Vector3(-28.6f, 12f, -72.6f),
                    Radius = 0.45f,
                    LookAt = new Vector3(-29.61f, 12.6f, -73.21f),
                    Use = () => FindByGo(O.Go(Sofa)),
                    ArrivedText = S("way.arrived_sofa"),
                };
            case Stage.Door:
            {
                var door = Door16Go();
                if (door == null) return Wait("l13:way:wait_game", S("way.wait_game"));
                return new GameWayGoal
                {
                    Key = "l13:way:door16",
                    Point = new Vector3(-27.65f, 12f, -74.1f),
                    Radius = 0.4f,
                    LookAt = new Vector3(-27.16f, 13.1f, -74.86f),
                    Use = () => Targets.All.FirstOrDefault(t => t.Key == "l13:door16"),
                    ArrivedText = S("way.arrived_door"),
                };
            }
        }
        return null;
    }

    public string F1Lead() => null;

    private readonly List<(string Text, bool Important, float FlushAfter)> _vis = new();
    private float _visAt = -1f;

    public string LinePrefix(Dialogue_3DText d, int index)
    {
        if (_vis.Count == 0) return null;
        string s = string.Join(" ", _vis.Select(v => v.Text));
        ModLog.Line("L13-VIS", $"obraz przed kwestią [{index}]: {s}");
        _vis.Clear();
        _visAt = -1f;
        return s;
    }

    private void FlushVisual()
    {
        if (_vis.Count == 0) return;
        float wait = _vis.Min(v => v.FlushAfter);
        if (Now - _visAt < wait) return;
        bool imp = _vis.Any(v => v.Important);
        string text = string.Join(" ", _vis.Select(v => v.Text));
        _vis.Clear();
        _visAt = -1f;
        Speech.Track(text);
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: imp ? -1 : 1, important: imp);
    }

    public void TickBeats()
    {
        StageTick();
        BeatsTick();
        Console.Watch();
        FlushVisual();
    }
}
#endif
