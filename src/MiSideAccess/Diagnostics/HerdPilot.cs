using System.Text.RegularExpressions;

namespace MiSideAccess.Diagnostics;

internal static class HerdPilot
{
    private enum St { Off, Survey, WaitSurvey, Pick, WaitPick, Face, WaitFace, Read, WaitRead, Turn, Walk, Done }

    private const string DistPat = @"(?<d>\d+(?:,\d)? metr\w*|mniej niż 10 centymetrów)";
    private static readonly Regex DoorRx = new(@"Drzwiczki z licznikiem: " + DistPat + @", na godzinie (?<h>\d+)", RegexOptions.Compiled);
    private static readonly Regex EntryRx = new(@"^(?<name>.+?), (?<i>\d+) z (?<n>\d+), " + DistPat + @", na godzinie (?<h>\d+)", RegexOptions.Compiled);
    private static readonly Regex CountRx = new(@"(\d+) z (\d+)", RegexOptions.Compiled);

    private static Ear _ear;
    private static St _st = St.Off;
    private static double _keyAt, _stAt, _walkUntil;
    private static string _group;
    private static int _presses;
    private static (float X, float Z)? _door;
    private static (float X, float Z)? _pick;
    private static readonly List<(float X, float Z, int I)> Seen = new();
    private static readonly HashSet<int> SeenIdx = new();
    private static float _tickGap = -1f, _tickPan;
    private static string _tickRel;
    private static double _tickAt = double.NegativeInfinity;
    private static long _cause;
    private static double _causeAt;
    private static int _turnSteps;
    private static readonly Queue<string> TurnPlan = new();
    private static int _cycles;

    public static bool On => _st != St.Off;
    public static bool Finished { get; private set; }
    public static int Cycles => _cycles;

    private static double Clock => Ear.Clock;
    private static void Log(string t) => ModLog.Line("HERD", t);

    public static void Start(int seed)
    {
        Stop("nowy start");
        _ear = new Ear(seed, sense: 40);
        _ear.Start();
        TestInput.Active = true;
        Finished = false;
        _cycles = 0;
        _door = null;
        _pick = null;
        Go(St.Survey);
        Log($"start, ziarno {seed}; słyszy tylko mowę moda i dźwięk namiaru");
    }

    public static void Stop(string why)
    {
        if (_ear == null && _st == St.Off) return;
        Axis(0f);
        _ear?.Stop();
        _ear = null;
        if (_st != St.Off) Log($"stop ({why}), cykli {_cycles}");
        _st = St.Off;
        TestInput.Active = false;
    }

    private static void Go(St s) { _st = s; _stAt = Clock; }

    private static bool KeyReady(double gap = 0.35) => Clock - _keyAt >= gap && Input.Keys.SyntheticPending == 0;

    private static void Press(Action inject) { inject(); _keyAt = Clock; }

    private static float _axis;

    private static void Axis(float v)
    {
        if (Math.Abs(_axis - v) < 0.01f) return;
        _axis = v;
        TestInput.Axis("Vertical", v, _cause, Clock - _causeAt);
    }

    private static void Cause(Ear.Heard h) { _cause = h.Line; _causeAt = h.At; }

    private static (float X, float Z) Polar(float d, int hour)
    {
        double a = (hour % 12) * 30.0 * Math.PI / 180.0;
        return ((float)(d * Math.Sin(a)), (float)(d * Math.Cos(a)));
    }

    public static void Tick()
    {
        if (_st == St.Off || _st == St.Done || _ear == null) return;
        foreach (var h in _ear.Due())
        {
            if (h.Kind == "SND" && h.G == "rt.namiar" && h.E == "tik") { _tickGap = h.Gap; _tickPan = h.Pan; _tickRel = h.Rel; _tickAt = h.Due; continue; }
            if (h.Kind != "SAY-TEST") continue;
            string t = h.Text ?? string.Empty;
            if (t.StartsWith("Słychać szczęk zamka", StringComparison.Ordinal) || Regex.IsMatch(t, @"^Licznik nad drzwiczkami: 3 z 3"))
            {
                Axis(0f);
                Finished = true;
                Log($"koniec: {t}");
                Go(St.Done);
                return;
            }
            if (t.StartsWith("Licznik nad drzwiczkami:", StringComparison.Ordinal) && h.At >= _causeAt - 60)
            {
                Log($"usłyszany licznik: {t}; nowy przegląd");
                Axis(0f);
                _pick = null;
                Go(St.Survey);
                continue;
            }
            Handle(h, t);
            if (_st == St.Done) return;
        }
        Act();
    }

