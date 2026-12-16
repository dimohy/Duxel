using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

internal sealed partial class GlassDialogControl
{
    private sealed class Body : GlassWidget
    {
        private readonly GlassDialogControl _owner;
        private readonly UiWidget? _child;
        private readonly string _title;
        private readonly float _margin, _top, _foot;
        private readonly string[] _ids;
        private readonly UiSpringMotion[] _presses;
        private bool _stack;
        private float _height;
        private UiControlTextBlock _heading, _details;
        private bool IsPopover => _owner._popup is not null;
        private float TitleSize => IsPopover ? 16 : 17;
        private float BodySize => IsPopover ? 14 : 15;
        private float ActionHeight => IsPopover ? 40 : 48;
        private float Gap => IsPopover ? 6 : 10;
        private float FooterGap => IsPopover ? 16 : 26;
        private float ChildInset => !IsPopover && _child is GlassEditor ? _foot : _margin;
        private GlassDialogOptions Options => _owner._options;

        internal Body(GlassDialogControl owner, string title, UiWidget? content, float? padding) : base(owner._panel)
        {
            _owner = owner;
            _title = title;
            _child = content;
            _margin = padding ?? 22;
            _top = padding ?? 23;
            _foot = padding ?? 14;
            _ids = new string[owner._actions.Length];
            _presses = new UiSpringMotion[_ids.Length];
            for (int i = 0; i < _ids.Length; i++)
                _ids[i] = "##answer-" + i;
            if (_child != null)
                OwnChild("content", _child);
        }

        protected override UiVector2 Measure(UiControlContext c)
        {
            float width = Math.Min(_owner.Width, c.LayoutConstraints.MaxWidth);
            float room = Math.Max(1, width - 2 * _margin);
            float h = _top + _foot + (Options.Icon.IsEmpty ? 0 : 60);
            using (Font(c, TitleSize, true))
                _heading = c.MeasureTextBlock(c.WrapText(_title, room));
            h += _heading.Size.Y;
            if (Options.Description is { Length: > 0 } description)
            {
                using var font = Font(c, BodySize);
                _details = c.MeasureTextBlock(c.WrapText(description, room));
                h += 6 + _details.Size.Y;
            }
            if (_child != null)
            {
                _height = c.Immediate.MeasureClippedLayoutDecoration(_child, new(0, Math.Max(1, width - 2 * ChildInset), 0, float.PositiveInfinity)).Y;
                h += 16 + _height;
            }
            int count = _ids.Length;
            if (count > 0)
            {
                float widest = 0;
                using var font = Font(c, BodySize, true);
                foreach (var action in _owner._actions)
                    widest = MathF.Max(widest, c.MeasureText(action.Label).X + 40 + (action.Icon.IsEmpty ? 0 : 24));
                _stack = Options.Stack ?? (count > 2 || count > 1 && count * widest + (count - 1) * Gap > width - 2 * _foot);
                h += FooterGap + (_stack ? count * (ActionHeight + Gap) - Gap : ActionHeight);
            }
            return new(width, h);
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            float x = r.X + _margin, y = r.Y + _top, width = Math.Max(1, r.Width - 2 * _margin);
            var ink = Ink(c, Style);
            if (!Options.Icon.IsEmpty)
            {
                c.Circle(new(x + 24, y + 24), 24, Opacity(ink, .08f));
                Options.Icon.Paint(c, new(x + 12, y + 12, 24, 24), ink, default);
                y += 60;
            }
            using (Font(c, TitleSize, true))
                c.TypographyTextBlock(_heading, new(x, y, width, _heading.Size.Y), ink);
            y += _heading.Size.Y;
            if (_details.Size.Y > 0)
            {
                y += 6;
                using var font = Font(c, BodySize);
                c.TypographyTextBlock(_details, new(x, y, width, _details.Size.Y), Opacity(ink, .72f));
                y += _details.Size.Y;
            }
            if (_child != null)
            {
                var inner = new UiRect(r.X + ChildInset, y + 16, Math.Max(1, r.Width - 2 * ChildInset), _height);
                ui.RenderClippedLayoutChild(_child, inner, inner);
                y += 16 + _height;
            }
            int count = _ids.Length;
            if (count == 0)
                return;
            y += FooterGap;
            float w = Math.Max(1, _stack ? r.Width - 2 * _foot : (r.Width - 2 * _foot - (count - 1) * Gap) / count);
            using var fontActions = Font(c, BodySize, true);
            for (int i = 0; i < count; i++)
            {
                var item = _owner._actions[i];
                bool pending = _owner._pending.Pending && i == _owner._answer;
                bool disabled = !_owner.CanActivate(item);
                // A dialog footer promotes its trailing action. A popover is an ordered list.
                int place = _stack && !IsPopover ? count - 1 - i : i;
                var rect = new UiRect(r.X + _foot + (_stack ? 0 : place * (w + Gap)),
                    y + (_stack ? place * (ActionHeight + Gap) : 0), w, ActionHeight);
                if (disabled)
                    ui.BeginDisabled();
                UiButtonInteraction hit;
                try
                {
                    hit = ui.PlacedAction(_ids[i], rect, item.Label, busy: pending, retainFocusWhenDisabled: pending);
                    if (!disabled && hit.Activated && c.IsEnabled)
                        _owner.Activate(i);
                }
                finally { if (disabled) ui.EndDisabled(); }
                float p = motion.Spring(ref _presses[i], hit.Held ? 1 : 0, 32, 1);
                var bounds = Center(rect, rect.Width * (1 - .03f * p), rect.Height * (1 - .03f * p));
                bool primary = item.Style == GlassActionStyle.Primary;
                float alpha = pending ? .6f : disabled ? .4f : 1;
                var dark = Dark(c.Theme.WindowBg);
                var primaryFill = IsPopover ? (dark ? White : new UiColor(23, 23, 23)) :
                    dark ? new UiColor(0, 145, 255) : new UiColor(0, 136, 255);
                var solid = Opacity(primary ? Mix(primaryFill, IsPopover && !dark ? White : Black, hit.Hovered ? .05f : 0) :
                    Opacity(Ink(c, Style), hit.Hovered ? .15f : .1f), alpha);
                var text = Opacity(primary ? IsPopover && dark ? new(23, 23, 23) : White : item.Style == GlassActionStyle.Destructive ?
                    (dark ? new(255, 66, 69) : new(255, 56, 60)) : Ink(c, Style), alpha);
                c.Frame(bounds, solid, default, ActionHeight / 2, 0);
                bool icon = pending || !item.Icon.IsEmpty;
                var label = icon ? bounds with
                {
                    X = bounds.X + 24,
                    Width = bounds.Width - 24
                } : bounds;
                bool leading = _owner._alignActionsStart;
                if (leading)
                    label = label with
                    {
                        X = label.X + 16,
                        Width = Math.Max(0, label.Width - 24)
                    };
                Label(c, item.Label, label, text, leading ? GlassAlignment.Start : GlassAlignment.Center);
                var mark = Move(Center(bounds, 16, 16), leading ? 24 - bounds.Width / 2 :
                    -Math.Min(bounds.Width / 2 - 16, c.MeasureText(item.Label).X / 2 + 12), 0);
                if (pending)
                    GlassOperation.Spinner(c, mark, motion, text);
                else if (icon)
                    item.Icon.Paint(c, mark, text, hit);
                Focus(c, bounds, hit.FocusVisible);
            }
        }
    }
}
