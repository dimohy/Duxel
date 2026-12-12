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

        public static UiControlTypographyScope BeginText<TPresentation>(UiControlContext context, UiMultilineInputOptions options)
            where TPresentation : IUiMultilineInputPresentation
            => TextFieldPresentation<TStyle>.BeginEditorText(context, options.PresentationData as FieldDecoration);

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
            var horizontal = TextFieldPresentation<TStyle>.MeasureHorizontal(context, width,
                before.HasValue, after.HasValue, decoration);
            var labelHeight = horizontal.LabelHeight;
            var outside = TextFieldPresentation<TStyle>.TopReserve(position, labelHeight);
            var padding = decoration.Options.ContentPadding;
            var insets = EditorTopInset(position, labelHeight, padding) + EditorBottomInset(position, padding);
            var minimumBox = MathF.Max(56, horizontal.ExpandedLabelHeight + 16);
            var minimumSize = new UiVector2(width, outside + MathF.Max(minimumBox, MathF.Max(minimum, horizontal.InlineHeight) + insets));
            var prototype = ArrangeField(context, natural, minimumSize, minimum, before.HasValue, after.HasValue, horizontal);
            if (limits.MaxLines == limits.MinLines || prototype.ContentBounds.Width <= 0)
                return prototype;
            var measured = owner!.MeasureWrappedHeight(context, natural, value, prototype.ContentBounds.Width, maximum);
            var textHeight = Math.Clamp(measured, minimum, maximum);
            var measuredHeight = outside + MathF.Max(minimumBox, MathF.Max(textHeight, horizontal.InlineHeight) + insets);
            return textHeight == minimum ? prototype
                : ArrangeField(context, natural, new(width, measuredHeight), textHeight, before.HasValue, after.HasValue, horizontal);
        }

        public static UiMultilineInputLayout Arrange(UiControlContext context, in UiMultilineInputLayout natural, UiVector2 size)
            => ArrangeField(context, natural, size, natural.ContentBounds.Height,
                natural.Frame?.HasBeforeChild == true, natural.Frame?.HasAfterChild == true);

        private static UiMultilineInputLayout ArrangeField(UiControlContext context, in UiMultilineInputLayout natural,
            UiVector2 size, float textHeight, bool before, bool after, FieldHorizontal? horizontal = null)
        {
            var decoration = GetDecoration(natural.Options);
            var frameOptions = new UiInputOptions(natural.Options.Flags, natural.Options.Placeholder, natural.Options.Invalid)
            { PresentationData = decoration };
            var local = new UiInputLayout(size, default, default, default, natural.LineHeight)
            { BeforeChild = before, AfterChild = after, Options = frameOptions };
            var frame = TextFieldPresentation<TStyle>.ArrangeFrame(context, local, frameOptions, size, multiline: true,
                out var bottomInset, horizontal);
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
                    Height = MathF.Min(textHeight, MathF.Max(0, field.Y + field.Height - frame.Content.Y - bottomInset)),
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
            var focused = edit.Active || edit.FocusWithin || (edit.ExternalInteractions & UiInteraction.Focus) != 0;
            var paint = TextFieldPresentation<TStyle>.PaintChrome(context, label, frame, focused, edit.FocusWithin, occupied, multiline: true);
            var editor = paint.Visual.PlaceholderOpacity > 0 && GetDecoration(layout.Options).Hint is null
                ? layout : layout with { Options = layout.Options with { Placeholder = null } };
            var text = paint.Text with { PlaceholderTypography = ToTextDefaults(context.Theme, Material3TextStyle.BodyLarge) };
            context.PaintEditableMultiline(editor, edit, text, paint.Placeholder);
        }

        private static FieldDecoration GetDecoration(UiMultilineInputOptions options)
            => (FieldDecoration)options.PresentationData!;

    }
}
