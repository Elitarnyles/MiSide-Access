#if FULL
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.Scenes.Location19;

internal sealed partial class Location19Profile
{
    private int _doorsCount = -1;
    private bool _doorsWasActive;
    private bool _toiletSeen;
    private float _exitIdleSince = -1f;
    private readonly bool[] _readySaid = new bool[5];
    private bool _tableSeen;
    private float _towelAt = -1f;

    private void BeatsReset()
    {
        _doorsCount = -1;
        _doorsWasActive = false;
        _toiletSeen = false;
        _exitIdleSince = -1f;
        _tableSeen = false;
        _towelAt = -1f;
        for (int i = 0; i < _readySaid.Length; i++) _readySaid[i] = false;
    }

    private static void Important(string id, string text) => SceneBeats.Important(id, text);

    private static void Important(string id, string text, Func<bool> valid) => SceneBeats.Important(id, text, valid: valid);

    private bool LagStill(int n) => !Gameplay.MinigameHost.Owns && GlitchPending(n);
    private static void Once(string id, string text) => SceneBeats.Once(id, text, maxReturns: 1);

    private static string Dir(string text, Vector3? at) => BeatDirection.Apply(text, at ?? default, noDirection: !at.HasValue);

    private Vector3? GirlAt
    {
        get { var b = Body(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } }
    }

    private bool GirlHidden => !_tableSeen && !Lines.Contains(149) && AnimActive(Anim.Table);

    private static string PlayerClip()
    {
        try
        {
            var pm = WorldRefs.PlayerMove;
            var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
            return a?.animationStart?.name;
        }
        catch { return null; }
    }

    internal bool GlitchPending(int n)
    {
        var r = GlitchRoot(n);
        try { return r != null && r.gameObject.activeInHierarchy && r.Find("Glitch/GlitchSphere") != null; } catch { return false; }
    }

