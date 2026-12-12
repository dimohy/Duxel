namespace Duxel.Core;

public enum UiLineHeightAlignment { Proportional, Top, Center, Bottom }

[Flags]
public enum UiLineHeightTrim { None = 0, FirstLineTop = 1, LastLineBottom = 2, Both = FirstLineTop | LastLineBottom }

public enum UiLineHeightMode { Fixed, Minimum, Tight }

/// <summary>Places the font within the requested line height and trims extra space at paragraph boundaries.</summary>
[UiDslOptions]
public readonly record struct UiParagraphLineHeightStyle
{
    public UiParagraphLineHeightStyle(UiLineHeightAlignment alignment, UiLineHeightTrim trim = UiLineHeightTrim.Both,
        UiLineHeightMode mode = UiLineHeightMode.Fixed, float? topRatio = null)
    {
        if (!Enum.IsDefined(alignment) || !Enum.IsDefined(trim) || !Enum.IsDefined(mode) ||
            topRatio is { } ratio && (!float.IsFinite(ratio) || ratio < 0 || ratio > 1))
            throw new ArgumentOutOfRangeException(nameof(topRatio), "Line height requires valid alignment, trim, mode and a top ratio between 0 and 1.");
        TopRatio = topRatio ?? alignment switch
        {
            UiLineHeightAlignment.Top => 0,
            UiLineHeightAlignment.Center => .5f,
            UiLineHeightAlignment.Bottom => 1,
            _ => null
        };
        Trim = trim;
        Mode = mode;
    }

    private float? TopRatio { get; }
    private UiLineHeightTrim Trim { get; }
    private UiLineHeightMode Mode { get; }

    internal (float Above, float Below) Place(float desired, float naturalHeight, float naturalAbove, bool first, bool last)
    {
        var naturalBelow = naturalHeight - naturalAbove;
        var difference = desired - naturalHeight;
        if (difference < 0 && Mode == UiLineHeightMode.Minimum)
            return (naturalAbove, naturalBelow);
        var ratio = TopRatio ?? (naturalHeight > 0 ? Math.Clamp(naturalAbove / naturalHeight, 0, 1) : .5f);
        var below = naturalBelow + difference * (difference < 0 ? ratio : 1 - ratio);
        var above = desired - below;
        var trimTop = (Trim & UiLineHeightTrim.FirstLineTop) != 0;
        var trimBottom = (Trim & UiLineHeightTrim.LastLineBottom) != 0;
        var protectBoundaries = difference < 0 && Mode == UiLineHeightMode.Fixed;
        if (first && (protectBoundaries || (difference >= 0 ? trimTop : !trimTop)))
            above = naturalAbove;
        if (last && (protectBoundaries || (difference >= 0 ? trimBottom : !trimBottom)))
            below = naturalBelow;
        return (above, below);
    }
}

internal sealed partial class UiVisualTextLines
{
    internal bool HasInlineLineHeight => _nativeParagraph is not null &&
        (InlineParagraph is { LineHeightStyle: not null } || _unpaddedInlineLines is not null);

    private void PlaceInlineLineHeights(int count)
    {
        if (!HasInlineLineHeight)
            return;
        var y = 0f;
        for (var index = 0; index < count; index++)
        {
            var (above, below) = InlineLineHeight(index, count);
            var row = _nativeParagraph!.Lines.Span[index];
            var height = above + below;
            _lines[index] = _lines[index] with { Y = y, Height = height };
            _nativeParagraphLineOffsets[index] = y + above - (row.Top + row.Baseline) * _nativeParagraphScale;
            y += height;
        }
        Height = y;
    }

    private (float Above, float Below) InlineLineHeight(int index, int count)
    {
        if (_unpaddedInlineLines is { } unpadded)
        {
            var (above, below) = unpadded[index];
            return ApplyParagraphFontPadding(index, count, above, below);
        }
        var style = InlineParagraph!.Value.LineHeightStyle!.Value;
        var rows = _nativeParagraph!.Lines.Span;
        // Keep the existing first-font line-height convention outside collapsed rows.
        var native = rows[0].HasCollapsedText || rows[index].HasCollapsedText ? rows[index] : rows[0];
        var placement = style.Place(_lineHeight, native.Height * _nativeParagraphScale, native.Baseline * _nativeParagraphScale,
            index == 0, index == count - 1);
        return ApplyParagraphFontPadding(index, count, placement.Above, placement.Below);
    }

    private float InlineEndHeight(int count)
    {
        var (above, below) = InlineLineHeight(count - 1, count);
        return _lines[count - 1].Y + above + below;
    }

    internal float StyledParagraphOffsetY(int line, UiVisualStyledParagraphRow fragment)
    {
        if (fragment.Layout.NativeParagraph is not null)
        {
            var baseline = fragment.Baseline ?? (HasInlineLineHeight ? NativeLineBaseline(line) : (float?)null);
            if (baseline.HasValue)
                return baseline.Value - fragment.Layout.NativeLineBaseline(fragment.Line);
        }
        return Y(line) - fragment.Layout.Y(fragment.Line);
    }

    private float NativeLineBaseline(int line)
    {
        var row = _nativeParagraph!.Lines.Span[line];
        return _nativeParagraphLineOffsets[line] + (row.Top + row.Baseline) * _nativeParagraphScale;
    }

    internal (float Top, float Height) InlineLinkVerticalBounds(int line)
    {
        var row = _lines[line];
        if (_inlineParagraphRows.Count > 0 && StyledParagraphRows.TryGetValue(line, out var region))
        {
            var (regionTop, regionHeight) = region.Layout.InlineLinkVerticalBounds(region.Line);
            var topInRow = MathF.Max(row.Y, StyledParagraphOffsetY(line, region) + regionTop);
            return (topInRow, MathF.Min(regionHeight, MathF.Max(0, row.Y + row.Height - topInRow)));
        }
        if (!HasInlineLineHeight)
            return (row.Y, row.Height);
        var source = this;
        var offset = 0f;
        var nativeLine = line;
        if (StyledParagraphRows.TryGetValue(line, out var fragment) && fragment.Layout.NativeParagraph is not null)
        {
            source = fragment.Layout;
            offset = StyledParagraphOffsetY(line, fragment);
            nativeLine = fragment.Line;
        }
        var native = source._nativeParagraph!.Lines.Span[nativeLine];
        var top = offset + source._nativeParagraphLineOffsets[nativeLine] + native.Top * source._nativeParagraphScale;
        var baselineTop = MathF.Max(row.Y, top);
        return (baselineTop, MathF.Max(0, MathF.Min(row.Y + row.Height, top + native.Height * source._nativeParagraphScale) - baselineTop));
    }
}
