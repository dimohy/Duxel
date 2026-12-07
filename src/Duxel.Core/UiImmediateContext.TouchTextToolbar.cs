namespace Duxel.Core;

internal enum UiTextEditCommand { None, Cut, Copy, Paste, SelectAll, Autofill }

internal readonly record struct UiTextEditMenuLabels(string Name, string Cut, string Copy, string Paste, string SelectAll, string Autofill)
{
    internal string For(UiTextEditCommand command) => command switch
    {
        UiTextEditCommand.Cut => Cut,
        UiTextEditCommand.Copy => Copy,
        UiTextEditCommand.Paste => Paste,
        UiTextEditCommand.Autofill => Autofill,
        _ => SelectAll
    };
}

internal readonly record struct UiTouchTextToolbarStyle(UiColor Surface, UiColor Text, UiColor Interaction, UiColor InteractionText,
    UiColor Outline, UiTextEditMenuLabels Labels);

internal sealed class UiTouchTextToolbar
{
    internal readonly UiTouchTextToolbarButton[] Buttons = new UiTouchTextToolbarButton[4];
    internal UiRect Bounds;
    internal int Count;
    internal int Tier;
    internal UiTextEditCommand Pressed;
    internal readonly bool CanPaste;

    internal UiTouchTextToolbar(bool canPaste) => CanPaste = canPaste;
}

internal readonly record struct UiTouchTextToolbarButton(UiTextEditCommand Action, string Id, UiRect Bounds);

public sealed partial class UiImmediateContext
{
    private bool PointerTargetsFocusedTouchToolbar()
    {
        ref var touch = ref _state.TouchTextSelection;
        return touch.Owner is { } owner && owner == _state.FocusedId && owner == _state.ActiveId
            && touch.ToolbarRequested && touch.Phase == UiTouchTextPhase.Idle && touch.Toolbar is { Count: > 0 } toolbar
            && IsScreenHovering(toolbar.Bounds) && !IsMouseOverHigherTierPopup(toolbar.Tier) && _blockingKeyboardTier <= toolbar.Tier;
    }

    private bool TakeTouchTextToolbarInput(string id, string text, out UiTextEditCommand action)
    {
        action = UiTextEditCommand.None;
        ref var touch = ref _state.TouchTextSelection;
        if (touch.Owner != id || _state.ActiveId != id || !IsControlEnabled || !IsHostWindowActive
            || !ReferenceEquals(touch.Text, text) || touch.Toolbar is not { Count: > 0 } toolbar
            || touch.Phase != UiTouchTextPhase.Idle || !touch.ToolbarRequested
            || IsMouseOverHigherTierPopup(toolbar.Tier) || _blockingKeyboardTier > toolbar.Tier)
            return false;

        var point = WidgetScreenPoint(_mousePosition);
        var over = ContainsTouchTarget(toolbar.Bounds, point);
        var hit = UiTextEditCommand.None;
        for (var i = 0; i < toolbar.Count; i++)
        {
            var button = toolbar.Buttons[i];
            if (ContainsTouchTarget(button.Bounds, point))
                hit = button.Action;
            if (_accessibility?.Take(button.Id, UiAccessibilityAction.Invoke) is { } request)
            {
                request.Result = UiAccessibilityResult.Success;
                action = button.Action;
                return true;
            }
        }

        if (_leftMousePressed && over)
            toolbar.Pressed = hit;
        var ownsPress = toolbar.Pressed != UiTextEditCommand.None;
        if (_leftMouseReleased && ownsPress && toolbar.Pressed == hit)
            action = hit;
        if (!_leftMouseDown)
            toolbar.Pressed = UiTextEditCommand.None;
        return over || ownsPress;
    }

