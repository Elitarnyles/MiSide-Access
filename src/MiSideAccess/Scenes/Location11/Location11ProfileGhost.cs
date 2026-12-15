#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.A11y.RealTime;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Story;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Scenes.Location11;

internal sealed partial class Location11Profile
{
    private const string Q3 = "Quest/Quest 3 Ghost";
    private const string Q3Room = Q3 + "/WorldRoom/Bedroom/";
    private const string Q3Game = Q3 + "/Game/";

    internal Location11Paper Paper;
    internal Location11Glue Glue;
    internal Location11Chase2 Chase2;

    private void GhostInit()
    {
        Paper = new Location11Paper(this);
        Glue = new Location11Glue(this);
        Chase2 = new Location11Chase2(this);
    }

    private void GhostReset()
    {
        _br = null; _brAt = float.NegativeInfinity;
        _ew = null; _ewAt = float.NegativeInfinity;
        _clock = null; _clockAt = float.NegativeInfinity;
        _bm = null; _bmAt = float.NegativeInfinity;
        _loopFeet = new Vector3(float.NaN, 0f, 0f);
        _loops = 0;
        _winState = WinState.Idle;
        _winAuto = false;
        _winAskAt = -10f;
        _winClicks = 0;
        _winStage = -1;
        _winCount = -1;
        _clockHold = false;
        _clockParts = 0;
        _clockDoneSaid = false;
        _room10AnimLogged = false;
        _winAlways = false;
        _ghostTalkDone = false;
        _room10Seen = false;
        _q4 = null; _q4At = float.NegativeInfinity;
        _exit10 = null;
        _ringAt = float.NegativeInfinity;
        _bodyDarkWas = _colorLogged = false;
        _fireAt = -1f;
        _colorAt = -1f;
        _searchClip = null;
        _paperSaid = false;
        Paper?.Reset();
        Glue?.Reset();
        Chase2?.Reset();
    }

    private static float Now => Time.realtimeSinceStartup;

    internal bool GhostActive => O.Active(Q3);

    private Location11_BlackRoom _br;
    private float _brAt = float.NegativeInfinity;

    internal Location11_BlackRoom BlackRoom
    {
        get
        {
            if (_br != null && WorldRefs.Alive(_br)) return _br;
            _br = null;
            if (Now - _brAt < 1f) return null;
            _brAt = Now;
            _br = O.Comp<Location11_BlackRoom>(Q3);
            return _br;
        }
    }

    private Location11_ErrorWindows _ew;
    private float _ewAt = float.NegativeInfinity;

    internal Location11_ErrorWindows Windows
    {
        get
        {
            if (_ew != null && WorldRefs.Alive(_ew)) return _ew;
            _ew = null;
            if (Now - _ewAt < 1f) return null;
            _ewAt = Now;
            _ew = O.Comp<Location11_ErrorWindows>(Q3Game + "ErorrWindows");
            return _ew;
        }
    }

    private Location11_BlackRoom_Clock _clock;
    private float _clockAt = float.NegativeInfinity;

    internal Location11_BlackRoom_Clock Clock
    {
        get
        {
            if (_clock != null && WorldRefs.Alive(_clock)) return _clock;
            _clock = null;
            if (Now - _clockAt < 1f) return null;
            _clockAt = Now;
            _clock = O.Comp<Location11_BlackRoom_Clock>(Q3Game + "LookClock");
            return _clock;
        }
    }

    private Location11_BlackMita _bm;
    private float _bmAt = float.NegativeInfinity;

    private Location11_BlackMita DarkMita
    {
        get
        {
            if (_bm != null && WorldRefs.Alive(_bm)) return _bm;
            _bm = null;
            if (Now - _bmAt < 1f) return null;
            _bmAt = Now;
            _bm = O.Comp<Location11_BlackMita>(Q3 + "/WorldRoom/Mita Black");
            return _bm;
        }
    }

    internal bool LoopOn
    {
        get { try { var b = BlackRoom; return b != null && b.startRepeat; } catch { return false; } }
    }

    private bool _ghostTalkDone;

    internal bool GhostTalkDone
    {
        get
        {
            if (_ghostTalkDone) return true;
            try
            {
                var oi = O.Comp<ObjectInteractive>(Q3Room + "Bedroom MUTable");
                var oi2 = O.Comp<ObjectInteractive>(Q3Room + "BedroomCornerTumb");
                bool any = (oi != null && oi.active) || (oi2 != null && oi2.active) || O.Active(Q3Game + "Interactive CheckWardrobe");
                if (any || (BlackRoom != null && FoundCount > 0 && O.Comp<ObjectInteractive>(Q3Room + "Bedroom MUTable") == null))
                {
                    _ghostTalkDone = true;
                    ModLog.Line("L11", "pokój z pętlą: rozmowa przy wejściu skończona, meble do przeszukania");
                }
            }
            catch { }
            return _ghostTalkDone;
        }
    }

    internal int FoundCount => CountPieces(onTable: false);
    internal int OnTableCount => CountPieces(onTable: true);

    private int CountPieces(bool onTable)
    {
        int n = 0;
        try
        {
            var f = BlackRoom?.framesFound;
            if (f == null) return 0;
            for (int i = 0; i < f.Length; i++)
            {
                var p = f[i];
                if (p == null || p.puzle == null) continue;
                if (onTable ? (p.addedTable && p.puzle.activeSelf) : p.puzle.activeSelf) n++;
            }
        }
        catch { }
        return n;
    }

    internal bool InRoom10(Vector3 f)
    {
        bool box = f.y > 10.5f && f.y < 16f && f.x > -32f && f.x < 3f && f.z > -119f && f.z < -86f;
        if (box) return _room10Seen || BkActive("Room 10");
        if (!_room10Seen) return false;
        bool anim = false;
        try { var pm = WorldRefs.PlayerMove; anim = pm != null && pm.animationRun; } catch { }
        if (anim && !_room10AnimLogged)
        {
            _room10AnimLogged = true;
            ModLog.Line("L11", FormattableString.Invariant($"pokój 10: animacja gracza poza prostokątem pokoju, gracz {f.x:F2};{f.y:F2};{f.z:F2}; nadal pokój 10"));
        }
        return anim;
    }

    private bool _room10Seen, _room10AnimLogged;

    private GameObject _q4;
    private float _q4At = float.NegativeInfinity;

