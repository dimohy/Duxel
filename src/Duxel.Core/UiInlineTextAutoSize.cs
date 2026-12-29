namespace Duxel.Core;

internal readonly record struct UiInlineTextAutoSize
{
    internal UiInlineTextAutoSize(float min, float max, float step)
    {
        if (!float.IsFinite(min) || !float.IsFinite(max) || !float.IsFinite(step) || min <= 0 || max < min || step < .0001f)
            throw new ArgumentOutOfRangeException(nameof(step), "Text sizing requires 0 < min <= max and a positive step of at least 0.0001.");
        var steps = Math.Floor(((double)max - min) / step);
        if (steps >= int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(step), "The font size range has too many steps.");
        Min = min;
        Step = step;
        var last = (int)steps;
        // The float returned to layout can round back to max (e.g. 12 + 90 × 0.2).
        Steps = (float)(min + ((double)last + 1) * step) <= max ? last + 1 : last;
    }

    internal float Min { get; }
    private float Step { get; }
    internal int Steps { get; }

    internal float Candidate(int index) => (float)(Min + (double)index * Step);
}

internal readonly record struct UiInlineAutoSizeKey(UiLayoutMeasurementKey Layout, long StyleRevision,
    float Width, float Height, bool Wrap);

internal sealed partial class UiVisualTextLines
{
    internal (UiInlineAutoSizeKey Key, float FontSize, int Frame)? InlineAutoSize { get; set; }
}

public sealed partial class UiImmediateContext
{
    private UiTextDefaultsScope BeginInlineAutoSize(UiInlineTextSource source, UiVisualTextLines lines, bool wrap)
        => source.Paragraph is { UsesAutoSize: true } options
            ? ApplyInlineAutoSize(source, lines, wrap, options)
            : default;

    // Keep the measuring callback and its captured state off the fixed-size text path.
    private UiTextDefaultsScope ApplyInlineAutoSize(UiInlineTextSource source, UiVisualTextLines lines, bool wrap,
        UiInlineParagraphOptions options)
    {
        // The boundary conditions and retained measurement key belong to the unscaled parent scope.
        var width = InlineTextLayoutWidth;
        var height = new UiControlContext(this).LayoutConstraints.MaxHeight;
        var key = new UiInlineAutoSizeKey(LayoutMeasurementKey, source.StyleLayoutRevision, width, height, wrap);
        var maxLines = !wrap && options.Ellipsis ? 1 : options.MaxLines;
        var baseMotion = source.BaseStyle.Defaults?.Resolve(TextDefaults).TextMotion ?? TextDefaults.TextMotion;
        var supportsLargeFonts = IsVectorTextLayer(baseMotion) && source.ParagraphRanges.All(range =>
            IsVectorTextLayer(range.Style.Style.TextMotion ?? baseMotion ?? UiTextMotion.Static));
        var frame = GetFrameCount();
        var fontSize = lines.InlineAutoSize is { } saved && saved.Key == key && (CanRetainControlTextLayout || saved.Frame == frame)
            ? saved.FontSize : ChooseSize();
        lines.InlineAutoSize = (key, fontSize, frame);
        return BeginTextDefaults(Defaults(fontSize));

        UiTextDefaults Defaults(float size)
        {
            var height = source.AutoSizeLineHeight ?? TextDefaults.LineHeight ?? UiTextDefaults.DefaultLineHeight(size);
            return new(FontSize: size, LineHeight: MathF.Max(size, height));
        }

        float ChooseSize()
        {
            if (options.AutoSizePolicy is { } policy)
            {
                var customProbe = new UiVisualTextLines();
                var chosen = policy(new(source.Source, width, height, maxLines, size => Measure(customProbe, size)));
                if (!SupportsSize(chosen))
                    throw new ArgumentOutOfRangeException(nameof(policy), "The policy must return a positive font size supported by the current text renderer.");
                return chosen;
            }
            var sizing = options.AutoSize.GetValueOrDefault();
            if (sizing.Steps == 0)
                return sizing.Min;
            var probe = new UiVisualTextLines();
            if (Measure(probe, sizing.Candidate(sizing.Steps)).Fits)
                return sizing.Candidate(sizing.Steps);
            // With the same fonts and spans, increasing the base size cannot improve fit.
            var low = 0;
            var high = sizing.Steps - 1;
            while (low < high)
            {
                var middle = low + (high - low + 1) / 2;
                if (Measure(probe, sizing.Candidate(middle)).Fits)
                    low = middle;
                else
                    high = middle - 1;
            }
            return sizing.Candidate(low);
        }

        bool SupportsSize(float size)
        {
            var physicalSize = size * _textSettings.Scale * _contentScale;
            return float.IsFinite(physicalSize) && physicalSize > 0 && (supportsLargeFonts || physicalSize <= 512);
        }

        UiTextSizeMeasurement Measure(UiVisualTextLines probe, float size)
        {
            if (!float.IsFinite(size) || size <= 0)
                throw new ArgumentOutOfRangeException(nameof(size), "A candidate font size must be positive and finite.");
            if (!SupportsSize(size))
                return new(float.PositiveInfinity, float.PositiveInfinity, 0, Fits: false);
            using var defaults = BeginTextDefaults(Defaults(size));
            using var typography = BeginStyledTypography(source.BaseStyle);
            probe.Prepare(this, source.Source, width, float.PositiveInfinity, typography.LineHeight, 0, wrap,
                styled: source, measureInlineFit: true);
            var requiredHeight = probe.Height + Math.Max(0, options.MinLines - probe.Count) * typography.LineHeight;
            return new(probe.Width, requiredHeight, probe.Count,
                probe.Count <= maxLines && probe.Width <= width + .01f && requiredHeight <= height + .01f);
        }
    }
}