    private void PaintTouchTextToolbar(string id, UiRect field, UiRect textClip, int length,
        UiTextSelection selection, bool readOnly, UiTouchTextToolbarStyle? style, bool obscured = false, string? autofillHint = null)
    {
        ref var touch = ref _state.TouchTextSelection;
        if (touch.Owner != id || !touch.ToolbarRequested || touch.Phase != UiTouchTextPhase.Idle
            || style is not { } colors || textClip.Width <= 0 || textClip.Height <= 0)
            return;

        var toolbar = touch.Toolbar ??= new(!readOnly && (_clipboard?.HasText() ?? false));
        Span<UiTextEditCommand> actions = stackalloc UiTextEditCommand[4];
        var count = GetTextEditCommands(actions, length, selection, readOnly, obscured, toolbar.CanPaste, autofillHint);
        toolbar.Count = count;
        if (count == 0)
            return;

        var anchor = WidgetScreenBounds(IntersectRect(field, CurrentClipRect));
        var viewport = new UiRect(0, 0, _displaySize.X, _displaySize.Y);
        var root = ResolveCachedIdentifier(id, "##touch-toolbar", false);
        var rtl = RightToLeft;
        Span<float> widths = stackalloc float[4];
        Span<UiVector2> labelSizes = stackalloc UiVector2[4];
        var width = 8f;
        for (var i = 0; i < count; i++)
        {
            labelSizes[i] = MeasureTextInternal(colors.Labels.For(actions[i]), _textSettings, _lineHeight);
            widths[i] = MathF.Max(44, labelSizes[i].X + 18);
            width += widths[i];
        }
        var actualWidth = MathF.Min(width, viewport.Width);
        if (actualWidth <= 8 || viewport.Height <= 4)
        {
            toolbar.Count = 0;
            return;
        }
        var height = MathF.Min(MathF.Max(44, _lineHeight + 18), viewport.Height);
        var size = new UiVector2(actualWidth, height);
        var bounds = UiPopupPlacement.Arrange(anchor, size, viewport,
            new() { Position = UiPopupPosition.Above, Gap = 12, TetherMode = UiPopupTetherMode.Disabled }).Bounds;
        var scale = (actualWidth - 8) / (width - 8);
        toolbar.Bounds = bounds;

        PushPopup();
        PushClipRect(viewport, false);
        var widget = _accessibilityWidget;
        _accessibilityWidget = null;
        try
        {
            toolbar.Tier = _popupTierDepth;
            _state.AddPopupBlockingRect(bounds, toolbar.Tier, UiPopupInputMode.NonModal, root);
            AddDesignedFrame(bounds, colors.Surface, colors.Outline, height / 2, 1);
            ExposeAccessibility(root, id, UiAccessibilityRole.Toolbar, colors.Labels.Name, bounds,
                focusable: false, valuePattern: false, literalLabel: true);
            var x = rtl ? bounds.X + bounds.Width - 4 : bounds.X + 4;
            for (var i = 0; i < count; i++)
            {
                var action = actions[i];
                var w = widths[i] * scale;
                var face = new UiRect(rtl ? x - w : x, bounds.Y + 2, w, bounds.Height - 4);
                var label = colors.Labels.For(action);
                var buttonId = ResolveCachedIdentifier(root, Suffix(action), false);
                toolbar.Buttons[i] = new(action, buttonId, face);
                var highlight = toolbar.Pressed == action || ContainsTouchTarget(face, _mousePosition);
                if (highlight)
                    AddRectFilledRounded(face, colors.Interaction, _whiteTexture, face.Height / 2);
                var labelSize = labelSizes[i];
                var location = new UiVector2(face.X + MathF.Max(0, (face.Width - labelSize.X) / 2),
                    face.Y + MathF.Max(0, (face.Height - labelSize.Y) / 2));
                PaintInputRun(label, location, highlight ? colors.InteractionText : colors.Text, IntersectRect(face, viewport), true);
                ExposeAccessibility(buttonId, root, UiAccessibilityRole.Button, label, face,
                    focusable: false, valuePattern: false, literalLabel: true);
                x += rtl ? -w : w;
            }
        }
        finally
        {
            _accessibilityWidget = widget;
            PopClipRect();
            PopPopup();
        }

    }

