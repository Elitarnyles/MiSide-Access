#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using GameScene17 = Il2Cpp.Location15;

namespace MiSideAccess.Scenes.Location15;

internal sealed partial class Location15Profile
{
    internal enum Stage { Cage = 1, Murder = 2, Bedroom = 3, Core = 4, Day = 5, Exit = 6 }

    internal Stage Cur { get; private set; } = Stage.Cage;
    private float _stageAt;

    private Stage ComputeStage()
    {
        for (int n = 6; n >= 1; n--) if (QuestActive(n)) return (Stage)n;
        return Cur;
    }

    private void StageTick()
    {
        var s = ComputeStage();
        if (s == Cur) return;
        ModLog.Line("L17-STAGE", FormattableString.Invariant($"{Cur} -> {s} po {Now - _stageAt:F1} s"));
        Cur = s;
        _stageAt = Now;
        Targets.MarkDirty("część sceny");
        try { Walk.GameWay.Reset(); } catch { }
        try { PathPlanner.Bump("część sceny", clearMarks: true); } catch { }
        OnStage(s);
    }

    private readonly HashSet<string> _shots = new(StringComparer.Ordinal);
    private float _frontAutoAt = -1f;
    private bool _sightBack, _resumed;
    private bool _enterLogged, _bodySeen, _lookBodyArmed, _exitRoomArmed, _closeDoorArmed, _faceDone, _knifeDone, _warnLever, _warnExit, _followSaid;
    private float _openAt = -1f, _throwAt = -1f, _bodyAt = -1f, _takeAt = -1f, _doorAt = -1f, _faceAt = -1f, _lookArmedAt = -1f;
    private int _openCount;
    private string _clipWas;
    private UnityEngine.UI.Text _ringTx;
    private float _cageMitaAt = -1f, _coreDownAt = -1f, _coreThrowAt = -1f, _lastLineAt = -1f;
    private bool _furnitureMoved;

    internal bool LyingAfterThrow { get; private set; }

    internal bool KeyMomentBusy => SceneBeats.KeyMomentUnheard();

    internal int KeySteps { get; private set; }

    private void BeatsReset()
    {
        Cur = Stage.Cage;
        _stageAt = Now;
        _shots.Clear();
        _enterLogged = _bodySeen = _lookBodyArmed = _exitRoomArmed = _closeDoorArmed = _faceDone = _knifeDone = _warnLever = _warnExit = _followSaid = false;
        _openAt = _throwAt = _bodyAt = _takeAt = _doorAt = _faceAt = _lookArmedAt = -1f;
        _openCount = 0;
        _frontAutoAt = -1f;
        _sightBack = _resumed = false;
        _clipWas = null;
        _ringTx = null;
        _faceMesh0 = IntPtr.Zero;
        LyingAfterThrow = false;
        KeySteps = 0;
        _loc17 = null;
        _cageMitaAt = _coreDownAt = _coreThrowAt = _lastLineAt = -1f;
        _furnitureMoved = _endSaid = false;
    }

