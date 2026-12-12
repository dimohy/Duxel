namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private List<Action>? _textLayoutNotifications;

    private void ObserveInputTextLayout(UiInputLayout layout, in UiInputEditResult edit)
    {
        if (!IsPresentationPass || layout.Options.LayoutObserver is not { } observer)
            return;

        var viewport = new UiVector2(layout.Content.Width, layout.Content.Height);
        var collapsedHeight = EditorCollapsedTextHeight;
        var geometry = edit.CompositionLayout?.Layout ?? edit.LineLayout;
        var styled = geometry?.StyledLines;
        var size = new UiVector2(edit.TextAdvance, collapsedHeight ?? styled?.Height ?? layout.LineHeight);
        var hasComposition = edit.CompositionText is { Length: > 0 };
        var length = edit.CompositionLayout?.Text.Length ?? edit.Text.Length + (edit.CompositionText?.Length ?? 0);
        var baseline = collapsedHeight ?? ControlTypographyBaseline;
        var key = new UiTextInputLayoutKey(LayoutMeasurementKey, size, viewport, baseline, length, edit.LineShapeRevision,
            hasComposition, 1);
        if (!observer.NeedsLayout(key))
            return;

        var line = styled is { Count: > 0 } ? styled[0] : default;
        var formattedOrigin = line.FormattedOrigin.GetValueOrDefault();
        var width = line.FormattedOrigin.HasValue ? line.Width : size.X;
        var row = new UiTextInputLineLayout(0, length, new((geometry?.HorizontalOffset ?? 0) + formattedOrigin, 0, width, size.Y),
            styled?.EditorLineBaseline(0, baseline) ?? baseline)
        {
            Geometry = geometry?.Geometry,
            GeometryScale = geometry?.Scale ?? 1,
            FormattedOrigin = formattedOrigin,
            ParagraphRightToLeft = styled?.EditorLineRightToLeft(0),
        };
        QueueTextInputLayout(observer, key, [row]);
    }

    private void ObserveMultilineTextLayout(UiMultilineInputLayout layout, in UiMultilineEditResult edit)
    {
        if (!IsPresentationPass || layout.Options.LayoutObserver is not { } observer ||
            (edit.CompositionLines ?? edit.VisualLines) is not { Count: > 0 } visual)
            return;

        var content = edit.VisualContent ?? layout.ContentBounds;
        var viewport = new UiVector2(content.Width, content.Height);
        var collapsedHeight = EditorCollapsedTextHeight;
        var height = collapsedHeight is { } collapsed ? visual[visual.Count - 1].Y + collapsed : visual.Height;
        var size = new UiVector2(visual.Width, height);
        var length = (visual.DisplayProjection?.Text ?? visual.Text).Length;
        var baseline = collapsedHeight ?? ControlTypographyBaseline;
        var key = new UiTextInputLayoutKey(LayoutMeasurementKey, size, viewport, baseline, length, visual.LayoutRevision,
            edit.CompositionLines is not null, visual.Count);
        if (!observer.NeedsLayout(key))
            return;

        var rows = new UiTextInputLineLayout[visual.Count];
        for (var i = 0; i < rows.Length; i++)
        {
            var line = visual[i];
            var start = line.DisplayStart >= 0 ? line.DisplayStart : line.Start;
            var (geometry, scale) = visual.EditorLineGeometry(i);
            var lineHeight = i == rows.Length - 1 ? collapsedHeight ?? line.Height : line.Height;
            var formattedOrigin = line.FormattedOrigin.GetValueOrDefault();
            rows[i] = new(start, start + line.Text.Length, new(line.HorizontalOffset + formattedOrigin, line.Y, line.Width, lineHeight),
                visual.EditorLineBaseline(i, baseline))
            {
                Geometry = geometry,
                GeometryScale = scale,
                FormattedOrigin = formattedOrigin,
                HasDiscretionaryHyphen = visual.EditorLineHasDiscretionaryHyphen(i),
                ParagraphRightToLeft = visual.EditorLineRightToLeft(i),
            };
        }
        QueueTextInputLayout(observer, key, rows);
    }

    private void QueueTextInputLayout(UiTextInputLayoutObserver observer, UiTextInputLayoutKey key, UiTextInputLineLayout[] rows)
    {
        var result = new UiTextInputLayoutResult(key.Text, key.Viewport, _contentScale, key.Length, rows);
        QueueTextLayoutNotification(() => observer.Publish(key, result));
    }

    private void QueueTextLayoutNotification(Action notification) => (_textLayoutNotifications ??= []).Add(notification);

    internal void FinishTextLayouts()
    {
        var pending = _textLayoutNotifications;
        _textLayoutNotifications = null;
        if (pending is not null)
            foreach (var notify in pending)
                notify();
    }

    internal void DiscardTextLayouts() => _textLayoutNotifications = null;
}
