using Il2Cpp;
using MiSideAccess.Diagnostics;
using UnityEngine;

namespace MiSideAccess.Game;

public static class GameRefs
{
    private const int RetryFrames = 30;

    private static Il2Cpp.Menu _menu;
    private static int _menuTriedAt = -RetryFrames;

    private static SceneLoading _loading;
    private static int _loadingTriedAt = -RetryFrames;

    private static ButtonMouseMenu _menuButtons;
    private static int _menuButtonsTriedAt = -RetryFrames;

    public static void Reset()
    {
        _menu = null; _menuTriedAt = -RetryFrames;
        _loading = null; _loadingTriedAt = -RetryFrames;
        _menuButtons = null; _menuButtonsTriedAt = -RetryFrames;
        _fastMenu = null; _fastMenuTriedAt = -RetryFrames; _fastMenuTriedTime = float.NegativeInfinity;
    }

    private static int Frame => Time.frameCount;

    private static bool Alive(UnityEngine.Object o)
    {
        try { return o != null && !o.WasCollected; }
        catch { return false; }
    }

    public static Il2Cpp.Menu Menu
    {
        get
        {
            if (!SceneKind.IsMenu) return null;
            if (Alive(_menu)) return _menu;
            if (Frame - _menuTriedAt < RetryFrames) return null;
            _menuTriedAt = Frame;
            try { _menu = UnityEngine.Object.FindObjectOfType<Il2Cpp.Menu>(); }
            catch (Exception ex) { ModLog.Verbose("REFS", "Menu: " + ex.Message); _menu = null; }
            return Alive(_menu) ? _menu : null;
        }
    }

    public static ButtonMouseMenu MenuButtons
    {
        get
        {
            if (!SceneKind.IsMenu) return null;
            if (Alive(_menuButtons)) return _menuButtons;
            if (Frame - _menuButtonsTriedAt < RetryFrames) return null;
            _menuButtonsTriedAt = Frame;
            try
            {
                var m = Menu;
                _menuButtons = m != null ? m.GetComponent<ButtonMouseMenu>() : null;
                if (!Alive(_menuButtons))
                {
                    var go = GameObject.Find("MenuGame");
                    _menuButtons = go != null ? go.GetComponent<ButtonMouseMenu>() : null;
                }
                if (!Alive(_menuButtons))
                    _menuButtons = UnityEngine.Object.FindObjectOfType<ButtonMouseMenu>();
            }
            catch (Exception ex) { ModLog.Verbose("REFS", "ButtonMouseMenu: " + ex.Message); _menuButtons = null; }
            return Alive(_menuButtons) ? _menuButtons : null;
        }
    }

    public static SceneLoading Loading
    {
        get
        {
            if (!SceneKind.IsLoading) return null;
            if (Alive(_loading)) return _loading;
            if (Frame - _loadingTriedAt < RetryFrames) return null;
            _loadingTriedAt = Frame;
            try { _loading = UnityEngine.Object.FindObjectOfType<SceneLoading>(); }
            catch (Exception ex) { ModLog.Verbose("REFS", "SceneLoading: " + ex.Message); _loading = null; }
            return Alive(_loading) ? _loading : null;
        }
    }

    public static ChangeLanguageStart LanguagePicker
    {
        get
        {
            var loading = Loading;
            if (loading == null) return null;
            try
            {
                var picker = loading.changeLanguageStart;
                if (!Alive(picker)) return null;
                return picker.gameObject.activeInHierarchy ? picker : null;
            }
            catch { return null; }
        }
    }

#if FULL
    public static GameObject PhotoObject
    {
        get
        {
            var gc = GameController;
            if (gc == null) return null;
            try
            {
                if (!gc.photomode) return null;
                var go = gc.photomodeObject;
                return go != null && go.activeInHierarchy ? go : null;
            }
            catch { return null; }
        }
    }
#endif

    public static GameController GameController
    {
        get
        {
            if (!SceneKind.IsGameplay) return null;
            try
            {
                var go = GlobalTag.gameController;
                if (go == null) return null;
                return go.GetComponent<GameController>();
            }
            catch { return null; }
        }
    }

    private static InterfaceFastMenu _fastMenu;
    private static int _fastMenuTriedAt = -RetryFrames;
    private static float _fastMenuTriedTime = float.NegativeInfinity;
    private static int _escapeFrame = int.MinValue / 2;

    private const int PauseSearchAfterEscapeFrames = 90;

    private const float PauseSearchIdleSeconds = 1f;

    public static GameObject PauseObject
    {
        get
        {
            if (!SceneKind.IsGameplay) return null;

            var gc = GameController;
            if (gc != null)
            {
                try
                {
                    var fm = gc.fastMenuObject;
                    return fm != null && fm.activeInHierarchy ? fm : null;
                }
                catch { }
            }

            try
            {
                if (Alive(_fastMenu) && _fastMenu.gameObject.activeInHierarchy) return _fastMenu.gameObject;

                if (UnityEngine.Input.GetKeyDown(KeyCode.Escape)) _escapeFrame = Frame;
                bool afterEscape = Frame - _escapeFrame <= PauseSearchAfterEscapeFrames;
                float now = Time.realtimeSinceStartup;

                if (afterEscape)
                {
                    if (Frame - _fastMenuTriedAt < 5) return null;
                }
                else if (now - _fastMenuTriedTime < PauseSearchIdleSeconds)
                {
                    return null;
                }

                _fastMenuTriedAt = Frame;
                _fastMenuTriedTime = now;
                _fastMenu = UnityEngine.Object.FindObjectOfType<InterfaceFastMenu>();
                return Alive(_fastMenu) && _fastMenu.gameObject.activeInHierarchy ? _fastMenu.gameObject : null;
            }
            catch { return null; }
        }
    }

    public static Interface_ChangeScreenButton FindOptionsList(GameObject root)
    {
        if (root == null) return null;
        try
        {
            var all = root.GetComponentsInChildren<Interface_ChangeScreenButton>(false);
            if (all == null) return null;
            foreach (var l in all)
                if (l != null && l.gameObject.activeInHierarchy) return l;
        }
        catch { }
        return null;
    }

    public static bool SaveExists
    {
        get
        {
            try
            {
                string p = Path.Combine(Application.persistentDataPath, "Save", "Continue");
                return File.Exists(p) || Directory.Exists(p);
            }
            catch { return false; }
        }
    }

    public static string GameLanguage
    {
        get { try { return GlobalGame.Language; } catch { return null; } }
    }

    public static bool LanguageIsPolish
    {
        get { string g = GameLanguage; return string.IsNullOrWhiteSpace(g) || g.Trim().Equals("Polish", StringComparison.OrdinalIgnoreCase); }
    }

    private static readonly HashSet<string> CyrillicLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "Russian", "Pre-revolutionary_Russian", "Ukrainian", "Belorussian",
#if FULL
        "Pre-revolutionaryRussian", "Belarusian", "Bulgarian", "Kazakh",
#endif
    };

    public static bool LanguageUsesCyrillic
    {
        get
        {
            string lang = GameLanguage;
            return !string.IsNullOrWhiteSpace(lang) && CyrillicLanguages.Contains(lang.Trim());
        }
    }

    public static string GameVoice
    {
        get { try { return GlobalGame.LanguageVoice; } catch { return null; } }
    }

    public static bool Playing
    {
        get { try { return GlobalGame.play; } catch { return false; } }
    }

    public static void ResetAfk()
    {
        try
        {
            var gc = GameController;
            if (gc != null && gc.timeAFK >= 0f) gc.timeAFK = 0f;
        }
        catch { }
    }
}
