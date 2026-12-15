using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location4;

internal sealed class Location4Cards : IMinigame
{
    private readonly Location4Profile _p;

    public Location4Cards(Location4Profile p) { _p = p; }

    public string Id => "stolik";

    private bool _started, _dealtSaid, _prevHold, _prevShow, _prevMitaShow, _firstTurnSaid;
    private float _prevStep = -1f;
    private int _prevIndex = -1;
    private string _prevScore;
    private string _hintSig = string.Empty;
    private readonly HashSet<string> _hintSetsSaid = new();
    private int _turns;

    private bool? _aMovesRight;

    private float _keyAt = -1f;
    private (bool Show, int Index, float Step) _keySnap;

    internal int Said { get; private set; }

    public void Reset()
    {
        _started = _dealtSaid = _prevHold = _prevShow = _prevMitaShow = _firstTurnSaid = false;
        _prevStep = -1f;
        _prevIndex = -1;
        _prevScore = null;
        _hintSig = string.Empty;
        _hintSetsSaid.Clear();
        _turns = 0;
        _aMovesRight = null;
        _descendingLeft = null;
        _keyAt = -1f;
        Said = 0;
    }

    internal Location4TableCardGame Game => _p.O.Comp<Location4TableCardGame>(Location4Profile.GameCard);

    public bool Active
    {
        get
        {
            if (!_p.O.Active(Location4Profile.MitaGameBody)) return false;
            var g = Game;
            if (g == null) return false;
            try { return !g.gameStop; } catch { return false; }
        }
    }

    public string HoldSentence => Location4Strings.Get("c.hold");

    public string Controls
    {
        get
        {
            string ad = _aMovesRight.HasValue
                ? Location4Strings.F("c.ad_known", Location4Strings.Get(_aMovesRight.Value ? "c.dir_right" : "c.dir_left"), Location4Strings.Get(_aMovesRight.Value ? "c.dir_left" : "c.dir_right"))
                : Location4Strings.Get("c.ad_unknown");
            return Location4Strings.F("c.controls", ad);
        }
    }

    public void OnStart()
    {
        Reset();
        _started = true;
        ModLog.Line("CARDS", "kontekst stolika: start");
    }

    public void OnStop()
    {
        ModLog.Line("CARDS", $"kontekst stolika: koniec, tur gracza {_turns}");
    }

    private static string S(string key) => Location4Strings.Get(key);

    private void Say(string text, string why, Func<bool> valid = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Said++;
        LastText = text;
        ModLog.Line("CARDS", $"{why}: {text}");
        Speech.Say(text, interrupt: false, context: "puzzle", allowRepeat: true, valid: valid, returnOnly: valid != null);
        Dialogue3DReader.NoteNarration();
        History.Add(text);
    }

