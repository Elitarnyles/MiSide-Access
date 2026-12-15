#if FULL
using System.Globalization;
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Screens.Full;

public static class ListConfirm
{
    private const float MinDelay = 0.15f;

    private const float MaxSampleWait = 3f;

    private const float Expire = 10f;

    private static bool _pending;
    private static string _label;
    private static IntPtr _ptr;
    private static int _spoken, _screens;
    private static float _at;
    private static AudioSource _sample;
    private static bool _sampleSeen;

    public static bool Pending => _pending;

    public static int Said { get; private set; }

    public static int Dropped { get; private set; }

    public static string LastNote { get; private set; } = string.Empty;

    public static bool LastAfterSample { get; private set; }

    public static void Begin(MenuItem item, string label)
    {
        if (item?.Go == null || string.IsNullOrWhiteSpace(label)) return;
        if (_pending) Drop("nowy Enter na liście");

        _pending = true;
        _label = label;
        _ptr = item.Ptr;
        _spoken = Speech.SpokenCount + Speech.QueueLength;
        _screens = ScreenTracker.ChangeCount;
        _at = Time.realtimeSinceStartup;
        _sampleSeen = false;
        _sample = item.VoiceList ? FindSample() : null;

        ItemReader.ListOriginValue = label;
        FocusWatcher.AdoptState();
        ModLog.Line("LIST-CONFIRM", $"Enter na pozycji listy: {label}; próbka głosu {(item.VoiceList ? (_sample == null ? "nie znaleziona" : "obserwowana") : "nie dotyczy")}");
    }

    public static void Tick(MenuContext ctx)
    {
        if (!_pending) return;
        float dt = Time.realtimeSinceStartup - _at;

        IntPtr cur = CurrentPtr(ctx);
        string why = null;
        if (Speech.SpokenCount + Speech.QueueLength > _spoken) why = "mod już coś powiedział";
        else if (ScreenTracker.ChangeCount != _screens) why = "inny ekran";
        else if (cur != IntPtr.Zero && cur != _ptr) why = "inne zaznaczenie";
        else if (dt > Expire) why = "minął czas";
        if (why != null) { Drop(why); return; }

        if (dt < MinDelay) return;

        bool playing = false;
        if (_sample != null)
        {
            try { playing = _sample.isPlaying; }
            catch { _sample = null; }
        }
        if (playing)
        {
            _sampleSeen = true;
            if (dt < MaxSampleWait) return;
        }

        _pending = false;
        Said++;
        LastAfterSample = _sampleSeen && !playing;
        string sample = _sampleSeen
            ? (playing ? $"próbka głosu jeszcze gra, limit {F(MaxSampleWait)} s" : "po końcu próbki głosu")
            : "bez próbki głosu";
        LastNote = $"po {F(dt)} s od Entera, {sample}";
        ModLog.Line("LIST-CONFIRM", $"zdanie {LastNote}");
        Speech.Say(Strings.T("hist.confirmed", _label), interrupt: true, context: "value", allowRepeat: true);
    }

    private static void Drop(string why)
    {
        _pending = false;
        Dropped++;
        LastAfterSample = false;
        LastNote = "bez zdania: " + why;
        ModLog.Line("LIST-CONFIRM", $"{LastNote} (po {F(Time.realtimeSinceStartup - _at)} s od Entera)");
    }

    private static IntPtr CurrentPtr(MenuContext ctx)
    {
        try
        {
            var cur = ctx?.Bmm?.caseChangeNow;
            return cur == null ? IntPtr.Zero : cur.Pointer;
        }
        catch { return IntPtr.Zero; }
    }

    private static AudioSource FindSample()
    {
        try
        {
            var voice = UnityEngine.Object.FindObjectOfType<MenuChangeVoiceLanguage>();
            return voice == null ? null : voice.audioSource;
        }
        catch (Exception ex)
        {
            ModLog.Verbose("LIST-CONFIRM", "próbka głosu: " + ModLog.FirstLine(ex.Message));
            return null;
        }
    }

    private static string F(float s) => s.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
}
#endif
