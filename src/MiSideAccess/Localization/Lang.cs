using System.Text;

namespace MiSideAccess.Localization;

public static partial class Lang
{
    public const string Pl = "pl";
    public const string En = "en";

    public const string CoreTable = "core";

    public const string HiddenTable = "hidden";

    private static readonly object Gate = new();

    public static string Code { get; private set; } = Pl;

    public static string PluralRule { get; private set; } = Pl;

    public static string Decimal { get; private set; } = ",";

    public static string DisplayName { get; private set; } = Pl;

    public static bool IsPolish => Code == Pl;

    public static string UserDir { get; set; }

    public static Action<string, string> LogLine = static (_, _) => { };

    private static readonly Dictionary<string, Dictionary<string, string>> Loaded = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, string> FormsRule = new(StringComparer.Ordinal);

    private static readonly HashSet<(string Code, string Table, string Key)> MissingLogged = new();

    private static readonly List<(string Name, IReadOnlyDictionary<string, string> Polish)> Registry = new();

    private static string _packDir;
    private static string _legacyFile;

    public static void Activate(string code)
    {
        code = string.IsNullOrWhiteSpace(code) ? Pl : code.Trim();
        if (code.Equals(Pl, StringComparison.OrdinalIgnoreCase)) code = Pl;
        else if (code.Equals(En, StringComparison.OrdinalIgnoreCase)) code = En;

        string rule, dec, name = code;
        if (code == Pl) { rule = Pl; dec = ","; }
        else if (code == En) { rule = En; dec = "."; }
        else
        {
            var meta = ReadMeta(code);
            string r = null, d = null, n = null;
            meta?.TryGetValue("plural", out r);
            meta?.TryGetValue("decimal", out d);
            meta?.TryGetValue("name", out n);
            rule = KnownRule(r) ?? KnownRule(code) ?? En;
            dec = string.IsNullOrEmpty(d) ? DefaultDecimal(rule) : d;
            if (!string.IsNullOrWhiteSpace(n)) name = n.Trim();
        }

        string packDir = null, legacy = null;
        if (!string.IsNullOrEmpty(UserDir))
        {
            try
            {
                string p = Path.Combine(UserDir, code);
                if (Directory.Exists(p)) packDir = p;
                string l = Path.Combine(UserDir, code + ".txt");
                if (File.Exists(l)) legacy = l;
            }
            catch { }
        }

        lock (Gate)
        {
            Code = code;
            PluralRule = rule;
            Decimal = dec;
            DisplayName = name;
            _packDir = packDir;
            _legacyFile = legacy;
            Loaded.Clear();
            FormsRule.Clear();
        }
    }

