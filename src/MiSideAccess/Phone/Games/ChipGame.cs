using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone.Games;

public static class ChipGame
{
    private static int _row, _col;
    private static int _tile = -1;
    private static bool _cursorPlaced;

    private static readonly int[,] Grid = new int[4, 4];
    private static readonly float[] RowY = new float[4];
    private static readonly float[] ColX = new float[4];
    private static bool _gridOk;

    private enum Dir { Left, Right, Up, Down }

    public static void Reset()
    {
        _row = _col = 0;
        _tile = -1;
        _cursorPlaced = false;
        _gridOk = false;
    }

    private static TamagotchiGame_Chip Game
    {
        get
        {
            var mg = PhoneState.Minigame;
            if (mg == null) return null;
            try { return mg.GetComponent<TamagotchiGame_Chip>(); } catch { return null; }
        }
    }

    private static GameObject[] Tiles(TamagotchiGame_Chip c)
    {
        try { return new[] { c.plitaHorizontal, c.plitaVertical, c.plitaAngle1, c.plitaAngle2, c.plitaAngle3, c.plitaAngle4 }; }
        catch { return Array.Empty<GameObject>(); }
    }

    private static bool BuildGrid(TamagotchiGame_Chip c)
    {
        _gridOk = false;
        var cam = PhoneRefs.Camera;
        if (cam == null) return false;
        try
        {
            var cases = c.cases;
            if (cases == null || cases.Length != 16) return false;
            var pts = new List<(int Index, Vector3 Vp)>();
            for (int i = 0; i < 16; i++)
            {
                var go = cases[i]?.obejctCase;
                if (go == null) return false;
                pts.Add((i, cam.WorldToViewportPoint(go.transform.position)));
            }
            var byX = pts.OrderBy(p => p.Vp.x).ToList();
            for (int col = 0; col < 4; col++)
            {
                var column = byX.Skip(col * 4).Take(4).OrderByDescending(p => p.Vp.y).ToList();
                ColX[col] = column.Average(p => p.Vp.x);
                for (int row = 0; row < 4; row++) Grid[row, col] = column[row].Index;
            }
            for (int row = 0; row < 4; row++)
            {
                float sum = 0;
                for (int col = 0; col < 4; col++) sum += cam.WorldToViewportPoint(cases[Grid[row, col]].obejctCase.transform.position).y;
                RowY[row] = sum / 4f;
            }
            _gridOk = true;
            return true;
        }
        catch (Exception ex)
        {
            ModLog.Verbose("CHIP", "plansza: " + ex.Message);
            return false;
        }
    }

    private static Dir ScreenDir(TamagotchiGame_Chip c, Vector3 axis)
    {
        var cam = PhoneRefs.Camera;
        Vector3 center = c.transform.position;
        try { center = c.cases[Grid[1, 1]].obejctCase.transform.position; } catch { }
        if (cam == null) return Dir.Right;
        var a = cam.WorldToViewportPoint(center);
        var b = cam.WorldToViewportPoint(center + axis * 0.4f);
        float dx = b.x - a.x, dy = b.y - a.y;
        if (Math.Abs(dx) >= Math.Abs(dy)) return dx >= 0 ? Dir.Right : Dir.Left;
        return dy >= 0 ? Dir.Up : Dir.Down;
    }

    private static string DirWord(Dir d) => d switch
    {
        Dir.Left => Strings.T("chip.dir.left"),
        Dir.Right => Strings.T("chip.dir.right"),
        Dir.Up => Strings.T("chip.dir.up"),
        _ => Strings.T("chip.dir.down"),
    };

    public static string TileName(TamagotchiGame_Chip c, GameObject plate)
    {
        if (plate == null) return Strings.T("chip.empty");
        TamagotchiGame_Chip_Plita p = null;
        try { p = plate.GetComponent<TamagotchiGame_Chip_Plita>(); } catch { }
        if (p == null) return Strings.T("phone.obj.unknown");

        var dirs = new List<Dir>();
        try
        {
            if (p.canRight) dirs.Add(ScreenDir(c, Vector3.right));
            if (p.canLeft) dirs.Add(ScreenDir(c, Vector3.left));
            if (p.canUp) dirs.Add(ScreenDir(c, Vector3.forward));
            if (p.canDown) dirs.Add(ScreenDir(c, Vector3.back));
        }
        catch { }
        if (dirs.Count != 2) return Strings.T("phone.obj.unknown");

        bool h0 = dirs[0] is Dir.Left or Dir.Right, h1 = dirs[1] is Dir.Left or Dir.Right;
        if (h0 && h1) return Strings.T("chip.straight_h");
        if (!h0 && !h1) return Strings.T("chip.straight_v");
        Dir hd = h0 ? dirs[0] : dirs[1], vd = h0 ? dirs[1] : dirs[0];
        return Strings.T("chip.arc", DirWord(hd), DirWord(vd));
    }