    private int ActiveOtherDoors()
    {
        int n = 0;
        try
        {
            var od = Loc?.otherDoors;
            if (od == null) return 0;
            var t = od.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c != null && c.gameObject.activeSelf) n++;
            }
        }
        catch { }
        return n;
    }

    private void BeatsTick()
    {
        string clip = PlayerClip();
        if (clip != null && clip.Contains("Player Return") && !SceneBeats.HasFired("l19.enter")) Important("l19.enter", S("b.enter"));
        string body = BodyClip();
        if (body != null && body.EndsWith(" Scared", StringComparison.Ordinal)) Important("l19.scared", S("b.scared"));
        if (_step == 1 && body != null && body.EndsWith(" Stay", StringComparison.Ordinal) && BodyClipTime() >= 1.9f) Once("l19.back_to_pc", S("s.back_to_pc"));

        bool doorsActive = false;
        try { var od = Loc?.otherDoors; doorsActive = od != null && od.activeInHierarchy; } catch { }
        if (doorsActive && !_doorsWasActive)
        {
            int n = ActiveOtherDoors();
            if (!SceneBeats.HasFired("l19.doors")) { Important("l19.doors", F("b.doors", n)); _doorsCount = n; }
            else if (n != _doorsCount)
            {
                _doorsCount = n;
                Once("l19.doors." + n, n == 0 ? S("s.doors_0") : F("s.doors_n", n));
            }
            ModLog.Line("L19-DOORS", $"za drzwiami wejściowymi innych drzwi: {n}");
        }
        _doorsWasActive = doorsActive;

        if (!SceneBeats.HasFired("l19.ring") && O.Active("Quests/General/AnimationRing/Ring/Canvas/Panel/VersionNow/Text"))
        {
            string ring = null;
            try { var tx = O.Go("Quests/General/AnimationRing/Ring/Canvas/Panel/VersionNow/Text")?.GetComponent<Text>(); if (tx != null) ring = UI.UiText.Collapse(Location2.Location2Profile.TextOf(tx) ?? string.Empty); } catch { }
            if (!string.IsNullOrEmpty(ring)) Once("l19.ring", F("s.ring", ring));
        }
        var g1 = GlitchRoot(1);
        try { var pr = g1?.Find("Glitch/Animation Look Ring Snake/PositionRing"); if (pr != null && pr.gameObject.activeInHierarchy) Once("l19.snake", S("s.snake")); } catch { }

        string room = Targets.PlayerRoom;
        bool walk = Gameplay.GameplayGate.InWalkFamily && !Gameplay.MinigameHost.Owns;

        if (walk && room == "kuchnia" && GlitchPending(1)) Important("l19.kitchen", S("b.kitchen"), () => LagStill(1));

        ReadyBeat(1, "kuchnia", () => Once("l19.kitchen_norm", S("s.kitchen_norm") + (Body() == null ? " " + S("s.gone") : string.Empty)));
        ReadyBeat(2, "łazienka", () => Once("l19.toilet_norm", F("s.room_norm", S("s.room_toilet"))));
        ReadyBeat(3, "salon", () => Once("l19.hall_norm", F("s.room_norm", S("s.room_hall"))));
        ReadyBeat(4, "sypialnia", () => Once("l19.bedroom_norm", F("s.room_norm", S("s.room_bedroom"))));

        bool wash = AnimActive(Anim.Wash);
        bool inToilet = false;
        try { inToilet = Loc != null && Loc.playerInToilet; } catch { }
        if (inToilet) _toiletSeen = true;
        if (wash && walk && room == "sypialnia" && !_toiletSeen) Once("l19.water", S("s.water"));
        if (wash && inToilet) Important("l19.shower", S("b.shower"), () => AnimActive(Anim.Wash));
        bool towel = false;
        try { var t = Loc?.mitaBodyTowel; towel = t != null && t.activeInHierarchy; } catch { }
        if (towel && Body() != null && !SceneBeats.HasFired("l19.towel"))
        {
            if (_towelAt < 0f) _towelAt = Now;
            bool open = true;
            try { var dc = Targets.DoorComp(DoorBedroomToilet); if (dc != null) open = Mathf.Abs(dc.angleNow) > 5f; } catch { }
            if (open || Now - _towelAt > 3.5f) Once("l19.towel", Dir(WS("s.towel"), GirlAt));
        }

        bool armed = wash && ExitZoneCollider() != null;
        if (armed && walk && !inToilet && room == "sypialnia" && !Locomotion.Active)
        {
            if (_exitIdleSince < 0f) _exitIdleSince = Now;
            else if (Now - _exitIdleSince >= 4f) Once("l19.leave_bath", S("s.leave_bath"));
        }
        else _exitIdleSince = -1f;

        if (walk && room == "łazienka" && GlitchPending(2)) Important("l19.toilet_lag", S("b.toilet_lag"), () => LagStill(2));
        if (walk && room == "salon" && GlitchPending(3)) Important("l19.hall_lag", S("b.hall_lag"), () => LagStill(3));

        if (!_tableSeen && body is "Hello" or "Hello Idle" or "Standup" && AnimActive(Anim.Table))
        {
            _tableSeen = true;
            CharacterSight.NoteDescribed(GirlDef.Key);
            Targets.MarkDirty("postać spod stołu");
        }
        if (_step == 5 && body == "Hello" && BodyClipTime() >= 1.7f) Once("l19.peek", WS("s.peek"));
        if (_step == 5 && body == "Standup" && !SceneBeats.HasFired("l19.table_out"))
        {
            Once("l19.table_out", WS("s.table_out"));
            CharacterSight.NoteDescribed(GirlDef.Key);
        }
    }

    private void ReadyBeat(int n, string room, Action say)
    {
        if (_readySaid[n] || !Glitch.Ready(n)) return;
        if (Gameplay.MinigameHost.Owns || !Gameplay.GameplayGate.InWalkFamily) return;
        if (Targets.PlayerRoom != room) return;
        _readySaid[n] = true;
        say();
    }
}
#endif
