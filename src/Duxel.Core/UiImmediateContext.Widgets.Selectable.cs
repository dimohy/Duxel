namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    public bool Selectable(string label, ref bool selected)
    {
        var pressed = Selectable(label, selected);
        if (pressed)
        {
            selected = !selected;
            _lastItemToggledSelection = true;
        }

        return pressed;
    }

    public bool Selectable(string label, ref bool selected, UiVector2 size)
    {
        var pressed = Selectable(label, selected, size);
        if (pressed)
        {
            selected = !selected;
            _lastItemToggledSelection = true;
        }

        return pressed;
    }

    public bool Selectable(string label, ref bool selected, UiSelectableFlags flags, UiVector2 size)
    {
        _ = flags;
        return Selectable(label, ref selected, size);
    }

    public bool Selectable(string label, bool selected)
    {
        label ??= "Selectable";

        var textSize = MeasureTextInternal(label, _textSettings, _lineHeight);
        var frameHeight = GetFrameHeight();
        var height = MathF.Max(textSize.Y, frameHeight);
        var width = textSize.X + (ButtonPaddingX * 2f);
        var size = new UiVector2(width, height);
        var cursor = AdvanceCursor(size);

        UiRect rect;
        if (_comboStack.Count > 0)
        {
            var comboRect = _comboStack.Peek();
            rect = new UiRect(comboRect.X, cursor.Y, comboRect.Width, size.Y);
        }
        else if (_listBoxStack.Count > 0)
        {
            var listRect = _listBoxStack.Peek().Rect;
            rect = new UiRect(listRect.X, cursor.Y, listRect.Width - ScrollbarSize, size.Y);
        }
        else
        {
            rect = new UiRect(cursor.X, cursor.Y, size.X, size.Y);
        }

        var pressed = ButtonBehavior(label, rect, out var hovered, out _);

        if (selected)
        {
            AddRectFilled(rect, _theme.SelectableBgActive, _whiteTexture);
        }
        else if (hovered)
        {
            AddRectFilled(rect, _theme.SelectableBgHovered, _whiteTexture);
        }

        var textPos = new UiVector2(rect.X + ButtonPaddingX, ControlTextY(label, rect.Y + rect.Height * .5f));
        AddTextInternal(_builder,

            label,
            textPos,
            _theme.SelectableText,
            CurrentClipRect,
            _textSettings,
            _lineHeight
        );

        if (pressed && _comboStack.Count > 0)
        {
            _state.OpenComboId = null;
        }

        return pressed;
    }

    public bool Selectable(string label, bool selected, UiVector2 size)
    {
        label ??= "Selectable";

        var textSize = MeasureTextInternal(label, _textSettings, _lineHeight);
        var frameHeight = GetFrameHeight();
        var height = size.Y > 0f ? size.Y : MathF.Max(textSize.Y, frameHeight);
        var width = size.X > 0f ? size.X : textSize.X + (ButtonPaddingX * 2f);
        var finalSize = new UiVector2(width, height);
        var cursor = AdvanceCursor(finalSize);
        var rect = new UiRect(cursor.X, cursor.Y, finalSize.X, finalSize.Y);

        var pressed = ButtonBehavior(label, rect, out var hovered, out _);

        if (selected)
        {
            AddRectFilled(rect, _theme.SelectableBgActive, _whiteTexture);
        }
        else if (hovered)
        {
            AddRectFilled(rect, _theme.SelectableBgHovered, _whiteTexture);
        }

        var textPos = new UiVector2(rect.X + ButtonPaddingX, ControlTextY(label, rect.Y + rect.Height * .5f));
        AddTextInternal(_builder,

            label,
            textPos,
            _theme.SelectableText,
            CurrentClipRect,
            _textSettings,
            _lineHeight
        );

        if (pressed && _comboStack.Count > 0)
        {
            _state.OpenComboId = null;
        }

        return pressed;
    }

    public bool Selectable(string label, bool selected, UiSelectableFlags flags, UiVector2 size)
    {
        _ = flags;
        return Selectable(label, selected, size);
    }
}

