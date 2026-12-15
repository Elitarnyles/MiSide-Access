#if FULL
namespace MiSideAccess.Scenes.Location19;

internal sealed class CarrotTrackCore
{
    public enum Ev { None, First, Moved, Completed, Hidden, Back }

    public int Index { get; private set; } = -1;
    public int Count { get; private set; }
    public bool Completed { get; private set; }
    private bool _active;

    public void Reset() { Index = -1; Count = 0; Completed = false; _active = false; }

    public Ev Step(int index, int count, bool active)
    {
        if (count <= 0 || index < 0) return Ev.None;
        if (Index < 0) { Index = index; Count = count; _active = active; return Ev.First; }
        var ev = Ev.None;
        if (index != Index)
        {
            bool wrap = index == 0 && Index == count - 1;
            Index = index;
            Count = count;
            if (wrap) Completed = true;
            ev = wrap ? Ev.Completed : Ev.Moved;
        }
        else if (active != _active) ev = active ? Ev.Back : Ev.Hidden;
        _active = active;
        return ev;
    }

    public static int Place(int index) => index + 1;

    public static bool CloseEnough(float eyesDistance, float gameDistance) => eyesDistance <= gameDistance - 0.1f;
}

internal static class FigureCore
{
    public const float Hold = 3.5f;

    public const float GiveUp = 8f;

    public static bool Visible(bool listOn, bool active, bool triggerActive, bool triggerEnabled) => listOn && active && triggerActive && triggerEnabled;
}
#endif
