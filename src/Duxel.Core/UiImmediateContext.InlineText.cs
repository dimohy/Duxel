namespace Duxel.Core;

public readonly partial struct UiControlContext
{
    internal float InlineTextLayoutWidth => _ui.InlineTextLayoutWidth;
    internal UiVector2 MeasureInlineText(UiInlineTextSource source, UiVisualTextLines lines, bool wrap)
        => _ui.MeasureInlineText(source, lines, wrap);
}

public sealed partial class UiImmediateContext
{
    internal float InlineTextLayoutWidth => ConstrainLayoutWidth(MathF.Max(0, GetContentRegionAvail().X));

    private UiVector2 PrepareInlineText(UiInlineTextSource source, UiVisualTextLines lines, bool wrap)
    {
        var width = InlineTextLayoutWidth;
        var height = source.Paragraph is { Ellipsis: true }
            ? new UiControlContext(this).LayoutConstraints.MaxHeight : float.PositiveInfinity;
        lines.Prepare(this, source.Source, width, height, ControlTypographyLineHeight, 0,
            wrap && source.Paragraph is not { SingleUnwrappedLine: true }, styled: source);
        var measuredWidth = lines.NativeJustification || lines.HasRangedInlineJustification ? width
            : source.Paragraph.HasValue ? Math.Min(lines.Width, width) : lines.Width;
        return new(measuredWidth, lines.Height);
    }

    internal UiVector2 MeasureInlineText(UiInlineTextSource source, UiVisualTextLines lines, bool wrap)
    {
        using var autoSize = BeginInlineAutoSize(source, lines, wrap);
        using var typography = BeginStyledTypography(source.BaseStyle);
        return ConstrainToLayout(PrepareInlineText(source, lines, wrap));
    }

    internal string? RenderInlineText(UiInlineTextSource source, UiVisualTextLines lines, bool wrap, UiColor? color,
        ref string? identity, string? accessibleText = null, UiItemHorizontalAlign alignment = UiItemHorizontalAlign.Left,
        UiInlineLinkSet? links = null, UiParagraphLayoutObserver? observeLayout = null, Func<UiColor>? foreground = null)
    {
        EnsureNotMeasuring();
        using var autoSize = BeginInlineAutoSize(source, lines, wrap);
        using var typography = BeginStyledTypography(source.BaseStyle);
        var assigned = _layoutChildConstraints && _inputSlotBoundsTier == _popupTierDepth && _inputSlotBounds.HasValue;
        var previous = _allocatedTextPlacements;
        var columns = _columnsActive;
        var table = _tableActive;
        _allocatedTextPlacements = assigned ? 0 : -1;
        if (assigned)
        {
            _columnsActive = false;
            _tableActive = false;
        }
        try
        {
            var measured = PrepareInlineText(source, lines, wrap);
            var size = alignment == UiItemHorizontalAlign.Left && source.ParagraphRanges.Length == 0
                ? measured : ConstrainToLayout(measured);
            var overflow = source.Paragraph is { Overflow: UiInlineTextOverflow.Visible };
            var layout = PlaceControlText(size, clipToAllocation: !overflow);
            var allocatedWidth = layout.Size.X;
            var offsets = layout.Visible || links is not null || observeLayout is not null || overflow && lines.HasInlineIndent
                ? lines.AlignmentOffsets(allocatedWidth, alignment) : default;
            if (observeLayout is not null && IsPresentationPass)
                ObserveParagraphLayout(observeLayout, lines, layout.Size, alignment, offsets);
            if (overflow)
            {
                var painted = new UiVector2(Math.Max(layout.Size.X, lines.Width), Math.Max(layout.Size.Y, lines.Height));
                var left = 0f;
                var right = painted.X;
                if (lines.HasInlineIndent)
                    for (var line = 0; line < offsets.Length; line++)
                    {
                        left = MathF.Min(left, offsets[line]);
                        right = MathF.Max(right, offsets[line] + lines[line].Width);
                    }
                var visible = IntersectRect(layout.ClipRect, new(layout.Position.X + left, layout.Position.Y, right - left, painted.Y));
                layout = layout with { Size = painted, Visible = visible.Width > 0 && visible.Height > 0 };
            }
            else if (source.Paragraph.HasValue)
                layout = layout with { ClipRect = IntersectRect(layout.ClipRect,
                    new(layout.Position.X, layout.Position.Y, layout.Size.X, layout.Size.Y)) };
            if (layout.Visible)
            {
                var ink = foreground?.Invoke();
                using var defaults = ink.HasValue ? BeginTextDefaults(new(Color: ink)) : default;
                PaintInlineVisualLines(lines, layout.Position, ink ?? color ?? _theme.Text, layout.ClipRect,
                    offsets.IsEmpty ? lines.AlignmentOffsets(allocatedWidth, alignment) : offsets);
            }
            if (links is not null)
                return ProcessInlineLinks(links, source.Source, lines, layout, offsets, ref identity);
            return ExposePassiveText(ref identity, accessibleText ?? source.Source,
                new(layout.Position.X, layout.Position.Y, layout.Size.X, layout.Size.Y));
        }
        finally
        {
            _allocatedTextPlacements = previous;
            _columnsActive = columns;
            _tableActive = table;
        }
    }

    private void ObserveParagraphLayout(UiParagraphLayoutObserver observer, UiVisualTextLines lines,
        UiVector2 size, UiItemHorizontalAlign alignment, ReadOnlySpan<float> offsets)
    {
        var key = new UiParagraphLayoutKey(lines, lines.LayoutRevision, size, alignment);
        if (!observer.NeedsLayout(key))
            return;
        var rows = new UiParagraphLineLayout[lines.Count];
        for (var line = 0; line < rows.Length; line++)
            rows[line] = lines.ParagraphLayoutRow(line, offsets.IsEmpty ? 0 : offsets[line], ControlTypographyBaseline);
        var result = new UiParagraphLayoutResult(size, lines.Width - size.X > .01f,
            lines.HiddenInlineLines || lines.EllipsizedInlineLine || lines.Height - size.Y > .01f, rows);
        QueueTextLayoutNotification(() => observer.Publish(key, result));
    }

    private void PaintInlineVisualLines(UiVisualTextLines lines, UiVector2 origin, UiColor color, UiRect clip,
        ReadOnlySpan<float> lineOffsets = default)
    {
        if (!lineOffsets.IsEmpty && lineOffsets.Length != lines.Count)
            throw new InvalidOperationException("Inline alignment offsets must match the prepared line count.");
        if (clip.Width <= 0 || clip.Height <= 0 || lines.Count == 0)
            return;
        if (TryPaintWholeInlineParagraph(lines, origin, color, clip, lineOffsets))
            return;
        // Include neighboring lines for glyph ink extending beyond the advance box.
        var first = Math.Max(0, lines.LineAtY(MathF.Max(0, clip.Y - origin.Y)) - 1);
        var end = Math.Min(lines.Count, lines.LineAtY(MathF.Max(0, clip.Y + clip.Height - origin.Y)) + 2);
        for (var line = first; line < end; line++)
        {
            var lineClip = lines.ClipsInlineRow(line)
                ? IntersectRect(clip, new(clip.X, origin.Y + lines.Y(line), clip.Width, lines.LineHeight(line))) : clip;
            if (lineClip.Height > 0)
                PaintStyledLine(lines, line, new(origin.X + (lineOffsets.IsEmpty ? 0 : lineOffsets[line]), origin.Y), color, lineClip);
        }
    }
}
