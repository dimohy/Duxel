namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private void PaintNativeParagraphDecorations(UiVisualTextLines visual, int line, UiVector2 origin,
        UiColor foreground, UiRect clip, bool dark, bool background, UiStyledTextPaint paint = default)
    {
        var row = visual.NativeParagraph!.Lines.Span[line];
        var scale = visual.NativeParagraphScale;
        var lineBox = visual[line];
        foreach (var run in visual.StyledSource!.Projection.RunsFrom(row.Start))
        {
            if (run.Start >= row.Start + row.Length)
                break;
            var left = Math.Max(row.Start, run.Start);
            var right = Math.Min(row.Start + row.Length, run.Start + run.Length);
            var defaults = run.Style.Defaults?.Resolve(TextDefaults);
            var decoration = defaults?.Decoration ?? UiTextDecoration.None;
            var flags = run.Style.Flags;
            var code = (flags & UiStyledTextFlags.Code) != 0;
            var hasBackground = defaults is { HasBackground: true };
            if (left >= right || (background ? !code && !hasBackground
                : decoration == UiTextDecoration.None && (flags & (UiStyledTextFlags.Strike | UiStyledTextFlags.Link)) == 0))
                continue;
            var lineTop = origin.Y + lineBox.Y;
            // Native selection geometry preserves disjoint visual intervals in bidirectional text.
            var fragments = row.Geometry.SelectionFragments(left - row.Start, right - row.Start);
            if (background && defaults is { HasBackground: true, Background: { } fill })
            {
                foreach (var fragment in fragments)
                    _builder.AddRectFilled(new(origin.X + fragment.Left * scale, lineTop, fragment.Width * scale, lineBox.Height),
                        fill, _whiteTexture, clip);
                continue;
            }
            using var typography = BeginStyledTypography(run.Style);
            var y = lineTop + (lineBox.Height - typography.LineHeight) / 2;
            var baseline = origin.Y + visual.NativeParagraphLineOffset(line) + (row.Top + row.Baseline) * scale
                - ControlBaselineShift(defaults?.BaselineShift ?? 0);
            var color = paint.ForegroundOverride ?? StyledTextColor(run.Style, foreground, dark);
            foreach (var fragment in fragments)
            {
                var x = origin.X + fragment.Left * scale;
                var width = fragment.Width * scale;
                if (!background && decoration != UiTextDecoration.None && width > 0)
                    PaintControlTextDecoration(decoration, x, baseline, width, color, clip);
                if (background && code)
                    _builder.AddRectFilled(new(x, y, width, typography.LineHeight),
                        StyledPalette(foreground, dark).CodeBackground, _whiteTexture, clip);
                if (!background && (run.Style.Flags & (UiStyledTextFlags.Strike | UiStyledTextFlags.Link)) != 0)
                {
                    var offset = (run.Style.Flags & UiStyledTextFlags.Strike) != 0 ? .55f : .9f;
                    _builder.AddRectFilled(new(x, y + typography.LineHeight * offset, width, 1), color, _whiteTexture, clip);
                }
            }
        }
    }
}
