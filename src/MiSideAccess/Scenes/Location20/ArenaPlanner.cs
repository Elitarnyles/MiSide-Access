using System;
using System.Collections.Generic;

namespace MiSideAccess.Scenes.Location20;

internal sealed class ArenaPlanner
{
    public const float Speed = 30f;
    public const float ThetaMin = -35f, ThetaMax = 274f;
    public const float Switch1Below = -34f;
    public const float Switch2Above = 273f;
    public const float FallBelow = -8f;
    public const float ConeHalf = 53.13f;
    public const float HeadSwingMin = -60.9f, HeadSwingMax = 63.5f;
    public const float CloseAnimToRotate = 0.867f;
    public const float MitaTurnSpeed = 90f;
    public const float ShieldHideHalf = 3.0f;
    public const float BombCoverHalf = 4.5f;
    public const float Flight = 1f / 3f;
    public const float ThrowAnimCycle = 1.733f, ThrowAtFirst = 0.635f, ThrowAt = 0.623f;
    public static readonly int[] Phase2Shields = { 28, 23, 16, 11, 5 };
    public static float ShieldTheta(int i) => 268.5f - 10.5f * i;

    public sealed class Snapshot
    {
        public float Dt, Clock;
        public int Phase;
        public bool PlayPhase, MoveCan, Fall, CanUseSwitch;
        public float TimeAnimPlayer, TimeReset;
        public float Theta, ThetaActual;
        public bool MusicPlay, NeedKill;
        public float TimeMusicSwitch, TimeStartDontMove;
        public bool EyesClosedFlag;
        public float TimeCloseEyes;
        public float MitaTheta, GazeTheta;
        public bool[] ShieldUp = new bool[29];
        public bool[] ShieldRisen = new bool[29];
        public float TimeStartAttack, TimeThrowAnim;
        public bool FirstBomb;
        public float BombLandIn = -1f;
        public bool ThrowAnimIsFirst;
    }

    public struct Decision
    {
        public int Axis;
        public bool Press;
        public string Plan;
        public float Target;
    }

    private float _closeEventClock = float.NaN, _prevTce, _target = float.NaN;
    private Decision Remember(Decision d) { _target = d.Target; return d; }
    private bool _sawPhaseStart;
    private float _swingSeen;
    private int _prevPhase = -99;

    public void Reset() { _closeEventClock = float.NaN; _prevTce = 0f; _prevPhase = -99; _target = float.NaN; _sawPhaseStart = false; _swingSeen = 0f; }

    public static float Wrap(float a) { a %= 360f; if (a > 180f) a -= 360f; if (a < -180f) a += 360f; return a; }
    public static float AngDist(float a, float b) => Math.Abs(Wrap(a - b));

    public Decision Decide(Snapshot s)
    {
        if (s.Phase != _prevPhase) { _closeEventClock = float.NaN; _prevPhase = s.Phase; _target = float.NaN; _sawPhaseStart = false; }
        if (!s.PlayPhase) _target = float.NaN;
        if (s.Phase == 2 && _prevTce < 0f && _prevTce > -0.25f && s.TimeCloseEyes > 0f && s.TimeCloseEyes <= 3.05f) _closeEventClock = s.Clock;
        if (!s.PlayPhase || s.TimeReset > 0f) { _closeEventClock = float.NaN; _sawPhaseStart = true; }
        if (s.Phase == 2 && s.EyesClosedFlag) _sawPhaseStart = true;
        if (s.Phase == 2 && _prevTce >= 0f && s.TimeCloseEyes < 0f) _target = float.NaN;
        _prevTce = s.TimeCloseEyes;
        if (!float.IsNaN(_target) && s.Theta >= _target - Math.Max(0.3f, Speed * s.Dt)) _target = float.NaN;

        if (!s.PlayPhase || !s.MoveCan || s.Fall || s.TimeReset > 0f)
            return new Decision { Axis = 0, Plan = "czeka (gra nie daje ruchu)", Target = float.NaN };
        if (s.TimeAnimPlayer > 0f)
            return new Decision { Axis = 0, Plan = "animacja dźwigni", Target = float.NaN };
        return s.Phase switch
        {
            1 => Phase1(s),
            2 => Phase2(s),
            3 => Phase3(s),
            _ => new Decision { Axis = 0, Plan = "poza fazą", Target = float.NaN },
        };
    }

