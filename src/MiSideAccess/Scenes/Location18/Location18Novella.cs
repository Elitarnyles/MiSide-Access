#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.UI;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location18;

internal sealed class Location18Novella : IMinigame
{
    private readonly Location18Profile _p;

    public Location18Novella(Location18Profile p) { _p = p; }

    public string Id => "nowela";
    public bool KeepsWalkFamily => true;
    public bool QuietRound => false;

    private static string S(string key) => Location18Strings.Get(key);
    private static string F(string key, params object[] a) => Location18Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    internal static bool EnterNext
    {
        get { try { return Settings.NovelEnterNext.Value; } catch { return true; } }
    }

    public string HoldSentence => S(EnterNext ? "hold" : "hold_space");
    public string Controls => S(EnterNext ? "controls" : "controls_space");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    private Location18_Novella _n;
    private float _nAt = float.NegativeInfinity;

    internal Location18_Novella Nov
    {
        get
        {
            if (_n != null && WorldRefs.Alive(_n)) return _n;
            _n = null;
            if (Now - _nAt < 0.5f) return null;
            _nAt = Now;
            _n = _p.O.Root != null ? _p.O.Root.GetComponent<Location18_Novella>() : null;
            if (_n == null)
            {
                try
                {
                    foreach (var c in Resources.FindObjectsOfTypeAll<Location18_Novella>())
                        if (c != null && c.gameObject.scene.buildIndex == SceneKind.ThirteenthLocationIndex) { _n = c; break; }
                }
                catch { }
            }
            return _n;
        }
    }

    public bool Active => Nov != null;

    private Location18_TicTacToe Board => _p.O.Comp<Location18_TicTacToe>("Quest/Interface Game TicTacToe");

    private Location18_ButtonPointer Arrow(bool left) => _p.O.Comp<Location18_ButtonPointer>(left ? "Novella/Interface2D SizeInterface/ButtonPointer Left" : "Novella/Interface2D SizeInterface/ButtonPointer Right");

    internal int LinesSaid { get; private set; }
    internal int Skipped3D { get; private set; }
    internal int EnterAdvances { get; private set; }
    internal int SpaceHints { get; private set; }
    internal int PlayerMoves { get; private set; }
    internal int MitaMoves { get; private set; }
    internal bool ChoiceMade { get; private set; }
    internal bool BoardDone { get; private set; }
    internal bool FlashTaken { get; private set; }
    internal bool FlashSeen { get; private set; }
    internal bool AutoUsed { get; private set; }
    internal bool BoardWaiting => BoardTurn();
    internal bool ChoiceOpen => ChoiceActive();
    internal bool CanAdvanceNow { get { var n = Nov; try { return n != null && n.controllDialogue && n.dialogueShow && n.timeWasObject <= 0f; } catch { return false; } } }
    internal bool Printing { get { var n = Nov; try { return n != null && n.playPrint; } catch { return false; } } }
    internal bool FlashVisible => FlashActive();
    internal int LastLineIndex => _lastIndex;

    public void Reset()
    {
        _n = null;
        _nAt = float.NegativeInfinity;
        _key = null;
        _lastLabelSpeaker = -1;
        _lastIndex = -1;
        _line = _prevLine = null;
        _bg = null;
        _mitaShow = _youShow = false;
        _mitaSprite = null;
        _mitaLookSaid = _youLookSaid = false;
        _advanceAt = float.NegativeInfinity;
        _spaceHintSaid = false;
        _spaceCheckAt = -1f;
        _choiceSel = 0;
        _choiceWas = false;
        _boardWas = false;
        _cells = new int[9];
        _cursor = 4;
        _turnSaid = 0;
        _boardAskAt = -10f;
        _flashWas = false;
        _itemSel = -1;
        _mita3dWas = _brokeWas = _handWas = _edgeSaid = false;
        _printWas = false;
        _waitLogged = null;
        _vis.Clear();
        _recentVis.Clear();
        _visAt = -1f;
        _holdForTurn = false;
        LinesSaid = Skipped3D = EnterAdvances = SpaceHints = PlayerMoves = MitaMoves = 0;
        ChoiceMade = BoardDone = FlashTaken = FlashSeen = AutoUsed = false;
    }

