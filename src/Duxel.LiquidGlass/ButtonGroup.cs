using Duxel.Core;
using static Duxel.LiquidGlass.GlassLens;

namespace Duxel.LiquidGlass;

public enum GlassGroupKind
{
    Button, Link, Text, Separator, Content
}

[UiDslOptions]
public sealed record GlassGroupItem(string Value, string Label, [UiDslIgnore] UiMenuIcon Icon = default, bool Reveal = false,
    bool Disabled = false, bool AlwaysShow = false, GlassGroupKind Kind = GlassGroupKind.Button,
    UiWidget? Child = null, Action? OnClick = null, Func<string>? Text = null, float? ShowFromWidth = null,
    [UiDslIgnore] Func<bool>? DisabledWhen = null, bool IconOnly = false,
    [UiDslIgnore] Action<UiImmediateContext>? Invoke = null)
{
    public static GlassGroupItem Separator(string value) => new(value, string.Empty, Kind: GlassGroupKind.Separator);
    public static GlassGroupItem Caption(string value, string label) => new(value, label, Kind: GlassGroupKind.Text);
    public static GlassGroupItem Content(string value, UiWidget child) =>
        new(value, string.Empty, Kind: GlassGroupKind.Content, Child: child);
}

[UiDslOptions]
public sealed record GlassGroupOptions(bool Vertical = false, GlassSize Size = GlassSize.Medium,
    GlassAppearance? Appearance = null, bool Disabled = false, bool Loop = true, bool Separate = false);

public static partial class Glass
{
    public static UiWidget ButtonGroup(string label, GlassGroupItem[] items, [UiDslIgnore] Action<string>? onClick = null,
        GlassGroupOptions? options = null) => new GroupControl(label, items, onClick, options ?? new());

    private readonly struct AxisKeys<TWrap> : IUiToolbarBehavior where TWrap : struct
    {
        public static bool WrapNavigation => typeof(TWrap) == typeof(Loop);
        public static UiToolbarNavigationAction GetNavigation(UiKey key, UiToolbarOptions options) =>
            key is UiKey.Home or UiKey.End || (options.Vertical ? key is UiKey.UpArrow or UiKey.DownArrow :
                key is UiKey.LeftArrow or UiKey.RightArrow)
            ? UiDefaultToolbarBehavior.GetNavigation(key, options)
            : UiToolbarNavigationAction.None;
    }
    private readonly struct Loop;
    private readonly struct NoLoop;

    private sealed class GroupControl : GlassWidget
    {
        private struct Slot
        {
            internal float Width, Amount, From, TextWidth;
            internal bool Shown;
            internal double TouchedUntil, Start;
            internal GlassSwap Swap;
        }

        private readonly string _label;
        private readonly GlassGroupItem[] _items;
        private readonly Action<string>? _clicked;
        private readonly Slot[] _slots;
        private readonly GlassGroupOptions _options;
        private readonly UiToolbarInputState _input = new();
        private bool _nested;
        private readonly bool _sharedMenu;
        private float? _availableWidth;
        private GlassPress _press;
        private bool _down;