    private static string Dir(string text, GameObject go)
    {
        try { return go != null ? BeatDirection.Apply(text, go.transform.position) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    internal void Shot(string name)
    {
        if (!_shots.Add(name)) return;
        FrameProbe.Shot(name);
    }

    internal bool Weight(string id, string text, Func<bool> valid, string shot = null, int maxReturns = 1, bool preempt = false, bool keyMoment = false, bool cue = true)
    {
        if (!SceneBeats.Important(id, text, valid: valid, maxReturns: maxReturns, preempt: preempt, keyMoment: keyMoment, explain: false, cue: cue)) return false;
        if (keyMoment) { KeySteps++; ModLog.Line("L17-KM", $"{id}: kluczowa chwila ({KeySteps})"); }
        if (shot != null) Shot(shot);
        return true;
    }

    internal static void Once(string id, string text) => SceneBeats.Once(id, text, maxReturns: 1);

    private void OnStage(Stage s)
    {
        switch (s)
        {
            case Stage.Murder:
                Weight("l17.unlock", S("b.unlock"), () => Cur == Stage.Murder && Now - _stageAt < 20f, "klatka-otwarta");
                CharacterSight.Mute(_mita.Key, true, "część z kluczową chwilą w łazience");
                break;

            case Stage.Bedroom:
                if (_lookBodyArmed)
                {
                    _lookBodyArmed = false;
                    ModLog.Line("L17-BEAT", FormattableString.Invariant($"gra zareagowała na spojrzenie po {Now - _lookArmedAt:F1} s (wejście w następną część)"));
                    Weight("l17.vanish", S("b.vanish"), () => Now - _stageAt < 15f, "znika");
                }
                break;

            case Stage.Day:
                DaySay();
                CacheRing();
                CharacterSight.Mute(_mita.Key, true, "części opisane zdaniami profilu");
                break;

            case Stage.Exit:
                _doorAt = -1f;
                break;
        }
    }

    public void TickBeats()
    {
        MiSideAccess.Scenes.Location6.Location6Keypad.Tick(this);
        StageTick();
        AsideTick();
        string clip = PlayerClip();
        if (clip != _clipWas)
        {
            if (clip != null) ModLog.Line("L17-CLIP", $"klip gracza: {clip}");
            OnClip(clip);
            _clipWas = clip;
        }
        if (!_enterLogged)
        {
            _enterLogged = true;
            ModLog.Line("L17", $"wejście: {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}, etap {SceneKind.EntryLevel}, część {Cur}");
            if (Cur == Stage.Cage) Weight("l17.wake", S("b.wake"), () => Cur == Stage.Cage, "klatka-start");
            if (Cur == Stage.Core)
            {
                _resumed = true;
                ModLog.Line("L17", "Kontynuuj z cichego zapisu: część 4 bez konsoli, cel przed rdzeniem");
                Weight("l17.resume", S("b.resume"), () => Cur == Stage.Core, "powrot-rdzen");
            }
        }
        switch (Cur)
        {
            case Stage.Cage:
                CageTick();
                break;
            case Stage.Murder: MurderTick(clip); break;
            case Stage.Bedroom: BedroomTick(clip); break;
            case Stage.Core: CoreTick(); break;
            case Stage.Day: DayTick(clip); break;
            case Stage.Exit: ExitTick(); break;
        }
        if (Cur >= Stage.Bedroom && Cur <= Stage.Core && Following && !_followSaid) { _followSaid = true; Once("l17.follow", S("s.follow")); }
        if (Cur == Stage.Core) Console.Watch();
        if (_coreThrowAt >= 0f && Now - _coreThrowAt >= 5.9f && !SceneBeats.HasFired("l17.day")) DaySay();
        if (_takeAt >= 0f && Now - _takeAt >= 5.7f)
        {
            _takeAt = -1f;
            Weight("l17.paper", S("b.paper"), () => Cur <= Stage.Core && !Console.Active, "kartka");
        }
    }

    private void DaySay()
    {
        float at = Now;
        Weight("l17.day", S("b.day"), () => Now - at < 30f, "dzien");
    }

    private void OnClip(string clip)
    {
        if (clip == null) return;
        if (clip.Contains("OpenDoor") && !clip.Contains("Exit") && Cur == Stage.Murder)
        {
            _openCount++;
            _openAt = Now;
            ModLog.Line("L17-BEAT", $"drzwi łazienki otwierane ({_openCount}. raz)");
        }
        if (clip.Contains("ThrowHead")) { _throwAt = Now; ModLog.Line("L17-BEAT", "rzut (animacja gracza)"); }
        if (clip.Contains("TakeMita")) Once("l17.hands", S("s.hands"));
        if (clip.Contains("TakeItems"))
        {
            _takeAt = Now;
            ModLog.Line("L17-BEAT", "branie pierścienia i kartki (animacja gracza)");
            float at = Now;
            Weight("l17.ring_on", S("b.ring_on"), () => Now - at < 12f, "pierscien-na-palcu");
        }
        if (clip.Contains("HelpMita")) Once("l17.help", S("s.help"));
        if (clip.Contains("StartHug") && Cur == Stage.Exit) { Once("l17.hug", S("b.hug")); Shot("uscisk"); }
        if (clip.Contains("OpenExitDoor")) { _doorAt = Now; ModLog.Line("L17-BEAT", $"drzwi wejściowe otwierane (część {Cur})"); }
        if (clip.Contains("Throw") && !clip.Contains("Head") && Cur == Stage.Core)
        {
            _coreThrowAt = Now;
            Weight("l17.throw", S("b.throw"), () => Now - _coreThrowAt < 11.5f, "rzut-rdzen", preempt: true);
        }
        if (clip == "Player Look" && Cur == Stage.Day) RingSay();
    }

    private void CageTick()
    {
        if (Now - SceneKind.LocationSince > 14.6f) Once("l17.lights", S("s.lights"));
        string mc = MitaClip() ?? string.Empty;
        if (_cageMitaAt < 0f && mc.Contains("StayToCage")) _cageMitaAt = Now;
        if (_cageMitaAt >= 0f && Now - _cageMitaAt >= 1.8f) SceneBeats.Once("l17.cage_mita", S("s.cage_mita"), valid: () => Cur == Stage.Cage, maxReturns: 1);
        if (mc.Contains("OpenCage"))
        {
            float at = Now;
            Weight("l17.lock", S("b.lock"), () => Now - at < 10f, "klodka");
        }
    }

    private void MurderTick(string clip)
    {
        if (_openCount == 0 && !SceneBeats.HasFired("l17.red") && RoomOf(WorldRefs.FeetOrZero) == "salon")
        {
            var door = Go(H + "DoorPhysic Bedroom-Toilet");
            if (ClipOf(door)?.Contains("Kick") == true)
                Weight("l17.red", Dir(S("b.red"), door), () => Cur == Stage.Murder && _openCount == 0, "salon-czerwony");
        }
        LyingAfterThrow = _throwAt >= 0f && !_bodySeen && Now - _throwAt < 10f;
        if (_openCount == 1 && _openAt >= 0f)
        {
            float t = Now - _openAt;
            if (t >= 0.6f) Shot("lazienka-0.6");
            if (t >= 1.2f) Weight("l17.bath1", S("km.bath1"), () => _throwAt < 0f || Now - _throwAt < 30f, "lazienka-krok1", preempt: true, keyMoment: true);
            if (t >= 2.4f) Shot("lazienka-2.4");
        }
        if (_throwAt >= 0f)
        {
            float t = Now - _throwAt;
            bool ready = SceneBeats.IsHeard("l17.bath1") && Speech.RawQuietAt <= Speech.Clock + 0.25;
            if (t >= 1.15f && (ready || t >= 8f)) Weight("l17.bath2", S("km.bath2"), () => Now - _throwAt < 40f, "lazienka-krok2", keyMoment: true, cue: false);
            if (t >= 1.6f) Shot("lazienka-rzut-1.6");
        }
        var body = InQuest(2, "Mita OnlyBody");
        if (!_bodySeen && On(body)) { _bodySeen = true; _bodyAt = Now; ModLog.Line("L17-BEAT", "ciało wypada z łazienki (obiekt włączony)"); }
        if (_bodyAt >= 0f && Now - _bodyAt >= 0.95f)
        {
            bool censor = CensorView.Covered(body);
            Weight("l17.bath3", S(censor ? "km.bath3_censor" : "km.bath3"), () => Now - _bodyAt < 30f, "lazienka-krok3", keyMoment: true, cue: false);
            if (Now - _bodyAt >= 2.5f) Shot("lazienka-cialo-2.5");
        }
        var look = InQuest(2, "Trigger LookBody");
        bool armed = LookArmed(look);
        if (armed && !_lookBodyArmed) { _lookBodyArmed = true; _lookArmedAt = Now; ModLog.Line("L17-BEAT", "gra czeka na spojrzenie na ciało"); Targets.MarkDirty("spojrzenie"); }
        if (_lookBodyArmed && !armed && Now - _lookArmedAt > 0.2f)
        {
            _lookBodyArmed = false;
            ModLog.Line("L17-BEAT", FormattableString.Invariant($"gra zareagowała na spojrzenie po {Now - _lookArmedAt:F1} s"));
            Weight("l17.vanish", S("b.vanish"), () => Cur == Stage.Murder, "znika");
        }
        if (armed && Now - _lookArmedAt > 8f && !Locomotion.Active && !Speech.ProtectedBusy()) Once("l17.look_wait", S("s.look_wait"));
    }

    internal static bool LookArmed(GameObject go)
    {
        if (go == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            var me = go.GetComponent<Trigger_MouseEvent>();
            return me != null && me.enabled;
        }
        catch { return false; }
    }

    private static Vector3? BoxCenter(GameObject go)
    {
        try { var c = go.GetComponent<Collider>(); return c != null ? c.bounds.center : go.transform.position; } catch { return null; }
    }

    private void BedroomTick(string clip)
    {
        if (!SceneBeats.HasFired("l17.bedroom") && MitaGo() != null && RoomOf(WorldRefs.FeetOrZero) == "sypialnia")
            Weight("l17.bedroom", S("b.bedroom_mita"), () => Cur == Stage.Bedroom, "sypialnia-mita");
        if (!_sightBack && (SceneBeats.IsHeard("l17.bedroom") || Now - _stageAt > 40f)) { _sightBack = true; CharacterSight.Mute(_mita.Key, false, "po zdaniu o postaci w sypialni"); }
        string mc = MitaClip() ?? string.Empty;
        if (mc.Contains("ShowItems") || mc.Contains("Show")) Once("l17.items", S("b.items"));
    }

    private const string CoreBody = CoreRoom + "/Core/CoreCraneBase/CoreCrane/Core/Mita Core/Mita Core";

    private void CoreTick()
    {
        if (_resumed) return;
        var exitRoom = InQuest(4, "TriggerExit Room");
        bool er = Armed(exitRoom);
        if (er) _exitRoomArmed = true;
        else if (_exitRoomArmed) { _exitRoomArmed = false; _frontAutoAt = Now; Weight("l17.front_auto", Dir(S("b.front_auto"), Go(FrontLeaf)), () => Cur == Stage.Core && Now - _frontAutoAt < 15f, "przedsionek"); }
        var close = InQuest(4, "TriggerCloseDoor");
        bool cd = Armed(close);
        if (cd) _closeDoorArmed = true;
        else if (_closeDoorArmed)
        {
            _closeDoorArmed = false;
            float at = Now;
            Weight("l17.core_wake", Dir(S("b.core_wake"), Go(FrontLeaf)), () => Cur == Stage.Core && Now - at < 8f, "rdzen-budzi");
        }
        if (!SceneBeats.HasFired("l17.core_down"))
        {
            var core = Go(CoreBody);
            if (_coreDownAt < 0f && ClipOf(core)?.Contains("MitaCore Down") == true) _coreDownAt = Now;
            if (_coreDownAt >= 0f && _coreThrowAt < 0f && Now - _coreDownAt >= 0.7f)
                Weight("l17.core_down", Dir(S("b.core_down"), core), () => Cur == Stage.Core && _coreThrowAt < 0f, "rdzen-schodzi", maxReturns: 2, preempt: true);
        }
        var lever = Lever();
        if (lever != null && !_warnLever && ConsoleFlashLeft() && ConsoleSeat() == null && !Console.Active)
        {
            try { if (Flat(WorldRefs.FeetOrZero, lever.transform.position) < 2.2f) { _warnLever = true; LeverWarn("zasięg dźwigni"); } } catch { }
        }
        if (PlayerClip()?.Contains("Reset") == true) Once("l17.lever", S("s.lever"));
    }

    internal bool ConsoleFlashLeft()
    {
        var gm = Console.Gm;
        if (gm == null) return false;
        try
        {
            if (!gm.flash) return false;
            var f = gm.folders?[0]?.folders?[3]?.folders?[6];
            return f != null && !f.dontShow;
        }
        catch { return false; }
    }

    internal void LeverWarn(string why)
    {
        if (SceneBeats.HasFired("l17.warn_lever")) return;
        ModLog.Line("L17-BEAT", $"ostrzeżenie przed punktem bez powrotu ({why}): pozycja z pendrive’em na konsoli niewzięta");
        Once("l17.warn_lever", S("s.warn_lever"));
    }

    private void CacheRing()
    {
        try
        {
            var r = InQuest(5, "AnimationRing/Ring");
            if (r == null) return;
            foreach (var tx in r.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (tx == null) continue;
                if (_ringTx == null || tx.gameObject.name.Contains("Version")) _ringTx = tx;
            }
            if (_ringTx != null) ModLog.Line("L17-RING", "komponent napisu na pierścieniu zapamiętany przed animacją");
        }
        catch { }
    }

    private void RingSay()
    {
        string ring = null;
        try
        {
            if (_ringTx == null || !WorldRefs.Alive(_ringTx.transform)) CacheRing();
            if (_ringTx != null) { string s = UI.UiText.Collapse(Location2.Location2Profile.TextOf(_ringTx) ?? string.Empty).Trim(); if (s.Length > 0) ring = s; }
        }
        catch { }
        ModLog.Line("L17-RING", $"napis na pierścieniu: {ring ?? "brak"}");
        Once("l17.ring", ring != null ? F("s.ring", ring) : S("s.ring_plain"));
    }

    private void DayTick(string clip)
    {
        FaceChanged();
        if (!_furnitureMoved && Now - _stageAt > 1f)
        {
            _furnitureMoved = true;
            try { Walk.Furniture.Reset(); } catch { }
            Targets.MarkDirty("meble przestawione na dzień");
        }
        if (!SceneBeats.HasFired("l17.tea") && RoomOf(WorldRefs.FeetOrZero) == "kuchnia")
        {
            string mc = MitaClip() ?? string.Empty;
            if (mc.Contains("Sit") || mc.Contains("Tea") || mc.Contains("Drink")) Once("l17.tea", Dir(S("s.tea"), MitaGo()));
        }
        if (clip == null && !SceneBeats.HasFired("l17.silent") && GameplayGate.Mode == GameplayMode.Walk
            && (SceneBeats.HasFired("l17.ring") || Now - _stageAt > 10f)
            && SaveNotice.LastSilentScene == BuildIndex && SaveNotice.SilentAt > 0f && Now - SaveNotice.SilentAt < 120f)
            Once("l17.silent", S("silent"));
        if (_doorAt >= 0f && Now - _doorAt >= 1.0f) Weight("l17.wall", S("b.wall"), () => Cur == Stage.Day && !ScreenId.Active, "sciana", preempt: true);
        var look = InQuest(5, "Trigger LookOnMita");
        if (LookArmed(look)) Weight("l17.behind", S("b.behind"), () => LookArmed(InQuest(5, "Trigger LookOnMita")), "za-plecami");
        if (ScreenId.Active || ScreenId.Was) ScreenId.Watch();
    }

    private GameScene17 _loc17;

    private GameScene17 Loc17
    {
        get
        {
            if (_loc17 != null && WorldRefs.Alive(_loc17)) return _loc17;
            _loc17 = null;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<GameScene17>())
                    if (c != null && c.gameObject.scene.buildIndex == SceneKind.NineteenthLocationIndex) { _loc17 = c; break; }
            }
            catch { }
            return _loc17;
        }
    }

