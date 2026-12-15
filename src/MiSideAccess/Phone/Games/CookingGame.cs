using Il2Cpp;
using MiSideAccess.A11y;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Localization;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone.Games;

public static class CookingGame
{
    private const float CutTarget = 20f;
    private const int CutFrames = 6;
    private const int FallbackFrames = 10;

    private static int _cutStep = -1;
    private static float _cutFrom;
    private static int _cutIndexBefore;
    private static int _cutFoodBefore;
    private static int _fallbackWait;

    private static bool _lastCanCut;
    private static IntPtr _lastFood;
    private static int _lastIndexCut = -1;
    private static bool _lastReady;

    public static void Reset()
    {
        _cutStep = -1;
        _fallbackWait = 0;
        _lastCanCut = false;
        _lastFood = IntPtr.Zero;
        _lastIndexCut = -1;
        _lastReady = false;
    }

    private static TamagotchiGame_Cooking Game
    {
        get
        {
            var mg = PhoneState.Minigame;
            if (mg == null) return null;
            try { return mg.GetComponent<TamagotchiGame_Cooking>(); } catch { return null; }
        }
    }

    private static string FoodName(GameObject go)
    {
        string n = UiText.SafeName(go);
        if (n.StartsWith("Carrot", StringComparison.Ordinal)) return Strings.T("cook.carrot");
        if (n.StartsWith("Potato", StringComparison.Ordinal)) return Strings.T("cook.potato");
        return Strings.T("phone.obj.unknown");
    }

    private static int CutsLeft(TamagotchiGame_Cooking c)
    {
        try
        {
            var f = c.food[c.indexCutFood];
            int len = f.cutObject?.Length ?? 0;
            return Math.Max(0, len - c.indexCut);
        }
        catch { return -1; }
    }

    public static void BuildItems(List<PhoneItem> list)
    {
        var c = Game;
        if (c == null) return;
        string group = Strings.T("phone.group.items");

        GameObject onBoard = null;
        try { onBoard = c.foodTakeNow; } catch { }

        try
        {
            var food = c.food;
            for (int i = 0; i < food.Length; i++)
            {
                var f = food[i];
                if (f == null || f.tObj == null || f.ready) continue;
                var go = f.tObj.gameObject;
                var t = go.GetComponent<Trigger_MouseClick>();
                bool there = onBoard != null && onBoard.Pointer == go.Pointer;
                list.Add(new PhoneItem
                {
                    Go = go,
                    Kind = PhoneItemKind.Trigger,
                    Trigger = t,
                    Name = FoodName(go),
                    Short = there ? Strings.T("cook.on_board") : null,
                    Group = group,
                    Pos = PhoneText.ScreenPos(go),
                });
            }
        }
        catch { }

        if (onBoard != null)
        {
            var pointer = c.transform.Find("InterfaceCut/Pointer");
            list.Add(new PhoneItem
            {
                Go = pointer?.gameObject,
                Key = "cook-knife",
                Kind = PhoneItemKind.Virtual,
                Name = Strings.T("cook.knife"),
                Short = KnifeState(c),
                Group = group,
                Activate = CutOnce,
                Pos = pointer == null ? null : PhoneText.ScreenPos(pointer.gameObject),
            });
        }
    }

    private static string KnifeState(TamagotchiGame_Cooking c)
    {
        try
        {
            if (c.cutBack) return Strings.T("cook.knife_back").TrimEnd('.').ToLowerInvariant();
            if (c.canCut) return Strings.T("cook.knife_hint");
        }
        catch { }
        return null;
    }

    public static bool HandleKey()
    {
        var c = Game;
        if (c == null) return false;
        if (!Input.Keys.Pressed(KeyCode.DownArrow)) return false;
        bool onBoard = false;
        try { onBoard = c.foodTakeNow != null; } catch { }
        if (!onBoard) return false;
        CutOnce();
        return true;
    }