        internal GroupControl(string label, GlassGroupItem[] items, Action<string>? clicked, GlassGroupOptions options)
            : base(options.Appearance ?? new(GlassMaterial.Tinted, Color: White))
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(label);
            ArgumentNullException.ThrowIfNull(items);
            if (items.Length == 0)
                throw new ArgumentException("The toolbar has no items.", nameof(items));
            _items = [.. items];
            _slots = new Slot[items.Length];
            _clicked = clicked;
            _label = label;
            _options = !options.Separate && Array.Exists(_items, static item => item.Child is GroupControl)
                ? options with
                {
                    Separate = true
                }
                : options;
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item is null || string.IsNullOrWhiteSpace(item.Value) || !names.Add(item.Value) ||
                    (item.Kind is not (GlassGroupKind.Separator or GlassGroupKind.Content) &&
                     string.IsNullOrWhiteSpace(item.Label)) || ((item.Reveal || item.IconOnly) && item.Icon.IsEmpty) ||
                    (item.IconOnly && (item.Reveal || item.AlwaysShow || item.ShowFromWidth.HasValue ||
                        item.Kind is not (GlassGroupKind.Button or GlassGroupKind.Link))) ||
                    item.ShowFromWidth is not (null or >= 0 and <= float.MaxValue))
                    throw new ArgumentException("Each item needs a unique value, a label and an icon for reveal.", nameof(items));
                if (item.Invoke != null && (item.OnClick != null || item.Kind is not (GlassGroupKind.Button or GlassGroupKind.Link)))
                    throw new ArgumentException("Use one callback per button or link.", nameof(items));
                if (item.Kind == GlassGroupKind.Content)
                {
                    ArgumentNullException.ThrowIfNull(item.Child);
                    OwnChild(item.Value, item.Child);
                    if (item.Child is GroupControl group)
                        group._nested = true;
                    if (!_options.Separate && item.Child is GlassMenuControl menu)
                    {
                        _sharedMenu = true;
                        menu.ShareSurface(Style);
                    }
                }
                else if (item.Child != null)
                    throw new ArgumentException("Use Content to embed a child.", nameof(items));
                _slots[i].Shown = !item.IconOnly && (item.AlwaysShow || !item.Reveal);
                _slots[i].Amount = _slots[i].Shown ? 1 : 0;
            }
        }

        protected override float FontSize => ButtonFont(_options.Size);
        private float H => Height(_options.Size);
        private float Gap => _options.Separate ? 8 : 0;
        private float Inset => _options.Separate ? 0 : _options.Size == GlassSize.Small ? 2 : 4;
        private float Inner => H - 2 * Inset;
        private float Side => _options.Size switch { GlassSize.Small => 12, GlassSize.Medium => 14, GlassSize.Large => 18, _ => 22 };
        private float IconSize => _options.Size switch { GlassSize.Small => 14, GlassSize.Medium => 16, GlassSize.Large => 18, _ => 22 };
        private static readonly UiCubicBezier RevealEase = new(.4, 0, .6, 1);

        protected override UiVector2 Measure(UiControlContext c)
        {
            // Preserve the width offered by the parent. On the paint pass the allocation
            // is tight and can be much smaller than the space available to reveal a label.
            if (c.Immediate.IsMeasuring || _availableWidth is null)
                _availableWidth = c.LayoutConstraints.MaxWidth;
            var limits = new UiBoxConstraints(0, _availableWidth.Value, 0, c.LayoutConstraints.MaxHeight);
            float width = 0, height = 0;
            for (int i = 0; i < _items.Length; i++)
            {
                var item = _items[i];
                ref Slot slot = ref _slots[i];
                float w, h = Inner;
                if (item.Child != null)
                {
                    var size = c.Immediate.MeasureClippedLayoutDecoration(item.Child, limits);
                    if (_sharedMenu && item.Child is GlassMenuControl menu)
                        w = menu.IconOnly ? Inner : size.X;
                    else
                    {
                        w = size.X;
                        h = Math.Max(h, size.Y);
                    }
                }
                else if (item.Kind == GlassGroupKind.Separator)
                {
                    w = _options.Vertical ? Inner : 5;
                    h = _options.Vertical ? 5 : Inner;
                }
                else
                {
                    if (item.ShowFromWidth is { } threshold && _availableWidth >= threshold)
                    {
                        slot.Amount = 1;
                        slot.Shown = true;
                    }
                    slot.TextWidth = item.IconOnly ? 0 : c.MeasureText(item.Text?.Invoke() ?? item.Label).X;
                    bool icon = !item.Icon.IsEmpty;
                    float opening = slot.TextWidth + 2 * Side + (icon ? Glass.Gap(_options.Size) : 0);
                    w = Math.Max(Inner, opening * slot.Amount + (icon ? IconSize : 0));
                }
                slot.Width = _options.Vertical ? h : w;
                if (_options.Vertical)
                {
                    width = Math.Max(width, w);
                    height += h;
                }
                else
                {
                    width += w;
                    height = Math.Max(height, h);
                }
            }
            width += 2 * Inset;
            height += 2 * Inset;
            float gap = Gap * (_items.Length - 1);
            return _options.Vertical ? new(width, height + gap) : new(width + gap, height);
        }

        protected override void Paint(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            var opts = new UiToolbarOptions(Vertical: _options.Vertical);
            string? parent = null;
            UiImmediateContext.ToolbarScope scope = default;
            if (_nested)
                parent = ui.BeginAccessibilityGroup(ui.GetID(InputId), _label, r, false, false, null);
            else
                scope = _options.Loop ? ui.BeginToolbar<AxisKeys<Loop>>(_label, r, _input, opts) :
                ui.BeginToolbar<AxisKeys<NoLoop>>(_label, r, _input, opts);
            if (_options.Disabled)
                ui.BeginDisabled();
            try
            {
                if (_sharedMenu && c.IsPresentationPass)
                    PaintShared(c, r, motion);
                else
                {
                    if (!_options.Separate)
                        Background(c, r, motion);
                    PaintItems(c, r, motion);
                }
            }
            finally
            {
                if (_options.Disabled)
                    ui.EndDisabled();
                if (_nested)
                    ui.EndAccessibilityGroup(parent!);
                else
                    ui.EndToolbar(scope, _input);
            }
        }

        private void Background(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            bool over = c.IsEnabled && c.IsHovered(r);
            _down = c.IsEnabled && ui.IsHostWindowActive && ui.IsMouseDown(0) &&
                (ui.IsMouseClicked(0) ? over : _down);
            var surface = _press.Step(c, motion, r, new(false, over, _down), pull: false);
            Draw(c, surface, Style, _press.Pressure, c.IsEnabled ? 1 : .4f, _press.Light,
                radius: H / 2, restHeight: H, cohesive: true, ink: Ink(c, Style));
        }

        // One menu item can lift the entire toolbar. Run input in the usual order,
        // then put the labels above whichever surface actually owns the group.
        private void PaintShared(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            var labels = ui.DeferLayoutPaint();
            try
            {
                using (labels.Capture())
                    PaintItems(c, r, motion);
                foreach (var item in _items)
                {
                    if (item.Child is not GlassMenuControl { LiftedGroup: { } glass })
                        continue;
                    using var overlay = ui.BeginOverlayPaint();
                    var from = Mid(r);
                    var to = Mid(glass.Trigger);
                    labels.Append(new UiVector2(to.X - from.X, to.Y - from.Y), glass.LabelOpacity);
                    return;
                }
                Background(c, r, motion);
                labels.Append();
            }
            finally { labels.Dispose(); }
        }

        private void PaintItems(UiControlContext c, UiRect r, in GlassMotion motion)
        {
            var ui = c.Immediate;
            var outside = r;
            r = Expand(r, -Math.Min(Inset, Math.Min(r.Width, r.Height) / 2));
            float pos = _options.Vertical ? r.Y : r.X;
            float total = 0;
            foreach (var slot in _slots)
                total += slot.Width;
            float available = (_options.Vertical ? r.Height : r.Width) - Gap * (_items.Length - 1);
            float scale = MathF.Min(1, MathF.Max(0, available) / Math.Max(total, 1));
            for (int i = 0; i < _items.Length; i++)
            {
                var item = _items[i];
                if (_sharedMenu && item.Child is GlassMenuControl menu)
                    menu.GroupAnchor = outside;
                float length = _slots[i].Width * scale;
                var area = _options.Vertical ? r with
                {
                    Y = pos,
                    Height = length
                } : r with
                {
                    X = pos,
                    Width = length
                };
                pos += length + Gap;
                if (length <= 0)
                    continue;
                bool disabled = item.Disabled || item.DisabledWhen?.Invoke() == true;
                if (disabled)
                    ui.BeginDisabled();
                try
                {
                    PaintItem(c, area, motion, item, ref _slots[i]);
                }
                finally { if (disabled) ui.EndDisabled(); }
            }
        }

        private void PaintItem(UiControlContext c, UiRect r, in GlassMotion motion, GlassGroupItem item, ref Slot slot)
        {
            var ui = c.Immediate;
            var ink = Opacity(Ink(c, Style), c.IsEnabled ? 1 : .4f);
            if (item.Child is { } child)
            {
                // A nested glass button may swell past its slot, but not past a scroll viewport.
                if (child.AllowsContentOverflow)
                    ui.RenderLayoutChild(child, r, c.ClipRect);
                else
                    ui.RenderClippedLayoutChild(child, r, r);
                return;
            }
            var text = item.Text?.Invoke() ?? item.Label;
            if (item.Kind is GlassGroupKind.Text or GlassGroupKind.Separator)
            {
                bool rule = item.Kind == GlassGroupKind.Separator;
                if (rule)
                {
                    var line = _options.Vertical ? Center(r, Math.Max(1, r.Width - 20), 1) : Center(r, 1, Inner / 2);
                    c.Frame(line, Opacity(ink, .2f), default, 0, 0);
                }
                else
                    slot.Swap.Paint(c, motion, text, r, Opacity(ink, .7f));
                var parent = ui.BeginAccessibilityGroup(ui.GetID(item.Value), text, r, false, false, null,
                    role: rule ? UiAccessibilityRole.Separator : UiAccessibilityRole.Label);
                ui.EndAccessibilityGroup(parent);
                return;
            }
            var hit = ui.PlacedAction(item.Value, r, text,
                item.Kind == GlassGroupKind.Link ? UiAccessibilityRole.Link : UiAccessibilityRole.Button,
                retainFocusWhenDisabled: true);
            if (hit.Activated && c.IsEnabled)
            {
                item.OnClick?.Invoke();
                item.Invoke?.Invoke(ui);
                _clicked?.Invoke(item.Value);
                InvalidateState();
            }
            if (item.Reveal && !item.AlwaysShow)
            {
                if (ui.IsTouchContact && (hit.Held || hit.Activated))
                    slot.TouchedUntil = motion.Now + 1.2;
                bool shown = _availableWidth >= item.ShowFromWidth || (!ui.IsTouchContact && hit.Hovered) || hit.FocusVisible || motion.Now < slot.TouchedUntil;
                if (slot.TouchedUntil > motion.Now)
                    c.RequestFrameAt(slot.TouchedUntil);
                if (shown != slot.Shown)
                {
                    slot.From = slot.Amount;
                    slot.Start = motion.Now;
                    slot.Shown = shown;
                }
                float next = shown ? 1 : 0;
                if (slot.Amount != next)
                {
                    slot.Amount = slot.From + (next - slot.From) * (float)RevealEase.Evaluate(motion.Phase(slot.Start, .32));
                    InvalidateState();
                }
            }
            if (_options.Separate)
                Draw(c, r, Style, hit.Held ? 1 : 0, c.IsEnabled ? 1 : .45f);
            using var clip = c.Clip(r);
            bool hasIcon = !item.Icon.IsEmpty;
            float gap = Glass.Gap(_options.Size);
            float reveal = hasIcon ? (slot.TextWidth + gap) * slot.Amount : 0;
            var icon = Move(Center(r, IconSize, IconSize), -reveal * .5f, 0);
            if (hasIcon)
                item.Icon.Paint(c, icon, ink, hit);
            if (slot.Amount > .01f)
            {
                float x = hasIcon ? icon.X + icon.Width + gap * slot.Amount : r.X;
                using var limit = c.Clip(new(x, r.Y, hasIcon ? slot.TextWidth * slot.Amount : r.Width, r.Height));
                var label = hasIcon ? r with
                {
                    X = x,
                    Width = slot.TextWidth
                } : r;
                slot.Swap.Paint(c, motion, text, label, Opacity(ink, slot.Amount));
            }
            if (hit.FocusVisible)
                c.FocusOutline(Expand(r, -3), H / 2, new(50, 145, 255));
        }
    }
}
