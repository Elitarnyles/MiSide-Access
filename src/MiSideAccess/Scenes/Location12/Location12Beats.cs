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
using UnityEngine.AI;

namespace MiSideAccess.Scenes.Location12;

internal sealed partial class Location12Profile
{
    internal enum Stage { Entry, Hide, Search, Scared, TpWait, Dark, ExitKitchen, Teddy, Frozen, Give, Questions, PreChase, Chase, End }

    internal Stage Cur { get; private set; } = Stage.Entry;
    private float _stageAt;

    private IntPtr _lookTpPtr;
    private float _lookDoneAt = -1f, _tpAt = -1f, _tpBadSince = -1f, _tpCheckAt = -1f, _tpSaidAt = -1f;
    private Vector3? _tpSpot;
    private string _tpWhy;
    private bool _tpBedroom;
    private float _walkSince = -1f, _hideStartAt = -1f, _kickAt = -1f, _kickGoneAt = -1f, _knifeAt = -1f, _apeAt = -1f;
    private int _questWas;
    private bool _inKick, _kickSeen, _given, _headAlive;
    private float _exitShotAt = -1f;

    private void BeatsReset()
    {
        Cur = Stage.Entry;
        _stageAt = Now;
        _lookTpPtr = IntPtr.Zero;
        _lookDoneAt = _tpAt = _tpBadSince = _tpCheckAt = _tpSaidAt = -1f;
        _tpSpot = null;
        _tpWhy = null;
        _tpBedroom = false;
        _walkSince = _hideStartAt = _kickAt = _kickGoneAt = _knifeAt = _apeAt = -1f;
        _questWas = 0;
        _inKick = _kickSeen = _given = _headAlive = false;
        _exitShotAt = -1f;
        _vis.Clear();
        _visAt = -1f;
        _viewLogAt = -1f;
        _cs = null;
        _forcedAt = _neckInSince = _chaseAt = _yawAt = -1f;
        _yawPrev = float.NaN;
        _neckDone = false;
        _sightMuted = null;
        _distortNoted = _distortPending = false;
        _tpNone = false;
    }

    private Transform _cs;

