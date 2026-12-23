namespace Duxel.Core;

internal sealed partial class UiVisualTextLines
{
    private PlatformTextParagraphLayout? _nativeParagraph;
    internal WholeParagraphMaskKey? WholeParagraphMask { get; private set; }
    internal float WholeParagraphOffsetY { get; private set; }
    private float _nativeParagraphScale;
    internal bool NativeJustification { get; private set; }
    private UiResolvedParagraphIndent _inlineIndent;
    private bool _inlineIndentRightToLeft;
    internal bool HasInlineIndent => !_inlineIndent.IsEmpty || HasRangedInlineIndent;
    private float[] _nativeParagraphLineOffsets = [];
    private PlatformFontVerticalBounds?[]? _paragraphFontBounds;
    private (float Above, float Below)[]? _unpaddedInlineLines;
    private int[] _nativeParagraphRunStarts = [], _nativeParagraphPaintRuns = [];
    private PlatformTextMeshResult?[] _nativeParagraphMeshes = [];
    private System.Collections.BitArray? _emptyNativeParagraphRasters;
    internal PlatformTextParagraphLayout? NativeParagraph => _nativeParagraph;
    internal float NativeParagraphScale => _nativeParagraphScale;
    internal float NativeParagraphLineOffset(int line) => _nativeParagraphLineOffsets[line];
    internal ReadOnlySpan<int> NativeParagraphPaintRuns(int line) =>
        _nativeParagraphPaintRuns.AsSpan(_nativeParagraphRunStarts[line], _nativeParagraphRunStarts[line + 1] - _nativeParagraphRunStarts[line]);
    internal PlatformTextMeshResult? NativeParagraphMesh(int run) => _nativeParagraphMeshes[run];
    internal void RememberNativeParagraphMesh(int run, PlatformTextMeshResult mesh) => _nativeParagraphMeshes[run] = mesh;
    internal bool HasEmptyNativeParagraphRaster(int run) => _emptyNativeParagraphRasters?[run] == true;
    internal void RememberEmptyNativeParagraphRaster(int run) =>
        (_emptyNativeParagraphRasters ??= new(_nativeParagraph!.Runs.Length))[run] = true;

    private void ClearNativeParagraph()
    {
        _nativeParagraph = null;
        NativeJustification = false;
        _inlineIndent = default;
        _inlineIndentRightToLeft = false;
        WholeParagraphMask = null;
        _nativeParagraphLineOffsets = [];
        _paragraphFontBounds = null;
        _unpaddedInlineLines = null;
        _nativeParagraphRunStarts = [];
        _nativeParagraphPaintRuns = [];
        _nativeParagraphMeshes = [];
        _emptyNativeParagraphRasters = null;
    }

