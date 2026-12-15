using Il2Cpp;
using MiSideAccess.Diagnostics;
using UnityEngine;

namespace MiSideAccess.Game;

public static class WorldRefs
{
    private const int RetryFrames = 30;

    private static World _world;
    private static int _worldTriedAt = -RetryFrames;

    private static PlayerMove _pm;
    private static GameObject _player;
    private static int _pmTriedAt = -RetryFrames;

    public static void Reset()
    {
        _world = null; _worldTriedAt = -RetryFrames; _worldGoPtr = IntPtr.Zero;
        _pm = null; _player = null; _pmTriedAt = -RetryFrames;
        WorldByScene.Clear();
    }

    private static int Frame => Time.frameCount;

    public static bool Alive(UnityEngine.Object o)
    {
        try { return o != null && !o.WasCollected; }
        catch { return false; }
    }

    private static IntPtr _worldGoPtr;

    public static World World
    {
        get
        {
            if (!SceneKind.IsGameplay) return null;
            GameObject go = null;
            try { go = GlobalTag.world; } catch { }
            IntPtr ptr = IntPtr.Zero;
            try { if (go != null && !go.WasCollected) ptr = go.Pointer; } catch { }
            if (Alive(_world) && ptr != IntPtr.Zero && ptr == _worldGoPtr) return _world;
            if (ptr != _worldGoPtr) _worldTriedAt = -RetryFrames;
            if (Frame - _worldTriedAt < RetryFrames) return null;
            _worldTriedAt = Frame;
            try
            {
                _world = go != null ? go.GetComponent<World>() : null;
                _worldGoPtr = Alive(_world) ? ptr : IntPtr.Zero;
            }
            catch (Exception ex) { ModLog.Verbose("REFS", "World: " + ex.Message); _world = null; _worldGoPtr = IntPtr.Zero; }
            return Alive(_world) ? _world : null;
        }
    }

    private static readonly Dictionary<int, World> WorldByScene = new();

    public static World WorldOf(GameObject go)
    {
        if (go == null) return World;
        int handle;
        try
        {
            var s = go.scene;
            if (s.buildIndex < SceneKind.FirstGameplayIndex) return World;
            handle = s.handle;
            if (WorldByScene.TryGetValue(handle, out var cached) && Alive(cached)) return cached;
            World found = null;
            foreach (var root in s.GetRootGameObjects())
            {
                try { found = root != null ? root.GetComponent<World>() : null; } catch { found = null; }
                if (found != null) break;
            }
            if (found != null) { WorldByScene[handle] = found; return found; }
        }
        catch { }
        return World;
    }

    public static GameController GameController => GameRefs.GameController;

    public static GameObject PlayerObject
    {
        get
        {
            if (!SceneKind.IsGameplay) return null;
            try
            {
                var p = GlobalTag.player;
                return Alive(p) ? p : null;
            }
            catch { return null; }
        }
    }

    public static PlayerMove PlayerMove
    {
        get
        {
            if (!SceneKind.IsGameplay) return null;
            if (Alive(_pm) && Alive(_player)) return _pm;
            if (Frame - _pmTriedAt < RetryFrames) return null;
            _pmTriedAt = Frame;
            try
            {
                _pm = null;
                var gc = GameController;
                if (gc != null) _pm = gc.scrpm;
                _player = PlayerObject;
                if (!Alive(_pm) && _player != null) _pm = _player.GetComponent<PlayerMove>();
                if (Alive(_pm)) _player = _pm.gameObject;
            }
            catch (Exception ex) { ModLog.Verbose("REFS", "PlayerMove: " + ex.Message); _pm = null; }
            return Alive(_pm) ? _pm : null;
        }
    }

    public static bool PlayerActive
    {
        get
        {
            var pm = PlayerMove;
            if (pm == null) return false;
            try { return pm.gameObject.activeInHierarchy; } catch { return false; }
        }
    }

    public static Rigidbody Body
    {
        get { try { var pm = PlayerMove; return pm == null ? null : pm.rb; } catch { return null; } }
    }

    public static CapsuleCollider Capsule
    {
        get { try { var pm = PlayerMove; return pm == null ? null : pm.capsule; } catch { return null; } }
    }

    public static Transform CameraT
    {
        get
        {
            try
            {
                var pm = PlayerMove;
                var t = pm?.mainCamera;
                if (Alive(t)) return t;
            }
            catch { }
            try
            {
                var go = GlobalTag.cameraPlayer;
                return Alive(go) ? go.transform : null;
            }
            catch { return null; }
        }
    }

    public static Camera[] Cameras()
    {
        int n = Camera.allCamerasCount;
        if (n <= 0) return Array.Empty<Camera>();
        var arr = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Camera>(n);
        int got = Math.Min(Camera.GetAllCameras(arr), n);
        var res = new Camera[got];
        for (int i = 0; i < got; i++) res[i] = arr[i];
        return res;
    }

    public static Vector3? Feet
    {
        get
        {
            try { var pm = PlayerMove; return pm == null ? null : pm.transform.position; }
            catch { return null; }
        }
    }

    public static Vector3 FeetOrZero => Feet ?? Vector3.zero;

    public static Vector3? Eyes
    {
        get
        {
            try
            {
                var c = CameraT;
                if (c != null) return c.position;
            }
            catch { }
            var f = Feet;
            return f.HasValue ? f.Value + Vector3.up * 1.6f : null;
        }
    }
}
