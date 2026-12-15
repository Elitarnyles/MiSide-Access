using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone.Games;

public static class CartridgeGame
{
    private static int _lastActiveCarts = -1;
    private static IntPtr _lastHeld;
    private static int _lastBolts = -1;
    private static bool _lastUpFree, _lastPlanFree, _lastUpOn = true, _lastPlanOn = true;
    private static int _lastReady = -1;

    private static bool _viewPending;
    private static float _viewSince;
    private static bool _anyPartSeen;
    private static readonly HashSet<int> Orientations = new();
    private static bool _rayFallback;
    private static int _fullOrientation;
    private static Vector3 _lastHeldPos;

    private static int _visFrame = -1;
    private static bool _synced;
    private static readonly Dictionary<IntPtr, bool> VisCache = new();

    private static readonly Vector3 HoldPosition = new(0f, 11.5f, 1f);

    private const float SettleTimeout = 1.5f;

    public static void Reset()
    {
        _lastActiveCarts = -1;
        _lastHeld = IntPtr.Zero;
        _lastBolts = -1;
        _lastUpFree = _lastPlanFree = false;
        _lastUpOn = _lastPlanOn = true;
        _lastReady = -1;
        _viewPending = false;
        _anyPartSeen = false;
        Orientations.Clear();
        _rayFallback = false;
        VisCache.Clear();
        _visFrame = -1;
    }

    public static bool ViewPending => _viewPending;

    private static TamagotchiGame_Cartridge Game
    {
        get
        {
            var mg = PhoneState.Minigame;
            if (mg == null) return null;
            try { return mg.GetComponent<TamagotchiGame_Cartridge>(); } catch { return null; }
        }
    }

    private static GameObject[] Carts(TamagotchiGame_Cartridge c)
    {
        try { return new[] { c.cartridge1, c.cartridge2, c.cartridge3 }; }
        catch { return Array.Empty<GameObject>(); }
    }

    private static bool Ready(TamagotchiGame_Cartridge c, int i)
    {
        try { return i == 0 ? c.cassette1Ready : i == 1 ? c.cassette2Ready : c.cassette3Ready; }
        catch { return false; }
    }

    private static Trigger_MouseClick T(GameObject go)
    {
        try { return go == null ? null : go.GetComponent<Trigger_MouseClick>(); } catch { return null; }
    }

    private static bool PartOn(GameObject go)
    {
        var t = T(go);
        try { return go != null && go.activeInHierarchy && t != null && t.active; } catch { return false; }
    }

    private static List<(GameObject Go, string Name)> Parts(TamagotchiGame_Cartridge_Cartridge cc)
    {
        var list = new List<(GameObject, string)>();
        try
        {
            var bolts = new[] { cc.bolt1, cc.bolt2, cc.bolt3, cc.bolt4 };
            for (int i = 0; i < bolts.Length; i++)
                if (PartOn(bolts[i])) list.Add((bolts[i], Strings.T("cart.bolt", i + 1)));
            if (PartOn(cc.up)) list.Add((cc.up, Strings.T("cart.up")));
            if (PartOn(cc.plan)) list.Add((cc.plan, Strings.T("cart.plan")));
        }
        catch { }
        return list;
    }

    public static bool Visible(GameObject part) => VisibleWhy(part, out _);

    private static bool VisibleWhy(GameObject part, out string hit)
    {
        hit = null;
        if (part == null) return false;
        if (_rayFallback) { hit = "(bez sprawdzania)"; return true; }

        int f = Time.frameCount;
        if (f != _visFrame) { _visFrame = f; _synced = false; VisCache.Clear(); }
        IntPtr p;
        try { p = part.Pointer; } catch { return false; }
        if (VisCache.TryGetValue(p, out bool cached)) return cached;

        bool v;
        try { v = Raycast(part, out hit); }
        catch (Exception ex)
        {
            ModLog.Verbose("CART-RAY", "wyjątek: " + ex.Message);
            hit = "(wyjątek)";
            v = true;
        }
        VisCache[p] = v;
        return v;
    }