    private bool TryBuildNativeStyledParagraph(UiImmediateContext ui, string text, float width, bool wrap)
    {
        if (_styledSource is not (UiInlineTextSource or UiInlineFlowTextSource or UiMarkdownTextSource or UiStyledTextSliceSource or UiCodeDocument or UiDisplayStyledTextSource))
            return false;
        var projection = _styledSource.Projection;
        // Tables retain their separate cell layout and clipping contract.
        if (_styledSource.Tables.Any(table => _styledSource.ActiveBlock is not { } active
            || active.Start >= table.Source.End || active.End <= table.Source.Start))
            return false;
        var map = projection.SourceToDisplay;
        var editorParagraph = (_styledSource as UiDisplayStyledTextSource)?.Paragraph;
        var (editorFixedDirection, resolveEditorDirection) = editorParagraph is { } editor
            ? UnicodeParagraphDirection.Resolve(editor.TextDirection, editor.RightToLeft) : default;
        var editorBaseDirection = editorFixedDirection ?? (editorParagraph?.TextDirection == UiTextParagraphDirection.Content &&
            UnicodeParagraphDirection.LocaleRightToLeft(ui.EditorLocaleList));
        var rightToLeft = _styledSource is UiInlineTextSource { RightToLeft: true } or UiInlineFlowTextSource { RightToLeft: true }
            or UiStyledTextSliceSource { RightToLeft: true } || editorBaseDirection;
        var plainInline = _styledSource is UiInlineTextSource { BaseStyle: { Flags: UiStyledTextFlags.None, Defaults: null } };
        var inlineParagraph = InlineParagraph;
        var justify = wrap && float.IsFinite(width) && (inlineParagraph?.Alignment == UiParagraphAlignment.Justify ||
            editorParagraph?.Alignment == UiParagraphAlignment.Justify);
        var indent = editorParagraph?.ResolveIndent(ui) ??
            (inlineParagraph is { Indent: { } inheritedIndent } ? ui.ResolveParagraphIndent(inheritedIndent) : default);
        var wrapping = editorParagraph?.Wrapping ?? inlineParagraph?.Wrapping ?? default;
        var hyphenate = wrap ? wrapping.HyphenationFor(projection.Text) : null;
        var findBreaks = wrap ? wrapping.FindBreaks : null;
        var useAddressWordBreaks = wrap && (wrapping.UseAddressWordBreaks ||
            _styledSource is UiDisplayStyledTextSource && ui.EditorUsesAddressWordBreaks) &&
            PlatformParagraphAddressBreaks.MayContainAddress(projection.Text);
        var resolveDirection = resolveEditorDirection ?? inlineParagraph?.ResolveDirection;
        var resolveIsolates = wrapping.ResolveBidiIsolates ?? (editorParagraph is not null
            ? UnicodeParagraphDirection.ResolveBidiIsolates : (Func<string, string>?)null);
        var includeFontPadding = editorParagraph?.IncludeFontPadding == true || inlineParagraph?.IncludeFontPadding == true;
        if (!ui.TryCreateNativeStyledParagraph(projection, width, wrap, rightToLeft, plainInline,
            out var paragraph, out var heights, out var scale, out var wholeRequest, out var firstFont, _styledSource as UiCodeDocument, justify, indent,
            wrapping.Strategy, hyphenate, findBreaks, resolveIsolates, resolveDirection,
            ignoreAuthoredSoftHyphens: wrap && wrapping.IgnoreAuthoredSoftHyphens,
            suppressNativeHyphens: wrap && wrapping.SuppressNativeHyphens, useAddressWordBreaks: useAddressWordBreaks))
        {
            if (rightToLeft || justify || !indent.IsEmpty || includeFontPadding ||
                _styledSource is UiDisplayStyledTextSource && ui.EditorHasShaping ||
                wrap && (wrapping.Strategy != UiParagraphBreakStrategy.Simple || findBreaks is not null || hyphenate is not null) ||
                resolveDirection is not null || inlineParagraph is { LineHeightStyle: not null } ||
                editorParagraph is { LineHeight: not null, LineHeightStyle: not null })
                throw new NotSupportedException("The selected paragraph options require native paragraph shaping.");
            return false;
        }
        if (!projection.NativeAtomsCanWrap)
            foreach (var atom in projection.Atoms)
            {
                var start = map[atom.Start];
                var end = map[atom.End];
                foreach (var line in paragraph!.Lines.Span)
                    if (line.Start > start && line.Start < end)
                        return false;
            }
        _nativeParagraph = paragraph;
        NativeJustification = justify;
        _inlineIndent = indent;
        _inlineIndentRightToLeft = rightToLeft;
        _emptyNativeParagraphRasters = null;
        _nativeParagraphScale = scale;
        _lines.Clear();
        ClearStyledTables();
        Width = 0;
        Height = 0;
        EffectiveWidth = width;
        var nativeLines = paragraph!.Lines.Span;
        _nativeParagraphLineOffsets = new float[nativeLines.Length];
        if (includeFontPadding && inlineParagraph is { LineHeightStyle: null })
            _unpaddedInlineLines = new (float, float)[nativeLines.Length];
        var styles = projection.Runs;
        var firstStyle = 0;
        for (var line = 0; line < nativeLines.Length; line++)
        {
            var row = nativeLines[line];
            var height = _lineHeight;
            // Rows and display styles are ordered by source position. A style can span several rows.
            var rowEnd = row.Start + row.Length;
            while (firstStyle < styles.Length && styles[firstStyle].Start + styles[firstStyle].Length <= row.Start)
                firstStyle++;
            for (var style = firstStyle; style < styles.Length && styles[style].Start < rowEnd; style++)
                height = MathF.Max(height, heights[style]);
            if (row.HasCollapsedText)
                height = line != nativeLines.Length - 1 ? height : row.Height * scale;
            // Native font metrics locate the shared baseline; Fluent typography owns the logical line box.
            var firstObject = FindNativeObject(paragraph.Objects.Span, row.Start);
            if (_styledSource is UiDisplayStyledTextSource ||
                firstObject < paragraph.Objects.Length && paragraph.Objects.Span[firstObject].Start < row.Start + row.Length)
                height = MathF.Max(height, row.Height * scale);
            _nativeParagraphLineOffsets[line] = Height - row.Top * scale + (height - row.Height * scale) / 2;
            if (firstObject < paragraph.Objects.Length && paragraph.Objects.Span[firstObject].Start < row.Start + row.Length)
            {
                // Keep the UI's centered atomic alignment even when a tiny object has a baseline outside its bounds.
                var anchor = paragraph.Objects.Span[firstObject].Bounds;
                _nativeParagraphLineOffsets[line] = Height + height / 2 - (anchor.Y + anchor.Height / 2) * scale;
            }
            if (_unpaddedInlineLines is not null)
            {
                var above = _nativeParagraphLineOffsets[line] + (row.Top + row.Baseline) * scale - Height;
                _unpaddedInlineLines[line] = (above, height - above);
            }
            var formattedWidth = (wrap && DisplayProjection is null ? row.WidthWithoutTrailingWhitespace : row.Advance) * scale;
            var start = AtomicBoundary(SourceBoundary(map, row.Start, afterHidden: false), forward: true);
            var displayEnd = row.Start + row.Length;
            var softWrap = line + 1 < nativeLines.Length && nativeLines[line + 1].Start == displayEnd;
            var end = line + 1 == nativeLines.Length ? text.Length : SourceBoundary(map, displayEnd, afterHidden: !softWrap);
            end = AtomicBoundary(end, forward: true);
            _lines.Add(DisplayProjection is null
                ? new(start, end, text.Substring(start, end - start), formattedWidth, Height, height)
                : new(Math.Min(start, end), end, projection.Text.Substring(row.Start, row.Length), formattedWidth, Height, height, row.Start));
            Width = MathF.Max(Width, formattedWidth + InlineIndent(line));
            Height += height;
        }
        var runs = paragraph.Runs.Span;
        var runLines = new int[runs.Length];
        var starts = new int[nativeLines.Length + 1];
        _nativeParagraphMeshes = new PlatformTextMeshResult?[runs.Length];
        for (var run = 0; run < runs.Length; run++)
        {
            if (runs[run].GlyphCount == 0)
            {
                runLines[run] = -1;
                continue;
            }
            var position = runs[run].FirstSourcePosition;
            var low = 0;
            var high = nativeLines.Length;
            while (low + 1 < high)
            {
                var middle = low + (high - low) / 2;
                if (position >= nativeLines[middle].Start)
                    low = middle;
                else
                    high = middle;
            }
            runLines[run] = low;
            starts[low + 1]++;
        }
        for (var line = 1; line < starts.Length; line++)
            starts[line] += starts[line - 1];
        var paintRuns = new int[starts[^1]];
        var next = (int[])starts.Clone();
        // Keep the backend's paint order inside each line, including bidi runs.
        for (var run = 0; run < runLines.Length; run++)
            if (runLines[run] >= 0)
                paintRuns[next[runLines[run]]++] = run;
        _nativeParagraphRunStarts = starts;
        _nativeParagraphPaintRuns = paintRuns;
        if (includeFontPadding)
            _paragraphFontBounds = MeasureParagraphFontBounds(ui, firstFont);
        PlaceInlineLineHeights(nativeLines.Length);
        if (editorParagraph is { } format)
            PlaceEditorParagraph(format, projection.Text, width, scale, ui.ResolveEditorParagraphHeight(1));
        if (!HasInlineLineHeight && wholeRequest is not null && nativeLines.Length != 0)
        {
            var offset = _nativeParagraphLineOffsets[0];
            var sharesLinePlacement = true;
            for (var line = 1; line < _nativeParagraphLineOffsets.Length; line++)
                sharesLinePlacement &= _nativeParagraphLineOffsets[line] == offset;
            if (sharesLinePlacement)
            {
                WholeParagraphMask = new(wholeRequest);
                WholeParagraphOffsetY = offset;
            }
        }
        return true;
    }

