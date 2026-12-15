using Il2Cpp;
using MiSideAccess.Game;
using UnityEngine;

namespace MiSideAccess.Scenes;

internal sealed class SceneObjects
{
    private readonly Dictionary<string, Transform> _cache = new();
    private readonly Dictionary<string, Transform> _tops = new(StringComparer.Ordinal);
    private Transform _root;

    private readonly int _sceneIndex = -1;

    public SceneObjects() { }

    public SceneObjects(int sceneIndex) { _sceneIndex = sceneIndex; }

    public void Reset()
    {
        _cache.Clear();
        _tops.Clear();
        _root = null;
    }

    public Transform Root
    {
        get
        {
            if (_root != null && WorldRefs.Alive(_root)) return _root;
            if (_sceneIndex >= 0) { _root = Top("World"); return _root; }
            try
            {
                var w = GlobalTag.world;
                _root = w != null ? w.transform : null;
            }
            catch { _root = null; }
            return _root;
        }
    }

    public Transform Top(string name)
    {
        if (name == null) return null;
        if (_tops.TryGetValue(name, out var t) && t != null && WorldRefs.Alive(t)) return t;
        _tops.Remove(name);
        try
        {
            UnityEngine.SceneManagement.Scene sc;
            if (_sceneIndex >= 0) sc = UnityEngine.SceneManagement.SceneManager.GetSceneByBuildIndex(_sceneIndex);
            else { var w = GlobalTag.world; if (w == null) return null; sc = w.scene; }
            if (!sc.IsValid() || !sc.isLoaded) return null;
            foreach (var go in sc.GetRootGameObjects())
            {
                if (go == null || go.name != name) continue;
                _tops[name] = go.transform;
                return go.transform;
            }
        }
        catch { }
        return null;
    }

    public GameObject GoTop(string path)
    {
        if (path == null) return null;
        int i = path.IndexOf('/');
        var top = Top(i < 0 ? path : path.Substring(0, i));
        if (top == null) return null;
        if (i < 0) return top.gameObject;
        string key = "top:" + path;
        if (_cache.TryGetValue(key, out var t) && t != null && WorldRefs.Alive(t)) return t.gameObject;
        try { t = top.Find(path.Substring(i + 1)); } catch { t = null; }
        if (t != null) _cache[key] = t; else _cache.Remove(key);
        return t != null ? t.gameObject : null;
    }

    public GameObject Go(string rel)
    {
        if (rel == null) return null;
        if (_cache.TryGetValue(rel, out var t) && t != null && WorldRefs.Alive(t)) return t.gameObject;
        var r = Root;
        if (r == null) return null;
        try { t = r.Find(rel); } catch { t = null; }
        if (t != null) _cache[rel] = t; else _cache.Remove(rel);
        return t != null ? t.gameObject : null;
    }

    public bool Active(string rel)
    {
        var go = Go(rel);
        try { return go != null && go.activeInHierarchy; } catch { return false; }
    }

    public bool ActiveSelf(string rel)
    {
        var go = Go(rel);
        try { return go != null && go.activeSelf; } catch { return false; }
    }

    public bool Exists(string rel) => Go(rel) != null;

    public Vector3 PosOf(string rel, Vector3 fallback)
    {
        var go = Go(rel);
        if (go == null) return fallback;
        try
        {
            var c = go.GetComponent<Collider>();
            return c != null ? c.bounds.center : go.transform.position;
        }
        catch { return fallback; }
    }

    public bool ZoneArmed(string rel)
    {
        var go = Go(rel);
        if (go == null) return false;
        try
        {
            if (!go.activeInHierarchy) return false;
            var te = go.GetComponent<Trigger_Event>();
            if (te == null) return true;
            if (!te.enabled) return false;
            return te.loop || !te.enterTime;
        }
        catch { return false; }
    }

    public T Comp<T>(string rel) where T : Component
    {
        var go = Go(rel);
        if (go == null) return null;
        try { return go.GetComponent<T>(); } catch { return null; }
    }
}
