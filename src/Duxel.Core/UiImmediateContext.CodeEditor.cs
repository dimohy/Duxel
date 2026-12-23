namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal void RenderCodeEditor(UiCodeEditor editor, string id)
    {
        var text = editor.ValidateValue();
        var initial = text;
        var options = editor.Options;
        var owner = editor.Owner;
        var numbers = editor.Numbers;
        numbers.Update(text);
        var context = new UiControlContext(this);
        using var type = context.BeginTypography<UiMonospaceTypeface, UiFluentType300>();
        var size = context.ConstrainToLayout(new(options.Width > 0 ? options.Width : context.AvailableWidth, options.Height));
        var origin = AllocateLayoutBox(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        var root = ResolveId(id);
        var gutter = CodeGutter(numbers, options.LineNumbers);
        owner.Bind(this, root);
        var layout = new UiMultilineInputLayout(bounds, type.LineHeight)
        {
            Content = new(bounds.X + MathF.Min(gutter + 4, bounds.Width), bounds.Y + MathF.Min(10, bounds.Height),
                MathF.Max(0, bounds.Width - gutter - 16), MathF.Max(0, bounds.Height - 20)),
            Options = new() { Wrap = options.Wrap, ImeOwnsSearchKeys = true, PresentationData = editor, TouchSelectionHandles = true },
            Wrap = options.Wrap, InputOwner = owner, VisualLines = owner.Lines,
            StyledSource = editor.Document, StyledEditorId = root
        };
        var parent = _accessibilityParent;
        using var clip = context.Clip(bounds);
        try
        {
            ClaimAccessibilityField(root);
            ClaimFieldFocus(root, bounds);
            _accessibilityParent = root;
            editor.ExplicitRequest = editor.SuppressSuggestions = false;
            var edit = context.EditNavigableMultiline(root, ref text, options.MaxLength, layout);
            edit = ApplyMultilineAccessibilityScroll(root, layout, edit);
            if (OfferCodeCompletions(editor, root, layout, edit, ref text) is int caret)
                edit = ReconcileStyledEdit(root, text, layout, edit with { CaretIndex = caret, Changed = true });
            if (text != initial)
            {
                editor.Value.Value = text;
                var accepted = editor.ValidateValue();
                if (accepted != text)
                {
                    CloseCodeCompletions(editor);
                    edit = ReconcileStyledEdit(root, accepted, layout, edit);
                }
                numbers.Update(accepted);
                text = accepted;
                RequestFrameAt(_state.TimeSeconds);
            }
            editor.CaretIndex = edit.CaretIndex;
            (editor.Line, editor.Column) = numbers.Position(edit.CaretIndex);
            var area = edit.VisualContent!.Value;
            var state = !context.IsEnabled ? UiButtonVisualState.Disabled : edit.Active ? UiButtonVisualState.Pressed
                : edit.Hovered ? UiButtonVisualState.Hover : UiButtonVisualState.Rest;
            var palette = UiFluentInputPalette.Resolve(context, state, UiInputAppearance.Outline, false);
            UiFluentOutlineInput.Paint(context, bounds, palette, edit.Active && context.IsEnabled);
            PaintMultilineInput(layout, edit, CodeInputPaint(context.Theme, palette.Text, options.ToolbarLabels));
            if (IsPresentationPass && options.LineNumbers)
                PaintCodeLineNumbers(numbers, owner.Lines, context, gutter, bounds,
                    IntersectRect(area with { X = bounds.X, Width = bounds.Width }, CurrentClipRect), area, edit.ScrollY);
            CompleteMultilineInput(root, layout, edit, owner.Scrollbars);
            var scroll = new UiAccessibilityScrollInfo(new(area.Width, area.Height), new(edit.ContentWidth, edit.ContentHeight),
                new(edit.ScrollX, edit.ScrollY));
            ExposeAccessibility(root, parent, UiAccessibilityRole.Edit, editor.Label, bounds, text, false, options.MaxLength,
                multiline: true, scroll: CanPublishScroll(IntersectRect(CurrentClipRect, area), scroll) ? scroll : null,
                textInfo: edit.AccessibilityText, textLayout: CaptureMultilineTextLayout(root, edit.AccessibilityText, layout, edit,
                    reusePositionIndependentGeometry: true));
            _accessibility?.CaptureScrollViewport(root, area, CurrentClipRect, scroll);
            OfferSignatureHelp(editor, root, layout, edit, text);
        }
        finally
        {
            _accessibilityParent = parent;
            FinishLayoutBox(origin, size);
        }
    }
}
