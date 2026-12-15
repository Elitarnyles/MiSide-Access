using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class KeyHintWatcher
{
    private static readonly List<Interface_KeyHint_Key> Found = new();
    private static readonly HashSet<IntPtr> Said = new();
    private static readonly Dictionary<IntPtr, float> HiddenSince = new();
    private static float _scanAt = float.NegativeInfinity;
    private static string _setSig = string.Empty;
#if FULL
    private static string _pendingSig;
    private static float _pendingAt;
    private static readonly HashSet<string> OptionalSaid = new(StringComparer.OrdinalIgnoreCase);
#endif

    private const float ReturnAfter = 1f;

    public static string LastHint { get; private set; }

    public static void Reset()
    {
        Found.Clear();
        Said.Clear();
        HiddenSince.Clear();
        _scanAt = float.NegativeInfinity;
        _setSig = string.Empty;
#if FULL
        _pendingSig = null;
        OptionalSaid.Clear();
#endif
        LastHint = null;
    }

    private static void Scan()
    {
        float now = Time.realtimeSinceStartup;
        if (now - _scanAt < 0.4f) return;
        _scanAt = now;
        Found.Clear();
        try
        {
            foreach (var h in UnityEngine.Object.FindObjectsOfType<Interface_KeyHint_Key>())
                if (h != null && SceneKind.InLocation(h.gameObject)) Found.Add(h);
        }
        catch { }
    }

    private static bool IsVisible(Interface_KeyHint_Key h)
    {
        try
        {
            if (!WorldRefs.Alive(h) || !h.gameObject.activeInHierarchy || h.hide) return false;
            if (h.button3D)
            {
                float hideAt = h.distanceHide;
                if (hideAt > 0f)
                {
                    var cam = WorldRefs.CameraT;
                    if (cam != null && Vector3.Distance(cam.position, h.transform.position) > hideAt) return false;
                }
            }
            return true;
        }
        catch { return false; }
    }

    private static (string Key, string Description) TextOf(Interface_KeyHint_Key h)
    {
        string key = null, desc = null;
        try { key = UiText.Collapse(h.textKey?.text ?? string.Empty); } catch { }
        try { desc = UiText.Collapse(h.textDescription?.text ?? string.Empty); } catch { }
        if (string.IsNullOrEmpty(key)) { try { key = h.nameKey; } catch { } }
        if (string.IsNullOrEmpty(desc) || UiText.IsPrefabPlaceholder(desc))
        {
            try { desc = UiText.Collapse(GameText.Line(h.nameFile, h.indexString) ?? string.Empty); } catch { }
        }
        key = KeyName((key ?? string.Empty).Trim().ToUpperInvariant());
        desc = UiText.NormalizeCase(desc ?? string.Empty);
        try
        {
            string tr = Lang.UntranslatedAllowed ? Scenes.SceneProfiles.Current?.Untranslated(desc) : null;
            if (!string.IsNullOrEmpty(tr)) desc = tr;
        }
        catch { }
        if (Locked(h))
        {
            string note = null;
            try { note = Scenes.SceneProfiles.Current?.LockedHintNote; } catch { }
            if (!string.IsNullOrEmpty(note)) desc += note;
        }
        try
        {
            string extra = Scenes.SceneProfiles.Current?.HintNote(h);
            if (!string.IsNullOrEmpty(extra)) desc += extra;
        }
        catch { }
        return (key, desc);
    }

    public static string KeyName(string key)
    {
        switch (key)
        {
            case "SPACE": return Strings.T("key.space");
            case "RETURN":
            case "ENTER": return Strings.T("key.enter");
            case "ESCAPE": return Strings.T("key.escape");
            case "TAB": return Strings.T("key.tab");
            default: return key;
        }
    }

    private static bool Locked(Interface_KeyHint_Key h)
    {
        try
        {
            var t = h.transform.Find("Lock");
            return t != null && t.gameObject.activeInHierarchy;
        }
        catch { return false; }
    }

    public static bool VisibleNow(Interface_KeyHint_Key h) => IsVisible(h);

    public static (string Key, string Description) TextFor(Interface_KeyHint_Key h) => TextOf(h);

    private static bool Owned(Interface_KeyHint_Key h)
    {
        try { return Scenes.SceneProfiles.Current?.OwnsKeyHint(h) ?? false; }
        catch { return false; }
    }

    private static bool Optional(Interface_KeyHint_Key h)
    {
#if FULL
        try { return Scenes.SceneProfiles.Current?.HintOptional(h) ?? false; }
        catch { return false; }
#else
        return false;
#endif
    }

    private static int Order(string key) => key == "E" ? 0 : key == "Q" ? 1 : 2;

    private static List<(Interface_KeyHint_Key H, string Key, string Desc)> VisibleAll()
    {
        Scan();
        var list = new List<(Interface_KeyHint_Key, string, string)>();
        foreach (var h in Found)
        {
            if (!IsVisible(h)) continue;
            if (Owned(h)) continue;
            var (k, d) = TextOf(h);
            list.Add((h, k, d));
        }
        list.Sort((a, b) =>
        {
            int o = Order(a.Item2).CompareTo(Order(b.Item2));
            return o != 0 ? o : string.CompareOrdinal(a.Item2, b.Item2);
        });
        return list;
    }

    public static Interface_KeyHint_Key VisibleComponent()
    {
        var all = VisibleAll();
        return all.Count == 0 ? null : all[0].H;
    }

    public static Interface_KeyHint_Key VisibleComponent(string key)
    {
        foreach (var (h, k, _) in VisibleAll())
            if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) return h;
        return null;
    }

    public static (string Key, string Description)? VisibleHint()
    {
        var all = VisibleAll();
        if (all.Count == 0) return null;
        return (all[0].Key, all[0].Desc);
    }

    public static string Sentence(bool wait = false)
    {
        var all = VisibleAll();
        if (all.Count == 0) return null;
        string text;
        if (all.Count == 1)
            text = Strings.T(wait ? "walk.key_hint_wait" : "walk.key_hint", all[0].Key, all[0].Desc);
        else
        {
            string joined = string.Join(Strings.T("walk.key_hints_or"), all.Select(x => Strings.T("walk.hint_pair", x.Key, x.Desc)));
            text = Strings.T(wait ? "walk.key_hints_wait_multi" : "walk.key_hints_multi", joined);
        }
        return text;
    }

    public static string SentenceAnswer()
    {
#if FULL
        var all = VisibleAll();
        if (all.Count > 0 && all.All(x => Optional(x.H))) return null;
#endif
        string text = Sentence(wait: true);
        if (text == null) return null;
        foreach (var x in VisibleAll()) Said.Add(x.H.Pointer);
        LastHint = Sentence(false);
        _answeredAt = Time.realtimeSinceStartup;
        return text;
    }

    private static float _answeredAt = float.NegativeInfinity;

    private static bool StillShown(string text) => Sentence() == text;

    public static string AllVisibleText()
    {
        var all = VisibleAll();
        if (all.Count == 0) return null;
        return string.Join(", ", all.Select(x => Strings.T("walk.hint_pair", x.Key, x.Desc)));
    }

    public static void Tick()
    {
        if (!GameplayGate.InWalkFamily) return;
#if FULL
        try { if (WorldRefs.GameController?.isPaused ?? false) return; } catch { }
#endif
        float now = Time.realtimeSinceStartup;
        var all = VisibleAll();
        var ptrs = new HashSet<IntPtr>(all.Select(x => x.H.Pointer));

        foreach (var p in Said.ToList())
        {
            if (ptrs.Contains(p)) { HiddenSince.Remove(p); continue; }
            if (!HiddenSince.TryGetValue(p, out float since)) { HiddenSince[p] = now; continue; }
            if (now - since >= ReturnAfter) { Said.Remove(p); HiddenSince.Remove(p); }
        }

        string sig = string.Join(",", all.Select(x => x.H.Pointer.ToString("x")));
        if (sig == _setSig) return;
#if FULL
        if (sig != _pendingSig) { _pendingSig = sig; _pendingAt = now; return; }
        if (now - _pendingAt < 0.12f) return;
#endif
        _setSig = sig;
        if (all.Count == 0) { ModLog.Line("KEYHINT", "schowana"); return; }

        string text = Sentence();
        string spoken = text;
#if FULL
        bool allOptional = all.All(x => Optional(x.H));
        if (allOptional) spoken = text.TrimEnd('.') + Strings.T("hint.optional") + ".";
#endif
        LastHint = spoken;
        bool fresh = all.Any(x => !Said.Contains(x.H.Pointer));
#if FULL
        if (fresh && allOptional)
        {
            bool escape = false;
            try { escape = A11y.RealTime.EscapeGuide.Active || A11y.RealTime.GazeGuide.Active; } catch { }
            var names = all.Select(x => { try { return x.H.nameKey ?? x.Key; } catch { return x.Key; } }).ToList();
            if (escape || names.All(n => OptionalSaid.Contains(n)))
            {
                foreach (var x in all) Said.Add(x.H.Pointer);
                ModLog.Line("KEYHINT", escape ? "nieobowiązkowa w czasie ucieczki z automatem: cicho" : "nieobowiązkowa już padła w tej scenie: cicho");
                return;
            }
            foreach (var n in names) OptionalSaid.Add(n);
        }
#endif
        ModLog.Line("KEYHINT", spoken + (all.Count > 1 ? $" (naraz {all.Count})" : string.Empty) + (fresh ? string.Empty : " (bez nowych, cicho)"));
        if (!fresh) return;
        foreach (var x in all) Said.Add(x.H.Pointer);
        float queuedAt = now;
        Speech.Say(spoken, interrupt: false, context: "hint", allowRepeat: true, valid: () => StillShown(text) && _answeredAt < queuedAt);
        History.Add(spoken);
    }
}