    private PlatformFontVerticalBounds?[] MeasureParagraphFontBounds(UiImmediateContext ui, PlatformTextParagraphStyle firstFont)
    {
        var layout = _nativeParagraph!;
        var result = new PlatformFontVerticalBounds?[layout.Lines.Length];
        var metrics = new Dictionary<(string FontPath, float FontSize), PlatformFontVerticalBounds?>();
        var runs = layout.Runs.Span;
        for (var line = 0; line < result.Length; line++)
        {
            var paint = NativeParagraphPaintRuns(line);
            if (paint.IsEmpty)
                result[line] = Bounds(firstFont.FontPath, firstFont.FontSize);
            foreach (var index in paint)
            {
                var run = runs[index];
                if (Bounds(run.FontPath, run.FontSize) is not { } ink)
                    continue;
                result[line] = result[line] is { } current
                    ? new(MathF.Max(current.Above, ink.Above), MathF.Max(current.Below, ink.Below))
                    : ink;
            }
        }
        return result;

        PlatformFontVerticalBounds? Bounds(string path, float size)
        {
            if (!metrics.TryGetValue((path, size), out var bounds))
            {
                bounds = ui.ParagraphFontBounds(path, size);
                metrics.Add((path, size), bounds);
            }
            return bounds;
        }
    }

    private (float Above, float Below) ApplyParagraphFontPadding(int index, int count, float above, float below)
    {
        if (_paragraphFontBounds?[index] is not { } ink)
            return (above, below);
        var native = _nativeParagraph!.Lines.Span[index];
        var scale = _nativeParagraphScale;
        if (index == 0)
            above = MathF.Max(MathF.Ceiling(ink.Above), native.Baseline) * scale;
        if (index == count - 1)
            below = MathF.Max(MathF.Ceiling(ink.Below), native.Height - native.Baseline) * scale;
        return (above, below);
    }

