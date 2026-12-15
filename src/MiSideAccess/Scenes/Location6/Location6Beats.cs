#if FULL
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location6;

internal sealed class Location6Beats
{
    private readonly Location6Profile _p;

    public Location6Beats(Location6Profile p) { _p = p; }

    private float _t0 = -1f;
    private bool _flashHeld;
    private bool _lampWas, _lampMissed;
    private bool _standing, _sawSitting;
    private float _readyAt = -1f;
    private bool _screenOn;
    private float _keyGiveAt = -1f, _takeAt = -1f;
    private bool _opened;
    private Transform _console;

    internal bool CageStanding => _standing;

    public void Reset()
    {
        _t0 = -1f;
        _flashHeld = false;
        _lampWas = _lampMissed = false;
        _standing = false;
        _sawSitting = false;
        _readyAt = -1f;
        _screenOn = false;
        _keyGiveAt = _takeAt = -1f;
        _opened = false;
        _console = null;
        _cageClip = null;
        _cageClipAt = float.NegativeInfinity;
    }

    private static string S(string key) => Location6Strings.Get(key);
    private static float Now => Time.realtimeSinceStartup;

    private static bool Seen(Vector3 pos, GameObject go, float dist) =>
        WorldTextWatcher.Readable(new WorldText { Position = pos, Go = go, ReadDistance = dist });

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

    private static bool Anim(string anim, string part) => anim != null && anim.Contains(part);

    private static string Dir(string text, Vector3? at)
    {
        try { return at.HasValue ? BeatDirection.Apply(text, at.Value) : BeatDirection.Apply(text, default, noDirection: true); }
        catch { return BeatDirection.Apply(text, default, noDirection: true); }
    }

    private Vector3? CageHead()
    {
        try
        {
            var head = _p.O.Go(Location6Profile.CageBody + "/Armature/Hips/Spine/Chest/Neck2/Neck1/Head");
            if (head != null) return head.transform.position;
            var body = _p.CageBodyGo();
            return body != null ? body.transform.position + Vector3.up * 1.5f : (Vector3?)null;
        }
        catch { return null; }
    }

    private string CageClip()
    {
        float now = Now;
        if (now - _cageClipAt < 0.1f) return _cageClip;
        _cageClipAt = now;
        _cageClip = null;
        try
        {
            var a = _p.O.Comp<Il2Cpp.MitaPerson>(Location6Profile.CageRoot)?.animMita;
            if (a == null || !a.isActiveAndEnabled) return null;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            _cageClip = ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
        }
        catch { _cageClip = null; }
        return _cageClip;
    }

    private string _cageClip;
    private float _cageClipAt = float.NegativeInfinity;

    private static string PersonClip()
    {
        try
        {
            var a = WorldRefs.PlayerMove?.animPerson;
            if (a == null || !a.isActiveAndEnabled) return null;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            return ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
        }
        catch { return null; }
    }

    private Transform ConsoleT()
    {
        try
        {
            if (_console != null && WorldRefs.Alive(_console)) return _console;
            var go = _p.O.Go(Location6Profile.Console);
            _console = go != null ? go.transform : WorldRefs.PlayerMove?.transform.Find("LeftItem FixPosition/Console");
        }
        catch { _console = null; }
        return _console;
    }

    private bool ConsoleSound(string child, string clip, out bool found)
    {
        found = false;
        try
        {
            var t = ConsoleT();
            if (t != null && child != null) t = t.Find(child);
            var src = t != null ? t.GetComponent<AudioSource>() : null;
            if (src == null) return false;
            found = true;
            return src.isPlaying && (clip == null || (src.clip != null && src.clip.name == clip));
        }
        catch { return false; }
    }

    private bool CageAct(string id, string text, string pendingActivity, string why)
    {
        if (SceneBeats.HasFired(id)) return false;
        if (CharacterSight.InView("mita_klatka"))
        {
            SceneBeats.Once(id, text);
            CharacterSight.NoteDescribed("mita_klatka");
            return true;
        }
        SceneBeats.Skip(id);
        ModLog.Line("BEAT", $"{id}: poza kadrem{(pendingActivity != null ? ", czynność przy zobaczeniu: " + pendingActivity : string.Empty)}");
        if (pendingActivity != null) CharacterSight.Show("mita_klatka", pendingActivity, why);
        return false;
    }

    internal string CageActivity()
    {
        var h = _p.Hide;
        if (h.Running)
        {
            float c = h.Clock;
            if (c >= 44.02f) return S("a.looks");
            if (c >= 15.73f && c < 44.02f) return S("a.talks_knife");
            return S("a.back");
        }
        if (_p.LineShowing(131) || _p.Exists(Location6Profile.Q2) && _p.Active(Location6Profile.Q2)) return S("a.back");
        return _standing ? S("a.stands") : S("a.sits");
    }

    internal string ScreenText()
    {
        var s = _p.Screen;
        if (s == null || !_p.Active(Location6Profile.RoomWork)) return null;
        bool on = false;
        try { on = s.gameObject.activeInHierarchy; } catch { }
        if (!on || _readyAt > 0f) return null;
        if (_takeAt > 0f && !_opened) return null;
        return S("text.screen_work");
    }