    private static bool Raycast(GameObject part, out string firstHit)
    {
        firstHit = "nic";
        var cam = PhoneRefs.Camera;
        if (cam == null) { firstHit = "(brak kamery)"; return true; }
        var col = part.GetComponent<Collider>();
        if (col == null || !col.enabled) { firstHit = "(część bez włączonej kolizji)"; return false; }

        if (!_synced) { Physics.SyncTransforms(); _synced = true; }
        int mask = ~0;
        try
        {
            var gc = GameRefs.GameController;
            if (gc != null) mask = gc.layerMouse.value;
        }
        catch { }

        var b = col.bounds;
        Vector3 right = cam.transform.right, up = cam.transform.up;
        float ex = Math.Max(b.extents.x, Math.Max(b.extents.y, b.extents.z)) * 0.5f;
        var points = new[] { b.center, b.center + right * ex, b.center - right * ex, b.center + up * ex, b.center - up * ex };
        IntPtr target = part.Pointer;
        foreach (var pt in points)
        {
            Vector3 sp = cam.WorldToScreenPoint(pt);
            if (sp.z <= 0f) continue;
            Ray ray = cam.ScreenPointToRay(sp);
            if (!Physics.Raycast(ray, out RaycastHit hit, 100f, mask)) continue;
            var go = hit.collider?.gameObject;
            if (go == null) continue;
            if (go.Pointer == target) { firstHit = UiText.SafeName(go); return true; }
            if (firstHit == "nic") firstHit = UiText.SafeName(go);
        }
        return false;
    }

    public static void BuildItems(List<PhoneItem> list)
    {
        var c = Game;
        if (c == null) return;
        string gItems = Strings.T("phone.group.items");
        string gParts = Strings.T("phone.group.parts");

        var sw = c.transform.Find("InteractiveSwitch");
        if (sw != null && sw.gameObject.activeInHierarchy)
            list.Add(new PhoneItem { Go = sw.gameObject, Kind = PhoneItemKind.Trigger, Trigger = T(sw.gameObject), Name = Strings.T("cart.switch"), Group = gItems, Pos = PhoneText.ScreenPos(sw.gameObject) });

        GameObject held = null;
        try { held = c.takeCassette; } catch { }

        var carts = Carts(c);
        for (int i = 0; i < carts.Length; i++)
        {
            var go = carts[i];
            if (go == null || !go.activeInHierarchy) continue;
            bool isHeld = held != null && held.Pointer == go.Pointer;
            list.Add(new PhoneItem
            {
                Go = go,
                Kind = PhoneItemKind.Trigger,
                Trigger = T(go),
                Name = Strings.T("cart.cartridge", i + 1),
                Short = Ready(c, i) ? Strings.T("cart.ready") : isHeld ? Strings.T("cart.held") : null,
                Group = gItems,
                Pos = PhoneText.ScreenPos(go),
            });
        }

        if (held == null) return;
        TamagotchiGame_Cartridge_Cartridge cc = null;
        try { cc = held.GetComponent<TamagotchiGame_Cartridge_Cartridge>(); } catch { }
        if (cc == null) return;

        if (_viewPending) return;
        foreach (var (go, name) in Parts(cc))
        {
            if (!Visible(go)) continue;
            list.Add(new PhoneItem { Go = go, Kind = PhoneItemKind.Trigger, Trigger = T(go), Name = name, Group = gParts, Pos = PhoneText.ScreenPos(go) });
        }
    }

    private static int BoltsOn(TamagotchiGame_Cartridge_Cartridge cc)
    {
        int n = 0;
        try
        {
            foreach (var b in new[] { cc.bolt1, cc.bolt2, cc.bolt3, cc.bolt4 })
                if (PartOn(b)) n++;
        }
        catch { }
        return n;
    }

    private static bool Free(GameObject go)
    {
        var t = T(go);
        return PhoneActions.TriggerUsable(t);
    }

