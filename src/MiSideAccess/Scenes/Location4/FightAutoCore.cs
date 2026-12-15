#if FULL
namespace MiSideAccess.Scenes.Location4;

internal sealed class FightAutoCore
{
    public struct State
    {
        public float X, Y, Ex, Ey;
        public float Dt;
    }

    public struct Act
    {
        public int Move;
        public bool Sit, Kick;
    }

    private const float Reach = 2.85f, Gap = 0.25f, High = 0.4f;

    private float _sinceKick = 9f;

    public int Kicks { get; private set; }

    public void Restart()
    {
        Reset();
        Kicks = 0;
    }

    public void Reset() => _sinceKick = 9f;

    public Act Frame(in State s)
    {
        _sinceKick += MathF.Max(0.001f, s.Dt);
        float dx = s.Ex - s.X;
        var a = new Act { Sit = true };
        if (MathF.Abs(dx) > Reach) a.Move = dx >= 0f ? 1 : -1;
        else if (s.Y == 0f && s.Ey < High && _sinceKick > Gap)
        {
            a.Kick = true;
            _sinceKick = 0f;
            Kicks++;
        }
        return a;
    }
}
#endif