    public void OnStart() => ModLog.Line("NOVELLA", "nowela: moduł rusza (klawisze moda w ramce tekstu)");

    public void OnStop() => ModLog.Line("NOVELLA", $"nowela: moduł kończy się (kwestii {LinesSaid}, pominiętych z bloku 3D {Skipped3D}, Enterów dalej {EnterAdvances}, ruchów gracza {PlayerMoves}, Mity {MitaMoves})");

    private string _key, _line, _prevLine;
    private int _lastLabelSpeaker = -1, _lastIndex = -1;
    private float _advanceAt = float.NegativeInfinity;
    private bool _printWas;

    private static int SpeakerIndex(Location18_Novella n, Location18_Dialogue_Dialogue block)
    {
        try
        {
            var who = block?.personageSpeak;
            var ps = n.personages;
            if (who == null || ps == null) return -1;
            for (int i = 0; i < ps.Length; i++) if (ps[i] != null && ps[i].Pointer == who.Pointer) return i;
        }
        catch { }
        return -1;
    }

    private static string Label(int speaker)
    {
        switch (speaker)
        {
            case 2:
            {
                string s = null;
                try { s = UiText.Collapse(GlobalLanguage.GetString("Names", 2)); } catch { }
                return string.IsNullOrEmpty(s) || UiText.IsMissingTranslation(s) ? S("lbl.thoughts") : s;
            }
            case 1: return Dialogue3DReader.PlayerLabel();
            case 0:
            {
                string s = null;
                try { s = UiText.Collapse(GlobalLanguage.GetString("Names", 0)); } catch { }
                return string.IsNullOrEmpty(s) || UiText.IsMissingTranslation(s) ? S("lbl.mita") : s;
            }
            default: return null;
        }
    }

    private static string CleanLine(string raw)
    {
        string s = DialogueReader.Clean(raw ?? string.Empty).Trim();
        if (s.StartsWith(">", StringComparison.Ordinal) && s.EndsWith("<", StringComparison.Ordinal) && s.Length > 2) s = s.Substring(1, s.Length - 2).Trim();
        return s;
    }

    private void LineTick(Location18_Novella n)
    {
        Location18_Dialogue d;
        int bi, li;
        bool show;
        try { d = n.dialoguePlay; bi = n.indexDialogue; li = n.indexStringDialogue; show = n.dialogueShow; } catch { return; }
        if (d == null || !show) return;
        string key = d.Pointer.ToString("x") + ":" + bi + ":" + li;
        if (key == _key) return;
        Location18_Dialogue_Dialogue block = null;
        int index = -1;
        try
        {
            var ds = d.dialogues;
            if (ds != null && bi >= 0 && bi < ds.Length) block = ds[bi];
            var ix = block?.indexStrings;
            if (ix != null && li >= 0 && li < ix.Length) index = ix[li].index;
        }
        catch { }
        int speaker = SpeakerIndex(n, block);
        string raw = null;
        try { raw = n.textNeed; } catch { }
        if (string.IsNullOrWhiteSpace(raw)) return;
        _key = key;
        _lastIndex = index;
        if (speaker == 3)
        {
            Skipped3D++;
            ModLog.Line("NOVELLA", $"wiersz {index} z bloku postaci trójwymiarowej pominięty (czyta go czytnik kwestii w świecie)");
            return;
        }
        string line = CleanLine(raw);
        if (line.Length == 0) return;
        string label = speaker != _lastLabelSpeaker ? Label(speaker) : null;
        _lastLabelSpeaker = speaker;
        string spoken = label == null ? line : Localization.Strings.T("msg.speaker_line", label, line);
        _prevLine = _line;
        _line = Localization.Strings.T("msg.speaker_line", Label(speaker) ?? string.Empty, line);
        bool byPlayer = Now - _advanceAt < 0.8f;
        LinesSaid++;
        string prefix = TakeVisual(byPlayer);
        ModLog.Line("NOVELLA", $"wiersz {index} [{key}] (mówi {speaker}){(byPlayer ? ", po naciśnięciu" : string.Empty)}{(prefix != null ? ", z opisem obrazu przed kwestią" : string.Empty)}: {line}");
        Speech.Say(prefix != null ? prefix + " " + spoken : spoken, interrupt: byPlayer, context: "dialogue", allowRepeat: true);
        History.Add(_line);
        Dialogue3DReader.NoteNarration();
    }