    private IntPtr _faceMesh0;

    private bool FaceChanged()
    {
        var l = Loc17;
        if (l == null) return false;
        try
        {
            var m = l.rendFace != null ? l.rendFace.sharedMesh : null;
            if (m == null) return false;
            if (_faceMesh0 == IntPtr.Zero) { _faceMesh0 = m.Pointer; ModLog.Line("L17-BEAT", "siatka twarzy postaci zapamiętana przed finałem"); return false; }
            return m.Pointer != _faceMesh0;
        }
        catch { return false; }
    }

    private void ExitTick()
    {
        if (_doorAt >= 0f && Now - _doorAt >= 1.0f) Weight("l17.white", S("b.white"), () => Cur == Stage.Exit && Now - _doorAt < 30f, "biale-swiatlo");
        var fd = FrontDoor();
        if (fd != null && !_warnExit)
        {
            try { if (Flat(WorldRefs.FeetOrZero, fd.transform.position) < 2.2f) { _warnExit = true; ExitWarn("zasięg drzwi wejściowych"); } } catch { }
        }
        if (!_faceDone && FaceChanged())
        {
            _faceDone = true;
            _faceAt = Now;
            ModLog.Line("L17-BEAT", "twarz postaci podmieniona (metoda gry)");
        }
        if (_faceAt >= 0f)
        {
            float t = Now - _faceAt;
            if (t >= 0.15f) Weight("l17.face1", S("km.face1"), () => Cur == Stage.Exit, "twarz-krok1", preempt: true, keyMoment: true);
            if (t >= 0.5f) Shot("twarz-0.5");
            if (t >= 1.0f && !_knifeDone) { _knifeDone = true; Weight("l17.face2", S("km.face2"), () => Cur == Stage.Exit, "noz", keyMoment: true, cue: false); }
            if (t >= 2.5f) Shot("twarz-2.5");
        }
        if (!_endSaid && _lastLineAt >= 0f && (Now - _lastLineAt >= 3.4f || ClipOf(Go(FrontLeaf))?.Contains("CloseEnding") == true)) OnLastLine();
    }

