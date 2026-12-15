namespace Duxel.Core;

internal enum UiTextEditCommand { None, Cut, Copy, Paste, SelectAll, Autofill, TextActions, ClassifiedPrimary }

/// <summary>Accessible name and localized commands for a text editing menu.</summary>
public readonly record struct UiTextEditMenuLabels(string Name, string Cut, string Copy, string Paste, string SelectAll,
    string Autofill, string TextActions)
{
    public static UiTextEditMenuLabels Default { get; } =
        new("Text editing", "Cut", "Copy", "Paste", "Select All", "Autofill", "Text actions");

    internal string For(UiTextEditCommand command) => command switch
    {
        UiTextEditCommand.Cut => Cut,
        UiTextEditCommand.Copy => Copy,
        UiTextEditCommand.Paste => Paste,
        UiTextEditCommand.Autofill => Autofill,
        UiTextEditCommand.TextActions => TextActions,
        _ => SelectAll
    };
}

internal readonly record struct UiTouchTextToolbarStyle(UiColor Surface, UiColor Text, UiColor Interaction, UiColor InteractionText,
    UiColor Outline, UiTextEditMenuLabels Labels);

internal sealed class UiTouchTextToolbar
{
    internal const int MaximumButtons = 6;
    internal readonly UiTouchTextToolbarButton[] Buttons = new UiTouchTextToolbarButton[MaximumButtons];
    internal UiRect Bounds;
    internal int Count;
    internal int Tier;
    internal UiTextEditCommand Pressed;
    internal UiTextProcessingAction? PrimaryAction;
    internal readonly bool CanPaste;
    private IUiTextProcessingActionSource? _source;
    private UiTextProcessingAction[]? _externalActions;

    internal UiTouchTextToolbar(bool canPaste) => CanPaste = canPaste;

    internal UiTextProcessingAction[] ExternalActionsFor(IUiTextProcessingActionSource? source)
    {
        if (_externalActions is null || !ReferenceEquals(_source, source))
        {
            _source = source;
            _externalActions = UiImmediateContext.SnapshotTextActions(source?.GetActions());
        }
        return _externalActions;
    }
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

    // Selection tips are in editor coordinates, at the bottom of each line.
    // Include only visible lines so a long selection can also span the viewport.
    private static UiRect TouchToolbarAnchor(UiVector2 first, float firstHeight, UiVector2 last, float lastHeight, UiRect clip)
    {
        var top = MathF.Min(first.Y - firstHeight, last.Y - lastHeight);
        var bottom = MathF.Max(first.Y, last.Y);
        var singleLine = first.Y == last.Y;
        var left = singleLine ? MathF.Min(first.X, last.X) : clip.X;
        var width = singleLine ? MathF.Max(1, MathF.Abs(last.X - first.X)) : clip.Width;
        return IntersectRect(new(left, top, width, bottom - top), clip);
    }

