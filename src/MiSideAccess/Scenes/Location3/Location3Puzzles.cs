using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.Scenes.Location3;

internal sealed class CutPuzzle : IPuzzle
{
    private readonly Location3Profile _p;
    private bool _wasPlaying;
    private bool _lastDown;
    private bool _lastAuto;
    private bool _finished;

    public CutPuzzle(Location3Profile p) { _p = p; }

    public void Reset()
    {
        _wasPlaying = false;
        _lastDown = true;
        _lastAuto = false;
        _finished = false;
        Words = 0;
        LastWordDown = true;
    }

    public string Id => "krojenie";

    private Location3CutCarrot Comp => _p.O.Comp<Location3CutCarrot>(Location3Profile.CutCarrot);

    public bool Playing
    {
        get
        {
            var c = Comp;
            try { return c != null && c.play; } catch { return false; }
        }
    }

    public int Moves { get { var c = Comp; try { return c != null ? c.indexTimeCut : 0; } catch { return 0; } } }

    public int Fallen { get { var c = Comp; try { return c != null ? c.indexCarrotFall : 0; } catch { return 0; } } }

    public bool PhaseDown { get { var c = Comp; try { return c == null || c.keyDown; } catch { return true; } } }

    public bool Auto { get { var c = Comp; try { return c != null && c.autoCut; } catch { return false; } } }

    public int Words { get; private set; }

    public bool LastWordDown { get; private set; } = true;

    public bool Active => Playing;

    public IReadOnlyList<(string Key, string State)> Snapshot() => new List<(string, string)> { ("ruchy", Moves.ToString()) };

    public List<string> Diff(IReadOnlyList<(string Key, string State)> before, IReadOnlyList<(string Key, string State)> after) => new();

    public string Describe()
    {
        if (_finished) return Location3Strings.Get("cut.done");
        int fallen = Fallen;
        bool playing = Playing;
        if (!playing && fallen == 0) return Location3Strings.Get("d.board_cooking");
        string state;
        if (fallen <= 0) state = Location3Strings.Get("cut.state0");
        else
        {
            float f = fallen / 17f;
            string part = f < 0.2f ? "cut.p1" : f < 0.38f ? "cut.p2" : f < 0.62f ? "cut.p3" : f < 0.85f ? "cut.p4" : "cut.p5";
            state = Location3Strings.F("cut.state", Location3Strings.Get(part));
        }
        if (playing) state += " " + (Auto ? Location3Strings.Get("cut.now_auto") : Location3Strings.F("cut.now", DirWord(PhaseDown)));
        return state;
    }

    private static string DirWord(bool down) => Location3Strings.Get(down ? "cut.down" : "cut.up");

    public string HoldSentence() => Auto ? Location3Strings.Get("cut.hold_auto") : Location3Strings.F("cut.hold", DirWord(PhaseDown));

    public void Tick()
    {
        bool playing = Playing;
        if (playing && !_wasPlaying)
        {
            _lastDown = PhaseDown;
            _lastAuto = Auto;
            LastWordDown = _lastDown;
            ModLog.Line("CUT", $"start, ruch {Moves + 1}, faza {(_lastDown ? "w dół" : "w górę")}");
            SceneBeats.Once("cut_start", Location3Strings.Get("cut.start"));
            GameplayGate.MarkHoldAnnounced();
        }
        else if (playing)
        {
            bool down = PhaseDown, auto = Auto;
            if (auto != _lastAuto)
            {
                _lastAuto = auto;
                ModLog.Line("CUT", auto ? $"ruch {Moves + 1}: gra prowadzi nóż sama, strzałka schowana" : $"ruch {Moves + 1}: strzałka wraca");
                if (!auto) { _lastDown = down; Word(down); }
            }
            else if (down != _lastDown)
            {
                _lastDown = down;
                if (!auto) Word(down);
            }
        }
        if (!playing && _wasPlaying)
        {
            _finished = Moves >= 34 || _p.Active(Location3Profile.Q4);
            ModLog.Line("CUT", $"koniec, ruchów {Moves}, kawałków {Fallen}");
            if (_finished) SceneBeats.Once("cut_done", Location3Strings.Get("cut.done"));
        }
        _wasPlaying = playing;
    }

    private void Word(bool down)
    {
        string text = Location3Strings.Get(down ? "cut.down" : "cut.up");
        Words++;
        LastWordDown = down;
        ModLog.Line("CUT", $"ruch {Moves + 1}: {text}");
        Speech.Say(text, interrupt: true, context: "puzzle", allowRepeat: true, valid: Speech.NoReturn);
    }
}

internal sealed class VentPuzzle : IPuzzle
{
    private readonly Location3Profile _p;
    private bool _opened;
    private bool _hand;
    private Text _handText;

    public VentPuzzle(Location3Profile p) { _p = p; }

    public void Reset()
    {
        _opened = false;
        _hand = false;
        _handText = null;
    }

    public string Id => "kratka";

    private Transform Vents
    {
        get
        {
            var go = _p.FindObject(Location3Furniture.VentsPath);
            try { return go != null ? go.transform : null; } catch { return null; }
        }
    }