    private void SayNav(string text, string why)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Said++;
        LastText = text;
        ModLog.Line("CARDS", $"{why}: {text}");
        Speech.Say(text, interrupt: true, context: "cards-nav", allowRepeat: true);
        Dialogue3DReader.NoteNarration();
        History.Add(text);
    }

    internal string LastText { get; private set; }

    private static string Num(int type, string value) => Location4Strings.F("c.num", S("fishka." + type), value);

    private string Numbers(string heart, string damage, string shield, int fishka)
    {
        var order = new List<(int Type, string Value)> { (2, heart), (0, damage), (1, shield) };
        if (Settings.TurnRelevantFirst.Value)
        {
            int i = order.FindIndex(x => x.Type == fishka);
            if (i > 0) { var f = order[i]; order.RemoveAt(i); order.Insert(0, f); }
        }
        return string.Join(", ", order.Select(x => Num(x.Type, x.Value)));
    }

    private static string CardName(int memory) => S("card." + memory) ?? S("card.0");

    private (string H, string D, string S) CardTexts(Location4TableCardGame g, Location4TableCardGame_CardHold hold)
    {
        try
        {
            var card = hold.objectCard?.GetComponentInChildren<Location4TableCardGame_Card>(true);
            if (card != null)
            {
                string h = UiText.Collapse(card.textHeart?.text ?? string.Empty);
                string d = UiText.Collapse(card.textDamage?.text ?? string.Empty);
                string s = UiText.Collapse(card.textShield?.text ?? string.Empty);
                if (h.Length > 0 && d.Length > 0 && s.Length > 0) return (h, d, s);
            }
        }
        catch { }
        try
        {
            var m = g.cardsGeneral[hold.indexMemory];
            return (m.heart.ToString(), m.damage.ToString(), m.shield.ToString());
        }
        catch { return ("?", "?", "?"); }
    }

    private string Describe(Location4TableCardGame g, Location4TableCardGame_CardHold hold, int fishka)
    {
        var (h, d, s) = CardTexts(g, hold);
        return Location4Strings.F("c.card", CardName(hold.indexMemory), Numbers(h, d, s, fishka));
    }

    private string MitaCard(Location4TableCardGame g, int fishka)
    {
        try
        {
            var hold = g.cardsMita[g.indexCardMitaThrow];
            string frame = Location4Profile.GameCard + "/Interface Game/CardFrame/";
            string h = TextAt(frame + "Heart Int"), d = TextAt(frame + "Damage Int"), s = TextAt(frame + "Shield Int");
            if (h == null || d == null || s == null)
            {
                var m = g.cardsGeneral[hold.indexMemory];
                h ??= m.heart.ToString(); d ??= m.damage.ToString(); s ??= m.shield.ToString();
            }
            return Location4Strings.F("c.card", CardName(hold.indexMemory), Numbers(h, d, s, fishka));
        }
        catch { return null; }
    }

    private string TextAt(string rel)
    {
        try
        {
            var t = _p.O.Go(rel)?.GetComponent<UnityEngine.UI.Text>();
            string s = t == null ? null : UiText.Collapse(t.text ?? string.Empty);
            return string.IsNullOrEmpty(s) ? null : s;
        }
        catch { return null; }
    }

    private bool? _descendingLeft;

    private List<int> HandLeftToRight(Location4TableCardGame g)
    {
        var screen = HandOnScreen(g);
        if (!_descendingLeft.HasValue && screen.Count >= 3)
        {
            bool asc = true, desc = true;
            for (int i = 1; i < screen.Count; i++)
            {
                if (screen[i] < screen[i - 1]) asc = false;
                if (screen[i] > screen[i - 1]) desc = false;
            }
            if (asc || desc)
            {
                _descendingLeft = desc;
                ModLog.Line("CARD-ORDER", $"wachlarz zmierzony na ekranie: od lewej {string.Join(",", screen)}; większy numer karty leży {(desc ? "na lewo" : "na prawo")}");
            }
        }
        if (!_descendingLeft.HasValue) return screen;
        var present = screen.OrderBy(i => i).ToList();
        if (_descendingLeft.Value) present.Reverse();
        return present;
    }

    private List<int> HandOnScreen(Location4TableCardGame g)
    {
        var list = new List<(int Index, float X)>();
        Camera cam = null;
        try { cam = WorldRefs.CameraT?.GetComponent<Camera>(); } catch { }
        try
        {
            var cards = g.cardsPlayer;
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                if (c == null) continue;
                GameObject go = null;
                try { go = c.objectCard; } catch { }
                if (go == null || !WorldRefs.Alive(go)) continue;
                float x = i;
                if (cam != null) { try { x = cam.WorldToScreenPoint(go.transform.position).x; } catch { } }
                list.Add((i, x));
            }
        }
        catch { }
        return list.OrderBy(t => t.X).Select(t => t.Index).ToList();
    }

    internal static string CountCards(int n)
    {
        return Lang.Count(n, S("c.count_forms") ?? "karta|karty|kart");
    }

    private static string Ordinal(int n) => S("c.pos." + n) ?? n.ToString();

    private string PosText(List<int> order, int index)
    {
        int r = order.IndexOf(index);
        return r < 0 ? string.Empty : Location4Strings.F("c.pos", Ordinal(r + 1));
    }

    private int MitaHandCount(Location4TableCardGame g, bool mitaShow)
    {
        int n = 0;
        try
        {
            var cards = g.cardsMita;
            int thrown = mitaShow ? g.indexCardMitaThrow : -1;
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                if (c == null || i == thrown) continue;
                GameObject go = null;
                try { go = c.objectCard; } catch { }
                if (go != null && WorldRefs.Alive(go)) n++;
            }
        }
        catch { }
        return n;
    }

    private void LearnDirection(Location4TableCardGame g, List<int> order, int index)
    {
        if (_aMovesRight.HasValue || order.Count < 2) return;
        int r = order.IndexOf(index);
        if (r < 0) return;
        try
        {
            var cards = g.cardsPlayer;
            int n = cards.Length;
            int next = -1;
            for (int k = 1; k <= n; k++)
            {
                int j = (index + k) % n;
                if (order.Contains(j)) { next = j; break; }
            }
            if (next < 0 || next == index) return;
            int rn = order.IndexOf(next);
            if (Math.Abs(rn - r) != 1) return;
            _aMovesRight = rn > r;
            ModLog.Line("CARD-ORDER", $"wybrana indeks {index} na pozycji {r + 1} od lewej; A (indeks+1) daje indeks {next} na pozycji {rn + 1}: A przesuwa wybór {(rn > r ? "w prawo" : "w lewo")}; od lewej: {string.Join(",", order)}");
        }
        catch { }
    }

    public void Tick()
    {
        var g = Game;
        if (g == null) return;
        bool hold, show, mitaShow;
        float step;
        int index, fishka;
        string score;
        try
        {
            hold = g.playerHoldCards;
            show = g.showCards;
            mitaShow = g.cardMitaShow;
            step = g.stepGame;
            index = g.indexCard;
            fishka = g.typeFishkaNow;
            score = UiText.Collapse(g.textScore?.text ?? string.Empty);
        }
        catch { return; }

        var parts = new List<string>();
        string why = null;
        string navText = null, navWhy = null;
        bool turnSaid = false;

        if (hold && !_prevHold && !_dealtSaid)
        {
            _dealtSaid = true;
            int n = HandLeftToRight(g).Count;
            parts.Add(Location4Strings.F("c.dealt", CountCards(n)));
            why = "rozdanie";
        }

        if (mitaShow && !_prevMitaShow)
        {
            string c = MitaCard(g, fishka);
            if (c != null) { parts.Add(Location4Strings.F("c.mita_puts", c)); why = "rzut postaci"; }
        }

        bool turnNow = Mathf.Approximately(step, 2f);
        bool turnPrev = Mathf.Approximately(_prevStep, 2f);

        if (turnNow && !turnPrev)
        {
            _turns++;
            parts.Add(Location4Strings.F("c.your_turn", S("fishka." + fishka)));
            if (!_firstTurnSaid) { _firstTurnSaid = true; parts.Add(S("c.questions")); }
            why = "tura";
            turnSaid = true;
        }

        if (turnNow && show)
        {
            var order = HandLeftToRight(g);
            if (!_prevShow || !turnPrev)
            {
                LearnDirection(g, order, index);
                if (index >= 0 && index < g.cardsPlayer.Length)
                {
                    string count = CountCards(order.Count);
                    navText = Location4Strings.F("c.shown", WalkNav.Capital(count), Describe(g, g.cardsPlayer[index], fishka), PosText(order, index));
                    navWhy = "karty pokazane";
                }
            }
            else if (index != _prevIndex && index >= 0 && index < g.cardsPlayer.Length)
            {
                LearnDirection(g, order, _prevIndex);
                navText = Location4Strings.F("c.selected", WalkNav.Capital(Describe(g, g.cardsPlayer[index], fishka)), PosText(order, index));
                navWhy = "wybór";
                if (Settings.DevWalkRun.Value) ModLog.Line("CARD-ORDER", $"zmiana wyboru: indeks {_prevIndex} -> {index}, pozycja od lewej {order.IndexOf(index) + 1} z {order.Count}");
            }
        }
        else if (turnNow && !show && _prevShow && turnPrev)
        {
            parts.Add(S("c.hidden"));
            why = "karty schowane";
        }

        if (step >= 2.9f && step < 3.4f && turnPrev)
        {
            int put = _prevIndex >= 0 ? _prevIndex : index;
            try { parts.Add(Location4Strings.F("c.you_put", CardName(g.cardsPlayer[put].indexMemory))); why = "położenie"; } catch { }
        }

        if (_prevScore != null && score != _prevScore && score.Length > 0)
        {
            var sp = score.Split('/');
            if (sp.Length == 2) { parts.Add(Location4Strings.F("c.score", sp[0].Trim(), sp[1].Trim())); why = "wynik"; }
        }

        string hints = OwnedHintsText(g, out string sig);
        if (sig != _hintSig)
        {
            _hintSig = sig;
            if (!string.IsNullOrEmpty(hints) && _hintSetsSaid.Add(sig)) parts.Add(Location4Strings.F("c.hints", hints));
            ModLog.Line("KEYHINT", $"stolik: {(string.IsNullOrEmpty(hints) ? "schowane" : hints)}");
        }

        if (navText != null) SayNav(navText, navWhy);
        if (parts.Count > 0)
        {
            Func<bool> valid = null;
            if (turnSaid) valid = () => { try { return Mathf.Approximately(g.stepGame, 2f) && !g.showCards; } catch { return false; } };
            Say(string.Join(" ", parts), why ?? "prośby gry", valid);
        }

        bool playing = false;
        try { playing = g.play; } catch { }
        NoEffectKeys(show, index, step, turnNow, playing);

        _prevHold = hold;
        _prevShow = show;
        _prevMitaShow = mitaShow;
        _prevStep = step;
        _prevIndex = index;
        _prevScore = score;
    }

    private void NoEffectKeys(bool show, int index, float step, bool turn, bool playing)
    {
        float now = Time.realtimeSinceStartup;
        if (!playing || KeyHintWatcher.VisibleHint() != null) { _keyAt = -1f; return; }
        bool any = Keys.GamePressed(KeyCode.W) || Keys.GamePressed(KeyCode.S) || Keys.GamePressed(KeyCode.A) || Keys.GamePressed(KeyCode.D)
                   || Keys.GamePressed(KeyCode.E) || Keys.GamePressed(KeyCode.Space)
                   || Keys.GamePressed(KeyCode.UpArrow) || Keys.GamePressed(KeyCode.DownArrow) || Keys.GamePressed(KeyCode.LeftArrow) || Keys.GamePressed(KeyCode.RightArrow);
        if (any && _keyAt < 0f) { _keyAt = now; _keySnap = (_prevShow, _prevIndex, _prevStep); return; }
        if (_keyAt < 0f || now - _keyAt < 0.35f) return;
        _keyAt = -1f;
        if (_keySnap.Show != show || _keySnap.Index != index || !Mathf.Approximately(_keySnap.Step, step)) return;
        string text = !turn ? S("c.no_effect_mita") : !show ? S("c.hidden_w") : null;
        if (text == null) return;
        ModLog.Line("CARDS", "klawisz gry bez skutku: " + text);
        Speech.SayVerbatim(text, "walk-nav");
        Dialogue3DReader.NoteNarration();
    }

    private string OwnedHintsText(Location4TableCardGame g, out string sig)
    {
        sig = string.Empty;
        var shown = new List<string>();
        var keys = new List<string>();
        foreach (var h in OwnedHints(g))
        {
            if (h == null || !KeyHintWatcher.VisibleNow(h)) continue;
            var (k, d) = KeyHintWatcher.TextFor(h);
            if (_aMovesRight.HasValue && (k == "A" || k == "D"))
            {
                bool right = k == "A" ? _aMovesRight.Value : !_aMovesRight.Value;
                d = S(right ? "c.order_right" : "c.order_left");
            }
            keys.Add(k);
            shown.Add(Strings.T("walk.hint_pair", k, d));
        }
        sig = string.Join(",", keys);
        return string.Join(", ", shown);
    }

    private static IEnumerable<Interface_KeyHint_Key> OwnedHints(Location4TableCardGame g)
    {
        Interface_KeyHint_Key a = null, b = null, c = null, d = null, e = null;
        try { a = g.buttonShowCards; } catch { }
        try { b = g.buttonHideCards; } catch { }
        try { c = g.buttonLeftCard; } catch { }
        try { d = g.buttonRightCard; } catch { }
        try { e = g.buttonThrowCard; } catch { }
        return new[] { a, b, c, d, e };
    }

    public bool OwnsKeyHint(Interface_KeyHint_Key h)
    {
        if (h == null) return false;
        var g = Game;
        if (g == null) return false;
        foreach (var x in OwnedHints(g))
            if (x != null && x.Pointer == h.Pointer) return true;
        return false;
    }

    public string Answer(int n, bool second)
    {
        var g = Game;
        if (g == null) return null;
        int fishka = 0;
        bool show = false, hold = false, mitaShow = false;
        float step = 0f;
        int index = -1, thrown = -1;
        try { fishka = g.typeFishkaNow; show = g.showCards; hold = g.playerHoldCards; mitaShow = g.cardMitaShow; step = g.stepGame; index = g.indexCard; thrown = g.indexCardThrow; } catch { }
        bool turn = Mathf.Approximately(step, 2f);
        switch (n)
        {
            case 1:
                if (second) return Controls;
                if (!hold && !mitaShow) return S("c.f1_deck");
                {
                    var parts = new List<string> { Location4Strings.F("c.f1_table", S("fishka." + fishka)) };
                    if (mitaShow) { string c = MitaCard(g, fishka); if (c != null) parts.Add(Location4Strings.F("c.f1_mita_card", c)); }
                    if (thrown >= 0) { try { parts.Add(Location4Strings.F("c.f1_your_card", Describe(g, g.cardsPlayer[thrown], fishka))); } catch { } }
                    int mh = MitaHandCount(g, mitaShow);
                    if (mh > 0) parts.Add(Location4Strings.F("c.f1_mita_hand", CountCards(mh)));
                    return string.Join(" ", parts);
                }
            case 2:
                if (second)
                {
                    string own = OwnedHintsText(g, out _);
                    string other = KeyHintWatcher.AllVisibleText();
                    string all = string.Join(", ", new[] { own, other }.Where(x => !string.IsNullOrEmpty(x)));
                    return all.Length == 0 ? Strings.T("walk.f2_no_hints") : Strings.T("walk.f2_hints", all);
                }
                return Selected(g, fishka, show, turn, index);
            case 3:
                if (second) return S("c.f3_state");
                if (!show) return S("c.hidden");
                {
                    var order = HandLeftToRight(g);
                    var items = new List<string>();
                    foreach (int i in order)
                    {
                        string d = Describe(g, g.cardsPlayer[i], fishka);
                        items.Add(i == index && turn ? Location4Strings.F("c.f3_mark", d) : d);
                    }
                    return Location4Strings.F("c.f3_hand", string.Join("; ", items));
                }
            case 4:
                if (second) return null;
                {
                    string score = UiText.Collapse(g.textScore?.text ?? string.Empty);
                    var sp = score.Split('/');
                    string a = sp.Length == 2 ? sp[0].Trim() : "0", b = sp.Length == 2 ? sp[1].Trim() : "0";
                    return Location4Strings.F("c.f4", a, b, turn ? Location4Strings.F("c.your_turn", S("fishka." + fishka)) : S("c.mita_turn"));
                }
        }
        return null;
    }

    private string Selected(Location4TableCardGame g, int fishka, bool show, bool turn, int index)
    {
        if (!show) return turn ? S("c.hidden_w") : S("c.hidden");
        if (!turn || index < 0 || index >= g.cardsPlayer.Length) return S("c.no_card");
        var order = HandLeftToRight(g);
        if (!order.Contains(index)) return S("c.no_card");
        return Location4Strings.F("c.selected", WalkNav.Capital(Describe(g, g.cardsPlayer[index], fishka)), PosText(order, index));
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        var g = Game;
        if (g == null) return null;
        int fishka = 0, index = -1;
        bool show = false;
        float step = 0f;
        try { fishka = g.typeFishkaNow; show = g.showCards; step = g.stepGame; index = g.indexCard; } catch { }
        bool turn = Mathf.Approximately(step, 2f);
        if (key == Keys.ItemRead && !shift && !alt) return Selected(g, fishka, show, turn, index);
        if (key == Keys.ItemDescribe && !shift)
        {
            if (!show || !turn || index < 0 || index >= g.cardsPlayer.Length) return Selected(g, fishka, show, turn, index);
            int m = g.cardsPlayer[index].indexMemory;
            return Location4Strings.F("c.end_picture", WalkNav.Capital(CardName(m)), S("cardd." + m));
        }
        return null;
    }
}
