namespace Duxel.Core;

/// <summary>Columns resize left and right. Rows resize above and below.</summary>
public enum UiSplitDirection { Columns, Rows }

/// <summary>All distances are logical units. The grip occupies space between the panes.</summary>
public readonly record struct UiSplitterOptions(
    UiSplitDirection Direction, float MinimumFirst = 0, float MinimumSecond = 0,
    float Thickness = 8, float? ResetRatio = null, float KeyboardStep = 8)
{
    internal void Validate()
    {
        if (Direction is not (UiSplitDirection.Columns or UiSplitDirection.Rows))
            throw new ArgumentOutOfRangeException(nameof(Direction));
        if (!float.IsFinite(MinimumFirst) || MinimumFirst < 0)
            throw new ArgumentOutOfRangeException(nameof(MinimumFirst));
        if (!float.IsFinite(MinimumSecond) || MinimumSecond < 0)
            throw new ArgumentOutOfRangeException(nameof(MinimumSecond));
        if (!float.IsFinite(Thickness) || Thickness <= 0)
            throw new ArgumentOutOfRangeException(nameof(Thickness));
        if (ResetRatio is { } ratio && (!float.IsFinite(ratio) || ratio < 0 || ratio > 1))
            throw new ArgumentOutOfRangeException(nameof(ResetRatio));
        if (!float.IsFinite(KeyboardStep) || KeyboardStep <= 0)
            throw new ArgumentOutOfRangeException(nameof(KeyboardStep));
    }
}

/// <summary>Non-overlapping rectangles in screen coordinates, ready for this frame.</summary>
public readonly record struct UiSplitLayout(UiRect First, UiRect Grip, UiRect Second)
{
    /// <summary>Computes a split without drawing or changing the preferred ratio.</summary>
    public static UiSplitLayout Measure(UiRect area, float ratio, UiSplitterOptions options)
    {
        var axis = new UiSplitAxis(area, ratio, options);
        return axis.Layout(axis.Position);
    }
}

internal readonly struct UiSplitAxis
{
    private readonly UiRect _area;
    private readonly float _thickness;
    private readonly bool _columns;
    public readonly float Length, Min, Max, Position;

    public UiSplitAxis(UiRect area, float ratio, UiSplitterOptions options)
    {
        options.Validate();
        if (!float.IsFinite(ratio) || ratio < 0 || ratio > 1)
            throw new ArgumentOutOfRangeException(nameof(ratio));
        if (!float.IsFinite(area.X) || !float.IsFinite(area.Y) || !float.IsFinite(area.X + area.Width)
            || !float.IsFinite(area.Y + area.Height) || area.Width < 0 || area.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(area));
        _area = area;
        _columns = options.Direction == UiSplitDirection.Columns;
        var span = _columns ? area.Width : area.Height;
        _thickness = Math.Min(span, options.Thickness);
        Length = span - _thickness;
        double required = (double)options.MinimumFirst + options.MinimumSecond;
        if (required > Length)
        {
            // Preserve both panes' relative minimums until the host has room again.
            Min = Max = (float)(Length * (options.MinimumFirst / required));
        }
        else
        {
            Min = options.MinimumFirst;
            Max = Math.Max(Min, Length - options.MinimumSecond);
        }
        Position = Clamp(Length * ratio);
    }

    public float Clamp(float value) => Math.Clamp(MathF.Round(value), Min, Max);

    public UiSplitLayout Layout(float position)
    {
        var rest = Length - position;
        var grip = _columns ? _area.X + position : _area.Y + position;
        return _columns
            ? new(_area with { Width = position }, _area with { X = grip, Width = _thickness },
                _area with { X = grip + _thickness, Width = rest })
            : new(_area with { Height = position }, _area with { Y = grip, Height = _thickness },
                _area with { Y = grip + _thickness, Height = rest });
    }
}

public sealed partial class UiImmediateContext
{
    private (string Id, float Offset, UiSplitDirection Direction)? _splitterDrag;

    /// <summary>
    /// Divides an explicit screen rectangle, without advancing the layout cursor.
    /// Keep the first pane's ratio in the caller. Resizing the window never overwrites it.
    /// Use the arrow keys, Home or End while focused. Double-click to restore ResetRatio.
    /// </summary>
    public UiSplitLayout Splitter(string label, UiRect area, ref float ratio, UiSplitterOptions options)
        => Splitter(label, label, area, ref ratio, options);