    internal void ExitWarn(string why)
    {
        var left = new List<string>();
        if (Location14.Location14Profile.CollectibleLeft(Go(Flash))) left.Add(S("s.warn_flash"));
        if (Location14.Location14Profile.CollectibleLeft(Go(Cartridge))) left.Add(S("s.warn_cart"));
        if (left.Count == 0) return;
        ModLog.Line("L17-BEAT", $"ostrzeżenie przed punktem bez powrotu ({why}): rzeczy nieobowiązkowe {left.Count}");
        Once("l17.warn_exit", F("s.warn_exit", string.Join(S("s.and"), left)));
    }

    public string LinePrefix(Dialogue_3DText d, int index)
    {
        if (Cur != Stage.Exit) return null;
        if (index == 144 && SceneBeats.Important("l17.watch", S("b.watch"), valid: () => Cur == Stage.Exit, speak: false, maxReturns: 1, explain: false)) { Shot("stoper"); return SceneBeats.LastImportantText; }
        if (index == 156 && SceneBeats.Important("l17.scratch", S("b.scratch"), valid: () => Cur == Stage.Exit, speak: false, maxReturns: 1, explain: false)) { Shot("drapanie"); return SceneBeats.LastImportantText; }
        if (index == 158 && SceneBeats.Important("l17.red_end", S("b.red_end"), valid: () => Cur == Stage.Exit, speak: false, maxReturns: 1, explain: false, cue: false)) { Shot("czerwony-salon"); return SceneBeats.LastImportantText; }
        if (index == 190) Shot("ostatnia-kwestia");
        return null;
    }

