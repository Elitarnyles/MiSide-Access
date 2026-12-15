#if FULL
using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Config;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Gameplay;
using MiSideAccess.Localization;
using MiSideAccess.Scenes;
using MiSideAccess.Story;
using UnityEngine;

namespace MiSideAccess.Walk;

public static class Collectibles
{
    internal sealed class Item
    {
        public FlashTaker Ft;
        public string Save;
        public GameObject Take;
        public ObjectInteractive Oi;
        public ObjectAnimationPlayer Anim;
        public CollectiblesCore.Kind Kind;
        public IntPtr Ptr;
        public string Label;
        public bool WasActive;
        public Transform SnapParent;
        public Vector3 SnapPos;
        public Quaternion SnapRot;
        public bool Snapped;
    }

    private static readonly List<Item> Items = new();
    private static readonly Dictionary<IntPtr, Item> ByGo = new();
    private static readonly HashSet<string> SeenSaid = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, (float At, bool Has)> FileCache = new(StringComparer.Ordinal);
    private static int _handle = int.MinValue, _build = -1;
    private static float _scanAt = float.NegativeInfinity;

    private static Item _watchItem;
    private static CollectiblesCore.TakeWatch _watch;
    private static string _watchHow;

    private static float Now => Time.realtimeSinceStartup;

    public static bool Enabled { get { try { return Settings.CollectiblesOnList.Value; } catch { return true; } } }

    internal static bool TestNoShield;

    internal static int Refusals { get; private set; }
    internal static int Interruptions { get; private set; }
    internal static int Saved { get; private set; }

    public static void Reset()
    {
        Items.Clear();
        ByGo.Clear();
        SeenSaid.Clear();
        _scanAt = float.NegativeInfinity;
        _watchItem = null;
        _watch = null;
    }

    internal static void Prepare()
    {
        if (!SceneKind.IsCovered) return;
        EnsureScene();
        Scan();
    }

    private static void EnsureScene()
    {
        int h = SceneKind.ActiveHandle, b = SceneKind.BuildIndex;
        if (h == _handle && b == _build) return;
        _handle = h;
        _build = b;
        Reset();
        TestNoShield = false;
    }

    private static void Scan()
    {
        if (Now - _scanAt < 2f) return;
        _scanAt = Now;
        int handle = SceneKind.ActiveHandle;
        try
        {
            foreach (var ft in Resources.FindObjectsOfTypeAll<FlashTaker>())
            {
                if (ft == null) continue;
                GameObject own, take;
                try { own = ft.gameObject; take = ft.objectTake; } catch { continue; }
                if (own == null || take == null) continue;
                try { if (own.scene.handle != handle) continue; } catch { continue; }
                if (ByGo.ContainsKey(take.Pointer)) continue;
                var it = new Item { Ft = ft, Take = take, Ptr = take.Pointer };
                try { it.Save = ft.save; } catch { }
                try { it.Oi = take.GetComponent<ObjectInteractive>() ?? take.GetComponentInChildren<ObjectInteractive>(true); } catch { }
                if (it.Oi == null) continue;
                it.Anim = TakeAnimation(it.Oi, own);
                it.Kind = CollectiblesCore.KindOf(own.name, it.Save);
                it.Label = Strings.T(CollectiblesCore.NameKey(it.Kind));
                try { it.WasActive = it.Oi.active; } catch { }
                Snap(it);
                Items.Add(it);
                ByGo[it.Ptr] = it;
                var sp = SpotOf(it);
                ModLog.Line("COL-SCAN", FormattableString.Invariant($"rzecz do kolekcji: {it.Label} ({(Settings.DevWalkRun.Value ? it.Save : "klucz ukryty")}), miejsce wzięcia {sp.x:F2};{sp.y:F2};{sp.z:F2}, {(it.Anim != null ? "animacja wzięcia znana" : "bez animacji wzięcia")}"));
            }
        }
        catch (Exception ex) { ModLog.Verbose("COL-SCAN", ex.GetType().Name + " " + ModLog.FirstLine(ex.Message)); }
    }

