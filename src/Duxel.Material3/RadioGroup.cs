using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private sealed class RadioGroupWidget : UiRadioGroup<UiFluentRadioGroupBehavior, GroupRadios>
    {
        private readonly RadioIndicator[] _indicators;
        private readonly SelectionFeedback[] _feedback;

        internal RadioGroupWidget(string label, UiBinding<string?> value, UiRadioOption[] items, float width)
            : base(label, value, items, width)
        {
            _indicators = new RadioIndicator[items.Length];
            _feedback = new SelectionFeedback[items.Length];
            for (int i = 0; i < items.Length; i++)
                _feedback[i] = new(null, RequestFrame);
        }

        internal void Paint(UiControlContext c, int index, UiRect indicator, UiButtonInteraction input, bool selected) =>
            _indicators[index].Paint(c, indicator, input, selected, _feedback[index]);

        protected override void OnDispose()
        {
            foreach (var feedback in _feedback) feedback.Dispose();
            base.OnDispose();
        }
    }

    private readonly struct GroupRadios : IUiRadioGroupPresentation
    {
        public static bool ReuseLayout => true;
        public static UiControlTypographyScope BeginText(UiControlContext c) =>
            BeginMaterialTypography(c, Material3TextStyle.BodyLarge);

        public static UiRadioGroupLayout Measure(UiControlContext c, string label, ReadOnlySpan<UiRadioOption> items,
            Span<UiRadioOptionLayout> layouts, float width)
        {
            var title = label.Length == 0 ? default : c.MeasureTextBlock(c.WrapText(label, width));
            float y = title.Size.Y;
            float slot = MathF.Max(24, InteractiveLayoutSize(c));
            float textWidth = MathF.Max(1, width - slot);
            float start = c.RightToLeft ? 0 : slot;
            for (int i = 0; i < items.Length; i++)
            {
                var option = items[i];
                var text = c.MeasureTextBlock(c.WrapText(option.Label, textWidth));
                var detail = string.IsNullOrEmpty(option.Description) ? default
                    : c.MeasureTextBlock(c.WrapText(option.Description, textWidth));
                float height = text.Size.Y + detail.Size.Y;
                float row = MathF.Max(slot, height + 8);
                float top = (row - height) / 2;
                float center = c.RightToLeft ? width - slot / 2 : slot / 2;
                layouts[i] = new(new(0, y, width, row), new(center - 10, (row - 20) / 2, 20, 20),
                    new(start, top, textWidth, text.Size.Y), new(start, top + text.Size.Y, textWidth, detail.Size.Y),
                    option.Label, option.Description) { LabelBlock = text, DescriptionBlock = detail };
                y += row;
            }
            return new(new(width, y), new(0, 0, width, title.Size.Y), label) { LabelBlock = title };
        }

        public static UiRadioGroupLayout Arrange(UiControlContext c, in UiRadioGroupLayout layout, UiVector2 size) =>
            layout with { Size = size };

        public static void PaintLabel(UiControlContext c, UiRadioGroupLayout layout, UiRect bounds)
        {
            if (layout.Label.Length != 0)
                c.TypographyTextBlock(layout.LabelBlock, layout.LabelBounds with { X = bounds.X, Y = bounds.Y },
                    SelectionLabelInk(c, Material3Theme.Colors(c.Theme)));
        }

        public static void PaintOption(UiControlContext c, UiRadioOptionLayout layout, bool selected, UiButtonInteraction hit)
        {
            var row = layout.Bounds;
            UiRect At(UiRect rect) => rect with { X = row.X + rect.X, Y = row.Y + rect.Y };
            using var clip = c.Clip(row);
            ((RadioGroupWidget)c.PaintOwner!).Paint(c, layout.Index, At(layout.Indicator), hit, selected);
            ref readonly var palette = ref Material3Theme.Colors(c.Theme);
            var ink = SelectionLabelInk(c, palette);
            c.TypographyTextBlock(layout.LabelBlock, At(layout.LabelBounds), ink);
            if (!string.IsNullOrEmpty(layout.Description))
                c.TypographyTextBlock(layout.DescriptionBlock, At(layout.DescriptionBounds),
                    c.IsEnabled && c.Theme.ForcedColors is null ? palette.OnSurfaceVariant ?? ink : ink);
        }
    }
}