    private bool ChildActive(string rel)
    {
        var v = Vents;
        if (v == null) return false;
        try { var t = v.Find(rel); return t != null && t.gameObject.activeInHierarchy; } catch { return false; }
    }

    private string TextAt(string rel)
    {
        var v = Vents;
        if (v == null) return null;
        try
        {
            var t = v.Find(rel)?.GetComponent<Text>();
            string s = UiText.Collapse(t?.text ?? string.Empty);
            return s.Length == 0 ? null : s;
        }
        catch { return null; }
    }

    public bool Opened => _opened;

    public bool StackVisible => ChildActive("Catridges/CanvasCatridge");

    public GameObject StackObject
    {
        get
        {
            var v = Vents;
            try { return v?.Find("Catridges")?.gameObject; } catch { return null; }
        }
    }

    public List<string> StackNames()
    {
        var list = new List<string>();
        for (int i = 1; i <= 9; i++)
        {
            string s = TextAt($"Catridges/CanvasCatridge/Frame{i}/TextName");
            if (!string.IsNullOrEmpty(s)) list.Add(s);
        }
        return list;
    }

    public string HandName()
    {
        var t = HandText();
        if (t == null) return null;
        try
        {
            string s = UiText.Collapse(t.text ?? string.Empty);
            return s.Length == 0 ? null : s;
        }
        catch { return null; }
    }

    private Text HandText()
    {
        try { if (_handText != null && WorldRefs.Alive(_handText)) return _handText; } catch { }
        _handText = null;
        try
        {
            var v = Vents;
            var t = v?.Find("Catridge/CanvasCatridge/Frame/TextName")?.GetComponent<Text>();
            if (t != null) { _handText = t; return t; }
        }
        catch { }
        try
        {
            var l3 = UnityEngine.Object.FindObjectOfType<Il2Cpp.Location3>();
            var arr = l3?.textesName;
            if (arr != null && arr.Length > 0 && arr[0] != null) { _handText = arr[0]; return _handText; }
        }
        catch { }
        return null;
    }

    public bool Active => _opened;

    public IReadOnlyList<(string Key, string State)> Snapshot() => new List<(string, string)> { ("otwarta", _opened ? "tak" : "nie") };

    public List<string> Diff(IReadOnlyList<(string Key, string State)> before, IReadOnlyList<(string Key, string State)> after) => new();

    public string Describe()
    {
        var names = StackNames();
        return names.Count == 0 ? Location3Strings.Get("d.cartridges_none") : Location3Strings.F("d.cartridges", string.Join(", ", names));
    }

    public void Tick()
    {
        bool take = ChildActive("3D HintKey Take");
        bool stop = ChildActive("3D HintKey Stop");
        if (_handText == null && (take || stop || ChildActive("Catridge"))) HandText();
        if ((take || stop) && !_opened)
        {
            _opened = true;
            var names = StackNames();
            ModLog.Line("VENT", "kratka odsunięta, naklejki stosu: " + string.Join(", ", names));
            SceneBeats.Once("vent_open", Location3Strings.F("b.vent_open", names.Count == 0 ? "?" : string.Join(", ", names)));
        }
        if (stop && !_hand)
        {
            _hand = true;
            string name = HandName();
            ModLog.Line("VENT", "kartridż w dłoni: " + (name ?? "(bez napisu)"));
            if (!string.IsNullOrEmpty(name)) SceneBeats.Once("cart_hand", Location3Strings.F("b.cartridge_hand", name));
        }
    }
}

internal sealed class LedWalk
{
    private readonly Location3Profile _p;
    private bool _started;

    public LedWalk(Location3Profile p) { _p = p; }

    public void Reset()
    {
        _started = false;
        Finished = false;
    }

    private Location3WalkToToilet Comp => _p.O.Comp<Location3WalkToToilet>(Location3Profile.WalkToToilet);

    public bool Walking
    {
        get
        {
            if (!_p.Active(Location3Profile.WalkToToilet)) return false;
            var c = Comp;
            try { return c != null && c.enabled && c.walkDistance < 0.999f; } catch { return false; }
        }
    }

    public bool Finished { get; private set; }

    public bool Started => _started;

    public float Progress { get { var c = Comp; try { return c != null ? c.walkDistance : 0f; } catch { return 0f; } } }

    public void Tick()
    {
        bool walking = Walking;
        if (walking && !_started)
        {
            _started = true;
            ModLog.Line("LED", "start prowadzenia");
            SceneBeats.Once("led_start", Location3Strings.Get("b.led_start"));
            GameplayGate.MarkHoldAnnounced();
        }
        if (!_started || Finished) return;
        var c = Comp;
        bool main = false, toilet = false;
        try { if (c != null) { main = c.doorMainOpen; toilet = c.doorToiletOpen; } } catch { }
        if (main) SceneBeats.Once("led_main", Location3Strings.Get("b.led_door_bedroom"));
        if (toilet) SceneBeats.Once("led_toilet", Location3Strings.Get("b.led_door_toilet"));
        if (!walking)
        {
            Finished = true;
            ModLog.Line("LED", $"koniec prowadzenia, postęp {Progress:F2}");
            SceneBeats.Once("led_end", Location3Strings.Get("b.led_end"));
        }
    }
}