    private bool _endSaid;

    private void OnLine(int scene, int index, int theme, bool background)
    {
        if (scene != BuildIndex) return;
        if (index == 21 || index == 26 || index == 50 || index == 116 || index == 144 || index == 156 || index == 158 || index == 161 || index == 190) ModLog.Line("L17-LINE", $"wiersz [{index}]");
        if (index == 190 && Cur == Stage.Exit) _lastLineAt = Now;
    }

    private void OnLastLine()
    {
        if (_endSaid) return;
        _endSaid = true;
        Weight("l17.white_end", S("b.white_end"), null, "bialy-ekran");
    }

    private static GameWayGoal Wait(string key, string text)
    {
        var feet = WorldRefs.FeetOrZero;
        float yaw = Look.Yaw * Mathf.Deg2Rad;
        var look = feet + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 3f + Vector3.up * 1.5f;
        return new GameWayGoal { Key = key, Point = feet, Radius = 5f, LookAt = look, ArrivedText = text };
    }

    private static GameWayGoal LookGoal(string key, GameObject box)
    {
        var c = BoxCenter(box);
        if (!c.HasValue) return null;
        var feet = WorldRefs.FeetOrZero;
        return new GameWayGoal { Key = key, Point = feet, Radius = 5f, LookAt = c.Value, ArrivedText = S("way.arrived_look") };
    }

