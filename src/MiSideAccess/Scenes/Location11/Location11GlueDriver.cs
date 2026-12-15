#if FULL
namespace MiSideAccess.Scenes.Location11;

internal sealed class GlueDriver
{
    public const float GlueRadius = 0.0075f;
    public const float MaxStep = 0.004f;
    public const float Speed = 0.05f;
    public const float Lead = 0.012f;

    public readonly List<List<(float X, float Z)>> Lines = new();

    public readonly List<(int Line, int Point)> Flat = new();

    private readonly List<(float X, float Z)> _path = new();
    private readonly List<int> _pathPoint = new();
    private float _s;
    private bool _offOk;
    private float _offX, _offZ;
    private int _cleanup = -1;
    private float _cleanupAt;
    private readonly HashSet<int> _skipped = new();

    public string Phase { get; private set; } = "start";
    public bool Done { get; private set; }

    public void Build()
    {
        Flat.Clear();
        for (int l = 0; l < Lines.Count; l++) for (int p = 0; p < Lines[l].Count; p++) Flat.Add((l, p));
    }

    private void PlanPath(float nx, float nz)
    {
        _path.Clear();
        _pathPoint.Clear();
        var left = new List<int>();
        for (int l = 0; l < Lines.Count; l++) if (Lines[l].Count > 0) left.Add(l);
        float cx = nx, cz = nz;
        int baseIdx(int line) { int k = 0; for (int q = 0; q < line; q++) k += Lines[q].Count; return k; }
        while (left.Count > 0)
        {
            int bl = -1; bool rev = false; float bd = float.MaxValue;
            foreach (int l in left)
            {
                var a = Lines[l][0]; var b = Lines[l][Lines[l].Count - 1];
                float da = D(cx, cz, a.X, a.Z), db = D(cx, cz, b.X, b.Z);
                if (da < bd) { bd = da; bl = l; rev = false; }
                if (db < bd) { bd = db; bl = l; rev = true; }
            }
            left.Remove(bl);
            var pts = Lines[bl];
            int b0 = baseIdx(bl);
            for (int k = 0; k < pts.Count; k++)
            {
                int idx = rev ? pts.Count - 1 - k : k;
                _path.Add(pts[idx]);
                _pathPoint.Add(b0 + idx);
            }
            var last = _path[_path.Count - 1];
            cx = last.X; cz = last.Z;
        }
        _s = 0f;
    }

    private static float D(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    private (float X, float Z) At(float s)
    {
        if (_path.Count == 0) return (0f, 0f);
        float acc = 0f;
        for (int k = 0; k + 1 < _path.Count; k++)
        {
            float len = D(_path[k].X, _path[k].Z, _path[k + 1].X, _path[k + 1].Z);
            if (acc + len >= s)
            {
                float t = len < 1e-6f ? 0f : (s - acc) / len;
                return (_path[k].X + (_path[k + 1].X - _path[k].X) * t, _path[k].Z + (_path[k + 1].Z - _path[k].Z) * t);
            }
            acc += len;
        }
        return _path[_path.Count - 1];
    }

    private float Length()
    {
        float acc = 0f;
        for (int k = 0; k + 1 < _path.Count; k++) acc += D(_path[k].X, _path[k].Z, _path[k + 1].X, _path[k + 1].Z);
        return acc;
    }

    public void Reset()
    {
        _path.Clear();
        _pathPoint.Clear();
        _offOk = false;
        _cleanup = -1;
        _skipped.Clear();
        Phase = "start";
        Done = false;
    }

    public (float Dx, float Dz) Step(float cx, float cz, float nx, float nz, IReadOnlyList<bool> glued, float dt)
    {
        if (Done) return (0f, 0f);
        float ox = nx - cx, oz = nz - cz;
        if (!_offOk) { _offX = ox; _offZ = oz; _offOk = true; }
        else { float a = Math.Clamp(dt * 3f, 0.02f, 0.25f); _offX += (ox - _offX) * a; _offZ += (oz - _offZ) * a; }
        if (_path.Count == 0) { PlanPath(nx, nz); Phase = "szwy"; }
        float gx, gz;
        if (_cleanup < 0)
        {
            var c = At(_s);
            float behind = D(nx, nz, c.X, c.Z);
            if (behind < Lead) _s += Speed * dt;
            if (_s >= Length() && behind < GlueRadius) { _cleanup = 0; _cleanupAt = 0f; Phase = "dobieranie"; }
            gx = c.X; gz = c.Z;
        }
        else
        {
            int best = -1; float bd = float.MaxValue;
            for (int k = 0; k < Flat.Count; k++)
            {
                if (k < glued.Count && glued[k]) continue;
                if (_skipped.Contains(k)) continue;
                var p = Lines[Flat[k].Line][Flat[k].Point];
                float d = D(nx, nz, p.X, p.Z);
                if (d < bd) { bd = d; best = k; }
            }
            if (best < 0) { Done = true; Phase = "koniec"; return (0f, 0f); }
            if (best != _cleanup) { _cleanup = best; _cleanupAt = 0f; }
            _cleanupAt += dt;
            if (_cleanupAt > 1.5f) { _skipped.Add(best); _cleanup = -2; }
            var p2 = Lines[Flat[best].Line][Flat[best].Point];
            gx = p2.X; gz = p2.Z;
            if (_cleanup == -2) _cleanup = 0;
        }
        float tx = gx - _offX, tz = gz - _offZ;
        float dx = tx - cx, dz = tz - cz;
        float len = MathF.Sqrt(dx * dx + dz * dz);
        if (len > MaxStep) { dx *= MaxStep / len; dz *= MaxStep / len; }
        return (dx, dz);
    }
}
#endif
