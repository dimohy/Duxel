namespace Duxel.Core;

public readonly partial struct UiControlContext
{
    public UiVector2 MeasureText<TPresentation>(string text) where TPresentation : IUiTextPresentation =>
        _ui.MeasureTextPresentation<TPresentation>(text);

    internal UiVector2 MeasureContextText(string text) => _ui.MeasureContextWidgetText(text);
}

public sealed partial class UiImmediateContext
{
    private int _allocatedTextPlacements = -1;

    public void Text<TPresentation>(string? text, UiColor? color = null) where TPresentation : IUiTextPresentation =>
        Text<TPresentation>(text, color, false);

    public void Text<TPresentation>(string? text, UiColor? color, bool constrainLayout) where TPresentation : IUiTextPresentation
    {
        EnsureNotMeasuring();
        text ??= string.Empty;
        var context = new UiControlContext(this);
        var assigned = constrainLayout && _layoutChildConstraints && _inputSlotBoundsTier == _popupTierDepth
            ? _inputSlotBounds : null;
        var previousPlacements = _allocatedTextPlacements;
        var columns = _columnsActive;
        var table = _tableActive;
        _allocatedTextPlacements = assigned.HasValue && TPresentation.CanArrange ? 0 : -1;
        if (assigned.HasValue)
        {
            _columnsActive = false;
            _tableActive = false;
        }
        try
        {
            if (assigned is { } bounds && !TPresentation.CanArrange)
            {
                var natural = TPresentation.Measure(context, text);
                if (natural != new UiVector2(bounds.Width, bounds.Height))
                    throw new NotSupportedException("This text presentation must opt into CanArrange and place one common text root to accept a changed parent allocation.");
            }
            TPresentation.Render(context, text, color);
            if (assigned is { } root && TPresentation.CanArrange &&
                (_allocatedTextPlacements != 1 || _lastItemPos != new UiVector2(root.X, root.Y) || _lastItemSize != new UiVector2(root.Width, root.Height)))
                throw new InvalidOperationException("An allocated text presentation must place exactly one common root at the assigned bounds.");
        }
        finally
        {
            _allocatedTextPlacements = previousPlacements;
            _columnsActive = columns;
            _tableActive = table;
        }
    }

    internal UiVector2 MeasureTextPresentation<TPresentation>(string text) where TPresentation : IUiTextPresentation
    {
        var previous = _allocatedTextPlacements;
        _allocatedTextPlacements = 0;
        try
        {
            var context = new UiControlContext(this);
            var natural = TPresentation.Measure(context, text);
            if (!float.IsFinite(natural.X) || !float.IsFinite(natural.Y) || natural.X < 0 || natural.Y < 0)
                throw new InvalidOperationException("Text presentation returned invalid extents.");
            var allocated = ConstrainToLayout(natural);
            if (allocated != natural && !TPresentation.CanArrange)
                throw new NotSupportedException("This text presentation must opt into CanArrange to accept a changed parent allocation.");
            return allocated;
        }
        finally
        {
            _allocatedTextPlacements = previous;
        }
    }

    internal UiTextLayout LayoutControlText(string text)
        => PlaceControlText(MeasureControlText(text, includeBaselineOffset: true));

    internal UiVector2 MeasureControlText(string text, bool includeBaselineOffset = false)
        => MeasureTextInternal(text, _textSettings, _lineHeight, includeBaselineOffset);

