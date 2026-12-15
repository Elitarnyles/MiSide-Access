using System.Runtime.InteropServices;

namespace MiSideAccess.A11y;

internal static class ScreenReader
{
    private const string Dll = "prism.dll";

    private const ulong BackendUia = 0x6238F019DB678F8EUL;
    private const ulong FeatSupportedAtRuntime = 1UL << 0;
    private const ulong FeatIsScreenReader = 1UL << 56;
    private const ulong FeatIsSpeechEngine = 1UL << 57;
    private const ulong FeatRequiresExplicitSelection = 1UL << 58;

    private const int PrismOk = 0;
    private const int ErrNotInitialized = 1;
    private const int ErrNotImplemented = 3;
    private const int ErrSpeakFailure = 6;
    private const int ErrInternal = 9;
    private const int ErrAlreadyInitialized = 15;
    private const int ErrBackendNotAvailable = 16;
    private const int ErrUnknown = 17;
    private const int ErrUndefinedState = 20;

    [StructLayout(LayoutKind.Sequential)]
    private struct PrismConfig
    {
        public byte Version;
        public IntPtr Registry;
        public IntPtr AvailabilityCallback;
        public IntPtr AvailabilityUserdata;
        public uint AvailabilityPollIntervalMs;
        public uint AvailabilityDebounceSamples;
        public uint AvailabilityBackoffMaxMs;
        public byte AvailabilityAutoPowerManage;
        public IntPtr AvailabilityBaselineCallback;
    }

    #region Native entry points

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern PrismConfig prism_config_init();

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr prism_init(ref PrismConfig cfg);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void prism_shutdown(IntPtr ctx);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern UIntPtr prism_registry_count(IntPtr ctx);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern ulong prism_registry_id_at(IntPtr ctx, UIntPtr index);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool prism_registry_exists(IntPtr ctx, ulong id);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr prism_registry_create(IntPtr ctx, ulong id);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void prism_backend_free(IntPtr backend);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr prism_backend_name(IntPtr backend);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern ulong prism_backend_get_features(IntPtr backend);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int prism_backend_initialize(IntPtr backend);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int prism_backend_output(IntPtr backend,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string text, [MarshalAs(UnmanagedType.I1)] bool interrupt);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int prism_backend_stop(IntPtr backend);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr prism_version_string();

    #endregion

    private static readonly object Gate = new();
    private static bool _probed;
    private static bool _available;
    private static IntPtr _ctx;
    private static IntPtr _backend;
    private static bool _backendIsScreenReader;
    private static string _backendName;
    private static IntPtr _warnEngine;
    private static bool _allowEngines;
    private static double _lastSelect = double.NegativeInfinity;

    private const double ReselectSeconds = 5.0;

    internal static string LoadError { get; private set; }

    internal static string LibraryVersion { get; private set; }

    internal static bool Available
    {
        get
        {
            lock (Gate)
            {
                if (_probed) return _available;
                _probed = true;
                try
                {
                    PrismConfig cfg = prism_config_init();
                    _ctx = prism_init(ref cfg);
                    _available = _ctx != IntPtr.Zero;
                    LoadError = _available ? null : "prism_init zwrócił pusty kontekst.";
                    try { LibraryVersion = Utf8(prism_version_string()); } catch { LibraryVersion = null; }
                }
                catch (DllNotFoundException ex)
                {
                    _available = false;
                    LoadError = "Brak prism.dll w folderze UserLibs gry: " + ex.Message;
                }
                catch (BadImageFormatException ex)
                {
                    _available = false;
                    LoadError = "prism.dll ma złą architekturę (potrzebna 64-bitowa): " + ex.Message;
                }
                catch (EntryPointNotFoundException ex)
                {
                    _available = false;
                    LoadError = "prism.dll w innej wersji niż ta, której mod oczekuje (0.18): " + ex.Message;
                }
                catch (Exception ex)
                {
                    _available = false;
                    LoadError = "prism.dll się nie wczytał: " + ex.Message;
                }
                return _available;
            }
        }
    }

    internal static void TrySapi(bool allow)
    {
        lock (Gate)
        {
            if (_allowEngines == allow) return;
            _allowEngines = allow;
            _lastSelect = double.NegativeInfinity;
        }
    }

    internal static string DetectScreenReader()
    {
        if (!Available) return string.Empty;
        lock (Gate)
        {
            Select(force: true);
            return _backend != IntPtr.Zero && _backendIsScreenReader ? _backendName ?? string.Empty : string.Empty;
        }
    }

    internal static string CurrentOutputName
    {
        get { lock (Gate) return _backend != IntPtr.Zero ? _backendName : null; }
    }

    internal static bool Output(string text, bool interrupt)
    {
        if (!Available) return false;
        lock (Gate)
        {
            try
            {
                if ((_backend == IntPtr.Zero || !_backendIsScreenReader) && Now - _lastSelect > ReselectSeconds)
                    Select(force: false);
                if (_backend == IntPtr.Zero) return false;

                int err = prism_backend_output(_backend, text ?? string.Empty, interrupt);
                if (err == PrismOk) return true;
                if (!MeansLost(err)) return false;

                Drop();
                Select(force: true);
                if (_backend == IntPtr.Zero) return false;
                return prism_backend_output(_backend, text ?? string.Empty, interrupt) == PrismOk;
            }
            catch (Exception ex)
            {
                Core.Log?.Warning($"Prism: wywołanie mowy nie powiodło się: {ex.Message}");
                return false;
            }
        }
    }

