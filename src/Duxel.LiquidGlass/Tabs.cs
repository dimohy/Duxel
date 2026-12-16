using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

[UiDslOptions]
public sealed record GlassOption(string Value, string Label, bool Disabled = false,
    [UiDslIgnore] UiMenuIcon Icon = default, bool IconOnly = false, string? Description = null);

[UiDslOptions]
public sealed record GlassTabsOptions(GlassSize Size = GlassSize.Medium, bool Vertical = false,
    UiColor? Highlight = null, bool LensDisabled = false, GlassAppearance? Appearance = null,
    string? Name = null, float CompactBelow = 0);

public static partial class Glass
{
    /// <summary>A controlled radio group with a continuous lens over the selected item.</summary>
    public static UiWidget Tabs(string label, UiBinding<string?> value, GlassOption[] items, GlassTabsOptions? options = null) =>
        new TabsControl(label, value, items, options ?? new());

    /// <summary>Supply one visual per segment. The segment owns input, focus and accessibility.</summary>
    public static UiWidget Tabs(string label, UiBinding<string?> value, GlassOption[] items, UiWidget[] content,
        GlassTabsOptions? options = null) => new TabsControl(label, value, items, options ?? new(), content);

    private static GlassOption[] Choices(GlassOption[] options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Length == 0)
            throw new ArgumentException("At least one option is required.", nameof(options));
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (var item in options)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Label);
            ArgumentException.ThrowIfNullOrWhiteSpace(item.Value);
            if (!names.Add(item.Value))
                throw new ArgumentException("Option values must be unique.", nameof(options));
        }
        return [.. options];
    }

    private sealed partial class TabsControl : GlassWidget
    {
        private readonly string _label;
        private readonly GlassTabsOptions _options;
        private readonly GlassOption[] _items;
        private readonly UiRadioOption[] _radios;
        private readonly UiRadioOptionLayout[] _layouts;
        private readonly UiBinding<string?> _value;
        private readonly UiRadioGroupInputState _input = new();
        private readonly Func<UiVector2, UiVector2, int, int> _hit;
        private readonly (UiWidget Widget, UiVector2 Size)[]? _content;
        private readonly float[] _widths;
        private readonly UiFloatTransition[] _labels;
        private GlassSize _size;
        private float IconSize => _size == GlassSize.Small ? 14 : 16;
        private float IconGap => _size == GlassSize.Large ? 8 : 6;

        internal TabsControl(string label, UiBinding<string?> value, GlassOption[] options, GlassTabsOptions style,
            UiWidget[]? content = null) : base(style.Appearance)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(label);
            if (style.Size == GlassSize.ExtraLarge || !(float.IsFinite(style.CompactBelow) && style.CompactBelow >= 0))
                throw new ArgumentOutOfRangeException(nameof(style));
            if (style.Name is not null)
                ArgumentException.ThrowIfNullOrWhiteSpace(style.Name);
            _label = label;
            _options = style;
            _value = value ?? throw new ArgumentNullException(nameof(value));
            _items = Choices(options);
            _labels = new UiFloatTransition[_items.Length];
            if (content is not null)
            {
                if (content.Length != options.Length)
                    throw new ArgumentException("Provide one child per segment.", nameof(content));
                _content = new (UiWidget, UiVector2)[content.Length];
                for (int i = 0; i < content.Length; ++i)
                {
                    OwnChild(options[i].Value, content[i]);
                    _content[i].Widget = content[i];
                }
            }
            _layouts = new UiRadioOptionLayout[options.Length];
            _radios = Array.ConvertAll(options, x => new UiRadioOption(x.Value, x.Label, !x.Disabled, x.Description));
            _widths = new float[options.Length];
            _hit = Hit;
        }

        private bool Vertical => _options.Vertical;
        private float H => _size switch { GlassSize.Small => 28, GlassSize.Medium => 32, _ => 40 };
        protected override float ResolveFontSize(UiControlContext c)
        {
            _size = c.Immediate.GetMainViewport().Size.X < _options.CompactBelow ? GlassSize.Small : _options.Size;
            return _size switch
            {
                GlassSize.Small => 12,
                GlassSize.Medium => 13,
                _ => 14
            };
        }
        private int Hit(UiVector2 p, UiVector2 size, int count)
        {
            int nearest = -1;
            float distance = float.MaxValue;
            for (int i = 0; i < count; ++i)
            {
                var mid = Mid(_layouts[i].Bounds);
                float delta = MathF.Abs(Vertical ? mid.Y - p.Y : mid.X - p.X);
                if (delta < distance)
                {
                    nearest = i;
                    distance = delta;
                }
            }
            return nearest;
        }

        protected override UiVector2 Measure(UiControlContext c)
        {
            float max = 0, sum = 0;
            float padding = _size switch
            {
                GlassSize.Small => 24,
                GlassSize.Medium => 28,
                _ => 32
            };
            for (int i = 0; i < _items.Length; ++i)
            {
                var item = _items[i];
                float w;
                if (_content is not null)
                {
                    ref var visual = ref _content[i];
                    // Measure each segment as one line, then distribute the available track in Paint.
                    visual.Size = c.Immediate.MeasureClippedLayoutDecoration(visual.Widget,
                        new(0, float.PositiveInfinity, 0, H));
                    w = visual.Size.X + (item.IconOnly ? 0 : padding);
                }
                else
                    w = item.IconOnly ? H : c.MeasureText(item.Label).X + padding + (item.Icon.IsEmpty ? 0 : IconSize + IconGap);
                _widths[i] = MathF.Max(H, w);
                max = MathF.Max(max, _widths[i]);
                sum += _widths[i];
            }
            return Vertical ? new(max + 8, (H + 4) * _items.Length + 4) : new(sum + 4 * _items.Length + 4, H + 8);
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            float gap = MathF.Min(4, MathF.Min(r.Width, r.Height) / (_items.Length + 2));
            float cursor = gap;
            float available = Math.Max(0, (Vertical ? r.Height : r.Width) - gap * (_items.Length + 1));
            float total = _widths.Sum();
            for (int i = 0; i < _items.Length; ++i)
            {
                float width = available * _widths[i] / total;
                var box = Vertical ? new UiRect(gap, cursor, r.Width - 2 * gap, available / _items.Length) :
                    new UiRect(c.RightToLeft ? r.Width - cursor - width : cursor, gap, width, r.Height - 2 * gap);
                _layouts[i] = new(box, box, box, default, _items[i].Label, _items[i].Description);
                cursor += (Vertical ? box.Height : box.Width) + gap;
            }
            string id = _options.Name is { } name ? PrimaryInputId(name) : InputId;
            var input = ui.ProcessRadioGroup(id, r, _radios, _layouts, _value.Value, _input,
                UiButtonActivation.Release, rightToLeft: c.RightToLeft && !Vertical, dragHitTest: _hit,
                dragAxis: Vertical ? UiScrollAxis.Vertical : UiScrollAxis.Horizontal, commitDragOnRelease: true);
            input = ui.ApplyRadioAccessibility(id, _label, r, _radios, _layouts, _input, input, valueBinding: _value);
            int selected = -1;
            for (int i = 0; i < _items.Length; ++i)
                if (_items[i].Value == _input.Value)
                    selected = i;

            bool dark = Dark(c.Theme.WindowBg);
            UiColor ink = dark ? White : Black;
            UiColor pill = _options.Highlight ?? (dark ? new(64, 64, 64) : White);
            var lens = Animate(c, r, selected, input, motion);
            var selectedInk = Dark(pill) ? White : new UiColor(23, 23, 23);
            var muted = dark ? new UiColor(163, 163, 163) : new UiColor(115, 115, 115);
            c.Frame(r, Opacity(ink, dark ? .08f : .05f), default, H / 2 + gap, 0);
            if (selected >= 0 && lens.BaseOpacity > 0)
                c.Frame(Move(_layouts[selected].Bounds, r.X, r.Y), Opacity(pill, lens.BaseOpacity), default, H / 2, 0);
            for (int i = 0; i < _items.Length; ++i)
            {
                var item = _items[i];
                var box = Move(_layouts[i].Bounds, r.X, r.Y);
                bool active = i == selected && !lens.Traveling;
                var shade = _labels[i].Update(active || i != selected && input.HoveredIndex == i ? 1 : 0,
                    motion.Now, new UiTransitionOptions(.2) { ReducedMotion = motion.Reduced || lens.Scale > 0 });
                if (shade.Running)
                    motion.Again();
                UiColor color = item.Disabled || !c.IsEnabled ? Opacity(ink, .25f)
                    : Mix(muted, active ? selectedInk : ink, shade.Value);
                if (_content is not null)
                {
                    var (child, size) = _content[i];
                    ui.PushStyleColor(UiStyleColor.Text, color);
                    try
                    {
                        ui.RenderLayoutDecoration(child, Center(box, size.X, size.Y), paintClip: box);
                    }
                    finally { ui.PopStyleColor(); }
                }
                else
                    OptionLabel(c, box, item, color, input.Control);
                Focus(c, box, input.Control.FocusVisible && input.FocusedIndex == i);
            }
            if (lens.Scale < .02f)
                return;
            // Sample custom content from the frame instead of rendering the widget twice.
            float frost = 1 - lens.Pressure;
            if (_content is not null && frost > 0)
                c.Frame(lens.Bounds, Opacity(pill, .25f * frost), default, lens.Bounds.Height / 2, 0);
            Draw(c, lens.Bounds, Style, lens.Pressure, _content is null ? 1 : lens.Pressure,
                lens.Light, restHeight: H * 1.5f * lens.Scale, color: pill, tint: frost, thumb: new(80, .9f, 33.3f, 5.4f, Segment: true));
            if (_content is null && frost > .001f)
            {
                using var clip = c.RoundedClip(lens.Bounds, lens.Bounds.Height * .5f);
                for (int i = 0; i < _items.Length; i++)
                {
                    var box = Move(_layouts[i].Bounds, r.X, r.Y);
                    if (UiImmediateContext.IntersectRect(box, lens.Bounds).Width > 0 &&
                        UiImmediateContext.IntersectRect(box, lens.Bounds).Height > 0)
                        OptionLabel(c, box, _items[i], Opacity(selectedInk, frost), input.Control);
                }
            }
        }

        private void OptionLabel(UiControlContext c, UiRect box, GlassOption item, UiColor color,
            UiButtonInteraction interaction)
        {
            if (!item.Icon.IsEmpty)
            {
                float offset = item.IconOnly ? 0 : c.MeasureText(item.Label).X + IconGap;
                item.Icon.Paint(c, Move(Center(box, IconSize, IconSize), -offset / 2, 0), color, interaction);
                if (item.IconOnly)
                    return;
                float inset = IconSize + IconGap;
                box = box with
                {
                    X = box.X + inset,
                    Width = box.Width - inset
                };
            }
            Label(c, item.Label, box, color);
        }
    }
}
