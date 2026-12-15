using System.Text;
using MelonLoader.Utils;
using MiSideAccess.Config;

namespace MiSideAccess.Diagnostics;

public static class ModLog
{
    private static readonly object Gate = new();
    private static StreamWriter _writer;

    private const int KeepFiles = 20;

    public static string FilePath { get; private set; }

    public static string BaseDir => Path.Combine(MelonEnvironment.UserDataDirectory, "MiSideAccess");

    public static string LogDir
    {
        get
        {
            string custom = Settings.LogDir?.Value;
            return string.IsNullOrWhiteSpace(custom) ? Path.Combine(BaseDir, "logs") : custom.Trim();
        }
    }

    public static void Open()
    {
        try
        {
            Directory.CreateDirectory(LogDir);
            Prune();
            FilePath = Path.Combine(LogDir, $"MiSideAccess-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.log");
            _writer = new StreamWriter(FilePath, false, new UTF8Encoding(false)) { AutoFlush = true };
            Core.Log.Msg($"Log moda: {FilePath}");
        }
        catch (Exception ex)
        {
            _writer = null;
            Core.Log.Error($"Nie udało się otworzyć logu moda: {ex.Message}");
        }
    }

    public static bool CanWrite => _writer != null;

    public static void Close()
    {
        lock (Gate)
        {
            try { _writer?.Flush(); _writer?.Dispose(); }
            catch {  }
            _writer = null;
        }
    }

    private static void Prune()
    {
        try
        {
            var files = new DirectoryInfo(LogDir).GetFiles("MiSideAccess-*.log")
                .OrderByDescending(f => f.Name, StringComparer.Ordinal)
                .Skip(KeepFiles - 1)
                .ToList();
            foreach (var f in files) f.Delete();
        }
        catch {  }
    }

    private static int Frame()
    {
        try { return UnityEngine.Time.frameCount; }
        catch { return -1; }
    }

    public static long LineNo { get; private set; }

    public static Action<long, string, string> Observer;

    public static volatile string PlayerName;

    public static volatile string TypingName;

    public static string Private(string kind, string text)
    {
        if (string.IsNullOrEmpty(text) || Config.Settings.AnyDevRun) return text;
        if (kind != null && kind.StartsWith("SAY", StringComparison.Ordinal) && text.StartsWith("[name]", StringComparison.Ordinal)) return "[name] (treść ukryta)";
        foreach (string n in new[] { PlayerName, TypingName })
            if (n != null && n.Length >= 3 && text.Contains(n, StringComparison.Ordinal)) text = text.Replace(n, "[imię]", StringComparison.Ordinal);
        return text;
    }

    private const long MaxFileBytes = 20L * 1024 * 1024;
    private static bool _sizeCapped;

    public static void Line(string kind, string text)
    {
#if FULL
        text = Redaction.Apply(text);
#endif
        text = Private(kind, text);
        string line = $"{DateTime.Now:HH:mm:ss.fff} f{Frame()} {kind} {text}";
        long no;
        lock (Gate)
        {
            try
            {
                if (_writer != null && !_sizeCapped && _writer.BaseStream.Length > MaxFileBytes)
                {
                    _sizeCapped = true;
                    _writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff} WARN log przekroczył 20 MB; dalsze wiersze tylko w Latest.log MelonLoadera");
                    _writer.Flush();
                }
                if (!_sizeCapped) _writer?.WriteLine(line);
            }
            catch {  }
            no = _writer != null ? ++LineNo : LineNo;
        }
        var obs = Observer;
        if (obs != null)
        {
            try { obs(no, kind, text); } catch {  }
        }

        try
        {
            if (kind == "STEP-FAIL" || kind == "ERROR") Core.Log?.Error($"{kind} {text}");
            else if (kind == "WARN") Core.Log?.Warning(text);
            else Core.Log?.Msg($"{kind} {text}");
        }
        catch {  }
    }

    public static void Info(string text) => Line("INFO", text);

    public static void Warn(string text) => Line("WARN", text);

    public static void Error(string text) => Line("ERROR", text);

    public static void Verbose(string kind, string text)
    {
        if (Settings.VerboseLogging?.Value ?? true) Line(kind, text);
    }

    public static void Call(string what, Exception ex = null)
    {
        Line("CALL", ex == null ? $"{what} -> ok" : $"{what} -> WYJĄTEK {ex.GetType().Name}: {FirstLine(ex.Message)}");
    }

    public static string FirstLine(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        int nl = s.IndexOfAny(new[] { '\r', '\n' });
        return nl < 0 ? s : s[..nl];
    }

    public static void Block(string kind, string text)
    {
#if FULL
        text = Redaction.Apply(text);
#endif
        text = Private(kind, text);
        lock (Gate)
        {
            try { _writer?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} f{Frame()} {kind}"); _writer?.WriteLine(text); }
            catch { }
            if (_writer != null) LineNo += 2 + (text ?? string.Empty).Count(c => c == '\n');
        }
        try { Core.Log?.Msg($"{kind}\n{text}"); }
        catch { }
    }
}
