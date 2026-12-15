#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location8;

internal sealed class Location8Grab
{
    private readonly Location8Profile _p;

    public Location8Grab(Location8Profile p) { _p = p; }

    private static string S(string key) => Location8Strings.Get(key);

    private bool _was;
    private string _resumeKey, _resumeMode;
    private float _endAt = -1f;
    private float _startAt = -1f;
    private bool _said;

    public float KeySaidAt { get; private set; } = -1f;

    public int Count { get; private set; }

    public void Reset()
    {
        _was = false;
        _resumeKey = null;
        _resumeMode = null;
        _endAt = -1f;
    }

    public bool Holding
    {
        get
        {
            try
            {
                var pm = WorldRefs.PlayerMove;
                var a = pm != null && pm.animationRun ? pm.scrAnimationNow : null;
                string start = a?.animationStart?.name, loop = a?.animationLoop?.name;
                if ((start != null && start.Contains("MitaTakeMe")) || (loop != null && loop.Contains("MitaHold"))) return true;
                var life = _p.SmallLife;
                return life != null && life.molest && pm != null && pm.animationRun;
            }
            catch { return false; }
        }
    }

    public bool IsReleaseHint(Interface_KeyHint_Key h)
    {
        try
        {
            string path = UI.UiText.PathOf(h.gameObject);
            return path != null && path.Contains("Interface/Molest/2D HintKey Drop");
        }
        catch { return false; }
    }

    public Interface_KeyHint_Key ReleaseHint()
    {
        foreach (var path in new[] { "Acts/Interface/Molest/2D HintKey Drop", "Acts/Interface/Molest/2D HintKey Drop OneTime" })
        {
            var h = _p.O.Comp<Interface_KeyHint_Key>(path);
            if (h != null && KeyHintWatcher.VisibleNow(h)) return h;
        }
        return null;
    }

    public void Tick()
    {
        bool now = Holding;
        if (now && !_was)
        {
            Count++;
            try
            {
                if (Locomotion.Active && Locomotion.CurrentTarget != null && Locomotion.Mode != "teleport")
                {
                    _resumeKey = Locomotion.CurrentTarget.Key;
                    _resumeMode = Locomotion.Mode;
                }
            }
            catch { }
            ModLog.Line("GRAB", $"chwyt {Count}{(_resumeKey != null ? $"; marsz do wznowienia: {_resumeKey} ({_resumeMode})" : string.Empty)}{(A11y.RealTime.EscapeGuide.Active ? "; w czasie ucieczki" : string.Empty)}");
            _startAt = Time.realtimeSinceStartup;
            _said = A11y.RealTime.EscapeGuide.Active;
            KeySaidAt = -1f;
            try { Story.CharacterSight.Hide(Location8Profile.SmallKey, 6f, "chwyt: mówi zdanie o chwycie"); } catch { }
        }
        if (now && !_said)
        {
            var h = ReleaseHint();
            float age = Time.realtimeSinceStartup - _startAt;
            if (h != null || age > 2f)
            {
                _said = true;
                string key = null;
                try { if (h != null) key = KeyHintWatcher.TextFor(h).Key; } catch { }
                string text = string.IsNullOrEmpty(key) ? S("grab.start") : Location8Strings.F("grab.start_key", key);
                if (!string.IsNullOrEmpty(key)) KeySaidAt = Time.realtimeSinceStartup;
                ModLog.Line("GRAB", FormattableString.Invariant($"zdanie o chwycie po {age:F2} s: {text}"));
                Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, urgent: true, valid: () => Holding);
                History.Add(text);
            }
        }
        if (!now && _was) { _endAt = Time.realtimeSinceStartup; ModLog.Line("GRAB", FormattableString.Invariant($"koniec chwytu {Count} po {_endAt - _startAt:F2} s")); }
        _was = now;

        if (_resumeKey != null && _endAt > 0f && GameplayGate.Mode == GameplayMode.Walk && Time.realtimeSinceStartup - _endAt > 0.4f)
        {
            string key = _resumeKey, mode = _resumeMode;
            _resumeKey = null;
            _endAt = -1f;
            if (A11y.RealTime.EscapeGuide.Active || Locomotion.Active) return;
            Targets.RefreshNow();
            var t = Targets.ByKey(key);
            if (t == null && key.StartsWith("way:", StringComparison.Ordinal))
            {
                t = Targets.All.FirstOrDefault(x => x.GameWay != null);
                if (t != null) ModLog.Line("GRAB", $"marsz do wznowienia: celu {key} już nie ma; dalsza droga prowadzi teraz do {t.Key}");
            }
            if (t == null) { ModLog.Line("GRAB", $"marsz do wznowienia: celu {key} już nie ma na liście"); return; }
            ModLog.Line("GRAB", $"wznowienie marszu: {t.Name} ({mode})");
            Speech.Say(S("grab.resume"), interrupt: false, context: "walk-nav", allowRepeat: true);
            if (mode == "pass") Locomotion.Pass(t); else Locomotion.Go(t);
        }
    }
}
#endif