    internal float InlineIndent(int line)
    {
        if (_inlineParagraphRows.Count > 0)
            return _inlineParagraphRows[line].Indent;
        if (_inlineIndent.IsEmpty)
            return 0;
        if (line == 0)
            return _inlineIndent.First;
        var previous = _nativeParagraph!.Lines.Span[line - 1];
        return previous.NewlineLength > 0 && _styledSource!.Projection.Text[previous.Start + previous.Length] != '\u2028'
            ? _inlineIndent.First : _inlineIndent.Rest;
    }

    private bool InlineLineRightToLeft(int line)
        => _inlineParagraphRows.Count > 0 ? _inlineParagraphRows[line].RightToLeft
            : _nativeParagraph?.Lines.Span[line].ResolvedRightToLeft ?? _inlineIndentRightToLeft;

    private static int SourceBoundary(int[] map, int display, bool afterHidden)
    {
        var low = 0;
        var high = map.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (map[middle] < display || afterHidden && map[middle] == display)
                low = middle + 1;
            else
                high = middle;
        }
        return afterHidden ? low - 1 : low;
    }

    internal UiRect NativeObjectBounds(int source)
        => NativeDisplayObjectBounds(_styledSource!.Projection.SourceToDisplay[source], FindLine(source));

    internal UiRect NativeDisplayObjectBounds(int display, int line)
    {
        var objects = _nativeParagraph!.Objects.Span;
        var low = FindNativeObject(objects, display);
        if (low == objects.Length || objects[low].Start != display)
            throw new InvalidOperationException("The native paragraph omitted an owned inline child.");
        var bounds = objects[low].Bounds;
        return new(bounds.X * _nativeParagraphScale,
            bounds.Y * _nativeParagraphScale + _nativeParagraphLineOffsets[line],
            bounds.Width * _nativeParagraphScale, bounds.Height * _nativeParagraphScale);
    }

    private static int FindNativeObject(ReadOnlySpan<PlatformTextParagraphObjectPlacement> objects, int source)
    {
        var low = 0;
        var high = objects.Length;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (objects[middle].Start < source)
                low = middle + 1;
            else
                high = middle;
        }
        return low;
    }
}

public sealed partial class UiImmediateContext
{
    private UiCodeLineLayoutCache? _codeLineLayouts;

