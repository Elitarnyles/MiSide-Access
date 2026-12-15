#if FULL
using System.Globalization;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Screens.Full;

public static class GalleryCard
{
    public enum Outcome { None, Card, LateCard, Screen, Spoken, Moved, Nothing, Replaced, Expired }

    private const float GiveUp = 1.5f;

    private const float Expire = 3f;

    private static bool _pending;
    private static IntPtr _ptr;
    private static string _label;
    private static int _screens, _spoken;
    private static float _at;

    public static bool Pending => _pending && Time.realtimeSinceStartup - _at <= Expire;

    public static int Said { get; private set; }

    public static int Unchanged { get; private set; }

    public static int NameMismatch { get; private set; }

    public static Outcome Last { get; private set; }

    public static string LastName { get; private set; }

    public static void AfterClick(MenuItem item)
    {
        if (item?.Go == null) return;
        if (_pending) Done(Time.realtimeSinceStartup - _at > Expire ? Outcome.Expired : Outcome.Replaced,
                           Time.realtimeSinceStartup - _at > Expire ? "czekanie przepadło (menu nie było aktywne)" : "nowy Enter na pozycji galerii");
        _label = ItemReader.Label(item, true, out _);
        _ptr = item.Ptr;
        _at = Time.realtimeSinceStartup;
        Last = Outcome.None;
        if (TrySay(Outcome.Card)) return;
        _pending = true;
        _screens = ScreenTracker.ChangeCount;
        _spoken = Speech.SpokenCount + Speech.QueueLength;
        ModLog.Line("GALLERY-CARD", $"{_label}: po kliknięciu karty nie ma; czekam na ekran oglądania albo kartę, najwyżej {F(GiveUp)} s");
    }

    private static bool TrySay(Outcome how)
    {
        string card = FullMenu.Card(out string name, out _);
        if (card == null) return false;
        if (name != null && !FullMenu.SameName(_label, name))
        {
            if (how != Outcome.Card || !FullMenu.CardJustWritten()) return false;
            NameMismatch++;
            ModLog.Line("GALLERY-CARD", $"{_label}: nazwa na karcie inna niż etykieta pozycji ({name}); karta wpisana przez grę w tym kliknięciu, więc mówiona");
        }
        Said++;
        LastName = name;
        Speech.Say(card, interrupt: true, context: "details", allowRepeat: true);
        if (name != null) History.Add(Strings.T("hist.card", name));
        _pending = false;
        Last = how;
        ModLog.Line("GALLERY-CARD", $"{_label}: karta powiedziana {(how == Outcome.Card ? "od razu po kliknięciu" : "po " + F(Time.realtimeSinceStartup - _at) + " s")}, {Redaction.Placeholder(card)} ({Said}. raz)");
        return true;
    }

    public static void Tick(MenuContext ctx)
    {
        if (!_pending) return;
        float dt = Time.realtimeSinceStartup - _at;

        if (ScreenTracker.ChangeCount != _screens) { Done(Outcome.Screen, "nowy ekran (ekran oglądania); mówi go zmiana ekranu"); return; }
        if (Speech.SpokenCount + Speech.QueueLength > _spoken) { Done(Outcome.Spoken, "mod już coś powiedział"); return; }
        IntPtr cur = IntPtr.Zero;
        try { var go = ctx?.Bmm?.caseChangeNow; if (go != null) cur = go.Pointer; } catch { }
        if (cur != IntPtr.Zero && cur != _ptr) { Done(Outcome.Moved, "inne zaznaczenie (gra przeniosła je na nowy ekran albo gracz poszedł dalej)"); return; }
        if (TrySay(Outcome.LateCard)) return;
        if (dt > Expire) { Done(Outcome.Expired, "minął czas"); return; }
        if (dt < GiveUp) return;

        Unchanged++;
        Speech.Say(Strings.T("msg.screen_unchanged"), interrupt: true, context: "value", allowRepeat: true);
        Done(Outcome.Nothing, "ani karty, ani nowego ekranu; powiedziane, że nic się nie zmieniło");
    }

    private static void Done(Outcome how, string what)
    {
        _pending = false;
        Last = how;
        ModLog.Line("GALLERY-CARD", $"{_label}: {what} (po {F(Time.realtimeSinceStartup - _at)} s od Entera)");
    }

    private static string F(float s) => s.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');
}
#endif