    internal GameObject Quest4
    {
        get
        {
            if (_q4 != null && WorldRefs.Alive(_q4)) return _q4;
            _q4 = null;
            if (Now - _q4At < 1f) return null;
            _q4At = Now;
            var q = O.Go("Quest");
            if (q == null) return null;
            try
            {
                var t = q.transform;
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    if (c.name.StartsWith("Quest 4", StringComparison.Ordinal)) { _q4 = c.gameObject; break; }
                }
            }
            catch { }
            return _q4;
        }
    }

    private Trigger_Event _exit10;

    internal Trigger_Event Exit10
    {
        get
        {
            if (_exit10 != null && WorldRefs.Alive(_exit10)) return _exit10;
            _exit10 = null;
            var r = Bk("Room 10");
            if (r == null) return null;
            try
            {
                foreach (var te in r.GetComponentsInChildren<Trigger_Event>(true))
                    if (te != null && te.gameObject.name == "Trigger Exit") { _exit10 = te; break; }
            }
            catch { }
            return _exit10;
        }
    }

    private string GhostRoomFirst(Vector3 p)
    {
        if (InRoom10(p)) return "dom10";
        if (!GhostActive) return null;
        if (p.y < -1.5f || p.y > 4f || p.x < -14.3f || p.x > 7.2f || p.z < -4.8f || p.z > 2.8f) return null;
        if (p.x > -0.14f && !LoopOn) return "pokoj9b";
        return "czarny";
    }

    private string GhostName(string p)
    {
        if (!p.Contains("Quest 3 Ghost", StringComparison.Ordinal)) return null;
        if (p.EndsWith("Bedroom MUTable", StringComparison.Ordinal)) return S("oi.mutable");
        if (p.EndsWith("Bedroom Bedtumb", StringComparison.Ordinal)) return S("oi.bedtumb");
        if (p.EndsWith("BedRoom LongTumb", StringComparison.Ordinal)) return S("oi.longtumb");
        if (p.EndsWith("TumbBedroom", StringComparison.Ordinal)) return S("oi.tumb");
        if (p.EndsWith("BedroomCornerTumb", StringComparison.Ordinal)) return S("oi.corner");
        if (p.EndsWith("Interactive CheckWardrobe", StringComparison.Ordinal)) return S("oi.wardrobe_check");
        if (p.EndsWith("ItemTake Paper 2", StringComparison.Ordinal)) return S("oi.paper_table");
        if (p.EndsWith("ItemTake Paper 3 Error", StringComparison.Ordinal)) return S("oi.paper_error");
        if (p.EndsWith("ItemTake Paper 1 Clock", StringComparison.Ordinal)) return S("oi.paper_clock");
        if (p.EndsWith("InteractiveTable", StringComparison.Ordinal)) return S("oi.table");
        if (p.EndsWith("Interactive Mita", StringComparison.Ordinal)) return S("oi.give");
        if (p.EndsWith("Interactive ExitWardrobe", StringComparison.Ordinal)) return S("oi.wardrobe_exit");
        if (p.Contains("ErorrWindows", StringComparison.Ordinal))
        {
            if (p.Contains("Button OK", StringComparison.Ordinal)) return S("oi.win_ok");
            if (p.Contains("Button Cancel", StringComparison.Ordinal)) return S("oi.win_cancel");
            if (p.Contains("Icon Exit", StringComparison.Ordinal)) return S("oi.win_close");
        }
        return null;
    }

    private string GhostDescribe(Target t)
    {
        var p = t.Path;
        if (p == null || !p.Contains("Quest 3 Ghost", StringComparison.Ordinal)) return null;
        if (p.EndsWith("Bedroom MUTable", StringComparison.Ordinal) || p.EndsWith("Bedroom Bedtumb", StringComparison.Ordinal) || p.EndsWith("BedRoom LongTumb", StringComparison.Ordinal)
            || p.EndsWith("TumbBedroom", StringComparison.Ordinal) || p.EndsWith("BedroomCornerTumb", StringComparison.Ordinal) || p.EndsWith("Interactive CheckWardrobe", StringComparison.Ordinal)) return S("d.search");
        if (p.Contains("ItemTake Paper", StringComparison.Ordinal)) return S("d.paper");
        if (p.EndsWith("InteractiveTable", StringComparison.Ordinal)) return S("d.table");
        if (p.EndsWith("Interactive Mita", StringComparison.Ordinal)) return S("d.give");
        if (p.EndsWith("Interactive ExitWardrobe", StringComparison.Ordinal)) return S("d.wardrobe_exit");
        if (p.Contains("ErorrWindows", StringComparison.Ordinal)) return F("d.win_first", WindowTextOf(t.Go));
        return null;
    }

    private bool GhostVisible(Target t)
    {
        var p = t.Path;
        if (p == null || !p.Contains("ErorrWindows", StringComparison.Ordinal)) return true;
        int stage = 0;
        try { stage = Windows?.stage ?? 0; } catch { }
        return stage == 0 && p.Contains("/WindowError/", StringComparison.Ordinal);
    }

    private string F(string key, params object[] a) => Location11Strings.F(key, a);

    private enum WinState { Idle, Aiming, After }
    private WinState _winState;
    private bool _winAuto;
    private float _winAt, _winAskAt = -10f;
    private int _winTry, _winClicks, _winStage = -1, _winCount = -1;
    private ObjectInteractive _winPick;
    private Vector3 _winAimC;
    private int _winMarches, _winRounds;
    private bool _winResume;
    private float _winResumeAt = -100f;
    private readonly List<(ObjectInteractive Oi, GameObject Window, string Kind)> _winButtons = new();

    internal int WindowClicks => _winClicks;
    internal bool WindowsBusy => _winAuto || _winState != WinState.Idle;

    private GameObject WinRoot => O.Go(Q3Game + "ErorrWindows");

    private List<(ObjectInteractive Oi, GameObject Window, string Kind)> WindowButtons()
    {
        _winButtons.Clear();
        var root = WinRoot;
        if (root == null) return _winButtons;
        try
        {
            var all = root.GetComponentsInChildren<ObjectInteractive>(false);
            for (int i = all.Length - 1; i >= 0; i--)
            {
                var oi = all[i];
                if (oi == null || !oi.enabled || !oi.active || !oi.gameObject.activeInHierarchy) continue;
                var go = oi.gameObject;
                string path = UI.UiText.PathOf(go);
                string kind = path.Contains("Button OK", StringComparison.Ordinal) ? "ok" : path.Contains("Button Cancel", StringComparison.Ordinal) ? "cancel" : "close";
                var tr = go.transform;
                while (tr.parent != null && tr.parent.gameObject.Pointer != root.Pointer) tr = tr.parent;
                _winButtons.Add((oi, tr.gameObject, kind));
            }
        }
        catch { }
        return _winButtons;
    }

    private int WindowCount(List<(ObjectInteractive Oi, GameObject Window, string Kind)> b)
    {
        var set = new HashSet<IntPtr>();
        foreach (var x in b) set.Add(x.Window.Pointer);
        return set.Count;
    }

    private static string WindowTextOf(GameObject window)
    {
        if (window == null) return string.Empty;
        try
        {
            var tr = window.transform;
            for (int up = 0; up < 4 && tr != null; up++)
            {
                var panel = tr.Find("Panel Quest") ?? tr;
                var a = panel.Find("Text Panel")?.GetComponent<UnityEngine.UI.Text>();
                var b = panel.Find("Text Info")?.GetComponent<UnityEngine.UI.Text>();
                if (a != null || b != null)
                {
                    var parts = new List<string>();
                    foreach (var t in new[] { a?.text, b?.text })
                    {
                        if (string.IsNullOrWhiteSpace(t)) continue;
                        string tr2 = Location11Strings.Get("win.t." + t.Trim());
                        parts.Add(tr2 != null ? $"{t.Trim()} ({tr2})" : t.Trim());
                    }
                    return string.Join(", ", parts);
                }
                tr = tr.parent;
            }
        }
        catch { }
        return string.Empty;
    }

    private Vector3 WinCenter(List<(ObjectInteractive Oi, GameObject Window, string Kind)> b)
    {
        if (b.Count == 0) return new Vector3(-6.72f, 1.3f, -1.1f);
        Vector3 s = Vector3.zero;
        int n = 0;
        foreach (var x in b) { try { s += ButtonCenter(x.Oi); n++; } catch { } }
        return n > 0 ? s / n : new Vector3(-6.72f, 1.3f, -1.1f);
    }

    private static Vector3 ButtonCenter(ObjectInteractive oi)
    {
        var go = oi.objectInteractive ?? oi.gameObject;
        var c = go.GetComponent<Collider>();
        return c != null ? c.bounds.center : go.transform.position;
    }

    private Target WindowsTarget()
    {
        var b = WindowButtons();
        int stage = 0;
        try { stage = Windows?.stage ?? 0; } catch { }
        if (b.Count == 0 || (stage == 0 && b.All(x => UI.UiText.PathOf(x.Oi.gameObject).Contains("/WindowError/", StringComparison.Ordinal)))) return null;
        int windows = WindowCount(b);
        var center = WinCenter(b);
        string count = windows == 1 ? S("win.count1") : F("win.countN", windows);
        return new Target
        {
            Key = "l11:windows",
            Group = TargetGroup.Things,
            Kind = TargetKind.State,
            Name = F("win.name_n", count),
            Pos = () => WinCenter(WindowButtons()),
            Room = "czarny",
            Describe = () => WindowsDescribe(),
            Path = "(okna błędów)",
            OnUse = shift => { if (shift) WindowsAuto(); else WindowsClick(auto: false); },
            OnRemote = () => WindowsClick(auto: false),
        };
    }

    private string WindowsDescribe()
    {
        var b = WindowButtons();
        if (b.Count == 0) return S("win.none");
        var texts = new List<string>();
        var seen = new HashSet<IntPtr>();
        foreach (var x in b)
        {
            if (!seen.Add(x.Window.Pointer)) continue;
            string t = WindowTextOf(x.Window);
            if (!string.IsNullOrEmpty(t) && !texts.Contains(t)) texts.Add(t);
        }
        int windows = WindowCount(b);
        string count = windows == 1 ? S("win.count1") : F("win.countN", windows);
        string what = count + (texts.Count > 0 ? "; " + F("win.text", string.Join("; ", texts)) : string.Empty);
        return F(PuzzleMode == AutoMode.Never ? "win.describe_noauto" : "win.describe", what);
    }

    private void WindowsClick(bool auto)
    {
        if (Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Walk) { SayKey(Localization.Strings.T("walk.not_now")); return; }
        if (_winState != WinState.Idle) { SayKey(S("win.busy")); return; }
        if (_winResume && Now - _winResumeAt < 20f) auto = true;
        _winResume = false;
        var b = WindowButtons();
        if (b.Count == 0) { SayKey(S("win.none")); _winAuto = false; return; }
        var feet = WorldRefs.FeetOrZero;
        var center = WinCenter(b);
        float d = new Vector2(center.x - feet.x, center.z - feet.z).magnitude;
        if (d > 2.5f) { SayKey(F("win.far", Geo.Meters(d))); _winAuto = false; return; }
        _winAuto = auto;
        _winTry = 0;
        _winRounds = 0;
        WinAim(b);
    }

    private static float FloorReach(ObjectInteractive oi)
    {
        try { float d = oi.distanceFloor; return d > 0.1f ? d : 1f; } catch { return 1f; }
    }

    private static bool OutOfReach(ObjectInteractive oi, out float d, out float df)
    {
        var feet = WorldRefs.FeetOrZero;
        var c = ButtonCenter(oi);
        d = new Vector2(c.x - feet.x, c.z - feet.z).magnitude;
        df = FloorReach(oi);
        return d > df - 0.08f;
    }

    private void WinAim(List<(ObjectInteractive Oi, GameObject Window, string Kind)> b)
    {
        var pick = b.Where(x => x.Kind == "ok").Concat(b.Where(x => x.Kind != "ok")).Skip(_winTry % Math.Max(1, b.Count)).FirstOrDefault();
        if (pick.Oi == null) pick = b[0];
        if (OutOfReach(pick.Oi, out float d, out float df)) { WinApproach(d, df); return; }
        _winPick = pick.Oi;
        try { _winAimC = ButtonCenter(pick.Oi); Look.AimAt(_winAimC); } catch { }
        _winState = WinState.Aiming;
        _winAt = Now;
    }

    private void WinApproach(float d, float df)
    {
        _winState = WinState.Idle;
        if (_winMarches >= 2)
        {
            ModLog.Line("L11-WIN", FormattableString.Invariant($"okno dalej, niż sięga ręka ({d:F2} m, gra sięga {df:F2} m), po dwóch podejściach: koniec prób"));
            SayKey(F("win.far", Geo.Meters(d)));
            _winAuto = false;
            return;
        }
        var t = WindowsTarget();
        if (t == null) { _winAuto = false; return; }
        _winMarches++;
        _winResume = _winAuto;
        _winResumeAt = Now;
        ModLog.Line("L11-WIN", FormattableString.Invariant($"okno dalej, niż sięga ręka: {d:F2} m, gra sięga {df:F2} m; marsz bliżej i ponowienie{(_winAuto ? " (automat)" : string.Empty)}"));
        SayKey(F("win.approach", Geo.Meters(d)));
        _winAuto = false;
        Walk.Locomotion.GoThenUse(t);
    }

    public float? ReachFor(Target t)
    {
        if (t?.Key != "l11:windows") return null;
        var b = WindowButtons();
        if (b.Count == 0) return null;
        float df = float.MaxValue;
        foreach (var x in b) df = Math.Min(df, FloorReach(x.Oi));
        return df;
    }

    private void WindowsTick()
    {
        if (_winState == WinState.Idle) return;
        var pm = WorldRefs.PlayerMove;
        if (pm == null || Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Walk) { _winState = WinState.Idle; _winAuto = false; return; }
        if (_winState == WinState.Aiming)
        {
            var b = WindowButtons();
            if (b.Count == 0) { _winState = WinState.Idle; return; }
            try
            {
                if (_winPick != null && WorldRefs.Alive(_winPick))
                {
                    var c = ButtonCenter(_winPick);
                    if ((c - _winAimC).sqrMagnitude > 1e-4f) { _winAimC = c; Look.AimAt(c); }
                }
            }
            catch { }
            GameObject cast = null;
            try { cast = pm.objectCastInteractive; } catch { }
            var hit = cast == null ? default : b.FirstOrDefault(x => (x.Oi.objectInteractive ?? x.Oi.gameObject).Pointer == cast.Pointer);
            if (hit.Oi != null)
            {
                try
                {
                    if (!hit.Oi.active || pm.blockInteractive != 0 || pm.animationRun) return;
                    _winStage = Windows?.stage ?? 0;
                    _winCount = Windows?.countWindows ?? 0;
                    hit.Oi.Click();
                    GameRefs.ResetAfk();
                    _winClicks++;
                    ModLog.Line("L11-WIN", $"kliknięcie {_winClicks}: przycisk {hit.Kind} okna, które gra wskazuje (etap gry {_winStage}, okien {_winCount}){(_winAuto ? "; automat" : string.Empty)}");
                    _lastWinKind = hit.Kind;
                    _winMarches = 0;
                }
                catch (Exception ex) { ModLog.Call("ObjectInteractive.Click (okno błędu)", ex); }
                _winState = WinState.After;
                _winAt = Now;
                return;
            }
            if (Now - _winAt < 0.45f) return;
            _winTry++;
            if (_winTry >= 6)
            {
                _winState = WinState.Idle;
                var pick = _winPick;
                GameObject gcast = null;
                float gd = -1f;
                try { gcast = pm.objectCast; gd = pm.hit.distance; } catch { }
                var aimAt = pick != null && WorldRefs.Alive(pick) ? ButtonCenter(pick) : WinCenter(b);
                Look.CastToward(aimAt, out GameObject own, out float ownD);
                float d = -1f, df = -1f;
                bool far = pick != null && WorldRefs.Alive(pick) && OutOfReach(pick, out d, out df);
                var eyes = WorldRefs.Eyes ?? WorldRefs.FeetOrZero + Vector3.up * 1.6f;
                var bl = SightLine.FirstCharacterBlocker(eyes, WinCenter(b));
                ModLog.Line("L11-WIN-DIAG", FormattableString.Invariant($"6 prób bez wskazania: promień gry {(gcast == null ? "nic" : UI.UiText.PathOf(gcast))} {gd:F2} m, interakcja {(cast == null ? "nic" : UI.UiText.PathOf(cast))}, promień moda {(own == null ? "nic" : UI.UiText.PathOf(own))} {ownD:F2} m; przycisk {d:F2} m od stóp, gra sięga {df:F2} m; postać na linii (log): {(bl == null ? "nie" : $"{bl.Name} {bl.Distance:F2} m")}"));
                if (far) { WinApproach(d, df); return; }
                if (_winAuto && ++_winRounds < 3) { _winTry = 0; WinAim(b); return; }
                _winAuto = false;
                var tgt = new Target { Key = "l11:winbtn", Name = S("win.name"), Pos = () => pick != null && WorldRefs.Alive(pick) ? ButtonCenter(pick) : WinCenter(b), Go = pick != null ? pick.gameObject : null };
                string say = Interact.BlockSentence(tgt, own, ownD, out string why);
                ModLog.Line("L11-WIN", $"gra nie wskazała żadnego okna po 6 próbach: {why}");
                SayKey(S("win.blocked") + " " + say);
                return;
            }
            WinAim(b);
            return;
        }
        if (Now - _winAt < (_winAuto ? 0.25f : 0.35f)) return;
        _winState = WinState.Idle;
        var after = WindowButtons();
        int stage = 0, count = 0;
        try { stage = Windows?.stage ?? 0; count = Windows?.countWindows ?? 0; } catch { }
        string text;
        if (after.Count == 0) text = S(_lastWinKind == "ok" || _winStage >= 1 ? "win.closed_last" : "win.cancel_back");
        else if (_winStage == 0 && stage == 0) text = S(_lastWinKind == "ok" ? "win.closed_first" : "win.cancel_back");
        else if (stage == 2 || _winStage == 2) text = F("win.closed_jump", Math.Max(count, 0));
        else text = F("win.closed_left", WindowCount(after));
        if (!_winAuto) SayKey(text);
        if (_winAuto)
        {
            if (after.Count == 0) { _winAuto = false; Say(S("win.auto_done"), "walk-nav"); ModLog.Line("L11-WIN", $"automat: wszystkie okna zamknięte ({_winClicks} kliknięć)"); return; }
            _winTry = 0;
            WinAim(after);
        }
    }

    private string _lastWinKind;
    private bool _winAlways;


    private void WindowsAuto()
    {
        if (PuzzleMode == AutoMode.Never) { SayKey(S("win.auto_off")); return; }
        if (Now - _winAskAt > 10f) { _winAskAt = Now; SayKey(S("win.auto_ask")); ModLog.Line("L11-WIN", "Shift z Enterem: pytanie o automat okien"); return; }
        _winAskAt = -10f;
        ModLog.Line("L11-WIN", "automat okien rusza (Shift z Enterem, potwierdzone)");
        SayKey(S("win.auto_go"));
        WindowsClick(auto: true);
    }

    private void SayKey(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        Speech.SayVerbatim(text, "walk-nav");
    }

    private static void Say(string text, string ctx)
    {
        if (string.IsNullOrEmpty(text)) return;
        Speech.Say(text, interrupt: false, context: ctx, allowRepeat: true);
        History.Add(text);
    }

    internal enum AutoMode { OnDemand, Always, Never }

    internal static AutoMode PuzzleMode
    {
        get
        {
            string v;
            try { v = Settings.PuzzleAutoSolve?.Value ?? string.Empty; } catch { v = string.Empty; }
            v = v.Trim().ToLowerInvariant().Replace("ż", "z").Replace("ą", "a").Replace("ę", "e");
            if (v is "zawsze" or "always") return AutoMode.Always;
            if (v is "nigdy" or "never" or "wylaczony" or "off") return AutoMode.Never;
            return AutoMode.OnDemand;
        }
    }

    private bool _clockHold;
    private float _clockHoldAt;
    private Vector3 _clockHoldFeet;
    private int _clockParts;
    private bool _clockDoneSaid;

    private static readonly Vector3 ClockCenter = new(-3.66f, 2.6f, 2.45f);

    private Vector3 ClockPoint
    {
        get
        {
            var go = O.Go(Q3Game + "LookClock");
            try { var c = go?.GetComponent<Collider>(); return c != null ? c.bounds.center : ClockCenter; } catch { return ClockCenter; }
        }
    }

    internal bool ClockPending
    {
        get
        {
            var go = O.Go(Q3Game + "LookClock");
            if (go == null) return false;
            try { return go.activeInHierarchy && go.GetComponent<Trigger_MouseEvent>() != null && !O.ActiveSelf(Q3Game + "PaperClock"); } catch { return false; }
        }
    }

    internal bool ClockDone => O.ActiveSelf(Q3Game + "PaperClock") || (O.Go(Q3Game + "LookClock") != null && !ClockPending && _clockParts > 0);

    private Target ClockTarget()
    {
        if (!ClockPending) return null;
        return new Target
        {
            Key = "l11:clock",
            Group = TargetGroup.Things,
            Kind = TargetKind.State,
            Name = S("clock.name"),
            Pos = () => ClockPoint,
            Room = "czarny",
            Describe = () => S("clock.describe"),
            Path = "(zegar)",
            OnUse = _ => ClockHoldStart(),
            OnRemote = ClockHoldStart,
        };
    }

    private void ClockHoldStart()
    {
        if (!ClockPending) { SayKey(S("clock.done_hold")); return; }
        if (Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Walk) { SayKey(Localization.Strings.T("walk.not_now")); return; }
        Look.CancelAround("zegar");
        Look.AimAt(ClockPoint);
        _clockHold = true;
        _clockHoldAt = Now;
        _clockHoldFeet = WorldRefs.FeetOrZero;
        ModLog.Line("L11", "zegar: wzrok na zegar i trzymanie (G)");
        SayKey(S("clock.hold"));
    }

    private void ClockTick()
    {
        var c = Clock;
        int parts = 0;
        try { if (c != null) parts = (c.part1 ? 1 : 0) + (c.part2 ? 1 : 0) + (c.part3 ? 1 : 0) + (c.part4 ? 1 : 0); } catch { }
        if (parts > _clockParts) { ModLog.Line("L11", $"zegar: etap {parts} z 4 (timeLook {SafeTime(c):F2} s)"); SayEvent(F("clock.stage", parts)); }
        else if (parts < _clockParts && ClockPending) { ModLog.Line("L11", $"zegar: etap spadł do {parts} (wzrok zszedł)"); SayEvent(S("clock.back")); }
        if (c != null || parts > 0) _clockParts = Math.Max(parts, ClockPending ? parts : _clockParts);
        if (!_clockDoneSaid && O.ActiveSelf(Q3Game + "PaperClock"))
        {
            _clockDoneSaid = true;
            _clockHold = false;
            ModLog.Line("L11", "zegar: koniec według gry (kartka spada)");
            Important("l11.clock_done", S("b.clock_done"));
        }
        if (!_clockHold) return;
        var feet = WorldRefs.FeetOrZero;
        bool moved = new Vector2(feet.x - _clockHoldFeet.x, feet.z - _clockHoldFeet.z).magnitude > 0.3f;
        bool keys = Keys.Pressed(Keys.TurnLeft) || Keys.Pressed(Keys.TurnRight) || Keys.Pressed(Keys.TurnBack) || Locomotion.Active;
        if (!ClockPending || moved || keys || Now - _clockHoldAt > 30f)
        {
            _clockHold = false;
            ModLog.Line("L11", $"zegar: koniec trzymania wzroku ({(!ClockPending ? "gra skończyła" : moved ? "gracz się ruszył" : keys ? "klawisz" : "30 s")})");
            if (ClockPending && (moved || keys)) SayEvent(S("clock.stop"));
            else if (ClockPending) SayEvent(S("clock.lost"));
            return;
        }
        var eyes = WorldRefs.Eyes ?? feet + Vector3.up * 1.6f;
        var dir = ClockPoint - eyes;
        float want = Geo.Bearing(eyes, ClockPoint);
        if (Mathf.Abs(Geo.Delta(Look.Yaw, want)) > 3f) Look.AimAt(ClockPoint);
    }

    private static float SafeTime(Location11_BlackRoom_Clock c)
    {
        try { return c != null ? c.timeLook : -1f; } catch { return -1f; }
    }

    internal bool LookBackPending => O.Active(Q3Game + "Trigger LookBack");

    private Target WallTarget()
    {
        if (!LookBackPending) return null;
        return new Target
        {
            Key = "l11:wall",
            Group = TargetGroup.Things,
            Kind = TargetKind.State,
            Name = S("wall.name"),
            Pos = () => new Vector3(-5.9f, 1.5f, 2.0f),
            Room = "czarny",
            Describe = () => S("wall.describe"),
            Path = "(ściana z szafą)",
            OnUse = _ => WallLook(),
            OnRemote = WallLook,
        };
    }

    private void WallLook()
    {
        if (Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Walk) { SayKey(Localization.Strings.T("walk.not_now")); return; }
        Look.CancelAround("ściana z szafą");
        var feet = WorldRefs.FeetOrZero;
        Look.AimAt(new Vector3(Mathf.Clamp(feet.x, -6.5f, -1.0f), 1.5f, 1.65f));
        ModLog.Line("L11", "ściana z szafą: wzrok odwrócony (G)");
        SayKey(S("wall.look"));
    }

    private CharacterDef _darkDef;

    private GameObject DarkBody()
    {
        if (!GhostActive) return null;
        var go = O.Go(Q3 + "/WorldRoom/Mita Black");
        try { return go != null && go.activeInHierarchy ? go : null; } catch { return null; }
    }

    private CharacterDef DarkDef => _darkDef ??= new CharacterDef
    {
        Key = "mita_ciemna",
        NameOf = () => S("t.mita_dark"),
        Present = () => DarkBody() != null,
        Feet = () => { var b = DarkBody(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
        Body = DarkBody,
        Activity = () =>
        {
            if (!_ghostUsedFlag) return S("a.mita_bed");
            try { var m = DarkMita; if (m == null) return null; return m.sit ? S("a.mita_sits") : m.searching || m.playSearch ? S("a.mita_walks") : null; }
            catch { return null; }
        },
    };

    private bool _bodyDarkWas, _colorLogged;
    private float _fireAt = -1f;

    private const float ColorFallback = 6.2f;
    private float _colorAt = -1f;

    private bool MitaColored
    {
        get
        {
            var b = DarkBody();
            if (b == null) return false;
            try
            {
                var d = b.transform.Find("BodyDark");
                var r = d != null ? d.GetComponent<Renderer>() : null;
                bool on = r != null && r.enabled && d.gameObject.activeSelf;
                if (on) _bodyDarkWas = true;
                else if (_bodyDarkWas && !_colorLogged)
                {
                    _colorLogged = true;
                    ModLog.Line("L11", $"czarny model postaci nie jest rysowany (obiekt {(d == null ? "usunięty" : d.gameObject.activeSelf ? "czynny" : "wyłączony")}, renderer {(r == null ? "brak" : r.enabled ? "włączony" : "wyłączony")})");
                }
                return !on && _bodyDarkWas;
            }
            catch { return false; }
        }
    }

    private bool MitaPoints
    {
        get
        {
            try
            {
                var a = DarkMita?.anim;
                if (a == null || !a.isActiveAndEnabled) return false;
                foreach (var infos in new[] { a.GetNextAnimatorClipInfo(0), a.GetCurrentAnimatorClipInfo(0) })
                {
                    string clip = infos != null && infos.Length > 0 ? infos[0].clip?.name : null;
                    if (clip != null && clip.StartsWith("Mita PointerScarf", StringComparison.Ordinal)) return true;
                }
            }
            catch { }
            return false;
        }
    }

    private void GhostTargets(List<Target> list)
    {
        if (GhostActive)
        {
            FitD9();
            AddCharacter(list, DarkDef, DarkBody(), () => S(MitaColored ? "d.mita_color" : "d.mita_dark"));
            var w = WindowsTarget();
            if (w != null) list.Add(w);
            var c = ClockTarget();
            if (c != null) list.Add(c);
            var wall = WallTarget();
            if (wall != null) list.Add(wall);
        }
        Chase2.AddTargets(list);
    }

    private static readonly (string Tail, Vector3 Fallback)[] SearchFurniture =
    {
        ("Bedroom MUTable", new Vector3(-1.31f, 0.5f, -3.9f)),
        ("Bedroom Bedtumb", new Vector3(-1.92f, 0.3f, -2.9f)),
        ("BedRoom LongTumb", new Vector3(-3.64f, 0.3f, 2.2f)),
        ("TumbBedroom", new Vector3(-0.61f, 0.5f, -1.37f)),
        ("BedroomCornerTumb", new Vector3(-6.72f, 0.4f, -1.45f)),
    };

    private Target GhostFind(string tail)
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(t => t.Kind == TargetKind.Interactive && t.Path != null && t.Path.EndsWith(tail, StringComparison.Ordinal));
    }

    private Target GhostFindKey(string key)
    {
        Targets.RefreshNow();
        return Targets.All.FirstOrDefault(t => t.Key == key);
    }

    private bool GhostUsable(string rel)
    {
        var go = O.Go(rel);
        if (go == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            var oi = go.GetComponent<ObjectInteractive>();
            return oi != null && oi.active && oi.enabled;
        }
        catch { return false; }
    }

    private GameWayGoal GhostUse(string key, string rel, string tail, string arrived, float radius = 0.85f)
    {
        var at = O.PosOf(rel, Vector3.zero);
        var feet = WorldRefs.FeetOrZero;
        return new GameWayGoal { Key = key, Point = new Vector3(at.x, feet.y, at.z), Radius = radius, LookAt = at, Use = () => GhostFind(tail), ArrivedText = arrived };
    }

    private GameWayGoal GhostWay(string room, Vector3 feet)
    {
        if (room == "dom10") return Chase2.Way(feet);
        if (room == "pokoj9b")
        {
            FitD9();
            return new GameWayGoal { Key = "l11:way:d9", Point = D9.Center - D9.Normal * D9.Approach, Radius = 0.3f, Door = D9, ArrivedText = S("way.arrived_door") };
        }
        if (room != "czarny") return null;
        var zone = RootZoneGoal("l11:way:ghost", GhostZone, new Vector3(-1.7f, 0f, -0.9f));
        if (zone != null && !_ghostUsedFlag) return zone;
        var pm = WorldRefs.PlayerMove;
        bool held = false;
        try { held = pm != null && pm.animationRun; } catch { }
        if (held || Paper.Active || Glue.Active) return WaitGoal("l11:way:wait_game", S("way.wait_game"), null);
        if (!GhostTalkDone) return WaitGoal("l11:way:wait_talk", S("way.wait_talk"), DarkBody() != null ? DarkBody().transform.position + Vector3.up * 1.3f : (Vector3?)null);
        if (GhostUsable(Q3Game + "AnimationPlayer OpenScarf/Interactive ExitWardrobe"))
            return GhostUse("l11:way:wardrobe", Q3Game + "AnimationPlayer OpenScarf/Interactive ExitWardrobe", "Interactive ExitWardrobe", S("way.arrived_wardrobe"));
        if (LookBackPending)
            return new GameWayGoal { Key = "l11:way:wall", Point = feet, Radius = 5f, LookAt = new Vector3(Mathf.Clamp(feet.x, -6.5f, -1.0f), 1.5f, 1.65f), ArrivedText = S("way.arrived_wall") };
        if (GhostUsable(Q3Game + "AnimationPlayer GetPaper Mita/Interactive Mita"))
            return GhostUse("l11:way:give", Q3Game + "AnimationPlayer GetPaper Mita/Interactive Mita", "Interactive Mita", S("way.arrived_give"), 0.7f);
        if (O.Active(Q3 + "/Dialogue/Dialogue Paper"))
            return WaitGoal("l11:way:wait_talk2", S("way.wait_talk"), DarkBody() != null ? DarkBody().transform.position + Vector3.up * 1.0f : (Vector3?)null);
        if (FoundCount >= 5 && GhostUsable(Q3Game + "InteractiveTable"))
            return GhostUse("l11:way:table", Q3Game + "InteractiveTable", "InteractiveTable", S("way.arrived_table"), 0.85f);
        GameWayGoal best = null;
        float bd = float.MaxValue;
        foreach (var (rel, tail) in new[] { (Q3Room + "ItemTake Paper 2", "ItemTake Paper 2"), (Q3Game + "ItemTake Paper 3 Error", "ItemTake Paper 3 Error"), (Q3Game + "PaperClock/ItemTake Paper 1 Clock", "ItemTake Paper 1 Clock") })
        {
            if (!GhostUsable(rel)) continue;
            var at = O.PosOf(rel, Vector3.zero);
            float d = new Vector2(at.x - feet.x, at.z - feet.z).magnitude;
            if (d < bd) { bd = d; best = GhostUse("l11:way:take", rel, tail, S("way.arrived_take"), 0.75f); }
        }
        if (best != null) return best;
        var wb = WindowButtons();
        if (wb.Count > 0)
        {
            var c = WinCenter(wb);
            return new GameWayGoal { Key = "l11:way:windows", Point = new Vector3(-6.05f, feet.y, Mathf.Clamp(c.z, -1.3f, -0.9f)), Radius = 0.45f, LookAt = c, Use = () => GhostFindKey("l11:windows") ?? GhostFind("/WindowError/Panel Quest/Button OK/Quad"), ArrivedText = S("way.arrived_windows") };
        }
        foreach (var (tail, fb) in SearchFurniture.OrderBy(x => new Vector2(O.PosOf(Q3Room + x.Tail, x.Fallback).x - feet.x, O.PosOf(Q3Room + x.Tail, x.Fallback).z - feet.z).magnitude))
        {
            if (!GhostUsable(Q3Room + tail)) continue;
            return GhostUse("l11:way:search", Q3Room + tail, tail, S("way.arrived_search"));
        }
        if (GhostUsable(Q3Game + "Interactive CheckWardrobe"))
            return GhostUse("l11:way:search", Q3Game + "Interactive CheckWardrobe", "Interactive CheckWardrobe", S("way.arrived_search"));
        if (ClockPending)
            return new GameWayGoal { Key = "l11:way:clock", Point = new Vector3(-3.65f, feet.y, 0.9f), Radius = 0.6f, LookAt = ClockPoint, Use = () => GhostFindKey("l11:clock"), ArrivedText = S("way.arrived_clock") };
        var start = ZoneOf(Q3Game + "ErorrWindows/TriggerStart");
        if (start != null) return new GameWayGoal { Key = "l11:way:corner", Point = new Vector3(-6.0f, feet.y, -0.95f), Zone = start, ArrivedText = S("way.arrived_corner") };
        if (FoundCount > 0 && GhostUsable(Q3Game + "InteractiveTable"))
            return GhostUse("l11:way:table", Q3Game + "InteractiveTable", "InteractiveTable", S("way.arrived_table"), 0.85f);
        return null;
    }

    private Collider ZoneOf(string rel)
    {
        var z = O.Go(rel);
        try
        {
            if (z == null || !z.activeInHierarchy) return null;
            var te = z.GetComponent<Trigger_Event>();
            if (te != null && !te.loop && te.enterTime) return null;
            return z.GetComponent<Collider>();
        }
        catch { return null; }
    }

    private bool _ghostUsedFlag => _ghostUsedAt >= 0f || (O.Go(GhostZone) == null && _ghostSeen);

    private Vector3 _loopFeet = new(float.NaN, 0f, 0f);
    private int _loops;
    private bool _paperSaid;

    internal int Loops => _loops;

    private static void Important(string id, string text)
    {
        SceneBeats.Important(id, text);
    }

    private static void SayEvent(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        ModLog.Line("BEAT", $"l11.ghost: {text} (lokacja [{SceneKind.BuildIndex}])");
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1);
    }

    private static string _ringWas, _ringNow;
    private float _ringAt = float.NegativeInfinity;

    private void TickRing()
    {
        if (Now - _ringAt < 3f) return;
        _ringAt = Now;
        try
        {
            var root = Exit10?.transform.parent;
            if (root == null) return;
            const string panel = "AnimationRing NextVersion/AnimationRing/Canvas/Panel/";
            string was = UI.UiText.Collapse(root.Find(panel + "VersionWas/Text")?.GetComponent<UnityEngine.UI.Text>()?.text ?? string.Empty);
            string next = UI.UiText.Collapse(root.Find(panel + "VersionNow/Text")?.GetComponent<UnityEngine.UI.Text>()?.text ?? string.Empty);
            if (!string.IsNullOrEmpty(was)) _ringWas = was;
            if (!string.IsNullOrEmpty(next)) _ringNow = next;
        }
        catch { }
    }

    public void CarryOverBeats()
    {
        if (SceneBeats.HasFired("l11.ring_version") || string.IsNullOrEmpty(_ringWas) || string.IsNullOrEmpty(_ringNow)) return;
        if (Location9.Location9Profile.PlayerClipContains("EnterInInfinityRoom")) SceneBeats.Once("l11.ring_version", F("b.ring_version", _ringWas, _ringNow));
    }

    private static readonly string[] SearchClips = { "PlayerCheck MUTable", "PlayerCheck Bedtumb", "PlayerCheck TumbBedroom", "PlayerCheck LongTumb", "PlayerCheck CornerTumb", "PlayerCheck Wardrobe" };
    private string _searchClip;
    private float _searchAt;
    private int _searchFound;
    private bool _searchSaid;

    private void SearchTick()
    {
        string clip = null;
        float len = 0f;
        try
        {
            var pm = WorldRefs.PlayerMove;
            var c = pm != null && pm.animationRun ? pm.scrAnimationNow?.animationStart : null;
            if (c != null) { clip = c.name; len = c.length; }
        }
        catch { clip = null; }
        if (clip == null || Array.IndexOf(SearchClips, clip) < 0) { _searchClip = null; return; }
        if (clip != _searchClip)
        {
            _searchClip = clip;
            _searchAt = Time.time;
            _searchFound = FoundCount;
            _searchSaid = false;
            return;
        }
        if (_searchSaid || Time.time - _searchAt < len - 0.9f) return;
        _searchSaid = true;
        if (FoundCount != _searchFound) return;
        if (clip == "PlayerCheck MUTable" && GhostUsable(Q3Room + "ItemTake Paper 2")) return;
        if (clip == "PlayerCheck CornerTumb" && GhostUsable(Q3Game + "ItemTake Paper 3 Error")) return;
        SceneBeats.Once("l11.empty." + clip.Substring("PlayerCheck ".Length), S("b.empty"), maxReturns: 0);
    }

    private void GhostTick(string room, float now)
    {
        var feet = WorldRefs.FeetOrZero;
        if (!_room10Seen && feet.y > 10.5f && BkActive("Room 10"))
        {
            _room10Seen = true;
            ModLog.Line("L11", FormattableString.Invariant($"przejście przez szafę: gracz {feet.x:F2};{feet.y:F2};{feet.z:F2} (pokój na wysokości 12 m)"));
            try { Targets.RefreshNow(); } catch { }
            try { PathPlanner.Reset(); } catch { }
            try { Walk.GameWay.Reset(); } catch { }
            Important("l11.wardrobe", S("b.wardrobe"));
        }
        if (_room10Seen) TickRing();
        if (!GhostActive) { Chase2.Tick(); return; }
        if (!float.IsNaN(_loopFeet.x) && Mathf.Abs(Mathf.Abs(feet.x - _loopFeet.x) - 6.98f) < 0.35f && Mathf.Abs(feet.z - _loopFeet.z) < 0.3f && Mathf.Abs(feet.y - _loopFeet.y) < 0.3f)
        {
            _loops++;
            ModLog.Line("L11", FormattableString.Invariant($"pętla pokoju: przeniesienie z {_loopFeet.x:F2};{_loopFeet.z:F2} do {feet.x:F2};{feet.z:F2} ({_loops}. raz)"));
            try { Targets.RefreshNow(); } catch { }
            try { PathPlanner.Reset(); } catch { }
            try { Walk.GameWay.Reset(); } catch { }
            Important("l11.loop", S("b.loop"));
        }
        _loopFeet = feet;
        WindowsTick();
        ClockTick();
        if (room == "czarny" && GhostTalkDone)
        {
            Place("l11.ghost_room", S("b.ghost_room"));
            if (ClockPending) Important("l11.clock_sign", S("b.clock_sign"));
        }
        int stage = -1;
        try { stage = Windows?.stage ?? -1; } catch { }
        if (stage == 0 && !SceneBeats.HasFired("l11.win_first") && O.ActiveSelf(Q3Game + "ErorrWindows/WindowError") && WindowButtons().Count > 0)
            Place("l11.win_first", Dir(S("b.windows_first"), WinCenter(WindowButtons())));
        if (stage == 1 && !SceneBeats.HasFired("l11.windows") && WindowButtons().Count > 0) SceneBeats.Important("l11.windows", Dir(S("b.windows"), WinCenter(WindowButtons())), valid: () => { try { return (Windows?.stage ?? 0) == 1 && WindowButtons().Count > 0; } catch { return false; } });
        if (stage == 1 && !_winAlways && PuzzleMode == AutoMode.Always && _winState == WinState.Idle && WindowButtons().Count > 0)
        {
            _winAlways = true;
            ModLog.Line("L11-WIN", "automat okien rusza sam (ustawienie PuzzleAutoSolve: zawsze)");
            Say(S("win.auto_go"), "walk-nav");
            WindowsClick(auto: true);
        }
        if (SceneBeats.HasFired("l11.windows") && WindowButtons().Count == 0 && O.ActiveSelf(Q3Game + "ItemTake Paper 3 Error")) Place("l11.win_end", S("b.windows_end"));
        try
        {
            var hand = SceneBeats.HasFired("l11.hand") ? null : DarkMita?.handHorror;
            if (hand != null && hand.gameObject.activeInHierarchy && hand.enter) Place("l11.hand", Dir(S("b.hand"), hand.transform.position));
        }
        catch { }
        SearchTick();
        if (Paper.Solved) Place("l11.puzzle_ready", S("b.puzzle_ready"));
        if (Glue.Finished) Place("l11.glue_done", S("b.glue_done"));
        if (GazeGuide.PlayerClip("Player Give Paper")) Place("l11.give", S("b.give"));
        if (!MitaColored) _colorAt = -1f;
        else if (_colorAt < 0f) _colorAt = now;
        else if (now - _colorAt > 1.0f) Important("l11.color", S("b.color"));
        if (_fireAt < 0f && O.Active(Q3Game + "Particle Shadow Fire")) _fireAt = now;
        if (_fireAt > 0f && now - _fireAt > ColorFallback) Important("l11.color", S("b.color"));
        if (!SceneBeats.HasFired("l11.pointer") && ((Glue.Finished && MitaPoints) || LookBackPending)) Important("l11.pointer", S("b.pointer"));
    }

    private static string GhostItem(string raw)
    {
        if (raw.StartsWith("ItemPuzzle", StringComparison.Ordinal)) return Location11Strings.Get("item.piece");
        if (raw == "ItemPictureGhost") return Location11Strings.Get("item.picture");
        return null;
    }

    private static string GhostPlural(string name, int n)
    {
        if (name != Location11Strings.Get("item.piece")) return null;
        return Lang.Count(n, Location11Strings.Get("item.piece_forms"));
    }
}
#endif
