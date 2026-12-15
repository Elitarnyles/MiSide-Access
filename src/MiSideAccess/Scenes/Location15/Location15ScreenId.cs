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

namespace MiSideAccess.Scenes.Location15;

internal sealed class Location15ScreenId : IMinigame
{
    private readonly Location15Profile _p;

    public Location15ScreenId(Location15Profile p) { _p = p; }

    public string Id => "ekrany17";
    private static string S(string key) => Location15Strings.Get(key);
    private static string F(string key, params object[] a) => Location15Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    internal bool Won { get; private set; }
    internal int Wrong { get; private set; }
    internal bool AutoUsed { get; private set; }
    internal int ScreensRead { get; private set; }
    internal bool Was { get; private set; }

    public void Reset()
    {
        _sid = null;
        _sidAt = float.NegativeInfinity;
        _enterWas = null;
        _btnWas = -1;
        _cursor = -1;
        _order = null;
        _introSaid = false;
        _auto = false;
        _autoAskAt = -1f;
        _autoNext = -1f;
        _autoPhase = 0;
        Won = false;
        Wrong = 0;
        AutoUsed = false;
        ScreensRead = 0;
        Was = false;
    }

    private Location15_ScreenID _sid;
    private float _sidAt = float.NegativeInfinity;

    internal Location15_ScreenID Sid
    {
        get
        {
            if (_sid != null && WorldRefs.Alive(_sid)) return _sid;
            _sid = null;
            if (Now - _sidAt < 1f) return null;
            _sidAt = Now;
            try
            {
                foreach (var c in Resources.FindObjectsOfTypeAll<Location15_ScreenID>())
                    if (c != null && c.gameObject.scene.buildIndex == SceneKind.NineteenthLocationIndex) { _sid = c; break; }
            }
            catch { }
            return _sid;
        }
    }

    public bool Active
    {
        get
        {
            if (!SceneKind.IsNineteenthLocation) return false;
            var s = Sid;
            try { return s != null && s.play; } catch { return false; }
        }
    }

    public string HoldSentence => S("id.hold");
    public string Controls => S("id.hold");