    internal bool TryCreateNativeStyledParagraph(UiStyledTextProjection projection, float width, bool wrap, bool rightToLeft,
        bool plainInline, out PlatformTextParagraphLayout? paragraph, out float[] heights, out float scale,
        out PlatformTextParagraphRequest? wholeRequest, out PlatformTextParagraphStyle firstFont, UiCodeDocument? code = null, bool justify = false,
        UiResolvedParagraphIndent indent = default, UiParagraphBreakStrategy breakStrategy = UiParagraphBreakStrategy.Simple,
        Func<string, UiDiscretionaryBreak[]>? hyphenate = null, Func<string, int[]>? findBreaks = null,
        Func<string, string>? resolveBidiIsolates = null, UiParagraphDirectionResolver? resolveDirection = null,
        bool ignoreAuthoredSoftHyphens = false, bool suppressNativeHyphens = false, bool useAddressWordBreaks = false)
    {
        paragraph = null;
        wholeRequest = null;
        firstFont = default;
        heights = [];
        scale = 1f / _contentScale;
        if (_platformTextBackend is not IPlatformTextParagraphBackend backend
            || !ShouldUseDirectTextForText(projection.Text, _textSettings))
            return false;
        var physicalWidth = wrap ? width * _contentScale : float.PositiveInfinity;
        var vector = IsVectorTextLayer();
        if (code is not null)
        {
            var key = LayoutMeasurementKey;
            var resolved = ResolveCodeParagraphStyles(code, key);
            heights = resolved.Heights;
            long started = 0;
            BeginValidationParagraphTiming(ref started);
            paragraph = code.ParagraphLayouts.Prepare(backend, projection.Text, resolved.Styles, physicalWidth,
                vector, key, CodeLineLayoutCache());
            EndValidationParagraphTiming(started, raster: false);
            return true;
        }
        var styles = projection.Runs;
        var native = new PlatformTextParagraphStyle[Math.Max(1, styles.Length)];
        List<PlatformTextParagraphObject>? objects = null;
        Dictionary<PlatformTextParagraphStyle, PlatformTextParagraphLine>? metrics = null;
        heights = new float[native.Length];
        for (var index = 0; index < native.Length; index++)
        {
            var style = styles.Length == 0 ? default : styles[index];
            // A single coverage mask cannot preserve different foreground colors or span decorations.
            if (style.Style.Defaults is not null || style.Style.CodeToken != UiCodeToken.None ||
                (style.Style.Flags & ~(UiStyledTextFlags.Bold | UiStyledTextFlags.Semibold)) != 0)
                plainInline = false;
            var defaults = style.Style.Defaults?.Resolve(TextDefaults);
            if (style.Style.EditorDisplay && EditorHasShaping && defaults is { } editorDefault)
            {
                var span = style.Style.Defaults!.Value;
                defaults = editorDefault with
                {
                    FontFeatureSettings = span.FontFeatureSettings ?? _editorShaping.FontFeatureSettings,
                    LocaleList = span.LocaleList ?? _editorShaping.LocaleList,
                    TextGeometricTransform = span.TextGeometricTransform ?? _editorTextGeometry,
                };
            }
            using var typography = BeginStyledTypography(style.Style);
            native[index] = new(style.Start, style.Length, _directTextPrimaryFontPath!, _directTextSecondaryFontPath,
                ResolveDirectTextFontSize(_textSettings))
            {
                PaintGroup = style.Style.Defaults is null ? UiStyledTextPalette.ForegroundGroup(style.Style) : 0,
                LetterSpacing = style.Style.Defaults is null ? 0 : _controlLetterSpacing,
                FontFeatureSettings = defaults?.FontFeatureSettings,
                LocaleList = defaults?.LocaleList,
                GeometricTransform = defaults?.TextGeometricTransform,
            };
            heights[index] = typography.LineHeight;
            var image = IsStyledImage(projection.Text.AsSpan(style.Start, style.Length), style.Style);
            var task = IsStyledTask(projection.Text.AsSpan(style.Start, style.Length), style.Style);
            if (style.Style.ObjectIndex > 0 || image || task)
            {
                objects ??= new(projection.Objects.Count + projection.Images.Count);
                metrics ??= new();
                var font = native[index] with
                {
                    Start = 0,
                    Length = 1
                };
                if (!metrics.TryGetValue(font, out var measurement))
                {
                    measurement = backend.CreateParagraph(new(" ", [font]), IsVectorTextLayer()).Lines.Span[0];
                    metrics.Add(font, measurement);
                }
                var side = 16 * _textSettings.Scale;
                var size = task ? new UiVector2(side, side)
                    : image ? StyledImageSize(projection.Images[style.Style.ImageIndex - 1], width)
                    : projection.Objects[style.Style.ObjectIndex - 1].Size;
                var objectHeight = size.Y * _contentScale;
                objects.Add(new(style.Start, size.X * _contentScale, objectHeight,
                    measurement.Baseline + (objectHeight - measurement.Height) / 2));
            }
        }
        // Word joiners prevent a native shaper from breaking at suppressed soft hyphens while preserving offsets.
        var shapingText = ignoreAuthoredSoftHyphens ? projection.Text.Replace('\u00ad', '\u2060') : projection.Text;
        shapingText = UnicodeParagraphDirection.NormalizeInformationSeparators(shapingText);
        firstFont = native[0];
        var request = new PlatformTextParagraphRequest(shapingText, native, objects is null ? [] : objects.ToArray(),
            physicalWidth, rightToLeft ? PlatformTextParagraphDirection.RightToLeft : PlatformTextParagraphDirection.LeftToRight)
        {
            Justify = justify,
            SuppressNativeHyphens = suppressNativeHyphens,
            UseHintedAdvances = UsesHintedParagraphAdvances
        };
        useAddressWordBreaks &= objects is null;
        var reflow = useAddressWordBreaks || resolveDirection is not null || !indent.IsEmpty || wrap &&
            (breakStrategy != UiParagraphBreakStrategy.Simple || hyphenate is not null || findBreaks is not null
                || request.HasMixedHorizontalScale && objects is null);
        paragraph = !reflow ? PlatformParagraphGeometry.Shape(backend, request, vector)
            : PlatformParagraphReflow.Create(backend, request, indent.Scale(_contentScale), vector, breakStrategy,
                hyphenate, findBreaks, resolveBidiIsolates, resolveDirection, useAddressWordBreaks: useAddressWordBreaks);
        if (!request.HasGeometricTransform && !request.UseHintedAdvances && !reflow && plainInline && !vector && scale == 1
            && objects is null && backend is IPlatformTextWholeParagraphRasterizer
            && paragraph.Width <= DirectTextAtlasPageSize - 2 && paragraph.Height <= DirectTextAtlasPageSize - 2)
            wholeRequest = request;
        if (paragraph.Carets.Length != projection.Text.Length + 1)
            throw new InvalidOperationException("A paragraph backend omitted original source caret positions.");
        if (paragraph.Objects.Length != (objects?.Count ?? 0))
            throw new InvalidOperationException("A paragraph backend omitted declared inline objects.");
        return true;
    }

    internal PlatformFontVerticalBounds? ParagraphFontBounds(string path, float size)
        => _platformTextBackend is IPlatformFontMetricsBackend backend && backend.TryGetFontMetrics(path, size, out var metrics)
            ? metrics.VerticalBounds : null;

    private UiCodeLineLayoutCache? CodeLineLayoutCache()
    {
        var cache = _codeLineLayouts ??= new();
        SelectValidationCodeLineLayoutCache(ref cache);
        return cache;
    }

