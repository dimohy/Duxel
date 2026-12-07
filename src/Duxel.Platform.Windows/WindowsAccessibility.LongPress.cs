using System.Runtime.InteropServices.Marshalling;
using Duxel.Core;

namespace Duxel.Platform.Windows;

// UI Automation has no separate long-press pattern. A fragment child supplies a second standard Invoke action.
[GeneratedComClass]
internal sealed partial class UiaLongPressProvider(WindowsAccessibility host, UiAccessibilityElement owner)
    : UiaElementProvider(host, owner.Node.Id, ~owner.RuntimeId), IUiaInvoke
{
    private readonly long _ownerRuntimeId = owner.RuntimeId;

    private bool ReadOwner(out UiAccessibilityElement entry)
    {
        entry = default;
        return Host.Live && Host.Tree.TryGet(Id!, out entry) && entry.RuntimeId == _ownerRuntimeId &&
            entry.Node.LongPressLabel is not null;
    }

    protected override bool Read(out UiAccessibilityElement element)
    {
        element = default;
        if (!ReadOwner(out var entry))
            return false;
        var row = entry.Node;
        var action = new UiAccessibilityNode(row.Id + "/LongPress", row.Id, UiAccessibilityRole.Button,
            row.LongPressLabel!, row.Bounds, row.Enabled, row.Offscreen, false, Focusable: false, ValuePattern: false);
        element = entry with { Node = action, RuntimeId = RuntimeId };
        return true;
    }

    public override int GetPatternProvider(int pattern, out nint value)
    {
        value = 0;
        if (!ReadOwner(out _))
            return UiaNative.Unavailable;
        if (pattern == 10000)
            value = UiaNative.Pointer<IUiaInvoke>(this);
        return 0;
    }

    public override int Navigate(int direction, out nint value)
    {
        value = 0;
        if (!ReadOwner(out var row))
            return UiaNative.Unavailable;
        if (direction is < 0 or > 4)
            return UiaNative.InvalidArgument;
        var target = direction switch { 0 => row.Node.Id, 2 => row.LastChild, _ => null };
        if (target is not null && Host.Find(target) is { } provider)
            value = UiaNative.Pointer<IUiaFragment>(provider);
        return 0;
    }

    public override int SetFocus() => ReadOwner(out _) ? UiaNative.InvalidOperation : UiaNative.Unavailable;

    public int Invoke() => WindowsAccessibility.Result(Host.Tree.RequestAction(Id!, _ownerRuntimeId,
        UiAccessibilityAction.LongPress, wait: false));
}
