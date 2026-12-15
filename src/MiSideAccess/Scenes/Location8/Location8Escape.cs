#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location8;

internal sealed class Location8Escape : IEscapeSequence
{
    private readonly Location8Profile _p;
    private readonly EscapeLayout _layout = Location8EscapeData.Layout();
    private readonly EscapeTrack _track = Location8EscapeData.Track();

    public Location8Escape(Location8Profile p) { _p = p; }

    private static string S(string key) => Location8Strings.Get(key);

    private bool _everActive;
    private int _lastMode = -1;

    public void Reset()
    {
        _everActive = false;
        _lastMode = -1;
    }

    public string Id => "l8.ucieczka";

    public bool Armed
    {
        get
        {
            int r = _p.RoomIndex;
            return r >= 18 && r <= Location8EscapeData.WindowRoom + 1 && CreatureMode != 3 && (Targets.PlayerRoom == "pokoj" || EscapeGuide.Available);
        }
    }

    public bool InPlace => Targets.PlayerRoom == "pokoj";

    public int Room => _p.RoomIndex;

    public int ChaseRoom => Location8EscapeData.ChaseRoom;
    public int WindowRoom => Location8EscapeData.WindowRoom;

    public EscapeLayout Layout => _layout;
    public EscapeTrack Track => _track;

    public bool Chasing => EscapeGuide.Available || CreatureMode == 1 || CreatureMode == 2;

    private Location8_SlouchLife Life => _p.O.Comp<Location8_SlouchLife>(Location8Profile.SlouchLifePath);

    private UnityEngine.Playables.PlayableDirector Director(Location8_SlouchLife life)
    {
        try { return life.GetComponent<UnityEngine.Playables.PlayableDirector>(); } catch { return null; }
    }

    public int CreatureMode
    {
        get
        {
            var go = _p.O.Go(Location8Profile.SlouchLifePath);
            if (go == null) return _everActive ? 3 : 0;
            try
            {
                var life = go.GetComponent<Location8_SlouchLife>();
                if (life == null) return _everActive ? 3 : 0;
                if (life.delete) return 3;
                if (!go.activeInHierarchy) return 0;
                _everActive = true;
                var d = Director(life);
                if (d != null && !d.enabled) return 2;
                return 1;
            }
            catch { return 0; }
        }
    }

    public bool CreatureLive(out EscapeCreature c)
    {
        c = default;
        var life = Life;
        if (life == null) return false;
        try
        {
            var d = Director(life);
            var root = life.transform.position;
            c = new EscapeCreature
            {
                Local = d != null ? (float)d.time : 0f,
                Timer = life.timeAnimationWalkSlouch,
                Pause = Math.Max(0f, life.timeSlow),
                RootX = root.x,
                RootZ = root.z,
            };
            return true;
        }
        catch { return false; }
    }

    public Vector3? CreatureFeet
    {
        get { var go = _p.CreatureGo(); try { return go != null ? go.transform.position : (Vector3?)null; } catch { return null; } }
    }

    public bool CreatureVisible
    {
        get
        {
            try { return Story.CharacterSight.InView(Location8Profile.CreatureKey); } catch { return false; }
        }
    }

    public Vector3? CompanionFeet
    {
        get
        {
            var go = _p.SmallGo();
            if (go == null) return null;
            try
            {
                var c = go.GetComponent<Collider>();
                if (c == null || !c.enabled) return null;
                return go.transform.position;
            }
            catch { return null; }
        }
    }

    public bool Grabbed => _p.Grab.Holding;

    public Interface_KeyHint_Key ReleaseHint => _p.Grab.ReleaseHint();

    public ObjectInteractive Door
    {
        get
        {
            if (_p.OiLive(Location8Profile.ExitDoor)) return _p.Oi(Location8Profile.ExitDoor);
            if (_p.OiLive(Location8Profile.LookBack)) return _p.Oi(Location8Profile.LookBack);
            return null;
        }
    }

    public ObjectInteractive Window => _p.OiLive(Location8Profile.WindowPath) ? _p.Oi(Location8Profile.WindowPath) : null;

    public IReadOnlyList<Transform> GridIgnore
    {
        get
        {
            var list = new List<Transform>();
            var a = _p.O.Go(Location8Profile.MitaRoot);
            var b = _p.O.Go(Location8Profile.SlouchLifePath);
            try { if (a != null) list.Add(a.transform); } catch { }
            try { if (b != null) list.Add(b.transform); } catch { }
            return list;
        }
    }

    public string CreatureLabel => S("t.creature");

    public string ChaseText(bool autoOn) => autoOn ? S("b.chase") : S("b.chase") + " " + S("esc.auto_off");

    public void TickBeats()
    {
        int m = CreatureMode;
        if (m == _lastMode) return;
        int prev = _lastMode;
        _lastMode = m;
        if (prev < 0) return;
        string text = null;
        if (m == 2) text = S("b.caught");
        else if (m == 0 && prev == 2) text = S("b.restart");
        if (text == null) return;
        ModLog.Line("BEAT", $"{text} (lokacja [{SceneKind.BuildIndex}])");
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true);
        History.Add(text);
    }
}
#endif
