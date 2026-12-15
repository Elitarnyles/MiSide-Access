#if FULL
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location7;

internal sealed class Location7HomeBeats
{
    private readonly Location7Profile _p;
    public Location7HomeBeats(Location7Profile p) { _p = p; }

    private static string S(string key) => Location7Strings.Get(key);
    private static float Now => Time.realtimeSinceStartup;

    private float _tickAt = float.NegativeInfinity;
    private float _t0 = -1f;
    private string _animWas;
    private bool _q2Was, _q3Was, _bedWas, _ringWorkWas, _readyWas, _commWas;
    private float _dropAt = -1f;
    private float _roomEnterAt = -1f;
    private readonly HashSet<int> _lines = new();
    private float _linesAt = float.NegativeInfinity;
    private int _hpPlayer = -1, _hpMita = -1;
    private float _bumpAt = -1f;
    private bool _endingWas = true;
    private string _songWas;

    private sealed class Gesture
    {
        public string Raw;
        public string Text;
        public double Since;
        public float LastAt;
        public int Tries;
        public bool On;
    }

    private readonly Gesture _hand = new(), _ring = new();

    public void Reset()
    {
        _tickAt = float.NegativeInfinity;
        _t0 = -1f;
        _animWas = null;
        _q2Was = _q3Was = _bedWas = _ringWorkWas = _readyWas = _commWas = false;
        _dropAt = -1f;
        _roomEnterAt = -1f;
        _lines.Clear();
        _linesAt = float.NegativeInfinity;
        _hpPlayer = _hpMita = -1;
        _songWas = null;
        _bumpAt = -1f;
        _endingWas = true;
        _hand.On = _ring.On = false;
        _hand.Tries = _ring.Tries = 0;
        _hand.Text = _ring.Text = null;
    }

    internal string HandSaid => _hand.Text;

