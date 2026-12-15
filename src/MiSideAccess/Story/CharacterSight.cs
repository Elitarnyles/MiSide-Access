using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Story;

public static class CharacterSight
{
    private sealed class State
    {
        public bool Present;
        public bool Pending;
        public string PendingActivity;
        public Vector3? LastFeet;
        public string LastWhy;
        public bool InView;
        public float SeenAt = float.NegativeInfinity;
        public float InViewSince = float.NegativeInfinity;
        public float DescribedAt = float.NegativeInfinity;
        public Vector3? DescribedFeet;
        public float SpokenAt = float.NegativeInfinity;
        public float HiddenUntil = float.NegativeInfinity;
        public bool Muted;
    }

    public static void Hide(string key, float seconds, string why)
    {
        var s = St(key);
        s.HiddenUntil = Time.realtimeSinceStartup + seconds;
        s.Pending = false;
        s.PendingActivity = null;
        ModLog.Line("SIGHT", $"{key}: bez zdań przez {seconds:F1} s ({why})");
    }

    public static void Mute(string key, bool on, string why)
    {
        var s = St(key);
        if (s.Muted == on) return;
        s.Muted = on;
        if (on) { s.Pending = false; s.PendingActivity = null; }
        ModLog.Line("SIGHT", $"{key}: zdania o zobaczeniu {(on ? "wyciszone" : "znowu czynne")} ({why})");
    }

    public static bool SpokenSince(string key, float since) => States.TryGetValue(key, out var s) && s.SpokenAt >= since && since >= 0f;

    public static void NoteDescribed(string key)
    {
        var s = St(key);
        s.DescribedAt = Time.realtimeSinceStartup;
        try { s.DescribedFeet = Def(key)?.Feet?.Invoke(); } catch { s.DescribedFeet = null; }
    }

    private static readonly Dictionary<string, State> States = new(StringComparer.Ordinal);
    private static float _tickAt = float.NegativeInfinity;

    private const float Period = 0.1f;
    private const float JumpMeters = 1.5f;
    private const float MaxDistance = 12f;
    private const float EdgeFrom = 0.7f;
    private static readonly float[] BodyHeights = { 0.5f, 1.1f, 1.5f };

    public static void Reset()
    {
        States.Clear();
        _tickAt = float.NegativeInfinity;
    }

    public static string KeyOf(CharacterDef d) => "char:" + d.Key;

    private static State St(string key)
    {
        if (!States.TryGetValue(key, out var s)) { s = new State(); States[key] = s; }
        return s;
    }

    private static IReadOnlyList<CharacterDef> Defs
    {
        get
        {
            try { return SceneProfiles.Current?.Characters ?? Array.Empty<CharacterDef>(); }
            catch { return Array.Empty<CharacterDef>(); }
        }
    }

    private static CharacterDef Def(string key) => Defs.FirstOrDefault(d => d.Key == key);

    public static void Show(string key, string activity = null, string why = "profil")
    {
        var d = Def(key);
        if (d == null) return;
        var s = St(key);
        s.Pending = true;
        s.PendingActivity = activity;
        s.LastWhy = why;
        ModLog.Line("SIGHT", $"{d.Name}: czeka na zobaczenie ({why}){(activity != null ? ": " + activity : string.Empty)}");
        if (!s.Muted && !Look.LookingAround && Visible(d, out float ang, out float dist, out int edge))
            Speak(d, s, ang, dist, edge);
    }

    public static bool InView(string key, bool edgeToo = true)
    {
        var d = Def(key);
        if (d == null) return false;
        return Visible(d, out _, out _, out int edge) && (edgeToo || edge == 0);
    }

    public static float InViewFor(string key)
    {
        if (!States.TryGetValue(key, out var s) || !s.InView) return 0f;
        return Time.realtimeSinceStartup - s.InViewSince;
    }

    public static bool IsPending(string key) => States.TryGetValue(key, out var s) && s.Pending;

    public static IEnumerable<string> InViewNow(float centerFraction)
    {
        foreach (var d in Defs)
        {
            if (!Visible(d, out float ang, out _, out _)) continue;
            float half = HalfAngles().H;
            if (half > 0f && Mathf.Abs(ang) > half * centerFraction) continue;
            var s = St(d.Key);
            if (s.Pending)
            {
                s.Pending = false;
                s.PendingActivity = null;
                ModLog.Line("SIGHT", $"{d.Name}: zobaczona przy rozglądaniu, kąt {ang:F0}");
            }
            s.SeenAt = Time.realtimeSinceStartup;
            yield return d.Name;
        }
    }

