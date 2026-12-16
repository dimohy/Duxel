using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

[UiDslOptions]
public sealed record GlassBadgeOptions(float Speed = .4f, UiColor? DotColor = null,
    GlassAppearance? Appearance = null, float Width = 64, float Height = 22);

[UiDslOptions]
public sealed record GlassCardOptions(float Padding = 24, float? Width = null, float? Height = null,
    GlassAppearance? Appearance = null, string? Label = null, bool Live = false, [UiDslIgnore] Action<bool>? HoverChanged = null,
    [UiDslIgnore] Action<UiRect>? BoundsChanged = null, GlassMaterial? Material = null,
    float? Tint = null, float? Blur = null, [UiDslIgnore] Func<GlassAppearance>? AppearanceProvider = null);

public static partial class Glass
{
    public static UiWidget Badge(string text, GlassBadgeOptions? options = null, [UiDslIgnore] Func<bool>? parentHovered = null) =>
        new BadgeControl(text, options ?? new(), parentHovered);

    public static UiWidget Card(UiWidget content, GlassCardOptions? options = null, Action? onClick = null) =>
        new CardControl(content, options ?? new(), onClick);

    private sealed class BadgeControl : GlassWidget
    {
        private static readonly GlassAppearance DefaultBadge = new(Tint: .82f, Color: new UiColor(50, 145, 255), Foreground: White);
        // The badge uses 80 design units instead of the button's 120.
        private static readonly GlassAppearance Lens = new(Tint: 0, Refraction: 19.8f * 120 / (80 * 44), Magnify: .1f);
        private readonly GlassBadgeOptions _options;
        private readonly string _text;
        private readonly Func<bool>? _hovered;
        private double _last = double.NaN;
        private float _speed = 1, _offset;