    internal bool TryMeasureNativeCodeHeight(UiCodeDocument code, float width, float lineHeight,
        UiLayoutMeasurementKey key, out float height)
    {
        var text = code.Projection.Text;
        height = 0;
        if (_platformTextBackend is not IPlatformTextParagraphBackend backend || !ShouldUseDirectTextForText(text, _textSettings))
            return false;
        var resolved = ResolveCodeParagraphStyles(code, key);
        long started = 0;
        BeginValidationParagraphTiming(ref started);
        height = code.ParagraphLayouts.MeasureHeight(backend, text, resolved.Styles, width * _contentScale,
            IsVectorTextLayer(), key, CodeLineLayoutCache(), lineHeight, resolved.Heights);
        EndValidationParagraphTiming(started, raster: false);
        return true;
    }

    private (PlatformTextParagraphStyle[] Styles, float[] Heights) ResolveCodeParagraphStyles(UiCodeDocument code,
        UiLayoutMeasurementKey key)
    {
        if (code.ParagraphStyles is { } cached && cached.Key == key && cached.Revision == code.Revision && CanRetainControlTextLayout)
            return (cached.Styles, cached.Heights);
        var runs = code.Projection.Runs;
        var styles = new PlatformTextParagraphStyle[Math.Max(1, runs.Length)];
        var heights = new float[styles.Length];
        // A code style has one of a few token kinds. Resolve the typography of each kind once.
        var resolved = new (UiStyledTextStyle Style, PlatformTextParagraphStyle Paragraph, float Height)?[
            2 * Enum.GetValues<UiCodeToken>().Length];
        for (var index = 0; index < styles.Length; index++)
        {
            var run = runs.Length == 0 ? default : runs[index];
            ref var known = ref resolved[2 * (int)run.Style.CodeToken + (run.Style.CodeScript ? 1 : 0)];
            if (known is { } same && same.Style == run.Style)
            {
                styles[index] = same.Paragraph with { Start = run.Start, Length = run.Length };
                heights[index] = same.Height;
                continue;
            }
            using var typography = BeginStyledTypography(run.Style);
            styles[index] = new(run.Start, run.Length, _directTextPrimaryFontPath!, _directTextSecondaryFontPath,
                ResolveDirectTextFontSize(_textSettings)) { PaintGroup = UiStyledTextPalette.ForegroundGroup(run.Style) };
            heights[index] = typography.LineHeight;
            known = (run.Style, styles[index], heights[index]);
        }
        if (CanRetainControlTextLayout)
            code.ParagraphStyles = (key, code.Revision, styles, heights);
        return (styles, heights);
    }

    private bool TryPaintWholeInlineParagraph(UiVisualTextLines lines, UiVector2 origin, UiColor color, UiRect clip,
        ReadOnlySpan<float> lineOffsets)
    {
        if (lines.WholeParagraphMask is not { } mask || IsVectorTextLayer() || TextDefaults.Shadow is { IsVisible: true }
            || TextDefaults.DrawStyle is { IsStroke: true } || TextDefaults.Brush is not null
            || _platformTextBackend is not IPlatformTextWholeParagraphRasterizer rasterizer)
            return false;
        // A single mask applies opacity once. Translucent runs retain their individual blending.
        var foreground = StyledTextColor(default, color, new UiControlContext(this).FluentColorScheme == UiFluentColorScheme.Dark);
        if ((foreground.Rgba >> 24) != 255)
            return false;
        var horizontalOffset = lineOffsets.IsEmpty ? 0 : lineOffsets[0];
        foreach (var offset in lineOffsets)
            if (offset != horizontalOffset)
                return false;
        var x = origin.X + horizontalOffset;
        var y = origin.Y + lines.WholeParagraphOffsetY;
        // At a half-pixel tie, rounding a translated bitmap can depend on the parity of its ink origin.
        if (_textSettings.PixelSnap && (x - MathF.Floor(x) == .5f || y - MathF.Floor(y) == .5f))
            return false;
        if (!IsPresentationPass)
            return true;
        var key = new DirectTextCacheKey(string.Empty, null, string.Empty, 0, _directTextBackendGeneration)
        {
            WholeParagraph = mask
        };
        TrackLayerTextDependency(key);
        _capturingPaintGroup?.PendingTextKeys.Add(key);
        if (!_directTextCache.TryGetValue(key, out var entry))
        {
            var coverage = rasterizer.RasterizeWholeParagraphCoverage(mask.Request);
            if (UseR8ParagraphCoverage)
                entry = StoreParagraphRaster(key, coverage.Width, coverage.Height, coverage.Pixels,
                    coverage.Origin, default, null, UiTextureFormat.R8CoverageUnorm);
            else
                entry = StoreParagraphRaster(key, coverage.ToRgba(), default);
        }
        entry = UseParagraphRaster(key, entry);
        if (entry.TextureId is { } texture && entry.Width > 0 && entry.Height > 0)
        {
            var position = RasterTextOrigin(x + entry.OriginX, y - entry.Baseline, _textSettings.PixelSnap);
            _builder.AddTextImage(texture, position, new(position.X + entry.Width, position.Y + entry.Height),
                new(entry.U0, entry.V0), new(entry.U1, entry.V1), foreground, clip);
        }
        return true;
    }

