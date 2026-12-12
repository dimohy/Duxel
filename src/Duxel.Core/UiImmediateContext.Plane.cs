namespace Duxel.Core;

public sealed partial class UiImmediateContext
{
    // A pointer sees one plane and one capture. Assistive clients can still set
    // each axis independently, with the same range and step as the keyboard.
    internal UiButtonInteraction ProcessUnitPlane(string id, UiRect bounds, UiRect plane,
        string horizontalLabel, string verticalLabel, ref float x, ref float y)
    {
        var control = ProcessButton(id, bounds, UiButtonActivation.Release);
        var initial = new UiVector2(x, y);
        if (IsControlEnabled && IsHostWindowActive)
        {
            if ((control.Held && _leftMouseDown || control.Activated && _leftMouseReleased)
                && plane.Width > 0 && plane.Height > 0)
            {
                x = Math.Clamp((_mousePosition.X - plane.X) / plane.Width, 0, 1);
                if (RightToLeft) x = 1 - x;
                y = Math.Clamp(1 - (_mousePosition.Y - plane.Y) / plane.Height, 0, 1);
            }
            if (control.Focused)
            {
                foreach (var key in _keyEvents)
                {
                    if (!key.IsDown || (key.Modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Super)) != 0)
                        continue;
                    var step = (key.Modifiers & KeyModifiers.Shift) == 0 ? .01f : .1f;
                    var dx = RightToLeft ? -step : step;
                    switch (key.Key)
                    {
                        case UiKey.LeftArrow: x = Math.Clamp(x - dx, 0, 1); break;
                        case UiKey.RightArrow: x = Math.Clamp(x + dx, 0, 1); break;
                        case UiKey.UpArrow: y = Math.Min(1, y + step); break;
                        case UiKey.DownArrow: y = Math.Max(0, y - step); break;
                    }
                }
            }
        }
        if (_accessibility is not null)
        {
            var root = ResolveId(id);
            Axis(root, horizontalLabel, false, ref x);
            Axis(root + "\u001fvertical", verticalLabel, true, ref y);
        }
        if (x != initial.X || y != initial.Y)
        {
            _lastItemEdited = true;
            _requestFrame?.Invoke();
        }
        return control;

        void Axis(string key, string label, bool vertical, ref float value)
        {
            var percent = value * 100;
            if (ApplyAccessibilityRangeValue(key, bounds, new(0, 100, 1), ref percent))
                value = percent / 100;
            ExposeAccessibility(key, _accessibilityParent, UiAccessibilityRole.Slider, label, bounds,
                valuePattern: false, focusable: !vertical,
                range: new UiAccessibilityRangeInfo(percent, 0, 100, 1, 10) { Vertical = vertical });
        }
    }
}