    private static Decision Phase1(Snapshot s)
    {
        if (s.CanUseSwitch) return new Decision { Axis = 0, Press = true, Plan = "dźwignia", Target = ThetaMin };
        if (s.NeedKill) return new Decision { Axis = 0, Plan = "zauważony (bez wyjścia)", Target = float.NaN };
        float lead = 0.20f + 2f * s.Dt;
        bool go = s.MusicPlay && s.TimeMusicSwitch > lead;
        return new Decision { Axis = go ? 1 : 0, Plan = go ? "muzyka: biegnie" : "cisza albo zaraz cisza: stoi", Target = ThetaMin };
    }

    private const float Settle = 0.20f, Guard = 0.12f, ArcMargin = 8f, ArcMarginNow = 4f;

    private static List<float> Phase2Cover(Snapshot s)
    {
        var l = new List<float>();
        foreach (var i in Phase2Shields) if (s.ShieldUp[i] && s.ShieldRisen[i]) l.Add(ShieldTheta(i));
        l.Sort();
        return l;
    }

    private static bool Hidden(List<float> cover, float p)
    {
        foreach (var c in cover) if (Math.Abs(p - c) <= ShieldHideHalf) return true;
        return false;
    }

    private static bool OutsideArc(float p, float center, float half) => AngDist(p, center) > half;

    private static bool OutsideSweep(float p, float start, float sweep, float half)
    {
        if (sweep <= 0f) return OutsideArc(p, start, half);
        if (sweep + 2f * half >= 360f) return false;
        float mid = start - sweep / 2f;
        return AngDist(p, mid) > half + sweep / 2f;
    }

