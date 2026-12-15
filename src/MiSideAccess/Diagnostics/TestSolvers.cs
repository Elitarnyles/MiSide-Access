using Il2Cpp;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class TestSolvers
{
    private const int L = 1, R = 2, U = 4, D = 8;

    public static List<(int CaseIndex, int Tile)> Chip(TamagotchiGame_Chip c, out string log)
    {
        var result = new List<(int, int)>();
        log = string.Empty;
        try
        {
            var cases = c.cases;
            var pos = new Vector3[16];
            for (int i = 0; i < 16; i++) pos[i] = cases[i].obejctCase.transform.position;
            var xs = pos.Select(p => (float)Math.Round(p.x, 2)).Distinct().OrderBy(v => v).ToList();
            var zs = pos.Select(p => (float)Math.Round(p.z, 2)).Distinct().OrderBy(v => v).ToList();
            if (xs.Count != 4 || zs.Count != 4) { log = $"siatka nie 4x4: x={xs.Count} z={zs.Count}"; return result; }

            int CaseAt(int xi, int zi)
            {
                for (int i = 0; i < 16; i++)
                    if (Math.Abs(pos[i].x - xs[xi]) < 0.05f && Math.Abs(pos[i].z - zs[zi]) < 0.05f) return i;
                return -1;
            }
            int Nearest(List<float> list, float v) => list.Select((x, i) => (Math.Abs(x - v), i)).Min().Item2;

            var start = c.pointStart.transform.position;
            var finish = c.pointFinish.transform.position;
            int sx = Nearest(xs, start.x), sz = Nearest(zs, start.z);
            int fx = Nearest(xs, finish.x), fz = Nearest(zs, finish.z);
            int entry = start.x < xs[sx] ? L : R;
            int exit = finish.x > xs[fx] ? R : L;
            int stepX = fx > sx ? 1 : -1;
            int toward = stepX > 0 ? R : L, back = stepX > 0 ? L : R;

            var cells = new List<(int Xi, int Zi, int Sides)>();
            if (sz == fz)
            {
                for (int x = sx; x != fx + stepX; x += stepX)
                    cells.Add((x, sz, (x == sx ? entry : back) | (x == fx ? exit : toward)));
            }
            else
            {
                int stepZ = fz > sz ? 1 : -1;
                int vOut = stepZ > 0 ? U : D, vIn = stepZ > 0 ? D : U;
                cells.Add((sx, sz, entry | vOut));
                for (int z = sz + stepZ; z != fz; z += stepZ) cells.Add((sx, z, U | D));
                if (sx == fx) cells.Add((sx, fz, vIn | exit));
                else
                {
                    cells.Add((sx, fz, vIn | toward));
                    for (int x = sx + stepX; x != fx + stepX; x += stepX)
                        cells.Add((x, fz, back | (x == fx ? exit : toward)));
                }
            }

            var tiles = new[] { c.plitaHorizontal, c.plitaVertical, c.plitaAngle1, c.plitaAngle2, c.plitaAngle3, c.plitaAngle4 };
            var tileSides = tiles.Select(t =>
            {
                var p = t.GetComponent<TamagotchiGame_Chip_Plita>();
                return (p.canLeft ? L : 0) | (p.canRight ? R : 0) | (p.canUp ? U : 0) | (p.canDown ? D : 0);
            }).ToArray();

            var sb = new List<string>();
            foreach (var (xi, zi, sides) in cells)
            {
                int ci = CaseAt(xi, zi);
                int ti = Array.IndexOf(tileSides, sides);
                if (ci < 0 || ti < 0) { log = $"brak pola albo płytki dla x{xi} z{zi} boki {sides}"; return new List<(int, int)>(); }
                result.Add((ci, ti));
                sb.Add($"Changer {ci + 1} <- {tiles[ti].name}");
            }
            log = $"start x{sx} z{sz}, meta x{fx} z{fz}: " + string.Join("; ", sb);
        }
        catch (Exception ex) { log = "wyjątek: " + ex.Message; result.Clear(); }
        return result;
    }
}
