using MiSideAccess.Game;
using MiSideAccess.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.UI;

public static class AchievementEntry
{
    public const string HiddenText = "???";

    private const string PrefabText = "NAME";

    private const string PlaceholderSprite = "Achievement None";

    public static bool Is(GameObject go)
    {
        if (go == null) return false;
        try { return go.transform.Find("TextName") != null && go.transform.Find("Icon/Image") != null; }
        catch { return false; }
    }

    public static string ShownText(GameObject go) => UiText.ChildText(go, "TextName");

    public static bool NameHidden(GameObject go) => UiText.Collapse(ShownText(go) ?? string.Empty) == HiddenText;

    public static string Label(GameObject go, bool force, out bool ready)
    {
        ready = true;
        string clean = UiText.Collapse(ShownText(go) ?? string.Empty);
        if (clean == HiddenText) return Strings.T("ach.hidden_name");

        if (clean.Length == 0 || clean == PrefabText || UiText.IsPrefabPlaceholder(clean))
        {
            if (!force) { ready = false; return null; }
            return Strings.T("msg.unlabelled");
        }
        return UiText.NormalizeCase(clean);
    }

    public static bool? Got(GameObject go)
    {
        try
        {
            var t = go.transform.Find("Icon/Image");
            var img = t == null ? null : t.GetComponent<Image>();
            var sp = img == null ? null : img.sprite;
            if (sp != null)
            {
                IntPtr none = IntPtr.Zero;
                try
                {
                    var noComplete = GameRefs.Menu?.spriteAchievementNoComplete;
                    if (noComplete != null) none = noComplete.Pointer;
                }
                catch { }
                if (none != IntPtr.Zero && sp.Pointer == none) return false;
                if (sp.name == PlaceholderSprite) return false;
                return true;
            }
        }
        catch { }

        try { if (NameHidden(go)) return false; } catch { }
        return null;
    }

    public static string StateWord(GameObject go)
    {
        bool? got = Got(go);
        return got == null ? null : Strings.T(got.Value ? "state.ach_got" : "state.ach_not");
    }
}
