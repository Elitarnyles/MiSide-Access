#if FULL
namespace MiSideAccess.Scenes.Location13;

internal static class ConsoleFlashCore
{
    internal static bool SayNow(bool known, bool itemRead, float waited, float fallback = 2.5f) => (known && itemRead) || waited > fallback;

    internal static bool ItemRead(int count, int cursor, int readAt) => count > 0 && cursor >= 0 && cursor < count && readAt == cursor;

    internal static bool Queue(float now, float protectUntil, float playerKeyAt, float keyWindow = 0.6f) => now < protectUntil && now - playerKeyAt > keyWindow;

    internal static int F1Kind(bool folders, bool left, bool stopped, bool auto, bool taking)
    {
        if (!folders || !left) return 0;
        if (auto && taking) return 3;
        return stopped && !auto ? 1 : 2;
    }

    internal static bool TakeOnRequest(bool stopped, bool left, bool inSave, bool screenOk) => stopped && left && !inSave && screenOk;

    internal static bool InputStop(bool left, bool inSave, bool alreadyStopped) => left && !inSave && !alreadyStopped;

    internal readonly struct Item
    {
        public readonly int Name;
        public readonly bool NeedChange, IsBack, IsAdv, IsFlash;
        public Item(int name, bool needChange, bool isBack, bool isAdv, bool isFlash) { Name = name; NeedChange = needChange; IsBack = isBack; IsAdv = isAdv; IsFlash = isFlash; }
    }

    internal enum Step { Down, Up, Enter, Fail }

    internal static Step TakeStep(IReadOnlyList<Item> items, int cur, out int target, out bool onFlash)
    {
        onFlash = false;
        int flash = -1, adv = -1, back = -1;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].IsFlash && flash < 0) flash = i;
            else if (items[i].IsAdv && adv < 0) adv = i;
            else if (items[i].IsBack && !items[i].NeedChange && back < 0) back = i;
        }
        target = flash >= 0 ? flash : adv >= 0 ? adv : back;
        if (target < 0) return Step.Fail;
        if (cur == target) { onFlash = target == flash; return Step.Enter; }
        return cur < target ? Step.Down : Step.Up;
    }

    internal static int VersionTarget(IReadOnlyList<Item> items)
    {
        for (int i = 0; i < items.Count; i++) if (items[i].Name == 17 && items[i].NeedChange) return i;
        for (int i = 0; i < items.Count; i++) if (items[i].Name == 16) return i;
        for (int i = 0; i < items.Count; i++) if (items[i].IsBack && items[i].Name == 6) return i;
        return -1;
    }
}
#endif