    private static void Handle(Ear.Heard h, string t)
    {
        if (h.At < _keyAt) return;
        switch (_st)
        {
            case St.WaitSurvey:
                if (h.Ctx != "f1") return;
                Cause(h);
                var dm = DoorRx.Match(t);
                _door = dm.Success ? Polar(Ear.Meters(dm.Groups["d"].Value), int.Parse(dm.Groups["h"].Value)) : null;
                Seen.Clear();
                SeenIdx.Clear();
                _group = null;
                _presses = 0;
                Log($"przegląd: {t}");
                if (t.Contains("Ludzików w pokoju nie widać") || t.Contains("Ludzików nie widać")) { Log("ludzików nie widać; obrót w tył i nowy przegląd"); Press(() => Input.Keys.Inject(Input.Keys.TurnBack)); Go(St.Survey); _keyAt = Clock + 1.5; return; }
                Go(St.Pick);
                return;
            case St.WaitPick:
            {
                if (h.Ctx != "walk-nav") return;
                Cause(h);
                bool head = false;
                foreach (var g in new[] { "Rzeczy", "Wyposażenie", "Przejścia i drzwi", "Postacie" })
                    if (t.StartsWith(g + ",", StringComparison.Ordinal) || t.StartsWith(g + ":", StringComparison.Ordinal)) { _group = g; head = true; break; }
                if (!head) _group = t.StartsWith("Ludzik", StringComparison.Ordinal) ? "Postacie" : "inna";
                if (_group != "Postacie") { Go(St.Pick); return; }
                int dot = t.StartsWith("Postacie", StringComparison.Ordinal) ? t.IndexOf(". ", StringComparison.Ordinal) : -1;
                var m = EntryRx.Match(dot >= 0 ? t.Substring(dot + 2) : t);
                if (!m.Success) { Go(St.Pick); return; }
                string name = m.Groups["name"].Value;
                int i = int.Parse(m.Groups["i"].Value), n = int.Parse(m.Groups["n"].Value);
                var p = Polar(Ear.Meters(m.Groups["d"].Value), int.Parse(m.Groups["h"].Value));
                if (_pick.HasValue)
                {
                    if (name == "Ludzik" && Dist(p, _pick.Value) <= 0.9f) { Log($"zaznaczony: {t}"); Go(St.Face); return; }
                    Go(St.Pick);
                    return;
                }
                bool wrapped = !SeenIdx.Add(i);
                if (name == "Ludzik" && !wrapped) Seen.Add((p.X, p.Z, i));
                if (Seen.Count > 0 && (wrapped || SeenIdx.Count >= n || _presses > n + 2))
                {
                    if (!_door.HasValue) { Go(St.Survey); return; }
                    var best = Seen.OrderBy(s => Dist((s.X, s.Z), _door.Value)).First();
                    _pick = (best.X, best.Z);
                    Log($"wybór postaci najbliżej drzwiczek: {Dist(_pick.Value, (0, 0)):F1} m od pilota, {Dist(_pick.Value, _door.Value):F1} m od drzwiczek (z {Seen.Count} usłyszanych)");
                    _presses = 0;
                    if (name == "Ludzik" && Dist(p, _pick.Value) <= 0.9f) { Go(St.Face); return; }
                }
                Go(St.Pick);
                return;
            }
            case St.WaitFace:
                if (h.Ctx != "walk-nav") return;
                Cause(h);
                if (t.StartsWith("Zwrócony do: Ludzik.", StringComparison.Ordinal) || t.StartsWith("Zwrócony do: Ludzik,", StringComparison.Ordinal)) { Go(St.Read); return; }
                Log($"zwrot nie do ludzika ({t}); nowy przegląd");
                _pick = null;
                Go(St.Survey);
                return;
            case St.WaitRead:
            {
                if (h.Ctx != "walk-nav") return;
                Cause(h);
                if (!t.StartsWith("Ludzik.", StringComparison.Ordinal)) { Log($"opis nie ludzika ({t}); nowy przegląd"); _pick = null; Go(St.Survey); return; }
                var dm2 = DoorRx.Match(t);
                if (!dm2.Success) { Go(St.Survey); return; }
                var door = Polar(Ear.Meters(dm2.Groups["d"].Value), int.Parse(dm2.Groups["h"].Value));
                Plan(door);
                return;
            }
        }
    }

