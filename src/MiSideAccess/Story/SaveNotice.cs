using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using UnityEngine;

namespace MiSideAccess.Story;

public static class SaveNotice
{
    private static float _at = float.NegativeInfinity;
    private static int _state = -1;
    private static string _file;

    public static float SavedAt { get; private set; } = float.NegativeInfinity;

    public static string LastText { get; private set; }
    public static float LastAt { get; private set; } = -1f;

    public static void Reset()
    {
        _at = float.NegativeInfinity;
        _state = -1;
        _file = null;
#if FULL
        _popupName = null;
        _popupAt = -1f;
        _popupGo = null;
        _fileKnown = false;
        _filePendingAt = -1f;
        FileSavedAt = -1f;
#endif
    }

    public static void Tick()
    {
#if FULL
        try { TickFile(Time.realtimeSinceStartup); } catch (Exception ex) { ModLog.Verbose("SAVE", ex.Message); }
        try { SilentTick(); } catch (Exception ex) { ModLog.Verbose("SAVE", ex.Message); }
#endif
        if (!GameplayGate.InWalkFamily) return;
#if FULL
        TickFull();
        return;
#endif
        float now = Time.realtimeSinceStartup;
        if (now - _at < 2f) return;
        _at = now;

        if (_file == null)
        {
            try
            {
                var w = WorldRefs.World;
                var sl = w?.GetComponent<Scene_Load>();
                _file = sl?.fileSave;
            }
            catch { _file = null; }
            if (string.IsNullOrEmpty(_file)) { _file = null; return; }
        }

        bool exists;
        try { exists = GlobalAM.ExistsData(_file); }
        catch (Exception ex) { ModLog.Verbose("SAVE", ex.Message); return; }

        int s = exists ? 1 : 0;
        if (_state < 0)
        {
            _state = s;
            ModLog.Line("SAVE", exists ? "zapis tej sceny już jest" : "zapisu tej sceny jeszcze nie ma");
            return;
        }
        if (s == _state) return;
        _state = s;
        if (!exists) return;
        string text = Strings.T("msg.saved");
        SavedAt = Time.realtimeSinceStartup;
        ModLog.Line("SAVE", "gra zapisała postęp");
        LastText = text;
        LastAt = Time.realtimeSinceStartup;
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true);
        History.Add(text);
    }

