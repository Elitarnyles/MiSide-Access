using Il2Cpp;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone;

public static class PhoneText
{
    public const string UiFile = "Location 1";

    public static string Game(string file, int line1, string fallbackKey)
    {
        try
        {
            string s = GameText.Line(file, line1 - 1);
            s = UiText.Collapse(s ?? string.Empty);
            if (s.Length > 0 && !UiText.IsMissingTranslation(s)) return UiText.NormalizeCase(s);
        }
        catch { }
        return fallbackKey == null ? null : Strings.T(fallbackKey);
    }

    public static string Ui(int line1, string fallbackKey) => Game(UiFile, line1, fallbackKey);

    public static string Localized(GameObject go, bool children = true)
    {
        if (go == null) return null;
        try
        {
            Localization_UIText loc = children ? go.GetComponentInChildren<Localization_UIText>(true) : go.GetComponent<Localization_UIText>();
            if (loc == null) return null;
            string s = GameText.Of(loc);
            s = UiText.Collapse(s ?? string.Empty);
            if (s.Length == 0 || UiText.IsMissingTranslation(s)) return null;
            return UiText.NormalizeCase(s);
        }
        catch { return null; }
    }

    public static string ChildText(GameObject go)
    {
        if (go == null) return null;
        try
        {
            foreach (var t in go.GetComponentsInChildren<UnityEngine.UI.Text>(false))
            {
                if (t == null) continue;
                string s = UiText.Collapse(t.text);
                if (s.Length == 0 || UiText.IsPrefabPlaceholder(s) || UiText.IsMissingTranslation(s)) continue;
                return UiText.NormalizeCase(s);
            }
        }
        catch { }
        return null;
    }

    public static string IconSprite(GameObject go)
    {
        if (go == null) return null;
        try
        {
            var icon = go.transform.Find("Icon");
            var img = (icon != null ? icon.GetComponent<UnityEngine.UI.Image>() : null) ?? go.GetComponent<UnityEngine.UI.Image>();
            var spr = img?.sprite;
            return spr == null ? null : spr.name;
        }
        catch { return null; }
    }

    public static string IconKey(string sprite)
    {
        if (string.IsNullOrWhiteSpace(sprite)) return null;
        string s = sprite.Replace('_', ' ').Trim().ToLowerInvariant();
        while (s.Contains("  ")) s = s.Replace("  ", " ");
        return s;
    }

    public static string IconName(GameObject go)
    {
        string key = IconKey(IconSprite(go));
        if (key == null) return null;

        switch (key)
        {
            case "food": return Ui(3, null);
            case "furns": return Ui(4, null);
            case "room": return Ui(5, null);
            case "clothes": return Ui(6, null);
            case "toys": return Ui(7, null);
            case "upgrade": return Ui(8, null);
            case "store": return Ui(1, "phone.screen.shop");
            case "games": return Ui(30, "phone.screen.games");
        }

        return Strings.TryGet("phone.icon." + key, out string name) ? name : null;
    }

    public static string RoomName(int index)
    {
        string key = "phone.room." + index;
        return Strings.Has(key) ? Strings.T(key) : Strings.T("phone.room.1");
    }

    public static string Cap(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return char.ToUpperInvariant(s[0]) + s[1..];
    }

    public static Vector2? ScreenPos(GameObject go)
    {
        if (go == null) return null;
        try
        {
            float w = Screen.width, h = Screen.height;
            if (w <= 0 || h <= 0) return null;

            var rt = go.GetComponent<RectTransform>();
            if (rt != null)
            {
                var canvas = go.GetComponentInParent<Canvas>();
                Camera cam = null;
                if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;
                var corners = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>(4);
                rt.GetWorldCorners(corners);
                Vector3 center = (corners[0] + corners[2]) * 0.5f;
                if (canvas != null && canvas.renderMode == RenderMode.WorldSpace)
                {
                    var c3 = PhoneRefs.Camera;
                    if (c3 == null) return null;
                    var vp = c3.WorldToViewportPoint(center);
                    if (vp.z <= 0) return null;
                    return new Vector2(vp.x, vp.y);
                }
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, center);
                return new Vector2(sp.x / w, sp.y / h);
            }

            var camera = PhoneRefs.Camera;
            if (camera == null) return null;
            Vector3 pos = go.transform.position;
            var col = go.GetComponent<Collider>();
            if (col != null && col.enabled) pos = col.bounds.center;
            else
            {
                var r = go.GetComponent<Renderer>();
                if (r != null) pos = r.bounds.center;
            }
            var v = camera.WorldToViewportPoint(pos);
            if (v.z <= 0) return null;
            return new Vector2(v.x, v.y);
        }
        catch { return null; }
    }

    public static string PositionWords(Vector2 p)
    {
        string hx = p.x < 0.36f ? Strings.T("pos.left") : p.x > 0.64f ? Strings.T("pos.right") : Strings.T("pos.center");
        string vy = p.y > 0.5f ? Strings.T("pos.top") : Strings.T("pos.bottom");
        return Strings.T("pos.both", hx, vy);
    }

    public static int RoomOf(Tamagotchi_Main tm, Vector3 world)
    {
        try
        {
            var rooms = tm.rooms;
            if (rooms == null || rooms.Length == 0) return -1;
            float x = world.x;
            var house = tm.objectHouse;
            if (house != null) x = house.transform.InverseTransformPoint(world).x;
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < rooms.Length; i++)
            {
                var r = rooms[i];
                if (r == null) continue;
                float d = Math.Abs(r.cameraPositionX - x);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }
        catch { return -1; }
    }

    public static string LogPath(GameObject go) => UiText.PathOf(go);
}
