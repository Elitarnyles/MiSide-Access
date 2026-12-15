#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Scenes.RealRoom;

internal sealed class RealRoomLayout
{
    private readonly int _sceneIndex;
    private Transform _furniture;
    private int _triedAt = int.MinValue / 2;
    private readonly Dictionary<string, Transform> _cache = new(StringComparer.Ordinal);

    public RealRoomLayout(int sceneIndex = -1) { _sceneIndex = sceneIndex; }

    public void Reset()
    {
        _furniture = null;
        _triedAt = int.MinValue / 2;
        _cache.Clear();
    }

    public Transform Furniture
    {
        get
        {
            if (_furniture != null && WorldRefs.Alive(_furniture)) return _furniture;
            _furniture = null;
            if (Time.frameCount - _triedAt < 30) return null;
            _triedAt = Time.frameCount;
            try
            {
                int handle = _sceneIndex >= 0 ? -1 : SceneKind.ActiveHandle;
                foreach (var t in Resources.FindObjectsOfTypeAll<RealRoom_Time>())
                {
                    if (t == null) continue;
                    try
                    {
                        var sc = t.gameObject.scene;
                        if (_sceneIndex >= 0 ? sc.buildIndex != _sceneIndex : sc.handle != handle) continue;
                    }
                    catch { continue; }
                    _furniture = t.transform;
                    bool has = false;
                    try { has = t.transform.Find("RealRoom Furniture") != null; } catch { }
                    ModLog.Line("ROOM", $"pokój realny: kontener mebli po komponencie zegara pokoju{(has ? string.Empty : " (bez dziecka z meblami: reguła z A0 nie pasuje)")}");
                    break;
                }
            }
            catch (Exception ex) { ModLog.Verbose("ROOM", "pokój realny: " + ex.Message); }
            return _furniture;
        }
    }

    public Transform Root
    {
        get { var f = Furniture; try { return f != null ? f.parent : null; } catch { return null; } }
    }

    public bool Active
    {
        get { var f = Furniture; try { return f != null && f.gameObject.activeInHierarchy; } catch { return false; } }
    }

    public GameObject Go(string rel)
    {
        if (rel == null || !rel.StartsWith("~/", StringComparison.Ordinal)) return null;
        if (_cache.TryGetValue(rel, out var t) && t != null && WorldRefs.Alive(t)) return t.gameObject;
        Transform from;
        string path = rel.Substring(2);
        if (path == "World") { from = Furniture; path = null; }
        else if (path.StartsWith("World/", StringComparison.Ordinal)) { from = Furniture; path = path.Substring(6); }
        else from = Root;
        if (from == null) return null;
        try { t = path == null ? from : from.Find(path); } catch { t = null; }
        if (t != null) _cache[rel] = t; else _cache.Remove(rel);
        return t != null ? t.gameObject : null;
    }
}
#endif
