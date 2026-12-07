using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Duxel.Core;

namespace Duxel.Platform.Windows;

[GeneratedComClass]
internal sealed partial class UiaTextRangeProvider(UiaTextProvider owner, UiAccessibilityTextContent content, int start, int end) : IUiaTextRange
{
    private readonly UiaTextProvider _owner = owner;
    private readonly UiAccessibilityTextContent _content = content;
    private long _range = Pack(start, end);

    private static long Pack(int start, int end) => ((long)start << 32) | (uint)end;
    private UiAccessibilityTextRange Range
    {
        get { var pair = Volatile.Read(ref _range); return new((int)(pair >> 32), (int)pair); }
        set => Volatile.Write(ref _range, Pack(value.Start, value.End));
    }

    // An edit publishes new immutable content. A stale COM range must never act on the replacement text.
    private bool Read(out UiAccessibilityElement entry)
        => _owner.Read(out entry) && ReferenceEquals(entry.Node.TextInfo!.Content, _content);

    private nint Pointer(UiAccessibilityTextRange range)
        => UiaNative.Pointer<IUiaTextRange>(new UiaTextRangeProvider(_owner, _content, range.Start, range.End));

    private static unsafe UiaTextRangeProvider? Unwrap(nint pointer) => pointer == 0 ? null
        : ComInterfaceMarshaller<IUiaTextRange>.ConvertToManaged((void*)pointer) as UiaTextRangeProvider;

    private bool SameDocument(UiaTextRangeProvider other) => ReferenceEquals(_owner.Host, other._owner.Host)
        && _owner.Id == other._owner.Id && _owner.RuntimeId == other._owner.RuntimeId;

    public int Clone(out nint range)
    {
        range = 0;
        if (!Read(out _))
            return UiaNative.Unavailable;
        range = Pointer(Range);
        return 0;
    }

    public int Compare(nint target, out int same)
    {
        same = 0;
        if (!Read(out _))
            return UiaNative.Unavailable;
        if (Unwrap(target) is not { } other)
            return UiaNative.InvalidArgument;
        same = SameDocument(other) && ReferenceEquals(_content, other._content) && Range == other.Range ? 1 : 0;
        return 0;
    }

    private int ReadEndpoints(int endpoint, nint target, int targetEndpoint, out int otherOffset)
    {
        otherOffset = 0;
        if ((uint)endpoint > 1 || (uint)targetEndpoint > 1 || Unwrap(target) is not { } other || !SameDocument(other))
            return UiaNative.InvalidArgument;
        if (!Read(out _) || !ReferenceEquals(_content, other._content))
            return UiaNative.Unavailable;
        var range = other.Range;
        otherOffset = targetEndpoint == 0 ? range.Start : range.End;
        return 0;
    }

    public int CompareEndpoints(int endpoint, nint target, int targetEndpoint, out int comparison)
    {
        comparison = 0;
        var result = ReadEndpoints(endpoint, target, targetEndpoint, out var offset);
        if (result != 0)
            return result;
        var range = Range;
        comparison = (endpoint == 0 ? range.Start : range.End).CompareTo(offset);
        return 0;
    }

    public int MoveEndpointByRange(int endpoint, nint target, int targetEndpoint)
    {
        var result = ReadEndpoints(endpoint, target, targetEndpoint, out var offset);
        if (result == 0)
            SetEndpoint(endpoint, offset);
        return result;
    }

    public int GetText(int maxLength, out nint text)
    {
        text = 0;
        if (maxLength < -1)
            return UiaNative.InvalidArgument;
        if (!Read(out _))
            return UiaNative.Unavailable;
        var range = Range;
        var first = _content.GetUtf16Offset(range.Start);
        var last = _content.GetUtf16Offset(range.End);
        if (maxLength >= 0 && last - first > maxLength)
        {
            last = first + maxLength;
            if (char.IsLowSurrogate(_content.Text[last]))
                last--;
        }
        text = UiaNative.Bstr(_content.Text[first..last]);
        return 0;
    }

    public int FindText(nint text, int backward, int ignoreCase, out nint range)
    {
        range = 0;
        if (!Read(out _))
            return UiaNative.Unavailable;
        if (text == 0)
            return UiaNative.InvalidArgument;
        var query = Marshal.PtrToStringBSTR(text);
        if (query.Length == 0)
            return UiaNative.InvalidArgument;
        var bounds = Range;
        var first = _content.GetUtf16Offset(bounds.Start);
        var last = _content.GetUtf16Offset(bounds.End);
        var comparison = ignoreCase != 0 ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var search = _content.Text.AsSpan(first, last - first);
        var index = backward != 0 ? search.LastIndexOf(query, comparison) : search.IndexOf(query, comparison);
        if (index < 0)
            return 0;
        var startOffset = first + index;
        var endOffset = startOffset + query.Length;
        if (char.IsLowSurrogate(_content.Text[startOffset]) || endOffset < _content.Text.Length && char.IsLowSurrogate(_content.Text[endOffset]))
            return 0;
        range = Pointer(new(_content.GetCharacterOffset(startOffset), _content.GetCharacterOffset(endOffset)));
        return 0;
    }

    private static UiaVariant Attribute(in UiAccessibilityNode node, int attribute) => attribute switch
    {
        UiaNative.IsReadOnlyAttribute => UiaVariant.Boolean(node.ReadOnly),
        UiaNative.ForegroundColorAttribute when node.TextAppearance is { HasUniformPaint: true } appearance
            => UiaVariant.Integer((int)(appearance.Foreground.Rgba & 0xFFFFFF)),
        _ => default
    };