    internal Transform Cutscene
    {
        get
        {
            if (_cs != null && WorldRefs.Alive(_cs)) return _cs;
            _cs = null;
            var q = O.Go(Q1);
            if (q == null) return null;
            try
            {
                var t = q.transform;
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    if (c != null && c.GetComponent<UnityEngine.Playables.PlayableDirector>() != null) { _cs = c; break; }
                }
            }
            catch { }
            return _cs;
        }
    }

    internal bool HideRunning
    {
        get
        {
            var c = Cutscene;
            try { if (c != null && c.gameObject.activeInHierarchy) return true; } catch { }
            string clip = PlayerClip();
            return clip != null && clip.Contains("Player Hide");
        }
    }

    internal Transform LookTpArmed()
    {
        var root = O.Go(LookTp);
        if (root == null) return null;
        try
        {
            var t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                var me = c.GetComponent<Trigger_MouseEvent>();
                if (me != null && me.enabled) return c;
            }
        }
        catch { }
        return null;
    }

    private bool LookTpPending
    {
        get
        {
            if (_lookTpPtr == IntPtr.Zero) return false;
            var root = O.Go(LookTp);
            if (root == null) return false;
            try
            {
                var t = root.transform;
                for (int i = 0; i < t.childCount; i++) if (t.GetChild(i).gameObject.Pointer == _lookTpPtr) return true;
            }
            catch { }
            return false;
        }
    }

    private float TimeCanTp
    {
        get { try { var l = Loc; return l != null ? l.timeCanTP : 0f; } catch { return 0f; } }
    }

    private Stage ComputeStage()
    {
        var endGo = O.Go(EndZone);
        if (endGo != null && ZoneUsed(endGo)) return Stage.End;
        if (Chase.Hunting) return Stage.Chase;
        if (Active(Run)) return Stage.PreChase;
        if (O.Go(HideHead) is GameObject hh && Alive(hh)) return Stage.Frozen;
        if (Active(Q3))
        {
            if (!_given && Usable(GiveTeddy)) return Stage.Give;
            return Stage.Questions;
        }
        if (Active(Teddy)) return Stage.Teddy;
        if (O.ZoneArmed(ExitKitchen)) return Stage.ExitKitchen;
        if (Active(Q2))
        {
            if (O.Exists(KitchenEffect)) return Stage.Search;
            if (_lookDoneAt < 0f) return Stage.Scared;
            if (_tpAt >= 0f || Active(LongNeck)) return Stage.Dark;
            return Stage.TpWait;
        }
        if (HideRunning) return Stage.Hide;
        return Stage.Entry;
    }

    private static bool Alive(GameObject go)
    {
        try { return go != null && go.activeInHierarchy && WorldRefs.Alive(go); } catch { return false; }
    }

    private void StageTick()
    {
        var armed = LookTpArmed();
        if (armed != null && _lookTpPtr == IntPtr.Zero)
        {
            try { _lookTpPtr = armed.gameObject.Pointer; } catch { }
            ModLog.Line("L12-STAGE", $"postać w drzwiach: gra czeka na spojrzenie ({(armed.name.EndsWith(" B", StringComparison.Ordinal) ? "sypialnia" : "kuchnia")})");
        }
        if (_lookTpPtr != IntPtr.Zero && _lookDoneAt < 0f && !LookTpPending)
        {
            _lookDoneAt = Now;
            try { _tpBedroom = Loc?.inBedroom ?? false; } catch { }
            ModLog.Line("L12-STAGE", $"gra zarejestrowała spojrzenie na postać w drzwiach ({(_tpBedroom ? "sypialnia: przeniesienie zawsze" : "kuchnia: przeniesienie po wolnym miejscu za plecami")})");
        }
        if (_lookDoneAt >= 0f && _tpAt < 0f && TimeCanTp < 0f)
        {
            _tpAt = Now;
            ModLog.Line("L12-STAGE", FormattableString.Invariant($"przeniesienie: {Now - _lookDoneAt:F1} s po spojrzeniu"));
        }
        var s = ComputeStage();
        if (s == Cur) return;
        ModLog.Line("L12-STAGE", FormattableString.Invariant($"{Cur} -> {s} po {Now - _stageAt:F1} s"));
        Cur = s;
        _stageAt = Now;
        Targets.MarkDirty("etap sceny");
        try { Walk.GameWay.Reset(); } catch { }
    }

    private float _viewLogAt = -1f;

    internal bool InFrame(GameObject go, string tag, out FrameProbe.Result r)
    {
        r = default;
        if (go == null) return false;
        var b = FrameProbe.BoneBounds(go) ?? FrameProbe.RendererBounds(go);
        return InFrameBox(go, b, tag, out r);
    }

    internal bool HeadInFrame(Transform head, GameObject self, string tag)
    {
        if (head == null) return false;
        Bounds b;
        try { b = new Bounds(head.position, Vector3.one * 0.4f); } catch { return false; }
        return InFrameBox(self, b, tag, out _);
    }

    private bool InFrameBox(GameObject go, Bounds? b, string tag, out FrameProbe.Result r)
    {
        r = default;
        if (!b.HasValue) return false;
        var cam = FrameProbe.PlayerCamera();
        if (cam == null) return false;
        r = FrameProbe.Measure(cam, b.Value, go);
        bool ok = r.Valid && r.InFrustum && r.Height >= 0.03f && (r.Visible >= 0.3f || r.VisibleInImage >= 0.5f);
        if (Now - _viewLogAt > 0.5f && tag != null)
        {
            _viewLogAt = Now;
            ModLog.Line("L12-VIEW", $"{tag}: {(ok ? "W KADRZE" : "poza kadrem")}; {r}");
        }
        return ok;
    }

    private bool InFrame(GameObject go, string tag) => InFrame(go, tag, out _);

    private static void Place(string id, string text) => SceneBeats.Once(id, text, maxReturns: 1);

    private static string Dir(string text, Vector3? at)
    {
        try { return at.HasValue ? BeatDirection.Apply(text, at.Value) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private static bool Weight(string id, string text, Func<bool> valid, string shot = null, int maxReturns = 1)
    {
        if (!SceneBeats.Important(id, text, valid: valid, maxReturns: maxReturns)) return false;
        if (shot != null) FrameProbe.Shot(shot);
        return true;
    }

    private string _sightMuted;

    private void MuteSight(string why)
    {
        if (_sightMuted == why) return;
        _sightMuted = why;
        CharacterSight.Mute(_girl.Key, why != null, why ?? "koniec wyciszenia");
    }

    private void EnterTick()
    {
        bool chain = SceneKind.Entry == LocationEntry.Chain || SceneKind.FromPreviousScene;
        if (!_foreignSet && SceneKind.LoadedGameplayScenes > 1)
        {
            _foreignSet = true;
            PathPlanner.IgnoreForeignScenes = true;
            try { PathPlanner.Reset(); } catch { }
            ModLog.Line("L12", "inna scena rozgrywki wczytana obok: jej zderzacze nie zasłaniają drogi");
        }
        if (GameplayGate.Mode != GameplayMode.Walk || Cur != Stage.Entry) return;
        if (_walkSince < 0f) _walkSince = Now;
        bool waiting = chain && Location20.Location20Profile.SceneLoaded(SceneKind.FifteenthLocationIndex);
        if (Now - _walkSince > 0.3f && !waiting)
            Place("l12.start", S(chain ? "enter.chain" : "enter.menu") + " " + S("enter.way"));
    }

    private const string MuteHide = "przerywnik w salonie", MuteDoor = "postać w drzwiach";

    private void HideTick()
    {
        bool window = Cur == Stage.Hide || (Cur == Stage.Search && Now - _stageAt < 3f);
        if (_sightMuted == MuteHide && (!window || SceneBeats.HasFired("l12.cs_end"))) MuteSight(null);
        if (!window) return;
        if (Cur == Stage.Hide) MuteSight(MuteHide);
        if (_hideStartAt < 0f && Cur == Stage.Hide) { _hideStartAt = Now; Weight("l12.hide", S("b.hide"), () => Cur == Stage.Hide, "chowanie-start"); }
        var cs = Cutscene;
        float t = -1f;
        try
        {
            var d = cs != null ? cs.GetComponent<UnityEngine.Playables.PlayableDirector>() : null;
            if (d != null && cs.gameObject.activeInHierarchy) t = (float)d.time;
        }
        catch { }
        GameObject girl = null, mita = null;
        try
        {
            if (cs != null)
            {
                girl = Location19.Location19Profile.FindDeep(cs, "CreepyMita")?.gameObject;
                var m = Location19.Location19Profile.FindDeep(cs, "MitaPerson Mita");
                mita = m != null ? m.gameObject : null;
            }
        }
        catch { }
        if (t >= 0f)
        {
            bool girlIn = girl != null && InFrame(girl, FormattableString.Invariant($"przerywnik t {t:F1} s, postać"));
            bool mitaIn = mita != null && t >= 17f && InFrame(mita, FormattableString.Invariant($"przerywnik t {t:F1} s, Mita"));
            if (t >= 2.8f && t < 10f) Weight("l12.cs_crawl", S("b.cs_crawl"), () => Cur == Stage.Hide && CutsceneTime() is >= 0f and < 15.3f, "chowanie-czworaki");
            if (t >= 10.1f && t < 14f) Place("l12.cs_sniff", S("b.cs_sniff"));
            if (t >= 15.3f && t < 17.3f && girlIn) Place("l12.cs_sit", S("b.cs_sit"));
            if (t >= 20.5f && t < 26f) Visual("l12.cs_mita", S("b.cs_mita"), important: false);
            if (t >= 30.4f && t < 35.3f) Weight("l12.cs_knife", S("b.cs_knife"), () => Cur == Stage.Hide, "chowanie-noz");
            if (t >= 35.6f && mitaIn) Place("l12.cs_exit", S("b.cs_exit"));
        }
        if (Cur == Stage.Search && !SceneBeats.HasFired("l12.cs_end") && GameplayGate.Mode == GameplayMode.Walk)
        {
            var g = GirlPos();
            if (g.HasValue && Weight("l12.cs_end", Dir(S("b.cs_end"), g), () => Cur == Stage.Search, "chowanie-koniec")) CharacterSight.NoteDescribed(_girl.Key);
        }
    }

    private void DistortTick()
    {
        if (!_distortPending) return;
        if (Cur == Stage.Hide && !SceneBeats.HasFired("l12.cs_knife") && CutsceneTime() <= 33f) return;
        _distortPending = false;
        Speech.Say(S("s.distorted"), interrupt: false, context: "scene", allowRepeat: true, maxReturns: 0);
        History.Add(S("s.distorted"));
    }

    private float CutsceneTime()
    {
        var cs = Cutscene;
        try
        {
            var d = cs != null ? cs.GetComponent<UnityEngine.Playables.PlayableDirector>() : null;
            if (d != null && cs.gameObject.activeInHierarchy) return (float)d.time;
        }
        catch { }
        return -1f;
    }

    private void SearchTick()
    {
        if (Cur == Stage.Scared || Cur == Stage.TpWait)
        {
            MuteSight(MuteDoor);
            if (!SceneBeats.HasFired("l12.stands_door") && GirlPos() is Vector3 girlAt
                && Weight("l12.stands_door", Dir(S("b.stands_door"), girlAt), () => Cur == Stage.Scared || Cur == Stage.TpWait, "postac-w-drzwiach", maxReturns: 2))
                CharacterSight.NoteDescribed(_girl.Key);
            if (Cur == Stage.Scared && (SceneBeats.HasFired("l12.stands_door") || Now - _stageAt > 3f))
                SceneBeats.Once("l12.wait_turn", S("s.wait_turn"), valid: () => Cur == Stage.Scared, maxReturns: 1);
        }
        else if (_sightMuted == MuteDoor) MuteSight(null);
        TpWaitTick();
        if (Cur == Stage.Dark || (_tpAt >= 0f && Now - _tpAt < 2f))
        {
            Weight("l12.dark", S(_tpBedroom ? "b.dark_bedroom" : "b.dark"), () => !SceneBeats.HasFired("l12.light") && _tpAt >= 0f && Now - _tpAt < 4f, "ciemnosc");
        }
        if (!SceneBeats.HasFired("l12.neck") && NeckMoment)
        {
            SceneBeats.Skip("l12.light");
            Weight("l12.neck", Dir(S("b.light"), LongNeckHeadPos()), () => NeckMoment);
        }
        SpidersDoorTick();
        NeckTick();
    }

    private bool NeckMoment => (Cur == Stage.Dark || Cur == Stage.ExitKitchen || Cur == Stage.Teddy) && Active(LongNeck);

    private Vector3? LongNeckHeadPos()
    {
        Vector3? body = null, head = null;
        try { var b = O.Go(LongNeck); if (b != null) body = b.transform.position; } catch { }
        try { var h = O.Go(LongNeckHead); if (h != null) head = h.transform.position; } catch { }
        return head.HasValue && body.HasValue && Flat(head.Value, body.Value) > 2f ? body : head ?? body;
    }

    private static readonly Vector3 BackDoorAt = new(-27.6f, 13.5f, -92.1f);

    private bool SpidersOnDoor => ActiveTop(Kick) && Cur is Stage.Search or Stage.ExitKitchen or Stage.Teddy or Stage.Give or Stage.Questions;

    private void SpidersDoorTick()
    {
        if (SceneBeats.HasFired("l12.spiders_door") || !SpidersOnDoor || RoomOf(WorldRefs.FeetOrZero) != "sypialnia") return;
        SceneBeats.Once("l12.spiders_door", Dir(S("b.spiders_door"), BackDoorAt), valid: () => SpidersOnDoor && RoomOf(WorldRefs.FeetOrZero) == "sypialnia", maxReturns: 1);
    }

    private float _forcedAt = -1f, _neckInSince = -1f, _chaseAt = -1f, _yawAt = -1f;
    private float _yawPrev = float.NaN;
    private bool _neckDone;

    private bool CameraSteady()
    {
        float yaw;
        try { var c = WorldRefs.CameraT; if (c == null) return false; yaw = c.eulerAngles.y; } catch { return false; }
        if (float.IsNaN(_yawPrev) || Mathf.Abs(Mathf.DeltaAngle(yaw, _yawPrev)) > 2f) { _yawPrev = yaw; _yawAt = Now; return false; }
        return Now - _yawAt >= 0.2f;
    }

    private void NeckTick()
    {
        if (_neckDone) return;
        bool active = Active(LongNeck);
        if (!active && _forcedAt < 0f) return;
        if (_forcedAt < 0f && O.Exists(ExitKitchen) && ZoneUsed(O.Go(ExitKitchen)))
        {
            _forcedAt = Now;
            _yawPrev = float.NaN;
            ModLog.Line("L12-BEAT", "wymuszone spojrzenie (strefa ExitKitchen zużyta)");
        }
        bool forced = _forcedAt >= 0f;
        bool inFrame = false;
        if (active && (forced ? CameraSteady() : true))
        {
            var neck = O.Go(LongNeck);
            var head = O.Go(LongNeckHead);
            inFrame = neck != null && (InFrame(neck, "długa szyja, postać") || (head != null && HeadInFrame(head.transform, neck, "długa szyja, głowa")));
        }
        if (inFrame) { if (_neckInSince < 0f) _neckInSince = Now; }
        else _neckInSince = -1f;
        if (_neckInSince >= 0f && Now - _neckInSince >= (forced ? 0.15f : 0.3f))
        {
            _neckDone = true;
            FrameProbe.Shot("dluga-szyja");
            ModLog.Line("L12-BEAT", $"długa szyja w kadrze ({(forced ? "wymuszone spojrzenie" : "gracz odwrócił się sam")})");
            return;
        }
        if (forced && Now - _forcedAt > 2.5f)
        {
            _neckDone = true;
            FrameProbe.Shot("dluga-szyja-bez-postaci");
            ModLog.Line("L12-BEAT", "wymuszone spojrzenie: postaci z długą szyją nie było w kadrze przez 2,5 s; samo zdanie o obrocie");
        }
    }

    private void TeddyTick()
    {
        string clip = PlayerClip();
        if (clip != null && clip.Contains("Found Teddy")) Place("l12.teddy", S("b.teddy_taken"));
        var hh = O.Go(HideHead);
        bool alive = hh != null && Alive(hh);
        if (alive)
        {
            _headAlive = true;
            if (!SceneBeats.HasFired("l12.head")) Weight("l12.head", Dir(S("b.head"), HeadPos(hh)), () => { var x = O.Go(HideHead); return x != null && Alive(x); }, "glowa-mis");
        }
        else if (_headAlive && !SceneBeats.HasFired("l12.head_hides")) Place("l12.head_hides", S("b.head_hides"));
        if (clip != null && clip.Contains("OpenDoor") && !SceneBeats.HasFired("l12.exit_door"))
        {
            Place("l12.exit_door", S("b.exit_door"));
            FrameProbe.Shot("drzwi-wejsciowe");
            _exitShotAt = Now;
        }
        if (_exitShotAt > 0f && Now - _exitShotAt > 4f) { _exitShotAt = -1f; FrameProbe.Shot("drzwi-wejsciowe-po"); }
        if (clip != null && clip.Contains("Give Teddy")) { _given = true; Place("l12.give", S("b.give")); }
        if (Cur == Stage.Questions && IconShown) Place("l12.questions", S("s.questions"));
        int q = 0;
        try { q = Loc?.questCount ?? 0; } catch { }
        if (q != _questWas) { ModLog.Line("L12-QUEST", $"pytań zadanych {q}"); _questWas = q; }
        if (q >= 1 && Cur == Stage.Questions && !SceneBeats.HasFired("l12.ape") && (GirlClip()?.Contains("Ape") ?? false))
        {
            _apeAt = Now;
            SceneBeats.Once("l12.ape", S("b.ape"), valid: () => Now - _apeAt < 4f, maxReturns: 1);
        }
        if (q >= 2 && Cur <= Stage.PreChase)
        {
            var sp = O.Go(Q3 + "/Spider Instantiate");
            if (sp != null && Alive(sp) && InFrame(sp, "pająk")) Place("l12.spider", S("b.spider"));
            else if (sp == null && SceneBeats.HasFired("l12.spider") && O.Root != null) Place("l12.picture", S("b.picture"));
        }
    }

    private Vector3? HeadPos(GameObject marker)
    {
        try { if (Active(LongNeck) && O.Go(LongNeckHead) is GameObject h) return h.transform.position; } catch { }
        try { return marker.transform.position; } catch { return null; }
    }

    private void ChaseBeatsTick()
    {
        if (Chase.Started && !Chase.Ended) MuteSight("pościg");
        else if (_sightMuted == "pościg") MuteSight(null);
        if (Cur != Stage.PreChase && Cur != Stage.Chase) return;
        bool started = SceneBeats.HasFired("l12.chase");
        if (Cur == Stage.PreChase && !started && !SceneBeats.HasFired("l12.knife") && ActiveTop(Knife)
            && Weight("l12.knife", Dir(S("b.knife"), GirlPos()), () => Cur == Stage.PreChase && Chase.Kills == 0, "noz"))
            _knifeAt = Now;
        if (Cur == Stage.Chase && _chaseAt < 0f) _chaseAt = Now;
        if (!started && (Cur == Stage.Chase || (_knifeAt >= 0f && Now - _knifeAt >= 1.75f))
            && Weight("l12.chase", Dir(S("b.chase"), GirlPos()), () => Chase.Kills == 0 && (Cur == Stage.PreChase || (Cur == Stage.Chase && (_chaseAt < 0f || Now - _chaseAt < 15f))), "start-poscigu"))
            CharacterSight.NoteDescribed(_girl.Key);
        if (Cur == Stage.Chase)
        {
            if (Chase.Band3Said && _kickGoneAt >= 0f && Now - _kickGoneAt >= 4f) Place("l12.spiders_run", S("b.spiders_run"));
            if (RoomOf(WorldRefs.FeetOrZero) == RoomCorr) Place("l12.corridor", S("b.corridor"));
        }
        Chase.AutoSentenceTick();
    }

    private void KickTick()
    {
        var k = O.Go(Kick);
        if (k == null)
        {
            _inKick = false;
            if (_kickSeen && _kickGoneAt < 0f && O.Root != null) _kickGoneAt = Now;
            return;
        }
        _kickSeen = true;
        bool inside = false;
        try
        {
            var c = k.GetComponent<Collider>();
            var f = WorldRefs.FeetOrZero + Vector3.up * 0.5f;
            inside = c != null && k.activeInHierarchy && (c.ClosestPoint(f) - f).sqrMagnitude < 0.01f;
        }
        catch { }
        if (inside && !_inKick && Now - _kickAt > 10f)
        {
            _kickAt = Now;
            ModLog.Line("L12-BEAT", "strefa pająków pod drzwiami w głębi sypialni: gra odrzuca gracza");
            Speech.Say(S("b.kick"), interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
            History.Add(S("b.kick"));
        }
        _inKick = inside;
    }

    internal static bool GameTp(Vector3 pos, Vector3 fwd, Vector3 girl, out string why)
    {
        why = null;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd.Normalize();
        var back = pos - fwd * 0.85f;
        var p1 = pos + Vector3.up * 0.15f + fwd * 0.15f;
        var p2 = pos + Vector3.up * 1.5f + fwd * 0.15f;
        try
        {
            if (Physics.CapsuleCast(p1, p2, 0.1f, -fwd, out RaycastHit hit, 1.25f, 2049, QueryTriggerInteraction.UseGlobal))
            {
                string n = string.Empty;
                try { n = hit.collider != null ? hit.collider.gameObject.name : string.Empty; } catch { }
                why = n.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Room", StringComparison.OrdinalIgnoreCase) >= 0 ? "wall:" + n : "thing:" + n;
                return false;
            }
        }
        catch { }
        if ((back - girl).magnitude <= 1.25f) { why = "her"; return false; }
        return true;
    }

    private bool _tpNone;

    private void TpWaitTick()
    {
        if (Cur != Stage.TpWait || _tpBedroom) { _tpSpot = null; _tpBadSince = -1f; _tpNone = false; return; }
        if (_lookDoneAt < 0f || Now - _lookDoneAt < 1.2f || Now - _tpCheckAt < 0.4f) return;
        _tpCheckAt = Now;
        Transform pt = null, gt = null;
        try { var l = Loc; pt = l?.playerT; gt = l?.creepyMitaT; } catch { }
        if (pt == null || gt == null) return;
        Vector3 pos, fwd, girl;
        try { pos = pt.position; fwd = pt.forward; girl = gt.position; } catch { return; }
        if (GameTp(pos, fwd, girl, out string why)) { _tpBadSince = -1f; return; }
        if (_tpBadSince < 0f) _tpBadSince = Now;
        if (Now - _tpBadSince < 3f) return;
        if (!_tpSpot.HasValue || Flat(_tpSpot.Value, pos) < 0.25f)
        {
            _tpSpot = FindTpSpot(pos, girl, out string how);
            _tpWhy = why;
            _tpNone = !_tpSpot.HasValue;
            ModLog.Line("L12-TP-WAIT", FormattableString.Invariant($"gra czeka na wolne miejsce za plecami od {Now - _tpBadSince:F1} s ({why}); gracz {pos.x:F2};{pos.z:F2}; miejsce, w którym warunek zachodzi: {(_tpSpot.HasValue ? $"{_tpSpot.Value.x:F2};{_tpSpot.Value.z:F2} ({Flat(_tpSpot.Value, pos):F2} m, {how})" : "brak w całej kuchni")}"));
            Targets.MarkDirty("wolne miejsce za plecami");
            try { Walk.GameWay.Reset(); } catch { }
        }
        if (Now - _tpSaidAt > 20f)
        {
            _tpSaidAt = Now;
            string text = TpWaitSentence(why);
            Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
            History.Add(text);
        }
    }

    private string TpWaitSentence(string why)
    {
        if (!_tpSpot.HasValue) return S("s.tp_wait_none");
        return why == "her" ? S("s.tp_wait_her") : F("s.tp_wait", S(why != null && why.StartsWith("wall", StringComparison.Ordinal) ? "s.tp_wait_wall" : "s.tp_wait_thing"));
    }

    private const float KitchenX0 = -29.5f, KitchenX1 = -23.7f, KitchenZ0 = -111.4f, KitchenZ1 = -108.45f;
    private static readonly Vector3 KitchenMiddle = new(-27.0f, 12f, -109.7f);

    private static Vector3? FindTpSpot(Vector3 feet, Vector3 girl, out string how)
    {
        how = "do 1,5 m z zapasem";
        Vector3? best = null;
        float bestD = float.MaxValue;
        for (float r = 0.15f; r <= 1.5f + 1e-3f; r += 0.15f)
        {
            for (int a = 0; a < 24; a++)
            {
                float ang = a * 15f * Mathf.Deg2Rad;
                var c = feet + new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * r;
                try
                {
                    if (!NavMesh.SamplePosition(c, out NavMeshHit h, 0.2f, NavMesh.AllAreas)) continue;
                    c = new Vector3(h.position.x, feet.y, h.position.z);
                    if (NavMesh.Raycast(feet, h.position, out _, NavMesh.AllAreas)) continue;
                }
                catch { continue; }
                if (!TpRobust(c, girl)) continue;
                float d = Flat(c, feet);
                if (d < bestD) { bestD = d; best = c; }
            }
            if (best.HasValue) return best;
        }
        foreach (bool robust in new[] { true, false })
        {
            best = null;
            bestD = float.MaxValue;
            for (float x = KitchenX0; x <= KitchenX1 + 1e-3f; x += 0.3f)
                for (float z = KitchenZ0; z <= KitchenZ1 + 1e-3f; z += 0.3f)
                {
                    var c = new Vector3(x, feet.y, z);
                    float len;
                    try
                    {
                        if (!NavMesh.SamplePosition(c, out NavMeshHit h, 0.2f, NavMesh.AllAreas)) continue;
                        c = new Vector3(h.position.x, feet.y, h.position.z);
                        var path = new NavMeshPath();
                        if (!NavMesh.CalculatePath(feet, h.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                        len = 0f;
                        var corners = path.corners;
                        for (int i = 1; i < corners.Length; i++) len += Vector3.Distance(corners[i - 1], corners[i]);
                    }
                    catch { continue; }
                    var f = girl - c;
                    f.y = 0f;
                    if (robust ? !TpRobust(c, girl) : !GameTp(c, f, girl, out _)) continue;
                    if (len < bestD) { bestD = len; best = c; }
                }
            if (best.HasValue) { how = robust ? "kuchnia po siatce, z zapasem" : "kuchnia po siatce, bez zapasu"; return best; }
        }
        var fm = girl - KitchenMiddle;
        fm.y = 0f;
        if (GameTp(KitchenMiddle, fm, girl, out _)) { how = "stały punkt na środku kuchni"; return new Vector3(KitchenMiddle.x, feet.y, KitchenMiddle.z); }
        how = "brak";
        return null;
    }

    private static bool TpRobust(Vector3 c, Vector3 girl)
    {
        var f = girl - c;
        f.y = 0f;
        if (f.sqrMagnitude < 1e-4f) return false;
        if (!GameTp(c, f, girl, out _)) return false;
        if (!GameTp(c, Quaternion.Euler(0f, 10f, 0f) * f, girl, out _) || !GameTp(c, Quaternion.Euler(0f, -10f, 0f) * f, girl, out _)) return false;
        var offs = new[] { new Vector3(0.2f, 0f, 0f), new Vector3(-0.2f, 0f, 0f), new Vector3(0f, 0f, 0.2f), new Vector3(0f, 0f, -0.2f) };
        foreach (var o in offs)
        {
            var q = c + o;
            var fq = girl - q;
            fq.y = 0f;
            if (!GameTp(q, fq, girl, out _)) return false;
        }
        return true;
    }

    internal static bool TestWallStand { get; set; }

    internal bool TpSpotKnown => _tpSpot.HasValue;

    internal bool CharacterUsable => (_giveThing != null && _giveThing.Usable) || (_talkThing != null && _talkThing.Usable);

    private static readonly (string A, string B)[] Links = { (RoomCorr, "sypialnia"), ("sypialnia", "salon"), ("salon", "kuchnia") };

    private DoorDef DoorBetween(string a, string b)
    {
        foreach (var d in _doors)
            if ((d.RoomA == a && d.RoomB == b) || (d.RoomA == b && d.RoomB == a)) return d;
        return null;
    }

    private static string NextRoom(string from, string to)
    {
        var prev = new Dictionary<string, string> { [from] = null };
        var q = new Queue<string>();
        q.Enqueue(from);
        while (q.Count > 0)
        {
            var c = q.Dequeue();
            if (c == to) break;
            foreach (var (a, b) in Links)
            {
                string n = a == c ? b : b == c ? a : null;
                if (n == null || prev.ContainsKey(n)) continue;
                prev[n] = c;
                q.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(to)) return null;
        string cur = to;
        while (prev[cur] != null && prev[cur] != from) cur = prev[cur];
        return cur;
    }

    private static GameWayGoal Wait(string key, string text, Vector3? lookAt = null)
    {
        var feet = WorldRefs.FeetOrZero;
        Vector3 look;
        if (lookAt.HasValue) look = lookAt.Value;
        else
        {
            float yaw = Look.Yaw * Mathf.Deg2Rad;
            look = feet + new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * 3f + Vector3.up * 1.5f;
        }
        return new GameWayGoal { Key = key, Point = feet, Radius = 5f, LookAt = look, ArrivedText = text };
    }

    private GameWayGoal Toward(string want, string room, Func<GameWayGoal> final)
    {
        if (room == null || room == want) return final();
        string next = NextRoom(room, want);
        if (next == null) return final();
        var door = DoorBetween(room, next);
        if (door == null) return final();
        return new GameWayGoal { Key = "l12:way:door:" + door.PathSuffix, Point = door.ApproachPoint(room), Radius = 0.3f, Door = door, LookAt = door.Center + Vector3.up * 1.2f, ArrivedText = S("way.arrived_door") };
    }

    private GameWayGoal ZoneGoal(string key, string rel, Vector3 point)
    {
        if (!O.ZoneArmed(rel)) return null;
        Collider zone = null;
        try { zone = O.Go(rel)?.GetComponent<Collider>(); } catch { }
        if (zone == null) return null;
        return new GameWayGoal { Key = key, Point = point, Zone = zone, ArrivedText = S("way.arrived_zone") };
    }

    public GameWayGoal GameWay(string room)
    {
        if (ChoiceReader.Open) return null;
        switch (Cur)
        {
            case Stage.Entry:
                return Toward("salon", room, () => ZoneGoal("l12:way:hide", EnterCutscene, new Vector3(-27.25f, 12f, -105.13f)));
            case Stage.Hide:
            case Stage.Dark:
                return Wait("l12:way:wait_game", S("way.wait_game"));
            case Stage.Search:
                return Toward("kuchnia", room, () => new GameWayGoal
                {
                    Key = "l12:way:wall",
                    Point = new Vector3(-27.0f, 12f, -109.8f),
                    Radius = 0.35f,
                    LookAt = new Vector3(-26.74f, 13.5f, -112.31f),
                    ArrivedText = S("way.arrived_wall"),
                });
            case Stage.Scared:
            {
                var armed = LookTpArmed();
                Vector3? at = null;
                try { if (armed != null) at = armed.position; } catch { }
                if (TestWallStand && at.HasValue && Flat(WorldRefs.FeetOrZero, new Vector3(-27.0f, 12f, -111.85f)) > 0.3f)
                    return new GameWayGoal { Key = "l12:way:test_wall", Point = new Vector3(-27.0f, 12f, -111.85f), Radius = 0.15f, LookAt = at.Value, ArrivedText = S("way.wait_look") };
                return Wait("l12:way:wait_look", S("way.wait_look"), at);
            }
            case Stage.TpWait:
                if (_tpSpot.HasValue)
                {
                    var g = GirlPos() ?? WorldRefs.FeetOrZero;
                    return new GameWayGoal { Key = "l12:way:tp_spot", Point = _tpSpot.Value, Radius = 0.12f, LookAt = g + Vector3.up * 1.4f, ArrivedText = S("way.arrived_tp") };
                }
                return Wait("l12:way:wait_tp", _tpNone ? S("s.tp_wait_none") : S("way.wait_tp"), GirlPos().HasValue ? GirlPos().Value + Vector3.up * 1.4f : (Vector3?)null);
            case Stage.ExitKitchen:
                return Toward("salon", room, () => ZoneGoal("l12:way:exit_kitchen", ExitKitchen, new Vector3(-27.72f, 12f, -105.9f)));
            case Stage.Teddy:
                return Toward("sypialnia", room, () => new GameWayGoal
                {
                    Key = "l12:way:teddy",
                    Point = TeddyStand,
                    Radius = 0.35f,
                    LookAt = O.PosOf(Teddy, new Vector3(-31.93f, 12.1f, -91.86f)),
                    Use = () => FindTarget(Teddy),
                    ArrivedText = S("way.arrived_teddy"),
                });
            case Stage.Give:
                return Toward("salon", room, () => new GameWayGoal
                {
                    Key = "l12:way:give",
                    Point = new Vector3(-29.95f, 12f, -105.31f),
                    Radius = 0.35f,
                    LookAt = new Vector3(-31.12f, 12.74f, -105.31f),
                    Use = () => _giveThing,
                    ArrivedText = S("way.arrived_use"),
                });
            case Stage.Questions:
                if (_talkThing != null && _talkThing.Usable)
                    return Toward("salon", room, () => new GameWayGoal
                    {
                        Key = "l12:way:talk",
                        Point = new Vector3(-29.95f, 12f, -105.31f),
                        Radius = 0.35f,
                        LookAt = new Vector3(-30.77f, 13.2f, -105.31f),
                        Use = () => _talkThing,
                        ArrivedText = S("way.arrived_use"),
                    });
                return Wait("l12:way:wait_game", S("way.wait_game"));
            case Stage.PreChase:
            case Stage.Chase:
                return Wait("l12:way:wait_chase", S("way.wait_chase"));
        }
        return null;
    }

    private Target FindTarget(string rel)
    {
        Targets.RefreshNow();
        var go = O.Go(rel);
        foreach (var t in Targets.All)
        {
            try
            {
                if (t.Kind != TargetKind.Interactive) continue;
                if (go != null && ((t.Go != null && t.Go.Pointer == go.Pointer) || (t.Oi != null && t.Oi.gameObject.Pointer == go.Pointer))) return t;
            }
            catch { }
        }
        return null;
    }

    private void LookAtDoorFigure()
    {
        var armed = LookTpArmed();
        if (armed == null) { Say(Localization.Strings.T("walk.not_now")); return; }
        Vector3 at;
        try { at = armed.position; } catch { return; }
        Look.CancelAround("postać w drzwiach");
        Look.AimAt(at);
        ModLog.Line("L12-GAZE", FormattableString.Invariant($"G: wzrok na postać w drzwiach ({at.x:F2};{at.z:F2})"));
        Say(S("frozen.g"));
    }

    public string F1Lead()
    {
        switch (Cur)
        {
            case Stage.Scared: return S("s.wait_turn");
            case Stage.TpWait when _tpSpot.HasValue || _tpNone: return TpWaitSentence(_tpWhy);
            case Stage.Questions: return IconShown ? S("s.questions") : null;
        }
        return null;
    }

    private readonly List<(string Text, bool Important, float FlushAfter)> _vis = new();
    private float _visAt = -1f;

    private void Visual(string id, string text, bool important, float wait = 2.5f, string shot = null)
    {
        if (string.IsNullOrEmpty(text) || SceneBeats.HasFired(id)) return;
        if (important)
        {
            if (!SceneBeats.Important(id, text, speak: false)) return;
            text = SceneBeats.LastImportantText ?? text;
        }
        else
        {
            SceneBeats.Skip(id);
            ModLog.Line("BEAT", $"{id}: {text} (lokacja [{SceneKind.BuildIndex}], przed kwestią)");
            History.Add(text);
        }
        if (shot != null) FrameProbe.Shot(shot);
        if (_vis.Count == 0) _visAt = Now;
        _vis.Add((text, important, wait));
    }

    public string LinePrefix(Dialogue_3DText d, int index)
    {
        if (_vis.Count == 0) return null;
        string s = string.Join(" ", _vis.Select(v => v.Text));
        ModLog.Line("L12-VIS", $"obraz przed kwestią [{index}]: {s}");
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
        ModLog.Line("L12-VIS", $"obraz bez kwestii: {text}");
        Speech.Track(text);
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: imp ? -1 : 1, important: imp);
    }

    public void TickBeats()
    {
        StageTick();
        EnterTick();
        HideTick();
        DistortTick();
        SearchTick();
        TeddyTick();
        KickTick();
        Chase.Bookkeeping();
        ChaseBeatsTick();
        FlushVisual();
    }
}
#endif