    private string _bg, _mitaSprite;
    private bool _mitaShow, _youShow, _mitaLookSaid, _youLookSaid;
    private bool _mita3dWas, _brokeWas, _handWas, _edgeSaid;

    private readonly List<(string Text, bool Important)> _vis = new();
    private readonly List<(string Text, double At, bool Important)> _recentVis = new();
    private float _visAt = -1f;
    private bool _holdForTurn;

    private void Short(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("BEAT", $"l18: {text}");
        if (_vis.Count == 0) _visAt = Now;
        _vis.Add((text, false));
    }

    private void Important(string id, string text)
    {
        if (!SceneBeats.Important(id, text, speak: false)) return;
        if (_vis.Count == 0) _visAt = Now;
        _vis.Add((SceneBeats.LastImportantText ?? text, true));
    }

    private string TakeVisual(bool byPlayer)
    {
        var parts = new List<string>();
        if (byPlayer)
        {
            double clock = Speech.Clock;
            foreach (var r in _recentVis)
                if (clock - r.At < 8.0 && !Speech.HeardFully(r.Text, r.At - 0.05)) parts.Add(r.Text);
        }
        _recentVis.Clear();
        foreach (var v in _vis) parts.Add(v.Text);
        _vis.Clear();
        _visAt = -1f;
        _holdForTurn = false;
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    private void FlushVisual()
    {
        if (_vis.Count == 0) return;
        float wait = _holdForTurn ? 2.5f : 0.6f;
        if (Now - _visAt < wait) return;
        _holdForTurn = false;
        bool imp = _vis.Any(v => v.Important);
        string text = string.Join(" ", _vis.Select(v => v.Text));
        _vis.Clear();
        _visAt = -1f;
        Speech.Track(text);
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: imp ? -1 : 1, important: imp);
        _recentVis.Add((text, Speech.Clock, imp));
        if (_recentVis.Count > 6) _recentVis.RemoveAt(0);
    }

    private static string BackgroundOf(Location18_Novella n)
    {
        try
        {
            var s = n.spriteBackground;
            if (s != null) return s.name;
            var b = n.background?.sprite;
            return b != null ? b.name : null;
        }
        catch { return null; }
    }

    internal static string Where(Location18_Personage p)
    {
        float x = 0f, sc = 1f, anchor = 0.5f;
        try
        {
            var rt = p.spritePersonage.GetComponent<RectTransform>();
            x = p.timeAnimationMove < 1f ? p.positionMoveNeed : rt.anchoredPosition.x;
            sc = p.timeAnimationScale < 1f ? p.scaleNeed : rt.localScale.x;
            anchor = p.timeAnimationPivot < 1f ? p.positionPivotNeed : rt.anchorMin.x;
        }
        catch { }
        string side = anchor < 0.25f ? S("p.edge") : x < -150f ? S("p.left") : x > 150f ? S("p.right") : S("p.center");
        return sc >= 1.35f ? side + ", " + S("p.near") : side;
    }

    private static string Mood(Location18_Personage p)
    {
        try { var s = p.spriteNeed; return s != null ? S("p.mood." + s.name) : null; } catch { return null; }
    }

    private static string MoodBeat(Location18_Personage p)
    {
        try { var s = p.spriteNeed; return s != null ? S("p.beat." + s.name) ?? Mood(p) : null; } catch { return null; }
    }

    private static string Is(string who, Location18_Personage p) =>
        F("p.is", S(who), Mood(p) ?? string.Empty, Where(p)).Replace("  ", " ").Replace(", .", ".");

