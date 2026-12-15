#if FULL
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Walk;
using UnityEngine;
using Keys = MiSideAccess.Input.Keys;

namespace MiSideAccess.Diagnostics;

internal static class TetrisAutoTest
{
    private static int _phase;
    private static float _startAt = -1f, _phaseAt, _setAt = -10f, _logAt, _cancelAt = -10f;
    private static int _sets, _cancels;
    private static string _hintKey;

    private static float Now => Time.realtimeSinceStartup;

    private static void Log(string text) => ModLog.Line("TEST-STEP", "o20a: " + text);

    private static void Go(int phase, string text)
    {
        _phase = phase;
        _phaseAt = Now;
        if (text != null) Log(text);
    }

    public static void Tick()
    {
        if (_startAt < 0f) { _startAt = Now; _phaseAt = Now; Log("czekam na chodzenie po wczytaniu"); }
        var gc = GameRefs.GameController;
        float since = Now - _phaseAt;
        switch (_phase)
        {
            case 0:
                if (GameplayGate.Mode != GameplayMode.Walk) { if (Now - _startAt > 90f) FullPlayAutopilot.Fail("o20a: chodzenie nie wróciło w 90 s od wczytania"); _phaseAt = Now; return; }
                if (since < 4f) return;
                Go(1, "postać stoi; licznik bezczynności gry na 119,5 s");
                return;
            case 1:
                if (TetrisWatch.Visible) { Go(2, FormattableString.Invariant($"konsola wyjęta po {_sets} ustawieniach licznika; automat {(TetrisAuto.Playing ? "gra" : "STOI")}")); return; }
                if (Now - _setAt > 2.5f && gc != null)
                {
                    _setAt = Now;
                    try { if (gc.timeAFK >= 0f) { gc.timeAFK = 119.5f; _sets++; } } catch { }
                }
                if (since > 30f) FullPlayAutopilot.Fail("o20a: konsola nie wyszła w 30 s od ustawienia licznika");
                return;
            case 2:
                if (!TetrisAuto.Attached) { FullPlayAutopilot.Fail("o20a: konsola zniknęła przed 25 monetami"); return; }
                if (TetrisAuto.Reached25) { Go(3, FormattableString.Invariant($"25 monet po {since:F0} s, żyć {TetrisAuto.Lives}")); return; }
                if (Now - _logAt > 15f) { _logAt = Now; Log(FormattableString.Invariant($"automat gra: wynik {TetrisAuto.Score}, najlepszy {TetrisAuto.Best}, żyć {TetrisAuto.Lives}, po {since:F0} s")); }
                if (since > 150f) FullPlayAutopilot.Fail(FormattableString.Invariant($"o20a: brak 25 monet w 150 s (najlepszy wynik {TetrisAuto.Best}, żyć {TetrisAuto.Lives})"));
                return;
            case 3:
                if (since < 3f) return;
                Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                Go(4, "Shift z Home: zatrzymanie automatu");
                return;
            case 4:
                if (since < 1.5f) return;
                Log($"po Shift z Home automat {(TetrisAuto.Playing ? "GRA" : "stoi")}");
                Keys.Inject(Keys.ItemRead, null, KeyCode.LeftShift);
                Go(5, "Shift z Home: wznowienie automatu");
                return;
            case 5:
                if (since < 2f) return;
                Log($"po drugim Shift z Home automat {(TetrisAuto.Playing ? "gra" : "STOI")}");
                Go(6, null);
                return;
            case 6:
            {
                if (!TetrisWatch.Visible) { if (!string.IsNullOrEmpty(_hintKey)) { TestInput.KeyHold(_hintKey, false, ModLog.LineNo, 0); _hintKey = null; } TestInput.Active = false; Go(7, FormattableString.Invariant($"konsola schowana po {_cancels} naciśnięciach Escape gry")); return; }
                float afk = 0f;
                try { afk = gc?.timeAFK ?? 0f; } catch { }
                if (afk <= -1.09f && Now - _cancelAt > 2.5f && _cancels < 3)
                {
                    _cancelAt = Now;
                    _cancels++;
                    TestInput.Active = true;
                    try { var h = KeyHintWatcher.VisibleComponent(); _hintKey = h != null ? h.nameKey : null; } catch { _hintKey = null; }
                    if (!string.IsNullOrEmpty(_hintKey)) TestInput.KeyHold(_hintKey, true, ModLog.LineNo, 0);
                    TestInput.Tap("Cancel", ModLog.LineNo, 0);
                    Log(FormattableString.Invariant($"Escape gry (Cancel przez TestInput i klawisz prośby „{_hintKey ?? "-"}”), próba {_cancels}, timeAFK {afk:F2}"));
                }
                else if (!string.IsNullOrEmpty(_hintKey) && Now - _cancelAt > 0.2f) { TestInput.KeyHold(_hintKey, false, ModLog.LineNo, 0); _hintKey = null; }
                if (since > 15f) FullPlayAutopilot.Fail("o20a: konsola nie schowała się w 15 s");
                return;
            }
            case 7:
                if (GameplayGate.Mode != GameplayMode.Walk) { if (since > 15f) FullPlayAutopilot.Fail("o20a: chodzenie nie wróciło w 15 s po schowaniu konsoli"); return; }
                Go(8, FormattableString.Invariant($"chodzenie wróciło po {since:F1} s"));
                return;
            case 8:
                if (since < 2f) return;
                Keys.Inject(Keys.Use);
                Go(9, "Enter w chodzeniu");
                return;
            case 9:
                if (since < 2.5f) return;
                Keys.Inject(Keys.RemoteUse);
                Go(10, "G w chodzeniu");
                return;
            case 10:
                if (since < 2.5f) return;
                _phase = 11;
                FullPlayAutopilot.Done("o20a: konsola z automatem sprawdzona, konsola schowana");
                return;
        }
    }

