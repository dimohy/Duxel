using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

public static partial class Glass
{
    private sealed partial class TabsControl
    {
        private UiSpringMotion _center, _length, _swell, _bud;
        private GlassFlash _landing;
        private int _last = -1;
        private double _down, _grace, _fade;
        private bool _apart, _traveling, _engaged;
        private float _downAt;

        private readonly record struct LensFrame(UiRect Bounds = default, float Pressure = 0,
            float Scale = 0, float BaseOpacity = 0, GlassLight Light = default, bool Traveling = false);

        private float Axis(UiVector2 p) => Vertical ? p.Y : p.X;
        private float Length(UiRect b) => Vertical ? b.Height : b.Width;

        private void Place(float at, float size, double now, bool apart = false)
        {
            _center.Reset(at, now);
            _length.Reset(size, now);
            _swell.Reset(apart ? 1 : 0, now);
            _bud.Reset(apart ? 0 : 1, now);
            _landing = default;
            _traveling = false;
            _grace = 0;
            _engaged = _apart = apart;
            _fade = now;
        }

        private LensFrame Animate(UiControlContext c, UiRect r, int selected, UiRadioGroupInteraction input,
            in GlassMotion motion)
        {
            var ui = c.Immediate;
            int previous = _last;
            _last = selected;
            if (selected < 0)
                return default;
            var item = _layouts[selected].Bounds;
            float target = Axis(Mid(item)), size = Length(item);
            bool changed = selected != previous;
            double now = motion.Now;
            bool pressed = input.Control.Held && ui.IsMouseDown(0) && _input.PressedValue is not null;
            bool dragging = pressed && _input.DragOrigin is null;
            var mouse = ui.GetMousePos();
            var point = new UiVector2(mouse.X - r.X, mouse.Y - r.Y);
            if (ui.IsMouseClicked(0) && pressed)
            {
                _down = now;
                _downAt = Axis(point);
                if (_grace != 0)
                    Place(target, size, now);
            }
            if (previous < 0 || _options.LensDisabled || motion.Reduced ||
                ui.LastPressWasKey && (changed || input.Control.FocusVisible))
            {
                Place(target, size, now);
                return new(BaseOpacity: 1);
            }

            // A tap slides from the old selection. A hold or drag over another
            // segment grows a separate lens without changing the bound value.
            bool other = pressed && _input.PressedValue != _items[selected].Value && !_engaged;
            if (other && !dragging && now < _down + .1)
            {
                motion.Again();
                return new(BaseOpacity: 1);
            }
            if (changed || _apart && !pressed && _grace == 0 && input.HoveredIndex == selected)
                _apart = false;
            if (dragging || other || _apart && pressed)
            {
                float first = Axis(Mid(_layouts[0].Bounds)), last = Axis(Mid(_layouts[^1].Bounds));
                target = Math.Clamp(dragging ? Axis(point) : _downAt, Math.Min(first, last), Math.Max(first, last));
                int index = Hit(point, default, _items.Length);
                size = Length(_layouts[index].Bounds);
                if (other)
                    Place(target, size, now, true);
            }
            bool leaving = false;
            if (_apart && !pressed)
            {
                if (_grace == 0)
                    _grace = now + (ui.DirectContactCancelled ? 0 : .08);
                leaving = now >= _grace;
                if (!leaving)
                    motion.Again();
                target = _center.Value;
                size = _length.Value;
            }

            if (!changed && !pressed && !_engaged)
            {
                if (Math.Abs(_center.Value - target) > .01f || Math.Abs(_length.Value - size) > .01f)
                    Place(target, size, now);
                return new(BaseOpacity: 1);
            }
            bool follow = dragging || _apart && pressed;
            float speed = follow ? 40 : 14, damping = follow ? .999f : .75f;
            float at = motion.Spring(ref _center, target, speed, damping);
            float length = motion.Spring(ref _length, size, speed, damping);
            bool traveling = !follow && Math.Abs(at - target) > Length(item) * .06f;
            bool open = pressed || traveling || _apart;
            float power = Math.Clamp(motion.Spring(ref _swell, open ? 1 : 0, 16, .6f), -.12f, 1.15f);
            float scale = Math.Clamp(motion.Spring(ref _bud, leaving ? 0 : 1, 16, .6f), 0, 1.15f);
            var lens = Vertical
                ? new UiRect(r.X + item.X, r.Y + at - length / 2, item.Width, length)
                : new UiRect(r.X + at - length / 2, r.Y + item.Y, length, item.Height);
            if (_traveling && !open && !leaving)
                _landing.Start(lens, Mid(lens), now, choice: true, brief: true);
            _traveling = traveling;
            var light = _landing.Sample(motion, false) with
            {
                Origin = Mid(lens)
            };
            _engaged = open || _center.IsRunning || _length.IsRunning || _swell.IsRunning ||
                _bud.IsRunning || light.Glow > 0;
            if (!_engaged || leaving && scale < .02f)
            {
                Place(Axis(Mid(item)), Length(item), now);
                return new(BaseOpacity: 1);
            }

            float highlight = _apart ? leaving
                ? GlassMotion.EaseOut(motion.Phase(_grace, .14))
                : 1 - GlassMotion.EaseOut(motion.Phase(_fade, .14)) : 0;
            return new(Center(lens, lens.Width * (1 + .12f * power) * scale, lens.Height * (1 + .35f * power) * scale),
                Math.Clamp(power, 0, 1), scale, highlight, light, open && !leaving);
        }
    }
}
