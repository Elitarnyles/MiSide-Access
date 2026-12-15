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

namespace MiSideAccess.Scenes.Location14;

internal sealed partial class Location14Profile
{
    internal enum Stage { House, Phone, Mobile, Kitchen, Dark, Room, Monitor }

    internal Stage Cur { get; private set; } = Stage.House;
    private float _stageAt;

    private Stage ComputeStage()
    {
        if (Active(Q4)) return Stage.Monitor;
        if (Active(Q3)) return Stage.Room;
        if (Active(Q2)) return Stage.Dark;
        if (Active(Q1))
        {
            if (Active(MitaKitchen) || Active(KickCanvas)) return Stage.Kitchen;
            if (Active(MobileBody)) return Stage.Mobile;
            if (O.Exists(Phone) && !Usable(Phone)) return Stage.Phone;
            if (!O.Exists(Phone)) return Stage.Kitchen;
            return Stage.House;
        }
        return Cur;
    }

    private void StageTick()
    {
        var s = ComputeStage();
        if (s == Cur) return;
        ModLog.Line("L16-STAGE", FormattableString.Invariant($"{Cur} -> {s} po {Now - _stageAt:F1} s"));
        Cur = s;
        _stageAt = Now;
        Targets.MarkDirty("etap sceny");
        try { Walk.GameWay.Reset(); } catch { }
        try { PathPlanner.Bump("etap sceny", clearMarks: true); } catch { }
    }

    private void BeatsReset()
    {
        Cur = Stage.House;
        _stageAt = Now;
        _ringTx = null;
        _ringFindAt = -1f;
        _lookSaid = false;
        _grabAt = _creepyAt = _kickAt = -1f;
        _enterLogged = false;
        _shots.Clear();
    }

    private readonly HashSet<string> _shots = new(StringComparer.Ordinal);

