namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    public bool RadioGroup<TBehavior, TPresentation>(string label, UiRadioGroupContent<TPresentation> content, ref string? value, float width = 0)
        where TBehavior : IUiRadioGroupBehavior where TPresentation : IUiRadioGroupPresentation =>
        RadioGroup<TBehavior, TPresentation>(label, label, content, ref value, width);

    public bool RadioGroup<TBehavior, TPresentation>(string label, UiRadioGroupContent<TPresentation> content, ref string? value, float width, bool constrainLayout)
        where TBehavior : IUiRadioGroupBehavior where TPresentation : IUiRadioGroupPresentation =>
        RadioGroup<TBehavior, TPresentation>(label, label, content, ref value, width, constrainLayout);

    internal bool RadioGroup<TBehavior, TPresentation>(string id, string label, UiRadioGroupContent<TPresentation> content, ref string? value, float width,
        bool constrainLayout = false, UiControlWidget? paintOwner = null)
        where TBehavior : IUiRadioGroupBehavior where TPresentation : IUiRadioGroupPresentation
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!float.IsFinite(width) || width < 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        var items = content.Items;
        var context = new UiControlContext(this) { PaintOwner = paintOwner };
        using var typography = TPresentation.BeginText(context);
        var key = CurrentControlTextLayoutKey;
        var cacheable = CanRetainControlTextLayout;
        var measuredWidth = width > 0 ? width : MathF.Max(1, GetContentRegionAvail().X);
        if (constrainLayout)
            measuredWidth = ConstrainLayoutWidth(measuredWidth);
        content.Measure(this, context, GetDisplayLabel(label), measuredWidth, key, cacheable);
        try
        {
            var layoutRoot = content.ResolveLayout(context, constrainLayout);
            var position = AdvanceCursor(layoutRoot.Size);
            var bounds = new UiRect(position.X, position.Y, layoutRoot.Size.X, layoutRoot.Size.Y);
            var interaction = TBehavior.Process(context, id, bounds, items, content.Layouts, value, content.Input);
            interaction = ApplyRadioAccessibility(id, label, bounds, content, interaction);
            value = content.Input.Value;
            TPresentation.PaintLabel(context, layoutRoot, bounds);
            if (TPresentation.HasSelectionUnderlay && value is not null)
                for (var i = 0; i < items.Length; i++)
                    if (items[i].Value == value)
                    {
                        TPresentation.PaintSelectionUnderlay(context, layoutRoot, bounds, content.Layouts[i]);
                        break;
                    }
            for (var i = 0; i < items.Length; i++)
            {
                var layout = content.Layouts[i];
                layout = layout with
                {
                    Index = i,
                    Bounds = layout.Bounds with
                    {
                        X = layout.Bounds.X + bounds.X,
                        Y = layout.Bounds.Y + bounds.Y
                    }
                };
                BeginDisabled(!items[i].Enabled);
                try
                {
                    TPresentation.PaintOption(context, layout, string.Equals(items[i].Value, value, StringComparison.Ordinal),
                        new(false, i == interaction.HoveredIndex, i == interaction.HeldIndex)
                        {
                            Focused = interaction.Control.Focused && i == interaction.FocusedIndex,
                            FocusVisible = interaction.Control.FocusVisible && i == interaction.FocusedIndex
                        });
                }
                finally { EndDisabled(); }
            }
            return content.Input.Changes.Length != 0;
        }
        finally { content.EndFrame(); }
    }

    internal UiRadioGroupInteraction ProcessRadioGroup(string id, UiRect bounds, ReadOnlySpan<UiRadioOption> items,
        ReadOnlySpan<UiRadioOptionLayout> layouts, string? selected, UiRadioGroupInputState state, UiButtonActivation activation,
        bool rightToLeft = false, bool suppressPointerActivation = false, Func<UiVector2, UiVector2, int, int>? dragHitTest = null,
        bool dragSelectionActive = true, bool explicitKeyboardSelection = false, int gridColumns = 0, UiScrollAxis? dragAxis = null,
        bool commitDragOnRelease = false)
    {
        EnsureNotMeasuring();
        state.Begin(selected);
        // A touch press is provisional. Let the viewport take a perpendicular swipe.
        bool touchAxis = IsTouchContact && dragHitTest is not null && dragAxis.HasValue;
        // Some segmented controls preview a drag while keeping the current
        // selection until drop. Keep immediate drag selection for existing callers.
        bool preview = commitDragOnRelease && dragHitTest is not null && dragAxis.HasValue;
        if (touchAxis || preview)
            activation = UiButtonActivation.Release;
        var spaceActive = _spacePressOwner == ResolveId(id) && !_spaceCanceled;
        var first = -1;
        for (var i = 0; i < items.Length; i++)
            if (items[i].Enabled)
            {
                first = i;
                break;
            }
        BeginDisabled(first < 0);
        UiButtonInteraction control;
        try
        {
            control = ProcessButton<SpaceControlKeys>(id, bounds, activation);
        }
        finally { EndDisabled(); }
        if (!IsControlEnabled || first < 0)
        {
            state.DragOrigin = null;
            state.PressedValue = null;
            return new(control, -1, -1, -1);
        }
        var focused = first;
        var hit = -1;
        for (var i = 0; i < items.Length; i++)
        {
            if (!items[i].Enabled)
                continue;
            if (string.Equals(items[i].Value, selected, StringComparison.Ordinal))
                focused = i;
            if (!control.Hovered || dragHitTest is not null)
                continue;
            var rect = layouts[i].Bounds;
            var clip = IntersectRect(CurrentClipRect, new(bounds.X + rect.X, bounds.Y + rect.Y, rect.Width, rect.Height));
            if (_mousePosition.X >= clip.X && _mousePosition.X < clip.X + clip.Width && _mousePosition.Y >= clip.Y && _mousePosition.Y < clip.Y + clip.Height)
                hit = i;
        }
        bool releasedCapture = preview && _leftMouseReleased && state.PressedValue is not null && !DirectContactCancelled;
        if (dragHitTest is not null && (control.Hovered || control.Held || releasedCapture))
        {
            var mapped = dragHitTest(new(_mousePosition.X - bounds.X, _mousePosition.Y - bounds.Y), new(bounds.Width, bounds.Height), items.Length);
            if ((uint)mapped < (uint)items.Length && items[mapped].Enabled)
                hit = mapped;
        }
        if (control.Focused && state.AccessibilityFocusedValue is { } accessibilityFocus)
            for (var i = 0; i < items.Length; i++)
                if (items[i].Enabled && items[i].Value == accessibilityFocus)
                {
                    focused = i;
                    break;
                }
        if (!control.Focused || _leftMousePressed)
            state.AccessibilityFocusedValue = null;
        if (_leftMousePressed)
            state.PressedValue = hit < 0 ? null : items[hit].Value;
        bool dropped = false;
        if (touchAxis || preview)
        {
            if (_leftMousePressed)
                state.DragOrigin = ScreenDragPointer;
            if (DirectContactCancelled || !control.Held && !control.Activated && !releasedCapture)
                state.PressedValue = null;
            if (state.DragOrigin is { } origin && state.PressedValue is not null)
            {
                var pointer = ScreenDragPointer;
                var delta = new UiVector2(pointer.X - origin.X, pointer.Y - origin.Y);
                if (!IsTouchContact && Math.Abs(dragAxis == UiScrollAxis.Vertical ? delta.Y : delta.X) >= 4)
                    state.DragOrigin = null;
                else if (IsTouchContact && UiAxisDragTracker.Intent(delta) is { } intent)
                {
                    state.DragOrigin = null;
                    if (intent != dragAxis)
                        state.PressedValue = null;
                }
            }
            dragSelectionActive &= state.DragOrigin is null && state.PressedValue is not null;
            dropped = releasedCapture && dragSelectionActive;
            if (_leftMouseReleased && dragSelectionActive && hit >= 0)
                state.PressedValue = items[hit].Value;
        }
        else
            state.DragOrigin = null;
        var pointerActivation = activation == UiButtonActivation.Press ? _leftMousePressed : _leftMouseReleased;
        if (!suppressPointerActivation && (control.Activated || dropped) && pointerActivation && hit >= 0 && state.PressedValue == items[hit].Value)
        {
            state.Select(items[hit].Value);
            focused = hit;
            state.ActivatedIndex = hit;
        }
        if (!preview && dragHitTest is not null && dragSelectionActive && !suppressPointerActivation && control.Held && _leftMouseDown && hit >= 0)
        {
            state.Select(items[hit].Value);
            state.PressedValue = items[hit].Value;
            focused = hit;
        }
        if (control.Focused)
        {
            foreach (var key in _keyEvents)
            {
                if ((key.Modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Super)) != 0)
                    continue;
                if (key.Key == UiKey.Escape && key.IsDown)
                {
                    spaceActive = false;
                    state.PressedValue = null;
                    if (_state.ActiveId == _lastItemId)
                        _state.ActiveId = null;
                }
                if (key.Key == UiKey.Space)
                {
                    if (key.IsDown)
                        spaceActive = !_spaceCanceled;
                    else
                    {
                        if (spaceActive && control.Activated)
                        {
                            state.Select(items[focused].Value);
                            state.ActivatedIndex = focused;
                            state.ActivatedWithKeyboard = true;
                        }
                        spaceActive = false;
                    }
                }
                if (!key.IsDown)
                    continue;
                if (explicitKeyboardSelection && key.Key == UiKey.Enter && !key.IsRepeat)
                {
                    state.Select(items[focused].Value);
                    state.ActivatedIndex = focused;
                    state.ActivatedWithKeyboard = true;
                }
                var direction = key.Key is UiKey.LeftArrow or UiKey.UpArrow ? -1 : key.Key is UiKey.RightArrow or UiKey.DownArrow ? 1 : 0;
                if (rightToLeft && key.Key is UiKey.LeftArrow or UiKey.RightArrow)
                    direction = -direction;
                // A pointer click may have focused the group with a hidden ring.
                // Show the ring on the first keyboard traversal, including this frame.
                if (direction != 0 || gridColumns > 0 && key.Key is UiKey.Home or UiKey.End)
                {
                    _state.NavCursorVisible = true;
                    control = control with { FocusVisible = true };
                }
                if (gridColumns > 0 && key.Key is UiKey.Home or UiKey.End)
                {
                    focused = key.Key == UiKey.Home ? first : items.Length - 1;
                    while (!items[focused].Enabled) focused--;
                    state.AccessibilityFocusedValue = items[focused].Value;
                    continue;
                }
                if (direction == 0)
                    continue;
                if (gridColumns > 0 && key.Key is UiKey.UpArrow or UiKey.DownArrow)
                {
                    // Keep the column through a short last row. A column with no other
                    // enabled cell must terminate without moving or selecting a neighbour.
                    var column = focused % gridColumns;
                    var count = 1 + (items.Length - 1 - column) / gridColumns;
                    var row = focused / gridColumns;
                    do
                    {
                        row = (row + direction + count) % count;
                        focused = row * gridColumns + column;
                    } while (!items[focused].Enabled);
                }
                else
                {
                    do
                    {
                        focused = (focused + direction + items.Length) % items.Length;
                    } while (!items[focused].Enabled);
                }
                if (explicitKeyboardSelection)
                    state.AccessibilityFocusedValue = items[focused].Value;
                else
                    state.Select(items[focused].Value);
            }
        }
        var held = control.Held && hit >= 0 && state.PressedValue == items[hit].Value ? hit : -1;
        if (control.Focused && spaceActive)
            state.KeyboardHeldIndex = focused;
        if (!_leftMouseDown)
        {
            state.PressedValue = null;
            state.DragOrigin = null;
        }
        _lastItemEdited = state.Changes.Length != 0;
        _lastItemToggledSelection = _lastItemEdited;
        if (control.Focused && state.AccessibilityFocusedValue is not null)
            state.AccessibilityFocusedValue = items[focused].Value;
        if (_lastItemEdited)
            _requestFrame?.Invoke();
        return new(control, hit, held, focused);
    }
}