    public static bool PackExists(string code)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrEmpty(UserDir)) return false;
        try
        {
            code = code.Trim();
            return Directory.Exists(Path.Combine(UserDir, code)) || File.Exists(Path.Combine(UserDir, code + ".txt"));
        }
        catch { return false; }
    }

    public static string FromGameLanguage(string gameFolder)
    {
        if (string.IsNullOrWhiteSpace(gameFolder)) return null;
        string g = gameFolder.Trim();
        if (g.Equals("Polish", StringComparison.OrdinalIgnoreCase)) return Pl;
        if (g.Equals("English", StringComparison.OrdinalIgnoreCase)) return En;
        return PackForGameLanguage(g) ?? En;
    }

    public static string PackForGameLanguage(string gameFolder)
    {
        if (string.IsNullOrWhiteSpace(gameFolder) || string.IsNullOrEmpty(UserDir)) return null;
        try
        {
            if (!Directory.Exists(UserDir)) return null;
            foreach (string dir in Directory.GetDirectories(UserDir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                string code = Path.GetFileName(dir);
                var meta = ReadMeta(code);
                if (meta == null || !meta.TryGetValue("game", out string games)) continue;
                foreach (string g in games.Split(','))
                    if (g.Trim().Equals(gameFolder.Trim(), StringComparison.OrdinalIgnoreCase)) return code;
            }
        }
        catch (Exception ex) { LogLine("WARN", $"Nie udało się przejrzeć pakietów języków w {UserDir}: {ex.Message}"); }
        return null;
    }

    private static Dictionary<string, string> ReadMeta(string code)
    {
        if (string.IsNullOrEmpty(UserDir) || string.IsNullOrWhiteSpace(code)) return null;
        string path = Path.Combine(UserDir, code.Trim(), "meta.txt");
        try { return File.Exists(path) ? ReadFile(path, quiet: true) : null; }
        catch { return null; }
    }

    public static string Lookup(string table, string key, IReadOnlyDictionary<string, string> polish) =>
        TryLookup(table, key, polish, out string value) ? value : null;

    public static bool TryLookup(string table, string key, IReadOnlyDictionary<string, string> polish, out string value)
    {
        value = null;
        if (key == null) return false;
        var over = Overrides(table);
        if (over != null && over.TryGetValue(key, out value)) return true;
        if (polish != null && polish.TryGetValue(key, out value))
        {
            if (Code != Pl) NoteMissing(table, key);
            return true;
        }
        value = null;
        return false;
    }

    internal static HashSet<string> TranslationsOf(string polish)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(polish)) return found;
        List<(string Name, IReadOnlyDictionary<string, string> Polish)> tables;
        lock (Gate) tables = Registry.ToList();
        foreach (var (name, pl) in tables)
        {
            var over = Overrides(name);
            if (over == null) continue;
            foreach (var kv in pl.ToList())
            {
                if (kv.Value == null || !over.TryGetValue(kv.Key, out string now)) continue;
                if (kv.Value == polish) { found.Add(now); continue; }
                if (kv.Value.IndexOf('|') < 0) continue;
                string[] a = kv.Value.Split('|'), b = now.Split('|');
                for (int i = 0; i < a.Length && i < b.Length; i++) if (a[i] == polish) found.Add(b[i]);
            }
        }
        return found;
    }

    public static bool Contains(string table, string key, IReadOnlyDictionary<string, string> polish)
    {
        if (key == null) return false;
        var over = Overrides(table);
        return (over != null && over.ContainsKey(key)) || (polish != null && polish.ContainsKey(key));
    }

    private static Dictionary<string, string> Overrides(string table)
    {
        table ??= string.Empty;
        lock (Gate)
        {
            if (Loaded.TryGetValue(table, out var ready)) return ready;
        }

        string code, rule, packDir, legacy;
        lock (Gate) { code = Code; rule = PluralRule; packDir = _packDir; legacy = _legacyFile; }

        var merged = new Dictionary<string, string>(StringComparer.Ordinal);
        var rules = new List<(string Value, string Rule)>();
        void Add(Dictionary<string, string> d, string r)
        {
            if (d == null) return;
            foreach (var kv in d)
            {
                merged[kv.Key] = kv.Value;
                if (kv.Value.IndexOf('|') >= 0) rules.Add((kv.Value, r));
            }
        }

        if (code != Pl) Add(ReadEmbedded(En, table), En);
        if (legacy != null && table == CoreTable) Add(ReadFile(legacy), rule);
        if (packDir != null)
        {
            string path = Path.Combine(packDir, table + ".txt");
            bool exists = false;
            try { exists = File.Exists(path); } catch { }
            if (exists) Add(ReadFile(path), rule);
        }

        var result = merged.Count == 0 ? null : merged;
        lock (Gate)
        {
            if (code != Code) return result;
            if (Loaded.TryGetValue(table, out var other)) return other;
            Loaded[table] = result;
            foreach (var (v, r) in rules) FormsRule[v] = r;
        }
        return result;
    }

    private static void NoteMissing(string table, string key)
    {
        bool first;
        string code;
        lock (Gate)
        {
            code = Code;
            first = MissingLogged.Add((code, table, key));
        }
        if (first) LogLine("LANG-MISSING", $"{code} {table} {key}");
    }

    public static string ResourceName(string lang, string table) => $"MiSideAccess.lang.{lang}.{table}.txt";

    public static Dictionary<string, string> ReadEmbedded(string lang, string table)
    {
        try
        {
            using var s = typeof(Lang).Assembly.GetManifestResourceStream(ResourceName(lang, table));
            if (s == null) return null;
            using var r = new StreamReader(s, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
            return Parse(r, $"wbudowany {lang}/{table}");
        }
        catch (Exception ex)
        {
            LogLine("WARN", $"Nie udało się przeczytać wbudowanych tekstów {lang}/{table}: {ex.Message}");
            return null;
        }
    }

    private static Dictionary<string, string> ReadFile(string path, bool quiet = false)
    {
        try
        {
            using var r = new StreamReader(path, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
            var d = Parse(r, path);
            if (!quiet) LogLine("LANG-FILE", $"{path}: {d.Count} tekstów");
            return d;
        }
        catch (Exception ex)
        {
            LogLine("WARN", $"Nie udało się przeczytać {path}: {ex.Message}. Zostaje niższa warstwa.");
            return null;
        }
    }

    public static Dictionary<string, string> Parse(TextReader reader, string source)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        int lineNo = 0, skipped = 0;
        var bad = new List<int>();
        string raw;
        while ((raw = reader.ReadLine()) != null)
        {
            lineNo++;
            string line = raw.Trim().TrimStart('﻿');
            if (line.Length == 0 || line[0] == '#') continue;

            int eq = line.IndexOf('=');
            if (eq <= 0)
            {
                skipped++;
                if (bad.Count < 5) bad.Add(lineNo);
                continue;
            }

            string key = line[..eq].Trim();
            string value = line[(eq + 1)..].Trim();
            if (value.Length >= 2 && value[0] == '"' && value[^1] == '"') value = Unescape(value[1..^1]);
            else if (value.Length == 0) continue;
            else value = Unescape(value);
            values[key] = value;
        }
        if (skipped > 0)
            LogLine("LANG-FILE", $"{source}: pominięto wiersze bez „klucz = tekst”: {skipped} (wiersz {string.Join(", ", bad)}{(skipped > bad.Count ? ", …" : string.Empty)})");
        return values;
    }

    private static string Unescape(string s)
    {
        if (s.IndexOf('\\') < 0) return s;
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                char next = s[i + 1];
                if (next == 'n') { sb.Append('\n'); i++; continue; }
                if (next == '\\') { sb.Append('\\'); i++; continue; }
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static string FormatValue(string value)
    {
        string e = (value ?? string.Empty).Replace("\\", "\\\\").Replace("\r", string.Empty).Replace("\n", "\\n");
        bool quote = e.Length == 0 || char.IsWhiteSpace(e[0]) || char.IsWhiteSpace(e[^1]) || e[0] == '"' || e[^1] == '"';
        return quote ? "\"" + e + "\"" : e;
    }

    private static readonly Dictionary<string, Dictionary<string, string>> InlineTables = new(StringComparer.Ordinal);

    private static readonly HashSet<(string Table, string Key)> InlineConflictLogged = new();

    private static readonly List<(string Name, Action Fill)> InlineFillers = new();

    private static Dictionary<string, string> InlineTableLocked(string table)
    {
        if (!InlineTables.TryGetValue(table, out var t))
        {
            t = new Dictionary<string, string>(StringComparer.Ordinal);
            InlineTables[table] = t;
        }
        return t;
    }

    public static TextRef Inline(string table, string key, string polish)
    {
        if (string.IsNullOrEmpty(table) || string.IsNullOrEmpty(key) || polish == null) return null;
        string was;
        bool first = false;
        lock (Gate)
        {
            var t = InlineTableLocked(table);
            if (!t.TryGetValue(key, out was)) t[key] = polish;
            else if (!string.Equals(was, polish, StringComparison.Ordinal)) first = InlineConflictLogged.Add((table, key));
        }
        if (was != null && !string.Equals(was, polish, StringComparison.Ordinal))
        {
            if (first) LogLine("WARN", $"Tekst z kodu {table}/{key} zgłoszony drugi raz z innym tekstem; ten drugi zostaje bez tłumaczenia.");
            return null;
        }
        return new TextRef(table, key, polish);
    }

    public static TextRef Ref(string table, string key, IReadOnlyDictionary<string, string> polish) =>
        !string.IsNullOrEmpty(table) && key != null && polish != null && polish.TryGetValue(key, out string v) && v != null
            ? new TextRef(table, key, v)
            : null;

    public static string Text(TextRef r, string current)
    {
        if (r == null || current == null || !string.Equals(current, r.Polish, StringComparison.Ordinal)) return current;
        var over = Overrides(r.Table);
        if (over != null && over.TryGetValue(r.Key, out string value)) return value;
        if (Code != Pl) NoteMissing(r.Table, r.Key);
        return current;
    }

    public static IReadOnlyDictionary<string, string> InlineTable(string table)
    {
        lock (Gate) return InlineTableLocked(table ?? string.Empty);
    }

    public static void RegisterInline(string table, Action fill)
    {
        if (string.IsNullOrEmpty(table)) return;
        Register(table, InlineTable(table));
        if (fill == null) return;
        lock (Gate)
        {
            if (InlineFillers.FindIndex(x => x.Name == table) < 0) InlineFillers.Add((table, fill));
        }
    }

    public static void RegisterLazy(string table, Func<IReadOnlyDictionary<string, string>> polish)
    {
        if (string.IsNullOrEmpty(table) || polish == null) return;
        Register(table, new LazyTable(polish));
    }

    private sealed class LazyTable : IReadOnlyDictionary<string, string>
    {
        private readonly Lazy<IReadOnlyDictionary<string, string>> _d;
        public LazyTable(Func<IReadOnlyDictionary<string, string>> f) =>
            _d = new Lazy<IReadOnlyDictionary<string, string>>(() => f() ?? new Dictionary<string, string>());
        public string this[string key] => _d.Value[key];
        public IEnumerable<string> Keys => _d.Value.Keys;
        public IEnumerable<string> Values => _d.Value.Values;
        public int Count => _d.Value.Count;
        public bool ContainsKey(string key) => _d.Value.ContainsKey(key);
        public bool TryGetValue(string key, out string value) => _d.Value.TryGetValue(key, out value);
        public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => _d.Value.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static void FillInlineTables()
    {
        List<(string Name, Action Fill)> fillers;
        lock (Gate) fillers = InlineFillers.ToList();
        foreach (var (name, fill) in fillers)
        {
            try { fill(); }
            catch (Exception ex) { LogLine("WARN", $"Szablon tabeli „{name}”: nie udało się zbudować słownika ({ex.GetType().Name}: {ex.Message}); plik będzie niepełny."); }
        }
    }

    public static void Register(string table, IReadOnlyDictionary<string, string> polish)
    {
        if (string.IsNullOrEmpty(table) || polish == null) return;
        lock (Gate)
        {
            int i = Registry.FindIndex(x => x.Name == table);
            if (i >= 0)
            {
                if (!ReferenceEquals(Registry[i].Polish, polish))
                    LogLine("WARN", $"Tabela tekstów „{table}” zgłoszona drugi raz z innym słownikiem; zostaje pierwszy.");
                return;
            }
            Registry.Add((table, polish));
        }
    }

    public static IReadOnlyList<string> TableNames
    {
        get { lock (Gate) return Registry.Select(x => x.Name).ToList(); }
    }

    public static int ExportTemplates(string dir)
    {
        FillInlineTables();
        List<(string Name, IReadOnlyDictionary<string, string> Polish)> tables;
        lock (Gate) tables = Registry.ToList();
        Directory.CreateDirectory(dir);
        int files = 0;
        foreach (var (name, polish) in tables)
        {
            var en = ReadEmbedded(En, name);
            var header = new[]
            {
                $"# MiSide Access: szablon tłumaczenia, tabela „{name}” / translation template, table \"{name}\".",
                "# UWAGA: plik zawiera teksty z całej gry, także z jej dalszych części (spoilery).",
                "# WARNING: this file contains text from the whole game, including late parts (spoilers).",
                "# Format: klucz = tekst / key = text. # to komentarz / comment. \"Cudzysłów\" zachowuje spacje na brzegach / \"quotes\" keep edge spaces; \\n = nowy wiersz / new line.",
                "# Polski tekst jest wartością, angielski (gdy jest) stoi nad nim jako „# en: …”. / The Polish text is the value; English, when present, is the \"# en: ...\" line above it.",
                "# Pakiet / pack: UserData\\MiSideAccess\\lang\\<kod>\\<tabela>.txt + meta.txt (name, game, plural, decimal).",
            };
            WriteTable(Path.Combine(dir, name + ".txt"), header, polish, en);
            files++;
        }
        return files;
    }

    public static void WriteTable(string path, IEnumerable<string> header, IReadOnlyDictionary<string, string> polish, IReadOnlyDictionary<string, string> english)
    {
        var sb = new StringBuilder();
        foreach (string h in header) sb.AppendLine(h);
        string section = null;
        foreach (var pair in polish)
        {
            string prefix = pair.Key.Split('.')[0];
            if (prefix != section)
            {
                section = prefix;
                sb.AppendLine();
                sb.AppendLine($"# --- {section} ---");
            }
            if (english != null && english.TryGetValue(pair.Key, out string e)) sb.AppendLine("# en: " + FormatValue(e));
            sb.AppendLine($"{pair.Key} = {FormatValue(pair.Value)}");
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static readonly string[] Rules = { "pl", "en", "ru", "uk", "cs", "sk", "fr", "de", "es", "it", "pt" };

    public static string KnownRule(string rule)
    {
        if (string.IsNullOrWhiteSpace(rule)) return null;
        string r = rule.Trim().ToLowerInvariant();
        return Array.IndexOf(Rules, r) >= 0 ? r : null;
    }

    public static int PluralFormCount(string rule) => rule is "pl" or "ru" or "uk" or "cs" or "sk" ? 3 : 2;

    public static int PluralIndex(int n, string rule)
    {
        int a = Math.Abs(n), m10 = a % 10, m100 = a % 100;
        switch (rule)
        {
            case "pl":
                return n == 1 ? 0 : m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14) ? 1 : 2;
            case "ru":
            case "uk":
                return m10 == 1 && m100 != 11 ? 0 : m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14) ? 1 : 2;
            case "cs":
            case "sk":
                return a == 1 ? 0 : a >= 2 && a <= 4 ? 1 : 2;
            case "fr":
                return a <= 1 ? 0 : 1;
            default:
                return n == 1 ? 0 : 1;
        }
    }

    public static string RuleOf(string forms)
    {
        if (forms == null) return Pl;
        lock (Gate) return FormsRule.TryGetValue(forms, out string r) ? r : Pl;
    }

    public static string Plural(int n, string forms) => Plural(n, forms, RuleOf(forms));

    public static string Plural(int n, string forms, string rule)
    {
        if (string.IsNullOrEmpty(forms)) return string.Empty;
        string[] f = forms.Split('|');
        rule = KnownRule(rule) ?? En;
        if (f.Length < PluralFormCount(rule)) return f[0];
        return f[PluralIndex(n, rule)];
    }

    public static string Count(int n, string forms) => $"{n} {Plural(n, forms)}";

    public static bool HasAllForms(string forms) =>
        !string.IsNullOrEmpty(forms) && forms.Split('|').Length >= PluralFormCount(RuleOf(forms));

    private static string DefaultDecimal(string rule) => rule == En ? "." : ",";

    private static readonly string[] KeepCapital = { "I", "Mita" };

    public static string LowerFirst(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        if (!IsPolish)
        {
            int n = 0;
            while (n < s.Length && char.IsLetter(s[n])) n++;
            if ((n > 1 && char.IsUpper(s[1])) || Array.IndexOf(KeepCapital, s.Substring(0, n)) >= 0) return s;
        }
        return char.ToLowerInvariant(s[0]) + s.Substring(1);
    }

    public static string Lower(string s) => IsPolish ? s?.ToLowerInvariant() : LowerFirst(s);

    public static string Num(string invariantNumber) => invariantNumber?.Replace(".", Decimal);
}

public sealed class TextRef
{
    public string Table { get; }
    public string Key { get; }

    public string Polish { get; }

    internal TextRef(string table, string key, string polish)
    {
        Table = table;
        Key = key;
        Polish = polish;
    }

    public override string ToString() => Table + "/" + Key;
}