    private GameWayGoal ZoneGoal(string key, GameObject zone, Vector3 point)
    {
        if (!Armed(zone)) return null;
        Collider c = null;
        try { c = zone.GetComponent<Collider>(); } catch { }
        if (c == null) return null;
        return new GameWayGoal { Key = key, Point = point, Zone = c, ArrivedText = S("way.arrived_zone") };
    }

    private GameWayGoal DoorGoal(DoorDef door, string from) => new()
    {
        Key = "l17:way:door:" + door.PathSuffix,
        Point = door.ApproachPoint(from),
        Radius = 0.3f,
        Door = door,
        LookAt = door.Center + Vector3.up * 1.2f,
        ArrivedText = S("way.arrived_door"),
    };

    internal Target FindByGo(GameObject go)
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

    private GameWayGoal ThingGoal(string key, GameObject thing, Vector3 point, float radius = 0.4f)
    {
        if (thing == null) return null;
        Vector3 look;
        try { look = thing.transform.position; } catch { return null; }
        return new GameWayGoal { Key = key, Point = point, Radius = radius, LookAt = look, Use = () => FindByGo(thing), ArrivedText = S("way.arrived_thing") };
    }

    private GameWayGoal HouseRoute(string room, string targetRoom)
    {
        if (room == targetRoom) return null;
        if (room == "sypialnia") return DoorGoal(DMainBedroom, "sypialnia");
        if (room == "kuchnia") return DoorGoal(DMainKitchen, "kuchnia");
        if (room == "łazienka") return DoorGoal(DToiletMain, "łazienka");
        if (room == "salon")
        {
            if (targetRoom == "sypialnia" || targetRoom == "dol" || targetRoom == "schody") return DoorGoal(DMainBedroom, "salon");
            if (targetRoom == "kuchnia") return DoorGoal(DMainKitchen, "salon");
            if (targetRoom == "łazienka") return DoorGoal(DToiletMain, "salon");
        }
        return null;
    }