    private static float Dist((float X, float Z) a, (float X, float Z) b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    private static float TrackDistance() => _tickGap < 0f ? 1.5f : Math.Clamp((_tickGap - 0.15f) / 0.06f, 0.2f, 7.5f);

    private static void Plan((float X, float Z) door)
    {
        _cycles++;
        float dL = TrackDistance();
        var L = (X: 0f, Z: dL);
        float ux = door.X - L.X, uz = door.Z - L.Z;
        float un = (float)Math.Sqrt(ux * ux + uz * uz);
        if (un < 0.3f) { Log($"cykl {_cycles}: postać tuż przy drzwiczkach; krótkie pchnięcie"); Walk(0.5); return; }
        ux /= un; uz /= un;
        float align = uz;
        if (align > 0.82f)
        {
            double t = dL > 1.6f ? (dL - 1.0f) / 1.2 + 0.3 : 0.7;
            Log($"cykl {_cycles}: za postacią (zgodność {align:F2}), postać {dL:F1} m, drzwiczki {Dist(door, (0, 0)):F1} m; pcham {t:F1} s");
            Walk(t);
            return;
        }
        var B = (X: L.X - ux * 1.2f, Z: L.Z - uz * 1.2f);
        var T = B;
        float segD = SegDist(L, (0, 0), B);
        if (segD < 1.0f)
        {
            float nx = -uz, nz = ux;
            if (nx * -L.X + nz * -L.Z < 0) { nx = -nx; nz = -nz; }
            T = (L.X + nx * 1.3f, L.Z + nz * 1.3f);
        }
        double ang = Math.Atan2(T.X, T.Z) * 180.0 / Math.PI;
        int k = (int)Math.Round(ang / 30.0);
        TurnPlan.Clear();
        if (Math.Abs(k) == 6) TurnPlan.Enqueue("tył");
        else
        {
            while (Math.Abs(k) >= 3) { TurnPlan.Enqueue(k > 0 ? "prawo90" : "lewo90"); k -= Math.Sign(k) * 3; }
            while (k != 0) { TurnPlan.Enqueue(k > 0 ? "prawo" : "lewo"); k -= Math.Sign(k); }
        }
        float dist = Dist(T, (0, 0));
        _walkFor = dist / 1.2;
        Log($"cykl {_cycles}: obejście (zgodność {align:F2}); postać {dL:F1} m, cel {T.X:F1};{T.Z:F1} ({ang:F0}°, {dist:F1} m){(segD < 1f ? ", bokiem" : string.Empty)}");
        Go(St.Turn);
    }

    private static double _walkFor;

    private static float SegDist((float X, float Z) p, (float X, float Z) a, (float X, float Z) b)
    {
        float vx = b.X - a.X, vz = b.Z - a.Z;
        float l2 = vx * vx + vz * vz;
        float t = l2 < 1e-6f ? 0f : Math.Clamp(((p.X - a.X) * vx + (p.Z - a.Z) * vz) / l2, 0f, 1f);
        return Dist(p, (a.X + vx * t, a.Z + vz * t));
    }

    private static void Walk(double seconds)
    {
        _walkUntil = Clock + seconds;
        Axis(1f);
        Go(St.Walk);
    }

    private static void Act()
    {
        double now = Clock;
        switch (_st)
        {
            case St.Survey:
                if (!KeyReady(0.6)) return;
                Axis(0f);
                Press(() => Input.Keys.Inject(Input.Keys.Info1));
                Go(St.WaitSurvey);
                return;
            case St.WaitSurvey:
            case St.WaitPick:
            case St.WaitFace:
            case St.WaitRead:
                if (now - _stAt > 12.0) { Log($"brak odpowiedzi w stanie {_st}; nowy przegląd"); _pick = null; Go(St.Survey); }
                return;
            case St.Pick:
                if (!KeyReady(0.4)) return;
                if (++_presses > 30) { Log("zaznaczenie nie wyszło; nowy przegląd"); _pick = null; Go(St.Survey); return; }
                if (_group != null && _group != "Postacie") Press(() => Input.Keys.Inject(Input.Keys.ItemNext, null, Input.Keys.ShiftKey));
                else Press(() => Input.Keys.Inject(Input.Keys.ItemNext));
                Go(St.WaitPick);
                return;
            case St.Face:
                if (!KeyReady(0.4)) return;
                Press(() => Input.Keys.Inject(Input.Keys.ItemDescribe, null, Input.Keys.ShiftKey));
                Go(St.WaitFace);
                return;
            case St.Read:
                if (!KeyReady(0.4)) return;
                Press(() => Input.Keys.Inject(Input.Keys.ItemDescribe));
                Go(St.WaitRead);
                return;
            case St.Turn:
                if (!KeyReady(0.35)) return;
                if (TurnPlan.Count == 0) { Walk(_walkFor); return; }
                string step = TurnPlan.Dequeue();
                switch (step)
                {
                    case "tył": Press(() => Input.Keys.Inject(Input.Keys.TurnBack)); break;
                    case "prawo90": Press(() => Input.Keys.Inject(Input.Keys.TurnRight, null, Input.Keys.ShiftKey)); break;
                    case "lewo90": Press(() => Input.Keys.Inject(Input.Keys.TurnLeft, null, Input.Keys.ShiftKey)); break;
                    case "prawo": Press(() => Input.Keys.Inject(Input.Keys.TurnRight)); break;
                    default: Press(() => Input.Keys.Inject(Input.Keys.TurnLeft)); break;
                }
                return;
            case St.Walk:
                if (now < _walkUntil && !(now - _tickAt < 0.6 && _tickRel == "nizej" && TrackDistance() < 1.5f)) return;
                Axis(0f);
                Go(St.Face);
                _keyAt = now + 0.2;
                return;
        }
    }
}