    private void VisualTick(Location18_Novella n)
    {
        string bg = BackgroundOf(n);
        bool bgChanged = bg != null && bg != _bg;
        if (bgChanged)
        {
            string was = _bg;
            _bg = bg;
            ModLog.Line("NOVELLA", $"tło: {bg}");
            if (bg == "Novella Hall" && was == "Novella LightEyes") Important("l18.flat", S(EnterNext ? "w.flat" : "w.flat_space"));
            else if (was != null)
            {
                if (bg == "Novella Hall" && SceneBeats.HasFired("l18.broke") && !SceneBeats.HasFired("l18.glitch")) Important("l18.glitch", S("w.glitch"));
                Short(S("bg.short." + bg) ?? S("bg.unknown"));
            }
        }
        bool m3 = _p.O.Active("Quest/Mita");
        Location18_Personage mita = null, you = null;
        try { var ps = n.personages; if (ps != null && ps.Length > 1) { mita = ps[0]; you = ps[1]; } } catch { }
        if (mita != null)
        {
            bool show = false;
            string spr = null;
            try { show = mita.showSprite; spr = mita.spriteNeed?.name; } catch { }
            if (show && !_mitaShow)
            {
                if (!_mitaLookSaid) { _mitaLookSaid = true; Short(S("p.mita_look")); }
                else if (bgChanged) Short(Is("p.mita", mita));
                else Short(F("p.appears", S("p.mita"), Where(mita) + (Mood(mita) != null ? ", " + Mood(mita) : string.Empty)));
            }
            else if (!show && _mitaShow)
            {
                if (m3) Short(S("w.grab"));
                else if (bg == "Novella Corridor" && !bgChanged && SceneBeats.HasFired("l18.broke")) Important("l18.glitch", S("w.glitch"));
            }
            else if (show && spr != null && spr != _mitaSprite && _mitaSprite != null && MoodBeat(mita) != null && !SceneBeats.HasFired("l18.glitch")) Short(F("p.mood", S("p.mita"), MoodBeat(mita)));
            _mitaShow = show;
            if (spr != null) _mitaSprite = spr;
        }
        if (you != null)
        {
            bool show = false, toEdge = false;
            try { show = you.showSprite; toEdge = you.timeAnimationPivot < 1f && you.positionPivotNeed < 0.25f; } catch { }
            if (show && !_youShow)
            {
                if (!_youLookSaid) { _youLookSaid = true; Short(S("p.you_look")); }
                else if (bgChanged) Short(Is("p.you", you));
                else Short(F("p.appears", S("p.you"), Where(you)));
            }
            else if (show && toEdge && !_edgeSaid) { _edgeSaid = true; Short(S("w.you_edge")); }
            _youShow = show;
        }
        if (m3 && !_mita3dWas) Important("l18.mita3d", S("w.mita3d"));
        if (!m3 && _mita3dWas && !SceneBeats.HasFired("l18.mita3d_gone")) { SceneBeats.Skip("l18.mita3d_gone"); Short(S("w.left")); }
        _mita3dWas = m3;
        bool broke = _p.O.Active("Novella/3D panel Position/3D Panel/Broke");
        if (broke && !_brokeWas) Important("l18.broke", S("w.broke"));
        _brokeWas = broke;
        bool hand = HandActive();
        if (hand && !_handWas) Short(S("w.hand"));
        _handWas = hand;
    }

    private GameObject _handGo;

