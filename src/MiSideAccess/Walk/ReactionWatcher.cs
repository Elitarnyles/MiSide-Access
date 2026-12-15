using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Input;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Story;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class ReactionWatcher
{
    private sealed class Snap
    {
        public string Room;
        public readonly Dictionary<string, string> Targets = new();
        public readonly HashSet<string> StateKeys = new();
        public readonly HashSet<string> OtherRoom = new();
        public readonly Dictionary<string, int> Items = new();
        public HashSet<string> Present = new();
        public readonly HashSet<string> Glowing = new();
        public int Hint;
        public readonly Dictionary<string, IReadOnlyList<(string Key, string State)>> Puzzles = new();
    }

    private static Snap _before;
    private static string _what;
    private static string _usedKey;
    private static float _at;
    private static double _clockAt;
    private static float _realAt;
    private static int _phase;
    private static bool _sawHold;
    private static bool _saidAny;
    private static readonly HashSet<string> SaidSentences = new();
    private static float _hintSeenAt = float.NegativeInfinity;
    private static int _watchSerial;

    public static float LastUseAt { get; private set; } = float.NegativeInfinity;

    private const float FirstCheck = 0.3f;
    private const float SecondCheck = 1.5f;
    private const float MaxWatch = 15f;

    private static readonly string[] OtherContexts =
        { "goal", "hint", "world-text", "scene", "dialogue", "speaker", "puzzle", "mode", "walk-result", "tetris", "choice" };

    private static string _suppressWhy;

    public static void Reset()
    {
        _before = null;
        _suppressWhy = null;
        SaidSentences.Clear();
        LastUseAt = float.NegativeInfinity;
        _hintSeenAt = float.NegativeInfinity;
    }

    public static bool Watching => _before != null;

    public static void Before(string what, Target used)
    {
        _before = Take();
        _what = what;
        _usedKey = used?.Key;
        _at = Time.realtimeSinceStartup;
        LastUseAt = _at;
        _watchSerial++;
        _clockAt = Speech.Clock;
        _realAt = Time.realtimeSinceStartup;
        _phase = 0;
        _sawHold = false;
        _saidAny = false;
        SaidSentences.Clear();
        ModLog.Line("REACT", $"migawka przed: {what} {used?.Name}");
    }

    private static Snap Take()
    {
        var s = new Snap { Room = Targets.PlayerRoom };
        foreach (var t in Targets.All)
            if (t.Group != TargetGroup.Passages && t.Group != TargetGroup.Furniture && t.Kind != TargetKind.Character)
            {
                if (t.Room != null && s.Room != null && t.Room != s.Room) s.OtherRoom.Add(t.Key);
                s.Targets[t.Key] = t.Name;
                if (t.Kind == TargetKind.State) s.StateKeys.Add(t.Key);
                if (t.Glows) s.Glowing.Add(t.Key);
            }
        s.Present = Targets.PresentThingKeys();
        foreach (var (name, count) in Inventory.Items()) s.Items[name] = count;
        try { s.Hint = WorldRefs.World?.indexHint ?? -1; } catch { s.Hint = -1; }
        var p = SceneProfiles.Current;
        if (p != null)
        {
            foreach (var z in p.Puzzles)
            {
                try { if (z.Active) s.Puzzles[z.Id] = z.Snapshot(); } catch { }
            }
        }
        return s;
    }

    public static void Tick()
    {
        if (!GameplayGate.InWalkFamily) { _before = null; return; }

        string suppressWhy = null;
        bool suppress = false;
        try { suppress = SceneProfiles.Current?.SuppressReaction(out suppressWhy) ?? false; } catch { }
        if (suppress)
        {
            if (_before != null) { ModLog.Line("REACT", $"{_what}: migawka porzucona ({suppressWhy})"); _before = null; }
            if (_suppressWhy != suppressWhy) { _suppressWhy = suppressWhy; ModLog.Line("REACT", $"wstrzymane: {suppressWhy}"); }
            return;
        }
        if (_suppressWhy != null) { ModLog.Line("REACT", "znowu czynne"); _suppressWhy = null; }

        float now = Time.realtimeSinceStartup;
        bool hint = KeyHintWatcher.VisibleHint() != null;
        if (hint) _hintSeenAt = now;

        bool q = hint && Keys.PressedReal(KeyCode.Q);
        bool gameKey = Keys.PressedReal(KeyCode.E) || Keys.PressedReal(KeyCode.Space) || q;
        string keyName = Keys.PressedReal(KeyCode.E) ? "E" : q ? "Q" : "spacja";
        if (_before == null && gameKey)
        {
            if (GameplayGate.Mode == GameplayMode.Walk)
            {
                var pm = WorldRefs.PlayerMove;
                GameObject cast = null;
                try { cast = pm?.objectCastInteractive; } catch { }
                if (cast != null || hint)
                    Before(keyName, Look.TargetFor(cast));
                else if (Keys.PressedReal(KeyCode.E))
                {
                    ModLog.Line("REACT", "E bez celu pod wzrokiem");
                    Speech.SayVerbatim(Strings.T("walk.nothing_to_use"), "walk-nav");
                }
            }
            else if (GameplayGate.Mode == GameplayMode.Hold && hint)
                Before(keyName + " przy prośbie gry", null);
        }
        else if (_before != null && gameKey && hint) LastUseAt = now;

        if (_before == null) return;
        float el = now - _at;
        if (GameplayGate.Mode == GameplayMode.Hold || GameplayGate.Mode == GameplayMode.Tetris) _sawHold = true;

        if (_phase == 0 && el >= FirstCheck)
        {
            _phase = 1;
            Compare();
            return;
        }

        if (_phase == 1)
        {
            bool holdOver = _sawHold && GameplayGate.Mode == GameplayMode.Walk;
            bool timeUp = !_sawHold && el >= SecondCheck;
            bool maxUp = !hint && now - Mathf.Max(_at, _hintSeenAt) >= MaxWatch;
            if (holdOver || timeUp || maxUp)
            {
                Compare();
                Finish();
            }
        }
    }

    private static void Compare()
    {
        var before = _before;
        var after = Take();
        var sentences = new List<string>();

        var puzzleSentences = new List<string>();
        var p = SceneProfiles.Current;
        if (p != null)
        {
            foreach (var z in p.Puzzles)
            {
                try
                {
                    if (!after.Puzzles.TryGetValue(z.Id, out var a)) a = z.Active ? z.Snapshot() : null;
                    before.Puzzles.TryGetValue(z.Id, out var b);
                    if (a == null && b == null) continue;
                    var d = z.Diff(b ?? Array.Empty<(string, string)>(), a ?? Array.Empty<(string, string)>());
                    if (d != null) puzzleSentences.AddRange(d);
                }
                catch (Exception ex) { ModLog.Verbose("REACT", z.Id + ": " + ex.Message); }
            }
        }
        sentences.AddRange(puzzleSentences);

        var gained = new List<string>();
        var lost = new Dictionary<string, int>();
        foreach (var kv in after.Items)
        {
            before.Items.TryGetValue(kv.Key, out int was);
            for (int i = was; i < kv.Value; i++) gained.Add(kv.Key);
        }
        foreach (var kv in before.Items)
        {
            after.Items.TryGetValue(kv.Key, out int now);
            if (now < kv.Value) lost[kv.Key] = kv.Value - now;
        }
        var lostSpoken = lost
            .Where(kv => !puzzleSentences.Any(ps => Names(ps, kv.Key)))
            .Select(kv => kv.Value == 1 ? kv.Key : Inventory.CountName(kv.Key, kv.Value))
            .ToList();
        if (lostSpoken.Count > 0) sentences.Add(Strings.T("walk.item_given", string.Join(", ", lostSpoken)));
        if (gained.Count > 0 || lost.Count > 0)
        {
            string now = Inventory.Spoken();
            sentences.Add(now == null ? Strings.T("walk.item_none_left") : Strings.T("walk.item_taken", now));
        }

        if (before.Room == after.Room)
        {
            var appeared = new List<string>();
            var glowing = new List<string>();
            var changed = new List<string>();
            foreach (var t in Targets.All)
            {
                if (t.Group == TargetGroup.Passages || t.Group == TargetGroup.Furniture || t.Kind == TargetKind.Character || !after.Targets.ContainsKey(t.Key)) continue;
                bool wasListed = before.Targets.ContainsKey(t.Key);
                bool wasPresent = t.Kind == TargetKind.Interactive && before.Present.Contains(t.Key);
                if (!wasListed && !wasPresent)
                {
                    if (!appeared.Contains(t.Name)) appeared.Add(t.Name);
                    continue;
                }
                bool startsGlow = t.Glows && !before.Glowing.Contains(t.Key);
                if (!startsGlow && wasListed) continue;
                if (!Visible(t)) { ModLog.Line("REACT", $"po cichu na liście: {t.Name}"); continue; }
                if (startsGlow) { if (!glowing.Contains(t.Name)) glowing.Add(t.Name); continue; }
                string extra = null;
                try { extra = p?.DescribeExtra(t); } catch { }
                if (!string.IsNullOrWhiteSpace(extra))
                {
                    extra = extra.Trim();
                    changed.Add(t.Name + ": " + Lang.LowerFirst(extra));
                }
                else ModLog.Line("REACT", $"po cichu na liście: {t.Name}");
            }
            var furnitureNames = new HashSet<string>(Targets.InGroup(TargetGroup.Furniture).Select(f => f.Name), StringComparer.Ordinal);
            var gone = before.Targets.Where(kv => !after.Targets.ContainsKey(kv.Key) && kv.Key != _usedKey && !before.StateKeys.Contains(kv.Key)
                                                  && !before.OtherRoom.Contains(kv.Key)
                                                  && !after.Present.Contains(kv.Key)
                                                  && !furnitureNames.Contains(kv.Value)
                                                  && !gained.Contains(kv.Value, StringComparer.OrdinalIgnoreCase))
                                     .Select(kv => kv.Value).Distinct().ToList();
            if (appeared.Count > 0) sentences.Add(Strings.T("walk.appeared", string.Join(", ", appeared)));
            if (glowing.Count > 0) sentences.Add(Strings.T("walk.glow_started", string.Join(", ", glowing)));
            sentences.AddRange(changed.Select(c => c.EndsWith(".") ? c : c + "."));
            if (gone.Count > 0) sentences.Add(Strings.T("walk.disappeared", string.Join(", ", gone)));
        }

        var fresh = sentences.Where(s => SaidSentences.Add(s)).ToList();
        if (fresh.Count == 0) return;
        string text = string.Join(" ", fresh);
        _saidAny = true;
        ModLog.Line("REACT", $"{_what}: {text}");
        int serial = _watchSerial;
        Speech.Say(text, interrupt: false, context: "puzzle", allowRepeat: true, valid: () => _watchSerial == serial);
        History.Add(text);
    }

    private static bool Names(string sentence, string item)
    {
        if (string.IsNullOrEmpty(sentence) || string.IsNullOrEmpty(item)) return false;
        if (sentence.IndexOf(item, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        string first = item.Split(' ')[0];
        return first.Length >= 4 && sentence.IndexOf(first, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool Visible(Target t)
    {
        try { return WorldTextWatcher.Readable(new WorldText { Position = t.Center, Go = t.Go, ReadDistance = 8f }); }
        catch { return false; }
    }

    private static void Finish()
    {
        if (!_saidAny)
        {
            bool other = _sawHold || OtherContexts.Any(c => Speech.LastQueuedAt(c) >= _clockAt - 0.05)
                || Speech.LastHeldAt >= _clockAt - 0.05 || Story.Dialogue3DReader.LastAt >= _realAt - 0.05f;
            if (!other)
            {
                ModLog.Line("REACT", $"{_what}: nic się nie zmieniło");
                int serial = _watchSerial;
                Speech.Say(Strings.T("walk.nothing_changed"), interrupt: false, context: "puzzle", allowRepeat: true, valid: () => _watchSerial == serial);
            }
            else ModLog.Line("REACT", $"{_what}: zmiany ogłosiły inne kroki");
        }
        _before = null;
    }
}

public static class Inventory
{
    private static readonly HashSet<string> UnnamedLogged = new();

    public static List<(string Name, int Count)> Items()
    {
        var result = new List<(string Name, int Count)>();
        var gc = WorldRefs.GameController;
        if (gc == null) return result;
        var profile = SceneProfiles.Current;
        void Add(GameObject go)
        {
            if (go == null) return;
            string raw = go.name ?? string.Empty;
            int paren = raw.IndexOf('(');
            if (paren > 0) raw = raw.Substring(0, paren);
            raw = raw.Trim();
            string name = profile?.ItemName(raw) ?? raw;
            if (name == raw && UnnamedLogged.Add(raw)) ModLog.Line("ITEM-UNNAMED", raw);
            int idx = result.FindIndex(x => x.Name == name);
            if (idx >= 0) result[idx] = (name, result[idx].Count + 1);
            else result.Add((name, 1));
        }
#if !DEMO
        try
        {
            var list = gc.inventoryKeysCase;
            for (int i = 0; list != null && i < list.Count; i++)
            {
                var caseGo = list[i];
                if (caseGo == null) continue;
                var c = caseGo.GetComponent<Il2Cpp.GameController_InventoryCase>();
                if (c == null || c.destroyMe) continue;
                Add(c.itemKey);
            }
        }
        catch { }
        try
        {
            var item = WorldRefs.PlayerMove?.item;
            if (item != null)
            {
                string raw = item.name ?? string.Empty;
                int paren = raw.IndexOf('(');
                if (paren > 0) raw = raw.Substring(0, paren);
                string hand = profile?.HandItemName(raw.Trim());
                if (!string.IsNullOrEmpty(hand) && !result.Any(x => x.Name == hand)) result.Add((hand, 1));
            }
        }
        catch { }
        return result;
#else
        try
        {
            var list = gc.keyItems;
            if (list == null) return result;
            for (int i = 0; i < list.Count; i++) Add(list[i]);
        }
        catch { }
        return result;
#endif
    }

    public static string Spoken()
    {
        var items = Items();
        if (items.Count == 0) return null;
        var profile = SceneProfiles.Current;
        return string.Join(", ", items.Select(x => x.Count == 1 ? x.Name : CountName(x.Name, x.Count)));
    }

    public static string CountName(string name, int n)
    {
        string p = null;
        try { p = SceneProfiles.Current?.Plural(name, n); } catch { }
        return p ?? $"{name} ({n})";
    }
}