    private int GetTextEditCommands(Span<UiTextEditCommand> actions, int length, UiTextSelection selection,
        bool readOnly, bool obscured, bool canPaste, string? autofillHint)
    {
        var count = 0;
        if (!obscured && selection.HasSelection && _clipboard is not null)
        {
            if (!readOnly)
                actions[count++] = UiTextEditCommand.Cut;
            actions[count++] = UiTextEditCommand.Copy;
        }
        if (!readOnly && canPaste)
            actions[count++] = UiTextEditCommand.Paste;
        if (length > 0 && Math.Abs(selection.Start - selection.End) < length)
            actions[count++] = UiTextEditCommand.SelectAll;
        if (!readOnly && !selection.HasSelection && CanRequestTextAutofill(autofillHint, obscured))
            actions[count++] = UiTextEditCommand.Autofill;
        return count;
    }

    private static string Suffix(UiTextEditCommand action) => action switch
    {
        UiTextEditCommand.Cut => "##cut",
        UiTextEditCommand.Copy => "##copy",
        UiTextEditCommand.Paste => "##paste",
        UiTextEditCommand.Autofill => "##autofill",
        _ => "##select-all"
    };

    // Pointer commands and shortcuts go through the same clipboard, projection, and edit transaction.
    private bool RunTextEditCommand(UiTextEditCommand action, UiTextEditBuffer buffer, ref string text,
        ref int caret, ref UiTextSelection selection, int maxLength, bool multiline, bool displayClipboard,
        bool readOnly, bool obscured)
    {
        if (action == UiTextEditCommand.SelectAll)
        {
            caret = text.Length;
            selection = new(0, caret);
        }
        else if (action == UiTextEditCommand.Paste && !readOnly)
        {
            var paste = SanitizeText(GetClipboardOrThrow().GetText() ?? string.Empty, multiline);
            return paste.Length != 0 && InsertText(ref buffer, ref text, ref caret, ref selection, paste, maxLength);
        }
        else if (!obscured && selection.HasSelection)
        {
            var (start, end) = GetSelectionRange(selection);
            if (action == UiTextEditCommand.Copy)
                GetClipboardOrThrow().SetText(ClipboardText(buffer, text, start, end, displayClipboard));
            else if (action == UiTextEditCommand.Cut && !readOnly)
                return ApplyUserTextChange(buffer, ref text, ref caret, ref selection, start, end, string.Empty,
                    GetClipboardOrThrow(), displayClipboard);
        }
        return false;
    }

    private static UiTextEditCommand ShortcutEditCommand(UiKey key) => key switch
    {
        UiKey.X => UiTextEditCommand.Cut,
        UiKey.C => UiTextEditCommand.Copy,
        UiKey.V => UiTextEditCommand.Paste,
        UiKey.A => UiTextEditCommand.SelectAll,
        _ => UiTextEditCommand.None
    };

    private bool RunTextMenuCommand(string id, UiTextEditCommand action, UiTextEditBuffer buffer, ref string text,
        ref int caret, ref UiTextSelection selection, int maxLength, bool multiline, bool display, bool readOnly,
        bool obscured = false, string? autofillHint = null, bool generatePassword = false)
    {
        if (action == UiTextEditCommand.None || obscured && action is (UiTextEditCommand.Copy or UiTextEditCommand.Cut))
            return false;
        var changed = false;
        if (action == UiTextEditCommand.Autofill)
        {
            if (!readOnly && !selection.HasSelection)
                RequestTextAutofill(id, autofillHint, obscured, text, caret, generatePassword);
        }
        else
            changed = RunTextEditCommand(action, buffer, ref text, ref caret, ref selection, maxLength, multiline,
                display, readOnly, obscured);
        if (action == UiTextEditCommand.Copy)
        {
            caret = Math.Max(selection.Start, selection.End);
            selection = new(caret, caret);
        }
        if (action != UiTextEditCommand.SelectAll && _state.TouchTextSelection.Owner == id)
        {
            _state.TouchTextSelection.ToolbarRequested = false;
            _state.TouchTextSelection.Toolbar = null;
        }
        return changed;
    }
}
