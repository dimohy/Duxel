using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static void OwnInputDecorations(UiWidget editor, (string Key, UiWidget? Widget)[] decorations)
    {
        foreach (var (key, child) in decorations)
            if (child is not null)
                editor.ValidateOwnedChild(key, child);
        foreach (var (key, child) in decorations)
            if (child is not null)
                editor.OwnChild(key, child);
    }

    private static UiVector2 MeasureInputDecoration(UiImmediateContext ui, UiWidget widget, float width = float.PositiveInfinity)
        => ui.MeasureClippedLayoutDecoration(widget, new(0, width, 0, float.PositiveInfinity));

    private static void PaintInputDecoration(UiControlContext context, UiWidget widget, UiRect bounds, UiColor ink,
        bool rightAlign, UiPaintGroup? paint = null, float opacity = 1, bool fitWidth = false, UiVector2? measured = null)
    {
        var ui = context.Immediate;
        if (!ui.IsPresentationPass || bounds.Width <= 0 || bounds.Height <= 0)
            return;
        using var defaults = ui.BeginTextDefaults(new(Color: ink));
        var size = measured ?? MeasureInputDecoration(ui, widget, fitWidth ? bounds.Width : float.PositiveInfinity);
        if (size.X <= 0 || size.Y <= 0 || size.X > bounds.Width + .001f || size.Y > bounds.Height + .001f)
            return;

        var x = rightAlign ? bounds.X + bounds.Width - size.X : bounds.X;
        var rect = new UiRect(x, bounds.Y + (bounds.Height - size.Y) / 2, size.X, size.Y);
        ui.PushStyleColor(UiStyleColor.Text, ink);
        try
        {
            if (paint is not null)
                ui.RenderCompositedLayoutDecoration(widget, rect, paint, opacity, rect);
            else
                ui.RenderLayoutDecoration(widget, rect, clipOverflow: true);
        }
        finally { ui.PopStyleColor(); }
    }

    private sealed class FieldInlineContent(UiWidget widget) : IDisposable
    {
        private UiPaintGroup? _paint;
        internal UiWidget Widget { get; } = widget;

        internal UiVector2 Measure(UiControlContext context, float width = float.PositiveInfinity)
        {
            using var typography = context.BeginTextDefaults(ToTextDefaults(context.Theme, Material3TextStyle.BodyLarge));
            return MeasureInputDecoration(context.Immediate, Widget, width);
        }

        internal void Paint(UiControlContext context, UiRect bounds, UiColor ink, bool alignRight, float opacity, bool fitWidth)
        {
            if (!context.Immediate.IsPresentationPass || opacity <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
                return;
            using var typography = context.BeginTextDefaults(ToTextDefaults(context.Theme, Material3TextStyle.BodyLarge));
            PaintInputDecoration(context, Widget, bounds, ink, alignRight, opacity < 1 ? _paint ??= new() : null, opacity, fitWidth);
        }

        public void Dispose() => _paint?.Dispose();
    }

    private static UiVector2 MeasureFieldLabel(UiControlContext context, UiWidget widget, float width, float progress)
    {
        if (width <= 0)
            return default;
        using var defaults = context.BeginTextDefaults(FieldLabelDefaults(context.Theme, progress));
        return MeasureInputDecoration(context.Immediate, widget, width);
    }

    private static UiTextDefaults FieldLabelDefaults(in UiTheme theme, float progress)
    {
        var small = ToTextDefaults(theme, Material3TextStyle.BodySmall);
        if (progress >= 1)
            return small;
        var large = ToTextDefaults(theme, Material3TextStyle.BodyLarge);
        return progress <= 0 ? large : large with
        {
            FontSize = Mix(large.FontSize!.Value, small.FontSize!.Value, progress),
            LineHeight = Mix(large.LineHeight!.Value, small.LineHeight!.Value, progress),
            LetterSpacing = Mix(large.LetterSpacing!.Value, small.LetterSpacing!.Value, progress),
        };
    }
}
