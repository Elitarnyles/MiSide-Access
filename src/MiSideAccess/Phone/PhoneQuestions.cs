using MiSideAccess.A11y;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.Phone.Games;
using MiSideAccess.Story;

namespace MiSideAccess.Phone;

public static class PhoneQuestions
{
    private static void Say(string text, string ctx) => Speech.SayVerbatim(text, ctx);

    public static void F1(bool second)
    {
        PhoneNav.Refresh();
        string s = PhoneState.Screen;
        var tm = PhoneRefs.Tama;

        if (second)
        {
            if (s == "game:chip")
            {
                Say(ChipGame.Board() ?? PhoneNav.ScreenName(s), "f1");
                return;
            }
            var items = PhoneNav.Items;
            if (items.Count == 0) { Say(PhoneNav.ScreenName(s) + ". " + Strings.T("msg.phone_empty"), "f1"); return; }
            var parts = new List<string>();
            string group = null;
            foreach (var it in items)
            {
                string label = PhoneText.Cap(it.Label) + (it.Marked ? ", " + Strings.T("msg.marked") : string.Empty);
                if (it.Group != group && !string.IsNullOrEmpty(it.Group)) { label = it.Group + ": " + label; group = it.Group; }
                parts.Add(label);
            }
            Say(string.Join(". ", parts) + ".", "f1");
            return;
        }

        var text = new List<string>();
        if (s == "main" && tm != null)
        {
            text.Add(PhoneText.Cap(PhoneNav.ScreenName(s)) + ", " + PhoneText.RoomName(PhoneState.Room) + ".");
        }
        else if (s != "reward") text.Add(PhoneText.Cap(PhoneNav.ScreenName(s)) + ".");

        if (s == "game:chip")
        {
            string sum = ChipGame.Summary();
            if (!string.IsNullOrEmpty(sum)) text.Add(sum);
        }
        else if (PhoneState.HasList(s))
        {
            text.Add(Strings.T("msg.list_count", Strings.Count(PhoneNav.Items.Count, "msg.items_forms")));
        }

        if (s == "main" && tm != null && PhoneEvents.MitaRoom(tm) == PhoneState.Room)
            text.Add(Strings.T("msg.mita_here"));
        if (s == "day" && DayCards.LastDay != null) text.Add(DayCards.LastDay + ".");
        if (s == "dialogue" && DialogueReader.LastLine != null) text.Add(Strings.T("msg.last_line", DialogueReader.LastLine));
        if (s == "reward" && tm != null) text.Add(Strings.T("msg.reward", PhoneEvents.RewardAmount(tm)));
        Say(string.Join(" ", text), "f1");
    }

    public static void F2(bool second)
    {
        PhoneNav.Refresh();
        string s = PhoneState.Screen;
        if (second)
        {
            var tm = PhoneRefs.Tama;
            var items = PhoneNav.Items;
            var names = new List<string>();
            if (tm != null)
            {
                foreach (var (m, owner) in PhoneModel.ActiveMarkers(tm))
                {
                    var t = PhoneModel.MarkerTarget(m, owner, items);
                    if (t != null) names.Add(t.Name);
                }
            }
            Say(names.Count == 0 ? Strings.T("msg.markers_none") : Strings.T("msg.markers", string.Join(", ", names.Distinct())), "f2");
            return;
        }

        if (s == "game:chip") { Say(ChipGame.Cursor() ?? PhoneNav.ScreenName(s), "f2"); return; }
        if (s == "dialogue") { Say(DialogueReader.LastLine ?? Strings.T("msg.no_line"), "f2"); return; }
        if (s == "name")
        {
            string n = NameEntry.CurrentText;
            Say(n.Length == 0 ? Strings.T("name.empty") : Strings.T("name.value", n), "f2");
            return;
        }
        if (!PhoneState.HasList(s)) { Say(PhoneText.Cap(PhoneNav.ScreenName(s)) + ".", "f2"); return; }
        Say(PhoneNav.DescribeLong(PhoneNav.Current), "f2");
    }

    public static void F3(bool second)
    {
        var tm = PhoneRefs.Tama;
        if (tm == null) return;
        if (second)
        {
            int hunger = Bar(() => tm.lineHunger.sizeDelta.x);
            int mood = Bar(() => tm.lineMood.sizeDelta.x);
            Say(Strings.T("msg.bars", hunger, mood), "f3");
            return;
        }
        Say(Strings.T("msg.stats", PhoneModel.Money(), PhoneModel.Energy()), "f3");
    }

    private static int Bar(Func<float> width)
    {
        try { return (int)Math.Round(Math.Clamp(width() / 115f, 0f, 1f) * 100f); }
        catch { return 0; }
    }

    public static void F4(bool second)
    {
        if (second)
        {
            var parts = new List<string>();
            parts.Add(DayCards.LastDay != null ? DayCards.LastDay + "." : Strings.T("msg.day_unknown"));
            parts.Add(DialogueReader.LastLine != null ? Strings.T("msg.last_line", DialogueReader.LastLine) : Strings.T("msg.no_line"));
            Say(string.Join(" ", parts), "f4");
            return;
        }
        Say(GoalWatcher.Current(), "f4");
    }
}