    private DirectTextCacheEntry StoreParagraphRaster(in DirectTextCacheKey key, PlatformTextParagraphRaster pixels,
        UiVector2 referenceOrigin)
        => StoreParagraphRaster(key, pixels.Width, pixels.Height, pixels.RgbaPixels, pixels.Origin,
            referenceOrigin, pixels.PixelOwner, UiTextureFormat.Rgba8Unorm);

    private DirectTextCacheEntry StoreParagraphRaster(in DirectTextCacheKey key, int width, int height,
        ReadOnlyMemory<byte> pixels, UiVector2 origin, UiVector2 referenceOrigin, System.Buffers.IMemoryOwner<byte>? pixelOwner,
        UiTextureFormat format)
    {
        var transferred = false;
        try
        {
            ObserveValidationParagraphRaster(pixels.IsEmpty);
            var bytesPerPixel = format == UiTextureFormat.R8CoverageUnorm ? 1 : 4;
            if (width < 0 || height < 0 || pixels.Length != checked(width * height * bytesPerPixel)
                || !float.IsFinite(origin.X) || !float.IsFinite(origin.Y))
                throw new InvalidOperationException("Paragraph paint returned invalid raster bounds or storage.");
            var entry = new DirectTextCacheEntry(null, width, height, 0, -origin.Y, 0, _state.FrameCount,
                pixels, PixelOwner: pixelOwner, OriginX: origin.X, ParagraphOrigin: referenceOrigin, TextureFormat: format,
                KeepAliveUntilSeconds: _state.TimeSeconds + DirectTextDocumentMaxIdleSeconds);
            StoreDirectTextEntry(key, entry);
            transferred = true;
            return entry;
        }
        finally
        {
            if (!transferred)
                pixelOwner?.Dispose();
        }
    }

    private DirectTextCacheEntry UseParagraphRaster(in DirectTextCacheKey key, DirectTextCacheEntry entry, bool codeRun = false)
    {
        entry = TouchDirectTextEntry(entry);
        StoreDirectTextEntry(key, entry);
        _directTextPaintedKeys.Add(key);
        return EnsureDirectTextTexture(key, entry, codeRun);
    }

