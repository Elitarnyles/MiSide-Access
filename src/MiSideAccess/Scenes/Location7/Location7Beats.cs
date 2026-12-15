#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using UnityEngine;

namespace MiSideAccess.Scenes.Location7;

internal sealed class Location7Beats
{
    private readonly Location7Profile _p;
    public Location7Beats(Location7Profile p) { _p = p; }

    private string _animWas;
    private bool _personWalked, _personStopped, _lockedSeen;

    public void Reset()
    {
        _animWas = null;
        _personWalked = _personStopped = _lockedSeen = false;
    }

    private static string S(string k) => Location7Strings.Get(k);

    private static string AnimNow()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm == null || !pm.animationRun) return null;
            return pm.scrAnimationNow?.gameObject.name;
        }
        catch { return null; }
    }

    private static string Dir(string text, GameObject go)
    {
        try { return go != null ? BeatDirection.Apply(text, go.transform.position) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private static float LadderProgress()
    {
        try
        {
            var a = WorldRefs.PlayerMove?.animPerson;
            if (a == null || !a.isActiveAndEnabled) return -1f;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            string clip = ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
            if (clip != "Player Ladder") return -1f;
            return a.GetCurrentAnimatorStateInfo(0).normalizedTime;
        }
        catch { return -1f; }
    }

    private void PersonAct(string id, string text)
    {
        if (SceneBeats.HasFired(id)) return;
        if (CharacterSight.InView(Location7Profile.PersonKey))
        {
            SceneBeats.Once(id, text);
            CharacterSight.NoteDescribed(Location7Profile.PersonKey);
            return;
        }
        SceneBeats.Skip(id);
        ModLog.Line("BEAT", $"{id}: poza kadrem");
    }

    private float _tickAt = float.NegativeInfinity;

    public void Tick()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _tickAt < 0.1f) return;
        _tickAt = now;
        string anim = AnimNow();
        if (anim != _animWas)
        {
            string was = _animWas;
            _animWas = anim;
            if (anim != null && anim.Contains("Window")) SceneBeats.Once("l7.window", S("b.window"));
            if (anim != null && anim.Contains("Ladder")) SceneBeats.Once("l7.ladder", S("b.ladder"));
            if (anim == null && was != null && was.Contains("Ladder")) SceneBeats.Once("l7.ladder_done", S("b.ladder_done"));
        }
        if (anim != null && anim.Contains("Ladder") && !SceneBeats.HasFired("l7.ladder_done") && LadderProgress() >= 0.78f)
            SceneBeats.Once("l7.ladder_done", S("b.ladder_done"));

        if (!SceneBeats.HasFired("l7.box") && _p.Herd.Smalls().Count > 0) SceneBeats.Once("l7.box", S("b.box_fall"));

        _p.Herd.Tick();

        try
        {
            var door = _p.DoorComp(Location7Profile.LockedDoor);
            if (door != null)
            {
                bool locked = door.lockDoor;
                if (locked && door.gameObject.activeInHierarchy) _lockedSeen = true;
                if (_lockedSeen && !locked) SceneBeats.Once("l7.unlock", S("b.unlock"));
            }
        }
        catch { }

        var person = _p.Person;
        if (person != null)
        {
            bool walk = false, exit = false;
            try { walk = person.walk; exit = person.exit; } catch { }
            if (walk && !_personWalked && !SceneBeats.HasFired("l7.person_pass"))
            {
                SceneBeats.Once("l7.person_pass", Dir(S("b.person_pass"), _p.PersonGo()));
                CharacterSight.NoteDescribed(Location7Profile.PersonKey);
            }
            if (walk) _personWalked = true;
            if (_personWalked && !walk && !exit && !_personStopped) { _personStopped = true; PersonAct("l7.person_stops", S("b.person_stops")); }
            if (_personStopped && walk && !exit) PersonAct("l7.person_goes", S("b.person_goes"));
            if (exit) PersonAct("l7.person_exit", S("b.person_exit"));
        }
    }
}
#endif