    internal UiVector2 MeasureContextWidgetText(string text)
    {
        var size = MeasureControlText(text, includeBaselineOffset: true);
        if (!MeasuresTextBaselines || text.Length == 0)
            return size;

        var settings = GetEffectiveTextSettings(_textSettings, _lineHeight);
        var singleLine = text.AsSpan().IndexOfAny('\r', '\n') < 0;
        if (ShouldUseDirectTextForText(text, settings))
        {
            var fontSize = ResolveDirectTextFontSize(settings);
            if (IsVectorTextLayer())
            {
                var mesh = GetVectorTextMesh(text, (int)MathF.Round(fontSize * 4), fontSize,
                    outlineOnly: CanUseProjectedGlyphs(_builder)).Mesh;
                PublishDirectTextBaselines(mesh.LineBaselines, mesh.Baseline, singleLine);
                return size;
            }
            if (TryGetOrCreateDirectText(text, fontSize, out var entry))
            {
                var rasterOrigin = entry.FontAscent - entry.Baseline;
                PublishDirectTextBaselines(entry.LineBaselines.Translate(rasterOrigin), entry.FontAscent, singleLine);
                return size;
            }
        }

        var first = settings.UseBaseline ? _fontAtlas.Ascent * settings.Scale : 0;
        var lineHeight = _lineHeight * settings.LineHeightScale * settings.Scale;
        SetMeasuredTextBaselines(new(first, first + text.AsSpan().Count('\n') * lineHeight));
        return size;
    }

    private void PublishDirectTextBaselines(UiTextBaselines lines, float defaultFirst, bool singleLine)
    {
        var first = lines.First ?? defaultFirst;
        var last = lines.Last ?? (singleLine ? first : null);
        SetMeasuredTextBaselines(new(first / _contentScale, last / _contentScale));
    }

    internal UiTextLayout PlaceControlText(UiVector2 textSize, bool clipToAllocation = true)
    {
        var size = textSize;
        if (_allocatedTextPlacements >= 0)
        {
            _allocatedTextPlacements++;
            size = ConstrainToLayout(textSize);
        }
        var cursor = AdvanceCursor(size);
        CaptureTextAccessibilityRoot(new(cursor.X, cursor.Y, size.X, size.Y));
        if (_tableActive && _tableColumns > 0)
        {
            var columnWidth = GetTableColumnWidth(_tableColumn);
            var align = _tableColumnAlign.Length > _tableColumn ? _tableColumnAlign[_tableColumn] : 0;
            var padding = ButtonPaddingX;
            var available = MathF.Max(0, columnWidth - padding * 2);
            cursor = new(cursor.X + padding + MathF.Max(0, available - textSize.X) * align, cursor.Y);
        }
        var clip = ResolveItemClipRect();
        if (_allocatedTextPlacements >= 0 && clipToAllocation)
            clip = IntersectRect(clip, new(cursor.X, cursor.Y, size.X, size.Y));
        var visible = IntersectRect(clip, new(cursor.X, cursor.Y, textSize.X, textSize.Y));
        return new(cursor, size, clip, visible.Width > 0 && visible.Height > 0);
    }

    private float? _controlTextWrapWidth;

    // A retained text slot can have a smaller paint box than the width used to break its lines.
    internal ControlTextWrapWidthScope BeginControlTextWrapWidth(float width)
    {
        var previous = _controlTextWrapWidth;
        _controlTextWrapWidth = width;
        return new(this, previous);
    }

    internal readonly struct ControlTextWrapWidthScope(UiImmediateContext ui, float? previous) : IDisposable
    {
        public void Dispose()
        {
            if (ui is not null)
                ui._controlTextWrapWidth = previous;
        }
    }

    internal string WrapControlText(string text)
    {
        if (_controlTextWrapWidth is { } wrapWidth)
            return WrapText(text, wrapWidth);
        if (_allocatedTextPlacements >= 0)
        {
            var parentWidth = GetContentRegionAvail().X;
            return parentWidth > 0 ? WrapText(text, parentWidth) : text;
        }
        var availableWidth = GetWrapWidth(_layouts.Peek().Cursor);
        if (availableWidth <= 0 && _hasWindowRect)
            availableWidth = GetContentRegionAvail().X;
        return availableWidth > 0 ? WrapText(text, availableWidth) : text;
    }
    internal string WrapControlText(string text, float width) => WrapText(text, width);
    internal float ControlTypographyLineHeight => _controlTypographyHeight > 0 ? _controlTypographyHeight : _lineHeight;

    internal void PaintControlText(string text, UiTextLayout layout, UiColor color) =>
        AddTextInternal(_builder, text, layout.Position, color, layout.ClipRect, _textSettings, _lineHeight);
}
