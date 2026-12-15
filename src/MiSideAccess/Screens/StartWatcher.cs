using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using UnityEngine;

namespace MiSideAccess.Screens;

public static class StartWatcher
{
    private static bool _announced;
    private static float _sceneStart;
    private static bool _waitLogged;

    public static void OnScene(int buildIndex)
    {
        if (buildIndex <= SceneKind.MenuIndex) _announced = false;
        _sceneStart = SafeTime();
        _waitLogged = false;
    }

    private static float SafeTime()
    {
        try { return Time.realtimeSinceStartup; } catch { return 0f; }
    }

    public static void Tick()
    {
#if FULL
        FullTick();
        return;
#endif
        if (!SceneKind.IsGameplay || _announced) return;

        if (GameRefs.Playing)
        {
            _announced = true;
            string text = Strings.T("msg.game_started");
            Speech.Say(text, interrupt: false, context: "start");
            History.Add(text);
            ModLog.Line("SCREEN", "rozgrywka ruszyła (GlobalGame.play)");
            return;
        }

        if (!_waitLogged && SafeTime() - _sceneStart > 20f)
        {
            _waitLogged = true;
            ModLog.Line("SCREEN", "scena rozgrywki od 20 s, a GlobalGame.play nadal fałszywe");
        }
    }
#if FULL

    private static int _activeHandle = int.MinValue;
    private static float _activeSince;

    public static bool CoverageSaid => _announced && SceneKind.IsGameplay;

    public static float CoverageSaidAt { get; private set; } = -1f;

    private static void FullTick()
    {
        if (!SceneKind.IsGameplay || _announced) return;
        int h = SceneKind.ActiveHandle;
        if (h != _activeHandle) { _activeHandle = h; _activeSince = SafeTime(); }
        bool play = GameRefs.Playing;
        if (!play && SafeTime() - _activeSince < 3f) return;

        _announced = true;
        CoverageSaidAt = SafeTime();
        if (!SceneKind.IsCovered)
        {
            ModLog.Line("SCREEN", $"rozgrywka pełnej gry w scenie [{SceneKind.BuildIndex}] za zasięgiem wersji {Core.Version}: zdanie mówi CoverageEnd");
            return;
        }
        string text = Strings.T("msg.game_started");
        Speech.Say(text, interrupt: false, context: "start");
        History.Add(text);
        ModLog.Line("SCREEN", $"rozgrywka ruszyła ({(play ? "GlobalGame.play" : "3 s po aktywacji sceny")})");
    }
#endif
}