    internal UiSplitLayout Splitter(string inputId, string label, UiRect area, ref float ratio, UiSplitterOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        var axis = new UiSplitAxis(area, ratio, options);
        var layout = axis.Layout(axis.Position);
        bool columns = options.Direction == UiSplitDirection.Columns;
        if (area.Width == 0 || area.Height == 0) return layout;
        if (axis.Max <= axis.Min)
        {
            PaintSplitter(layout.Grip, columns, false);
            return layout;
        }

        var id = ResolveId(inputId);
        bool owned = _state.ActiveId == id;
        var input = ProcessButton<RangeControlKeys>(inputId, layout.Grip, UiButtonActivation.Press);
        ClaimAccessibilityField(id);
        _lastItemEdited = false;
        float next = axis.Position;
        float pointer = columns ? _mousePosition.X - area.X : _mousePosition.Y - area.Y;
        bool resetting = input.Activated && options.ResetRatio.HasValue && IsMouseDoubleClicked(0);
        if (input.Activated)
        {
            if (resetting && options.ResetRatio is { } reset)
            {
                ratio = reset;
                next = axis.Clamp(axis.Length * reset);
                _splitterDrag = null;
            }
            else _splitterDrag = (id, pointer - next, options.Direction);
        }
        if (_splitterDrag is { } drag && drag.Id == id)
        {
            if (IsControlEnabled && drag.Direction == options.Direction && (input.Held || (owned && _leftMouseReleased)))
                next = axis.Clamp(pointer - drag.Offset);
            if (!input.Held) _splitterDrag = null;
            else
            {
                _state.PointerMoveCoalescing = (id, null);
                _state.AbsolutePointerMoveOwner = id;
            }
        }
        if (input.Focused && IsControlEnabled && IsHostWindowActive)
        {
            foreach (var key in _keyEvents)
            {
                if (!key.IsDown || key.Modifiers != KeyModifiers.None) continue;
                next = key.Key switch
                {
                    UiKey.Home => axis.Min,
                    UiKey.End => axis.Max,
                    UiKey.LeftArrow when columns => Math.Max(axis.Min, next - options.KeyboardStep),
                    UiKey.RightArrow when columns => Math.Min(axis.Max, next + options.KeyboardStep),
                    UiKey.UpArrow when !columns => Math.Max(axis.Min, next - options.KeyboardStep),
                    UiKey.DownArrow when !columns => Math.Min(axis.Max, next + options.KeyboardStep),
                    _ => next
                };
            }
        }
        if (TakeAccessibilityRangeValue(id, layout.Grip, axis.Min, axis.Max) is { } request)
        {
            next = axis.Clamp((float)request.RangeValue!.Value);
            request.Result = UiAccessibilityResult.Success;
        }
        next = axis.Clamp(next);
        if (next != axis.Position)
        {
            if (!resetting)
                ratio = next / axis.Length;
            layout = axis.Layout(next);
            _lastItemEdited = true;
            _requestFrame?.Invoke();
        }
        if (input.Hovered || input.Held)
            SetMouseCursor(columns ? UiMouseCursor.ResizeEW : UiMouseCursor.ResizeNS);
        PaintSplitter(layout.Grip, columns, input.Hovered || input.Held || input.FocusVisible);
        ExposeAccessibility(id, _accessibilityParent, UiAccessibilityRole.Slider, label, layout.Grip, valuePattern: false,
            range: new UiAccessibilityRangeInfo(next, axis.Min, axis.Max, options.KeyboardStep, (axis.Max - axis.Min) / 10)
                { Vertical = !columns });
        return layout;
    }

    private void PaintSplitter(UiRect grip, bool columns, bool active)
    {
        var color = active ? _theme.ForcedColors?.Highlight ?? _theme.CheckMark
            : _theme.ForcedColors?.ButtonText ?? _theme.Separator;
        var thickness = columns ? grip.Width : grip.Height;
        var width = Math.Min(active ? 2 : 1, thickness);
        var length = Math.Min(36, columns ? grip.Height : grip.Width);
        var bar = columns
            ? grip with { X = grip.X + MathF.Floor((grip.Width - width) / 2), Width = width }
            : grip with { Y = grip.Y + MathF.Floor((grip.Height - width) / 2), Height = width };
        var thumb = Math.Min(3, thickness);
        var handle = columns
            ? grip with { X = grip.X + MathF.Floor((thickness - thumb) / 2), Y = grip.Y + (grip.Height - length) / 2, Height = length, Width = thumb }
            : grip with { X = grip.X + (grip.Width - length) / 2, Y = grip.Y + MathF.Floor((thickness - thumb) / 2), Width = length, Height = thumb };
        AddRectFilled(bar, color, _whiteTexture);
        AddRectFilled(handle, active ? color : _theme.ForcedColors?.ButtonText ?? _theme.TextDisabled, _whiteTexture);
    }
}
