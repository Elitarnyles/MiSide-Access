using MiSideAccess.Diagnostics;
using MiSideAccess.Localization;

namespace MiSideAccess.A11y;

public static class History
{
    private const int Limit = 50;

    private static readonly List<string> Entries = new();

    private static int _cursor = -1;

    public static int Count => Entries.Count;

    public static void Add(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();

        if (Entries.Count > 0 && Entries[^1] == text) { _cursor = -1; return; }

        Entries.Add(text);
        if (Entries.Count > Limit) Entries.RemoveAt(0);
        _cursor = -1;
        if (Speech.TestSink) ModLog.Line("HIST", text);
        else ModLog.Verbose("HISTORY", text);
    }

    public static IReadOnlyList<string> All() => Entries.ToArray();

    public static void Previous()
    {
        if (Entries.Count == 0) { Speak(Strings.T("msg.history_empty")); return; }

        string edge = null;
        if (_cursor < 0) _cursor = Entries.Count - 1;
        else if (_cursor == 0) edge = Strings.T("msg.history_start");
        else _cursor--;

        SpeakEntry(edge);
    }

    public static void Next()
    {
        if (Entries.Count == 0) { Speak(Strings.T("msg.history_empty")); return; }

        string edge = null;
        if (_cursor < 0 || _cursor >= Entries.Count - 1)
        {
            _cursor = Entries.Count - 1;
            edge = Strings.T("msg.history_end");
        }
        else _cursor++;

        SpeakEntry(edge);
    }

    public static void First()
    {
        if (Entries.Count == 0) { Speak(Strings.T("msg.history_empty")); return; }
        _cursor = 0;
        SpeakEntry(null);
    }

    public static void Last()
    {
        if (Entries.Count == 0) { Speak(Strings.T("msg.history_empty")); return; }
        _cursor = Entries.Count - 1;
        SpeakEntry(null);
    }

    private static void SpeakEntry(string edge)
    {
        string text = Entries[_cursor] + ", " + Strings.T("state.position", _cursor + 1, Entries.Count);
        if (edge != null) text = edge + " " + text;
        Speak(text);
    }

    private static void Speak(string text) => Speech.SayVerbatim(text, "history");
}
