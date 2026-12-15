#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Phone;
using MiSideAccess.Phone.Games;
using MiSideAccess.Story;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Scenes.RealRoom;

internal sealed class RoomBeats
{
    private readonly RoomProfile _p;
    private IntPtr _cutFor;
    private GameObject _cut;
    private bool _phoneSeen;
    private float _takeAt = -1f;
    private float _baseFov = -1f;
    private GameObject _figure;
    private bool _figureSearched;
    private bool _figureShown;
    private readonly Dictionary<string, Transform> _named = new();

    public RoomBeats(RoomProfile p) { _p = p; }

    public void Reset()
    {
        _cutFor = IntPtr.Zero;
        _cut = null;
        _phoneSeen = false;
        _takeAt = -1f;
        _baseFov = -1f;
        _figure = null;
        _figureSearched = false;
        _figureShown = false;
        _named.Clear();
    }

    private static string S(string key) => RoomStrings.Get(key);

    public void Tick()
    {
        Cutscene();
        if (GameplayGate.Mode == GameplayMode.Phone || GameplayGate.Mode == GameplayMode.Name)
        {
            _phoneSeen = true;
            PhoneTalk();
            return;
        }
        if (!_p.RoomActive) return;
        FirstView();
        PhoneInHand();
        Things();
        Mirror();
        BackInRoom();
    }

    private void Cutscene()
    {
        if (SceneBeats.HasFired("cut.door")) return;
        GameObject cut = null;
        try
        {
            var w = WorldRefs.World;
            var pa = w?.cutsceneStart;
            if (pa != null) cut = pa.gameObject;
        }
        catch { }
        if (cut == null || !WorldRefs.Alive(cut)) return;
        try { if (!cut.activeInHierarchy) return; } catch { return; }

        var studio = cut.transform.Find("Canvas/TextAIHASTO");
        if (studio != null && studio.gameObject.activeInHierarchy && Visible(studio))
        {
            string s = UiText.Collapse(studio.GetComponent<UnityEngine.UI.Text>()?.text ?? string.Empty);
            if (s.Length > 0) SceneBeats.Once("cut.studio", string.Format(S("b.studio"), s));
        }
        var present = cut.transform.Find("Canvas/TextPresent");
        if (present != null && present.gameObject.activeInHierarchy && Visible(present))
        {
            string s = null;
            try { s = UiText.Collapse(GameText.Of(present.GetComponent<Localization_UIText>()) ?? string.Empty); } catch { }
            if (string.IsNullOrEmpty(s)) { try { s = UiText.Collapse(present.GetComponent<UnityEngine.UI.Text>()?.text ?? string.Empty); } catch { } }
            if (!string.IsNullOrEmpty(s)) SceneBeats.Once("cut.present", string.Format(S("b.present"), UiText.NormalizeCase(s)));
        }

        double t = -1;
        try
        {
            var pa = cut.GetComponent<Playable_Animation>();
            var pd = pa?.scrpd ?? cut.GetComponent<UnityEngine.Playables.PlayableDirector>();
            if (pd != null) t = pd.time;
        }
        catch { }
        if (t < 0) return;
        if (t >= 4.2) SceneBeats.Once("cut.view", S("b.room_view"));
        if (t >= 17.4) SceneBeats.Once("cut.message", S("b.message"));
    }

    private static void FirstView()
    {
        if (SceneBeats.HasFired("cut.door") || !SceneBeats.HasFired("cut.message") || !GameplayGate.InWalkFamily) return;
        SceneBeats.Once("cut.door", S("b.door"));
    }

    private static bool Visible(Transform t)
    {
        try
        {
            var tx = t.GetComponent<UnityEngine.UI.Text>();
            return tx == null || (tx.enabled && tx.color.a > 0.3f);
        }
        catch { return true; }
    }

    private Transform Named(string name)
    {
        if (_named.TryGetValue(name, out var t) && t != null && WorldRefs.Alive(t)) return t;
        t = null;
        try
        {
            var q = WorldRefs.World?.transform.Find("Quests");
            if (q != null)
                foreach (var c in q.GetComponentsInChildren<Transform>(true))
                    if (c != null && c.name == name) { t = c; break; }
        }
        catch { }
        if (t != null) _named[name] = t;
        return t;
    }

    private bool Playing(string name) => PlayTime(name) >= 0;

    private double PlayTime(string name)
    {
        var t = Named(name);
        if (t == null) return -1;
        try
        {
            var oap = t.GetComponent<ObjectAnimationPlayer>();
            var pd = oap?.playableDirector ?? t.GetComponent<UnityEngine.Playables.PlayableDirector>();
            return pd != null && pd.state == UnityEngine.Playables.PlayState.Playing ? pd.time : -1;
        }
        catch { return -1; }
    }

    internal bool PhoneScreenLit => _phoneSeen || (_takeAt >= 0f && Time.time - _takeAt >= 1.2f);

