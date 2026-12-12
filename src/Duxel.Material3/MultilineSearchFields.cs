using Duxel.Core;

namespace Duxel.Material3;

public static partial class Material
{
    private static UiWidget CreateMultilineSearchInput(string label, UiBinding<string> value, Action? onSearch, string? placeholder,
        float width, string clearLabel, Material3SearchInputOptions options, Material3TextFieldLineLimits limits,
        UiTextInputNavigation? navigation)
    {
        if (limits.MinLines < 1 || limits.MaxLines < limits.MinLines)
            throw new ArgumentOutOfRangeException(nameof(limits), "Search line limits require 1 <= MinLines <= MaxLines.");
        var editor = SearchEditorOptions(placeholder, width, clearLabel, options, onSearch);
        editor.Validate();
        var visuals = (SearchInputVisuals)editor.PresentationData!;
        var editing = editor.Configuration!.EditingOptions;
        var multiline = new MaterialMultilineSearchInput(label, value, width, options.Enabled, visuals)
        {
            InteractionSource = options.InteractionSource,
            SearchNavigation = navigation,
            Options = new UiMultilineInputOptions
            {
                Flags = options.ReadOnly ? UiInputTextFlags.ReadOnly : UiInputTextFlags.None,
                InputRules = options.InputRules,
                InputTransformation = options.InputTransformation,
                DisplayGrouping = options.DisplayGrouping,
                DisplayTransformation = options.DisplayTransformation,
                DisplayStyling = options.DisplayStyling,
                DisplayParagraphStyling = options.DisplayParagraphStyling,
                TextGeometricTransform = editing.TextGeometricTransform,
                Shaping = editing.Shaping,
                ScrollState = options.ScrollState,
                KeyboardOptions = editor.KeyboardOptions,
                PreserveLineBreaks = true,
                PublishDisplayText = options.DisplayGrouping is not null || options.DisplayTransformation is not null ||
                    options.DisplayStyling is not null || options.DisplayParagraphStyling is not null,
                SubmitOnControlEnter = editor.KeyboardOptions is not null,
                ImeOwnsSearchKeys = true,
                SearchClearLabel = !options.ReadOnly && editor.AfterSlot is null ? clearLabel : null,
                PresentationData = new MultilineSearchOptions(editor, limits)
            }
        };
        multiline.SetSlots(editor.BeforeSlot, editor.AfterSlot);
        return multiline;
    }

    private sealed record MultilineSearchOptions(UiSearchBoxOptions Editor, Material3TextFieldLineLimits Limits)
        : IUiInputPresentationData;

    private sealed class MaterialMultilineSearchInput(string label, UiBinding<string> value, float width,
        bool enabled, SearchInputVisuals visuals)
        : UiMultilineInput<UiFluentMultilineInputBehavior, MultilineSearchPresentation>(label, value, width: width)
    {
        protected override IUiView Build(UiBuildContext context)
        {
            var view = base.Build(context);
            foreach (var (key, child) in SearchDecorations(visuals.Options))
                if (child is not null)
                    context.Child(key, () => child);
            return view;
        }

        protected override void RenderControl(UiImmediateContext ui)
        {
            if (enabled)
            {
                base.RenderControl(ui);
                return;
            }
            ui.BeginDisabled();
            try { base.RenderControl(ui); }
            finally { ui.EndDisabled(); }
        }
    }

    private readonly struct MultilineSearchPresentation : IUiMultilineInputPresentation
    {
        private const float VerticalPadding = 8;
        public static UiAccessibilityRole EditorRole => UiAccessibilityRole.SearchBox;
        public static bool MeasuresValue => true;
        public static bool SupportsChildren => true;

        public static UiControlTypographyScope BeginText<TPresentation>(UiControlContext context, UiMultilineInputOptions options)
            where TPresentation : IUiMultilineInputPresentation
            => MaterialSearchPresentation<SearchToolbarEditorFrame>.BeginText(context, Options(options).Editor);

        public static UiMultilineInputLayout Measure(UiControlContext context, float width, float height)
            => new(new(0, 0, width, height), context.TypographyLineHeight) { Wrap = true };

        public static UiMultilineInputLayout MeasureContent(UiControlContext context, in UiMultilineInputLayout natural,
            float width, string value, UiMultilineInputOwner? owner, UiInputSlot? before, UiInputSlot? after)
        {
            var limits = Options(natural.Options).Limits;
            var minimum = limits.MinLines * natural.LineHeight;
            var maximum = limits.MaxLines is { } max ? max * natural.LineHeight : float.MaxValue;
            var height = MathF.Max(56, minimum + 2 * VerticalPadding);
            var layout = Arrange(context, natural, new(width, height));
            if (minimum == maximum || layout.ContentBounds.Width <= 0 || owner is null)
                return layout;
            var measured = owner.MeasureWrappedHeight(context, natural, value, layout.ContentBounds.Width, maximum);
            height = MathF.Max(56, Math.Clamp(measured, minimum, maximum) + 2 * VerticalPadding);
            return height == layout.Size.Y ? layout : Arrange(context, natural, new(width, height));
        }

        public static UiMultilineInputLayout Arrange(UiControlContext context, in UiMultilineInputLayout natural, UiVector2 size)
        {
            var search = Options(natural.Options);
            var options = search.Editor.WithInheritedDirection(context.RightToLeft);
            var root = new UiRect(0, 0, size.X, size.Y);
            var frame = MaterialSearchPresentation<SearchToolbarEditorFrame>.Arrange(context, root, options,
                clearSlot: natural.Options.SearchClearLabel is not null);
            // Keep the hint and affixes on the first row of the vertically scrolling editor.
            var height = MathF.Max(0, root.Height - 2 * VerticalPadding);
            if (search.Limits.MaxLines is { } max)
                height = MathF.Min(height, max * natural.LineHeight);
            var contentY = (root.Height - height) * .5f;
            var editor = frame.EditingBounds with { Y = contentY, Height = height };
            frame = frame with { Content = frame.Content with { Y = contentY, Height = MathF.Min(editor.Height, natural.LineHeight) } };
            return natural with { Field = editor, Allocation = root, Frame = frame, Content = editor };
        }

        public static void Paint(UiControlContext context, in UiMultilineInputLayout layout, in UiMultilineEditResult edit)
        {
            var options = Options(layout.Options).Editor.WithInheritedDirection(context.RightToLeft);
            var focused = edit.Active || edit.FocusWithin || (edit.ExternalInteractions & UiInteraction.Focus) != 0;
            var paint = MaterialSearchPresentation<SearchToolbarEditorFrame>.PaintSearchChrome(context, layout.Frame!.Value, options,
                focused, edit.Text.Length == 0 && string.IsNullOrEmpty(edit.CompositionText), layout.SearchClear,
                showClear: layout.Options.SearchClearLabel is not null);
            context.PaintEditableMultiline(layout, edit, paint);
        }

        public static UiColor? SlotColor(UiControlContext context, UiMultilineInputOptions options, bool focused, bool before)
            => MaterialSearchPresentation<SearchToolbarEditorFrame>.SearchSlotColor(context, Options(options).Editor, focused, before);

        private static MultilineSearchOptions Options(UiMultilineInputOptions options) => (MultilineSearchOptions)options.PresentationData!;
    }
}
