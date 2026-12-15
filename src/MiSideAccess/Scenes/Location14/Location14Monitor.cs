#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Story;
using MiSideAccess.UI;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location14;

internal sealed class Location14Monitor : IMinigame
{
    private readonly Location14Profile _p;

    public Location14Monitor(Location14Profile p) { _p = p; }

    public string Id => "monitor16";
    public bool KeepsWalkFamily => true;
    private static string S(string key) => Location14Strings.Get(key);
    private static string F(string key, params object[] a) => Location14Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    public string HoldSentence => S("mon.hold");
    public string Controls => S("mon.controls");
    public bool OwnsKeyHint(Interface_KeyHint_Key h) => false;

    internal int Clicks { get; private set; }
    internal int LinesSaid { get; private set; }
    internal int Advances { get; private set; }
    internal int Choices { get; private set; }
    internal bool LastClicked { get; private set; }

    public void Reset()
    {
        _gq = null;
        _gqAt = float.NegativeInfinity;
        _sel = 0;
        _lineWas = null;
        _speakerWas = -1;
        _stateWas = -1;
        _insideWas = -1;
        _choiceWas = false;
        _introSaid = false;
        _attackAt = -1f;
        _photoAt = -1f;
        Clicks = LinesSaid = Advances = Choices = 0;
        LastClicked = false;
        _laterText = null;
        _laterAt = -1f;
    }

    private Location14_GameQuestPlayer _gq;
    private float _gqAt = float.NegativeInfinity;

    internal Location14_GameQuestPlayer Gq
    {
        get
        {
            if (_gq != null && WorldRefs.Alive(_gq)) return _gq;
            _gq = null;
            if (Now - _gqAt < 1f) return null;
            _gqAt = Now;
            try { _gq = _p.O.Go(Location14Profile.Q4)?.GetComponent<Location14_GameQuestPlayer>(); } catch { }
            return _gq;
        }
    }

    internal int State { get { var g = Gq; try { return g != null ? g.indexAnimation : -1; } catch { return -1; } } }
    internal int Inside { get { var g = Gq; try { return g != null ? g.indexInside : -1; } catch { return -1; } } }

    public bool Active
    {
        get
        {
            if (!SceneKind.IsEighteenthLocation || _p.Cur != Location14Profile.Stage.Monitor) return false;
            int s = State;
            return s >= 1 && s <= 4;
        }
    }

    private sealed class Item { public string Name; public Location14_QuestInteractive Qi; }

    private List<Item> Items()
    {
        var res = new List<Item>();
        var g = Gq;
        if (g == null) return res;
        void Add(GameObject go)
        {
            if (go == null) return;
            try
            {
                if (!go.activeInHierarchy) return;
                var qi = go.GetComponent<Location14_QuestInteractive>();
                if (qi == null || !qi.active) return;
                string n = go.name ?? string.Empty;
                string key = n.StartsWith("Interactive ", StringComparison.Ordinal) ? n.Substring(12) : n;
                res.Add(new Item { Name = S("mon." + key) ?? key, Qi = qi });
            }
            catch { }
        }
        try
        {
            var arr = g.interactives;
            if (arr != null) for (int i = 0; i < arr.Length; i++) Add(arr[i]);
        }
        catch { }
        try { Add(g.interactiveChair?.gameObject); } catch { }
        Add(_p.O.Go(Location14Profile.Q4 + "/MitaDialogue/Interactive Mita"));
        res.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
        return res;
    }

    private static int Rank(Item i) => i.Name == S("mon.Mita") ? 0 : i.Name == S("mon.Chair") ? 1 : 2;

    private bool ChoiceOpen(out string left, out string right)
    {
        left = right = null;
        var g = Gq;
        if (g == null) return false;
        try
        {
            var l = g.changeDialogueLeft;
            var r = g.changeDialogueRight;
            bool lo = l != null && l.active && l.gameObject.activeInHierarchy;
            bool ro = r != null && r.active && r.gameObject.activeInHierarchy;
            if (!lo && !ro) return false;
            left = lo ? Txt(l.text) : null;
            right = ro ? Txt(r.text) : null;
            return true;
        }
        catch { return false; }
    }

    private static string Txt(UnityEngine.UI.Text t)
    {
        try { string s = UiText.Collapse(t?.text ?? string.Empty); return s.Length == 0 ? null : s; } catch { return null; }
    }