    private static string CellText(TamagotchiGame_Chip c, int row, int col)
    {
        GameObject plate = null;
        try { plate = c.cases[Grid[row, col]].objectPlita; } catch { }
        return Strings.T("chip.cell", row + 1, col + 1, TileName(c, plate));
    }

    private static (int Row, string Edge) PointOnEdge(TamagotchiGame_Chip c, GameObject point)
    {
        var cam = PhoneRefs.Camera;
        if (cam == null || point == null) return (-1, "?");
        var vp = cam.WorldToViewportPoint(point.transform.position);
        int row = 0;
        float best = float.MaxValue;
        for (int r = 0; r < 4; r++)
        {
            float d = Math.Abs(RowY[r] - vp.y);
            if (d < best) { best = d; row = r; }
        }
        string edge;
        if (vp.x > ColX[3]) edge = Strings.T("chip.edge.right");
        else if (vp.x < ColX[0]) edge = Strings.T("chip.edge.left");
        else if (vp.y > RowY[0]) edge = Strings.T("chip.edge.top");
        else edge = Strings.T("chip.edge.bottom");
        return (row, edge);
    }

    private static string EntryExit(TamagotchiGame_Chip c)
    {
        var (sr, se) = PointOnEdge(c, c.pointStart);
        var (fr, fe) = PointOnEdge(c, c.pointFinish);
        return Strings.T("chip.entry", sr + 1, se) + " " + Strings.T("chip.exit", fr + 1, fe);
    }

    private static string SelectedTile(TamagotchiGame_Chip c)
    {
        try
        {
            var p = c.plitaChange;
            if (p == null) return Strings.T("chip.no_tile");
            return TileName(c, p);
        }
        catch { return Strings.T("chip.no_tile"); }
    }

    private static void PlaceCursor(TamagotchiGame_Chip c)
    {
        if (_cursorPlaced || !_gridOk) return;
        _cursorPlaced = true;
        try
        {
            var cam = PhoneRefs.Camera;
            var vp = cam.WorldToViewportPoint(c.pointStart.transform.position);
            var (row, _) = PointOnEdge(c, c.pointStart);
            _row = Math.Clamp(row, 0, 3);
            _col = vp.x > ColX[3] ? 3 : 0;
        }
        catch { _row = 0; _col = 0; }
    }

    public static void BuildItems(List<PhoneItem> list)
    {
        var c = Game;
        if (c == null) return;
        string g = Strings.T("phone.group.tiles");
        var tiles = Tiles(c);
        for (int i = 0; i < tiles.Length; i++)
        {
            var go = tiles[i];
            if (go == null) continue;
            list.Add(new PhoneItem
            {
                Go = go,
                Kind = PhoneItemKind.Trigger,
                Trigger = go.GetComponent<Trigger_MouseClick>(),
                Name = TileName(c, go),
                Group = g,
                Pos = PhoneText.ScreenPos(go),
            });
        }
    }

    public static string Intro()
    {
        var c = Game;
        if (c == null) return null;
        _tile = -1;
        _cursorPlaced = false;
        if (!BuildGrid(c)) return Strings.T("chip.intro");
        PlaceCursor(c);
        return Strings.T("chip.intro") + " " + EntryExit(c) + " " + CellText(c, _row, _col) + ".";
    }

    public static string Summary()
    {
        var c = Game;
        if (c == null || !BuildGrid(c)) return null;
        return Strings.T("chip.tile_now", SelectedTile(c)) + " " + EntryExit(c);
    }

    public static string Board()
    {
        var c = Game;
        if (c == null || !BuildGrid(c)) return null;
        var rows = new List<string>();
        for (int r = 0; r < 4; r++)
        {
            var cells = new List<string>();
            for (int col = 0; col < 4; col++)
            {
                GameObject plate = null;
                try { plate = c.cases[Grid[r, col]].objectPlita; } catch { }
                cells.Add(TileName(c, plate));
            }
            rows.Add(Strings.T("chip.row", r + 1, string.Join(", ", cells)));
        }
        return string.Join(" ", rows) + " " + EntryExit(c);
    }

    public static string Cursor()
    {
        var c = Game;
        if (c == null || !BuildGrid(c)) return null;
        return CellText(c, _row, _col) + ".";
    }