    private Decision Phase2(Snapshot s)
    {
        float goal = ThetaMax;
        if (s.CanUseSwitch) return new Decision { Axis = 0, Press = true, Plan = "dźwignia", Target = goal };
        var cover = Phase2Cover(s);
        float x = s.Theta;
        float next = goal;
        foreach (var c in cover) if (c > x + 0.4f) { next = c; break; }
        if (s.TimeCloseEyes < 0f && !s.EyesClosedFlag) _swingSeen = Math.Max(_swingSeen, AngDist(s.GazeTheta, s.MitaTheta));
        float swing = Math.Max(Math.Max(-HeadSwingMin, HeadSwingMax), _swingSeen + 2f);
        float Wnow = ConeHalf + swing + ArcMarginNow;
        float W = ConeHalf + swing + ArcMargin + 2f * MitaTurnSpeed * s.Dt;

        if (s.NeedKill) return Phase2Spotted(s, goal);

        bool open = s.TimeCloseEyes < 0f;
        if (!open)
        {
            float tOpen = s.TimeCloseEyes;
            float rotDur, sweep = 0f;
            if (s.EyesClosedFlag) rotDur = tOpen;
            else if (!float.IsNaN(_closeEventClock) && s.Clock - _closeEventClock < CloseAnimToRotate + 0.15f)
                rotDur = Math.Max(0f, tOpen - Math.Max(0f, CloseAnimToRotate - (s.Clock - _closeEventClock)));
            else if (float.IsNaN(_closeEventClock) && !_sawPhaseStart) { rotDur = 0f; sweep = MitaTurnSpeed * tOpen; }
            else rotDur = 0f;
            float phiOpen = s.MitaTheta - MitaTurnSpeed * rotDur;
            float guard = Guard + Math.Min(2f * s.Dt, 0.1f);
            if (!float.IsNaN(_target) && _target > x && (_target >= ThetaMax - 0.01f ? (Switch2Above + 0.2f - x) / Speed : (_target - x) / Speed + Settle * 0.5f) + 0.05f <= tOpen)
                return Go(-1, _target, "oczy zamknięte: dalej do " + Name(_target));
            float need = next >= ThetaMax - 0.01f ? (Switch2Above + 0.2f - x) / Speed + guard : (next - x) / Speed + Settle + guard;
            if (need <= tOpen)
                return Remember(Go(-1, next, "oczy zamknięte: do " + Name(next)));
            float reach = x + Speed * Math.Max(0f, tOpen - Settle - guard);
            float best = float.NaN;
            for (float p = Math.Min(reach, next); p > x + 0.5f; p -= 0.5f)
                if (Hidden(cover, p) || OutsideSweep(p, phiOpen, sweep, W)) { best = p; break; }
            if (!float.IsNaN(best)) return Remember(Go(-1, best, "oczy zamknięte: do punktu poza wzrokiem"));
            if (Hidden(cover, x) || OutsideSweep(x, phiOpen, sweep, W)) return Hold(x, "oczy zamknięte: czeka, za mało czasu");
            return Rescue(cover, x, phiOpen - sweep / 2f, W + sweep / 2f, "oczy zaraz otwarte: w bezpieczne miejsce");
        }
        else
        {
            float phi = s.MitaTheta;
            bool hereSafe = (Hidden(cover, x) && Hidden(cover, s.ThetaActual)) || (OutsideArc(x, phi, Wnow) && OutsideArc(s.ThetaActual, phi, Wnow));
            float pmax = x;
            for (float p = x + 0.5f; p <= next + 0.01f; p += 0.5f)
            {
                if (!OutsideArc(p, phi, Wnow) && !(Hidden(cover, p) && p >= next - ShieldHideHalf)) break;
                pmax = p;
            }
            if (hereSafe)
            {
                if (pmax >= next - 0.25f) return Go(-1, next, "oczy otwarte, droga poza wzrokiem: do " + Name(next));
                if (pmax > x + 1f && OutsideArc(pmax, phi, Wnow)) return Go(-1, pmax, "oczy otwarte: przesuw poza wzrokiem");
                return Hold(x, "oczy otwarte: czeka");
            }
            return Rescue(cover, x, phi, Wnow, "oczy otwarte, odsłonięty: w bezpieczne miejsce");
        }
    }

    private static Decision Rescue(List<float> cover, float x, float phi, float W, string why)
    {
        float best = float.NaN, bestT = float.MaxValue;
        for (float p = Math.Max(ThetaMin, x - 120f); p <= Math.Min(Switch2Above, x + 120f); p += 0.5f)
        {
            if (!(Hidden(cover, p) || OutsideArc(p, phi, W))) continue;
            float t = Math.Abs(p - x) / Speed;
            if (t < bestT) { bestT = t; best = p; }
        }
        float tSwitch = Math.Max(0f, Switch2Above + 0.2f - x) / Speed;
        if (tSwitch < bestT) return Go(-1, ThetaMax, why + " (dźwignia bliżej)");
        if (float.IsNaN(best)) return Hold(x, why + " (brak)");
        if (Math.Abs(best - x) < 0.3f) return Hold(x, why);
        return Go(best > x ? -1 : 1, best, why);
    }

    private static Decision Phase2Spotted(Snapshot s, float goal)
    {
        float land = LandingIn(s);
        float x = s.Theta;
        if ((goal - x) / Speed + 0.1f < land) return Go(-1, ThetaMax, "zauważony: do dźwigni");
        float best = float.NaN, bt = float.MaxValue;
        for (int k = 0; k < 29; k++)
        {
            if (!s.ShieldUp[k]) continue;
            float c = ShieldTheta(k); float t = Math.Abs(c - x) / Speed;
            if (t < bt) { bt = t; best = c; }
        }
        if (float.IsNaN(best)) return Go(-1, ThetaMax, "zauważony, bez osłon: do dźwigni");
        return Math.Abs(best - x) < 0.3f ? Hold(x, "zauważony: przy osłonie") : Go(best > x ? -1 : 1, best, "zauważony: do osłony");
    }

