using Il2Cpp;
using MiSideAccess.Diagnostics;
using UnityEngine;

namespace MiSideAccess.Game;

public static class PhoneRefs
{
    private const int RetryFrames = 30;

    private static World _world;
    private static Location1Main _location;
    private static int _worldTriedAt = -RetryFrames;

    private static Tamagotchi_Dialogue _dialogue;
    private static int _dialogueTriedAt = -RetryFrames;

    private static InputKeyboard_Main _keyboard;
    private static int _keyboardTriedAt = -RetryFrames;
    private static bool _keyboardGone;
    private static bool _keyboardSeen;

    private static readonly List<Trigger_MouseClick> Triggers = new();
    private static float _triggersAt = float.NegativeInfinity;
    private static int _triggersPrunedAt = -1;

    private const float TriggerRefreshSeconds = 5f;
    private const float TriggerRefreshSecondsSorting = 1f;

    public static int TriggersVersion { get; private set; }

    public static void Reset()
    {
        _world = null; _location = null; _worldTriedAt = -RetryFrames;
        _dialogue = null; _dialogueTriedAt = -RetryFrames;
        _keyboard = null; _keyboardTriedAt = -RetryFrames; _keyboardGone = false; _keyboardSeen = false;
        Triggers.Clear(); _triggersAt = float.NegativeInfinity; _triggersPrunedAt = -1;
        TriggersVersion++;
    }

    private static int Frame => Time.frameCount;

    public static bool Alive(UnityEngine.Object o)
    {
        try { return o != null && !o.WasCollected; }
        catch { return false; }
    }

    private static void FindWorld()
    {
        if (Alive(_world) && Alive(_location)) return;
        if (Frame - _worldTriedAt < RetryFrames) return;
        _worldTriedAt = Frame;
        try
        {
            var go = GlobalTag.world;
            if (go == null) return;
            _world = go.GetComponent<World>();
            _location = go.GetComponent<Location1Main>();
        }
        catch (Exception ex) { ModLog.Verbose("REFS", "World: " + ex.Message); }
    }

    public static World World
    {
        get
        {
            if (!SceneKind.IsFirstLocation) return null;
            FindWorld();
            return Alive(_world) ? _world : null;
        }
    }

    public static Location1Main Location
    {
        get
        {
            if (!SceneKind.IsFirstLocation) return null;
            FindWorld();
            return Alive(_location) ? _location : null;
        }
    }

    public static Tamagotchi_Main Tama
    {
        get
        {
            var l = Location;
            if (l == null) return null;
            try
            {
                var t = l.tamagotchi;
                return Alive(t) ? t : null;
            }
            catch { return null; }
        }
    }

    public static Tamagotchi_Dialogue Dialogue
    {
        get
        {
            if (Alive(_dialogue)) return _dialogue;
            if (Frame - _dialogueTriedAt < RetryFrames) return null;
            _dialogueTriedAt = Frame;
            try
            {
                var t = Tama;
                var go = t?.objectDialogue;
                if (go != null) _dialogue = go.GetComponent<Tamagotchi_Dialogue>();
                if (!Alive(_dialogue) && SceneKind.IsFirstLocation)
                {
                    foreach (var d in Resources.FindObjectsOfTypeAll<Tamagotchi_Dialogue>())
                    {
                        if (d == null) continue;
                        try { if (d.gameObject.scene.buildIndex != SceneKind.FirstLocationIndex) continue; } catch { continue; }
                        _dialogue = d;
                        break;
                    }
                }
            }
            catch (Exception ex) { ModLog.Verbose("REFS", "Tamagotchi_Dialogue: " + ex.Message); _dialogue = null; }
            return Alive(_dialogue) ? _dialogue : null;
        }
    }

    public static InputKeyboard_Main Keyboard
    {
        get
        {
            if (Alive(_keyboard)) return _keyboard;
            if (_keyboardGone) return null;
            if (Frame - _keyboardTriedAt < RetryFrames) return null;
            _keyboardTriedAt = Frame;
            try
            {
                var t = Tama;
                if (t == null) return null;
                var tr = t.transform.Find("InputName");
                if (tr == null)
                {
                    if (_keyboardSeen) _keyboardGone = true;
                    return null;
                }
                _keyboard = tr.GetComponent<InputKeyboard_Main>();
                if (Alive(_keyboard)) _keyboardSeen = true;
            }
            catch (Exception ex) { ModLog.Verbose("REFS", "InputKeyboard_Main: " + ex.Message); _keyboard = null; }
            return Alive(_keyboard) ? _keyboard : null;
        }
    }

    public static IReadOnlyList<Trigger_MouseClick> AllTriggers(bool forceRefresh = false)
    {
        if (!SceneKind.IsFirstLocation) { Triggers.Clear(); return Triggers; }

        float now = Time.realtimeSinceStartup;
        float period = Phone.PhoneState.Screen == "game:sorting" ? TriggerRefreshSecondsSorting : TriggerRefreshSeconds;
        if (!forceRefresh && now - _triggersAt < period)
        {
            if (_triggersPrunedAt != Frame)
            {
                _triggersPrunedAt = Frame;
                if (Triggers.RemoveAll(t => !Alive(t)) > 0) TriggersVersion++;
            }
            return Triggers;
        }
        _triggersAt = now;
        _triggersPrunedAt = Frame;
        TriggersVersion++;
        Triggers.Clear();
        try
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Trigger_MouseClick>())
            {
                if (t == null) continue;
                try
                {
                    if (t.gameObject.scene.buildIndex != SceneKind.FirstLocationIndex) continue;
                    if (!t.mouseInterface) continue;
                }
                catch { continue; }
                Triggers.Add(t);
            }
        }
        catch (Exception ex) { ModLog.Verbose("REFS", "Trigger_MouseClick: " + ex.Message); }
        return Triggers;
    }

    public static Camera Camera
    {
        get
        {
            try
            {
                var t = Tama;
                var c = t?.cmr;
                if (Alive(c)) return c;
            }
            catch { }
            try
            {
                var go = GlobalTag.cameraPlayer;
                return go == null ? null : go.GetComponent<Camera>();
            }
            catch { return null; }
        }
    }
}