    private static string AnimNow()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null || !pm.animationRun) return null;
            var a = pm.scrAnimationNow;
            if (a == null) return null;
            string clip = a.animationStart != null ? a.animationStart.name : null;
            return clip ?? a.gameObject.name;
        }
        catch { return null; }
    }

    internal bool LineShowing(int index)
    {
        float now = Now;
        if (now - _linesAt > 0.25f)
        {
            _linesAt = now;
            _lines.Clear();
            try
            {
                foreach (var d in UnityEngine.Object.FindObjectsOfType<Il2Cpp.Dialogue_3DText>())
                    if (d != null && SceneKind.InLocation(d.gameObject)) _lines.Add(d.indexString);
            }
            catch { }
        }
        return _lines.Contains(index);
    }

    private string MitaKey => _p.MitaDef?.Key;
    private string CapKey => _p.CapDef?.Key;

    private bool InFront(string charKey)
    {
        var body = charKey == MitaKey ? _p.MitaBody() : charKey == CapKey ? _p.CapBody() : null;
        if (body == null) return false;
        try
        {
            var f = WorldRefs.FeetOrZero;
            var p = body.transform.position;
            float d = new Vector2(p.x - f.x, p.z - f.z).magnitude;
            if (d > 3.5f) return false;
            float rel = Geo.Delta(Look.Yaw, Geo.Bearing(f, p));
            return Mathf.Abs(rel) <= 70f;
        }
        catch { return false; }
    }

    private bool Sees(string charKey) => charKey != null && (CharacterSight.InView(charKey) || InFront(charKey));

    private bool Act(string charKey, string id, string text, string pending = null)
    {
        if (SceneBeats.HasFired(id) || charKey == null) return false;
        if (Sees(charKey))
        {
            SceneBeats.Once(id, text);
            CharacterSight.NoteDescribed(charKey);
            return true;
        }
        SceneBeats.Skip(id);
        ModLog.Line("BEAT", $"{id}: poza kadrem{(pending != null ? ", czynność przy zobaczeniu: " + pending : string.Empty)}");
        if (pending != null) CharacterSight.Show(charKey, pending, "gest");
        return false;
    }

    private static string HourOf(Vector3 p)
    {
        var f = WorldRefs.FeetOrZero;
        return Geo.HourAt(Geo.HourOf(f, p, Look.Yaw));
    }

    private static string Dir(string text, Vector3? at)
    {
        try { return at.HasValue ? BeatDirection.Apply(text, at.Value) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private static Vector3? PosOf(GameObject go)
    {
        try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; }
    }

    private Vector3? BothPos()
    {
        var a = PosOf(_p.MitaBody());
        var b = PosOf(_p.CapBody());
        if (a.HasValue && b.HasValue) return (a.Value + b.Value) * 0.5f;
        return a ?? b;
    }

    private Vector3 BedroomDoorPos() => PosOf(_p.O.Go("House/Bedroom/Door InRoom")) ?? new Vector3(-21.79f, 1f, 10.20f);

    private static bool DirAct(string id, string text, Vector3? at, string charKey, string charKey2 = null)
    {
        if (SceneBeats.HasFired(id)) return false;
        SceneBeats.Once(id, Dir(text, at));
        if (charKey != null) CharacterSight.NoteDescribed(charKey);
        if (charKey2 != null) CharacterSight.NoteDescribed(charKey2);
        return true;
    }

    private static bool? ClipIs(GameObject body, string clip)
    {
        if (body == null) return null;
        try
        {
            Animator a = null;
            var mp = body.transform.parent?.GetComponent<Il2Cpp.MitaPerson>();
            if (mp != null) a = mp.animMita;
            if (a == null) a = body.GetComponent<Animator>();
            if (a == null || !a.isActiveAndEnabled) return null;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            if (ci != null && ci.Length > 0 && ci[0].clip != null && ci[0].clip.name == clip) return true;
            if (a.IsInTransition(0))
            {
                var ni = a.GetNextAnimatorClipInfo(0);
                if (ni != null && ni.Length > 0 && ni[0].clip != null && ni[0].clip.name == clip) return true;
            }
            return false;
        }
        catch { return null; }
    }

    private static string PendingOf(string text)
    {
        string plain = BeatDirection.Apply(text, default, noDirection: true).TrimEnd('.');
        int at = plain.IndexOf("Mita ", StringComparison.Ordinal);
        return at >= 0 ? plain.Substring(at + 5) : plain;
    }

    private void GestureTick(Gesture g, string id, string text, bool live)
    {
        if (!live) { g.On = false; return; }
        float now = Now;
        if (!g.On)
        {
            g.On = true;
            g.Raw = text;
            g.Tries = 0;
            if (SceneBeats.HasFired(id)) return;
            var body = _p.MitaBody();
            bool near = false;
            try { near = body != null && new Vector2(body.transform.position.x - WorldRefs.FeetOrZero.x, body.transform.position.z - WorldRefs.FeetOrZero.z).magnitude < 3.5f; } catch { }
            if (MitaKey != null && (Sees(MitaKey) || near))
            {
                string said = Dir(text, PosOf(body));
                g.Text = said;
                Speech.Track(said);
                g.Since = Speech.Clock;
                g.LastAt = now;
                g.Tries = 1;
                SceneBeats.Once(id, said);
                if (MitaKey != null) CharacterSight.NoteDescribed(MitaKey);
            }
            else
            {
                SceneBeats.Skip(id);
                ModLog.Line("BEAT", $"{id}: poza kadrem, czynność przy zobaczeniu");
                if (MitaKey != null) CharacterSight.Show(MitaKey, PendingOf(text), "gest");
            }
            return;
        }
        if (g.Tries == 0 || g.Tries >= 3) return;
        if (Speech.HeardFully(g.Text, g.Since)) { g.Tries = 3; return; }
        if (Speech.VoiceBusy || Speech.VoiceHeldCount > 0 || Speech.ProtectedBusy() || Speech.QueueLength > 0) { g.LastAt = now; return; }
        if (now - g.LastAt < 2.5f) return;
        g.Tries++;
        g.LastAt = now;
        string again = Dir(g.Raw, PosOf(_p.MitaBody()));
        g.Text = again;
        Speech.Track(again);
        g.Since = Speech.Clock;
        ModLog.Line("BEAT-AGAIN", $"{id}: gest trwa, a zdanie nie wybrzmiało w całości; powtórka {g.Tries - 1}");
        Speech.Say(again, interrupt: false, context: "scene", allowRepeat: true);
    }

    public void Tick()
    {
        float now = Now;
        if (now - _tickAt < 0.1f) return;
        _tickAt = now;
        if (_t0 < 0f) _t0 = now;

        bool q2 = _p.QActive(2), q3 = _p.QActive(3), q4 = _p.QActive(4), q5 = _p.QActive(5);
        bool fromSave = SceneKind.EntryLevel >= 1;
        if (fromSave) _p.NameCap("wejście z zapisu w środku sceny");
        if (!q2 && !q3 && !q4 && !q5) { _animWas = null; return; }
        string anim = AnimNow();
        _p.TrackMoves();

        if (fromSave && now - _t0 < 8f && now - _t0 > 0.8f && (q4 || _p.RingFill.HasValue))
            SceneBeats.Once("l7.start_save", Location7Strings.F("b.start_save", _p.CapLabel));

        if (q2 && !_q2Was && !SceneBeats.HasFired("l7.room_enter")) _roomEnterAt = now;
        _q2Was = q2;
        if (_roomEnterAt > 0f)
        {
            if (SceneBeats.HasFired("l7.room_enter")) _roomEnterAt = -1f;
            else if (Sees(MitaKey)) { _roomEnterAt = -1f; Act(MitaKey, "l7.room_enter", S("b.room_enter")); }
            else if (now - _roomEnterAt > 4f)
            {
                _roomEnterAt = -1f;
                SceneBeats.Skip("l7.room_enter");
                ModLog.Line("BEAT", "l7.room_enter: poza kadrem przez 4 s po wejściu");
            }
        }
        if (anim != null && anim.Contains("RingShow")) SceneBeats.Once("l7.ring_show", S("b.ring_show"));
        if (SceneBeats.HasFired("l7.ring_show") && !SceneBeats.HasFired("l7.ring_circles") && _p.QActive(2, "Animations Effects/Ring Circle 1"))
            SceneBeats.Once("l7.ring_circles", S("b.ring_circles"));
        if (q2 && !SceneBeats.HasFired("l7.question") && _p.QuestionIconShown && !ChoiceReader.Open && ChoiceReader.Opens == 0)
        {
            if (MitaKey != null && CharacterSight.InView(MitaKey))
                SceneBeats.Once("l7.question", S("b.question_icon"), valid: () => !ChoiceReader.Open && ChoiceReader.Opens == 0 && _p.QuestionIconShown);
        }
        if (LineShowing(128)) DirAct("l7.stands_door", S("b.stands_door"), BedroomDoorPos(), MitaKey);
        bool bed = _p.BedroomOpen;
        if (bed && !_bedWas && q2 && _p.EndingRoomExists) DirAct("l7.door_open", S("b.door_open"), BedroomDoorPos(), MitaKey);
        if (bed && !_bedWas) { PathPlanner.Bump("drzwi otwarte animacją", clearMarks: true); _bumpAt = now + 2.5f; }
        if (_bumpAt > 0f && now >= _bumpAt) { _bumpAt = -1f; PathPlanner.Bump("drzwi otwarte animacją, po ruchu", clearMarks: true); }
        bool ending = _p.EndingRoomExists;
        if (_endingWas && !ending && (q3 || q4)) { PathPlanner.Bump("zamiana pokoi", clearMarks: true); Targets.MarkDirty("zamiana pokoi"); }
        _endingWas = ending;
        _bedWas = bed;

        if (q3 && !_q3Was && !fromSave) Act(CapKey, "l7.cap_jumps", S("b.cap_jumps"));
        _q3Was = q3;
        if (LineShowing(Location7Profile.CapCallLine)) _p.NameCap("gra woła ją po imieniu przy graczu");
        bool talk = bed && !fromSave && !SceneBeats.HasFired("l7.platform");
        if (talk && !SceneBeats.HasFired("l7.hands") && (ClipIs(_p.MitaBody(), "MitaD TakeHand") ?? LineShowing(146)))
            DirAct("l7.hands", S("b.hands"), BothPos(), MitaKey, CapKey);
        if (talk && !SceneBeats.HasFired("l7.shoulders") && (ClipIs(_p.MitaBody(), "MitaD TakeShoulders") ?? LineShowing(154)))
            DirAct("l7.shoulders", S("b.shoulders"), BothPos(), MitaKey, CapKey);
        if (talk && !SceneBeats.HasFired("l7.drop") && (ClipIs(_p.MitaBody(), "MitaD Drop") ?? LineShowing(160)))
        {
            DirAct("l7.drop", S("b.drop"), BothPos(), MitaKey, CapKey);
            _dropAt = now;
        }
        if (_dropAt > 0f && !SceneBeats.HasFired("l7.cap_sits"))
        {
            if (ClipIs(_p.CapBody(), "Mita SitStart") ?? (now - _dropAt > 4.0f))
            {
                _dropAt = -1f;
                DirAct("l7.cap_sits", S("b.cap_sits"), PosOf(_p.CapBody()), CapKey);
            }
            else if (now - _dropAt > 15f)
            {
                _dropAt = -1f;
                SceneBeats.Skip("l7.cap_sits");
                ModLog.Line("BEAT", "l7.cap_sits: siadania nie było przez 15 s po puszczeniu");
            }
        }
        if (LineShowing(166) && !SceneBeats.HasFired("l7.platform"))
        {
            var plat = _p.O.Go("House/Bedroom/Bedroom/Table MehMita/Portal");
            Vector3 pos = new(-21.0f, 0.1f, 5.0f);
            try { if (plat != null) pos = plat.transform.position; } catch { }
            SceneBeats.Once("l7.platform", Location7Strings.F("b.points_platform", HourOf(pos)));
            if (MitaKey != null) CharacterSight.NoteDescribed(MitaKey);
        }

        GestureTick(_hand, "l7.reach_hand", S("b.reach_hand"), _p.HandZoneLive);
        if (anim != null && anim.Contains("HoldHand")) SceneBeats.Once("l7.hand_hold", S("b.hand_hold"));
        if (LineShowing(210)) Act(MitaKey, "l7.thinks", S("b.thinks"));
        GestureTick(_ring, "l7.reach_ring", S("b.reach_ring"), _p.RingZoneLive);
        if (anim != null && anim.Contains("GiveRing")) SceneBeats.Once("l7.ring_given", S("b.ring_given"));

        bool work = _p.RingFill.HasValue;
        if (work && !_ringWorkWas && SceneKind.EntryLevel < 1) DirAct("l7.ring_work", S("b.ring_work"), PosOf(_p.MitaBody()), MitaKey);
        _ringWorkWas = work;
        bool ready = _p.RingReady;
        if (ready && !_readyWas) DirAct("l7.ring_done", S("b.ring_done"), PosOf(_p.MitaBody()), MitaKey);
        _readyWas = ready;
        if (anim != null && anim.Contains("TakeRing")) SceneBeats.Once("l7.ring_take", S("b.ring_take"));

        if (LineShowing(814) && !SceneBeats.HasFired("l7.points_door"))
            Act(MitaKey, "l7.points_door", Location7Strings.F("b.points_door", HourOf(new Vector3(-22.29f, 1f, 3.2f))));
        if (LineShowing(817)) Act(CapKey, "l7.cap_waves", S("b.cap_waves"));
        if (anim != null && anim.Contains("EnterInInfinityRoom")) SceneBeats.Once("l7.version", S("b.version"));

        bool comm = false;
        try { var c = _p.Comm; comm = c != null && c.play; } catch { }
        if (comm && !_commWas && SceneKind.EntryLevel < 1) Act(CapKey, "l7.cap_follows", S("b.cap_follows"), S("a.cap_follows"));
        _commWas = comm;

        Hammer();
        Dance();
        _animWas = anim;
    }

    private void Hammer()
    {
        var h = _p.Hammer;
        bool on = false;
        try { on = h != null && h.gameObject.activeInHierarchy && h.enabled; } catch { }
        if (!on) { _hpPlayer = _hpMita = -1; return; }
        if (_p.HammerBlocks) { SceneBeats.Once("l7.hammer_start", S("mg.hammer_start")); SceneBeats.Once("l7.hammer_rules", S("mg.hammer_rules")); }
    }

    private void Dance()
    {
        var d = _p.Dance;
        bool on = false;
        try { on = d != null && d.gameObject.activeInHierarchy && d.enabled; } catch { }
        if (!on) { _songWas = null; return; }
        SceneBeats.Once("l7.dance_rules", S("mg.dance_rules"));
        string song = null;
        bool menu = false;
        try { menu = d.objectMenu != null && d.objectMenu.activeInHierarchy; song = d.textNameMusic?.text; } catch { }
        song = UI.UiText.Collapse(song ?? string.Empty);
        if (menu && song.Length > 0 && song != _songWas)
        {
            _songWas = song;
            string text = Location7Strings.F("mg.dance_song", song);
            ModLog.Line("BEAT", $"l7.dance: {text}");
            Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true);
        }
    }
}
#endif