    public static void Tick()
    {
        if (!GameplayGate.InWalkFamily) return;
        var defs = Defs;
        if (defs.Count == 0) return;
        float now = Time.realtimeSinceStartup;
        bool full = now - _tickAt >= Period;
        if (full) _tickAt = now;

        foreach (var d in defs)
        {
            var s = St(d.Key);
            if (!full)
            {
                if (!s.Pending || !s.Present || s.Muted || Look.LookingAround) continue;
                if (Visible(d, out float pa, out float pd, out int pe)) Speak(d, s, pa, pd, pe);
                continue;
            }
            bool present = false;
            try { present = d.Present?.Invoke() ?? false; } catch { }
            Vector3? feet = null;
            try { feet = present ? d.Feet?.Invoke() : null; } catch { }

            if (present && !s.Present)
            {
                s.Pending = true;
                s.PendingActivity = null;
                s.LastWhy = "pojawienie się";
                ModLog.Line("SIGHT", $"{d.Name}: w świecie, czeka na zobaczenie");
            }
            if (!present && s.Present)
            {
                s.Pending = false;
                s.InView = false;
                ModLog.Line("SIGHT", $"{d.Name}: znika ze świata");
            }
            s.Present = present;
            if (!present) { s.LastFeet = null; continue; }

            if (feet.HasValue && s.LastFeet.HasValue)
            {
                var a = feet.Value; var b = s.LastFeet.Value;
                float jump = new Vector2(a.x - b.x, a.z - b.z).magnitude;
                if (jump > JumpMeters)
                {
                    s.Pending = true;
                    s.PendingActivity = null;
                    s.LastWhy = "przeniesienie";
                    ModLog.Line("SIGHT", $"{d.Name}: przeniesiona o {jump:F1} m do {a.x:F2};{a.z:F2}, czeka na zobaczenie");
                }
            }
            s.LastFeet = feet;

            bool vis = Visible(d, out float ang, out float dist, out int edge);
            if (vis != s.InView)
            {
                s.InView = vis;
                if (vis) s.InViewSince = now;
                ModLog.Line("SIGHT", $"{d.Name}: {(vis ? "w kadrze" : "poza kadrem")}, kąt {ang:F0}, {dist:F1} m{(edge != 0 ? ", skraj" : string.Empty)}");
            }
            if (!s.Pending || !vis) continue;
            if (s.Muted) { s.Pending = false; continue; }
            if (Look.LookingAround) continue;
#if FULL
            Vector3? atNow = null;
            try { atNow = d.Feet?.Invoke(); } catch { }
            if (atNow.HasValue && !A11y.RealTime.EscapeGuide.SightAllowed(atNow.Value))
            {
                s.Pending = false;
                ModLog.Line("SIGHT", $"{d.Name}: w kadrze w czasie ucieczki, poza drogą automatu: bez zdania");
                continue;
            }
#endif
            Speak(d, s, ang, dist, edge);
        }
    }