    private void PhoneInHand()
    {
        if (Playing("Animation Smartphone Take") && SceneBeats.Once("phone.take", S("b.phone_take"))) _takeAt = Time.time;
        if (PlayTime("Animation Smartphone DownLoad") >= 4.3) SceneBeats.Once("phone.download", S("b.phone_download"));
        if (Playing("Animation Smartphone Play")) SceneBeats.Once("phone.play", S("b.phone_play"));
    }

    private const string TalkMita = "Tamagotchi/CameraMita/Mita/MitaPerson Mita";

    private bool MitaTalking() => PhoneState.Screen == "dialogue" && _p.Active(TalkMita);

    private void PhoneTalk()
    {
        if (SceneBeats.HasFired("phone.mita_house") || !MitaTalking()) return;
        if (!SceneBeats.HasFired("phone.mita_hello") && Waving()) SceneBeats.Once("phone.mita_hello", S("b.mita_hello"), valid: MitaTalking);
        if (ClothesShown()) SceneBeats.Once("phone.mita_house", S("b.mita_house"), valid: MitaTalking);
    }

    private bool Waving()
    {
        try
        {
            var a = _p.Go(TalkMita)?.GetComponent<Animator>();
            if (a == null || !a.isActiveAndEnabled) return false;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            return ci != null && ci.Length > 0 && ci[0].clip != null && ci[0].clip.name == "Mita Hello";
        }
        catch { return false; }
    }

    private static bool ClothesShown()
    {
        try
        {
            var arr = TrashGame.Help?.trashes;
            if (arr == null) return false;
            for (int i = 0; i < arr.Length; i++)
            {
                var t = arr[i]?.tObj;
                if (t != null && t.Length > 0 && t[0] != null && t[0].gameObject.activeInHierarchy) return true;
            }
        }
        catch { }
        return false;
    }

    private void Things()
    {
        try
        {
            var air = _p.Go("~/Interactives/AnimationPlayer Air");
            var pd = air?.GetComponent<ObjectAnimationPlayer>()?.playableDirector ?? air?.GetComponent<UnityEngine.Playables.PlayableDirector>();
            if (pd != null && pd.state == UnityEngine.Playables.PlayState.Playing) SceneBeats.Once("air", S("b.air"));
        }
        catch { }

        try
        {
            var camT = WorldRefs.CameraT;
            var cam = camT?.GetComponent<Camera>();
            if (cam == null) return;
            float fov = cam.fieldOfView;
            if (GameplayGate.Mode == GameplayMode.Walk && (_baseFov < 0f || fov > _baseFov)) _baseFov = fov;
            if (_baseFov > 0f && fov < _baseFov - 10f && _p.Active("~/Interactives/Zoom")) SceneBeats.Once("zoom", S("b.zoom"));
        }
        catch { }
    }

    private void FindFigure()
    {
        if (_figureSearched) return;
        var root = _p.RoomRoot;
        if (root == null) return;
        _figureSearched = true;
        try
        {
            foreach (var me in root.GetComponentsInChildren<Trigger_MouseEvent>(true))
            {
                if (me == null || me.timeHold < 20f) continue;
                var ev = me.eventTimeEnd;
                if (ev == null) continue;
                int n = ev.GetPersistentEventCount();
                for (int i = 0; i < n; i++)
                {
                    var o = ev.GetPersistentTarget(i);
                    var go = o?.TryCast<GameObject>();
                    if (go != null && ev.GetPersistentMethodName(i) == "SetActive" && !go.activeSelf) { _figure = go; break; }
                }
                if (_figure != null) break;
            }
        }
        catch (Exception ex) { ModLog.Verbose("BEAT", "lustro: " + ex.Message); }
        if (Config.Settings.DevWalkRun.Value) ModLog.Line("BEAT-INFO", _figure != null ? "postać przy lustrze: znaleziona po zdarzeniu bryły wzroku" : "postać przy lustrze: brak");
    }

    private void Mirror()
    {
        FindFigure();
        if (ReferenceEquals(_figure, null)) return;
        bool alive = WorldRefs.Alive(_figure);
        bool shown = false;
        try { shown = alive && _figure.activeInHierarchy; } catch { }
        if (shown && !_figureShown)
        {
            _figureShown = true;
            if (MirrorInView()) SceneBeats.Once("mirror.figure", S("b.mirror_figure"));
        }
        if (_figureShown && !shown) SceneBeats.Once("mirror.gone", SceneBeats.HasFired("mirror.figure") ? S("b.mirror_gone") : null);
    }

    private bool MirrorInView()
    {
        var def = RoomFurniture.All.FirstOrDefault(f => f.Id == "pokoj.lustro");
        if (def?.Min == null || def.Max == null) return false;
        Vector3 c = (def.Min.Value + def.Max.Value) * 0.5f;
        return WorldTextWatcher.Readable(new WorldText { Position = c, Go = _p.Go(def.Path), ReadDistance = 4f });
    }

    private void BackInRoom()
    {
        if (!_phoneSeen || SceneBeats.HasFired("phone.back")) return;
        if (!GameplayGate.InWalkFamily || DayCards.Showing) return;
        SceneBeats.Once("phone.back", S("b.back_in_room"));
    }
}
#endif