    public GameWayGoal GameWay(string room)
    {
        if (ChoiceReader.Open || Console.Active || ScreenId.Active) return null;
        var feet = WorldRefs.FeetOrZero;
        room ??= RoomOf(feet);
        GameWayGoal g = null;
        switch (Cur)
        {
            case Stage.Cage:
                return Wait("l17:way:wait", KeyHintWatcher.VisibleHint() != null ? S("way.wait_key") : S("way.wait_game"));
            case Stage.Murder:
            {
                if (GameplayGate.Mode != GameplayMode.Walk) return Wait("l17:way:wait", S("way.wait_game"));
                var lookBody = InQuest(2, "Trigger LookBody");
                if (LookArmed(lookBody)) return LookGoal("l17:way:look_body", lookBody);
                if (room == RoomCage)
                    return new GameWayGoal { Key = "l17:way:cage", Point = DCage.ApproachPoint(RoomCage), Radius = 0.3f, Door = DCage, LookAt = DCage.Center + Vector3.up * 1.0f, ArrivedText = S("way.arrived_cage") };
                var just = InQuest(2, "Trigger JustOpen");
                if (Armed(just)) return ZoneGoal("l17:way:just_open", just, new Vector3(-3.7f, 0f, 0.69f));
                if (room == "dol" || room == "schody")
                    return ZoneGoal("l17:way:stairs", InQuest(2, "Trigger ExitBasement"), new Vector3(11.18f, 0f, -7.3f)) ?? new GameWayGoal { Key = "l17:way:stairs_top", Point = new Vector3(11.25f, 0f, -8.9f), Radius = 0.4f, ArrivedText = S("way.arrived_zone") };
                g = HouseRoute(room, "salon");
                if (g != null) return g;
                return ZoneGoal("l17:way:bath", InQuest(2, "Trigger Toilet Hello"), new Vector3(-3.4f, 0f, 0.69f)) ?? Wait("l17:way:wait", S("way.wait_game"));
            }
            case Stage.Bedroom:
            {
                if (GameplayGate.Mode != GameplayMode.Walk) return Wait("l17:way:wait", KeyHintWatcher.VisibleHint() != null ? S("way.wait_key") : S("way.wait_game"));
                var near = InQuest(3, "Trigger NearMita");
                var enter = InQuest(3, "Trigger Enter");
                if (Armed(near)) return HouseRoute(room, "sypialnia") ?? ZoneGoal("l17:way:near", near, new Vector3(10.0f, 0f, -2.6f));
                if (Armed(enter)) return HouseRoute(room, "sypialnia") ?? ZoneGoal("l17:way:enter", enter, new Vector3(7.63f, 0f, -3.31f));
                return Wait("l17:way:wait", S("way.wait_game"));
            }
            case Stage.Core:
            {
                if (GameplayGate.Mode != GameplayMode.Walk) return Wait("l17:way:wait", KeyHintWatcher.VisibleHint() != null ? S("way.wait_key") : S("way.wait_game"));
                if (_resumed)
                {
                    var thr0 = InQuest(4, "Animation MitaCore/Trigger Throw");
                    return Armed(thr0) ? ZoneGoal("l17:way:throw", thr0, new Vector3(0.53f, 0.6f, 15.82f)) : Wait("l17:way:wait", S("way.wait_game"));
                }
                var exitRoom = InQuest(4, "TriggerExit Room");
                if (Armed(exitRoom)) return HouseRoute(room, "salon") ?? ZoneGoal("l17:way:exit_room", exitRoom, new Vector3(2.66f, 0f, -1.56f));
                if (_frontAutoAt > 0f && Now - _frontAutoAt < 2.5f) return Wait("l17:way:wait", S("way.wait_game"));
                foreach (var (name, pt) in new[] { ("TriggerMita - GoSit", new Vector3(0.49f, 0f, 6.69f)), ("TriggerHint", new Vector3(0.49f, 0f, 8.96f)), ("TriggerCloseDoor", new Vector3(0.49f, 0.6f, 15.3f)) })
                {
                    var z = InQuest(4, name);
                    if (Armed(z)) return ZoneGoal("l17:way:" + name, z, pt);
                }
                var seat = ConsoleSeat();
                if (seat != null) return ThingGoal("l17:way:console", seat.gameObject, new Vector3(0.44f, 1.03f, 19.0f));
                var lever = Lever();
                if (lever != null)
                {
                    if (ConsoleFlashLeft()) LeverWarn("Dalsza droga do dźwigni");
                    return ThingGoal("l17:way:lever", lever, new Vector3(3.09f, 1.0f, 18.42f));
                }
                var thr = InQuest(4, "Animation MitaCore/Trigger Throw");
                if (Armed(thr)) return ZoneGoal("l17:way:throw", thr, new Vector3(0.53f, 0.6f, 15.82f));
                return Wait("l17:way:wait", S("way.wait_game"));
            }
            case Stage.Day:
            {
                if (GameplayGate.Mode != GameplayMode.Walk) return Wait("l17:way:wait", KeyHintWatcher.VisibleHint() != null ? S("way.wait_key") : S("way.wait_game"));
                var look = InQuest(5, "Trigger LookOnMita");
                if (LookArmed(look)) return LookGoal("l17:way:look_mita", look);
                var kitchen = InQuest(5, "Trigger Enter Kitchen");
                if (Armed(kitchen)) return HouseRoute(room, "kuchnia") ?? ZoneGoal("l17:way:kitchen", kitchen, new Vector3(7.08f, 0f, 2.22f));
                var door = FrontDoor();
                if (door != null) return HouseRoute(room, "salon") ?? ThingGoal("l17:way:front", door, new Vector3(0.55f, 0f, 4.2f));
                var pc = BasementPc();
                if (pc != null)
                {
                    if (room == "salon" || room == "kuchnia" || room == "łazienka") return HouseRoute(room, "sypialnia");
                    return ThingGoal("l17:way:pc", pc, new Vector3(16.3f, -3f, -11.2f), 0.45f);
                }
                return Wait("l17:way:wait", S("way.wait_game"));
            }
            case Stage.Exit:
            {
                if (GameplayGate.Mode != GameplayMode.Walk) return Wait("l17:way:wait", KeyHintWatcher.VisibleHint() != null ? S("way.wait_key") : S("way.wait_game"));
                var lookM = InQuest(6, "Trigger Look On Mita");
                if (LookArmed(lookM)) return LookGoal("l17:way:look_end", lookM);
                var door = FrontDoor();
                if (door != null)
                {
                    if (!_warnExit) { _warnExit = true; ExitWarn("Dalsza droga do drzwi wejściowych"); }
                    if (room == "dol" || room == "schody") return new GameWayGoal { Key = "l17:way:stairs_top", Point = new Vector3(11.25f, 0f, -8.9f), Radius = 0.4f, ArrivedText = S("way.arrived_zone") };
                    return HouseRoute(room, "salon") ?? ThingGoal("l17:way:front_last", door, new Vector3(0.55f, 0f, 4.2f));
                }
                var light = WhiteLightZone();
                if (light != null) return ZoneGoal("l17:way:light", light, new Vector3(0.52f, 0f, 5.52f));
                return Wait("l17:way:wait", S("way.wait_game"));
            }
        }
        return null;
    }

    internal GameObject WhiteLightZone()
    {
        var q = Quest(6);
        if (q == null) return null;
        try
        {
            for (int i = 0; i < q.childCount; i++)
            {
                var c = q.GetChild(i);
                if (c == null || !c.name.StartsWith("Trigger ", StringComparison.Ordinal) || c.name.Contains("Look") || c.name.Contains("Block")) continue;
                if (c.GetComponent<Trigger_Event>() == null) continue;
                var col = c.GetComponent<Collider>();
                if (col != null && col.bounds.center.z > 5.1f) return c.gameObject;
            }
        }
        catch { }
        return null;
    }
}
#endif
