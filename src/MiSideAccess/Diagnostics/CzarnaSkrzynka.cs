using System.Globalization;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MiSideAccess.Config;
using MiSideAccess.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MiSideAccess.Diagnostics;

public static class CzarnaSkrzynka
{
    private enum Stan { Niesprawdzona, Wylaczona, Dziala, Zamknieta }

    private static Stan _stan;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static bool Active => _stan == Stan.Dziala;

    private const long MaxBytes = 50L * 1024 * 1024;
    private const long OpenDelayMs = 30_000;
    private const long FlushEveryMs = 1_000;
    private const long RefreshMs = 1_000;
    private const long PerfEveryMs = 10_000;

    private const long SndRefreshMs = 250;

    private const long ClipEveryMs = 250;

    private const long AnimOffMs = 0, ObjOffMs = 100, AnimlOffMs = 200, FaceOffMs = 400, SndOffMs = 625, CamOffMs = 800;

    private static readonly long SlowTicks = System.Diagnostics.Stopwatch.Frequency * 4 / 1000;

    private static StreamWriter _w;
    private static readonly StringBuilder Pending = new();
    private static string _path;
    private static long _bytes, _lines, _lastFlushMs;
    private static bool _capped;
    private static readonly System.Diagnostics.Stopwatch Clock = new();

    private static long _ms;
    private static int _frame;
    private static float _time;

    private static readonly StringBuilder Sb = new();

    private static string F2(float v) => v.ToString("F2", Inv);
    private static string F1(float v) => v.ToString("F1", Inv);
    private static string F0(float v) => v.ToString("F0", Inv);

    private static string Q(string s)
    {
        if (s == null) return "\"?\"";
        return "\"" + s.Replace('"', '\'').Replace('\r', ' ').Replace('\n', ' ') + "\"";
    }

    private static void W(string kind, string text)
    {
        if (_stan != Stan.Dziala || _capped) return;
        string line = $"{DateTime.Now:HH:mm:ss.fff} f{_frame} t={F2(_time)} {kind} {text}";
        int n = Encoding.UTF8.GetByteCount(line) + 2;
        if (_bytes + n > MaxBytes)
        {
            _capped = true;
            Put($"{DateTime.Now:HH:mm:ss.fff} f{_frame} t={F2(_time)} LIMIT plik osiągnął 50 MB; skrzynka przestaje nagrywać do końca sesji");
            FlushNow();
            return;
        }
        _bytes += n;
        _lines++;
        Put(line);
    }

    private static void Put(string line)
    {
        if (_w == null) { Pending.AppendLine(line); return; }
        try { _w.WriteLine(line); }
        catch (Exception ex) { Stop("zapis wiersza: " + ex.GetType().Name + ": " + ModLog.FirstLine(ex.Message)); }
    }

    private static void FlushNow()
    {
        if (_w == null) return;
        try { _w.Flush(); }
        catch (Exception ex) { Stop("zapis na dysk: " + ex.GetType().Name + ": " + ModLog.FirstLine(ex.Message)); }
        _lastFlushMs = _ms;
    }

    private static void OpenFile()
    {
        try
        {
            _w = new StreamWriter(_path, false, new UTF8Encoding(false), 1 << 16);
            _w.Write(Pending.ToString());
            Pending.Clear();
            _w.Flush();
            _lastFlushMs = _ms;
        }
        catch (Exception ex)
        {
            _w = null;
            Stop("otwarcie pliku " + _path + ": " + ex.GetType().Name + ": " + ModLog.FirstLine(ex.Message));
        }
    }

    private static void Stop(string why)
    {
        _stan = Stan.Zamknieta;
        try { _w?.Dispose(); } catch { }
        _w = null;
        Pending.Clear();
        try { ModLog.Warn("Czarna skrzynka przestała nagrywać: " + why); } catch { }
    }

    private static void ReadFrameClock()
    {
        _ms = Clock.ElapsedMilliseconds;
        try { _frame = Time.frameCount; } catch { _frame = -1; }
        try { _time = Time.time; } catch { _time = -1f; }
    }

    private sealed class Part
    {
        public readonly string Name;
        public readonly int MaxEvery;
        public readonly int MaxPeriodMs;
        public int Every;
        public int PeriodMs;
        public int Failures;
        public bool Off;
        public long Ticks, Max;

        public int Skipped, ObjLines;

        public Part(string name, int every, int maxEvery, int periodMs = 0, int maxPeriodMs = 0)
        {
            Name = name; Every = every; MaxEvery = maxEvery; PeriodMs = periodMs; MaxPeriodMs = maxPeriodMs;
        }

        public bool CanThrottle => !Off && (MaxPeriodMs > 0 ? PeriodMs < MaxPeriodMs : Every < MaxEvery);

        public void Throttle()
        {
            if (MaxPeriodMs > 0) PeriodMs = Math.Min(MaxPeriodMs, PeriodMs * 2);
            else Every = Math.Min(MaxEvery, Every * 2);
        }

        public string Rate => MaxPeriodMs > 0 ? (PeriodMs / 1000f).ToString("F1", CultureInfo.InvariantCulture) + "s" : Every + "kl";
    }

    private static readonly Part PScena = new("scena", 1, 1);
    private static readonly Part PAnim = new("anim", 1, 4);
    private static readonly Part PRuch = new("ruch", 1, 6);
    private static readonly Part PAniml = new("animl", 3, 12);
    private static readonly Part PTwarz = new("twarz", 1, 4);
    private static readonly Part PKamera = new("kamera", 1, 4);
    private static readonly Part PObj = new("obj", 1, 1, 500, 4000);
    private static readonly Part PDzwiek = new("dzwiek", 1, 6);
    private static readonly Part[] Parts = { PScena, PAnim, PRuch, PAniml, PTwarz, PKamera, PObj, PDzwiek };

    private static readonly Action AScena = ScenaTick, AAnim = AnimTick, ARuch = RuchTick, AAniml = AnimlTick,
        ATwarz = TwarzTick, AKamera = KameraTick, AObj = ObjTick, ADzwiek = DzwiekTick;

    private static void Run(Part p, Action body)
    {
        if (p.Off || _stan != Stan.Dziala || _capped) return;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        try { body(); }
        catch (Exception ex) { Fail(p, ex); }
        long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        p.Ticks += dt;
        if (dt > p.Max) p.Max = dt;
    }

    private static void Fail(Part p, Exception ex)
    {
        p.Failures++;
        W("BLAD", $"{p.Name} ({p.Failures}/3): {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}{StackAt(ex)}");
        if (p.Failures >= 3)
        {
            p.Off = true;
            W("WYLACZONA", $"{p.Name}: trzy błędy, ta część nie nagrywa do końca sesji");
        }
    }