    public static void CutOnce()
    {
        var c = Game;
        if (c == null) return;
        PhoneActions.ResetAfk();

        bool canCut = false, cutBack = false, onBoard = false;
        try { canCut = c.canCut; cutBack = c.cutBack; onBoard = c.foodTakeNow != null; } catch { }

        if (!onBoard) { Speech.Say(Strings.T("cook.not_ready"), context: "phone-nav"); return; }
        if (cutBack) { Speech.Say(Strings.T("cook.knife_back"), context: "phone-nav"); return; }
        if (!canCut) { Speech.Say(Strings.T("msg.wait"), context: "phone-nav"); return; }
        if (_cutStep >= 0) return;

        try
        {
            _cutFrom = c.sliderCut.sizeDelta.y;
            _cutIndexBefore = c.indexCut;
            _cutFoodBefore = c.indexCutFood;
        }
        catch { return; }
        _cutStep = 0;
        _fallbackWait = 0;
        PhoneEvents.ExpectReaction(new PhoneItem { Name = Strings.T("cook.knife"), Kind = PhoneItemKind.Virtual });
        ModLog.Line("CALL", $"krojenie: pasek {_cutFrom:F0} -> {CutTarget:F0} przez {CutFrames} klatek");
    }

    public static void Tick()
    {
        var c = Game;
        if (c == null) { _cutStep = -1; return; }

        DriveCut(c);
        Watch(c);
    }

    private static void DriveCut(TamagotchiGame_Cooking c)
    {
        if (_cutStep < 0) return;
        try
        {
            bool cut = c.cutBack || c.indexCut != _cutIndexBefore || c.foodTakeNow == null;
            if (cut)
            {
                _cutStep = -1;
                return;
            }

            if (_cutStep < CutFrames)
            {
                _cutStep++;
                float y = Mathf.Lerp(_cutFrom, CutTarget, _cutStep / (float)CutFrames);
                var sd = c.sliderCut.sizeDelta;
                c.sliderCut.sizeDelta = new Vector2(sd.x, y);
                return;
            }

            if (++_fallbackWait >= FallbackFrames)
            {
                _cutStep = -1;
                ModLog.Line("COOK-FALLBACK", $"gra nie zarejestrowała cięcia po zejściu paska do {CutTarget}; mod woła Cut()");
                c.Cut();
                ModLog.Call("TamagotchiGame_Cooking.Cut (zapas)");
            }
        }
        catch (Exception ex)
        {
            _cutStep = -1;
            ModLog.Call("krojenie: pasek noża", ex);
        }
    }

    private static void Watch(TamagotchiGame_Cooking c)
    {
        try
        {
            IntPtr food = IntPtr.Zero;
            var f = c.foodTakeNow;
            if (f != null) food = f.Pointer;
            bool canCut = c.canCut;
            int index = c.indexCut;
            bool ready = c.ready;

            if (food != IntPtr.Zero && food != _lastFood)
            {
                PhoneEvents.Say(Strings.T("cook.taken", FoodName(f)));
                PhoneNav.FocusKey("cook-knife");
            }
            else if (food == IntPtr.Zero && _lastFood != IntPtr.Zero && !ready)
            {
                PhoneEvents.Say(Strings.T("cook.food_done"));
                PhoneNav.Refresh();
            }

            if (food != IntPtr.Zero && canCut && !_lastCanCut && _lastIndexCut <= 0 && index == 0)
                PhoneEvents.Say(Strings.T("cook.knife_ready"));

            if (food != IntPtr.Zero && food == _lastFood && index > _lastIndexCut && _lastIndexCut >= 0)
            {
                int left = CutsLeft(c);
                ModLog.Line("EVT", $"cięcie {index}, zostało {left}");
                PhoneEvents.Say(Strings.T("cook.cut", left), interrupt: true);
            }

            _lastFood = food;
            _lastCanCut = canCut;
            _lastIndexCut = food == IntPtr.Zero ? -1 : index;
            _lastReady = ready;
        }
        catch { }
    }
}
