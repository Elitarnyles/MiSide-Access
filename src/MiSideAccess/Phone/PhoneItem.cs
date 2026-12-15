using Il2Cpp;
using MiSideAccess.UI;
using UnityEngine;

namespace MiSideAccess.Phone;

public enum PhoneItemKind
{
    UiButton,
    UnityButton,
    Trigger,
    Virtual,
}

public sealed class PhoneItem
{
    public GameObject Go;
    public PhoneItemKind Kind;
    public string Name;
    public string Group;

    public string Short;

    public Func<string> Detail;

    public bool Marked;

    public Vector2? Pos;

    public ButtonMouseClick Button;
    public UnityEngine.UI.Button UButton;
    public Trigger_MouseClick Trigger;

    public Action Activate;

    public string Key;

    public IntPtr Ptr
    {
        get { try { return Go == null ? IntPtr.Zero : Go.Pointer; } catch { return IntPtr.Zero; } }
    }

    public string StableKey => Key ?? (Ptr == IntPtr.Zero ? Name : Ptr.ToString());

    public string LogName => Go == null ? "(" + Name + ")" : UiText.PathOf(Go);

    public string Label => string.IsNullOrEmpty(Short) ? Name : Name + ", " + Short;
}