    private static string StackAt(Exception ex)
    {
        try
        {
            string st = ex.StackTrace;
            if (string.IsNullOrEmpty(st)) return string.Empty;
            string at = " @ " + ModLog.FirstLine(st).Trim();
            return at.Length > 200 ? at[..200] : at;
        }
        catch { return string.Empty; }
    }

    private static void ObjCatch(Part p, Entry e, Exception ex, ref int fails, ref bool skip)
    {
        if (!WorldRefs.Alive(e.Obj)) { e.Dead = true; return; }
        fails++;
        string path = EntryPath(e);
        if (fails >= 2)
        {
            skip = true;
            p.Skipped++;
            W("POMIJA", $"{p.Name}: {Q(path)}: drugi błąd ({ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}); ten obiekt nie jest już w tej części nagrywany");
            return;
        }
        if (p.ObjLines < 20)
        {
            p.ObjLines++;
            W("BLAD", $"{p.Name} obiekt {Q(path)} (1/2): {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}{StackAt(ex)}");
        }
        else if (p.ObjLines == 20)
        {
            p.ObjLines++;
            W("BLAD", $"{p.Name}: 20 wierszy o pierwszych błędach obiektów; dalsze pierwsze błędy bez wierszy (drugi i tak daje POMIJA)");
        }
    }

    private static string EntryPath(Entry e) => e.Path ??= PathOf(SafeTransform(e.Obj));

    private static void Zastepczo(string part, string what, Exception ex, string then) =>
        W("ZASTEPCZO", $"{part}: {what} nie działa ({ex.GetType().Name}: {ModLog.FirstLine(ex.Message)}); {then}");

    public static void Tick()
    {
        try
        {
            if (_stan == Stan.Dziala) { Klatka(); return; }
            if (_stan != Stan.Niesprawdzona) return;
            bool on = false;
            try { on = (Settings.DevBlackBox?.Value ?? false) && Settings.TestGuardPresent; } catch { }
            if (!on) { _stan = Stan.Wylaczona; return; }
            Begin();
        }
        catch (Exception ex)
        {
            try { Stop("wyjątek poza częściami: " + ex.GetType().Name + ": " + ModLog.FirstLine(ex.Message)); } catch { }
        }
    }

    public static void Close(string why = null)
    {
        if (_stan == Stan.Niesprawdzona) { _stan = Stan.Zamknieta; return; }
        if (_stan != Stan.Dziala) return;
        try
        {
            ReadFrameClock();
            if (_w == null) OpenFile();
            if (_stan == Stan.Dziala && _w != null)
            {
                Put($"{DateTime.Now:HH:mm:ss.fff} f{_frame} t={F2(_time)} KONIEC {why ?? "zamknięcie gry"}; wierszy {_lines}, około {_bytes / 1024} KB{(_capped ? ", po limicie 50 MB" : string.Empty)}");
                _w?.Flush();
            }
        }
        catch { }
        finally
        {
            try { _w?.Dispose(); } catch { }
            _w = null;
            Pending.Clear();
            _stan = Stan.Zamknieta;
        }
    }

