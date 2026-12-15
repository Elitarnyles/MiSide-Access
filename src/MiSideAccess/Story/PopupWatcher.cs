using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Story;

public static class PopupWatcher
{
    private static readonly string[] Names = { "InterfaceAchievement(Clone)", "InterfaceCloth(Clone)" };
    private static readonly HashSet<int> Read = new();
    private static float _at = float.NegativeInfinity;

    public static int Count { get; private set; }

    public static void Reset()
    {
        _at = float.NegativeInfinity;
    }

    public static void Tick()
    {
        if (!SceneKind.IsGameplay && !SceneKind.IsMenu && !SceneKind.IsLoading) return;
        float now = Time.realtimeSinceStartup;
        if (now - _at < 0.25f) return;
        _at = now;
        foreach (var name in Names)
        {
            GameObject go = null;
            try { go = GameObject.Find(name); } catch { }
            if (go == null) continue;
            int id;
            try { id = go.GetInstanceID(); } catch { continue; }
            if (Read.Contains(id)) continue;
            string text = TextOf(go);
            if (text == null) continue;
            Read.Add(id);
            Count++;
            string line = Strings.T("popup.line", text);
            ModLog.Line("POPUP", $"{name}: {text}");
            var shown = go;
            Speech.Say(line, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1,
                valid: () => { try { return WorldRefs.Alive(shown) && shown.activeInHierarchy; } catch { return false; } });
            History.Add(line);
        }
    }

    private static string TextOf(GameObject go)
    {
        try
        {
            var parts = new List<string>();
            foreach (var t in go.GetComponentsInChildren<UnityEngine.UI.Text>(false))
            {
                string s = UiText.Collapse(t.text);
                if (s.Length == 0 || UiText.IsPrefabPlaceholder(s) || UiText.IsMissingTranslation(s)) continue;
                s = UiText.NormalizeCase(s).TrimEnd('.');
                string tr = null;
                if (Config.Settings.TranslateUntranslated.Value)
                {
                    tr = SceneProfiles.UntranslatedAny(s);
                }
                parts.Add(string.IsNullOrEmpty(tr) ? s : tr);
            }
            return parts.Count == 0 ? null : string.Join(". ", parts.Distinct());
        }
        catch { return null; }
    }
}