    private static void Speak(CharacterDef d, State s, float ang, float dist, int edge)
    {
        float now = Time.realtimeSinceStartup;
        s.Pending = false;
        s.SeenAt = now;
        bool explicitActivity = !string.IsNullOrEmpty(s.PendingActivity);
        string activity = s.PendingActivity;
        s.PendingActivity = null;
        if (string.IsNullOrEmpty(activity)) { try { activity = d.Activity?.Invoke(); } catch { } }
        var feet = WorldRefs.FeetOrZero;
        Vector3 at = feet;
        try { at = d.Feet?.Invoke() ?? feet; } catch { }

        if (!explicitActivity && now - s.DescribedAt < 25f && s.DescribedFeet.HasValue
            && new Vector2(at.x - s.DescribedFeet.Value.x, at.z - s.DescribedFeet.Value.z).magnitude < 0.5f)
        {
            ModLog.Line("SIGHT", $"{d.Name}: zobaczona ({s.LastWhy}), bez zdania: opis zdarzenia powiedział to {now - s.DescribedAt:F0} s temu");
            return;
        }

        int hour = Geo.HourOf(feet, at, Look.Yaw);
        string edgeText = edge < 0 ? Strings.T("sight.edge_left") : edge > 0 ? Strings.T("sight.edge_right") : string.Empty;
        string act = string.IsNullOrEmpty(activity) ? string.Empty : ", " + activity.Trim().TrimEnd('.');
        string text = dist < 0.5f
            ? Strings.T("sight.line_close", d.Name, edgeText, act)
            : Strings.T("sight.line", d.Name, Geo.Meters(dist), Geo.HourAt(hour), edgeText, act);

        string recent = Speech.RecentText("walk-nav", 0.6);
        if (recent != null && recent.Contains(d.Name))
        {
            if (string.IsNullOrEmpty(activity))
            {
                ModLog.Line("SIGHT", $"{d.Name}: zobaczona, bez zdania: odpowiedź na klawisz już ją nazwała");
                return;
            }
            text = Strings.T("sight.activity_only", d.Name, activity.Trim().TrimEnd('.'));
        }
        ModLog.Line("SIGHT", $"{d.Name}: zdanie ({s.LastWhy}), kąt {ang:F0}, {dist:F1} m: {text}");
        s.SpokenAt = now;
        string key = d.Key;
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, valid: () => InView(key));
        History.Add(text);
    }

    private static (float H, float V) HalfAngles()
    {
        float vfov = 60f, aspect = 16f / 9f;
        try
        {
            var cam = WorldRefs.CameraT?.GetComponent<Camera>();
            if (cam != null) { vfov = cam.fieldOfView; aspect = cam.aspect; }
        }
        catch { }
        float halfV = vfov * 0.5f;
        float halfH = Mathf.Atan(Mathf.Tan(halfV * Mathf.Deg2Rad) * aspect) * Mathf.Rad2Deg;
        return (halfH, halfV);
    }

    private static bool Visible(CharacterDef d, out float angle, out float distance, out int edge)
    {
        angle = 0f; distance = 0f; edge = 0;
        try
        {
            if (States.TryGetValue(d.Key, out var hs) && Time.realtimeSinceStartup < hs.HiddenUntil) return false;
            if (!(d.Present?.Invoke() ?? false)) return false;
            var feetN = d.Feet?.Invoke();
            if (!feetN.HasValue) return false;
            var cam = WorldRefs.CameraT;
            var eyes = WorldRefs.Eyes;
            if (cam == null || !eyes.HasValue) return false;
            var me = WorldRefs.FeetOrZero;
            var f = feetN.Value;
            distance = new Vector2(f.x - me.x, f.z - me.z).magnitude;
            if (distance > MaxDistance) return false;
            var (halfH, halfV) = HalfAngles();
            GameObject body = null;
            try { body = d.Body?.Invoke(); } catch { }
            bool any = false;
            float bestAbs = float.MaxValue;
            bool dark = Darkness.Active;
            foreach (float h in BodyHeights)
            {
                var p = f + Vector3.up * h;
                var local = cam.InverseTransformPoint(p);
                if (local.z <= 0.05f) continue;
                float ax = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                float ay = Mathf.Atan2(local.y, local.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(ax) > halfH || Mathf.Abs(ay) > halfV) continue;
                if (!Sight.Clear(eyes.Value, p, body)) continue;
                if (dark && !Darkness.Sees(p, body)) continue;
                any = true;
                if (Mathf.Abs(ax) < bestAbs) { bestAbs = Mathf.Abs(ax); angle = ax; }
            }
            if (!any) return false;
            if (halfH > 0f && bestAbs >= halfH * EdgeFrom) edge = angle < 0f ? -1 : 1;
            return true;
        }
        catch { return false; }
    }

    public static string Report(string key)
    {
        var d = Def(key);
        if (d == null) return "brak postaci";
        bool vis = Visible(d, out float ang, out float dist, out int edge);
        return $"{d.Name}: {(vis ? "w kadrze" : "poza kadrem")}, kąt {ang:F0}, {dist:F1} m{(edge != 0 ? ", skraj" : string.Empty)}{(IsPending(key) ? ", czeka" : string.Empty)}";
    }

    internal static void Trace(string text)
    {
        if (Settings.DevWalkRun.Value) ModLog.Line("SIGHT", text);
    }
}