    private static ObjectAnimationPlayer TakeAnimation(ObjectInteractive oi, GameObject taker)
    {
        try
        {
            var ev = oi.eventClick;
            int n = ev != null ? ev.GetPersistentEventCount() : 0;
            for (int i = 0; i < n; i++)
            {
                UnityEngine.Object tg = null;
                try { tg = ev.GetPersistentTarget(i); } catch { }
                var oap = tg?.TryCast<ObjectAnimationPlayer>();
                if (oap != null) return oap;
            }
        }
        catch { }
        try
        {
            var tr = taker.transform.Find("Animation Take");
            if (tr != null) return tr.GetComponent<ObjectAnimationPlayer>();
        }
        catch { }
        return null;
    }

    private static Item Find(GameObject go)
    {
        if (go == null) return null;
        try { return ByGo.TryGetValue(go.Pointer, out var it) ? it : null; } catch { return null; }
    }

    internal static Vector3 SpotOf(Item it)
    {
        try { if (it.Anim != null && WorldRefs.Alive(it.Anim)) return it.Anim.transform.position; } catch { }
        try { return it.Take.transform.position; } catch { return Vector3.zero; }
    }

    private static void Snap(Item it)
    {
        try
        {
            var tr = it.Take.transform;
            it.SnapParent = tr.parent;
            it.SnapPos = tr.localPosition;
            it.SnapRot = tr.localRotation;
            it.Snapped = true;
        }
        catch { it.Snapped = false; }
    }

    public static bool IsCollectible(Target t) => t != null && t.Kind == TargetKind.Interactive && Find(t.Go) != null;

    public static bool Shown(Target t) => Enabled && IsCollectible(t);

    public static string NameFor(GameObject go)
    {
        if (!Enabled) return null;
        var it = Find(go);
        return it?.Label;
    }

    internal static string RoomOf(Item it)
    {
        try { return SceneProfiles.Current?.RoomOf(it.Take.transform.position); } catch { return null; }
    }

    internal static string RoomOf(Target t)
    {
        var it = Find(t?.Go);
        return it != null ? RoomOf(it) ?? t.Room : t?.Room;
    }

    private static bool FileHas(string save)
    {
        if (string.IsNullOrEmpty(save)) return false;
        if (FileCache.TryGetValue(save, out var c) && Now - c.At < 1f) return c.Has;
        bool has = false;
        try { has = GlobalAM.LoadDataStringExists("Flashes", save); } catch { }
        FileCache[save] = (Now, has);
        return has;
    }

    internal static bool Left(Item it)
    {
        if (it == null || !WorldRefs.Alive(it.Ft) || !WorldRefs.Alive(it.Oi)) return false;
        try { if (!it.Oi.active) return false; } catch { return false; }
        return !FileHas(it.Save);
    }

    internal static List<Item> LeftItems(Func<string, bool> room = null)
    {
        Scan();
        var res = new List<Item>();
        foreach (var it in Items)
        {
            if (!Left(it)) continue;
            if (room != null)
            {
                string r = RoomOf(it);
                bool ok;
                try { ok = room(r); } catch { ok = false; }
                if (!ok) continue;
            }
            res.Add(it);
        }
        return res;
    }

    internal static GameObject LeftInSafeCircle(float cx, float cz, float r, float kill)
    {
        if (!Enabled) return null;
        foreach (var it in LeftItems())
        {
            var sp = SpotOf(it);
            if (CollectiblesCore.SafeInCircle(cx, cz, r, sp.x, sp.z, kill)) return it.Take;
        }
        return null;
    }

    internal static bool LeftGo(GameObject go) => Left(Find(go));

    private static Target TargetOf(Item it)
    {
        if (it == null) return null;
        Targets.RefreshNow();
        foreach (var t in Targets.All)
        {
            if (t.Kind != TargetKind.Interactive) continue;
            if (Find(t.Go) == it) return t;
        }
        return null;
    }

    internal static Target HeldTarget()
    {
        if (!A11y.RealTime.GazeGuide.FlashHolding) return null;
        foreach (var it in Items)
            if (A11y.RealTime.GazeGuide.HoldingFor(it.Take)) return TargetOf(it);
        return null;
    }

    internal static bool SelectHeld()
    {
        var t = HeldTarget();
        if (t == null) { ModLog.Line("COL-TAKE", "czekanie automatu: rzeczy do kolekcji nie ma jeszcze na liście, zaznaczenie bez zmian"); return false; }
        WalkNav.Select(t);
        ModLog.Line("COL-TAKE", $"czekanie automatu: zaznaczona {t.Name}");
        return true;
    }

