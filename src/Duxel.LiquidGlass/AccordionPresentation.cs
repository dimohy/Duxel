using System.Numerics;
using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassAccordionControl
{
    protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
    {
        var ui = c.Immediate;
        int first = ui.LayoutFocusCheckpoint;
        if (_options.Disabled)
            ui.BeginDisabled();
        var parent = ui.BeginAccessibilityGroup(ui.GetID(InputId), _label, r, false, false, null, role: UiAccessibilityRole.Accordion);
        try
        {
            float y = r.Y;
            float side = SideSpace(r.Width);
            int panelFocus = -1;
            for (int i = 0; i < _items.Length; i++)
            {
                var item = _items[i];
                var state = _entries[i];
                var area = new UiRect(r.X + (Pills ? side : 0), y + state.Gap, state.Width, state.Height);
                y = area.Y + area.Height;
                if (state.Animating)
                {
                    motion.Again();
                    InvalidateState();
                }
                if (item.Disabled)
                    ui.BeginDisabled();
                try
                {
                    float alpha = c.IsEnabled ? 1 : .4f;
                    var ink = Opacity(Ink(c, Style), alpha);
                    if (state.Light)
                    {
                        state.Flash.Start(area, Mid(area), motion.Now, choice: true);
                        state.Light = false;
                    }
                    var light = state.Flash.Sample(motion, false) with
                    {
                        Origin = Mid(area)
                    };
                    if (Pills)
                        Draw(c, area, Style, opacity: alpha, light: light, radius: 28, restHeight: 56);
                    else
                    {
                        float top = Math.Max(0, state.Round);
                        float bottom = i + 1 == _items.Length ? 18 : Math.Max(0, _entries[i + 1].Round);
                        Draw(c, area, Style, opacity: alpha, light: light, corners: new Vector4(top, top, bottom, bottom), radius: 18,
                            restHeight: 46);
                        if (top == 0)
                            c.Line(new(area.X + 8, area.Y), new(area.X + area.Width - 8, area.Y), Opacity(ink, .08f), 1);
                    }
                    var title = area with
                    {
                        Height = state.TitleHeight
                    };
                    int tab = ui.LayoutFocusCheckpoint;
                    var id = ui.GetID(item.Value + "##body");
                    bool read = state.Expanded && state.Height > state.TitleHeight;
                    bool hidden = Pills && state.Expanded;
                    if (!hidden)
                    {
                        var action = ui.PlacedAction(item.Value, title, item.Label, expanded: state.Expanded,
                            controlledElement: read ? id : null);
                        if (action.Activated && c.IsEnabled)
                            Change(i, null);
                        if (_restore == i)
                        {
                            // Moving focus back must preserve the current input modality.
                            ui.TryFocusLayoutStop(tab);
                            _restore = -1;
                        }
                        if (!Pills)
                            TileHeader(c, title, state, ink, action.Hovered && c.IsEnabled);
                        if (action.FocusVisible)
                            c.FocusOutline(Expand(title, -3), 16, Blue);
                    }
                    if (Pills && state.HeaderAlpha > .001f)
                        PillHeader(c, title, item.Label, Opacity(ink, state.HeaderAlpha), .9f + .1f * state.HeaderAlpha);
                    if (state.Height <= state.TitleHeight)
                        continue;
                    var body = Pills ? area : area with
                    {
                        Y = area.Y + state.TitleHeight,
                        Height = area.Height - state.TitleHeight
                    };
                    string? previous = read ? ui.BeginAccessibilityGroup(id, item.Label, body, false, false, null,
                        role: UiAccessibilityRole.AccordionPanel) : null;
                    try
                    {
                        int contentStart = ui.LayoutFocusCheckpoint;
                        float x = body.X + (Pills ? 28 : 24);
                        float top = body.Y + (Pills ? 28 + 16 * (1 - state.Alpha) : 0);
                        using var clip = c.Clip(body);
                        using var font = Font(c, 16);
                        float w = Math.Max(1, Pills ? Math.Min(400, r.Width - 2 * side) - 56 : body.Width - 48);
                        if (item.Text.Length > 0)
                        {
                            c.TypographyTextBlock(state.Text, new(x, top, w, state.Text.Size.Y),
                                Opacity(ink, state.Alpha * (Pills ? 1 : .72f)));
                            top += state.Text.Size.Y + 12;
                        }
                        if (read && item.Content != null && state.ChildHeight > 0 && state.Alpha > 0)
                        {
                            var rect = new UiRect(x, top, w, state.ChildHeight);
                            ui.RenderClippedLayoutChild(item.Content, rect, body);
                        }
                        if (i == _current && ui.LayoutFocusCheckpoint > contentStart)
                            panelFocus = contentStart;
                    }
                    finally { if (previous != null) ui.EndAccessibilityGroup(previous); }
                }
                finally { if (item.Disabled) ui.EndDisabled(); }
            }
            if (!Pills)
                return;
            bool shown = _current >= 0;
            var opacity = _controlOpacity.Update(shown ? 1 : 0, motion.Now,
                new UiTransitionOptions(shown ? .25 : .15) { Curve = Fade, ReducedMotion = motion.Reduced });
            if (opacity.Running)
                motion.Again();
            if (shown)
                _lastOpen = _current;
            if (shown || opacity.Value > 0 && _lastOpen >= 0)
            {
                var at = _lastOpen;
                float size = Math.Min(side, 36);
                float margin = (side - size) / 2;
                var close = new UiRect(r.X + r.Width - size - margin, r.Y + margin, size, size);
                var back = new UiRect(r.X + margin, Mid(r).Y - size - 10, size, size);
                int firstAction = ui.LayoutFocusCheckpoint;
                bool canClose = _options.Collapsible || _open.Value.Length > 1;
                if (Disc(c, "##close", close, _options.CloseLabel, canClose, _options.CloseIcon, 0, motion, shown, opacity.Value))
                    Change(at, false);
                int prev = Next(at, -1), next = Next(at, 1);
                if (Disc(c, "##previous", back, _options.PreviousLabel, prev >= 0, _options.PreviousIcon, -1, motion, shown, opacity.Value))
                    Change(prev, true, true);
                if (Disc(c, "##next", Move(back, 0, size + 20), _options.NextLabel, next >= 0, _options.NextIcon, 1, motion, shown, opacity.Value))
                    Change(next, true, true);
                if (!shown)
                    return;
                if (_focusBody)
                {
                    ui.TryFocusLayoutStop(panelFocus >= 0 ? panelFocus : firstAction);
                    _focusBody = false;
                }
                if (canClose && ui.TryTakeFocusedLayoutEscape(first))
                    Change(at, false);
            }
        }
        finally
        {
            ui.EndAccessibilityGroup(parent);
            if (_options.Disabled)
                ui.EndDisabled();
        }
    }

    private static void TileHeader(UiControlContext c, UiRect title, Entry state, UiColor ink, bool over)
    {
        var text = new UiRect(title.X + 24, title.Y + 10, Math.Max(1, title.Width - 80), state.Title.Size.Y);
        c.TypographyTextBlock(state.Title, text, ink);
        if (over)
        {
            for (int i = 0; i < state.Title.LineCount; i++)
            {
                var line = state.Title.GetLine(i);
                float y = text.Y + (i + 1) * line.Size.Y - 2;
                c.Line(new(text.X, y), new(text.X + Math.Min(line.Size.X, text.Width), y), ink, 1);
            }
        }
        // Rotate the arrow as a rigid shape, including the sideways midpoint.
        var (sin, cos) = MathF.SinCos(state.Angle);
        var center = new UiVector2(title.X + title.Width - 32, title.Y + 22);
        UiVector2 Point(float x, float y) => new(center.X + x * cos - y * sin, center.Y + x * sin + y * cos);
        Span<UiVector2> points = [Point(-4, -2), Point(0, 2), Point(4, -2)];
        c.Polyline(points, Opacity(ink, .6f), 1.5f, false);
    }

    private static void PillHeader(UiControlContext c, UiRect r, string label, UiColor ink, float scale)
    {
        var mid = new UiVector2(r.X + 28 * scale, Mid(r).Y);
        Span<UiVector2> ring = stackalloc UiVector2[32];
        for (int j = 0; j < ring.Length; j++)
        {
            var (s, x) = MathF.SinCos(MathF.Tau * j / ring.Length);
            ring[j] = new(mid.X + x * 11.5f * scale, mid.Y + s * 11.5f * scale);
        }
        c.Polyline(ring, ink, 1.65f, true);
        c.Line(new(mid.X - 5, mid.Y), new(mid.X + 5, mid.Y), ink, 1.7f);
        c.Line(new(mid.X, mid.Y - 5), new(mid.X, mid.Y + 5), ink, 1.7f);
        using var font = Font(c, MathF.Round(scale * 16 * 2) / 2);
        Label(c, label, new(r.X + 54 * scale, r.Y, r.Width - 60 * scale, r.Height), ink, GlassAlignment.Start);
    }

    private bool Disc(UiControlContext c, string id, UiRect r, string label, bool enabled, UiMenuIcon icon, int direction,
        in GlassMotion motion, bool shown, float visibility)
    {
        var ui = c.Immediate;
        if (!enabled)
            ui.BeginDisabled();
        try
        {
            var hit = shown ? ui.PlacedAction(id, r, label, retainFocusWhenDisabled: !enabled,
                pointerBounds: Expand(r, 4)) : default;
            float alpha = (c.IsEnabled ? 1 : .4f) * visibility;
            var ink = Opacity(c.Theme.Text, alpha);
            ref var press = ref _press[direction + 1];
            var glass = press.Step(c, motion, r, hit, pull: false);
            float size = glass.Width * (.9f + .1f * visibility);
            r = Center(glass, size, size);
            Draw(c, r, GlassAppearance.Default, press.Pressure, alpha, press.Light, restHeight: 36, cohesive: true);
            if (!icon.IsEmpty)
                icon.Paint(c, Center(r, 20, 20), ink, hit);
            else if (direction != 0)
                Chevron(c, Center(r, 20, 20), ink, direction);
            else
            {
                var m = Mid(r);
                c.Line(new(m.X - 5, m.Y - 5), new(m.X + 5, m.Y + 5), ink, 1.6f);
                c.Line(new(m.X + 5, m.Y - 5), new(m.X - 5, m.Y + 5), ink, 1.6f);
            }
            Focus(c, r, hit.FocusVisible);
            return enabled && c.IsEnabled && hit.Activated;
        }
        finally { if (!enabled) ui.EndDisabled(); }
    }
}