    private bool DialogueOn
    {
        get { var g = Gq; try { return g != null && g.componentDialogue != null; } catch { return false; } }
    }

    private bool _introSaid;
    private int _sel;

    public void OnStart()
    {
        ModLog.Line("MON", "gra na monitorze: start");
        if (!_introSaid) { _introSaid = true; Location14Profile.Once("l16.mon_intro", S("mon.intro")); }
        _sel = 0;
    }

    public void OnStop() => ModLog.Line("MON", $"gra na monitorze: koniec; kliknięć {Clicks}, wierszy {LinesSaid}, przejść dalej {Advances}, wyborów {Choices}");

    public void Tick() { }

    public string Answer(int n, bool second)
    {
        if (n != 1 || second) return null;
        if (ChoiceOpen(out var l, out var r)) return ChoiceText(l, r);
        if (DialogueOn) return (_lineWas ?? string.Empty) + " " + S("mon.enter_more");
        int s = State;
        if (s == 4) return S("b.mon_camera") + " " + S("s.mon_click");
        var items = Items();
        string day = Inside > 0 ? F("mon.day", Inside) + " " : string.Empty;
        return day + S("mon.photo") + " " + (items.Count > 0 ? string.Join("; ", items.Select(i => i.Name)) + "." : S("mon.busy"));
    }

    private string ChoiceText(string l, string r)
    {
        var parts = new List<string>();
        if (l != null) parts.Add(F("mon.choice_left", l));
        if (r != null) parts.Add(F("mon.choice_right", r));
        return F("mon.choice", string.Join("; ", parts));
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        var g = Gq;
        if (g == null) return HoldSentence;
        int s = State;
        if (ChoiceOpen(out var left, out var right))
        {
            var opts = new List<(bool Right, string Text)>();
            if (left != null) opts.Add((false, left));
            if (right != null) opts.Add((true, right));
            if (_sel >= opts.Count) _sel = 0;
            if (key == Keys.ItemNext) { _sel = (_sel + 1) % opts.Count; return opts[_sel].Text; }
            if (key == Keys.ItemPrev) { _sel = (_sel - 1 + opts.Count) % opts.Count; return opts[_sel].Text; }
            if (key == Keys.ItemRead || key == Keys.ItemDescribe) return ChoiceText(left, right);
            if (key == Keys.Use) return Choose(opts[_sel].Right, opts[_sel].Text, "Enter gracza");
            return ChoiceText(left, right);
        }
        if (DialogueOn)
        {
            if (key == Keys.Use) return Advance("Enter gracza");
            if (key == Keys.ItemRead || key == Keys.ItemDescribe) return _lineWas ?? S("mon.enter_more");
            return S("mon.enter_more");
        }
        if (s == 4)
        {
            if (key == Keys.Use) return LastClick("Enter gracza");
            return S("s.mon_click");
        }
        var items = Items();
        if (items.Count == 0) return S("mon.busy");
        if (_sel >= items.Count) _sel = 0;
        if (key == Keys.ItemNext) { _sel = (_sel + 1) % items.Count; return items[_sel].Name + "."; }
        if (key == Keys.ItemPrev) { _sel = (_sel - 1 + items.Count) % items.Count; return items[_sel].Name + "."; }
        if (key == Keys.ItemRead || key == Keys.ItemDescribe) return items[_sel].Name + ".";
        if (key == Keys.Use) return ClickItem(items[_sel], "Enter gracza");
        return HoldSentence;
    }