    public int GetAttributeValue(int attribute, out UiaVariant value)
    {
        value = default;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        value = Attribute(entry.Node, attribute);
        if (value.Type != 0)
            return 0;
        var result = UiaNative.UiaGetReservedNotSupportedValue(out var unavailable);
        if (result >= 0)
            value = new() { Type = 13, Data = new() { Pointer = unavailable } };
        return result;
    }

    public int FindAttribute(int attribute, UiaVariant value, int backward, out nint range)
    {
        range = 0;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        var expected = Attribute(entry.Node, attribute);
        if (expected.Type == value.Type && (expected.Type == 3 && expected.Data.Integer == value.Data.Integer
            || expected.Type == 11 && (expected.Data.Boolean != 0) == (value.Data.Boolean != 0)))
            range = Pointer(Range);
        return 0;
    }

    public int GetEnclosingElement(out nint element)
    {
        element = 0;
        if (!Read(out _) || _owner.Host.Find(_owner.Id) is not { } provider || provider.RuntimeId != _owner.RuntimeId)
            return UiaNative.Unavailable;
        element = UiaNative.Pointer<IUiaSimple>(provider);
        return 0;
    }

    public int GetChildren(out nint children)
    {
        children = 0;
        if (!Read(out _))
            return UiaNative.Unavailable;
        children = UiaNative.SafeArrayCreateVector(13, 0, 0);
        return children == 0 ? unchecked((int)0x8007000E) : 0;
    }

    public int GetBoundingRectangles(out nint rectangles)
    {
        rectangles = 0;
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        var range = Range;
        if (range.Start == range.End || entry.Node.Offscreen || entry.Node.TextLayout is not { } layout)
        {
            rectangles = UiaNative.TextRectangles([]);
            return 0;
        }
        var screen = _owner.Host.Bounds(new(0, 0, 1, 1));
        List<UiaBounds> result = [];
        List<UiRect> cells = [];
        for (var lineIndex = 0; lineIndex < layout.LineCount; lineIndex++)
        {
            var line = layout.GetLine(lineIndex);
            for (var offset = Math.Max(range.Start, line.Start); offset < Math.Min(range.End, line.End); offset++)
            {
                var box = UiImmediateContext.IntersectRect(layout.GetCharacterExtents(offset), layout.ClipBounds);
                if (box.Width > 0 && box.Height > 0)
                    cells.Add(box);
            }
            if (cells.Count == 0)
                continue;
            cells.Sort(static (a, b) => a.X.CompareTo(b.X));
            var run = cells[0];
            for (var i = 1; i < cells.Count; i++)
            {
                var next = cells[i];
                if (next.X <= run.X + run.Width + .1f && next.Y < run.Y + run.Height && run.Y < next.Y + next.Height)
                {
                    var y = MathF.Min(run.Y, next.Y);
                    run = new(run.X, y, MathF.Max(run.X + run.Width, next.X + next.Width) - run.X,
                        MathF.Max(run.Y + run.Height, next.Y + next.Height) - y);
                }
                else
                {
                    result.Add(ToScreen(run, screen));
                    run = next;
                }
            }
            result.Add(ToScreen(run, screen));
            cells.Clear();
        }
        rectangles = UiaNative.TextRectangles(CollectionsMarshal.AsSpan(result));
        return 0;
    }

    private static UiaBounds ToScreen(UiRect rect, UiaBounds origin) => new()
    {
        X = origin.X + rect.X * origin.Width,
        Y = origin.Y + rect.Y * origin.Height,
        Width = rect.Width * origin.Width,
        Height = rect.Height * origin.Height
    };

    public int Select()
    {
        if (!Read(out var entry))
            return UiaNative.Unavailable;
        if (entry.Node.TextInfo is not { CanSetSelection: true } info)
            return UiaNative.InvalidOperation;
        var range = Range;
        var desired = new UiAccessibilityTextInfo(_content, _content.GetUtf16Offset(range.End), _content.GetUtf16Offset(range.Start),
            info.CanSetSelection, info.CanEditText);
        return WindowsAccessibility.Result(_owner.Host.Tree.RequestTextSelection(_owner.Id, _owner.RuntimeId, desired));
    }

    public int AddToSelection() => Read(out _) ? UiaNative.InvalidOperation : UiaNative.Unavailable;
    public int RemoveFromSelection() => Read(out _) ? UiaNative.InvalidOperation : UiaNative.Unavailable;

    public int ScrollIntoView(int alignToTop)
    {
        if (!Read(out _))
            return UiaNative.Unavailable;
        var range = Range;
        var scroll = new UiAccessibilityTextScroll(_content, _content.GetUtf16Offset(range.Start), _content.GetUtf16Offset(range.End),
            alignToTop != 0 ? UiAccessibilityTextScrollPlacement.TopEdge : UiAccessibilityTextScrollPlacement.BottomEdge);
        return WindowsAccessibility.Result(_owner.Host.Tree.RequestTextScroll(_owner.Id, _owner.RuntimeId, scroll));
    }

    private void SetEndpoint(int endpoint, int offset)
    {
        var range = Range;
        Range = endpoint == 0 ? new(offset, Math.Max(offset, range.End)) : new(Math.Min(range.Start, offset), offset);
    }
}