    private static void Begin()
    {
        _stan = Stan.Dziala;
        Clock.Start();
        ReadFrameClock();
        string main = ModLog.FilePath;
        string dir, stem;
        if (!string.IsNullOrEmpty(main))
        {
            dir = Path.GetDirectoryName(main);
            stem = Path.GetFileNameWithoutExtension(main);
        }
        else
        {
            dir = ModLog.LogDir;
            stem = $"MiSideAccess-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}";
        }
        _path = Path.Combine(dir, stem + "-czarna-skrzynka.log");
        Dirty();

        string scene = "?";
        int idx = -1;
        try { var s = SceneManager.GetActiveScene(); scene = s.name; idx = s.buildIndex; } catch { }
        int sw = -1, sh = -1;
        try { sw = Screen.width; sh = Screen.height; } catch { }
        float rt = -1f;
        try { rt = Time.realtimeSinceStartup; } catch { }
        W("START", $"data={DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", Inv)} rt={F2(rt)} ekran={sw}x{sh} scena={Q(scene)} nr={idx} mod={Core.Version} wydanie={(Edition.IsFull ? "pelna" : "demo")} log={Q(Path.GetFileName(main ?? string.Empty))}");
        ModLog.Line("CZARNA-SKRZYNKA", $"nagrywa (DevBlackBox i plik strażnika); plik {_path} powstaje {OpenDelayMs / 1000} s po starcie nagrania");
    }

    private static void Klatka()
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        ReadFrameClock();
        if (!_capped)
        {
            Run(PScena, AScena);
            Run(PAnim, AAnim);
            Run(PRuch, ARuch);
            Run(PAniml, AAniml);
            Run(PTwarz, ATwarz);
            Run(PKamera, AKamera);
            Run(PObj, AObj);
            Run(PDzwiek, ADzwiek);
        }
        if (_stan != Stan.Dziala) return;
        if (_w == null && (_ms >= OpenDelayMs || Pending.Length > 8_000_000)) OpenFile();
        else if (_w != null && _ms - _lastFlushMs >= FlushEveryMs) FlushNow();
        long dt = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        _winTicks += dt;
        _winFrames++;
        if (dt > _winMax) _winMax = dt;
        if (dt > SlowTicks) _winSlow++;
        if (!_capped) PerfMaybe();
    }

    private static long _winTicks, _winMax, _winStartMs;
    private static int _winFrames, _winSlow;

    private static void PerfMaybe()
    {
        if (_ms - _winStartMs < PerfEveryMs || _winFrames == 0) return;
        double f = System.Diagnostics.Stopwatch.Frequency / 1000.0;
        double avg = _winTicks / f / _winFrames;
        double max = _winMax / f;
        double secs = Math.Max(0.001, (_ms - _winStartMs) / 1000.0);
        var sb = new StringBuilder();
        sb.Append("sr=").Append(avg.ToString("F2", Inv)).Append("ms maks=").Append(max.ToString("F2", Inv))
          .Append("ms klatek=").Append(_winFrames).Append(" kl/s=").Append((_winFrames / secs).ToString("F0", Inv))
          .Append(" ponad4ms=").Append(_winSlow).Append(" czesci=");
        Part worst = null;
        double worstAvg = -1;
        for (int i = 0; i < Parts.Length; i++)
        {
            var p = Parts[i];
            double pa = p.Ticks / f / _winFrames;
            if (i > 0) sb.Append(',');
            sb.Append(p.Name).Append(':').Append(pa.ToString("F2", Inv)).Append('/').Append((p.Max / f).ToString("F2", Inv));
            if (p.CanThrottle && pa > worstAvg) { worstAvg = pa; worst = p; }
        }
        sb.Append(" liczby=animatory:").Append(_animList.Count).Append(",animacje:").Append(_animlList.Count)
          .Append(",twarze:").Append(_faceCount).Append(",zrodla:").Append(_sndList.Count).Append(",renderery:").Append(_objCur.Count);
        string changed = null;
        if (avg > 2.0 && worst != null)
        {
            worst.Throttle();
            changed = $"{worst.Name}:{worst.Rate} (średnio {avg.ToString("F2", Inv)} ms > 2 ms, najdroższa część {worstAvg.ToString("F2", Inv)} ms)";
        }
        sb.Append(" tempo=");
        for (int i = 0; i < Parts.Length; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append(Parts[i].Name).Append(':').Append(Parts[i].Off ? "wyl" : Parts[i].Rate);
        }
        if (changed != null) sb.Append(" obnizono=").Append(changed);
        bool anySkipped = false;
        foreach (var p in Parts)
        {
            if (p.Skipped == 0) continue;
            sb.Append(anySkipped ? "," : " pominiete=").Append(p.Name).Append(':').Append(p.Skipped);
            anySkipped = true;
        }
        W("PERF", sb.ToString());
        foreach (var p in Parts) { p.Ticks = 0; p.Max = 0; }
        _winTicks = 0; _winMax = 0; _winFrames = 0; _winSlow = 0; _winStartMs = _ms;
    }

    private abstract class Entry
    {
        public IntPtr Ptr;
        public int Gen;
        public bool Dead;
        public string Path;

        public Component Obj;

        public int Fails;
        public bool Skip;
    }

    private static int _gen;
    private static readonly List<IntPtr> Gone = new();

    private static void Sync<TObj, TEntry>(Il2CppArrayBase<TObj> arr, Dictionary<IntPtr, TEntry> map, List<TEntry> list, Func<TObj, TEntry> make)
        where TObj : UnityEngine.Object where TEntry : Entry
    {
        int gen = ++_gen;
        if (arr != null)
        {
            int n = arr.Length;
            for (int i = 0; i < n; i++)
            {
                var o = arr[i];
                if (o is null) continue;
                IntPtr p = o.Pointer;
                if (!map.TryGetValue(p, out var e) || e.Dead)
                {
                    e = make(o);
                    if (e is null) continue;
                    e.Ptr = p;
                    map[p] = e;
                }
                e.Gen = gen;
            }
        }
        list.Clear();
        Gone.Clear();
        foreach (var kv in map)
        {
            if (kv.Value.Gen == gen && !kv.Value.Dead) list.Add(kv.Value);
            else Gone.Add(kv.Key);
        }
        foreach (var k in Gone) map.Remove(k);
    }

    private static readonly List<string> PathParts = new();

    private static string PathOf(Transform t)
    {
        if (t is null) return "?";
        PathParts.Clear();
        try
        {
            while (t is not null && PathParts.Count < 32)
            {
                PathParts.Add(t.name);
                t = t.parent;
            }
        }
        catch { PathParts.Add("?"); }
        PathParts.Reverse();
        return string.Join("/", PathParts);
    }

    private static string SafeName(UnityEngine.Object o)
    {
        try { return o is null ? "?" : o.name; }
        catch { return "?"; }
    }

    private static void Dirty()
    {
        _animRefreshAt = _ms + AnimOffMs; _objNextAt = _ms + ObjOffMs; _animlRefreshAt = _ms + AnimlOffMs;
        _faceRefreshAt = _ms + FaceOffMs; _sndRefreshAt = _ms + SndOffMs; _camPickAt = _ms + CamOffMs;
    }

    private static bool Due(ref long at, long period)
    {
        if (_ms < at) return false;
        at += ((_ms - at) / period + 1) * period;
        return true;
    }

    private sealed class SceneRec { public string Name; public int Index; public bool Loaded; public int Gen; }

    private static readonly Dictionary<int, SceneRec> Scenes = new();
    private static readonly List<int> GoneScenes = new();
    private static int _scnCount = -1, _scnActive = int.MinValue;

    private static void ScenaTick()
    {
        int n = SceneManager.sceneCount;
        var act = SceneManager.GetActiveScene();
        int ah = act.handle;
        if (n == _scnCount && ah == _scnActive && _frame % 5 != 0) return;
        int gen = ++_gen;
        for (int i = 0; i < n; i++)
        {
            var s = SceneManager.GetSceneAt(i);
            int h = s.handle;
            bool loaded = s.isLoaded;
            if (!Scenes.TryGetValue(h, out var r))
            {
                r = new SceneRec { Name = s.name, Index = s.buildIndex, Loaded = loaded };
                Scenes[h] = r;
                W("SCENE", $"{(loaded ? "wczytana" : "wczytywanie")} {Q(r.Name)} nr={r.Index} uchwyt={h}");
                Dirty();
            }
            else if (loaded && !r.Loaded)
            {
                r.Loaded = true;
                W("SCENE", $"wczytana {Q(r.Name)} nr={r.Index} uchwyt={h}");
                Dirty();
            }
            r.Gen = gen;
        }
        GoneScenes.Clear();
        foreach (var kv in Scenes) if (kv.Value.Gen != gen) GoneScenes.Add(kv.Key);
        foreach (int h in GoneScenes)
        {
            var r = Scenes[h];
            Scenes.Remove(h);
            W("SCENE", $"rozladowana {Q(r.Name)} nr={r.Index} uchwyt={h}");
            Dirty();
        }
        if (ah != _scnActive)
        {
            _scnActive = ah;
            W("SCENE", $"aktywna {Q(act.name)} nr={act.buildIndex} uchwyt={ah}");
            Dirty();
        }
        _scnCount = n;
    }

    private sealed class LayerState
    {
        public bool Logged, Trans;
        public int Hash, Next, Sig, NextSig;
        public float Nt;

        public long ClipMs;
        public int Jitter;
    }

    private static int _layerSeq;

    private sealed class AnimEntry : Entry
    {
        public Animator A;
        public Transform T;
        public RuntimeAnimatorController Ctrl;
        public IntPtr CtrlPtr;
        public bool Ui, Active;

        public bool Known;

        public int Layers, RawLayers;
        public LayerState[] L;
        public bool HasPos;
        public float Px, Py, Pz, Yaw;

        public int MoveFails;
        public bool MoveSkip;
    }

    private static readonly Dictionary<IntPtr, AnimEntry> Anims = new();
    private static readonly List<AnimEntry> _animList = new();
    private static long _animRefreshAt;

    private static readonly Dictionary<IntPtr, RuntimeAnimatorController> Ctrls = new();

    private static readonly Dictionary<int, (string Name, float Len)> ClipCache = new();

    private static readonly Dictionary<int, string> HashNames = new();

    private static bool _clipInfoBroken, _nextClipInfoBroken, _clipLookupBroken, _ctrlClipsBroken, _transBroken, _initBroken, _layerNamesBroken;

    private static AnimEntry MakeAnim(Animator a) => new() { A = a, Obj = a };

    private static void AnimBase(AnimEntry e)
    {
        if (e.T is not null) return;
        var t = e.A.transform;
        e.Path = PathOf(t);
        try { e.Ui = t.TryCast<RectTransform>() is not null; } catch { }
        e.T = t;
    }

    private static void CheckController(AnimEntry e, bool first)
    {
        RuntimeAnimatorController c = e.A.runtimeAnimatorController;
        IntPtr cp = c is null ? IntPtr.Zero : c.Pointer;
        if (!first && cp == e.CtrlPtr) return;
        e.CtrlPtr = cp;
        e.Ctrl = c;
        e.Layers = 0;
        e.RawLayers = 0;
        e.L = null;
        e.Active = false;
        string cname = c is null ? null : SafeName(c);
        if (c is not null) RegisterController(c, cname);
        W(first ? "ANIM-NOWY" : "ANIM-KONTROLER", $"{Q(e.Path)} kontroler={(c is null ? "brak" : Q(cname))}{(e.Ui ? " ui" : string.Empty)}");
        e.Known = true;
    }

    private static bool SameController(AnimEntry e)
    {
        IntPtr before = e.CtrlPtr;
        CheckController(e, false);
        return e.CtrlPtr == before;
    }

    private static void RegisterController(RuntimeAnimatorController c, string cname)
    {
        IntPtr p = c.Pointer;
        if (Ctrls.ContainsKey(p)) return;
        Ctrls[p] = c;
        if (_ctrlClipsBroken) { W("KONTROLER", $"{Q(cname)} klipy=?"); return; }
        Il2CppReferenceArray<AnimationClip> clips;
        try { clips = c.animationClips; }
        catch (Exception ex)
        {
            _ctrlClipsBroken = true;
            Zastepczo("anim", "RuntimeAnimatorController.animationClips", ex, "bez listy klipów kontrolera");
            W("KONTROLER", $"{Q(cname)} klipy=?");
            return;
        }
        var sb = new StringBuilder();
        var seen = new HashSet<int>();
        string broken = string.Empty;
        try
        {
            int n = clips?.Length ?? 0;
            for (int i = 0; i < n; i++)
            {
                var clip = clips[i];
                if (clip is null) continue;
                int id = clip.GetInstanceID();
                if (!seen.Add(id)) continue;
                string nm = clip.name;
                float len = clip.length;
                ClipCache[id] = (nm, len);
                try { HashNames.TryAdd(Animator.StringToHash(nm), nm); } catch { }
                if (seen.Count > 1) sb.Append(',');
                sb.Append(Q(nm)).Append('(').Append(F2(len)).Append(')');
            }
        }
        catch (Exception ex) { broken = $" (lista przerwana: {ex.GetType().Name}: {ModLog.FirstLine(ex.Message)})"; }
        W("KONTROLER", $"{Q(cname)} klipow={seen.Count}: {sb}{broken}");
    }

    private static void SyncAnims() => Sync(UnityEngine.Object.FindObjectsOfType<Animator>(), Anims, _animList, MakeAnim);

    private static void RefreshAnims()
    {
        SyncAnims();
        for (int i = 0; i < _animList.Count; i++)
        {
            var e = _animList[i];
            if (e.Dead || e.Skip) continue;
            try
            {
                AnimBase(e);
                CheckController(e, !e.Known);
            }
            catch (Exception ex) { ObjCatch(PAnim, e, ex, ref e.Fails, ref e.Skip); }
        }
    }

    private static void AnimTick()
    {
        if (Due(ref _animRefreshAt, RefreshMs)) RefreshAnims();
        int k = PAnim.Every;
        for (int i = 0; i < _animList.Count; i++)
        {
            if (k > 1 && (i + _frame) % k != 0) continue;
            var e = _animList[i];
            if (e.Dead || e.Skip || !e.Known || e.CtrlPtr == IntPtr.Zero) continue;
            try { ReadAnimator(e); }
            catch (Exception ex) { ObjCatch(PAnim, e, ex, ref e.Fails, ref e.Skip); }
        }
    }

    private static void ReadAnimator(AnimEntry e)
    {
        if (!e.A.isActiveAndEnabled)
        {
            if (e.Active) { e.Active = false; if (e.L != null) foreach (var ls in e.L) ls.Logged = false; }
            return;
        }
        if (!e.Active)
        {
            if (!_initBroken)
            {
                try { if (!e.A.isInitialized) return; }
                catch (Exception ex)
                {
                    if (!WorldRefs.Alive(e.A)) throw;
                    _initBroken = true;
                    Zastepczo("anim", "Animator.isInitialized", ex, "dalej bez tego sprawdzenia");
                }
            }
            e.Active = true;
        }
        int n = e.A.layerCount;
        if (e.Layers > 0 && n != e.RawLayers)
        {
            if (!SameController(e)) return;
            e.Layers = 0; e.RawLayers = 0; e.L = null;
        }
        if (n <= 0) return;
        if (e.Layers <= 0)
        {
            e.RawLayers = n;
            e.Layers = Math.Min(n, 16);
            e.L = new LayerState[e.Layers];
            for (int l = 0; l < e.Layers; l++) e.L[l] = new LayerState { Jitter = _layerSeq++ % 10 * 10 };
            LogLayers(e, n);
        }
        for (int l = 0; l < e.Layers; l++)
            if (!ReadLayer(e, l)) return;
    }

    private static void LogLayers(AnimEntry e, int n)
    {
        if (n <= 1) return;
        var sb = new StringBuilder();
        sb.Append(Q(e.Path)).Append(" warstw=").Append(n);
        if (!_layerNamesBroken)
        {
            try
            {
                for (int l = 0; l < e.Layers; l++) sb.Append(' ').Append(l).Append('=').Append(Q(e.A.GetLayerName(l)));
            }
            catch (Exception ex)
            {
                if (!WorldRefs.Alive(e.A)) throw;
                _layerNamesBroken = true;
                Zastepczo("anim", "Animator.GetLayerName", ex, "warstwy tylko z numerem");
            }
        }
        W("ANIM-WARSTWY", sb.ToString());
    }

    private static int Sig(Il2CppStructArray<AnimatorClipInfo> a)
    {
        if (a is null) return 0;
        int n = a.Length;
        int h = 17;
        for (int i = 0; i < n; i++) h = unchecked(h * 31 + a[i].m_ClipInstanceID);
        return unchecked(h * 31 + n);
    }

    private static bool ReadLayer(AnimEntry e, int l)
    {
        var a = e.A;
        var ls = e.L[l];
        var s = a.GetCurrentAnimatorStateInfo(l);
        int hash = s.shortNameHash;
        float nt = s.normalizedTime;

        if (ls.Logged && hash != ls.Hash && !SameController(e)) return false;

        bool trans = false;
        if (!_transBroken)
        {
            try { trans = a.IsInTransition(l); }
            catch (Exception ex)
            {
                if (!WorldRefs.Alive(a)) throw;
                _transBroken = true;
                Zastepczo("anim", "Animator.IsInTransition", ex, "przejście rozpoznawane po stanie następnym (GetNextAnimatorStateInfo)");
            }
        }
        AnimatorStateInfo next = default;
        int nextHash = 0;
        if (trans || _transBroken)
        {
            next = a.GetNextAnimatorStateInfo(l);
            nextHash = next.shortNameHash;
            if (_transBroken) trans = next.fullPathHash != 0;
        }

        bool restart = ls.Logged && !trans && !ls.Trans && hash == ls.Hash && nt + 0.05f < ls.Nt && s.speed * s.speedMultiplier >= 0f;
        ls.Nt = nt;
        bool stateChanged = !ls.Logged || hash != ls.Hash || trans != ls.Trans || nextHash != ls.Next;

        if (!stateChanged && !restart && _ms - ls.ClipMs < ClipEveryMs + ls.Jitter) return true;
        ls.ClipMs = _ms;

        Il2CppStructArray<AnimatorClipInfo> cur = null, nxt = null;
        if (!_clipInfoBroken)
        {
            try { cur = a.GetCurrentAnimatorClipInfo(l); }
            catch (Exception ex)
            {
                if (!WorldRefs.Alive(a)) throw;
                _clipInfoBroken = true;
                cur = null;
                Zastepczo("anim", "Animator.GetCurrentAnimatorClipInfo", ex, "klipy stanu bieżącego jako ?, dalej skróty stanów z nazwą dopasowaną po StringToHash do klipów kontrolera (wiersze KONTROLER)");
            }
        }
        if (trans && !_nextClipInfoBroken)
        {
            try { nxt = a.GetNextAnimatorClipInfo(l); }
            catch (Exception ex)
            {
                if (!WorldRefs.Alive(a)) throw;
                _nextClipInfoBroken = true;
                nxt = null;
                Zastepczo("anim", "Animator.GetNextAnimatorClipInfo", ex, "klipy stanu następnego w przejściu jako ?, klipy stanu bieżącego bez zmian");
            }
        }
        int sig = Sig(cur), nextSig = trans ? Sig(nxt) : 0;
        bool clipChanged = sig != ls.Sig || nextSig != ls.NextSig;
        if (!stateChanged && !restart && !clipChanged) return true;
        ls.Logged = true; ls.Hash = hash; ls.Trans = trans; ls.Next = nextHash; ls.Sig = sig; ls.NextSig = nextSig;

        var sb = Sb;
        sb.Clear();
        sb.Append(Q(e.Path)).Append(" w=").Append(l).Append(" stan=");
        AppendHash(sb, hash);
        sb.Append(" klipy=");
        AppendClips(sb, cur, _clipInfoBroken);
        sb.Append(" dl=").Append(F2(s.length)).Append(" v=").Append(F2(s.speed * s.speedMultiplier)).Append(" nt=").Append(F2(nt));
        if (l > 0) { try { sb.Append(" ww=").Append(F2(a.GetLayerWeight(l))); } catch { } }
        try { float va = a.speed; if (Math.Abs(va - 1f) > 0.001f) sb.Append(" va=").Append(F2(va)); } catch { }
        if (restart) sb.Append(" od-nowa");
        if (trans)
        {
            sb.Append(" -> stan=");
            AppendHash(sb, nextHash);
            sb.Append(" klipy=");
            AppendClips(sb, nxt, _nextClipInfoBroken);
            sb.Append(" dl=").Append(F2(next.length));
        }
        W("ANIM", sb.ToString());
        return true;
    }

    private static void AppendHash(StringBuilder sb, int hash)
    {
        sb.Append(hash.ToString("X8", Inv));
        if (HashNames.TryGetValue(hash, out string nm)) sb.Append('~').Append(Q(nm));
    }

    private static void AppendClips(StringBuilder sb, Il2CppStructArray<AnimatorClipInfo> arr, bool broken)
    {
        if (broken) { sb.Append('?'); return; }
        int n = arr?.Length ?? 0;
        if (n == 0) { sb.Append('-'); return; }
        for (int i = 0; i < n; i++)
        {
            var ci = arr[i];
            if (i > 0) sb.Append(',');
            sb.Append(Q(ClipName(ci.m_ClipInstanceID))).Append('@').Append(F2(ci.m_Weight));
        }
    }

    private static string ClipName(int id)
    {
        if (id == 0) return "?";
        if (ClipCache.TryGetValue(id, out var c)) return c.Name;
        if (!_clipLookupBroken)
        {
            try
            {
                var clip = AnimatorClipInfo.InstanceIDToAnimationClipPPtr(id);
                if (clip is not null)
                {
                    c = (clip.name, clip.length);
                    ClipCache[id] = c;
                    try { HashNames.TryAdd(Animator.StringToHash(c.Name), c.Name); } catch { }
                    return c.Name;
                }
            }
            catch (Exception ex)
            {
                _clipLookupBroken = true;
                Zastepczo("anim", "AnimatorClipInfo.clip (InstanceIDToAnimationClipPPtr)", ex, "nazwy klipów tylko z listy kontrolera, inne jako #numer");
            }
        }
        return "#" + id.ToString(Inv);
    }

    private static void RuchTick()
    {
        if (PAnim.Off && Due(ref _animRefreshAt, RefreshMs)) SyncAnims();
        int k = PRuch.Every;
        for (int i = 0; i < _animList.Count; i++)
        {
            if (k > 1 && (i + _frame) % k != 0) continue;
            var e = _animList[i];
            if (e.Dead || e.MoveSkip || e.Ui) continue;
            try
            {
                if (e.T is null) { AnimBase(e); if (e.Ui) continue; }
                var p = e.T.position;
                float yaw = e.T.eulerAngles.y;
                if (!e.HasPos)
                {
                    e.HasPos = true; e.Px = p.x; e.Py = p.y; e.Pz = p.z; e.Yaw = yaw;
                    W("MOVE", $"{Q(e.Path)} poz={F2(p.x)},{F2(p.y)},{F2(p.z)} yaw={F0(yaw)} start");
                    continue;
                }
                float dx = p.x - e.Px, dy = p.y - e.Py, dz = p.z - e.Pz;
                float dist = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
                float turn = MathF.Abs(DeltaAngle(e.Yaw, yaw));
                if (dist < 0.3f && turn < 15f) continue;
                e.Px = p.x; e.Py = p.y; e.Pz = p.z; e.Yaw = yaw;
                W("MOVE", $"{Q(e.Path)} poz={F2(p.x)},{F2(p.y)},{F2(p.z)} yaw={F0(yaw)}");
            }
            catch (Exception ex) { ObjCatch(PRuch, e, ex, ref e.MoveFails, ref e.MoveSkip); }
        }
    }

    private static float DeltaAngle(float a, float b)
    {
        float d = (b - a) % 360f;
        if (d > 180f) d -= 360f;
        if (d < -180f) d += 360f;
        return d;
    }

    private sealed class AnimlEntry : Entry
    {
        public UnityEngine.Animation A;
        public HashSet<string> Playing = new(), Next = new();
    }

    private static readonly Dictionary<IntPtr, AnimlEntry> Animls = new();
    private static readonly List<AnimlEntry> _animlList = new();
    private static long _animlRefreshAt;

    private static AnimlEntry MakeAniml(UnityEngine.Animation a) => new() { A = a, Obj = a, Path = PathOf(SafeTransform(a)) };

    private static void AnimlTick()
    {
        if (Due(ref _animlRefreshAt, RefreshMs))
            Sync(UnityEngine.Object.FindObjectsOfType<UnityEngine.Animation>(), Animls, _animlList, MakeAniml);
        int k = PAniml.Every;
        for (int i = 0; i < _animlList.Count; i++)
        {
            if (k > 1 && (i + _frame) % k != 0) continue;
            var e = _animlList[i];
            if (e.Dead || e.Skip) continue;
            try
            {
                if (!e.A.isActiveAndEnabled || !e.A.isPlaying) { e.Playing.Clear(); continue; }
                int n = Math.Min(e.A.GetStateCount(), 64);
                e.Next.Clear();
                for (int s = 0; s < n; s++)
                {
                    var st = e.A.GetStateAtIndex(s);
                    if (st is null || !st.enabled || st.weight <= 0f) continue;
                    string nm = st.name;
                    e.Next.Add(nm);
                    if (!e.Playing.Contains(nm))
                        W("ANIML", $"{Q(e.Path)} klip={Q(nm)} dl={F2(st.length)} v={F2(st.speed)} waga={F2(st.weight)}");
                }
                (e.Playing, e.Next) = (e.Next, e.Playing);
            }
            catch (Exception ex) { ObjCatch(PAniml, e, ex, ref e.Fails, ref e.Skip); }
        }
    }

    private sealed class FaceEntry : Entry
    {
        public SkinnedMeshRenderer R;
        public bool Checked, Face;
        public IntPtr MeshPtr;
        public string[] Names;
        public float[] Last;
    }

    private static readonly Dictionary<IntPtr, FaceEntry> Faces = new();
    private static readonly List<FaceEntry> _faceList = new();
    private static readonly Dictionary<IntPtr, (Mesh Mesh, string[] Names)> MeshNames = new();
    private static long _faceRefreshAt;
    private static int _faceCount;

    private static FaceEntry MakeFace(SkinnedMeshRenderer r) => new() { R = r, Obj = r };

    private static void CheckMesh(FaceEntry e)
    {
        var m = e.R.sharedMesh;
        IntPtr mp = m is null ? IntPtr.Zero : m.Pointer;
        if (e.Checked && mp == e.MeshPtr) return;
        e.Checked = true;
        e.MeshPtr = mp;
        e.Face = false; e.Names = null; e.Last = null;
        if (m is null) return;
        if (!MeshNames.TryGetValue(mp, out var mn))
        {
            int n = m.blendShapeCount;
            string[] names = null;
            if (n >= 10)
            {
                n = Math.Min(n, 256);
                names = new string[n];
                for (int i = 0; i < n; i++) names[i] = ShapeName(m.GetBlendShapeName(i));
            }
            mn = (m, names);
            MeshNames[mp] = mn;
        }
        if (mn.Names is null) return;
        e.Face = true;
        e.Names = mn.Names;
        e.Last = new float[mn.Names.Length];
        e.Path ??= PathOf(e.R.transform);
        var sb = new StringBuilder();
        sb.Append(Q(e.Path)).Append(" start siatka=").Append(Q(SafeName(m))).Append(" ksztaltow=").Append(mn.Names.Length);
        for (int i = 0; i < mn.Names.Length; i++)
        {
            float w = e.R.GetBlendShapeWeight(i);
            e.Last[i] = w;
            int r5 = Round5(w);
            if (r5 >= 5) sb.Append(' ').Append(mn.Names[i]).Append('=').Append(r5);
        }
        W("FACE", sb.ToString());
    }

    private static string ShapeName(string s)
    {
        if (string.IsNullOrEmpty(s)) return "?";
        return s.IndexOfAny(new[] { ' ', '=', '"' }) >= 0 ? Q(s) : s;
    }

    private static int Round5(float w) => (int)(MathF.Round(w / 5f) * 5f);

    private static void TwarzTick()
    {
        if (Due(ref _faceRefreshAt, RefreshMs))
        {
            Sync(UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>(), Faces, _faceList, MakeFace);
            int faces = 0;
            for (int i = 0; i < _faceList.Count; i++)
            {
                var e = _faceList[i];
                if (e.Dead || e.Skip) continue;
                try { CheckMesh(e); if (e.Face) faces++; }
                catch (Exception ex) { ObjCatch(PTwarz, e, ex, ref e.Fails, ref e.Skip); }
            }
            _faceCount = faces;
        }
        int k = PTwarz.Every;
        var sb = Sb;
        for (int i = 0; i < _faceList.Count; i++)
        {
            if (k > 1 && (i + _frame) % k != 0) continue;
            var e = _faceList[i];
            if (e.Dead || e.Skip || !e.Face) continue;
            try
            {
                sb.Clear();
                var names = e.Names;
                var last = e.Last;
                for (int s = 0; s < names.Length; s++)
                {
                    float w = e.R.GetBlendShapeWeight(s);
                    if (MathF.Abs(w - last[s]) < 10f) continue;
                    last[s] = w;
                    sb.Append(' ').Append(names[s]).Append('=').Append(Round5(w));
                }
                if (sb.Length > 0) W("FACE", Q(e.Path) + sb);
            }
            catch (Exception ex) { ObjCatch(PTwarz, e, ex, ref e.Fails, ref e.Skip); }
        }
    }

    private static Camera _cam;
    private static Transform _camT;
    private static IntPtr _camPtr;
    private static long _camPickAt;
    private static bool _camHas, _camRepick;
    private static float _lx, _ly, _lz, _lfov, _px, _py, _pz;
    private static double _lfx, _lfy, _lfz, _pfx, _pfy, _pfz;
    private static int _hitId = int.MinValue;
    private const double Deg = Math.PI / 180.0;

    private static bool CamOk(Camera c)
    {
        try { return c is not null && c.isActiveAndEnabled && c.targetTexture is null; }
        catch { return false; }
    }

    private static void PickCamera()
    {
        Camera best = null;
        string how = null;
        try { var m = Camera.main; if (CamOk(m)) { best = m; how = "main"; } } catch { }
        if (best is null)
        {
            try
            {
                var go = Il2Cpp.GlobalTag.cameraPlayer;
                if (go is not null && WorldRefs.Alive(go))
                {
                    var t = go.transform;
                    var c = t.GetComponent<Camera>();
                    if (!CamOk(c)) c = t.GetComponentInChildren<Camera>();
                    if (!CamOk(c)) c = t.GetComponentInParent<Camera>();
                    if (CamOk(c)) { best = c; how = "gracz"; }
                }
            }
            catch { }
        }
        if (best is null)
        {
            try
            {
                bool bestPersp = false;
                foreach (var c in WorldRefs.Cameras())
                {
                    if (!CamOk(c)) continue;
                    bool persp = !c.orthographic;
                    if (best is null || (persp && !bestPersp) || (persp == bestPersp && c.depth > best.depth)) { best = c; bestPersp = persp; }
                }
                if (best is not null) how = "lista";
            }
            catch { }
        }
        IntPtr p = best is null ? IntPtr.Zero : best.Pointer;
        if (p == _camPtr) return;
        _camPtr = p;
        _cam = best;
        _camT = best?.transform;
        _camHas = false;
        _hitId = int.MinValue;
        W("CAM-ZRODLO", best is null ? "brak kamery" : $"{Q(PathOf(_camT))} sposob={how} fov={F1(best.fieldOfView)}");
    }

    private static void Fwd(float pitchX, float yawY, out double fx, out double fy, out double fz)
    {
        double p = pitchX * Deg, y = yawY * Deg;
        fx = Math.Cos(p) * Math.Sin(y);
        fy = -Math.Sin(p);
        fz = Math.Cos(p) * Math.Cos(y);
    }

    private static double Ang(double ax, double ay, double az, double bx, double by, double bz) =>
        Math.Acos(Math.Clamp(ax * bx + ay * by + az * bz, -1.0, 1.0)) / Deg;

    private static void KameraTick()
    {
        bool lost = false;
        if (_cam is not null)
        {
            try { lost = !_cam.isActiveAndEnabled; } catch { lost = true; }
        }
        bool due = Due(ref _camPickAt, RefreshMs);
        if (due || lost || _camRepick)
        {
            _camRepick = false;
            PickCamera();
        }
        if (_cam is null || _camT is null) return;
        int k = PKamera.Every;
        if (k > 1 && _frame % k != 0) return;

        Vector3 p;
        Vector3 r;
        float fov;
        try { p = _camT.position; r = _camT.eulerAngles; fov = _cam.fieldOfView; }
        catch { if (!WorldRefs.Alive(_camT)) { _cam = null; _camT = null; _camPtr = IntPtr.Zero; _camRepick = true; return; } throw; }
        float pitchUp = -DeltaAngle(0f, r.x);
        Fwd(r.x, r.y, out double fx, out double fy, out double fz);
        if (!_camHas)
        {
            _camHas = true;
            W("CAM", $"poz={F2(p.x)},{F2(p.y)},{F2(p.z)} yaw={F0(r.y)} pitch={F0(pitchUp)} fov={F1(fov)} start");
            _lx = p.x; _ly = p.y; _lz = p.z; _lfov = fov; _lfx = fx; _lfy = fy; _lfz = fz;
        }
        else
        {
            float jx = p.x - _px, jy = p.y - _py, jz = p.z - _pz;
            float jump = MathF.Sqrt(jx * jx + jy * jy + jz * jz);
            double jturn = Ang(fx, fy, fz, _pfx, _pfy, _pfz);
            bool cut = jump >= 2f || jturn >= 30.0;
            float dx = p.x - _lx, dy = p.y - _ly, dz = p.z - _lz;
            float moved = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            double turned = Ang(fx, fy, fz, _lfx, _lfy, _lfz);
            if (cut || moved >= 0.3f || turned >= 10.0 || MathF.Abs(fov - _lfov) >= 2f)
            {
                string tail = cut ? $" CUT skok={F2(jump)}m/{F0((float)jturn)}st" : string.Empty;
                W("CAM", $"poz={F2(p.x)},{F2(p.y)},{F2(p.z)} yaw={F0(r.y)} pitch={F0(pitchUp)} fov={F1(fov)}{tail}");
                _lx = p.x; _ly = p.y; _lz = p.z; _lfov = fov; _lfx = fx; _lfy = fy; _lfz = fz;
            }
        }
        _px = p.x; _py = p.y; _pz = p.z; _pfx = fx; _pfy = fy; _pfz = fz;

        Vector3 o = default, d = default;
        o.x = p.x + (float)fx * 0.05f; o.y = p.y + (float)fy * 0.05f; o.z = p.z + (float)fz * 0.05f;
        d.x = (float)fx; d.y = (float)fy; d.z = (float)fz;
        if (Physics.Raycast(o, d, out RaycastHit hit, 30f, ~(1 << 2), QueryTriggerInteraction.Ignore))
        {
            int id = hit.m_Collider;
            if (id != _hitId)
            {
                _hitId = id;
                string path = "?";
                try { var c = hit.collider; path = c is null ? "?" : PathOf(c.transform); } catch { }
                W("CAM-CEL", $"{Q(path)} odl={F1(hit.m_Distance)}");
            }
        }
        else if (_hitId != 0)
        {
            _hitId = 0;
            W("CAM-CEL", "nic");
        }
    }

    private const int ObjChunk = 500;
    private const int ObjList = 30;
    private static Il2CppArrayBase<Renderer> _objScan;
    private static int _objPos, _objBad, _objSeen;
    private static Dictionary<IntPtr, Renderer> _objCur = new(), _objNew = new();
    private static readonly Dictionary<IntPtr, string> ObjPath = new();
    private static readonly List<IntPtr> ObjAdded = new(), ObjRemoved = new();
    private static long _objNextAt;
    private static bool _objFirst = true;

    private static void ObjTick()
    {
        if (_objScan is null)
        {
            if (!Due(ref _objNextAt, PObj.PeriodMs)) return;
            _objScan = UnityEngine.Object.FindObjectsOfType<Renderer>();
            _objPos = 0; _objBad = 0; _objSeen = 0;
            _objNew.Clear();
            if (_objScan is null) return;
        }
        int len = _objScan.Length;
        int end = Math.Min(len, _objPos + ObjChunk);
        for (int i = _objPos; i < end; i++)
        {
            var r = _objScan[i];
            if (r is null) continue;
            _objSeen++;
            bool on;
            try { on = r.enabled; } catch { _objBad++; continue; }
            if (!on) continue;
            IntPtr p = r.Pointer;
            _objNew[p] = _objCur.TryGetValue(p, out var old) ? old : r;
        }
        _objPos = end;
        if (end < len) return;
        _objScan = null;
        if (_objSeen > 20 && _objBad == _objSeen) throw new InvalidOperationException("Renderer.enabled zawodzi na każdym rendererze");

        ObjAdded.Clear(); ObjRemoved.Clear();
        foreach (var kv in _objNew) if (!_objCur.ContainsKey(kv.Key)) ObjAdded.Add(kv.Key);
        foreach (var kv in _objCur) if (!_objNew.ContainsKey(kv.Key)) ObjRemoved.Add(kv.Key);

        if (ObjAdded.Count > 0)
        {
            var sb = new StringBuilder();
            sb.Append('+').Append(ObjAdded.Count);
            if (_objFirst) sb.Append(" start");
            if (ObjAdded.Count > ObjList) sb.Append(" pierwsze-").Append(ObjList);
            for (int i = 0; i < ObjAdded.Count && i < ObjList; i++)
            {
                var r = _objNew[ObjAdded[i]];
                string path = PathOf(SafeTransform(r));
                ObjPath[ObjAdded[i]] = path;
                sb.Append(' ').Append(Q(path)).Append(KindTag(r));
            }
            W("OBJ", sb.ToString());
        }
        if (ObjRemoved.Count > 0)
        {
            var sb = new StringBuilder();
            sb.Append('-').Append(ObjRemoved.Count);
            if (ObjRemoved.Count > ObjList) sb.Append(" pierwsze-").Append(ObjList);
            for (int i = 0; i < ObjRemoved.Count; i++)
            {
                IntPtr p = ObjRemoved[i];
                if (i < ObjList)
                {
                    if (!ObjPath.TryGetValue(p, out string path))
                    {
                        var r = _objCur[p];
                        path = WorldRefs.Alive(r) ? PathOf(SafeTransform(r)) : "?zniszczony";
                    }
                    sb.Append(' ').Append(Q(path));
                }
                ObjPath.Remove(p);
            }
            W("OBJ", sb.ToString());
        }
        _objFirst = false;
        (_objCur, _objNew) = (_objNew, _objCur);
        _objNew.Clear();
    }

    private static Transform SafeTransform(Component c)
    {
        try { return c is null ? null : c.transform; }
        catch { return null; }
    }

    private static string KindTag(Renderer r)
    {
        try
        {
            string n = r.GetIl2CppType().Name;
            return n switch
            {
                "MeshRenderer" => string.Empty,
                "ParticleSystemRenderer" => "~czastki",
                "SkinnedMeshRenderer" => "~skora",
                "LineRenderer" => "~linia",
                "TrailRenderer" => "~smuga",
                "SpriteRenderer" => "~sprite",
                _ => "~" + n,
            };
        }
        catch { return string.Empty; }
    }

    private sealed class SndEntry : Entry
    {
        public AudioSource S;
        public bool Own, Was, First = true;
        public IntPtr ClipPtr;
        public float LastTime, Len;
        public bool Loop;
    }

    private static readonly Dictionary<IntPtr, SndEntry> Snds = new();
    private static readonly List<SndEntry> _sndList = new();
    private static long _sndRefreshAt;
    private static bool _sndTimeBroken, _sndLoopBroken;

    private static SndEntry MakeSnd(AudioSource s)
    {
        var e = new SndEntry { S = s, Obj = s };
        try { e.Own = s.gameObject.name.StartsWith("MiSideAccess", StringComparison.Ordinal); } catch { }
        return e;
    }

    private static void DzwiekTick()
    {
        if (Due(ref _sndRefreshAt, SndRefreshMs))
            Sync(UnityEngine.Object.FindObjectsOfType<AudioSource>(), Snds, _sndList, MakeSnd);
        int k = PDzwiek.Every;
        for (int i = 0; i < _sndList.Count; i++)
        {
            if (k > 1 && (i + _frame) % k != 0) continue;
            var e = _sndList[i];
            if (e.Dead || e.Skip || e.Own) continue;
            try { ReadSource(e); }
            catch (Exception ex) { ObjCatch(PDzwiek, e, ex, ref e.Fails, ref e.Skip); }
        }
    }

    private static void ReadSource(SndEntry e)
    {
        bool first = e.First;
        e.First = false;
        if (!e.S.isPlaying) { e.Was = false; return; }
        var clip = e.S.clip;
        IntPtr cp = clip is null ? IntPtr.Zero : clip.Pointer;
        float t = -1f;
        if (!_sndTimeBroken)
        {
            try { t = e.S.time; }
            catch (Exception ex)
            {
                if (!WorldRefs.Alive(e.S)) throw;
                _sndTimeBroken = true;
                Zastepczo("dzwiek", "AudioSource.time", ex, "bez rozpoznawania ponownego startu tego samego klipu");
            }
        }
        string why = null;
        if (!e.Was) why = first ? "juz-gralo" : string.Empty;
        else if (cp != e.ClipPtr) why = "zmiana-klipu";
        else if (t >= 0f && e.LastTime >= 0f && t + 0.1f < e.LastTime && !(e.Loop && e.LastTime > e.Len - 0.3f)) why = "od-nowa";
        e.Was = true;
        e.LastTime = t;
        if (why == null) return;
        e.ClipPtr = cp;
        string name = clip is null ? "?" : SafeName(clip);
        float len = 0f;
        try { if (clip is not null) len = clip.length; } catch { }
        e.Len = len;
        e.Loop = false;
        if (!_sndLoopBroken)
        {
            try { e.Loop = e.S.loop; }
            catch (Exception ex)
            {
                if (!WorldRefs.Alive(e.S)) throw;
                _sndLoopBroken = true;
                Zastepczo("dzwiek", "AudioSource.loop", ex, "bez znacznika pętli");
            }
        }
        e.Path ??= PathOf(SafeTransform(e.S));
        W("SND", $"{Q(e.Path)} klip={Q(name)} dl={F2(len)}{(e.Loop ? " petla" : string.Empty)}{(why.Length > 0 ? " " + why : string.Empty)}");
    }
}
