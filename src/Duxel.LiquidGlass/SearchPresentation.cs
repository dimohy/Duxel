using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassSearchControl
{
    private readonly UiSpringMotion[] _buds = new UiSpringMotion[4];
    private UiSpringMotion _height, _pull;
    private UiFloatTransition _room, _divider;
    private float _spread, _scroll, _lastGoal, _chipWidth;
    private double _flowStart;
    private string? _flowText;
    private static readonly UiCubicBezier RowEase = new(.2, .8, .2, 1);
    private static readonly UiCubicBezier Arrival = new(.2, .9, .3, 1.12);
    private double _appeared, _waitingSince, _budding, _meltUntil;
    private bool _apart, _hovering, _layerFocused;
    private UiAxisDragTracker _pan;
    private float _startScroll;
    private int _pressed = -1;
    private bool _scrolled;
    private UiVector2 _pointer;

    protected override void PaintEditor(UiControlContext c, in UiInputLayout layout, in UiInputEditResult edit)
    {
        var ui = c.Immediate;
        var field = layout.Field;
        var motion = new GlassMotion(c, Style, field);
        if (_appeared == 0)
            _appeared = motion.Now;
        if (edit.Active || edit.Hovered && ui.IsMouseClicked(0))
            _dismissed = false;
        if (edit.Active || _layerFocused || !ui.IsTouchContact && (edit.Hovered || _hovering))
        {
            if (_waitingSince == 0)
                _waitingSince = motion.Now;
        }
        else
            _waitingSince = 0;
        _layerFocused = false;
        Keys(ui, edit);
        int count = Math.Min(Math.Min(_layers.Length, _buds.Length), Math.Max(0, (int)((field.Width - 120) / 56)));
        if (HasQuery || count < 2)
            _waitingSince = 0;
        double due = _waitingSince + _options.LayersAfter * .001;
        bool apart = _waitingSince > 0 && count > 1 && motion.Now >= due;
        if (_waitingSince > 0 && count > 1 && !apart)
            c.RequestFrameAt(due);
        if (_apart != apart)
        {
            _apart = apart;
            if (apart)
                _budding = motion.Now;
            else
                _meltUntil = motion.Now + (motion.Reduced ? 0 : .091);
        }

        // The host retracts before the first glass circle is free. Text width
        // follows its own CSS timing, independent of the two spring systems.
        var room = _room.Update(apart ? count * 56 - 6 : 0, motion.Now,
            new UiTransitionOptions(apart ? motion.Quick ? .25 : .5 : motion.Quick ? .2 : .248)
            {
                Curve = RowEase,
                ReducedMotion = motion.Reduced
            });
        _spread = room.Value;
        if (room.Running)
            motion.Again();

        float pull = Math.Clamp(motion.Spring(ref _pull, apart ? 1 : 0,
            apart ? 9 : 31.46f, apart ? .6f : 1), 0, 1.2f);
        var body = field with
        {
            Width = Math.Max(48, field.Width - pull * count * 56)
        };
        Span<GlassDrop> drops = stackalloc GlassDrop[4];
        float first = field.X + field.Width - 24 - 56 * (count - 1);
        float closing = apart ? 0 : Math.Clamp(1 - (float)(_meltUntil - motion.Now) * 12, 0, 1);
        for (int i = 0; i < count; i++)
        {
            double birth = _budding + (i == 0 ? .117 : .167 + (i - 1) * .02);
            bool show = apart && (motion.Now >= birth || motion.Reduced);
            if (apart && !show)
                c.RequestFrameAt(birth);
            float d = Math.Clamp(motion.Spring(ref _buds[i], show ? 1 : 0,
                show ? 10.8f : 31.46f, show ? .75f : 1), 0, 1.06f);
            float size = .35f + .65f * GlassMotion.Smooth(d / (.55f + .05f * i));
            float x = first + 28 * i * (1 + d);
            float softness = 12.48f * GlassMotion.Smooth(d / .15f) * GlassMotion.Smooth((1 - d) / .2f);
            drops[i] = d > .001f ? new(new(x, Mid(body).Y), 24 * size, softness * (1 - .6f * closing)) : default;
        }
        bool want = Open && motion.Now >= _meltUntil;
        if (Open && !want)
            c.RequestFrameAt(_meltUntil);
        float chips = ChipHeight(c, field);
        float total = RowsHeight();
        float extra = chips + 12;
        float full = extra + MathF.Min(_options.MaxListHeight, Math.Max(60, total));
        var screen = ui.WidgetScreenBounds(field);
        var viewport = ui.GetMainViewport();
        float above = screen.Y - viewport.WorkPos.Y - 6;
        float below = viewport.WorkPos.Y + viewport.WorkSize.Y - screen.Y - screen.Height - 6;
        bool up = full > below && above > below;
        float goal = want ? Math.Max(0, Math.Min(full, up ? above : below)) : 0;
        if (goal > 0 && _lastGoal > 0 && !_height.IsRunning && goal != _lastGoal)
            _height.Reset(goal, motion.Now);
        if (_lastGoal == 0 && goal > 0 && _height.Value == 0)
            _height.Reset(0, motion.Now);
        _lastGoal = goal;
        float omega = motion.Quick ? want ? MathF.Sqrt(545) : 29 : want ? MathF.Sqrt(586f / 7) : MathF.Sqrt(307f / 4);
        float zeta = motion.Quick ? want ? 47 / (2 * omega) : 1 : 132 / (2 * (want ? 7 : 4) * omega);
        float extension = Math.Max(0, motion.Spring(ref _height, goal, omega, zeta));
        float arrival = _options.Arrive ? (float)Arrival.Evaluate(motion.Phase(_appeared, .149)) : 1;
        UiColor ink = Opacity(Ink(c, Style), Math.Min(1, arrival));
        float zoom = motion.Reduced ? 1 : 1 + (1 - arrival) * .1f;
        var glass = Center(body, body.Width * zoom, body.Height * zoom);
        if (extension > 0)
        {
            var menu = screen with
            {
                Y = up ? screen.Y - extension : screen.Y + screen.Height,
                Height = extension
            };
            if (ui.IsMouseClicked(0) && !Contains(Join(screen, menu), ui.GetMousePos()))
                _dismissed = true;
            using var layer = ui.BeginOverlayPaint();
            ui.PublishEditorPopup(edit.Id, menu, want);
            Draw(c, Join(screen, menu), Style, opacity: arrival, restHeight: 48, radius: 24);
            PaintHead(c, screen, layout, edit, ink, motion, default);
            if (want || _rows.Count > 0)
                Results(c, menu, edit.Id, motion, ink, chips, total, want, up);
        }
        else
        {
            ui.PublishEditorPopup(edit.Id, default, false);
            Draw(c, glass, Style, opacity: arrival, drops: drops[..count], restHeight: 48, radius: 24 * zoom);
            PaintHead(c, body, layout, edit, ink, motion, drops[..count]);
        }
        _hovering = !ui.IsTouchContact && Contains(field, ui.GetMousePos());
        if (_announceAt > 0 && want && _queries.Count == 0)
        {
            if (motion.Now >= _announceAt)
            {
                c.Announce(_options.ResultCount?.Invoke(_rows.Count) ?? (_rows.Count == 0 ? _options.Empty : $"{_rows.Count} results"), edit.Id);
                _announceAt = -1;
            }
            else
                c.RequestFrameAt(_announceAt);
        }
    }

    private void PaintHead(UiControlContext c, UiRect body, in UiInputLayout layout, in UiInputEditResult edit, UiColor ink,
        in GlassMotion motion, ReadOnlySpan<GlassDrop> drops)
    {
        var ui = c.Immediate;
        var muted = Opacity(ink, .62f);
        Magnifier(c, new(body.X + 25, Mid(body).Y), muted);
        if (_layer is { } selected && _chipWidth > 0)
        {
            var chip = new UiRect(body.X + 44, body.Y + 10, _chipWidth, 28);
            var hit = ui.PlacedAction("##remove-layer", chip, selected.Label, selected: true);
            c.Frame(chip, Opacity(ink, hit.Hovered ? .15f : .1f), default, 14, 0);
            using (c.Clip(chip))
            using (GlassWidget.Font(c, 13))
            {
                float x = chip.X + 8;
                if (!selected.Icon.IsEmpty)
                {
                    selected.Icon.Paint(c, new(x, chip.Y + 7, 14, 14), ink, hit);
                    x += 20;
                }
                GlassWidget.Label(c, selected.Label, new(x, chip.Y, chip.X + chip.Width - 10 - x, 28), ink);
            }
            GlassWidget.Focus(c, chip, hit.FocusVisible);
            if (hit.Activated)
                Choose(null);
        }
        var text = layout.Content;
        float w = Math.Max(1, Math.Min(text.Width, body.X + body.Width - text.X - 16));
        var content = text with
        {
            Width = w
        };
        if (Value == "" && string.IsNullOrEmpty(edit.CompositionText))
        {
            string hint = _options.ReadPlaceholder?.Invoke() ?? _options.Placeholder;
            float length = c.MeasureText(hint).X;
            using var clip = c.Clip(content);
            if (length > w && !motion.Reduced)
            {
                if (hint != _flowText)
                {
                    _flowText = hint;
                    _flowStart = motion.Now;
                }
                float x = content.X - (float)((motion.Now - _flowStart) * 44 % (length + 40));
                c.Text(hint, new(x, content.Y), Opacity(ink, .48f));
                c.Text(hint, new(x + length + 40, content.Y), Opacity(ink, .48f));
                motion.Again();
            }
            else
            {
                _flowText = null;
                c.Text(hint, new(content.X, content.Y), Opacity(ink, .48f));
            }
        }
        else
            _flowText = null;
        if (Open && _suffix != null && _previous == Value && string.IsNullOrEmpty(edit.CompositionText))
        {
            using var clip = c.Clip(content);
            float x = content.X + edit.TextAdvance - edit.ScrollX;
            float tail = c.MeasureText(_suffix).X;
            c.Frame(new(x, content.Y, tail, content.Height), Opacity(ink, .15f), default, 5, 0);
            c.Text(_suffix, new(x, content.Y), ink);
            c.Text(" — " + _rows[0].Layer.Label, new(x + tail, content.Y), Opacity(ink, .5f));
        }
        PaintText(c, layout with
        {
            Content = content
        }, edit, ink);
        var end = new UiRect(body.X + body.Width - 36, body.Y + 14, 20, 20);
        if (_queries.Count != 0)
            GlassOperation.Spinner(c, end, motion, muted);
        else if (_rows.Count > 0 && Open && motion.Now >= _meltUntil)
        {
            var top = _rows[0];
            Symbol(c, top.Item.Icon.IsEmpty ? top.Layer.Icon : top.Item.Icon, top.Layer.Label, end, muted, default);
        }
        for (int i = 0; i < drops.Length; i++)
        {
            float reveal = Math.Clamp((_buds[i].Value - .7f) / .29f, 0, 1);
            if (reveal <= 0)
                continue;
            var p = drops[i].Center;
            var button = new UiRect(p.X - 24, p.Y - 24, 48, 48);
            var layer = _layers[i];
            var hit = ui.PlacedAction("##layer-" + layer.Value, button, layer.Label);
            _layerFocused |= hit.Focused;
            Symbol(c, layer.Icon, layer.Label, button, Opacity(ink, reveal), hit, .4f + .6f * reveal);
            GlassWidget.Focus(c, button, hit.FocusVisible);
            if (hit.Activated)
                Choose(layer);
        }
    }
    private static void Magnifier(UiControlContext c, UiVector2 p, UiColor color)
    {
        Span<UiVector2> ring = stackalloc UiVector2[24];
        for (int i = 0; i < ring.Length; i++)
        {
            var (s, x) = MathF.SinCos(i * MathF.Tau / ring.Length);
            ring[i] = new(p.X - 1 + 5 * x, p.Y - 1 + 5 * s);
        }
        c.Polyline(ring, color, 1.6f, true);
        c.Line(new(p.X + 3, p.Y + 3), new(p.X + 7, p.Y + 7), color, 1.6f);
    }
    private static void Symbol(UiControlContext c, UiMenuIcon icon, string label, UiRect area, UiColor ink, UiButtonInteraction hit, float scale = 1)
    {
        if (!icon.IsEmpty)
            icon.Paint(c, Center(area, 20 * scale, 20 * scale), ink, hit);
        else
            GlassWidget.Label(c, System.Globalization.StringInfo.GetNextTextElement(label), area, ink);
    }
}
