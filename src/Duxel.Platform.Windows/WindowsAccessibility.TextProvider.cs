using System.Runtime.InteropServices.Marshalling;
using Duxel.Core;

namespace Duxel.Platform.Windows;

[GeneratedComClass]
internal sealed partial class UiaTextProvider(WindowsAccessibility host, string id, long runtimeId) : IUiaText2
{
    internal WindowsAccessibility Host { get; } = host;
    internal string Id { get; } = id;
    internal long RuntimeId { get; } = runtimeId;

    internal static bool Supports(in UiAccessibilityNode node) => !node.IsPassword && node.TextInfo is not null
        && node.Role is UiAccessibilityRole.Edit or UiAccessibilityRole.SearchBox;

    internal bool Read(out UiAccessibilityElement entry)
    {
        entry = default;
        return Host.Live && Host.Tree.TryGet(Id, out entry) && entry.RuntimeId == RuntimeId && Supports(entry.Node);
    }

    public int GetSelection(out nint ranges)
    {
        ranges = 0;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        var selection = entry.Node.TextInfo!;
        ranges = selection.CanSetSelection
            ? UiaNative.TextRanges([new(this, selection.Content, Math.Min(selection.AnchorCharacterOffset, selection.CaretCharacterOffset),
                Math.Max(selection.AnchorCharacterOffset, selection.CaretCharacterOffset))])
            : UiaNative.TextRanges([]);
        return 0;
    }

    public int GetVisibleRanges(out nint ranges)
    {
        ranges = 0;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        if (entry.Node.TextLayout is not { } layout || entry.Node.Offscreen)
        {
            ranges = UiaNative.TextRanges([]);
            return 0;
        }
        if (layout.Content.CharacterCount == 0)
        {
            ranges = UiaNative.TextRanges([new(this, layout.Content, 0, 0)]);
            return 0;
        }
        var visible = layout.GetBoundedRanges(layout.ClipBounds);
        var result = new UiaTextRangeProvider[visible.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = new(this, layout.Content, visible[i].Start, visible[i].End);
        ranges = UiaNative.TextRanges(result);
        return 0;
    }

    public int GetDocumentRange(out nint range)
    {
        range = 0;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        var content = entry.Node.TextInfo!.Content;
        range = UiaNative.Pointer<IUiaTextRange>(new UiaTextRangeProvider(this, content, 0, content.CharacterCount));
        return 0;
    }

    public int RangeFromChild(nint child, out nint range)
    {
        range = 0;
        return Read(out _) ? UiaNative.InvalidArgument : UiaNative.Unavailable;
    }

    public int RangeFromPoint(UiaPoint point, out nint range)
    {
        range = 0;
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            return UiaNative.InvalidArgument;
        if (!Read(out var entry) || entry.Node.TextLayout is not { } layout || entry.Node.Offscreen)
            return UiaNative.Unavailable;
        var transform = Host.Bounds(new(0, 0, 1, 1));
        var x = (point.X - transform.X) / transform.Width;
        var y = (point.Y - transform.Y) / transform.Height;
        var closest = 0;
        var closestX = double.PositiveInfinity;
        var closestY = double.PositiveInfinity;
        for (var i = 0; i <= layout.Content.CharacterCount; i++)
        {
            var caret = layout.GetRangeExtents(i, i);
            var dx = Math.Abs(x - caret.X);
            var dy = Math.Abs(y - Math.Clamp(y, caret.Y, caret.Y + caret.Height));
            if (dy < closestY || dy == closestY && dx < closestX)
                (closest, closestX, closestY) = (i, dx, dy);
        }
        range = UiaNative.Pointer<IUiaTextRange>(new UiaTextRangeProvider(this, layout.Content, closest, closest));
        return 0;
    }

    public int GetSupportedTextSelection(out int mode)
    {
        mode = 0;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        mode = entry.Node.TextInfo!.CanSetSelection ? 1 : 0;
        return 0;
    }

    public int RangeFromAnnotation(nint annotation, out nint range)
    {
        range = 0;
        // Edit and SearchBox expose validation metadata on the control, without text annotation elements.
        return Read(out _) ? UiaNative.InvalidArgument : UiaNative.Unavailable;
    }

    public int GetCaretRange(out int isActive, out nint range)
    {
        isActive = 0;
        range = 0;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        var text = entry.Node.TextInfo!;
        var caret = text.CaretCharacterOffset;
        range = UiaNative.Pointer<IUiaTextRange>(new UiaTextRangeProvider(this, text.Content, caret, caret));
        isActive = Host.IsFocused(entry) ? 1 : 0;
        return 0;
    }
}