    private void PaintNativeStyledParagraphLine(UiVisualTextLines visual, int line, UiVector2 origin, UiColor color, UiRect clip,
        UiStyledTextPaint paint = default)
    {
        if (!IsPresentationPass)
            return;
        if (_platformTextBackend is not IPlatformTextParagraphBackend backend)
            throw new InvalidOperationException("The prepared paragraph's paint backend is no longer available.");
        var paragraph = visual.NativeParagraph!;
        var scale = visual.NativeParagraphScale;
        var runs = paragraph.Runs.Span;
        var source = visual.StyledSource!;
        var styles = source.Projection.Runs;
        var hasDecorations = source is not UiCodeDocument;
        var dark = new UiControlContext(this).FluentColorScheme == UiFluentColorScheme.Dark;
        if (hasDecorations && paint.PaintContent)
            PaintStyledRule(visual, visual[line], origin, clip, dark);
        if (hasDecorations && paint.PaintBackground)
            PaintNativeParagraphDecorations(visual, line, origin, color, clip, dark, background: true, paint);
        if (!paint.PaintContent)
            return;
        var linePosition = origin with { Y = origin.Y + visual.NativeParagraphLineOffset(line) };
        foreach (var index in visual.NativeParagraphPaintRuns(line))
        {
            var run = runs[index];
            if (run.GeometricTransform is { ScaleX: 0 })
                continue;
            var style = styles[run.StyleIndex].Style;
            var foreground = paint.ForegroundOverride ?? StyledTextColor(style, color, dark);
            var position = linePosition;
            var defaults = style.Defaults?.Resolve(TextDefaults);
            var editorSpan = style.Defaults?.Value ?? default;
            var brush = paint.ForegroundOverride is null && _theme.ForcedColors is null
                ? style.EditorDisplay ? editorSpan.ResolveBrush(_controlTextBrush) : defaults?.Brush
                : null;
            foreground = brush?.ResolveColor(foreground) ?? foreground;
            var gradient = ResolveTextBrush(brush, new(origin.X - visual[line].HorizontalOffset, origin.Y),
                new(visual.Width, visual.Height), clip);
            if (defaults?.BaselineShift is { } shift && shift != 0)
            {
                using var typography = BeginStyledTypography(style);
                position = position with { Y = position.Y - ControlBaselineShift(shift) };
            }
            var shadow = style.EditorDisplay ? editorSpan.Shadow ?? _controlTextShadow : defaults?.Shadow;
            var drawStyle = style.EditorDisplay ? editorSpan.DrawStyle ?? _controlTextDrawStyle : defaults?.DrawStyle;
            if (drawStyle is { IsStroke: true } stroke)
            {
                PaintParagraphTextStroke(run, position, foreground, clip, stroke, gradient, shadow);
                continue;
            }
            var paintRun = run.NativePaintRun ?? run;
            var key = new DirectTextCacheKey(run.FontPath, null, string.Empty, run.FontSize, _directTextBackendGeneration)
            {
                ParagraphRun = paintRun,
                RasterTone = _textToneBackend?.GetRasterTone(foreground) ?? 0
            };
            if (gradient is null && IsVectorTextLayer())
            {
                if (shadow is { IsVisible: true } vectorShadow)
                    PaintTextShadow(_builder, key, vectorShadow, position, clip, run.GeometricTransform, run.Origin);
                var mesh = visual.NativeParagraphMesh(index);
                if (mesh is null)
                {
                    mesh = backend.CreateParagraphRunMesh(run, .001f / WidgetRasterScale);
                    visual.RememberNativeParagraphMesh(index, mesh.Value);
                }
                RenderVectorText(_builder, mesh.Value, position, foreground, clip, run.GeometricTransform);
                continue;
            }
            // A native run with no ink has no texture or paint dependency. Retain that
            // fact with its layout so scrolling cannot evict it from the shared cache.
            if (visual.HasEmptyNativeParagraphRaster(index))
                continue;
            if (!_directTextCache.TryGetValue(key, out var entry))
            {
                long started = 0;
                BeginValidationParagraphTiming(ref started);
                var raster = RasterizeTextRun(backend, paintRun, key.RasterTone);
                EndValidationParagraphTiming(started, raster: true);
                entry = StoreParagraphRaster(key, raster, paintRun.Origin);
            }
            if (entry.Width == 0 || entry.Height == 0)
            {
                visual.RememberEmptyNativeParagraphRaster(index);
                continue;
            }
            if (shadow is { IsVisible: true } rasterShadow)
                PaintTextShadow(_builder, key, rasterShadow, position, clip, run.GeometricTransform, run.Origin);
            TrackLayerTextDependency(key);
            _capturingPaintGroup?.PendingTextKeys.Add(key);
            entry = UseParagraphRaster(key, entry, codeRun: source is UiCodeDocument);
            if (entry.TextureId is { } texture && entry.Width > 0 && entry.Height > 0)
            {
                if (run.GeometricTransform is { } geometry)
                {
                    var baseline = RasterTextOrigin(position.X + run.Origin.X * scale,
                        position.Y + run.Origin.Y * scale, _textSettings.PixelSnap);
                    var a = new UiVector2((entry.OriginX - entry.ParagraphOrigin.X) * scale,
                        (-entry.Baseline - entry.ParagraphOrigin.Y) * scale);
                    var b = new UiVector2(a.X + entry.Width * scale, a.Y + entry.Height * scale);
                    _builder.AddGeometricTextImage(texture, baseline, a, b,
                        new(entry.U0, entry.V0), new(entry.U1, entry.V1), foreground, clip, geometry, gradient);
                    continue;
                }
                var placement = new UiVector2(run.Origin.X - entry.ParagraphOrigin.X, run.Origin.Y - entry.ParagraphOrigin.Y);
                var rasterOrigin = RasterTextOrigin(position.X + (entry.OriginX + placement.X) * scale,
                    position.Y + (placement.Y - entry.Baseline) * scale, _textSettings.PixelSnap);
                var left = rasterOrigin.X;
                var top = rasterOrigin.Y;
                _builder.AddTextImage(texture, new(left, top), new(left + entry.Width * scale, top + entry.Height * scale),
                    new(entry.U0, entry.V0), new(entry.U1, entry.V1), foreground, clip, gradient);
            }
        }
        if (!hasDecorations)
            return;
        PaintNativeParagraphDecorations(visual, line, origin, color, clip, dark, background: false, paint);
        var row = paragraph.Lines.Span[line];
        foreach (var style in source.Projection.RunsFrom(row.Start))
        {
            if (style.Start >= row.Start + row.Length)
                break;
            if (style.Start < row.Start)
                continue;
            var text = source.Projection.Text.AsSpan(style.Start, style.Length);
            var task = IsStyledTask(text, style.Style);
            if (!task && !IsStyledImage(text, style.Style))
                continue;
            using var typography = BeginStyledTypography(style.Style);
            var bounds = visual.NativeDisplayObjectBounds(style.Start, line);
            bounds = bounds with
            {
                X = origin.X + bounds.X,
                Y = origin.Y + bounds.Y
            };
            if (task)
                PaintStyledTask(bounds, style.Style, clip);
            else
                PaintStyledImage(source.Projection.Images[style.Style.ImageIndex - 1], bounds, clip, dark);
        }
    }

    partial void ObserveValidationParagraphRaster(bool empty);
    partial void BeginValidationParagraphTiming(ref long timestamp);
    partial void SelectValidationCodeLineLayoutCache(ref UiCodeLineLayoutCache? cache);
    partial void EndValidationParagraphTiming(long timestamp, bool raster);
}