        internal BadgeControl(string text, GlassBadgeOptions options, Func<bool>? parentHovered)
            : base(options.Appearance ?? DefaultBadge)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);
            if (!float.IsFinite(options.Speed) || !(options.Width > 0 && options.Height > 0 &&
                float.IsFinite(options.Width) && float.IsFinite(options.Height)))
                throw new ArgumentOutOfRangeException(nameof(options));
            _options = options;
            _text = text;
            _hovered = parentHovered;
        }
        protected override float FontSize => 12;
        protected override UiVector2 Measure(UiControlContext c) => new(_options.Width, _options.Height);
        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            var root = ui.BeginAccessibilityGroup(ui.GetID(InputId), _text, r, false, false, null, role: UiAccessibilityRole.Label);
            ui.EndAccessibilityGroup(root);
            var visible = UiImmediateContext.IntersectRect(c.ClipRect, r);
            if (visible.Width <= 0 || visible.Height <= 0)
            {
                _last = double.NaN;
                return;
            }
            bool still = motion.Reduced;
            if (!double.IsNaN(_last) && !still)
            {
                float dt = (float)Math.Clamp(motion.Now - _last, 0, 1d / 30);
                bool over = !ui.IsTouchContact && (_hovered?.Invoke() == true || c.IsHovered(r));
                _speed += ((over ? 3.5f : 1) - _speed) * Math.Min(1, dt * 1.6f);
                _offset = (_offset + dt * _options.Speed * _speed) % 1;
            }
            _last = motion.Now;
            var ink = Ink(c, Style);
            float radius = r.Height / 2;
            float shift = 0;
            c.Frame(r, c.Theme.ForcedColors?.Highlight ?? Opacity(Pigment(c, Style) ?? Blue, Style.Tint), default, radius, 0);
            using (c.RoundedClip(r, radius))
            {
                var size = c.MeasureText(_text);
                if (still)
                    c.TypographyIndicatorText(_text, r, size, ink);
                else
                {
                    // Keep the text raster on its native pixel grid and carry the subpixel
                    // remainder through the lens. This avoids a one-pixel jump per glyph.
                    float cycle = MathF.Round(size.X) + 12;
                    float moved = _offset * cycle;
                    shift = ui.SupportsBackdropFilters ? moved - MathF.Round(moved) : 0;
                    for (float x = shift - moved - cycle; x < r.Width + cycle; x += cycle)
                    {
                        if (x + 6 < r.Width && x + 6 + size.X > 0)
                            c.TypographyIndicatorText(_text, r with
                            {
                                X = r.X + x + 6,
                                Width = size.X
                            }, size, ink);
                        c.Frame(new(r.X + x - 2, r.Y + radius - 1.5f, 4, 4), _options.DotColor ?? ink, default, 0, 0);
                    }
                    if (_options.Speed != 0)
                        motion.Again();
                }
            }
            if (c.Theme.ForcedColors is null)
                Draw(c, r, Lens, restHeight: r.Height, contentShift: shift);
        }
    }

    private sealed class CardControl : GlassWidget
    {
        private static readonly GlassAppearance Day = new(Tint: .85f, Color: White, Radius: 28,
            Blur: 3, Dispersion: 0, Saturation: 1.5f, Light: 0, Shadow: 0, PointerLight: false, Bend: GlassBend.Radial, BendDepth: .7f, BendCurve: 12);
        private static readonly GlassAppearance Night = Day with
        {
            Color = new(40, 40, 40),
            Tint = .62f,
            Border = new(255, 255, 255, 115),
            BorderWidth = .95f,
            OutlineShade = .17f
        };
        private readonly GlassAppearance _night;
        private GlassAppearance? _lastAppearance, _resolved;

        private static GlassAppearance Surface(GlassCardOptions options, GlassAppearance source)
        {
            if (options is { Material: null, Tint: null, Blur: null })
                return source;
            return source with
            {
                Material = options.Material ?? source.Material,
                Tint = options.Tint ?? source.Tint,
                Blur = options.Blur ?? source.Blur
            };
        }
        private readonly UiWidget _child;
        private readonly GlassCardOptions _options;
        private readonly Action? _click;
        private bool _hovered;
        private UiRect _lastBounds;
        private readonly UiBoxShadow _shadow = new(new(new(new(0, 16.5f), 36, new(0, 0, 0), .08f),
            new(new(0, 26.4f), 55.9f, new(0, 0, 0), .08f)));
        private GlassPress _press;

        internal CardControl(UiWidget content, GlassCardOptions options, Action? click) : base(Surface(options, options.Appearance ?? Day))
        {
            ArgumentNullException.ThrowIfNull(content);
            if (options.Padding is not (>= 0 and <= float.MaxValue)
                || options.Width is not (null or > 0 and <= float.MaxValue)
                || options.Height is not (null or > 0 and <= float.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(options));
            if (click is not null)
                ArgumentException.ThrowIfNullOrWhiteSpace(options.Label);
            _options = options;
            _night = options.Appearance is null ? Surface(options, Night).Validate() : Style;
            _click = click;
            _child = content;
            OwnChild("content", content);
        }

        protected override UiVector2 Measure(UiControlContext c)
        {
            float pad = _options.Padding * 2;
            // An unconstrained axis is valid for measuring a child, never as a desired size.
            var limits = c.LayoutConstraints;
            float width = Math.Clamp(_options.Width ?? limits.MaxWidth, limits.MinWidth, limits.MaxWidth);
            float height = Math.Clamp(_options.Height ?? limits.MaxHeight, limits.MinHeight, limits.MaxHeight);
            var size = c.Immediate.MeasureClippedLayoutDecoration(_child, new(0, Math.Max(0, width - pad),
                0, Math.Max(0, height - pad)));
            return new(_options.Width ?? size.X + pad, _options.Height ?? size.Y + pad);
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            var style = Dark(c.Theme.WindowBg) ? _night : Style;
            if (_options.AppearanceProvider is { } getAppearance)
            {
                var supplied = getAppearance() ?? throw new InvalidOperationException("A card needs an appearance.");
                if (!ReferenceEquals(supplied, _lastAppearance))
                {
                    _resolved = Surface(_options, supplied).Validate();
                    _lastAppearance = supplied;
                }
                style = _resolved!;
            }
            var cardMotion = ReferenceEquals(style, Style) ? motion : new GlassMotion(c, style, r);
            if (_options.BoundsChanged is { } changed && ui.WidgetScreenBounds(r) is var current && current != _lastBounds)
            {
                _lastBounds = current;
                changed(current);
            }
            if (_options.HoverChanged is { } hover && ui.IsPresentationPass && c.IsHovered(r) != _hovered)
            {
                _hovered = !_hovered;
                hover(_hovered);
            }
            float radius = style.Radius ?? 28;
            if (c.Theme.ForcedColors is null)
                c.BoxShadow(_shadow, r, radius);
            string? root = null;
            if (_click is not null)
            {
                var hit = ui.ButtonAt(InputId, r, _options.Label!);
                _press.Step(c, cardMotion, r, hit, false, flash: false);
                Focus(c, r, hit.FocusVisible, radius);
                if (hit.Activated)
                    _click();
            }
            else if (_options.Label is { Length: > 0 } label)
                root = ui.BeginAccessibilityGroup(ui.GetID(InputId), label, r, false, false, null, role: UiAccessibilityRole.Card);
            try
            {
                Draw(c, r, style, light: _press.Light, radius: radius);
                float pad = Math.Min(_options.Padding, Math.Min(r.Width, r.Height) * .5f);
                var inner = Expand(r, -pad);
                if (inner.Width > 0 && inner.Height > 0)
                {
                    // The inset rectangle already lies within the curved edge when its
                    // corner is at least radius*(1-1/sqrt(2)) in from each side.
                    using var clip = pad < radius * .292894f ? c.RoundedClip(r, radius) : default;
                    ui.RenderClippedLayoutChild(_child, inner, inner);
                }
                if (_options.Live && !cardMotion.Reduced)
                    cardMotion.Again();
            }
            finally { if (root is not null) ui.EndAccessibilityGroup(root); }
        }

        private protected override void ReleaseOwnedResources()
        {
            _shadow.Dispose();
            base.ReleaseOwnedResources();
        }
    }
}
