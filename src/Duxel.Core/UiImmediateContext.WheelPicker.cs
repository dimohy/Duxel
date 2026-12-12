namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    internal void RenderWheelPicker<T>(UiWheelPicker<T> wheel, string id) where T : struct
    {
        var context = new UiControlContext(this);
        using var typography = context.BeginTypography<UiRegularTypeface, UiFluentType300>();
        var options = wheel.Options;
        var theme = context.Theme;
        var appearance = options.Appearance?.Invoke(theme);
        var presentation = options.Presentation;
        var rowHeight = presentation is null ? MathF.Max(options.RowHeight, typography.LineHeight + 8) : options.RowHeight;
        var itemCount = wheel.ItemCount;
        var centerIndex = itemCount / 2;
        var size = context.ConstrainToLayout(new(options.Width, presentation?.Height ?? rowHeight * options.VisibleRows));
        var origin = AdvanceCursor(size);
        var bounds = new UiRect(origin.X, origin.Y, size.X, size.Y);
        using var clipping = context.Clip(bounds);
        var surface = presentation?.Surface(context, bounds);
        surface?.Paint(context, bounds);
        surface?.PaintBorder(context, bounds);
        using var outline = surface?.ClipContents(context, bounds) ?? default;
        var rowStart = presentation is null ? bounds.Y : bounds.Y + (bounds.Height - rowHeight * itemCount) / 2;
        var inset = presentation is null ? 8 : 0;
        var clickRevision = ViewportClickRevision;
        var interaction = ProcessButton<SpaceControlKeys>(id, bounds, UiButtonActivation.Release);
        var root = ResolveId(id);
        var paging = presentation is null ? null : wheel.Paging;
        var dragId = paging is null ? null : ResolveCachedIdentifier(root, "##wheel-drag", false);
        if (presentation is not null)
        {
            var enabled = CanContinueViewportDrag && IsHostWindowActive && !DirectContactCancelled && VisibleDragViewport(bounds);
            paging!.Update(this, dragId!, presentation, rowHeight, enabled, interaction.Hovered && _leftMousePressed, clickRevision);
        }
        if (interaction.Hovered && _mouseWheel != 0 && IsControlEnabled)
        {
            wheel.WheelRemainder += _mouseWheel;
            var steps = (int)wheel.WheelRemainder;
            wheel.WheelRemainder -= steps;
            _mouseWheel = 0;
            if (steps != 0)
            {
                if (paging is null) wheel.Move(-steps);
                else paging.Jump(-steps);
            }
            _requestFrame?.Invoke();
        }
        if (paging is null && interaction.Held && IsControlEnabled)
        {
            if (_leftMousePressed)
            {
                wheel.LastPointerY = _mousePosition.Y;
                wheel.Dragged = false;
                wheel.DragRemainder = wheel.DragDistance = 0;
            }
            var delta = _mousePosition.Y - wheel.LastPointerY;
            wheel.LastPointerY = _mousePosition.Y;
            wheel.DragDistance += MathF.Abs(delta);
            if (wheel.DragDistance > 6) wheel.Dragged = true;
            wheel.DragRemainder += delta;
            var steps = (int)(wheel.DragRemainder / rowHeight);
            wheel.DragRemainder -= steps * rowHeight;
            if (steps != 0) { wheel.Move(-steps); _requestFrame?.Invoke(); }
        }
        if (interaction.Focused && IsControlEnabled && _popupTierDepth >= _blockingKeyboardTier)
            foreach (var key in _keyEvents)
            {
                if (!key.IsDown || key.Modifiers != 0) continue;
                var step = key.Key switch { UiKey.UpArrow => -1, UiKey.DownArrow => 1, UiKey.PageUp => -5, UiKey.PageDown => 5, _ => 0 };
                if (step != 0)
                {
                    if (paging is null) wheel.Move(step);
                    else paging.Step(this, step, rowHeight);
                    _requestFrame?.Invoke();
                }
                if (key.Key == UiKey.Enter) wheel.Choose(wheel.Value.Value);
            }
        if (interaction.Activated)
        {
            if (_leftMouseReleased && (paging is not null || !wheel.Dragged))
            {
                var row = (int)MathF.Floor((_mousePosition.Y - rowStart + (paging?.Offset ?? 0)) / rowHeight);
                if (row >= 0 && row < itemCount && wheel.Items[row].Value is { } date)
                {
                    if (paging is null) wheel.Choose(date);
                    else paging.Step(this, row - centerIndex, rowHeight);
                }
            }
            else if (!_leftMouseReleased) wheel.Choose(wheel.Value.Value);
        }
        if (presentation is not null && surface is { } wheelSurface)
        {
            var dragged = paging!.IsDragging;
            var external = wheel.ObserveInteraction(this, interaction,
                CanContinueViewportDrag && VisibleDragViewport(bounds), dragged);
            presentation.PaintIndication(context, bounds, wheelSurface, interaction, external, dragged);
        }
        UiAccessibilityRangeInfo? range = null;
        string? stateDescription = null;
        if (paging is not null && wheel.NumericSequence is { } numbers && _accessibility is not null)
        {
            if (TakeAccessibilityRangeValue(root, bounds, numbers.Minimum, numbers.Maximum) is { } request)
            {
                var next = (int)Math.Floor(request.RangeValue!.Value + .5);
                request.Result = paging.Seek(this, dragId!, numbers.FromNumber(next), rowHeight, animate: true)
                    ? UiAccessibilityResult.Success : UiAccessibilityResult.InvalidOperation;
            }
            var target = paging.TargetValue(rowHeight);
            var number = numbers.Number(target);
            range = new(number, numbers.Minimum, numbers.Maximum, 1, Math.Min(5L, (long)numbers.Maximum - numbers.Minimum)) { Vertical = true };
            stateDescription = wheel.ItemAccessibleName?.Invoke(target) ?? wheel.FormatValue(target);
        }
        ExposeAccessibility(root, _accessibilityParent, UiAccessibilityRole.ListBox, options.Label, bounds,
            value: stateDescription, focusable: false, valuePattern: false, literalLabel: true, range: range);
        _accessibility?.SetListContainer(root, false);
        var owner = _accessibilityWidget;
        _accessibilityWidget = null;
        try
        {
            rowStart -= paging?.Offset ?? 0;
            var items = wheel.Items;
            for (var index = 0; index < items.Length; index++)
            {
                var item = items[index];
                if (item.Value is not { } date) continue;
                var row = new UiRect(bounds.X + inset, rowStart + index * rowHeight, MathF.Max(0, bounds.Width - 2 * inset), rowHeight);
                var cell = ResolveCachedIdentifier(root, item.Key!, false);
                var clip = IntersectRect(CurrentClipRect, row);
                if (paging is not null && (clip.Height <= 0 || clip.Width <= 0))
                    continue;
                if (_accessibility is { } tree)
                    foreach (var action in (ReadOnlySpan<UiAccessibilityAction>)[UiAccessibilityAction.Invoke, UiAccessibilityAction.Select, UiAccessibilityAction.Focus])
                        if (tree.Take(cell, action) is { } request)
                        {
                            request.Result = RadioAccessibilityAvailability(true, clip);
                            if (request.Result != UiAccessibilityResult.Success) continue;
                            if (action == UiAccessibilityAction.Focus)
                            {
                                wheel.MoveTo(date);
                                ApplyAccessibilityFocus(root, clip, request);
                            }
                            else wheel.Choose(date);
                            _requestFrame?.Invoke();
                        }
                var name = wheel.ItemAccessibleName?.Invoke(date) ?? item.Label!;
                ExposeAccessibility(cell, root, UiAccessibilityRole.Option, name, row,
                    focusable : true, valuePattern : false, literalLabel : true, hint: wheel.ItemAccessibleDescription?.Invoke(date));
                _accessibility?.SetListItem(cell, index == centerIndex, interaction.Focused && index == centerIndex, true);
                if (index == centerIndex)
                {
                    if (presentation is null)
                        context.Frame(row, appearance?.SelectedSurface ?? theme.FrameBgActive, default, appearance?.Radius ?? 4, 0);
                    if (interaction.Focused) (_accessibilityFocusOwner, _accessibilityFocusTarget) = (root, cell);
                    if (interaction.FocusVisible && presentation is null) context.FocusOutline(row, appearance?.Radius ?? 4);
                }
                if (presentation is not null)
                {
                    if (!wheel.RenderCustomWheelItem(context, date, cell, row, bounds, index == centerIndex))
                        presentation.PaintItem(context, row, cell, item.Label!, index == centerIndex);
                }
                else
                {
                    var ink = index == centerIndex ? appearance?.SelectedText ?? theme.Text : appearance?.Text ?? theme.Text;
                    context.TypographyButtonText(item.Label!, row, context.MeasureText(item.Label!),
                        ApplyAlpha(ink, 1 - MathF.Abs(index - centerIndex) / (centerIndex + 2f)));
                }
            }
        }
        finally { _accessibilityWidget = owner; }
        _lastItemPos = origin;
        _lastItemSize = size;
        _lastItemId = root;
    }
}
