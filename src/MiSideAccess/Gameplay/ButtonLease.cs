#if FULL
namespace MiSideAccess.Gameplay;

internal sealed class ButtonLease
{
    public readonly string Tag;
    private readonly HashSet<string> _owned;
    private readonly HashSet<string> _held = new(StringComparer.Ordinal);
    private readonly HashSet<string> _down = new(StringComparer.Ordinal);
    private int _frame = -1;

    public ButtonLease(string tag, IEnumerable<string> buttons)
    {
        Tag = tag;
        _owned = new HashSet<string>(buttons, StringComparer.Ordinal);
    }

    public void Set(int frame, IEnumerable<string> held, IEnumerable<string> down)
    {
        _frame = frame;
        _held.Clear();
        _down.Clear();
        if (held != null) foreach (var b in held) if (b != null) _held.Add(b);
        if (down != null) foreach (var b in down) if (b != null) { _down.Add(b); _held.Add(b); }
    }

    public void Clear(int frame) => Set(frame, null, null);

    public bool Owns(string button) => button != null && _owned.Contains(button);

    private readonly HashSet<string> _ownedAxes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, float> _axes = new(StringComparer.Ordinal);
    private int _axisFrame = -1;

    public ButtonLease WithAxes(params string[] axes)
    {
        foreach (var a in axes) if (a != null) _ownedAxes.Add(a);
        return this;
    }

    public bool OwnsAxis(string axis) => axis != null && _ownedAxes.Contains(axis);

    public void SetAxes(int frame, IEnumerable<(string Axis, float Value)> values)
    {
        _axisFrame = frame;
        _axes.Clear();
        if (values != null) foreach (var (a, v) in values) if (a != null) _axes[a] = v;
    }

    public float? AxisResult(string axis, int frame)
    {
        if (!OwnsAxis(axis) || frame != _axisFrame) return null;
        return _axes.TryGetValue(axis, out var v) ? v : 0f;
    }

    private readonly HashSet<string> _ups = new(StringComparer.Ordinal);
    private int _upFrame = -1;

    public void SetUps(int frame, params string[] ups)
    {
        _upFrame = frame;
        _ups.Clear();
        if (ups != null) foreach (var b in ups) if (b != null) _ups.Add(b);
    }

    public bool? UpResult(string button, int frame) => !Owns(button) || frame != _upFrame ? null : _ups.Contains(button);

    public bool? Result(string button, bool down, int frame)
    {
        if (!Owns(button) || frame != _frame) return null;
        return down ? _down.Contains(button) : _held.Contains(button);
    }
}
#endif
