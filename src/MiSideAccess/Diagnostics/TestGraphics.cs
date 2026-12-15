using MiSideAccess.Config;
using UnityEngine;

namespace MiSideAccess.Diagnostics;

public static class TestGraphics
{
    public const int Width = 1280, Height = 800;

    private static bool _wanted;
    private static float _checkAt = -1f;
    private static int _applies;

    public static bool Applied { get; private set; }

    public static void Init()
    {
        bool walk = Settings.DevRunCount == 1 && Settings.DevWalkRun.Value;
        _wanted = walk && !string.IsNullOrWhiteSpace(PrefsGuard.OtherGame);
        if (_wanted) ModLog.Line("GFX-TEST", "test rozgrywki przy innej grze: niższa grafika gry na czas testu (jakość 0, bez cieni, okno 1280×800), po każdej scenie od nowa; Unity zapisuje to do rejestru gry, przywraca strażnik (PREFS-END)");
        else if (walk) ModLog.Line("GFX-TEST", "test rozgrywki bez innej gry: grafika gry bez zmian (ustawienia Lesa): " + State());
    }

    private static string State()
    {
        try
        {
            string q = "?";
            try { int lv = QualitySettings.GetQualityLevel(); var names = QualitySettings.names; q = $"{lv} ({(names != null && lv >= 0 && lv < names.Length ? names[lv] : "?")})"; } catch { }
            return $"jakość {q}, cienie {QualitySettings.shadows}, okno {Screen.width}×{Screen.height}, tryb {Screen.fullScreenMode}";
        }
        catch (Exception ex) { return "odczyt: " + ex.GetType().Name; }
    }

    private static bool Matches()
    {
        try
        {
            return QualitySettings.GetQualityLevel() == 0 && QualitySettings.shadows == ShadowQuality.Disable
                && Screen.width == Width && Screen.height == Height && Screen.fullScreenMode == FullScreenMode.Windowed;
        }
        catch { return false; }
    }

    public static void OnScene(int buildIndex)
    {
        if (!_wanted) return;
        Apply($"scena [{buildIndex}]");
        try { _checkAt = Time.realtimeSinceStartup + 2f; } catch { }
    }

    private static void Apply(string why)
    {
        if (Matches()) { Applied = true; return; }
        string before = State();
        try
        {
            QualitySettings.SetQualityLevel(0, true);
            QualitySettings.shadows = ShadowQuality.Disable;
            if (Screen.width != Width || Screen.height != Height || Screen.fullScreenMode != FullScreenMode.Windowed)
                Screen.SetResolution(Width, Height, FullScreenMode.Windowed);
            _applies++;
            Applied = true;
            ModLog.Line("GFX-TEST", $"{why}: przed: {before}; ustawione (raz {_applies}; Unity zapisuje to do rejestru gry), sprawdzenie za 2 s");
        }
        catch (Exception ex) { ModLog.Line("GFX-TEST", $"{why}: zmiana nie wyszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    public static void Tick()
    {
        if (!_wanted || _checkAt < 0f) return;
        if (Time.realtimeSinceStartup < _checkAt) return;
        _checkAt = -1f;
        bool ok = Matches();
        ModLog.Line("GFX-TEST", $"po zmianie: {State()}; {(ok ? "zgodne z ustawieniami testu" : "NIEZGODNE, ustawiam jeszcze raz")}");
        if (!ok && _applies < 12) { Apply("ponownie"); _checkAt = Time.realtimeSinceStartup + 2f; }
    }
}