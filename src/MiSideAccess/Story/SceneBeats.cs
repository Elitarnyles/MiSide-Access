using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Scenes;
using UnityEngine;

namespace MiSideAccess.Story;

public static class SceneBeats
{
    private static readonly HashSet<string> Fired = new();
    private static readonly Dictionary<string, float> Armed = new();

    public static void Reset()
    {
        Weights.RemoveAll(w => w.HeardAt >= 0f);
        foreach (var w in Weights) w.Old = true;
        Fired.Clear();
        Armed.Clear();
        _carry = null;
    }

    private sealed class Weight
    {
        public string Id, Text;
        public double Since;
        public float At, HeardAt = -1f;
        public bool Old;
        public bool StartLogged;
        public Func<bool> Valid;
        public bool KeyMoment;

        public bool StillValid()
        {
            if (Valid == null) return true;
            try { return Valid(); } catch { return false; }
        }
    }

    private const float WeightMaxAge = 90f;

    private static readonly List<Weight> Weights = new();

    public static bool Important(string id, string text, Func<bool> valid = null, bool speak = true, int maxReturns = -1, bool explain = true, bool preempt = false,
        bool keyMoment = false, bool cue = true)
    {
        if (string.IsNullOrWhiteSpace(text) || Fired.Contains(id)) return false;
        bool first = false;
        bool played = cue && A11y.RealTime.SpatialCues.Notice(id, out first);
        Fired.Add(id);
        ModLog.Line("BEAT", $"{id}: {text} (lokacja [{Game.SceneKind.BuildIndex}], waga{(keyMoment ? ", kluczowa chwila" : string.Empty)})");
        string say = text.Trim();
        if (played && first && explain) say += " " + Localization.Strings.T("rt.first_notice");
        LastImportantText = say;
        if (!Settings.SpeakSceneBeats.Value) return true;
        Speech.Track(say);
        if (keyMoment && maxReturns < 0) maxReturns = 1;
        Weights.Add(new Weight { Id = id, Text = say, Since = Speech.Clock - 0.05, At = Time.realtimeSinceStartup, Valid = valid, KeyMoment = keyMoment });
        if (speak) Speech.Say(say, interrupt: false, context: "scene", allowRepeat: true, valid: valid, important: true, maxReturns: maxReturns, preempt: preempt, keyMoment: keyMoment);
        History.Add(say);
        return true;
    }

    public static string LastImportantText { get; private set; }

    public static string UnheardWeight()
    {
        float now = Time.realtimeSinceStartup;
        for (int i = Weights.Count - 1; i >= 0; i--)
        {
            var w = Weights[i];
            if (w.HeardAt >= 0f || w.Old || now - w.At > WeightMaxAge || !w.StillValid()) continue;
            return w.Text;
        }
        return null;
    }