#if FULL
    private static IntPtr _popupPtr;
    private static float _popupAt = -1f;
    private static string _popupName;

    private static void TickFull()
    {
        float now = Time.realtimeSinceStartup;
        if (_popupAt > 0f)
        {
            if (now - _popupAt < 0.35f) return;
            _popupAt = -1f;
            ReadPopup();
            return;
        }
        if (now - _at < 0.25f) return;
        _at = now;
        try
        {
            if (_popupName == null)
            {
                var sl = WorldRefs.World?.GetComponent<Scene_Load>();
                var proto = sl?.objectSaveInterface;
                if (proto == null) return;
                _popupName = proto.name + "(Clone)";
            }
            var go = GameObject.Find(_popupName);
            if (go == null) return;
            if (go.Pointer == _popupPtr) return;
            _popupPtr = go.Pointer;
            _popupAt = now;
            _popupGo = go;
        }
        catch (Exception ex) { ModLog.Verbose("SAVE", ex.Message); }
    }

    private static GameObject _popupGo;

    private static bool _silentPatched;
    private static volatile bool _silentPending;
    private static int _silentScene = -1;

    public static float SilentAt { get; private set; } = -1f;

    public static int SilentCount { get; private set; }

    public static int LastSilentScene { get; private set; } = -1;

    private static void EnsureSilentPatch()
    {
        if (_silentPatched) return;
        var h = Gameplay.HandInputBridge.Harmony;
        if (h == null) return;
        _silentPatched = true;
        try
        {
            var m = typeof(Scene_Load).GetMethod(nameof(Scene_Load.SilentSave));
            h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(SaveNotice).GetMethod(nameof(SilentPost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            ModLog.Line("SAVE", "łatka na cichy zapis gry: weszła");
        }
        catch (Exception ex) { ModLog.Line("SAVE", $"łatka na cichy zapis gry NIE weszła: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void SilentPost(Scene_Load __instance)
    {
        try { _silentScene = __instance != null ? __instance.gameObject.scene.buildIndex : -1; } catch { _silentScene = -1; }
        _silentPending = true;
    }

    private static void SilentTick()
    {
        EnsureSilentPatch();
        if (!_silentPending) return;
        _silentPending = false;
        SilentAt = Time.realtimeSinceStartup;
        SilentCount++;
        LastSilentScene = _silentScene;
        string text = null;
        bool deferred = false;
        try
        {
            var prof = Scenes.SceneProfiles.For(_silentScene);
            text = prof?.SilentSaveText;
            deferred = text != null && prof.SilentSaveDeferred;
        }
        catch { }
        if (Game.SceneKind.BeyondCoverage) text = null;
        ModLog.Line("SAVE", $"cichy zapis gry w scenie [{_silentScene}]: {(text == null ? "tylko wiersz w logu" : deferred ? "zdanie profilu sceny (odłożone: profil powie je sam)" : "zdanie profilu sceny")}");
        if (text == null || deferred) return;
        SavedAt = SilentAt;
        LastText = text;
        LastAt = SilentAt;
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, maxReturns: 1, valid: () => !Game.SceneKind.BeyondCoverage);
        History.Add(text);
    }

    private static bool _fileKnown;
    private static DateTime _contBase;
    private static float _fileAt, _filePendingAt = -1f;

    public static float FileSavedAt { get; private set; } = -1f;

    private static DateTime WriteTime(string name)
    {
        var p = System.IO.Path.Combine(Application.persistentDataPath, "Save", name);
        return System.IO.File.Exists(p) ? System.IO.File.GetLastWriteTimeUtc(p) : DateTime.MinValue;
    }

    private static void TickFile(float now)
    {
        if (_filePendingAt > 0f && now - _filePendingAt >= 1.2f)
        {
            _filePendingAt = -1f;
            if (LastAt >= FileSavedAt - 1f) return;
            string file = null;
            try { file = WorldRefs.World?.GetComponent<Scene_Load>()?.fileSave; } catch { }
            bool sceneFile = false;
            if (!string.IsNullOrEmpty(file))
            {
                var t = WriteTime(file);
                sceneFile = t != DateTime.MinValue && Math.Abs((t - _contBase).TotalSeconds) < 3.0;
            }
            if (!sceneFile) { ModLog.Line("SAVE", "zapis bez okienka, tylko plik Continue (cichy): bez zdania"); return; }
            string text = Strings.T("msg.saved");
            SavedAt = now;
            ModLog.Line("SAVE", $"gra zapisała postęp: plik zapisu sceny „{file}” razem z Continue, okienka zapisu nie było");
            LastText = text;
            LastAt = now;
            Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, returnOnly: true, valid: () => !Game.SceneKind.BeyondCoverage);
            History.Add(text);
            return;
        }
        if (now - _fileAt < 0.5f) return;
        _fileAt = now;
        var c = WriteTime("Continue");
        if (!_fileKnown) { _fileKnown = true; _contBase = c; return; }
        if (c == _contBase) return;
        _contBase = c;
        FileSavedAt = now;
        _filePendingAt = now;
        ModLog.Line("SAVE", "plik Continue zapisany przez grę");
    }

    private static void ReadPopup()
    {
        var go = _popupGo;
        _popupGo = null;
        if (go == null || !WorldRefs.Alive(go)) return;
        string chapter = null;
        bool saved = false;
        try
        {
            var t = go.transform.Find("Frame/Text");
            var tx = t?.GetComponent<UnityEngine.UI.Text>();
            chapter = UI.UiText.Collapse(tx?.text ?? string.Empty);
            var fs = go.transform.Find("Frame/FrameSave");
            saved = fs != null && fs.gameObject.activeInHierarchy;
        }
        catch (Exception ex) { ModLog.Verbose("SAVE", ex.Message); }
        if (string.IsNullOrWhiteSpace(chapter) || UI.UiText.IsMissingTranslation(chapter)) chapter = null;
        if (saved) SavedAt = Time.realtimeSinceStartup;
        string text = saved
            ? (chapter == null ? Strings.T("msg.saved") : Strings.T("msg.saved_chapter", chapter))
            : (chapter == null ? null : Strings.T("msg.chapter", chapter));
        if (text != null && chapter != null && chapter.TrimEnd().Length > 0 && "!?…".IndexOf(chapter.TrimEnd()[^1]) >= 0 && text.EndsWith(chapter.TrimEnd() + ".", StringComparison.Ordinal))
            text = text.Substring(0, text.Length - 1);
        ModLog.Line("SAVE", saved
            ? $"gra zapisała postęp; okienko z rozdziałem „{chapter ?? "-"}”"
            : $"okienko z rozdziałem „{chapter ?? "-"}” bez ramki zapisu (plik sceny już był)");
        if (text == null) return;
        LastText = text;
        LastAt = Time.realtimeSinceStartup;
        Speech.Say(text, interrupt: false, context: "scene", allowRepeat: true, returnOnly: true, valid: () => !Game.SceneKind.BeyondCoverage);
        History.Add(text);
    }
#endif
}
