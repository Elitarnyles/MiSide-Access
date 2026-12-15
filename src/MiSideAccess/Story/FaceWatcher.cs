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

public static class FaceWatcher
{
    private sealed class State
    {
        public int? Last;
        public string LastWord;
        public float SaidAt = float.NegativeInfinity;
    }

    private static readonly Dictionary<string, State> States = new(StringComparer.Ordinal);
    private static float _tickAt = float.NegativeInfinity;

    private const float Period = 0.15f;
    private const float MinGap = 4f;
    private const float MaxDistance = 6f;

    public static void Reset()
    {
        States.Clear();
        _tickAt = float.NegativeInfinity;
    }

    public static void NoteSaid(string key, string word)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(word)) return;
        if (!States.TryGetValue(key, out var s)) { s = new State(); States[key] = s; }
        s.LastWord = word;
        s.SaidAt = Time.realtimeSinceStartup;
        ModLog.Line("FACE", $"{key}: mina opisana zdaniem sceny ({word}); FaceWatcher jej nie powtórzy");
    }

    public static string Word(int? face)
    {
        if (!face.HasValue) return null;
        string key = "face." + face.Value;
        return Strings.Has(key) ? Strings.T(key) : null;
    }

    public static string NowText(CharacterDef d)
    {
        if (d?.Face == null || !Settings.DescribeFaces.Value) return null;
        if (!CharacterSight.InView(d.Key)) return null;
        int? face = null;
        try { face = d.Face(); } catch { }
        string w = Word(face);
        return w == null ? null : Strings.T("face.now", w);
    }

    public static void Tick()
    {
        if (!GameplayGate.InWalkFamily) return;
        float now = Time.realtimeSinceStartup;
        if (now - _tickAt < Period) return;
        _tickAt = now;
        IReadOnlyList<CharacterDef> defs;
        try { defs = SceneProfiles.Current?.Characters; } catch { return; }
        if (defs == null || defs.Count == 0) return;

        foreach (var d in defs)
        {
            if (d.Face == null) continue;
            if (!States.TryGetValue(d.Key, out var s)) { s = new State(); States[d.Key] = s; }
            int? face = null;
            try { if (d.Present?.Invoke() ?? false) face = d.Face(); } catch { }
            if (face == s.Last) continue;
            s.Last = face;
            string word = Word(face);
            ModLog.Line("FACE", $"{d.Name}: mina {(face.HasValue ? face.Value.ToString() : "zwykła")}{(word != null ? " (" + word + ")" : string.Empty)}");
            if (face.HasValue && word == null && !Strings.Has("face." + face.Value)) ModLog.Line("FACE-UNKNOWN", $"{d.Name}: mina {face.Value} bez słowa w słowniku moda");
            if (word == null || !Settings.DescribeFaces.Value) continue;
            if (word == s.LastWord && now - s.SaidAt < 30f) continue;
            if (now - s.SaidAt < MinGap) continue;
            if (Look.LookingAround) continue;
            if (!CharacterSight.InView(d.Key)) { ModLog.Line("FACE", $"{d.Name}: poza kadrem, bez zdania"); continue; }
            var f = d.Feet?.Invoke();
            var me = WorldRefs.FeetOrZero;
            if (f.HasValue && new Vector2(f.Value.x - me.x, f.Value.z - me.z).magnitude > MaxDistance) { ModLog.Line("FACE", $"{d.Name}: za daleko, bez zdania"); continue; }
            s.LastWord = word;
            s.SaidAt = now;
            string text = Strings.T("face.line", d.Name, word);
            string key = d.Key;
            int? said = face;
            ModLog.Line("FACE", $"{d.Name}: zdanie: {text}");
            Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true,
                valid: () => States.TryGetValue(key, out var st) && st.Last == said && CharacterSight.InView(key));
        }
    }
}