    internal void Shot(string name)
    {
        if (!_shots.Add(name)) return;
        FrameProbe.Shot(name);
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
            ModLog.Line("L16-VIEW", $"{tag}: {(ok ? "W KADRZE" : "poza kadrem")}; {r}");
        }
        return ok;
    }

    internal bool Weight(string id, string text, Func<bool> valid, string shot = null, int maxReturns = 1, bool preempt = false, bool keyMoment = false, bool explain = false)
    {
        if (!SceneBeats.Important(id, text, valid: valid, maxReturns: maxReturns, preempt: preempt, keyMoment: keyMoment, explain: explain)) return false;
        if (shot != null) Shot(shot);
        return true;
    }

    internal static void Once(string id, string text) => SceneBeats.Once(id, text, maxReturns: 1);

    private UnityEngine.UI.Text _ringTx;
    private float _ringFindAt = -1f;
    private bool _lookSaid;

    private string RingText()
    {
        try
        {
            if (_ringTx == null || !WorldRefs.Alive(_ringTx.transform)) _ringTx = O.Go(Q1 + "/AnimationRing/Ring/Canvas/Panel/VersionNow/Text")?.GetComponent<UnityEngine.UI.Text>();
            if (_ringTx == null) return null;
            string s = UI.UiText.Collapse(Location2.Location2Profile.TextOf(_ringTx) ?? string.Empty).Trim();
            return s.Length > 0 ? s : null;
        }
        catch { return null; }
    }

    private void RingTick(string clip)
    {
        if (_lookSaid || Cur != Stage.House) return;
        if ((_ringTx == null || !WorldRefs.Alive(_ringTx.transform)) && Now - _ringFindAt > 0.5f)
        {
            _ringFindAt = Now;
            try { _ringTx = O.Go(Q1 + "/AnimationRing/Ring/Canvas/Panel/VersionNow/Text")?.GetComponent<UnityEngine.UI.Text>(); } catch { _ringTx = null; }
            if (_ringTx != null) ModLog.Line("L16-RING", "komponent napisu na pierścieniu zapamiętany przed animacją");
        }
        if (clip == null || !clip.Contains("Look")) return;
        _lookSaid = true;
        string ring = RingText();
        ModLog.Line("L16-RING", $"napis na pierścieniu: {ring ?? "brak"}");
        SceneBeats.Once("l16.look", ring != null ? F("s.ring", ring) : S("s.ring_plain"), maxReturns: 1);
    }

    private float _grabAt = -1f, _creepyAt = -1f, _kickAt = -1f;
    private bool _enterLogged;

    private const float KitchenDoorZ = -83.3f;

    public void TickBeats()
    {
        StageTick();
        string clip = PlayerClip();
        if (!_enterLogged)
        {
            _enterLogged = true;
            ModLog.Line("L16", $"wejście: {(SceneKind.Entry == LocationEntry.Chain ? "łańcuch" : "menu")}, etap {SceneKind.EntryLevel}, etap sceny {Cur}");
        }
        if ((SceneKind.Entry == LocationEntry.Chain || SceneKind.FromPreviousScene) && clip != null && clip.Contains("Player Open"))
            Once("l16.enter", S("b.enter"));
        if (!_foreignSet && SceneKind.LoadedGameplayScenes > 1)
        {
            _foreignSet = true;
            PathPlanner.IgnoreForeignScenes = true;
            try { PathPlanner.Reset(); } catch { }
            ModLog.Line("L16", "inna scena rozgrywki wczytana obok: jej zderzacze nie zasłaniają drogi");
        }
        switch (Cur)
        {
            case Stage.House: HouseTick(clip); break;
            case Stage.Phone:
                SceneBeats.Once("l16.phone_take", S("s.phone_take"), valid: () => Cur == Stage.Phone, maxReturns: 1);
                break;
            case Stage.Mobile:
                Weight("l16.phone", S("b.phone"), () => Cur == Stage.Mobile, "telefon");
                break;
            case Stage.Kitchen: KitchenTick(); break;
            case Stage.Dark:
                if (_kickAt < 0f) _kickAt = Now;
                Weight("l16.kick", S("b.kick"), KickValid, "cios", preempt: true);
                break;
            case Stage.Room: Days.Tick(); break;
            case Stage.Monitor: Monitor.Watch(); break;
        }
        if (Cur == Stage.Room) Pc.Watch();
    }

    private void HouseTick(string clip)
    {
        RingTick(clip);
        if (GameplayGate.Mode == GameplayMode.Walk)
        {
            if (_walkSince < 0f) _walkSince = Now;
            bool waiting = SceneLoadedIndex(SceneKind.SeventeenthLocationIndex);
            if (Now - _walkSince > 0.3f && !waiting) Once("l16.start", S("s.start"));
        }
        if (CartridgeLeft && !SceneBeats.HasFired("l16.cart_warn"))
        {
            var ph = O.Go(Phone);
            try { if (ph != null && Flat(WorldRefs.FeetOrZero, ph.transform.position) < 1.8f) CartWarn("zasięg telefonu"); } catch { }
        }
    }

    internal void CartWarn(string why)
    {
        if (!CartridgeLeft || SceneBeats.HasFired("l16.cart_warn")) return;
        ModLog.Line("L16-BEAT", $"ostrzeżenie przed punktem bez powrotu ({why}): kartridż w sypialni nie jest wzięty");
        SceneBeats.Once("l16.cart_warn", S("s.cart_warn"), maxReturns: 1);
    }

    private void KitchenTick()
    {
        CharacterSight.Mute(_mita.Key, true, "kuchnia: postać opisują zdania wagi");
        CharacterSight.Mute(_creepy.Key, true, "kuchnia: postać opisują zdania wagi");
        var m = MitaGo();
        if (m != null && _grabAt < 0f) _grabAt = Now;
        if (_grabAt >= 0f)
        {
            Weight("l16.grab", S("b.grab"), () => Now - _grabAt < 12f, "chwycenie", preempt: true, explain: false);
            if (Now - _grabAt > 1.0f) Shot("chwycenie-1.0");
            if (Now - _grabAt > 2.5f) Shot("chwycenie-2.5");
        }
        string mc = MitaClip() ?? string.Empty;
        if (mc.Contains("Kick")) Shot("cios-zamach");
        if (mc.Contains("TakeBat")) Shot("kij");
        if (mc.Contains("ThrowPlayer")) Once("l16.throw", S("s.throw"));
        if (mc.Contains("TakeBat")) Once("l16.bat", S("s.bat"));
        if (mc.Contains("TargetHead")) Once("l16.aim", S("s.aim"));
        if (mc.Contains("Start Near")) Once("l16.near", S("s.near"));
        var c = CreepyGo();
        if (c != null && _creepyAt < 0f) { try { if (c.transform.position.z < KitchenDoorZ) _creepyAt = Now; } catch { } }
        if (c != null && _creepyAt >= 0f)
        {
            Weight("l16.creepy", S("b.creepy"), () => Now - _creepyAt < 25f, "blada-mita");
            if (Now - _creepyAt > 4f) Shot("blada-mita-4");
        }
        if (Active(KickCanvas))
        {
            if (_kickAt < 0f) _kickAt = Now;
            Weight("l16.kick", S("b.kick"), KickValid, "cios", preempt: true);
        }
    }

    private bool KickValid() => Now - _kickAt < 20f && Cur <= Stage.Dark;

    private static bool SceneLoadedIndex(int buildIndex)
    {
        try
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (sc.isLoaded && sc.buildIndex == buildIndex) return true;
            }
        }
        catch { }
        return false;
    }

    internal readonly HashSet<int> Lines = new();

    private void OnLine(int scene, int index, int theme, bool background)
    {
        if (scene != BuildIndex) return;
        Lines.Add(index);
        if (index == 6 || index == 73 || index == 115 || index == 128 || index == 133 || index == 203) ModLog.Line("L16-LINE", $"wiersz [{index}]");
        if (index == 130 || index == 133) Shot("ciemnosc-" + index);
        if (index == 130 && Cur == Stage.Dark) Location14Profile.Once("l16.dark_light", S("b.dark_light"));
        if (index == 74) Shot("pytanie");
    }

    public string LinePrefix(Dialogue_3DText d, int index)
    {
        if (index == 128 && !SceneBeats.HasFired("l16.dark"))
        {
            Shot("ciemnosc");
            Weight("l16.dark", S("b.dark"), () => Cur == Stage.Dark || (Cur == Stage.Room && Now - _stageAt < 15f), preempt: true);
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

    public GameWayGoal GameWay(string room)
    {
        if (ChoiceReader.Open || Pc.Active || Monitor.Active || Mobile.Active) return null;
        switch (Cur)
        {
            case Stage.House:
            {
                if (!Usable(Phone)) return Wait("l16:way:wait", S("way.wait_game"));
                CartWarnIfMarching();
                if (room != "kuchnia")
                {
                    var door = room == "sypialnia" ? DBedMain : DMainKitchen;
                    string from = room == "sypialnia" ? "sypialnia" : "salon";
                    return new GameWayGoal { Key = "l16:way:door:" + door.PathSuffix, Point = door.ApproachPoint(from), Radius = 0.3f, Door = door, LookAt = door.Center + Vector3.up * 1.2f, ArrivedText = S("way.arrived_door") };
                }
                var ph = O.Go(Phone);
                Vector3 look;
                try { look = ph.transform.position; } catch { look = new Vector3(-25.77f, 12.83f, -87.29f); }
                return new GameWayGoal
                {
                    Key = "l16:way:phone",
                    Point = new Vector3(-26.45f, 12f, -87.10f),
                    Radius = 0.15f,
                    LookAt = look,
                    Use = () => FindByGo(O.Go(Phone)),
                    ArrivedText = S("way.arrived_phone"),
                };
            }
            case Stage.Room:
                return Days.WayGoal();
            default:
                return Wait("l16:way:wait", S("way.wait_game"));
        }
    }

    private void CartWarnIfMarching()
    {
        try { if (Locomotion.Active && CartridgeLeft) CartWarn("Dalsza droga do telefonu"); } catch { }
    }
}
#endif
