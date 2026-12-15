using System;
#if FULL
using MiSideAccess.A11y.RealTime;
#endif
using MiSideAccess.Localization;
using UnityEngine;

namespace MiSideAccess.Story;

public static class BeatDirection
{
    private const float BehindDeg = 110f;

    public static string Apply(string text, Vector3 worldPos, bool noDirection = false)
    {
        if (string.IsNullOrEmpty(text)) return text;
        string label = noDirection ? null : Label(worldPos);
        int at = text.IndexOf("{0}", StringComparison.Ordinal);
        if (label == null) return at >= 0 ? text.Remove(at, 3) : text;
        string head = at >= 0 ? text.Substring(0, at) : string.Empty;
        string tail = at >= 0 ? text.Substring(at + 3) : text;
        return head + label + " " + Lang.LowerFirst(tail);
    }

    public static string Label(Vector3 worldPos)
    {
        try
        {
            var cam = PlayerCamera();
            if (cam == null) return null;
            var t = cam.transform;
            Vector3 fwd = t.forward; fwd.y = 0f;
            Vector3 to = worldPos - t.position; to.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f || to.sqrMagnitude < 0.04f) return null;
            float a = Vector3.SignedAngle(fwd, to, Vector3.up);
            float halfH = Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(0.1f, cam.aspect));
            if (Mathf.Abs(a) <= halfH) return null;
            if (Mathf.Abs(a) >= BehindDeg) return Strings.T("dir.behind");
            return Strings.T(a < 0f ? "dir.left" : "dir.right");
        }
        catch { return null; }
    }

    private static Camera PlayerCamera()
    {
#if FULL
        return FrameProbe.PlayerCamera();
#else
        try
        {
            var t = MiSideAccess.Game.WorldRefs.CameraT;
            if (t != null)
            {
                var c = t.GetComponent<Camera>();
                if (c == null) c = t.GetComponentInChildren<Camera>();
                if (c == null) c = t.GetComponentInParent<Camera>();
                if (c != null && c.isActiveAndEnabled) return c;
            }
        }
        catch { }
        try { return Camera.main; } catch { return null; }
#endif
    }
}