    internal static void Decorate(Target t)
    {
        var it = Find(t?.Go);
        if (it == null) return;
        if (Enabled) t.Name = it.Label;
        if (A11y.RealTime.GazeGuide.HoldingFor(it.Take))
        {
            var copy = t;
            t.UseInPlace = true;
            t.OnUse = _ => Interact.UseReached(copy);
        }
    }

    public static bool AllowTake(Target t, string how)
    {
        EnsureScene();
        Scan();
        var it = Find(t?.Go);
        if (it == null) return true;
        if (!TestNoShield)
        {
            string zone = DangerZone(it);
            if (zone != null)
            {
                Refusals++;
                ModLog.Line("COL-SHIELD", $"odmowa ({how}): {it.Label}; animacja wzięcia wprowadziłaby gracza w strefę gry {(Settings.DevWalkRun.Value ? zone : "(nazwa w trybie testowym)")}");
                Speech.SayVerbatim(Strings.T("col.shield", it.Label), "walk-nav");
                return false;
            }
        }
        else ModLog.Line("COL-SHIELD", $"tryb testowy: ochrona wyłączona ({how}): {it.Label}");
        StartWatch(it, how);
        return true;
    }

    private static string DangerZone(Item it)
    {
        var spot = SpotOf(it);
        var feet = WorldRefs.FeetOrZero;
        float radius = 0.3f;
        try { var cap = WorldRefs.Capsule; if (cap != null) radius = cap.radius; } catch { }
        float limit = radius + CollectiblesCore.ShieldMargin;
        GameObject player = null;
        try { player = WorldRefs.PlayerObject; } catch { }
        var samples = CollectiblesCore.ShieldSamples(feet.x, feet.y, feet.z, spot.x, spot.y, spot.z);
        try
        {
            foreach (var te in UnityEngine.Object.FindObjectsOfType<Trigger_Event>())
            {
                if (te == null) continue;
                bool enabled, active, loop, used, forPlayer;
                try
                {
                    enabled = te.enabled && te.gameObject.activeInHierarchy;
                    active = te.triggerActive;
                    loop = te.loop;
                    used = te.enterTime;
                    var tg = te.objectTarget;
                    forPlayer = tg == null || player == null || tg.Pointer == player.Pointer;
                }
                catch { continue; }
                if (!enabled || active || (!loop && used) || !forPlayer) continue;
                if (!StartsAnim(te)) continue;
                Collider col = null;
                try { col = te.GetComponent<Collider>(); } catch { }
                if (col == null) continue;
                try { if (!col.enabled) continue; } catch { continue; }
                foreach (var s in samples)
                {
                    float d = Dist(col, new Vector3(s.X, s.Y, s.Z));
                    if (d < limit) return MiSideAccess.UI.UiText.PathOf(te.gameObject) + FormattableString.Invariant($" ({d:F2} m)");
                }
            }
        }
        catch (Exception ex) { ModLog.Verbose("COL-SHIELD", ex.GetType().Name); }
        return null;
    }

    private static bool StartsAnim(Trigger_Event te)
    {
        try
        {
            var ev = te.eventEnter;
            int n = ev != null ? ev.GetPersistentEventCount() : 0;
            for (int i = 0; i < n; i++)
            {
                string m = null, type = null;
                try { m = ev.GetPersistentMethodName(i); } catch { }
                try
                {
                    var tg = ev.GetPersistentTarget(i);
                    if (tg != null)
                    {
                        if (tg.TryCast<PlayerMove>() != null) type = "PlayerMove";
                        else if (tg.TryCast<ObjectAnimationPlayer>() != null) type = "ObjectAnimationPlayer";
                        else if (tg.TryCast<ObjectAnimationPlayerHold>() != null) type = "ObjectAnimationPlayerHold";
                        else type = "inny";
                    }
                }
                catch { type = null; }
                if (CollectiblesCore.StartsPlayerAnimation(type, m)) return true;
            }
        }
        catch { }
        return false;
    }