    private bool HandActive()
    {
        if (_handGo == null || !WorldRefs.Alive(_handGo))
        {
            _handGo = null;
            var q = _p.O.Go("Quest");
            if (q == null) return false;
            try
            {
                var t = q.transform;
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    if (c.name.StartsWith("HandPlayer", StringComparison.Ordinal)) { _handGo = c.gameObject; break; }
                }
            }
            catch { }
        }
        try { return _handGo != null && _handGo.activeInHierarchy; } catch { return false; }
    }

    private int _choiceSel;
    private bool _choiceWas;

    private bool ArrowOn(bool left)
    {
        var a = Arrow(left);
        try { return a != null && a.gameObject.activeInHierarchy && a.active; } catch { return false; }
    }

    private bool ChoiceActive() => ArrowOn(true) || ArrowOn(false);

    private string ArrowText(bool left)
    {
        var a = Arrow(left);
        string s = null;
        try
        {
            foreach (var t in a.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                string v = UiText.NormalizeCase(UiText.Collapse(t.text ?? string.Empty));
                if (v.Length > 0) { s = v; break; }
            }
        }
        catch { }
        if (string.IsNullOrEmpty(s))
        {
            try { s = UiText.NormalizeCase(UiText.Collapse(GlobalLanguage.GetString("LocationDialogue Location18", left ? 111 : 112))); } catch { }

        }
        return string.IsNullOrEmpty(s) ? (left ? "1" : "2") : s.TrimEnd('.');
    }

    private void ChoiceTick()
    {
        bool on = ChoiceActive();
        if (on && !_choiceWas)
        {
            _choiceSel = 0;
            ModLog.Line("NOVELLA", "wybór: dwie strzałki na obrazie");
            bool flashLeft = Walk.Collectibles.Enabled && !FlashSaved();
            ModLog.Line("NOVELLA", $"wybór: rzecz do kolekcji za lewą strzałką {(flashLeft ? "jeszcze do wzięcia, dopisek" : "już w kolekcji albo ustawienie wyłączone, bez dopisku")}");
            Important("l18.choice", F("choice.appear", ArrowText(true), ArrowText(false)) + (flashLeft ? " " + S("choice.flash") : string.Empty));
        }
        _choiceWas = on;
    }

    private static bool FlashSaved()
    {
        try { return GlobalAM.LoadDataStringExists("Flashes", "mtad2"); } catch { return false; }
    }

    private string ChoiceKey(int dir)
    {
        bool left = dir < 0;
        if (!ArrowOn(left)) return F(left ? "choice.left" : "choice.right", "—");
        _choiceSel = left ? -1 : 1;
        return F(left ? "choice.left" : "choice.right", ArrowText(left));
    }

    private string ChoiceEnter()
    {
        if (_choiceSel == 0) return S("choice.none");
        bool left = _choiceSel < 0;
        var a = Arrow(left);
        if (a == null || !ArrowOn(left)) return S("choice.none");
        string text = ArrowText(left);
        try { a.OnPointerDown(null); }
        catch (Exception ex) { ModLog.Call("Location18_ButtonPointer.OnPointerDown", ex); }
        ChoiceMade = true;
        _advanceAt = Now;
        ModLog.Line("NOVELLA", $"wybór: strzałka {(left ? "z lewej" : "z prawej")} kliknięta metodą gry");
        return F("choice.go", text);
    }

    private int[] _cells = new int[9];
    private int _cursor = 4;
    private bool _boardWas;
    private int _turnSaid;
    private float _boardAskAt = -10f;

    private bool BoardOn()
    {
        var b = Board;
        try { return b != null && b.gameObject.activeInHierarchy && !b.destroyGame; } catch { return false; }
    }

    private int[] ReadCells()
    {
        var r = new int[9];
        var b = Board;
        try
        {
            var cc = b?.caseClick;
            if (cc != null) for (int i = 0; i < 9 && i < cc.Count; i++) r[i] = cc[i];
        }
        catch { }
        return r;
    }

    private Location18_TicTacToe_Case CaseAt(int i)
    {
        var b = Board;
        try
        {
            var cs = b?.cases;
            if (cs == null || i >= cs.Count) return null;
            return cs[i]?.GetComponent<Location18_TicTacToe_Case>();
        }
        catch { return null; }
    }

    private bool BoardTurn()
    {
        if (!BoardOn()) return false;
        var b = Board;
        try
        {
            if (b.waitClick) return true;
            for (int i = 0; i < 9; i++) { var c = CaseAt(i); if (c != null && c.canClick) return true; }
        }
        catch { }
        return false;
    }

    private string CellName(int v) => v == 2 ? S("board.x") : v == 1 ? S("board.o") : S("board.empty");

    private string CellText(int i) => F("board.cell", Location18Board.Row(i), Location18Board.Col(i), CellName(_cells[i]));

    private string BoardText()
    {
        if (!BoardOn()) return S("board.gone");
        _cells = ReadCells();
        var rows = new List<string>();
        for (int r = 0; r < 3; r++) rows.Add(F("board.row", r + 1, string.Join(", ", Enumerable.Range(r * 3, 3).Select(i => CellName(_cells[i])))));
        return string.Join(" ", rows);
    }

    private void BoardTick()
    {
        bool on = BoardOn();
        if (on && !_boardWas)
        {
            _cells = ReadCells();
            _cursor = 4;
            ModLog.Line("NOVELLA", "plansza: na obrazie");
            Important("l18.board", S("board.appear"));
        }
        if (!on && _boardWas && !BoardDone)
        {
            BoardDone = true;
            ModLog.Line("NOVELLA", $"plansza: koniec według gry (ruchów gracza {PlayerMoves}, Mity {MitaMoves}); {string.Join("", _cells)}");
        }
        _boardWas = on;
        if (!on) return;
        var now = ReadCells();
        for (int i = 0; i < 9; i++)
        {
            if (now[i] == _cells[i]) continue;
            if (now[i] == 1) { MitaMoves++; ModLog.Line("NOVELLA", $"plansza: Mita stawia kółko w polu {i + 1}"); Short(F("board.mita_put", Location18Board.Row(i), Location18Board.Col(i))); _holdForTurn = true; }
            else if (now[i] == 2) { PlayerMoves++; ModLog.Line("NOVELLA", $"plansza: krzyżyk w polu {i + 1}"); }
        }
        _cells = now;
        bool turn = BoardTurn();
        if (turn && _turnSaid <= PlayerMoves)
        {
            _turnSaid = PlayerMoves + 1;
            _holdForTurn = false;
            if (Location11.Location11Profile.PuzzleMode == Location11.Location11Profile.AutoMode.Always)
            {
                AutoUsed = true;
                Short(S("board.auto_go") + " " + Place(Location18Board.Choose(_cells), auto: true));
            }
            else Short(S(PlayerMoves == 0 ? "board.your_turn_first" : "board.your_turn"));
        }
    }

    private string BoardMove(int dr, int dc)
    {
        int r = _cursor / 3 + dr, c = _cursor % 3 + dc;
        if (r < 0 || r > 2 || c < 0 || c > 2) return S("board.edge") + " " + CellText(_cursor);
        _cursor = r * 3 + c;
        _cells = ReadCells();
        return CellText(_cursor);
    }

    private string Place(int i, bool auto)
    {
        if (i < 0) return S("board.not_yet");
        if (!BoardTurn()) return S("board.not_yet");
        _cells = ReadCells();
        if (_cells[i] != 0) return F("board.taken", CellName(_cells[i]));
        var b = Board;
        var c = CaseAt(i);
        if (b == null || c == null) return S("board.not_yet");
        try
        {
            if (b.waitClick) { b.waitClick = false; b.CanClick(true); }
            c.OnPointerDown(null);
        }
        catch (Exception ex) { ModLog.Call("Location18_TicTacToe_Case.OnPointerDown", ex); }
        _cursor = i;
        _advanceAt = Now;
        ModLog.Line("NOVELLA", $"plansza: krzyżyk w polu {i + 1} kliknięty metodą gry{(auto ? " (automat)" : string.Empty)}");
        return F("board.you_put", Location18Board.Row(i), Location18Board.Col(i));
    }

    private string BoardAuto()
    {
        var mode = Location11.Location11Profile.PuzzleMode;
        if (mode == Location11.Location11Profile.AutoMode.Never) return S("board.auto_off");
        if (!BoardTurn()) return S("board.not_yet");
        if (Now - _boardAskAt > 10f) { _boardAskAt = Now; ModLog.Line("NOVELLA", "plansza: Shift z Enterem, pytanie o automat"); return S("board.auto_ask"); }
        _boardAskAt = -10f;
        AutoUsed = true;
        _cells = ReadCells();
        int i = Location18Board.Choose(_cells);
        string r = Place(i, auto: true);
        return S("board.auto_go") + " " + r;
    }

    private bool _flashWas;
    private int _itemSel = -1;

    private bool FlashActive() => _p.O.Active("Novella/Interface2D Size/FlashMita/Flash");

    private static string FlashText(string key) => Walk.Collectibles.Enabled ? S(key + "_col") : S(key);

    private void FlashTick()
    {
        bool on = FlashActive();
        if (on && !_flashWas)
        {
            FlashSeen = true;
            ModLog.Line("NOVELLA", "znajdźka: na obrazie");
            Short(FlashText("flash.appear"));
        }
        if (!on) _itemSel = -1;
        _flashWas = on;
    }

    private string FlashTake()
    {
        var go = _p.O.Go("Novella/Interface2D Size/FlashMita/Flash");
        ButtonMouseSimple b = null;
        try { b = go?.GetComponent<ButtonMouseSimple>(); } catch { }
        if (b == null || !FlashActive()) return S("flash.none");
        try { b.eventClick?.Invoke(); }
        catch (Exception ex) { ModLog.Call("ButtonMouseSimple.eventClick (znajdźka)", ex); }
        FlashTaken = true;
        _itemSel = -1;
        ModLog.Line("NOVELLA", "znajdźka: wzięta metodą gry (zdarzenie kliknięcia)");
        return S("flash.take");
    }

    private string _waitLogged;

    internal string WaitText()
    {
        var n = Nov;
        if (n == null) return S("wait.scene");
        if (ChoiceActive()) return S("wait.choice");
        if (BoardOn() && BoardTurn()) return S("wait.board_you");
        bool ctrl = false, show = false, print = false;
        try { ctrl = n.controllDialogue; show = n.dialogueShow; print = n.playPrint; } catch { }
        if (BoardOn() && !ctrl) return S("wait.board_mita");
        if (_p.O.Active("Quest/Mita")) return S("wait.scene");
        if (!ctrl) return S(SceneBeats.HasFired("l18.glitch") ? "wait.end" : "wait.anim");
        if (print) return S(EnterNext ? "wait.print" : "wait.print_space");
        return show ? S(EnterNext ? "wait.next" : "wait.next_space") : S("wait.anim");
    }

    private string Advance()
    {
        var n = Nov;
        if (n == null) return S("wait.scene");
        try
        {
            if (!n.controllDialogue) return WaitText();
            if (n.playPrint)
            {
                var t = n.textDialogue;
                if (t != null) t.text = n.textNeed;
                n.DialoguePrintFinish();
            }
            if (n.controllDialogue && n.dialogueShow && n.timeWasObject <= 0f && !n.playPrint)
            {
                _advanceAt = Now;
                EnterAdvances++;
                n.NextDialogue();
                return MinigameHost.Silent;
            }
            return WaitText();
        }
        catch (Exception ex) { ModLog.Call("Location18_Novella (Enter dalej)", ex); return WaitText(); }
    }

    private bool _spaceHintSaid;
    private float _spaceCheckAt = -1f;
    private string _spaceKey;

    public void Tick()
    {
        var n = Nov;
        if (n == null) return;
        VisualTick(n);
        ChoiceTick();
        BoardTick();
        FlashTick();
        LineTick(n);
        FlushVisual();

        bool space = Keys.PressedReal(KeyCode.Space);
        if (!space) { try { space = UnityEngine.Input.GetButtonDown("Space"); } catch { } }
        bool click = false;
        try { click = UnityEngine.Input.GetMouseButtonDown(0); } catch { }
        if (space || click) _advanceAt = Now;
        bool print = false, ctrl = false;
        try { print = n.playPrint; ctrl = n.controllDialogue; } catch { }
        if (space)
        {
            if (!ctrl || ChoiceActive() || BoardTurn()) Speech.SayVerbatim(WaitText(), "walk-nav");
            else if ((print || _printWas) && !_spaceHintSaid) { _spaceCheckAt = Now + 0.2f; _spaceKey = _key; }
        }
        if (_spaceCheckAt > 0f && Now >= _spaceCheckAt)
        {
            _spaceCheckAt = -1f;
            if (_key == _spaceKey && !_spaceHintSaid)
            {
                _spaceHintSaid = true;
                SpaceHints++;
                ModLog.Line("NOVELLA", "spacja przy wypisywaniu: gra dopisała tekst; zdanie o drugiej spacji (raz)");
                Speech.Say(S("space_twice"), interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
            }
        }
        _printWas = print;

        int dx = 0, dy = 0;
        if (Keys.Pressed(KeyCode.LeftArrow)) dx = -1;
        else if (Keys.Pressed(KeyCode.RightArrow)) dx = 1;
        else if (Keys.Pressed(KeyCode.UpArrow)) dy = -1;
        else if (Keys.Pressed(KeyCode.DownArrow)) dy = 1;
        if (dx != 0 || dy != 0)
        {
            string text;
            if (ChoiceActive()) text = dx != 0 ? ChoiceKey(dx) : S("wait.choice");
            else if (BoardOn()) text = BoardTurn() ? BoardMove(dy, dx) : CellText(_cursor) + " " + WaitText();
            else text = S(EnterNext ? "arrows_idle" : "arrows_idle_space");

            Speech.SayVerbatim(text, "walk-nav");
        }

        string w = WaitText();
        if (w != _waitLogged) { _waitLogged = w; ModLog.Line("NOVELLA-WAIT", w); }
    }

    internal string Describe()
    {
        var n = Nov;
        var parts = new List<string>();
        string weight = SceneBeats.UnheardWeight();
        if (!string.IsNullOrEmpty(weight)) parts.Add(weight);
        string bg = n != null ? BackgroundOf(n) : null;
        parts.Add(bg != null ? (S("bg." + bg) ?? S("bg.unknown")) : S("where"));
        Location18_Personage mita = null, you = null;
        try { var ps = n?.personages; if (ps != null && ps.Length > 1) { mita = ps[0]; you = ps[1]; } } catch { }
        var people = new List<string>();
        try { if (mita != null && mita.showSprite) people.Add(Is("p.mita", mita)); } catch { }
        try { if (you != null && you.showSprite) people.Add(Is("p.you", you)); } catch { }
        if (_p.O.Active("Quest/Mita")) people.Add(S("f1.mita3d"));
        if (people.Count > 0) parts.Add(string.Join(" ", people));
        if (FlashActive()) parts.Add(FlashText("flash.appear"));
        parts.Add(WaitText());
        return string.Join(" ", parts);
    }

    public string Answer(int n, bool second)
    {
        switch (n)
        {
            case 1: return second ? Controls : Describe();
            case 2: return second ? (_prevLine ?? S("no_prev")) : (_line ?? S("no_line"));
            case 3:
                if (BoardOn()) return BoardText();
                return FlashActive() ? F("flash.list", FlashText("flash.name")) : S("flash.none");
            case 4: return WaitText();
        }
        return null;
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.ItemNext || key == Keys.ItemPrev)
        {
            if (!FlashActive()) return S("flash.none");
            _itemSel = 0;
            return FlashText("flash.name");
        }
        if (key == Keys.ItemRead || key == Keys.ItemDescribe) return Describe();
        if (key == Keys.Use)
        {
            if (ChoiceActive()) return ChoiceEnter();
            if (BoardOn() && (BoardTurn() || shift)) return shift ? BoardAuto() : Place(_cursor, auto: false);
            if (_itemSel >= 0 && FlashActive()) return FlashTake();
            if (!EnterNext) return S("enter_off");
            return Advance();
        }
        if (key == Keys.Where) return Describe();
        return HoldSentence;
    }
}
#endif
