using System.Text;
using MelonLoader.Utils;
using MiSideAccess.Config;
using MiSideAccess.Game;

namespace MiSideAccess.Diagnostics;

public static class PrefsGuard
{
    public const string FileName = "test-guard.txt";

    public static bool Active { get; private set; }
    public static string Mode { get; private set; } = "";
    public static bool ClearAllowed { get; private set; }

    public static string OtherGame { get; private set; } = "";

    public static long FocusHandle { get; private set; }

    public static string FocusProcess { get; private set; } = "";

    public static bool RestoreOnly { get; private set; }
    public static bool Ended { get; private set; }

    public static bool EndOk { get; private set; }

    private static string _dir, _stamp, _label, _keyPath, _rootPath;
    private static int _run = 1;

    private static string RegName(string path) => @"HKCU\" + path;

    public static string GuardFile => Path.Combine(MelonEnvironment.UserDataDirectory, "MiSideAccess", FileName);

    public static void Init(int run)
    {
        _run = run;
        if (Edition.IsFull)
        {
            _label = "pelna"; _rootPath = @"Software\" + Edition.FullDeveloper; _keyPath = _rootPath + @"\" + Edition.FullName;
        }
        else
        {
            _label = "demo"; _rootPath = @"Software\" + Edition.DemoDeveloper; _keyPath = _rootPath + @"\" + Edition.DemoName;
        }

        if (!ReadFile(out string why))
        {
            ModLog.Line("PREFS-GUARD", $"strażnik ustawień gry nieaktywny: {why}. Test nie rusza ustawień gry i nie sprawdza ich stanu.");
            return;
        }
        Active = true;
        ModLog.Line("PREFS-GUARD", $"strażnik ustawień gry: tryb {Mode}, uruchomienie {_run}, klucz {RegName(_keyPath)}, kopie w {_dir}, znacznik {_stamp}");
        ModLog.Line("OTHER-GAME", string.IsNullOrWhiteSpace(OtherGame) ? "skrypt nie zapisał innej gry" : $"przy starcie testu działała inna gra: {OtherGame}; warunki płynności liczą się jako informacja");

        var names = ValueNames(out bool exists);
        ModLog.Line("PREFS-START", exists
            ? $"klucz {RegName(_keyPath)} widziany z procesu gry: jest, wpisów {names.Count}: {string.Join(", ", names)}"
            : $"klucz {RegName(_keyPath)} widziany z procesu gry: nie istnieje");

        if (Mode == "przywroc")
        {
            if (Edition.IsFull && _run != 1) { ClearAllowed = File.Exists(BeforeFile) || File.Exists(BeforeMarker); return; }
            if (!exists)
            {
                File.WriteAllText(BeforeMarker, "klucz nie istniał", new UTF8Encoding(false));
                ClearAllowed = true;
                ModLog.Line("PREFS-START", "tryb przywroc: klucza nie było; po teście ma go nie być");
                return;
            }
            bool ok = Export(BeforeFile, out string err);
            ClearAllowed = ok;
            ModLog.Line("PREFS-START", ok ? $"tryb przywroc: eksport przed testem: {BeforeFile}" : $"tryb przywroc: eksport przed testem NIE wyszedł ({err}); test nie ruszy ustawień gry");
            return;
        }

        if (_run == 1 && exists)
        {
            string leftover = Path.Combine(_dir, $"reg-{_label}-prawdziwy-zastany-{_stamp}.reg");
            bool ok = Export(leftover, out string err);
            ClearAllowed = ok;
            ModLog.Line("PREFS-START", ok
                ? $"tryb czysty: klucz już był (pozostałość po wcześniejszych testach); kopia: {leftover}"
                : $"tryb czysty: kopia zastanego klucza NIE wyszła ({err}); test nie ruszy ustawień gry");
        }
        else ClearAllowed = true;
    }

    private static string BeforeFile => Path.Combine(_dir, $"reg-{_label}-prawdziwy-przed-{_stamp}.reg");
    private static string BeforeMarker => Path.Combine(_dir, $"reg-{_label}-prawdziwy-przed-{_stamp}-brak.txt");