    public static bool HandleKey()
    {
        var c = Game;
        if (c == null) return false;
        bool left = Input.Keys.Pressed(KeyCode.LeftArrow), right = Input.Keys.Pressed(KeyCode.RightArrow);
        if (!left && !right) return false;

        GameObject held = null;
        try { held = c.takeCassette; } catch { }
        if (held == null)
        {
            Say(Strings.T("cart.rotate_need_held"));
            return true;
        }

#if DEMO
        try
        {
            var r = c.rotation;
            float before = r.x;
            r.x = Normalize(r.x + (left ? 90f : -90f));
            c.rotation = r;
            Orientations.Add(Orientation(r.x));
            ModLog.Line("CART", $"obrót kartridża: rotation.x {before:F0} -> {r.x:F0} (jak przeciągnięcie myszą)");
        }
        catch (Exception ex) { ModLog.Call("TamagotchiGame_Cartridge.rotation", ex); return true; }
#else
        try
        {
            var holder = c.targetRotation;
            var cas = held.transform;
            float angle = left ? 90f : -90f;
            if (holder != null)
            {
                holder.rotation = Quaternion.AngleAxis(angle, Vector3.right) * holder.rotation;
                Quaternion keep = cas.rotation;
                holder.rotation = Quaternion.identity;
                cas.rotation = keep;
            }
            else cas.rotation = Quaternion.AngleAxis(angle, Vector3.right) * cas.rotation;
            _fullOrientation = (_fullOrientation + (left ? 1 : 3)) % 4;
            Orientations.Add(_fullOrientation);
            ModLog.Line("CART", $"obrót kartridża: ćwierć obrotu {(left ? "w lewo" : "w prawo")}, położenie {_fullOrientation} (jak przytrzymanie i ruch myszą)");
        }
        catch (Exception ex) { ModLog.Call("TamagotchiGame_Cartridge.targetRotation", ex); return true; }
#endif

        PhoneActions.ResetAfk();
        PhoneEvents.NoteReaction();
        _viewPending = true;
        _viewSince = Time.realtimeSinceStartup;
        Say(Strings.T("cart.turning"));
        return true;
    }

    private static float Normalize(float a)
    {
        a %= 360f;
        if (a > 180f) a -= 360f;
        if (a <= -180f) a += 360f;
        return a;
    }

    private static int Orientation(float x) => ((int)Math.Round((x - 80f) / 90f) % 4 + 4) % 4;

    public static void Tick()
    {
        var c = Game;
        if (c == null) return;

        try
        {
            var carts = Carts(c);
            int active = carts.Count(g => g != null && g.activeInHierarchy);
            if (_lastActiveCarts == 0 && active > 0)
            {
                PhoneEvents.Say(Strings.T("cart.fell", active));
                PhoneNav.Refresh();
            }
            _lastActiveCarts = active;

            int ready = 0;
            for (int i = 0; i < carts.Length; i++) if (Ready(c, i)) ready++;
            if (_lastReady >= 0 && ready > _lastReady)
            {
                int left = carts.Length - ready;
                PhoneEvents.Say(Strings.T("cart.done", left));
                PhoneNav.FocusGroup(Strings.T("phone.group.items"));
            }
            _lastReady = ready;

            var held = c.takeCassette;
            IntPtr hp = held == null ? IntPtr.Zero : held.Pointer;
            TamagotchiGame_Cartridge_Cartridge cc = held == null ? null : held.GetComponent<TamagotchiGame_Cartridge_Cartridge>();

            if (hp != IntPtr.Zero && hp != _lastHeld && cc != null)
            {
                int idx = Array.FindIndex(carts, g => g != null && g.Pointer == hp);
                PhoneEvents.Say(Strings.T("cart.taken", Strings.T("cart.cartridge", idx + 1), BoltsOn(cc)));
                _lastBolts = BoltsOn(cc);
                _lastUpFree = Free(cc.up); _lastPlanFree = Free(cc.plan);
                _lastUpOn = PartOn(cc.up); _lastPlanOn = PartOn(cc.plan);
                _anyPartSeen = false;
                Orientations.Clear();
#if DEMO
                try { Orientations.Add(Orientation(c.rotation.x)); } catch { }
#else
                _fullOrientation = 0;
                Orientations.Add(0);
#endif
                _viewPending = true;
                _viewSince = Time.realtimeSinceStartup;
            }
            else if (cc != null && hp == _lastHeld)
            {
                int bolts = BoltsOn(cc);
                if (bolts < _lastBolts) { PhoneEvents.Say(Strings.T("cart.bolt_out", bolts)); PhoneNav.Refresh(); }
                _lastBolts = bolts;

                bool upFree = Free(cc.up), planFree = Free(cc.plan);
                bool upOn = PartOn(cc.up), planOn = PartOn(cc.plan);
                if (!upOn && _lastUpOn) { PhoneEvents.Say(Strings.T("cart.part_off", Strings.T("cart.up"))); PhoneNav.Refresh(); }
                else if (upFree && !_lastUpFree) PhoneEvents.Say(Strings.T("cart.part_free", Strings.T("cart.up")));
                if (!planOn && _lastPlanOn) { PhoneEvents.Say(Strings.T("cart.part_off", Strings.T("cart.plan"))); PhoneNav.Refresh(); }
                else if (planFree && !_lastPlanFree) PhoneEvents.Say(Strings.T("cart.part_free", Strings.T("cart.plan")));
                _lastUpFree = upFree; _lastPlanFree = planFree; _lastUpOn = upOn; _lastPlanOn = planOn;
            }
            if (hp == IntPtr.Zero) _viewPending = false;
            _lastHeld = hp;

            if (_viewPending && held != null && cc != null && Settled(c, held)) AnnounceView(c, cc);
        }
        catch (Exception ex) { ModLog.Verbose("CART", ex.Message); }
    }