    public static string UnheardWeights()
    {
        float now = Time.realtimeSinceStartup;
        var parts = new List<string>();
        foreach (var w in Weights)
        {
            if (w.HeardAt >= 0f || w.Old || now - w.At > WeightMaxAge || !w.StillValid()) continue;
            parts.Add(w.Text);
        }
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    public static bool KeyMomentUnheard()
    {
        float now = Time.realtimeSinceStartup;
        foreach (var w in Weights) if (w.KeyMoment && w.HeardAt < 0f && !w.Old && now - w.At <= WeightMaxAge && w.StillValid()) return true;
        return false;
    }

    public static bool IsHeard(string id)
    {
        foreach (var w in Weights) if (w.Id == id && w.HeardAt >= 0f) return true;
        return false;
    }

    public static bool ContainsWeight(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (var w in Weights)
            if (w.HeardAt < 0f && !string.IsNullOrEmpty(w.Text) && text.Contains(w.Text, StringComparison.Ordinal)) return true;
        return false;
    }

    private static void WeightTick()
    {
        float now = Time.realtimeSinceStartup;
        for (int i = Weights.Count - 1; i >= 0; i--)
        {
            var w = Weights[i];
            if (w.HeardAt >= 0f) continue;
            if (!w.StartLogged)
            {
                double? st = Speech.RawStartOfContaining(w.Text, w.Since);
                if (st.HasValue && Speech.Clock >= st.Value)
                {
                    w.StartLogged = true;
                    ModLog.Line("WEIGHT-START", FormattableString.Invariant($"{w.Id}: zaczęło brzmieć {st.Value - (w.Since + 0.05):F1} s po zdarzeniu"));
                }
            }
            if (Speech.HeardFully(w.Text, w.Since))
            {
                w.HeardAt = now;
                ModLog.Line("WEIGHT-HEARD", FormattableString.Invariant($"{w.Id}: wybrzmiało w całości {w.HeardAt - w.At:F1} s po zdarzeniu"));
                if (w.Old) Weights.RemoveAt(i);
                continue;
            }
            if (w.Valid != null && !w.StillValid())
            {
                ModLog.Line("WEIGHT-STALE", FormattableString.Invariant($"{w.Id}: nieaktualne, zanim wybrzmiało w całości ({now - w.At:F1} s po zdarzeniu; warunek ważności)"));
                Weights.RemoveAt(i);
                continue;
            }
            if (w.Old && Speech.DroppedByLocationChange(w.Text))
            {
                ModLog.Line("WEIGHT-STALE", FormattableString.Invariant($"{w.Id}: nieaktualne, zanim wybrzmiało w całości ({now - w.At:F1} s po zdarzeniu; lokacja się zmieniła, przerwane zdanie nie wraca)"));
                Weights.RemoveAt(i);
                continue;
            }
            if (w.Old && now - w.At > 30f)
            {
                ModLog.Line("WEIGHT-UNHEARD", $"{w.Id}: zdanie wagi nie wybrzmiało w całości w 30 s (lokacja się zmieniła): {w.Text}");
                Weights.RemoveAt(i);
            }
        }
    }

    private static ISceneProfile _carry;
    private static float _carryUntil;

    public static void CarryFrom(ISceneProfile prev)
    {
        _carry = prev;
        _carryUntil = Time.realtimeSinceStartup + 4f;
        if (prev != null) ModLog.Line("BEAT-CARRY", $"profil sceny [{prev.BuildIndex}] opisuje jeszcze przejście (do 4 s)");
    }

    public static void Tick()
    {
        if (Weights.Count > 0) WeightTick();
        if (_carry != null)

        {
            if (Time.realtimeSinceStartup > _carryUntil) _carry = null;
            else { try { _carry.CarryOverBeats(); } catch { } }
        }
        var p = SceneProfiles.Current;
        if (p == null || !p.HasWalking) return;
        if (!Gameplay.GameplayGate.InCoveredScene) return;
        p.TickBeats();
    }

    public static bool HasFired(string id) => Fired.Contains(id);

    public static bool Once(string id, string text, bool history = true, Func<bool> valid = null, int maxReturns = -1)
    {
        if (!Fired.Add(id)) return false;
        Emit(id, text, history, valid, maxReturns);
        return true;
    }

    public static bool After(string id, bool condition, float delay, Func<string> text)
    {
        if (Fired.Contains(id)) return false;
        float now = Time.realtimeSinceStartup;
        if (!condition) { Armed.Remove(id); return false; }
        if (!Armed.TryGetValue(id, out float since)) { Armed[id] = now; since = now; }
        if (now - since < delay) return false;
        Fired.Add(id);
        Emit(id, text());
        return true;
    }

    public static void Skip(string id) => Fired.Add(id);

    private static void Emit(string id, string text, bool history = true, Func<bool> valid = null, int maxReturns = -1)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        ModLog.Line("BEAT", $"{id}: {text} (lokacja [{Game.SceneKind.BuildIndex}])");
        if (!Settings.SpeakSceneBeats.Value) return;
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, valid: valid, maxReturns: maxReturns);
        if (history) History.Add(text);
    }
}
