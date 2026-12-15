namespace MiSideAccess.Scenes.Location6;

public sealed class Location6KeypadCore
{
    public struct Obs
    {
        public float Now;
        public bool Alive;
        public string Password;
        public int Nope;
        public bool DisplayOn;
        public string Display;
        public bool HandleActive;
    }

    public enum Kind { Entered, Back, Wrong, Timeout, Lock, Open, Off }

    public readonly struct Event
    {
        public readonly Kind Kind;
        public readonly string Digits;
        public Event(Kind kind, string digits) { Kind = kind; Digits = digits; }
        public override string ToString() => Kind + (Digits == null ? string.Empty : ":" + Digits.Length);
    }

    public const float PendingSeconds = 0.6f;
    public const float TimeoutMin = 5.5f;

    private bool _init;
    private string _pw = string.Empty;
    private int _nope;
    private bool _on;
    private string _pending;
    private float _pendingAt;
    private float _lastPressAt = -100f;
    private float _lastBackAt = -100f;
    private readonly Queue<int> _q = new();

    public bool Done { get; private set; }
    public Kind? Final { get; private set; }
    public string Password => _pw;
    public int Nope => _nope;
    public int Queued => _q.Count;

    public void Reset()
    {
        _init = false;
        _pw = string.Empty;
        _nope = 0;
        _on = false;
        _pending = null;
        _pendingAt = 0f;
        _lastPressAt = _lastBackAt = -100f;
        _q.Clear();
        Done = false;
        Final = null;
    }

    public void NotePress(bool back, float now)
    {
        _lastPressAt = now;
        if (back) _lastBackAt = now;
    }

    public List<Event> Step(Obs o)
    {
        var ev = new List<Event>();
        string pw = o.Password ?? string.Empty;
        if (!_init)
        {
            _init = true;
            if (!o.Alive) { Done = true; Final = Kind.Off; return ev; }
            _pw = pw; _nope = o.Nope; _on = o.DisplayOn;
            return ev;
        }
        if (Done) return ev;

        if (!o.Alive)
        {
            Done = true;
            string full = _pending ?? (_pw.Length >= 4 ? _pw : null);
            _pending = null;
            _q.Clear();
            Kind k = o.HandleActive ? Kind.Open : IsX(o.Display) ? Kind.Lock : Kind.Off;
            Final = k;
            ev.Add(new Event(k, full));
            return ev;
        }

        if (o.Nope != 0 && _nope == 0)
        {
            string full = pw.Length >= 4 ? pw : _pending ?? (_pw.Length >= 4 ? _pw : null);
            _pending = null;
            ev.Add(new Event(Kind.Wrong, full));
        }
        else if (o.Nope == 0 && _nope == 0)
        {
            if (pw != _pw)
            {
                if (pw.Length > _pw.Length)
                {
                    if (pw.Length >= 4) { _pending = pw; _pendingAt = o.Now; }
                    else ev.Add(new Event(Kind.Entered, pw));
                }
                else if (pw.Length == 0 && !o.DisplayOn)
                {
                    if (o.Now - _lastPressAt >= TimeoutMin) ev.Add(new Event(Kind.Timeout, string.Empty));
                }
                else ev.Add(new Event(Kind.Back, pw));
            }
            else if (_on && !o.DisplayOn && pw.Length == 0 && o.Now - _lastPressAt >= TimeoutMin)
            {
                ev.Add(new Event(Kind.Timeout, string.Empty));
            }
        }

        if (_pending != null && o.Now - _pendingAt >= PendingSeconds && o.Nope == 0)
        {
            ev.Add(new Event(Kind.Entered, _pending));
            _pending = null;
        }

        _pw = pw;
        _nope = o.Nope;
        _on = o.DisplayOn;
        return ev;
    }

    public void Enqueue(int button)
    {
        if (_q.Count < 8) _q.Enqueue(button);
    }

    public void ClearQueue() => _q.Clear();

    public int? Dequeue(Func<int, bool> ready, int nope, out bool busy)
    {
        busy = false;
        if (_q.Count == 0) return null;
        if (nope != 0) { _q.Clear(); busy = true; return null; }
        int b = _q.Peek();
        bool ok;
        try { ok = ready(b); } catch { ok = false; }
        if (!ok) return null;
        _q.Dequeue();
        return b;
    }

    public enum Gate { Never, NoRight, NoDigits, Ok }

    public static Gate AutoGate(bool never, bool right, bool known) => never ? Gate.Never : !right ? Gate.NoRight : !known ? Gate.NoDigits : Gate.Ok;

    public static bool CodeAllowed(bool right, bool known) => right && known;

    public const int AutoDone = -2;

    public static int? AutoNext(string code, string password, int nope)
    {
        if (string.IsNullOrEmpty(code)) return AutoDone;
        if (nope != 0) return null;
        password ??= string.Empty;
        if (password == code) return AutoDone;
        if (password.Length > 0 && (password.Length >= code.Length || !code.StartsWith(password, StringComparison.Ordinal))) return 10;
        int d = code[password.Length] - '0';
        return d >= 0 && d <= 9 ? d : AutoDone;
    }

    public static bool IsX(string display) => !string.IsNullOrEmpty(display) && display.IndexOf('X') >= 0;

    public static string Spoken(string digits) => string.IsNullOrEmpty(digits) ? string.Empty : string.Join(", ", digits.ToCharArray());

    public static string FourDigits(string s)
    {
        if (s == null) return null;
        var d = new string(s.Where(char.IsDigit).ToArray());
        string rest = new string(s.Where(c => !char.IsWhiteSpace(c) && !char.IsDigit(c)).ToArray());
        return d.Length == 4 && rest.Length == 0 ? d : null;
    }

    public static void Parse(string display, out bool x, out string digits, out int empty)
    {
        display ??= string.Empty;
        x = IsX(display);
        digits = new string(display.Where(char.IsDigit).ToArray());
        empty = display.Count(c => c == '-' || c == '–' || c == '_');
    }

    public static string EmptyWords(int n, Func<string, string> word) => n switch
    {
        1 => word("kp.w_empty1"),
        2 => word("kp.w_empty2"),
        3 => word("kp.w_empty3"),
        4 => word("kp.w_empty4"),
        _ => n + word("kp.w_empty_n"),
    };

    public static string DisplayWords(bool on, string display, Func<string, string> word)
    {
        if (!on) return word("kp.w_off");
        Parse(display, out bool x, out string digits, out int empty);
        if (x) return "X";
        if (digits.Length == 0) return empty > 0 ? EmptyWords(empty, word) : word("kp.w_blank");
        return empty > 0 ? Spoken(digits) + word("kp.w_and") + EmptyWords(empty, word) : Spoken(digits);
    }
}