    public void Tick()
    {
        float now = Now;
        if (_t0 < 0f) _t0 = now;
        string anim = AnimNow();
        var feet = WorldRefs.FeetOrZero;

        if (now - _t0 >= 0.4f && now - _t0 < 15f && feet.y > -0.6f) SceneBeats.Once("open", S("b.open"));

        string item = null;
        try { item = WorldRefs.PlayerMove?.item?.name; } catch { }
        bool flash = item != null && item.StartsWith("ItemFlashLight", StringComparison.Ordinal);
        if (_flashHeld && !flash && _p.Active(Location6Profile.ContinueScene)) SceneBeats.Once("flash_gone", S("b.flash_gone"));
        _flashHeld = flash;

        Cage();
        Lamp();
        Talk();
        Console(anim, now);

        if (Anim(anim, "KeyGive"))
        {
            if (_keyGiveAt < 0f) _keyGiveAt = now;
            SceneBeats.Once("key_give", S("b.key_give"));
        }
        if (_keyGiveAt > 0f && !SceneBeats.HasFired("ring_give") && !SceneBeats.HasFired("ring_on")
            && (now - _keyGiveAt >= 4.6f || PersonClip() == "Player IdleRing"))
            SceneBeats.Once("ring_give", S("b.ring_give"));
        if (Anim(anim, "UseRing")) SceneBeats.Once("ring_on", S("b.ring_on"));
        if (Anim(anim, "TakeConsole"))
        {
            if (_takeAt < 0f) _takeAt = now;
            SceneBeats.Once("console_take", S("b.console_take"));
        }
        if (_takeAt > 0f && !_opened && (ConsoleSound(null, "Console Open", out _) || now - _takeAt >= 1.6f)) _opened = true;
        if (Anim(anim, "DropConsole")
            || (_screenOn && !SceneBeats.HasFired("drop") && PersonClip() == "Player DropConsole"))
            SceneBeats.Once("drop", S("b.drop"));
    }

    private void Cage()
    {
        if (!_standing)
        {
            var head = _p.O.Go(Location6Profile.CageBody + "/Armature/Hips/Spine/Chest/Neck2/Neck1/Head");
            try
            {
                float hy = head != null ? head.transform.position.y : 0f;
                if (head != null && hy < -2.05f) _sawSitting = true;
                if (head != null && _sawSitting && hy > -1.9f) _standing = true;
            }
            catch { }
        }
        string clip = SceneBeats.HasFired("cage_stands") && SceneBeats.HasFired("cage_back") ? null : CageClip();
        if (_sawSitting && (_standing || clip == "Mita StandUp")) CageAct("cage_stands", S("b.cage_stands"), S("a.stands"), "wstaje");
        if (_p.LineShowing(18)) CageAct("point_key", S("b.point_key"), null, "wskazuje");
        if (_p.LineShowing(49) && !SceneBeats.HasFired("point_console"))
        {
            SceneBeats.Once("point_console", Dir(S("b.point_console"), CageHead()));
            CharacterSight.NoteDescribed("mita_klatka");
        }
        if (!SceneBeats.HasFired("cage_back") && clip == "Mita StartBack")
        {
            SceneBeats.Once("cage_back", Dir(S("b.cage_back"), CageHead()));
            CharacterSight.NoteDescribed("mita_klatka");
        }
    }

    private void Lamp()
    {
        bool on = _p.LampOn;
        bool lookNow = (on && !_lampWas) || (_lampMissed && on && !SceneBeats.HasFired("lamp_seen"));
        if (lookNow)
        {
            var lamp = _p.O.Go(Location6Profile.LampPoint);
            Vector3 pos = new(17.2f, -1.8f, -16.19f);
            try { if (lamp != null) pos = lamp.transform.position; } catch { }
            bool seen = Seen(pos, lamp, 14f);
            if (on && !_lampWas)
            {
                if (seen) SceneBeats.Once("lamp", S("b.lamp"));
                else if (!SceneBeats.HasFired("lamp"))
                {
                    SceneBeats.Skip("lamp");
                    _lampMissed = true;
                    ModLog.Line("BEAT", "lamp: poza kadrem (zdanie przy pierwszym zobaczeniu, póki świeci)");
                }
            }
            else if (seen) SceneBeats.Once("lamp_seen", S("d.lamp"));
        }
        _lampWas = on;
    }

    private void Talk()
    {
        if (SceneBeats.HasFired("icon")) return;
        if (!_p.Active(Location6Profile.Talk)) return;
        if (CharacterSight.InView("mita_klatka")) SceneBeats.Once("icon", S("b.icon"));
    }

    private void Console(string anim, float now)
    {
        var s = _p.Screen;
        bool roomWork = _p.Active(Location6Profile.RoomWork);
        if (roomWork && !_screenOn) _screenOn = true;
        if (s != null && roomWork && _readyAt < 0f)
        {
            bool ready = false;
            try { ready = s.stopActive && !s.playerWhoBusy && !s.mitaBusy; } catch { }
            if (ready) { _readyAt = now; ModLog.Line("BEAT", "ekran: gotowość (przycisk wciśnięty, ludzie na ekranie wolni)"); }
        }
        if (_readyAt > 0f)
        {
            float t = now - _readyAt;
            if (t >= 1.4f) SceneBeats.Once("screen_stop", S("b.screen_stop"));
            if (t >= 1.4f && roomWork && !SceneBeats.HasFired("screen_look") && !SceneBeats.HasFired("screen_off"))
            {
                bool look = ConsoleSound("Audio/Audio LookMita", null, out bool found);
                if (look || (!found && t >= 3.25f)) SceneBeats.Once("screen_look", S("b.screen_look"));
            }
            if (t >= 5.6f || (_screenOn && !roomWork)) SceneBeats.Once("screen_off", S("b.screen_off"));
        }
    }
}
#endif