    internal static void Check(string[] seg, Action<bool, string> C)
    {
        bool Has(string s) => seg.Any(l => l.Contains(s));
        static string Tail(string l, string after) { int i = l.IndexOf(after, StringComparison.Ordinal); return i < 0 ? l : l.Substring(i); }
        string Last(string s) { var l = seg.LastOrDefault(x => x.Contains(s)); return l != null ? Tail(l, s.Trim()) : "brak"; }
        bool IsSay(string l) => l.Contains(" SAY-TEST ") || l.Contains(" SAY ");
        C(Has("BUTTON-BRIDGE łatki mostu przycisków: 2 z 2") && Has("BUTTON-BRIDGE zakres: TetrisGame.Update"), "O20A BRIDGE: " + Last(" BUTTON-BRIDGE zakres: TetrisGame"));
        C(Has("TETRIS-AUTO konsola w ręku; automat włączony"), "O20A AUTO: " + Last(" TETRIS-AUTO konsola w ręku"));
        C(Has("TETRIS-AUTO życie 1: automat gra"), "O20A START: " + Last(" TETRIS-AUTO życie 1:"));
        C(seg.Any(l => IsSay(l) && l.Contains("Gra w niej automat")), "O20A SAY-START: " + (seg.FirstOrDefault(l => IsSay(l) && l.Contains("konsolę z grą")) is string s0 ? Tail(s0, "SAY") : "BRAK zdania"));
        int ach = Array.FindIndex(seg, l => l.Contains(" ACH-EVENT ") && l.Contains("wpis nr 6 w"));
        C(ach >= 0, "O20A ACH: " + (ach >= 0 ? Tail(seg[ach], "ACH-EVENT") : "BRAK wpisu nr 6"));
        int r25 = Array.FindIndex(seg, l => l.Contains(" TETRIS-AUTO 25 monet w życiu"));
        C(r25 >= 0 && seg.Skip(r25).Any(l => IsSay(l) && l.Contains("25 monet.")), "O20A 25: " + (r25 >= 0 ? Tail(seg[r25], "TETRIS-AUTO") : "BRAK"));
        var afk = seg.Where(l => l.Contains(" TETRIS-AUTO wynik ") && l.Contains("gra trwa")).ToList();
        int afkBad = afk.Count(l => { var m = System.Text.RegularExpressions.Regex.Match(l, @"timeAFK (-?\d+[.,]\d+)"); return !m.Success || double.Parse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) > -1.09; });
        C(afk.Count > 0 && afkBad == 0, $"O20A AFK: wierszy w trakcie gry {afk.Count}, z licznikiem powyżej −1,1: {afkBad}");
        int stop = Array.FindIndex(seg, l => l.Contains(" TETRIS-AUTO gracz zatrzymał automat"));
        int resume = Array.FindIndex(seg, l => l.Contains(" TETRIS-AUTO gracz włączył automat"));
        bool sayStop = stop >= 0 && seg.Skip(stop).Any(l => IsSay(l) && l.Contains("Automat konsoli zatrzymany"));
        bool sayResume = resume >= 0 && seg.Skip(resume).Any(l => IsSay(l) && l.Contains("Automat konsoli gra."));
        C(stop >= 0 && resume > stop && sayStop && sayResume && Has("o20a: po Shift z Home automat stoi") && Has("o20a: po drugim Shift z Home automat gra"), $"O20A KEY: zatrzymanie {(stop >= 0 ? "jest" : "BRAK")}, wznowienie {(resume > stop ? "jest" : "BRAK")}, zdania {(sayStop && sayResume ? "oba" : "BRAK")}");
        int hide = Array.FindIndex(seg, l => l.Contains(" TETRIS konsola schowana"));
        string sum = Last(" TETRIS-AUTO konsola schowana po");
        var mm = System.Text.RegularExpressions.Regex.Match(sum, @"most: klatek (\d+)");
        C(hide >= 0 && mm.Success && int.Parse(mm.Groups[1].Value) > 0, "O20A HIDE: " + sum);
        C(Has("o20a: chodzenie wróciło"), "O20A WALK: " + Last(" TEST-STEP o20a: chodzenie wróciło"));
        int enter = hide < 0 ? -1 : Array.FindIndex(seg, hide, l => l.Contains(" KEY-TEST " + Keys.Use));
        int g = enter < 0 ? -1 : Array.FindIndex(seg, enter, l => l.Contains(" KEY-TEST " + Keys.RemoteUse));
        bool Refusal(string l) => (l.Contains(" WALK-KEY ") && l.Contains("konsola w ręku")) || (IsSay(l) && (l.Contains("Najpierw schowaj konsolę") || l.Contains("To klawisz gry"))) || (l.Contains(" REMOTE ") && l.Contains("odmowa: gra prosi"));
        bool Answered(int from, int to) => from >= 0 && seg.Skip(from + 1).Take((to > from ? to : seg.Length) - from - 1).Any(l => !Refusal(l) && (IsSay(l) || l.Contains(" USE ") || l.Contains(" REMOTE ") || l.Contains(" WALK-KEY ")));
        int refusals = hide < 0 ? -1 : seg.Skip(hide).Count(Refusal);
        int esc = Array.FindIndex(seg, l => l.Contains(" TEST-STEP o20a: Escape gry"));
        bool hintGone = esc >= 0 && hide >= 0 && seg.Skip(esc).Take(hide - esc + 1).Any(l => l.Contains(" KEYHINT schowana"));
        C(enter >= 0 && g >= 0 && Answered(enter, g) && Answered(g, -1) && refusals == 0 && hintGone, $"O20A ENTER-G: prośba gry o Escape {(hintGone ? "schowana przed konsolą" : "NIE schowana")}, Enter {(Answered(enter, g) ? "odpowiada" : "BEZ odpowiedzi")}, G {(Answered(g, -1) ? "odpowiada" : "BEZ odpowiedzi")}, odmów po schowaniu {refusals}");
        int lives = seg.Count(l => l.Contains(" TETRIS-AUTO życie ") && l.Contains(": automat gra"));
        ModLog.Line("TEST-INFO", $"O20A LIVES: żyć z automatem {lives}; przegrane: {string.Join("; ", seg.Where(l => l.Contains(" TETRIS-AUTO życie ") && l.Contains("skończone")).Select(l => Tail(l, "życie")))}");
        int exc = seg.Count(l => l.Contains("NIE weszła") || l.Contains("NIE weszły") || (l.Contains(" TETRIS-AUTO ") && l.Contains("krok automatu:")));
        C(exc == 0, $"O20A EXC: wyjątków automatu i łatek, które nie weszły: {exc}");
        int stepFail = seg.Count(l => l.Contains(" TEST-STEP-FAIL "));
        C(stepFail == 0, $"O20A STEP-FAIL: {stepFail}");
    }
}
#endif