    public static bool HandleKey()
    {
        var c = Game;
        if (c == null) return false;

        bool up = Keys.Pressed(KeyCode.UpArrow), down = Keys.Pressed(KeyCode.DownArrow);
        bool left = Keys.Pressed(KeyCode.LeftArrow), right = Keys.Pressed(KeyCode.RightArrow);
        bool prev = Keys.Pressed(Keys.ItemPrev), next = Keys.Pressed(Keys.ItemNext);
        bool use = Keys.Pressed(Keys.Use) || Keys.Pressed(KeyCode.KeypadEnter);
        bool read = Keys.Pressed(Keys.ItemRead), describe = Keys.Pressed(Keys.ItemDescribe);
        if (!(up || down || left || right || prev || next || use || read || describe)) return false;

        if (!BuildGrid(c)) return false;
        PlaceCursor(c);

        if (up || down || left || right)
        {
            int dr = up ? -1 : down ? 1 : 0, dc = left ? -1 : right ? 1 : 0;
            int nr = _row + dr, nc = _col + dc;
            if (nr < 0 || nr > 3 || nc < 0 || nc > 3)
            {
                Say(Strings.T("chip.board_edge") + " " + CellText(c, _row, _col) + ".");
                return true;
            }
            _row = nr; _col = nc;
            Say(CellText(c, _row, _col) + ".");
            return true;
        }

        if (prev || next)
        {
            int count = Tiles(c).Length;
            if (count == 0) return true;
            int idx = _tile < 0 ? (next ? 0 : count - 1) : (_tile + (next ? 1 : -1) + count) % count;
            SelectTile(idx);
            return true;
        }

        if (use) { PlaceHere(); return true; }

        if (read) { Speech.SayVerbatim(CellText(c, _row, _col) + ".", "phone-nav"); return true; }
        if (describe)
        {
            Speech.SayVerbatim(CellText(c, _row, _col) + ". " + Strings.T("chip.tile_now", SelectedTile(c)), "phone-nav");
            return true;
        }
        return false;
    }

    public static bool SelectTile(int idx)
    {
        var c = Game;
        if (c == null) return false;
        var tiles = Tiles(c);
        if (idx < 0 || idx >= tiles.Length) return false;
        _tile = idx;
        var go = tiles[idx];
        Trigger_MouseClick t = null;
        try { t = go.GetComponent<Trigger_MouseClick>(); } catch { }
        if (!PhoneActions.ClickTrigger(t, UiText.PathOf(go), new PhoneItem { Go = go, Name = TileName(c, go), Kind = PhoneItemKind.Trigger, Trigger = t }))
            return false;
        PhoneEvents.NoteReaction();
        Say(Strings.T("chip.tile", TileName(c, go), idx + 1, tiles.Length));
        return true;
    }

    public static bool PlaceHere()
    {
        var c = Game;
        if (c == null || !BuildGrid(c)) return false;
        Trigger_MouseClick t = null;
        GameObject cell = null;
        try { cell = c.cases[Grid[_row, _col]].obejctCase; t = cell.GetComponent<Trigger_MouseClick>(); } catch { }
        if (!PhoneActions.TriggerUsable(t))
        {
            Say(Strings.T("chip.need_tile"));
            return false;
        }
        if (!PhoneActions.ClickTrigger(t, UiText.PathOf(cell))) return false;
        GameObject plate = null;
        try { plate = c.cases[Grid[_row, _col]].objectPlita; } catch { }
        PhoneEvents.NoteReaction();
        Say(Strings.T("chip.placed", TileName(c, plate), _row + 1, _col + 1));
        ModLog.Line("EVT", $"obwód: pole r{_row + 1} k{_col + 1} ({UiText.SafeName(cell)}) <- {UiText.SafeName(plate)}");
        return true;
    }

    private static void Say(string text) => Speech.Say(text, interrupt: true, context: "phone-nav", allowRepeat: true);

    public static (int Row, int Col) CellOf(int caseIndex)
    {
        var c = Game;
        if (c == null || !BuildGrid(c)) return (-1, -1);
        for (int r = 0; r < 4; r++)
            for (int col = 0; col < 4; col++)
                if (Grid[r, col] == caseIndex) return (r, col);
        return (-1, -1);
    }

    public static (int Row, int Col) CursorCell
    {
        get
        {
            var c = Game;
            if (c != null && BuildGrid(c)) PlaceCursor(c);
            return (_row, _col);
        }
    }

    public static int SelectedTileIndex => _tile;
}