    private static bool ReadFile(out string why)
    {
        why = null;
        string path = GuardFile;
        if (!File.Exists(path)) { why = $"brak pliku {path}"; return false; }
        try
        {
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                int eq = l.IndexOf('=');
                if (eq <= 0) continue;
                string k = l[..eq].Trim().ToLowerInvariant(), v = l[(eq + 1)..].Trim();
                if (k == "mode") Mode = v.ToLowerInvariant();
                else if (k == "dir") _dir = v;
                else if (k == "stamp") _stamp = v;
                else if (k == "inna-gra") OtherGame = v;
                else if (k == "fokus") FocusHandle = long.TryParse(v, out long h) ? h : 0;
                else if (k == "fokus-proces") FocusProcess = v;
                else if (k == "tylko-przywroc") RestoreOnly = v.Equals("tak", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex) { why = $"odczyt {path}: {ex.GetType().Name}"; return false; }
        if (Mode != "przywroc" && Mode != "czysty") { why = $"nieznany tryb „{Mode}”"; return false; }
        if (Mode == "czysty" && !Edition.IsFull) { why = "tryb czysty jest tylko dla pełnej gry"; return false; }
        if (string.IsNullOrWhiteSpace(_dir) || !Directory.Exists(_dir)) { why = $"brak folderu kopii „{_dir}”"; return false; }
        if (string.IsNullOrWhiteSpace(_stamp) || _stamp.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { why = "brak albo zły znacznik czasu"; return false; }
        return true;
    }

    public static List<string> ValueNames(out bool exists)
    {
        exists = false;
        var list = new List<string>();
        if (string.IsNullOrEmpty(_keyPath)) return list;
        try
        {
            if (!OperatingSystem.IsWindows()) return list;
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(_keyPath);
            if (k == null) return list;
            exists = true;
            foreach (string n in k.GetValueNames()) list.Add(StripHash(n));
        }
        catch (Exception ex) { list.Add("(odczyt: " + ex.GetType().Name + ")"); }
        list.Sort(StringComparer.Ordinal);
        return list;
    }

    private static string StripHash(string n)
    {
        int i = n.LastIndexOf("_h", StringComparison.Ordinal);
        return i > 0 && n.Length - i > 2 && n[(i + 2)..].All(char.IsDigit) ? n[..i] : n;
    }

    public static bool IsUnityInternal(string name) =>
        name.StartsWith("Screenmanager", StringComparison.Ordinal) || name.StartsWith("UnitySelectMonitor", StringComparison.Ordinal)
        || name.StartsWith("unity.", StringComparison.Ordinal);

    private static bool Export(string file, out string err)
    {
        err = null;
        int code = RunReg($"export \"{RegName(_keyPath)}\" \"{file}\" /y", out string output);
        if (code == 0 && File.Exists(file)) return true;
        err = $"reg.exe kod {code}{(string.IsNullOrWhiteSpace(output) ? "" : ": " + ModLog.FirstLine(output))}";
        return false;
    }

    private static int RunReg(string args, out string output)
    {
        output = "";
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"), args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var p = System.Diagnostics.Process.Start(psi);
            if (p == null) return -1;
            string so = p.StandardOutput.ReadToEnd(), se = p.StandardError.ReadToEnd();
            if (!p.WaitForExit(20000)) { try { p.Kill(); } catch { } return -2; }
            output = (so + " " + se).Trim();
            return p.ExitCode;
        }
        catch (Exception ex) { output = ex.GetType().Name + " " + ModLog.FirstLine(ex.Message); return -3; }
    }

    private static bool SameBytes(string a, string b)
    {
        try
        {
            var x = File.ReadAllBytes(a); var y = File.ReadAllBytes(b);
            return x.Length == y.Length && x.AsSpan().SequenceEqual(y);
        }
        catch { return false; }
    }

    private static bool DeleteKey(out string note)
    {
        note = "";
        if (!OperatingSystem.IsWindows()) { note = "nie Windows"; return false; }
        try
        {
            var cu = Microsoft.Win32.Registry.CurrentUser;
            cu.DeleteSubKeyTree(_keyPath, false);
            using (var root = cu.OpenSubKey(_rootPath))
            {
                if (root != null)
                {
                    if (root.SubKeyCount == 0 && root.ValueCount == 0) { root.Dispose(); cu.DeleteSubKey(_rootPath, false); }
                    else note = $"korzeń {RegName(_rootPath)} zostaje, bo jest w nim coś poza kluczem gry";
                }
            }
            using var check = cu.OpenSubKey(_keyPath);
            return check == null;
        }
        catch (Exception ex) { note = ex.GetType().Name + " " + ModLog.FirstLine(ex.Message); return false; }
    }

    private static bool RootGone()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try { using var r = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(_rootPath); return r == null; }
        catch { return false; }
    }

