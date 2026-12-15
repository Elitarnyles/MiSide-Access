using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location4;

internal sealed class Location4Wardrobe
{
    private readonly Location4Profile _p;

    public Location4Wardrobe(Location4Profile p) { _p = p; }

    private float _prevProgress = -1f;
    private float _changedAt = -1f;
    private int _saidState = -1;
    private bool _movingSaid;
    private bool _choiceSeen;
    private float _lockSaidAt = float.NegativeInfinity;

    internal int StateSaid { get; private set; }
    internal int LockSaid { get; private set; }

    public void Reset()
    {
        _prevProgress = -1f;
        _changedAt = -1f;
        _saidState = -1;
        _movingSaid = false;
        _choiceSeen = false;
        _lockSaidAt = float.NegativeInfinity;
        StateSaid = 0;
        LockSaid = 0;
    }

    private static string S(string key) => Location4Strings.Get(key);

    internal ObjectAnimationPlayerHold Hold => _p.O.Comp<ObjectAnimationPlayerHold>(Location4Profile.HoldScarf);

    public bool Holding
    {
        get
        {
            var h = Hold;
            if (h == null) return false;
            try
            {
                if (h.ready) return false;
                var pm = WorldRefs.PlayerMove;
                if (pm == null || !pm.animationRun || !pm.animationLoopRun) return false;
                var now = pm.scrAnimationNow;
                return now != null && now.gameObject.Pointer == h.gameObject.Pointer;
            }
            catch { return false; }
        }
    }

    internal float Progress
    {
        get
        {
            var h = Hold;
            if (h == null) return 0f;
            try { return Mathf.Clamp01(h.animationTimeHoldNow); } catch { return 0f; }
        }
    }

    internal Location4ChangeSide Choice => _p.O.Comp<Location4ChangeSide>(Location4Profile.ChangeSide);

    public bool ChoiceOpen
    {
        get
        {
            if (!_p.O.Active(Location4Profile.ChangeSide)) return false;
            var c = Choice;
#if DEMO
            try { return c != null && !c.click; } catch { return false; }
#else
            return c != null && (KeyVisible(Location4Profile.HintYes) || KeyVisible(Location4Profile.HintDeny));
#endif
        }
    }

#if FULL
    private bool KeyVisible(string rel)
    {
        var h = _p.O.Comp<Interface_KeyHint_Key>(rel);
        if (h == null) return false;
        try { return h.gameObject.activeInHierarchy && KeyHintWatcher.VisibleNow(h); } catch { return false; }
    }

    internal bool LockShown
    {
        get
        {
            try { return Choice != null && Choice.lockYes && _p.O.Active(Location4Profile.Board + "/Lock"); } catch { return false; }
        }
    }

    internal string BoardText()
    {
        if (!_p.O.Active(Location4Profile.Board)) return null;
        var c = Choice;
        if (c == null) return null;
        var rows = new List<string>();
        for (int i = 1; i <= 6; i++)
        {
            string row = null;
            try
            {
                var tx = _p.O.Comp<UnityEngine.UI.Text>($"{Location4Profile.Board}/CaseKey/Task {i}/Text");
                row = UI.UiText.NormalizeCase(tx?.text ?? string.Empty).TrimEnd('.', '!', ' ');
            }
            catch { }
            if (string.IsNullOrEmpty(row)) continue;
            string mark = S("w.board_empty");
            try
            {
                var img = c.taskSprites[i - 1];
                var sp = img != null && img.enabled && img.gameObject.activeInHierarchy ? img.sprite : null;
                if (sp != null && c.spriteReadyTask != null && sp.Pointer == c.spriteReadyTask.Pointer) mark = S("w.board_tick");
                else if (sp != null && (sp.name ?? string.Empty).EndsWith("1_3", StringComparison.Ordinal)) mark = S("w.board_cross");
            }
            catch { }
            rows.Add(Location4Strings.F("w.board_row", row, mark));
        }
        if (rows.Count == 0) return null;
        string text = string.Join("; ", rows) + ".";
        if (_p.O.Active(Location4Profile.Board + "/Lock")) text += " " + S("w.board_lock");
        return text;
    }
#endif

    private static int StateOf(float p) => p < 0.02f ? 0 : p < 1f / 3f ? 1 : p < 2f / 3f ? 2 : p < 0.999f ? 3 : 4;

    private string StateText() => S("w.state" + StateOf(Progress));

    public string HoldSentence()
    {
        string hint = KeyHintWatcher.Sentence(wait: true);
        return StateText() + " " + (hint ?? S("w.hold"));
    }

    public string ChoiceSentence() => KeyHintWatcher.Sentence(wait: true) ?? S("w.choice");

    public void Tick()
    {
        float now = Time.realtimeSinceStartup;
        if (Holding)
        {
            float p = Progress;
            if (_prevProgress < 0f) { _prevProgress = p; _saidState = StateOf(p); }
            if (p > _prevProgress + 0.001f)
            {
                _changedAt = now;
                if (!_movingSaid)
                {
                    _movingSaid = true;
                    Say(S("w.moving"), "pierwsze uchylenie");
                }
            }
            _prevProgress = p;
            if (_changedAt > 0f && now - _changedAt >= 0.3f)
            {
                _changedAt = -1f;
                int st = StateOf(p);
                if (st != _saidState) { _saidState = st; StateSaid++; Say(StateText(), $"postęp {p:F2}"); }
            }
        }

        if (ChoiceOpen)
        {
            if (!_choiceSeen) { _choiceSeen = true; ModLog.Line("WARDROBE", "wybór na ekranie"); }
            bool locked = false;
            try { locked = Choice.lockYes; } catch { }
            if (locked && Keys.GamePressed(KeyCode.E) && now - _lockSaidAt > 0.5f)
            {
                _lockSaidAt = now;
                LockSaid++;
                ModLog.Line("WARDROBE", "E przy kłódce");
                Speech.SayVerbatim(S("w.locked"), "walk-nav");
            }
        }
    }

    private void Say(string text, string why)
    {
        ModLog.Line("WARDROBE", $"{why}: {text}");
        Speech.Say(text, interrupt: false, context: "puzzle", allowRepeat: true);
    }
}
