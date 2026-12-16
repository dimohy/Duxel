using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassSearchControl
{
    private float ChipHeight(UiControlContext c, UiRect field) => Chips(c, field, default, false);

    private float Chips(UiControlContext c, UiRect field, UiColor ink, bool live)
    {
        if (_layer != null || _answers.Count == 0)
            return 0;
        using var font = GlassWidget.Font(c, 12);
        float x = 12, y = 8;
        foreach (var layer in _layers)
        {
            if (!_answers.Contains(layer.Value))
                continue;
            float w = Math.Min(field.Width - 24, c.MeasureText(layer.Label).X + (layer.Icon.IsEmpty ? 22 : 41));
            if (x > 12 && x + w > field.Width - 12)
            {
                x = 12;
                y += 34;
            }
            if (live)
            {
                var chip = new UiRect(field.X + x, field.Y + y, w, 28);
                var hit = c.Immediate.PlacedAction("##chip-" + layer.Value, chip, layer.Label);
                _layerFocused |= hit.Focused;
                c.Frame(chip, Opacity(ink, hit.Hovered ? .14f : .09f), default, 14, 0);
                if (!layer.Icon.IsEmpty)
                    layer.Icon.Paint(c, new(chip.X + 9, chip.Y + 7, 14, 14), ink, hit);
                GlassWidget.Label(c, layer.Label, Move(chip, layer.Icon.IsEmpty ? 0 : 9, 0), ink);
                GlassWidget.Focus(c, chip, hit.FocusVisible);
                if (hit.Activated)
                {
                    Choose(layer);
                    return 0;
                }
            }
            x += w + 6;
        }
        return y + 29;
    }

    private static float RowHeight(in Row row) => string.IsNullOrEmpty(row.Item.Description) ? 44 : 50;
    private float RowsHeight()
    {
        float total = 0;
        foreach (var row in _rows)
            total += RowHeight(row);
        return total;
    }

    private void Results(UiControlContext c, UiRect menu, string id, in GlassMotion motion, UiColor ink, float chips,
        float total, bool live, bool up)
    {
        var ui = c.Immediate;
        using var clip = c.Clip(menu);
        float divider = up ? menu.Y + menu.Height - 1 : menu.Y;
        var fade = _divider.Update(live ? 1 : 0, motion.Now, new UiTransitionOptions(.2)
        {
            Curve = new UiCubicBezier(0, 0, .58, 1),
            ReducedMotion = motion.Reduced
        });
        if (fade.Running)
            motion.Again();
        c.Line(new(menu.X + 16, divider), new(menu.X + menu.Width - 16, divider), Opacity(ink, .1f * fade.Value), 1);
        if (chips > 0 && live && Chips(c, menu, ink, true) == 0)
            return;
        float height = menu.Height - chips - 12;
        if (height <= 0 || menu.Width < 13)
            return;
        var list = new UiRect(menu.X + 6, menu.Y + chips + 6, menu.Width - 12, height);
        using var rows = c.Clip(list);
        var parent = live ? ui.BeginAccessibilityGroup(ui.GetID("##results"), Label, list, false, _queries.Count > 0, null,
            role: UiAccessibilityRole.ListBox) : null;
        try
        {
            if (_rows.Count == 0)
            {
                if (live && _queries.Count == 0)
                    GlassWidget.Label(c, _options.Empty, list, Opacity(ink, .6f));
                return;
            }
            float max = Math.Max(0, total - list.Height);
            float y = 0;
            if (live)
            {
                _scroll = Math.Clamp(_scroll - ui.ConsumeMouseWheel(list) * 44, 0, max);
                if (_reveal && _highlight >= 0 && list.Height >= RowHeight(_rows[_highlight]))
                {
                    for (int i = 0; i < _highlight; i++)
                        y += RowHeight(_rows[i]);
                    _scroll = Math.Clamp(_scroll, Math.Max(0, y + RowHeight(_rows[_highlight]) - height), y);
                    _reveal = false;
                }
            }
            var mouse = ui.GetMousePos();
            y = list.Y - _scroll;
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                float h = RowHeight(row);
                var area = new UiRect(list.X, y, list.Width, h);
                y += h;
                if ((y < list.Y || area.Y > list.Y + list.Height) && i != _pressed)
                    continue;
                bool pending = row.Id == _pendingKey;
                bool disabled = row.Item.Disabled || _invoke.Pending;
                UiButtonInteraction hit = default;
                if (live)
                {
                    if (disabled)
                        ui.BeginDisabled();
                    try
                    {
                        hit = ui.PlacedAction(row.Id, area, row.Item.Label, UiAccessibilityRole.Option, i == _highlight,
                            busy: pending, hint: row.Item.Description, keyboard: false);
                    }
                    finally { if (disabled) ui.EndDisabled(); }
                    if (hit.Hovered && !disabled && mouse != _pointer && !ui.IsTouchContact)
                        _highlight = i;
                    if (hit.Held && ui.IsMouseClicked(0))
                    {
                        _pressed = i;
                        _scrolled = false;
                    }
                    if (i == _pressed && _pan.FollowPress(ui, hit, horizontal: false) is { } pan)
                    {
                        if (pan.Phase == UiDragPhase.Started)
                            _startScroll = _scroll;
                        _scrolled |= Math.Abs(pan.Total) > 4;
                        if (_scrolled)
                            _scroll = Math.Clamp(_startScroll - pan.Total, 0, max);
                        if (!_pan.IsActive)
                            _pressed = -1;
                    }
                    if (hit.Activated && !_scrolled && !disabled)
                        Invoke(i, motion.Now);
                }
                PaintRow(c, area, row, i == _highlight, pending, hit, ink, motion);
            }
            if (max > 0)
            {
                float bar = Math.Min(height, Math.Max(15, height * height / total));
                c.Frame(new(list.X + list.Width - 3, list.Y + _scroll / max * (height - bar), 3, bar), Opacity(ink, .26f), default, 2, 0);
            }
            _pointer = mouse;
        }
        finally { if (parent != null) ui.EndAccessibilityGroup(parent); }
    }

    private void PaintRow(UiControlContext c, UiRect rect, Row row, bool selected, bool pending, UiButtonInteraction hit,
        UiColor ink, in GlassMotion motion)
    {
        using var clip = c.Clip(rect);
        if (selected)
            c.Frame(rect, Opacity(ink, .1f), default, 16, 0);
        var text = Opacity(ink, row.Item.Disabled ? .4f : pending ? .6f : 1);
        var marker = new UiRect(rect.X + 14, Mid(rect).Y - 10, 20, 20);
        if (pending)
            GlassOperation.Spinner(c, marker, motion, text);
        else
            Symbol(c, row.Item.Icon.IsEmpty ? row.Layer.Icon : row.Item.Icon, row.Layer.Label, marker, text, hit);
        float right = rect.X + rect.Width - 14;
        if (_layer == null && rect.Width > 220)
        {
            using var small = GlassWidget.Font(c, 12);
            float w = c.MeasureText(row.Layer.Label).X;
            GlassWidget.Label(c, row.Layer.Label, new(right - w, rect.Y, w, rect.Height), Opacity(text, .5f));
            right -= w + 10;
        }
        float x = rect.X + 50;
        bool detail = row.Item.Description is { Length: > 0 };
        using (GlassWidget.Font(c, 15))
            GlassWidget.Label(c, row.Item.Label,
            new(x, rect.Y - (detail ? 9 : 0), right - x, rect.Height), text, GlassAlignment.Start);
        if (detail)
        {
            using var small = GlassWidget.Font(c, 12);
            GlassWidget.Label(c, row.Item.Description!, new(x, rect.Y + 10, right - x, rect.Height), Opacity(text, .55f), GlassAlignment.Start);
        }
    }
}