    public void OnStart()
    {
        Was = true;
        ModLog.Line("SCREENID", "gracz siada przy komputerze z ekranami numerów");
        _order = null;
        _cursor = -1;
        string s = _introSaid ? S("id.hold") : S("id.intro");
        _introSaid = true;
        Speech.Say(s, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
        History.Add(s);
    }

    public void OnStop() => ModLog.Line("SCREENID", "gracz wstaje od komputera");

    public bool OwnsKeyHint(Interface_KeyHint_Key h) => true;

    public void Tick() { }

    public string Answer(int n, bool second)
    {
        if (n == 1) return FieldText() + (second ? " " + S("id.hold") : string.Empty);
        if (n == 3) return AllScreens();
        return null;
    }

    public string OnModKey(KeyCode key, bool shift, bool alt)
    {
        if (key == Keys.Use)
        {
            if (shift) return AutoRequest();
            int sel = Selected();
            if (Entered().Length >= 4 && sel >= 0 && sel <= 9) return S("id.full");
            Click(sel, "Enter gracza");
            return MinigameHost.Silent;
        }
        if (key == Keys.ItemNext) return Step(+1);
        if (key == Keys.ItemPrev) return Step(-1);
        if (key == Keys.ItemRead && !shift) return _cursor >= 0 ? ScreenLine(_cursor) : Step(+1);
        if (key == Keys.ItemDescribe) return AllScreens();
        if (key == Keys.Back) return S("id.back");
        return HoldSentence;
    }

    private string Entered()
    {
        try { return UiText.Collapse(Sid?.textEnter ?? string.Empty).Trim(); } catch { return string.Empty; }
    }

    private int Selected()
    {
        try { return Sid?.indexChange ?? -1; } catch { return -1; }
    }

    private static string ButtonName(int b) => b >= 0 && b <= 9 ? Location13.Location13Strings.F("c.btn_digit", b) : S("id.btn_r");

    private static string Digits(string s) => string.IsNullOrEmpty(s) ? S("id.empty") : string.Join(" ", s.ToCharArray());

    private string FieldText()
    {
        if (Sid == null) return S("id.none");
        return F("id.field", Digits(Entered()), ButtonName(Selected()));
    }

    private List<int> _order;
    private int _cursor = -1;

    private List<int> Order()
    {
        if (_order != null) return _order;
        var res = new List<int>();
        var s = Sid;
        var cam = A11y.RealTime.FrameProbe.PlayerCamera();
        if (s == null) return res;
        try
        {
            var arr = s.textScreens;
            if (arr == null) return res;
            var items = new List<(int I, float X, float Y)>();
            Transform ct = cam != null ? cam.transform : WorldRefs.CameraT;
            for (int i = 0; i < arr.Length; i++)
            {
                var t = arr[i];
                if (t == null) continue;
                var p = t.transform.position;
                float x = i, y = 0f;
                if (ct != null) { var d = p - ct.position; x = Vector3.Dot(d, ct.right); y = Vector3.Dot(d, ct.up); }
                items.Add((i, x, y));
            }
            var sorted = items.OrderByDescending(v => v.Y).ToList();
            var rows = new List<List<(int I, float X, float Y)>>();
            foreach (var v in sorted)
            {
                var row = rows.FirstOrDefault(r => Mathf.Abs(r[0].Y - v.Y) < 0.15f);
                if (row == null) rows.Add(new List<(int, float, float)> { v }); else row.Add(v);
            }
            foreach (var r in rows) res.AddRange(r.OrderBy(v => v.X).Select(v => v.I));
            ModLog.Line("SCREENID", $"mniejsze ekrany: {res.Count} w {rows.Count} rzędach (kolejność z położenia)");
        }
        catch (Exception ex) { ModLog.Line("SCREENID", $"kolejność ekranów: {ex.GetType().Name}"); }
        _order = res;
        return res;
    }

    private string ScreenText(int i)
    {
        try
        {
            var t = Sid?.textScreens?[i];
            string s = t != null ? UiText.Collapse(Location2.Location2Profile.TextOf(t) ?? t.text ?? string.Empty).Trim() : string.Empty;
            return s.Length > 0 ? s : "?";
        }
        catch { return "?"; }
    }

    private string ScreenLine(int pos)
    {
        var o = Order();
        if (pos < 0 || pos >= o.Count) return S("id.none");
        ScreensRead++;
        return F("id.screen", pos + 1, o.Count, ScreenText(o[pos]));
    }

    private string Step(int d)
    {
        var o = Order();
        if (o.Count == 0) return S("id.none");
        _cursor = _cursor < 0 ? (d > 0 ? 0 : o.Count - 1) : (_cursor + d + o.Count) % o.Count;
        return ScreenLine(_cursor);
    }

    private string AllScreens()
    {
        var o = Order();
        if (o.Count == 0) return S("id.none");
        var parts = new List<string> { FieldText() };
        for (int k = 0; k < o.Count; k++) parts.Add(F("id.screen", k + 1, o.Count, ScreenText(o[k])));
        return string.Join(" ", parts);
    }

    private string _enterWas;
    private int _btnWas = -1;
    private bool _introSaid;

    internal void Watch()
    {
        var s = Sid;
        if (s == null) return;
        bool win = false;
        try { win = s.win; } catch { }
        if (win && !Won)
        {
            Won = true;
            _auto = false;
            ModLog.Line("SCREENID", "numer zgodny: znak zgody (gra zaraz podniesie gracza)");
            SceneBeats.Once("l17.id_ok", S("id.ok"), maxReturns: 1);
            return;
        }
        if (!Active) return;
        string e = Entered();
        var parts = new List<string>();
        bool fieldChanged = e != _enterWas;
        if (fieldChanged)
        {
            if (_enterWas != null && e.Length > 0) parts.Add(F("id.typed", Digits(e)));
            ModLog.Line("SCREENID", $"pole: {e.Length} cyfr");
            if (e.Length >= 4 && !win)
            {
                Wrong++;
                ModLog.Line("SCREENID", $"numer niezgodny ({Wrong}. raz): pole pełne do R");
                parts.Add(S("id.wrong"));
            }
            _enterWas = e;
        }
        int b = Selected();
        if (b != _btnWas)
        {
            if (_btnWas >= 0 && !_auto && !fieldChanged) parts.Add(ButtonName(b) + ".");
            _btnWas = b;
        }
        if (parts.Count > 0) Say(string.Join(" ", parts));
        AutoTick(s);
    }

    private static void Say(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Speech.Say(text, interrupt: true, context: "screenid", allowRepeat: true, maxReturns: 0);
        History.Add(text);
    }

    private void Click(int button, string why)
    {
        var s = Sid;
        if (s == null || button < 0) return;
        try
        {
            s.indexChange = button;
            s.ChangeUpdate();
            s.ClickButton();
            ModLog.Line("SCREENID-KEY", $"{why}: przycisk {(button <= 9 ? button.ToString() : "R")}");
        }
        catch (Exception ex) { ModLog.Line("SCREENID-KEY", $"{why}: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private bool _auto;
    private float _autoAskAt = -1f, _autoNext = -1f;
    private int _autoPhase;

    private string AutoRequest()
    {
        if (Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Never) return S("id.auto_never");
        if (_autoAskAt > 0f && Now - _autoAskAt < 10f)
        {
            _autoAskAt = -1f;
            return StartAuto("Shift z Enterem dwa razy");
        }
        _autoAskAt = Now;
        ModLog.Line("SCREENID-AUTO", "pierwsze Shift z Enterem: czekam na drugie (10 s)");
        return S("id.auto_ask");
    }

    internal string StartAuto(string why)
    {
        _auto = true;
        AutoUsed = true;
        _autoPhase = 0;
        _autoNext = Now + 0.4f;
        ModLog.Line("SCREENID-AUTO", $"automat ekranów rusza ({why})");
        return S("id.auto_go");
    }

    private void AutoTick(Location15_ScreenID s)
    {
        if (!_auto && Location19.Location19Glitch.PuzzleMode == Location19.Location19Glitch.AutoMode.Always && Active) StartAuto("ustawienie PuzzleAutoSolve: zawsze");
        if (!_auto || Now < _autoNext) return;
        _autoNext = Now + 0.35f;
        string want;
        try { want = s.IDplayer ?? string.Empty; } catch { want = string.Empty; }
        if (want.Length == 0) { _auto = false; ModLog.Line("SCREENID-AUTO", "brak numeru gracza w danych gry: automat stoi"); return; }
        string have = Entered();
        if (_autoPhase == 0 || (have.Length > 0 && !want.StartsWith(have, StringComparison.Ordinal)))
        {
            _autoPhase = 1;
            if (have.Length > 0) { Click(10, "automat: czyszczenie pola"); return; }
        }
        if (have.Length >= want.Length) { _auto = false; return; }
        int d = want[have.Length] - '0';
        if (d < 0 || d > 9) { _auto = false; return; }
        Click(d, "automat: cyfra");
    }
}
#endif
