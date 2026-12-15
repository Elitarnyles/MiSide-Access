using MiSideAccess.Config;
using MiSideAccess.Diagnostics;

namespace MiSideAccess.A11y;

public static class Speech
{
    private sealed class Utterance
    {
        public string Text;
        public bool Interrupt;
        public string Context;
        public int Redelivery;
        public Func<bool> Valid;
        public double QueuedAt;
        public int MaxReturns = -1;
        public bool KeyAnswer;
        public string HoldKey;
        public int Frame;
        public bool ReturnOnly;
        public bool Urgent;
        public bool VoiceCut;
        public int VoiceReleases;
        public double MaxAge = -1;
        public bool Important;
        public bool Background;
        public bool Preempt;
        public bool KeyMoment;
        public bool SurvivedStop;
        public bool KmWaited;
    }

    private sealed class Spoken
    {
        public string Text;
        public string Context;
        public double End;
        public int Redelivery;
        public Func<bool> Valid;
        public double QueuedAt;
        public int MaxReturns = -1;
        public bool KeyAnswer;
        public string HoldKey;
        public bool ReturnOnly;
        public int VoiceReleases;
        public bool Important;
        public bool Background;
        public double Emitted;
        public bool KeyMoment;
    }

    public const double PreemptSlack = 0.6;

    private static readonly HashSet<string> PreemptDropContexts = new(StringComparer.Ordinal) { "scene", "walk-nav", "walk-result", "world-text", "rt", "mode" };

    public static Func<bool> ChoiceOpenHook;

    private const double ImportantChoiceMaxAge = 20.0;

    private static bool ChoiceOpenNow()
    {
        try { return ChoiceOpenHook?.Invoke() ?? false; } catch { return false; }
    }

    private static double _locationChangedAt = double.NegativeInfinity;
    private static readonly List<string> _droppedByLocation = new();

    public static void LocationChanged()
    {
        lock (Gate)
        {
            _locationChangedAt = Now;
            _droppedByLocation.Clear();
        }
    }

    public static bool DroppedByLocationChange(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        lock (Gate) return _droppedByLocation.Any(t => t.Contains(text, StringComparison.Ordinal));
    }

    public const double BackgroundMaxAge = 3.0;

    public static int BackgroundSaid { get; private set; }
    public static int BackgroundHistoryOnly { get; private set; }
    public static int BackgroundCut { get; private set; }

    private static bool OutranksBackground(Utterance u) =>
        !u.Background && (u.Important || u.KeyAnswer || u.Interrupt || u.Context == "dialogue");

    private static LinkedListNode<Utterance> PickNext(double now)
    {
        LinkedListNode<Utterance> firstOther = null;
        bool outranked = false;
        bool anyBg = false;
        for (var n = Pending.First; n != null; n = n.Next)
        {
            if (n.Value.Background) { anyBg = true; continue; }
            firstOther ??= n;
            if (OutranksBackground(n.Value)) outranked = true;
        }
        if (anyBg)
        {
            var node = Pending.First;
            while (node != null)
            {
                var nx = node.Next;
                var u = node.Value;
                if (u.Background && (outranked || now - u.QueuedAt > BackgroundMaxAge))
                {
                    BackgroundHistoryOnly++;
                    ModLog.Line("SAY-BG-HIST", $"[{u.Context}] {(outranked ? "czeka ważniejsze zdanie" : "nie zdążyło w 3 s")}, tylko w historii: {u.Text}");
                    Pending.Remove(node);
                }
                node = nx;
            }
        }
        if (firstOther != null) return firstOther;
        if (Pending.Count == 0) return null;
        foreach (var s in Timeline) if (s.End > now && !s.Background) return null;
        return Pending.First;
    }

    private sealed class Tracked
    {
        public double Emitted = double.NegativeInfinity;
        public double End = double.NegativeInfinity;
        public double RawEnd = double.NegativeInfinity;
        public bool Cut;
    }

    private static readonly Dictionary<string, Tracked> TrackedTexts = new(StringComparer.Ordinal);

    private static void ForTracked(string text, Action<Tracked> f)
    {
        if (TrackedTexts.Count == 0 || string.IsNullOrEmpty(text)) return;
        foreach (var kv in TrackedTexts)
            if (text.Contains(kv.Key, StringComparison.Ordinal)) f(kv.Value);
    }

    private static bool TrackedAllHeard(string text, double now)
    {
        if (string.IsNullOrEmpty(text)) return false;
        bool anyPart = false, allParts = true;
        bool? whole = null;
        lock (Gate)
        {
            foreach (var kv in TrackedTexts)
            {
                if (!text.Contains(kv.Key, StringComparison.Ordinal)) continue;
                var t = kv.Value;
                bool heard = !t.Cut && !double.IsNegativeInfinity(t.Emitted) && now >= t.RawEnd;
                if (kv.Key.Length >= text.Length) { whole = heard; continue; }
                anyPart = true;
                if (!heard) allParts = false;
            }
        }
        return anyPart ? allParts : whole ?? false;
    }

    public static void Track(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        lock (Gate) { if (!TrackedTexts.ContainsKey(text.Trim())) TrackedTexts[text.Trim()] = new Tracked(); }
    }