    public static float LandingIn(Snapshot s)
    {
        if (s.BombLandIn >= 0f) return s.BombLandIn;
        if (s.TimeStartAttack > 0f)
        {
            float start = Math.Max(s.TimeStartAttack, s.TimeThrowAnim);
            return start + (s.FirstBomb ? ThrowAtFirst : ThrowAt) + Flight;
        }
        if (s.TimeThrowAnim > 0f)
        {
            float since = ThrowAnimCycle - s.TimeThrowAnim;
            float at = s.ThrowAnimIsFirst ? ThrowAtFirst : ThrowAt;
            if (since < at) return at - since + Flight;
            return s.TimeThrowAnim + ThrowAt + Flight;
        }
        return ThrowAt + Flight;
    }

    private static bool Covered(Snapshot s, float p, float half)
    {
        for (int k = 0; k < 29; k++) if (s.ShieldUp[k] && Math.Abs(p - ShieldTheta(k)) <= half) return true;
        return false;
    }

    private static Decision Phase3(Snapshot s)
    {
        float x = s.Theta;
        float L = LandingIn(s);
        float lag = Speed * 0.1f;
        if (x - Speed * Math.Max(0f, L - 0.08f - Math.Min(2f * s.Dt, 0.1f)) < FallBelow - 0.5f)
            return Go(1, FallBelow - 1f, "do końca mostu przed bombą");
        float landCmd = x - Speed * L;
        float landActual = landCmd + lag;
        if (Covered(s, landActual, BombCoverHalf) && Covered(s, landCmd, BombCoverHalf + 1.5f))
            return Go(1, FallBelow - 1f, "bieg, lądowanie przy osłonie");
        float reach = x - Speed * Math.Max(0f, L - 0.25f - Math.Min(2f * s.Dt, 0.1f));
        float best = float.NaN;
        for (int k = 28; k >= 0; k--)
        {
            float c = ShieldTheta(k);
            if (!s.ShieldUp[k] || c > x + 0.01f || c < reach) continue;
            best = c; break;
        }
        if (!float.IsNaN(best))
        {
            if (Math.Abs(best - x) < 0.3f) return Hold(x, "czeka przy osłonie na bombę");
            return Go(1, best, "do osłony przed bombą");
        }
        if (Covered(s, x, BombCoverHalf)) return Hold(x, "czeka przy osłonie na bombę");
        float nb = float.NaN, nt = float.MaxValue;
        for (int k = 0; k < 29; k++)
        {
            if (!s.ShieldUp[k]) continue;
            float d = Math.Abs(ShieldTheta(k) - x);
            if (d < nt) { nt = d; nb = ShieldTheta(k); }
        }
        if (float.IsNaN(nb)) return Go(1, FallBelow - 1f, "bez osłon: bieg");
        return Go(nb < x ? 1 : -1, nb, "do najbliższej osłony");
    }

    private static Decision Go(int axis, float target, string why) => new() { Axis = axis, Target = target, Plan = why };
    private static Decision Hold(float x, string why) => new() { Axis = 0, Target = x, Plan = why };
    private static string Name(float t)
    {
        if (t > Switch2Above) return "dźwigni";
        for (int i = 0; i < 29; i++) if (Math.Abs(ShieldTheta(i) - t) < 0.01f) return "osłony " + (i + 1);
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, "kąta {0:F0}", t);
    }

    public static int Step(Decision d, float theta, float dt)
    {
        if (d.Axis == 0 || float.IsNaN(d.Target)) return d.Axis;
        if (d.Target >= ThetaMax - 0.01f || d.Target <= ThetaMin + 0.01f) return d.Axis;
        float delta = -d.Axis * Speed * dt;
        float rem = d.Target - theta;
        if (Math.Sign(rem) != Math.Sign(delta)) return 0;
        if (Math.Abs(rem) < Math.Abs(delta) * 0.5f) return 0;
        return d.Axis;
    }
}
