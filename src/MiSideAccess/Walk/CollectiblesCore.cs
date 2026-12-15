#if FULL
namespace MiSideAccess.Walk;

internal static class CollectiblesCore
{
    internal enum Kind { Cartridge, Flash }

    internal static Kind KindOf(string takerName, string save)
    {
        if (!string.IsNullOrEmpty(takerName) && takerName.IndexOf("Cartridge", StringComparison.Ordinal) >= 0) return Kind.Cartridge;
        if (!string.IsNullOrEmpty(takerName) && takerName.IndexOf("Flash", StringComparison.Ordinal) >= 0) return Kind.Flash;
        if (!string.IsNullOrEmpty(save) && save.StartsWith("plr", StringComparison.Ordinal)) return Kind.Cartridge;
        return Kind.Flash;
    }

    internal static string NameKey(Kind k) => k == Kind.Cartridge ? "col.cartridge" : "col.flash";

    internal static string NounKey(Kind k) => k == Kind.Cartridge ? "col.cartridge_noun" : "col.flash_noun";

    internal static bool? SameRoom(string itemRoom, string playerRoom)
    {
        if (string.IsNullOrEmpty(itemRoom) || string.IsNullOrEmpty(playerRoom)) return null;
        return string.Equals(itemRoom, playerRoom, StringComparison.Ordinal);
    }

    internal static string SeenKey(string targetKey, string room) => "col.seen:" + targetKey + "@" + (room ?? "-");

    internal const float ShieldMargin = 0.25f;

    internal static bool StartsPlayerAnimation(string targetType, string method)
    {
        if (string.IsNullOrEmpty(method)) return false;
        if (targetType == "PlayerMove") return true;
        bool play = method.StartsWith("AnimationPlay", StringComparison.Ordinal);
        if (!play) return false;
        return targetType == null || targetType == "ObjectAnimationPlayer" || targetType == "ObjectAnimationPlayerHold";
    }

    internal static bool ZoneArmedForPlayer(bool enabled, bool triggerActive, bool loop, bool enterTime, bool targetIsPlayerOrNull, bool startsAnim)
        => enabled && !triggerActive && (loop || !enterTime) && targetIsPlayerOrNull && startsAnim;

    internal static float BoxDistance(float lx, float ly, float lz, float hx, float hy, float hz, float sx, float sy, float sz)
    {
        float ex = Math.Max(0f, Math.Abs(lx) - hx) * Math.Abs(sx);
        float ey = Math.Max(0f, Math.Abs(ly) - hy) * Math.Abs(sy);
        float ez = Math.Max(0f, Math.Abs(lz) - hz) * Math.Abs(sz);
        return (float)Math.Sqrt(ex * ex + ey * ey + ez * ez);
    }

    internal static List<(float X, float Y, float Z)> ShieldSamples(float fx, float fy, float fz, float sx, float sy, float sz)
    {
        var res = new List<(float, float, float)>();
        foreach (float h in new[] { 0.2f, 0.9f, 1.6f }) res.Add((sx, sy + h, sz));
        for (int i = 1; i <= 5; i++)
        {
            float k = i / 6f;
            res.Add((fx + (sx - fx) * k, fy + (sy - fy) * k + 0.9f, fz + (sz - fz) * k));
        }
        return res;
    }

    internal enum TakeStep { Running, Saved, Interrupted }

    internal sealed class TakeWatch
    {
        public readonly float StartedAt;
        public bool AnimSeen { get; private set; }
        public string Why { get; private set; }
        public bool ByOtherAnim { get; private set; }
        private float _idleSince = -1f;

        public const float StartLimit = 2.0f;
        public const float SaveGrace = 1.0f;
        public const float Timeout = 25f;

        public TakeWatch(float now) { StartedAt = now; }

        public TakeStep Step(float now, bool saved, bool takeAnim, bool otherAnim)
        {
            if (saved) return TakeStep.Saved;
            if (now - StartedAt > Timeout) { Why = "za długo bez zapisu"; return TakeStep.Interrupted; }
            if (!AnimSeen)
            {
                if (takeAnim) { AnimSeen = true; _idleSince = -1f; return TakeStep.Running; }
                if (otherAnim && now - StartedAt > 0.1f) { Why = "inna animacja gracza przed wzięciem"; ByOtherAnim = true; return TakeStep.Interrupted; }
                if (now - StartedAt > StartLimit) { Why = "animacja wzięcia się nie zaczęła"; return TakeStep.Interrupted; }
                return TakeStep.Running;
            }
            if (takeAnim) { _idleSince = -1f; return TakeStep.Running; }
            if (otherAnim) { Why = "gra zaczęła inną animację gracza w trakcie wzięcia"; ByOtherAnim = true; return TakeStep.Interrupted; }
            if (_idleSince < 0f) _idleSince = now;
            if (now - _idleSince > SaveGrace) { Why = "animacja wzięcia skończyła się bez zapisu"; return TakeStep.Interrupted; }
            return TakeStep.Running;
        }
    }

    internal static bool SafeInCircle(float cx, float cz, float r, float px, float pz, float killRange)
    {
        float dx = px - cx, dz = pz - cz;
        return Math.Sqrt(dx * dx + dz * dz) <= r - killRange;
    }

    internal static (float X, float Z) HoldPoint(float cx, float cz, float r, float fx, float fz, float step)
    {
        float dx = cx - fx, dz = cz - fz;
        float d = (float)Math.Sqrt(dx * dx + dz * dz);
        if (d < 1e-3f) return (fx, fz);
        float k = Math.Min(step, d) / d;
        return (fx + dx * k, fz + dz * k);
    }

    internal static string JoinNames(IList<string> names, string and)
    {
        if (names == null || names.Count == 0) return string.Empty;
        if (names.Count == 1) return names[0];
        return string.Join(", ", names.Take(names.Count - 1)) + and + names[names.Count - 1];
    }
}
#endif
