namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    private static UiCodeCompletionRequest CodeRequest(UiCodeEditor editor, string text, int caret, bool explicitly)
        => new(text, caret, explicitly) { Document = editor.Options.Language == UiCodeLanguage.CSharp ? editor.Document : null };

    private UiRect CodePopupViewport(UiRect editor)
    {
        var viewport = new UiRect(8, 8, Math.Max(0, _displaySize.X - 16), Math.Max(0, _displaySize.Y - 16));
        var field = IntersectRect(WidgetScreenBounds(editor), viewport);
        return field.Width >= 320 ? viewport with { X = field.X, Width = field.Width } : viewport;
    }

    private void OfferSignatureHelp(UiCodeEditor editor, string root, in UiMultilineInputLayout layout,
        in UiMultilineEditResult edit, string text)
    {
        if (editor.Options.SignatureHelp is not { } provider) return;
        if (!edit.Active || !IsControlEnabled || !IsHostWindowActive || edit.Selection.HasSelection ||
            !string.IsNullOrEmpty(edit.CompositionText) || _textContextMenu?.Editor == root)
        {
            editor.SignatureState?.Clear();
            return;
        }
        var state = editor.SignatureState ??= new();
        var dark = new UiControlContext(this).FluentColorScheme == UiFluentColorScheme.Dark;
        if (!state.Update(provider, CodeRequest(editor, text, edit.CaretIndex, state.Explicit), StyledPalette(_theme.Text, dark).Link))
            return;

        var content = edit.VisualContent!.Value;
        var caret = VisualCaret(editor.Owner.Lines, edit.CaretIndex, new(content.X - edit.ScrollX, content.Y - edit.ScrollY), layout.LineHeight);
        var anchor = WidgetScreenBounds(IntersectRect(IntersectRect(content, CurrentClipRect),
            new(caret.X, caret.Y, 1, layout.LineHeight)));
        if (anchor.Width <= 0 || anchor.Height <= 0 || _displaySize.X <= 52 || _displaySize.Y <= 44) return;

        // The hint is passive. It shares neither input ownership nor clipping with the suggestion menu.
        var viewport = CodePopupViewport(layout.Field);
        var menu = editor.Menu;
        var above = !menu.Open || menu.BlockingRect.Y >= anchor.Y;
        using var type = BeginStyledTypography(state.Content.BaseStyle);
        var width = Math.Min(660, viewport.Width - 24);
        state.Lines.Prepare(this, state.Content.Source, width, float.PositiveInfinity, ControlTypographyLineHeight,
            0, true, styled: state.Content);
        var measured = state.Lines.Width;
        var height = MathF.Ceiling(state.Lines.Height);
        if (state.HasDescription)
        {
            state.DescriptionLines.Prepare(this, state.Description.Source, width, float.PositiveInfinity,
                ControlTypographyLineHeight, 0, true, styled: state.Description);
            height += 10 + MathF.Ceiling(state.DescriptionLines.Height);
            measured = Math.Max(measured, state.DescriptionLines.Width);
        }
        var size = new UiVector2(Math.Min(width, MathF.Ceiling(measured)) + 24, height + 16);
        var bounds = UiPopupPlacement.Arrange(anchor, size, viewport, new()
        {
            Position = above ? UiPopupPosition.AboveStart : UiPopupPosition.BelowStart,
            Gap = 6, TetherMode = UiPopupTetherMode.Disabled
        }).Bounds;
        if (IntersectRect(bounds, anchor) is { Width: > 0, Height: > 0 } ||
            menu.Open && IntersectRect(bounds, menu.BlockingRect) is { Width: > 0, Height: > 0 })
            return;
        state.Show();
        PushPopup();
        PushClipRect(viewport, false);
        var widget = _accessibilityWidget;
        _accessibilityWidget = null;
        try
        {
            if (IsPresentationPass)
            {
                PaintFluentMenuShadow(bounds);
                AddDesignedFrame(bounds, _theme.PopupBg, _theme.InputBorder, 6, 1);
                PaintInlineVisualLines(state.Lines, new(bounds.X + 12, bounds.Y + 8), _theme.Text, bounds);
                if (state.HasDescription)
                {
                    var y = bounds.Y + 8 + MathF.Ceiling(state.Lines.Height);
                    AddRectFilled(new(bounds.X + 12, y + 4, bounds.Width - 24, 1), _theme.InputBorder, _whiteTexture);
                    PaintInlineVisualLines(state.DescriptionLines, new(bounds.X + 12, y + 10), _theme.Text, bounds);
                }
            }
            var current = state.Visible!;
            var parameter = current.Label.Substring(current.ActiveStart, current.ActiveLength);
            ExposeAccessibility(ResolveCachedIdentifier(root, "##signature", false), root, UiAccessibilityRole.Tooltip,
                state.AccessibleName, bounds, focusable: false, valuePattern: false, literalLabel: true, hint: parameter);
        }
        finally
        {
            _accessibilityWidget = widget;
            PopClipRect();
            PopPopup();
        }
    }
}
