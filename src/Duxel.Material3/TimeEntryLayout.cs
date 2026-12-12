using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static ClockChoiceGroup TimeEntryPeriod(Material3TimePickerState state, Material3TimePeriodColors? colors,
        Material3TimePickerShapes? shapes, bool vibrant, string morning, string afternoon)
        => new(morning + " / " + afternoon, new UiBinding<string?>(() => state.IsPm ? "1" : "0", next =>
        {
            if (state.IsHourInputValid && state.IsPm != (next == "1"))
                state.Hour = (state.Hour + 12) % 24;
        }), [new("0", morning), new("1", afternoon)],
            new(vibrant ? Material3TimePickerStyle.Vibrant : Material3TimePickerStyle.Standard,
                Colors: colors?.AsPickerColors(), Shapes: shapes)) { Vertical = true };

    private sealed class TimeEntryLayout(UiWidget numbers, ClockChoiceGroup period, UiWidget? toggle,
        Material3TimePickerState state, bool vibrant, float fieldHeight)
        : UiArrangedChildrenWidget(toggle is null ? [numbers, period] : [numbers, period, toggle])
    {
        private bool _showPeriod;
        protected override bool CanRetainPreparedArrangement => false;
        protected override bool ShouldRenderChild(int index) => index != 1 || _showPeriod;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            _showPeriod = !state.Is24Hour;
            var hasSide = _showPeriod || toggle is not null;
            var maximum = context.LayoutConstraints;
            var sideWidth = hasSide ? MathF.Min(toggle is not null || vibrant ? 56 : 52, maximum.MaxWidth * .3f) : 0;
            var gap = hasSide ? MathF.Min(toggle is not null || !vibrant ? 4 : 8, MathF.Max(0, maximum.MaxWidth - sideWidth)) : 0;
            var area = new UiBoxConstraints(0, maximum.MaxWidth - sideWidth - gap, 0, maximum.MaxHeight);
            var numberSize = context.MeasureConstrained(numbers, area);
            var sideHeight = toggle is not null ? 140 : fieldHeight;
            var height = hasSide ? MathF.Max(numberSize.Y, sideHeight) : numberSize.Y;
            var result = context.ConstrainToLayout(new(numberSize.X + gap + sideWidth, height));
            var numberX = context.RightToLeft ? sideWidth + gap : 0;
            var sideX = context.RightToLeft ? 0 : numberSize.X + gap;
            bounds[0] = new(numberX, 0, numberSize.X, numberSize.Y);
            period.Gap = toggle is not null ? 16 : vibrant ? 8 : 4;
            var periodHeight = _showPeriod ? MathF.Min(toggle is not null ? 96 : fieldHeight, result.Y) : 0;
            bounds[1] = new(sideX, 0, sideWidth, periodHeight);
            if (toggle is not null)
            {
                var top = MathF.Min(_showPeriod ? 100 : 84, result.Y);
                var toggleSize = context.MeasureConstrained(toggle, new(0, sideWidth, 0, MathF.Min(48, result.Y - top)));
                bounds[2] = new(sideX + (sideWidth - toggleSize.X) / 2, top, toggleSize.X, toggleSize.Y);
            }
            return result;
        }
    }

    private sealed class TimeEntryNumbers(UiWidget hours, UiWidget minutes, float width, float fieldHeight, bool vibrant,
        Material3TimePickerState? state = null)
        : UiArrangedChildrenWidget([hours, minutes])
    {
        protected override bool CanRetainPreparedArrangement => false;

        protected override UiVector2 ArrangeChildren(UiControlContext context, Span<UiRect> bounds)
        {
            var maximum = context.LayoutConstraints;
            var naturalGap = vibrant ? 16 : 24;
            var totalWidth = MathF.Min(maximum.MaxWidth, width * 2 + naturalGap);
            var gap = MathF.Min(naturalGap, totalWidth);
            var column = (totalWidth - gap) / 2;
            var first = context.MeasureConstrained(hours, new(column, column, 0, maximum.MaxHeight));
            var second = context.MeasureConstrained(minutes, new(column, column, 0, maximum.MaxHeight));
            bounds[0] = new(0, 0, column, first.Y);
            bounds[1] = new(column + gap, 0, column, second.Y);
            return context.ConstrainToLayout(new(totalWidth, MathF.Max(first.Y, second.Y)));
        }

        protected override void RenderArrangedChildren(UiImmediateContext ui, ReadOnlySpan<UiRect> layout, UiRect root)
        {
            if (state is not null)
            {
                var selection = state.Selection;
                ((TimeInputCell)hours).Selected = selection == Material3TimePickerSelection.Hour;
                ((TimeInputCell)minutes).Selected = selection == Material3TimePickerSelection.Minute;
            }
            using var direction = ui.BeginFluentProvider(null, direction: UiFlowDirection.LeftToRight);
            base.RenderArrangedChildren(ui, layout, root);
            var context = new UiControlContext(ui);
            using var type = BeginMaterialTypography(context,
                vibrant ? Material3TextStyle.DisplayLarge : Material3TextStyle.DisplayMedium);
            var token = context.Theme.ForcedColors?.CanvasText ?? Material3Theme.Colors(context.Theme).OnSurface;
            var gap = layout[1].X - layout[0].Width;
            var separator = new UiRect(root.X + layout[0].Width, root.Y, gap, MathF.Min(root.Height, fieldHeight));
            using var clip = context.Clip(separator);
            context.TypographyButtonText(":", separator, context.MeasureText(":"), token);
        }
    }
}
