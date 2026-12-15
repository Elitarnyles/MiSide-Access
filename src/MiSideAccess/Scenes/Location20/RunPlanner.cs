using System;
using System.Collections.Generic;

namespace MiSideAccess.Scenes.Location20;

internal sealed class RunPlanner
{
    public const float RunSpeed = 8f;

    public const float SideRate = 5f;

    public const float LatK = 1.75f;

    public const float Ahead = 18f;

    public const float PairGap = 4f;

    public float Mag = 1f, MagPair = 0.75f;

    public float Margin = 0.05f;

    public struct Zone
    {
        public float Lo, Hi;
        public bool Left;
    }

    public sealed class State
    {
        public float Dt;
        public float Side;
        public float SpeedRun;
        public bool Run;
        public bool Moving;
        public float Radius = 0.25f;
        public readonly List<Zone> Zones = new();
    }

    private float _target;

    public float Target => _target;

    public void Reset() => _target = 0f;

    public static float Advance(State s)
    {
        if (!s.Moving || s.Dt <= 0f) return 0f;
        float sp = s.Run ? Math.Min(1f, s.SpeedRun + s.Dt) : Math.Max(0f, s.SpeedRun - 2f * s.Dt);
        return s.Dt * sp * RunSpeed;
    }

    public float Axis(State s, out int zone, out bool pair)
    {
        zone = -1;
        pair = false;
        if (s.Dt <= 0f) return 0f;
        float adv = Advance(s);
        float r = s.Radius + Margin;
        int best = -1, second = -1;
        float bestLo = float.MaxValue, secondLo = float.MaxValue;
        for (int i = 0; i < s.Zones.Count; i++)
        {
            var z = s.Zones[i];
            float lo = z.Lo - adv - r, hi = z.Hi - adv + r;
            if (hi < 0f || lo > Ahead) continue;
            if (lo < bestLo) { second = best; secondLo = bestLo; best = i; bestLo = lo; }
            else if (lo < secondLo) { second = i; secondLo = lo; }
        }
        if (best >= 0)
        {
            var b = s.Zones[best];
            float bHi = b.Hi - adv + r;
            float mag = Mag;
            if (second >= 0 && s.Zones[second].Left != b.Left && secondLo - bHi < PairGap) { mag = MagPair; pair = true; }
            _target = b.Left ? mag : -mag;
            zone = best;
        }
        float a = (_target - s.Side) / (SideRate * s.Dt);
        return Math.Max(-1f, Math.Min(1f, a));
    }

    public static bool TurnRight(bool needChangeSide) => needChangeSide;
}