    private static bool Settled(TamagotchiGame_Cartridge c, GameObject held)
    {
        if (Time.realtimeSinceStartup - _viewSince > SettleTimeout) return true;
#if !DEMO
        try
        {
            var p = held.transform.position;
            bool still = (p - _lastHeldPos).sqrMagnitude < 0.000001f;
            _lastHeldPos = p;
            return still && Time.realtimeSinceStartup - _viewSince > 0.3f;
        }
        catch { return true; }
#else
        try
        {
            var r = c.rotation;
            var target = Quaternion.Euler(r.x, 0f, r.y);
            float angle = Quaternion.Angle(held.transform.rotation, target);
            float dist = Vector3.Distance(held.transform.position, HoldPosition);
            return angle < 3f && dist < 0.05f;
        }
        catch { return true; }
#endif
    }

    private static void AnnounceView(TamagotchiGame_Cartridge c, TamagotchiGame_Cartridge_Cartridge cc)
    {
        _viewPending = false;
        float rx = 0f;
#if DEMO
        try { rx = c.rotation.x; } catch { }
#endif

        var parts = Parts(cc);
        var seen = new List<GameObject>();
        foreach (var (go, name) in parts)
        {
            bool v = VisibleWhy(go, out string hit);
            ModLog.Line("CART-RAY", $"rotation.x={rx:F0} {name}: {(v ? "widać" : "zasłonięta")} (promień trafia: {hit})");
            if (v) seen.Add(go);
        }

        if (seen.Count == 0 && parts.Count > 0 && !_anyPartSeen && Orientations.Count >= 4 && !_rayFallback)
        {
            _rayFallback = true;
            ModLog.Line("CART-RAY", "w żadnym położeniu promień nie trafia w części; od teraz lista bez sprawdzania widoczności");
            foreach (var (go, _) in parts) seen.Add(go);
        }

        PhoneNav.Refresh();
        string gParts = Strings.T("phone.group.parts");
        var listed = PhoneNav.Items.Where(i => i.Group == gParts).ToList();
        string text;
        if (listed.Count > 0)
        {
            _anyPartSeen = true;
            var names = listed.Select(i => i.Marked ? i.Name + ", " + Strings.T("msg.marked") : i.Name);
            text = Strings.T("cart.view", string.Join(", ", names));
            PhoneNav.FocusGroup(gParts);
        }
        else if (parts.Count == 0) return;
        else text = Strings.T("cart.view_none");
        ModLog.Line("CART-VIEW", $"rotation.x={rx:F0}: {text}");
        PhoneEvents.Say(text);
    }

    private static void Say(string text) => A11y.Speech.Say(text, interrupt: true, context: "phone-nav", allowRepeat: true);
}
