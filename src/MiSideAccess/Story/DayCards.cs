using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Gameplay;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Phone;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Story;

public static class DayCards
{
    private sealed class Card
    {
        public GameObject Go;
        public GameObject TextGo;
        public UnityEngine.UI.Text Text;
        public UnityEngine.UI.Image Black;
        public Localization_UIText Loc;
    }

    private static readonly List<Card> Cards = new();
    private static readonly HashSet<IntPtr> Announced = new();
    private static IntPtr _cardsFor;
    private static int _searchedAt = int.MinValue / 2;

    public static string LastDay { get; private set; }

    public static bool Showing { get; private set; }

    public static void Reset()
    {
        Cards.Clear();
        Announced.Clear();
        _cardsFor = IntPtr.Zero;
        _searchedAt = int.MinValue / 2;
        LastDay = null;
        Showing = false;
    }

    private static void FindCards()
    {
        var world = PhoneRefs.World;
        if (world == null) { Cards.Clear(); return; }
        IntPtr p;
        try { p = world.Pointer; } catch { return; }
        if (p == _cardsFor && Cards.Count > 0)
        {
            Cards.RemoveAll(c => !PhoneRefs.Alive(c.Go));
            return;
        }
        if (p == _cardsFor && Time.frameCount - _searchedAt < 60) return;

        _cardsFor = p;
        _searchedAt = Time.frameCount;
        Cards.Clear();
        try
        {
            var root = world.transform.Find("CutScenes");
            if (root == null) return;
            for (int i = 0; i < root.childCount; i++)
            {
                var go = root.GetChild(i).gameObject;
                var textTr = go.transform.Find("Canvas/TextDay");
                if (textTr == null) continue;
                Cards.Add(new Card
                {
                    Go = go,
                    TextGo = textTr.gameObject,
                    Text = textTr.GetComponent<UnityEngine.UI.Text>(),
                    Black = go.transform.Find("Canvas/BlackScreen")?.GetComponent<UnityEngine.UI.Image>(),
                    Loc = textTr.GetComponent<Localization_UIText>(),
                });
            }
            ModLog.Line("DAY", $"plansz dni w scenie: {Cards.Count}");
        }
        catch (Exception ex) { ModLog.Verbose("DAY", ex.Message); }
    }

    private static string CardText(Card c)
    {
        try
        {
            if (c.Loc != null)
            {
                string s = UiText.Collapse(GameText.Of(c.Loc) ?? string.Empty);
                if (s.Length > 0 && !UiText.IsMissingTranslation(s)) return UiText.NormalizeCase(s);
            }
        }
        catch { }
        try
        {
            string s = UiText.Collapse(c.Text?.text ?? string.Empty);
            if (s.Length > 0 && !UiText.IsPrefabPlaceholder(s)) return UiText.NormalizeCase(s);
        }
        catch { }
        return null;
    }

    private static bool Visible(Card c)
    {
        try
        {
            if (!c.Go.activeInHierarchy) return false;
            float a = 0f;
            if (c.Text != null && c.TextGo.activeInHierarchy) a = Math.Max(a, c.Text.color.a);
            if (c.Black != null && c.Black.gameObject.activeInHierarchy) a = Math.Max(a, c.Black.color.a);
            return a > 0.05f;
        }
        catch { return false; }
    }

    public static void Tick()
    {
        if (!SceneKind.IsFirstLocation) { Showing = false; return; }
        FindCards();

        bool showing = false;
        foreach (var c in Cards)
        {
            bool active;
            try { active = c.Go.activeInHierarchy; } catch { continue; }
            if (!active) continue;
            if (Visible(c)) showing = true;

            IntPtr p = c.Go.Pointer;
            if (Announced.Contains(p) || !GameplayGate.InFirstLocation) continue;
#if FULL
            if (GameplayGate.Mode != GameplayMode.Phone && GameplayGate.Mode != GameplayMode.Name && !Visible(c)) continue;
#endif
            Announced.Add(p);

            string text = CardText(c);
            ModLog.Line("DAY", text ?? "(bez napisu)");
            if (string.IsNullOrEmpty(text)) continue;
            LastDay = text;
            var cardGo = c.Go;
            Speech.Say(text, interrupt: false, context: "day", allowRepeat: true, holdKey: "day",
                valid: () => { if (!Speech.VoiceModeOn) return true; try { return cardGo != null && cardGo.activeInHierarchy; } catch { return false; } });
            History.Add(text);
            PhoneEvents.NoteReaction();
        }
        Showing = showing;
    }
}
