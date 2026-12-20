namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    public bool SliderFloat(string label, ref float value, float min, float max)
    {
        return SliderFloat(label, ref value, min, max, 0f, "0.00");
    }

    public bool SliderInt(string label, ref int value, int min, int max)
    {
        var floatValue = (float)value;
        var changed = SliderFloat(label, ref floatValue, min, max, 1f, "0", integer: true);
        var next = Math.Clamp((int)MathF.Round(floatValue), min, max);
        if (next != value)
        {
            value = next;
            changed = true;
        }

        return changed;
    }

    public bool SliderFloat2(string label, ref float x, ref float y, float min, float max)
    {
        label ??= "SliderFloat2";

        BeginNumericRow();
        var changedX = SliderFloat($"{label} X", ref x, min, max);
        var changedY = SliderFloat($"{label} Y", ref y, min, max);
        EndRow();

        return changedX || changedY;
    }

    public bool SliderFloat3(string label, ref float x, ref float y, ref float z, float min, float max)
    {
        label ??= "SliderFloat3";

        BeginNumericRow();
        var changedX = SliderFloat($"{label} X", ref x, min, max);
        var changedY = SliderFloat($"{label} Y", ref y, min, max);
        var changedZ = SliderFloat($"{label} Z", ref z, min, max);
        EndRow();

        return changedX || changedY || changedZ;
    }

    public bool SliderFloat4(string label, ref float x, ref float y, ref float z, ref float w, float min, float max)
    {
        label ??= "SliderFloat4";

        BeginNumericRow();
        var changedX = SliderFloat($"{label} X", ref x, min, max);
        var changedY = SliderFloat($"{label} Y", ref y, min, max);
        var changedZ = SliderFloat($"{label} Z", ref z, min, max);
        var changedW = SliderFloat($"{label} W", ref w, min, max);
        EndRow();

        return changedX || changedY || changedZ || changedW;
    }

    public bool SliderScalar(string label, ref float value, float min, float max, float step = 0f, string format = "0.00")
    {
        return SliderFloat(label, ref value, min, max, step, format);
    }

    public bool SliderScalar(string label, ref int value, int min, int max)
    {
        return SliderInt(label, ref value, min, max);
    }

    public bool SliderScalar(string label, ref double value, double min, double max, double step = 0d, string format = "0.00")
    {
        var floatValue = (float)value;
        var changed = SliderFloat(label, ref floatValue, (float)min, (float)max, (float)step, format);
        var next = Math.Clamp((double)floatValue, min, max);
        if (!double.IsNaN(next) && !double.IsInfinity(next) && Math.Abs(next - value) > double.Epsilon)
        {
            value = next;
            changed = true;
        }

        return changed;
    }

    public bool SliderInt2(string label, ref int x, ref int y, int min, int max)
    {
        label ??= "SliderInt2";

        BeginNumericRow();
        var changedX = SliderInt($"{label} X", ref x, min, max);
        var changedY = SliderInt($"{label} Y", ref y, min, max);
        EndRow();

        return changedX || changedY;
    }

    public bool SliderInt3(string label, ref int x, ref int y, ref int z, int min, int max)
    {
        label ??= "SliderInt3";

        BeginNumericRow();
        var changedX = SliderInt($"{label} X", ref x, min, max);
        var changedY = SliderInt($"{label} Y", ref y, min, max);
        var changedZ = SliderInt($"{label} Z", ref z, min, max);
        EndRow();

        return changedX || changedY || changedZ;
    }

    public bool SliderInt4(string label, ref int x, ref int y, ref int z, ref int w, int min, int max)
    {
        label ??= "SliderInt4";

        BeginNumericRow();
        var changedX = SliderInt($"{label} X", ref x, min, max);
        var changedY = SliderInt($"{label} Y", ref y, min, max);
        var changedZ = SliderInt($"{label} Z", ref z, min, max);
        var changedW = SliderInt($"{label} W", ref w, min, max);
        EndRow();

        return changedX || changedY || changedZ || changedW;
    }

    public bool SliderScalarN(string label, float[] values, float min, float max, float step = 0f, string format = "0.00")
    {
        label ??= "SliderScalarN";
        format ??= "0.00";
        ArgumentNullException.ThrowIfNull(values);

        BeginNumericRow();
        var changed = false;
        for (var i = 0; i < values.Length; i++)
        {
            changed |= SliderFloat($"{label} {i}", ref values[i], min, max, step, format);
        }
        EndRow();

        return changed;
    }

    public bool SliderScalarN(string label, int[] values, int min, int max)
    {
        label ??= "SliderScalarN";
        ArgumentNullException.ThrowIfNull(values);

        BeginNumericRow();
        var changed = false;
        for (var i = 0; i < values.Length; i++)
        {
            changed |= SliderInt($"{label} {i}", ref values[i], min, max);
        }
        EndRow();

        return changed;
    }

    public bool SliderScalarN(string label, double[] values, double min, double max, double step = 0d, string format = "0.00")
    {
        label ??= "SliderScalarN";
        format ??= "0.00";
        ArgumentNullException.ThrowIfNull(values);

        BeginNumericRow();
        var changed = false;
        for (var i = 0; i < values.Length; i++)
        {
            var value = values[i];
            changed |= SliderScalar($"{label} {i}", ref value, min, max, step, format);
            values[i] = value;
        }
        EndRow();

        return changed;
    }

    public bool SliderAngle(string label, ref float radians, float minDegrees = -360f, float maxDegrees = 360f, string format = "0.0")
    {
        var degrees = radians * (180f / MathF.PI);
        var changed = SliderFloat(label, ref degrees, minDegrees, maxDegrees, 0f, format);
        if (changed)
        {
            radians = degrees * (MathF.PI / 180f);
        }

        return changed;
    }

    public bool VSliderFloat(string label, UiVector2 size, ref float value, float min, float max, string format = "0.00")
        => VSliderFloat(label, size, ref value, min, max, format, integer: false);

    private bool VSliderFloat(string label, UiVector2 size, ref float value, float min, float max, string format, bool integer)
    {
        label ??= "VSlider";
        format ??= "0.00";
        if (max <= min)
        {
            throw new ArgumentOutOfRangeException(nameof(max), "Max must be greater than min.");
        }

        var skin = _controlSkins.Slider;
        var frame = MathF.Max(GetFrameHeight(), skin.MinimumHeight);
        var width = size.X > 0f ? size.X : frame;
        var height = size.Y > 0f ? size.Y : frame * 4f;
        var cursor = AdvanceCursor(new UiVector2(width, height));
        var rect = new UiRect(cursor.X, cursor.Y, width, height);

        var id = ResolveId(label);
        ClaimAccessibilityField(id);
        var hovered = ItemHoverable(id, rect);
        if (hovered && _leftMousePressed)
        {
            _state.ActiveId = id;
        }

        var active = _state.ActiveId == id;
        if (!_leftMouseDown && active)
        {
            _state.ActiveId = null;
            active = false;
        }

        var normalized = Math.Clamp((value - min) / (max - min), 0f, 1f);
        var changed = false;
        if (active && _leftMouseDown && rect.Height > 0)
        {
            var t = 1 - LegacySliderPointerFraction(_mousePosition.Y, rect.Y, rect.Height);
            var newValue = LegacySliderPointerValue(min, max, t);
            if (MathF.Abs(newValue - value) > float.Epsilon)
            {
                value = newValue;
                normalized = t;
                changed = true;
            }
        }

        if (ApplyLegacyAccessibilityRangeValue(id, rect, min, max, integer, ref value))
        {
            changed = true;
            normalized = Math.Clamp((value - min) / (max - min), 0f, 1f);
        }
        ExposeLegacySlider(id, GetDisplayLabel(label), rect, value, min, max, integer ? 1 : 0, vertical: true, integer);

        var backColor = hovered || active ? _theme.SliderBgHovered : _theme.SliderBg;
        var barWidth = skin.TrackHeight ?? MathF.Max(6f, rect.Width * 0.35f);
        var grabWidth = skin.HandleHeight ?? barWidth + 4f;
        var readout = MathF.Min(skin.ValueWidth, rect.Width - MathF.Max(barWidth, grabWidth) - 6);
        if (readout < frame) readout = 0;
        var barX = rect.X + (rect.Width - readout - barWidth) * 0.5f;
        var barRect = new UiRect(barX, rect.Y, barWidth, rect.Height);
        AddRectFilledRounded(barRect, backColor, _whiteTexture, skin.TrackCornerRadius ?? 0);

        var fillHeight = barRect.Height * normalized;
        var fillRect = new UiRect(barRect.X, barRect.Y + (barRect.Height - fillHeight), barRect.Width, fillHeight);
        AddRectFilledRounded(fillRect, _theme.SliderGrabActive, _whiteTexture, skin.TrackCornerRadius ?? 0);

        var grabHeight = (active ? skin.PressedHandleWidth ?? skin.HandleWidth : skin.HandleWidth)
            ?? MathF.Max(12f, barRect.Width + 6f);
        grabHeight = MathF.Min(grabHeight, barRect.Height);
        var grabY = barRect.Y + (barRect.Height - fillHeight) - grabHeight * 0.5f;
        var grabRect = new UiRect(barRect.X + (barRect.Width - grabWidth) / 2,
            Math.Clamp(grabY, barRect.Y, barRect.Y + barRect.Height - grabHeight), grabWidth, grabHeight);
        AddRectFilledRounded(grabRect, active ? _theme.SliderGrabActive : _theme.SliderGrab, _whiteTexture, skin.HandleCornerRadius ?? 0);

        var valueText = value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
        var valueSize = MeasureTextInternal(valueText, _textSettings, _lineHeight);
        var valueY = ControlTextY(valueText, rect.Y + rect.Height * .5f);
        if (readout > 0)
        {
            var box = new UiRect(rect.X + rect.Width - readout, rect.Y, readout, rect.Height);
            AddTextInternal(_builder, valueText, new(box.X + (readout - valueSize.X) * .5f, valueY),
                _theme.SliderText, IntersectRect(CurrentClipRect, box), _textSettings, _lineHeight);
            return changed;
        }
        var valuePos = new UiVector2(rect.X + (rect.Width - valueSize.X) * 0.5f, valueY);
        var parentClip = CurrentClipRect;
        var grabTop = grabRect.Y;
        var grabBottom = grabRect.Y + grabRect.Height;
        var sliderTop = rect.Y;
        var sliderBottom = rect.Y + rect.Height;
        var grabColor = active ? _theme.SliderGrabActive : _theme.SliderGrab;
        var invertedGrab = new UiColor((grabColor.Rgba & 0xFF000000) | (~grabColor.Rgba & 0x00FFFFFF));
        var invertedFill = new UiColor((_theme.SliderGrabActive.Rgba & 0xFF000000) | (~_theme.SliderGrabActive.Rgba & 0x00FFFFFF));

        // Zone 1: Above grab handle (background)
        if (grabTop > sliderTop)
        {
            var zone1Clip = IntersectRect(parentClip, new UiRect(rect.X, sliderTop, rect.Width, grabTop - sliderTop));
            AddTextInternal(_builder, valueText, valuePos, _theme.SliderText, zone1Clip, _textSettings, _lineHeight);
        }

        // Zone 2: Grab handle area
        {
            var zone2Clip = IntersectRect(parentClip, new UiRect(rect.X, grabTop, rect.Width, grabBottom - grabTop));
            AddTextInternal(_builder, valueText, valuePos, invertedGrab, zone2Clip, _textSettings, _lineHeight);
        }

        // Zone 3: Below grab handle (fill area)
        if (grabBottom < sliderBottom)
        {
            var zone3Clip = IntersectRect(parentClip, new UiRect(rect.X, grabBottom, rect.Width, sliderBottom - grabBottom));
            AddTextInternal(_builder, valueText, valuePos, invertedFill, zone3Clip, _textSettings, _lineHeight);
        }

        return changed;
    }

    public bool VSliderScalar(string label, UiVector2 size, ref float value, float min, float max, string format = "0.###")
    {
        return VSliderFloat(label, size, ref value, min, max, format);
    }

    public bool VSliderInt(string label, UiVector2 size, ref int value, int min, int max)
    {
        var floatValue = (float)value;
        var changed = VSliderFloat(label, size, ref floatValue, min, max, "0", integer: true);
        var next = Math.Clamp((int)MathF.Round(floatValue), min, max);
        if (next != value)
        {
            value = next;
            changed = true;
        }

        return changed;
    }

    public bool VSliderScalar(string label, UiVector2 size, ref int value, int min, int max)
    {
        return VSliderInt(label, size, ref value, min, max);
    }

    public bool SliderFloat(string label, ref float value, float min, float max, float step, string format)
        => SliderFloat(label, ref value, min, max, step, format, integer: false);

    private bool SliderFloat(string label, ref float value, float min, float max, float step, string format, bool integer)
    {
        label ??= "Slider";
        format ??= "0.00";
        if (max <= min)
        {
            throw new ArgumentOutOfRangeException(nameof(max), "Max must be greater than min.");
        }

        var id = ResolveId(label);
        ClaimAccessibilityField(id);
        var displayLabel = GetDisplayLabel(label);
        var textSize = string.IsNullOrEmpty(displayLabel)
            ? default
            : MeasureTextInternal(displayLabel, _textSettings, _lineHeight);
        var skin = _controlSkins.Slider;
        var frameHeight = MathF.Max(GetFrameHeight(), skin.MinimumHeight);
        var height = MathF.Max(textSize.Y, frameHeight);
        var sliderWidth = ResolveItemWidth(SliderWidth);
        var labelWidth = string.IsNullOrEmpty(displayLabel) ? 0f : textSize.X + ItemSpacingX;
        var totalSize = new UiVector2(labelWidth + sliderWidth, height);
        var cursor = AdvanceCursor(totalSize);

        if (!string.IsNullOrEmpty(displayLabel))
        {
            var labelPos = new UiVector2(cursor.X, ControlTextY(displayLabel, cursor.Y + height * .5f));
            AddTextInternal(_builder,

                displayLabel,
                labelPos,
                _theme.SliderText,
                CurrentClipRect,
                _textSettings,
                _lineHeight
            );
        }

        var sliderX = cursor.X + labelWidth;
        // Keep the numeric readout clear of the handle without changing the total layout width.
        float readoutWidth = Math.Clamp(skin.ValueWidth, 0, Math.Max(0, sliderWidth * .5f));
        var sliderRect = new UiRect(sliderX, cursor.Y + (height - frameHeight) * 0.5f, sliderWidth - readoutWidth, frameHeight);
        var hovered = ItemHoverable(id, sliderRect);

        if (hovered && _leftMousePressed)
        {
            _state.ActiveId = id;
        }

        var active = _state.ActiveId == id;
        if (!_leftMouseDown && active)
        {
            _state.ActiveId = null;
            active = false;
        }

        var normalized = Math.Clamp((value - min) / (max - min), 0f, 1f);
        var changed = false;
        if (active && _leftMouseDown && sliderRect.Width > 0)
        {
            var t = LegacySliderPointerFraction(_mousePosition.X, sliderRect.X, sliderRect.Width);
            var newValue = LegacySliderPointerValue(min, max, t);
            if (MathF.Abs(newValue - value) > float.Epsilon)
            {
                value = newValue;
                normalized = t;
                changed = true;
            }
        }

        if (active && step > 0f)
        {
            foreach (var keyEvent in _keyEvents)
            {
                if (!keyEvent.IsDown)
                {
                    continue;
                }

                if (_state.KeyRepeatSource == UiKeyRepeatSource.Engine && IsRepeatableKey(keyEvent.Key) && !_state.HasRepeatTime(keyEvent.Key))
                {
                    _state.SetRepeatTime(keyEvent.Key, _state.InputTimeSeconds + _keyRepeatDelaySeconds);
                }

                if (keyEvent.Key == UiKey.LeftArrow)
                {
                    value = MathF.Max(min, value - step);
                    changed = true;
                }
                else if (keyEvent.Key == UiKey.RightArrow)
                {
                    value = MathF.Min(max, value + step);
                    changed = true;
                }
                else if (keyEvent.Key == UiKey.Home)
                {
                    value = min;
                    changed = true;
                }
                else if (keyEvent.Key == UiKey.End)
                {
                    value = max;
                    changed = true;
                }
            }

            normalized = Math.Clamp((value - min) / (max - min), 0f, 1f);
        }

        if (ApplyLegacyAccessibilityRangeValue(id, sliderRect, min, max, integer, ref value))
        {
            changed = true;
            normalized = Math.Clamp((value - min) / (max - min), 0f, 1f);
        }
        ExposeLegacySlider(id, displayLabel, sliderRect, value, min, max, MathF.Max(0, step), vertical: false, integer);

        var backColor = hovered || active ? _theme.SliderBgHovered : _theme.SliderBg;
        var barHeight = skin.TrackHeight ?? MathF.Max(4f, sliderRect.Height * 0.35f);
        var barY = sliderRect.Y + (sliderRect.Height - barHeight) * 0.5f;
        var barRect = new UiRect(sliderRect.X, barY, sliderRect.Width, barHeight);
        AddRectFilledRounded(barRect, backColor, _whiteTexture, skin.TrackCornerRadius ?? 0);

        var fillRect = new UiRect(barRect.X, barRect.Y, barRect.Width * normalized, barRect.Height);
        AddRectFilledRounded(fillRect, _theme.SliderGrabActive, _whiteTexture, skin.TrackCornerRadius ?? 0);

        var grabWidth = (active ? skin.PressedHandleWidth ?? skin.HandleWidth : skin.HandleWidth)
            ?? MathF.Max(12f, barHeight * 1.6f);
        grabWidth = MathF.Min(grabWidth, barRect.Width);
        var grabX = barRect.X + barRect.Width * normalized - grabWidth * 0.5f;
        var grabHeight = skin.HandleHeight ?? barRect.Height + 4f;
        var grabRect = new UiRect(Math.Clamp(grabX, barRect.X, barRect.X + barRect.Width - grabWidth),
            barRect.Y + (barRect.Height - grabHeight) / 2, grabWidth, grabHeight);
        AddRectFilledRounded(grabRect, active ? _theme.SliderGrabActive : _theme.SliderGrab, _whiteTexture, skin.HandleCornerRadius ?? 0);

        var valueText = value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
        var valueSize = MeasureTextInternal(valueText, _textSettings, _lineHeight);
        if (readoutWidth > 0)
        {
            var box = new UiRect(sliderX + sliderRect.Width, sliderRect.Y, readoutWidth, frameHeight);
            var position = new UiVector2(box.X + box.Width - valueSize.X, ControlTextY(valueText, box.Y + box.Height * .5f));
            AddTextInternal(_builder, valueText, position, _theme.SliderText,
                IntersectRect(CurrentClipRect, box), _textSettings, _lineHeight);
            return changed;
        }
        var valueX = sliderRect.X + sliderRect.Width - valueSize.X - ButtonPaddingX;
        if (valueX < sliderRect.X + ButtonPaddingX)
        {
            valueX = sliderRect.X + ButtonPaddingX;
        }
        var valuePos = new UiVector2(valueX, ControlTextY(valueText, sliderRect.Y + sliderRect.Height * .5f));
        var parentClip = CurrentClipRect;
        var grabLeft = grabRect.X;
        var grabRight = grabRect.X + grabRect.Width;
        var sliderLeft = sliderRect.X;
        var sliderRight = sliderRect.X + sliderRect.Width;
        var grabColor = active ? _theme.SliderGrabActive : _theme.SliderGrab;
        var invertedGrab = new UiColor((grabColor.Rgba & 0xFF000000) | (~grabColor.Rgba & 0x00FFFFFF));
        var invertedFill = new UiColor((_theme.SliderGrabActive.Rgba & 0xFF000000) | (~_theme.SliderGrabActive.Rgba & 0x00FFFFFF));

        // Zone 1: Before grab handle (fill area)
        if (grabLeft > sliderLeft)
        {
            var zone1Clip = IntersectRect(parentClip, new UiRect(sliderLeft, sliderRect.Y, grabLeft - sliderLeft, sliderRect.Height));
            var zone1Color = fillRect.Width > 0f ? invertedFill : _theme.SliderText;
            AddTextInternal(_builder, valueText, valuePos, zone1Color, zone1Clip, _textSettings, _lineHeight);
        }

        // Zone 2: Grab handle area
        {
            var zone2Clip = IntersectRect(parentClip, new UiRect(grabLeft, sliderRect.Y, grabRight - grabLeft, sliderRect.Height));
            AddTextInternal(_builder, valueText, valuePos, invertedGrab, zone2Clip, _textSettings, _lineHeight);
        }

        // Zone 3: After grab handle (background area)
        if (grabRight < sliderRight)
        {
            var zone3Clip = IntersectRect(parentClip, new UiRect(grabRight, sliderRect.Y, sliderRight - grabRight, sliderRect.Height));
            AddTextInternal(_builder, valueText, valuePos, _theme.SliderText, zone3Clip, _textSettings, _lineHeight);
        }

        return changed;
    }

    private static float LegacySliderPointerFraction(float pointer, float start, float length)
    {
        if (pointer <= start) return 0;
        if (pointer >= start + length) return 1;
        return (float)Math.Clamp(((double)pointer - start) / length, 0, 1);
    }

    private static float LegacySliderPointerValue(float minimum, float maximum, float fraction)
        => fraction switch
        {
            0 => minimum,
            1 => maximum,
            _ => (float)(minimum + ((double)maximum - minimum) * fraction),
        };
}
