using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private readonly struct MultilineFieldPresentation<TStyle> : IUiMultilineInputPresentation where TStyle : IFieldStyle
    {
        public static bool MeasuresValue => true;
        public static bool SupportsChildren => true;

        public static UiControlTypographyScope BeginText(UiControlContext context)
            => TextFieldPresentation<TStyle>.BeginText(context);

        public static UiMultilineInputLayout Measure(UiControlContext context, float width, float height)
        {
            var available = context.LayoutConstraints.MaxWidth;
            var measuredWidth = width > 0 ? width : float.IsFinite(available) ? available : 280;
            return new(new(0, 0, measuredWidth, 0), context.TypographyLineHeight) { Wrap = true };
        }

        public static UiMultilineInputLayout MeasureContent(UiControlContext context, in UiMultilineInputLayout natural,
            float width, string value, UiMultilineInputOwner? owner, UiInputSlot? before, UiInputSlot? after)
        {
            var decoration = GetDecoration(natural.Options);
            var limits = decoration.Options.LineLimits!;
            var lineHeight = natural.LineHeight;
            var minimum = limits.MinLines * lineHeight;
            var maximum = limits.MaxLines is { } maxLines ? maxLines * lineHeight : float.MaxValue;
            var position = TextFieldPresentation<TStyle>.LabelPosition(decoration.Options);
            var labelHeight = TextFieldPresentation<TStyle>.LabelHeight(context);
            var outside = TextFieldPresentation<TStyle>.TopReserve(position, labelHeight);
            var insets = MultilineTop(position, labelHeight) + BottomPadding(position);
            var minimumSize = new UiVector2(width, outside + MathF.Max(56, minimum + insets));
            var prototype = ArrangeField(context, natural, minimumSize, before.HasValue, after.HasValue);
            if (limits.MaxLines == limits.MinLines || value.Length == 0 || prototype.ContentBounds.Width <= 0)
                return prototype;
            var measured = owner!.MeasureWrappedHeight(context, value, prototype.ContentBounds.Width, maximum, lineHeight);
            var textHeight = Math.Clamp(measured, minimum, maximum);
            return ArrangeField(context, natural, new(width, outside + MathF.Max(56, textHeight + insets)),
                before.HasValue, after.HasValue);
        }

        public static UiMultilineInputLayout Arrange(UiControlContext context, in UiMultilineInputLayout natural, UiVector2 size)
            => ArrangeField(context, natural, size, natural.Frame?.HasBeforeChild == true, natural.Frame?.HasAfterChild == true);

        private static UiMultilineInputLayout ArrangeField(UiControlContext context, in UiMultilineInputLayout natural,
            UiVector2 size, bool before, bool after)
        {
            var decoration = GetDecoration(natural.Options);
            var position = TextFieldPresentation<TStyle>.LabelPosition(decoration.Options);
            var frameOptions = new UiInputOptions(natural.Options.Flags, natural.Options.Placeholder, natural.Options.Invalid)
            { PresentationData = decoration };
            var local = new UiInputLayout(size, default, default, default, natural.LineHeight)
            { BeforeChild = before, AfterChild = after, Options = frameOptions };
            var frame = TextFieldPresentation<TStyle>.ArrangeFrame(context, local, frameOptions, size, multiline: true);
            var field = frame.Field;
            var leftSlot = context.RightToLeft ? frame.After : frame.Before;
            var rightSlot = context.RightToLeft ? frame.Before : frame.After;
            var left = leftSlot is { } leading ? leading.X + leading.Width : field.X;
            var right = rightSlot?.X ?? field.X + field.Width;
            return natural with
            {
                Allocation = new(0, 0, size.X, size.Y),
                Field = new(left, field.Y, MathF.Max(0, right - left), field.Height),
                Frame = frame,
                Content = frame.Content with
                {
                    Height = MathF.Max(0, field.Y + field.Height - frame.Content.Y - BottomPadding(position)),
                },
            };
        }

        public static void Paint(UiControlContext context, in UiMultilineInputLayout layout, in UiMultilineEditResult edit)
            => PaintField(context, string.Empty, layout, edit);

        public static void PaintLabeled<TPresentation>(UiControlContext context, string label, in UiMultilineInputLayout layout,
            in UiMultilineEditResult edit) where TPresentation : IUiMultilineInputPresentation
            => PaintField(context, label, layout, edit);

        public static void PaintAutofillHighlight(UiControlContext context, in UiMultilineInputLayout layout)
            => TextFieldPresentation<TStyle>.PaintAutofillHighlight(context, layout.Frame!.Value);

        private static void PaintField(UiControlContext context, string label, in UiMultilineInputLayout layout, in UiMultilineEditResult edit)
        {
            var frame = layout.Frame!.Value;
            var occupied = edit.Text.Length != 0 || !string.IsNullOrEmpty(edit.CompositionText);
            var paint = TextFieldPresentation<TStyle>.PaintChrome(context, label, frame, edit.Active || edit.FocusWithin, occupied,
                multiline: true);
            var editor = paint.Visual.PlaceholderOpacity > 0 ? layout : layout with { Options = layout.Options with { Placeholder = null } };
            context.PaintEditableMultiline(editor, edit, paint.Text, paint.Placeholder);
        }

        private static FieldDecoration GetDecoration(UiMultilineInputOptions options)
            => (FieldDecoration)options.PresentationData!;

        private static float BottomPadding(Material3TextFieldLabelPosition position)
            => position == Material3TextFieldLabelPosition.Inside ? 8 : FieldPadding;
    }
}