    private static float Dist(Collider col, Vector3 p)
    {
        try
        {
            var bc = col.TryCast<BoxCollider>();
            if (bc != null)
            {
                var tr = bc.transform;
                var l = tr.InverseTransformPoint(p) - bc.center;
                var s = tr.lossyScale;
                var h = bc.size * 0.5f;
                return CollectiblesCore.BoxDistance(l.x, l.y, l.z, h.x, h.y, h.z, s.x, s.y, s.z);
            }
            var b = col.bounds;
            var c = b.center; var e = b.extents;
            return CollectiblesCore.BoxDistance(p.x - c.x, p.y - c.y, p.z - c.z, e.x, e.y, e.z, 1f, 1f, 1f);
        }
        catch { return float.MaxValue; }
    }

    private static void StartWatch(Item it, string how, bool edge = false)
    {
        if (_watchItem == it && _watch != null) return;
        _watchItem = it;
        _watch = new CollectiblesCore.TakeWatch(Time.time);
        _watchHow = how;
        _watchEdge = edge;
        ModLog.Line("COL-TAKE", $"wzięcie ({how}): {it.Label}; pilnuję zapisu");
    }

    private static bool _watchEdge;

    private static void WatchTick()
    {
        var it = _watchItem;
        if (it == null || _watch == null) return;
        if (!WorldRefs.Alive(it.Ft))
        {
            if (FreshFileHas(it.Save)) { Saved++; ModLog.Line("COL-TAKE", FormattableString.Invariant($"wzięte ({_watchHow}): {it.Label} w kolekcji po {Time.time - _watch.StartedAt:F1} s")); Targets.MarkDirty("rzecz do kolekcji wzięta"); }
            else
            {
                ModLog.Line("COL-TAKE", $"{it.Label}: obiekt rzeczy zniknął bez zapisu (gra usunęła pomieszczenie)");
                if (!_watchEdge || _watch.AnimSeen)
                {
                    string lost = Strings.T("col.lost", Noun(it));
                    Speech.Say(lost, interrupt: false, context: "walk-nav", allowRepeat: true, important: true, maxReturns: 1);
                    History.Add(lost);
                }
            }
            _watchItem = null;
            _watch = null;
            return;
        }
        bool saved = Now - _fileAt > 0.25f && FreshFileHas(it.Save);
        bool takeAnim = false, otherAnim = false;
        string clip = null;
        try
        {
            var pm = WorldRefs.PlayerMove;
            if (pm != null && pm.animationRun)
            {
                var now = pm.scrAnimationNow;
                clip = now?.animationStart?.name;
                if (now != null && it.Anim != null && now.Pointer == it.Anim.Pointer) takeAnim = true;
                else if (now != null) otherAnim = true;
                else takeAnim = it.Anim == null;
            }
        }
        catch { }
        var step = _watch.Step(Time.time, saved, takeAnim, otherAnim);
        if (step == CollectiblesCore.TakeStep.Running) return;
        if (step == CollectiblesCore.TakeStep.Saved)
        {
            Saved++;
            ModLog.Line("COL-TAKE", FormattableString.Invariant($"wzięte ({_watchHow}): {it.Label} w kolekcji po {Time.time - _watch.StartedAt:F1} s"));
            Targets.MarkDirty("rzecz do kolekcji wzięta");
        }
        else if (_watchEdge && !_watch.AnimSeen) ModLog.Line("COL-TAKE", $"{it.Label}: gra wyłączyła rzecz bez animacji wzięcia ({_watch.Why}); bez przywracania");
        else Interrupted(it, _watch.Why, clip, _watch.ByOtherAnim);
        _watchItem = null;
        _watch = null;
    }

    private static float _fileAt = float.NegativeInfinity;

    private static bool FreshFileHas(string save)
    {
        _fileAt = Now;
        FileCache.Remove(save ?? string.Empty);
        return FileHas(save);
    }

    private static string Noun(Item it) => Strings.T(CollectiblesCore.NounKey(it.Kind));