    internal static bool Silence()
    {
        if (!Available) return false;
        lock (Gate)
        {
            if (_backend == IntPtr.Zero) return false;
            try
            {
                int err = prism_backend_stop(_backend);
                return err == PrismOk || err == ErrNotImplemented;
            }
            catch (Exception ex)
            {
                Core.Log?.Warning($"Prism: ucięcie mowy nie powiodło się: {ex.Message}");
                return false;
            }
        }
    }

    internal static bool SpeakOnceWithEngine(string text)
    {
        if (!Available) return false;
        lock (Gate)
        {
            try
            {
                if (_warnEngine == IntPtr.Zero) _warnEngine = CreateFirst(id => true, wantScreenReader: false, wantEngine: true, out _, out _);
                if (_warnEngine == IntPtr.Zero) return false;
                return prism_backend_output(_warnEngine, text ?? string.Empty, true) == PrismOk;
            }
            catch { return false; }
        }
    }

    internal static void Unload()
    {
        lock (Gate)
        {
            try
            {
                Drop();
                if (_warnEngine != IntPtr.Zero) { prism_backend_free(_warnEngine); _warnEngine = IntPtr.Zero; }
                if (_ctx != IntPtr.Zero) { prism_shutdown(_ctx); _ctx = IntPtr.Zero; }
            }
            catch {  }
            _available = false;
        }
    }

    private static void Select(bool force)
    {
        if (!force && Now - _lastSelect <= ReselectSeconds) return;
        _lastSelect = Now;

        if (_backend != IntPtr.Zero && _backendIsScreenReader && Live(_backend)) return;

        IntPtr b = CreateFirst(id => true, wantScreenReader: true, wantEngine: false, out string name, out _);
        if (b == IntPtr.Zero) b = CreateExplicit(BackendUia, out name);
        if (b != IntPtr.Zero)
        {
            Drop();
            _backend = b;
            _backendIsScreenReader = true;
            _backendName = name;
            return;
        }

        if (_backend != IntPtr.Zero && _backendIsScreenReader) Drop();
        if (!_allowEngines) { Drop(); return; }
        if (_backend != IntPtr.Zero && Live(_backend)) return;
        Drop();
        b = CreateFirst(id => true, wantScreenReader: false, wantEngine: true, out name, out _);
        if (b == IntPtr.Zero) return;
        _backend = b;
        _backendIsScreenReader = false;
        _backendName = name;
    }

    private static IntPtr CreateFirst(Func<ulong, bool> accept, bool wantScreenReader, bool wantEngine, out string name, out ulong pickedId)
    {
        name = null;
        pickedId = 0;
        ulong count = (ulong)prism_registry_count(_ctx);
        for (ulong i = 0; i < count; i++)
        {
            ulong id = prism_registry_id_at(_ctx, (UIntPtr)i);
            if (id == 0 || !accept(id)) continue;
            IntPtr b = prism_registry_create(_ctx, id);
            if (b == IntPtr.Zero) continue;
            ulong f = prism_backend_get_features(b);
            bool ok = (f & FeatSupportedAtRuntime) != 0
                      && (f & FeatRequiresExplicitSelection) == 0
                      && ((wantScreenReader && (f & FeatIsScreenReader) != 0) || (wantEngine && (f & FeatIsSpeechEngine) != 0));
            if (ok)
            {
                int err = prism_backend_initialize(b);
                if (err == PrismOk || err == ErrAlreadyInitialized)
                {
                    name = Utf8(prism_backend_name(b));
                    pickedId = id;
                    return b;
                }
            }
            prism_backend_free(b);
        }
        return IntPtr.Zero;
    }

    private static IntPtr CreateExplicit(ulong id, out string name)
    {
        name = null;
        if (!prism_registry_exists(_ctx, id)) return IntPtr.Zero;
        IntPtr b = prism_registry_create(_ctx, id);
        if (b == IntPtr.Zero) return IntPtr.Zero;
        if ((prism_backend_get_features(b) & FeatSupportedAtRuntime) != 0)
        {
            int err = prism_backend_initialize(b);
            if (err == PrismOk || err == ErrAlreadyInitialized)
            {
                name = Utf8(prism_backend_name(b));
                return b;
            }
        }
        prism_backend_free(b);
        return IntPtr.Zero;
    }

    private static bool Live(IntPtr b) => b != IntPtr.Zero && (prism_backend_get_features(b) & FeatSupportedAtRuntime) != 0;

    private static void Drop()
    {
        if (_backend != IntPtr.Zero)
        {
            try { prism_backend_free(_backend); } catch { }
            _backend = IntPtr.Zero;
        }
        _backendIsScreenReader = false;
        _backendName = null;
    }

    private static bool MeansLost(int err) => err == ErrNotInitialized || err == ErrSpeakFailure || err == ErrInternal
        || err == ErrBackendNotAvailable || err == ErrUnknown || err == ErrUndefinedState;

    private static string Utf8(IntPtr p) => p == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(p);

    private static double Now => Environment.TickCount64 / 1000.0;
}