    public static void End(bool final, string why)
    {
        if (Ended) return;
        if (final) { try { CzarnaSkrzynka.Close($"strażnik testu: {why}"); } catch { } }
        try { TestFocus.Summary(); TestPerf.Report(); } catch { }
        if (!Active)
        {
            Ended = final;
            ModLog.Line("PREFS-END", $"strażnik nieaktywny ({why}): stanu ustawień gry test nie sprawdził");
            return;
        }
        var names = ValueNames(out bool exists);
        if (!final)
        {
            ModLog.Line("PREFS-END", $"{why}: to nie ostatnie uruchomienie, ustawienia gry zostają na następne; klucz {(exists ? $"jest, wpisów {names.Count}: {string.Join(", ", names)}" : "nie istnieje")}");
            return;
        }
        Ended = true;

        string after = Path.Combine(_dir, $"reg-{_label}-prawdziwy-po-tescie-{_stamp}.reg");
        bool afterOk = !exists || Export(after, out _);
        ModLog.Line("PREFS-END", $"{why}: klucz po teście {(exists ? $"jest, wpisów {names.Count}: {string.Join(", ", names)}; kopia {(afterOk ? after : "NIE wyszła")}" : "nie istnieje")}");

        if (Mode == "czysty")
        {
            try { UnityEngine.PlayerPrefs.DeleteAll(); } catch { }
            bool gone = DeleteKey(out string note);
            bool rootGone = RootGone();
            EndOk = gone && afterOk;
            ModLog.Line("PREFS-END", gone
                ? $"tryb czysty: klucz {RegName(_keyPath)} nie istnieje (sprawdzone z procesu gry); korzeń {RegName(_rootPath)} {(rootGone ? "też nie" : "jest")}{(note.Length > 0 ? "; " + note : "")}"
                : $"tryb czysty: klucza NIE dało się skasować: {note}");
        }
        else if (File.Exists(BeforeFile))
        {
            if (exists && afterOk && SameBytes(BeforeFile, after))
            {
                EndOk = true;
                ModLog.Line("PREFS-END", "tryb przywroc: klucz po teście zgodny bajt po bajcie z eksportem z początku; nic do przywrócenia");
            }
            else
            {
                DeleteKey(out _);
                int code = RunReg($"import \"{BeforeFile}\"", out string o);
                string again = Path.Combine(_dir, $"reg-{_label}-prawdziwy-po-przywroceniu-{_stamp}.reg");
                bool same = code == 0 && Export(again, out _) && SameBytes(BeforeFile, again);
                EndOk = same;
                ModLog.Line("PREFS-END", same
                    ? $"tryb przywroc: klucz przywrócony z {BeforeFile} i zgodny bajt po bajcie z eksportem z początku (sprawdzone z procesu gry)"
                    : $"tryb przywroc: przywrócenie NIE zgodne (import kod {code}); porównaj {BeforeFile} z {again}");
            }
        }
        else if (!File.Exists(BeforeMarker))
        {
            EndOk = false;
            ModLog.Line("PREFS-END", "tryb przywroc: brak kopii z początku testu; ustawień gry nie ruszam, stan po teście jest w kopii wyżej");
        }
        else
        {
            bool gone = DeleteKey(out string note);
            EndOk = gone;
            ModLog.Line("PREFS-END", gone
                ? "tryb przywroc: przed testem klucza nie było i po teście też go nie ma (sprawdzone z procesu gry)"
                : $"tryb przywroc: klucza NIE dało się skasować: {note}");
        }

        ModLog.Line("PREFS-END", "proces gry kończy się sam, zanim Unity cokolwiek dopisze przy zamykaniu (tylko tryb testowy)");
        ModLog.Close();
        try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch { }
    }
}
