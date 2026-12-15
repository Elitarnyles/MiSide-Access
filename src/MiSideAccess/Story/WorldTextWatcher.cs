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

public static class WorldTextWatcher
{
    private sealed class State
    {
        public string Text;
        public string Read;
        public float ChangedAt;
        public bool OffviewSaid;
        public WorldText Source;
    }

    private static readonly Dictionary<string, State> States = new();
    private static readonly HashSet<string> ChatterSaid = new(StringComparer.Ordinal);
    private static float _chatterAt = float.NegativeInfinity;
    private const float ChatterGap = 4f;
    private static readonly List<WorldText> Buffer = new();
    private static float _scanAt = float.NegativeInfinity;
    private static bool _lookHeld;
    private static float _lookEndedAt = float.NegativeInfinity;

    public static string LastText { get; private set; }

    public static void Reset()
    {
        States.Clear();
        ChatterSaid.Clear();
        _chatterAt = float.NegativeInfinity;
        Buffer.Clear();
        _scanAt = float.NegativeInfinity;
        _lookHeld = false;
        _lookEndedAt = float.NegativeInfinity;
        LastText = null;
    }

    public static string CurrentText(string key)
    {
        if (key == null || !States.TryGetValue(key, out var st) || st.Text == null) return null;
        return Strings.T("walk.text_line", st.Source?.Prefix ?? string.Empty, st.Text);
    }

    public static void Tick()
    {
        var profile = SceneProfiles.Current;
        if (profile == null || !profile.HasWalking) return;
        if (!GameplayGate.InWalkFamily) return;

        float now = Time.realtimeSinceStartup;

        bool look = GameplayGate.Mode == GameplayMode.Hold && GameplayGate.Reason == "gate.look";
        if (_lookHeld && !look) _lookEndedAt = now;
        _lookHeld = look;

        if (now - _scanAt < 0.2f) return;
        _scanAt = now;

        Buffer.Clear();
        try { profile.CollectWorldTexts(Buffer); }
        catch (Exception ex) { ModLog.Verbose("WORLD-TEXT", ex.Message); return; }

        var seen = new HashSet<string>();
        foreach (var wt in Buffer)
        {
            seen.Add(wt.Key);
            if (!States.TryGetValue(wt.Key, out var st)) { st = new State(); States[wt.Key] = st; }
            st.Source = wt;
            if (wt.Text != st.Text)
            {
                ModLog.Line("WORLD-TEXT", $"{wt.Key}: {(wt.Text ?? "(znika)")}");
                st.Text = wt.Text;
                st.ChangedAt = now;
                st.OffviewSaid = false;
            }
            if (st.Text == null || st.Read == st.Text) continue;
            if (now - st.ChangedAt < wt.StableSeconds) continue;
            if (!Settings.SpeakWorldTextAuto.Value) continue;
            if (wt.Chatter)
            {
                if (ChatterSaid.Contains(st.Text)) { st.Read = st.Text; continue; }
                if (now - _chatterAt < ChatterGap || !Readable(wt)) continue;
                st.Read = st.Text;
                ChatterSaid.Add(st.Text);
                _chatterAt = now;
                Read(wt, chatter: true);
                continue;
            }
            if (GameplayGate.Mode == GameplayMode.Hold && look) continue;
            if (GameplayGate.Mode == GameplayMode.Hold && GameplayGate.Reason == "gate.animation" && !wt.ReadDuringAnimation) continue;

            bool forced = now - _lookEndedAt < 1.5f && InView(wt, 35f, 12f);
            if (wt.ReadOnAppear || forced || Readable(wt))
            {
                st.Read = st.Text;
                Read(wt);
                continue;
            }

            if (!st.OffviewSaid && SameRoom(wt))
            {
                st.OffviewSaid = true;
                int hour = Geo.HourOf(WorldRefs.FeetOrZero, wt.Position, Look.Yaw);
                string what = Strings.T(st.Read == null ? "walk.text_new" : "walk.text_changed", Lang.Lower(wt.Prefix ?? string.Empty));
                string text = Strings.T("walk.text_offview", what, hour);
                ModLog.Line("WORLD-TEXT", $"{wt.Key}: poza polem widzenia, godzina {hour}");
                Speech.Say(text, interrupt: false, context: "world-text", valid: Speech.NoReturn);
            }
        }

        foreach (var kv in States)
            if (!seen.Contains(kv.Key) && kv.Value.Text != null) { kv.Value.Text = null; kv.Value.ChangedAt = now; }
    }

    private static void Read(WorldText wt, bool chatter = false)
    {
        string text = Strings.T("walk.text_line", wt.Prefix, wt.Text);
        LastText = text;
        ModLog.Line("WORLD-TEXT", $"czytam {wt.Key}: {wt.Text}");
        if (chatter)
        {
            Speech.Say(text, interrupt: false, context: "world-text", valid: Speech.NoReturn);
            History.Add(text);
            return;
        }
        string key = wt.Key, shown = wt.Text;
        Speech.Say(text, interrupt: false, context: "world-text", allowRepeat: true,
            valid: () => States.TryGetValue(key, out var st) && st.Text == shown);
        History.Add(text);
    }

    private static bool SameRoom(WorldText wt)
    {
        var p = SceneProfiles.Current;
        if (p == null) return false;
        string room = Targets.PlayerRoom;
        string at = null;
        try { at = p.RoomOf(wt.Position); } catch { }
        return room != null && at == room;
    }

    public static bool Readable(WorldText wt)
    {
        var p = SceneProfiles.Current;
        if (p == null) return false;
        if (wt.CustomVisible != null)
        {
            try { return wt.CustomVisible(); } catch { return false; }
        }
        if (Darkness.Active && !Darkness.Sees(wt.Position, wt.Go)) return false;
        string room = Targets.PlayerRoom;
        string at = null;
        try { at = p.RoomOf(wt.Position); } catch { }
        bool doorless = false;
        try { doorless = p.Doors == null || p.Doors.Count == 0; } catch { }
        if (room != null && at != null && room != at && !doorless)
        {
            var (comp, _) = Targets.DoorBetween(room, at);
            bool open = false;
            try { open = comp != null && Mathf.Abs(comp.angleNow) > 5f; } catch { }
            if (!open) return false;
        }
        return InView(wt, 60f, wt.ReadDistance);
    }

    private static bool InView(WorldText wt, float maxAngle, float maxDist)
    {
        var eyes = WorldRefs.Eyes;
        var cam = WorldRefs.CameraT;
        if (!eyes.HasValue) return false;
        var d = wt.Position - eyes.Value;
        if (d.magnitude > maxDist) return false;
        if (d.magnitude < 3f) maxAngle = Mathf.Max(maxAngle, 100f);
        Vector3 fwd;
        try { fwd = cam != null ? cam.forward : Quaternion.Euler(Look.Pitch, Look.Yaw, 0f) * Vector3.forward; }
        catch { fwd = Vector3.forward; }
        if (Vector3.Angle(fwd, d) > maxAngle) return false;
        return Sight.Clear(eyes.Value, wt.Position, wt.Go);
    }
}