    public static bool Heard(string text, double since)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        lock (Gate)
        {
            if (!TrackedTexts.TryGetValue(text.Trim(), out var t)) return false;
            return t.Emitted >= since && !t.Cut && Now >= t.End;
        }
    }

    public static bool HeardFully(string text, double since)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        lock (Gate)
        {
            if (!TrackedTexts.TryGetValue(text.Trim(), out var t)) return false;
            return t.Emitted >= since && !t.Cut && Now >= t.RawEnd;
        }
    }

    public static double? RawStartOfContaining(string text, double since = double.NegativeInfinity)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string t = text.Trim();
        lock (Gate)
        {
            for (int i = RawLog.Count - 1; i >= 0; i--)
                if (RawLog[i].Emitted >= since && !RawLog[i].NeverStarted && RawLog[i].Text.Contains(t, StringComparison.Ordinal)) return RawLog[i].Start;
            return null;
        }
    }

    public static readonly Func<bool> NoReturn = () => false;

    private static readonly object Gate = new();
    private static readonly LinkedList<Utterance> Pending = new();

    private static readonly List<Spoken> Timeline = new();
    private static double _busyUntil;

    private sealed class RawSpoken
    {
        public string Text;
        public string Context;
        public double Start;
        public double End;
        public double Emitted;
        public bool KeyAnswer;
        public Utterance Src;
        public bool NeverStarted;
    }

    private static readonly List<RawSpoken> RawLog = new();
    private static double _rawBusyUntil;

    public static double RawQuietAt { get { lock (Gate) return _rawBusyUntil; } }

    public static (string Text, double End)? LastEmitted(params string[] contexts)
    {
        lock (Gate)
        {
            for (int i = RawLog.Count - 1; i >= 0; i--)
            {
                var r = RawLog[i];
                if (contexts == null || contexts.Length == 0 || Array.IndexOf(contexts, r.Context) >= 0) return (r.Text, r.End);
            }
            return null;
        }
    }

    public static double? RawEndOf(string text, double since = double.NegativeInfinity)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string t = text.Trim();
        lock (Gate)
        {
            for (int i = RawLog.Count - 1; i >= 0; i--)
                if (RawLog[i].Text == t && RawLog[i].Emitted >= since) return RawLog[i].End;
            return null;
        }
    }

    public static List<(string Context, string Text, double Left)> Sounding()
    {
        var list = new List<(string, string, double)>();
        lock (Gate)
        {
            double now = Now;
            foreach (var r in RawLog)
                if (r.End > now) list.Add((r.Context, r.Text, r.End - now));
        }
        return list;
    }

    public static bool CutReader(string why)
    {
        var cut = Sounding();
        if (cut.Count == 0) return false;
        lock (Gate)
        {
            Pending.Clear();
            Timeline.Clear();
            Deferred.Clear();
            KeyMomentAfterStop.Clear();
            double now = Now;
            foreach (var r in RawLog)
            {
                if (r.End <= now) continue;
                if (TrackedTexts.TryGetValue(r.Text, out var tr)) tr.Cut = true;
                r.End = now;
                if (r.Start > now) { r.Start = now; r.NeverStarted = true; }
            }
            _busyUntil = _rawBusyUntil = now;
        }
        foreach (var (ctx, text, left) in cut)
            ModLog.Line("SAY-CUT", $"[{ctx}] ucięte ({why}), zostawało {left.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)} s, nie wraca: {text}");
        if (!TestSink) ScreenReader.Silence();
        return true;
    }

    private static readonly HashSet<string> ProtectedContexts = new(StringComparer.Ordinal)
    {
        "goal", "hint", "day", "dialogue",
        "world-text", "scene", "walk-result", "puzzle",
        "choice",
        "hint-screen",
    };

    private static readonly Dictionary<string, double> MaxReturnAge = new(StringComparer.Ordinal)
    {
        ["walk-result"] = 4.0,
        ["scene"] = 8.0,
        ["puzzle"] = 8.0,
        ["world-text"] = 15.0,
    };

    private static readonly List<Spoken> Deferred = new();
    private static double _lastInterruptAt = double.NegativeInfinity;

    private const double SeriesWindow = 1.0;

    private const double MaxBacklogSeconds = 4.0;

    private static readonly Dictionary<string, double> LastQueued = new(StringComparer.Ordinal);

    public static double LastQueuedAt(string context)
    {
        lock (Gate) return context != null && LastQueued.TryGetValue(context, out double t) ? t : double.NegativeInfinity;
    }

    public static double Clock => Environment.TickCount64 / 1000.0;

    private static readonly Dictionary<string, string> LastTexts = new(StringComparer.Ordinal);

    public static string RecentText(string context, double seconds)
    {
        lock (Gate)
        {
            if (context == null || !LastQueued.TryGetValue(context, out double t) || Clock - t > seconds) return null;
            return LastTexts.TryGetValue(context, out var s) ? s : null;
        }
    }

    public static bool Quiet
    {
        get => _quiet;
        set
        {
            if (_quiet == value) return;
            _quiet = value;
            ModLog.Line("SAY-QUIET", value ? "runda: zdania o tym, co widać, czekają do przerwy" : "przerwa: wstrzymane zdania wracają, jeśli są aktualne");
        }
    }

    private static bool _quiet;

    public static bool QuietSequence
    {
        get => _quietSeq;
        set
        {
            if (_quietSeq == value) return;
            _quietSeq = value;
            ModLog.Line("SAY-QUIET", value ? "sekwencja: tylko odpowiedzi na klawisze, zdania moda czekają (najwyżej 3 s)" : "sekwencja: wstrzymane zdania wracają, jeśli są aktualne i nie starsze niż 3 s");
        }
    }

    private static bool _quietSeq;

    public static bool SequenceOwns { get; set; }

    private const int SequenceDialogueReturns = 5;

    private static readonly HashSet<string> QuietSeqContexts = new(StringComparer.Ordinal) { "scene", "world-text", "rt", "mode", "puzzle", "walk-result" };

    public static void DropSequenceHeld(string why)
    {
        var gone = new List<string>();
        lock (Gate)
        {
            var node = Pending.First;
            while (node != null)
            {
                var next = node.Value;
                var nx = node.Next;
                if (!next.KeyAnswer && next.Context != null && QuietSeqContexts.Contains(next.Context)) { Pending.Remove(node); gone.Add($"[{next.Context}] {next.Text}"); }
                node = nx;
            }
            foreach (var u in HeldBack.Where(u => u.Context != null && QuietSeqContexts.Contains(u.Context)).ToList()) { HeldBack.Remove(u); gone.Add($"[{u.Context}] {u.Text}"); }
            foreach (var u in VoiceHeld.Where(u => u.Context != null && QuietSeqContexts.Contains(u.Context)).ToList()) { VoiceHeld.Remove(u); gone.Add($"[{u.Context}] {u.Text}"); }
            foreach (var s in Deferred.Where(s => s.Context != null && QuietSeqContexts.Contains(s.Context)).ToList()) { Deferred.Remove(s); gone.Add($"[{s.Context}] {s.Text}"); }
        }
        foreach (var g in gone) ModLog.Line("SAY-STALE", $"{why}, przepada: {g}");
    }

    private const double QuietSeqMaxAge = 3.0;

    private static readonly HashSet<string> QuietContexts = new(StringComparer.Ordinal) { "scene", "world-text" };

    private static readonly List<Utterance> HeldBack = new();

    private static void ReleaseHeld()
    {
        if (_quiet || _quietSeq || HeldBack.Count == 0) return;
        double now = Now;
        List<Utterance> toVoice = null;
        lock (Gate)
        {
            foreach (var u in HeldBack)
            {
                bool fresh = u.Important || !(u.Context != null && MaxReturnAge.TryGetValue(u.Context, out double max) && now - u.QueuedAt > max);
                if (u.MaxAge > 0 && now - u.QueuedAt > u.MaxAge) fresh = false;

                bool valid;
                try { valid = u.Valid == null || (u.ReturnOnly && u.Redelivery == 0) || u.Valid(); } catch { valid = false; }
                if (!fresh || !valid)
                {
                    ModLog.Line("SAY-STALE", $"[{u.Context}] wstrzymane w rundzie, w przerwie nieaktualne, przepada: {u.Text}");
                    continue;
                }
                if (VoiceHoldActive) { (toVoice ??= new List<Utterance>()).Add(u); continue; }
                Pending.AddLast(u);
                if (u.Context != null) { LastQueued[u.Context] = now; LastTexts[u.Context] = u.Text; }
            }
            HeldBack.Clear();
        }
        if (toVoice != null) foreach (var u in toVoice) AddVoiceHeld(u, "po rundzie, nagranie trwa");
    }

    private const int MaxRedeliveries = 2;

    private const double ImportantMaxAge = 90.0;

    private const double ImportantHeardEnough = 0.75;

    private const double ImportantSeriesWindow = 2.5;

    public const double KeyMomentQuiet = 1.5;

    private const double KeyMomentHeardEnough = 0.9;

    private const double KeyMomentTail = 0.15;

    private static readonly List<Utterance> KeyMomentAfterStop = new();
    private static double _keyMomentReleaseAt = double.NegativeInfinity;
    private static double _keyMomentStopAt = double.NegativeInfinity;
    private static bool _kmHoldLogged;

    public static int KeyMomentReturns { get; private set; }

    private static bool KeyMomentHolding(double now)
    {
        lock (Gate)
        {
            if (KeyMomentAfterStop.Count > 0) return true;
            foreach (var d in Deferred) if (d.KeyMoment) return true;
            foreach (var r in RawLog) if (r.End > now + KeyMomentTail && r.Src != null && r.Src.KeyMoment && !r.NeverStarted) return true;
        }
        return false;
    }

    public static bool KeyMomentWindow
    {
        get
        {
            double now = Now;
            lock (Gate)
            {
                if (KeyMomentAfterStop.Count > 0) return true;
                foreach (var p in Pending) if (p.KeyMoment) return true;
                foreach (var r in RawLog) if (r.End > now && r.Src != null && r.Src.KeyMoment) return true;
            }
            return false;
        }
    }

    private static bool SaidElsewhereSince(string text, double since)
    {
        lock (Gate) return TrackedTexts.TryGetValue(text.Trim(), out var t) && !t.Cut && t.Emitted > since;
    }

    private static void ReleaseKeyMoments()
    {
        List<Utterance> list;
        double since;
        lock (Gate)
        {
            if (KeyMomentAfterStop.Count == 0 || Clock < _keyMomentReleaseAt) return;
            list = KeyMomentAfterStop.ToList();
            KeyMomentAfterStop.Clear();
            since = _keyMomentStopAt;
        }
        var back = new List<Utterance>();
        foreach (var u in list)
        {
            bool valid;
            bool dialogueWaiting = u.Context == "dialogue" && !u.KeyMoment && u.Redelivery == 0;
            try { valid = u.Valid == null || dialogueWaiting || (u.ReturnOnly && u.Redelivery == 0) || u.Valid(); } catch { valid = dialogueWaiting; }
            if (!valid) { ModLog.Line("SAY-STALE", $"[{u.Context}] po uciszeniu w kluczowej chwili nieaktualne, nie wraca: {u.Text}"); continue; }
            if (u.Important && SaidElsewhereSince(u.Text, since)) { ModLog.Line("SAY-KM", $"[{u.Context}] padło w międzyczasie w innej wypowiedzi, nie wraca: {u.Text}"); continue; }
            back.Add(u);
        }
        if (back.Count == 0) return;
        if (VoiceHoldActive)
        {
            foreach (var u in back) AddVoiceHeld(u, "po uciszeniu w kluczowej chwili, nagranie trwa");
            return;
        }
        lock (Gate) { for (int i = back.Count - 1; i >= 0; i--) Pending.AddFirst(back[i]); }
        foreach (var u in back)
        {
            if (u.KeyMoment && u.Redelivery > 0) KeyMomentReturns++;
            ModLog.Line("SAY-KM", FormattableString.Invariant($"[{u.Context}] po {KeyMomentQuiet:F1} s ciszy {(u.KeyMoment ? (u.Redelivery > 0 ? "wraca kluczowa chwila" : "pada kluczowa chwila, która nie zdążyła zabrzmieć") : "pada zdanie, które czekało za kluczową chwilą")}: {u.Text}"));
        }
    }

    private static double HeardFraction(string text, double now)
    {
        lock (Gate)
        {
            for (int i = RawLog.Count - 1; i >= 0; i--)
            {
                var r = RawLog[i];
                if (r.Text != text) continue;
                double dur = r.End - r.Start;
                if (dur <= 0) return 1.0;
                return Math.Clamp((now - r.Start) / dur, 0.0, 1.0);
            }
        }
        return 0.0;
    }

    private static string _lastText = string.Empty;
    private static long _lastTextAt = long.MinValue;

    private const long DedupWindowMs = 300;

    public static string DetectedReader { get; private set; }

    public static string LastAnnouncement { get; private set; } = string.Empty;

    public static bool Ready { get; private set; }

    public static bool TestSink { get; set; }

    private static double Now => Environment.TickCount64 / 1000.0;

    public static void Initialize()
    {
        if (!ScreenReader.Available)
        {
            ModLog.Error($"Mowa niedostępna. {ScreenReader.LoadError}");
            ModLog.Error("prism.dll powinien leżeć w folderze UserLibs gry.");
            Ready = false;
            return;
        }

        ScreenReader.TrySapi(Settings.AllowSapi.Value);

        string reader = ScreenReader.DetectScreenReader();
        DetectedReader = string.IsNullOrEmpty(reader) ? null : reader;
        Ready = true;

        ModLog.Info($"Prism {ScreenReader.LibraryVersion ?? "?"} wczytany. Czytnik ekranu: {DetectedReader ?? "nie wykryto"}; wyjście mowy: {ScreenReader.CurrentOutputName ?? "brak"}.");
        if (DetectedReader == null && !Settings.AllowSapi.Value)
        {
            ModLog.Warn("Nie działa żaden czytnik ekranu, a głos Windows (AllowSapi) jest wyłączony. Mod sprawdza co kilka sekund, czy czytnik już działa; do tego czasu wypowiedzi trafiają tylko do logu.");
            if (!TestSink) ScreenReader.SpeakOnceWithEngine(Localization.Strings.T("msg.no_screen_reader"));
        }
    }

    public static void Shutdown()
    {
        lock (Gate) { Pending.Clear(); Timeline.Clear(); Deferred.Clear(); }
        ScreenReader.Unload();
        Ready = false;
    }

    public static double EstimateSeconds(string text)
    {
        int cps = 18;
        try { cps = Math.Clamp(Settings.SpeechCharsPerSecond.Value, 5, 80); } catch { }
        return 0.35 + (text?.Length ?? 0) / (double)cps;
    }

    public static void Say(string text, bool interrupt = true, string context = null, bool allowRepeat = false, Func<bool> valid = null, int maxReturns = -1, string holdKey = null,
        bool returnOnly = false, bool urgent = false, bool voiceCut = false, bool important = false, bool background = false, bool preempt = false,
        bool keyMoment = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();
        if (keyMoment && !background) important = true;
        if (important) Track(text);
        if (background) { interrupt = false; important = false; keyMoment = false; valid = NoReturn; }
        if (!important) preempt = false;

        if (!Settings.Enabled.Value)
        {
            ModLog.Line("SAY-MUTED", $"[{context}] {text}");
            return;
        }

        if (!Ready && !TestSink)
        {
            ModLog.Line("SAY-NOSR", $"[{context}] {text}");
            return;
        }

        if (Quiet && context != null && QuietContexts.Contains(context))
        {
            lock (Gate) HeldBack.Add(new Utterance { Text = text, Interrupt = false, Context = context, Valid = valid, QueuedAt = Environment.TickCount64 / 1000.0, MaxReturns = maxReturns, HoldKey = holdKey, ReturnOnly = returnOnly, Important = important, KeyMoment = keyMoment });
            ModLog.Line("SAY-HOLD", $"[{context}] czeka do przerwy w rundzie: {text}");
            return;
        }
        if (_quietSeq && context != null && QuietSeqContexts.Contains(context))
        {
            lock (Gate) HeldBack.Add(new Utterance { Text = text, Interrupt = false, Context = context, Valid = valid, QueuedAt = Environment.TickCount64 / 1000.0, MaxReturns = maxReturns, HoldKey = holdKey, ReturnOnly = returnOnly, MaxAge = important ? -1 : QuietSeqMaxAge, Important = important, KeyMoment = keyMoment });
            ModLog.Line("SAY-HOLD", $"[{context}] czeka (sekwencja, najwyżej 3 s): {text}");
            return;
        }

        bool keyAnswer = IsKeyAnswerFor(context);

        if (VoiceHoldActive && !keyAnswer && !urgent && context != null && VoiceHeldContexts.Contains(context))
        {
            bool seqShort = SequenceOwns && QuietSeqContexts.Contains(context);
            AddVoiceHeld(new Utterance { Text = text, Interrupt = false, Context = context, Valid = valid, QueuedAt = Clock, MaxReturns = seqShort ? 0 : maxReturns, HoldKey = holdKey, Frame = FrameNow, ReturnOnly = returnOnly, MaxAge = seqShort && !important ? QuietSeqMaxAge : -1, Important = important, KeyMoment = keyMoment }, seqShort ? "nagranie trwa, sekwencja: najwyżej 3 s" : "nagranie trwa");
            return;
        }

        lock (Gate)
        {
            long now = Environment.TickCount64;
            if (!allowRepeat && text == _lastText && now - _lastTextAt < DedupWindowMs)
            {
                ModLog.Verbose("SAY-DEDUP", $"[{context}] {text}");
                return;
            }

            _lastText = text;
            _lastTextAt = now;

            if (interrupt) DropQueued(context);
            if (preempt)
            {
                var node = Pending.First;
                while (node != null)
                {
                    var nx = node.Next;
                    var p = node.Value;
                    if (!p.Important && !p.KeyAnswer && p.Context != null && PreemptDropContexts.Contains(p.Context))
                    {
                        ModLog.Line("SAY-STALE", $"[{p.Context}] czekało przed zdaniem wagi z pierwszeństwem, nieaktualne, przepada: {p.Text}");
                        Pending.Remove(node);
                    }
                    node = nx;
                }
            }
            if (background)
            {
                foreach (var p in Pending)
                {
                    if (!OutranksBackground(p)) continue;
                    BackgroundHistoryOnly++;
                    ModLog.Line("SAY-BG-HIST", $"[{context}] czeka ważniejsze zdanie, tylko w historii: {text}");
                    return;
                }
            }
            var nu = new Utterance { Text = text, Interrupt = interrupt, Context = context, Valid = valid, QueuedAt = now / 1000.0, MaxReturns = background ? 0 : maxReturns, KeyAnswer = keyAnswer && !background, HoldKey = holdKey, Frame = FrameNow,
                ReturnOnly = returnOnly, Urgent = urgent, VoiceCut = voiceCut, Important = important, Background = background, Preempt = preempt, KeyMoment = keyMoment };
            LinkedListNode<Utterance> before = null;
            if (keyMoment)
            {
                before = Pending.First;
                while (before != null && (before.Value.Interrupt || before.Value.KeyAnswer || before.Value.KeyMoment)) before = before.Next;
            }
            else if (important && !KeyMomentWindow)
            {
                before = Pending.First;
                while (before != null && (before.Value.Interrupt || before.Value.KeyAnswer || before.Value.Important)) before = before.Next;
            }
            if (before != null) Pending.AddBefore(before, nu);
            else Pending.AddLast(nu);

            if (context != null) { LastQueued[context] = now / 1000.0; LastTexts[context] = text; }
        }
    }

    public static void SayVerbatim(string text, string context = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();

        if (!Settings.Enabled.Value) { ModLog.Line("SAY-MUTED", $"[{context}] {text}"); return; }
        if (!Ready && !TestSink) { ModLog.Line("SAY-NOSR", $"[{context}] {text}"); return; }

        lock (Gate)
        {
            DropQueued(context);
            Pending.AddLast(new Utterance { Text = text, Interrupt = true, Context = context, QueuedAt = Now, KeyAnswer = true, Frame = FrameNow });
            if (context != null) { LastQueued[context] = Environment.TickCount64 / 1000.0; LastTexts[context] = text; }
            _lastText = text;
            _lastTextAt = Environment.TickCount64;
        }
    }

    public static void SayNow(string text, string context = null, bool force = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();

        if (!force && !Settings.Enabled.Value) { ModLog.Line("SAY-MUTED", $"[{context}] {text}"); return; }
        lock (Gate) { Pending.Clear(); Timeline.Clear(); Deferred.Clear(); RawLog.Clear(); KeyMomentAfterStop.Clear(); _busyUntil = _rawBusyUntil = Now; }
        if (TestSink) { ModLog.Line("SAY-TEST", $"[{context}] (od razu) {text}"); LastAnnouncement = text; return; }
        if (!Ready) { ModLog.Line("SAY-NOSR", $"[{context}] {text}"); return; }

        bool ok = ScreenReader.Output(text, true);
        ModLog.Line(ok ? "SAY" : "SAY-NOSR", $"[{context}] (od razu) {text}");
        LastAnnouncement = text;
    }

    private static void DropQueued(string context)
    {
        var node = Pending.First;
        while (node != null)
        {
            var next = node.Next;
            if (node.Value.Context == context)
            {
                ModLog.Verbose("SAY-DROP", $"[{node.Value.Context}] {node.Value.Text}");
                Pending.Remove(node);
            }
            node = next;
        }
    }

    public static int QueueLength
    {
        get { lock (Gate) return Pending.Count; }
    }

    public static bool ProtectedBusy(params string[] except)
    {
        lock (Gate)
        {
            double now = Now;
            foreach (var u in Pending)
                if (u.Context != null && ProtectedContexts.Contains(u.Context) && Array.IndexOf(except, u.Context) < 0) return true;
            foreach (var s in Timeline)
                if (s.End > now && ProtectedContexts.Contains(s.Context) && Array.IndexOf(except, s.Context) < 0) return true;
            foreach (var s in Deferred)
                if (s.Context != null && Array.IndexOf(except, s.Context) < 0) return true;
            if (VoiceBusy) return true;
            return false;
        }
    }

    public static void Pump()
    {
        if (!Ready && !TestSink) return;

        ReleaseHeld();
        ReleaseVoiceHeldIfDone();
        if (!VoiceHoldActive) ReleaseDeferred();
        ReleaseKeyMoments();

        bool voiceMode = VoiceModeOn;
        if (voiceMode) KeyAnswersFirst();

        bool first = true;
        while (true)
        {
            Utterance u;
            lock (Gate)
            {
                if (Pending.Count == 0) return;
                var pick = PickNext(Now);
                if (pick == null) return;
                if (!pick.Value.KeyAnswer && !pick.Value.Interrupt && !pick.Value.Urgent && KeyMomentHolding(Now))
                {
                    var n = Pending.First;
                    while (n != null && !(n.Value.KeyAnswer || n.Value.Interrupt || n.Value.Urgent)) n = n.Next;
                    if (n == null)
                    {
                        if (!_kmHoldLogged) { _kmHoldLogged = true; ModLog.Line("SAY-KM-HOLD", $"[{pick.Value.Context}] czeka w kolejce moda, aż kluczowa chwila wybrzmi: {pick.Value.Text}"); }
                        foreach (var w in Pending) if (!w.KeyAnswer) w.KmWaited = true;
                        return;
                    }
                    pick = n;
                }
                u = pick.Value;
                if (u.KmWaited && u.Context == "scene" && u.Valid != null && !u.ReturnOnly && !u.KeyMoment)
                {
                    bool stillValid;
                    try { stillValid = u.Valid(); } catch { stillValid = false; }
                    if (!stillValid)
                    {
                        Pending.Remove(pick);
                        ModLog.Line("SAY-STALE", $"[{u.Context}] czekało za kluczową chwilą, w tym czasie nieaktualne, przepada: {u.Text}");
                        continue;
                    }
                }
                if (voiceMode && !u.KeyAnswer && !u.Urgent && u.Context != "speaker" && KeyAnswerSounding()) return;
                Pending.Remove(pick);
                if (u.KeyMoment && SaidElsewhereSince(u.Text, u.QueuedAt))
                {
                    ModLog.Line("SAY-STALE", $"[{u.Context}] kluczowa chwila padła już w odpowiedzi na klawisz, drugi raz nie pada: {u.Text}");
                    continue;
                }
            }

            bool interrupt = u.Interrupt && first;
            if (!interrupt && first && OutranksBackground(u))
            {
                double nowBg = Now;
                foreach (var s in Timeline)
                {
                    if (!s.Background || s.End <= nowBg) continue;
                    interrupt = true;
                    BackgroundCut++;
                    ModLog.Line("SAY-BG-CUT", $"[{s.Context}] kwestia w tle ucięta przez [{u.Context}]{(u.Important ? " (zdanie wagi)" : string.Empty)}: {s.Text}");
                }
            }
            if (voiceMode && first && !interrupt && u.KeyAnswer && NonKeySounding())
            {
                interrupt = true;
                ModLog.Verbose("SAY-KEYFIRST", $"[{u.Context}] odpowiedź na klawisz ucina zdania, które padły same: {u.Text}");
            }
            bool preemptCut = false;
            if (!interrupt && first && u.Preempt)
            {
                double nowP = Now, until = nowP;
                bool plain = false;
                lock (Gate)
                {
                    foreach (var r in RawLog)
                    {
                        if (r.End <= nowP) continue;
                        until = Math.Max(until, r.End);
                        if (!(r.Src?.Important ?? false)) plain = true;
                    }
                }
                if (plain && until - nowP > PreemptSlack)
                {
                    interrupt = true;
                    preemptCut = true;
                    ModLog.Line("SAY-PREEMPT", FormattableString.Invariant($"[{u.Context}] zdanie wagi z pierwszeństwem ucina zaległość {until - nowP:F1} s: {u.Text}"));
                }
            }
            first = false;

            double now = Now;
            if (interrupt)
            {
                HashSet<string> enough = null;
                foreach (var s in Timeline)
                {
                    if (!s.Important || s.End <= now) continue;
                    double frac = HeardFraction(s.Text, now);
                    if (frac < (s.KeyMoment ? KeyMomentHeardEnough : ImportantHeardEnough)) continue;
                    (enough ??= new HashSet<string>(StringComparer.Ordinal)).Add(s.Text);
                    ForTracked(s.Text, tr => { tr.Cut = false; tr.End = now; tr.RawEnd = now; });
                    ModLog.Line("SAY-ENOUGH", FormattableString.Invariant($"[{s.Context}] zdanie wagi przerwane po {frac * 100:F0}% szacunku: uznane za wysłuchane, nie wraca: {s.Text}"));
                }
                foreach (var s in Timeline)
                {
                    if (enough != null && enough.Contains(s.Text)) continue;
                    if (s.End > now) ForTracked(s.Text, tr => tr.Cut = true);
                    if (s.End <= now || s.Context == null || !ProtectedContexts.Contains(s.Context)) continue;
                    if (preemptCut && !s.Important && s.Context != "dialogue" && s.Context != "choice")
                    {
                        ModLog.Line("SAY-LOST", $"[{s.Context}] ucięte przez zdanie wagi z pierwszeństwem, nieaktualne, nie wraca: {s.Text}");
                        continue;
                    }
                    if (s.Context == u.Context && !s.Important) continue;
                    if (u.Text.Contains(s.Text, StringComparison.Ordinal)) continue;
                    if (SequenceOwns && QuietSeqContexts.Contains(s.Context) && !s.Important)
                    {
                        ModLog.Line("SAY-LOST", $"[{s.Context}] przerwane w sekwencji czasu rzeczywistego, nie wraca: {s.Text}");
                        continue;
                    }
                    if (VoiceHoldActive && s.Context != "dialogue")
                    {
                        if (ReturnsLeft(s.Redelivery, s.MaxReturns, s.VoiceReleases, out string lost))
                            AddVoiceHeld(new Utterance { Text = s.Text, Context = s.Context, Valid = s.Valid, QueuedAt = s.QueuedAt, MaxReturns = s.MaxReturns, Redelivery = s.Redelivery + 1, HoldKey = s.HoldKey, Frame = FrameNow, ReturnOnly = s.ReturnOnly, VoiceReleases = s.VoiceReleases, Important = s.Important, KeyMoment = s.KeyMoment }, "przerwane w czasie nagrania");
                        else ModLog.Line("SAY-LOST", $"[{s.Context}] przerwane w czasie nagrania, {lost}: {s.Text}");
                        continue;
                    }
                    Defer(s, u.Context, now);
                }
                if (!VoiceHoldActive)
                {
                    List<RawSpoken> rawImp;
                    lock (Gate) rawImp = RawLog.Where(r => r.End > now && r.Src != null && r.Src.Important && !r.KeyAnswer).ToList();
                    foreach (var r in rawImp)
                    {
                        if (enough != null && enough.Contains(r.Text)) continue;
                        if (u.Text.Contains(r.Text, StringComparison.Ordinal)) continue;
                        if (Timeline.Any(s => s.End > now && s.Text == r.Text)) continue;
                        if (TrackedAllHeard(r.Text, now)) continue;
                        double frac = r.End > r.Start ? Math.Clamp((now - r.Start) / (r.End - r.Start), 0.0, 1.0) : 1.0;
                        if (frac >= (r.Src.KeyMoment ? KeyMomentHeardEnough : ImportantHeardEnough))
                        {
                            (enough ??= new HashSet<string>(StringComparer.Ordinal)).Add(r.Text);
                            ForTracked(r.Text, tr => { tr.Cut = false; tr.End = now; tr.RawEnd = now; });
                            ModLog.Line("SAY-ENOUGH", FormattableString.Invariant($"[{r.Context}] zdanie wagi przerwane po {frac * 100:F0}% szacunku (oś bez obcięcia): uznane za wysłuchane, nie wraca: {r.Text}"));
                            continue;
                        }
                        var s0 = r.Src;
                        Defer(new Spoken { Text = s0.Text, Context = s0.Context, End = r.End, Redelivery = s0.Redelivery, Valid = s0.Valid, QueuedAt = s0.QueuedAt, MaxReturns = s0.MaxReturns,
                            KeyAnswer = s0.KeyAnswer, HoldKey = s0.HoldKey, ReturnOnly = s0.ReturnOnly, VoiceReleases = s0.VoiceReleases, Important = true, Background = s0.Background, Emitted = r.Emitted, KeyMoment = s0.KeyMoment }, u.Context, now);
                    }
                }
                lock (Gate)
                {
                    foreach (var r in RawLog)
                    {
                        if (r.End <= now) continue;
                        if (enough == null || !enough.Contains(r.Text)) ForTracked(r.Text, tr2 => tr2.Cut = true);
                        r.End = now;
                        if (r.Start > now) { r.Start = now; r.NeverStarted = true; }
                    }
                    _rawBusyUntil = now;
                }
                Timeline.Clear();
                _busyUntil = now;
                _lastInterruptAt = now;
            }

            Emit(u, interrupt);

            double start = Math.Min(Math.Max(now, _busyUntil), now + MaxBacklogSeconds);
            double end = start + EstimateSeconds(u.Text);
            _busyUntil = end;
            Timeline.RemoveAll(s => s.End <= now);
            Timeline.Add(new Spoken { Text = u.Text, Context = u.Context, End = end, Redelivery = u.Redelivery, Valid = u.Valid, QueuedAt = u.QueuedAt, MaxReturns = u.MaxReturns, KeyAnswer = u.KeyAnswer, HoldKey = u.HoldKey, ReturnOnly = u.ReturnOnly, VoiceReleases = u.VoiceReleases, Important = u.Important, Background = u.Background, Emitted = now, KeyMoment = u.KeyMoment });
            if (u.KeyMoment) _kmHoldLogged = false;
            if (u.Background) { BackgroundSaid++; ModLog.Line("SAY-BG", FormattableString.Invariant($"[{u.Context}] w ciszy, {now - u.QueuedAt:F1} s po napisie: {u.Text}")); }
            double rawEnd;
            double rawStart;
            lock (Gate)
            {
                rawStart = Math.Max(now, _rawBusyUntil);
                rawEnd = rawStart + EstimateSeconds(u.Text);
                _rawBusyUntil = rawEnd;
                RawLog.Add(new RawSpoken { Text = u.Text, Context = u.Context, Start = rawStart, End = rawEnd, Emitted = now, KeyAnswer = u.KeyAnswer, Src = u });
                if (RawLog.Count > 80) RawLog.RemoveRange(0, RawLog.Count - 80);
            }
            if (u.Context == "speaker" && _voicePlaying)
                ModLog.Line("SAY-VNAME", $"imię zacznie brzmieć za {(rawStart - now).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} s, {(rawStart - _voiceStartedAt).ToString("F2", System.Globalization.CultureInfo.InvariantCulture)} s po starcie nagrania: {u.Text}");
            else if (_voicePlaying && !u.KeyAnswer && !u.Urgent && u.Context != null && VoiceHeldContexts.Contains(u.Context))
                ModLog.Line("SAY-VTALK", $"[{u.Context}] w czasie nagrania, nie odpowiedź na klawisz: {u.Text}");
            ForTracked(u.Text, tracked =>
            {
                if (!tracked.Cut && tracked.Emitted > double.NegativeInfinity && tracked.RawEnd > now && tracked.RawEnd <= rawEnd) return;
                tracked.Emitted = now; tracked.End = end; tracked.RawEnd = rawEnd; tracked.Cut = false;
            });
        }
    }

    private static bool StillValid(Spoken s, double now)
    {
        if (!s.Important && s.Context != null && MaxReturnAge.TryGetValue(s.Context, out double max) && now - s.QueuedAt > max) return false;
        if (s.Important && now - s.QueuedAt > ImportantChoiceMaxAge && ChoiceOpenNow()) return false;
        if (s.QueuedAt < _locationChangedAt && s.Context != "dialogue" && !s.KeyMoment)
        {
            lock (Gate) if (!_droppedByLocation.Contains(s.Text)) { _droppedByLocation.Add(s.Text); if (_droppedByLocation.Count > 40) _droppedByLocation.RemoveAt(0); }
            ModLog.Line("SAY-LOC", $"[{s.Context}] zdanie sprzed zmiany lokacji: {s.Text}");
            return false;
        }
        if (s.Valid == null) return true;
        try { return s.Valid(); }
        catch { return false; }
    }

    private static void Defer(Spoken s, string by, double now)
    {
        if (Deferred.Any(d => d.Text == s.Text)) return;
        if (!StillValid(s, now))
        {
            ModLog.Line("SAY-STALE", $"[{s.Context}] przerwane przez [{by}], nieaktualne, nie wraca: {s.Text}");
            return;
        }
        int limit = s.MaxReturns >= 0 ? s.MaxReturns : MaxRedeliveries;
        if (s.Important) limit = now - s.QueuedAt <= ImportantMaxAge ? (s.MaxReturns >= 0 ? s.MaxReturns : int.MaxValue) : 0;
        if (SequenceOwns && s.Context == "dialogue") limit = Math.Max(limit, SequenceDialogueReturns);
        if (s.Redelivery >= limit)
        {
            ModLog.Line("SAY-LOST", $"[{s.Context}] przerwane po raz {s.Redelivery + 1}, nie wraca: {s.Text}");
            return;
        }
        ModLog.Line("SAY-CUT", $"[{s.Context}] przerwane przez [{by}], wraca po serii klawiszy: {s.Text}");
        Deferred.Add(s);
    }

    private static void ReleaseDeferred()
    {
        if (Deferred.Count == 0) return;
        double now = Now;
        if (now - _lastInterruptAt < SeriesWindow) return;
        lock (Gate)
        {
            foreach (var p in Pending) if (p.Interrupt) return;
            bool impReady = now - _lastInterruptAt >= ImportantSeriesWindow;
            List<Spoken> keep = null;
            var plain = Deferred.Where(d => !d.Important).ToList();
            if (!impReady)
            {
                keep = Deferred.Where(d => d.Important).ToList();
                if (keep.Count > 0)
                {
                    double firstImp = keep.Min(d => d.QueuedAt);
                    var later = plain.Where(d => d.QueuedAt > firstImp && d.Context == "dialogue").ToList();
                    keep.AddRange(later);
                    plain.RemoveAll(d => later.Contains(d));
                }
            }
            var order = (impReady ? Deferred.Where(d => d.Important).OrderBy(d => d.QueuedAt) : Enumerable.Empty<Spoken>()).Concat(plain.OrderBy(d => d.QueuedAt)).ToList();
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var s = order[i];
                if (!StillValid(s, now))
                {
                    ModLog.Line("SAY-STALE", $"[{s.Context}] nieaktualne po serii klawiszy, nie wraca: {s.Text}");
                    continue;
                }
                string text = WithoutWeightsSaidLater(s, now, out bool stripped);
                if (text == null)
                {
                    ModLog.Line("SAY-STALE", $"[{s.Context}] zdanie wagi padło już w późniejszej wypowiedzi, nie wraca: {s.Text}");
                    continue;
                }
                if (Pending.Any(p => p.Text == text)) continue;
                if ((_quietSeq || SequenceOwns) && s.Context != null && QuietSeqContexts.Contains(s.Context) && !s.Important)
                {
                    ModLog.Line("SAY-STALE", $"[{s.Context}] sekwencja czasu rzeczywistego, po serii klawiszy nie wraca: {s.Text}");
                    continue;
                }
                if (stripped) ModLog.Line("SAY-CUT", $"[{s.Context}] wraca bez zdania wagi, które padło w późniejszej wypowiedzi: {text}");
                Pending.AddFirst(new Utterance { Text = text, Interrupt = false, Context = s.Context, Redelivery = s.Redelivery + 1, Valid = s.Valid, QueuedAt = s.QueuedAt, MaxReturns = stripped ? 0 : s.MaxReturns, Important = s.Important && !stripped, KeyMoment = s.KeyMoment && !stripped });
            }
            Deferred.Clear();
            if (keep != null) Deferred.AddRange(keep);
        }
    }

    private const double StrippedLineMaxAge = 8.0;

    private static string WithoutWeightsSaidLater(Spoken s, double now, out bool stripped)
    {
        stripped = false;
        string text = s.Text;
        if (TrackedTexts.Count == 0 || string.IsNullOrEmpty(text)) return text;
        foreach (var kv in TrackedTexts)
        {
            if (string.IsNullOrEmpty(kv.Key) || !text.Contains(kv.Key, StringComparison.Ordinal)) continue;
            var t = kv.Value;
            if (t.Cut || double.IsNegativeInfinity(t.Emitted) || t.Emitted <= s.Emitted + 0.001) continue;
            if (kv.Key.Length >= text.Length) return null;
            text = text.Replace(kv.Key, string.Empty).Trim();
            stripped = true;
        }
        if (!stripped) return text;
        if (text.Length == 0) return null;
        if (now - s.QueuedAt > StrippedLineMaxAge) return null;
        return text;
    }

    public static int SpokenCount { get; private set; }

    private static void Emit(Utterance u, bool interrupt)
    {
        SpokenCount++;
        string mark = (interrupt ? "" : " +") + (u.Redelivery > 0 ? " (powtórka)" : "")
            + (u.KeyAnswer && u.Context != null && VoiceHeldContexts.Contains(u.Context) && VoiceModeOn ? " (klawisz)" : "");
        if (TestSink)
        {
            ModLog.Line("SAY-TEST", $"[{u.Context}]{mark} {u.Text}");
            LastAnnouncement = u.Text;
            return;
        }

        bool ok = ScreenReader.Output(u.Text, interrupt);
        ModLog.Line(ok ? "SAY" : "SAY-NOSR", $"[{u.Context}]{mark} {u.Text}");
        LastAnnouncement = u.Text;
    }

    public static void Silence()
    {
        lock (Gate) { Pending.Clear(); Timeline.Clear(); Deferred.Clear(); HeldBack.Clear(); VoiceHeld.Clear(); RawLog.Clear(); KeyMomentAfterStop.Clear(); _busyUntil = _rawBusyUntil = Now; }
        if (!TestSink) ScreenReader.Silence();
    }

    private static double _lastKeyAt = double.NegativeInfinity;

    private const double KeyAnswerWindow = 1.5;

    public static void NoteKey()
    {
        _lastKeyAt = Clock;
        lock (Gate) if (KeyMomentAfterStop.Count > 0) _keyMomentReleaseAt = Math.Max(_keyMomentReleaseAt, _lastKeyAt + KeyMomentQuiet);
    }

    public static bool IsKeyAnswerNow => Clock - _lastKeyAt <= KeyAnswerWindow;

    private const double HeldKeyAnswerWindow = 0.7;

    private static readonly HashSet<string> NeverKeyAnswer = new(StringComparer.Ordinal) { "scene", "world-text" };

    private static bool IsKeyAnswerFor(string context)
    {
        if (context != null && NeverKeyAnswer.Contains(context)) return false;
        return Clock - _lastKeyAt <= (context != null && VoiceHeldContexts.Contains(context) ? HeldKeyAnswerWindow : KeyAnswerWindow);
    }

    private static int FrameNow
    {
        get { try { return UnityEngine.Time.frameCount; } catch { return 0; } }
    }

    public static int StopCount { get; private set; }

    public static void DropReturns(string key)
    {
        StopCount++;
        int dropped = 0, kept = 0, heard = 0, held, heldCut = 0;
        List<Utterance> cutGone;
        int frame = FrameNow;
        var kmLines = new List<string>();
        lock (Gate)
        {
            double now = Now;
            bool window = KeyMomentWindow;
            var keep = new List<Utterance>();
            HashSet<string> enough = null;
            foreach (var r in RawLog)
            {
                if (r.End <= now || r.Src == null || !r.Src.KeyMoment) continue;
                var s0 = r.Src;
                bool started = r.Start < now;
                double frac = !started ? 0.0 : r.End > r.Start ? Math.Clamp((now - r.Start) / (r.End - r.Start), 0.0, 1.0) : 1.0;
                if (frac >= KeyMomentHeardEnough)
                {
                    (enough ??= new HashSet<string>(StringComparer.Ordinal)).Add(r.Text);
                    ForTracked(r.Text, t => { t.Cut = false; t.End = now; t.RawEnd = now; });
                    kmLines.Add(FormattableString.Invariant($"[{s0.Context}] kluczowa chwila wybrzmiała w {frac * 100:F0}%: uznana za wysłuchaną, nie wraca: {r.Text}"));
                    continue;
                }
                if (started && s0.Redelivery >= 1)
                {
                    kmLines.Add(FormattableString.Invariant($"[{s0.Context}] kluczowa chwila ucięta drugi raz (po {frac * 100:F0}%), nie wraca: {r.Text}"));
                    continue;
                }
                if (keep.Any(x => x.Text == s0.Text)) continue;
                keep.Add(new Utterance { Text = s0.Text, Interrupt = false, Context = s0.Context, Valid = s0.Valid, QueuedAt = s0.QueuedAt, MaxReturns = s0.MaxReturns,
                    Redelivery = started ? s0.Redelivery + 1 : s0.Redelivery, HoldKey = s0.HoldKey, Frame = frame, ReturnOnly = s0.ReturnOnly, VoiceReleases = s0.VoiceReleases,
                    Important = true, KeyMoment = true, SurvivedStop = true });
                kmLines.Add(started
                    ? FormattableString.Invariant($"[{s0.Context}] kluczowa chwila ucięta po {frac * 100:F0}%: wraca raz, w całości, po {KeyMomentQuiet:F1} s ciszy: {s0.Text}")
                    : $"[{s0.Context}] kluczowa chwila nie zaczęła brzmieć: padnie po ciszy: {s0.Text}");
            }
            var node = Pending.First;
            while (node != null)
            {
                var next = node.Next;
                var p = node.Value;
                if (p.KeyAnswer && p.Frame == frame) kept++;
                else if (window && !p.Background && (p.KeyMoment || (!p.SurvivedStop && (p.Important || p.Context == "dialogue"))))
                {
                    Pending.Remove(node);
                    if (!keep.Any(x => x.Text == p.Text))
                    {
                        p.SurvivedStop = true;
                        keep.Add(p);
                        kmLines.Add($"[{p.Context}] czekało za kluczową chwilą w kolejce moda: zostaje i padnie po niej: {p.Text}");
                    }
                }
                else { Pending.Remove(node); dropped++; }
                node = next;
            }
            foreach (var r in RawLog)
            {
                if (r.End <= now) continue;
                heard++;
                if ((enough == null || !enough.Contains(r.Text)) && TrackedTexts.TryGetValue(r.Text, out var tr)) tr.Cut = true;
                r.End = now;
                if (r.Start > now) { r.Start = now; r.NeverStarted = true; }
            }
            if (keep.Count > 0 || KeyMomentAfterStop.Count > 0)
            {
                foreach (var u in keep) if (!KeyMomentAfterStop.Any(x => x.Text == u.Text)) KeyMomentAfterStop.Add(u);
                var ordered = KeyMomentAfterStop.Where(x => x.KeyMoment).OrderBy(x => x.QueuedAt).Concat(KeyMomentAfterStop.Where(x => !x.KeyMoment).OrderBy(x => x.QueuedAt)).ToList();
                KeyMomentAfterStop.Clear();
                KeyMomentAfterStop.AddRange(ordered);
                _keyMomentReleaseAt = Clock + KeyMomentQuiet;
                _keyMomentStopAt = now;
            }
            Timeline.Clear();
            Deferred.Clear();
            _voiceResend.Clear();
            _busyUntil = _rawBusyUntil = now;
            cutGone = VoiceHeld.Where(x => x.Redelivery > 0).ToList();
            heldCut = VoiceHeld.RemoveAll(x => x.Redelivery > 0);
            held = VoiceHeld.Count;
        }
        foreach (var u in cutGone) ModLog.Line("SAY-STALE", $"[{u.Context}] czekało na koniec nagrania, ucięte wcześniej, po {key} przepada: {u.Text}");
        foreach (var l in kmLines) ModLog.Line("SAY-KM", $"{key}: {l}");
        ModLog.Line("SAY-STOP", $"{key}: NVDA ucisza się sam; mod zapomina brzmiące {heard}, czekające w kolejce {dropped} i ucięte wcześniej przez nagranie {heldCut}; zostają odpowiedzi z tej klatki {kept} i zdania czekające na koniec nagrania {held}");
    }

    private static readonly HashSet<string> VoiceHeldContexts = new(StringComparer.Ordinal)
    {
        "scene", "world-text", "goal", "hint-screen", "day", "puzzle", "phone-event", "phone", "stats",
        "coverage", "loading-text", "start", "tetris", "mode", "dialogue-ready",
        "hint", "walk-result", "dialogue-hint", "tv-legend",
        "rt",
    };

    private static readonly Dictionary<string, double> VoiceMaxAge = new(StringComparer.Ordinal)
    {
        ["scene"] = 20.0,
        ["world-text"] = 20.0,
        ["puzzle"] = 20.0,
        ["phone-event"] = 20.0,
        ["mode"] = 20.0,
        ["walk-result"] = 15.0,
        ["dialogue-hint"] = 15.0,
    };

    private const double DefaultVoiceMaxAge = 20.0;

    private static readonly List<Utterance> VoiceHeld = new();

    private static readonly List<Utterance> _voiceResend = new();

    private static bool _voicePlaying;
    private static bool _voiceAwait;
    private static bool _voiceConversation;
    private static double _voiceConversationAt = double.NegativeInfinity;
    private static double _voiceGraceUntil = double.NegativeInfinity;
    private static double _voiceStartedAt = double.NegativeInfinity;
    private static double _voiceEndedAt = double.NegativeInfinity;

    public const double VoiceGraceSeconds = 0.7;

    private const double ReleaseAfterKey = 1.0;

    private const double MaxReleaseDelay = 6.0;

    private const double ConversationHoldSeconds = 60.0;

    private const double ResendIfStartedWithin = 1.0;

    public static bool VoiceHoldActive { get; private set; }

    public static bool VoiceBusy => _voicePlaying || _voiceAwait;

    public static int VoiceHeldCount { get { lock (Gate) return VoiceHeld.Count; } }

    public static bool VoiceModeOn
    {
        get
        {
            double now = Clock;
            if (now - _voiceModeAt < 0.5) return _voiceMode;
            _voiceModeAt = now;
            try
            {
                _voiceMode = !string.IsNullOrEmpty(Game.VoiceRefs.LanguageVoice) && Story.VoiceWatcher.Setting != Story.VoiceWatcher.LineMode.Read;
            }
            catch { _voiceMode = false; }
            return _voiceMode;
        }
    }

    private static bool _voiceMode;
    private static double _voiceModeAt = double.NegativeInfinity;

    private static void KeyAnswersFirst()
    {
        lock (Gate)
        {
            if (Pending.Count < 2) return;
            static bool First(Utterance p) => p.KeyAnswer || p.Context == "speaker";
            bool nonKeySeen = false, needed = false;
            foreach (var p in Pending)
            {
                if (!First(p)) nonKeySeen = true;
                else if (nonKeySeen) { needed = true; break; }
            }
            if (!needed) return;
            var keys = Pending.Where(First).ToList();
            var rest = Pending.Where(p => !First(p)).ToList();
            Pending.Clear();
            foreach (var p in keys) Pending.AddLast(p);
            foreach (var p in rest) Pending.AddLast(p);
        }
    }

    private static bool KeyAnswerSounding()
    {
        double now = Now;
        foreach (var r in RawLog) if (r.End > now && r.KeyAnswer) return true;
        return false;
    }

    private static bool NonKeySounding()
    {
        double now = Now;
        lock (Gate)
        {
            foreach (var r in RawLog) if (r.End > now && !r.KeyAnswer && r.Context != "speaker" && r.Context != "dialogue") return true;
        }
        return false;
    }

    private static bool ReturnsLeft(int redelivery, int maxReturns, int voiceReleases, out string why, double heard = 1.0)
    {
        why = null;
        if (voiceReleases >= 2 || (voiceReleases > 0 && heard >= 0.5)) { why = "już raz wróciło po nagraniu, nie wraca"; return false; }
        int limit = maxReturns >= 0 ? maxReturns : MaxRedeliveries;
        if (redelivery >= limit) { why = $"przerwane po raz {redelivery + 1}, nie wraca"; return false; }
        return true;
    }

    public static double LastHeldAt { get; private set; } = double.NegativeInfinity;

    private static void AddVoiceHeld(Utterance u, string why)
    {
        LastHeldAt = Clock;
        ModLog.Line("SAY-VHOLD", $"[{u.Context}] czeka do końca nagrania ({why}): {u.Text}");
        lock (Gate)
        {
            if (u.HoldKey != null)
            {
                int i = VoiceHeld.FindIndex(x => x.HoldKey == u.HoldKey);
                if (i >= 0)
                {
                    ModLog.Line("SAY-STALE", $"[{VoiceHeld[i].Context}] nowsza wersja tego samego ({u.HoldKey}) w czasie nagrania, starsza przepada: {VoiceHeld[i].Text}");
                    VoiceHeld.RemoveAt(i);
                }
            }
            if (VoiceHeld.Any(x => x.Text == u.Text))
            {
                ModLog.Line("SAY-STALE", $"[{u.Context}] to samo zdanie już czeka w czasie nagrania, drugie przepada: {u.Text}");
                return;
            }
            VoiceHeld.Add(u);
        }
    }

    private static void HoldDedupAdd(Utterance u)
    {
        if (u.HoldKey != null)
        {
            foreach (var x in VoiceHeld.Where(x => x.HoldKey == u.HoldKey).ToList())
            {
                ModLog.Line("SAY-STALE", $"[{x.Context}] nowsza wersja tego samego ({u.HoldKey}) w czasie nagrania, starsza przepada: {x.Text}");
                VoiceHeld.Remove(x);
            }
        }
        if (VoiceHeld.Any(x => x.Text == u.Text))
        {
            ModLog.Line("SAY-STALE", $"[{u.Context}] to samo zdanie już czeka w czasie nagrania, drugie przepada: {u.Text}");
            return;
        }
        VoiceHeld.Add(u);
    }

    public static void VoiceStarted(string what, bool cut)
    {
        _voicePlaying = true;
        _voiceAwait = false;
        _voiceGraceUntil = double.PositiveInfinity;
        _voiceStartedAt = Clock;
        if (_voiceConversation) _voiceConversationAt = Clock;
        StartHold();
        lock (Gate) _voiceResend.Clear();
        if (!cut) return;

        double now = Now;
        var sounding = new List<RawSpoken>();
        lock (Gate) { foreach (var r in RawLog) if (r.End > now) sounding.Add(r); }
        if (sounding.Count == 0) return;
        lock (Gate)
        {
            foreach (var r in sounding)
            {
                var src = r.Src;
                string fate;
                if (r.KeyAnswer && r.Context != "speaker" && r.Context != "dialogue" && !(src?.VoiceCut ?? false))
                {
                    if (now - r.Start < ResendIfStartedWithin && !_voiceResend.Any(x => x.Text == r.Text))
                    {
                        _voiceResend.Add(new Utterance { Text = r.Text, Context = r.Context, KeyAnswer = true, Interrupt = false, QueuedAt = src?.QueuedAt ?? now, Valid = Speech.NoReturn, MaxReturns = 0, Frame = FrameNow });
                        fate = "odpowiedź na klawisz, wraca zaraz po imieniu mówiącego";
                    }
                    else fate = "odpowiedź na klawisz, wybrzmiała w większości, nie wraca";
                }
                else if (r.Context != null && r.Context != "dialogue" && r.Context != "speaker" && !(src?.VoiceCut ?? false)
                    && (VoiceHeldContexts.Contains(r.Context) || ProtectedContexts.Contains(r.Context)))
                {
                    int red = src?.Redelivery ?? 0;
                    double span = r.End - r.Start;
                    double heard = r.Start >= now ? 0.0 : span <= 0.01 ? 1.0 : Math.Clamp((now - r.Start) / span, 0.0, 1.0);
                    if (ReturnsLeft(red, src?.MaxReturns ?? -1, src?.VoiceReleases ?? 0, out string lost, heard))
                    {
                        HoldDedupAdd(new Utterance { Text = r.Text, Context = r.Context, Valid = src?.Valid, QueuedAt = src?.QueuedAt ?? now, MaxReturns = src?.MaxReturns ?? -1, Redelivery = red + 1, HoldKey = src?.HoldKey, Frame = FrameNow, ReturnOnly = src?.ReturnOnly ?? false, VoiceReleases = src?.VoiceReleases ?? 0 });
                        fate = (src?.VoiceReleases ?? 0) > 0 ? $"czeka do jego końca, drugi powrót po nagraniu (wybrzmiało {heard * 100:F0}%)" : "czeka do jego końca";
                    }
                    else fate = lost;
                }
                else fate = r.Context == "dialogue" ? "przepada z mowy, jest w historii" : "przepada";
                ModLog.Line("SAY-VCUT", $"[{r.Context}] ucięte na początku nagrania ({what}), {fate}: {r.Text}");
                if (TrackedTexts.TryGetValue(r.Text, out var tr)) tr.Cut = true;
                r.End = now;
                if (r.Start > now) { r.Start = now; r.NeverStarted = true; }
            }
            Timeline.Clear();
            _busyUntil = _rawBusyUntil = now;
            var node = Pending.First;
            while (node != null)
            {
                var next = node.Next;
                if (node.Value.KeyAnswer && node.Value.Context != "speaker") { _voiceResend.Add(node.Value); Pending.Remove(node); }
                node = next;
            }
        }
        if (!TestSink) ScreenReader.Silence();
    }

    public static void FlushVoiceResend()
    {
        List<Utterance> list;
        lock (Gate)
        {
            if (_voiceResend.Count == 0) return;
            list = _voiceResend.ToList();
            _voiceResend.Clear();
            foreach (var u in list) Pending.AddLast(u);
        }
        foreach (var u in list) ModLog.Line("SAY-VCUT", $"[{u.Context}] odpowiedź na klawisz wraca po imieniu mówiącego: {u.Text}");
    }

    public static void VoiceAwait(bool on)
    {
        if (_voiceAwait == on) return;
        _voiceAwait = on;
        if (on) { StartHold(); _voiceGraceUntil = double.PositiveInfinity; }
        else if (!_voicePlaying) { _voiceGraceUntil = Clock + VoiceGraceSeconds; _voiceEndedAt = Clock; }
    }

    public static void VoiceConversation(bool on)
    {
        if (_voiceConversation == on) { if (on) _voiceConversationAt = Clock; return; }
        _voiceConversation = on;
        _voiceConversationAt = Clock;
        ModLog.Line("SAY-VHOLD", on ? "rozmowa w telefonie z nagraniami: zdania o tym, co dzieje się samo, czekają do jej końca" : "koniec rozmowy w telefonie z nagraniami");
        if (!on && !_voicePlaying && !_voiceAwait) { _voiceGraceUntil = Clock + VoiceGraceSeconds; _voiceEndedAt = Clock; }
    }

    public static void VoiceEnded()
    {
        _voicePlaying = false;
        lock (Gate) _voiceResend.Clear();
        if (!_voiceAwait) { _voiceGraceUntil = Clock + VoiceGraceSeconds; _voiceEndedAt = Clock; }
    }

    public static void VoiceReset()
    {
        _voicePlaying = false;
        _voiceAwait = false;
        _voiceConversation = false;
        List<Utterance> gone;
        lock (Gate) { gone = VoiceHeld.ToList(); VoiceHeld.Clear(); _voiceResend.Clear(); }
        foreach (var u in gone) ModLog.Line("SAY-STALE", $"[{u.Context}] czekało na koniec nagrania, scena się skończyła, przepada: {u.Text}");
        if (VoiceHoldActive)
        {
            VoiceHoldActive = false;
            ModLog.Line("SAY-VHOLD", $"koniec wstrzymania po nagraniu: wraca 0, przepada {gone.Count} (koniec sceny)");
        }
        _voiceGraceUntil = double.NegativeInfinity;
    }

    private static void StartHold()
    {
        if (!VoiceHoldActive)
        {
            VoiceHoldActive = true;
            ModLog.Line("SAY-VHOLD", "nagranie aktora: zdania o tym, co dzieje się samo, czekają do jego końca");
        }
        lock (Gate)
        {
            var node = Pending.First;
            while (node != null)
            {
                var next = node.Next;
                var u = node.Value;
                if (!u.KeyAnswer && !u.Urgent && u.Context != null && VoiceHeldContexts.Contains(u.Context))
                {
                    Pending.Remove(node);
                    ModLog.Line("SAY-VHOLD", $"[{u.Context}] z kolejki, czeka do końca nagrania: {u.Text}");
                    HoldDedupAdd(u);
                }
                node = next;
            }
        }
    }

    private static void ReleaseVoiceHeldIfDone()
    {
        if (!VoiceHoldActive || _voicePlaying || _voiceAwait) return;
        if (_voiceConversation && Clock - _voiceConversationAt < ConversationHoldSeconds) return;
        if (Clock < _voiceGraceUntil) return;
        if (Clock - _lastKeyAt < ReleaseAfterKey && Clock - _voiceEndedAt < MaxReleaseDelay) return;
        VoiceHoldActive = false;
        double now = Now;
        List<Utterance> list;
        lock (Gate) { list = VoiceHeld.ToList(); VoiceHeld.Clear(); }
        int back = 0, stale = 0;
        foreach (var u in list)
        {
            bool hasValid = u.Valid != null && !(u.ReturnOnly && u.Redelivery == 0);
            double max = u.Context != null && VoiceMaxAge.TryGetValue(u.Context, out double m) ? m : (hasValid ? double.MaxValue : DefaultVoiceMaxAge);
            if (u.MaxAge > 0) max = Math.Min(max, u.MaxAge);
            if (u.Important) max = double.MaxValue;
            bool fresh = now - u.QueuedAt <= max;
            bool valid;
            try { valid = !hasValid || u.Valid(); } catch { valid = false; }
            if (!fresh || !valid)
            {
                stale++;
                ModLog.Line("SAY-STALE", $"[{u.Context}] po nagraniu nieaktualne ({(!fresh ? "za stare" : "już nieprawda")}), przepada: {u.Text}");
                continue;
            }
            back++;
            lock (Gate)
            {
                if (_quietSeq && u.Context != null && QuietSeqContexts.Contains(u.Context))
                {
                    HeldBack.Add(new Utterance { Text = u.Text, Interrupt = false, Context = u.Context, Valid = u.Valid, QueuedAt = u.QueuedAt, MaxReturns = 0, HoldKey = u.HoldKey, ReturnOnly = u.ReturnOnly, MaxAge = QuietSeqMaxAge });
                    ModLog.Line("SAY-HOLD", $"[{u.Context}] po nagraniu czeka do końca łaski (najwyżej 3 s): {u.Text}");
                    continue;
                }
                Pending.AddLast(new Utterance { Text = u.Text, Interrupt = false, Context = u.Context, Valid = u.Valid, QueuedAt = u.QueuedAt, MaxReturns = u.MaxReturns, Redelivery = u.Redelivery, HoldKey = u.HoldKey, Frame = FrameNow, ReturnOnly = u.ReturnOnly, VoiceReleases = u.VoiceReleases + 1, Important = u.Important, KeyMoment = u.KeyMoment });

                if (u.Context != null) { LastQueued[u.Context] = now; LastTexts[u.Context] = u.Text; }
            }
            ModLog.Line("SAY-VRELEASE", $"[{u.Context}] po nagraniu: {u.Text}");
        }
        ModLog.Line("SAY-VHOLD", $"koniec wstrzymania po nagraniu: wraca {back}, przepada {stale}");
    }
}