    private string ClickItem(Item it, string why)
    {
        var g = Gq;
        if (g == null) return S("mon.busy");
        try
        {
            if (!g.canObjectMouse || g.indexAnimation != 1 || !it.Qi.active) return S("mon.busy");
            g.canObjectMouse = false;
            it.Qi.Deactivation();
            g.player.Move(it.Qi.positionMove, it.Qi.eventFinishMove);
            g.ActiveInteractives(false);
        }
        catch (Exception ex) { ModLog.Line("MON", $"kliknięcie rzeczy: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return S("mon.busy"); }
        Clicks++;
        _sel = 0;
        ModLog.Line("MON", $"{why}: kliknięta rzecz „{it.Name}”");
        return S("mon.walking");
    }

    private string Advance(string why)
    {
        var g = Gq;
        if (g == null) return MinigameHost.Silent;
        bool printing = false, toChoice = false, ended = false;
        try
        {
            if (g.componentDialogue == null) return S("mon.busy");
            if (g.waitQuest || ChoiceOpen(out _, out _)) return ChoiceOpen(out var l0, out var r0) ? ChoiceText(l0, r0) : S("mon.enter_more");
            if (g.timeDontClickSkip > 0f) return MinigameHost.Silent;
            printing = g.dialoguePrint;
            g.DialogueNext();
            if (printing)
            {
                if (g.waitQuest || ChoiceOpen(out _, out _)) toChoice = true;
                else if (g.componentDialogue != null) g.DialogueNext();
            }
            ended = g.componentDialogue == null;
        }
        catch (Exception ex) { ModLog.Line("MON", $"dalej w rozmowie: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
        Advances++;
        ModLog.Line("MON", $"{why}: dalej w rozmowie{(printing ? (toChoice ? " (druk dokończony; gra czeka na wybór)" : " (druk dokończony, następny wiersz)") : string.Empty)}{(ended ? "; rozmowa skończona" : string.Empty)}");
        if (ended) Later(S("mon.talk_end"));
        return MinigameHost.Silent;
    }

    private string Choose(bool right, string text, string why)
    {
        var g = Gq;
        if (g == null) return MinigameHost.Silent;
        try
        {
            if (g.componentDialogue == null) { ModLog.Line("MON", $"{why}: wybór bez rozmowy w grze (componentDialogue puste): ChangeDialogue nie wołane"); return S("mon.busy"); }
            g.ChangeDialogue(right);
        }
        catch (Exception ex) { ModLog.Line("MON", $"wybór: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return S("mon.busy"); }
        Choices++;
        _sel = 0;
        ModLog.Line("MON", $"{why}: wybór {(right ? "prawy" : "lewy")}");
        return F("mon.chosen", text);
    }

    private string LastClick(string why)
    {
        var g = Gq;
        if (g == null) return MinigameHost.Silent;
        try
        {
            if (g.timeDontClickSkip > 0f) return S("mon.busy");
            g.timeDontClickSkip = -1f;
            g.eventLastClickPlayer?.Invoke();
            g.indexAnimation = 5;
        }
        catch (Exception ex) { ModLog.Line("MON", $"kliknięcie w stanie 4: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); return S("mon.busy"); }
        LastClicked = true;
        ModLog.Line("MON", $"{why}: kliknięcie w stanie 4");
        string off = S("mon.clicked");
        History.Add(off);
        return off;
    }

    private string _laterText;
    private float _laterAt = -1f;
    private int _laterLines;

    private void Later(string text)
    {
        _laterText = text;
        _laterAt = Now;
        _laterLines = LinesSaid;
    }

    private void LaterTick()
    {
        if (_laterText == null || Now - _laterAt < 1f) return;
        string t = _laterText;
        _laterText = null;
        if (LinesSaid != _laterLines || _choiceWas || State > 1) return;
        Speech.Say(t, interrupt: false, context: "monitor", allowRepeat: true, maxReturns: 0);
        History.Add(t);
    }

    private string _lineWas;
    private int _speakerWas = -1, _stateWas = -1, _insideWas = -1;
    private bool _choiceWas;
    private float _attackAt = -1f, _photoAt = -1f;

    private static bool NextDayClip(Location14_GameQuestPlayer g)
    {
        try
        {
            var a = g.GetComponent<Animator>();
            if (a == null || !a.isActiveAndEnabled) return false;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            string n = ci != null && ci.Length > 0 ? ci[0].clip?.name : null;
            return n != null && n.Contains("StartNexDay");
        }
        catch { return false; }
    }

    internal void Watch()
    {
        var g = Gq;
        if (g == null) return;
        int s = State, inside = Inside;
        if (s != _stateWas)
        {
            ModLog.Line("MON-STATE", $"{_stateWas} -> {s}");
            int was = _stateWas;
            _stateWas = s;
            if (s == 1 && was <= 0) _p.Weight("l16.monitor", S("b.monitor"), () => State == 1 && Now - _p.StageAt < 40f, "monitor-wejscie");
            if (s == 3) { float backAt = Now; _p.Weight("l16.mon_back", S("b.mon_back"), () => State == 3 || Now - backAt < 6f); }
            if (s == 4)
            {
                _p.Weight("l16.mon_camera", S("b.mon_camera"), () => State == 4, "monitor-kamera");
                Location14Profile.Once("l16.mon_click", S("s.mon_click"));
            }
        }
        if (inside != _insideWas)
        {
            ModLog.Line("MON-DAY", $"dzień gry {inside}");
            _insideWas = inside;
            _photoAt = inside == 3 && s == 1 ? Now : -1f;
            if (inside == 4) _p.Weight("l16.mon_room", S("b.mon_mita_room"), () => Inside == 4, "monitor-dzien4");
            else if (inside >= 2 && inside <= 3) Location14Profile.Once("l16.mon_day" + inside, F("mon.day", inside));
        }
        if (_photoAt >= 0f && Now - _photoAt >= 2.2f)
        {
            _photoAt = -1f;
            _p.Weight("l16.mon_photo", S("b.mon_mita_photo"), () => Inside == 3, "monitor-dzien3");
        }
        if (s == 1 && inside == 1 && !SceneBeats.HasFired("l16.mon_next") && NextDayClip(g))
        {
            float nextAt = Now;
            SceneBeats.Once("l16.mon_next", S("b.mon_next"), valid: () => Now - nextAt < 4.6f, maxReturns: 1);
        }
        string need = null; int who = -1;
        try { if (g.componentDialogue != null) { need = UiText.Collapse(g.dialogueTextNeed ?? string.Empty); who = (int)g.whoSpeak; } } catch { }
        if (!string.IsNullOrEmpty(need) && need != _lineWas)
        {
            _lineWas = need;
            string label = who == 1 ? _p.MitaName : S("mon.you");
            string say = F("mon.line", label, need);
            _speakerWas = who;
            LinesSaid++;
            ModLog.Line("MON-LINE", $"{(who == 1 ? "Mita" : "gracz")}: {need}");
            Speech.Say(say, interrupt: false, context: "monitor", allowRepeat: true, maxReturns: 1);
            History.Add(say);
        }
        bool choice = ChoiceOpen(out var l, out var r);
        if (choice && !_choiceWas)
        {
            _sel = 0;
            string t = ChoiceText(l, r);
            ModLog.Line("MON-CHOICE", t);
            Speech.Say(t, interrupt: false, context: "monitor", allowRepeat: true, maxReturns: 1);
            History.Add(t);
        }
        _choiceWas = choice;
        string clip = Location14Profile.PlayerClip();
        if (clip != null && clip.Contains("Attack"))
        {
            if (_attackAt < 0f) { _attackAt = Now; ModLog.Line("L16-BEAT", "atak: animacja gracza rusza"); }
            float t = Now - _attackAt;
            if (t >= 0.5f) _p.Shot("atak-0.5");
            if (t >= 2.0f) _p.Shot("atak-2.0");
            if (t >= 4.5f) _p.Shot("atak-4.5");
            float at = _attackAt;
            _p.Weight("l16.attack", S("b.attack"), () => Now - at < 45f, maxReturns: 1, preempt: true, keyMoment: true, explain: false);
            if (t >= 4.0f) _p.Weight("l16.attack2", S("b.attack2"), () => Now - at < 45f, maxReturns: 1);
        }
        if (_attackAt >= 0f && clip == "Player Finish")
        {
            float at = _attackAt;
            _p.Weight("l16.attack3", S("b.attack3"), () => Now - at < 45f, maxReturns: 1);
        }
        LaterTick();
    }

    internal bool TestCanClick { get { var g = Gq; try { return g != null && g.canObjectMouse && g.indexAnimation == 1 && !DialogueOn; } catch { return false; } } }
    internal bool TestDialogue => DialogueOn;
    internal bool TestPrinting { get { var g = Gq; try { return g != null && g.componentDialogue != null && g.dialoguePrint; } catch { return false; } } }
    internal bool TestChoice => ChoiceOpen(out _, out _);
    internal bool TestCanAdvance { get { var g = Gq; try { return g != null && g.componentDialogue != null && !g.waitQuest && g.timeDontClickSkip <= 0f; } catch { return false; } } }
    internal bool TestCanLastClick { get { var g = Gq; try { return g != null && g.indexAnimation == 4 && g.timeDontClickSkip <= 0f; } catch { return false; } } }
    internal List<string> TestItems => Items().Select(i => i.Name).ToList();
    internal int TestSelectedIndex => _sel;
}
#endif
