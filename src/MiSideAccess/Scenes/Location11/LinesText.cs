#if FULL
using V2 = System.Numerics.Vector2;

namespace MiSideAccess.Scenes.Location11;

internal static class LinesText
{
    private static string S(string key) => Location11Strings.Get(key) ?? key;
    private static string F(string key, params object[] a) => Location11Strings.F(key, a);

    public static string Nums(IEnumerable<int> idx) => string.Join(", ", idx.Select(i => (i + 1).ToString()));

    public static string Orientation(V2 a, V2 b)
    {
        var d = b - a;
        if (Math.Abs(d.X) > 2f * Math.Abs(d.Y)) return S("ln.o_h");
        if (Math.Abs(d.Y) > 2f * Math.Abs(d.X)) return S("ln.o_v");
        return S("ln.o_d");
    }

    private static string Span(int a, int b, string one, string two, string many)
    {
        if (a == b) return F(one, a + 1);
        if (Math.Abs(a - b) == 1) return F(two, Math.Min(a, b) + 1, Math.Max(a, b) + 1);
        return F(many, Math.Min(a, b) + 1, Math.Max(a, b) + 1);
    }

    public static string Block(LinesGrid g, V2 a, V2 b)
    {
        var cells = g.CellsOf(a, b).ToList();
        if (cells.Count == 0) return Orientation(a, b);
        int c0 = cells.Min(x => x.C), c1 = cells.Max(x => x.C), r0 = cells.Min(x => x.R), r1 = cells.Max(x => x.R);
        string o = Orientation(a, b);
        if ((r0 == r1 || c0 == c1) && o == S("ln.o_d")) o = Slope(a, b);
        if (r0 == r1) return F("ln.b_row", o, r0 + 1, Span(c0, c1, "ln.cols1", "ln.cols2", "ln.colsN"));
        if (c0 == c1) return F("ln.b_col", o, c0 + 1, Span(r0, r1, "ln.rows1", "ln.rows2", "ln.rowsN"));
        var ca = g.CellOf(Clip(a)); var cb = g.CellOf(Clip(b));
        if (cb.C < ca.C) (ca, cb) = (cb, ca);
        return F("ln.b_diag", o, ca.C + 1, ca.R + 1, cb.C + 1, cb.R + 1);
    }

    public static string Slope(V2 a, V2 b)
    {
        var d = b - a;
        return S(d.X * d.Y < 0f ? "ln.o_d_down" : "ln.o_d_up");
    }

    private static V2 Clip(V2 p) => new(Math.Clamp(p.X, -LinesGrid.Half, LinesGrid.Half), Math.Clamp(p.Y, -LinesGrid.Half, LinesGrid.Half));

    public static string Blocks(LinesBoard b, LinesGrid g)
    {
        if (b.Blocks.Length == 0) return S("ln.no_blocks");
        return F("ln.blocks", b.Blocks.Length, string.Join("; ", b.Blocks.Select(x => Block(g, x.A, x.B))));
    }

    public static string Next(LinesBoard b, IReadOnlyList<int> path)
    {
        var next = b.Continuations(path);
        return next.Count == 0 ? S("ln.next_none") : F("ln.next", Nums(next));
    }

    public static string Point(LinesBoard b, int i, IReadOnlyList<int> path, bool lineOn, bool crossHint)
    {
        bool inLine = lineOn && path != null && path.Contains(i);
        bool end = inLine && path[path.Count - 1] == i;
        var parts = new List<string>();
        string head = F("ln.p", i + 1);
        if (i == 0) head += S("ln.p_start");
        if (end) head += S("ln.p_end");
        else if (inLine) head += S("ln.p_in");
        parts.Add(head + ".");
        if (end)
        {
            parts.Add(Next(b, path));
            return string.Join(" ", parts);
        }
        if (lineOn && !inLine && crossHint && path != null && path.Count > 0)
        {
            var m = b.Check(path, i, out int over);
            parts.Add(m switch
            {
                LinesBoard.Move.Free => S("ln.hint_free"),
                LinesBoard.Move.Block => S("ln.hint_cross"),
                LinesBoard.Move.Self => S("ln.hint_self"),
                LinesBoard.Move.Passes => F("ln.hint_pass", over + 1),
                _ => string.Empty,
            });
        }
        var direct = b.Direct(i);
        parts.Add(direct.Count == 0 ? S("ln.direct_none") : F("ln.direct", Nums(direct)));
        return string.Join(" ", parts.Where(x => !string.IsNullOrEmpty(x)));
    }

    public static string Cell(LinesBoard b, LinesGrid g, int c, int r, IReadOnlyList<int> path, bool lineOn, bool crossHint)
    {
        string content = null;
        for (int i = 0; i < b.Count; i++)
            if (g.CellOf(b.P[i]) == (c, r)) { content = Point(b, i, path, lineOn, crossHint); break; }
        var blocks = b.Blocks.Where(x => g.CellsOf(x.A, x.B).Contains((c, r))).ToList();
        bool line = false;
        if (lineOn && path != null)
            for (int k = 1; k < path.Count && !line; k++)
                if (g.CellsOf(b.P[path[k - 1]], b.P[path[k]]).Contains((c, r))) line = true;
        string extra = blocks.Count switch
        {
            0 => null,
            1 => F("ln.c_block", Orientation(blocks[0].A, blocks[0].B)),
            _ => S("ln.c_blocks"),
        };
        if (content == null)
        {
            if (extra != null && line) content = extra + " " + S("ln.c_line");
            else if (extra != null) content = extra;
            else if (line) content = S("ln.c_line");
            else content = S("ln.c_empty");
        }
        else if (extra != null) content += " " + S("ln.c_also_block");
        return content + " " + F("ln.cell", c + 1, r + 1);
    }

    public static string Level(LinesBoard b, LinesGrid g, int level, int levels, bool rule, bool auto, bool autoKey = true)
    {
        if (auto) return F("ln.level_auto", level + 1, levels, b.Count);
        string head = rule ? F(autoKey ? "ln.level" : "ln.level_noauto", level + 1, levels, b.Count, g.N) : F("ln.level_next", level + 1, levels, b.Count);
        return head + " " + Blocks(b, g);
    }

    public static string Board(LinesBoard b, LinesGrid g, int level, int levels, IReadOnlyList<int> path, bool lineOn)
    {
        var pts = new List<string>();
        for (int i = 0; i < b.Count; i++)
        {
            var (c, r) = g.CellOf(b.P[i]);
            pts.Add(F("ln.board_point", i + 1, c + 1, r + 1));
        }
        string line = lineOn && path != null && path.Count > 0
            ? (path.Count == 1 ? S("ln.board_line_start") : F("ln.board_line", Nums(path)))
            : S("ln.board_no_line");
        return F("ln.board", level + 1, levels, g.N, string.Join("; ", pts)) + " " + Blocks(b, g) + " " + line;
    }

    public static string Status(LinesBoard b, int level, int levels, IReadOnlyList<int> path, bool lineOn)
    {
        int inLine = lineOn && path != null ? path.Count : 0;
        string tail = lineOn && path != null && path.Count > 0 ? F("ln.f4_end", path[path.Count - 1] + 1) : S("ln.f4_off");
        return F("ln.f4", level + 1, levels, inLine, b.Count, tail);
    }
}
#endif