    private void PaintTouchTextToolbar(string id, UiRect selectionBounds, UiRect textClip, int length,
        UiTextSelection selection, bool readOnly, UiTouchTextToolbarStyle? style, bool obscured = false, string? autofillHint = null)
    {
        ref var touch = ref _state.TouchTextSelection;
        if (touch.Owner != id || !touch.ToolbarRequested || touch.Phase != UiTouchTextPhase.Idle
            || style is not { } colors || textClip.Width <= 0 || textClip.Height <= 0)
            return;

        var toolbar = touch.Toolbar ??= new(!readOnly && (_clipboard?.HasText() ?? false));
        var recommendations = !obscured && _state.SmartTextSelectionActions is { } cached && cached.Editor == id
            && ReferenceEquals(cached.Text, touch.Text) && cached.Selection == _state.GetSelection(id)
            ? cached.Actions : [];
        var primary = recommendations.Length > 0 ? recommendations[0] : null;
        Span<UiTextEditCommand> actions = stackalloc UiTextEditCommand[UiTouchTextToolbar.MaximumButtons];
        var firstCommand = primary is null ? 0 : 1;
        if (primary is not null)
            actions[0] = UiTextEditCommand.ClassifiedPrimary;
        var count = firstCommand + GetTextEditCommands(actions[firstCommand..], length, selection, readOnly, obscured,
            toolbar.CanPaste, autofillHint);
        var overflow = selection.HasSelection && (recommendations.Length > 1 || _state.TextProcessingActions.Length != 0
            || toolbar.ExternalActionsFor(_state.TextProcessingActionSource).Length != 0);
        if (overflow)
            actions[count++] = UiTextEditCommand.TextActions;
        toolbar.Count = 0;
        toolbar.PrimaryAction = null;
        if (count == 0)
            return;

        if (selectionBounds.Height <= 0 || selectionBounds.Width <= 0)
            return;
        var anchor = WidgetScreenBounds(IntersectRect(selectionBounds, CurrentClipRect));
        var viewport = new UiRect(0, 0, _displaySize.X, _displaySize.Y);
        var root = ResolveCachedIdentifier(id, "##touch-toolbar", false);
        var rtl = RightToLeft;
        Span<float> widths = stackalloc float[UiTouchTextToolbar.MaximumButtons];
        Span<UiVector2> labelSizes = stackalloc UiVector2[UiTouchTextToolbar.MaximumButtons];
        const float iconSize = 18;
        const float iconSpace = 24;
        var primaryIconSpace = primary is { Icon.IsEmpty: false } ? iconSpace : 0;
        string LabelFor(UiTextEditCommand action) => action == UiTextEditCommand.ClassifiedPrimary ? primary!.Label : colors.Labels.For(action);
        var width = 8f;
        for (var i = 0; i < count; i++)
        {
            labelSizes[i] = MeasureTextInternal(LabelFor(actions[i]), _textSettings, _lineHeight);
            var leading = actions[i] == UiTextEditCommand.ClassifiedPrimary ? primaryIconSpace : 0;
            widths[i] = MathF.Max(44, labelSizes[i].X + 18 + leading);
            width += widths[i];
        }
        if (primary is not null && width > viewport.Width)
        {
            // The overflow popup keeps the primary action reachable when its label cannot fit.
            width -= widths[0];
            actions[1..count].CopyTo(actions);
            widths[1..count].CopyTo(widths);
            labelSizes[1..count].CopyTo(labelSizes);
            count--;
            primary = null;
            if (!overflow)
            {
                actions[count] = UiTextEditCommand.TextActions;
                labelSizes[count] = MeasureTextInternal(colors.Labels.TextActions, _textSettings, _lineHeight);
                width += widths[count] = MathF.Max(44, labelSizes[count].X + 18);
                count++;
            }
        }
        var actualWidth = MathF.Min(width, viewport.Width);
        if (actualWidth <= 8 || viewport.Height <= 4)
            return;
        toolbar.Count = count;
        toolbar.PrimaryAction = primary;
        var height = MathF.Min(MathF.Max(44, _lineHeight + 18), viewport.Height);
        var size = new UiVector2(actualWidth, height);
        // When the toolbar flips below the selection, keep it clear of the grips.
        var bounds = UiPopupPlacement.Arrange(anchor with { Height = anchor.Height + TextHandleSize }, size, viewport,
            new() { Position = UiPopupPosition.Above, Gap = 8, TetherMode = UiPopupTetherMode.Disabled }).Bounds;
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
                var label = LabelFor(action);
                var buttonId = ResolveCachedIdentifier(root, Suffix(action), false);
                toolbar.Buttons[i] = new(action, buttonId, face);
                var highlight = toolbar.Pressed == action || ContainsTouchTarget(face, _mousePosition);
                if (highlight)
                    AddRectFilledRounded(face, colors.Interaction, _whiteTexture, face.Height / 2);
                var labelSize = labelSizes[i];
                var hasIcon = action == UiTextEditCommand.ClassifiedPrimary && primaryIconSpace != 0;
                var left = face.X + MathF.Max(0, (face.Width - labelSize.X - (hasIcon ? primaryIconSpace : 0)) / 2);
                var ink = highlight ? colors.InteractionText : colors.Text;
                if (hasIcon)
                {
                    var context = new UiControlContext(this);
                    using var clip = context.Clip(face);
                    var iconLeft = rtl ? left + labelSize.X + iconSpace - iconSize : left;
                    primary!.Icon.Paint(context, new(iconLeft, face.Y + (face.Height - iconSize) / 2, iconSize, iconSize), ink, default);
                }
                var location = new UiVector2(left + (hasIcon && !rtl ? primaryIconSpace : 0),
                    face.Y + MathF.Max(0, (face.Height - labelSize.Y) / 2));
                PaintInputRun(label, location, ink, IntersectRect(face, viewport), true);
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
        UiTextEditCommand.TextActions => "##text-actions",
        UiTextEditCommand.ClassifiedPrimary => "##classified-primary",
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
            var paste = SanitizeText(GetClipboardOrThrow().GetText() ?? string.Empty, multiline, buffer);
            return multiline
                ? InsertText(ref buffer, ref text, ref caret, ref selection, paste, maxLength)
                : InsertSingleLineText(ref buffer, ref text, ref caret, ref selection, paste, maxLength, clipboard: true);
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

    private bool InsertSingleLineText(ref UiTextEditBuffer buffer, ref string text, ref int caret,
        ref UiTextSelection selection, string insert, int maxLength, bool reveal = true, bool clipboard = false)
    {
        if (!reveal || !IsHostWindowActive || !buffer.CanRevealInsertion(clipboard))
            return InsertText(ref buffer, ref text, ref caret, ref selection, insert, maxLength);

        var (start, end) = selection.HasSelection ? GetSelectionRange(selection) : (caret, caret);
        var original = buffer.HasInputTransformation ? text : null;
        if (!InsertText(ref buffer, ref text, ref caret, ref selection, insert, maxLength))
            return false;
        if (caret - start == insert.Length)
            buffer.RevealTypedElement(text, start, caret, _state.TimeSeconds, original, end);
        return true;
    }

    private static UiTextEditCommand ShortcutEditCommand(UiKey key) => key switch
    {
        UiKey.X => UiTextEditCommand.Cut,
        UiKey.C => UiTextEditCommand.Copy,
        UiKey.V => UiTextEditCommand.Paste,
        UiKey.A => UiTextEditCommand.SelectAll,
        _ => UiTextEditCommand.None
    };

    private void RunTextProcessingAction(UiTextProcessingAction action, UiTextEditBuffer buffer,
        string text, UiTextSelection selection, bool readOnly, bool password)
    {
        if (!selection.HasSelection)
            return;
        var (start, end) = GetSelectionRange(selection);
        var selectedText = password ? buffer.MaskText(text.AsSpan(start, end - start)) : ClipboardText(buffer, text, start, end, display: true);
        action.Invoke(new(selectedText, readOnly, password));
    }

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
        {
            var pastePending = action == UiTextEditCommand.Paste && !readOnly &&
                _clipboard is IUiDeferredPaste deferred && deferred.RequestPaste(id, selection);
            if (!pastePending)
                changed = RunTextEditCommand(action, buffer, ref text, ref caret, ref selection, maxLength, multiline,
                    display, readOnly, obscured);
        }
        if (action == UiTextEditCommand.Copy)
        {
            caret = Math.Max(selection.Start, selection.End);
            selection = new(caret, caret);
            if (readOnly) ClearTouchTextSelection(id);
        }
        if (action != UiTextEditCommand.SelectAll && _state.TouchTextSelection.Owner == id)
        {
            _state.TouchTextSelection.ToolbarRequested = false;
            _state.TouchTextSelection.Toolbar = null;
        }
        return changed;
    }
}
