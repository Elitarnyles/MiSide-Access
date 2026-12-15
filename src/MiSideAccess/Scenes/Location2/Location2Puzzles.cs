using Il2Cpp;
using MiSideAccess.Game;
using MiSideAccess.UI;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.Scenes.Location2;

internal sealed class NeedListPuzzle : IPuzzle
{
    private readonly Location2Profile _p;
    public NeedListPuzzle(Location2Profile p) { _p = p; }

    public string Id => "lista";

    private const string Root = Location2Profile.Table + "/Canvas3D";

    public bool Active => _p.Active(Root + "/Text Need");

    private string ItemText(int i)
    {
        var go = _p.Go(Root + "/Text Need/Thing " + i);
        var t = go?.GetComponent<Text>();
        return t == null ? null : Location2Profile.TextOf(t);
    }

    private bool Struck(int i) => _p.Active(Root + "/Line " + i);

    public string Text()
    {
        var head = _p.Go(Root + "/Text Need")?.GetComponent<Text>();
        string h = head == null ? null : Location2Profile.TextOf(head);
        var items = new List<string>();
        for (int i = 3; i >= 1; i--)
        {
            string s = ItemText(i);
            if (!string.IsNullOrEmpty(s)) items.Add(s);
        }
        return (h ?? string.Empty).TrimEnd(':', '.') + ": " + string.Join(", ", items) + ".";
    }

    public IReadOnlyList<(string Key, string State)> Snapshot()
    {
        var list = new List<(string, string)>();
        for (int i = 3; i >= 1; i--) list.Add(("thing" + i, Struck(i) ? "skreślone" : "jest"));
        return list;
    }

    public List<string> Diff(IReadOnlyList<(string Key, string State)> before, IReadOnlyList<(string Key, string State)> after)
    {
        var res = new List<string>();
        var struck = new List<string>();
        foreach (var (k, s) in after)
        {
            var b = before.FirstOrDefault(x => x.Key == k);
            if (s == "skreślone" && b.State == "jest")
            {
                int i = k[^1] - '0';
                struck.Add(ItemText(i) ?? k);
            }
        }
        if (struck.Count > 0) res.Add(Location2Strings.F("r.struck", string.Join(", ", struck)));
        return res;
    }

    public string Describe()
    {
        var head = _p.Go(Root + "/Text Need")?.GetComponent<Text>();
        string h = head == null ? null : Location2Profile.TextOf(head);
        var items = new List<string>();
        for (int i = 3; i >= 1; i--)
        {
            string s = ItemText(i);
            if (string.IsNullOrEmpty(s)) continue;
            items.Add(Struck(i) ? s + " (" + Location2Strings.Get("text.struck") + ")" : s);
        }
        return (h ?? string.Empty).TrimEnd(':', '.') + ": " + string.Join(", ", items) + ".";
    }
}

internal sealed class ScannerPuzzle : IPuzzle
{
    private readonly Location2Profile _p;
    public ScannerPuzzle(Location2Profile p) { _p = p; }

    public string Id => "skaner";

    private const string Root = "Quests/Quest 1 Start/GiveItems";
    private static readonly (string Child, string Name)[] Parts = { ("Spoon", "spoon"), ("Pencil", "pencil"), ("Scrunchy", "scrunchy") };

    public bool Active => _p.Active(Root);

    private string State(string child)
    {
        var go = _p.Go(Root + "/" + child);
        if (go == null) return "leży";
        try
        {
            var oi = go.GetComponent<ObjectInteractive>();
            if (oi != null && oi.active && go.activeInHierarchy) return "gotowy";
        }
        catch { }
        return "pusty";
    }

    private bool Green => _p.Active("Quests/Quest 1 Start/Interactive Scanned Good");

    public IReadOnlyList<(string Key, string State)> Snapshot()
    {
        var list = new List<(string, string)>();
        foreach (var (c, _) in Parts) list.Add((c, State(c)));
        list.Add(("green", Green ? "tak" : "nie"));
        return list;
    }

    public List<string> Diff(IReadOnlyList<(string Key, string State)> before, IReadOnlyList<(string Key, string State)> after)
    {
        var res = new List<string>();
        foreach (var (c, n) in Parts)
        {
            var b = before.FirstOrDefault(x => x.Key == c).State;
            var a = after.FirstOrDefault(x => x.Key == c).State;
            if (a == "leży" && b != null && b != "leży")
            {
                string name = Location2Strings.Get("n." + n);
                res.Add(Location2Strings.F("r.placed", char.ToUpperInvariant(name[0]) + name.Substring(1)));
            }
        }
        var gb = before.FirstOrDefault(x => x.Key == "green").State;
        var ga = after.FirstOrDefault(x => x.Key == "green").State;
        if (ga == "tak" && gb == "nie") res.Add(Location2Strings.Get("r.scanner_green"));
        return res;
    }

    public string Describe()
    {
        if (!Active) return Location2Strings.Get("d.scanner_none");
        var items = new List<string>();
        foreach (var (c, n) in Parts)
        {
            string name = Location2Strings.Get("n." + n);
            switch (State(c))
            {
                case "leży": items.Add(Location2Strings.F("d.outline_placed", name)); break;
                case "gotowy": items.Add(Location2Strings.F("d.outline_ready", name)); break;
                default: items.Add(Location2Strings.F("d.outline_empty", name)); break;
            }
        }
        string s = Location2Strings.F("d.scanner_outlines", string.Join(", ", items));
        if (Green) s += " " + Location2Strings.Get("d.scanner_green");
        return s;
    }
}

internal sealed class SocketsPuzzle : IPuzzle
{
    private readonly Location2Profile _p;
    public SocketsPuzzle(Location2Profile p) { _p = p; }

    public string Id => "gniazda";

    private bool Full(int i) => _p.Active("Acts/Act 2") && !_p.Exists("Acts/Act 2/BataryAdded/InteractiveBatary " + i);
    private bool Blink(int i) => _p.Active(Location2Profile.Table + "/BlockBatary " + i + "/Audio Error");

    public bool Active
    {
        get
        {
            if (!_p.Active("Acts/Act 2")) return false;
            for (int i = 1; i <= 4; i++) if (Blink(i) || Full(i)) return true;
            return _p.Active(Location2Profile.ScreenCanvas + "/LocationReq") || _p.Active(Location2Profile.ScreenCanvas + "/LocationReadyWait");
        }
    }

    public string SocketState(int i)
    {
        if (Full(i)) return Location2Strings.F("d.socket_full", i);
        if (Blink(i)) return Location2Strings.F("d.socket_blink", i);
        return Location2Strings.F("d.socket_plain", i);
    }

    public IReadOnlyList<(string Key, string State)> Snapshot()
    {
        var list = new List<(string, string)>();
        for (int i = 1; i <= 4; i++) list.Add(("socket" + i, Full(i) ? "pełne" : Blink(i) ? "miga" : "puste"));
        return list;
    }

    public List<string> Diff(IReadOnlyList<(string Key, string State)> before, IReadOnlyList<(string Key, string State)> after)
    {
        var res = new List<string>();
        for (int i = 1; i <= 4; i++)
        {
            var b = before.FirstOrDefault(x => x.Key == "socket" + i).State;
            var a = after.FirstOrDefault(x => x.Key == "socket" + i).State;
            if (a == "pełne" && b != null && b != "pełne") res.Add(Location2Strings.F("r.socket_full", i));
        }
        return res;
    }

    public string Describe()
    {
        var parts = new List<string>();
        for (int i = 1; i <= 4; i++) parts.Add(SocketState(i));
        return Location2Strings.F("d.sockets", string.Join("; ", parts));
    }
}