    private static void Interrupted(Item it, string why, string clip, bool byScene)
    {
        Interruptions++;
        ModLog.Line("COL-TAKE", $"PRZERWANE: {it.Label} nie trafił do kolekcji ({why}; animacja gracza teraz: {clip ?? "-"}); rzecz wraca na miejsce i na listę");
        try
        {
            var mag = it.Take.GetComponent<Transform_Magnet>();
            if (mag != null) mag.active = false;
        }
        catch { }
        try
        {
            if (it.Snapped)
            {
                var tr = it.Take.transform;
                if (tr.parent == null || it.SnapParent == null || tr.parent.Pointer != it.SnapParent.Pointer) tr.SetParent(it.SnapParent, false);
                tr.localPosition = it.SnapPos;
                tr.localRotation = it.SnapRot;
            }
        }
        catch (Exception ex) { ModLog.Line("COL-TAKE", "powrót na miejsce: " + ex.GetType().Name); }
        try { it.Oi.Activation(true); } catch (Exception ex) { ModLog.Line("COL-TAKE", "ObjectInteractive.Activation: " + ex.GetType().Name); }
        it.WasActive = true;
        Targets.MarkDirty("przerwane wzięcie");
        string text = Strings.T(byScene ? "col.interrupted" : "col.interrupted_plain", Noun(it));
        Speech.Say(text, interrupt: false, context: "walk-nav", allowRepeat: true, important: true, maxReturns: 1);
        History.Add(text);
    }

    public static void Tick()
    {
        if (!SceneKind.IsCovered) return;
        EnsureScene();
        Scan();
        WatchTick();
        foreach (var it in Items)
        {
            bool act;
            try { act = WorldRefs.Alive(it.Oi) && it.Oi.active; } catch { act = false; }
            if (act && _watchItem != it) Snap(it);
            if (it.WasActive && !act && WorldRefs.Alive(it.Ft) && _watchItem == null) StartWatch(it, "klawisz gry albo gra", edge: true);
            it.WasActive = act;
        }
        if (!Enabled || !GameplayGate.InWalkFamily) return;
        SeenTick();
        NoReturnTick();
    }

    private static void SeenTick()
    {
        bool chase = false;
        try { chase = A11y.RealTime.GazeGuide.Available || A11y.RealTime.EscapeGuide.Available; } catch { }
        if (chase) return;
        string room = Targets.PlayerRoom;
        var feet = WorldRefs.FeetOrZero;
        foreach (var t in Targets.All)
        {
            if (t.Kind != TargetKind.Interactive) continue;
            var it = Find(t.Go);
            if (it == null) continue;
            string key = CollectiblesCore.SeenKey(t.Key, room);
            if (!SeenSaid.Add(key)) continue;
            string text;
            try { text = Strings.T("col.seen", Lang.LowerFirst(it.Label), Geo.Meters(t.FlatDistance(feet)), Geo.HourAt(Geo.HourOf(feet, t.Center, Look.Yaw))); }
            catch { text = Strings.T("col.seen", Lang.LowerFirst(it.Label), string.Empty, string.Empty); }
            ModLog.Line("COL-SEEN", $"{it.Label} na liście w pomieszczeniu {room ?? "-"}");
            SceneBeats.Once(key, text, maxReturns: 1);
        }
    }

    private static void NoReturnTick()
    {
        IReadOnlyList<NoReturnPoint> points = null;
        try { points = SceneProfiles.Current?.NoReturnPoints; } catch { }
        if (points == null) return;
        foreach (var p in points)
        {
            if (p == null || SceneBeats.HasFired(p.Id)) continue;
            bool due;
            try { due = p.Due != null && p.Due(); } catch { due = false; }
            if (!due) continue;
            var left = LeftItems(p.Covers);
            if (p.FlashOnly) left.RemoveAll(x => x.Kind != CollectiblesCore.Kind.Flash);
            if (left.Count == 0) continue;
            var names = left.Select(x => Lang.LowerFirst(x.Label)).Distinct().ToList();
            string list = CollectiblesCore.JoinNames(names, Strings.T("col.and"));
            string text;
            try { text = string.Format(p.Text, list); } catch { text = p.Text; }
            ModLog.Line("COL-WARN", $"przypomnienie przed miejscem bez powrotu ({p.Id}): rzeczy do kolekcji {left.Count}");
            SceneBeats.Once(p.Id, text, maxReturns: 1);
            if (p.SelectItem)
            {
                var t = TargetOf(left[0]);
                if (t != null) { WalkNav.Select(t); ModLog.Line("COL-WARN", $"przypomnienie ({p.Id}): zaznaczona {t.Name}"); }
            }
        }
    }
}

public sealed class NoReturnPoint
{
    public string Id;
    public Func<bool> Due;
    public Func<string, bool> Covers;
    public string Text;
    public bool FlashOnly;
    public bool SelectItem;
}
#endif
